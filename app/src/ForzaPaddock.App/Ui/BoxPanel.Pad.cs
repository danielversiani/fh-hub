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
            // The photo DualSense first of the two (Auto picks it), then the black and white photo Xbox and the drawn
            // one (2026-12-15); not the enum's order (it only grows at its end). A build without a photo's pictures
            // (app/README.md) offers only that controller's drawing.
            var photo = ForzaPaddock.App.Pad.PadPhotoArt.Shipped;
            var xboxPhoto = ForzaPaddock.App.Pad.XboxPhotoArt.Shipped;
            var looks = BoxOptions.PadLookChoices.Where(l => (photo || l != PadLook.DualSensePhoto) && (xboxPhoto || !l.IsXboxPhoto()))
                                                 .Select(l => l.ToString()).ToArray();
            if (ghost) Segments(into, "boxopts.ghostPadLook", looks, "boxopts.padLook.", o => o.ghostPadLook, (o, v) => o.ghostPadLook = v);
            else
            {
                var look = Segments(into, "boxopts.padLook", looks, "boxopts.padLook.", o => o.padLook, (o, v) => o.padLook = v);
                if (!photo && !xboxPhoto) look.Help = T.Get("boxopts.padLook.helpDrawn");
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

        /// <summary>
        /// A colour from a short list of swatches, or any colour with "Personalizada..." (2026-12-15), as "#RRGGBB"; the
        /// swatches' names are the texts <paramref name="names"/> + the colour's hex digits.
        /// </summary>
        private SwatchRow Swatches(Stack into, string key, string[] colours, Func<BoxOptions, string> get, Action<BoxOptions, string> set,
                                   string names = "boxopts.padColour.")
        {
            var row = into.Add(new SwatchRow(T.Get(key), colours.Select(c => (c, T.Get(names + c.TrimStart('#')))),
                                             () => _app.Settings.CustomColours ??= new List<string>()) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, row.Value));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }
    }

    /// <summary>
    /// A label and a few options side by side, one lit (like <see cref="Segmented"/>); when they do not fit
    /// beside the label they go under it, on as many lines as they need (the controller boxes' looks: five since
    /// 2026-12-12, seven since 2026-12-15), so no option's name is cut.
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

        /// <summary>How many options a line under the label takes (all of them when they fit).</summary>
        private int PerLine(int width) => Math.Max(1, Math.Min(_options.Count, width / Math.Max(1, CellWidth)));

        /// <summary>The lines of options under the label.</summary>
        private int Lines(int width) => Below(width) ? (_options.Count + PerLine(width) - 1) / PerLine(width) : 1;

        /// <summary>From one line of options under the label to the next.</summary>
        private static int Pitch => LineHeight - Theme.S(4);

        public override int HeightFor(int width) => Below(width) ? Pitch + (Lines(width) - 1) * Pitch + LineHeight : LineHeight;

        /// <summary>Where each option sits, and the strips (one per line) they are drawn on.</summary>
        private (Rectangle[] cells, Rectangle[] strips) Cells(int width)
        {
            var count = _options.Count;
            var cells = new Rectangle[count];
            if (!Below(width))
            {
                var cell = CellWidth;
                for (var i = 0; i < count; i++) cells[i] = new Rectangle(EditorLeft + i * cell, Theme.S(3), cell, LineHeight - Theme.S(6));
                return (cells, new[] { new Rectangle(EditorLeft, Theme.S(3), cell * count, LineHeight - Theme.S(6)) });
            }
            var perLine = PerLine(width);
            var lines = Lines(width);
            // One line: as wide as they need; more: the lines share the whole width evenly.
            var wide = lines == 1 ? Math.Min(CellWidth, width / Math.Max(1, count)) : width / perLine;
            var strips = new Rectangle[lines];
            for (var line = 0; line < lines; line++)
            {
                var first = line * perLine;
                var n = Math.Min(perLine, count - first);
                var top = Pitch + Theme.S(3) + line * Pitch;
                strips[line] = new Rectangle(0, top, wide * n, LineHeight - Theme.S(6));
                for (var j = 0; j < n; j++) cells[first + j] = new Rectangle(j * wide, top, wide, LineHeight - Theme.S(6));
            }
            return (cells, strips);
        }

        private int IndexAt(Point p)
        {
            var cells = Cells(Width).cells;
            for (var i = 0; i < cells.Length; i++)
                if (cells[i].Contains(p)) return i;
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
            if (i >= 0) Value = _options[i].value;
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            var below = Below(Width);
            // The label: on its line, over the options when they go under it (the "i" on that line too).
            var labelRoom = (below ? Width : EditorLeft) - Theme.S(6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, LabelRoom(labelRoom), LineHeight), Enabled ? Theme.Text : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, 0, labelRoom, 0, LineHeight);
            if (_options.Count == 0) return;
            var (cells, strips) = Cells(Width);
            foreach (var strip in strips)
                Theme.Fill(g, new RectangleF(strip.Left + 0.5f, strip.Top + 0.5f, strip.Width - 1f, strip.Height - 1f), Theme.Corner, Theme.Surface2, Theme.BorderStrong);
            for (var i = 0; i < _options.Count; i++)
            {
                var r = cells[i];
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

    /// <summary>
    /// A label and a few colours as swatches, the chosen one ringed, with its name after them; the last swatch,
    /// "Personalizada..." (the owner, 2026-12-15: "Opções de cores RGB"), opens Windows' colour picker for any colour. It
    /// shows the colour chosen there, ringed, when that is not one of the others, else a band of hues. The picker starts on
    /// that colour (or the last one picked) and its own row of custom colours holds the ones picked before, kept in the
    /// app's settings. When the swatches do not fit beside the label they go under it, on as many lines as they need.
    /// </summary>
    internal sealed class SwatchRow : EditorRow
    {
        private readonly List<(string hex, string name)> _colours = new List<(string, string)>();
        private readonly Func<List<string>>? _recent;
        private string _value = "";
        private int _hover = -1;

        /// <param name="recent">The colours picked before, newest first (the app's settings), or null for no custom swatch.</param>
        public SwatchRow(string label, IEnumerable<(string hex, string name)> colours, Func<List<string>>? recent = null) : base(label)
        {
            _colours.AddRange(colours);
            _recent = recent;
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

        /// <summary>The most colours kept for the picker's custom row (it has 16 places).</summary>
        public const int RecentKept = 16;

        private bool HasCustom => _recent != null;

        /// <summary>The swatches, the custom one included.</summary>
        private int Count => _colours.Count + (HasCustom ? 1 : 0);

        private static int LineHeight => Theme.S(34);

        private static int SwatchSize => Theme.S(22);

        /// <summary>From one swatch to the next.</summary>
        private static int Pitch => SwatchSize + Theme.S(8);

        private int LeftAt(int width) => (int)(width * LabelShare);

        /// <summary>The swatches do not fit beside the label: they go under it.</summary>
        private bool Below(int width) => LeftAt(width) + Count * Pitch + Theme.S(3) > width;

        /// <summary>How many swatches a line under the label takes.</summary>
        private int PerLine(int width) => Math.Max(1, (width - Theme.S(3)) / Pitch);

        public override int HeightFor(int width) =>
            Below(width) ? LineHeight + (Count + PerLine(width) - 1) / PerLine(width) * LineHeight : LineHeight;

        private Rectangle Swatch(int i)
        {
            var size = SwatchSize;
            if (!Below(Width)) return new Rectangle(EditorLeft + i * Pitch + Theme.S(3), (LineHeight - size) / 2, size, size);
            var perLine = PerLine(Width);
            return new Rectangle(i % perLine * Pitch + Theme.S(3), LineHeight + i / perLine * LineHeight + (LineHeight - size) / 2, size, size);
        }

        private int IndexAt(Point p)
        {
            for (var i = 0; i < Count; i++)
                if (Rectangle.Inflate(Swatch(i), Theme.S(3), Theme.S(3)).Contains(p)) return i;
            return -1;
        }

        /// <summary>The value is none of the listed colours: the custom swatch holds it.</summary>
        private bool CustomChosen =>
            HasCustom && _value.Length > 0 && !_colours.Any(c => string.Equals(c.hex, _value, StringComparison.OrdinalIgnoreCase));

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
            if (i >= 0 && i < _colours.Count) Value = _colours[i].hex;
            else if (i == _colours.Count && HasCustom) PickCustom();
            base.OnMouseClick(e);
        }

        /// <summary>Windows' colour picker, fully open, on the custom colour (or the last one picked); OK takes its colour.</summary>
        private void PickCustom()
        {
            var recent = _recent!();
            var start = CustomChosen ? _value : recent.Count > 0 ? recent[0] : _value;
            using (var dialog = new ColorDialog { Color = Theme.FromHex(start, Color.White), FullOpen = true, AnyColor = true })
            {
                // The picker's custom row: the colours picked before (Windows wants them as 0x00BBGGRR).
                dialog.CustomColors = recent.Take(RecentKept).Select(h => Theme.FromHex(h, Color.White)).Select(c => c.R | c.G << 8 | c.B << 16).ToArray();
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                var c = dialog.Color;
                var hex = "#" + c.R.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + c.G.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)
                          + c.B.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);
                Remember(recent, hex);
                Value = hex;
            }
        }

        /// <summary>Puts a colour first in the list of colours picked, once, keeping at most <see cref="RecentKept"/>.</summary>
        internal static void Remember(List<string> recent, string hex)
        {
            recent.RemoveAll(h => string.Equals(h, hex, StringComparison.OrdinalIgnoreCase));
            recent.Insert(0, hex);
            if (recent.Count > RecentKept) recent.RemoveRange(RecentKept, recent.Count - RecentKept);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            var below = Below(Width);
            // The label: on its line, over the swatches when they go under it (the "i" on that line too).
            var labelRoom = (below ? Width : EditorLeft) - Theme.S(6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, LabelRoom(labelRoom), LineHeight), Enabled ? Theme.Text : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, 0, labelRoom, 0, LineHeight);
            var chosen = "";
            var custom = CustomChosen;
            for (var i = 0; i < Count; i++)
            {
                var r = Swatch(i);
                var isCustom = i == _colours.Count;
                var on = isCustom ? custom : string.Equals(_colours[i].hex, _value, StringComparison.OrdinalIgnoreCase);
                if (on) chosen = isCustom ? T.Format("rgb.custom.chosen", _value.ToUpperInvariant()) : _colours[i].name;
                if (isCustom && !custom) Hues(g, r, Enabled);
                else
                {
                    var colour = Theme.FromHex(isCustom ? _value : _colours[i].hex, Color.White);
                    if (!Enabled) colour = Color.FromArgb(70, colour);
                    using (var b = new SolidBrush(colour)) g.FillEllipse(b, r);
                }
                using (var p = new Pen(Theme.BorderStrong)) g.DrawEllipse(p, r.Left, r.Top, r.Width - 1, r.Height - 1);
                var ring = Rectangle.Inflate(r, Theme.S(3), Theme.S(3));
                if (on)
                    using (var p = new Pen(Enabled ? Theme.Accent : Theme.Faint, Theme.Sf(2)))
                        g.DrawEllipse(p, ring.Left, ring.Top, ring.Width - 1, ring.Height - 1);
                else if (i == _hover)
                    using (var p = new Pen(Theme.Muted, Theme.Sf(1)))
                        g.DrawEllipse(p, ring.Left, ring.Top, ring.Width - 1, ring.Height - 1);
            }
            if (Count == 0) return;
            // The custom swatch under the mouse says what it does.
            if (HasCustom && _hover == _colours.Count && !custom) chosen = T.Get("rgb.custom");
            var last = Swatch(Count - 1);
            var after = last.Right + Theme.S(12);
            var band = new Rectangle(after, last.Top - (LineHeight - SwatchSize) / 2, Math.Max(0, Width - after), LineHeight);
            TextRenderer.DrawText(g, chosen, Theme.Body(8.5f), band, Enabled ? Theme.Muted : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        /// <summary>The custom swatch before a colour of its own: a band of hues, so it reads as "any colour".</summary>
        private static void Hues(Graphics g, Rectangle r, bool enabled)
        {
            var alpha = enabled ? 255 : 70;
            using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(r, Color.Red, Color.Blue, 0f))
            {
                brush.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                {
                    Colors = new[]
                    {
                        Color.FromArgb(alpha, 255, 59, 59), Color.FromArgb(alpha, 255, 214, 0), Color.FromArgb(alpha, 70, 220, 90),
                        Color.FromArgb(alpha, 0, 200, 255), Color.FromArgb(alpha, 90, 90, 255), Color.FromArgb(alpha, 230, 70, 230),
                    },
                    Positions = new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f },
                };
                g.FillEllipse(brush, r);
            }
        }
    }
}
