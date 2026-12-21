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
        /// <summary>
        /// The photo DualSense look, centred in <paramref name="r"/> (the whole box, origin 0,0) at its own aspect
        /// ratio; the drawn DualSense when its pictures cannot be read.
        /// </summary>
        internal static void PadDualSensePhoto(Graphics g, RectangleF r, in PadInputs v, PadColours c)
        {
            var art = PadPhotoArt.Get();
            if (art == null) PadDualSense(g, r, v, c);
            else PadArt.PaintPhoto(g, r, v, c, art);
        }

        /// <summary>
        /// The photo DualSense (the owner, 2026-12-12: "Pq não usar a foto do meu html?"; the pictures are his own,
        /// made by him for that overlay, Pad/PadPhotoArt.cs): his HTML overlay's behaviour on his photo, at his
        /// calibration (Core/Pad/PadPhoto.cs). The triggers tilt back about their bottom edge (rotateX drawn as a
        /// squash between the edges it gives) over a black copy of themselves, and light from the top in the
        /// highlight colour; the pressure arcs fill segment by segment; the bumpers go down 3% and light in their own
        /// shape; the touchpad, Create, Options, d-pad, face buttons (with their symbols) and the PS button light
        /// at his places in the chosen colours and glow (the drawn looks' sprites, <see cref="Light"/>); the caps
        /// move, narrow toward the push and get a halo, and a click rings them. The HTML's "screen" blend is an
        /// alpha blend here (the same over the dark parts everything lights on). The HTML's drop-shadow on the lit
        /// trigger and bumper is not drawn: it is cut away by the same mask that gives them their shape (CSS applies
        /// the filter before the mask), so in a browser and in OBS it never shows (checked 2026-12-12: the page
        /// renders the same with and without it). With no input, as the HTML's disconnected state: a copy of the
        /// photo dimmed (brightness 0.28, saturation 0.6) over everything, the sockets and the caps showing through
        /// its see-through wells as they are; a faint rim and the caption.
        /// Speed: the pictures are scaled once per size (<see cref="PhotoSize"/>, from the smallest copy of the
        /// photo still big enough, and roughly while a box's corner is dragged, <see cref="BoxPainter.Resizing"/>),
        /// their lit copies made once per colour, and the still part kept (<see cref="DrawKept"/>); each frame
        /// copies pictures at 1:1 and draws what is lit. A pressed trigger, a pushed cap and a halo are stretched
        /// only when their input changes (<see cref="Moved"/>): a held pedal or stick costs a copy.
        /// </summary>
        private static partial class PadArt
        {
            /// <summary>The photo's pixels per unit (the looks are laid out on a 1000-wide controller).</summary>
            private const float PhotoUnit = PadPhoto.Width / W;

            /// <summary>Under the HTML's socket, the rest of the photo's see-through well (the agent's suggestion: the
            /// HTML lets the game show through it when the cap moves).</summary>
            private static readonly Color WellFloor = Color.FromArgb(0x05, 0x05, 0x06);

            /// <summary>The HTML's arc track: rgba(0, 0, 0, 0.28).</summary>
            private static readonly Color PhotoTrack = Color.FromArgb(71, 0, 0, 0);

            /// <summary>The HTML's brightness(0): the trigger's black copy that stays where it was.</summary>
            private static readonly ColorMatrix Black = new ColorMatrix(new[]
            {
                new[] { 0f, 0f, 0f, 0f, 0f },
                new[] { 0f, 0f, 0f, 0f, 0f },
                new[] { 0f, 0f, 0f, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 0f, 1f },
            });

            private static Shape? _photo;

            /// <summary>The photo look's lit parts and arcs, in units, from the HTML's calibration (made at first use).</summary>
            private static Shape Photo => _photo ??= BuildPhoto();

            // ---- Painting ----

            public static void PaintPhoto(Graphics g, RectangleF r, in PadInputs v, PadColours c, PadPhotoArt.Pictures art)
            {
                if (r.Width < 8f || r.Height < 8f) return;
                var sh = Photo;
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
                var z = SizeFor(art, s);
                var smoothing = g.SmoothingMode;
                var interpolation = g.InterpolationMode;
                var offset = g.PixelOffsetMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                // The size's pictures too: a rough size made while a corner was dragged is made again properly after.
                var key = string.Concat(new[]
                {
                    sh.Name, "|", s.ToString("R", CultureInfo.InvariantCulture), "|", ox.ToString(CultureInfo.InvariantCulture), ",", oy.ToString(CultureInfo.InvariantCulture),
                    "|", area.Left.ToString(CultureInfo.InvariantCulture), ",", area.Top.ToString(CultureInfo.InvariantCulture),
                    c.Ghost ? "|g" + GhostColour.ToArgb().ToString(CultureInfo.InvariantCulture) : "|-", empty ? "|e|" + c.Caption : "|-",
                    "|z", z.Id.ToString(CultureInfo.InvariantCulture),
                });
                DrawKept(g, "pad-photo" + (c.Ghost ? "-ghost" : "") + (empty ? "-empty" : ""), area, key, kg => PhotoStill(kg, sh, z, s, ox, oy, c, empty, area));
                if (!empty) PhotoMoving(g, sh, z, v, c, s, ox, oy, rest: false, c.Ghost ? GhostBody : 1f);
                g.SmoothingMode = smoothing;
                g.InterpolationMode = interpolation;
                g.PixelOffsetMode = offset;
            }

            /// <summary>
            /// The kept picture: the photo with the triggers' black copies, the arcs' tracks and the sockets; the
            /// ghost's see-through with a rim in its colour and its tag, with holes where its triggers and bumpers
            /// sit (they come whole each frame, see-through once); with no input, the HTML's disconnected state
            /// (the sockets and the caps at rest, the photo dimmed over them), a faint rim and the caption.
            /// </summary>
            private static void PhotoStill(Graphics g, Shape sh, PhotoSize z, float s, int ox, int oy, PadColours c, bool empty, Rectangle area)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if (!c.Ghost && !empty)
                {
                    PhotoBody(g, z, ox, oy, blackCopies: true);
                    PhotoTracks(g, sh, s, ox, oy);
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
                        // The ghost's triggers bring their black copies with them.
                        PhotoBody(lg, z, ox, oy, blackCopies: empty);
                        if (empty) PhotoMoving(lg, sh, z, PadInputs.Nothing, c, s, ox, oy, rest: true, 1f);
                        // The rim goes round the controller, not round the arcs' segments: made before they are drawn.
                        var reach = Math.Max(1, Math.Min(4, (int)Math.Round(2.5f * s)));
                        rim = Rim(layer, reach, c.Ghost ? Color.FromArgb(170, GhostColour) : Color.FromArgb(70, 255, 255, 255));
                        if (!empty)
                        {
                            // Where the ghost's triggers and bumpers go, so that each pixel is see-through once, not
                            // the photo's at 80% and the part's at 80% again over it (2026-12-12, the review).
                            foreach (var part in new[] { z.L2, z.R2, z.L1, z.R1 })
                                Cut(layer, area.Left, area.Top, part.Picture, ox + part.X, oy + part.Y, GhostBody);
                            PhotoTracks(lg, sh, s, ox, oy);
                        }
                    }
                    using (rim)
                    using (var look = new ImageAttributes())
                    {
                        var whole = new Rectangle(area.Left, area.Top, area.Width, area.Height);
                        if (empty)
                        {
                            // The HTML's disconnected state: a dimmed copy of the photo lies over everything (z-index
                            // 20), so the sockets and the caps, under it, show as they are through its see-through
                            // wells, and the arcs' tracks under it outside the photo (2026-12-12, the review).
                            PhotoSockets(g, z, ox, oy);
                            Draw(g, z.LeftCap, ox, oy);
                            Draw(g, z.RightCap, ox, oy);
                            PhotoTracks(g, sh, s, ox, oy);
                            look.SetColorMatrix(Dimmed);
                            Draw(g, z.Body, ox, oy, look);
                        }
                        else
                        {
                            look.SetColorMatrix(Faded);
                            g.DrawImage(layer, whole, 0, 0, area.Width, area.Height, GraphicsUnit.Pixel, look);
                        }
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
            /// The photo, the triggers' black copies when <paramref name="blackCopies"/> (the HTML's brightness(0)
            /// under each trigger) and the sticks' sockets.
            /// </summary>
            private static void PhotoBody(Graphics g, PhotoSize z, int ox, int oy, bool blackCopies)
            {
                Draw(g, z.Body, ox, oy);
                if (blackCopies)
                    using (var black = new ImageAttributes())
                    {
                        black.SetColorMatrix(Black);
                        Draw(g, z.L2, ox, oy, black);
                        Draw(g, z.R2, ox, oy, black);
                    }
                PhotoSockets(g, z, ox, oy);
            }

            private static void PhotoSockets(Graphics g, PhotoSize z, int ox, int oy)
            {
                Socket(g, z, PadPhoto.LeftSocket, PadPhoto.LeftWell, ox, oy);
                Socket(g, z, PadPhoto.RightSocket, PadPhoto.RightWell, ox, oy);
            }

            /// <summary>
            /// A stick's socket: the photo's well filled dark, then the HTML's socket, a radial gradient lit from 30%
            /// of its height (#1c1f23, #111316, #090a0d, #050506).
            /// </summary>
            private static void Socket(Graphics g, PhotoSize z, PhotoBox socket, (float X, float Y, float RadiusX, float RadiusY) well, int ox, int oy)
            {
                var k = z.S / PhotoUnit;
                using (var floor = new SolidBrush(WellFloor))
                    g.FillEllipse(floor, ox + (well.X - well.RadiusX) * k - 1f, oy + (well.Y - well.RadiusY) * k - 1f, well.RadiusX * 2f * k + 2f, well.RadiusY * 2f * k + 2f);
                var rect = new RectangleF(ox + socket.X * k, oy + socket.Y * k, socket.W * k, socket.H * k);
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
            }

            /// <summary>The arcs' unlit segments (the HTML's 28% black), both sides.</summary>
            private static void PhotoTracks(Graphics g, Shape sh, float s, int ox, int oy)
            {
                var state = g.Save();
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(s, s);
                using (var pen = ArcPen(sh, s, PhotoTrack))
                {
                    g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep);
                    g.MultiplyTransform(Mirror);
                    g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep);
                }
                g.Restore(state);
            }

            /// <summary>What moves or lights, over the kept picture (all at rest for the empty state's picture).</summary>
            private static void PhotoMoving(Graphics g, Shape sh, PhotoSize z, in PadInputs v, PadColours c, float s, int ox, int oy, bool rest, float fade)
            {
                var buttons = rest ? PadButtons.None : v.HasButtons ? v.Buttons : v.Buttons & PadInputs.MappedButtons;
                var lt = rest ? 0f : Unit(v.LeftTrigger);
                var rt = rest ? 0f : Unit(v.RightTrigger);
                var lit = rest ? null : z.LitIn(c.Highlight);
                var colour = c.Highlight.ToArgb();
                // The player's box and the ghost's keep their moving parts apart: side by side at one size they differ.
                var kept = z.KeptFor(c.Ghost);
                var ghost = fade < 0.999f;
                // The ghost's parts come see-through from copies made once (no colour matrix at every frame); its
                // triggers and bumpers fill the holes left for them in its picture.
                if (ghost)
                {
                    GhostTrigger(g, z.L2, z.L1, lit?.L2, kept[0], colour, lt, fade, ox, oy);
                    GhostTrigger(g, z.R2, z.R1, lit?.R2, kept[1], colour, rt, fade, ox, oy);
                }
                else
                {
                    PhotoTrigger(g, z.L2, lit?.L2, kept[0], colour, lt, ox, oy);
                    PhotoTrigger(g, z.R2, lit?.R2, kept[1], colour, rt, ox, oy);
                }
                if (lt > 0.005f || rt > 0.005f)
                {
                    var state = g.Save();
                    g.TranslateTransform(ox, oy);
                    g.ScaleTransform(s, s);
                    using (var pen = ArcPen(sh, s, c.Highlight))
                    {
                        if (lt > 0.005f) g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep * lt);
                        g.MultiplyTransform(Mirror);
                        if (rt > 0.005f) g.DrawArc(pen, ArcBox(sh), sh.ArcStart, sh.ArcSweep * rt);
                    }
                    g.Restore(state);
                }
                // A pressed bumper goes down 3% of its height, whole pixels so it stays sharp.
                var press = Math.Max(1, (int)Math.Round(PadPhoto.BumperPress * z.L1.Box.Height));
                if (ghost)
                {
                    GhostBumper(g, z, z.L1, lit?.L1, kept[6], colour, (buttons & PadButtons.LeftBumper) != 0, press, fade, ox, oy);
                    GhostBumper(g, z, z.R1, lit?.R1, kept[7], colour, (buttons & PadButtons.RightBumper) != 0, press, fade, ox, oy);
                }
                else
                {
                    PhotoBumper(g, z.L1, lit?.L1, (buttons & PadButtons.LeftBumper) != 0, press, ox, oy);
                    PhotoBumper(g, z.R1, lit?.R1, (buttons & PadButtons.RightBumper) != 0, press, ox, oy);
                }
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
                var left = rest || v.HasSticks;
                var right = rest || v.HasRightStick;
                // The HTML's 3 CSS px click ring, in pixels at this size.
                var ring = PadPhoto.ClickRingCss * PadPhoto.CssPixel * s / PhotoUnit;
                PhotoStick(g, z.Look(z.LeftCap, fade, !left), lit?.LeftHalo, kept[2], kept[4], colour, left ? v.LeftX : 0f, left ? v.LeftY : 0f, left,
                           (buttons & PadButtons.LeftStick) != 0, ox, oy, ring);
                PhotoStick(g, z.Look(z.RightCap, fade, !right), lit?.RightHalo, kept[3], kept[5], colour, right ? v.RightX : 0f, right ? v.RightY : 0f, right,
                           (buttons & PadButtons.RightStick) != 0, ox, oy, ring);
            }

            /// <summary>
            /// A trigger: at rest its picture at 1:1; pressed, squashed between the edges the HTML's tilt gives
            /// (<see cref="PadPhoto.Tilt"/>), with its lit copy over it as strong as 80% of the pressure. Made in
            /// <paramref name="kept"/> when the pressure changes, copied at 1:1 while it holds.
            /// </summary>
            private static void PhotoTrigger(Graphics g, Placed part, Placed? lit, Moved kept, int colour, float pressure, int ox, int oy)
            {
                if (pressure < 0.005f || lit == null)
                {
                    Draw(g, part, ox, oy);
                    return;
                }
                // Held while the pressure and the colour stay, and the picture too (another size's is another).
                var key = ((int)Math.Round(pressure * 1024f), colour, 0, 0, 0);
                if (!kept.Holds(key, part.Picture))
                {
                    var p = key.Item1 / 1024f;
                    var (top, height) = Tilted(part, p);
                    var y = (int)Math.Floor(top);
                    using (var kg = kept.Redraw(key, part.Picture, part.X, y, part.Picture.Width, (int)Math.Ceiling(top + height) - y))
                    {
                        var dest = new RectangleF(0f, top - y, part.Picture.Width, height);
                        Stretched(kg, part.Picture, dest, 1f);
                        Stretched(kg, lit.Picture, dest, PadPhoto.TriggerLit * p);
                    }
                }
                kept.Draw(g, ox, oy);
            }

            /// <summary>
            /// Where a trigger pressed by <paramref name="pressure"/> is drawn, in pixels from the controller's
            /// origin: its picture's top row and height, squashed between the edges the HTML's tilt gives
            /// (<see cref="PadPhoto.Tilt"/>). Every row moves with the trigger: the box's top lands at Top, its bottom at Bottom.
            /// </summary>
            private static (float Top, float Height) Tilted(Placed part, float pressure)
            {
                var tilt = PadPhoto.Tilt(pressure);
                var box = part.Box;
                var span = tilt.Bottom - tilt.Top;
                return (box.Top + tilt.Top * box.Height + (part.Y - box.Top) * span, part.Picture.Height * span);
            }

            /// <summary>
            /// The ghost's trigger, made whole and then see-through once by <paramref name="fade"/>: its black copy
            /// at rest and the trigger over it (at rest, or tilted), as in the player's box; its light whole on top;
            /// and none of it where the bumper at rest lies over it, which the bumper fills (<see cref="Cut"/>). The
            /// ghost's picture has a hole where it goes. Made in <paramref name="kept"/> when the pressure or the
            /// colour changes, copied at 1:1 while they hold.
            /// </summary>
            private static void GhostTrigger(Graphics g, Placed part, Placed bumper, Placed? lit, Moved kept, int colour, float pressure, float fade, int ox, int oy)
            {
                var pressed = pressure >= 0.005f && lit != null;
                var key = (pressed ? (int)Math.Round(pressure * 1024f) : 0, colour, Alpha(fade), 0, 0);
                if (!kept.Holds(key, part.Picture))
                {
                    var p = key.Item1 / 1024f;
                    // From the box's top (the black copy) to the lowest row the trigger reaches, fully pressed.
                    var deepest = Tilted(part, 1f);
                    var bottom = Math.Max(part.Y + part.Picture.Height, (int)Math.Ceiling(deepest.Top + deepest.Height));
                    var (top, height) = Tilted(part, p);
                    var dest = new RectangleF(0f, top - part.Y, part.Picture.Width, height);
                    using (var kg = kept.Redraw(key, part.Picture, part.X, part.Y, part.Picture.Width, bottom - part.Y))
                    using (var black = new ImageAttributes())
                    {
                        kg.InterpolationMode = InterpolationMode.NearestNeighbor;
                        black.SetColorMatrix(Black);
                        DrawAt(kg, part.Picture, 0, 0, black);
                        if (p == 0f) DrawAt(kg, part.Picture, 0, 0, (ImageAttributes?)null);
                        else
                        {
                            kg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            Stretched(kg, part.Picture, dest, 1f);
                        }
                    }
                    kept.Fade(fade);
                    if (p > 0f)
                        using (var kg = kept.Over())
                            Stretched(kg, lit!.Picture, dest, PadPhoto.TriggerLit * p);
                    kept.Cut(bumper, fade);
                }
                kept.Draw(g, ox, oy);
            }

            private static void PhotoBumper(Graphics g, Placed part, Placed? lit, bool pressed, int press, int ox, int oy)
            {
                var dy = pressed ? press : 0;
                Draw(g, part, ox, oy + dy);
                if (pressed && lit != null) Draw(g, lit, ox, oy + dy);
            }

            /// <summary>
            /// The ghost's bumper, into the hole left for it in the ghost's picture: at rest its see-through copy;
            /// pressed, the bumper at rest (the photo's, which the moved one leaves a strip of) and the bumper
            /// lower, see-through together once, its light whole on top. Made in <paramref name="kept"/> when the
            /// colour changes, copied at 1:1 while it holds.
            /// </summary>
            private static void GhostBumper(Graphics g, PhotoSize z, Placed part, Placed? lit, Moved kept, int colour, bool pressed, int press, float fade, int ox, int oy)
            {
                if (!pressed || lit == null)
                {
                    Draw(g, z.Look(part, fade, false), ox, oy);
                    return;
                }
                var key = (press, colour, Alpha(fade), 0, 0);
                if (!kept.Holds(key, part.Picture))
                {
                    using (var kg = kept.Redraw(key, part.Picture, part.X, part.Y, part.Picture.Width, part.Picture.Height + press))
                    {
                        kg.InterpolationMode = InterpolationMode.NearestNeighbor;
                        DrawAt(kg, part.Picture, 0, 0, (ImageAttributes?)null);
                        DrawAt(kg, part.Picture, 0, press, (ImageAttributes?)null);
                    }
                    kept.Fade(fade);
                    using (var kg = kept.Over())
                    {
                        kg.InterpolationMode = InterpolationMode.NearestNeighbor;
                        DrawAt(kg, lit.Picture, 0, press, (ImageAttributes?)null);
                    }
                }
                kept.Draw(g, ox, oy);
            }

            /// <summary>
            /// A stick: the halo under the cap as strong as the push (moving with it, 18% further, as in the HTML), the
            /// cap moved and narrowed toward the push about its centre, and the click's white ring round its box.
            /// With no data it stays in the middle, darkened. The pushed cap and the halo are made in
            /// <paramref name="keptCap"/> and <paramref name="keptHalo"/> when they change, copied at 1:1 while they hold.
            /// <paramref name="ring"/>: the click ring's width in pixels. The photo Xbox's caps moved the same way until 2026-12-16; they now move as gamepadviewer.com's (BoxPainter.XboxPhoto.cs, XboxStick).
            /// </summary>
            private static void PhotoStick(Graphics g, Placed cap, Placed? halo, Moved keptCap, Moved keptHalo, int colour, float x, float y, bool known, bool clicked,
                                           int ox, int oy, float ring)
            {
                var push = PadPhoto.Stick(known ? x : 0f, known ? y : 0f);
                var box = cap.Box;
                // To an eighth of a pixel: a finer move would not show, and a held stick keeps its picture.
                var dx = (float)Math.Round(push.X * box.Width * 8f) / 8f;
                var dy = (float)Math.Round(push.Y * box.Height * 8f) / 8f;
                if (known && halo != null)
                {
                    var strength = PadPhoto.Halo(x, y);
                    if (strength > 0.02f)
                    {
                        var key = ((int)Math.Round(strength * 256f), colour, 0, 0, 0);
                        if (!keptHalo.Holds(key, halo.Picture))
                            using (var kg = keptHalo.Redraw(key, halo.Picture, halo.X, halo.Y, halo.Picture.Width, halo.Picture.Height))
                                DrawAt(kg, halo.Picture, 0, 0, key.Item1 / 256f);
                        keptHalo.Draw(g, ox + (int)Math.Round(push.X * halo.Box.Width), oy + (int)Math.Round(push.Y * halo.Box.Height));
                    }
                }
                if (dx == 0f && dy == 0f) Draw(g, cap, ox, oy);
                else
                {
                    var key = ((int)Math.Round(dx * 8f), (int)Math.Round(dy * 8f), (int)Math.Round(push.ScaleX * 4096f), (int)Math.Round(push.ScaleY * 4096f), 0);
                    if (!keptCap.Holds(key, cap.Picture))
                    {
                        var w = cap.Picture.Width * key.Item3 / 4096f;
                        var h = cap.Picture.Height * key.Item4 / 4096f;
                        var left = cap.X + cap.Picture.Width / 2f + dx - w / 2f;
                        var top = cap.Y + cap.Picture.Height / 2f + dy - h / 2f;
                        int px = (int)Math.Floor(left), py = (int)Math.Floor(top);
                        using (var kg = keptCap.Redraw(key, cap.Picture, px, py, (int)Math.Ceiling(left + w) - px, (int)Math.Ceiling(top + h) - py))
                            Stretched(kg, cap.Picture, new RectangleF(left - px, top - py, w, h), 1f);
                    }
                    keptCap.Draw(g, ox, oy);
                }
                if (!clicked) return;
                // The HTML's box-shadow 0 0 0 3px rgba(255, 255, 255, 0.9) round the cap's (round) box.
                var width = Math.Max(1.5f, ring);
                var bw = box.Width * push.ScaleX;
                var bh = box.Height * push.ScaleY;
                var round = new RectangleF(ox + box.X + box.Width / 2f + dx - bw / 2f - width / 2f, oy + box.Y + box.Height / 2f + dy - bh / 2f - width / 2f, bw + width, bh + width);
                using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), width)) g.DrawEllipse(pen, round);
            }

            // ---- Pictures at a size ----

            /// <summary>One part's picture at a size, on the controller's pixel grid: drawn at the origin plus (X, Y).</summary>
            private sealed class Placed : IDisposable
            {
                public Placed(Bitmap picture, int x, int y, RectangleF box)
                {
                    Picture = picture;
                    X = x;
                    Y = y;
                    Box = box;
                }

                public readonly Bitmap Picture;
                public readonly int X, Y;
                /// <summary>The part's exact box, in pixels from the controller's origin (the picture holds it, padded to whole pixels).</summary>
                public readonly RectangleF Box;

                public void Dispose() => Picture.Dispose();
            }

            /// <summary>What lights in the highlight colour, made once per size and colour.</summary>
            private sealed class PhotoLit : IDisposable
            {
                public PhotoLit(Placed l2, Placed r2, Placed l1, Placed r1, Placed leftHalo, Placed rightHalo)
                {
                    L2 = l2;
                    R2 = r2;
                    L1 = l1;
                    R1 = r1;
                    LeftHalo = leftHalo;
                    RightHalo = rightHalo;
                }

                public readonly Placed L2, R2, L1, R1, LeftHalo, RightHalo;

                public void Dispose()
                {
                    foreach (var p in new[] { L2, R2, L1, R1, LeftHalo, RightHalo }) p.Dispose();
                }
            }

            /// <summary>
            /// A moving part as last drawn (a pressed trigger, a pushed cap, a halo), for the inputs in
            /// <see cref="Key"/>: while they hold, each frame copies it at 1:1 instead of stretching it again.
            /// </summary>
            private sealed class Moved : IDisposable
            {
                private Bitmap? _picture;
                private (int, int, int, int, int) _key;
                // What it was made from (the part, or the ghost's see-through copy of it).
                private Bitmap? _source;
                private int _x, _y;

                public bool Holds((int, int, int, int, int) key, Bitmap source) => _picture != null && ReferenceEquals(_source, source) && _key.Equals(key);

                /// <summary>
                /// A clear picture for <paramref name="key"/> made from <paramref name="source"/>, w × h, drawn at (x, y)
                /// from the controller's origin; set to stretch smoothly.
                /// </summary>
                public Graphics Redraw((int, int, int, int, int) key, Bitmap source, int x, int y, int w, int h)
                {
                    var g = Graphics.FromImage(Pixels(key, source, x, y, w, h));
                    g.Clear(Color.Transparent);
                    // Faster than Bilinear in GDI+ (0.42 against 0.63 ms for a 217 × 133 trigger), and filtered when shrinking.
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    return g;
                }

                /// <summary>
                /// The picture for <paramref name="key"/> made from <paramref name="source"/>, w × h, drawn at (x, y)
                /// from the controller's origin, as it was (not cleared): for a part the caller writes pixel by pixel
                /// (the photo Xbox's trigger fill, 2026-12-15).
                /// </summary>
                public Bitmap Pixels((int, int, int, int, int) key, Bitmap source, int x, int y, int w, int h)
                {
                    w = Math.Max(1, w);
                    h = Math.Max(1, h);
                    if (_picture == null || _picture.Width != w || _picture.Height != h)
                    {
                        _picture?.Dispose();
                        _picture = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    }
                    _key = key;
                    _source = source;
                    _x = x;
                    _y = y;
                    return _picture;
                }

                /// <summary>To draw more over the picture as it is, set like <see cref="Redraw"/>'s.</summary>
                public Graphics Over()
                {
                    var g = Graphics.FromImage(_picture!);
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    return g;
                }

                /// <summary>The picture see-through by <paramref name="alpha"/>, once (no colour matrix at every frame).</summary>
                public void Fade(float alpha)
                {
                    if (_picture != null) FadePixels(_picture, alpha);
                }

                /// <summary>Takes out of the picture what <paramref name="cover"/> covers there (<see cref="BoxPainter.PadArt.Cut"/>).</summary>
                public void Cut(Placed cover, float fade)
                {
                    if (_picture != null) PadArt.Cut(_picture, _x, _y, cover.Picture, cover.X, cover.Y, fade);
                }

                public void Draw(Graphics g, int ox, int oy)
                {
                    if (_picture != null) DrawAt(g, _picture, ox + _x, oy + _y, (ImageAttributes?)null);
                }

                public void Dispose()
                {
                    _picture?.Dispose();
                    _picture = null;
                    _source = null;
                }
            }

            /// <summary>
            /// The photo and its parts scaled once for a size (never per frame), and their lit copies per colour.
            /// <see cref="Rough"/>: made quickly while a box's corner is dragged, made again properly after.
            /// </summary>
            private sealed class PhotoSize : IDisposable
            {
                private static int _made;

                public PhotoSize(PadPhotoArt.Pictures art, float s, bool rough)
                {
                    S = s;
                    Rough = rough;
                    Id = ++_made;
                    var k = s / PhotoUnit;
                    Body = Scale(art.BodyFor(k, out var factor), factor, 0f, 0f, k, rough);
                    // The parts were cut from the photo at whole pixels: at those, they land on its scaled pixels.
                    L2 = Scale(art.L2, 1, (float)Math.Round(PadPhoto.L2.X), (float)Math.Round(PadPhoto.L2.Y), k, rough);
                    R2 = Scale(art.R2, 1, (float)Math.Round(PadPhoto.R2.X), (float)Math.Round(PadPhoto.R2.Y), k, rough);
                    L1 = Scale(art.L1, 1, (float)Math.Round(PadPhoto.L1.X), (float)Math.Round(PadPhoto.L1.Y), k, rough);
                    R1 = Scale(art.R1, 1, (float)Math.Round(PadPhoto.R1.X), (float)Math.Round(PadPhoto.R1.Y), k, rough);
                    LeftCap = Scale(art.LeftCap, 1, (float)Math.Round(PadPhoto.LeftCap.X), (float)Math.Round(PadPhoto.LeftCap.Y), k, rough);
                    RightCap = Scale(art.RightCap, 1, (float)Math.Round(PadPhoto.RightCap.X), (float)Math.Round(PadPhoto.RightCap.Y), k, rough);
                }

                public readonly float S;
                public readonly bool Rough;
                /// <summary>Which pictures these are (a kept picture made from them names them).</summary>
                public readonly int Id;
                public readonly Placed Body, L2, R2, L1, R1, LeftCap, RightCap;
                public long Used;
                private readonly Dictionary<int, PhotoLit> _lit = new Dictionary<int, PhotoLit>();
                // The player's box's moving parts and the ghost's: L2, R2, the caps, the halos, and the ghost's pressed L1 and R1.
                private readonly Moved[] _player = { new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved() };
                private readonly Moved[] _ghost = { new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved(), new Moved() };

                /// <summary>L2, R2, the left and right caps, their halos and (the ghost's) L1 and R1, as last drawn in one box.</summary>
                public Moved[] KeptFor(bool ghost) => ghost ? _ghost : _player;

                private readonly Dictionary<(Bitmap, int), Placed> _looks = new Dictionary<(Bitmap, int), Placed>();

                /// <summary>
                /// A part see-through by <paramref name="fade"/> (the ghost's 0.8) and darkened when <paramref name="dim"/>
                /// (a stick with no data), made once: the part itself when it is neither.
                /// </summary>
                public Placed Look(Placed part, float fade, bool dim) => LookOf(_looks, part, fade, dim);

                /// <summary>The lit copies in a colour (the last few colours kept).</summary>
                public PhotoLit LitIn(Color colour)
                {
                    var key = colour.ToArgb();
                    if (_lit.TryGetValue(key, out var lit)) return lit;
                    if (_lit.Count >= 4)
                    {
                        foreach (var old in _lit.Values) old.Dispose();
                        _lit.Clear();
                    }
                    lit = new PhotoLit(TriggerLight(L2, colour), TriggerLight(R2, colour), BumperLight(L1, colour), BumperLight(R1, colour),
                                       HaloRing(LeftCap.Box, colour), HaloRing(RightCap.Box, colour));
                    _lit[key] = lit;
                    return lit;
                }

                public void Dispose()
                {
                    foreach (var p in new[] { Body, L2, R2, L1, R1, LeftCap, RightCap }) p.Dispose();
                    foreach (var look in _looks.Values) look.Dispose();
                    _looks.Clear();
                    foreach (var m in _player) m.Dispose();
                    foreach (var m in _ghost) m.Dispose();
                    foreach (var lit in _lit.Values) lit.Dispose();
                    _lit.Clear();
                }
            }

            /// <summary>
            /// A part see-through by <paramref name="fade"/> and darkened when <paramref name="dim"/>, made once into
            /// <paramref name="looks"/> (one size's copies): the part itself when it is neither.
            /// </summary>
            private static Placed LookOf(Dictionary<(Bitmap, int), Placed> looks, Placed part, float fade, bool dim)
            {
                if (fade >= 0.999f && !dim) return part;
                var key = (part.Picture, Alpha(fade) * 2 + (dim ? 1 : 0));
                if (looks.TryGetValue(key, out var made)) return made;
                var matrix = dim ? Dim(0.45f, 1f) : new ColorMatrix();
                matrix.Matrix33 = fade;
                var w = part.Picture.Width;
                var h = part.Picture.Height;
                var copy = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(copy))
                using (var look = new ImageAttributes())
                {
                    look.SetColorMatrix(matrix);
                    g.DrawImage(part.Picture, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel, look);
                }
                made = new Placed(copy, part.X, part.Y, part.Box);
                looks[key] = made;
                return made;
            }

            private static readonly List<PhotoSize> Sizes = new List<PhotoSize>();

            /// <summary>
            /// The sizes kept: the player's box and the ghost's, each on the screen and in OBS (whose canvas can be
            /// another size), and the tab's example. More than these in use at once would scale the photo again at
            /// every frame (tens of ms), so there is room for all of them; a size left unused goes first.
            /// </summary>
            private const int MaxSizes = 6;

            private static long _sizeClock;

            // Whether a rough size (made while a corner was dragged) is kept.
            private static bool _rough;

            /// <summary>
            /// The pictures for scale <paramref name="s"/>. While a box's corner is dragged (<see cref="BoxPainter.Resizing"/>),
            /// each new size is made roughly (plain bilinear from the smallest copy of the photo big enough: 1.6 ms
            /// for a 410-wide box, against 29 ms properly from the photo); once it is let go, the rough sizes go and
            /// the box's next picture makes its size properly (2026-12-12, the review: every step of a drag scaled
            /// the whole photo on the UI thread, which draws every overlay).
            /// </summary>
            private static PhotoSize SizeFor(PadPhotoArt.Pictures art, float s)
            {
                if (_rough && !Resizing)
                {
                    for (var i = Sizes.Count - 1; i >= 0; i--)
                        if (Sizes[i].Rough)
                        {
                            Sizes[i].Dispose();
                            Sizes.RemoveAt(i);
                        }
                    _rough = false;
                }
                foreach (var size in Sizes)
                    if (size.S == s)
                    {
                        size.Used = ++_sizeClock;
                        return size;
                    }
                if (Sizes.Count >= MaxSizes)
                {
                    var oldest = Sizes[0];
                    foreach (var size in Sizes)
                        if (size.Used < oldest.Used) oldest = size;
                    Sizes.Remove(oldest);
                    oldest.Dispose();
                }
                var made = new PhotoSize(art, s, Resizing) { Used = ++_sizeClock };
                _rough |= made.Rough;
                Sizes.Add(made);
                return made;
            }

            /// <summary>
            /// A picture whose top-left sits at (<paramref name="x"/>, <paramref name="y"/>) of the photo, each of
            /// its pixels <paramref name="factor"/> × <paramref name="factor"/> of the photo's, scaled by
            /// <paramref name="k"/> onto the controller's pixel grid; plain bilinear when <paramref name="rough"/>.
            /// </summary>
            private static Placed Scale(Bitmap picture, int factor, float x, float y, float k, bool rough)
            {
                var box = new RectangleF(x * k, y * k, picture.Width * factor * k, picture.Height * factor * k);
                var left = (int)Math.Floor(box.Left);
                var top = (int)Math.Floor(box.Top);
                var scaled = new Bitmap(Math.Max(1, (int)Math.Ceiling(box.Right) - left), Math.Max(1, (int)Math.Ceiling(box.Bottom) - top), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(scaled))
                {
                    g.InterpolationMode = rough ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // Into a clear picture, copying gives what blending gives (to 1 in 255), faster.
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.DrawImage(picture, new RectangleF(box.Left - left, box.Top - top, box.Width, box.Height));
                }
                return new Placed(scaled, left, top, box);
            }

            /// <summary>Every byte of a premultiplied picture times <paramref name="alpha"/>: the picture see-through by it.</summary>
            private static void FadePixels(Bitmap picture, float alpha)
            {
                int w = picture.Width, h = picture.Height;
                var times = new byte[256];
                for (var i = 0; i < 256; i++) times[i] = (byte)(i * alpha + 0.5f);
                var data = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                for (var y = 0; y < h; y++)
                {
                    var at = data.Scan0 + y * data.Stride;
                    Marshal.Copy(at, row, 0, row.Length);
                    for (var i = 0; i < row.Length; i++) row[i] = times[row[i]];
                    Marshal.Copy(row, 0, at, row.Length);
                }
                picture.UnlockBits(data);
            }

            /// <summary>
            /// Takes out of <paramref name="target"/> (its top-left at <paramref name="tx"/>, <paramref name="ty"/>)
            /// what <paramref name="cover"/> (its top-left at <paramref name="cx"/>, <paramref name="cy"/>, in the same
            /// pixels) covers, so that the cover then drawn over it see-through by <paramref name="fade"/> leaves each
            /// pixel as see-through as the rest: kept by (1 − a) / (1 − fade × a), a the cover's alpha there (none
            /// where the cover is solid). The ghost's triggers and bumpers are then see-through once, not twice.
            /// </summary>
            internal static void Cut(Bitmap target, int tx, int ty, Bitmap cover, int cx, int cy, float fade)
            {
                var both = Rectangle.Intersect(new Rectangle(tx, ty, target.Width, target.Height), new Rectangle(cx, cy, cover.Width, cover.Height));
                if (both.Width <= 0 || both.Height <= 0) return;
                var keep = new float[256];
                for (var a = 0; a < 256; a++) keep[a] = a == 255 ? 0f : (1f - a / 255f) / (1f - fade * a / 255f);
                var to = target.LockBits(new Rectangle(both.X - tx, both.Y - ty, both.Width, both.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                var by = cover.LockBits(new Rectangle(both.X - cx, both.Y - cy, both.Width, both.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[both.Width * 4];
                var over = new byte[both.Width * 4];
                for (var y = 0; y < both.Height; y++)
                {
                    Marshal.Copy(to.Scan0 + y * to.Stride, row, 0, row.Length);
                    Marshal.Copy(by.Scan0 + y * by.Stride, over, 0, over.Length);
                    for (var i = 0; i < row.Length; i += 4)
                    {
                        var a = over[i + 3];
                        if (a == 0) continue;
                        var k = keep[a];
                        row[i] = (byte)(row[i] * k + 0.5f);
                        row[i + 1] = (byte)(row[i + 1] * k + 0.5f);
                        row[i + 2] = (byte)(row[i + 2] * k + 0.5f);
                        row[i + 3] = (byte)(row[i + 3] * k + 0.5f);
                    }
                    Marshal.Copy(row, 0, to.Scan0 + y * to.Stride, row.Length);
                }
                target.UnlockBits(to);
                cover.UnlockBits(by);
            }

            /// <summary>
            /// A trigger's lit copy: the colour in the trigger's own shape, from none at 45% of its height to full at
            /// 82%, from the bottom (the HTML's mask of the sprite and a gradient).
            /// </summary>
            private static Placed TriggerLight(Placed part, Color colour)
            {
                var box = part.Box;
                return Tinted(part, colour, y =>
                {
                    var fromBottom = (box.Bottom - (part.Y + y + 0.5f)) / box.Height;
                    return Math.Max(0f, Math.Min(1f, (fromBottom - PadPhoto.TriggerLitFrom) / (PadPhoto.TriggerLitFull - PadPhoto.TriggerLitFrom)));
                });
            }

            /// <summary>A bumper's lit copy: the colour at 70% in its own shape.</summary>
            private static Placed BumperLight(Placed part, Color colour) => Tinted(part, colour, y => PadPhoto.BumperLit);

            /// <summary>A part's shape filled with a colour, each row as strong as <paramref name="share"/> says.</summary>
            private static Placed Tinted(Placed part, Color colour, Func<int, float> share)
            {
                var picture = part.Picture;
                int w = picture.Width, h = picture.Height;
                var rect = new Rectangle(0, 0, w, h);
                var tinted = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                var from = picture.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var to = tinted.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                for (var y = 0; y < h; y++)
                {
                    Marshal.Copy(from.Scan0 + y * from.Stride, row, 0, row.Length);
                    var k = share(y);
                    for (var i = 0; i < row.Length; i += 4)
                    {
                        var a = row[i + 3] * k;
                        row[i] = (byte)(colour.B * a / 255f + 0.5f);
                        row[i + 1] = (byte)(colour.G * a / 255f + 0.5f);
                        row[i + 2] = (byte)(colour.R * a / 255f + 0.5f);
                        row[i + 3] = (byte)(a + 0.5f);
                    }
                    Marshal.Copy(row, 0, to.Scan0 + y * to.Stride, row.Length);
                }
                picture.UnlockBits(from);
                tinted.UnlockBits(to);
                return new Placed(tinted, part.X, part.Y, part.Box);
            }

            /// <summary>
            /// A stick's halo: an ellipse 9% larger than the cap's box on each side, lit in a ring from 80% of its
            /// radius (none) to 89% (full) and out to its edge (none), the HTML's radial gradient.
            /// </summary>
            private static Placed HaloRing(RectangleF cap, Color colour)
            {
                var box = RectangleF.Inflate(cap, cap.Width * PadPhoto.HaloInset, cap.Height * PadPhoto.HaloInset);
                var left = (int)Math.Floor(box.Left);
                var top = (int)Math.Floor(box.Top);
                int w = Math.Max(1, (int)Math.Ceiling(box.Right) - left), h = Math.Max(1, (int)Math.Ceiling(box.Bottom) - top);
                var ring = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                var data = ring.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                float cx = box.Left + box.Width / 2f - left, cy = box.Top + box.Height / 2f - top, rx = box.Width / 2f, ry = box.Height / 2f;
                for (var y = 0; y < h; y++)
                {
                    for (var x = 0; x < w; x++)
                    {
                        var ex = (x + 0.5f - cx) / rx;
                        var ey = (y + 0.5f - cy) / ry;
                        var rho = (float)Math.Sqrt(ex * ex + ey * ey);
                        var a = rho <= PadPhoto.HaloInner || rho >= 1f ? 0f
                            : rho < PadPhoto.HaloPeak ? (rho - PadPhoto.HaloInner) / (PadPhoto.HaloPeak - PadPhoto.HaloInner)
                            : (1f - rho) / (1f - PadPhoto.HaloPeak);
                        a *= 255f;
                        row[x * 4] = (byte)(colour.B * a / 255f + 0.5f);
                        row[x * 4 + 1] = (byte)(colour.G * a / 255f + 0.5f);
                        row[x * 4 + 2] = (byte)(colour.R * a / 255f + 0.5f);
                        row[x * 4 + 3] = (byte)(a + 0.5f);
                    }
                    Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
                }
                ring.UnlockBits(data);
                return new Placed(ring, left, top, box);
            }

            /// <summary>
            /// A ring round what a picture covers, <paramref name="reach"/> px wide, in <paramref name="colour"/>:
            /// its alpha grown (a square max, across then down) less its own. Made with the kept picture only. Rows
            /// with nothing near and solid pixels (no ring there) are skipped, the same ring: a ghost's new size
            /// at 960 × 540 went from 42.7 to 31.7 ms (2026-12-12, the review of the resize).
            /// </summary>
            private static Bitmap Rim(Bitmap layer, int reach, Color colour)
            {
                int w = layer.Width, h = layer.Height;
                var rect = new Rectangle(0, 0, w, h);
                var alpha = new byte[w * h];
                var any = new bool[h];
                var data = layer.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[w * 4];
                for (var y = 0; y < h; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    for (var x = 0; x < w; x++)
                    {
                        var a = row[x * 4 + 3];
                        alpha[y * w + x] = a;
                        if (a != 0) any[y] = true;
                    }
                }
                layer.UnlockBits(data);
                var across = new byte[w * h];
                for (var y = 0; y < h; y++)
                {
                    if (!any[y]) continue;
                    for (var x = 0; x < w; x++)
                    {
                        byte most = alpha[y * w + x];
                        if (most != 255)
                            for (int i = Math.Max(0, x - reach), end = Math.Min(w - 1, x + reach); i <= end; i++)
                                if (alpha[y * w + i] > most) most = alpha[y * w + i];
                        across[y * w + x] = most;
                    }
                }
                // The ring's pixel for each difference between the grown alpha and the own.
                var tint = new byte[256 * 4];
                for (var d = 0; d < 256; d++)
                {
                    var a = d * colour.A / 255f;
                    tint[d * 4] = (byte)(colour.B * a / 255f + 0.5f);
                    tint[d * 4 + 1] = (byte)(colour.G * a / 255f + 0.5f);
                    tint[d * 4 + 2] = (byte)(colour.R * a / 255f + 0.5f);
                    tint[d * 4 + 3] = (byte)(a + 0.5f);
                }
                var rim = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                data = rim.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                for (var y = 0; y < h; y++)
                {
                    Array.Clear(row, 0, row.Length);
                    var near = false;
                    for (int j = Math.Max(0, y - reach), end = Math.Min(h - 1, y + reach); j <= end && !near; j++) near = any[j];
                    if (near)
                        for (var x = 0; x < w; x++)
                        {
                            var own = alpha[y * w + x];
                            if (own == 255) continue;
                            byte most = 0;
                            for (int j = Math.Max(0, y - reach), end = Math.Min(h - 1, y + reach); j <= end; j++)
                                if (across[j * w + x] > most) most = across[j * w + x];
                            if (most <= own) continue;
                            Buffer.BlockCopy(tint, (most - own) * 4, row, x * 4, 4);
                        }
                    Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
                }
                rim.UnlockBits(data);
                return rim;
            }

            /// <summary>A placed picture at 1:1 (whole pixels: nothing is resampled), see-through by <paramref name="alpha"/>.</summary>
            private static void Draw(Graphics g, Placed part, int ox, int oy, float alpha = 1f) => DrawAt(g, part.Picture, ox + part.X, oy + part.Y, alpha);

            private static void Draw(Graphics g, Placed part, int ox, int oy, ImageAttributes? look) => DrawAt(g, part.Picture, ox + part.X, oy + part.Y, look);

            /// <summary>A picture at 1:1 with its top-left at (x, y), see-through by <paramref name="alpha"/>.</summary>
            private static void DrawAt(Graphics g, Bitmap picture, int x, int y, float alpha)
            {
                if (alpha >= 0.999f)
                {
                    DrawAt(g, picture, x, y, (ImageAttributes?)null);
                    return;
                }
                using (var look = new ImageAttributes())
                {
                    look.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Max(0f, alpha) });
                    DrawAt(g, picture, x, y, look);
                }
            }

            private static void DrawAt(Graphics g, Bitmap picture, int x, int y, ImageAttributes? look)
            {
                var w = picture.Width;
                var h = picture.Height;
                var dest = new Rectangle(x, y, w, h);
                if (look == null) g.DrawImage(picture, dest, 0, 0, w, h, GraphicsUnit.Pixel);
                else g.DrawImage(picture, dest, 0, 0, w, h, GraphicsUnit.Pixel, look);
            }

            /// <summary>A picture stretched into <paramref name="dest"/> (a squashed trigger, a turned cap), see-through by <paramref name="alpha"/>.</summary>
            private static void Stretched(Graphics g, Bitmap picture, RectangleF dest, float alpha)
            {
                if (alpha >= 0.999f)
                {
                    Stretched(g, picture, dest, (ImageAttributes?)null);
                    return;
                }
                using (var look = new ImageAttributes())
                {
                    look.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Max(0f, alpha) });
                    Stretched(g, picture, dest, look);
                }
            }

            private static void Stretched(Graphics g, Bitmap picture, RectangleF dest, ImageAttributes? look)
            {
                var corners = new[] { new PointF(dest.Left, dest.Top), new PointF(dest.Right, dest.Top), new PointF(dest.Left, dest.Bottom) };
                g.DrawImage(picture, corners, new RectangleF(0f, 0f, picture.Width, picture.Height), GraphicsUnit.Pixel, look);
            }

            // ---- The layout ----

            /// <summary>
            /// The photo look's paths, in units: the lit parts at the HTML's boxes (the d-pad's arms with 35% corners,
            /// the face buttons' discs turned, the touchpad with 6% corners, Create and Options as turned pills, the
            /// PS button a circle), the face symbols in their own boxes, and the L2 arc. The ghost tag above the middle.
            /// </summary>
            private static Shape BuildPhoto()
            {
                var sh = new Shape { Name = "dualsense-photo", Photo = true };
                sh.BodyBox = new RectangleF(0f, 0f, W, PadPhoto.Height / PhotoUnit);
                var arc = PadPhoto.LeftArc;
                sh.ArcCentre = new PointF(arc.CentreX / PhotoUnit, arc.CentreY / PhotoUnit);
                sh.ArcRadius = arc.Radius / PhotoUnit;
                sh.ArcWidth = arc.Thickness / PhotoUnit;
                sh.ArcStart = arc.Start;
                sh.ArcSweep = arc.Sweep;
                var arms = new[] { PadPhoto.DpadUp, PadPhoto.DpadRight, PadPhoto.DpadDown, PadPhoto.DpadLeft };
                for (var i = 0; i < 4; i++) sh.Arms[i] = Rounded(Units(arms[i]), PadPhoto.DpadCorner);
                // South (cross), East (circle), West (square), North (triangle).
                var discs = new[] { PadPhoto.Cross, PadPhoto.Circle, PadPhoto.Square, PadPhoto.Triangle };
                var symbols = new[] { PadPhoto.CrossSymbol, PadPhoto.CircleSymbol, PadPhoto.SquareSymbol, PadPhoto.TriangleSymbol };
                sh.SymbolColours = new[] { PlayCross, PlayCircle, PlaySquare, PlayTriangle };
                var sizes = 0f;
                for (var i = 0; i < 4; i++)
                {
                    var disc = Units(discs[i]);
                    sh.Face[i] = Middle(disc);
                    sh.FaceDiscs[i] = new GraphicsPath();
                    sh.FaceDiscs[i].AddEllipse(disc);
                    using (var turn = new Matrix())
                    {
                        turn.RotateAt(discs[i].Angle, sh.Face[i]);
                        sh.FaceDiscs[i].Transform(turn);
                    }
                    // The SVG's 100 × 100 drawing fitted (meet) in the symbol's box.
                    var symbol = Units(symbols[i]);
                    var size = Math.Min(symbol.Width, symbol.Height);
                    sh.Symbols[i] = PlayShape(i, Middle(symbol), size);
                    sizes += size;
                }
                sh.FaceRadius = Units(PadPhoto.Cross).Width / 2f;
                sh.SymbolWidth = PadPhoto.SymbolStroke / 100f * sizes / 4f;
                sh.Touchpad = Rounded(Units(PadPhoto.Touchpad), PadPhoto.TouchpadCorner);
                var create = Units(PadPhoto.Create);
                sh.View = Pill(Middle(create).X, Middle(create).Y, create.Width, create.Height, PadPhoto.Create.Angle);
                var options = Units(PadPhoto.Options);
                sh.Menu = Pill(Middle(options).X, Middle(options).Y, options.Width, options.Height, PadPhoto.Options.Angle);
                var ps = Units(PadPhoto.Ps);
                sh.Guide = Disc(Middle(ps), Math.Min(ps.Width, ps.Height) / 2f);
                sh.Share = null;
                sh.Tag = new PointF(W / 2f, 38f);
                // From the arcs' top (above the photo) to the photo's bottom.
                var top = (arc.CentreY - arc.Radius - arc.Thickness / 2f) / PhotoUnit - 3f;
                sh.Bounds = RectangleF.FromLTRB(0f, (float)Math.Floor(top), W, sh.BodyBox.Bottom);
                return sh;
            }

            private static RectangleF Units(PhotoBox b) => new RectangleF(b.X / PhotoUnit, b.Y / PhotoUnit, b.W / PhotoUnit, b.H / PhotoUnit);

            private static PointF Middle(RectangleF r) => new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f);

            /// <summary>A rectangle with elliptic corners, <paramref name="share"/> of its width across and of its height down (CSS border-radius in %).</summary>
            private static GraphicsPath Rounded(RectangleF r, float share)
            {
                var dx = 2f * share * r.Width;
                var dy = 2f * share * r.Height;
                var path = new GraphicsPath();
                path.AddArc(r.Left, r.Top, dx, dy, 180f, 90f);
                path.AddArc(r.Right - dx, r.Top, dx, dy, 270f, 90f);
                path.AddArc(r.Right - dx, r.Bottom - dy, dx, dy, 0f, 90f);
                path.AddArc(r.Left, r.Bottom - dy, dx, dy, 90f, 90f);
                path.CloseFigure();
                return path;
            }
        }
    }
}
