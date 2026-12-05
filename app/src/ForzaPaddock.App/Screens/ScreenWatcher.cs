using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// Looks at the game's screen about once a second while a context box could show (ADR-0025, item
    /// 4): in the menus, with the game in front. The picture lives only in memory. It is read only
    /// when there is something new in it.
    ///
    /// The app's own boxes must not be read: their lime stripe looked like the chosen card's frame,
    /// and the car shown stuck (2026-11-27). Nor can they hide the game from the app, or they blink
    /// (2026-12-01). So the game is read behind them (<see cref="SeeThrough"/>). Where Windows cannot
    /// do that, they are blanked out, and what was read before they came up stays.
    /// </summary>
    internal sealed class ScreenWatcher : IDisposable
    {
        public const int IntervalMs = 1000;
        /// <summary>After a reading worse than what is shown, the next one comes sooner.</summary>
        public const int UnsureMs = 350;
        /// <summary>A screen with nothing new is read again after this long anyway: the change may be behind a box.</summary>
        public const int RereadMs = 3000;
        /// <summary>What was read stays valid this long when the screen cannot be looked at (a busy PC).</summary>
        public const int StaleMs = 5000;

        private readonly OcrReader _ocr = new OcrReader();
        private readonly CatalogStore _catalog;
        private readonly GarageStore _garage;
        private readonly Func<Packet?> _lastCar;
        private readonly Thread _thread;
        private volatile bool _running = true;
        private Rectangle? _request;
        private IReadOnlyList<OwnBox> _boxes = new OwnBox[0];
        private DateTime _learnedFromSaveAt = DateTime.MinValue;
        // Only the reading thread uses these: what is shown, and the picture last read.
        private readonly ScreenHold _hold = new ScreenHold();
        private ScreenLook? _look;
        private DateTime _readAt = DateTime.MinValue;
        private byte[] _pixels = new byte[0];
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

        /// <summary>The upcoming races box's data: every screen read is also looked at for a championship (ADR-0030).</summary>
        public RacesWatch? Races { get; set; }

        /// <summary>
        /// Set by the overlay each tick: the game's screen to read (or null to stop reading), and the
        /// app's boxes on the screen.
        /// </summary>
        public void Want(Rectangle? screen, IReadOnlyList<OwnBox>? boxes = null)
        {
            lock (_lock)
            {
                _request = screen;
                _boxes = boxes ?? new OwnBox[0];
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
                IReadOnlyList<OwnBox> boxes;
                lock (_lock)
                {
                    screen = _request;
                    boxes = _boxes;
                    if (!screen.HasValue) _state = null;
                }
                if (!screen.HasValue)
                {
                    _hold.Clear();
                    _look = null;
                }
                else if (_ocr.Available)
                {
                    try
                    {
                        var context = ReadOnce(screen.Value, boxes);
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
                var interval = _hold.Unsure ? UnsureMs : IntervalMs;
                Thread.Sleep(Math.Max(100, interval - (int)(DateTime.UtcNow - started).TotalMilliseconds));
            }
        }

        private ScreenContext ReadOnce(Rectangle screen, IReadOnlyList<OwnBox> boxes)
        {
            var catalog = _catalog.Catalog;
            if (catalog != null && (DateTime.UtcNow - _learnedFromSaveAt).TotalSeconds >= 30)
            {
                _garage.View();
                _garage.LearnFromSave(catalog);
                _learnedFromSaveAt = DateTime.UtcNow;
            }
            var stride = Picture(screen, boxes, out var look, out var isNew);
            if (!isNew) return _hold.Refresh(ScreenContext.Build(_hold.Shown!.Info, catalog, _garage.View()));
            _look = look;
            _readAt = DateTime.UtcNow;
            var context = Read(_ocr, _pixels, screen.Width, screen.Height, stride, catalog, _garage.View(), Races);
            if (catalog != null && LearnCurrentCar(context.Info, catalog))
                context = ScreenContext.Build(context.Info, catalog, _garage.View());
            return _hold.Take(context);
        }

        /// <summary>
        /// Puts in <see cref="_pixels"/> a picture of the game without the app's boxes, and says whether
        /// it is worth reading. Returns the bytes in each of its rows.
        /// </summary>
        private int Picture(Rectangle screen, IReadOnlyList<OwnBox> boxes, out ScreenLook look, out bool isNew)
        {
            using (var shot = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(shot))
            {
                void Copy() => g.CopyFromScreen(screen.Location, Point.Empty, screen.Size, CopyPixelOperation.SourceCopy);
                List<Core.Screens.Box> Blank(IEnumerable<OwnBox> which)
                {
                    var areas = new List<Core.Screens.Box>();
                    using (var black = new SolidBrush(Color.Black))
                    {
                        foreach (var box in which)
                        {
                            var r = new Rectangle(box.Bounds.X - screen.X, box.Bounds.Y - screen.Y, box.Bounds.Width, box.Bounds.Height);
                            g.FillRectangle(black, r);
                            areas.Add(new Core.Screens.Box(r.X, r.Y, r.Width, r.Height));
                        }
                    }
                    return areas;
                }
                Copy();
                var covered = Blank(boxes);
                var stride = Pixels(shot, ref _pixels);
                look = ScreenLook.Of(_pixels, screen.Width, screen.Height, stride, covered);
                var still = _hold.Shown != null && !_hold.Unsure && look.AddsNothingTo(_look);
                isNew = !still || (DateTime.UtcNow - _readAt).TotalMilliseconds >= RereadMs;
                var through = boxes.Where(b => b.SeeThrough).ToList();
                if (!isNew || through.Count == 0) return stride;

                if (SeeThrough.Copy(through, Copy))
                {
                    // The boxes that are not read through stay blanked out.
                    covered = Blank(boxes.Where(b => !b.SeeThrough));
                    stride = Pixels(shot, ref _pixels);
                    look = ScreenLook.Of(_pixels, screen.Width, screen.Height, stride, covered);
                }
                else if (still)
                {
                    // With the boxes blanked out it would only show less than what was already read.
                    isNew = false;
                }
                return stride;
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

        /// <summary>
        /// One reading of a picture: the lime frame, the OCR, the screen's rules, the catalog and the
        /// garage; and the championship screens, for the upcoming races box.
        /// </summary>
        public static ScreenContext Read(OcrReader ocr, byte[] bgra, int width, int height, int stride, TuneCatalog? catalog, GarageView? garage = null, RacesWatch? races = null)
        {
            var highlight = Highlight.Find(bgra, width, height, stride);
            var lines = ocr.Read(stride == width * 4 ? bgra : Repack(bgra, width, height, stride), width, height);
            races?.Screen(lines, bgra, width, height, stride);
            var info = ScreenParser.Read(lines, width, height, highlight);
            return ScreenContext.Build(info, catalog, garage);
        }

        /// <summary>Copies the picture's pixels to <paramref name="bytes"/>, kept from one picture to the next.</summary>
        private static int Pixels(Bitmap bitmap, ref byte[] bytes)
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var stride = Math.Abs(data.Stride);
                if (bytes.Length != stride * bitmap.Height) bytes = new byte[stride * bitmap.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                // The screen has no transparency: make every pixel opaque for the OCR.
                for (var i = 3; i < bytes.Length; i += 4) bytes[i] = 255;
                return stride;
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
