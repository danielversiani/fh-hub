using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// What changed in the reference lists, as the site's home page shows it (ADR-0025, item 4):
    /// /data/news.json, built with the site. Downloaded when the app opens and again when the home
    /// page is shown after an hour; the last copy stays on this PC for when there is no internet.
    /// </summary>
    internal sealed class NewsStore
    {
        public const string Url = "https://forzapaddock.racing/data/news.json";

        private static string CacheFile => Path.Combine(Paths.Local, "news.json");

        private volatile NewsFeed? _feed;
        private int _busy;
        private DateTime _asked = DateTime.MinValue;

        public NewsFeed? Feed => _feed;

        /// <summary>True while the site is being asked.</summary>
        public bool Busy => _busy != 0;

        /// <summary>Raised (on a background thread) when a feed is loaded or the site was asked.</summary>
        public event Action? Changed;

        /// <summary>Loads the last copy, then asks the site in the background.</summary>
        public void Start() => Run(load: true);

        /// <summary>Asks the site again when the last time was longer ago than <paramref name="age"/>.</summary>
        public void RefreshIfOld(TimeSpan age)
        {
            if (DateTime.UtcNow - _asked > age) Run(load: false);
        }

        /// <summary>A feed from a file, nothing downloaded (--preview).</summary>
        public void Use(NewsFeed? feed)
        {
            _feed = feed;
            Changed?.Invoke();
        }

        /// <summary>The feed in a news.json text, or null when it is not one.</summary>
        public static NewsFeed? Parse(string text)
        {
            var feed = Json.Read<NewsFeed>(text);
            return feed != null && feed.sources != null ? feed : null;
        }

        private void Run(bool load)
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            _asked = DateTime.UtcNow;
            var thread = new Thread(() =>
            {
                try
                {
                    if (load)
                    {
                        var text = Paths.ReadText(CacheFile);
                        var cached = text == null ? null : Parse(text);
                        if (cached != null)
                        {
                            _feed = cached;
                            Changed?.Invoke();
                        }
                    }
                    var fresh = SiteData.Download(Url, CacheFile);
                    var feed = fresh == null ? null : Parse(fresh);
                    if (feed != null)
                    {
                        Paths.WriteText(CacheFile, fresh!);
                        _feed = feed;
                    }
                }
                finally
                {
                    _busy = 0;
                    Changed?.Invoke();
                }
            }) { IsBackground = true, Name = "Site news" };
            thread.Start();
        }
    }

    /// <summary>Downloads one of the site's public data files.</summary>
    internal static class SiteData
    {
        /// <summary>
        /// The file's text, or null when the copy at <paramref name="cacheFile"/> is current, there is
        /// no internet, or the site does not have it (yet).
        /// </summary>
        public static string? Download(string url, string cacheFile)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "ForzaPaddock-App/" + typeof(SiteData).Assembly.GetName().Version;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                request.Timeout = 20000;
                if (File.Exists(cacheFile)) request.IfModifiedSince = File.GetLastWriteTimeUtc(cacheFile);
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()!, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            catch (WebException)
            {
                // 304 (the copy on this PC is current), 404, or offline: the last copy goes on.
                return null;
            }
            catch (IOException)
            {
                return null;
            }
        }
    }
}
