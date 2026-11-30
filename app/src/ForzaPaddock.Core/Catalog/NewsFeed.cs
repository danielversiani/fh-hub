using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Catalog
{
#pragma warning disable IDE1006 // JSON names, as the site's /data/news.json writes them (src/pages/data/news.json.ts)
    /// <summary>A label as the source writes it; <see cref="tier"/> when it is Noa Miyako's scale.</summary>
    [DataContract]
    public sealed class NewsChip
    {
        [DataMember] public string label = "";
        [DataMember] public string? tier;
    }

    /// <summary>One update of a reference list: a car that moved, entered or left, or a tune added.</summary>
    [DataContract]
    public sealed class NewsEntry
    {
        /// <summary>Day of the update (YYYY-MM-DD).</summary>
        [DataMember] public string date = "";
        /// <summary>tier-up, tier-down, new-entry, new-car, list-added, list-removed, tune-added, tune-removed, tune-update.</summary>
        [DataMember] public string kind = "";
        [DataMember] public string car = "";
        [DataMember] public string carName = "";
        [DataMember] public string? cls;
        [DataMember] public string? surface;
        [DataMember] public NewsChip? before;
        [DataMember] public NewsChip? after;
        [DataMember] public string? tuners;
        [DataMember] public string? code;

        /// <summary>The day, or null when the text is not one.</summary>
        public DateTime? Day =>
            DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;

        /// <summary>Up, down or out: how the row is coloured.</summary>
        public NewsDirection Direction
        {
            get
            {
                switch (kind)
                {
                    case "tier-up": return NewsDirection.Up;
                    case "tier-down":
                    case "list-removed":
                    case "tune-removed": return NewsDirection.Down;
                    case "tune-update": return NewsDirection.Changed;
                    default: return NewsDirection.New;
                }
            }
        }
    }

    public enum NewsDirection
    {
        New,
        Up,
        Down,
        Changed,
    }

    /// <summary>The updates of one reference list, newest first.</summary>
    [DataContract]
    public sealed class NewsSource
    {
        [DataMember] public string id = "";
        [DataMember] public string name = "";
        [DataMember] public string url = "";
        /// <summary>When the list last changed (ISO), or null.</summary>
        [DataMember] public string? checkedAt;
        [DataMember] public List<NewsEntry> items = new List<NewsEntry>();

        public DateTime? CheckedAt =>
            DateTime.TryParse(checkedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : (DateTime?)null;
    }

    /// <summary>
    /// What changed in the community's reference lists (the site's home page), from
    /// https://forzapaddock.racing/data/news.json: already without pending sources and opted-out tuners.
    /// </summary>
    [DataContract]
    public sealed class NewsFeed
    {
        [DataMember] public string generatedAt = "";
        [DataMember] public List<NewsSource> sources = new List<NewsSource>();
#pragma warning restore IDE1006

        /// <summary>When the site built it (UTC), or null.</summary>
        public DateTime? GeneratedAt =>
            DateTime.TryParse(generatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : (DateTime?)null;
    }
}
