using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Home: a notice when a newer version of the app is out, then numbered cards (the demo of 2026-12-19): the first steps
    /// while they apply, the overlays, the last lap, Data Out and the car recognized; and, the whole width, what changed in
    /// the reference lists (owner, 2026-11-28: the site's updates as a list, instead of the live dashboard). The cards over
    /// the list are low (the owner, 2026-12-19: "lembra de manter as proporções que temos hoje e a legibilidade da lista de
    /// tunes da home"): at 1280 x 860 the list shows about as many tunes as before them.
    /// </summary>
    internal sealed class HomePage : Page
    {
        private readonly MainForm _app;
        // The stores outlive the window, which is built again on a DPI or text-size change (MainForm.RebuildUi):
        // what the page subscribed is taken off in Dispose.
        private readonly Action _onLaps;
        private readonly Action _onNews;
        private readonly Action _onUpdates;
        private readonly Card _update = new Card(T.Get("update.eyebrow")) { Highlight = true };
        private bool _updateShown = true;
        /// <summary>The cards at the top: three side by side at most, so the list under them keeps its place.</summary>
        private readonly CardGrid _cards = new CardGrid { MaxColumns = 3, Stretch = true };
        private readonly Card _newsCard = new Card(T.Get("news.eyebrow"), T.Get("news.title"), T.Get("news.description"));
        private readonly NewsList _news = new NewsList();

        public HomePage(MainForm app) : base(T.Get("page.home"))
        {
            _app = app;
            Content.Add(_update);
            _update.Add(new Row()).Add(new PillButton(T.Get("update.download"), PillKind.Primary, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start(Edition.DownloadUrl)));

            Content.Add(_cards);
            foreach (var low in new[] { _steps, _overlays, _lap, _connection })
            {
                low.Padding = new Padding(Theme.S(20), Theme.S(14), Theme.S(20) + Theme.CardShadow, Theme.S(14) + Theme.CardShadow);
                low.HeadGap = Theme.S(10);
            }
            _cards.Add(_steps, CardGrid.WholeRow);
            BuildSteps();
            _cards.Add(_overlays);
            _look = new BoxLookSwitch(app, small: true);
            // The same name as the window's top and the tray (A8 of the 2026-12-21 sweep): "Ligar overlays".
            _load = new PillButton(T.Get("button.overlaysOn"), PillKind.Primary, Theme.Glyph.Play, (s, e) => _app.SetLoaded(!_app.Overlay.Loaded));
            BuildOverlays();
            _cards.Add(_lap);
            BuildLap();
            _cards.Add(_connection);
            BuildConnection();
            _cards.Add(_car, CardGrid.WholeRow);
            BuildCar();

            _newsCard.HeadGap = Theme.S(8);
            _newsCard.Add(_news);
            Content.Add(_newsCard);

            // A lap done while the game is in front: the list of files is read away from the window's thread.
            _onLaps = () =>
            {
                var asked = Interlocked.Increment(ref _lapsAsked);
                Task.Run(() => _app.Laps.List()).ContinueWith(t =>
                {
                    if (t.Status != TaskStatus.RanToCompletion || IsDisposed || !IsHandleCreated) return;
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            // Changed again since: the later list is on its way, and may even have come first.
                            if (asked == Volatile.Read(ref _lapsAsked)) ShowLap(t.Result);
                        }));
                    }
                    catch (InvalidOperationException)
                    {
                        // The window was closed or built again in between.
                    }
                });
            };
            _onNews = () =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(RefreshNews));
            };
            _onUpdates = () =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(RefreshUpdate));
            };
            _app.Laps.Changed += _onLaps;
            _app.News.Changed += _onNews;
            _app.Updates.Changed += _onUpdates;
            RefreshNews();
            RefreshUpdate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _app.Laps.Changed -= _onLaps;
                _app.News.Changed -= _onNews;
                _app.Updates.Changed -= _onUpdates;
            }
            base.Dispose(disposing);
        }

        /// <summary>The notice shows only while a newer version is out.</summary>
        private void RefreshUpdate()
        {
            var newer = _app.Updates.Newer;
            // A beta in its last days (2026-12-21) says so here, a newer version out or not.
            var term = _app.Updates.Term;
            var ending = term.Is == Core.BetaTerm.State.Ending;
            if (ending)
            {
                _update.Eyebrow = T.Get("beta.ending.eyebrow");
                var title = term.DaysLeft == 1 ? T.Get("beta.ending.title.one") : T.Format("beta.ending.title", term.DaysLeft);
                if (_update.Title != title) _update.Refresh(title, T.Get("beta.ending.description"));
            }
            else if (newer != null)
            {
                _update.Eyebrow = T.Get("update.eyebrow");
                var title = T.Format("update.title", newer);
                if (_update.Title != title)
                    _update.Refresh(title, T.Format(Edition.Collaborator ? "update.description.collab" : "update.description", Screens.UpdateStore.Current));
            }
            var show = newer != null || ending;
            if (_updateShown == show) return;
            _updateShown = show;
            Content.Show(_update, _updateShown);
            Sizing.Relayout(Content);
        }

        public override void Entered()
        {
            _look.Load();
            RefreshLap();
            RefreshNews();
            RefreshUpdate();
            if (!_app.IsPreview) _app.News.RefreshIfOld(TimeSpan.FromHours(1));
            Tick();
        }

        public override void Tick()
        {
            var f = _app.Live();
            RefreshOverlays();
            RefreshConnection(f);
            RefreshSteps(f);
            if (_app.Game.InFront && !_app.IsPreview) return;
            // What reads files waits for the game to be out of the way.
            FillLap();
            RefreshCar();
        }

        // ---- 01 First steps ----

        /// <summary>
        /// The first steps (item A10 of the UX pass, 2026-12-18; the agent's suggestion): three steps that tick themselves,
        /// shown until the three are done together or the player puts the card away (Core.Presets.FirstSteps).
        /// </summary>
        private readonly Card _steps = new Card(T.Get("home.steps.eyebrow")) { Highlight = true, PinLast = true, Gap = Theme.S(8) };
        private readonly StepTrack _track = new StepTrack(T.Get("home.steps.dataOut.short"), T.Get("home.steps.overlays.short"), T.Get("home.steps.edit.short"));
        /// <summary>How to do the step that is next.</summary>
        private readonly TextBlock _next = new TextBlock("", Theme.Body(9.25f), Theme.TextSoft);
        private readonly TextBlock _share = Parts.Number("", Theme.Accent, 15f);
        private readonly Flow _stepsLine = new Flow { Centred = true, Gap = Theme.S(28) };
        private bool _stepsShown = true;
        private string _stepsSaid = "";

        /// <summary>The pictures show the card only when asked (<c>--preview-window steps</c>): the player's own may be done long ago.</summary>
        internal static bool StepsInPictures { get; set; }

        private void BuildSteps()
        {
            // One line across the page, so the cards and the list under it keep their places.
            _steps.Add(_stepsLine);
            _stepsLine.Add(_track, Theme.S(300), 1f);
            _stepsLine.Add(_next, Theme.S(250), 1f);
            var progress = _stepsLine.Add(Parts.Lines(T.Get("home.steps.progress")), Track.WidthOf(T.Get("home.steps.progress").ToUpper(T.Culture), Theme.Eyebrow, Track.Normal) + 1, 0f);
            progress.Add(_share);
            _stepsLine.Add(new PillButton(T.Get("home.steps.dismiss"), PillKind.Ghost, null, (s, e) => DismissSteps()), 0);
        }

        /// <summary>
        /// The first steps' card (A10): each step read now, the card gone for good once the three are done together (the
        /// settings remember), and never drawn in --preview, so the site's pictures of the Home stay as they are.
        /// </summary>
        private void RefreshSteps(Frame f)
        {
            bool shown;
            if (_app.IsPreview)
            {
                shown = StepsInPictures;
                if (shown) SetSteps(true, false, false);
            }
            else
            {
                var steps = _app.Settings.FirstSteps ??= new FirstSteps();
                // The game's own Data Out: the made-up race of "Testar sem o jogo" is not it.
                var receiving = f.Fresh && !_app.Hub.DemoOn && _app.Hub.Error == null;
                // On, with a box to show: the overlays off, or a preset with no box, show nothing over the game.
                var overlaysOn = _app.Overlay.Loaded && _app.Setup.Boxes.Any(b => b.KindValue.HasValue);
                if (steps.Settle(receiving, overlaysOn)) _app.SaveSettings();
                shown = steps.Shown(receiving, overlaysOn);
                if (shown) SetSteps(receiving, overlaysOn, steps.editOpened);
            }
            if (_stepsShown == shown) return;
            _stepsShown = shown;
            _cards.Show(_steps, shown);
        }

        private void SetSteps(params bool[] done)
        {
            var names = new[] { T.Get("home.steps.dataOut"), T.Get("home.steps.overlays"), T.Get("home.steps.edit") };
            for (var i = 0; i < done.Length; i++) _track.Set(i, done[i]);
            // The state is also in the text the screen reader gets, not in the drawing alone.
            var said = string.Join(". ", names.Select((n, i) => done[i] ? T.Format("home.steps.done", n) : T.Format("home.steps.todo", i + 1, n)));
            if (_stepsSaid == said) return;
            _stepsSaid = said;
            _track.AccessibleName = said;
            var next = Array.IndexOf(done, false);
            _next.Text = next == 0 ? T.Get("home.steps.dataOut.help")
                : next == 1 ? T.Format("home.steps.overlays.help", T.Get("button.overlaysOn"))
                : next == 2 ? T.Format("home.steps.edit.help", T.Get("button.edit")) : "";
            _share.Text = Math.Floor(_track.Share * 100f).ToString("0", T.Culture) + "%";
        }

        /// <summary>"Entendi, esconder": the card goes for good.</summary>
        private void DismissSteps()
        {
            if ((_app.Settings.FirstSteps ??= new FirstSteps()).Dismiss()) _app.SaveSettings();
            RefreshSteps(_app.Live());
        }

        // ---- 02 Overlays ----

        /// <summary>The big numbers' height here: under the demo's 52, so the list below starts higher.</summary>
        private const float Big = 40f;

        private static readonly BoxKind[] Kinds = (BoxKind[])Enum.GetValues(typeof(BoxKind));

        private readonly Card _overlays = new Card(T.Get("home.overlays.eyebrow")) { PinLast = true, Gap = Theme.S(8) };
        private readonly BigNumber _count = new BigNumber(pixels: Big);
        private readonly DotCount _dots = new DotCount { Small = true };
        private readonly StatusPill _overlayState = new StatusPill();
        private readonly TextBlock _preset = new TextBlock("", Theme.BodySemibold(9.75f)) { SingleLine = true, TipWhenCut = true };
        private readonly BoxLookSwitch _look;
        private readonly PillButton _load;

        private void BuildOverlays()
        {
            var top = _overlays.Add(new Row { Gap = Theme.S(16) });
            top.Add(_count);
            // The preset's name and a dot for each box, lit for those in it, beside their number.
            var beside = new Stack { Gap = Theme.S(2) };
            top.Add(beside, fill: true);
            beside.Add(_preset);
            beside.Add(_dots);
            _overlays.AddCorner(_overlayState);
            _overlays.Add(_look);
            var row = _overlays.Add(new Row());
            row.Add(_load);
            row.Add(new PillButton(T.Get("home.adjust"), PillKind.Secondary, null, (s, e) => _app.Go("overlays")));
        }

        private void RefreshOverlays()
        {
            var kinds = new HashSet<BoxKind>(_app.Setup.Boxes.Where(b => b.KindValue.HasValue).Select(b => b.KindValue!.Value));
            var count = kinds.Count.ToString(CultureInfo.InvariantCulture);
            if (_count.Value != count)
            {
                _count.Value = count;
                _count.AccessibleName = T.Format("home.overlays.description", kinds.Count);
                _count.Parent?.PerformLayout();
            }
            _dots.Set(Array.ConvertAll(Kinds, kinds.Contains));
            var loaded = _app.Overlay.Loaded;
            _overlayState.Set(T.Get(_app.Overlay.Editing ? "home.overlays.edit" : loaded ? "home.overlays.on" : "home.overlays.off"), loaded || _app.Overlay.Editing ? Theme.Accent : Theme.Faint);
            var preset = T.Format("home.overlays.preset", _app.Setup.Name) + (_app.CurrentModified ? " · " + T.Get("presets.modified") : "");
            if (_preset.Text != preset) _preset.Text = preset;
            _load.Set(loaded ? T.Get("button.overlaysOff") : T.Get("button.overlaysOn"), loaded ? PillKind.Secondary : PillKind.Primary, loaded ? Theme.Glyph.Stop : Theme.Glyph.Play);
        }

        // ---- 03 Last lap ----

        private readonly Card _lap = new Card(T.Get("home.lap.eyebrow")) { PinLast = true, Gap = Theme.S(8) };
        private readonly BigNumber _time = new BigNumber(pixels: Big);
        private readonly TextBlock _where = new TextBlock("", Theme.Body(9.25f), Theme.TextSoft) { SingleLine = true, TipWhenCut = true };
        private readonly Flow _sectors = new Flow { Gap = Theme.S(14) };
        private readonly Sector[] _sector = new Sector[SectorState.Count];
        private readonly TextBlock _gap = Parts.Number("", points: 15f);
        private readonly Stack _gapLines = Parts.Lines(T.Get("home.lap.gap"));
        private readonly Flow _timeLine = new Flow { Centred = true, Gap = Theme.S(16) };
        private string? _lastLapFile;
        private List<LapInfo> _laps = new List<LapInfo>();
        private int _lapsAsked;
        /// <summary>The last lap's route name and sectors are still to be filled (they read files).</summary>
        private bool _lapStale;
        /// <summary>The lap whose sectors are shown, and the lap they were compared with ("" for none).</summary>
        private string _sectorsOf = "", _sectorsAgainst = "";

        /// <summary>A sector's name, its time and the time as a dotted bar, beside the longest one.</summary>
        private sealed class Sector
        {
            public readonly Stack Lines;
            private readonly TextBlock _name;
            private readonly TextBlock _time = new TextBlock("", Theme.BodySemibold(9.75f)) { SingleLine = true };
            private readonly DotProgress _bar = new DotProgress();
            private readonly string _label;

            public Sector(int number)
            {
                _label = "S" + number.ToString(CultureInfo.InvariantCulture);
                Lines = new Stack { Gap = Theme.S(3) };
                _name = Lines.Add(Parts.Label(_label));
                _name.SingleLine = true;
                Lines.Add(_time);
                Lines.Add(_bar);
            }

            public void Set(float seconds, float longest, bool best)
            {
                _name.Text = (best ? _label + " " + T.Get("home.lap.sector.best") : _label).ToUpper(T.Culture);
                _name.ForeColor = best ? Theme.Accent : Theme.Muted;
                _time.Text = seconds >= 60f ? LapTime(seconds) : seconds.ToString("0.000", T.Culture);
                _bar.Value = longest > 0f ? seconds / longest : 0f;
                _bar.Colour = best ? (Color?)null : Theme.TextSoft;
            }
        }

        private void BuildLap()
        {
            var analysis = new PillButton(T.Get("button.analysisShort"), PillKind.Secondary, Theme.Glyph.Chart, (s, e) => _app.OpenAnalysis(_lastLapFile)) { Small = true, AccessibleName = T.Get("button.analysisShort") };
            _lap.AddCorner(analysis);
            // "3D" alone in a card too narrow for the two words beside its name.
            _lap.SizeChanged += (s, e) => analysis.Set(_lap.Width < Theme.S(310) * Theme.TextScale ? "3D" : T.Get("button.analysisShort"), PillKind.Secondary, Theme.Glyph.Chart);
            _lap.Add(_timeLine);
            // The time, smaller when there is no room for it whole, and what it won or lost beside it.
            _timeLine.Add(_time, Theme.S(120), 1f);
            _gapLines.Add(_gap);
            _timeLine.Add(_gapLines, Track.WidthOf(T.Get("home.lap.gap").ToUpper(T.Culture), Theme.Eyebrow, Track.Normal) + 1, 0f);
            _lap.Add(_where);
            for (var i = 0; i < _sector.Length; i++)
            {
                _sector[i] = new Sector(i + 1);
                _sectors.Add(_sector[i].Lines, Theme.S(64));
            }
            _lap.Add(_sectors);
            _lap.Show(_sectors, false);
        }

        private void RefreshLap() => ShowLap(_app.Laps.List());

        private void ShowLap(List<LapInfo> laps)
        {
            _laps = laps;
            var last = _laps.FirstOrDefault();
            _lastLapFile = last?.file;
            _carStale = true;
            if (last == null)
            {
                _time.Value = "0:00.000";
                _time.Colour = Theme.Faint;
                _where.SingleLine = false;
                _where.Text = T.Get("home.lap.none") + ". " + T.Get("home.lap.noneDescription");
                _sectorsOf = _sectorsAgainst = "";
                ShowSectors(null, -1);
                _timeLine.Show(_gapLines, false);
                return;
            }
            _time.Value = LapTime((float)last.time);
            _time.Colour = Theme.Text;
            ShowGap(last, LapGlance.BestBefore(last, _laps));
            if (_sectorsOf != last.file)
            {
                _sectorsOf = _sectorsAgainst = "";
                ShowSectors(null, -1);
                _where.SingleLine = true;
                _where.Text = LapsPage.Describe(_app, last);
            }
            _lapStale = true;
        }

        /// <summary>What the last lap won or lost against the best one before it, on the same track with the same car.</summary>
        private void ShowGap(LapInfo last, LapInfo? before)
        {
            _timeLine.Show(_gapLines, before != null);
            if (before == null) return;
            var gap = Math.Round(last.time - before.time, 3);
            _gap.Text = (gap < 0 ? "−" : gap > 0 ? "+" : "") + Math.Abs(gap).ToString("0.000", T.Culture);
            // Faster and slower in the player's own colours for them.
            var colours = _app.Settings.BoxOptions;
            _gap.ForeColor = gap == 0 || colours == null ? Theme.Text
                : gap < 0 ? Theme.FromHex(colours.goodColour, Theme.Text) : Theme.FromHex(colours.badColour, Theme.Text);
        }

        /// <summary>The route's name, and the sectors, read once for each lap away from the window's thread.</summary>
        private void FillLap()
        {
            if (!_lapStale) return;
            _lapStale = false;
            var last = _laps.FirstOrDefault();
            if (last == null) return;
            _app.NameLaps(_laps);
            var track = LapLibrary.Tracks(_laps).Find(t => t.Laps.Contains(last));
            var parts = new[] { track == null ? "" : LapsPage.TrackName(track), LapsPage.CarOf(_app, last), LapsPage.When(last) };
            _where.Text = string.Join("  ·  ", parts.Where(p => p.Length > 0));
            var best = LapGlance.BestBefore(last, _laps);
            // The gap again: the laps of one track are told apart better by the routes named just above.
            ShowGap(last, best);
            var file = last.file;
            var before = best?.file;
            // The sectors' marks and the gap are against the same lap: it deleted, both are worked out again.
            if (_sectorsOf == file && _sectorsAgainst == (before ?? "")) return;
            (float[]? own, int best) Read()
            {
                var own = SectorsOf(file);
                return (own, LapGlance.BestSector(own, own == null || before == null ? null : SectorsOf(before)));
            }
            void Take((float[]? own, int best) read)
            {
                if (file != _lastLapFile) return;
                _sectorsOf = file;
                _sectorsAgainst = before ?? "";
                ShowSectors(read.own, read.best);
            }
            if (_app.IsPreview)
            {
                Take(Read());
                return;
            }
            Task.Run(Read).ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && !IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => Take(t.Result)));
            });
        }

        private float[]? SectorsOf(string file)
        {
            try
            {
                var text = _app.Laps.Read(file);
                return text == null ? null : LapGlance.Sectors(Json.Read<RecordedLap>(text));
            }
            catch (System.IO.IOException)
            {
                return null;
            }
        }

        private void ShowSectors(float[]? times, int best)
        {
            if (times != null)
                for (var i = 0; i < _sector.Length; i++) _sector[i].Set(times[i], times.Max(), i == best);
            if (_lap.Shown.Contains(_sectors) == (times != null)) return;
            _lap.Show(_sectors, times != null);
            Sizing.Relayout(_lap);
        }

        /// <summary>
        /// A lap time in the app's window: "1:23,456" in Portuguese, "1:23.456" in English (A7 of the 2026-12-21 sweep, the
        /// agent's suggestion: every decimal follows the language, lap times included), by the one rule every box uses.
        /// </summary>
        internal static string LapTime(float seconds) => Core.Delta.DeltaText.LapTime(seconds, T.Culture);

        // ---- 04 Data Out ----

        private readonly Card _connection = new Card(T.Get("home.connection.eyebrow")) { PinLast = true, Gap = Theme.S(8) };
        private readonly BigNumber _port = new BigNumber(pixels: Big);
        private readonly StatusPill _connectionState = new StatusPill();
        private readonly DotPulse _pulse = new DotPulse { Pixels = 40 };
        private int _portShown;
        private readonly TextBlock _rate = Parts.Number("", points: 15f);

        private void BuildConnection()
        {
            _connection.AddCorner(_connectionState);
            var top = _connection.Add(new Row { Gap = Theme.S(18) });
            top.Add(_port);
            top.Add(_pulse, fill: true);
            _connection.Add(new TextBlock(T.Get("home.connection.label"), Theme.Body(9.25f), Theme.TextSoft) { SingleLine = true, TipWhenCut = true });
            var foot = _connection.Add(new Row());
            var rate = foot.Add(Parts.Lines(T.Get("home.connection.rate")), fill: true);
            rate.Add(_rate);
            foot.Add(new PillButton(T.Get("home.connectionButton"), PillKind.Secondary, Theme.Glyph.Plug, (s, e) => _app.Go("connection")));
        }

        private void RefreshConnection(Frame f)
        {
            if (_portShown != _app.Settings.ListenPort)
            {
                _portShown = _app.Settings.ListenPort;
                _port.Value = _portShown.ToString(CultureInfo.InvariantCulture);
                _port.AccessibleName = T.Format("home.connection.title", _portShown);
                _port.Parent?.PerformLayout();
            }
            var busy = _app.Hub.Error != null;
            var live = f.Fresh && !busy;
            _connectionState.Set(T.Get(busy ? "status.busyShort" : live ? "home.connection.live" : "home.connection.idle"), busy ? Theme.Bad : live ? Theme.Accent : Theme.Faint);
            _pulse.Live = live;
            var rate = live ? f.PacketsPerSecond.ToString("0", T.Culture) : "0";
            if (_rate.Text != rate) _rate.Text = rate;
            _rate.ForeColor = live ? Theme.Text : Theme.Faint;
        }

        // ---- 05 The car recognized ----

        /// <summary>How often the garage is read again while the page shows (a tune downloaded, a car learned).</summary>
        private const int CarSeconds = 10;

        private readonly Card _car = new Card(T.Get("home.car"));
        private readonly ClassBadge _badge = new ClassBadge();
        private readonly TextBlock _carLabel = new TextBlock("", Theme.Eyebrow, Theme.Muted) { SingleLine = true };
        /// <summary>How the app knows the car, in the colour of how sure it is.</summary>
        private readonly TextBlock _carSource = new TextBlock("", Theme.Eyebrow, Theme.Faint) { SingleLine = true, TipWhenCut = true };
        private readonly ValueLine _carName = new ValueLine(Theme.BodySemibold(11.5f));
        private readonly Flow _carFlow = new Flow { Gap = Theme.S(22), Centred = true, LineGap = Theme.S(10) };
        private readonly Flow _carData = new Flow { Gap = Theme.S(16) };
        private readonly Stack _tune = CarPart("home.car.tune");
        private readonly ValueLine _tuneName = new ValueLine(Theme.BodySemibold(10.5f));
        private readonly Stack _tunes = CarPart("home.car.tunes");
        private readonly ValueLine _tuneCount = new ValueLine(Theme.Display(14f));
        private readonly Stack _best = CarPart("home.car.best");
        private readonly ValueLine _bestTime = new ValueLine(Theme.Display(14f));
        private bool _carShown = true;
        private bool _carStale = true;
        private bool _carBusy;
        private string _carKey = "";
        private DateTime _carAt = DateTime.MinValue;

        /// <summary>What the garage, the save and the site's data say of a car.</summary>
        private sealed class CarFacts
        {
            public CarInfo Info = new CarInfo();
            public int Tunes, Meta;
        }

        private static Stack CarPart(string label)
        {
            var part = Parts.Lines(T.Get(label));
            part.Gap = Theme.S(1);
            return part;
        }

        /// <summary>The width of a part's label, under which the part goes to another line.</summary>
        private static int LabelWidth(string label) => Track.WidthOf(T.Get(label).ToUpper(T.Culture), Theme.Eyebrow, Track.Normal) + 1;

        /// <summary>One line across the page: the car and what is known of it, each part a label over its value.</summary>
        private void BuildCar()
        {
            _car.Padding = new Padding(Theme.S(20), Theme.S(11), Theme.S(20) + Theme.CardShadow, Theme.S(11) + Theme.CardShadow);
            var name = new Row { Gap = Theme.S(12) };
            name.Add(_badge);
            var lines = new Stack { Gap = Theme.S(1) };
            name.Add(lines, fill: true);
            var label = lines.Add(new Row { Gap = Theme.S(8) });
            label.Add(_carLabel);
            label.Add(_carSource, fill: true);
            _car.WriteLabel(text =>
            {
                _carLabel.Text = text;
                label.PerformLayout();
            });
            lines.Add(_carName);
            _tune.Add(_tuneName);
            _tunes.Add(_tuneCount);
            _best.Add(_bestTime);
            _car.Add(_carFlow);
            _carFlow.Add(name, Theme.S(300), 1.2f);
            // Together, beside the name or under it.
            int tune = LabelWidth("home.car.tune"), tunes = LabelWidth("home.car.tunes"), best = LabelWidth("home.car.best");
            _carFlow.Add(_carData, tune + tunes + best + Theme.S(40), 2.1f);
            _carData.Add(_tune, tune, 1.8f);
            _carData.Add(_tunes, tunes, 0.2f);
            _carData.Add(_best, best, 1.2f);
            var buttons = new Row { Gap = Theme.S(8) };
#if OWNER
            if (_app.SheetMode != null) buttons.Add(new PillButton(T.Get("home.car.sheet"), PillKind.Ghost, null, (s, e) => _app.Go("sheet")));
#endif
            _carFlow.Add(buttons, 0);
            buttons.Add(new PillButton(T.Get("home.car.open"), PillKind.Secondary, Theme.Glyph.Car, (s, e) => _app.Go("car")));
        }

        /// <summary>
        /// The car driven last (or the last lap's, before the first drive of the day), with what the app knows of it; nothing
        /// is said of what it does not know. The save and the site's data are read away from the window's thread.
        /// </summary>
        private void RefreshCar()
        {
            if (_carBusy) return;
            var p = _app.IsPreview ? _app.Live().Packet : _app.Hub.LastCar();
            if (p != null && (p.CarOrdinal == 0 || (!_app.IsPreview && p.CarOrdinal == SyntheticDrive.DemoCar))) p = null;
            var last = _laps.FirstOrDefault();
            var ordinal = p?.CarOrdinal ?? last?.carOrdinal ?? 0;
            var key = ordinal + "|" + p?.CarClass + "|" + p?.CarPerformanceIndex + "|" + _app.Garage.LinksVersion;
            if (!_carStale && key == _carKey && (_app.IsPreview || (DateTime.UtcNow - _carAt).TotalSeconds < CarSeconds)) return;
            _carStale = false;
            _carKey = key;
            _carAt = DateTime.UtcNow;
            if (ordinal == 0)
            {
                ShowCar(false);
                return;
            }
            var catalog = _app.Catalog.Catalog;
            var link = _app.IsPreview ? null : _app.Garage.LinkOf(ordinal);
            CarFacts Read()
            {
                var facts = new CarFacts { Info = _app.IsPreview ? Overlay.OverlayManager.SampleCar(ordinal) : CarInfo.Build(ordinal, _app.Garage.View(), catalog) };
                var carId = link?.CarId ?? (_app.IsPreview ? catalog?.cars.FirstOrDefault(c => CarInfo.WithYear(c) == facts.Info.Name)?.id : null);
                if (carId == null || catalog == null) return facts;
                var tunes = catalog.TunesFor(carId);
                facts.Tunes = tunes.Count;
                facts.Meta = tunes.Count(t => t.tier == "meta" || t.tier == "meta-plus");
                return facts;
            }
            void Take(CarFacts facts) => FillCar(facts, p?.CarClass ?? last?.carClass, p, _app.IsPreview ? CarLinkSource.Screen : link?.Source);
            if (_app.IsPreview)
            {
                Take(Read());
                return;
            }
            _carBusy = true;
            Task.Run(Read).ContinueWith(t =>
            {
                _carBusy = false;
                if (t.Status == TaskStatus.RanToCompletion && !IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => Take(t.Result)));
            });
        }

        private void FillCar(CarFacts facts, int? cls, Packet? p, string? source)
        {
            var info = facts.Info;
            _badge.Set(cls.HasValue ? Packet.ClassName(cls.Value) : "", p?.CarPerformanceIndex);
            var number = T.Format("car.number", info.Ordinal);
            var detail = new List<string>();
            if (p != null) detail.Add(Packet.DrivetrainName(p.DrivetrainType));
            if (info.Name != null) detail.Add(number);
            _carName.Set(info.Name == null ? number : info.Confirmed ? info.Name : info.Name + " ?", string.Join("  ·  ", detail));
            _carData.Show(_tune, !string.IsNullOrEmpty(info.TuneName));
            _tuneName.Set(info.TuneName ?? "", string.Join("  ·  ", new[] { info.TuneCode ?? "", info.TuneCreator ?? "" }.Where(s => s.Length > 0)));
            _carData.Show(_tunes, facts.Tunes > 0);
            _tuneCount.Set(facts.Tunes.ToString(T.Culture), facts.Meta == 0 ? "" : facts.Meta == 1 ? T.Get("home.car.meta.one") : T.Format("home.car.meta", facts.Meta));
            // The made-up car of the pictures has no laps of its own: the last lap's car lends its best.
            var best = LapGlance.BestOf(_app.IsPreview ? _laps.FirstOrDefault()?.carOrdinal ?? 0 : info.Ordinal, _laps);
            _carData.Show(_best, best != null);
            _carFlow.Show(_carData, !string.IsNullOrEmpty(info.TuneName) || facts.Tunes > 0 || best != null);
            if (best != null)
            {
                var track = LapLibrary.Tracks(_laps).Find(t => t.Laps.Contains(best));
                _bestTime.Set(LapTime((float)best.time), track == null ? "" : LapsPage.TrackName(track));
            }
            _carSource.Text = "· " + T.Get("home.car.source." + (source ?? "none")).ToUpper(T.Culture);
            _carSource.ForeColor = source == null ? Theme.Faint : info.Confirmed ? Theme.Accent : Theme.Warn;
            ShowCar(true);
            Sizing.Relayout(_car);
            // A line filled in a card whose height did not change: the card keeps its bounds, so its inside is placed here.
            foreach (var inside in new Control[] { _carFlow, _carData, _tune, _tunes, _best }) inside.PerformLayout();
        }

        private void ShowCar(bool shown)
        {
            if (_carShown == shown) return;
            _carShown = shown;
            _cards.Show(_car, shown);
        }

        // ---- 06 News ----

        private void RefreshNews()
        {
            var feed = _app.News.Feed;
            var busy = _app.News.Busy;
            string state;
            if (feed == null) state = busy ? T.Get("news.loading") : T.Get("news.none");
            else if (!feed.sources.Any(s => s.items.Count > 0)) state = T.Get("news.empty");
            else
            {
                var built = feed.GeneratedAt;
                state = built.HasValue ? T.Format("news.built", built.Value.ToLocalTime().ToString("d MMM, HH:mm", T.Culture)) : "";
                if (busy) state += (state.Length > 0 ? "  ·  " : "") + T.Get("news.refreshing");
            }
            // One text under the title: what the list is, then how fresh it is.
            var description = T.Get("news.description") + (state.Length > 0 ? " " + state : "");
            if (_newsCard.Description != description) _newsCard.Refresh(description: description);
            _news.Show(feed);
            Sizing.Relayout(Content);
        }

        /// <summary>Every long list of the updates opened, as clicks on "show all" do (used by --preview).</summary>
        internal void OpenAllNews()
        {
            foreach (var id in _news.LongLists) _news.Toggle(id);
        }

        /// <summary>The heights that must agree once a list opened: page, its scroll range, the card and the list.</summary>
        internal string NewsHeights() =>
            "content " + Content.Height + ", scroll range " + AutoScrollMinSize.Height + ", card " + _newsCard.Height + " (needs " + _newsCard.HeightFor(_newsCard.Width) +
            "), list " + _news.Height + " (needs " + _news.HeightFor(_news.Width) + ")";
    }
}
