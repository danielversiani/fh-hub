using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// Draws the delta bar (the owner's design "A", 2026-11-28, made finer after his reference of a
    /// drift-angle bar): thin ticks in two rows around a band of seconds, the upper reference's pointing
    /// up and the session best's pointing down. Each row lights from zero to its delta, brighter toward
    /// the end, with a soft glow; each number rides on the ruler, and the names and the estimated lap sit
    /// in a row under it all, in Bahnschrift with a little letter spacing. No box unless the player picks one.
    /// </summary>
    /// <remarks>
    /// The glow is drawn as wide, faint strokes under each lit line (no blur pass), so a picture costs
    /// little at 60 a second. Text is drawn as outlines (paths), so the dark outline and the glow work on
    /// the overlay's transparent picture.
    /// </remarks>
    internal static class DeltaBarPainter
    {
        private static readonly FontFamily RegularNumbers = Family("Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Semibold");
        private static readonly FontFamily RegularLabels = Family("Bahnschrift SemiLight", "Bahnschrift Light", "Bahnschrift", "Segoe UI");
        private static readonly FontFamily CondensedNumbers = Family("Bahnschrift SemiBold Condensed", "Bahnschrift Condensed", "Bahnschrift", "Segoe UI Semibold");
        private static readonly FontFamily CondensedLabels = Family("Bahnschrift SemiLight Condensed", "Bahnschrift Condensed", "Bahnschrift", "Segoe UI");
        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();
        /// <summary>
        /// Every text's outline and width, built once: making a text's outline and measuring it cost more than
        /// the rest of a picture at 60 a second (2026-11-29: the names, lap times and seconds stay the same
        /// from one picture to the next; only the gaps and the estimate change).
        /// </summary>
        private static readonly Dictionary<string, (GraphicsPath path, float width)> Shapes = new Dictionary<string, (GraphicsPath, float)>();

        /// <summary>
        /// What does not move from one picture to the next (the box, the ticks, the seconds, the names and
        /// the lap times) is drawn once into a picture kept for its size, and only the rest at every picture
        /// (2026-11-29: the game lost frames with the app on). Off in the bench, to compare.
        /// </summary>
        internal static bool KeepStill = true;

        /// <summary>
        /// The smallest the bar is ever drawn over the game or in OBS, as a share of its own design (the owner, 2026-12-13:
        /// the old floor, 30% of the screen's width, was too big for some players). At half size the smallest numbers
        /// are about 7 px tall. An agent suggestion, to confirm with the owner.
        /// </summary>
        public const float MinScale = 0.5f;

        /// <summary>
        /// Below this share of the design the names, the titles and the ruler's seconds (10 to 10.5 units) would be
        /// under 6.5 px and would not read, so they are left out; the ruler and the numbers stay.
        /// </summary>
        public const float SmallTextScale = 0.62f;

        /// <summary>The narrowest box for a design, in pixels: half its width (the Compacta is half as wide as the others).</summary>
        public static int MinWidth(DeltaBarDesign d) => (int)Math.Ceiling(d.CanvasWidth * MinScale);

        private sealed class Still
        {
            public string Key = "";
            public Bitmap? Picture;
        }

        private static readonly Dictionary<long, Still> Stills = new Dictionary<long, Still>();

        /// <param name="dropSmallText">
        /// Leave out the small texts when the bar is too small to read them (over the game and in OBS). The Delta page's
        /// preview keeps them, so every text option shows what it does.
        /// </param>
        public static void Paint(Graphics g, RectangleF area, DeltaBarDesign d, DeltaBarReading r, double time, bool dropSmallText = true)
        {
            var width = d.CanvasWidth;
            var scale = Math.Min(area.Width / width, area.Height / d.Height);
            if (scale <= 0.01f) return;
            var offsetX = (area.Width - width * scale) / 2f;
            var offsetY = (area.Height - d.Height * scale) / 2f;
            // Kept only on whole pixels with no transform: anything else would blur the kept picture.
            var keep = KeepStill && g.Transform.IsIdentity && area.Left == (float)Math.Floor(area.Left) && area.Top == (float)Math.Floor(area.Top);
            // Half a pixel of slack on the height: a box's height is its width times the shape, rounded.
            var small = dropSmallText && Math.Min(area.Width / width, (area.Height + 0.5f) / d.Height) < SmallTextScale;
            // With a background picture (2026-12-14) the box is drawn here at every picture, with the picture's frame of the
            // moment, and the kept layer goes over it without the box: the layer stays kept while an animation moves.
            var box = d.Box.ForBox(BoxKind.Delta);
            var pictured = box.Picture != null;
            if (pictured)
            {
                var boxState = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(area.Left + offsetX, area.Top + offsetY);
                g.ScaleTransform(scale, scale);
                BoxBackground.Paint(g, BoxArea(d), box);
                g.Restore(boxState);
            }
            if (keep) PaintStill(g, area, d, r, time, offsetX, offsetY, scale, small, pictured);
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(area.Left + offsetX, area.Top + offsetY);
            g.ScaleTransform(scale, scale);
            new Canvas(g, d, r, time, keep ? Layer.Moving : Layer.All, small) { BoxDrawn = pictured }.Draw();
            g.Restore(state);
        }

        /// <summary>The box behind the bar, in the drawing's units.</summary>
        private static RectangleF BoxArea(DeltaBarDesign d) => new RectangleF(1f, 1f, d.CanvasWidth - 2f, d.Height - 2f);

        /// <param name="boxDrawn">The box is drawn under the layer at every picture (it has a background picture): left out of it.</param>
        private static void PaintStill(Graphics g, RectangleF area, DeltaBarDesign d, DeltaBarReading r, double time, float offsetX, float offsetY, float scale, bool small,
                                       bool boxDrawn)
        {
            var w = (int)Math.Ceiling(area.Width);
            var h = (int)Math.Ceiling(area.Height);
            var size = ((long)w << 32) | (uint)h;
            if (!Stills.TryGetValue(size, out var still))
            {
                // A few sizes at once (the screen, OBS, the page's preview); more means a new screen: start again.
                if (Stills.Count >= 4)
                {
                    foreach (var old in Stills.Values) old.Picture?.Dispose();
                    Stills.Clear();
                }
                still = new Still();
                Stills[size] = still;
            }
            var key = StillKey(d, r) + (small ? "|small" : "") + (boxDrawn ? "|nobox" : "");
            if (still.Picture == null || still.Key != key)
            {
                still.Picture?.Dispose();
                still.Picture = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var sg = Graphics.FromImage(still.Picture))
                {
                    sg.Clear(Color.Transparent);
                    sg.SmoothingMode = SmoothingMode.AntiAlias;
                    sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    sg.TextRenderingHint = g.TextRenderingHint;
                    sg.TranslateTransform(offsetX, offsetY);
                    sg.ScaleTransform(scale, scale);
                    new Canvas(sg, d, r, time, Layer.Still, small) { BoxDrawn = boxDrawn }.Draw();
                }
                still.Key = key;
            }
            var mode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(still.Picture, new Rectangle((int)area.Left, (int)area.Top, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
            g.InterpolationMode = mode;
        }

        private static System.Reflection.FieldInfo[]? _designFields, _boxFields;

        /// <summary>Everything the still layer shows: the design, which references there are, their lap times and the estimate's title.</summary>
        private static string StillKey(DeltaBarDesign d, DeltaBarReading r)
        {
            _designFields = _designFields ?? typeof(DeltaBarDesign).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            _boxFields = _boxFields ?? typeof(ForzaPaddock.Core.Presets.BoxStyle).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            var key = new System.Text.StringBuilder(256);
            foreach (var f in _designFields) key.Append(f.GetValue(d)).Append('|');
            var box = d.Box;
            if (box != null) foreach (var f in _boxFields) key.Append(f.GetValue(box)).Append('|');
            key.Append(r.TopKind).Append('|').Append(r.Top != null).Append(r.Top?.IsLap).Append(r.Top?.Time).Append(r.Top?.Source?.Driver).Append('|')
               .Append(r.Session != null).Append(r.Session?.Time).Append('|').Append(r.EstimateIsLap).Append(r.EstimateFrom);
            return key.ToString();
        }

        /// <summary>A made-up scene behind the preview: a bright sky with a cloud behind the bar (the hardest case for a bar with no box), or night.</summary>
        public static void Scene(Graphics g, RectangleF area, bool night)
        {
            if (night)
            {
                using (var sky = new LinearGradientBrush(area, Color.FromArgb(3, 5, 11), Color.FromArgb(20, 33, 66), 90f))
                    g.FillRectangle(sky, area);
                var random = new Random(11);
                using (var star = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
                    for (var i = 0; i < 90; i++)
                    {
                        var size = 1f + (float)random.NextDouble() * 1.6f;
                        g.FillEllipse(star, area.Left + (float)random.NextDouble() * area.Width, area.Top + (float)random.NextDouble() * area.Height * 0.8f, size, size);
                    }
                using (var city = new SolidBrush(Color.FromArgb(11, 15, 28)))
                using (var window = new SolidBrush(Color.FromArgb(200, 255, 210, 122)))
                {
                    var x = area.Left;
                    while (x < area.Right)
                    {
                        var w = 26f + (float)random.NextDouble() * 46f;
                        var h = area.Height * (0.08f + (float)random.NextDouble() * 0.16f);
                        g.FillRectangle(city, x, area.Bottom - h, w, h);
                        for (var k = 0; k < 5; k++)
                            if (random.NextDouble() > 0.45) g.FillRectangle(window, x + 4f + (float)random.NextDouble() * (w - 10f), area.Bottom - h + 6f + (float)random.NextDouble() * (h - 14f), 3f, 4f);
                        x += w + 2f;
                    }
                }
                return;
            }
            using (var sky = new LinearGradientBrush(area, Color.FromArgb(94, 167, 238), Color.FromArgb(233, 244, 255), 90f))
                g.FillRectangle(sky, area);
            Cloud(g, area.Left + area.Width * 0.5f, area.Top + area.Height * 0.36f, area.Width * 0.34f, area.Height * 0.2f);
            Cloud(g, area.Left + area.Width * 0.14f, area.Top + area.Height * 0.2f, area.Width * 0.18f, area.Height * 0.1f);
            Cloud(g, area.Left + area.Width * 0.88f, area.Top + area.Height * 0.42f, area.Width * 0.2f, area.Height * 0.12f);
            using (var hill = new GraphicsPath())
            {
                hill.AddBezier(area.Left, area.Bottom - area.Height * 0.16f, area.Left + area.Width * 0.3f, area.Bottom - area.Height * 0.3f,
                               area.Left + area.Width * 0.7f, area.Bottom - area.Height * 0.1f, area.Right, area.Bottom - area.Height * 0.24f);
                hill.AddLine(area.Right, area.Bottom, area.Left, area.Bottom);
                hill.CloseFigure();
                using (var b = new SolidBrush(Color.FromArgb(62, 107, 63))) g.FillPath(b, hill);
            }
        }

        private static void Cloud(Graphics g, float cx, float cy, float rx, float ry)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                using (var b = new PathGradientBrush(path) { CenterColor = Color.FromArgb(250, 255, 255, 255), SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) } })
                {
                    b.SetSigmaBellShape(0.6f, 1f);
                    g.FillPath(b, path);
                }
            }
        }

        private static FontFamily Family(params string[] names)
        {
            foreach (var name in names)
            {
                try
                {
                    return new FontFamily(name);
                }
                catch (ArgumentException)
                {
                    // Not on this PC: try the next one.
                }
            }
            return FontFamily.GenericSansSerif;
        }

        private static Font FontOf(FontFamily family, float px)
        {
            var key = family.Name + "|" + px;
            if (!Fonts.TryGetValue(key, out var f))
            {
                f = new Font(family, px, FontStyle.Regular, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        private static Color Lerp(Color a, Color b, float t) =>
            Color.FromArgb(a.A, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        private static Color WithAlpha(Color c, float alpha) => Color.FromArgb(Math.Max(0, Math.Min(255, (int)Math.Round(c.A * alpha))), c.R, c.G, c.B);

        /// <summary>What a canvas draws: all of the bar, only what stays the same between pictures, or only what moves.</summary>
        private enum Layer { All, Still, Moving }

        /// <summary>One row of ticks: the upper reference's (pointing up) or the session best's (pointing down).</summary>
        private sealed class Side
        {
            /// <summary>Where the row starts, at the band of seconds.</summary>
            public float Y;
            /// <summary>-1: ticks point up; 1: down.</summary>
            public int Dir;
            public RefGap? Gap;
            public Color Colour;
        }

        private sealed class Canvas
        {
            private static readonly float[] Lengths = { 7f, 10f, 14f };
            private static readonly float[] Widths = { 1.3f, 1.5f, 1.8f };
            private readonly Graphics _g;
            private readonly DeltaBarDesign _d;
            private readonly DeltaBarReading _r;
            private readonly double _time;
            private readonly Layer _layer;
            /// <summary>Drawn so small that the names and the seconds would not read: they are left out.</summary>
            private readonly bool _small;
            private readonly Color _faster, _slower, _scale, _text, _accent;
            private readonly DeltaOutline _outline;
            private readonly FontFamily _numbers, _labels;
            /// <summary>The ruler's ends, its middle (zero) and the canvas width: each model sets them.</summary>
            private float X0 = 70f, X1 = 690f;
            private readonly float _w;
            private float Mid => (X0 + X1) / 2f;
            private float Half => (X1 - X0) / 2f;

            public Canvas(Graphics g, DeltaBarDesign d, DeltaBarReading r, double time, Layer layer, bool small)
            {
                _g = g;
                _d = d;
                _r = r;
                _time = time;
                _layer = layer;
                _small = small;
                _faster = SpeedoPainter.ColourOf(d.fasterColour);
                _slower = SpeedoPainter.ColourOf(d.slowerColour);
                _scale = SpeedoPainter.ColourOf(d.scaleColour);
                _text = SpeedoPainter.ColourOf(d.textColour);
                _accent = SpeedoPainter.ColourOf(d.accentColour);
                _outline = d.Outline;
                var condensed = d.Font == DeltaFont.Condensed;
                _numbers = condensed ? CondensedNumbers : RegularNumbers;
                _labels = condensed ? CondensedLabels : RegularLabels;
                _w = d.CanvasWidth;
            }

            private float Range => _d.range;

            /// <summary>This canvas draws what stays the same between pictures / what moves.</summary>
            private bool Still => _layer != Layer.Moving;

            /// <summary>The box is drawn apart, under this drawing (a background picture, 2026-12-14).</summary>
            public bool BoxDrawn { get; set; }
            private bool Moving => _layer != Layer.Still;

            private float X(float v) => Mid + Math.Max(-1f, Math.Min(1f, v / Range)) * Half;

            private Color ColourOf(RefGap? gap)
            {
                if (gap == null) return WithAlpha(_scale, 0.5f);
                if (DeltaText.IsZero(gap.Delta, _d.decimals)) return _text;
                return gap.Delta < 0f ? _faster : _slower;
            }

            public void Draw()
            {
                if (Still && !BoxDrawn) BoxBackground.Paint(_g, BoxArea(_d), _d.Box);
                switch (_d.Model)
                {
                    case DeltaModel.TwoRulers:
                        DrawTwoRulers();
                        break;
                    case DeltaModel.Marker:
                        DrawMarker(fill: false);
                        break;
                    case DeltaModel.Fill:
                        DrawMarker(fill: true);
                        break;
                    case DeltaModel.Compact:
                        DrawCompact();
                        break;
                    default:
                        DrawRuler();
                        break;
                }
            }

            /// <summary>"A", the owner's design: one ruler, the upper reference's ticks up and the session best's down.</summary>
            private void DrawRuler()
            {
                var band = _d.BandY;
                var sides = new List<Side>();
                if (_d.HasTop) sides.Add(new Side { Y = band - 8f, Dir = -1, Gap = _r.Top });
                sides.Add(new Side { Y = band + 8f, Dir = 1, Gap = _r.Session });
                foreach (var s in sides) s.Colour = ColourOf(s.Gap);

                if (Still)
                {
                    if (_d.scaleNumbers) Marks(band);
                    foreach (var s in sides) Ticks(s);
                }
                if (Moving)
                {
                    foreach (var s in sides) Lit(s);
                    foreach (var s in sides)
                    {
                        var up = s.Dir < 0;
                        Number(s, up ? 21f : 30f, up ? s.Y - 23f : s.Y + 46f);
                    }
                }
                if (_d.HasBottom) Bottom(band + 80f, band + 98f);
            }

            /// <summary>"B": a ruler for each reference, its name and time fixed on the left, the seconds under the last one.</summary>
            private void DrawTwoRulers()
            {
                X0 = _d.showNames ? 236f : 60f;
                X1 = _d.showNames ? 716f : 700f;
                var rows = new List<(Side side, string name)>();
                if (_d.HasTop) rows.Add((new Side { Y = _d.TopSpine, Dir = -1, Gap = _r.Top }, TopName()));
                rows.Add((new Side { Y = _d.SessionSpine, Dir = -1, Gap = _r.Session }, T.Get("deltabar.ref.Session")));
                foreach (var (s, _) in rows) s.Colour = ColourOf(s.Gap);
                if (Still)
                {
                    foreach (var (s, _) in rows) Line(X0, s.Y, X1, s.Y, WithAlpha(_scale, s.Gap == null ? 0.2f : 0.38f), 1.2f);
                    foreach (var (s, _) in rows) Ticks(s);
                }
                if (Moving) foreach (var (s, _) in rows) Lit(s);
                for (var i = 0; i < rows.Count; i++)
                {
                    var (s, name) = rows[i];
                    var session = i == rows.Count - 1;
                    if (Moving) Number(s, session ? 26f : 22f, s.Y - 24f);
                    if (!_d.showNames || !Still) continue;
                    var right = X0 - 18f;
                    Text(name, _labels, 10.5f, right, s.Y - 15f, Align.Right, WithAlpha(_text, 0.86f), 0.12f);
                    Value(s.Gap, right, s.Y + 2f, Align.Right);
                }
                var last = _d.SessionSpine;
                if (_d.scaleNumbers && Still) Marks(last + 10f);
                // The title moves with the estimate's width: all of the line moves.
                if (_d.showEstimate && Moving) EstimateLine(Mid, last + (_d.scaleNumbers ? 22f : 8f) + 22f);
            }

            /// <summary>
            /// "C" (ticks) and the filled bar: the session best lights the ruler; the upper reference is a
            /// small marker over it with its number. The names and the estimate in the bottom row, as in "A".
            /// </summary>
            private void DrawMarker(bool fill)
            {
                var spine = _d.MarkerSpine;
                var s = new Side { Y = spine, Dir = -1, Gap = _r.Session };
                s.Colour = ColourOf(s.Gap);
                if (fill)
                {
                    FillBar(s, 11f);
                }
                else
                {
                    if (Still) Ticks(s);
                    if (Moving) Lit(s);
                }
                if (_d.HasTop && Moving) TopMarker(spine - (fill ? 18f : 22f));
                if (_d.scaleNumbers && Still) Marks(spine + 12f);
                if (Moving) Number(s, 30f, _d.MarkerNumber);
                if (_d.HasBottom) Bottom(_d.MarkerNumber + 22f, _d.MarkerNumber + 40f);
            }

            /// <summary>Just the numbers: the session best's delta big (the upper reference's before the first lap), a thin bar, the rest small.</summary>
            private void DrawCompact()
            {
                X0 = 40f;
                X1 = _w - 40f;
                var main = _r.Session ?? _r.Top;
                var fromTop = _r.Session == null && _r.Top != null;
                var s = new Side { Y = _d.CompactBar + 5f, Dir = -1, Gap = main };
                s.Colour = ColourOf(main);
                if (Moving) Text(DeltaText.Gap(main?.Delta, _d.decimals, T.Culture), _numbers, 40f, Mid, _d.CompactNumber, Align.Centre, s.Colour, 0f, glow: main != null);
                FillBar(s, 5f, marks: false);
                var y = _d.CompactBar + 8f;
                var label = WithAlpha(_text, 0.86f);
                if (_d.HasTop)
                {
                    y += 18f;
                    var other = fromTop ? _r.Session : _r.Top;
                    var name = fromTop ? T.Get("deltabar.ref.Session") : TopName();
                    if (Still) Text(name, _labels, 10.5f, X0, y, Align.Left, label, 0.12f);
                    if (other == null)
                    {
                        if (Still) Text(T.Get("deltabar.none"), _labels, 10f, X1, y, Align.Right, WithAlpha(_text, 0.55f), 0.12f);
                    }
                    else if (Moving)
                    {
                        Text(DeltaText.Gap(other.Delta, _d.decimals, T.Culture), _numbers, 16f, X1, y + 1f, Align.Right, ColourOf(other), 0f);
                    }
                    y += 6f;
                }
                if (_d.showEstimate)
                {
                    y += 18f;
                    var title = T.Get(_r.EstimateIsLap ? "deltabar.estimate" : "deltabar.estimateFinish");
                    if (Still) Text(title, _labels, 10.5f, X0, y, Align.Left, label, 0.12f);
                    if (Moving) Text(_r.Estimate.HasValue ? DeltaText.LapTime(_r.Estimate.Value) : "—", _numbers, 16f, X1, y + 1f, Align.Right, _accent, 0f);
                }
            }

            private string TopName()
            {
                if (_r.TopKind == DeltaTop.Imported && _r.Top?.Source != null && _r.Top.Source.Driver.Length > 0)
                    return T.Format("deltabar.ref.ImportedBy", _r.Top.Source.Driver.ToUpper(T.Culture));
                return _r.TopKind == DeltaTop.Previous && _r.Top != null && !_r.Top.IsLap ? T.Get("deltabar.ref.PreviousRun") : T.Get("deltabar.ref." + _r.TopKind);
            }

            /// <summary>"Volta estimada 1:42.318" on one line, centred.</summary>
            private void EstimateLine(float x, float baseline)
            {
                var title = T.Get(_r.EstimateIsLap ? "deltabar.estimate" : "deltabar.estimateFinish");
                if (_r.EstimateFrom.HasValue) title += "  ·  " + T.Get("deltabar.from." + _r.EstimateFrom.Value);
                var value = _r.Estimate.HasValue ? DeltaText.LapTime(_r.Estimate.Value) : "—";
                var titleWidth = Advance(title, _labels, 10.5f, 0.12f);
                // On a bar too small for its title, the time alone, centred.
                if (_small)
                {
                    Text(value, _numbers, 19f, x, baseline + 1f, Align.Centre, _accent, 0f);
                    return;
                }
                var valueWidth = Advance(value, _numbers, 19f, 0f);
                var left = x - (titleWidth + 10f + valueWidth) / 2f;
                Text(title, _labels, 10.5f, left, baseline, Align.Left, WithAlpha(_text, 0.86f), 0.12f);
                Text(value, _numbers, 19f, left + titleWidth + 10f, baseline + 1f, Align.Left, _accent, 0f);
            }

            /// <summary>The upper reference as a small triangle over the session's ruler, its number above it.</summary>
            private void TopMarker(float tip)
            {
                var gap = _r.Top;
                if (gap == null) return;
                var colour = ColourOf(gap);
                var x = X(Math.Max(-Range, Math.Min(Range, gap.Delta)));
                var top = tip - 11f;
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(new[] { new PointF(x - 6.5f, top), new PointF(x + 6.5f, top), new PointF(x, tip) });
                    if (_outline != DeltaOutline.None)
                        using (var pen = new Pen(Color.FromArgb(120, 0, 0, 0), 3.2f) { LineJoin = LineJoin.Round }) _g.DrawPath(pen, path);
                    using (var b = new SolidBrush(WithAlpha(colour, 0.3f))) _g.FillPath(b, path);
                    using (var pen = new Pen(colour, 1.8f) { LineJoin = LineJoin.Round }) _g.DrawPath(pen, path);
                }
                if (Math.Abs(gap.Delta) > Range) Chevrons(Math.Sign(gap.Delta), top + 5.5f, colour);
                var text = DeltaText.Gap(gap.Delta, _d.decimals, T.Culture);
                var width = Advance(text, _numbers, 18f, 0f);
                var nx = Math.Max(8f + width / 2f, Math.Min(_w - 8f - width / 2f, x));
                Text(text, _numbers, 18f, nx, top - 4f, Align.Centre, colour, 0f);
            }

            /// <summary>A solid bar from zero toward the delta, over a faint track; <paramref name="height"/> tall above the side's line.</summary>
            private void FillBar(Side s, float height, bool marks = true)
            {
                var top = s.Y - height;
                var dim = s.Gap == null ? 0.5f : 1f;
                // The track: a hint of the faster colour on the left and the slower on the right.
                var left = _d.tintScale ? Lerp(_scale, _faster, 0.45f) : _scale;
                var right = _d.tintScale ? Lerp(_scale, _slower, 0.45f) : _scale;
                if (Still) FillTrack(s, top, height, dim, left, right, marks);
                if (!Moving) return;
                if (s.Gap != null && !DeltaText.IsZero(s.Gap.Delta, _d.decimals))
                {
                    FillLit(s, top, height);
                }
                // Zero.
                Line(Mid, top - 5f, Mid, s.Y + 3f, WithAlpha(_text, 0.92f * dim), 1.8f);
            }

            private void FillTrack(Side s, float top, float height, float dim, Color left, Color right, bool marks)
            {
                if (_outline != DeltaOutline.None)
                    using (var b = new SolidBrush(Color.FromArgb(_outline == DeltaOutline.Strong ? 120 : 70, 0, 0, 0)))
                        _g.FillRectangle(b, X0 - 1.5f, top - 1.5f + (_outline == DeltaOutline.Soft ? 1.2f : 0f), X1 - X0 + 3f, height + 3f);
                using (var b = new SolidBrush(WithAlpha(left, 0.2f * dim))) _g.FillRectangle(b, X0, top, Mid - X0, height);
                using (var b = new SolidBrush(WithAlpha(right, 0.2f * dim))) _g.FillRectangle(b, Mid, top, X1 - Mid, height);
                if (marks)
                {
                    var step = Range / 4f;
                    for (var i = -4; i <= 4; i++)
                    {
                        if (i == 0) continue;
                        var x = X(i * step);
                        Stroke(x, s.Y, x, s.Y + 3.5f, WithAlpha(_scale, 0.55f * dim), 1.2f);
                    }
                }
            }

            private void FillLit(Side s, float top, float height)
            {
                var shown = Math.Max(-Range, Math.Min(Range, s.Gap!.Delta));
                var head = X(shown);
                var from = Math.Min(Mid, head);
                var width = Math.Abs(head - Mid);
                if (width > 0.5f)
                {
                    var area = new RectangleF(from, top, width, height);
                    if (_d.glow > 0.01f)
                        using (var b = new SolidBrush(WithAlpha(s.Colour, 0.16f * _d.glow)))
                            _g.FillRectangle(b, area.X - 3f * _d.glow, area.Y - 4f * _d.glow, area.Width + 6f * _d.glow, area.Height + 8f * _d.glow);
                    float startAlpha, endAlpha = 1f;
                    switch (_d.Light)
                    {
                        case DeltaLight.Even: startAlpha = 1f; break;
                        case DeltaLight.Tip: startAlpha = 0f; break;
                        default: startAlpha = 0.25f; break;
                    }
                    var zeroSide = head > Mid ? area.Left : area.Right;
                    var headSide = head > Mid ? area.Right : area.Left;
                    using (var b = new LinearGradientBrush(new PointF(zeroSide - (head > Mid ? 0.5f : -0.5f), 0f), new PointF(headSide, 0f),
                                                           WithAlpha(s.Colour, startAlpha), WithAlpha(s.Colour, endAlpha)))
                    {
                        if (_d.Light == DeltaLight.Tip)
                        {
                            var blend = new Blend { Factors = new[] { 0f, 0f, 1f }, Positions = new[] { 0f, 0.7f, 1f } };
                            b.Blend = blend;
                        }
                        _g.FillRectangle(b, area);
                    }
                }
                // The marker at the exact place, as on the ruler.
                Glow(head, top - 4f, head, s.Y + 3f, s.Colour, 2.2f, 1f);
                Line(head, top - 4f, head, s.Y + 3f, s.Colour, 2.2f);
                if (Math.Abs(s.Gap.Delta) > Range) Chevrons(Math.Sign(s.Gap.Delta), top + height / 2f, s.Colour);
            }

            /// <summary>The small double arrow that blinks past the end of the scale.</summary>
            private void Chevrons(int side, float cy, Color colour)
            {
                var pulse = 0.35f + 0.65f * (float)Math.Abs(Math.Sin(_time * 5.0));
                var x = side < 0 ? X0 - 10f : X1 + 10f;
                for (var k = 0; k < 2; k++)
                {
                    var ax = x + side * 6f * k;
                    Line(ax, cy - 4.5f, ax + side * 4.5f, cy, WithAlpha(colour, pulse), 1.8f);
                    Line(ax + side * 4.5f, cy, ax, cy + 4.5f, WithAlpha(colour, pulse), 1.8f);
                }
            }

            // ---- Lines, with the soft shadow or the dark outline ----

            private void Line(float x1, float y1, float x2, float y2, Color colour, float width, bool outlined = true)
            {
                if (colour.A == 0 || width <= 0f) return;
                if (outlined)
                {
                    switch (_outline)
                    {
                        case DeltaOutline.Soft:
                            Stroke(x1, y1 + 1.2f, x2, y2 + 1.2f, Color.FromArgb(Math.Min(110, (int)(colour.A * 0.5f)), 0, 0, 0), width + 0.8f);
                            break;
                        case DeltaOutline.Thin:
                            Stroke(x1, y1, x2, y2, Color.FromArgb(Math.Min(95, (int)(colour.A * 0.45f)), 0, 0, 0), width + 2f);
                            break;
                        case DeltaOutline.Strong:
                            Stroke(x1, y1, x2, y2, Color.FromArgb(Math.Min(140, (int)(colour.A * 0.65f)), 0, 0, 0), width + 3f);
                            break;
                    }
                }
                Stroke(x1, y1, x2, y2, colour, width);
            }

            private void Stroke(float x1, float y1, float x2, float y2, Color colour, float width)
            {
                using (var pen = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    _g.DrawLine(pen, x1, y1, x2, y2);
            }

            /// <summary>Wide, faint strokes under a lit line: the neon glow.</summary>
            private void Glow(float x1, float y1, float x2, float y2, Color colour, float width, float strength)
            {
                if (_d.glow <= 0.01f || strength <= 0.01f) return;
                Stroke(x1, y1, x2, y2, WithAlpha(colour, 0.08f * strength), width + 9f * _d.glow);
                Stroke(x1, y1, x2, y2, WithAlpha(colour, 0.18f * strength), width + 4f * _d.glow);
            }

            // ---- The ruler ----

            /// <summary>The seconds, written in the band between the two rows of ticks.</summary>
            private void Marks(float band)
            {
                var step = Range >= 5f ? 1f : Range / 4f;
                var count = (int)Math.Round(Range / step);
                for (var i = -count; i <= count; i++)
                {
                    var v = i * step;
                    var colour = i == 0 ? WithAlpha(_text, 0.95f) : WithAlpha(_text, 0.72f);
                    Text(DeltaText.Mark(v, T.Culture), _labels, 10.5f, X(v), band + 3.8f, Align.Centre, colour, 0.02f);
                }
            }

            private void Ticks(Side s)
            {
                var dim = s.Gap == null ? 0.45f : 1f;
                var step = Range / 20f;
                for (var i = -20; i <= 20; i++)
                {
                    var x = X(i * step);
                    if (i == 0)
                    {
                        Line(x, s.Y, x, s.Y + s.Dir * 16f, WithAlpha(_text, 0.92f * dim), 1.8f);
                        continue;
                    }
                    var kind = i % 10 == 0 ? 2 : i % 5 == 0 ? 1 : 0;
                    var colour = _scale;
                    // A hint of the faster colour on the left and the slower on the right, as in the owner's reference.
                    if (_d.tintScale) colour = Lerp(_scale, i < 0 ? _faster : _slower, 0.35f + 0.25f * Math.Abs(i) / 20f);
                    Line(x, s.Y, x, s.Y + s.Dir * Lengths[kind], WithAlpha(colour, (kind == 0 ? 0.42f : 0.6f) * dim), Widths[kind]);
                }
            }

            private void Lit(Side s)
            {
                if (s.Gap == null) return;
                var delta = s.Gap.Delta;
                var shown = Math.Max(-Range, Math.Min(Range, delta));
                var head = X(shown);
                var colour = s.Colour;
                var step = Range / 20f;

                if (!DeltaText.IsZero(delta, _d.decimals))
                {
                    var lit = new List<(float x, float end, float width, float alpha)>();
                    for (var i = 1; i <= 20; i++)
                    {
                        var v = i * step * Math.Sign(shown);
                        if (Math.Abs(v) > Math.Abs(shown) + 1e-4f) break;
                        var kind = i % 10 == 0 ? 2 : i % 5 == 0 ? 1 : 0;
                        var gap = Math.Abs(shown) - Math.Abs(v);
                        var share = Math.Abs(v) / Math.Abs(shown);
                        float alpha;
                        switch (_d.Light)
                        {
                            case DeltaLight.Even:
                                alpha = 1f;
                                break;
                            case DeltaLight.Tip:
                                alpha = gap <= step * 3.5f ? 1f - gap / (step * 4.5f) : 0f;
                                break;
                            default:
                                alpha = 0.2f + 0.8f * (float)Math.Pow(share, 1.5);
                                break;
                        }
                        if (alpha > 0.02f) lit.Add((X(v), s.Y + s.Dir * Lengths[kind], Widths[kind] + 0.5f, alpha));
                    }
                    foreach (var t in lit) Glow(t.x, s.Y, t.x, t.end, colour, t.width, t.alpha);
                    foreach (var t in lit) Line(t.x, s.Y, t.x, t.end, WithAlpha(colour, t.alpha), t.width, outlined: false);
                }

                // The marker at the exact place: a thin I-beam, its cap away from the band.
                var from = s.Y + s.Dir * -2f;
                var to = s.Y + s.Dir * 18f;
                Glow(head, from, head, to, colour, 2.2f, 1f);
                Line(head, from, head, to, colour, 2.2f);
                Line(head - 4.5f, to, head + 4.5f, to, colour, 2f);

                // Past the end of the scale: a small double arrow blinks outside it.
                if (Math.Abs(delta) > Range) Chevrons(Math.Sign(delta), s.Y + s.Dir * 7f, colour);
            }

            // ---- Numbers and names ----

            private void Number(Side s, float size, float baseline)
            {
                var text = DeltaText.Gap(s.Gap?.Delta, _d.decimals, T.Culture);
                var width = Advance(text, _numbers, size, 0f);
                var tag = _d.Number == DeltaNumber.Tag;
                var pad = tag ? 8f : 0f;
                var head = s.Gap == null ? Mid : X(Math.Max(-Range, Math.Min(Range, s.Gap.Delta)));
                var x = Math.Max(8f + width / 2f + pad, Math.Min(_w - 8f - width / 2f - pad, head));
                if (tag)
                {
                    var cap = size * 0.72f;
                    var box = new RectangleF(x - width / 2f - pad, baseline - cap - 5f, width + pad * 2f, cap + 10f);
                    using (var fill = new SolidBrush(Color.FromArgb(190, 13, 15, 16))) _g.FillRectangle(fill, box);
                    using (var bar = new SolidBrush(s.Colour)) _g.FillRectangle(bar, box.X, box.Y, 2f, box.Height);
                }
                Text(text, _numbers, size, x, baseline, Align.Centre, s.Colour, 0f, glow: !tag && s.Gap != null, outlined: !tag);
            }

            /// <summary>The bottom row: the session best's name and time on the left, the upper reference's on the right, the estimated lap in the middle.</summary>
            private void Bottom(float labelLine, float valueLine)
            {
                var label = WithAlpha(_text, 0.86f);
                if (_d.showNames && Still)
                {
                    var left = X0 - 6f;
                    Marker(left + 3f, labelLine, down: _d.Model == DeltaModel.Ruler);
                    Text(T.Get("deltabar.ref.Session"), _labels, 10.5f, left + 12f, labelLine, Align.Left, label, 0.12f);
                    Value(_r.Session, left + 12f, valueLine, Align.Left);
                    if (_d.HasTop)
                    {
                        var right = X1 + 6f;
                        var name = TopName();
                        // Marker and Fill show the upper reference as a triangle over the bar, not as ticks up.
                        var asTriangle = _d.Model == DeltaModel.Marker || _d.Model == DeltaModel.Fill;
                        if (!asTriangle) Marker(right - 3f, labelLine, down: false);
                        else Triangle(right - 3f, labelLine);
                        Text(name, _labels, 10.5f, right - 12f, labelLine, Align.Right, label, 0.12f);
                        Value(_r.Top, right - 12f, valueLine, Align.Right);
                    }
                }
                if (_d.showEstimate)
                {
                    var title = T.Get(_r.EstimateIsLap ? "deltabar.estimate" : "deltabar.estimateFinish");
                    if (_r.EstimateFrom.HasValue)
                    {
                        // Between the names, the estimate's source goes only where it fits: a long one ("your best
                        // with any car of the class", in either language) would run into the upper reference's
                        // name, which already says what the estimate comes from.
                        var full = title + "  ·  " + T.Get("deltabar.from." + _r.EstimateFrom.Value);
                        if (!_d.showNames || FitsBetweenNames(full)) title = full;
                    }
                    if (Still) Text(title, _labels, 10.5f, Mid, labelLine, Align.Centre, label, 0.12f);
                    if (Moving) Text(_r.Estimate.HasValue ? DeltaText.LapTime(_r.Estimate.Value) : "—", _numbers, 19f, Mid, valueLine + 1f, Align.Centre, _accent, 0f);
                }
            }

            /// <summary>A title centred on the bar clears the bottom row's names (as <see cref="Bottom"/> places them) by a small gap.</summary>
            private bool FitsBetweenNames(string title)
            {
                const float gap = 14f;
                var leftEnd = X0 + 6f + Advance(T.Get("deltabar.ref.Session"), _labels, 10.5f, 0.12f);
                var rightStart = _d.HasTop ? X1 - 6f - Advance(TopName(), _labels, 10.5f, 0.12f) : X1;
                var half = Advance(title, _labels, 10.5f, 0.12f) / 2f;
                return Mid - half >= leftEnd + gap && Mid + half <= rightStart - gap;
            }

            /// <summary>A reference's lap time under its name, or that it has no lap yet.</summary>
            private void Value(RefGap? gap, float x, float baseline, Align align)
            {
                if (gap == null) Text(T.Get("deltabar.none"), _labels, 10f, x, baseline, align, WithAlpha(_text, 0.55f), 0.12f);
                else Text(DeltaText.LapTime(gap.Time), _numbers, 14f, x, baseline, align, _accent, 0f);
            }

            /// <summary>A tiny triangle beside the upper reference's name, like its marker over the bar.</summary>
            private void Triangle(float x, float baseline)
            {
                var colour = WithAlpha(_text, 0.7f);
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(new[] { new PointF(x - 3.5f, baseline - 8f), new PointF(x + 3.5f, baseline - 8f), new PointF(x, baseline - 1f) });
                    using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                }
            }

            /// <summary>A tiny I-beam beside a name, its cap like that row's marker: which number is which.</summary>
            private void Marker(float x, float baseline, bool down)
            {
                var colour = WithAlpha(_text, 0.7f);
                var top = baseline - 8f;
                Line(x, top, x, baseline, colour, 1.4f);
                var capY = down ? baseline : top;
                Line(x - 2.5f, capY, x + 2.5f, capY, colour, 1.4f);
            }

            private enum Align { Left, Centre, Right }

            /// <summary>Text as outlines, with a little letter spacing for the small names (as in the reference).</summary>
            private void Text(string text, FontFamily family, float size, float x, float baseline, Align align, Color colour, float tracking,
                              bool glow = false, bool outlined = true)
            {
                // The small names and the ruler's seconds (10 to 10.5 units; the numbers are 14 and up), on a bar too small to read them.
                if (_small && size < 12f) return;
                using (var path = TextPath(text, family, size, tracking, out var width))
                {
                    var left = align == Align.Left ? x : align == Align.Right ? x - width : x - width / 2f;
                    using (var move = new Matrix(1f, 0f, 0f, 1f, left, baseline)) path.Transform(move);
                    if (glow && _d.glow > 0.01f)
                    {
                        foreach (var (spread, alpha) in new[] { (9f, 0.08f), (4.5f, 0.16f) })
                            using (var pen = new Pen(WithAlpha(colour, alpha), spread * _d.glow) { LineJoin = LineJoin.Round })
                                _g.DrawPath(pen, path);
                    }
                    if (outlined) Shadow(path, size);
                    using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                }
            }

            private void Shadow(GraphicsPath path, float size)
            {
                switch (_outline)
                {
                    case DeltaOutline.Soft:
                        using (var shadow = (GraphicsPath)path.Clone())
                        {
                            using (var move = new Matrix(1f, 0f, 0f, 1f, 0.6f, 1.2f)) shadow.Transform(move);
                            // Small names get a little more, or they fade into a white cloud.
                            var small = size < 16f;
                            using (var b = new SolidBrush(Color.FromArgb(small ? 160 : 120, 0, 0, 0))) _g.FillPath(b, shadow);
                            using (var pen = new Pen(Color.FromArgb(small ? 80 : 45, 0, 0, 0), small ? 2.6f : 2.2f) { LineJoin = LineJoin.Round }) _g.DrawPath(pen, path);
                        }
                        break;
                    case DeltaOutline.Thin:
                    case DeltaOutline.Strong:
                        var strong = _outline == DeltaOutline.Strong;
                        var width = (strong ? 4.6f : 3f) * (size < 16f ? 0.6f : 1f);
                        using (var pen = new Pen(Color.FromArgb(strong ? 200 : 150, 0, 0, 0), width) { LineJoin = LineJoin.Round }) _g.DrawPath(pen, path);
                        break;
                }
            }

            private float Advance(string text, FontFamily family, float size, float tracking) => Shape(text, family, size, tracking).width;

            /// <summary>The text's outline from (0, baseline 0), and its advance width.</summary>
            private GraphicsPath TextPath(string text, FontFamily family, float size, float tracking, out float width)
            {
                var known = Shape(text, family, size, tracking);
                width = known.width;
                return (GraphicsPath)known.path.Clone();
            }

            /// <summary>A text's outline and width from the cache, made the first time.</summary>
            private (GraphicsPath path, float width) Shape(string text, FontFamily family, float size, float tracking)
            {
                var key = family.Name + "|" + size + "|" + tracking + "|" + text;
                if (Shapes.TryGetValue(key, out var known)) return known;
                var ascent = size * family.GetCellAscent(FontStyle.Regular) / family.GetEmHeight(FontStyle.Regular);
                var path = new GraphicsPath();
                var font = FontOf(family, size);
                var format = StringFormat.GenericTypographic;
                float width;
                if (tracking <= 0f)
                {
                    path.AddString(text, family, (int)FontStyle.Regular, size, new PointF(0f, -ascent), format);
                    width = _g.MeasureString(text, font, PointF.Empty, format).Width;
                }
                else
                {
                    var x = 0f;
                    var gap = tracking * size;
                    foreach (var ch in text)
                    {
                        var s = ch.ToString();
                        path.AddString(s, family, (int)FontStyle.Regular, size, new PointF(x, -ascent), format);
                        x += (ch == ' ' ? size * 0.28f : _g.MeasureString(s, font, PointF.Empty, format).Width) + gap;
                    }
                    width = Math.Max(0f, x - gap);
                }
                // The gaps change at every picture: the cache starts again before it grows big.
                if (Shapes.Count > 600)
                {
                    foreach (var old in Shapes.Values) old.path.Dispose();
                    Shapes.Clear();
                }
                Shapes[key] = (path, width);
                return (path, width);
            }
        }
    }
}
