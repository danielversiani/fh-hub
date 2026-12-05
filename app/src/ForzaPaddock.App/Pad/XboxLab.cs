using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;
using Windows.Gaming.Input;

namespace ForzaPaddock.App.Pad
{
    /// <summary>One Xbox controller as Windows sees it.</summary>
    internal sealed class XboxPadInfo
    {
        public string Name = "";
        public bool Wireless;
        public ushort Vendor, Product;
    }

    /// <summary>
    /// The Xbox controller's four motors (ADR-0028), through Windows.Gaming.Input, which reaches them
    /// with the game in front (the owner's test, 2026-12-04). The test buttons move a motor only when the
    /// player asks; the live effects follow the car from the Data Out once the player turns them on.
    /// Nothing is written when the app opens. The four motors are stopped in the menus and pauses,
    /// after <see cref="StaleMs"/> without telemetry, when the live effects are turned off and when the
    /// app closes, if this app had set them. One command sets all four motors, so the game's own
    /// vibration must be off: the last one to write wins. While a motor should be on, it is sent again
    /// with every packet (and every step of a test), so a write from elsewhere does not hold it off:
    /// in the owner's first drive (2026-12-04) the tests moved the motors and the live effects, sent
    /// on change and once a second, did not.
    /// </summary>
    /// <remarks>
    /// Threads: the window's thread runs the tests' start and <see cref="Tick"/>; the telemetry thread
    /// runs <see cref="OnPacket"/>; a test plays on a task of its own; Windows tells about controllers
    /// coming and going on its own threads. Everything that writes is under one lock. In --preview the
    /// controllers are never touched, so the pictures are the same on every PC.
    /// </remarks>
    internal sealed class XboxLab : IDisposable
    {
        /// <summary>No packet for this long: the game was closed or stopped sending.</summary>
        public const long StaleMs = 2000;
        /// <summary>How long one motor's test lasts.</summary>
        public const long MotorTestMs = 1200;
        /// <summary>A test's steps (the motors take about this long to spin up anyway).</summary>
        private const int TestStepMs = 15;

        private readonly object _gate = new object();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly LiveXbox _live = new LiveXbox();
        private readonly XboxLog _log;
        private readonly bool _preview;
        private List<Gamepad> _pads = new List<Gamepad>();
        private XboxFeel _feel = new XboxFeel();
        private XboxMotors _sent = XboxMotors.Off;
        private bool _wrote;
        private long _lastPacket = long.MinValue;
        private CancellationTokenSource? _test;
        private int _changes;
        private bool _started;

        public XboxLab(bool preview)
        {
            _preview = preview;
            _log = new XboxLog(preview);
        }

        /// <summary>The diagnostic log (one line a second while the live effects run).</summary>
        public XboxLog Log => _log;

        /// <summary>The controllers found (read from any thread: a new list each time it changes).</summary>
        public IReadOnlyList<XboxPadInfo> Pads { get; private set; } = new XboxPadInfo[0];

        /// <summary>Whether the list was read at least once.</summary>
        public bool Looked { get; private set; }

        /// <summary>What the motors were last told.</summary>
        public XboxMotors Sent => _sent;

        /// <summary>Goes up whenever what the page shows may have changed.</summary>
        public int Changes => Volatile.Read(ref _changes);

        /// <summary>The last error, or empty.</summary>
        public string Error { get; private set; } = "";

        /// <summary>True while live packets come in with a car on the road.</summary>
        public bool LiveDriving { get; private set; }

        /// <summary>A test is playing.</summary>
        public bool Testing => _test != null;

        /// <summary>The player's choices (the app's settings hold the same object).</summary>
        public XboxFeel Feel
        {
            get => _feel;
            set => _feel = value ?? new XboxFeel();
        }

