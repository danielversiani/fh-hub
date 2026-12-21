using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The Car tab's "Carro reconhecido" card (2026-12-11): the number of the car driven last, the site's
    /// car the app linked to it, and where that link came from, with the player's corrections: choose
    /// another car, forget the link, or see every link learned on this PC. The game sends only a number,
    /// and a wrong guess showed another car's name in the Car box (the owner's 918 as a Schuppan).
    /// </summary>
    internal sealed class CarRecognition
    {
        /// <summary>How often the card looks at the car driven and its link (the tab ticks ten times a second).</summary>
        private const int RefreshMs = 500;

        private readonly MainForm _app;
        private readonly Card _card;
        private readonly TextBlock _car = new TextBlock("", Theme.BodySemibold(11f), Theme.Text);
        private readonly Row _sourceRow = new Row { Gap = Theme.S(6) };
        private readonly TextBlock _source = new TextBlock("", Theme.BodySemibold(9.25f), Theme.Muted) { SingleLine = true };
        private readonly TextBlock _hint = new TextBlock("", Theme.Body(9.25f), Theme.Muted);
        private readonly Row _suggestRow = new Row { Gap = Theme.S(6) };
        private readonly TextBlock _suggest = new TextBlock("", Theme.Body(9.25f), Theme.Warn);
        private readonly PillButton _useSuggestion;
        private Screens.CarLinkSuggestion? _suggestion;
        private readonly PillButton _change;
        private readonly PillButton _forget;
        private int? _ordinal;
        private CarLink? _link;
        private string _shown = "";
        private DateTime _checkedAt = DateTime.MinValue;

        public CarRecognition(MainForm app, Stack into)
        {
            _app = app;
            _card = into.Add(new Card(T.Get("carlink.eyebrow"), T.Get("carlink.title"), T.Get("carlink.description")));
            _card.Add(_car);
            _card.Add(_sourceRow);
            _sourceRow.Add(_source);
            _sourceRow.Add(new HelpIcon(T.Get("carlink.source.help")));
            _card.Add(_hint);
            // A car picked on a car list that the rules kept from replacing a link (2026-12-12): one click settles it.
            _card.Add(_suggest);
            _card.Add(_suggestRow);
            _useSuggestion = _suggestRow.Add(new PillButton(T.Get("carlink.pick.use"), PillKind.Primary, Theme.Glyph.Car, (s, e) => UseSuggestion()));
            var buttons = _card.Add(new Row { Gap = Theme.S(6) });
            _change = buttons.Add(new PillButton(T.Get("carlink.change"), PillKind.Secondary, Theme.Glyph.Car, (s, e) => Change()));
            buttons.Add(new HelpIcon(T.Get("carlink.change.help")));
            _forget = buttons.Add(new PillButton(T.Get("carlink.forget"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => Forget()));
            buttons.Add(new HelpIcon(T.Get("carlink.forget.help")));
            buttons.Add(new PillButton(T.Get("carlink.list"), PillKind.Secondary, Theme.Glyph.List, (s, e) => Learned()));
            buttons.Add(new HelpIcon(T.Get("carlink.list.help")));
            Refresh(force: true);
        }

        /// <summary>The tab came to the front: the numbers are guessed from the save now (and an old file cleaned up, once).</summary>
        public void Entered()
        {
            var catalog = _app.Catalog.Catalog;
            if (!_app.IsPreview && catalog != null)
            {
                _app.Garage.View();
                _app.Garage.LearnFromSave(catalog);
            }
            Refresh(force: true);
        }

        public void Tick()
        {
            if ((DateTime.UtcNow - _checkedAt).TotalMilliseconds >= RefreshMs) Refresh(force: false);
        }

        /// <summary>The source in plain words.</summary>
        public static string SourceText(string source) => T.Get("carlink.source." + source);

        private void Refresh(bool force)
        {
            _checkedAt = DateTime.UtcNow;
            int? ordinal;
            CarLink? link;
            if (_app.IsPreview)
            {
                // --preview: the made-up car of the examples, confirmed like the Car box above shows it.
                ordinal = _app.Live().Packet?.CarOrdinal;
                link = ordinal == null ? null : new CarLink(ordinal.Value, SampleCar, CarLinkSource.Screen);
            }
            else
            {
                var p = _app.Hub.LastCar();
                // The made-up car of "Test without the game" is never linked.
                ordinal = p == null || p.CarOrdinal == 0 || p.CarOrdinal == SyntheticDrive.DemoCar ? (int?)null : p.CarOrdinal;
                link = ordinal == null ? null : _app.Garage.LinkOf(ordinal.Value);
            }
            var suggestion = _app.IsPreview ? null : _app.Garage.Suggestion;
            if (suggestion != null && (suggestion.Ordinal != ordinal || suggestion.CarId == link?.CarId)) suggestion = null;
            var key = ordinal + "|" + link?.CarId + "|" + link?.Source + "|" + suggestion?.CarId + "|" + suggestion?.CarOn;
            if (!force && key == _shown) return;
            _shown = key;
            _ordinal = ordinal;
            _link = link;
            _suggestion = suggestion;

            if (ordinal == null)
            {
                _car.ForeColor = Theme.Muted;
                _car.Text = T.Get("carlink.noCar");
            }
            else
            {
                _car.ForeColor = Theme.Text;
                _car.Text = T.Format("car.number", ordinal.Value) + "  ·  " + (link == null ? T.Get("carlink.notLinked") : NameOf(link.CarId));
            }
            if (link != null)
            {
                _source.ForeColor = link.Confirmed ? Theme.Accent : Theme.Warn;
                _source.Text = (link.Confirmed ? "✓ " : "? ") + SourceText(link.Source);
            }
            _hint.Text = ordinal != null && link == null ? T.Get("carlink.source.none") : "";
            _suggest.Text = suggestion == null ? ""
                : suggestion.CarOn.HasValue ? T.Format("carlink.suggest.elsewhere", NameOf(suggestion.CarId), suggestion.Ordinal, suggestion.CarOn.Value)
                : T.Format("carlink.suggest.number", NameOf(suggestion.CarId), suggestion.Ordinal);
            _card.Show(_sourceRow, link != null);
            _card.Show(_hint, _hint.Text.Length > 0);
            _card.Show(_suggest, suggestion != null);
            _card.Show(_suggestRow, suggestion != null);
            _change.Enabled = ordinal != null;
            _forget.Enabled = link != null;
            _sourceRow.PerformLayout();
            _card.Refresh();
        }

        private const string SampleCar = "sample";

        /// <summary>The site's name of a car, with the year; its id when the site's data is not here.</summary>
        private string NameOf(string carId)
        {
            if (carId == SampleCar) return "1987 FIAT Panda";
            var car = _app.Catalog.Catalog?.cars.FirstOrDefault(c => c.id == carId);
            return car != null ? CarInfo.WithYear(car) : carId;
        }

        private void Change()
        {
            if (_ordinal == null || _app.IsPreview) return;
            var catalog = _app.Catalog.Catalog;
            if (catalog == null)
            {
                Dialogs.Tell(_app, T.Get("carlink.pick.title"), T.Get("notes.noCatalog"));
                return;
            }
            var car = CarLinkDialogs.PickCar(_app, catalog, _ordinal.Value, _link?.CarId, _link?.Source);
            if (car == null) return;
            // A car has one number: one linked elsewhere moves here. Said first, so a mis-click in the long
            // list does not undo a link quietly.
            var elsewhere = _app.Garage.Links().Where(l => l.CarId == car.id && l.Ordinal != _ordinal.Value).Select(l => l.Ordinal).ToList();
            if (elsewhere.Count > 0)
            {
                var numbers = string.Join(", ", elsewhere.Select(o => o.ToString(T.Culture)));
                if (!Dialogs.Confirm(_app, T.Get("carlink.move.title"), T.Format("carlink.move.question", CarInfo.WithYear(car), numbers, _ordinal.Value),
                                     T.Get("carlink.pick.use"))) return;
            }
            _app.Garage.Choose(_ordinal.Value, car.id);
            Refresh(force: true);
        }

        /// <summary>The player takes the car picked on the car list for this number, as if chosen in Trocar carro.</summary>
        private void UseSuggestion()
        {
            var suggestion = _suggestion;
            if (suggestion == null || _app.IsPreview) return;
            var car = _app.Catalog.Catalog?.cars.FirstOrDefault(c => c.id == suggestion.CarId);
            if (car == null) return;
            var elsewhere = _app.Garage.Links().Where(l => l.CarId == car.id && l.Ordinal != suggestion.Ordinal).Select(l => l.Ordinal).ToList();
            if (elsewhere.Count > 0)
            {
                var numbers = string.Join(", ", elsewhere.Select(o => o.ToString(T.Culture)));
                if (!Dialogs.Confirm(_app, T.Get("carlink.move.title"), T.Format("carlink.move.question", CarInfo.WithYear(car), numbers, suggestion.Ordinal),
                                     T.Get("carlink.pick.use"))) return;
            }
            _app.Garage.Choose(suggestion.Ordinal, car.id);
            Refresh(force: true);
        }

        private void Forget()
        {
            if (_ordinal == null || _link == null || _app.IsPreview) return;
            if (!Dialogs.Confirm(_app, T.Get("carlink.forget.title"), T.Format("carlink.forget.question", _ordinal.Value, NameOf(_link.CarId)), T.Get("carlink.forget"), danger: true)) return;
            _app.Garage.Forget(_ordinal.Value);
            Refresh(force: true);
        }

        private void Learned()
        {
            if (_app.IsPreview) return;
            CarLinkDialogs.Learned(_app);
            Refresh(force: true);
        }
    }

    /// <summary>The windows of the "Carro reconhecido" card: a car to choose, and every link learned.</summary>
    internal static class CarLinkDialogs
    {
        /// <summary>
        /// The player picks the car of a number from the site's cars (the Notes page's list, with a search);
        /// null when cancelled. The car linked now can be picked too while it is not his own choice: that
        /// confirms a guess ("Confirmar este carro").
        /// </summary>
        public static CatalogCar? PickCar(IWin32Window owner, TuneCatalog catalog, int ordinal, string? current, string? currentSource)
        {
            using (var form = Dialogs.Frame(T.Get("carlink.pick.title"), out var stack))
            {
                form.ClientSize = new Size(Theme.S(480), form.ClientSize.Height);
                stack.Add(new TextBlock(T.Format("carlink.pick.question", ordinal), Theme.Body(9.75f), Theme.Text));
                var search = stack.Add(new Field());
                search.Cue = T.Get("notes.search");
                var list = stack.Add(new FlatList());
                list.Height = Theme.S(340);
                list.Format += (s, e) => e.Value = CarInfo.WithYear((CatalogCar)e.ListItem);
                var all = catalog.cars.OrderBy(CarInfo.WithYear, StringComparer.CurrentCultureIgnoreCase).ToList();
                void Fill()
                {
                    var words = ScreenParser.Normalize(search.Box.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    var shown = all.Where(c => words.All(w => ScreenParser.Normalize(CarInfo.WithYear(c)).Contains(w))).Cast<object>().ToArray();
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.Items.AddRange(shown);
                    var index = Array.FindIndex(shown, o => ((CatalogCar)o).id == current);
                    if (index >= 0)
                    {
                        list.SelectedIndex = index;
                        list.TopIndex = Math.Max(0, index - 3);
                    }
                    list.EndUpdate();
                }
                Fill();
                var use = Dialogs.Buttons(stack, form, T.Get("carlink.pick.use"), PillKind.Primary);
                var label = "";
                void Allow()
                {
                    var same = list.SelectedItem is CatalogCar c && c.id == current;
                    use.Enabled = list.SelectedItem is CatalogCar && (!same || currentSource != CarLinkSource.Manual);
                    var text = T.Get(same ? "carlink.pick.confirm" : "carlink.pick.use");
                    if (text == label) return;
                    label = text;
                    use.Set(text);
                }
                Allow();
                search.Box.TextChanged += (s, e) =>
                {
                    Fill();
                    Allow();
                };
                list.SelectedIndexChanged += (s, e) => Allow();
                list.DoubleClick += (s, e) =>
                {
                    if (use.Enabled) form.DialogResult = DialogResult.OK;
                };
                search.Box.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Down && list.Items.Count > 0)
                    {
                        list.Focus();
                        if (list.SelectedIndex < 0) list.SelectedIndex = 0;
                        e.Handled = true;
                    }
                    if (e.KeyCode == Keys.Enter && use.Enabled) form.DialogResult = DialogResult.OK;
                };
                form.Shown += (s, e) => search.Box.Focus();
                Dialogs.Fit(form, stack);
                return form.ShowDialog(owner) == DialogResult.OK ? list.SelectedItem as CatalogCar : null;
            }
        }

        /// <summary>Every number linked on this PC, with its car and source; the one picked can be forgotten.</summary>
        public static void Learned(MainForm app)
        {
            using (var form = Dialogs.Frame(T.Get("carlink.list"), out var stack))
            {
                form.ClientSize = new Size(Theme.S(520), form.ClientSize.Height);
                stack.Add(new TextBlock(T.Get("carlink.learned.description"), Theme.Body(9.75f), Theme.Muted));
                var list = stack.Add(new FlatList());
                list.Height = Theme.S(360);
                list.ItemHeight = Theme.S(44);
                list.Detail = item => item is LinkItem l ? l.Detail : null;
                var empty = stack.Add(new TextBlock(T.Get("carlink.learned.empty"), Theme.Body(9.75f), Theme.Muted));
                var row = stack.Add(new Row { Gap = Theme.S(6) });
                var forget = row.Add(new PillButton(T.Get("carlink.forget"), PillKind.Danger, Theme.Glyph.Delete));
                forget.Click += (s, e) =>
                {
                    if (!(list.SelectedItem is LinkItem item)) return;
                    if (!Dialogs.Confirm(form, T.Get("carlink.forget.title"), T.Format("carlink.forget.question", item.Link.Ordinal, item.Name), T.Get("carlink.forget"), danger: true)) return;
                    app.Garage.Forget(item.Link.Ordinal);
                    Fill(list.SelectedIndex);
                };
                row.Add(new HelpIcon(T.Get("carlink.forget.help")));
                row.Spring();
                row.Add(new PillButton(T.Get("ok"), PillKind.Primary, null, (s, e) => form.DialogResult = DialogResult.OK));
                list.SelectedIndexChanged += (s, e) => forget.Enabled = list.SelectedItem is LinkItem;

                void Fill(int keep)
                {
                    var names = (app.Catalog.Catalog?.cars ?? new List<CatalogCar>())
                        .GroupBy(c => c.id)
                        .ToDictionary(g => g.Key, g => CarInfo.WithYear(g.First()));
                    var items = app.Garage.Links()
                        .Select(l => new LinkItem(l, names.TryGetValue(l.CarId, out var name) ? name : l.CarId))
                        .Cast<object>()
                        .ToArray();
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.Items.AddRange(items);
                    if (items.Length > 0) list.SelectedIndex = Math.Max(0, Math.Min(keep, items.Length - 1));
                    list.EndUpdate();
                    stack.Show(list, items.Length > 0);
                    stack.Show(empty, items.Length == 0);
                    forget.Enabled = list.SelectedItem is LinkItem;
                    Dialogs.Fit(form, stack);
                }
                Fill(0);
                form.ShowDialog(app);
            }
        }

        private sealed class LinkItem
        {
            public LinkItem(CarLink link, string name)
            {
                Link = link;
                Name = name;
                Detail = (link.Confirmed ? "✓ " : "? ") + CarRecognition.SourceText(link.Source);
            }

            public CarLink Link { get; }

            public string Name { get; }

            public string Detail { get; }

            public override string ToString() => T.Format("carlink.learned.item", Link.Ordinal, Name);
        }
    }
}
