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
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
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
        // The speedometer and the delta bar have their own, faster timer: their needle and numbers move
        // at the screen's rate (ADR-0025).
        private readonly Timer _fast = new Timer { Interval = 15 };
        private readonly SpeedoAnimator _animator = new SpeedoAnimator();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        // What the speedometer and the delta bar show on the screen and in OBS now, to draw them only when it changes.
        private string _speedoDrawn = "", _speedoObs = "";
        private float _speedoAspect;
        private string _deltaDrawn = "", _deltaObs = "";
        private float _deltaAspect;
        // Counts the ticks that draw the boxes: the slow boxes are drawn at every few (see EveryTicks).
        private int _round;
        // OBS: the pictures drawn for it, and whether a page watches the fast boxes now.
        private readonly Dictionary<BoxKind, Bitmap> _obsPictures = new Dictionary<BoxKind, Bitmap>();
        private bool _obsSpeedo, _obsDelta;
        private readonly Dictionary<BoxPlacement, OverlayWindow> _windows = new Dictionary<BoxPlacement, OverlayWindow>();
        private readonly Lazy<Frame> _sample = new Lazy<Frame>(SampleFrame);
        private Preset? _preset;
        private bool _loaded;
        private bool _editing;
        private int _ticks;

        public OverlayManager(TelemetryHub hub, GameWindow game, ScreenWatcher? screens = null, CatalogStore? catalog = null, SpeedoStore? speedo = null,
                              DeltaBarStore? deltaBar = null)
        {
            _hub = hub;
            _game = game;
            _screens = screens;
            _catalog = catalog;
            _speedo = speedo;
            _deltaBar = deltaBar;
            _timer.Tick += (s, e) =>
            {
                if (++_beat % 2 == 0) Tick();
            };
            _timer.Start();
            _fast.Tick += (s, e) =>
            {
                DrawSpeedometer(force: false);
                DrawDeltaBar(force: false);
            };
            _fast.Start();
            if (speedo != null) speedo.Changed += () => _speedoDrawn = _speedoObs = "";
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
            var stale = entry == null || entry.Info.Ordinal != ordinal || (DateTime.UtcNow - entry.At).TotalSeconds > 5;
            var garage = Garage;
            if (stale && garage != null && System.Threading.Interlocked.Exchange(ref _carBusy, 1) == 0)
            {
                var catalog = _catalog?.Catalog;
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        if (catalog != null && garage.View().Ordinals.CarOf(ordinal) == null) garage.LearnFromSave(catalog);
                        _car = new CarEntry { Info = CarInfo.Build(ordinal, garage.View(), catalog), At = DateTime.UtcNow };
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

        private OverlayWindow? _notice;
        private readonly Timer _noticeTimer = new Timer { Interval = 2500 };

        /// <summary>
        /// A short notice over the game for 2.5 s (recording laps started or stopped by the keys), so the
        /// player knows without leaving the game.
        /// </summary>
        public void Notice(string text, bool on)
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
                using (var b = new SolidBrush(on ? Color.FromArgb(0xff, 0x4d, 0x4d) : Color.FromArgb(0x9a, 0xa1, 0xa9)))
                    g.FillEllipse(b, r.Height * 0.45f, (r.Height - dot) / 2f, dot, dot);
                using (var font = new Font("Segoe UI Semibold", r.Height * 0.34f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var format = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(text, font, Brushes.White, new RectangleF(r.Height * 0.45f + dot * 1.9f, 0f, r.Width - r.Height, r.Height), format);
            });
            if (!_notice.Visible) _notice.Show();
            _notice.KeepOnTop();
            _noticeTimer.Stop();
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
            if (_preset == null) return;
            foreach (var placement in _preset.Boxes.Where(b => b.KindValue.HasValue))
            {
                var window = new OverlayWindow { Editing = _editing };
                var key = placement;
                window.Placed += (s, e) => Remember(key, window);
                if (placement.KindValue == BoxKind.Races) window.HotClicked += (s, e) => ToggleOffMeta();
                _windows[placement] = window;
                Place(placement, window);
            }
            Tick();
        }

        /// <summary>The delta bar is never narrower than this share of the screen: below it, its names would not read.</summary>
        public const double DeltaMinWidth = 0.3;

        /// <summary>A box's width and height in pixels on a canvas of this size (the screen, or OBS's).</summary>
        private Size SizeOn(BoxPlacement b, Size canvas)
        {
            var width = Math.Max(60, (int)Math.Round(b.Width * canvas.Width));
            var height = Math.Max(30, (int)Math.Round(b.Height * canvas.Height));
            // The speedometer keeps its design's shape: its height follows its width.
            if (b.KindValue == BoxKind.Speedometer && _speedo != null) height = Math.Max(30, (int)Math.Round(width * _speedo.Current.Aspect));
            // So does the delta bar, never narrower than its minimum (a preset from before the bar had a small delta box).
            if (b.KindValue == BoxKind.Delta && _deltaBar != null)
            {
                width = Math.Max(width, (int)Math.Round(canvas.Width * DeltaMinWidth));
                height = Math.Max(30, (int)Math.Round(width * _deltaBar.Design.Aspect));
            }
            return new Size(width, height);
        }

        private void Place(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            var size = SizeOn(b, screen.Size);
            var bounds = new Rectangle(
                screen.Left + (int)Math.Round(b.X * screen.Width),
                screen.Top + (int)Math.Round(b.Y * screen.Height),
                size.Width,
                size.Height);
            if (w.Bounds != bounds) w.Bounds = bounds;
        }

        private void Remember(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            b.X = (w.Left - screen.Left) / (double)screen.Width;
            b.Y = (w.Top - screen.Top) / (double)screen.Height;
            b.Width = w.Width / (double)screen.Width;
            b.Height = w.Height / (double)screen.Height;
            b.Clamp();
            Moved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>A box's name in the OBS links: "delta", "speedometer", "tyres"…</summary>
        internal static string ObsId(BoxKind kind) => kind.ToString().ToLowerInvariant();

        /// <summary>The whole box's opacity of a kind of box (the speedometer has no box style).</summary>
        private double BoxOpacity(BoxKind kind)
        {
            if (kind == BoxKind.Speedometer) return 1.0;
            var style = kind == BoxKind.Delta && _deltaBar != null ? _deltaBar.Design.Box : BoxStyle;
            return style.WindowAlpha / 255.0;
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
        private void PublishToObs(BoxKind kind, BoxPlacement b, Action<Graphics, Rectangle> paint, OverlayWindow? onScreen = null)
        {
            var obs = Obs;
            // OBS open but nothing recorded: a picture every half second is enough (ObsServer.Wants).
            if (obs == null || !obs.Wants(ObsId(kind))) return;
            var size = SizeOn(b, ObsSize);
            var drawn = onScreen != null && onScreen.Visible && !_editing ? onScreen.Picture : null;
            if (drawn != null && PictureFit.CanStandIn(drawn.Width, drawn.Height, size.Width, size.Height))
            {
                obs.Publish(ObsId(kind), drawn);
                return;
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
                _screens?.Want(null);
                return;
            }
            var frame = _hub.Snapshot();
            BoxPainter.Mph = _speedo?.Units.Mph ?? false;
            BoxPainter.Options = Options;
            BoxPainter.Radar = Radar;
            BoxPainter.Editing = _editing;
            if (_deltaBar != null) BoxPainter.DeltaLook = _deltaBar.Design;
            var gameOk = !OnlyWithGameInFront || _hub.DemoOn || _game.InFront;
            // The championship follows the races even while the box is hidden (ADR-0030).
            var racesBox = _loaded && Races != null && _preset?.Find(BoxKind.Races) != null;
            if (racesBox)
            {
                Races!.Packet(frame.Fresh ? frame.Packet : null);
                frame.Races = Races.Board(_hub.LastCar(), Options);
            }
            // The screen is read only when a context box could show: in the menus, the game in front. The
            // championship's sign-up shows over the world with the car standing: read then too.
            var tunesReading = !frame.Driving && _preset?.Find(BoxKind.Tunes) != null;
            var readScreen = _loaded && !_editing && !_hub.DemoOn && _game.InFront && (tunesReading || (racesBox && frame.Standing));
            // The game is read behind the boxes only for the tunes and notes, whose cards a box can cover.
            // The races box lives beside the game's lists: it is only blanked out, never left out of the
            // captures, or it blinks in Moonlight and OBS (owner, 2026-12-04).
            var shown = _windows
                .Where(p => p.Value.Visible)
                .Select(p => new OwnBox(p.Value.Bounds, p.Value.Handle, tunesReading && p.Key.KindValue != BoxKind.Races))
                .ToList();
            _screens?.Want(readScreen ? _game.ScreenBounds : (Rectangle?)null, shown);
            frame.Screen = readScreen ? _screens?.State : null;
            if (frame.Packet != null && frame.Packet.HasCar && _preset?.Find(BoxKind.Car) != null) frame.Car = CarInfoFor(frame.Packet.CarOrdinal);
            var keepOnTop = ++_ticks % 30 == 0;
            _round++;
            foreach (var pair in _windows)
            {
                var kind = pair.Key.KindValue!.Value;
                var window = pair.Value;
                // Whether the box has something to show now; then on the screen (it can be off, for OBS
                // only, and waits for the game in front) and in OBS (whatever window is in front: the
                // stream shows the game).
                var wanted = _editing || (_loaded && BoxRules.ShouldShow(kind, frame));
                var show = wanted && (_editing || (OnScreen && gameOk));
                var forObs = obs != null && obs.Watched(ObsId(kind));
                if (!show && window.Visible) window.Hide();
                if (forObs && !wanted) obs!.Publish(ObsId(kind), null);
                if (kind == BoxKind.Speedometer)
                {
                    _obsSpeedo = forObs && wanted;
                    if (!show)
                    {
                        if (_obsSpeedo) DrawSpeedometer(force: false);
                        continue;
                    }
                    // A new design can have another shape: placed again even while editing.
                    var aspect = _speedo?.Current.Aspect ?? 1f;
                    if (!_editing || aspect != _speedoAspect) Place(pair.Key, window);
                    _speedoAspect = aspect;
                    if (!window.Visible)
                    {
                        _speedoDrawn = "";
                        window.Show();
                        DrawSpeedometer(force: true);
                    }
                    if (keepOnTop) window.KeepOnTop();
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
                    if (keepOnTop) window.KeepOnTop();
                    continue;
                }
                if (kind == BoxKind.Races) window.FollowCursor();
                if (!show && !(forObs && wanted)) continue;
                // A box that changes little is drawn at every few ticks; one just shown, at once.
                var due = _editing || (show && !window.Visible) || _round % EveryTicks(kind) == 0 || (kind == BoxKind.Races && _racesDirty);
                if (!due) continue;
                if (kind == BoxKind.Races) _racesDirty = false;
                var data = _editing && !frame.Driving ? _sample.Value : frame;
                if (_editing && (kind == BoxKind.Tunes || kind == BoxKind.CarNotes)) data.Screen = SampleScreen(_catalog?.Catalog);
                if (_editing && kind == BoxKind.Races) data.Races = Screens.RacesWatch.Sample(Races?.Routes, Options);
                var style = BoxStyle;
                if (show)
                {
                    if (!_editing) Place(pair.Key, window);
                    window.Alpha = style.WindowAlpha;
                    window.Render((g, r) =>
                    {
                        BoxPainter.Paint(kind, g, r, data, style);
                        if (_editing) BoxPainter.PaintEditing(kind, g, r);
                    });
                    // Only the races box's button takes the mouse; never while the boxes are placed.
                    if (kind == BoxKind.Races) window.HotArea = _editing ? null : BoxPainter.RacesButton;
                    if (!window.Visible) window.Show();
                    if (keepOnTop) window.KeepOnTop();
                }
                if (forObs && wanted) PublishToObs(kind, pair.Key, (g, r) => BoxPainter.Paint(kind, g, r, data, style), show ? window : null);
            }
        }

        /// <summary>
        /// How many ticks (about 31 ms each) between two pictures of a box. Drawing costs the same whether
        /// the box changed or not (owner, 2026-11-29: the game lost frames with the app on), and the car,
        /// its tunes and its notes change only now and then, the tyres and the slip warning slowly.
        /// </summary>
        internal static int EveryTicks(BoxKind kind)
        {
            switch (kind)
            {
                case BoxKind.Car:
                case BoxKind.Tunes:
                case BoxKind.CarNotes:
                case BoxKind.Races:
                    return 4;
                case BoxKind.Tyres:
                case BoxKind.Slip:
                    return 2;
                default:
                    return 1;
            }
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
        /// Draws the speedometer box, at its own rate: the shown needle eases toward the last reading at
        /// every picture, and a picture is only drawn when something in it changed. Also for OBS.
        /// </summary>
        private void DrawSpeedometer(bool force)
        {
            if (_speedo == null) return;
            _fast.Interval = _speedo.Fps == 30 ? 33 : 15;
            var window = VisibleWindow(BoxKind.Speedometer);
            var placement = PlacementOf(BoxKind.Speedometer);
            var obs = _obsSpeedo && Obs != null && placement != null;
            if (window == null && !obs) return;
            var design = _speedo.Current;
            var frame = _hub.Snapshot();
            var target = frame.Driving ? frame.Speedo : _editing ? SpeedoDemo.At(_animator.Time) : frame.Speedo;
            var shown = _animator.Step(target, design.smoothing);
            var units = _speedo.Units;
            var key = Signature(design, shown, _animator.Time, units);
            var onScreen = window != null && (force || key != _speedoDrawn);
            var forObs = obs && key != _speedoObs && Obs!.Wants(ObsId(BoxKind.Speedometer));
            if (!onScreen && !forObs) return;
            var time = _animator.Time;
            if (onScreen)
            {
                _speedoDrawn = key;
                window!.Render((g, r) =>
                {
                    SpeedoPainter.Paint(g, r, design, shown, time, units);
                    if (_editing) BoxPainter.PaintEditing(BoxKind.Speedometer, g, r);
                });
            }
            if (forObs)
            {
                _speedoObs = key;
                PublishToObs(BoxKind.Speedometer, placement!, (g, r) => SpeedoPainter.Paint(g, r, design, shown, time, units), window);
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
                                  reading.EstimateFrom?.ToString() ?? "", blinking ? (int)(time * 30.0) : 0);
            var onScreen = window != null && (force || key != _deltaDrawn);
            var forObs = obs && key != _deltaObs && Obs!.Wants(ObsId(BoxKind.Delta));
            if (!onScreen && !forObs) return;
            if (onScreen)
            {
                _deltaDrawn = key;
                window!.Alpha = design.Box.WindowAlpha;
                window.Render((g, r) =>
                {
                    DeltaBarPainter.Paint(g, r, design, reading, time);
                    if (_editing) BoxPainter.PaintEditing(BoxKind.Delta, g, r);
                });
            }
            if (forObs)
            {
                _deltaObs = key;
                PublishToObs(BoxKind.Delta, placement!, (g, r) => DeltaBarPainter.Paint(g, r, design, reading, time), window);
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
            var moving = r.SinceGearChange < 0.3f || (r.MaxRpm > 0f && r.Rpm >= r.MaxRpm * d.redline * 0.98f);
            var clock = d.Clock == SpeedoClock.Real ? DateTime.Now.Minute : d.Clock == SpeedoClock.Off ? 0 : (int)((d.Clock == SpeedoClock.RaceTime ? r.RaceTime : r.LapTime) * 10f);
            return string.Join("|", (int)(r.Rpm / 4f), (int)(r.Speed * 36f), r.Gear, r.Tc, r.Abs, r.Stab, (int)(r.Throttle * 30f), (int)(r.Brake * 30f),
                               (int)(r.Power / 2000f), (int)(r.Boost * 10f), (int)(r.RpmRate / 500f), moving ? (int)(time * 60.0) : 0, clock, u.Mph, u.Power,
                               GhostKey(d.showGhost ? r.Ghost : null), SpeedoPainter.GhostColour.ToArgb(),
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
            ordinals.Learn(1, car.id);
            var notes = new CarNotes();
            var note = notes.Edit(car.id);
            note.text = T.Get("notes.sampleCar");
            note.tunes[CarNotes.TuneKey(applied.Creator, applied.Name)] = T.Get("notes.sampleTune");
            return ScreenContext.Build(info, source, new GarageView(new[] { applied }, ordinals, notes, saveFound: true));
        }

        /// <summary>A moment of a made-up lap, so boxes have something to show while editing without the game.</summary>
        internal static Frame SampleFrame()
        {
            var session = new TelemetrySession();
            long now = 0;
            Frame? pick = null;
            foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
            {
                now += 16;
                session.Update(p, now);
                if (p.LapNumber == 1 && p.DistanceTraveled % 942f > 310f && p.DistanceTraveled % 942f < 330f)
                {
                    pick = session.Snapshot(now);
                    // A made-up car and tune, for the box while editing and in the pictures.
                    pick.Car = new CarInfo
                    {
                        Ordinal = p.CarOrdinal,
                        Name = "1987 FIAT Panda",
                        TuneName = "Rally de terra",
                        TuneCreator = T.Get("car.sampleTuner"),
                        TuneCode = "123 456 789",
                        TuneListed = true,
                        SaveFound = true,
                    };
                    break;
                }
            }
            return pick ?? session.Snapshot(now);
        }

        public void Dispose()
        {
            _timer.Dispose();
            _fast.Dispose();
            foreach (var w in _windows.Values) w.Dispose();
            foreach (var picture in _obsPictures.Values) picture.Dispose();
            _noticeTimer.Dispose();
            _notice?.Dispose();
            _obsPictures.Clear();
            _windows.Clear();
        }
    }
}
