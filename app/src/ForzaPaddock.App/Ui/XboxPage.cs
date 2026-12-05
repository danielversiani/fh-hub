using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The Xbox controller (ADR-0028): what Windows sees, a test for each of the four motors, and the live
    /// effects that follow the car, with a button per effect to feel it away from the road. Nothing
    /// reaches the controller until the player presses a button or turns the live effects on.
    /// </summary>
    internal sealed class XboxPage : Page
    {
        private readonly XboxLab _lab;
        private readonly Action _save;
        private readonly Card _status = new Card("Xbox") { Highlight = true };
        private readonly Stat _pad = new Stat(T.Get("xbox.stat.pad"));
        private readonly Stat _link = new Stat(T.Get("xbox.stat.link"));
        private readonly Stat _motors = new Stat(T.Get("xbox.stat.motors"));
        private readonly Stat _liveStat = new Stat(T.Get("pad.stat.live"));
        private readonly TextBlock _statusMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Toggle _live = new Toggle(T.Get("xbox.live.on"), T.Get("xbox.live.on.description"));
        private readonly SliderRow _overall;
        private readonly List<EffectRows> _effects = new List<EffectRows>();
        private readonly TextBlock _motorMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _testMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private int _seen = -1;

        public XboxPage(XboxLab lab, Action save) : base(T.Get("page.xbox"))
        {
            _lab = lab;
            _save = save;
            Content.Add(_status);
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_pad);
            stats.Add(_link);
            stats.Add(_motors);
            stats.Add(_liveStat);
            var statusRow = _status.Add(new Row { Gap = Theme.S(10) });
            statusRow.Add(new PillButton(T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, (s, e) => Look()));
            statusRow.Add(new PillButton(T.Get("xbox.stop"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Stop()));
            statusRow.Add(new PillButton(T.Get("xbox.log"), PillKind.Ghost, Theme.Glyph.Open, (s, e) => OpenLog()));
            _status.Add(_statusMessage);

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

            var live = Content.Add(new Card(T.Get("xbox.live.eyebrow"), T.Get("xbox.live.title"), T.Get("xbox.live.description")));
            live.Add(new TextBlock(T.Get("xbox.live.game"), Theme.BodySemibold(9.5f), Theme.Text));
            live.Add(_live);
            _live.SetQuietly(_lab.Feel.live);
            _live.CheckedChanged += (s, e) =>
            {
                _lab.SetLive(_live.Checked);
                _save();
                ShowStatus();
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
            AddTests(live, new[] { (XboxEffect.Kerbs, -1), (XboxEffect.Kerbs, 1), (XboxEffect.Impacts, 0), (XboxEffect.Engine, 0) });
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
            if (!_lab.Looked) _lab.Refresh();
            ShowStatus();
        }

        public override void Tick()
        {
            if (_seen != _lab.Changes) ShowStatus();
        }

        private static string Percent(float v) => v.ToString("0", CultureInfo.CurrentCulture) + "%";

        /// <summary>Pulses a second, or "on" at the top of the range.</summary>
        private static string Rate(float v) => v >= XboxFeel.Steady ? T.Get("xbox.rate.steady") : T.Format("xbox.rate.value", v.ToString("0", CultureInfo.CurrentCulture));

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
                Say(_statusMessage, e.Message, Theme.Bad);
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
            Say(_motorMessage, played ? "" : T.Get("xbox.none"), Theme.Bad);
            ShowStatus();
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

        /// <summary>Every effect back to how it came (the switch and the overall strength stay).</summary>
        private void Defaults()
        {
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
            string title, description;
            if (pads.Count > 0)
            {
                var first = pads[0];
                title = pads.Count == 1 ? T.Format("xbox.status.ready", first.Name) : T.Format("xbox.status.readyMany", pads.Count);
                description = T.Get("xbox.status.readyHelp");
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
            _link.Value = pads.Count > 0 ? T.Get(pads[0].Wireless ? "xbox.link.wireless" : "xbox.link.cable") : "—";
            _motors.Value = _lab.Sent.IsOff ? T.Get("xbox.motors.still") : T.Get("xbox.motors.moving");
            var feel = _lab.Feel;
            _liveStat.Value = !feel.live ? T.Get("pad.live.state.off")
                : _lab.LiveDriving ? T.Get("pad.live.state.driving") : T.Get("pad.live.state.waiting");
            _liveStat.ValueColor = feel.live && _lab.LiveDriving ? Theme.Ok : Theme.Text;
            foreach (var stat in new[] { _pad, _link, _motors, _liveStat }) stat.Invalidate();
        }

        /// <summary>
        /// One live effect's rows: on or off, its strength and, where it has them, its rhythm and, for the
        /// slip effects, where the pulse starts and peaks and the pedal it needs. Greyed while it is off.
        /// </summary>
        private sealed class EffectRows
        {
            private readonly XboxPage _page;
            private readonly XboxEffect _effect;
            private readonly CheckRow _check;
            private readonly SliderRow _strength;
            private readonly SliderRow? _rate;
            private readonly SliderRow? _rateTop;
            private readonly SliderRow? _slipStart;
            private readonly SliderRow? _slipStartRear;
            private readonly SliderRow? _slipFull;
            private readonly SliderRow? _pedal;

            public EffectRows(XboxPage page, Card card, XboxEffect effect)
            {
                _page = page;
                _effect = effect;
                var feel = page._lab.Feel;
                _check = card.Add(new CheckRow(T.Get("xbox.live." + effect)) { Help = T.Help("xbox.live." + effect) });
                _strength = card.Add(new SliderRow(T.Get("pad.strength"), 0, 100, 5, Percent) { Help = T.Get("xbox.strength.help") });
                var slip = XboxFeel.FollowsSlip(effect);
                if (slip)
                {
                    _slipStart = card.Add(new SliderRow(T.Get("pad.slip.start"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStart.ValueChanged += (s, e) => Changed(() => feel[effect].slipStart = _slipStart.Value / 100f);
                    _slipStartRear = card.Add(new SliderRow(T.Get("pad.slip.startRear"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStartRear.ValueChanged += (s, e) => Changed(() => feel[effect].slipStartRear = _slipStartRear.Value / 100f);
                    _slipFull = card.Add(new SliderRow(T.Get("xbox.slip.full"), 25, PadFeel.SlipFullMax * 100f, 5, Percent) { Help = T.Get("xbox.slip.full.help") });
                    _slipFull.ValueChanged += (s, e) => Changed(() => feel[effect].slipFull = _slipFull.Value / 100f);
                }
                var range = XboxFeel.RateRange(effect);
                if (range != null)
                {
                    _rate = card.Add(new SliderRow(T.Get(slip ? "xbox.rate.start" : "xbox.rate"), range.Value.min, range.Value.max, 1, Rate) { Help = T.Get("xbox.rate.help") });
                    _rate.ValueChanged += (s, e) => Changed(() => feel[effect].hz = _rate.Value);
                    if (slip)
                    {
                        _rateTop = card.Add(new SliderRow(T.Get("xbox.rate.top"), range.Value.min, range.Value.max, 1, Rate) { Help = T.Get("xbox.rate.help") });
                        _rateTop.ValueChanged += (s, e) => Changed(() => feel[effect].hzTop = _rateTop.Value);
                    }
                }
                if (slip)
                {
                    _pedal = card.Add(new SliderRow(T.Get("pad.pedal"), 0, 50, 1, Percent) { Help = T.Get("pad.pedal.help") });
                    _pedal.ValueChanged += (s, e) => Changed(() => feel[effect].pedal = _pedal.Value / 100f);
                }
                _check.CheckedChanged += (s, e) => Changed(() => feel[effect].on = _check.Checked);
                _strength.ValueChanged += (s, e) => Changed(() => feel[effect].strength = _strength.Value / 100f);
                Show();
            }

            private void Changed(Action change)
            {
                change();
                // The top rhythm stays at or above the start: the rows show where the numbers landed.
                _page._lab.Feel.Clean();
                Show();
                _page._save();
            }

            /// <summary>The rows from the settings, without raising their events.</summary>
            private void Show()
            {
                var setting = _page._lab.Feel[_effect];
                _check.SetQuietly(setting.on);
                _strength.SetQuietly(setting.strength * 100f);
                _rate?.SetQuietly(setting.hz);
                _rateTop?.SetQuietly(setting.hzTop);
                _slipStart?.SetQuietly(setting.slipStart * 100f);
                _slipStartRear?.SetQuietly(setting.slipStartRear * 100f);
                _slipFull?.SetQuietly(setting.slipFull * 100f);
                _pedal?.SetQuietly(setting.pedal * 100f);
                var on = setting.on;
                _strength.Enabled = on;
                foreach (var row in new[] { _rate, _rateTop, _slipStart, _slipStartRear, _slipFull, _pedal })
                    if (row != null) row.Enabled = on;
            }

            public void Reset()
            {
                var fresh = XboxFeel.Default(_effect);
                var setting = _page._lab.Feel[_effect];
                setting.on = fresh.on;
                setting.strength = fresh.strength;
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
