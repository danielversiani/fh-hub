using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using ForzaPaddock.Core.Measure;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>
    /// The units the player chose: the app's one choice (Settings › Unidades, Core.Measure.UnitChoice, 2026-12-21), as the
    /// speedometers and the boxes read it. A copy: changing it here changes nothing kept.
    /// </summary>
    internal sealed class SpeedoUnits
    {
        public SpeedoUnits() : this(new UnitChoice())
        {
        }

        public SpeedoUnits(UnitChoice? choice)
        {
            Choice = (choice ?? new UnitChoice()).Normalised();
        }

        /// <summary>The six choices (speed, distance, temperature, boost, power, torque).</summary>
        public UnitChoice Choice { get; }

        /// <summary>Speeds in mph.</summary>
        public bool Mph
        {
            get => Choice.InMph;
            set => Choice.speed = value ? UnitChoice.Mph : UnitChoice.Kmh;
        }

        /// <summary>"cv", "hp" or "kw".</summary>
        public string Power
        {
            get => Choice.power;
            set => Choice.power = value == UnitChoice.Hp || value == UnitChoice.Kw ? value : UnitChoice.Cv;
        }

        /// <summary>Another unit is another picture: part of the kept pictures' keys.</summary>
        public string Key => Choice.Key;

        public string SpeedLabel => UnitText.SpeedLabel(Choice.speed);

        public string PowerLabel => LabelOf(Power);

        /// <summary>The boost's unit: the player's own since 2026-12-21 (bar with km/h, psi with mph before, C3 of the sweep).</summary>
        public string BoostLabel => UnitText.BoostLabel(Choice.boost);

        /// <summary>A boost read in psi, in <see cref="BoostLabel"/>.</summary>
        public float BoostIn(float psi) => UnitText.Boost(psi, Choice.boost);

        internal ForzaPaddock.Core.Speedo.Light.LightUnits ForLight => new ForzaPaddock.Core.Speedo.Light.LightUnits(Mph, Power, Choice.boost);

        /// <summary>
        /// How a power unit shows: "kW", "hp", and metric horsepower as "cv" in Portuguese and "PS" in English
        /// (the stored value stays "cv").
        /// </summary>
        public static string LabelOf(string power) => power == "kw" ? "kW" : power == "cv" ? T.Get("speedo.unit.cv") : power;
    }

    /// <summary>
    /// Draws a speedometer from its design: over the game, in the preview and in the gallery (one drawing,
    /// never two). Everything is drawn on a canvas 300 units wide and as tall as the layout asks, scaled to
    /// the space given, so a design looks the same at any size.
    /// </summary>
    internal static partial class SpeedoPainter
    {
        private const float W = 300f;
        private static readonly Color Green = Color.FromArgb(0x4A, 0xDE, 0x80);
        private static readonly Color Amber = Color.FromArgb(0xF5, 0x9E, 0x0B);
        private static readonly Color Yellow = Color.FromArgb(0xFA, 0xCC, 0x15);
        private static readonly Color Blue = Color.FromArgb(0x60, 0xA5, 0xFA);
        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        /// <summary>The ghost's colour: the radar's, one setting for every box (ADR-0029).</summary>
        public static Color GhostColour { get; set; } = ColourOf(ForzaPaddock.Core.Delta.GhostRadarDesign.DefaultGhost);

        /// <summary>The PC's clock for the "Real" clock; the previews fix it, so two runs draw the same pictures.</summary>
        internal static DateTime? FixedNow { get; set; }

        /// <param name="time">Seconds, for the pulses and flashes.</param>
        /// <param name="parts">When given, each piece's box as drawn, in the speedometer's units (for the editor's organizing).</param>
        /// <param name="layers">
        /// Where the Painel keeps its still parts for this speedometer (2026-12-13: one shelf per speedometer over the game,
        /// so two never push each other's out); null for the shared one (the tab's example, the gallery, the previews).
        /// </param>
        /// <param name="picture">
        /// The speedometer box's background picture (2026-12-14), or null: inside the plate, over its colour and under its
        /// frame; under the whole Painel.
        /// </param>
        /// <param name="light">What the speedometers of light show beyond the reading; null for a made-up lap around it.</param>
        /// <param name="shelf">Where a speedometer of light keeps its pictures for this place; null for the shared one.</param>
        /// <param name="textScale">
        /// The box's text size (BoxLook.textSize, the A− and A+ keys while placing the boxes); the speedometers of light follow
        /// it, times the size picked in their model.
        /// </param>
        public static void Paint(Graphics g, RectangleF area, SpeedoDesign d, SpeedoReading r, double time, SpeedoUnits units, List<SpeedoPartBox>? parts = null,
                                 KeptLayers<Bitmap>? layers = null, ForzaPaddock.Core.Presets.BoxPicture? picture = null,
                                 ForzaPaddock.Core.Speedo.Light.LightState? light = null, Light.LightShelf? shelf = null, float textScale = 1f)
        {
            var frame = Frame(area, d);
            if (frame.Width < 4f) return;
            if (d.Layout == SpeedoLayout.Light)
            {
                // Not offered in this app (Edition.LightSpeedos): the first plain style in its place, never an empty box.
                if (!SpeedoStore.Offered(d))
                {
                    Paint(g, area, SpeedoStyles.BuiltIn[0].Layout != SpeedoLayout.Light ? SpeedoStyles.BuiltIn[0] : SpeedoStyles.Find("Legacy") ?? SpeedoStyles.BuiltIn[0], r, time, units, parts, layers, picture);
                    return;
                }
                // Made of light (2026-12-20): drawn by Skia, with more than the reading says (the track, the situation).
                if (Light.LightPainter.Paint(g, frame, d, light ?? ForzaPaddock.Core.Speedo.Light.LightFeed.Of(r, time, units.ForLight), units, shelf, picture, textScale)) return;
                // No Skia on this computer: the app's first style in its place.
                Paint(g, area, SpeedoStyles.BuiltIn[0], r, time, units, parts, layers, picture);
                return;
            }
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(frame.X, frame.Y);
                g.ScaleTransform(frame.Width / W, frame.Width / W);
                var c = new Canvas(g, d, r, time, units, W * d.Aspect, parts, layers) { _picture = picture };
                c.Draw();
            }
            finally
            {
                g.Restore(state);
            }
        }

        /// <summary>Where the speedometer is drawn in an area, in pixels: as big as it fits at its aspect, centred.</summary>
        public static RectangleF Frame(RectangleF area, SpeedoDesign d)
        {
            var aspect = d.Aspect;
            var width = Math.Min(area.Width, area.Height / aspect);
            var height = width * aspect;
            return new RectangleF(area.Left + (area.Width - width) / 2f, area.Top + (area.Height - height) / 2f, width, height);
        }

        /// <summary>A plain dark scene behind the speedometer in the preview and the gallery (a free design has no plate).</summary>
        public static void Backdrop(Graphics g, RectangleF r)
        {
            using (var b = new LinearGradientBrush(r, Color.FromArgb(0x3A, 0x44, 0x4E), Color.FromArgb(0x1C, 0x21, 0x26), 90f))
                g.FillRectangle(b, r);
        }

        internal static Color ColourOf(string text) => Color.FromArgb(unchecked((int)SpeedoColour.Parse(text, 0xFFFFFFFF)));

        private static Color Alpha(Color c, float share) => Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * share))), c);

        private static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>
        /// The same face and style as <paramref name="font"/> at another size, kept like the others (for a row squeezed to
        /// fit: it keeps the font it was given, the wide dash's plain small face included; the review of 2026-12-19).
        /// </summary>
        internal static Font FontLike(Font font, float px)
        {
            px = (float)Math.Round(px * 2f) / 2f;
            var key = "like|" + font.FontFamily.Name + "|" + px.ToString(CultureInfo.InvariantCulture) + "|" + font.Style;
            if (!Fonts.TryGetValue(key, out var f))
            {
                f = new Font(font.FontFamily, Math.Max(1f, px), font.Style, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        /// <summary>A font of the design's face.</summary>
        internal static Font FontFor(SpeedoFont font, float px, bool italic)
        {
            if (font == SpeedoFont.Barlow && EmbeddedFonts.Barlow() is FontFamily barlow)
            {
                var size = (float)Math.Round(px * 2f) / 2f;
                var barlowStyle = italic ? FontStyle.Italic : FontStyle.Regular;
                var barlowKey = "Barlow|" + barlow.Name + "|" + size.ToString(CultureInfo.InvariantCulture) + "|" + barlowStyle;
                if (!Fonts.TryGetValue(barlowKey, out var b))
                {
                    b = new Font(barlow, Math.Max(1f, size), barlowStyle, GraphicsUnit.Pixel);
                    Fonts[barlowKey] = b;
                }
                return b;
            }
            string family;
            var style = FontStyle.Regular;
            switch (font)
            {
                case SpeedoFont.Barlow:
                    // Barlow would not load: the nearest of Windows' own.
                    family = "Bahnschrift SemiBold";
                    break;
                case SpeedoFont.Wide:
                    family = "Bahnschrift SemiBold";
                    break;
                case SpeedoFont.Simple:
                    family = "Segoe UI Semibold";
                    break;
                case SpeedoFont.Mono:
                    family = "Consolas";
                    style = FontStyle.Bold;
                    break;
                case SpeedoFont.Dots:
                    // The dot matrix is drawn by DotText, on the wide dash alone (2026-12-19): as a font, for the
                    // other layouts, the gallery and the editor, it reads as the condensed face.
                    family = "Bahnschrift SemiBold Condensed";
                    break;
                default:
                    family = "Bahnschrift SemiBold Condensed";
                    break;
            }
            if (italic) style |= FontStyle.Italic;
            px = (float)Math.Round(px * 2f) / 2f;
            var key = family + "|" + px.ToString(CultureInfo.InvariantCulture) + "|" + style;
            if (!Fonts.TryGetValue(key, out var f))
            {
                f = new Font(family, Math.Max(1f, px), style, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d < 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>One frame of drawing: the design, the reading and the colours, ready to use.</summary>
        private sealed partial class Canvas
        {
            private readonly Graphics _g;
            private readonly SpeedoDesign _d;
            private readonly SpeedoReading _r;
            private readonly double _t;
            private readonly SpeedoUnits _u;
            /// <summary>The height drawn in, in the units drawn in now (the model's own while small dials sit beside it).</summary>
            private float _h;
            private readonly Color _bg, _frame, _track, _low, _high, _red, _needle, _text, _dim, _accent;
            /// <summary>The box's background picture (2026-12-14), or null.</summary>
            internal ForzaPaddock.Core.Presets.BoxPicture? _picture;
            private readonly float _share;
            private readonly float _redShare;
            /// <summary>What the ghost did at this place of the track, when the design shows it (ADR-0029).</summary>
            private readonly GhostValues? _ghost;
            private readonly Color _ghostColour;
            private readonly float _ghostShare;
            private readonly bool _flashOn;
            private readonly float _glow;

            public Canvas(Graphics g, SpeedoDesign d, SpeedoReading r, double t, SpeedoUnits u, float height, List<SpeedoPartBox>? parts = null,
                          KeptLayers<Bitmap>? layers = null)
            {
                _parts = parts;
                _layers = layers;
                _g = g;
                _d = d;
                _r = r;
                _t = t;
                _u = u;
                _h = height;
                _bg = ColourOf(d.background);
                _frame = ColourOf(d.frameColour);
                _track = ColourOf(d.trackColour);
                _low = ColourOf(d.lowColour);
                _high = ColourOf(d.highColour);
                _red = ColourOf(d.redlineColour);
                _needle = ColourOf(d.needleColour);
                _text = ColourOf(d.textColour);
                _dim = ColourOf(d.dimColour);
                _accent = ColourOf(d.accentColour);
                _share = Math.Min(1.02f, r.RpmShare);
                // Just past this engine's power peak, learned (83% of the max until then): no slider since 2026-12-07.
                _redShare = SpeedoMath.RedShare(r);
                _ghost = d.showGhost ? r.Ghost : null;
                _ghostColour = GhostColour;
                // Another car's ghost can turn past this engine's limit: it stops at the end of the scale.
                _ghostShare = _ghost.HasValue && r.MaxRpm > 0f ? Math.Max(0f, Math.Min(1.02f, _ghost.Value.Rpm / r.MaxRpm)) : 0f;
                _flashOn = d.limiterFlash && r.AtLimiter && (t * 10.0) % 1.0 < 0.5;
                _glow = d.glow * (d.glowFollowsRpm ? 0.35f + 0.65f * Math.Min(1f, _share) : 1f);
            }

            /// <summary>The engine in the red zone: its rpm, not the needle's (2026-12-15).</summary>
            private bool InRed => SpeedoMath.InRed(_r);

            /// <summary>The red zone's colour, pulsing while the RPM is in it.</summary>
            private Color Red
            {
                get
                {
                    if (!_d.redlinePulse || !InRed) return _red;
                    var pulse = 0.55f + 0.45f * (float)(0.5 + 0.5 * Math.Sin(_t * Math.PI * 8));
                    return Lerp(Color.FromArgb(_red.A, Color.White), _red, pulse);
                }
            }

            /// <summary>The colour of the fill at a place of the scale (0–1).</summary>
            private Color FillAt(float p)
            {
                if (_flashOn) return Red;
                if (p >= _redShare) return Red;
                return _d.gradient ? Lerp(_low, _high, p / Math.Max(0.01f, _redShare)) : _low;
            }

            public void Draw()
            {
                // Small dials beside a model other than Legacy (2026-12-15): the model drawn smaller, beside them.
                if (_d.Layout != SpeedoLayout.Legacy && _d.HasSatellites)
                {
                    DrawWithDials();
                    return;
                }
                DrawModel();
            }

            /// <summary>The model itself, filling the units drawn in now.</summary>
            private void DrawModel()
            {
                switch (_d.Layout)
                {
                    case SpeedoLayout.Arc:
                        DrawRound(arc: true);
                        break;
                    case SpeedoLayout.Bar:
                        DrawBar();
                        break;
                    case SpeedoLayout.Column:
                        DrawColumn();
                        break;
                    case SpeedoLayout.Digital:
                        DrawDigital();
                        break;
                    case SpeedoLayout.Twin:
                        DrawTwin();
                        break;
                    case SpeedoLayout.Legacy:
                        DrawLegacy();
                        break;
                    case SpeedoLayout.Panel:
                        DrawPanel();
                        break;
                    case SpeedoLayout.Wide:
                        DrawWide();
                        break;
                    case SpeedoLayout.Compact:
                        DrawCompact();
                        break;
                    default:
                        DrawRound(arc: false);
                        break;
                }
            }

            // ---- Plates and frames ----

            private void Plate(RectangleF r, bool circle)
            {
                // One plate around the model and its small dials, drawn already.
                if (_outerPlate && !circle) return;
                var radius = circle ? r.Width / 2f : _d.cornerRadius;
                using (var path = circle ? Circle(r) : _d.Frame == SpeedoFrame.Angled ? Angled(r, 18f) : RoundRect(r, radius))
                {
                    if (_d.plate && _bg.A > 0)
                        using (var b = new SolidBrush(_bg)) _g.FillPath(b, path);
                    // The box's background picture (2026-12-14), with or without the plate's colour.
                    Overlay.ImageArt.PaintBackground(_g, path, _picture);
                    switch (_d.Frame)
                    {
                        case SpeedoFrame.Plate:
                        case SpeedoFrame.Angled:
                            using (var p = new Pen(_frame, 1.6f)) _g.DrawPath(p, path);
                            break;
                        case SpeedoFrame.Outline:
                            Glow(path, _frame, 1.6f, Math.Max(0.35f, _d.glow));
                            using (var p = new Pen(_frame, 1.6f)) _g.DrawPath(p, path);
                            break;
                        case SpeedoFrame.Bezel:
                            Bezel(r, circle, radius);
                            break;
                    }
                }
            }

            /// <summary>A metal ring: light on top, dark below.</summary>
            private void Bezel(RectangleF r, bool circle, float radius)
            {
                var inner = RectangleF.Inflate(r, -4f, -4f);
                using (var path = circle ? Circle(inner) : RoundRect(inner, Math.Max(0f, radius - 3f)))
                using (var b = new LinearGradientBrush(r, Lerp(_frame, Color.White, 0.45f), Lerp(_frame, Color.Black, 0.55f), 90f))
                using (var p = new Pen(b, 6f))
                    _g.DrawPath(p, path);
                using (var path = circle ? Circle(RectangleF.Inflate(r, -7.5f, -7.5f)) : RoundRect(RectangleF.Inflate(r, -7.5f, -7.5f), Math.Max(0f, radius - 6f)))
                using (var p = new Pen(Color.FromArgb(120, 0, 0, 0), 1f))
                    _g.DrawPath(p, path);
            }

            private static GraphicsPath Circle(RectangleF r)
            {
                var path = new GraphicsPath();
                path.AddEllipse(r);
                return path;
            }

            private static GraphicsPath Angled(RectangleF r, float cut)
            {
                var path = new GraphicsPath();
                path.AddPolygon(new[]
                {
                    new PointF(r.Left + cut, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom - cut),
                    new PointF(r.Right - cut, r.Bottom), new PointF(r.Left, r.Bottom), new PointF(r.Left, r.Top + cut),
                });
                return path;
            }

            private void Glow(GraphicsPath path, Color colour, float width, float strength)
            {
                if (strength <= 0.01f) return;
                foreach (var (extra, alpha) in new[] { (14f, 0.10f), (8f, 0.16f), (4f, 0.26f) })
                {
                    using (var p = new Pen(Alpha(colour, alpha * strength), width + extra * strength) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        _g.DrawPath(p, path);
                }
            }

            // ---- The RPM band ----

            /// <summary>The RPM around an arc: track, red zone, fill (four shapes), glow.</summary>
            private void ArcBand(PointF centre, float radius, float thickness, float start, float sweep, float share)
            {
                var rect = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
                var fill = _d.Fill;
                // Dots are the straight bands' (2026-12-19): on a round scale they draw as segments, so the arc stays filled.
                if (fill == SpeedoFill.Dots) fill = SpeedoFill.Segments;
                if (fill == SpeedoFill.Smooth)
                {
                    using (var p = new Pen(_track, thickness)) _g.DrawArc(p, rect, start, sweep);
                    // The red zone, a thin line on the outer edge.
                    var outer = new RectangleF(rect.X - thickness / 2f - 2f, rect.Y - thickness / 2f - 2f, rect.Width + thickness + 4f, rect.Height + thickness + 4f);
                    using (var p = new Pen(Alpha(_red, 0.8f), 2.5f)) _g.DrawArc(p, outer, start + sweep * _redShare, sweep * (1f - _redShare));
                    if (share <= 0.001f) return;
                    if (_glow > 0.01f)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(rect, start, sweep * Math.Min(1f, share));
                            Glow(path, FillAt(share), thickness * 0.6f, _glow);
                        }
                    }
                    var pieces = Math.Max(12, (int)(sweep / 3f));
                    var lit = Math.Min(1f, share);
                    for (var i = 0; i < pieces; i++)
                    {
                        var a = i / (float)pieces;
                        if (a >= lit) break;
                        var b = Math.Min(lit, (i + 1) / (float)pieces);
                        using (var p = new Pen(FillAt(a), thickness)) _g.DrawArc(p, rect, start + sweep * a, sweep * (b - a) + 0.6f);
                    }
                    return;
                }
                var count = fill == SpeedoFill.Blocks ? Math.Max(4, _d.segments / 2) : _d.segments;
                var gap = fill == SpeedoFill.Blocks ? 3.5f : fill == SpeedoFill.Segments ? 1.4f : 0f;
                var step = sweep / count;
                if (_glow > 0.01f && share > 0.001f)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(rect, start, sweep * Math.Min(1f, share));
                        Glow(path, FillAt(share), thickness * 0.5f, _glow * 0.8f);
                    }
                }
                for (var i = 0; i < count; i++)
                {
                    var a = i / (float)count;
                    var on = a < share;
                    var colour = on ? FillAt(a) : a >= _redShare ? Alpha(_red, 0.35f) : _track;
                    if (colour.A == 0) continue;
                    if (fill == SpeedoFill.Ticks)
                    {
                        var angle = (start + step * (i + 0.5f)) * Math.PI / 180.0;
                        var inner = radius - thickness / 2f;
                        var outerR = radius + thickness / 2f;
                        using (var p = new Pen(colour, Math.Max(1.4f, 2.2f * 40f / count + 0.6f)))
                            _g.DrawLine(p, Point(centre, inner, angle), Point(centre, outerR, angle));
                    }
                    else
                    {
                        using (var p = new Pen(colour, thickness)) _g.DrawArc(p, rect, start + step * i + gap / 2f, Math.Max(0.5f, step - gap));
                    }
                }
            }

            /// <summary>The RPM along a straight band (left to right, or bottom to top).</summary>
            private void LineBand(RectangleF r, bool upright, float share)
            {
                var fill = _d.Fill;
                var length = upright ? r.Height : r.Width;
                // A row of round dots (the owner, 2026-12-19: bars or dots as options); the other shapes draw as they did.
                if (fill == SpeedoFill.Dots)
                {
                    DotBand(r, upright, share);
                    return;
                }
                if (fill == SpeedoFill.Smooth)
                {
                    using (var b = new SolidBrush(_track)) _g.FillRectangle(b, r);
                    var redStart = length * _redShare;
                    var red = upright ? new RectangleF(r.Right + 1.5f, r.Top, 2.5f, length - redStart) : new RectangleF(r.Left + redStart, r.Top - 4f, length - redStart, 2.5f);
                    using (var b = new SolidBrush(Alpha(_red, 0.8f))) _g.FillRectangle(b, red);
                    if (share <= 0.001f) return;
                    var lit = Math.Min(1f, share);
                    var pieces = 40;
                    for (var i = 0; i < pieces; i++)
                    {
                        var a = i / (float)pieces;
                        if (a >= lit) break;
                        var e = Math.Min(lit, (i + 1) / (float)pieces);
                        var piece = upright
                            ? new RectangleF(r.Left, r.Bottom - length * e, r.Width, length * (e - a) + 0.6f)
                            : new RectangleF(r.Left + length * a, r.Top, length * (e - a) + 0.6f, r.Height);
                        using (var b = new SolidBrush(FillAt(a))) _g.FillRectangle(b, piece);
                    }
                    if (_glow > 0.01f)
                    {
                        var litRect = upright ? new RectangleF(r.Left, r.Bottom - length * lit, r.Width, length * lit) : new RectangleF(r.Left, r.Top, length * lit, r.Height);
                        using (var path = new GraphicsPath())
                        {
                            path.AddRectangle(litRect);
                            Glow(path, FillAt(lit), 1f, _glow * 0.7f);
                        }
                    }
                    return;
                }
                var count = fill == SpeedoFill.Blocks ? Math.Max(4, _d.segments / 2) : _d.segments;
                var gap = fill == SpeedoFill.Blocks ? 3f : fill == SpeedoFill.Segments ? 1.2f : 0f;
                var step = length / count;
                for (var i = 0; i < count; i++)
                {
                    var a = i / (float)count;
                    var on = a < share;
                    var colour = on ? FillAt(a) : a >= _redShare ? Alpha(_red, 0.35f) : _track;
                    if (colour.A == 0) continue;
                    RectangleF piece;
                    if (fill == SpeedoFill.Ticks)
                    {
                        var w = Math.Max(1.2f, step * 0.35f);
                        piece = upright
                            ? new RectangleF(r.Left, r.Bottom - step * (i + 0.5f) - w / 2f, r.Width, w)
                            : new RectangleF(r.Left + step * (i + 0.5f) - w / 2f, r.Top, w, r.Height);
                    }
                    else
                    {
                        piece = upright
                            ? new RectangleF(r.Left, r.Bottom - step * (i + 1) + gap / 2f, r.Width, Math.Max(0.5f, step - gap))
                            : new RectangleF(r.Left + step * i + gap / 2f, r.Top, Math.Max(0.5f, step - gap), r.Height);
                    }
                    if (on && _glow > 0.01f)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddRectangle(piece);
                            Glow(path, colour, 0.5f, _glow * 0.5f);
                        }
                    }
                    using (var b = new SolidBrush(colour)) _g.FillRectangle(b, piece);
                }
            }

            // ---- The ghost (ADR-0029): purple, never named ----

            /// <summary>The ghost on a round scale: a purple tip on the band's outer edge, pointing in.</summary>
            private void GhostTip(PointF centre, float edge, float angleDegrees, float size)
            {
                var a = angleDegrees * Math.PI / 180.0;
                var side = a + Math.PI / 2.0;
                var tip = Point(centre, edge - size * 0.15f, a);
                var back = Point(centre, edge + size, a);
                var half = size * 0.6f;
                var shape = new[]
                {
                    tip,
                    new PointF(back.X + half * (float)Math.Cos(side), back.Y + half * (float)Math.Sin(side)),
                    new PointF(back.X - half * (float)Math.Cos(side), back.Y - half * (float)Math.Sin(side)),
                };
                using (var b = new SolidBrush(_ghostColour)) _g.FillPolygon(b, shape);
                // A dark edge, so the tip reads over a light plate or the game.
                using (var p = new Pen(Color.FromArgb(140, 0, 0, 0), 1f)) _g.DrawPolygon(p, shape);
            }

            /// <summary>The ghost on a straight band: a thin purple line across it, a little longer than the band is thick.</summary>
            private void GhostLine(RectangleF r, bool upright)
            {
                if (!_ghost.HasValue) return;
                var share = Math.Min(1f, _ghostShare);
                using (var p = new Pen(_ghostColour, 2f))
                {
                    if (upright)
                    {
                        var y = r.Bottom - r.Height * share;
                        _g.DrawLine(p, r.Left - 3f, y, r.Right + 3f, y);
                    }
                    else
                    {
                        var x = r.Left + r.Width * share;
                        _g.DrawLine(p, x, r.Top - 3f, x, r.Bottom + 3f);
                    }
                }
            }

            /// <summary>The ghost's gear, small and purple, on the gear box's top corner.</summary>
            /// <summary>
            /// The gear's piece: its box with the shift arrow beside it (when the design shows it) and the ghost's gear
            /// on its corner, so they move together and stay inside the speedometer. The same with or without a ghost
            /// on the track, so a moved gear never jumps.
            /// </summary>
            private RectangleF GearSpan(RectangleF r, bool arrowRight = true, bool ring = false)
            {
                var span = r;
                if (_d.gearChevrons && ring) span = RectangleF.Union(span, ChevronSpan(r));
                if (_d.showShiftArrow)
                {
                    var s = Math.Min(14f, r.Height * 0.32f);
                    var x = arrowRight ? r.Right + 5f : r.Left - 5f - s;
                    span = RectangleF.Union(span, new RectangleF(x, r.Top + r.Height * 0.5f - s * 0.5f, s, s));
                }
                var size = Math.Max(9f, Math.Min(16f, r.Height * 0.3f));
                var w = Math.Max(size * 1.3f, Measure("8", FontFor(_d.Font, size, _d.italic)) + 6f);
                return RectangleF.Union(span, GhostGearBox(r, arrowRight, w, size * 1.35f));
            }

            /// <summary>
            /// Where the ghost's gear sits, on the side away from the shift arrow: the box's top corner, or, on the compact card,
            /// whose figure fills its box, beside it at mid-height, as the arrow is on the other side.
            /// </summary>
            private RectangleF GhostGearBox(RectangleF r, bool arrowRight, float w, float h) =>
                _d.Layout == SpeedoLayout.Compact
                    ? new RectangleF(arrowRight ? r.Left - 4f - w : r.Right + 4f, r.Top + (r.Height - h) / 2f, w, h)
                    : new RectangleF(arrowRight ? r.Left - w * 0.4f : r.Right - w * 0.6f, r.Top - h * 0.4f, w, h);

            private void GhostGear(RectangleF r, bool arrowRight)
            {
                if (!_ghost.HasValue) return;
                var text = SpeedoMath.GearText(_ghost.Value.Gear);
                var size = Math.Max(9f, Math.Min(16f, r.Height * 0.3f));
                var font = FontFor(_d.Font, size, _d.italic);
                var w = Math.Max(size * 1.3f, Measure(text, font) + 6f);
                var h = size * 1.35f;
                var box = GhostGearBox(r, arrowRight, w, h);
                using (var path = RoundRect(box, Math.Min(3f, h / 3f)))
                {
                    using (var b = new SolidBrush(Color.FromArgb(230, Lerp(_bg, Color.Black, 0.45f)))) _g.FillPath(b, path);
                    using (var p = new Pen(_ghostColour, 1.2f)) _g.DrawPath(p, path);
                }
                Text(text, font, _ghostColour, box, StringAlignment.Center);
            }

            private string? GhostSpeedText => _ghost.HasValue
                ? ((int)Math.Round(SpeedoMath.SpeedIn(_ghost.Value.Speed, _u.Mph))).ToString(CultureInfo.InvariantCulture)
                : null;

            /// <summary>A piece of a line of small texts: its colour, and the space before it (in font sizes).</summary>
            private struct Piece
            {
                public string Text;
                public Color Colour;
                public float Gap;

                public Piece(string text, Color colour, float gap)
                {
                    Text = text;
                    Colour = colour;
                    Gap = gap;
                }
            }

            /// <summary>A value of the small lines, and the ghost's (purple, after it) when there is one.</summary>
            private struct Extra
            {
                public string Text;
                public string? Ghost;

                public Extra(string text, string? ghost = null)
                {
                    Text = text;
                    Ghost = ghost;
                }
            }

            /// <summary>The small values in a row, each followed by the ghost's.</summary>
            private List<Piece> Line(List<Extra> extras, Color colour)
            {
                var pieces = new List<Piece>();
                foreach (var e in extras)
                {
                    pieces.Add(new Piece(e.Text, colour, pieces.Count == 0 ? 0f : 1.1f));
                    if (e.Ghost != null) pieces.Add(new Piece(e.Ghost, _ghostColour, 0.35f));
                }
                return pieces;
            }

            /// <summary>Texts of different colours in one row, made smaller when they do not fit.</summary>
            private void Pieces(List<Piece> pieces, Font font, RectangleF r, StringAlignment align)
            {
                if (pieces.Count == 0) return;
                font = Fitted(pieces, font, r.Width);
                PiecesAt(pieces, font, Start(r, Width(pieces, font), align), r);
            }

            private float Width(List<Piece> pieces, Font font)
            {
                var total = 0f;
                foreach (var p in pieces) total += p.Gap * font.Size + Measure(p.Text, font);
                return total;
            }

            private static PointF Point(PointF c, float radius, double radians) =>
                new PointF(c.X + radius * (float)Math.Cos(radians), c.Y + radius * (float)Math.Sin(radians));

            /// <summary>Major marks every 1,000 RPM (with the number), and the minor marks between.</summary>
            private void Scale(PointF centre, float radius, float start, float sweep, float max, float step, bool numbers, float numberRadius, Func<float, string> label,
                               bool redZone = true, int numberEvery = 1, float numberSize = 13f)
            {
                if (max <= 0f) return;
                var majors = (int)Math.Floor(max / step);
                for (var i = 0; i <= majors; i++)
                {
                    var p = i * step / max;
                    var angle = (start + sweep * p) * Math.PI / 180.0;
                    var red = redZone && p >= _redShare;
                    if (_d.ticks)
                    {
                        using (var pen = new Pen(red ? _red : _text, 2.2f))
                            _g.DrawLine(pen, Point(centre, radius, angle), Point(centre, radius - 10f, angle));
                        if (i < majors)
                        {
                            for (var m = 1; m <= _d.minorTicks; m++)
                            {
                                var pm = (i + m / (float)(_d.minorTicks + 1)) * step / max;
                                if (pm > 1f) break;
                                var am = (start + sweep * pm) * Math.PI / 180.0;
                                using (var pen = new Pen(Alpha(redZone && pm >= _redShare ? _red : _dim, 0.9f), 1.1f))
                                    _g.DrawLine(pen, Point(centre, radius, am), Point(centre, radius - 5f, am));
                            }
                        }
                    }
                    if (numbers && i % numberEvery == 0)
                    {
                        var at = Point(centre, numberRadius, angle);
                        var font = FontFor(_d.Font, numberSize, _d.italic);
                        Text(label(i * step), font, red ? _red : _text, new RectangleF(at.X - 20f, at.Y - 9f, 40f, 18f), StringAlignment.Center);
                    }
                }
            }

            private void Needle(PointF c, float length, float angleDegrees)
            {
                if (_d.Needle == SpeedoNeedle.None) return;
                var a = angleDegrees * Math.PI / 180.0;
                var tip = Point(c, length, a);
                var back = Point(c, -length * 0.14f, a);
                var side = a + Math.PI / 2.0;
                switch (_d.Needle)
                {
                    case SpeedoNeedle.Line:
                        using (var p = new Pen(_needle, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            _g.DrawLine(p, back, tip);
                        break;
                    case SpeedoNeedle.Glow:
                        using (var path = new GraphicsPath())
                        {
                            path.AddLine(c, tip);
                            Glow(path, _needle, 2f, Math.Max(0.5f, _d.glow));
                        }
                        using (var p = new Pen(Lerp(_needle, Color.White, 0.35f), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            _g.DrawLine(p, c, tip);
                        break;
                    case SpeedoNeedle.Wedge:
                        using (var b = new SolidBrush(_needle))
                            _g.FillPolygon(b, new[] { tip, Point(c, 6f, side), Point(c, -length * 0.1f, a), Point(c, -6f, side) });
                        break;
                    default:
                        using (var b = new SolidBrush(_needle))
                            _g.FillPolygon(b, new[] { tip, Point(back, 3.5f, side), Point(back, -3.5f, side) });
                        break;
                }
                // The cap in the middle.
                using (var b = new SolidBrush(Lerp(_frame, Color.Black, 0.3f))) _g.FillEllipse(b, c.X - 9f, c.Y - 9f, 18f, 18f);
                using (var b = new SolidBrush(_needle)) _g.FillEllipse(b, c.X - 4f, c.Y - 4f, 8f, 8f);
            }

            // ---- Texts and small parts ----

            private void Text(string s, Font font, Color colour, RectangleF r, StringAlignment align, StringAlignment line = StringAlignment.Center)
            {
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = align, LineAlignment = line, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
                using (var b = new SolidBrush(colour))
                    _g.DrawString(s, font, b, r, sf);
            }

            private string SpeedText => ((int)Math.Round(SpeedoMath.SpeedIn(_r.Speed, _u.Mph))).ToString(CultureInfo.InvariantCulture);

            private string RpmText => ((int)Math.Round(_r.Rpm / 10f) * 10).ToString("N0", T.Culture) + " rpm";

            private string PowerText => ((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture) + " " + _u.PowerLabel;

            private string BoostText => BoostNumber(_r.Boost) + " " + _u.BoostLabel;

            /// <summary>
            /// The boost as a number in the player's unit, never under zero; an engine without a turbo (under 1 psi seen, as the
            /// light models count it) shows "–" and not a raw value that can be negative (C3 of the 2026-12-21 sweep).
            /// </summary>
            private string BoostNumber(float psi) =>
                HasTurbo && !float.IsNaN(psi) ? UnitText.BoostNumber(psi, _u.Choice.boost, T.Culture) : "–";

            private bool HasTurbo => _r.MaxBoost >= 1f;

            private string? ClockText
            {
                get
                {
                    switch (_d.Clock)
                    {
                        case SpeedoClock.Real: return (FixedNow ?? DateTime.Now).ToString("HH:mm", CultureInfo.InvariantCulture);
                        case SpeedoClock.RaceTime: return Time(_r.RaceTime);
                        case SpeedoClock.LapTime: return Time(_r.LapTime);
                        default: return null;
                    }
                }
            }

            private static string Time(float seconds)
            {
                if (seconds <= 0f || float.IsNaN(seconds)) return "0:00.0";
                var m = (int)(seconds / 60f);
                return m.ToString(CultureInfo.InvariantCulture) + ":" + (seconds - m * 60f).ToString("00.0", CultureInfo.InvariantCulture);
            }

            /// <summary>The speed in big numbers, and the unit under it (with the ghost's speed after it, in purple).</summary>
            private void Speed(RectangleF r, float size, bool unitBelow = true)
            {
                if (!_d.showSpeed) return;
                var font = FontFor(_d.Font, size * _d.speedSize, _d.italic);
                var unitFont = FontFor(_d.Font, Math.Max(9f, size * 0.24f), _d.italic);
                var ghost = GhostSpeedText;
                if ((_d.showUnit || ghost != null) && unitBelow)
                {
                    var unitHeight = unitFont.Size * 1.2f;
                    Text(SpeedText, font, _text, new RectangleF(r.X, r.Y, r.Width, r.Height - unitHeight), StringAlignment.Center);
                    var row = new List<Piece>();
                    if (_d.showUnit) row.Add(new Piece(_u.SpeedLabel, _dim, 0f));
                    if (ghost != null) row.Add(new Piece(ghost, _ghostColour, row.Count == 0 ? 0f : 0.5f));
                    Pieces(row, unitFont, new RectangleF(r.X, r.Bottom - unitHeight, r.Width, unitHeight), StringAlignment.Center);
                }
                else
                {
                    Text(SpeedText, font, _text, r, StringAlignment.Center);
                }
            }

            /// <summary>The gear: in a box or a ring, popping on a change, with the shift arrow beside it.</summary>
            private void Gear(RectangleF r, bool ring, bool arrowRight = true)
            {
                if (!_d.showGear) return;
                var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r);
                // Down: a gear lower would pull clearly harder (from the engine's learned curve).
                var down = _d.showShiftArrow && !shift && _r.ShiftDown;
                var border = shift ? Green : down ? Blue : InRed ? Red : Alpha(_accent, 0.85f);
                using (var path = ring ? Circle(r) : RoundRect(r, Math.Min(_d.cornerRadius, r.Height / 3f)))
                {
                    using (var b = new SolidBrush(Color.FromArgb(Math.Min(200, (int)(_bg.A * 0.9f) + 40), Lerp(_bg, Color.Black, 0.3f)))) _g.FillPath(b, path);
                    using (var p = new Pen(border, 2f)) _g.DrawPath(p, path);
                }
                var font = FontFor(_d.Font, r.Height * 0.72f * _d.gearSize * pop, _d.italic);
                Text(SpeedoMath.GearText(_r.Gear), font, shift ? Green : down ? Blue : _text, r, StringAlignment.Center);
                GhostGear(r, arrowRight);
                if (_d.gearChevrons) GearChevrons(r, ring, shift, down);
                if (!shift && !down) return;
                // The shift arrow, outside the box: up in green, down in blue.
                var s = Math.Min(14f, r.Height * 0.32f);
                var x = arrowRight ? r.Right + 5f : r.Left - 5f - s;
                var y = r.Top + r.Height * 0.5f - s * 0.5f;
                using (var b = new SolidBrush(shift ? Green : Blue))
                    _g.FillPolygon(b, shift
                        ? new[] { new PointF(x + s / 2f, y), new PointF(x + s, y + s), new PointF(x, y + s) }
                        : new[] { new PointF(x, y), new PointF(x + s, y), new PointF(x + s / 2f, y + s) });
            }

            /// <summary>TC, ABS and STAB: dim when off, lit when on.</summary>
            private void Lights(RectangleF r, bool vertical = false, bool alignLeft = false, bool alignRight = false)
            {
                // Each light its own option (2026-12-12): the ones shown close up, with no gap where one is off.
                var chips = new List<(string text, Color colour, bool on)>();
                if (_d.showTc) chips.Add(("TC", Amber, _r.Tc));
                if (_d.showAbs) chips.Add(("ABS", Amber, _r.Abs));
                if (_d.showStability) chips.Add(("STAB", _r.Stab == 2 ? _red : Yellow, _r.Stab > 0));
                if (chips.Count == 0) return;
                // In Legacy's look: pieces of a ring (2026-12-15).
                if (_d.ringChips && !vertical)
                {
                    RingLights(ChipsRow(r, chips.Count, alignLeft, alignRight), chips);
                    return;
                }
                var gap = 4f;
                var font = FontFor(SpeedoFont.Condensed, vertical ? Math.Min(12f, r.Width * 0.3f) : Math.Min(12f, r.Height * 0.7f), false);
                for (var i = 0; i < chips.Count; i++)
                {
                    RectangleF chip;
                    if (vertical)
                    {
                        var h = (r.Height - gap * (chips.Count - 1)) / chips.Count;
                        chip = new RectangleF(r.Left, r.Top + i * (h + gap), r.Width, h);
                    }
                    else
                    {
                        var w = Math.Min(Math.Max(40f, r.Height * 2.6f), (r.Width - gap * (chips.Count - 1)) / chips.Count);
                        var total = w * chips.Count + gap * (chips.Count - 1);
                        var left = alignLeft ? r.Left : alignRight ? r.Right - total : r.Left + (r.Width - total) / 2f;
                        chip = new RectangleF(left + i * (w + gap), r.Top, w, r.Height);
                    }
                    var (text, colour, on) = chips[i];
                    using (var path = RoundRect(chip, Math.Min(2f + _d.cornerRadius / 4f, chip.Height / 2f)))
                    {
                        if (on)
                        {
                            using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                        }
                        else
                        {
                            using (var p = new Pen(Alpha(_dim, 0.45f), 1f)) _g.DrawPath(p, path);
                        }
                    }
                    Text(text, font, on ? Color.FromArgb(0x10, 0x10, 0x10) : Alpha(_dim, 0.6f), chip, StringAlignment.Center);
                }
            }

            /// <summary>
            /// A row of shift lights across the gear's ideal zone (from the engine's learned curve, or the red
            /// zone until then): green, then yellow, then red (or the design's colours), from the left or from
            /// both ends; all flash past the shift point and at the limiter.
            /// </summary>
            /// <param name="line">How thick the crown or the straight bar is drawn (0: from the box's height).</param>
            private void ShiftLights(RectangleF r, float line = 0f)
            {
                if (!_d.showShiftLights) return;
                // Legacy's crown and straight bar, in every model since 2026-12-15 (Legacy draws its own over its dial).
                if (_d.Layout != SpeedoLayout.Legacy && _d.LightShape != SpeedoLightShape.Row)
                {
                    if (_d.LightShape == SpeedoLightShape.Straight) StraightIn(r, line);
                    else CrownIn(r, line);
                    return;
                }
                var n = _d.shiftLights;
                var on = SpeedoMath.ShiftLightsOn(_r, _d.shiftLightsFrom, n);
                var flash = (_r.AtLimiter || SpeedoMath.PastShift(_r)) && (_t * 10.0) % 1.0 < 0.5;
                var size = Math.Min(r.Height, (r.Width - (n - 1) * 3f) / n);
                var total = size * n + (n - 1) * 3f;
                for (var i = 0; i < n; i++)
                {
                    var (lit, colour) = LightAt(i, n, on, flash);
                    var dot = new RectangleF(r.Left + (r.Width - total) / 2f + i * (size + 3f), r.Top + (r.Height - size) / 2f, size, size);
                    if (lit)
                    {
                        if (_glow > 0.01f)
                        {
                            using (var path = Circle(dot)) Glow(path, colour, 0.5f, _glow * 0.6f);
                        }
                        using (var b = new SolidBrush(colour)) _g.FillEllipse(b, dot);
                    }
                    else
                    {
                        using (var b = new SolidBrush(Alpha(colour, 0.16f))) _g.FillEllipse(b, dot);
                    }
                }
            }

            /// <summary>Throttle and brake, two thin bars side by side.</summary>
            private void Pedals(RectangleF r, bool upright)
            {
                if (!_d.showPedals) return;
                var ghostThrottle = _ghost.HasValue ? _ghost.Value.Throttle : float.NaN;
                var ghostBrake = _ghost.HasValue ? _ghost.Value.Brake : float.NaN;
                if (upright)
                {
                    var w = (r.Width - 3f) / 2f;
                    Bar(new RectangleF(r.Left, r.Top, w, r.Height), _r.Throttle, Green, true, ghostThrottle);
                    Bar(new RectangleF(r.Left + w + 3f, r.Top, w, r.Height), _r.Brake, _red, true, ghostBrake);
                }
                else
                {
                    var h = (r.Height - 3f) / 2f;
                    Bar(new RectangleF(r.Left, r.Top, r.Width, h), _r.Throttle, Green, false, ghostThrottle);
                    Bar(new RectangleF(r.Left, r.Top + h + 3f, r.Width, h), _r.Brake, _red, false, ghostBrake);
                }
            }

            /// <param name="ghost">The ghost's pedal (0–1): a thin purple tick across the bar; NaN for none.</param>
            private void Bar(RectangleF r, float share, Color colour, bool upright, float ghost = float.NaN)
            {
                using (var b = new SolidBrush(_track.A > 0 ? _track : Color.FromArgb(50, 255, 255, 255))) _g.FillRectangle(b, r);
                share = Math.Max(0f, Math.Min(1f, share));
                var lit = upright ? new RectangleF(r.Left, r.Bottom - r.Height * share, r.Width, r.Height * share) : new RectangleF(r.Left, r.Top, r.Width * share, r.Height);
                using (var b = new SolidBrush(colour)) _g.FillRectangle(b, lit);
                if (float.IsNaN(ghost)) return;
                ghost = Math.Max(0f, Math.Min(1f, ghost));
                using (var p = new Pen(_ghostColour, 1.6f))
                {
                    if (upright)
                    {
                        var y = r.Bottom - r.Height * ghost;
                        _g.DrawLine(p, r.Left - 1.5f, y, r.Right + 1.5f, y);
                    }
                    else
                    {
                        var x = r.Left + r.Width * ghost;
                        _g.DrawLine(p, x, r.Top - 1.5f, x, r.Bottom + 1.5f);
                    }
                }
            }

            /// <summary>
            /// The small lines' values, each a piece of its own (the owner, 2026-12-08): RPM in numbers, power,
            /// boost and the clock, as asked; each with the ghost's.
            /// </summary>
            private List<(SpeedoPart part, Extra extra)> Values(bool withClock)
            {
                var lines = new List<(SpeedoPart, Extra)>();
                var g = _ghost;
                if (_d.showRpm) lines.Add((SpeedoPart.Rpm, new Extra(RpmText, g.HasValue ? GhostRpm(g.Value) : null)));
                if (_d.showPower) lines.Add((SpeedoPart.Power, new Extra(PowerText, g.HasValue ? GhostPower(g.Value) : null)));
                if (_d.showBoost) lines.Add((SpeedoPart.Boost, new Extra(BoostText, g.HasValue ? GhostBoost(g.Value) : null)));
                if (withClock && ClockText is string clock) lines.Add((SpeedoPart.Clock, new Extra(clock)));
                return lines;
            }

            private static string GhostRpm(GhostValues g) => ((int)Math.Round(g.Rpm / 10f) * 10).ToString("N0", T.Culture);

            private string GhostPower(GhostValues g) => ((int)Math.Round(SpeedoMath.PowerIn(g.Power, _u.Power))).ToString(CultureInfo.InvariantCulture);

            private string? GhostBoost(GhostValues g) => HasTurbo ? BoostNumber(g.Boost) : null;

            // ---- The layouts ----

            private float Measure(string s, Font font) => _g.MeasureString(s, font, PointF.Empty, StringFormat.GenericTypographic).Width;

            private void DrawRound(bool arc)
            {
                // Dial: a circle 300 wide. Arc: the same circle, cut at the bottom (258 tall).
                var centre = new PointF(150f, arc ? 148f : 150f);
                var outer = arc ? new RectangleF(4f, 4f, 292f, _h - 8f) : new RectangleF(4f, 4f, 292f, 292f);
                Plate(outer, circle: !arc && _d.Frame != SpeedoFrame.Angled);
                var radius = (arc ? 118f : 120f) - (_d.Frame == SpeedoFrame.Bezel ? 6f : 0f);
                var bandRadius = radius - _d.thickness / 2f;
                var maxRpm = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                var scaleRadius = bandRadius - _d.thickness / 2f - 3f;
                // The rev counter: the band's whole circle (the arc shows only its sweep); its needle is drawn last.
                var dial = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
                Part(SpeedoPart.Tach, dial, () =>
                {
                    ArcBand(centre, bandRadius, _d.thickness, _d.startAngle, _d.sweepAngle, _share);
                    if (_ghost.HasValue) GhostTip(centre, bandRadius + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * _ghostShare, 9f);
                    if (_d.ticks || _d.tickNumbers)
                        Scale(centre, scaleRadius, _d.startAngle, _d.sweepAngle, maxRpm, 1000f, _d.tickNumbers, scaleRadius - (_d.ticks ? 22f : 10f),
                              v => ((int)(v / 1000f)).ToString(CultureInfo.InvariantCulture));
                });
                var hasNeedle = _d.Needle != SpeedoNeedle.None;
                var lights = new RectangleF(100f, centre.Y - 66f, 100f, 8f);
                if (_d.LightShape == SpeedoLightShape.Crown)
                {
                    // Legacy's crown, hugging the band from 10 to 2 o'clock, clear of the ghost's tip (2026-12-15).
                    var inner = radius + 12f;
                    Part(SpeedoPart.ShiftLights, ArcBounds(centre, inner, inner + 7f, 218f, 104f), () => CrownAround(centre, inner, inner + 7f));
                }
                else Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));

                // With a needle the speed sits below the middle (the needle's cap is in it) and the first two values
                // above it; without one, the speed is in the middle. The rest, and the clock, in the line at the bottom.
                var values = Values(withClock: false);
                if (hasNeedle)
                {
                    var small = FontFor(_d.Font, 12f, _d.italic);
                    for (var i = 0; i < Math.Min(2, values.Count); i++)
                        ValueRow(values.GetRange(i, 1), small, new RectangleF(90f, centre.Y - 50f + i * 15f, 120f, 15f), StringAlignment.Center);
                    values.RemoveRange(0, Math.Min(2, values.Count));
                }
                var speedSize = hasNeedle ? (arc ? 34f : 40f) : (arc ? 60f : 64f);
                var speedHeight = !_d.showSpeed ? 0f : Math.Min(110f, speedSize * _d.speedSize * 1.1f + (_d.showUnit ? speedSize * 0.3f : 0f));
                var speedTop = hasNeedle ? centre.Y + 14f : centre.Y - speedHeight * 0.62f;
                var speed = new RectangleF(50f, speedTop, 200f, speedHeight);
                Part(SpeedoPart.Speed, SpeedSpan(speed, speedSize), () => Speed(speed, speedSize));
                if (ClockText is string clock) values.Add((SpeedoPart.Clock, new Extra(clock)));
                var lineFont = FontFor(_d.Font, 11.5f, _d.italic);
                if (arc)
                {
                    // Between the arc's two ends: the small line, then the lights; the gear in a ring on the right.
                    var ring = 44f * Math.Min(1.3f, _d.gearSize);
                    var gear = new RectangleF(244f - ring, _h - 18f - ring, ring, ring);
                    Part(SpeedoPart.Gear, GearSpan(gear, arrowRight: false, ring: true), () => Gear(gear, ring: true, arrowRight: false));
                    var pedals = new RectangleF(56f, _h - 60f, 14f, 40f);
                    Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: true));
                    var chips = new RectangleF(90f, _h - 26f, 110f, 14f);
                    Part(SpeedoPart.Assists, ChipsSpan(chips), () => Lights(chips));
                    ValueRow(values, lineFont, new RectangleF(70f, _h - 44f, 160f, 15f), StringAlignment.Center);
                }
                else
                {
                    var gearSize = hasNeedle ? 26f : 32f;
                    var gearHeight = gearSize * 1.15f;
                    var gearTop = Math.Max(speedTop + speedHeight + 4f, centre.Y + (hasNeedle ? 60f : 30f));
                    var gear = new RectangleF(150f - gearSize * 0.8f, gearTop, gearSize * 1.6f, gearHeight);
                    Part(SpeedoPart.Gear, GearSpan(gear), () => Gear(gear, ring: false));
                    var pedals = new RectangleF(150f - gearSize * 0.8f - 22f, gearTop + 2f, 12f, gearHeight - 4f);
                    Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: true));
                    var lightsTop = gearTop + gearHeight + 6f;
                    var chips = new RectangleF(95f, lightsTop, 110f, 14f);
                    Part(SpeedoPart.Assists, ChipsSpan(chips), () => Lights(chips));
                    ValueRow(values, lineFont, new RectangleF(90f, lightsTop + 16f, 120f, 15f), StringAlignment.Center);
                }
                if (hasNeedle) Part(SpeedoPart.Tach, dial, () => Needle(centre, scaleRadius - 4f, _d.startAngle + _d.sweepAngle * _share), record: false);
            }

            /// <summary>
            /// A text's outline as the font draws it, its baseline at y = 0 and its start at x = 0. Unlike a
            /// drawn string, an outline can be sized, spaced and centred on its ink exactly.
            /// </summary>
            private static GraphicsPath Shape(string s, Font font)
            {
                var path = new GraphicsPath();
                var family = font.FontFamily;
                var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
                path.AddString(s, family, (int)font.Style, font.Size, new PointF(0f, -ascent), StringFormat.GenericTypographic);
                return path;
            }

            /// <summary>
            /// The scale that makes <paramref name="sample"/>'s ink <paramref name="inkHeight"/> tall in this
            /// font, and how far below the baseline its ink then ends.
            /// </summary>
            private static float InkScale(Font font, string sample, float inkHeight, out float below)
            {
                using (var path = Shape(sample, font))
                {
                    var ink = path.GetBounds();
                    var k = ink.Height > 0f ? inkHeight / ink.Height : 1f;
                    below = ink.Bottom * k;
                    return k;
                }
            }

            /// <summary>Scales an outline about the origin: <paramref name="kx"/> sideways, <paramref name="ky"/> up and down.</summary>
            private static void Scale(GraphicsPath path, float kx, float ky)
            {
                using (var m = new Matrix())
                {
                    m.Scale(kx, ky);
                    path.Transform(m);
                }
            }

            /// <summary>
            /// Fills an outline moved by (<paramref name="dx"/>, <paramref name="dy"/>), made heavier by a line
            /// <paramref name="weight"/> wide around it.
            /// </summary>
            private void Fill(GraphicsPath path, Color colour, float dx, float dy, float weight = 0f)
            {
                using (var move = new Matrix())
                {
                    move.Translate(dx, dy);
                    path.Transform(move);
                }
                if (weight <= 0f || colour.A == 255)
                {
                    using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                    if (weight > 0f)
                        using (var p = new Pen(colour, weight) { LineJoin = LineJoin.Round }) _g.DrawPath(p, path);
                    return;
                }
                FillSeeThrough(path, colour, weight);
            }

            /// <summary>
            /// A see-through letter made heavier: drawn whole and solid on a layer of its own, then laid on at
            /// its colour's share. Drawn straight, the line would lie over the fill's edge and show as a
            /// brighter outline.
            /// </summary>
            private void FillSeeThrough(GraphicsPath path, Color colour, float weight)
            {
                using (var toPixels = _g.Transform)
                using (var pixels = (GraphicsPath)path.Clone())
                {
                    pixels.Transform(toPixels);
                    var elements = toPixels.Elements;
                    var scale = (float)Math.Sqrt(Math.Abs(elements[0] * elements[3] - elements[1] * elements[2]));
                    var line = weight * scale;
                    var bounds = pixels.GetBounds();
                    var left = (int)Math.Floor(bounds.Left - line) - 2;
                    var top = (int)Math.Floor(bounds.Top - line) - 2;
                    var width = (int)Math.Ceiling(bounds.Right + line) + 2 - left;
                    var height = (int)Math.Ceiling(bounds.Bottom + line) + 2 - top;
                    if (width <= 0 || height <= 0 || (long)width * height > 4_000_000L) return;
                    using (var layer = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                    {
                        using (var lg = Graphics.FromImage(layer))
                        using (var b = new SolidBrush(Color.FromArgb(255, colour)))
                        using (var p = new Pen(Color.FromArgb(255, colour), line) { LineJoin = LineJoin.Round })
                        {
                            lg.SmoothingMode = _g.SmoothingMode;
                            lg.PixelOffsetMode = _g.PixelOffsetMode;
                            lg.TranslateTransform(-left, -top);
                            lg.FillPath(b, pixels);
                            lg.DrawPath(p, pixels);
                        }
                        using (var share = new ImageAttributes())
                        {
                            share.SetColorMatrix(new ColorMatrix { Matrix33 = colour.A / 255f });
                            var state = _g.Save();
                            try
                            {
                                // One layer pixel on one screen pixel.
                                _g.ResetTransform();
                                _g.InterpolationMode = InterpolationMode.NearestNeighbor;
                                _g.PixelOffsetMode = PixelOffsetMode.Half;
                                _g.DrawImage(layer, new Rectangle(left, top, width, height), 0, 0, width, height, GraphicsUnit.Pixel, share);
                            }
                            finally
                            {
                                _g.Restore(state);
                            }
                        }
                    }
                }
            }

            /// <summary>
            /// A word along a circle, centred on an angle (degrees from 12 o'clock, clockwise): the middle of
            /// the letters on the circle, each letter turned with it. <paramref name="bold"/>: a line of that
            /// width around each letter, which makes it that much heavier.
            /// </summary>
            private void ArcText(PointF c, float radius, float mid, string text, Font font, float scale, Color colour, float bold = 0f)
            {
                // The game's letters here are wider than Barlow's, and spaced a little wider than the font does.
                const float widen = 1.12f;
                const float spacing = 1.2f;
                float middle;
                using (var all = Shape(text, font))
                {
                    Scale(all, scale, scale);
                    var ink = all.GetBounds();
                    middle = ink.Y + ink.Height / 2f;
                }
                var widths = new float[text.Length];
                var total = 0f;
                for (var i = 0; i < text.Length; i++)
                {
                    widths[i] = Measure(text[i].ToString(), font) * scale * widen * spacing;
                    total += widths[i];
                }
                // The first letter's left side and the last one's right side add no space.
                var degreesPerPx = 180f / (float)Math.PI / radius;
                var extra = total - total / spacing;
                var angle = mid - (total - extra / text.Length) * degreesPerPx / 2f;
                using (var word = new GraphicsPath())
                {
                    for (var i = 0; i < text.Length; i++)
                    {
                        var a = angle + widths[i] / spacing * degreesPerPx / 2f;
                        using (var glyph = Shape(text[i].ToString(), font))
                        using (var turn = new Matrix())
                        {
                            Scale(glyph, scale * widen, scale);
                            var ink = glyph.GetBounds();
                            var at = Point(c, radius, (a - 90f) * Math.PI / 180.0);
                            turn.Translate(at.X, at.Y);
                            turn.Rotate(a);
                            turn.Translate(-(ink.X + ink.Width / 2f), -middle);
                            glyph.Transform(turn);
                            word.AddPath(glyph, false);
                        }
                        angle += widths[i] * degreesPerPx;
                    }
                    Fill(word, colour, 0f, 0f, bold);
                }
            }

            private void DrawTwin()
            {
                // Two gauges on a 300 x 180 plate: speed on the left, RPM on the right; a row under them.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var radius = 62f;
                var left = new PointF(80f, 76f);
                var right = new PointF(220f, 76f);
                var maxSpeed = _u.Mph ? (_r.Speed * 2.24f > 190f ? 250f : 200f) : (_r.Speed * 3.6f > 300f ? 400f : 320f);
                var speedShare = Math.Min(1.02f, SpeedoMath.SpeedIn(_r.Speed, _u.Mph) / maxSpeed);
                var band = radius - _d.thickness / 2f - 2f;
                var scaleRadius = band - _d.thickness / 2f - 2f;
                var reach = radius + (_d.Frame == SpeedoFrame.Bezel ? 6f : 0f);
                RectangleF Gauge(PointF c) => new RectangleF(c.X - reach, c.Y - reach, reach * 2f, reach * 2f);
                void Bezels(PointF centre)
                {
                    if (_d.Frame == SpeedoFrame.Bezel)
                        Bezel(new RectangleF(centre.X - radius - 6f, centre.Y - radius - 6f, (radius + 6f) * 2f, (radius + 6f) * 2f), true, radius + 6f);
                }

                // The speed's gauge has no red zone: a plain fill and its own scale. Its numbers are a piece of their own.
                Part(SpeedoPart.SpeedDial, Gauge(left), () =>
                {
                    Bezels(left);
                    var rect = new RectangleF(left.X - band, left.Y - band, band * 2f, band * 2f);
                    if (_track.A > 0) using (var p = new Pen(_track, _d.thickness)) _g.DrawArc(p, rect, _d.startAngle, _d.sweepAngle);
                    if (_d.Fill != SpeedoFill.Ticks && speedShare > 0.001f)
                        using (var p = new Pen(_low, _d.thickness)) _g.DrawArc(p, rect, _d.startAngle, _d.sweepAngle * Math.Min(1f, speedShare));
                    Scale(left, scaleRadius, _d.startAngle, _d.sweepAngle, maxSpeed, _u.Mph ? 20f : 40f, _d.tickNumbers, scaleRadius - 13f,
                          v => ((int)v).ToString(CultureInfo.InvariantCulture), redZone: false, numberEvery: 2, numberSize: 9f);
                    if (_ghost.HasValue)
                    {
                        var ghostShare = Math.Max(0f, Math.Min(1.02f, SpeedoMath.SpeedIn(_ghost.Value.Speed, _u.Mph) / maxSpeed));
                        GhostTip(left, band + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * ghostShare, 7f);
                    }
                });
                Part(SpeedoPart.Speed, new RectangleF(left.X - 30f, left.Y + 18f, 60f, 33f), () =>
                {
                    Text(SpeedText, FontFor(_d.Font, 18f * Math.Min(1.4f, _d.speedSize), _d.italic), _text, new RectangleF(left.X - 30f, left.Y + 18f, 60f, 22f), StringAlignment.Center);
                    var row = new List<Piece>();
                    if (_d.showUnit) row.Add(new Piece(_u.SpeedLabel, _dim, 0f));
                    if (GhostSpeedText is string ghost) row.Add(new Piece(ghost, _ghostColour, row.Count == 0 ? 0f : 0.5f));
                    Pieces(row, FontFor(_d.Font, 9f, _d.italic), new RectangleF(left.X - 30f, left.Y + 39f, 60f, 12f), StringAlignment.Center);
                });
                Part(SpeedoPart.SpeedDial, Gauge(left), () => Needle(left, scaleRadius - 6f, _d.startAngle + _d.sweepAngle * speedShare), record: false);

                // The rev counter, the gear in it.
                Part(SpeedoPart.Tach, Gauge(right), () =>
                {
                    Bezels(right);
                    ArcBand(right, band, _d.thickness, _d.startAngle, _d.sweepAngle, _share);
                    if (_ghost.HasValue) GhostTip(right, band + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * _ghostShare, 7f);
                    Scale(right, scaleRadius, _d.startAngle, _d.sweepAngle, _r.MaxRpm > 0f ? _r.MaxRpm : 8000f, 1000f, _d.tickNumbers, scaleRadius - 13f,
                          v => ((int)(v / 1000f)).ToString(CultureInfo.InvariantCulture), numberSize: 9f);
                });
                var gear = new RectangleF(right.X - 15f, right.Y + 16f, 30f, 26f);
                Part(SpeedoPart.Gear, GearSpan(gear), () => Gear(gear, ring: false));
                Part(SpeedoPart.Tach, Gauge(right), () => Needle(right, scaleRadius - 6f, _d.startAngle + _d.sweepAngle * _share), record: false);

                var lights = new RectangleF(112f, _h - 42f, 76f, 7f);
                Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                var chips = new RectangleF(100f, _h - 28f, 100f, 14f);
                Part(SpeedoPart.Assists, ChipsSpan(chips), () => Lights(chips));
                var pedals = new RectangleF(16f, _h - 27f, 60f, 12f);
                Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: false));
                ValueRow(Values(withClock: true), FontFor(_d.Font, 11f, _d.italic), new RectangleF(196f, _h - 29f, 90f, 16f), StringAlignment.Far);
            }

            private void DrawBar()
            {
                // 300 x 108: shift lights, the RPM band (and the pedals under it), then gear, speed and lights.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var top = 10f;
                if (_d.showShiftLights)
                {
                    var lights = new RectangleF(14f, top, 272f, 9f);
                    Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                    top += 14f;
                }
                var thick = Math.Max(5f, Math.Min(22f, _d.thickness * 1.1f));
                var band = new RectangleF(14f, top + 2f, 272f, thick);
                Part(SpeedoPart.Tach, band, () =>
                {
                    LineBand(band, false, _share);
                    GhostLine(band, false);
                });
                top += thick + 2f;
                if (_d.showPedals)
                {
                    var pedals = new RectangleF(14f, top + 3f, 272f, 7f);
                    Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: false));
                    top += 10f;
                }
                var rowTop = top + 8f;
                var rowHeight = Math.Max(20f, _h - rowTop - 10f);
                var gearWidth = rowHeight * 0.9f;
                var gear = new RectangleF(14f, rowTop, gearWidth, rowHeight);
                Part(SpeedoPart.Gear, GearSpan(gear), () => Gear(gear, ring: false));
                var x = 14f + gearWidth + (_d.showShiftArrow ? 24f : 12f);
                var font = FontFor(_d.Font, rowHeight * 1.05f * _d.speedSize, _d.italic);
                var small = FontFor(_d.Font, 11f, _d.italic);
                // The speed's box: three digits wide (so it does not change as they do), with room for the unit after it.
                var speed = new RectangleF(x, rowTop - rowHeight * 0.1f, Measure("888", font) + 4f + (_d.showUnit || _d.showGhost ? 40f : 0f), rowHeight * 1.2f);
                Part(SpeedoPart.Speed, speed, () =>
                {
                    var width = Measure(SpeedText, font);
                    Text(SpeedText, font, _text, new RectangleF(x, rowTop - rowHeight * 0.1f, width + 4f, rowHeight * 1.2f), StringAlignment.Near);
                    if (_d.showUnit)
                        Text(_u.SpeedLabel, small, _dim, new RectangleF(x + width + 4f, rowTop + rowHeight - 14f, 40f, 14f), StringAlignment.Near);
                    // The ghost's speed above the unit (in the unit's place without it).
                    if (GhostSpeedText is string ghost)
                        Text(ghost, small, _ghostColour, new RectangleF(x + width + 4f, rowTop + rowHeight - (_d.showUnit ? 28f : 14f), 40f, 14f), StringAlignment.Near);
                });
                // One value on the first line; the others together on the second (before 2026-12-08 a third was left out).
                var values = Values(withClock: true);
                if (values.Count > 0) ValueRow(values.GetRange(0, 1), small, new RectangleF(186f, rowTop, 100f, 14f), StringAlignment.Far);
                if (values.Count > 1) ValueRow(values.GetRange(1, values.Count - 1), small, new RectangleF(186f, rowTop + 14f, 100f, 14f), StringAlignment.Far);
                var chips = new RectangleF(204f, rowTop + rowHeight - 14f, 84f, 14f);
                Part(SpeedoPart.Assists, ChipsSpan(chips, alignRight: true), () => Lights(chips, alignRight: true));
            }

            private void DrawColumn()
            {
                // 300 x 630: the speed on top, then the gear, the RPM column and the lights.
                Plate(new RectangleF(4f, 4f, 292f, _h - 8f), circle: false);
                var speed = new RectangleF(10f, 18f, 280f, 120f);
                Part(SpeedoPart.Speed, SpeedSpan(speed, 92f), () => Speed(speed, 92f));
                var gear = new RectangleF(95f, 150f, 110f, 92f);
                Part(SpeedoPart.Gear, GearSpan(gear), () => Gear(gear, ring: false));
                var values = Values(withClock: true);
                var bandTop = 262f;
                if (values.Count > 0)
                {
                    ValueRow(values, FontFor(_d.Font, 17f, _d.italic), new RectangleF(10f, 252f, 280f, 22f), StringAlignment.Center);
                    bandTop += 24f;
                }
                if (_d.showShiftLights)
                {
                    var lights = new RectangleF(30f, bandTop, 240f, 14f);
                    Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                    bandTop += 22f;
                }
                var bandBottom = _h - 70f;
                var w = Math.Max(30f, Math.Min(110f, _d.thickness * 6f));
                var band = new RectangleF(150f - w / 2f, bandTop, w, bandBottom - bandTop);
                Part(SpeedoPart.Tach, band, () =>
                {
                    LineBand(band, true, _share);
                    GhostLine(band, true);
                });
                var pedals = new RectangleF(150f + w / 2f + 16f, bandTop, 30f, bandBottom - bandTop);
                Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: true));
                var chips = new RectangleF(30f, _h - 52f, 240f, 28f);
                Part(SpeedoPart.Assists, ChipsSpan(chips), () => Lights(chips));
            }

            private void DrawDigital()
            {
                // 300 x 150: shift lights, speed | gear | rpm, a thin RPM line, lights and clock. The number on
                // the right follows "RPM as a number" (the owner, 2026-12-04: it changed nothing here): off, the
                // power or boost takes its place, or the speed and gear move to the middle when there is none.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var lights = new RectangleF(14f, 10f, 272f, 13f);
                Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                var numbers = new List<(SpeedoPart Part, string Value, string Label, Color Colour, string? Ghost)>();
                var g = _ghost;
                if (_d.showRpm)
                    numbers.Add((SpeedoPart.Rpm, ((int)Math.Round(_r.Rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture), "rpm", InRed ? Red : _text,
                                 g.HasValue ? ((int)Math.Round(g.Value.Rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture) : null));
                if (_d.showPower)
                    numbers.Add((SpeedoPart.Power, ((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture), _u.PowerLabel, _text,
                                 g.HasValue ? GhostPower(g.Value) : null));
                if (_d.showBoost) numbers.Add((SpeedoPart.Boost, BoostNumber(_r.Boost), _u.BoostLabel, _text, g.HasValue ? GhostBoost(g.Value) : null));
                var gear = numbers.Count == 0 ? new RectangleF(175f, 30f, 76f, 78f) : new RectangleF(112f, 30f, 76f, 78f);
                var speed = numbers.Count == 0 ? new RectangleF(49f, 30f, 120f, 78f) : new RectangleF(10f, 30f, 96f, 78f);
                Part(SpeedoPart.Gear, GearSpan(gear), () => Gear(gear, ring: false));
                Part(SpeedoPart.Speed, SpeedSpan(speed, 48f), () => Speed(speed, 48f));
                if (numbers.Count > 0)
                {
                    // The first number big on the right, the others in a small line under it.
                    var right = new RectangleF(200f, 30f, 90f, 78f);
                    var (part, value, label, colour, ghost) = numbers[0];
                    Part(part, new RectangleF(right.X, right.Y + 6f, right.Width, 54f), () =>
                    {
                        Text(value, FontFor(_d.Font, 30f, _d.italic), colour, new RectangleF(right.X, right.Y + 6f, right.Width, 40f), StringAlignment.Center);
                        Pieces(Line(new List<Extra> { new Extra(label, ghost) }, _dim), FontFor(_d.Font, 11f, _d.italic), new RectangleF(right.X, right.Y + 46f, right.Width, 14f), StringAlignment.Center);
                    });
                    var more = new List<(SpeedoPart part, Extra extra)>();
                    for (var i = 1; i < numbers.Count; i++) more.Add((numbers[i].Part, new Extra(numbers[i].Value + " " + numbers[i].Label, numbers[i].Ghost)));
                    ValueRow(more, FontFor(_d.Font, 10.5f, _d.italic), new RectangleF(right.X - 6f, right.Y + 62f, right.Width + 12f, 14f), StringAlignment.Center);
                }
                var line = new RectangleF(14f, 114f, 272f, Math.Max(4f, Math.Min(10f, _d.thickness * 0.6f)));
                Part(SpeedoPart.Tach, line, () =>
                {
                    LineBand(line, false, _share);
                    GhostLine(line, false);
                });
                var chips = new RectangleF(14f, 128f, 120f, 14f);
                Part(SpeedoPart.Assists, ChipsSpan(chips, alignLeft: true), () => Lights(chips, alignLeft: true));
                var pedals = new RectangleF(144f, 129f, 40f, 12f);
                Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: false));
                if (ClockText is string clock)
                {
                    var at = new RectangleF(190f, 127f, 96f, 16f);
                    Part(SpeedoPart.Clock, at, () => Text(clock, FontFor(_d.Font, 12f, _d.italic), _dim, at, StringAlignment.Far));
                }
            }
        }
    }

    /// <summary>
    /// The needle's easing between packets: the shown RPM and speed walk toward the last reading a bit
    /// each picture (more slowly with more smoothing), so the needle moves at the screen's rate, not the
    /// game's packet rate.
    /// </summary>
    internal sealed class SpeedoAnimator
    {
        private readonly System.Diagnostics.Stopwatch _clock;
        private double _last = -1;
        private float _rpm;
        private float _speed;
        private int _car = -1;
        private bool _hadGhost;
        private float _ghostRpm;
        private float _ghostSpeed;
        private float _trail = float.NaN;
        private float _trailBoost = float.NaN;
        private float _trailPower = float.NaN;
        private readonly float[] _g = new float[8];
        private int _gCount;
        private double _gAt = -1;

        /// <param name="clock">
        /// A clock shared with other speedometers (2026-12-13), so their pulses, the limiter's flash and the made-up drive
        /// while placing the boxes stay in step; each keeps its own easing. Null: a clock of its own.
        /// </param>
        public SpeedoAnimator(System.Diagnostics.Stopwatch? clock = null)
        {
            _clock = clock ?? System.Diagnostics.Stopwatch.StartNew();
        }

        public double Time => _clock.Elapsed.TotalSeconds;

        public SpeedoReading Step(SpeedoReading target, float smoothing) => Step(target, smoothing, Time);

        /// <param name="now">Seconds on this animator's clock (the previews pass a made-up one, to play a drive frame by frame).</param>
        internal SpeedoReading Step(SpeedoReading target, float smoothing, double now)
        {
            var dt = _last < 0 ? 1.0 : Math.Min(0.5, now - _last);
            _last = now;
            if (target.CarOrdinal != _car)
            {
                _car = target.CarOrdinal;
                _rpm = target.Rpm;
                _speed = target.Speed;
                _trail = float.NaN;
                _trailBoost = float.NaN;
                _trailPower = float.NaN;
                _gCount = 0;
            }
            var k = 1f - (float)Math.Pow(Math.Max(0.0, Math.Min(0.95, smoothing)), dt * 60.0);
            _rpm += (target.Rpm - _rpm) * k;
            _speed += (target.Speed - _speed) * Math.Min(1f, k * 1.4f);
            var shown = target.Clone();
            shown.Rpm = _rpm;
            // The cues (shift lights, arrows, flashes, red warnings) follow the engine, not the eased needle (2026-12-15).
            shown.EngineRpm = target.CueRpm;
            shown.Speed = _speed;
            // Where the needle was about 0.1 s ago: the Legacy needle's trail.
            if (float.IsNaN(_trail) || dt >= 0.5) _trail = _rpm;
            _trail += (_rpm - _trail) * (1f - (float)Math.Exp(-dt / 0.09));
            shown.TrailRpm = _trail;
            // The same for the small dials' needles (boost, power), from the values as they come.
            var lag = 1f - (float)Math.Exp(-dt / 0.09);
            if (float.IsNaN(_trailBoost) || dt >= 0.5) _trailBoost = target.Boost;
            if (float.IsNaN(_trailPower) || dt >= 0.5) _trailPower = target.Power;
            _trailBoost += (target.Boost - _trailBoost) * lag;
            _trailPower += (target.Power - _trailPower) * lag;
            shown.TrailBoost = _trailBoost;
            shown.TrailPower = _trailPower;
            // Where the g-force dot was a moment ago: four places, a twentieth of a second apart, newest first.
            if (now - _gAt >= 0.05 || _gAt < 0)
            {
                _gAt = now;
                Array.Copy(_g, 0, _g, 2, _g.Length - 2);
                _g[0] = target.LatG;
                _g[1] = target.LongG;
                _gCount = Math.Min(_g.Length / 2, _gCount + 1);
            }
            var trail = new float[_gCount * 2];
            Array.Copy(_g, trail, trail.Length);
            shown.GTrail = trail;
            // The ghost's tip eases like the needle, so the two keep their distance; it starts where it appears.
            if (target.Ghost is GhostValues ghost)
            {
                if (!_hadGhost)
                {
                    _ghostRpm = ghost.Rpm;
                    _ghostSpeed = ghost.Speed;
                }
                _ghostRpm += (ghost.Rpm - _ghostRpm) * k;
                _ghostSpeed += (ghost.Speed - _ghostSpeed) * Math.Min(1f, k * 1.4f);
                ghost.Rpm = _ghostRpm;
                ghost.Speed = _ghostSpeed;
                shown.Ghost = ghost;
            }
            _hadGhost = target.Ghost.HasValue;
            return shown;
        }
    }
}
