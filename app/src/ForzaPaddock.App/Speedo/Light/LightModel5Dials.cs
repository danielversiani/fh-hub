using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>The drawing on a holographic dial's disc, for the few that show more than a number.</summary>
    internal enum HologramArt { None, Target, Horizon }

    /// <summary>A lit stretch of a dial, in shares of its scale; backwards when it grows the other way.</summary>
    internal readonly struct HologramRun
    {
        public HologramRun(double from, double to, SKColor? tint = null)
        {
            From = from;
            To = to;
            Tint = tint;
        }

        public readonly double From, To;
        public readonly SKColor? Tint;
    }

    /// <summary>A dial's numbers and ticks. Kept and shared, so the same scale is always the same object.</summary>
    internal sealed class HologramScale
    {
        public static readonly HologramScale None = new HologramScale();
        public (double p, string s)[] Marks = new (double, string)[0];
        public (double p, bool big)[] Ticks = new (double, bool)[0];
    }

    /// <summary>
    /// What a holographic dial shows now. Whatever the player picks becomes one of these, so every choice looks like part
    /// of the panel.
    /// </summary>
    internal sealed class HologramDial
    {
        public string Id = "";
        public HologramScale Scale = HologramScale.None;
        /// <summary>Where the red zone starts, in shares of the scale; null without one.</summary>
        public double? Red;
        public readonly HologramRun[] Runs = new HologramRun[2];
        public int Count;
        /// <summary>No scale and no disc: the ring around a map or another piece.</summary>
        public bool Open;
        public bool Map, Alarm;
        public string? Big, Unit, Foot, Piece;
        /// <summary>The ghost's value on the scale (a share of it) and its figure under ours; null without its marks.</summary>
        public double? Ghost;
        public string? GhostText;
        public double Size;
        public SKColor? Ink;
        public HologramArt Art;

        public void Clear(string id)
        {
            Id = id;
            Scale = HologramScale.None;
            Red = null;
            Count = 0;
            Open = Map = Alarm = false;
            Big = Unit = Foot = Piece = GhostText = null;
            Ghost = null;
            Size = 0;
            Ink = null;
            Art = HologramArt.None;
        }

        public void Run(double from, double to, SKColor? tint = null) => Runs[Count++] = new HologramRun(from, to, tint);
    }

    /// <summary>The short arc under a dial: a second value, always thinner than the one above.</summary>
    internal sealed class HologramArc
    {
        public bool Shown, Mid;
        public readonly HologramRun[] Runs = new HologramRun[2];
        public int Count;

        public void Fill(string id, LightState t, LightInk o)
        {
            Shown = true;
            Mid = false;
            Count = 0;
            switch (id)
            {
                case "turbo" when t.BoostMax > 0:
                    Run(0, t.Boost / t.BoostMax);
                    break;
                case "forcag":
                    Mid = true;
                    Run(.5, .5 - Kit.Clamp(t.Gx / 1.6, -1, 1) / 2);
                    break;
                case "pedais":
                    Mid = true;
                    Run(.5, .5 - t.Brk / 2, o.Hot);
                    Run(.5, .5 + t.Thr / 2, o.C2);
                    break;
                case "potencia":
                    Run(0, t.Power / t.PowerMax);
                    break;
                default:
                    Shown = false;
                    break;
            }
        }

        private void Run(double from, double to, SKColor? tint = null) => Runs[Count++] = new HologramRun(from, to, tint);
    }

    /// <summary>Turns the car's moment into what each dial shows.</summary>
    internal sealed class HologramDials
    {
        // ---- Scales ----

        private readonly Dictionary<(int kind, double full, double step, int sub, bool pt), HologramScale> _scales =
            new Dictionary<(int, double, double, int, bool), HologramScale>();

        private const int Plain = 0, EveryOther = 1, TwoWay = 2, Seconds = 3, Engine = 4, Bare = 5;

        private HologramScale Scale(int kind, double full, double step, int sub)
        {
            var key = (kind, full, step, sub, Kit.Portuguese);
            if (_scales.TryGetValue(key, out var kept)) return kept;
            if (_scales.Count > 60) _scales.Clear();
            return _scales[key] = Make(kind, full, step, sub);
        }

        private static HologramScale Make(int kind, double full, double step, int sub)
        {
            var scale = new HologramScale();
            if (kind == Bare)
            {
                scale.Ticks = Span(25, i => (i / 24.0, false));
                return scale;
            }
            if (kind == Engine)
            {
                var count = 0;
                while (count * 1000 <= full + 1) count++;
                // An electric motor's scale may pass 12 000: only every other number fits.
                var skip = full > 12500 ? 2 : 1;
                scale.Marks = Span(count, i => (i * 1000 / full, i % skip != 0 ? "" : Whole(i)));
                scale.Ticks = Span((int)Math.Floor(full / 250 + .01) + 1, i => (i * 250 / full, i % 4 == 0));
                return scale;
            }
            var n = (int)Kit.Round(full / step);
            if (kind == TwoWay || kind == Seconds)
            {
                string Label(double x) => kind == TwoWay ? Number(Math.Abs(x)) : x % 1 != 0 ? "" : x > 0 ? "+1" : x < 0 ? "−1" : "0";
                scale.Marks = Span(2 * n + 1, i => (i / 2.0 / n, Label((i - n) * step)));
                scale.Ticks = Span(2 * n * sub + 1, i => (i / 2.0 / n / sub, i % sub == 0));
                return scale;
            }
            var every = kind == EveryOther ? 2 : 1;
            scale.Marks = Span(n + 1, i => (i * step / full, i % every != 0 ? "" : Number(i * step)));
            scale.Ticks = Span(n * sub + 1, i => (i * step / sub / full, i % sub == 0));
            return scale;
        }

        private static T[] Span<T>(int count, Func<int, T> make)
        {
            var all = new T[count];
            for (var i = 0; i < count; i++) all[i] = make(i);
            return all;
        }

        private static string Whole(double n) => n.ToString("0", CultureInfo.InvariantCulture);
        private static string Number(double n) => n % 1 == 0 ? Whole(n) : Kit.Fixed(n, 1);

        /// <summary>The smallest round step that keeps a scale at five steps or fewer.</summary>
        private static double Nice(double max)
        {
            foreach (var s in Steps)
                if (max / s <= 5) return s;
            return 1000;
        }

        private static readonly double[] Steps = { 50, 100, 150, 200, 250, 300, 400, 500 };

        // ---- The speed's end of scale ----

        private struct Reach
        {
            public double MaxRpm, Red, Unit;
            public string? Cls;
            public int Pi, Step, Used;
        }

        private static readonly double[] Miles = { 240, 320, 400 }, Kilometres = { 320, 400, 480, 560 };
        private readonly Reach[] _reached = new Reach[6];
        private int _uses;

        /// <summary>The end of scale this car has reached: it goes up with the speed and never down, so the needle's meaning stays.</summary>
        private double SpeedTop(LightState t, LightInk o)
        {
            var list = o.Unit < .9 ? Miles : Kilometres;
            var at = -1;
            var oldest = 0;
            for (var i = 0; i < _reached.Length; i++)
            {
                var r = _reached[i];
                if (r.Cls == t.Cls && r.Pi == t.Pi && r.MaxRpm == t.MaxRpm && r.Red == t.Red && r.Unit == o.Unit) at = i;
                if (r.Used < _reached[oldest].Used) oldest = i;
            }
            if (at < 0)
            {
                at = oldest;
                var fast = t.Cls.StartsWith("S2", StringComparison.Ordinal) || (t.Cls.Length > 0 && "XRP".IndexOf(t.Cls[0]) >= 0);
                _reached[at] = new Reach { MaxRpm = t.MaxRpm, Red = t.Red, Unit = o.Unit, Cls = t.Cls, Pi = t.Pi, Step = o.Unit > .9 && fast ? 1 : 0 };
            }
            ref var mine = ref _reached[at];
            mine.Used = ++_uses;
            while (mine.Step < list.Length - 1 && t.Speed * o.Unit > list[mine.Step] * .97) mine.Step++;
            return list[mine.Step];
        }

        // ---- Each dial ----

        /// <returns>False for an empty side.</returns>
        public bool Fill(HologramDial d, string id, LightState t, LightInk o)
        {
            d.Clear(id);
            var g = Kit.ShowsGhost(t, o) ? t.Marks : null;
            switch (id)
            {
                case "vazio":
                    return false;
                case "velocimetro":
                {
                    var top = SpeedTop(t, o);
                    d.Scale = Scale(EveryOther, top, top / 8, (int)Kit.Round(top / 80));
                    d.Run(0, t.Speed * o.Unit / top);
                    Show(d, Whole(Math.Min(999, Kit.Round(t.Speed * o.Unit))), 114, o.UnitName);
                    if (g != null)
                    {
                        d.Ghost = Kit.Clamp(g.Speed * o.Unit / top);
                        d.GhostText = Whole(Math.Min(999, Kit.Round(g.Speed * o.Unit)));
                    }
                    break;
                }
                case "contagiros":
                    Tacho(d, t);
                    Show(d, t.Gear, 162);
                    if (g != null)
                    {
                        d.Ghost = Kit.Clamp(g.Rpm / t.MaxRpm);
                        d.GhostText = g.Gear;
                    }
                    break;
                case "giro":
                {
                    Tacho(d, t);
                    var rpm = (int)Math.Min(999999, Kit.Round(t.Rpm / 50) * 50);
                    var text = rpm < 1000 ? Whole(rpm) : Whole(rpm / 1000) + (Kit.Portuguese ? "." : ",") + (rpm % 1000).ToString("000", CultureInfo.InvariantCulture);
                    Show(d, text, t.MaxRpm >= 10000 ? 74 : 82, "rpm");
                    if (g != null) d.Ghost = Kit.Clamp(g.Rpm / t.MaxRpm);
                    break;
                }
                case "marcha":
                    d.Scale = Scale(Bare, 0, 0, 0);
                    d.Run(0, t.ShiftNow ? 1 : t.Shift);
                    d.Alarm = t.ShiftNow;
                    Show(d, t.Gear, 176);
                    break;
                case "turbo":
                    Boost(d, t, o);
                    break;
                case "potencia":
                {
                    var most = t.PowerMax * 1.02;
                    var step = Nice(most);
                    var full = Math.Ceiling(most / step) * step;
                    d.Scale = Scale(EveryOther, full, step / 2, 5);
                    d.Run(0, t.Power / full);
                    Show(d, Whole(Kit.Round(t.Power)), t.Power >= 999.5 ? 96 : 114, o.PowerName);
                    if (g != null) d.Ghost = Kit.Clamp(g.Power / full);
                    break;
                }
                case "drift":
                    d.Scale = Scale(TwoWay, 60, 20, 4);
                    d.Run(.5, .5 + Kit.Clamp(t.Drift / 120, -.5, .5));
                    Show(d, Whole(Kit.Round(Math.Abs(t.Drift))) + "°", 114);
                    break;
                case "delta":
                {
                    // Without a lap to compare: the scale with "–", never another value (the owner, 2026-12-21).
                    d.Scale = Scale(Seconds, 1, .5, 5);
                    var tag = Kit.RefTag(t.DeltaRef);
                    var text = Kit.Gap(t.Delta, o);
                    if (t.Delta is double delta && !Kit.GapIsZero(delta, o))
                    {
                        var colour = Kit.GapColour(delta, o, o.Ink);
                        d.Run(.5, .5 + Kit.Clamp(delta, -1, 1) / 2, colour);
                        d.Ink = colour;
                    }
                    Show(d, text, text.Length > 5 ? 72 : 84, tag.Length > 0 ? tag : "delta");
                    break;
                }
                case "volta":
                {
                    d.Scale = Scale(Bare, 0, 0, 0);
                    if (!(t.LapTime is double time))
                    {
                        Show(d, "–", 110, Kit.Say("volta", "lap"));
                        break;
                    }
                    d.Run(0, t.Prog);
                    Show(d, Kit.Clock(time), time < 600 ? 80 : 70, Kit.Say("volta", "lap"));
                    break;
                }
                case "pedais":
                {
                    var braking = t.Brk > t.Thr;
                    d.Scale = Scale(Bare, 0, 0, 0);
                    d.Run(0, t.Brk / 2, o.Hot);
                    d.Run(1, 1 - t.Thr / 2);
                    Show(d, Whole(Kit.Round((braking ? t.Brk : t.Thr) * 100)), 118, braking ? Kit.Say("freio", "brake") : Kit.Say("acelerador", "throttle"));
                    break;
                }
                case "forcag":
                {
                    var force = Math.Sqrt(t.Gx * t.Gx + t.Gz * t.Gz);
                    d.Scale = Scale(Plain, 2, .5, 5);
                    d.Run(0, force / 2);
                    d.Art = HologramArt.Target;
                    d.Foot = Kit.Fixed(force, 2) + " G"; // as the G-force box writes it (C11)
                    break;
                }
                case "inclinacao":
                    d.Scale = Scale(TwoWay, 30, 10, 2);
                    d.Run(.5, .5 + Kit.Clamp(t.Bank / 60, -.5, .5));
                    d.Art = HologramArt.Horizon;
                    d.Foot = Whole(Kit.Round(Math.Abs(t.Bank))) + "°";
                    break;
                case "minimapa":
                    d.Open = d.Map = true;
                    break;
                default:
                    d.Open = true;
                    d.Piece = id;
                    break;
            }
            return true;
        }

        private static void Show(HologramDial d, string big, double size, string? unit = null)
        {
            d.Big = big;
            d.Size = size;
            d.Unit = unit;
        }

        private void Tacho(HologramDial d, LightState t)
        {
            d.Scale = Scale(Engine, t.MaxRpm, 0, 0);
            d.Red = t.Red / t.MaxRpm;
            d.Run(0, t.Rpm / t.MaxRpm);
            d.Alarm = t.ShiftNow;
        }

        private void Boost(HologramDial d, LightState t, LightInk o)
        {
            var g = Kit.ShowsGhost(t, o) ? t.Marks : null;
            if (!(t.BoostMax > 0))
            {
                d.Scale = Scale(Bare, 0, 0, 0);
                Show(d, "–", 110, Kit.Say("sem turbo", "no turbo"));
                return;
            }
            // In bar the steps are of a half; a unit with bigger numbers takes wider ones.
            var step = .5;
            while (t.BoostMax / step > 8) step *= step == 2 || step == 20 ? 2.5 : 2;
            var full = Math.Ceiling(t.BoostMax / step - .01) * step;
            d.Scale = Scale(Plain, full, step, 5);
            d.Run(0, t.Boost / full);
            Show(d, Kit.Fixed(t.Boost, o.BoostPlaces), t.Boost >= (o.BoostPlaces == 0 ? 99.5 : 9.95) ? 96 : 118, o.BoostName);
            if (g != null) d.Ghost = Kit.Clamp(g.Boost / full);
        }
    }
}
