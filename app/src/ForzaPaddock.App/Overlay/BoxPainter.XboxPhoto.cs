using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Overlay
{
    internal static partial class BoxPainter
    {
        /// <summary>The black photo Xbox look, centred in <paramref name="r"/> at its own aspect ratio; the drawn Xbox when its pictures cannot be read.</summary>
        internal static void PadXboxPhotoBlack(Graphics g, RectangleF r, in PadInputs v, PadColours c) => PadXboxPhoto(g, r, v, c, white: false);

        /// <summary>The white photo Xbox look, centred in <paramref name="r"/> at its own aspect ratio; the drawn Xbox when its pictures cannot be read.</summary>
        internal static void PadXboxPhotoWhite(Graphics g, RectangleF r, in PadInputs v, PadColours c) => PadXboxPhoto(g, r, v, c, white: true);

        private static void PadXboxPhoto(Graphics g, RectangleF r, in PadInputs v, PadColours c, bool white)
        {
            var art = XboxPhotoArt.Get(white);
            if (art == null) PadXbox(g, r, v, c);
            else PadArt.PaintXboxPhoto(g, r, v, c, art);
        }

        /// <summary>
        /// The photo Xbox (the owner, 2026-12-15: "Vamos incluir um realista pro xbox também pode ser no estilo desse
        /// aqui, mudando alguns detalhes. Os gatilhos devem ser preenchidos progressivamente e vamos adicionar também
        /// aquele 'halo' por fora como temos no dualsense"): an Elite Series 2 photo, black or white (Pad/XboxPhotoArt.cs),
        /// with the photo DualSense's behaviour at the places measured on it (Core/Pad/XboxPhoto.cs). The photo hides
        /// the triggers, so each is drawn as the owner's references draw it (padcraft.shop's "Xbox Realistic" and
        /// gamepadviewer.com's Xbox, 2026-12-16: "justamente pra vc ver a implementação dos gatilhos e fazer igual"):
        /// a dark trigger seen from the front standing over its shoulder with gamepadviewer.com's small gap under it
        /// (the owner, the same day: "EXATAMENTE IGUAL a referência que eu mandei do gamepadviewer"), filled from the
        /// bottom in the highlight colour with one level rising across it as far as the trigger is pressed, a brighter
        /// line on the fill's top (<see cref="XboxTab"/>); round each, outside the photo, the pressure arc of the photo
        /// DualSense fills segment by segment (the owner's "halo por fora"). LB and RB
        /// light in their own shape at 70% (on the white photo a light colour darkened, <see cref="XboxPhoto.LightBumperShade"/>);
        /// the d-pad's directions (the middle row and column of the Elite's faceted disc), A, B, X, Y (with their
        /// coloured letters), View, Menu, the middle button (with a Series controller's Share) and the Xbox button
        /// light like the drawn looks' (<see cref="Light"/>), the Xbox button only glowing on both photos (it is black
        /// on both), like the photo DualSense's PS button. The caps are cut from the photo and move and turn as
        /// gamepadviewer.com's (2026-12-16, <see cref="XboxStick"/>), with the photo DualSense's halo, and light whole
        /// when clicked; under them the photo's cap is covered dark, so the game never shows
        /// through and the photo's cap is not seen twice. On the white photo every lit part gets a thin dark edge, so
        /// the white light (the default colour) still shows (the agent's suggestion). The ghost and the empty state
        /// are the photo DualSense's: see-through with a rim and the tag, or dimmed with the caption.
        /// Speed, as the photo DualSense: the photo and its parts are scaled once per size (<see cref="XboxSize"/>),
        /// their lit copies made once per colour, the still part kept (<see cref="DrawKept"/>); a trigger's fill is
        /// made when the pressure or the colour changes; each frame copies pictures at 1:1 and draws what is lit.
        /// </summary>
        private static partial class PadArt
        {
            /// <summary>The triggers' plastic, dark matte grey on both photos so any highlight colour shows on them (on the white one too, the agent's suggestion).</summary>
            private static readonly Color TabTop = Color.FromArgb(0x45, 0x48, 0x4d), TabBottom = Color.FromArgb(0x1c, 0x1e, 0x21);

            /// <summary>One photo's layout in the looks' units (1000 wide) and its parts' outlines in its pixels, made at first use.</summary>
            private sealed class XboxLook
            {
                public XboxLook(XboxPhotoLayout layout)
                {
                    Layout = layout;
                    Unit = layout.Width / W;
                    Shape = BuildXboxPhoto(layout, Unit);
                    LeftTrigger = Beziers(layout.LeftTrigger);
                    RightTrigger = Beziers(layout.RightTrigger);
                    LeftLip = Lip(layout.LeftTrigger);
                    RightLip = Lip(layout.RightTrigger);
                    LeftBumper = Polygon(layout.LeftBumper);
                    RightBumper = Polygon(layout.RightBumper);
                }

                public readonly XboxPhotoLayout Layout;
                /// <summary>The photo's pixels per unit.</summary>
                public readonly float Unit;
                /// <summary>The lit parts (in units) for the drawn looks' sprites, and the bounds, arcs and tag.</summary>
                public readonly Shape Shape;
                /// <summary>In the photo's pixels: the triggers, their outer edges and tops (for the light on them) and the bumpers.</summary>
                public readonly GraphicsPath LeftTrigger, RightTrigger, LeftLip, RightLip, LeftBumper, RightBumper;
            }

            private static XboxLook? _xboxBlack, _xboxWhite;

            private static XboxLook XboxLookFor(XboxPhotoLayout layout) =>
                layout.Light ? _xboxWhite ??= new XboxLook(layout) : _xboxBlack ??= new XboxLook(layout);

            // ---- Painting ----

            public static void PaintXboxPhoto(Graphics g, RectangleF r, in PadInputs v, PadColours c, XboxPhotoArt.Pictures art)
            {
                if (r.Width < 8f || r.Height < 8f) return;
                var look = XboxLookFor(art.Layout);
                var sh = look.Shape;
                var b = sh.Bounds;
                var s = Math.Min(r.Width / b.Width, r.Height / b.Height);
                // On whole pixels, so the kept picture, the parts and the lit sprites line up.
                var ox = (int)Math.Round(r.X + (r.Width - b.Width * s) / 2f - b.X * s);
                var oy = (int)Math.Round(r.Y + (r.Height - b.Height * s) / 2f - b.Y * s);
                var box = Rectangle.FromLTRB((int)Math.Ceiling(r.Left), (int)Math.Ceiling(r.Top), (int)Math.Floor(r.Right), (int)Math.Floor(r.Bottom));
                var area = Rectangle.Intersect(box, Rectangle.FromLTRB((int)Math.Floor(ox + b.Left * s), (int)Math.Floor(oy + b.Top * s),
                                                                       (int)Math.Ceiling(ox + b.Right * s), (int)Math.Ceiling(oy + b.Bottom * s)));
                if (area.Width <= 0 || area.Height <= 0) return;
                var empty = v.Source == PadSource.None;
                var z = XboxSizeFor(look, art, s);
                var smoothing = g.SmoothingMode;
                var interpolation = g.InterpolationMode;
                var offset = g.PixelOffsetMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                var key = string.Concat(new[]
                {
                    sh.Name, "|", s.ToString("R", CultureInfo.InvariantCulture), "|", ox.ToString(CultureInfo.InvariantCulture), ",", oy.ToString(CultureInfo.InvariantCulture),
                    "|", area.Left.ToString(CultureInfo.InvariantCulture), ",", area.Top.ToString(CultureInfo.InvariantCulture),
                    c.Ghost ? "|g" + GhostColour.ToArgb().ToString(CultureInfo.InvariantCulture) : "|-", empty ? "|e|" + c.Caption : "|-",
                    "|z", z.Id.ToString(CultureInfo.InvariantCulture),
                });
                DrawKept(g, "pad-" + sh.Name + (c.Ghost ? "-ghost" : "") + (empty ? "-empty" : ""), area, key, kg => XboxStill(kg, look, z, s, ox, oy, c, empty, area));
                if (!empty) XboxMoving(g, look, z, v, c, s, ox, oy, c.Ghost ? GhostBody : 1f);
                g.SmoothingMode = smoothing;
                g.InterpolationMode = interpolation;
                g.PixelOffsetMode = offset;
            }

            /// <summary>
            /// The kept picture: the arcs' tracks, the triggers, the photo over them and the caps covered dark;
            /// the ghost's see-through, with a rim in its colour and its tag; with no input, the triggers and the photo
            /// (its own caps) dimmed, a faint rim and the caption.
            /// </summary>
            private static void XboxStill(Graphics g, XboxLook look, XboxSize z, float s, int ox, int oy, PadColours c, bool empty, Rectangle area)
            {
                var sh = look.Shape;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if (!c.Ghost && !empty)
                {
                    XboxTracks(g, sh, s, ox, oy);
                    XboxBody(g, look, z, ox, oy, wells: true);
                    return;
                }
                using (var layer = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
                {
                    Bitmap rim;
                    using (var lg = Graphics.FromImage(layer))
                    {
                        lg.SmoothingMode = SmoothingMode.AntiAlias;
                        lg.InterpolationMode = InterpolationMode.NearestNeighbor;
                        lg.TranslateTransform(-area.Left, -area.Top);
                        // The ghost's caps move over its wells; the empty state shows the photo's own caps.
                        XboxBody(lg, look, z, ox, oy, wells: !empty);
                        var reach = Math.Max(1, Math.Min(4, (int)Math.Round(2.5f * s)));
                        rim = Rim(layer, reach, c.Ghost ? Color.FromArgb(170, GhostColour) : Color.FromArgb(70, 255, 255, 255));
                    }
                    using (rim)
                    using (var faded = new ImageAttributes())
                    {
                        var whole = new Rectangle(area.Left, area.Top, area.Width, area.Height);
                        XboxTracks(g, sh, s, ox, oy);
                        faded.SetColorMatrix(empty ? Dimmed : Faded);
                        g.DrawImage(layer, whole, 0, 0, area.Width, area.Height, GraphicsUnit.Pixel, faded);
                        g.DrawImage(rim, whole, 0, 0, area.Width, area.Height, GraphicsUnit.Pixel);
                    }
                }
                if (c.Ghost)
                {
                    var state = g.Save();
                    g.TranslateTransform(ox, oy);
                    g.ScaleTransform(s, s);
                    GhostTag(g, sh, s);
                    g.Restore(state);
                }
                if (empty) Caption(g, sh, s, ox, oy, c.Caption);
            }

            /// <summary>
            /// The triggers, the photo and, when <paramref name="wells"/>, the caps' places covered dark. (Until the gap
            /// under the triggers, 2026-12-16, a trigger's bottom went behind the photo with a shade along its edge.)
            /// </summary>
            private static void XboxBody(Graphics g, XboxLook look, XboxSize z, int ox, int oy, bool wells)
            {
                Draw(g, z.LeftTrigger, ox, oy);
                Draw(g, z.RightTrigger, ox, oy);
                Draw(g, z.Body, ox, oy);
                if (!wells) return;
                Well(g, z.LeftCap, ox, oy);
                Well(g, z.RightCap, ox, oy);
            }

            /// <summary>
            /// Under a cap, the photo's cap covered by the photo DualSense's socket (a radial gradient lit from 30% of
            /// its height, #1c1f23 to #050506), half a pixel wider (no dark ring round the cap at rest): the moved cap
            /// shows a dark well, never the game.
            /// </summary>
            private static void Well(Graphics g, Placed cap, int ox, int oy)
            {
                var rect = RectangleF.Inflate(cap.Box, 0.5f, 0.5f);
                rect.Offset(ox, oy);
                // Pixel centres at +0.5, as the cap was cut (a well filled with the layer's default sat half a pixel
                // right and down of it, and the photo's cap rim showed in a thin light arc at its top left).
                var offset = g.PixelOffsetMode;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(rect);
                    using (var brush = new PathGradientBrush(path)
                    {
                        CenterPoint = new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height * 0.3f),
                        CenterColor = Color.FromArgb(0x1c, 0x1f, 0x23),
                        SurroundColors = new[] { Color.FromArgb(0x05, 0x05, 0x06) },
                    })
                    {
                        brush.InterpolationColors = new ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(0x05, 0x05, 0x06), Color.FromArgb(0x09, 0x0a, 0x0d), Color.FromArgb(0x11, 0x13, 0x16), Color.FromArgb(0x1c, 0x1f, 0x23) },
                            Positions = new[] { 0f, 0.34f, 0.62f, 1f },
                        };
                        g.FillPath(brush, path);
                    }
                }
                g.PixelOffsetMode = offset;
            }

            /// <summary>Both arcs' unlit segments (the photo DualSense's 28% black).</summary>
            private static void XboxTracks(Graphics g, Shape sh, float s, int ox, int oy)
            {
                var state = g.Save();
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(s, s);
                using (var pen = ArcPen(sh, s, PhotoTrack))
                {
                    g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep);
                    g.DrawArc(pen, RightArcBox(sh), 180f - sh.ArcStart, -sh.ArcSweep);
                }
                g.Restore(state);
            }

            /// <summary>RT's arc's box: LT's mirrored about the controller's middle (the photo is not centred to the pixel).</summary>
            private static RectangleF RightArcBox(Shape sh)
            {
                var left = ArcBox(sh);
                left.X = 2f * sh.Tag.X - left.Right;
                return left;
            }

            /// <summary>What moves or lights, over the kept picture.</summary>
            private static void XboxMoving(Graphics g, XboxLook look, XboxSize z, in PadInputs v, PadColours c, float s, int ox, int oy, float fade)
            {
                var sh = look.Shape;
                var buttons = v.HasButtons ? v.Buttons : v.Buttons & PadInputs.MappedButtons;
                var lt = XboxPhoto.Fill(v.LeftTrigger);
                var rt = XboxPhoto.Fill(v.RightTrigger);
                var lit = z.LitIn(c.Highlight);
                var colour = c.Highlight.ToArgb();
                var kept = z.KeptFor(c.Ghost);
                // "Os gatilhos devem ser preenchidos progressivamente": one level rises across each trigger, as in the owner's references.
                XboxTrigger(g, z.LeftTab, kept[4], c.Highlight, lt, ox, oy);
                XboxTrigger(g, z.RightTab, kept[5], c.Highlight, rt, ox, oy);
                if (lt > 0.005f || rt > 0.005f)
                {
                    var state = g.Save();
                    g.TranslateTransform(ox, oy);
                    g.ScaleTransform(s, s);
                    using (var pen = ArcPen(sh, s, c.Highlight))
                    {
                        if (lt > 0.005f) g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep * lt);
                        if (rt > 0.005f) g.DrawArc(pen, RightArcBox(sh), 180f - sh.ArcStart, -sh.ArcSweep * rt);
                    }
                    g.Restore(state);
                }
                if ((buttons & PadButtons.LeftBumper) != 0) Draw(g, lit.LeftBumper, ox, oy);
                if ((buttons & PadButtons.RightBumper) != 0) Draw(g, lit.RightBumper, ox, oy);
                var others = buttons & ~(PadButtons.LeftBumper | PadButtons.RightBumper);
                if (others != PadButtons.None)
                {
                    var state = g.Save();
                    g.TranslateTransform(ox, oy);
                    g.ScaleTransform(s, s);
                    Lights(g, sh, others, c, s);
                    g.Restore(state);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                }
                // The left stick has data unless a ghost was recorded without the steering; the right one only on a controller.
                var left = v.HasSticks;
                var right = v.HasRightStick;
                var light = look.Layout.Light;
                XboxStick(g, z.Look(z.LeftCap, fade, !left), lit.LeftHalo, kept[0], kept[2], c.Highlight, left ? v.LeftX : 0f, left ? v.LeftY : 0f, left,
                          (buttons & PadButtons.LeftStick) != 0, light, ox, oy);
                XboxStick(g, z.Look(z.RightCap, fade, !right), lit.RightHalo, kept[1], kept[3], c.Highlight, right ? v.RightX : 0f, right ? v.RightY : 0f, right,
                          (buttons & PadButtons.RightStick) != 0, light, ox, oy);
            }

            /// <summary>
            /// A cap as gamepadviewer.com moves it (the owner, 2026-12-16: "vê como o gamepadviewer faz os analógicos
            /// pra usar engenharia reversa pra fazer igual"; <see cref="XboxPhoto.Stick"/>): shifted the same share of
            /// its width on both axes, turned toward the push with no perspective (narrowed and leaned: drawn as a
            /// parallelogram), still inside the dead zone; the photo DualSense's halo moves with it. Clicked, the whole
            /// cap lights in the colour, its knurl and dish still showing (gamepadviewer.com shows a light cap; the
            /// colour is the agent's choice), with a thin dark edge on the white photo (<paramref name="light"/>).
            /// Made once per pose (and colour, when clicked) and kept.
            /// </summary>
            private static void XboxStick(Graphics g, Placed cap, Placed halo, Moved keptCap, Moved keptHalo, Color colour, float x, float y, bool known, bool clicked,
                                          bool light, int ox, int oy)
            {
                var pose = known ? XboxPhoto.Stick(x, y) : XboxStickPose.Still;
                var box = cap.Box;
                // To an eighth of a pixel: a finer move would not show, and a held stick keeps its picture.
                var dx = (float)Math.Round(pose.X * box.Width * 8f) / 8f;
                var dy = (float)Math.Round(pose.Y * box.Width * 8f) / 8f;
                if (known)
                {
                    var strength = XboxPhoto.Halo(x, y);
                    if (strength > 0.02f)
                    {
                        var key = ((int)Math.Round(strength * 256f), colour.ToArgb(), 0, 0, 0);
                        if (!keptHalo.Holds(key, halo.Picture))
                            using (var kg = keptHalo.Redraw(key, halo.Picture, halo.X, halo.Y, halo.Picture.Width, halo.Picture.Height))
                                DrawAt(kg, halo.Picture, 0, 0, key.Item1 / 256f);
                        keptHalo.Draw(g, ox + (int)Math.Round(dx), oy + (int)Math.Round(dy));
                    }
                }
                var turn = new CapTurn((int)Math.Round(dx * 8f), (int)Math.Round(dy * 8f), (int)Math.Round(pose.ScaleX * 4096f), (int)Math.Round(pose.ScaleY * 4096f),
                                       (int)Math.Round(pose.Shear * 4096f));
                if (turn.Still && !clicked)
                {
                    Draw(g, cap, ox, oy);
                    return;
                }
                // The pose (scales packed in one slot), and when clicked the colour too: a held click is copied like a held push.
                var held = (turn.Dx, turn.Dy, turn.ScaleX * 8192 + turn.ScaleY, clicked ? colour.ToArgb() : 0, turn.Shear * 2 + (clicked ? 1 : 0));
                if (!keptCap.Holds(held, cap.Picture))
                {
                    var corners = CapCorners(cap, turn, 0, 0, out var bounds);
                    int px = (int)Math.Floor(bounds.Left), py = (int)Math.Floor(bounds.Top);
                    for (var i = 0; i < corners.Length; i++) corners[i] = new PointF(corners[i].X - px, corners[i].Y - py);
                    using (var kg = keptCap.Redraw(held, cap.Picture, px, py, (int)Math.Ceiling(bounds.Right) - px, (int)Math.Ceiling(bounds.Bottom) - py))
                    {
                        var all = new RectangleF(0f, 0f, cap.Picture.Width, cap.Picture.Height);
                        if (!clicked) kg.DrawImage(cap.Picture, corners, all, GraphicsUnit.Pixel);
                        else
                        {
                            using (var lit = LitCap(colour)) kg.DrawImage(cap.Picture, corners, all, GraphicsUnit.Pixel, lit);
                            // On the white photo a lit cap gets the bumpers' thin dark edge, so a white light still shows.
                            if (light) CapEdge(kg, cap, turn, -px, -py);
                        }
                    }
                }
                keptCap.Draw(g, ox, oy);
            }

            /// <summary>A cap's pose as kept: its shift in eighths of a pixel, its scales and lean in 4096ths.</summary>
            private readonly struct CapTurn
            {
                public CapTurn(int dx, int dy, int scaleX, int scaleY, int shear)
                {
                    Dx = dx;
                    Dy = dy;
                    ScaleX = scaleX;
                    ScaleY = scaleY;
                    Shear = shear;
                }

                public readonly int Dx, Dy, ScaleX, ScaleY, Shear;

                public bool Still => Dx == 0 && Dy == 0 && ScaleX == 4096 && ScaleY == 4096 && Shear == 0;

                /// <summary>The pose about the cap's middle (<paramref name="cx"/>, <paramref name="cy"/>), moved by (<paramref name="ox"/>, <paramref name="oy"/>).</summary>
                public Matrix About(float cx, float cy, float ox, float oy) =>
                    new Matrix(ScaleX / 4096f, Shear / 4096f, 0f, ScaleY / 4096f, ox + cx + Dx / 8f, oy + cy + Dy / 8f);
            }

            /// <summary>
            /// Where a cap's picture lands for a pose, about the cap's middle, from (<paramref name="ox"/>,
            /// <paramref name="oy"/>): the top-left, top-right and bottom-left corners (as DrawImage takes them) and the
            /// whole picture's bounds.
            /// </summary>
            private static PointF[] CapCorners(Placed cap, CapTurn turn, int ox, int oy, out RectangleF bounds)
            {
                var cx = cap.Box.X + cap.Box.Width / 2f;
                var cy = cap.Box.Y + cap.Box.Height / 2f;
                var points = new[]
                {
                    new PointF(cap.X - cx, cap.Y - cy), new PointF(cap.X + cap.Picture.Width - cx, cap.Y - cy),
                    new PointF(cap.X - cx, cap.Y + cap.Picture.Height - cy), new PointF(cap.X + cap.Picture.Width - cx, cap.Y + cap.Picture.Height - cy),
                };
                using (var m = turn.About(cx, cy, ox, oy)) m.TransformPoints(points);
                bounds = RectangleF.FromLTRB(Math.Min(points[0].X, points[2].X), Math.Min(points[0].Y, points[1].Y),
                                             Math.Max(points[1].X, points[3].X), Math.Max(points[2].Y, points[3].Y));
                return new[] { points[0], points[1], points[2] };
            }

            /// <summary>A lit cap's thin dark edge on the white photo (as <see cref="BumperLight"/>'s), inside the cap and turned with it.</summary>
            private static void CapEdge(Graphics g, Placed cap, CapTurn turn, int ox, int oy)
            {
                var cx = cap.Box.X + cap.Box.Width / 2f;
                var cy = cap.Box.Y + cap.Box.Height / 2f;
                var smoothing = g.SmoothingMode;
                var state = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var m = turn.About(cx, cy, ox, oy)) g.MultiplyTransform(m);
                using (var pen = new Pen(Color.FromArgb(150, 0, 0, 0), 2f))
                    g.DrawEllipse(pen, RectangleF.Inflate(new RectangleF(-cap.Box.Width / 2f, -cap.Box.Height / 2f, cap.Box.Width, cap.Box.Height), -1f, -1f));
                g.Restore(state);
                g.SmoothingMode = smoothing;
            }

            /// <summary>
            /// A clicked cap's look: each pixel the colour, at <see cref="XboxPhoto.StickClickLit"/> where the photo is
            /// darkest and brighter where it is lighter (its knurl and dish keep showing), its alpha kept.
            /// </summary>
            private static ImageAttributes LitCap(Color colour)
            {
                const float gain = 1.1f;
                var floor = XboxPhoto.StickClickLit;
                float r = colour.R / 255f, gr = colour.G / 255f, b = colour.B / 255f;
                // Each channel: colour × (floor + gain × luma), luma Rec. 709.
                var m = new ColorMatrix(new[]
                {
                    new[] { r * gain * 0.2126f, gr * gain * 0.2126f, b * gain * 0.2126f, 0f, 0f },
                    new[] { r * gain * 0.7152f, gr * gain * 0.7152f, b * gain * 0.7152f, 0f, 0f },
                    new[] { r * gain * 0.0722f, gr * gain * 0.0722f, b * gain * 0.0722f, 0f, 0f },
                    new[] { 0f, 0f, 0f, 1f, 0f },
                    new[] { r * floor, gr * floor, b * floor, 0f, 1f },
                });
                var look = new ImageAttributes();
                look.SetColorMatrix(m);
                return look;
            }

            /// <summary>
            /// A trigger's fill (<see cref="XboxTab.Fill"/>): made in <paramref name="kept"/> when the pressure or the
            /// colour changes, copied at 1:1 while they hold.
            /// </summary>
            private static void XboxTrigger(Graphics g, XboxTab tab, Moved kept, Color colour, float pressure, int ox, int oy)
            {
                if (pressure < 0.005f) return;
                var key = ((int)Math.Round(pressure * 1024f), colour.ToArgb(), 0, 0, 0);
                if (!kept.Holds(key, tab.Source))
                    tab.Fill(kept.Pixels(key, tab.Source, tab.X, tab.Y, tab.Width, tab.Height), colour, key.Item1 / 1024f);
                kept.Draw(g, ox, oy);
            }

            // ---- Pictures at a size ----

            /// <summary>What lights in the highlight colour at a size: the bumpers and the sticks' halos.</summary>
            private sealed class XboxLit : IDisposable
            {
                public XboxLit(Placed leftBumper, Placed rightBumper, Placed leftHalo, Placed rightHalo)
                {
                    LeftBumper = leftBumper;
                    RightBumper = rightBumper;
                    LeftHalo = leftHalo;
                    RightHalo = rightHalo;
                }

                public readonly Placed LeftBumper, RightBumper, LeftHalo, RightHalo;

                public void Dispose()
                {
                    foreach (var p in new[] { LeftBumper, RightBumper, LeftHalo, RightHalo }) p.Dispose();
                }
            }

            /// <summary>
            /// What shows of a trigger over the photo at a size, and its fill: one level rising from the lowest row the
            /// trigger shows clearly to its top (the owner's references, 2026-12-16; the shoulder under it slopes, so
            /// the inner columns start filling a little later, as behind a level rising across the trigger). Kept: the
            /// rows each column shows clearly (at least a quarter; a faint column at the side by any it shows) and the
            /// trigger's alpha less the photo's (none of it covered since the gap under the triggers, 2026-12-16).
            /// </summary>
            private sealed class XboxTab
            {
                public XboxTab(Placed tab, Placed body)
                {
                    X = tab.X;
                    Y = tab.Y;
                    Width = tab.Picture.Width;
                    Height = tab.Picture.Height;
                    _alpha = Uncovered(tab, body);
                    _top = new int[Width];
                    _bottom = new int[Width];
                    _levels = new float[Width];
                    _solid = new int[Width];
                    _row = new byte[Width * 4];
                    for (var x = 0; x < Width; x++)
                    {
                        int clearTop = -1, clearBottom = -1, anyTop = -1, anyBottom = -1;
                        for (var y = 0; y < Height; y++)
                        {
                            var a = _alpha[y * Width + x];
                            if (a == 0) continue;
                            if (anyTop < 0) anyTop = y;
                            anyBottom = y;
                            if (a < 64) continue;
                            if (clearTop < 0) clearTop = y;
                            clearBottom = y;
                        }
                        _top[x] = clearTop >= 0 ? clearTop : anyTop >= 0 ? anyTop : 0;
                        _bottom[x] = clearTop >= 0 ? clearBottom : anyTop >= 0 ? anyBottom : -1;
                        _last = Math.Max(_last, anyBottom);
                        if (_bottom[x] < _top[x]) continue;
                        _from = Math.Min(_from, _top[x]);
                        _to = Math.Max(_to, _bottom[x]);
                    }
                    // The line on the fill's top: two rows at most.
                    Line = Math.Max(1, Math.Min(2, (int)Math.Round(Height / 40f)));
                    Source = tab.Picture;
                }

                public readonly int X, Y, Width, Height;
                /// <summary>The brighter line's thickness on the fill's top, in rows.</summary>
                public readonly int Line;
                /// <summary>The trigger's picture at this size (not owned here): what a kept fill is made from.</summary>
                public readonly Bitmap Source;
                private readonly byte[] _alpha;
                private readonly int[] _top, _bottom;
                // The lowest row anything of the trigger shows in.
                private readonly int _last = -1;
                // The trigger's highest and lowest clearly shown rows: the fill's level runs between them.
                private readonly int _from = int.MaxValue, _to = -1;
                private readonly float[] _levels;
                // Per column, the first row that is all fill (no line, not crossed by the level) at the pressure filled.
                private readonly int[] _solid;
                private readonly byte[] _row;

                /// <summary>
                /// The fill at <paramref name="pressure"/> written into <paramref name="into"/> (the trigger's size): in
                /// each column the rows from the trigger's level down (<see cref="XboxPhoto.Row"/>, the crossed row as
                /// far as it is covered), the colour at 80% and the line the colour a third of the way to white (so it
                /// reads on a full fill too), as strong as the trigger shows.
                /// </summary>
                public void Fill(Bitmap into, Color colour, float pressure)
                {
                    float red = colour.R, green = colour.G, blue = colour.B;
                    float lineR = red + (255f - red) / 3f, lineG = green + (255f - green) / 3f, lineB = blue + (255f - blue) / 3f;
                    // Rows above the level stay clear: only the rows from it down are worked out.
                    var first = Height;
                    var level = _to >= _from ? XboxPhoto.Level(_from, _to + 1, pressure) : float.MaxValue;
                    for (var x = 0; x < Width; x++)
                    {
                        if (_bottom[x] < _top[x] || level == float.MaxValue)
                        {
                            _levels[x] = float.MaxValue;
                            continue;
                        }
                        _levels[x] = level;
                        _solid[x] = level <= _bottom[x] ? (int)Math.Ceiling(level + Line) : int.MaxValue;
                        first = (int)Math.Floor(level);
                    }
                    var data = into.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                    for (var y = 0; y < Height; y++)
                    {
                        Array.Clear(_row, 0, _row.Length);
                        if (y >= first && y <= _last)
                            for (var x = 0; x < Width; x++)
                            {
                                var a = _alpha[y * Width + x];
                                if (a == 0 || _levels[x] == float.MaxValue) continue;
                                float fill = 1f, line = 0f;
                                if (y < _solid[x])
                                {
                                    (fill, line) = XboxPhoto.Row(_levels[x], _bottom[x], Line, y);
                                    if (fill <= 0f) continue;
                                }
                                var seen = a / 255f;
                                var colourShare = seen * XboxPhoto.TriggerLit * (fill - line);
                                var lineShare = seen * line;
                                var i = x * 4;
                                _row[i] = (byte)(blue * colourShare + lineB * lineShare + 0.5f);
                                _row[i + 1] = (byte)(green * colourShare + lineG * lineShare + 0.5f);
                                _row[i + 2] = (byte)(red * colourShare + lineR * lineShare + 0.5f);
                                _row[i + 3] = (byte)((colourShare + lineShare) * 255f + 0.5f);
                            }
                        Marshal.Copy(_row, 0, data.Scan0 + y * data.Stride, _row.Length);
                    }
                    into.UnlockBits(data);
                }
            }

            /// <summary>
            /// One photo and its parts at a size (never per frame), and their lit copies per colour. <see cref="Rough"/>:
            /// made quickly while a box's corner is dragged, made again properly after (as the photo DualSense's).
            /// </summary>
            private sealed class XboxSize : IDisposable
            {
                private static int _made;

                public XboxSize(XboxLook look, XboxPhotoArt.Pictures art, float s, bool rough)
                {
                    _look = look;
                    S = s;
                    Id = ++_made;
                    var k = s / look.Unit;
                    K = k;
                    // Only a shrunk photo is made roughly: enlarging (the white one past 817 px), the simpler filter
                    // was the slower one (70 against 39 ms a size at 1920 × 1080, --preview-pads <folder> xbox).
                    Rough = rough && k < 1f;
                    var layout = look.Layout;
                    Body = Scale(art.BodyFor(k, out var factor), factor, 0f, 0f, k, Rough);
                    LeftCap = CutCap(Body, layout.LeftCap, k);
                    RightCap = CutCap(Body, layout.RightCap, k);
                    LeftTrigger = Tab(look.LeftTrigger, look.LeftLip, k, layout.Width, outerLeft: true);
                    RightTrigger = Tab(look.RightTrigger, look.RightLip, k, layout.Width, outerLeft: false);
                    LeftTab = new XboxTab(LeftTrigger, Body);
                    RightTab = new XboxTab(RightTrigger, Body);
                }

                private readonly XboxLook _look;
                public readonly float S;
                /// <summary>Pixels per photo pixel.</summary>
                public readonly float K;
                public readonly bool Rough;
                /// <summary>Which pictures these are (a kept picture made from them names them).</summary>
                public readonly int Id;
                public readonly Placed Body, LeftCap, RightCap, LeftTrigger, RightTrigger;
                /// <summary>What shows of each trigger over the photo and how it fills.</summary>
                public readonly XboxTab LeftTab, RightTab;
                public long Used;
                /// <summary>The photo these pictures are of.</summary>
                public XboxLook For => _look;
                private readonly Dictionary<int, XboxLit> _lit = new Dictionary<int, XboxLit>();
                private readonly Dictionary<(Bitmap, int), Placed> _looks = new Dictionary<(Bitmap, int), Placed>();
                // The player's box's moving parts and the ghost's: the caps, their halos, then LT's and RT's fills.
                private readonly Moved[] _player = { new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved() };
                private readonly Moved[] _ghost = { new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved() };

                public Moved[] KeptFor(bool ghost) => ghost ? _ghost : _player;

                /// <summary>A cap see-through by the ghost's fade and darkened with no data, made once (<see cref="LookOf"/>).</summary>
                public Placed Look(Placed part, float fade, bool dim) => LookOf(_looks, part, fade, dim);

                /// <summary>The lit copies in a colour (the last few colours kept).</summary>
                public XboxLit LitIn(Color colour)
                {
                    var key = colour.ToArgb();
                    if (_lit.TryGetValue(key, out var lit)) return lit;
                    if (_lit.Count >= 4)
                    {
                        foreach (var old in _lit.Values) old.Dispose();
                        _lit.Clear();
                    }
                    var light = _look.Layout.Light;
                    lit = new XboxLit(BumperLight(_look.LeftBumper, Body, colour, K, light), BumperLight(_look.RightBumper, Body, colour, K, light),
                                      HaloRing(LeftCap.Box, colour), HaloRing(RightCap.Box, colour));
                    _lit[key] = lit;
                    return lit;
                }

                public void Dispose()
                {
                    foreach (var p in new[] { Body, LeftCap, RightCap, LeftTrigger, RightTrigger }) p.Dispose();
                    foreach (var look in _looks.Values) look.Dispose();
                    _looks.Clear();
                    foreach (var m in _player) m.Dispose();
                    foreach (var m in _ghost) m.Dispose();
                    foreach (var lit in _lit.Values) lit.Dispose();
                    _lit.Clear();
                }
            }

            private static readonly List<XboxSize> XboxSizes = new List<XboxSize>();

            private static long _xboxClock;

            // Whether a rough size (made while a corner was dragged) is kept.
            private static bool _xboxRough;

            /// <summary>
            /// The pictures of <paramref name="look"/> at scale <paramref name="s"/>: made once per size (the player's
            /// box and the ghost's, on the screen and in OBS, and the tab's example), roughly while a corner is
            /// dragged and properly once it is let go, like the photo DualSense's (<see cref="SizeFor"/>).
            /// </summary>
            private static XboxSize XboxSizeFor(XboxLook look, XboxPhotoArt.Pictures art, float s)
            {
                if (_xboxRough && !Resizing)
                {
                    for (var i = XboxSizes.Count - 1; i >= 0; i--)
                        if (XboxSizes[i].Rough)
                        {
                            XboxSizes[i].Dispose();
                            XboxSizes.RemoveAt(i);
                        }
                    _xboxRough = false;
                }
                foreach (var size in XboxSizes)
                    if (size.S == s && ReferenceEquals(size.For, look))
                    {
                        size.Used = ++_xboxClock;
                        return size;
                    }
                if (XboxSizes.Count >= MaxSizes)
                {
                    var oldest = XboxSizes[0];
                    foreach (var size in XboxSizes)
                        if (size.Used < oldest.Used) oldest = size;
                    XboxSizes.Remove(oldest);
                    oldest.Dispose();
                }
                var made = new XboxSize(look, art, s, Resizing) { Used = ++_xboxClock };
                _xboxRough |= made.Rough;
                XboxSizes.Add(made);
                return made;
            }

            /// <summary>
            /// A cap cut from the scaled photo: its pixels inside the circle (a soft edge of a pixel), on the photo's
            /// pixel grid, its box the circle's.
            /// </summary>
            private static Placed CutCap(Placed body, PhotoCircle cap, float k)
            {
                float cx = cap.X * k, cy = cap.Y * k, r = cap.Radius * k;
                var left = (int)Math.Floor(cx - r - 1f);
                var top = (int)Math.Floor(cy - r - 1f);
                var w = (int)Math.Ceiling(cx + r + 1f) - left;
                var h = (int)Math.Ceiling(cy + r + 1f) - top;
                var picture = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
                var both = Rectangle.Intersect(new Rectangle(left, top, w, h), new Rectangle(body.X, body.Y, body.Picture.Width, body.Picture.Height));
                if (both.Width > 0 && both.Height > 0)
                {
                    var from = body.Picture.LockBits(new Rectangle(both.X - body.X, both.Y - body.Y, both.Width, both.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    var to = picture.LockBits(new Rectangle(both.X - left, both.Y - top, both.Width, both.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                    var row = new byte[both.Width * 4];
                    for (var y = 0; y < both.Height; y++)
                    {
                        Marshal.Copy(from.Scan0 + y * from.Stride, row, 0, row.Length);
                        var py = both.Y + y + 0.5f - cy;
                        for (var x = 0; x < both.Width; x++)
                        {
                            var px = both.X + x + 0.5f - cx;
                            var cover = Math.Max(0f, Math.Min(1f, r + 0.5f - (float)Math.Sqrt(px * px + py * py)));
                            if (cover >= 1f) continue;
                            for (var i = 0; i < 4; i++) row[x * 4 + i] = (byte)(row[x * 4 + i] * cover + 0.5f);
                        }
                        Marshal.Copy(row, 0, to.Scan0 + y * to.Stride, row.Length);
                    }
                    body.Picture.UnlockBits(from);
                    picture.UnlockBits(to);
                }
                return new Placed(picture, left, top, new RectangleF(cx - r, cy - r, 2f * r, 2f * r));
            }

            /// <summary>
            /// A trigger at a size, matte plastic like the owner's references' (2026-12-16): dark grey lit from the top,
            /// a little lighter toward its outer edge and darker toward its inner one (<paramref name="outerLeft"/>: the
            /// left trigger's outer edge is its left), a soft light inside its outer edge and top, and a dark outline
            /// (in the photo's pixels <paramref name="tab"/>, the light along <paramref name="lip"/>).
            /// </summary>
            private static Placed Tab(GraphicsPath tab, GraphicsPath lip, float k, int photoWidth, bool outerLeft)
            {
                var bounds = tab.GetBounds();
                var box = new RectangleF(bounds.X * k, bounds.Y * k, bounds.Width * k, bounds.Height * k);
                var left = (int)Math.Floor(box.Left) - 1;
                var top = (int)Math.Floor(box.Top) - 1;
                var picture = new Bitmap(Math.Max(1, (int)Math.Ceiling(box.Right) + 1 - left), Math.Max(1, (int)Math.Ceiling(box.Bottom) + 1 - top), PixelFormat.Format32bppPArgb);
                // Line widths: in the photo's pixels, at least a pixel on the screen.
                var px = photoWidth / 1000f;
                using (var g = Graphics.FromImage(picture))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    // On the photo's pixel grid (pixel i covers i..i+1, as the scaled photo is drawn): drawn with the
                    // default, the trigger sat half a pixel right and down of it and the gap under it lost a pixel.
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.TranslateTransform(-left, -top);
                    g.ScaleTransform(k, k);
                    using (var brush = new LinearGradientBrush(new PointF(0f, bounds.Top - 1f), new PointF(0f, bounds.Bottom + 1f), TabTop, TabBottom))
                        g.FillPath(brush, tab);
                    // Its roundness: lighter toward the outer edge, darker toward the inner one.
                    var outer = Color.FromArgb(30, 255, 255, 255);
                    var inner = Color.FromArgb(80, 0, 0, 0);
                    var clear = Color.FromArgb(0, 0, 0, 0);
                    using (var side = new LinearGradientBrush(new PointF(bounds.Left - 1f, 0f), new PointF(bounds.Right + 1f, 0f), outer, inner))
                    {
                        side.InterpolationColors = new ColorBlend
                        {
                            Colors = outerLeft ? new[] { outer, clear, clear, inner } : new[] { inner, clear, clear, outer },
                            Positions = outerLeft ? new[] { 0f, 0.45f, 0.75f, 1f } : new[] { 0f, 0.25f, 0.55f, 1f },
                        };
                        g.FillPath(side, tab);
                    }
                    // The light inside its outer edge and top, and the dark outline all round: each edge drawn twice as
                    // wide, only its inside kept (the outline stays within the shape, so the gap under it keeps its width).
                    var state = g.Save();
                    g.SetClip(tab);
                    using (var light = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(5f * px, 2f / k)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawPath(light, lip);
                    using (var rim = new Pen(Color.FromArgb(150, 0, 0, 0), 2f * Math.Max(1.4f * px, 1f / k)) { LineJoin = LineJoin.Round })
                        g.DrawPath(rim, tab);
                    g.Restore(state);
                }
                return new Placed(picture, left, top, box);
            }

            /// <summary>The alpha a part drawn behind the photo shows: its own less the photo's there (row by row, w × h).</summary>
            private static byte[] Uncovered(Placed part, Placed body)
            {
                var picture = part.Picture;
                int w = picture.Width, h = picture.Height;
                var alpha = new byte[w * h];
                var from = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var cover = body.Picture.LockBits(new Rectangle(0, 0, body.Picture.Width, body.Picture.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                var under = new byte[body.Picture.Width * 4];
                for (var y = 0; y < h; y++)
                {
                    Marshal.Copy(from.Scan0 + y * from.Stride, row, 0, row.Length);
                    var by = part.Y + y - body.Y;
                    var covered = by >= 0 && by < body.Picture.Height;
                    if (covered) Marshal.Copy(cover.Scan0 + by * cover.Stride, under, 0, under.Length);
                    for (var x = 0; x < w; x++)
                    {
                        int a = row[x * 4 + 3];
                        if (covered)
                        {
                            var bx = part.X + x - body.X;
                            if (bx >= 0 && bx < body.Picture.Width) a = a * (255 - under[bx * 4 + 3]) / 255;
                        }
                        alpha[y * w + x] = (byte)a;
                    }
                }
                picture.UnlockBits(from);
                body.Picture.UnlockBits(cover);
                return alpha;
            }

            /// <summary>
            /// A bumper's lit copy: its outline filled with the colour at 70%, kept only where the photo is (its own edge
            /// cuts the outline's top). On the white photo (<paramref name="light"/>) the bumper is white plastic: a
            /// light colour is darkened (<see cref="XboxPhoto.LightBumperShade"/>, white turns a mid grey) and the
            /// outline gets a thin dark edge, so the press shows in any colour.
            /// </summary>
            private static Placed BumperLight(GraphicsPath bumper, Placed body, Color colour, float k, bool light)
            {
                var bounds = bumper.GetBounds();
                var left = (int)Math.Floor(bounds.Left * k) - 2;
                var top = (int)Math.Floor(bounds.Top * k) - 2;
                int w = Math.Max(1, (int)Math.Ceiling(bounds.Right * k) + 2 - left), h = Math.Max(1, (int)Math.Ceiling(bounds.Bottom * k) + 2 - top);
                var picture = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                if (light)
                {
                    var shade = XboxPhoto.LightBumperShade(colour.R, colour.G, colour.B);
                    colour = Color.FromArgb((int)(colour.R * shade + 0.5f), (int)(colour.G * shade + 0.5f), (int)(colour.B * shade + 0.5f));
                }
                using (var g = Graphics.FromImage(picture))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TranslateTransform(-left, -top);
                    g.ScaleTransform(k, k);
                    using (var b = new SolidBrush(Color.FromArgb(Alpha(XboxPhoto.BumperLit), colour))) g.FillPath(b, bumper);
                    if (light)
                        using (var pen = new Pen(Color.FromArgb(150, 0, 0, 0), 2f / k) { LineJoin = LineJoin.Round })
                            g.DrawPath(pen, bumper);
                }
                // Kept where the photo is.
                var data = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                var cover = body.Picture.LockBits(new Rectangle(0, 0, body.Picture.Width, body.Picture.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                var under = new byte[body.Picture.Width * 4];
                for (var y = 0; y < h; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    var by = top + y - body.Y;
                    var inside = by >= 0 && by < body.Picture.Height;
                    if (inside) Marshal.Copy(cover.Scan0 + by * cover.Stride, under, 0, under.Length);
                    for (var x = 0; x < w; x++)
                    {
                        var bx = left + x - body.X;
                        var a = inside && bx >= 0 && bx < body.Picture.Width ? under[bx * 4 + 3] : 0;
                        if (a == 255) continue;
                        for (var i = 0; i < 4; i++) row[x * 4 + i] = (byte)(row[x * 4 + i] * a / 255);
                    }
                    Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
                }
                picture.UnlockBits(data);
                body.Picture.UnlockBits(cover);
                return new Placed(picture, left, top, new RectangleF(bounds.X * k, bounds.Y * k, bounds.Width * k, bounds.Height * k));
            }

            // ---- The layout ----

            /// <summary>
            /// A photo Xbox's lit parts in units, at the places measured on its picture: the d-pad's four directions
            /// (its disc's middle row and column out to its rim), A, B, X and Y with their letters, View, Menu, the
            /// middle button as Share, the Xbox button (it glows); the arcs, the ghost tag over the top plate, and the
            /// bounds from the arcs' top to the picture's bottom.
            /// </summary>
            private static Shape BuildXboxPhoto(XboxPhotoLayout layout, float unit)
            {
                var sh = new Shape { Name = layout.Name + "-photo", IsXbox = true, Photo = true, LightBody = layout.Light };
                sh.BodyBox = new RectangleF(0f, 0f, W, layout.Height / unit);
                PointF At(float x, float y) => new PointF(x / unit, y / unit);
                var arc = layout.LeftArc;
                sh.ArcCentre = At(arc.CentreX, arc.CentreY);
                sh.ArcRadius = arc.Radius / unit;
                sh.ArcWidth = arc.Thickness / unit;
                sh.ArcStart = arc.Start;
                sh.ArcSweep = arc.Sweep;
                // The d-pad: up, right, down, left, each the up arm turned about the disc's middle.
                var dpad = At(layout.Dpad.X, layout.Dpad.Y);
                var radius = (layout.Dpad.Radius - 2f) / unit;
                var half = layout.DpadArm / unit;
                var theta = (float)(Math.Asin(Math.Min(1.0, half / radius)) * 180.0 / Math.PI);
                var reach = (float)Math.Sqrt(radius * radius - half * half);
                for (var i = 0; i < 4; i++)
                {
                    var arm = new GraphicsPath();
                    arm.AddLine(dpad.X - half, dpad.Y - half, dpad.X - half, dpad.Y - reach);
                    arm.AddArc(dpad.X - radius, dpad.Y - radius, radius * 2f, radius * 2f, 270f - theta, 2f * theta);
                    arm.AddLine(dpad.X + half, dpad.Y - reach, dpad.X + half, dpad.Y - half);
                    arm.CloseFigure();
                    using (var turn = new Matrix())
                    {
                        turn.RotateAt(90f * i, dpad);
                        arm.Transform(turn);
                    }
                    sh.Arms[i] = arm;
                }
                // South (A), East (B), West (X), North (Y), with the usual letter colours.
                var discs = new[] { layout.A, layout.B, layout.X, layout.Y };
                var letters = new[] { "A", "B", "X", "Y" };
                sh.SymbolColours = new[] { LetterA, LetterB, LetterX, LetterY };
                for (var i = 0; i < 4; i++)
                {
                    sh.Face[i] = At(discs[i].X, discs[i].Y);
                    sh.FaceDiscs[i] = Disc(sh.Face[i], discs[i].Radius / unit);
                    sh.Symbols[i] = Letter(letters[i], sh.Face[i], discs[i].Radius / unit * 1.05f);
                }
                sh.FaceRadius = layout.A.Radius / unit;
                sh.View = Disc(At(layout.View.X, layout.View.Y), layout.View.Radius / unit);
                sh.Menu = Disc(At(layout.Menu.X, layout.Menu.Y), layout.Menu.Radius / unit);
                sh.Share = Pill(layout.Share.X / unit, layout.Share.Y / unit, layout.Share.Width / unit, layout.Share.Height / unit, 0f);
                sh.Guide = Disc(At(layout.Guide.X, layout.Guide.Y), layout.Guide.Radius / unit);
                sh.Touchpad = null;
                // Over the top plate, between the arcs; its x is the controller's middle (RT's arc mirrors about it).
                sh.Tag = new PointF(layout.Axis / unit, -30f);
                sh.Bounds = RectangleF.FromLTRB(0f, (float)Math.Floor(layout.Top / unit) - 2f, W, sh.BodyBox.Bottom);
                return sh;
            }

            /// <summary>A run of cubic beziers (a start point and three per curve), closed.</summary>
            private static GraphicsPath Beziers(IReadOnlyList<(float X, float Y)> points)
            {
                var path = new GraphicsPath();
                var p = new PointF[points.Count];
                for (var i = 0; i < p.Length; i++) p[i] = new PointF(points[i].X, points[i].Y);
                path.AddBeziers(p);
                path.CloseFigure();
                return path;
            }

            /// <summary>A trigger's outer edge and top: its first three curves (from the outer bottom, up and over to the top's inner corner).</summary>
            private static GraphicsPath Lip(IReadOnlyList<(float X, float Y)> points)
            {
                var path = new GraphicsPath();
                var p = new PointF[10];
                for (var i = 0; i < 10; i++) p[i] = new PointF(points[i].X, points[i].Y);
                path.AddBeziers(p);
                return path;
            }

            private static GraphicsPath Polygon(IReadOnlyList<(float X, float Y)> points)
            {
                var path = new GraphicsPath();
                var p = new PointF[points.Count];
                for (var i = 0; i < p.Length; i++) p[i] = new PointF(points[i].X, points[i].Y);
                path.AddPolygon(p);
                return path;
            }
        }
    }
}
