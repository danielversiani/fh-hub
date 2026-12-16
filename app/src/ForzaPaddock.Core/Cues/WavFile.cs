using System;
using System.IO;
using System.Text;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>Why a file could not be used as a sound.</summary>
    public enum WavProblem
    {
        None,
        /// <summary>Not a WAV file at all (no RIFF/WAVE header).</summary>
        NotWav,
        /// <summary>A WAV with compressed sound inside (ADPCM, MP3 in WAV…): only plain samples are read.</summary>
        Compressed,
        /// <summary>A WAV whose header or format makes no sense.</summary>
        Damaged,
        /// <summary>A WAV with no sound in it.</summary>
        Empty,
        /// <summary>Bigger than <see cref="WavFile.MaxBytes"/>.</summary>
        TooBig,
    }

    /// <summary>
    /// Reads and writes WAV files for the training cues (ADR-0036, item 6: "WAV na primeira etapa"): the player's own
    /// sound and the Windows voice's phrases come in, the app's copies go out as 16-bit mono. Everything a player is
    /// likely to have is read: PCM of 8, 16, 24 or 32 bits, floats of 32 or 64 bits, the "extensible" header, 1 to 8
    /// channels (mixed down to one), 8 to 192 kHz, chunks in any order and a data size larger than the file. The file is
    /// data from outside: nothing in it is trusted.
    /// </summary>
    public static class WavFile
    {
        /// <summary>A WAV bigger than this is refused (about 4 minutes of CD-quality stereo).</summary>
        public const long MaxBytes = 50L * 1024 * 1024;

        private const int FormatPcm = 1;
        private const int FormatFloat = 3;
        private const int FormatExtensible = 0xFFFE;
        /// <summary>A float sample is kept within this, before the clip is brought down to full scale (no overflow on the way).</summary>
        private const double FloatLimit = 1e6;

        public static CueClip? Read(byte[] bytes, out WavProblem problem)
        {
            problem = WavProblem.None;
            if (bytes.LongLength > MaxBytes)
            {
                problem = WavProblem.TooBig;
                return null;
            }
            if (bytes.Length < 12 || Tag(bytes, 0) != "RIFF" || Tag(bytes, 8) != "WAVE")
            {
                problem = WavProblem.NotWav;
                return null;
            }
            int format = 0, channels = 0, rate = 0, bits = 0;
            var hasFormat = false;
            int dataAt = -1, dataLength = 0;
            var pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                var id = Tag(bytes, pos);
                var size = BitConverter.ToUInt32(bytes, pos + 4);
                var body = pos + 8;
                // A size past the end (a file cut short, or a stream that never wrote it): what is there.
                var length = (int)Math.Min(size, (uint)(bytes.Length - body));
                if (id == "fmt ")
                {
                    if (length < 16)
                    {
                        problem = WavProblem.Damaged;
                        return null;
                    }
                    format = BitConverter.ToUInt16(bytes, body);
                    channels = BitConverter.ToUInt16(bytes, body + 2);
                    rate = BitConverter.ToInt32(bytes, body + 4);
                    bits = BitConverter.ToUInt16(bytes, body + 14);
                    if (format == FormatExtensible)
                    {
                        // The real format is the first two bytes of the sub-format's GUID.
                        if (length < 40)
                        {
                            problem = WavProblem.Damaged;
                            return null;
                        }
                        format = BitConverter.ToUInt16(bytes, body + 24);
                    }
                    hasFormat = true;
                }
                else if (id == "data" && dataAt < 0)
                {
                    dataAt = body;
                    dataLength = length;
                }
                // Chunks are padded to an even size.
                var next = (long)body + size + (size % 2);
                if (next > bytes.Length) break;
                pos = (int)next;
            }
            if (!hasFormat)
            {
                problem = WavProblem.Damaged;
                return null;
            }
            if (format != FormatPcm && format != FormatFloat)
            {
                problem = WavProblem.Compressed;
                return null;
            }
            var bitsOk = format == FormatPcm ? bits == 8 || bits == 16 || bits == 24 || bits == 32 : bits == 32 || bits == 64;
            if (channels < 1 || channels > 8 || rate < 8000 || rate > 192000 || !bitsOk)
            {
                problem = WavProblem.Damaged;
                return null;
            }
            var width = bits / 8;
            var frame = width * channels;
            var frames = dataAt < 0 ? 0 : dataLength / frame;
            if (frames == 0)
            {
                problem = WavProblem.Empty;
                return null;
            }
            var samples = new float[frames];
            var peak = 0f;
            for (var i = 0; i < frames; i++)
            {
                var sum = 0.0;
                for (var c = 0; c < channels; c++) sum += Value(bytes, dataAt + i * frame + c * width, format, bits);
                var v = (float)(sum / channels);
                samples[i] = v;
                peak = Math.Max(peak, Math.Abs(v));
            }
            // A float file may go past full scale (allowed in a float WAV): brought down to it as a whole, so the
            // output's soft limiter never distorts it. Whole numbers never go past it.
            if (peak > 1f)
                for (var i = 0; i < frames; i++) samples[i] /= peak;
            return new CueClip(samples, rate);
        }

        private static double Value(byte[] b, int at, int format, int bits)
        {
            if (format == FormatFloat)
            {
                var v = bits == 64 ? BitConverter.ToDouble(b, at) : BitConverter.ToSingle(b, at);
                // Not a number, or endless: silence (one would make the whole clip silent to the trim, or reach the
                // output as noise). The rest within a bound that cannot overflow on the way.
                if (double.IsNaN(v) || double.IsInfinity(v)) return 0.0;
                return Math.Max(-FloatLimit, Math.Min(FloatLimit, v));
            }
            switch (bits)
            {
                case 8: return (b[at] - 128) / 128.0;
                case 16: return BitConverter.ToInt16(b, at) / 32768.0;
                case 24: return ((b[at] | (b[at + 1] << 8) | (b[at + 2] << 16)) << 8 >> 8) / 8388608.0;
                default: return BitConverter.ToInt32(b, at) / 2147483648.0;
            }
        }

        /// <summary>A clip as a 16-bit mono WAV file.</summary>
        public static byte[] Write(CueClip clip)
        {
            var samples = clip.Samples;
            using (var stream = new MemoryStream(44 + samples.Length * 2))
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + samples.Length * 2);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)FormatPcm);
                w.Write((short)1);
                w.Write(clip.Rate);
                w.Write(clip.Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(samples.Length * 2);
                foreach (var s in samples)
                {
                    var v = Math.Round(s * 32768.0);
                    w.Write((short)Math.Max(-32768, Math.Min(32767, v)));
                }
                w.Flush();
                return stream.ToArray();
            }
        }

        private static string Tag(byte[] b, int at) => at + 4 <= b.Length ? Encoding.ASCII.GetString(b, at, 4) : "";
    }
}
