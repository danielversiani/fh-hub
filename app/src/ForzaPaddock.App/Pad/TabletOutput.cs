using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Pad
{
    /// <summary>What the tablet output is doing, for the page's status line.</summary>
    internal enum TabletState
    {
        Off,
        NoAddress,
        BadAddress,
        BadPort,
        NoCode,
        BadCode,
        Sending,
        Failing,
    }

    /// <summary>
    /// The "Tablet (streaming)" output (ADR-0038): the four motors of the Xbox live effects, sent by UDP to
    /// the Forza Paddock app on an Android tablet, which writes them to the controller paired with it (for
    /// a PC streamed to the tablet with Sunshine and Moonlight, where only a virtual pad reaches the PC).
    /// The rules are in <see cref="TabletFeed"/> (Core); this class only owns the socket and the thread.
    /// </summary>
    /// <remarks>
    /// <para>Send only: the socket is never bound by the app nor read, so nothing on the PC listens to the
    /// network (no open port, no firewall question). The session is drawn once per app run; the sequence
    /// goes on across off and on.</para>
    /// <para>Threads: the telemetry thread runs <see cref="OnPacket"/> (the motors, then a wake-up when a
    /// datagram is due); the window's thread runs <see cref="Configure"/>, <see cref="Test"/> and the
    /// status; one thread of its own ("Tablet vibration") sends, so neither of the others touches the
    /// network. It sleeps until the next datagram is due, and for good when the output is off. In
    /// --preview nothing is sent.</para>
    /// <para>Independent of a controller on the PC: with Moonlight, the only pad on the PC is Sunshine's
    /// virtual one, which <see cref="XboxDevices"/> skips. The page's switch ("Vibração ligada",
    /// <see cref="XboxFeel.live"/>) stops this output's effects too since ADR-0043, and its tests of the
    /// effects and of the motors play here as well.</para>
    /// </remarks>
    internal sealed class TabletOutput : IDisposable
    {
        /// <summary>How long closing the app waits for the last "zero now" datagrams.</summary>
        private const int CloseWaitMs = 300;

        private readonly object _gate = new object();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly TabletFeed _feed;
        private readonly bool _preview;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        // Written only by the sender thread, under _gate, and read by it outside.
        private readonly byte[] _datagram = new byte[TabletLink.Length];
        private XboxFeel _feel = new XboxFeel();
        private UdpClient? _udp;
        private Thread? _thread;
        private IPEndPoint? _target;
        private string _targetText = "";
        private int _code = -1;
        private bool _closing;
        private TabletState _state = TabletState.Off;
        private string _error = "";
        private int _sentThisSecond;
        private long _secondStartedAt;
        private volatile int _perSecond;
        private int _changes;

        public TabletOutput(bool preview)
        {
            _preview = preview;
            _feed = new TabletFeed(NewSession(), () => _clock.ElapsedMilliseconds);
        }

        /// <summary>The Xbox page's effects and settings (the app's settings hold the same object).</summary>
        public XboxFeel Feel
        {
            get => _feel;
            set => _feel = value ?? new XboxFeel();
        }

        /// <summary>Why nothing is sent, or that it is.</summary>
        public TabletState State
        {
            get
            {
                lock (_gate) return _state == TabletState.Sending && _error.Length > 0 ? TabletState.Failing : _state;
            }
        }

        /// <summary>The address and port datagrams go to ("192.168.0.23:5310"), or empty.</summary>
        public string Target
        {
            get
            {
                lock (_gate) return _targetText;
            }
        }

        /// <summary>The last send error, or empty once a send works again.</summary>
        public string Error
        {
            get
            {
                lock (_gate) return _error;
            }
        }

        /// <summary>Datagrams sent in the last whole second.</summary>
        public int PacketsPerSecond => _perSecond;

        public bool Testing
        {
            get
            {
                lock (_gate) return _feed.Testing;
            }
        }

        /// <summary>Goes up whenever the status may have changed.</summary>
        public int Changes => Volatile.Read(ref _changes);

        /// <summary>
        /// The switch and the three fields as the page has them. The output runs only when it is on and all
        /// three are valid (<see cref="State"/> says which is not); a change of address or code applies to
        /// the next datagram.
        /// </summary>
        public void Configure(bool on, string address, int port, string code)
        {
            var state = TabletState.Sending;
            var normal = "";
            var pin = -1;
            if (!on) state = TabletState.Off;
            else if (string.IsNullOrWhiteSpace(address)) state = TabletState.NoAddress;
            else if (!TabletLink.TryAddress(address, out normal)) state = TabletState.BadAddress;
            else if (!TabletLink.UsablePort(port)) state = TabletState.BadPort;
            else if (string.IsNullOrWhiteSpace(code)) state = TabletState.NoCode;
            else if (!TabletLink.TryCode(code, out pin)) state = TabletState.BadCode;
            var wake = false;
            lock (_gate)
            {
                if (_closing) return;
                _state = state;
                if (state != TabletState.Sending)
                {
                    // Off, or a field wrong: the motors stop ("zero now" to the address in use, if any).
                    if (_feed.Running) _feed.Finish();
                    wake = true;
                }
                else
                {
                    var target = new IPEndPoint(IPAddress.Parse(normal), port);
                    if (_target == null || !_target.Equals(target)) _error = "";
                    _target = target;
                    _targetText = normal + ":" + port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    _code = pin;
                    if (!_preview)
                    {
                        _feed.Start();
                        EnsureThread();
                        wake = true;
                    }
                }
            }
            Interlocked.Increment(ref _changes);
            if (wake) Wake();
        }

        /// <summary>One packet of the Data Out (telemetry thread). Never throws and never touches the network: the telemetry must go on.</summary>
        public void OnPacket(Packet p, bool shiftNow)
        {
            if (_preview) return;
            var due = false;
            try
            {
                lock (_gate)
                {
                    if (!_feed.Running) return;
                    due = _feed.OnPacket(p, _feel, shiftNow);
                }
            }
            catch (Exception e)
            {
                // Whatever went wrong, the keep-alive stops with the packets and the tablet stops the motors.
                lock (_gate) _error = T.SystemError(e);
                Interlocked.Increment(ref _changes);
            }
            if (due) Wake();
        }

        /// <summary>The test pulse (four motors at 50% for 0.5 s). False when the output is not sending.</summary>
        public bool Test()
        {
            bool started;
            lock (_gate) started = !_preview && !_closing && _state == TabletState.Sending && _feed.Test();
            if (started) Wake();
            Interlocked.Increment(ref _changes);
            return started;
        }

        /// <summary>One effect with the player's settings on the tablet's controller, away from the road (ADR-0043). False when the output is not sending.</summary>
        public bool TestEffect(XboxEffect effect, int side = -1)
        {
            var feel = _feel;
            var length = LiveXbox.SampleMs(effect, feel);
            return Play(t => LiveXbox.Sample(effect, feel, Math.Min(1f, t / (float)length), t, side), length);
        }

        /// <summary>One motor of the tablet's controller, numbered as in <see cref="XboxLab.TestMotor"/>.</summary>
        public bool TestMotor(int which)
        {
            var m = XboxLab.Motor(which);
            return Play(_ => m, XboxLab.MotorTestMs);
        }

        private bool Play(Func<long, XboxMotors> at, long length)
        {
            bool started;
            lock (_gate) started = !_preview && !_closing && _state == TabletState.Sending && _feed.Play(at, length);
            if (started) Wake();
            Interlocked.Increment(ref _changes);
            return started;
        }

        // Under _gate.
        private void EnsureThread()
        {
            // A thread that ended on an error is started again.
            if (_thread != null && _thread.IsAlive) return;
            // Never bound nor read by the app: Windows gives it a port of its own on the first send.
            if (_udp == null)
            {
                _udp = new UdpClient(AddressFamily.InterNetwork);
                try
                {
                    // SIO_UDP_CONNRESET off: a tablet with the app closed answers "port unreachable", which Windows
                    // would otherwise hand back as an error on this socket. Nothing is read from it anyway.
                    _udp.Client.IOControl(unchecked((int)0x9800000C), new byte[4], null);
                }
                catch (SocketException)
                {
                    // Only the status line would show such an error, once.
                }
            }
            _thread = new Thread(Run) { IsBackground = true, Name = "Tablet vibration" };
            _thread.Start();
        }

        /// <summary>Wakes the sender thread (it may be gone once the app closes).</summary>
        private void Wake()
        {
            try
            {
                _wake.Set();
            }
            catch (ObjectDisposedException)
            {
                // Closed: nothing more to send.
            }
        }

        private void Run()
        {
            try
            {
                while (true)
                {
                    var send = false;
                    IPEndPoint? target;
                    UdpClient? udp;
                    int wait;
                    lock (_gate)
                    {
                        if (_closing && !_feed.Running) return;
                        target = _target;
                        udp = _udp;
                        if (target != null && udp != null && _code >= 0) send = _feed.Next(_code, _datagram, out _);
                        wait = WaitFor(_feed.NextDue, _clock.ElapsedMilliseconds);
                    }
                    if (send)
                    {
                        Send(udp!, target!);
                        continue;
                    }
                    // Something due that did not go is never a reason to spin.
                    _wake.WaitOne(wait == 0 ? 1 : wait);
                }
            }
            catch (Exception e)
            {
                // A thread of its own must never take the app down; the tablet stops the motors within 250 ms.
                lock (_gate)
                {
                    _error = T.SystemError(e);
                    _feed.Finish();
                }
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>The wait until <paramref name="due"/>, at most 1 s; for good while nothing is running (a change wakes the thread).</summary>
        private static int WaitFor(long due, long now)
        {
            if (due == long.MaxValue) return Timeout.Infinite;
            if (due <= now) return 0;
            return (int)Math.Min(1000, due - now);
        }

        // On the sender thread, outside _gate: a send never holds up the telemetry or the window.
        private void Send(UdpClient udp, IPEndPoint target)
        {
            string error = "";
            try
            {
                udp.Send(_datagram, TabletLink.Length, target);
            }
            catch (SocketException e)
            {
                error = T.SystemError(e);
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            var now = _clock.ElapsedMilliseconds;
            lock (_gate)
            {
                if (error.Length > 0 || _error.Length > 0)
                {
                    if (error != _error) Interlocked.Increment(ref _changes);
                    _error = error;
                }
                if (error.Length == 0) Count(now);
            }
        }

        // Under _gate.
        private void Count(long now)
        {
            if (now - _secondStartedAt >= 1000)
            {
                // Only the second just ended counts; a longer gap means nothing was sent in between.
                _perSecond = now - _secondStartedAt < 2000 ? _sentThisSecond : 0;
                _sentThisSecond = 0;
                _secondStartedAt = now;
                Interlocked.Increment(ref _changes);
            }
            _sentThisSecond++;
        }

        /// <summary>Called by the window's timer: the packets-a-second figure falls to 0 once nothing goes out.</summary>
        public void Tick()
        {
            if (_perSecond == 0) return;
            lock (_gate)
            {
                if (_clock.ElapsedMilliseconds - _secondStartedAt < 2000) return;
                _perSecond = 0;
                _sentThisSecond = 0;
            }
            Interlocked.Increment(ref _changes);
        }

        /// <summary>A random session id for this run of the app (ADR-0038: a new session replaces the old one on the tablet).</summary>
        private static uint NewSession()
        {
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToUInt32(bytes, 0);
        }

        public void Dispose()
        {
            Thread? thread;
            lock (_gate)
            {
                _closing = true;
                if (_feed.Running) _feed.Finish();
                thread = _thread;
            }
            _wake.Set();
            // The last "zero now" datagrams go (about 40 ms), then the thread ends.
            if (thread != null && !thread.Join(CloseWaitMs)) Debug.WriteLine("Tablet vibration: the last zeros did not all go out in time.");
            lock (_gate)
            {
                _udp?.Close();
                _udp = null;
            }
            if (thread == null || !thread.IsAlive) _wake.Dispose();
        }
    }
}
