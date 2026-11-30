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
