using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The Xbox controller's part of the vibration page (ADR-0028, ADR-0034, ADR-0039, ADR-0043), on the PC and on the tablet
    /// (ADR-0038): the effects, what Windows sees, the path the rumble takes, the motors' tests and the tablet's address.
    /// Nothing reaches a controller until the player presses a button or turns the vibration on.
    /// </summary>
    internal sealed class XboxFeelSide : FeelSide
    {
        private readonly XboxLab _lab;
        private readonly TabletOutput _tablet;
        private readonly AppSettings _settings;
        private readonly Toggle _live = new Toggle(T.Get("feel.on"), T.Get(Edition.Owner ? "feel.on.help.xbox" : "feel.on.help.pc"));
        private readonly SliderRow _overall;
        private readonly OutputLine _tabletLine = new OutputLine("Tablet", switched: true);
        private readonly OutputLine _pcLine = new OutputLine(T.Get("feel.pc"), switched: false);

        private readonly SectionHeader _link;
        private readonly Card _linkCard;
        private readonly TextBlock _statusTitle = new TextBlock("", Theme.BodySemibold(10.5f));
        private readonly TextBlock _statusText = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Stat _path = new Stat(T.Get("xbox.stat.path"));
        private readonly Stat _by = new Stat(T.Get("xbox.stat.link"));
        private readonly TextBlock _statusMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Toggle _fold = new Toggle(T.Get("xbox.fold"), T.Get("xbox.fold.description"));
        private readonly TextBlock _motorMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _gameMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Field _tabletAddress;
        private readonly Field _tabletPort;
        private readonly Field _tabletCode;
        private readonly TextBlock _tabletStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private int _seen = -1;
        private bool _foldShown;
        private string _gameShown = "";

        public XboxFeelSide(FeelPage page, XboxLab lab, TabletOutput tablet, AppSettings settings) : base(page, "xbox", "Xbox")
        {
            _lab = lab;
            _tablet = tablet;
            _settings = settings;

            Controls.Add(_live);
            _live.SetQuietly(_lab.Feel.live);
            _live.CheckedChanged += (s, e) =>
            {
                _lab.SetLive(_live.Checked);
                Page.Changed();
                ShowStatus();
            };
            _overall = Controls.Add(new SliderRow(T.Get("xbox.overall"), 0, 100, 5, Percent) { Help = T.Get("xbox.overall.help") });
            _overall.SetQuietly(_lab.Feel.Overall * 100f);
            _overall.ValueChanged += (s, e) =>
            {
                _lab.Feel.overall = _overall.Value / 100f;
                Page.Changed();
            };
            // The tablet's output only in the owner's edition (the owner, 2026-12-15: "É algo bem nichado que faz sentido pra mim só").
            if (Edition.Owner) Controls.Add(_tabletLine);
            _tabletLine.Switched += on =>
            {
                _settings.TabletOn = on;
                TabletApply();
            };
            Controls.Add(_pcLine);

            XboxRow Row(XboxEffect effect) => new XboxRow(page, this, effect);
            Group(T.Get("feel.group.slip"), new[] { XboxEffect.BrakeLock, XboxEffect.Wheelspin, XboxEffect.Understeer, XboxEffect.Oversteer }.Select(Row));
            Group(T.Get("feel.group.road"), new[] { XboxEffect.ShiftCue, XboxEffect.Kerbs, XboxEffect.Impacts, XboxEffect.BrakeWeight, XboxEffect.Engine }.Select(Row));

            _link = Closed(out _linkCard);
            _link.Add(new TextBlock(T.Get("xbox.live.game"), Theme.Body(9.5f), Theme.Text));
            _link.Add(_statusTitle);
            _link.Add(_statusText);
            var route = _link.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            route.Add(_path);
            route.Add(_by);
            var status = _link.Add(new Row { Gap = Theme.S(8), Wrap = true });
            Button(status, T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, Look);
            Button(status, T.Get("xbox.stop"), PillKind.Secondary, Theme.Glyph.Stop, Stop);
            Button(status, T.Get("xbox.log"), PillKind.Ghost, Theme.Glyph.Open, OpenLog);
            _link.Add(_statusMessage);
            // Only when XInput is the path (no trigger motors): shown by ShowStatus.
            _link.Add(_fold);
            _fold.SetQuietly(_lab.Feel.foldTriggers);
            _fold.CheckedChanged += (s, e) =>
            {
                _lab.SetFold(_fold.Checked);
                Page.Changed();
            };

            _link.Add(Parts.Heading(T.Get("xbox.motors.title")));
            var motors = _link.Add(new Row { Gap = Theme.S(8), Wrap = true });
            var names = new[] { "LeftTrigger", "RightTrigger", "LeftMotor", "RightMotor", "All" };
            for (var i = 0; i < names.Length; i++)
            {
                var which = i;
                Button(motors, T.Get("xbox.motor." + names[i]), PillKind.Secondary, Theme.Glyph.Play, () => TestMotor(which));
            }
            _link.Add(_motorMessage);
            var inGame = _link.Add(new Row { Gap = Theme.S(8) });
            Button(inGame, T.Get("xbox.test.inGame"), PillKind.Secondary, Theme.Glyph.Play, TestInGame);
            inGame.Add(new HelpIcon(T.Get("xbox.motors.description")));
            _link.Add(_gameMessage);

            _tabletAddress = new Field(settings.TabletAddress, width: 150);
            _tabletPort = new Field(settings.TabletPort.ToString(CultureInfo.InvariantCulture), numeric: true, width: 80);
            _tabletCode = new Field(settings.TabletCode, width: 110);
            if (Edition.Owner) AddTablet();

            _link.Add(Parts.Heading(T.Get("pad.steps.title")));
            for (var i = 1; i <= 4; i++) _link.Add(Parts.Step(i, T.Get("xbox.steps." + i)));
            var all = _link.Add(new Row { Gap = Theme.S(8) });
            Button(all, T.Get("feel.defaults.all"), PillKind.Ghost, Theme.Glyph.Undo, Defaults);
            ShowStatus();
            ShowTablet();
        }

        public XboxFeel Feel => _lab.Feel;

        public override bool Live => _lab.Feel.live;

        public override string ZoneName(int zone) => T.Get("feel.zone.xbox." + zone);

        private static void Button(Row row, string text, PillKind kind, string glyph, Action click)
        {
            row.Group();
            row.Add(new PillButton(text, kind, glyph, (s, e) => click()));
        }

        // ---- The tablet (the owner's edition) ----

        private void AddTablet()
        {
            _link.Add(Parts.Heading(T.Get("xbox.tablet.title")));
            _tabletAddress.Cue = "192.168.0.23";
            _tabletCode.Cue = "000 000";
            var where = _link.Add(new Row { Gap = Theme.S(10), Wrap = true });
            void Labelled(string key, Field field)
            {
                field.Box.AccessibleName = T.Get(key);
                where.Group();
                where.Add(new TextBlock(T.Get(key), Theme.BodySemibold(9.25f)) { SingleLine = true });
                where.Add(field);
            }
            Labelled("xbox.tablet.address", _tabletAddress);
            Labelled("xbox.tablet.port", _tabletPort);
            Labelled("xbox.tablet.code", _tabletCode);
            where.Group();
            where.Add(new PillButton(T.Get("button.apply"), PillKind.Primary, Theme.Glyph.Check, (s, e) => TabletApply()));
            where.Add(new HelpIcon(T.Get("xbox.tablet.description")));
            _link.Add(_tabletStatus);
            for (var i = 1; i <= 4; i++) _link.Add(Parts.Step(i, T.Get("xbox.tablet.step" + i)));
        }

        /// <summary>The switch and the three fields to the settings and the output; the address and the code written back as the tablet shows them.</summary>
        private void TabletApply()
        {
            var address = _tabletAddress.Box.Text.Trim();
            if (TabletLink.TryAddress(address, out var clean) && clean != address) _tabletAddress.Box.Text = address = clean;
            _settings.TabletAddress = address;
            _settings.TabletPort = int.TryParse(_tabletPort.Box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? port : 0;
            var code = _tabletCode.Box.Text.Trim();
            if (TabletLink.TryCode(code, out var digits) && TabletLink.CodeText(digits) != code) _tabletCode.Box.Text = code = TabletLink.CodeText(digits);
            _settings.TabletCode = code;
            _tablet.Configure(Edition.Owner && _settings.TabletOn, _settings.TabletAddress, _settings.TabletPort, _settings.TabletCode);
            Page.Changed();
            ShowTablet();
        }

        /// <summary>The tablet's line beside the photo, in two or three words, and the whole of it with its address.</summary>
        private void ShowTablet()
        {
            var state = _tablet.State;
            string text, brief;
            switch (state)
            {
                case TabletState.Off:
                    text = T.Get("xbox.tablet.state.off");
                    brief = T.Get("feel.out.off");
                    break;
                case TabletState.Failing:
                    text = T.Format("xbox.tablet.state.failing", _tablet.Target, _tablet.Error);
                    brief = T.Get("feel.out.failing");
                    break;
                case TabletState.Sending:
                    text = T.Format("xbox.tablet.state.sending", _tablet.Target, _tablet.PacketsPerSecond.ToString(T.Culture));
                    brief = T.Get("feel.out.sending");
                    break;
                default:
                    var key = state.ToString();
                    text = T.Get("xbox.tablet.state." + char.ToLowerInvariant(key[0]) + key.Substring(1));
                    brief = T.Get("feel.out.address");
                    break;
            }
            var bad = state != TabletState.Off && state != TabletState.Sending;
            _tabletLine.Set("Tablet", brief, state == TabletState.Sending, bad, _settings.TabletOn);
            Say(_tabletStatus, text, state == TabletState.Off ? Theme.Muted : bad ? Theme.Bad : Theme.Accent);
        }

        // ---- The page's ticks ----

        public override void Entered()
        {
            if (!_lab.Looked) _lab.Refresh();
            ShowStatus();
            ShowTablet();
        }

        public override void Tick()
        {
            if (_seen != _lab.Changes) ShowStatus();
            // A few values and one string: the line changes only when the text does.
            ShowTablet();
        }

        public override void Clean() => _lab.Feel.Clean();

        public override void Load()
        {
            _live.SetQuietly(_lab.Feel.live);
            _overall.SetQuietly(_lab.Feel.Overall * 100f);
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

        /// <summary>Plays an effect on the controller of the PC and on the tablet's, and on the photo.</summary>
        public void Test(XboxRow row)
        {
            var effect = row.Effect;
            var feel = _lab.Feel;
            // Side 0: the kerb at the left, then at the right.
            var played = _lab.TestEffect(effect, 0);
            played |= _tablet.TestEffect(effect, 0);
            var length = LiveXbox.SampleMs(effect, feel);
            var warns = XboxFeel.Staged(effect) && SlipScale.Rounded(SlipScale.SensOf(feel[effect])) > 0;
            Page.Play(row, t => LiveXbox.Sample(effect, feel, Math.Min(1f, t / (float)length), t, 0), length, t =>
                !played ? T.Get("feel.test.none")
                : !XboxFeel.Staged(effect) ? T.Get("feel.test.playing")
                : T.Get(warns && t < SlipPulse.SampleWarnMs ? "feel.test.warning" : "feel.test.lost"));
            ShowStatus();
        }

        private void TestMotor(int which)
        {
            var played = _lab.TestMotor(which);
            // On XInput a trigger's test can only reach the grip on its side.
            var grips = played && which <= 1 && _lab.Path == XboxPath.XInput;
            played |= _tablet.TestMotor(which);
            Say(_motorMessage, !played ? T.Get("xbox.none") : grips ? T.Get("xbox.motor.xinput") : "", played ? Theme.Muted : Theme.Bad);
            var m = XboxLab.Motor(which);
            Page.Play(T.Get("xbox.motor." + new[] { "LeftTrigger", "RightTrigger", "LeftMotor", "RightMotor", "All" }[which]), _ => m, XboxLab.MotorTestMs,
                T.Get(played ? "feel.test.playing" : "feel.test.none"));
            ShowStatus();
        }

        private void TestInGame()
        {
            if (!_lab.TestInGame()) Say(_gameMessage, T.Get("xbox.none"), Theme.Bad);
            ShowStatus();
        }

        /// <summary>The test with the game in front: the countdown, the motor playing, then the question.</summary>
        private void ShowGameTest()
        {
            var left = _lab.GameTestLeft;
            var step = _lab.GameTestStep;
            // On XInput the triggers have no motor: their steps can only reach the grip on their side.
            var grips = _lab.Path == XboxPath.XInput;
            string text;
            if (left > 0) text = T.Format("xbox.test.inGame.countdown", left.ToString(T.Culture));
            else if (step >= 1 && step <= 4)
            {
                text = T.Format("xbox.test.inGame.step", T.Get("xbox.motor." + new[] { "LeftTrigger", "RightTrigger", "LeftMotor", "RightMotor" }[step - 1]), step.ToString(T.Culture));
                if (grips && step <= 2) text += " " + T.Get("xbox.motor.xinput");
            }
            else if (step == XboxLab.GameTestDone) text = T.Get(grips ? "xbox.test.inGame.doneGrips" : "xbox.test.inGame.done");
            else if (_gameMessage.ForeColor == Theme.Bad) return;
            else text = "";
            if (text == _gameShown) return;
            _gameShown = text;
            Say(_gameMessage, text, step == XboxLab.GameTestDone ? Theme.Text : Theme.Accent);
        }

        // ---- The controller on the PC ----

        private void Look()
        {
            _lab.Refresh();
            ShowStatus();
        }

        /// <summary>The diagnostics folder, with this run's log picked if there is one.</summary>
        private void OpenLog()
        {
            try
            {
                var file = _lab.Log.File;
                System.IO.Directory.CreateDirectory(Paths.Diagnostics);
                System.Diagnostics.Process.Start("explorer.exe", file != null && System.IO.File.Exists(file)
                    ? "/select,\"" + file + "\""
                    : "\"" + Paths.Diagnostics + "\"");
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception)
            {
                Say(_statusMessage, T.SystemError(e), Theme.Bad);
            }
        }

        private void Stop()
        {
            var stopped = _lab.Stop();
            Say(_statusMessage, stopped ? T.Get("xbox.stopped") : T.Get("xbox.none"), stopped ? Theme.Accent : Theme.Bad);
            ShowStatus();
        }

        private void ShowStatus()
        {
            _seen = _lab.Changes;
            var pads = _lab.Pads;
            var path = _lab.Path;
            string title, description;
            var bad = false;
            var brief = "";
            if (path == XboxPath.None && _lab.OpenError != 0)
            {
                title = T.Get("xbox.status.busy");
                description = T.Format("xbox.status.busyHelp", _lab.OpenError.ToString(CultureInfo.InvariantCulture));
                brief = T.Get("feel.out.busy");
                bad = true;
            }
            else if (path == XboxPath.None && pads.Count > 0)
            {
                title = T.Get("xbox.status.noPath");
                description = T.Get("xbox.status.noPathHelp");
                brief = T.Get("feel.out.refused");
                bad = true;
            }
            else if (pads.Count > 0)
            {
                title = pads.Count == 1 ? T.Format("xbox.status.ready", pads[0].Name) : T.Format("xbox.status.readyMany", pads.Count);
                description = T.Get(path == XboxPath.XInput ? "xbox.status.readyGrips" : "xbox.status.readyHelp");
                brief = T.Get("feel.out.ready");
            }
            else if (_lab.Error.Length > 0 && _lab.Looked)
            {
                title = T.Get("xbox.status.error");
                description = T.Format("xbox.status.errorHelp", _lab.Error);
                brief = T.Get("feel.out.failing");
                bad = true;
            }
            else
            {
                title = _lab.Looked ? T.Get("xbox.status.missing") : T.Get("pad.looking");
                description = _lab.Looked ? T.Get("xbox.status.missingHelp") : "";
                brief = T.Get("feel.out.none");
            }
            _pcLine.Set(T.Get("feel.pc"), brief, pads.Count > 0 && !bad, bad);
            Say(_statusTitle, title, bad ? Theme.Bad : Theme.Text);
            Say(_statusText, description, Theme.Muted);
            _by.Value = LinkText(_lab.Link, pads);
            _path.Value = path == null ? "—" : T.Get("xbox.path." + path.Value);
            _path.ValueColor = path == XboxPath.Report || path == XboxPath.HidReport ? Theme.Accent : path == XboxPath.None ? Theme.Bad : Theme.Text;
            _path.Invalidate();
            _by.Invalidate();
            ShowFold(path == XboxPath.XInput);
            ShowGameTest();
        }

        private void ShowFold(bool shown)
        {
            _foldShown = shown;
            _linkCard.Show(_fold, shown && _link.Open);
            Sizing.Relayout(_linkCard);
        }

        // Opening the part shows every row of it.
        protected override void LinkToggled() => ShowFold(_foldShown);

        /// <summary>
        /// How the controller is connected: once the app opened it, from its device path and Windows' list;
        /// before that, only wired or wireless, as Windows lists it.
        /// </summary>
        private static string LinkText(XboxLink? link, IReadOnlyList<XboxPadInfo> pads)
        {
            switch (link)
            {
                case XboxLink.Bluetooth: return T.Get("xbox.link.bluetooth");
                case XboxLink.Adapter: return T.Get("xbox.link.adapter");
                case XboxLink.Cable: return T.Get("xbox.link.cable");
                case XboxLink.CableOrAdapter: return T.Get("xbox.link.cableOrAdapter");
            }
            return pads.Count > 0 ? T.Get(pads[0].Wireless ? "xbox.link.wireless" : "xbox.link.cable") : "—";
        }
    }

    /// <summary>
    /// One Xbox effect (ADR-0035, ADR-0039): its intensity; for the four slip effects when they warn, drawn and in words, and on
    /// the triggers the pedal they need; for the others their rhythm; where the shift cue, understeer and oversteer are felt;
    /// how the kerbs follow the speed and fade.
    /// </summary>
    internal sealed class XboxRow : FeelRow
    {
        private readonly XboxFeelSide _side;
        private readonly SliderRow _strength;
        /// <summary>The rhythm: every effect but the four slip ones, whose taps quicken by themselves near "perdeu".</summary>
        private readonly SliderRow? _rate;
        private readonly SliderRow? _sens;
        private readonly WarnBand? _band;
        /// <summary>When it warns, in words, under the drawing.</summary>
        private readonly TextBlock? _words;
        private readonly SliderRow? _pedal;
        private readonly Segmented? _place;
        private readonly CheckRow? _follow;
        private readonly CheckRow? _fade;
        private readonly SliderRow? _fadeAfter;

        public XboxRow(FeelPage page, XboxFeelSide side, XboxEffect effect)
            : base(page, T.Get("xbox.live." + effect), T.Has("xbox.live." + effect + ".sub") ? T.Get("xbox.live." + effect + ".sub") : "", T.Help("xbox.live." + effect))
        {
            _side = side;
            Effect = effect;
            var feel = side.Feel;
            var staged = XboxFeel.Staged(effect);
            if (staged)
            {
                _sens = Details.Add(new SliderRow(T.Get("xbox.sens"), 0, 100, 5) { Help = T.Get("xbox.sens.help") });
                _sens.ValueChanged += (s, e) => Changed(() => feel[effect].sens = _sens.Value / 100f);
                _band = Details.Add(new WarnBand());
                _words = Details.Add(new TextBlock("", Theme.Body(9f), Theme.Muted));
            }
            _strength = Details.Add(new SliderRow(T.Get("xbox.strength"), 0, 100, 5, Percent) { Help = T.Get(staged ? "xbox.strength.slip.help" : "xbox.strength.help") });
            _strength.ValueChanged += (s, e) => Changed(() => feel[effect].strength = _strength.Value / 100f);
            if (XboxFeel.FollowsSlip(effect))
            {
                var pedalKey = effect == XboxEffect.BrakeLock ? "xbox.pedal.brake" : "xbox.pedal.throttle";
                _pedal = Details.Add(new SliderRow(T.Get(pedalKey), 0, 100, 5, Percent) { Help = T.Get(pedalKey + ".help") });
                _pedal.ValueChanged += (s, e) => Changed(() => feel[effect].pedal = _pedal.Value / 100f);
            }
            if (!staged)
            {
                var range = XboxFeel.RateRange(effect);
                var rateHelp = effect == XboxEffect.Kerbs ? "xbox.frequency.kerbs.help" : effect == XboxEffect.Impacts ? "xbox.frequency.impacts.help" : "xbox.frequency.help";
                _rate = Details.Add(new SliderRow(T.Get("xbox.frequency"), range.min, range.max, 1, Rate) { Help = T.Get(rateHelp) });
                _rate.ValueChanged += (s, e) => Changed(() => feel[effect].hz = _rate.Value);
            }
            if (effect == XboxEffect.ShiftCue)
            {
                _place = Places(Enum.GetValues(typeof(CuePlace)).Cast<CuePlace>().Select(c => (c.ToString(), T.Get("xbox.cue." + c))), T.Get("xbox.cue.help"));
                _place.ValueChanged += (s, e) => Changed(() => feel.cuePlace = _place.Value);
            }
            if (effect == XboxEffect.Understeer || effect == XboxEffect.Oversteer)
            {
                // The grip is the player's choice (the owner, 2026-12-23).
                _place = Places(Enum.GetValues(typeof(GripPlace)).Cast<GripPlace>().Select(c => (c.ToString(), T.Get("xbox.grip." + c))), T.Get("xbox.grip.help"));
                _place.ValueChanged += (s, e) => Changed(() =>
                {
                    if (effect == XboxEffect.Understeer) feel.understeerPlace = _place.Value;
                    else feel.oversteerPlace = _place.Value;
                });
            }
            if (effect == XboxEffect.Kerbs)
            {
                _follow = Details.Add(new CheckRow(T.Get("xbox.kerbs.follow")) { Help = T.Get("xbox.kerbs.follow.help") });
                _follow.CheckedChanged += (s, e) => Changed(() => feel.kerbsFollowSpeed = _follow.Checked);
                _fade = Details.Add(new CheckRow(T.Get("xbox.kerbs.fade")) { Help = T.Get("xbox.kerbs.fade.help") });
                _fade.CheckedChanged += (s, e) => Changed(() => feel.kerbsFade = _fade.Checked);
                _fadeAfter = Details.Add(new SliderRow(T.Get("xbox.kerbs.fadeAfter"), XboxFeel.KerbFadeMinMs / 1000f, XboxFeel.KerbFadeMaxMs / 1000f,
                    XboxFeel.KerbFadeStepMs / 1000f, Seconds) { Help = T.Get("xbox.kerbs.fadeAfter.help") });
                _fadeAfter.ValueChanged += (s, e) => Changed(() => feel.kerbsFadeAfterMs = (int)Math.Round(_fadeAfter.Value * 1000f));
            }
            Buttons((T.Get("feel.test"), () => side.Test(this)));
        }

        public XboxEffect Effect { get; }

        private FeelSetting Setting => _side.Feel[Effect];

        public override bool On
        {
            get => Setting.on;
            set => Setting.on = value;
        }

        public override XboxMotors Where => _side.Feel.Where(Effect);

        protected override string Intensity => Percent(Setting.strength * 100f);

        /// <summary>Seconds with at most one decimal, in the app's language ("3 s", "3,5 s").</summary>
        private static string Seconds(float v) => T.Format("xbox.seconds", v.ToString("0.#", T.Culture));

        /// <summary>The rhythm, in pulses a second, or "steady" at the top of the range.</summary>
        private static string Rate(float v) => v >= XboxFeel.Steady ? T.Get("xbox.rate.steady") : T.Format("xbox.rate.value", v.ToString("0", T.Culture));

        protected override void FillRows()
        {
            var feel = _side.Feel;
            var setting = Setting;
            _strength.SetQuietly(setting.strength * 100f);
            _rate?.SetQuietly(setting.hz);
            _pedal?.SetQuietly(setting.pedal * 100f);
            _place?.SetQuietly(Effect == XboxEffect.ShiftCue ? feel.Cue.ToString() : (Effect == XboxEffect.Understeer ? feel.UndersteerOn : feel.OversteerOn).ToString());
            _follow?.SetQuietly(feel.kerbsFollowSpeed);
            _fade?.SetQuietly(feel.kerbsFade);
            _fadeAfter?.SetQuietly(feel.KerbsFadeAfter / 1000f);
            if (_sens == null) return;
            var sens = SlipScale.SensOf(setting);
            _sens.SetQuietly(SlipScale.Rounded(sens));
            _band!.Value = sens;
            var text = Words(sens);
            if (_words!.Text != text) _words.Text = text;
        }

        /// <summary>
        /// When it warns, in words: the two low bands name what the effect waits for (a lock, a spin, the front or the rear
        /// letting go), and understeer and oversteer from 10 up add about how much of the grip is in use.
        /// </summary>
        private string Words(float sens)
        {
            var band = SlipScale.Band(Effect, sens);
            var key = "xbox.sens." + band;
            var text = band == SlipBand.OnlyWhenLost || band == SlipBand.RightBefore ? T.Get(key + "." + Effect) : T.Get(key);
            var grip = Effect == XboxEffect.Understeer || Effect == XboxEffect.Oversteer ? SlipScale.GripPercent(sens) : null;
            return grip.HasValue ? text + T.Format("xbox.sens.grip", grip.Value.ToString(T.Culture)) : text;
        }

        /// <summary>The effect back to how it came: every number, the ones kept only in the file included, and where it is felt.</summary>
        public override void Reset()
        {
            var fresh = XboxFeel.Default(Effect);
            var setting = Setting;
            setting.on = fresh.on;
            setting.strength = fresh.strength;
            setting.strengthStart = fresh.strengthStart;
            setting.hz = fresh.hz;
            setting.hzTop = fresh.hzTop;
            setting.slipStart = fresh.slipStart;
            setting.slipStartRear = fresh.slipStartRear;
            setting.slipFull = fresh.slipFull;
            setting.pedal = fresh.pedal;
            setting.sens = fresh.sens;
            var feel = _side.Feel;
            var all = new XboxFeel();
            switch (Effect)
            {
                case XboxEffect.ShiftCue:
                    feel.cuePlace = all.cuePlace;
                    break;
                case XboxEffect.Understeer:
                    feel.understeerPlace = all.understeerPlace;
                    break;
                case XboxEffect.Oversteer:
                    feel.oversteerPlace = all.oversteerPlace;
                    break;
                case XboxEffect.Kerbs:
                    feel.kerbsFollowSpeed = all.kerbsFollowSpeed;
                    feel.kerbsFade = all.kerbsFade;
                    feel.kerbsFadeAfterMs = all.kerbsFadeAfterMs;
                    break;
            }
        }
    }
}
