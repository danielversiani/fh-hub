using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ForzaPaddock.App.Obs
{
    /// <summary>
    /// The boxes as a layer for OBS (the owner's request of 2026-11-28, "the way SimHub does it"): a small
    /// web server on this PC. In OBS, a Browser source with <c>/layout</c> shows every box of the preset in
    /// its place on a transparent page; <c>/box/&lt;name&gt;</c> shows one box. The pictures are the same
    /// the app draws over the game, sent as PNG (with transparency) the moment they change.
    /// </summary>
    /// <remarks>
    /// Smoothness (owner, 2026-11-28: the boxes looked like 6 pictures a second in his recordings): the
    /// app only copies each picture (a memory copy); a thread per box turns the newest one into a PNG
    /// with <see cref="FastPng"/>, skipping the ones it had no time for; and a page gets every box over
    /// one connection, since the browser keeps at most 6 open per address.
    /// </remarks>
    /// <remarks>
    /// Only pictures of the boxes leave the app, and only to the pages it serves. By default it answers
    /// only this PC (127.0.0.1); the player can open it to the local network for a second streaming PC
    /// (then Windows asks about the firewall). A box is only drawn for OBS while a page is watching it.
    /// </remarks>
    /// <remarks>
    /// OBS open, nothing recorded (owner, 2026-11-29: the game lost frames with the app on, and OBS sat
    /// open with the layout page): in OBS, the page asks for full speed only while OBS records, streams or
    /// runs the replay buffer or the virtual camera. Otherwise it watches "idle": a picture of each box
    /// every half second, enough to place the boxes in OBS's preview, and the app draws nothing more for it.
    /// </remarks>
    internal sealed class ObsServer : IDisposable
    {
        /// <summary>The latest picture of one box, and its PNG.</summary>
        private sealed class Feed
        {
            public readonly object Gate = new object();
            public int Version;
            public bool Visible;
            public byte[] Pixels = new byte[0];
            public int Width, Height, Stride;
            /// <summary>The pixels are premultiplied (how the boxes are drawn): the PNG's thread undoes it.</summary>
            public bool Premultiplied;
            /// <summary>The newest PNG made (null while hidden), and the picture it was made from.</summary>
            public byte[]? Png;
            public int PngVersion = -1;
            public bool PngVisible;
            /// <summary>
            /// When the app drew the picture (ms since 1970, UTC, so an app closed and opened again keeps counting up),
            /// and the one of the newest PNG: the page shows each picture a fixed short time after it was drawn, at
            /// OBS's own pace (2026-12-16).
            /// </summary>
            public double Stamp, PngStamp;
            public bool Encoding;
            /// <summary>PNGs made so far (for the pictures-a-second the app shows).</summary>
            public int Made;
            /// <summary>When a page last watched it (ms on the server's clock), and one at full speed.</summary>
            public long WatchedAt = -100_000;
            public long LiveAt = -100_000;
            /// <summary>When the app last gave it a picture.</summary>
            public long PublishedAt = -100_000;
        }

        /// <summary>Between two pictures of a box that pages only watch idle (OBS open, nothing recorded).</summary>
        public const int IdleMs = 500;

        /// <summary>Where a box sits, as fractions of the OBS canvas.</summary>
        internal struct Place
        {
            public string Id;
            public double X, Y, W, H;
            /// <summary>The whole box's opacity, 0.5–1; the page applies it.</summary>
            public double Opacity;
        }

        private readonly Dictionary<string, Feed> _feeds = new Dictionary<string, Feed>();
        /// <summary>Pulsed when any box has a new PNG; <see cref="_stamp"/> counts them.</summary>
        private readonly object _signal = new object();
        private int _stamp;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        /// <summary>When <see cref="_clock"/> started, in ms since 1970 (UTC).</summary>
        private readonly double _born = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        private readonly object _layoutGate = new object();
        private List<Place> _layout = new List<Place>();
        private TcpListener? _listener;
        private Thread? _accept;
        private volatile bool _running;

        public ObsServer(int port, bool network)
        {
            Port = port;
            Network = network;
        }

        public int Port { get; }
        public bool Network { get; }
        /// <summary>Why the server could not start (the port in use), or null.</summary>
        public string? Error { get; private set; }
        public bool Running => _running;

        /// <summary>The address for a page: this PC's, or the network's when open to it.</summary>
        public string Url(string path) => "http://" + (Network ? LocalAddress() : "127.0.0.1") + ":" + Port.ToString(CultureInfo.InvariantCulture) + path;

        public void Start()
        {
            try
            {
                _listener = new TcpListener(Network ? IPAddress.Any : IPAddress.Loopback, Port);
                _listener.Start();
                _running = true;
                _accept = new Thread(Accept) { IsBackground = true, Name = "OBS server" };
                _accept.Start();
            }
            catch (SocketException e)
            {
                Error = e.SocketErrorCode == SocketError.AddressAlreadyInUse ? "busy" : T.SystemError(e);
                _listener = null;
                _running = false;
            }
        }

        /// <summary>A page watched this box in the last few seconds (at any speed).</summary>
        public bool Watched(string id)
        {
            var feed = FeedOf(id);
            lock (feed.Gate) return _clock.ElapsedMilliseconds - feed.WatchedAt < 5000;
        }

        /// <summary>
        /// A new picture of this box is worth drawing for OBS now: a page watches it at full speed, or
        /// pages only watch it idle and the last picture is half a second old.
        /// </summary>
        public bool Wants(string id)
        {
            var feed = FeedOf(id);
            var now = _clock.ElapsedMilliseconds;
            lock (feed.Gate)
            {
                if (now - feed.WatchedAt >= 5000) return false;
                return now - feed.LiveAt < 5000 || now - feed.PublishedAt >= IdleMs;
            }
        }

        /// <summary>When a page from before 2026-12-16 (no <c>v=</c>) last watched (ms on <see cref="_clock"/>).</summary>
        private long _oldPageAt = -100_000;

        /// <summary>
        /// A page from an earlier version of the app watches now: it can never load itself again, so the app's OBS
        /// card asks the player to refresh the source in OBS (2026-12-16).
        /// </summary>
        public bool OldPage() => _clock.ElapsedMilliseconds - Interlocked.Read(ref _oldPageAt) < 5000;

        /// <summary>Some page watches at full speed (OBS records or streams, or a browser), for the app's OBS card.</summary>
        public bool AnyLive()
        {
            var now = _clock.ElapsedMilliseconds;
            lock (_feeds)
                foreach (var feed in _feeds.Values)
                    lock (feed.Gate)
                        if (now - feed.LiveAt < 5000) return true;
            return false;
        }

        private readonly Dictionary<string, int> _madeBefore = new Dictionary<string, int>();
        private readonly Dictionary<string, double> _rates = new Dictionary<string, double>();
        private long _ratesAt = -1;

        /// <summary>
        /// Pictures a second each box sent lately (boxes a page watches and that show), measured over
        /// about a second: what OBS can show at most, to tell a slow app from a slow OBS.
        /// </summary>
        public IReadOnlyDictionary<string, double> Rates()
        {
            var now = _clock.ElapsedMilliseconds;
            lock (_rates)
            {
                if (_ratesAt >= 0 && now - _ratesAt < 1000) return new Dictionary<string, double>(_rates);
                var seconds = _ratesAt < 0 ? 0 : (now - _ratesAt) / 1000.0;
                _ratesAt = now;
                _rates.Clear();
                lock (_feeds)
                    foreach (var pair in _feeds)
                    {
                        int made;
                        bool watched;
                        lock (pair.Value.Gate)
                        {
                            made = pair.Value.Made;
                            watched = now - pair.Value.WatchedAt < 5000;
                        }
                        if (seconds > 0 && watched && _madeBefore.TryGetValue(pair.Key, out var before) && made > before)
                            _rates[pair.Key] = (made - before) / seconds;
                        _madeBefore[pair.Key] = made;
                    }
                return new Dictionary<string, double>(_rates);
            }
        }

        /// <summary>Where every box of the preset sits (the layout page follows it).</summary>
        public void SetLayout(IEnumerable<Place> places)
        {
            lock (_layoutGate) _layout = places.ToList();
        }

        /// <summary>A new picture of a box (copied), or null when the box is hidden now.</summary>
        public void Publish(string id, Bitmap? picture)
        {
            var feed = FeedOf(id);
            lock (feed.Gate)
            {
                if (picture == null)
                {
                    if (!feed.Visible && feed.Version > 0) return;
                    feed.Visible = false;
                }
                else
                {
                    var rect = new Rectangle(0, 0, picture.Width, picture.Height);
                    // As drawn, without GDI+ converting it here on the app's thread.
                    var premultiplied = picture.PixelFormat == PixelFormat.Format32bppPArgb;
                    var data = picture.LockBits(rect, ImageLockMode.ReadOnly, premultiplied ? PixelFormat.Format32bppPArgb : PixelFormat.Format32bppArgb);
                    try
                    {
                        var size = data.Stride * data.Height;
                        if (feed.Pixels.Length != size) feed.Pixels = new byte[size];
                        Marshal.Copy(data.Scan0, feed.Pixels, 0, size);
                        feed.Width = picture.Width;
                        feed.Height = picture.Height;
                        feed.Stride = data.Stride;
                        feed.Premultiplied = premultiplied;
                    }
                    finally
                    {
                        picture.UnlockBits(data);
                    }
                    feed.Visible = true;
                    feed.PublishedAt = _clock.ElapsedMilliseconds;
                }
                feed.Stamp = _born + _clock.Elapsed.TotalMilliseconds;
                feed.Version++;
                if (!feed.Encoding)
                {
                    feed.Encoding = true;
                    new Thread(() => Encode(feed)) { IsBackground = true, Name = "OBS picture " + id }.Start();
                }
                Monitor.PulseAll(feed.Gate);
            }
        }

        /// <summary>
        /// A box's PNGs, on its own thread: always the newest picture, so a slow moment skips pictures
        /// instead of falling behind; the app's thread only ever waits for a memory copy.
        /// </summary>
        private void Encode(Feed feed)
        {
            var done = -1;
            var pixels = new byte[0];
            while (_running)
            {
                int version, width, height, stride;
                bool visible, premultiplied;
                double stamp;
                lock (feed.Gate)
                {
                    while (feed.Version == done && _running) Monitor.Wait(feed.Gate, 1000);
                    if (!_running) break;
                    version = feed.Version;
                    stamp = feed.Stamp;
                    visible = feed.Visible && feed.Width > 0;
                    width = feed.Width;
                    height = feed.Height;
                    stride = feed.Stride;
                    premultiplied = feed.Premultiplied;
                    if (visible)
                    {
                        if (pixels.Length != feed.Pixels.Length) pixels = new byte[feed.Pixels.Length];
                        Buffer.BlockCopy(feed.Pixels, 0, pixels, 0, pixels.Length);
                    }
                }
                var png = visible ? FastPng.Encode(pixels, width, height, stride, premultiplied) : null;
                done = version;
                lock (feed.Gate)
                {
                    feed.Png = png;
                    feed.PngVersion = version;
                    feed.PngStamp = stamp;
                    feed.PngVisible = visible;
                    if (visible) feed.Made++;
                }
                lock (_signal)
                {
                    _stamp++;
                    Monitor.PulseAll(_signal);
                }
            }
            lock (feed.Gate) feed.Encoding = false;
        }

        private Feed FeedOf(string id)
        {
            lock (_feeds)
            {
                if (!_feeds.TryGetValue(id, out var feed))
                {
                    feed = new Feed();
                    _feeds[id] = feed;
                }
                return feed;
            }
        }

        private void Accept()
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = _listener!.AcceptTcpClient();
                }
                catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
                {
                    break;
                }
                new Thread(() => Serve(client)) { IsBackground = true, Name = "OBS page" }.Start();
            }
        }

        private void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.NoDelay = true;
                    var stream = client.GetStream();
                    stream.ReadTimeout = 5000;
                    var path = ReadRequest(stream);
                    if (path == null) return;
                    var full = path;
                    var query = path.IndexOf('?');
                    if (query >= 0) path = path.Substring(0, query);
                    if (path == "/" || path == "/index.html") Send(stream, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(ObsPages.Index(this, Layout())));
                    else if (path == "/layout" || path.StartsWith("/box/", StringComparison.Ordinal)) Send(stream, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(ObsPages.Viewer));
                    else if (path == "/layout.json") Send(stream, "application/json", Encoding.UTF8.GetBytes(LayoutJson()));
                    else if (path == "/events")
                    {
                        var asked = query >= 0 ? full.Substring(query + 1) : "";
                        Stream(stream, Ids(asked), Idle(asked), PageOf(asked));
                    }
                    else if (path.StartsWith("/stream/", StringComparison.Ordinal)) Stream(stream, new[] { Uri.UnescapeDataString(path.Substring(8)) }, idle: false, page: 0);
                    else Send(stream, "text/plain", Encoding.UTF8.GetBytes("Not found"), "404 Not Found");
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                {
                    // The page went away.
                }
            }
        }

        /// <summary>The request line's path, after reading the headers; null when it is not a GET.</summary>
        private static string? ReadRequest(NetworkStream stream)
        {
            var buffer = new List<byte>();
            var one = new byte[1];
            while (buffer.Count < 16384)
            {
                if (stream.Read(one, 0, 1) <= 0) return null;
                buffer.Add(one[0]);
                var n = buffer.Count;
                if (n >= 4 && buffer[n - 4] == '\r' && buffer[n - 3] == '\n' && buffer[n - 2] == '\r' && buffer[n - 1] == '\n') break;
            }
            var head = Encoding.ASCII.GetString(buffer.ToArray());
            var line = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ');
            return line.Length >= 2 && line[0] == "GET" ? line[1] : null;
        }

        private static void Send(NetworkStream stream, string type, byte[] body, string status = "200 OK")
        {
            var head = "HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) +
                       "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
            var bytes = Encoding.ASCII.GetBytes(head);
            stream.Write(bytes, 0, bytes.Length);
            stream.Write(body, 0, body.Length);
        }

        /// <summary>The box names of <c>ids=a,b,c</c>.</summary>
        private static string[] Ids(string query)
        {
            foreach (var part in query.Split('&'))
                if (part.StartsWith("ids=", StringComparison.Ordinal))
                    return Uri.UnescapeDataString(part.Substring(4)).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Take(32).ToArray();
            return new string[0];
        }

        /// <summary>The page watches idle (<c>idle=1</c>): OBS is open but records nothing.</summary>
        private static bool Idle(string query) => query.Split('&').Contains("idle=1");

        /// <summary>The page's version (<c>v=3</c>); 0 for a page from before 2026-12-16, which has none.</summary>
        private static int PageOf(string query)
        {
            foreach (var part in query.Split('&'))
                if (part.StartsWith("v=", StringComparison.Ordinal) && int.TryParse(part.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var page))
                    return page;
            return 0;
        }

        /// <summary>
        /// Boxes' pictures, pushed as Server-Sent Events over one connection: "frame" with the box's name, when
        /// the app drew the picture (ms since 1970) and a PNG (base64) when its picture changes, "hide" with the
        /// name and the time when the box should not show, and a comment every 2 s to keep the line open. Idle,
        /// at most a picture of each box every half second.
        /// </summary>
        /// <remarks>
        /// A page from before 2026-12-16 (no <c>v=</c>) gets "frame" with only the name and the PNG, and "hide"
        /// with only the name: OBS keeps a page open for days, and that page, still open after the app was
        /// updated, could not read the new pictures and showed nothing (owner, 2026-12-16).
        /// </remarks>
        private void Stream(NetworkStream stream, string[] ids, bool idle, int page)
        {
            var stamped = page >= 3;
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-store\r\nConnection: keep-alive\r\n\r\n");
            stream.Write(head, 0, head.Length);
            var feeds = ids.Select(FeedOf).ToArray();
            var sent = feeds.Select(_ => int.MinValue).ToArray();
            var text = new StringBuilder();
            while (_running)
            {
                int stamp;
                lock (_signal) stamp = _stamp;
                text.Clear();
                var now = _clock.ElapsedMilliseconds;
                if (!stamped) Interlocked.Exchange(ref _oldPageAt, now);
                for (var i = 0; i < feeds.Length; i++)
                {
                    var feed = feeds[i];
                    byte[]? png;
                    bool visible;
                    double drawn;
                    lock (feed.Gate)
                    {
                        feed.WatchedAt = now;
                        if (!idle) feed.LiveAt = now;
                        if (feed.PngVersion == sent[i]) continue;
                        sent[i] = feed.PngVersion;
                        png = feed.Png;
                        drawn = feed.PngStamp;
                        visible = feed.PngVisible && png != null;
                    }
                    text.Append(visible ? "event: frame\ndata: " : "event: hide\ndata: ").Append(ids[i]);
                    if (stamped) text.Append(' ').Append(drawn.ToString("0.0", CultureInfo.InvariantCulture));
                    if (visible) text.Append(' ').Append(Convert.ToBase64String(png!));
                    text.Append("\n\n");
                }
                if (text.Length == 0)
                {
                    // Nothing new: wait for the next PNG of any box (or 2 s, to say the line is open).
                    var timedOut = false;
                    lock (_signal)
                        if (_stamp == stamp && _running) timedOut = !Monitor.Wait(_signal, 2000);
                    if (!timedOut) continue;
                    text.Append(": open\n\n");
                }
                var bytes = Encoding.ASCII.GetBytes(text.ToString());
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
                if (idle) Thread.Sleep(IdleMs);
            }
        }

        private List<Place> Layout()
        {
            lock (_layoutGate) return _layout.ToList();
        }

        private string LayoutJson()
        {
            var parts = Layout().Select(p => string.Format(CultureInfo.InvariantCulture, "{{\"id\":\"{0}\",\"x\":{1:0.#####},\"y\":{2:0.#####},\"w\":{3:0.#####},\"h\":{4:0.#####},\"o\":{5:0.###}}}", p.Id, p.X, p.Y, p.W, p.H,
                                                                     p.Opacity > 0 ? p.Opacity : 1.0));
            // "page": the viewer's version; a page of another version loads itself again (2026-12-16).
            return "{\"page\":" + ObsPages.Version.ToString(CultureInfo.InvariantCulture) + ",\"boxes\":[" + string.Join(",", parts) + "]}";
        }

        private static string LocalAddress()
        {
            try
            {
                foreach (var address in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address)) return address.ToString();
            }
            catch (SocketException)
            {
                // No network name: fall back to this PC.
            }
            return "127.0.0.1";
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                _listener?.Stop();
            }
            catch (SocketException)
            {
                // Already closed.
            }
            lock (_feeds)
                foreach (var feed in _feeds.Values)
                    lock (feed.Gate) Monitor.PulseAll(feed.Gate);
            lock (_signal) Monitor.PulseAll(_signal);
        }
    }
}
