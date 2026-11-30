using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.App.Screens;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Notes: the player's notes on each car and on each tune of it (ADR-0025, item 3: only on this
    /// PC). The "car, tune and notes" box shows them over the game. Every change is saved at once.
    /// </summary>
    internal sealed class NotesPage : Page
    {
        private readonly MainForm _app;
        private readonly Field _search = new Field();
        private readonly FlatList _cars = new FlatList();
        private readonly Card _detail = new Card(T.Get("notes.detail.eyebrow"));
        private readonly TextBlock _carLabel = new TextBlock(T.Get("notes.car"), Theme.BodySemibold(9.25f), Theme.Muted);
        private readonly Field _carNote = new Field(lines: 6);
        private readonly TextBlock _tuneLabel = new TextBlock(T.Get("notes.tune"), Theme.BodySemibold(9.25f), Theme.Muted);
        private readonly FlatList _tunes = new FlatList();
        private readonly Field _tuneNote = new Field(lines: 4);
        private readonly TextBlock _status = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private List<CatalogCar> _all = new List<CatalogCar>();
        private HashSet<string> _noted = new HashSet<string>();
        private CatalogCar? _car;
        private List<SavedTune> _carTunes = new List<SavedTune>();
        private SavedTune? _shownTune;
        private bool _loading;

        public NotesPage(MainForm app) : base(T.Get("page.notes"))
        {
            _app = app;
            var columns = Content.Add(new Columns { StackBelow = Theme.S(760) });

            var list = columns.Add(new Card(T.Get("notes.list.eyebrow"), T.Get("notes.list.title")));
            _search.Cue = T.Get("notes.search");
            _search.Box.TextChanged += (s, e) => FillCars();
            list.Add(_search);
            _cars.Height = Theme.S(430);
            _cars.Marked = item => item is CatalogCar c && _noted.Contains(c.id);
            _cars.Format += (s, e) => e.Value = ((CatalogCar)e.ListItem).name;
            _cars.SelectedIndexChanged += (s, e) => Choose(_cars.SelectedItem as CatalogCar);
            list.Add(_cars);
            var onScreen = list.Add(new Row());
            onScreen.Add(new PillButton(T.Get("notes.onScreen"), PillKind.Secondary, Theme.Glyph.Car, (s, e) => ChooseOnScreen()));

            columns.Add(_detail);
            _detail.Title = T.Get("notes.pick");
            _detail.Description = T.Get("notes.pickDescription");
            _detail.Add(_carLabel);
            _carNote.Box.Leave += (s, e) => Save();
            _detail.Add(_carNote);
            _detail.Add(_tuneLabel);
            _tunes.Height = Theme.S(106);
            _tunes.Detail = item => item is TuneItem t ? t.Detail : null;
            _tunes.ItemHeight = Theme.S(44);
            _tunes.SelectedIndexChanged += (s, e) => ShowTuneNote();
            _detail.Add(_tunes);
            _tuneNote.Box.Leave += (s, e) => Save();
            _detail.Add(_tuneNote);
            _detail.Add(_status);
            // Nothing to write on until a car is chosen.
            foreach (var c in new System.Windows.Forms.Control[] { _carLabel, _carNote, _tuneLabel, _tunes, _tuneNote })
                _detail.Show(c, false);
            SetEditable(false);
        }

        public override void Entered()
        {
            // Learn the car numbers from the save now, so each car's tunes are known.
            var catalog = _app.Catalog.Catalog;
            if (catalog != null)
            {
                _app.Garage.View();
                _app.Garage.LearnFromSave(catalog);
            }
            FillCars();
            if (_car == null) ChooseOnScreen();
        }

        /// <summary>Jumps to the car the game shows now, when there is one.</summary>
        public void ChooseOnScreen()
        {
            var car = _app.Screens?.LastCar;
            if (car == null) return;
            _search.Box.Text = "";
            FillCars();
            for (var i = 0; i < _cars.Items.Count; i++)
            {
                if (((CatalogCar)_cars.Items[i]).id != car.id) continue;
                _cars.SelectedIndex = i;
                _cars.TopIndex = Math.Max(0, i - 3);
                return;
            }
        }

        /// <summary>The site's cars that match the search; the ones with notes first.</summary>
        private void FillCars()
        {
            var catalog = _app.Catalog.Catalog;
            if (catalog == null)
            {
                _detail.Refresh(T.Get("notes.noCatalogTitle"), T.Get("notes.noCatalog"));
                return;
            }
            if (_all.Count == 0) _all = catalog.cars.OrderBy(c => c.name, StringComparer.CurrentCultureIgnoreCase).ToList();
            _noted = _app.Garage.CarsWithNotes();
            var words = ScreenParser.Normalize(_search.Box.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var shown = _all
                .Where(c => words.All(w => ScreenParser.Normalize(c.name).Contains(w)))
                .OrderByDescending(c => _noted.Contains(c.id))
                .Cast<object>()
                .ToArray();
            _cars.BeginUpdate();
            _cars.Items.Clear();
            _cars.Items.AddRange(shown);
            if (_car != null)
            {
                var index = Array.FindIndex(shown, o => ((CatalogCar)o).id == _car.id);
                if (index >= 0) _cars.SelectedIndex = index;
            }
            _cars.EndUpdate();
        }

        private void SetEditable(bool on)
        {
            _carNote.Enabled = on;
            _tuneNote.Enabled = on && _carTunes.Count > 0;
        }

        private void Choose(CatalogCar? car)
        {
            if (car == null || car == _car) return;
            Save();
            _loading = true;
            _car = car;
            var note = _app.Garage.NoteOf(car.id);
            _carNote.Box.Text = (note?.text ?? "").Replace("\n", Environment.NewLine);
            _carTunes = _app.Garage.TunesOf(car.id);
            _tunes.Items.Clear();
            for (var i = 0; i < _carTunes.Count; i++) _tunes.Items.Add(new TuneItem(_carTunes[i], i == 0));
            _shownTune = null;
            if (_carTunes.Count > 0) _tunes.SelectedIndex = 0;
            else _tuneNote.Box.Text = "";
            var applied = _carTunes.FirstOrDefault();
            _detail.Refresh(car.name, applied != null ? T.Format("garage.applied", applied.Name, applied.Creator) + "  ·  " + T.Get("garage.likely") : T.Get("notes.noTunes"));
            _detail.Show(_carLabel, true);
            _detail.Show(_carNote, true);
            _detail.Show(_tunes, _carTunes.Count > 0);
            _detail.Show(_tuneNote, _carTunes.Count > 0);
            _detail.Show(_tuneLabel, _carTunes.Count > 0);
            _status.Text = "";
            SetEditable(true);
            _loading = false;
            ShowTuneNote();
            PerformLayout();
        }

        private SavedTune? Tune => _tunes.SelectedItem is TuneItem t ? t.Tune : null;

        private void ShowTuneNote()
        {
            if (_loading) return;
            // Keep what was written on the tune shown before.
            if (_shownTune != null && _car != null) _app.Garage.SaveNote(_car.id, _carNote.Box.Text, _shownTune, _tuneNote.Box.Text);
            var tune = Tune;
            _shownTune = tune;
            _tuneNote.Box.Text = tune == null || _car == null
                ? ""
                : (_app.Garage.NoteOf(_car.id)?.TuneNote(tune.Creator, tune.Name) ?? "").Replace("\n", Environment.NewLine);
        }

        private void Save()
        {
            if (_car == null || _loading) return;
            _app.Garage.SaveNote(_car.id, _carNote.Box.Text.Replace("\r\n", "\n"), Tune, Tune == null ? null : _tuneNote.Box.Text.Replace("\r\n", "\n"));
            _status.Text = T.Get("notes.saved");
            if (!_noted.Contains(_car.id))
            {
                _noted = _app.Garage.CarsWithNotes();
                _cars.Invalidate();
            }
        }

        private sealed class TuneItem
        {
            public TuneItem(SavedTune tune, bool onCar)
            {
                Tune = tune;
                Detail = tune.Creator + (onCar ? "  ·  " + T.Get("notes.onCar") : "");
            }

            public SavedTune Tune { get; }

            public string Detail { get; }

            public override string ToString() => Tune.Name;
        }
    }
}
