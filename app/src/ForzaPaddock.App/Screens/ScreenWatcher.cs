using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// Something else that looks at each screen read, on the reading thread (the owner's sheet mode,
    /// ADR-0033): the OCR lines, the picture and what the screen's rules made of them.
    /// </summary>
    internal interface IScreenSink
    {
        /// <summary>Whether it wants the screens now.</summary>
        bool On { get; }

        void Screen(OcrReader ocr, IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride, Box? highlight, ScreenContext context);
    }

    /// <summary>
    /// Looks at the game's screen about once a second while a context box could show (ADR-0025, item
    /// 4): in the menus, with the game in front. The picture lives only in memory. It is read only
    /// when there is something new in it.
    ///
    /// The app's own boxes must not be read: their lime stripe looked like the chosen card's frame,
    /// and the car shown stuck (2026-11-27). Nor can they hide the game from the app, or they blink
    /// (2026-12-01). So the game is read behind them (<see cref="SeeThrough"/>). Where Windows cannot
    /// do that, they are blanked out, and what was read before they came up stays.
    ///
    /// On a car list (2026-12-12) the highlighted card is looked at every 0.4 s and read alone when it
    /// changed, so the card highlighted when the list goes away is known: the car picked, whose new
    /// number the Data Out sends next (<see cref="CarChoice"/>).
    /// </summary>
    internal sealed class ScreenWatcher : IDisposable
    {
        public const int IntervalMs = 1000;
        /// <summary>After a reading worse than what is shown, the next one comes sooner.</summary>
        public const int UnsureMs = 350;
        /// <summary>On a car list, the highlighted card is looked at this often (and read alone only when it changed).</summary>
        public const int CardMs = 400;
        /// <summary>A screen with nothing new is read again after this long anyway: the change may be behind a box.</summary>
        public const int RereadMs = 3000;
        /// <summary>What was read stays valid this long when the screen cannot be looked at (a busy PC).</summary>
        public const int StaleMs = 5000;

        private readonly OcrReader _ocr = new OcrReader();
        private readonly CatalogStore _catalog;
        private readonly GarageStore _garage;
        private readonly Thread _thread;
        private readonly CarsLog _log = new CarsLog(off: false);
        private volatile bool _running = true;
        private Rectangle? _request;
        private IReadOnlyList<OwnBox> _boxes = new OwnBox[0];
        private DateTime _learnedFromSaveAt = DateTime.MinValue;
        // Only the reading thread uses these: what is shown, and the picture last read.
        private readonly ScreenHold _hold = new ScreenHold();
        private ScreenLook? _look;
        private DateTime _readAt = DateTime.MinValue;
        private byte[] _pixels = new byte[0];
        // On a car list (the reading thread's): the frame of the card read last, the card as it looked, and what it said.
        private Box? _frame;
        private ScreenLook? _cardLook;
        private ScreenInfo? _cardInfo;
        // A look at the card copies only a band of the screen around it, into this picture and these pixels, kept from look to look.
        private Bitmap? _bandShot;
        private byte[] _bandPixels = new byte[0];
        private readonly object _lock = new object();
        private ScreenContext? _state;
        private DateTime _stateAt = DateTime.MinValue;
        // Which car is about to be driven: the reading thread tells it the menus, the window's thread the packets.
        private readonly CarChoice _choice = new CarChoice();
        private readonly object _choiceLock = new object();
        // The reading thread's last line of each kind in the log, not repeated within a minute.
        private readonly Dictionary<string, (string text, DateTime at)> _logged = new Dictionary<string, (string, DateTime)>();

        public ScreenWatcher(CatalogStore catalog, GarageStore garage)
        {
            _catalog = catalog;
            _garage = garage;
            _garage.Log = Note;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Screen reading", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        public bool Available => _ocr.Available;

        /// <summary>The upcoming races box's data: every screen read is also looked at for a championship (ADR-0030).</summary>
        public RacesWatch? Races { get; set; }

        /// <summary>The owner's sheet mode (ADR-0033), in his edition only.</summary>
        public IScreenSink? Sheet { get; set; }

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

        /// <summary>A line for the cars log (diagnostics\cars-&lt;date&gt;.txt): site car ids and numbers only.</summary>
        private void Note(string text) => _log.Note(text);

        /// <summary>The same, not repeated: a line of this kind saying the same as the last one within a minute is left out (reading thread).</summary>
        private void Note(string kind, string text, DateTime at)
        {
            if (_logged.TryGetValue(kind, out var last) && last.text == text && at - last.at < TimeSpan.FromMinutes(1)) return;
            _logged[kind] = (text, at);
            Note(text);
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
                    // Out of the menus (the car driven, the game behind): a car list up until now is gone.
                    LeftGrid(started);
                }
                else if (_ocr.Available)
                {
                    // A look: a card counts only when the look just before saw it (one that failed saw nothing).
                    lock (_choiceLock) _choice.Look();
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
                // A championship screen not read whole is read again sooner, like an unsure reading; a car list's card often.
                var interval = _hold.Unsure || (Races?.Eager ?? false) ? UnsureMs : _frame.HasValue ? CardMs : IntervalMs;
                Thread.Sleep(Math.Max(100, interval - (int)(DateTime.UtcNow - started).TotalMilliseconds));
            }
            _bandShot?.Dispose();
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
            // When the screen is copied, after the save's reading: what the card's look saw is from then.
            var at = DateTime.UtcNow;
            // On a car list, between whole readings: only the highlighted card.
            if (_frame.HasValue && _cardInfo != null && _hold.Shown != null && catalog != null && (at - _readAt).TotalMilliseconds < RereadMs)
            {
                var card = ReadCardAlone(screen, boxes, catalog, at);
                if (card != null) return card;
            }
            var stride = Picture(screen, boxes, out var look, out var isNew, out var covered);
            if (!isNew)
            {
                if (_frame.HasValue)
                    lock (_choiceLock) _choice.CardStill(at);
                return _hold.Refresh(ScreenContext.Build(_hold.Shown!.Info, catalog, _garage.View()));
            }
            _look = look;
            _readAt = DateTime.UtcNow;
            var context = Read(_ocr, _pixels, screen.Width, screen.Height, stride, catalog, _garage.View(), Races, out var lines, out var highlight);
            if (catalog != null)
            {
                if (context.Car == null && context.Info.Kind == ScreenKind.Tunes && context.Info.ModelMissing
                    && _chosen != null && DateTime.UtcNow - _chosenAt <= ChosenFor)
                {
                    // The model was not read ("M3"): the card chosen just before helps between cars of that year and make.
                    context.Info.ChosenCar = _chosen;
                    context = ScreenContext.Build(context.Info, catalog, _garage.View());
                }
                // Only a framed card: without the frame a car grid names the top bar's car, the one driven.
                if (context.Info.Kind == ScreenKind.CarList && context.Info.Card.HasValue)
                {
                    if (context.Car != null)
                    {
                        _chosen = context.Car.id;
                        _chosenAt = DateTime.UtcNow;
                    }
                    _frame = context.Info.Card;
                    _cardLook = ScreenLook.OfPart(_pixels, screen.Width, screen.Height, stride, context.Info.Card.Value, covered);
                    _cardInfo = context.Info;
                }
                else
                {
                    _frame = null;
                    _cardInfo = null;
                }
                Noticed(context, catalog, at, whole: true, "whole screen");
                // A car taken from the card chosen before (the model not read) is a hint: it teaches no number.
                if (context.Car != null && context.Info.Kind == ScreenKind.Tunes && !context.CarFromHint
                    && _garage.LearnFromTuneScreen(context.Car.id, context.Info.TuneName, context.Info.TuneCreator, catalog))
                {
                    var view = _garage.View();
                    context = ScreenContext.Build(context.Info, catalog, view);
                    Note("tunes screen " + context.Car!.id + ": number " + view.Ordinals.OrdinalOf(context.Car.id) + " learned (screen)");
                }
            }
            var sheet = Sheet;
            if (sheet != null && sheet.On) sheet.Screen(_ocr, lines, _pixels, screen.Width, screen.Height, stride, highlight, context);
            return _hold.Take(context);
        }

        /// <summary>
        /// On a car list: the highlighted card only, every <see cref="CardMs"/>. Only a band of the screen
        /// around it is copied (<see cref="Band"/>; review of 2026-12-12: a copy of the whole 3440 x 1440 game
        /// every 0.4 s, with OBS running). The same card in the same frame is not read again; another one is
        /// read alone, larger (a crop costs a fraction of the whole screen). Null when the whole screen must
        /// say what is there: the frame gone, out of the band or of another size (another screen's list), or
        /// a card the crop did not name.
        /// </summary>
        private ScreenContext? ReadCardAlone(Rectangle screen, IReadOnlyList<OwnBox> boxes, TuneCatalog catalog, DateTime at)
        {
            var band = Band(screen, _frame!.Value);
            var stride = CardPicture(screen, boxes, band, _frame.Value, out var covered);
            // The frame's sizes are the whole screen's: a card is a share of its height.
            var inBand = Highlight.Find(_bandPixels, band.Width, band.Height, stride, screen.Width, screen.Height);
            if (inBand == null) return null;
            var found = new Box(inBand.Value.X + band.X, inBand.Value.Y + band.Y, inBand.Value.Width, inBand.Value.Height);
            // The cards of a car list are all of one size.
            if (!SameSize(found, _frame.Value)) return null;
            var look = ScreenLook.OfPart(_bandPixels, band.Width, band.Height, stride, inBand.Value, covered);
            if (Near(found, _frame.Value) && look.AddsNothingTo(_cardLook))
            {
                lock (_choiceLock) _choice.CardStill(at);
                return _hold.Refresh(ScreenContext.Build(_hold.Shown!.Info, catalog, _garage.View()));
            }
            var watch = Stopwatch.StartNew();
            var lines = _ocr.ReadPart(_bandPixels, band.Width, band.Height, stride, inBand.Value);
            // The top bar is the car driven: it stays as the whole screen read it last.
            var info = new ScreenInfo
            {
                Kind = ScreenKind.CarList,
                Card = found,
                CurrentYear = _cardInfo!.CurrentYear,
                CurrentText = _cardInfo.CurrentText,
                CurrentClass = _cardInfo.CurrentClass,
                CurrentPi = _cardInfo.CurrentPi,
            };
            if (!ScreenParser.ReadCard(lines, info)) info.CardUnread = true;
            var context = ScreenContext.Build(info, catalog, _garage.View());
            // Not named alone: the whole screen tells whether it is still a car list, and reads the card its way.
            if (context.Car == null) return null;
            _frame = found;
            _cardLook = look;
            _cardInfo = info;
            _chosen = context.Car.id;
            _chosenAt = DateTime.UtcNow;
            Noticed(context, catalog, at, whole: false, "card alone, " + watch.ElapsedMilliseconds + " ms");
            return _hold.Take(context);
        }

        /// <summary>The same frame, give or take the pixels a capture moves it by.</summary>
        private static bool Near(Box a, Box b) =>
            Math.Abs(a.X - b.X) <= 4 && Math.Abs(a.Y - b.Y) <= 4 && Math.Abs(a.Width - b.Width) <= 4 && Math.Abs(a.Height - b.Height) <= 4;

        private static bool SameSize(Box a, Box b) =>
            Math.Abs(a.Width - b.Width) <= Math.Max(4, b.Width * 0.06) && Math.Abs(a.Height - b.Height) <= Math.Max(4, b.Height * 0.06);

        /// <summary>
        /// What a reading says of the car about to be driven (<see cref="CarChoice"/>): the top bar's car (the
        /// whole screen only), the highlighted card or the car list gone, and the tunes screen's car.
        /// </summary>
        private void Noticed(ScreenContext context, TuneCatalog catalog, DateTime at, bool whole, string how)
        {
            var info = context.Info;
            var lines = new List<(string kind, string text)>();
            // The top bar is read with the whole screen only (the card alone keeps the last one).
            var top = whole && info.CurrentText.Length > 0 && info.CurrentPi.HasValue ? catalog.FindCar(info.CurrentYear, info.CurrentText) : null;
            lock (_choiceLock)
            {
                if (top != null)
                {
                    var car = new MenuCar(top.id, info.CurrentClass, info.CurrentPi!.Value, at);
                    _choice.TopBar(car);
                    lines.Add(("top", "top bar " + car));
                }
                if (info.Kind == ScreenKind.CarList && info.Card.HasValue)
                {
                    var card = context.Car != null && info.CardPi.HasValue ? new MenuCar(context.Car.id, info.CardClass, info.CardPi.Value, at) : null;
                    _choice.Card(card, at);
                    var said = card != null ? card.ToString()
                        : context.Car != null ? context.Car.id + ", PI not read"
                        : "not named" + (info.CardPi.HasValue ? " (" + (info.CardClass ?? "?") + " " + info.CardPi.Value + ")" : "") + (info.ModelMissing ? ", model not read" : "");
                    lines.Add(("card", "car list: card " + said + " (" + how + ")"));
                }
                else
                {
                    var left = _choice.GridLeft(at);
                    if (left != null) lines.Add(("left", "car list gone: " + left));
                }
                if (info.Kind == ScreenKind.Tunes && context.Car != null && !context.CarFromHint)
                {
                    lines.Add(("tunes", "tunes screen " + context.Car.id));
                    var dropped = _choice.TunesScreen(context.Car.id, at);
                    if (dropped != null) lines.Add(("drop", dropped));
                }
            }
            foreach (var (kind, text) in lines) Note(kind, text, at);
        }

        /// <summary>No screen is read now: a car list up until then is gone.</summary>
        private void LeftGrid(DateTime at)
        {
            _frame = null;
            _cardInfo = null;
            string? left;
            lock (_choiceLock) left = _choice.GridLeft(at);
            if (left != null) Note("car list gone (screen not read now): " + left);
        }

        /// <summary>
        /// Every fresh packet with a car (from the window's thread): a new number right after a car list is
        /// the car picked there, linked at once, and never the car of the number before (a model has one
        /// number); the same number is the same car, linked from the top bar once it moves
        /// (<see cref="CarChoice"/>, <see cref="CarOrdinals.Learn"/>). The link and the log are written on a
        /// pool thread.
        /// </summary>
        public void Packet(Packet p)
        {
            if (!p.HasCar) return;
            CarDecision? decision;
            lock (_choiceLock)
                decision = _choice.Packet(p.CarOrdinal, Core.Telemetry.Packet.ClassName(p.CarClass), p.CarPerformanceIndex, p.SpeedKmh, DateTime.UtcNow,
                                          ordinal => _garage.LinkOf(ordinal)?.CarId);
            if (decision == null) return;
            ThreadPool.QueueUserWorkItem(_ => Apply(decision));
        }

        private void Apply(CarDecision decision)
        {
            if (decision.CarId == null)
            {
                Note(decision.Why + " -> nothing learned");
                return;
            }
            // Linked meanwhile (a link of the number before still being written when the packet came).
            if (decision.Before != 0 && decision.Before != decision.Ordinal && _garage.LinkOf(decision.Before)?.CarId == decision.CarId)
            {
                Note(decision.Why + " -> nothing learned: the car of number " + decision.Before + ", the one driven before");
                return;
            }
            _garage.Learn(decision.Ordinal, decision.CarId, decision.Source, decision.Agreed, out var why);
            Note(decision.Why + " -> " + why);
        }

        /// <summary>The car of the last card read on a car grid, and when (only the reading thread uses them).</summary>
        private string? _chosen;
        private DateTime _chosenAt;
        /// <summary>The tunes screen takes the card chosen this long before as a hint.</summary>
        private static readonly TimeSpan ChosenFor = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Puts in <see cref="_pixels"/> a picture of the game without the app's boxes, and says whether
        /// it is worth reading. Returns the bytes in each of its rows; <paramref name="covered"/> is what
        /// still hides the game (the boxes blanked out).
        /// </summary>
        private int Picture(Rectangle screen, IReadOnlyList<OwnBox> boxes, out ScreenLook look, out bool isNew, out List<Box> covered)
        {
            using (var shot = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(shot))
            {
                void Copy() => g.CopyFromScreen(screen.Location, Point.Empty, screen.Size, CopyPixelOperation.SourceCopy);
                Copy();
                covered = Blank(g, screen.Location, boxes);
                var stride = Pixels(shot, ref _pixels, opaque: true);
                look = ScreenLook.Of(_pixels, screen.Width, screen.Height, stride, covered);
                var still = _hold.Shown != null && !_hold.Unsure && look.AddsNothingTo(_look);
                isNew = !still || (DateTime.UtcNow - _readAt).TotalMilliseconds >= RereadMs;
                var through = boxes.Where(b => b.SeeThrough).ToList();
                if (!isNew || through.Count == 0) return stride;

                if (SeeThrough.Copy(through, Copy))
                {
                    // The boxes that are not read through stay blanked out.
                    covered = Blank(g, screen.Location, boxes.Where(b => !b.SeeThrough));
                    stride = Pixels(shot, ref _pixels, opaque: true);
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
        /// The part of the screen a look at the card copies: the frame and a card and a quarter more on each
        /// side, so the next card in any direction is in it; a frame farther off (a page scrolled) is read with
        /// the whole screen. Its corner is on even pixels, the columns and rows <see cref="Highlight.Find(byte[], int, int, int)"/>
        /// looks at on the whole screen, so the frame is found at the same place in both.
        /// </summary>
        private static Rectangle Band(Rectangle screen, Box frame)
        {
            var growX = 2 * (int)Math.Ceiling(frame.Width * 0.625);
            var growY = 2 * (int)Math.Ceiling(frame.Height * 0.625);
            var x0 = Math.Max(0, (int)frame.X - growX) & ~1;
            var y0 = Math.Max(0, (int)frame.Y - growY) & ~1;
            var x1 = Math.Min(screen.Width, (int)Math.Ceiling(frame.Right) + growX);
            var y1 = Math.Min(screen.Height, (int)Math.Ceiling(frame.Bottom) + growY);
            return new Rectangle(x0, y0, Math.Max(1, x1 - x0), Math.Max(1, y1 - y0));
        }

        /// <summary>
        /// The picture for a look at the highlighted card: the band around it (<see cref="Band"/>), into one
        /// picture kept from look to look (<see cref="_bandPixels"/>). Only the boxes over the card are read
        /// through: each look through takes a box out of what OBS and Moonlight capture for a moment, and the
        /// card is looked at every 0.4 s. The others are blanked out. The OCR of a card makes its own copy,
        /// so the pixels' transparency is left as it is.
        /// </summary>
        private int CardPicture(Rectangle screen, IReadOnlyList<OwnBox> boxes, Rectangle band, Box card, out List<Box> covered)
        {
            if (_bandShot == null || _bandShot.Width != band.Width || _bandShot.Height != band.Height)
            {
                _bandShot?.Dispose();
                _bandShot = new Bitmap(band.Width, band.Height, PixelFormat.Format32bppArgb);
            }
            var origin = new Point(screen.X + band.X, screen.Y + band.Y);
            using (var g = Graphics.FromImage(_bandShot))
            {
                void Copy() => g.CopyFromScreen(origin, Point.Empty, band.Size, CopyPixelOperation.SourceCopy);
                var over = new Rectangle((int)card.X + screen.X, (int)card.Y + screen.Y, (int)Math.Ceiling(card.Width), (int)Math.Ceiling(card.Height));
                var through = boxes.Where(b => b.SeeThrough && b.Bounds.IntersectsWith(over)).ToList();
                if (through.Count > 0 && SeeThrough.Copy(through, Copy))
                {
                    covered = Blank(g, origin, boxes.Where(b => !(b.SeeThrough && b.Bounds.IntersectsWith(over))));
                }
                else
                {
                    Copy();
                    covered = Blank(g, origin, boxes);
                }
                return Pixels(_bandShot, ref _bandPixels, opaque: false);
            }
        }

        /// <summary>Paints the boxes black in a picture whose corner is at <paramref name="origin"/> on the desktop; returns where they are in it.</summary>
        private static List<Box> Blank(Graphics g, Point origin, IEnumerable<OwnBox> which)
        {
            var areas = new List<Box>();
            using (var black = new SolidBrush(Color.Black))
            {
                foreach (var box in which)
                {
                    var r = new Rectangle(box.Bounds.X - origin.X, box.Bounds.Y - origin.Y, box.Bounds.Width, box.Bounds.Height);
                    g.FillRectangle(black, r);
                    areas.Add(new Box(r.X, r.Y, r.Width, r.Height));
                }
            }
            return areas;
        }

        /// <summary>
        /// One reading of a picture: the lime frame, the OCR, the screen's rules, the catalog and the
        /// garage; and the championship screens, for the upcoming races box.
        /// </summary>
        public static ScreenContext Read(OcrReader ocr, byte[] bgra, int width, int height, int stride, TuneCatalog? catalog, GarageView? garage = null, RacesWatch? races = null) =>
            Read(ocr, bgra, width, height, stride, catalog, garage, races, out _, out _);

        /// <summary>The same, also giving the OCR lines and the lime frame.</summary>
        public static ScreenContext Read(OcrReader ocr, byte[] bgra, int width, int height, int stride, TuneCatalog? catalog, GarageView? garage, RacesWatch? races,
                                         out IReadOnlyList<OcrLine> read, out Box? highlight)
        {
            highlight = Highlight.Find(bgra, width, height, stride);
            var lines = ocr.Read(stride == width * 4 ? bgra : Repack(bgra, width, height, stride), width, height);
            read = lines;
            var info = ScreenParser.Read(lines, width, height, highlight);
            races?.Screen(lines, bgra, width, height, stride, info.Kind, highlight);
            // The chosen card's name was missed: the card alone, larger (a short "M2" comes out so).
            if (info.CardUnread && info.Card.HasValue)
                ScreenParser.ReadCard(ocr.ReadPart(bgra, width, height, stride, info.Card.Value), info);
            return ScreenContext.Build(info, catalog, garage);
        }

        /// <summary>
        /// Copies the picture's pixels to <paramref name="bytes"/>, kept from one picture to the next. The
        /// whole screen's OCR wants them opaque; a look at the card does not.
        /// </summary>
        private static int Pixels(Bitmap bitmap, ref byte[] bytes, bool opaque)
        {
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var stride = Math.Abs(data.Stride);
                if (bytes.Length != stride * bitmap.Height) bytes = new byte[stride * bitmap.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                // The screen has no transparency: make every pixel opaque for the OCR.
                if (opaque)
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
