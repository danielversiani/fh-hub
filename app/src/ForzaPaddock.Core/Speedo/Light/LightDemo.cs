using System;
using ForzaPaddock.Core.Delta;

namespace ForzaPaddock.Core.Speedo.Light
{
    /// <summary>
    /// The mock-up's made-up car (2026-12-20), for the editor's picture, the gallery and the comparison with the
    /// mock-up: the same cars, moments and lap, number for number.
    /// </summary>
    public static class LightDemo
    {
        public sealed class Car
        {
            public string Key = "", NamePt = "", NameEn = "", Cls = "S1";
            public double Max, Red, Shift, BoostMax, PowerMax, Top;
            public int Gears, Pi;
        }

        public static readonly Car[] Cars =
        {
            new Car { Key = "turbo", NamePt = "Turbo de 4 cilindros", NameEn = "4-cylinder turbo", Max = 8000, Red = 7200, Shift = 7050, BoostMax = 1.6, PowerMax = 620, Gears = 6, Top = 285, Cls = "S1", Pi = 900 },
            new Car { Key = "turbo2", NamePt = "O mesmo carro, outra tune", NameEn = "The same car, another tune", Max = 9000, Red = 8300, Shift = 8100, BoostMax = 2.1, PowerMax = 780, Gears = 6, Top = 300, Cls = "S1", Pi = 900 },
            new Car { Key = "v8", NamePt = "V8 clássico, sem turbo", NameEn = "Classic V8, no turbo", Max = 6500, Red = 5600, Shift = 5450, BoostMax = 0, PowerMax = 450, Gears = 4, Top = 230, Cls = "A", Pi = 800 },
            new Car { Key = "v12", NamePt = "V12 aspirado", NameEn = "Naturally aspirated V12", Max = 10000, Red = 9300, Shift = 9150, BoostMax = 0, PowerMax = 830, Gears = 7, Top = 340, Cls = "S2", Pi = 998 },
        };

        public static readonly TrackPoint[] Track = MakeTrack();

        public static Car CarOf(string key)
        {
            foreach (var c in Cars)
                if (c.Key == key) return c;
            return Cars[0];
        }

        private static TrackPoint[] MakeTrack()
        {
            var t = new TrackPoint[220];
            for (var i = 0; i < t.Length; i++)
            {
                var a = i / 220.0 * Math.PI * 2;
                var r = 300 + 90 * Math.Sin(2 * a + .6) + 60 * Math.Sin(3 * a + 2) + 25 * Math.Sin(5 * a);
                t[i] = new TrackPoint(Math.Cos(a) * r * 1.35, Math.Sin(a) * r);
            }
            return t;
        }

        /// <summary>km/h per 1000 rpm in each gear.</summary>
        private static double Ratio(Car c, int g)
        {
            var top = c.Top / (c.Shift / 1000);
            var first = top * .24;
            return first * Math.Pow(top / first, (g - 1) / (double)(c.Gears - 1));
        }

        private static LightState Base(Car c, LightMode mode) => new LightState
        {
            MaxRpm = c.Max, Red = c.Red, ShiftRpm = c.Shift, BoostMax = c.BoostMax, PowerMax = c.PowerMax, Gears = c.Gears, Cls = c.Cls, Pi = c.Pi,
            Rpm = 3000, Gear = "3", GearNumber = 3, Speed = 80, Delta = -.214, DeltaRef = GhostRef.Session, Prog = .3, LapTime = 41.3, Track = Track, Mode = mode,
        };

        /// <summary>The engine, the shift cue, the place on the track and the ghost that follow from the rest.</summary>
        private static LightState Finish(Car c, LightState t)
        {
            var x = t.Rpm / c.Max;
            var curve = Math.Max(0, Math.Sin(Math.Min(1, t.Rpm / c.Red) * Math.PI * .5)) * (t.Rpm > c.Red ? 1 - (t.Rpm - c.Red) / c.Max * .9 : 1);
            t.Power = Math.Round(c.PowerMax * curve * t.Thr);
            t.Boost = c.BoostMax > 0 ? c.BoostMax * Math.Min(1, Math.Max(0, (x - .28) * 2.4)) * t.Thr : 0;
            t.Shift = Math.Max(0, Math.Min(1, (t.Rpm - c.Shift * .78) / (c.Shift * .22)));
            t.ShiftNow = t.Rpm >= c.Shift;
            t.Gear = t.GearNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var d = t.Delta ?? 0;
            t.Ghost = t.Mode == LightMode.Free ? null : new LightGhost
            {
                Ahead = d * t.Speed / 3.6,
                Side = 2.2 * Math.Sin(t.Time * .5 + 1),
                Gap = d,
                Prog = (t.Prog + d * .012 + 1) % 1,
            };
            // The ghost a little ahead when behind it, at the same place: a few hundred revs and a few km/h apart, so its marks show.
            var lead = Math.Max(-1, Math.Min(1, d * 2));
            t.Marks = t.Mode == LightMode.Free ? null : new LightGhostMarks
            {
                Rpm = Math.Max(0, Math.Min(c.Max, t.Rpm + 420 * lead)),
                Speed = Math.Max(0, t.Speed + 6 * lead),
                Gear = t.Gear,
                Power = Math.Round(t.Power * (1 + .08 * lead)),
                Boost = t.Boost,
            };
            if (t.Mode == LightMode.Free)
            {
                t.Delta = null;
                t.DeltaRef = null;
                t.LapTime = null;
            }
            else t.DeltaRef ??= GhostRef.Session;
            return t;
        }

