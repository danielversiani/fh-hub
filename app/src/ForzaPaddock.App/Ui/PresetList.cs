using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The presets on the Home, straight on the glass (2026-12-22, from the approved concept): a line each with its name, what it
    /// shows and how many overlays, the one in use on the block lit from below. A click puts one on screen.
    /// </summary>
    internal sealed class PresetList : Surface, IMeasure
    {
        private readonly MainForm _app;
        private int _hover = -1;
        private int _focus = -1;
        private string _shape = "";

        public PresetList(MainForm app)
        {
            _app = app;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = T.Get("home.presets");
        }

        private static int Line => Theme.S(58);

        private IReadOnlyList<Preset> Items => _app.Presets;

        public int HeightFor(int width) => Math.Max(1, Items.Count) * Line + Theme.S(14);

        /// <summary>The presets may have changed: the list is measured or drawn again only then.</summary>
        public void Look()
        {
            var shape = string.Join("\n", Items.Select(p => p.Name + "|" + Count(p) + "|" + (p == _app.Current) + "|" + _app.IsModified(p)));
            if (shape == _shape) return;
            _shape = shape;
            Sizing.Relayout(this);
            Invalidate();
        }

        private int Count(Preset p) => (p == _app.Current ? _app.Setup : p).Boxes.Where(b => b.KindValue.HasValue).Select(b => b.KindValue!.Value).Distinct().Count();

        /// <summary>The first overlays it has, by name.</summary>
        private string What(Preset p) =>
            string.Join(", ", (p == _app.Current ? _app.Setup : p).Boxes.Where(b => b.KindValue.HasValue).Select(b => b.KindValue!.Value).Distinct().Take(4).Select(k => T.Get("box." + k)));

        private Rectangle RowOf(int i) => new Rectangle(0, i * Line, Width, Line - Theme.S(5));

        private int At(Point p)
        {
            var i = p.Y / Math.Max(1, Line);
            return i >= 0 && i < Items.Count && RowOf(i).Contains(p) ? i : -1;
        }

        private void Use(int i)
        {
            if (i < 0 || i >= Items.Count || Items[i] == _app.Current) return;
            _app.UsePreset(Items[i]);
            Look();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (i != _hover)
            {
                _hover = i;
                Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _focus = At(e.Location);
                Use(_focus);
            }
            base.OnMouseClick(e);
        }

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var way = Keyboard.Arrow(e);
            if (way != 0) FocusOn(Math.Max(0, Math.Min(Items.Count - 1, _focus + way)));
            else if (Keyboard.Presses(e)) Use(_focus);
        }

        private void FocusOn(int i)
        {
            _focus = i;
            if (i >= 0 && i < Items.Count) AccessibleName = T.Format(Items[i] == _app.Current ? "presets.bar.inUse" : "presets.bar.use", Items[i].Name);
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            FocusOn(_focus < 0 ? Math.Max(0, Items.ToList().IndexOf(_app.Current)) : _focus);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            for (var i = 0; i < Items.Count; i++)
            {
                var p = Items[i];
                var r = RowOf(i);
                var on = p == _app.Current;
                // Room at both sides for the light.
                var box = new RectangleF(r.Left + Theme.S(2), r.Top, r.Width - Theme.S(4), r.Height);
                if (on) Glass.Lit(g, box, Theme.Sf(17));
                else if (i == _hover) Theme.Fill(g, box, Theme.Sf(17), Theme.PageSoft);
                if (Focused && ShowFocusCues && i == _focus) Theme.Line(g, RectangleF.Inflate(box, -2f, -2f), Theme.Sf(15), on ? Theme.KeyAccent : Theme.PageAccent, 2f);
                Color ink = on ? Theme.KeyText : Theme.Ink, soft = on ? Theme.KeyMuted : Theme.InkMuted;
                var count = T.Format("home.presets.count", Count(p));
                var font = Theme.BodySemibold(10.5f);
                var wide = TextRenderer.MeasureText(count, Theme.Body(9.5f), Size.Empty, TextFormatFlags.NoPadding).Width;
                var pad = Theme.S(18);
                var half = r.Height / 2;
                var words = new Rectangle((int)box.Left + pad, r.Top + Theme.S(6), Math.Max(0, (int)box.Width - pad * 2 - wide - Theme.S(14)), half - Theme.S(5));
                TextRenderer.DrawText(g, p.Name, font, words, ink, flags);
                if (_app.IsModified(p))
                {
                    var x = words.Left + Math.Min(words.Width, TextRenderer.MeasureText(p.Name, font, Size.Empty, TextFormatFlags.NoPadding).Width) + Theme.S(8);
                    var d = Theme.S(6);
                    using (var b = new SolidBrush(Theme.Warn)) g.FillEllipse(b, x, words.Top + (words.Height - d) / 2f, d, d);
                }
                words.Offset(0, half - Theme.S(5));
                TextRenderer.DrawText(g, What(p), Theme.Body(9f), words, soft, flags);
                TextRenderer.DrawText(g, count, Theme.Body(9.5f), new Rectangle((int)box.Right - pad - wide, r.Top, wide, r.Height), ink, flags);
            }
        }
    }
}
