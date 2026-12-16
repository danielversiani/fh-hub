using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The delta bar (the owner's design "A" of 2026-11-28): whether it shows in events, and its look.
    /// Every option is the player's, colours included (the owner found the first mockup's red hard to
    /// read), with a live preview over a bright sky or at night.
    /// </summary>
    internal sealed class DeltaPage : Page
    {
        private readonly MainForm _app;
        private readonly Toggle _show = new Toggle(T.Get("deltabar.show"), T.Get("deltabar.show.description"));
        private readonly DeltaBench _bench;
        private bool _loading;

        public DeltaPage(MainForm app) : base(T.Get("page.delta"))
        {
            _app = app;
            var game = Content.Add(new Card(T.Get("deltabar.game.eyebrow"), T.Get("deltabar.game.title"), T.Get("deltabar.game.description")));
            game.Highlight = true;
            game.Add(_show);
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(BoxKind.Delta, _show.Checked);
            };
            var look = Content.Add(new Card(T.Get("deltabar.look.eyebrow"), T.Get("deltabar.look.title"), T.Get("deltabar.look.description")));
            _bench = look.Add(new DeltaBench(app));
            _app.PresetsChanged += LoadShown;
        }

        public override void Entered()
        {
            LoadShown();
            _bench.Load();
        }

        public override void Tick() => _bench.Tick();

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Setup.Find(BoxKind.Delta) != null);
            _loading = false;
        }
    }

    /// <summary>
    /// The ghost radar (the owner, 2026-11-29): a variation of the delta bar, alone or with it. Its own tab
    /// since the layout of 2026-12-03.
    /// </summary>
    internal sealed class RadarPage : Page
    {
        private readonly MainForm _app;
        private readonly Toggle _show = new Toggle(T.Get("radar.show"), T.Get("radar.show.description"));
        private readonly RadarBench _radar;
        private readonly OwnOpacityRows _opacity;
        private readonly PictureRows _backdrop;
        /// <summary>Its own look (2026-12-15), like every overlay's.</summary>
        private readonly OwnLookRows _look;
        private bool _loading;

        public RadarPage(MainForm app) : base(T.Get("box.Radar"))
        {
            _app = app;
            var game = Content.Add(new Card(T.Get("deltabar.game.eyebrow"), T.Get("radar.cardTitle"), T.Get("radar.description")) { Highlight = true });
            game.Add(_show);
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(BoxKind.Radar, _show.Checked);
            };
            var look = Content.Add(new Card(T.Get("deltabar.look.eyebrow"), T.Get("deltabar.look.title"), T.Get("radar.look.description")));
            _radar = look.Add(new RadarBench(app));
            // Its own opacity, or the one all overlays share (2026-12-08: the owner wants the minimap lighter).
            _opacity = new OwnOpacityRows(app, BoxKind.Radar, () => _radar.Invalidate(true), c => look.Add(c));
            // Its background picture (2026-12-14), kept with the boxes' style like its opacities.
            _backdrop = new PictureRows(app, () => app.Settings.Boxes ??= BoxStyle.Standard(), BoxKind.Radar, () => _radar.Invalidate(true), c => look.Add(c));
            _look = new OwnLookRows(app, BoxKind.Radar, text: true, () => _radar.Invalidate(true), c => look.Add(c));
            _app.PresetsChanged += LoadShown;
        }

        public override void Entered()
        {
            LoadShown();
            _radar.Load();
            _opacity.Load();
            _backdrop.Load();
            _look.Load();
        }

        public override void Tick() => _backdrop.Tick();

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Setup.Find(BoxKind.Radar) != null);
            _loading = false;
        }
    }

    /// <summary>The preview and the options, side by side.</summary>
    internal sealed class DeltaBench : Control, IMeasure
    {
        private readonly MainForm _app;
        private readonly Row _sceneRow = new Row { Gap = Theme.S(10) };
        private readonly Segmented _scene = new Segmented(new[] { ("sky", T.Get("deltabar.preview.sky")), ("night", T.Get("deltabar.preview.night")) });
        private readonly DeltaPreview _preview;
        private readonly ScrollStack _props = new ScrollStack();
        private readonly List<Action<DeltaBarDesign>> _loaders = new List<Action<DeltaBarDesign>>();
        private readonly List<(Control row, Func<DeltaBarDesign, bool> applies)> _conditional = new List<(Control, Func<DeltaBarDesign, bool>)>();
        // A slider sends many changes a second: the settings file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _dirty;
        private bool _loading;
        private BoxStyleRows? _box;
        /// <summary>The bar's background picture (2026-12-14), kept in its own box (<see cref="DeltaBarDesign.Box"/>).</summary>
        private PictureRows? _backdrop;

        public DeltaBench(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _app = app;
            // In --preview the made-up lap stops at one moment, so the picture is the same every time.
            _preview = new DeltaPreview(app) { FixedTime = app.IsPreview ? DeltaBarDemo.Lap * 0.62 : (double?)null };
            Controls.Add(_sceneRow);
            Controls.Add(_preview);
            Controls.Add(_props);
            _sceneRow.Add(new TextBlock(T.Get("deltabar.preview.over"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            _sceneRow.Add(_scene);
            _scene.SetQuietly("sky");
            _scene.ValueChanged += (s, e) =>
            {
                _preview.Night = _scene.Value == "night";
                _preview.Invalidate();
            };
            BuildEditor();
            Load();
            _saveTimer.Tick += (s, e) => SaveNow();
        }

        private DeltaBarDesign Design => _app.DeltaBar.Design;

        public int HeightFor(int width) => Theme.S(620);

        /// <summary>Shows the look in use in every option.</summary>
        public void Load()
        {
            _loading = true;
            foreach (var load in _loaders) load(Design);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(Design);
            _box?.Load();
            _backdrop?.Load();
            _loading = false;
            _preview.Invalidate();
        }

        /// <summary>A few times a second while the tab shows: the background picture's line follows what is read and made of it.</summary>
        public void Tick() => _backdrop?.Tick();

        private void SaveNow()
        {
            _saveTimer.Stop();
            if (!_dirty) return;
            _dirty = false;
            _app.DeltaBar.Save();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SaveNow();
                _saveTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var gap = Theme.S(14);
            var propsWidth = Theme.S(320);
            var w = Math.Max(Theme.S(160), Width - propsWidth - gap);
            var rowHeight = _sceneRow.HeightFor(w);
            _sceneRow.SetBounds(0, 0, w, rowHeight);
            var top = rowHeight + Theme.S(10);
            _preview.SetBounds(0, top, w, Height - top);
            _props.SetBounds(Width - propsWidth, 0, propsWidth, Height);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            _sceneRow.BackColor = BackColor;
            _props.BackColor = BackColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        private void Edit(Action<DeltaBarDesign> change)
        {
            if (_loading) return;
            change(Design);
            Design.Clean();
            foreach (var (row, applies) in _conditional) row.Enabled = applies(Design);
            _app.DeltaBar.Touch();
            _dirty = true;
            _saveTimer.Stop();
            _saveTimer.Start();
            _preview.Invalidate();
        }

        private void BuildEditor()
        {
            var stack = _props.Content;
            stack.Padding = new Padding(0, 0, Theme.S(10), Theme.S(12));
            stack.Gap = Theme.S(2);

            var model = Section(T.Get("deltabar.section.model"), open: true);
            Choice(model, "deltabar.model", Options<DeltaModel>("model"), d => d.model, (d, v) => d.model = v);

            var refs = Section(T.Get("deltabar.section.refs"), open: true);
            Choice(refs, "deltabar.top", Options<DeltaTop>("top"), d => d.top, (d, v) => d.top = v);
            Check(refs, "deltabar.showNames", d => d.showNames, (d, v) => d.showNames = v);
            Check(refs, "deltabar.showEstimate", d => d.showEstimate, (d, v) => d.showEstimate = v);

            var ruler = Section(T.Get("deltabar.section.ruler"), open: true);
            Choice(ruler, "deltabar.range", DeltaBarDesign.Ranges.Select(r => (r.ToString(CultureInfo.InvariantCulture), "±" + r.ToString(T.Culture) + " s")),
                   d => d.range.ToString(CultureInfo.InvariantCulture), (d, v) => d.range = float.Parse(v, CultureInfo.InvariantCulture));
            Choice(ruler, "deltabar.decimals", new[] { ("2", 0.0.ToString("0.00", T.Culture)), ("3", 0.0.ToString("0.000", T.Culture)) }, d => d.decimals.ToString(CultureInfo.InvariantCulture), (d, v) => d.decimals = v == "3" ? 3 : 2);
            Choice(ruler, "deltabar.light", Options<DeltaLight>("light"), d => d.light, (d, v) => d.light = v);
            Choice(ruler, "deltabar.number", Options<DeltaNumber>("number"), d => d.number, (d, v) => d.number = v);
            Choice(ruler, "deltabar.font", Options<DeltaFont>("font"), d => d.font, (d, v) => d.font = v);
            Check(ruler, "deltabar.scaleNumbers", d => d.scaleNumbers, (d, v) => d.scaleNumbers = v);

            var colours = Section(T.Get("deltabar.section.colours"), open: true);
            var palettes = colours.Add(new ChoiceRow(T.Get("deltabar.palette"), DeltaPalette.All.Select(p => (p.Id, T.Get("deltabar.palette." + p.Id))), T.Get("deltabar.palette.pick")));
            palettes.ValueChanged += (s, e) =>
            {
                var palette = DeltaPalette.All.FirstOrDefault(p => p.Id == palettes.Value);
                if (palette == null) return;
                Edit(d => palette.ApplyTo(d));
                Load();
                palettes.SetQuietly("");
            };
            Colour(colours, "deltabar.colour.faster", d => d.fasterColour, (d, v) => d.fasterColour = v);
            Colour(colours, "deltabar.colour.slower", d => d.slowerColour, (d, v) => d.slowerColour = v);
            Colour(colours, "deltabar.colour.scale", d => d.scaleColour, (d, v) => d.scaleColour = v);
            Colour(colours, "deltabar.colour.text", d => d.textColour, (d, v) => d.textColour = v);
            Colour(colours, "deltabar.colour.accent", d => d.accentColour, (d, v) => d.accentColour = v);
            Check(colours, "deltabar.tintScale", d => d.tintScale, (d, v) => d.tintScale = v);
            Slider(colours, "deltabar.glow", 0, 100, 1, d => d.glow * 100f, (d, v) => d.glow = v / 100f, Percent);
            Choice(colours, "deltabar.outline", Options<DeltaOutline>("outline"), d => d.outline, (d, v) => d.outline = v);

            var background = Section(T.Get("deltabar.section.background"), open: true);
            _box = new BoxStyleRows(() => Design.Box, () => Edit(d => { }), c => background.Add(c));
            // Its picture (2026-12-14), in the bar's own box: the bar's design is written with it (Edit), so nothing else keeps it.
            _backdrop = new PictureRows(_app, () => Design.Box, BoxKind.Delta, () => Edit(d => { }), c => background.Add(c), keep: () => { });

            stack.Add(new Row()).Add(new PillButton(T.Get("deltabar.reset"), PillKind.Ghost, null, (s, e) =>
            {
                // Its background picture goes with the rest: the copy is deleted unless something else shows it.
                var pictures = Design.Box.Images.ToList();
                _app.DeltaBar.Reset();
                _dirty = false;
                Load();
                foreach (var name in pictures) ImageArt.Release(name, _app.ImagesInUse());
            }), fill: true);
        }

        private SectionHeader Section(string title, bool open)
        {
            var header = _props.Content.Add(new SectionHeader(_props.Content, title, open));
            header.Toggled += (s, e) => _props.PerformLayout();
            return header;
        }

        private void Slider(SectionHeader section, string key, float min, float max, float step, Func<DeltaBarDesign, float> get, Action<DeltaBarDesign, float> set,
                            Func<float, string> format, Func<DeltaBarDesign, bool>? applies = null)
        {
            var row = section.Add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Check(SectionHeader section, string key, Func<DeltaBarDesign, bool> get, Action<DeltaBarDesign, bool> set)
        {
            var row = section.Add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Edit(d => set(d, row.Checked));
            _loaders.Add(d => row.SetQuietly(get(d)));
        }

        private void Choice(SectionHeader section, string key, IEnumerable<(string, string)> options, Func<DeltaBarDesign, string> get, Action<DeltaBarDesign, string> set)
        {
            var row = section.Add(new ChoiceRow(T.Get(key), options) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            _loaders.Add(d => row.SetQuietly(get(d)));
        }

        private void Colour(SectionHeader section, string key, Func<DeltaBarDesign, string> get, Action<DeltaBarDesign, string> set)
        {
            var row = section.Add(new ColourRow(T.Get(key)) { Help = T.Help(key) });
            row.ColourChanged += (s, e) => Edit(d => set(d, SpeedoColour.Text(unchecked((uint)row.Colour.ToArgb()))));
            _loaders.Add(d => row.SetQuietly(SpeedoPainter.ColourOf(get(d))));
        }

        private static IEnumerable<(string, string)> Options<TEnum>(string prefix) where TEnum : struct =>
            Enum.GetNames(typeof(TEnum)).Select(n => (n, T.Get("deltabar." + prefix + "." + n)));

        private static string Percent(float v) => v.ToString("0", T.Culture) + "%";
    }

    /// <summary>The bar shown big, over a made-up scene: the live gaps in an event, a made-up lap otherwise.</summary>
    internal sealed class DeltaPreview : Control
    {
        private readonly MainForm _app;
        private readonly Timer _timer = new Timer { Interval = 16 };
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public DeltaPreview(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _app = app;
            _timer.Tick += (s, e) =>
            {
                if (_app.Animates(this)) Invalidate();
            };
            _timer.Start();
        }

        public bool Night { get; set; }

        /// <summary>The time in the made-up lap (fixed in --preview, so its picture is the same every time).</summary>
        public double? FixedTime { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var area = new RectangleF(0, 0, Width, Height);
            DeltaBarPainter.Scene(g, area, Night);
            var design = _app.DeltaBar.Design;
            var frame = _app.Live();
            var live = frame.Delta.InEvent && !_app.IsPreview;
            var time = FixedTime ?? _clock.Elapsed.TotalSeconds;
            var reading = live ? DeltaBarReading.From(frame.Delta, design.Top) : DeltaBarDemo.At(time, design.Top);
            var width = Math.Min(Width - Theme.Sf(32), DeltaBarDesign.Width * 1.25f * Theme.Sf(1));
            var bar = new RectangleF((Width - width) / 2f, Theme.Sf(22), width, width * design.Aspect);
            BoxBackground.PaintFaded(g, bar, design.Box.boxOpacity, (pg, r) => DeltaBarPainter.Paint(pg, r, design, reading, time, dropSmallText: false));
            var hint = live ? T.Get("deltabar.preview.live") : T.Get("deltabar.preview.demo");
            TextRenderer.DrawText(g, hint, Theme.Body(8.5f), new Rectangle(Theme.S(12), Height - Theme.S(26), Width - Theme.S(24), Theme.S(20)), Color.FromArgb(220, 255, 255, 255),
                                  TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}

namespace ForzaPaddock.App.Ui
{
    /// <summary>The ghost radar's preview and options, side by side, like the bar's.</summary>
    internal sealed class RadarBench : Control, IMeasure
    {
        private readonly MainForm _app;
        private readonly RadarPreview _preview;
        private readonly Stack _props = new Stack { Gap = Theme.S(2) };
        private readonly List<Action<GhostRadarDesign>> _loaders = new List<Action<GhostRadarDesign>>();
        /// <summary>The rows only one model uses: hidden while the other is chosen.</summary>
        private readonly List<Control> _mapRows = new List<Control>();
        private readonly List<Control> _closeRows = new List<Control>();
        /// <summary>The minimap's rows for one view: the whole route, or following the car.</summary>
        private readonly List<Control> _wholeRows = new List<Control>();
        private readonly List<Control> _followRows = new List<Control>();
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        public RadarBench(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _app = app;
            _preview = new RadarPreview(app) { FixedTime = app.IsPreview ? DeltaBarDemo.Lap * 0.62 : (double?)null };
            Controls.Add(_preview);
            Controls.Add(_props);
            Choice("radar.model", Enum.GetNames(typeof(RadarModel)).Select(n => (n, T.Get("radar.model." + n))), d => d.Model.ToString(), (d, v) => d.model = v);
            Choice("radar.reference", Enum.GetNames(typeof(GhostRef)).Select(n => (n, T.Get("radar.reference." + n))), d => d.reference, (d, v) => d.reference = v);
            // The minimap's own options (ADR-0029), then the close-up radar's.
            _mapRows.Add(Choice("radar.mapView", Enum.GetNames(typeof(MapView)).Select(n => (n, T.Get("radar.mapView." + n))), d => d.View.ToString(), (d, v) => d.mapView = v));
            _followRows.Add(Slider("radar.mapRange", GhostRadarDesign.MinMapRange, GhostRadarDesign.MaxMapRange, 10f, d => d.mapRange, (d, v) => d.mapRange = v,
                                   v => v.ToString("0", T.Culture) + " m"));
            _wholeRows.Add(Check("radar.fitTurn", d => d.fitTurn, (d, v) => d.fitTurn = v));
            _mapRows.Add(Slider("radar.dotSize", GhostRadarDesign.MinDot, GhostRadarDesign.MaxDot, 0.05f, d => d.dotSize, (d, v) => d.dotSize = v,
                                v => (v * 100f).ToString("0", T.Culture) + "%"));
            _mapRows.Add(Choice("radar.sectorBasis", Enum.GetNames(typeof(SectorBasis)).Select(n => (n, T.Get("radar.sectorBasis." + n))), d => d.Basis.ToString(), (d, v) => d.sectorBasis = v));
            _mapRows.Add(Check("radar.showSectors", d => d.showSectors, (d, v) => d.showSectors = v));
            _mapRows.Add(Check("radar.showTimes", d => d.showTimes, (d, v) => d.showTimes = v));
            _mapRows.Add(Check("radar.showPossibleBest", d => d.showPossibleBest, (d, v) => d.showPossibleBest = v));
            // The ghosts chosen per track (ADR-0029, stage 3) are picked in LABS › Voltas; here only whether the reference joins them.
            _mapRows.Add(Check("radar.alsoReference", d => d.alsoReference, (d, v) => d.alsoReference = v));
            _mapRows.Add(_props.Add(new TextBlock(T.Get("radar.chosen.help"), Theme.Body(8.5f), Theme.Muted)));
            _closeRows.Add(Choice("radar.range", GhostRadarDesign.Ranges.Select(r => (r.ToString(CultureInfo.InvariantCulture), r.ToString("0", T.Culture) + " m")),
                   d => d.range.ToString(CultureInfo.InvariantCulture), (d, v) => d.range = float.Parse(v, CultureInfo.InvariantCulture)));
            _closeRows.Add(Check("radar.showPath", d => d.showPath, (d, v) => d.showPath = v));
            _closeRows.Add(Check("radar.showRings", d => d.showRings, (d, v) => d.showRings = v));
            _closeRows.Add(Check("radar.showNumbers", d => d.showNumbers, (d, v) => d.showNumbers = v));
            var colour = _props.Add(new ColourRow(T.Get("radar.colour")));
            colour.ColourChanged += (s, e) => Edit(d => d.ghostColour = SpeedoColour.Text(unchecked((uint)colour.Colour.ToArgb())));
            _loaders.Add(d => colour.SetQuietly(SpeedoPainter.ColourOf(d.ghostColour)));
            _props.Add(new TextBlock(T.Get("radar.colours"), Theme.Body(8.5f), Theme.Muted));
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
            Load();
        }

        private GhostRadarDesign Design => _app.Settings.Radar!;

        public int HeightFor(int width) => Math.Max(Theme.S(380), _props.HeightFor(Theme.S(320)));

        public void Load()
        {
            _loading = true;
            foreach (var load in _loaders) load(Design);
            _loading = false;
            ShowModelRows();
            _preview.Invalidate();
        }

        private void ShowModelRows()
        {
            var map = Design.Model == RadarModel.Map;
            var follow = Design.View == MapView.Follow;
            foreach (var row in _mapRows) _props.Show(row, map);
            foreach (var row in _wholeRows) _props.Show(row, map && !follow);
            foreach (var row in _followRows) _props.Show(row, map && follow);
            foreach (var row in _closeRows) _props.Show(row, !map);
        }

        private void Edit(Action<GhostRadarDesign> change)
        {
            if (_loading) return;
            change(Design);
            Design.Clean();
            ShowModelRows();
            _app.ApplyBoxOptions();
            _saveTimer.Stop();
            _saveTimer.Start();
            _preview.Invalidate();
        }

        private Control Choice(string key, IEnumerable<(string, string)> options, Func<GhostRadarDesign, string> get, Action<GhostRadarDesign, string> set)
        {
            var row = _props.Add(new ChoiceRow(T.Get(key), options) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            _loaders.Add(d => row.SetQuietly(get(d)));
            return row;
        }

        private Control Slider(string key, float min, float max, float step, Func<GhostRadarDesign, float> get, Action<GhostRadarDesign, float> set, Func<float, string> format)
        {
            var row = _props.Add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            _loaders.Add(d => row.SetQuietly(get(d)));
            return row;
        }

        private Control Check(string key, Func<GhostRadarDesign, bool> get, Action<GhostRadarDesign, bool> set)
        {
            var row = _props.Add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Edit(d => set(d, row.Checked));
            _loaders.Add(d => row.SetQuietly(get(d)));
            return row;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var gap = Theme.S(14);
            var propsWidth = Theme.S(320);
            var w = Math.Max(Theme.S(160), Width - propsWidth - gap);
            _preview.SetBounds(0, 0, w, Height);
            _props.SetBounds(Width - propsWidth, 0, propsWidth, Height);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            _props.BackColor = BackColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_saveTimer.Enabled) _app.SaveSettings();
                _saveTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>The radar at its size in the game, over a made-up road: the live ghost in an event, a made-up one otherwise.</summary>
    internal sealed class RadarPreview : Control
    {
        private readonly MainForm _app;
        private readonly Timer _timer = new Timer { Interval = 33 };
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public RadarPreview(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _app = app;
            _timer.Tick += (s, e) =>
            {
                if (_app.Animates(this)) Invalidate();
            };
            _timer.Start();
        }

        /// <summary>The time in the made-up lap (fixed in --preview, so its picture is the same every time).</summary>
        public double? FixedTime { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var area = new RectangleF(0, 0, Width, Height);
            DeltaBarPainter.Scene(g, area, night: true);
            var design = _app.Settings.Radar!;
            var look = _app.DeltaBar.Design;
            var kind = design.Resolve(look.Top);
            var frame = _app.Live();
            var live = frame.Delta.InEvent && !_app.IsPreview;
            var time = FixedTime ?? _clock.Elapsed.TotalSeconds;
            // The size it has in the game at 1080p (its default place: 15% by 30% of the screen).
            var height = Math.Min(Height - Theme.S(44), Theme.S(330));
            var width = (int)(height * 0.89f);
            var box = new Rectangle((Width - width) / 2, Theme.S(14), width, height);
            var style = (_app.Settings.Boxes ?? BoxStyle.Standard()).ForBox(BoxKind.Radar);
            if (design.Model == RadarModel.Map)
            {
                var map = live ? MinimapReading.From(frame.Delta, kind, design.alsoReference) : MinimapDemo.At(time, kind);
                if (live && map.Path.Count < 2) map = MinimapDemo.At(time, kind);
                BoxBackground.PaintFaded(g, box, style.BoxOpacityOf(BoxKind.Radar), (pg, r) => BoxPainter.PaintMinimapBox(pg, Rectangle.Round(r), style, design, look, map));
            }
            else
            {
                var reading = live ? GhostRadarReading.From(frame.Delta, kind, design.range) : GhostRadarDemo.At(time, kind);
                BoxBackground.PaintFaded(g, box, style.BoxOpacityOf(BoxKind.Radar), (pg, r) => BoxPainter.PaintRadarBox(pg, Rectangle.Round(r), style, design, look, reading));
            }
            var hint = live ? T.Get("radar.preview.live") : T.Get("radar.preview.demo");
            TextRenderer.DrawText(g, hint, Theme.Body(8.5f), new Rectangle(Theme.S(12), Height - Theme.S(26), Width - Theme.S(24), Theme.S(20)), Color.FromArgb(220, 255, 255, 255),
                                  TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
