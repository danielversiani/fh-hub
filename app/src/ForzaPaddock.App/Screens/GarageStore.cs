using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// A pick the rules kept from replacing a link (2026-12-12): the car the car list named for a number,
    /// and the other number the car is on, if that was what stood in the way.
    /// </summary>
    internal sealed class CarLinkSuggestion
    {
        public CarLinkSuggestion(int ordinal, string carId, int? carOn)
        {
            Ordinal = ordinal;
            CarId = carId;
            CarOn = carOn;
        }

        public int Ordinal { get; }
        public string CarId { get; }
        /// <summary>The number the car is linked to, when that link kept it; null when this number's own link did.</summary>
        public int? CarOn { get; }
    }

    /// <summary>
    /// The player's garage as this PC knows it (ADR-0025, items 4 and 5): the tunes downloaded in the
    /// game's save (read only, never written), the car numbers learned, and the player's notes.
    /// Thread-safe: the screen reading, the window (notes, the Car tab) and the car box use it at the
    /// same time. Every change is written at once.
    /// </summary>
    internal sealed class GarageStore
    {
        public const int SaveCheckSeconds = 10;

        private static string OrdinalsFile => Path.Combine(Paths.Root, CarOrdinals.FileName);
        private static string BuildsFile => Path.Combine(Paths.Root, TuneBuilds.FileName);
        private static string NotesFile => Path.Combine(Paths.Root, "notes.json");

        private readonly object _lock = new object();
        private readonly Dictionary<string, SavedTune> _byFolder = new Dictionary<string, SavedTune>(StringComparer.OrdinalIgnoreCase);
        private CarOrdinals _ordinals;
        private CarNotes _notes;
        /// <summary>Which tune is on which build (ADR-0042); like the links, never changed once in use.</summary>
        private TuneBuilds _builds;
        private volatile string? _build;
        // The window thread's, for Follow: when the car last moved, when this drive began, when the tune was last looked up.
        private int _movedAt, _droveFrom, _followedAt;
        private int _following;
        private List<SavedTune> _saved = new List<SavedTune>();
        private string? _root;
        private DateTime _checkedAt = DateTime.MinValue;
        /// <summary>
        /// The file on disk is still one of an older version, not copied yet (<see cref="Keep"/>): the name of
        /// its copy (car-ordinals.v1.json before 2026-12-11, car-ordinals.v2.json before 2026-12-12), or null.
        /// </summary>
        private string? _backup;
        private int _linksVersion;
        /// <summary>Each car number's laps by class in the player's own recordings, from the laps' file names; null until listed.</summary>
        private volatile Dictionary<int, int[]>? _driven;
        private int _drivenVersion;
        private int _listing;
        private volatile CarLinkSuggestion? _suggestion;

        public GarageStore()
        {
            _ordinals = Read<CarOrdinals>(OrdinalsFile) ?? new CarOrdinals();
            _backup = _ordinals.NeedsCleanUp ? CarOrdinals.BackupName(_ordinals.version) : null;
            _notes = Read<CarNotes>(NotesFile) ?? new CarNotes();
            _builds = Read<TuneBuilds>(BuildsFile) ?? new TuneBuilds();
        }

        /// <summary>Which tune is on the build driven now (null: none known), told on a pool thread at each look.</summary>
        public event Action<string, TuneStamp?>? TuneDriven;

        /// <summary>
        /// From the window's thread, each tick the car moves: which tune is on it (ADR-0042). The game writes a tune when it is
        /// put on, in the menus, so the save is looked at as a drive begins and seldom after; on a pool thread.
        /// </summary>
        public void Follow(Packet p)
        {
            var now = Environment.TickCount;
            var build = Core.Speedo.EngineCurve.KeyOf(p);
            var another = build != _build;
            if (another || now - _movedAt > 1500) _droveFrom = now;
            _movedAt = now;
            var every = now - _droveFrom < 30_000 ? 10_000 : 60_000;
            if (!another && _droveFrom != now && now - _followedAt < every) return;
            if (Interlocked.Exchange(ref _following, 1) == 1) return;
            _followedAt = now;
            _build = build;
            var ordinal = p.CarOrdinal;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    TuneStamp? stamp;
                    lock (_lock)
                    {
                        ReadSave();
                        var at = DateTime.Now;
                        var tune = _builds.Resolve(_saved, ordinal, build, at, out var sure);
                        stamp = TuneStamp.Of(tune, sure);
                        if (stamp != null)
                        {
                            var copy = Clone(_builds);
                            var changed = copy.Learn(build, tune!, sure, at);
                            if (!copy.names.TryGetValue(stamp.Id, out var name) || name != stamp.Name)
                            {
                                copy.names[stamp.Id] = stamp.Name;
                                changed = true;
                            }
                            if (changed)
                            {
                                _builds = copy;
                                if (Saves) Paths.WriteText(BuildsFile, Json.Write(copy));
                            }
                        }
                    }
                    TuneDriven?.Invoke(build, stamp);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Kept in memory: written with the next change.
                }
                finally
                {
                    _following = 0;
                }
            });
        }

        /// <summary>A tune's name by its id (<see cref="TuneStamp.Id"/>), or "" when this PC never saw it.</summary>
        public string TuneName(string id) => id.Length > 0 && Volatile.Read(ref _builds).names.TryGetValue(id, out var name) ? name : "";

        /// <summary>A line for the cars log (ids and numbers only), when one is kept.</summary>
        public Action<string>? Log { get; set; }

        /// <summary>
        /// The last pick the rules did not let replace what a number had (2026-12-12): the "Carro reconhecido"
        /// card offers it, so the player settles it with one click. Null when there is none, or once settled.
        /// </summary>
        public CarLinkSuggestion? Suggestion => _suggestion;

        /// <summary>Goes up when the laps' classes change (<see cref="Check"/> answers differently).</summary>
        public int DrivenVersion => Volatile.Read(ref _drivenVersion);

        /// <summary>
        /// Lists the player's own laps (their file names only) now and after every change, for each number's
        /// classes (<see cref="Check"/>). Another player's imported laps are not his cars.
        /// </summary>
        public void WatchLaps(LapStore laps)
        {
            void List()
            {
                if (Interlocked.Exchange(ref _listing, 1) == 1) return;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var driven = new Dictionary<int, int[]>();
                        foreach (var lap in laps.List()) LinkCheck.Count(driven, lap.carOrdinal, lap.carClass);
                        _driven = driven;
                        Interlocked.Increment(ref _drivenVersion);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // The folder is busy: the next change lists it again.
                    }
                    finally
                    {
                        _listing = 0;
                    }
                });
            }
            laps.Changed += List;
            List();
        }

        /// <summary>
        /// Whether a link fits the player's laps (<see cref="LinkCheck"/>), or null while the laps are not
        /// listed yet or the site's data has no stock classes (a copy from before the app read them).
        /// </summary>
        public LinkCheck? Check(TuneCatalog? catalog)
        {
            var driven = _driven;
            return catalog == null || driven == null || !catalog.cars.Any(c => c.cls != null) ? null : new LinkCheck(catalog, driven);
        }

        /// <summary>Raised after the notes change (on the thread that changed them).</summary>
        public event Action? NotesChanged;

        /// <summary>
        /// Goes up at every change of the links (the tunes screen, driving off, the player), so a car name
        /// kept for a number (the lists, the races box) is looked up again. Read from any thread.
        /// </summary>
        public int LinksVersion => Volatile.Read(ref _linksVersion);

        /// <summary>False in --preview: what is learned stays in memory, and the player's files are left alone.</summary>
        public bool Saves { get; set; } = true;

        /// <summary>A snapshot for one screen reading; reads the save again every few seconds.</summary>
        public GarageView View()
        {
            lock (_lock)
            {
                if ((DateTime.UtcNow - _checkedAt).TotalSeconds >= SaveCheckSeconds) ReadSave();
                return new GarageView(_saved, _ordinals, _notes, _root != null) { Builds = _builds, Build = _build };
            }
        }

        /// <summary>
        /// Guesses car numbers from the saved tunes the site lists, except guesses the number's own laps
        /// contradict. An older file is cleaned up first, step by step (<see cref="CarOrdinals.CleanUp"/>):
        /// a file from before 2026-12-11 the first time the save and the catalog are both at hand, and the
        /// guesses the laps contradict (2026-12-12) once the laps are listed; the copy of the file
        /// (car-ordinals.v1.json or car-ordinals.v2.json) is kept before any change is written (<see cref="Keep"/>).
        /// </summary>
        public void LearnFromSave(TuneCatalog catalog)
        {
            lock (_lock)
            {
                if ((DateTime.UtcNow - _checkedAt).TotalSeconds >= SaveCheckSeconds) ReadSave();
                var copy = Clone(_ordinals);
                var changed = false;
                var check = Check(catalog);
                if (copy.NeedsCleanUp)
                {
                    var dropped = new List<CarLink>();
                    var from = copy.version;
                    changed = copy.CleanUp(_saved, catalog, check, saveRead: _root != null && _saved.Count > 0 && catalog.tunes.Count > 0, dropped);
                    if (changed)
                        Log?.Invoke("clean-up of car-ordinals.json from version " + from + " to " + copy.version + ": " +
                                    (dropped.Count == 0 ? "no link the laps contradict" :
                                        "removed " + string.Join(", ", dropped.Select(l => l.Ordinal + " " + l.CarId + " (" + l.Source + ", laps " + LinkCheck.Describe(check!.LapsOf(l.Ordinal)) + ")"))));
                }
                changed |= copy.LearnFromSave(_saved, catalog, check);
                if (changed) Keep(copy);
            }
        }

        /// <summary>From the tunes screen: the tune shown, matched to a downloaded tune's container (<see cref="CarOrdinals.LearnFromTuneScreen"/>).</summary>
        public bool LearnFromTuneScreen(string carId, string? tuneName, string? creator, TuneCatalog? catalog)
        {
            lock (_lock)
            {
                var copy = Clone(_ordinals);
                // The folders' times are local, as Windows gives them.
                if (!copy.LearnFromTuneScreen(_saved, carId, tuneName, creator, DateTime.Now, catalog)) return false;
                Settled(-1, carId);
                Keep(copy);
                return true;
            }
        }

        /// <summary>A link found by the app (<see cref="CarOrdinals.Learn"/>); true when it changed something.</summary>
        public bool Learn(int ordinal, string carId, string source, bool agreed = false) => Learn(ordinal, carId, source, agreed, out _);

        /// <summary>
        /// The same, saying why nothing changed: the rule in the way and, for a number or a car already
        /// linked, which link (for the log). A pick refused for another link becomes the <see cref="Suggestion"/>.
        /// </summary>
        public bool Learn(int ordinal, string carId, string source, bool agreed, out string why)
        {
            lock (_lock)
            {
                var copy = Clone(_ordinals);
                var refusal = copy.Refusal(ordinal, carId, source, agreed, out var holder);
                if (refusal != null)
                {
                    var held = copy.LinkOf(holder);
                    why = refusal.Value switch
                    {
                        LinkRefusal.Blocked => "the player rejected this pair",
                        LinkRefusal.Known => "already linked (" + copy.SourceOf(ordinal) + ")",
                        LinkRefusal.NumberTaken => "number " + holder + " is " + held?.CarId + " (" + held?.Source + ")",
                        LinkRefusal.CarElsewhere => "the car is on number " + holder + " (" + held?.Source + ")",
                        _ => "nothing to learn",
                    };
                    if ((source == CarLinkSource.Pick || source == CarLinkSource.Card) && (refusal == LinkRefusal.NumberTaken || refusal == LinkRefusal.CarElsewhere))
                        _suggestion = new CarLinkSuggestion(ordinal, carId, refusal == LinkRefusal.CarElsewhere ? holder : (int?)null);
                    return false;
                }
                copy.Learn(ordinal, carId, source, agreed);
                why = "learned (" + source + (agreed ? ", agreed" : "") + ")";
                Settled(ordinal, carId);
                Keep(copy);
                return true;
            }
        }

        /// <summary>The player's choice of car for a number (the Car tab).</summary>
        public void Choose(int ordinal, string carId)
        {
            lock (_lock)
            {
                var copy = Clone(_ordinals);
                Settled(ordinal, null);
                if (copy.Choose(ordinal, carId)) Keep(copy);
            }
        }

        /// <summary>The player says a number is not its car: the link goes, and that pair is not learned again.</summary>
        public void Forget(int ordinal)
        {
            lock (_lock)
            {
                var copy = Clone(_ordinals);
                Settled(ordinal, null);
                if (copy.Forget(ordinal)) Keep(copy);
            }
        }

        /// <summary>A suggestion for this number, or for this car (null: any), is settled.</summary>
        private void Settled(int ordinal, string? carId)
        {
            var s = _suggestion;
            if (s != null && (s.Ordinal == ordinal || (carId != null && s.CarId == carId))) _suggestion = null;
        }

        // The links are never changed once in use (a copy is changed and put in their place), so the
        // window reads them without waiting for the lock, which a save being read may hold a moment.

        /// <summary>A number's link and where it came from, or null.</summary>
        public CarLink? LinkOf(int ordinal) => Volatile.Read(ref _ordinals).LinkOf(ordinal);

        /// <summary>Every link, by number.</summary>
        public List<CarLink> Links() => Volatile.Read(ref _ordinals).Links();

        /// <summary>
        /// The new links in use and on disk (readers keep the copy they had: it is never changed). A file of
        /// an older version is copied once before its first change, whatever makes it (the clean-up, the
        /// tunes screen, a pick, driving off, the player); while the copy cannot be made, the changes stay in
        /// memory and the next one tries again. The same when the file cannot be written now (another program
        /// has it open): it never throws, because a pick is written on a pool thread, where an exception would
        /// close the app (review of 2026-12-12).
        /// </summary>
        private void Keep(CarOrdinals ordinals)
        {
            Volatile.Write(ref _ordinals, ordinals);
            Interlocked.Increment(ref _linksVersion);
            if (!Saves) return;
            if (_backup != null)
            {
                if (!KeptOldFile(_backup)) return;
                _backup = null;
            }
            try
            {
                Paths.WriteText(OrdinalsFile, Json.Write(ordinals));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Kept in memory: the next change writes the whole file again.
                Log?.Invoke("car-ordinals.json not written now (" + e.GetType().Name + "): kept in memory until the next change");
            }
        }

        /// <summary>The file as it was, kept once before its first change; false when it could not be copied now.</summary>
        private bool KeptOldFile(string name)
        {
            if (!Saves) return true;
            try
            {
                CarOrdinals.KeepOldFile(OrdinalsFile, Path.Combine(Paths.Root, name));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Tried again at the next guess.
                return false;
            }
        }

        /// <summary>The tunes saved for a car, the one on the copy driven last first, then the last used (for the notes window).</summary>
        public List<SavedTune> TunesOf(string carId)
        {
            lock (_lock)
            {
                var ordinal = _ordinals.OrdinalOf(carId);
                if (ordinal == null) return new List<SavedTune>();
                var applied = new GarageView(_saved, _ordinals, _notes, _root != null) { Builds = _builds, Build = _build }.Applied(ordinal.Value);
                return _saved.Where(t => t.Ordinal == ordinal.Value).OrderByDescending(t => t == applied).ThenByDescending(t => t.UsedAt).ToList();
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
                if (Saves) Paths.WriteText(NotesFile, Json.Write(_notes));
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
                TuneBuilds.MarkCopies(list);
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
