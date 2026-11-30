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
        public static string Diagnostics => Path.Combine(Root, "diagnostics");
        public static string Speedometers => Path.Combine(Root, "speedometers");
        public static string Engines => Path.Combine(Root, "engines.json");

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

        // The speedometer: the design in use, the units, the frame rate and the lights' sensitivity.
        [DataMember(Order = 10)] public string SpeedoDesign = "";
        /// <summary>"kmh" or "mph".</summary>
        [DataMember(Order = 11)] public string SpeedUnit = "kmh";
        /// <summary>"cv", "hp" or "kw".</summary>
        [DataMember(Order = 12)] public string PowerUnit = "cv";
        /// <summary>60 or 30 pictures a second.</summary>
        [DataMember(Order = 13)] public int SpeedoFps = 60;
        [DataMember(Order = 14)] public int TcSensitivity = 50;
        [DataMember(Order = 15)] public int AbsSensitivity = 50;
        [DataMember(Order = 16)] public int StabSensitivity = 50;
        /// <summary>Cars with their own sensitivity, by the game's car number.</summary>
        [DataMember(Order = 17)] public List<CarSensitivity> CarSensitivities = new List<CarSensitivity>();

        /// <summary>The delta bar's look (every option is the player's).</summary>
        [DataMember(Order = 18)] public ForzaPaddock.Core.Delta.DeltaBarDesign? DeltaBar = new ForzaPaddock.Core.Delta.DeltaBarDesign();

        /// <summary>The background of the standard boxes (the delta bar has its own; the speedometer's is in its design).</summary>
        [DataMember(Order = 19)] public BoxStyle? Boxes = BoxStyle.Standard();
        /// <summary>The boxes also show on the screen (off: only in OBS).</summary>
        [DataMember(Order = 20)] public bool BoxesOnScreen = true;

        // OBS: the boxes as a Browser source.
        [DataMember(Order = 21)] public bool ObsOn;
        [DataMember(Order = 22)] public int ObsPort = 8930;
        /// <summary>Open to the local network (a second streaming PC); only this PC otherwise.</summary>
        [DataMember(Order = 23)] public bool ObsNetwork;
        [DataMember(Order = 24)] public int ObsWidth = 1920;
        [DataMember(Order = 25)] public int ObsHeight = 1080;

        /// <summary>The keys that start and stop recording laps, with the game in front ("" = none).</summary>
        [DataMember(Order = 26)] public string RecordHotkey = "Ctrl+Alt+R";

        /// <summary>What the standard boxes show (the inputs and tyres models) and when the slip box warns.</summary>
        [DataMember(Order = 27)] public BoxOptions? BoxOptions = new BoxOptions();
        /// <summary>The ghost radar's options (it takes the delta bar's colours).</summary>
        [DataMember(Order = 28)] public ForzaPaddock.Core.Delta.GhostRadarDesign? Radar = new ForzaPaddock.Core.Delta.GhostRadarDesign();
        /// <summary>The speedometer's shift cues take the slope in.</summary>
        [DataMember(Order = 29)] public bool SlopeAware = true;

        /// <summary>The app's language: "auto" (Windows'), "pt" or "en".</summary>
        [DataMember(Order = 30)] public string Language = "auto";

        /// <summary>The collaborators' app: the invite code and the name the site gave for it ("" = none).</summary>
        [DataMember(Order = 31)] public string CollabCode = "";
        [DataMember(Order = 32)] public string CollabName = "";

        /// <summary>
        /// The reader does not run the initialisers above: without this, an older file (without the
        /// speedometer's options) would come back with 0 and empty texts.
        /// </summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new AppSettings();
            foreach (var field in typeof(AppSettings).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public static AppSettings Load()
        {
            var text = Paths.ReadText(Paths.Settings);
            var s = text == null ? null : Json.Read<AppSettings>(text);
            return s ?? new AppSettings();
        }

        public void Save() => Paths.WriteText(Paths.Settings, Json.Write(this));
    }

    /// <summary>The lights' sensitivity kept for one car (0–100 each, 50 = the default).</summary>
    [DataContract]
    internal sealed class CarSensitivity
    {
        [DataMember(Order = 1)] public int Car;
        [DataMember(Order = 2)] public int Tc = 50;
        [DataMember(Order = 3)] public int Abs = 50;
        [DataMember(Order = 4)] public int Stab = 50;
    }

    /// <summary>The engine curves the speedometer learned, one file for all builds.</summary>
    internal sealed class FileEngineStore : ForzaPaddock.Core.Speedo.IEngineStore
    {
        public IEnumerable<ForzaPaddock.Core.Speedo.EngineCurve> Load()
        {
            var text = Paths.ReadText(Paths.Engines);
            return (text == null ? null : Json.Read<List<ForzaPaddock.Core.Speedo.EngineCurve>>(text)) ?? new List<ForzaPaddock.Core.Speedo.EngineCurve>();
        }

        public void Save(IEnumerable<ForzaPaddock.Core.Speedo.EngineCurve> curves)
        {
            try
            {
                Paths.WriteText(Paths.Engines, Json.Write(curves.ToList(), indent: false));
            }
            catch (IOException)
            {
                // A curve that could not be written is learned again next time.
            }
        }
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

        /// <summary>Deletes one lap (only a name this store makes).</summary>
        public bool Delete(string fileName)
        {
            var name = Path.GetFileName(fileName);
            if (name != fileName || RecordedLap.Describe(name) == null) return false;
            var path = Path.Combine(Folder, name);
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
            Saved?.Invoke();
            return true;
        }

        /// <summary>Deletes every recorded lap; the count deleted.</summary>
        public int DeleteAll()
        {
            var count = 0;
            foreach (var lap in List())
            {
                try
                {
                    File.Delete(Path.Combine(Folder, lap.file));
                    count++;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // In use: it stays.
                }
            }
            Saved?.Invoke();
            return count;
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
