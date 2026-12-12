using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// A made-up drive, packet by packet at 60 Hz, for the demo mode ("Testar sem o jogo") and the
    /// tests. Deterministic: the same options always give the same packets.
    /// </summary>
    public static class SyntheticDrive
    {
        public const int Rate = 60;
        /// <summary>
        /// The car number of the app's "Testar sem o jogo": no car of the game. Nothing is learned or kept
        /// for it (car links, G-force records).
        /// </summary>
        public const int DemoCar = 9999;
        /// <summary>Radius of the made-up circuit (a lap of about 942 m).</summary>
        public const float Radius = 150f;
        /// <summary>A lap of the made-up circuit, in its DistanceTraveled (metres here; the game counts about 5,950 per lap).</summary>
        public static readonly float LapLength = (float)(2 * Math.PI * Radius);

        /// <param name="laps">Laps of the circuit; 0 means a sprint along a curve, of <paramref name="sprintMeters"/>.</param>
        /// <param name="paceGain">How much faster each lap is than the one before (0.02 = 2%).</param>
        public static IEnumerable<Packet> Event(int laps, float paceGain = 0.02f, float sprintMeters = 1500f,
                                                int carOrdinal = 247, int carClass = 4, uint startClockMs = 1000,
                                                float paceFactor = 1f)
        {
            var lapLength = LapLength;
            var total = laps > 0 ? laps * lapLength : sprintMeters;
            var dt = 1f / Rate;
            float s = 0f, t = 0f, lapStart = 0f, lastLap = 0f, best = 0f, tempF = 150f;
            var lap = 0;
            uint clock = startClockMs;

            while (s < total)
            {
                var pace = paceFactor * (1f + paceGain * lap);
                var phase = (float)(2 * Math.PI * 3 * (s % lapLength) / lapLength);
                var v = (30f + 12f * (float)Math.Sin(phase)) * pace;
                var accelerating = Math.Cos(phase) > 0;
                var p = BasePacket(carOrdinal, carClass, clock);

                Place(p, laps, s);
                if (laps > 0)
                {
                    p.Steer = 40 + (int)(20 * Math.Sin(phase));
                    p.AngularVelocityY = v / Radius;
                }
                else
                {
                    p.Steer = (int)(60 * Math.Cos(s / 400f));
                    p.AngularVelocityY = v * 0.5f * (float)Math.Cos(s / 400f) / 400f;
                }

                p.Speed = v;
                p.Accel = accelerating ? 230 : 0;
                p.Brake = accelerating ? 0 : 180;
                p.Gear = Math.Max(1, Math.Min(6, (int)(v / 9f)));
                p.CurrentEngineRpm = 3000f + 4500f * (float)Math.Abs(Math.Sin(phase * 2));
                p.DistanceTraveled = s;
                p.CurrentRaceTime = t;
                p.CurrentLap = t - lapStart;
                p.LapNumber = lap;
                p.LastLap = lastLap;
                p.BestLap = best;
                p.RacePosition = PositionAt(s / total);

                tempF = Math.Min(230f, tempF + 0.05f);
                p.TireTempF = new WheelSet(tempF + 4, tempF + 2, tempF, tempF - 1);
                // A short slide out of one corner per lap, and some wheelspin at the start.
                var slide = (s % lapLength) > 300f && (s % lapLength) < 340f;
                var rear = slide ? 1.3f : 0.4f;
                p.TireCombinedSlip = new WheelSet(0.5f, 0.5f, rear, rear);
                p.TireSlipAngle = new WheelSet(0.4f, 0.4f, slide ? 1.2f : 0.3f, slide ? 1.2f : 0.3f);
                var spin = s < 15f ? 1.4f : 0.1f;
                p.TireSlipRatio = new WheelSet(0.05f, 0.05f, spin, spin);
                Dynamics(p, laps, lap, s % lapLength, v, phase, pace, lapLength);

                yield return p;

                s += v * dt;
                t += dt;
                clock += 1000u / Rate;
                if (laps > 0 && s >= (lap + 1) * lapLength)
                {
                    lastLap = t - lapStart;
                    best = best == 0f ? lastLap : Math.Min(best, lastLap);
                    lapStart = t;
                    lap++;
                }
            }

            // After the line: the clock stops and the car rolls on a little.
            for (var i = 0; i < Rate; i++)
            {
                var p = BasePacket(carOrdinal, carClass, clock);
                Place(p, laps, s + i);
                p.DistanceTraveled = s + i;
                p.CurrentRaceTime = t;
                p.LapNumber = lap;
                p.LastLap = lastLap;
                p.RacePosition = PositionAt(1f);
                p.Speed = 10f;
                p.VelocityZ = 10f;
                Rest(p, i);
                yield return p;
                clock += 1000u / Rate;
            }
        }

        /// <summary>
        /// The car's dynamics at a point of the made-up drive, for the drift angle, G-force and suspension
        /// boxes (2026-12-11), without touching what the other tests rely on (speed, path, yaw, slip):
        /// - the acceleration: sideways the speed × the yaw rate (+ right, as the steering and the yaw rate
        ///   say), lengthways the change of the made-up speed (braking where the brake is on);
        /// - on the circuit two slides a lap, nose into the corner with counter-steer (the steering turns
        ///   the other way): a long one out of the first corner, peaking at 26°, 32° and 38° on laps 1, 2 and
        ///   3, and a shorter one of 17°; and a small body slip in every corner. The yaw stays the way the
        ///   car goes (the minimap and the compass follow it), not the way the nose points;
        /// - the suspension: the load moving to the outside wheels in the turn, to the front braking and to
        ///   the rear accelerating, some road noise, a kerb under the right wheels after the first corner
        ///   and a dip on the circuit's low point that hit the bump stops, and its crest where they hang.
        ///   The metres the way FH6 sends them: linear in the travel, about 0 at rest (13 cm front, 12 cm rear).
        /// </summary>
        private static void Dynamics(Packet p, int laps, int lap, float along, float v, float phase, float pace, float lapLength)
        {
            const float g = 9.80665f;
            var lateral = v * p.AngularVelocityY;
            var lengthways = 12f * pace * (float)Math.Cos(phase) * (float)(2 * Math.PI * 3 / lapLength) * v;
            var slide = laps > 0 ? SlideAt(along, lap) : 0f;
            var degrees = laps > 0 ? 1.5f * lateral / g + slide : 0f;
            var theta = degrees * Math.PI / 180.0;
            float sin = (float)Math.Sin(theta), cos = (float)Math.Cos(theta);
            // The car-space velocity: the nose right of the way the car goes moves it to its left (−X).
            p.VelocityX = -v * sin;
            p.VelocityZ = v * cos;
            p.AccelerationX = lateral * cos - lengthways * sin;
            p.AccelerationZ = lateral * sin + lengthways * cos;
            if (slide > 0f)
            {
                var counter = -(20f + 1.5f * slide);
                var share = Math.Min(1f, slide / 12f);
                p.Steer = Math.Max(-127, Math.Min(127, (int)Math.Round(p.Steer * (1f - share) + counter * share)));
            }

            float gx = p.AccelerationX / g, gz = p.AccelerationZ / g;
            var kerb = laps > 0 ? 0.75f * Bump(along, 230f, 236f) : 0f;
            // The circuit's relief (Place): low points at 353 m and 825 m, crests at 118 m and 589 m. The
            // compression on the second low point, the wheels hanging on the second crest.
            var dipFront = laps > 0 ? 0.75f * Bump(along, 822f, 828f) : 0f;
            var dipRear = laps > 0 ? 0.75f * Bump(along, 824.5f, 830.5f) : 0f;
            var crest = laps > 0 ? -0.65f * Bump(along, 584f, 594f) : 0f;
            float Wheel(int wheel, float rest, float side, float axle, float extra) =>
                Math.Max(0f, Math.Min(1f, rest + 0.15f * side * gx + 0.12f * axle * -gz + extra + crest
                                          + 0.035f * (float)Math.Sin(along * 0.9f + wheel * 1.7f) + 0.02f * (float)Math.Sin(along * 2.3f + wheel)));
            p.SuspensionTravel = new WheelSet(
                Wheel(0, 0.42f, 1f, 1f, dipFront),
                Wheel(1, 0.42f, -1f, 1f, dipFront + kerb),
                Wheel(2, 0.45f, 1f, -1f, dipRear),
                Wheel(3, 0.45f, -1f, -1f, dipRear + kerb));
            p.SuspensionMetres = MetresOf(p.SuspensionTravel);
        }

        /// <summary>The made-up slides (degrees, + = nose right): a long one out of the first corner, a shorter one later.</summary>
        private static float SlideAt(float along, int lap) =>
            Bump(along, 280f, 380f) * (26f + 6f * (lap % 3)) + Bump(along, 640f, 700f) * 17f;

        /// <summary>0 outside (from, to), rising to 1 in the middle.</summary>
        private static float Bump(float x, float from, float to) =>
            x <= from || x >= to ? 0f : (float)Math.Sin(Math.PI * (x - from) / (to - from));

        /// <summary>A car standing or rolling straight: the suspension at rest, with a little noise.</summary>
        private static void Rest(Packet p, int i)
        {
            var n = 0.01f * (float)Math.Sin(i * 0.7f);
            p.SuspensionTravel = new WheelSet(0.40f + n, 0.40f - n, 0.41f + n, 0.41f - n);
            p.SuspensionMetres = MetresOf(p.SuspensionTravel);
        }

        /// <summary>The metres the way FH6 sends them: linear in the travel, 0 at about the car at rest.</summary>
        private static WheelSet MetresOf(WheelSet travel) => new WheelSet(
            0.13f * (travel.FrontLeft - 0.36f), 0.13f * (travel.FrontRight - 0.36f),
            0.12f * (travel.RearLeft - 0.36f), 0.12f * (travel.RearRight - 0.36f));

        /// <summary>
        /// The place in the made-up race, from a share of it: 4th on the grid, then two overtakes (4 → 3 → 2),
        /// so the position box has something to show (the game sends 0 in free roam and 1 in solo events).
        /// </summary>
        public static int PositionAt(float share) => share < 0.35f ? 4 : share < 0.62f ? 3 : 2;

        /// <summary>Where the made-up road is at distance s, and the car facing along it.</summary>
        private static void Place(Packet p, int laps, float s)
        {
            // The yaw is the game's: 0 = facing +Z, π/2 = facing +X (atan2 of the way along the road).
            if (laps > 0)
            {
                var angle = s / Radius;
                p.PositionX = Radius * (float)Math.Cos(angle);
                p.PositionZ = Radius * (float)Math.Sin(angle);
                // A hill on one side of the circle, so the 3D view has some relief.
                p.PositionY = 100f + 8f * (float)Math.Sin(angle * 2);
                p.Yaw = (float)Math.Atan2(-Math.Sin(angle), Math.Cos(angle));
            }
            else
            {
                // A long gentle S, so the start and the path are easy to tell apart.
                p.PositionX = s;
                p.PositionZ = 200f * (float)Math.Sin(s / 400f);
                p.PositionY = 50f + s * 0.01f;
                p.Yaw = (float)Math.Atan2(1.0, 0.5 * Math.Cos(s / 400f));
            }
        }

        /// <summary>A zeroed "race off" packet, as the game sends in menus.</summary>
        public static Packet Menu(uint clock) => new Packet { TimestampMs = clock };

        /// <summary>Driving in free roam (no race clock) for some seconds, from a point.</summary>
        public static IEnumerable<Packet> FreeRoam(float seconds, uint startClockMs = 1000, float x = 0f, float z = 0f,
                                                   int carOrdinal = 247, int carClass = 4)
        {
            var clock = startClockMs;
            for (var i = 0; i < seconds * Rate; i++)
            {
                var p = BasePacket(carOrdinal, carClass, clock);
                p.PositionX = x + i * 0.3f;
                p.PositionZ = z;
                // Facing +X, the way it drives.
                p.Yaw = (float)(Math.PI / 2);
                p.Speed = 18f;
                p.VelocityZ = 18f;
                Rest(p, i);
                yield return p;
                clock += 1000u / Rate;
            }
        }

        private static Packet BasePacket(int carOrdinal, int carClass, uint clock) => new Packet
        {
            IsRaceOn = true,
            TimestampMs = clock,
            CarOrdinal = carOrdinal,
            CarClass = carClass,
            CarPerformanceIndex = 812,
            DrivetrainType = 2,
            NumCylinders = 8,
            EngineMaxRpm = 8000f,
            EngineIdleRpm = 900f,
        };
    }
}
