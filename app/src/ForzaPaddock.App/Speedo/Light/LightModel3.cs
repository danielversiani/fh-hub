using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Speedometer 3 (2026-12-20): a brow of light that fills from its tips to the middle, where the two sides meet at the
    /// shift point; the speed on the left, the gear on the right and the ghost radar between them. Ported line by line from
    /// the mock-up the owner approved (s3.js). Its big soft parts go straight to the pixels, so it expects what
    /// <see cref="LightComposer"/> gives it: a whole layer of its own, upright, without a clip, and the back one empty.
    /// </summary>
    internal sealed class BrowModel : LightModel
    {
        private const double Wide = 1200, High = 434, Cx = Wide / 2;
        /// <summary>Half the brow's width, and how many blades each side has.</summary>
        private const double Half = 562;
        private const int Blades = 66;
        /// <summary>Where the speed, the gear and the delta line go, and the radar's box.</summary>
        private const double SpeedX = 248, GearX = 926, Axis = 262, DeltaY = 355, DeltaHalf = 116;
        private const double BoxX = Cx - 240, BoxY = 119, BoxW = 480, BoxH = 236;
        private const string Face = "Rajdhani", MiddleKey = "meio", CueKey = "troca", NumbersKey = "numeros", FrameKey = "moldura";

        private static readonly SKColor White = SKColors.White, Black = SKColors.Black;
        private static readonly SKColor Night = Kit.Hex("#080a14"), Cream = Kit.Hex("#fff1e6"), Alert = Kit.Hex("#ffb02e"), OnAlert = Kit.Hex("#1b1206");

        public override int Id => 3;
        public override string Name => Kit.Say("Monocelha", "Brow");
        public override double W => Wide;
        public override double H => High;
        public override (double x, double y, double w) Place => (.5, .64, .32);
        public override (double light, double front) Bloom => (.5, .4);
        public override string C1 => "#6a94ff";
        public override string C2 => "#ffab90";
        public override string Hot => "#ff2438";
        public override LightChoice[] Choices { get; } =
        {
            new LightChoice(MiddleKey, "Meio", "Middle", "radar"),
            new LightChoice(CueKey, "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Flashing"), ("fixo", "Aceso, sem piscar", "Lit, not flashing")),
            new LightChoice(NumbersKey, "Números do giro", "Rev numbers", "todos", ("todos", "Todos", "All"), ("perto", "Só perto do giro", "Only near the revs"), ("nenhum", "Nenhum", "None")),
            new LightChoice(FrameKey, "Moldura", "Frame", "sim", ("sim", "Fios de luz", "Threads of light"), ("nao", "Sem moldura", "No frame")),
        };

        private readonly RadarPiece _radar = new RadarPiece();

        // ---- The three layers ----

        /// <summary>What the layers need to know, checked: the game may send a car without an engine, or no car.</summary>
        private struct Moment
        {
            public double Max, Red, Rpm, Now, Shift;
            public bool Full, Flash, Framed;
            public string Middle;
            /// <summary>The delta under the radar; null when there is none or the middle already shows it.</summary>
            public double? Delta;
        }

        public override void Draw(LightLayer layer, Ctx c, LightState t, LightInk o)
        {
            double max = t.MaxRpm, red = t.Red, rpm = SoftLight.Finite(t.Rpm) ? t.Rpm : 0;
            var full = t.ShiftNow;
            if (!(max > 0) || double.IsInfinity(max))
            {
                // Before the game sends a car.
                max = 8000;
                red = 7200;
                rpm = 0;
                full = false;
            }
            if (!(red > 0 && red < max)) red = max * .999;
            // The blades are kept by the red line: to the nearest 10 rpm (well under a pixel), so a red line still being learned
            // does not make them again for every small change.
            else red = Math.Min(max * .999, Math.Max(10, Math.Round(red / 10) * 10));
            var m = new Moment
            {
                Max = max, Red = red, Rpm = rpm, Now = Kit.Clamp(rpm / max), Full = full, Shift = SoftLight.Finite(t.Shift) ? t.Shift : 0,
                Flash = full && o[CueKey] != "fixo" && SoftLight.Finite(t.Time) && Math.Floor(t.Time * 8) % 2 == 0,
                Framed = o[FrameKey] != "nao", Middle = o[MiddleKey],
            };
            if (t.Delta is double delta && SoftLight.Finite(delta) && m.Middle != "delta" && m.Middle != "vazio") m.Delta = delta;
            if (layer == LightLayer.Back) PaintBack(c, o, m);
            else if (layer == LightLayer.Light) PaintLight(c, t, o, m);
            else PaintFront(c, t, o, m);
        }

        private unsafe void PaintBack(Ctx c, LightInk o, in Moment m)
        {
            if (o.Shade > 0)
            {
                // The first thing on an empty layer, and as big: copied.
                var glass = Picture(c, Kept.Glass, o, m).Image;
                for (var y = 0; y < Math.Min(glass.Height, c.Target.Height); y++) Buffer.MemoryCopy(LightPixels.Row(glass, y), LightPixels.Row(c.Target, y), glass.RowBytes, glass.RowBytes);
            }
            if (m.Full) SoftLight.Glow(c, Cx, 92, 620, 92, o.Hot, .42);
            else if (m.Shift > 0) SoftLight.Glow(c, Cx, 92, 60 + 260 * m.Shift, 70, o.Hot, .26 * m.Shift);
            if (!o.D3)
            {
                Put(c, Picture(c, Kept.Off, o, m));
                return;
            }
            // The glass has thickness: a second thread, dimmer, that parts from the first as the panel turns.
            c.Save();
            c.GlobalAlpha = .3;
            c.StrokeStyle = Kit.Mix(o.C1, White, .5);
            c.LineWidth = 1.2;
            c.BeginPath();
            for (var i = 8; i <= 152; i++) c.LineTo(Cx - Half + Half * i / 80, Brow(1 - Math.Abs(i / 80.0 - 1)) - 11);
            c.Stroke();
            c.Restore();
            if (m.Framed) Stamp(c, Picture(c, Kept.Frame, o, m), .4);
        }

        private void PaintLight(Ctx c, LightState t, LightInk o, in Moment m)
        {
            // In 3D the unlit blades and the lit ones move together.
            if (o.D3) Put(c, Picture(c, Kept.Off, o, m));
            if (m.Framed) Stamp(c, Picture(c, m.Full ? Kept.FrameHot : Kept.Frame, o, m));
            Stamp(c, Picture(c, m.Full ? Kept.BracketHot : Kept.Bracket, o, m));
            if (m.Full) Put(c, Picture(c, m.Flash ? Kept.Cream : Alike(o) ? Kept.Flare : Kept.Red, o, m));
            else if (m.Now > 0) PaintLit(c, o, m);
            if (!m.Full && m.Shift > .5) Meet(c, m.Now, SoftLight.Smooth(m.Shift, .5, 1), o);
            if (m.Middle == "radar") Radar(c, t, o, RadarPiece.Part.Road);
            if (m.Delta is double delta) PaintDeltaLine(c, o, delta);
        }

        /// <summary>The blades up to the needle, with their mist, the last ones brighter.</summary>
        private void PaintLit(Ctx c, LightInk o, in Moment m)
        {
            var steps = new Steps(m.Red / m.Max);
            double now = m.Now, place = steps.Of(now);
            var lit = (int)Math.Floor(place + 1e-6);
            double part = place - lit, strength = Ends(now);
            var from = Math.Max(0, lit - 8);
            PaintBlades(c, steps, from, lit, part > .02 ? part : 0, Picture(c, Kept.LitInFog, o, m), Picture(c, Kept.Fog, o, m), Picture(c, Kept.Lit, o, m), Picture(c, Kept.Head, o, m));
            var tip = Kit.Mix(FamilyOf(now, steps.Red, o, Mood.Lit).Hip, White, .3);
            for (var side = 1; side >= -1; side -= 2)
            {
                var (x, y) = On(now, side, .2);
                SoftLight.Glow(c, x, y, 34, 30, tip, .5 * strength);
                SoftLight.Glow(c, x, Brow(now) - 5, 46, 4, White, .8 * strength);
            }
        }

        /// <summary>Near the shift, a thread of light runs from each lit tip and the two touch in the middle exactly at the shift point.</summary>
        private static void Meet(Ctx c, double from, double p, LightInk o)
        {
            var to = Kit.Lerp(from, 1, p);
            var tip = Kit.Mix(o.Hot, White, .72);
            for (var side = 1; side >= -1; side -= 2)
            {
                double a = X(from, side), b = X(to, side);
                c.StrokeStyle = c.CreateLinearGradient(a, 0, b + side * .1, 0).Add(0, White).Add(1, tip);
                c.LineWidth = 2.8;
                c.BeginPath();
                for (var i = 0; i <= 16; i++)
                {
                    var u = Kit.Lerp(from, to, i / 16.0);
                    c.LineTo(X(u, side), Brow(u) - 5);
                }
                c.Stroke();
                SoftLight.Glow(c, b, Brow(to) - 5, 26, 7, tip, p);
            }
        }

        /// <summary>The delta as a line from the middle: each half is one second.</summary>
        private static void PaintDeltaLine(Ctx c, LightInk o, double delta)
        {
            SKColor colour = delta <= 0 ? o.Faster : o.Slower, thin = TextTint(o, .6);
            var x = Cx + Kit.Clamp(delta, -1) * DeltaHalf;
            Span(c, Cx - DeltaHalf - 14, DeltaY, 0, thin, Cx, DeltaY, .5, thin, 1.4);
            Span(c, Cx, DeltaY, .5, thin, Cx + DeltaHalf + 14, DeltaY, 0, thin, 1.4);
            if (!(Math.Abs(x - Cx) > 1)) return;
            Span(c, Cx, DeltaY, .5, colour, x, DeltaY, 1, Kit.Mix(colour, White, .25), 3);
            SoftLight.Glow(c, x, DeltaY, 18, 7, Kit.Mix(colour, White, .5), .8);
        }

        private void PaintFront(Ctx c, LightState t, LightInk o, in Moment m)
        {
            if (m.Middle == "radar") Radar(c, t, o, RadarPiece.Part.Cars);
            else Kit.Piece(c, m.Middle, Cx - 140, 128, 280, m.Delta != null ? 208 : 236, t, o.With(Face), "s3meio");
            var speed = t.Speed * o.Unit;
            var shown = SoftLight.Finite(speed) ? (int)Kit.Round(Kit.Clamp(speed, 0, 999)) : 0;
            Cells(c, shown.ToString(CultureInfo.InvariantCulture), SpeedX, Axis, 172, 400, o.Ink, Kit.Mix(o.Ink, o.C1, .26));
            SKColor unit = TextTint(o, .5), hot = Kit.Mix(o.Hot, White, m.Flash ? .75 : .25);
            Write(c, o.UnitName, SpeedX, Axis + 84, 32 * o.TextScale, 500, unit, unit, .9, 1);
            Write(c, t.Gear, GearX - 4, Axis, 156, 500, m.Full ? hot : o.Ink, m.Full ? hot : Kit.Mix(o.Ink, o.C1, .26), 1, 0, 124);
            if (m.Delta is double delta)
            {
                var none = Kit.GapIsZero(delta, o);
                var colour = none ? TextTint(o, .8) : Kit.Mix(Kit.GapColour(delta, o, o.Ink), White, .45);
                var text = Kit.Gap(delta, o);
                Cells(c, text, Cx, DeltaY + 30, 42, 500, colour, colour);
                var tag = Kit.RefTag(t.DeltaRef);
                var unit2 = TextTint(o, .5);
                if (tag.Length > 0) Write(c, tag, Cx - DeltaHalf - 64, DeltaY + 30, 24 * o.TextScale, 500, unit2, unit2, .9, 1, 150);
            }
            if (Kit.ShowsGhost(t, o)) Ghost(c, t.Marks!, o, m);
            PaintMarks(c, o, m);
            // The assists are there only while they act, each in its place.
            if (o.Tc(t)) Lamp(c, "TC", 862, 60);
            if (o.Abs(t)) Lamp(c, "ABS", 938, 76);
            if (o.Stab(t)) Lamp(c, "STAB", 1027, 86);
        }

        /// <summary>
        /// The ghost's marks, as on the classic speedometers (the owner, 2026-12-21): a tip over the numbers at its revs, on both
        /// halves of the brow; its gear on a tag beside ours; its speed beside the unit.
        /// </summary>
        private static void Ghost(Ctx c, LightGhostMarks g, LightInk o, in Moment m)
        {
            var u = Kit.Clamp(g.Rpm / m.Max);
            Kit.GhostTip(c, X(u, 1), Brow(u) - 40, 0, 1, 15, o);
            if (X(u, -1) - Cx >= 10) Kit.GhostTip(c, X(u, -1), Brow(u) - 40, 0, 1, 15, o);
            Kit.GhostGear(c, g.Gear, GearX + 84, Axis - 46, 30, o);
            Kit.GhostText(c, Kit.Round(Kit.Clamp(g.Speed * o.Unit, 0, 999)).ToString(CultureInfo.InvariantCulture), SpeedX - 48, Axis + 84, 32, o, "right", Face);
        }

        /// <summary>The thousands over the brow: calm, the one nearest the revs lit.</summary>
        private static void PaintMarks(Ctx c, LightInk o, in Moment m)
        {
            var numbers = o[NumbersKey];
            if (numbers == "nenhum") return;
            for (var n = 1; n * 1000 <= m.Max; n++)
            {
                double u = n * 1000 / m.Max, near = Kit.Clamp(1.4 - Math.Abs(n - m.Rpm / 1000));
                var hot = n * 1000 >= m.Red;
                var alpha = numbers == "perto" ? Math.Max(near, hot ? .6 : 0) : .84 + .16 * near;
                if (!(alpha > .03)) continue;
                var colour = hot ? Kit.Mix(o.Hot, White, .56) : Kit.Mix(SoftLight.Blend(o.C1, o.C2, SoftLight.Smooth(u, .3, .9)), o.Ink, .64 + .34 * near);
                var text = n.ToString(CultureInfo.InvariantCulture);
                Write(c, text, X(u, 1), Brow(u) - 23, 31, 500, colour, colour, alpha);
                // In the very middle the two sides would write over each other.
                if (X(u, -1) - Cx >= 16) Write(c, text, X(u, -1), Brow(u) - 23, 31, 500, colour, colour, alpha);
            }
        }

        private static void Lamp(Ctx c, string name, double x, double wide)
        {
            const double y = 377, cut = 9;
            double left = x - wide / 2, right = x + wide / 2;
            c.FillStyle = Kit.Rgba(Alert, .95);
            c.BeginPath();
            c.MoveTo(left + cut, y - 17);
            c.LineTo(right, y - 17);
            c.LineTo(right, y + 17 - cut);
            c.LineTo(right - cut, y + 17);
            c.LineTo(left, y + 17);
            c.LineTo(left, y - 17 + cut);
            c.Fill();
            Write(c, name, x, y, 30, 600, OnAlert, OnAlert);
        }

        private void Radar(Ctx c, LightState t, LightInk o, RadarPiece.Part part)
        {
            c.Save();
            c.Translate(BoxX, BoxY);
            _radar.Paint(c, BoxW, BoxH, t, o, part);
            c.Restore();
        }

        // ---- The brow's shape. u: 0 at the outer tip, 1 in the middle; side: 1 left, -1 right ----

        /// <summary>The height of the blades' top.</summary>
        private static double Brow(double u) => 59 + 66 * Math.Pow(1 - u, 2.1);
        /// <summary>A blade's thick part, and the thin stem under it.</summary>
        private static double Body(double u, bool hot) => 9 + 22 * SoftLight.Smooth(u, -.15, .95) + (hot ? 7 : 0);
        private static double Stem(double u) => 10 + 29 * SoftLight.Smooth(u, -.1);
        private static double Sweep(double u) => 17 * Math.Pow(1 - u, .8);
        private static double X(double u, int side) => Cx - side * Half * (1 - u);
        /// <summary>The tips come apart.</summary>
        private static double Ends(double u) => SoftLight.Smooth(u, -.01, .13);

        /// <summary>A blade's axis: it falls from the thread on top and leans outward. f: 0 at the top, 1 at the stem's end.</summary>
        private static (double x, double y) On(double u, int side, double f, bool hot = false) =>
            (X(u, side) - side * Sweep(u) * Math.Pow(f, 1.35), Brow(u) + (Body(u, hot) + Stem(u)) * f);

        /// <summary>Where each blade starts: the red zone has a step of its own, so it begins exactly at the engine's red line.</summary>
        private readonly struct Steps
        {
            /// <summary>The red line as a share of the scale.</summary>
            public readonly double Red;
            private readonly int _hot, _cold;

            public Steps(double red)
            {
                Red = red;
                _hot = Math.Min(Blades - 1, Math.Max(3, (int)Kit.Round(Blades * (1 - red))));
                _cold = Blades - _hot;
            }

            public double At(int blade) => blade >= _cold ? Red + (1 - Red) * (blade - _cold) / _hot : Red * blade / _cold;
            public double Of(double u) => u >= Red ? _cold + (u - Red) / (1 - Red) * _hot : u / Red * _cold;
        }

        // ---- Colours ----

        private enum Mood { Off, Lit, Head, Red, Flare, Cream }

        private struct Family
        {
            public SKColor Top, Body, Hip, Stem;
        }

        /// <summary>Secondary text: the player's text colour, tinted by the light.</summary>
        private static SKColor TextTint(LightInk o, double k) => Kit.Mix(Kit.Mix(o.C1, o.C2, .35), o.Ink, k);

        /// <summary>A blade's colours: deep and cold at the tips, light and warm near the middle.</summary>
        private static Family FamilyOf(double u, double red, LightInk o, Mood mood)
        {
            if (mood == Mood.Cream) return new Family { Top = Kit.Mix(o.Hot, Cream, .4), Body = Cream, Hip = White, Stem = Cream };
            var hot = mood == Mood.Red || mood == Mood.Flare || u > red;
            var own = hot ? o.Hot : SoftLight.Blend(o.C1, o.C2, SoftLight.Smooth(u / red, .3) * .95);
            var warm = Kit.Mix(White, o.C2, .3);
            if (mood == Mood.Off) return new Family { Top = Kit.Mix(own, Black, .3), Body = Kit.Mix(own, Black, hot ? .12 : .16), Hip = Kit.Mix(own, warm, hot ? .1 : .2), Stem = own };
            var q = new Family { Top = Kit.Mix(own, Black, hot ? .18 : .3 - .15 * u), Body = own, Hip = Kit.Mix(own, warm, hot ? .4 : .5), Stem = Kit.Mix(own, warm, .45) };
            if (mood != Mood.Head && mood != Mood.Flare) return q;
            var pale = Kit.Mix(Cream, White, .5);
            return new Family { Top = Kit.Mix(q.Top, pale, .35), Body = Kit.Mix(q.Body, pale, .8), Hip = Kit.Mix(q.Hip, pale, .8), Stem = Kit.Mix(q.Stem, pale, .8) };
        }

        /// <summary>One of the player's colours is close to the red zone's: then the steady cue changes its brightness too.</summary>
        private static bool Alike(LightInk o) => Distance(o.C1, o.Hot) < 110 || Distance(o.C2, o.Hot) < 110;

        private static double Distance(SKColor a, SKColor b)
        {
            double red = a.Red - b.Red, green = a.Green - b.Green, blue = a.Blue - b.Blue;
            return Math.Sqrt(red * red + green * green + blue * blue);
        }

        // ---- Pictures kept: what changes only with the engine or the colours is painted once, on a band of the model ----

        /// <summary>From Off on they are the blades (and depend on the engine), from Red on with a mist of their own.</summary>
        private enum Kept { Glass, Frame, FrameHot, Bracket, BracketHot, Off, Lit, Head, Fog, LitInFog, Red, Flare, Cream }

        /// <summary>All a kept picture depends on; what does not matter to it stays at zero, so it is not made again for nothing.</summary>
        private struct KeptKey : IEquatable<KeptKey>
        {
            public Kept What;
            public int Width;
            public float ScaleX, ScaleY;
            public SKColor C1, C2, Hot;
            public double Red, Max, Shade;
            public bool D3, Framed;

            public bool Equals(KeptKey k) => What == k.What && Width == k.Width && ScaleX == k.ScaleX && ScaleY == k.ScaleY && C1 == k.C1 && C2 == k.C2 && Hot == k.Hot &&
                                             Red == k.Red && Max == k.Max && Shade == k.Shade && D3 == k.D3 && Framed == k.Framed;

            public override bool Equals(object? other) => other is KeptKey k && Equals(k);

            public override int GetHashCode()
            {
                unchecked
                {
                    var h = ((int)What * 397) ^ Width;
                    h = (h * 397) ^ (int)(uint)C1;
                    h = (h * 397) ^ (int)(uint)C2;
                    h = (h * 397) ^ (int)(uint)Hot;
                    h = (h * 397) ^ Red.GetHashCode();
                    return (h * 397) ^ Max.GetHashCode();
                }
            }
        }

        private sealed class KeptPicture
        {
            public Layer Image = null!;
            /// <summary>Where it goes, in pixels.</summary>
            public int Left, Top;
            public long Used;
            private int[]? _ink;

            /// <summary>For a picture of thin threads: where its ink is, as (row, first, end) one after the other.</summary>
            public int[] Ink => _ink ??= FindInk();

            private unsafe int[] FindInk()
            {
                var runs = new List<int>();
                for (var y = 0; y < Image.Height; y++)
                {
                    var row = LightPixels.Row(Image, y);
                    for (var x = 0; x < Image.Width; x++)
                    {
                        if (row[x] == 0) continue;
                        var first = x;
                        while (x < Image.Width && row[x] != 0) x++;
                        runs.Add(y);
                        runs.Add(first);
                        runs.Add(x);
                    }
                }
                return runs.ToArray();
            }
        }

        /// <summary>Thirteen pictures at most for a look: room for six looks or sizes in turn.</summary>
        private const int KeptMost = 78;
        private readonly Dictionary<KeptKey, KeptPicture> _kept = new Dictionary<KeptKey, KeptPicture>();
        private long _clock;

        private KeptPicture Picture(Ctx c, Kept what, LightInk o, in Moment m)
        {
            var at = c.GetTransform();
            var key = new KeptKey { What = what, Width = c.Target.Width, ScaleX = at.ScaleX, ScaleY = at.ScaleY, C1 = o.C1 };
            if (what == Kept.Glass)
            {
                key.Shade = Math.Min(1, o.Shade);
                key.D3 = o.D3;
                key.Framed = m.Framed;
            }
            else
            {
                key.C2 = o.C2;
                key.Hot = o.Hot;
                if (what >= Kept.Off)
                {
                    key.Red = m.Red;
                    key.Max = m.Max;
                }
            }
            if (!_kept.TryGetValue(key, out var picture))
            {
                // The mist is made from the lit blades, and the two together from both.
                KeptPicture? lit = what == Kept.Fog || what == Kept.LitInFog ? Picture(c, Kept.Lit, o, m) : null, fog = what == Kept.LitInFog ? Picture(c, Kept.Fog, o, m) : null;
                while (_kept.Count >= KeptMost) DropOldest();
                _kept[key] = picture = Make(what, c.Target.Width, at, o, m, lit, fog);
            }
            picture.Used = ++_clock;
            return picture;
        }

        private void DropOldest()
        {
            KeptKey oldest = default;
            var first = long.MaxValue;
            foreach (var k in _kept)
                if (k.Value.Used < first)
                {
                    first = k.Value.Used;
                    oldest = k.Key;
                }
            _kept[oldest].Image.Dispose();
            _kept.Remove(oldest);
        }

        private static KeptPicture Make(Kept what, int width, SKMatrix at, LightInk o, in Moment m, KeptPicture? lit, KeptPicture? fog)
        {
            // Only the band a picture uses: the blades at the top, the frame below, the bracket on the right.
            double x0 = 0, x1 = Wide, y0 = 30, y1 = 190;
            if (what < Kept.Off)
            {
                y0 = what == Kept.Glass ? 0 : 100;
                y1 = High;
            }
            if (what == Kept.Bracket || what == Kept.BracketHot)
            {
                x0 = 800;
                x1 = 1050;
            }
            int left = (int)Kit.Round(x0 * at.ScaleX), top = (int)Kit.Round(y0 * at.ScaleY);
            var image = new Layer(x1 < Wide ? (int)Math.Ceiling((x1 - x0) * at.ScaleX) : width, (int)Math.Ceiling((y1 - y0) * at.ScaleY));
            var picture = new KeptPicture { Image = image, Left = left, Top = top };
            var g = image.C;
            if (what == Kept.Fog)
            {
                Mist(g, lit!.Image, at.ScaleX);
                return picture;
            }
            if (what == Kept.LitInFog)
            {
                g.DrawImage(fog!.Image, 0, 0);
                g.DrawImage(lit!.Image, 0, 0);
                return picture;
            }
            g.Save();
            g.SetTransform(at.ScaleX, 0, 0, at.ScaleY, -left, -top);
            switch (what)
            {
                case Kept.Glass: Glass(g, o, m.Framed); break;
                case Kept.Frame: Frame(g, o, false); break;
                case Kept.FrameHot: Frame(g, o, true); break;
                case Kept.Bracket: Bracket(g, o, false); break;
                case Kept.BracketHot: Bracket(g, o, true); break;
                case Kept.Off: Comb(g, m, o, Mood.Off); break;
                case Kept.Lit: Comb(g, m, o, Mood.Lit); break;
                case Kept.Head: Comb(g, m, o, Mood.Head); break;
                case Kept.Red: Comb(g, m, o, Mood.Red); break;
                case Kept.Flare: Comb(g, m, o, Mood.Flare); break;
                case Kept.Cream: Comb(g, m, o, Mood.Cream); break;
            }
            g.Restore();
            if (what >= Kept.Red)
                using (var copy = new Layer(image.Width, image.Height))
                {
                    copy.C.DrawImage(image, 0, 0);
                    g.Save();
                    g.Composite = "destination-over";
                    Mist(g, copy, at.ScaleX);
                    g.Restore();
                }
            return picture;
        }

        private static void Put(Ctx c, KeptPicture picture, double alpha = 1)
        {
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.GlobalAlpha *= alpha;
            c.DrawImage(picture.Image, picture.Left, picture.Top);
            c.Restore();
        }

        /// <summary>A picture of thin threads, only where it has ink: most of it is empty.</summary>
        private static unsafe void Stamp(Ctx c, KeptPicture picture, double alpha = 1)
        {
            var to = c.Target;
            var ink = picture.Ink;
            var share = (uint)Kit.Round(256 * alpha);
            for (var i = 0; i < ink.Length; i += 3)
            {
                var y = ink[i] + picture.Top;
                if (y < 0 || y >= to.Height) continue;
                uint* source = LightPixels.Row(picture.Image, ink[i]), row = LightPixels.Row(to, y) + picture.Left;
                var end = Math.Min(ink[i + 2], to.Width - picture.Left);
                for (var x = ink[i + 1]; x < end; x++) row[x] = LightPixels.Over(share == 256 ? source[x] : LightPixels.Share(source[x], share), row[x]);
            }
        }

        // ---- The lit blades ----

        /// <summary>How far down the blades the corners of a cut between two of them are; the first goes well above them.</summary>
        private static readonly double[] CutAt = { 0, .02, .5, 1.7 };
        /// <summary>The blades near the needle that have a strength of their own, the one being lit included.</summary>
        private const int Tail = 9;
        /// <summary>In pixels: the left side's cut at the outer tip, then one before each blade of the tail and one after the last.</summary>
        private readonly double[] _cutX = new double[4 * (Tail + 2)], _cutY = new double[4 * (Tail + 2)], _cutNow = new double[Tail + 2];
        private readonly float[] _fogOf = new float[Tail], _litOf = new float[Tail], _headOf = new float[Tail];
        private float[] _fogAt = new float[0], _litAt = new float[0], _headAt = new float[0];

        /// <summary>
        /// The pictures of the lit blades up to the needle on both sides, cut along the blades' lean: whole up to the tail, where
        /// the mist ends little by little and the last four shine. By hand, in one go: a clip for each blade took longer than all the rest.
        /// </summary>
        private unsafe void PaintBlades(Ctx c, Steps steps, int from, int lit, double part, KeptPicture whole, KeptPicture fog, KeptPicture blades, KeptPicture heads)
        {
            var to = c.Target;
            var at = c.GetTransform();
            var tail = lit - from + (part > 0 && lit < Blades ? 1 : 0);
            for (var i = 0; i < tail; i++)
            {
                var blade = from + i;
                // The mist goes down by twos; the head by quarters.
                _fogOf[i] = blade < lit ? (lit - (from + i / 2 * 2)) / 9f : 0;
                _litOf[i] = blade < lit ? 1 : (float)part;
                _headOf[i] = blade < lit ? Math.Max(0, 1 - (lit - 1 - blade) * .25f) : 0;
            }
            for (var n = 0; n < tail + 2; n++)
            {
                var u = n == 0 ? 0 : steps.At(from + n - 1);
                for (var i = 0; i < 4; i++)
                {
                    var (x, y) = On(u, 1, CutAt[i]);
                    _cutX[n * 4 + i] = x * at.ScaleX;
                    _cutY[n * 4 + i] = (i == 0 ? y - 60 : y) * at.ScaleY;
                }
            }
            if (_fogAt.Length < to.Width) (_fogAt, _litAt, _headAt) = (new float[to.Width], new float[to.Width], new float[to.Width]);
            var wide = Wide * at.ScaleX;
            for (var y = 0; y < whole.Image.Height && y + whole.Top < to.Height; y++)
            {
                double row = y + whole.Top, middle = row + .5;
                for (var n = 0; n < tail + 2; n++)
                {
                    var i = n * 4;
                    while (i < n * 4 + 2 && _cutY[i + 1] < middle) i++;
                    _cutNow[n] = Kit.Lerp(_cutX[i], _cutX[i + 1], Kit.Clamp((middle - _cutY[i]) / (_cutY[i + 1] - _cutY[i])));
                }
                var target = LightPixels.Row(to, (int)row);
                for (var side = 0; side < 2; side++)
                {
                    // Up to the tail, whole; below, it ends at a straight line from the first cut's foot to the last one's.
                    double a = _cutNow[0], b = _cutNow[1], footA = _cutY[3], footB = _cutY[7];
                    int low = int.MaxValue, high = -1;
                    if (from > 0 && row < Math.Max(footA, footB))
                    {
                        double slope = (footB - footA) / (_cutX[7] - _cutX[3]), foot = footA - slope * _cutX[3];
                        if (side == 1)
                        {
                            foot += slope * wide;
                            slope = -slope;
                        }
                        // The pixel where the tail begins is shared with it: it goes with the tail's, or a seam would show.
                        var seam = (int)Math.Floor(side == 0 ? b : wide - b);
                        var share = Run(target, LightPixels.Row(whole.Image, y), side == 0 ? a : wide - b, side == 0 ? b : wide - a, row + 1 <= Math.Min(footA, footB), slope,
                                        foot - row, to.Width, seam);
                        if (share > 0 && tail > 0)
                        {
                            _fogAt[seam] += share;
                            _litAt[seam] += share;
                            low = high = seam;
                            high++;
                        }
                    }
                    for (var n = 0; n < tail; n++)
                    {
                        var deep = (float)Kit.Clamp((_cutY[n * 4 + 7] + _cutY[n * 4 + 11]) / 2 - row);
                        if (!(deep > 0)) continue;
                        double x0 = side == 0 ? _cutNow[n + 1] : wide - _cutNow[n + 2], x1 = side == 0 ? _cutNow[n + 2] : wide - _cutNow[n + 1];
                        int first = (int)Math.Max(0, Math.Floor(x0)), end = (int)Math.Min(to.Width, Math.Ceiling(x1));
                        for (var x = first; x < end; x++)
                        {
                            var share = (float)(Math.Min(x1, x + 1) - Math.Max(x0, x)) * deep;
                            _fogAt[x] += _fogOf[n] * share;
                            _litAt[x] += _litOf[n] * share;
                            _headAt[x] += _headOf[n] * share;
                        }
                        low = Math.Min(low, first);
                        high = Math.Max(high, end);
                    }
                    uint* mist = LightPixels.Row(fog.Image, y), body = LightPixels.Row(blades.Image, y), head = LightPixels.Row(heads.Image, y);
                    for (var x = low; x < high; x++)
                    {
                        var p = target[x];
                        if (mist[x] != 0) p = LightPixels.Over(LightPixels.Share(mist[x], In256(_fogAt[x])), p);
                        if (body[x] != 0)
                        {
                            p = LightPixels.Over(LightPixels.Share(body[x], In256(_litAt[x])), p);
                            p = LightPixels.Over(LightPixels.Share(head[x], In256(_headAt[x])), p);
                        }
                        target[x] = p;
                        _fogAt[x] = _litAt[x] = _headAt[x] = 0;
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint In256(float share) => (uint)(Math.Min(1, share) * 256 + .5f);

        /// <summary>
        /// A row of a picture from x0 to x1. Not clear: it ends below at a line (foot: its height over the row's top at x = 0).
        /// The pixel "seam" is left out and its share given back (when there is a tail to take it).
        /// </summary>
        private static unsafe float Run(uint* target, uint* source, double x0, double x1, bool clear, double slope, double foot, int width, int seam)
        {
            var given = 0f;
            int first = (int)Math.Max(0, Math.Floor(x0)), end = (int)Math.Min(width, Math.Ceiling(x1));
            for (var x = first; x < end; x++)
            {
                if (clear && x > first && x < end - 1 && x != seam)
                {
                    // Whole pixels.
                    for (; x < end - 1 && x != seam; x++)
                        if (source[x] != 0) target[x] = LightPixels.Over(source[x], target[x]);
                }
                var share = Math.Min(x1, x + 1) - Math.Max(x0, x);
                if (!clear) share *= Kit.Clamp(foot + slope * (x + .5));
                if (x == seam) given = (float)share;
                else target[x] = LightPixels.Over(LightPixels.Share(source[x], In256((float)share)), target[x]);
            }
            return given;
        }

        // ---- The blades ----

        private static void Comb(Ctx g, in Moment m, LightInk o, Mood mood)
        {
            var steps = new Steps(m.Red / m.Max);
            var red = steps.Red;
            var off = mood == Mood.Off;
            for (var side = 1; side >= -1; side -= 2)
                for (var i = 0; i < Blades; i++)
                {
                    double a = steps.At(i), b = steps.At(i + 1), u = (a + b) / 2;
                    var hot = u > red;
                    Blade(g, u, side, (b - a) * Half, FamilyOf(u, red, o, mood), Ends(u) * (off ? hot ? .62 : .4 : 1), hot);
                }

            // The unbroken thread that holds the blades.
            var thread = g.CreateLinearGradient(Cx - Half, 0, Cx + Half, 0);
            void Stop(double p)
            {
                var u = 1 - Math.Abs(p * 2 - 1);
                var hip = FamilyOf(u, red, o, mood).Hip;
                thread.Add(p, Kit.Rgba(off ? hip : Kit.Mix(hip, White, .25), (off ? .42 : .95) * Ends(u)));
            }
            for (var i = 0; i <= 48; i++) Stop(i / 48.0);
            Stop(red / 2);
            Stop(red / 2 + .0005);
            Stop(1 - red / 2 - .0005);
            Stop(1 - red / 2);
            g.StrokeStyle = thread;
            g.LineWidth = off ? 1.3 : 2.2;
            g.BeginPath();
            for (var i = 0; i <= 160; i++) g.LineTo(Cx - Half + Half * i / 80, Brow(1 - Math.Abs(i / 80.0 - 1)) - 5);
            g.Stroke();

            // The red zone stands apart by its shape too: a second thread, from red to red, and a gap exactly at the red line.
            g.LineWidth = off ? 1.5 : 2;
            g.StrokeStyle = Kit.Rgba(off ? o.Hot : FamilyOf(1, red, o, mood).Hip, off ? .8 : .95);
            g.BeginPath();
            for (var i = 0; i <= 40; i++)
            {
                var x = (i / 20.0 - 1) * (1 - red);
                g.LineTo(Cx + x * Half, Brow(1 - Math.Abs(x)) - 10);
            }
            g.Stroke();
            g.Composite = "destination-out";
            g.FillStyle = Black;
            for (var side = 1; side >= -1; side -= 2) g.FillRect(X(red, side) - 1.1, Brow(red) - 8, 2.2, 6);
            g.Composite = "source-over";
        }

        private static void Blade(Ctx g, double u, int side, double step, in Family q, double alpha, bool hot)
        {
            const int last = 26;
            double body = Body(u, hot), length = body + Stem(u), b = body / length, w = step * .31, top = Brow(u);
            // Its axis at each of its 27 heights, and how far it reaches to the sides there.
            (double x, double y, double half) At(int i)
            {
                var f = i < 14 ? b * i / 14 : Kit.Lerp(b, 1, Math.Pow((i - 14) / 12.0, .8));
                var (x, y) = On(u, side, f, hot);
                var half = f < b * .84 ? Kit.Lerp(w * .78, w, SoftLight.Smooth(f / b, 0, .7))
                    : f < b ? Kit.Lerp(w, .75, Math.Pow((f / b - .84) / .16, 1.6)) : Kit.Lerp(.75, .3, (f - b) / (1 - b));
                return (x, y, half);
            }
            g.FillStyle = g.CreateLinearGradient(0, top, 0, top + length)
                .Add(0, Kit.Rgba(q.Top, .35 * alpha)).Add(b * .22, Kit.Rgba(q.Top, .85 * alpha)).Add(b * .55, Kit.Rgba(q.Body, alpha)).Add(b * .86, Kit.Rgba(q.Hip, alpha))
                .Add(b + .02, Kit.Rgba(q.Stem, .78 * alpha)).Add(Kit.Lerp(b, 1, .45), Kit.Rgba(q.Stem, .34 * alpha)).Add(1, Kit.Rgba(q.Stem, 0));
            g.BeginPath();
            for (var i = 0; i <= last; i++)
            {
                var p = At(i);
                g.LineTo(p.x - p.half, p.y);
            }
            for (var i = last; i >= 0; i--)
            {
                var p = At(i);
                g.LineTo(p.x + p.half, p.y);
            }
            g.Fill();
        }

        /// <summary>A wide, faint mist around a picture.</summary>
        private static void Mist(Ctx g, Layer from, double scale)
        {
            g.Save();
            g.GlobalAlpha = .55;
            g.FilterBlur = 15 * scale;
            g.DrawImage(from, 0, 0);
            g.Restore();
        }

        // ---- Threads that light up at their corners and come apart halfway ----

        private static void Span(Ctx c, double x0, double y0, double a0, SKColor c0, double x1, double y1, double a1, SKColor c1, double width)
        {
            c.LineWidth = width;
            c.LineCap = "butt";
            c.LineJoin = "round";
            var g = c.CreateLinearGradient(x0, y0, x1, y1);
            for (var j = 0; j <= 8; j++) g.Add(j / 8.0, Kit.Rgba(Kit.Mix(c0, c1, j / 8.0), Kit.Lerp(a0, a1, SoftLight.Smooth(j / 8.0))));
            c.StrokeStyle = g;
            c.BeginPath();
            c.MoveTo(x0, y0);
            c.LineTo(x1, y1);
            c.Stroke();
        }

        /// <summary>The frame's left side: x, y, strength.</summary>
        private static readonly (double x, double y, double a)[] FramePoints =
        {
            (470, 199, 0), (416, 139, .62), (372, 141.5, .28), (270, 147, .04), (176, 152, .16), (136, 154, .62), (101, 208, .2), (66, 262, .5), (102, 332, .16), (138, 402, .6),
            (210, 402, .26), (400, 402, 0),
        };
        /// <summary>The colour of each of those points: warm, cold or deep.</summary>
        private const string FrameTints = "wwcddcdcdcdd";

        private static void Frame(Ctx g, LightInk o, bool hot)
        {
            SKColor cold = hot ? Kit.Mix(o.Hot, White, .25) : Kit.Mix(o.C1, White, .4), deep = hot ? o.Hot : Kit.Mix(o.C1, White, .1), warm = hot ? cold : Kit.Mix(o.C2, White, .25);
            FrameThreads(g, warm, cold, deep, 1.5);
        }

        private static void FrameThreads(Ctx g, SKColor warm, SKColor cold, SKColor deep, double width)
        {
            SKColor Tint(int i) => FrameTints[i] == 'w' ? warm : FrameTints[i] == 'c' ? cold : deep;
            for (var side = 1; side >= -1; side -= 2)
                for (var i = 0; i < FramePoints.Length - 1; i++)
                {
                    var (ax, ay, aa) = FramePoints[i];
                    var (bx, by, ba) = FramePoints[i + 1];
                    Span(g, side > 0 ? ax : Wide - ax, ay, aa, Tint(i), side > 0 ? bx : Wide - bx, by, ba, Tint(i + 1), width);
                }
        }

        /// <summary>The bracket around the gear: x and y from it, strength, and how far its colour goes to the tip's.</summary>
        private static readonly (double x, double y, double a, double tip)[] BracketPoints =
        {
            (-92, -42, 0, 0), (-58, -84, .62, 0), (-20, -84, .5, 0), (44, -84, .7, .25), (66, -42, .8, .85), (88, 0, 1, 1), (66, 42, .8, .85), (44, 84, .7, .25), (-30, 84, .3, 0), (-96, 84, 0, 0),
        };

        private static void Bracket(Ctx g, LightInk o, bool hot)
        {
            SKColor own = hot ? o.Hot : Kit.Mix(o.C1, White, .45), tip = hot ? Kit.Mix(o.Hot, White, .3) : o.C2;
            (double x, double y, double a, SKColor colour) At(int i)
            {
                var p = BracketPoints[i];
                return (GearX + p.x * 1.1, Axis + p.y * 1.1, p.a, Kit.Mix(own, tip, p.tip));
            }
            for (var i = 0; i < BracketPoints.Length - 1; i++)
            {
                var a = At(i);
                var b = At(i + 1);
                Span(g, a.x, a.y, a.a, a.colour, b.x, b.y, b.a, b.colour, 2);
            }
            // The tip thickens like a lens.
            var (up, mid, down) = (At(4), At(5), At(6));
            g.FillStyle = tip;
            g.BeginPath();
            g.MoveTo(up.x, up.y);
            g.LineTo(mid.x + 2.6, mid.y);
            g.LineTo(down.x, down.y);
            g.LineTo(mid.x - 4, mid.y);
            g.Fill();
        }

        // ---- The dark glass ----

        /// <summary>The right side of the glass under the brow, down to the foot of the frame.</summary>
        private static readonly (double x, double y)[] GlassFoot = { (Cx + Half - 22, 150), (1106, 184), (1142, 262), (1067, 409) };

        /// <summary>One soft piece from the brow to the foot of the frame, tinted by the first colour, denser behind the numbers.</summary>
        private static void Glass(Ctx g, LightInk o, bool framed)
        {
            // The first colour, deep and vivid: tinted glass, not soot.
            double low = Math.Min(o.C1.Red, Math.Min(o.C1.Green, o.C1.Blue)) * .6, red = o.C1.Red - low, green = o.C1.Green - low, blue = o.C1.Blue - low;
            var dark = Math.Min(.48, 48 / (red * .3 + green * .59 + blue * .11 + 1));
            var deep = Kit.Mix(Night, new SKColor((byte)Kit.Round(red * dark), (byte)Kit.Round(green * dark), (byte)Kit.Round(blue * dark)), .65);
            var scale = g.PixelsPerUnit;
            // In 3D the numbers move apart: the glass grows with them.
            double up = o.D3 ? 52 : 35, reach = Half + (o.D3 ? 12 : 2);

            void Top()
            {
                for (var i = 0; i <= 40; i++)
                {
                    double x = i / 20.0 - 1, u = 1 - Math.Abs(x);
                    g.LineTo(Cx + x * reach, Brow(u) - up * SoftLight.Smooth(u, -.12, .12));
                }
            }
            void Soft(double blur, double alpha)
            {
                g.FilterBlur = blur * scale;
                g.GlobalAlpha = alpha;
                g.Fill();
                g.FilterBlur = 0;
                g.GlobalAlpha = 1;
            }

            g.FillStyle = deep;
            g.BeginPath();
            Top();
            foreach (var (x, y) in GlassFoot) g.LineTo(x, y);
            for (var i = GlassFoot.Length - 1; i >= 0; i--) g.LineTo(Wide - GlassFoot[i].x, GlassFoot[i].y);
            Soft(framed ? 12 : 30, .5);
            // Darker along the brow.
            g.BeginPath();
            Top();
            for (var i = 40; i >= 0; i--)
            {
                double x = i / 20.0 - 1, u = 1 - Math.Abs(x);
                g.LineTo(Cx + x * reach, Brow(u) + 10 + 62 * u);
            }
            Soft(14, .44);
            SoftLight.Glow(g, SpeedX, Axis + 6, 215, 128, deep, .4);
            SoftLight.Glow(g, GearX, Axis + 6, 170, 128, deep, .4);
            if (framed)
            {
                g.GlobalAlpha = .55;
                FrameThreads(g, deep, deep, deep, 3.4);
                g.GlobalAlpha = 1;
            }
            // The ends come apart, and nothing touches the box's edge.
            var strength = Math.Sqrt(Math.Min(1, o.Shade) * .88);
            g.Composite = "destination-in";
            FadeEnds(g, g.CreateLinearGradient(0, 0, Wide, 0), 86 / Wide, strength);
            FadeEnds(g, g.CreateLinearGradient(0, 0, 0, High), 16 / High, strength);
            g.Composite = "source-over";
        }

        private static void FadeEnds(Ctx g, Gradient across, double edge, double strength)
        {
            for (var i = 0; i <= 6; i++)
            {
                var colour = Kit.Rgba(Black, strength * SoftLight.Smooth(i / 6.0));
                across.Add(edge * i / 6, colour).Add(1 - edge * i / 6, colour);
            }
            g.FillStyle = across;
            g.FillRect(0, 0, Wide, High);
        }

        // ---- Text: light, in fixed places ----

        private static void Write(Ctx c, string s, double x, double y, double size, int weight, SKColor colour, SKColor foot, double alpha = 1, double track = 0, double max = 0)
        {
            c.Save();
            c.Translate(x, y);
            c.Font(weight, size, Face);
            c.TextAlign = "center";
            c.LetterSpacing = track;
            var h = c.Ascent("0");
            if (max > 0)
            {
                var w = c.MeasureText(s);
                if (w > max) c.Scale(max / w, 1);
            }
            if (colour == foot) c.FillStyle = Kit.Rgba(colour, alpha);
            else c.FillStyle = c.CreateLinearGradient(0, -h / 2, 0, h / 2).Add(0, Kit.Rgba(colour, alpha)).Add(1, Kit.Rgba(foot, alpha));
            c.FillText(s, track / 2, h / 2);
            c.Restore();
        }

        /// <summary>Each figure in a place of a fixed width, so nothing shakes; the sign hangs on the left and the figures stay centred.</summary>
        private static void Cells(Ctx c, string s, double x, double y, double size, int weight, SKColor colour, SKColor foot)
        {
            double Cell(char ch) => ch == ',' || ch == '.' ? .25 : .5;
            var first = s[0] == '+' || s[0] == '−' ? 1 : 0;
            double wide = 0;
            for (var i = first; i < s.Length; i++) wide += Cell(s[i]);
            var at = x - wide * size / 2;
            if (first == 1) Write(c, s.Substring(0, 1), at - .27 * size, y, size, weight, colour, foot);
            for (var i = first; i < s.Length; i++)
            {
                var w = Cell(s[i]) * size;
                // A leading 1 looks loose without a nudge.
                Write(c, s.Substring(i, 1), at + w / 2 + (s[i] == '1' && i == first ? .035 * size : 0), y, size, weight, colour, foot);
                at += w;
            }
        }
    }
}
