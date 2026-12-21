// Makes the photo DualSense's pictures (app/src/ForzaPaddock.App/Pad/Art/) from the owner's HTML overlay
// ("PS5 Overlay Standalone v9.html"): his controller photo and the six sprites of its moving parts, all his own
// images. The sprites are copied byte for byte. The photo (a 2.3 MB PNG) becomes a JPEG for its colours plus a
// grey PNG for its alpha, joined again when the app loads them; nothing in the picture changes.
// Compiled by convert.ps1 with the C# compiler of Windows PowerShell 5.1 (C# 5: no newer syntax here).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

public static class PadArtConvert
{
    // The overlay's assets by id (its template puts them next to data-cal="l2", "r2", "l1", "r1" and the stick halos).
    private static readonly string[][] Assets =
    {
        new[] { "975d0255-e198-46b5-befb-29f55af77140", "body" },
        new[] { "f126c58b-d33b-4f67-a854-e10ae70037d3", "l2" },
        new[] { "637ceb4a-aaed-4707-a062-04c4a9b46049", "r2" },
        new[] { "e6ecdcb9-5ba2-45bb-824a-c70b74eccd63", "l1" },
        new[] { "9b00d7a8-da87-4904-b7a8-b96b01c206b4", "r1" },
        new[] { "059d3fc3-0ed3-45fb-b01d-0a9393c3bca2", "stick-left" },
        new[] { "969c3b6b-dce1-4e6d-ab15-1c6b852c3c62", "stick-right" },
    };

    /// <summary>How far (px) the colours at the photo's edges are carried into its see-through parts, so the JPEG's blocks do not bleed dark into them.</summary>
    private const int Bleed = 32;

    public static string Run(string htmlPath, string outFolder, int quality)
    {
        var report = new StringBuilder();
        var html = File.ReadAllText(htmlPath, Encoding.UTF8);
        Directory.CreateDirectory(outFolder);
        long total = 0;
        foreach (var asset in Assets)
        {
            var bytes = Extract(html, asset[0]);
            if (asset[1] != "body")
            {
                var path = Path.Combine(outFolder, asset[1] + ".png");
                File.WriteAllBytes(path, bytes);
                total += bytes.Length;
                using (var picture = new Bitmap(new MemoryStream(bytes)))
                    report.AppendLine(string.Format("{0}.png  {1}x{2}  {3:N0} bytes (copied)", asset[1], picture.Width, picture.Height, bytes.Length));
                continue;
            }
            using (var photo = new Bitmap(new MemoryStream(bytes)))
                total += Body(photo, outFolder, quality, bytes.Length, report);
        }
        report.AppendLine(string.Format("total  {0:N0} bytes", total));
        return report.ToString();
    }

    /// <summary>One asset of the bundle's manifest: "id":{"mime":…,"compressed":…,"data":"base64"}.</summary>
    private static byte[] Extract(string html, string id)
    {
        var m = Regex.Match(html, "\"" + Regex.Escape(id) + "\"\\s*:\\s*\\{\\s*\"mime\"\\s*:\\s*\"([^\"]*)\"\\s*,\\s*\"compressed\"\\s*:\\s*(true|false)\\s*,\\s*\"data\"\\s*:\\s*\"([^\"]*)\"");
        if (!m.Success) throw new InvalidDataException("Asset " + id + " not found: is this the v9 overlay?");
        var bytes = Convert.FromBase64String(m.Groups[3].Value);
        if (m.Groups[2].Value == "true")
            using (var unzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                unzip.CopyTo(plain);
                bytes = plain.ToArray();
            }
        if (bytes.Length < 8 || bytes[0] != 0x89 || bytes[1] != (byte)'P') throw new InvalidDataException("Asset " + id + " is not a PNG.");
        return bytes;
    }

