using System;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Tests;

public class TriggerEffectTests
{
    private static byte[] Bytes(params int[] b) => b.Select(x => (byte)x).ToArray();

    [Fact]
    public void OffIsModeFiveAndZeros()
    {
        Assert.Equal(Bytes(0x05, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), TriggerEffect.Off.ToArray());
    }

    [Fact]
    public void FullFeedbackFillsEveryZone()
    {
        // All 10 zones active (0x3FF) and every 3-bit strength at 7 (strength 8 − 1).
        Assert.Equal(Bytes(0x21, 0xFF, 0x03, 0xFF, 0xFF, 0xFF, 0x3F, 0, 0, 0, 0), TriggerEffect.Feedback(0, 8).ToArray());
    }

    [Fact]
    public void FeedbackStartsAtItsPosition()
    {
        // Zones 5–9 active, strength 1 stored as 0.
        Assert.Equal(Bytes(0x21, 0xE0, 0x03, 0, 0, 0, 0, 0, 0, 0, 0), TriggerEffect.Feedback(5, 1).ToArray());
        Assert.Equal(TriggerEffect.Off, TriggerEffect.Feedback(3, 0));
    }

    [Fact]
    public void WeaponMarksItsTwoEnds()
    {
        Assert.Equal(Bytes(0x25, 0x24, 0x00, 0x07, 0, 0, 0, 0, 0, 0, 0), TriggerEffect.Weapon(2, 5, 8).ToArray());
    }

    [Fact]
    public void VibrationCarriesItsFrequency()
    {
        Assert.Equal(Bytes(0x26, 0xFF, 0x03, 0xFF, 0xFF, 0xFF, 0x3F, 0, 0, 40, 0), TriggerEffect.Vibration(0, 8, 40).ToArray());
        Assert.Equal(TriggerEffect.Off, TriggerEffect.Vibration(0, 0, 40));
        Assert.Equal(TriggerEffect.Off, TriggerEffect.Vibration(0, 8, 0));
    }

    [Fact]
    public void SlopeHoldsTheEndStrengthAfterItsEnd()
    {
        // Strengths 1, 8, 8, … 8: zone 0 holds 0, zones 1–9 hold 7.
        Assert.Equal(Bytes(0x21, 0xFF, 0x03, 0xF8, 0xFF, 0xFF, 0x3F, 0, 0, 0, 0), TriggerEffect.Slope(0, 1, 1, 8).ToArray());
    }

    [Fact]
    public void SlopeRoundsLikeTheReference()
    {
        // 2 → 3 over two zones puts 2.5 in the middle, which rounds to even (2), as the reference does.
        var e = TriggerEffect.Slope(0, 2, 2, 3);
        var packed = e[3] | (e[4] << 8) | (e[5] << 16) | (e[6] << 24);
        Assert.Equal(1, packed & 7);
        Assert.Equal(1, (packed >> 3) & 7);
        Assert.Equal(2, (packed >> 6) & 7);
    }

    [Fact]
    public void OutOfRangeValuesArePulledIn()
    {
        Assert.Equal(TriggerEffect.Feedback(9, 8), TriggerEffect.Feedback(12, 20));
        Assert.Equal(TriggerEffect.Weapon(7, 8, 1), TriggerEffect.Weapon(9, 3, 1));
        Assert.Equal(255, TriggerEffect.Vibration(0, 4, 999)[9]);
    }

    [Fact]
    public void ZonesNeedTenValues()
    {
        Assert.Throws<ArgumentException>(() => TriggerEffect.ZoneFeedback(new[] { 1, 2, 3 }));
    }
}

public class DualSenseReportTests
{
    [Fact]
    public void UsbReportSetsOnlyTheTriggersGiven()
    {
        var left = TriggerEffect.Feedback(0, 8);
        var r = DualSenseReport.Triggers(PadLink.Usb, left, null);
        Assert.Equal(48, r.Length);
        Assert.Equal(0x02, r[0]);
        Assert.Equal(0x08, r[1]);
        Assert.Equal(0, r[2]);
        Assert.All(r.Skip(11).Take(11), b => Assert.Equal(0, b));
        Assert.Equal(left.ToArray(), r.Skip(22).Take(11).ToArray());
        Assert.All(r.Skip(33), b => Assert.Equal(0, b));
    }

