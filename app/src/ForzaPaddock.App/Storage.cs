using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;
using Microsoft.Win32;

namespace ForzaPaddock.App
{
    /// <summary>Where the app keeps its files: only on this PC, in the player's AppData.</summary>
    internal static class Paths
    {
        public static readonly string Root =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForzaPaddock");

        public static string Settings => Path.Combine(Root, "settings.json");
        public static string Presets => Path.Combine(Root, "presets");
        public static string References => Path.Combine(Root, "references");
        public static string Laps => Path.Combine(Root, "laps");

        /// <summary>Machine-local, not roaming: the 3D view's browser data and its loader DLL.</summary>
        public static readonly string Local =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ForzaPaddock");

        /// <summary>Writes through a temporary file, so a crash never leaves half a file.</summary>
        public static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static string? ReadText(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }
    }

    [DataContract]
    internal sealed class AppSettings
    {
        [DataMember(Order = 1)] public int ListenPort = 5300;
        [DataMember(Order = 2)] public int RelayPort;
        [DataMember(Order = 3)] public string PresetName = "";
        [DataMember(Order = 4)] public bool LoadPresetOnStart;
        [DataMember(Order = 5)] public bool OnlyWithGameInFront = true;

        public static AppSettings Load()
        {
            var text = Paths.ReadText(Paths.Settings);
            var s = text == null ? null : Json.Read<AppSettings>(text);
            return s ?? new AppSettings();
        }

        public void Save() => Paths.WriteText(Paths.Settings, Json.Write(this));
    }

    /// <summary>The presets, one JSON file each.</summary>
    internal static class PresetStore
    {
        public static List<Preset> LoadAll()
        {
            var list = new List<Preset>();
            if (Directory.Exists(Paths.Presets))
            {
                foreach (var file in Directory.GetFiles(Paths.Presets, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    var text = Paths.ReadText(file);
                    var preset = text == null ? null : Json.Read<Preset>(text);
                    if (preset != null && preset.Name.Length > 0) list.Add(preset);
                }
            }
            if (list.Count == 0)
            {
                var first = Preset.Default(T.Get("preset.default"));
                Save(first);
                list.Add(first);
            }
            return list;
        }

        public static void Save(Preset preset)
        {
            foreach (var b in preset.Boxes) b.Clamp();
            Paths.WriteText(FileOf(preset.Name), Json.Write(preset));
        }

        public static void Delete(Preset preset)
        {
            var file = FileOf(preset.Name);
            if (File.Exists(file)) File.Delete(file);
        }

        private static string FileOf(string name)
        {
            var safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            return Path.Combine(Paths.Presets, safe + ".json");
        }
    }

    /// <summary>The player's best laps and runs, one file each (ADR-0025: they never leave this PC).</summary>
    internal sealed class FileReferenceStore : IReferenceStore
    {
        public IEnumerable<LapReference> Load()
        {
            if (!Directory.Exists(Paths.References)) yield break;
            foreach (var file in Directory.GetFiles(Paths.References, "*.json"))
            {
                var text = Paths.ReadText(file);
                var r = text == null ? null : Json.Read<LapReference>(text);
                if (r != null) yield return r;
            }
        }

        public void Save(LapReference reference, LapReference? replaced)
        {
            try
            {
                if (replaced != null)
                {
                    var old = FileOf(replaced);
                    if (File.Exists(old)) File.Delete(old);
                }
                Paths.WriteText(FileOf(reference), Json.Write(reference));
            }
            catch (IOException)
            {
                // A reference that could not be written only costs the delta next time.
            }
        }

        private static string FileOf(LapReference r)
        {
            var s = r.Samples[0];
            var name = string.Format(CultureInfo.InvariantCulture, "{0}_{1}_{2:0}_{3:0}_{4:0}.json",
                r.CarKey.Replace('/', '-'), r.IsLap ? "lap" : "run", s.X, s.Z, r.Distance);
            return Path.Combine(Paths.References, name);
        }
    }

    /// <summary>
    /// Every finished lap with all its channels, for the 3D view (ADR-0025: only on this PC). The newest
    /// <see cref="Keep"/> laps are kept.
    /// </summary>
    internal sealed class LapStore
    {
        public const int Keep = 200;

        public LapStore(string folder)
        {
            Folder = folder;
        }

        public string Folder { get; }

        /// <summary>Raised after a lap is written (on the telemetry thread).</summary>
        public event Action? Saved;

        public void Save(RecordedLap lap)
        {
            try
            {
                Paths.WriteText(Path.Combine(Folder, lap.FileName()), Json.Write(lap, indent: false));
                Prune();
            }
            catch (IOException)
            {
                return;
            }
            Saved?.Invoke();
        }

        /// <summary>The laps, newest first, read from the file names only.</summary>
        public List<LapInfo> List()
        {
            if (!Directory.Exists(Folder)) return new List<LapInfo>();
            return Directory.GetFiles(Folder, "*.json")
                .Select(f => RecordedLap.Describe(Path.GetFileName(f)))
                .Where(i => i != null)
                .Select(i => i!)
                .OrderByDescending(i => i.recordedAt, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>A lap file's JSON, only for names this store makes (no paths from outside).</summary>
        public string? Read(string fileName)
        {
            var name = Path.GetFileName(fileName);
            if (name != fileName || RecordedLap.Describe(name) == null) return null;
            return Paths.ReadText(Path.Combine(Folder, name));
        }

        private void Prune()
        {
            var old = Directory.GetFiles(Folder, "*.json")
                .Where(f => RecordedLap.Describe(Path.GetFileName(f)) != null)
                .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
                .Skip(Keep);
            foreach (var f in old) File.Delete(f);
        }
    }

    /// <summary>"Start with Windows": the current user's Run key, nothing machine-wide.</summary>
    internal static class Autostart
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "ForzaPaddock";

        public static bool Enabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                    return k?.GetValue(Name) != null;
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (k == null) return;
                    if (value) k.SetValue(Name, "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --autostart");
                    else if (k.GetValue(Name) != null) k.DeleteValue(Name);
                }
            }
        }
    }
}
