using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The feel presets' card (2026-12-15), which the preset's button on the vibration page opens: the list (use, rename, delete, the keyboard shortcut and the controller button of
    /// each), "Novo preset de vibração", the next-preset shortcuts and the automatic switch by race. Made again after a
    /// change only once its page shows with the game behind, never on a shortcut's path.
    /// </summary>
    internal sealed class FeelPresetsPanel
    {
        private readonly MainForm _app;
        private readonly Page _page;
        private bool _stale = true;
        private readonly List<(FeelPreset preset, TextBlock status)> _keys = new List<(FeelPreset, TextBlock)>();
        private readonly List<(FeelPreset? preset, PadShortcutField field, TextBlock status)> _pads = new List<(FeelPreset?, PadShortcutField, TextBlock)>();
        /// <summary>A shortcut just refused, and why: shown until it changes or the page is left.</summary>
        private readonly Dictionary<FeelPreset, string> _refused = new Dictionary<FeelPreset, string>();
        private readonly Dictionary<FeelPreset, string> _padRefused = new Dictionary<FeelPreset, string>();
        private string _nextRefused = "";
        private string _nextPadRefused = "";
        private TextBlock? _nextKeyStatus;
        /// <summary>The automatic switch's category rows, shown only with "one preset per category".</summary>
        private readonly List<ChoiceRow> _categoryRows = new List<ChoiceRow>();

        public FeelPresetsPanel(MainForm app, Page page)
        {
            _app = app;
            _page = page;
            app.FeelPresetsChanged += () => _stale = true;
            Rebuild();
        }

        public Card Card { get; } = new Card(T.Get("feelpreset.eyebrow"), "", T.Get("feelpreset.description"));

        /// <summary>The page came to the front: the refusals said before are dropped and the list is made again.</summary>
        public void Entered()
        {
            // Made again only when it would show something else: it is a hundred controls, and took a third of a second at
            // every visit (measured 2026-12-22).
            if (_refused.Count + _padRefused.Count + _nextRefused.Length + _nextPadRefused.Length == 0 && !_stale && _shape == Shape())
            {
                RefreshKeys();
                return;
            }
            _refused.Clear();
            _padRefused.Clear();
            _nextRefused = "";
            _nextPadRefused = "";
            Rebuild();
        }

        /// <summary>The page's tick (only while it shows): the list after a change, with the game behind; the lines beside the shortcuts.</summary>
        public void Tick()
        {
            if (_stale && !_app.Game.InFront) Rebuild();
            RefreshKeys();
        }

        /// <summary>What the list was made from.</summary>
        private string _shape = "";

        private string Shape()
        {
            var s = _app.Settings;
            return string.Join("\n", _app.FeelPresets.Select(p => p.Name + "|" + p.Hotkey + "|" + p.PadShortcut + "|" + _app.IsFeelModified(p)))
                   + "\n" + _app.CurrentFeel.Name + "|" + _app.FeelModified + "|" + s.NextFeelHotkey + "|" + s.NextFeelPadShortcut
                   + "|" + s.FeelAuto + "|" + s.FeelAutoGlobal + "|" + s.FeelAutoAsphalt + "|" + s.FeelAutoDirt + "|" + s.FeelAutoCrossCountry;
        }

        private void Rebuild()
        {
            _stale = false;
            _shape = Shape();
            // Laid out once, at the end, and not after every row.
            Card.SuspendLayout();
            try
            {
                Fill();
            }
            finally
            {
                Card.ResumeLayout(true);
            }
            Card.Refresh();
            RefreshKeys();
            _page.PerformLayout();
        }

        private void Fill()
        {
            var card = Card;
            card.Clear();
            _keys.Clear();
            _pads.Clear();
            _categoryRows.Clear();
            _nextKeyStatus = null;
            foreach (var gone in _refused.Keys.Where(k => !_app.FeelPresets.Contains(k)).ToList()) _refused.Remove(gone);
            foreach (var gone in _padRefused.Keys.Where(k => !_app.FeelPresets.Contains(k)).ToList()) _padRefused.Remove(gone);
            var current = _app.CurrentFeel;
            var modified = _app.FeelModified;
            card.Title = current.Name + (modified ? " · " + T.Get("presets.modified") : "");

            // Updating the preset in use, or dropping the changes, is on the page itself, over this card.
            card.Add(new TextBlock(T.Format(modified ? "feelpreset.state.modified" : "feelpreset.state.saved", current.Name), Theme.Body(9f), modified ? Theme.Warn : Theme.Muted));
            card.Add(new Divider());

            foreach (var preset in _app.FeelPresets)
            {
                var p = preset;
                var inUse = p == current;
                var row = card.Add(new Row());
                row.Add(new TextBlock(p.Name, Theme.BodySemibold(10.5f)) { SingleLine = true }, fill: true);
                if (_app.IsFeelModified(p)) row.Add(new TextBlock(T.Get("presets.modified"), Theme.BodySemibold(9f), Theme.Warn) { SingleLine = true });
                var use = row.Add(new PillButton(inUse ? T.Get("overlays.presets.inUse") : T.Get("overlays.presets.use"), inUse ? PillKind.Ghost : PillKind.Primary, inUse ? Theme.Glyph.Check : null, (s, e) => _app.UseFeelPreset(p)));
                use.Enabled = !inUse;
                row.Add(new PillButton(T.Get("button.rename"), PillKind.Secondary, Theme.Glyph.Rename, (s, e) => _app.RenameFeelPreset(p)));
                var delete = row.Add(new PillButton(T.Get("button.delete"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => _app.DeleteFeelPreset(p)));
                delete.Enabled = _app.FeelPresets.Count > 1;
                var (keyField, keyStatus) = KeyRow(T.Get("presets.hotkey"), p.Hotkey);
                keyField.ValueChanged += (s, e) =>
                {
                    var why = _app.SetFeelHotkey(p, keyField.Value);
                    if (why.Length > 0)
                    {
                        _refused[p] = why;
                        keyField.Value = p.Hotkey;
                    }
                    else _refused.Remove(p);
                    RefreshKeys();
                };
                _keys.Add((p, keyStatus));
                var (padField, padStatus) = PadRow(T.Get("presets.pad"), p.PadShortcut);
                padField.ValueChanged += (s, e) =>
                {
                    var why = _app.SetFeelPadShortcut(p, padField.Value);
                    if (why.Length > 0)
                    {
                        _padRefused[p] = why;
                        padField.Value = p.PadShortcut;
                    }
                    else _padRefused.Remove(p);
                    RefreshKeys();
                };
                _pads.Add((p, padField, padStatus));
                card.Add(new Divider());
            }
            var add = card.Add(new Row());
            add.Add(new PillButton(T.Get("feelpreset.new"), PillKind.Secondary, Theme.Glyph.Add, (s, e) => _app.NewFeelPreset()));
            var (nextField, nextStatus) = KeyRow(T.Get("feelpreset.hotkey.next"), _app.Settings.NextFeelHotkey, T.Get("feelpreset.hotkey.next.help"));
            nextField.ValueChanged += (s, e) =>
            {
                _nextRefused = _app.SetNextFeelHotkey(nextField.Value);
                if (_nextRefused.Length > 0) nextField.Value = _app.Settings.NextFeelHotkey;
                RefreshKeys();
            };
            _nextKeyStatus = nextStatus;
            var (nextPad, nextPadStatus) = PadRow(T.Get("feelpreset.pad.next"), _app.Settings.NextFeelPadShortcut, T.Get("feelpreset.pad.next.help"));
            nextPad.ValueChanged += (s, e) =>
            {
                _nextPadRefused = _app.SetNextFeelPadShortcut(nextPad.Value);
                if (_nextPadRefused.Length > 0) nextPad.Value = _app.Settings.NextFeelPadShortcut;
                RefreshKeys();
            };
            _pads.Add((null, nextPad, nextPadStatus));
            card.Add(new TextBlock(T.Get("feelpreset.shortcuts.help"), Theme.Body(9f), Theme.Muted));

            AddAuto(card);
        }

        /// <summary>The automatic switch by race: its mode, the global preset and, for "one per category", each category's.</summary>
        private void AddAuto(Card card)
        {
            card.Add(new Divider());
            card.Add(Parts.Heading(T.Get("feelpreset.auto.title")));
            var settings = _app.Settings;
            var names = _app.FeelPresets.Select(p => (p.Name, p.Name)).ToList();
            var modes = Enum.GetValues(typeof(FeelAutoMode)).Cast<FeelAutoMode>().Select(m => (m.ToString(), T.Get("feelpreset.auto." + m)));
            var mode = card.Add(new ChoiceRow(T.Get("feelpreset.auto.mode"), modes) { Help = T.Get("feelpreset.auto.help") });
            mode.SetQuietly(FeelAutoChoices.ModeOf(settings.FeelAuto).ToString());
            var global = card.Add(new ChoiceRow(T.Get("feelpreset.auto.global"), new[] { ("", T.Get("feelpreset.none")) }.Concat(names)) { Help = T.Get("feelpreset.auto.global.help") });
            global.SetQuietly(Shown(settings.FeelAutoGlobal));
            global.ValueChanged += (s, e) => Keep(() => settings.FeelAutoGlobal = global.Value);
            var categories = new (string key, Func<string> get, Action<string> set)[]
            {
                ("Asphalt", () => settings.FeelAutoAsphalt, v => settings.FeelAutoAsphalt = v),
                ("Dirt", () => settings.FeelAutoDirt, v => settings.FeelAutoDirt = v),
                ("CrossCountry", () => settings.FeelAutoCrossCountry, v => settings.FeelAutoCrossCountry = v),
            };
            foreach (var (key, get, set) in categories)
            {
                var row = card.Add(new ChoiceRow(T.Get("feelpreset.auto." + key), new[] { ("", T.Get("feelpreset.useGlobal")) }.Concat(names)));
                row.SetQuietly(Shown(get()));
                row.ValueChanged += (s, e) => Keep(() => set(row.Value));
                _categoryRows.Add(row);
            }
            card.Add(new TextBlock(T.Get("feelpreset.auto.races"), Theme.Body(9f), Theme.Muted));
            // Shown or hidden in place: the list is never made again inside its own row's choice.
            mode.ValueChanged += (s, e) =>
            {
                Keep(() => settings.FeelAuto = mode.Value);
                ShowAuto(card, FeelAutoChoices.ModeOf(mode.Value));
            };
            ShowAuto(card, FeelAutoChoices.ModeOf(settings.FeelAuto));
        }

        /// <summary>A preset's name as the choice lists it: one no longer there shows as none.</summary>
        private string Shown(string name) => _app.FindFeel(name)?.Name ?? "";

        private void Keep(Action change)
        {
            change();
            _app.SaveSettings();
        }

        private void ShowAuto(Card card, FeelAutoMode mode)
        {
            foreach (var row in _categoryRows) card.Show(row, mode == FeelAutoMode.ByCategory);
            card.Refresh();
            _page.PerformLayout();
        }

        /// <summary>
        /// The line beside each shortcut: while a controller field waits, what the app reads on the controller; else why it
        /// was refused, or why it cannot work (another of the same kind has it, or another program).
        /// </summary>
        private void RefreshKeys()
        {
            foreach (var (preset, status) in _keys)
            {
                var text = _refused.TryGetValue(preset, out var why) ? why : _app.FeelHotkeyError(preset);
                if (status.Text != text) status.Text = text;
            }
            if (_nextKeyStatus != null)
            {
                var next = _nextRefused.Length > 0 ? _nextRefused : _app.NextFeelHotkeyError;
                if (_nextKeyStatus.Text != next) _nextKeyStatus.Text = next;
            }
            foreach (var (preset, field, status) in _pads)
            {
                string text;
                var colour = Theme.Bad;
                if (PadShortcutField.Capturing == field)
                {
                    var (hint, warn) = _app.PadCaptureHint();
                    text = hint;
                    colour = warn ? Theme.Warn : Theme.Muted;
                }
                else if (preset == null) text = _nextPadRefused.Length > 0 ? _nextPadRefused : _app.NextFeelPadError;
                else text = _padRefused.TryGetValue(preset, out var why) ? why : _app.FeelPadError(preset);
                if (status.ForeColor != colour) status.ForeColor = colour;
                if (status.Text != text) status.Text = text;
            }
        }

        private (HotkeyField field, TextBlock status) KeyRow(string label, string keys, string help = "")
        {
            var row = Card.Add(new Row { Gap = Theme.S(10) });
            row.Add(new TextBlock(label, Theme.Body(9f), Theme.Muted) { SingleLine = true });
            var field = row.Add(new HotkeyField { AllowBare = true, Value = keys });
            if (help.Length > 0) row.Add(new HelpIcon(help));
            var status = row.Add(new TextBlock("", Theme.Body(9f), Theme.Bad), fill: true);
            return (field, status);
        }

        private (PadShortcutField field, TextBlock status) PadRow(string label, string shortcut, string help = "")
        {
            var row = Card.Add(new Row { Gap = Theme.S(10) });
            row.Add(new TextBlock(label, Theme.Body(9f), Theme.Muted) { SingleLine = true });
            var field = row.Add(new PadShortcutField { Value = shortcut });
            if (help.Length > 0) row.Add(new HelpIcon(help));
            var status = row.Add(new TextBlock("", Theme.Body(9f), Theme.Bad), fill: true);
            return (field, status);
        }
    }
}