    [Fact]
    public void BluetoothReportHasItsFrameAndCrc()
    {
        var right = TriggerEffect.Vibration(1, 6, 45);
        var r = DualSenseReport.Triggers(PadLink.Bluetooth, TriggerEffect.Off, right, sequence: 3);
        Assert.Equal(78, r.Length);
        Assert.Equal(0x31, r[0]);
        Assert.Equal(0x30, r[1]);
        Assert.Equal(0x10, r[2]);
        Assert.Equal(0x0C, r[3]);
        Assert.Equal(right.ToArray(), r.Skip(13).Take(11).ToArray());
        Assert.Equal(TriggerEffect.Off.ToArray(), r.Skip(24).Take(11).ToArray());
        var expected = BitwiseCrc(new byte[] { 0xA2 }.Concat(r.Take(74)).ToArray());
        Assert.Equal(expected, BitConverter.ToUInt32(r, 74));
    }

    [Fact]
    public void SequenceWrapsAtSixteen()
    {
        Assert.Equal(0x10, DualSenseReport.Triggers(PadLink.Bluetooth, null, TriggerEffect.Off, 17)[1]);
    }

    [Fact]
    public void Crc32MatchesTheStandardCheckValue()
    {
        var data = Encoding.ASCII.GetBytes("123456789");
        Assert.Equal(0xCBF43926u, Crc32.Compute(data, 0, data.Length));
    }

    [Fact]
    public void PaddingKeepsTheReportAndAddsZeros()
    {
        var r = DualSenseReport.Triggers(PadLink.Usb, TriggerEffect.Off, TriggerEffect.Off);
        var padded = DualSenseReport.Padded(r, 64);
        Assert.Equal(r, padded.Take(48).ToArray());
        Assert.All(padded.Skip(48), b => Assert.Equal(0, b));
        Assert.Throws<ArgumentException>(() => DualSenseReport.Padded(r, 40));
    }

    // A second, bit-by-bit CRC, written apart from the table one, to check it.
    private static uint BitwiseCrc(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc >> 1) ^ (0xEDB88320u & (uint)-(int)(crc & 1));
        }
        return ~crc;
    }
}

public class TriggerSampleTests
{
    [Fact]
    public void NoStrengthMeansNoForce()
    {
        foreach (TriggerSample s in Enum.GetValues(typeof(TriggerSample)))
            Assert.Equal(TriggerEffect.Off, TriggerSamples.Make(s, 0f));
    }

    [Fact]
    public void FullBrakeRampEndsAtTheHardestStrength()
    {
        var e = TriggerSamples.Make(TriggerSample.BrakeRamp, 1f);
        Assert.Equal(TriggerKind.Feedback, e.Kind);
        var packed = e[3] | (e[4] << 8) | (e[5] << 16) | (e[6] << 24);
        Assert.Equal(7, (packed >> 27) & 7);
        // Zone 0 (trigger at rest) stays free.
        Assert.Equal(0, e[1] & 1);
    }

