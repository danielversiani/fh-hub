using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// "Arco com caixa": a dial of two arcs whose light runs inwards, and a glass box that grows out of its side. The outer
    /// arc is the revs, the inner one what the player picks; the box takes any piece, with a strip of its own at the foot.
    /// </summary>
    internal sealed class ArcBoxModel : LightModel
    {
        /// <summary>The middle of the dial and the radius of its rim.</summary>
        private const double Wide = 950, High = 540, DialX = 672, Cy = 270, Rim = 234;
        /// <summary>Both arcs open at the foot, where the gear stands.</summary>
        private const double A0 = Math.PI * .75, A1 = Math.PI * 2.25, Sweep = A1 - A0;
        private const double RevRadius = 222, NumberRadius = 192, InnerRadius = 161, InnerWidth = 17;
        /// <summary>The box: its outer side, half its height, its corners and the curve that joins it to the dial.</summary>
        private const double BoxLeft = 18, BoxHalf = 166, Corner = 26, Shoulder = 30;
        /// <summary>Where the strip at the foot of the box begins.</summary>
        private const double StripTop = Cy + 84;
        /// <summary>The height of the glass in the 3D, between the layers (back -1, light 0, front 1).</summary>
        private const double Glass = -.5;
        private const string Face = "Saira", LampFace = "Barlow Condensed";

        // The centre of a shoulder seen from the middle of the dial, and its angle.
        private const double ShoulderY = BoxHalf + Shoulder;
        private static readonly double ShoulderX = Math.Sqrt((Rim + Shoulder) * (Rim + Shoulder) - ShoulderY * ShoulderY);
        private static readonly double ShoulderAngle = Math.Atan2(ShoulderY, ShoulderX);

        private static readonly SKColor White = SKColors.White, Black = SKColors.Black;
        private static readonly SKColor Night = Kit.Hex("#0a1018");
        private static readonly string[] Figures = Enumerable.Range(0, 40).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();

        public override int Id => 6;
        public override string Name => Kit.Say("Arco com caixa", "Arc with box");
        public override double W => Wide;
        public override double H => High;
        public override (double x, double y, double w) Place => (.842, .795, .29);
        public override double Yaw => 1;
        public override string C1 => "#19c8ff";
        public override string C2 => "#3dffa8";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("caixa", "Dentro da caixa", "In the box", "minimapa"),
            new LightChoice("arco", "Arco de dentro", "Inner arc", "potencia",
                ("potencia", "Potência", "Power"), ("velocidade", "Velocidade", "Speed"), ("turbo", "Turbo", "Boost"), ("nada", "Só a luz", "Light only")),
            new LightChoice("faixa", "Faixa da caixa", "Box strip", "delta",
                ("delta", "Delta", "Delta"), ("volta", "Tempo da volta", "Lap time"), ("classe", "Classe e PI", "Class and PI"), ("nada", "Nada", "Nothing")),
        };

        // ---- What one picture is drawn with ----

        /// <summary>The state and the look read once for a layer, with what may come wrong from the game put right.</summary>
        private readonly struct Moment
        {
            public readonly double Cx, Max, Red, Rpm;
            public readonly bool Mirror;
            /// <summary>Nothing in the box nor in the strip: the dial stands alone.</summary>
            public readonly bool Alone;
            /// <summary>The colour of the shift cue.</summary>
            public readonly SKColor Alert;
            public readonly string Box, Strip;

            public Moment(LightState t, LightInk o)
            {
                Mirror = o.Mirror;
                Cx = Mirror ? Wide - DialX : DialX;
                Max = Finite(t.MaxRpm);
                Red = Finite(t.Red);
                Rpm = Finite(t.Rpm);
                // The red zone's colour, or white when the player's own colours are too near it to tell apart.
                Alert = Near(o.Hot, o.C1) || Near(o.Hot, o.C2) ? White : o.Hot;
                Alone = o["caixa"] == "vazio" && o["faixa"] == "nada";
                // The box and the strip show what the player put there, also when it has nothing to show yet (free roam, a first
                // lap): then its empty mark (the owner, 2026-12-21: never another value in its place). The strip never repeats
                // what is in the box: then it shows the other figure.
                Box = o["caixa"];
                var strip = o["faixa"];
                if (strip == Box && (strip == "delta" || strip == "volta")) strip = strip == "delta" ? "volta" : "delta";
                Strip = strip;
            }

            public double X(double x) => Mirror ? Wide - x : x;
            /// <summary>The left side of something w wide.</summary>
            public double Left(double x, double w) => Mirror ? Wide - x - w : x;
            public double Angle(double rpm) => A0 + Sweep * Share(rpm / Max);

            private static bool Near(SKColor a, SKColor b)
            {
                double r = a.Red - b.Red, g = a.Green - b.Green, l = a.Blue - b.Blue;
                return Math.Sqrt(r * r + g * g + l * l) < 125;
            }
        }

        private static double Finite(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        private static double Share(double v) => double.IsNaN(v) ? 0 : Kit.Clamp(v);
        private static bool IsNumber(double? v) => v.HasValue && !double.IsNaN(v.Value) && !double.IsInfinity(v.Value);

        /// <summary>The pieces made of figures alone go on the front layer, which is sharper, over a denser glass.</summary>
        private static bool IsLettering(string piece) => piece == "delta" || piece == "marcha" || piece == "velocidade" || piece == "giro" || piece == "volta";

        /// <summary>
        /// In the 3D the composer puts the layers at heights -1, 0 and 1: this moves what is drawn on one layer to where it shows
        /// at another height, so ticks, tracks and outline stay in place. Flat, nothing.
        /// </summary>
        private static void Level(Ctx c, LightState t, LightInk o, double layer, double height)
        {
            if (!o.D3) return;
            var (dx, dy) = Shift(t, o, layer, height);
            c.Translate(dx, dy);
            Zoom(c, o, layer, height);
        }

        /// <summary>The part of <see cref="Level"/> that changes with the g-force.</summary>
        private static (double dx, double dy) Shift(LightState t, LightInk o, double layer, double height)
        {
            if (!o.D3) return (0, 0);
            double z0 = 1 + layer * .022, sway = o.Sway ? 1 : 0, d = height - layer;
            return (Wide * (-.010 * o.Yaw - sway * G(t.Gx) * .006) * d / z0, High * (-.012 + sway * G(t.Gz) * .010) * d / z0);
        }

        /// <summary>The part of <see cref="Level"/> that stays.</summary>
        private static void Zoom(Ctx c, LightInk o, double layer, double height)
        {
            if (!o.D3) return;
            var e = (1 + height * .022) / (1 + layer * .022);
            c.Translate(Wide / 2, High / 2);
            c.Scale(e, e);
            c.Translate(-Wide / 2, -High / 2);
        }

        /// <summary>The g-force within what the composer takes.</summary>
        private static double G(double v) => Kit.Clamp(Finite(v), -3, 3);

        // ---- Memory between pictures ----

        /// <summary>One car driving, as the boxes that show it see it: the inner arc rises fast and falls slowly, so a gear change
        /// does not put it out, and the shift cue always starts at its brightest.</summary>
        private sealed class Flow
        {
            public double Max, BoostMax, Time, Step, CueFrom = double.NaN;
            public long Frame;
            public readonly Dictionary<string, Arc> Arcs = new Dictionary<string, Arc>(StringComparer.Ordinal);

            public sealed class Arc
            {
                public double Value, Aim;
                public long Frame;
            }
        }

        private readonly List<Flow> _flows = new List<Flow>();

        /// <summary>The states come as new objects, so a car is known by its engine and a clock that goes on from the last picture.</summary>
        private Flow FlowOf(LightState t)
        {
            double max = Finite(t.MaxRpm), boost = Finite(t.BoostMax), now = Finite(t.Time);
            Flow? best = null;
            foreach (var f in _flows)
                if (f.Max == max && f.BoostMax == boost && now - f.Time > -.1 && now - f.Time < 1 && (best == null || Math.Abs(now - f.Time) < Math.Abs(now - best.Time))) best = f;
            if (best == null)
            {
                if (_flows.Count >= 8) _flows.RemoveAt(0);
                _flows.Add(best = new Flow { Max = max, BoostMax = boost, Time = now });
            }
            else if (now > best.Time)
            {
                best.Step = now - best.Time;
                best.Time = now;
                best.Frame++;
            }
            return best;
        }

        /// <summary>How full the inner arc is. A car without a turbo leaves the turbo's arc empty, never the power in its place.</summary>
        private static double Measure(LightState t, string arc)
        {
            if (arc == "nada") return 0;
            if (arc == "velocidade") return Share(t.Speed / 400);
            if (arc == "turbo") return t.BoostMax > 0 ? Share(t.Boost / t.BoostMax) : 0;
            return Share(t.Power / t.PowerMax);
        }

        /// <param name="pulse">The shift cue's strength now: seven times a second between full and 45%; 0 without a cue.</param>
        private double Follow(LightState t, LightInk o, out double pulse)
        {
            var flow = FlowOf(t);
            if (!t.ShiftNow) flow.CueFrom = double.NaN;
            else if (double.IsNaN(flow.CueFrom)) flow.CueFrom = Finite(t.Time);
            var kind = o["arco"];
            var aim = Measure(t, kind);
            if (!flow.Arcs.TryGetValue(kind, out var arc)) flow.Arcs[kind] = arc = new Flow.Arc { Value = aim, Aim = aim, Frame = flow.Frame };
            if (arc.Frame != flow.Frame)
            {
                arc.Value += (aim - arc.Value) * (1 - Math.Exp(-flow.Step / (aim > arc.Value ? .06 : .4)));
                arc.Frame = flow.Frame;
            }
            else if (aim != arc.Aim) arc.Value = aim; // The clock stands still (paused, or a value moved by hand): straight there.
            arc.Aim = aim;
            pulse = t.ShiftNow ? .725 + .275 * Math.Cos((Finite(t.Time) - flow.CueFrom) * Kit.Tau * 7) : 0;
            return arc.Value;
        }

        // ---- Pictures kept ----

        /// <summary>The last of one part, each with everything it depends on.</summary>
        private sealed class Shelf<TKey, TValue> where TValue : class
        {
            private readonly List<KeyValuePair<TKey, TValue>> _kept = new List<KeyValuePair<TKey, TValue>>();
            private readonly int _most;

            public Shelf(int most)
            {
                _most = most;
            }

            /// <returns>What is kept under the key; null: it has to be made and given to <see cref="Keep"/>.</returns>
            public TValue? Find(TKey key)
            {
                for (var i = 0; i < _kept.Count; i++)
                    if (EqualityComparer<TKey>.Default.Equals(_kept[i].Key, key))
                    {
                        var hit = _kept[i];
                        if (i > 0)
                        {
                            _kept.RemoveAt(i);
                            _kept.Insert(0, hit);
                        }
                        return hit.Value;
                    }
                return null;
            }

            public TValue Keep(TKey key, TValue value)
            {
                if (_kept.Count >= _most)
                {
                    (_kept[_kept.Count - 1].Value as IDisposable)?.Dispose();
                    _kept.RemoveAt(_kept.Count - 1);
                }
                _kept.Insert(0, new KeyValuePair<TKey, TValue>(key, value));
                return value;
            }
        }

        /// <summary>What the kept pictures of the whole drawing are told apart by, besides what each shows.</summary>
        private static (int wide, int high) Pixels(SKMatrix m) => ((int)Math.Ceiling(Wide * m.ScaleX - .01), (int)Math.Ceiling(High * m.ScaleY - .01));

        /// <summary>An empty picture of a size, to paint on in each frame: kept only so its pixels are not asked for each time.</summary>
        private static Layer Blank(Shelf<(int, int), Layer> shelf, int wide, int high)
        {
            var kept = shelf.Find((wide, high));
            if (kept == null) return shelf.Keep((wide, high), new Layer(wide, high));
            kept.Wipe();
            return kept;
        }

        /// <summary>The scale alone, without where the drawing is put.</summary>
        private static SKMatrix Still(SKMatrix m) => SKMatrix.CreateScale(m.ScaleX, m.ScaleY);

        /// <summary>Where a kept picture, as big as the whole drawing, goes for its height in the 3D, in pixels.</summary>
        private static (double x, double y) Corner3D(SKMatrix m, LightState t, LightInk o, double layer, double height)
        {
            var (dx, dy) = Shift(t, o, layer, height);
            return (m.TransX + dx * m.ScaleX, m.TransY + dy * m.ScaleY);
        }

        /// <summary>Gets the drawing side of a kept picture ready: the units of the model, at its height.</summary>
        private static Ctx Begin(Layer picture, SKMatrix m, LightInk o, double layer, double height)
        {
            var p = picture.C;
            p.SetTransform(m.ScaleX, 0, 0, m.ScaleY, 0, 0);
            Zoom(p, o, layer, height);
            return p;
        }

        /// <summary>
        /// A part of the drawing painted apart and then put in its place. Told to, it starts on a whole pixel, with the rest
        /// inside its own units, so it goes on pixel by pixel: sharp, and several times quicker.
        /// </summary>
        private readonly struct Plate
        {
            public readonly int Wide, High;
            /// <summary>From the part's own units (0, 0 at its corner) to the pixels of its picture.</summary>
            public readonly SKMatrix Units;
            private readonly double _x, _y;

            public Plate(SKMatrix m, double x, double y, double w, double h, bool whole)
            {
                double left = m.TransX + x * m.ScaleX, top = m.TransY + y * m.ScaleY;
                _x = whole ? Math.Floor(left + .001) : left;
                _y = whole ? Math.Floor(top + .001) : top;
                Units = new SKMatrix(m.ScaleX, 0, (float)(left - _x), 0, m.ScaleY, (float)(top - _y), 0, 0, 1);
                Wide = (int)Math.Ceiling(Units.TransX + w * m.ScaleX - .01);
                High = (int)Math.Ceiling(Units.TransY + h * m.ScaleY - .01);
            }

            public void Put(Ctx c, Layer picture)
            {
                if (_x != Math.Floor(_x) || _y != Math.Floor(_y))
                {
                    Slide(picture, c.Target, _x, _y);
                    return;
                }
                c.Save();
                c.SetTransform(1, 0, 0, 1, _x, _y);
                c.DrawImage(picture, 0, 0);
                c.Restore();
            }
        }

        // ---- Pixels by hand: what the library draws too slowly for something done in every frame ----

        /// <summary>Premultiplied colours in one number, alpha first; shares go from 0 to 256.</summary>
        private static uint Premultiplied(SKColor c, double alpha = 1)
        {
            var a = Kit.Clamp(alpha) * c.Alpha;
            uint At(byte v) => (uint)(v * a / 255 + .5);
            return (uint)(a + .5) << 24 | At(c.Red) << 16 | At(c.Green) << 8 | At(c.Blue);
        }

        private static uint Dimmed(uint colour, uint share) => ((colour & 0xFF00FF) * share >> 8 & 0xFF00FF) | ((colour >> 8 & 0xFF00FF) * share & 0xFF00FF00);
        private static uint Over(uint colour, uint under) => colour + Dimmed(under, 256 - (colour >> 24));

        /// <summary>A small piece of a picture, kept as its rows of painted pixels.</summary>
        private sealed unsafe class Sparse
        {
            /// <summary>For each stretch: the row, the first column and how many pixels.</summary>
            private readonly int[] _runs;
            private readonly uint[] _pixels;

            /// <summary>Keeps the part of a picture between two corners.</summary>
            public Sparse(Layer from, int left, int top, int right, int bottom)
            {
                var runs = new List<int>();
                var pixels = new List<uint>();
                left = Math.Max(0, left);
                right = Math.Min(from.Width, right);
                for (var y = Math.Max(0, top); y < Math.Min(from.Height, bottom); y++)
                {
                    var row = (uint*)((byte*)from.Pixels + (long)y * from.RowBytes);
                    for (var x = left; x < right; x++)
                    {
                        if (row[x] == 0) continue;
                        var start = x;
                        for (; x < right && row[x] != 0; x++) pixels.Add(row[x]);
                        runs.Add(y);
                        runs.Add(start);
                        runs.Add(x - start);
                    }
                }
                _runs = runs.ToArray();
                _pixels = pixels.ToArray();
            }

            public void Draw(Layer to)
            {
                fixed (uint* pixels = _pixels)
                {
                    var p = pixels;
                    for (var i = 0; i < _runs.Length; i += 3)
                    {
                        int y = _runs[i], x = _runs[i + 1], n = _runs[i + 2];
                        if (y >= to.Height) return;
                        var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes) + x;
                        var fits = Math.Min(n, to.Width - x);
                        for (var j = 0; j < fits; j++) row[j] = Over(p[j], row[j]);
                        p += n;
                    }
                }
            }
        }

        /// <summary>Puts a picture on another between pixels (it sways in the 3D), leaving out what is empty.</summary>
        /// <param name="runs">The stretches where there is something, as row, first column and length; null = all of it.</param>
        private static unsafe void Slide(Layer from, Layer to, double x, double y, int[]? runs = null)
        {
            double left = Math.Floor(x), top = Math.Floor(y);
            uint fx = (uint)((x - left) * 256), fy = (uint)((y - top) * 256), a = (256 - fx) * (256 - fy) >> 8, b = fx * (256 - fy) >> 8, c = (256 - fx) * fy >> 8, d = 256 - a - b - c;
            int stride = from.RowBytes / 4, count = runs == null ? from.Height - 1 : runs.Length / 3;
            for (var i = 0; i < count; i++)
            {
                int row = runs == null ? i + 1 : runs[i * 3], first = runs == null ? 1 : runs[i * 3 + 1], end = runs == null ? from.Width : first + runs[i * 3 + 2];
                var ty = row + (int)top;
                if (ty < 0 || ty >= to.Height) continue;
                first = Math.Max(first, -(int)left);
                end = Math.Min(end, to.Width - (int)left);
                uint* s = (uint*)from.Pixels + (long)row * stride, above = s - stride, t = (uint*)((byte*)to.Pixels + (long)ty * to.RowBytes) + (int)left;
                if (fx == 0 && fy == 0)
                {
                    for (var j = first; j < end; j++)
                        if (s[j] != 0) t[j] = Over(s[j], t[j]);
                    continue;
                }
                for (var j = first; j < end; j++)
                {
                    uint p = s[j], q = s[j - 1], r = above[j], u = above[j - 1];
                    if ((p | q | r | u) == 0) continue;
                    var mixed = p == q && p == r && p == u ? p
                        : (((p & 0xFF00FF) * a + (q & 0xFF00FF) * b + (r & 0xFF00FF) * c + (u & 0xFF00FF) * d) >> 8 & 0xFF00FF) |
                          ((p >> 8 & 0xFF00FF) * a + (q >> 8 & 0xFF00FF) * b + (r >> 8 & 0xFF00FF) * c + (u >> 8 & 0xFF00FF) * d & 0xFF00FF00);
                    t[j] = Over(mixed, t[j]);
                }
            }
        }

        /// <summary>A picture that is mostly empty, with the stretches where there is something.</summary>
        private sealed unsafe class Thin : IDisposable
        {
            private readonly Layer _picture;
            private readonly int[] _runs;

            public Thin(Layer picture)
            {
                _picture = picture;
                var runs = new List<int>();
                var stride = picture.RowBytes / 4;
                for (var y = 1; y < picture.Height; y++)
                {
                    uint* row = (uint*)picture.Pixels + (long)y * stride, above = row - stride;
                    for (var x = 1; x < picture.Width; x++)
                    {
                        var start = x;
                        while (x < picture.Width && (row[x] | row[x - 1] | above[x] | above[x - 1]) != 0) x++;
                        if (x == start) continue;
                        runs.Add(y);
                        runs.Add(start);
                        runs.Add(x - start);
                    }
                }
                _runs = runs.ToArray();
            }

            public void Draw(Layer to, (double x, double y) at) => Slide(_picture, to, at.x, at.y, _runs);
            public void Dispose() => _picture.Dispose();
        }

        /// <summary>
        /// The pixels between two circles around the middle of the dial, each with its angle and its distance: an arc is painted
        /// from a table of colours by angle, instead of a gradient worked out again for every pixel.
        /// </summary>
        private sealed unsafe class Band
        {
            /// <summary>A turn in the units of <see cref="_angles"/>, and how many of them share a place in a table of colours.</summary>
            private const int Turn = 65536, Shared = 64;
            public const int Table = Turn / Shared;
            /// <summary>How far past both ends the band goes, in turns: room for a soft shadow.</summary>
            private const double Margin = .03;

            private readonly int[] _runs;
            private readonly int[] _angles;
            private readonly float[] _far;
            /// <summary>How much of each pixel a mask lets through (0 to 256), for <see cref="Fill"/>.</summary>
            private readonly uint[] _through;
            /// <summary>Pixels per unit.</summary>
            private readonly double _scale;

            /// <param name="m">From the drawing's units to the pixels of the picture it is painted on.</param>
            /// <param name="mask">A picture whose transparency the band takes, pixel by pixel.</param>
            public Band(SKMatrix m, double x, double y, double from, double to, Layer? mask = null)
            {
                var runs = new List<int>();
                var angles = new List<int>();
                var far = new List<float>();
                var through = new List<uint>();
                double cx = m.TransX + x * m.ScaleX, cy = m.TransY + y * m.ScaleY;
                _scale = (m.ScaleX + m.ScaleY) / 2;
                for (var py = Math.Max(0, (int)(cy - to * m.ScaleY)); py <= cy + to * m.ScaleY; py++)
                {
                    var start = -1;
                    for (var px = Math.Max(0, (int)(cx - to * m.ScaleX)); px <= cx + to * m.ScaleX + 1; px++)
                    {
                        double dx = (px + .5 - cx) / m.ScaleX, dy = (py + .5 - cy) / m.ScaleY, r = Math.Sqrt(dx * dx + dy * dy), turn = (Math.Atan2(dy, dx) - A0) / Kit.Tau;
                        turn -= Math.Floor(turn);
                        if (turn > .95) turn--; // Just before the start.
                        var let = mask == null ? 256 : px < mask.Width && py < mask.Height ? ((uint*)((byte*)mask.Pixels + (long)py * mask.RowBytes))[px] >> 24 : 0;
                        if (r >= from && r <= to && let > 0 && turn > -Margin && turn < Sweep / (Math.PI * 2) + Margin)
                        {
                            if (start < 0) start = px;
                            angles.Add((int)Math.Floor(turn * Turn));
                            far.Add((float)(r * _scale));
                            // A masked band is always painted whole, so its two ends are softened here.
                            var inside = Math.Min(1, .5 + Math.Min(turn + .02 / Kit.Tau, Sweep / (Math.PI * 2) - turn) * Kit.Tau * r * _scale);
                            if (mask != null) through.Add((uint)(Math.Max(0, inside) * (let + (let >> 7))));
                            continue;
                        }
                        if (start < 0) continue;
                        runs.Add(py);
                        runs.Add(start);
                        runs.Add(px - start);
                        start = -1;
                    }
                }
                _runs = runs.ToArray();
                _angles = angles.ToArray();
                _far = far.ToArray();
                _through = through.ToArray();
            }

            /// <summary>Paints the whole band through its mask, where nothing is painted yet.</summary>
            public void Fill(Layer to, uint[] colours)
            {
                fixed (uint* table = colours, through = _through)
                fixed (int* angles = _angles)
                {
                    var at = 0;
                    for (var i = 0; i < _runs.Length; i += 3)
                    {
                        int y = _runs[i], x = _runs[i + 1], n = _runs[i + 2], from = at;
                        at += n;
                        if (y >= to.Height || x + n > to.Width) continue;
                        var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes) + x;
                        for (var j = 0; j < n; j++) row[j] = Dimmed(table[Math.Max(0, angles[from + j]) / Shared], through[from + j]);
                    }
                }
            }

            /// <summary>The shadow last asked for: its size, how dark each pixel is across it (0 to 256), and along it from a round end.</summary>
            private (double radius, double width, double blur) _shadeOf;
            private uint[]? _across;
            private float[]? _along;

            /// <summary>Paints the shadow of an arc: the same arc in one colour, with edges that fade as <paramref name="blur"/> pixels would blur them.</summary>
            public void Shade(Layer to, int left, int top, uint colour, double end, double radius, double width, double blur)
            {
                double Step(double v) => 1 / (1 + Math.Exp(-1.7 * v / blur));
                double middle = radius * _scale, half = width / 2 * _scale, reach = half + blur * 3, cap = half * .8, stop = end * Turn, length = Kit.Tau / Turn;
                if (_across == null || _along == null || _shadeOf != (radius, width, blur))
                {
                    // Worked out once: across the arc for each pixel, and along it at each quarter of a pixel (both ends alike).
                    _shadeOf = (radius, width, blur);
                    _across = new uint[_far.Length];
                    for (var i = 0; i < _far.Length; i++)
                    {
                        var off = Math.Abs(_far[i] - middle);
                        _across[i] = off >= reach ? 0 : (uint)((Step(off + half) - Step(off - half)) * 256);
                    }
                    _along = new float[(int)((reach + cap) * 4) + 2];
                    for (var i = 0; i < _along.Length; i++) _along[i] = (float)Step(i / 4.0 - cap);
                }
                var along = _along;
                var near = reach / (length * Math.Max(1, middle));
                fixed (int* angles = _angles)
                fixed (uint* across = _across)
                {
                    var at = 0;
                    for (var i = 0; i < _runs.Length; i += 3)
                    {
                        int y = _runs[i] + top, x = _runs[i + 1] + left, n = _runs[i + 2], from = at;
                        at += n;
                        if (y < 0 || y >= to.Height || x < 0 || x + n > to.Width) continue;
                        var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes) + x;
                        for (var j = 0; j < n; j++)
                        {
                            var let = across[from + j];
                            if (let == 0) continue;
                            var a = angles[from + j];
                            if (a > stop + near) continue;
                            if (a < near || a > stop - near) let = (uint)(let * Along(along, a * length * middle + cap) * Along(along, (stop - a) * length * middle + cap));
                            if (let > 0) row[j] = Over(Dimmed(colour, let), row[j]);
                        }
                    }
                }
            }

            private static float Along(float[] table, double pixels) => pixels <= 0 ? 0 : table[(int)Math.Min(table.Length - 1, pixels * 4)];

            /// <summary>Paints an arc from the start of the dial.</summary>
            /// <param name="end">Where it ends, in turns from the start.</param>
            /// <param name="red">From here on (in turns) its colour is <paramref name="hot"/>.</param>
            public void Paint(Layer to, uint[] colours, double end, double radius, double width, double red = 1, uint hot = 0)
            {
                // Both ends are softened over a pixel, as the edges are.
                int stop = (int)(end * Turn), turnsRed = (int)(Math.Min(1, red) * Turn);
                float r0 = (float)((radius - width / 2) * _scale - .5), r1 = (float)((radius + width / 2) * _scale + .5), length = (float)(Kit.Tau / Turn);
                var near = (int)(.5 / (length * Math.Max(1, r0))) + 1;
                fixed (uint* table = colours)
                fixed (int* angles = _angles)
                fixed (float* far = _far)
                {
                    var at = 0;
                    for (var i = 0; i < _runs.Length; i += 3)
                    {
                        int y = _runs[i], x = _runs[i + 1], n = _runs[i + 2], from = at;
                        at += n;
                        if (y >= to.Height || x + n > to.Width) continue;
                        var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes) + x;
                        for (var j = 0; j < n; j++)
                        {
                            var a = angles[from + j];
                            if (a > stop + near) continue;
                            var r = far[from + j];
                            if (r <= r0 || r >= r1) continue;
                            var cover = Math.Min(1f, Math.Min(r - r0, r1 - r));
                            if (a < near || a > stop - near)
                            {
                                var past = Math.Max(a - stop, -a) * length * r;
                                if (past >= .5f) continue;
                                cover *= Math.Min(1f, .5f - past);
                            }
                            var let = (uint)(cover * 256);
                            row[j] = Over(Dimmed(a >= turnsRed ? hot : table[a < 0 ? 0 : a / Shared], let), row[j]);
                        }
                    }
                }
            }
        }

        private static readonly double TurnsWhole = Sweep / Kit.Tau;

        /// <summary>Fills a table of colours by angle: a gradient with even stops from the start of the dial to <paramref name="until"/> (in turns).</summary>
        /// <param name="at">The colour and the strength at a share of the way, 0 to 1.</param>
        private static void Fan(uint[] table, int stops, double until, Func<double, (SKColor colour, double alpha)> at)
        {
            var (from, fromAlpha) = at(0);
            var i = 0;
            for (var stop = 1; stop <= stops; stop++)
            {
                var (to, toAlpha) = at(stop / (double)stops);
                double start = until * (stop - 1) / stops * Band.Table, length = until / stops * Band.Table;
                for (; i < Band.Table && (i + .5 < start + length || stop == stops); i++)
                {
                    var p = Kit.Clamp((i + .5 - start) / Math.Max(1e-9, length));
                    table[i] = Premultiplied(Kit.Mix(from, to, p), Kit.Lerp(fromAlpha, toAlpha, p));
                }
                from = to;
                fromAlpha = toAlpha;
            }
        }

        // ---- The outline: box and dial in one line, with soft shoulders where they meet ----

        private enum Part { Whole, Upper, Lower }

        private static void Outline(Ctx c, in Moment k, Part part)
        {
            if (k.Alone)
            {
                if (part != Part.Lower) c.Arc(k.Cx, Cy, Rim, 0, Kit.Tau);
                return;
            }
            const double x0 = BoxLeft - DialX;
            c.Save();
            c.Translate(k.Cx, Cy);
            c.Scale(k.Mirror ? -1 : 1, 1);
            if (part != Part.Lower)
            {
                // From the upper end of the box, over the shoulder, to the top of the dial.
                if (part == Part.Whole)
                {
                    c.MoveTo(x0, 0);
                    c.LineTo(x0, -BoxHalf + Corner);
                    c.ArcTo(x0, -BoxHalf, x0 + Corner, -BoxHalf, Corner);
                }
                else c.MoveTo(x0 + Corner, -BoxHalf);
                c.LineTo(-ShoulderX, -BoxHalf);
                c.Arc(-ShoulderX, -ShoulderY, Shoulder, Math.PI / 2, ShoulderAngle, true);
                c.Arc(0, 0, Rim, Math.PI + ShoulderAngle, part == Part.Whole ? Math.PI * 3 - ShoulderAngle : Math.PI * 1.98);
            }
            if (part == Part.Whole)
            {
                c.Arc(-ShoulderX, ShoulderY, Shoulder, -ShoulderAngle, -Math.PI / 2, true);
                c.LineTo(x0 + Corner, BoxHalf);
                c.ArcTo(x0, BoxHalf, x0, BoxHalf - Corner, Corner);
                c.ClosePath();
            }
            if (part == Part.Lower)
            {
                c.MoveTo(x0 + Corner, BoxHalf);
                c.LineTo(-ShoulderX, BoxHalf);
                c.Arc(-ShoulderX, ShoulderY, Shoulder, -Math.PI / 2, -ShoulderAngle);
                c.Arc(0, 0, Rim, Math.PI - ShoulderAngle, Math.PI * .6, true);
            }
            c.Restore();
        }

        /// <summary>A gradient across the whole drawing, its places in the units of the drawing (turned with it when mirrored).</summary>
        private static Gradient Across(Ctx c, in Moment k, params (double x, SKColor colour)[] stops)
        {
            var g = c.CreateLinearGradient(k.X(0), 0, k.X(Wide), 0);
            foreach (var (x, colour) in stops) g.Add(x / Wide, colour);
            return g;
        }

        public override void Draw(LightLayer layer, Ctx c, LightState t, LightInk o)
        {
            var k = new Moment(t, o);
            switch (layer)
            {
                case LightLayer.Back: Back(c, t, o, k); break;
                case LightLayer.Light: Light(c, t, o, k); break;
                default: Front(c, t, o, k); break;
            }
        }

        // ---- Back: shade, glass and the unlit tracks ----

        private readonly Shelf<(SKMatrix, (SKColor, SKColor, double), (bool, bool, bool), (bool, bool, bool)), Layer> _glass =
            new Shelf<(SKMatrix, (SKColor, SKColor, double), (bool, bool, bool), (bool, bool, bool)), Layer>(10);
        private readonly Shelf<(SKMatrix, SKColor, bool, bool), Thin> _rims = new Shelf<(SKMatrix, SKColor, bool, bool), Thin>(8);
        private readonly Shelf<(SKMatrix, (SKColor, SKColor, SKColor), (double, double), (bool, bool, bool)), Thin> _tracks =
            new Shelf<(SKMatrix, (SKColor, SKColor, SKColor), (double, double), (bool, bool, bool)), Thin>(8);
        private readonly Shelf<(SKMatrix, bool), Band[]> _shadows = new Shelf<(SKMatrix, bool), Band[]>(6);

        private void Back(Ctx c, LightState t, LightInk o, in Moment k)
        {
            var m = c.GetTransform();
            var still = Still(m);
            var (wide, high) = Pixels(m);
            bool cue = t.ShiftNow, strip = o["faixa"] != "nada", inner = o["arco"] != "nada", letters = IsLettering(k.Box);
            var colour = cue ? k.Alert : o.C1;
            var key = (still, (o.C1, colour, o.Shade), (k.Mirror, o.D3, cue), (strip, letters, k.Alone));
            var glass = _glass.Find(key);
            if (glass == null)
            {
                glass = _glass.Keep(key, new Layer(wide, high));
                var p = Begin(glass, m, o, -1, Glass);
                PaintGlass(p, o, k, cue, strip, letters);
                if (!o.D3) PaintRim(p, o, k, colour);
            }
            var at = Corner3D(m, t, o, -1, Glass);
            c.Save();
            c.SetTransform(1, 0, 0, 1, Math.Round(at.x), Math.Round(at.y));
            if (!o.D3) c.Composite = "copy"; // Nothing is on the layer yet.
            c.DrawImage(glass, 0, 0);
            c.Restore();
            var fill = Follow(t, o, out _);
            if (o.D3)
            {
                // In the 3D the glass, which is soft, sways by whole pixels, and its thin edge between them.
                var rimKey = (still, colour, k.Mirror, k.Alone);
                var rim = _rims.Find(rimKey);
                if (rim == null)
                {
                    var picture = new Layer(wide, high);
                    PaintRim(Begin(picture, m, o, -1, Glass), o, k, colour);
                    rim = _rims.Keep(rimKey, new Thin(picture));
                }
                rim.Draw(c.Target, at);
                if (o.Shade > 0) Shadow(c.Target, still, o, k, fill, at);
            }
            // Apart from the glass, which takes longer to paint: where the red zone starts moves while the app learns an engine.
            var trackKey = (still, (o.C1, o.Hot, o.Ink), (k.Max, k.Red), (k.Mirror, o.D3, inner));
            var tracks = _tracks.Find(trackKey);
            if (tracks == null)
            {
                var picture = new Layer(wide, high);
                PaintTracks(Begin(picture, m, o, -1, 0), o, k, inner);
                tracks = _tracks.Keep(trackKey, new Thin(picture));
            }
            tracks.Draw(c.Target, Corner3D(m, t, o, -1, 0));
        }

        private static void PaintGlass(Ctx c, LightInk o, in Moment k, bool cue, bool strip, bool letters)
        {
            var cx = k.Cx;
            SKColor colour = cue ? k.Alert : o.C1, glass = Kit.Mix(Night, o.C1, .07);
            var dense = .93 + .07 * o.Shade; // The shade is the player's; the glass that keeps it readable is not.
            Kit.Shade(c, cx, Cy, 257, 257, .6, o);
            if (!k.Alone) Kit.Shade(c, k.X(250), Cy, 250, 226, .2, o);
            c.BeginPath();
            Outline(c, k, Part.Whole);
            c.FillStyle = Across(c, k, (BoxLeft, Kit.Rgba(glass, .62 * dense)), (200, Kit.Rgba(glass, .72 * dense)), (Wide, Kit.Rgba(glass, .72 * dense)));
            c.Fill();
            c.Save();
            c.Clip();
            if (!k.Alone)
            {
                c.Save();
                c.BeginPath(); // The box alone, without the dial.
                c.Rect(0, 0, Wide, High);
                c.Arc(cx, Cy, Rim, 0, Kit.Tau);
                c.Clip(true);
                if (letters)
                {
                    // Large coloured figures ask for a denser glass.
                    c.FillStyle = Kit.Rgba(glass, .4 * dense);
                    c.FillRect(0, 0, Wide, High);
                }
                if (strip)
                {
                    c.FillStyle = c.CreateLinearGradient(0, StripTop - 26, 0, StripTop + 10).Add(0, Kit.Rgba(glass, 0)).Add(1, Kit.Rgba(glass, (letters ? .17 : .5) * dense));
                    c.FillRect(0, StripTop - 26, Wide, 200);
                }
                // Light that comes in from above and fades, and the dial's own.
                c.FillStyle = c.CreateLinearGradient(0, Cy - BoxHalf, 0, Cy - BoxHalf + 110).Add(0, Kit.Rgba(colour, .2)).Add(.3, Kit.Rgba(colour, .07)).Add(1, Kit.Rgba(colour, 0));
                c.FillRect(0, Cy - BoxHalf, Wide, 110);
                c.FillStyle = c.CreateRadialGradient(cx, Cy, Rim, cx, Cy, Rim + 130).Add(0, Kit.Rgba(colour, .34)).Add(.35, Kit.Rgba(colour, .12)).Add(1, Kit.Rgba(colour, 0));
                c.FillRect(0, 0, Wide, High);
                c.Restore();
            }
            // The dial: denser under the numbers, clearer in the middle.
            var dial = c.CreateRadialGradient(cx, Cy, 0, cx, Cy, Rim);
            foreach (var (p, a) in new[] { (0.0, .28), (.6, .36), (.74, .56), (.95, .56), (1, .4) }) dial.Add(p, Kit.Rgba(glass, a * dense));
            c.FillStyle = dial;
            c.BeginPath();
            c.Arc(cx, Cy, Rim, 0, Kit.Tau);
            c.Fill();
            // At the shift cue the whole glass takes its colour, without blinking.
            if (cue) c.FillStyle = Kit.Rgba(k.Alert, k.Alert == White ? .17 : .27);
            else c.FillStyle = c.CreateLinearGradient(0, Cy - Rim, 0, Cy - Rim + 120).Add(0, Kit.Rgba(o.C1, .12)).Add(1, Kit.Rgba(o.C1, 0));
            c.Fill();
            c.Restore();
        }

        private static void PaintRim(Ctx c, LightInk o, in Moment k, SKColor colour)
        {
            c.BeginPath();
            Outline(c, k, Part.Whole);
            if (!o.D3)
            {
                // The whole edge, nearly invisible, makes one object of box and dial.
                c.LineWidth = 1.4;
                c.StrokeStyle = Kit.Rgba(Kit.Mix(colour, White, .25), .2);
            }
            else
            {
                // The thickness of the glass: a bright thread along the top, a fainter one at the foot.
                c.LineWidth = 2;
                c.StrokeStyle = c.CreateLinearGradient(0, Cy - Rim, 0, Cy + Rim).Add(0, Kit.Rgba(Kit.Mix(colour, White, .7), .55))
                    .Add(.45, Kit.Rgba(Kit.Mix(colour, White, .5), .14)).Add(1, Kit.Rgba(Kit.Mix(colour, White, .5), .34));
            }
            c.Stroke();
        }

        /// <summary>The tracks of the two arcs, at the arcs' own height; the red zone is already marked on the revs'.</summary>
        private static void PaintTracks(Ctx c, LightInk o, in Moment k, bool inner)
        {
            var cx = k.Cx;
            void Track(double r, double a, double b, double w, SKColor colour, double alpha)
            {
                c.BeginPath();
                c.Arc(cx, Cy, r, a, b);
                c.LineWidth = w;
                c.StrokeStyle = Kit.Rgba(colour, alpha);
                c.Stroke();
            }
            Track(RevRadius, A0, k.Angle(k.Red), 7, Kit.Mix(o.C1, o.Ink, .4), .22);
            Track(RevRadius, k.Angle(k.Red), A1, 7, o.Hot, .6);
            if (!inner) return;
            Track(InnerRadius, A0, A1, InnerWidth, o.C1, .16);
            Track(InnerRadius + InnerWidth / 2, A0, A1, 1, o.C1, .4);
            Track(InnerRadius - InnerWidth / 2, A0, A1, 1, o.C1, .25);
        }

        /// <summary>The shadow the two lit arcs cast on the glass, a little below them.</summary>
        private void Shadow(Layer to, SKMatrix still, LightInk o, in Moment k, double fill, (double x, double y) at)
        {
            var key = (still, k.Mirror);
            var bands = _shadows.Find(key);
            if (bands == null)
            {
                var zoom = (1 + Glass * .022) / (1 - .022);
                var units = new SKMatrix((float)(still.ScaleX * zoom), 0, (float)(Wide / 2 * (1 - zoom) * still.ScaleX),
                                         0, (float)(still.ScaleY * zoom), (float)(High / 2 * (1 - zoom) * still.ScaleY), 0, 0, 1);
                // One band for each arc, as wide as its shadow spreads.
                bands = _shadows.Keep(key, new[]
                {
                    new Band(units, k.Cx + 3, Cy + 9, RevRadius - 24, RevRadius + 24),
                    new Band(units, k.Cx + 3, Cy + 9, InnerRadius - 28, InnerRadius + 28),
                });
            }
            int left = (int)Math.Round(at.x), top = (int)Math.Round(at.y);
            var colour = Premultiplied(Black, .5 * o.Shade);
            bands[0].Shade(to, left, top, colour, (k.Angle(k.Rpm) - A0) / Kit.Tau, RevRadius, 10, 6);
            if (fill > .01) bands[1].Shade(to, left, top, colour, TurnsWhole * fill, InnerRadius, InnerWidth, 6);
        }

        // ---- Light ----

        private readonly Shelf<(SKMatrix, bool), Band> _revBands = new Shelf<(SKMatrix, bool), Band>(6), _innerBands = new Shelf<(SKMatrix, bool), Band>(6);
        private readonly Shelf<(SKMatrix, bool, bool), Band> _discs = new Shelf<(SKMatrix, bool, bool), Band>(6);
        private readonly Shelf<(int, int), Layer> _discPictures = new Shelf<(int, int), Layer>(4);
        private readonly uint[] _table = new uint[Band.Table];

        private void Light(Ctx c, LightState t, LightInk o, in Moment k)
        {
            double cx = k.Cx, fill = Follow(t, o, out var pulse);
            var cue = t.ShiftNow;
            var alert = k.Alert;
            SKColor from = cue ? alert : o.C2, to = cue ? Kit.Mix(alert, White, .12) : o.C1;

            Disc(c, t, o, k, fill, from, to);

            // The inner arc.
            if (fill > .004 && o["arco"] != "nada")
            {
                double a = A0 + Sweep * fill, r0 = InnerRadius - InnerWidth / 2, r1 = InnerRadius + InnerWidth / 2;
                var key = (c.GetTransform(), k.Mirror);
                var band = _innerBands.Find(key) ?? _innerBands.Keep(key, new Band(key.Item1, cx, Cy, r0 - 2, r1 + 2));
                Fan(_table, 48, TurnsWhole, p => (Kit.Mix(from, to, p), .7 + .3 * Math.Min(1, p / fill)));
                band.Paint(c.Target, _table, TurnsWhole * fill, InnerRadius, InnerWidth);
                SKColor paleFrom = Kit.Mix(from, White, .6), paleTo = Kit.Mix(to, White, .6);
                Fan(_table, 48, TurnsWhole, p => (Kit.Mix(paleFrom, paleTo, p), .15 + .75 * Math.Min(1, p / fill)));
                band.Paint(c.Target, _table, TurnsWhole * fill, r0 + 1.5, 2.5);
                double x = Math.Cos(a), y = Math.Sin(a);
                Kit.Line(c, cx + x * r0, Cy + y * r0, cx + x * r1, Cy + y * r1, 3.5, Kit.Mix(to, White, .7), core: 0);
            }
            Revs(c, t, o, k, pulse);
            Edges(c, t, o, k);
            // What the player put in the box: on this layer, to glow.
            c.Save();
            Level(c, t, o, 0, Glass / 2);
            InBox(c, t, o, k, false);
            c.Restore();
        }

        /// <summary>The disc of light: born at the inner arc and gone before the middle, combed like optical fibre.</summary>
        private void Disc(Ctx c, LightState t, LightInk o, in Moment k, double fill, SKColor from, SKColor to)
        {
            const double inside = InnerRadius - InnerWidth / 2, half = 156;
            var cue = t.ShiftNow;
            var least = cue ? k.Alert == White ? .5 : .95 : o["arco"] == "nada" ? .7 : .5;
            Fan(_table, 48, TurnsWhole, p => (Kit.Mix(from, to, p), cue ? least
                : Math.Max(least, p <= fill ? .58 + .37 * Math.Pow(p / Math.Max(fill, .01), 2) : fill > .02 ? .95 * Math.Exp(-(p - fill) * 16) : 0)));
            // Flat, straight onto the layer. In the 3D it lies nearer the glass and sways, so it is painted apart.
            c.Save();
            Level(c, t, o, 0, Glass / 2);
            var m = c.GetTransform();
            var units = m;
            if (o.D3) units = new SKMatrix(m.ScaleX, 0, (float)((half - k.Cx) * m.ScaleX), 0, m.ScaleY, (float)((half - Cy) * m.ScaleY), 0, 0, 1);
            var key = (units, k.Mirror, o.D3);
            var band = _discs.Find(key) ?? _discs.Keep(key, MakeDisc(units, k.Cx, inside, half));
            if (o.D3)
            {
                var picture = Blank(_discPictures, (int)Math.Ceiling(half * 2 * m.ScaleX), (int)Math.Ceiling(half * 2 * m.ScaleY));
                band.Fill(picture, _table);
                Slide(picture, c.Target, m.TransX - units.TransX, m.TransY - units.TransY);
            }
            else band.Fill(c.Target, _table);
            c.Restore();
        }

        /// <summary>The pixels of the disc, each with how much light its fading and the comb let through.</summary>
        private static Band MakeDisc(SKMatrix units, double cx, double inside, double half)
        {
            using (var mask = new Layer((int)Math.Ceiling(units.TransX + (cx + half) * units.ScaleX), (int)Math.Ceiling(units.TransY + (Cy + half) * units.ScaleY)))
            {
                var p = mask.C;
                p.SetTransform(units);
                var fade = p.CreateRadialGradient(cx, Cy, 70, cx, Cy, inside);
                foreach (var (at, alpha) in new[] { (0.0, 0.0), (.3, .04), (.6, .18), (.82, .45), (1, .95) }) fade.Add(at, Kit.Rgba(Black, alpha));
                p.FillStyle = fade;
                p.FillRect(cx - half, Cy - half, half * 2, half * 2);
                p.Composite = "destination-out";
                p.LineWidth = 1.1;
                p.StrokeStyle = Kit.Rgba(Black, .5);
                p.BeginPath();
                for (var a = A0; a <= A1; a += Math.PI / 150)
                {
                    p.MoveTo(cx + Math.Cos(a) * 62, Cy + Math.Sin(a) * 62);
                    p.LineTo(cx + Math.Cos(a) * 156, Cy + Math.Sin(a) * 156);
                }
                p.Stroke();
                return new Band(units, cx, Cy, 70, inside + .5, mask);
            }
        }

        /// <summary>
        /// The arc of the revs: from the first colour to the second, and the red zone's exactly where it starts. It grows fatter up to
        /// the shift point, where a ring around the dial pulses.
        /// </summary>
        private void Revs(Ctx c, LightState t, LightInk o, in Moment k, double pulse)
        {
            var cx = k.Cx;
            var cue = t.ShiftNow;
            double now = k.Angle(k.Rpm), shift = Share(t.Shift), width = Kit.Lerp(8, 13, shift * shift), red = k.Max > 0 ? k.Red / k.Max : 1, at = k.Max > 0 ? k.Rpm / k.Max : 0;
            var key = (c.GetTransform(), k.Mirror);
            var band = _revBands.Find(key) ?? _revBands.Keep(key, new Band(key.Item1, cx, Cy, RevRadius - 8, RevRadius + 8));
            for (var pass = 0; pass < 2; pass++)
            {
                // The arc, then a nearly white thread in its middle, which fades in towards the revs of now.
                var thread = pass == 1;
                var white = thread ? .8 : 0;
                Fan(_table, 24, red * TurnsWhole, p =>
                {
                    var near = at > 0 ? Math.Min(1, p * red / at) : 1;
                    return (Kit.Mix(Kit.Tone(o, p), White, white), (.62 + .38 * near) * (thread ? .75 * near * near * near : 1));
                });
                var hot = Premultiplied(Kit.Mix(o.Hot, White, white), thread ? .5 : 1);
                band.Paint(c.Target, _table, (now - A0) / Kit.Tau, RevRadius, thread ? width * .34 : width, red * TurnsWhole, hot);
            }
            if (cue)
            {
                c.Save();
                c.GlobalAlpha = pulse;
                c.BeginPath();
                c.Arc(cx, Cy, Rim + 1.5, 0, Kit.Tau);
                c.LineWidth = 11;
                c.StrokeStyle = k.Alert;
                c.Stroke();
                c.LineWidth = 4;
                c.StrokeStyle = Kit.Mix(k.Alert, White, .85);
                c.Stroke();
                c.Restore();
            }
            var tip = cue ? White : Kit.RevTone(t, o, k.Rpm);
            double x = Math.Cos(now), y = Math.Sin(now);
            Kit.Line(c, cx + x * 211, Cy + y * 211, cx + x * 230, Cy + y * 230, cue ? 6 : 5, Kit.Mix(tip, White, .65), core: .9, cap: "round");
        }

        private readonly Shelf<(SKMatrix, SKColor, SKColor, (bool, bool, bool, bool)), Thin> _edges = new Shelf<(SKMatrix, SKColor, SKColor, (bool, bool, bool, bool)), Thin>(8);

        /// <summary>One thread that leaves the box, goes over the shoulder and holds the dial, with its corners open; in the 3D it lies on the glass.</summary>
        private void Edges(Ctx c, LightState t, LightInk o, in Moment k)
        {
            var strip = o["faixa"] != "nada";
            SKColor near = t.ShiftNow ? k.Alert : o.C1, far = t.ShiftNow ? k.Alert : o.C2;
            var m = c.GetTransform();
            var key = (Still(m), near, far, (k.Mirror, o.D3, strip, k.Alone));
            var edges = _edges.Find(key);
            if (edges == null)
            {
                var (wide, high) = Pixels(m);
                var picture = new Layer(wide, high);
                PaintEdges(Begin(picture, m, o, 0, Glass), k, near, far, strip);
                edges = _edges.Keep(key, new Thin(picture));
            }
            edges.Draw(c.Target, Corner3D(m, t, o, 0, Glass));
        }

        private static void PaintEdges(Ctx c, in Moment k, SKColor near, SKColor far, bool strip)
        {
            c.BeginPath();
            Outline(c, k, Part.Upper);
            c.LineWidth = 2.2;
            c.StrokeStyle = Across(c, k, (40, Kit.Rgba(far, 0)), (170, Kit.Rgba(far, .5)), (430, Kit.Rgba(Kit.Mix(near, White, .35), .95)), (560, Kit.Rgba(near, .55)),
                                   (790, Kit.Rgba(near, .12)), (Wide, Kit.Rgba(near, 0)));
            c.Stroke();
            c.BeginPath();
            Outline(c, k, Part.Lower);
            c.LineWidth = 2;
            c.StrokeStyle = Across(c, k, (40, Kit.Rgba(far, 0)), (190, Kit.Rgba(far, .35)), (430, Kit.Rgba(near, .7)), (540, Kit.Rgba(near, .3)), (620, Kit.Rgba(near, 0)));
            c.Stroke();
            if (k.Alone) return;
            const double top = Cy - BoxHalf + 30, foot = Cy + BoxHalf - 30;
            c.BeginPath();
            c.MoveTo(k.X(BoxLeft + 1), top);
            c.LineTo(k.X(BoxLeft + 1), foot);
            c.LineWidth = 2.4;
            c.StrokeStyle = c.CreateLinearGradient(0, top, 0, foot).Add(0, Kit.Rgba(far, 0)).Add(.5, Kit.Rgba(far, .85)).Add(1, Kit.Rgba(far, 0));
            c.Stroke();
            if (!strip) return;
            c.BeginPath();
            c.MoveTo(k.X(40), StripTop);
            c.LineTo(k.X(455), StripTop);
            c.LineWidth = 1.5;
            c.StrokeStyle = Across(c, k, (40, Kit.Rgba(near, 0)), (220, Kit.Rgba(near, .55)), (455, Kit.Rgba(near, 0)));
            c.Stroke();
        }

        // ---- The box ----

        private void InBox(Ctx c, LightState t, LightInk o, in Moment k, bool front)
        {
            var noStrip = o["faixa"] == "nada";
            if (k.Box == "minimapa")
            {
                if (!front) Map(c, t, o, k, noStrip);
                return;
            }
            var letters = IsLettering(k.Box);
            if (letters != front) return;
            double x = letters ? 56 : 32, w = letters ? 350 : 400;
            Kit.Piece(c, k.Box, k.Left(x, w), Cy - BoxHalf + 8, w, noStrip ? 2 * BoxHalf - 20 : 240, t, o, "s6");
        }

        // ---- The map of its own: the road lying down, as on a car's navigator, as big as the whole box ----

        private const double MapWide = 424;
        /// <summary>How far the eye stands from the ground it looks at, how high, and the scale: what lies the road down.</summary>
        private const double Eye = 520, Tilt = 350, MapScale = .95;
        /// <summary>Metres behind the car after which nothing is drawn: past it the ground would turn over.</summary>
        private const double Behind = -165;
        /// <summary>The road is lit for this many steps ahead of the car (more without a strip), and dim for these behind it.</summary>
        private const int AheadSteps = 64, AheadStepsTall = 84, BehindSteps = 16;
        /// <summary>The shortest stretch of road worth a stroke of its own, in units.</summary>
        private const double Least = 3;
        /// <summary>Metres of a step, the mock-up's: an outline with its points farther apart is walked in shares of a point.</summary>
        private const double StepMetres = 12.185;

        private readonly Shelf<(int, int), Layer> _maps = new Shelf<(int, int), Layer>(4);
        private readonly Shelf<(SKMatrix, int, int), uint[][]> _mapFades = new Shelf<(SKMatrix, int, int), uint[][]>(6);
        private readonly List<(TrackPoint[] track, bool closed, double metres)> _spacings = new List<(TrackPoint[], bool, double)>();
        private readonly Piece[] _pieces = new Piece[AheadStepsTall + BehindSteps + 1];

        /// <summary>A point of the ground on the map: its place, its size (1 at the car) and how many metres ahead it is.</summary>
        private struct Spot
        {
            public double X, Y, Size, Ahead;
        }

        /// <summary>A stretch of the road, with its light (1 at the car), how far it is (0 to 1) and how much it thins out at the end.</summary>
        private struct Piece
        {
            public Spot From, To;
            public double Lit, Far, End;
            /// <summary>Too short to be drawn by itself.</summary>
            public bool Short;
        }

        /// <summary>The ground as the car sees it: always pointing up.</summary>
        private readonly struct View
        {
            private readonly TrackPoint[] _track;
            private readonly bool _closed;
            private readonly double _x, _y, _fx, _fy, _px, _py;

            /// <param name="at">The car's place, in points of the track.</param>
            /// <param name="reach">How far the direction looks, in points.</param>
            /// <param name="px">Where the car is on the map.</param>
            public View(TrackPoint[] track, bool closed, double at, double reach, double px, double py)
            {
                this = default;
                _track = track;
                _closed = closed;
                _px = px;
                _py = py;
                _fy = -1;
                if (track.Length < 2) return;
                At(at, out _x, out _y);
                At(at - .8 * reach, out var ax, out var ay);
                At(at + 1.6 * reach, out var bx, out var by);
                var l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                if (!(l > 0)) return;
                _fx = (bx - ax) / l;
                _fy = (by - ay) / l;
            }

            public double X => _x;
            public double Y => _y;

            /// <summary>A place along the track, in points; off the ends of an open one, straight on.</summary>
            public void At(double j, out double x, out double y)
            {
                var n = _track.Length;
                var b = Math.Floor(j);
                int i, next;
                if (_closed)
                {
                    i = (int)(((b % n) + n) % n);
                    next = (i + 1) % n;
                }
                else
                {
                    i = (int)Math.Max(0, Math.Min(n - 2, b));
                    b = i;
                    next = i + 1;
                }
                var f = j - b;
                TrackPoint p = _track[i], q = _track[next];
                x = p.X + (q.X - p.X) * f;
                y = p.Y + (q.Y - p.Y) * f;
            }

            public double AheadOf(double x, double y) => (x - _x) * _fx + (y - _y) * _fy;

            public Spot Project(double x, double y)
            {
                x -= _x;
                y -= _y;
                double ahead = x * _fx + y * _fy, side = y * _fx - x * _fy, k = Eye / (Eye + Math.Max(-170, ahead));
                return new Spot { X = _px + side * MapScale * k, Y = _py - Tilt + Tilt * k, Size = k, Ahead = ahead };
            }

            public Spot Along(double j)
            {
                At(j, out var x, out var y);
                return Project(x, y);
            }

            /// <summary>The road at a place along it, and its angle on the map.</summary>
            public Spot Across(double j, double reach, out double angle)
            {
                Spot p = Along(j - .4 * reach), q = Along(j + .4 * reach);
                angle = Math.Atan2(q.Y - p.Y, q.X - p.X);
                return new Spot { X = (p.X + q.X) / 2, Y = (p.Y + q.Y) / 2, Size = p.Size, Ahead = p.Ahead };
            }
        }

        /// <summary>The mean distance between two points of a track.</summary>
        private double Spacing(TrackPoint[] track, bool closed)
        {
            foreach (var s in _spacings)
                if (ReferenceEquals(s.track, track) && s.closed == closed) return s.metres;
            var n = closed ? track.Length : track.Length - 1;
            double total = 0;
            for (var i = 0; i < n; i++)
            {
                TrackPoint a = track[i], b = track[(i + 1) % track.Length];
                total += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            }
            var metres = Finite(total / Math.Max(1, n));
            if (_spacings.Count >= 8) _spacings.RemoveAt(0);
            _spacings.Add((track, closed, metres));
            return metres;
        }

        private void Map(Ctx c, LightState t, LightInk o, in Moment k, bool tall)
        {
            double w = MapWide, h = (tall ? Cy + BoxHalf : StripTop) - (Cy - BoxHalf) - 4;
            var place = new Plate(c.GetTransform(), k.Left(BoxLeft + 2, w), Cy - BoxHalf + 2, w, h, !o.D3);
            var map = Blank(_maps, place.Wide, place.High);
            var m = map.C;
            m.Save();
            m.SetTransform(place.Units);
            m.LineCap = m.LineJoin = "round";

            var track = t.Track;
            int n = track.Length, most = tall ? AheadStepsTall : AheadSteps;
            var closed = t.TrackClosed;
            double last = n - 1, prog = Share(t.Prog), i = prog * (closed ? n : last);
            var metres = n < 2 ? 0 : Spacing(track, closed);
            var step = metres > 0 ? StepMetres / metres : 1;
            if (step > .85 && step < 1.18) step = 1;
            var reach = Math.Max(.3, step);
            // The car at the foot and the road ahead of it. Where the path ends (free roam knows only what was driven), the car
            // goes up to the middle and the road behind it lights up instead.
            var ended = closed || n < 2 ? 0 : 1 - Share(((last - i) / step - 1.5) / 12);
            double px = k.Mirror ? w - 206 : 206, py = h - 58 - ended * (h * .5 - 58);
            var view = new View(track, closed, i, reach, px, py);

            Ground(map, place.Units, view, Premultiplied(Kit.Mix(o.C1, o.Ink, .3), .17));
            if (metres > 0)
            {
                // On a tiny circuit, never round it twice.
                var ahead = closed ? Math.Max(1, (int)Math.Min(most, Math.Floor(n / step) - BehindSteps)) : most;
                Rest(m, view, Kit.Rgba(o.C1, .22), closed, n, i, ahead * step, BehindSteps * step, step < 1);
                Road(map, place.Units, view, o, closed, last, i, step, ahead, ended);
                // A path driven in free roam has no start line.
                if (closed || t.Mode != LightMode.Free) StartLine(m, view, o, reach);
            }
            Fade(map, place, w, h);

            Halo(map, place.Units, px, py, 46, Kit.Mix(o.C1, White, .25), .55);
            if (metres > 0 && t.Ghost != null) Ghost(map, place.Units, view, t, k, closed, n, i, reach, metres, px, py, h, o.Ghost);
            Arrow(m, px, py, 0, 21, o.Ink, Kit.Hex("#05080c"));
            m.Restore();
            place.Put(c, map);
        }

        /// <summary>A grid on the ground, fixed to the world: it runs with the car. What lies behind the eye is cut off.</summary>
        private static void Ground(Layer map, SKMatrix units, in View view, uint colour)
        {
            const double cell = 90, near = -160;
            const int count = 13;
            double gx = Kit.Round(view.X / cell), gy = Kit.Round(view.Y / cell);
            for (var i = -count; i <= count; i++)
                for (var way = 0; way < 2; way++)
                {
                    double ax, ay, bx, by;
                    if (way == 0)
                    {
                        ax = bx = (gx + i) * cell;
                        ay = (gy - count) * cell;
                        by = (gy + count) * cell;
                    }
                    else
                    {
                        ay = by = (gy + i) * cell;
                        ax = (gx - count) * cell;
                        bx = (gx + count) * cell;
                    }
                    double za = view.AheadOf(ax, ay), zb = view.AheadOf(bx, by);
                    if (za < near && zb < near) continue;
                    if (za < near || zb < near)
                    {
                        double f = (near - za) / (zb - za), x = ax + (bx - ax) * f, y = ay + (by - ay) * f;
                        if (za < near)
                        {
                            ax = x;
                            ay = y;
                        }
                        else
                        {
                            bx = x;
                            by = y;
                        }
                    }
                    Spot p = view.Project(ax, ay), q = view.Project(bx, by);
                    Thread(map, p.X * units.ScaleX + units.TransX, p.Y * units.ScaleY + units.TransY, q.X * units.ScaleX + units.TransX, q.Y * units.ScaleY + units.TransY,
                           (units.ScaleX + units.ScaleY) / 2, colour);
                }
        }

        /// <summary>A thin straight line on an empty picture. Where two cross, the stronger stays: the grid is one stroke, even at its knots.</summary>
        private static unsafe void Thread(Layer to, double x0, double y0, double x1, double y1, double width, uint colour)
        {
            // Along the longer way, a pixel at a time, with the line's thickness measured across the other.
            var steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            if (steep) (x0, y0, x1, y1) = (y0, x0, y1, x1);
            if (x0 > x1) (x0, y0, x1, y1) = (x1, y1, x0, y0);
            if (!(x1 > x0)) return;
            int along = steep ? to.Height : to.Width, across = steep ? to.Width : to.Height, stride = to.RowBytes / 4;
            double slope = (y1 - y0) / (x1 - x0), half = width * Math.Sqrt(1 + slope * slope) / 2;
            int first = (int)Math.Max(0, Math.Ceiling(x0 - .5)), end = (int)Math.Min(along, Math.Ceiling(x1 - .5));
            var pixels = (uint*)to.Pixels;
            var middle = y0 + (first + .5 - x0) * slope;
            for (var i = first; i < end; i++, middle += slope)
            {
                double low = middle - half, high = middle + half;
                if (high <= 0 || low >= across) continue;
                for (int j = (int)Math.Max(0, low), last = (int)Math.Min(across - 1, high); j <= last; j++)
                {
                    var p = pixels + (steep ? (long)i * stride + j : (long)j * stride + i);
                    var part = Dimmed(colour, (uint)(Math.Max(0, Math.Min(high, j + 1) - Math.Max(low, j)) * 256));
                    if (part > *p) *p = part;
                }
            }
        }

        /// <summary>A short thick line in a full colour, with a round end.</summary>
        /// <param name="open">Its start is left square: the next stretch of the road covers it with its own end.</param>
        private static unsafe void Stroke(Layer to, float x0, float y0, float x1, float y1, float half, uint colour, bool open)
        {
            float dx = x1 - x0, dy = y1 - y0, length = dx * dx + dy * dy, share = length > 0 ? 1 / length : 0, reach = half + .5f, solid = Math.Max(0, half - .5f);
            float outer = reach * reach, inner = solid * solid, least = open && length > 0 ? -.5f * (float)Math.Sqrt(share) : float.MinValue;
            int left = (int)Math.Max(0, Math.Min(x0, x1) - reach), right = (int)Math.Min(to.Width - 1, Math.Max(x0, x1) + reach);
            int top = (int)Math.Max(0, Math.Min(y0, y1) - reach), foot = (int)Math.Min(to.Height - 1, Math.Max(y0, y1) + reach);
            for (var y = top; y <= foot; y++)
            {
                var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes);
                var py = y + .5f - y0;
                for (var x = left; x <= right; x++)
                {
                    float px = x + .5f - x0, t = (px * dx + py * dy) * share;
                    if (t < least) continue;
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    float ex = px - t * dx, ey = py - t * dy, far = ex * ex + ey * ey;
                    if (far >= outer) continue;
                    row[x] = far <= inner ? colour : Over(Dimmed(colour, (uint)(Math.Min(1f, reach - (float)Math.Sqrt(far)) * 256)), row[x]);
                }
            }
        }

        /// <summary>The rest of the circuit, very dim, only to know where one is.</summary>
        private static void Rest(Ctx m, in View view, SKColor colour, bool closed, int n, double i, double ahead, double behind, bool coarse)
        {
            m.BeginPath();
            // A circuit goes on round to behind the car; an open one has what comes after and what came before.
            for (var part = 0; part < (closed ? 1 : 2); part++)
            {
                double from = part == 0 ? i + ahead : 0, to = closed ? i + n - behind : part == 0 ? n - 1 : i - behind;
                var loose = true;
                void Add(in Spot p)
                {
                    if (p.Ahead < Behind)
                    {
                        loose = true;
                        return;
                    }
                    if (loose) m.MoveTo(p.X, p.Y);
                    else m.LineTo(p.X, p.Y);
                    loose = false;
                }
                // Points far apart would leave a hole between the lit road and the next one.
                if (coarse && from < to) Add(view.Along(from));
                for (var j = Math.Ceiling(from); j <= to; j++) Add(view.Along(j));
            }
            m.LineWidth = 4;
            m.StrokeStyle = colour;
            m.Stroke();
        }

        /// <summary>The road: an edge of light and a dark middle, lit ahead and dim where it was driven, thinning out into the circuit's line.</summary>
        private void Road(Layer map, SKMatrix units, in View view, LightInk o, bool closed, double last, double i, double step, int ahead, double ended)
        {
            var count = 0;
            for (var j = ahead; j > -BehindSteps; j--)
            {
                double a = i + (j - 1) * step, b = i + j * step;
                if (!closed)
                {
                    a = Math.Max(0, a);
                    b = Math.Min(last, b);
                    if (b <= a) continue;
                }
                var p = view.Along(a);
                if (p.Ahead <= Behind) continue;
                var q = view.Along(b);
                // Far away a step is a pixel or two: it joins the one before it until there is something to see.
                if (count > 0 && j > 0)
                {
                    ref var before = ref _pieces[count - 1];
                    if (before.Short)
                    {
                        before.From = p;
                        before.Short = Math.Abs(p.X - before.To.X) + Math.Abs(p.Y - before.To.Y) < Least;
                        continue;
                    }
                }
                var past = .34 * (1 + j / (double)BehindSteps);
                _pieces[count++] = new Piece
                {
                    From = p, To = q, Short = Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) < Least,
                    Lit = j > 0 ? 1 - j / (double)ahead : Kit.Lerp(past, 1 + j / (double)BehindSteps, ended),
                    Far = j > 0 ? j / (double)ahead : -j / (double)BehindSteps * .6 * ended,
                    End = Math.Min(1, (ahead - j + 1) / 16.0),
                };
            }
            var under = Kit.Mix(Night, o.C1, .12);
            for (var pass = 0; pass < 3; pass++)
                for (var n = 0; n < count; n++)
                {
                    ref var s = ref _pieces[n];
                    var size = Math.Pow(s.From.Size, .75) * (.22 + .78 * s.End);
                    var width = pass == 0 ? 26 * size : pass == 1 ? 19 * size : 19 * size - 4.6;
                    var lit = pass == 1 ? .3 + .7 * Math.Pow(s.Lit, .45) : .1 + .55 * s.Lit * s.Lit;
                    var colour = pass == 0 ? under : Kit.Mix(under, Kit.Mix(o.C1, o.C2, Math.Min(1, s.Far * 1.8)), lit);
                    Stroke(map, (float)(s.From.X * units.ScaleX + units.TransX), (float)(s.From.Y * units.ScaleY + units.TransY),
                           (float)(s.To.X * units.ScaleX + units.TransX), (float)(s.To.Y * units.ScaleY + units.TransY),
                           (float)(Math.Max(1, width) * (units.ScaleX + units.ScaleY) / 4), Premultiplied(colour), n < count - 1);
                }
        }

        private static void StartLine(Ctx m, in View view, LightInk o, double reach)
        {
            var at = view.Across(0, reach, out var angle);
            if (at.Ahead <= -120) return;
            m.Save();
            m.Translate(at.X, at.Y);
            m.Rotate(angle);
            var z = Math.Pow(at.Size, .75) * 5.4;
            for (var a = 0; a < 2; a++)
                for (var b = -3; b < 3; b++)
                {
                    m.FillStyle = ((a + b) & 1) != 0 ? new SKColor(5, 7, 10) : o.Ink;
                    m.FillRect((a - 1) * z, b * z, z, z);
                }
            m.Restore();
        }

        /// <summary>The map's edges fade away, without a frame.</summary>
        private unsafe void Fade(Layer map, in Plate place, double w, double h)
        {
            var key = (place.Units, place.Wide, place.High);
            var shares = _mapFades.Find(key);
            if (shares == null)
            {
                var units = place.Units;
                shares = _mapFades.Keep(key, new[]
                {
                    Shares(place.High, units.TransY, h * units.ScaleY, (0, 0), (.1, .35), (.3, 1), (.9, 1), (1, .1)),
                    Shares(place.Wide, units.TransX, w * units.ScaleX, (0, 0), (.12, 1), (.88, 1), (1, 0)),
                });
            }
            uint[] rows = shares[0], columns = shares[1];
            // Most of the map is left as it is: only the columns near the sides, and the rows above and below.
            int left = 0, right = map.Width;
            while (left < right && columns[left] < 256) left++;
            while (right > left && columns[right - 1] < 256) right--;
            for (var y = 0; y < map.Height; y++)
            {
                var p = (uint*)((byte*)map.Pixels + (long)y * map.RowBytes);
                var whole = rows[y] == 256;
                for (var x = 0; x < map.Width; x++)
                {
                    if (whole && x == left) x = right;
                    if (x < map.Width && p[x] != 0) p[x] = Dimmed(p[x], rows[y] * columns[x] >> 8);
                }
            }
        }

        /// <summary>A gradient of strength along <paramref name="count"/> pixels, from 0 to 256.</summary>
        private static uint[] Shares(int count, double start, double length, params (double at, double alpha)[] stops)
        {
            var shares = new uint[count];
            for (var i = 0; i < count; i++)
            {
                double p = Kit.Clamp((i + .5 - start) / length);
                var n = 1;
                while (n < stops.Length - 1 && p > stops[n].at) n++;
                var (a, b) = (stops[n - 1], stops[n]);
                shares[i] = (uint)Math.Round(256 * Kit.Lerp(a.alpha, b.alpha, (p - a.at) / (b.at - a.at)));
            }
            return shares;
        }

        /// <summary>A round light that fades evenly from its centre.</summary>
        private static unsafe void Halo(Layer map, SKMatrix units, double x, double y, double radius, SKColor colour, double alpha)
        {
            float cx = (float)(x * units.ScaleX + units.TransX), cy = (float)(y * units.ScaleY + units.TransY), rx = (float)(radius * units.ScaleX), ry = (float)(radius * units.ScaleY);
            uint full = Premultiplied(colour);
            var strength = (float)(alpha * 256);
            int left = (int)Math.Max(0, cx - rx), right = (int)Math.Min(map.Width - 1, cx + rx), top = (int)Math.Max(0, cy - ry), foot = (int)Math.Min(map.Height - 1, cy + ry);
            for (var py = top; py <= foot; py++)
            {
                var row = (uint*)((byte*)map.Pixels + (long)py * map.RowBytes);
                var dy = (py + .5f - cy) / ry;
                for (var px = left; px <= right; px++)
                {
                    float dx = (px + .5f - cx) / rx, far = dx * dx + dy * dy;
                    if (far < 1) row[px] = Over(Dimmed(full, (uint)((1 - (float)Math.Sqrt(far)) * strength)), row[px]);
                }
            }
        }

        private static void Arrow(Ctx m, double x, double y, double angle, double s, SKColor colour, SKColor edge)
        {
            m.Save();
            m.Translate(x, y);
            m.Rotate(angle);
            m.BeginPath();
            m.MoveTo(0, -s);
            m.LineTo(s * .7, s * .62);
            m.LineTo(0, s * .26);
            m.LineTo(-s * .7, s * .62);
            m.ClosePath();
            m.LineWidth = 6;
            m.StrokeStyle = edge;
            m.Stroke();
            m.FillStyle = colour;
            m.Fill();
            m.Restore();
        }

        /// <summary>The ghost never hides under the player: too near on the road, it slides to his side.</summary>
        private static void Ghost(Layer map, SKMatrix units, in View view, LightState t, in Moment k, bool closed, int n, double i, double reach, double metres,
                                  double px, double py, double h, SKColor ghost)
        {
            var d = t.Ghost!.Prog - t.Prog;
            if (closed) d -= Kit.Round(d);
            var away = d * (closed ? n : n - 1);
            // Without an outline of the race the ghost has no place on the path: its distance in metres tells it.
            if (d == 0 && !closed) away = t.Ghost.Ahead / metres;
            if (double.IsNaN(away) || double.IsInfinity(away)) return;
            var at = view.Across(i + away, reach, out var angle);
            double x = at.X, y = at.Y, gap = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
            const double least = 34;
            angle += Math.PI / 2;
            if (gap < least)
            {
                x = px + Math.Sqrt(least * least - gap * gap) * (k.Mirror ? -1 : 1);
                y = py - Math.Sign(away) * gap;
                angle = 0;
            }
            if (!(at.Ahead > -90) || !(y > 14) || !(y < h - 8)) return;
            // The radar's colour for the ghost (T8), the one setting for every box.
            Halo(map, units, x, y, 34, ghost, .6);
            Arrow(map.C, x, y, angle, 16, Kit.Mix(ghost, White, .12), new SKColor(11, 7, 19));
        }

        // ---- Front: the figures ----

        private void Front(Ctx c, LightState t, LightInk o, in Moment k)
        {
            var cx = k.Cx;
            if (o.D3)
            {
                // Each at its height: the ticks at the arc's, the thousands a little in front.
                foreach (var mark in Marks(k))
                    if (Shown(mark, o)) PaintMark(c, t, o, k, mark, IsLit(mark, t, k));
            }
            else
            {
                var key = (c.GetTransform(), (o.Ink, o.Hot), (k.Max, Math.Ceiling(k.Red / 250)), k.Mirror); // What turns red goes by ticks.
                foreach (var (mark, dim, lit) in _marks.Find(key) ?? _marks.Keep(key, MakeMarks(c, t, o, k)))
                    if (Shown(mark, o)) (IsLit(mark, t, k) ? lit : dim).Draw(c.Target);
            }
            // The speed: each figure in a place of its own, so nothing shakes.
            const double place = 81;
            var speed = (int)Kit.Clamp(Kit.Round(Finite(t.Speed * o.Unit)), 0, 999);
            var count = speed > 99 ? 3 : speed > 9 ? 2 : 1;
            for (var i = count - 1; i >= 0; i--, speed /= 10)
                Kit.Text(c, Figures[speed % 10], cx + (i - (count - 1) / 2.0) * place, Cy - 31, 112, Face, 600, o.Ink, stretch: 1.2);
            Kit.Text(c, o.UnitName, cx, Cy + 39, 30 * o.TextScale, Face, 600, Kit.Mix(t.ShiftNow ? k.Alert : o.C1, White, t.ShiftNow ? .6 : .45), max: 150);
            Kit.Text(c, t.Gear, cx, Cy + 108, 100, Face, 700, t.ShiftNow ? Kit.Mix(k.Alert, White, .45) : o.Ink, stretch: 1.1);
            if (Kit.ShowsGhost(t, o))
            {
                // The ghost's marks (the owner, 2026-12-21), as on the classic speedometers: a tip just outside the revs' arc, its
                // gear on a tag by ours, its speed beside the unit.
                var g = t.Marks!;
                var a = k.Angle(Math.Min(k.Max, Finite(g.Rpm)));
                Kit.GhostTip(c, cx + Math.Cos(a) * (RevRadius + 8), Cy + Math.Sin(a) * (RevRadius + 8), -Math.Cos(a), -Math.Sin(a), 15, o);
                Kit.GhostGear(c, g.Gear, cx + 62 * (k.Mirror ? -1 : 1), Cy + 96, 26, o);
                Kit.GhostText(c, Figures3(g.Speed * o.Unit), cx + 58 * (k.Mirror ? -1 : 1), Cy + 39, 28, o, k.Mirror ? "right" : "left", Face);
            }
            // In the 3D it stays within the edge of the glass.
            c.Save();
            Level(c, t, o, 1, 0);
            InBox(c, t, o, k, true);
            if (k.Strip != "nada") Strip(c, t, o, k);
            c.Restore();
        }

        // ---- The scale and the assist lights: each has two looks, kept apart, and only the choice between them moves ----

        private enum MarkKind { Tick, Number, Lamp }

        private readonly struct Mark
        {
            public readonly MarkKind Kind;
            /// <summary>The revs of a tick or a number; the place of a lamp.</summary>
            public readonly int At;

            public Mark(MarkKind kind, int at)
            {
                Kind = kind;
                At = at;
            }
        }

        private readonly Shelf<(SKMatrix, (SKColor, SKColor), (double, double), bool), (Mark, Sparse dim, Sparse lit)[]> _marks =
            new Shelf<(SKMatrix, (SKColor, SKColor), (double, double), bool), (Mark, Sparse dim, Sparse lit)[]>(6);

        /// <summary>A tick each 250 revs, a number each 1000, and the lamps.</summary>
        private static IEnumerable<Mark> Marks(Moment k)
        {
            var top = Math.Min(k.Max, (Figures.Length - 1) * 1000);
            for (var r = 250; r <= top + 1; r += 250)
                if (r % 1000 != 0) yield return new Mark(MarkKind.Tick, r);
            for (var r = 0; r <= top; r += 1000) yield return new Mark(MarkKind.Number, r);
            for (var i = 0; i < 3; i++) yield return new Mark(MarkKind.Lamp, i);
        }

        /// <summary>An assist light the player turned off is not drawn, lit or not (the owner, 2026-12-21).</summary>
        private static bool Shown(in Mark mark, LightInk o) => mark.Kind != MarkKind.Lamp || o.ShowsLamp(mark.At);

        private static bool IsLit(in Mark mark, LightState t, in Moment k) =>
            mark.Kind != MarkKind.Lamp ? mark.At <= k.Rpm : mark.At == 0 ? t.Tc : mark.At == 1 ? t.Abs : t.Stab;

        private static void PaintMark(Ctx c, LightState t, LightInk o, in Moment k, in Mark mark, bool lit)
        {
            if (mark.Kind == MarkKind.Lamp)
            {
                if (mark.At == 0) Lamp(c, o, k.Cx - 90, 44, "TC", lit);
                else if (mark.At == 1) Lamp(c, o, k.Cx - 40, 56, "ABS", lit);
                else Lamp(c, o, k.Cx + 22, 68, "STAB", lit);
                return;
            }
            var red = mark.At >= k.Red;
            var colour = red ? Kit.Mix(o.Hot, White, .4) : o.Ink; // A lighter red, that reads over snow too.
            double a = k.Angle(mark.At), x = Math.Cos(a), y = Math.Sin(a);
            c.Save();
            if (mark.Kind == MarkKind.Tick)
            {
                Level(c, t, o, 1, 0);
                var half = mark.At % 500 == 0;
                double r0 = half ? 205 : 210;
                Kit.Line(c, k.Cx + x * r0, Cy + y * r0, k.Cx + x * 214, Cy + y * 214, half ? 2.6 : 1.8, colour, lit || red ? .95 : .5, 0);
            }
            else
            {
                Level(c, t, o, 1, .25);
                Kit.Text(c, Figures[mark.At / 1000], k.Cx + x * NumberRadius, Cy + y * NumberRadius, 31, Face, 700, colour, alpha: lit || red ? 1 : .8);
            }
            c.Restore();
        }

        private static (Mark, Sparse, Sparse)[] MakeMarks(Ctx c, LightState t, LightInk o, Moment k)
        {
            var m = c.GetTransform();
            using (var picture = new Layer(c.Target.Width, c.Target.Height))
            {
                picture.C.SetTransform(m);
                Sparse Look(Mark mark, bool lit)
                {
                    // Only the few pixels around it are looked through and wiped.
                    double a = k.Angle(mark.At), x = k.Cx, y = Cy + 177, reach = 60;
                    if (mark.Kind != MarkKind.Lamp)
                    {
                        x += Math.Cos(a) * 205;
                        y = Cy + Math.Sin(a) * 205;
                        reach = 40;
                    }
                    else x += mark.At * 60 - 65;
                    PaintMark(picture.C, t, o, k, mark, lit);
                    var look = new Sparse(picture, (int)(m.TransX + (x - reach) * m.ScaleX), (int)(m.TransY + (y - reach) * m.ScaleY),
                                          (int)(m.TransX + (x + reach) * m.ScaleX) + 1, (int)(m.TransY + (y + reach) * m.ScaleY) + 1);
                    picture.C.ClearRect(x - reach, y - reach, reach * 2, reach * 2);
                    return look;
                }
                return Marks(k).Select(mark => (mark, Look(mark, false), Look(mark, true))).ToArray();
            }
        }

        private static void Lamp(Ctx c, LightInk o, double x, double w, string name, bool on)
        {
            const double y = Cy + 177;
            if (on)
            {
                c.BeginPath();
                c.RoundRect(x, y - 15.5, w, 31, 7);
                c.FillStyle = o.Ink;
                c.Fill();
            }
            Kit.Text(c, name, x + w / 2, y, 29, LampFace, 700, on ? new SKColor(10, 14, 19) : o.Ink, alpha: on ? 1 : .2);
        }

        private static string Figures3(double v) => ((int)Kit.Clamp(Kit.Round(Finite(v)), 0, 999)).ToString(CultureInfo.InvariantCulture);

        private static void Strip(Ctx c, LightState t, LightInk o, in Moment k)
        {
            const double y = Cy + 124, w = 372;
            var x = k.Left(56, w);
            if (k.Strip == "delta")
            {
                const double half = 108;
                // Without a lap to compare, "–" in the main colour and an empty rail (the owner, 2026-12-21).
                var delta = IsNumber(t.Delta) ? t.Delta!.Value : 0;
                var colour = Kit.GapColour(t.Delta, o, o.Ink);
                double middle = x + 256, d = Kit.Clamp(delta, -1, 1) * half;
                Kit.Text(c, Kit.Gap(t.Delta, o), x + 130, y, 48, Face, 700, colour == o.Ink ? o.Ink : Kit.Mix(colour, White, .4), "right", max: 148);
                var tag = Kit.RefTag(t.DeltaRef);
                if (tag.Length > 0) Kit.Text(c, tag, middle, y - 27, 20 * o.TextScale, Face, 500, o.Ink, alpha: .7, max: 2 * half);
                Kit.Line(c, middle - half, y, middle + half, y, 12, o.Ink, .13, 0, "round");
                for (var i = -2; i <= 2; i++)
                    if (i != 0) Kit.Line(c, middle + i * .5 * half, y - 5, middle + i * .5 * half, y + 5, 2, o.Ink, .5, 0);
                if (Math.Abs(d) > 1)
                {
                    c.BeginPath();
                    if (d > 0) c.RoundRect(middle, y - 7, d, 14, 0, 7, 7, 0);
                    else c.RoundRect(middle + d, y - 7, -d, 14, 7, 0, 0, 7);
                    c.FillStyle = c.CreateLinearGradient(middle, 0, middle + d, 0).Add(0, Kit.Rgba(colour, .45)).Add(1, Kit.Mix(colour, White, .15));
                    c.Fill();
                }
                Kit.Line(c, middle, y - 17, middle, y + 17, 3.5, o.Ink, core: 0);
            }
            else if (k.Strip == "volta")
            {
                Kit.Text(c, Kit.Say("volta", "lap"), x + 62, y, 30 * o.TextScale, Face, 500, o.Ink, alpha: .8, max: 110);
                Kit.Text(c, IsNumber(t.LapTime) ? Kit.Clock(t.LapTime!.Value) : "–", x + 240, y, 54, Face, 700, o.Ink);
            }
            else if (t.Cls.Length > 0)
            {
                Kit.Text(c, t.Cls, x + w / 2 - 22, y, 54, Face, 700, Kit.Mix(o.C2, White, .25), "right");
                Kit.Line(c, x + w / 2, y - 19, x + w / 2, y + 19, 2.5, o.Ink, .4, 0);
                Kit.Text(c, t.Pi.ToString(CultureInfo.InvariantCulture), x + w / 2 + 22, y, 54, Face, 700, o.Ink, "left");
            }
        }
    }
}
