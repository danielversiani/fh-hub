using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>What one car held on the G-force radar: its peaks, its envelope and how long it was driven.</summary>
    [DataContract]
    public sealed class GForceCar
    {
        /// <summary>The car (CarOrdinal).</summary>
        [DataMember(Order = 1)] public int car;
        /// <summary>The most held (G, positive) turning right, turning left, accelerating and braking.</summary>
        [DataMember(Order = 2)] public float right;
        [DataMember(Order = 3)] public float left;
        [DataMember(Order = 4)] public float accel;
        [DataMember(Order = 5)] public float brake;
        /// <summary>The envelope: <see cref="GForceTracker.Sectors"/> sectors (see <see cref="GForceReading.Envelope"/>).</summary>
        [DataMember(Order = 6)] public float[] envelope = new float[GForceTracker.Sectors];
        /// <summary>Seconds driven (above 1 m/s).</summary>
        [DataMember(Order = 7)] public float seconds;

        public GForceCar Copy()
        {
            var c = (GForceCar)MemberwiseClone();
            c.envelope = (float[])(envelope ?? new float[GForceTracker.Sectors]).Clone();
            return c;
        }

        /// <summary>Puts every value in its range (a hand-edited file can have anything).</summary>
        public void Clean()
        {
            right = G(right);
            left = G(left);
            accel = G(accel);
            brake = G(brake);
            var fixedEnvelope = new float[GForceTracker.Sectors];
            if (envelope != null)
                for (var i = 0; i < Math.Min(envelope.Length, fixedEnvelope.Length); i++) fixedEnvelope[i] = G(envelope[i]);
            envelope = fixedEnvelope;
            seconds = float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f ? 0f : seconds;
        }

        private static float G(float v) => float.IsNaN(v) || v < 0f ? 0f : Math.Min(GForceTracker.CrashG, v);
    }

    /// <summary>
    /// Every car's G-force records, as the app keeps them in %APPDATA%\ForzaPaddock\gforce.json (through
    /// <see cref="IGForceStore"/>, or <see cref="GForceTracker.Export"/> and <see cref="GForceTracker.Import"/>).
    /// </summary>
    [DataContract]
    public sealed class GForceRecords
    {
        /// <summary>
        /// The rule the records were learned with: 1 = held peaks (100 ms means, 0.25 s window, nothing for a
        /// moment after a crash). Records of another rule are learned again.
        /// </summary>
        public const int CurrentVersion = 1;

        [DataMember(Order = 1)] public int version = CurrentVersion;
        [DataMember(Order = 2)] public List<GForceCar> cars = new List<GForceCar>();

        /// <summary>
        /// Drops what cannot be used: another rule's records, cars without a number, repeated cars (the
        /// first is kept), values out of range.
        /// </summary>
        public void Clean()
        {
            var kept = new List<GForceCar>();
            if (version == CurrentVersion && cars != null)
            {
                var seen = new HashSet<int>();
                foreach (var c in cars)
                {
                    if (c == null || c.car == 0 || !seen.Add(c.car)) continue;
                    c.Clean();
                    kept.Add(c);
                }
            }
            version = CurrentVersion;
            cars = kept;
        }
    }

    /// <summary>Where the G-force records are kept between sessions (a file on the player's PC).</summary>
    public interface IGForceStore
    {
        /// <summary>The records kept, or null when there are none.</summary>
        GForceRecords? Load();

        void Save(GForceRecords records);
    }
}
