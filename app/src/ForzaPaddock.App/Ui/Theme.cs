using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The app's look: the site's colours (charcoal surfaces, white text, the FH6 lime as the one
    /// accent, ADR-0019), its square corners (2 px) and hard shadows. Since 2026-12-03 the player can
    /// change the accent (one or two tones), the corners, the shadows, the glow, the background and the
    /// text size (Settings › Appearance); the defaults stay the site's.
    /// Fonts that come with Windows:
    /// Bahnschrift Condensed for titles and numbers (close to the site's Barlow Condensed), Segoe UI
    /// for text, Segoe Fluent Icons or MDL2 Assets for icons.
    /// </summary>
    internal static class Theme
    {
        /// <summary>The background: the site's graphite, or pure black when the player picks it (Appearance).</summary>
        public static Color Bg { get; private set; } = Color.FromArgb(0x0d, 0x0f, 0x10);
        public static readonly Color Surface = Color.FromArgb(0x16, 0x19, 0x1b);
        public static readonly Color Surface2 = Color.FromArgb(0x1e, 0x22, 0x25);
        public static readonly Color Raised = Color.FromArgb(0x27, 0x2c, 0x30);
        public static readonly Color Border = Color.FromArgb(0x2a, 0x2f, 0x33);
        public static readonly Color BorderStrong = Color.FromArgb(0x3a, 0x40, 0x45);
        public static readonly Color Text = Color.FromArgb(0xf2, 0xf4, 0xf5);
        public static readonly Color Muted = Color.FromArgb(0x9a, 0xa1, 0xa9);
        public static readonly Color Faint = Color.FromArgb(0x6b, 0x72, 0x79);
        public static readonly Color Ok = Color.FromArgb(0x4a, 0xde, 0x80);
        public static readonly Color Warn = Color.FromArgb(0xfb, 0xbf, 0x24);
        public static readonly Color Bad = Color.FromArgb(0xf8, 0x71, 0x71);

        /// <summary>The site's lime, the accent until the player picks another (Appearance).</summary>
        public static readonly Color Lime = Color.FromArgb(0xca, 0xff, 0x02);

        /// <summary>The accent: buttons, the chosen tab, switches on (the player's colour since 2026-12-03).</summary>
        public static Color Accent { get; private set; } = Lime;

        /// <summary>The second tone of a two-tone theme (the accent itself otherwise).</summary>
        public static Color Accent2 { get; private set; } = Lime;

        public static bool TwoTone => Accent2.ToArgb() != Accent.ToArgb();

        /// <summary>The text on the accent: dark, or white on a dark accent.</summary>
        public static Color OnAccent { get; private set; } = Color.FromArgb(0x0d, 0x0d, 0x0d);

        /// <summary>The accent faded into the background: the chosen item's fill.</summary>
        public static Color AccentSoft => Mix(Bg, Accent, 0.15f);

        /// <summary>The border of the chosen item.</summary>
        public static Color AccentLine => Mix(Bg, Accent, 0.36f);

        /// <summary>Slightly rounded corners instead of the site's square ones.</summary>
        public static bool SoftCorners { get; private set; }

        /// <summary>The site's hard shadows (off: flat).</summary>
        public static bool Shadows { get; private set; } = true;

        /// <summary>A soft glow on what is lit or live.</summary>
        public static bool Glow { get; private set; } = true;

        /// <summary>The text size the app started with (1 = 100%).</summary>
        public static float TextScale { get; private set; } = 1f;

        /// <summary>
        /// Takes the player's look. The colours, corners, shadows and glow change at once; the background
        /// and the text size only when the app starts (<paramref name="starting"/>), since the windows
        /// keep them.
        /// </summary>
        public static void Apply(ForzaPaddock.Core.Look.AppLook look, bool starting)
        {
            look.Clean();
            Accent = FromHex(look.accent, Lime);
            Accent2 = look.TwoTone ? FromHex(look.accent2, Accent) : Accent;
            OnAccent = look.DarkText ? Color.FromArgb(0x0d, 0x0d, 0x0d) : Color.White;
            SoftCorners = look.softCorners;
            Shadows = look.shadows;
            Glow = look.glow;
            if (!starting) return;
            Bg = look.blackBackground ? Color.Black : Color.FromArgb(0x0d, 0x0f, 0x10);
            TextScale = look.textSize / 100f;
            Fonts.Clear();
        }

        public static Color FromHex(string hex, Color fallback) =>
            ForzaPaddock.Core.Look.AppLook.TryParse(hex, out var rgb) ? Color.FromArgb((rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff) : fallback;

        /// <summary>Fills with the accent, or with a passage between the two tones of a two-tone theme.</summary>
        public static void FillAccent(Graphics g, RectangleF r, float radius, bool vertical = false)
        {
            if (!TwoTone || r.Width < 1 || r.Height < 1)
            {
                Fill(g, r, radius, Accent);
                return;
            }
            var to = vertical ? new PointF(r.Left, r.Bottom) : new PointF(r.Right, r.Top);
            using (var path = Round(r, radius))
            using (var b = new LinearGradientBrush(new PointF(r.Left, r.Top), to, Accent, Accent2))
                g.FillPath(b, path);
        }

        /// <summary>A soft halo around a lit dot (only with the glow on).</summary>
        public static void GlowDot(Graphics g, PointF centre, float radius, Color colour)
        {
            if (!Glow) return;
            for (var i = 3; i >= 1; i--)
            {
                var r = radius + Sf(2.2f) * i;
                using (var b = new SolidBrush(Color.FromArgb(28, colour))) g.FillEllipse(b, centre.X - r, centre.Y - r, r * 2, r * 2);
            }
        }

        /// <summary>Screen scale (1 at 100%): sizes are written for 100% and multiplied.</summary>
        public static float K { get; private set; } = 1f;

        public static int S(int px) => (int)Math.Round(px * K);

        public static float Sf(float px) => px * K;

        public static void Init()
        {
            using (var screen = Graphics.FromHwnd(IntPtr.Zero)) K = screen.DpiX / 96f;
        }

        private static readonly string IconFamily = Installed("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        private static readonly string DisplayFamily = Installed("Bahnschrift SemiBold Condensed") ? "Bahnschrift SemiBold Condensed" : "Segoe UI Semibold";
        private static readonly string DisplayLightFamily = Installed("Bahnschrift Condensed") ? "Bahnschrift Condensed" : "Segoe UI";

        private static readonly System.Collections.Generic.Dictionary<string, Font> Fonts = new System.Collections.Generic.Dictionary<string, Font>();

        private static Font Get(string family, float points, FontStyle style = FontStyle.Regular)
        {
            points *= TextScale;
            var key = family + "|" + points + "|" + style;
            if (!Fonts.TryGetValue(key, out var font))
            {
                font = new Font(family, points, style);
                Fonts[key] = font;
            }
            return font;
        }

        /// <summary>Titles and big numbers.</summary>
        public static Font Display(float points) => Get(DisplayFamily, points);

        public static Font DisplayLight(float points) => Get(DisplayLightFamily, points);

        public static Font Body(float points = 9.75f) => Get("Segoe UI", points);

        public static Font BodySemibold(float points = 9.75f) => Get("Segoe UI Semibold", points);

        /// <summary>The small label over a card title (the site's .eyebrow: condensed, in capitals).</summary>
        public static Font Eyebrow => Get(DisplayFamily, 9f);

        public static Font Icon(float points) => Get(IconFamily, points);

        private static bool Installed(string family)
        {
            using (var fonts = new InstalledFontCollection())
                foreach (var f in fonts.Families)
                    if (string.Equals(f.Name, family, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Icons (Segoe Fluent Icons / MDL2 Assets code points).</summary>
        public static class Glyph
        {
            public const string Home = "";
            public const string Layers = "";
            public const string Chart = "";
            public const string Note = "";
            public const string Plug = "";
            public const string Settings = "";
            public const string Play = "";
            public const string Stop = "";
            public const string Edit = "";
            public const string Add = "";
            public const string Delete = "";
            public const string Folder = "";
            public const string Record = "";
            public const string Rename = "";
            public const string Check = "";
            public const string Game = "";
            public const string Speed = "";
            public const string Search = "";
            public const string Open = "";
            public const string Car = "";
            /// <summary>Paper plane (Segoe Fluent Icons).</summary>
            public const string Send = "\uE724";
            /// <summary>A star, outlined and filled (favourites).</summary>
            public const string Star = "\uE734";
            public const string StarFilled = "\uE735";
            /// <summary>A box with an arrow out and one in (Segoe Fluent Icons): a lap file for another player.</summary>
            public const string Export = "\uEDE1";
            public const string Import = "\uE8B5";
            /// <summary>Undo, a curved arrow back (Segoe Fluent Icons).</summary>
            public const string Undo = "";
            /// <summary>An "i" in a circle.</summary>
            public const string Info = "";
            /// <summary>A palette.</summary>
            public const string Palette = "";
            /// <summary>A globe (the language).</summary>
            public const string Globe = "";
            /// <summary>A wrench (support).</summary>
            public const string Repair = "";
            /// <summary>A flag (the upcoming races).</summary>
            public const string Flag = "";
            /// <summary>A list with bullets.</summary>
            public const string List = "";
            /// <summary>Four squares (a layout).</summary>
            public const string Grid = "";
            /// <summary>The overlay tabs (Segoe Fluent Icons): a radar, sliders for the pedals, a thermometer for the tyres, a turning arrow for the slip, tools for the tunes.</summary>
            public const string Radar = "";
            public const string Pedals = "";
            public const string Tyre = "";
            public const string Slip = "";
            public const string Tunes = "";
            /// <summary>Stopwatch (Segoe Fluent Icons).</summary>
            public const string Timer = "";
            /// <summary>A monitor (Segoe Fluent Icons): the boxes that stand in for the game's HUD.</summary>
            public const string Hud = "\uE7F4";
            /// <summary>A pulse in a box (Segoe Fluent Icons, "Diagnostic"): the car's dynamics (drift angle, G-force, suspension).</summary>
            public const string Dynamics = "\uE9D9";
            /// <summary>A filled heart ("HeartFill", in both Segoe Fluent Icons and MDL2 Assets): backing the project.</summary>
            public const string Heart = "\uEB52";
            /// <summary>A mortarboard ("Education", in both fonts): the Treino part (ADR-0036).</summary>
            public const string Training = "\uE7BE";
            /// <summary>A speaker ("Volume", in both fonts): the training cues.</summary>
            public const string Volume = "\uE767";
            /// <summary>A light bulb ("Lightbulb", in both fonts): the track tips.</summary>
            public const string Bulb = "\uE82F";
            /// <summary>Two arrows in a circle ("Refresh", in both fonts).</summary>
            public const string Refresh = "\uE72C";
        }

        /// <summary>The site's corners: 2 px (global.css), chosen by the owner over Wisp's round ones; 6 px when the player picks soft ones.</summary>
        public static float Corner => Sf(SoftCorners ? 6 : 2);

        /// <summary>A tab inside the bottom bar (the owner: "bordas um pouco arredondadas, mas não muito").</summary>
        public static float TabCorner => Sf(SoftCorners ? 10 : 5);

        /// <summary>The bottom bar, like a phone app's tab bar.</summary>
        public static float BarCorner => Sf(SoftCorners ? 14 : 8);

        /// <summary>The site's hard shadow, straight down and to the right (global.css .card, .pill-on).</summary>
        public static readonly Color ShadowColor = Color.FromArgb(128, 0, 0, 0);

        /// <summary>Shadow offset of cards and of the dock.</summary>
        public static int CardShadow => S(5);

        /// <summary>Shadow offset of the lime button.</summary>
        public static int ButtonShadow => S(3);

        /// <summary>The hard shadow of a box: the same box, moved down and to the right.</summary>
        public static void Shadow(Graphics g, RectangleF box, int offset)
        {
            if (!Shadows) return;
            using (var b = new SolidBrush(ShadowColor)) g.FillRectangle(b, box.Left + offset, box.Top + offset, box.Width, box.Height);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var d = Math.Max(1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Color fill, Color? border = null)
        {
            using (var path = Round(r, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border.HasValue)
                    using (var p = new Pen(border.Value, Math.Max(1f, K))) g.DrawPath(p, path);
            }
        }

        /// <summary>The site's class colours (src/lib/ui.ts).</summary>
        public static Color ClassColor(string cls)
        {
            switch (cls)
            {
                case "D": return ColorTranslator.FromHtml("#3d9be0");
                case "C": return ColorTranslator.FromHtml("#d9a400");
                case "B": return ColorTranslator.FromHtml("#e8742a");
                case "A": return ColorTranslator.FromHtml("#e23b3b");
                case "S1": return ColorTranslator.FromHtml("#8f4fd6");
                case "S2": return ColorTranslator.FromHtml("#1f6fd6");
                case "R": return ColorTranslator.FromHtml("#d6339b");
                case "X": return ColorTranslator.FromHtml("#2ea043");
                default: return Raised;
            }
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>The site's logo: the lime "F" on a dark rounded square (public/favicon.svg).</summary>
        public static void Logo(Graphics g, RectangleF r)
        {
            Fill(g, r, r.Width * 12f / 64f, Color.FromArgb(0x0d, 0x0d, 0x0d), BorderStrong);
            PointF P(float x, float y) => new PointF(r.Left + x / 64f * r.Width, r.Top + y / 64f * r.Height);
            using (var b = new SolidBrush(Accent))
                g.FillPolygon(b, new[]
                {
                    P(14, 50), P(26, 14), P(52, 14), P(49, 23), P(33, 23), P(30, 31), P(45, 31), P(42, 40), P(27, 40), P(24, 50),
                });
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string appName, string? idList);

        /// <summary>A dark title bar (Windows 10 2004+) in the app's own colour (Windows 11).</summary>
        public static void DarkTitleBar(Form form)
        {
            try
            {
                var on = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
                var caption = Bg.R | (Bg.G << 8) | (Bg.B << 16);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            }
            catch (DllNotFoundException)
            {
                // Older Windows: the normal title bar.
            }
        }

        /// <summary>Dark scroll bars on a scrolling control (Windows 10 1809+).</summary>
        public static void DarkScroll(Control control)
        {
            void Apply()
            {
                try
                {
                    SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
                }
                catch (DllNotFoundException)
                {
                }
            }
            if (control.IsHandleCreated) Apply();
            else control.HandleCreated += (s, e) => Apply();
        }
    }
}
