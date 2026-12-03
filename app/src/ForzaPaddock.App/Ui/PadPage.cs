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
    /// The DualSense (ADR-0026): the live effects that follow the car (stage 2), the recording of Race
    /// Element's effects to compare with them, and the lab to try trigger effects and body haptics away
    /// from the game (stage 1). Nothing reaches the controller until the player presses a button or turns
    /// the live effects on.
    /// </summary>
    internal sealed class PadPage : Page
    {
        /// <summary>Recording this long without a message from Race Element: its port is likely still DSX's.</summary>
        private const long QuietRelayMs = 15000;

        private readonly PadLab _lab;
        private readonly DsxRelay _relay;
        private readonly Action _openFolder;
        private readonly PillButton _relayButton;
        private readonly TextBlock _relayMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly int _dsxPort;
        private readonly Card _status = new Card("DualSense") { Highlight = true };
        private readonly Stat _pad = new Stat(T.Get("pad.stat.pad"));
        private readonly Stat _speaker = new Stat(T.Get("pad.stat.speaker"));
        private readonly Stat _triggers = new Stat(T.Get("pad.stat.triggers"));
        private readonly Stat _liveStat = new Stat(T.Get("pad.stat.live"));
        private readonly Action _save;
        private readonly Toggle _live = new Toggle(T.Get("pad.live.on"), T.Get("pad.live.on.description"));
        private readonly SliderRow _body;
        private readonly SliderRow _volume;
        private readonly List<EffectRows> _effects = new List<EffectRows>();
        private readonly TextBlock _liveMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _sent = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _testMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Stopwatch _sinceDsx = Stopwatch.StartNew();
        private int _seen = -1;
        private bool _dsx;
        private readonly TriggerRows _left;
        private readonly TriggerRows _right;
        private readonly CheckRow _repeat;
        private readonly TextBlock _triggerMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _hapticMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly System.Diagnostics.Stopwatch _sinceSend = System.Diagnostics.Stopwatch.StartNew();
        private bool _looking;

        public PadPage(PadLab lab, DsxRelay relay, Action save, Action openFolder) : base(T.Get("page.pad"))
        {
            _lab = lab;
            _relay = relay;
            _save = save;
            _openFolder = openFolder;
            _dsxPort = DsxRelay.ReadDsxPort();
            Content.Add(_status);
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_pad);
            stats.Add(_speaker);
            stats.Add(_triggers);
            stats.Add(_liveStat);
            var statusRow = _status.Add(new Row { Gap = Theme.S(10) });
            statusRow.Add(new PillButton(T.Get("pad.look"), PillKind.Secondary, Theme.Glyph.Search, (s, e) => Look()));
            statusRow.Add(new PillButton(T.Get("pad.release"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Release()));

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
            _body = live.Add(new SliderRow(T.Get("pad.live.body"), 0, 100, 5, Percent));
            _body.SetQuietly(_lab.HapticVolume * 100f);
            _body.ValueChanged += (s, e) => SetVolume(_body.Value);
            live.Add(new TextBlock(T.Get("pad.live.game"), Theme.Body(9f), Theme.Text));
            live.Add(_sent);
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

            var record = Content.Add(new Card(T.Get("pad.relay.eyebrow"), T.Get("pad.relay.title"), T.Get("pad.relay.description")));
            for (var i = 1; i <= 5; i++)
                record.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Format("pad.relay.step" + i, DsxCapture.RelayPort, _dsxPort), Theme.Body(9.5f)));
            var recordRow = record.Add(new Row { Gap = Theme.S(10) });
            _relayButton = recordRow.Add(new PillButton(T.Get("pad.relay.start"), PillKind.Primary, Theme.Glyph.Record, (s, e) => ToggleRelay()));
            recordRow.Add(new PillButton(T.Get("pad.relay.folder"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => _openFolder()));
            record.Add(_relayMessage);

            var triggers = Content.Add(new Card(T.Get("pad.triggers.eyebrow"), T.Get("pad.triggers.title"), T.Get("pad.triggers.description")));
            _left = new TriggerRows(triggers, "L2", TriggerSample.BrakeRamp);
            _right = new TriggerRows(triggers, "R2", TriggerSample.Wheelspin);
            _repeat = triggers.Add(new CheckRow(T.Get("pad.repeat")));
            var apply = triggers.Add(new Row { Gap = Theme.S(10) });
            apply.Add(new PillButton(T.Get("pad.apply"), PillKind.Primary, Theme.Glyph.Check, (s, e) => Apply()));
            apply.Add(new PillButton(T.Get("pad.release"), PillKind.Secondary, Theme.Glyph.Stop, (s, e) => Release()));
            triggers.Add(_triggerMessage);

            var haptics = Content.Add(new Card(T.Get("pad.haptics.eyebrow"), T.Get("pad.haptics.title"), T.Get("pad.haptics.description")));
            _volume = haptics.Add(new SliderRow(T.Get("pad.haptics.volume"), 0, 100, 5, Percent));
            _volume.SetQuietly(_lab.HapticVolume * 100f);
            _volume.ValueChanged += (s, e) => SetVolume(_volume.Value);
            var samples = Enum.GetValues(typeof(HapticSample)).Cast<HapticSample>().ToArray();
            for (var start = 0; start < samples.Length; start += 4)
            {
                var row = haptics.Add(new Row { Gap = Theme.S(8) });
                foreach (var sample in samples.Skip(start).Take(4))
                    row.Add(new PillButton(T.Get("pad.sample." + sample), PillKind.Secondary, Theme.Glyph.Play, (s, e) => Play(sample)));
            }
            var stop = haptics.Add(new Row());
            stop.Add(new PillButton(T.Get("pad.haptics.stop"), PillKind.Ghost, Theme.Glyph.Stop, (s, e) => _lab.StopHaptics()));
            haptics.Add(_hapticMessage);

            var steps = Content.Add(new Card(T.Get("pad.steps.eyebrow"), T.Get("pad.steps.title")));
            for (var i = 1; i <= 5; i++)
                steps.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Get("pad.steps." + i), Theme.Body(9.5f)));
            ShowStatus();
        }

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
            if (_relay.Running) ShowRelay();
            if (!_repeat.Checked || !_lab.TriggersHeld || _sinceSend.ElapsedMilliseconds < 1000) return;
            _sinceSend.Restart();
            if (!_lab.Resend()) ShowStatus();
        }

        private static string Percent(float v) => v.ToString("0", CultureInfo.CurrentCulture) + "%";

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
            bool tried = false, ok = true;
            if (PadFeel.OnTrigger(effect) && (effect != FeelEffect.ShiftCue || feel.CueOnTrigger))
            {
                tried = true;
                ok &= _lab.TestTrigger(effect);
            }
            if (!PadFeel.OnTrigger(effect) || (effect == FeelEffect.ShiftCue && feel.CueOnBody))
            {
                tried = true;
                ok &= _lab.TestBody(effect, side == 0 ? -1 : side);
            }
            ShowStatus();
            Say(_testMessage, !tried ? "" : ok ? "" : T.Get("pad.test.failed"), Theme.Bad);
        }

        /// <summary>Every effect back to how it came (the switch and the overall strength stay).</summary>
        private void Defaults()
        {
            _lab.Feel.brakeCurve = TriggerSamples.DefaultCurve;
            _lab.Feel.cuePlace = nameof(CuePlace.Trigger);
            foreach (var rows in _effects) rows.Reset();
            _save();
        }

        /// <summary>The body haptics' overall strength: one value, shown in the live card and in the lab.</summary>
        private void SetVolume(float percent)
        {
            _lab.HapticVolume = percent / 100f;
            _body.SetQuietly(percent);
            _volume.SetQuietly(percent);
            _save();
        }

        private void ToggleRelay()
        {
            if (_relay.Running)
            {
                _relay.Stop();
                var files = string.Join(" · ", new[] { _relay.LogPath, _relay.TelemetryPath }.Where(f => f != null).Select(f => System.IO.Path.GetFileName(f!)));
                var text = _relay.FromRe == 0 ? T.Format("pad.relay.empty", _dsxPort)
                    : T.Format("pad.relay.saved", _relay.FromRe, files, _dsxPort);
                Say(_relayMessage, text, _relay.FromRe == 0 ? Theme.Bad : Theme.Ok);
            }
            else if (_relay.Start()) ShowRelay();
            else
            {
                var text = _relay.Problem == RelayProblem.SamePort ? T.Format("pad.relay.samePort", DsxCapture.RelayPort)
                    : _relay.Problem == RelayProblem.PortTaken ? T.Format("pad.relay.portTaken", DsxCapture.RelayPort, _relay.Error)
                    : T.Format("pad.relay.failed", _relay.Error);
                Say(_relayMessage, text, Theme.Bad);
            }
            var on = _relay.Running;
            _relayButton.Set(on ? T.Get("pad.relay.stop") : T.Get("pad.relay.start"), on ? PillKind.Danger : PillKind.Primary, on ? Theme.Glyph.Stop : Theme.Glyph.Record);
            ShowStatus();
        }

        private void ShowRelay()
        {
            var since = DateTime.UtcNow - _relay.StartedUtc;
            var quiet = _relay.FromRe == 0 && since.TotalMilliseconds >= QuietRelayMs;
            var text = quiet ? T.Format("pad.relay.nothing", DsxCapture.RelayPort)
                : T.Format("pad.relay.running", ((int)since.TotalMinutes).ToString(CultureInfo.InvariantCulture) + ":" + since.Seconds.ToString("00", CultureInfo.InvariantCulture), _relay.FromRe, _relay.FromDsx);
            if (_relay.LogCut) text += " " + T.Format("pad.relay.cut", _relay.Error);
            if (_relayMessage.Text != text) Say(_relayMessage, text, quiet || _relay.LogCut ? Theme.Bad : Theme.Muted);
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
            var value = !feel.live ? T.Get("pad.live.state.off") : _lab.Paused ? T.Get("pad.live.state.paused")
                : _lab.LiveDriving ? T.Get("pad.live.state.driving") : T.Get("pad.live.state.waiting");
            var colour = feel.live && !_lab.Paused && _lab.LiveDriving ? Theme.Ok : Theme.Text;
            if (_liveStat.ValueColor != colour)
            {
                _liveStat.ValueColor = colour;
                _liveStat.Invalidate();
            }
            _liveStat.Value = value;
            var message = _lab.LiveError.Length > 0 ? T.Format("pad.live.error", _lab.LiveError)
                : feel.live && _dsx && !_lab.Paused ? T.Get("pad.live.dsx")
                : "";
            if (_liveMessage.Text != message) Say(_liveMessage, message, Theme.Bad);
            var sent = feel.live ? T.Format("pad.live.sent", Describe(_lab.LiveLeft), Describe(_lab.LiveRight), _lab.LiveWrites) : "";
            if (_sent.Text != sent) Say(_sent, sent, Theme.Muted);
        }

        /// <summary>A trigger effect in words: "livre", "peso 1-1-2-3…", "vibra a 45 Hz".</summary>
        private static string Describe(TriggerEffect e)
        {
            switch (e.Kind)
            {
                case TriggerKind.Feedback:
                    return T.Format("pad.sent.weight", string.Join("-", TriggerSamples.Strengths(e).Skip(1).Select(v => v.ToString(CultureInfo.InvariantCulture))));
                case TriggerKind.Vibration:
                    return T.Format("pad.sent.shake", e[9]);
                case TriggerKind.Off:
                    return T.Get("pad.sent.free");
                default:
                    return e.Kind.ToString();
            }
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
                _strength = card.Add(new SliderRow(T.Get(strengthLabel), 0, 100, 5, Percent));
                if (slip)
                {
                    _slipStart = card.Add(new SliderRow(T.Get("pad.slip.start"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent));
                    _slipStart.ValueChanged += (s, e) => Changed(() => feel[effect].slipStart = _slipStart.Value / 100f);
                    _slipStartRear = card.Add(new SliderRow(T.Get("pad.slip.startRear"), PadFeel.SlipMin * 100f, PadFeel.SlipMax * 100f, 5, Percent));
                    _slipStartRear.ValueChanged += (s, e) => Changed(() => feel[effect].slipStartRear = _slipStartRear.Value / 100f);
                    _slipFull = card.Add(new SliderRow(T.Get("pad.slip.full"), 25, PadFeel.SlipFullMax * 100f, 5, Percent));
                    _slipFull.ValueChanged += (s, e) => Changed(() => feel[effect].slipFull = _slipFull.Value / 100f);
                }
                if (effect == FeelEffect.BrakeWeight)
                {
                    _curve = card.Add(new SliderRow(T.Get("pad.curve"), 0, 100, 5, Percent));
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
                    _hz = card.Add(new SliderRow(T.Get(slip ? "pad.frequency.start" : "pad.frequency"), range.Value.min, range.Value.max, step, Hz));
                    _hz.ValueChanged += (s, e) => Changed(() => feel[effect].hz = _hz.Value);
                    if (slip)
                    {
                        _hzTop = card.Add(new SliderRow(T.Get("pad.frequency.top"), range.Value.min, range.Value.max, step, Hz));
                        _hzTop.ValueChanged += (s, e) => Changed(() => feel[effect].hzTop = _hzTop.Value);
                    }
                }
                if (slip)
                {
                    _pedal = card.Add(new SliderRow(T.Get("pad.pedal"), 0, 50, 1, Percent));
                    _pedal.ValueChanged += (s, e) => Changed(() => feel[effect].pedal = _pedal.Value / 100f);
                }
                _check.CheckedChanged += (s, e) => Changed(() => feel[effect].on = _check.Checked);
                _strength.ValueChanged += (s, e) => Changed(() => feel[effect].strength = _strength.Value / 100f);
                Show();
            }

            private static string Hz(float v) => v.ToString("0", CultureInfo.CurrentCulture) + " Hz";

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
            }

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

        private void Apply()
        {
            if (_lab.SetTriggers(_left.Effect(), _right.Effect()))
            {
                _sinceSend.Restart();
                Say(_triggerMessage, T.Get("pad.applied"), Theme.Ok);
            }
            else Say(_triggerMessage, T.Get("pad.notSent"), Theme.Bad);
            ShowStatus();
        }

        private void Release()
        {
            if (_lab.Release()) Say(_triggerMessage, T.Get("pad.released"), Theme.Ok);
            else Say(_triggerMessage, T.Get("pad.notSent"), Theme.Bad);
            ShowStatus();
        }

        private void Play(HapticSample sample)
        {
            var played = _lab.Play(sample);
            ShowStatus();
            if (played)
            {
                Say(_hapticMessage, "", Theme.Muted);
                return;
            }
            var reason = _lab.Speaker.Disabled ? T.Format("pad.speaker.disabled", _lab.Speaker.Name)
                : !_lab.Speaker.Found ? T.Get("pad.speaker.missing")
                : !_lab.Speaker.HasActuators ? T.Format("pad.speaker.channels", _lab.Speaker.Channels)
                : T.Format("pad.speaker.error", _lab.HapticsError);
            Say(_hapticMessage, reason, Theme.Bad);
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
            if (speaker.Disabled && _hapticMessage.Text.Length == 0) Say(_hapticMessage, T.Format("pad.speaker.disabled", speaker.Name), Theme.Bad);
            _triggers.Value = _lab.TriggersHeld ? T.Get("pad.triggers.held") : T.Get("pad.triggers.free");
            _seen = _lab.Changes;
            ShowLive();
        }

        /// <summary>The rows that choose one trigger's effect.</summary>
        private sealed class TriggerRows
        {
            private readonly Card _card;
            private readonly ChoiceRow _kind;
            private readonly SliderRow _strength;
            private readonly SliderRow _frequency;
            private readonly SliderRow _wall;
            private readonly SliderRow _curve;

            public TriggerRows(Card card, string name, TriggerSample start)
            {
                _card = card;
                var options = Enum.GetValues(typeof(TriggerSample)).Cast<TriggerSample>().Select(s => (s.ToString(), T.Get("pad.effect." + s)));
                _kind = card.Add(new ChoiceRow(T.Format("pad.effect", name), options));
                _kind.SetQuietly(start.ToString());
                _strength = card.Add(new SliderRow(T.Get("pad.strength"), 0, 100, 5, v => v.ToString("0", CultureInfo.CurrentCulture) + "%"));
                _strength.SetQuietly(60);
                _frequency = card.Add(new SliderRow(T.Get("pad.frequency"), 5, 120, 1, v => v.ToString("0", CultureInfo.CurrentCulture) + " Hz"));
                _wall = card.Add(new SliderRow(T.Get("pad.wall"), 1, 9, 1, v => v.ToString("0", CultureInfo.CurrentCulture) + " / 9"));
                _wall.SetQuietly(6);
                _curve = card.Add(new SliderRow(T.Get("pad.curve"), 0, 100, 5, v => v.ToString("0", CultureInfo.CurrentCulture) + "%"));
                _curve.SetQuietly(TriggerSamples.DefaultCurve * 100f);
                _kind.ValueChanged += (s, e) => Fit(resetFrequency: true);
                Fit(resetFrequency: true);
            }

            private TriggerSample Sample => Enum.TryParse<TriggerSample>(_kind.Value, out var s) ? s : TriggerSample.Off;

            public TriggerEffect Effect() => TriggerSamples.Make(Sample, _strength.Value / 100f, (int)_frequency.Value, (int)_wall.Value, _curve.Value / 100f);

            /// <summary>Shows only the rows the chosen effect uses.</summary>
            private void Fit(bool resetFrequency)
            {
                var sample = Sample;
                var shakes = TriggerSamples.DefaultFrequency(sample) > 0;
                if (shakes && resetFrequency) _frequency.SetQuietly(TriggerSamples.DefaultFrequency(sample));
                _card.Show(_strength, sample != TriggerSample.Off);
                _card.Show(_frequency, shakes);
                _card.Show(_wall, sample == TriggerSample.BrakeWall);
                _card.Show(_curve, sample == TriggerSample.BrakeRamp);
                _card.PerformLayout();
                _card.Parent?.PerformLayout();
            }
        }
    }
}