    [Fact]
    public void TheBrakeCurveFirmsUpZoneByZoneToTheFullStrength()
    {
        Assert.Equal(new[] { 0, 1, 1, 1, 2, 3, 4, 5, 6, 8 }, TriggerSamples.Strengths(TriggerSamples.BrakeCurve(1f, 0.5f)));
        // An even ramp uses every level on the way down.
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 5, 6, 7, 8 }, TriggerSamples.Strengths(TriggerSamples.BrakeCurve(1f, 0f)));
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(1f)]
    public void TheBrakeNeverGetsLighterDeeperIn(float strength)
    {
        foreach (var curve in new[] { 0f, 0.3f, 0.5f, 1f })
        {
            var zones = TriggerSamples.Strengths(TriggerSamples.BrakeCurve(strength, curve));
            Assert.Equal(0, zones[0]);
            Assert.Equal(1, zones[1]);
            Assert.Equal(TriggerSamples.Level(strength), zones[9]);
            for (var i = 2; i < zones.Length; i++) Assert.True(zones[i] >= zones[i - 1]);
        }
    }

    [Fact]
    public void ASteeperCurveStaysLightForLonger()
    {
        var even = TriggerSamples.Strengths(TriggerSamples.BrakeCurve(1f, 0f)).Sum();
        var steep = TriggerSamples.Strengths(TriggerSamples.BrakeCurve(1f, 1f)).Sum();
        Assert.True(steep < even);
    }

    [Fact]
    public void ZoneStrengthsReadBackFromTheBytes()
    {
        Assert.Equal(new[] { 1, 8, 8, 8, 8, 8, 8, 8, 8, 8 }, TriggerSamples.Strengths(TriggerEffect.Slope(0, 1, 1, 8)));
        Assert.Equal(new int[10], TriggerSamples.Strengths(TriggerEffect.Vibration(2, 5, 20)));
    }

    [Fact]
    public void BrakeWallIsLightBeforeTheWall()
    {
        var e = TriggerSamples.Make(TriggerSample.BrakeWall, 1f, wall: 6);
        var packed = e[3] | (e[4] << 8) | (e[5] << 16) | (e[6] << 24);
        Assert.Equal(0, (packed >> 15) & 7);
        Assert.Equal(7, (packed >> 18) & 7);
    }

    [Fact]
    public void ShakingSamplesUseTheirFrequency()
    {
        Assert.Equal(22, TriggerSamples.Make(TriggerSample.Abs, 0.5f)[9]);
        Assert.Equal(60, TriggerSamples.Make(TriggerSample.Wheelspin, 0.5f, frequency: 60)[9]);
    }

    [Fact]
    public void StrengthMapsToEightSteps()
    {
        Assert.Equal(0, TriggerSamples.Level(0f));
        Assert.Equal(1, TriggerSamples.Level(0.1f));
        Assert.Equal(4, TriggerSamples.Level(0.5f));
        Assert.Equal(8, TriggerSamples.Level(1.5f));
        Assert.Equal(0, TriggerSamples.Level(float.NaN));
    }
}

public class HapticTests
{
    private const int Rate = 48000;

    private static float[] Play(HapticSample sample, int frames, float volume = 1f)
    {
        var mixer = new HapticMixer(Rate) { Volume = volume };
        mixer.Play(HapticSamples.Make(sample));
        var output = new float[frames * 4];
        mixer.Render(output, frames, 4);
        return output;
    }

    private static double Energy(float[] output, int channel) =>
        Enumerable.Range(0, output.Length / 4).Sum(i => (double)output[i * 4 + channel] * output[i * 4 + channel]);

    [Fact]
    public void TheSameSampleGivesTheSameSound()
    {
        foreach (HapticSample s in Enum.GetValues(typeof(HapticSample)))
            Assert.Equal(Play(s, 4800), Play(s, 4800));
    }

    [Fact]
    public void OnlyTheActuatorChannelsMove()
    {
        foreach (HapticSample s in Enum.GetValues(typeof(HapticSample)))
        {
            var o = Play(s, 4800);
            Assert.Equal(0, Energy(o, 0));
            Assert.Equal(0, Energy(o, 1));
            Assert.True(Energy(o, 2) + Energy(o, 3) > 0, s + " is silent");
            Assert.All(o, v => Assert.InRange(v, -1f, 1f));
        }
    }

    [Fact]
    public void KerbsPlayOnTheirSide()
    {
        var left = Play(HapticSample.KerbLeft, 9600);
        Assert.True(Energy(left, 2) > 0);
        Assert.Equal(0, Energy(left, 3));
        var right = Play(HapticSample.KerbRight, 9600);
        Assert.Equal(0, Energy(right, 2));
        Assert.True(Energy(right, 3) > 0);
    }

    [Fact]
    public void VolumeZeroIsSilence()
    {
        Assert.All(Play(HapticSample.Crash, 4800, volume: 0f), v => Assert.Equal(0f, v));
    }

    [Fact]
    public void AVoiceEndsAfterItsLength()
    {
        var mixer = new HapticMixer(Rate);
        mixer.Play(HapticSamples.Make(HapticSample.Shift));
        var output = new float[Rate * 4];
        mixer.Render(output, Rate / 20, 4);
        Assert.True(mixer.Playing);
        mixer.Render(output, Rate / 2, 4);
        Assert.False(mixer.Playing);
    }

    [Fact]
    public void TheLimiterBendsOnlyLoudValues()
    {
        Assert.Equal(0.5f, HapticMixer.Limit(0.5f));
        Assert.InRange(HapticMixer.Limit(3f), 0.8f, 1f);
        Assert.Equal(-HapticMixer.Limit(3f), HapticMixer.Limit(-3f));
    }
}
