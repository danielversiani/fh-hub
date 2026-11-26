using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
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
        private readonly Timer _timer = new Timer { Interval = 33 };
        private readonly Dictionary<BoxPlacement, OverlayWindow> _windows = new Dictionary<BoxPlacement, OverlayWindow>();
        private readonly Lazy<Frame> _sample = new Lazy<Frame>(SampleFrame);
        private Preset? _preset;
        private bool _loaded;
        private bool _editing;
        private int _ticks;

        public OverlayManager(TelemetryHub hub, GameWindow game)
        {
            _hub = hub;
            _game = game;
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        /// <summary>Raised when a box was moved or resized while editing.</summary>
        public event EventHandler? Moved;

        public bool OnlyWithGameInFront { get; set; } = true;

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

        /// <summary>Adds or removes a kind of box from the preset being edited.</summary>
        public void SetBox(BoxKind kind, bool present)
        {
            if (_preset == null) return;
            var existing = _preset.Find(kind);
            if (present && existing == null)
            {
                var fresh = Preset.Default("").Find(kind);
                if (fresh != null) _preset.Boxes.Add(fresh);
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
                _windows[placement] = window;
                Place(placement, window);
            }
            Tick();
        }

        private void Place(BoxPlacement b, OverlayWindow w)
        {
            var screen = _game.ScreenBounds;
            var bounds = new Rectangle(
                screen.Left + (int)Math.Round(b.X * screen.Width),
                screen.Top + (int)Math.Round(b.Y * screen.Height),
                Math.Max(60, (int)Math.Round(b.Width * screen.Width)),
                Math.Max(30, (int)Math.Round(b.Height * screen.Height)));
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

        private void Tick()
        {
            if (_windows.Count == 0) return;
            var frame = _hub.Snapshot();
            var gameOk = !OnlyWithGameInFront || _hub.DemoOn || _game.InFront;
            var keepOnTop = ++_ticks % 30 == 0;
            foreach (var pair in _windows)
            {
                var kind = pair.Key.KindValue!.Value;
                var window = pair.Value;
                var show = _editing || (_loaded && gameOk && BoxRules.ShouldShow(kind, frame));
                if (!show)
                {
                    if (window.Visible) window.Hide();
                    continue;
                }
                if (!_editing) Place(pair.Key, window);
                var data = _editing && !frame.Driving ? _sample.Value : frame;
                window.Render((g, r) =>
                {
                    BoxPainter.Paint(kind, g, r, data);
                    if (_editing) BoxPainter.PaintEditing(kind, g, r);
                });
                if (!window.Visible) window.Show();
                if (keepOnTop) window.KeepOnTop();
            }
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
                    break;
                }
            }
            return pick ?? session.Snapshot(now);
        }

        public void Dispose()
        {
            _timer.Dispose();
            foreach (var w in _windows.Values) w.Dispose();
            _windows.Clear();
        }
    }
}
