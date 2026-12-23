using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    // The pieces of the demo's cards (2026-12-19) the pages build with, beside the widgets of before:
    //   Parts.Label / Parts.Number   a small label in capitals; a middle number ("1:42.318")
    //   BigNumber                    a big number in dots, with its label under it
    //   DotProgress                  a progress in dots
    //   DotCount                     one dot for each of a few things, lit or not ("13 caixas")
    //   StepTrack                    steps on a line, each ticked when done
    //   DotPulse                     the dotted line of what is arriving
    //   Swatches                     round colours to pick one from
    //   CodeBox                      an address or a code in a black box
    //   ClassBadge                   a car's class and PI
    //   ValueLine                    a value and what it is of on one line ("1:29.613 Highway Circuit")
    //   Parts.Heading / Parts.Lines  the name of a part inside a card; a label with its lines under it
    //   CardGrid                     cards side by side, as many as fit, some wider
    //   Flow                         things side by side inside a card, to the next line when they do not fit
    // and, from before: StatusPill (a pill with a dot), PillButton, Toggle, Segmented (a choice of pills), Field.
    // Each one is its own height (IMeasure), draws on the card's gradient or on the page, and follows the accent, the dots,
    // the corners and the text size of Settings › Appearance.

    /// <summary>Texts of the cards ready to add to a page.</summary>
    internal static class Parts
    {
        /// <summary>A small label in capitals ("ÚLTIMA VOLTA"), muted unless a colour is given.</summary>
        public static TextBlock Label(string text, Color? colour = null) =>
            new TextBlock(text.ToUpper(T.Culture), Theme.Eyebrow, colour ?? Theme.Muted) { AccessibleName = text };

        /// <summary>A middle number (the demo's 28 px; 30 pt for its 40 px lap time).</summary>
        public static TextBlock Number(string text, Color? colour = null, float points = 21f) =>
            new TextBlock(text, Theme.Display(points), colour ?? Theme.Text) { SingleLine = true };

        /// <summary>The name of a part inside a card, over its options ("GATILHOS"): the label's letters, in the text's colour.</summary>
        public static TextBlock Heading(string text) => Label(text, Theme.Text);

        /// <summary>One step of a list of instructions: "01" in the accent and the text beside it, its lines kept off the number.</summary>
        public static Row Step(int number, string text)
        {
            var row = new Row { Gap = Theme.S(12), FromTop = true };
            row.Add(new TextBlock(number.ToString("00", CultureInfo.InvariantCulture), Theme.Mono(9f), Theme.AccentText) { SingleLine = true });
            row.Add(new TextBlock(text, Theme.Body(9.5f)), fill: true);
            return row;
        }

        /// <summary>A few lines kept close together, under one label (the demo's "S1 / 32.104").</summary>
        public static Stack Lines(string label)
        {
            var lines = new Stack { Gap = Theme.S(3) };
            if (label.Length > 0) lines.Add(Label(label));
            return lines;
        }
    }

    /// <summary>
    /// The things side by side inside a card, each with its least width and its share of the room (2026-12-19): those that do
    /// not fit go to the next line, and each line is shared whole. All at the top of their line, unless centred.
    /// </summary>
    internal sealed class Flow : Surface, IMeasure
    {
        private readonly List<(Control control, int least, float share)> _items = new List<(Control, int, float)>();
        private readonly HashSet<Control> _hidden = new HashSet<Control>();

        public int Gap { get; set; } = Theme.S(20);

        public int LineGap { get; set; } = Theme.S(12);

        public bool Centred { get; set; }

        /// <param name="least">The narrowest it gets, in pixels of this screen; 0: as wide as it is, and no wider.</param>
        public T Add<T>(T control, int least, float share = 1f) where T : Control
        {
            _items.Add((control, least, share));
            control.BackColor = BackColor;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        public void Show(Control control, bool shown)
        {
            if (shown != _hidden.Contains(control)) return;
            if (shown) _hidden.Remove(control);
            else _hidden.Add(control);
            control.Visible = shown;
            Sizing.Relayout(this);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            foreach (var i in _items) i.control.BackColor = BackColor;
        }

        private int Place(int width, Action<Control, Rectangle>? put)
        {
            var y = 0;
            var line = new List<(Control control, int least, float share)>();
            var used = 0;
            void Close()
            {
                if (line.Count == 0) return;
                var rest = Math.Max(0, width - used);
                var shares = line.Where(i => i.share > 0f).Sum(i => i.share);
                var widths = line.Select(i => Math.Min(width, i.least + (shares > 0f ? (int)(rest * i.share / shares) : 0))).ToArray();
                var heights = line.Select((i, n) => Sizing.HeightFor(i.control, widths[n])).ToArray();
                var tall = heights.Max();
                var x = 0;
                for (var n = 0; n < line.Count; n++)
                {
                    put?.Invoke(line[n].control, new Rectangle(x, y + (Centred ? (tall - heights[n]) / 2 : 0), widths[n], heights[n]));
                    x += widths[n] + Gap;
                }
                y += tall + LineGap;
                line.Clear();
                used = 0;
            }
            foreach (var (control, least, share) in _items)
            {
                if (_hidden.Contains(control)) continue;
                var need = least > 0 ? least : control is Row row ? row.NaturalWidth : Sizing.WidthOf(control);
                if (line.Count > 0 && used + Gap + need > width) Close();
                used += (line.Count > 0 ? Gap : 0) + need;
                line.Add((control, need, least > 0 ? share : 0f));
            }
            Close();
            return Math.Max(0, y - LineGap);
        }

        public int HeightFor(int width) => Place(width, null);

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (ClientSize.Width <= 0) return;
            Place(ClientSize.Width, (c, r) => c.Bounds = r);
            Invalidate();
        }
    }

    /// <summary>
    /// A car's class and its PI side by side (the demo's "S1 | 900"), in the class's colour as everywhere in the app: the
    /// app's own drawing, not the game's badge. The class alone when the PI is not known.
    /// </summary>
    internal sealed class ClassBadge : CardPart, IMeasureWidth
    {
        private string _class = "";
        private int? _pi;

        public ClassBadge()
        {
            AccessibleRole = AccessibleRole.StaticText;
        }

        public void Set(string cls, int? pi)
        {
            if (_class == cls && _pi == pi) return;
            _class = cls;
            _pi = pi;
            AccessibleName = cls + (pi.HasValue ? " " + Number : "");
            Sizing.Relayout(this);
            Invalidate();
        }

        private string Number => _pi.HasValue ? _pi.Value.ToString(CultureInfo.InvariantCulture) : "";

        private static int Part(string text) => TextRenderer.MeasureText(text, Theme.Display(13.5f), Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(20);

        public int PreferredWidth => _class.Length == 0 ? 0 : Part(_class) + (_pi.HasValue ? Part(Number) : 0);

        public override int HeightFor(int width) => Theme.S(36);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_class.Length == 0) return;
            var g = e.Graphics;
            Theme.Smooth(g);
            const TextFormatFlags centred = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var all = new RectangleF(0.5f, 0.5f, PreferredWidth - 1f, Height - 1f);
            var left = Part(_class);
            var corner = Theme.Corner + Theme.Sf(2);
            var colour = Theme.ClassColor(_class);
            Theme.Fill(g, all, corner, _pi.HasValue ? Color.Black : colour);
            if (_pi.HasValue)
            {
                var clip = g.Clip;
                g.SetClip(new RectangleF(0, 0, left, Height), CombineMode.Intersect);
                Theme.Fill(g, all, corner, colour);
                g.Clip = clip;
                TextRenderer.DrawText(g, Number, Theme.Display(13.5f), new Rectangle(left, 0, PreferredWidth - left, Height), Color.White, centred);
            }
            Theme.Line(g, all, corner, Theme.LineOn(BackColor));
            TextRenderer.DrawText(g, _class, Theme.Display(13.5f), new Rectangle(0, 0, left, Height), Theme.Readable(Color.White, colour), centred);
        }
    }

    /// <summary>Base of the pieces that only show something: drawn by the app on what is behind them.</summary>
    internal abstract class CardPart : Control, IMeasure
    {
        protected CardPart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public abstract int HeightFor(int width);

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        /// <summary>Takes a value and draws again only when it is another.</summary>
        protected void Take<TValue>(ref TValue field, TValue value)
        {
            if (EqualityComparer<TValue>.Default.Equals(field, value)) return;
            field = value;
            Invalidate();
        }
    }

    /// <summary>
    /// A value and, after it on the same line, what more there is to say of it, smaller and muted ("1:29.613  Highway Circuit").
    /// The second part gives up its pieces (between "·") from the end until it fits: a share code is whole or not there, never
    /// cut, and only a name ends in "…". The mouse on the line shows the whole.
    /// </summary>
    internal sealed class ValueLine : CardPart
    {
        private readonly Font _font;
        private string _detail = "";

        public ValueLine(Font font)
        {
            _font = font;
            AccessibleRole = AccessibleRole.StaticText;
        }

        private static Font Small => Theme.Body(9f);

        private static int Gap => Theme.S(8);

        private string Whole => Text + (Text.Length > 0 && _detail.Length > 0 ? "  ·  " : "") + _detail;

        public void Set(string value, string detail)
        {
            if (Text == value && _detail == detail) return;
            Text = value;
            _detail = detail;
            AccessibleName = Whole;
            Invalidate();
        }

        private static int Wide(string text, Font font) => text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;

        public override int HeightFor(int width) => TextRenderer.MeasureText("Ag", _font, Size.Empty, TextFormatFlags.NoPadding).Height;

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (Wide(Text, _font) + (_detail.Length > 0 ? Gap + Wide(_detail, Small) : 0) > Width) HelpTip.Show(this, ClientRectangle, Whole);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HelpTip.Hide(this);
        }

        private static float Ascent(Graphics g, Font font) => font.Size / 72f * g.DpiY * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, Text, _font, new Rectangle(0, 0, Width, Height), Theme.On(BackColor, Theme.Text), flags);
            var x = Text.Length == 0 ? 0 : Wide(Text, _font) + Gap;
            // Both on one baseline; nothing for a stub too narrow to say a word.
            if (_detail.Length == 0 || Width - x < Theme.S(24)) return;
            var y = (int)Math.Round(Ascent(g, _font) - Ascent(g, Small));
            var detail = _detail;
            while (Wide(detail, Small) > Width - x)
            {
                var cut = detail.LastIndexOf('·');
                if (cut < 0)
                {
                    if (char.IsDigit(detail[0])) return;
                    break;
                }
                detail = detail.Substring(0, cut).TrimEnd();
            }
            TextRenderer.DrawText(g, detail, Small, new Rectangle(x, y, Width - x, Height), Theme.On(BackColor, Theme.Muted), flags);
        }
    }

    /// <summary>
    /// A big number in dots with its label under it (the demo's "13 / caixas que aparecem e somem sozinhas"). With the dots
    /// off (Appearance) the number is plain Space Mono. Narrower than the number, the control draws it smaller, whole. For a few
    /// digits that change little; a running time is <see cref="Parts.Number"/>.
    /// </summary>
    internal sealed class BigNumber : CardPart, IMeasureWidth, IRecolour
    {
        public void Recolour(Func<Color, Color> to) => _colour = to(_colour);

        private string _value;
        private Color _colour = Theme.Text;

        /// <param name="value">What is written big ("13", "11/13", "5300").</param>
        /// <param name="label">What it is, in small capitals under it ("" for none).</param>
        /// <param name="pixels">The number's height at 100%: the demo's 52.</param>
        public BigNumber(string value = "", string label = "", float pixels = 52f)
        {
            _value = value;
            Pixels = pixels;
            Text = label;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = value + " " + label;
        }

        public float Pixels { get; }

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                Take(ref _value, value);
                AccessibleName = value + " " + Text;
            }
        }

        /// <summary>The number's colour: the text's, or the accent for what is live.</summary>
        public Color Colour
        {
            get => _colour;
            set => Take(ref _colour, value);
        }

        /// <summary>The number's size at 100% in a width: its own, or what makes it fit (a lap's time with a large text in a narrow window).</summary>
        private float Fit(int width)
        {
            var wide = NumberWidth;
            return wide <= width || width <= 0 ? Pixels : Math.Max(12f, Pixels * width / wide);
        }

        private static int Tall(float pixels) => (int)Math.Ceiling(Theme.Sf(pixels) * Theme.TextScale);

        private static readonly Lazy<Graphics> Ruler = new Lazy<Graphics>(() => Graphics.FromImage(new Bitmap(1, 1)));
        private (string value, Font font, int width) _measured;

        private int NumberWidth
        {
            get
            {
                var font = Theme.Big(Pixels);
                if (_measured.value != _value || !ReferenceEquals(_measured.font, font))
                    _measured = (_value, font, (int)Math.Ceiling(Ruler.Value.MeasureString(_value, font, PointF.Empty, StringFormat.GenericTypographic).Width) + Theme.S(4));
                return _measured.width;
            }
        }

        private int LabelHeight(int width) => Text.Length == 0 ? 0 : Theme.S(6) + Track.Measure(Text.ToUpper(T.Culture), Theme.Eyebrow, Track.Normal, Math.Max(1, width)).Height;

        public int PreferredWidth
        {
            get
            {
                var label = Text.Length == 0 ? 0 : Track.WidthOf(Text.ToUpper(T.Culture), Theme.Eyebrow, Track.Normal);
                return Math.Max(label, NumberWidth);
            }
        }

        public override int HeightFor(int width) => Tall(Fit(width)) + LabelHeight(width);

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Sizing.Relayout(this);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            var pixels = Fit(Width);
            var font = Theme.Big(pixels);
            var big = Tall(pixels);
            var family = font.FontFamily;
            var em = font.Size / 72f * g.DpiY;
            var perUnit = em / family.GetEmHeight(font.Style);
            // The digits fill the number's own line: their top at the top, whatever air the typeface keeps over them.
            var ascent = family.GetCellAscent(font.Style) * perUnit;
            var baseline = big * 0.86f;
            using (var b = new SolidBrush(Theme.On(BackColor, _colour)))
                if (Overlay.DotFace.Is(family))
                    using (var path = new GraphicsPath())
                    {
                        // "." and ":" as plain squares, like the boxes'.
                        Overlay.DotFace.AddString(path, _value, family, font.Style, em, new PointF(-Theme.Sf(1), baseline - ascent));
                        g.FillPath(b, path);
                    }
                else
                    g.DrawString(_value, font, b, -Theme.Sf(1), baseline - ascent, StringFormat.GenericTypographic);
            if (Text.Length == 0) return;
            var top = big + Theme.S(6);
            Track.Draw(g, Text.ToUpper(T.Culture), Theme.Eyebrow, new Rectangle(0, top, Width, Height - top), Theme.On(BackColor, Theme.Muted), Track.Normal, TextFormatFlags.WordBreak);
        }
    }

    /// <summary>A progress in dots, or a solid bar with the dots off.</summary>
    internal sealed class DotProgress : CardPart, IRecolour
    {
        public void Recolour(Func<Color, Color> to)
        {
            if (_colour.HasValue) _colour = to(_colour.Value);
        }

        private float _value;
        private Color? _colour;

        public DotProgress(float value = 0f)
        {
            _value = value;
            AccessibleRole = AccessibleRole.ProgressBar;
        }

        /// <summary>From 0 to 1.</summary>
        public float Value
        {
            get => _value;
            set => Take(ref _value, value);
        }

        /// <summary>The lit dots' colour; the player's accent when null.</summary>
        public Color? Colour
        {
            get => _colour;
            set => Take(ref _colour, value);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.None, () => Math.Round(_value * 100) + "%");

        public override int HeightFor(int width) => Theme.S(10);

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Smooth(e.Graphics);
            Theme.DotTrack(e.Graphics, ClientRectangle, _value, _colour);
        }
    }

    /// <summary>A dot for each of a few things, the first ones (or the ones told) lit: the demo's thirteen boxes.</summary>
    internal sealed class DotCount : CardPart
    {
        private bool[] _lit = new bool[0];

        /// <summary>Smaller dots closer together, for a low card.</summary>
        public bool Small { get; set; }

        public void Set(IReadOnlyCollection<bool> lit)
        {
            if (_lit.SequenceEqual(lit)) return;
            var more = _lit.Length != lit.Count;
            _lit = lit.ToArray();
            if (more) Sizing.Relayout(this);
            Invalidate();
        }

        private int Step => Theme.S(Small ? 12 : 17);

        private int Dot => Theme.S(Small ? 7 : 10);

        private int PerRow(int width) => Math.Max(1, (width + Step - Dot) / Step);

        public override int HeightFor(int width) => _lit.Length == 0 ? 0 : (_lit.Length + PerRow(width) - 1) / PerRow(width) * Step - (Step - Dot) + Theme.S(4);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var n = PerRow(Width);
            var d = Theme.Sf(Small ? 7 : 10);
            for (var i = 0; i < _lit.Length; i++)
                Theme.Fill(g, new RectangleF(i % n * Step, Theme.S(2) + i / n * Step, d, d), d / 2f, _lit[i] ? Theme.On(BackColor, Theme.TextSoft) : Theme.Mix(BackColor, Theme.Unlit, 0.8f));
        }
    }

    /// <summary>A few steps on a line, each a circle ticked when done, its name under it (the demo's first steps).</summary>
    internal sealed class StepTrack : CardPart
    {
        private readonly string[] _names;
        private readonly bool[] _done;

        public StepTrack(params string[] names)
        {
            _names = names.Select(n => n.ToUpper(T.Culture)).ToArray();
            _done = new bool[names.Length];
        }

        public void Set(int step, bool done)
        {
            if (_done[step] == done) return;
            _done[step] = done;
            Invalidate();
        }

        /// <summary>How many are done, from 0 to 1.</summary>
        public float Share => _done.Length == 0 ? 0 : _done.Count(d => d) / (float)_done.Length;

        private static int Circle => Theme.S(26);

        private int NamesHeight(int width) => _names.Length == 0 ? 0 : _names.Max(n => Track.Measure(n, Theme.Mono(7.5f), Track.Normal, Math.Max(1, width / _names.Length - Theme.S(6))).Height);

        public override int HeightFor(int width) => Theme.S(4) + Circle + Theme.S(10) + NamesHeight(width);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var n = _names.Length;
            if (n == 0) return;
            float d = Circle, y = Theme.S(4), left = Theme.S(6), right = Width - Theme.S(6) - d;
            float X(int i) => n == 1 ? left : left + (right - left) * i / (n - 1);
            for (var i = 0; i + 1 < n; i++)
                using (var b = new SolidBrush(_done[i] && _done[i + 1] ? Theme.Accent : Theme.BorderStrong))
                    g.FillRectangle(b, X(i) + d, y + d / 2f - Theme.Sf(1), X(i + 1) - X(i) - d, Theme.Sf(2));
            for (var i = 0; i < n; i++)
            {
                var r = new RectangleF(X(i), y, d, d);
                if (_done[i])
                {
                    Theme.FillAccent(g, r, d / 2f);
                    TextRenderer.DrawText(g, Theme.Glyph.Check, Theme.Icon(9f), Rectangle.Round(r), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else Theme.Line(g, RectangleF.Inflate(r, -Theme.Sf(1), -Theme.Sf(1)), d / 2f, Theme.Faint, 2f);
                var wide = Width / n;
                // Under its circle, the first and the last to the card's sides.
                var align = i == 0 ? TextFormatFlags.Left : i == n - 1 ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter;
                var from = i == 0 ? 0 : i == n - 1 ? Width - wide + Theme.S(6) : (int)(X(i) + d / 2f) - (wide - Theme.S(6)) / 2;
                Track.Draw(g, _names[i], Theme.Mono(7.5f), new Rectangle(from, (int)(y + d + Theme.S(10)), wide - Theme.S(6), Height), Theme.On(BackColor, _done[i] ? Theme.Text : Theme.Muted), Track.Normal, align | TextFormatFlags.WordBreak);
            }
        }
    }

    /// <summary>
    /// The demo's dotted line of the packets arriving, with the pulse in the accent; flat and grey while nothing arrives. A
    /// picture, not a reading: it does not move, so it costs nothing while the player drives.
    /// </summary>
    internal sealed class DotPulse : CardPart
    {
        private static readonly PointF[] Line =
        {
            new PointF(2, 34), new PointF(30, 34), new PointF(44, 30), new PointF(58, 34), new PointF(80, 34), new PointF(90, 20), new PointF(100, 34), new PointF(130, 34),
            new PointF(142, 8), new PointF(150, 52), new PointF(158, 34), new PointF(190, 34), new PointF(202, 28), new PointF(214, 34), new PointF(258, 34),
        };
        // The part of the line in the accent: from the 8th point to the 11th.
        private const float PulseFrom = 130f, PulseTo = 158f;
        private bool _live = true;

        public bool Live
        {
            get => _live;
            set => Take(ref _live, value);
        }

        /// <summary>How tall it is at 100%.</summary>
        public int Pixels { get; set; } = 56;

        public override int HeightFor(int width) => Theme.S(Pixels);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var k = Height / 56f;
            // The flat ends reach the card's sides; the pulse keeps its shape in the middle.
            var left = (Width - 260 * k) / 2f;
            var points = Line.Select(p => new PointF(left + p.X * k, (_live ? p.Y : 34) * k)).ToList();
            points[0] = new PointF(Theme.Sf(1), points[0].Y);
            points[points.Count - 1] = new PointF(Width - Theme.Sf(1), points[points.Count - 1].Y);
            if (!Theme.Dots)
            {
                using (var pen = new Pen(_live ? Theme.TextSoft : Theme.Unlit, Theme.Sf(2))) g.DrawLines(pen, points.ToArray());
                if (_live)
                    using (var pen = new Pen(Theme.Accent, Theme.Sf(2))) g.DrawLines(pen, points.Skip(7).Take(4).ToArray());
                return;
            }
            var step = Theme.Sf(5.5f);
            var d = Theme.Sf(2.4f);
            using (var plain = new SolidBrush(_live ? Theme.On(BackColor, Theme.TextSoft) : Theme.Unlit))
            using (var accent = new SolidBrush(Theme.Accent))
            {
                var at = 0f;
                for (var i = 0; i + 1 < points.Count; i++)
                {
                    float dx = points[i + 1].X - points[i].X, dy = points[i + 1].Y - points[i].Y;
                    var length = (float)Math.Sqrt(dx * dx + dy * dy);
                    for (; at <= length; at += step)
                    {
                        var x = points[i].X + dx * at / length;
                        var pulse = _live && x > left + PulseFrom * k && x < left + PulseTo * k;
                        g.FillEllipse(pulse ? accent : plain, x - d / 2f, points[i].Y + dy * at / length - d / 2f, d, d);
                    }
                    at -= length;
                }
            }
        }
    }

    /// <summary>
    /// Round colours side by side, one ringed: the demo's accents. A colour may have two tones (drawn half and half). The
    /// mouse on one shows its name; the arrows move along them with the keyboard.
    /// </summary>
    internal sealed class Swatches : Control, IMeasure
    {
        private readonly List<(string key, string name, Color colour, Color second)> _items;
        private string _value = "";
        private int _hover = -1;

        public Swatches(IEnumerable<(string key, string name, Color colour, Color second)> items)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.RadioButton;
            _items = items.ToList();
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        /// <summary>The key of the colour ringed ("" for none of them: a colour of the player's own).</summary>
        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                SetQuietly(value);
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            AccessibleName = _items.Find(i => i.key == value).name ?? "";
            Invalidate();
        }

        private static int Disc => Theme.S(30);

        private static int Step => Theme.S(44);

        /// <summary>As many as fit; when they need more lines, the lines are even (twelve in six and six, not eleven and one).</summary>
        private int PerRow(int width)
        {
            var fit = Math.Max(1, (width - Theme.S(10) + Theme.S(14)) / Step);
            var lines = Math.Max(1, (_items.Count + fit - 1) / fit);
            return Math.Min(fit, Math.Max(1, (_items.Count + lines - 1) / lines));
        }

        public int HeightFor(int width) => _items.Count == 0 ? 0 : (_items.Count + PerRow(width) - 1) / PerRow(width) * Step - Theme.S(4);

        private Rectangle RectOf(int i)
        {
            var n = PerRow(Width);
            return new Rectangle(Theme.S(5) + i % n * Step, Theme.S(5) + i / n * Step, Disc, Disc);
        }

        private int At(Point p)
        {
            for (var i = 0; i < _items.Count; i++) if (Rectangle.Inflate(RectOf(i), Theme.S(5), Theme.S(5)).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (i != _hover)
            {
                _hover = i;
                if (i >= 0) HelpTip.Show(this, RectOf(i), _items[i].name);
                else HelpTip.Hide(this);
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            HelpTip.Hide(this);
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0) Value = _items[i].key;
            base.OnMouseClick(e);
        }

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var way = Keyboard.Arrow(e);
            if (way == 0 || _items.Count == 0) return;
            var i = _items.FindIndex(item => item.key == _value);
            Value = _items[Math.Max(0, Math.Min(_items.Count - 1, i + way))].key;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            for (var i = 0; i < _items.Count; i++)
            {
                var (key, _, colour, second) = _items[i];
                RectangleF r = RectOf(i);
                Theme.Fill(g, r, r.Width / 2f, colour);
                if (second.ToArgb() != colour.ToArgb())
                    using (var b = new SolidBrush(second)) g.FillPie(b, r.Left, r.Top, r.Width, r.Height, -45, 180);
                // A colour as dark as the card still shows where it is.
                Theme.Line(g, RectangleF.Inflate(r, -0.5f, -0.5f), r.Width / 2f, Color.FromArgb(60, 255, 255, 255));
                if (key == _value) Theme.Line(g, RectangleF.Inflate(r, Theme.Sf(4), Theme.Sf(4)), r.Width, Theme.On(BackColor, Theme.Text), 2f);
                else if (i == _hover) Theme.Line(g, RectangleF.Inflate(r, Theme.Sf(4), Theme.Sf(4)), r.Width, Theme.LineOn(BackColor));
            }
            if (Focused && ShowFocusCues) Theme.FocusRing(g, new RectangleF(1f, 1f, Width - 2f, Height - 2f), Theme.FieldCorner, BackColor);
        }
    }

    /// <summary>An address or a code in Space Mono on a black box (the demo's OBS address), cut with "…" when it does not fit.</summary>
    internal sealed class CodeBox : CardPart
    {
        public CodeBox(string text = "")
        {
            Text = text;
            AccessibleRole = AccessibleRole.StaticText;
        }

        public override int HeightFor(int width) => Theme.S(38);

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.FieldCorner, Theme.Well, Theme.Border);
            TextRenderer.DrawText(g, Text, Theme.Mono(9f, bold: false), new Rectangle(Theme.S(12), 0, Width - Theme.S(24), Height), Theme.Text,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    /// Cards side by side, as many as the width holds (the demo's grid: at least <see cref="MinWidth"/> each), a row as tall as
    /// its tallest. A card may take two columns or a whole row. Set <see cref="Stack.PinLast"/> on the cards so their last rows
    /// line up at the bottom.
    /// </summary>
    internal sealed class CardGrid : Surface, IMeasure
    {
        /// <summary>The whole row, whatever it holds.</summary>
        public const int WholeRow = int.MaxValue;

        private readonly List<(Control control, int span)> _items = new List<(Control, int)>();
        private readonly HashSet<Control> _hidden = new HashSet<Control>();

        public int Gap { get; set; } = Theme.S(16);

        /// <summary>The narrowest a card gets, in pixels of this screen.</summary>
        public int MinWidth { get; set; } = Theme.S(300);

        /// <summary>At most this many side by side, in a wide window (a card too wide for what it says looks empty).</summary>
        public int MaxColumns { get; set; } = int.MaxValue;

        /// <summary>The last card of a row with room left takes it, so no hole is left in the grid.</summary>
        public bool Stretch { get; set; }

        /// <summary>The cards showing, in order.</summary>
        public IEnumerable<Control> Items => _items.Where(i => !_hidden.Contains(i.control)).Select(i => i.control);

        public T Add<T>(T control, int span = 1) where T : Control
        {
            _items.Add((control, span));
            control.BackColor = BackColor;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        public void Show(Control control, bool shown)
        {
            if (shown) _hidden.Remove(control);
            else _hidden.Add(control);
            control.Visible = shown;
            Sizing.Relayout(this);
        }

        /// <summary>Where each card goes for a width, and the height of it all.</summary>
        private int Place(int width, Action<Control, Rectangle>? put)
        {
            var columns = Math.Max(1, Math.Min(MaxColumns, (width + Gap) / (MinWidth + Gap)));
            var one = (width - Gap * (columns - 1)) / columns;
            var y = 0;
            var row = new List<(Control control, int x, int width)>();
            var used = 0;
            void Close()
            {
                if (row.Count == 0) return;
                if (Stretch)
                {
                    var last = row[row.Count - 1];
                    row[row.Count - 1] = (last.control, last.x, width - last.x);
                }
                var height = row.Max(i => Sizing.HeightFor(i.control, i.width));
                foreach (var i in row) put?.Invoke(i.control, new Rectangle(i.x, y, i.width, height));
                y += height + Gap;
                row.Clear();
                used = 0;
            }
            foreach (var (control, wanted) in _items)
            {
                if (_hidden.Contains(control)) continue;
                var span = Math.Min(wanted, columns);
                if (used + span > columns) Close();
                // The last card in reach of the edge takes the pixels the division left.
                var x = used * (one + Gap);
                row.Add((control, x, used + span == columns ? width - x : one * span + Gap * (span - 1)));
                used += span;
            }
            Close();
            return Math.Max(0, y - Gap);
        }

        public int HeightFor(int width) => Place(width, null);

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (ClientSize.Width <= 0) return;
            Place(ClientSize.Width, (c, r) => c.Bounds = r);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CardGround.Shadows(e.Graphics, this);
        }
    }
}
