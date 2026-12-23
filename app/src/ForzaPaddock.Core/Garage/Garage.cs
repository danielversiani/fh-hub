using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
        /// <summary>
        /// <see cref="WrittenAt"/> is the hour the whole save was copied (put back, synced), not of a use of this tune
        /// (<see cref="TuneBuilds.MarkCopies"/>).
        /// </summary>
        public bool Copied;

        /// <summary>When the tune was last used, as far as known: the last writing, or the saving when that was a copy of the save.</summary>
        public DateTime UsedAt => Copied || WrittenAt < SavedAt ? SavedAt : WrittenAt;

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
            tunes.Where(t => t.Ordinal == ordinal).OrderByDescending(t => t.UsedAt).ThenByDescending(t => t.SavedAt).FirstOrDefault();
    }

    /// <summary>
    /// Where a link between a car number and a site car came from (2026-12-11), strongest first. A
    /// weaker source never replaces a stronger one (<see cref="CarOrdinals.Learn"/>).
    /// </summary>
    public static class CarLinkSource
    {
        /// <summary>The player chose it.</summary>
        public const string Manual = "manual";
        /// <summary>The tunes screen named the car of a tune downloaded under that number.</summary>
        public const string Screen = "screen";
        /// <summary>
        /// A new number came right after a car was picked in the menus, with the same PI and class (2026-12-12,
        /// <see cref="CarChoice"/>), and two reads named it: the card highlighted when the car list went away
        /// and the top bar once it named another car. Builds before 2026-12-12 read it as legacy.
        /// </summary>
        public const string Pick = "pick";
        /// <summary>The car moved after the menus named it, with the same PI and class.</summary>
        public const string Drive = "drive";
        /// <summary>
        /// The same as <see cref="Pick"/> with the card alone (review of 2026-12-12): one look at it every
        /// 0.4 s, and the player may move to another card and pick it between two looks, so it is a guess
        /// (a "?" after the name) that the tunes screen corrects and that never takes a car from another
        /// number. Builds before 2026-12-12 read it as legacy.
        /// </summary>
        public const string Card = "card";
        /// <summary>A guess from the names of downloaded tunes the site lists.</summary>
        public const string Save = "save";
        /// <summary>Learned before the sources were kept (until 2026-12-11): no proof known.</summary>
        public const string Legacy = "legacy";

        public static int Strength(string? source)
        {
            switch (source)
            {
                case Manual: return 6;
                case Screen: return 5;
                case Pick: return 4;
                case Drive: return 3;
                case Card: return 2;
                case Save: return 1;
                default: return 0;
            }
        }

        /// <summary>The player, the tunes screen, a pick or driving off proved it; the others are guesses.</summary>
        public static bool IsConfirmed(string? source) => source == Manual || source == Screen || source == Pick || source == Drive;

        /// <summary>A guess: the card alone, a tune's name, or a link from before 2026-12-11.</summary>
        public static bool IsGuess(string? source) => !IsConfirmed(source);
    }

    /// <summary>Why <see cref="CarOrdinals.Learn"/> left a link as it was.</summary>
    public enum LinkRefusal
    {
        /// <summary>No car, or a source the app does not learn from.</summary>
        Nothing,
        /// <summary>The player rejected this pair.</summary>
        Blocked,
        /// <summary>The number already has this car, as strongly proven or more.</summary>
        Known,
        /// <summary>The number has another car, which this source may not replace.</summary>
        NumberTaken,
        /// <summary>The car is on another number, which this source may not take it from.</summary>
        CarElsewhere,
    }

    /// <summary>One link: a car number, the site's car and where the link came from.</summary>
    public sealed class CarLink
    {
        public CarLink(int ordinal, string carId, string source)
        {
            Ordinal = ordinal;
            CarId = carId;
            Source = source;
        }

        public int Ordinal { get; }
        public string CarId { get; }
        /// <summary>One of <see cref="CarLinkSource"/>.</summary>
        public string Source { get; }
        public bool Confirmed => CarLinkSource.IsConfirmed(Source);
    }

    /// <summary>
    /// The link between the game's car numbers and the site's cars, learned on this PC (ADR-0025,
    /// item 5): from downloaded tunes the site knows, from the tunes screen, from the car read in the
    /// menus when the Data Out says which number moved, and from the player. Each link keeps where it
    /// came from (2026-12-11): a guess shows as one, and the tunes screen or the player correct it.
    /// Old builds read this file too: they ignore the members they do not know.
    /// </summary>
    [DataContract]
    public sealed class CarOrdinals
    {
        /// <summary>
        /// The file's version: 2 since the sources are kept (2026-12-11), 3 since the legacy links the
        /// player's laps contradict are dropped (2026-12-12); missing (0) before.
        /// </summary>
        public const int CurrentVersion = 3;
        public const string FileName = "car-ordinals.json";
        /// <summary>The file as it was before the one-time clean-up of version 2, kept once.</summary>
        public const string OldFileName = "car-ordinals.v1.json";
        /// <summary>A file of version 2 as it was before the clean-up of version 3, kept once.</summary>
        public const string Version2FileName = "car-ordinals.v2.json";

        /// <summary>The copy kept of a file of this version before its first change, or null for a current one.</summary>
        public static string? BackupName(int version) => version < 2 ? OldFileName : version < CurrentVersion ? Version2FileName : null;

#pragma warning disable IDE1006 // JSON names
        /// <summary>Car number → the site's car id.</summary>
        [DataMember] public Dictionary<string, string> cars = new Dictionary<string, string>();
        /// <summary>Car number → where its link came from (<see cref="CarLinkSource"/>); missing means legacy.</summary>
        [DataMember] public Dictionary<string, string> sources = new Dictionary<string, string>();
        [DataMember] public int version = CurrentVersion;
        /// <summary>"number|car id" pairs the player rejected: never learned again on their own.</summary>
        [DataMember] public List<string> blocked = new List<string>();
#pragma warning restore IDE1006

        // The serializer does not run the initializers: a file of version 1 has no sources nor blocked.
        [OnDeserialized]
        private void Deserialized(StreamingContext context) => Ready();

        private void Ready()
        {
            cars ??= new Dictionary<string, string>();
            sources ??= new Dictionary<string, string>();
            blocked ??= new List<string>();
        }

        private static string Key(int ordinal) => ordinal.ToString(CultureInfo.InvariantCulture);

        private static string Pair(int ordinal, string carId) => Key(ordinal) + "|" + carId;

        public string? CarOf(int ordinal) =>
            cars != null && cars.TryGetValue(Key(ordinal), out var id) ? id : null;

        /// <summary>Where a number's link came from, or null when it has none.</summary>
        public string? SourceOf(int ordinal) => CarOf(ordinal) == null ? null : SourceOfKey(Key(ordinal));

        private string SourceOfKey(string key) =>
            sources != null && sources.TryGetValue(key, out var source) && CarLinkSource.Strength(source) > 0 ? source : CarLinkSource.Legacy;

        /// <summary>The number's car is proven (not a guess).</summary>
        public bool IsConfirmed(int ordinal) => CarLinkSource.IsConfirmed(SourceOf(ordinal));

        public CarLink? LinkOf(int ordinal)
        {
            var car = CarOf(ordinal);
            return car == null ? null : new CarLink(ordinal, car, SourceOfKey(Key(ordinal)));
        }

        /// <summary>Every link, by number.</summary>
        public List<CarLink> Links()
        {
            var links = new List<CarLink>();
            foreach (var pair in cars ?? new Dictionary<string, string>())
                if (int.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal))
                    links.Add(new CarLink(ordinal, pair.Value, SourceOfKey(pair.Key)));
            return links.OrderBy(l => l.Ordinal).ToList();
        }

        /// <summary>A car's number; when a file from before "one number per car" has several, the best proven.</summary>
        public int? OrdinalOf(string carId)
        {
            int? best = null;
            var strength = -1;
            foreach (var pair in cars ?? new Dictionary<string, string>())
            {
                if (pair.Value != carId || !int.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal)) continue;
                var s = CarLinkSource.Strength(SourceOfKey(pair.Key));
                if (s <= strength) continue;
                best = ordinal;
                strength = s;
            }
            return best;
        }

        public bool IsBlocked(int ordinal, string carId) => blocked != null && blocked.Contains(Pair(ordinal, carId));

        /// <summary>
        /// Stores a link the app found or the player chose; true when something changed. The rules
        /// (2026-12-11): a weaker source never replaces a stronger one; the tunes screen replaces only a
        /// save guess and a legacy link, never another proof (the same panel shows tunes only browsed, and
        /// tuners reuse names on many cars); driving off changes a known link, or takes a car from another
        /// number, only when the top bar and the card agreed (<paramref name="agreed"/>), and then it may
        /// replace the tunes screen too; nothing but the player replaces the player. A pick (2026-12-12)
        /// replaces a legacy link and the card alone, and a save guess or a drive link only when the top bar
        /// named the same car (<paramref name="agreed"/>); never another proof. The card alone (a guess)
        /// replaces only this number's legacy link, and never takes a car from another number. A car has one
        /// number: its other numbers go, and when one of them cannot be replaced the new link is not made. A
        /// pair the player rejected is never learned on its own.
        /// </summary>
        public bool Learn(int ordinal, string carId, string source, bool agreed = false)
        {
            if (Refusal(ordinal, carId, source, agreed, out _) != null) return false;
            var key = Key(ordinal);
            foreach (var other in cars.Where(p => p.Value == carId && p.Key != key).Select(p => p.Key).ToList())
            {
                cars.Remove(other);
                sources.Remove(other);
            }
            cars[key] = carId;
            sources[key] = source;
            return true;
        }

        /// <summary>
        /// Why <see cref="Learn"/> would leave things as they are, or null when it would make the link.
        /// <paramref name="holder"/> is the number in the way: this one, or the car's other number.
        /// </summary>
        public LinkRefusal? Refusal(int ordinal, string carId, string source, bool agreed, out int holder)
        {
            holder = ordinal;
            if (string.IsNullOrWhiteSpace(carId) || CarLinkSource.Strength(source) == 0) return LinkRefusal.Nothing;
            if (source != CarLinkSource.Manual && IsBlocked(ordinal, carId)) return LinkRefusal.Blocked;
            Ready();
            var key = Key(ordinal);
            var known = CarOf(ordinal);
            if (known == carId)
            {
                // The same car: only a stronger proof is news.
                if (CarLinkSource.Strength(source) <= CarLinkSource.Strength(SourceOfKey(key))) return LinkRefusal.Known;
            }
            else if (known != null && !CanReplace(source, SourceOfKey(key), agreed, elsewhere: false))
            {
                return LinkRefusal.NumberTaken;
            }
            foreach (var other in cars.Where(p => p.Value == carId && p.Key != key).Select(p => p.Key))
            {
                if (CanReplace(source, SourceOfKey(other), agreed, elsewhere: true)) continue;
                int.TryParse(other, NumberStyles.None, CultureInfo.InvariantCulture, out holder);
                return LinkRefusal.CarElsewhere;
            }
            return null;
        }

        /// <param name="elsewhere">The old link is the car's on another number (it would move), not this number's.</param>
        private static bool CanReplace(string source, string old, bool agreed, bool elsewhere)
        {
            if (old == CarLinkSource.Manual) return source == CarLinkSource.Manual;
            switch (source)
            {
                case CarLinkSource.Manual:
                    return true;
                case CarLinkSource.Drive:
                    return agreed;
                case CarLinkSource.Screen:
                    return !CarLinkSource.IsConfirmed(old);
                case CarLinkSource.Pick:
                    // A legacy link and the card alone have no proof; a save guess and driving off are evidence of their own.
                    return old == CarLinkSource.Legacy || old == CarLinkSource.Card || (agreed && (old == CarLinkSource.Save || old == CarLinkSource.Drive));
                case CarLinkSource.Card:
                    // One look: it fills in for no proof at all on this number, and the player settles the rest.
                    return !elsewhere && old == CarLinkSource.Legacy;
                default:
                    return CarLinkSource.Strength(source) > CarLinkSource.Strength(old);
            }
        }

        /// <summary>
        /// The player's choice: it wins over everything the app learns. The number's car before, which the
        /// player said it is not, is not learned for it again on its own. True when something changed.
        /// </summary>
        public bool Choose(int ordinal, string carId)
        {
            if (string.IsNullOrWhiteSpace(carId)) return false;
            Ready();
            var old = CarOf(ordinal);
            var unblocked = blocked.Remove(Pair(ordinal, carId));
            var changed = Learn(ordinal, carId, CarLinkSource.Manual);
            if (changed && old != null && old != carId) Block(ordinal, old);
            return changed || unblocked;
        }

        /// <summary>The player says the number is not that car: the link goes and is never learned on its own again.</summary>
        public bool Forget(int ordinal)
        {
            var car = CarOf(ordinal);
            if (car == null) return false;
            Ready();
            cars.Remove(Key(ordinal));
            sources.Remove(Key(ordinal));
            Block(ordinal, car);
            return true;
        }

        private void Block(int ordinal, string carId)
        {
            var pair = Pair(ordinal, carId);
            if (!blocked.Contains(pair)) blocked.Add(pair);
        }

        /// <summary>
        /// The car each number's downloaded tunes point to, when the proof holds (2026-12-11): the number's
        /// tunes are the same tunes (<see cref="TuneNames.SameTune(string, string)"/>, same creator) as the
        /// site's tunes of one car only; each of those tunes of the save is under that number only; and each
        /// of those site tunes is on that car only. Tuners reuse names on many cars, so a name on two
        /// numbers or on two cars proves nothing.
        /// </summary>
        public static Dictionary<int, string> SaveGuesses(IEnumerable<SavedTune> saved, TuneCatalog catalog)
        {
            var site = catalog.tunes
                .Where(t => !string.IsNullOrWhiteSpace(t.car))
                .GroupBy(t => ScreenParser.Normalize(t.tunerName ?? ""))
                .Where(g => g.Key.Length > 0)
                .ToDictionary(g => g.Key, g => g.Select(t => (car: t.car, name: TuneNames.Parse(t.name))).ToList());
            var mine = saved
                .Where(t => t.Creator.Trim().Length > 0 && t.Name.Trim().Length > 0)
                .Select(t => (ordinal: t.Ordinal, creator: ScreenParser.Normalize(t.Creator), name: TuneNames.Parse(t.Name)))
                .ToList();
            var sameCreator = mine.GroupBy(t => t.creator).ToDictionary(g => g.Key, g => g.ToList());
            var guesses = new Dictionary<int, string>();
            foreach (var number in mine.GroupBy(t => t.ordinal).OrderBy(g => g.Key))
            {
                var found = new HashSet<string>();
                var proof = true;
                foreach (var tune in number)
                {
                    if (!site.TryGetValue(tune.creator, out var theirs)) continue;
                    var matches = theirs.Where(s => TuneNames.SameTune(s.name, tune.name)).ToList();
                    if (matches.Count == 0) continue;
                    foreach (var m in matches) found.Add(m.car);
                    // The same tune under another number of the save.
                    if (sameCreator[tune.creator].Any(o => o.ordinal != number.Key && TuneNames.SameTune(o.name, tune.name))) proof = false;
                    // The same site tune on another car.
                    if (matches.Any(m => theirs.Any(s => s.car != m.car && TuneNames.SameTune(s.name, m.name)))) proof = false;
                }
                if (proof && found.Count == 1) guesses[number.Key] = found.First();
            }
            return guesses;
        }

        /// <summary>
        /// Guesses the numbers with no link from the downloaded tunes the site lists (<see cref="SaveGuesses"/>),
        /// the weakest source, except a guess the number's own laps contradict (<paramref name="check"/>,
        /// 2026-12-12). True when something was learned.
        /// </summary>
        public bool LearnFromSave(IEnumerable<SavedTune> saved, TuneCatalog catalog, LinkCheck? check = null)
        {
            var learned = false;
            foreach (var guess in SaveGuesses(saved, catalog))
                if (CarOf(guess.Key) == null && (check == null || !check.Doubtful(guess.Key, guess.Value)))
                    learned |= Learn(guess.Key, guess.Value, CarLinkSource.Save);
            return learned;
        }

        /// <summary>A container written this close to now was just rewritten (applying or downloading a tune writes it).</summary>
        public static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(120);

        /// <summary>The fresh container must be this much newer than the others to tell them apart.</summary>
        public static readonly TimeSpan FreshLead = TimeSpan.FromSeconds(10);

        /// <summary>
        /// The tunes screen names a car and shows one tune, with its name and creator (the owner's idea,
        /// 2026-12-11). The numbers whose downloaded tunes are that tune may be that car, except a number
        /// proven to be another car (by the player, the tunes screen or driving off), and a number whose car
        /// the site lists with that same tune (the container is that car's own copy). One left is that car;
        /// with several, the container the game just rewrote decides (<paramref name="now"/>, the folders'
        /// local time). A car has one number: once its number is proven, the screen only confirms it, and
        /// never moves the car to another (the same panel shows tunes only browsed, and tuners reuse names
        /// on many cars). Until 2026-12-11 numbers that already had a car were skipped, so a wrong guess was
        /// never corrected. True when something was learned.
        /// </summary>
        /// <param name="catalog">The site's tunes, to tell another car's own copy of the tune; null skips that check.</param>
        public bool LearnFromTuneScreen(IEnumerable<SavedTune> saved, string carId, string? tuneName, string? creator, DateTime now,
                                        TuneCatalog? catalog = null)
        {
            if (string.IsNullOrWhiteSpace(carId) || string.IsNullOrWhiteSpace(tuneName) || string.IsNullOrWhiteSpace(creator)) return false;
            var shown = TuneNames.Parse(tuneName);
            var matching = saved.Where(t => Gamertag.Same(t.Creator, creator) && TuneNames.SameTune(TuneNames.Parse(t.Name), shown)).ToList();
            var numbers = matching.Select(t => t.Ordinal).Distinct().OrderBy(o => o).ToList();
            if (numbers.Count == 0) return false;
            var proven = ProvenOrdinalOf(carId);
            if (proven != null) return numbers.Contains(proven.Value) && Learn(proven.Value, carId, CarLinkSource.Screen);
            var open = numbers.Where(o => MayBe(o, carId, creator!, shown, catalog)).ToList();
            if (open.Count == 0) return false;
            if (open.Count == 1) return Learn(open[0], carId, CarLinkSource.Screen);
            var latest = open
                .Select(o => (ordinal: o, at: matching.Where(t => t.Ordinal == o).Max(t => t.WrittenAt)))
                .OrderByDescending(x => x.at)
                .ToList();
            var newest = latest[0];
            return (now - newest.at).Duration() <= FreshFor && latest.Skip(1).All(x => newest.at - x.at > FreshLead)
                   && Learn(newest.ordinal, carId, CarLinkSource.Screen);
        }

        /// <summary>A number of the car proven by the player, the tunes screen or driving off (the strongest), or null.</summary>
        private int? ProvenOrdinalOf(string carId)
        {
            var ordinal = OrdinalOf(carId);
            return ordinal != null && IsConfirmed(ordinal.Value) ? ordinal : null;
        }

        /// <summary>
        /// Whether a number holding the tune on screen may be <paramref name="carId"/>: it has no car, or this
        /// one, or a guess the site does not back with that same tune.
        /// </summary>
        private bool MayBe(int ordinal, string carId, string creator, TuneNames.Parsed shown, TuneCatalog? catalog)
        {
            var car = CarOf(ordinal);
            if (car == null || car == carId) return true;
            if (IsConfirmed(ordinal)) return false;
            return catalog == null
                   || !catalog.TunesFor(car).Any(t => Gamertag.Same(t.tunerName, creator) && TuneNames.SameTune(TuneNames.Parse(t.name), shown));
        }

        /// <summary>The file comes from before a clean-up step: <see cref="CleanUp"/> has more to do.</summary>
        public bool NeedsCleanUp => version < CurrentVersion;

        /// <summary>
        /// The one-time clean-ups, in order, each once: a file of version 1 needs the save
        /// (<paramref name="saveRead"/>) for the first, and the next waits for the player's laps
        /// (<paramref name="check"/>, <see cref="DropDoubtful"/>); a file of version 2 never runs the first
        /// again. True when a step ran.
        /// </summary>
        /// <param name="dropped">Filled with the links the second step removed, for the log.</param>
        public bool CleanUp(IEnumerable<SavedTune> saved, TuneCatalog catalog, LinkCheck? check = null, bool saveRead = true,
                            List<CarLink>? dropped = null)
        {
            if (!NeedsCleanUp) return false;
            Ready();
            var ran = false;
            if (version < 2)
            {
                if (!saveRead) return false;
                CleanUpSources(saved, catalog);
                version = 2;
                ran = true;
            }
            if (version < 3 && check != null)
            {
                var gone = DropDoubtful(check);
                dropped?.AddRange(gone);
                version = 3;
                ran = true;
            }
            return ran;
        }

        /// <summary>
        /// Version 3 (2026-12-12): the legacy links (no proof at all) the number's own laps contradict
        /// (<see cref="LinkCheck"/>) go. They are not blocked: a proof (the tunes screen, a pick, driving
        /// off, the player) may still make them. Proven links stay: the screen showed the car. A save guess
        /// stays too (review of 2026-12-12): since 2026-12-11 it is the same tune by the same creator, listed
        /// on that car only, and the guessing would never make it again; the races box only leaves its name
        /// out while the laps contradict it.
        /// </summary>
        public List<CarLink> DropDoubtful(LinkCheck check)
        {
            Ready();
            var gone = Links().Where(l => l.Source == CarLinkSource.Legacy && check.Doubtful(l.Ordinal, l.CarId)).ToList();
            foreach (var link in gone)
            {
                cars.Remove(Key(link.Ordinal));
                sources.Remove(Key(link.Ordinal));
            }
            return gone;
        }

        /// <summary>
        /// Version 2, once, for a file of version 1 (2026-12-11), with the save and the catalog at hand: every
        /// link with no source becomes legacy; a car on several legacy numbers keeps the one the save proves
        /// (<see cref="SaveGuesses"/>), when only one does; a legacy link the save contradicts (its tunes
        /// prove another car) goes; a legacy link the save proves becomes a save guess. Links with no proof
        /// stay legacy, for the tunes screen, driving off or the player to settle. Links this version made
        /// before the clean-up could run (the player's choice) are left alone. An older version wrote cars
        /// on two or three numbers, and links from names alike only in part.
        /// </summary>
        private void CleanUpSources(IEnumerable<SavedTune> saved, TuneCatalog catalog)
        {
            var guesses = SaveGuesses(saved, catalog);
            string? Guess(string key) =>
                int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var o) && guesses.TryGetValue(o, out var car) ? car : null;
            foreach (var key in cars.Keys.ToList()) sources[key] = SourceOfKey(key);
            bool Legacy(string key) => sources[key] == CarLinkSource.Legacy;
            foreach (var car in cars.GroupBy(p => p.Value).Where(g => g.Count() > 1).ToList())
            {
                var proven = car.Where(p => Guess(p.Key) == car.Key).Select(p => p.Key).ToList();
                if (proven.Count != 1) continue;
                foreach (var p in car.Where(p => p.Key != proven[0] && Legacy(p.Key)).ToList())
                {
                    cars.Remove(p.Key);
                    sources.Remove(p.Key);
                }
            }
            // A save guess proves its number's tunes match one car only, so none matches the car linked.
            foreach (var p in cars.ToList())
            {
                var guess = Guess(p.Key);
                if (guess == null || !Legacy(p.Key)) continue;
                if (guess == p.Value)
                {
                    sources[p.Key] = CarLinkSource.Save;
                }
                else
                {
                    cars.Remove(p.Key);
                    sources.Remove(p.Key);
                }
            }
            foreach (var key in sources.Keys.Where(k => !cars.ContainsKey(k)).ToList()) sources.Remove(key);
        }

        /// <summary>Copies the file to <paramref name="backup"/> before its clean-up, once: an existing copy is kept.</summary>
        public static void KeepOldFile(string file, string backup)
        {
            if (File.Exists(backup) || !File.Exists(file)) return;
            File.Copy(file, backup);
        }
    }

    /// <summary>The same player's name, allowing the letters the OCR mixes up ("KIZ Bard" is "K1Z Bard").</summary>
    public static class Gamertag
    {
        public static bool Same(string? a, string? b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            var x = TuneCatalog.Squash(a!.TrimEnd('♛', ' '));
            return x.Length > 0 && x == TuneCatalog.Squash(b!.TrimEnd('♛', ' '));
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
        /// <summary>
        /// The link of the number to <see cref="Name"/> is proven (the player, the tunes screen or driving
        /// off); false for a guess (a tune's name, or a link from before 2026-12-11), which the box marks
        /// with a "?". True for a car made up by hand (the examples).
        /// </summary>
        public bool Confirmed = true;
        /// <summary>Where the link came from (<see cref="CarLinkSource"/>), for the card's pill (2026-12-19); null without a name, or made up by hand.</summary>
        public string? Source;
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
            if (car != null)
            {
                info.Name = WithYear(car);
                info.Confirmed = garage.Ordinals.IsConfirmed(ordinal);
                info.Source = garage.Ordinals.SourceOf(ordinal);
            }
            var tune = garage.Applied(ordinal);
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
