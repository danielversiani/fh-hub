using System;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// The colours of the window's cards (2026-12-22; the owner: "colocar a cor que eu quiser no fundo e também na tonalidade dos
    /// cards" and "um slider que vai de mais sólido pra mais efeito glass"): from the card's colour, how much of the glass shows
    /// through it and what is behind it. Whatever is picked, the texts keep <see cref="WindowGround.TextContrast"/> on the
    /// worst spot of the card: their ink turns dark on a light card, and the glass gives way when neither ink would read.
    /// Colours are 0xRRGGBB.
    /// </summary>
    public sealed class WindowCards
    {
        private WindowCards() { }

        /// <summary>What the card is painted with, at its top and at its foot, <see cref="Alpha"/> strong.</summary>
        public int Top { get; private set; }
        public int Foot { get; private set; }

        /// <summary>255 for a solid card; less, and the glass behind shows.</summary>
        public int Alpha { get; private set; } = 255;

        /// <summary>The texts are dark.</summary>
        public bool Light { get; private set; }

        /// <summary>The card as one flat tone, as it is seen.</summary>
        public int Surface { get; private set; }
        public int Surface2 { get; private set; }
        public int Raised { get; private set; }
        public int Well { get; private set; }
        public int Border { get; private set; }
        public int BorderStrong { get; private set; }
        public int Text { get; private set; }
        public int TextSoft { get; private set; }
        public int Muted { get; private set; }
        public int Faint { get; private set; }
        public int Unlit { get; private set; }

        /// <summary>The solid pill, and the text on it.</summary>
        public int Pill { get; private set; }
        public int OnPill { get; private set; }

        /// <summary>The block lit from below, always dark and solid: it stands out on light and on dark.</summary>
        public int KeyTop { get; private set; }
        public int KeyFoot { get; private set; }
        public int KeyText { get; private set; }
        public int KeyMuted { get; private set; }

        /// <summary>The share of the card left when the slider is all the way to glass.</summary>
        private const double Least = 0.12;

        public static WindowCards Of(AppLook look, WindowGround ground)
        {
            var own = AppLook.TryParse(look.cardColour, out var colour);
            var slate = ground.Name == "slate";
            int top = slate ? 0x20272c : 0x161514, foot = slate ? 0x151a1e : 0x0a0a0a;
            if (own)
            {
                var light = Lum(colour) > 0.18;
                top = WindowGround.Mix(colour, 0xffffff, light ? 0.22 : 0.035);
                foot = WindowGround.Mix(colour, 0x000000, light ? 0.05 : 0.24);
            }
            else if (look.cardGlass <= 0) return Known(slate, top, foot);

            // The card that was asked for, else more solid, else flat: that one always reads in black or in white.
            for (var solid = 1 - look.cardGlass / 100.0 * (1 - Least); ; solid += 0.04)
            {
                solid = Math.Min(1, solid);
                if (Try(top, foot, solid, ground, false) is WindowCards made) return made;
                if (solid >= 1) return Try(colour, colour, 1, ground, true)!;
            }
        }

        private static WindowCards? Try(int top, int foot, double solid, WindowGround ground, bool last)
        {
            // The card's lightest and darkest spots, over the glass' own.
            int high = 0, low = 0xffffff;
            foreach (var behind in new[] { ground.FrostLow, ground.FrostHigh })
                foreach (var c in new[] { top, foot })
                {
                    var seen = WindowGround.Mix(behind, c, solid);
                    if (Lum(seen) >= Lum(high)) high = seen;
                    if (Lum(seen) <= Lum(low)) low = seen;
                }
            var dark = WindowGround.Contrast(0x000000, low) > WindowGround.Contrast(0xffffff, high);
            int worst = dark ? low : high, pure = dark ? 0x000000 : 0xffffff, other = dark ? 0xffffff : 0x000000;
            if (!last && WindowGround.Contrast(pure, worst) < 6) return null;

            var made = new WindowCards { Top = top, Foot = foot, Alpha = (int)Math.Round(solid * 255), Light = dark };
            var surface = WindowGround.Mix(ground.Back, WindowGround.Mix(top, foot, 0.5), solid);
            // Never the page's own colour: it is how the window's parts know what they are on.
            if (surface == ground.Back) surface ^= 1;
            made.Surface = surface;
            made.Surface2 = WindowGround.Mix(surface, pure, 0.055);
            made.Raised = WindowGround.Mix(surface, pure, 0.12);
            made.Well = WindowGround.Mix(surface, other, dark ? 0.45 : 0.42);
            if (made.Well == surface) made.Well ^= 2;
            made.Border = WindowGround.Mix(surface, pure, 0.13);
            made.BorderStrong = WindowGround.Mix(surface, pure, dark ? 0.36 : 0.27);
            made.Unlit = WindowGround.Mix(surface, pure, dark ? 0.26 : 0.21);
            // A text may also be on what the mouse is on.
            var under = dark ? (Lum(made.Surface2) < Lum(worst) ? made.Surface2 : worst) : Lum(made.Surface2) > Lum(worst) ? made.Surface2 : worst;
            if (last) under = worst;
            made.Text = WindowGround.Readable(dark ? 0x12171a : 0xf3f6f5, under);
            made.TextSoft = WindowGround.Readable(dark ? 0x20272b : 0xd8dfde, under);
            made.Muted = WindowGround.Readable(dark ? 0x343d42 : 0xa9b3b6, under);
            made.Faint = WindowGround.Readable(dark ? 0x424c51 : 0x929da1, under);
            made.Pill = dark ? 0x151a1e : 0xf3f6f5;
            made.OnPill = dark ? 0xf3f6f5 : 0x0f1316;
            made.Key(dark ? 0x20272c : top, dark ? 0x151a1e : foot);
            made.Apart();
            return made;
        }

        private void Key(int top, int foot)
        {
            KeyTop = WindowGround.Mix(top, 0xffffff, 0.05);
            KeyFoot = foot;
            KeyText = WindowGround.Readable(0xf3f6f5, KeyTop);
            KeyMuted = WindowGround.Readable(0xa9b3b6, KeyTop);
        }

        /// <summary>The texts' colours stay different ones, however close: the window tells them apart by it.</summary>
        private void Apart()
        {
            if (TextSoft == Text) TextSoft ^= 1;
            if (Muted == TextSoft || Muted == Text) Muted ^= 2;
            if (Faint == Muted || Faint == TextSoft || Faint == Text) Faint ^= 4;
        }

        /// <summary>The cards of the approved looks, to the letter: slate (2026-12-22) and black (2026-12-19).</summary>
        private static WindowCards Known(bool slate, int top, int foot)
        {
            int Of(int onSlate, int black) => slate ? onSlate : black;
            var made = new WindowCards
            {
                Top = top,
                Foot = foot,
                Surface = Of(0x1b2125, 0x100f0e),
                Surface2 = Of(0x283036, 0x1c1a18),
                Raised = Of(0x353f45, 0x2a2724),
                Well = Of(0x0f1316, 0x050505),
                Border = Of(0x384146, 0x2f2d2b),
                BorderStrong = Of(0x566066, 0x4b4844),
                Text = Of(0xf3f6f5, 0xf2efe9),
                TextSoft = Of(0xd8dfde, 0xd6d1c9),
                Muted = Of(0xa9b3b6, 0xa39d95),
                Faint = Of(0x929da1, 0x8a847c),
                Unlit = Of(0x49545a, 0x4a453f),
                Pill = Of(0xf3f6f5, 0xf2efe9),
                OnPill = Of(0x0f1316, 0x0b0b0b),
            };
            made.Key(top, foot);
            return made;
        }

        private static double Lum(int rgb) => AppLook.Luminance(AppLook.Hex(rgb));
    }
}
