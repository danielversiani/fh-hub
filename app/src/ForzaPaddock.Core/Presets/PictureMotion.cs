using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// An animated GIF's timing and the memory its frames may take (the owner, 2026-12-14: "seria ideal que elas aceitassem
    /// outros formatos como .gif também, pra quem quiser colocar alguma logo com animação", in the picture boxes and as any
    /// box's background). Every frame is read once and kept already turned into the picture GDI+ draws fastest; each size
    /// a box needs is made once too, so a frame is only ever copied while the boxes are drawn. Those copies cost memory,
    /// so a GIF with too many frames, or too big for the memory kept for it, shows its first frame only, and the app says
    /// so. The limits are the agent's suggestion.
    /// </summary>
    public static class PictureMotion
    {
        /// <summary>The most frames read: a GIF with more shows its first frame only (300 frames are 10 s at 30 a second).</summary>
        public const int MaxFrames = 300;

        /// <summary>
        /// The most times a second a box shows another frame: a GIF faster than that skips frames, in step with its own
        /// clock. The standard boxes are drawn about 32 times a second; the speedometers and the delta bar up to 60.
        /// </summary>
        public const int MaxFps = 30;

        /// <summary>The steps of the clock a frame is picked by (ms), so a box changes frame at most <see cref="MaxFps"/> times a second.</summary>
        public const int StepMs = 1000 / MaxFps;

        /// <summary>
        /// A frame's delay when its file says 0 or 1 hundredth of a second (ms). Browsers show such frames for 100 ms,
        /// because many old GIFs say 0 and mean "as the viewer likes"; the app does the same, so a GIF plays at the speed
        /// people saw it at. From 2 hundredths (20 ms, the shortest a browser keeps) the file's own delay counts.
        /// </summary>
        public const int SlowDelayMs = 100;

        /// <summary>
        /// The most memory all the frames of one picture may take once read, at 4 bytes a pixel (96 MB). A bigger
        /// animation is kept smaller, its shape kept: with at most <see cref="MaxFrames"/> frames, never under 289 px on
        /// its longest side.
        /// </summary>
        public const long MaxKeptBytes = 96L * 1024 * 1024;

        /// <summary>
        /// The most memory all the frames of a picture at one box's size may take (48 MB): a bigger box shows the
        /// animation's first frame only, and the box's options say so.
        /// </summary>
        public const long MaxSizeBytes = 48L * 1024 * 1024;

        /// <summary>
        /// The most memory every size made of every picture may take together (256 MB). Past it the size drawn longest ago
        /// goes; one drawn in the last 2 s is never let go for an animation, which then shows its first frame only.
        /// </summary>
        public const long MaxMadeBytes = 256L * 1024 * 1024;

        /// <summary>
        /// The memory the pictures read may take together (256 MB). Past it the app lets go of those no box asked for nor
        /// drew in the last few seconds (a GIF of a preset left behind), the one used longest ago first, and reads them
        /// again when a box asks; the pictures in use are never let go of.
        /// </summary>
        public const long MaxReadBytes = 256L * 1024 * 1024;

        /// <summary>
        /// The most pixels read across all of an animation's frames (250 million: 300 frames of about 910 × 910, or 100 of
        /// 1580 × 1580). A file of 32 MB can pack far more; reading them would keep a worker thread busy for long. Past
        /// this the first frame alone is read.
        /// </summary>
        public const long MaxReadPixels = 250_000_000L;

        /// <summary>
        /// Why an animation of <paramref name="frames"/> frames of <paramref name="width"/> × <paramref name="height"/>
        /// shows its first frame only: "frames" (more than <see cref="MaxFrames"/>), "pixels" (more than
        /// <see cref="MaxReadPixels"/> in all), or "" when all of it is read.
        /// </summary>
        public static string StillReason(int width, int height, int frames)
        {
            if (frames > MaxFrames) return "frames";
            if ((long)Math.Max(0, frames) * Math.Max(0, width) * Math.Max(0, height) > MaxReadPixels) return "pixels";
            return "";
        }

        /// <summary>A frame's delay in ms from the hundredths of a second its file gives (<see cref="SlowDelayMs"/> for 0 and 1).</summary>
        public static int DelayOf(int hundredths) => hundredths < 2 ? SlowDelayMs : (int)Math.Min(int.MaxValue / 2, hundredths * 10L);

        /// <summary>
        /// Every frame's delay in ms, from the GIF's frame delay property (tag 0x5100: one 4-byte number per frame, low
        /// byte first, in hundredths of a second). A frame the property does not cover gets <see cref="SlowDelayMs"/>.
        /// </summary>
        public static int[] Delays(byte[]? value, int frames)
        {
            var delays = new int[Math.Max(0, frames)];
            for (var i = 0; i < delays.Length; i++)
            {
                var at = i * 4;
                var hundredths = value != null && at + 4 <= value.Length
                    ? value[at] | (value[at + 1] << 8) | (value[at + 2] << 16) | (value[at + 3] << 24)
                    : 0;
                delays[i] = DelayOf(hundredths);
            }
            return delays;
        }

        /// <summary>How long one round of the animation lasts (ms).</summary>
        public static long Duration(IReadOnlyList<int>? delays)
        {
            long total = 0;
            if (delays == null) return 0;
            foreach (var delay in delays) total += Math.Max(0, delay);
            return total;
        }

        /// <summary>
        /// The frame shown <paramref name="ms"/> after the animation started, looping forever (the loop count a GIF may
        /// give is not followed: a logo over the game keeps moving). 0 for a still picture.
        /// </summary>
        public static int FrameAt(IReadOnlyList<int>? delays, long ms)
        {
            if (delays == null || delays.Count < 2) return 0;
            var total = Duration(delays);
            if (total <= 0) return 0;
            var t = ms % total;
            if (t < 0) t += total;
            for (var i = 0; i < delays.Count; i++)
            {
                var delay = Math.Max(0, delays[i]);
                if (t < delay) return i;
                t -= delay;
            }
            return delays.Count - 1;
        }

        /// <summary>The clock a frame is picked by: the time in steps of <see cref="StepMs"/>, so a box changes frame at most <see cref="MaxFps"/> times a second.</summary>
        public static long Paced(long ms) => ms < 0 ? 0 : ms - ms % StepMs;

        /// <summary>The memory <paramref name="frames"/> frames of <paramref name="width"/> × <paramref name="height"/> take (4 bytes a pixel).</summary>
        public static long Bytes(int frames, int width, int height) => (long)Math.Max(0, frames) * Math.Max(0, width) * Math.Max(0, height) * 4L;

        /// <summary>
        /// The size an animated picture's frames are kept at once read: as a still picture is (<see cref="ImageBoxes.Kept"/>)
        /// when all of them fit <see cref="MaxKeptBytes"/>, else smaller, its shape kept. Null when it has more than
        /// <see cref="MaxFrames"/> frames (or no size): its first frame alone is kept.
        /// </summary>
        public static (int width, int height)? KeptAnimated(int width, int height, int frames)
        {
            if (frames > MaxFrames || width < 1 || height < 1) return null;
            var (w, h) = ImageBoxes.Kept(width, height);
            var bytes = Bytes(frames, w, h);
            if (bytes <= MaxKeptBytes) return (w, h);
            var k = Math.Sqrt((double)MaxKeptBytes / bytes);
            return (Math.Max(1, (int)Math.Floor(w * k)), Math.Max(1, (int)Math.Floor(h * k)));
        }

        /// <summary>Whether every frame of a picture fits <see cref="MaxSizeBytes"/> at a box's size; if not, that size shows the first frame only.</summary>
        public static bool FitsSize(int frames, int width, int height) => Bytes(frames, width, height) <= MaxSizeBytes;
    }
}
