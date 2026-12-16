using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.Core.Tests;

public class CueSoundsTests
{
    private const int Rate = 48000;

    /// <summary>A voice rendered whole at 48 kHz.</summary>
    internal static float[] Render(CueVoice voice, int rate = Rate)
    {
        var samples = new float[(int)Math.Ceiling(voice.Seconds * rate) + 1];
        voice.Mix(samples, samples.Length, rate);
        return samples;
    }

    /// <summary>The power of the signal at one frequency (Goertzel).</summary>
    internal static double Power(float[] x, double hz, int rate = Rate)
    {
        var w = 2 * Math.PI * hz / rate;
        var c = 2 * Math.Cos(w);
        double s1 = 0, s2 = 0;
        foreach (var v in x)
        {
            var s = v + c * s1 - s2;
            s2 = s1;
            s1 = s;
        }
        return s1 * s1 + s2 * s2 - c * s1 * s2;
    }

    /// <summary>The power spectrum (|X|², bins 0 to Nyquist) of the signal, zero-padded to at least four times its length.</summary>
    internal static (double[] power, double hzPerBin) Spectrum(float[] x, int rate = Rate)
    {
        var n = 1;
        while (n < 4 * x.Length) n <<= 1;
        var re = new double[n];
        var im = new double[n];
        for (var i = 0; i < x.Length; i++) re[i] = x[i];
        Fft(re, im);
        var power = new double[n / 2 + 1];
        for (var k = 0; k < power.Length; k++) power[k] = re[k] * re[k] + im[k] * im[k];
        return (power, rate / (double)n);
    }

    private static void Fft(double[] re, double[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }
        for (var len = 2; len <= n; len <<= 1)
        {
            var a = -2 * Math.PI / len;
            for (var i = 0; i < n; i += len)
            {
                for (var k = 0; k < len / 2; k++)
                {
                    double wr = Math.Cos(a * k), wi = Math.Sin(a * k);
                    int p = i + k, q = i + k + len / 2;
                    var tr = re[q] * wr - im[q] * wi;
                    var ti = re[q] * wi + im[q] * wr;
                    re[q] = re[p] - tr;
                    im[q] = im[p] - ti;
                    re[p] += tr;
                    im[p] += ti;
                }
            }
        }
    }

    /// <summary>The share of the signal's energy between <paramref name="lo"/> and <paramref name="hi"/> Hz.</summary>
    internal static double ShareIn(float[] x, double lo, double hi)
    {
        var (power, step) = Spectrum(x);
        double inside = 0, all = 0;
        for (var k = 0; k < power.Length; k++)
        {
            all += power[k];
            var hz = k * step;
            if (hz >= lo && hz <= hi) inside += power[k];
        }
        return all > 0 ? inside / all : 0;
    }

    /// <summary>The strongest frequency (Hz).</summary>
    internal static double Dominant(float[] x)
    {
        var (power, step) = Spectrum(x);
        var best = 1;
        for (var k = 1; k < power.Length; k++)
            if (power[k] > power[best]) best = k;
        return best * step;
    }

    public static IEnumerable<object[]> Every() =>
        from CueSound s in Enum.GetValues(typeof(CueSound))
        from CuePitch p in Enum.GetValues(typeof(CuePitch))
        select new object[] { s, p };

    [Theory]
    [MemberData(nameof(Every))]
    public void Every_sound_keeps_its_energy_between_600_and_2000_Hz(CueSound sound, CuePitch pitch)
    {
        var x = Render(CueSounds.Make(sound, pitch, 1f));
        var share = ShareIn(x, 550, 2100);
        Assert.True(share >= 0.9, $"{sound} {pitch}: {share:0.000} in band");
    }

    [Fact]
    public void The_pitch_moves_every_sound_up()
    {
        foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
        {
            var low = Dominant(Render(CueSounds.Make(sound, CuePitch.Low, 1f)));
            var mid = Dominant(Render(CueSounds.Make(sound, CuePitch.Mid, 1f)));
            var high = Dominant(Render(CueSounds.Make(sound, CuePitch.High, 1f)));
            // The low tone sits on the 600 Hz floor at the two lower pitches.
            if (sound == CueSound.LowTone) Assert.True(low <= mid && mid < high, $"{sound}: {low} {mid} {high}");
            else Assert.True(low < mid && mid < high, $"{sound}: {low} {mid} {high}");
        }
    }

    [Fact]
    public void The_rising_tone_ends_higher_and_the_falling_one_lower()
    {
        var rise = Render(CueSounds.Make(CueSound.Rise, CuePitch.Mid, 1f));
        var fall = Render(CueSounds.Make(CueSound.Fall, CuePitch.Mid, 1f));
        var quarter = rise.Length / 4;
        Assert.True(Dominant(rise[..quarter]) < Dominant(rise[^quarter..]));
        Assert.True(Dominant(fall[..quarter]) > Dominant(fall[^quarter..]));
    }

    [Fact]
    public void Sounds_are_the_same_every_time_start_and_end_at_zero_and_stay_under_their_gain()
    {
        foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
        {
            var a = Render(CueSounds.Make(sound, CuePitch.Mid, 0.7f));
            var b = Render(CueSounds.Make(sound, CuePitch.Mid, 0.7f));
            Assert.Equal(a, b);
            Assert.True(Math.Abs(a[0]) < 1e-3f, $"{sound} starts at {a[0]}");
            var last = (int)Math.Round(CueSounds.Make(sound, CuePitch.Mid, 1f).Seconds * Rate) - 1;
            Assert.True(Math.Abs(a[last]) < 0.02f, $"{sound} ends at {a[last]}");
            Assert.True(a.Max(Math.Abs) <= 0.7f + 1e-4f, $"{sound} peaks at {a.Max(Math.Abs)}");
            Assert.True(a.Max(Math.Abs) > 0.2f, $"{sound} is too quiet");
        }
    }

    [Fact]
    public void Lengths_are_short_and_the_countdown_beeps_at_0_half_and_1_second()
    {
        foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
        {
            var seconds = CueSounds.Seconds(sound);
            Assert.InRange(seconds, 0.02f, sound == CueSound.Countdown ? 1.3f : 0.95f);
        }
        var countdown = Assert.IsType<SequenceVoice>(CueSounds.Make(CueSound.Countdown, CuePitch.Mid, 1f));
        Assert.Equal(new[] { 0f, 0.5f, 1f }, countdown.Onsets().ToArray());
        Assert.InRange(countdown.Seconds, 1.2f, 1.3f);
        // Silence between the beeps.
        var x = Render(countdown);
        Assert.True(x.Skip((int)(0.2 * Rate)).Take((int)(0.25 * Rate)).Max(Math.Abs) < 1e-6f);
    }

    [Fact]
    public void The_volume_slider_is_squared_and_clamped()
    {
        Assert.Equal(0f, CueLevel.Gain(0));
        Assert.Equal(0.25f, CueLevel.Gain(50), 4);
        Assert.Equal(1f, CueLevel.Gain(100));
        Assert.Equal(0f, CueLevel.Gain(-20));
        Assert.Equal(1f, CueLevel.Gain(180));
    }
}
