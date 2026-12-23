using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Training;
using ForzaPaddock.Core.Telemetry;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Treino › Recordes (ADR-0036, item 8): the lap records the player broke, newest first, only from the player's own
    /// laps on this PC. The last 10, or all of them; filters by kind, route and car; a click on a recorded lap opens it
    /// in the 3D analysis. Called "Recordes de volta" so it is not taken for the G-force records.
    /// </summary>
    internal sealed class RecordsPage : Page
    {
        private const int FewRows = 10;

        private readonly MainForm _app;
        private readonly RecordsStore _store;
        private readonly TextBlock _state = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Segmented _kind;
        private readonly ChoiceRow _route;
        private readonly ChoiceRow _car;
        private readonly RecordList _list;
        private readonly TextBlock _count = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly PillButton _all;
        private List<RecordRow> _rows = new List<RecordRow>();
        private Dictionary<int, RecordRoute> _routes = new Dictionary<int, RecordRoute>();
        private bool _showAll;
        private int _seen = -1;
        private int _seenCars = -1;

        public RecordsPage(MainForm app, RecordsStore store) : base(T.Get("page.training.records"))
        {
            _app = app;
            _store = store;
            var card = Content.Add(new Card(T.Get("training.eyebrow"), T.Get("training.records.title"), T.Get("training.records.description")));
            card.Add(_state);
            var filters = card.Add(new Row { Gap = Theme.S(10), Wrap = true });
            _kind = filters.Add(new Segmented(new[]
            {
                ("", T.Get("training.records.kind.all")),
                ("car", T.Get("training.records.kind.car")),
                ("class", T.Get("training.records.kind.class")),
                ("any", T.Get("training.records.kind.any")),
            }));
            _kind.SetQuietly("");
            _kind.AccessibleName = T.Get("training.records.kind");
            _kind.ValueChanged += (s, e) => ShowList();
            _route = card.Add(new ChoiceRow(T.Get("training.records.route"), new[] { ("", T.Get("training.records.allRoutes")) }));
            _route.SetQuietly("");
            _route.ValueChanged += (s, e) => ShowList();
            _car = card.Add(new ChoiceRow(T.Get("training.records.car"), new[] { ("", T.Get("training.records.allCars")) }));
            _car.SetQuietly("");
            _car.ValueChanged += (s, e) => ShowList();
            _list = card.Add(new RecordList());
            _list.Open += row =>
            {
                if (row.file.Length > 0 && File.Exists(Path.Combine(_app.Laps.Folder, row.file))) _app.OpenAnalysis(row.file);
            };
            var end = card.Add(new Row { Gap = Theme.S(10) });
            _all = end.Add(new PillButton(T.Get("training.records.showAll"), PillKind.Secondary, Theme.Glyph.List, (s, e) =>
            {
                _showAll = !_showAll;
                ShowList();
            }));
            end.Add(_count, fill: true);

            var rules = Content.Add(new Card(T.Get("training.records.rules.eyebrow"), T.Get("training.records.rules.title")));
            for (var i = 1; i <= 7; i++)
                rules.Add(Parts.Step(i, T.Get("training.records.rules." + i)));
        }

        public override void Entered()
        {
            _seen = -1;
            Tick();
        }

        public override void Tick()
        {
            var version = _store.Version;
            // Car names learned meanwhile (the tunes screen) show up too.
            var cars = _app.Garage.LinksVersion;
            if (version == _seen && cars == _seenCars) return;
            _seen = version;
            _seenCars = cars;
            ShowState();
            _rows = _store.Rows();
            _routes = _store.Routes();
            ShowFilters();
            ShowList();
        }

        private void ShowState()
        {
            string text;
            switch (_store.State)
            {
                case RecordsStore.Stage.Building:
                    text = T.Format("training.records.building", _store.Done, _store.Total);
                    if (_app.Game.InFront) text += " " + T.Get("training.records.paused");
                    break;
                case RecordsStore.Stage.Newer:
                    text = T.Get("training.records.newer");
                    break;
                case RecordsStore.Stage.Loading:
                    text = T.Get("training.records.loading");
                    break;
                default:
                    text = _store.SetAside.Length > 0 ? T.Format("training.records.setAside", _store.SetAside) : "";
                    break;
            }
            // The list is not being saved: said whatever the stage.
            var held = _store.Held;
            if (held != RecordsStore.Hold.None)
            {
                var note = T.Format(held == RecordsStore.Hold.LapsUnread ? "training.records.lapsUnread" : "training.records.fileKept", _store.HoldDetail);
                text = text.Length > 0 ? text + " " + note : note;
            }
            if (_state.Text != text)
            {
                _state.Text = text;
                _state.ForeColor = _store.State == RecordsStore.Stage.Newer || held != RecordsStore.Hold.None ? Theme.Bad : Theme.Muted;
            }
        }

        private void ShowFilters()
        {
            var routes = _rows.Select(r => r.route).Distinct().Select(id => (id.ToString(CultureInfo.InvariantCulture), RouteName(id)))
                .OrderBy(r => r.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
            routes.Insert(0, ("", T.Get("training.records.allRoutes")));
            _route.SetOptions(routes);
            if (routes.All(r => r.Item1 != _route.Value)) _route.SetQuietly("");
            var cars = _rows.Select(r => r.car).Distinct().Select(c => (c.ToString(CultureInfo.InvariantCulture), CarName(c)))
                .OrderBy(c => c.Item2, StringComparer.CurrentCultureIgnoreCase).ToList();
            cars.Insert(0, ("", T.Get("training.records.allCars")));
            _car.SetOptions(cars);
            if (cars.All(c => c.Item1 != _car.Value)) _car.SetQuietly("");
        }

        private void ShowList()
        {
            var kind = RecordKinds.Parse(_kind.Value);
            var shown = _rows.Where(r =>
                (kind == null || r.Shown(kind) != null) &&
                (_route.Value.Length == 0 || r.route.ToString(CultureInfo.InvariantCulture) == _route.Value) &&
                (_car.Value.Length == 0 || r.car.ToString(CultureInfo.InvariantCulture) == _car.Value)).ToList();
            var total = shown.Count;
            if (!_showAll) shown = shown.Take(FewRows).ToList();
            _list.Show(shown.Select(r => Describe(r, kind)).ToList());
            _count.Text = total == 0 ? "" : T.Format("training.records.count", shown.Count, total);
            _all.Text = T.Get(_showAll ? "training.records.showFew" : "training.records.showAll");
            _all.Visible = total > FewRows;
            _all.Invalidate();
            Sizing.Relayout(_list);
            if (_rows.Count == 0 && _store.State == RecordsStore.Stage.Ready) _count.Text = T.Get("training.records.none");
        }

        private RecordList.Item Describe(RecordRow row, RecordKind? kind)
        {
            var fall = row.Shown(kind) ?? row.kinds![0];
            var gain = fall.previous - row.time;
            var kinds = (row.kinds ?? new List<RecordFall>()).Where(k => kind == null || k.kind == RecordKinds.Name(kind.Value))
                .Select(k => T.Get("training.records.kind." + k.kind)).ToList();
            var details = new List<string> { RouteName(row.route), CarName(row.car) + " " + Packet.ClassName(row.carClass) };
            var when = LapsPage.When(new LapInfo { recordedAt = row.at });
            if (when.Length > 0) details.Add(when);
            var condition = TrackText.Of(TrackState.Of(row.season, row.weather, row.surface));
            if (condition.Length > 0) details.Insert(1, condition);
            if (!string.IsNullOrEmpty(row.tune)) details.Insert(condition.Length > 0 ? 3 : 2, row.tune + (row.tuneGuess ? "?" : ""));
            if (row.laps > 1) details.Add(T.Format("training.records.laps", row.laps));
            if (row.unknownRewind) details.Add(T.Get("training.records.old"));
            _list.Better = Theme.FromHex(_app.Settings.BoxOptions?.goodColour ?? "", Theme.Text);
            return new RecordList.Item
            {
                Row = row,
                Gain = "−" + gain.ToString("0.000", T.Culture) + " s",
                Times = HomePage.LapTime(row.time) + "   " + T.Format("training.records.before", HomePage.LapTime(fall.previous) + (fall.unsure ? " !" : "")),
                Kinds = string.Join(" · ", kinds),
                Details = string.Join("  ·  ", details),
                Opens = row.file.Length > 0,
            };
        }

        private string CarName(int ordinal)
        {
            var name = _app.CarName(ordinal);
            return name.Length > 0 ? name : T.Format("car.number", ordinal);
        }

        /// <summary>
        /// The player's name for the track, else the game's route found by its shape, else "Circuito"/"Ponto a ponto";
        /// then the length, and "Rota própria" when no route of the game has its shape (EventLab).
        /// </summary>
        private string RouteName(int id)
        {
            if (!_routes.TryGetValue(id, out var route) || route.line == null || route.line.Count == 0) return "?";
            var start = route.line[0];
            var probe = new LapInfo { isLap = route.isLap, startX = start[1], startZ = start[2], distance = route.distance };
            var own = TrackName.For(probe, _app.Settings.TrackNames ?? new List<TrackName>())?.name;
            string? game = null;
            if (route.game.Length > 0 && _app.Routes.Matcher.Routes.TryGetValue(route.game, out var shape)) game = shape.name;
            var name = !string.IsNullOrEmpty(own) ? own! : game ?? T.Get(route.isLap ? "laps.circuit" : "laps.sprint");
            if (route.metres > 0) name += " · " + (route.metres / 1000).ToString("0.#", T.Culture) + " km";
            if (game == null && route.game.Length == 0 && route.named.Length > 0) name += " · " + T.Get("training.records.ownRoute");
            return name;
        }
    }

    /// <summary>
    /// The records as rows drawn by hand (a control per row would not cope with hundreds): the gain, the new and the old
    /// time, the kinds, then the route, the car, when and the notes. Only the rows in view are drawn.
    /// </summary>
    internal sealed class RecordList : Control, IMeasure
    {
        public sealed class Item
        {
            public RecordRow Row = new RecordRow();
            public string Gain = "";
            public string Times = "";
            public string Kinds = "";
            public string Details = "";
            public bool Opens;
        }

        private List<Item> _items = new List<Item>();
        private int _hover = -1;

        public RecordList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            // No keys of its own yet: Tab does not stop where it could do nothing (the laps open from LABS too).
            SetStyle(ControlStyles.Selectable, false);
        }

        /// <summary>The time gained, in the player's own colour for better.</summary>
        public Color Better { get; set; } = Theme.Text;

        /// <summary>A row with a recorded lap was clicked.</summary>
        public event Action<RecordRow>? Open;

        private static int RowHeight => Theme.S(54);

        public void Show(List<Item> items)
        {
            _items = items;
            _hover = -1;
            Invalidate();
        }

        public int HeightFor(int width) => Math.Max(1, _items.Count) * RowHeight;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var i = e.Y / RowHeight;
            var hover = i >= 0 && i < _items.Count ? i : -1;
            if (hover == _hover) return;
            _hover = hover;
            Cursor = hover >= 0 && _items[hover].Opens ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var i = e.Y / RowHeight;
            if (i >= 0 && i < _items.Count && _items[i].Opens) Open?.Invoke(_items[i].Row);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            CardGround.Paint(g, this, e.ClipRectangle);
            if (_items.Count == 0) return;
            var first = Math.Max(0, e.ClipRectangle.Top / RowHeight);
            var last = Math.Min(_items.Count - 1, e.ClipRectangle.Bottom / RowHeight);
            var gainWidth = Theme.S(96);
            for (var i = first; i <= last; i++)
            {
                var item = _items[i];
                var r = new Rectangle(0, i * RowHeight, Width, RowHeight);
                if (i == _hover && item.Opens)
                    using (var b = new SolidBrush(Theme.Raised)) g.FillRectangle(b, r);
                if (i > 0)
                    using (var b = new SolidBrush(Theme.Border)) g.FillRectangle(b, r.Left, r.Top, r.Width, Math.Max(1, Theme.S(1)));
                var top = new Rectangle(r.Left + Theme.S(8), r.Top + Theme.S(6), gainWidth, r.Height / 2);
                TextRenderer.DrawText(g, item.Gain, Theme.Display(13f), top, Better, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                var times = new Rectangle(top.Right + Theme.S(8), top.Top, Width - top.Right - Theme.S(16), top.Height);
                TextRenderer.DrawText(g, item.Times, Theme.BodySemibold(9.5f), times, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, item.Kinds, Theme.BodySemibold(8.5f), times, Theme.AccentText, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
                var below = new Rectangle(r.Left + Theme.S(8), top.Bottom, Width - Theme.S(16), r.Bottom - top.Bottom - Theme.S(4));
                TextRenderer.DrawText(g, item.Details, Theme.Body(8.5f), below, Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
