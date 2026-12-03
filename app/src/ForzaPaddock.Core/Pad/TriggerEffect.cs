using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>The families of trigger force the DualSense knows (the first of the 11 bytes).</summary>
    public enum TriggerKind
    {
        Off = 0x05,
        Feedback = 0x21,
        Weapon = 0x25,
        Vibration = 0x26,
    }

    /// <summary>
    /// The 11 bytes that set one adaptive trigger (ADR-0026). The layouts follow John "Nielk1" Klein's
    /// TriggerEffectGenerator (MIT, see app/THIRD_PARTY_NOTICES.md).
    /// </summary>
    /// <remarks>
    /// The trigger's travel is split in 10 zones: position 0 is the trigger at rest, 9 pressed in full.
    /// Strengths and amplitudes run 1 (lightest) to 8 (hardest); 0 means none, and an effect with nothing
    /// in it becomes <see cref="Off"/>. Frequencies are in hertz. Values out of range are pulled into it
    /// rather than refused, so a live effect worked out from telemetry can never send a broken report.
    /// </remarks>
    public sealed class TriggerEffect : IEquatable<TriggerEffect>
    {
        public const int Size = 11;
        public const int Zones = 10;

        private readonly byte[] _bytes;

        private TriggerEffect(byte[] bytes)
        {
            _bytes = bytes;
        }

        public TriggerKind Kind => (TriggerKind)_bytes[0];

        public byte this[int index] => _bytes[index];

        public byte[] ToArray() => (byte[])_bytes.Clone();

        public void CopyTo(byte[] destination, int index) => Buffer.BlockCopy(_bytes, 0, destination, index, Size);

        /// <summary>No force: the trigger moves freely.</summary>
        public static TriggerEffect Off { get; } = new TriggerEffect(new byte[] { (byte)TriggerKind.Off, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });

        /// <summary>The same resistance from <paramref name="position"/> to the end of the travel.</summary>
        public static TriggerEffect Feedback(int position, int strength)
        {
            position = Clamp(position, 0, 9);
            strength = Clamp(strength, 0, 8);
            if (strength == 0) return Off;
            var zones = new int[Zones];
            for (var i = position; i < Zones; i++) zones[i] = strength;
            return ZoneFeedback(zones);
        }

        /// <summary>
        /// A resistance between <paramref name="start"/> and <paramref name="end"/> that gives way once
        /// pressed through, like a gun's trigger. Start 2–7, end after start and up to 8.
        /// </summary>
        public static TriggerEffect Weapon(int start, int end, int strength)
        {
            start = Clamp(start, 2, 7);
            end = Clamp(end, start + 1, 8);
            strength = Clamp(strength, 0, 8);
            if (strength == 0) return Off;
            var b = Empty(TriggerKind.Weapon);
            var zones = (1 << start) | (1 << end);
            b[1] = (byte)(zones & 0xFF);
            b[2] = (byte)((zones >> 8) & 0xFF);
            b[3] = (byte)(strength - 1);
            return new TriggerEffect(b);
        }

        /// <summary>The trigger shakes from <paramref name="position"/> to the end, at a frequency in hertz.</summary>
        public static TriggerEffect Vibration(int position, int amplitude, int frequency)
        {
            position = Clamp(position, 0, 9);
            amplitude = Clamp(amplitude, 0, 8);
            var zones = new int[Zones];
            for (var i = position; i < Zones; i++) zones[i] = amplitude;
            return ZoneVibration(frequency, zones);
        }

        /// <summary>A resistance chosen zone by zone (10 values of 0–8; 0 leaves the zone free).</summary>
        public static TriggerEffect ZoneFeedback(IReadOnlyList<int> strengths)
        {
            var (active, packed) = Pack(strengths);
            if (active == 0) return Off;
            var b = Empty(TriggerKind.Feedback);
            WriteZones(b, active, packed);
            return new TriggerEffect(b);
        }

        /// <summary>
        /// A resistance that grows (or falls) evenly from <paramref name="start"/> to <paramref name="end"/>
        /// and stays at the end's strength after it. Start 0–8, end after start and up to 9, strengths 1–8.
        /// </summary>
        public static TriggerEffect Slope(int start, int end, int startStrength, int endStrength)
        {
            start = Clamp(start, 0, 8);
            end = Clamp(end, start + 1, 9);
            startStrength = Clamp(startStrength, 1, 8);
            endStrength = Clamp(endStrength, 1, 8);
            var zones = new int[Zones];
            var slope = 1.0f * (endStrength - startStrength) / (end - start);
            // Rounded the way the reference rounds (to even), so the same inputs give the same bytes.
            for (var i = start; i < Zones; i++)
                zones[i] = i <= end ? (int)Math.Round(startStrength + slope * (i - start)) : endStrength;
            return ZoneFeedback(zones);
        }

        /// <summary>The trigger shakes zone by zone (10 amplitudes of 0–8) at one frequency in hertz.</summary>
        public static TriggerEffect ZoneVibration(int frequency, IReadOnlyList<int> amplitudes)
        {
            frequency = Clamp(frequency, 0, 255);
            var (active, packed) = Pack(amplitudes);
            if (active == 0 || frequency == 0) return Off;
            var b = Empty(TriggerKind.Vibration);
            WriteZones(b, active, packed);
            b[9] = (byte)frequency;
            return new TriggerEffect(b);
        }

        private static (int active, uint packed) Pack(IReadOnlyList<int> values)
        {
            if (values.Count != Zones) throw new ArgumentException("A trigger has exactly 10 zones.", nameof(values));
            var active = 0;
            var packed = 0u;
            for (var i = 0; i < Zones; i++)
            {
                var v = Clamp(values[i], 0, 8);
                if (v == 0) continue;
                packed |= (uint)((v - 1) & 7) << (3 * i);
                active |= 1 << i;
            }
            return (active, packed);
        }

        private static void WriteZones(byte[] b, int active, uint packed)
        {
            b[1] = (byte)(active & 0xFF);
            b[2] = (byte)((active >> 8) & 0xFF);
            b[3] = (byte)(packed & 0xFF);
            b[4] = (byte)((packed >> 8) & 0xFF);
            b[5] = (byte)((packed >> 16) & 0xFF);
            b[6] = (byte)((packed >> 24) & 0xFF);
        }

        private static byte[] Empty(TriggerKind kind)
        {
            var b = new byte[Size];
            b[0] = (byte)kind;
            return b;
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

        public bool Equals(TriggerEffect? other)
        {
            if (other is null) return false;
            for (var i = 0; i < Size; i++)
                if (_bytes[i] != other._bytes[i]) return false;
            return true;
        }

        public override bool Equals(object? obj) => Equals(obj as TriggerEffect);

        public override int GetHashCode()
        {
            var h = 17;
            foreach (var b in _bytes) h = h * 31 + b;
            return h;
        }

        public override string ToString() => Kind + " " + BitConverter.ToString(_bytes);
    }
}
