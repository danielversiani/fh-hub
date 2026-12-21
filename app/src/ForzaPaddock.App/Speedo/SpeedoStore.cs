using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>
    /// The speedometer's designs (the built-in styles and the player's own, one JSON file each in
    /// %APPDATA%\ForzaPaddock\speedometers), the one in use, the units and the lights' sensitivity.
    /// Only the UI thread changes it; the telemetry thread reads the thresholds through a snapshot.
    /// </summary>
    internal sealed class SpeedoStore
    {
        private readonly AppSettings _settings;
        private readonly bool _saves;
        private readonly List<SpeedoDesign> _mine;
        private volatile Dictionary<int, LightThresholds> _perCar = new Dictionary<int, LightThresholds>();
        private volatile LightThresholds _general = LightThresholds.Default;

        /// <param name="saves">False in --preview: nothing is read from or written to the player's folder.</param>
        public SpeedoStore(AppSettings settings, bool saves = true)
        {
            _settings = settings;
            _saves = saves;
            _mine = saves ? Load() : new List<SpeedoDesign>();
            RefreshThresholds();
        }

        /// <summary>Raised when the design in use, a design or the units change.</summary>
        public event Action? Changed;

        /// <summary>
        /// The player's designs this app offers: without the speedometers of light (<see cref="Edition.LightSpeedos"/>) those
        /// made of light are left out, but their files stay as they are.
        /// </summary>
        public IReadOnlyList<SpeedoDesign> Mine => Edition.LightSpeedos ? _mine : _mine.Where(Offered).ToList();

        public IEnumerable<SpeedoDesign> All => SpeedoStyles.BuiltIn.Concat(_mine).Where(Offered);

        /// <summary>Whether this app offers a design: every one, but those made of light only where they are (<see cref="Edition.LightSpeedos"/>).</summary>
        public static bool Offered(SpeedoDesign d) => !SpeedoSlots.IsLight(d) || Edition.LightModel(SpeedoSlots.LightModel(d));

        /// <summary>The design the first speedometer shows (the first style when none was chosen, or the chosen one is gone).</summary>
        public SpeedoDesign Current => DesignOf(0);

        /// <summary>
        /// The design a speedometer shows (2026-12-13, more than one speedometer; slot 0 is the first): the one chosen for
        /// it, or the first style.
        /// </summary>
        public SpeedoDesign DesignOf(int slot) => SpeedoSlots.Resolve(NameOf(slot), _mine, Offered);

        /// <summary>The design each speedometer shows, in slot order.</summary>
        public IReadOnlyList<SpeedoDesign> InSlots
        {
            get
            {
                var list = new SpeedoDesign[SpeedoSlots.Count];
                for (var slot = 0; slot < list.Length; slot++) list[slot] = DesignOf(slot);
                return list;
            }
        }

        /// <summary>The app's units (Settings › Unidades), for the speedometers and every box: a fresh copy each time.</summary>
        public SpeedoUnits Units => new SpeedoUnits(_settings.Units ?? ForzaPaddock.Core.Measure.UnitChoice.FromSpeedometer(_settings.SpeedUnit, _settings.PowerUnit));

        public int Fps => _settings.SpeedoFps == 30 ? 30 : 60;

        public bool IsCurrent(SpeedoDesign d) => IsUsed(0, d);

        /// <summary>Whether a speedometer shows this design.</summary>
        public bool IsUsed(int slot, SpeedoDesign d) => ReferenceEquals(d, DesignOf(slot));

        public void Use(SpeedoDesign d) => Use(0, d);

        /// <summary>Puts a design on a speedometer.</summary>
        public void Use(int slot, SpeedoDesign d)
        {
            SetNames(Names.Select((n, i) => i == slot ? d.name : n).ToArray());
            SaveSettings();
            Changed?.Invoke();
        }

        /// <summary>The design name kept for each speedometer, in slot order ("" = the first style).</summary>
        private string[] Names => new[] { _settings.SpeedoDesign ?? "", _settings.SpeedoDesign2 ?? "", _settings.SpeedoDesign3 ?? "" };

        /// <summary>The design name kept for each speedometer, in slot order ("" = the first style): what a preset's snapshot keeps.</summary>
        public IReadOnlyList<string> SlotNames => Names;

        /// <summary>
        /// Puts a preset's design names on the speedometers (2026-12-14, presets as a snapshot) and draws them again. The
        /// settings are written by the caller, with the rest of the preset.
        /// </summary>
        public void SetSlotNames(IReadOnlyList<string?> names)
        {
            SetNames(Core.Presets.PresetLooks.Names(names));
            Changed?.Invoke();
        }

        /// <summary>Whether a design of this name is there: the player's or a built-in style (names without case).</summary>
        public bool Exists(string name) => _mine.Any(d => Same(d.name, name)) || SpeedoStyles.Find(name) != null;

        /// <summary>The name of the design a kept name shows: the first style's for "" and for a design that is gone.</summary>
        public string Shown(string name) => SpeedoSlots.Resolve(name, _mine, Offered).name;

        private string NameOf(int slot) => slot == 1 ? _settings.SpeedoDesign2 : slot == 2 ? _settings.SpeedoDesign3 : _settings.SpeedoDesign;

        private void SetNames(IReadOnlyList<string> names)
        {
            _settings.SpeedoDesign = names[0];
            _settings.SpeedoDesign2 = names[1];
            _settings.SpeedoDesign3 = names[2];
        }

        public void SetFps(int fps)
        {
            _settings.SpeedoFps = fps == 30 ? 30 : 60;
            SaveSettings();
            Changed?.Invoke();
        }

        /// <summary>
        /// The app's units (Settings › Unidades, 2026-12-21): kept, copied into the old speed and power fields (an older
        /// version reading the file shows the same), and every speedometer drawn again; the boxes read them on their next tick.
        /// </summary>
        public void SetUnits(ForzaPaddock.Core.Measure.UnitChoice units)
        {
            var u = units.Normalised();
            _settings.Units = u;
            _settings.SpeedUnit = u.speed;
            _settings.PowerUnit = u.power;
            SaveSettings();
            Changed?.Invoke();
        }

        /// <summary>
        /// A copy of a design, saved as the player's, with a free name in the app's language: a built-in
        /// style's copy starts from the name the player sees ("Rally (mine)" in English, "Rali (meu)" in
        /// Portuguese).
        /// </summary>
        public SpeedoDesign CopyAsMine(SpeedoDesign d)
        {
            var copy = d.Copy();
            copy.name = SpeedoStyles.FreeName(Ui.Workbench.Shown(d), All.Select(x => x.name), CopyWord);
            _mine.Add(copy);
            Save(copy);
            return copy;
        }

        /// <summary>Saves one of the player's designs (built-in styles are never saved).</summary>
        public void Save(SpeedoDesign d)
        {
            if (d.BuiltIn) return;
            d.Clean();
            if (_saves) Paths.WriteText(FileOf(d.name), d.ToJson());
            Changed?.Invoke();
        }

        /// <summary>A design changed and is not saved yet: the speedometer in the game draws it again now.</summary>
        public void Touch() => Changed?.Invoke();

        /// <summary>Raised after a design of the player's was renamed (old name, new name): the presets' snapshots follow it.</summary>
        public event Action<string, string>? Renamed;

        /// <summary>Renames a design of the player's; false when the name is empty or taken.</summary>
        public bool Rename(SpeedoDesign d, string name)
        {
            name = name.Trim();
            if (d.BuiltIn || name.Length == 0 || name.Length > 48) return false;
            if (Same(name, d.name)) return true;
            if (All.Any(x => !ReferenceEquals(x, d) && Same(x.name, name))) return false;
            var oldName = d.name;
            var old = FileOf(d.name);
            d.name = name;
            Save(d);
            if (_saves && !Same(old, FileOf(name)) && File.Exists(old)) File.Delete(old);
            // Every speedometer that showed it follows the new name.
            var names = Names;
            var renamed = SpeedoSlots.Renamed(names, oldName, name);
            if (!renamed.SequenceEqual(names))
            {
                SetNames(renamed);
                SaveSettings();
                Changed?.Invoke();
            }
            Renamed?.Invoke(oldName, name);
            return true;
        }

        public void Delete(SpeedoDesign d)
        {
            if (d.BuiltIn) return;
            _mine.Remove(d);
            var file = FileOf(d.name);
            if (_saves && File.Exists(file)) File.Delete(file);
            // Every speedometer that showed it goes back to the first style.
            var names = Names;
            var left = SpeedoSlots.Deleted(names, d.name);
            if (!left.SequenceEqual(names))
            {
                SetNames(left);
                SaveSettings();
            }
            Changed?.Invoke();
        }

        /// <summary>Reads a design from a file the player chose; null when it is not one.</summary>
        public SpeedoDesign? Import(string path)
        {
            string text;
            try
            {
                var info = new FileInfo(path);
                if (info.Length > 256 * 1024) return null;
                text = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
            var d = SpeedoDesign.FromJson(text);
            // A design made of light is not one this app can show (Edition.LightSpeedos).
            if (d == null || !Offered(d)) return null;
            // A file with no name gets Core's default, which is Portuguese: the English app names it in English.
            if (!T.Portuguese && d.name == new SpeedoDesign().name) d.name = T.Get("speedo.defaultName");
            if (All.Any(x => Same(x.name, d.name))) d.name = SpeedoStyles.FreeName(d.name, All.Select(x => x.name), CopyWord);
            _mine.Add(d);
            Save(d);
            return d;
        }

        public static void Export(SpeedoDesign d, string path) => File.WriteAllText(path, d.ToJson());

        /// <summary>The word a copy's name ends with: "(meu)" in Portuguese, "(mine)" in English.</summary>
        private static string CopyWord => T.Get("speedo.copy.mine");

        // ---- The lights' sensitivity ----

        public int[] GeneralSensitivity => new[] { _settings.TcSensitivity, _settings.AbsSensitivity, _settings.StabSensitivity };

        /// <summary>This car's own values, or null when it uses the general ones.</summary>
        public int[]? CarSensitivity(int car)
        {
            var own = _settings.CarSensitivities.Find(c => c.Car == car);
            return own == null ? null : new[] { own.Tc, own.Abs, own.Stab };
        }

        /// <summary>Changes the values a car uses: its own when it has them, else the general ones.</summary>
        public void SetSensitivity(int car, int tc, int abs, int stab)
        {
            var own = car > 0 ? _settings.CarSensitivities.Find(c => c.Car == car) : null;
            if (own != null)
            {
                own.Tc = tc;
                own.Abs = abs;
                own.Stab = stab;
            }
            else
            {
                _settings.TcSensitivity = tc;
                _settings.AbsSensitivity = abs;
                _settings.StabSensitivity = stab;
            }
            RefreshThresholds();
            SaveSettings();
        }

        /// <summary>Keeps the values shown now for this car only.</summary>
        public void KeepForCar(int car, int tc, int abs, int stab)
        {
            if (car <= 0) return;
            _settings.CarSensitivities.RemoveAll(c => c.Car == car);
            _settings.CarSensitivities.Add(new CarSensitivity { Car = car, Tc = tc, Abs = abs, Stab = stab });
            RefreshThresholds();
            SaveSettings();
        }

        /// <summary>The car goes back to the general values.</summary>
        public void ForgetCar(int car)
        {
            _settings.CarSensitivities.RemoveAll(c => c.Car == car);
            RefreshThresholds();
            SaveSettings();
        }

        /// <summary>The thresholds for a car; read from the telemetry thread.</summary>
        public LightThresholds ThresholdsFor(int car) => _perCar.TryGetValue(car, out var own) ? own : _general;

        private void RefreshThresholds()
        {
            _general = LightThresholds.From(_settings.TcSensitivity, _settings.AbsSensitivity, _settings.StabSensitivity);
            _perCar = _settings.CarSensitivities.GroupBy(c => c.Car).ToDictionary(g => g.Key, g => LightThresholds.From(g.Last().Tc, g.Last().Abs, g.Last().Stab));
        }

        private void SaveSettings()
        {
            if (_saves) _settings.Save();
        }

        private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>A file name from the design's name: letters, digits and dashes only.</summary>
        private static string FileOf(string name)
        {
            var clean = new string(name.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray()).Trim('-');
            while (clean.Contains("--")) clean = clean.Replace("--", "-");
            return Path.Combine(Paths.Speedometers, (clean.Length == 0 ? "velocimetro" : clean) + ".json");
        }

        private static List<SpeedoDesign> Load()
        {
            var list = new List<SpeedoDesign>();
            if (!Directory.Exists(Paths.Speedometers)) return list;
            var read = new List<(string file, SpeedoDesign design)>();
            foreach (var file in Directory.GetFiles(Paths.Speedometers, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var text = Paths.ReadText(file);
                var d = text == null ? null : SpeedoDesign.FromJson(text);
                if (d != null) read.Add((file, d));
            }
            // A built-in style's name (or a second file with the same name) would hide a design: it gets a
            // free name, and moves to a file of that name when no other file has it, so it is not renamed
            // again at every start. Every name read counts as taken, so no file is ever written over.
            var taken = new HashSet<string>(SpeedoStyles.BuiltIn.Select(x => x.name).Concat(read.Select(x => x.design.name)), StringComparer.OrdinalIgnoreCase);
            var named = new HashSet<string>(SpeedoStyles.BuiltIn.Select(x => x.name), StringComparer.OrdinalIgnoreCase);
            foreach (var (file, d) in read)
            {
                if (named.Contains(d.name))
                {
                    d.name = SpeedoStyles.FreeName(d.name, taken, CopyWord);
                    taken.Add(d.name);
                    var moved = FileOf(d.name);
                    if (!File.Exists(moved))
                    {
                        Paths.WriteText(moved, d.ToJson());
                        File.Delete(file);
                    }
                }
                named.Add(d.name);
                list.Add(d);
            }
            return list;
        }
    }
}
