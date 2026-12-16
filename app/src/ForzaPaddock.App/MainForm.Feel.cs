using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using ForzaPaddock.App.Pad;
using ForzaPaddock.App.Ui;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The feel presets, "presets de vibração" (the owner, 2026-12-15: "Quero também colocar a possibilidade de criar presets
    /// de configurações do feedback do controle que podem ser salvos e com a opção de atalho também. Se a pessoa quiser ter
    /// uma configuração pra pista e outra pra terra, por exemplo."). Built like the overlay presets: the feel in use is the
    /// settings' own (Pad and Xbox, which the labs and the tablet output hold), a change there counts at once and marks the
    /// preset "alterado" until "Atualizar preset"; switching keeps the changes left as the preset's draft. A preset is
    /// switched to by the list on the DualSense and Xbox pages, its shortcuts, an overlay preset's link, or by itself at a
    /// race start (<see cref="FeelAutoChoices"/>).
    /// </summary>
    internal sealed partial class MainForm
    {
        // ---- Feel presets ----

        /// <summary>Every feel preset, in file order (never empty once read).</summary>
        public List<FeelPreset> FeelPresets { get; private set; } = new List<FeelPreset>();

        /// <summary>The feel preset in use, as saved. The feel itself is Settings.Pad and Settings.Xbox.</summary>
        public FeelPreset CurrentFeel { get; private set; } = new FeelPreset();

        /// <summary>Whether the feel in use differs from <see cref="CurrentFeel"/>'s ("alterado").</summary>
        public bool FeelModified { get; private set; }

        /// <summary>Raised after a feel preset is added, renamed, deleted, chosen, updated, or marked changed or not.</summary>
        public event Action? FeelPresetsChanged;

        /// <summary>Raised after the feel's values were replaced (a preset put on, or its changes discarded): the pages show them again.</summary>
        public event Action? FeelApplied;

        /// <summary>Raised after a feel preset is added, renamed or deleted (the overlay presets' link lists them).</summary>
        public event Action? FeelListChanged;

        /// <summary>The changes left on the other feel presets when the player switched, by name (feel-presets\drafts).</summary>
        private readonly Dictionary<string, FeelPreset> _feelDrafts = new Dictionary<string, FeelPreset>(StringComparer.OrdinalIgnoreCase);

        /// <summary><see cref="FeelSnapshot.Key(FeelPreset)"/> of the preset in use, kept for the "alterado" check.</summary>
        private string _feelSavedKey = "";

        /// <summary>The feel may have changed: <see cref="FeelModified"/> is worked out again at the next tick.</summary>
        private bool _feelDirty;

        private readonly RaceMoments _raceMoments = new RaceMoments();
        private readonly Stopwatch _feelClock = Stopwatch.StartNew();

        /// <summary>
        /// Reads the feel presets (the constructor, once the feel's settings are in place). The first time there are none: the
        /// feel in use becomes the first one, "Padrão", so nothing changes and nothing is lost. A preset named in the settings
        /// that is gone leaves the feel as it is, marked changed against the first one.
        /// </summary>
        private void LoadFeelPresets()
        {
            FeelPresets = FeelPresetStore.LoadAll();
            if (FeelPresets.Count == 0)
            {
                var first = FeelSnapshot.Take(FreeFeelName(T.Get("feelpreset.default")), Settings.Pad!, Settings.Xbox!);
                FeelPresets.Add(first);
                if (!IsPreview) FeelPresetStore.Save(first);
                Settings.FeelPreset = first.Name;
            }
            CurrentFeel = FindFeel(Settings.FeelPreset) ?? FeelPresets[0];
            Settings.FeelPreset = CurrentFeel.Name;
            foreach (var draft in IsPreview ? new List<FeelPreset>() : FeelPresetStore.LoadDrafts())
            {
                var owner = FindFeel(draft.Name);
                // The preset in use never has a draft: its changes are the feel in use (settings.json).
                if (owner != null && owner != CurrentFeel && !_feelDrafts.ContainsKey(owner.Name))
                {
                    draft.Name = owner.Name;
                    _feelDrafts[owner.Name] = draft;
                }
                else FeelPresetStore.DeleteDraft(draft.Name);
            }
            _feelSavedKey = FeelSnapshot.Key(CurrentFeel);
            FeelModified = FeelSnapshot.Key(Settings.Pad!, Settings.Xbox!) != _feelSavedKey;
        }

        /// <summary>The feel preset of this name (case ignored, as the files' names), or null.</summary>
        public FeelPreset? FindFeel(string? name) =>
            string.IsNullOrEmpty(name) ? null : FeelPresets.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>The feel presets whose file a preset of this name would write over. <paramref name="except"/> is left out.</summary>
        private List<FeelPreset> FeelNamed(string name, FeelPreset? except = null)
        {
            var file = FeelPresetStore.FileOf(name);
            return FeelPresets.Where(p => p != except && string.Equals(FeelPresetStore.FileOf(p.Name), file, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary><paramref name="first"/>, or with a number when the name is taken.</summary>
        private string FreeFeelName(string first)
        {
            var name = first;
            for (var n = 2; FeelNamed(name).Count > 0 || (!IsPreview && FeelPresetStore.FileTaken(name)); n++)
                name = first + " " + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return name;
        }

        /// <summary>The feel preset after the one in use in the list (after the last, the first).</summary>
        private FeelPreset? NextFeelPreset() => FeelPresets.Count == 0 ? null : FeelPresets[(FeelPresets.IndexOf(CurrentFeel) + 1) % FeelPresets.Count];

        /// <summary>The DualSense and Xbox pages' save: the settings written, the "alterado" check due.</summary>
        public void SaveFeel()
        {
            SaveSettings();
            _feelDirty = true;
        }

        /// <summary>Whether a feel preset has changes not written into it: the one in use in the feel, any other in its draft.</summary>
        public bool IsFeelModified(FeelPreset preset) => preset == CurrentFeel ? FeelModified : _feelDrafts.ContainsKey(preset.Name);

        /// <summary>The window's tick: the "alterado" check after a change, and the automatic switch.</summary>
        private void FeelTick(Frame frame)
        {
            if (_feelDirty) RefreshFeelModified();
            AutoFeel(frame);
        }

        private void RefreshFeelModified(bool quiet = false)
        {
            _feelDirty = false;
            var modified = FeelSnapshot.Key(Settings.Pad!, Settings.Xbox!) != _feelSavedKey;
            if (modified == FeelModified) return;
            FeelModified = modified;
            if (!quiet) FeelPresetsChanged?.Invoke();
        }

        /// <summary>
        /// Chooses a feel preset (the list, its shortcut, an overlay preset's link, the automatic switch): its feel goes into the
        /// controllers at once; the changes left on the one in use are kept as its draft, and the chosen one's draft comes back
        /// instead of its saved feel, still "alterado" (as the overlay presets). No dialog and no window activated on the way.
        /// </summary>
        public void UseFeelPreset(FeelPreset preset)
        {
            if (preset != CurrentFeel && FeelPresets.Contains(preset)) SwitchFeel(preset, keepDraft: true);
        }

        /// <param name="keepDraft">False when the preset left is deleted, or its changes went into a new preset.</param>
        private void SwitchFeel(FeelPreset preset, bool keepDraft)
        {
            if (keepDraft && FeelPresets.Contains(CurrentFeel)) KeepFeelDraft();
            CurrentFeel = preset;
            _feelDrafts.TryGetValue(preset.Name, out var draft);
            PutFeel(draft ?? preset);
            Settings.FeelPreset = preset.Name;
            // The files on a worker thread, in their turn (the review of 2026-12-15): the automatic switch comes as the car
            // leaves the line and a shortcut over the game, and the overlays are drawn on this thread. The feel itself is in
            // the controllers already. No overlay preset's look changed, so its "alterado" is not worked out again.
            if (!IsPreview) Settings.SaveSoon();
            // Its changes are the feel in use now (settings.json): the draft's file goes.
            if (draft != null) DropFeelDraft(preset.Name);
            _feelSavedKey = FeelSnapshot.Key(preset);
            RefreshFeelModified(quiet: true);
            FeelPresetsChanged?.Invoke();
        }

        /// <summary>A preset's feel into the controllers (the settings' own objects, in place), the body haptics' volume with it.</summary>
        private void PutFeel(FeelPreset source)
        {
            FeelSnapshot.Apply(source, Settings.Pad!, Settings.Xbox!);
            Controller.HapticVolume = Settings.Pad!.body;
            FeelApplied?.Invoke();
        }

        /// <summary>Leaving the feel preset in use: its changes not written into it become its draft, or its draft goes.</summary>
        private void KeepFeelDraft()
        {
            if (_feelDirty) RefreshFeelModified(quiet: true);
            if (!FeelModified)
            {
                DropFeelDraft(CurrentFeel.Name);
                return;
            }
            var draft = FeelSnapshot.Take(CurrentFeel.Name, Settings.Pad!, Settings.Xbox!);
            _feelDrafts[CurrentFeel.Name] = draft;
            if (!IsPreview) FeelPresetStore.SaveDraft(draft);
        }

        private void DropFeelDraft(string name)
        {
            if (_feelDrafts.Remove(name) && !IsPreview) FeelPresetStore.DeleteDraft(name);
        }

        /// <summary>"Atualizar preset": the feel in use becomes the preset's.</summary>
        public void UpdateFeelPreset()
        {
            var fresh = FeelSnapshot.Take(CurrentFeel.Name, Settings.Pad!, Settings.Xbox!);
            CurrentFeel.DualSense = fresh.DualSense;
            CurrentFeel.Xbox = fresh.Xbox;
            if (!IsPreview) FeelPresetStore.Save(CurrentFeel);
            DropFeelDraft(CurrentFeel.Name);
            _feelSavedKey = FeelSnapshot.Key(CurrentFeel);
            RefreshFeelModified(quiet: true);
            FeelPresetsChanged?.Invoke();
        }

        /// <summary>"Descartar alterações": the preset's feel goes back into the controllers, after the player confirms.</summary>
        public void DiscardFeelChanges()
        {
            if (!Dialogs.Confirm(this, T.Get("presets.discard"), T.Format("feelpreset.discard.confirm", CurrentFeel.Name), T.Get("presets.discard"), danger: true)) return;
            DropFeelDraft(CurrentFeel.Name);
            PutFeel(CurrentFeel);
            SaveSettings();
            RefreshFeelModified(quiet: true);
            FeelPresetsChanged?.Invoke();
        }

        /// <summary>
        /// "Novo preset de vibração": the feel in use as a new preset, which becomes the one in use; the one left keeps its saved
        /// feel, without a draft ("salvar como", like the overlay presets). A name already taken replaces that preset only once
        /// the player says so, and its shortcuts go to the new one.
        /// </summary>
        public void NewFeelPreset()
        {
            var name = Dialogs.Ask(this, T.Get("feelpreset.new"), T.Get("feelpreset.new.prompt"))?.Trim();
            if (string.IsNullOrEmpty(name)) return;
            var replaced = FeelNamed(name!);
            if ((replaced.Count > 0 || (!IsPreview && FeelPresetStore.FileTaken(name!)))
                && !Dialogs.Confirm(this, T.Get("feelpreset.new"), T.Format("feelpreset.replace.confirm", replaced.Count > 0 ? replaced[0].Name : name!), T.Get("presets.replace"), danger: true))
                return;
            var copy = FeelSnapshot.Take(name!, Settings.Pad!, Settings.Xbox!);
            if (replaced.Count > 0)
            {
                copy.Hotkey = replaced[0].Hotkey;
                copy.PadShortcut = replaced[0].PadShortcut;
            }
            foreach (var old in replaced)
            {
                FeelPresets.Remove(old);
                DropFeelDraft(old.Name);
                // The links and the automatic switch that named it name the new one (the same name, maybe in other case).
                RenameFeelEverywhere(old.Name, copy.Name);
            }
            FeelPresets.Add(copy);
            if (!IsPreview) FeelPresetStore.Save(copy);
            SwitchFeel(copy, keepDraft: false);
            ApplyPresetHotkeys();
            FeelListChanged?.Invoke();
        }

        public void RenameFeelPreset(FeelPreset preset)
        {
            var name = Dialogs.Ask(this, T.Get("button.rename"), T.Get("feelpreset.rename.prompt"), preset.Name)?.Trim();
            if (string.IsNullOrEmpty(name) || name == preset.Name) return;
            // Another preset's file, or a file not loaded, is never written over; a change of case only keeps its own file.
            var ownFile = string.Equals(FeelPresetStore.FileOf(name!), FeelPresetStore.FileOf(preset.Name), StringComparison.OrdinalIgnoreCase);
            if (FeelNamed(name!, preset).Count > 0 || (!IsPreview && !ownFile && FeelPresetStore.FileTaken(name!)))
            {
                Dialogs.Tell(this, T.Get("button.rename"), T.Format("feelpreset.nameTaken", name!));
                return;
            }
            var old = preset.Name;
            if (!IsPreview) FeelPresetStore.Delete(old);
            preset.Name = name!;
            if (!IsPreview) FeelPresetStore.Save(preset);
            if (_feelDrafts.TryGetValue(old, out var draft))
            {
                DropFeelDraft(old);
                draft.Name = preset.Name;
                _feelDrafts[preset.Name] = draft;
                if (!IsPreview) FeelPresetStore.SaveDraft(draft);
            }
            RenameFeelEverywhere(old, preset.Name);
            if (preset == CurrentFeel) Settings.FeelPreset = preset.Name;
            SaveSettings();
            // The shortcuts go with the preset (they are in its file); the reasons given name the presets.
            ApplyPresetHotkeys();
            FeelPresetsChanged?.Invoke();
            FeelListChanged?.Invoke();
        }

        public void DeleteFeelPreset(FeelPreset preset)
        {
            if (FeelPresets.Count <= 1) return;
            if (!Dialogs.Confirm(this, T.Get("button.delete"), T.Format("feelpreset.delete.confirm", preset.Name), T.Get("button.delete"), danger: true)) return;
            if (!IsPreview) FeelPresetStore.Delete(preset.Name);
            FeelPresets.Remove(preset);
            DropFeelDraft(preset.Name);
            // The overlay presets linked to it and the automatic switch leave the feel as it is from now on.
            RenameFeelEverywhere(preset.Name, "");
            if (preset == CurrentFeel) SwitchFeel(FeelPresets[0], keepDraft: false);
            SaveSettings();
            ApplyPresetHotkeys();
            FeelPresetsChanged?.Invoke();
            FeelListChanged?.Invoke();
        }

        /// <summary>The overlay presets' links and the automatic switch's choices that name <paramref name="from"/> name <paramref name="to"/> ("" = none).</summary>
        private void RenameFeelEverywhere(string from, string to)
        {
            foreach (var preset in Presets)
            {
                if (!string.Equals(preset.FeelPreset, from, StringComparison.OrdinalIgnoreCase)) continue;
                preset.FeelPreset = to;
                if (!IsPreview) PresetStore.SaveQuietly(preset);
            }
            string Follow(string name) => string.Equals(name, from, StringComparison.OrdinalIgnoreCase) ? to : name;
            Settings.FeelAutoGlobal = Follow(Settings.FeelAutoGlobal);
            Settings.FeelAutoAsphalt = Follow(Settings.FeelAutoAsphalt);
            Settings.FeelAutoDirt = Follow(Settings.FeelAutoDirt);
            Settings.FeelAutoCrossCountry = Follow(Settings.FeelAutoCrossCountry);
        }

        /// <summary>
        /// The feel preset an overlay preset switches the controllers to when it becomes the one in use (Preset.FeelPreset;
        /// "" = leave the feel). Kept in the preset's file at once, like its shortcuts.
        /// </summary>
        public void SetFeelLink(Preset preset, string feel)
        {
            preset.FeelPreset = feel ?? "";
            if (!IsPreview) PresetStore.SaveQuietly(preset);
        }

        /// <summary>An overlay preset became the one in use (SwitchTo): its linked feel preset, if any, goes on.</summary>
        private void FollowFeelLink(Preset preset)
        {
            var feel = FindFeel(preset.FeelPreset);
            if (feel != null) UseFeelPreset(feel);
        }

        /// <summary>"Vibração: Terra", with "alterado" when its draft came back.</summary>
        private string FeelNoticeText() =>
            T.Format("feelpreset.notice", CurrentFeel.Name + (FeelModified ? " · " + T.Get("presets.modified") : ""));

        /// <summary>The automatic switch's choices, from the settings.</summary>
        public FeelAutoChoices FeelAuto() => new FeelAutoChoices
        {
            Mode = FeelAutoChoices.ModeOf(Settings.FeelAuto),
            Global = Settings.FeelAutoGlobal,
            Asphalt = Settings.FeelAutoAsphalt,
            Dirt = Settings.FeelAutoDirt,
            CrossCountry = Settings.FeelAutoCrossCountry,
        };

        /// <summary>
        /// The automatic switch (the owner, 2026-12-15: "Automático é legal como opção (daí a pessoa criaria um perfil pra cada
        /// categoria - asfalto, terra e CC - ou selecionar ter um perfil global)"), at the window's tick, from the latest packet:
        /// at a race start, the race's category from the upcoming races box (the championship's race "now", ADR-0030; it reads
        /// the race only while that box is in the overlay preset in use), and back in free roam after a race. A switch by hand
        /// holds until then. A notice says what went on, over the game, without taking the focus.
        /// </summary>
        private void AutoFeel(Frame frame)
        {
            if (IsPreview || FeelAutoChoices.ModeOf(Settings.FeelAuto) == FeelAutoMode.Off)
            {
                _raceMoments.Reset();
                return;
            }
            var packet = frame.Packet;
            if (!frame.Fresh || packet == null) return;
            var moment = _raceMoments.Step(packet, _feelClock.ElapsedMilliseconds);
            if (moment == RaceMoment.None) return;
            var surface = moment == RaceMoment.Start ? RaceSurfaces.Of(Races.Tracker.View(DateTime.UtcNow)?.Now?.Route) : RaceSurface.Unknown;
            var target = FindFeel(FeelAuto().Target(moment, surface));
            if (target == null || target == CurrentFeel) return;
            UseFeelPreset(target);
            var why = T.Get(moment == RaceMoment.FreeRoam ? "feelpreset.why.freeRoam" : "feelpreset.why." + surface);
            Overlay.Notice(T.Format("feelpreset.notice.auto", CurrentFeel.Name + (FeelModified ? " · " + T.Get("presets.modified") : ""), why),
                           Color.FromArgb(0xc6, 0xf0, 0x1e), 2000);
        }
    }
}
