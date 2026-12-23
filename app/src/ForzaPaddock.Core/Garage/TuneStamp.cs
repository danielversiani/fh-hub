using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Garage
{
    /// <summary>
    /// The one identity of a tune (ADR-0042): the same for the laps, the records, the rev counter's curve and the notes. The
    /// id comes from the creator and the name, as the notes' key (<see cref="CarNotes.TuneKey"/>), so a tune downloaded again
    /// is the same tune. The creator's name is not in it: laps can be exported.
    /// </summary>
    public sealed class TuneStamp
    {
        public TuneStamp(int ordinal, string id, string name, bool sure)
        {
            Ordinal = ordinal;
            Id = id;
            Name = name;
            Sure = sure;
        }

        /// <summary>The car number the tune is for.</summary>
        public int Ordinal { get; }
        /// <summary>Eight hexadecimal characters.</summary>
        public string Id { get; }
        /// <summary>The tune's name, as the game shows it.</summary>
        public string Name { get; }
        /// <summary>The app saw the game write this tune before the drive, or knows this build has it; false for the likeliest one.</summary>
        public bool Sure { get; }

        public static string IdOf(string creator, string name)
        {
            // FNV-1a, 32 bits: only to tell one car's tunes apart.
            var hash = 2166136261u;
            foreach (var c in CarNotes.TuneKey(creator, name))
            {
                hash = unchecked((hash ^ (c & 0xffu)) * 16777619u);
                hash = unchecked((hash ^ (uint)(c >> 8)) * 16777619u);
            }
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        public static bool IsId(string? id) => id != null && id.Length == 8 && id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        public static TuneStamp? Of(SavedTune? tune, bool sure) =>
            tune == null || tune.Name.Trim().Length == 0 ? null : new TuneStamp(tune.Ordinal, IdOf(tune.Creator, tune.Name), tune.Name.Trim(), sure);
    }

    /// <summary>
    /// Which tune is on which build of a car (ADR-0042). The owner has several copies of some cars, one tune each, and the
    /// game's telemetry sends no tune: it sends the PI, drivetrain, cylinders and max rpm (the build,
    /// <see cref="Speedo.EngineCurve.KeyOf"/>). When the game writes a tune just before a drive, that build has that tune; from
    /// then on the build names it, whichever tune was written last. Kept in tune-builds.json with the containers' names only
    /// (car number and date).
    /// </summary>
    [DataContract]
    public sealed class TuneBuilds
    {
        public const string FileName = "tune-builds.json";
        /// <summary>A tune written at most this long before the drive is the one driven.</summary>
        public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(20);
        /// <summary>This many containers written within <see cref="BulkSpan"/> are a copy of the save (a restore, a sync), not tunes used.</summary>
        public const int Bulk = 12;
        public static readonly TimeSpan BulkSpan = TimeSpan.FromMinutes(2);

#pragma warning disable IDE1006 // JSON names
        /// <summary>Build key → the container's name and when the link was made (UTC).</summary>
        [DataMember(Order = 1)] public Dictionary<string, TuneBuild> builds = new Dictionary<string, TuneBuild>();
        /// <summary>The name of each tune laps were driven with, by <see cref="TuneStamp.Id"/>: the lists still name it once it is deleted in the game.</summary>
        [DataMember(Order = 2)] public Dictionary<string, string> names = new Dictionary<string, string>();
#pragma warning restore IDE1006

        /// <summary>
        /// Marks the containers whose time says nothing (<see cref="SavedTune.Copied"/>): the owner's save was put back on
        /// 2026-12-22, and 772 of its 774 tunes got the hour of the copy, so "the last one written" named the wrong tune.
        /// </summary>
        public static void MarkCopies(IReadOnlyList<SavedTune> saved)
        {
            var byTime = saved.OrderBy(t => t.WrittenAt).ToList();
            foreach (var t in byTime) t.Copied = false;
            var from = 0;
            for (var to = 0; to < byTime.Count; to++)
            {
                while (byTime[to].WrittenAt - byTime[from].WrittenAt > BulkSpan) from++;
                if (to - from + 1 < Bulk) continue;
                for (var i = to; i >= from && !byTime[i].Copied; i--) byTime[i].Copied = true;
            }
        }

        /// <summary>
        /// The tune on a car driven with this build, and whether the app is sure of it; null when the car has none saved, or
        /// when every one is known to be on another build.
        /// </summary>
        public SavedTune? Resolve(IEnumerable<SavedTune> saved, int ordinal, string? build, DateTime now, out bool sure)
        {
            sure = false;
            var tunes = saved.Where(t => t.Ordinal == ordinal).OrderByDescending(t => t.UsedAt).ThenByDescending(t => t.SavedAt).ToList();
            if (tunes.Count == 0) return null;
            if (string.IsNullOrEmpty(build)) return tunes[0];
            var newest = tunes[0];
            // Written just now (never a copy of the save): the tune just put on the car.
            // And not one already driven on another build since: the player took another copy of the car.
            var fresh = !newest.Copied && now - newest.WrittenAt <= Fresh && newest.WrittenAt - now <= TimeSpan.FromMinutes(1)
                && !builds.Any(b => b.Key != build && b.Value.folder == newest.Folder && b.Value.At.AddSeconds(1) >= newest.WrittenAt);
            if (builds.TryGetValue(build!, out var link))
            {
                var known = tunes.Find(t => t.Folder == link.folder);
                if (known != null && !(fresh && newest.Folder != known.Folder && newest.WrittenAt > link.At))
                {
                    sure = true;
                    return known;
                }
            }
            if (fresh)
            {
                sure = true;
                return newest;
            }
            // A tune known to be on another build of this car is not on this one.
            var elsewhere = new HashSet<string>(builds.Where(b => b.Key != build).Select(b => b.Value.folder), StringComparer.Ordinal);
            return tunes.Find(t => !elsewhere.Contains(t.Folder));
        }

        /// <summary>
        /// Remembers the tune driven when it is sure; true when that is new. A tune is one build: put on again after its parts
        /// changed, it leaves the build it had.
        /// </summary>
        public bool Learn(string build, SavedTune tune, bool sure, DateTime now)
        {
            if (!sure || build.Length == 0) return false;
            if (builds.TryGetValue(build, out var link) && link.folder == tune.Folder) return false;
            foreach (var other in builds.Where(b => b.Value.folder == tune.Folder).Select(b => b.Key).ToList()) builds.Remove(other);
            builds[build] = new TuneBuild { folder = tune.Folder, at = now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) };
            return true;
        }

        /// <summary>
        /// The tune of a copy of the car seen in the garage by its PI: the one of the build with that PI (the last used of
        /// several), else the likeliest one that is not known to be on a build with another PI.
        /// </summary>
        public SavedTune? OfCard(IEnumerable<SavedTune> saved, int ordinal, int pi)
        {
            var start = ordinal.ToString(CultureInfo.InvariantCulture) + "/" + pi.ToString(CultureInfo.InvariantCulture) + "/";
            var here = new HashSet<string>(builds.Where(b => b.Key.StartsWith(start, StringComparison.Ordinal)).Select(b => b.Value.folder), StringComparer.Ordinal);
            var elsewhere = new HashSet<string>(builds.Values.Select(b => b.folder), StringComparer.Ordinal);
            var tunes = saved.Where(t => t.Ordinal == ordinal).OrderByDescending(t => t.UsedAt).ThenByDescending(t => t.SavedAt).ToList();
            return tunes.Find(t => here.Contains(t.Folder)) ?? tunes.Find(t => !elsewhere.Contains(t.Folder));
        }

        [OnDeserialized]
        private void Fix(StreamingContext context)
        {
            builds ??= new Dictionary<string, TuneBuild>();
            names ??= new Dictionary<string, string>();
            foreach (var bad in builds.Where(b => b.Value?.folder == null).Select(b => b.Key).ToList()) builds.Remove(bad);
        }
    }

    [DataContract]
    public sealed class TuneBuild
    {
#pragma warning disable IDE1006 // JSON names
        [DataMember(Order = 1)] public string folder = "";
        /// <summary>When it was learned (local time, as the containers' times).</summary>
        [DataMember(Order = 2)] public string at = "";
#pragma warning restore IDE1006

        public DateTime At => DateTime.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : DateTime.MinValue;
    }
}