    /// <summary>The photo as body.jpg (colours) and body-alpha.png (alpha, 256 greys); checked against the original.</summary>
    private static long Body(Bitmap photo, string outFolder, int quality, int originalBytes, StringBuilder report)
    {
        int w = photo.Width, h = photo.Height;
        var argb = Pixels(photo);
        var alpha = new byte[w * h];
        for (var i = 0; i < w * h; i++) alpha[i] = argb[i * 4 + 3];

        // Colours: the photo's where it shows; past its edges the nearest edge colour (up to Bleed px), then flat grey.
        var rgb = new byte[w * h * 3];
        var reach = new int[w * h];
        var queue = new Queue<int>();
        for (var i = 0; i < w * h; i++)
        {
            if (alpha[i] > 0)
            {
                rgb[i * 3] = argb[i * 4];
                rgb[i * 3 + 1] = argb[i * 4 + 1];
                rgb[i * 3 + 2] = argb[i * 4 + 2];
                queue.Enqueue(i);
            }
            else
            {
                reach[i] = -1;
                rgb[i * 3] = rgb[i * 3 + 1] = rgb[i * 3 + 2] = 128;
            }
        }
        var dx = new[] { 1, -1, 0, 0 };
        var dy = new[] { 0, 0, 1, -1 };
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            if (reach[i] >= Bleed) continue;
            int x = i % w, y = i / w;
            for (var k = 0; k < 4; k++)
            {
                int nx = x + dx[k], ny = y + dy[k];
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                var j = ny * w + nx;
                if (reach[j] != -1) continue;
                reach[j] = reach[i] + 1;
                rgb[j * 3] = rgb[i * 3];
                rgb[j * 3 + 1] = rgb[i * 3 + 1];
                rgb[j * 3 + 2] = rgb[i * 3 + 2];
                queue.Enqueue(j);
            }
        }

        var jpegPath = Path.Combine(outFolder, "body.jpg");
        using (var colours = new Bitmap(w, h, PixelFormat.Format24bppRgb))
        {
            var data = colours.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var row = new byte[data.Stride];
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    // GDI+ keeps 24-bit pixels as B, G, R.
                    row[x * 3] = rgb[i * 3 + 2];
                    row[x * 3 + 1] = rgb[i * 3 + 1];
                    row[x * 3 + 2] = rgb[i * 3];
                }
                Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, data.Stride);
            }
            colours.UnlockBits(data);
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (var parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                colours.Save(jpegPath, codec, parameters);
            }
        }

        var maskPath = Path.Combine(outFolder, "body-alpha.png");
        using (var mask = new Bitmap(w, h, PixelFormat.Format8bppIndexed))
        {
            var palette = mask.Palette;
            for (var i = 0; i < 256; i++) palette.Entries[i] = Color.FromArgb(i, i, i);
            mask.Palette = palette;
            var data = mask.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            for (var y = 0; y < h; y++) Marshal.Copy(alpha, y * w, data.Scan0 + y * data.Stride, w);
            mask.UnlockBits(data);
            mask.Save(maskPath, ImageFormat.Png);
        }

        // The check: the two files joined as the app joins them, against the photo, where it shows.
        double squares = 0, weight = 0;
        var worst = 0;
        using (var jpeg = new Bitmap(jpegPath))
        using (var grey = new Bitmap(maskPath))
        {
            var back = Pixels(jpeg);
            var a = Pixels(grey);
            for (var i = 0; i < w * h; i++)
            {
                if (a[i * 4] != alpha[i]) throw new InvalidDataException("The alpha did not come back the same.");
                if (alpha[i] == 0) continue;
                for (var c = 0; c < 3; c++)
                {
                    var e = (back[i * 4 + c] - argb[i * 4 + c]) * alpha[i] / 255.0;
                    squares += e * e;
                    worst = Math.Max(worst, (int)Math.Abs(Math.Round(e)));
                }
                weight += 3;
            }
        }
        var psnr = 10 * Math.Log10(255.0 * 255.0 / (squares / Math.Max(1, weight)));
        long jpegBytes = new FileInfo(jpegPath).Length, maskBytes = new FileInfo(maskPath).Length;
        report.AppendLine(string.Format("body.jpg  {0}x{1}  {2:N0} bytes (quality {3}); body-alpha.png  {4:N0} bytes; the photo's PNG was {5:N0} bytes",
                                        w, h, jpegBytes, quality, maskBytes, originalBytes));
        report.AppendLine(string.Format("  against the photo where it shows: PSNR {0:F1} dB, largest error {1} of 255, alpha identical", psnr, worst));
        return jpegBytes + maskBytes;
    }

    /// <summary>A picture's pixels as R, G, B, A bytes (not premultiplied).</summary>
    private static byte[] Pixels(Bitmap picture)
    {
        int w = picture.Width, h = picture.Height;
        var data = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var bgra = new byte[w * h * 4];
        for (var y = 0; y < h; y++) Marshal.Copy(data.Scan0 + y * data.Stride, bgra, y * w * 4, w * 4);
        picture.UnlockBits(data);
        for (var i = 0; i < bgra.Length; i += 4)
        {
            var b = bgra[i];
            bgra[i] = bgra[i + 2];
            bgra[i + 2] = b;
        }
        return bgra;
    }
}
