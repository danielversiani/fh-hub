using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>What every light speedometer draws with: light, colour, text and shade (the mock-up's kit.js).</summary>
    internal static class Kit
    {
        public const double Tau = Math.PI * 2;
        /// <summary>The player's language, for the few words and the decimal mark; the app sets it when it starts.</summary>
        public static bool Portuguese { get; set; } = true;
        public static string Say(string portuguese, string english) => Portuguese ? portuguese : english;

        // ---- Numbers ----

        public static double Clamp(double x, double a = 0, double b = 1) => Math.Max(a, Math.Min(b, x));
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;
        /// <summary>JavaScript's Math.round: halves go up, also below zero.</summary>
        public static double Round(double x) => Math.Floor(x + .5);

        private static string Mark(string s) => Portuguese ? s.Replace('.', ',') : s;
        /// <summary>A number with decimals in the player's language.</summary>
        public static string Fixed(double n, int decimals) => Mark(n.ToString("F" + decimals, CultureInfo.InvariantCulture));
        /// <summary>With its sign: "+0,21", "−0,13".</summary>
        public static string Fmt(double n, int decimals = 2) => (n > 0 ? "+" : n < 0 ? "−" : "") + Fixed(Math.Abs(n), decimals);
        /// <summary>A lap clock: "1:04,3".</summary>
        public static string Clock(double seconds)
        {
            // In tenths, so 59.96 comes out as 1:00.0 and never 0:60.0.
            var tenths = (long)Math.Floor(Math.Max(0, seconds) * 10 + .5);
            return (tenths / 600).ToString(CultureInfo.InvariantCulture) + ":" + (tenths / 10 % 60).ToString("00", CultureInfo.InvariantCulture) +
                   (Portuguese ? "," : ".") + (tenths % 10).ToString(CultureInfo.InvariantCulture);
        }

        // ---- The delta ----

        private static readonly CultureInfo Comma = CultureInfo.GetCultureInfo("pt-BR");

        /// <summary>The language's decimal mark for the shared formatters (<see cref="DeltaText"/>): a comma in Portuguese.</summary>
        public static IFormatProvider Culture => Portuguese ? Comma : CultureInfo.InvariantCulture;

        /// <summary>
        /// The delta as every box writes it (<see cref="DeltaText.Gap"/>): the delta bar's decimals, one fewer from 10 s and two
        /// from 100 s so it keeps its width (<see cref="HudStrip.GapDecimals"/>); "–" without one (the owner, 2026-12-21: an empty
        /// delta, never another number in its place).
        /// </summary>
        public static string Gap(double? delta, LightInk o)
        {
            if (!(delta is double d) || double.IsNaN(d) || double.IsInfinity(d)) return DeltaText.None;
            d = Clamp(d, -999, 999);
            return DeltaText.Gap((float)d, HudStrip.GapDecimals((float)d, o.Decimals), Culture);
        }

        /// <summary>A delta written by <see cref="Gap"/> with its figures as zeros and a plus in front: what fixed cells are laid out by.</summary>
        public static string GapModel(string gap)
        {
            var model = new System.Text.StringBuilder("+", gap.Length + 1);
            foreach (var ch in gap)
                if (ch >= '0' && ch <= '9') model.Append('0');
                else if (ch == ',' || ch == '.') model.Append(ch);
            return model.ToString();
        }

        /// <summary>The delta's colour: the delta bar's faster or slower one; at zero (or none), the one given.</summary>
        public static SKColor GapColour(double? delta, LightInk o, SKColor zero)
        {
            if (!(delta is double d) || double.IsNaN(d) || double.IsInfinity(d) || GapIsZero(d, o)) return zero;
            return d < 0 ? o.Faster : o.Slower;
        }

        /// <summary>The delta rounds to zero as written: it has no sign and no colour.</summary>
        public static bool GapIsZero(double delta, LightInk o) => DeltaText.IsZero((float)delta, HudStrip.GapDecimals((float)delta, o.Decimals));

        /// <summary>The delta's tag as the model draws it: the reference's name, and the "!" of a lap in another or unknown condition.</summary>
        public static string RefTag(LightState t)
        {
            var tag = RefTag(t.DeltaRef);
            return tag.Length > 0 && t.DeltaUnsure ? tag + " !" : tag;
        }

        /// <summary>
        /// The short name of the reference the delta is against, for the small tag beside it; "" without one. The shared tag
        /// every box writes (delta.tag.*, <see cref="DeltaMainRule.TagKey"/>) without its "vs.", so the words are the same.
        /// </summary>
        public static string RefTag(GhostRef? kind)
        {
            DeltaRef reference;
            switch (kind)
            {
                case GhostRef.Session: reference = DeltaRef.Session; break;
                case GhostRef.CarBest: reference = DeltaRef.CarBest; break;
                case GhostRef.AnyCar: reference = DeltaRef.AnyCar; break;
                case GhostRef.Previous: reference = DeltaRef.Previous; break;
                case GhostRef.Imported: reference = DeltaRef.Imported; break;
                default: return "";
            }
            var tag = T.Get(DeltaMainRule.TagKey(reference));
            return tag.StartsWith("vs. ", StringComparison.Ordinal) ? tag.Substring(4) : tag;
        }

        // ---- The ghost (ADR-0029): its colour, and only for it ----

        /// <summary>The ghost's marks are to be drawn: the player wants them and there is a ghost here.</summary>
        public static bool ShowsGhost(LightState t, LightInk o) => o.ShowGhost && t.Marks != null;

        /// <summary>The ghost on a scale: a small tip in its colour whose point is at (x, y), pointing along (dx, dy), with a dark edge.</summary>
        public static void GhostTip(Ctx c, double x, double y, double dx, double dy, double size, LightInk o)
        {
            var n = Math.Sqrt(dx * dx + dy * dy);
            if (!(n > 1e-9) || !(size > 0)) return;
            dx /= n;
            dy /= n;
            double bx = x - dx * size, by = y - dy * size, half = size * .62;
            c.Save();
            c.BeginPath();
            c.MoveTo(x, y);
            c.LineTo(bx - dy * half, by + dx * half);
            c.LineTo(bx + dy * half, by - dx * half);
            c.ClosePath();
            c.LineJoin = "round";
            c.LineWidth = Math.Max(1, size * .2);
            c.StrokeStyle = Rgba(new SKColor(4, 6, 9), .7);
            c.Stroke();
            c.FillStyle = o.Ghost;
            c.Fill();
            c.Restore();
        }

        /// <summary>A figure of the ghost's (its speed), in its colour on a dark halo so it reads over the light.</summary>
        public static void GhostText(Ctx c, string s, double x, double y, double size, LightInk o, string align = "center", string font = "Saira") =>
            Text(c, s, x, y, size * o.TextScale, font, 700, o.Ghost, align, glow: 1.2, glowColor: new SKColor(4, 6, 9));

        /// <summary>The ghost's gear on a small dark tag edged in its colour, as on the classic speedometers; centred on (x, y).</summary>
        public static void GhostGear(Ctx c, string gear, double x, double y, double size, LightInk o)
        {
            size *= o.TextScale;
            double w = Math.Max(size * 1.25, Width(gear, size, "Saira", 700) + size * .5), h = size * 1.3;
            c.Save();
            c.BeginPath();
            c.RoundRect(x - w / 2, y - h / 2, w, h, h * .22);
            c.FillStyle = Rgba(new SKColor(6, 5, 12), .82);
            c.Fill();
            c.LineWidth = Math.Max(1, size * .09);
            c.StrokeStyle = o.Ghost;
            c.Stroke();
            c.Restore();
            Text(c, gear, x, y, size, "Saira", 700, o.Ghost);
        }

        // ---- Colours ----

        /// <summary>"#RRGGBB" (or "#RGB").</summary>
        public static SKColor Hex(string text)
        {
            var s = text.TrimStart('#');
            if (s.Length == 3) s = string.Concat(s[0], s[0], s[1]) + string.Concat(s[1], s[2], s[2]);
            return uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) && s.Length == 6
                ? new SKColor((byte)(v >> 16), (byte)(v >> 8), (byte)v)
                : SKColors.White;
        }

        public static SKColor Rgba(SKColor c, double a = 1) => c.WithAlpha((byte)Math.Round(255 * Clamp(a)));
        public static SKColor Rgba(string hex, double a = 1) => Rgba(Hex(hex), a);

        public static SKColor Mix(SKColor a, SKColor b, double t)
        {
            t = Clamp(t);
            byte At(byte x, byte y) => (byte)Round(x + (y - x) * t);
            return new SKColor(At(a.Red, b.Red), At(a.Green, b.Green), At(a.Blue, b.Blue));
        }

        public static SKColor Mix(SKColor a, string b, double t) => Mix(a, Hex(b), t);
        public static SKColor Mix(string a, SKColor b, double t) => Mix(Hex(a), b, t);

        /// <summary>The colour along the drawing (0 to 1): from the player's first to the second.</summary>
        public static SKColor Tone(LightInk o, double p) => Mix(o.C1, o.C2, p);
        public static SKColor RevTone(LightState t, LightInk o, double rpm) => rpm >= t.Red ? o.Hot : Tone(o, rpm / t.Red);

        // ---- Light ----

        /// <summary>
        /// A stroke of light: the full colour with a nearly white thread in the middle. The glow around it is not drawn here
        /// (<see cref="LightComposer"/> spreads the light of the whole layer at once). <paramref name="build"/> makes the path only.
        /// </summary>
        public static void Light(Ctx c, Action<Ctx> build, double w, SKColor colour, double alpha = 1, double core = .55, string cap = "butt")
        {
            c.Save();
            c.LineCap = cap;
            c.LineJoin = "round";
            c.BeginPath();
            build(c);
            c.LineWidth = w;
            c.StrokeStyle = Rgba(colour, alpha);
            c.Stroke();
            if (core > 0)
            {
                c.LineWidth = Math.Max(.6, w * .38);
                c.StrokeStyle = Rgba(Mix(colour, "#ffffff", .75), core * alpha);
                c.Stroke();
            }
            c.Restore();
        }

        public static void Arc(Ctx c, double cx, double cy, double r, double a0, double a1, double w, SKColor colour, double alpha = 1, double core = .55, string cap = "butt")
        {
            if (Math.Abs(a1 - a0) > 1e-4) Light(c, p => p.Arc(cx, cy, r, a0, a1, a1 < a0), w, colour, alpha, core, cap);
        }

        public static void Line(Ctx c, double x0, double y0, double x1, double y1, double w, SKColor colour, double alpha = 1, double core = .55, string cap = "butt") =>
            Light(c, p =>
            {
                p.MoveTo(x0, y0);
                p.LineTo(x1, y1);
            }, w, colour, alpha, core, cap);

        /// <summary>A soft dark patch, elliptical and without an edge. The player's shade goes from 0 (light alone) to 1.4.</summary>
        public static void Shade(Ctx c, double cx, double cy, double rx, double ry, double a, LightInk? o)
        {
            a *= o?.Shade ?? 1;
            if (a <= 0) return;
            c.Save();
            c.Translate(cx, cy);
            c.Scale(1, ry / rx);
            var g = c.CreateRadialGradient(0, 0, 0, 0, 0, rx);
            foreach (var (p, k) in new[] { (0.0, 1.0), (.45, .88), (.7, .5), (.88, .15), (1, 0) }) g.Add(p, Rgba(new SKColor(4, 6, 9), a * k));
            c.FillStyle = g;
            c.BeginPath();
            c.Arc(0, 0, rx, 0, Tau);
            c.Fill();
            c.Restore();
        }

        // ---- Text ----

        /// <param name="middle">Centred on y by the height of its figures; false: y is the baseline.</param>
        /// <param name="max">The widest it may be; wider, it shrinks.</param>
        public static void Text(Ctx c, string s, double x, double y, double size, string font = "Saira", int weight = 600, SKColor? color = null, string align = "center",
                                bool middle = true, double glow = 0, SKColor? glowColor = null, double alpha = 1, double stretch = 1, double skew = 0, double track = 0, double max = 0)
        {
            var ink = color ?? SKColors.White;
            c.Save();
            c.Translate(x, y);
            c.Transform(stretch, 0, -skew, 1, 0, 0);
            c.Font(weight, size, font);
            c.TextAlign = align;
            c.TextBaseline = "alphabetic";
            c.LetterSpacing = track;
            var dy = middle ? c.Ascent("0") / 2 : 0;
            if (max > 0)
            {
                var w = c.MeasureText(s) * stretch;
                if (w > max) c.Scale(max / w, max / w);
            }
            c.FillStyle = Rgba(ink, alpha);
            if (glow > 0)
            {
                c.ShadowColor = Rgba(glowColor ?? ink, .9);
                c.ShadowBlur = size * .22 * glow * c.PixelsPerUnit;
                c.FillText(s, 0, dy);
                c.ShadowBlur = 0;
            }
            c.FillText(s, 0, dy);
            c.Restore();
        }

        public static double Width(string s, double size, string font = "Saira", int weight = 600, double stretch = 1) => Faces.Width(font, weight, s) * size * stretch;

        // ---- Pieces ----

        private static readonly Dictionary<string, Layer> Pool = new Dictionary<string, Layer>(StringComparer.Ordinal);

        /// <summary>Draws on a picture of its own and fades its edges away, without a frame.</summary>
        public static void Faded(Ctx c, double x, double y, double w, double h, Action<Ctx> draw, string key = "a", double edge = .3)
        {
            var s = Math.Max(1, c.PixelsPerUnit);
            int wide = (int)Math.Ceiling(w * s), high = (int)Math.Ceiling(h * s);
            if (!Pool.TryGetValue(key, out var layer)) Pool[key] = layer = new Layer(wide, high);
            else if (!layer.Fit(wide, high)) layer.Wipe();
            var g = layer.C;
            g.Save();
            g.SetTransform(s, 0, 0, s, 0, 0);
            draw(g);
            g.Restore();
            g.Save();
            g.SetTransform(wide / 2.0, 0, 0, high / 2.0, wide / 2.0, high / 2.0);
            g.Composite = "destination-in";
            g.FillStyle = g.CreateRadialGradient(0, 0, 1 - edge * 1.6, 0, 0, 1).Add(0, SKColors.Black).Add(1, SKColors.Black.WithAlpha(0));
            g.FillRect(-1, -1, 2, 2);
            g.Restore();
            c.DrawImage(layer, x, y, w, h);
        }

        /// <summary>Draws a piece in a box; an unknown one draws nothing. <paramref name="key"/> tells its kept pictures from another's.</summary>
        public static void Piece(Ctx c, string id, double x, double y, double w, double h, LightState t, LightInk o, string? key = null)
        {
            var piece = LightPiece.Of(id);
            if (piece == null) return;
            c.Save();
            c.Translate(x, y);
            piece.Draw(c, w, h, t, o, key ?? id);
            c.Restore();
        }

        /// <summary>The assist lights, each with whether it is on.</summary>
        public static (string name, bool on)[] Lamps(LightState t) => new[] { ("TC", t.Tc), ("ABS", t.Abs), ("STAB", t.Stab) };

        /// <summary>The thousands this engine's scale needs: 0 to 8 for a limit of 8000.</summary>
        public static int Thousands(LightState t) => (int)Math.Ceiling(t.MaxRpm / 1000 - 1e-6) + 1;
    }

    /// <summary>The player's look for one picture, ready to draw with (the mock-up's "o"): the model's own where nothing was picked.</summary>
    internal sealed class LightInk
    {
        private readonly Dictionary<string, string> _picks = new Dictionary<string, string>(StringComparer.Ordinal);

        public SKColor C1, C2, Hot, Ink;
        public double Glow = 1, Shade = 1, Opacity = 1;
        public bool D3, Sway = true, Mirror;
        /// <summary>-1 to 1: which way the 3D turns, toward the middle of the screen.</summary>
        public double Yaw;
        /// <summary>From km/h to the player's unit, and its name.</summary>
        public double Unit = 1;
        public string UnitName = "km/h", PowerName = "cv", BoostName = "bar";
        /// <summary>The boost's decimals: one in bar and psi, none in kPa (Settings › Unidades).</summary>
        public int BoostPlaces = 1;
        /// <summary>Distances in feet (miles chosen in Settings › Unidades), metres otherwise.</summary>
        public bool Feet;
        /// <summary>
        /// The delta's colours and decimals, the delta bar's (T8: one choice for every box), and the ghost's colour, the radar's
        /// (ADR-0029: purple by default and only for the ghost).
        /// </summary>
        public SKColor Faster = Kit.Hex("#CAFF02"), Slower = Kit.Hex("#FF6A5C"), Ghost = Kit.Hex("#9B6BFF");
        public int Decimals = 2;
        /// <summary>The ghost's marks on (<see cref="LightLook.ghost"/>).</summary>
        public bool ShowGhost = true;
        /// <summary>The assist lights the player wants (<see cref="LightLook.tc"/>, <see cref="LightLook.abs"/>, <see cref="LightLook.stab"/>).</summary>
        public bool ShowTc = true, ShowAbs = true, ShowStab = true;

        /// <summary>Whether assist light <paramref name="i"/> (0 TC, 1 ABS, 2 STAB) is drawn at all.</summary>
        public bool ShowsLamp(int i) => i == 0 ? ShowTc : i == 1 ? ShowAbs : ShowStab;
        /// <summary>The assists lit now, among those drawn.</summary>
        public bool Tc(LightState t) => t.Tc && ShowTc;
        public bool Abs(LightState t) => t.Abs && ShowAbs;
        public bool Stab(LightState t) => t.Stab && ShowStab;
        /// <summary>The small texts' size: the player's, times the box's (<see cref="LightLook.text"/>).</summary>
        public double TextScale = 1;
        /// <summary>The typeface a model asks its pieces to use; null = the pieces' own (Saira).</summary>
        public string? Font;

        /// <summary>The piece in a field or the value of an option; "" when the model has no such key.</summary>
        public string this[string key] => _picks.TryGetValue(key, out var v) ? v : "";

        public static LightInk From(LightModel model, LightLook look)
        {
            SKColor Or(string picked, string own) => Kit.Hex(picked.Length == 7 ? picked : own);
            var o = new LightInk
            {
                C1 = Or(look.c1, model.C1), C2 = Or(look.c2, model.C2), Hot = Or(look.hot, model.Hot), Ink = Or(look.ink, model.Ink),
                Glow = look.glow, Shade = look.shade, Opacity = look.opacity, D3 = look.d3, Sway = look.sway, Mirror = look.mirror,
                ShowGhost = look.ghost, ShowTc = look.tc, ShowAbs = look.abs, ShowStab = look.stab, TextScale = look.text > 0 ? look.text : 1,
                Yaw = model.Yaw * (look.mirror ? -1 : 1),
            };
            foreach (var choice in model.Choices)
            {
                var value = look.Pick(choice.Key);
                o._picks[choice.Key] = value != null && choice.Has(value) ? value : choice.Own;
            }
            return o;
        }

        /// <summary>The same look with another typeface, for the pieces a model shows.</summary>
        public LightInk With(string font)
        {
            var o = (LightInk)MemberwiseClone();
            o.Font = font;
            return o;
        }
    }
}
