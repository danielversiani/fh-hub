using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.Craft;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Light speedometer 7, "Clássico moderno" (the owner's round 4, 2026-12-21): a disc of smoked glass with a polished rim.
    /// The revs are a mist of light that lives on the edge and runs behind a needle made of a thread of light; the gear lives
    /// alone in the hub, the speed sits just under it, the number only, in a thin and tall letter, and a moulded lip at the foot
    /// carries the counter wheels (the lap time by default) or a piece of the player's choice.
    /// </summary>
    internal sealed class ModernClassicModel : LightModel
    {
        private const double Wd = 600, Ht = 620, Cx = 300, Cy = 284;
        private static readonly double A0 = 135 * Rad, Sweep = 270 * Rad;
        /// <summary>The radii: the rim, the face, the edge's light, the ticks, the thousands, the hub and its ring; the lip's top; the assists' arc.</summary>
        private const double R = 264, Bezel = 241, Edge = 236.5, TickR = 228, NumR = 187, HubR = 70, RingR = HubR - 8, Lip = 172, LampR = 141;
        /// <summary>The lip's window and the place of each counter wheel.</summary>
        private const double Win = Cy + 214, SlotW = 28, SlotH = 40, SlotStep = 31, SlotSep = 11;
        /// <summary>The mock-up's dial letter is Oswald, which the app has only as a variable font Skia cannot weigh here: Barlow Condensed is its free stand-in (the agent's suggestion).</summary>
        private const string Face = "Barlow Condensed";
        private const string Shoulders = "Big Shoulders Display";
        /// <summary>The joint of the lip with the rim, right side (the left one is its mirror).</summary>
        private static readonly double JointAngle = 57 * Rad, Jx = Cx + Math.Cos(JointAngle) * Bezel, Jy = Cy + Math.Sin(JointAngle) * Bezel, Xl = 2 * Cx - Jx;

        private static readonly SKColor Smoke = Kit.Hex("#14171d"), Cream = Kit.Hex("#fff1dc"), Alert = Kit.Hex("#ffb02e");
        private static readonly (double p, double a)[] Depth = { (0, .1), (.42, .16), (.56, .3), (.7, .55), (.82, .8), (.92, 1), (1, 1) };
        private static readonly (double p, double a)[] DepthHot = { (0, 0), (.5, .03), (.66, .14), (.8, .45), (.91, .9), (1, 1) };

        public override int Id => 7;
        public override string Name => Kit.Say("Clássico moderno", "Modern classic");
        public override double W => Wd;
        public override double H => Ht;
        public override (double x, double y, double w) Place => (.895, .775, .178);
        public override double Yaw => 1;
        public override (double light, double front) Bloom => (.5, .2);
        public override string C1 => "#00c98a";
        public override string C2 => "#19d3e6";
        public override string Hot => "#ff2f3a";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("janela", "Janela de baixo, sem as rodinhas", "Bottom window, without the counters", "delta"),
            new LightChoice("rodinhas", "Rodinhas", "Counter wheels", "volta",
                ("volta", "Tempo da volta", "Lap time"), ("velocidade", "Velocidade (sai o número de baixo do cubo)", "Speed (the number under the hub goes)"),
                ("giro", "Giro", "Revs"), ("nada", "Nada, mostra a janela", "Nothing, shows the window")),
            new LightChoice("chao", "Luz embaixo", "Light underneath", "suave", ("suave", "Suave", "Soft"), ("forte", "Forte", "Strong"), ("nada", "Nada", "None")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Blinking"), ("fixo", "Aceso, sem piscar", "Lit, no blinking")),
            new LightChoice("marcha", "Letra da marcha", "Gear lettering", "classica",
                ("classica", "A do mostrador", "The dial's"), ("fina", "Fina e alta, como a velocidade", "Thin and tall, like the speed")),
        };

        private readonly Kept _kept = new Kept(24);
        private Layer? _fog;

        // ---- Colour: one family out of the player's two ----

        private sealed class Family
        {
            /// <summary>The colour that lights, the mist's deep body, the bright heart by the needle, the shift cue's colour.</summary>
            public SKColor Base, Deep, Light, Cue;
            /// <summary>A colour already near red: before the shift it pales to a warm white instead of "warming" to the red it has.</summary>
            public bool Warm;
            public SKColor C1, C2, Hot;
        }

        private Family? _family;

        private static SKColor Rich(SKColor c, double top) => Dark(c, Kit.Clamp(1 - top / Math.Max(.01, Lum(c))));

        private Family FamilyOf(LightInk o)
        {
            if (_family != null && _family.C1 == o.C1 && _family.C2 == o.C2 && _family.Hot == o.Hot) return _family;
            // A pale first colour without hue (white, grey) leaves the mist to the second; with no hue at all it is silver.
            bool pale = Chroma(o.C1) < 40;
            var b = pale && Chroma(o.C2) >= 40 ? Blend(o.C2, o.C1, .3) : o.C1;
            var grey = Chroma(b) < 40;
            return _family = new Family
            {
                C1 = o.C1, C2 = o.C2, Hot = o.Hot, Base = b,
                Deep = grey ? Dark(b, .5) : Rich(Vivid(b), .3),
                Light = grey ? Lit(b, .2) : Blend(Vivid(b, .3), o.C2, .22),
                Warm = Close(b, o.Hot, 55) || Close(b, Alert, 30),
                Cue = Close(b, o.Hot, 30) ? Cream : o.Hot,
            };
        }

        /// <summary>Warms a colour toward the red through amber, as shift lights do (straight, a blue would pass through purple).</summary>
        private static SKColor Heat(SKColor c, Family f, LightInk o, double k)
        {
            if (k <= 0) return c;
            if (f.Warm) return Kit.Mix(c, Lit(c, .7), k);
            var amber = Kit.Mix(o.Hot, Alert, .6);
            return k < .5 ? Kit.Mix(c, amber, k * 2) : Kit.Mix(amber, o.Hot, k * 2 - 1);
        }

        // ---- The disc ----

        private static double X(double r, double a) => Cx + Math.Cos(a) * r;
        private static double Y(double r, double a) => Cy + Math.Sin(a) * r;

        private static void Ring(Ctx c, double r, double a = 0, double b = Kit.Tau)
        {
            c.BeginPath();
            c.Arc(Cx, Cy, r, a, b);
        }

        /// <summary>The lip: the frame rises under the face, from the right joint to the left.</summary>
        private static void LipEdge(Ctx c, bool from)
        {
            double s = Math.Sin(JointAngle) * 46, k = Math.Cos(JointAngle) * 46, top = Cy + Lip;
            if (from) c.MoveTo(Jx, Jy);
            c.BezierCurveTo(Jx - s, Jy + k, Cx + 108, top, Cx + 62, top);
            c.LineTo(Cx - 62, top);
            c.BezierCurveTo(Cx - 108, top, Xl + s, Jy + k, Xl, Jy);
        }

        /// <summary>The face's outline: the circle with the lip cut out at the foot; without anything in the window, the whole circle.</summary>
        private static void FaceShape(Ctx c, bool lip)
        {
            if (!lip)
            {
                c.MoveTo(Cx + Bezel, Cy);
                c.Arc(Cx, Cy, Bezel, 0, Kit.Tau);
                return;
            }
            c.MoveTo(Xl, Jy);
            c.Arc(Cx, Cy, Bezel, Math.PI - JointAngle, JointAngle + Kit.Tau);
            LipEdge(c, false);
            c.ClosePath();
        }

        /// <summary>The lip's window: between its edge and the rim.</summary>
        private static void Pane(Ctx c)
        {
            c.BeginPath();
            LipEdge(c, true);
            c.Arc(Cx, Cy, Bezel - 2, Math.PI - JointAngle, JointAngle, true);
            c.ClosePath();
        }

        /// <summary>In 3D the glass stays behind: all that lives on it moves with it (mirrored, the side changes, not the move).</summary>
        private static void Sink(Ctx c, LightInk o)
        {
            if (o.D3) c.Translate(-3 * o.Yaw, -2);
        }

        private static void Glass(Ctx c, LightInk o, bool lip, Family f)
        {
            var k = Kit.Lerp(.1, 1, Kit.Clamp(o.Shade));
            SKColor deep = Kit.Mix(Smoke, f.Deep, .12), wall = Kit.Mix(Kit.Hex("#030406"), f.Deep, .03), steel = Kit.Hex("#4a5260");
            Sink(c, o);
            // The light from above always comes from the side away from the middle of the screen.
            if (o.Mirror)
            {
                c.Translate(Wd, 0);
                c.Scale(-1, 1);
            }
            // The face: smoked glass tinted lightly by the colour, fuller by the edge where the mist lives; on it the sky's wide
            // reflection and the shadow the lip casts.
            var face = c.CreateRadialGradient(Cx, Cy, 0, Cx, Cy, Bezel);
            foreach (var (p, col, a) in new[] { (0, deep, .8), (.5, deep, .8), (.72, deep, .82), (.9, wall, .84), (1, wall, .9) }) face.Add(p, Kit.Rgba(col, a * k));
            c.Save();
            c.BeginPath();
            FaceShape(c, lip);
            c.Clip();
            c.FillStyle = face;
            c.FillRect(0, 0, Wd, Ht);
            Glow(c, Cx + 196, Cy - 70, 190, 250, Kit.Mix(Kit.Hex("#dfe6f2"), o.C2, .12), .13 * k);
            if (lip)
            {
                c.BeginPath();
                LipEdge(c, true);
                c.StrokeStyle = Kit.Rgba(Black, .075 * k);
                for (double w = 28; w > 1; w -= 3)
                {
                    c.LineWidth = w;
                    c.Stroke();
                }
            }
            c.Restore();
            // The frame: a dark wall from the rim down to the face, catching a little light near the rim.
            var q = c.CreateRadialGradient(Cx, Cy, Bezel - 70, Cx, Cy, R);
            foreach (var (p, col, a) in new[] { (0, wall, .8), (.74, wall, .88), (.9, Kit.Mix(wall, steel, .1), .88), (1, Kit.Mix(wall, steel, .3), .84) }) q.Add(p, Kit.Rgba(col, a * k));
            Ring(c, R);
            FaceShape(c, lip);
            c.FillStyle = q;
            c.Fill(true);
            // The lip is a darker body, light only on its top edge.
            if (lip)
            {
                Ring(c, Bezel);
                FaceShape(c, lip);
                c.FillStyle = Linear(c, 0, Cy + Lip, 0, Cy + Bezel, (0, Kit.Hex("#3c434f"), .5 * k), (.12, Kit.Hex("#101318"), .55 * k), (.55, Kit.Hex("#050608"), .5 * k), (1, Kit.Hex("#020203"), .35 * k));
                c.Fill(true);
            }
            c.StrokeStyle = Conic(c, -150 * Rad, Cx, Cy, (0, White, 0), (40, White, .016), (80, White, .03), (120, White, .016), (165, White, 0), (360, White, 0));
            for (double w = 13; w > 1; w -= 1.5)
            {
                c.LineWidth = w;
                Ring(c, R - 11);
                c.Stroke();
            }
            // The polished rim: dark around, one shine only, high on the right.
            var polish = new[]
            {
                (0.0, Kit.Hex("#8892a4"), .12), (40, Kit.Hex("#c4ccd8"), .28), (66, White, .8), (84, White, 1), (104, White, .6), (135, Kit.Hex("#b9c2cf"), .2),
                (200, Kit.Hex("#8892a4"), .08), (300, Kit.Hex("#8892a4"), .05), (360, Kit.Hex("#8892a4"), .12),
            };
            var soft = Array.ConvertAll(polish, s => (s.Item1, s.Item2, s.Item3 * .38));
            c.LineWidth = 4.6;
            c.StrokeStyle = Conic(c, -150 * Rad, Cx, Cy, soft);
            Ring(c, R - 2.6);
            c.Stroke();
            c.LineWidth = 1.6;
            c.StrokeStyle = Conic(c, -150 * Rad, Cx, Cy, polish);
            Ring(c, R - 1.6);
            c.Stroke();
            // The face's colour reflected, at the top only.
            var shine = Lit(f.Base, .3);
            c.LineWidth = 1.2;
            c.StrokeStyle = Conic(c, -165 * Rad, Cx, Cy, (0, f.Base, 0), (45, shine, .3), (105, shine, .38), (150, f.Base, 0), (360, f.Base, 0));
            Ring(c, R + .6, -165 * Rad, -15 * Rad);
            c.Stroke();
            // The inner edge.
            c.StrokeStyle = Conic(c, 30 * Rad, Cx, Cy, (0, White, .03), (100, White, .16), (190, White, .05), (300, White, .02), (360, White, .03));
            Ring(c, Bezel + .4, (lip ? 123 : 0) * Rad, (lip ? 417 : 360) * Rad);
            c.Stroke();
            if (!lip) return;
            // The lip's edge: a fine thread that fades at the shoulders, wider and brighter in the middle.
            c.BeginPath();
            LipEdge(c, true);
            c.LineWidth = 1.1;
            SKColor edge = Kit.Hex("#cfd6e0"), mid = Kit.Hex("#dfe5ee");
            c.StrokeStyle = Linear(c, Xl, 0, Jx, 0, (0, edge, .06), (.25, mid, .24), (.5, White, .6), (.75, mid, .24), (1, edge, .06));
            c.Stroke();
            c.LineWidth = 2.6;
            c.StrokeStyle = Linear(c, Cx - 84, 0, Cx + 84, 0, (0, White, 0), (.5, White, .5), (1, White, 0));
            c.Stroke();
        }

        /// <summary>The hub: a dark piece laid on the glass, with a shadow of its own.</summary>
        private static void Hub(Ctx c, LightInk o)
        {
            var k = Kit.Lerp(.16, 1, Kit.Clamp(o.Shade));
            Sink(c, o);
            var s = c.CreateRadialGradient(Cx, Cy + 5, HubR - 12, Cx, Cy + 5, HubR + 24);
            foreach (var (p, a) in new[] { (0, .6), (.35, .48), (.62, .22), (.84, .05), (1, 0) }) s.Add(p, Kit.Rgba(Black, a * k));
            Ring(c, HubR + 30);
            c.FillStyle = s;
            c.Fill();
            // No colour passes under it.
            c.Composite = "destination-out";
            Ring(c, HubR);
            c.FillStyle = Kit.Rgba(Black, .75 * k);
            c.Fill();
            c.Composite = "source-over";
            Ring(c, HubR);
            c.FillStyle = Linear(c, 0, Cy - HubR, 0, Cy + HubR, (0, Kit.Hex("#1e232c"), .9 * k), (.3, Kit.Hex("#0d1016"), .86 * k), (1, Kit.Hex("#050609"), .9 * k));
            c.Fill();
            Ring(c, HubR - .7);
            c.LineWidth = 1.3;
            c.StrokeStyle = Linear(c, 0, Cy - HubR, 0, Cy + HubR, (0, White, .22), (.35, White, .04), (1, White, .07));
            c.Stroke();
        }

        /// <summary>The light under the disc: a halo on the lower half only, a pool on the ground and a contact shadow.</summary>
        private static void Floor(Ctx c, LightInk o, SKColor col)
        {
            double f = o["chao"] == "forte" ? 1 : .3, y = Cy + R + 10;
            var h = c.CreateRadialGradient(Cx, Cy + 26, R - 34, Cx, Cy + 26, R + 34);
            foreach (var (p, a) in new[] { (0, 0), (.42, .3), (.6, .16), (.8, .05), (1, 0) }) h.Add(p, Kit.Rgba(col, a * f));
            c.FillStyle = h;
            c.FillRect(0, 0, Wd, Ht);
            c.Composite = "destination-in";
            c.FillStyle = Linear(c, 0, Cy, 0, Cy + R, (0, Black, 0), (1, Black, 1));
            c.FillRect(0, 0, Wd, Ht);
            c.Composite = "source-over";
            Glow(c, Cx, y, 290, 34, Rich(col, .42), .85 * f, .9);
            Glow(c, Cx, y + 3, 210, 24, col, .6 * f, 1.1);
            Glow(c, Cx, y + 4, 120, 12, Lit(col, .3), .3 * f, 1.2);
            Glow(c, Cx, y - 10, 150, 13, Black, .36, 1);
            // Not behind the glass: the road shows there.
            c.Composite = "destination-out";
            c.FillStyle = Linear(c, 0, Cy, 0, Cy + R, (0, Black, 0), (1, Black, 1));
            Ring(c, R);
            c.Fill();
            c.Composite = "source-over";
        }

        // ---- The mist: the colour lives on the edge and turns to smoke toward the hub ----

        /// <summary>
        /// Along the revs it thickens to a little before the needle, where a brighter cloud follows the tip, and passes it fading
        /// slowly. Painted small, since it is soft. <paramref name="warm"/> (0 to 1) warms the tip before the shift; at the
        /// shift (<paramref name="full"/>) the mist becomes a hot ring on the edge only.
        /// </summary>
        private void Wash(Ctx c, LightInk o, Family f, double an, bool lip, double warm, bool full)
        {
            const int n = 150;
            const double u = n / Wd, m = n / 2.0;
            var fog = _fog ??= new Layer(n, n);
            fog.Wipe();
            var g = fog.C;
            g.Composite = "source-over";
            var r = g.CreateRadialGradient(m, m, 0, m, m, Bezel * u + 1);
            foreach (var (p, a) in full ? DepthHot : Depth) r.Add(p, Kit.Rgba(Black, a));
            g.FillStyle = r;
            g.FillRect(0, 0, n, n);
            double d = full ? Sweep / Rad : (an - A0) / Rad, s0 = 26, over = full ? 0 : Kit.Clamp((A0 + Sweep - an) / Rad + 20, 20, 72);
            SKColor deep = full ? Dark(Vivid(o.Hot), .3) : f.Deep, near = full ? o.Hot : f.Light;
            SKColor Tip(double x) => Heat(near, f, o, warm * (1 - Smooth(x, 0, 46)));
            // x: degrees behind the needle. The colour pales near it; the strength grows to about 22 degrees before it and
            // eases at the needle itself, for the light to pass through it without a step.
            SKColor Col(double x) => Kit.Mix(Tip(x), deep, Smooth(x, 6, 150));
            double Al(double x) => full ? .86 : Kit.Lerp(.36, .96, Math.Pow(1 - Smooth(x, 22, 200), 1.3)) * Kit.Lerp(.7, 1, Smooth(x, 0, 24));
            var stops = new List<(double, SKColor, double)> { (0, deep, 0) };
            for (var i = 0; i <= 12; i++)
            {
                var x = d * (1 - i / 12.0);
                stops.Add((s0 + d - x, Col(x), Al(x) * (full ? 1 : Kit.Lerp(.5, 1, Smooth(i / 12.0, 0, .4)))));
            }
            for (var i = 1; i <= 8; i++) stops.Add((s0 + d + over * i / 8, Col(0), Al(0) * Math.Pow(.5 + .5 * Math.Cos(Math.PI * i / 8), 1.25)));
            stops.Add((360, deep, 0));
            g.Composite = "source-in";
            g.FillStyle = Conic(g, A0 - s0 * Rad, m, m, stops.ToArray());
            g.FillRect(0, 0, n, n);
            // The bright cloud that follows the tip, halfway along the radius, and a touch of the second colour in the air near the hub.
            g.Composite = "source-atop";
            if (!full && d > 4)
            {
                var a = an - Math.Min(20, d * .45) * Rad;
                Glow(g, m + Math.Cos(a) * 150 * u, m + Math.Sin(a) * 150 * u, 118 * u, 118 * u, Lit(Tip(0), .12), .42, 1.1);
            }
            var q = g.CreateRadialGradient(m, m, HubR * u, m, m, 200 * u);
            var air = full ? o.Hot : Blend(f.Deep, o.C2, .5);
            foreach (var (p, a) in new[] { (0, .22), (.6, .1), (1, 0) }) q.Add(p, Kit.Rgba(air, a));
            g.FillStyle = q;
            g.FillRect(0, 0, n, n);
            g.Composite = "source-over";
            c.Save();
            c.BeginPath();
            FaceShape(c, lip);
            c.Clip();
            c.ImageSmoothing = true;
            c.DrawImage(fog, 0, Cy - Cx, Wd, Wd);
            c.Restore();
        }

        // ---- Ticks: one every 100 rpm, larger every 500, and one exactly where the red zone starts ----

        private static void Ticks(Ctx c, LightState t, LightInk o, bool on)
        {
            var list = new List<(double rpm, int k)> { (t.Red, 2) };
            for (double r = 0; r <= t.MaxRpm + 1; r += 100)
                if (Math.Abs(r - t.Red) > 40) list.Add((r, r % 1000 != 0 ? r % 500 != 0 ? 0 : 1 : 2));
            double[] inner = { 6.5, 16, 19 }, width = { 1.2, 2, 2.6 };
            foreach (var (r, k) in list)
            {
                var a = A0 + Sweep * r / t.MaxRpm;
                var hot = r >= t.Red;
                double from = k > 0 ? TickR : TickR - 1, to = TickR - inner[k];
                var col = hot ? Lit(o.Hot, on ? .3 : .1) : o.Ink;
                c.LineWidth = width[k];
                c.StrokeStyle = Kit.Rgba(col, k > 0 ? on ? 1 : hot ? .95 : .62 : on ? .72 : hot ? .6 : .36);
                c.BeginPath();
                c.MoveTo(X(from, a), Y(from, a));
                c.LineTo(X(to, a), Y(to, a));
                c.Stroke();
            }
        }

        // ---- Text: one condensed letter, in fixed places ----

        /// <summary>Centred on (x, y) by the height of its figures; from one colour at the top to <paramref name="to"/> at the foot.</summary>
        private static void Write(Ctx c, string s, double x, double y, double size, SKColor colour, SKColor? to = null, int weight = 300, double alpha = 1,
                                  double max = 0, string align = "center", string font = Face, double stretch = 1)
        {
            c.Save();
            c.Translate(x, y);
            c.Font(weight, size, font);
            c.TextAlign = align;
            c.LetterSpacing = 0;
            var h = c.Ascent("0");
            var w = max > 0 ? c.MeasureText(s) * stretch : 0;
            if (max > 0 && w > max) c.Scale(max / w, max / w);
            if (stretch != 1) c.Scale(stretch, 1);
            if (to is SKColor foot && foot != colour) c.FillStyle = Linear(c, 0, -h / 2, 0, h / 2, (0, colour, alpha), (1, foot, alpha));
            else c.FillStyle = Kit.Rgba(colour, alpha);
            c.FillText(s, 0, h / 2);
            c.Restore();
        }

        private static double Cell(char ch) => ch >= '0' && ch <= '9' ? .5 : ch == '+' || ch == '−' || ch == '–' ? .44 : ch == '°' || ch == 'ª' ? .34 : .23;

        private static double Long(string s)
        {
            double sum = 0;
            foreach (var ch in s) sum += Cell(ch);
            return sum;
        }

        private static void Cells(Ctx c, string s, double x, double y, double size, SKColor colour, int weight)
        {
            x -= Long(s) * size / 2;
            foreach (var ch in s)
            {
                var w = Cell(ch) * size;
                Write(c, ch.ToString(), x + w / 2, y, size, colour, weight: weight);
                x += w;
            }
        }

        /// <summary>The thin letter: Big Shoulders Display when the app carries it, else Barlow Condensed narrowed to its width.</summary>
        private static (string font, int weight, double stretch) ThinFace() =>
            Faces.Has(Shoulders, 200) ? (Shoulders, 200, 1) : (Face, 300, .74);

        /// <summary>Just before it gains a figure (99 to 100) the number slides to its new place: it never jumps.</summary>
        /// <param name="pitch">Each figure's place, as a share of the letter's height.</param>
        private static void Speed(Ctx c, double v, double x, double y, double size, SKColor colour, double alpha, double pitch)
        {
            v = Kit.Clamp(v, 0, 999);
            var s = Int(v);
            var n = s.Length;
            var ten = Math.Pow(10, n);
            var slide = n < 3 ? Smooth(v, ten - 1.1, ten - .5) / 2 : 0;
            var (font, weight, stretch) = ThinFace();
            for (var i = 0; i < n; i++) Write(c, s[i].ToString(), x + (i - (n - 1) / 2.0 + slide) * size * pitch, y, size, colour, weight: weight, alpha: alpha, font: font, stretch: stretch);
        }

        // ---- What lives on the lip ----

        /// <summary>Without a lap going (free roam), the wheels give way to the window's piece.</summary>
        private static string Reels(LightState t, LightInk o) => o["rodinhas"] == "volta" && t.LapTime == null ? "nada" : o["rodinhas"];

        /// <summary>A counter wheel, or a sign between two (<see cref="Sign"/> not null).</summary>
        private struct Reel
        {
            public string? Sign;
            /// <summary>Its count, how many figures it has, the last share of the count in which it turns (all turn together), its brightness.</summary>
            public double V, Low, Dim;
            public int Base;
            /// <summary>The front place: empty while the number has not reached it (no ghost zero).</summary>
            public bool Lead;
        }

        private static Reel Set(double v, double unit, int @base, double low, double dim = 1, bool lead = false) =>
            new Reel { V = v / unit, Base = @base, Low = low / unit, Dim = dim, Lead = lead };

        private static Reel Mark(string sign) => new Reel { Sign = sign };

        private static List<Reel> Wheels(LightState t, LightInk o, string id)
        {
            var list = new List<Reel>();
            if (id == "volta")
            {
                // As the game's clock: 0:41,3; past 10 minutes, 10:41.
                var s = Math.Max(0, t.LapTime ?? 0);
                if (s < 600) list.AddRange(new[] { Set(s, 60, 10, .1), Mark(":"), Set(s, 10, 6, .1), Set(s, 1, 10, .1), Mark(Kit.Portuguese ? "," : "."), Set(s, .1, 10, .02, .62) });
                else list.AddRange(new[] { Set(s, 600, 10, .1), Set(s, 60, 10, .1), Mark(":"), Set(s, 10, 6, .1), Set(s, 1, 10, .1) });
                return list;
            }
            if (id == "giro")
            {
                // As an odometer: each place turns only while the one behind goes from 9 to 0.
                if (t.MaxRpm >= 10000) list.Add(Set(t.Rpm, 10000, 10, 1, 1, true));
                foreach (var u in new[] { 1000, 100, 10 }) list.Add(Set(t.Rpm, u, 10, 1, 1, u == 1000));
                list.Add(Set(t.Rpm, 1, 10, 1, .62));
                return list;
            }
            var v = Kit.Clamp(t.Speed * o.Unit, 0, 999) + .5;
            foreach (var u in new[] { 100, 10, 1 }) list.Add(Set(v, u, 10, .35, 1, u > 1));
            return list;
        }

        private static double[] Places(List<Reel> list)
        {
            double w = 0;
            foreach (var q in list) w += q.Sign != null ? SlotSep : SlotStep;
            var x = Cx - w / 2;
            var at = new double[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                var s = list[i].Sign != null ? SlotSep : SlotStep;
                at[i] = x + s / 2;
                x += s;
            }
            return at;
        }

        /// <summary>One deep strip, like a dash counter: the drums are lighter glass in the middle, apart by a dark gap, without boxes.</summary>
        private static void Drums(Ctx c, List<Reel> list, LightInk o)
        {
            var xs = Places(list);
            double x0 = xs[0] - SlotStep / 2 - 5, x1 = xs[xs.Length - 1] + SlotStep / 2 + 5, y0 = Win - SlotH / 2 - 4, h = SlotH + 8;
            c.BeginPath();
            c.RoundRect(x0, y0, x1 - x0, h, 6);
            c.FillStyle = Linear(c, 0, y0, 0, y0 + h, (0, Black, .62), (.5, Kit.Hex("#05070a"), .5), (1, Black, .58));
            c.Fill();
            c.LineWidth = 1;
            c.StrokeStyle = Linear(c, 0, y0, 0, y0 + h, (0, Black, .5), (.6, White, 0), (1, White, .13));
            c.Stroke();
            const double top = Win - SlotH / 2;
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Sign != null) continue;
                c.FillStyle = Linear(c, 0, top, 0, top + SlotH, (0, White, 0), (.3, White, .055), (.5, White, .085), (.72, White, .05), (1, White, 0));
                c.FillRect(xs[i] - SlotW / 2, top, SlotW, SlotH);
            }
            // The drums' curve.
            c.FillStyle = Linear(c, 0, y0, 0, y0 + h, (0, Black, .55), (.2, Black, 0), (.8, Black, 0), (1, Black, .45));
            c.FillRect(x0 + 1, y0 + 1, x1 - x0 - 2, h - 2);
            for (var i = 0; i < list.Count; i++)
            {
                var q = list[i];
                if (q.Sign != null)
                {
                    Write(c, q.Sign, xs[i], Win - (q.Sign == ":" ? 1 : 0), 28, o.Ink, alpha: .62);
                    continue;
                }
                // Still nearly all the time; it turns at the end of its count.
                var whole = Math.Floor(q.V + 1e-6);
                double f = q.V - whole, p = q.Low > 0 ? Smooth(f, 1 - Math.Min(1, q.Low), 1) : 0, pitch = SlotH * .9;
                c.Save();
                c.BeginPath();
                c.Rect(xs[i] - SlotW / 2, top, SlotW, SlotH);
                c.Clip();
                foreach (var (m, y) in new[] { (whole, -p), (whole + 1, 1 - p) })
                {
                    if (!(Math.Abs(y) < .98) || (q.Lead && m == 0)) continue;
                    // It lies down and darkens as it goes round the drum.
                    c.Save();
                    c.Translate(xs[i], Win + y * pitch);
                    c.Scale(1, Math.Cos(y * 1.2));
                    var figure = ((long)m % q.Base).ToString(CultureInfo.InvariantCulture);
                    Write(c, figure, 0, 0, 31, o.Ink, weight: 400, alpha: .94 * q.Dim * (1 - .75 * Math.Abs(y)));
                    c.Restore();
                }
                c.Restore();
            }
        }

        /// <summary>What the window writes for a piece, in the dial's letter, with a thread of its value underneath.</summary>
        private sealed class Shown
        {
            public string S = "";
            public string U = "";
            public SKColor? Col;
            public double? Bar, Mid;
        }

        private static Shown? Show(string id, LightState t, LightInk o)
        {
            switch (id)
            {
                case "delta":
                    if (!(t.Delta is double d)) return new Shown { S = Kit.Gap(null, o) };
                    var zero = Kit.GapIsZero(d, o);
                    return new Shown { S = Kit.Gap(d, o), Col = zero ? (SKColor?)null : Kit.GapColour(d, o, o.Ink), Mid = Kit.Clamp(d, -1, 1) };
                case "volta":
                    return t.LapTime is double lap ? new Shown { S = Kit.Clock(lap), Bar = Kit.Clamp(t.Prog) } : new Shown { S = "–" };
                case "potencia":
                    return new Shown { S = Int(t.Power), U = o.PowerName, Bar = t.PowerMax > 0 ? t.Power / t.PowerMax : 0 };
                case "turbo":
                    return t.BoostMax > 0 ? new Shown { S = Kit.Fixed(t.Boost, o.BoostPlaces), U = o.BoostName, Bar = t.Boost / t.BoostMax } : Show("potencia", t, o);
                case "giro":
                    return new Shown { S = Grouped(Math.Round(t.Rpm / 10) * 10), U = "rpm" };
                case "velocidade":
                    return new Shown { S = Int(t.Speed * o.Unit), U = o.UnitName };
                case "marcha":
                    return new Shown { S = t.Gear + (Kit.Portuguese && t.GearNumber > 0 ? "ª" : ""), U = Kit.Say("marcha", "gear") };
                case "forcag":
                    var gee = Math.Sqrt(t.Gx * t.Gx + t.Gz * t.Gz);
                    return new Shown { S = Kit.Fixed(gee, 1), U = "g", Bar = gee / 1.6 };
                case "drift":
                    return new Shown { S = Int(Math.Abs(t.Drift)) + "°", Mid = Kit.Clamp(t.Drift / 60, -1, 1) };
                case "inclinacao":
                    var b = t.Bank;
                    return new Shown { S = (Math.Abs(b) < .5 ? "" : b < 0 ? "−" : "+") + Int(Math.Abs(b)) + "°", Mid = Kit.Clamp(b / 12, -1, 1) };
                default:
                    return null;
            }
        }

        private static void WindowLight(Ctx c, LightState t, LightInk o, Family f)
        {
            var id = o["janela"];
            const double y = Win + 24, half = 62;
            var rail = Kit.Rgba(o.Ink, .2);
            void Run(double x0, double x1, SKColor col, double h = 2.6)
            {
                if (Math.Abs(x1 - x0) < 1) return;
                c.FillStyle = Linear(c, x0, 0, x1, 0, (0, col, .35), (.7, col, 1), (1, Lit(col, .7), 1));
                c.FillRect(Math.Min(x0, x1), y - h / 2, Math.Abs(x1 - x0), h);
            }
            if (id == "pedais")
            {
                foreach (var (d, v, col) in new[] { (-1.0, t.Brk, o.Hot), (1.0, t.Thr, f.Base) })
                {
                    const double y0 = Win - 4;
                    c.FillStyle = rail;
                    c.FillRect(d < 0 ? Cx - 84 : Cx + 5, y0 - 6, 79, 12);
                    var w = 79 * Kit.Clamp(v);
                    if (!(w > 1)) continue;
                    c.FillStyle = Linear(c, Cx + d * 5, 0, Cx + d * (5 + w), 0, (0, col, .5), (.8, col, 1), (1, Lit(col, .6), 1));
                    c.FillRect(d < 0 ? Cx - 5 - w : Cx + 5, y0 - 6, w, 12);
                }
                return;
            }
            var q = Show(id, t, o);
            if (q == null)
            {
                // Drawn pieces (radar, minimap): the window's size, never past its edge or the rim.
                c.Save();
                Pane(c);
                c.Clip();
                Kit.Piece(c, id, Cx - 104, Cy + Lip - 8, 208, 86, t, o.With(Face), "s7");
                c.Restore();
                return;
            }
            if (q.Bar == null && q.Mid == null) return;
            c.FillStyle = rail;
            c.FillRect(Cx - half, y - .7, 2 * half, 1.4);
            if (q.Bar is double bar) Run(Cx - half, Cx - half + 2 * half * Kit.Clamp(bar), f.Base);
            else
            {
                Run(Cx, Cx + half * q.Mid!.Value, q.Col ?? f.Base);
                c.FillStyle = Kit.Rgba(o.Ink, .9);
                c.FillRect(Cx - .9, y - 4, 1.8, 8);
            }
        }

        private static void WindowText(Ctx c, LightState t, LightInk o)
        {
            var q = Show(o["janela"], t, o);
            if (q == null) return;
            var bare = q.Bar == null && q.Mid == null;
            double y = Win + (bare ? 0 : -5), size = 38, unit = 29 * o.TextScale, w = 0;
            if (q.U.Length > 0)
            {
                c.Save();
                c.Font(300, unit, Face);
                w = c.MeasureText(q.U) + 8;
                c.Restore();
            }
            var l = Long(q.S) * size;
            Cells(c, q.S, Cx - w / 2, y, size, q.Col is SKColor col ? Lit(col, .25) : o.Ink, 400);
            if (q.U.Length > 0) Write(c, q.U, Cx + (l - w) / 2 + 8, y + 2, unit, o.Ink, alpha: .7, align: "left");
        }

        // ---- The picture ----

        private static (double x, double y) LampAt(int i)
        {
            var a = (-90 + (i - 1) * 36) * Rad;
            return (X(LampR, a), Y(LampR, a));
        }

        private static readonly string[] LampNames = { "TC", "ABS", "STAB" };

        private static bool LampOn(LightState t, LightInk o, int i) => i == 0 ? o.Tc(t) : i == 1 ? o.Abs(t) : o.Stab(t);

        public override void Draw(LightLayer layer, Ctx c, LightState state, LightInk o)
        {
            var t = Sound(state);
            double max = t.MaxRpm, an = A0 + Sweep * t.Rpm / max, ar = A0 + Sweep * t.Red / max, a1 = A0 + Sweep;
            var f = FamilyOf(o);
            var spin = Reels(t, o);
            var lip = spin != "nada" || o["janela"] != "vazio";
            // The shift cue: one sign only, in the red zone's colour (cream when the player's colour is already red): the mist
            // becomes a hot ring, the edge's light and the hub's ring light in it and, blinking, only those two threads alternate with cream.
            var full = t.ShiftNow;
            var flash = full && o["troca"] != "fixo" && Math.Floor(t.Time * 8) % 2 == 0;
            var cue = flash ? f.Cue == Cream ? o.Hot : Cream : f.Cue;
            var warm = full ? 0 : Smooth(t.Shift, .6, 1);
            var needle = Blend(f.Base, o.C2, .55);
            var tip = Heat(needle, f, o, warm);
            var yaw = o.D3 ? o.Yaw : 0;

            if (layer == LightLayer.Back)
            {
                if (o["chao"] != "nada") Put(c, _kept.Get(c, g => Floor(g, o, f.Base), "floor", f.Base, o.C2, o["chao"]));
                Put(c, _kept.Get(c, g => Glass(g, o, lip, f), "glass", o.C1, o.C2, o.Hot, o.Shade, o.Mirror, yaw, lip));
                c.Save();
                Sink(c, o);
                Wash(c, o, f, an, lip, warm, full);
                // The needle's shadow on the glass, on the side already passed.
                c.FillStyle = Conic(c, an, Cx, Cy, (0, Black, 0), (355, Black, 0), (357.5, Black, .1), (359.3, Black, .26), (360, Black, .32));
                c.BeginPath();
                c.Arc(Cx, Cy, Edge - 2, an - 5 * Rad, an);
                c.Arc(Cx, Cy, HubR - 2, an, an - 5 * Rad, true);
                c.Fill();
                c.Restore();
                Put(c, _kept.Get(c, g => Hub(g, o), "hub", o.Shade, yaw));
                // The wheels are printed deep in the lip: they live on the glass and move with it in 3D.
                if (spin != "nada")
                {
                    c.Save();
                    Sink(c, o);
                    Drums(c, Wheels(t, o, spin), o);
                    c.Restore();
                }
                else if (lip && o.D3)
                {
                    c.Save();
                    Sink(c, o);
                    WindowLight(c, t, o, f);
                    WindowText(c, t, o);
                    c.Restore();
                }
                return;
            }

            if (layer == LightLayer.Light)
            {
                void Part(bool on, double a, double b)
                {
                    if (b <= a) return;
                    c.Save();
                    c.BeginPath();
                    c.MoveTo(Cx, Cy);
                    c.Arc(Cx, Cy, R, a, b);
                    c.ClosePath();
                    c.Clip();
                    Put(c, _kept.Get(c, g => Ticks(g, t, o, on), on ? "ticksOn" : "ticksOff", o.Ink, o.Hot, max, t.Red));
                    c.Restore();
                }
                // Right by the needle there is no tick: one light only.
                Part(true, A0 - .05, an - .045);
                Part(false, an + .045, a1 + .05);
                Gradient Along(double from, double to, (double p, SKColor col, double a)[] list, SKColor after)
                {
                    var d = (to - from) / Rad;
                    var stops = new List<(double, SKColor, double)>();
                    foreach (var (p, col, a) in list) stops.Add((p * d, col, a));
                    stops.Add((d + .01, after, 1));
                    stops.Add((360, after, 1));
                    return Conic(c, from, Cx, Cy, stops.ToArray());
                }
                if (full)
                {
                    // The whole edge lights in the cue's colour, with a bright core.
                    c.LineWidth = 5;
                    c.StrokeStyle = cue;
                    Ring(c, Edge + .5, A0, a1);
                    c.Stroke();
                    c.LineWidth = 1.6;
                    c.StrokeStyle = Lit(cue, .7);
                    Ring(c, Edge + 2.6, A0, a1);
                    c.Stroke();
                }
                else if (an > A0 + .004)
                {
                    // The edge's light up to the needle; inside the red zone, red.
                    var to = Math.Min(an, ar);
                    var end = an > ar ? f.Base : tip;
                    c.LineWidth = 5;
                    c.StrokeStyle = Along(A0, to, new[] { (0.0, Dark(f.Base, .25), .55), (.5, f.Base, .85), (.85, f.Base, 1), (1, end, 1) }, end);
                    Ring(c, Edge + .5, A0, to);
                    c.Stroke();
                    c.LineWidth = 1.8;
                    c.StrokeStyle = Along(A0, to, new[] { (0.0, Lit(f.Base, .3), .15), (.6, Lit(f.Base, .4), .5), (.9, Lit(f.Base, .7), .9), (1, White, 1) }, White);
                    Ring(c, Edge + 2.6, A0, to);
                    c.Stroke();
                    if (an > ar)
                    {
                        c.LineWidth = 5;
                        c.StrokeStyle = o.Hot;
                        Ring(c, Edge + .5, ar, an);
                        c.Stroke();
                        c.LineWidth = 1.8;
                        c.StrokeStyle = Lit(o.Hot, .6);
                        Ring(c, Edge + 2.6, ar, an);
                        c.Stroke();
                    }
                }
                // The red zone: a thread on the edge with a bright core that livens toward the shift; it reads as red light, not paint, over any mist.
                c.LineWidth = 3;
                c.StrokeStyle = Kit.Rgba(o.Hot, Kit.Lerp(.65, 1, t.Shift));
                Ring(c, Edge + 1.5, ar, a1);
                c.Stroke();
                c.LineWidth = 1;
                c.StrokeStyle = Kit.Rgba(Lit(o.Hot, .55), Kit.Lerp(.35, .8, t.Shift));
                c.Stroke();
                // The needle: a thread of light from under the hub's ring, thinning to the edge; white core.
                c.Save();
                c.Translate(Cx, Cy);
                c.Rotate(an);
                const double r1 = Edge + 3.5;
                SKColor body = full ? Lit(o.Hot, .35) : needle, point = full ? White : tip;
                c.FillStyle = Linear(c, RingR, 0, r1, 0, (0, body, .75), (.55, body, 1), (.9, point, 1), (1, Lit(point, .5), 1));
                c.BeginPath();
                c.MoveTo(RingR, -1.4);
                c.LineTo(r1, -.6);
                c.LineTo(r1, .6);
                c.LineTo(RingR, 1.4);
                c.Fill();
                c.FillStyle = Linear(c, RingR, 0, r1, 0, (0, White, .35), (.7, White, .85), (1, White, 1));
                c.FillRect(RingR, -.4, r1 - RingR, .8);
                c.Restore();
                // The hub's ring, over the needle's root.
                c.LineWidth = full ? 3.6 : 2.4;
                if (full) c.StrokeStyle = cue;
                else c.StrokeStyle = Linear(c, 0, Cy - HubR, 0, Cy + HubR, (0, Lit(needle, .75), 1), (.1, Blend(f.Base, o.C2, .4), 1), (.55, f.Base, .95), (1, Dark(f.Base, .4), .9));
                Ring(c, RingR);
                c.Stroke();
                // Assists acting: a soft amber glow behind the tag.
                for (var i = 0; i < 3; i++)
                {
                    if (!LampOn(t, o, i)) continue;
                    var (x, y) = LampAt(i);
                    Glow(c, x, y, 46, 30, Alert, .26);
                }
                if (spin == "nada" && lip && !o.D3) WindowLight(c, t, o, f);
                return;
            }

            // In 3D this layer moves more than the others: half of it is taken back, and nothing touches the ticks.
            if (o.D3) c.Translate(4 * yaw, 5);
            var tint = Kit.Mix(o.Ink, f.Light, .14);
            var count = Kit.Thousands(t);
            for (var n = 0; n < count; n++)
            {
                var r = n * 1000.0;
                if (r > max) continue;
                var a = A0 + Sweep * r / max;
                double rn = NumR - (o.D3 ? 4 : 0), past = Smooth(t.Rpm - r, -900, 0);
                var label = n.ToString(CultureInfo.InvariantCulture);
                if (r >= t.Red) Write(c, label, X(rn, a), Y(rn, a), 34, Lit(o.Hot, .22), weight: 400);
                else Write(c, label, X(rn, a), Y(rn, a), 34, Kit.Mix(tint, o.Ink, past), alpha: Kit.Lerp(.6, .96, past));
            }
            // The owner, 2026-12-21: a smaller gear and hub, a bigger speed.
            // The hub is the gear's only; the speed sits under it, the number only, thin and tall. With the wheels on the speed,
            // only their unit stays there.
            var gear = full ? Lit(o.Hot, .15) : o.Ink;
            var foot = full ? gear : Kit.Mix(o.Ink, f.Light, .1);
            if (o["marcha"] == "fina")
            {
                var (font, weight, stretch) = ThinFace();
                Write(c, t.Gear, Cx, Cy + 2, 108, gear, foot, weight, max: 94, font: font, stretch: stretch);
            }
            else Write(c, t.Gear, Cx, Cy + 2, 92, gear, foot, max: 94);
            if (spin == "velocidade") Write(c, o.UnitName, Cx, Cy + 112, 28 * o.TextScale, Kit.Mix(o.Ink, f.Light, .2), alpha: .66);
            else Speed(c, t.Speed * o.Unit, Cx, Cy + 120, 106, o.Ink, .96, .34);
            // The assists: they exist only while they act, each in its place on the top arc. A pill of dark glass with the amber
            // thread and letter lit, which stands apart from any mist and goes over the needle.
            for (var i = 0; i < 3; i++)
            {
                if (!LampOn(t, o, i)) continue;
                var a = (-90 + (i - 1) * 36) * Rad;
                var (x, y) = LampAt(i);
                c.Save();
                c.Translate(x, y);
                c.Rotate(a + Math.PI / 2);
                c.Font(400, 27, Face);
                var w = c.MeasureText(LampNames[i]) + 22;
                c.BeginPath();
                c.RoundRect(-w / 2, -19, w, 38, 19);
                c.FillStyle = Kit.Rgba(Kit.Hex("#07090c"), .82);
                c.Fill();
                c.LineWidth = 1.4;
                c.StrokeStyle = Kit.Rgba(Alert, .95);
                c.Stroke();
                Write(c, LampNames[i], 0, 0, 27, Lit(Alert, .3), weight: 400);
                c.Restore();
            }
            if (spin == "nada" && lip && !o.D3) WindowText(c, t, o);
            if (Kit.ShowsGhost(t, o)) Ghost(c, t, t.Marks!, o);
        }

        /// <summary>
        /// The ghost's marks, as on the other speedometers: a tip on the rim at its revs, its gear on a tag in the hub and its
        /// speed beside ours.
        /// </summary>
        private static void Ghost(Ctx c, LightState t, LightGhostMarks g, LightInk o)
        {
            var a = A0 + Sweep * Kit.Clamp(g.Rpm / t.MaxRpm);
            Kit.GhostTip(c, X(Bezel - 1, a), Y(Bezel - 1, a), -Math.Cos(a), -Math.Sin(a), 15, o);
            Kit.GhostGear(c, g.Gear, Cx + 40, Cy - 38, 20, o);
            Kit.GhostText(c, Int(Kit.Clamp(g.Speed * o.Unit, 0, 999)), Cx + 66, Cy + 146, 26, o, "left", Face);
        }
    }
}
