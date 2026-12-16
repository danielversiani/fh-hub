using System;
using System.Drawing;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>The picture boxes (a player's suggestion, passed on by the owner on 2026-12-14; <see cref="ImageBoxes"/>).</summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// The player's picture, as big as it fits whole, in the middle: alone over the game, like the controller boxes,
        /// unless its option asks for the boxes' background (then a little inside it). The box's own background picture
        /// (2026-12-14), if it has one, goes behind it either way. Its opacity is the box's, as for any box. With no picture, or one that could not be read, a line says so: that only shows while the boxes are
        /// placed and in the app's example, as the overlay manager keeps such a box hidden in the game and in OBS.
        /// </summary>
        private static void ImageBox(Graphics g, Rectangle r, BoxKind kind, BoxStyle style)
        {
            var name = Options.ImageOf(kind);
            var area = ImageArea(kind, r.Size);
            if (Options.ImageBackgroundOf(kind)) BoxBackground.Paint(g, new RectangleF(0f, 0f, r.Width, r.Height), style);
            else
            {
                _shadow = true;
                BoxBackground.PaintPicture(g, new RectangleF(0f, 0f, r.Width, r.Height), style);
            }
            if (name.Length > 0 && ImageArt.Ready(name) && ImageArt.Paint(g, area, name)) return;
            // Still being read: a moment.
            if (name.Length > 0 && !ImageArt.Broken(name)) return;
            var text = T.Get(name.Length == 0 ? "images.box.none" : "images.box.broken");
            // Under the name the boxes show while they are placed.
            var top = Math.Min(r.Height * 0.3f, 18f);
            DrawCentered(g, text, FontOf(Math.Max(8f, Math.Min(13f, r.Height * 0.15f)), false), Text, new RectangleF(4f, top, Math.Max(1f, r.Width - 8f), Math.Max(1f, r.Height - top - 4f)));
        }

        /// <summary>
        /// Where a picture box's picture goes in a box of <paramref name="box"/>'s size: the whole box, or a little inside
        /// the background when its option asks for it. The overlay manager has the picture made ahead at that size
        /// (<see cref="ImageArt.Warm"/>), with the same <see cref="Options"/>.
        /// </summary>
        internal static RectangleF ImageArea(BoxKind kind, Size box)
        {
            var area = new RectangleF(0f, 0f, box.Width, box.Height);
            if (!Options.ImageBackgroundOf(kind)) return area;
            var pad = Math.Max(2f, Math.Min(box.Width, box.Height) * 0.06f);
            return RectangleF.Inflate(area, -pad, -pad);
        }
    }
}
