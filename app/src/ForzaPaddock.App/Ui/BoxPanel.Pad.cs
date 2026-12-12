using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>The controller boxes' options (the owner, 2026-12-12), in the Inputs tab.</summary>
    internal sealed partial class BoxPanel
    {
        /// <summary>
        /// The look, and for the player's box where its inputs come from; then what only the controller
        /// drawings use (greyed out in the minimal look): the two colours and the glow, shared by both boxes, and
        /// the background behind the drawing. Under the ghost's, what a ghost can show.
        /// </summary>
        private void PadOptions(Stack into, bool ghost)
        {
            var looks = Enum.GetNames(typeof(PadLook));
            if (ghost) Segments(into, "boxopts.ghostPadLook", looks, "boxopts.padLook.", o => o.ghostPadLook, (o, v) => o.ghostPadLook = v);
            else
            {
                Segments(into, "boxopts.padLook", looks, "boxopts.padLook.", o => o.padLook, (o, v) => o.padLook = v);
                Segments(into, "boxopts.padSource", Enum.GetNames(typeof(PadSourceChoice)), "boxopts.padSource.", o => o.padSource, (o, v) => o.padSource = v);
            }
            // The look this box draws when it is not the minimal one (Auto never is, without a controller).
            bool Drawn(BoxOptions o) => (ghost ? o.ResolveGhostPadLook(PadFamily.Unknown) : o.ResolvePadLook(PadFamily.Unknown)) != PadLook.Minimal;
            var highlight = Swatches(into, "boxopts.padHighlight", BoxOptions.PadHighlightChoices, o => o.padHighlight, (o, v) => o.padHighlight = v);
            _conditional.Add((highlight, Drawn));
            var face = Swatches(into, "boxopts.padFace", BoxOptions.PadFaceChoices, o => o.padFace, (o, v) => o.padFace = v);
            _conditional.Add((face, Drawn));
            var glow = Segments(into, "boxopts.padGlow", Enum.GetNames(typeof(PadGlow)), "boxopts.padGlow.", o => o.padGlow, (o, v) => o.padGlow = v);
            _conditional.Add((glow, Drawn));
            var plate = ghost
                ? Check(into, "boxopts.ghostPadBackground", o => o.ghostPadBackground, (o, v) => o.ghostPadBackground = v)
                : Check(into, "boxopts.padBackground", o => o.padBackground, (o, v) => o.padBackground = v);
            _conditional.Add((plate, Drawn));
            if (ghost) into.Add(new TextBlock(T.Get("boxopts.ghostPad.limits"), Theme.Body(9f), Theme.Muted));
        }

        /// <summary>A few choices side by side (the controller boxes' look, source and glow).</summary>
        private SegmentRow Segments(Stack into, string key, string[] names, string prefix, Func<BoxOptions, string> get, Action<BoxOptions, string> set)
        {
            var row = into.Add(new SegmentRow(T.Get(key), names.Select(n => (n, T.Get(prefix + n)))) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, row.Value));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }

        /// <summary>A colour from a short list of swatches ("#RRGGBB").</summary>
        private SwatchRow Swatches(Stack into, string key, string[] colours, Func<BoxOptions, string> get, Action<BoxOptions, string> set)
        {
            var row = into.Add(new SwatchRow(T.Get(key), colours.Select(c => (c, T.Get("boxopts.padColour." + c.TrimStart('#'))))) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, row.Value));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }
    }

    /// <summary>
    /// A label and a few options side by side, one lit (like <see cref="Segmented"/>); when they do not fit
    /// beside the label they take a line of their own under it.
    /// </summary>
    internal sealed class SegmentRow : EditorRow
    {
        private readonly List<(string value, string label)> _options = new List<(string, string)>();
        private string _value = "";
        private int _hover = -1;

        public SegmentRow(string label, IEnumerable<(string value, string label)> options) : base(label)
        {
            _options.AddRange(options);
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            Invalidate();
        }

        private static int LineHeight => Theme.S(34);

        private Font CellFont => Theme.BodySemibold(8.5f);

        /// <summary>Each option as wide as the widest label plus room on both sides.</summary>
        private int CellWidth
        {
            get
            {
                var widest = 0;
                foreach (var option in _options)
                    widest = Math.Max(widest, TextRenderer.MeasureText(option.label, CellFont, Size.Empty, TextFormatFlags.NoPadding).Width);
                return Math.Max(Theme.S(44), widest + Theme.S(18));
            }
        }

        /// <summary>The options do not fit beside the label: they go under it.</summary>
        private bool Below(int width) => CellWidth * _options.Count > width - (int)(width * LabelShare);

        public override int HeightFor(int width) => Below(width) ? LineHeight * 2 - Theme.S(4) : LineHeight;

        /// <summary>Where the options sit.</summary>
        private Rectangle Strip
        {
            get
            {
                if (Below(Width))
                {
                    var cell = Math.Min(CellWidth, Width / Math.Max(1, _options.Count));
                    return new Rectangle(0, LineHeight - Theme.S(4) + Theme.S(3), cell * _options.Count, LineHeight - Theme.S(6));
                }
                return new Rectangle(EditorLeft, Theme.S(3), CellWidth * _options.Count, LineHeight - Theme.S(6));
            }
        }

        private int IndexAt(Point p)
        {
            var strip = Strip;
            if (!strip.Contains(p) || _options.Count == 0) return -1;
            return Math.Min(_options.Count - 1, (p.X - strip.Left) / Math.Max(1, strip.Width / _options.Count));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = Enabled ? IndexAt(e.Location) : -1;
            if (i != _hover)
            {
                _hover = i;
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
            var i = Enabled && !OverHelp(e.Location) ? IndexAt(e.Location) : -1;
            if (i >= 0) Value = _options[i].value;
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var below = Below(Width);
            // The label: on its line, over the options when they go under it.
            var labelRoom = (below ? Width : EditorLeft) - Theme.S(6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, LabelRoom(labelRoom), LineHeight), Enabled ? Theme.Text : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, 0, labelRoom);
            var strip = Strip;
            if (_options.Count == 0) return;
            var cell = strip.Width / _options.Count;
            Theme.Fill(g, new RectangleF(strip.Left + 0.5f, strip.Top + 0.5f, cell * _options.Count - 1f, strip.Height - 1f), Theme.Corner, Theme.Surface2, Theme.BorderStrong);
            for (var i = 0; i < _options.Count; i++)
            {
                var r = new Rectangle(strip.Left + i * cell, strip.Top, cell, strip.Height);
                var on = _options[i].value == _value;
                var inner = new RectangleF(r.Left + 2.5f, r.Top + 2.5f, r.Width - 5f, r.Height - 5f);
                if (on && Enabled) Theme.FillAccent(g, inner, Theme.Corner);
                else if (on) Theme.Fill(g, inner, Theme.Corner, Theme.Raised);
                else if (i == _hover) Theme.Fill(g, inner, Theme.Corner, Theme.Raised);
                var colour = !Enabled ? Theme.Faint : on ? Theme.OnAccent : Theme.Text;
                TextRenderer.DrawText(g, _options[i].label, CellFont, r, colour,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>A label and a few colours as swatches, the chosen one ringed, with its name after them.</summary>
    internal sealed class SwatchRow : EditorRow
    {
        private readonly List<(string hex, string name)> _colours = new List<(string, string)>();
        private string _value = "";
        private int _hover = -1;

        public SwatchRow(string label, IEnumerable<(string hex, string name)> colours) : base(label)
        {
            _colours.AddRange(colours);
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        public string Value
        {
            get => _value;
            set
            {
                if (string.Equals(_value, value, StringComparison.OrdinalIgnoreCase)) return;
                _value = value;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            Invalidate();
        }

        public override int HeightFor(int width) => Theme.S(34);

        private Rectangle Swatch(int i)
        {
            var size = Theme.S(22);
            return new Rectangle(EditorLeft + i * (size + Theme.S(8)) + Theme.S(3), (Height - size) / 2, size, size);
        }

        private int IndexAt(Point p)
        {
            for (var i = 0; i < _colours.Count; i++)
                if (Rectangle.Inflate(Swatch(i), Theme.S(3), Theme.S(3)).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = Enabled ? IndexAt(e.Location) : -1;
            if (i != _hover)
            {
                _hover = i;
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
            var i = Enabled && !OverHelp(e.Location) ? IndexAt(e.Location) : -1;
            if (i >= 0) Value = _colours[i].hex;
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var chosen = "";
            for (var i = 0; i < _colours.Count; i++)
            {
                var r = Swatch(i);
                var on = string.Equals(_colours[i].hex, _value, StringComparison.OrdinalIgnoreCase);
                if (on) chosen = _colours[i].name;
                var colour = Theme.FromHex(_colours[i].hex, Color.White);
                if (!Enabled) colour = Color.FromArgb(70, colour);
                using (var b = new SolidBrush(colour)) g.FillRectangle(b, r);
                using (var p = new Pen(Theme.BorderStrong)) g.DrawRectangle(p, r.Left, r.Top, r.Width - 1, r.Height - 1);
                var ring = Rectangle.Inflate(r, Theme.S(3), Theme.S(3));
                if (on)
                    using (var p = new Pen(Enabled ? Theme.Accent : Theme.Faint, Theme.Sf(2)))
                        g.DrawRectangle(p, ring.Left, ring.Top, ring.Width - 1, ring.Height - 1);
                else if (i == _hover)
                    using (var p = new Pen(Theme.Muted, Theme.Sf(1)))
                        g.DrawRectangle(p, ring.Left, ring.Top, ring.Width - 1, ring.Height - 1);
            }
            if (_colours.Count == 0) return;
            var after = Swatch(_colours.Count - 1).Right + Theme.S(12);
            TextRenderer.DrawText(g, chosen, Theme.Body(8.5f), new Rectangle(after, 0, Math.Max(0, Width - after), Height), Enabled ? Theme.Muted : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
