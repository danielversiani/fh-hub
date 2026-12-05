using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// What sits behind a box over the game, from a <see cref="BoxStyle"/>: a box (colour, opacity,
    /// border and its thickness, the site's lime bar, the corners), a soft shadow, or nothing.
    /// </summary>
    internal static class BoxBackground
    {
        private static readonly Color Lime = Color.FromArgb(0xca, 0xff, 0x02);

        /// <param name="scale">Pixels per style pixel: 1 for the boxes, the drawing's scale for the delta bar.</param>
        public static void Paint(Graphics g, RectangleF r, BoxStyle s, float scale = 1f)
        {
            switch (s.Fill)
            {
                case BoxFill.Shadow:
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(r);
                        using (var b = new PathGradientBrush(path)
                        {
                            CenterColor = Color.FromArgb((int)(210 * s.opacity), 0, 0, 0),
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
                        using (var fill = new SolidBrush(Color.FromArgb((int)(colour.A * s.opacity), colour.R, colour.G, colour.B))) g.FillPath(fill, path);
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
            }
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
            if (s.Fill != BoxFill.Box) return;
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
                using (var fill = new SolidBrush(Color.FromArgb((int)(colour.A * s.opacity), colour.R, colour.G, colour.B))) g.FillPath(fill, both);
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
