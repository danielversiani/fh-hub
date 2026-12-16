using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.Core.Tests;

public class CueMixerTests
{
    private const int Rate = 48000;

    /// <summary>A steady tone that lasts long enough for the tests.</summary>
    private static CueVoice Steady(float seconds, float gain = 0.5f, float hz = 1000f) =>
        new ToneVoice(new[] { hz }, new[] { 1f }, seconds, gain);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void The_mix_goes_to_the_front_pair_only(int channels)
    {
        var mixer = new CueMixer(Rate);
        mixer.Play(Steady(0.1f));
        var frames = 2400;
        var output = new float[frames * channels];
        mixer.Render(output, frames, channels);
        var front = 0f;
        for (var i = 0; i < frames; i++)
        {
            front = Math.Max(front, Math.Abs(output[i * channels]));
            if (channels > 1) Assert.Equal(output[i * channels], output[i * channels + 1]);
            // Every other channel stays silent: on a DualSense those are its haptics (channels 3 and 4).
            for (var c = 2; c < channels; c++) Assert.Equal(0f, output[i * channels + c]);
        }
        Assert.True(front > 0.3f);
    }

    [Fact]
    public void The_volume_scales_the_mix_and_loud_tones_together_never_pass_1()
    {
        var full = new CueMixer(Rate);
        var half = new CueMixer(Rate) { Volume = 0.5f };
        full.Play(Steady(0.1f, 0.4f));
        half.Play(Steady(0.1f, 0.4f));
        var a = new float[4800 * 2];
        var b = new float[4800 * 2];
        full.Render(a, 4800, 2);
        half.Render(b, 4800, 2);
        Assert.Equal(a.Max(Math.Abs) / 2f, b.Max(Math.Abs), 3);

        var loud = new CueMixer(Rate);
        for (var i = 0; i < CueMixer.MaxTones; i++) loud.Play(Steady(0.1f, 1f));
        var c = new float[4800 * 2];
        loud.Render(c, 4800, 2);
        Assert.True(c.Max(Math.Abs) <= 1f);
        Assert.True(c.Max(Math.Abs) > 0.8f);
    }

    [Fact]
    public void Speech_goes_down_under_a_tone_and_back_up_after_it()
    {
        var mixer = new CueMixer(Rate);
        mixer.Say(Steady(1f, 0.5f, 700f));
        var block = 48;
        var output = new float[block * 2];
        for (var i = 0; i < 100; i++) mixer.Render(output, block, 2);
        Assert.Equal(1f, mixer.SpeechLevel);

        // A tone of 100 ms over it: the speech is down within the 20 ms ramp.
        mixer.Play(Steady(0.1f, 0.5f));
        for (var i = 0; i < 25; i++) mixer.Render(output, block, 2);
        Assert.Equal(CueMixer.Duck, mixer.SpeechLevel, 3);
        for (var i = 0; i < 75; i++) mixer.Render(output, block, 2);
        // The tone is over; 20 ms later the speech is back.
        for (var i = 0; i < 22; i++) mixer.Render(output, block, 2);
        Assert.Equal(1f, mixer.SpeechLevel, 3);
    }

    [Fact]
    public void A_tone_never_waits_for_the_speech()
    {
        var mixer = new CueMixer(Rate);
        mixer.Say(Steady(1f, 0.3f, 700f));
        var output = new float[1200 * 2];
        mixer.Render(output, 1200, 2);
        var alone = new CueMixer(Rate);
        alone.Say(Steady(1f, 0.3f, 700f));
        var reference = new float[1200 * 2];
        alone.Render(reference, 1200, 2);

        mixer.Play(Steady(0.05f, 0.5f, 1500f));
        alone.Play(Steady(0.05f, 0.5f, 1500f));
        mixer.Render(output, 1200, 2);
        // The tone is there in the very next block.
        var tone = CueSoundsTests.Power(Enumerable.Range(0, 1200).Select(i => output[i * 2]).ToArray(), 1500);
        Assert.True(tone > 1000, $"power {tone}");
    }

    [Fact]
    public void A_new_phrase_replaces_the_one_playing_and_playing_ends_with_the_last_voice()
    {
        var mixer = new CueMixer(Rate);
        mixer.Say(Steady(1f, 0.5f, 700f));
        var output = new float[2400 * 2];
        mixer.Render(output, 2400, 2);
        mixer.Say(Steady(0.05f, 0.5f, 1200f));
        // 10 ms later the first phrase is gone: only 1200 Hz is left.
        mixer.Render(output, 480, 2);
        mixer.Render(output, 960, 2);
        var x = Enumerable.Range(0, 960).Select(i => output[i * 2]).ToArray();
        Assert.True(CueSoundsTests.Power(x, 700) < CueSoundsTests.Power(x, 1200) / 100);
        Assert.True(mixer.Playing);
        for (var i = 0; i < 10; i++) mixer.Render(output, 2400, 2);
        Assert.False(mixer.Playing);

        mixer.Play(Steady(1f));
        mixer.Say(Steady(1f));
        mixer.Stop();
        Assert.False(mixer.Playing);
        mixer.Render(output, 2400, 2);
        Assert.All(output, v => Assert.Equal(0f, v));
    }

    [Fact]
    public void A_clip_with_samples_that_are_not_numbers_never_reaches_the_output_as_them()
    {
        // WavFile clears them when reading; a clip made another way is still guarded at the output.
        var clip = new CueClip(new[] { 0.5f, float.NaN, float.PositiveInfinity, -0.5f, float.NegativeInfinity, 0.25f }, Rate);
        var mixer = new CueMixer(Rate);
        mixer.Play(new ClipVoice(clip, 1f));
        var output = new float[64 * 2];
        mixer.Render(output, 64, 2);
        Assert.All(output, v => Assert.False(float.IsNaN(v) || float.IsInfinity(v)));
        Assert.Contains(output, v => v != 0f);
    }

    [Fact]
    public void A_recorded_clip_plays_at_another_rate_with_its_pitch()
    {
        // A 1 kHz clip at 22.05 kHz, played by a 48 kHz output.
        var clip = new CueClip(Enumerable.Range(0, 22050 / 5).Select(i => (float)(0.5 * Math.Sin(2 * Math.PI * 1000 * i / 22050.0))).ToArray(), 22050);
        var x = CueSoundsTests.Render(new ClipVoice(clip, 1f));
        Assert.InRange(CueSoundsTests.Dominant(x), 990, 1010);
        Assert.InRange(x.Length, 9500, 9700);
    }
}
