using System;
using System.Globalization;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core
{
    /// <summary>
    /// The app's version numbers as the build writes them ("0.1.1-beta.2", "0.2.0"), compared the
    /// SemVer way: 0.1.1-beta.10 comes after 0.1.1-beta.2, and 0.1.1 (the final one) after every
    /// 0.1.1-beta. The app uses it to tell the player that a newer version is out (ADR-0025).
    /// </summary>
    public static class AppVersion
    {
        /// <summary>True when <paramref name="candidate"/> is later than <paramref name="current"/>; false when either is not a version.</summary>
        public static bool IsNewer(string? candidate, string? current) =>
            TryParse(candidate, out var a) && TryParse(current, out var b) && Compare(a, b) > 0;

        /// <summary>The version in the site's /data/app.json, or null when the text is not one.</summary>
        public static string? FromSite(string text)
        {
            var info = Json.Read<SiteAppInfo>(text);
            return info != null && TryParse(info.version, out _) ? info.version.Trim() : null;
        }

        /// <summary>
        /// The oldest beta the site still accepts (<see cref="BetaTerm"/>, 2026-12-21), or null when the text does not name one.
        /// </summary>
        public static string? OldestBetaFromSite(string text)
        {
            var info = Json.Read<SiteAppInfo>(text);
            return info?.oldestBeta != null && TryParse(info.oldestBeta, out _) ? info.oldestBeta.Trim() : null;
        }

        private static bool TryParse(string? text, out Parsed version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var s = text!.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            var plus = s.IndexOf('+');
            if (plus >= 0) s = s.Substring(0, plus);
            var dash = s.IndexOf('-');
            var core = dash >= 0 ? s.Substring(0, dash) : s;
            var pre = dash >= 0 ? s.Substring(dash + 1).Split('.') : new string[0];
            var parts = core.Split('.');
            if (parts.Length < 1 || parts.Length > 4) return false;
            var numbers = new int[4];
            for (var i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return false;
            foreach (var id in pre)
                if (id.Length == 0) return false;
            version = new Parsed(numbers, pre);
            return true;
        }

        private static int Compare(Parsed a, Parsed b)
        {
            for (var i = 0; i < 4; i++)
                if (a.Numbers[i] != b.Numbers[i]) return a.Numbers[i].CompareTo(b.Numbers[i]);
            // A final version comes after its betas.
            if (a.Pre.Length == 0 && b.Pre.Length == 0) return 0;
            if (a.Pre.Length == 0) return 1;
            if (b.Pre.Length == 0) return -1;
            for (var i = 0; i < Math.Min(a.Pre.Length, b.Pre.Length); i++)
            {
                var x = a.Pre[i];
                var y = b.Pre[i];
                var xNumber = int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var xn);
                var yNumber = int.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var yn);
                var c = xNumber && yNumber ? xn.CompareTo(yn)
                    : xNumber ? -1
                    : yNumber ? 1
                    : string.CompareOrdinal(x, y);
                if (c != 0) return Math.Sign(c);
            }
            return a.Pre.Length.CompareTo(b.Pre.Length);
        }

        private readonly struct Parsed
        {
            public Parsed(int[] numbers, string[] pre)
            {
                Numbers = numbers;
                Pre = pre;
            }

            public int[] Numbers { get; }
            public string[] Pre { get; }
        }
    }

    /// <summary>The site's /data/app.json: the version of the app's latest release.</summary>
    [DataContract]
    public sealed class SiteAppInfo
    {
#pragma warning disable IDE1006 // JSON names, written by src/pages/data/app.json.ts
        [DataMember] public string version = "";
        /// <summary>The oldest beta still accepted (2026-12-21): an older one stops (<see cref="BetaTerm"/>).</summary>
        [DataMember(IsRequired = false)] public string? oldestBeta;
#pragma warning restore IDE1006
    }
}
