using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.App.Speedo.Light;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Speedo.Light;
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
        // Taken off in Dispose: the store outlives the window (built again on a DPI or text-size change).
        private readonly Action _onSpeedo;
        private readonly Segmented _pick;
        private BoxKind _kind = BoxKind.Speedometer;
        private readonly Card _game = new Card(T.Get("speedo.game.eyebrow"));
        private readonly Toggle _show = new Toggle(T.Get("speedo.show"), T.Get("speedo.show.description"));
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
            pick.Add(Parts.Label(T.Get("speedo.pick")));
            _pick = pick.Add(new Segmented(SpeedoSlots.Kinds.Select(k => (k.ToString(), Number(k)))));
            _pick.SetQuietly(_kind.ToString());
            _pick.ValueChanged += (s, e) =>
            {
                foreach (var kind in SpeedoSlots.Kinds)
                    if (kind.ToString() == _pick.Value) Choose(kind);
            };

            // First the designs: the stage over the page, then the pictures to pick from and the settings (2026-12-20, the mock-up's
            // way, which the owner found much better).
            _bench = Content.Add(new Workbench(app));
            Pin(_bench.Head, _bench.Head.HeightIn);

            // In the game: shown or not, the units and the frame rate.
            Content.Add(_game);
            _game.Add(_show);
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(_kind, _show.Checked);
            };
            var units = _game.Add(new Row { Gap = Theme.S(10), Wrap = true, GroupGap = Theme.S(9) });
            units.Add(new TextBlock(T.Get("speedo.unit.fps"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            units.Add(_fps);
            _fps.ValueChanged += (o, e) => SaveUnits();
            // The units moved to Settings › Geral › Unidades (the owner, 2026-12-21: one place that every overlay reads).
            var unitsLink = _game.Add(new Row { Gap = Theme.S(10), Wrap = true });
            unitsLink.Add(new TextBlock(T.Get("units.speedo.moved"), Theme.Body(9f), Theme.Muted));
            unitsLink.Add(new PillButton(T.Get("units.open"), PillKind.Secondary, Theme.Glyph.Settings, (s, e) => _app.Go("general")));
            _game.Add(new TextBlock(T.Get("speedo.shared"), Theme.Body(9f), Theme.Muted));
            // The whole speedometer more see-through (2026-12-08: each overlay its own opacity).
            _opacity = new OwnOpacityRows(app, BoxKind.Speedometer, () => _bench?.Head.Stage.Invalidate(), c => _game.Add(c));
            // Its background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay"), inside its plate: each
            // speedometer's own, kept with the boxes' style like its opacity, so the preset's snapshot carries it.
            _backdrop = new PictureRows(app, () => app.Settings.Boxes ??= BoxStyle.Standard(), BoxKind.Speedometer, () => _bench?.Head.Stage.Invalidate(), c => _game.Add(c));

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

            _app.PresetsChanged += LoadShown;
            _onSpeedo = () => _game.Refresh(GameTitle());
            _app.Speedo.Changed += _onSpeedo;
        }

        /// <summary>The designs' bench (for the pictures of --preview).</summary>
        internal Workbench Bench => _bench;

        protected override void Dispose(bool disposing)
        {
            if (disposing) _app.Speedo.Changed -= _onSpeedo;
            base.Dispose(disposing);
        }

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

        /// <summary>What the chart shows, to draw it again only when it is another.</summary>
        private object? _charted;

        /// <summary>The curve of the last car driven (a made-up one in --preview), with the gear and rpm now.</summary>
        private void LoadEngine()
        {
            var curve = _app.IsPreview ? EngineDemo.Curve() : _app.Hub.Engine();
            var f = _app.Live();
            var driving = f.Driving && f.Packet != null && !_app.IsPreview;
            _chart.Curve = curve;
            var units = _app.Speedo.Units;
            _chart.PowerUnit = units.Power;
            _chart.TorqueUnit = units.Choice.torque;
            _chart.Gear = _app.IsPreview ? 3 : driving ? f.Packet!.Gear : 0;
            _chart.Rpm = _app.IsPreview ? 5600f : driving ? f.Packet!.CurrentEngineRpm : 0f;
            // Parked, the curve stays as it is: nothing to draw five times a second.
            var charted = (_chart.Gear, _chart.Rpm, _chart.PowerUnit + "|" + _chart.TorqueUnit, curve?.CarOrdinal, curve?.Coverage, (curve?.PeakPower, curve?.PeakTorque, curve?.Limiter, curve?.RedLine, curve?.LowRpm, curve?.TopRpm));
            if (!charted.Equals(_charted)) _chart.Invalidate();
            _charted = charted;
            _forgetEngine.Enabled = curve != null && !_app.IsPreview;
            // Each text is built whole before it is given: every change of a text lays the card out again.
            if (curve == null)
            {
                Tell(T.Get("speedo.engine.none"), "");
                return;
            }
            var name = _app.IsPreview ? T.Get("speedo.engine.demo") : _app.CarName(curve.CarOrdinal);
            if (name.Length == 0) name = T.Format("car.number", curve.CarOrdinal);
            name += " · PI " + curve.PerformanceIndex.ToString(CultureInfo.InvariantCulture);
            // Each tune has its own curve (ADR-0042).
            var tune = curve.Tune == null ? "" : _app.Garage.TuneName(curve.Tune);
            if (tune.Length > 0) name += " · " + tune;
            var n0 = T.Culture;
            if (curve.StandsInAt.HasValue) Tell(T.Format("speedo.engine.standIn", name, ((int)Math.Round(curve.StandsInAt.Value * 100f)).ToString(n0)), "");
            else if (!curve.Ready) Tell(T.Format("speedo.engine.learning", name, ((int)Math.Round(curve.Coverage * 100f)).ToString(n0)), "");
            else
            {
                var unit = units.Power;
                var status = T.Format("speedo.engine.ready", name,
                    SpeedoMath.PowerIn(curve.PeakPower, unit).ToString("N0", n0) + " " + SpeedoUnits.LabelOf(unit), curve.PeakPowerRpm.ToString("N0", n0),
                    ForzaPaddock.Core.Measure.UnitText.TorqueNumber(curve.PeakTorque, units.Choice.torque, n0) + " " + ForzaPaddock.Core.Measure.UnitText.TorqueLabel(units.Choice.torque),
                    curve.PeakTorqueRpm.ToString("N0", n0));
                if (curve.Limiter > 0f)
                    status += " " + T.Format("speedo.engine.cut", curve.Limiter.ToString("N0", n0), curve.RedLine.ToString("N0", n0));
                var shifts = new List<string>();
                for (var gear = 1; gear < EngineCurve.MaxGears; gear++)
                    if (curve.KnowsGear(gear)) shifts.Add(gear.ToString(CultureInfo.InvariantCulture) + "›" + (gear + 1).ToString(CultureInfo.InvariantCulture) + " " + curve.ShiftPoint(gear).ToString("N0", n0));
                Tell(status, shifts.Count == 0 ? T.Get("speedo.engine.noGears") : T.Format("speedo.engine.shifts", string.Join("  ·  ", shifts)));
            }
        }

        private void Tell(string status, string shifts)
        {
            if (_engineStatus.Text == status && _engineShifts.Text == shifts) return;
            _engineStatus.Text = status;
            _engineShifts.Text = shifts;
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
            _app.Speedo.SetFps(_fps.Value == "30" ? 30 : 60);
            _bench.Redraw();
        }
    }

    /// <summary>
    /// The designs: the pictures to pick from and the settings of the one shown, under the stage that shows it
    /// (<see cref="SpeedoHead"/>, which the page pins over itself).
    /// </summary>
    internal sealed class Workbench : Stack
    {
        private readonly MainForm _app;
        // Taken off in Dispose: the store outlives the window.
        private readonly Action _onSpeedo;
        private readonly Card _models = new Card(T.Get("speedo.designs.eyebrow"), T.Get("speedo.designs.title"), T.Get("speedo.designs.description"));
        /// <summary>The pictures, made again when a design comes or goes.</summary>
        private readonly Stack _gallery = new Stack { Gap = Theme.S(10) };
        private readonly TextBlock _status = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly PillButton _use;
        private readonly PillButton _delete;
        private readonly PillButton _arrange;
        private readonly PillButton _reset;
        private readonly SpeedoPreview _preview;
        private readonly CardColumns _props = new CardColumns();
        private readonly CardColumns _lightProps = new CardColumns { MinWidth = Theme.S(300) };
        private readonly LightCards _light;
        private readonly List<DesignTile> _tiles = new List<DesignTile>();
        private readonly List<Action<SpeedoDesign>> _loaders = new List<Action<SpeedoDesign>>();
        /// <summary>The sliders whose end depends on the layout.</summary>
        private readonly List<Action<SpeedoDesign>> _ends = new List<Action<SpeedoDesign>>();
        private readonly List<(Control row, Func<SpeedoDesign, bool> applies)> _conditional = new List<(Control, Func<SpeedoDesign, bool>)>();
        private readonly Field _name = new Field(width: 240);
        // A slider sends many changes a second: the file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private SpeedoDesign? _unsaved;
        private SpeedoDesign _shown;
        private bool _loading;
        private int _slot;
        /// <summary>The player opened the other styles' pictures (they also show when the design shown is one of them).</summary>
        private bool _othersOpen;
        private SectionHeader? _others;
        /// <summary>The design the speedometer had when the bench last looked: another preset changes it.</summary>
        private SpeedoDesign? _slotDesign;

        public Workbench(MainForm app)
        {
            _app = app;
            Gap = Theme.S(16);
            _shown = app.Speedo.Current;
            _slotDesign = _shown;
            // In --preview the made-up drive stops at one moment, so the picture is the same every time.
            _preview = new SpeedoPreview(app) { Design = _shown, FixedTime = app.IsPreview ? 6.8 : (double?)null };
            _use = new PillButton(T.Get("speedo.use"), PillKind.Primary, Theme.Glyph.Check, (s, e) => Use());
            Head = new SpeedoHead(_preview, _use);
            Add(_models);
            _models.Add(_gallery);
            _models.Add(_status);
            var actions = _models.Add(new Row { Wrap = true });
            actions.Add(_name);
            actions.Group();
            actions.Add(new PillButton(T.Get("speedo.copy"), PillKind.Secondary, Theme.Glyph.Add, (s, e) => Select(_app.Speedo.CopyAsMine(_shown), rebuild: true)));
            actions.Group();
            _delete = actions.Add(new PillButton(T.Get("button.delete"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => Delete()));
            actions.Group();
            actions.Add(new PillButton(T.Get("speedo.import"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => Import()));
            actions.Group();
            actions.Add(new PillButton(T.Get("speedo.export"), PillKind.Secondary, Theme.Glyph.Open, (s, e) => Export()));
            _name.Box.AccessibleName = T.Get("speedo.name");
            _name.Box.Leave += (s, e) => Rename();
            _name.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Rename();
            };
            // Arranging the pieces inside the box (the owner's request of 2026-12-08): over the preview's top right,
            // by what they change. Not for those made of light, whose pieces go in fields.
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
            _preview.SizeChanged += (s, e) => PlaceButtons();
            _preview.Change = (change, reload) =>
            {
                Edit(change);
                if (reload) Reload();
            };
            Add(_lightProps);
            Add(_props);
            _light = new LightCards(_lightProps, _preview, change => Edit(d =>
            {
                if (d.light != null) change(d.light);
            }), PlaceAsMeant);
            BuildEditor();
            BuildGallery();
            Load(_shown);
            _onSpeedo = () =>
            {
                RefreshInUse();
                RefreshStatus(keepMessage: true);
            };
            _app.Speedo.Changed += _onSpeedo;
            // Another speedometer turned on or off (Overlays › Layout, another preset): the note follows.
            _app.PresetsChanged += () => RefreshStatus(keepMessage: true);
            _saveTimer.Tick += (s, e) => SaveNow();
        }

        /// <summary>The stage and its controls, which the page pins over itself.</summary>
        public SpeedoHead Head { get; }

        /// <summary>Puts this speedometer's box where the model shown was drawn to be (the middle or a side of the screen).</summary>
        private void PlaceAsMeant()
        {
            if (_shown.light == null || !SkiaHost.Ready) return;
            if (!_app.Speedo.IsUsed(_slot, _shown)) Use();
            var place = LightModel.Of(_shown.light.model).Place;
            _app.PlaceBox(_preview.Kind, _shown.light.For(_preview.Mode).mirror ? 1 - place.x : place.x, place.y, place.w);
            ShowMessage(T.Get("light.placed"));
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
                _app.Speedo.Changed -= _onSpeedo;
                SaveNow();
                _saveTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>How a design's name shows: the built-in styles in the app's language.</summary>
        public new static string Shown(SpeedoDesign d)
        {
            if (!d.BuiltIn) return d.name;
            var key = "style." + d.name;
            var text = T.Get(key);
            return text == key ? d.name : text;
        }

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
                _slotDesign = _app.Speedo.DesignOf(value);
                Select(_slotDesign, rebuild: false);
            }
        }

        /// <summary>Whether each speedometer is in the preset in use.</summary>
        private bool[] SlotsOn => SpeedoSlots.Kinds.Select(k => _app.Setup.Find(k) != null).ToArray();

        public void Entered()
        {
            // Another preset may have put another design on this speedometer: the settings follow it.
            var now = _app.Speedo.DesignOf(_slot);
            if (!ReferenceEquals(now, _slotDesign))
            {
                _slotDesign = now;
                if (!ReferenceEquals(now, _shown)) Select(now, rebuild: false);
            }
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

        /// <summary>The arranging buttons, over the preview's top right; the speedometer is drawn under them.</summary>
        private void PlaceButtons()
        {
            var inset = Theme.S(12);
            var right = _preview.Width - inset;
            var tallest = 0;
            foreach (var b in new[] { _arrange, _reset })
            {
                if (b == _reset ? _resetShown != true : _shown.light != null) continue;
                var bw = Sizing.WidthOf(b);
                var bh = Sizing.HeightFor(b, bw);
                right -= bw;
                b.SetBounds(right, inset, bw, bh);
                right -= Theme.S(8);
                tallest = Math.Max(tallest, bh);
            }
            // Only while arranging: a piece under a button could not be taken.
            _preview.TopInset = _preview.Arranging ? Math.Max(0, inset + tallest - Theme.S(12)) : 0;
        }

        // ---- The gallery ----

        private void BuildGallery()
        {
            _tiles.Clear();
            var wasOpen = _others?.Open == true;
            _gallery.Clear();
            // Those of light only where they can be drawn, and in the owner's edition only (Edition.LightSpeedos).
            // Since beta 6 (2026-12-21) the other editions offer model 2 among them (Edition.LightModel).
            if (SkiaHost.Ready && SpeedoStyles.BuiltIn.Any(d => d.light != null && Speedo.SpeedoStore.Offered(d)))
                AddTiles(T.Get("speedo.gallery.light"), SpeedoStyles.BuiltIn.Where(d => d.light != null && Speedo.SpeedoStore.Offered(d)));
            if (_app.Speedo.Mine.Count > 0) AddTiles(T.Get("speedo.gallery.mine"), _app.Speedo.Mine);
            var others = SpeedoStyles.BuiltIn.Where(d => d.light == null).ToList();
            var open = wasOpen || _othersOpen || others.Contains(_shown) || !SkiaHost.Ready;
            var header = _gallery.Add(new SectionHeader(_gallery, T.Format("speedo.gallery.others", others.Count.ToString(CultureInfo.InvariantCulture)), open));
            _others = header;
            var grid = new CardGrid { MinWidth = Theme.S(140), Gap = Theme.S(12) };
            foreach (var d in others) AddTile(grid, d);
            header.Add(grid);
            header.Toggled += (s, e) =>
            {
                _othersOpen = header.Open;
                Sizing.Relayout(_gallery);
            };
            Sizing.Relayout(_gallery);
            RefreshInUse();
        }

        private void AddTiles(string title, IEnumerable<SpeedoDesign> designs)
        {
            _gallery.Add(Parts.Label(title));
            var grid = new CardGrid { MinWidth = Theme.S(140), Gap = Theme.S(12) };
            foreach (var d in designs) AddTile(grid, d);
            _gallery.Add(grid);
        }

        private void AddTile(CardGrid grid, SpeedoDesign d)
        {
            var tile = grid.Add(new DesignTile(d, _app.Speedo));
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
            _models.Refresh(Shown(d));
            RefreshStatus(keepMessage: false);
            _name.Box.Text = Shown(d);
            _name.Box.ReadOnly = d.BuiltIn;
            foreach (var load in _loaders) load(d);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(d);
            ShowSettings(d);
            _delete.Enabled = !d.BuiltIn;
            _loading = false;
            _preview.Forget();
            RefreshArrange();
            _preview.Invalidate();
        }

        /// <summary>The settings that go with the design: those of light have their own.</summary>
        private void ShowSettings(SpeedoDesign d)
        {
            if (d.light != null)
            {
                _preview.Arranging = false;
                if (SkiaHost.Ready) _light.Load(d.light);
            }
            Show(_lightProps, d.light != null && SkiaHost.Ready);
            Show(_props, d.light == null);
            _arrange.Visible = d.light == null;
            PlaceButtons();
            Sizing.Relayout(this);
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
            PlaceButtons();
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
                // The pictures grow by the copy's: the setting under the hand stays where it is.
                var above = _gallery.Height;
                BuildGallery();
                Keep(_gallery.Height - above);
                _loading = true;
                _models.Refresh(d.name);
                _name.Box.Text = d.name;
                _name.Box.ReadOnly = false;
                _delete.Enabled = true;
                _loading = false;
                ShowMessage(T.Format("speedo.copied", d.name));
                _preview.Design = d;
            }
            change(d);
            d.Clean();
            // The settings go on with the copy; after the change, which they had to tell first.
            if (copy && d.light != null && SkiaHost.Ready) _light.Load(d.light);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(d);
            foreach (var end in _ends) end(d);
            if (_unsaved != null && !ReferenceEquals(_unsaved, d)) SaveNow();
            _unsaved = d;
            _saveTimer.Stop();
            _saveTimer.Start();
            _app.Speedo.Touch();
            _tiles.Find(t => ReferenceEquals(t.Design, d))?.Stale();
            RefreshArrange();
            _preview.Invalidate();
        }

        /// <summary>Scrolls the page by what came in above the setting being changed.</summary>
        private void Keep(int more)
        {
            if (more == 0) return;
            for (Control? c = Parent; c != null; c = c.Parent)
                if (c is Page page)
                {
                    var at = -page.AutoScrollPosition.Y;
                    if (at > 0) page.AutoScrollPosition = new Point(0, Math.Max(0, at + more));
                    return;
                }
        }

        private void BuildEditor()
        {
            var general = Section(T.Get("speedo.section.general"));
            var themes = general.Add(new ChoiceRow(T.Get("speedo.theme"), SpeedoTheme.All.Select(t => (t.Name, ThemeName(t.Name))), T.Get("speedo.theme.pick")));
            themes.ValueChanged += (s, e) =>
            {
                var theme = SpeedoTheme.All.FirstOrDefault(t => t.Name == themes.Value);
                if (theme == null) return;
                Edit(d => theme.ApplyTo(d));
                Reload();
                themes.SetQuietly("");
            };
            Choice(general, "speedo.layout", Options<SpeedoLayout>("layout").Where(o => o.Item1 != nameof(SpeedoLayout.Light)), d => d.layout, (d, v) => d.layout = v);

            var gauge = Section(T.Get("speedo.section.gauge"));
            Choice(gauge, "speedo.fill", Options<SpeedoFill>("fill"), d => d.fill, (d, v) => d.fill = v);
            Slider(gauge, "speedo.segments", 4, 120, 1, d => d.segments, (d, v) => d.segments = (int)v, Whole, d => d.Fill != SpeedoFill.Smooth);
            Slider(gauge, "speedo.thickness", 1, 60, 1, d => d.thickness, (d, v) => d.thickness = v, Whole);
            Slider(gauge, "speedo.start", 0, 359, 1, d => d.startAngle, (d, v) => d.startAngle = v, Degrees, d => d.HasArc);
            Slider(gauge, "speedo.sweep", 60, 340, 1, d => d.sweepAngle, (d, v) => d.sweepAngle = v, Degrees, d => d.HasArc);
            Choice(gauge, "speedo.needle", Options<SpeedoNeedle>("needle"), d => d.needle, (d, v) => d.needle = v, d => d.HasDial);
            Check(gauge, "speedo.ticks", d => d.ticks, (d, v) => d.ticks = v, d => d.HasDial);
            Check(gauge, "speedo.tickNumbers", d => d.tickNumbers, (d, v) => d.tickNumbers = v, d => d.HasScaleNumbers);
            Slider(gauge, "speedo.minorTicks", 0, 9, 1, d => d.minorTicks, (d, v) => d.minorTicks = (int)v, Whole, d => d.IsRound && d.ticks);
            Check(gauge, "speedo.gradient", d => d.gradient, (d, v) => d.gradient = v);

            var colours = Section(T.Get("speedo.section.colours"));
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

            var motion = Section(T.Get("speedo.section.motion"));
            Slider(motion, "speedo.glow", 0, 100, 1, d => d.glow * 100f, (d, v) => d.glow = v / 100f, Percent);
            Check(motion, "speedo.glowFollowsRpm", d => d.glowFollowsRpm, (d, v) => d.glowFollowsRpm = v, d => d.glow > 0f);
            Check(motion, "speedo.redlinePulse", d => d.redlinePulse, (d, v) => d.redlinePulse = v);
            Check(motion, "speedo.limiterFlash", d => d.limiterFlash, (d, v) => d.limiterFlash = v);
            Check(motion, "speedo.gearPop", d => d.gearPop, (d, v) => d.gearPop = v);
            Slider(motion, "speedo.smoothing", 0, 95, 1, d => d.smoothing * 100f, (d, v) => d.smoothing = v / 100f, Percent);

            var frame = Section(T.Get("speedo.section.frame"));
            Choice(frame, "speedo.frame", Options<SpeedoFrame>("frame"), d => d.frame, (d, v) => d.frame = v);
            Check(frame, "speedo.plate", d => d.plate, (d, v) => d.plate = v);
            Slider(frame, "speedo.corners", 0, 40, 1, d => d.cornerRadius, (d, v) => d.cornerRadius = v, Whole);
            Choice(frame, "speedo.font", Options<SpeedoFont>("font"), d => d.font, (d, v) => d.font = v);
            Check(frame, "speedo.italic", d => d.italic, (d, v) => d.italic = v);
            Slider(frame, "speedo.speedSize", 40, 250, 5, d => d.speedSize * 100f, (d, v) => d.speedSize = v / 100f, Percent, to: d => d.SpeedSizeTo * 100f);
            Slider(frame, "speedo.gearSize", 40, 250, 5, d => d.gearSize * 100f, (d, v) => d.gearSize = v / 100f, Percent, to: d => d.GearSizeTo * 100f);

            var shows = Section(T.Get("speedo.section.shows"));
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
            var legacy = Section(T.Get("speedo.section.legacy"));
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
            _models.Refresh(_shown.name);
            RefreshStatus(keepMessage: false);
            _tiles.Find(t => ReferenceEquals(t.Design, _shown))?.Stale();
        }

        private Card Section(string title) => _props.Add(new Card("", title) { Gap = Theme.S(2) });

        private void Slider(Card section, string key, float min, float max, float step, Func<SpeedoDesign, float> get, Action<SpeedoDesign, float> set,
                            Func<float, string> format, Func<SpeedoDesign, bool>? applies = null, Func<SpeedoDesign, float>? to = null)
        {
            var row = section.Add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(d => set(d, row.Value));
            if (to != null)
            {
                // Where the layout stops drawing it bigger. The design keeps a larger size, for another layout.
                void End(SpeedoDesign d)
                {
                    row.SetMax(to(d));
                    row.SetQuietly(get(d));
                }
                _loaders.Add(End);
                _ends.Add(End);
            }
            else _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Check(Card section, string key, Func<SpeedoDesign, bool> get, Action<SpeedoDesign, bool> set, Func<SpeedoDesign, bool>? applies = null)
        {
            var row = section.Add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Edit(d => set(d, row.Checked));
            _loaders.Add(d => row.SetQuietly(get(d)));
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Choice(Card section, string key, IEnumerable<(string, string)> options, Func<SpeedoDesign, string> get, Action<SpeedoDesign, string> set,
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

        private void Colour(Card section, string key, Func<SpeedoDesign, string> get, Action<SpeedoDesign, string> set)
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
            CardGround.Paint(g, this);
            var pictureHeight = (int)(Width * 0.72f);
            var frame = new RectangleF(1f, 1f, Width - 2f, pictureHeight - 2f);
            if (_picture == null && Width > 4 && pictureHeight > 4)
                using (var whole = new Bitmap(Width, pictureHeight, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (var pg = Graphics.FromImage(whole))
                    {
                        var area = new RectangleF(0, 0, Width, pictureHeight);
                        // Those of light on a road at night, which shows what they are.
                        var road = pictureHeight * 2.2f * StageLayout.ScreenShape;
                        if (Design.light == null || !LightPainter.Scene(pg, new Rectangle(0, 0, Width, pictureHeight), new RectangleF((Width - road) / 2f, -pictureHeight * 0.9f, road, pictureHeight * 2.2f), "noite"))
                            SpeedoPainter.Backdrop(pg, area);
                        SpeedoPainter.Paint(pg, RectangleF.Inflate(area, -Theme.Sf(8), -Theme.Sf(8)), Design, SpeedoDemo.Still(), 0.0, _store.Units,
                                            light: Design.light == null ? null : LightDemo.Snap("subindo"));
                    }
                    _picture = Theme.Rounded(whole, frame, Theme.FieldCorner);
                }
            if (_picture != null) Theme.Copy(g, _picture, 0, 0);
            Theme.Line(g, frame, Theme.FieldCorner, _selected ? Theme.Accent : _hover ? Theme.Muted : Theme.Border, _selected ? Theme.Sf(2) : 1f);
            if (_inUse)
            {
                var chip = new Rectangle(Theme.S(6), Theme.S(6), Theme.S(54), Theme.S(18));
                Theme.Fill(g, chip, Theme.PillCorner, Theme.Accent);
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

        private const int LeftInset = 0;

        // The same main delta as the boxes over the game (DeltaMainRule, 2026-12-21 sweep T1/T8).
        private readonly LightFeed _feed = new LightFeed { Main = s => ForzaPaddock.Core.Delta.DeltaMainRule.Of(BoxPainter.DeltaLook).Pick(s)?.Gap };
        private readonly LightShelf _shelf = new LightShelf();
        private LightDemo.Drive? _drive;
        private LightState? _last;
        private double _demo;
        private double _clock = double.NaN;
        private bool _paused;
        private float _held = float.NaN;
        private int _told;
        private bool _inGame;
        private LightMode _mode = LightMode.Road;
        private string _car = LightDemo.Cars[0].Key;
        private string _scene = "noite";
        private Bitmap? _road;
        private (Size, RectangleF, string) _roadOf;

        /// <summary>Seen where it is on the game's screen, and not near.</summary>
        public bool InGame
        {
            get => _inGame;
            set
            {
                _inGame = value;
                Invalidate();
            }
        }

        /// <summary>The situation whose look shows (free roam, road race, dirt race).</summary>
        public LightMode Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                if (_drive != null) _drive.Mode = value;
                _last = null;
                Invalidate();
            }
        }

        /// <summary>The made-up car (a key of <see cref="LightDemo.Cars"/>).</summary>
        public string Car
        {
            get => _car;
            set
            {
                _car = value;
                _drive = null;
                _last = null;
                Invalidate();
            }
        }

        /// <summary>The road behind it (a key of the scenes).</summary>
        public string Scene
        {
            get => _scene;
            set
            {
                _scene = value;
                Invalidate();
            }
        }

        /// <summary>Stopped at a moment of the made-up drive, also when the game is being played.</summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                _paused = value;
                _held = float.NaN;
                Invalidate();
            }
        }

        /// <summary>The engine held at a share of its scale, while paused.</summary>
        public void Hold(float share)
        {
            _held = share;
            Invalidate();
        }

        /// <summary>The engine's speed now as a share of its scale, some times a second while it moves by itself.</summary>
        public event Action<float>? RpmShown;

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
            var light = Design.light != null && SkiaHost.Ready;
            var frame = _app.Live();
            var live = frame.Driving && !_app.IsPreview && !_paused;
            var now = _animator.Time;
            var dt = double.IsNaN(_clock) ? 0 : Math.Min(0.1, now - _clock);
            _clock = now;
            if (!_paused) _demo += dt;
            var time = FixedTime ?? _demo;
            var target = live ? frame.Speedo : SpeedoDemo.At(time);
            if (!live && !float.IsNaN(_held))
            {
                target = target.Clone();
                var rpm = _held * target.MaxRpm;
                target.Speed *= rpm / Math.Max(1f, target.Rpm);
                target.Rpm = rpm;
                target.EngineRpm = float.NaN;
            }
            var shown = FixedTime.HasValue ? target : _animator.Step(target, Design.smoothing);
            LightState? state = null;
            if (light)
            {
                if (live) state = _feed.Read(frame, shown, now, _app.Speedo.Units.ForLight, _app.Hub.GhostKind);
                else if (FixedTime.HasValue) state = LightDemo.Snap("subindo", _car, _mode);
                else
                {
                    _drive ??= new LightDemo.Drive(_car, _mode);
                    if (!_paused || _last == null) _last = _drive.Step(dt).Clone();
                    state = float.IsNaN(_held) ? _last : _drive.Held(_last, _held);
                }
                // Each situation set apart: the one being set shows, whatever the car is doing.
                if (live && Design.light!.separate) state.Mode = _mode;
            }
            if (!_paused && ++_told % 6 == 0) RpmShown?.Invoke(state != null ? (float)(state.Rpm / state.MaxRpm) : shown.RpmShare);
            // The hint along the bottom (on more lines when narrow), and while arranging the tray over it.
            var hint = _arranging ? T.Get("speedo.arrange.hint") : live ? T.Get("speedo.preview.live") : T.Get("speedo.preview.demo");
            var hintFont = Theme.Body(8.5f);
            const TextFormatFlags hintFlags = TextFormatFlags.Right | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            var hintWidth = Math.Max(Theme.S(60), Width - LeftInset - Theme.S(24));
            var hintHeight = Math.Max(Theme.S(20), TextRenderer.MeasureText(hint, hintFont, new Size(hintWidth, int.MaxValue), hintFlags).Height);
            var hintBox = new Rectangle(LeftInset + Theme.S(12), Height - Theme.S(6) - hintHeight, hintWidth, hintHeight);
            var bottom = _arranging ? LayTray(hintBox.Top - Theme.S(8)) : Height;
            RectangleF inner;
            if (_arranging)
            {
                var room = new RectangleF(LeftInset, TopInset, Math.Max(Theme.Sf(120), Width - LeftInset), Math.Max(Theme.Sf(80), bottom - TopInset));
                inner = RectangleF.Inflate(room, -Theme.Sf(24), -Theme.Sf(24));
            }
            else
            {
                var (centre, share) = Place(light);
                RectangleF whole;
                (inner, whole) = StageLayout.Of(new SizeF(Width, Height), centre, share, Design.Aspect, _inGame, 0f);
                // To the pixel, as over the game.
                inner = new RectangleF((float)Math.Round(inner.X), (float)Math.Round(inner.Y), (float)Math.Round(inner.Width), (float)Math.Round(inner.Height));
                PaintRoad(g, whole);
            }
            // At the speedometer's own opacity, with its background picture (2026-12-14); neither while arranging: the
            // pieces must read clearly.
            var style = _app.Settings.Boxes ?? BoxStyle.Standard();
            var opacity = _arranging ? 1f : style.BoxOpacityOf(Kind);
            var picture = _arranging ? null : style.PictureShown(Kind);
            BoxBackground.PaintFaded(g, inner, opacity, (pg, r) => SpeedoPainter.Paint(pg, r, Design, shown, time, _app.Speedo.Units, _arranging ? _boxes : null, picture: picture, light: state, shelf: _shelf));
            _frame = SpeedoPainter.Frame(inner, Design);
            if (_arranging) PaintArranging(g);
            // On any sky or snow, the hint keeps its own shade behind it.
            var ink = TextRenderer.MeasureText(hint, hintFont, new Size(hintWidth, int.MaxValue), hintFlags);
            Theme.Smooth(g);
            Theme.Fill(g, new RectangleF(hintBox.Right - ink.Width - Theme.Sf(8), hintBox.Top - Theme.Sf(2), ink.Width + Theme.Sf(16), hintBox.Height + Theme.Sf(4)), Theme.Sf(8), Color.FromArgb(120, 0, 0, 0));
            TextRenderer.DrawText(g, hint, hintFont, hintBox, Color.FromArgb(235, 235, 235), hintFlags);
            // The corners, as the cards'.
            using (var corners = Theme.Round(new RectangleF(0f, 0f, Width, Height), Theme.CardCorner))
            {
                corners.AddRectangle(new RectangleF(-1f, -1f, Width + 2f, Height + 2f));
                if (Parent != null && Theme.OnPage(Parent.BackColor) && Glass.Backdrop != null)
                {
                    var clip = g.Clip;
                    g.SetClip(corners, System.Drawing.Drawing2D.CombineMode.Intersect);
                    Glass.Slice(g, this, ClientRectangle, cut: true);
                    g.Clip = clip;
                }
                else
                    using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillPath(b, corners);
            }
        }

        /// <summary>Where the speedometer is on the game's screen: its box's place in the setup, else where its model goes.</summary>
        private (PointF centre, float width) Place(bool light)
        {
            var aspect = Design!.Aspect * StageLayout.ScreenShape;
            var box = _app.Setup.Find(Kind);
            if (box != null && !_app.IsPreview) return (new PointF((float)(box.X + box.Width / 2), (float)(box.Y + box.Width * aspect / 2)), (float)box.Width);
            if (!light || !SkiaHost.Ready) return (new PointF(0.86f, 0.76f), 0.2f);
            var p = LightModel.Of(Design.light!.model).Place;
            return (new PointF((float)(Design.light.For(_mode).mirror ? 1 - p.x : p.x), (float)p.y), (float)p.w);
        }

        /// <summary>The road behind it, kept: drawn again only for another size, place or scenery.</summary>
        private void PaintRoad(Graphics g, RectangleF whole)
        {
            var key = (Size, whole, _scene);
            if (_road == null || !key.Equals(_roadOf))
            {
                var picture = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var rg = Graphics.FromImage(picture))
                    if (!LightPainter.Scene(rg, new Rectangle(0, 0, picture.Width, picture.Height), whole, _scene)) SpeedoPainter.Backdrop(rg, new RectangleF(0f, 0f, picture.Width, picture.Height));
                _road?.Dispose();
                _road = picture;
                _roadOf = key;
            }
            Theme.Copy(g, _road, 0, 0);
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
            if (disposing)
            {
                _timer.Dispose();
                _shelf.Dispose();
                _road?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
