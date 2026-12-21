using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// The photo Xbox looks' pictures (2026-12-15): two product photos of the Xbox Elite Series 2, black and white,
    /// used at the owner's decision ("só usa, eu arco com os riscos"; sources in app/THIRD_PARTY_NOTICES.md), cut out
    /// of their backgrounds by tools/pad-art/xbox.ps1 into Pad/Art/ and carried inside the .exe. Like the photo
    /// DualSense's (<see cref="PadPhotoArt"/>): each photo as a JPEG for its colours and a grey PNG for its alpha,
    /// joined here, with a half and a quarter copy; loaded once per colour, on a worker thread when the overlay asks
    /// ahead (<see cref="Warm"/>) or else the first time the look is drawn, and kept as premultiplied pictures
    /// (about 9 MB for the black one, 2.5 MB for the white).
    /// </summary>
    internal static class XboxPhotoArt
    {
        /// <summary>
        /// Whether this build carries both photos: every edition does when Pad/Art has them (like the photo
        /// DualSense since 2026-12-15; ForzaPaddock.App.csproj). Without them neither look is offered nor picked by
        /// Auto: the drawn Xbox is.
        /// </summary>
        public static readonly bool Shipped =
            typeof(XboxPhotoArt).Assembly.GetManifestResourceInfo("ForzaPaddock.pad.xbox-black.jpg") != null
            && typeof(XboxPhotoArt).Assembly.GetManifestResourceInfo("ForzaPaddock.pad.xbox-white.jpg") != null;

        private static readonly object Lock = new object();
        private static readonly bool[] Tried = new bool[2], Warming = new bool[2];
        private static readonly Pictures?[] Loaded = new Pictures?[2];

        internal sealed class Pictures
        {
            public Pictures(XboxPhotoLayout layout, Bitmap body)
            {
                Layout = layout;
                Body = body;
                Half = PadPhotoArt.Halved(body);
                Quarter = PadPhotoArt.Halved(Half);
            }

            /// <summary>Where its parts are (Core/Pad/XboxPhoto.cs).</summary>
            public readonly XboxPhotoLayout Layout;
            /// <summary>The controller, see-through round it.</summary>
            public readonly Bitmap Body;
            /// <summary>The photo halved and quartered (each pixel the average of 2 × 2 of the one before), made once.</summary>
            public readonly Bitmap Half, Quarter;

            /// <summary>
            /// The copy of the photo to scale by <paramref name="k"/> from: the smallest still at least that big, each of
            /// its pixels standing for <paramref name="factor"/> × <paramref name="factor"/> of the photo's.
            /// </summary>
            public Bitmap BodyFor(float k, out int factor)
            {
                factor = k <= 0.25f ? 4 : k <= 0.5f ? 2 : 1;
                return factor == 4 ? Quarter : factor == 2 ? Half : Body;
            }
        }

        private static XboxPhotoLayout LayoutOf(bool white) => white ? XboxPhoto.White : XboxPhoto.Black;

        /// <summary>One colour's pictures, or null when they could not be read (the drawn Xbox is painted instead).</summary>
        public static Pictures? Get(bool white)
        {
            var i = white ? 1 : 0;
            lock (Lock)
            {
                if (Tried[i]) return Loaded[i];
                Tried[i] = true;
                try
                {
                    var layout = LayoutOf(white);
                    var body = PadPhotoArt.Joined(layout.Name + ".jpg", layout.Name + "-alpha.png");
                    if (body.Width != layout.Width || body.Height != layout.Height)
                    {
                        // The calibration is measured on these pictures: another size would put every light elsewhere.
                        body.Dispose();
                        throw new InvalidDataException("The " + layout.Name + " picture has another size than its calibration.");
                    }
                    Loaded[i] = new Pictures(layout, body);
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidDataException)
                {
                    Loaded[i] = null;
                }
                return Loaded[i];
            }
        }

        /// <summary>
        /// Loads one colour's pictures on a worker thread, once (the overlay asks when a controller box of the preset
        /// can show it), so the UI thread does not spend the tens of ms at the box's first picture.
        /// </summary>
        public static void Warm(bool white)
        {
            var i = white ? 1 : 0;
            lock (Lock)
            {
                if (Tried[i] || Warming[i]) return;
                Warming[i] = true;
            }
            ThreadPool.QueueUserWorkItem(_ => Get(white));
        }
    }
}
