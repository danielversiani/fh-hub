using System;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// The colours of what is written straight on the window's page (the header, the menu, the preset row, the footer) on
    /// each of <see cref="AppLook.Grounds"/>, from the demo the owner approved on 2026-12-19, and the sums that keep any
    /// colour readable where it is drawn (WCAG's contrast, 4.5:1 for text). The cards' own colours do not follow the ground:
    /// they stay black on any of them. Colours are 0xRRGGBB.
    /// </summary>
    public sealed class WindowGround
    {
        private WindowGround(string name, int back, int ink, int muted)
        {
            Name = name;
            Back = back;
            Ink = ink;
            Muted = muted;
            Light = AppLook.Luminance(AppLook.Hex(back)) > 0.18;
        }

        public string Name { get; }

        /// <summary>The page behind the cards.</summary>
        public int Back { get; }

        /// <summary>The titles written on the page.</summary>
        public int Ink { get; }

        /// <summary>The labels written on the page.</summary>
        public int Muted { get; }

        /// <summary>Dark ink on a light page.</summary>
        public bool Light { get; }

        /// <summary>The least contrast of a text against what is behind it (WCAG 2.1, AA).</summary>
        public const double TextContrast = 4.5;

        /// <summary>The ground by its name in the settings; the demo's warm charcoal for a name not known.</summary>
        public static WindowGround Of(string name)
        {
            switch (name)
            {
                case "graphite": return new WindowGround(name, 0x0d0f10, 0xf2f4f5, 0x9aa1a9);
                case "black": return new WindowGround(name, 0x000000, 0xf2efe9, 0xa39d95);
                case "sand": return new WindowGround(name, 0xb9ab9c, 0x1a1715, 0x3f3a35);
                default: return new WindowGround("warm", 0x181614, 0xf2efe9, 0xa39d95);
            }
        }

        /// <summary>WCAG's contrast ratio between two colours, 1 to 21.</summary>
        public static double Contrast(int a, int b)
        {
            var la = AppLook.Luminance(AppLook.Hex(a));
            var lb = AppLook.Luminance(AppLook.Hex(b));
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>
        /// The colour itself when it reads on <paramref name="back"/>, else the nearest step towards white (on a dark back) or
        /// black (on a light one) that does: the player's accent may be any colour, and is also written as text.
        /// </summary>
        public static int Readable(int colour, int back, double ratio = TextContrast)
        {
            if (Contrast(colour, back) >= ratio) return colour & 0xffffff;
            var to = Contrast(0xffffff, back) >= Contrast(0x000000, back) ? 0xff : 0x00;
            for (var step = 1; step <= 20; step++)
            {
                int Channel(int shift)
                {
                    var c = (colour >> shift) & 0xff;
                    return c + (to - c) * step / 20;
                }
                var mixed = Channel(16) << 16 | Channel(8) << 8 | Channel(0);
                if (Contrast(mixed, back) >= ratio) return mixed;
            }
            return to == 0 ? 0x000000 : 0xffffff;
        }
    }
}
