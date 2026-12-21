using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// The photo DualSense's pictures (2026-12-12): the owner's own controller photo and the six pictures of its
    /// moving parts, made by him for his HTML overlay, inside the .exe (Pad/Art/, made by tools/pad-art/convert.ps1; both out of the repository for now).
    /// The photo comes as a JPEG for its colours and a grey PNG for its alpha, joined here, with a half and a
    /// quarter copy of it. Loaded once, on a worker thread when the overlay asks ahead (<see cref="Warm"/>) or else
    /// the first time the look is drawn, and kept (about 15 MB) as premultiplied pictures, the fastest for GDI+.
    /// </summary>
    internal static class PadPhotoArt
    {
        /// <summary>
        /// Whether this build carries the pictures: every edition does when Pad/Art is there (the owner kept the logo and
        /// let it out, 2026-12-15; ForzaPaddock.App.csproj). Without them the look is neither offered nor picked by Auto: the
        /// drawn DualSense is.
        /// </summary>
        public static readonly bool Shipped =
            typeof(PadPhotoArt).Assembly.GetManifestResourceInfo("ForzaPaddock.pad.body.jpg") != null;

        private static readonly object Lock = new object();
        private static bool _tried, _warming;
        private static Pictures? _pictures;

        internal sealed class Pictures
        {
            public Pictures(Bitmap body, Bitmap l2, Bitmap r2, Bitmap l1, Bitmap r1, Bitmap leftCap, Bitmap rightCap)
            {
                Body = body;
                L2 = l2;
                R2 = r2;
                L1 = l1;
                R1 = r1;
                LeftCap = leftCap;
                RightCap = rightCap;
                Half = Halved(body);
                Quarter = Halved(Half);
            }

            /// <summary>The controller, 2210 × 1252, see-through round it and in the sticks' wells.</summary>
            public readonly Bitmap Body;
            /// <summary>Cut from the photo where they sit, at the photo's size (PadPhoto's boxes).</summary>
            public readonly Bitmap L2, R2, L1, R1;
            /// <summary>The sticks' caps, which the photo has not (its wells are empty).</summary>
            public readonly Bitmap LeftCap, RightCap;

            /// <summary>
            /// The photo halved (1105 × 626) and quartered (553 × 313, the last column half see-through): each pixel
            /// the average of 2 × 2 of the one before, made once.
            /// </summary>
            public readonly Bitmap Half, Quarter;

            /// <summary>
            /// The copy of the photo to scale by <paramref name="k"/> from: the smallest still at least that big,
            /// each of its pixels standing for <paramref name="factor"/> × <paramref name="factor"/> of the photo's.
            /// Scaling 410 px wide from the quarter takes about 4 ms, against 29 ms from the photo (2026-12-12, the
            /// review: a resized box scaled the whole photo at every step).
            /// </summary>
            public Bitmap BodyFor(float k, out int factor)
            {
                factor = k <= 0.25f ? 4 : k <= 0.5f ? 2 : 1;
                return factor == 4 ? Quarter : factor == 2 ? Half : Body;
            }
        }

        /// <summary>The pictures, or null when they could not be read (the drawn DualSense is painted instead).</summary>
        public static Pictures? Get()
        {
            lock (Lock)
            {
                if (_tried) return _pictures;
                _tried = true;
                try
                {
                    _pictures = new Pictures(Body(), Sprite("l2.png"), Sprite("r2.png"), Sprite("l1.png"), Sprite("r1.png"),
                                             Sprite("stick-left.png"), Sprite("stick-right.png"));
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidDataException)
                {
                    _pictures = null;
                }
                return _pictures;
            }
        }

        /// <summary>
        /// Loads the pictures on a worker thread, once (the overlay asks when a controller box of the preset can
        /// show the photo): reading and joining them takes tens of ms, which the UI thread, that draws every
        /// overlay, would otherwise spend at the box's first picture, when the car starts moving. A paint that
        /// comes while they load waits for them (<see cref="Get"/> holds the lock); after, only the UI thread uses them.
        /// </summary>
        public static void Warm()
        {
            lock (Lock)
            {
                if (_tried || _warming) return;
                _warming = true;
            }
            ThreadPool.QueueUserWorkItem(_ => Get());
        }

        /// <summary>A premultiplied picture at half its size, each pixel the average of 2 × 2 (a missing row or column counts as see-through).</summary>
        internal static Bitmap Halved(Bitmap picture)
        {
            int w = picture.Width, h = picture.Height, hw = (w + 1) / 2, hh = (h + 1) / 2;
            var half = new Bitmap(hw, hh, PixelFormat.Format32bppPArgb);
            var from = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var to = half.LockBits(new Rectangle(0, 0, hw, hh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var upper = new byte[w * 4];
            var lower = new byte[w * 4];
            var row = new byte[hw * 4];
            for (var y = 0; y < hh; y++)
            {
                Marshal.Copy(from.Scan0 + 2 * y * from.Stride, upper, 0, upper.Length);
                if (2 * y + 1 < h) Marshal.Copy(from.Scan0 + (2 * y + 1) * from.Stride, lower, 0, lower.Length);
                else Array.Clear(lower, 0, lower.Length);
                for (var x = 0; x < hw; x++)
                {
                    var i = 8 * x;
                    var right = 2 * x + 1 < w;
                    for (var c = 0; c < 4; c++)
                    {
                        var sum = upper[i + c] + lower[i + c] + (right ? upper[i + 4 + c] + lower[i + 4 + c] : 0);
                        row[4 * x + c] = (byte)((sum + 2) / 4);
                    }
                }
                Marshal.Copy(row, 0, to.Scan0 + y * to.Stride, row.Length);
            }
            picture.UnlockBits(from);
            half.UnlockBits(to);
            return half;
        }

        internal static Bitmap Decode(string name)
        {
            using (var stream = typeof(PadPhotoArt).Assembly.GetManifestResourceStream("ForzaPaddock.pad." + name))
            {
                if (stream == null) throw new InvalidDataException("Missing picture " + name);
                // GDI+ reads a picture's stream while the picture lives: keep a copy of the bytes instead.
                var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                bytes.Position = 0;
                return new Bitmap(bytes);
            }
        }

        /// <summary>A part's picture, premultiplied.</summary>
        private static Bitmap Sprite(string name)
        {
            using (var picture = Decode(name))
            {
                var copy = new Bitmap(picture.Width, picture.Height, PixelFormat.Format32bppPArgb);
                var rect = new Rectangle(0, 0, picture.Width, picture.Height);
                var from = picture.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var to = copy.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                var row = new byte[rect.Width * 4];
                for (var y = 0; y < rect.Height; y++)
                {
                    Marshal.Copy(from.Scan0 + y * from.Stride, row, 0, row.Length);
                    Marshal.Copy(row, 0, to.Scan0 + y * to.Stride, row.Length);
                }
                picture.UnlockBits(from);
                copy.UnlockBits(to);
                return copy;
            }
        }

        /// <summary>The photo: the JPEG's colours with the grey PNG as alpha, premultiplied.</summary>
        private static Bitmap Body() => Joined("body.jpg", "body-alpha.png");

        /// <summary>
        /// A photo from its two pictures: the JPEG's colours with the grey PNG as alpha, premultiplied (the photo
        /// DualSense's and, since 2026-12-15, the photo Xbox's, Pad/XboxPhotoArt.cs).
        /// </summary>
        internal static Bitmap Joined(string jpeg, string grey)
        {
            using (var colours = Decode(jpeg))
            using (var alpha = Decode(grey))
            {
                int w = colours.Width, h = colours.Height;
                if (alpha.Width != w || alpha.Height != h) throw new InvalidDataException("The photo's alpha has another size.");
                var rect = new Rectangle(0, 0, w, h);
                var body = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                var c = colours.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var a = alpha.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var to = body.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                var cr = new byte[w * 4];
                var ar = new byte[w * 4];
                var tr = new byte[w * 4];
                for (var y = 0; y < h; y++)
                {
                    Marshal.Copy(c.Scan0 + y * c.Stride, cr, 0, cr.Length);
                    Marshal.Copy(a.Scan0 + y * a.Stride, ar, 0, ar.Length);
                    for (var i = 0; i < tr.Length; i += 4)
                    {
                        // B, G, R, A; the grey's red is the alpha.
                        int k = ar[i + 2];
                        tr[i] = (byte)((cr[i] * k + 127) / 255);
                        tr[i + 1] = (byte)((cr[i + 1] * k + 127) / 255);
                        tr[i + 2] = (byte)((cr[i + 2] * k + 127) / 255);
                        tr[i + 3] = (byte)k;
                    }
                    Marshal.Copy(tr, 0, to.Scan0 + y * to.Stride, tr.Length);
                }
                colours.UnlockBits(c);
                alpha.UnlockBits(a);
                body.UnlockBits(to);
                return body;
            }
        }
    }
}
