using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    internal static partial class SpeedoPainter
    {
        // The Painel's geometry, in its own units (the owner's round-2 mockup of 2026-12-04, our own design):
        // a panel 1800 wide, the box showing x from -10 to 1810 and y from 30 to 406 (SpeedoDesign.PanelWidth
        // and PanelHeight). The rev counter is a wide, flat oval whose lower edge goes under the dash's lip.
        private const float PanelCx = 900f;
        private const float PanelCy = 306f;
        private const float PanelRx = 452f;
        private const float PanelRy = 206f;
        private const float PanelBase = 372f;
        private const float PanelInset = 26f;
        private const float PanelT0 = 194f;
        private const float PanelT1 = -14f;

        private static float[]? _panelTable;
        /// <summary>
        /// The Painel's still parts, drawn once per look and size (DrawPanel), for the drawings with no shelf of their own:
        /// the tab's example, the gallery, the previews and the bench. Each speedometer over the game keeps its own
        /// (2026-12-13). Past six, the one used longest ago goes, not all of them.
        /// </summary>
        private static readonly KeptLayers<Bitmap> SharedLayers = new KeptLayers<Bitmap>(6);
        private static TextureBrush? _carbon;

        private static readonly StringFormat PanelFormat = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip,
        };

        /// <summary>A font by its family's name (the Painel's light faces), kept like the others.</summary>
        private static Font NamedFont(string family, float px, FontStyle style)
        {
            px = (float)Math.Round(px * 2f) / 2f;
            var key = family + "|" + px.ToString(CultureInfo.InvariantCulture) + "|" + style;
            if (!Fonts.TryGetValue(key, out var f))
            {
                f = new Font(family, Math.Max(1f, px), style, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        /// <summary>A point of the oval, <paramref name="inset"/> in from its edge, at parameter <paramref name="t"/> (degrees).</summary>
        private static PointF PanelAt(float t, float inset)
        {
            var a = t * Math.PI / 180.0;
            return new PointF(PanelCx + (PanelRx - inset) * (float)Math.Cos(a), PanelCy - (PanelRy - inset) * (float)Math.Sin(a));
        }

        /// <summary>The oval's outward direction at parameter <paramref name="t"/>.</summary>
        private static PointF PanelNormal(float t)
        {
            var a = t * Math.PI / 180.0;
            var nx = PanelRy * (float)Math.Cos(a);
            var ny = -PanelRx * (float)Math.Sin(a);
            var l = (float)Math.Sqrt(nx * nx + ny * ny);
            return new PointF(nx / l, ny / l);
        }

        /// <summary>
        /// The oval's parameter at a share of the scale (0–1). The scale is spaced by its length along the
        /// curve, so the high revs on the right are not squeezed where the oval turns down.
        /// </summary>
        private static float PanelT(float share)
        {
            var table = _panelTable ??= PanelTable();
            share = Math.Max(0f, Math.Min(1f, share));
            var x = share * (table.Length - 1);
            var i = Math.Min(table.Length - 2, (int)x);
            return table[i] + (table[i + 1] - table[i]) * (x - i);
        }

        private static float[] PanelTable()
        {
            const int samples = 4000;
            var ts = new float[samples + 1];
            var lengths = new double[samples + 1];
            var prev = PanelAt(PanelT0, PanelInset);
            double length = 0;
            for (var k = 0; k <= samples; k++)
            {
                var t = PanelT0 + (PanelT1 - PanelT0) * k / samples;
                var p = PanelAt(t, PanelInset);
                length += Math.Sqrt((p.X - prev.X) * (p.X - prev.X) + (p.Y - prev.Y) * (p.Y - prev.Y));
                ts[k] = t;
                lengths[k] = length;
                prev = p;
            }
            var table = new float[513];
            var j = 0;
            for (var i = 0; i < table.Length; i++)
            {
                var want = length * i / (table.Length - 1);
                while (j < samples - 1 && lengths[j + 1] < want) j++;
                var span = lengths[j + 1] - lengths[j];
                var f = span > 0 ? Math.Max(0.0, Math.Min(1.0, (want - lengths[j]) / span)) : 0.0;
                table[i] = ts[j] + (ts[j + 1] - ts[j]) * (float)f;
            }
            return table;
        }

        /// <summary>Carbon fibre for the paddles: a small woven tile, turned 45°.</summary>
        private static TextureBrush Carbon()
        {
            if (_carbon != null) return _carbon;
            var tile = new Bitmap(18, 18);
            using (var g = Graphics.FromImage(tile))
            {
                g.Clear(Color.FromArgb(0x0F, 0x12, 0x14));
                using (var b = new SolidBrush(Color.FromArgb(0x20, 0x25, 0x2A))) g.FillRectangle(b, 0, 0, 9, 9);
                using (var b = new SolidBrush(Color.FromArgb(0x1A, 0x1F, 0x23))) g.FillRectangle(b, 9, 9, 9, 9);
            }
            var brush = new TextureBrush(tile, WrapMode.Tile);
            brush.ScaleTransform(0.5f, 0.5f);
            brush.RotateTransform(45f);
            _carbon = brush;
            return brush;
        }

        /// <summary>A colour moved toward another, keeping its own opacity.</summary>
        private static Color Mix(Color c, Color toward, float t) => Color.FromArgb(c.A, Lerp(Color.FromArgb(255, c), Color.FromArgb(255, toward), t));

        private sealed partial class Canvas
        {
            /// <summary>Where this drawing keeps the Painel's still parts (its speedometer's shelf), or null for the shared one.</summary>
            private readonly KeptLayers<Bitmap>? _layers;

            /// <summary>
            /// Painel: a whole dash for the bottom of the screen (the owner's round-2 mockup, accepted on
            /// 2026-12-04 as the starting point; built 2026-12-07). A low hood with a stitched brow, the shift
            /// lights along it, a wide oval rev counter with fine marks every 250 RPM and a slim floating
            /// pointer, the speed in the middle, the gear in a frame, small displays in the wings (boost and
            /// power; the clock), the pedals, and carbon paddle shifters that light up when it is time to shift
            /// (green: up; blue: down). Every piece follows the design's options and colours.
            /// </summary>
            private void DrawPanel()
            {
                // The box's background picture (2026-12-14) under the whole dash, in the box's corners: the hood, when the
                // design draws it, covers it where they meet.
                if (_picture != null)
                    using (var box = RoundRect(new RectangleF(0f, 0f, W, _h), _d.cornerRadius))
                        Overlay.ImageArt.PaintBackground(_g, box, _picture);
                var state = _g.Save();
                var outerK = _k;
                var outerO = _o;
                try
                {
                    var k = W / SpeedoDesign.PanelWidth;
                    _g.ScaleTransform(k, k);
                    _g.TranslateTransform(10f, -30f);
                    // Its units to the speedometer's, for the pieces' places (on top of the units drawn in: the Painel
                    // is drawn smaller with small dials beside it).
                    _o = new PointF(_o.X + 10f * k * _k, _o.Y - 30f * k * _k);
                    _k = k * _k;
                    var maxRpm = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                    var max = Math.Max(1, (int)Math.Ceiling(maxRpm / 1000f - 0.001f)) * 1000f;
                    // The parts that do not move come from a picture kept for this look and size (drawing them all
                    // took about 37 ms a picture at half of a 3440-wide screen); the rest is drawn over it.
                    if (!PanelFromLayer(max, maxRpm)) PanelParts(max, maxRpm, still: true);
                    PanelParts(max, maxRpm, still: false);
                }
                finally
                {
                    _g.Restore(state);
                    _k = outerK;
                    _o = outerO;
                }
            }

            /// <summary>The still parts (<paramref name="still"/>) or the moving ones, in the order they stack; each a piece the player can place.</summary>
            private void PanelParts(float max, float maxRpm, bool still)
            {
                var shift = !still && _d.showShiftArrow && SpeedoMath.ShiftUp(_r);
                var down = !still && _d.showShiftArrow && !shift && _r.ShiftDown;
                // The boxes are kept from the moving parts, which are always drawn (the still ones may come from a picture).
                var record = !still;
                if (_d.showShiftArrow)
                {
                    if (still)
                    {
                        Part(SpeedoPart.PaddleUp, PaddleBox(up: true), () => Paddle(new PointF(1800f - 240f, 248f), mirrored: false, up: true, lit: false), record: false);
                        Part(SpeedoPart.PaddleDown, PaddleBox(up: false), () => Paddle(new PointF(240f, 248f), mirrored: true, up: false, lit: false), record: false);
                    }
                    else
                    {
                        // The lit paddle over the dark one, its root still behind the hood (which stays where it is).
                        var state = _g.Save();
                        if (_d.plate && (shift || down))
                            using (var hood = HoodPath()) _g.SetClip(hood, CombineMode.Exclude);
                        Part(SpeedoPart.PaddleUp, PaddleBox(up: true), () =>
                        {
                            if (shift) Paddle(new PointF(1800f - 240f, 248f), mirrored: false, up: true, lit: true);
                        });
                        Part(SpeedoPart.PaddleDown, PaddleBox(up: false), () =>
                        {
                            if (down) Paddle(new PointF(240f, 248f), mirrored: true, up: false, lit: true);
                        });
                        _g.Restore(state);
                    }
                }
                if (_d.plate && still) PanelHood();
                if (_d.showShiftLights)
                {
                    // Legacy's crown or straight bar (2026-12-15): along the brow, all drawn with the moving parts.
                    if (_d.LightShape == SpeedoLightShape.Row) Part(SpeedoPart.ShiftLights, PanelLightsBox(), () => PanelLights(still), record);
                    else if (!still) Part(SpeedoPart.ShiftLights, PanelLightsBox(), () => ShiftLights(PanelLightsBox(), 13f));
                }
                Part(SpeedoPart.Tach, RectangleF.FromLTRB(PanelCx - PanelRx - 9f, PanelCy - PanelRy - 9f, PanelCx + PanelRx + 9f, PanelBase), () => PanelDial(max, maxRpm, still), record);
                PanelReadings(shift, down, still);
                if (_d.showPedals) Part(SpeedoPart.Pedals, new RectangleF(250f, 258f, 22f, 82f), () => PanelPedals(254f, 262f, still), record);
                PanelWings(still);
                if (_d.plate && still) PanelLip();
            }

            /// <summary>The box around a paddle, as <see cref="Paddle"/> draws it.</summary>
            private static RectangleF PaddleBox(bool up) => up ? (_paddleUp ??= PaddleBounds(true)) : (_paddleDown ??= PaddleBounds(false));

            private static RectangleF? _paddleUp, _paddleDown;

            private static RectangleF PaddleBounds(bool up)
            {
                using (var blade = new GraphicsPath())
                using (var m = new Matrix())
                {
                    blade.AddBezier(-60f, 8f, 20f, -8f, 130f, -16f, 206f, -6f);
                    blade.AddBezier(206f, -6f, 240f, 0f, 256f, 24f, 250f, 56f);
                    blade.AddBezier(250f, 56f, 244f, 90f, 226f, 110f, 196f, 110f);
                    blade.AddBezier(196f, 110f, 126f, 108f, 30f, 92f, -60f, 72f);
                    blade.CloseFigure();
                    m.Translate(up ? 1800f - 240f : 240f, 248f);
                    if (!up) m.Scale(-1f, 1f);
                    m.Rotate(12f);
                    blade.Transform(m);
                    return blade.GetBounds();
                }
            }

            /// <summary>The box around the shift lights on the hood's brow, as <see cref="PanelLights"/> lays them out.</summary>
            private RectangleF PanelLightsBox()
            {
                var n = _d.shiftLights;
                float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
                for (var i = 0; i < n; i++)
                {
                    var t = (128f - i * 76f / Math.Max(1, n - 1)) * Math.PI / 180.0;
                    var x = PanelCx + (PanelRx + 22f) * (float)Math.Cos(t);
                    var y = PanelCy - (PanelRy + 32f) * (float)Math.Sin(t);
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
                return RectangleF.FromLTRB(left - 9f, top - 9f, right + 9f, bottom + 9f);
            }

            /// <summary>
            /// Draws the still parts from a picture kept for this look, size and engine, making it the first
            /// time, on this speedometer's shelf (or the shared one). False when the canvas is turned or mirrored, or
            /// too big to keep: then they are drawn as usual.
            /// </summary>
            private bool PanelFromLayer(float max, float maxRpm)
            {
                float[] e;
                using (var m = _g.Transform) e = m.Elements;
                if (Math.Abs(e[1]) > 1e-4f || Math.Abs(e[2]) > 1e-4f || e[0] <= 0f || e[3] <= 0f) return false;
                // The panel's box in pixels, from the whole pixel at its top left.
                var left = -10f * e[0] + e[4];
                var top = 30f * e[3] + e[5];
                var x = (float)Math.Floor(left);
                var y = (float)Math.Floor(top);
                var width = (int)Math.Ceiling(SpeedoDesign.PanelWidth * e[0] + (left - x)) + 1;
                var height = (int)Math.Ceiling(SpeedoDesign.PanelHeight * e[3] + (top - y)) + 1;
                if (width < 8 || height < 8 || (long)width * height > 16_000_000L) return false;
                var key = string.Join("|", PanelLook(), width, height, (left - x).ToString("0.00", CultureInfo.InvariantCulture),
                                      (top - y).ToString("0.00", CultureInfo.InvariantCulture), max, maxRpm * _redShare);
                var shelf = _layers ?? SharedLayers;
                lock (shelf)
                {
                    var layer = shelf.Get(key, () =>
                    {
                        var made = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(made))
                        using (var m = new Matrix(e[0], e[1], e[2], e[3], e[4] - x, e[5] - y))
                        {
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                            g.Transform = m;
                            var layerCanvas = new Canvas(g, _d, _r, _t, _u, _h) { _k = _k, _o = _o };
                            layerCanvas.PanelParts(max, maxRpm, still: true);
                        }
                        return made;
                    });
                    var state = _g.Save();
                    _g.ResetTransform();
                    _g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    _g.PixelOffsetMode = PixelOffsetMode.None;
                    _g.DrawImage(layer, new Rectangle((int)x, (int)y, width, height), 0, 0, width, height, GraphicsUnit.Pixel);
                    _g.Restore(state);
                }
                return true;
            }

            /// <summary>Everything the still picture depends on.</summary>
            private string PanelLook() => string.Join("|", _d.background, _d.frameColour, _d.trackColour, _d.lowColour, _d.highColour, _d.redlineColour,
                _d.needleColour, _d.textColour, _d.dimColour, _d.accentColour, _d.font, _d.italic, _d.plate, _d.ticks, _d.tickNumbers, _d.showShiftLights,
                _d.shiftLights, _d.lightColours, _d.lightsFromEnds, _d.showShiftArrow, _d.showRpm, _d.showSpeed, _d.showUnit, _d.showGear, _d.showTc, _d.showAbs,
                _d.showStability, _d.showBoost, _d.showPower, _d.clock, _d.showPedals, _d.redlinePulse, _d.glow, _u.Mph, _u.Power, T.Get("speedo.panel.gear"),
                _d.speedSize, PlacesKey(), _d.lightShape, _d.ringChips, _d.gearChevrons);

            private float Halo => Math.Min(1f, _glow);

            /// <summary>A soft light around a shape, <paramref name="spread"/> wide at its widest.</summary>
            private void PanelGlow(GraphicsPath path, Color colour, float width, float spread)
            {
                var strength = Halo;
                if (strength <= 0.01f) return;
                foreach (var (extra, alpha) in new[] { (1f, 0.10f), (0.57f, 0.16f), (0.28f, 0.26f) })
                    using (var p = new Pen(Alpha(colour, alpha * strength), width + extra * spread) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        _g.DrawPath(p, path);
            }

            /// <summary>A point at an RPM, <paramref name="depth"/> in from the scale's outer edge.</summary>
            private static PointF PanelPoint(float rpm, float max, float depth)
            {
                var t = PanelT(rpm / max);
                var p = PanelAt(t, PanelInset);
                var n = PanelNormal(t);
                return new PointF(p.X - n.X * depth, p.Y - n.Y * depth);
            }

            /// <summary>A band along the scale from one RPM to another, <paramref name="d0"/> to <paramref name="d1"/> in from its edge.</summary>
            private static PointF[] PanelBand(float v0, float v1, float max, float d0, float d1, int steps)
            {
                var points = new PointF[(steps + 1) * 2];
                for (var k = 0; k <= steps; k++)
                {
                    var v = v0 + (v1 - v0) * k / steps;
                    points[k] = PanelPoint(v, max, d0);
                    points[points.Length - 1 - k] = PanelPoint(v, max, d1);
                }
                return points;
            }

            /// <summary>The Painel's faces: light figures and labels for the "Simple" font, the design's own otherwise.</summary>
            private Font PanelFont(float size, bool figures)
            {
                var style = _d.italic ? FontStyle.Italic : FontStyle.Regular;
                if (_d.Font == SpeedoFont.Simple) return NamedFont(figures ? "Segoe UI Light" : "Bahnschrift Light", size, style);
                return FontFor(figures || _d.Font != SpeedoFont.Condensed ? _d.Font : SpeedoFont.Wide, size, _d.italic);
            }

            private float PanelMeasure(string s, Font font) => _g.MeasureString(s, font, PointF.Empty, PanelFormat).Width;

            /// <summary>
            /// A text by its baseline, starting at, centred on or ending at <paramref name="x"/>, its letters
            /// <paramref name="tracking"/> apart; drawn as outlines, so it scales cleanly. Returns its width.
            /// </summary>
            private float PanelText(string s, float size, bool figures, float x, float baseline, Color colour, StringAlignment align, float tracking = 0f, bool draw = true)
            {
                if (s.Length == 0) return 0f;
                var font = PanelFont(size, figures);
                float width;
                if (tracking == 0f) width = PanelMeasure(s, font);
                else
                {
                    width = tracking * (s.Length - 1);
                    foreach (var ch in s) width += PanelMeasure(ch.ToString(), font);
                }
                if (!draw || colour.A == 0) return width;
                var left = align == StringAlignment.Near ? x : align == StringAlignment.Center ? x - width / 2f : x - width;
                if (tracking == 0f)
                {
                    using (var path = Shape(s, font)) Fill(path, colour, left, baseline);
                    return width;
                }
                foreach (var ch in s)
                {
                    var one = ch.ToString();
                    if (ch != ' ')
                        using (var path = Shape(one, font)) Fill(path, colour, left, baseline);
                    left += PanelMeasure(one, font) + tracking;
                }
                return width;
            }

            /// <summary>The hood's brow: it follows the dial up and over, and steps down to the wings.</summary>
            private static void Brow(GraphicsPath path)
            {
                path.AddBezier(196f, 266f, 210f, 232f, 236f, 216f, 282f, 212f);
                path.AddLine(282f, 212f, 452f, 206f);
                path.AddBezier(452f, 206f, 520f, 118f, 690f, 44f, 900f, 40f);
                path.AddBezier(900f, 40f, 1110f, 44f, 1280f, 118f, 1348f, 206f);
                path.AddLine(1348f, 206f, 1518f, 212f);
                path.AddBezier(1518f, 212f, 1564f, 216f, 1590f, 232f, 1604f, 266f);
            }

            /// <summary>The hood's whole shape, from its brow down to the lip.</summary>
            private static GraphicsPath HoodPath()
            {
                var hood = new GraphicsPath();
                Brow(hood);
                hood.AddLine(1604f, 266f, 1636f, PanelBase + 22f);
                hood.AddLine(1636f, PanelBase + 22f, 164f, PanelBase + 22f);
                hood.CloseFigure();
                return hood;
            }

            /// <summary>The hood: a low, wide cover in the background colour, its brow catching the light, with a seam of stitches in the accent colour.</summary>
            private void PanelHood()
            {
                using (var hood = HoodPath())
                using (var brow = new GraphicsPath())
                {
                    Brow(brow);
                    // A shadow under it, without a blur: the shape a little lower, faint, twice.
                    foreach (var (dy, alpha) in new[] { (9f, 0.22f), (4f, 0.3f) })
                        using (var shade = (GraphicsPath)hood.Clone())
                        using (var m = new Matrix())
                        {
                            m.Translate(0f, dy);
                            shade.Transform(m);
                            using (var b = new SolidBrush(Color.FromArgb((int)(_bg.A * alpha), 0, 0, 0))) _g.FillPath(b, shade);
                        }
                    using (var b = new LinearGradientBrush(new RectangleF(0f, 40f, 1800f, PanelBase - 18f), Color.Black, Color.Black, 90f))
                    {
                        b.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Mix(_bg, Color.White, 0.09f), Mix(_bg, Color.White, 0.03f), Mix(_bg, Color.Black, 0.35f) },
                            Positions = new[] { 0f, 0.35f, 1f },
                        };
                        _g.FillPath(b, hood);
                    }
                    using (var p = new Pen(_frame, 2f)) _g.DrawPath(p, brow);
                    var state = _g.Save();
                    _g.TranslateTransform(0f, 2.5f);
                    using (var p = new Pen(Color.FromArgb((int)(_bg.A * 0.6f), 0, 0, 0), 1f)) _g.DrawPath(p, brow);
                    _g.TranslateTransform(0f, 8.5f);
                    using (var p = new Pen(Alpha(_accent, 0.5f), 1.4f) { DashPattern = new[] { 5f, 4.3f } }) _g.DrawPath(p, brow);
                    _g.Restore(state);
                }
            }

            /// <summary>The shift lights: round lights on an arc over the dial, in housings (still), lit over them (moving).</summary>
            private void PanelLights(bool still)
            {
                var n = _d.shiftLights;
                var on = still ? 0 : SpeedoMath.ShiftLightsOn(_r, _d.shiftLightsFrom, n);
                var flash = !still && (_r.AtLimiter || SpeedoMath.PastShift(_r)) && (_t * 10.0) % 1.0 < 0.5;
                for (var i = 0; i < n; i++)
                {
                    var t = (128f - i * 76f / Math.Max(1, n - 1)) * Math.PI / 180.0;
                    var x = PanelCx + (PanelRx + 22f) * (float)Math.Cos(t);
                    var y = PanelCy - (PanelRy + 32f) * (float)Math.Sin(t);
                    var (lit, colour) = LightAt(i, n, on, flash);
                    if (still)
                    {
                        using (var b = new SolidBrush(Mix(_bg, Color.Black, 0.5f))) _g.FillEllipse(b, x - 8.5f, y - 8.5f, 17f, 17f);
                        using (var p = new Pen(Alpha(_frame, 0.55f), 1.2f)) _g.DrawEllipse(p, x - 8.5f, y - 8.5f, 17f, 17f);
                    }
                    if (lit)
                    {
                        using (var dot = new GraphicsPath())
                        {
                            dot.AddEllipse(x - 5.6f, y - 5.6f, 11.2f, 11.2f);
                            PanelGlow(dot, colour, 2f, 16f);
                        }
                        using (var b = new SolidBrush(colour)) _g.FillEllipse(b, x - 5.6f, y - 5.6f, 11.2f, 11.2f);
                        using (var b = new SolidBrush(Color.FromArgb(180, 255, 255, 255))) _g.FillEllipse(b, x - 3.2f, y - 3.4f, 3.2f, 3.2f);
                    }
                    else if (still)
                        using (var b = new SolidBrush(Alpha(colour, 0.13f))) _g.FillEllipse(b, x - 5.6f, y - 5.6f, 11.2f, 11.2f);
                }
            }

            /// <summary>
            /// The rev counter. Still: a polished ring, the face, the red zone, the marks and numbers, the glass.
            /// Moving: the sweep, the shift point's notch, the ghost's mark and the pointer.
            /// </summary>
            private void PanelDial(float max, float maxRpm, bool still)
            {
                var outer = _g.Save();
                // The dial's lower edge goes under the lip.
                _g.SetClip(new RectangleF(-20f, 0f, 1840f, PanelBase), CombineMode.Intersect);
                var redFrom = maxRpm * _redShare;
                // The red zone pulses only while the RPM is in it: then it is drawn with the moving parts.
                var redMoves = _d.redlinePulse;
                if (still)
                {
                    var bezel = new RectangleF(PanelCx - PanelRx - 9f, PanelCy - PanelRy - 9f, (PanelRx + 9f) * 2f, (PanelRy + 9f) * 2f);
                    if (_frame.A > 0)
                        using (var b = new LinearGradientBrush(bezel, Color.Black, Color.Black, 90f))
                        {
                            b.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { Mix(_frame, Color.White, 0.45f), _frame, Mix(_frame, Color.Black, 0.62f), Mix(_frame, Color.Black, 0.2f), Mix(_frame, Color.Black, 0.7f) },
                                Positions = new[] { 0f, 0.18f, 0.5f, 0.8f, 1f },
                            };
                            _g.FillEllipse(b, bezel);
                        }
                    using (var b = new SolidBrush(Mix(_bg, Color.Black, 0.65f)))
                        _g.FillEllipse(b, PanelCx - PanelRx - 1.5f, PanelCy - PanelRy - 1.5f, (PanelRx + 1.5f) * 2f, (PanelRy + 1.5f) * 2f);
                }
                var state = _g.Save();
                using (var oval = new GraphicsPath())
                {
                    oval.AddEllipse(PanelCx - PanelRx, PanelCy - PanelRy, PanelRx * 2f, PanelRy * 2f);
                    // The face: lighter a little above the middle, dark at the edge.
                    if (still)
                        using (var b = new PathGradientBrush(oval) { CenterPoint = new PointF(PanelCx, PanelCy - PanelRy * 0.24f) })
                        {
                            b.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { Mix(_bg, Color.Black, 0.7f), _bg, Mix(_bg, Color.White, 0.07f) },
                                Positions = new[] { 0f, 0.45f, 1f },
                            };
                            _g.FillPath(b, oval);
                        }
                    _g.SetClip(oval, CombineMode.Intersect);
                }
                if (still)
                    using (var p = new Pen(Alpha(_text, 0.07f), 1.2f))
                        _g.DrawEllipse(p, PanelCx - PanelRx + 118f, PanelCy - PanelRy + 96f, (PanelRx - 118f) * 2f, (PanelRy - 96f) * 2f);

                var rpm = Math.Max(0f, Math.Min(max, _r.Rpm));
                if (!still && rpm > 1f)
                {
                    // The sweep: a soft light from 0 to the RPM, stronger toward the pointer. Laid as bands that all
                    // end at the pointer, each starting further on, so their edges never meet (two shapes side by
                    // side would leave a fine seam between them).
                    const int steps = 16;
                    float Opacity(float share) => 0.03f + 0.2f * (float)Math.Pow(share, 2.4);
                    for (var k = 0; k < steps; k++)
                    {
                        var v0 = rpm * k / steps;
                        var opacity = k == 0 ? Opacity(0f) : Opacity((float)k / steps) - Opacity((k - 1f) / steps);
                        using (var b = new SolidBrush(Alpha(FillAt(v0 / maxRpm), opacity)))
                            _g.FillPolygon(b, PanelBand(v0, rpm, max, 2f, 22f, Math.Max(2, (int)((rpm - v0) / max * 48f))));
                    }
                }
                // The red zone, and the learned shift point as a small notch in the accent colour.
                if (redFrom < max && still != redMoves)
                    using (var b = new SolidBrush(still ? _red : Red)) _g.FillPolygon(b, PanelBand(Math.Max(0f, redFrom), max, max, 0f, 5f, 40));
                if (!still && _r.MaxRpm > 1000f)
                {
                    var target = SpeedoMath.ShiftTarget(_r);
                    using (var b = new SolidBrush(_accent)) _g.FillPolygon(b, PanelBand(target - 30f, target + 30f, max, 0f, 34f, 2));
                }
                if (still)
                {
                    // Marks every 250 RPM: long and firm at the thousands, fine between; the thousands' numbers inside.
                    var quarters = (int)Math.Round(max / 250f);
                    for (var q = 0; q <= quarters; q++)
                    {
                        var v = q * 250f;
                        var major = q % 4 == 0;
                        var half = !major && q % 2 == 0;
                        var red = v >= redFrom - 1f;
                        if (_d.ticks)
                        {
                            var length = major ? 26f : half ? 15f : 9f;
                            var width = major ? 2.6f : half ? 1.6f : 1.1f;
                            var colour = red ? _red : major || half ? Alpha(_text, 0.95f) : Alpha(_text, 0.6f);
                            using (var p = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                _g.DrawLine(p, PanelPoint(v, max, 3f), PanelPoint(v, max, 3f + length));
                        }
                        if (major && _d.tickNumbers)
                        {
                            var at = PanelPoint(v, max, 58f);
                            PanelText(((int)(v / 1000f)).ToString(CultureInfo.InvariantCulture), 34f, true, at.X, at.Y + 12f, red ? _red : Alpha(_text, 0.92f), StringAlignment.Center);
                        }
                    }
                    if (_d.tickNumbers)
                        PanelText("×1000 r/min", 13f, false, PanelCx, PanelCy - PanelRy + 112f, Alpha(_dim, 0.85f), StringAlignment.Center, 3f);

                    // Glass: a faint reflection over the upper left.
                    using (var glass = new GraphicsPath())
                    {
                        glass.AddBezier(PanelCx - PanelRx, PanelCy - 30f, PanelCx - PanelRx + 60f, PanelCy - PanelRy - 20f, PanelCx + 120f, PanelCy - PanelRy - 40f, PanelCx + 260f, PanelCy - PanelRy + 20f);
                        glass.AddBezier(PanelCx + 260f, PanelCy - PanelRy + 20f, PanelCx + 40f, PanelCy - PanelRy + 70f, PanelCx - 260f, PanelCy - 90f, PanelCx - PanelRx, PanelCy + 10f);
                        glass.CloseFigure();
                        using (var b = new LinearGradientBrush(glass.GetBounds(), Color.Black, Color.Black, 70f))
                        {
                            b.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { Color.FromArgb(23, 255, 255, 255), Color.FromArgb(4, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) },
                                Positions = new[] { 0f, 0.55f, 1f },
                            };
                            _g.FillPath(b, glass);
                        }
                    }
                }
                _g.Restore(state);

                if (!still)
                {
                    // The ghost: a purple mark across the scale's edge.
                    if (_ghost.HasValue)
                        using (var p = new Pen(_ghostColour, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            var g = Math.Max(0f, Math.Min(max, _ghost.Value.Rpm));
                            _g.DrawLine(p, PanelPoint(g, max, -9f), PanelPoint(g, max, 16f));
                        }
                    // The pointer: slim and tapered, across the scale along its normal, with a bright core.
                    if (_d.Needle != SpeedoNeedle.None)
                    {
                        var t = PanelT(rpm / max);
                        var at = PanelAt(t, PanelInset);
                        var n = PanelNormal(t);
                        var tip = new PointF(at.X + n.X * 4f, at.Y + n.Y * 4f);
                        var root = new PointF(at.X - n.X * 92f, at.Y - n.Y * 92f);
                        var s = new PointF(-n.Y, n.X);
                        using (var pointer = new GraphicsPath())
                        {
                            pointer.AddPolygon(new[]
                            {
                                new PointF(tip.X + s.X * 1.3f, tip.Y + s.Y * 1.3f), new PointF(root.X + s.X * 3.6f, root.Y + s.Y * 3.6f),
                                new PointF(root.X - s.X * 3.6f, root.Y - s.Y * 3.6f), new PointF(tip.X - s.X * 1.3f, tip.Y - s.Y * 1.3f),
                            });
                            PanelGlow(pointer, _needle, 1f, 22f);
                            using (var b = new SolidBrush(_needle)) _g.FillPath(b, pointer);
                        }
                        using (var p = new Pen(Alpha(Mix(_needle, Color.White, 0.75f), 0.85f), 1f)) _g.DrawLine(p, root, tip);
                    }
                }
                _g.Restore(outer);
            }

            /// <summary>
            /// The readings inside the dial: RPM on the left, the speed in the middle, the gear on the right, the
            /// assists under them, each a piece of its own. Still: the labels, the gear's frame and the assists
            /// dark; moving: the rest.
            /// </summary>
            private void PanelReadings(bool shift, bool down, bool still)
            {
                var record = !still;
                if (_d.showRpm)
                    Part(SpeedoPart.Rpm, new RectangleF(PanelCx - 205f - 62f, PanelCy - 40f, 124f, 66f), () =>
                    {
                        if (still) PanelText("RPM", 13f, false, PanelCx - 205f, PanelCy + 20f, _dim, StringAlignment.Center, 3f);
                        else PanelText(((int)Math.Round(_r.Rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture), 38f, true, PanelCx - 205f, PanelCy - 4f, Alpha(_text, 0.92f), StringAlignment.Center);
                    }, record);
                // The speed's box: three digits wide (so it does not change as they do), down to its unit.
                var speedSize = 118f * _d.speedSize;
                var speedWidth = Math.Max(PanelMeasure("888", PanelFont(speedSize, true)), 150f) + 10f;
                Part(SpeedoPart.Speed, RectangleF.FromLTRB(PanelCx - speedWidth / 2f, PanelCy + 6f - speedSize * 0.76f, PanelCx + speedWidth / 2f, PanelCy + 38f), () =>
                {
                    if (!still) PanelText(SpeedText, speedSize, true, PanelCx, PanelCy + 6f, _text, StringAlignment.Center, -2f);
                    var unitWidth = 0f;
                    if (_d.showUnit)
                        unitWidth = PanelText(_u.SpeedLabel.ToUpperInvariant(), 15f, false, PanelCx, PanelCy + 32f, Lerp(_dim, _text, 0.12f), StringAlignment.Center, 5f, draw: still);
                    if (!still && GhostSpeedText is string ghost)
                        PanelText(ghost, 17f, false, _d.showUnit ? PanelCx + unitWidth / 2f + 12f : PanelCx, PanelCy + 32f, _ghostColour,
                                  _d.showUnit ? StringAlignment.Near : StringAlignment.Center);
                }, record);

                var gx = PanelCx + 205f;
                var frame = new RectangleF(gx - 36f, PanelCy - 86f, 72f, 96f);
                // Legacy's chevrons (2026-12-15): over the frame, and under the word under it.
                var chevronUp = new PointF(gx, frame.Top - 16f);
                var chevronDown = new PointF(gx, PanelCy + 50f);
                var gearBox = _d.gearChevrons ? RectangleF.FromLTRB(frame.X, chevronUp.Y - 10f, frame.Right, chevronDown.Y + 10f) : new RectangleF(frame.X, frame.Y, frame.Width, 122f);
                Part(SpeedoPart.Gear, gearBox, () =>
                {
                    if (still)
                    {
                        using (var path = RoundRect(frame, 3f))
                        {
                            using (var b = new SolidBrush(Mix(_bg, Color.Black, 0.5f))) _g.FillPath(b, path);
                            using (var p = new Pen(Alpha(_dim, 0.45f), 1.6f)) _g.DrawPath(p, path);
                        }
                        PanelText(T.Get("speedo.panel.gear"), 12f, false, gx, PanelCy + 30f, _dim, StringAlignment.Center, 3f);
                        return;
                    }
                    // Green when it is time to shift up, blue to shift down.
                    if (shift || down)
                        using (var path = RoundRect(frame, 3f))
                        {
                            PanelGlow(path, shift ? Green : Blue, 1.6f, 14f);
                            using (var p = new Pen(shift ? Green : Blue, 1.6f)) _g.DrawPath(p, path);
                        }
                    if (_d.gearChevrons)
                    {
                        Chevron(chevronUp, 30f, up: true, shift ? Green : Alpha(_text, 0.12f));
                        Chevron(chevronDown, 30f, up: false, down ? Blue : Alpha(_text, 0.12f));
                    }
                    var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                    var size = 82f * _d.gearSize * pop;
                    PanelText(SpeedoMath.GearText(_r.Gear), size, false, gx, PanelCy - 10f - (size - 82f) * 0.35f, shift ? Green : down ? Blue : _accent, StringAlignment.Center);
                    // The ghost's gear, small and purple, beside the frame (clear of the scale's numbers).
                    if (_ghost.HasValue)
                    {
                        var box = new RectangleF(frame.Left - 44f, frame.Top + 8f, 34f, 30f);
                        using (var path = RoundRect(box, 3f))
                        {
                            using (var b = new SolidBrush(Color.FromArgb(230, Lerp(_bg, Color.Black, 0.45f)))) _g.FillPath(b, path);
                            using (var p = new Pen(_ghostColour, 2f)) _g.DrawPath(p, path);
                        }
                        PanelText(SpeedoMath.GearText(_ghost.Value.Gear), 22f, false, box.X + box.Width / 2f, box.Bottom - 7f, _ghostColour, StringAlignment.Center);
                    }
                }, record);

                // Each light its own option (2026-12-12): the ones shown stay centred under the gear, side by side.
                var chips = new List<(string text, Color colour, bool on)>();
                if (_d.showTc) chips.Add(("TC", Amber, _r.Tc));
                if (_d.showAbs) chips.Add(("ABS", Amber, _r.Abs));
                if (_d.showStability) chips.Add(("STAB", _r.Stab == 2 ? _red : Yellow, _r.Stab > 0));
                if (chips.Count == 0) return;
                if (_d.ringChips)
                {
                    // In Legacy's look (2026-12-15), drawn with the moving parts.
                    var place = new RectangleF(PanelCx - (chips.Count - 1) * 31f - 25f, PanelCy + 40f, (chips.Count - 1) * 62f + 50f, 24f);
                    if (!still) Part(SpeedoPart.Assists, RingSpan(place), () => RingLights(place, chips));
                    return;
                }
                Part(SpeedoPart.Assists, new RectangleF(PanelCx - (chips.Count - 1) * 31f - 25f, PanelCy + 44f, (chips.Count - 1) * 62f + 50f, 19f), () =>
                {
                    for (var i = 0; i < chips.Count; i++)
                    {
                        var (text, colour, on) = chips[i];
                        // Dark in the still picture; lit ones drawn over it.
                        if (still) on = false;
                        else if (!on) continue;
                        var x = PanelCx + (i - (chips.Count - 1) / 2f) * 62f;
                        using (var path = RoundRect(new RectangleF(x - 25f, PanelCy + 44f, 50f, 19f), 2f))
                        {
                            if (on)
                            {
                                using (var b = new SolidBrush(Mix(_bg, Color.Black, 0.4f))) _g.FillPath(b, path);
                                using (var b = new SolidBrush(Alpha(colour, 0.14f))) _g.FillPath(b, path);
                            }
                            using (var p = new Pen(on ? colour : Alpha(_text, 0.14f), 1f)) _g.DrawPath(p, path);
                        }
                        PanelText(text, 12f, false, x, PanelCy + 58f, on ? colour : Alpha(_dim, 0.75f), StringAlignment.Center, 1.5f);
                    }
                }, record);
            }

            private const float WingWidth = 176f;
            private const float WingHeight = 98f;

            /// <summary>
            /// The small displays in the hood's wings: boost and power on the left, the clock on the right. Boost
            /// and power share the left one; one the player moved takes a display of its own.
            /// </summary>
            private void PanelWings(bool still)
            {
                const float x = 282f;
                const float y = 250f;
                var record = !still;
                var rows = new List<(SpeedoPart part, (string label, string value, string unit) row)>();
                if (_d.showBoost)
                    rows.Add((SpeedoPart.Boost, (T.Get("speedo.dial.title.Boost"), _r.Boost.ToString("0.0", T.Culture), "psi")));
                if (_d.showPower)
                    rows.Add((SpeedoPart.Power, (T.Get("speedo.dial.title.Power"), ((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture), _u.PowerLabel)));
                var together = rows.FindAll(r => _d.PlaceOf(r.part) == null);
                if (together.Count > 0)
                {
                    if (still) WingFrame(x, y);
                    for (var i = 0; i < together.Count; i++)
                    {
                        var (part, row) = together[i];
                        var ry = together.Count == 1 ? y + 52f : y + 30f + i * 44f;
                        Part(part, together.Count == 1 ? new RectangleF(x, y, WingWidth, WingHeight) : new RectangleF(x, ry - 22f, WingWidth, 44f),
                             () => WingRow(x, ry, row, still), record);
                    }
                }
                foreach (var (part, row) in rows)
                {
                    if (_d.PlaceOf(part) == null) continue;
                    Part(part, new RectangleF(x, y, WingWidth, WingHeight), () =>
                    {
                        if (still) WingFrame(x, y);
                        WingRow(x, y + 52f, row, still);
                    }, record);
                }

                var right = new List<(string label, string value, string unit)>();
                if (ClockText is string clock)
                {
                    var label = _d.Clock == SpeedoClock.LapTime ? "speedo.panel.lap" : _d.Clock == SpeedoClock.RaceTime ? "speedo.panel.race" : "speedo.panel.clock";
                    right.Add((T.Get(label), clock, ""));
                    // With a lap or race time, the time of day under it, as in the mockup.
                    if (_d.Clock != SpeedoClock.Real)
                        right.Add((T.Get("speedo.panel.clock"), (FixedNow ?? DateTime.Now).ToString("HH:mm", CultureInfo.InvariantCulture), ""));
                }
                if (right.Count == 0) return;
                const float rx = 1800f - 282f - WingWidth;
                Part(SpeedoPart.Clock, new RectangleF(rx, y, WingWidth, WingHeight), () =>
                {
                    if (still) WingFrame(rx, y);
                    for (var i = 0; i < right.Count; i++) WingRow(rx, right.Count == 1 ? y + 52f : y + 30f + i * 44f, right[i], still);
                }, record);
            }

            /// <summary>A small inset display's box (still).</summary>
            private void WingFrame(float x, float y)
            {
                const float w = WingWidth;
                const float h = WingHeight;
                using (var path = RoundRect(new RectangleF(x, y, w, h), 3f))
                {
                    using (var b = new LinearGradientBrush(new RectangleF(x, y, w, h), Mix(_bg, Color.White, 0.03f), Mix(_bg, Color.Black, 0.5f), 90f))
                        _g.FillPath(b, path);
                    using (var p = new Pen(Alpha(_frame, 0.5f), 1.4f)) _g.DrawPath(p, path);
                }
                using (var b = new LinearGradientBrush(new RectangleF(x, y, w, h * 0.45f), Color.FromArgb(23, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    _g.FillRectangle(b, x + 1f, y + 1f, w - 2f, h * 0.45f);
            }

            /// <summary>A row of a display: a label over a value with its unit (the label and unit still, the value moving).</summary>
            private void WingRow(float x, float ry, (string label, string value, string unit) row, bool still)
            {
                var (label, value, unit) = row;
                var right = x + WingWidth - 14f;
                var unitWidth = unit.Length > 0 ? PanelText(unit, 13f, false, right, ry + 12f, _dim, StringAlignment.Far, draw: still) + 5f : 0f;
                if (still) PanelText(label.ToUpperInvariant(), 11f, false, x + 14f, ry - 12f, Alpha(_dim, 0.9f), StringAlignment.Near, 2.5f);
                else PanelText(value, 27f, false, right - unitWidth, ry + 12f, Alpha(_text, 0.92f), StringAlignment.Far);
            }

            /// <summary>Throttle and brake as two thin upright bars beside the left wing; the ghost's as purple marks.</summary>
            private void PanelPedals(float x, float y, bool still)
            {
                const float h = 74f;
                var values = new[] { (_r.Throttle, Green, _ghost.HasValue ? _ghost.Value.Throttle : float.NaN), (_r.Brake, _red, _ghost.HasValue ? _ghost.Value.Brake : float.NaN) };
                for (var i = 0; i < values.Length; i++)
                {
                    var (value, colour, ghost) = values[i];
                    var bx = x + i * 12f;
                    if (still)
                    {
                        using (var b = new SolidBrush(Alpha(_text, 0.08f))) _g.FillRectangle(b, bx, y, 6f, h);
                        continue;
                    }
                    value = Math.Max(0f, Math.Min(1f, value));
                    using (var b = new SolidBrush(Alpha(colour, 0.9f))) _g.FillRectangle(b, bx, y + h * (1f - value), 6f, h * value);
                    if (float.IsNaN(ghost)) continue;
                    var gy = y + h * (1f - Math.Max(0f, Math.Min(1f, ghost)));
                    using (var p = new Pen(_ghostColour, 2f)) _g.DrawLine(p, bx - 2.5f, gy, bx + 8.5f, gy);
                }
            }

            /// <summary>The lip in front of the dial's lower edge.</summary>
            private void PanelLip()
            {
                using (var lip = new GraphicsPath())
                {
                    lip.AddPolygon(new[] { new PointF(164f, PanelBase), new PointF(1636f, PanelBase), new PointF(1642f, PanelBase + 22f), new PointF(158f, PanelBase + 22f) });
                    using (var b = new LinearGradientBrush(new RectangleF(150f, PanelBase, 1500f, 22f), Color.Black, Color.Black, 90f))
                    {
                        b.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Mix(_bg, _frame, 0.35f), Mix(_bg, Color.White, 0.05f), Mix(_bg, Color.Black, 0.3f) },
                            Positions = new[] { 0f, 0.12f, 1f },
                        };
                        _g.FillPath(b, lip);
                    }
                }
                using (var p = new Pen(Alpha(_frame, 0.95f), 1.2f)) _g.DrawLine(p, 170f, PanelBase + 0.5f, 1630f, PanelBase + 0.5f);
            }

            /// <summary>
            /// A paddle shifter, as on a real wheel: a slim carbon blade with a polished edge, two bolts at the
            /// root, a small arrow and the "+" or "−" near the tip; the arrow, the symbol and a strip along the
            /// edge light up when it is time (green: up; blue: down). Drawn reaching out to the right; the left
            /// one is its mirror.
            /// </summary>
            private void Paddle(PointF at, bool mirrored, bool up, bool lit)
            {
                var colour = up ? Green : Blue;
                var state = _g.Save();
                _g.TranslateTransform(at.X, at.Y);
                if (mirrored) _g.ScaleTransform(-1f, 1f);
                _g.RotateTransform(12f);
                using (var blade = new GraphicsPath())
                {
                    blade.AddBezier(-60f, 8f, 20f, -8f, 130f, -16f, 206f, -6f);
                    blade.AddBezier(206f, -6f, 240f, 0f, 256f, 24f, 250f, 56f);
                    blade.AddBezier(250f, 56f, 244f, 90f, 226f, 110f, 196f, 110f);
                    blade.AddBezier(196f, 110f, 126f, 108f, 30f, 92f, -60f, 72f);
                    blade.CloseFigure();
                    foreach (var (dy, alpha) in new[] { (10f, 0.2f), (5f, 0.3f) })
                        using (var shade = (GraphicsPath)blade.Clone())
                        using (var m = new Matrix())
                        {
                            m.Translate(0f, dy);
                            shade.Transform(m);
                            using (var b = new SolidBrush(Color.FromArgb((int)(255 * alpha), 0, 0, 0))) _g.FillPath(b, shade);
                        }
                    _g.FillPath(Carbon(), blade);
                    using (var b = new LinearGradientBrush(new RectangleF(-60f, -16f, 316f, 126f), Color.Black, Color.Black, 90f))
                    {
                        b.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(41, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), Color.FromArgb(26, 0, 0, 0), Color.FromArgb(115, 0, 0, 0) },
                            Positions = new[] { 0f, 0.3f, 0.7f, 1f },
                        };
                        _g.FillPath(b, blade);
                    }
                    using (var p = new Pen(Color.FromArgb(0x42, 0x4B, 0x51), 1.4f)) _g.DrawPath(p, blade);
                }
                // The polished top edge, and a thin light strip just under it.
                using (var edge = new GraphicsPath())
                {
                    edge.AddBezier(-40f, 4f, 30f, -10f, 130f, -17f, 204f, -8f);
                    edge.AddBezier(204f, -8f, 234f, -2f, 250f, 18f, 248f, 44f);
                    using (var b = new LinearGradientBrush(new RectangleF(-40f, -20f, 290f, 70f), Color.Black, Color.Black, 0f))
                    {
                        b.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(0, 0x9A, 0xA4, 0xAB), Color.FromArgb(204, 0x9A, 0xA4, 0xAB), Color.FromArgb(230, 0xC9, 0xD0, 0xD5) },
                            Positions = new[] { 0f, 0.3f, 1f },
                        };
                        using (var p = new Pen(b, 2f)) _g.DrawPath(p, edge);
                    }
                }
                using (var strip = new GraphicsPath())
                {
                    strip.AddBezier(-20f, 14f, 50f, 2f, 132f, -4f, 198f, 4f);
                    strip.AddBezier(198f, 4f, 222f, 9f, 234f, 24f, 234f, 44f);
                    if (lit) PanelGlow(strip, colour, 3f, 18f);
                    using (var p = new Pen(lit ? colour : Alpha(colour, 0.12f), lit ? 3f : 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        _g.DrawPath(p, strip);
                }
                // Two bolts at the root.
                foreach (var by in new[] { 30f, 62f })
                {
                    var bolt = new RectangleF(18f - 6.5f, by - 6.5f, 13f, 13f);
                    using (var b = Aluminium(bolt)) _g.FillEllipse(b, bolt);
                    using (var p = new Pen(Color.FromArgb(0x1B, 0x1F, 0x22), 1f)) _g.DrawEllipse(p, bolt);
                    using (var p = new Pen(Color.FromArgb(0x2A, 0x30, 0x34), 1.6f)) _g.DrawLine(p, 15f, by, 21f, by);
                }
                // The arrow, between the bolts and the symbol.
                using (var arrow = new GraphicsPath())
                {
                    if (up) arrow.AddLines(new[] { new PointF(79f, 59f), new PointF(92f, 45f), new PointF(105f, 59f) });
                    else arrow.AddLines(new[] { new PointF(79f, 45f), new PointF(92f, 59f), new PointF(105f, 45f) });
                    if (lit) PanelGlow(arrow, colour, 4f, 18f);
                    using (var p = new Pen(lit ? colour : Color.FromArgb(0x2E, 0x35, 0x3A), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        _g.DrawPath(p, arrow);
                }
                // The symbol, inlaid in aluminium, lit from behind when it is time.
                using (var symbol = new GraphicsPath())
                {
                    symbol.AddLine(166f, 54f, 206f, 54f);
                    if (up)
                    {
                        symbol.StartFigure();
                        symbol.AddLine(186f, 34f, 186f, 74f);
                    }
                    using (var p = new Pen(Color.FromArgb(0x0A, 0x0C, 0x0D), 12f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) _g.DrawPath(p, symbol);
                    if (lit) PanelGlow(symbol, colour, 8f, 20f);
                    using (var b = lit ? (Brush)new SolidBrush(colour) : Aluminium(new RectangleF(162f, 30f, 48f, 48f)))
                    using (var p = new Pen(b, 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        _g.DrawPath(p, symbol);
                }
                _g.Restore(state);
            }

            /// <summary>Brushed aluminium, light at the top left.</summary>
            private static LinearGradientBrush Aluminium(RectangleF r)
            {
                var b = new LinearGradientBrush(r, Color.Black, Color.Black, 45f);
                b.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(0xD9, 0xDE, 0xE2), Color.FromArgb(0x8E, 0x97, 0x9D), Color.FromArgb(0xA7, 0xB0, 0xB6), Color.FromArgb(0x5F, 0x68, 0x6E) },
                    Positions = new[] { 0f, 0.45f, 0.55f, 1f },
                };
                return b;
            }
        }
    }
}
