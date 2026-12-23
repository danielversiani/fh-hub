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
        // The wide delta card's sectors past the event's end (2026-12-20: the last one "tem que ficar mais tempo na tela").
        private readonly SectorGapsHold _sectorHold = new SectorGapsHold();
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
        // The arrow keys (A8, 2026-12-18): the box they moved and whose place is not kept yet, and the timer that keeps it
        // a moment after the last step, as one drag end (kept at every step, settings.json would be written at the key's
        // repeat rate).
        private OverlayWindow? _nudged;
        private readonly Timer _nudgeTimer = new Timer { Interval = 350 };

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
            _nudgeTimer.Tick += (s, e) => CommitNudge();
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

        /// <summary>The game's menus are read for the track's condition of the next event, whatever boxes are on (ADR-0042; the player can turn it off).</summary>
        public bool ReadsCondition { get; set; } = true;

        private int _idleTicks;

        /// <summary>The races' packets, and the track's condition for the laps (ADR-0042): with any box on or none.</summary>
        private void FollowTrack(Frame frame)
        {
            if (Races == null) return;
            Races.Packet(frame.Fresh ? frame.Packet : null);
            if (_ticks % 8 == 0 || _windows.Count == 0) _hub.Track = Races.Track();
        }

        /// <summary>The screens to read for the condition: the menus, and the sign-ups over the world with the car standing.</summary>
        private bool ConditionReading(Frame frame) =>
            ReadsCondition && Races != null && !_editing && !_hub.DemoOn && _game.InFront && (frame.Standing || !frame.Driving);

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
                // Where the keys left a box is kept before the boxes are placed again.
                CommitNudge();
                _editing = value;
                foreach (var pair in _windows)
                {
                    // The frame's name in the language in use (A1, 2026-12-21: the window draws its frame itself).
                    if (pair.Key.KindValue is BoxKind named) pair.Value.EditName = T.Get("box." + named);
                    pair.Value.Editing = value;
                    Place(pair.Key, pair.Value);
                }
                Tick();
            }
        }

        /// <summary>
        /// Esc was pressed on a box while editing (A5 of the 2026-12-21 sweep): the app ends the editing, as its button,
        /// the tray's item and the edit key do.
        /// </summary>
        public event EventHandler? EndEditingAsked;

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

        /// <summary>The big step of Shift+arrow (A8): the grid's size while the grid is shown, else 10 px (the agent's suggestion).</summary>
        private int BigStep => GridShown ? GridSize : 10;

        /// <summary>
        /// A key's step on a box while editing (<see cref="OverlayWindow.Nudge"/>; the UX pass of 2026-12-18, item A8, the
        /// agent's suggestions): an arrow moves the box 1 px; with Shift, <see cref="BigStep"/>; with Ctrl, its bottom-right
        /// corner moves instead (the only grip the boxes have), by the same steps, the shape and the smallest size kept as in
        /// a drag (<see cref="Resized"/>). A big step takes the magnet like a drag, but only along the key's own axis and only
        /// ahead of where the box was (a line it reaches or passes): pulled back, a box on a line could never leave it. A 1 px
        /// step never takes the magnet, which would undo it near a line (fine adjustment is the point). Alt skips the magnet,
        /// as in a drag. The box stays on the screen, and its place is kept like after a drag (<see cref="Remember"/>) a
        /// moment after the last step, or as soon as the box stops being the active window (<see cref="CommitNudge"/>).
        /// </summary>
        private void NudgeBox(OverlayWindow box, int dx, int dy, bool big, bool resize, bool free)
        {
            if (!_editing || !_windows.ContainsValue(box)) return;
            // Another box's steps still to keep are kept first.
            if (_nudged != null && !ReferenceEquals(_nudged, box)) CommitNudge();
            var screen = _gridScreen.Width > 0 ? _gridScreen : _game.ScreenBounds;
            var step = big ? BigStep : 1;
            var from = box.ScreenRect;
            var to = resize
                ? Resized(box, from, dx * step, dy * step, screen)
                : new Rectangle(from.Left + dx * step, from.Top + dy * step, from.Width, from.Height);
            if (big && !free && SnapOn) to = SnapAhead(box, from, to, dx, dy, resize);
            // Kept on the screen (Remember's Clamp would put it back anyway, a moment later).
            to.X = Math.Max(screen.Left, Math.Min(screen.Right - to.Width, to.X));
            to.Y = Math.Max(screen.Top, Math.Min(screen.Bottom - to.Height, to.Y));
            if (to == from) return;
            box.Bounds = to;
            _nudged = box;
            _nudgeTimer.Stop();
            _nudgeTimer.Start();
        }

        /// <summary>
        /// The box with its bottom-right corner moved by a key (<see cref="NudgeBox"/>): never narrower than its smallest
        /// width nor lower than its smallest height, never past the screen's right or bottom edge, and at its design's shape
        /// when it keeps one (a step across sets the width; a step down sets the height, and the width follows, by at least
        /// 1 px so the step always does something).
        /// </summary>
        private static Rectangle Resized(OverlayWindow box, Rectangle from, int dw, int dh, Rectangle screen)
        {
            var minWidth = Math.Max(box.MinWidth, box.MinimumSize.Width);
            var minHeight = box.MinimumSize.Height;
            var maxWidth = Math.Max(minWidth, screen.Right - from.Left);
            var maxHeight = Math.Max(minHeight, screen.Bottom - from.Top);
            var width = from.Width + dw;
            var height = from.Height + dh;
            if (box.KeepAspect is float aspect && aspect > 0f)
            {
                if (dw == 0 && dh != 0)
                {
                    width = (int)Math.Round(height / aspect);
                    if (width == from.Width) width += Math.Sign(dh);
                }
                // The widest the shape can be and still fit under the screen's bottom; then the height follows the width, as
                // in a drag (OverlayWindow, WM_SIZING).
                width = Math.Min(width, (int)Math.Floor(maxHeight / aspect));
                width = Math.Max(minWidth, Math.Min(maxWidth, width));
                return new Rectangle(from.Left, from.Top, width, Math.Max(minHeight, (int)Math.Round(width * aspect)));
            }
            return new Rectangle(from.Left, from.Top, Math.Max(minWidth, Math.Min(maxWidth, width)), Math.Max(minHeight, Math.Min(maxHeight, height)));
        }

        /// <summary>
        /// The magnet for a big key step (<see cref="NudgeBox"/>): where the step lands, pulled onto a line as a drag would be
        /// (<see cref="SnapBox"/>), kept only along the key's own axis and only when the pull leaves that edge ahead of where
        /// it was. A box that keeps its shape takes the whole pulled rectangle when resized (its two edges follow each other).
        /// </summary>
        private Rectangle SnapAhead(OverlayWindow box, Rectangle from, Rectangle to, int dx, int dy, bool resizing)
        {
            var pulled = SnapBox(box, to, resizing);
            if (pulled == to) return to;
            if (resizing)
            {
                var across = dx != 0 && Math.Sign(pulled.Right - from.Right) == dx;
                var down = dy != 0 && Math.Sign(pulled.Bottom - from.Bottom) == dy;
                if (box.KeepAspect.HasValue) return across || down ? pulled : to;
                return Rectangle.FromLTRB(to.Left, to.Top, across ? pulled.Right : to.Right, down ? pulled.Bottom : to.Bottom);
            }
            var x = dx != 0 && Math.Sign(pulled.Left - from.Left) == dx ? pulled.Left : to.Left;
            var y = dy != 0 && Math.Sign(pulled.Top - from.Top) == dy ? pulled.Top : to.Top;
            return new Rectangle(x, y, to.Width, to.Height);
        }

        /// <summary>
        /// Keeps where the keys left a box (<see cref="Remember"/>: the preset's placement, then <see cref="Moved"/>, so the
        /// app saves it), once for a run of steps: a moment after the last one, when the box stops being the active window
        /// (another box or window clicked), and before edit mode changes or the boxes are made again.
        /// </summary>
        private void CommitNudge()
        {
            _nudgeTimer.Stop();
            var box = _nudged;
            _nudged = null;
            if (box == null || box.IsDisposed || !box.IsHandleCreated) return;
            foreach (var pair in _windows)
            {
                if (!ReferenceEquals(pair.Value, box)) continue;
                Remember(pair.Key, box);
                return;
            }
        }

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
                // Its default shape on the screen the game is on (C21 of the 2026-12-21 sweep): the G-force box is square on
                // any screen, not only on a 16:9 one (Preset.PlacementOn).
                var screen = _game.ScreenBounds;
                var aspect = screen.Width > 0 && screen.Height > 0 ? screen.Width / (double)screen.Height : 0.0;
                _preset.Boxes.Add(Preset.PlacementOn(kind, aspect));
            }
            else if (!present && existing != null)
            {
                _preset.Boxes.Remove(existing);
            }
            Rebuild();
        }

        /// <summary>Puts a box at a place given in shares of the screen (its centre and its width), turned on if it was off.</summary>
        public void PlaceBox(BoxKind kind, double centreX, double centreY, double width)
        {
            if (_preset == null) return;
            CommitNudge();
            var box = _preset.Find(kind);
            if (box == null) _preset.Boxes.Add(box = Preset.Placement(kind));
            var screen = _game.ScreenBounds;
            box.Width = width;
            var size = SizeOn(box, screen.Size);
            box.Height = size.Height / (double)Math.Max(1, screen.Height);
            box.X = centreX - width / 2;
            box.Y = centreY - box.Height / 2;
            box.Clamp();
            Rebuild();
        }

        private void Rebuild()
        {
            // Where the keys left a box is kept before its window goes.
            CommitNudge();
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
                var window = new OverlayWindow { Editing = _editing, Snap = SnapBox, Nudge = NudgeBox, EditName = T.Get("box." + placement.KindValue!.Value) };
                var key = placement;
                window.EndEditing += (s, e) => EndEditingAsked?.Invoke(this, EventArgs.Empty);
                window.Placed += (s, e) => Remember(key, window);
                // The box stops being the one the keys move (another box or window clicked): its place is kept at once.
                window.Deactivate += (s, e) =>
                {
                    if (ReferenceEquals(_nudged, window)) CommitNudge();
                };
                if (placement.KindValue == BoxKind.Races) window.HotClicked += (s, e) => ToggleOffMeta();
                // The text size's buttons and keys while editing (2026-12-20), on every box with text.
                if (placement.KindValue is BoxKind kind && HasTextSize(kind))
                {
                    window.TextSize = () => BoxStyle.TextSizeOf(kind);
                    window.TextSizeStep += (sender, step) => StepTextSize(kind, step);
                }
                if (placement.KindValue is BoxKind titled && HasTitleSize(titled))
                {
                    window.TitleSize = () => BoxStyle.TitleSizeOf(titled);
                    window.TitleSizeStep += (sender, step) => StepTitleSize(titled, step);
                }
                _windows[placement] = window;
                Place(placement, window);
            }
            Tick();
        }

        /// <summary>
        /// Whether a box's text has a size the player sets (2026-12-20): every box with text, the delta bar included. Not the
        /// speedometers, whose pieces (their numbers among them) are resized one by one in their free layout, nor the picture
        /// boxes, which write nothing.
        /// </summary>
        internal static bool HasTextSize(BoxKind kind) => !SpeedoSlots.Is(kind) && !ImageBoxes.Is(kind);

        /// <summary>
        /// Whether a box's title has a size of its own on top of its text size (the owner, 2026-12-21): every box the box painter
        /// draws with a title or a card's label; not the delta bar, drawn apart with no such title.
        /// </summary>
        internal static bool HasTitleSize(BoxKind kind) => HasTextSize(kind) && kind != BoxKind.Delta;

        /// <summary>One step of a box's title size while editing (2026-12-21), kept like <see cref="StepTextSize"/>.</summary>
        private void StepTitleSize(BoxKind kind, int step)
        {
            if (!_editing || !HasTitleSize(kind)) return;
            var now = BoxStyle.TitleSizeOf(kind);
            var next = BoxStyle.NextTitleSize(now, step);
            if (Math.Abs(next - now) < 0.001f) return;
            BoxStyle.SetTitleSize(kind, next);
            OptionsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// One step of a box's text size, from its buttons or keys while editing (2026-12-20): one <see cref="BoxStyle.TextSizeStep"/>
        /// up or down within the range, or (0) back to 100%. Kept like an option changed on a page (<see cref="OptionsChanged"/>:
        /// the app saves it and the preset shows as changed); the boxes are drawn at every tick while editing (30 ms), and the
        /// delta bar as soon as its key changes, so the new size shows at once.
        /// </summary>
        private void StepTextSize(BoxKind kind, int step)
        {
            if (!_editing || !HasTextSize(kind)) return;
            var now = BoxStyle.TextSizeOf(kind);
            var next = BoxStyle.NextTextSize(now, step);
            if (Math.Abs(next - now) < 0.001f) return;
            BoxStyle.SetTextSize(kind, next);
            if (kind == BoxKind.Delta) _deltaDrawn = _deltaObs = "";
            OptionsChanged?.Invoke(this, EventArgs.Empty);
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
                var share = _deltaBar.Share;
                if (share < 1.0) width = Math.Max(60, (int)Math.Round(b.Width * share * canvas.Width));
                width = Math.Max(width, (int)Math.Round(DeltaBarPainter.MinWidth(_deltaBar.Shown) * (double)canvas.Width / screenWidth));
                height = Math.Max(30, (int)Math.Round(width * _deltaBar.Shown.Aspect));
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

        /// <summary>
        /// A box's left edge, as a share of the canvas: its place's, but for the card standing in for the delta bar, narrower
        /// than the bar's place (<see cref="DeltaCardPlace"/>, 2026-12-19).
        /// </summary>
        private double LeftOn(BoxPlacement b, double width) =>
            b.KindValue == BoxKind.Delta && _deltaBar != null && _deltaBar.Share < 1.0 ? DeltaCardPlace.Left(b.X, b.Width, width) : b.X;

        private void Place(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            // The shape the box keeps while the player drags its corner, the same SizeOn gives it.
            var slot = b.KindValue is BoxKind kind ? SpeedoSlots.SlotOf(kind) : -1;
            w.KeepAspect = slot >= 0 && _speedo != null ? _speedo.DesignOf(slot).Aspect
                         : b.KindValue == BoxKind.Delta && _deltaBar != null ? _deltaBar.Shown.Aspect
                         : (float?)null;
            w.MinWidth = b.KindValue == BoxKind.Delta && _deltaBar != null ? DeltaBarPainter.MinWidth(_deltaBar.Shown) : 0;
            var size = SizeOn(b, screen.Size);
            var bounds = new Rectangle(
                screen.Left + (int)Math.Round(LeftOn(b, size.Width / (double)screen.Width) * screen.Width),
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
            // The delta bar's card is kept as the bar's place (the reverse of LeftOn and SizeOn).
            if (b.KindValue == BoxKind.Delta && _deltaBar != null && _deltaBar.Share < 1.0)
            {
                var shown = b.Width;
                b.Width = Math.Min(1.0, shown / _deltaBar.Share);
                b.X = DeltaCardPlace.Left(b.X, shown, b.Width);
            }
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
            if (kind == BoxKind.Delta && _deltaBar != null) return _deltaBar.Shown.Box.WindowAlpha / 255.0;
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
                    Id = ObsId(b.KindValue.Value), X = LeftOn(b, size.Width / (double)canvas.Width), Y = b.Y, W = size.Width / (double)canvas.Width, H = size.Height / (double)canvas.Height,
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
            // The app's units (Settings › Unidades) for every box, the settings' previews too, even with no box on screen.
            BoxPainter.ShownUnits = _speedo?.Units.Choice ?? new ForzaPaddock.Core.Measure.UnitChoice();
            var obs = Obs != null && Obs.Running ? Obs : null;
            if (obs != null && _ticks % 15 == 0) obs.SetLayout(ObsLayout());
            if (_windows.Count == 0)
            {
                UpdateGrid();
                _padReader.Want(false);
                _hub.HudRace = null;
                _hudSlot = 0;
                // Nothing to draw: four looks a second are enough.
                if (_idleTicks++ % 8 != 0) return;
                var idle = _hub.Snapshot();
                FollowTrack(idle);
                var condition = ConditionReading(idle);
                if (Races != null)
                {
                    Races.Logging = ReadsCondition;
                    if (ReadsCondition) Races.Reading(condition && _screens != null && _screens.Available, WhyNotRead());
                }
                // The owner's sheet mode reads the tune screens even with no box (ADR-0033); so does the track's condition (ADR-0042).
                _screens?.Want(condition || (SheetReading && !_hub.DemoOn && _game.InFront && !idle.Driving) ? _game.ScreenBounds : (Rectangle?)null);
                return;
            }
            var frame = _hub.Snapshot();
            BoxPainter.Options = Options;
            BoxPainter.SiteDataAt = _catalog?.UpdatedAt;
            BoxPainter.Radar = Radar;
            BoxPainter.Editing = _editing;
            // The bar as drawn (a card while it follows the boxes' Cards look): the main delta every box shares
            // (DeltaMainRule, 2026-12-21 sweep T1/T7) puts the upper reference first only on a card.
            if (_deltaBar != null) BoxPainter.DeltaLook = _deltaBar.Shown;
            var gameOk = !OnlyWithGameInFront || _hub.DemoOn || _game.InFront;
            _padReader.Want(PadWanted(frame, gameOk, obs));
            // The photo DualSense's pictures are read ahead, on a worker thread, once a controller box of the
            // preset can show it: not at the box's first picture, when the car starts moving (2026-12-12, the review).
            var padBoxes = _preset != null && (_preset.Find(BoxKind.Pad) != null || _preset.Find(BoxKind.GhostPad) != null);
            if (padBoxes && PadBoxes.MayShowPhoto(Options)) ForzaPaddock.App.Pad.PadPhotoArt.Warm();
            // The photo Xbox's the same way (2026-12-15), each colour once a box can show it.
            if (padBoxes && PadBoxes.MayShowXboxPhoto(Options, white: false)) ForzaPaddock.App.Pad.XboxPhotoArt.Warm(white: false);
            if (padBoxes && PadBoxes.MayShowXboxPhoto(Options, white: true)) ForzaPaddock.App.Pad.XboxPhotoArt.Warm(white: true);
            // The championship follows the races even while the box is hidden (ADR-0030), and only with
            // the races box in the layout (item 7), or for the laps' condition (ADR-0042).
            var racesBox = _loaded && Races != null && _preset?.Find(BoxKind.Races) != null;
            var conditionReading = ConditionReading(frame);
            if (Races != null) Races.Logging = racesBox || ReadsCondition;
            FollowTrack(frame);
            if (racesBox) frame.Races = Races!.Board(_hub.LastCar(), Options);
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
            var readScreen = sheetReading || conditionReading || (_loaded && !_editing && !_hub.DemoOn && _game.InFront && (tunesReading || carReading || (racesBox && frame.Standing)));
            // The game is read behind the boxes only for the tunes and notes, whose cards a box can cover.
            // The races box lives beside the game's lists: it is only blanked out, never left out of the
            // captures, or it blinks in Moonlight and OBS (owner, 2026-12-04).
            var shown = _windows
                .Where(p => p.Value.Visible)
                .Select(p => new OwnBox(p.Value.Bounds, p.Value.Handle, (tunesReading || sheetReading) && p.Key.KindValue != BoxKind.Races))
                .ToList();
            _screens?.Want(readScreen ? _game.ScreenBounds : (Rectangle?)null, shown);
            if (racesBox || (ReadsCondition && Races != null)) Races!.Reading(readScreen && _screens != null && _screens.Available, WhyNotRead());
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
                if (kind == BoxKind.Delta && !wanted && _loaded && FinishHeld(frame)) wanted = true;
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
                    var aspect = _deltaBar.Shown.Aspect;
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

        private string WhyNotRead() => _screens == null || !_screens.Available ? "no Windows OCR" : !_game.InFront ? "game not in front" : _editing ? "placing the boxes"
            : _hub.DemoOn ? "test without the game" : "car moving or race on";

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
                case BoxKind.HudStrip:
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
                SurfaceNow = ForzaPaddock.Core.Pad.RaceSurface.Unknown;
                return null;
            }
            var starting = frame.Fresh && frame.Delta.InEvent && frame.Packet != null && frame.Packet.CurrentRaceTime < LapTracker.RestartClock;
            var slot = _hudSlot > 0 ? view.Slots.FirstOrDefault(s => s.Number == _hudSlot) : null;
            if (slot == null || starting)
            {
                slot = view.Now;
                _hudSlot = slot?.Number ?? 0;
            }
            SurfaceNow = ForzaPaddock.Core.Pad.RaceSurfaces.Of(slot?.Route);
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
            /// <summary>The same for a speedometer of light (2026-12-20).</summary>
            public Speedo.Light.LightShelf ScreenShelf { get; } = new Speedo.Light.LightShelf();
            public Speedo.Light.LightShelf ObsShelf { get; } = new Speedo.Light.LightShelf();
            public string Drawn = "", ObsDrawn = "";
            public float Aspect;
            /// <summary>An OBS page watches it now, and it has something to show.</summary>
            public bool ObsWanted;

            /// <summary>Lets go of the kept pictures (the box left the preset, or the boxes close).</summary>
            public void Forget()
            {
                lock (ScreenLayers) ScreenLayers.Clear();
                lock (ObsLayers) ObsLayers.Clear();
                ScreenShelf.Dispose();
                ObsShelf.Dispose();
                Drawn = ObsDrawn = "";
                ObsWanted = false;
            }
        }

        // The light speedometers' delta is the main delta every box shares (DeltaMainRule, 2026-12-21 sweep T1/T8): the number
        // the delta bar draws biggest, as the HUD strip and the minimap take it.
        private readonly ForzaPaddock.Core.Speedo.Light.LightFeed _lightFeed = new ForzaPaddock.Core.Speedo.Light.LightFeed
        {
            Main = s => DeltaMainRule.Of(BoxPainter.DeltaLook).Pick(s)?.Gap,
        };

        /// <summary>
        /// The surface of the championship's race being driven, when the app knows its route (with the races box in the
        /// layout); else unknown, and the wheels tell (<see cref="ForzaPaddock.Core.Speedo.Light.LightContext"/>).
        /// </summary>
        private ForzaPaddock.Core.Pad.RaceSurface SurfaceNow { get; set; }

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
            // A speedometer of light shows more than the reading: the track, the ghost and the situation it changes its look by.
            var light = design.Layout != SpeedoLayout.Light ? null
                : frame.Driving || !_editing ? _lightFeed.Read(frame, shown, time, units.ForLight, _hub.GhostKind, SurfaceNow)
                : ForzaPaddock.Core.Speedo.Light.LightFeed.Of(shown, time, units.ForLight);
            var key = Signature(design, shown, time, units) + (light == null ? "" : Speedo.Light.LightPainter.Signature(light)) + PictureKey(picture, kind);
            var onScreen = window != null && (force || key != speedo.Drawn);
            var forObs = obs && key != speedo.ObsDrawn && Obs!.Wants(ObsId(kind));
            if (!onScreen && !forObs) return;
            if (onScreen)
            {
                speedo.Drawn = key;
                window!.Alpha = BoxStyle.WindowAlphaOf(kind);
                PaintScreen(kind, window, (g, r) =>
                {
                    SpeedoPainter.Paint(g, r, design, shown, time, units, layers: speedo.ScreenLayers, picture: picture, light: light, shelf: speedo.ScreenShelf);
                });
            }
            if (forObs)
            {
                speedo.ObsDrawn = key;
                PaintObs(kind, placement!, (g, r) => SpeedoPainter.Paint(g, r, design, shown, time, units, layers: speedo.ObsLayers, picture: picture, light: light, shelf: speedo.ObsShelf), window);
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
            var design = _deltaBar.Shown;
            var frame = _hub.Snapshot();
            var time = _clock.Elapsed.TotalSeconds;
            var reading = _editing && !frame.Delta.InEvent ? DeltaBarDemo.At(time, design.Top) : DeltaBarReading.From(frame.Delta, design.Top);
            // The wide card keeps the finish with its sectors for a while (2026-12-20).
            if (design.Model == DeltaModel.CardWide && !(_editing && !frame.Delta.InEvent)) reading = _sectorHold.Next(frame.Delta, reading, time);
            // Past the scale, the arrow blinks: the picture changes with time too.
            var blinking = (reading.Top != null && Math.Abs(reading.Top.Delta) > design.range) ||
                           (reading.Session != null && Math.Abs(reading.Session.Delta) > design.range);
            var key = string.Join("|", Thousandths(reading.Top?.Delta), Thousandths(reading.Session?.Delta), Thousandths(reading.Estimate),
                                  reading.EstimateFrom?.ToString() ?? "", reading.Top?.Mark, reading.Session?.Mark, blinking ? (int)(time * 30.0) : 0) +
                      // The card the boxes' look may have put in the design's place, and the wide one's sectors (2026-12-19).
                      (design.IsCard ? CardKey(design, reading) : "") +
                      // Its background picture (2026-12-14): another frame of an animation is another picture.
                      PictureKey(design.Box.PictureShown(BoxKind.Delta), BoxKind.Delta) +
                      // Its text size (2026-12-20).
                      (design.TextScale == 1f ? "" : "|text:" + design.TextScale.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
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
                });
            }
            if (forObs)
            {
                _deltaObs = key;
                PaintObs(BoxKind.Delta, placement!, (g, r) => DeltaBarPainter.Paint(g, r, design, reading, time), window);
            }
        }

        /// <summary>
        /// The wide delta card keeps a finish (2026-12-20: the third sector "tem que ficar mais tempo na tela"): its box stays up
        /// although the event is over. The hold is fed here too, as the box hides before the bar is drawn again.
        /// </summary>
        private bool FinishHeld(Frame frame)
        {
            var design = _deltaBar?.Shown;
            if (design == null || design.Model != DeltaModel.CardWide) return false;
            var now = _clock.Elapsed.TotalSeconds;
            _sectorHold.Next(frame.Delta, DeltaBarReading.From(frame.Delta, design.Top), now);
            return _sectorHold.KeepsFinish(now);
        }

        private static string CardKey(DeltaBarDesign d, DeltaBarReading r)
        {
            var key = string.Join("/", "|card", d.Model, d.Box.fill, d.Box.opacity, d.Box.boxOpacity, BoxPainter.CardAccent.ToArgb());
            if (d.Model != DeltaModel.CardWide) return key;
            var s = r.Sectors;
            return string.Join("/", key, s.Current, Thousandths(s.Gaps[0]), Thousandths(s.Gaps[1]), Thousandths(s.Gaps[2]), s.Held[0], s.Held[1], s.Held[2]);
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
                               (int)(r.Power / 2000f), (int)(r.Boost * 10f), (int)(r.RpmRate / 500f), moving ? (int)(time * 60.0) : 0, clock, u.Key,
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
            Source = CarLinkSource.Screen,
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
            // A step of the keys in the last moment is let go: the windows go with the app, nothing is kept at teardown.
            _nudgeTimer.Dispose();
            _nudged = null;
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
