using System;
using System.IO;
using System.Text;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The licences the app carries inside (ADR-0032), shown in Settings › About: the project's own
    /// (PolyForm Noncommercial 1.0.0) and those of the parts that come from other projects. The
    /// files are embedded by the project file; a build without one of them falls back to a link.
    /// </summary>
    internal static class Licences
    {
        public const string RepoUrl = "https://github.com/danielversiani/fh-hub";
        public const string LicenceUrl = RepoUrl + "/blob/main/LICENSE.md";
        public const string NoticesUrl = RepoUrl + "/blob/main/app/THIRD_PARTY_NOTICES.md";

        /// <summary>The project's licence: the LICENSE.md of the repository.</summary>
        public static string Project() =>
            Read("ForzaPaddock.licenses.LICENSE.md") ?? T.Get("about.licence.missing") + Environment.NewLine + LicenceUrl;

        /// <summary>The notices file, then the full text of each licence of a part the app carries.</summary>
        public static string ThirdParty()
        {
            var text = new StringBuilder();
            // The notices file is in Portuguese, like the project's docs: an English player is told so first.
            if (!T.Portuguese) text.AppendLine(T.Get("about.thirdparty.language")).AppendLine();
            text.AppendLine(Read("ForzaPaddock.licenses.notices.md") ?? T.Get("about.licence.missing") + Environment.NewLine + NoticesUrl);
            Section(text, "three.js", "ForzaPaddock.licenses.three.txt");
            Section(text, "SkiaSharp — LICENSE.txt", "ForzaPaddock.licenses.skiasharp.txt");
            Section(text, "SkiaSharp — THIRD-PARTY-NOTICES.txt", "ForzaPaddock.licenses.skiasharp-notices.txt");
            Section(text, "Microsoft WebView2 SDK — LICENSE.txt", "ForzaPaddock.licenses.webview2.txt");
            Section(text, "Microsoft WebView2 SDK — NOTICE.txt", "ForzaPaddock.licenses.webview2-notice.txt");
            Section(text, "Barlow — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL.txt");
            Section(text, "Rajdhani — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-Rajdhani.txt");
            Section(text, "Orbitron — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-Orbitron.txt");
            Section(text, "Oswald — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-Oswald.txt");
            Section(text, "Saira — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-Saira.txt");
            Section(text, "Big Shoulders Display — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-BigShoulders.txt");
            Section(text, "Doto — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-Doto.txt");
            Section(text, "Barlow Condensed — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-BarlowCondensed.txt");
            Section(text, "Space Mono — SIL Open Font License 1.1", "ForzaPaddock.fonts.OFL-SpaceMono.txt");
            return text.ToString();
        }

        private static void Section(StringBuilder text, string title, string resource)
        {
            var body = Read(resource);
            if (body == null) return;
            text.AppendLine();
            text.AppendLine(new string('=', 72));
            text.AppendLine(title);
            text.AppendLine(new string('=', 72));
            text.AppendLine();
            text.AppendLine(body.TrimEnd());
        }

        private static string? Read(string resource)
        {
            using (var stream = typeof(Licences).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
            }
        }
    }
}
