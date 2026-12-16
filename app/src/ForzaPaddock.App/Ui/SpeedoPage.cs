using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The speedometer (the owner's request of 2026-11-28, "highly configurable, like FH Companion's"):
    /// whether it shows, the units, the lights' sensitivity, and the designs: a gallery of styles and the
    /// player's own, a live preview and an editor with every option. A built-in style is never changed:
    /// the first change makes the player's copy of it, which is then edited. More than one speedometer (the owner,
    /// 2026-12-13): chips at the top pick which one the card in the game and the bench set; the units, the frame
    /// rate, the lights and the engine are the same for all.
    /// </summary>
    internal sealed class SpeedoPage : Page
    {
        private readonly MainForm _app;
        private readonly Segmented _pick;
        private BoxKind _kind = BoxKind.Speedometer;
        private readonly Card _game = new Card(T.Get("speedo.game.eyebrow"));
        private readonly Toggle _show = new Toggle(T.Get("speedo.show"), T.Get("speedo.show.description"));
        private readonly Segmented _speedUnit = new Segmented(new[] { ("kmh", "km/h"), ("mph", "mph") });
        private readonly Segmented _powerUnit = new Segmented(new[] { ("cv", SpeedoUnits.LabelOf("cv")), ("hp", "hp"), ("kw", "kW") });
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
        private readonly OwnOpacityRows _opacity;
        /// <summary>The picked speedometer's background picture (2026-12-14).</summary>
        private readonly PictureRows _backdrop;
        private int _car;
        private bool _loading;
        private int _ticks;

        public SpeedoPage(MainForm app) : base(T.Get("page.speedo"))
        {
            _app = app;

            // Which speedometer the page sets (2026-12-13), like the HUD tab's chips.
            var pick = Content.Add(new Row { Gap = Theme.S(12) });
            pick.Add(new TextBlock(T.Get("speedo.pick"), Theme.BodySemibold(9.5f), Theme.Muted) { SingleLine = true });
            _pick = pick.Add(new Segmented(SpeedoSlots.Kinds.Select(k => (k.ToString(), Number(k)))));
            _pick.SetQuietly(_kind.ToString());
            _pick.ValueChanged += (s, e) =>
            {
                foreach (var kind in SpeedoSlots.Kinds)
                    if (kind.ToString() == _pick.Value) Choose(kind);
            };

            // In the game: shown or not, the units and the frame rate.
            Content.Add(_game);
            _game.Highlight = true;
            _game.Add(_show);
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(_kind, _show.Checked);
            };
            var units = _game.Add(new Row { Gap = Theme.S(10), Wrap = true, GroupGap = Theme.S(9) }); // in the narrow window the frame rate goes to a line of its own
            units.Add(new TextBlock(T.Get("speedo.unit.speed"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_speedUnit);
            units.Group(); units.Add(new TextBlock(T.Get("speedo.unit.power"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_powerUnit);
            units.Group(); units.Add(new TextBlock(T.Get("speedo.unit.fps"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_fps);
            foreach (var s in new[] { _speedUnit, _powerUnit, _fps }) s.ValueChanged += (o, e) => SaveUnits();
            _game.Add(new TextBlock(T.Get("speedo.shared"), Theme.Body(9f), Theme.Muted));
            // The whole speedometer more see-through (2026-12-08: each overlay its own opacity).
            _opacity = new OwnOpacityRows(app, BoxKind.Speedometer, () => _bench?.Invalidate(true), c => _game.Add(c));
            // Its background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay"), inside its plate: each
            // speedometer's own, kept with the boxes' style like its opacity, so the preset's snapshot carries it.
            _backdrop = new PictureRows(app, () => app.Settings.Boxes ??= BoxStyle.Standard(), BoxKind.Speedometer, () => _bench?.Invalidate(true), c => _game.Add(c));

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
            _app.Speedo.Changed += () => _game.Refresh(GameTitle());
        }

        /// <summary>The designs' bench (for the pictures of --preview).</summary>
        internal Workbench Bench => _bench;

        /// <summary>A speedometer's number on its chip (the first is 1).</summary>
        private static string Number(BoxKind kind) => (SpeedoSlots.SlotOf(kind) + 1).ToString(CultureInfo.InvariantCulture);

        /// <summary>The design the picked speedometer shows, in the card's title.</summary>
        private string GameTitle()
        {
            var design = Workbench.Shown(_app.Speedo.DesignOf(SpeedoSlots.SlotOf(_kind)));
            return _kind == BoxKind.Speedometer ? T.Format("speedo.game.title", design) : T.Format("speedo.game.title.extra", Number(_kind), design);
        }

        /// <summary>Sets the page to one of the speedometers (its chip lit): its show toggle, opacity and the design on its bench.</summary>
        public void Choose(BoxKind kind)
        {
            if (!SpeedoSlots.Is(kind)) return;
            _pick.SetQuietly(kind.ToString());
            if (kind == _kind) return;
            _kind = kind;
            var first = kind == BoxKind.Speedometer;
            _show.Text = first ? T.Get("speedo.show") : T.Format("speedo.show.extra", Number(kind));
            _show.Description = first ? T.Get("speedo.show.description") : T.Get("speedo.show.extra.description");
            _show.Invalidate();
            _opacity.Kind = kind;
            _backdrop.Kind = kind;
            _bench.Slot = SpeedoSlots.SlotOf(kind);
            LoadShown();
            PerformLayout();
            Content.PerformLayout();
        }

        public override void Entered()
        {
            LoadShown();
            _opacity.Load();
            _backdrop.Load();
            _bench.Entered();
            LoadEngine();
        }

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Setup.Find(_kind) != null);
            var u = _app.Speedo.Units;
            _speedUnit.SetQuietly(u.Mph ? "mph" : "kmh");
            _powerUnit.SetQuietly(u.Power);
            _fps.SetQuietly(_app.Speedo.Fps.ToString(CultureInfo.InvariantCulture));
            _slope.SetQuietly(_app.Settings.SlopeAware);
            _game.Refresh(GameTitle(), T.Get("speedo.game.description"));
            _loading = false;
            LoadSensitivity(force: true);
        }

        public override void Tick()
        {
            _backdrop.Tick();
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
                           Math.Abs(r.Grade * 100f).ToString("0", T.Culture)) + (r.Climbing ? "  ·  " + T.Get("speedo.slope.climbing") : "");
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
            var n0 = T.Culture;
            if (!curve.Ready)
            {
                _engineStatus.Text = T.Format("speedo.engine.learning", name, ((int)Math.Round(curve.Coverage * 100f)).ToString(n0));
                _engineShifts.Text = "";
            }
            else
            {
                var unit = _app.Speedo.Units.Power;
                _engineStatus.Text = T.Format("speedo.engine.ready", name,
                    SpeedoMath.PowerIn(curve.PeakPower, unit).ToString("N0", n0) + " " + SpeedoUnits.LabelOf(unit), curve.PeakPowerRpm.ToString("N0", n0),
                    curve.PeakTorque.ToString("N0", n0), curve.PeakTorqueRpm.ToString("N0", n0));
                if (curve.Limiter > 0f)
                    _engineStatus.Text += " " + T.Format("speedo.engine.cut", curve.Limiter.ToString("N0", n0), curve.RedLine.ToString("N0", n0));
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
        private readonly PillButton _arrange;
        private readonly PillButton _reset;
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
        private int _slot;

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
            // Arranging the pieces inside the box (the owner's request of 2026-12-08): over the preview's top right,
            // by what they change.
            _arrange = new PillButton(T.Get("speedo.arrange"), PillKind.Secondary, Theme.Glyph.Grid, (s, e) =>
            {
                _preview.Arranging = !_preview.Arranging;
                RefreshArrange();
            });
            _reset = new PillButton(T.Get("speedo.arrange.reset"), PillKind.Secondary, Theme.Glyph.Undo, (s, e) => ResetPlaces());
            foreach (var b in new[] { _reset, _arrange })
            {
                // The preview's backdrop at its top, behind the corners.
                b.BackColor = Color.FromArgb(0x3A, 0x44, 0x4E);
                _preview.Controls.Add(b);
            }
            _preview.Change = (change, reload) =>
            {
                Edit(change);
                if (reload) Reload();
            };
            BuildEditor();
            BuildGallery();
            Load(_shown);
            _app.Speedo.Changed += () =>
            {
                RefreshInUse();
                RefreshStatus(keepMessage: true);
            };
            // Another speedometer turned on or off (Overlays › Layout, another preset): the note follows.
            _app.PresetsChanged += () => RefreshStatus(keepMessage: true);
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

        /// <summary>
        /// The speedometer the bench sets (2026-12-13; 0 is the first): "Use this" puts the design on it, the gallery
        /// marks what it shows, and picking another shows its design.
        /// </summary>
        public int Slot
        {
            get => _slot;
            set
            {
                if (value == _slot) return;
                _slot = value;
                _preview.Kind = SpeedoSlots.KindOf(value);
                Select(_app.Speedo.DesignOf(value), rebuild: false);
            }
        }

        /// <summary>Whether each speedometer is in the preset in use.</summary>
        private bool[] SlotsOn => SpeedoSlots.Kinds.Select(k => _app.Setup.Find(k) != null).ToArray();

        public void Entered()
        {
            RefreshInUse();
            // A speedometer may have been turned on or off elsewhere meanwhile.
            RefreshStatus(keepMessage: false);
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
            // Arranging, over the preview's top right; the speedometer is drawn under the buttons.
            var right = w - inset;
            var tallest = 0;
            foreach (var b in new[] { _arrange, _reset })
            {
                if (b == _reset && _resetShown != true) continue;
                var bw = Sizing.WidthOf(b);
                var bh = Sizing.HeightFor(b, bw);
                right -= bw;
                b.SetBounds(right, inset, bw, bh);
                right -= Theme.S(8);
                tallest = Math.Max(tallest, bh);
            }
            _preview.TopInset = Math.Max(0, inset + tallest - Theme.S(12));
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
            _gallery.Content.Add(new TextBlock(T.Get("speedo.gallery.styles").ToUpper(T.Culture), Theme.Eyebrow, Theme.Muted));
            foreach (var d in SpeedoStyles.BuiltIn) AddTile(d);
            _gallery.Content.Add(new TextBlock(T.Get("speedo.gallery.mine").ToUpper(T.Culture), Theme.Eyebrow, Theme.Muted));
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
                t.InUse = _app.Speedo.IsUsed(_slot, t.Design);
            }
            var used = _app.Speedo.IsUsed(_slot, _shown);
            var use = _slot == 0 ? T.Get("speedo.use") : T.Format("speedo.useIn", (_slot + 1).ToString(CultureInfo.InvariantCulture));
            _use.Set(used ? T.Get("speedo.inUse") : use, used ? PillKind.Secondary : PillKind.Primary);
            _use.Enabled = !used;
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
            _app.Speedo.Use(_slot, _shown);
            RefreshInUse();
        }

        private void Delete()
        {
            if (_shown.BuiltIn) return;
            _unsaved = null;
            _saveTimer.Stop();
            if (!Dialogs.Confirm(FindForm(), T.Get("speedo.delete.title"), T.Format("speedo.delete.question", _shown.name), T.Get("button.delete"), danger: true)) return;
            _app.Speedo.Delete(_shown);
            Select(_app.Speedo.DesignOf(_slot), rebuild: true);
        }

        private void Import()
        {
            using (var dialog = new OpenFileDialog { Filter = T.Get("speedo.fileFilter"), Title = T.Get("speedo.import") })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                var d = _app.Speedo.Import(dialog.FileName);
                if (d == null)
                {
                    ShowMessage(T.Get("speedo.import.bad"));
                    return;
                }
                Select(d, rebuild: true);
                ShowMessage(T.Format("speedo.import.done", d.name));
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
                    ShowMessage(T.Format("speedo.export.done", Path.GetFileName(dialog.FileName)));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShowMessage(T.Format("laps.export.failed", T.SystemError(ex)));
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
            RefreshStatus(keepMessage: false);
            _name.Box.Text = Shown(d);
            _name.Box.ReadOnly = d.BuiltIn;
            foreach (var load in _loaders) load(d);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(d);
            _delete.Enabled = !d.BuiltIn;
            _loading = false;
            _preview.Forget();
            RefreshArrange();
            _preview.Invalidate();
        }

        /// <summary>
        /// For the pictures of --preview: a design shown, arranging or not, with a piece chosen. Nothing is saved:
        /// <see cref="Select"/> only saves edits still waiting, and --preview makes none.
        /// </summary>
        internal SpeedoPreview View => _preview;

        /// <summary>The design shown (a copy, once a built-in style was changed).</summary>
        internal SpeedoDesign ShownDesign => _shown;

        internal void ShowForPicture(SpeedoDesign d, bool arranging, SpeedoPart? chosen)
        {
            Select(d, rebuild: false);
            _preview.Arranging = arranging;
            RefreshArrange();
            _preview.Selected = chosen;
        }

        /// <summary>The arrange button's look, and "restore default" while arranging or once a piece was placed.</summary>
        private void RefreshArrange()
        {
            // Only what changed: this runs on every step of a drag. (Visible is read back false until the page shows,
            // so the last state set is kept here.)
            var arranging = _preview.Arranging;
            var placed = _shown.places.Count > 0;
            _reset.Enabled = placed;
            var show = arranging || placed;
            if (_arrangeLook == arranging && _resetShown == show) return;
            if (_arrangeLook != arranging)
                _arrange.Set(arranging ? T.Get("speedo.arrange.done") : T.Get("speedo.arrange"), arranging ? PillKind.Primary : PillKind.Secondary,
                             arranging ? Theme.Glyph.Check : Theme.Glyph.Grid);
            _arrangeLook = arranging;
            _resetShown = show;
            _reset.Visible = show;
            PerformLayout();
            _preview.Invalidate();
        }

        private bool? _arrangeLook;
        private bool? _resetShown;

        /// <summary>Every piece back where the model puts it (the owner: "uma opção de restaurar padrão").</summary>
        private void ResetPlaces()
        {
            if (_shown.places.Count == 0) return;
            if (!Dialogs.Confirm(FindForm(), T.Get("speedo.arrange.reset"), T.Get("speedo.arrange.reset.question"), T.Get("speedo.arrange.reset.yes"))) return;
            Edit(d => d.ResetPlaces());
            _preview.Forget();
            RefreshArrange();
        }

        /// <summary>
        /// The note when another speedometer turned on shows this player's design too (2026-12-13): editing it here
        /// makes a copy. Null when none does.
        /// </summary>
        private string? UsedElsewhere(SpeedoDesign d)
        {
            var others = SpeedoSlots.ShownElsewhere(d, _slot, _app.Speedo.InSlots, SlotsOn);
            if (others.Count == 0) return null;
            return T.Format("speedo.usedElsewhere", string.Join(", ", others.Select(s => (s + 1).ToString(CultureInfo.InvariantCulture))));
        }

        /// <summary>A one-off message is on the status line (copied, imported, exported…): it stays until the next design.</summary>
        private bool _statusMessage;

        private void ShowMessage(string text)
        {
            _status.Text = text;
            _statusMessage = true;
        }

        /// <summary>
        /// The status line's note for the design shown: a built-in style, the player's design, or the warning that
        /// another speedometer turned on shows it too (so the next change makes a copy). Worked out again whenever a
        /// speedometer may have been turned on or off (2026-12-13), not only when a design is loaded. The warning always
        /// shows; otherwise a one-off message stays when <paramref name="keepMessage"/>.
        /// </summary>
        private void RefreshStatus(bool keepMessage)
        {
            var d = _shown;
            var elsewhere = d.BuiltIn ? null : UsedElsewhere(d);
            if (elsewhere == null && keepMessage && _statusMessage) return;
            var text = elsewhere ?? (d.BuiltIn ? T.Get("speedo.builtIn") : T.Get("speedo.mine"));
            _statusMessage = false;
            if (_status.Text != text) _status.Text = text;
        }

        /// <summary>
        /// Changes the design shown. A built-in style is copied first (and the copy takes its place on this
        /// speedometer, when the style was on it), so the styles always stay as they came. So is a design another
        /// speedometer turned on shows (2026-12-13, SpeedoSlots.FirstEdit): it stays as it is there.
        /// </summary>
        private void Edit(Action<SpeedoDesign> change)
        {
            if (_loading) return;
            var d = _shown;
            var (copy, useHere) = SpeedoSlots.FirstEdit(d, _slot, _app.Speedo.InSlots, SlotsOn);
            if (copy)
            {
                d = _app.Speedo.CopyAsMine(d);
                if (useHere) _app.Speedo.Use(_slot, d);
                _shown = d;
                BuildGallery();
                _loading = true;
                _title.Text = d.name;
                _name.Box.Text = d.name;
                _name.Box.ReadOnly = false;
                _delete.Enabled = true;
                _loading = false;
                ShowMessage(T.Format("speedo.copied", d.name));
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
            RefreshArrange();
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
            Choice(gauge, "speedo.needle", Options<SpeedoNeedle>("needle"), d => d.needle, (d, v) => d.needle = v, d => d.HasDial);
            Check(gauge, "speedo.ticks", d => d.ticks, (d, v) => d.ticks = v, d => d.HasDial);
            Check(gauge, "speedo.tickNumbers", d => d.tickNumbers, (d, v) => d.tickNumbers = v, d => d.HasDial);
            Slider(gauge, "speedo.minorTicks", 0, 9, 1, d => d.minorTicks, (d, v) => d.minorTicks = (int)v, Whole, d => d.IsRound && d.ticks);
            Check(gauge, "speedo.gradient", d => d.gradient, (d, v) => d.gradient = v);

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
            Choice(shows, "speedo.lightColours", Options<SpeedoLightColours>("lightColours"), d => d.lightColours, (d, v) => d.lightColours = v, d => d.showShiftLights);
            Check(shows, "speedo.lightsFromEnds", d => d.lightsFromEnds, (d, v) => d.lightsFromEnds = v, d => d.showShiftLights);
            Check(shows, "speedo.showPower", d => d.showPower, (d, v) => d.showPower = v);
            Check(shows, "speedo.showBoost", d => d.showBoost, (d, v) => d.showBoost = v);
            Check(shows, "speedo.showPedals", d => d.showPedals, (d, v) => d.showPedals = v);
            // TC and ABS each on its own (the owner, 2026-12-12); they were one option. Legacy has TC and STAB only in its ring.
            Check(shows, "speedo.showTc", d => d.showTc, (d, v) => d.showTc = v, d => d.Layout != SpeedoLayout.Legacy || d.ringChips);
            Check(shows, "speedo.showAbs", d => d.showAbs, (d, v) => d.showAbs = v);
            Check(shows, "speedo.showStability", d => d.showStability, (d, v) => d.showStability = v, d => d.Layout != SpeedoLayout.Legacy || d.ringChips);
            Check(shows, "speedo.showGhost", d => d.showGhost, (d, v) => d.showGhost = v);
            Choice(shows, "speedo.clock", Options<SpeedoClock>("clock"), d => d.clock, (d, v) => d.clock = v);

            // Legacy's extras (the owner's request of 2026-12-07): each piece on its own; for every model since 2026-12-15 (the
            // owner: "Deixar o \"legacy extras\" disponível pra qualquer velocimetro").
            var legacy = Section(T.Get("speedo.section.legacy"), open: false);
            Choice(legacy, "speedo.lightShape", Options<SpeedoLightShape>("lightShape"), d => d.lightShape, (d, v) => d.lightShape = v, d => d.showShiftLights);
            // Through SetDial: the pieces the player moved go with the model as it makes room for the dials.
            Choice(legacy, "speedo.dialTop", Options<SpeedoSatellite>("dial"), d => d.dialTop, (d, v) => d.SetDial(SpeedoPart.DialTop, Dial(v)));
            Choice(legacy, "speedo.dialBottom", Options<SpeedoSatellite>("dial"), d => d.dialBottom, (d, v) => d.SetDial(SpeedoPart.DialBottom, Dial(v)));
            Check(legacy, "speedo.ringChips", d => d.ringChips, (d, v) => d.ringChips = v, d => d.Layout == SpeedoLayout.Legacy || d.showTc || d.showAbs || d.showStability);
            Check(legacy, "speedo.gearChevrons", d => d.gearChevrons, (d, v) => d.gearChevrons = v, d => d.showGear);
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
                ShowMessage(T.Get("speedo.rename.taken"));
                _name.Box.Text = _shown.name;
                return;
            }
            _title.Text = _shown.name;
            RefreshStatus(keepMessage: false);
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

        private static SpeedoSatellite Dial(string value) => Enum.TryParse(value, true, out SpeedoSatellite kind) ? kind : SpeedoSatellite.None;

        private static IEnumerable<(string, string)> Options<TEnum>(string prefix) where TEnum : struct =>
            Enum.GetNames(typeof(TEnum)).Select(n => (n, T.Get("speedo." + prefix + "." + n)));

        private static string ThemeName(string name)
        {
            var key = "theme." + name;
            var text = T.Get(key);
            return text == key ? name : text;
        }

        private static string Whole(float v) => v.ToString("0", T.Culture);

        private static string Percent(float v) => v.ToString("0", T.Culture) + "%";

        private static string Degrees(float v) => v.ToString("0", T.Culture) + "°";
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
                TextRenderer.DrawText(g, T.Get("speedo.inUseShort").ToUpper(T.Culture), Theme.Eyebrow, chip, Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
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

    /// <summary>
    /// The design shown big, moving: the live telemetry while driving, a made-up drive otherwise. While
    /// arranging (the owner's request of 2026-12-08), each piece can be dragged, resized from its corners
    /// (the same both ways, never stretched), nudged with the arrow keys and hidden; the hidden ones wait in a
    /// tray under it. The box's own proportion does not change.
    /// </summary>
    internal sealed class SpeedoPreview : Control
    {
        private readonly MainForm _app;
        private readonly Timer _timer = new Timer { Interval = 16 };
        private readonly SpeedoAnimator _animator = new SpeedoAnimator();
        /// <summary>Each piece's box at the last picture, in the speedometer's units.</summary>
        private readonly List<SpeedoPartBox> _boxes = new List<SpeedoPartBox>();
        /// <summary>The hidden pieces' chips in the tray, at the last picture.</summary>
        private readonly List<(SpeedoPart part, Rectangle chip)> _tray = new List<(SpeedoPart, Rectangle)>();
        /// <summary>The lines a piece snapped to while dragged: x (vertical lines) and y (horizontal ones), in units.</summary>
        private readonly List<float> _guidesX = new List<float>();
        private readonly List<float> _guidesY = new List<float>();
        private RectangleF _frame;
        private bool _arranging;
        private SpeedoPart? _selected;
        private SpeedoPart? _hover;
        private Drag? _drag;

        /// <summary>A piece being moved or resized: where it was when the mouse went down.</summary>
        private sealed class Drag
        {
            public SpeedoPart Part;
            /// <summary>-1 to move; else the corner held (0 top left, 1 top right, 2 bottom right, 3 bottom left).</summary>
            public int Corner = -1;
            public Point Start;
            public RectangleF Box;
            public RectangleF Home;
            /// <summary>Pressed inside the piece already chosen: a click without moving chooses what is under it instead.</summary>
            public bool Pending;
        }

        public SpeedoPreview(MainForm app)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            _app = app;
            _timer.Tick += (s, e) =>
            {
                if (_app.Animates(this)) Invalidate();
            };
            _timer.Start();
        }

        public SpeedoDesign? Design { get; set; }

        /// <summary>The speedometer whose opacity the preview shows (2026-12-13: more than one).</summary>
        public BoxKind Kind { get; set; } = BoxKind.Speedometer;

        /// <summary>Pixels on the left covered by the floating styles box: the speedometer is drawn right of them.</summary>
        public int LeftInset { get; set; }

        /// <summary>Pixels at the top kept for the buttons over the preview.</summary>
        public int TopInset { get; set; }

        /// <summary>The time in the made-up drive (fixed in --preview, so its picture is the same every time).</summary>
        public double? FixedTime { get; set; }

        /// <summary>Changes the design shown (a built-in style is copied first); true when the options at the side must be read again.</summary>
        public Action<Action<SpeedoDesign>, bool>? Change { get; set; }

        /// <summary>Organizing the pieces.</summary>
        public bool Arranging
        {
            get => _arranging;
            set
            {
                _arranging = value;
                Forget();
                if (value) Focus();
                Invalidate();
            }
        }

        /// <summary>Lets go of the chosen piece (another design was picked).</summary>
        public void Forget()
        {
            _selected = null;
            _hover = null;
            _drag = null;
            _guidesX.Clear();
            _guidesY.Clear();
            Cursor = Cursors.Default;
        }

        /// <summary>The piece chosen while arranging, for the pictures of --preview.</summary>
        public SpeedoPart? Selected
        {
            get => _selected;
            set
            {
                _selected = value;
                Invalidate();
            }
        }

        private float K => _frame.Width / SpeedoDesign.Units;

        /// <summary>A piece's box on the screen at the last picture, while arranging (for the checks of --preview).</summary>
        internal Rectangle? PixelsOf(SpeedoPart part) => BoxOf(part) is SpeedoPartBox b ? Rectangle.Round(Px(b.Box)) : (Rectangle?)null;

        /// <summary>A hidden piece's chip in the tray at the last picture (for the checks of --preview).</summary>
        internal Rectangle? ChipOf(SpeedoPart part)
        {
            foreach (var (p, chip) in _tray)
                if (p == part) return chip;
            return null;
        }

        private RectangleF Px(RectangleF u) => new RectangleF(_frame.X + u.X * K, _frame.Y + u.Y * K, u.Width * K, u.Height * K);

        private PointF Units(Point p) => new PointF((p.X - _frame.X) / K, (p.Y - _frame.Y) / K);

        private string _trayTitle = "";
        private Rectangle _trayTitleBox;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var area = new RectangleF(0, 0, Width, Height);
            SpeedoPainter.Backdrop(g, area);
            _boxes.Clear();
            _tray.Clear();
            if (Design == null) return;
            var frame = _app.Live();
            var time = FixedTime ?? _animator.Time;
            var target = frame.Driving && !_app.IsPreview ? frame.Speedo : SpeedoDemo.At(time);
            var shown = FixedTime.HasValue ? target : _animator.Step(target, Design.smoothing);
            // The hint along the bottom (on more lines when narrow), and while arranging the tray over it.
            var hint = _arranging ? T.Get("speedo.arrange.hint") : frame.Driving && !_app.IsPreview ? T.Get("speedo.preview.live") : T.Get("speedo.preview.demo");
            var hintFont = Theme.Body(8.5f);
            const TextFormatFlags hintFlags = TextFormatFlags.Right | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            var hintWidth = Math.Max(Theme.S(60), Width - LeftInset - Theme.S(24));
            var hintHeight = Math.Max(Theme.S(20), TextRenderer.MeasureText(hint, hintFont, new Size(hintWidth, int.MaxValue), hintFlags).Height);
            var hintBox = new Rectangle(LeftInset + Theme.S(12), Height - Theme.S(6) - hintHeight, hintWidth, hintHeight);
            var bottom = _arranging ? LayTray(hintBox.Top - Theme.S(8)) : Height;
            var room = new RectangleF(LeftInset, TopInset, Math.Max(Theme.Sf(120), Width - LeftInset), Math.Max(Theme.Sf(80), bottom - TopInset));
            var inner = RectangleF.Inflate(room, -Theme.Sf(24), -Theme.Sf(24));
            // At the speedometer's own opacity, with its background picture (2026-12-14); neither while arranging: the
            // pieces must read clearly.
            var style = _app.Settings.Boxes ?? BoxStyle.Standard();
            var opacity = _arranging ? 1f : style.BoxOpacityOf(Kind);
            var picture = _arranging ? null : style.PictureShown(Kind);
            BoxBackground.PaintFaded(g, inner, opacity, (pg, r) => SpeedoPainter.Paint(pg, r, Design, shown, time, _app.Speedo.Units, _arranging ? _boxes : null, picture: picture));
            _frame = SpeedoPainter.Frame(inner, Design);
            if (_arranging) PaintArranging(g);
            TextRenderer.DrawText(g, hint, hintFont, hintBox, Color.FromArgb(200, 255, 255, 255), hintFlags);
        }

        /// <summary>
        /// Lays out the tray (the hidden pieces' chips after its title, on more lines when they do not fit) so it
        /// ends at <paramref name="bottom"/>; returns where the speedometer's room ends, above it.
        /// </summary>
        private int LayTray(int bottom)
        {
            var d = Design!;
            var font = Theme.Body(8.5f);
            var hidden = d.Parts.Where(p => !d.Shows(p)).ToList();
            var left = LeftInset + Theme.S(24);
            var right = Width - Theme.S(12);
            var h = Theme.S(26);
            var gap = Theme.S(6);
            _trayTitle = hidden.Count == 0 ? T.Get("speedo.arrange.noneHidden") : T.Get("speedo.arrange.hidden");
            var titleWidth = Math.Max(0, Math.Min(right - left, TextRenderer.MeasureText(_trayTitle, font, Size.Empty, TextFormatFlags.NoPadding).Width + 2));
            var spots = new List<(SpeedoPart part, int x, int line, int w)>();
            var x = left + titleWidth + Theme.S(8);
            var line = 0;
            foreach (var part in hidden)
            {
                var w = TextRenderer.MeasureText("+ " + PartName(part), font, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(18);
                if (x + w > right && x > left)
                {
                    line++;
                    x = left;
                }
                spots.Add((part, x, line, w));
                x += w + gap;
            }
            var top = bottom - (line + 1) * h - line * gap;
            _trayTitleBox = new Rectangle(left, top, titleWidth, h);
            foreach (var (part, at, row, w) in spots) _tray.Add((part, new Rectangle(at, top + row * (h + gap), w, h)));
            return top - Theme.S(4);
        }

        private void PaintArranging(Graphics g)
        {
            Theme.Smooth(g);
            // The box: its proportion stays.
            using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1f) { DashPattern = new[] { 4f, 4f } })
                g.DrawRectangle(pen, _frame.X, _frame.Y, _frame.Width, _frame.Height);
            foreach (var b in _boxes)
            {
                if (b.Part == _selected) continue;
                var hover = b.Part == _hover && _drag == null;
                using (var pen = new Pen(Color.FromArgb(hover ? 220 : 90, 255, 255, 255), hover ? 1.4f : 1f) { DashPattern = new[] { 3f, 3f } })
                    g.DrawRectangle(pen, Px(b.Box).X, Px(b.Box).Y, Px(b.Box).Width, Px(b.Box).Height);
                if (hover) Label(g, b.Part, Px(b.Box), Color.FromArgb(230, 255, 255, 255), Color.FromArgb(0x10, 0x10, 0x10));
            }
            // The snapping lines.
            using (var pen = new Pen(Theme.Accent, 1f))
            {
                foreach (var x in _guidesX) g.DrawLine(pen, _frame.X + x * K, _frame.Top - Theme.Sf(8), _frame.X + x * K, _frame.Bottom + Theme.Sf(8));
                foreach (var y in _guidesY) g.DrawLine(pen, _frame.Left - Theme.Sf(8), _frame.Y + y * K, _frame.Right + Theme.Sf(8), _frame.Y + y * K);
            }
            var chosen = _boxes.FindIndex(b => b.Part == _selected);
            if (chosen >= 0)
            {
                var r = Px(_boxes[chosen].Box);
                using (var pen = new Pen(Theme.Accent, 1.6f)) g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
                foreach (var corner in Corners(r))
                {
                    var h = HandleBox(corner);
                    using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, h);
                    using (var pen = new Pen(Theme.OnAccent, 1f)) g.DrawRectangle(pen, h.X, h.Y, h.Width, h.Height);
                }
                Label(g, _boxes[chosen].Part, r, Theme.Accent, Theme.OnAccent);
            }
            PaintTray(g);
        }

        /// <summary>A piece's name on a small tag over its box.</summary>
        private static void Label(Graphics g, SpeedoPart part, RectangleF r, Color back, Color fore)
        {
            var text = PartName(part);
            var font = Theme.Body(8f);
            var size = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding);
            var tag = new Rectangle((int)r.X, (int)r.Y - size.Height - Theme.S(6), size.Width + Theme.S(10), size.Height + Theme.S(4));
            if (tag.Y < 0) tag.Y = (int)r.Bottom + Theme.S(2);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, tag);
            TextRenderer.DrawText(g, text, font, tag, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public static string PartName(SpeedoPart part) => T.Get("speedo.part." + part);

        /// <summary>The tray, as <see cref="LayTray"/> laid it out: the pieces hidden, each a chip that brings it back.</summary>
        private void PaintTray(Graphics g)
        {
            var font = Theme.Body(8.5f);
            TextRenderer.DrawText(g, _trayTitle, font, _trayTitleBox, Color.FromArgb(200, 255, 255, 255),
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            foreach (var (part, chip) in _tray)
            {
                using (var path = Theme.Round(new RectangleF(chip.X + 0.5f, chip.Y + 0.5f, chip.Width - 1f, chip.Height - 1f), Theme.Sf(2)))
                {
                    using (var b = new SolidBrush(Color.FromArgb(220, Theme.Surface2))) g.FillPath(b, path);
                    using (var pen = new Pen(Theme.BorderStrong, 1f)) g.DrawPath(pen, path);
                }
                TextRenderer.DrawText(g, "+ " + PartName(part), font, chip, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private static PointF[] Corners(RectangleF r) => new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };

        private static RectangleF HandleBox(PointF corner)
        {
            var s = Theme.Sf(8);
            return new RectangleF(corner.X - s / 2f, corner.Y - s / 2f, s, s);
        }

        /// <summary>The piece under a point: the smallest box that holds it (a rev counter holds the others).</summary>
        private SpeedoPartBox? BoxAt(Point p)
        {
            SpeedoPartBox? best = null;
            var bestArea = float.MaxValue;
            foreach (var b in _boxes)
            {
                var r = Px(b.Box);
                r.Inflate(Theme.Sf(3), Theme.Sf(3));
                if (!r.Contains(p)) continue;
                var area = r.Width * r.Height;
                if (area > bestArea) continue;
                best = b;
                bestArea = area;
            }
            return best;
        }

        private SpeedoPartBox? BoxOf(SpeedoPart? part)
        {
            foreach (var b in _boxes)
                if (b.Part == part) return b;
            return null;
        }

        private int CornerAt(Point p)
        {
            if (!(BoxOf(_selected) is SpeedoPartBox b)) return -1;
            var corners = Corners(Px(b.Box));
            for (var i = 0; i < 4; i++)
            {
                var h = HandleBox(corners[i]);
                h.Inflate(Theme.Sf(4), Theme.Sf(4));
                if (h.Contains(p)) return i;
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_arranging || Design == null) return;
            Focus();
            foreach (var (part, chip) in _tray)
            {
                if (!chip.Contains(e.Location)) continue;
                if (e.Button == MouseButtons.Left)
                {
                    Change?.Invoke(d => d.Show(part, true), true);
                    _selected = part;
                }
                Invalidate();
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                var under = BoxAt(e.Location);
                _selected = under?.Part;
                Invalidate();
                if (under is SpeedoPartBox b) Menu(b.Part, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            var corner = CornerAt(e.Location);
            if (corner >= 0 && BoxOf(_selected) is SpeedoPartBox held)
            {
                _drag = new Drag { Part = held.Part, Corner = corner, Start = e.Location, Box = held.Box, Home = held.Home };
                return;
            }
            if (BoxOf(_selected) is SpeedoPartBox chosen && Px(chosen.Box).Contains(e.Location))
            {
                _drag = new Drag { Part = chosen.Part, Start = e.Location, Box = chosen.Box, Home = chosen.Home, Pending = true };
                return;
            }
            var hit = BoxAt(e.Location);
            _selected = hit?.Part;
            if (hit is SpeedoPartBox picked) _drag = new Drag { Part = picked.Part, Start = e.Location, Box = picked.Box, Home = picked.Home };
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_arranging || Design == null) return;
            if (_drag == null)
            {
                var over = BoxAt(e.Location)?.Part;
                if (over != _hover)
                {
                    _hover = over;
                    Invalidate();
                }
                var corner = CornerAt(e.Location);
                Cursor = corner == 0 || corner == 2 ? Cursors.SizeNWSE : corner == 1 || corner == 3 ? Cursors.SizeNESW
                    : _tray.Exists(t => t.chip.Contains(e.Location)) ? Cursors.Hand : over != null ? Cursors.SizeAll : Cursors.Default;
                return;
            }
            var drag = _drag;
            if (drag.Pending)
            {
                if (Math.Abs(e.X - drag.Start.X) + Math.Abs(e.Y - drag.Start.Y) < Theme.S(4)) return;
                drag.Pending = false;
            }
            var height = SpeedoDesign.Units * Design.Aspect;
            var size = drag.Box.Width / Math.Max(1e-3f, drag.Home.Width);
            _guidesX.Clear();
            _guidesY.Clear();
            float cx, cy;
            if (drag.Corner < 0)
            {
                var dx = (e.X - drag.Start.X) / K;
                var dy = (e.Y - drag.Start.Y) / K;
                var moved = new RectangleF(drag.Box.X + dx, drag.Box.Y + dy, drag.Box.Width, drag.Box.Height);
                // Snapping to the box's middle and edges and to the other pieces (Alt moves freely).
                if ((ModifierKeys & Keys.Alt) == 0)
                {
                    var xs = new List<float> { 0f, SpeedoDesign.Units / 2f, SpeedoDesign.Units };
                    var ys = new List<float> { 0f, height / 2f, height };
                    foreach (var b in _boxes)
                    {
                        if (b.Part == drag.Part) continue;
                        xs.AddRange(new[] { b.Box.Left, b.Box.Left + b.Box.Width / 2f, b.Box.Right });
                        ys.AddRange(new[] { b.Box.Top, b.Box.Top + b.Box.Height / 2f, b.Box.Bottom });
                    }
                    var reach = Theme.Sf(6) / K;
                    moved.X += Snap(new[] { moved.Left, moved.Left + moved.Width / 2f, moved.Right }, xs, reach, _guidesX);
                    moved.Y += Snap(new[] { moved.Top, moved.Top + moved.Height / 2f, moved.Bottom }, ys, reach, _guidesY);
                }
                cx = moved.X + moved.Width / 2f;
                cy = moved.Y + moved.Height / 2f;
            }
            else
            {
                // From the opposite corner, which stays put: the same scale both ways.
                var corners = Corners(drag.Box);
                var anchor = corners[(drag.Corner + 2) % 4];
                var held = corners[drag.Corner];
                var m = Units(e.Location);
                var f = Math.Max(Math.Abs(m.X - anchor.X) / Math.Max(1e-3f, drag.Box.Width), Math.Abs(m.Y - anchor.Y) / Math.Max(1e-3f, drag.Box.Height));
                var next = Math.Max(SpeedoDesign.MinPartSize, Math.Min(SpeedoDesign.MaxPartSize, size * f));
                f = next / size;
                size = next;
                var sx = held.X >= anchor.X ? 1f : -1f;
                var sy = held.Y >= anchor.Y ? 1f : -1f;
                cx = anchor.X + sx * drag.Box.Width * f / 2f;
                cy = anchor.Y + sy * drag.Box.Height * f / 2f;
            }
            cx = Math.Max(0f, Math.Min(SpeedoDesign.Units, cx));
            cy = Math.Max(0f, Math.Min(height, cy));
            var part = drag.Part;
            var sized = size;
            Change?.Invoke(d => d.Move(part, cx, cy, sized), false);
            Invalidate();
        }

        /// <summary>How far to move so one of the piece's lines meets the nearest target within reach (0 if none); the line met is kept.</summary>
        private static float Snap(float[] lines, List<float> targets, float reach, List<float> met)
        {
            var best = reach;
            var shift = 0f;
            float? at = null;
            foreach (var line in lines)
                foreach (var t in targets)
                {
                    var d = t - line;
                    if (Math.Abs(d) >= best) continue;
                    best = Math.Abs(d);
                    shift = d;
                    at = t;
                }
            if (at.HasValue) met.Add(at.Value);
            return shift;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_arranging) return;
            // A click inside the chosen piece, without moving: what is under it is chosen instead (a small piece in a big one).
            if (_drag != null && _drag.Pending) _selected = BoxAt(e.Location)?.Part;
            _drag = null;
            _guidesX.Clear();
            _guidesY.Clear();
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            // The wheel over the chosen piece resizes it around its centre.
            if (!_arranging || _drag != null || !(BoxOf(_selected) is SpeedoPartBox b) || !Px(b.Box).Contains(e.Location)) return;
            Rescale(b, e.Delta > 0 ? 1.05f : 1f / 1.05f);
        }

        private void Rescale(SpeedoPartBox b, float factor)
        {
            var size = Math.Max(SpeedoDesign.MinPartSize, Math.Min(SpeedoDesign.MaxPartSize, b.Box.Width / Math.Max(1e-3f, b.Home.Width) * factor));
            var part = b.Part;
            var cx = b.Box.X + b.Box.Width / 2f;
            var cy = b.Box.Y + b.Box.Height / 2f;
            Change?.Invoke(d => d.Move(part, cx, cy, size), false);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (_arranging && (key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down)) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!_arranging || !(BoxOf(_selected) is SpeedoPartBox b)) return;
            var step = e.Shift ? 10f : 1f;
            var dx = e.KeyCode == Keys.Left ? -step : e.KeyCode == Keys.Right ? step : 0f;
            var dy = e.KeyCode == Keys.Up ? -step : e.KeyCode == Keys.Down ? step : 0f;
            var part = b.Part;
            if (dx != 0f || dy != 0f)
            {
                var size = b.Box.Width / Math.Max(1e-3f, b.Home.Width);
                var cx = Math.Max(0f, Math.Min(SpeedoDesign.Units, b.Box.X + b.Box.Width / 2f + dx));
                var cy = Math.Max(0f, Math.Min(SpeedoDesign.Units * Design!.Aspect, b.Box.Y + b.Box.Height / 2f + dy));
                Change?.Invoke(d => d.Move(part, cx, cy, size), false);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back)
            {
                Change?.Invoke(d => d.Show(part, false), true);
                _selected = null;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add)
            {
                Rescale(b, 1.05f);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract)
            {
                Rescale(b, 1f / 1.05f);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                _selected = null;
                e.Handled = true;
            }
            Invalidate();
        }

        /// <summary>The piece's menu: hide it, or put it back where the model puts it, or at its own size.</summary>
        private void Menu(SpeedoPart part, Point at)
        {
            var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.Body(9.5f) };
            var place = Design?.PlaceOf(part);
            void Item(string key, bool enabled, Action<SpeedoDesign> change, bool reload)
            {
                var item = new ToolStripMenuItem(T.Get(key)) { ForeColor = Theme.Text, Enabled = enabled };
                item.Click += (s, a) =>
                {
                    Change?.Invoke(change, reload);
                    Invalidate();
                };
                menu.Items.Add(item);
            }
            Item("speedo.arrange.hide", true, d => d.Show(part, false), true);
            Item("speedo.arrange.home", place != null, d => d.Unmove(part), false);
            Item("speedo.arrange.ownSize", place != null && Math.Abs(place.size - 1f) > 1e-3f, d =>
            {
                if (d.PlaceOf(part) is SpeedoPlace p) d.Move(part, p.x, p.y, 1f);
            }, false);
            menu.Closed += (s, a) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(this, at);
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
