using System;
using System.IO;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// The site's public data (ADR-0025, item 4): /data/browse.json, the same file the site's tune
    /// browser uses, already without pending sources and opted-out tuners. Downloaded when the app
    /// opens and kept on this PC, so it works offline with the last copy.
    /// </summary>
    internal sealed class CatalogStore
    {
        public const string Url = "https://forzapaddock.racing/data/browse.json";

        private static string CacheFile => Path.Combine(Paths.Local, "browse.json");

        private volatile TuneCatalog? _catalog;

        public TuneCatalog? Catalog => _catalog;

        /// <summary>When the copy in use was downloaded (local time), or null.</summary>
        public DateTime? UpdatedAt { get; private set; }

        /// <summary>Loads the last copy, then fetches a newer one in the background.</summary>
        public void Start()
        {
            var thread = new Thread(() =>
            {
                Load();
                Refresh();
            }) { IsBackground = true, Name = "Site data" };
            thread.Start();
        }

        /// <summary>The last copy, or a fresh download when there is none (for --ocr).</summary>
        public TuneCatalog? LoadNow()
        {
            Load();
            if (_catalog == null) Refresh();
            return _catalog;
        }

        private void Load()
        {
            var text = Paths.ReadText(CacheFile);
            var catalog = text == null ? null : Parse(text);
            if (catalog == null) return;
            _catalog = catalog;
            UpdatedAt = File.GetLastWriteTime(CacheFile);
        }

        private void Refresh()
        {
            var text = SiteData.Download(Url, CacheFile);
            var catalog = text == null ? null : Parse(text);
            if (catalog == null) return;
            Paths.WriteText(CacheFile, text!);
            _catalog = catalog;
            UpdatedAt = DateTime.Now;
        }

        /// <summary>The catalog in a browse.json text, or null when it is not one.</summary>
        public static TuneCatalog? Parse(string text)
        {
            var catalog = Json.Read<TuneCatalog>(text);
            return catalog != null && catalog.cars.Count > 0 ? catalog : null;
        }
    }
}
