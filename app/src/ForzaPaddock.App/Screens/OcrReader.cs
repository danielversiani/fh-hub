using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.WindowsRuntime;
using ForzaPaddock.Core.Screens;
using OcrLine = ForzaPaddock.Core.Screens.OcrLine;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// The OCR that comes with Windows 10 and 11 (ADR-0025, item 4), in the languages the player has
    /// installed. Pictures are only read in memory: nothing is saved or sent.
    /// </summary>
    internal sealed class OcrReader
    {
        private readonly OcrEngine? _engine;

        public OcrReader()
        {
            _engine = OcrEngine.TryCreateFromUserProfileLanguages()
                ?? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
        }

        public bool Available => _engine != null;

        public string Language => _engine?.RecognizerLanguage.LanguageTag ?? "";

        /// <summary>Reads a picture given as BGRA pixels (blocking: call it off the UI thread).</summary>
        public List<OcrLine> Read(byte[] bgra, int width, int height)
        {
            var lines = new List<OcrLine>();
            if (_engine == null) return lines;
            using (var bitmap = SoftwareBitmap.CreateCopyFromBuffer(bgra.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied))
            {
                var result = _engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
                foreach (var line in result.Lines)
                {
                    double x1 = double.MaxValue, y1 = double.MaxValue, x2 = 0, y2 = 0;
                    foreach (var word in line.Words)
                    {
                        var b = word.BoundingRect;
                        x1 = Math.Min(x1, b.X);
                        y1 = Math.Min(y1, b.Y);
                        x2 = Math.Max(x2, b.X + b.Width);
                        y2 = Math.Max(y2, b.Y + b.Height);
                    }
                    if (line.Words.Count > 0)
                        lines.Add(new OcrLine(line.Text, new Box((float)x1, (float)y1, (float)(x2 - x1), (float)(y2 - y1))));
                }
            }
            return lines;
        }

        /// <summary>
        /// Reads one part of a picture on its own, made larger first: a short word on a card ("M2") that
        /// the OCR drops from the whole screen is read when it is bigger and alone (2026-12-08).
        /// </summary>
        public List<OcrLine> ReadPart(byte[] bgra, int width, int height, int stride, Box part, float larger = 2f)
        {
            var x0 = Math.Max(0, (int)part.X);
            var y0 = Math.Max(0, (int)part.Y);
            var w = Math.Min(width, (int)Math.Ceiling(part.Right)) - x0;
            var h = Math.Min(height, (int)Math.Ceiling(part.Bottom)) - y0;
            if (_engine == null || w < 8 || h < 8) return new List<OcrLine>();
            // The OCR takes pictures up to a size (2,600 pixels across on Windows 11).
            var most = (float)OcrEngine.MaxImageDimension;
            var k = Math.Max(1f, Math.Min(larger, Math.Min(most / w, most / h)));
            var bw = Math.Max(1, (int)(w * k));
            var bh = Math.Max(1, (int)(h * k));
            using (var source = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var big = new System.Drawing.Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var data = source.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    for (var y = 0; y < h; y++)
                        System.Runtime.InteropServices.Marshal.Copy(bgra, (y0 + y) * stride + x0 * 4, data.Scan0 + y * data.Stride, w * 4);
                }
                finally
                {
                    source.UnlockBits(data);
                }
                using (var g = System.Drawing.Graphics.FromImage(big))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(source, new System.Drawing.Rectangle(0, 0, bw, bh));
                }
                var bigData = big.LockBits(new System.Drawing.Rectangle(0, 0, bw, bh), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var bytes = new byte[bw * bh * 4];
                try
                {
                    for (var y = 0; y < bh; y++)
                        System.Runtime.InteropServices.Marshal.Copy(bigData.Scan0 + y * bigData.Stride, bytes, y * bw * 4, bw * 4);
                }
                finally
                {
                    big.UnlockBits(bigData);
                }
                for (var i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
                return Read(bytes, bw, bh);
            }
        }

        /// <summary>Reads an image file into BGRA pixels with Windows' decoders (PNG, JPEG, WebP…), for --ocr.</summary>
        public static byte[] LoadImage(string path, out int width, out int height)
        {
            var file = Windows.Storage.StorageFile.GetFileFromPathAsync(System.IO.Path.GetFullPath(path)).AsTask().GetAwaiter().GetResult();
            using (var stream = file.OpenAsync(Windows.Storage.FileAccessMode.Read).AsTask().GetAwaiter().GetResult())
            {
                var decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
                using (var bitmap = decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask().GetAwaiter().GetResult())
                {
                    width = bitmap.PixelWidth;
                    height = bitmap.PixelHeight;
                    var bytes = new byte[width * height * 4];
                    bitmap.CopyToBuffer(bytes.AsBuffer());
                    return bytes;
                }
            }
        }
    }
}
