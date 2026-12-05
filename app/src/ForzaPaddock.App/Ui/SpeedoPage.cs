using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The speedometer (the owner's request of 2026-11-28, "highly configurable, like FH Companion's"):
    /// whether it shows, the units, the lights' sensitivity, and the designs: a gallery of styles and the
    /// player's own, a live preview and an editor with every option. A built-in style is never changed:
    /// the first change makes the player's copy of it, which is then edited.
    /// </summary>
    internal sealed class SpeedoPage : Page
    {
        private readonly MainForm _app;
        private readonly Card _game = new Card(T.Get("speedo.game.eyebrow"));
        private readonly Toggle _show = new Toggle(T.Get("speedo.show"), T.Get("speedo.show.description"));
        private readonly Segmented _speedUnit = new Segmented(new[] { ("kmh", "km/h"), ("mph", "mph") });
        private readonly Segmented _powerUnit = new Segmented(new[] { ("cv", "cv"), ("hp", "hp"), ("kw", "kW") });
        private readonly Segmented _fps = new Segmented(new[] { ("60", "60"), ("30", "30") });
        private readonly SliderRow _tc = new SliderRow(T.Get("speedo.lights.tc"), 0, 100);
        private readonly SliderRow _abs = new SliderRow(T.Get("speedo.lights.abs"), 0, 100);
        private readonly SliderRow _stab = new SliderRow(T.Get("speedo.lights.stab"), 0, 100);
        private readonly TextBlock _lightsStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly PillButton _keepCar;
        private readonly PillButton _forgetCar;
        private readonly TextBlock _engineStatus = new TextBlock("", Theme.Body(9f), Theme.Text);
        private readonly TextBlock _engineShifts = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly EngineChart _chart = new EngineChart();
        private readonly Toggle _slope = new Toggle(T.Get("speedo.slope"), T.Get("speedo.slope.description"));
        private readonly TextBlock _slopeNow = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly PillButton _forgetEngine;
        private readonly Workbench _bench;
        private int _car;
        private bool _loading;
        private int _ticks;

        public SpeedoPage(MainForm app) : base(T.Get("page.speedo"))
        {
            _app = app;

            // In the game: shown or not, the units and the frame rate.
            Content.Add(_game);
            _game.Highlight = true;
            _game.Add(_show);
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(BoxKind.Speedometer, _show.Checked);
            };
            var units = _game.Add(new Row { Gap = Theme.S(10) });
            units.Add(new TextBlock(T.Get("speedo.unit.speed"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_speedUnit);
            units.Add(new TextBlock("   " + T.Get("speedo.unit.power"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_powerUnit);
            units.Add(new TextBlock("   " + T.Get("speedo.unit.fps"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_fps);
            foreach (var s in new[] { _speedUnit, _powerUnit, _fps }) s.ValueChanged += (o, e) => SaveUnits();

            // The lights.
            var lights = Content.Add(new Card(T.Get("speedo.lights.eyebrow"), T.Get("speedo.lights.title"), T.Get("speedo.lights.description")));
            foreach (var slider in new[] { _tc, _abs, _stab })
            {
                lights.Add(slider);
                slider.ValueChanged += (s, e) => SaveSensitivity();
            }
            lights.Add(_lightsStatus);
            var carRow = lights.Add(new Row());
            _keepCar = carRow.Add(new PillButton(T.Get("speedo.lights.keep"), PillKind.Secondary, Theme.Glyph.Car, (s, e) => KeepForCar()));
            _forgetCar = carRow.Add(new PillButton(T.Get("speedo.lights.forget"), PillKind.Ghost, null, (s, e) => ForgetCar()));

            // The engine's curve, which the shift lights and arrows follow.
            var engine = Content.Add(new Card(T.Get("speedo.engine.eyebrow"), T.Get("speedo.engine.title"), T.Get("speedo.engine.description")));
            engine.Add(_engineStatus);
            engine.Add(_chart);
            engine.Add(_engineShifts);
            engine.Add(_slope);
            engine.Add(_slopeNow);
            _slope.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                _app.Settings.SlopeAware = _slope.Checked;
                _app.SaveSettings();
                _app.ApplyBoxOptions();
            };
            _forgetEngine = engine.Add(new Row()).Add(new PillButton(T.Get("speedo.engine.forget"), PillKind.Ghost, null, (s, e) => ForgetEngine()));

            // The designs.
            var designs = Content.Add(new Card(T.Get("speedo.designs.eyebrow"), T.Get("speedo.designs.title"), T.Get("speedo.designs.description")));
            _bench = designs.Add(new Workbench(app));
            _app.PresetsChanged += LoadShown;
            _app.Speedo.Changed += () => _game.Refresh(T.Format("speedo.game.title", Workbench.Shown(_app.Speedo.Current)));
        }

        public override void Entered()
        {
            LoadShown();
            _bench.Entered();
            LoadEngine();
        }

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Current.Find(BoxKind.Speedometer) != null);
            var u = _app.Speedo.Units;
            _speedUnit.SetQuietly(u.Mph ? "mph" : "kmh");
            _powerUnit.SetQuietly(u.Power);
            _fps.SetQuietly(_app.Speedo.Fps.ToString(CultureInfo.InvariantCulture));
            _slope.SetQuietly(_app.Settings.SlopeAware);
            _game.Refresh(T.Format("speedo.game.title", Workbench.Shown(_app.Speedo.Current)), T.Get("speedo.game.description"));
            _loading = false;
            LoadSensitivity(force: true);
        }

        public override void Tick()
        {
            LoadSensitivity(force: false);
            if (++_ticks % 5 == 0) LoadEngine();
            // The readings now, next to each slider: how close the light is to coming on.
            var f = _app.Live();
            var r = f.Speedo;
            var t = _app.Speedo.ThresholdsFor(_car);
            _tc.Note = f.Driving ? T.Format("speedo.lights.now", Share(r.SpinNow, t.Spin)) : "";
            _abs.Note = f.Driving ? T.Format("speedo.lights.now", Share(r.LockNow, t.Lock)) : "";
            _stab.Note = f.Driving ? T.Format("speedo.lights.now", Share(r.StabNow, t.StabWarn)) : "";
            foreach (var s in new[] { _tc, _abs, _stab }) s.Invalidate();
            // The slope now, so the player can see what the cues take in.
            var slope = !f.Driving ? "" : !_app.Settings.SlopeAware ? T.Get("speedo.slope.off")
                : T.Format(r.Grade >= 0.01f ? "speedo.slope.up" : r.Grade <= -0.01f ? "speedo.slope.down" : "speedo.slope.flat",
                           Math.Abs(r.Grade * 100f).ToString("0", CultureInfo.CurrentCulture)) + (r.Climbing ? "  ·  " + T.Get("speedo.slope.climbing") : "");
            if (_slopeNow.Text != slope)
            {
                _slopeNow.Text = slope;
                PerformLayout();
            }
        }

        /// <summary>The curve of the last car driven (a made-up one in --preview), with the gear and rpm now.</summary>
        private void LoadEngine()
        {
            var curve = _app.IsPreview ? EngineDemo.Curve() : _app.Hub.Engine();
            var f = _app.Live();
            var driving = f.Driving && f.Packet != null && !_app.IsPreview;
            _chart.Curve = curve;
            _chart.PowerUnit = _app.Speedo.Units.Power;
            _chart.Gear = _app.IsPreview ? 3 : driving ? f.Packet!.Gear : 0;
            _chart.Rpm = _app.IsPreview ? 5600f : driving ? f.Packet!.CurrentEngineRpm : 0f;
            _chart.Invalidate();
            _forgetEngine.Enabled = curve != null && !_app.IsPreview;
            if (curve == null)
            {
                _engineStatus.Text = T.Get("speedo.engine.none");
                _engineShifts.Text = "";
                _game.Parent?.PerformLayout();
                return;
            }
            var name = _app.IsPreview ? T.Get("speedo.engine.demo") : _app.CarName(curve.CarOrdinal);
            if (name.Length == 0) name = T.Format("car.number", curve.CarOrdinal);
            name += " · PI " + curve.PerformanceIndex.ToString(CultureInfo.InvariantCulture);
            var n0 = CultureInfo.CurrentCulture;
            if (!curve.Ready)
            {
                _engineStatus.Text = T.Format("speedo.engine.learning", name, ((int)Math.Round(curve.Coverage * 100f)).ToString(n0));
                _engineShifts.Text = "";
            }
            else
            {
                var unit = _app.Speedo.Units.Power;
                _engineStatus.Text = T.Format("speedo.engine.ready", name,
                    SpeedoMath.PowerIn(curve.PeakPower, unit).ToString("N0", n0) + " " + (unit == "kw" ? "kW" : unit), curve.PeakPowerRpm.ToString("N0", n0),
                    curve.PeakTorque.ToString("N0", n0), curve.PeakTorqueRpm.ToString("N0", n0));
                var shifts = new List<string>();
                for (var gear = 1; gear < EngineCurve.MaxGears; gear++)
                    if (curve.KnowsGear(gear)) shifts.Add(gear.ToString(CultureInfo.InvariantCulture) + "›" + (gear + 1).ToString(CultureInfo.InvariantCulture) + " " + curve.ShiftPoint(gear).ToString("N0", n0));
                _engineShifts.Text = shifts.Count == 0 ? T.Get("speedo.engine.noGears") : T.Format("speedo.engine.shifts", string.Join("  ·  ", shifts));
            }
            _game.Parent?.PerformLayout();
        }

        private void ForgetEngine()
        {
            var curve = _app.Hub.Engine();
            if (curve == null) return;
            if (!Dialogs.Confirm(FindForm(), T.Get("speedo.engine.forget"), T.Get("speedo.engine.forget.question"), T.Get("speedo.engine.forget.button"), danger: true)) return;
            _app.Hub.ForgetEngine(curve.Key);
            LoadEngine();
        }

        private static string Share(float value, float threshold) =>
            Math.Min(999, (int)Math.Round(100f * value / Math.Max(0.01f, threshold))).ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>The sliders follow the car being driven: its own values, or the general ones.</summary>
        private void LoadSensitivity(bool force)
        {
            var f = _app.Live();
            var car = f.Driving && f.Packet != null ? f.Packet.CarOrdinal : 0;
            if (!force && car == _car) return;
            _car = car;
            var own = car > 0 ? _app.Speedo.CarSensitivity(car) : null;
            var values = own ?? _app.Speedo.GeneralSensitivity;
            _tc.SetQuietly(values[0]);
            _abs.SetQuietly(values[1]);
            _stab.SetQuietly(values[2]);
            var name = car > 0 ? _app.CarName(car) : "";
            if (name.Length == 0 && car > 0) name = T.Format("car.number", car);
            _lightsStatus.Text = car == 0 ? T.Get("speedo.lights.noCar") : own != null ? T.Format("speedo.lights.own", name) : T.Format("speedo.lights.general", name);
            _game.Parent?.PerformLayout();
            _keepCar.Enabled = car > 0;
            _forgetCar.Enabled = own != null;
        }

        private void SaveSensitivity()
        {
            _app.Speedo.SetSensitivity(_car, (int)_tc.Value, (int)_abs.Value, (int)_stab.Value);
        }

        private void KeepForCar()
        {
            _app.Speedo.KeepForCar(_car, (int)_tc.Value, (int)_abs.Value, (int)_stab.Value);
            LoadSensitivity(force: true);
        }

        private void ForgetCar()
        {
            _app.Speedo.ForgetCar(_car);
            LoadSensitivity(force: true);
        }

        private void SaveUnits()
        {
            if (_loading) return;
            _app.Speedo.SetUnits(_speedUnit.Value, _powerUnit.Value, _fps.Value == "30" ? 30 : 60);
            _bench.Redraw();
        }
    }

    /// <summary>The gallery, the preview and the editor, side by side.</summary>
    internal sealed class Workbench : Control, IMeasure
    {
        private readonly MainForm _app;
        private readonly ScrollStack _gallery = new ScrollStack();
        /// <summary>The styles as pictures, in a box floating over the preview's left side (the owner's mockup, 2026-12-03).</summary>
        private readonly FloatBox _galleryBox;
        private readonly ScrollStack _props = new ScrollStack();
        private readonly TextBlock _title = new TextBlock("", Theme.Display(17f), Theme.Text) { SingleLine = true };
        private readonly TextBlock _status = new TextBlock("", Theme.Body(8.75f), Theme.Muted) { SingleLine = true };
        private readonly Row _actions = new Row();
        private readonly PillButton _use;
        private readonly PillButton _copy;
        private readonly PillButton _delete;
        private readonly SpeedoPreview _preview;
        private readonly List<DesignTile> _tiles = new List<DesignTile>();
        private readonly List<Action<SpeedoDesign>> _loaders = new List<Action<SpeedoDesign>>();
        private readonly List<(Control row, Func<SpeedoDesign, bool> applies)> _conditional = new List<(Control, Func<SpeedoDesign, bool>)>();
        private readonly Field _name = new Field();
        // A slider sends many changes a second: the file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private SpeedoDesign? _unsaved;
        private SpeedoDesign _shown;
        private bool _loading;

        public Workbench(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _app = app;
            _shown = app.Speedo.Current;
            // In --preview the made-up drive stops at one moment, so the picture is the same every time.
            _preview = new SpeedoPreview(app) { Design = _shown, FixedTime = app.IsPreview ? 6.8 : (double?)null };
            _galleryBox = new FloatBox(_gallery);
            Controls.Add(_title);
            Controls.Add(_status);
            Controls.Add(_actions);
            Controls.Add(_preview);
            Controls.Add(_props);
            // Inside the preview, over its left side (a child, so it is always drawn on top of it).
            _preview.Controls.Add(_galleryBox);
            _use = _actions.Add(new PillButton(T.Get("speedo.use"), PillKind.Primary, Theme.Glyph.Check, (s, e) => Use()));
            _copy = _actions.Add(new PillButton(T.Get("speedo.copy"), PillKind.Secondary, Theme.Glyph.Add, (s, e) => Select(_app.Speedo.CopyAsMine(_shown), rebuild: true)));
            _delete = _actions.Add(new PillButton(T.Get("button.delete"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => Delete()));
            BuildEditor();
            BuildGallery();
            Load(_shown);
            _app.Speedo.Changed += RefreshInUse;
            _saveTimer.Tick += (s, e) => SaveNow();
        }

        private void SaveNow()
        {
            _saveTimer.Stop();
            var d = _unsaved;
            _unsaved = null;
            if (d != null) _app.Speedo.Save(d);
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

        /// <summary>How a design's name shows: the built-in styles in the app's language.</summary>
        public static string Shown(SpeedoDesign d)
        {
            if (!d.BuiltIn) return d.name;
            var key = "style." + d.name;
            var text = T.Get(key);
            return text == key ? d.name : text;
        }

        public int HeightFor(int width) => Theme.S(700);

        public void Entered()
        {
            RefreshInUse();
        }

        /// <summary>Draws the preview and the pictures again (after the units changed).</summary>
        public void Redraw()
        {
            foreach (var tile in _tiles) tile.Stale();
            _preview.Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var gap = Theme.S(14);
            var galleryWidth = Theme.S(196);
            var propsWidth = Theme.S(320);
            var h = Height;
            _props.SetBounds(Width - propsWidth, 0, propsWidth, h);
            var w = Math.Max(Theme.S(120), Width - propsWidth - gap);
            _title.SetBounds(0, 0, w, Theme.S(28));
            _status.SetBounds(0, Theme.S(28), w, Theme.S(18));
            var actionsHeight = _actions.HeightFor(w);
            _actions.SetBounds(0, Theme.S(52), w, actionsHeight);
            var top = Theme.S(52) + actionsHeight + Theme.S(10);
            _preview.SetBounds(0, top, w, h - top);
            // The styles float inside the preview, on its left; the speedometer is drawn beside them.
            var inset = Theme.S(12);
            _galleryBox.SetBounds(inset, inset, galleryWidth, Math.Max(Theme.S(120), h - top - inset * 2));
            _preview.LeftInset = galleryWidth + inset;
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            foreach (Control c in Controls)
                if (!(c is SpeedoPreview) && !(c is FloatBox)) c.BackColor = BackColor;
            _props.BackColor = BackColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
        }

        // ---- The gallery ----

        private void BuildGallery()
        {
            _tiles.Clear();
            _gallery.Content.Clear();
            _gallery.Content.Gap = Theme.S(10);
            _gallery.Content.Padding = new Padding(0, 0, Theme.S(8), Theme.S(8));
            _gallery.Content.Add(new TextBlock(T.Get("speedo.gallery.styles").ToUpper(CultureInfo.CurrentCulture), Theme.Eyebrow, Theme.Muted));
            foreach (var d in SpeedoStyles.BuiltIn) AddTile(d);
            _gallery.Content.Add(new TextBlock(T.Get("speedo.gallery.mine").ToUpper(CultureInfo.CurrentCulture), Theme.Eyebrow, Theme.Muted));
            if (_app.Speedo.Mine.Count == 0) _gallery.Content.Add(new TextBlock(T.Get("speedo.gallery.none"), Theme.Body(8.75f), Theme.Faint));
            foreach (var d in _app.Speedo.Mine) AddTile(d);
            // Files: a design from someone else in, the one shown out.
            _gallery.Content.Add(new Row()).Add(new PillButton(T.Get("speedo.import"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => Import()), fill: true);
            _gallery.Content.Add(new Row()).Add(new PillButton(T.Get("speedo.export"), PillKind.Secondary, Theme.Glyph.Open, (s, e) => Export()), fill: true);
            _gallery.PerformLayout();
            RefreshInUse();
        }

        private void AddTile(SpeedoDesign d)
        {
            var tile = _gallery.Content.Add(new DesignTile(d, _app.Speedo));
            tile.Click += (s, e) => Select(d, rebuild: false);
            _tiles.Add(tile);
        }

        private void RefreshInUse()
        {
            foreach (var t in _tiles)
            {
                t.Selected = ReferenceEquals(t.Design, _shown);
                t.InUse = _app.Speedo.IsCurrent(t.Design);
            }
            _use.Set(_app.Speedo.IsCurrent(_shown) ? T.Get("speedo.inUse") : T.Get("speedo.use"), _app.Speedo.IsCurrent(_shown) ? PillKind.Secondary : PillKind.Primary);
            _use.Enabled = !_app.Speedo.IsCurrent(_shown);
        }

        private void Select(SpeedoDesign d, bool rebuild)
        {
            SaveNow();
            _shown = d;
            if (rebuild) BuildGallery();
            Load(d);
            RefreshInUse();
            var tile = _tiles.Find(t => ReferenceEquals(t.Design, d));
            if (tile != null) _gallery.ScrollControlIntoView(tile);
        }

        private void Use()
        {
            _app.Speedo.Use(_shown);
            RefreshInUse();
        }

        private void Delete()
        {
            if (_shown.BuiltIn) return;
            _unsaved = null;
            _saveTimer.Stop();
            if (!Dialogs.Confirm(FindForm(), T.Get("speedo.delete.title"), T.Format("speedo.delete.question", _shown.name), T.Get("button.delete"), danger: true)) return;
            _app.Speedo.Delete(_shown);
            Select(_app.Speedo.Current, rebuild: true);
        }

        private void Import()
        {
            using (var dialog = new OpenFileDialog { Filter = T.Get("speedo.fileFilter"), Title = T.Get("speedo.import") })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                var d = _app.Speedo.Import(dialog.FileName);
                if (d == null)
                {
                    _status.Text = T.Get("speedo.import.bad");
                    return;
                }
                Select(d, rebuild: true);
                _status.Text = T.Format("speedo.import.done", d.name);
            }
        }

        private void Export()
        {
            var file = new string(_shown.name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray()) + ".json";
            using (var dialog = new SaveFileDialog { Filter = T.Get("speedo.fileFilter"), FileName = file, Title = T.Get("speedo.export") })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    SpeedoStore.Export(_shown, dialog.FileName);
                    _status.Text = T.Format("speedo.export.done", Path.GetFileName(dialog.FileName));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    _status.Text = ex.Message;
                }
            }
        }

        // ---- The editor ----

        /// <summary>Shows a design in the editor and the preview, without changing it.</summary>
        private void Load(SpeedoDesign d)
        {
            _loading = true;
            _preview.Design = d;
            _title.Text = Shown(d);
            _status.Text = d.BuiltIn ? T.Get("speedo.builtIn") : T.Get("speedo.mine");
            _name.Box.Text = Shown(d);
            _name.Box.ReadOnly = d.BuiltIn;
            foreach (var load in _loaders) load(d);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(d);
            _delete.Enabled = !d.BuiltIn;
            _loading = false;
            _preview.Invalidate();
        }

        /// <summary>
        /// Changes the design shown. A built-in style is copied first (and the copy takes its place in
        /// the game, when the style was in use), so the styles always stay as they came.
        /// </summary>
        private void Edit(Action<SpeedoDesign> change)
        {
            if (_loading) return;
            var d = _shown;
            if (d.BuiltIn)
            {
                var inUse = _app.Speedo.IsCurrent(d);
                d = _app.Speedo.CopyAsMine(d);
                if (inUse) _app.Speedo.Use(d);
                _shown = d;
                BuildGallery();
                _loading = true;
                _title.Text = d.name;
                _name.Box.Text = d.name;
                _name.Box.ReadOnly = false;
                _delete.Enabled = true;
                _loading = false;
                _status.Text = T.Format("speedo.copied", d.name);
                _preview.Design = d;
            }
            change(d);
            d.Clean();
            foreach (var (row, applies) in _conditional) row.Enabled = applies(d);
            if (_unsaved != null && !ReferenceEquals(_unsaved, d)) SaveNow();
            _unsaved = d;
            _saveTimer.Stop();
            _saveTimer.Start();
            _app.Speedo.Touch();
            _tiles.Find(t => ReferenceEquals(t.Design, d))?.Stale();
            _preview.Invalidate();
        }

        private void BuildEditor()
        {
            var stack = _props.Content;
            stack.Padding = new Padding(0, 0, Theme.S(10), Theme.S(12));
            stack.Gap = Theme.S(2);

            var general = Section(T.Get("speedo.section.general"), open: true);
            general.Add(new TextBlock(T.Get("speedo.name"), Theme.Body(9f), Theme.Text));
            general.Add(_name);
            _name.Box.Leave += (s, e) => Rename();
            _name.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Rename();
            };
            var themes = general.Add(new ChoiceRow(T.Get("speedo.theme"), SpeedoTheme.All.Select(t => (t.Name, ThemeName(t.Name))), T.Get("speedo.theme.pick")));
            themes.ValueChanged += (s, e) =>
            {
                var theme = SpeedoTheme.All.FirstOrDefault(t => t.Name == themes.Value);
                if (theme == null) return;
                Edit(d => theme.ApplyTo(d));
                Reload();
                themes.SetQuietly("");
            };
            Choice(general, "speedo.layout", Options<SpeedoLayout>("layout"), d => d.layout, (d, v) => d.layout = v);

            var gauge = Section(T.Get("speedo.section.gauge"), open: false);
            Choice(gauge, "speedo.fill", Options<SpeedoFill>("fill"), d => d.fill, (d, v) => d.fill = v);
            Slider(gauge, "speedo.segments", 4, 120, 1, d => d.segments, (d, v) => d.segments = (int)v, Whole, d => d.Fill != SpeedoFill.Smooth);
            Slider(gauge, "speedo.thickness", 1, 60, 1, d => d.thickness, (d, v) => d.thickness = v, Whole);
            Slider(gauge, "speedo.start", 0, 359, 1, d => d.startAngle, (d, v) => d.startAngle = v, Degrees, d => d.IsRound);
            Slider(gauge, "speedo.sweep", 60, 340, 1, d => d.sweepAngle, (d, v) => d.sweepAngle = v, Degrees, d => d.IsRound);
            Choice(gauge, "speedo.needle", Options<SpeedoNeedle>("needle"), d => d.needle, (d, v) => d.needle = v, d => d.IsRound);
            Check(gauge, "speedo.ticks", d => d.ticks, (d, v) => d.ticks = v, d => d.IsRound);
            Check(gauge, "speedo.tickNumbers", d => d.tickNumbers, (d, v) => d.tickNumbers = v, d => d.IsRound);
            Slider(gauge, "speedo.minorTicks", 0, 9, 1, d => d.minorTicks, (d, v) => d.minorTicks = (int)v, Whole, d => d.IsRound && d.ticks);
            Check(gauge, "speedo.gradient", d => d.gradient, (d, v) => d.gradient = v);
            Slider(gauge, "speedo.redline", 50, 100, 1, d => d.redline * 100f, (d, v) => d.redline = v / 100f, Percent);

            var colours = Section(T.Get("speedo.section.colours"), open: false);
            Colour(colours, "speedo.colour.background", d => d.background, (d, v) => d.background = SpeedoColour.WithAlpha(v, SpeedoColour.Alpha(d.background)));
            Slider(colours, "speedo.colour.opacity", 0, 100, 1, d => SpeedoColour.Alpha(d.background) / 2.55f, (d, v) => d.background = SpeedoColour.WithAlpha(d.background, (int)Math.Round(v * 2.55f)), Percent);
            Colour(colours, "speedo.colour.frame", d => d.frameColour, (d, v) => d.frameColour = v);
            Colour(colours, "speedo.colour.track", d => d.trackColour, (d, v) => d.trackColour = SpeedoColour.WithAlpha(v, Math.Max(40, SpeedoColour.Alpha(d.trackColour))));
            Colour(colours, "speedo.colour.low", d => d.lowColour, (d, v) => d.lowColour = v);
            Colour(colours, "speedo.colour.high", d => d.highColour, (d, v) => d.highColour = v);
            Colour(colours, "speedo.colour.redline", d => d.redlineColour, (d, v) => d.redlineColour = v);
            Colour(colours, "speedo.colour.needle", d => d.needleColour, (d, v) => d.needleColour = v);
            Colour(colours, "speedo.colour.text", d => d.textColour, (d, v) => d.textColour = v);
            Colour(colours, "speedo.colour.dim", d => d.dimColour, (d, v) => d.dimColour = v);
            Colour(colours, "speedo.colour.accent", d => d.accentColour, (d, v) => d.accentColour = v);

            var motion = Section(T.Get("speedo.section.motion"), open: false);
            Slider(motion, "speedo.glow", 0, 100, 1, d => d.glow * 100f, (d, v) => d.glow = v / 100f, Percent);
            Check(motion, "speedo.glowFollowsRpm", d => d.glowFollowsRpm, (d, v) => d.glowFollowsRpm = v, d => d.glow > 0f);
            Check(motion, "speedo.redlinePulse", d => d.redlinePulse, (d, v) => d.redlinePulse = v);
            Check(motion, "speedo.limiterFlash", d => d.limiterFlash, (d, v) => d.limiterFlash = v);
            Check(motion, "speedo.gearPop", d => d.gearPop, (d, v) => d.gearPop = v);
            Slider(motion, "speedo.smoothing", 0, 95, 1, d => d.smoothing * 100f, (d, v) => d.smoothing = v / 100f, Percent);

            var frame = Section(T.Get("speedo.section.frame"), open: false);
            Choice(frame, "speedo.frame", Options<SpeedoFrame>("frame"), d => d.frame, (d, v) => d.frame = v);
            Check(frame, "speedo.plate", d => d.plate, (d, v) => d.plate = v);
            Slider(frame, "speedo.corners", 0, 40, 1, d => d.cornerRadius, (d, v) => d.cornerRadius = v, Whole);
            Choice(frame, "speedo.font", Options<SpeedoFont>("font"), d => d.font, (d, v) => d.font = v);
            Check(frame, "speedo.italic", d => d.italic, (d, v) => d.italic = v);
            Slider(frame, "speedo.speedSize", 40, 250, 5, d => d.speedSize * 100f, (d, v) => d.speedSize = v / 100f, Percent);
            Slider(frame, "speedo.gearSize", 40, 250, 5, d => d.gearSize * 100f, (d, v) => d.gearSize = v / 100f, Percent);

            var shows = Section(T.Get("speedo.section.shows"), open: true);
            Check(shows, "speedo.showSpeed", d => d.showSpeed, (d, v) => d.showSpeed = v);
            Check(shows, "speedo.showUnit", d => d.showUnit, (d, v) => d.showUnit = v, d => d.showSpeed);
            Check(shows, "speedo.showGear", d => d.showGear, (d, v) => d.showGear = v);
            Check(shows, "speedo.showShiftArrow", d => d.showShiftArrow, (d, v) => d.showShiftArrow = v, d => d.showGear);
            Check(shows, "speedo.showRpm", d => d.showRpm, (d, v) => d.showRpm = v);
            Check(shows, "speedo.showShiftLights", d => d.showShiftLights, (d, v) => d.showShiftLights = v);
            Slider(shows, "speedo.shiftLights", 3, 20, 1, d => d.shiftLights, (d, v) => d.shiftLights = (int)v, Whole, d => d.showShiftLights);
            Slider(shows, "speedo.shiftLightsFrom", 0, 95, 1, d => d.shiftLightsFrom * 100f, (d, v) => d.shiftLightsFrom = v / 100f, Percent, d => d.showShiftLights);
            Check(shows, "speedo.showPower", d => d.showPower, (d, v) => d.showPower = v);
            Check(shows, "speedo.showBoost", d => d.showBoost, (d, v) => d.showBoost = v);
            Check(shows, "speedo.showPedals", d => d.showPedals, (d, v) => d.showPedals = v);
            Check(shows, "speedo.showAssists", d => d.showAssists, (d, v) => d.showAssists = v);
            Check(shows, "speedo.showStability", d => d.showStability, (d, v) => d.showStability = v);
            Check(shows, "speedo.showGhost", d => d.showGhost, (d, v) => d.showGhost = v);
            Choice(shows, "speedo.clock", Options<SpeedoClock>("clock"), d => d.clock, (d, v) => d.clock = v);
        }

        private void Reload()
        {
            _loading = true;
            foreach (var load in _loaders) load(_shown);
            _loading = false;
        }

        private void Rename()
        {
            if (_loading || _shown.BuiltIn) return;
            SaveNow();
            var name = _name.Box.Text.Trim();
            if (name == _shown.name) return;
            if (!_app.Speedo.Rename(_shown, name))
            {
                _status.Text = T.Get("speedo.rename.taken");
                _name.Box.Text = _shown.name;
                return;
            }
            _title.Text = _shown.name;
            _status.Text = T.Get("speedo.mine");
            _tiles.Find(t => ReferenceEquals(t.Design, _shown))?.Stale();
        }

        private SectionHeader Section(string title, bool open)
        {
            var header = _props.Content.Add(new SectionHeader(_props.Content, title, open));
            header.Toggled += (s, e) => _props.PerformLayout();
            return header;
        }

        private void Slider(SectionHeader section, string key, float min, float max, float step, Func<SpeedoDesign, float> get, Action<SpeedoDesign, float> set,
                            Func<float, string> format, Func<SpeedoDesign, bool>? applies = null)
        {
            var row = section.Add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Check(SectionHeader section, string key, Func<SpeedoDesign, bool> get, Action<SpeedoDesign, bool> set, Func<SpeedoDesign, bool>? applies = null)
        {
            var row = section.Add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Edit(d => set(d, row.Checked));
            _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Choice(SectionHeader section, string key, IEnumerable<(string, string)> options, Func<SpeedoDesign, string> get, Action<SpeedoDesign, string> set,
                            Func<SpeedoDesign, bool>? applies = null)
        {
            var row = section.Add(new ChoiceRow(T.Get(key), options) { Help = T.Help(key) });
            row.ValueChanged += (s, e) =>
            {
                Edit(d => set(d, row.Value));
                // The layout changes which options apply.
                if (!_loading) foreach (var (r, a) in _conditional) r.Enabled = a(_shown);
            };
            _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Colour(SectionHeader section, string key, Func<SpeedoDesign, string> get, Action<SpeedoDesign, string> set)
        {
            var row = section.Add(new ColourRow(T.Get(key)) { Help = T.Help(key) });
            row.ColourChanged += (s, e) => Edit(d => set(d, SpeedoColour.Text(unchecked((uint)row.Colour.ToArgb()))));
            _loaders.Add(d => row.SetQuietly(SpeedoPainter.ColourOf(get(d))));
        }

        private static IEnumerable<(string, string)> Options<TEnum>(string prefix) where TEnum : struct =>
            Enum.GetNames(typeof(TEnum)).Select(n => (n, T.Get("speedo." + prefix + "." + n)));

        private static string ThemeName(string name)
        {
            var key = "theme." + name;
            var text = T.Get(key);
            return text == key ? name : text;
        }

        private static string Whole(float v) => v.ToString("0", CultureInfo.CurrentCulture);

        private static string Percent(float v) => v.ToString("0", CultureInfo.CurrentCulture) + "%";

        private static string Degrees(float v) => v.ToString("0", CultureInfo.CurrentCulture) + "°";
    }

    /// <summary>One design in the gallery: its picture (drawn once, again only when it changes) and its name.</summary>
    internal sealed class DesignTile : Control, IMeasure
    {
        private readonly SpeedoStore _store;
        private Bitmap? _picture;
        private bool _selected;
        private bool _inUse;
        private bool _hover;

        public DesignTile(SpeedoDesign design, SpeedoStore store)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Design = design;
            _store = store;
            Cursor = Cursors.Hand;
        }

        public SpeedoDesign Design { get; }

        public bool Selected
        {
            get => _selected;
            set
            {
                if (_selected == value) return;
                _selected = value;
                Invalidate();
            }
        }

        public bool InUse
        {
            get => _inUse;
            set
            {
                if (_inUse == value) return;
                _inUse = value;
                Invalidate();
            }
        }

        public int HeightFor(int width) => (int)(width * 0.72f) + Theme.S(24);

        /// <summary>The design changed: its picture is drawn again.</summary>
        public void Stale()
        {
            _picture?.Dispose();
            _picture = null;
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Stale();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var pictureHeight = (int)(Width * 0.72f);
            if (_picture == null && Width > 4 && pictureHeight > 4)
            {
                _picture = new Bitmap(Width, pictureHeight);
                using (var pg = Graphics.FromImage(_picture))
                {
                    var area = new RectangleF(0, 0, Width, pictureHeight);
                    SpeedoPainter.Backdrop(pg, area);
                    SpeedoPainter.Paint(pg, RectangleF.Inflate(area, -Theme.Sf(8), -Theme.Sf(8)), Design, SpeedoDemo.Still(), 0.0, _store.Units);
                }
            }
            if (_picture != null) g.DrawImage(_picture, 0, 0);
            var border = _selected ? Theme.Accent : _hover ? Theme.Muted : Theme.Border;
            using (var p = new Pen(border, _selected ? Theme.Sf(2) : 1f)) g.DrawRectangle(p, 0.5f + (_selected ? 0.5f : 0f), 0.5f + (_selected ? 0.5f : 0f), Width - 1.5f - (_selected ? 1f : 0f), pictureHeight - 1.5f);
            if (_inUse)
            {
                var chip = new Rectangle(Theme.S(6), Theme.S(6), Theme.S(54), Theme.S(18));
                using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, chip);
                TextRenderer.DrawText(g, T.Get("speedo.inUseShort").ToUpper(CultureInfo.CurrentCulture), Theme.Eyebrow, chip, Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, Workbench.Shown(Design), Theme.Body(9f), new Rectangle(0, pictureHeight + Theme.S(4), Width, Theme.S(20)),
                                  _selected ? Theme.Text : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _picture?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>The design shown big, moving: the live telemetry while driving, a made-up drive otherwise.</summary>
    internal sealed class SpeedoPreview : Control
    {
        private readonly MainForm _app;
        private readonly Timer _timer = new Timer { Interval = 16 };
        private readonly SpeedoAnimator _animator = new SpeedoAnimator();

        public SpeedoPreview(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _app = app;
            _timer.Tick += (s, e) =>
            {
                if (_app.Animates(this)) Invalidate();
            };
            _timer.Start();
        }

        public SpeedoDesign? Design { get; set; }

        /// <summary>Pixels on the left covered by the floating styles box: the speedometer is drawn right of them.</summary>
        public int LeftInset { get; set; }

        /// <summary>The time in the made-up drive (fixed in --preview, so its picture is the same every time).</summary>
        public double? FixedTime { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var area = new RectangleF(0, 0, Width, Height);
            SpeedoPainter.Backdrop(g, area);
            if (Design == null) return;
            var frame = _app.Live();
            var time = FixedTime ?? _animator.Time;
            var target = frame.Driving && !_app.IsPreview ? frame.Speedo : SpeedoDemo.At(time);
            var shown = FixedTime.HasValue ? target : _animator.Step(target, Design.smoothing);
            var room = new RectangleF(LeftInset, 0, Math.Max(Theme.Sf(120), Width - LeftInset), Height);
            SpeedoPainter.Paint(g, RectangleF.Inflate(room, -Theme.Sf(24), -Theme.Sf(24)), Design, shown, time, _app.Speedo.Units);
            var hint = frame.Driving && !_app.IsPreview ? T.Get("speedo.preview.live") : T.Get("speedo.preview.demo");
            TextRenderer.DrawText(g, hint, Theme.Body(8.5f), new Rectangle(Theme.S(12), Height - Theme.S(26), Width - Theme.S(24), Theme.S(20)), Color.FromArgb(200, 255, 255, 255),
                                  TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
    /// <summary>
    /// A box with rounded corners floating over another control (the speedometer's styles over its
    /// preview): it holds a scrolling list with a margin, on the app's raised surface with a thin border.
    /// </summary>
    internal sealed class FloatBox : Control
    {
        private readonly ScrollStack _inner;

        public FloatBox(ScrollStack inner)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _inner = inner;
            BackColor = Theme.Surface;
            _inner.BackColor = Theme.Surface;
            Controls.Add(_inner);
        }

        private int Radius => Theme.S(10);

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var pad = Theme.S(10);
            _inner.SetBounds(pad, pad, Math.Max(1, Width - pad - Theme.S(4)), Math.Max(1, Height - pad * 2));
            base.OnLayout(levent);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            // The corners are cut off, so the preview shows around them.
            var old = Region;
            using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), Radius)) Region = new Region(path);
            old?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius - 0.5f))
            using (var pen = new Pen(Theme.BorderStrong, 1f))
                g.DrawPath(pen, path);
        }
    }
}
