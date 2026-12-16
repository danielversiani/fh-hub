using System;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// A part's box in the photo DualSense look, as the owner's HTML overlay calibrates it: left, top, width and
    /// height in % of the photo (its #cal-root, 2210 × 1252 px), turned by <see cref="Angle"/> degrees
    /// (clockwise on the screen) about its centre. The pixel properties are in the photo's own pixels.
    /// </summary>
    public readonly struct PhotoBox
    {
        public PhotoBox(float left, float top, float width, float height, float angle = 0f)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
            Angle = angle;
        }

        public readonly float Left, Top, Width, Height, Angle;

        public float X => Left * PadPhoto.Width / 100f;
        public float Y => Top * PadPhoto.Height / 100f;
        public float W => Width * PadPhoto.Width / 100f;
        public float H => Height * PadPhoto.Height / 100f;
        public float CentreX => X + W / 2f;
        public float CentreY => Y + H / 2f;

        /// <summary>The same box on the other side (the HTML's _mBox): mirrored about the photo's middle, turned the other way.</summary>
        public PhotoBox Mirrored() => new PhotoBox(100f - Left - Width, Top, Width, Height, -Angle);
    }

    /// <summary>A trigger's pressure arc in the photo's pixels, as GDI+ draws arcs: degrees clockwise from +X, y down.</summary>
    public readonly struct PhotoArc
    {
        public PhotoArc(float centreX, float centreY, float radius, float thickness, float start, float sweep)
        {
            CentreX = centreX;
            CentreY = centreY;
            Radius = radius;
            Thickness = thickness;
            Start = start;
            Sweep = sweep;
        }

        public readonly float CentreX, CentreY, Radius, Thickness, Start, Sweep;

        /// <summary>The same arc on the other side of the photo, run the other way (the R2 arc from the L2 one).</summary>
        public PhotoArc Mirrored() => new PhotoArc(PadPhoto.Width - CentreX, CentreY, Radius, Thickness, 180f - Start, -Sweep);
    }

    /// <summary>
    /// Where a tilted trigger's top and bottom edges land, in fractions of its box's height from the box's top
    /// (at rest 0 and 1; pressed, the top comes down and the bottom a little below the box).
    /// </summary>
    public readonly struct TriggerTilt
    {
        public TriggerTilt(float top, float bottom)
        {
            Top = top;
            Bottom = bottom;
        }

        public readonly float Top, Bottom;
    }

    /// <summary>
    /// The photo DualSense (the owner, 2026-12-12: "Pq não usar a foto do meu html?"; the pictures are his own,
    /// made by him for his HTML overlay "PS5 Overlay Standalone v9"): where each part sits and how it moves, from
    /// that overlay's calibration (its _defBox defaults with his saved state.pos on top) and its renderVals. The
    /// app draws the pictures with these numbers (BoxPainter.PadPhoto.cs).
    /// </summary>
    public static class PadPhoto
    {
        /// <summary>The photo's size in pixels: the HTML's #cal-root has its aspect ratio (2210/1252).</summary>
        public const int Width = 2210, Height = 1252;

        /// <summary>
        /// How wide the HTML drew the photo in a 1920 × 1080 OBS source (min(63vw, 112vh), CSS px): its pixel
        /// sizes (glows, rings, the trigger's 700 px perspective) are turned into the photo's pixels with it.
        /// </summary>
        public const float RootCssWidth = 1209.6f;

        /// <summary>One CSS px of the HTML in the photo's pixels (about 1.83).</summary>
        public const float CssPixel = Width / RootCssWidth;

        /// <summary>The triggers' perspective in the HTML (CSS px).</summary>
        public const float TriggerPerspective = 700f;

        // ---- The overlay's boxes (% of the photo) ----

        public static readonly PhotoBox L2 = new PhotoBox(12.49f, 1.36f, 12.99f, 14.06f);
        public static readonly PhotoBox R2 = new PhotoBox(74.62f, 1.36f, 12.9f, 14.06f);
        public static readonly PhotoBox L1 = new PhotoBox(11.04f, 10.54f, 15.07f, 15.18f);
        public static readonly PhotoBox R1 = new PhotoBox(73.89f, 10.54f, 15.07f, 15.18f);
        /// <summary>The touchpad, with corners of 6% of its width and of its height.</summary>
        public static readonly PhotoBox Touchpad = new PhotoBox(30.5f, 24.5f, 39f, 33f);
        public const float TouchpadCorner = 0.06f;
        /// <summary>Create (View) and Options (Menu): pills.</summary>
        public static readonly PhotoBox Create = new PhotoBox(25.08f, 32.4f, 2.2f, 6.4f, -16f);
        public static readonly PhotoBox Options = new PhotoBox(72.91f, 32.4f, 2.2f, 6.4f, 15f);
        /// <summary>The d-pad's arms, with corners of 35% of their width and of their height.</summary>
        public static readonly PhotoBox DpadUp = new PhotoBox(15.98f, 42.19f, 4.6f, 7f);
        public static readonly PhotoBox DpadRight = new PhotoBox(21.06f, 51.25f, 5.1f, 5.3f);
        public static readonly PhotoBox DpadDown = new PhotoBox(16.25f, 58.15f, 4.6f, 7f);
        public static readonly PhotoBox DpadLeft = new PhotoBox(10.85f, 50.41f, 5.1f, 5.3f);
        public const float DpadCorner = 0.35f;
        /// <summary>The face buttons' lit discs (ellipses in their turned boxes).</summary>
        public static readonly PhotoBox Cross = new PhotoBox(78.46f, 58.39f, 6.3f, 9.8f, 3f);
        public static readonly PhotoBox Circle = new PhotoBox(85.86f, 47.33f, 6.5f, 10f, -26f);
        public static readonly PhotoBox Square = new PhotoBox(70.97f, 47.81f, 6.7f, 10.2f, -1f);
        public static readonly PhotoBox Triangle = new PhotoBox(78.48f, 36.81f, 7.1f, 10.6f, -209f);
        /// <summary>The face buttons' symbols when pressed: a 100 × 100 drawing fitted in each box (the SVG's viewBox).</summary>
        public static readonly PhotoBox CrossSymbol = new PhotoBox(78.43f, 59.37f, 6.2f, 8.8f);
        public static readonly PhotoBox CircleSymbol = new PhotoBox(86.1f, 48.7f, 5.8f, 8.4f);
        public static readonly PhotoBox SquareSymbol = new PhotoBox(71.5f, 49.3f, 5.6f, 8.2f);
        public static readonly PhotoBox TriangleSymbol = new PhotoBox(79.2f, 37.9f, 5.4f, 8f);
        /// <summary>The symbols' stroke, in the 100 × 100 drawing.</summary>
        public const float SymbolStroke = 8f;
        /// <summary>The PS button's glow (a circle; it has no fill).</summary>
        public static readonly PhotoBox Ps = new PhotoBox(48.07f, 67.31f, 4f, 7.06f);
        /// <summary>The L2 pressure arc's SVG box (R2's is its mirror).</summary>
        public static readonly PhotoBox ArcL2 = new PhotoBox(-4.98f, -17.55f, 42.6f, 48.6f, -3f);
        /// <summary>The dark sockets under the sticks and the sticks' caps.</summary>
        public static readonly PhotoBox LeftSocket = new PhotoBox(27.79f, 64.67f, 12.52f, 19.70f);
        public static readonly PhotoBox RightSocket = new PhotoBox(59.69f, 64.67f, 12.52f, 19.70f);
        public static readonly PhotoBox LeftCap = new PhotoBox(28.42f, 68.61f, 11.95f, 17.73f);
        public static readonly PhotoBox RightCap = new PhotoBox(59.68f, 68.61f, 11.95f, 17.73f);

        /// <summary>
        /// The see-through wells the caps sit in, measured on the photo (centre and half-sizes, px): its
        /// transparent holes are 247 px wide, widest at y 969.5 (left) and 970 (right), and run out under the
        /// controller at the bottom.
        /// </summary>
        public static readonly (float X, float Y, float RadiusX, float RadiusY) LeftWell = (760f, 969.5f, 123.5f, 106f);
        public static readonly (float X, float Y, float RadiusX, float RadiusY) RightWell = (1450f, 970f, 123.5f, 106f);

        // ---- How the parts move and light (renderVals) ----

        /// <summary>A pressed bumper goes down 3% of its height.</summary>
        public const float BumperPress = 0.03f;
        /// <summary>A pressed bumper's highlight: the colour at 70% over the bumper's own shape.</summary>
        public const float BumperLit = 0.7f;
        /// <summary>A trigger's highlight: up to 80% at full pressure, from 45% of its height (none) to 82% (full), from the bottom.</summary>
        public const float TriggerLit = 0.8f, TriggerLitFrom = 0.45f, TriggerLitFull = 0.82f;
        /// <summary>The lit buttons' fill (the d-pad, the face buttons, the touchpad, Create and Options).</summary>
        public const float ButtonFill = 0.72f;
        /// <summary>A stick's travel: 26% of its cap's box, 85% of it sideways and 70% up and down (the 35° view).</summary>
        public const float StickTravel = 0.26f, StickSideways = 0.85f, StickUpDown = 0.7f;
        /// <summary>A pushed stick's cap turns up to 24° toward the push.</summary>
        public const float StickTiltDegrees = 24f;
        /// <summary>The stick's halo: its box 9% larger than the cap's on each side, a ring from 80% to 100% of its radius (brightest at 89%), up to 75% strong.</summary>
        public const float HaloInset = 0.09f, HaloInner = 0.8f, HaloPeak = 0.89f, HaloStrength = 0.75f;
        /// <summary>A clicked stick (L3, R3): a 3 CSS px ring round its cap at 90% white.</summary>
        public const float ClickRingCss = 3f;

        /// <summary>
        /// A trigger tilted back by <paramref name="pressure"/> (0..1): the HTML's rotateX(-52° × p) with a
        /// translateY(10% × p), about the bottom edge, seen through a 700 px perspective from the box's middle.
        /// GDI+ draws it squashed between the two edges this gives (the top's slight widening is left out).
        /// </summary>
        public static TriggerTilt Tilt(float pressure)
        {
            var p = float.IsNaN(pressure) ? 0f : Math.Max(0f, Math.Min(1f, pressure));
            // The trigger box's height in the HTML (CSS px): its % of a root RootCssWidth wide.
            var h = L2.Height / 100f * RootCssWidth * Height / Width;
            var angle = 52.0 * p * Math.PI / 180.0;
            var drop = 0.1f * p * h;
            float Project(float y)
            {
                // From the hinge (the box's bottom), after the drop; the tilt brings the top toward the viewer.
                var dy = y + drop - h;
                var turned = h + dy * (float)Math.Cos(angle);
                var near = -dy * (float)Math.Sin(angle);
                var k = TriggerPerspective / (TriggerPerspective - near);
                return (h / 2f + (turned - h / 2f) * k) / h;
            }
            return new TriggerTilt(Project(0f), Project(h));
        }

        /// <summary>
        /// The L2 pressure arc: the HTML's SVG path "M 8 78 A 46 46 0 0 1 92 40" (a radius too small for its ends,
        /// so the browser makes it a half circle through them), stroke 10, in a 100 × 100 view fitted (meet) in
        /// <see cref="ArcL2"/> and turned with it. It runs from its lower outer end, over the top, clockwise.
        /// </summary>
        public static PhotoArc LeftArc { get; } = Arc(ArcL2);

        /// <summary>The R2 arc: the HTML mirrors the box and the path.</summary>
        public static PhotoArc RightArc => LeftArc.Mirrored();

        private static PhotoArc Arc(PhotoBox box)
        {
            const float x1 = 8f, y1 = 78f, x2 = 92f, y2 = 40f, stroke = 10f;
            var k = Math.Min(box.W, box.H) / 100f;
            var left = box.X + (box.W - 100f * k) / 2f;
            var top = box.Y + (box.H - 100f * k) / 2f;
            var radius = (float)Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)) / 2f;
            float cx = (x1 + x2) / 2f, cy = (y1 + y2) / 2f;
            var start = (float)(Math.Atan2(y1 - cy, x1 - cx) * 180.0 / Math.PI);
            // In the photo, then turned about the box's centre (CSS rotate: clockwise on the screen).
            var px = left + cx * k - box.CentreX;
            var py = top + cy * k - box.CentreY;
            var a = box.Angle * Math.PI / 180.0;
            var turnedX = (float)(px * Math.Cos(a) - py * Math.Sin(a));
            var turnedY = (float)(px * Math.Sin(a) + py * Math.Cos(a));
            return new PhotoArc(box.CentreX + turnedX, box.CentreY + turnedY, radius * k, stroke * k, start + box.Angle, 180f);
        }

        /// <summary>
        /// A stick's cap pushed by <paramref name="x"/>, <paramref name="y"/> (-1..1, +Y up): its shift in
        /// fractions of the cap's box (+Y down on the screen), and how much it narrows while turned toward the push.
        /// </summary>
        public static (float X, float Y, float ScaleX, float ScaleY) Stick(float x, float y)
        {
            x = Signed(x);
            y = Signed(y);
            var tilt = StickTiltDegrees * Math.PI / 180.0;
            return (x * StickTravel * StickSideways, -y * StickTravel * StickUpDown,
                    (float)Math.Cos(tilt * x), (float)Math.Cos(tilt * y));
        }

        /// <summary>How strong a pushed stick's halo is (0..<see cref="HaloStrength"/>).</summary>
        public static float Halo(float x, float y)
        {
            x = Signed(x);
            y = Signed(y);
            return HaloStrength * Math.Min(1f, (float)Math.Sqrt(x * x + y * y));
        }

        private static float Signed(float v) => float.IsNaN(v) ? 0f : Math.Max(-1f, Math.Min(1f, v));
    }
}
