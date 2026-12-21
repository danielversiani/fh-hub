using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The overlay presets as a row of chips under the header, one click to switch (the owner, 2026-12-19: "trazer
    /// pra cima os presets de overlay pra facilitar a troca quando for fazer pelo app e não pelos atalhos"). The lit
    /// chip is the preset on screen; a dot marks one with changes not written into it. A click goes the same way as
    /// "Usar" in Overlays › Layout and as a preset's key: <see cref="MainForm.UsePreset"/>. The control reads the
    /// window's presets live and only draws them; the window tells it when they change (PresetsChanged). The chips are the
    /// demo's pills since 2026-12-19 (the one in use solid and light), on the page: dark ink on the sand.
    /// </summary>
    internal sealed class PresetChips : Surface
    {
        private readonly MainForm _app;
        private readonly string _eyebrow;
        /// <summary>Each chip's place, worked out at layout: the preset and its rectangle, in the row's order.</summary>
        private readonly List<(Preset preset, Rectangle rect)> _chips = new List<(Preset, Rectangle)>();
        private int _hover = -1;
        /// <summary>
        /// The edit-mode button, always first on the left (the owner, 2026-12-21: "quero também que o botão "editar" fique mais
        /// disponível ali junto dos presets, quem sabe sendo o primeiro botão da esquerda sempre pq assim eu consigo editar o
        /// layout a partir de qualquer aba de overlay"): lit while the boxes are being edited. Same action as Layout's button.
        /// </summary>
        private Rectangle _edit;
        /// <summary>The <see cref="_hover"/> and <see cref="_focus"/> value of the edit button.</summary>
        private const int EditIndex = -2;
        /// <summary>The chip the keyboard is on (-1 = none yet); drawn only while the control has the focus.</summary>
        private int _focus = -1;

        public PresetChips(MainForm app)
        {
            _app = app;
            // Before the height, which lays the row out.
            _eyebrow = T.Get("presets.bar.title").ToUpper(T.Culture);
            // Selectable, so Tab reaches the row and the arrows move along it (the agent's suggestion, kept simple).
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Dock = DockStyle.Top;
            Height = Theme.S(40);
            Cursor = Cursors.Hand;
            AccessibleName = T.Get("presets.bar.title");
            AccessibleDescription = T.Get("presets.bar.help");
        }

        /// <summary>
        /// The presets changed (added, renamed, deleted, chosen, or the "alterado" mark flipped): places the chips again and
        /// draws them. Cheap on purpose: the window raises PresetsChanged from its tick too.
        /// </summary>
        public override void Refresh()
        {
            if (IsDisposed) return;
            PerformLayout();
            Invalidate();
        }

        // ---- Sizes (Theme.S live, like the header's: the control is made again on another scale anyway) ----

        /// <summary>The chip's padding on each side of its text (S(22) in all).</summary>
        private static int Pad => Theme.S(11);

        /// <summary>The extra room on the right of a chip with changes, for the dot.</summary>
        private static int DotRoom => Theme.S(10);

        private static int Gap => Theme.S(6);

        private static int ChipHeight => Theme.S(26);

        private static int MinChip => Theme.S(64);

        private static string Shown(Preset p) => p.Name.ToUpper(T.Culture);

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            Arrange();
        }

        /// <summary>
        /// Places the chips after the eyebrow: at their natural width while they fit before the right margin, else the
        /// widest ones are cut down to one cap (the shorter names keep their width) and end in "…", never under S(64).
        /// </summary>
        private void Arrange()
        {
            _chips.Clear();
            var y = (Height - 1 - ChipHeight) / 2;
            _edit = new Rectangle(Theme.S(24), y, Track.WidthOf(EditText, Theme.Mono(), Track.Normal) + 2 * Pad, ChipHeight);
            var presets = _app.Presets;
            if (presets == null || presets.Count == 0) return;
            var left = EyebrowLeft + Track.WidthOf(_eyebrow, Theme.Eyebrow, Track.Normal) + Theme.S(14);
            var room = Width - Theme.S(24) - left - Gap * (presets.Count - 1);
            var natural = presets.Select(p => Track.WidthOf(Shown(p), Theme.Mono(), Track.Normal) + 2 * Pad + (_app.IsModified(p) ? DotRoom : 0)).ToArray();
            var cap = Cap(natural, room, MinChip);
            var x = left;
            for (var i = 0; i < presets.Count; i++)
            {
                var w = Math.Min(natural[i], cap);
                _chips.Add((presets[i], new Rectangle(x, y, w, ChipHeight)));
                x += w + Gap;
            }
            if (_hover >= _chips.Count) _hover = -1;
            if (_focus >= _chips.Count) _focus = -1;
        }

        /// <summary>
        /// The widest a chip may be so that all of them fit <paramref name="room"/>: int.MaxValue when they fit as they
        /// are; else the cap that leaves the narrower chips whole and shares the rest equally among the wider ones
        /// (never under <paramref name="min"/>: past that the row is cut at the right edge).
        /// </summary>
        private static int Cap(int[] natural, int room, int min)
        {
            if (natural.Sum() <= room) return int.MaxValue;
            var remaining = room;
            var count = natural.Length;
            foreach (var w in natural.OrderBy(v => v))
            {
                // Every chip left could still take this width: this one keeps its own, the cap is above it.
                if ((long)w * count <= remaining)
                {
                    remaining -= w;
                    count--;
                    continue;
                }
                return Math.Max(min, remaining / Math.Max(1, count));
            }
            return int.MaxValue;
        }

        // ---- Mouse ----

        private int ChipAt(Point p)
        {
            if (_edit.Contains(p)) return EditIndex;
            for (var i = 0; i < _chips.Count; i++) if (_chips[i].rect.Contains(p)) return i;
            return -1;
        }

        private bool Editing => _app.Overlay.Editing;

        private string EditText => T.Get(Editing ? "button.editDone" : "button.edit").ToUpper(T.Culture);

        /// <summary>Where the "PRESETS" eyebrow starts: after the edit button.</summary>
        private int EditLeftEnd => _edit.Right;

        private int EyebrowLeft => EditLeftEnd + Theme.S(16);

        /// <summary>What a chip does, for the note on hover: "Usar o preset X" or "Preset em uso: X", and whether it has changes.</summary>
        private string TipFor(Preset p)
        {
            var tip = T.Format(p == _app.Current ? "presets.bar.inUse" : "presets.bar.use", p.Name);
            if (_app.IsModified(p)) tip += " · " + T.Get("presets.modified");
            return tip;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = ChipAt(e.Location);
            if (hover != _hover)
            {
                _hover = hover;
                if (hover == EditIndex) HelpTip.Show(this, _edit, T.Get("presets.bar.edit.help"));
                else if (hover >= 0) HelpTip.Show(this, _chips[hover].rect, TipFor(_chips[hover].preset));
                else HelpTip.Hide(this);
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hover != -1)
            {
                _hover = -1;
                Invalidate();
            }
            HelpTip.Hide(this);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            HelpTip.Hide(this);
            base.OnMouseDown(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                var i = ChipAt(e.Location);
                if (i == EditIndex)
                {
                    _focus = EditIndex;
                    ToggleEdit();
                }
                else if (i >= 0)
                {
                    _focus = i;
                    Use(i);
                }
            }
            base.OnMouseClick(e);
        }

        private void ToggleEdit()
        {
            _app.ToggleEditing();
            Refresh();
        }

        /// <summary>Puts the chip's preset on screen, unless it is the one already there (UsePreset writes files).</summary>
        private void Use(int i)
        {
            if (i < 0 || i >= _chips.Count) return;
            var p = _chips[i].preset;
            if (p == _app.Current) return;
            _app.UsePreset(p);
        }

        // ---- Keyboard ----

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Enter || key == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            // The edit button is the place left of the first chip.
            var at = _focus == EditIndex ? -1 : _focus < 0 ? CurrentIndex() : _focus;
            switch (e.KeyCode)
            {
                case Keys.Left:
                    at = Math.Max(-1, at - 1);
                    _focus = at < 0 ? EditIndex : at;
                    break;
                case Keys.Right:
                    at = Math.Min(_chips.Count - 1, at + 1);
                    _focus = at < 0 ? EditIndex : at;
                    break;
                case Keys.Enter:
                case Keys.Space:
                    if (_focus == EditIndex) ToggleEdit();
                    else if (_chips.Count > 0) Use(at);
                    break;
                default:
                    return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
            Invalidate();
        }

        private int CurrentIndex()
        {
            for (var i = 0; i < _chips.Count; i++) if (_chips[i].preset == _app.Current) return i;
            return _chips.Count > 0 ? 0 : EditIndex;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            // Tab lands on the preset in use; the arrows go from there.
            if (_focus == -1) _focus = CurrentIndex();
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        // ---- Paint ----

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            // The edit button: lit (the accent) while editing, else drawn as a chip.
            {
                var box = new RectangleF(_edit.Left + 0.5f, _edit.Top + 0.5f, _edit.Width - 1f, _edit.Height - 1f);
                var on = Editing;
                if (on) Theme.Fill(g, box, Theme.PillCorner, Theme.Accent);
                else
                {
                    if (_hover == EditIndex) Theme.Fill(g, box, Theme.PillCorner, Theme.PageSoft);
                    Theme.Line(g, box, Theme.PillCorner, Theme.PageLineStrong);
                }
                var ink = on ? Theme.OnLight : _hover == EditIndex ? Theme.Ink : Theme.InkMuted;
                Track.Fit(g, EditText, new Rectangle(_edit.Left + Pad - Theme.S(3), _edit.Top, Math.Max(0, _edit.Width - 2 * (Pad - Theme.S(3))), _edit.Height), ink, TextFormatFlags.HorizontalCenter);
                if (Focused && ShowFocusCues && _focus == EditIndex)
                    Theme.FocusRing(g, new RectangleF(_edit.Left - 2f, _edit.Top - 2f, _edit.Width + 4f, _edit.Height + 4f), Theme.PillCorner, Theme.Bg);
            }
            Track.Draw(g, _eyebrow, Theme.Eyebrow, new Rectangle(EyebrowLeft, 0, Width, Height - 1), Theme.InkMuted, Track.Normal,
                       TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            for (var i = 0; i < _chips.Count; i++)
            {
                var (p, r) = _chips[i];
                var lit = p == _app.Current;
                var modified = _app.IsModified(p);
                // Wide enough for its name, a chip is drawn as any choice; a cut one ends in "…" (Track.Fit squeezes it first).
                var ink = lit ? Theme.OnLight : i == _hover ? Theme.Ink : Theme.InkMuted;
                var box = new RectangleF(r.Left + 0.5f, r.Top + 0.5f, r.Width - 1f, r.Height - 1f);
                if (lit) Theme.Fill(g, box, Theme.PillCorner, Theme.Light);
                else
                {
                    if (i == _hover) Theme.Fill(g, box, Theme.PillCorner, Theme.PageSoft);
                    Theme.Line(g, box, Theme.PillCorner, Theme.PageLineStrong);
                }
                var text = new Rectangle(r.Left + Pad - Theme.S(3), r.Top, Math.Max(0, r.Width - 2 * (Pad - Theme.S(3)) - (modified ? DotRoom : 0)), r.Height);
                Track.Fit(g, Shown(p), text, ink, TextFormatFlags.HorizontalCenter);
                if (modified)
                {
                    // Changes not written into the preset: a small dot at the chip's right, like the "alterado" mark of the
                    // Layout page, with a ring in the text's colour so it shows on the light chip and on the sand too.
                    var d = Theme.S(6);
                    var dot = new RectangleF(r.Right - Pad - d + Theme.S(2), r.Top + (r.Height - d) / 2f, d, d);
                    using (var b = new SolidBrush(Theme.Warn)) g.FillEllipse(b, dot);
                    if (lit || Theme.LightGround)
                        using (var pen = new Pen(lit ? Theme.OnLight : Theme.Ink, Math.Max(1f, Theme.K))) g.DrawEllipse(pen, dot);
                }
                // The ring follows Windows' focus cues: after the keyboard brought the focus here, not after a click.
                if (Focused && ShowFocusCues && i == _focus)
                    Theme.FocusRing(g, new RectangleF(r.Left - 2f, r.Top - 2f, r.Width + 4f, r.Height + 4f), Theme.PillCorner, Theme.Bg);
            }
            using (var p = new Pen(Theme.PageLine)) g.DrawLine(p, Theme.S(24), Height - 1, Width - Theme.S(24), Height - 1);
        }
    }
}
