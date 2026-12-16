using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Obs;
using ForzaPaddock.App.Screens;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// Puts the boxes of the loaded preset over the game and shows or hides each one by itself,
    /// following the situation in the game (ADR-0025). While editing, every box shows and can be moved.
    /// </summary>
    internal sealed class OverlayManager : IDisposable
    {
        private readonly TelemetryHub _hub;
        private readonly GameWindow _game;
        private readonly ScreenWatcher? _screens;
        private readonly CatalogStore? _catalog;
        private readonly SpeedoStore? _speedo;
        private readonly DeltaBarStore? _deltaBar;
        // Windows' timers tick every 15.6 ms: a 33 ms timer fires every 47 ms (21 pictures a second). This
        // one runs at every tick and the boxes are drawn at every second one, about 32 a second.
        private readonly Timer _timer = new Timer { Interval = 15 };
        private int _beat;
        // The speedometers and the delta bar have their own, faster timer: their needle and numbers move
        // at the screen's rate (ADR-0025).
        private readonly Timer _fast = new Timer { Interval = 15 };
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        // Each speedometer, in slot order (2026-12-13: more than one).
        private readonly SpeedoBox[] _speedos;
        // What the delta bar shows on the screen and in OBS now, to draw it only when it changes.
        private string _deltaDrawn = "", _deltaObs = "";
        private float _deltaAspect;
        // Counts the ticks that draw the boxes: the slow boxes are drawn at every few (see EveryTicks).
        private int _round;
        // OBS: the pictures drawn for it, and whether a page watches the fast boxes now.
        private readonly Dictionary<BoxKind, Bitmap> _obsPictures = new Dictionary<BoxKind, Bitmap>();
        private bool _obsDelta;
        private readonly Dictionary<BoxPlacement, OverlayWindow> _windows = new Dictionary<BoxPlacement, OverlayWindow>();
        private readonly Lazy<Frame> _sample = new Lazy<Frame>(SampleFrame);
        // The controller is read only while a controller box that needs it can be drawn (2026-12-12, PadWanted).
        private readonly PadReaderHold _padReader = new PadReaderHold();
        private long _padNeededAt = long.MinValue / 2;

        /// <summary>How long the controller is still read once no box can draw it: a pause, a lap line or a quick look away never stops and starts it.</summary>
        private const long PadLingerMs = 5000;
        private Preset? _preset;
        private bool _loaded;
        private bool _editing;
        private int _ticks;
        // The edit grid (2026-12-15): its window, and the screen it and its magnet use (the boxes' screen, the game's).
        private readonly EditGrid _grid = new EditGrid();
        private Rectangle _gridScreen;

        public OverlayManager(TelemetryHub hub, GameWindow game, ScreenWatcher? screens = null, CatalogStore? catalog = null, SpeedoStore? speedo = null,
                              DeltaBarStore? deltaBar = null)
        {
            _hub = hub;
            _game = game;
            _screens = screens;
            _catalog = catalog;
            _speedo = speedo;
            _deltaBar = deltaBar;
            _speedos = SpeedoSlots.Kinds.Select(k => new SpeedoBox(k, _clock)).ToArray();
            _timer.Tick += (s, e) =>
            {
                if (++_beat % 2 == 0) Tick();
            };
            _timer.Start();
            _fast.Tick += (s, e) =>
            {
                DrawSpeedometers();
                DrawDeltaBar(force: false);
            };
            _fast.Start();
            if (speedo != null)
                speedo.Changed += () =>
                {
                    foreach (var s in _speedos) s.Drawn = s.ObsDrawn = "";
                };
            if (deltaBar != null) deltaBar.Changed += () => _deltaDrawn = _deltaObs = "";
        }

        /// <summary>Raised when a box was moved or resized while editing.</summary>
        public event EventHandler? Moved;

        public bool OnlyWithGameInFront { get; set; } = true;

        /// <summary>The boxes show on the screen (off: only in OBS).</summary>
        public bool OnScreen { get; set; } = true;

        /// <summary>The background the player chose for the standard boxes.</summary>
        public BoxStyle BoxStyle { get; set; } = BoxStyle.Standard();

        /// <summary>What the standard boxes show (the models) and when the slip box warns.</summary>
        public BoxOptions Options { get; set; } = new BoxOptions();

        /// <summary>The ghost radar's options.</summary>
        public GhostRadarDesign Radar { get; set; } = new GhostRadarDesign();

        /// <summary>The player's garage (car numbers learned, the save's tunes), for the car box.</summary>
        public GarageStore? Garage { get; set; }

        /// <summary>The upcoming races box's data (ADR-0030), or null.</summary>
        public Screens.RacesWatch? Races { get; set; }

        /// <summary>Raised when the player changed an option on a box itself (the races box's button): to save it.</summary>
        public event EventHandler? OptionsChanged;

        // The races box's button was clicked: drawn again at the next tick.
        private bool _racesDirty;

        private void ToggleOffMeta()
        {
            Options.racesOffMeta = !Options.racesOffMeta;
            _racesDirty = true;
            OptionsChanged?.Invoke(this, EventArgs.Empty);
            Tick();
        }

        /// <summary>The car box's data for the car driven, and when it was made.</summary>
        private sealed class CarEntry
        {
            public CarInfo Info = new CarInfo();
            public DateTime At;
            /// <summary>The garage's links when it was made: a car just learned shows at once.</summary>
            public int Links;
        }

        private volatile CarEntry? _car;
        private int _carBusy;

        /// <summary>
        /// What the car box says of a car: made on a pool thread (the save is read every few seconds) and
        /// again every 5 s, so a tune downloaded or a car learned shows soon; null until it is ready.
        /// </summary>
        private CarInfo? CarInfoFor(int ordinal)
        {
            var entry = _car;
            var garage = Garage;
            var stale = entry == null || entry.Info.Ordinal != ordinal || (DateTime.UtcNow - entry.At).TotalSeconds > 5
                || (garage != null && entry.Links != garage.LinksVersion);
            if (stale && garage != null && System.Threading.Interlocked.Exchange(ref _carBusy, 1) == 0)
            {
                var catalog = _catalog?.Catalog;
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        if (catalog != null && garage.View().Ordinals.CarOf(ordinal) == null) garage.LearnFromSave(catalog);
                        var links = garage.LinksVersion;
                        _car = new CarEntry { Info = CarInfo.Build(ordinal, garage.View(), catalog), At = DateTime.UtcNow, Links = links };
                    }
                    finally
                    {
                        _carBusy = 0;
                    }
                });
            }
            return entry != null && entry.Info.Ordinal == ordinal ? entry.Info : null;
        }

        /// <summary>The boxes as a layer for OBS, or null when it is off.</summary>
        public ObsServer? Obs { get; set; }

        /// <summary>The OBS canvas the boxes are drawn for (1920×1080 by default).</summary>
        public Size ObsSize { get; set; } = new Size(1920, 1080);

        public Preset? Preset
        {
            get => _preset;
            set
            {
                _preset = value;
                Rebuild();
            }
        }

        public bool Loaded
        {
            get => _loaded;
            set
            {
                _loaded = value;
                Tick();
            }
        }

        public bool Editing
        {
            get => _editing;
            set
            {
                _editing = value;
                foreach (var pair in _windows)
                {
                    pair.Value.Editing = value;
                    Place(pair.Key, pair.Value);
                }
                Tick();
            }
        }

        /// <summary>The owner's sheet mode is on (ADR-0033): the screen is read in the menus, boxes or not.</summary>
        public bool SheetReading { get; set; }

        /// <summary>The edit grid shows while the boxes are placed (the owner, 2026-12-15).</summary>
        public bool GridShown { get; private set; } = true;

        /// <summary>The magnet: a box dragged near a line lands on it (Alt held: no magnet).</summary>
        public bool SnapOn { get; private set; } = true;

        /// <summary>The grid's size in pixels (one of <see cref="GridSnap.SizeChoices"/>).</summary>
        public int GridSize { get; private set; } = GridSnap.DefaultSize;

        /// <summary>The edit grid's options (the Layout tab, the settings): the grid follows at once while editing.</summary>
        public void SetGrid(bool shown, bool snap, int size)
        {
            GridShown = shown;
            SnapOn = snap;
            GridSize = GridSnap.CleanSize(size);
            if (_editing) Tick();
        }

        /// <summary>
        /// Shows, draws again or hides the edit grid: only while editing, with the grid on and a box in the preset, over the
        /// boxes' screen (the game's: every box is placed on it).
        /// </summary>
        /// <returns>Whether the grid was just put on top: the boxes go over it at once.</returns>
        private bool UpdateGrid()
        {
            if (!_editing)
            {
                _grid.Hide();
                return false;
            }
            _gridScreen = _game.ScreenBounds;
            if (!GridShown || _windows.Count == 0)
            {
                _grid.Hide();
                return false;
            }
            return _grid.Show(_gridScreen, GridSize);
        }

        /// <summary>
        /// The magnet for a box being dragged or resized (<see cref="OverlayWindow.Snap"/>): onto the screen's centre lines
        /// and edges, the other boxes' edges and centres and, with the grid shown, its lines (<see cref="GridSnap"/>).
        /// </summary>
        private Rectangle SnapBox(OverlayWindow moving, Rectangle at, bool resizing)
        {
            if (!_editing || !SnapOn) return at;
            var screen = _gridScreen.Width > 0 ? _gridScreen : _game.ScreenBounds;
            var others = new List<SnapRect>(_windows.Count);
            foreach (var w in _windows.Values)
                if (!ReferenceEquals(w, moving) && w.Visible) others.Add(ToSnap(w.Bounds));
            var reach = GridSnap.Reach(screen.Height);
            var box = ToSnap(at);
            var landed = resizing
                ? GridSnap.Resize(box, ToSnap(screen), others, GridSize, GridShown, reach, moving.KeepAspect,
                                  Math.Max(moving.MinWidth, moving.MinimumSize.Width), moving.MinimumSize.Height)
                : GridSnap.Move(box, ToSnap(screen), others, GridSize, GridShown, reach);
            return Rectangle.FromLTRB(landed.Left, landed.Top, landed.Right, landed.Bottom);
        }

        private static SnapRect ToSnap(Rectangle r) => new SnapRect(r.Left, r.Top, r.Right, r.Bottom);

        private OverlayWindow? _notice;
        private readonly Timer _noticeTimer = new Timer { Interval = 2500 };

        /// <summary>
        /// A short notice over the game for 2.5 s (recording laps started or stopped by the keys), so the
        /// player knows without leaving the game.
        /// </summary>
        public void Notice(string text, bool on) => Notice(text, on ? Color.FromArgb(0xff, 0x4d, 0x4d) : Color.FromArgb(0x9a, 0xa1, 0xa9));

        /// <summary>
        /// The same notice with a dot of any colour (the owner's sheet mode: lime when it went well, amber when not), for
        /// <paramref name="milliseconds"/> (a preset chosen by its key: 1.5 s). Never takes the focus from the game.
        /// </summary>
        public void Notice(string text, Color dotColour, int milliseconds = 2500)
        {
            if (_notice == null)
            {
                _notice = new OverlayWindow();
                _noticeTimer.Tick += (s, e) =>
                {
                    _noticeTimer.Stop();
                    _notice?.Hide();
                };
            }
            var screen = _game.ScreenBounds;
            var scale = Math.Max(0.6f, screen.Height / 1080f);
            var width = (int)(440 * scale);
            var height = (int)(54 * scale);
            _notice.Bounds = new Rectangle(screen.Left + (screen.Width - width) / 2, screen.Top + (int)(screen.Height * 0.14f), width, height);
            _notice.Render((g, r) =>
            {
                BoxBackground.Paint(g, new RectangleF(0f, 0f, r.Width, r.Height), BoxStyle.Standard());
                var dot = r.Height * 0.3f;
                using (var b = new SolidBrush(dotColour))
                    g.FillEllipse(b, r.Height * 0.45f, (r.Height - dot) / 2f, dot, dot);
                using (var font = new Font("Segoe UI Semibold", r.Height * 0.34f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var format = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(text, font, Brushes.White, new RectangleF(r.Height * 0.45f + dot * 1.9f, 0f, r.Width - r.Height, r.Height), format);
            });
            if (!_notice.Visible) _notice.Show();
            _notice.KeepOnTop();
            _noticeTimer.Stop();
            _noticeTimer.Interval = Math.Max(100, milliseconds);
            _noticeTimer.Start();
        }

        /// <summary>Adds or removes a kind of box from the preset being edited.</summary>
        public void SetBox(BoxKind kind, bool present)
        {
            if (_preset == null) return;
            var existing = _preset.Find(kind);
            if (present && existing == null)
            {
                _preset.Boxes.Add(Preset.Placement(kind));
            }
            else if (!present && existing != null)
            {
                _preset.Boxes.Remove(existing);
            }
            Rebuild();
        }

        private void Rebuild()
        {
            foreach (var w in _windows.Values)
            {
                w.Hide();
                w.Dispose();
            }
            _windows.Clear();
            // A speedometer turned off lets go of its kept pictures.
            foreach (var speedo in _speedos)
                if (_preset?.Find(speedo.Kind) == null) speedo.Forget();
            if (_preset == null) return;
            foreach (var placement in _preset.Boxes.Where(b => b.KindValue.HasValue))
            {
                var window = new OverlayWindow { Editing = _editing, Snap = SnapBox };
                var key = placement;
                window.Placed += (s, e) => Remember(key, window);
                if (placement.KindValue == BoxKind.Races) window.HotClicked += (s, e) => ToggleOffMeta();
                _windows[placement] = window;
                Place(placement, window);
            }
            Tick();
        }

        /// <summary>A box's width and height in pixels on a canvas of this size (the screen, or OBS's).</summary>
        private Size SizeOn(BoxPlacement b, Size canvas)
        {
            var width = Math.Max(60, (int)Math.Round(b.Width * canvas.Width));
            var height = Math.Max(30, (int)Math.Round(b.Height * canvas.Height));
            // A speedometer keeps its design's shape: its height follows its width.
            if (b.KindValue is BoxKind kind && SpeedoSlots.Is(kind) && _speedo != null) return SpeedoSize(b, canvas, _speedo.DesignOf(SpeedoSlots.SlotOf(kind)).Aspect);
            // So does the delta bar, never narrower than its own minimum: half its design (DeltaBarPainter.MinWidth). It was
            // 30% of the screen's width until the owner found that too big for some players (2026-12-13).
            if (b.KindValue == BoxKind.Delta && _deltaBar != null)
            {
                // The floor is in the screen's pixels; another canvas (OBS) gets the same share of its width, so the bar
                // looks the same in both.
                var screenWidth = Math.Max(1, _game.ScreenBounds.Width);
                width = Math.Max(width, (int)Math.Round(DeltaBarPainter.MinWidth(_deltaBar.Design) * (double)canvas.Width / screenWidth));
                height = Math.Max(30, (int)Math.Round(width * _deltaBar.Design.Aspect));
            }
            return new Size(width, height);
        }

        /// <summary>
        /// A speedometer's width and height in pixels on a canvas of this size, for a design of this shape: its width
        /// from its place, its height from the width (also for --perf-bench and the previews).
        /// </summary>
        internal static Size SpeedoSize(BoxPlacement b, Size canvas, float aspect)
        {
            var width = Math.Max(60, (int)Math.Round(b.Width * canvas.Width));
            return new Size(width, Math.Max(30, (int)Math.Round(width * aspect)));
        }

        private void Place(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            // The shape the box keeps while the player drags its corner, the same SizeOn gives it.
            var slot = b.KindValue is BoxKind kind ? SpeedoSlots.SlotOf(kind) : -1;
            w.KeepAspect = slot >= 0 && _speedo != null ? _speedo.DesignOf(slot).Aspect
                         : b.KindValue == BoxKind.Delta && _deltaBar != null ? _deltaBar.Design.Aspect
                         : (float?)null;
            w.MinWidth = b.KindValue == BoxKind.Delta && _deltaBar != null ? DeltaBarPainter.MinWidth(_deltaBar.Design) : 0;
            var size = SizeOn(b, screen.Size);
            var bounds = new Rectangle(
                screen.Left + (int)Math.Round(b.X * screen.Width),
                screen.Top + (int)Math.Round(b.Y * screen.Height),
                size.Width,
                size.Height);
            if (w.Bounds != bounds) w.Bounds = bounds;
        }

        /// <summary>
        /// Keeps where the player left the box, read from Windows itself, and puts the box exactly there at
        /// once (kept on the screen, at its design's shape), so what the player sees while editing is what
        /// stays when editing ends.
        /// </summary>
        private void Remember(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            var at = w.ScreenRect;
            b.X = (at.Left - screen.Left) / (double)screen.Width;
            b.Y = (at.Top - screen.Top) / (double)screen.Height;
            b.Width = at.Width / (double)screen.Width;
            b.Height = at.Height / (double)screen.Height;
            b.Clamp();
            Place(b, w);
            Moved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>A box's name in the OBS links: "delta", "speedometer", "tyres"…</summary>
        internal static string ObsId(BoxKind kind) => kind.ToString().ToLowerInvariant();

        /// <summary>
        /// The whole box's opacity of a kind of box: the delta bar's own, a box's own (2026-12-08) or the
        /// shared one; the speedometer is whole unless given its own.
        /// </summary>
        private double BoxOpacity(BoxKind kind)
        {
            if (kind == BoxKind.Delta && _deltaBar != null) return _deltaBar.Design.Box.WindowAlpha / 255.0;
            return BoxStyle.WindowAlphaOf(kind) / 255.0;
        }

        /// <summary>Where every box of the preset sits, as fractions of the OBS canvas.</summary>
        private IEnumerable<ObsServer.Place> ObsLayout()
        {
            if (_preset == null) yield break;
            var canvas = ObsSize;
            foreach (var b in _preset.Boxes)
            {
                if (!b.KindValue.HasValue) continue;
                var size = SizeOn(b, canvas);
                yield return new ObsServer.Place
                {
                    Id = ObsId(b.KindValue.Value), X = b.X, Y = b.Y, W = size.Width / (double)canvas.Width, H = size.Height / (double)canvas.Height,
                    Opacity = BoxOpacity(b.KindValue.Value),
                };
            }
        }

        /// <summary>
        /// A box drawn for OBS, at its size on the OBS canvas (without the editing frame). When the box on
        /// the screen is at least that big and has the same shape (the game and OBS both at 16:9, or both
        /// at 21:9), its picture is sent as it is and the OBS page scales it, instead of drawing the box a
        /// second time.
        /// </summary>
        /// <returns>Whether a picture went to OBS (none when OBS wants none now), for <see cref="PaintObs"/>.</returns>
        private bool PublishToObs(BoxKind kind, BoxPlacement b, Action<Graphics, Rectangle> paint, OverlayWindow? onScreen = null)
        {
            var obs = Obs;
            // OBS open but nothing recorded: a picture every half second is enough (ObsServer.Wants).
            if (obs == null || !obs.Wants(ObsId(kind))) return false;
            var size = SizeOn(b, ObsSize);
            var drawn = onScreen != null && onScreen.Visible && !_editing ? onScreen.Picture : null;
            if (drawn != null && PictureFit.CanStandIn(drawn.Width, drawn.Height, size.Width, size.Height))
            {
                obs.Publish(ObsId(kind), drawn);
                return true;
            }
            if (!_obsPictures.TryGetValue(kind, out var picture) || picture.Size != size)
            {
                picture?.Dispose();
                picture = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                _obsPictures[kind] = picture;
            }
            using (var g = Graphics.FromImage(picture))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                paint(g, new Rectangle(Point.Empty, size));
            }
            obs.Publish(ObsId(kind), picture);
            return true;
        }

        /// <summary>
        /// Whether each box's last picture on the screen, and its last one for OBS, drew an animated size of a picture
        /// (<see cref="ImageArt.AnimatedDraws"/>; the review of 2026-12-14). Only then does the box follow an animation's
        /// frames (<see cref="ImageArt.Stamp"/>): a box whose own sizes show the first frame only (too big, or no memory
        /// left) is not drawn again at the GIF's pace because OBS's size or the app's example of the same picture moves.
        /// A box not drawn there any more is taken out.
        /// </summary>
        private readonly Dictionary<BoxKind, bool> _movedOnScreen = new Dictionary<BoxKind, bool>();
        private readonly Dictionary<BoxKind, bool> _movedInObs = new Dictionary<BoxKind, bool>();

        /// <summary>A box's pictures follow an animation's frames (<see cref="_movedOnScreen"/>).</summary>
        private bool PictureMoves(BoxKind kind) =>
            (_movedOnScreen.TryGetValue(kind, out var screen) && screen) || (_movedInObs.TryGetValue(kind, out var obs) && obs);

        /// <summary>Draws a box's picture on its window, noting whether an animated size was drawn.</summary>
        private void PaintScreen(BoxKind kind, OverlayWindow window, Action<Graphics, Rectangle> paint)
        {
            var before = ImageArt.AnimatedDraws;
            window.Render(paint);
            _movedOnScreen[kind] = ImageArt.AnimatedDraws != before;
        }

        /// <summary><see cref="PublishToObs"/>, noting whether an animated size was drawn (not when OBS wanted no picture now).</summary>
        private void PaintObs(BoxKind kind, BoxPlacement b, Action<Graphics, Rectangle> paint, OverlayWindow? onScreen)
        {
            var before = ImageArt.AnimatedDraws;
            if (PublishToObs(kind, b, paint, onScreen)) _movedInObs[kind] = ImageArt.AnimatedDraws != before;
        }

        /// <summary>
        /// Whether a picture box can show (2026-12-14): its picture read, and made at the box's size on the screen and,
        /// with OBS on, on the OBS canvas. Both are made ahead on a worker thread while the overlays are on
        /// (<see cref="ImageArt.Warm"/>), so the boxes' first pictures, when the car starts moving, only copy them (the
        /// review of the same day: up to eight good-quality scalings at once on this thread, which draws every overlay).
        /// A box already on the screen stays while a new size is made (another OBS canvas). The OBS size is made only
        /// while a page watches the box and the screen's picture cannot stand in for it (<see cref="PublishToObs"/>): the
        /// review of 2026-12-14 found it made, and kept for good, at a size never drawn (up to 48 MB a box for a GIF).
        /// </summary>
        private bool PictureReady(BoxKind kind, BoxPlacement b, OverlayWindow window, ObsServer? obs, bool gameOk)
        {
            var name = Options.ImageOf(kind);
            if (!ImageArt.Ready(name)) return false;
            var screen = SizeOn(b, _game.ScreenBounds.Size);
            var onScreen = !OnScreen || WarmPicture(name, kind, screen);
            var inObs = true;
            if (obs != null && obs.Watched(ObsId(kind)))
            {
                var canvas = SizeOn(b, ObsSize);
                var standsIn = OnScreen && gameOk && PictureFit.CanStandIn(screen.Width, screen.Height, canvas.Width, canvas.Height);
                inObs = standsIn || WarmPicture(name, kind, canvas);
            }
            return (onScreen && inObs) || window.Visible;
        }

        /// <summary>Has a picture made ahead for a box of this size (<see cref="BoxPainter.ImageArea"/>, with the options in <see cref="BoxPainter.Options"/>).</summary>
        private static bool WarmPicture(string name, BoxKind kind, Size box)
        {
            var area = BoxPainter.ImageArea(kind, box);
            return ImageArt.Warm(name, area.Width, area.Height);
        }

        /// <summary>
        /// Whether the controller is read now (2026-12-12): only while a box of the preset needs it
        /// (<see cref="PadBoxes.ReadsController"/>, the Inputs tab's rule too) and can be drawn: while placing
        /// the boxes, or with the game sending and the box on the screen (the game in front when that is asked)
        /// or watched in OBS. The boxes show only while driving, but the reading starts with the game's packets,
        /// so the controller is known before the car moves and the Auto look does not change at the start; it
        /// goes on <see cref="PadLingerMs"/> after.
        /// </summary>
        private bool PadWanted(Frame frame, bool gameOk, ObsServer? obs)
        {
            if ((!_loaded && !_editing) || _preset == null) return false;
            var player = _preset.Find(BoxKind.Pad) != null && PadBoxes.ReadsController(BoxKind.Pad, Options);
            var ghost = _preset.Find(BoxKind.GhostPad) != null && PadBoxes.ReadsController(BoxKind.GhostPad, Options);
            if (!player && !ghost) return false;
            var now = _clock.ElapsedMilliseconds;
            var drawn = _editing || (frame.Fresh && ((OnScreen && gameOk)
                                                     || (obs != null && ((player && obs.Watched(ObsId(BoxKind.Pad))) || (ghost && obs.Watched(ObsId(BoxKind.GhostPad)))))));
            if (drawn) _padNeededAt = now;
            return now - _padNeededAt < PadLingerMs;
        }

        private void Tick()
        {
            // The ghost marks on the speedometers and pedals follow the radar's reference (ADR-0029).
            _hub.GhostKind = Radar.Resolve((_deltaBar?.Design ?? BoxPainter.DeltaLook).Top);
            SpeedoPainter.GhostColour = SpeedoPainter.ColourOf(Radar.ghostColour);
            var obs = Obs != null && Obs.Running ? Obs : null;
            if (obs != null && _ticks % 15 == 0) obs.SetLayout(ObsLayout());
            if (_windows.Count == 0)
            {
                UpdateGrid();
                _padReader.Want(false);
                if (Races != null) Races.Logging = false;
                _hub.HudRace = null;
                _hudSlot = 0;
                // The owner's sheet mode reads the tune screens even with no box (ADR-0033).
                _screens?.Want(SheetReading && !_hub.DemoOn && _game.InFront && !_hub.Snapshot().Driving ? _game.ScreenBounds : (Rectangle?)null);
                return;
            }
            var frame = _hub.Snapshot();
            BoxPainter.Mph = _speedo?.Units.Mph ?? false;
            BoxPainter.Options = Options;
            BoxPainter.Radar = Radar;
            BoxPainter.Editing = _editing;
            if (_deltaBar != null) BoxPainter.DeltaLook = _deltaBar.Design;
            var gameOk = !OnlyWithGameInFront || _hub.DemoOn || _game.InFront;
            _padReader.Want(PadWanted(frame, gameOk, obs));
            // The photo DualSense's pictures are read ahead, on a worker thread, once a controller box of the
            // preset can show it: not at the box's first picture, when the car starts moving (2026-12-12, the review).
            if (_preset != null && (_preset.Find(BoxKind.Pad) != null || _preset.Find(BoxKind.GhostPad) != null) && PadBoxes.MayShowPhoto(Options))
                ForzaPaddock.App.Pad.PadPhotoArt.Warm();
            // The championship follows the races even while the box is hidden (ADR-0030), and only with
            // the races box in the layout (item 7: the screen is read only with that box).
            var racesBox = _loaded && Races != null && _preset?.Find(BoxKind.Races) != null;
            if (Races != null) Races.Logging = racesBox;
            if (racesBox)
            {
                Races!.Packet(frame.Fresh ? frame.Packet : null);
                frame.Races = Races.Board(_hub.LastCar(), Options);
            }
            // The HUD boxes take the race's laps and kind from it (2026-12-10): the Data Out has no lap
            // count. Without the races box there is none, and the laps box shows "2/–". They read it from
            // the next packet on (a tick late at most).
            _hub.HudRace = HudRaceOf(racesBox ? frame.Races?.View : null, frame);
            // The screen is read only when a context box could show: in the menus, the game in front. The
            // championship's sign-up shows over the world with the car standing: read then too.
            var tunesReading = !frame.Driving && _preset?.Find(BoxKind.Tunes) != null;
            // The car box names the car picked on a car list (2026-12-12): its menus are read too.
            var carReading = !frame.Driving && _preset?.Find(BoxKind.Car) != null;
            var sheetReading = SheetReading && !frame.Driving && !_editing && !_hub.DemoOn && _game.InFront;
            var readScreen = sheetReading || (_loaded && !_editing && !_hub.DemoOn && _game.InFront && (tunesReading || carReading || (racesBox && frame.Standing)));
            // The game is read behind the boxes only for the tunes and notes, whose cards a box can cover.
            // The races box lives beside the game's lists: it is only blanked out, never left out of the
            // captures, or it blinks in Moonlight and OBS (owner, 2026-12-04).
            var shown = _windows
                .Where(p => p.Value.Visible)
                .Select(p => new OwnBox(p.Value.Bounds, p.Value.Handle, (tunesReading || sheetReading) && p.Key.KindValue != BoxKind.Races))
                .ToList();
            _screens?.Want(readScreen ? _game.ScreenBounds : (Rectangle?)null, shown);
            if (racesBox)
            {
                var ocr = _screens != null && _screens.Available;
                Races!.Reading(readScreen && ocr, !ocr ? "no Windows OCR" : !_game.InFront ? "game not in front" : _editing ? "placing the boxes"
                    : _hub.DemoOn ? "test without the game" : "car moving or race on");
            }
            frame.Screen = readScreen && _loaded ? _screens?.State : null;
            // A new car number after a car list, or the car moving after the menus: the screen reading learns
            // which car it is (ADR-0025, item 5; 2026-12-12).
            if (frame.Fresh && frame.Packet != null && frame.Packet.HasCar) _screens?.Packet(frame.Packet);
            if (frame.Packet != null && frame.Packet.HasCar && _preset?.Find(BoxKind.Car) != null) frame.Car = CarInfoFor(frame.Packet.CarOrdinal);
            var keepOnTop = ++_ticks % 30 == 0;
            _round++;
            foreach (var pair in _windows)
            {
                var kind = pair.Key.KindValue!.Value;
                var window = pair.Value;
                // Whether the box has something to show now; then on the screen (it can be off, for OBS
                // only, and waits for the game in front) and in OBS (whatever window is in front: the
                // stream shows the game). A picture box (2026-12-14) waits for its picture, read on a worker thread
                // from the moment the boxes are on, and for that picture at the box's sizes (PictureReady): never an
                // empty box in the game or in OBS.
                var hasPicture = !ImageBoxes.Is(kind) || (_editing ? ImageArt.Ready(Options.ImageOf(kind)) : _loaded && PictureReady(kind, pair.Key, window, obs, gameOk));
                var wanted = _editing || (_loaded && hasPicture && BoxRules.ShouldShow(kind, frame, Options.CarShow));
                var show = wanted && (_editing || (OnScreen && gameOk));
                var forObs = obs != null && obs.Watched(ObsId(kind));
                if (!show) _movedOnScreen.Remove(kind);
                if (!(forObs && wanted)) _movedInObs.Remove(kind);
                if (!show && window.Visible) window.Hide();
                if (forObs && !wanted) obs!.Publish(ObsId(kind), null);
                if (SpeedoSlots.Is(kind))
                {
                    var speedo = _speedos[SpeedoSlots.SlotOf(kind)];
                    speedo.ObsWanted = forObs && wanted;
                    if (!show)
                    {
                        if (speedo.ObsWanted) DrawSpeedometer(speedo, force: false);
                        continue;
                    }
                    // A new design can have another shape: placed again even while editing.
                    var aspect = _speedo?.DesignOf(speedo.Slot).Aspect ?? 1f;
                    if (!_editing || aspect != speedo.Aspect) Place(pair.Key, window);
                    speedo.Aspect = aspect;
                    if (!window.Visible)
                    {
                        speedo.Drawn = "";
                        window.Show();
                        DrawSpeedometer(speedo, force: true);
                    }
                    continue;
                }
                if (kind == BoxKind.Delta && _deltaBar != null)
                {
                    _obsDelta = forObs && wanted;
                    if (!show)
                    {
                        if (_obsDelta) DrawDeltaBar(force: false);
                        continue;
                    }
                    // Turning the upper half or the bottom row on or off changes the bar's shape.
                    var aspect = _deltaBar.Design.Aspect;
                    if (!_editing || aspect != _deltaAspect) Place(pair.Key, window);
                    _deltaAspect = aspect;
                    if (!window.Visible)
                    {
                        _deltaDrawn = "";
                        window.Show();
                        DrawDeltaBar(force: true);
                    }
                    continue;
                }
                if (kind == BoxKind.Races) window.FollowCursor();
                if (!show && !(forObs && wanted)) continue;
                // A box that changes little is drawn at every few ticks; one just shown, at once; one whose pictures changed
                // (2026-12-14: a picture made at its size, or an animation's next frame), then too.
                var stamp = PictureStamp(kind);
                var pictureMoved = stamp != 0 && (!_pictureStamps.TryGetValue(kind, out var drawnStamp) || drawnStamp != stamp);
                var due = _editing || (show && !window.Visible) || _round % EveryTicks(kind) == 0 || (kind == BoxKind.Races && _racesDirty) || pictureMoved;
                if (!due) continue;
                _pictureStamps[kind] = stamp;
                if (kind == BoxKind.Races) _racesDirty = false;
                var data = _editing && !frame.Driving ? _sample.Value : frame;
                if (_editing && (kind == BoxKind.Tunes || kind == BoxKind.CarNotes)) data.Screen = SampleScreen(_catalog?.Catalog);
                if (_editing && kind == BoxKind.Races) data.Races = Screens.RacesWatch.Sample(Races?.Routes, Options);
                // While placing the boxes the drift angle shows whatever its option, never faded out.
                if (_editing && kind == BoxKind.Drift) data.Drift = ShownAlways(data.Drift, Options);
                // And the controller boxes move: the controller when it is read, else a made-up round of every button.
                if (_editing && PadBoxes.Is(kind)) PadBoxes.Fill(data, frame, frame.Driving, kind, Options, _clock.ElapsedMilliseconds / 1000.0);
                var style = BoxStyle;
                if (show)
                {
                    if (!_editing) Place(pair.Key, window);
                    window.Alpha = style.WindowAlphaOf(kind);
                    PaintScreen(kind, window, (g, r) =>
                    {
                        BoxPainter.Paint(kind, g, r, data, style);
                        if (_editing) BoxPainter.PaintEditing(kind, g, r);
                    });
                    // Only the races box's button takes the mouse; never while the boxes are placed.
                    if (kind == BoxKind.Races) window.HotArea = _editing ? null : BoxPainter.RacesButton;
                    if (!window.Visible) window.Show();
                }
                if (forObs && wanted) PaintObs(kind, pair.Key, (g, r) => BoxPainter.Paint(kind, g, r, data, style), show ? window : null);
            }
            // The edit grid, then the order of the windows in one go, once every box is drawn (the review of 2026-12-15:
            // raised one by one after each was drawn, the boxes late in the loop sat under the grid for a few frames).
            var gridUp = UpdateGrid();
            if (keepOnTop || gridUp) Stack();
        }

        /// <summary>
        /// Puts the boxes back over the game, which can take the top spot when it gets focus, and the edit grid right under
        /// the lowest of them: never over a box, not even for a frame. A few calls to Windows, no drawing.
        /// </summary>
        private void Stack()
        {
            OverlayWindow? lowest = null;
            foreach (var window in _windows.Values)
            {
                if (!window.Visible) continue;
                window.KeepOnTop();
                lowest ??= window;
            }
            if (lowest != null) _grid.PutUnder(lowest.Handle);
            else _grid.KeepOnTop();
        }

        /// <summary>The picture stamps each box was last drawn with (<see cref="PictureStamp"/>).</summary>
        private readonly Dictionary<BoxKind, long> _pictureStamps = new Dictionary<BoxKind, long>();

        /// <summary>
        /// What a box's pictures show now (2026-12-14; <see cref="ImageArt.Stamp"/>): its background picture and, for a
        /// picture box, its picture. 0 for a box with none. A box with an animated GIF is drawn again at the GIF's pace,
        /// at most <see cref="PictureMotion.MaxFps"/> times a second; with a still picture, as before.
        /// </summary>
        private long PictureStamp(BoxKind kind)
        {
            var moving = PictureMoves(kind);
            var stamp = ImageArt.Stamp(BoxStyle.PictureShown(kind)?.image, moving);
            if (ImageBoxes.Is(kind)) stamp = stamp * 31 + ImageArt.Stamp(Options.ImageOf(kind), moving);
            return stamp;
        }

        /// <summary>A background picture's part of a speedometer's or the delta bar's key: which, how, and its stamp.</summary>
        private string PictureKey(BoxPicture? picture, BoxKind kind) =>
            picture == null ? "" : string.Join("|", "", picture.image, picture.fill, picture.Opacity.ToString("R", System.Globalization.CultureInfo.InvariantCulture), ImageArt.Stamp(picture.image, PictureMoves(kind)));

        /// <summary>
        /// How many ticks (about 31 ms each) between two pictures of a box. Drawing costs the same whether
        /// the box changed or not (owner, 2026-11-29: the game lost frames with the app on), and the car,
        /// its tunes and its notes change only now and then, the tyres and the slip warning slowly. Of the
        /// HUD boxes (2026-12-10), the lap count and the position change only now and then (their bar and
        /// distance left move slowly), the clocks at 16 a second; the compass turns with the car, at every
        /// tick. Of the car's dynamics (2026-12-11), the drift angle and the G-force dot move fast, at every
        /// tick; the suspension's bars and lines at 16 a second. The controller boxes (2026-12-12) follow the
        /// fingers, at every tick. The player's still pictures (2026-12-14) never move: four times a second is enough for
        /// another picture or option to show soon, and a box is drawn at once when it shows; an animated GIF, in a picture
        /// box or as any box's background, has its box drawn at the GIF's own pace besides (<see cref="PictureStamp"/>).
        /// </summary>
        internal static int EveryTicks(BoxKind kind)
        {
            switch (kind)
            {
                case BoxKind.Car:
                case BoxKind.Tunes:
                case BoxKind.CarNotes:
                case BoxKind.Races:
                case BoxKind.Laps:
                case BoxKind.Position:
                    return 4;
                case BoxKind.Tyres:
                case BoxKind.Slip:
                case BoxKind.Times:
                case BoxKind.Suspension:
                    return 2;
                case BoxKind.Image:
                case BoxKind.Image2:
                case BoxKind.Image3:
                case BoxKind.Image4:
                    return 8;
                default:
                    return 1;
            }
        }

        // The championship's race the HUD boxes count (its number), or 0.
        private int _hudSlot;
        private HudRace? _hudRace;

        /// <summary>
        /// The laps and the kind of the championship's race being driven, for the HUD boxes (2026-12-10):
        /// its race "now", taken when a race starts and held until the next one starts. Like the
        /// championship tracker, any timed event while the championship lasts is taken for its race "now".
        /// Null when there is no championship or its race is not known.
        /// </summary>
        /// <remarks>
        /// A race starts (a new race or a restart) when the lap clock runs with the race clock still under
        /// <see cref="LapTracker.RestartClock"/>. At any other moment the race taken is kept: the tracker
        /// makes the next race "now" a little before the finish line, and after 20 s of a pause through the
        /// menus mid-race (<see cref="ChampionshipTracker.StoppedEnds"/>); the lap clock is off at every lap
        /// line and through that pause, and the race clock goes on from where it was when the race resumes.
        /// </remarks>
        private HudRace? HudRaceOf(ChampionshipView? view, Frame frame)
        {
            if (view == null)
            {
                _hudSlot = 0;
                return null;
            }
            var starting = frame.Fresh && frame.Delta.InEvent && frame.Packet != null && frame.Packet.CurrentRaceTime < LapTracker.RestartClock;
            var slot = _hudSlot > 0 ? view.Slots.FirstOrDefault(s => s.Number == _hudSlot) : null;
            if (slot == null || starting)
            {
                slot = view.Now;
                _hudSlot = slot?.Number ?? 0;
            }
            if (slot == null) return null;
            // A route not matched and no laps read: neither its kind nor its laps are known.
            var circuit = slot.Route != null || slot.Laps.HasValue ? slot.IsCircuit : (bool?)null;
            var laps = circuit == true ? slot.Laps : null;
            if (_hudRace == null || _hudRace.TotalLaps != laps || _hudRace.Circuit != circuit) _hudRace = new HudRace(laps, circuit);
            return _hudRace;
        }

        /// <summary>The placement of a kind of box in the preset, or null.</summary>
        private BoxPlacement? PlacementOf(BoxKind kind)
        {
            foreach (var pair in _windows)
                if (pair.Key.KindValue == kind) return pair.Key;
            return null;
        }

        private OverlayWindow? VisibleWindow(BoxKind kind)
        {
            foreach (var pair in _windows)
                if (pair.Key.KindValue == kind && pair.Value.Visible) return pair.Value;
            return null;
        }

        /// <summary>
        /// One speedometer over the game (2026-12-13: more than one, each with its own design and place): its slot, the
        /// easing of its needle (each its own, on the clock they share, so their pulses stay in step), what it shows on
        /// the screen and in OBS now, and its Painel's still parts on shelves of its own, one for the screen and one for
        /// OBS, each with room for a size change: two speedometers never push each other's out.
        /// </summary>
        private sealed class SpeedoBox
        {
            public SpeedoBox(BoxKind kind, System.Diagnostics.Stopwatch clock)
            {
                Kind = kind;
                Slot = SpeedoSlots.SlotOf(kind);
                Animator = new SpeedoAnimator(clock);
            }

            public BoxKind Kind { get; }
            public int Slot { get; }
            public SpeedoAnimator Animator { get; }
            public KeptLayers<Bitmap> ScreenLayers { get; } = new KeptLayers<Bitmap>(2);
            public KeptLayers<Bitmap> ObsLayers { get; } = new KeptLayers<Bitmap>(2);
            public string Drawn = "", ObsDrawn = "";
            public float Aspect;
            /// <summary>An OBS page watches it now, and it has something to show.</summary>
            public bool ObsWanted;

            /// <summary>Lets go of the kept pictures (the box left the preset, or the boxes close).</summary>
            public void Forget()
            {
                lock (ScreenLayers) ScreenLayers.Clear();
                lock (ObsLayers) ObsLayers.Clear();
                Drawn = ObsDrawn = "";
                ObsWanted = false;
            }
        }

        /// <summary>Draws every speedometer at the fast timer's rate, reading the telemetry once for all.</summary>
        private void DrawSpeedometers()
        {
            if (_speedo == null) return;
            _fast.Interval = _speedo.Fps == 30 ? 33 : 15;
            Frame? frame = null;
            foreach (var speedo in _speedos) DrawSpeedometer(speedo, force: false, ref frame);
        }

        private void DrawSpeedometer(SpeedoBox speedo, bool force)
        {
            Frame? frame = null;
            DrawSpeedometer(speedo, force, ref frame);
        }

        /// <summary>
        /// Draws a speedometer box, at its own rate: the shown needle eases toward the last reading at
        /// every picture, and a picture is only drawn when something in it changed. Also for OBS.
        /// </summary>
        /// <param name="frame">The telemetry now, read by the first speedometer that draws.</param>
        private void DrawSpeedometer(SpeedoBox speedo, bool force, ref Frame? frame)
        {
            if (_speedo == null) return;
            var kind = speedo.Kind;
            var window = VisibleWindow(kind);
            var placement = window != null || speedo.ObsWanted ? PlacementOf(kind) : null;
            var obs = speedo.ObsWanted && Obs != null && placement != null;
            if (window == null && !obs) return;
            var design = _speedo.DesignOf(speedo.Slot);
            frame ??= _hub.Snapshot();
            var animator = speedo.Animator;
            var target = frame.Driving ? frame.Speedo : _editing ? SpeedoDemo.At(animator.Time) : frame.Speedo;
            var shown = animator.Step(target, design.smoothing);
            var units = _speedo.Units;
            var time = animator.Time;
            // Its background picture (2026-12-14): another frame of an animation is another picture.
            var picture = BoxStyle.PictureShown(kind);
            var key = Signature(design, shown, time, units) + PictureKey(picture, kind);
            var onScreen = window != null && (force || key != speedo.Drawn);
            var forObs = obs && key != speedo.ObsDrawn && Obs!.Wants(ObsId(kind));
            if (!onScreen && !forObs) return;
            if (onScreen)
            {
                speedo.Drawn = key;
                window!.Alpha = BoxStyle.WindowAlphaOf(kind);
                PaintScreen(kind, window, (g, r) =>
                {
                    SpeedoPainter.Paint(g, r, design, shown, time, units, layers: speedo.ScreenLayers, picture: picture);
                    if (_editing) BoxPainter.PaintEditing(kind, g, r);
                });
            }
            if (forObs)
            {
                speedo.ObsDrawn = key;
                PaintObs(kind, placement!, (g, r) => SpeedoPainter.Paint(g, r, design, shown, time, units, layers: speedo.ObsLayers, picture: picture), window);
            }
        }

        /// <summary>
        /// Draws the delta bar at the fast timer's rate, when its numbers changed. While editing the boxes
        /// without driving, it shows a made-up lap. Also for OBS.
        /// </summary>
        private void DrawDeltaBar(bool force)
        {
            if (_deltaBar == null) return;
            var window = VisibleWindow(BoxKind.Delta);
            var placement = PlacementOf(BoxKind.Delta);
            var obs = _obsDelta && Obs != null && placement != null;
            if (window == null && !obs) return;
            var design = _deltaBar.Design;
            var frame = _hub.Snapshot();
            var time = _clock.Elapsed.TotalSeconds;
            var reading = _editing && !frame.Delta.InEvent ? DeltaBarDemo.At(time, design.Top) : DeltaBarReading.From(frame.Delta, design.Top);
            // Past the scale, the arrow blinks: the picture changes with time too.
            var blinking = (reading.Top != null && Math.Abs(reading.Top.Delta) > design.range) ||
                           (reading.Session != null && Math.Abs(reading.Session.Delta) > design.range);
            var key = string.Join("|", Thousandths(reading.Top?.Delta), Thousandths(reading.Session?.Delta), Thousandths(reading.Estimate),
                                  reading.EstimateFrom?.ToString() ?? "", blinking ? (int)(time * 30.0) : 0) +
                      // Its background picture (2026-12-14): another frame of an animation is another picture.
                      PictureKey(design.Box.PictureShown(BoxKind.Delta), BoxKind.Delta);
            var onScreen = window != null && (force || key != _deltaDrawn);
            var forObs = obs && key != _deltaObs && Obs!.Wants(ObsId(BoxKind.Delta));
            if (!onScreen && !forObs) return;
            if (onScreen)
            {
                _deltaDrawn = key;
                window!.Alpha = design.Box.WindowAlpha;
                PaintScreen(BoxKind.Delta, window, (g, r) =>
                {
                    DeltaBarPainter.Paint(g, r, design, reading, time);
                    if (_editing) BoxPainter.PaintEditing(BoxKind.Delta, g, r);
                });
            }
            if (forObs)
            {
                _deltaObs = key;
                PaintObs(BoxKind.Delta, placement!, (g, r) => DeltaBarPainter.Paint(g, r, design, reading, time), window);
            }
        }

        private static int Thousandths(float? value) => value.HasValue ? (int)Math.Round(value.Value * 1000f) : int.MinValue;

        /// <summary>What a picture shows, to skip drawing the same picture again.</summary>
        /// <summary>The ghost's part of the speedometer's key: what its marks show, at the steps they show it.</summary>
        private static string GhostKey(GhostValues? ghost)
        {
            if (!(ghost is GhostValues g)) return "-";
            return string.Join("/", (int)(g.Rpm / 4f), (int)(g.Speed * 36f), g.Gear, (int)(g.Throttle * 30f), (int)(g.Brake * 30f),
                               (int)(g.Power / 2000f), (int)(g.Boost * 10f));
        }

        private static string Signature(SpeedoDesign d, SpeedoReading r, double time, SpeedoUnits u)
        {
            // The flashes and pulses run on the clock; they follow the engine's rpm, not the eased needle (2026-12-15).
            var moving = r.SinceGearChange < 0.3f || (r.MaxRpm > 0f && r.CueRpm >= SpeedoMath.RedFrom(r) * 0.98f) || SpeedoMath.PastShift(r);
            var clock = d.Clock == SpeedoClock.Real ? DateTime.Now.Minute : d.Clock == SpeedoClock.Off ? 0 : (int)((d.Clock == SpeedoClock.RaceTime ? r.RaceTime : r.LapTime) * 10f);
            return string.Join("|", (int)(r.Rpm / 4f), (int)(r.CueRpm / 4f), (int)(r.Speed * 36f), r.Gear, r.Tc, r.Abs, r.Stab, (int)(r.Throttle * 30f), (int)(r.Brake * 30f),
                               (int)(r.Power / 2000f), (int)(r.Boost * 10f), (int)(r.RpmRate / 500f), moving ? (int)(time * 60.0) : 0, clock, u.Mph, u.Power,
                               GhostKey(d.showGhost ? r.Ghost : null), SpeedoPainter.GhostColour.ToArgb(), (int)SpeedoMath.RedFrom(r),
                               System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(d));
        }

        /// <summary>
        /// A car screen to show the tunes box while editing: a car of the site's data with several tunes,
        /// or a made-up one when the data is not here yet.
        /// </summary>
        internal static ScreenContext SampleScreen(TuneCatalog? catalog)
        {
            var info = new ScreenInfo { Kind = ScreenKind.CarList };
            var source = catalog;
            CatalogCar? car = null;
            if (catalog != null)
            {
                foreach (var c in catalog.cars)
                {
                    if (catalog.TunesFor(c.id).Count < 4) continue;
                    car = c;
                    break;
                }
            }
            if (car == null)
            {
                source = new TuneCatalog();
                car = new CatalogCar { id = "sample", name = "2010 Lamborghini Murciélago LP 670-4 SV", year = 2010, make = "Lamborghini", model = "Murciélago LP 670-4 SV" };
                source.cars.Add(car);
                source.tunes.Add(new CatalogTune { car = "sample", name = "Road Allround", tunerName = T.Get("tunes.sampleTuner") + " 1", cls = "A", surface = "road", code = "123456789", recommended = true });
                source.tunes.Add(new CatalogTune { car = "sample", name = "S1 Grip", tunerName = T.Get("tunes.sampleTuner") + " 2", cls = "S1", surface = "road", code = "987654321" });
                source.tunes.Add(new CatalogTune { car = "sample", name = "Dirt", tunerName = T.Get("tunes.sampleTuner") + " 3", cls = "A", surface = "dirt" });
            }
            info.CarYear = car.year;
            info.CarText = car.make + " " + car.model;
            // A made-up garage: the car's first tune applied, and a note, so both boxes can be placed.
            var first = source!.TunesFor(car.id)[0];
            var applied = new SavedTune { Folder = "sample", Ordinal = 1, Name = first.name, Creator = first.tunerName, WrittenAt = DateTime.Now };
            var ordinals = new CarOrdinals();
            ordinals.Choose(1, car.id);
            var notes = new CarNotes();
            var note = notes.Edit(car.id);
            note.text = T.Get("notes.sampleCar");
            note.tunes[CarNotes.TuneKey(applied.Creator, applied.Name)] = T.Get("notes.sampleTune");
            return ScreenContext.Build(info, source, new GarageView(new[] { applied }, ordinals, notes, saveFound: true));
        }

        /// <summary>
        /// The made-up event's race, as the championship would give it (three laps), counted in metres like
        /// <see cref="SyntheticDrive"/>, so the HUD boxes read "2/3" and the distance left in the samples.
        /// </summary>
        internal static readonly HudRace SampleRace = new HudRace(3, true, SyntheticDrive.LapLength);

        /// <summary>
        /// The drift reading as the box draws it with its "always" option: while placing the boxes and in the
        /// tab's example the box shows even between drifts, and its minimal look does not fade away. The
        /// threshold is the option's, so the made-up frames (whose session keeps the default) follow the
        /// slider too: the grey zone, the tinted ticks and the readout's colour.
        /// </summary>
        internal static DriftReading ShownAlways(DriftReading drift, BoxOptions? options)
        {
            var threshold = (float)Math.Max(BoxOptions.MinDriftThreshold, Math.Min(BoxOptions.MaxDriftThreshold, options?.driftThreshold ?? (int)DriftTracker.DefaultThreshold));
            if (drift.Show == DriftShow.Always && drift.Threshold == threshold) return drift;
            var copy = drift.Clone();
            copy.Show = DriftShow.Always;
            copy.Threshold = threshold;
            return copy;
        }

        /// <summary>
        /// A made-up car and tune, for the Car box while editing, in its tab's example and in the pictures
        /// (the tune's name in the app's language).
        /// </summary>
        internal static CarInfo SampleCar(int ordinal) => new CarInfo
        {
            Ordinal = ordinal,
            Name = "1987 FIAT Panda",
            TuneName = T.Get("car.sampleTune"),
            TuneCreator = T.Get("car.sampleTuner"),
            TuneCode = "123 456 789",
            TuneListed = true,
            SaveFound = true,
        };

        /// <summary>A moment of a made-up lap, so boxes have something to show while editing without the game.</summary>
        internal static Frame SampleFrame()
        {
            var session = new TelemetrySession { HudRace = SampleRace };
            long now = 0;
            Frame? pick = null;
            // Three laps (two until 2026-12-10, the same moment of the second lap: only the HUD boxes see the third).
            foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
            {
                now += 16;
                session.Update(p, now);
                if (p.LapNumber == 1 && p.DistanceTraveled % 942f > 310f && p.DistanceTraveled % 942f < 330f)
                {
                    pick = session.Snapshot(now);
                    pick.Car = SampleCar(p.CarOrdinal);
                    break;
                }
            }
            return pick ?? session.Snapshot(now);
        }

        public void Dispose()
        {
            _padReader.Want(false);
            _timer.Dispose();
            _fast.Dispose();
            foreach (var speedo in _speedos) speedo.Forget();
            foreach (var w in _windows.Values) w.Dispose();
            foreach (var picture in _obsPictures.Values) picture.Dispose();
            _noticeTimer.Dispose();
            _grid.Dispose();
            _notice?.Dispose();
            _obsPictures.Clear();
            _windows.Clear();
        }
    }
}
