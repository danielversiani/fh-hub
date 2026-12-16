using System;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>
    /// Changes a sound's sample rate (ADR-0036, item 14: "a troca de taxa de amostragem"), once, when a sound is
    /// imported or a phrase is made: a windowed sinc (Blackman window, <see cref="Taps"/> taps on each side, the cut a
    /// little under the lower rate's limit), so a 44.1 kHz file plays at 48 kHz without a change of pitch and without
    /// the hiss of images. Always the same result for the same input.
    /// </summary>
    public static class Resampler
    {
        /// <summary>Taps on each side of the point, at the lower of the two rates.</summary>
        public const int Taps = 16;
        /// <summary>The cut, as a share of the lower rate's limit (half its rate).</summary>
        public const double Cutoff = 0.9;
        /// <summary>Points of the kernel's table per input sample (read in between, linearly).</summary>
        private const int TableSteps = 512;

        public static float[] Convert(float[] input, int fromRate, int toRate)
        {
            if (fromRate <= 0 || toRate <= 0) throw new ArgumentOutOfRangeException(nameof(fromRate));
            if (fromRate == toRate || input.Length == 0) return (float[])input.Clone();
            var length = (int)((long)input.Length * toRate / fromRate);
            var output = new float[length];
            var ratio = (double)toRate / fromRate;
            // In input samples: the cut (cycles per sample) and how far the kernel reaches.
            var scale = Math.Min(1.0, ratio);
            var fc = 0.5 * Cutoff * scale;
            var half = Taps / scale;
            var table = Table(fc, half);
            for (var j = 0; j < length; j++)
            {
                var x = j / ratio;
                var from = (int)Math.Ceiling(x - half);
                var to = (int)Math.Floor(x + half);
                double sum = 0, weights = 0;
                for (var n = Math.Max(0, from); n <= to && n < input.Length; n++)
                {
                    var w = Lookup(table, n - x + half);
                    sum += input[n] * w;
                    weights += w;
                }
                // Normalised by the weights it had: the level stays the same, at the ends too.
                output[j] = weights > 1e-9 ? (float)(sum / weights) : 0f;
            }
            return output;
        }

        /// <summary>The kernel from −half to half, <see cref="TableSteps"/> points per input sample.</summary>
        private static double[] Table(double fc, double half)
        {
            var count = (int)Math.Ceiling(2 * half * TableSteps) + 2;
            var table = new double[count];
            for (var i = 0; i < count; i++) table[i] = Kernel(i / (double)TableSteps - half, fc, half);
            return table;
        }

        private static double Lookup(double[] table, double at)
        {
            var p = at * TableSteps;
            if (p <= 0) return table[0];
            var i = (int)p;
            if (i >= table.Length - 1) return table[table.Length - 1];
            var f = p - i;
            return table[i] + (table[i + 1] - table[i]) * f;
        }

        private static double Kernel(double d, double fc, double half)
        {
            var a = Math.Abs(d);
            if (a >= half) return 0;
            var sinc = a < 1e-12 ? 2 * fc : Math.Sin(2 * Math.PI * fc * d) / (Math.PI * d);
            // Blackman over [−half, half].
            var u = (d + half) / (2 * half);
            var window = 0.42 - 0.5 * Math.Cos(2 * Math.PI * u) + 0.08 * Math.Cos(4 * Math.PI * u);
            return sinc * window;
        }
    }
}
