using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The DualSense's part of the vibration page (ADR-0026, ADR-0043): its effects on the triggers and on the body, how it is
    /// connected, "test on change" and the first steps. Nothing reaches the controller until the player presses a button or
    /// turns the vibration on.
    /// </summary>
    internal sealed class PadFeelSide : FeelSide
    {
        private readonly PadLab _lab;
        private readonly Toggle _live = new Toggle(T.Get("feel.on"), T.Get("feel.on.help.pad"));
        private readonly SliderRow _body;
        private readonly OutputLine _line = new OutputLine("DualSense", switched: false);
        /// <summary>What is in the way: DSX open, or the live part's error.</summary>
        private readonly TextBlock _warning = new TextBlock("", Theme.Body(9f), Theme.Bad);

        private readonly SectionHeader _link;
        private readonly TextBlock _statusTitle = new TextBlock("", Theme.BodySemibold(10.5f));
        private readonly TextBlock _statusText = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Stat _speaker = new Stat(T.Get("pad.stat.speaker"));
        private readonly Stat _triggers = new Stat(T.Get("pad.stat.triggers"));
        private readonly TextBlock _message = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Toggle _try = new Toggle(T.Get("pad.try"), T.Get("pad.try.description"));
        /// <summary>Waits for the player to stop moving a setting before "test on change" plays it.</summary>
        private readonly Timer _tryTimer = new Timer { Interval = 450 };
        private PadRow? _tryRow;
        private readonly Stopwatch _sinceDsx = Stopwatch.StartNew();
        private int _seen = -1;
        private bool _dsx;
        private bool _looking;

        public PadFeelSide(FeelPage page, PadLab lab) : base(page, "dualsense", "DualSense")
        {
            _lab = lab;
            Controls.Add(_live);
            _live.SetQuietly(_lab.Feel.live);
            _live.CheckedChanged += (s, e) =>
            {
                _lab.SetLive(_live.Checked);
                if (_live.Checked && !_lab.Looked) Look();
                Page.Changed();
                ShowStatus();
            };
            _body = Controls.Add(new SliderRow(T.Get("pad.live.body"), 0, 100, 5, Percent) { Help = T.Get("pad.help.body") });
            _body.SetQuietly(_lab.HapticVolume * 100f);
            _body.ValueChanged += (s, e) =>
            {
                _lab.HapticVolume = _body.Value / 100f;
                Page.Changed();
            };
            Controls.Add(_line);
            Controls.Add(_warning);
            Controls.Show(_warning, false);

            PadRow Row(FeelEffect effect) => new PadRow(page, this, effect);
            Group(T.Get("pad.live.group.triggers"), new[] { FeelEffect.BrakeLock, FeelEffect.Wheelspin, FeelEffect.ShiftCue, FeelEffect.BrakeWeight, FeelEffect.ThrottleWeight }.Select(Row));
            Group(T.Get("pad.live.group.body"), new[] { FeelEffect.Kerbs, FeelEffect.Puddles, FeelEffect.Impacts, FeelEffect.Shifts, FeelEffect.Engine }.Select(Row));

            _link = Closed(out _);
            _link.Add(new TextBlock(T.Get("pad.live.game"), Theme.Body(9.5f), Theme.Text));
            _link.Add(_statusTitle);
            _link.Add(_statusText);
            var stats = _link.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_speaker);
            stats.Add(_triggers);
            var buttons = _link.Add(new Row { Gap = Theme.S(8), Wrap = true });
            buttons.Add(new PillButton(T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, (s, e) => Look()));
            buttons.Group();
            buttons.Add(new PillButton(T.Get("pad.release"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Release()));
            _link.Add(_message);
            _link.Add(_try);
            _try.SetQuietly(_lab.Feel.tryOnChange);
            _try.CheckedChanged += (s, e) =>
            {
                _lab.Feel.tryOnChange = _try.Checked;
                Page.Changed();
            };
            _tryTimer.Tick += (s, e) =>
            {
                _tryTimer.Stop();
                if (_tryRow != null && _lab.Feel.tryOnChange && _tryRow.On) Test(_tryRow, 0);
            };
            page.Disposed += (s, e) => _tryTimer.Dispose();

            _link.Add(Parts.Heading(T.Get("pad.steps.title")));
            for (var i = 1; i <= 5; i++) _link.Add(Parts.Step(i, T.Get("pad.steps." + i)));
            var all = _link.Add(new Row { Gap = Theme.S(8) });
            all.Add(new PillButton(T.Get("feel.defaults.all"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Defaults()));
            ShowStatus();
        }

        public PadFeel Feel => _lab.Feel;

        public override bool Live => _lab.Feel.live;

        public override string ZoneName(int zone) => T.Get("feel.zone.dualsense." + zone);

        // ---- The page's ticks ----

        public override void Entered()
        {
            CheckDsx();
            if (!_lab.Looked) Look();
            else ShowStatus();
        }

        public override void Tick()
        {
            if (_sinceDsx.ElapsedMilliseconds >= 3000) CheckDsx();
            if (_seen != _lab.Changes) ShowStatus();
            else ShowLive();
        }

        public override void Clean() => _lab.Feel.Clean();

        public override void Load()
        {
            _live.SetQuietly(_lab.Feel.live);
            _body.SetQuietly(_lab.HapticVolume * 100f);
            foreach (var row in Rows) row.Load();
        }

        /// <summary>Every effect back to how it came (the switch and the overall strength stay).</summary>
        private void Defaults()
        {
            foreach (var row in Rows)
            {
                row.Reset();
                row.Load();
            }
            Clean();
            Page.Changed();
        }

        // ---- The tests ----

        /// <summary>"Test on change": plays this effect once the player stops moving its settings.</summary>
        public void TryLater(PadRow row)
        {
            if (!_lab.Feel.tryOnChange) return;
            _tryRow = row;
            _tryTimer.Stop();
            _tryTimer.Start();
        }

        /// <summary>Plays an effect on the controller and on the photo (the kerbs on the side given).</summary>
        public void Test(PadRow row, int side)
        {
            var effect = row.Effect;
            var feel = _lab.Feel;
            bool triggerOk = true, bodyOk = true;
            if (PadFeel.OnTrigger(effect) && (effect != FeelEffect.ShiftCue || feel.CueOnTrigger)) triggerOk = _lab.TestTrigger(effect);
            if (!PadFeel.OnTrigger(effect) || (effect == FeelEffect.ShiftCue && feel.CueOnBody)) bodyOk = _lab.TestBody(effect, side == 0 ? -1 : side);
            ShowStatus();
            var played = triggerOk && bodyOk;
            Say(_message, played ? "" : (!bodyOk ? SpeakerProblem() : null) ?? T.Get("pad.test.failed"), Theme.Bad);
            var where = effect != FeelEffect.Kerbs ? row.Where : side > 0 ? new XboxMotors(0f, 1f, 0f, 0f) : new XboxMotors(1f, 0f, 0f, 0f);
            // The weights hold; what shakes beats on the photo, slower than the controller does, so it can be seen.
            var holds = effect == FeelEffect.BrakeWeight || effect == FeelEffect.ThrottleWeight || effect == FeelEffect.Engine;
            Page.Play(row, t => holds || t % 160 < 100 ? where : where.Times(0.25f), PadFeel.OnTrigger(effect) ? PadLab.TestMs : 1000,
                _ => T.Get(played ? "feel.test.playing" : "feel.test.none"));
        }

        /// <summary>Why the body haptics cannot play, in words, or null when nothing is known to be wrong.</summary>
        private string? SpeakerProblem()
        {
            var speaker = _lab.Speaker;
            return speaker.Disabled ? T.Format("pad.speaker.disabled", speaker.Name)
                : !speaker.Found ? T.Get("pad.speaker.missing")
                : !speaker.HasActuators ? T.Format("pad.speaker.channels", speaker.Channels)
                : _lab.HapticsError.Length > 0 ? T.Format("pad.speaker.error", _lab.HapticsError)
                : null;
        }

        // ---- The controller ----

        /// <summary>DSX writes to the triggers too: with both on they fight.</summary>
        private void CheckDsx()
        {
            _sinceDsx.Restart();
            var running = false;
            try
            {
                var found = Process.GetProcessesByName("DSX");
                running = found.Length > 0;
                foreach (var p in found) p.Dispose();
            }
            catch (InvalidOperationException)
            {
            }
            if (running == _dsx) return;
            _dsx = running;
            ShowLive();
        }

        private void Look()
        {
            if (_looking) return;
            _looking = true;
            Say(_statusTitle, T.Get("pad.looking"), Theme.Text);
            Say(_statusText, "", Theme.Muted);
            // The search runs away from the window; its answer is handed back to the window's thread.
            PadLab.LookAsync().ContinueWith(t =>
            {
                if (Page.IsDisposed || !Page.IsHandleCreated)
                {
                    _looking = false;
                    return;
                }
                Page.BeginInvoke((Action)(() =>
                {
                    _looking = false;
                    if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) _lab.Use(t.Result);
                    ShowStatus();
                }));
            }, System.Threading.Tasks.TaskScheduler.Default);
        }

        private void Release()
        {
            var released = _lab.Release();
            Say(_message, released ? T.Get("pad.released") : T.Get("pad.notSent"), released ? Theme.Accent : Theme.Bad);
            ShowStatus();
        }

        private void ShowLive()
        {
            var text = _lab.LiveError.Length > 0 ? T.Format("pad.live.error", _lab.LiveError)
                : _lab.Feel.live && _dsx ? T.Get("pad.live.dsx")
                : "";
            if (_warning.Text == text) return;
            Say(_warning, text, Theme.Bad);
            Controls.Show(_warning, text.Length > 0);
            Page.FitPane();
        }

        private void ShowStatus()
        {
            var hid = _lab.Hid;
            var usb = hid.Link == PadLink.Usb;
            string title, description, brief;
            switch (hid.State)
            {
                case PadState.Ready:
                    title = T.Format("pad.status.ready", hid.Model, usb ? "USB" : "Bluetooth");
                    description = T.Get(usb ? "pad.status.readyUsb" : "pad.status.readyBluetooth");
                    brief = usb ? T.Get("feel.out.usb") : T.Get("feel.out.bluetooth");
                    break;
                case PadState.Busy:
                    title = T.Get("pad.status.busy");
                    description = T.Format("pad.status.busyHelp", hid.Error);
                    brief = T.Get("feel.out.busy");
                    break;
                case PadState.Hidden:
                    title = T.Get("pad.status.hidden");
                    description = T.Get("pad.status.hiddenHelp");
                    brief = T.Get("feel.out.hidden");
                    break;
                default:
                    title = _lab.Looked ? T.Get("pad.status.missing") : T.Get("pad.looking");
                    description = _lab.Looked ? T.Get("pad.status.missingHelp") : "";
                    brief = T.Get("feel.out.none");
                    break;
            }
            var bad = hid.State == PadState.Busy || hid.State == PadState.Hidden;
            _line.Set("DualSense", brief, hid.State == PadState.Ready, bad);
            Say(_statusTitle, title, bad ? Theme.Bad : Theme.Text);
            var speaker = _lab.Speaker;
            Say(_statusText, speaker.Disabled ? T.Format("pad.speaker.disabled", speaker.Name) : description, speaker.Disabled ? Theme.Bad : Theme.Muted);
            _speaker.Value = speaker.HasActuators ? T.Format("pad.speaker.ok", speaker.Channels, speaker.Rate / 1000)
                : speaker.Found ? T.Format("pad.speaker.few", speaker.Channels)
                : speaker.Disabled ? T.Get("pad.speaker.off") : "—";
            _speaker.ValueColor = speaker.HasActuators ? Theme.Accent : speaker.Found || speaker.Disabled ? Theme.Bad : Theme.Text;
            _triggers.Value = _lab.TriggersHeld ? T.Get("pad.triggers.held") : T.Get("pad.triggers.free");
            _speaker.Invalidate();
            _triggers.Invalidate();
            _seen = _lab.Changes;
            ShowLive();
        }
    }

    /// <summary>
    /// One DualSense effect: its strength, the brake's curve, where the shift cue is felt, the frequency and, for the two slip
    /// effects, when they warn (the same slider and band as the Xbox's) and the pedal they need; the numbers of their shake
    /// wait under "Ajuste fino".
    /// </summary>
    internal sealed class PadRow : FeelRow
    {
        private readonly PadFeelSide _side;
        private readonly SliderRow? _sens;
        private readonly WarnBand? _band;
        private readonly TextBlock? _words;
        private readonly SliderRow _strength;
        private readonly SliderRow? _hz;
        private readonly SliderRow? _hzTop;
        private readonly SliderRow? _slipStart;
        private readonly SliderRow? _slipStartRear;
        private readonly SliderRow? _slipFull;
        private readonly SliderRow? _pedal;
        private readonly SliderRow? _curve;
        private readonly Segmented? _place;

        public PadRow(FeelPage page, PadFeelSide side, FeelEffect effect)
            : base(page, T.Get("pad.live." + effect), T.Has("pad.live." + effect + ".sub") ? T.Get("pad.live." + effect + ".sub") : "", T.Help("pad.live." + effect))
        {
            _side = side;
            Effect = effect;
            var feel = side.Feel;
            var slip = PadFeel.FollowsSlip(effect);
            if (slip)
            {
                _sens = Details.Add(new SliderRow(T.Get("xbox.sens"), 0, 100, 5) { Help = T.Get("pad.sens.help") });
                _sens.ValueChanged += (s, e) => Set(() => PadWarn.Set(effect, feel[effect], _sens.Value / 100f));
                _band = Details.Add(new WarnBand { Quickens = true });
                _words = Details.Add(new TextBlock("", Theme.Body(9f), Theme.Muted));
            }
            // The brake's strength is its weight at the bottom; the curve keeps the top light.
            var strengthLabel = effect == FeelEffect.BrakeWeight ? "pad.strength.end" : slip ? "xbox.strength" : "pad.strength";
            _strength = Details.Add(new SliderRow(T.Get(strengthLabel), 0, 100, 5, Percent) { Help = T.Get(slip ? "pad.strength.shake.help" : strengthLabel + ".help") });
            _strength.ValueChanged += (s, e) => Set(() => feel[effect].strength = _strength.Value / 100f);
            if (effect == FeelEffect.BrakeWeight)
            {
                _curve = Details.Add(new SliderRow(T.Get("pad.curve"), 0, 100, 5, Percent) { Help = T.Get("pad.curve.help") });
                _curve.ValueChanged += (s, e) => Set(() => feel.brakeCurve = _curve.Value / 100f);
            }
            if (effect == FeelEffect.ShiftCue)
            {
                _place = Places(Enum.GetValues(typeof(CuePlace)).Cast<CuePlace>().Select(c => (c.ToString(), T.Get("pad.cue." + c))), T.Get("pad.cue.help"));
                _place.ValueChanged += (s, e) => Set(() => feel.cuePlace = _place.Value);
            }
            if (slip)
            {
                _pedal = Details.Add(new SliderRow(T.Get(effect == FeelEffect.BrakeLock ? "xbox.pedal.brake" : "xbox.pedal.throttle"), 0, 50, 1, Percent) { Help = T.Get("pad.pedal.help") });
                _pedal.ValueChanged += (s, e) => Set(() => feel[effect].pedal = _pedal.Value / 100f);
            }
            var fine = slip ? Fine() : null;
            SliderRow Put(SliderRow row) => fine == null ? Details.Add(row) : fine.Add(row);
            if (slip)
            {
                _slipStart = Put(new SliderRow(T.Get("pad.slip.start"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                _slipStart.ValueChanged += (s, e) => Set(() => feel[effect].slipStart = _slipStart.Value / 100f);
                _slipStartRear = Put(new SliderRow(T.Get("pad.slip.startRear"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                _slipStartRear.ValueChanged += (s, e) => Set(() => feel[effect].slipStartRear = _slipStartRear.Value / 100f);
                _slipFull = Put(new SliderRow(T.Get("pad.slip.full"), 25, PadFeel.SlipFullMax * 100f, 5, Percent) { Help = T.Get("pad.slip.full.help") });
                _slipFull.ValueChanged += (s, e) => Set(() => feel[effect].slipFull = _slipFull.Value / 100f);
            }
            if (PadFeel.HzRange(effect) is (float, float) range)
            {
                var step = range.Item2 > 150f ? 5f : 1f;
                _hz = Put(new SliderRow(T.Get(slip ? "pad.frequency.start" : "pad.frequency"), range.Item1, range.Item2, step, Hz) { Help = T.Get("pad.frequency.help") });
                _hz.ValueChanged += (s, e) => Set(() => feel[effect].hz = _hz.Value);
                if (slip)
                {
                    _hzTop = Put(new SliderRow(T.Get("pad.frequency.top"), range.Item1, range.Item2, step, Hz) { Help = T.Get("pad.frequency.help") });
                    _hzTop.ValueChanged += (s, e) => Set(() => feel[effect].hzTop = _hzTop.Value);
                }
            }
            if (effect == FeelEffect.Kerbs) Buttons((T.Get("feel.test.left"), () => side.Test(this, -1)), (T.Get("feel.test.right"), () => side.Test(this, 1)));
            else Buttons((T.Get("feel.test"), () => side.Test(this, 0)));
        }

        public FeelEffect Effect { get; }

        private FeelSetting Setting => _side.Feel[Effect];

        public override bool On
        {
            get => Setting.on;
            set => Setting.on = value;
        }

        public override XboxMotors Where
        {
            get
            {
                var feel = _side.Feel;
                switch (Effect)
                {
                    case FeelEffect.BrakeLock:
                    case FeelEffect.BrakeWeight: return new XboxMotors(0f, 0f, 1f, 0f);
                    case FeelEffect.Wheelspin:
                    case FeelEffect.ThrottleWeight: return new XboxMotors(0f, 0f, 0f, 1f);
                    case FeelEffect.ShiftCue:
                        var body = feel.CueOnBody ? 1f : 0f;
                        return new XboxMotors(body, body, 0f, feel.CueOnTrigger ? 1f : 0f);
                    default: return new XboxMotors(1f, 1f, 0f, 0f);
                }
            }
        }

        protected override string Intensity => Percent(Setting.strength * 100f);

        private static string Hz(float v) => v.ToString("0", T.Culture) + " Hz";

        private void Set(Action change)
        {
            Changed(change);
            _side.TryLater(this);
        }

        protected override void FillRows()
        {
            var feel = _side.Feel;
            var setting = Setting;
            _strength.SetQuietly(setting.strength * 100f);
            _hz?.SetQuietly(setting.hz);
            _hzTop?.SetQuietly(setting.hzTop);
            _slipStart?.SetQuietly(setting.slipStart * 100f);
            _slipStartRear?.SetQuietly(setting.slipStartRear * 100f);
            _slipFull?.SetQuietly(setting.slipFull * 100f);
            _pedal?.SetQuietly(setting.pedal * 100f);
            _curve?.SetQuietly(feel.brakeCurve * 100f);
            _place?.SetQuietly(feel.Cue.ToString());
            if (_sens == null) return;
            var sens = PadWarn.SensOf(Effect, setting);
            _sens.SetQuietly(SlipScale.Rounded(sens));
            _band!.Value = sens;
            var band = PadWarn.Band(Effect, sens);
            var key = "xbox.sens." + band;
            var text = band == SlipBand.OnlyWhenLost || band == SlipBand.RightBefore ? T.Get(key + "." + Effect) : T.Get(key);
            if (_words!.Text != text) _words.Text = text;
        }

        public override void Reset()
        {
            var fresh = PadFeel.Default(Effect);
            var setting = Setting;
            setting.on = fresh.on;
            setting.strength = fresh.strength;
            setting.hz = fresh.hz;
            setting.hzTop = fresh.hzTop;
            setting.slipStart = fresh.slipStart;
            setting.slipStartRear = fresh.slipStartRear;
            setting.slipFull = fresh.slipFull;
            setting.pedal = fresh.pedal;
            if (Effect == FeelEffect.BrakeWeight) _side.Feel.brakeCurve = TriggerSamples.DefaultCurve;
            if (Effect == FeelEffect.ShiftCue) _side.Feel.cuePlace = nameof(CuePlace.Trigger);
        }
    }
}
