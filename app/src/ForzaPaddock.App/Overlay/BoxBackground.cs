using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// What sits behind a box over the game, from a <see cref="BoxStyle"/>: a box (colour, opacity,
    /// border and its thickness, the site's lime bar, the corners), a soft shadow, or nothing; and since
    /// 2026-12-14 the box's background picture, if it has one (<see cref="BoxStyle.Picture"/>, set by
    /// <see cref="BoxStyle.ForBox"/>): inside the box's shape, over its colour, under the lime bar and the border.
    /// </summary>
    internal static class BoxBackground
    {
        private static readonly Color Lime = Color.FromArgb(0xca, 0xff, 0x02);

        /// <param name="scale">Pixels per style pixel: 1 for the boxes, the drawing's scale for the delta bar.</param>
        /// <param name="picture">False for a painter that draws the background picture itself (<see cref="PaintPicture"/>).</param>
        /// <param name="pictureFade">The picture's share of its opacity, for a box that fades (the drift angle).</param>
        /// <param name="fade">
        /// The colour's share of its opacity for a moment, for a box that fades (the drift angle): kept apart from the style's
        /// opacity, so a fade never makes a gradient's kept picture again at every shade.
        /// </param>
        public static void Paint(Graphics g, RectangleF r, BoxStyle s, float scale = 1f, bool picture = true, float pictureFade = 1f, float fade = 1f)
        {
            switch (s.Fill)
            {
                case BoxFill.Shadow:
                    // The picture under the shadow: the shadow is there for the text over it.
                    if (picture) PaintPicture(g, r, s, scale, pictureFade);
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(r);
                        using (var b = new PathGradientBrush(path)
                        {
                            CenterColor = Color.FromArgb((int)(210 * s.opacity * fade), 0, 0, 0),
                            SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) },
                        })
                        {
                            b.SetBlendTriangularShape(1f, 1f);
                            b.FocusScales = new PointF(0.55f, 0.3f);
                            g.FillPath(b, path);
                        }
                    }
                    break;
                case BoxFill.Box:
                    var border = s.border ? s.borderWidth * scale : 0f;
                    var rect = RectangleF.Inflate(r, -border / 2f - 0.5f, -border / 2f - 0.5f);
                    var colour = SpeedoPainter.ColourOf(s.colour);
                    using (var path = RoundRect(rect, s.corner * scale))
                    {
                        if (s.Gradient != BoxGradient.Solid) FillColour(g, path, rect, s, fade: fade);
                        else
                            using (var fill = new SolidBrush(Faded(colour, s.opacity * fade))) g.FillPath(fill, path);
                        if (picture) ImageArt.PaintBackground(g, path, s.Picture, pictureFade);
                        if (s.stripe)
                        {
                            var state = g.Save();
                            g.SetClip(path, CombineMode.Intersect);
                            using (var bar = new SolidBrush(Lime)) g.FillRectangle(bar, rect.Left, rect.Top, 3f * scale, rect.Height);
                            g.Restore(state);
                        }
                        if (border > 0f)
                            using (var pen = new Pen(SpeedoPainter.ColourOf(s.borderColour), border)) g.DrawPath(pen, path);
                    }
                    break;
                default:
                    if (picture) PaintPicture(g, r, s, scale, pictureFade);
                    break;
            }
        }

        /// <summary>
        /// Fills a shape with the box's colour, or its gradient (the owner, 2026-12-15: "cor sólida (RGB) ou gradiente (com
        /// diferentes tipos, vertical, horizontal, radial...)") across <paramref name="bounds"/>: from <see cref="BoxStyle.colour"/>
        /// at the top, the left, the top left or the middle to <see cref="BoxStyle.colour2"/> at the other end; both under the
        /// background's opacity (times <paramref name="share"/>, a painter's own fixed part, and <paramref name="fade"/>, a
        /// moment of a fade). The gradients' pictures are kept per place, size and the style's colours, never per shade of a
        /// fade (the fade is laid on as the picture is drawn) nor per size while a box's corner is dragged.
        /// </summary>
        public static void FillColour(Graphics g, GraphicsPath path, RectangleF bounds, BoxStyle s, float share = 1f, float fade = 1f)
        {
            var first = SpeedoPainter.ColourOf(s.colour);
            var gradient = s.Gradient;
            if (gradient == BoxGradient.Solid || bounds.Width < 1f || bounds.Height < 1f)
            {
                using (var fill = new SolidBrush(Faded(first, s.opacity * share * fade))) g.FillPath(fill, path);
                return;
            }
            var a = Faded(first, s.opacity * share);
            var b = Faded(SpeedoPainter.ColourOf(s.colour2), s.opacity * share);
            fade = Math.Max(0f, Math.Min(1f, fade));
            var key = (gradient, bounds.X, bounds.Y, bounds.Width, bounds.Height, a.ToArgb(), b.ToArgb());
            // Kept pictures are used under the lock: a box may be drawn for the screen and for OBS on other threads.
            lock (Gradients)
            {
                if (!Gradients.TryGetValue(key, out var kept))
                {
                    if (BoxPainter.Resizing)
                    {
                        // A size that lasts one frame: drawn as it is, so it neither waits for a picture nor pushes out the
                        // other boxes' (a move keeps its size and still finds its own).
                        using (var brush = Gradient(gradient, bounds, Faded(a, fade), Faded(b, fade))) g.FillPath(brush, path);
                        return;
                    }
                    if (Gradients.Count >= MaxBrushes) DropOldest();
                    kept = MakeGradient(gradient, bounds, a, b);
                    Gradients[key] = kept;
                }
                kept.Used = ++_gradientClock;
                if (fade >= 0.999f)
                {
                    g.FillPath(kept.Brush, path);
                    return;
                }
                // A shade of a fade: the kept picture at that share of its opacity, for this fill only.
                using (var faded = new System.Drawing.Imaging.ImageAttributes())
                {
                    faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = fade });
                    using (var brush = new TextureBrush(kept.Picture, new Rectangle(0, 0, kept.Picture.Width, kept.Picture.Height), faded))
                    {
                        brush.WrapMode = WrapMode.Clamp;
                        brush.TranslateTransform(bounds.X, bounds.Y);
                        g.FillPath(brush, path);
                    }
                }
            }
        }

        /// <summary>
        /// Kept gradients at most (a few boxes, each at a size or two; each keeps a picture of its box and the brush's copy of
        /// it, about 2 MB for a big box at 1440p). Past it, the one used longest ago goes, so a busy box never pushes out
        /// the others all at once.
        /// </summary>
        private const int MaxBrushes = 24;

        private static readonly System.Collections.Generic.Dictionary<(BoxGradient, float, float, float, float, int, int), KeptGradient> Gradients =
            new System.Collections.Generic.Dictionary<(BoxGradient, float, float, float, float, int, int), KeptGradient>();

        private static long _gradientClock;

        /// <summary>A gradient drawn once: its picture (for a fade) and the brush laid on with it.</summary>
        private sealed class KeptGradient : IDisposable
        {
            public KeptGradient(Bitmap picture, TextureBrush brush)
            {
                Picture = picture;
                Brush = brush;
            }

            public Bitmap Picture { get; }
            public TextureBrush Brush { get; }
            public long Used;

            public void Dispose()
            {
                Brush.Dispose();
                Picture.Dispose();
            }
        }

        /// <summary>Drops the kept gradient used longest ago (under the lock).</summary>
        private static void DropOldest()
        {
            var oldest = default((BoxGradient, float, float, float, float, int, int));
            var used = long.MaxValue;
            var found = false;
            foreach (var pair in Gradients)
            {
                if (pair.Value.Used >= used) continue;
                used = pair.Value.Used;
                oldest = pair.Key;
                found = true;
            }
            if (!found) return;
            Gradients[oldest].Dispose();
            Gradients.Remove(oldest);
        }

        private static Color Faded(Color c, float opacity) => Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * opacity))), c.R, c.G, c.B);

        /// <summary>
        /// A gradient drawn once into a picture of the shape's size, then laid on as a texture. GDI+'s own gradient brushes
        /// work each pixel out at every fill, and the radial one is slow (measured with <c>--preview-pads &lt;folder&gt;
        /// looks</c>: about 8 ms a paint for the tunes box at 1440p, against 2 ms solid).
        /// </summary>
        private static KeptGradient MakeGradient(BoxGradient gradient, RectangleF bounds, Color a, Color b)
        {
            var w = Math.Max(1, (int)Math.Ceiling(bounds.Width));
            var h = Math.Max(1, (int)Math.Ceiling(bounds.Height));
            var area = new RectangleF(0f, 0f, w, h);
            var picture = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                using (var pg = Graphics.FromImage(picture))
                using (var brush = Gradient(gradient, area, a, b))
                    pg.FillRectangle(brush, area);
                // The brush keeps its own copy of the picture; the picture stays for the fades.
                var texture = new TextureBrush(picture, WrapMode.Clamp);
                texture.TranslateTransform(bounds.X, bounds.Y);
                return new KeptGradient(picture, texture);
            }
            catch
            {
                picture.Dispose();
                throw;
            }
        }

        private static Brush Gradient(BoxGradient gradient, RectangleF bounds, Color a, Color b)
        {
            if (gradient == BoxGradient.Radial)
            {
                // An ellipse through the corners, so the whole box is inside it (a path brush paints nothing outside its path).
                var rx = bounds.Width / 2f * 1.4143f;
                var ry = bounds.Height / 2f * 1.4143f;
                var cx = bounds.X + bounds.Width / 2f;
                var cy = bounds.Y + bounds.Height / 2f;
                using (var ellipse = new GraphicsPath())
                {
                    ellipse.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                    return new PathGradientBrush(ellipse) { CenterColor = a, SurroundColors = new[] { b }, CenterPoint = new PointF(cx, cy) };
                }
            }
            var mode = gradient == BoxGradient.Horizontal ? LinearGradientMode.Horizontal
                : gradient == BoxGradient.Diagonal ? LinearGradientMode.ForwardDiagonal : LinearGradientMode.Vertical;
            // A pixel wider than the shape, so its edge never takes the other end's colour (the brush repeats past its rectangle).
            return new LinearGradientBrush(RectangleF.Inflate(bounds, 1f, 1f), a, b, mode) { WrapMode = WrapMode.TileFlipXY };
        }

        /// <summary>
        /// The box's background picture alone (2026-12-14), inside the box's corners: for a box with no colour or with a
        /// shadow, and for the painters that draw their own plate (the HUD looks, the picture and controller boxes
        /// floating over the game). Nothing when the box has no picture.
        /// </summary>
        public static void PaintPicture(Graphics g, RectangleF r, BoxStyle s, float scale = 1f, float fade = 1f)
        {
            if (s.Picture == null) return;
            using (var path = RoundRect(RectangleF.Inflate(r, -0.5f, -0.5f), s.corner * scale)) ImageArt.PaintBackground(g, path, s.Picture, fade);
        }

        /// <summary>
        /// A box whose right end is a round dial (the inputs box, after the owner's reference of
        /// 2026-11-28): the box runs to the dial's centre and the dial closes it, filled as one shape.
        /// </summary>
        public static void PaintWithDial(Graphics g, RectangleF box, BoxStyle s, PointF centre, float radius, float scale = 1f)
        {
            var disc = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
            if (s.Fill == BoxFill.Shadow)
            {
                Paint(g, RectangleF.Union(box, disc), s, scale);
                return;
            }
            if (s.Fill != BoxFill.Box)
            {
                PaintPicture(g, RectangleF.Union(box, disc), s, scale);
                return;
            }
            var border = s.border ? s.borderWidth * scale : 0f;
            var inset = border / 2f + 0.5f;
            var colour = SpeedoPainter.ColourOf(s.colour);
            using (var rect = RoundRect(new RectangleF(box.Left + inset, box.Top + inset, centre.X - box.Left - inset, box.Height - inset * 2f), s.corner * scale))
            using (var round = new GraphicsPath())
            using (var both = new GraphicsPath(FillMode.Winding))
            {
                round.AddEllipse(RectangleF.Inflate(disc, -inset, -inset));
                both.AddPath(rect, false);
                both.AddPath(round, false);
                if (s.Gradient != BoxGradient.Solid) FillColour(g, both, RectangleF.Union(box, disc), s);
                else
                    using (var fill = new SolidBrush(Faded(colour, s.opacity))) g.FillPath(fill, both);
                ImageArt.PaintBackground(g, both, s.Picture);
                if (s.stripe)
                {
                    var state = g.Save();
                    g.SetClip(rect, CombineMode.Intersect);
                    using (var bar = new SolidBrush(Lime)) g.FillRectangle(bar, box.Left + inset, box.Top, 3f * scale, box.Height);
                    g.Restore(state);
                }
                if (border > 0f)
                {
                    // Each outline without the part inside the other shape: one outline around both.
                    using (var pen = new Pen(SpeedoPainter.ColourOf(s.borderColour), border))
                    {
                        var state = g.Save();
                        g.SetClip(round, CombineMode.Exclude);
                        g.DrawPath(pen, rect);
                        g.Restore(state);
                        state = g.Save();
                        g.SetClip(rect, CombineMode.Exclude);
                        g.DrawPath(pen, round);
                        g.Restore(state);
                    }
                }
            }
        }

        /// <summary>
        /// Paints a box into a picture of its own and draws it at the whole box's opacity
        /// (<see cref="BoxStyle.boxOpacity"/>). For the previews in the app's pages; over the game the
        /// overlay window applies the opacity itself, at no cost.
        /// </summary>
        public static void PaintFaded(Graphics g, RectangleF area, float opacity, Action<Graphics, RectangleF> paint)
        {
            if (opacity >= 0.999f || area.Width < 1f || area.Height < 1f)
            {
                paint(g, area);
                return;
            }
            var bounds = Rectangle.Ceiling(RectangleF.Inflate(area, 2f, 2f));
            using (var picture = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var pg = Graphics.FromImage(picture))
                {
                    pg.SmoothingMode = SmoothingMode.AntiAlias;
                    pg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    pg.TranslateTransform(-bounds.X, -bounds.Y);
                    paint(pg, area);
                }
                DrawFaded(g, picture, bounds, opacity);
            }
        }

        /// <summary>Draws a box's picture at the whole box's opacity (previews).</summary>
        public static void DrawFaded(Graphics g, Image picture, Rectangle to, float opacity)
        {
            if (opacity >= 0.999f)
            {
                g.DrawImage(picture, to);
                return;
            }
            using (var faded = new System.Drawing.Imaging.ImageAttributes())
            {
                faded.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = opacity });
                g.DrawImage(picture, to, 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, faded);
            }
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
    }
}
