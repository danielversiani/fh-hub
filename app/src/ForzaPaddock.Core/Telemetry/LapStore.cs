using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// Every lap the player recorded with all its channels, for the 3D analysis (ADR-0025: only on
    /// this PC), one file each, and which ones are favourites.
    /// </summary>
    /// <remarks>
    /// Only the player deletes laps. Until 2026-11-30 the store kept the newest 200 and deleted the
    /// rest without a word, while the owner was recording a reference lap on every circuit.
    /// </remarks>
    public sealed class LapStore
    {
        private readonly object _lock = new object();
        private HashSet<string>? _favorites;

        public LapStore(string folder)
        {
            Folder = folder;
        }

        public string Folder { get; }

        /// <summary>Kept beside the laps, so a copy of the folder keeps them.</summary>
        private string FavoritesFile => Path.Combine(Folder, "favorites.json");

        /// <summary>Raised when laps are added (on the telemetry thread), deleted or marked.</summary>
        public event Action? Changed;

        /// <summary>Tells whoever shows the laps to read them again (a lap was sent).</summary>
        public void NotifyChanged() => Changed?.Invoke();

        public void Save(RecordedLap lap)
        {
            try
            {
                TextFile.Write(Path.Combine(Folder, lap.FileName()), Json.Write(lap, indent: false));
            }
            catch (IOException)
            {
                return;
            }
            Changed?.Invoke();
        }

        /// <summary>Deletes these laps (only names this store makes); how many went.</summary>
        public int Delete(IEnumerable<string> files)
        {
            var gone = new List<string>();
            foreach (var file in files.Where(IsLapName))
            {
                var path = Path.Combine(Folder, file);
                try
                {
                    if (!File.Exists(path)) continue;
                    File.Delete(path);
                    gone.Add(file);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // In use: it stays.
                }
            }
            if (gone.Count == 0) return 0;
            lock (_lock)
            {
                var favorites = Favorites();
                if (favorites != null && gone.Count(favorites.Remove) > 0) WriteFavorites(favorites);
            }
            Changed?.Invoke();
            return gone.Count;
        }

        /// <summary>The laps, newest first, read from the file names only.</summary>
        public List<LapInfo> List()
        {
            var folder = new DirectoryInfo(Folder);
            if (!folder.Exists) return new List<LapInfo>();
            var laps = new List<LapInfo>();
            lock (_lock)
            {
                var favorites = Favorites();
                foreach (var file in folder.GetFiles("*.json"))
                {
                    var lap = RecordedLap.Describe(file.Name);
                    if (lap == null) continue;
                    lap.favorite = favorites != null && favorites.Contains(file.Name);
                    lap.Bytes = file.Length;
                    laps.Add(lap);
                }
            }
            return laps.OrderByDescending(l => l.recordedAt, StringComparer.Ordinal).ToList();
        }

        /// <summary>A lap file's JSON, only for names this store makes (no paths from outside).</summary>
        public string? Read(string file) => IsLapName(file) ? TextFile.Read(Path.Combine(Folder, file)) : null;

        /// <summary>
        /// False when the list of favourites exists but cannot be read now: a clean-up that keeps the
        /// favourites would not know them, so it must not run.
        /// </summary>
        public bool FavoritesKnown
        {
            get
            {
                lock (_lock) return Favorites() != null;
            }
        }

        /// <summary>Marks a lap as a favourite, or takes the mark away; false when it could not be kept.</summary>
        public bool SetFavorite(string file, bool favorite)
        {
            if (!IsLapName(file)) return false;
            lock (_lock)
            {
                // A list that cannot be read is never written over.
                var favorites = Favorites();
                if (favorites == null) return false;
                if (favorite && !File.Exists(Path.Combine(Folder, file))) return false;
                if (!(favorite ? favorites.Add(file) : favorites.Remove(file))) return true;
                if (!WriteFavorites(favorites))
                {
                    if (favorite) favorites.Remove(file);
                    else favorites.Add(file);
                    return false;
                }
            }
            Changed?.Invoke();
            return true;
        }

        private static bool IsLapName(string file) => Path.GetFileName(file) == file && RecordedLap.Describe(file) != null;

        private HashSet<string>? Favorites()
        {
            if (_favorites != null) return _favorites;
            if (!File.Exists(FavoritesFile)) return _favorites = new HashSet<string>(StringComparer.Ordinal);
            var text = TextFile.Read(FavoritesFile);
            var files = text == null ? null : Json.Read<List<string>>(text);
            return files == null ? null : _favorites = new HashSet<string>(files, StringComparer.Ordinal);
        }

        private bool WriteFavorites(HashSet<string> favorites)
        {
            try
            {
                TextFile.Write(FavoritesFile, Json.Write(favorites.OrderBy(f => f, StringComparer.Ordinal).ToList()));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
