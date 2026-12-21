// Makes the photo Xbox looks' pictures (app/src/ForzaPaddock.App/Pad/Art/xbox-*.jpg and xbox-*-alpha.png) from two
// product photos of the Xbox Elite Series 2 (the owner's choice, 2026-12-15: "só usa, eu arco com os riscos"; sources in
// app/THIRD_PARTY_NOTICES.md): the black one on a white background and the white Core on a dark grey one. Each controller
// is cut out of its background, cropped and saved as a JPEG for its colours plus a grey PNG for its alpha, like the photo
// DualSense (convert.ps1). Compiled by xbox.ps1 with the C# compiler of Windows PowerShell 5.1 (C# 5: no newer syntax).
//
// The cut, for each photo:
// 1. the background: a flood fill from the photo's edges through pixels close to its colour (the border's, which is flat
//    in both). On the dark grey one the grips are almost as dark, but the background is neutral grey and the grips a
//    little blue: a pixel only counts as background when it is also neutral;
// 2. the controller: the largest piece left, closed by one pixel (no notches from a stray background-like pixel);
// 3. the soft edge: where the controller and the background differ enough in brightness, the edge pixel's alpha is how
//    far its colour sits between the background's and the controller's nearby colour (3 px inside), and its colour is
//    that nearby colour (no background fringe); elsewhere (the black grips on the dark grey) the mask blurred 3 x 3;
// 4. the crop: the controller and a few pixels round it; the black one is scaled down (premultiplied, high-quality
//    bicubic) to -BlackWidth pixels wide;
// 5. the files: past the controller's edge its edge colours are carried outward (so the JPEG's blocks do not bleed dark
//    or white into it), then the JPEG and the alpha PNG; with -Preview, the result over grey, white and near-black.
// The same photos and options give the same files.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

public static class XboxArtConvert
{
    /// <summary>How far (px) the colours at the controller's edges are carried into its see-through parts.</summary>
    private const int Bleed = 32;

    /// <summary>The margin (px, before scaling) kept round the controller.</summary>
    private const int Margin = 6;

    public static string Run(string blackPath, string whitePath, string outFolder, int quality, int blackWidth, string previewFolder)
    {
        var report = new StringBuilder();
        Directory.CreateDirectory(outFolder);
        long total = 0;
        // The black Elite on pure white: anything brighter than 231 in every channel and joined to the edge is background.
        total += Cut("xbox-black", blackPath, outFolder, quality, blackWidth, 24, false, previewFolder, report);
        // The white Core on a flat neutral grey: within 4 of it and neutral (its black grips are a little blue).
        total += Cut("xbox-white", whitePath, outFolder, quality, 0, 4, true, previewFolder, report);
        report.AppendLine(string.Format("total  {0:N0} bytes", total));
        return report.ToString();
    }

    private static long Cut(string name, string path, string outFolder, int quality, int width, int tolerance, bool neutral, string previewFolder, StringBuilder report)
    {
        int w, h;
        byte[] rgba;
        using (var photo = new Bitmap(path))
        {
            w = photo.Width;
            h = photo.Height;
            rgba = Pixels(photo);
        }
        int br, bg, bb;
        BorderColour(rgba, w, h, out br, out bg, out bb);

        // 1. The background, flooded from the edges.
        var back = new bool[w * h];
        var queue = new Queue<int>();
        for (var x = 0; x < w; x++)
        {
            Seed(rgba, w, x, 0, br, bg, bb, tolerance, neutral, back, queue);
            Seed(rgba, w, x, h - 1, br, bg, bb, tolerance, neutral, back, queue);
        }
        for (var y = 0; y < h; y++)
        {
            Seed(rgba, w, 0, y, br, bg, bb, tolerance, neutral, back, queue);
            Seed(rgba, w, w - 1, y, br, bg, bb, tolerance, neutral, back, queue);
        }
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            int x = i % w, y = i / w;
            if (x > 0) Seed(rgba, w, x - 1, y, br, bg, bb, tolerance, neutral, back, queue);
            if (x < w - 1) Seed(rgba, w, x + 1, y, br, bg, bb, tolerance, neutral, back, queue);
            if (y > 0) Seed(rgba, w, x, y - 1, br, bg, bb, tolerance, neutral, back, queue);
            if (y < h - 1) Seed(rgba, w, x, y + 1, br, bg, bb, tolerance, neutral, back, queue);
        }

        // 2. The controller: the largest piece, closed by a pixel.
        var fore = Largest(back, w, h);
        fore = Erode(Dilate(fore, w, h), w, h);

