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
        /// <summary>Radius of the made-up circuit (a lap of about 942 m).</summary>
        public const float Radius = 150f;

        /// <param name="laps">Laps of the circuit; 0 means a sprint along a curve, of <paramref name="sprintMeters"/>.</param>
        /// <param name="paceGain">How much faster each lap is than the one before (0.02 = 2%).</param>
        public static IEnumerable<Packet> Event(int laps, float paceGain = 0.02f, float sprintMeters = 1500f,
                                                int carOrdinal = 247, int carClass = 4, uint startClockMs = 1000,
                                                float paceFactor = 1f)
        {
            var lapLength = (float)(2 * Math.PI * Radius);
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

                tempF = Math.Min(230f, tempF + 0.05f);
                p.TireTempF = new WheelSet(tempF + 4, tempF + 2, tempF, tempF - 1);
                // A short slide out of one corner per lap, and some wheelspin at the start.
                var slide = (s % lapLength) > 300f && (s % lapLength) < 340f;
                var rear = slide ? 1.3f : 0.4f;
                p.TireCombinedSlip = new WheelSet(0.5f, 0.5f, rear, rear);
                p.TireSlipAngle = new WheelSet(0.4f, 0.4f, slide ? 1.2f : 0.3f, slide ? 1.2f : 0.3f);
                var spin = s < 15f ? 1.4f : 0.1f;
                p.TireSlipRatio = new WheelSet(0.05f, 0.05f, spin, spin);
                p.SuspensionTravel = new WheelSet(0.5f, 0.5f, 0.5f, 0.5f);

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
                p.Speed = 10f;
                yield return p;
                clock += 1000u / Rate;
            }
        }

        /// <summary>Where the made-up road is at distance s.</summary>
        private static void Place(Packet p, int laps, float s)
        {
            if (laps > 0)
            {
                var angle = s / Radius;
                p.PositionX = Radius * (float)Math.Cos(angle);
                p.PositionZ = Radius * (float)Math.Sin(angle);
                // A hill on one side of the circle, so the 3D view has some relief.
                p.PositionY = 100f + 8f * (float)Math.Sin(angle * 2);
            }
            else
            {
                // A long gentle S, so the start and the path are easy to tell apart.
                p.PositionX = s;
                p.PositionZ = 200f * (float)Math.Sin(s / 400f);
                p.PositionY = 50f + s * 0.01f;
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
                p.Speed = 18f;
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