        /// <summary>A still moment, by the mock-up's names: cruzeiro, subindo, troca, freada, derrapando, parado.</summary>
        public static LightState Snap(string name, string car = "turbo", LightMode mode = LightMode.Road)
        {
            var c = CarOf(car);
            var t = Base(c, mode);
            void At(int g, double f)
            {
                t.GearNumber = Math.Min(g, c.Gears);
                t.Rpm = Math.Round(c.Shift * f);
                t.Speed = Ratio(c, t.GearNumber) * t.Rpm / 1000;
            }
            switch (name)
            {
                case "cruzeiro": At(4, .55); t.Thr = .35; t.Prog = .22; break;
                case "subindo": At(3, .86); t.Thr = 1; t.Gz = .5; t.Prog = .34; t.Delta = .214; break;
                case "troca": At(4, 1.035); t.Thr = 1; t.Gz = .4; t.Prog = .48; t.Delta = 1.5; break;
                case "freada": At(3, .74); t.Brk = .9; t.Gz = -1.2; t.Abs = true; t.Prog = .6; t.Delta = -.126; t.Pitch = -3; break;
                case "derrapando": At(2, .92); t.Thr = .8; t.Drift = 24; t.Steer = -.6; t.Gx = 1.1; t.Tc = true; t.Prog = .72; t.Delta = .48; t.Bank = 6; break;
                case "parado": t.GearNumber = 1; t.Rpm = 900; t.Speed = 0; t.Prog = 0; t.Delta = 0; break;
            }
            return Finish(c, t);
        }

        /// <summary>A lap without end, 26 seconds at a time.</summary>
        public sealed class Drive
        {
            private readonly Car _c;
            private readonly LightState _t;
            private double _time, _v = 60, _cut, _rpm = 3000;
            private int _g = 2;

            public Drive(string car = "turbo", LightMode mode = LightMode.Road)
            {
                _c = CarOf(car);
                _t = Base(_c, mode);
                Mode = mode;
            }

            public LightMode Mode { get; set; }
            public Car Of => _c;

            public LightState Step(double dt)
            {
                var t = _t;
                var c = _c;
                dt = Math.Max(0, Math.Min(.05, dt));
                _time += dt;
                var p = _time % 26;
                double thr = 1, brk = 0, gx = 0, drift = 0, bank = 0, pitch = 0;
                bool tc = false, abs = false, stab = false;
                if (p > 12 && p < 14.6)
                {
                    thr = 0;
                    brk = .95;
                    abs = p > 12.6 && p < 14.2;
                    pitch = -2;
                }
                else if (p >= 14.6 && p < 18)
                {
                    var k = Math.Sin((p - 14.6) / 3.4 * Math.PI);
                    thr = .45 + .25 * Math.Sin(p * 4);
                    gx = 1.15 * k;
                    drift = 21 * k;
                    tc = drift > 14;
                    stab = p > 17 && p < 17.5;
                    bank = 5 * gx;
                }
                else if (p >= 23.5)
                {
                    thr = .25;
                    brk = p > 24.6 ? .5 : 0;
                    gx = -.6;
                    pitch = 2;
                }
                _cut = Math.Max(0, _cut - dt);
                var f = _v / c.Top;
                var acc = thr * (_cut > 0 ? 0 : 62) * (1 - f * f) * (c.PowerMax / 620) - brk * 92 - f * 9;
                _v = Math.Max(28, _v + acc * dt);
                var want = _v / Ratio(c, _g) * 1000;
                if (want > c.Shift * 1.02 && _g < c.Gears && _cut <= 0)
                {
                    _g++;
                    _cut = .22;
                }
                else if (want < c.Shift * .52 && _g > 1 && _cut <= 0)
                {
                    _g--;
                    _cut = .16;
                }
                want = Math.Min(c.Max, _v / Ratio(c, _g) * 1000 + (tc ? 350 * Math.Sin(p * 30) : 0));
                _rpm += (want - _rpm) * Math.Min(1, dt * 16);
                double Lag(double from, double to) => from + (to - from) * Math.Min(1, dt * 9);
                t.Mode = Mode;
                t.GearNumber = _g;
                t.Rpm = _rpm;
                t.Speed = _v;
                t.Tc = tc;
                t.Abs = abs;
                t.Stab = stab;
                t.Time = _time;
                t.Prog = _time / 78 % 1;
                t.LapTime = _time % 78;
                t.Thr = Lag(t.Thr, _cut > 0 ? 0 : thr);
                t.Brk = Lag(t.Brk, brk);
                t.Gx = Lag(t.Gx, gx);
                t.Gz = Lag(t.Gz, acc / 70);
                t.Drift = Lag(t.Drift, drift);
                t.Steer = Lag(t.Steer, gx * .4 - drift / 40);
                t.Bank = Lag(t.Bank, bank);
                t.Pitch = Lag(t.Pitch, pitch);
                t.Delta = .12 + .42 * Math.Sin(_time * .19) + .05 * Math.Sin(_time * 1.3);
                return Finish(c, t);
            }

            /// <summary>The same moment with the engine held at a share of its scale (the page's rpm slider).</summary>
            public LightState Held(LightState from, double share)
            {
                var t = from.Clone();
                var rpm = Math.Max(0, Math.Min(1, share)) * _c.Max;
                t.Speed = Ratio(_c, Math.Max(1, t.GearNumber)) * rpm / 1000;
                t.Rpm = rpm;
                t.Thr = share > .3 ? 1 : .3;
                t.Delta ??= from.Delta;
                return Finish(_c, t);
            }
        }
    }
}
