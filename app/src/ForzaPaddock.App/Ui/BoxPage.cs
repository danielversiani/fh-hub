using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One overlay's tab (the owner, 2026-12-03: one tab per overlay, the live example in the middle and
    /// the options on the right): whether it shows in the game, the overlay drawing itself as it would over
    /// the game, and what it shows. The delta bar, the radar and the speedometer have pages of their own.
    /// </summary>
    internal sealed class BoxPage : Page
    {
        private readonly MainForm _app;
        private readonly BoxKind _kind;
        private readonly Toggle _show;
        private readonly BoxLive _live;
        private readonly List<Action<BoxOptions>> _loaders = new List<Action<BoxOptions>>();
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        public BoxPage(MainForm app, BoxKind kind) : base(T.Get("box." + kind))
        {
            _app = app;
            _kind = kind;
            var game = Content.Add(new Card(T.Get("boxpage.game.eyebrow"), T.Get("box." + kind), T.Get("boxpage.game.description")) { Highlight = true });
            _show = game.Add(new Toggle(T.Get("boxpage.show"), T.Get("boxinfo." + kind)));
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(_kind, _show.Checked);
            };

            var look = Content.Add(new Card(T.Get("boxpage.look.eyebrow"), T.Get("boxpage.look.title"), T.Get("boxpage.look." + kind)));
            var columns = look.Add(new Columns { StackBelow = Theme.S(760) });
            _live = columns.Add(new BoxLive(app, kind));
            var options = columns.Add(new Stack { Gap = Theme.S(6) });
            switch (kind)
            {
                case BoxKind.Inputs:
                    Choice(options, "boxopts.inputs.model", Enum.GetNames(typeof(InputsModel)), "boxopts.inputs.", o => o.inputs, (o, v) => o.inputs = v);
                    Check(options, "boxopts.ghostBars", o => o.ghostBars, (o, v) => o.ghostBars = v);
                    Check(options, "boxopts.ghostGraph", o => o.ghostGraph, (o, v) => o.ghostGraph = v);
                    Check(options, "boxopts.ghostBrakeOnly", o => o.ghostBrakeOnly, (o, v) => o.ghostBrakeOnly = v);
                    break;
                case BoxKind.Tyres:
                    Choice(options, "boxopts.tyres.model", Enum.GetNames(typeof(TyresModel)), "boxopts.tyres.", o => o.tyres, (o, v) => o.tyres = v);
                    break;
                case BoxKind.Slip:
                    Choice(options, "boxopts.slip.sensitivity", Enum.GetNames(typeof(SlipSensitivity)), "boxopts.slip.sensitivity.", o => o.slipSensitivity, (o, v) => o.slipSensitivity = v);
                    Check(options, "boxopts.warnSpin", o => o.warnSpin, (o, v) => o.warnSpin = v);
                    Check(options, "boxopts.warnLock", o => o.warnLock, (o, v) => o.warnLock = v);
                    Check(options, "boxopts.warnUnder", o => o.warnUnder, (o, v) => o.warnUnder = v);
                    Check(options, "boxopts.warnOver", o => o.warnOver, (o, v) => o.warnOver = v);
                    Check(options, "boxopts.slipCost", o => o.slipCost, (o, v) => o.slipCost = v);
                    break;
                case BoxKind.Races:
                    Choice(options, "boxopts.races.model", Enum.GetNames(typeof(RacesModel)), "boxopts.races.", o => o.races, (o, v) => o.races = v);
                    Check(options, "boxopts.racesCarPick", o => o.racesCarPick, (o, v) => o.racesCarPick = v);
                    Check(options, "boxopts.racesOffMeta", o => o.racesOffMeta, (o, v) => o.racesOffMeta = v);
                    Choice(options, "boxopts.racesHide", BoxOptions.RacesHideChoices.Select(s => s.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(), "boxopts.racesHide.",
                           o => o.racesHide.ToString(System.Globalization.CultureInfo.InvariantCulture),
                           (o, v) => o.racesHide = int.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    break;
            }
            // What every overlay shares: the background (in Layout) and where it sits (Edit boxes).
            options.Add(new TextBlock(T.Get("boxpage.shared"), Theme.Body(9f), Theme.Muted));
            var go = options.Add(new Row { Gap = Theme.S(10) });
            go.Add(new PillButton(T.Get("boxpage.toLayout"), PillKind.Secondary, Theme.Glyph.Grid, (s, e) => _app.Go("layout")));

            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
            _app.PresetsChanged += LoadShown;
        }

        private void Choice(Stack into, string key, string[] names, string prefix, Func<BoxOptions, string> get, Action<BoxOptions, string> set)
        {
            var row = into.Add(new ChoiceRow(T.Get(key), names.Select(n => (n, T.Get(prefix + n)))) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, row.Value));
            _loaders.Add(o => row.SetQuietly(get(o)));
        }

        private void Check(Stack into, string key, Func<BoxOptions, bool> get, Action<BoxOptions, bool> set)
        {
            var row = into.Add(new CheckRow(T.Get(key)) { Help = T.Get(key + ".help") });
            row.CheckedChanged += (s, e) => Change(o => set(o, row.Checked));
            _loaders.Add(o => row.SetQuietly(get(o)));
        }

        /// <summary>A choice changed: the overlays and the example follow at once, the file is written in a moment.</summary>
        private void Change(Action<BoxOptions> change)
        {
            if (_loading) return;
            change(_app.Settings.BoxOptions!);
            _app.ApplyBoxOptions();
            _live.Invalidate();
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        public override void Entered()
        {
            LoadShown();
            _loading = true;
            foreach (var load in _loaders) load(_app.Settings.BoxOptions!);
            _loading = false;
            _live.Invalidate();
        }

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Current.Find(_kind) != null);
            _loading = false;
        }

        public override void Tick() => _live.Step();
    }

    /// <summary>
    /// An overlay drawing itself at the size it has over a 1080p game: the game's telemetry while the
    /// player drives, else a lap the app makes up (the slip warnings take turns, so each can be seen).
    /// </summary>
    internal sealed class BoxLive : Control, IMeasure
    {
        private readonly MainForm _app;
        private readonly BoxKind _kind;
        private int _step;

        public BoxLive(MainForm app, BoxKind kind)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _app = app;
            _kind = kind;
        }

        public int HeightFor(int width) => Theme.S(_kind == BoxKind.Races ? 560 : _kind == BoxKind.Tunes || _kind == BoxKind.CarNotes || _kind == BoxKind.Radar ? 420 : 340);

        /// <summary>The next moment of the made-up lap (the app's clock ticks ten times a second).</summary>
        public void Step()
        {
            if (_app.IsPreview || !_app.Animates(this)) return;
            _step++;
            Invalidate();
        }

        private Frame Moment(out bool live)
        {
            var f = _app.Live();
            if (_kind == BoxKind.Races)
            {
                // The championship the player is in, else a made-up one.
                var options = _app.Settings.BoxOptions ?? new BoxOptions();
                var board = _app.IsPreview ? null : _app.Races.Board(_app.Hub.LastCar(), options);
                live = board != null;
                return new Frame { Races = board ?? Screens.RacesWatch.Sample(_app.Routes.Matcher.Routes, options) };
            }
            live = !_app.IsPreview && f.Fresh && f.Driving;
            if (live)
            {
                if ((_kind == BoxKind.Tunes || _kind == BoxKind.CarNotes) && f.Screen == null) f.Screen = BoxDemo.Screen(_app);
                return f;
            }
            var demo = BoxDemo.At(_app.IsPreview ? 0 : _step);
            if (_kind == BoxKind.Tunes || _kind == BoxKind.CarNotes) demo.Screen = BoxDemo.Screen(_app);
            if (_kind == BoxKind.Slip) BoxDemo.SlipTurn(demo, _app.IsPreview ? 0 : _step);
            return demo;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            var area = new Rectangle(0, 0, Width - 1, Height - 1);
            // A sky over a road, like the pictures of the boxes: the overlay reads over the game, not over the app.
            using (var path = Theme.Round(area, Theme.Corner))
            using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                g.FillPath(sky, path);

            var frame = Moment(out var live);
            var placement = Preset.Placement(_kind);
            var size = new Size(Math.Max(1, (int)Math.Round(placement.Width * 1920)), Math.Max(1, (int)Math.Round(placement.Height * 1080)));
            var room = new Size(area.Width - Theme.S(40), area.Height - Theme.S(64));
            var scale = Math.Min(Theme.K * 1.1f, Math.Min(room.Width / (float)size.Width, room.Height / (float)size.Height));
            var shown = new Size((int)(size.Width * scale), (int)(size.Height * scale));
            var at = new Point(area.Left + (area.Width - shown.Width) / 2, area.Top + Theme.S(36) + (room.Height - shown.Height) / 2);
            using (var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb))
            {
                using (var bg = Graphics.FromImage(box))
                {
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    BoxPainter.Paint(_kind, bg, new Rectangle(Point.Empty, size), frame, _app.Settings.Boxes);
                }
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                BoxBackground.DrawFaded(g, box, new Rectangle(at, shown), _kind == BoxKind.Speedometer ? 1f : (_app.Settings.Boxes ?? BoxStyle.Standard()).boxOpacity);
            }

            // Where the picture comes from.
            var label = live ? T.Get("boxpage.live")
                : T.Get(_kind == BoxKind.Races ? "boxpage.exampleRaces" : _kind == BoxKind.Tunes || _kind == BoxKind.CarNotes ? "boxpage.exampleScreen" : "boxpage.example");
            var font = Theme.BodySemibold(8.5f);
            var textSize = TextRenderer.MeasureText(label, font, Size.Empty, TextFormatFlags.NoPadding);
            var tag = new Rectangle(area.Left + Theme.S(12), area.Top + Theme.S(10), textSize.Width + Theme.S(live ? 30 : 18), Theme.S(22));
            Theme.Fill(g, tag, Theme.Corner, Color.FromArgb(190, 13, 15, 16));
            var textLeft = tag.Left + Theme.S(9);
            if (live)
            {
                var dot = new PointF(tag.Left + Theme.S(12), tag.Top + tag.Height / 2f);
                Theme.GlowDot(g, dot, Theme.Sf(3.5f), Theme.Ok);
                using (var b = new SolidBrush(Theme.Ok)) g.FillEllipse(b, dot.X - Theme.Sf(3.5f), dot.Y - Theme.Sf(3.5f), Theme.Sf(7), Theme.Sf(7));
                textLeft = tag.Left + Theme.S(21);
            }
            TextRenderer.DrawText(g, label, font, new Rectangle(textLeft, tag.Top, tag.Right - textLeft, tag.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>The made-up lap the overlay tabs play when the game is not sending: made once, ten moments a second.</summary>
    internal static class BoxDemo
    {
        private static List<Frame>? _frames;
        private static ForzaPaddock.Core.Screens.ScreenContext? _screen;

        public static Frame At(int step)
        {
            var frames = _frames ??= Make();
            return frames[((step % frames.Count) + frames.Count) % frames.Count];
        }

        // --preview keeps the made-up car: the same picture every time, and no tuner's name in it.
        public static ForzaPaddock.Core.Screens.ScreenContext Screen(MainForm app) => _screen ??= OverlayManager.SampleScreen(app.IsPreview ? null : app.Catalog.Catalog);

        /// <summary>The slip warnings take turns every 2.5 s, so the player sees each one and what it cost.</summary>
        public static void SlipTurn(Frame f, int step)
        {
            var states = new[]
            {
                new SlipState { Balance = Balance.Understeer, SpeedLost = 4.4f },
                new SlipState { Balance = Balance.Oversteer, SpeedLost = 1.8f },
                new SlipState { WheelSpin = true },
                new SlipState { Lockup = true },
            };
            var s = states[(step / 25) % states.Length];
            f.SlipAlert = s;
            f.LastSlip = s;
        }

        private static List<Frame> Make()
        {
            var frames = new List<Frame>();
            var session = new TelemetrySession();
            long now = 0;
            var n = 0;
            foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
            {
                now += 16;
                session.Update(p, now);
                // The second lap, with the first as the ghost; one moment in six (about ten a second).
                if (p.LapNumber != 1 || n++ % 6 != 0) continue;
                var f = session.Snapshot(now);
                f.Car = new CarInfo
                {
                    Ordinal = p.CarOrdinal,
                    Name = "1987 FIAT Panda",
                    TuneName = "Rally de terra",
                    TuneCreator = T.Get("car.sampleTuner"),
                    TuneCode = "123 456 789",
                    TuneListed = true,
                    SaveFound = true,
                };
                frames.Add(f);
            }
            if (frames.Count == 0) frames.Add(OverlayManager.SampleFrame());
            // In the pictures of --preview: the moment the boxes' pictures use, so they match.
            frames[0] = OverlayManager.SampleFrame();
            return frames;
        }
    }
}
