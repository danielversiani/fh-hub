using System.Text;
using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.Core.Tests;

public class WavFileTests
{
    /// <summary>A WAV file built by hand: <paramref name="data"/> as is, with the given header.</summary>
    private static byte[] Wav(int format, int channels, int rate, int bits, byte[] data, bool extensible = false, byte[]? before = null, int? dataSize = null)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(0);
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        if (before != null) w.Write(before);
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(extensible ? 40 : 16);
        w.Write((short)(extensible ? 0xFFFE : format));
        w.Write((short)channels);
        w.Write(rate);
        w.Write(rate * channels * bits / 8);
        w.Write((short)(channels * bits / 8));
        w.Write((short)bits);
        if (extensible)
        {
            w.Write((short)22);
            w.Write((short)bits);
            w.Write(0);
            w.Write((short)format);
            w.Write(new byte[14]);
        }
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(dataSize ?? data.Length);
        w.Write(data);
        w.Flush();
        var bytes = stream.ToArray();
        BitConverter.GetBytes(bytes.Length - 8).CopyTo(bytes, 4);
        return bytes;
    }

    private static byte[] Shorts(params short[] values) => values.SelectMany(BitConverter.GetBytes).ToArray();

    [Fact]
    public void Plain_16_bit_mono_reads_back_and_a_written_clip_comes_back_within_one_step()
    {
        var clip = WavFile.Read(Wav(1, 1, 44100, 16, Shorts(0, 16384, -16384, 32767, -32768)), out var problem);
        Assert.Equal(WavProblem.None, problem);
        Assert.Equal(44100, clip!.Rate);
        Assert.Equal(new[] { 0f, 0.5f, -0.5f, 32767f / 32768f, -1f }, clip.Samples);

        var made = new CueClip(Enumerable.Range(0, 1000).Select(i => (float)Math.Sin(i * 0.05) * 0.9f).ToArray(), 48000);
        var back = WavFile.Read(WavFile.Write(made), out problem);
        Assert.Equal(WavProblem.None, problem);
        Assert.Equal(48000, back!.Rate);
        for (var i = 0; i < made.Samples.Length; i++) Assert.True(Math.Abs(made.Samples[i] - back.Samples[i]) <= 1f / 32768f);
        // Out of range values are clamped, never wrapped.
        var loud = WavFile.Read(WavFile.Write(new CueClip(new[] { 1.5f, -1.5f }, 48000)), out _);
        Assert.Equal(new[] { 32767f / 32768f, -1f }, loud!.Samples);
    }

    [Fact]
    public void Every_common_sample_kind_reads_and_stereo_is_mixed_to_one()
    {
        // 8-bit is unsigned.
        Assert.Equal(new[] { -1f, 0f, 0.5f }, WavFile.Read(Wav(1, 1, 8000, 8, new byte[] { 0, 128, 192 }), out _)!.Samples);
        // 24-bit, negative too.
        var s24 = WavFile.Read(Wav(1, 1, 48000, 24, new byte[] { 0, 0, 0x40, 0, 0, 0xC0 }), out _)!.Samples;
        Assert.Equal(new[] { 0.5f, -0.5f }, s24);
        // 32-bit integers.
        Assert.Equal(new[] { 0.5f }, WavFile.Read(Wav(1, 1, 48000, 32, BitConverter.GetBytes(1 << 30)), out _)!.Samples);
        // Floats of 32 and 64 bits.
        Assert.Equal(new[] { 0.25f }, WavFile.Read(Wav(3, 1, 48000, 32, BitConverter.GetBytes(0.25f)), out _)!.Samples);
        Assert.Equal(new[] { -0.75f }, WavFile.Read(Wav(3, 1, 96000, 64, BitConverter.GetBytes(-0.75)), out _)!.Samples);
        // The extensible header, with floats inside.
        Assert.Equal(new[] { 0.25f }, WavFile.Read(Wav(3, 1, 48000, 32, BitConverter.GetBytes(0.25f), extensible: true), out _)!.Samples);
        // Stereo: the average of the two.
        Assert.Equal(new[] { 0.25f, 0f }, WavFile.Read(Wav(1, 2, 48000, 16, Shorts(16384, 0, 16384, -16384)), out _)!.Samples);
    }

    [Fact]
    public void Floats_that_are_not_numbers_are_silence_and_past_full_scale_the_clip_comes_down_to_it()
    {
        var values = new[] { 0.5f, float.NaN, float.PositiveInfinity, 2f, -4f, 0.25f, float.NegativeInfinity, float.MaxValue };
        var data = values.SelectMany(BitConverter.GetBytes).ToArray();
        var clip = WavFile.Read(Wav(3, 1, 44100, 32, data), out var problem);
        Assert.Equal(WavProblem.None, problem);
        Assert.All(clip!.Samples, s => Assert.False(float.IsNaN(s) || float.IsInfinity(s)));
        Assert.Equal(1f, clip.Peak, 5);
        // The biggest finite value is bounded first (1e6), and the clip scaled as a whole by it.
        var expected = new[] { 0.5e-6f, 0f, 0f, 2e-6f, -4e-6f, 0.25e-6f, 0f, 1f };
        Assert.Equal(expected.Length, clip.Samples.Length);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], clip.Samples[i], 9);
        // Without that one: −4 is the peak, and the shape stays.
        clip = WavFile.Read(Wav(3, 1, 44100, 64, values.Take(7).SelectMany(v => BitConverter.GetBytes((double)v)).ToArray()), out problem);
        Assert.Equal(WavProblem.None, problem);
        expected = new[] { 0.125f, 0f, 0f, 0.5f, -1f, 0.0625f, 0f };
        Assert.Equal(expected.Length, clip!.Samples.Length);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], clip.Samples[i], 6);
        // A single bad sample no longer hides the sound from the trim, and the resampler gets only numbers.
        Assert.NotEmpty(clip.TrimLeadingSilence().TrimTrailingSilence().Samples);
        Assert.All(clip.Canonical().Samples, s => Assert.False(float.IsNaN(s) || float.IsInfinity(s)));
    }

    [Fact]
    public void Other_chunks_first_odd_sizes_and_a_data_size_past_the_end_are_read()
    {
        // A LIST chunk of odd size (padded) before the format.
        var list = Encoding.ASCII.GetBytes("LIST").Concat(BitConverter.GetBytes(3)).Concat(new byte[] { 1, 2, 3, 0 }).ToArray();
        var clip = WavFile.Read(Wav(1, 1, 48000, 16, Shorts(16384), before: list), out var problem);
        Assert.Equal(WavProblem.None, problem);
        Assert.Equal(new[] { 0.5f }, clip!.Samples);
        // A stream that never wrote its size: what is there is read.
        clip = WavFile.Read(Wav(1, 1, 48000, 16, Shorts(16384, 8192), dataSize: int.MaxValue), out problem);
        Assert.Equal(WavProblem.None, problem);
        Assert.Equal(2, clip!.Samples.Length);
    }

    [Fact]
    public void Files_it_cannot_use_say_why()
    {
        WavFile.Read(Encoding.ASCII.GetBytes("ID3 this is an mp3 file"), out var p);
        Assert.Equal(WavProblem.NotWav, p);
        WavFile.Read(Wav(2, 1, 48000, 4, new byte[] { 1, 2, 3, 4 }), out p);
        Assert.Equal(WavProblem.Compressed, p);
        WavFile.Read(Wav(85, 1, 48000, 16, new byte[] { 1, 2, 3, 4 }, extensible: true), out p);
        Assert.Equal(WavProblem.Compressed, p);
        WavFile.Read(Wav(1, 0, 48000, 16, new byte[] { 1, 2 }), out p);
        Assert.Equal(WavProblem.Damaged, p);
        WavFile.Read(Wav(1, 1, 1000, 16, new byte[] { 1, 2 }), out p);
        Assert.Equal(WavProblem.Damaged, p);
        WavFile.Read(Wav(1, 1, 48000, 12, new byte[] { 1, 2 }), out p);
        Assert.Equal(WavProblem.Damaged, p);
        WavFile.Read(Wav(1, 1, 48000, 16, new byte[0]), out p);
        Assert.Equal(WavProblem.Empty, p);
        WavFile.Read(Wav(1, 1, 48000, 16, Shorts(1)).Take(30).ToArray(), out p);
        Assert.Equal(WavProblem.Damaged, p);
        WavFile.Read(new byte[WavFile.MaxBytes + 1], out p);
        Assert.Equal(WavProblem.TooBig, p);
    }

    [Fact]
    public void The_silence_at_the_start_is_cut_with_2_ms_kept()
    {
        var samples = new float[48000];
        for (var i = 24000; i < 30000; i++) samples[i] = 0.5f * (float)Math.Sin(i * 0.1);
        var clip = new CueClip(samples, 48000);
        var trimmed = clip.TrimLeadingSilence();
        var first = Array.FindIndex(trimmed.Samples, s => Math.Abs(s) >= 0.025f);
        Assert.InRange(first, 90, 100);
        var both = trimmed.TrimTrailingSilence();
        Assert.InRange(both.Seconds, 0.125f, 0.137f);
        Assert.Empty(new CueClip(new float[4800], 48000).TrimLeadingSilence().Samples);

        // Scaled to a peak; a silent clip stays as it is.
        var normal = new CueClip(new[] { 0.1f, -0.25f, 0.2f }, 48000).Normalise(0.9f);
        Assert.Equal(0.9f, normal.Peak, 5);
        Assert.Equal(0.36f, normal.Samples[0], 5);
        Assert.Equal(0f, new CueClip(new float[10], 48000).Normalise(0.9f).Peak);

        // Cut to 0.1 s, fading to silence.
        var cut = new CueClip(Enumerable.Repeat(0.5f, 48000).ToArray(), 48000).Cut(0.1f);
        Assert.Equal(4800, cut.Samples.Length);
        Assert.Equal(0f, cut.Samples[^1]);
        Assert.Equal(0.5f, cut.Samples[100]);
    }
}
