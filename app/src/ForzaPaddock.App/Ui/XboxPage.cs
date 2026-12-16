using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The Xbox controller (ADR-0028, ADR-0034): what Windows sees, the path the rumble takes to it and
    /// how it is connected, a test for each of the four motors and one with the game in front, the
    /// "Tablet (streaming)" output (ADR-0038), and the live effects that follow the car, with a button per
    /// effect to feel it away from the road. Nothing reaches the controller until the player presses a
    /// button or turns the live effects on, and nothing goes to the tablet until the output is on.
    /// </summary>
    internal sealed class XboxPage : Page
    {
        private readonly MainForm _app;
        private readonly XboxLab _lab;
        /// <summary>The feel presets (2026-12-15), the same list as on the DualSense page.</summary>
        private readonly FeelPresetsPanel _presets;
        /// <summary>A feel preset put its values in: the rows show them again once the page shows with the game behind.</summary>
        private bool _reload;
        private readonly TabletOutput _tablet;
        private readonly AppSettings _settings;
        private readonly Action _save;
        private readonly Card _status = new Card("Xbox") { Highlight = true };
        private readonly Stat _pad = new Stat(T.Get("xbox.stat.pad"));
        private readonly Stat _link = new Stat(T.Get("xbox.stat.link"));
        private readonly Stat _path = new Stat(T.Get("xbox.stat.path"));
        private readonly Stat _motors = new Stat(T.Get("xbox.stat.motors"));
        private readonly Stat _liveStat = new Stat(T.Get("pad.stat.live"));
        private readonly TextBlock _statusMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Card _liveCard;
        private readonly Toggle _live = new Toggle(T.Get("xbox.live.on"), T.Get("xbox.live.on.description"));
        private readonly Toggle _fold = new Toggle(T.Get("xbox.fold"), T.Get("xbox.fold.description"));
        private readonly SliderRow _overall;
        private readonly List<EffectRows> _effects = new List<EffectRows>();
        private readonly TextBlock _motorMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _gameMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _testMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Toggle _tabletOn;
        private readonly Field _tabletAddress;
        private readonly Field _tabletPort;
        private readonly Field _tabletCode;
        private readonly TextBlock _tabletStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _tabletMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private string _tabletShown = "";
        private int _seen = -1;
        private bool? _foldShown;
        private string _gameShown = "";

        public XboxPage(MainForm app, XboxLab lab, TabletOutput tablet, AppSettings settings, Action save) : base(T.Get("page.xbox"))
        {
            _app = app;
            _lab = lab;
            _tablet = tablet;
            _settings = settings;
            _save = save;
            Content.Add(_status);
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_pad);
            stats.Add(_motors);
            stats.Add(_liveStat);
            // The path and the link have longer names: a row of their own, two wide columns.
            var route = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            route.Add(_path);
            route.Add(_link);
            var statusRow = _status.Add(new Row { Gap = Theme.S(10) });
            statusRow.Add(new PillButton(T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, (s, e) => Look()));
            statusRow.Add(new PillButton(T.Get("xbox.stop"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Stop()));
            statusRow.Add(new PillButton(T.Get("xbox.log"), PillKind.Ghost, Theme.Glyph.Open, (s, e) => OpenLog()));
            _status.Add(_statusMessage);

            // The feel presets, the same list as on the DualSense page (2026-12-15).
            _presets = new FeelPresetsPanel(app, this);
            Content.Add(_presets.Card);
            app.FeelApplied += () => _reload = true;

            var motors = Content.Add(new Card(T.Get("xbox.motors.eyebrow"), T.Get("xbox.motors.title"), T.Get("xbox.motors.description")));
            Row? motorRow = null;
            var names = new[] { "LeftTrigger", "RightTrigger", "LeftMotor", "RightMotor", "All" };
            for (var i = 0; i < names.Length; i++)
            {
                var which = i;
                // The triggers on one row, the grips and all four on the next: five do not fit a narrow window.
                if (i == 0 || i == 2) motorRow = motors.Add(new Row { Gap = Theme.S(8) });
                motorRow!.Add(new PillButton(T.Get("xbox.motor." + names[i]), PillKind.Secondary, Theme.Glyph.Play, (s, e) => TestMotor(which)));
            }
            motors.Add(_motorMessage);
            var inGame = motors.Add(new Row { Gap = Theme.S(8) });
            inGame.Add(new PillButton(T.Get("xbox.test.inGame"), PillKind.Primary, Theme.Glyph.Play, (s, e) => TestInGame()));
            motors.Add(_gameMessage);

            // The tablet output (ADR-0038): for a PC streamed to an Android tablet with the controller paired to
            // it. Here, before the effects, which it uses too (the agent's placement, to confirm with the owner).
            var tabletCard = Content.Add(new Card(T.Get("xbox.tablet.eyebrow"), T.Get("xbox.tablet.title"), T.Get("xbox.tablet.description")));
            _tabletOn = tabletCard.Add(new Toggle(T.Get("xbox.tablet.on"), T.Get("xbox.tablet.on.description"), settings.TabletOn));
            _tabletOn.CheckedChanged += (s, e) => TabletApply();
            var where = tabletCard.Add(new Row { Gap = Theme.S(10) });
            where.Add(new TextBlock(T.Get("xbox.tablet.address"), Theme.BodySemibold(9.25f)));
            _tabletAddress = where.Add(new Field(settings.TabletAddress, width: 150));
            _tabletAddress.Cue = "192.168.0.23";
            where.Add(new TextBlock(T.Get("xbox.tablet.port"), Theme.BodySemibold(9.25f)));
            _tabletPort = where.Add(new Field(settings.TabletPort.ToString(CultureInfo.InvariantCulture), numeric: true, width: 80));
            var pairing = tabletCard.Add(new Row { Gap = Theme.S(10) });
            pairing.Add(new TextBlock(T.Get("xbox.tablet.code"), Theme.BodySemibold(9.25f)));
            _tabletCode = pairing.Add(new Field(settings.TabletCode, width: 110));
            _tabletCode.Cue = "000 000";
            pairing.Add(new PillButton(T.Get("button.apply"), PillKind.Primary, Theme.Glyph.Check, (s, e) => TabletApply()));
            pairing.Add(new PillButton(T.Get("xbox.tablet.test"), PillKind.Secondary, Theme.Glyph.Play, (s, e) => TabletTest()));
            tabletCard.Add(_tabletStatus);
            tabletCard.Add(_tabletMessage);
            for (var i = 1; i <= 4; i++)
                tabletCard.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Get("xbox.tablet.step" + i), Theme.Body(9.5f), Theme.Muted));

            var live = Content.Add(new Card(T.Get("xbox.live.eyebrow"), T.Get("xbox.live.title"), T.Get("xbox.live.description")));
            _liveCard = live;
            live.Add(new TextBlock(T.Get("xbox.live.game"), Theme.BodySemibold(9.5f), Theme.Text));
            live.Add(_live);
            _live.SetQuietly(_lab.Feel.live);
            _live.CheckedChanged += (s, e) =>
            {
                _lab.SetLive(_live.Checked);
                _save();
                ShowStatus();
            };
            // Only when XInput is the path (no trigger motors): shown by ShowStatus.
            live.Add(_fold);
            _fold.SetQuietly(_lab.Feel.foldTriggers);
            _fold.CheckedChanged += (s, e) =>
            {
                _lab.SetFold(_fold.Checked);
                _save();
            };
            _overall = live.Add(new SliderRow(T.Get("xbox.overall"), 0, 100, 5, Percent) { Help = T.Get("xbox.overall.help") });
            _overall.SetQuietly(_lab.Feel.Overall * 100f);
            _overall.ValueChanged += (s, e) =>
            {
                _lab.Feel.overall = _overall.Value / 100f;
                _save();
            };
            var all = Enum.GetValues(typeof(XboxEffect)).Cast<XboxEffect>().ToArray();
            live.Add(new TextBlock(T.Get("xbox.group.triggers"), Theme.BodySemibold(9.5f), Theme.Text));
            foreach (var effect in all.Where(XboxFeel.OnTrigger)) _effects.Add(new EffectRows(this, live, effect));
            AddTests(live, all.Where(XboxFeel.OnTrigger).Select(e => (e, 0)));
            live.Add(new TextBlock(T.Get("xbox.group.grips"), Theme.BodySemibold(9.5f), Theme.Text));
            foreach (var effect in all.Where(e => !XboxFeel.OnTrigger(e))) _effects.Add(new EffectRows(this, live, effect));
            AddTests(live, new[] { (XboxEffect.Understeer, 0), (XboxEffect.Oversteer, 0), (XboxEffect.Kerbs, -1), (XboxEffect.Kerbs, 1), (XboxEffect.Impacts, 0), (XboxEffect.Engine, 0) });
            live.Add(_testMessage);
            var liveButtons = live.Add(new Row { Gap = Theme.S(10) });
            liveButtons.Add(new PillButton(T.Get("pad.live.defaults"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Defaults()));
            live.Add(new TextBlock(T.Get("xbox.live.note"), Theme.Body(9f), Theme.Muted));

            var steps = Content.Add(new Card(T.Get("pad.steps.eyebrow"), T.Get("pad.steps.title")));
            for (var i = 1; i <= 4; i++)
                steps.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Get("xbox.steps." + i), Theme.Body(9.5f)));
            ShowStatus();
        }

        public override void Entered()
        {
            _presets.Entered();
            Reload();
            if (!_lab.Looked) _lab.Refresh();
            ShowStatus();
            ShowTablet();
        }

        public override void Tick()
        {
            if (_reload && !_app.Game.InFront) Reload();
            _presets.Tick();
            if (_seen != _lab.Changes) ShowStatus();
            // A few values and one string: the line changes only when the text does.
            ShowTablet();
        }

        /// <summary>The switch and the three fields to the settings and the output; the address and the code written back as the tablet shows them.</summary>
        private void TabletApply()
        {
            _settings.TabletOn = _tabletOn.Checked;
            var address = _tabletAddress.Box.Text.Trim();
            if (TabletLink.TryAddress(address, out var clean) && clean != address) _tabletAddress.Box.Text = address = clean;
            _settings.TabletAddress = address;
            _settings.TabletPort = int.TryParse(_tabletPort.Box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) ? port : 0;
            var code = _tabletCode.Box.Text.Trim();
            if (TabletLink.TryCode(code, out var digits) && TabletLink.CodeText(digits) != code) _tabletCode.Box.Text = code = TabletLink.CodeText(digits);
            _settings.TabletCode = code;
            _tablet.Configure(_settings.TabletOn, _settings.TabletAddress, _settings.TabletPort, _settings.TabletCode);
            _save();
            Say(_tabletMessage, "", Theme.Muted);
            ShowTablet();
        }

        private void TabletTest()
        {
            var started = _tablet.Test();
            Say(_tabletMessage, T.Get(started ? "xbox.tablet.testing" : "xbox.tablet.testOff"), started ? Theme.Muted : Theme.Bad);
            ShowTablet();
        }

        /// <summary>The tablet output's line: off, which field is wrong, the send error, or where it sends and how often.</summary>
        private void ShowTablet()
        {
            var state = _tablet.State;
            string text;
            switch (state)
            {
                case TabletState.Off: text = T.Get("xbox.tablet.state.off"); break;
                case TabletState.NoAddress: text = T.Get("xbox.tablet.state.noAddress"); break;
                case TabletState.BadAddress: text = T.Get("xbox.tablet.state.badAddress"); break;
                case TabletState.BadPort: text = T.Get("xbox.tablet.state.badPort"); break;
                case TabletState.NoCode: text = T.Get("xbox.tablet.state.noCode"); break;
                case TabletState.BadCode: text = T.Get("xbox.tablet.state.badCode"); break;
                case TabletState.Failing: text = T.Format("xbox.tablet.state.failing", _tablet.Target, _tablet.Error); break;
                default:
                    text = T.Format("xbox.tablet.state.sending", _tablet.Target, _tablet.PacketsPerSecond.ToString(T.Culture));
                    if (_tablet.Testing) text += " " + T.Get("xbox.tablet.state.test");
                    break;
            }
            if (text == _tabletShown) return;
            _tabletShown = text;
            var colour = state == TabletState.Off ? Theme.Muted : state == TabletState.Sending ? Theme.Ok : Theme.Bad;
            Say(_tabletStatus, text, colour);
        }

        private static string Percent(float v) => v.ToString("0", T.Culture) + "%";

        /// <summary>The rows from the feel again, after a feel preset put its values in (nothing is raised).</summary>
        private void Reload()
        {
            if (!_reload) return;
            _reload = false;
            _overall.SetQuietly(_lab.Feel.Overall * 100f);
            foreach (var rows in _effects) rows.Load();
        }

        /// <summary>The frequency, which on the Xbox is pulses a second, or "steady" at the top of the range.</summary>
        private static string Rate(float v) => v >= XboxFeel.Steady ? T.Get("xbox.rate.steady") : T.Format("xbox.rate.value", v.ToString("0", T.Culture));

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
            Say(_statusMessage, stopped ? T.Get("xbox.stopped") : T.Get("xbox.none"), stopped ? Theme.Ok : Theme.Bad);
            ShowStatus();
        }

        private void TestMotor(int which)
        {
            var played = _lab.TestMotor(which);
            // On XInput a trigger's test can only reach the grip on its side.
            var grips = played && which <= 1 && _lab.Path == XboxPath.XInput;
            Say(_motorMessage, !played ? T.Get("xbox.none") : grips ? T.Get("xbox.motor.xinput") : "", played ? Theme.Muted : Theme.Bad);
            ShowStatus();
        }

        private void TestInGame()
        {
            var played = _lab.TestInGame();
            if (!played) Say(_gameMessage, T.Get("xbox.none"), Theme.Bad);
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

        /// <summary>A row of buttons that try effects with the settings above, away from the road.</summary>
        private void AddTests(Card card, IEnumerable<(XboxEffect effect, int side)> tests)
        {
            Row? row = null;
            var n = 0;
            foreach (var (effect, side) in tests)
            {
                if (n++ % 4 == 0) row = card.Add(new Row { Gap = Theme.S(8) });
                var key = side < 0 ? "pad.test.KerbLeft" : side > 0 ? "pad.test.KerbRight" : "xbox.test." + effect;
                row!.Add(new PillButton(T.Get(key), PillKind.Secondary, Theme.Glyph.Play, (s, e) => Test(effect, side)));
            }
        }

        private void Test(XboxEffect effect, int side)
        {
            var played = _lab.TestEffect(effect, side == 0 ? -1 : side);
            Say(_testMessage, played ? "" : T.Get("xbox.none"), Theme.Bad);
            ShowStatus();
        }

        /// <summary>Every effect back to how it came, with the cue's place and the kerbs' speed (the switch and the overall strength stay).</summary>
        private void Defaults()
        {
            var fresh = new XboxFeel();
            _lab.Feel.cuePlace = fresh.cuePlace;
            _lab.Feel.kerbsFollowSpeed = fresh.kerbsFollowSpeed;
            foreach (var rows in _effects) rows.Reset();
            _save();
        }

        private static void Say(TextBlock block, string text, System.Drawing.Color colour)
        {
            block.Text = text;
            block.ForeColor = colour;
            block.Parent?.PerformLayout();
            block.Invalidate();
        }

        private void ShowStatus()
        {
            _seen = _lab.Changes;
            var pads = _lab.Pads;
            var path = _lab.Path;
            string title, description;
            if (path == XboxPath.None && _lab.OpenError != 0)
            {
                title = T.Get("xbox.status.busy");
                description = T.Format("xbox.status.busyHelp", _lab.OpenError.ToString(CultureInfo.InvariantCulture));
            }
            else if (path == XboxPath.None && pads.Count > 0)
            {
                title = T.Get("xbox.status.noPath");
                description = T.Get("xbox.status.noPathHelp");
            }
            else if (pads.Count > 0)
            {
                var first = pads[0];
                title = pads.Count == 1 ? T.Format("xbox.status.ready", first.Name) : T.Format("xbox.status.readyMany", pads.Count);
                description = T.Get(path == XboxPath.XInput ? "xbox.status.readyGrips" : "xbox.status.readyHelp");
            }
            else if (_lab.Error.Length > 0 && _lab.Looked)
            {
                title = T.Get("xbox.status.error");
                description = T.Format("xbox.status.errorHelp", _lab.Error);
            }
            else
            {
                title = _lab.Looked ? T.Get("xbox.status.missing") : T.Get("pad.looking");
                description = _lab.Looked ? T.Get("xbox.status.missingHelp") : "";
            }
            if (_status.Title != title || _status.Description != description) _status.Refresh(title, description);
            _pad.Value = pads.Count > 0 ? pads[0].Name : "—";
            _pad.ValueColor = pads.Count > 0 ? Theme.Ok : Theme.Text;
            _link.Value = LinkText(_lab.Link, pads);
            _path.Value = path == null ? "—" : T.Get("xbox.path." + path.Value);
            _path.ValueColor = path == XboxPath.Report || path == XboxPath.HidReport ? Theme.Ok : path == XboxPath.None ? Theme.Bad : Theme.Text;
            _motors.Value = _lab.Sent.IsOff ? T.Get("xbox.motors.still") : T.Get("xbox.motors.moving");
            var feel = _lab.Feel;
            _liveStat.Value = !feel.live ? T.Get("pad.live.state.off")
                : _lab.LiveDriving ? T.Get("pad.live.state.driving") : T.Get("pad.live.state.waiting");
            _liveStat.ValueColor = feel.live && _lab.LiveDriving ? Theme.Ok : Theme.Text;
            foreach (var stat in new[] { _pad, _link, _path, _motors, _liveStat }) stat.Invalidate();
            var fold = path == XboxPath.XInput;
            if (_foldShown != fold)
            {
                _foldShown = fold;
                _liveCard.Show(_fold, fold);
                _liveCard.Refresh();
            }
            ShowGameTest();
        }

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

        /// <summary>
        /// One live effect's rows (ADR-0035): on or off; its intensity and its frequency (the pulse's rhythm),
        /// each with a start and a top for the effects that grow with the slip; then its own extras: where
        /// the slip starts and peaks and the pedal it needs, where the shift cue is felt, whether the kerbs
        /// follow the speed. Greyed while it is off.
        /// </summary>
        private sealed class EffectRows
        {
            private readonly XboxPage _page;
            private readonly XboxEffect _effect;
            private readonly CheckRow _check;
            private readonly SliderRow? _strengthStart;
            private readonly SliderRow _strength;
            private readonly SliderRow _rate;
            private readonly SliderRow? _rateTop;
            private readonly SliderRow? _slipStart;
            private readonly SliderRow? _slipStartRear;
            private readonly SliderRow? _slipFull;
            private readonly SliderRow? _pedal;
            private readonly ChoiceRow? _place;
            private readonly CheckRow? _follow;

            public EffectRows(XboxPage page, Card card, XboxEffect effect)
            {
                _page = page;
                _effect = effect;
                var feel = page._lab.Feel;
                _check = card.Add(new CheckRow(T.Get("xbox.live." + effect)) { Help = T.Help("xbox.live." + effect) });
                var grows = XboxFeel.Grows(effect);
                if (grows)
                {
                    _strengthStart = card.Add(new SliderRow(T.Get("xbox.strength.start"), 5, 100, 5, Percent) { Help = T.Get("xbox.strength.start.help") });
                    _strengthStart.ValueChanged += (s, e) => Changed(() =>
                    {
                        // The top follows the start up, as the frequency's does.
                        var setting = feel[effect];
                        setting.strengthStart = _strengthStart.Value / 100f;
                        if (setting.strength < setting.strengthStart) setting.strength = setting.strengthStart;
                    });
                }
                var strengthKey = grows ? "xbox.strength.top" : "xbox.strength";
                _strength = card.Add(new SliderRow(T.Get(strengthKey), 0, 100, 5, Percent) { Help = T.Get(strengthKey + ".help") });
                var range = XboxFeel.RateRange(effect);
                var rateHelp = effect == XboxEffect.Kerbs ? "xbox.frequency.kerbs.help" : effect == XboxEffect.Impacts ? "xbox.frequency.impacts.help" : "xbox.frequency.help";
                _rate = card.Add(new SliderRow(T.Get(grows ? "xbox.frequency.start" : "xbox.frequency"), range.min, range.max, 1, Rate) { Help = T.Get(rateHelp) });
                _rate.ValueChanged += (s, e) => Changed(() => feel[effect].hz = _rate.Value);
                if (grows)
                {
                    _rateTop = card.Add(new SliderRow(T.Get("xbox.frequency.top"), range.min, range.max, 1, Rate) { Help = T.Get("xbox.frequency.help") });
                    _rateTop.ValueChanged += (s, e) => Changed(() => feel[effect].hzTop = _rateTop.Value);
                }
                if (XboxFeel.FollowsSlip(effect))
                {
                    _slipStart = card.Add(new SliderRow(T.Get("pad.slip.start"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStart.ValueChanged += (s, e) => Changed(() => feel[effect].slipStart = _slipStart.Value / 100f);
                    _slipStartRear = card.Add(new SliderRow(T.Get("pad.slip.startRear"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStartRear.ValueChanged += (s, e) => Changed(() => feel[effect].slipStartRear = _slipStartRear.Value / 100f);
                    _slipFull = card.Add(new SliderRow(T.Get("xbox.slip.full"), 25, PadFeel.SlipFullMax * 100f, 5, Percent) { Help = T.Get("xbox.slip.full.help") });
                    _slipFull.ValueChanged += (s, e) => Changed(() => feel[effect].slipFull = _slipFull.Value / 100f);
                    _pedal = card.Add(new SliderRow(T.Get("pad.pedal"), 0, 50, 1, Percent) { Help = T.Get("pad.pedal.help") });
                    _pedal.ValueChanged += (s, e) => Changed(() => feel[effect].pedal = _pedal.Value / 100f);
                }
                if (effect == XboxEffect.ShiftCue)
                {
                    // The same choice as the DualSense's (the owner, 2026-12-12), with the Xbox's names.
                    var places = Enum.GetValues(typeof(CuePlace)).Cast<CuePlace>().Select(c => (c.ToString(), T.Get("xbox.cue." + c)));
                    _place = card.Add(new ChoiceRow(T.Get("pad.cue.place"), places) { Help = T.Get("xbox.cue.help") });
                    _place.ValueChanged += (s, e) => Changed(() => feel.cuePlace = _place.Value);
                }
                if (effect == XboxEffect.Kerbs)
                {
                    _follow = card.Add(new CheckRow(T.Get("xbox.kerbs.follow")) { Help = T.Get("xbox.kerbs.follow.help") });
                    _follow.CheckedChanged += (s, e) => Changed(() => feel.kerbsFollowSpeed = _follow.Checked);
                }
                _check.CheckedChanged += (s, e) => Changed(() => feel[effect].on = _check.Checked);
                _strength.ValueChanged += (s, e) => Changed(() => feel[effect].strength = _strength.Value / 100f);
                Show();
            }

            private void Changed(Action change)
            {
                change();
                // The tops stay at or above the starts: the rows show where the numbers landed.
                _page._lab.Feel.Clean();
                Show();
                _page._save();
            }

            /// <summary>The rows from the settings again (a feel preset put its values in).</summary>
            public void Load() => Show();

            /// <summary>The rows from the settings, without raising their events.</summary>
            private void Show()
            {
                var feel = _page._lab.Feel;
                var setting = feel[_effect];
                _check.SetQuietly(setting.on);
                _strengthStart?.SetQuietly(setting.strengthStart * 100f);
                _strength.SetQuietly(setting.strength * 100f);
                _rate.SetQuietly(setting.hz);
                _rateTop?.SetQuietly(setting.hzTop);
                _slipStart?.SetQuietly(setting.slipStart * 100f);
                _slipStartRear?.SetQuietly(setting.slipStartRear * 100f);
                _slipFull?.SetQuietly(setting.slipFull * 100f);
                _pedal?.SetQuietly(setting.pedal * 100f);
                _place?.SetQuietly(feel.Cue.ToString());
                _follow?.SetQuietly(feel.kerbsFollowSpeed);
                var on = setting.on;
                _strength.Enabled = on;
                _rate.Enabled = on;
                foreach (var row in new[] { _strengthStart, _rateTop, _slipStart, _slipStartRear, _slipFull, _pedal })
                    if (row != null) row.Enabled = on;
                if (_place != null) _place.Enabled = on;
                if (_follow != null) _follow.Enabled = on;
            }

            public void Reset()
            {
                var fresh = XboxFeel.Default(_effect);
                var setting = _page._lab.Feel[_effect];
                setting.on = fresh.on;
                setting.strength = fresh.strength;
                setting.strengthStart = fresh.strengthStart;
                setting.hz = fresh.hz;
                setting.hzTop = fresh.hzTop;
                setting.slipStart = fresh.slipStart;
                setting.slipStartRear = fresh.slipStartRear;
                setting.slipFull = fresh.slipFull;
                setting.pedal = fresh.pedal;
                Show();
            }
        }
    }
}
