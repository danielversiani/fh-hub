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
        /// <summary>Laps other players exported (kept apart from the player's own).</summary>
        public static string Imported => Path.Combine(Root, "imported");
        public static string Diagnostics => Path.Combine(Root, "diagnostics");
        public static string Speedometers => Path.Combine(Root, "speedometers");
        public static string Engines => Path.Combine(Root, "engines.json");
        /// <summary>The G-force radar's records per car (its peaks, envelope and driving time).</summary>
        public static string GForce => Path.Combine(Root, "gforce.json");
        /// <summary>The app's copies of the pictures the player put in the picture boxes (ImageBoxes, 2026-12-14).</summary>
        public static string Images => Path.Combine(Root, "images");

        /// <summary>Machine-local, not roaming: the 3D view's browser data and its loader DLL.</summary>
        public static readonly string Local =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ForzaPaddock");

        public static void WriteText(string path, string text) => Put(path, text, NextTurn());

        public static string? ReadText(string path) => Core.TextFile.Read(path);

        // A write or a deletion can also be asked "soon" (the review of 2026-12-15): it goes to a worker thread, for a moment
        // that must not wait for the disk (the automatic feel switch as the car leaves the line, a shortcut over the game).
        // Each one takes its turn when it is asked, and a later one of the same file, now or soon, always wins: an earlier
        // one still on its way never lands over it.

        /// <summary>Writes <paramref name="text"/> (taken now) on a worker thread; quiet when the file cannot be written.</summary>
        public static void WriteTextSoon(string path, string text) => Soon(path, text);

        /// <summary>Deletes the file now, in its turn (a write of it still on its way never lands after).</summary>
        public static void Delete(string path) => Put(path, null, NextTurn());

        /// <summary>Deletes the file on a worker thread; quiet when it cannot be deleted.</summary>
        public static void DeleteSoon(string path) => Soon(path, null);

        /// <summary>Waits, up to <paramref name="ms"/>, for the writes still on their way (the app closing).</summary>
        public static void Flush(int ms)
        {
            var until = Environment.TickCount + ms;
            lock (PendingLock)
                while (_pending > 0)
                {
                    var left = until - Environment.TickCount;
                    if (left <= 0 || !System.Threading.Monitor.Wait(PendingLock, left)) return;
                }
        }

        /// <summary>Each file's last turn written, and its lock (a file at a time: other files never wait).</summary>
        private sealed class FileTurn
        {
            public long Last;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, FileTurn> Turns =
            new System.Collections.Concurrent.ConcurrentDictionary<string, FileTurn>(StringComparer.OrdinalIgnoreCase);

        private static long _lastTurn;
        private static readonly object PendingLock = new object();
        private static int _pending;

        private static long NextTurn() => System.Threading.Interlocked.Increment(ref _lastTurn);

        private static void Soon(string path, string? text)
        {
            var turn = NextTurn();
            lock (PendingLock) _pending++;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Put(path, text, turn);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Written again at the next change, as a write that fails now would be.
                }
                finally
                {
                    lock (PendingLock)
                    {
                        _pending--;
                        System.Threading.Monitor.PulseAll(PendingLock);
                    }
                }
            });
        }

        /// <summary>Writes (or, with no text, deletes) the file unless a later turn already did.</summary>
        private static void Put(string path, string? text, long turn)
        {
            var file = Turns.GetOrAdd(path, _ => new FileTurn());
            lock (file)
            {
                if (file.Last > turn) return;
                file.Last = turn;
                if (text != null) Core.TextFile.Write(path, text);
                else if (File.Exists(path)) File.Delete(path);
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
        /// <summary>
        /// "kmh" or "mph": the speedometer's unit before the app's own units (<see cref="Units"/>, 2026-12-21). Still
        /// written, a copy of Units' speed, so an older version reading this file shows the same.
        /// </summary>
        [DataMember(Order = 11)] public string SpeedUnit = "kmh";
        /// <summary>"cv", "hp" or "kw": a copy of Units' power, as SpeedUnit.</summary>
        [DataMember(Order = 12)] public string PowerUnit = "cv";
        /// <summary>60 or 30 pictures a second.</summary>
        [DataMember(Order = 13)] public int SpeedoFps = 60;
        // 0–100 each, 50 = the thresholds as measured (LightThresholds). Since 2026-12-12 the app starts at TC 0,
        // ABS 100 and STAB 0 (the owner: "Deixar o padrão de configuração dos assists assim"); 50, 50, 50 before.
        [DataMember(Order = 14)] public int TcSensitivity = 0;
        [DataMember(Order = 15)] public int AbsSensitivity = 100;
        [DataMember(Order = 16)] public int StabSensitivity = 0;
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

        /// <summary>The DualSense's live effects (ADR-0026, stage 2): off until the player turns them on.</summary>
        [DataMember(Order = 33)] public ForzaPaddock.Core.Pad.PadFeel? Pad = new ForzaPaddock.Core.Pad.PadFeel();

        /// <summary>How the app's window looks (Settings › Appearance, 2026-12-03): all the player's, the site's look by default.</summary>
        [DataMember(Order = 34)] public ForzaPaddock.Core.Look.AppLook? Look = new ForzaPaddock.Core.Look.AppLook();
        /// <summary>The player's names for tracks (custom routes mostly), found again by start and length.</summary>
        [DataMember(Order = 35)] public List<ForzaPaddock.Core.Telemetry.TrackName>? TrackNames = new List<ForzaPaddock.Core.Telemetry.TrackName>();
        /// <summary>
        /// The 3D analysis page's choices (channels, side by side, the 2D readings and slice, the split,
        /// the slip limit), as the page writes them: it checks them itself when it reads them back.
        /// </summary>
        [DataMember(Order = 36)] public string AnalysisPrefs = "";

        /// <summary>The name put on the laps the player exports (optional; empty = none).</summary>
        [DataMember(Order = 37)] public string ExportName = "";

        /// <summary>The Xbox controller's live effects (ADR-0028): off until the player turns them on.</summary>
        [DataMember(Order = 38)] public ForzaPaddock.Core.Pad.XboxFeel? Xbox = new ForzaPaddock.Core.Pad.XboxFeel();

        /// <summary>
        /// The window's X hides the app in the tray instead of closing it (the owner's choice, 2026-12-04:
        /// off by default; minimising is a normal minimise, and the tray's Exit always closes).
        /// </summary>
        [DataMember(Order = 39)] public bool CloseToTray;

        /// <summary>The laps chosen as ghosts, each for its own track, in the order chosen (LABS › Voltas; ADR-0029, stage 3).</summary>
        [DataMember(Order = 40)] public List<ForzaPaddock.Core.Delta.GhostPick>? Ghosts = new List<ForzaPaddock.Core.Delta.GhostPick>();

        // The owner's sheet mode (ADR-0033). Kept by every edition, so that opening another one does not
        // wipe them; only ForzaPaddockDono.exe uses them.
        /// <summary>The Apps Script's web app address ("https://script.google.com/macros/s/…/exec").</summary>
        [DataMember(Order = 41)] public string SheetUrl = "";
        /// <summary>The secret the script checks: made by the app, pasted into the script with it, never in the repository.</summary>
        [DataMember(Order = 42)] public string SheetToken = "";
        [DataMember(Order = 43)] public string SheetHotkey = "Ctrl+Alt+P";

        /// <summary>
        /// The lights' general sensitivity has had the 2026-12-12 defaults put in once (<see cref="NewLightDefaults"/>):
        /// a player who sets 50, 50, 50 after that keeps it. A new file starts with them already.
        /// </summary>
        [DataMember(Order = 44)] public bool LightDefaultsMoved = true;

        /// <summary>
        /// The design each extra speedometer shows (2026-12-13, Core.Speedo.SpeedoSlots), like <see cref="SpeedoDesign"/>
        /// for the first: "" = the first style. Kept when the speedometer is turned off, so it comes back as it was.
        /// </summary>
        [DataMember(Order = 45)] public string SpeedoDesign2 = "";
        [DataMember(Order = 46)] public string SpeedoDesign3 = "";

        /// <summary>
        /// The key that goes to the next preset in the list, with the game in front ("" = none; a player's suggestion, passed
        /// on by the owner on 2026-12-14). Each preset's own key is in its file (Preset.Hotkey).
        /// </summary>
        [DataMember(Order = 47)] public string NextPresetHotkey = "";

        /// <summary>
        /// The key that starts and ends the editing of the boxes from anywhere, the game included ("" = none, the default;
        /// A5 of the 2026-12-21 sweep, the agent's suggestion). Set in Overlays › Layout, beside the edit button.
        /// </summary>
        [DataMember(Order = 70)] public string EditHotkey = "";

        /// <summary>
        /// The app's units (Settings › Unidades, the owner, 2026-12-21): one choice for speed, distance, temperature, boost,
        /// power and torque that every overlay reads. Null only while an older file is read: it then becomes what that player
        /// saw (Core.Measure.UnitChoice.FromSpeedometer, from SpeedUnit and PowerUnit).
        /// </summary>
        [DataMember(Order = 71)] public ForzaPaddock.Core.Measure.UnitChoice? Units = new ForzaPaddock.Core.Measure.UnitChoice();
        /// <summary>The player turned off the reading of the track's condition in the game's menus (ADR-0042; on for everyone else, old files too).</summary>
        [DataMember(Order = 72)] public bool ConditionReadingOff;

        /// <summary>
        /// Where the boxes are on screen now, and the preset they were taken from (2026-12-14, presets as a snapshot): moves,
        /// sizes and boxes turned on or off change only these, until "Atualizar preset" writes them into the preset. With
        /// the looks above (DeltaBar, Boxes, BoxOptions, Radar, SpeedoDesign*), the setup on screen. Null in a file from
        /// before: the preset's own places.
        /// </summary>
        [DataMember(Order = 48)] public List<BoxPlacement>? LiveBoxes;
        [DataMember(Order = 49)] public string LivePreset = "";

        /// <summary>
        /// The controller shortcut that goes to the next preset in the list, with the game in front ("" = none; the owner,
        /// 2026-12-14), as Core.Pad.PadShortcut.Text writes it. Each preset's own is in its file (Preset.PadShortcut).
        /// </summary>
        [DataMember(Order = 50)] public string NextPresetPadShortcut = "";

        /// <summary>
        /// The "Tablet (streaming)" output on Controle › Xbox (ADR-0038, 2026-12-14): the Xbox live effects sent to
        /// the Forza Paddock app on an Android tablet. Off until the player turns it on. The address, port and code
        /// are kept as typed; Pad/TabletOutput checks them and the page says what is wrong.
        /// </summary>
        [DataMember(Order = 51)] public bool TabletOn;
        /// <summary>The tablet's IPv4 address, as the tablet app shows it ("192.168.0.23").</summary>
        [DataMember(Order = 52)] public string TabletAddress = "";
        [DataMember(Order = 53)] public int TabletPort = ForzaPaddock.Core.Pad.TabletLink.DefaultPort;
        /// <summary>The 6-digit pairing code the tablet app shows ("012 345").</summary>
        [DataMember(Order = 54)] public string TabletCode = "";

        // The feel presets ("presets de vibração", 2026-12-15; Core.Pad.FeelPreset): each in its own file in feel-presets\,
        // with its own shortcuts. The feel in use stays in Pad and Xbox above.
        /// <summary>The feel preset the controllers' feel was taken from ("" in a file from before: the first one).</summary>
        [DataMember(Order = 55)] public string FeelPreset = "";
        /// <summary>The key that goes to the next feel preset in the list, with the game in front ("" = none).</summary>
        [DataMember(Order = 56)] public string NextFeelHotkey = "";
        /// <summary>The controller shortcut that goes to the next feel preset ("" = none), as Core.Pad.PadShortcut.Text writes it.</summary>
        [DataMember(Order = 57)] public string NextFeelPadShortcut = "";
        /// <summary>The automatic switch by race (Core.Pad.FeelAutoMode's name): "Off" until the player turns it on.</summary>
        [DataMember(Order = 58)] public string FeelAuto = "Off";
        /// <summary>The automatic switch's feel presets by name ("" = none): every race's, or the fallback, and each category's.</summary>
        [DataMember(Order = 59)] public string FeelAutoGlobal = "";
        [DataMember(Order = 60)] public string FeelAutoAsphalt = "";
        [DataMember(Order = 61)] public string FeelAutoDirt = "";
        [DataMember(Order = 62)] public string FeelAutoCrossCountry = "";

        /// <summary>
        /// The edit grid (the owner, 2026-12-15: a grid while the overlays are placed, "Com ímã"): shown, the magnet, and its
        /// size in pixels (one of Core.Presets.GridSnap.SizeChoices). The same for every preset, like the rest of the app's
        /// own settings.
        /// </summary>
        [DataMember(Order = 65)] public bool EditGrid = true;
        [DataMember(Order = 66)] public bool EditSnap = true;
        [DataMember(Order = 67)] public int EditGridSize = ForzaPaddock.Core.Presets.GridSnap.DefaultSize;

        /// <summary>
        /// The colours picked with "Personalizada…" (2026-12-15), newest first ("#RRGGBB", at most 16): the colour picker's
        /// own row of custom colours, and what the custom swatch shows before a colour of its own is chosen.
        /// </summary>
        [DataMember(Order = 68)] public List<string>? CustomColours = new List<string>();

        /// <summary>
        /// The Home's "Primeiros passos" card (item A10 of the UX pass, 2026-12-18): the edit mode opened once, and the
        /// card put away. An older file has neither, so the card shows; its other two steps are read live.
        /// </summary>
        [DataMember(Order = 69)] public FirstSteps? FirstSteps = new FirstSteps();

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
            // A file without the mark is older than the new defaults.
            LightDefaultsMoved = false;
            // A file without the app's units is older than them: they come from the speedometer's (NewLightDefaults).
            Units = null;
        }

        /// <summary>
        /// The old defaults (50, 50, 50, never moved) become the new ones (TC 0, ABS 100, STAB 0), once. Values the
        /// player chose stay, and so do the cars' own.
        /// </summary>
        [OnDeserialized]
        private void NewLightDefaults(StreamingContext context)
        {
            Units = Units?.Normalised() ?? ForzaPaddock.Core.Measure.UnitChoice.FromSpeedometer(SpeedUnit, PowerUnit);
            if (LightDefaultsMoved) return;
            LightDefaultsMoved = true;
            if (TcSensitivity != 50 || AbsSensitivity != 50 || StabSensitivity != 50) return;
            TcSensitivity = 0;
            AbsSensitivity = 100;
            StabSensitivity = 0;
        }

        public static AppSettings Load()
        {
            var text = Paths.ReadText(Paths.Settings);
            var s = text == null ? null : Json.Read<AppSettings>(text);
            return s ?? new AppSettings();
        }

        public void Save() => Paths.WriteText(Paths.Settings, Json.Write(this));

        /// <summary>The settings as they are now, written on a worker thread (<see cref="Paths.WriteTextSoon"/>).</summary>
        public void SaveSoon() => Paths.WriteTextSoon(Paths.Settings, Json.Write(this));
    }

    /// <summary>The lights' sensitivity kept for one car (0–100 each, 50 = the thresholds as measured; the general values' defaults here too).</summary>
    [DataContract]
    internal sealed class CarSensitivity
    {
        [DataMember(Order = 1)] public int Car;
        [DataMember(Order = 2)] public int Tc = 0;
        [DataMember(Order = 3)] public int Abs = 100;
        [DataMember(Order = 4)] public int Stab = 0;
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

    /// <summary>
    /// The G-force radar's records, one file for all cars (gforce.json): the tracker writes them every 30 s
    /// while driving and at each change of car, and the app once more when it closes.
    /// </summary>
    internal sealed class FileGForceStore : ForzaPaddock.Core.Dynamics.IGForceStore
    {
        private readonly bool _saves;

        /// <param name="saves">False for --preview: it reads the file but never writes it.</param>
        public FileGForceStore(bool saves = true)
        {
            _saves = saves;
        }

        public ForzaPaddock.Core.Dynamics.GForceRecords? Load()
        {
            var text = Paths.ReadText(Paths.GForce);
            return text == null ? null : Json.Read<ForzaPaddock.Core.Dynamics.GForceRecords>(text);
        }

        public void Save(ForzaPaddock.Core.Dynamics.GForceRecords records)
        {
            if (!_saves) return;
            try
            {
                Paths.WriteText(Paths.GForce, Json.Write(records, indent: false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Records that could not be written are learned again while driving.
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

        /// <summary>
        /// Writes again a preset read without a snapshot, now given one (PresetSnapshot.Migrate). Quiet when the file cannot
        /// be written: it gets the looks in use again next time.
        /// </summary>
        public static void SaveQuietly(Preset preset)
        {
            try
            {
                Save(preset);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }

        public static void Delete(Preset preset)
        {
            var file = FileOf(preset.Name);
            if (File.Exists(file)) File.Delete(file);
        }

        /// <summary>
        /// A file of this name is already there: one not loaded (unreadable, or renamed by hand so it holds
        /// another preset's name) would be written over by a new preset of this name.
        /// </summary>
        public static bool FileTaken(string name) => File.Exists(FileOf(name));

        internal static string FileOf(string name, string? folder = null)
        {
            var safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            return Path.Combine(folder ?? Paths.Presets, safe + ".json");
        }
    }

    /// <summary>
    /// The presets' drafts (2026-12-14, presets as a snapshot): the changes not written into a preset when the player
    /// switched to another, one file each in presets\drafts, named like the preset's own file. Given back when the player
    /// comes back to the preset, and dropped by "Atualizar preset" or "Descartar alterações". A version of the app from
    /// before reads only the files right in presets\, so it never takes a draft for a preset.
    /// </summary>
    internal static class DraftStore
    {
        public static string Folder => Path.Combine(Paths.Presets, "drafts");

        /// <summary>Every draft that can be read (some may be of a preset no longer there: they only keep their pictures).</summary>
        public static List<Preset> LoadAll()
        {
            var list = new List<Preset>();
            if (!Directory.Exists(Folder)) return list;
            foreach (var file in Directory.GetFiles(Folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var text = Paths.ReadText(file);
                var draft = text == null ? null : Json.Read<Preset>(text);
                if (draft == null || draft.Name.Length == 0 || draft.Looks == null) continue;
                draft.Looks.Clean();
                list.Add(draft);
            }
            return list;
        }

        public static void Save(Preset draft)
        {
            foreach (var b in draft.Boxes) b.Clamp();
            try
            {
                Paths.WriteText(PresetStore.FileOf(draft.Name, Folder), Json.Write(draft));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Kept in memory while the app is open: the changes are lost only if the app closes on another preset.
            }
        }

        public static void Delete(string name)
        {
            try
            {
                var file = PresetStore.FileOf(name, Folder);
                if (File.Exists(file)) File.Delete(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Tried again when the player next leaves the preset; nothing of the setup on screen is lost.
            }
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
            // One best per condition of the track (ADR-0042); the files from before it keep their names.
            if (r.Surface != TrackSurface.Unknown) name = name.Substring(0, name.Length - 5) + "_" + r.Surface.ToString().ToLowerInvariant() + ".json";
            return Path.Combine(Paths.References, name);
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
