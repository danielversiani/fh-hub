using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The app's look, as cards since 2026-12-19 (the owner: "Refazer a janela do app em cartões, mas lembra de manter as
    /// proporções que temos hoje"): black rounded cards on the ground the player picked, hairlines, small labels in Space
    /// Mono, titles and numbers in Barlow Condensed, big numbers in dots. Two families of colours: what is inside a card
    /// (<see cref="Surface"/>, <see cref="Text"/>, <see cref="Muted"/>…), the same on every ground, and what is written
    /// straight on the page (<see cref="Bg"/>, <see cref="Ink"/>, <see cref="InkMuted"/>, <see cref="PageLine"/>…), dark on
    /// the sand. The player changes the accent (one or two tones), the corners, the shadows, the glow, the ground, the dots
    /// and the text size (Settings › Appearance).
    /// Body text is Segoe UI, as before; the icons Segoe Fluent Icons or MDL2 Assets. A font of the app's that would not
    /// load falls back to Bahnschrift Condensed, or to Segoe UI.
    /// The sizes (<see cref="S"/>) and fonts follow the scale of the monitor the window is on (<see cref="K"/>)
    /// and the text size; the controls take them when they are made, so a change of either has the window built
    /// again (MainForm.RebuildUi, 2026-12-18). The colours a control was given are replaced in place (<see cref="Recolour"/>).
    /// </summary>
    internal static class Theme
    {
        // ---- On the page (the ground the player picked: Core.Look.WindowGround) ----

        private static Core.Look.WindowGround _ground = Core.Look.WindowGround.Of("slate");

        /// <summary>The page behind the cards.</summary>
        public static Color Bg { get; private set; } = Rgb(_ground.Back);

        /// <summary>The ground around the glass and the glass' own tint (<see cref="Glass"/>).</summary>
        public static Core.Look.WindowGround Ground => _ground;
        public static string GroundName => _ground.Name;
        public static Color FromRgb(int rgb) => Rgb(rgb);

        /// <summary>The page is light (sand): what is written straight on it is dark.</summary>
        public static bool LightGround => _ground.Light;

        /// <summary>Titles written straight on the page.</summary>
        public static Color Ink => Rgb(_ground.Ink);

        /// <summary>The ground itself is light at the window's top (<see cref="TopStrip"/>).</summary>
        public static bool LightTop => Core.Look.AppLook.Luminance(Core.Look.AppLook.Hex(_ground.Middle)) > 0.18;

        /// <summary>The solid pill on the page or in a card (the main button, the choice made), and the text on it.</summary>
        public static Color PillOn(Color back) => !OnPage(back) ? Light : LightGround ? KeyFoot : Color.FromArgb(0xf3, 0xf6, 0xf5);
        public static Color OnPillOn(Color back) => !OnPage(back) ? OnLight : LightGround ? KeyText : Color.FromArgb(0x0f, 0x13, 0x16);

        /// <summary>Labels written straight on the page.</summary>
        public static Color InkMuted => Rgb(_ground.Muted);

        /// <summary>The hairlines on the page (the demo: 8% white, 14% black on the sand).</summary>
        public static Color PageLine => Mix(Bg, LightGround ? Color.Black : Color.White, LightGround ? 0.14f : 0.08f);

        /// <summary>The outline of a pill on the page (22% white, 35% black on the sand).</summary>
        public static Color PageLineStrong => Mix(Bg, LightGround ? Color.Black : Color.White, LightGround ? 0.35f : 0.22f);

        /// <summary>What the mouse is on, or what is chosen, on the page.</summary>
        public static Color PageSoft => Mix(Bg, LightGround ? Color.Black : Color.White, 0.08f);

        /// <summary>The accent written on the page: itself, or the ink on the sand, where no bright colour reads (the demo's rule).</summary>
        public static Color PageAccent => LightGround ? Ink : Readable(Accent, Bg);

        /// <summary>A dark ground whatever the page's: the 3D analysis, whose panels are white on dark.</summary>
        public static Color Stage => LightGround ? Rgb(Core.Look.WindowGround.Of("graphite").Back) : Bg;

        // ---- In the cards (slate on the slate ground, black on the others) ----

        /// <summary>A card's colour at its top and at its foot (the demo's gradient; <see cref="CardGround"/> draws it).</summary>
        public static Color CardTop { get; private set; } = Color.FromArgb(0x16, 0x15, 0x14);
        public static Color CardFoot { get; private set; } = Color.FromArgb(0x0a, 0x0a, 0x0a);

        /// <summary>
        /// A card's colour as one flat tone, the middle of its gradient. A control with this BackColor inside a card shows the
        /// card's own gradient when it fills itself with <see cref="CardGround.Paint(Graphics, System.Windows.Forms.Control)"/>,
        /// so nothing seams.
        /// </summary>
        public static Color Surface { get; private set; } = Color.FromArgb(0x10, 0x0f, 0x0e);
        /// <summary>A lighter fill inside a card: what the mouse is on, a list, a menu.</summary>
        public static Color Surface2 { get; private set; } = Color.FromArgb(0x1c, 0x1a, 0x18);
        public static Color Raised { get; private set; } = Color.FromArgb(0x2a, 0x27, 0x24);
        /// <summary>Where the player types or chooses: darker than the card (the demo's black box).</summary>
        public static Color Well { get; private set; } = Color.FromArgb(0x05, 0x05, 0x05);
        /// <summary>The hairline (the demo's 14% white).</summary>
        public static Color Border { get; private set; } = Color.FromArgb(0x2f, 0x2d, 0x2b);
        /// <summary>The outline of a pill or a switch (the demo's 22–28% white).</summary>
        public static Color BorderStrong { get; private set; } = Color.FromArgb(0x4b, 0x48, 0x44);
        public static Color Text { get; private set; } = Color.FromArgb(0xf2, 0xef, 0xe9);
        /// <summary>Running text in a card, a step under the titles.</summary>
        public static Color TextSoft { get; private set; } = Color.FromArgb(0xd6, 0xd1, 0xc9);
        public static Color Muted { get; private set; } = Color.FromArgb(0xa3, 0x9d, 0x95);
        public static Color Faint { get; private set; } = Color.FromArgb(0x8a, 0x84, 0x7c);
        /// <summary>A dot that is not lit.</summary>
        public static Color Unlit { get; private set; } = Color.FromArgb(0x4a, 0x45, 0x3f);
        /// <summary>The solid pill (the main button, the choice made) and the text on it.</summary>
        public static Color Light { get; private set; } = Color.FromArgb(0xf2, 0xef, 0xe9);
        public static Color OnLight { get; private set; } = Color.FromArgb(0x0b, 0x0b, 0x0b);
        public static readonly Color Ok = Color.FromArgb(0x4a, 0xde, 0x80);
        public static readonly Color Warn = Color.FromArgb(0xfb, 0xbf, 0x24);
        public static readonly Color Bad = Color.FromArgb(0xf8, 0x71, 0x71);

        private static Core.Look.WindowCards _cards = Core.Look.WindowCards.Of(new Core.Look.AppLook(), _ground);

        /// <summary>How solid the cards are: 255, or less with the glass showing through (<see cref="CardGround"/>).</summary>
        public static int CardAlpha => _cards.Alpha;

        /// <summary>The foot of what floats over the page and is always solid (the tabs).</summary>
        public static Color BarFoot => CardAlpha == 255 ? CardFoot : Mix(Surface, LightCards ? Color.White : Color.Black, 0.22f);

        /// <summary>The cards are light: their texts are dark.</summary>
        public static bool LightCards => _cards.Light;

        /// <summary>The block lit from below (<see cref="Glass.Lit"/>), dark on any look, and what is written on it.</summary>
        public static Color KeyTop => Rgb(_cards.KeyTop);
        public static Color KeyFoot => Rgb(_cards.KeyFoot);
        public static Color KeyText => Rgb(_cards.KeyText);
        public static Color KeyMuted => Rgb(_cards.KeyMuted);
        public static Color KeyAccent => Readable(Accent, KeyTop);

        private static void TakeCards(Core.Look.AppLook look)
        {
            _cards = Core.Look.WindowCards.Of(look, _ground);
            CardTop = Rgb(_cards.Top);
            CardFoot = Rgb(_cards.Foot);
            Surface = Rgb(_cards.Surface);
            Surface2 = Rgb(_cards.Surface2);
            Raised = Rgb(_cards.Raised);
            Well = Rgb(_cards.Well);
            Border = Rgb(_cards.Border);
            BorderStrong = Rgb(_cards.BorderStrong);
            Text = Rgb(_cards.Text);
            TextSoft = Rgb(_cards.TextSoft);
            Muted = Rgb(_cards.Muted);
            Faint = Rgb(_cards.Faint);
            Unlit = Rgb(_cards.Unlit);
            Light = Rgb(_cards.Pill);
            OnLight = Rgb(_cards.OnPill);
        }

        /// <summary>The site's lime, the accent until the player picks another (Appearance).</summary>
        public static readonly Color Lime = Color.FromArgb(0xca, 0xff, 0x02);

        /// <summary>The accent: buttons, the chosen tab, switches on (the player's colour since 2026-12-03).</summary>
        public static Color Accent { get; private set; } = Lime;

        /// <summary>The second tone of a two-tone theme (the accent itself otherwise).</summary>
        public static Color Accent2 { get; private set; } = Lime;

        public static bool TwoTone => Accent2.ToArgb() != Accent.ToArgb();

        /// <summary>The text on the accent: dark, or white on a dark accent.</summary>
        public static Color OnAccent { get; private set; } = Color.FromArgb(0x0d, 0x0d, 0x0d);

        /// <summary>The accent faded into a card: the chosen item's fill.</summary>
        public static Color AccentSoft => Mix(Surface, Accent, 0.15f);

        /// <summary>The border of the chosen item.</summary>
        public static Color AccentLine => Mix(Surface, Accent, 0.5f);

        /// <summary>The accent written as text in a card: itself, or lighter when the player picked one too dark to read on black.</summary>
        public static Color AccentText => Readable(Accent, Surface);

        /// <summary>Rounder corners, on the cards and on what is inside them.</summary>
        public static bool SoftCorners { get; private set; }

        /// <summary>The soft shadow under the cards and the floating bar (off: flat).</summary>
        public static bool Shadows { get; private set; } = true;

        /// <summary>The window's big numbers and progress in dots (off: plain numbers and solid bars).</summary>
        public static bool Dots { get; private set; } = true;

        /// <summary>A soft glow on what is lit or live.</summary>
        public static bool Glow => GlowPower > 0;

        /// <summary>How strong it is: 1 is the look's own (0 to 1.6, the player's).</summary>
        public static float GlowPower { get; private set; } = 1f;

        /// <summary>The player's text size (1 = 100%), live since 2026-12-18.</summary>
        public static float TextScale { get; private set; } = 1f;

        /// <summary>
        /// Takes the player's look. The colours, the ground, the corners, shadows, dots and glow change at once (the window
        /// passes the new colours to its controls, <see cref="Recolour"/>). The text size is taken by every control when it
        /// is made (<see cref="Body"/>), so a change of it after the start needs the window built again (MainForm.RebuildUi):
        /// Apply says so by returning true. At the start (<paramref name="starting"/>) there is nothing to build again yet.
        /// </summary>
        public static bool Apply(ForzaPaddock.Core.Look.AppLook look, bool starting)
        {
            look.Clean();
            Accent = FromHex(look.accent, Lime);
            Accent2 = look.TwoTone ? FromHex(look.accent2, Accent) : Accent;
            // The boxes in the cards' style take the same accent (the demo: "vale para a janela, as caixas e o velocímetro").
            Overlay.BoxPainter.CardAccent = Accent;
            OnAccent = look.DarkText ? Color.FromArgb(0x0d, 0x0d, 0x0d) : Color.White;
            SoftCorners = look.softCorners;
            Shadows = look.shadows;
            GlowPower = look.glowStrength / 100f;
            Dots = look.dots;
            _ground = Core.Look.WindowGround.From(look);
            Bg = Rgb(_ground.Back);
            TakeCards(look);
            _pendingScale = look.textSize / 100f;
            if (starting)
            {
                Commit();
                return false;
            }
            return Math.Abs(_pendingScale.Value - TextScale) >= 0.001f;
        }

        // The text size Apply was given last, taken by Commit.
        private static float? _pendingScale;

        /// <summary>
        /// Takes the text size <see cref="Apply"/> was given last, just before the window is built again
        /// (MainForm.RebuildUi). Until then the controls keep the fonts they were made with: a slider being dragged does not
        /// change the texts under a layout made for the old size.
        /// </summary>
        public static void Commit()
        {
            var scale = _pendingScale ?? TextScale;
            if (Math.Abs(scale - TextScale) < 0.001f) return;
            TextScale = scale;
            Fonts.Clear();
        }

        /// <summary>The colours the controls may have been given, as they are now (<see cref="Recolour"/>).</summary>
        public static Color[] Given() => new[]
        {
            Accent, AccentText, Text, TextSoft, Muted, Faint, Unlit, OnLight, Border, BorderStrong,
            Bg, Surface, Surface2, Raised, Well,
        };
        private const int FirstBack = 10;

        /// <summary>
        /// Replaces colours the controls were given when they were made or filled (2026-12-19: a step's number and "Em uso" kept
        /// the accent of before, and another background built the whole window again; since 2026-12-22 the cards' too, so a
        /// slider or a colour picker is followed live): the backs, the texts and what a control keeps of its own
        /// (<see cref="IRecolour"/>). An accent the same as one of the app's fixed colours cannot be told from it: false, and
        /// the window is built again instead.
        /// </summary>
        /// <param name="before">What <see cref="Given"/> said before the change.</param>
        public static bool Recolour(Control root, Color[] before)
        {
            ScrollThemes();
            var now = Given();
            Color accent = before[0], accentText = before[1];
            if (accent.ToArgb() != Accent.ToArgb())
                foreach (var own in new[] { before[2], before[3], before[4], before[5], Ok, Warn, Bad })
                    if (own.ToArgb() == accent.ToArgb() || own.ToArgb() == accentText.ToArgb()) return false;
            var texts = new System.Collections.Generic.Dictionary<int, Color>();
            var backs = new System.Collections.Generic.Dictionary<int, Color>();
            for (var i = 0; i < before.Length; i++)
            {
                var to = i < FirstBack ? texts : backs;
                if (!to.ContainsKey(before[i].ToArgb())) to[before[i].ToArgb()] = now[i];
            }
            Color To(Color c) => texts.TryGetValue(c.ToArgb(), out var other) ? other : c;
            void Walk(Control c)
            {
                // Each control's own, read before its parent hands it a new one.
                Color back = c.BackColor, text = c.ForeColor;
                if (backs.TryGetValue(back.ToArgb(), out var under) && under.ToArgb() != back.ToArgb()) c.BackColor = under;
                var other = To(text);
                if (other.ToArgb() != text.ToArgb()) c.ForeColor = other;
                (c as IRecolour)?.Recolour(To);
            }
            void All(Control c)
            {
                // From the leaves up: a control that takes its parent's colours would be changed twice from the window down.
                foreach (Control child in c.Controls) All(child);
                Walk(c);
            }
            All(root);
            return true;
        }

        public static Color FromHex(string hex, Color fallback) =>
            ForzaPaddock.Core.Look.AppLook.TryParse(hex, out var rgb) ? Color.FromArgb((rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff) : fallback;

        private static Color Rgb(int rgb) => Color.FromArgb(255, (rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff);

        // The last answers of Readable: a page writes with few colours on few backs, and asks at every paint.
        private static readonly System.Collections.Generic.Dictionary<long, Color> ReadableKept = new System.Collections.Generic.Dictionary<long, Color>();

        /// <summary>
        /// A colour that reads on <paramref name="back"/> (4.5:1): itself when it already does, else lighter or darker. The
        /// accent is the player's, and any colour may be written as text.
        /// </summary>
        public static Color Readable(Color colour, Color back)
        {
            var key = ((long)(colour.ToArgb() & 0xffffff) << 24) | (long)(back.ToArgb() & 0xffffff);
            if (ReadableKept.TryGetValue(key, out var known)) return known;
            if (ReadableKept.Count > 256) ReadableKept.Clear();
            return ReadableKept[key] = Rgb(Core.Look.WindowGround.Readable(colour.ToArgb() & 0xffffff, back.ToArgb() & 0xffffff));
        }

        /// <summary>Something is drawn straight on the page, not in a card.</summary>
        public static bool OnPage(Color back) => back.ToArgb() == Bg.ToArgb();

        /// <summary>
        /// The colour a text takes on what is behind it: a card's colours on the page turn into the page's (the sand needs dark
        /// ink), and any other is made to read there. The app's own widgets pass every colour they were given through here.
        /// </summary>
        public static Color On(Color back, Color colour)
        {
            if (OnPage(back))
            {
                var c = colour.ToArgb();
                if (c == Text.ToArgb() || c == TextSoft.ToArgb()) return Ink;
                if (c == Muted.ToArgb() || c == Faint.ToArgb()) return InkMuted;
                if (c == Accent.ToArgb() || c == AccentText.ToArgb()) return PageAccent;
                if (LightGround && c == Ok.ToArgb()) return Ink;
            }
            return Readable(colour, back);
        }

        /// <summary>The outline of something in a card or on the page, by what is behind it.</summary>
        public static Color LineOn(Color back) => OnPage(back) ? PageLineStrong : BorderStrong;

        /// <summary>The hairline in a card or on the page.</summary>
        public static Color HairlineOn(Color back) => OnPage(back) ? PageLine : Border;

        /// <summary>The fill under the mouse, by what is behind it.</summary>
        public static Color SoftOn(Color back) => OnPage(back) ? PageSoft : Surface2;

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

        /// <summary>
        /// Screen scale (1 at 100%): sizes are written for 100% and multiplied. The scale of the monitor the
        /// window is on (the app is per-monitor aware, app.manifest): the primary's from <see cref="Init"/>,
        /// then the one Windows tells the window (<see cref="SetDpi"/>, from MainForm).
        /// </summary>
        public static float K { get; private set; } = 1f;

        /// <summary>
        /// The scale GDI draws a point size with: the system DPI (the primary monitor's at logon), the same on
        /// every monitor, whatever the window's own (GetDeviceCaps LOGPIXELSY). A font on a monitor with
        /// another scale needs its points multiplied by K over this, which <see cref="Get"/> does.
        /// </summary>
        private static float _systemK = 1f;

        public static int S(int px) => (int)Math.Round(px * K);

        public static float Sf(float px) => px * K;

        public static void Init()
        {
            using (var screen = Graphics.FromHwnd(IntPtr.Zero)) K = _systemK = screen.DpiX / 96f;
        }

        /// <summary>
        /// The window is on a monitor with another scale (WM_DPICHANGED, or GetDpiForWindow when it opens): the
        /// sizes and the fonts follow it. True when the scale changed, so the window is built again
        /// (MainForm.RebuildUi). Nothing for 0 (Windows could not say).
        /// </summary>
        public static bool SetDpi(int dpi)
        {
            if (dpi <= 0) return false;
            var k = dpi / 96f;
            if (Math.Abs(k - K) < 0.001f) return false;
            K = k;
            Fonts.Clear();
            return true;
        }

        private static readonly string IconFamily = Installed("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        // The app's own fonts (Speedo/EmbeddedFonts), loaded at the first text: null when they would not load.
        private static readonly Lazy<FontFamily?> TitleFamily = new Lazy<FontFamily?>(() => Speedo.EmbeddedFonts.Named("Barlow Condensed SemiBold"));
        private static readonly Lazy<FontFamily?> MonoFamily = new Lazy<FontFamily?>(() => Speedo.EmbeddedFonts.Named("Space Mono"));
        private static readonly Lazy<FontFamily?> DotsFamily = new Lazy<FontFamily?>(() => Speedo.EmbeddedFonts.Named("Doto ExtraBold") ?? Speedo.EmbeddedFonts.Named("Doto Black"));
        private static readonly string DisplayFamily = Installed("Bahnschrift SemiBold Condensed") ? "Bahnschrift SemiBold Condensed" : "Segoe UI Semibold";
        private static readonly string DisplayLightFamily = Installed("Bahnschrift Condensed") ? "Bahnschrift Condensed" : "Segoe UI";

        /// <summary>
        /// The fonts made so far, by family, size and style. Cleared, not disposed, when the scale or the text size
        /// changes: a control not yet built again may still draw with one, and the garbage collector frees them.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, Font> Fonts = new System.Collections.Generic.Dictionary<string, Font>();

        private static Font Get(string family, float points, FontStyle style = FontStyle.Regular)
        {
            points *= TextScale * K / _systemK;
            var key = family + "|" + points + "|" + style;
            if (!Fonts.TryGetValue(key, out var font))
            {
                font = new Font(family, points, style);
                Fonts[key] = font;
            }
            return font;
        }

        private static Font Get(Lazy<FontFamily?> family, string key, float points, FontStyle style, Func<Font> otherwise)
        {
            if (!(family.Value is FontFamily own)) return otherwise();
            points *= TextScale * K / _systemK;
            key += "|" + points + "|" + style;
            if (!Fonts.TryGetValue(key, out var font))
            {
                font = new Font(own, points, style);
                Fonts[key] = font;
            }
            return font;
        }

        /// <summary>Titles and middle numbers: Barlow Condensed SemiBold (the demo's), at the sizes the titles always had.</summary>
        public static Font Display(float points) => Get(TitleFamily, "#title", points, FontStyle.Regular, () => Get(DisplayFamily, points));

        /// <summary>The condensed face of Windows the titles had until 2026-12-19, kept for the Home list as it was.</summary>
        public static Font DisplayWindows(float points) => Get(DisplayFamily, points);

        /// <summary>
        /// The small labels, buttons and codes: Space Mono, in bold unless asked. Drawn by Windows like the rest (crisp at 11 px);
        /// for the air between the letters draw it with <see cref="Track"/>, in capitals.
        /// </summary>
        public static Font Mono(float points = LabelPoints, bool bold = true) =>
            Get(MonoFamily, "#mono", points, bold ? FontStyle.Bold : FontStyle.Regular, () => bold ? BodySemibold(points) : Body(points));

        /// <summary>The labels' size: the demo's 11 px.</summary>
        public const float LabelPoints = 8.25f;

        /// <summary>
        /// The face of a big number, <paramref name="pixels"/> tall at 100%: dots (Doto), or Space Mono when the player turned
        /// the dots off. Draw it with Graphics.DrawString (<see cref="BigNumber"/> does), never under 22 px: the dots melt.
        /// </summary>
        public static Font Big(float pixels) => Big(pixels, Dots);

        /// <summary>The same in one of the two ways whatever the player chose (Appearance shows both).</summary>
        public static Font Big(float pixels, bool dots) => dots
            ? Get(DotsFamily, "#dots", pixels * 0.75f, FontStyle.Regular, () => Display(pixels * 0.75f))
            : Get(MonoFamily, "#mono", pixels * 0.6f, FontStyle.Bold, () => Display(pixels * 0.6f));

        public static Font DisplayLight(float points) => Get(DisplayLightFamily, points);

        public static Font Body(float points = 9.75f) => Get("Segoe UI", points);

        public static Font BodySemibold(float points = 9.75f) => Get("Segoe UI Semibold", points);

        /// <summary>The small label (a card's number and name, a section): Space Mono in bold, written in capitals.</summary>
        public static Font Eyebrow => Mono();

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

        // The corners (2026-12-19, the demo's): round everywhere, and rounder with the soft corners of Appearance. The buttons
        // and the choices are whole pills either way (PillCorner).

        /// <summary>A card: 20 px since the glass (the demo's 16 before).</summary>
        public static float CardCorner => Sf(SoftCorners ? 24 : 20);

        /// <summary>A small part inside a card: a check box, a picture, a chip.</summary>
        public static float Corner => Sf(SoftCorners ? 9 : 5);

        /// <summary>A box to type in, a list, a panel inside a card.</summary>
        public static float FieldCorner => Sf(SoftCorners ? 14 : 10);

        /// <summary>A tab inside the bottom bar, an item of the side menu.</summary>
        public static float TabCorner => Sf(SoftCorners ? 18 : 15);

        /// <summary>The bottom bar, like a phone app's tab bar.</summary>
        public static float BarCorner => Sf(SoftCorners ? 26 : 22);

        /// <summary>A whole pill of any height (<see cref="Round"/> stops at half the box).</summary>
        public const float PillCorner = 9999f;

        /// <summary>
        /// The room every card keeps free at its right and bottom (where the hard shadow was): the cards' places and sizes are
        /// the same as before, and the soft shadow starts in it (<see cref="CardGround"/>).
        /// </summary>
        public static int CardShadow => S(5);

        /// <summary>The same for a button: free room at its right and bottom, so rows keep their heights.</summary>
        public static int ButtonShadow => S(3);

        /// <summary>A soft shadow under something that floats (a picture, a bar); <paramref name="offset"/> is how far it falls.</summary>
        public static void Shadow(Graphics g, RectangleF box, int offset) => Shadow(g, box, offset, Corner);

        public static void Shadow(Graphics g, RectangleF box, int offset, float radius)
        {
            if (!Shadows || offset <= 0) return;
            for (var i = 3; i >= 1; i--)
            {
                var grow = offset * (i - 2) * 0.25f;
                using (var path = Round(new RectangleF(box.Left - grow, box.Top + offset - grow, box.Width + grow * 2, box.Height + grow * 2), radius + grow))
                using (var b = new SolidBrush(Color.FromArgb(56, 0, 0, 0)))
                    g.FillPath(b, path);
            }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var d = Math.Max(0.1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// A picture with its corners cut round once, when it is made: cutting it at every paint (a brush of the picture, half a
        /// pixel off) took several times longer than laying the cut one down (<see cref="Copy"/>).
        /// </summary>
        public static Bitmap Rounded(Bitmap picture, RectangleF frame, float radius)
        {
            var cut = new Bitmap(picture.Width, picture.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            cut.SetResolution(picture.HorizontalResolution, picture.VerticalResolution);
            using (var g = Graphics.FromImage(cut))
            using (var b = new TextureBrush(picture))
            using (var path = Round(frame, radius))
            {
                Smooth(g);
                g.FillPath(b, path);
            }
            return cut;
        }

        /// <summary>Lays a picture down pixel for pixel, whatever the state of the drawing.</summary>
        public static void Copy(Graphics g, Bitmap picture, int x, int y)
        {
            var mode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            var offset = g.PixelOffsetMode;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(picture, new Rectangle(x, y, picture.Width, picture.Height), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
            g.PixelOffsetMode = offset;
            g.InterpolationMode = mode;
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

        /// <summary>The outline alone.</summary>
        public static void Line(Graphics g, RectangleF r, float radius, Color colour, float width = 1f)
        {
            using (var path = Round(r, radius))
            using (var p = new Pen(colour, Math.Max(1f, width * K)))
                g.DrawPath(p, path);
        }

        /// <summary>The ring of what the keyboard is on, around <paramref name="r"/>: the accent's, or the ink on the sand.</summary>
        public static void FocusRing(Graphics g, RectangleF r, float radius, Color back) =>
            Line(g, r, radius, OnPage(back) ? PageAccent : AccentText, 2f);

        /// <summary>
        /// A row of dots from left to right, lit up to <paramref name="share"/> (a progress, a slider's track), in the accent and
        /// its second tone unless a colour is given. With the dots off (Appearance) a solid bar takes their place.
        /// </summary>
        public static void DotTrack(Graphics g, RectangleF r, float share, Color? lit = null, Color? unlit = null)
        {
            share = Math.Max(0f, Math.Min(1f, share));
            var off = unlit ?? Unlit;
            var middle = r.Top + r.Height / 2f;
            if (!Dots)
            {
                var bar = new RectangleF(r.Left, middle - Sf(2), r.Width, Sf(4));
                Fill(g, bar, Sf(2), off);
                if (share <= 0) return;
                var done = new RectangleF(bar.Left, bar.Top, Math.Max(Sf(4), bar.Width * share), bar.Height);
                if (lit.HasValue) Fill(g, done, Sf(2), lit.Value);
                else FillAccent(g, done, Sf(2));
                return;
            }
            var step = Sf(8);
            var d = Sf(3.4f);
            var n = (int)Math.Floor((r.Width - d) / step) + 1;
            if (n < 1) return;
            // Edge to edge: the last dot ends where the track does.
            if (n > 1) step = (r.Width - d) / (n - 1);
            var on = share <= 0 ? 0 : Math.Max(1, (int)Math.Round(share * n));
            using (var bright = new SolidBrush(lit ?? Accent))
            using (var dim = new SolidBrush(off))
                for (var i = 0; i < n; i++)
                {
                    if (i < on && !lit.HasValue && TwoTone) bright.Color = Mix(Accent, Accent2, n == 1 ? 0 : i / (n - 1f));
                    g.FillEllipse(i < on ? bright : dim, r.Left + i * step, middle - d / 2f, d, d);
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
                // On the sand: a light bar, with dark buttons and a dark name. A dialog, black on any ground, keeps its own.
                var light = LightGround && OnPage(form.BackColor);
                var on = light ? 0 : 1;
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
                // The window's own bar is the ground the glass lies on, as it is at the window's top.
                var back = OnPage(form.BackColor) ? Rgb(_ground.Top) : form.BackColor;
                var caption = back.R | (back.G << 8) | (back.B << 16);
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
            }
            catch (DllNotFoundException)
            {
                // Older Windows: the normal title bar.
            }
        }

        /// <summary>Round corners, and Windows' own shadow, on a small window without a frame (a note, a menu; Windows 11 only).</summary>
        public static void RoundWindow(IntPtr handle)
        {
            try
            {
                var small = 3;
                DwmSetWindowAttribute(handle, 33, ref small, sizeof(int));
            }
            catch (DllNotFoundException)
            {
                // Older Windows: square.
            }
        }

        /// <summary>Dark scroll bars on a scrolling control (Windows 10 1809+). A page's is covered by the app's own (<see cref="SlimScroll"/>).</summary>
        public static void DarkScroll(Control control)
        {
            Scrolls.RemoveAll(w => !w.TryGetTarget(out var c) || c.IsDisposed);
            Scrolls.Add(new WeakReference<Control>(control));
            if (control.IsHandleCreated) ScrollTheme(control);
            control.HandleCreated += (s, e) => ScrollTheme(control);
        }

        private static readonly List<WeakReference<Control>> Scrolls = new List<WeakReference<Control>>();

        /// <summary>Windows' own scroll bars follow the cards, dark or light, when their colour changes.</summary>
        private static void ScrollThemes()
        {
            foreach (var w in Scrolls)
                if (w.TryGetTarget(out var c) && !c.IsDisposed && c.IsHandleCreated) ScrollTheme(c);
        }

        private static void ScrollTheme(Control control)
        {
            try
            {
                SetWindowTheme(control.Handle, LightCards ? "Explorer" : "DarkMode_Explorer", null);
            }
            catch (DllNotFoundException)
            {
            }
        }
    }
}
