using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// Receives the game's Data Out on this PC, forwards a copy to another port when asked (so SimHub
    /// and other tools keep working: only one program can listen on a port), and feeds the session.
    /// </summary>
    internal sealed class TelemetryHub : IDisposable
    {
        private readonly object _lock = new object();
        private readonly TelemetrySession _session;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private UdpClient? _listener;
        private UdpClient? _relay;
        private Thread? _receiver;
        private Thread? _demo;
        private volatile bool _demoOn;
        private readonly object _recordLock = new object();
        private FileStream? _record;

        /// <summary>A diagnostic recording stops at this size (about 4 hours of Data Out).</summary>
        public const long RecordLimit = 300L * 1024 * 1024;

        /// <param name="engines">Where learned engine curves are kept (this PC's file when null).</param>
        /// <param name="gforce">Where the G-force radar keeps each car's records (this PC's file when null).</param>
        public TelemetryHub(IReferenceStore store, LapStore laps, Core.Speedo.IEngineStore? engines = null, Core.Dynamics.IGForceStore? gforce = null)
        {
            // Best laps from before the ghost marks get their car values from the same lap's recording, when there is one.
            _session = new TelemetrySession(new FillingReferenceStore(store, laps), engines ?? new FileEngineStore(), gforce ?? new FileGForceStore());
            // Laps are kept for the 3D analysis only while recording (the owner's choice: no pile of laps nobody asked for).
            // The lap saved last (both events come on the telemetry thread), so a rewind that takes it back marks its file.
            RecordedLap? saved = null;
            _session.Laps.LapFinished += lap =>
            {
                var recording = _recordingLaps;
                if (recording) laps.Save(lap);
                saved = recording ? lap : null;
                // The records list (ADR-0036, item 8) takes every finished lap, recorded or not; the demo's never.
                if (!_demoOn) LapDone?.Invoke(lap, recording ? lap.FileName() : "");
            };
            _session.Laps.LapTakenBack += lap =>
            {
                if (!_demoOn) LapTakenBack?.Invoke(lap);
                // Its file was written before the rewind, unmarked: written again with the mark (the same name), so a
                // records list built again from the stored laps (the first time, or with records.json gone) never counts
                // it as clean. The lap given again at the line has its own file.
                if (ReferenceEquals(lap, saved))
                {
                    saved = null;
                    lap.Rewound = true;
                    laps.Save(lap);
                }
            };
        }

        /// <summary>
        /// A lap or run finished, with its file in the laps folder ("" when laps are not being recorded). Raised on the
        /// telemetry thread, inside the session's lock: a handler must be quick and must not call back into the hub.
        /// </summary>
        public event Action<RecordedLap, string>? LapDone;

        /// <summary>A rewind across the line took back a lap <see cref="LapDone"/> gave (same thread and rules).</summary>
        public event Action<RecordedLap>? LapTakenBack;

        /// <summary>The laps of other players the delta bar and the radar can compare with.</summary>
        public void SetImportedLaps(IEnumerable<LapReference> laps) => _session.Laps.SetImported(laps);

        /// <summary>The ghosts the player chose in LABS › Voltas (ADR-0029, stage 3), in their order.</summary>
        public void SetChosenGhosts(IEnumerable<LapReference> laps) => _session.Laps.SetChosen(laps);

        /// <summary>The rows of the lap being driven that LABS's live 3D view has not had yet (<see cref="LapTracker.Live"/>).</summary>
        public LiveRows ReadLive(LiveCursor seen)
        {
            lock (_lock) return _session.Laps.Live(seen);
        }

        /// <summary>
        /// The ghost the overlays follow now (the first one chosen for the track, else the reference the delta bar picks),
        /// or null outside an event or with none: the live 3D view shows its recording as the ghost when there is one.
        /// </summary>
        public LapReference? CurrentGhost()
        {
            lock (_lock) return Core.Delta.Ghosts.First(_session.Laps.State, _session.GhostKind)?.Source;
        }

        public int ListenPort { get; private set; }
        public int RelayPort { get; private set; }
        /// <summary>Set when the port could not be opened.</summary>
        public string? Error { get; private set; }
        public bool DemoOn => _demoOn;

        private volatile bool _recordingLaps;

        /// <summary>Finished laps are saved for the 3D analysis (the player starts and stops it).</summary>
        public bool RecordingLaps
        {
            get => _recordingLaps;
            set => _recordingLaps = value;
        }

        public void Start(int listenPort, int relayPort)
        {
            StopListener();
            ListenPort = listenPort;
            RelayPort = relayPort > 0 && relayPort != listenPort ? relayPort : 0;
            Error = null;
            // Windows lets a socket on 127.0.0.1 take the packets of a program already listening on
            // all addresses (SimHub does), and that program would stop receiving without a word.
            // So a port someone already has is refused, never shared.
            if (IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(e => e.Port == listenPort))
            {
                Error = T.Format("status.portBusy", listenPort);
                return;
            }
            try
            {
                // Loopback only: the game runs on this PC, and nothing outside it can send to the app.
                _listener = new UdpClient(AddressFamily.InterNetwork) { ExclusiveAddressUse = true };
                _listener.Client.Bind(new IPEndPoint(IPAddress.Loopback, listenPort));
            }
            catch (SocketException)
            {
                Error = T.Format("status.portBusy", listenPort);
                _listener?.Close();
                _listener = null;
                return;
            }
            if (RelayPort > 0) _relay = new UdpClient();
            var listener = _listener;
            var relay = _relay;
            var relayTo = new IPEndPoint(IPAddress.Loopback, RelayPort);
            _receiver = new Thread(() => Receive(listener, relay, relayTo)) { IsBackground = true, Name = "Data Out" };
            _receiver.Start();
        }

        private void Receive(UdpClient listener, UdpClient? relay, IPEndPoint relayTo)
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (true)
            {
                byte[] data;
                try
                {
                    data = listener.Receive(ref from);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException)
                {
                    // Closed by Stop, or a transient error on Windows (e.g. ICMP reset): keep going
                    // unless the socket is gone.
                    if (listener.Client == null) return;
                    continue;
                }
                if (relay != null)
                {
                    try
                    {
                        relay.Send(data, data.Length, relayTo);
                    }
                    catch (SocketException)
                    {
                        // Nobody listening on the relay port is fine.
                    }
                }
                Record(data);
                if (_demoOn) continue;
                var p = Packet.Parse(data, data.Length);
                if (p != null) Push(p);
            }
        }

        private void Push(Packet p)
        {
            var sink = PacketSink;
            bool shiftNow;
            lock (_lock)
            {
                _session.Update(p, _clock.ElapsedMilliseconds);
                shiftNow = sink != null && Core.Speedo.SpeedoMath.ShiftUp(_session.Speedo.Reading);
            }
            sink?.Invoke(p, shiftNow);
        }

        /// <summary>
        /// Also gets every packet, on the telemetry thread and outside the session's lock (the DualSense's
        /// live effects, ADR-0026), with whether the speedometer says to shift up now: full throttle at
        /// the ideal point of the engine's learned curve, a reaction time early. It must be quick and must
        /// not throw.
        /// </summary>
        public Action<Packet, bool>? PacketSink { get; set; }

        /// <summary>Which reference the ghost marks on the speedometers and pedals follow (ADR-0029; a plain value, no lock).</summary>
        public Core.Delta.GhostRef GhostKind
        {
            get => _session.GhostKind;
            set => _session.GhostKind = value;
        }

        /// <summary>Changes the session's settings (the slip warnings, the slope in the shift cues) under its lock.</summary>
        public void Configure(Action<TelemetrySession> change)
        {
            lock (_lock) change(_session);
        }

        /// <summary>The thresholds of the speedometer's lights, per car (read on the telemetry thread).</summary>
        public void SetSpeedoThresholds(Func<int, Core.Speedo.LightThresholds> thresholds)
        {
            lock (_lock) _session.Speedo.Thresholds = thresholds;
        }

        public Frame Snapshot()
        {
            Frame frame;
            lock (_lock) frame = _session.Snapshot(_clock.ElapsedMilliseconds);
            // The player's controller box (2026-12-12): the controller itself when it is read, else what the game receives.
            if (_padSource == Core.Pad.PadSourceChoice.Controller && Pad.PadReader.Shared.TryRead(out var pad))
                frame.Pad = pad.WithGame(frame.Driving ? frame.Packet : null);
            return frame;
        }

        private volatile Core.Pad.PadSourceChoice _padSource = Core.Pad.PadSourceChoice.Controller;

        /// <summary>
        /// Where the player's controller box takes its inputs (its option; a plain value, set from any thread):
        /// the physical controller while <see cref="Pad.PadReader.Shared"/> runs and reads one, else (and for
        /// <see cref="Core.Pad.PadSourceChoice.Game"/>) what the game receives, from the Data Out.
        /// </summary>
        public Core.Pad.PadSourceChoice PadSource
        {
            get => _padSource;
            set => _padSource = value;
        }

        private volatile Core.Hud.HudRace? _race;

        /// <summary>
        /// What the championship says of the race being driven (its laps, circuit or sprint), for the boxes
        /// that stand in for the game's HUD: set by the overlays at every tick, null when not known. The demo
        /// drive has its own while it runs.
        /// </summary>
        public Core.Hud.HudRace? HudRace
        {
            get => _race;
            set
            {
                _race = value;
                if (!_demoOn) _session.HudRace = value;
            }
        }

        private volatile TrackState? _track;

        /// <summary>The condition of the track of the event on now or about to start (ADR-0042), for the laps; none during the demo.</summary>
        public TrackState? Track
        {
            get => _track;
            set
            {
                _track = value;
                _session.Laps.Track = _demoOn ? null : value;
            }
        }

        /// <summary>The tune on a build (ADR-0042): the laps driven with it are marked with it; its engine curve is its own only when the app is sure.</summary>
        public void SetTune(string build, Core.Garage.TuneStamp? tune)
        {
            lock (_lock)
            {
                _session.Laps.SetTune(build, tune);
                _session.Speedo.Engines.SetTune(build, tune != null && tune.Sure ? tune.Id : null);
            }
        }

        /// <summary>The demo's race: three laps of the made-up circuit, which counts metres (<see cref="SyntheticDrive.LapLength"/>).</summary>
        private static readonly Core.Hud.HudRace DemoRace = new Core.Hud.HudRace(3, true, SyntheticDrive.LapLength);

        /// <summary>Made-up laps at the game's pace, to try the boxes without the game.</summary>
        public void SetDemo(bool on)
        {
            if (on == _demoOn) return;
            _demoOn = on;
            // A plain value the session reads under its lock (HudRace is immutable).
            _session.HudRace = on ? DemoRace : _race;
            _session.Laps.Track = on ? null : _track;
            if (!on) return;
            _demo = new Thread(DemoLoop) { IsBackground = true, Name = "Demo" };
            _demo.Start();
        }

        private void DemoLoop()
        {
            uint clock = 1000;
            var timer = Stopwatch.StartNew();
            long next = 0;
            while (_demoOn)
            {
                foreach (var p in SyntheticDrive.Event(3, paceGain: 0.015f, carOrdinal: SyntheticDrive.DemoCar, startClockMs: clock))
                {
                    if (!_demoOn) return;
                    Push(p);
                    clock = p.TimestampMs;
                    next += 1000 / SyntheticDrive.Rate;
                    var wait = next - timer.ElapsedMilliseconds;
                    if (wait > 0) Thread.Sleep((int)wait);
                }
                // A short pause in the menus between events.
                for (var i = 0; i < SyntheticDrive.Rate * 2 && _demoOn; i++)
                {
                    Push(SyntheticDrive.Menu(clock));
                    Thread.Sleep(1000 / SyntheticDrive.Rate);
                }
                next = timer.ElapsedMilliseconds;
            }
        }

        /// <summary>The last car driven, from the Data Out (null before the first drive).</summary>
        public Packet? LastCar()
        {
            lock (_lock) return _session.LastCar;
        }

        /// <summary>The diagnostic recording being written, or null.</summary>
        public string? RecordingTo { get; private set; }

        /// <summary>
        /// Starts writing every packet as it arrives, untouched, to a file in the diagnostics folder, so
        /// what the game really sends (in a pause, a rewind, free roam) can be studied. Only on this PC.
        /// Format: "FPDIAG01", then per packet the UTC time in .NET ticks (8 bytes), the length (2 bytes)
        /// and the bytes, little-endian.
        /// </summary>
        public string StartRecording()
        {
            lock (_recordLock)
            {
                if (_record != null && RecordingTo != null) return RecordingTo;
                Directory.CreateDirectory(Paths.Diagnostics);
                var path = Path.Combine(Paths.Diagnostics, DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".fpdiag");
                _record = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16);
                var magic = System.Text.Encoding.ASCII.GetBytes("FPDIAG01");
                _record.Write(magic, 0, magic.Length);
                RecordingTo = path;
                return path;
            }
        }

        public void StopRecording()
        {
            lock (_recordLock)
            {
                _record?.Dispose();
                _record = null;
                RecordingTo = null;
            }
        }

        private void Record(byte[] data)
        {
            lock (_recordLock)
            {
                if (_record == null) return;
                try
                {
                    _record.Write(BitConverter.GetBytes(DateTime.UtcNow.Ticks), 0, 8);
                    _record.Write(BitConverter.GetBytes((ushort)data.Length), 0, 2);
                    _record.Write(data, 0, data.Length);
                    if (_record.Length < RecordLimit) return;
                }
                catch (IOException)
                {
                    // A full disk ends the recording; the game goes on.
                }
                _record.Dispose();
                _record = null;
                RecordingTo = null;
            }
        }

        private void StopListener()
        {
            _listener?.Close();
            _listener = null;
            _relay?.Close();
            _relay = null;
            _receiver = null;
        }

        /// <summary>A copy of the engine curve of the last car driven, or null.</summary>
        public Core.Speedo.EngineCurve? Engine()
        {
            lock (_lock) return _session.Speedo.Engines.Current?.Copy();
        }

        /// <summary>Starts a build's engine curve again.</summary>
        public void ForgetEngine(string key)
        {
            lock (_lock) _session.Speedo.Engines.Forget(key);
        }

        /// <summary>
        /// Clears the G-force radar's records of one car (its peaks, envelope and driving time) and writes
        /// the file: the car the player confirmed, even if the game changed car since.
        /// </summary>
        public void ResetGForceCar(int car)
        {
            lock (_lock) _session.GForce.ResetCar(car);
        }

        public void Dispose()
        {
            _demoOn = false;
            StopListener();
            StopRecording();
            lock (_lock)
            {
                _session.Speedo.Engines.Flush();
                _session.GForce.Flush();
            }
        }
    }
}
