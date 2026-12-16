using System;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>A value per wheel.</summary>
    public struct WheelSet
    {
        public float FrontLeft, FrontRight, RearLeft, RearRight;

        public WheelSet(float frontLeft, float frontRight, float rearLeft, float rearRight)
        {
            FrontLeft = frontLeft;
            FrontRight = frontRight;
            RearLeft = rearLeft;
            RearRight = rearRight;
        }

        public float Front => (FrontLeft + FrontRight) / 2f;
        public float Rear => (RearLeft + RearRight) / 2f;
        public float Max => Math.Max(Math.Max(FrontLeft, FrontRight), Math.Max(RearLeft, RearRight));

        public float this[int wheel] => wheel switch
        {
            0 => FrontLeft,
            1 => FrontRight,
            2 => RearLeft,
            _ => RearRight,
        };
    }

    /// <summary>
    /// One Forza Horizon "Data Out" packet: the 324-byte Horizon "Dash" layout (Forza's published
    /// Sled + Dash format, with 12 Horizon-only bytes at 232: <see cref="CarGroup"/>,
    /// <see cref="SmashableVelDiff"/>, <see cref="SmashableMass"/>). There is no lap-invalid, dirty-lap or
    /// wall-collision field: a hit is estimated (<see cref="Hud.HitJudge"/>). FH6 quirks measured by FH Companion
    /// (MIT, see THIRD_PARTY_NOTICES): tyre temperatures are in °F; IsRaceOn is 1 in free roam too (0 only
    /// in pause and menus); CurrentLap stays 0 in free roam; DistanceTraveled is not metres (about 5,950
    /// per lap on any circuit, the same at the same place on every lap).
    /// </summary>
    public sealed class Packet
    {
        public const int Length = 324;

        public bool IsRaceOn;
        public uint TimestampMs;
        public float EngineMaxRpm, EngineIdleRpm, CurrentEngineRpm;
        /// <summary>Car-space acceleration in m/s² (X right, Y up, Z forward).</summary>
        public float AccelerationX, AccelerationY, AccelerationZ;
        public float VelocityX, VelocityY, VelocityZ;
        /// <summary>Car-space rotation in rad/s; Y is the yaw rate (turning left or right).</summary>
        public float AngularVelocityX, AngularVelocityY, AngularVelocityZ;
        public float Yaw, Pitch, Roll;
        /// <summary>0 = fully stretched, 1 = fully compressed.</summary>
        public WheelSet SuspensionTravel;
        /// <summary>0 = rolling, positive = spinning, negative = locking.</summary>
        public WheelSet TireSlipRatio;
        public WheelSet WheelRotationSpeed;
        /// <summary>
        /// How deep each wheel is in a puddle (0 = dry). The "on a rumble strip" flags before it (bytes
        /// 116–131) are always 0 in FH6, so they are not read.
        /// </summary>
        public WheelSet PuddleDepth;
        /// <summary>
        /// How much the ground shakes each wheel. FH6 sends a few fixed values (0.1, 0.12, 0.24, 0.6) on
        /// kerbs and road edges, one side at a time, and 0 on smooth asphalt (the owner's laps of 2026-11-27).
        /// </summary>
        public WheelSet SurfaceRumble;
        public WheelSet TireSlipAngle;
        /// <summary>Above 1 the tyre has passed its grip limit.</summary>
        public WheelSet TireCombinedSlip;
        /// <summary>
        /// The suspension's travel in metres (the Dash format's SuspensionTravelMeters, bytes 196–211). In FH6
        /// it is exactly linear in <see cref="SuspensionTravel"/> and about 0 with the car at rest: negative
        /// stretched, positive compressed (the owner's recordings, 2026-12-11; see
        /// <see cref="Dynamics.SuspensionTracker"/>). 0 in recordings and made-up packets from before it was read.
        /// </summary>
        public WheelSet SuspensionMetres;
        public int CarOrdinal, CarClass, CarPerformanceIndex, DrivetrainType, NumCylinders;
        /// <summary>
        /// The car's group (FH6's field list: "CarGroup", bytes 232–235): the same number on every packet of a car in
        /// the owner's recordings (18, 21, 11…). Not used yet.
        /// </summary>
        public int CarGroup;
        /// <summary>
        /// Speed lost hitting a smashable object (FH6's field list: "SmashableVelDiff", m/s, bytes 236–239), and that
        /// object's mass (kg, bytes 240–243). In the owner's recordings both are 0 in 99.95% of the packets and
        /// non-zero in single-packet episodes that repeat at the same spot lap after lap, not at the six biggest wall
        /// crashes: breakable scenery, not walls. Not used for the HUD's flag: whether the game flags a lap for them is
        /// not known (2026-12-15).
        /// </summary>
        public float SmashableVelDiff, SmashableMass;
        public float PositionX, PositionY, PositionZ;
        /// <summary>m/s.</summary>
        public float Speed;
        public float Power, Torque;
        /// <summary>°F, as the game sends it.</summary>
        public WheelSet TireTempF;
        public float Boost, Fuel, DistanceTraveled;
        public float BestLap, LastLap, CurrentLap, CurrentRaceTime;
        public int LapNumber, RacePosition;
        /// <summary>0–255.</summary>
        public int Accel, Brake, Clutch, HandBrake;
        public int Gear;
        /// <summary>-127 (full left) to 127 (full right).</summary>
        public int Steer;
        /// <summary>
        /// How far the car is from the game's driving line (byte 321, -127 to 127; it stays at ±127 far from it). Not used
        /// yet.
        /// </summary>
        public int NormalizedDrivingLine;
        /// <summary>The game's AI braking compared with the player's (byte 322, -127 to 127). Not used yet; byte 323 is always 0.</summary>
        public int NormalizedAIBrakeDifference;

        public float SpeedKmh => Speed * 3.6f;
        public float Throttle01 => Accel / 255f;
        public float Brake01 => Brake / 255f;
        public float Clutch01 => Clutch / 255f;
        public float HandBrake01 => HandBrake / 255f;
        public float Steer01 => Math.Max(-1f, Steer / 127f);

        public WheelSet TireTempC => new WheelSet(
            FahrenheitToCelsius(TireTempF.FrontLeft), FahrenheitToCelsius(TireTempF.FrontRight),
            FahrenheitToCelsius(TireTempF.RearLeft), FahrenheitToCelsius(TireTempF.RearRight));

        /// <summary>Menus and pauses send zeroed packets: those carry no car.</summary>
        public bool HasCar => IsRaceOn && CarOrdinal != 0;

        /// <summary>
        /// A timed event is running: the lap clock runs. Not IsRaceOn (1 in free roam too) and not the race
        /// time (the owner saw the delta box running in free roam with it, 2026-11-27).
        /// </summary>
        public bool InTimedEvent => HasCar && CurrentLap > 0f;

        public static float FahrenheitToCelsius(float f) => (f - 32f) * 5f / 9f;

        /// <summary>The class letter, in the game's PI order (FH6: 0..6 = D C B A S1 S2 R).</summary>
        public static string ClassName(int carClass) => carClass switch
        {
            0 => "D",
            1 => "C",
            2 => "B",
            3 => "A",
            4 => "S1",
            5 => "S2",
            6 => "R",
            // Not seen yet in FH6 telemetry; X sits above R in the game.
            7 => "X",
            _ => "?",
        };

        public static string DrivetrainName(int drivetrain) => drivetrain switch
        {
            0 => "FWD",
            1 => "RWD",
            2 => "AWD",
            _ => "?",
        };

        /// <summary>Gear as the dash shows it: 0 is reverse.</summary>
        public static string GearName(int gear) => gear == 0 ? "R" : gear.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Reads a packet, or null when the bytes are not the Horizon layout.</summary>
        public static Packet? Parse(byte[] data, int length)
        {
            if (data == null || length != Length || data.Length < Length || !BitConverter.IsLittleEndian) return null;
            var p = new Packet
            {
                IsRaceOn = I32(data, 0) != 0,
                TimestampMs = BitConverter.ToUInt32(data, 4),
                EngineMaxRpm = F(data, 8),
                EngineIdleRpm = F(data, 12),
                CurrentEngineRpm = F(data, 16),
                AccelerationX = F(data, 20),
                AccelerationY = F(data, 24),
                AccelerationZ = F(data, 28),
                VelocityX = F(data, 32),
                VelocityY = F(data, 36),
                VelocityZ = F(data, 40),
                AngularVelocityX = F(data, 44),
                AngularVelocityY = F(data, 48),
                AngularVelocityZ = F(data, 52),
                Yaw = F(data, 56),
                Pitch = F(data, 60),
                Roll = F(data, 64),
                SuspensionTravel = Wheels(data, 68),
                TireSlipRatio = Wheels(data, 84),
                WheelRotationSpeed = Wheels(data, 100),
                PuddleDepth = Wheels(data, 132),
                SurfaceRumble = Wheels(data, 148),
                TireSlipAngle = Wheels(data, 164),
                TireCombinedSlip = Wheels(data, 180),
                SuspensionMetres = Wheels(data, 196),
                CarOrdinal = I32(data, 212),
                CarClass = I32(data, 216),
                CarPerformanceIndex = I32(data, 220),
                DrivetrainType = I32(data, 224),
                NumCylinders = I32(data, 228),
                CarGroup = I32(data, 232),
                SmashableVelDiff = F(data, 236),
                SmashableMass = F(data, 240),
                PositionX = F(data, 244),
                PositionY = F(data, 248),
                PositionZ = F(data, 252),
                Speed = F(data, 256),
                Power = F(data, 260),
                Torque = F(data, 264),
                TireTempF = Wheels(data, 268),
                Boost = F(data, 284),
                Fuel = F(data, 288),
                DistanceTraveled = F(data, 292),
                BestLap = F(data, 296),
                LastLap = F(data, 300),
                CurrentLap = F(data, 304),
                CurrentRaceTime = F(data, 308),
                LapNumber = BitConverter.ToUInt16(data, 312),
                RacePosition = data[314],
                Accel = data[315],
                Brake = data[316],
                Clutch = data[317],
                HandBrake = data[318],
                Gear = data[319],
                Steer = unchecked((sbyte)data[320]),
                NormalizedDrivingLine = unchecked((sbyte)data[321]),
                NormalizedAIBrakeDifference = unchecked((sbyte)data[322]),
            };
            return p;
        }

        /// <summary>The bytes of this packet in the same layout (for the demo feed and tests).</summary>
        public byte[] ToBytes()
        {
            var b = new byte[Length];
            W(b, 0, IsRaceOn ? 1 : 0);
            Array.Copy(BitConverter.GetBytes(TimestampMs), 0, b, 4, 4);
            W(b, 8, EngineMaxRpm);
            W(b, 12, EngineIdleRpm);
            W(b, 16, CurrentEngineRpm);
            W(b, 20, AccelerationX);
            W(b, 24, AccelerationY);
            W(b, 28, AccelerationZ);
            W(b, 32, VelocityX);
            W(b, 36, VelocityY);
            W(b, 40, VelocityZ);
            W(b, 44, AngularVelocityX);
            W(b, 48, AngularVelocityY);
            W(b, 52, AngularVelocityZ);
            W(b, 56, Yaw);
            W(b, 60, Pitch);
            W(b, 64, Roll);
            W(b, 68, SuspensionTravel);
            W(b, 84, TireSlipRatio);
            W(b, 100, WheelRotationSpeed);
            W(b, 132, PuddleDepth);
            W(b, 148, SurfaceRumble);
            W(b, 164, TireSlipAngle);
            W(b, 180, TireCombinedSlip);
            W(b, 196, SuspensionMetres);
            W(b, 212, CarOrdinal);
            W(b, 216, CarClass);
            W(b, 220, CarPerformanceIndex);
            W(b, 224, DrivetrainType);
            W(b, 228, NumCylinders);
            W(b, 232, CarGroup);
            W(b, 236, SmashableVelDiff);
            W(b, 240, SmashableMass);
            W(b, 244, PositionX);
            W(b, 248, PositionY);
            W(b, 252, PositionZ);
            W(b, 256, Speed);
            W(b, 260, Power);
            W(b, 264, Torque);
            W(b, 268, TireTempF);
            W(b, 284, Boost);
            W(b, 288, Fuel);
            W(b, 292, DistanceTraveled);
            W(b, 296, BestLap);
            W(b, 300, LastLap);
            W(b, 304, CurrentLap);
            W(b, 308, CurrentRaceTime);
            Array.Copy(BitConverter.GetBytes((ushort)LapNumber), 0, b, 312, 2);
            b[314] = (byte)RacePosition;
            b[315] = (byte)Accel;
            b[316] = (byte)Brake;
            b[317] = (byte)Clutch;
            b[318] = (byte)HandBrake;
            b[319] = (byte)Gear;
            b[320] = unchecked((byte)(sbyte)Steer);
            b[321] = unchecked((byte)(sbyte)NormalizedDrivingLine);
            b[322] = unchecked((byte)(sbyte)NormalizedAIBrakeDifference);
            return b;
        }

        private static float F(byte[] d, int o) => BitConverter.ToSingle(d, o);
        private static int I32(byte[] d, int o) => BitConverter.ToInt32(d, o);
        private static WheelSet Wheels(byte[] d, int o) => new WheelSet(F(d, o), F(d, o + 4), F(d, o + 8), F(d, o + 12));
        private static void W(byte[] b, int o, float v) => Array.Copy(BitConverter.GetBytes(v), 0, b, o, 4);
        private static void W(byte[] b, int o, int v) => Array.Copy(BitConverter.GetBytes(v), 0, b, o, 4);

        private static void W(byte[] b, int o, WheelSet w)
        {
            W(b, o, w.FrontLeft);
            W(b, o + 4, w.FrontRight);
            W(b, o + 8, w.RearLeft);
            W(b, o + 12, w.RearRight);
        }
    }
}
