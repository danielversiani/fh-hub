using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>The colours and glow a controller look is drawn with, as the player chose them.</summary>
    internal readonly struct PadColours
    {
        public PadColours(Color highlight, Color face, PadGlow glow, bool ghost, string caption)
        {
            Highlight = highlight;
            Face = face;
            Glow = glow;
            Ghost = ghost;
            Caption = caption ?? "";
        }

        /// <summary>Triggers, bumpers, the sticks' halos, the touchpad, View/Menu/Share and the Guide button.</summary>
        public readonly Color Highlight;
        /// <summary>The face buttons' and the d-pad's press fill.</summary>
        public readonly Color Face;
        public readonly PadGlow Glow;
        /// <summary>The ghost's box: a ghost tag, a rim in the ghost's colour and a slightly see-through body.</summary>
        public readonly bool Ghost;
        /// <summary>The empty state's text, already translated by the caller.</summary>
        public readonly string Caption;
    }

    internal static partial class BoxPainter
    {
        /// <summary>The DualSense look, centred in <paramref name="r"/> (the whole box, origin 0,0) at its own aspect ratio.</summary>
        internal static void PadDualSense(Graphics g, RectangleF r, in PadInputs v, PadColours c) => PadArt.Paint(g, r, v, c, PadArt.DualSense);

        /// <summary>The Xbox look, centred in <paramref name="r"/> (the whole box, origin 0,0) at its own aspect ratio.</summary>
        internal static void PadXbox(Graphics g, RectangleF r, in PadInputs v, PadColours c) => PadArt.Paint(g, r, v, c, PadArt.Xbox);

        /// <summary>
        /// The two drawn controllers (the owner, 2026-12-12: "o que eu já uso, do dual-sense ... e vamos fazer um
        /// igual, pro xbox"): the behaviour of the HTML overlay he used before, his own file (the drawn looks use none
        /// of its pictures; the photo look, BoxPainter.PadPhoto.cs, ships his pictures from it) (triggers that tilt back and light
        /// up with a segmented pressure arc beside each, bumpers pushed in, face buttons with their symbols
        /// glowing, sticks that move, tilt and get a halo, three glow styles, a darkened controller with no
        /// input), on controllers drawn here with paths: no photo, no logo, no brand text. Each look is laid out
        /// in units of a 1000-wide controller. What never moves (shadow, body, buttons at rest, the arcs'
        /// tracks) is kept as one picture per size (<see cref="DrawKept"/>, like the speedometer's Painel); each
        /// frame draws only the triggers, bumpers, sticks and what is lit. Nested so its names stay apart from
        /// the other boxes'. Partial: the photo DualSense (BoxPainter.PadPhoto.cs) and the photo Xbox
        /// (BoxPainter.XboxPhoto.cs, 2026-12-15) share its lit parts and glows.
        /// </summary>
        private static partial class PadArt
        {
            private const float W = 1000f;

            /// <summary>Left to right: every right-hand part is its left one drawn through this.</summary>
            private static readonly Matrix Mirror = new Matrix(-1f, 0f, 0f, 1f, W, 0f);

            /// <summary>How see-through the ghost's body is (its lit parts stay whole).</summary>
            private const float GhostBody = 0.8f;

            // The HTML overlay's symbol colours, and the usual letter colours of the Xbox buttons.
            private static readonly Color PlayTriangle = ColorTranslator.FromHtml("#3ce0a6");
            private static readonly Color PlayCircle = ColorTranslator.FromHtml("#f5455f");
            private static readonly Color PlaySquare = ColorTranslator.FromHtml("#e058b0");
            private static readonly Color PlayCross = ColorTranslator.FromHtml("#4f9bf0");
            private static readonly Color LetterA = ColorTranslator.FromHtml("#5dc21e");
            private static readonly Color LetterB = ColorTranslator.FromHtml("#e3242b");
            private static readonly Color LetterX = ColorTranslator.FromHtml("#1e90ff");
            private static readonly Color LetterY = ColorTranslator.FromHtml("#f8c300");

            /// <summary>
            /// The glow styles, the HTML overlay's box-shadows as strokes along the lit part's outline: Soft = a 2 px
            /// ring and a 10 px glow; Neon = a white 1.5 px core and coloured 5/14/26 px layers; Bloom = wide
            /// 8/22/40 px layers. Widths in units (that overlay drew the controller about 1200 px wide).
            /// </summary>
            private static readonly GlowLayer[][] Glows =
            {
                new[] { new GlowLayer(3.4f, 1f, ring: true), new GlowLayer(8f, 0.34f), new GlowLayer(14f, 0.18f), new GlowLayer(20f, 0.09f) },
                new[] { new GlowLayer(2.6f, 0.95f, ring: true, white: true), new GlowLayer(6.5f, 0.55f), new GlowLayer(15f, 0.28f), new GlowLayer(25f, 0.15f), new GlowLayer(36f, 0.07f) },
                new[] { new GlowLayer(10f, 0.42f), new GlowLayer(23f, 0.24f), new GlowLayer(38f, 0.13f), new GlowLayer(54f, 0.07f) },
            };

            private readonly struct GlowLayer
            {
                public GlowLayer(float width, float alpha, bool ring = false, bool white = false)
                {
                    Width = width;
                    Alpha = alpha;
                    Ring = ring;
                    White = white;
                }

                public readonly float Width, Alpha;
                /// <summary>Drawn over the fill (a crisp ring), not under it.</summary>
                public readonly bool Ring;
                public readonly bool White;
            }

            /// <summary>The empty state: the HTML overlay's brightness(0.28) saturate(0.6).</summary>
            private static readonly ColorMatrix Dimmed = Dim(0.28f, 0.6f);

            private static readonly ColorMatrix Faded = new ColorMatrix { Matrix33 = GhostBody };

            public static readonly Shape DualSense = BuildDualSense();
            public static readonly Shape Xbox = BuildXbox();

            /// <summary>One look's layout, in units; built once.</summary>
            public sealed class Shape
            {
                public string Name = "";
                public bool IsXbox;
                /// <summary>
                /// The photo DualSense (BoxPainter.PadPhoto.cs): only its lit parts are paths here, the rest are the
                /// owner's pictures; the PS button glows with no fill and the lit parts have no dark edge, like his HTML.
                /// </summary>
                public bool Photo;
                /// <summary>
                /// A white photo (the white photo Xbox, 2026-12-15): its lit parts get the drawn DualSense's thin dark
                /// edge, so a white light still shows on the white plastic.
                /// </summary>
                public bool LightBody;
                /// <summary>What is drawn: the controller, the arcs above it and the shadow under it.</summary>
                public RectangleF Bounds;
                public GraphicsPath Body = new GraphicsPath();
                public RectangleF BodyBox;
                /// <summary>The top edge between the bumpers, for its highlight.</summary>
                public GraphicsPath TopEdge = new GraphicsPath();
                /// <summary>DualSense: the dark lower panel and the touchpad.</summary>
                public GraphicsPath? Panel, Touchpad;
                /// <summary>The left trigger at rest, one closed run of beziers, hinged at <see cref="TriggerBottom"/>.</summary>
                public PointF[] Trigger = Array.Empty<PointF>();
                /// <summary>The trigger's front lip (one bezier), moved with it.</summary>
                public PointF[] TriggerLip = Array.Empty<PointF>();
                public float TriggerBottom, TriggerHeight, TriggerMid;
                public GraphicsPath Bumper = new GraphicsPath();
                public PointF[] BumperLip = Array.Empty<PointF>();
                /// <summary>How far a pressed bumper goes in (the HTML's 3% of its height).</summary>
                public float BumperPress;
                /// <summary>The left pressure arc: from its lower outer end, clockwise over the trigger.</summary>
                public PointF ArcCentre;
                public float ArcRadius, ArcWidth, ArcStart, ArcSweep;
                public PointF[] Sockets = new PointF[2];
                public SizeF Socket;
                public PointF[] Caps = new PointF[2];
                public float CapRadius;
                /// <summary>The d-pad's arms: up, right, down, left.</summary>
                public GraphicsPath[] Arms = new GraphicsPath[4];
                /// <summary>South, East, West, North.</summary>
                public PointF[] Face = new PointF[4];
                public float FaceRadius;
                public GraphicsPath[] FaceDiscs = new GraphicsPath[4];
                /// <summary>DualSense: outlines to stroke; Xbox: letters to fill.</summary>
                public GraphicsPath[] Symbols = new GraphicsPath[4];
                public Color[] SymbolColours = new Color[4];
                public float SymbolWidth;
                public GraphicsPath View = new GraphicsPath(), Menu = new GraphicsPath(), Guide = new GraphicsPath();
                public GraphicsPath? Share;
                public PointF Tag;
                public float ShadowDrop;
            }

            private static readonly PadButtons[] ArmButtons = { PadButtons.Up, PadButtons.Right, PadButtons.Down, PadButtons.Left };
            private static readonly PadButtons[] FaceButtons = { PadButtons.South, PadButtons.East, PadButtons.West, PadButtons.North };

            // ---- Painting ----

            public static void Paint(Graphics g, RectangleF r, in PadInputs v, PadColours c, Shape sh)
            {
                if (r.Width < 8f || r.Height < 8f) return;
                var b = sh.Bounds;
                var s = Math.Min(r.Width / b.Width, r.Height / b.Height);
                // On whole pixels, so the kept picture and what moves over it line up.
                var ox = (float)Math.Round(r.X + (r.Width - b.Width * s) / 2f - b.X * s);
                var oy = (float)Math.Round(r.Y + (r.Height - b.Height * s) / 2f - b.Y * s);
                var box = Rectangle.FromLTRB((int)Math.Ceiling(r.Left), (int)Math.Ceiling(r.Top), (int)Math.Floor(r.Right), (int)Math.Floor(r.Bottom));
                var area = Rectangle.Intersect(box, Rectangle.FromLTRB((int)Math.Floor(ox + b.Left * s), (int)Math.Floor(oy + b.Top * s),
                                                                       (int)Math.Ceiling(ox + b.Right * s), (int)Math.Ceiling(oy + b.Bottom * s)));
                if (area.Width <= 0 || area.Height <= 0) return;
                var empty = v.Source == PadSource.None;
                var smoothing = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var key = string.Concat(new[]
                {
                    sh.Name, "|", s.ToString("R", CultureInfo.InvariantCulture), "|", ox.ToString(CultureInfo.InvariantCulture), ",", oy.ToString(CultureInfo.InvariantCulture),
                    "|", area.Left.ToString(CultureInfo.InvariantCulture), ",", area.Top.ToString(CultureInfo.InvariantCulture),
                    c.Ghost ? "|g" + GhostColour.ToArgb().ToString(CultureInfo.InvariantCulture) : "|-", empty ? "|e|" + c.Caption : "|-",
                });
                // The empty state has a layer of its own: a box empty in OBS and the same box live in the tab's
                // example, at the same size, would otherwise make each other's layer again at every paint.
                DrawKept(g, "pad-" + sh.Name + (c.Ghost ? "-ghost" : "") + (empty ? "-empty" : ""), area, key, kg => Still(kg, sh, s, ox, oy, c, empty, area));
                if (!empty)
                {
                    var state = g.Save();
                    g.TranslateTransform(ox, oy);
                    g.ScaleTransform(s, s);
                    Moving(g, sh, v, c, s, rest: false, c.Ghost ? GhostBody : 1f);
                    g.Restore(state);
                }
                g.SmoothingMode = smoothing;
            }

            /// <summary>
            /// The kept picture: the shadow and the body; the ghost's see-through, with its rim and tag; with no
            /// input, the whole controller at rest darkened, and the caption over it.
            /// </summary>
            private static void Still(Graphics g, Shape sh, float s, float ox, float oy, PadColours c, bool empty, Rectangle area)
            {
                if (!c.Ghost && !empty)
                {
                    Shadow(g, sh, s, ox, oy, area);
                    Body(g, sh, s, ox, oy);
                    return;
                }
                using (var layer = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
                {
                    using (var lg = Graphics.FromImage(layer))
                    {
                        lg.SmoothingMode = SmoothingMode.AntiAlias;
                        lg.TranslateTransform(-area.Left, -area.Top);
                        Shadow(lg, sh, s, ox, oy, area);
                        Body(lg, sh, s, ox, oy);
                        if (empty)
                        {
                            lg.TranslateTransform(ox, oy);
                            lg.ScaleTransform(s, s);
                            Moving(lg, sh, PadInputs.Nothing, c, s, rest: true, 1f);
                        }
                    }
                    using (var look = new ImageAttributes())
                    {
                        look.SetColorMatrix(empty ? Dimmed : Faded);
                        g.DrawImage(layer, area, 0, 0, area.Width, area.Height, GraphicsUnit.Pixel, look);
                    }
                }
                var state = g.Save();
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(s, s);
                // The darkened controller keeps a faint outline, so it still shows over a dark scene.
                if (empty)
                    using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1.5f, 1f / s)) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, sh.Body);
                if (c.Ghost) GhostMarks(g, sh, s);
                g.Restore(state);
                if (empty) Caption(g, sh, s, ox, oy, c.Caption);
            }

            /// <summary>A soft shadow under the body, so the controller reads over the game with no box: drawn small and blown up.</summary>
            private static void Shadow(Graphics g, Shape sh, float s, float ox, float oy, Rectangle area)
            {
                var k = 1f / Math.Max(2f, 9f * s);
                var w = (int)Math.Ceiling(area.Width * k) + 4;
                var h = (int)Math.Ceiling(area.Height * k) + 4;
                using (var small = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Graphics.FromImage(small))
                    using (var b = new SolidBrush(Color.FromArgb(sh.IsXbox ? 165 : 150, 0, 0, 0)))
                    {
                        sg.SmoothingMode = SmoothingMode.AntiAlias;
                        sg.TranslateTransform(2f, 2f);
                        sg.ScaleTransform(k, k);
                        sg.TranslateTransform(ox - area.Left, oy - area.Top + sh.ShadowDrop * s);
                        sg.ScaleTransform(s, s);
                        sg.FillPath(b, sh.Body);
                    }
                    var state = g.Save();
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(small, new RectangleF(area.Left - 2f / k, area.Top - 2f / k, w / k, h / k));
                    g.Restore(state);
                }
            }

            private static void Body(Graphics g, Shape sh, float s, float ox, float oy)
            {
                var state = g.Save();
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(s, s);
                ArcTracks(g, sh, s);
                Wells(g, sh);
                if (sh.IsXbox) XboxBody(g, sh, s);
                else DualSenseBody(g, sh, s);
                g.Restore(state);
            }

            /// <summary>What moves or lights, over the kept picture (all at rest for the empty state's picture).</summary>
            private static void Moving(Graphics g, Shape sh, in PadInputs v, PadColours c, float s, bool rest, float fade)
            {
                // Game and ghost values have only the mapped buttons (handbrake, clutch, gear up and down).
                var buttons = rest ? PadButtons.None : v.HasButtons ? v.Buttons : v.Buttons & PadInputs.MappedButtons;
                var lt = rest ? 0f : Unit(v.LeftTrigger);
                var rt = rest ? 0f : Unit(v.RightTrigger);
                Shoulder(g, sh, lt, (buttons & PadButtons.LeftBumper) != 0, c, s, fade);
                var state = g.Save();
                g.MultiplyTransform(Mirror);
                Shoulder(g, sh, rt, (buttons & PadButtons.RightBumper) != 0, c, s, fade);
                g.Restore(state);
                if (buttons != PadButtons.None) Lights(g, sh, buttons, c, s);
                // The left stick has data unless a ghost was recorded without the steering; the right one only on a controller.
                var left = rest || v.HasSticks;
                var right = rest || v.HasRightStick;
                Thumb(g, sh, sh.Caps[0], left ? v.LeftX : 0f, left ? v.LeftY : 0f, left, (buttons & PadButtons.LeftStick) != 0, c, s, fade);
                Thumb(g, sh, sh.Caps[1], right ? v.RightX : 0f, right ? v.RightY : 0f, right, (buttons & PadButtons.RightStick) != 0, c, s, fade);
            }

            // ---- Triggers, bumpers and their arcs ----

            /// <summary>One side's trigger, its pressure arc and its bumper, in the left side's units.</summary>
            private static void Shoulder(Graphics g, Shape sh, float pressure, bool bumper, PadColours c, float s, float fade)
            {
                // The trigger tilts back from its hinge: shorter, its top narrower and a little lower (the HTML's
                // rotateX(-52°) with a 10% drop), and lit from its top in proportion.
                using (var path = TriggerPath(sh, sh.Trigger, pressure))
                {
                    Fill(g, path, Fade(PartTop(sh), fade), Fade(PartBottom(sh), fade));
                    Rounder(g, path, fade);
                    using (var rim = new Pen(Fade(Color.FromArgb(150, 0, 0, 0), fade), Math.Max(1.6f, 0.9f / s)))
                        g.DrawPath(rim, path);
                    var lip = Map(sh, sh.TriggerLip, pressure);
                    using (var light = new Pen(Fade(Color.FromArgb(sh.IsXbox ? 70 : 85, 255, 255, 255), fade), Math.Max(2.4f, 1f / s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawBezier(light, lip[0], lip[1], lip[2], lip[3]);
                    if (pressure > 0.01f)
                    {
                        var strength = pressure * 0.8f;
                        Halo(g, path, c.Highlight, strength, c.Glow, 0.8f);
                        var box = path.GetBounds();
                        // Transparent on the lower 45%, full from 82% up (the HTML's mask).
                        using (var lit = new LinearGradientBrush(new PointF(0f, box.Bottom + 0.5f), new PointF(0f, box.Top - 0.5f), Color.Transparent, c.Highlight))
                        {
                            var on = Color.FromArgb(Alpha(strength), c.Highlight);
                            lit.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { Color.FromArgb(0, c.Highlight), Color.FromArgb(0, c.Highlight), on, on },
                                Positions = new[] { 0f, 0.45f, 0.82f, 1f },
                            };
                            g.FillPath(lit, path);
                        }
                    }
                }
                if (pressure > 0.005f)
                    using (var pen = ArcPen(sh, s, c.Highlight))
                        g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep * pressure);

                var state = g.Save();
                if (bumper) g.TranslateTransform(0f, sh.BumperPress);
                Fill(g, sh.Bumper, Fade(PartTop(sh), fade), Fade(PartBottom(sh), fade));
                Rounder(g, sh.Bumper, fade);
                using (var rim = new Pen(Fade(Color.FromArgb(160, 0, 0, 0), fade), Math.Max(1.6f, 0.9f / s)))
                    g.DrawPath(rim, sh.Bumper);
                using (var light = new Pen(Fade(Color.FromArgb(sh.IsXbox ? 60 : 75, 255, 255, 255), fade), Math.Max(2.2f, 1f / s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawBeziers(light, sh.BumperLip);
                g.Restore(state);
            }

            /// <summary>Darker toward the sides: a trigger or a bumper reads round, not flat.</summary>
            private static void Rounder(Graphics g, GraphicsPath path, float fade)
            {
                var box = path.GetBounds();
                var edge = Fade(Color.FromArgb(85, 0, 0, 0), fade);
                using (var b = new LinearGradientBrush(new PointF(box.Left - 1f, 0f), new PointF(box.Right + 1f, 0f), edge, edge))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { edge, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), edge },
                        Positions = new[] { 0f, 0.3f, 0.7f, 1f },
                    };
                    g.FillPath(b, path);
                }
            }

            private static Color PartTop(Shape sh) => sh.IsXbox ? Color.FromArgb(0x34, 0x38, 0x3e) : Color.FromArgb(0x31, 0x34, 0x3a);

            private static Color PartBottom(Shape sh) => sh.IsXbox ? Color.FromArgb(0x16, 0x18, 0x1b) : Color.FromArgb(0x12, 0x13, 0x16);

            /// <summary>The trigger's outline at a pressure, a new path.</summary>
            private static GraphicsPath TriggerPath(Shape sh, PointF[] rest, float pressure)
            {
                var path = new GraphicsPath();
                path.AddBeziers(Map(sh, rest, pressure));
                path.CloseFigure();
                return path;
            }

            /// <summary>The trigger's points tilted back by a pressure (0..1) about its hinge.</summary>
            private static PointF[] Map(Shape sh, PointF[] rest, float pressure)
            {
                var h = sh.TriggerHeight;
                var squash = 1f - 0.38f * pressure;
                var drop = 0.06f * h * pressure;
                var narrow = 0.12f * pressure;
                var points = new PointF[rest.Length];
                for (var i = 0; i < rest.Length; i++)
                {
                    var rise = sh.TriggerBottom - rest[i].Y;
                    points[i] = new PointF(sh.TriggerMid + (rest[i].X - sh.TriggerMid) * (1f - narrow * Math.Max(0f, rise / h)),
                                           sh.TriggerBottom + drop - rise * squash);
                }
                return points;
            }

            /// <summary>The dark hole a trigger leaves when it tilts back: its outline at rest, nearly black.</summary>
            private static void Wells(Graphics g, Shape sh)
            {
                using (var b = new SolidBrush(Color.FromArgb(235, 5, 6, 7)))
                using (var path = TriggerPath(sh, sh.Trigger, 0f))
                {
                    g.FillPath(b, path);
                    var state = g.Save();
                    g.MultiplyTransform(Mirror);
                    g.FillPath(b, path);
                    g.Restore(state);
                }
            }

            /// <summary>The arcs' unlit segments: dark and faintly light, so they show over a dark or a bright scene.</summary>
            private static void ArcTracks(Graphics g, Shape sh, float s)
            {
                foreach (var colour in new[] { Color.FromArgb(80, 0, 0, 0), Color.FromArgb(30, 255, 255, 255) })
                    using (var pen = ArcPen(sh, s, colour))
                    {
                        g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep);
                        var state = g.Save();
                        g.MultiplyTransform(Mirror);
                        g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep);
                        g.Restore(state);
                    }
            }

            private static RectangleF ArcBox(Shape sh) =>
                new RectangleF(sh.ArcCentre.X - sh.ArcRadius, sh.ArcCentre.Y - sh.ArcRadius, sh.ArcRadius * 2f, sh.ArcRadius * 2f);

            /// <summary>
            /// The arc's pen: thin radial segments with gaps as wide (the HTML's dash 1.02/1.02), about 3.5 px each
            /// so they stay apart in a small box, at most the HTML's 49.
            /// </summary>
            private static Pen ArcPen(Shape sh, float s, Color colour)
            {
                var length = sh.ArcRadius * sh.ArcSweep * (float)Math.PI / 180f;
                var segments = Math.Max(12, Math.Min(49, (int)Math.Round(length * s / 7f)));
                var piece = length / (2 * segments - 1) / sh.ArcWidth;
                return new Pen(colour, sh.ArcWidth) { DashPattern = new[] { piece, piece }, DashCap = DashCap.Flat };
            }

            // ---- Lit parts ----

            // The parts that light without changing shape, each drawn lit once per size, colour and glow
            // (a sprite) and copied while pressed: drawing every glow at every frame took about 4 ms at 480 × 270
            // with everything pressed.
            private const int PartArm = 0, PartFace = 4, PartTouchpad = 8, PartView = 9, PartMenu = 10, PartShare = 11, PartGuide = 12,
                              PartBumperLeft = 13, PartBumperRight = 14, Parts = 15;

            private sealed class Sprite
            {
                public Bitmap Picture;
                /// <summary>Where it goes, in pixels from the controller's origin.</summary>
                public int X, Y;

                public Sprite(Bitmap picture, int x, int y)
                {
                    Picture = picture;
                    X = x;
                    Y = y;
                }
            }

            private static readonly System.Collections.Generic.Dictionary<(Shape, int, float, int, PadGlow), Sprite> Sprites =
                new System.Collections.Generic.Dictionary<(Shape, int, float, int, PadGlow), Sprite>();

            /// <summary>
            /// Every lit part of both boxes (15 each) in both colours, with room for a resize; past it they are all
            /// made again, which also lets go of the sizes no longer drawn.
            /// </summary>
            private const int MaxSprites = 96;

            /// <summary>The lit parts, from the sprites, over what is drawn (the transform still scaled by <paramref name="s"/>).</summary>
            private static void Lights(Graphics g, Shape sh, PadButtons buttons, PadColours c, float s)
            {
                var state = g.Save();
                g.ScaleTransform(1f / s, 1f / s);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if ((buttons & PadButtons.LeftBumper) != 0) Light(g, sh, PartBumperLeft, s, c);
                if ((buttons & PadButtons.RightBumper) != 0) Light(g, sh, PartBumperRight, s, c);
                if ((buttons & PadButtons.Touchpad) != 0 && sh.Touchpad != null) Light(g, sh, PartTouchpad, s, c);
                if ((buttons & PadButtons.View) != 0) Light(g, sh, PartView, s, c);
                if ((buttons & PadButtons.Menu) != 0) Light(g, sh, PartMenu, s, c);
                if ((buttons & PadButtons.Share) != 0 && sh.Share != null) Light(g, sh, PartShare, s, c);
                if ((buttons & PadButtons.Guide) != 0) Light(g, sh, PartGuide, s, c);
                for (var i = 0; i < 4; i++)
                    if ((buttons & ArmButtons[i]) != 0) Light(g, sh, PartArm + i, s, c);
                for (var i = 0; i < 4; i++)
                    if ((buttons & FaceButtons[i]) != 0) Light(g, sh, PartFace + i, s, c);
                g.Restore(state);
            }

            private static void Light(Graphics g, Shape sh, int part, float s, PadColours c)
            {
                var face = part < PartTouchpad;
                var colour = face ? c.Face : c.Highlight;
                var key = (sh, part, s, colour.ToArgb(), c.Glow);
                if (!Sprites.TryGetValue(key, out var sprite))
                {
                    if (Sprites.Count >= MaxSprites)
                    {
                        foreach (var old in Sprites.Values) old.Picture.Dispose();
                        Sprites.Clear();
                    }
                    sprite = MakeSprite(sh, part, s, colour, c.Glow);
                    Sprites[key] = sprite;
                }
                var w = sprite.Picture.Width;
                var h = sprite.Picture.Height;
                g.DrawImage(sprite.Picture, new Rectangle(sprite.X, sprite.Y, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
            }

            /// <summary>One lit part drawn into its own picture, on the same pixel grid as the controller.</summary>
            private static Sprite MakeSprite(Shape sh, int part, float s, Color colour, PadGlow style)
            {
                var small = part < PartFace || part == PartView || part == PartMenu || part == PartShare;
                var path = part < PartFace ? sh.Arms[part - PartArm] : part < PartTouchpad ? sh.FaceDiscs[part - PartFace]
                    : part == PartTouchpad ? sh.Touchpad! : part == PartView ? sh.View : part == PartMenu ? sh.Menu
                    : part == PartShare ? sh.Share! : part == PartGuide ? sh.Guide : sh.Bumper;
                var bounds = path.GetBounds();
                if (part == PartBumperRight) bounds.X = W - bounds.Right;
                if (part >= PartBumperLeft) bounds.Y += sh.BumperPress;
                var reach = 0f;
                foreach (var layer in Glows[Math.Max(0, Math.Min(Glows.Length - 1, (int)style))]) reach = Math.Max(reach, layer.Width);
                bounds.Inflate(reach * (small ? 0.75f : 1f) / 2f + 3f, reach * (small ? 0.75f : 1f) / 2f + 3f);
                var x = (int)Math.Floor(bounds.Left * s) - 1;
                var y = (int)Math.Floor(bounds.Top * s) - 1;
                var picture = new Bitmap(Math.Max(1, (int)Math.Ceiling(bounds.Right * s) + 1 - x), Math.Max(1, (int)Math.Ceiling(bounds.Bottom * s) + 1 - y), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(picture))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TranslateTransform(-x, -y);
                    g.ScaleTransform(s, s);
                    if (part == PartBumperRight) g.MultiplyTransform(Mirror);
                    if (part >= PartBumperLeft) g.TranslateTransform(0f, sh.BumperPress);
                    // On the white DualSense a white press would melt into the body: a thin dark edge keeps the part's shape.
                    // The photo's lit parts sit on its dark buttons, as in the owner's HTML, and its PS button only glows;
                    // so does the photo Xbox's Xbox button, black on both photos (a fill would turn it a pale grey disc).
                    var fill = sh.Photo && part == PartGuide ? 0f : part >= PartBumperLeft ? 0.7f : 0.72f;
                    Lit(g, path, colour, 1f, style, s, small, fill, edge: (sh.LightBody || (!sh.IsXbox && !sh.Photo)) && part < PartBumperLeft);
                    if (part >= PartFace && part < PartTouchpad) Symbol(g, sh, part - PartFace, lit: true, s);
                }
                return new Sprite(picture, x, y);
            }

            /// <summary>A lit part: its glow (in the chosen style), a fill in the colour, and the style's crisp ring.</summary>
            private static void Lit(Graphics g, GraphicsPath path, Color colour, float strength, PadGlow style, float s, bool small, float fill = 0.72f, bool edge = false)
            {
                Halo(g, path, colour, strength, style, small ? 0.75f : 1f);
                using (var b = new SolidBrush(Color.FromArgb(Alpha(fill * strength), colour))) g.FillPath(b, path);
                Rings(g, path, colour, strength, style, s, small ? 0.75f : 1f);
                if (edge)
                    using (var pen = new Pen(Color.FromArgb(120, 0, 0, 0), Math.Max(1.4f, 0.8f / s)) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, path);
            }

            /// <summary>The glow's soft layers, widest first, under what they light.</summary>
            private static void Halo(Graphics g, GraphicsPath path, Color colour, float strength, PadGlow style, float size)
            {
                var layers = Glows[Math.Max(0, Math.Min(Glows.Length - 1, (int)style))];
                using (var pen = new Pen(colour, 1f) { LineJoin = LineJoin.Round })
                    for (var i = layers.Length - 1; i >= 0; i--)
                    {
                        if (layers[i].Ring) continue;
                        pen.Width = layers[i].Width * size;
                        pen.Color = Color.FromArgb(Alpha(layers[i].Alpha * strength), colour);
                        g.DrawPath(pen, path);
                    }
            }

            /// <summary>The glow's crisp ring (Soft: in the colour; Neon: white), over the fill.</summary>
            private static void Rings(Graphics g, GraphicsPath path, Color colour, float strength, PadGlow style, float s, float size)
            {
                var layers = Glows[Math.Max(0, Math.Min(Glows.Length - 1, (int)style))];
                foreach (var layer in layers)
                {
                    if (!layer.Ring) continue;
                    using (var pen = new Pen(Color.FromArgb(Alpha(layer.Alpha * strength), layer.White ? Color.White : colour), Math.Max(layer.Width * size, 1.3f / s)) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, path);
                }
            }

            /// <summary>A face button's symbol: muted at rest (kept picture), glowing in its colour when pressed.</summary>
            private static void Symbol(Graphics g, Shape sh, int i, bool lit, float s)
            {
                var colour = sh.SymbolColours[i];
                var path = sh.Symbols[i];
                if (sh.IsXbox)
                {
                    if (!lit)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(235, colour))) g.FillPath(b, path);
                        return;
                    }
                    using (var pen = new Pen(colour, 1f) { LineJoin = LineJoin.Round })
                    {
                        pen.Width = 9f;
                        pen.Color = Color.FromArgb(50, colour);
                        g.DrawPath(pen, path);
                        pen.Width = 4.5f;
                        pen.Color = Color.FromArgb(100, colour);
                        g.DrawPath(pen, path);
                        // A dark edge, so a yellow Y still reads on a light press fill.
                        pen.Width = Math.Max(2.4f, 1.2f / s);
                        pen.Color = Color.FromArgb(150, 0, 0, 0);
                        g.DrawPath(pen, path);
                    }
                    using (var b = new SolidBrush(colour)) g.FillPath(b, path);
                    return;
                }
                var width = sh.SymbolWidth;
                using (var pen = new Pen(lit ? colour : Dull(colour), width) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (lit)
                    {
                        pen.Width = width * 4.4f;
                        pen.Color = Color.FromArgb(46, colour);
                        g.DrawPath(pen, path);
                        pen.Width = width * 2.5f;
                        pen.Color = Color.FromArgb(95, colour);
                        g.DrawPath(pen, path);
                        pen.Width = width + Math.Max(2.2f, 1.2f / s);
                        pen.Color = Color.FromArgb(120, 0, 0, 0);
                        g.DrawPath(pen, path);
                        pen.Width = width;
                        pen.Color = colour;
                    }
                    g.DrawPath(pen, path);
                }
            }

            private static Color Dull(Color c) => Color.FromArgb(225, (int)(c.R * 0.82f), (int)(c.G * 0.82f), (int)(c.B * 0.82f));

            // ---- Sticks ----

            /// <summary>
            /// A stick: the cap moves up to 26% of its size (85% of that sideways, 70% up and down, the HTML's
            /// 35° view; +Y goes up), its top tilts toward the push, a halo in the highlight follows it as strong as
            /// the push, and a white ring shows the click. With no data it stays in the middle, dimmed.
            /// </summary>
            private static void Thumb(Graphics g, Shape sh, PointF centre, float x, float y, bool known, bool clicked, PadColours c, float s, float fade)
            {
                var r = sh.CapRadius;
                x = Signed(x);
                y = Signed(y);
                var travel = 0.26f * 2f * r;
                var p = new PointF(centre.X + x * 0.85f * travel, centre.Y - y * 0.7f * travel);
                var push = Math.Min(1f, (float)Math.Sqrt(x * x + y * y));
                if (known && push > 0.02f)
                {
                    var a = push * 0.75f;
                    var ring = Circle(p, r * 1.06f);
                    using (var pen = new Pen(c.Highlight, r * 0.3f))
                    {
                        pen.Color = Color.FromArgb(Alpha(0.22f * a), c.Highlight);
                        g.DrawEllipse(pen, ring);
                        pen.Width = r * 0.16f;
                        pen.Color = Color.FromArgb(Alpha(0.5f * a), c.Highlight);
                        g.DrawEllipse(pen, ring);
                        pen.Width = Math.Max(r * 0.06f, 1.2f / s);
                        pen.Color = Color.FromArgb(Alpha(a), c.Highlight);
                        g.DrawEllipse(pen, ring);
                    }
                }
                // The cap's shadow in its socket, its skirt, then its dished top turned toward the push.
                using (var b = new SolidBrush(Fade(Color.FromArgb(130, 0, 0, 0), fade))) g.FillEllipse(b, Circle(new PointF(p.X, p.Y + r * 0.12f), r * 1.03f));
                var skirt = Circle(p, r);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(skirt, 1f, 1f), Fade(sh.IsXbox ? Color.FromArgb(0x40, 0x44, 0x4b) : Color.FromArgb(0x3c, 0x3f, 0x46), fade),
                                                       Fade(Color.FromArgb(0x0c, 0x0d, 0x0f), fade), LinearGradientMode.Vertical))
                    g.FillEllipse(b, skirt);
                var top = Circle(new PointF(p.X + x * 0.13f * r, p.Y - y * 0.13f * r), r * 0.78f);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(top, 1f, 1f), Fade(Color.FromArgb(0x08, 0x09, 0x0a), fade), Fade(Color.FromArgb(0x33, 0x36, 0x3c), fade), LinearGradientMode.Vertical))
                    g.FillEllipse(b, top);
                using (var pen = new Pen(Fade(Color.FromArgb(110, 0x60, 0x64, 0x6b), fade), Math.Max(r * 0.045f, 1f / s)))
                    g.DrawEllipse(pen, top);
                using (var pen = new Pen(Fade(Color.FromArgb(80, 255, 255, 255), fade), Math.Max(r * 0.06f, 1f / s)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, Circle(p, r * 0.92f), 200f, 55f);
                if (clicked)
                    using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), Math.Max(2.6f, 1.8f / s)))
                        g.DrawEllipse(pen, Circle(p, r + Math.Max(2.6f, 1.8f / s) / 2f + 0.5f / s));
                if (!known)
                    using (var b = new SolidBrush(Color.FromArgb(Alpha(0.6f * fade), 0, 0, 0)))
                        g.FillEllipse(b, Circle(p, r + 1f));
            }

            // ---- The bodies (kept) ----

            private static void DualSenseBody(Graphics g, Shape sh, float s)
            {
                // The back shell shows under the grips' edges.
                Under(g, sh, Color.FromArgb(0x1c, 0x1e, 0x22), 10f);
                Fill(g, sh.Body, Color.FromArgb(0xf6, 0xf7, 0xf9), Color.FromArgb(0xd6, 0xd9, 0xde));
                // The grips' lower half a touch darker, and a soft dark edge inside the outline: it reads round.
                var state = g.Save();
                g.SetClip(sh.Body, CombineMode.Intersect);
                using (var b = new LinearGradientBrush(new PointF(0f, 0f), new PointF(0f, sh.BodyBox.Bottom + 1f), Color.Transparent, Color.Black))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(46, 0, 0, 0) },
                        Positions = new[] { 0f, 0.55f, 1f },
                    };
                    g.FillPath(b, sh.Body);
                }
                InnerEdge(g, sh.Body, 30f, 0.9f);
                g.Restore(state);
                using (var pen = new Pen(Color.FromArgb(170, 255, 255, 255), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    var top = g.Save();
                    g.TranslateTransform(0f, 2.5f);
                    g.DrawPath(pen, sh.TopEdge);
                    g.Restore(top);
                }
                using (var pen = new Pen(Color.FromArgb(120, 0x5a, 0x5e, 0x66), Math.Max(1.4f, 0.8f / s)))
                    g.DrawPath(pen, sh.Body);
                // The slot of the light on the top.
                using (var slot = Pill(500f, 93f, 56f, 8f, 0f))
                    Fill(g, slot, Color.FromArgb(0x2c, 0x2f, 0x34), Color.FromArgb(0x55, 0x59, 0x60));

                // The dark lower panel round the sticks, then the touchpad, with a fine dotted surface.
                Fill(g, sh.Panel!, Color.FromArgb(0x1e, 0x20, 0x24), Color.FromArgb(0x09, 0x0a, 0x0c));
                state = g.Save();
                g.SetClip(sh.Panel!, CombineMode.Intersect);
                InnerEdge(g, sh.Panel!, 16f, 0.6f);
                g.Restore(state);
                var pad = sh.Touchpad!;
                using (var pen = new Pen(Color.FromArgb(70, 0, 0, 0), 7f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, pad);
                Fill(g, pad, Color.FromArgb(0x24, 0x26, 0x2b), Color.FromArgb(0x0c, 0x0d, 0x0f));
                state = g.Save();
                g.SetClip(pad, CombineMode.Intersect);
                using (var dot = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                    for (var y = 136f; y < 318f; y += 12.5f)
                        for (var x = 290f + (((int)((y - 136f) / 12.5f)) % 2) * 6.25f; x < 712f; x += 12.5f)
                            g.FillEllipse(dot, x - 1.5f, y - 1.5f, 3f, 3f);
                using (var gloss = new LinearGradientBrush(new PointF(0f, 118f), new PointF(0f, 230f), Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
                    g.FillRectangle(gloss, 280f, 119f, 440f, 110f);
                g.Restore(state);
                using (var pen = new Pen(Color.FromArgb(200, 0x05, 0x05, 0x06), 2f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, pad);

                // The speaker holes, the Guide (a plain circle) and the mute button.
                using (var hole = new SolidBrush(Color.FromArgb(0x30, 0x33, 0x39)))
                {
                    for (var i = -2; i <= 2; i++) g.FillEllipse(hole, Circle(new PointF(500f + i * 15f, 344f), 4.2f));
                    for (var i = -2; i <= 1; i++) g.FillEllipse(hole, Circle(new PointF(507.5f + i * 15f, 358f), 4.2f));
                }
                Button(g, sh.Guide, s);
                using (var mute = Pill(500f, 446f, 40f, 10f, 0f)) Button(g, mute, s);
                Button(g, sh.View, s);
                Button(g, sh.Menu, s);

                // The d-pad, with a small arrow on each arm; the face buttons with their symbols.
                for (var i = 0; i < 4; i++)
                {
                    Button(g, sh.Arms[i], s);
                    var box = sh.Arms[i].GetBounds();
                    var c = new PointF(box.X + box.Width / 2f, box.Y + box.Height / 2f);
                    var d = Direction(i);
                    var n = new PointF(-d.Y, d.X);
                    var tip = new PointF(c.X + d.X * 12f, c.Y + d.Y * 12f);
                    using (var arrow = new SolidBrush(Color.FromArgb(170, 0xb4, 0xb9, 0xc0)))
                        g.FillPolygon(arrow, new[] { tip, new PointF(c.X + d.X * 4f + n.X * 6f, c.Y + d.Y * 4f + n.Y * 6f), new PointF(c.X + d.X * 4f - n.X * 6f, c.Y + d.Y * 4f - n.Y * 6f) });
                }
                for (var i = 0; i < 4; i++)
                {
                    Button(g, sh.FaceDiscs[i], s);
                    Symbol(g, sh, i, lit: false, s);
                }
                Sockets(g, sh, s);
            }

            private static void XboxBody(Graphics g, Shape sh, float s)
            {
                Under(g, sh, Color.FromArgb(0x08, 0x09, 0x0a), 9f);
                Fill(g, sh.Body, Color.FromArgb(0x2a, 0x2e, 0x34), Color.FromArgb(0x16, 0x18, 0x1b));
                var state = g.Save();
                g.SetClip(sh.Body, CombineMode.Intersect);
                // A faint light on the upper face, the grips' fine dots, and a dark edge inside the outline.
                using (var b = new LinearGradientBrush(new PointF(0f, sh.BodyBox.Top - 1f), new PointF(0f, sh.BodyBox.Bottom + 1f), Color.Transparent, Color.Transparent))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) },
                        Positions = new[] { 0f, 0.45f, 1f },
                    };
                    g.FillPath(b, sh.Body);
                }
                using (var dot = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                    for (var y = 430f; y < 660f; y += 11f)
                        for (var x = 20f + (((int)((y - 430f) / 11f)) % 2) * 5.5f; x < 990f; x += 11f)
                        {
                            if (x > 300f && x < 700f) continue;
                            g.FillEllipse(dot, x - 1.4f, y - 1.4f, 2.8f, 2.8f);
                        }
                InnerEdge(g, sh.Body, 26f, 1.2f);
                g.Restore(state);
                // A lighter rim all round and a highlight on the top edge: it reads over a dark scene too.
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), Math.Max(2.2f, 1f / s)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, sh.Body);
                using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    var top = g.Save();
                    g.TranslateTransform(0f, 3f);
                    g.DrawPath(pen, sh.TopEdge);
                    g.Restore(top);
                }

                // The Guide (a plain circle), View, Share and Menu.
                Button(g, sh.Guide, s, Color.FromArgb(0x7a, 0x80, 0x8a));
                using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1.6f, 0.8f / s)))
                    g.DrawEllipse(pen, Circle(new PointF(500f, 148f), 27f));
                Button(g, sh.View, s, Color.FromArgb(0x3a, 0x3e, 0x45));
                Button(g, sh.Menu, s, Color.FromArgb(0x3a, 0x3e, 0x45));
                if (sh.Share != null) Button(g, sh.Share, s, Color.FromArgb(0x3a, 0x3e, 0x45));

                // The d-pad: a dish with the cross in it.
                var dpad = new PointF(372f, 400f);
                var dish = Circle(dpad, 64f);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(dish, 1f, 1f), Color.FromArgb(0x0b, 0x0c, 0x0e), Color.FromArgb(0x1d, 0x20, 0x24), LinearGradientMode.Vertical))
                    g.FillEllipse(b, dish);
                using (var pen = new Pen(Color.FromArgb(55, 255, 255, 255), Math.Max(1.6f, 0.9f / s))) g.DrawEllipse(pen, dish);
                using (var cross = RoundPolygon(new[]
                {
                    P(dpad, -18, -54), P(dpad, 18, -54), P(dpad, 18, -18), P(dpad, 54, -18), P(dpad, 54, 18), P(dpad, 18, 18),
                    P(dpad, 18, 54), P(dpad, -18, 54), P(dpad, -18, 18), P(dpad, -54, 18), P(dpad, -54, -18), P(dpad, -18, -18),
                }, 6f))
                    Button(g, cross, s, Color.FromArgb(0x4a, 0x4e, 0x55));
                for (var i = 0; i < 4; i++)
                {
                    Button(g, sh.FaceDiscs[i], s, Color.FromArgb(0x3a, 0x3e, 0x45));
                    Symbol(g, sh, i, lit: false, s);
                }
                Sockets(g, sh, s);
            }

            /// <summary>The body's outline a little lower and dark: the back shell, under the face's edges.</summary>
            private static void Under(Graphics g, Shape sh, Color colour, float drop)
            {
                var state = g.Save();
                g.TranslateTransform(0f, drop);
                using (var b = new SolidBrush(colour)) g.FillPath(b, sh.Body);
                g.Restore(state);
            }

            /// <summary>A soft dark band just inside an outline (the caller clips to it): the edge turns away from the light.</summary>
            private static void InnerEdge(Graphics g, GraphicsPath path, float width, float strength)
            {
                using (var pen = new Pen(Color.Black, width) { LineJoin = LineJoin.Round })
                    foreach (var (share, alpha) in new[] { (1f, 14), (0.6f, 18), (0.28f, 24) })
                    {
                        pen.Width = width * share;
                        pen.Color = Color.FromArgb((int)(alpha * strength), 0, 0, 0);
                        g.DrawPath(pen, path);
                    }
            }

            /// <summary>A dark glossy button: a vertical gradient, a light on its upper half, a dark rim.</summary>
            private static void Button(Graphics g, GraphicsPath path, float s, Color? edge = null)
            {
                Fill(g, path, Color.FromArgb(0x30, 0x33, 0x39), Color.FromArgb(0x0b, 0x0c, 0x0e));
                var box = path.GetBounds();
                var state = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var gloss = new LinearGradientBrush(new PointF(0f, box.Top - 0.5f), new PointF(0f, box.Top + box.Height * 0.55f), Color.FromArgb(40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)))
                    g.FillRectangle(gloss, box.X, box.Y, box.Width, box.Height * 0.55f);
                g.Restore(state);
                using (var pen = new Pen(edge ?? Color.FromArgb(220, 0, 0, 0), Math.Max(1.6f, 0.9f / s)) { LineJoin = LineJoin.Round })
                {
                    if (edge != null) pen.Color = Color.FromArgb(150, edge.Value);
                    g.DrawPath(pen, path);
                }
            }

            /// <summary>The sticks' sockets: dark wells lit a little from above, with a bevel round them.</summary>
            private static void Sockets(Graphics g, Shape sh, float s)
            {
                foreach (var c in sh.Sockets)
                {
                    var well = new RectangleF(c.X - sh.Socket.Width, c.Y - sh.Socket.Height, sh.Socket.Width * 2f, sh.Socket.Height * 2f);
                    using (var bevel = new Pen(Color.FromArgb(sh.IsXbox ? 50 : 40, 255, 255, 255), 3f))
                        g.DrawEllipse(bevel, RectangleF.Inflate(well, 2.5f, 2.5f));
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(well);
                        using (var b = new PathGradientBrush(path)
                        {
                            CenterPoint = new PointF(c.X, c.Y - sh.Socket.Height * 0.35f),
                            CenterColor = Color.FromArgb(0x25, 0x28, 0x2d),
                            SurroundColors = new[] { Color.FromArgb(0x04, 0x04, 0x05) },
                        })
                            g.FillPath(b, path);
                    }
                    using (var pen = new Pen(Color.FromArgb(230, 0, 0, 0), Math.Max(2f, 1f / s))) g.DrawEllipse(pen, well);
                }
            }

            /// <summary>The ghost's marks: a rim in the ghost's colour (the radar's, ADR-0029) and a small ghost tag above.</summary>
            private static void GhostMarks(Graphics g, Shape sh, float s)
            {
                using (var pen = new Pen(Color.FromArgb(170, GhostColour), Math.Max(3f, 1.4f / s)) { LineJoin = LineJoin.Round }) g.DrawPath(pen, sh.Body);
                GhostTag(g, sh, s);
            }

            /// <summary>The small ghost tag above the controller, in the ghost's colour.</summary>
            private static void GhostTag(Graphics g, Shape sh, float s)
            {
                var colour = GhostColour;
                using (var tag = Pill(sh.Tag.X, sh.Tag.Y, 92f, 46f, 0f))
                {
                    using (var b = new SolidBrush(Color.FromArgb(185, 12, 13, 16))) g.FillPath(b, tag);
                    using (var pen = new Pen(Color.FromArgb(200, colour), Math.Max(2.4f, 1.2f / s))) g.DrawPath(pen, tag);
                }
                // A ghost: a round head, a wavy hem, two eyes.
                var c = sh.Tag;
                using (var ghost = new GraphicsPath())
                {
                    ghost.AddArc(c.X - 15f, c.Y - 18f, 30f, 30f, 180f, 180f);
                    ghost.AddLine(c.X + 15f, c.Y - 3f, c.X + 15f, c.Y + 15f);
                    ghost.AddLine(c.X + 15f, c.Y + 15f, c.X + 10f, c.Y + 10f);
                    ghost.AddLine(c.X + 10f, c.Y + 10f, c.X + 5f, c.Y + 15f);
                    ghost.AddLine(c.X + 5f, c.Y + 15f, c.X, c.Y + 10f);
                    ghost.AddLine(c.X, c.Y + 10f, c.X - 5f, c.Y + 15f);
                    ghost.AddLine(c.X - 5f, c.Y + 15f, c.X - 10f, c.Y + 10f);
                    ghost.AddLine(c.X - 10f, c.Y + 10f, c.X - 15f, c.Y + 15f);
                    ghost.CloseFigure();
                    using (var b = new SolidBrush(colour)) g.FillPath(b, ghost);
                }
                using (var eye = new SolidBrush(Color.FromArgb(12, 13, 16)))
                {
                    g.FillEllipse(eye, c.X - 8.5f, c.Y - 6f, 6f, 8f);
                    g.FillEllipse(eye, c.X + 2.5f, c.Y - 6f, 6f, 8f);
                }
            }

            /// <summary>The empty state's caption: bold, white, letter-spaced, over the darkened controller's middle.</summary>
            private static void Caption(Graphics g, Shape sh, float s, float ox, float oy, string text)
            {
                if (string.IsNullOrEmpty(text)) return;
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                {
                    format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                    var font = FontOf(Math.Max(11f, 32f * s), true);
                    var widths = new float[text.Length];
                    var total = Spaced(g, text, font, format, widths);
                    // Never wider than most of the controller: a long caption is drawn smaller.
                    var room = sh.BodyBox.Width * s * 0.8f;
                    if (total > room)
                    {
                        font = FontOf(font.Size / TextScale * room / total, true);
                        total = Spaced(g, text, font, format, widths);
                    }
                    var gap = font.Size * 0.09f;
                    var x = ox + (sh.BodyBox.X + sh.BodyBox.Width / 2f) * s - total / 2f;
                    var y = oy + (sh.BodyBox.Y + sh.BodyBox.Height * 0.48f) * s - font.Height / 2f;
                    using (var shade = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                    using (var white = new SolidBrush(Color.White))
                        for (var i = 0; i < text.Length; i++)
                        {
                            var letter = text[i].ToString();
                            g.DrawString(letter, font, shade, x + 1f, y + 1.5f, format);
                            g.DrawString(letter, font, white, x, y, format);
                            x += widths[i] + gap;
                        }
                }
            }

            /// <summary>Each letter's width into <paramref name="widths"/>; returns the whole width with the spacing.</summary>
            private static float Spaced(Graphics g, string text, Font font, StringFormat format, float[] widths)
            {
                var gap = font.Size * 0.09f;
                var total = 0f;
                for (var i = 0; i < text.Length; i++)
                {
                    widths[i] = g.MeasureString(text[i].ToString(), font, PointF.Empty, format).Width;
                    total += widths[i] + (i > 0 ? gap : 0f);
                }
                return total;
            }

            // ---- Small helpers ----

            private static void Fill(Graphics g, GraphicsPath path, Color top, Color bottom)
            {
                var box = path.GetBounds();
                using (var b = new LinearGradientBrush(new PointF(0f, box.Top - 1f), new PointF(0f, box.Bottom + 1f), top, bottom))
                    g.FillPath(b, path);
            }

            private static Color Fade(Color c, float fade) => fade >= 1f ? c : Color.FromArgb((int)(c.A * fade), c);

            private static int Alpha(float share) => Math.Max(0, Math.Min(255, (int)(share * 255f + 0.5f)));

            private static float Unit(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));

            private static float Signed(float v) => float.IsNaN(v) ? 0f : Math.Max(-1f, Math.Min(1f, v));

            private static RectangleF Circle(PointF c, float r) => new RectangleF(c.X - r, c.Y - r, r * 2f, r * 2f);

            private static PointF P(PointF c, float dx, float dy) => new PointF(c.X + dx, c.Y + dy);

            /// <summary>Up, right, down, left, as screen directions.</summary>
            private static PointF Direction(int i) => i == 0 ? new PointF(0f, -1f) : i == 1 ? new PointF(1f, 0f) : i == 2 ? new PointF(0f, 1f) : new PointF(-1f, 0f);

            private static ColorMatrix Dim(float brightness, float saturation)
            {
                const float lr = 0.2126f, lg = 0.7152f, lb = 0.0722f;
                var k = 1f - saturation;
                return new ColorMatrix(new[]
                {
                    new[] { brightness * (k * lr + saturation), brightness * k * lr, brightness * k * lr, 0f, 0f },
                    new[] { brightness * k * lg, brightness * (k * lg + saturation), brightness * k * lg, 0f, 0f },
                    new[] { brightness * k * lb, brightness * k * lb, brightness * (k * lb + saturation), 0f, 0f },
                    new[] { 0f, 0f, 0f, 1f, 0f },
                    new[] { 0f, 0f, 0f, 0f, 1f },
                });
            }

            /// <summary>A pill (a rectangle with fully round ends), turned by <paramref name="angle"/> degrees about its centre.</summary>
            private static GraphicsPath Pill(float cx, float cy, float w, float h, float angle)
            {
                var path = new GraphicsPath();
                var d = Math.Min(w, h);
                var r = new RectangleF(cx - w / 2f, cy - h / 2f, w, h);
                path.AddArc(r.Left, r.Top, d, d, 180f, 90f);
                path.AddArc(r.Right - d, r.Top, d, d, 270f, 90f);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90f, 90f);
                path.CloseFigure();
                if (angle != 0f)
                    using (var m = new Matrix())
                    {
                        m.RotateAt(angle, new PointF(cx, cy));
                        path.Transform(m);
                    }
                return path;
            }

            private static GraphicsPath Disc(PointF c, float r)
            {
                var path = new GraphicsPath();
                path.AddEllipse(Circle(c, r));
                return path;
            }

            /// <summary>A polygon with its corners rounded by <paramref name="radius"/> (at most half of each side).</summary>
            private static GraphicsPath RoundPolygon(PointF[] corners, float radius)
            {
                var path = new GraphicsPath();
                var n = corners.Length;
                for (var i = 0; i < n; i++)
                {
                    var p = corners[i];
                    var a = Toward(p, corners[(i + n - 1) % n], radius);
                    var b = Toward(p, corners[(i + 1) % n], radius);
                    path.AddBezier(a, Lerp(a, p, 0.55f), Lerp(b, p, 0.55f), b);
                }
                path.CloseFigure();
                return path;
            }

            private static PointF Toward(PointF p, PointF q, float distance)
            {
                var dx = q.X - p.X;
                var dy = q.Y - p.Y;
                var length = (float)Math.Sqrt(dx * dx + dy * dy);
                if (length < 0.001f) return p;
                var t = Math.Min(distance, length / 2f) / length;
                return new PointF(p.X + dx * t, p.Y + dy * t);
            }

            private static PointF Lerp(PointF a, PointF b, float t) => new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

            /// <summary>A whole outline from its left half (beziers from the top's middle round to the bottom's middle).</summary>
            private static GraphicsPath Symmetric(PointF[] left)
            {
                var path = new GraphicsPath();
                path.AddBeziers(left);
                var right = new PointF[left.Length];
                for (var i = 0; i < left.Length; i++)
                {
                    var p = left[left.Length - 1 - i];
                    right[i] = new PointF(W - p.X, p.Y);
                }
                path.AddBeziers(right);
                path.CloseFigure();
                return path;
            }

            /// <summary>The top edge between the bumpers, from one bezier of the left half (mirrored for the right).</summary>
            private static GraphicsPath Edge(PointF a, PointF c1, PointF c2, PointF b)
            {
                var path = new GraphicsPath();
                path.AddBezier(b, c2, c1, a);
                path.AddBezier(a, new PointF(W - c1.X, c1.Y), new PointF(W - c2.X, c2.Y), new PointF(W - b.X, b.Y));
                return path;
            }

            private static PointF[] Points(params float[] xy)
            {
                var points = new PointF[xy.Length / 2];
                for (var i = 0; i < points.Length; i++) points[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
                return points;
            }

            /// <summary>An arm of the DualSense d-pad: pointed toward the middle, square at its outer end.</summary>
            private static GraphicsPath Arm(PointF c, int i)
            {
                var d = Direction(i);
                var n = new PointF(-d.Y, d.X);
                PointF At(float along, float side) => new PointF(c.X + d.X * along + n.X * side, c.Y + d.Y * along + n.Y * side);
                return RoundPolygon(new[] { At(13f, 0f), At(33f, 23f), At(68f, 23f), At(68f, -23f), At(33f, -23f) }, 7f);
            }

            // ---- The layouts ----

            /// <summary>
            /// The DualSense, in the proportions of the owner's photo (white body, the dark panel round the sticks,
            /// a black touchpad, dark d-pad and buttons), drawn as our own shapes. Its places follow that overlay's
            /// calibration (touchpad, d-pad, face buttons, sticks, Guide), measured as fractions of the controller.
            /// </summary>
            private static Shape BuildDualSense()
            {
                var sh = new Shape { Name = "dualsense" };
                var body = Points(
                    500, 84, 420, 82, 330, 84, 262, 92,
                    215, 96, 160, 104, 118, 124,
                    84, 138, 62, 170, 50, 208,
                    36, 262, 18, 335, 12, 410,
                    6, 480, 26, 550, 70, 558,
                    100, 566, 132, 554, 152, 530,
                    186, 498, 228, 468, 258, 450,
                    275, 478, 302, 494, 336, 494,
                    370, 494, 398, 484, 420, 474,
                    448, 463, 478, 458, 500, 458);
                sh.Body = Symmetric(body);
                sh.BodyBox = sh.Body.GetBounds();
                sh.TopEdge = Edge(new PointF(500, 84), new PointF(420, 82), new PointF(330, 84), new PointF(262, 92));
                sh.Panel = Symmetric(Points(
                    500, 316, 450, 316, 400, 316, 350, 316,
                    296, 316, 266, 338, 262, 380,
                    259, 410, 258, 432, 258, 450,
                    275, 478, 302, 494, 336, 494,
                    370, 494, 398, 484, 420, 474,
                    448, 463, 478, 458, 500, 458));
                sh.Touchpad = RoundPolygon(Points(296, 120, 704, 120, 672, 322, 328, 322), 26f);
                sh.Trigger = Points(
                    136, 100, 133, 80, 128, 62, 131, 48,
                    133, 38, 142, 32, 156, 28,
                    190, 18, 222, 12, 242, 14,
                    252, 15, 256, 22, 255, 32,
                    255, 55, 252, 80, 250, 100,
                    212, 100, 174, 100, 136, 100);
                sh.TriggerLip = Points(142, 42, 170, 30, 215, 20, 247, 22);
                sh.TriggerBottom = 100f;
                sh.TriggerHeight = 88f;
                sh.TriggerMid = 193f;
                sh.Bumper = new GraphicsPath();
                sh.Bumper.AddBeziers(Points(
                    122, 110, 124, 94, 140, 86, 165, 82,
                    200, 76, 230, 70, 246, 72,
                    258, 74, 262, 88, 258, 104,
                    255, 118, 246, 124, 230, 127,
                    195, 133, 160, 142, 138, 142,
                    124, 142, 120, 126, 122, 110));
                sh.Bumper.CloseFigure();
                sh.BumperLip = Points(130, 96, 150, 86, 200, 79, 244, 77);
                sh.BumperPress = 2.4f;
                sh.ArcCentre = new PointF(190f, 62f);
                sh.ArcRadius = 94f;
                sh.ArcWidth = 20f;
                sh.ArcStart = 163f;
                sh.ArcSweep = 177f;
                sh.Sockets = new[] { new PointF(340f, 422f), new PointF(660f, 422f) };
                sh.Socket = new SizeF(64f, 58f);
                sh.Caps = new[] { new PointF(340f, 430f), new PointF(660f, 430f) };
                sh.CapRadius = 47f;
                var dpad = new PointF(185f, 290f);
                for (var i = 0; i < 4; i++) sh.Arms[i] = Arm(dpad, i);
                // South (cross), East (circle), West (square), North (triangle).
                sh.Face = new[] { new PointF(818f, 364f), new PointF(888f, 298f), new PointF(748f, 298f), new PointF(818f, 232f) };
                sh.FaceRadius = 33f;
                sh.SymbolColours = new[] { PlayCross, PlayCircle, PlaySquare, PlayTriangle };
                var size = sh.FaceRadius * 2f * 0.82f;
                sh.SymbolWidth = size * 0.08f;
                for (var i = 0; i < 4; i++)
                {
                    sh.FaceDiscs[i] = Disc(sh.Face[i], sh.FaceRadius);
                    sh.Symbols[i] = PlayShape(i, sh.Face[i], size);
                }
                sh.View = Pill(262f, 200f, 19f, 36f, -16f);
                sh.Menu = Pill(738f, 200f, 19f, 36f, 16f);
                sh.Guide = Disc(new PointF(500f, 404f), 19f);
                sh.Tag = new PointF(500f, 38f);
                sh.ShadowDrop = 14f;
                // The arcs rise to about -42; the shadow goes under the grips.
                sh.Bounds = RectangleF.FromLTRB(0f, -46f, W, 590f);
                return sh;
            }

            /// <summary>The HTML overlay's symbols on a 100 box (stroke 8): cross, circle, square, triangle.</summary>
            private static GraphicsPath PlayShape(int i, PointF c, float size)
            {
                PointF At(float x, float y) => new PointF(c.X + (x - 50f) / 100f * size, c.Y + (y - 50f) / 100f * size);
                var path = new GraphicsPath();
                switch (i)
                {
                    case 0:
                        path.AddLine(At(22, 22), At(78, 78));
                        path.StartFigure();
                        path.AddLine(At(78, 22), At(22, 78));
                        break;
                    case 1:
                        path.AddEllipse(Circle(c, 34f / 100f * size));
                        break;
                    case 2:
                        using (var square = RoundPolygon(new[] { At(18, 18), At(82, 18), At(82, 82), At(18, 82) }, 6f / 100f * size))
                            path.AddPath(square, false);
                        break;
                    default:
                        path.AddPolygon(new[] { At(50, 16), At(85, 79), At(15, 79) });
                        break;
                }
                return path;
            }

            /// <summary>
            /// The Xbox Series controller's layout: offset sticks (left up, right down), the d-pad low on the left,
            /// A B X Y high on the right, the Guide at the top's middle and View, Share and Menu between, in a dark
            /// carbon body with a lighter rim.
            /// </summary>
            private static Shape BuildXbox()
            {
                var sh = new Shape { Name = "xbox", IsXbox = true };
                // Narrower and round at the shoulders, widest at the grips.
                var body = Points(
                    500, 96, 450, 95, 400, 98, 360, 104,
                    300, 110, 230, 106, 180, 112,
                    132, 118, 100, 145, 92, 180,
                    78, 250, 44, 330, 34, 420,
                    24, 510, 46, 590, 86, 620,
                    112, 642, 146, 656, 178, 650,
                    214, 642, 240, 616, 262, 588,
                    284, 552, 310, 510, 345, 494,
                    385, 478, 440, 476, 500, 476);
                sh.Body = Symmetric(body);
                sh.BodyBox = sh.Body.GetBounds();
                sh.TopEdge = Edge(new PointF(500, 96), new PointF(450, 95), new PointF(400, 98), new PointF(360, 104));
                sh.Trigger = Points(
                    172, 92, 166, 74, 160, 58, 166, 44,
                    172, 30, 190, 20, 215, 15,
                    245, 9, 275, 8, 295, 14,
                    309, 18, 314, 30, 313, 44,
                    312, 62, 310, 78, 308, 92,
                    262, 92, 217, 92, 172, 92);
                sh.TriggerLip = Points(176, 38, 205, 22, 260, 13, 304, 24);
                sh.TriggerBottom = 92f;
                sh.TriggerHeight = 78f;
                sh.TriggerMid = 239f;
                sh.Bumper = new GraphicsPath();
                // A curved bar over the shoulder's corner.
                sh.Bumper.AddBeziers(Points(
                    355, 74, 300, 62, 200, 58, 152, 78,
                    122, 90, 104, 114, 98, 144,
                    96, 158, 108, 164, 116, 152,
                    128, 128, 154, 110, 195, 104,
                    255, 96, 315, 98, 352, 108,
                    366, 110, 370, 78, 355, 74));
                sh.Bumper.CloseFigure();
                sh.BumperLip = Points(348, 79, 290, 68, 190, 66, 132, 92);
                sh.BumperPress = 3f;
                sh.ArcCentre = new PointF(240f, 58f);
                sh.ArcRadius = 100f;
                sh.ArcWidth = 20f;
                sh.ArcStart = 182f;
                sh.ArcSweep = 156f;
                sh.Sockets = new[] { new PointF(258f, 258f), new PointF(628f, 400f) };
                sh.Socket = new SizeF(68f, 64f);
                sh.Caps = new[] { new PointF(258f, 264f), new PointF(628f, 406f) };
                sh.CapRadius = 50f;
                var dpad = new PointF(372f, 400f);
                for (var i = 0; i < 4; i++)
                {
                    var d = Direction(i);
                    var n = new PointF(-d.Y, d.X);
                    PointF At(float along, float side) => new PointF(dpad.X + d.X * along + n.X * side, dpad.Y + d.Y * along + n.Y * side);
                    sh.Arms[i] = RoundPolygon(new[] { At(18f, 18f), At(54f, 18f), At(54f, -18f), At(18f, -18f) }, 6f);
                }
                // South (A), East (B), West (X), North (Y).
                sh.Face = new[] { new PointF(742f, 326f), new PointF(810f, 258f), new PointF(674f, 258f), new PointF(742f, 190f) };
                sh.FaceRadius = 33f;
                sh.SymbolColours = new[] { LetterA, LetterB, LetterX, LetterY };
                var letters = new[] { "A", "B", "X", "Y" };
                for (var i = 0; i < 4; i++)
                {
                    sh.FaceDiscs[i] = Disc(sh.Face[i], sh.FaceRadius);
                    sh.Symbols[i] = Letter(letters[i], sh.Face[i], sh.FaceRadius * 1.0f);
                }
                sh.View = Disc(new PointF(428f, 258f), 15f);
                sh.Menu = Disc(new PointF(572f, 258f), 15f);
                sh.Share = Pill(500f, 300f, 36f, 17f, 0f);
                sh.Guide = Disc(new PointF(500f, 148f), 36f);
                sh.Tag = new PointF(500f, 44f);
                sh.ShadowDrop = 14f;
                sh.Bounds = RectangleF.FromLTRB(0f, -54f, W, 680f);
                return sh;
            }

            /// <summary>A button's letter as a shape, its cap height <paramref name="height"/>, centred on the button.</summary>
            private static GraphicsPath Letter(string letter, PointF c, float height)
            {
                var path = new GraphicsPath();
                FontFamily family;
                try
                {
                    family = new FontFamily("Segoe UI");
                }
                catch (ArgumentException)
                {
                    family = FontFamily.GenericSansSerif;
                }
                using (family)
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                    // Segoe UI's capitals are about 0.7 of its em.
                    path.AddString(letter, family, (int)FontStyle.Bold, height / 0.7f, PointF.Empty, format);
                var box = path.GetBounds();
                using (var m = new Matrix())
                {
                    m.Translate(c.X - (box.X + box.Width / 2f), c.Y - (box.Y + box.Height / 2f));
                    path.Transform(m);
                }
                return path;
            }
        }
    }
}
