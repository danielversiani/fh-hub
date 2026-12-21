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
    /// <see cref="BoxStyle.ForBox"/>): inside the box's shape, over its colour, under the lime bar and the border. Since
    /// 2026-12-19 a box in the cards' look (<see cref="BoxStyle.IsCards"/>) gets the card's frame instead (<see cref="PaintCard"/>).
    /// </summary>
    internal static class BoxBackground
    {
        private static readonly Color Lime = Color.FromArgb(0xca, 0xff, 0x02);
        /// <summary>
        /// The cards' face (the demo the owner approved on 2026-12-19): near-black, a little lighter at the top (#161514 down
        /// to #0a0a0a). The card's own colours, not the player's: a card never reads the style's colour or gradient.
        /// </summary>
        internal static readonly Color CardTop = Color.FromArgb(0xff, 0x16, 0x15, 0x14);
        internal static readonly Color CardBottom = Color.FromArgb(0xff, 0x0a, 0x0a, 0x0a);
        /// <summary>The soft light along the inside of a card's top edge: white at 60 of 255, times the background's opacity.</summary>
        private const int CardLightAlpha = 60;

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
                    if (s.IsCards)
                    {
                        PaintCard(g, r, s, scale, picture, pictureFade, fade);
                        break;
                    }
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
        /// The cards' frame (the owner, 2026-12-19, of the demo's look: "uma opção a mais"): a rounded card
        /// (<see cref="BoxStyle.CardCorner"/>) in the card's own near-black, a little lighter at the top, with a soft light
        /// along the inside of its top edge. No border and no bar, whatever the style says of them, and the style's colour,
        /// gradient and corner are not read; the background's opacity, a fade and the box's picture apply as in the classic box.
        /// </summary>
        private static void PaintCard(Graphics g, RectangleF r, BoxStyle s, float scale, bool picture, float pictureFade, float fade)
        {
            var rect = RectangleF.Inflate(r, -0.5f, -0.5f);
            var corner = BoxStyle.CardCorner * scale;
            using (var path = RoundRect(rect, corner))
            {
                FillCard(g, path, rect, s.opacity, fade);
                if (picture) ImageArt.PaintBackground(g, path, s.Picture, pictureFade);
            }
            using (var inner = RoundRect(RectangleF.Inflate(rect, -1f, -1f), Math.Max(0f, corner - 1f)))
                CardLight(g, rect, s.opacity * fade, pen => g.DrawPath(pen, inner));
        }

        /// <summary>
        /// The soft light along the inside of a card's top edge (the demo's inset highlight): the card's outline a pixel in,
        /// stroked by <paramref name="stroke"/> in faint white that dies out down the sides over the top third of the card.
        /// One stroke under a clip: cheap (the agent's choice over a line and two arcs, which read the same).
        /// </summary>
        /// <param name="bounds">The card's bounds.</param>
        /// <param name="opacity">The background's opacity (times a fade).</param>
        /// <param name="stroke">Draws the card's shape a pixel in with the pen given.</param>
        private static void CardLight(Graphics g, RectangleF bounds, float opacity, Action<Pen> stroke)
        {
            var alpha = (int)Math.Round(CardLightAlpha * Math.Max(0f, Math.Min(1f, opacity)));
            if (alpha <= 0 || bounds.Width < 4f || bounds.Height < 4f) return;
            var band = new RectangleF(bounds.Left - 1f, bounds.Top - 1f, bounds.Width + 2f, Math.Max(3f, bounds.Height / 3f));
            var state = g.Save();
            g.SetClip(band, CombineMode.Intersect);
            // The light at the top to nothing at the band's foot; a pixel past the band each way, so its edge never takes the
            // other end's colour (the brush repeats past its rectangle: below the band it would come back, hence the clip).
            using (var light = new LinearGradientBrush(RectangleF.Inflate(band, 1f, 1f), Color.FromArgb(alpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255),
                                                       LinearGradientMode.Vertical) { WrapMode = WrapMode.TileFlipXY })
            using (var pen = new Pen(light, 1f))
                stroke(pen);
            g.Restore(state);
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
            var gradient = s.Gradient;
            FillColour(g, path, bounds, gradient, SpeedoPainter.ColourOf(s.colour), gradient == BoxGradient.Solid ? Color.Empty : SpeedoPainter.ColourOf(s.colour2),
                       s.opacity * share, fade);
        }

        /// <summary>
        /// <see cref="FillColour(Graphics, GraphicsPath, RectangleF, BoxStyle, float, float)"/> with the colours given: for the
        /// cards' face (2026-12-19), whose colours are not the style's, without a style made up at every paint. The kept
        /// pictures are shared with the styles' gradients (the key is the colours as drawn).
        /// </summary>
        /// <param name="opacity">The fill's opacity: the background's, times a painter's own share.</param>
        public static void FillColour(Graphics g, GraphicsPath path, RectangleF bounds, BoxGradient gradient, Color first, Color second, float opacity, float fade = 1f)
        {
            if (gradient == BoxGradient.Solid || bounds.Width < 1f || bounds.Height < 1f)
            {
                using (var fill = new SolidBrush(Faded(first, opacity * fade))) g.FillPath(fill, path);
                return;
            }
            var a = Faded(first, opacity);
            var b = Faded(second, opacity);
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
        /// The card's face: its vertical two-colour gradient, which never changes along the width, laid on from a narrow
        /// strip of the shape's height, tiled sideways. The strips are a few KB each and kept apart from the boxes'
        /// gradients (the review of 2026-12-19: through that cache, every card took a box-sized picture per size it was
        /// drawn at, and a preset of 13 cards drawn for the screen and for OBS at another shape pushed the 24 kept pictures
        /// out at every tick). Only the height, the opacity and a fade tell the strips apart.
        /// </summary>
        public static void FillCard(Graphics g, GraphicsPath path, RectangleF bounds, float opacity, float fade)
        {
            if (bounds.Width < 1f || bounds.Height < 1f) return;
            fade = Math.Max(0f, Math.Min(1f, fade));
            var alpha = Math.Max(0f, Math.Min(1f, opacity)) * fade;
            var h = Math.Max(1, (int)Math.Ceiling(bounds.Height));
            var key = (h, (int)Math.Round(alpha * 1000f));
            lock (CardStrips)
            {
                if (!CardStrips.TryGetValue(key, out var strip))
                {
                    if (CardStrips.Count >= MaxStrips) CardStrips.Clear();
                    strip = MakeCardStrip(h, alpha);
                    CardStrips[key] = strip;
                }
                // The strip starts a row above the shape, so the tile's wrap never shows at the anti-aliased top edge. On whole
                // pixels always: half a pixel off, GDI+ works every pixel out between its neighbours (measured 2026-12-19 for
                // the tunes box at 1440p: 25 ms a fill against 1 ms).
                strip.ResetTransform();
                strip.TranslateTransform(0f, (float)Math.Floor(bounds.Y) - 1f);
                g.FillPath(strip, path);
            }
        }

        /// <summary>The kept card strips: height and alpha to the brush. Dropped all at once past the limit (cheap to remake).</summary>
        private static readonly System.Collections.Generic.Dictionary<(int, int), TextureBrush> CardStrips =
            new System.Collections.Generic.Dictionary<(int, int), TextureBrush>();

        private const int MaxStrips = 96;

        /// <summary>A strip of the card's gradient: a few pixels wide, the height plus a row of the end colour at each end.</summary>
        private static TextureBrush MakeCardStrip(int height, float alpha)
        {
            var top = Faded(CardTop, alpha);
            var bottom = Faded(CardBottom, alpha);
            const int width = 16;
            using (var picture = new Bitmap(width, height + 2, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var pg = Graphics.FromImage(picture))
                {
                    using (var brush = new LinearGradientBrush(new RectangleF(0f, 1f, width, height), top, bottom, LinearGradientMode.Vertical) { WrapMode = WrapMode.TileFlipXY })
                        pg.FillRectangle(brush, 0f, 1f, width, height);
                    using (var edge = new SolidBrush(top)) pg.FillRectangle(edge, 0f, 0f, width, 1f);
                    using (var edge = new SolidBrush(bottom)) pg.FillRectangle(edge, 0f, height + 1f, width, 1f);
                }
                // The brush keeps its own copy of the picture.
                return new TextureBrush(picture, WrapMode.Tile);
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
        /// floating over the game). Nothing when the box has no picture. A card's picture takes the card's corners.
        /// </summary>
        public static void PaintPicture(Graphics g, RectangleF r, BoxStyle s, float scale = 1f, float fade = 1f)
        {
            if (s.Picture == null) return;
            var corner = s.IsCards ? BoxStyle.CardCorner : s.corner;
            using (var path = RoundRect(RectangleF.Inflate(r, -0.5f, -0.5f), corner * scale)) ImageArt.PaintBackground(g, path, s.Picture, fade);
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
            if (s.IsCards)
            {
                // The card (2026-12-19) and its dial as one shape: the card's face across both, the light along the top of each
                // outline without the part inside the other shape (as the classic border), no border, no bar.
                const float cardInset = 0.5f;
                var corner = BoxStyle.CardCorner * scale;
                var union = RectangleF.Union(box, disc);
                var body = new RectangleF(box.Left + cardInset, box.Top + cardInset, centre.X - box.Left - cardInset, box.Height - cardInset * 2f);
                using (var rect = RoundRect(body, corner))
                using (var round = new GraphicsPath())
                using (var both = new GraphicsPath(FillMode.Winding))
                using (var innerRect = RoundRect(RectangleF.Inflate(body, -1f, -1f), Math.Max(0f, corner - 1f)))
                using (var innerRound = new GraphicsPath())
                {
                    round.AddEllipse(RectangleF.Inflate(disc, -cardInset, -cardInset));
                    innerRound.AddEllipse(RectangleF.Inflate(disc, -cardInset - 1f, -cardInset - 1f));
                    both.AddPath(rect, false);
                    both.AddPath(round, false);
                    FillCard(g, both, union, s.opacity, 1f);
                    ImageArt.PaintBackground(g, both, s.Picture);
                    CardLight(g, union, s.opacity, pen =>
                    {
                        var state = g.Save();
                        g.SetClip(innerRound, CombineMode.Exclude);
                        g.DrawPath(pen, innerRect);
                        g.Restore(state);
                        state = g.Save();
                        g.SetClip(innerRect, CombineMode.Exclude);
                        g.DrawPath(pen, innerRound);
                        g.Restore(state);
                    });
                }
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

        public static GraphicsPath RoundRect(RectangleF r, float radius)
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
