using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.Core.Tests;

public class ResamplerTests
{
    private static float[] Sine(double hz, int rate, double seconds, double level = 0.5) =>
        Enumerable.Range(0, (int)(rate * seconds)).Select(i => (float)(level * Math.Sin(2 * Math.PI * hz * i / rate))).ToArray();

    private static double Rms(float[] x, int from, int to)
    {
        double sum = 0;
        for (var i = from; i < to; i++) sum += x[i] * x[i];
        return Math.Sqrt(sum / (to - from));
    }

    [Theory]
    [InlineData(44100, 48000)]
    [InlineData(22050, 48000)]
    [InlineData(48000, 44100)]
    [InlineData(96000, 48000)]
    [InlineData(16000, 48000)]
    public void A_tone_keeps_its_pitch_and_level_at_the_new_rate(int from, int to)
    {
        var input = Sine(1000, from, 0.5);
        var output = Resampler.Convert(input, from, to);
        Assert.Equal((int)((long)input.Length * to / from), output.Length);

        // The same sine at the new rate, away from the ends.
        var margin = to / 50;
        double err = 0;
        for (var i = margin; i < output.Length - margin; i++)
        {
            var expected = 0.5 * Math.Sin(2 * Math.PI * 1000 * i / to);
            err = Math.Max(err, Math.Abs(output[i] - expected));
        }
        Assert.True(err < 0.01, $"{from}->{to}: {err}");
        // Normalised by its weights: the level holds at the ends too.
        Assert.InRange(Rms(output, 0, to / 100), 0.25, 0.45);
    }

    [Fact]
    public void Going_down_cuts_what_the_lower_rate_cannot_carry()
    {
        // 30 kHz at 96 kHz has nothing to become at 48 kHz (its limit is 24 kHz): it must not fold back as 18 kHz.
        var output = Resampler.Convert(Sine(30000, 96000, 0.2), 96000, 48000);
        var margin = 48000 / 50;
        Assert.True(Rms(output, margin, output.Length - margin) < 0.01);
    }

    [Fact]
    public void The_same_rate_gives_a_copy_and_the_result_never_changes()
    {
        var input = Sine(700, 48000, 0.05);
        var same = Resampler.Convert(input, 48000, 48000);
        Assert.Equal(input, same);
        Assert.NotSame(input, same);
        Assert.Equal(Resampler.Convert(input, 48000, 44100), Resampler.Convert(input, 48000, 44100));
        Assert.Empty(Resampler.Convert(new float[0], 44100, 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => Resampler.Convert(input, 0, 48000));
    }
}
