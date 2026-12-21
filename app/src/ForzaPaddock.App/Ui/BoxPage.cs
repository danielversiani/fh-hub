using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One overlay's tab (the owner, 2026-12-03: one tab per overlay, the live example in the middle and
    /// the options on the right): whether it shows in the game, the overlay drawing itself as it would over
    /// the game, and what it shows. The delta bar, the radar and the speedometer have pages of their own;
    /// the boxes that stand in for the game's HUD share the HUD tab (<see cref="HudPage"/>), the car's
    /// dynamics the Dynamics tab (<see cref="DynamicsPage"/>).
    /// </summary>
    internal sealed class BoxPage : Page
    {
        private readonly BoxPanel _panel;
        /// <summary>The Car tab only: which car the number driven is, and where the app learned it (2026-12-11).</summary>
        private readonly CarRecognition? _recognition;

        public BoxPage(MainForm app, BoxKind kind) : base(T.Get("box." + kind))
        {
            _panel = Content.Add(new BoxPanel(app, kind));
            if (kind == BoxKind.Car) _recognition = new CarRecognition(app, Content);
        }

        public override void Entered()
        {
            _panel.Entered();
            _recognition?.Entered();
        }

        public override void Tick()
        {
            _panel.Tick();
            _recognition?.Tick();
        }
    }

    /// <summary>
    /// What one overlay's tab holds, its cards one under the other: whether it shows in the preset in use,
    /// the live example and its options. On a tab of its own (<see cref="BoxPage"/>) or as one of the HUD
    /// tab's boxes (<see cref="HudPage"/>), the Dynamics tab's (<see cref="DynamicsPage"/>) or the Inputs
    /// tab's (<see cref="CommandsPage"/>; the controller boxes' options are in BoxPanel.Pad.cs), or one of the Layout
    /// tab's picture boxes (<see cref="OverlaysPage"/>; their options are in BoxPanel.Image.cs).
    /// </summary>
    internal sealed partial class BoxPanel : Stack
    {
        private readonly MainForm _app;
        private readonly BoxKind _kind;
        private readonly Toggle _show;
        private readonly BoxLive _live;
        private readonly OwnOpacityRows _opacity;
        /// <summary>This overlay's background picture (2026-12-14), under its opacity.</summary>
        private readonly PictureRows _backdrop;
        /// <summary>This overlay's own look (2026-12-15): typeface, text colour, shadow and background, each following the shared one until set.</summary>
        private readonly OwnLookRows _look;
        private readonly List<Action<BoxOptions>> _loaders = new List<Action<BoxOptions>>();
        /// <summary>The rows that only do something with some choices, and when they do.</summary>
        private readonly List<(Control row, Func<BoxOptions, bool> applies)> _conditional = new List<(Control row, Func<BoxOptions, bool> applies)>();
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        public BoxPanel(MainForm app, BoxKind kind)
        {
            _app = app;
            _kind = kind;
            // The same gap as between a page's cards.
            Gap = Theme.S(16);
            var game = Add(new Card(T.Get("boxpage.game.eyebrow"), T.Get("box." + kind), T.Get("boxpage.game.description")) { Highlight = true });
            _show = game.Add(new Toggle(T.Get("boxpage.show"), T.Get("boxinfo." + kind)));
            _show.CheckedChanged += (s, e) =>
            {
                if (!_loading) _app.SetBox(_kind, _show.Checked);
            };

            var look = Add(new Card(T.Get("boxpage.look.eyebrow"), T.Get("boxpage.look.title"), T.Get("boxpage.look." + kind)));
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
                // When it shows (the owner, 2026-12-15): after a car change and standing, or all the time while driving.
                case BoxKind.Car:
                    Choice(options, "carbox.show", Enum.GetNames(typeof(CarBoxShow)), "carbox.show.", o => o.carShow, (o, v) => o.carShow = v);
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
                    Check(options, "boxopts.racesTrack", o => o.racesTrack, (o, v) => o.racesTrack = v);
                    Check(options, "boxopts.racesConditions", o => o.racesConditions, (o, v) => o.racesConditions = v);
                    Check(options, "boxopts.racesCarPick", o => o.racesCarPick, (o, v) => o.racesCarPick = v);
                    Check(options, "boxopts.racesOffMeta", o => o.racesOffMeta, (o, v) => o.racesOffMeta = v);
                    Choice(options, "boxopts.racesHide", BoxOptions.RacesHideChoices.Select(s => s.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(), "boxopts.racesHide.",
                           o => o.racesHide.ToString(System.Globalization.CultureInfo.InvariantCulture),
                           (o, v) => o.racesHide = int.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    break;
                // The boxes that stand in for the game's HUD (2026-12-10), in the HUD tab.
                case BoxKind.Laps:
                    Look(options, o => o.lapsLook, (o, v) => o.lapsLook = v);
                    Check(options, "boxopts.lapsBar", o => o.lapsBar, (o, v) => o.lapsBar = v);
                    // The bar's colour (the owner, 2026-12-15): swatches or any colour; only the app's look has the bar.
                    var barColour = Swatches(options, "rgb.lapsBar", BoxOptions.LapsBarChoices, o => o.lapsBarColour, (o, v) => o.lapsBarColour = v, "rgb.colour.");
                    _conditional.Add((barColour, o => o.lapsBar && o.LapsLook == HudLook.Paddock));
                    Check(options, "boxopts.lapsRemaining", o => o.lapsRemaining, (o, v) => o.lapsRemaining = v);
                    break;
                case BoxKind.Times:
                    Look(options, o => o.timesLook, (o, v) => o.timesLook = v);
                    Choice(options, "boxopts.timesTarget", Enum.GetNames(typeof(HudTarget)), "boxopts.timesTarget.", o => o.timesTarget, (o, v) => o.timesTarget = v);
                    Check(options, "boxopts.timesRowTarget", o => o.timesRowTarget, (o, v) => o.timesRowTarget = v);
                    Check(options, "boxopts.timesRowLap", o => o.timesRowLap, (o, v) => o.timesRowLap = v);
                    Check(options, "boxopts.timesRowLast", o => o.timesRowLast, (o, v) => o.timesRowLast = v);
                    Check(options, "boxopts.timesRowBest", o => o.timesRowBest, (o, v) => o.timesRowBest = v);
                    Check(options, "boxopts.timesRowTotal", o => o.timesRowTotal, (o, v) => o.timesRowTotal = v);
                    var decimals = Enumerable.Range(BoxOptions.MinDecimals, BoxOptions.MaxDecimals - BoxOptions.MinDecimals + 1)
                                             .Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    Choice(options, "boxopts.timesDecimals", decimals, "boxopts.timesDecimals.",
                           o => o.timesDecimals.ToString(System.Globalization.CultureInfo.InvariantCulture),
                           (o, v) => o.timesDecimals = int.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    Check(options, "boxopts.timesFlag", o => o.timesFlag, (o, v) => o.timesFlag = v);
                    // Wall and car hits flag a lap too (the owner, 2026-12-15), estimated: greyed out while laps are not flagged.
                    var hits = Check(options, "hudflag.hits", o => o.timesHits, (o, v) => o.timesHits = v);
                    _conditional.Add((hits, o => o.timesFlag));
                    var hitMin = Choice(options, "hudflag.hitMin", BoxOptions.HitSizeChoices, "hudflag.hitMin.", o => o.timesHitMin, (o, v) => o.timesHitMin = v);
                    _conditional.Add((hitMin, o => o.timesFlag && o.timesHits));
                    break;
                case BoxKind.Position:
                    Look(options, o => o.positionLook, (o, v) => o.positionLook = v);
                    Check(options, "boxopts.positionChange", o => o.positionChange, (o, v) => o.positionChange = v);
                    break;
                case BoxKind.Compass:
                    Choice(options, "boxopts.compassModel", Enum.GetNames(typeof(CompassModel)), "boxopts.compassModel.", o => o.compassModel, (o, v) => o.compassModel = v);
                    Check(options, "boxopts.compassDegrees", o => o.compassDegrees, (o, v) => o.compassDegrees = v);
                    break;
                // The one-strip HUD (2026-12-19): the cells beside the lap and the time now.
                case BoxKind.HudStrip:
                    Check(options, "boxopts.stripBest", o => o.stripBest, (o, v) => o.stripBest = v);
                    Check(options, "boxopts.stripDelta", o => o.stripDelta, (o, v) => o.stripDelta = v);
                    Check(options, "boxopts.stripTotal", o => o.stripTotal, (o, v) => o.stripTotal = v);
                    Check(options, "boxopts.stripLeft", o => o.stripLeft, (o, v) => o.stripLeft = v);
                    break;
                // The car's dynamics (2026-12-11), in the Dynamics tab.
                case BoxKind.Drift:
                    Choice(options, "boxopts.driftLook", Enum.GetNames(typeof(DriftLook)), "boxopts.driftLook.", o => o.driftLook, (o, v) => o.driftLook = v);
                    // The number (the owner, 2026-12-11): where it goes in the ruler look, its size and the side arrow in both.
                    // The rows that do nothing in the look chosen are greyed out, as in the delta bar's tab.
                    var place = Choice(options, "boxopts.driftReadout", Enum.GetNames(typeof(DriftReadoutPlace)), "boxopts.driftReadout.", o => o.driftReadout, (o, v) => o.driftReadout = v);
                    _conditional.Add((place, o => o.DriftLook == DriftLook.Ruler));
                    var size = Slider(options, "boxopts.driftReadoutSize", BoxOptions.MinDriftReadoutSize, BoxOptions.MaxDriftReadoutSize, 10f, v => v.ToString("0", T.Culture) + "%",
                                      o => o.driftReadoutSize, (o, v) => o.driftReadoutSize = v);
                    _conditional.Add((size, DriftNumberShown));
                    var arrow = Check(options, "boxopts.driftArrow", o => o.driftArrow, (o, v) => o.driftArrow = v);
                    _conditional.Add((arrow, DriftNumberShown));
                    Choice(options, "boxopts.driftShow", Enum.GetNames(typeof(DriftShow)), "boxopts.driftShow.", o => o.driftShow, (o, v) => o.driftShow = v);
                    Choice(options, "boxopts.driftRange", BoxOptions.DriftRangeChoices.Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(), "boxopts.driftRange.",
                           o => o.driftRange.ToString(System.Globalization.CultureInfo.InvariantCulture),
                           (o, v) => o.driftRange = int.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                    Slider(options, "boxopts.driftThreshold", BoxOptions.MinDriftThreshold, BoxOptions.MaxDriftThreshold, 1f, v => v.ToString("0", T.Culture) + "\u00b0",
                           o => o.driftThreshold, (o, v) => o.driftThreshold = v);
                    var peak = Check(options, "boxopts.driftPeak", o => o.driftPeak, (o, v) => o.driftPeak = v);
                    _conditional.Add((peak, o => o.DriftLook == DriftLook.Ruler));
                    break;
                case BoxKind.GForce:
                    Choice(options, "boxopts.gforceLook", Enum.GetNames(typeof(GForceLook)), "boxopts.gforceLook.", o => o.gforceLook, (o, v) => o.gforceLook = v);
                    Choice(options, "boxopts.gforceScale", Enum.GetNames(typeof(GForceScale)), "boxopts.gforceScale.", o => o.gforceScale, (o, v) => o.gforceScale = v);
                    Check(options, "boxopts.gforceFelt", o => o.gforceFelt, (o, v) => o.gforceFelt = v);
                    // The trail, the records area and the peaks are the classic plate's: greyed out in the minimal look.
                    var trail = Check(options, "boxopts.gforceTrail", o => o.gforceTrail, (o, v) => o.gforceTrail = v);
                    _conditional.Add((trail, o => o.GForceLook == GForceLook.Classic));
                    var trailSeconds = Slider(options, "boxopts.gforceTrailSeconds", BoxOptions.MinTrailSeconds, BoxOptions.MaxTrailSeconds, 1f, v => v.ToString("0", T.Culture) + " s",
                                              o => o.gforceTrailSeconds, (o, v) => o.gforceTrailSeconds = v);
                    _conditional.Add((trailSeconds, o => o.GForceLook == GForceLook.Classic && o.gforceTrail));
                    var envelope = Check(options, "boxopts.gforceEnvelope", o => o.gforceEnvelope, (o, v) => o.gforceEnvelope = v);
                    _conditional.Add((envelope, o => o.GForceLook == GForceLook.Classic));
                    var peaks = Check(options, "boxopts.gforcePeaks", o => o.gforcePeaks, (o, v) => o.gforcePeaks = v);
                    _conditional.Add((peaks, o => o.GForceLook == GForceLook.Classic));
                    Check(options, "boxopts.gforceColourByG", o => o.gforceColourByG, (o, v) => o.gforceColourByG = v);
                    Slider(options, "boxopts.gforceSmoothing", 0f, BoxOptions.MaxGForceSmoothing, 5f, v => v.ToString("0", T.Culture) + "%",
                           o => o.gforceSmoothing, (o, v) => o.gforceSmoothing = v);
                    break;
                case BoxKind.Suspension:
                    Choice(options, "boxopts.suspensionLook", Enum.GetNames(typeof(SuspensionLook)), "boxopts.suspensionLook.", o => o.suspensionLook, (o, v) => o.suspensionLook = v);
                    Choice(options, "boxopts.suspensionUnit", Enum.GetNames(typeof(SuspensionUnit)), "boxopts.suspensionUnit.", o => o.suspensionUnit, (o, v) => o.suspensionUnit = v);
                    Check(options, "boxopts.suspensionAlert", o => o.suspensionAlert, (o, v) => o.suspensionAlert = v);
                    // The count shows in the bars only, the lines' duration in the lines only.
                    var count = Check(options, "boxopts.suspensionCount", o => o.suspensionCount, (o, v) => o.suspensionCount = v);
                    _conditional.Add((count, o => o.SuspensionLook == SuspensionLook.Bars));
                    var traceSeconds = Slider(options, "boxopts.suspensionTraceSeconds", BoxOptions.MinTraceSeconds, BoxOptions.MaxTraceSeconds, 1f, v => v.ToString("0", T.Culture) + " s",
                                              o => o.suspensionTraceSeconds, (o, v) => o.suspensionTraceSeconds = v);
                    _conditional.Add((traceSeconds, o => o.SuspensionLook == SuspensionLook.Trace));
                    break;
                // The controller boxes (2026-12-12), in the Inputs tab (BoxPanel.Pad.cs).
                case BoxKind.Pad:
                case BoxKind.GhostPad:
                    PadOptions(options, kind == BoxKind.GhostPad);
                    break;
                // The player's pictures (2026-12-14), in the Layout tab (BoxPanel.Image.cs).
                case BoxKind.Image:
                case BoxKind.Image2:
                case BoxKind.Image3:
                case BoxKind.Image4:
                    ImageOptions(options);
                    break;
            }
            // This overlay's own opacity, or the one all of them share (2026-12-08).
            _opacity = new OwnOpacityRows(app, kind, () => _live.Invalidate(), c => options.Add(c));
            // Its background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay com transparência
            // configurável"), kept with the boxes' style like its opacities, so the preset's snapshot carries it.
            _backdrop = new PictureRows(app, () => app.Settings.Boxes ??= BoxStyle.Standard(), kind, () => _live.Invalidate(), c => options.Add(c));
            // Its own look (the owner's answer of 2026-12-15, "Todas as caixas"): the picture boxes have no text, only the background.
            _look = new OwnLookRows(app, kind, text: !ImageBoxes.Is(kind), () => _live.Invalidate(), c => options.Add(c))
            {
                // The rows that change nothing while the box draws no background (A2, A3 of the 2026-12-21 sweep) are greyed
                // as the options' own rows are. The typeface, text colour and shadow still apply in the HUD's Legacy look.
                Background = BackgroundDrawn,
            };
            // The Legacy HUD boxes still draw the soft shadow with "Fundo: Sombra suave", which the background opacity sets.
            _opacity.Background = () => BackgroundDrawn() || (Legacy() && (app.Settings.Boxes ?? BoxStyle.Standard()).Fill == BoxFill.Shadow);
            // Back to the shared look and opacities (A10 of the 2026-12-21 sweep), asked first.
            options.Add(new Row()).Add(new PillButton(T.Get("look.reset"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => ResetLook()));
            // What every overlay shares: the background (in Layout) and where it sits (Edit boxes). The picture boxes
            // are on the Layout tab already, under that background.
            if (!ImageBoxes.Is(kind))
            {
                options.Add(new TextBlock(T.Get("boxpage.shared"), Theme.Body(9f), Theme.Muted));
                var go = options.Add(new Row { Gap = Theme.S(10) });
                go.Add(new PillButton(T.Get("boxpage.toLayout"), PillKind.Secondary, Theme.Glyph.Grid, (s, e) => _app.Go("layout")));
            }

            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
            _app.PresetsChanged += LoadShown;
        }

        /// <summary>
        /// Whether the box draws its background now (A2, A3 of the 2026-12-21 sweep): not the HUD boxes in the game's Legacy
        /// look (no plate, as in the game), not a picture box or a drawn controller with "Fundo atrás…" off (the Minimal
        /// controller always has it).
        /// </summary>
        private bool BackgroundDrawn()
        {
            var o = _app.Settings.BoxOptions;
            if (o == null) return true;
            switch (_kind)
            {
                case BoxKind.Laps:
                case BoxKind.Times:
                case BoxKind.Position:
                    return !Legacy();
                case BoxKind.Pad:
                    return o.ResolvePadLook(ForzaPaddock.Core.Pad.PadFamily.Unknown) == ForzaPaddock.Core.Pad.PadLook.Minimal || o.padBackground;
                case BoxKind.GhostPad:
                    return o.ResolveGhostPadLook(ForzaPaddock.Core.Pad.PadFamily.Unknown) == ForzaPaddock.Core.Pad.PadLook.Minimal || o.ghostPadBackground;
                default:
                    return !ImageBoxes.Is(_kind) || o.ImageBackgroundOf(_kind);
            }
        }

        /// <summary>A HUD box in the game's Legacy look: no plate, as in the game, whatever the background (A2).</summary>
        private bool Legacy()
        {
            var o = _app.Settings.BoxOptions;
            if (o == null) return false;
            switch (_kind)
            {
                case BoxKind.Laps: return o.LapsLook == HudLook.Legacy;
                case BoxKind.Times: return o.TimesLook == HudLook.Legacy;
                case BoxKind.Position: return o.PositionLook == HudLook.Legacy;
                default: return false;
            }
        }

        /// <summary>
        /// "Voltar ao padrão" (A10 of the 2026-12-21 sweep): after a question, this box's own look and opacities follow the
        /// shared ones again (<see cref="OwnLookRows.ForgetOwn"/>). Its options above and its background picture stay.
        /// </summary>
        private void ResetLook()
        {
            if (!Dialogs.Confirm(FindForm(), T.Get("look.reset"), T.Format("look.reset.box.question", T.Get("box." + _kind)), T.Get("look.reset.yes"))) return;
            OwnLookRows.ForgetOwn(_app.Settings.Boxes ??= BoxStyle.Standard(), _kind);
            _opacity.Load();
            _look.Load();
            _app.ApplyBoxOptions();
            _app.SaveSettings();
            _live.Invalidate();
        }

        /// <summary>The laps, times and position boxes' look: the app's own or like the game's (one help for the three).</summary>
        private void Look(Stack into, Func<BoxOptions, string> get, Action<BoxOptions, string> set) =>
            Choice(into, "boxopts.hudLook", Enum.GetNames(typeof(HudLook)), "boxopts.hudLook.", get, set);

        /// <summary>The drift's number shows: the minimal look always has it, the ruler unless its place is "none".</summary>
        private static bool DriftNumberShown(BoxOptions o) => o.DriftLook == DriftLook.Minimal || o.DriftReadout != DriftReadoutPlace.Hidden;

        private ChoiceRow Choice(Stack into, string key, string[] names, string prefix, Func<BoxOptions, string> get, Action<BoxOptions, string> set)
        {
            var row = into.Add(new ChoiceRow(T.Get(key), names.Select(n => (n, T.Get(prefix + n)))) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, row.Value));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }

        private CheckRow Check(Stack into, string key, Func<BoxOptions, bool> get, Action<BoxOptions, bool> set)
        {
            var row = into.Add(new CheckRow(T.Get(key)) { Help = T.Get(key + ".help") });
            row.CheckedChanged += (s, e) => Change(o => set(o, row.Checked));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }

        /// <summary>A whole number on a track (the drift's threshold and number size, the trail's and the trace's seconds, the smoothing).</summary>
        private SliderRow Slider(Stack into, string key, float min, float max, float step, Func<float, string> format, Func<BoxOptions, int> get, Action<BoxOptions, int> set)
        {
            var row = into.Add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Get(key + ".help") });
            row.ValueChanged += (s, e) => Change(o => set(o, (int)Math.Round(row.Value)));
            _loaders.Add(o => row.SetQuietly(get(o)));
            return row;
        }

        /// <summary>A choice changed: the overlays and the example follow at once, the file is written in a moment.</summary>
        private void Change(Action<BoxOptions> change)
        {
            if (_loading) return;
            change(_app.Settings.BoxOptions!);
            Greyed();
            // The look rows follow the options too: a Legacy look or a "Fundo atrás…" check greys or lights them (A2, A3).
            _look.Load();
            _opacity.Load();
            _app.ApplyBoxOptions();
            _live.Invalidate();
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        /// <summary>The rows that do nothing with the choices made are greyed out (the drift's number in the minimal look…).</summary>
        private void Greyed()
        {
            foreach (var (row, applies) in _conditional) row.Enabled = applies(_app.Settings.BoxOptions!);
        }

        /// <summary>The tab came to the front (or the HUD tab chose this box): the saved values on the rows.</summary>
        public void Entered()
        {
            LoadShown();
            _loading = true;
            foreach (var load in _loaders) load(_app.Settings.BoxOptions!);
            Greyed();
            _loading = false;
            _opacity.Load();
            _backdrop.Load();
            _look.Load();
            _live.Invalidate();
        }

        private void LoadShown()
        {
            _loading = true;
            _show.SetQuietly(_app.Setup.Find(_kind) != null);
            _loading = false;
        }

        public void Tick()
        {
            _live.Step();
            _backdrop.Tick();
            PictureTick();
        }
    }

    /// <summary>
    /// An overlay drawing itself at the size it has over the game (its place in the preset in use, on the game's screen;
    /// 2026-12-21), scaled down to fit: the game's telemetry while the player drives, else a lap the app makes up (the slip
    /// warnings take turns, so each can be seen).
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

        public int HeightFor(int width) => Theme.S(HeightOf(_kind));

        /// <summary>The example's height at 100%: the HUD boxes are small over a 1080p game (2026-12-10).</summary>
        private static int HeightOf(BoxKind kind)
        {
            switch (kind)
            {
                case BoxKind.Races:
                    return 560;
                case BoxKind.Tunes:
                case BoxKind.CarNotes:
                case BoxKind.Radar:
                    return 420;
                case BoxKind.Times:
                    return 280;
                case BoxKind.Laps:
                case BoxKind.Position:
                case BoxKind.Compass:
                case BoxKind.HudStrip:
                case BoxKind.Drift:
                case BoxKind.Image:
                case BoxKind.Image2:
                case BoxKind.Image3:
                case BoxKind.Image4:
                    return 220;
                default:
                    return 340;
            }
        }

        /// <summary>The next moment of the made-up lap (the app's clock ticks ten times a second).</summary>
        public void Step()
        {
            // A picture box's example has no made-up lap: its panel draws it again when the picture changes or an animated
            // GIF shows another frame (BoxPanel.Image.cs).
            if (_app.IsPreview || !_app.Animates(this) || ImageBoxes.Is(_kind)) return;
            _step++;
            Invalidate();
        }

        private Frame Moment(out bool live)
        {
            // A picture shows the same with or without the game.
            if (ImageBoxes.Is(_kind))
            {
                live = false;
                return new Frame();
            }
            var f = _app.Live();
            if (_kind == BoxKind.Races)
            {
                // The championship the player is in, else a made-up one.
                var options = _app.Settings.BoxOptions ?? new BoxOptions();
                var board = _app.IsPreview ? null : _app.Races.Board(_app.Hub.LastCar(), options);
                live = board != null;
                return new Frame { Races = board ?? Screens.RacesWatch.Sample(_app.Routes.Matcher.Routes, options) };
            }
            if (PadBoxes.Is(_kind))
            {
                // The controller when it is read (the tab reads it while this example shows), the game's and the
                // ghost's values while driving, else a made-up round of every button (2026-12-12). In --preview the
                // frame is the one kept sample: filled into a frame of its own, so the made-up controller never
                // comes back next time as one read (and the example labelled live).
                var into = _app.IsPreview ? new Frame() : f;
                live = PadBoxes.Fill(into, f, !_app.IsPreview && f.Fresh && f.Driving, _kind, _app.Settings.BoxOptions ?? new BoxOptions(),
                                     _app.IsPreview ? 2.0 : _step / 10.0) && !_app.IsPreview;
                return into;
            }
            live = !_app.IsPreview && f.Fresh && f.Driving;
            if (live)
            {
                if ((_kind == BoxKind.Tunes || _kind == BoxKind.CarNotes) && f.Screen == null) f.Screen = BoxDemo.Screen(_app);
                // The example shows the drift angle between drifts too (its minimal look never fades away here).
                if (_kind == BoxKind.Drift) f.Drift = OverlayManager.ShownAlways(f.Drift, _app.Settings.BoxOptions);
                return f;
            }
            var demo = BoxDemo.At(_app.IsPreview ? 0 : _step);
            if (_kind == BoxKind.Tunes || _kind == BoxKind.CarNotes) demo.Screen = BoxDemo.Screen(_app);
            if (_kind == BoxKind.Slip) BoxDemo.SlipTurn(demo, _app.IsPreview ? 0 : _step);
            if (_kind == BoxKind.Drift) demo.Drift = OverlayManager.ShownAlways(demo.Drift, _app.Settings.BoxOptions);
            return demo;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            var area = new Rectangle(0, 0, Width - 1, Height - 1);
            // A sky over a road, like the pictures of the boxes: the overlay reads over the game, not over the app.
            using (var path = Theme.Round(area, Theme.Corner))
            using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                g.FillPath(sky, path);

            var frame = Moment(out var live);
            // The box as the player has it (2026-12-21): its place in the preset in use, on the screen the game is on, so its
            // words look as big next to the rest as they will over the game (it was always the default place over a 1080p
            // game, and a big box on a 1440p screen read much better here than in the game). The default place when the
            // preset has none, and always in --preview (the same picture every time).
            var placement = (_app.IsPreview ? null : _app.Current.Find(_kind)) ?? Preset.Placement(_kind);
            var screen = _app.IsPreview ? new Size(1920, 1080) : _app.Game.ScreenBounds.Size;
            if (screen.Width <= 0 || screen.Height <= 0) screen = new Size(1920, 1080);
            var size = new Size(Math.Max(1, (int)Math.Round(placement.Width * screen.Width)), Math.Max(1, (int)Math.Round(placement.Height * screen.Height)));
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
                BoxBackground.DrawFaded(g, box, new Rectangle(at, shown), (_app.Settings.Boxes ?? BoxStyle.Standard()).BoxOpacityOf(_kind));
            }

            // Where the picture comes from.
            var label = live ? T.Get("boxpage.live")
                : T.Get(_kind == BoxKind.Races ? "boxpage.exampleRaces" : _kind == BoxKind.Tunes || _kind == BoxKind.CarNotes ? "boxpage.exampleScreen"
                        : ImageBoxes.Is(_kind) ? "images.example" : "boxpage.example");
            var font = Theme.BodySemibold(8.5f);
            var textSize = TextRenderer.MeasureText(label, font, Size.Empty, TextFormatFlags.NoPadding);
            var tag = new Rectangle(area.Left + Theme.S(12), area.Top + Theme.S(10), textSize.Width + Theme.S(live ? 30 : 18), Theme.S(22));
            Theme.Fill(g, tag, Theme.Corner, Color.FromArgb(190, 13, 15, 16));
            var textLeft = tag.Left + Theme.S(9);
            if (live)
            {
                var dot = new PointF(tag.Left + Theme.S(12), tag.Top + tag.Height / 2f);
                Theme.GlowDot(g, dot, Theme.Sf(3.5f), Theme.Accent);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, dot.X - Theme.Sf(3.5f), dot.Y - Theme.Sf(3.5f), Theme.Sf(7), Theme.Sf(7));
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
            // The wheels, the angle and the side G are what the box's card draws (2026-12-19).
            var states = new[]
            {
                new SlipState { Balance = Balance.Understeer, SpeedLost = 4.4f, Angle = 3f, SideG = 1.1f, Grip = new WheelSet(1.5f, 1.3f, 0.6f, 0.5f) },
                new SlipState { Balance = Balance.Oversteer, SpeedLost = 1.8f, Angle = -12f, SideG = -1.4f, Grip = new WheelSet(0.4f, 0.5f, 1.25f, 1.45f) },
                new SlipState { WheelSpin = true, Angle = 1f, Ratio = new WheelSet(0f, 0f, 1.6f, 2.4f), Grip = new WheelSet(0.3f, 0.3f, 1.2f, 1.9f) },
                new SlipState { Lockup = true, Ratio = new WheelSet(-3.4f, -0.4f, 0f, 0f), Grip = new WheelSet(1.6f, 0.9f, 0.4f, 0.4f) },
            };
            var s = states[(step / 25) % states.Length];
            f.SlipAlert = s;
            f.LastSlip = s;
        }

        private static List<Frame> Make()
        {
            var frames = new List<Frame>();
            // The championship's laps, as the app gives them in a race (the HUD boxes read "2/3").
            var session = new TelemetrySession { HudRace = OverlayManager.SampleRace };
            long now = 0;
            var n = 0;
            foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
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
                    TuneName = T.Get("car.sampleTune"),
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