        // 3. The soft edge.
        var depth = Depth(fore, w, h, 4);
        var inside = Inside(rgba, depth, w, h, 3);
        var blurred = Blur(fore, w, h);
        var alpha = new float[w * h];
        var colours = new byte[w * h * 3];
        var lb = Luma(br, bg, bb);
        int matted = 0, soft = 0;
        for (var i = 0; i < w * h; i++)
        {
            colours[i * 3] = rgba[i * 4];
            colours[i * 3 + 1] = rgba[i * 4 + 1];
            colours[i * 3 + 2] = rgba[i * 4 + 2];
            if (depth[i] >= 3) { alpha[i] = 1f; continue; }
            // Edge pixels: inside the mask near its border, or just outside it.
            var near = fore[i] || Touches(fore, w, h, i);
            if (!near || inside[i] < 0) { alpha[i] = 0f; continue; }
            var f = inside[i];
            int fr = rgba[f * 4], fg = rgba[f * 4 + 1], fb = rgba[f * 4 + 2];
            var lf = Luma(fr, fg, fb);
            var lc = Luma(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2]);
            float a;
            if (Math.Abs(lf - lb) >= 60f)
            {
                a = (lc - lb) / (lf - lb);
                matted++;
            }
            else
            {
                a = blurred[i];
                soft++;
            }
            a = Math.Max(0f, Math.Min(1f, a));
            // A pixel left out of the mask keeps at most the blurred mask's share (no stray specks round it).
            if (!fore[i]) a = Math.Min(a, blurred[i]);
            alpha[i] = a;
            colours[i * 3] = (byte)fr;
            colours[i * 3 + 1] = (byte)fg;
            colours[i * 3 + 2] = (byte)fb;
        }

        // 4. The crop and the scale.
        int left = w, top = h, right = -1, bottom = -1;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (alpha[y * w + x] > 0f)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
        left = Math.Max(0, left - Margin);
        top = Math.Max(0, top - Margin);
        right = Math.Min(w - 1, right + Margin);
        bottom = Math.Min(h - 1, bottom + Margin);
        int cw = right - left + 1, ch = bottom - top + 1;
        Bitmap cut = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb);
        {
            var row = new byte[cw * 4];
            var data = cut.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            for (var y = 0; y < ch; y++)
            {
                for (var x = 0; x < cw; x++)
                {
                    var i = (top + y) * w + left + x;
                    var a = (int)Math.Round(alpha[i] * 255f);
                    row[x * 4] = (byte)((colours[i * 3 + 2] * a + 127) / 255);
                    row[x * 4 + 1] = (byte)((colours[i * 3 + 1] * a + 127) / 255);
                    row[x * 4 + 2] = (byte)((colours[i * 3] * a + 127) / 255);
                    row[x * 4 + 3] = (byte)a;
                }
                Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
            }
            cut.UnlockBits(data);
        }
        if (width > 0 && width < cw)
        {
            var sh = (int)Math.Round(ch * (double)width / cw);
            var scaled = new Bitmap(width, sh, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(scaled))
            using (var wrap = new ImageAttributes())
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingMode = CompositingMode.SourceCopy;
                wrap.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(cut, new Rectangle(0, 0, width, sh), 0, 0, cw, ch, GraphicsUnit.Pixel, wrap);
            }
            cut.Dispose();
            cut = scaled;
        }

        // 5. The files.
        long bytes;
        using (cut)
        {
            int ow = cut.Width, oh = cut.Height;
            var p = PremultipliedPixels(cut);
            var a8 = new byte[ow * oh];
            var rgb = new byte[ow * oh * 3];
            var reach = new int[ow * oh];
            var bleed = new Queue<int>();
            for (var i = 0; i < ow * oh; i++)
            {
                int a = p[i * 4 + 3];
                a8[i] = (byte)a;
                if (a > 0)
                {
                    // Back from premultiplied (B, G, R, A in memory).
                    rgb[i * 3] = (byte)Math.Min(255, (p[i * 4 + 2] * 255 + a / 2) / a);
                    rgb[i * 3 + 1] = (byte)Math.Min(255, (p[i * 4 + 1] * 255 + a / 2) / a);
                    rgb[i * 3 + 2] = (byte)Math.Min(255, (p[i * 4] * 255 + a / 2) / a);
                    bleed.Enqueue(i);
                }
                else
                {
                    reach[i] = -1;
                    rgb[i * 3] = rgb[i * 3 + 1] = rgb[i * 3 + 2] = 128;
                }
            }
            while (bleed.Count > 0)
            {
                var i = bleed.Dequeue();
                if (reach[i] >= Bleed) continue;
                int x = i % ow, y = i / ow;
                for (var k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= ow || ny >= oh) continue;
                    var j = ny * ow + nx;
                    if (reach[j] != -1) continue;
                    reach[j] = reach[i] + 1;
                    rgb[j * 3] = rgb[i * 3];
                    rgb[j * 3 + 1] = rgb[i * 3 + 1];
                    rgb[j * 3 + 2] = rgb[i * 3 + 2];
                    bleed.Enqueue(j);
                }
            }
            var jpegPath = Path.Combine(outFolder, name + ".jpg");
            var maskPath = Path.Combine(outFolder, name + "-alpha.png");
            SaveJpeg(rgb, ow, oh, jpegPath, quality);
            SaveGrey(a8, ow, oh, maskPath);
            bytes = new FileInfo(jpegPath).Length + new FileInfo(maskPath).Length;
            report.AppendLine(string.Format("{0}.jpg + {0}-alpha.png  {1}x{2}  {3:N0} + {4:N0} bytes (quality {5})", name, ow, oh,
                                            new FileInfo(jpegPath).Length, new FileInfo(maskPath).Length, quality));
            report.AppendLine(string.Format("  from {0}x{1}: background ({2}, {3}, {4}), crop x {5}..{6}, y {7}..{8}, scale {9:0.0000}; edge pixels matted {10:N0}, softened {11:N0}",
                                            w, h, br, bg, bb, left, right, top, bottom, ow / (double)cw, matted, soft));
            if (!string.IsNullOrEmpty(previewFolder)) Preview(rgb, a8, ow, oh, Path.Combine(previewFolder, name + "-preview.png"));
        }
        return bytes;
    }

    private static void Seed(byte[] rgba, int w, int x, int y, int br, int bg, int bb, int tolerance, bool neutral, bool[] back, Queue<int> queue)
    {
        var i = y * w + x;
        if (back[i]) return;
        int r = rgba[i * 4], g = rgba[i * 4 + 1], b = rgba[i * 4 + 2];
        if (Math.Abs(r - br) > tolerance || Math.Abs(g - bg) > tolerance || Math.Abs(b - bb) > tolerance) return;
        if (neutral && (Math.Abs(b - r) > 1 || Math.Abs(g - r) > 1)) return;
        back[i] = true;
        queue.Enqueue(i);
    }

    private static void BorderColour(byte[] rgba, int w, int h, out int r, out int g, out int b)
    {
        long sr = 0, sg = 0, sb = 0, n = 0;
        for (var x = 0; x < w; x++)
            foreach (var y in new[] { 0, h - 1 })
            {
                var i = (y * w + x) * 4;
                sr += rgba[i];
                sg += rgba[i + 1];
                sb += rgba[i + 2];
                n++;
            }
        for (var y = 0; y < h; y++)
            foreach (var x in new[] { 0, w - 1 })
            {
                var i = (y * w + x) * 4;
                sr += rgba[i];
                sg += rgba[i + 1];
                sb += rgba[i + 2];
                n++;
            }
        r = (int)Math.Round(sr / (double)n);
        g = (int)Math.Round(sg / (double)n);
        b = (int)Math.Round(sb / (double)n);
    }

    /// <summary>What is not background: its largest 8-connected piece, and every background pixel it encloses.</summary>
    private static bool[] Largest(bool[] back, int w, int h)
    {
        var label = new int[w * h];
        var best = 0;
        var bestSize = 0;
        var next = 0;
        var queue = new Queue<int>();
        for (var s = 0; s < w * h; s++)
        {
            if (back[s] || label[s] != 0) continue;
            next++;
            var size = 0;
            label[s] = next;
            queue.Enqueue(s);
            while (queue.Count > 0)
            {
                var i = queue.Dequeue();
                size++;
                int x = i % w, y = i / w;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        var j = ny * w + nx;
                        if (back[j] || label[j] != 0) continue;
                        label[j] = next;
                        queue.Enqueue(j);
                    }
            }
            if (size > bestSize)
            {
                bestSize = size;
                best = next;
            }
        }
        var fore = new bool[w * h];
        for (var i = 0; i < w * h; i++) fore[i] = label[i] == best;
        return fore;
    }

    private static bool[] Dilate(bool[] m, int w, int h)
    {
        var o = new bool[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var on = false;
                for (var dy = -1; dy <= 1 && !on; dy++)
                    for (var dx = -1; dx <= 1 && !on; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && m[ny * w + nx]) on = true;
                    }
                o[y * w + x] = on;
            }
        return o;
    }

    private static bool[] Erode(bool[] m, int w, int h)
    {
        var o = new bool[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var on = true;
                for (var dy = -1; dy <= 1 && on; dy++)
                    for (var dx = -1; dx <= 1 && on; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || !m[ny * w + nx]) on = false;
                    }
                o[y * w + x] = on;
            }
        return o;
    }

    /// <summary>How deep each pixel of the mask is (1 = it touches the outside), up to <paramref name="most"/>; 0 outside.</summary>
    private static int[] Depth(bool[] m, int w, int h, int most)
    {
        var d = new int[w * h];
        var queue = new Queue<int>();
        for (var i = 0; i < w * h; i++)
        {
            if (!m[i]) continue;
            if (Touches(m, w, h, i, true))
            {
                d[i] = 1;
                queue.Enqueue(i);
            }
        }
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            if (d[i] >= most) continue;
            int x = i % w, y = i / w;
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    var j = ny * w + nx;
                    if (!m[j] || d[j] != 0) continue;
                    d[j] = d[i] + 1;
                    queue.Enqueue(j);
                }
        }
        for (var i = 0; i < w * h; i++)
            if (m[i] && d[i] == 0) d[i] = most;
        return d;
    }

    /// <summary>Whether pixel i of the mask has a neighbour on the other side (outside it, when <paramref name="outward"/>; else inside it).</summary>
    private static bool Touches(bool[] m, int w, int h, int i, bool outward = false)
    {
        int x = i % w, y = i / w;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h)
                {
                    if (outward) return true;
                    continue;
                }
                if (m[ny * w + nx] != outward) return true;
            }
        return false;
    }

    /// <summary>For each pixel near the edge, the nearest pixel at least <paramref name="deep"/> inside the mask (-1 when none is near).</summary>
    private static int[] Inside(byte[] rgba, int[] depth, int w, int h, int deep)
    {
        var from = new int[w * h];
        var steps = new int[w * h];
        var queue = new Queue<int>();
        for (var i = 0; i < w * h; i++)
        {
            from[i] = -1;
            if (depth[i] >= deep)
            {
                from[i] = i;
                queue.Enqueue(i);
            }
        }
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            if (steps[i] >= deep + 2) continue;
            int x = i % w, y = i / w;
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    var j = ny * w + nx;
                    if (from[j] != -1) continue;
                    from[j] = from[i];
                    steps[j] = steps[i] + 1;
                    queue.Enqueue(j);
                }
        }
        return from;
    }

    /// <summary>The mask averaged over 3 x 3.</summary>
    private static float[] Blur(bool[] m, int w, int h)
    {
        var o = new float[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int on = 0, n = 0;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        n++;
                        if (m[ny * w + nx]) on++;
                    }
                o[y * w + x] = on / (float)n;
            }
        return o;
    }

    private static float Luma(int r, int g, int b)
    {
        return 0.299f * r + 0.587f * g + 0.114f * b;
    }

    private static void SaveJpeg(byte[] rgb, int w, int h, string path, int quality)
    {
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
                colours.Save(path, codec, parameters);
            }
        }
    }

    private static void SaveGrey(byte[] alpha, int w, int h, string path)
    {
        using (var mask = new Bitmap(w, h, PixelFormat.Format8bppIndexed))
        {
            var palette = mask.Palette;
            for (var i = 0; i < 256; i++) palette.Entries[i] = Color.FromArgb(i, i, i);
            mask.Palette = palette;
            var data = mask.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            for (var y = 0; y < h; y++) Marshal.Copy(alpha, y * w, data.Scan0 + y * data.Stride, w);
            mask.UnlockBits(data);
            mask.Save(path, ImageFormat.Png);
        }
    }

    /// <summary>The cut-out over mid-grey, near-white and near-black, side by side, to look at.</summary>
    private static void Preview(byte[] rgb, byte[] alpha, int w, int h, string path)
    {
        var grounds = new[] { new[] { 128, 128, 128 }, new[] { 240, 240, 240 }, new[] { 14, 16, 20 } };
        using (var sheet = new Bitmap(w * 3, h, PixelFormat.Format24bppRgb))
        {
            var data = sheet.LockBits(new Rectangle(0, 0, w * 3, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var row = new byte[data.Stride];
            for (var y = 0; y < h; y++)
            {
                for (var k = 0; k < 3; k++)
                    for (var x = 0; x < w; x++)
                    {
                        var i = y * w + x;
                        var a = alpha[i] / 255f;
                        var o = (k * w + x) * 3;
                        row[o] = (byte)(rgb[i * 3 + 2] * a + grounds[k][2] * (1 - a) + 0.5f);
                        row[o + 1] = (byte)(rgb[i * 3 + 1] * a + grounds[k][1] * (1 - a) + 0.5f);
                        row[o + 2] = (byte)(rgb[i * 3] * a + grounds[k][0] * (1 - a) + 0.5f);
                    }
                Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, data.Stride);
            }
            sheet.UnlockBits(data);
            sheet.Save(path, ImageFormat.Png);
        }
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

    /// <summary>A premultiplied picture's bytes as they are in memory (B, G, R, A).</summary>
    private static byte[] PremultipliedPixels(Bitmap picture)
    {
        int w = picture.Width, h = picture.Height;
        var data = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var bgra = new byte[w * h * 4];
        for (var y = 0; y < h; y++) Marshal.Copy(data.Scan0 + y * data.Stride, bgra, y * w * 4, w * 4);
        picture.UnlockBits(data);
        return bgra;
    }
}
