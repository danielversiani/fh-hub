using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The drift angle box (the owner, 2026-12-11: one look like the delta bar's ruler, one simpler and
    /// minimal), from <see cref="Frame.Drift"/>. The Ruler (the default) is the delta bar's look A turned to
    /// degrees: thin ticks in two mirrored rows with the degrees written between them, lit from 0 to the
    /// angle and capped by an I-beam, the drift's peak flagged on the side away from the number, and a big
    /// readout under the ruler (the owner, 2026-12-11), over it, on either side, or none. The Minimal look
    /// is a big number in a thin bowl that fills toward the side of the slide, and fades out, box and all,
    /// when the drift ends. Both take the number's size and side arrow options. Positive angles (the nose
    /// right of the way the car goes) are drawn to the right. Numbers are Bahnschrift outlines with every
    /// figure as wide as the widest (no jitter).
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The drift angle box, in the look chosen (<see cref="BoxOptions.DriftLook"/>), over the shared background.</summary>
        private static void Drift(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            if (Options.DriftLook == DriftLook.Minimal) DriftMinimal(g, r, f.Drift, style);
            else DriftRuler(g, r, f.Drift);
        }

        /// <summary>The ruler's scale (± degrees): the option, one of <see cref="BoxOptions.DriftRangeChoices"/>.</summary>
        private static float DriftRange => Array.IndexOf(BoxOptions.DriftRangeChoices, Options.driftRange) >= 0 ? Options.driftRange : 60f;

        /// <summary>An angle's colour: muted under the threshold, lime up to 75% of the range, amber beyond, red near its end.</summary>
        private static Color DriftColour(float angle, float threshold, float range)
        {
            var a = Math.Abs(angle);
            if (a < threshold) return Muted;
            // In a card the good zone is the quiet light: a colour there means attention (2026-12-19).
            if (a <= range * 0.75f) return _cards ? CardText : Accent;
            if (a <= range * 0.92f) return Warn;
            return Bad;
        }

        /// <summary>The scale's degrees: Bahnschrift SemiLight, as the delta bar writes its seconds.</summary>
        private static Face DriftScaleFace
        {
            get
            {
                if (_cards) return DisplayFace;
                lock (FacesLock) return _driftScaleFace ??= new Face(FamilyOr("Bahnschrift SemiLight"), FontStyle.Regular, 0f);
            }
        }

        private static Face? _driftScaleFace;

        private static float DriftClamp(float v, float least, float most) => v < least ? least : v > most ? most : v;

        private static Color DriftAlpha(Color c, float alpha) => Color.FromArgb((int)Math.Round(DriftClamp(alpha, 0f, 1f) * c.A), c.R, c.G, c.B);

        private static Color DriftMix(Color a, Color b, float t) =>
            Color.FromArgb(a.A, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        /// <summary>A whole number of degrees, without its sign (the side is drawn, not written).</summary>
        private static string DriftDegrees(float v) => ((int)Math.Round(Math.Abs(v), MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Text as kept outlines (<see cref="Figures"/>). Over a light or missing box it first gets a faint
        /// dark halo, and a soft drop shadow, as the delta bar's numbers do, so it reads over a bright sky.
        /// </summary>
        private static float DriftFigures(Graphics g, Face face, string text, float cap, Color colour, float x, float bottom, bool right = false)
        {
            // The player's own shadow (2026-12-15) in place of the halo and the drop.
            if (!_shadow || _ink?.OwnShadow == true) return Figures(g, face, text, cap, colour, x, bottom, right);
            // The halo: the same outlines widened. Its shadow is given (and all but clear) so Figures adds none of its own.
            var halo = Math.Max(1f, cap * 0.1f);
            Figures(g, face, text, cap + halo, Color.FromArgb(Math.Min(70, colour.A / 3), 0, 0, 0), x, bottom + halo / 2f, right, weight: halo,
                    shadow: Color.FromArgb(1, 0, 0, 0));
            return Figures(g, face, text, cap, colour, x, bottom, right, shadow: Color.FromArgb(Math.Min(130, colour.A / 2), 0, 0, 0),
                           shadowOffset: Math.Max(1f, cap * 0.045f));
        }

        /// <summary>A line; over a light or missing box, over a soft dark copy a little lower first (the delta bar's soft shadow).</summary>
        private static void DriftStroke(Graphics g, Pen pen, float x1, float y1, float x2, float y2, float drop)
        {
            if (_shadow && drop > 0f)
            {
                var colour = pen.Color;
                var width = pen.Width;
                pen.Color = Color.FromArgb(Math.Min(120, colour.A * 7 / 10), 0, 0, 0);
                pen.Width = width + drop * 0.7f;
                g.DrawLine(pen, x1 + drop * 0.4f, y1 + drop, x2 + drop * 0.4f, y2 + drop);
                pen.Color = colour;
                pen.Width = width;
            }
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        /// <summary>A filled shape; over a light or missing box, a dark copy a little down and right first.</summary>
        private static void DriftShape(Graphics g, Brush brush, PointF[] points, float drop)
        {
            if (_shadow)
            {
                var shadow = new PointF[points.Length];
                for (var i = 0; i < points.Length; i++) shadow[i] = new PointF(points[i].X + drop, points[i].Y + drop);
                using (var dark = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillPolygon(dark, shadow);
            }
            g.FillPolygon(brush, points);
        }

        // ---- The ruler ----

        /// <summary>The drift's number size, a share of its natural size for its place (<see cref="BoxOptions.driftReadoutSize"/>).</summary>
        private static float DriftNumberScale =>
            Math.Max(BoxOptions.MinDriftReadoutSize, Math.Min(BoxOptions.MaxDriftReadoutSize, Options.driftReadoutSize)) / 100f;

        /// <summary>The number's widest room at a figures' height: two figures (each as wide as the widest) and the "°".</summary>
        private static float DriftNumberWidth(float cap) =>
            OutlineWidth(DriftFace, "88", cap, 0f, true, 1f) + OutlineWidth(DriftFace, "°", cap, 0f, false, 1f);

        /// <summary>The number's typeface to measure with: in a card the dots' (2026-12-19), wider than the one its small sizes take.</summary>
        private static Face DriftFace => BigFace(100f);

        /// <summary>Where the ruler's parts sit in a box of a given size (all from its height and width, and where the number goes).</summary>
        private sealed class DriftRulerLayout
        {
            public float Range, Threshold;
            /// <summary>
            /// The ruler's own height, as a box with only the ruler would have it: its strokes, glow and flag
            /// are in proportion to it (about the box's height when the number is on a side or hidden).
            /// </summary>
            public float H;
            /// <summary>The readout: whether there is one, centred under or over the ruler, and with the side arrow.</summary>
            public bool HasNumber, Centred, Arrow;
            /// <summary>
            /// Its figures' height and their bottom; on a side, where the "°" ends (the digits are
            /// right-aligned so it never moves); under or over the ruler, the middle the digits are centred on
            /// (the "°" hangs to the right, as in the minimal look).
            /// </summary>
            public float Cap, Bottom, NumberRight, Centre, Triangle, TriangleGap;
            /// <summary>The ruler's ends (±range), the area it may use, and its rows.</summary>
            public float X0, X1, Left, Right;
            /// <summary>Where the upper ticks start (they go up) and the lower ones (they go down); the longest tick.</summary>
            public float Upper, Lower, Row, Over, PeakBand;
            /// <summary>The peak's flag under the lower row, pointing up (the number over the ruler); else over the upper row.</summary>
            public bool PeakBelow;
            public float Thin, Thick, Zero, LabelCap;

            public float X(float degrees) => (X0 + X1) / 2f + DriftClamp(degrees / Range, -1f, 1f) * (X1 - X0) / 2f;
            public float Length(int degrees) => degrees == 0 ? Row : degrees % 15 == 0 ? Row * 0.84f : Row * 0.52f;
            public bool HasRuler => X1 - X0 >= 30f;
        }

        /// <summary>
        /// The layout for the number's place (<see cref="DriftReadoutPlace"/>) and size (a share of its
        /// natural size). On a side, the number is 0.42 of the box's height and the ruler takes the rest
        /// of the width; under or over, the ruler takes the whole width and the number a band of the height
        /// (0.34 of it, and a quarter of the figures' height between the two). A size that does not fit is
        /// made smaller, never clipped: on a side, the number stays inside the height and leaves the ruler
        /// half the width; under or over, it leaves the ruler 0.3 of the height, and never under 40 px
        /// (up to 0.6 of a thin box's height) so its degrees stay readable, and fits the width with its
        /// arrows. So a thin box (the first default was 0.07 of the screen high) gets a smaller number,
        /// and under or over, the biggest sizes need a taller box (the default one takes about 140% on a
        /// 1080p screen and 165% on a 1440p one).
        /// </summary>
        private static DriftRulerLayout DriftRulerOf(Rectangle r, float range, float threshold, bool peak, DriftReadoutPlace place, float scale, bool arrow)
        {
            var h = (float)r.Height;
            var w = (float)r.Width;
            var l = new DriftRulerLayout
            {
                Range = range,
                Threshold = threshold,
                HasNumber = place != DriftReadoutPlace.Hidden,
                Centred = place == DriftReadoutPlace.Below || place == DriftReadoutPlace.Above,
                PeakBelow = place == DriftReadoutPlace.Above,
                Arrow = arrow,
            };
            var padX = DriftClamp(h * 0.2f, 5f, 22f);
            var padY = DriftClamp(h * 0.09f, 2f, 10f);
            var avail = h - padY * 2f;
            // Per pixel of the figures' height: the number's width, and the arrows' (triangle and gap) on each side.
            var perCap = DriftNumberWidth(100f) / 100f;
            var arrows = arrow ? 2f * (0.36f + 0.15f) : 0f;
            var top = r.Top + padY;
            var height = avail;
            l.Left = r.Left + padX * 0.6f;
            l.Right = r.Right - padX * 0.6f;
            switch (place)
            {
                case DriftReadoutPlace.Left:
                case DriftReadoutPlace.Right:
                {
                    // "◀ 34° ▶" in the middle of the height, the ruler beside it.
                    var cap = Math.Min(h * 0.42f * scale, avail);
                    cap = Math.Min(cap, (w * 0.5f - padX * 2f) / (perCap + arrows));
                    l.Cap = Math.Max(1f, cap);
                    l.Bottom = r.Top + (h + l.Cap) / 2f;
                    l.Triangle = l.Cap * 0.36f;
                    l.TriangleGap = l.Cap * 0.15f;
                    var side = arrow ? l.Triangle + l.TriangleGap : 0f;
                    var number = DriftNumberWidth(l.Cap);
                    if (place == DriftReadoutPlace.Left)
                    {
                        l.NumberRight = r.Left + padX + side + number;
                        l.Left = l.NumberRight + side + padX;
                    }
                    else
                    {
                        l.NumberRight = r.Right - padX - side;
                        l.Right = l.NumberRight - number - side - padX;
                    }
                    break;
                }
                case DriftReadoutPlace.Below:
                case DriftReadoutPlace.Above:
                {
                    // The number centred under (or over) the ruler's 0, the ruler the whole width. At 100% the
                    // number leaves the ruler about 0.57 of the height; a bigger one takes from it, down to
                    // 0.3 of the height, and never under 40 px (up to 0.6 of a thin box's height), so its
                    // degrees can still be read: a number that would leave it less is made smaller.
                    const float gap = 0.25f;
                    var ruler = Math.Max(avail * 0.3f, Math.Min(avail * 0.6f, 40f));
                    var cap = avail * 0.34f * scale;
                    cap = Math.Min(cap, (avail - ruler) / (1f + gap));
                    // Centred by its digits, the "°" hangs out on the right: room for it on both sides.
                    var degree = OutlineWidth(DriftFace, "°", 100f, 0f, false, 1f) / 100f;
                    cap = Math.Min(cap, (w - padX * 2f) / (perCap + degree + arrows));
                    l.Cap = Math.Max(1f, cap);
                    l.Triangle = l.Cap * 0.36f;
                    l.TriangleGap = l.Cap * 0.15f;
                    l.Centre = r.Left + w / 2f;
                    var band = l.Cap * (1f + gap);
                    height = avail - band;
                    if (place == DriftReadoutPlace.Below) l.Bottom = r.Bottom - padY;
                    else
                    {
                        l.Bottom = r.Top + padY + l.Cap;
                        top += band;
                    }
                    break;
                }
            }

            // A tall box with a short ruler (the number on a side, or none) would make its ticks longer than
            // they are apart, like a comb: the rows keep the first layout's shape at most (a tick row as long
            // as the 5° between two ticks) and the ruler, with the number when it is under or over it, sits
            // in the middle of the height.
            var most = (l.Right - l.Left) / (2f * range / 5f + 3f) / (0.257f * (peak ? 0.78f : 1f));
            if (height > most)
            {
                var spare = height - most;
                top += spare / 2f;
                height = most;
                if (place == DriftReadoutPlace.Below) l.Bottom -= spare / 2f;
                else if (place == DriftReadoutPlace.Above) l.Bottom += spare / 2f;
            }

            // The ruler: a band for the peak's flag (none without it: the rows then sit in the middle), then
            // the upper ticks, the degrees and the lower ticks; with the number over the ruler, the flag's
            // band goes under the rows, so it never stands against the number.
            l.H = height / 0.82f;
            l.PeakBand = peak ? height * 0.22f : 0f;
            l.Row = (height - l.PeakBand) * 0.257f;
            l.Over = l.Row * 0.24f;
            var labels = height - l.PeakBand - 2f * (l.Row + l.Over);
            l.Upper = top + (l.PeakBelow ? 0f : l.PeakBand) + l.Over + l.Row;
            l.Lower = l.Upper + labels;
            l.LabelCap = labels * 0.5f;
            l.Thin = Math.Max(1f, l.H * 0.016f);
            l.Thick = Math.Max(1.25f, l.H * 0.022f);
            l.Zero = Math.Max(1.5f, l.H * 0.027f);

            // Its ends sit in from the area by half the end's number, or the room for the arrows past the end.
            var endLabel = l.LabelCap >= 5f ? OutlineWidth(DriftScaleFace, ((int)range).ToString(CultureInfo.InvariantCulture), l.LabelCap, 0f, true, 1f) / 2f : 0f;
            var inset = Math.Max(endLabel + 1f, l.Row * 1.5f);
            l.X0 = l.Left + inset;
            l.X1 = l.Right - inset;
            return l;
        }

        /// <summary>
        /// The ruler, like the delta bar's look A: thin ticks every 5° (longer every 15°) in two mirrored
        /// rows with the degrees written between them, and the readout ("34°", a small triangle on the side
        /// of the slide, coloured by zone) under the ruler, over it, on either side, or none
        /// (<see cref="BoxOptions.DriftReadout"/>). The ticks from 0 to the angle light up, brighter toward
        /// the angle, in its zone's colour, with a faint glow; an I-beam caps each row at the angle, and
        /// double arrows show past the end of the scale. The drift's peak is a small flag over the rows
        /// (under them when the number is over the ruler), with its value beside it. The scale is kept as a
        /// picture until its size or options change.
        /// </summary>
        private static void DriftRuler(Graphics g, Rectangle r, DriftReading d)
        {
            if (r.Height < 8 || r.Width < 40) return;
            if (_cards && r.Height >= 70 && r.Width >= 120)
            {
                // The card's numbered label, the ruler in the rest (2026-12-19).
                CardLabel(g, r);
                var under = (int)(CardLabelBase(r) + CardLabelSize(r) * 0.2f);
                r = new Rectangle(r.Left, under, r.Width, r.Bottom - under);
            }
            var place = Options.DriftReadout;
            var scale = DriftNumberScale;
            var l = DriftRulerOf(r, DriftRange, d.Threshold, Options.driftPeak, place, scale, Options.driftArrow);
            var valid = d.Valid;
            var colour = valid ? DriftColour(d.Angle, l.Threshold, l.Range) : Muted;

            if (l.HasRuler)
            {
                var key = l.Range.ToString(CultureInfo.InvariantCulture) + "|" + l.Threshold.ToString(CultureInfo.InvariantCulture) + "|" + Options.driftPeak + "|" + _shadow
                          + "|" + ((int)place).ToString(CultureInfo.InvariantCulture) + "|" + scale.ToString(CultureInfo.InvariantCulture) + "|" + Options.driftArrow;
                DrawKept(g, "drift-ruler", r, key, kg => DriftScale(kg, l));
                if (valid && Math.Abs(d.Angle) >= 0.5f) DriftLit(g, l, d.Angle, colour, l.H);
                if (Options.driftPeak && d.Peak > 0f && d.PeakSide != 0) DriftPeak(g, l, d.Peak * d.PeakSide, l.H);
            }
            if (l.HasNumber) DriftReadout(g, l, d, colour);
        }

        /// <summary>
        /// The readout: the size of the angle, in its zone's colour (white under the threshold), and the
        /// small triangle on the side of the slide (the option); a dash when the angle means nothing.
        /// </summary>
        private static void DriftReadout(Graphics g, DriftRulerLayout l, DriftReading d, Color colour)
        {
            var face = BigFace(l.Cap);
            if (!d.Valid)
            {
                var dash = OutlineWidth(face, "–", l.Cap, 0f, false, 1f);
                var slot = l.Centred ? l.Centre + dash / 2f : l.NumberRight - OutlineWidth(face, "°", l.Cap, 0f, false, 1f);
                DriftFigures(g, face, "–", l.Cap, Muted, slot - dash, l.Bottom);
                return;
            }
            var size = Math.Abs(d.Angle);
            var digits = DriftDegrees(size);
            var ink = size < l.Threshold ? Text : colour;
            float left, right;
            if (l.Centred)
            {
                // The digits centred on the ruler's 0; the "°" hangs to the right.
                var own = OutlineWidth(face, digits, l.Cap, 0f, true, 1f);
                left = l.Centre - own / 2f;
                right = left + DriftFigures(g, face, digits + "°", l.Cap, ink, left, l.Bottom);
            }
            else
            {
                right = l.NumberRight;
                left = right - DriftFigures(g, face, digits + "°", l.Cap, ink, right, l.Bottom, right: true);
            }
            if (!l.Arrow || d.Side == 0) return;
            var t = l.Triangle;
            var cy = l.Bottom - l.Cap / 2f;
            var x = d.Side > 0 ? right + l.TriangleGap : left - l.TriangleGap - t * 0.85f;
            var points = d.Side > 0
                ? new[] { new PointF(x, cy - t * 0.62f), new PointF(x + t * 0.85f, cy), new PointF(x, cy + t * 0.62f) }
                : new[] { new PointF(x + t * 0.85f, cy - t * 0.62f), new PointF(x, cy), new PointF(x + t * 0.85f, cy + t * 0.62f) };
            using (var b = new SolidBrush(colour)) DriftShape(g, b, points, Math.Max(1f, l.Cap * 0.05f));
        }

        /// <summary>The ruler's still part: the two rows of ticks, tinted by zone, and the degrees between them.</summary>
        private static void DriftScale(Graphics g, DriftRulerLayout l)
        {
            var range = (int)l.Range;
            var outline = Math.Max(1f, l.Thin * 0.9f);
            using (var pen = new Pen(Color.White, l.Thin) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (var deg = -range; deg <= range; deg += 5)
                {
                    var x = l.X(deg);
                    var length = l.Length(deg);
                    if (deg == 0)
                    {
                        pen.Color = DriftAlpha(Text, 0.9f);
                        pen.Width = l.Zero;
                    }
                    else
                    {
                        var major = deg % 15 == 0;
                        // A hint of each zone's colour, as the delta bar hints its faster and slower sides.
                        var zone = DriftColour(deg, l.Threshold, l.Range);
                        var tint = zone == Muted ? Color.White : DriftMix(Color.White, zone, zone == Accent ? 0.5f : 0.65f);
                        // Over a light or missing box they need more, the shadow under them gives the contrast.
                        pen.Color = DriftAlpha(tint, (major ? 0.58f : 0.38f) * (_shadow ? 1.45f : 1f));
                        pen.Width = major ? l.Thick : l.Thin;
                    }
                    if (_cards)
                    {
                        DriftDots(g, l, x, length, deg == 0 ? CardText : pen.Color);
                        continue;
                    }
                    DriftStroke(g, pen, x, l.Upper, x, l.Upper - length, outline);
                    DriftStroke(g, pen, x, l.Lower, x, l.Lower + length, outline);
                }
            }
            if (l.LabelCap < 5f) return;
            // Every 15° (every 30° on the ±90° scale), centred on their ticks between the rows; further apart
            // when a narrow box leaves no room between them (down to 0 and the ends), none when even that
            // does not fit.
            var face = DriftScaleFace;
            var room = OutlineWidth(face, "88", l.LabelCap, 0f, true, 1f) + l.LabelCap * 0.8f;
            var every = DriftLabelStep(range, range > 60 ? 30 : 15, l.X(1f) - l.X(0f), room);
            if (every == 0) return;
            var bottom = (l.Upper + l.Lower + l.LabelCap) / 2f;
            for (var deg = -range; deg <= range; deg += every)
            {
                var label = Math.Abs(deg).ToString(CultureInfo.InvariantCulture);
                var width = OutlineWidth(face, label, l.LabelCap, 0f, true, 1f);
                DriftFigures(g, face, label, l.LabelCap, DriftAlpha(Text, deg == 0 || _shadow ? 0.94f : 0.68f), l.X(deg) - width / 2f, bottom);
            }
        }

        /// <summary>A tick of the ruler in a card (2026-12-19): dots away from the degrees on both rows, more of them for a longer tick.</summary>
        private static void DriftDots(Graphics g, DriftRulerLayout l, float x, float length, Color colour)
        {
            var dot = Math.Max(1.8f, Math.Min(l.Row * 0.34f, (l.X(5f) - l.X(0f)) * 0.5f));
            var step = dot * 1.3f;
            var count = Math.Max(1, (int)Math.Round(length / step));
            using (var b = new SolidBrush(colour))
                for (var pass = _shadow ? 0 : 1; pass < 2; pass++)
                {
                    b.Color = pass == 0 ? Color.FromArgb(colour.A / 2, 0, 0, 0) : colour;
                    var drop = pass == 0 ? 1f : 0f;
                    for (var i = 0; i < count; i++)
                    {
                        g.FillEllipse(b, x - dot / 2f + drop, l.Upper - i * step - dot + drop, dot, dot);
                        g.FillEllipse(b, x - dot / 2f + drop, l.Lower + i * step + drop, dot, dot);
                    }
                }
        }

        /// <summary>
        /// The degrees between written labels: the first step from <paramref name="least"/> that divides the
        /// range (so the ends get theirs) and leaves <paramref name="room"/> pixels between two labels, at
        /// <paramref name="perDegree"/> pixels a degree; 0 when not even 0 and the ends fit.
        /// </summary>
        internal static int DriftLabelStep(int range, int least, float perDegree, float room)
        {
            foreach (var step in new[] { 15, 30, 45, 60, 90 })
                if (step >= least && step <= range && range % step == 0 && step * perDegree >= room) return step;
            return 0;
        }

        /// <summary>
        /// The angle on the ruler: the ticks from 0 to it lit brighter toward it, an I-beam at the exact place
        /// on each row (both with the delta bar's faint glow), and double arrows outside the end when it is
        /// past the scale.
        /// </summary>
        private static void DriftLit(Graphics g, DriftRulerLayout l, float angle, Color colour, float h)
        {
            var shown = DriftClamp(angle, -l.Range, l.Range);
            var side = Math.Sign(shown);
            var size = Math.Abs(shown);
            var head = l.X(shown);
            var outline = Math.Max(1f, l.Thin * 0.9f);
            var glow = h * 0.045f;

            // The lit ticks: from faint near 0 to full at the angle, as the delta bar's "progressive" light;
            // the brightest with a faint wide stroke under them, the delta bar's glow.
            using (var pen = new Pen(colour, l.Thin) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (var k = 5; k <= size + 1e-3f; k += 5)
                {
                    var deg = k * side;
                    var x = l.X(deg);
                    var length = l.Length(deg);
                    var share = k / Math.Max(5f, size);
                    var alpha = 0.3f + 0.7f * (float)Math.Pow(share, 1.5);
                    var width = (deg % 15 == 0 ? l.Thick : l.Thin) + 0.5f;
                    if (_cards)
                    {
                        DriftDots(g, l, x, length, DriftAlpha(colour, 0.45f + 0.55f * share));
                        continue;
                    }
                    if (alpha >= 0.75f)
                    {
                        pen.Color = DriftAlpha(colour, 0.14f * alpha);
                        pen.Width = width + glow;
                        g.DrawLine(pen, x, l.Upper, x, l.Upper - length);
                        g.DrawLine(pen, x, l.Lower, x, l.Lower + length);
                    }
                    pen.Color = DriftAlpha(colour, alpha);
                    pen.Width = width;
                    DriftStroke(g, pen, x, l.Upper, x, l.Upper - length, outline);
                    DriftStroke(g, pen, x, l.Lower, x, l.Lower + length, outline);
                }

                // The exact place: an I-beam on each row, its cap away from the degrees, over a soft glow.
                var beam = Math.Max(2f, h * 0.03f);
                var reach = l.Row + l.Over;
                var capHalf = Math.Max(2.5f, l.Row * 0.3f);
                var top = l.Upper - reach;
                var bottom = l.Lower + reach;
                for (var pass = 0; pass < 2 && !_cards; pass++)
                {
                    pen.Color = DriftAlpha(colour, pass == 0 ? 0.07f : 0.16f);
                    pen.Width = beam + h * (pass == 0 ? 0.11f : 0.05f);
                    g.DrawLine(pen, head, l.Upper, head, top);
                    g.DrawLine(pen, head, l.Lower, head, bottom);
                }
                pen.Color = colour;
                pen.Width = beam;
                DriftStroke(g, pen, head, l.Upper + beam * 0.3f, head, top, outline);
                DriftStroke(g, pen, head, l.Lower - beam * 0.3f, head, bottom, outline);
                pen.Width = beam * 0.85f;
                DriftStroke(g, pen, head - capHalf, top, head + capHalf, top, outline);
                DriftStroke(g, pen, head - capHalf, bottom, head + capHalf, bottom, outline);

                // Past the end of the scale: a double arrow outside it on each row.
                if (Math.Abs(angle) <= l.Range) return;
                var arrow = l.Row * 0.32f;
                var start = side > 0 ? l.X1 + capHalf + l.Row * 0.35f : l.X0 - capHalf - l.Row * 0.35f;
                pen.Width = Math.Max(1.4f, beam * 0.7f);
                for (var row = 0; row < 2; row++)
                {
                    var y = row == 0 ? l.Upper - l.Row * 0.5f : l.Lower + l.Row * 0.5f;
                    for (var i = 0; i < 2; i++)
                    {
                        var ax = start + side * arrow * 1.1f * i;
                        DriftStroke(g, pen, ax, y - arrow, ax + side * arrow, y, outline);
                        DriftStroke(g, pen, ax + side * arrow, y, ax, y + arrow, outline);
                    }
                }
            }
        }

        /// <summary>
        /// The drift's peak: a small flag over the upper row (under the lower one, pointing up, when the
        /// number is over the ruler), in its zone's colour, its value beside it on the outer side.
        /// </summary>
        private static void DriftPeak(Graphics g, DriftRulerLayout l, float peak, float h)
        {
            var shown = DriftClamp(peak, -l.Range, l.Range);
            var x = l.X(shown);
            var colour = DriftColour(peak, l.Threshold, l.Range);
            var edge = Math.Max(1f, h * 0.012f);
            var down = l.PeakBelow ? -1f : 1f;
            var tip = l.PeakBelow ? l.Lower + l.Row + l.Over + edge : l.Upper - l.Row - l.Over - edge;
            var th = l.PeakBand * 0.52f;
            var tw = th * 1.25f;
            using (var b = new SolidBrush(colour))
                DriftShape(g, b, new[] { new PointF(x - tw / 2f, tip - th * down), new PointF(x + tw / 2f, tip - th * down), new PointF(x, tip) }, edge);
            // Its value, in proportion to the flag's band, but at least 5 px while the degrees are written:
            // a thin box gives the band less (the first default's, 0.07 of the screen high, about 4.7 px),
            // and the value still fits in it at that size.
            var cap = Math.Max(l.PeakBand * 0.58f, l.LabelCap >= 5f ? 5f : 0f);
            if (cap < 5f) return;
            var face = DisplayFace;
            var text = DriftDegrees(peak) + "°";
            var width = OutlineWidth(face, text, cap, 0f, true, 1f);
            var gap = tw * 0.35f;
            // On the outer side, unless that runs off the ruler's area; then on the inner side.
            var outward = Math.Sign(peak);
            var left = outward > 0 ? x + tw / 2f + gap : x - tw / 2f - gap - width;
            if (left + width > l.Right || left < l.Left) left = outward > 0 ? x - tw / 2f - gap - width : x + tw / 2f + gap;
            // Its figures stand a little away from the I-beam's cap, so the two never touch.
            var clear = Math.Max(1f, l.PeakBand * 0.1f);
            DriftFigures(g, face, text, cap, Text, left, l.PeakBelow ? tip + clear + cap : tip - clear);
        }

        // ---- The minimal look ----

        /// <summary>
        /// How much of the minimal look shows: all of it while drifting, or when it shows always; after a
        /// drift it stays a moment, then fades out smoothly by the time the box hides
        /// (<see cref="DriftTracker.ShowAfterSeconds"/>).
        /// </summary>
        private static float DriftFade(DriftReading d)
        {
            if (d.Show != DriftShow.Drifting || d.Drifting || d.SinceEnd >= DriftReading.NoDriftYet) return 1f;
            const float hold = 0.35f;
            var t = DriftClamp((d.SinceEnd - hold) / (DriftTracker.ShowAfterSeconds - hold), 0f, 1f);
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The minimal look, no title: a big centred "34°" in a thin bowl that fills from its bottom toward
        /// the side of the slide, a small chevron on that side. When the drift ends it fades out, its box
        /// too: the box drawn behind is cleared and drawn again fainter, and every colour takes the fade's
        /// opacity (no picture in between, so a faded frame costs about what a plain one does).
        /// </summary>
        private static void DriftMinimal(Graphics g, Rectangle r, DriftReading d, BoxStyle style)
        {
            var alpha = DriftFade(d);
            if (alpha < 0.995f)
            {
                var state = g.Save();
                g.SetClip(new Rectangle(0, 0, r.Width, r.Height));
                g.Clear(Color.Transparent);
                g.Restore(state);
                if (alpha <= 0.01f) return;
                DriftFadedBox(g, new RectangleF(0f, 0f, r.Width, r.Height), style, alpha);
            }
            else alpha = 1f;
            DriftMinimalContent(g, r, d, alpha);
        }

        /// <summary>The box behind (<see cref="BoxBackground.Paint"/>) at a share of its opacity: fill, background picture, border and the lime stripe.</summary>
        private static void DriftFadedBox(Graphics g, RectangleF r, BoxStyle style, float alpha)
        {
            var faded = style.Copy();
            faded.stripe = false;
            if (SpeedoColour.TryParse(faded.borderColour, out var border))
                faded.borderColour = SpeedoColour.Text((uint)Math.Round(((border >> 24) & 0xFF) * alpha) << 24 | (border & 0xFFFFFF));
            // The fade apart from the style's opacity: a gradient's kept picture serves every shade (the review of 2026-12-15).
            BoxBackground.Paint(g, r, faded, pictureFade: alpha, fade: alpha);
            if (!style.stripe || style.Fill != BoxFill.Box || style.IsCards) return; // a card has no stripe (the review of 2026-12-19)
            // The stripe as the box draws it, faded with it: 3 px on the left, inside the box's shape.
            var inset = (style.border ? style.borderWidth : 0f) / 2f + 0.5f;
            var inner = RectangleF.Inflate(r, -inset, -inset);
            var state = g.Save();
            using (var shape = Corners(inner, style.corner))
            using (var lime = new SolidBrush(DriftAlpha(Accent, alpha)))
            {
                g.SetClip(shape, CombineMode.Intersect);
                g.FillRectangle(lime, inner.Left, inner.Top, 3f, inner.Height);
            }
            g.Restore(state);
        }

        /// <summary>
        /// A text faded to <paramref name="alpha"/>: drawn from its outlines (as <see cref="Figures"/> draws
        /// them when turned), so the kept glyph pictures are not made again for every shade of the fade.
        /// </summary>
        private static void DriftFadedFigures(Graphics g, Face face, string text, float cap, Color colour, float x, float bottom, float alpha)
        {
            if (alpha >= 0.995f)
            {
                DriftFigures(g, face, text, cap, colour, x, bottom);
                return;
            }
            // The player's text colour and shadow (2026-12-15), as at full strength (Figures through DriftFigures): the fade
            // keeps the look it starts from (the review of the same day).
            colour = InkOf(colour);
            face = Sized(face, cap);
            var em = EmOf(face, cap, 0f);
            var y = bottom - face.Below * em;
            var ink = _ink;
            using (var b = new SolidBrush(colour))
            {
                if (ink != null && ink.OwnShadow)
                {
                    // None: nothing. Hard, and soft too: one sharp copy at the shadow's distance, the soft one's middle (its
                    // passes add up to a hard one's strength there), so a fade draws no blur passes at every shade.
                    if (ink.Shadow != ShadowLook.None)
                    {
                        b.Color = Color.FromArgb((int)Math.Round(ink.ShadowColour.A * colour.A / 255f * DriftClamp(alpha, 0f, 1f)),
                                                 ink.ShadowColour.R, ink.ShadowColour.G, ink.ShadowColour.B);
                        DriftGlyphs(g, face, text, em, 0f, b, x + ink.Distance, y + ink.Distance);
                    }
                }
                else if (_shadow)
                {
                    b.Color = Color.FromArgb((int)(Math.Min(70, colour.A / 3) * alpha), 0, 0, 0);
                    DriftGlyphs(g, face, text, em, Math.Max(1f, cap * 0.1f), b, x, y);
                    var o = Math.Max(1f, cap * 0.045f);
                    b.Color = Color.FromArgb((int)(Math.Min(130, colour.A / 2) * alpha), 0, 0, 0);
                    DriftGlyphs(g, face, text, em, 0f, b, x + o, y + o);
                }
                b.Color = DriftAlpha(colour, alpha);
                DriftGlyphs(g, face, text, em, 0f, b, x, y);
            }
        }

        /// <summary>A text's glyph outlines from its pen position, every figure as wide as the widest (as <see cref="Figures"/> places them).</summary>
        private static void DriftGlyphs(Graphics g, Face face, string text, float em, float weight, Brush brush, float x, float y)
        {
            var at = x;
            foreach (var c in text)
            {
                var own = face.Advance(c);
                var room = c >= '0' && c <= '9' ? face.Figure : own;
                Fill(g, KeptGlyph(face, Sign(c), em, weight, 1f), brush, at + (room - own) * em / 2f, y);
                at += room * em;
            }
        }

        /// <summary>The minimal look's bowl in a card (2026-12-19): round dots, lit from the bottom (0°) toward the side of the slide.</summary>
        private static void DriftBowl(Graphics g, DriftReading d, RectangleF bowl, float dot, float range, Color colour, float alpha)
        {
            var share = d.Valid ? Math.Max(-1f, Math.Min(1f, d.Angle / range)) : 0f;
            float a = bowl.Width / 2f, b2 = bowl.Height / 2f;
            var cx = bowl.Left + a;
            var rim = bowl.Top + b2;
            var apart = dot * 1.8f;
            using (var b = new SolidBrush(colour))
            {
                void At(double turn, int side, float size)
                {
                    var x = cx + side * a * (float)Math.Sin(turn);
                    var y = rim + b2 * (float)Math.Cos(turn);
                    g.FillEllipse(b, x - size / 2f, y - size / 2f, size, size);
                }
                // A walk along the bowl from 0° to its rim, a dot each time it went a dot's room: even, however flat the bowl.
                const int steps = 180;
                var gone = 0f;
                for (var i = 1; i <= steps; i++)
                {
                    var turn = Math.PI / 2 * i / steps;
                    var dx = a * Math.Cos(turn);
                    var dy = b2 * Math.Sin(turn);
                    gone += (float)(Math.Sqrt(dx * dx + dy * dy) * Math.PI / 2 / steps);
                    if (gone < apart) continue;
                    gone -= apart;
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var on = side == Math.Sign(share) && i <= Math.Abs(share) * steps;
                        b.Color = DriftAlpha(on ? colour : CardUnlit, alpha);
                        At(turn, side, dot);
                    }
                }
                b.Color = DriftAlpha(CardText, alpha);
                At(0.0, 1, dot * 1.3f);
            }
        }

        /// <summary>The minimal look's bowl, number and chevron, every colour at <paramref name="alpha"/> of its opacity.</summary>
        private static void DriftMinimalContent(Graphics g, Rectangle r, DriftReading d, float alpha)
        {
            var h = (float)r.Height;
            var w = (float)r.Width;
            if (h < 8f || w < 20f) return;
            var range = DriftRange;
            var valid = d.Valid;
            var colour = valid ? DriftColour(d.Angle, d.Threshold, range) : Muted;
            var face = DriftFace;
            var pad = DriftClamp(h * 0.1f, 3f, 14f);

            // The number's figures, and the bowl under it: its rim level with the number's middle, its
            // bottom a little under the number. The size option scales the number (the bowl's depth follows
            // it), as far as the box allows. In its height: 1.5 times the figures, then the 0° notch under
            // the bowl with its shadow (3.7 strokes, a stroke being at least 1.3 px). In its width, each side
            // of the middle: the number is centred on its digits, so the "°" hangs to the right, and past it
            // the chevron (its gap, its width, its pen and shadow, and room so its tip, level with the rim,
            // stays clear of the bowl's end and of the fill's glow there when the bowl takes the whole width).
            var cap = Math.Min(h * 0.46f, w * 0.17f) * DriftNumberScale;
            cap = Math.Min(cap, Math.Min((h - 2f) / 1.8f, (h - 7f) / 1.5f));
            var degreeShare = OutlineWidth(face, "°", 100f, 0f, false, 1f) / 100f;
            var half = (DriftNumberWidth(100f) / 100f - degreeShare) / 2f + degreeShare + (Options.driftArrow ? 0.26f + (_cards ? 0.34f : 0.22f) + 0.06f + 0.22f : 0f);
            cap = Math.Min(cap, (w - pad * 2f) / 2f / half);
            face = BigFace(cap);
            var digits = OutlineWidth(face, "88", cap, 0f, true, 1f);
            var degree = OutlineWidth(face, "°", cap, 0f, false, 1f);
            var stroke = Math.Max(1.3f, cap * 0.06f);
            var depth = cap;
            var total = cap + depth - cap / 2f + stroke * 3.7f;
            var bottom = r.Top + (h - total) / 2f + cap;
            var cx = r.Left + w / 2f;
            var rim = bottom - cap / 2f;
            var a = Math.Min(w - pad * 2f, Math.Max((digits + degree) * 2.3f, h * 3f)) / 2f;
            var bowl = new RectangleF(cx - a, rim - depth, a * 2f, depth * 2f);
            var outline = Math.Max(1f, stroke * 0.5f);

            if (_cards) DriftBowl(g, d, bowl, stroke * 1.9f, range, colour, alpha);
            else
            using (var pen = new Pen(Color.White, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (_shadow)
                {
                    pen.Color = Color.FromArgb((int)(70 * alpha), 0, 0, 0);
                    pen.Width = stroke + outline * 2f;
                    g.DrawArc(pen, bowl, 0f, 180f);
                    pen.Width = stroke;
                }
                pen.Color = Color.FromArgb((int)((_shadow ? 120 : 60) * alpha), 255, 255, 255);
                g.DrawArc(pen, bowl, 0f, 180f);
                // 0°: a small notch under the bowl's bottom.
                pen.Color = DriftAlpha(Text, 0.6f * alpha);
                DriftStroke(g, pen, cx, rim + depth + stroke * 1.1f, cx, rim + depth + stroke * 2.4f, outline);

                // The fill, from the bottom (0°) toward the side of the slide; a share of the range fills
                // that share of the way along the bowl (by the ellipse's own angle, so it is even).
                if (valid && Math.Abs(d.Angle) >= 0.5f)
                {
                    var share = Math.Min(1f, Math.Abs(d.Angle) / range);
                    var count = Math.Max(3, (int)Math.Ceiling(share * 32f));
                    var points = new PointF[count + 1];
                    for (var i = 0; i <= count; i++)
                    {
                        var t = (90.0 - Math.Sign(d.Angle) * 90.0 * share * i / count) * Math.PI / 180.0;
                        points[i] = new PointF(cx + a * (float)Math.Cos(t), rim + depth * (float)Math.Sin(t));
                    }
                    pen.Color = DriftAlpha(colour, 0.18f * alpha);
                    pen.Width = stroke * 4f;
                    g.DrawLines(pen, points);
                    if (_shadow)
                    {
                        pen.Color = Color.FromArgb((int)(100 * alpha), 0, 0, 0);
                        pen.Width = stroke * 1.6f + outline * 2f;
                        g.DrawLines(pen, points);
                    }
                    pen.Color = DriftAlpha(colour, alpha);
                    pen.Width = stroke * 1.6f;
                    g.DrawLines(pen, points);
                }
            }

            // The number, its figures centred (the "°" hangs to the right).
            if (!valid)
            {
                var dash = OutlineWidth(face, "–", cap, 0f, false, 1f);
                DriftFadedFigures(g, face, "–", cap, Muted, cx - dash / 2f, bottom, alpha);
                return;
            }
            var text = DriftDegrees(d.Angle);
            var own = OutlineWidth(face, text, cap, 0f, true, 1f);
            DriftFadedFigures(g, face, text + "°", cap, Text, cx - own / 2f, bottom, alpha);
            if (!Options.driftArrow || d.Side == 0) return;

            // The chevron, on the side the nose points to.
            var c = cap * 0.26f;
            // The dot matrix fills its figures' room: the chevron stands further off in a card.
            var gap = cap * (_cards ? 0.34f : 0.22f);
            var cy = bottom - cap / 2f;
            var x = d.Side > 0 ? cx + own / 2f + degree + gap : cx - own / 2f - gap - c;
            var from = d.Side > 0 ? x : x + c;
            var to = d.Side > 0 ? x + c : x;
            using (var pen = new Pen(DriftAlpha(colour, alpha), Math.Max(1.6f, cap * 0.09f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                var points = new[] { new PointF(from, cy - c * 1.05f), new PointF(to, cy), new PointF(from, cy + c * 1.05f) };
                if (_shadow)
                {
                    var colourWas = pen.Color;
                    var widthWas = pen.Width;
                    pen.Color = Color.FromArgb((int)(110 * alpha), 0, 0, 0);
                    pen.Width = widthWas + outline * 2f;
                    g.DrawLines(pen, points);
                    pen.Color = colourWas;
                    pen.Width = widthWas;
                }
                g.DrawLines(pen, points);
            }
        }
    }
}
