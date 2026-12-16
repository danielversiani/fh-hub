using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The player's pictures: the picture boxes' (a player's suggestion, passed on by the owner on 2026-12-14;
    /// <see cref="ImageBoxes"/>) and, since the same day, any box's background picture (<see cref="BoxPicture"/>). The app
    /// keeps its own copy of each picture the player picks, in its images folder, so moving or deleting the original
    /// changes nothing (a still picture bigger than kept is shrunk, as a PNG). Only a PNG, JPEG, BMP or GIF of a readable
    /// size is taken, by its content, not its name. A copy is read once, on a worker thread (never while a box is drawn):
    /// turned the right way up, shrunk to <see cref="ImageBoxes.MaxSide"/> and kept premultiplied, the fastest for GDI+;
    /// an animated GIF has every frame read so, with its delays (<see cref="PictureMotion"/>). The picture at each size and
    /// shape a box needs is then made once on a worker thread, every frame of it, with good-quality scaling (a background
    /// also placed by its fill, at its opacity and cut to the box's shape), and only copied 1:1 after: the frame of the
    /// moment, by one clock for every box. A few sizes are kept, within a memory budget, the least used of those not drawn
    /// lately let go first (one drawn lately is never let go of to make room); the copies read have a budget too, past
    /// which those no box asked for lately are let go of (and read again when asked).
    /// A copy no box, preset or draft shows any more is deleted.
    /// </summary>
    internal static class ImageArt
    {
        private static readonly object Lock = new object();
        /// <summary>The copies read, by name; null for one that could not be read (its file gone, broken or refused).</summary>
        private static readonly Dictionary<string, Source?> Pictures = new Dictionary<string, Source?>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The copies being read on a worker thread.</summary>
        private static readonly HashSet<string> Reading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The pictures made at a box's size and shape: the screen's, OBS's and the app's examples.</summary>
        private static readonly List<Made> Sizes = new List<Made>();
        private const int MaxSizes = 24;
        /// <summary>The most stand-ins made roughly while a box's corner is dragged, kept at once.</summary>
        private const int MaxRough = 4;
        /// <summary>A size drawn this recently is never let go of to make room (ms).</summary>
        private const long InUseMs = 2000;
        /// <summary>How soon a size is tried again after a worker failed to make it, or made its first frame only for want of memory (ms).</summary>
        private const long RetryMs = 5000;
        /// <summary>A copy asked for or drawn this recently is never let go of to make room for another (ms).</summary>
        private const long SourceInUseMs = 10000;
        /// <summary>The fit of the picture boxes' pictures: whole, in the middle, at its shape.</summary>
        private const string FitSpec = "fit";
        /// <summary>The clock every animation follows, so two boxes with the same picture move in step.</summary>
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static long _used;
        private static long _madeBytes;
        /// <summary>The memory the copies read take (<see cref="PictureMotion.MaxReadBytes"/>).</summary>
        private static long _readBytes;
        private static long _reserved;
        private static int _version;
        private static int _animatedDraws;

        /// <summary>Goes up each time a copy is read, a size made or a copy let go of (the boxes and the app's examples draw again then).</summary>
        public static int Version => Volatile.Read(ref _version);

        /// <summary>
        /// Goes up each time a frame of an animated size is drawn: the overlay manager reads it before and after a box's
        /// picture, so the box follows an animation's frames only when its own size moves (<see cref="Stamp"/>).
        /// </summary>
        public static int AnimatedDraws => Volatile.Read(ref _animatedDraws);

        private static long Now => Clock.ElapsedMilliseconds;

        /// <summary>
        /// A copy read: its frames (one for a still picture) and their delays. One thread at a time uses its frames, as
        /// GDI+ refuses a picture another thread is drawing: the UI thread, under <see cref="Lock"/>, or the worker thread
        /// that makes a size of it (<see cref="Busy"/>).
        /// </summary>
        private sealed class Source
        {
            public Source(Bitmap[] frames, int[] delays, string still, int fileFrames)
            {
                Frames = frames;
                Delays = delays;
                Size = frames[0].Size;
                Still = still;
                FileFrames = fileFrames;
                Bytes = PictureMotion.Bytes(frames.Length, Size.Width, Size.Height);
                UsedAt = Now;
            }

            public readonly Bitmap[] Frames;
            /// <summary>Each frame's delay (ms).</summary>
            public readonly int[] Delays;
            /// <summary>Its size, kept: asking a frame while a worker thread scales it would fail.</summary>
            public readonly Size Size;
            /// <summary>Why an animation shows its first frame only ("frames", "pixels", "broken"), or "".</summary>
            public readonly string Still;
            /// <summary>The frames in its file.</summary>
            public readonly int FileFrames;
            /// <summary>The memory its frames take.</summary>
            public readonly long Bytes;
            /// <summary>When a box or a page last asked for it or drew it (ms of <see cref="Clock"/>).</summary>
            public long UsedAt;
            public bool Animated => Frames.Length > 1;
            /// <summary>A size of it is being made on a worker thread: nothing else touches its frames meanwhile.</summary>
            public bool Busy;
            /// <summary>When a worker thread last failed to make a size of it (ms of <see cref="Clock"/>), or -1.</summary>
            public long FailedAt = -1;
            /// <summary>Let go of while it was busy: the worker thread disposes of it once done.</summary>
            public bool Released;

            public void Dispose()
            {
                foreach (var frame in Frames) frame.Dispose();
            }
        }

        /// <summary>A copy made at a size and shape: every frame of it, or its first only (<see cref="Still"/>).</summary>
        private sealed class Made
        {
            public Made(string name, string spec, Bitmap[] frames, int[] delays, bool rough, string still)
            {
                Name = name;
                Spec = spec;
                Frames = frames;
                Delays = delays;
                W = frames[0].Width;
                H = frames[0].Height;
                Rough = rough;
                Still = still;
                Bytes = PictureMotion.Bytes(frames.Length, W, H);
                MadeAt = Now;
            }

            public readonly string Name;
            /// <summary>What it is made for: <see cref="FitSpec"/>, or a background's fill, opacity and shape.</summary>
            public readonly string Spec;
            public readonly Bitmap[] Frames;
            public readonly int[] Delays;
            public readonly int W, H;
            /// <summary>Made with plain scaling, its first frame only, while a box's corner was dragged: made again properly after.</summary>
            public readonly bool Rough;
            /// <summary>Why an animation shows its first frame only at this size ("size", "memory"), or "".</summary>
            public readonly string Still;
            public readonly long Bytes;
            public readonly long MadeAt;
            public long Used;
            public long UsedAt;
            /// <summary>Drawn (or made ahead) as what a box asked for at least once, not only kept after being made.</summary>
            public bool Shown;
            /// <summary>
            /// Drawn lately in place of another fill, opacity or shape at its size, while that one was made: a box no longer
            /// asks for it. Cleared when a box draws it as its own again.
            /// </summary>
            public bool StandIn;

            public bool Animated => Frames.Length > 1;

            public void Dispose()
            {
                foreach (var frame in Frames) frame.Dispose();
            }
        }

        /// <summary>How a frame becomes a size's picture, on a worker thread (or, roughly, while a corner is dragged).</summary>
        private sealed class Recipe
        {
            public Recipe(string spec, int w, int h, Func<Bitmap, bool, Bitmap> make)
            {
                Spec = spec;
                W = w;
                H = h;
                Make = make;
            }

            public readonly string Spec;
            public readonly int W, H;
            /// <summary>The frame made at this size; rough with plain scaling when the bool says so.</summary>
            public readonly Func<Bitmap, bool, Bitmap> Make;
        }

        /// <summary>
        /// Reads the picture the player picked and keeps a copy of it in the images folder, under a new plain name
        /// (<see cref="ImageBoxes.NameFor"/>), on a worker thread (a big picture takes a moment to read). A still picture
        /// bigger than <see cref="ImageBoxes.MaxSide"/> is kept shrunk, as a PNG (its name ending in ".png"), so the copy
        /// read at each start never costs more than one that size (the review of 2026-12-14); an animated GIF is kept as
        /// it came (GDI+ cannot write one) and shrunk as it is read. The copy is read already, so a box shows it at once.
        /// Gives the copy's name, or null and why not, for the player.
        /// </summary>
        public static Task<(string? name, string problem)> ImportAsync(string path) => Task.Run(() =>
        {
            var name = Import(path, out var problem);
            return (name, problem);
        });

        private static string? Import(string path, out string problem)
        {
            // NameFor takes the file's name from the path itself.
            var name = ImageBoxes.NameFor(path, Guid.NewGuid().ToString("N").Substring(0, 8));
            if (name == null)
            {
                problem = T.Get("images.kind");
                return null;
            }
            byte[] bytes;
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    problem = T.Get("images.missing");
                    return null;
                }
                if (info.Length > ImageBoxes.MaxBytes)
                {
                    problem = T.Format("images.tooBig", ImageBoxes.MaxBytes / (1024 * 1024));
                    return null;
                }
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException || e is System.Security.SecurityException)
            {
                problem = T.Format("images.unreadable", T.SystemError(e));
                return null;
            }
            var source = Decode(bytes, out var shrunk, out problem);
            if (source == null) return null;
            try
            {
                Directory.CreateDirectory(Paths.Images);
                // A GIF of several frames is written as it came: a PNG would keep its first frame only.
                if (shrunk && source.FileFrames == 1)
                {
                    // NameFor's names always end in an extension.
                    name = name.Substring(0, name.LastIndexOf('.')) + ".png";
                    source.Frames[0].Save(Path.Combine(Paths.Images, name), ImageFormat.Png);
                }
                else File.WriteAllBytes(Path.Combine(Paths.Images, name), bytes);
            }
            // GDI+ says a file it could not write with an ExternalException.
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ExternalException)
            {
                source.Dispose();
                problem = T.Format("images.unwritable", T.SystemError(e));
                return null;
            }
            lock (Lock) Put(name, source);
            Interlocked.Increment(ref _version);
            problem = "";
            return name;
        }

        /// <summary>
        /// Whether a copy is read and can be drawn now. The first time a copy is asked for, it is read on a worker
        /// thread and this says no until it is (the box shows a moment later, never empty).
        /// </summary>
        public static bool Ready(string name)
        {
            if (name.Length == 0) return false;
            lock (Lock)
            {
                if (Pictures.TryGetValue(name, out var source))
                {
                    if (source == null) return false;
                    source.UsedAt = Now;
                    return true;
                }
                if (Reading.Add(name)) ThreadPool.QueueUserWorkItem(_ => Load(name));
                return false;
            }
        }

        /// <summary>Whether a copy was read and could not be (its file gone, broken or refused): its box stays hidden in the game.</summary>
        public static bool Broken(string name)
        {
            lock (Lock) return Pictures.TryGetValue(name, out var source) && source == null;
        }

        /// <summary>A copy's size once read (shrunk to <see cref="ImageBoxes.MaxSide"/> if it was bigger), or empty when it is not read.</summary>
        public static Size SizeOf(string name)
        {
            lock (Lock) return Pictures.TryGetValue(name, out var source) && source != null ? source.Size : Size.Empty;
        }

        /// <summary>
        /// What the player is told of a copy once read: its frames in the file, the frames shown, and why an animation
        /// shows its first frame only, read so ("frames", "pixels", "broken") or at a size of a box ("size", "memory");
        /// "" when it moves everywhere, or is still. Zero frames when it is not read.
        /// </summary>
        public static (int fileFrames, int frames, string still) MotionOf(string name)
        {
            lock (Lock)
            {
                if (!Pictures.TryGetValue(name, out var source) || source == null) return (0, 0, "");
                if (source.Still.Length > 0 || !source.Animated) return (source.FileFrames, source.Frames.Length, source.Still);
                foreach (var made in Sizes)
                    if (!made.Rough && made.Still.Length > 0 && string.Equals(made.Name, name, StringComparison.OrdinalIgnoreCase))
                        return (source.FileFrames, source.Frames.Length, made.Still);
                return (source.FileFrames, source.Frames.Length, "");
            }
        }

        /// <summary>
        /// What a box with this picture shows now, for the overlay manager to draw it again only when it changed: a new
        /// copy or size read or made (<see cref="Version"/>), and for an animation the frame of the moment, at most
        /// <see cref="PictureMotion.MaxFps"/> times a second. A still picture, or an animation made only at sizes that show
        /// its first frame, changes only with the version; so does a box whose last picture drew no animated size
        /// (<paramref name="moving"/> false; the review of 2026-12-14: a box too big to animate was drawn at the GIF's pace
        /// while OBS's size of the same picture moved). 0 for no picture.
        /// </summary>
        public static long Stamp(string? name, bool moving = true)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            lock (Lock)
            {
                var stamp = (long)Version << 20;
                if (!moving || !Pictures.TryGetValue(name!, out var source) || source == null || !source.Animated) return stamp;
                foreach (var made in Sizes)
                    if (made.Animated && string.Equals(made.Name, name, StringComparison.OrdinalIgnoreCase))
                        return stamp + 1 + PictureMotion.FrameAt(source.Delays, PictureMotion.Paced(Now));
                return stamp;
            }
        }

        private static void Load(string name)
        {
            Source? source = null;
            if (ImageBoxes.IsSafeName(name))
            {
                try
                {
                    // A file put in the folder by hand gets the limits of one picked: its bytes here, its kind and its
                    // pixels in Decode.
                    var path = Path.Combine(Paths.Images, name);
                    if (new FileInfo(path).Length <= ImageBoxes.MaxBytes) source = Decode(File.ReadAllBytes(path), out _, out _);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is System.Security.SecurityException)
                {
                    // Kept as broken: the box hides in the game and says so while the boxes are placed. On a worker
                    // thread, an error let through would close the app.
                }
            }
            lock (Lock)
            {
                // Let go of while it was read (the player took the picture out): not kept.
                if (!Reading.Remove(name))
                {
                    source?.Dispose();
                    return;
                }
                Put(name, source);
            }
            Interlocked.Increment(ref _version);
        }

        /// <summary>
        /// A box let go of a copy (it got another picture, or none): the copy is deleted, with what was read and made of
        /// it, unless one of <paramref name="names"/> is still that copy. Since 2026-12-14 (presets as a snapshot) the
        /// callers pass <c>MainForm.ImagesInUse</c>: every picture on screen (the picture boxes' and the backgrounds'), in
        /// a preset's snapshot or in a draft.
        /// </summary>
        public static void Release(string name, IEnumerable<string> names)
        {
            if (name.Length == 0 || ImageBoxes.InUse(names, name)) return;
            lock (Lock)
            {
                Reading.Remove(name);
                Forget(name);
            }
            Interlocked.Increment(ref _version);
            // Only a name the app gives is ever deleted, and only in its images folder.
            if (!ImageBoxes.IsSafeName(name)) return;
            try
            {
                File.Delete(Path.Combine(Paths.Images, name));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Left in the folder: nothing reads it again.
            }
        }

        /// <summary>
        /// Keeps a copy read, then makes room within <see cref="PictureMotion.MaxReadBytes"/>: the copies nothing asked
        /// for nor drew in the last <see cref="SourceInUseMs"/> (a preset's GIF left behind) are let go of, the one used
        /// longest ago first, and read again from their file if a box asks for them later. The copies in use are never
        /// let go of: past the budget they all stay. Under <see cref="Lock"/>.
        /// </summary>
        private static void Put(string name, Source? source)
        {
            if (Pictures.ContainsKey(name)) Forget(name);
            Pictures[name] = source;
            if (source == null) return;
            source.UsedAt = Now;
            _readBytes += source.Bytes;
            while (_readBytes > PictureMotion.MaxReadBytes)
            {
                string? oldest = null;
                var least = long.MaxValue;
                var now = Now;
                foreach (var pair in Pictures)
                {
                    var other = pair.Value;
                    if (other == null || other == source || now - other.UsedAt < SourceInUseMs || other.UsedAt >= least) continue;
                    least = other.UsedAt;
                    oldest = pair.Key;
                }
                if (oldest == null) break;
                Forget(oldest);
            }
        }

        /// <summary>Lets go of a copy read and every size made of it (a worker thread making one disposes of it once done). Under <see cref="Lock"/>.</summary>
        private static void Forget(string name)
        {
            if (Pictures.TryGetValue(name, out var source))
            {
                if (source != null)
                {
                    _readBytes -= source.Bytes;
                    // Being scaled on a worker thread: that thread disposes of it once done.
                    if (source.Busy) source.Released = true;
                    else source.Dispose();
                }
                Pictures.Remove(name);
            }
            for (var i = Sizes.Count - 1; i >= 0; i--)
                if (string.Equals(Sizes[i].Name, name, StringComparison.OrdinalIgnoreCase)) Drop(i);
        }

        /// <summary>
        /// Draws a copy as big as it fits whole in <paramref name="area"/>, its shape kept, in the middle (the picture
        /// boxes), at the frame of the moment. False when it is not read (yet); see <see cref="Ready"/>. Draws nothing,
        /// for a moment, while that size is made on a worker thread (<see cref="Warm"/>).
        /// </summary>
        public static bool Paint(Graphics g, RectangleF area, string name)
        {
            lock (Lock)
            {
                if (!Pictures.TryGetValue(name, out var source) || source == null) return false;
                var recipe = FitRecipe(source, area.Width, area.Height);
                if (recipe == null) return true;
                var made = Get(name, source, recipe);
                if (made == null) return true;
                var x = (int)Math.Round(area.X + (area.Width - recipe.W) / 2f);
                var y = (int)Math.Round(area.Y + (area.Height - recipe.H) / 2f);
                var state = g.Save();
                Draw(g, made, x, y, 1f);
                g.Restore(state);
                return true;
            }
        }

        /// <summary>
        /// Draws a box's background picture (2026-12-14) inside <paramref name="path"/>, the box's shape where the
        /// <see cref="Graphics"/> draws now (its transform counts): placed by its fill, at its opacity, its edge smoothed,
        /// at the frame of the moment. Made once per size and shape on a worker thread and copied 1:1 after, so a box
        /// drawn 60 times a second costs one copy; until it is made, the last one drawn at that size with another fill,
        /// opacity or shape stands in, else nothing is drawn, for a moment (the box draws again then: <see cref="Stamp"/>). <paramref name="fade"/> fades it with a box that fades (the drift angle).
        /// </summary>
        public static void PaintBackground(Graphics g, GraphicsPath path, BoxPicture? picture, float fade = 1f)
        {
            if (picture == null || !picture.Shows || fade <= 0.004f || picture.Opacity <= 0.004f) return;
            var name = picture.image;
            if (!Ready(name)) return;
            using (var device = (GraphicsPath)path.Clone())
            {
                using (var transform = g.Transform) device.Transform(transform);
                var bounds = device.GetBounds();
                if (float.IsNaN(bounds.Width) || bounds.Width < 1f || bounds.Height < 1f || bounds.Width > ImageBoxes.MaxSide * 4 || bounds.Height > ImageBoxes.MaxSide * 4) return;
                // A pixel more on each side: the smoothed edge reaches into the pixels the shape only touches.
                var x = (int)Math.Floor(bounds.Left) - 1;
                var y = (int)Math.Floor(bounds.Top) - 1;
                var w = (int)Math.Ceiling(bounds.Right) + 1 - x;
                var h = (int)Math.Ceiling(bounds.Bottom) + 1 - y;
                using (var shift = new Matrix(1f, 0f, 0f, 1f, -x, -y)) device.Transform(shift);
                var points = device.PathPoints;
                var types = device.PathTypes;
                // The shape's fill mode too: the inputs box's bar and dial overlap, filled as one (Winding); rebuilt as
                // Alternate, their overlap would be a hole in the picture (the review of 2026-12-14).
                var mode = device.FillMode;
                var fill = picture.Fill;
                var opacity = picture.Opacity;
                // The edge where the box's own colour has it: the drawing's pixel offset.
                var half = g.PixelOffsetMode == PixelOffsetMode.Half || g.PixelOffsetMode == PixelOffsetMode.HighQuality;
                var spec = BackgroundSpec(fill, opacity, half, points, types, mode);
                lock (Lock)
                {
                    if (!Pictures.TryGetValue(name, out var source) || source == null) return;
                    var recipe = new Recipe(spec, w, h, (frame, rough) => Bake(frame, w, h, fill, opacity, half, points, types, mode, rough));
                    var made = Get(name, source, recipe);
                    if (made == null) return;
                    var state = g.Save();
                    g.ResetTransform();
                    Draw(g, made, x, y, fade);
                    g.Restore(state);
                }
            }
        }

        /// <summary>
        /// Makes ahead, on a worker thread, a copy's picture at the size it takes in an area of <paramref name="width"/> ×
        /// <paramref name="height"/> (a picture box in the game or in OBS; <see cref="BoxPainter.ImageArea"/>), every frame
        /// of an animation, so the box's first picture, when the car starts moving, only copies it: scaling a big picture
        /// well takes tens of ms, and the thread that draws a box draws every overlay (the review of 2026-12-14). True once
        /// that size is made, and when it cannot be for now (no size, or a worker that just failed: the box shows, without
        /// its picture until a later try works); false while the copy is not read or a size of it is being made. One size at
        /// a time per copy. UI thread.
        /// </summary>
        public static bool Warm(string name, float width, float height)
        {
            lock (Lock)
            {
                if (!Pictures.TryGetValue(name, out var source) || source == null) return false;
                source.UsedAt = Now;
                var recipe = FitRecipe(source, width, height);
                if (recipe == null) return true;
                var made = Find(name, recipe.Spec, recipe.W, recipe.H, rough: false);
                if (made != null)
                {
                    // Kept before the app's examples when room is needed.
                    Own(made);
                    Retry(name, source, made, recipe);
                    return true;
                }
                if (source.FailedAt >= 0 && Now - source.FailedAt < RetryMs) return true;
                Ask(name, source, recipe);
                return false;
            }
        }

        /// <summary>The picture boxes' recipe: the copy as big as it fits whole in an area, or null when that is no size.</summary>
        private static Recipe? FitRecipe(Source source, float width, float height)
        {
            var fit = ImageBoxes.Fit(source.Size.Width, source.Size.Height, 0f, 0f, width, height);
            var w = (int)Math.Round(fit.width);
            var h = (int)Math.Round(fit.height);
            if (w < 1 || h < 1) return null;
            return new Recipe(FitSpec, w, h, (frame, rough) => Scale(frame, w, h, rough));
        }

        /// <summary>
        /// A background's fill, opacity and shape (the path's points from the size's top left, to 1/16 px, and its fill
        /// mode), so a size is made again when any of them changes.
        /// </summary>
        private static string BackgroundSpec(PictureFill fill, float opacity, bool half, PointF[] points, byte[] types, FillMode mode)
        {
            unchecked
            {
                var hash = 17L;
                foreach (var p in points)
                {
                    hash = hash * 31 + (long)Math.Round(p.X * 16f);
                    hash = hash * 31 + (long)Math.Round(p.Y * 16f);
                }
                foreach (var t in types) hash = hash * 31 + t;
                return "bg|" + fill + "|" + (int)Math.Round(opacity * 1000f) + (half ? "|half|" : "|") + (mode == FillMode.Winding ? "w|" : "") + hash.ToString("x");
            }
        }

        /// <summary>
        /// A copy at a size: made properly, or a rough stand-in at the same size (made while a box's corner is dragged,
        /// <see cref="BoxPainter.Resizing"/>, its first frame only, on this thread as the box is drawn), or for a
        /// background the last one drawn at that size with another fill, opacity or shape, or null. Asks a worker thread
        /// for what is missing. Under <see cref="Lock"/>, on the UI thread.
        /// </summary>
        private static Made? Get(string name, Source source, Recipe recipe)
        {
            source.UsedAt = Now;
            var proper = Find(name, recipe.Spec, recipe.W, recipe.H, rough: false);
            if (proper != null)
            {
                Own(proper);
                Retry(name, source, proper, recipe);
                return proper;
            }
            var rough = Find(name, recipe.Spec, recipe.W, recipe.H, rough: true);
            if (BoxPainter.Resizing)
            {
                if (rough != null)
                {
                    Own(rough);
                    return rough;
                }
                if (source.Busy) return null;
                return Add(new Made(name, recipe.Spec, new[] { recipe.Make(source.Frames[0], true) }, new[] { 0 }, rough: true, still: ""));
            }
            if (source.FailedAt < 0 || Now - source.FailedAt >= RetryMs) Ask(name, source, recipe);
            if (rough != null)
            {
                Own(rough);
                return rough;
            }
            // Another fill, opacity or shape at this size (a background's slider moved): the last one drawn shows until
            // the new one is made, never no background (the review of 2026-12-14). Not touched, so it goes once the new
            // one lands (Make).
            if (recipe.Spec == FitSpec) return null;
            var standIn = LastBackgroundAt(name, recipe.W, recipe.H);
            if (standIn != null) standIn.StandIn = true;
            return standIn;
        }

        /// <summary>The background of a copy at this width and height, of any fill, opacity or shape, drawn last (a stand-in), or null. Under <see cref="Lock"/>.</summary>
        private static Made? LastBackgroundAt(string name, int w, int h)
        {
            Made? last = null;
            foreach (var size in Sizes)
                if (!size.Rough && size.Spec != FitSpec && size.W == w && size.H == h && string.Equals(size.Name, name, StringComparison.OrdinalIgnoreCase)
                    && (last == null || size.Used > last.Used))
                    last = size;
            return last;
        }

        /// <summary>A size made with only its first frame for want of memory is tried again now and then (more may be free).</summary>
        private static void Retry(string name, Source source, Made made, Recipe recipe)
        {
            if (made.Still == "memory" && Now - made.MadeAt >= RetryMs) Ask(name, source, recipe);
        }

        /// <summary>Has a worker thread make a size, unless one is making a size of this copy now. Under <see cref="Lock"/>.</summary>
        private static void Ask(string name, Source source, Recipe recipe)
        {
            if (source.Busy) return;
            source.Busy = true;
            ThreadPool.QueueUserWorkItem(_ => Make(name, source, recipe));
        }

        /// <summary>
        /// A size made on a worker thread: every frame when they fit at this size (<see cref="PictureMotion.FitsSize"/>) and
        /// in the memory kept for the sizes (<see cref="PictureMotion.MaxMadeBytes"/>), else the first only. Kept unless
        /// the copy was let go of meanwhile.
        /// </summary>
        private static void Make(string name, Source source, Recipe recipe)
        {
            int count;
            string still;
            long reserved;
            lock (Lock)
            {
                (count, still) = Plan(source, recipe.W, recipe.H);
                reserved = PictureMotion.Bytes(count, recipe.W, recipe.H);
                _reserved += reserved;
            }
            var frames = new Bitmap[count];
            var made = 0;
            var ok = false;
            try
            {
                for (; made < count; made++) frames[made] = recipe.Make(source.Frames[made], false);
                ok = true;
            }
            catch (Exception e) when (e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidOperationException)
            {
                // Tried again later. On a worker thread, an error let through would close the app.
                for (var i = 0; i < made; i++) frames[i].Dispose();
            }
            lock (Lock)
            {
                _reserved -= reserved;
                source.Busy = false;
                source.FailedAt = ok ? -1 : Now;
                if (source.Released)
                {
                    source.Dispose();
                    if (ok) foreach (var frame in frames) frame.Dispose();
                    return;
                }
                if (ok)
                {
                    // In place of the size it was made again for, and of the stand-in made while the corner was dragged. Of
                    // another fill, opacity or shape at this size, the ones no box draws as its own any more go too: drawn
                    // in its place meanwhile, made and never drawn, or not drawn lately (a slider dragged leaves one per
                    // value made; the review of 2026-12-14). Another box's, drawn as its own, stays.
                    var now = Now;
                    for (var i = Sizes.Count - 1; i >= 0; i--)
                    {
                        var old = Sizes[i];
                        if (old.W != recipe.W || old.H != recipe.H || !string.Equals(old.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                        if (old.Spec == recipe.Spec) Drop(i);
                        else if (!old.Rough && old.Spec != FitSpec && recipe.Spec != FitSpec && (old.StandIn || !old.Shown || now - old.UsedAt >= InUseMs)) Drop(i);
                    }
                    Add(new Made(name, recipe.Spec, frames, count > 1 ? source.Delays : new[] { 0 }, rough: false, still));
                }
            }
            Interlocked.Increment(ref _version);
        }

        /// <summary>How many frames a size gets, and why only the first when so. Room is made by letting go of sizes not drawn lately. Under <see cref="Lock"/>.</summary>
        private static (int count, string still) Plan(Source source, int w, int h)
        {
            if (!source.Animated) return (1, "");
            if (!PictureMotion.FitsSize(source.Frames.Length, w, h)) return (1, "size");
            var bytes = PictureMotion.Bytes(source.Frames.Length, w, h);
            while (_madeBytes + _reserved + bytes > PictureMotion.MaxMadeBytes)
            {
                var oldest = Oldest(spareRecent: true);
                if (oldest < 0) return (1, "memory");
                Drop(oldest);
            }
            return (source.Frames.Length, "");
        }

        /// <summary>
        /// Keeps a size made, letting go of the least used not drawn lately when too many are kept (or of the least used
        /// rough one, when too many of those). Past <see cref="MaxSizes"/> with every size drawn lately, the list grows
        /// instead (the review of 2026-12-14: letting go of a size in use had it made again at its next picture, which let
        /// go of another, without end; the animations' memory has its own budget, <see cref="Plan"/>). Under <see cref="Lock"/>.
        /// </summary>
        private static Made Add(Made made)
        {
            if (made.Rough)
            {
                var rough = 0;
                foreach (var size in Sizes) if (size.Rough) rough++;
                while (rough >= MaxRough)
                {
                    var oldest = -1;
                    for (var i = 0; i < Sizes.Count; i++)
                        if (Sizes[i].Rough && (oldest < 0 || Sizes[i].Used < Sizes[oldest].Used)) oldest = i;
                    if (oldest < 0) break;
                    Drop(oldest);
                    rough--;
                }
            }
            while (Sizes.Count >= MaxSizes)
            {
                var oldest = Oldest(spareRecent: true);
                if (oldest < 0) break;
                Drop(oldest);
            }
            // A rough stand-in is drawn now; a size made on a worker thread is drawn at the next picture.
            Touch(made);
            Sizes.Add(made);
            _madeBytes += made.Bytes;
            return made;
        }

        /// <summary>The size used longest ago (not one drawn in the last <see cref="InUseMs"/> when <paramref name="spareRecent"/>), or -1.</summary>
        private static int Oldest(bool spareRecent)
        {
            var oldest = -1;
            var now = Now;
            for (var i = 0; i < Sizes.Count; i++)
            {
                if (spareRecent && now - Sizes[i].UsedAt < InUseMs) continue;
                if (oldest < 0 || Sizes[i].Used < Sizes[oldest].Used) oldest = i;
            }
            return oldest;
        }

        private static void Drop(int index)
        {
            var size = Sizes[index];
            Sizes.RemoveAt(index);
            _madeBytes -= size.Bytes;
            size.Dispose();
        }

        private static void Touch(Made made)
        {
            made.Used = ++_used;
            made.UsedAt = Now;
        }

        /// <summary>A size drawn, or made ahead, as what a box asked for.</summary>
        private static void Own(Made made)
        {
            Touch(made);
            made.Shown = true;
            made.StandIn = false;
        }

        /// <summary>A copy made at a size and for a use, or null; a rough one too when <paramref name="rough"/>. Under <see cref="Lock"/>.</summary>
        private static Made? Find(string name, string spec, int w, int h, bool rough)
        {
            foreach (var size in Sizes)
                if (size.W == w && size.H == h && size.Rough == rough && size.Spec == spec && string.Equals(size.Name, name, StringComparison.OrdinalIgnoreCase))
                    return size;
            return null;
        }

        /// <summary>Copies a size's frame of the moment pixel for pixel at (<paramref name="x"/>, <paramref name="y"/>), faded by <paramref name="fade"/>.</summary>
        private static void Draw(Graphics g, Made made, int x, int y, float fade)
        {
            if (made.Animated) _animatedDraws++;
            var frame = made.Frames[made.Animated ? PictureMotion.FrameAt(made.Delays, PictureMotion.Paced(Now)) : 0];
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.None;
            var to = new Rectangle(x, y, made.W, made.H);
            if (fade >= 0.999f)
            {
                g.DrawImage(frame, to, 0, 0, made.W, made.H, GraphicsUnit.Pixel);
                return;
            }
            using (var faded = new ImageAttributes())
            {
                faded.SetColorMatrix(new ColorMatrix { Matrix33 = fade });
                g.DrawImage(frame, to, 0, 0, made.W, made.H, GraphicsUnit.Pixel, faded);
            }
        }

        /// <summary>A picture scaled to <paramref name="w"/> × <paramref name="h"/>, premultiplied; plain bilinear when <paramref name="rough"/>.</summary>
        private static Bitmap Scale(Image picture, int w, int h, bool rough)
        {
            var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var made = false;
            try
            {
                using (var g = Graphics.FromImage(scaled))
                using (var edges = new ImageAttributes())
                {
                    // Into a clear picture, copying gives what blending gives, faster.
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = rough ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // The edge pixels repeat outside the picture: without it they blend with nothing, a faint frame.
                    edges.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(picture, new Rectangle(0, 0, w, h), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, edges);
                }
                made = true;
                return scaled;
            }
            finally
            {
                if (!made) scaled.Dispose();
            }
        }

        /// <summary>
        /// A background picture's frame made for a box: placed in <paramref name="w"/> × <paramref name="h"/> by its fill
        /// (<see cref="BackgroundFit.Place"/>; repeated at its own size for <see cref="PictureFill.Tile"/>), at its opacity,
        /// then cut to the box's shape (<paramref name="points"/>, from the size's top left, filled by <paramref name="mode"/>)
        /// with a smoothed edge, at the drawing's pixel offset (<paramref name="half"/>) so it meets the box's own edge.
        /// </summary>
        private static Bitmap Bake(Bitmap frame, int w, int h, PictureFill fill, float opacity, bool half, PointF[] points, byte[] types, FillMode mode, bool rough)
        {
            var baked = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var made = false;
            try
            {
                using (var placed = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(placed))
                    using (var look = new ImageAttributes())
                    {
                        g.InterpolationMode = rough ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (opacity < 0.999f) look.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
                        if (fill == PictureFill.Tile)
                        {
                            using (var tiles = new TextureBrush(frame, new Rectangle(0, 0, frame.Width, frame.Height), look) { WrapMode = WrapMode.Tile })
                                g.FillRectangle(tiles, 0, 0, w, h);
                        }
                        else
                        {
                            var spot = BackgroundFit.Place(frame.Width, frame.Height, w, h, fill);
                            // The edge pixels repeat outside the picture: without it they blend with nothing, a faint frame.
                            look.SetWrapMode(WrapMode.TileFlipXY);
                            var to = new[] { new PointF(spot.x, spot.y), new PointF(spot.x + spot.width, spot.y), new PointF(spot.x, spot.y + spot.height) };
                            g.DrawImage(frame, to, new RectangleF(0f, 0f, frame.Width, frame.Height), GraphicsUnit.Pixel, look);
                        }
                    }
                    using (var g = Graphics.FromImage(baked))
                    using (var shape = new GraphicsPath(points, types, mode))
                    using (var paint = new TextureBrush(placed, WrapMode.Clamp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.PixelOffsetMode = half ? PixelOffsetMode.Half : PixelOffsetMode.None;
                        g.FillPath(paint, shape);
                    }
                }
                made = true;
                return baked;
            }
            finally
            {
                if (!made) baked.Dispose();
            }
        }

        /// <summary>
        /// A picture read from its file's bytes: every frame of an animated GIF (up to <see cref="PictureMotion.MaxFrames"/>,
        /// within <see cref="PictureMotion.MaxReadPixels"/>; else its first), the right way up, shrunk to
        /// <see cref="ImageBoxes.MaxSide"/> (an animation smaller still to fit <see cref="PictureMotion.MaxKeptBytes"/>) and
        /// premultiplied (<paramref name="shrunk"/> when it was bigger); null, and why for the player, when it is not a PNG,
        /// JPEG, BMP or GIF or has too many pixels (the review of 2026-12-14). Its first bytes and what GDI+ reads must both
        /// say one of the four, so a TIFF, an icon or a Windows metafile renamed is refused before it is drawn. Its size
        /// comes from its header, before its pixels are read.
        /// </summary>
        private static Source? Decode(byte[] bytes, out bool shrunk, out string problem)
        {
            shrunk = false;
            if (ImageBoxes.FileKindOf(bytes) == null)
            {
                problem = T.Get("images.otherKind");
                return null;
            }
            try
            {
                // GDI+ reads a picture's stream while the picture lives: it is copied before the stream closes. Without
                // validateImageData, FromStream reads only the header; the pixels are read when the picture is turned or
                // scaled, after the checks.
                using (var stream = new MemoryStream(bytes))
                using (var image = Image.FromStream(stream, false, false))
                {
                    if (image is Metafile || !IsReadable(image.RawFormat))
                    {
                        problem = T.Get("images.otherKind");
                        return null;
                    }
                    if (ImageBoxes.TooManyPixels(image.Width, image.Height))
                    {
                        problem = T.Format("images.tooManyPixels", image.Width, image.Height, ImageBoxes.MaxPixels / 1000000, ImageBoxes.MaxPixelSide);
                        return null;
                    }
                    var gif = image.RawFormat.Guid == ImageFormat.Gif.Guid;
                    // A GIF has no camera to say how it was held.
                    if (!gif) Upright(image);
                    if (image.Width < 1 || image.Height < 1)
                    {
                        problem = T.Get("images.notPicture");
                        return null;
                    }
                    var fileFrames = gif ? FrameCount(image) : 1;
                    var still = fileFrames > 1 ? PictureMotion.StillReason(image.Width, image.Height, fileFrames) : "";
                    problem = "";
                    if (fileFrames > 1 && still.Length == 0 && PictureMotion.KeptAnimated(image.Width, image.Height, fileFrames) is { } kept)
                    {
                        var animated = Frames(image, fileFrames, kept.width, kept.height);
                        if (animated != null)
                        {
                            shrunk = kept.width != image.Width || kept.height != image.Height;
                            return animated;
                        }
                        still = "broken";
                    }
                    if (gif && fileFrames > 1) image.SelectActiveFrame(FrameDimension.Time, 0);
                    var (w, h) = ImageBoxes.Kept(image.Width, image.Height);
                    shrunk = w != image.Width || h != image.Height;
                    return new Source(new[] { Scale(image, w, h, rough: false) }, new[] { 0 }, still, fileFrames);
                }
            }
            // What GDI+ throws for a file it cannot read (its statuses as .NET exceptions).
            catch (Exception e) when (e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidOperationException
                                      || e is NotImplementedException || e is OverflowException || e is IOException)
            {
                shrunk = false;
                problem = T.Get("images.notPicture");
                return null;
            }
        }

        /// <summary>Every frame of an animated GIF at a size, with its delays; null when a frame cannot be read (its first is shown then).</summary>
        private static Source? Frames(Image image, int count, int w, int h)
        {
            const int delayTag = 0x5100;
            var delays = PictureMotion.Delays(Array.IndexOf(image.PropertyIdList, delayTag) >= 0 ? image.GetPropertyItem(delayTag)?.Value : null, count);
            var frames = new Bitmap[count];
            var made = 0;
            try
            {
                for (; made < count; made++)
                {
                    image.SelectActiveFrame(FrameDimension.Time, made);
                    frames[made] = Scale(image, w, h, rough: false);
                }
                return new Source(frames, delays, "", count);
            }
            catch (Exception e) when (e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidOperationException)
            {
                for (var i = 0; i < made; i++) frames[i].Dispose();
                return null;
            }
        }

        /// <summary>The frames of a GIF in time (1 for a still one).</summary>
        private static int FrameCount(Image image)
        {
            foreach (var dimension in image.FrameDimensionsList)
                if (dimension == FrameDimension.Time.Guid) return Math.Max(1, image.GetFrameCount(FrameDimension.Time));
            return 1;
        }

        /// <summary>Whether GDI+ read a PNG, a JPEG, a BMP or a GIF.</summary>
        private static bool IsReadable(ImageFormat format)
        {
            var kind = format.Guid;
            return kind == ImageFormat.Png.Guid || kind == ImageFormat.Jpeg.Guid || kind == ImageFormat.Bmp.Guid || kind == ImageFormat.Gif.Guid;
        }

        /// <summary>Turns a photo the way its camera says it was held (the EXIF orientation), as picture viewers show it.</summary>
        private static void Upright(Image image)
        {
            const int orientationTag = 0x0112;
            if (Array.IndexOf(image.PropertyIdList, orientationTag) < 0) return;
            var item = image.GetPropertyItem(orientationTag);
            var value = item?.Value;
            if (value == null || value.Length < 2) return;
            RotateFlipType turn;
            switch (BitConverter.ToUInt16(value, 0))
            {
                case 2: turn = RotateFlipType.RotateNoneFlipX; break;
                case 3: turn = RotateFlipType.Rotate180FlipNone; break;
                case 4: turn = RotateFlipType.Rotate180FlipX; break;
                case 5: turn = RotateFlipType.Rotate90FlipX; break;
                case 6: turn = RotateFlipType.Rotate90FlipNone; break;
                case 7: turn = RotateFlipType.Rotate270FlipX; break;
                case 8: turn = RotateFlipType.Rotate270FlipNone; break;
                default: return;
            }
            image.RotateFlip(turn);
        }
    }
}
