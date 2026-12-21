using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>A round part of a photo (a button, a stick's cap, the d-pad's disc), in the photo's pixels.</summary>
    public readonly struct PhotoCircle
    {
        public PhotoCircle(float x, float y, float radius)
        {
            X = x;
            Y = y;
            Radius = radius;
        }

        public readonly float X, Y, Radius;
    }

    /// <summary>An upright pill of a photo (the middle button under View and Menu), its centre and size in the photo's pixels.</summary>
    public readonly struct PhotoPill
    {
        public PhotoPill(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public readonly float X, Y, Width, Height;
    }

    /// <summary>A photo Xbox's cap as pushed (<see cref="XboxPhoto.Stick"/>): its shift in shares of its width (+Y down) and its turn's flat projection.</summary>
    public readonly struct XboxStickPose : IEquatable<XboxStickPose>
    {
        public XboxStickPose(float x, float y, float scaleX, float scaleY, float shear)
        {
            X = x;
            Y = y;
            ScaleX = scaleX;
            ScaleY = scaleY;
            Shear = shear;
        }

        /// <summary>At rest: where the photo has it, unturned.</summary>
        public static XboxStickPose Still => new XboxStickPose(0f, 0f, 1f, 1f, 0f);

        public readonly float X, Y, ScaleX, ScaleY, Shear;

        public bool Equals(XboxStickPose other) => X == other.X && Y == other.Y && ScaleX == other.ScaleX && ScaleY == other.ScaleY && Shear == other.Shear;

        public override bool Equals(object? obj) => obj is XboxStickPose other && Equals(other);

        public override int GetHashCode()
        {
            // No HashCode.Combine on .NET Framework 4.8 (the app's build).
            unchecked
            {
                var h = X.GetHashCode();
                h = h * 31 + Y.GetHashCode();
                h = h * 31 + ScaleX.GetHashCode();
                h = h * 31 + ScaleY.GetHashCode();
                return h * 31 + Shear.GetHashCode();
            }
        }
    }

    /// <summary>
    /// One photo of the photo Xbox looks (Pad/Art/xbox-black.jpg or xbox-white.jpg, made by tools/pad-art/xbox.ps1): where
    /// each part sits, in the picture's own pixels (measured on it, 2026-12-15), and the parts the photo has not (the
    /// triggers, hidden behind the bumpers in a front view, and the pressure arcs round them), drawn here.
    /// </summary>
    public sealed class XboxPhotoLayout
    {
        internal XboxPhotoLayout(string name, int width, int height, float axis, bool light)
        {
            Name = name;
            Width = width;
            Height = height;
            Axis = axis;
            Light = light;
        }

        /// <summary>"xbox-black" or "xbox-white": the pictures' names.</summary>
        public string Name { get; }
        /// <summary>The picture's size in pixels.</summary>
        public int Width { get; }
        public int Height { get; }
        /// <summary>The controller's middle (x): the right shoulder is the left one mirrored about it.</summary>
        public float Axis { get; }
        /// <summary>A white controller: its lit parts get a thin dark edge, so a white light still shows on it.</summary>
        public bool Light { get; }

        /// <summary>The sticks' caps (the knurled ring and its dished top): what moves.</summary>
        public PhotoCircle LeftCap { get; internal set; }
        public PhotoCircle RightCap { get; internal set; }

        /// <summary>The face buttons' lit discs (the button's top, inside its dark rim).</summary>
        public PhotoCircle A { get; internal set; }
        public PhotoCircle B { get; internal set; }
        public PhotoCircle X { get; internal set; }
        public PhotoCircle Y { get; internal set; }

        public PhotoCircle View { get; internal set; }
        public PhotoCircle Menu { get; internal set; }
        /// <summary>The Xbox button's logo.</summary>
        public PhotoCircle Guide { get; internal set; }
        /// <summary>The small button under View and Menu (the Elite's profile button; it lights with a Series controller's Share).</summary>
        public PhotoPill Share { get; internal set; }

        /// <summary>The Elite's d-pad disc and how wide each direction's arm is (half its width): the middle row and column of its faceted grid.</summary>
        public PhotoCircle Dpad { get; internal set; }
        public float DpadArm { get; internal set; }

        /// <summary>LB as a polygon: its lower edge along the face, its top past the outline (the photo's own edge cuts it).</summary>
        public IReadOnlyList<(float X, float Y)> LeftBumper { get; internal set; } = Array.Empty<(float, float)>();
        public IReadOnlyList<(float X, float Y)> RightBumper => Mirrored(LeftBumper);

        /// <summary>
        /// LT as a run of cubic beziers (a start point, then three points per curve, closed): a trigger seen from the
        /// front, standing over the left shoulder a small gap clear of it (the owner's references, 2026-12-16).
        /// </summary>
        public IReadOnlyList<(float X, float Y)> LeftTrigger { get; internal set; } = Array.Empty<(float, float)>();
        public IReadOnlyList<(float X, float Y)> RightTrigger => Mirrored(LeftTrigger);

        /// <summary>
        /// The picture's top edge under LT, measured on it (where its alpha reaches half, left to right): what the
        /// trigger keeps gamepadviewer.com's gap clear of (<see cref="XboxPhoto.TriggerGap"/>).
        /// </summary>
        public IReadOnlyList<(float X, float Y)> LeftShoulderEdge { get; internal set; } = Array.Empty<(float, float)>();

        /// <summary>How wide the controller is on the picture (from the first to the last column where its alpha reaches half): what the gap is a share of.</summary>
        public float ControllerWidth { get; internal set; }

        /// <summary>
        /// LT's pressure arc round the trigger, outside the photo (the owner: "aquele 'halo' por fora como temos no
        /// dualsense"): from its lower outer end, over the top, clockwise (GDI+ degrees, y down).
        /// </summary>
        public PhotoArc LeftArc { get; internal set; }

        /// <summary>RT's arc: LT's mirrored about <see cref="Axis"/>, run the other way.</summary>
        public PhotoArc RightArc => new PhotoArc(2f * Axis - LeftArc.CentreX, LeftArc.CentreY, LeftArc.Radius, LeftArc.Thickness, 180f - LeftArc.Start, -LeftArc.Sweep);

        /// <summary>What the look draws reaches this high (y, above the picture): the arcs' outer edge.</summary>
        public float Top => LeftArc.CentreY - LeftArc.Radius - LeftArc.Thickness / 2f;

        private IReadOnlyList<(float X, float Y)> Mirrored(IReadOnlyList<(float X, float Y)> points)
        {
            var mirrored = new (float X, float Y)[points.Count];
            for (var i = 0; i < points.Count; i++) mirrored[i] = (2f * Axis - points[i].X, points[i].Y);
            return mirrored;
        }
    }

    /// <summary>
    /// The photo Xbox looks (the owner, 2026-12-15: "Vamos incluir um realista pro xbox também ... Os gatilhos devem ser
    /// preenchidos progressivamente e vamos adicionar também aquele 'halo' por fora como temos no dualsense"): two
    /// product photos of the Xbox Elite Series 2, black and white (used at his decision, app/THIRD_PARTY_NOTICES.md),
    /// with the photo DualSense's behaviour (<see cref="PadPhoto"/>): the caps move and turn as gamepadviewer.com moves
    /// them (2026-12-16) with the photo DualSense's halo, the buttons light at their places, and the triggers, which this photo hides, stand on the shoulders as
    /// the owner's references draw them (2026-12-16) and fill from the bottom with the pressure, the pressure arc
    /// round each filling segment by segment. The app
    /// draws the pictures with these numbers (BoxPainter.XboxPhoto.cs).
    /// </summary>
    public static class XboxPhoto
    {
        // ---- The shoulders, on the black picture (first: the layouts below are made from them) ----

        /// <summary>LB's outline on the black picture: up the seam by the top plate, along the face, round the outer end.</summary>
        private static readonly (float X, float Y)[] BlackBumper =
        {
            (580f, -10f), (580f, 69f), (557f, 63f), (530f, 56f), (499f, 53f), (461f, 54f), (403f, 61f), (345f, 77f),
            (288f, 102f), (250f, 126f), (236f, 142f), (226f, 100f), (260f, 40f), (330f, -10f),
        };

        /// <summary>
        /// LT on the black picture, an Xbox trigger seen from the front as the owner's references draw it (padcraft.shop's
        /// "Xbox Realistic" and gamepadviewer.com's Xbox, 2026-12-16: "justamente pra vc ver a implementação dos gatilhos
        /// e fazer igual"): a fin over the shoulder, its inner edge upright, its outer edge a quarter ellipse (centre
        /// 425, 95; 135 × 302) sweeping from the top down to the outer bottom, the top's inner corner rounded, 207 px
        /// above the picture. Its bottom follows the shoulder a small gap clear of it, as gamepadviewer.com's
        /// (the owner, the same day: "Coloca uma pequena distância entre os gatilhos e o resto do corpo do controle.
        /// EXATAMENTE IGUAL a referência que eu mandei do gamepadviewer"): the black picture's edge
        /// (<see cref="BlackShoulderEdge"/>) moved up along its normal by <see cref="TriggerGap"/> of the controller's
        /// width (54 px at the outer corner, 35 at the narrowest, 42 at the inner corner), fitted by one curve (within
        /// 1 px); so it is 187 px wide at its bottom. Until then its bottom went behind the photo. Two curves up the outer edge, the top's corner, the inner edge, the bottom (a start point,
        /// three per curve).
        /// </summary>
        private static readonly (float X, float Y)[] BlackTrigger =
        {
            (296f, 5.8f),
            (302.5f, -41.1f), (314f, -83.8f), (329.5f, -118.5f),
            (354.9f, -175.2f), (389.2f, -207f), (425f, -207f),
            (450f, -207f), (482f, -205f), (482f, -180f),
            (482.3f, -133.9f), (482.9f, -83.5f), (483.4f, -34.5f),
            (426.3f, -14.4f), (371f, -9.5f), (296f, 5.8f),
        };

        // ---- The gap under the triggers, as gamepadviewer.com's ----
        //
        // Its Xbox skin (overlay.gamepadviewer.com/loader/xbox-assets/base.svg, 750 px wide, read 2026-12-16; measured at
        // 8x, the review's figures) draws each trigger above the body with a gap between them (the nearest distance from
        // the trigger's bottom to the body): 25.4 px at the outer corner, 20.5 a quarter of the way in, 17.4 half way,
        // narrowest at 70% (16.4), opening again toward the inner edge as the bumper's top falls away (16.8 at 80%,
        // 17.9 at 90%, 18.75 at 95%, 19.8 at the inner corner). As shares of the controller's width:

        /// <summary>The gap under a trigger at its outer bottom corner: gamepadviewer.com's 25.4 px on its 750 px controller.</summary>
        public const float TriggerGapOuter = 25.4f / 750f;

        /// <summary>The gap under a trigger where it is narrowest, 70% of the way in: gamepadviewer.com's 16.4 px on its 750 px controller.</summary>
        public const float TriggerGapNarrowest = 16.4f / 750f;

        /// <summary>The gap under a trigger at its inner bottom corner: gamepadviewer.com's 19.8 px on its 750 px controller.</summary>
        public const float TriggerGapInner = 19.8f / 750f;

        /// <summary>
        /// The gap gamepadviewer.com leaves under a trigger at <paramref name="t"/> along its bottom (0 the outer corner,
        /// 1 the inner one), as a share of the controller's width: its measured figures, straight between.
        /// </summary>
        public static float TriggerGap(float t)
        {
            t = float.IsNaN(t) ? 0f : Math.Max(0f, Math.Min(1f, t));
            float[] at = { 0f, 0.25f, 0.5f, 0.7f, 0.8f, 0.9f, 0.95f, 1f };
            float[] px = { 25.4f, 20.5f, 17.4f, 16.4f, 16.8f, 17.9f, 18.75f, 19.8f };
            for (var i = 1; i < at.Length; i++)
                if (t <= at[i]) return (px[i - 1] + (px[i] - px[i - 1]) * (t - at[i - 1]) / (at[i] - at[i - 1])) / 750f;
            return px[px.Length - 1] / 750f;
        }

        /// <summary>The black picture's top edge under LT (measured 2026-12-16, every 10 px).</summary>
        private static readonly (float X, float Y)[] BlackShoulderEdge =
        {
            (280f, 76.8f), (290f, 70.1f), (300f, 64.2f), (310f, 58.7f), (320f, 53.8f), (330f, 49.2f), (340f, 45.1f), (350f, 41f),
            (360f, 37.4f), (370f, 33.7f), (380f, 30.3f), (390f, 27.3f), (400f, 24.3f), (410f, 21.5f), (420f, 18.6f), (430f, 16.6f),
            (440f, 14.6f), (450f, 12.2f), (460f, 10.4f), (470f, 8.7f), (480f, 7.4f), (490f, 7f), (500f, 6.9f),
        };

        /// <summary>The white picture's top edge under LT (measured 2026-12-16, every 8 px): about 2 px lower than the black one's scaled.</summary>
        private static readonly (float X, float Y)[] WhiteShoulderEdge =
        {
            (140f, 45.2f), (148f, 39.3f), (156f, 34.4f), (164f, 30.4f), (172f, 26.6f), (180f, 23.5f), (188f, 20.5f), (196f, 17.7f),
            (204f, 15.4f), (212f, 13.2f), (220f, 11.3f), (228f, 9.4f), (236f, 7.8f), (244f, 6.5f), (252f, 5.7f),
        };

        /// <summary>LT's arc on the black picture: round the fin, about 23 px clear of its top (14 px or more by its control points), its ends 10° below level and clear of the outline.</summary>
        private static readonly PhotoArc BlackArc = new PhotoArc(415f, -60f, 185f, 22f, 170f, 200f);

        /// <summary>A filled trigger's colour (the photo DualSense's lit trigger at full pressure).</summary>
        public const float TriggerLit = PadPhoto.TriggerLit;

        /// <summary>A pressed bumper's light: the colour at 70% in its own shape, as on the photo DualSense.</summary>
        public const float BumperLit = PadPhoto.BumperLit;

        /// <summary>
        /// On the white photo, the most a lit bumper's colour may weigh (its luma, Rec. 709): its bumper is white
        /// plastic, so white (the default colour) or another light colour would melt into it (the review of
        /// 2026-12-15: only a 1 px grey line showed at 410 × 245). White turns a mid grey.
        /// </summary>
        public const float LightBumperLuma = 0.55f;

        /// <summary>
        /// How much a bumper's colour (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>) is darkened
        /// on the white photo: by as much as brings its luma down to <see cref="LightBumperLuma"/>, its hue kept;
        /// a colour already that dark is kept (1).
        /// </summary>
        public static float LightBumperShade(byte r, byte g, byte b)
        {
            var luma = (0.2126f * r + 0.7152f * g + 0.0722f * b) / 255f;
            return luma <= LightBumperLuma ? 1f : LightBumperLuma / luma;
        }

        /// <summary>
        /// The black Elite Series 2 (1600 × 1124 px). Measured on the picture (2026-12-15). Its shoulders are the
        /// reference the white one's are scaled from.
        /// </summary>
        public static XboxPhotoLayout Black { get; } = MakeBlack();

        /// <summary>The white Elite Series 2 Core (817 × 575 px): the same render half as big, measured on its own picture.</summary>
        public static XboxPhotoLayout White { get; } = MakeWhite();

        /// <summary>The layout of a photo by its name, or null.</summary>
        public static XboxPhotoLayout? Named(string name) => name == Black.Name ? Black : name == White.Name ? White : null;

        private static XboxPhotoLayout MakeBlack()
        {
            var l = new XboxPhotoLayout("xbox-black", 1600, 1124, 800f, light: false)
            {
                LeftCap = new PhotoCircle(386.5f, 312.5f, 88.5f),
                RightCap = new PhotoCircle(1014f, 560f, 88.5f),
                A = new PhotoCircle(1216.5f, 425f, 51f),
                B = new PhotoCircle(1326f, 321f, 51f),
                X = new PhotoCircle(1105f, 316f, 51f),
                Y = new PhotoCircle(1218f, 207.5f, 51f),
                View = new PhotoCircle(684f, 313f, 33f),
                Menu = new PhotoCircle(918f, 313f, 33f),
                Guide = new PhotoCircle(801f, 151f, 60f),
                Share = new PhotoPill(800f, 397f, 70f, 31f),
                Dpad = new PhotoCircle(587f, 578f, 134f),
                DpadArm = 46.5f,
            };
            Shoulders(l, 1f, 0f, 0f, 0f);
            l.LeftShoulderEdge = BlackShoulderEdge;
            l.ControllerWidth = 1585f;
            return l;
        }

        private static XboxPhotoLayout MakeWhite()
        {
            var l = new XboxPhotoLayout("xbox-white", 817, 575, 408f, light: true)
            {
                LeftCap = new PhotoCircle(197.5f, 160.5f, 50.5f),
                RightCap = new PhotoCircle(515.5f, 285f, 50.5f),
                A = new PhotoCircle(619f, 218.5f, 25.5f),
                B = new PhotoCircle(674.5f, 165f, 25.5f),
                X = new PhotoCircle(562.5f, 162.5f, 25.5f),
                Y = new PhotoCircle(619.5f, 107.5f, 25.5f),
                View = new PhotoCircle(348.5f, 162.5f, 17f),
                Menu = new PhotoCircle(467.5f, 163f, 17f),
                Guide = new PhotoCircle(408f, 78.5f, 31f),
                Share = new PhotoPill(408f, 205f, 37f, 17f),
                Dpad = new PhotoCircle(299.5f, 296f, 67f),
                DpadArm = 24f,
            };
            // The same render as the black one at 0.5106 of its size (the Xbox buttons, the sticks and the d-pad agree to 2 px);
            // its shoulder's edge sits about 1.9 px lower than the black one's scaled, so the trigger does too (the same gap).
            Shoulders(l, WhiteScale, -0.8f, 1.3f, 1.9f);
            l.LeftShoulderEdge = WhiteShoulderEdge;
            l.ControllerWidth = 802f;
            return l;
        }

        /// <summary>How big the white picture is against the black one (their Xbox buttons, sticks and d-pads, 2026-12-15).</summary>
        public const float WhiteScale = 0.5106f;

        /// <summary>The black picture's bumper, trigger and arc, scaled by <paramref name="k"/> and moved, for <paramref name="l"/> (the trigger <paramref name="triggerDy"/> further down).</summary>
        private static void Shoulders(XboxPhotoLayout l, float k, float dx, float dy, float triggerDy)
        {
            (float X, float Y)[] Moved((float X, float Y)[] points)
            {
                var moved = new (float X, float Y)[points.Length];
                for (var i = 0; i < points.Length; i++) moved[i] = (points[i].X * k + dx, points[i].Y * k + dy);
                return moved;
            }
            l.LeftBumper = Moved(BlackBumper);
            var trigger = Moved(BlackTrigger);
            for (var i = 0; i < trigger.Length; i++) trigger[i] = (trigger[i].X, trigger[i].Y + triggerDy);
            l.LeftTrigger = trigger;
            l.LeftArc = new PhotoArc(BlackArc.CentreX * k + dx, BlackArc.CentreY * k + dy, BlackArc.Radius * k, BlackArc.Thickness * k, BlackArc.Start, BlackArc.Sweep);
        }

        // ---- How the parts move and light ----

        /// <summary>How much of a trigger is filled at <paramref name="pressure"/> (0..1): as much as it is pressed.</summary>
        public static float Fill(float pressure) => float.IsNaN(pressure) ? 0f : Math.Max(0f, Math.Min(1f, pressure));

        /// <summary>
        /// The fill's top (y) on a trigger whose visible part runs from <paramref name="top"/> to <paramref name="bottom"/>:
        /// it rises from the bottom with the pressure ("preenchidos progressivamente"), one level across the whole
        /// trigger, as the owner's gamepadviewer.com reference fills its triggers (2026-12-16).
        /// </summary>
        public static float Level(float top, float bottom, float pressure) => bottom - Fill(pressure) * (bottom - top);

        /// <summary>
        /// How much of pixel row <paramref name="y"/> a trigger's fill covers in one column, and how much of that the
        /// brighter line on the fill's top covers: the rows from <paramref name="level"/> (the whole trigger's,
        /// <see cref="Level"/>) down. The column's lowest clear row is <paramref name="bottom"/> (the shoulder under
        /// the trigger slopes, so a column over the higher part starts filling later, as a level rising behind it
        /// would). The row the level crosses is covered as far as it is, so the top moves smoothly; the rows under
        /// <paramref name="bottom"/> (the trigger's faint edge) fill as the bottom row does. The line
        /// is <paramref name="line"/> rows thick from the level down.
        /// </summary>
        public static (float Fill, float Line) Row(float level, int bottom, float line, int y)
        {
            var fill = Math.Max(0f, Math.Min(1f, Math.Min(y, bottom) + 1f - level));
            if (fill <= 0f) return (0f, 0f);
            var lit = Math.Min(y + 1f, level + line) - Math.Max(y, level);
            return (fill, Math.Max(0f, Math.Min(fill, lit)));
        }

        // ---- The sticks, as gamepadviewer.com moves them ----
        //
        // The owner, 2026-12-16: "Aproveita e já vê como o gamepadviewer faz os analógicos pra usar engenharia reversa
        // pra fazer igual". Its overlay (overlay.gamepadviewer.com/loader/tester.js, from Google's gamepad tester, Apache
        // 2.0, read 2026-12-16) moves its Xbox skin's 83 px cap by the stick's value × 22 px (STICK_OFFSET) on each axis,
        // only once the stick is out of a round dead zone of 0.25 (ANALOGUE_STICK_THRESHOLD); turns it by
        // rotateX(-22° × y) rotateY(22° × x) (y down; STICK_CURVING) with no perspective, so the cap only narrows and
        // leans; and shows a light cap while it is clicked (the sprite's pressed half). The numbers below are those.

        /// <summary>How far a cap moves at full push on each axis, as a share of its width (gamepadviewer.com: 22 px on an 83 px cap).</summary>
        public const float StickTravel = 22f / 83f;

        /// <summary>How far a cap turns at full push on each axis (gamepadviewer.com turns it by its offset's px in degrees).</summary>
        public const float StickTiltDegrees = 22f;

        /// <summary>A push shorter than this (its length, 0..1) leaves the cap still (gamepadviewer.com's ANALOGUE_STICK_THRESHOLD).</summary>
        public const float StickDeadZone = 0.25f;

        /// <summary>A clicked cap's light: the colour at the lit buttons' strength (gamepadviewer.com shows a light cap).</summary>
        public const float StickClickLit = PadPhoto.ButtonFill;

        /// <summary>
        /// A stick's cap pushed by <paramref name="x"/>, <paramref name="y"/> (-1..1, +Y up): its shift in shares of the
        /// cap's width (+Y down on the screen), and the turn's flat projection, rotateX(a) rotateY(b) with
        /// a = 22° × y and b = 22° × x seen from the front: a point (u, v) of the cap from its middle lands at
        /// (u × ScaleX, v × ScaleY + u × Shear). Still inside the dead zone.
        /// </summary>
        public static XboxStickPose Stick(float x, float y)
        {
            x = Signed(x);
            y = Signed(y);
            if (Math.Sqrt(x * x + y * y) < StickDeadZone) return XboxStickPose.Still;
            var a = StickTiltDegrees * y * Math.PI / 180.0;
            var b = StickTiltDegrees * x * Math.PI / 180.0;
            return new XboxStickPose(x * StickTravel, -y * StickTravel, (float)Math.Cos(b), (float)Math.Cos(a), (float)(Math.Sin(a) * Math.Sin(b)));
        }

        /// <summary>How strong a pushed stick's halo is: as on the photo DualSense (<see cref="PadPhoto.Halo"/>), none inside the dead zone, where the cap does not move.</summary>
        public static float Halo(float x, float y)
        {
            x = Signed(x);
            y = Signed(y);
            return Math.Sqrt(x * x + y * y) < StickDeadZone ? 0f : PadPhoto.Halo(x, y);
        }

        private static float Signed(float v) => float.IsNaN(v) ? 0f : Math.Max(-1f, Math.Min(1f, v));
    }
}
