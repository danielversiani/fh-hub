using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Lets the single .exe carry Skia, which draws the speedometers of light (ADR-0040): its managed DLLs are loaded from
    /// resources, and its native one is written once to the player's LocalAppData, as with WebView2. This class must not
    /// touch Skia's types outside <see cref="Try"/>, so it can run before they are loaded.
    /// </summary>
    internal static class SkiaHost
    {
        /// <summary>Goes into the native file's folder: another version of the library never meets an old file.</summary>
        private const string Version = "3.119.4";

        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal)
        {
            "SkiaSharp", "System.Memory", "System.Buffers", "System.Numerics.Vectors", "System.Runtime.CompilerServices.Unsafe",
        };

        private static readonly object Lock = new object();
        private static readonly Dictionary<string, Assembly?> Loaded = new Dictionary<string, Assembly?>(StringComparer.Ordinal);
        private static bool? _ready;

        public static void InstallResolver()
        {
            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
            {
                var name = new AssemblyName(args.Name).Name;
                if (name == null || !Names.Contains(name)) return null;
                lock (Loaded)
                {
                    // The same object every time: loaded twice, its types would not match each other.
                    if (Loaded.TryGetValue(name, out var known)) return known;
                    var bytes = Resource("ForzaPaddock.lib." + name + ".dll");
                    return Loaded[name] = bytes == null ? null : Assembly.Load(bytes);
                }
            };
        }

        /// <summary>
        /// Skia is here and draws. False on a 32-bit or ARM Windows, whose native file the app does not carry, or when it
        /// cannot be written or loaded: the speedometers of light then show as another model.
        /// </summary>
        public static bool Ready
        {
            get
            {
                if (_ready.HasValue) return _ready.Value;
                lock (Lock)
                {
                    if (_ready.HasValue) return _ready.Value;
                    var ready = false;
                    try
                    {
                        ready = LoadNative() && Try();
                    }
                    catch (Exception)
                    {
                        // Whatever keeps it from loading (a blocked folder, a broken file): the fallback draws.
                    }
                    _ready = ready;
                    return ready;
                }
            }
        }

        private static bool LoadNative()
        {
            if (RuntimeInformation.ProcessArchitecture != Architecture.X64) return false;
            var folder = Path.Combine(Paths.Local, "skia", Version, "x64");
            var file = Path.Combine(folder, "libSkiaSharp.dll");
            var packed = Resource("ForzaPaddock.native.x64.libSkiaSharp.dll.gz");
            if (packed == null) return false;
            // The last four bytes of a gzip say how long the file inside is.
            var length = BitConverter.ToUInt32(packed, packed.Length - 4);
            var written = !File.Exists(file) || new FileInfo(file).Length != length;
            if (written) Write(packed, folder, file);
            // Loaded by its full path, so Skia's own calls by name find this one already there.
            if (LoadLibrary(file) != IntPtr.Zero) return true;
            if (written) return false;
            // The one that was there is damaged: written again, once.
            Write(packed, folder, file);
            return LoadLibrary(file) != IntPtr.Zero;
        }

        private static void Write(byte[] packed, string folder, string file)
        {
            Directory.CreateDirectory(folder);
            // Beside it first, and on the disk for sure: a copy cut short, by the power too, never takes its name.
            var part = file + "." + Guid.NewGuid().ToString("N") + ".part";
            using (var from = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            using (var to = File.Create(part))
            {
                from.CopyTo(to);
                to.Flush(true);
            }
            if (File.Exists(file)) File.Delete(file);
            File.Move(part, file);
        }

        /// <summary>One dot drawn, to know it works. Apart, so nothing of Skia is touched before the native file is loaded.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Try()
        {
            using (var layer = new Layer(2, 2))
            {
                layer.C.FillStyle = "#ffffff";
                layer.C.FillRect(0, 0, 2, 2);
                return Marshal.ReadInt32(layer.Pixels) == -1;
            }
        }

        private static byte[]? Resource(string name)
        {
            using (var s = typeof(SkiaHost).Assembly.GetManifestResourceStream(name))
            {
                if (s == null) return null;
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    return m.ToArray();
                }
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);
    }
}
