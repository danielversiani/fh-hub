using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Pad
{
    /// <summary>Why the recording could not start.</summary>
    internal enum RelayProblem
    {
        None,
        /// <summary>DSX itself listens on the relay's port.</summary>
        SamePort,
        /// <summary>Another program holds the relay's port.</summary>
        PortTaken,
        Other,
    }

    /// <summary>
    /// Sits between Race Element and DSX, to learn from Race Element's trigger effects (ADR-0026; the
    /// owner, 2026-12-03). Race Element sends to <see cref="DsxCapture.RelayPort"/> instead of DSX's port,
    /// and every message is passed on unchanged both ways (<see cref="UdpRelay"/>), so the player feels
    /// exactly what they felt before. Each message is written down with the time, next to a telemetry
    /// recording of the same drive.
    /// </summary>
    /// <remarks>
    /// Nothing here writes to the controller, and the app's own live effects stand still meanwhile.
    /// Passing on comes first: a message is sent on before it is written down, and when the file cannot
    /// be written the relay goes on without it.
    /// </remarks>
    internal sealed class DsxRelay : IDisposable
    {
        /// <summary>The file stops growing here (hours of Race Element at 60 messages a second).</summary>
        public const long LogLimit = 200L * 1024 * 1024;

        private readonly TelemetryHub _hub;
        private readonly PadLab _lab;
        private readonly object _gate = new object();
        private readonly object _logGate = new object();
        private UdpRelay? _relay;
        private StreamWriter? _log;
        private long _logged;
        private bool _ownRecording;
        private int _fromRe, _fromDsx;
        private string? _lastReply;

        public DsxRelay(TelemetryHub hub, PadLab lab)
        {
            _hub = hub;
            _lab = lab;
        }

        /// <summary>DSX's settings file, where it keeps its UDP port.</summary>
        public static string PortFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DSX", "DSX_UDP_PortNumber.txt");

        /// <summary>DSX's port now, from its settings file.</summary>
        public static int ReadDsxPort() => DsxCapture.ParsePort(ReadPortFile());

        public bool Running => _relay?.Running == true;
        /// <summary>Messages from Race Element and answers from DSX in this recording (kept after it stops).</summary>
        public int FromRe => _relay?.FromClient ?? _fromRe;
        public int FromDsx => _relay?.FromTarget ?? _fromDsx;
        public DateTime StartedUtc { get; private set; }
        /// <summary>The file with Race Element's messages (kept after the relay stops, to show it).</summary>
        public string? LogPath { get; private set; }
        /// <summary>The telemetry recording of the same drive.</summary>
        public string? TelemetryPath { get; private set; }
        /// <summary>The messages could not all be written down (disk full, file too large).</summary>
        public bool LogCut { get; private set; }
        public RelayProblem Problem { get; private set; }
        public string Error { get; private set; } = "";

        /// <summary>Starts passing on and recording. False (with <see cref="Problem"/>) if it could not.</summary>
        public bool Start()
        {
            lock (_gate)
            {
                if (Running) return true;
                Problem = RelayProblem.None;
                Error = "";
                LogCut = false;
                var port = ReadDsxPort();
                if (port == DsxCapture.RelayPort)
                {
                    Problem = RelayProblem.SamePort;
                    return false;
                }
                var relay = new UdpRelay(DsxCapture.RelayPort, new IPEndPoint(IPAddress.Loopback, port), Seen);
                StartedUtc = DateTime.UtcNow;
                _ownRecording = _hub.RecordingTo == null;
                TelemetryPath = _hub.StartRecording();
                OpenLog(port);
                try
                {
                    relay.Start();
                }
                catch (SocketException e)
                {
                    CloseLog();
                    if (_ownRecording) _hub.StopRecording();
                    _ownRecording = false;
                    Problem = e.SocketErrorCode == SocketError.AddressAlreadyInUse || e.SocketErrorCode == SocketError.AccessDenied ? RelayProblem.PortTaken : RelayProblem.Other;
                    Error = e.Message;
                    return false;
                }
                _relay = relay;
                _lab.Paused = true;
                return true;
            }
        }

        /// <summary>Stops passing on; Race Element's messages then go nowhere until its port is set back.</summary>
        public void Stop()
        {
            lock (_gate)
            {
                var relay = _relay;
                if (relay == null) return;
                relay.Stop();
                _fromRe = relay.FromClient;
                _fromDsx = relay.FromTarget;
                _relay = null;
                CloseLog();
                if (_ownRecording) _hub.StopRecording();
                _ownRecording = false;
                _lab.Paused = false;
            }
        }

        public void Dispose() => Stop();

        private static string? ReadPortFile()
        {
            try
            {
                return File.Exists(PortFile) ? File.ReadAllText(PortFile) : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        // The relay's threads, after each message was passed on. DSX's answer is written only when it changed.
        private void Seen(long at, bool fromRe, byte[] data)
        {
            lock (_logGate)
            {
                if (!fromRe)
                {
                    var key = DsxCapture.ReplyKey(data, data.Length);
                    if (key == _lastReply) return;
                    _lastReply = key;
                }
                WriteLine(DsxCapture.Line(at, fromRe ? "re" : "dsx", data, data.Length));
            }
        }

        // Under _gate.
        private void OpenLog(int port)
        {
            lock (_logGate)
            {
                _logged = 0;
                _lastReply = null;
                try
                {
                    Directory.CreateDirectory(Paths.Diagnostics);
                    var name = StartedUtc.ToLocalTime().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".dsx.jsonl";
                    LogPath = Path.Combine(Paths.Diagnostics, name);
                    var stream = new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16);
                    _log = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    WriteLine(DsxCapture.Header(StartedUtc.Ticks, port, DsxCapture.RelayPort, TelemetryPath == null ? null : Path.GetFileName(TelemetryPath)));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    _log = null;
                    LogCut = true;
                    Error = e.Message;
                }
            }
        }

        private void CloseLog()
        {
            lock (_logGate)
            {
                try
                {
                    _log?.Dispose();
                }
                catch (IOException)
                {
                }
                _log = null;
            }
        }

        // Under _logGate.
        private void WriteLine(string line)
        {
            if (_log == null) return;
            try
            {
                _log.WriteLine(line);
                _logged += line.Length + 2;
                if (_logged < LogLimit) return;
            }
            catch (IOException e)
            {
                Error = e.Message;
            }
            LogCut = true;
            try
            {
                _log.Dispose();
            }
            catch (IOException)
            {
            }
            _log = null;
        }
    }
}