        /// <summary>
        /// Starts listening for controllers (reads only). Windows fills its list a moment after the first
        /// touch and says when, so the page shows the controller once it is known.
        /// </summary>
        public void Start()
        {
            if (_preview || _started) return;
            _started = true;
            try
            {
                Gamepad.GamepadAdded += (s, e) => Refresh();
                Gamepad.GamepadRemoved += (s, e) => Refresh();
                Refresh();
                if (_feel.live) _log.Note("live effects on (from the settings); " + XboxLog.Describe(_feel), arm: true);
            }
            catch (Exception e)
            {
                Error = e.Message;
                Looked = true;
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>Reads the list of controllers again.</summary>
        public void Refresh()
        {
            if (_preview) return;
            try
            {
                var pads = Gamepad.Gamepads.ToList();
                var infos = pads.Select(Describe).ToArray();
                lock (_gate) _pads = pads;
                Pads = infos;
                Error = "";
                _log.Note("controllers: " + infos.Length + (infos.Length == 0 ? "" : " - " + string.Join("; ", infos.Select(i =>
                    string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} ({1:X4}:{2:X4}, {3})", i.Name, i.Vendor, i.Product, i.Wireless ? "wireless" : "cable")))));
            }
            catch (Exception e)
            {
                Error = e.Message;
                _log.Note("controller list failed: " + e.Message);
            }
            Looked = true;
            Interlocked.Increment(ref _changes);
        }

        private static XboxPadInfo Describe(Gamepad pad)
        {
            var info = new XboxPadInfo { Name = "Xbox" };
            try
            {
                var raw = RawGameController.FromGameController(pad);
                if (raw != null)
                {
                    info.Name = string.IsNullOrWhiteSpace(raw.DisplayName) ? "Xbox" : raw.DisplayName;
                    info.Wireless = raw.IsWireless;
                    info.Vendor = raw.HardwareVendorId;
                    info.Product = raw.HardwareProductId;
                }
            }
            catch (Exception)
            {
                // The name is only for the page.
            }
            return info;
        }

        /// <summary>Turns the live effects on or off; off stops what they set.</summary>
        public void SetLive(bool on)
        {
            _feel.live = on;
            _log.Note(on ? "live effects on; " + XboxLog.Describe(_feel) : "live effects off", arm: true);
            if (!on)
                lock (_gate)
                {
                    LiveDriving = false;
                    if (!Testing && !_sent.IsOff) Write(XboxMotors.Off);
                }
            Interlocked.Increment(ref _changes);
        }

        /// <summary>Stops all four motors (and any test). False if there is no controller.</summary>
        public bool Stop()
        {
            _log.Note("stop button", arm: true);
            lock (_gate)
            {
                EndTest();
                return Write(XboxMotors.Off);
            }
        }

        /// <summary>One motor (0 left trigger, 1 right trigger, 2 left grip, 3 right grip, 4 all four) for <see cref="MotorTestMs"/>.</summary>
        public bool TestMotor(int which)
        {
            var m = which switch
            {
                0 => new XboxMotors(0f, 0f, 0.8f, 0f),
                1 => new XboxMotors(0f, 0f, 0f, 0.8f),
                2 => new XboxMotors(0.8f, 0f, 0f, 0f),
                3 => new XboxMotors(0f, 0.8f, 0f, 0f),
                _ => new XboxMotors(0.8f, 0.8f, 0.8f, 0.8f),
            };
            _log.Note("test motor " + which + ": " + m, arm: true);
            return Play(_ => m, MotorTestMs);
        }

        /// <summary>One live effect with the player's settings, away from the road (side −1 or 1 for the kerb).</summary>
        public bool TestEffect(XboxEffect effect, int side = -1)
        {
            var feel = _feel;
            var length = LiveXbox.SampleMs(effect);
            _log.Note("test " + effect + (effect == XboxEffect.Kerbs ? (side < 0 ? " left" : " right") : ""), arm: true);
            return Play(t => LiveXbox.Sample(effect, feel, Math.Min(1f, t / (float)length), t, side), length);
        }

        /// <summary>Plays a test on a task of its own, writing every few milliseconds, then stops the motors.</summary>
        private bool Play(Func<long, XboxMotors> at, long length)
        {
            CancellationTokenSource test;
            lock (_gate)
            {
                if (_pads.Count == 0) return false;
                EndTest();
                test = new CancellationTokenSource();
                _test = test;
            }
            Interlocked.Increment(ref _changes);
            var token = test.Token;
            Task.Run(async () =>
            {
                var start = _clock.ElapsedMilliseconds;
                while (!token.IsCancellationRequested)
                {
                    var t = _clock.ElapsedMilliseconds - start;
                    if (t >= length) break;
                    lock (_gate)
                    {
                        if (token.IsCancellationRequested) break;
                        var m = at(t);
                        if (!m.IsOff || !m.Equals(_sent)) Write(m);
                    }
                    await Task.Delay(TestStepMs).ConfigureAwait(false);
                }
                lock (_gate)
                {
                    if (_test != test) return;
                    _test = null;
                    Write(XboxMotors.Off);
                }
                test.Dispose();
                Interlocked.Increment(ref _changes);
            });
            return true;
        }

        // Under _gate.
        private void EndTest()
        {
            if (_test == null) return;
            _test.Cancel();
            _test = null;
        }

        /// <summary>One packet of the Data Out (telemetry thread). Never throws: the telemetry must go on.</summary>
        public void OnPacket(Packet p, bool shiftNow)
        {
            var feel = _feel;
            if (_preview || !feel.live) return;
            try
            {
                var now = _clock.ElapsedMilliseconds;
                lock (_gate)
                {
                    if (!feel.live) return;
                    Interlocked.Exchange(ref _lastPacket, now);
                    if (LiveDriving != p.HasCar)
                    {
                        LiveDriving = p.HasCar;
                        Interlocked.Increment(ref _changes);
                    }
                    var m = _live.Update(p, feel, now, shiftNow);
                    _log.Packet(p, shiftNow, m, now);
                    // A test being played keeps the motors until it ends.
                    if (Testing)
                    {
                        _log.Held();
                        return;
                    }
                    if (_pads.Count == 0)
                    {
                        _log.NoPad();
                        return;
                    }
                    // While a motor is on, every packet sends it again: a write from elsewhere (the game)
                    // would otherwise hold it off until the next change.
                    if (!m.IsOff || !m.Equals(_sent))
                    {
                        var ok = Write(m);
                        _log.Sent(ok, ok ? "" : Error);
                    }
                }
            }
            catch (Exception e)
            {
                Error = e.Message;
                _log.Note("live effects failed: " + e.Message);
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>The window's timer: stops the motors when the telemetry stops, and writes the log.</summary>
        /// <param name="gameInFront">The game's window is in front (for the log).</param>
        public void Tick(bool gameInFront)
        {
            _log.Flush(_clock.ElapsedMilliseconds, gameInFront);
            if (!_feel.live) return;
            var last = Interlocked.Read(ref _lastPacket);
            if (last == long.MinValue || _clock.ElapsedMilliseconds - last < StaleMs) return;
            Interlocked.Exchange(ref _lastPacket, long.MinValue);
            _log.Note("no telemetry for " + StaleMs / 1000 + " s: motors stopped");
            lock (_gate)
            {
                LiveDriving = false;
                if (!Testing && !_sent.IsOff) Write(XboxMotors.Off);
            }
            Interlocked.Increment(ref _changes);
        }

        // Under _gate. False if there was no controller to take it.
        private bool Write(XboxMotors m)
        {
            if (_pads.Count == 0) return false;
            var vibration = new GamepadVibration
            {
                LeftMotor = m.LeftMotor,
                RightMotor = m.RightMotor,
                LeftTrigger = m.LeftTrigger,
                RightTrigger = m.RightTrigger,
            };
            var any = false;
            foreach (var pad in _pads)
            {
                try
                {
                    pad.Vibration = vibration;
                    any = true;
                }
                catch (Exception e)
                {
                    // Unplugged between the list and now: Windows says so and the list is read again.
                    Error = e.Message;
                }
            }
            if (!any) return false;
            var changedShown = _sent.IsOff != m.IsOff;
            _sent = m;
            _wrote = true;
            if (changedShown) Interlocked.Increment(ref _changes);
            return true;
        }

        public void Dispose()
        {
            lock (_gate)
            {
                EndTest();
                if (_wrote && !_sent.IsOff) Write(XboxMotors.Off);
            }
            _log.Flush(_clock.ElapsedMilliseconds, false);
        }
    }
}
