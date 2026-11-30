using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Garage
{
    /// <summary>
    /// A tune downloaded in the game, as its container in the save says (ADR-0025, item 4: read only).
    /// The container's name is "Tuning_&lt;car number&gt;_&lt;saved at&gt;"; its "header" file carries the
    /// tune's name and creator in plain text. Layout measured by FH Companion (MIT, THIRD_PARTY_NOTICES).
    /// </summary>
    public sealed class SavedTune
    {
        public string Folder = "";
        /// <summary>The car number, the same as the Data Out's CarOrdinal.</summary>
        public int Ordinal;
        /// <summary>When it was saved, from the container's name.</summary>
        public DateTime SavedAt;
        /// <summary>When the game last wrote the container (the folder's time).</summary>
        public DateTime WrittenAt;
        public string Name = "";
        public string Creator = "";

        /// <summary>A container's name and header, or null for another kind of container.</summary>
        public static SavedTune? Parse(string folder, byte[] header, DateTime writtenAt)
        {
            var parts = folder.Split('_');
            if (parts.Length < 3 || parts[0] != "Tuning") return null;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal)) return null;
            if (!DateTime.TryParseExact(parts[2], "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var saved)) return null;
            var tune = new SavedTune { Folder = folder, Ordinal = ordinal, SavedAt = saved, WrittenAt = writtenAt };
            try
            {
                // Version (int), name, description (length + UTF-16 each), created at (SYSTEMTIME, 16
                // bytes), 4 bytes, the creator's Xbox id (8 bytes), the creator's gamertag.
                var i = 4;
                tune.Name = Text(header, ref i);
                Text(header, ref i);
                i += 16 + 4 + 8;
                tune.Creator = Text(header, ref i);
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException)
            {
                // Another header version: the car and the date are still right.
            }
            return tune;
        }

        private static string Text(byte[] b, ref int i)
        {
            if (i + 4 > b.Length) throw new FormatException("short header");
            var n = BitConverter.ToInt32(b, i);
            i += 4;
            if (n < 0 || n > 4000 || i + 2 * n > b.Length) throw new FormatException("not a text");
            var s = Encoding.Unicode.GetString(b, i, 2 * n);
            i += 2 * n;
            return s;
        }

        /// <summary>
        /// The tune most likely on a car: the one the game wrote last. Which tune is really applied is
        /// in the profile, which is encrypted, and decrypting is not allowed (ADR-0025); downloading or
        /// applying a tune writes its container, so the last one written is the best guess.
        /// </summary>
        public static SavedTune? LikelyApplied(IEnumerable<SavedTune> tunes, int ordinal) =>
            tunes.Where(t => t.Ordinal == ordinal).OrderByDescending(t => t.WrittenAt).ThenByDescending(t => t.SavedAt).FirstOrDefault();
    }

    /// <summary>
    /// The link between the game's car numbers and the site's cars, learned on this PC (ADR-0025,
    /// item 5): from downloaded tunes the site knows, and from the current car read on screen while
    /// the Data Out says which number was driven last.
    /// </summary>
    [DataContract]
    public sealed class CarOrdinals
    {
#pragma warning disable IDE1006 // JSON names
        /// <summary>Car number → the site's car id.</summary>
        [DataMember] public Dictionary<string, string> cars = new Dictionary<string, string>();
#pragma warning restore IDE1006

        public string? CarOf(int ordinal) =>
            (cars ?? new Dictionary<string, string>()).TryGetValue(ordinal.ToString(CultureInfo.InvariantCulture), out var id) ? id : null;

        public int? OrdinalOf(string carId)
        {
            foreach (var pair in cars ?? new Dictionary<string, string>())
                if (pair.Value == carId) return int.Parse(pair.Key, CultureInfo.InvariantCulture);
            return null;
        }

        /// <summary>Stores a link; true when it is new or changed.</summary>
        public bool Learn(int ordinal, string carId)
        {
            cars ??= new Dictionary<string, string>();
            var key = ordinal.ToString(CultureInfo.InvariantCulture);
            if (cars.TryGetValue(key, out var known) && known == carId) return false;
            cars[key] = carId;
            return true;
        }

        /// <summary>
        /// Links the numbers of downloaded tunes the site lists: same creator and nearly the same name
        /// (a sheet may fix a typo), for one car of the site only. True when something was learned.
        /// </summary>
        public bool LearnFromSave(IEnumerable<SavedTune> saved, TuneCatalog catalog)
        {
            var byCreator = catalog.tunes
                .GroupBy(t => ScreenParser.Normalize(t.tunerName ?? ""))
                .ToDictionary(g => g.Key, g => g.ToList());
            var learned = false;
            foreach (var group in saved.Where(t => t.Creator.Length > 0).GroupBy(t => t.Ordinal))
            {
                if (CarOf(group.Key) != null) continue;
                var candidates = new HashSet<string>();
                foreach (var tune in group)
                {
                    if (!byCreator.TryGetValue(ScreenParser.Normalize(tune.Creator), out var theirs)) continue;
                    foreach (var t in theirs)
                        if (TuneCatalog.NameSimilarity(t.name ?? "", tune.Name) >= 0.75) candidates.Add(t.car);
                }
                if (candidates.Count == 1) learned |= Learn(group.Key, candidates.First());
            }
            return learned;
        }
    }

    /// <summary>
    /// What the car box says of the car being driven (owner, 2026-11-28): its name with the year, once
    /// this PC learned its number, and the tune most likely on it, from the save (see
    /// <see cref="SavedTune.LikelyApplied"/>), with its share code when the Forza Paddock lists it.
    /// </summary>
    public sealed class CarInfo
    {
        public int Ordinal;
        /// <summary>"1987 FIAT Panda", or null while the number is not linked to a car of the site.</summary>
        public string? Name;
        public string? TuneName;
        public string? TuneCreator;
        public string? TuneCode;
        /// <summary>The tune is in the Forza Paddock.</summary>
        public bool TuneListed;
        /// <summary>The game's save folder was found (else nothing is known of the tunes).</summary>
        public bool SaveFound;

        public static CarInfo Build(int ordinal, GarageView garage, TuneCatalog? catalog)
        {
            var info = new CarInfo { Ordinal = ordinal, SaveFound = garage.SaveFound };
            var carId = garage.Ordinals.CarOf(ordinal);
            var car = carId == null ? null : catalog?.cars.FirstOrDefault(c => c.id == carId);
            if (car != null) info.Name = WithYear(car);
            var tune = SavedTune.LikelyApplied(garage.Saved, ordinal);
            if (tune != null && (tune.Name.Length > 0 || tune.Creator.Length > 0))
            {
                info.TuneName = tune.Name.Trim();
                info.TuneCreator = tune.Creator.Trim();
                if (carId != null && catalog != null)
                {
                    var verdict = catalog.Judge(carId, tune.Name, tune.Creator);
                    if (verdict.Match == TuneMatch.Listed && verdict.Tune != null)
                    {
                        info.TuneListed = true;
                        info.TuneCode = string.IsNullOrWhiteSpace(verdict.Tune.code) ? null : verdict.Tune.code;
                    }
                }
            }
            return info;
        }

        /// <summary>The site's name, with the year in front when the name does not start with it.</summary>
        public static string WithYear(CatalogCar car)
        {
            var year = car.year > 0 ? car.year.ToString(CultureInfo.InvariantCulture) : "";
            return year.Length == 0 || car.name.StartsWith(year, StringComparison.Ordinal) ? car.name : year + " " + car.name;
        }
    }

    /// <summary>The player's own notes: one per car, and one per tune of that car (ADR-0025: only on this PC).</summary>
    [DataContract]
    public sealed class CarNotes
    {
#pragma warning disable IDE1006 // JSON names
        [DataMember] public Dictionary<string, CarNote> cars = new Dictionary<string, CarNote>();
#pragma warning restore IDE1006

        public CarNote? Of(string carId) =>
            cars != null && cars.TryGetValue(carId, out var note) ? note : null;

        public CarNote Edit(string carId)
        {
            cars ??= new Dictionary<string, CarNote>();
            if (!cars.TryGetValue(carId, out var note))
            {
                note = new CarNote();
                cars[carId] = note;
            }
            return note;
        }

        /// <summary>The key of a tune's note: creator and name, as the game shows them.</summary>
        public static string TuneKey(string creator, string name) => ScreenParser.Normalize(creator) + "|" + ScreenParser.Normalize(name);
    }

    [DataContract]
    public sealed class CarNote
    {
#pragma warning disable IDE1006 // JSON names
        [DataMember] public string text = "";
        /// <summary>Tune key (<see cref="CarNotes.TuneKey"/>) → note.</summary>
        [DataMember] public Dictionary<string, string> tunes = new Dictionary<string, string>();
#pragma warning restore IDE1006

        public string? TuneNote(string creator, string name) =>
            tunes != null && tunes.TryGetValue(CarNotes.TuneKey(creator, name), out var text) && text.Trim().Length > 0 ? text : null;
    }
}
