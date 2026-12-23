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
    /// <summary>One Xbox controller as Windows.Gaming.Input lists it (for its name and whether it is wireless).</summary>
    internal sealed class XboxPadInfo
    {
        public string Name = "";
        public bool Wireless;
        public ushort Vendor, Product;
    }

    /// <summary>
    /// The Xbox controller's four motors (ADR-0028, ADR-0034). The test buttons move a motor only when the
    /// player asks; the live effects follow the car from the Data Out once the player turns them on. Both
    /// only post what the motors should do to the <see cref="XboxPump"/>, whose own thread writes the
    /// rumble report to the controller, resending it every 1–3 ms while a motor is on: the game writes
    /// its own rumble whenever the player touches the controller, and a fast resend wins (2026-12-12).
    /// Windows.Gaming.Input is kept only for the controllers' names, the wired/wireless flag and the
    /// added/removed events: its own vibration reaches the motors only with this app in front.
    /// </summary>
    /// <remarks>
    /// <para>Nothing is written when the app opens: the pump, which opens the controllers, starts when the
    /// live effects are on or a test is pressed. The four motors are stopped in the menus and pauses,
    /// after <see cref="StaleMs"/> without telemetry, when the live effects are turned off, by the stop
    /// button, at the end of a test and when the app closes.</para>
    /// <para>Threads: the window's thread runs the buttons and <see cref="Tick"/>; the telemetry thread
    /// runs <see cref="OnPacket"/>; a test plays on a task of its own; Windows tells about controllers
    /// coming and going on its own threads. None of them touches a controller. In --preview nothing
    /// touches a controller or Windows' controller APIs, and the page shows a fixed example.</para>
    /// </remarks>
    internal sealed class XboxLab : IDisposable
    {
        /// <summary>No packet for this long: the game was closed or stopped sending.</summary>
        public const long StaleMs = 2000;
        /// <summary>How long one motor's test lasts.</summary>
        public const long MotorTestMs = 1200;
        /// <summary>The test with the game in front: seconds to get to the game, then each motor this long.</summary>
        public const int GameTestWaitS = 8;
        public const long GameTestStepMs = 1500;
        /// <summary>The test with the game in front has four steps, then this one: done.</summary>
        public const int GameTestDone = 5;
        /// <summary>A test's steps (the motors take about this long to spin up anyway).</summary>
        private const int TestStepMs = 15;
        private const float TestLevel = 0.8f;
        private static readonly string[] MotorNames = { "left trigger", "right trigger", "left grip", "right grip", "all four" };

        private readonly object _gate = new object();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly LiveXbox _live = new LiveXbox();
        private readonly XboxLog _log;
        private readonly bool _preview;
        private XboxPump? _pump;
        private XboxFeel _feel = new XboxFeel();
        private XboxMotors _posted = XboxMotors.Off;
        private long _lastPacket = long.MinValue;
        private CancellationTokenSource? _test;
        private int _changes;
        private bool _started;
        private volatile bool _gameInFront;
        private volatile int _gameTestLeft;
        private volatile int _gameTestStep;
        // The settings line last written to the log (window's thread), and when it was last compared.
        private string? _described;
        private long _describedAt = long.MinValue;

        public XboxLab(bool preview)
        {
            _preview = preview;
            _log = new XboxLog(preview);
            if (!preview) return;
            // --preview: one controller on the adapter, idle, so the pictures are the same on every PC.
            Pads = new[] { new XboxPadInfo { Name = "Xbox Elite Series 2", Wireless = true, Vendor = 0x045E, Product = 0x0B00 } };
            Looked = true;
        }

        /// <summary>The diagnostic log (per second while the live effects run and while the motors are written).</summary>
        public XboxLog Log => _log;

        /// <summary>The controllers Windows.Gaming.Input lists (read from any thread: a new list each time it changes).</summary>
        public IReadOnlyList<XboxPadInfo> Pads { get; private set; } = new XboxPadInfo[0];

        /// <summary>Whether the list was read at least once.</summary>
        public bool Looked { get; private set; }

        /// <summary>What the motors were last told.</summary>
        public XboxMotors Sent => _posted;

        /// <summary>Goes up whenever what the page shows may have changed.</summary>
        public int Changes => Volatile.Read(ref _changes) + (_pump?.Changes ?? 0);

        /// <summary>The last error, or empty.</summary>
        public string Error { get; private set; } = "";

        /// <summary>True while live packets come in with a car on the road.</summary>
        public bool LiveDriving { get; private set; }

        /// <summary>A test is playing.</summary>
        public bool Testing => _test != null;

        /// <summary>The test with the game in front: seconds left before it starts (0 when not counting).</summary>
        public int GameTestLeft => _gameTestLeft;

        /// <summary>The test with the game in front: 1–4 the motor playing, <see cref="GameTestDone"/> when it ended, else 0.</summary>
        public int GameTestStep => _gameTestStep;

        /// <summary>The way to the controllers in use, or null before the app first opened them.</summary>
        public XboxPath? Path
        {
            get
            {
                if (_preview) return XboxPath.Report;
                var view = _pump?.View;
                return view != null && view.Scanned ? view.Path : (XboxPath?)null;
            }
        }

        /// <summary>
        /// How the controller in use is connected, or null when not known yet. Bluetooth comes from its
        /// device path; the adapter and the cable from Windows.Gaming.Input's "wireless" of the same controller.
        /// </summary>
        public XboxLink? Link
        {
            get
            {
                if (_preview) return XboxLink.Adapter;
                var view = _pump?.View;
                if (view == null || !view.Scanned || view.Pads == 0) return null;
                return XboxReport.Refine(view.Link, WirelessOf(view));
            }
        }

        /// <summary>The Windows error of a controller that would not open (5 or 32: another program took or hid it), else 0.</summary>
        public int OpenError => _preview ? 0 : _pump?.View.OpenError ?? 0;

        private bool? WirelessOf(XboxPumpView view)
        {
            var pads = Pads;
            foreach (var p in pads)
                if (p.Vendor == view.Vendor && p.Product == view.Product) return p.Wireless;
            // On the cable the device names a product of its own (02FF for the owner's Elite 2): with one
            // controller on each side, they are the same one.
            if (pads.Count == 1 && view.Pads == 1) return pads[0].Wireless;
            return null;
        }

        /// <summary>A controller to send to, as far as the app knows (the list, or what the pump found).</summary>
        private bool AnyPad
        {
            get
            {
                if (Pads.Count > 0 || Error.Length > 0) return true;
                var view = _pump?.View;
                return view != null && (view.Pads > 0 || view.Slots > 0);
            }
        }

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
            }
            catch (Exception e)
            {
                Error = T.SystemError(e);
                Looked = true;
                Interlocked.Increment(ref _changes);
            }
            if (_feel.live)
            {
                _described = XboxLog.Describe(_feel);
                _log.Note("live effects on (from the settings); " + _described, arm: true);
                lock (_gate) EnsurePump();
            }
        }

        /// <summary>Reads the list of controllers again; the pump, if running, looks for their devices again too.</summary>
        public void Refresh()
        {
            if (_preview) return;
            try
            {
                var pads = Gamepad.Gamepads.ToList();
                var infos = pads.Select(Describe).ToArray();
                Pads = infos;
                Error = "";
                _log.Note("controllers listed by Windows: " + infos.Length + (infos.Length == 0 ? "" : " - " + string.Join("; ", infos.Select(i =>
                    string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:X4}:{1:X4} {2}", i.Vendor, i.Product, i.Wireless ? "wireless" : "wired")))));
            }
            catch (Exception e)
            {
                Error = T.SystemError(e);
                _log.Note("controller list failed: 0x" + e.HResult.ToString("X8", System.Globalization.CultureInfo.InvariantCulture));
            }
            Looked = true;
            _pump?.Rescan("the controller list changed or the player searched");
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
            _described = on ? XboxLog.Describe(_feel) : null;
            _log.Note(on ? "live effects on; " + _described : "live effects off", arm: true);
            lock (_gate)
            {
                if (on) EnsurePump();
                else
                {
                    LiveDriving = false;
                    if (!Testing && !_posted.IsOff) Post(XboxMotors.Off, "live effects off");
                }
            }
            Interlocked.Increment(ref _changes);
        }

        /// <summary>XInput only: the trigger effects go to the grips (on) or are left out (off).</summary>
        public void SetFold(bool on)
        {
            _feel.foldTriggers = on;
            _log.Note("trigger effects on the grips (XInput only): " + (on ? "on" : "off"), arm: true);
            var pump = _pump;
            if (pump != null) pump.FoldTriggers = on;
        }

        /// <summary>Stops all four motors (and any test). False if there is no controller.</summary>
        public bool Stop()
        {
            _log.Note("stop button", arm: true);
            lock (_gate)
            {
                EndTest();
                // Before the app ever wrote to a controller there is nothing of its own to stop.
                if (_pump != null) Post(XboxMotors.Off, "stop button", force: true);
            }
            Interlocked.Increment(ref _changes);
            return AnyPad;
        }

        /// <summary>One motor (0 left trigger, 1 right trigger, 2 left grip, 3 right grip, 4 all four) for <see cref="MotorTestMs"/>.</summary>
        public bool TestMotor(int which)
        {
            var m = Motor(which);
            _log.Note("test motor " + which + " (" + MotorNames[Math.Max(0, Math.Min(4, which))] + "): " + m, arm: true);
            return Play(_ => m, MotorTestMs);
        }

        /// <summary>The motors of one motor's test (the tablet plays the same).</summary>
        internal static XboxMotors Motor(int which) => which switch
        {
            0 => new XboxMotors(0f, 0f, TestLevel, 0f),
            1 => new XboxMotors(0f, 0f, 0f, TestLevel),
            2 => new XboxMotors(TestLevel, 0f, 0f, 0f),
            3 => new XboxMotors(0f, TestLevel, 0f, 0f),
            _ => new XboxMotors(TestLevel, TestLevel, TestLevel, TestLevel),
        };

        /// <summary>One live effect with the player's settings, away from the road (side −1 or 1 for the kerb).</summary>
        public bool TestEffect(XboxEffect effect, int side = -1)
        {
            var feel = _feel;
            var length = LiveXbox.SampleMs(effect, feel);
            _log.Note("test " + effect + (effect == XboxEffect.Kerbs ? (side < 0 ? " left" : " right") : effect == XboxEffect.ShiftCue ? " on " + feel.Cue : ""), arm: true);
            return Play(t => LiveXbox.Sample(effect, feel, Math.Min(1f, t / (float)length), t, side), length);
        }

        /// <summary>
        /// The test with the game in front: <see cref="GameTestWaitS"/> seconds to get to the game, then
        /// the left trigger, the right trigger, the left grip and the right grip, each for
        /// <see cref="GameTestStepMs"/> after a beep. The log notes each step and whether the game was in front.
        /// </summary>
        public bool TestInGame()
        {
            _log.Note("test with the game in front: " + GameTestWaitS + " s to get to the game, then each motor for " + GameTestStepMs + " ms", arm: true);
            return RunTest(async token =>
            {
                for (var s = GameTestWaitS; s > 0; s--)
                {
                    _gameTestLeft = s;
                    Interlocked.Increment(ref _changes);
                    await Task.Delay(1000, token).ConfigureAwait(false);
                }
                _gameTestLeft = 0;
                for (var i = 0; i < 4; i++)
                {
                    _gameTestStep = i + 1;
                    Interlocked.Increment(ref _changes);
                    Beep();
                    token.ThrowIfCancellationRequested();
                    _log.Note("test with the game in front, step " + (i + 1) + " (" + MotorNames[i] + "): game in front " + (_gameInFront ? "yes" : "no"));
                    var m = Motor(i);
                    var start = _clock.ElapsedMilliseconds;
                    while (_clock.ElapsedMilliseconds - start < GameTestStepMs)
                    {
                        if (!PostTest(m, token, "test")) return;
                        await Task.Delay(TestStepMs, token).ConfigureAwait(false);
                    }
                    // A short pause between motors, so each one is felt on its own.
                    if (!PostTest(XboxMotors.Off, token, "test step ended")) return;
                    await Task.Delay(400, token).ConfigureAwait(false);
                }
                _gameTestStep = GameTestDone;
                _log.Note("test with the game in front: done, game in front " + (_gameInFront ? "yes" : "no"));
            });
        }

        private static void Beep()
        {
            try
            {
                Console.Beep(988, 110);
            }
            catch (Exception e) when (e is InvalidOperationException || e is PlatformNotSupportedException || e is System.Security.HostProtectionException)
            {
                // No beep: the page and the log still say which motor plays.
            }
        }

        /// <summary>Plays a test, posting every few milliseconds.</summary>
        private bool Play(Func<long, XboxMotors> at, long length) => RunTest(async token =>
        {
            var start = _clock.ElapsedMilliseconds;
            while (!token.IsCancellationRequested)
            {
                var t = _clock.ElapsedMilliseconds - start;
                if (t >= length) break;
                if (!PostTest(at(t), token, "test")) break;
                await Task.Delay(TestStepMs, token).ConfigureAwait(false);
            }
        });

        /// <summary>Runs a test on a task of its own, then stops the motors. False when there is no controller.</summary>
        private bool RunTest(Func<CancellationToken, Task> body)
        {
            if (_preview || !AnyPad) return false;
            CancellationTokenSource test;
            lock (_gate)
            {
                EnsurePump();
                EndTest();
                test = new CancellationTokenSource();
                _test = test;
                if (!_posted.IsOff) Post(XboxMotors.Off, "test start");
            }
            Interlocked.Increment(ref _changes);
            var token = test.Token;
            Task.Run(async () =>
            {
                try
                {
                    await body(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Stopped, or another test took over.
                }
                catch (Exception e)
                {
                    // Whatever went wrong, the motors still stop below.
                    _log.Note("test failed: " + e.GetType().Name);
                }
                lock (_gate)
                {
                    if (_test != test) return;
                    _test = null;
                    Post(XboxMotors.Off, "test ended");
                }
                test.Dispose();
                Interlocked.Increment(ref _changes);
            });
            return true;
        }

        /// <summary>Posts a test's motors unless the test was stopped. False when it was.</summary>
        private bool PostTest(XboxMotors m, CancellationToken token, string reason)
        {
            lock (_gate)
            {
                if (token.IsCancellationRequested) return false;
                if (!m.IsOff || !m.Equals(_posted)) Post(m, reason);
                return true;
            }
        }

        // Under _gate.
        private void EndTest()
        {
            _gameTestLeft = 0;
            _gameTestStep = 0;
            if (_test == null) return;
            _test.Cancel();
            _test = null;
        }

        /// <summary>One packet of the Data Out (telemetry thread). Never throws and never waits on a controller: the telemetry must go on.</summary>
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
                    _log.Packet(p, shiftNow, m, now, _live.Slip);
                    // A test being played keeps the motors until it ends.
                    if (Testing)
                    {
                        _log.Held();
                        return;
                    }
                    // While a motor is on, every packet posts it again: if the posts stop for 2 s with a
                    // motor on, the pump stops the motors by itself.
                    if (!m.IsOff || !m.Equals(_posted))
                    {
                        Post(m, m.IsOff ? (p.HasCar ? "effects ended" : "menu or pause") : "live");
                        _log.Posted();
                    }
                }
            }
            catch (Exception e)
            {
                Error = T.SystemError(e);
                _log.Note("live effects failed: " + e.GetType().Name);
                Interlocked.Increment(ref _changes);
            }
        }

        /// <summary>The window's timer: stops the motors when the telemetry stops, and writes the log.</summary>
        /// <param name="gameInFront">The game's window is in front (for the log and the test with the game in front).</param>
        public void Tick(bool gameInFront)
        {
            _gameInFront = gameInFront;
            var pump = _pump;
            if (pump != null) pump.GameInFront = gameInFront;
            NoteChangedSettings();
            _log.Flush(_clock.ElapsedMilliseconds, gameInFront);
            if (!_feel.live) return;
            var last = Interlocked.Read(ref _lastPacket);
            if (last == long.MinValue || _clock.ElapsedMilliseconds - last < StaleMs) return;
            Interlocked.Exchange(ref _lastPacket, long.MinValue);
            _log.Note("no telemetry for " + StaleMs / 1000 + " s: motors stopped");
            lock (_gate)
            {
                LiveDriving = false;
                if (!Testing && !_posted.IsOff) Post(XboxMotors.Off, "no telemetry");
            }
            Interlocked.Increment(ref _changes);
        }

        /// <summary>
        /// Writes the settings line again when it changed while the live effects run (a slider on the page, a feel
        /// preset, the automatic switch), at most once a second, so each second's slip stages in the log can be
        /// matched to the sensitivity and pedal that made them.
        /// </summary>
        private void NoteChangedSettings()
        {
            var feel = _feel;
            if (!feel.live) return;
            var now = _clock.ElapsedMilliseconds;
            if (_describedAt != long.MinValue && now - _describedAt < 1000) return;
            _describedAt = now;
            var line = XboxLog.Describe(feel);
            if (line == _described) return;
            _log.Note((_described == null ? "" : "settings changed; ") + line);
            _described = line;
        }

        // Under _gate. The pump opens the controllers: only once the live effects are on or a test is pressed.
        private XboxPump? EnsurePump()
        {
            if (_preview) return null;
            if (_pump == null)
            {
                _pump = new XboxPump(_log, _feel.foldTriggers) { GameInFront = _gameInFront };
                Interlocked.Increment(ref _changes);
            }
            return _pump;
        }

        // Under _gate. A zero before the pump exists is skipped: the app never wrote anything to stop.
        private void Post(XboxMotors m, string reason, bool force = false)
        {
            var pump = _pump ?? (m.IsOff ? null : EnsurePump());
            if (pump == null) return;
            pump.Post(m, reason, force);
            var shownChanged = _posted.IsOff != m.IsOff;
            _posted = m;
            if (shownChanged) Interlocked.Increment(ref _changes);
        }

        public void Dispose()
        {
            lock (_gate) EndTest();
            // Zero, waited for up to 300 ms, then the pump's thread stops and the controllers close.
            _pump?.Dispose();
            _log.Flush(_clock.ElapsedMilliseconds, false);
        }
    }
}
