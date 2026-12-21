using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ForzaPaddock.Core;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// Whether a newer version of the app is out (ADR-0025; the owner, 2026-12-03): the site's
    /// /data/app.json, built from the version of the latest release. Asked when the app opens and every
    /// few hours while it stays open, like the news: only the request goes out. The app never updates
    /// itself; the player downloads the new file.
    /// </summary>
    internal sealed class UpdateStore
    {
        public const string Url = "https://forzapaddock.racing/data/app.json";

        /// <summary>How often an app left open asks again.</summary>
        private static readonly TimeSpan Every = TimeSpan.FromHours(6);

        private static string CacheFile => Path.Combine(Paths.Local, "app.json");

        private volatile string? _latest;
        private volatile string? _oldest;
        private int _busy;
        private long _askedTicks = DateTime.MinValue.Ticks;

        /// <summary>This copy's version, as the build wrote it ("0.1.1-beta.2").</summary>
        public static string Current => Application.ProductVersion;

        /// <summary>The newest version the site knows of, or null before the first answer.</summary>
        public string? Latest => _latest;

        /// <summary>
        /// This copy's beta term today (2026-12-21, <see cref="BetaTerm"/>): never ending for the owner's edition or a final
        /// version; for a beta, 45 days from the day it was built, or over sooner when the site no longer accepts it.
        /// </summary>
        public BetaTerm.Verdict Term => TermOf(_oldest);

        /// <summary>The term with the site's last answer on disk, before the window opens (Program).</summary>
        public static BetaTerm.Verdict TermAtStart()
        {
            var text = Paths.ReadText(CacheFile);
            return TermOf(text == null ? null : AppVersion.OldestBetaFromSite(text));
        }

        private static BetaTerm.Verdict TermOf(string? oldest)
        {
            if (Edition.Owner) return new BetaTerm.Verdict(BetaTerm.State.None, int.MaxValue, false);
            return BetaTerm.Of(Current, BuiltOn, Today(), oldest);
        }

        /// <summary>The day this copy was built (the build writes it), or null when it is missing.</summary>
        public static DateTime? BuiltOn
        {
            get
            {
                foreach (var a in typeof(UpdateStore).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false))
                    if (a is System.Reflection.AssemblyMetadataAttribute m && m.Key == "BuiltOn"
                        && DateTime.TryParseExact(m.Value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day))
                        return day;
                return null;
            }
        }

        private static string DayFile => Path.Combine(Paths.Local, "beta-day.txt");

        /// <summary>Today, never before the latest day the app has seen (a clock turned back gives no more days); kept on disk.</summary>
        private static DateTime Today()
        {
            DateTime? seen = null;
            var text = Paths.ReadText(DayFile);
            if (text != null && DateTime.TryParseExact(text.Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)) seen = day;
            var today = BetaTerm.Today(DateTime.Now, seen);
            if (seen != today) Paths.WriteText(DayFile, today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            return today;
        }

        /// <summary>The newer version to download, or null when this copy is the newest.</summary>
        public string? Newer
        {
            get
            {
                var latest = _latest;
                return AppVersion.IsNewer(latest, Current) ? latest : null;
            }
        }

        /// <summary>Raised (on a background thread) when the answer may have changed.</summary>
        public event Action? Changed;

        /// <summary>Loads the last answer, then asks the site in the background.</summary>
        public void Start() => Run(load: true);

        /// <summary>Asks the site again when the last time was a few hours ago (the window's timer).</summary>
        public void RefreshIfOld()
        {
            if (DateTime.UtcNow.Ticks - Interlocked.Read(ref _askedTicks) > Every.Ticks) Run(load: false);
        }

        /// <summary>A version from a file, nothing downloaded (--preview).</summary>
        public void Use(string? latest)
        {
            _latest = latest;
            Changed?.Invoke();
        }

        private void Run(bool load)
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            Interlocked.Exchange(ref _askedTicks, DateTime.UtcNow.Ticks);
            var thread = new Thread(() =>
            {
                try
                {
                    if (load)
                    {
                        var text = Paths.ReadText(CacheFile);
                        var cached = text == null ? null : AppVersion.FromSite(text);
                        if (cached != null) _latest = cached;
                        if (text != null) _oldest = AppVersion.OldestBetaFromSite(text);
                    }
                    var fresh = SiteData.Download(Url, CacheFile);
                    var latest = fresh == null ? null : AppVersion.FromSite(fresh);
                    if (latest != null)
                    {
                        Paths.WriteText(CacheFile, fresh!);
                        _latest = latest;
                        _oldest = AppVersion.OldestBetaFromSite(fresh!);
                    }
                }
                finally
                {
                    _busy = 0;
                    Changed?.Invoke();
                }
            }) { IsBackground = true, Name = "App version" };
            thread.Start();
        }
    }
}
