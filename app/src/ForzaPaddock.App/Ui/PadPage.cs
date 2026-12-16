using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The DualSense (ADR-0026): the controller's status and the live effects that follow the car, with
    /// a button per effect to feel it away from the road. Nothing reaches the controller until the player
    /// presses a button or turns the live effects on.
    /// </summary>
    internal sealed class PadPage : Page
    {
        private readonly MainForm _app;
        private readonly PadLab _lab;
        /// <summary>The feel presets (2026-12-15), the same list as on the Xbox page.</summary>
        private readonly FeelPresetsPanel _presets;
        /// <summary>A feel preset put its values in: the rows show them again once the page shows with the game behind.</summary>
        private bool _reload;
        private readonly Card _status = new Card("DualSense") { Highlight = true };
        private readonly Stat _pad = new Stat(T.Get("pad.stat.pad"));
        private readonly Stat _speaker = new Stat(T.Get("pad.stat.speaker"));
        private readonly Stat _triggers = new Stat(T.Get("pad.stat.triggers"));
        private readonly Stat _liveStat = new Stat(T.Get("pad.stat.live"));
        private readonly TextBlock _statusMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Action _save;
        private readonly Toggle _live = new Toggle(T.Get("pad.live.on"), T.Get("pad.live.on.description"));
        private readonly Toggle _try = new Toggle(T.Get("pad.try"), T.Get("pad.try.description"));
        /// <summary>Waits for the player to stop moving a setting before "test on change" plays it.</summary>
        private readonly System.Windows.Forms.Timer _tryTimer = new System.Windows.Forms.Timer { Interval = 450 };
        private FeelEffect? _tryEffect;
        private readonly SliderRow _body;
        private readonly List<EffectRows> _effects = new List<EffectRows>();
        private readonly TextBlock _liveMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _testMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Stopwatch _sinceDsx = Stopwatch.StartNew();
        private int _seen = -1;
        private bool _dsx;
        private bool _looking;

        public PadPage(MainForm app, PadLab lab, Action save) : base(T.Get("page.pad"))
        {
            _app = app;
            _lab = lab;
            _save = save;
            Content.Add(_status);
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_pad);
            stats.Add(_speaker);
            stats.Add(_triggers);
            stats.Add(_liveStat);
            var statusRow = _status.Add(new Row { Gap = Theme.S(10) });
            statusRow.Add(new PillButton(T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, (s, e) => Look()));
            statusRow.Add(new PillButton(T.Get("pad.release"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Release()));
            _status.Add(_statusMessage);

            // The feel presets, before the effects they keep (2026-12-15).
            _presets = new FeelPresetsPanel(app, this);
            Content.Add(_presets.Card);
            app.FeelApplied += () => _reload = true;

            var live = Content.Add(new Card(T.Get("pad.live.eyebrow"), T.Get("pad.live.title"), T.Get("pad.live.description")));
            live.Add(_live);
            _live.SetQuietly(_lab.Feel.live);
            _live.CheckedChanged += (s, e) =>
            {
                _lab.SetLive(_live.Checked);
                if (_live.Checked && !_lab.Looked) Look();
                _save();
                ShowStatus();
            };
            live.Add(_try);
            _try.SetQuietly(_lab.Feel.tryOnChange);
            _try.CheckedChanged += (s, e) =>
            {
                _lab.Feel.tryOnChange = _try.Checked;
                _save();
            };
            _tryTimer.Tick += (s, e) =>
            {
                _tryTimer.Stop();
                if (_tryEffect is FeelEffect effect && _lab.Feel.tryOnChange && _lab.Feel[effect].on) Test(effect, 0);
            };
            _body = live.Add(new SliderRow(T.Get("pad.live.body"), 0, 100, 5, Percent) { Help = T.Get("pad.help.body") });
            _body.SetQuietly(_lab.HapticVolume * 100f);
            _body.ValueChanged += (s, e) =>
            {
                _lab.HapticVolume = _body.Value / 100f;
                _save();
            };
            live.Add(new TextBlock(T.Get("pad.live.game"), Theme.Body(9f), Theme.Text));
            live.Add(new TextBlock(T.Get("pad.live.group.triggers"), Theme.BodySemibold(9.5f), Theme.Text));
            var all = Enum.GetValues(typeof(FeelEffect)).Cast<FeelEffect>().ToArray();
            foreach (var effect in all.Where(PadFeel.OnTrigger)) _effects.Add(new EffectRows(this, live, effect));
            AddTests(live, all.Where(PadFeel.OnTrigger).Select(e => (e, 0)));
            live.Add(new TextBlock(T.Get("pad.live.group.body"), Theme.BodySemibold(9.5f), Theme.Text));
            foreach (var effect in all.Where(e => !PadFeel.OnTrigger(e))) _effects.Add(new EffectRows(this, live, effect));
            AddTests(live, new[] { (FeelEffect.Kerbs, -1), (FeelEffect.Kerbs, 1), (FeelEffect.Puddles, 0), (FeelEffect.Impacts, 0), (FeelEffect.Shifts, 0), (FeelEffect.Engine, 0) });
            live.Add(_testMessage);
            var liveButtons = live.Add(new Row { Gap = Theme.S(10) });
            liveButtons.Add(new PillButton(T.Get("pad.live.defaults"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Defaults()));
            live.Add(new TextBlock(T.Get("pad.live.note"), Theme.Body(9f), Theme.Muted));
            live.Add(_liveMessage);

            var steps = Content.Add(new Card(T.Get("pad.steps.eyebrow"), T.Get("pad.steps.title")));
            for (var i = 1; i <= 5; i++)
                steps.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Get("pad.steps." + i), Theme.Body(9.5f)));
            ShowStatus();
        }

        public override void Entered()
        {
            _presets.Entered();
            Reload();
            CheckDsx();
            if (!_lab.Looked) Look();
            else ShowStatus();
        }

        public override void Tick()
        {
            if (_reload && !_app.Game.InFront) Reload();
            _presets.Tick();
            if (_sinceDsx.ElapsedMilliseconds >= 3000) CheckDsx();
            if (_seen != _lab.Changes) ShowStatus();
            else ShowLive();
        }

        private static string Percent(float v) => v.ToString("0", T.Culture) + "%";

        /// <summary>The rows from the feel again, after a feel preset put its values in (nothing is raised).</summary>
        private void Reload()
        {
            if (!_reload) return;
            _reload = false;
            _body.SetQuietly(_lab.HapticVolume * 100f);
            foreach (var rows in _effects) rows.Load();
        }

        /// <summary>"Test on change": plays this effect once the player stops moving its settings.</summary>
        private void TryLater(FeelEffect effect)
        {
            if (!_lab.Feel.tryOnChange) return;
            _tryEffect = effect;
            _tryTimer.Stop();
            _tryTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tryTimer.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>A row of buttons that try effects with the settings above, away from the road.</summary>
        private void AddTests(Card card, IEnumerable<(FeelEffect effect, int side)> tests)
        {
            Row? row = null;
            var n = 0;
            foreach (var (effect, side) in tests)
            {
                if (n++ % 4 == 0) row = card.Add(new Row { Gap = Theme.S(8) });
                var key = side < 0 ? "pad.test.KerbLeft" : side > 0 ? "pad.test.KerbRight" : "pad.test." + effect;
                row!.Add(new PillButton(T.Get(key), PillKind.Secondary, Theme.Glyph.Play, (s, e) => Test(effect, side)));
            }
        }

        private void Test(FeelEffect effect, int side)
        {
            var feel = _lab.Feel;
            bool triggerOk = true, bodyOk = true;
            if (PadFeel.OnTrigger(effect) && (effect != FeelEffect.ShiftCue || feel.CueOnTrigger))
                triggerOk = _lab.TestTrigger(effect);
            if (!PadFeel.OnTrigger(effect) || (effect == FeelEffect.ShiftCue && feel.CueOnBody))
                bodyOk = _lab.TestBody(effect, side == 0 ? -1 : side);
            ShowStatus();
            var problem = triggerOk && bodyOk ? "" : (!bodyOk ? SpeakerProblem() : null) ?? T.Get("pad.test.failed");
            Say(_testMessage, problem, Theme.Bad);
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

        /// <summary>Every effect back to how it came (the switch and the overall strength stay).</summary>
        private void Defaults()
        {
            _lab.Feel.brakeCurve = TriggerSamples.DefaultCurve;
            _lab.Feel.cuePlace = nameof(CuePlace.Trigger);
            foreach (var rows in _effects) rows.Reset();
            _save();
        }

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

        private void ShowLive()
        {
            var feel = _lab.Feel;
            var value = !feel.live ? T.Get("pad.live.state.off")
                : _lab.LiveDriving ? T.Get("pad.live.state.driving") : T.Get("pad.live.state.waiting");
            var colour = feel.live && _lab.LiveDriving ? Theme.Ok : Theme.Text;
            if (_liveStat.ValueColor != colour)
            {
                _liveStat.ValueColor = colour;
                _liveStat.Invalidate();
            }
            _liveStat.Value = value;
            var message = _lab.LiveError.Length > 0 ? T.Format("pad.live.error", _lab.LiveError)
                : feel.live && _dsx ? T.Get("pad.live.dsx")
                : "";
            if (_liveMessage.Text != message) Say(_liveMessage, message, Theme.Bad);
        }

        /// <summary>
        /// One live effect's rows: on or off, its strength and, where it has them, its frequency, the
        /// brake's curve, where the shift cue is felt and, for the slip effects, where the shake starts and
        /// peaks, its two frequencies and the pedal it needs. All greyed while the effect is off.
        /// </summary>
        private sealed class EffectRows
        {
            private readonly PadPage _page;
            private readonly FeelEffect _effect;
            private readonly CheckRow _check;
            private readonly SliderRow _strength;
            private readonly SliderRow? _hz;
            private readonly SliderRow? _hzTop;
            private readonly SliderRow? _slipStart;
            private readonly SliderRow? _slipStartRear;
            private readonly SliderRow? _slipFull;
            private readonly SliderRow? _pedal;
            private readonly SliderRow? _curve;
            private readonly ChoiceRow? _place;

            public EffectRows(PadPage page, Card card, FeelEffect effect)
            {
                _page = page;
                _effect = effect;
                var feel = page._lab.Feel;
                var setting = feel[effect];
                _check = card.Add(new CheckRow(T.Get("pad.live." + effect)));
                // The brake's strength is its weight at the bottom; the curve keeps the top light.
                var slip = PadFeel.FollowsSlip(effect);
                var strengthLabel = effect == FeelEffect.BrakeWeight ? "pad.strength.end" : slip ? "pad.strength.shake" : "pad.strength";
                _strength = card.Add(new SliderRow(T.Get(strengthLabel), 0, 100, 5, Percent) { Help = T.Get(strengthLabel + ".help") });
                if (slip)
                {
                    _slipStart = card.Add(new SliderRow(T.Get("pad.slip.start"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStart.ValueChanged += (s, e) => Changed(() => feel[effect].slipStart = _slipStart.Value / 100f);
                    _slipStartRear = card.Add(new SliderRow(T.Get("pad.slip.startRear"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent) { Help = T.Get("pad.slip.start.help") });
                    _slipStartRear.ValueChanged += (s, e) => Changed(() => feel[effect].slipStartRear = _slipStartRear.Value / 100f);
                    _slipFull = card.Add(new SliderRow(T.Get("pad.slip.full"), 25, PadFeel.SlipFullMax * 100f, 5, Percent) { Help = T.Get("pad.slip.full.help") });
                    _slipFull.ValueChanged += (s, e) => Changed(() => feel[effect].slipFull = _slipFull.Value / 100f);
                }
                if (effect == FeelEffect.BrakeWeight)
                {
                    _curve = card.Add(new SliderRow(T.Get("pad.curve"), 0, 100, 5, Percent) { Help = T.Get("pad.curve.help") });
                    _curve.ValueChanged += (s, e) => Changed(() => feel.brakeCurve = _curve.Value / 100f);
                }
                if (effect == FeelEffect.ShiftCue)
                {
                    var places = Enum.GetValues(typeof(CuePlace)).Cast<CuePlace>().Select(c => (c.ToString(), T.Get("pad.cue." + c)));
                    _place = card.Add(new ChoiceRow(T.Get("pad.cue.place"), places));
                    _place.ValueChanged += (s, e) => Changed(() => feel.cuePlace = _place.Value);
                }
                var range = PadFeel.HzRange(effect);
                if (range != null)
                {
                    var step = range.Value.max > 150f ? 5f : 1f;
                    _hz = card.Add(new SliderRow(T.Get(slip ? "pad.frequency.start" : "pad.frequency"), range.Value.min, range.Value.max, step, Hz) { Help = T.Get("pad.frequency.help") });
                    _hz.ValueChanged += (s, e) => Changed(() => feel[effect].hz = _hz.Value);
                    if (slip)
                    {
                        _hzTop = card.Add(new SliderRow(T.Get("pad.frequency.top"), range.Value.min, range.Value.max, step, Hz) { Help = T.Get("pad.frequency.help") });
                        _hzTop.ValueChanged += (s, e) => Changed(() => feel[effect].hzTop = _hzTop.Value);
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

            private static string Hz(float v) => v.ToString("0", T.Culture) + " Hz";

            private void Changed(Action change)
            {
                change();
                if (PadFeel.FollowsSlip(_effect))
                {
                    // The peak stays after the start: the rows show where the numbers landed.
                    _page._lab.Feel.Clean();
                    Show();
                }
                else Fit();
                _page._save();
                _page.TryLater(_effect);
            }

            /// <summary>The rows from the settings again (a feel preset put its values in).</summary>
            public void Load() => Show();

            /// <summary>The rows from the settings, without raising their events.</summary>
            private void Show()
            {
                var feel = _page._lab.Feel;
                var setting = feel[_effect];
                _check.SetQuietly(setting.on);
                _strength.SetQuietly(setting.strength * 100f);
                _hz?.SetQuietly(setting.hz);
                _hzTop?.SetQuietly(setting.hzTop);
                _slipStart?.SetQuietly(setting.slipStart * 100f);
                _slipStartRear?.SetQuietly(setting.slipStartRear * 100f);
                _slipFull?.SetQuietly(setting.slipFull * 100f);
                _pedal?.SetQuietly(setting.pedal * 100f);
                _curve?.SetQuietly(feel.brakeCurve * 100f);
                _place?.SetQuietly(feel.Cue.ToString());
                Fit();
            }

            private void Fit()
            {
                var on = _page._lab.Feel[_effect].on;
                _strength.Enabled = on;
                foreach (var row in new[] { _hz, _hzTop, _slipStart, _slipStartRear, _slipFull, _pedal, _curve })
                    if (row != null) row.Enabled = on;
                if (_place != null) _place.Enabled = on;
            }

            public void Reset()
            {
                var fresh = PadFeel.Default(_effect);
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

        private void Look()
        {
            if (_looking) return;
            _looking = true;
            _status.Refresh(T.Get("pad.looking"), "");
            // The search runs away from the window; its answer is handed back to the window's thread.
            PadLab.LookAsync().ContinueWith(t =>
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    _looking = false;
                    return;
                }
                BeginInvoke((Action)(() =>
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
            Say(_statusMessage, released ? T.Get("pad.released") : T.Get("pad.notSent"), released ? Theme.Ok : Theme.Bad);
            ShowStatus();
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
            var hid = _lab.Hid;
            string title, description;
            switch (hid.State)
            {
                case PadState.Ready:
                    title = T.Format("pad.status.ready", hid.Model, hid.Link == PadLink.Usb ? "USB" : "Bluetooth");
                    description = hid.Link == PadLink.Usb ? T.Get("pad.status.readyUsb") : T.Get("pad.status.readyBluetooth");
                    break;
                case PadState.Busy:
                    title = T.Get("pad.status.busy");
                    description = T.Format("pad.status.busyHelp", hid.Error);
                    break;
                case PadState.Hidden:
                    title = T.Get("pad.status.hidden");
                    description = T.Get("pad.status.hiddenHelp");
                    break;
                default:
                    title = _lab.Looked ? T.Get("pad.status.missing") : T.Get("pad.looking");
                    description = _lab.Looked ? T.Get("pad.status.missingHelp") : "";
                    break;
            }
            if (_status.Title != title || _status.Description != description) _status.Refresh(title, description);
            _pad.Value = hid.State == PadState.Ready ? hid.Model + " · " + (hid.Link == PadLink.Usb ? "USB" : "Bluetooth") : "—";
            _pad.ValueColor = hid.State == PadState.Ready ? Theme.Ok : Theme.Text;
            var speaker = _lab.Speaker;
            _speaker.Value = speaker.HasActuators ? T.Format("pad.speaker.ok", speaker.Channels, speaker.Rate / 1000)
                : speaker.Found ? T.Format("pad.speaker.few", speaker.Channels)
                : speaker.Disabled ? T.Get("pad.speaker.off") : "—";
            _speaker.ValueColor = speaker.HasActuators ? Theme.Ok : speaker.Found || speaker.Disabled ? Theme.Bad : Theme.Text;
            if (speaker.Disabled && _testMessage.Text.Length == 0) Say(_testMessage, T.Format("pad.speaker.disabled", speaker.Name), Theme.Bad);
            _triggers.Value = _lab.TriggersHeld ? T.Get("pad.triggers.held") : T.Get("pad.triggers.free");
            _seen = _lab.Changes;
            ShowLive();
        }
    }
}
