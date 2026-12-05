using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ForzaPaddock.App
{
    /// <summary>
    /// Lets the single .exe carry WebView2 (the 3D view's browser): its managed DLLs are loaded from
    /// resources, and its native loader is written once to the player's LocalAppData.
    /// This class must not touch WebView2 types itself, so it can run before they are loaded.
    /// </summary>
    internal static class WebView2Host
    {
        private const string Prefix = "Microsoft.Web.WebView2";

        public static void InstallResolver()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                var name = new AssemblyName(args.Name).Name;
                if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal)) return null;
                var bytes = Resource("ForzaPaddock.lib." + name + ".dll");
                return bytes == null ? null : Assembly.Load(bytes);
            };
        }

        /// <summary>The folder holding WebView2Loader.dll for this process, written if needed.</summary>
        public static string LoaderFolder()
        {
            var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64"
                : Environment.Is64BitProcess ? "x64" : "x86";
            var version = typeof(WebView2Host).Assembly.GetName().Version.ToString();
            var folder = Path.Combine(Paths.Local, "webview2", version, arch);
            var file = Path.Combine(folder, "WebView2Loader.dll");
            var bytes = Resource("ForzaPaddock.loader." + arch + ".WebView2Loader.dll");
            if (bytes != null && (!File.Exists(file) || new FileInfo(file).Length != bytes.Length))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(file, bytes);
            }
            return folder;
        }

        /// <summary>The 3D page's script (built from src/telemetry3d by `pnpm app:viewer`).</summary>
        public static string ViewerScript()
        {
            var bytes = Resource("ForzaPaddock.viewer.js");
            return bytes == null ? "" : System.Text.Encoding.UTF8.GetString(bytes);
        }

        /// <summary>A text file the .exe carries (Data/routes.json, built by `pnpm app:routes`); null when missing.</summary>
        public static string? Text(string name)
        {
            var bytes = Resource(name);
            return bytes == null ? null : System.Text.Encoding.UTF8.GetString(bytes);
        }

        private static byte[]? Resource(string name)
        {
            using (var s = typeof(WebView2Host).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    return m.ToArray();
                }
            }
        }
    }
}
