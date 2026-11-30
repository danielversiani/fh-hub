using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// The player's garage as this PC knows it (ADR-0025, items 4 and 5): the tunes downloaded in the
    /// game's save (read only, never written), the car numbers learned, and the player's notes.
    /// Thread-safe: the screen reading and the notes window use it at the same time.
    /// </summary>
    internal sealed class GarageStore
    {
        public const int SaveCheckSeconds = 10;

        private static string OrdinalsFile => Path.Combine(Paths.Root, "car-ordinals.json");
        private static string NotesFile => Path.Combine(Paths.Root, "notes.json");

        private readonly object _lock = new object();
        private readonly Dictionary<string, SavedTune> _byFolder = new Dictionary<string, SavedTune>(StringComparer.OrdinalIgnoreCase);
        private CarOrdinals _ordinals;
        private CarNotes _notes;
        private List<SavedTune> _saved = new List<SavedTune>();
        private string? _root;
        private DateTime _checkedAt = DateTime.MinValue;

        public GarageStore()
        {
            _ordinals = Read<CarOrdinals>(OrdinalsFile) ?? new CarOrdinals();
            _notes = Read<CarNotes>(NotesFile) ?? new CarNotes();
        }

        /// <summary>Raised after the notes change (on the thread that changed them).</summary>
        public event Action? NotesChanged;

        /// <summary>A snapshot for one screen reading; reads the save again every few seconds.</summary>
        public GarageView View()
        {
            lock (_lock)
            {
                if ((DateTime.UtcNow - _checkedAt).TotalSeconds >= SaveCheckSeconds) ReadSave();
                return new GarageView(_saved, _ordinals, _notes, _root != null);
            }
        }

        /// <summary>Links car numbers to the site's cars from the saved tunes the site lists.</summary>
        public void LearnFromSave(TuneCatalog catalog)
        {
            lock (_lock)
            {
                var copy = Clone(_ordinals);
                if (!copy.LearnFromSave(_saved, catalog)) return;
                _ordinals = copy;
                Paths.WriteText(OrdinalsFile, Json.Write(_ordinals));
            }
        }

        public void Learn(int ordinal, string carId)
        {
            lock (_lock)
            {
                if (_ordinals.CarOf(ordinal) == carId) return;
                var copy = Clone(_ordinals);
                copy.Learn(ordinal, carId);
                _ordinals = copy;
                Paths.WriteText(OrdinalsFile, Json.Write(_ordinals));
            }
        }

        /// <summary>The tunes saved for a car, newest written first (for the notes window).</summary>
        public List<SavedTune> TunesOf(string carId)
        {
            lock (_lock)
            {
                var ordinal = _ordinals.OrdinalOf(carId);
                return ordinal == null
                    ? new List<SavedTune>()
                    : _saved.Where(t => t.Ordinal == ordinal.Value).OrderByDescending(t => t.WrittenAt).ToList();
            }
        }

        public CarNote? NoteOf(string carId)
        {
            lock (_lock) return _notes.Of(carId);
        }

        /// <summary>The ids of the cars with a note.</summary>
        public HashSet<string> CarsWithNotes()
        {
            lock (_lock)
                return new HashSet<string>((_notes.cars ?? new Dictionary<string, CarNote>())
                    .Where(p => p.Value.text.Trim().Length > 0 || (p.Value.tunes ?? new Dictionary<string, string>()).Values.Any(v => v.Trim().Length > 0))
                    .Select(p => p.Key));
        }

        /// <summary>Saves a car's note and, when a tune is given, the note on that tune.</summary>
        public void SaveNote(string carId, string text, SavedTune? tune, string? tuneText)
        {
            lock (_lock)
            {
                var copy = Clone(_notes);
                var note = copy.Edit(carId);
                note.text = text.Trim();
                note.tunes ??= new Dictionary<string, string>();
                if (tune != null)
                {
                    var key = CarNotes.TuneKey(tune.Creator, tune.Name);
                    if (string.IsNullOrWhiteSpace(tuneText)) note.tunes.Remove(key);
                    else note.tunes[key] = tuneText!.Trim();
                }
                _notes = copy;
                Paths.WriteText(NotesFile, Json.Write(_notes));
            }
            NotesChanged?.Invoke();
        }

        /// <summary>
        /// Lists the tune containers. Headers are read once per container; the folder times are read
        /// each time, because the game rewrites a container when the tune is used.
        /// </summary>
        private void ReadSave()
        {
            _checkedAt = DateTime.UtcNow;
            _root ??= FindRoot();
            if (_root == null) return;
            try
            {
                var list = new List<SavedTune>();
                foreach (var folder in Directory.EnumerateDirectories(_root, "Tuning_*"))
                {
                    var name = Path.GetFileName(folder);
                    var written = Directory.GetLastWriteTime(folder);
                    if (!_byFolder.TryGetValue(name, out var tune))
                    {
                        var header = Path.Combine(folder, "header");
                        tune = SavedTune.Parse(name, File.Exists(header) ? ReadShared(header) : new byte[0], written);
                        if (tune == null) continue;
                        _byFolder[name] = tune;
                    }
                    tune.WrittenAt = written;
                    list.Add(tune);
                }
                _saved = list;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The game may be writing: the last list goes on until the next check.
            }
        }

        /// <summary>
        /// The save's containers folder: the game writes its path in LocalAppData (Steam and the Xbox
        /// app alike); otherwise the usual place.
        /// </summary>
        private static string? FindRoot()
        {
            try
            {
                var game = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ForzaHorizon6");
                if (Directory.Exists(game))
                {
                    foreach (var meta in Directory.EnumerateDirectories(game, "SaveFolderMetadata_*"))
                    {
                        var file = Path.Combine(meta, "LastSaveFolderLocation");
                        if (!File.Exists(file)) continue;
                        var path = Encoding.UTF8.GetString(ReadShared(file)).Trim('\0', ' ', '\r', '\n', '\uFEFF');
                        if (Directory.Exists(path)) return path;
                    }
                }
                const string pgs = @"C:\XboxGames\GameSave\pgs";
                if (Directory.Exists(pgs))
                {
                    foreach (var user in Directory.EnumerateDirectories(pgs, "u_*_16D460"))
                    {
                        var path = Path.Combine(user, "current", "ContainersRoot");
                        if (Directory.Exists(path)) return path;
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // No save to read: the boxes say so.
            }
            return null;
        }

        /// <summary>Reads a file without locking it against the game.</summary>
        private static byte[] ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }

        private static T? Read<T>(string path) where T : class
        {
            var text = Paths.ReadText(path);
            return text == null ? null : Json.Read<T>(text);
        }

        private static T Clone<T>(T value) where T : class => Json.Read<T>(Json.Write(value))!;
    }
}
