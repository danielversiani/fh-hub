using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// Reads the game's screen about once a second while a context box could show (ADR-0025, item 4):
    /// in the menus, with the game in front. The capture lives only in memory, and the app's own
    /// boxes are blanked out of it before reading: otherwise the box would read itself (its lime
    /// stripe looked like the chosen card's frame, and the car it showed stuck, 2026-11-27).
    /// </summary>
    internal sealed class ScreenWatcher : IDisposable
    {
        public const int IntervalMs = 1000;
        /// <summary>A screen read stays valid this long without a new reading.</summary>
        public const int StaleMs = 2500;

        private readonly OcrReader _ocr = new OcrReader();
        private readonly CatalogStore _catalog;
        private readonly GarageStore _garage;
        private readonly Func<Packet?> _lastCar;
        private readonly Thread _thread;
        private volatile bool _running = true;
        private Rectangle? _request;
        private IReadOnlyList<Rectangle> _masks = new Rectangle[0];
        private DateTime _learnedFromSaveAt = DateTime.MinValue;
        private readonly object _lock = new object();
        private ScreenContext? _state;
        private DateTime _stateAt = DateTime.MinValue;

        public ScreenWatcher(CatalogStore catalog, GarageStore garage, Func<Packet?> lastCar)
        {
            _catalog = catalog;
            _garage = garage;
            _lastCar = lastCar;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Screen reading", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        public bool Available => _ocr.Available;

        /// <summary>
        /// Set by the overlay each tick: the game's screen to read (or null to stop reading), and where
        /// the app's boxes are on the screen.
        /// </summary>
        public void Want(Rectangle? screen, IReadOnlyList<Rectangle>? masks = null)
        {
            lock (_lock)
            {
                _request = screen;
                _masks = masks ?? new Rectangle[0];
            }
        }

        /// <summary>The last car a screen showed, however long ago (for the notes window).</summary>
        public Core.Catalog.CatalogCar? LastCar { get; private set; }

        /// <summary>The last screen read, or null when none is recent.</summary>
        public ScreenContext? State
        {
            get
            {
                lock (_lock) return (DateTime.UtcNow - _stateAt).TotalMilliseconds <= StaleMs ? _state : null;
            }
        }

        private void Loop()
        {
            while (_running)
            {
                var started = DateTime.UtcNow;
                Rectangle? screen;
                IReadOnlyList<Rectangle> masks;
                lock (_lock)
                {
                    screen = _request;
                    masks = _masks;
                }
                if (screen.HasValue && _ocr.Available)
                {
                    try
                    {
                        var context = ReadOnce(screen.Value, masks);
                        if (context.Car != null) LastCar = context.Car;
                        lock (_lock)
                        {
                            _state = context;
                            _stateAt = DateTime.UtcNow;
                        }
                    }
                    catch (Exception e) when (e is ExternalException || e is ArgumentException || e is InvalidOperationException || e is COMException)
                    {
                        // The screen could not be copied (a secure desktop, a mode change): try again later.
                    }
                }
                var wait = IntervalMs - (int)(DateTime.UtcNow - started).TotalMilliseconds;
                Thread.Sleep(Math.Max(100, wait));
            }
        }

        private ScreenContext ReadOnce(Rectangle screen, IReadOnlyList<Rectangle> masks)
        {
            using (var shot = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(shot))
                {
                    g.CopyFromScreen(screen.Location, Point.Empty, screen.Size, CopyPixelOperation.SourceCopy);
                    // The app's own boxes, if the capture took them, are not the game.
                    using (var black = new SolidBrush(Color.Black))
                        foreach (var m in masks) g.FillRectangle(black, m.X - screen.X, m.Y - screen.Y, m.Width, m.Height);
                }
                var pixels = Pixels(shot, out var stride);
                var catalog = _catalog.Catalog;
                if (catalog != null && (DateTime.UtcNow - _learnedFromSaveAt).TotalSeconds >= 30)
                {
                    _garage.View();
                    _garage.LearnFromSave(catalog);
                    _learnedFromSaveAt = DateTime.UtcNow;
                }
                var context = Read(_ocr, pixels, screen.Width, screen.Height, stride, catalog, _garage.View());
                if (catalog != null && LearnCurrentCar(context.Info, catalog))
                    context = ScreenContext.Build(context.Info, catalog, _garage.View());
                return context;
            }
        }

        /// <summary>
        /// The top bar names the current car, and the Data Out said which number was driven last: when
        /// the class and the PI agree too, that number is that car (ADR-0025, item 5).
        /// </summary>
        private bool LearnCurrentCar(ScreenInfo info, TuneCatalog catalog)
        {
            if (info.CurrentText.Length == 0 || !info.CurrentPi.HasValue) return false;
            var last = _lastCar();
            // 9999 is the made-up car of "Test without the game".
            if (last == null || last.CarOrdinal == 9999) return false;
            if (Packet.ClassName(last.CarClass) != info.CurrentClass || last.CarPerformanceIndex != info.CurrentPi.Value) return false;
            var car = catalog.FindCar(info.CurrentYear, info.CurrentText);
            if (car == null || _garage.View().Ordinals.CarOf(last.CarOrdinal) == car.id) return false;
            _garage.Learn(last.CarOrdinal, car.id);
            return true;
        }

        /// <summary>One reading of a picture: the lime frame, the OCR, the screen's rules, the catalog and the garage.</summary>
        public static ScreenContext Read(OcrReader ocr, byte[] bgra, int width, int height, int stride, TuneCatalog? catalog, GarageView? garage = null)
        {
            var highlight = Highlight.Find(bgra, width, height, stride);
            var lines = ocr.Read(stride == width * 4 ? bgra : Repack(bgra, width, height, stride), width, height);
            var info = ScreenParser.Read(lines, width, height, highlight);
            return ScreenContext.Build(info, catalog, garage);
        }

        private static byte[] Pixels(Bitmap bitmap, out int stride)
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                stride = Math.Abs(data.Stride);
                var bytes = new byte[stride * bitmap.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                // The screen has no transparency: make every pixel opaque for the OCR.
                for (var i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
                return bytes;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        private static byte[] Repack(byte[] bgra, int width, int height, int stride)
        {
            var tight = new byte[width * height * 4];
            for (var y = 0; y < height; y++) Buffer.BlockCopy(bgra, y * stride, tight, y * width * 4, width * 4);
            return tight;
        }

        public void Dispose()
        {
            _running = false;
        }
    }
}
