using System;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>When a picture of a box can be sent to OBS in place of one drawn for the OBS scene.</summary>
    public static class PictureFit
    {
        /// <summary>
        /// The picture is at least as big as the wanted size and has its shape, so scaling it down does
        /// not distort it. Size alone is not enough (2026-11-30): with the game at 21:9 and the OBS scene
        /// at 16:9, a box on the screen is bigger than in OBS but also wider in shape.
        /// </summary>
        public static bool CanStandIn(int width, int height, int wantedWidth, int wantedHeight)
        {
            if (wantedWidth <= 0 || wantedHeight <= 0) return false;
            if (width < wantedWidth - 2 || height < wantedHeight - 2) return false;
            // Both sizes were rounded to whole pixels, so the shapes may differ by a little.
            var expected = (double)width * wantedHeight / wantedWidth;
            return Math.Abs(height - expected) <= Math.Max(2.0, height * 0.01);
        }
    }
}
