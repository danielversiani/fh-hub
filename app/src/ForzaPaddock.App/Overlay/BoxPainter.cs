using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// Draws each kind of box, in the site's look (graphite, lime accent, thin borders). The models of
    /// the inputs and tyres boxes, the slip box and the ghost radar are in BoxPainter.Models.cs and
    /// BoxPainter.Radar.cs; the boxes that stand in for the game's HUD in BoxPainter.Laps.cs, .Times.cs,
    /// .Position.cs and .Compass.cs, with what they share in BoxPainter.Hud.cs; the car's dynamics (drift
    /// angle, G-force radar, suspension) in BoxPainter.Drift.cs, .GForce.cs and .Suspension.cs; the controller
    /// boxes in BoxPainter.PadMinimal.cs (the look chosen, the minimal look), .PadLooks.cs (the drawings),
    /// .PadPhoto.cs (the photo DualSense) and .XboxPhoto.cs (the photo Xbox, 2026-12-15); the
    /// player's pictures in BoxPainter.Image.cs.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The thin dividers inside a box.</summary>
        private static readonly Color Border = Color.FromArgb(60, 255, 255, 255);
        public static readonly Color Accent = Color.FromArgb(0xca, 0xff, 0x02);
        private static readonly Color Text = Color.FromArgb(0xf2, 0xf4, 0xf5);
        private static readonly Color Muted = Color.FromArgb(0x9a, 0xa1, 0xa9);
        // The meanings' colours (good, bad, a warning, cold) are the player's since 2026-12-18 (BoxOptions, written by
        // the colour-blind palette of the Appearance page: Core/Look/ColourBlindPalette.cs), the overlays' own by
        // default. Read at each use, with nothing kept, so a change shows at the next picture from any thread that paints.
        private static Color Good => MeaningColour(Options.goodColour, BoxOptions.DefaultGoodColour);
        private static Color Bad => MeaningColour(Options.badColour, BoxOptions.DefaultBadColour);
        private static Color Warn => MeaningColour(Options.warnColour, BoxOptions.DefaultWarnColour);
        private static Color Cold => MeaningColour(Options.coldColour, BoxOptions.DefaultColdColour);

        /// <summary>A "#RRGGBB" of the options as an opaque colour; <paramref name="fallback"/> when it is not one.</summary>
        private static Color MeaningColour(string? text, string fallback)
        {
            if (!AppLook.TryParse(text, out var rgb)) AppLook.TryParse(fallback, out rgb);
            return Color.FromArgb(unchecked((int)0xFF000000) | (rgb & 0xFFFFFF));
        }

        /// <summary>The site's class colours (src/lib/ui.ts).</summary>
        private static readonly Dictionary<string, Color> ClassColors = new Dictionary<string, Color>
        {
            ["D"] = ColorTranslator.FromHtml("#3d9be0"),
            ["C"] = ColorTranslator.FromHtml("#d9a400"),
            ["B"] = ColorTranslator.FromHtml("#e8742a"),
            ["A"] = ColorTranslator.FromHtml("#e23b3b"),
            ["S1"] = ColorTranslator.FromHtml("#8f4fd6"),
            ["S2"] = ColorTranslator.FromHtml("#1f6fd6"),
            ["R"] = ColorTranslator.FromHtml("#d6339b"),
            ["X"] = ColorTranslator.FromHtml("#2ea043"),
        };

        private static readonly Dictionary<long, Font> Fonts = new Dictionary<long, Font>();
        private static readonly Dictionary<long, Font> DisplayFonts = new Dictionary<long, Font>();
        private static readonly Color Clutch = Color.FromArgb(0x60, 0xA5, 0xFA);

        /// <summary>
        /// The app's units (Settings › Unidades, Core.Measure.UnitChoice, 2026-12-21): OverlayManager sets them every tick,
        /// the settings' previews read the same, so a change shows everywhere at once.
        /// </summary>
        public static Core.Measure.UnitChoice ShownUnits { get; set; } = new Core.Measure.UnitChoice();

        /// <summary>Speeds in mph; km/h otherwise.</summary>
        public static bool Mph => ShownUnits.InMph;

        /// <summary>A tyre's temperature (°C) as the boxes write it, in the player's unit: "85°", "185°".</summary>
        internal static string TyreDegrees(float celsius) => Core.Measure.UnitText.Degrees(celsius, ShownUnits.temperature) + "°";

        /// <summary>A race's length (km) in the player's unit: "12,4 km", "7,7 mi".</summary>
        internal static string RaceLength(double km) =>
            T.Format(ShownUnits.InMiles ? "races.mi" : "races.km", (ShownUnits.InMiles ? km * 1000.0 / Core.Measure.UnitText.MetresPerMile : km).ToString("0.0", T.Culture));

        /// <summary>The player's choices for what the boxes show (models, slip warnings).</summary>
        public static BoxOptions Options { get; set; } = new BoxOptions();

        /// <summary>The ghost radar's options.</summary>
        public static ForzaPaddock.Core.Delta.GhostRadarDesign Radar { get; set; } = new ForzaPaddock.Core.Delta.GhostRadarDesign();

        /// <summary>The delta bar's look: the radar takes its colours and its upper reference.</summary>
        public static ForzaPaddock.Core.Delta.DeltaBarDesign DeltaLook { get; set; } = new ForzaPaddock.Core.Delta.DeltaBarDesign();

        /// <summary>The boxes are being placed: the radar shows a made-up ghost when there is no event.</summary>
        public static bool Editing { get; set; }
        /// <summary>The box behind is light or missing: every text gets a dark shadow to read over the game.</summary>
        [ThreadStatic] private static bool _shadow;

        /// <param name="style">The background the player chose for the boxes (the site's dark box when null).</param>
        /// <param name="delta">The delta bar's look (the default one when null).</param>
        public static void Paint(BoxKind kind, Graphics g, Rectangle r, Frame f, BoxStyle? style = null, ForzaPaddock.Core.Delta.DeltaBarDesign? delta = null)
        {
            // The delta bar has its own painter and its own box.
            if (kind == BoxKind.Delta)
            {
                var design = delta ?? new ForzaPaddock.Core.Delta.DeltaBarDesign().ForBoxes(style);
                DeltaBarPainter.Paint(g, r, design, ForzaPaddock.Core.Delta.DeltaBarReading.From(f.Delta, design.Top), 0.0);
                return;
            }
            // Each box has its own background opacity (2026-12-08); the rest of the look is shared.
            style = (style ?? BoxStyle.Standard()).ForBox(kind);
            // Its text's shadow, and the player's look for it (2026-12-15, BoxPainter.Look.cs); its kind, for a card's label.
            _kind = kind;
            Begin(style);
            // The telemetry model of the inputs box has a round dial at its end: it draws its own background.
            if (kind == BoxKind.Inputs && Options.Inputs == InputsModel.Telemetry)
            {
                Inputs(g, r, f, style);
                return;
            }
            // The laps, times and position boxes in the game's look draw their own plates (or none), like the game.
            if (kind == BoxKind.Laps && Options.LapsLook == HudLook.Legacy)
            {
                LapsLegacy(g, r, f, style);
                return;
            }
            if (kind == BoxKind.Times && Options.TimesLook == HudLook.Legacy)
            {
                TimesLegacy(g, r, f, style);
                return;
            }
            if (kind == BoxKind.Position && Options.PositionLook == HudLook.Legacy)
            {
                PositionLegacy(g, r, f, style);
                return;
            }
            // The G-force radar draws its own round plate, in the box's background colour and opacity.
            if (kind == BoxKind.GForce)
            {
                GForce(g, r, f, style);
                return;
            }
            // The controller boxes (2026-12-12, BoxPainter.PadMinimal.cs): the controller drawings float over
            // the game unless their option asks for the background.
            if (kind == BoxKind.Pad || kind == BoxKind.GhostPad)
            {
                PadBox(g, r, f, style, kind == BoxKind.GhostPad);
                return;
            }
            // The player's pictures (2026-12-14, BoxPainter.Image.cs): alone over the game unless their option asks
            // for the background, like the controller boxes.
            if (ImageBoxes.Is(kind))
            {
                ImageBox(g, r, kind, style);
                return;
            }
            // The times box in a sprint ends under the rows it shows (2026-12-20, BoxPainter.Times.cs: TimesHeight).
            BoxBackground.Paint(g, new RectangleF(0f, 0f, r.Width, kind == BoxKind.Times ? TimesHeight(r, f.Hud) : r.Height), style);
            // The boxes the cards' demo drew anew (2026-12-19): the card look has a layout of its own for them.
            if (_cards && (CardHud(kind, g, r, f) || CardDynamics(kind, g, r, f, style) || CardCar(kind, g, r, f))) return;
            switch (kind)
            {
                case BoxKind.Inputs:
                    if (Options.Inputs == InputsModel.Wheel) InputsWheel(g, r, f);
                    else InputsClassic(g, r, f);
                    break;
                case BoxKind.Tyres:
                    if (Options.Tyres == TyresModel.Grid) Tyres(g, r, f);
                    else TyresCar(g, r, f);
                    break;
                case BoxKind.Slip:
                    Slip(g, r, f);
                    break;
                case BoxKind.Radar:
                    RadarBox(g, r, f);
                    break;
                case BoxKind.Car:
                    Car(g, r, f);
                    break;
                case BoxKind.Tunes:
                    Tunes(g, r, f.Screen);
                    break;
                case BoxKind.CarNotes:
                    CarNotes(g, r, f.Screen);
                    break;
                case BoxKind.Races:
                    Races(g, r, f);
                    break;
                // The boxes that stand in for the game's HUD (BoxPainter.Laps.cs … .Compass.cs, BoxPainter.Hud.cs).
                case BoxKind.Laps:
                    Laps(g, r, f);
                    break;
                case BoxKind.Times:
                    Times(g, r, f);
                    break;
                case BoxKind.Position:
                    Position(g, r, f);
                    break;
                case BoxKind.Compass:
                    Compass(g, r, f);
                    break;
                case BoxKind.HudStrip:
                    HudStrip(g, r, f);
                    break;
                // The car's dynamics (BoxPainter.Drift.cs, .Suspension.cs; the G-force radar is above).
                case BoxKind.Drift:
                    Drift(g, r, f, style);
                    break;
                case BoxKind.Suspension:
                    Suspension(g, r, f, style);
                    break;
            }
        }

        /// <summary>
        /// What does not move in a box (titles, rings, lines) is drawn once into a picture kept for the box's
        /// size, and copied at every picture (2026-11-29: the game lost frames with the app on). Off in the
        /// bench, to compare.
        /// </summary>
        internal static bool KeepStill = true;

        /// <summary>
        /// A box's corner is being dragged (<see cref="OverlayWindow"/>, from the moment the drag starts to the
        /// moment it ends): a box drawn from pictures makes each new size roughly in the meantime, and properly
        /// once it is let go (the photo DualSense, 2026-12-12). UI thread only.
        /// </summary>
        internal static bool Resizing;

        private sealed class Kept
        {
            public string Key = "";
            public Bitmap? Picture;
            /// <summary>When it was last drawn (<see cref="_keptClock"/>), to let the oldest go first.</summary>
            public long Used;
        }

        private static readonly Dictionary<string, Kept> KeptLayers = new Dictionary<string, Kept>();

        /// <summary>
        /// How many kept pictures at most: each box that keeps one, at each size it is drawn (the screen and
        /// an OBS canvas of another shape, a tab's example), with room to spare. Past it, the one drawn
        /// longest ago goes, not all of them (2026-12-11: clearing all made every layer be drawn again at
        /// every tick once one more id came in).
        /// </summary>
        private const int MaxKept = 24;

        private static long _keptClock;

        /// <summary>Draws a box's still part from its kept picture, made again when <paramref name="key"/> (what it shows) changes.</summary>
        private static void DrawKept(Graphics g, string name, Rectangle r, string key, Action<Graphics> paint)
        {
            if (!KeepStill || !g.Transform.IsIdentity || r.Width <= 0 || r.Height <= 0)
            {
                paint(g);
                return;
            }
            var id = name + "|" + r.Width + "x" + r.Height;
            // A layer drawn with another text look (2026-12-15), in the other language or with other colours for the meanings
            // (2026-12-19: after a change in Ajustes the drift's ruler and the suspension's hits kept the old ones) is drawn again.
            var o = Options;
            key = string.Concat(new[] { key, T.Portuguese ? "|pt" : "|en", _cards ? _shadow ? "|cards-over-game|" : "|cards|" : "|", o.goodColour, o.badColour, o.warnColour, o.coldColour, _ink?.Key ?? "",
                                        // And with another text size (2026-12-20).
                                        TextScale == 1f ? "" : "|text:" + TextScale.ToString("R", CultureInfo.InvariantCulture),
                                        // And with another title size (2026-12-21).
                                        TitleScale == 1f ? "" : "|title:" + TitleScale.ToString("R", CultureInfo.InvariantCulture) });
            if (!KeptLayers.TryGetValue(id, out var kept))
            {
                if (KeptLayers.Count >= MaxKept)
                {
                    string? oldest = null;
                    var least = long.MaxValue;
                    foreach (var pair in KeptLayers)
                        if (pair.Value.Used < least)
                        {
                            least = pair.Value.Used;
                            oldest = pair.Key;
                        }
                    if (oldest != null)
                    {
                        KeptLayers[oldest].Picture?.Dispose();
                        KeptLayers.Remove(oldest);
                    }
                }
                kept = new Kept();
                KeptLayers[id] = kept;
            }
            kept.Used = ++_keptClock;
            if (kept.Picture == null || kept.Key != key)
            {
                kept.Picture?.Dispose();
                kept.Picture = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var kg = Graphics.FromImage(kept.Picture))
                {
                    kg.Clear(Color.Transparent);
                    kg.SmoothingMode = g.SmoothingMode;
                    kg.TextRenderingHint = g.TextRenderingHint;
                    kg.TranslateTransform(-r.Left, -r.Top);
                    paint(kg);
                }
                kept.Key = key;
            }
            var mode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(kept.Picture, r, 0, 0, r.Width, r.Height, GraphicsUnit.Pixel);
            g.InterpolationMode = mode;
        }

        /// <summary>
        /// The inputs box, after the owner's reference of 2026-11-28: a vertical "TELEMETRIA" label, the
        /// last seconds of throttle (green) and brake (red), three bars for clutch, brake and throttle now,
        /// and a round dial at the end with the gear and the speed, the steering as a white mark on its rim.
        /// It fits any size: everything follows the box's height.
        /// </summary>
        private static void Inputs(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            if (_cards)
            {
                BoxBackground.Paint(g, r, style);
                CardInputs(g, r, f, InputsModel.Telemetry);
                return;
            }
            var h = (float)r.Height;
            var pad = Math.Max(4f, h * 0.1f);
            var radius = Math.Min(h / 2f - 1f, r.Width * 0.18f);
            var centre = new PointF(r.Right - radius - 1f, r.Top + h / 2f);
            BoxBackground.PaintWithDial(g, new RectangleF(r.Left, r.Top, r.Width, h), style, centre, radius);
            var trace = f.Trace;
            var last = trace.Length > 0 ? trace[trace.Length - 1] : new InputSample();

            // The label, written upward.
            var column = Math.Max(14f, h * 0.2f);
            var labelSize = Math.Max(7f, Math.Min(h * 0.11f, column * 0.62f));
            var state = g.Save();
            g.TranslateTransform(r.Left + 3f + column / 2f, r.Top + h / 2f);
            g.RotateTransform(-90f);
            DrawCentered(g, T.Get("inputs.label"), FontOf(labelSize, true), Color.FromArgb(225, 255, 255, 255), new RectangleF(-h / 2f, -column / 2f, h, column));
            g.Restore(state);

            // The three bars, just before the dial.
            var barWidth = Math.Max(5f, h * 0.1f);
            var barGap = Math.Max(3f, h * 0.035f);
            var barsRight = centre.X - radius - pad * 0.6f;
            var barsLeft = barsRight - barWidth * 3f - barGap * 2f;
            var letterSize = Math.Max(6.5f, h * 0.085f);
            var barTop = r.Top + pad + letterSize * 1.4f;
            var bars = new[] { (T.Get("inputs.clutch"), last.Clutch, Clutch), (T.Get("inputs.brake"), last.Brake, Bad), (T.Get("inputs.throttle"), last.Throttle, Good) };
            for (var i = 0; i < bars.Length; i++)
            {
                var (letter, value, colour) = bars[i];
                var x = barsLeft + i * (barWidth + barGap);
                DrawCentered(g, letter, FontOf(letterSize, true), Color.FromArgb(200, 255, 255, 255), new RectangleF(x - barGap, r.Top + pad * 0.6f, barWidth + barGap * 2f, letterSize * 1.4f));
                var bar = new RectangleF(x, barTop, barWidth, r.Bottom - pad - barTop);
                Bar(g, bar, value, colour);
                if (i == 1) GhostTick(g, bar, last.GhostBrake, upright: true);
                if (i == 2 && !Options.ghostBrakeOnly) GhostTick(g, bar, last.GhostThrottle, upright: true);
            }

            // The graph: the last seconds of throttle and brake.
            var graph = new RectangleF(r.Left + 3f + column, r.Top + pad, Math.Max(10f, barsLeft - pad * 0.8f - (r.Left + 3f + column)), h - pad * 2f);
            using (var panel = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(panel, graph);
            using (var frame = new Pen(Color.FromArgb(40, 255, 255, 255), 1f)) g.DrawRectangle(frame, graph.X, graph.Y, graph.Width, graph.Height);
            if (trace.Length >= 2)
            {
                var end = trace[trace.Length - 1].T;
                var window = (float)TelemetrySession.TraceWindowMs;
                var inset = Math.Max(2f, h * 0.025f);
                var throttle = new PointF[trace.Length];
                var brake = new PointF[trace.Length];
                for (var i = 0; i < trace.Length; i++)
                {
                    var sample = trace[i];
                    var x = graph.Right - inset - (end - sample.T) / window * (graph.Width - inset * 2f);
                    throttle[i] = new PointF(x, graph.Bottom - inset - sample.Throttle * (graph.Height - inset * 2f));
                    brake[i] = new PointF(x, graph.Bottom - inset - sample.Brake * (graph.Height - inset * 2f));
                }
                var width = Math.Max(2f, h * 0.024f);
                Trace(g, brake, Bad, width);
                Trace(g, throttle, Good, width);
                GhostTraces(g, trace, (s, v) => new PointF(graph.Right - inset - (end - s.T) / window * (graph.Width - inset * 2f), graph.Bottom - inset - v * (graph.Height - inset * 2f)),
                            Math.Max(1.5f, width * 0.65f));
            }

            Dial(g, centre, radius, f, last.Steer);
        }

        /// <summary>The ghost's colour: the radar's, one setting for every box (ADR-0029).</summary>
        private static Color GhostColour => ForzaPaddock.App.Speedo.SpeedoPainter.ColourOf(Radar.ghostColour);

        /// <summary>The ghost's pedal on a bar: a thin purple tick across it at its level (NaN: no ghost).</summary>
        private static void GhostTick(Graphics g, RectangleF bar, float value, bool upright)
        {
            if (!Options.ghostBars || float.IsNaN(value)) return;
            value = Math.Max(0f, Math.Min(1f, value));
            using (var p = new Pen(GhostColour, Math.Max(1.5f, (upright ? bar.Width : bar.Height) * 0.22f)))
            {
                if (upright)
                {
                    var y = bar.Bottom - bar.Height * value;
                    g.DrawLine(p, bar.Left - 2f, y, bar.Right + 2f, y);
                }
                else
                {
                    var x = bar.Left + bar.Width * value;
                    g.DrawLine(p, x, bar.Top - 2f, x, bar.Bottom + 2f);
                }
            }
        }

        /// <summary>
        /// The ghost's pedals on a graph, where the trace has a ghost: its throttle in solid purple, its
        /// brake dashed (only where it brakes, so no dashes run along the floor).
        /// </summary>
        private static void GhostTraces(Graphics g, InputSample[] trace, Func<InputSample, float, PointF> at, float width)
        {
            if (!Options.ghostGraph) return;
            using (var solid = new Pen(GhostColour, width) { LineJoin = LineJoin.Round })
            using (var dashed = new Pen(GhostColour, width) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round })
            {
                if (!Options.ghostBrakeOnly) GhostRuns(g, trace, s => s.GhostThrottle, at, solid, skipFloor: false);
                GhostRuns(g, trace, s => s.GhostBrake, at, dashed, skipFloor: true);
            }
        }

        private static void GhostRuns(Graphics g, InputSample[] trace, Func<InputSample, float> value, Func<InputSample, float, PointF> at, Pen pen, bool skipFloor)
        {
            var run = new List<PointF>();
            for (var i = 0; i < trace.Length; i++)
            {
                var v = value(trace[i]);
                var show = !float.IsNaN(v) && (!skipFloor || Pressed(v) || (i > 0 && Pressed(value(trace[i - 1]))) || (i + 1 < trace.Length && Pressed(value(trace[i + 1]))));
                if (show)
                {
                    run.Add(at(trace[i], v));
                    continue;
                }
                if (run.Count >= 2) g.DrawLines(pen, run.ToArray());
                run.Clear();
            }
            if (run.Count >= 2) g.DrawLines(pen, run.ToArray());
        }

        private static bool Pressed(float v) => !float.IsNaN(v) && v > 0.01f;

        /// <summary>A trace line with a soft glow, round joints.</summary>
        private static void Trace(Graphics g, PointF[] points, Color colour, float width)
        {
            using (var glow = new Pen(Color.FromArgb(60, colour), width * 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(glow, points);
            using (var pen = new Pen(colour, width) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(pen, points);
        }

        /// <summary>The round dial: gear, unit and speed, and the steering as a white mark on the rim (top = straight).</summary>
        private static void Dial(Graphics g, PointF c, float radius, Frame f, float steer)
        {
            var face = RectangleF.Inflate(new RectangleF(c.X, c.Y, 0f, 0f), radius * 0.9f, radius * 0.9f);
            using (var b = new SolidBrush(Color.FromArgb(_shadow ? 150 : 90, 0, 0, 0))) g.FillEllipse(b, face);
            var rim = radius * 0.8f;
            var ring = RectangleF.Inflate(new RectangleF(c.X, c.Y, 0f, 0f), rim, rim);
            var thick = Math.Max(2.5f, radius * 0.11f);
            using (var track = new Pen(Color.FromArgb(45, 255, 255, 255), thick)) g.DrawEllipse(track, ring);
            // Full lock is 130° either side of the top.
            var angle = -90f + Math.Max(-1f, Math.Min(1f, steer)) * 130f;
            using (var mark = new Pen(Color.White, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(mark, ring, angle - 11f, 22f);

            var p = f.Packet;
            var driving = p != null && p.HasCar;
            var gear = driving ? Packet.GearName(p!.Gear) : "–";
            var speed = driving ? ((int)Math.Round(Mph ? p!.Speed * 2.2369363f : p!.SpeedKmh)).ToString(CultureInfo.InvariantCulture) : "–";
            var size = radius * 2f;
            // Inside the rim: the gear above, the unit and the speed below.
            DrawCentered(g, gear, Display(size * 0.3f), Color.White, new RectangleF(c.X - radius, c.Y - size * 0.34f, size, size * 0.34f));
            DrawCentered(g, Mph ? "mph" : "km/h", FontOf(Math.Max(6.5f, size * 0.105f), true), Color.FromArgb(220, 255, 255, 255), new RectangleF(c.X - radius, c.Y - size * 0.01f, size, size * 0.13f));
            DrawCentered(g, speed, Display(size * 0.19f), Color.White, new RectangleF(c.X - radius, c.Y + size * 0.1f, size, size * 0.22f));
        }

        /// <summary>The dial's numbers: Bahnschrift SemiBold, like the delta bar.</summary>
        private static Font Display(float pixels)
        {
            // The box's text size (2026-12-20, TextScale).
            var size = Math.Max(6f, pixels * TextScale);
            // The player's typeface (2026-12-15), when the box has one.
            if (LookFont(size, false) is Font look) return look;
            // The dot matrix, from the size its dots can be told apart (a figure is about 0.7 of its font's height).
            if (_ink is Ink ink && ink.Dots && ink.Family != null && size * 0.7f >= OwnDotsFrom && KeptFont(ink.FontName, ink.Family, size, false) is Font dots) return dots;
            // A card's numbers (2026-12-19, BoxPainter.CardFonts.cs).
            if (CardFontAt("Barlow Condensed SemiBold", size, false) is Font card) return card;
            var key = (long)(size * 4);
            if (!DisplayFonts.TryGetValue(key, out var font))
            {
                font = new Font("Bahnschrift SemiBold", (float)Math.Round(size * 4) / 4f, FontStyle.Regular, GraphicsUnit.Pixel);
                DisplayFonts[key] = font;
            }
            return font;
        }

        private static void Tyres(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("tyres.title"));
            var p = f.Packet;
            var temps = p?.TireTempC ?? new WheelSet();
            var grip = f.Slip.Grip;
            var top = BelowTitle(r, r.Top + pad + r.Height * 0.12f);
            var gap = pad * 0.6f;
            var w = (r.Width - 2 * pad - gap) / 2f;
            var h = (r.Bottom - pad - top - gap) / 2f;
            // In a card the temperatures are its numbers, condensed, so a little taller in the same room.
            var font = CardFont("Barlow Condensed SemiBold", h * 0.4f, false) ?? FontOf(h * 0.32f, true);
            for (var i = 0; i < 4; i++)
            {
                var x = r.Left + pad + (i % 2) * (w + gap);
                var y = top + (i / 2) * (h + gap);
                var cell = new RectangleF(x, y, w, h);
                using (var fill = new SolidBrush(Color.FromArgb(170, TempColor(temps[i]))))
                using (var path = Rounded(cell, Math.Min(6f, h / 4)))
                    g.FillPath(fill, path);
                var label = p != null && p.HasCar ? TyreDegrees(temps[i]) : "—";
                DrawCentered(g, label, font, Text, new RectangleF(x, y, w, h * 0.75f));
                // Grip bar: green with grip to spare, orange near the limit, red past it.
                var slip = grip[i];
                var barW = (w - 8) * Math.Min(1f, slip / 1.5f);
                var color = slip > 1f ? Bad : slip > 0.8f ? Warn : Good;
                using (var bg = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillRectangle(bg, x + 4, y + h - 8, w - 8, 4);
                using (var bar = new SolidBrush(color)) g.FillRectangle(bar, x + 4, y + h - 8, barW, 4);
            }
        }

        private static void Car(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("car.title"));
            var p = f.Packet;
            if (p == null || !p.HasCar)
            {
                DrawText(g, "—", FontOf(r.Height * 0.3f, true), Muted, r.Left + pad, r.Top + r.Height * 0.3f);
                return;
            }
            // The name with the year (or the number, until the app learns which car it is), the class and
            // the build, then the tune most likely on it (owner, 2026-11-28).
            var info = f.Car != null && f.Car.Ordinal == p.CarOrdinal ? f.Car : null;
            var h = (float)r.Height;
            var width = r.Width - pad * 2f;
            var name = info?.Name ?? T.Format("car.number", p.CarOrdinal);
            // A car the app only guessed (a tune's name, or a link from before 2026-12-11): a small muted
            // "?" after the name, until the tunes screen, driving off or the player confirm it.
            var guess = info != null && info.Name != null && !info.Confirmed;
            var mark = guess ? FontOf(h * 0.14f, true) : null;
            var markWidth = mark != null ? g.MeasureString("?", mark, PointF.Empty, StringFormat.GenericTypographic).Width + h * 0.06f : 0f;
            var big = Fit(g, name, h * 0.2f, true, width - markWidth, 0.7f);
            var used = OneLine(g, name, big, info?.Name != null ? Text : Muted, r.Left + pad, r.Top + h * 0.2f, width - markWidth);
            // On the name's baseline: Segoe UI's ascent is about 0.8 of its height.
            if (mark != null)
                OneLine(g, "?", mark, Muted, r.Left + pad + used + h * 0.03f, r.Top + h * 0.2f + (big.Height - mark.Height) * 0.8f, markWidth);

            var cls = Packet.ClassName(p.CarClass);
            var badgeText = cls + " " + p.CarPerformanceIndex.ToString(CultureInfo.InvariantCulture);
            var badgeFont = FontOf(h * 0.13f, true);
            var size = g.MeasureString(badgeText, badgeFont);
            var badge = new RectangleF(r.Left + pad, r.Top + h * 0.47f, size.Width + 8, size.Height + 2);
            Color color;
            if (!ClassColors.TryGetValue(cls, out color)) color = Muted;
            using (var fill = new SolidBrush(color))
            using (var path = Rounded(badge, 4))
                g.FillPath(fill, path);
            DrawCentered(g, badgeText, badgeFont, Color.White, badge, onChip: true);
            var detail = Packet.DrivetrainName(p.DrivetrainType) + "  ·  " + T.Format("car.cylinders", p.NumCylinders);
            DrawText(g, detail, FontOf(h * 0.12f, false), Muted, badge.Right + pad * 0.8f, badge.Top + 1);

            // The tune: its name, the tuner, and the share code when the Forza Paddock lists it.
            var y = r.Top + h * 0.72f;
            var line = FontOf(h * 0.12f, false);
            var lineBold = FontOf(h * 0.12f, true);
            var x = r.Left + pad;
            if (info == null) return;
            if (info.TuneName == null && info.TuneCreator == null)
            {
                OneLine(g, info.SaveFound ? T.Get("car.noTune") : T.Get("car.noSave"), line, Muted, x, y, width);
                return;
            }
            var label = T.Get("car.tune");
            x += OneLine(g, label, line, Muted, x, y, width) + Math.Max(3f, h * 0.04f);
            var tuneName = string.IsNullOrEmpty(info.TuneName) ? "?" : info.TuneName!;
            var by = string.IsNullOrEmpty(info.TuneCreator) ? "" : "  ·  " + info.TuneCreator;
            var code = info.TuneCode != null ? "  ·  " + info.TuneCode : "";
            // The code goes last and keeps its room; the name gives way first.
            var codeWidth = code.Length > 0 ? g.MeasureString(code, lineBold, PointF.Empty, StringFormat.GenericTypographic).Width + 2f : 0f;
            var byWidth = by.Length > 0 ? Math.Min(g.MeasureString(by, line, PointF.Empty, StringFormat.GenericTypographic).Width + 2f, width * 0.35f) : 0f;
            var room = r.Right - pad - x - codeWidth - byWidth;
            x += OneLine(g, tuneName, lineBold, Text, x, y, Math.Max(10f, room));
            if (by.Length > 0) x += OneLine(g, by, line, Muted, x, y, byWidth);
            if (code.Length > 0) OneLine(g, code, lineBold, Accent, x, y, r.Right - pad - x);
        }

        /// <summary>The font that fits a text in a width: smaller, down to <paramref name="least"/> of the size.</summary>
        private static Font Fit(Graphics g, string text, float pixels, bool bold, float width, float least)
        {
            var font = FontOf(pixels, bold);
            var w = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width;
            if (w <= width || w <= 0f) return font;
            return FontOf(Math.Max(pixels * least, pixels * width / w), bold);
        }

        /// <summary>One line cut with "…" to a width; returns the width used.</summary>
        private static float OneLine(Graphics g, string text, Font font, Color color, float x, float y, float width)
        {
            if (width <= 4f || text.Length == 0) return 0f;
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                var used = Math.Min(width, g.MeasureString(text, font, PointF.Empty, format).Width + 1f);
                var area = new RectangleF(x, y, used, font.Height * 1.25f);
                ShadowOf(g, text, font, area, format);
                using (var b = new SolidBrush(InkOf(color))) g.DrawString(text, font, b, area, format);
                return used;
            }
        }

        /// <summary>
        /// The Forza Paddock's tunes for the car on screen: on the tunes screen, first whether the tune
        /// shown is one of them; then the list, the site's picks first, with the share code to search.
        /// </summary>
        private static void Tunes(Graphics g, Rectangle r, ScreenContext? screen)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("tunes.title"));
            // The list's words follow the box (2026-12-21: no hard ceiling, they grow slower past it), from 11 px.
            var size = Math.Max(11f, SoftCap(r.Height / 15f, 17f));
            var bold = FontOf(size * 1.1f, true);
            var normal = FontOf(size, false);
            var small = FontOf(size * 0.85f, false);
            var lineH = size * TextScale * 1.45f;
            var x = r.Left + pad;
            var width = r.Width - 2 * pad;
            var y = UnderTitle(r);
            if (screen == null) return;
            if (!screen.CatalogLoaded)
            {
                Line(g, T.Get("tunes.noData"), normal, Muted, x, y, width);
                return;
            }
            if (screen.Car == null)
            {
                Line(g, T.Get("tunes.unknownCar"), bold, Text, x, y, width);
                var read = (screen.Info.CarYear?.ToString(CultureInfo.InvariantCulture) + " " + screen.Info.CarText).Trim();
                Line(g, read, small, Muted, x, y + lineH, width);
                return;
            }
            Line(g, screen.Car.name, bold, Text, x, y, width);
            y += lineH * 1.15f;
            // The tune on the car now, so the player need not open the tuning tab to check.
            if (screen.Applied != null)
            {
                var listed = screen.AppliedVerdict?.Match == TuneMatch.Listed;
                Line(g, T.Format("tunes.applied", screen.Applied.Name, screen.Applied.Creator) + (listed ? "  \u2713" : ""), small, listed ? Good : Muted, x, y, width);
                y += lineH;
            }
            var verdict = screen.Verdict;
            if (verdict != null && verdict.Match != TuneMatch.Unknown)
            {
                string text;
                Color color;
                switch (verdict.Match)
                {
                    case TuneMatch.Listed:
                        text = T.Get("tunes.listed");
                        color = Good;
                        break;
                    case TuneMatch.TunerListed:
                        text = T.Format("tunes.tunerListed", verdict.Tune?.tunerName ?? "");
                        color = Warn;
                        break;
                    default:
                        text = T.Get("tunes.notListed");
                        color = Muted;
                        break;
                }
                Line(g, text, normal, color, x, y, width);
                y += lineH * 1.1f;
            }
            if (screen.Tunes.Count == 0)
            {
                Line(g, T.Get("tunes.none"), normal, Muted, x, y, width);
                return;
            }
            using (var pen = new Pen(Border, 1f)) g.DrawLine(pen, x, y, x + width, y);
            y += lineH * 0.25f;
            var room = (int)((r.Bottom - pad - y) / lineH);
            var shown = Math.Min(screen.Tunes.Count, Math.Max(1, screen.Tunes.Count > room ? room - 1 : room));
            for (var i = 0; i < shown; i++)
            {
                var onScreen = verdict != null && verdict.Match == TuneMatch.Listed && verdict.Tune == screen.Tunes[i];
                TuneRow(g, screen.Tunes[i], onScreen, normal, small, x, y, width, lineH);
                y += lineH;
            }
            if (shown < screen.Tunes.Count)
                Line(g, T.Format("tunes.more", screen.Tunes.Count - shown), small, Muted, x, y + lineH * 0.1f, width);
        }

        /// <summary>
        /// The car on screen: the tune the game wrote last for it (most likely the one on it), whether
        /// the Forza Paddock lists that tune, and the player's own notes on the car and on that tune.
        /// </summary>
        private static void CarNotes(Graphics g, Rectangle r, ScreenContext? screen)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("carnotes.title"));
            if (screen == null) return;
            var size = Math.Max(11f, SoftCap(r.Height / 11f, 17f));
            var bold = FontOf(size * 1.1f, true);
            var normal = FontOf(size, false);
            var small = FontOf(size * 0.85f, false);
            var lineH = size * TextScale * 1.45f;
            var x = r.Left + pad;
            var width = r.Width - 2 * pad;
            var y = UnderTitle(r);
            if (screen.Car == null)
            {
                // The notes belong to a car of the site: say why there are none to show.
                var read = (screen.Info.CarYear?.ToString(CultureInfo.InvariantCulture) + " " + screen.Info.CarText).Trim();
                if (read.Length > 0) Line(g, read, bold, Text, x, y, width);
                Paragraph(g, T.Get("carnotes.unknownCar"), small, Muted, x, y + lineH * 1.15f, width, r.Bottom - pad - y - lineH * 1.15f);
                return;
            }
            Line(g, screen.Car.name, bold, Text, x, y, width);
            y += lineH * 1.15f;

            if (screen.Applied != null)
            {
                var tune = T.Format("garage.applied", screen.Applied.Name, screen.Applied.Creator);
                var listed = screen.AppliedVerdict?.Match == TuneMatch.Listed;
                var tag = listed ? T.Get("garage.inPaddock") : T.Get("garage.likely");
                var tagWidth = g.MeasureString(tag, small).Width;
                Line(g, tune, normal, Text, x, y, width - tagWidth - 6);
                DrawText(g, tag, small, listed ? Good : Muted, x + width - tagWidth, y + (normal.Height - small.Height) / 2f);
            }
            else
            {
                var why = !screen.SaveFound ? T.Get("garage.noSave")
                    : screen.Ordinal == null ? T.Get("garage.unknownNumber")
                    : T.Get("garage.noTune");
                Line(g, why, small, Muted, x, y, width);
            }
            y += lineH * 1.1f;
            using (var pen = new Pen(Border, 1f)) g.DrawLine(pen, x, y, x + width, y);
            y += lineH * 0.3f;

            var carText = screen.Note?.text?.Trim() ?? "";
            var tuneText = screen.Applied != null ? screen.Note?.TuneNote(screen.Applied.Creator, screen.Applied.Name) : null;
            if (carText.Length == 0 && tuneText == null)
            {
                Paragraph(g, T.Get("notes.none"), small, Muted, x, y, width, r.Bottom - pad - y);
                return;
            }
            // The tune's note first, by its tune's name: the player can have several of this car, each with its own (ADR-0042).
            if (tuneText != null)
            {
                Line(g, T.Get("notes.onTune") + ": " + screen.Applied!.Name.Trim(), small, Accent, x, y, width);
                y += lineH * 0.9f;
                var kept = carText.Length > 0 ? lineH * 2f : 0f;
                y += Paragraph(g, tuneText, normal, Text, x, y, width, r.Bottom - pad - y - kept) + lineH * 0.3f;
            }
            if (carText.Length > 0 && y < r.Bottom - pad - lineH)
            {
                if (tuneText != null)
                {
                    DrawText(g, T.Get("notes.onCarAll"), small, Accent, x, y);
                    y += lineH * 0.9f;
                }
                Paragraph(g, carText, normal, Text, x, y, width, r.Bottom - pad - y);
            }
        }

        /// <summary>Wrapped text in a band; returns the height used.</summary>
        private static float Paragraph(Graphics g, string text, Font font, Color color, float x, float y, float width, float maxHeight)
        {
            if (maxHeight < font.Height || width <= 4) return 0f;
            using (var format = new StringFormat { Trimming = StringTrimming.EllipsisWord })
            {
                var size = g.MeasureString(text, font, (int)width, format);
                var height = Math.Min(size.Height, maxHeight);
                // Whole lines only.
                height = (float)Math.Floor(height / font.Height) * font.Height;
                ShadowOf(g, text, font, new RectangleF(x, y, width, height), format);
                using (var b = new SolidBrush(InkOf(color)))
                    g.DrawString(text, font, b, new RectangleF(x, y, width, height), format);
                return height;
            }
        }

        private static void TuneRow(Graphics g, CatalogTune tune, bool onScreen, Font normal, Font small, float x, float y, float width, float lineH)
        {
            // Class badge.
            var cls = tune.cls ?? "?";
            var badgeSize = g.MeasureString("S2", small);
            var badge = new RectangleF(x, y + (lineH - badgeSize.Height) / 2f, badgeSize.Width + 4, badgeSize.Height);
            Color color;
            if (!ClassColors.TryGetValue(cls, out color)) color = Muted;
            using (var fill = new SolidBrush(color))
            using (var path = Rounded(badge, 3))
                g.FillPath(fill, path);
            DrawCentered(g, cls, small, Color.White, badge, onChip: true);
            var left = badge.Right + 6;
            // The share code on the right, or a note that the tune has none (search the tuner in game).
            var hasCode = !string.IsNullOrEmpty(tune.code);
            var code = hasCode ? FormatCode(tune.code!) : T.Get("tunes.noCode");
            var codeFont = hasCode ? normal : small;
            var codeSize = g.MeasureString(code, codeFont);
            DrawText(g, code, codeFont, hasCode ? Accent : Muted, x + width - codeSize.Width, y + (lineH - codeSize.Height) / 2f);
            // Which sheets list it (Noa, Kleis, Attax Johnson\u2026), just before the code.
            var source = tune.Sources();
            var sourceWidth = source.Length > 0 ? g.MeasureString(source, small).Width : 0f;
            var sourceX = x + width - codeSize.Width - 10 - sourceWidth;
            if (source.Length > 0) DrawText(g, source, small, Muted, sourceX, y + (lineH - small.Height) / 2f);
            var star = tune.recommended == true ? "\u2605 " : "";
            var surface = T.Get("surface." + (tune.surface ?? "road"));
            var text = star + tune.tunerName + " \u00b7 " + tune.name + " \u00b7 " + surface;
            Line(g, text, normal, onScreen ? Good : Text, left, y + (lineH - normal.Height) / 2f, sourceX - 8 - left);
        }

        private static string FormatCode(string code) =>
            code.Length == 9 ? code.Substring(0, 3) + " " + code.Substring(3, 3) + " " + code.Substring(6) : code;

        /// <summary>One line of text, cut with an ellipsis when it does not fit.</summary>
        private static void Line(Graphics g, string text, Font font, Color color, float x, float y, float width)
        {
            if (width <= 4) return;
            using (var b = new SolidBrush(InkOf(color)))
            using (var format = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
            {
                ShadowOf(g, text, font, new RectangleF(x, y, width, font.Height * 1.3f), format);
                g.DrawString(text, font, b, new RectangleF(x, y, width, font.Height * 1.3f), format);
            }
        }

        private static Color TempColor(float c)
        {
            if (c <= 0f) return Color.FromArgb(90, 90, 90);
            if (c < TyreWindow.ColdBelow) return Cold;
            if (c < 85f) return Blend(Cold, Good, (c - 60f) / 25f);
            if (c < TyreWindow.HotFrom) return Good;
            if (c < TyreWindow.VeryHotFrom) return Blend(Good, Warn, (c - 105f) / 15f);
            return Bad;
        }

        private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        private static void Bar(Graphics g, RectangleF r, float value, Color color)
        {
            // A card's meter is a column of dots (2026-12-19).
            if (_cards)
            {
                DotMeter(g, r, value, color, horizontal: false);
                return;
            }
            using (var bg = new SolidBrush(Color.FromArgb(50, 255, 255, 255))) g.FillRectangle(bg, r);
            var h = r.Height * Math.Max(0f, Math.Min(1f, value));
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, r.Left, r.Bottom - h, r.Width, h);
        }

        /// <summary>
        /// A dark copy of the text a pixel down and right, when the box behind is light or missing; or the player's own
        /// shadow (2026-12-15: none, hard or soft, <see cref="OwnShadow"/>).
        /// </summary>
        private static void ShadowOf(Graphics g, string text, Font font, RectangleF area, StringFormat? format = null)
        {
            if (OwnShadow(g, text, font, area, format)) return;
            if (!_shadow) return;
            area.Offset(1f, 1f);
            using (var b = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
            {
                if (format == null) g.DrawString(text, font, b, area.Location);
                else g.DrawString(text, font, b, area, format);
            }
        }

        private static void Title(Graphics g, Rectangle r, string text)
        {
            // A card's numbered label in the title's place (2026-12-19, BoxPainter.Cards.cs).
            if (_cards)
            {
                CardLabel(g, r);
                return;
            }
            // Too short a box for a readable title: none, rather than a smaller one (2026-12-21).
            if (!TitleShown(r)) return;
            var pad = Pad(r);
            DrawText(g, text, FontOf(TitleSize(r), true), Muted, r.Left + pad, r.Top + pad * 0.6f);
        }

        /// <summary>
        /// The smallest a box's words are drawn, in pixels at the box's 100% text size (the agent's suggestion of 2026-12-21,
        /// about 10 px on a 1080p screen): a title or label that would need less is hidden instead of shrunk.
        /// </summary>
        internal const float MinWords = 10f;

        /// <summary>
        /// A size that follows the box: <paramref name="natural"/> up to <paramref name="knee"/>, then 40% of what is past it
        /// (2026-12-21: the hard ceilings kept a big box's words at the size of a small one's, "as palavras ficam miúdas" on
        /// the owner's 3440x1440; a box twice as big now has clearly bigger words, but not twice as big).
        /// </summary>
        internal static float SoftCap(float natural, float knee) => natural <= knee ? natural : knee + (natural - knee) * 0.4f;

        /// <summary>The classic title's size (before the box's text size): follows the box's height, never under <see cref="MinWords"/>.</summary>
        private static float TitleSize(Rectangle r) => Math.Max(MinWords, SoftCap(r.Height * 0.12f, 12f)) * TitleScale;

        /// <summary>Whether the box is tall enough for its title (about 50 px): a shorter one shows none.</summary>
        private static bool TitleShown(Rectangle r) => r.Height * 0.12f >= MinWords * 0.6f;

        /// <summary>Where the title's line ends (the box's top when it shows none).</summary>
        private static float TitleBottom(Rectangle r) => TitleShown(r) ? r.Top + Pad(r) * 0.6f + TitleSize(r) * TextScale * 1.35f : r.Top;

        /// <summary>A box's own start for what sits under the title, moved down when the title (bigger box, bigger text size) needs it.</summary>
        private static float BelowTitle(Rectangle r, float top) => Math.Max(top, TitleBottom(r));

        /// <summary>Where a list under the title starts (the tunes, the notes): a little air under the title's line.</summary>
        private static float UnderTitle(Rectangle r) => r.Top + Pad(r) * 0.6f + (TitleShown(r) ? TitleSize(r) * TextScale * 1.6f : 0f);

        private static float Pad(Rectangle r) => Math.Max(6f, Math.Min(14f, r.Height * 0.1f));

        /// <summary>
        /// A time as the boxes write it, "7:08.1" ("7:08,1" in Portuguese: every decimal of the app in the player's language,
        /// the agent's suggestion of 2026-12-21), through the one clock every box uses (DeltaText.Clock: rounded to the
        /// millisecond first, so 59.96 s never reads 0:60.0).
        /// </summary>
        private static string LapTime(float seconds, int decimals = 1) => ForzaPaddock.Core.Delta.DeltaText.Clock(seconds, decimals, T.Culture);

        /// <summary>The site's corners: at most 2 px, whatever the caller asks (the owner chose square).</summary>
        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var d = Math.Max(1f, Math.Min(radius, 2f) * 2);
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Font FontOf(float pixels, bool bold)
        {
            // The box's text size (2026-12-20, TextScale); a card's words below are asked at the size already scaled.
            var size = Math.Max(6f, pixels * TextScale);
            if (LookFont(size, bold) is Font look) return look;
            // A card's words (2026-12-19, the demo's Barlow; BoxPainter.CardFonts.cs).
            if (CardWords(size) is Font card) return card;
            var key = (long)(size * 4) * 2 + (bold ? 1 : 0);
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                font = new Font("Segoe UI", (float)Math.Round(size * 4) / 4f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                Fonts[key] = font;
            }
            return font;
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, float x, float y)
        {
            ShadowOf(g, text, font, new RectangleF(x, y, 0f, 0f));
            using (var b = new SolidBrush(InkOf(color))) g.DrawString(text, font, b, x, y);
        }

        private static void DrawTextRight(Graphics g, string text, Font font, Color color, float right, float y)
        {
            var size = g.MeasureString(text, font);
            DrawText(g, text, font, color, right - size.Width, y);
        }

        /// <param name="onChip">White text on a coloured chip (a class's badge): it keeps its colour whatever the player's text colour.</param>
        private static void DrawCentered(Graphics g, string text, Font font, Color color, RectangleF area, bool onChip = false)
        {
            using (var b = new SolidBrush(onChip ? color : InkOf(color)))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                ShadowOf(g, text, font, area, format);
                g.DrawString(text, font, b, area, format);
            }
        }
    }
}
