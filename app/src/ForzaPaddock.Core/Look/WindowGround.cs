using System;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// The colours of what is written straight on the window's page (the header, the menu, the preset row, the footer) on
    /// each of <see cref="AppLook.Grounds"/>, from the demo the owner approved on 2026-12-19, and the sums that keep any
    /// colour readable where it is drawn (WCAG's contrast, 4.5:1 for text). Since 2026-12-22 (the glass look, ADR-0041 of the
    /// site) the page is a frosted panel over a ground: <see cref="Back"/> is the panel's colour, where the texts are, and the
    /// ground around it goes from <see cref="Top"/> to <see cref="Foot"/>. The cards are slate on the slate and black on the
    /// others. Colours are 0xRRGGBB.
    /// </summary>
    public sealed class WindowGround
    {
        private WindowGround(string name, int back, int ink, int muted, int top, int middle, int foot, int tint, int tintAlpha, int track)
        {
            Top = top;
            Middle = middle;
            Foot = foot;
            Tint = tint;
            TintAlpha = tintAlpha;
            Track = track;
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

        /// <summary>The ground around the glass, at the window's top left, half way and at its foot.</summary>
        public int Top { get; }
        public int Middle { get; }
        public int Foot { get; }

        /// <summary>What the frost is tinted with, and how much (0–255).</summary>
        public int Tint { get; }
        public int TintAlpha { get; }

        /// <summary>How much of the track shows on the ground (0–255).</summary>
        public int Track { get; }

        /// <summary>Dark ink on a light page.</summary>
        public bool Light { get; }

        /// <summary>The least contrast of a text against what is behind it (WCAG 2.1, AA).</summary>
        public const double TextContrast = 4.5;

        /// <summary>The ground by its name in the settings; the slate for a name not known.</summary>
        public static WindowGround Of(string name)
        {
            switch (name)
            {
                case "warm": return new WindowGround(name, 0x1d1916, 0xf2efe9, 0xb9b2a9, 0x4a423b, 0x37302b, 0x25201c, 0x120f0d, 176, 70);
                case "graphite": return new WindowGround(name, 0x101314, 0xf2f4f5, 0xa6adb4, 0x30373c, 0x23292d, 0x171b1e, 0x090b0c, 190, 64);
                case "black": return new WindowGround(name, 0x000000, 0xf2efe9, 0xa39d95, 0x000000, 0x000000, 0x000000, 0x000000, 255, 0);
                case "sand": return new WindowGround(name, 0xb3a596, 0x1a1715, 0x3a3530, 0xd8ccbf, 0xc8baac, 0xb0a191, 0xb4a596, 190, 60);
                // The site's and the app's own since 2026-12-22 (the owner: "o fundo cinza-esverdeado no site e no app").
                default: return new WindowGround("slate", 0x272e32, 0xf3f6f5, 0xc6cfd1, 0x5b686a, 0x465154, 0x343c42, 0x181e22, 160, 100);
            }
        }

        /// <summary>
        /// The ground and the glass the player picked (2026-12-22): one of the ready ones or a colour of their own, under dark
        /// or light glass. The ready ones with their own glass are used to the letter; the rest are made by <see cref="Make"/>.
        /// </summary>
        public static WindowGround From(AppLook look)
        {
            if (look.ground == AppLook.CustomGround && AppLook.TryParse(look.groundColour, out var own))
                return Make(AppLook.CustomGround, Mix(own, 0xffffff, 0.12), own, Mix(own, 0x000000, 0.26), look.glassTone == "light" || (look.glassTone != "dark" && AppLook.Luminance(AppLook.Hex(own)) > 0.3), 100);
            var ready = Of(look.ground);
            if (look.glassTone.Length == 0 || look.glassTone == "light" == ready.Light) return ready;
            return Make(ready.Name, ready.Top, ready.Middle, ready.Foot, look.glassTone == "light", ready.Track);
        }

        /// <summary>
        /// Glass over a ground of any colour, with some of that colour in it. Its tint gets stronger until the labels read over
        /// the ground's lightest and darkest ends.
        /// </summary>
        private static WindowGround Make(string name, int top, int middle, int foot, bool light, int track)
        {
            for (var step = 0; ; step++)
            {
                var tint = light ? Mix(middle, 0xffffff, Math.Min(0.94, 0.76 + step * 0.01)) : Mix(middle, 0x000000, Math.Min(0.94, 0.66 + step * 0.015));
                var alpha = Math.Min(248, 158 + step * 5);
                var back = Mix(middle, tint, alpha / 255.0);
                var ink = light ? 0x12171a : 0xf3f6f5;
                var muted = light ? 0x2c3539 : Mix(0xf3f6f5, back, 0.2);
                var made = new WindowGround(name, back, ink, muted, top, middle, foot, tint, alpha, track);
                // Under dark glass the track's light edges shine through too: more room is asked for there.
                if (step >= 18 || Contrast(muted, light ? made.FrostLow : made.FrostHigh) >= TextContrast + (light ? 0.3 : 1.8)) return made;
            }
        }

        /// <summary>The glass where the ground under it is darkest, and where it is lightest (its sheen included).</summary>
        public int FrostLow => Mix(Foot, Tint, TintAlpha / 255.0);
        public int FrostHigh => Mix(Mix(Top, Tint, TintAlpha / 255.0), 0xffffff, 0.06);

        /// <summary>One colour going to another: 0 is the first, 1 the second.</summary>
        public static int Mix(int a, int b, double t)
        {
            int Channel(int shift) => (int)Math.Round(((a >> shift) & 0xff) + (((b >> shift) & 0xff) - ((a >> shift) & 0xff)) * t);
            return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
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
