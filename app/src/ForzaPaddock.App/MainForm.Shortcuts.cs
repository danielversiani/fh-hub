using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using ForzaPaddock.App.Pad;
using ForzaPaddock.App.Ui;
using ForzaPaddock.Core.Presets;
using FeelPreset = ForzaPaddock.Core.Pad.FeelPreset;
using PadShortcut = ForzaPaddock.Core.Pad.PadShortcut;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The presets' shortcuts: the keys (a player's suggestion, passed on by the owner on 2026-12-14: switch presets without
    /// alt-tab) and the controller buttons (the owner, 2026-12-14), for the overlay presets and, since 2026-12-15, the feel
    /// presets. The owner's point that day: the same shortcut may be given to an overlay preset and a feel preset, and one
    /// press switches both; different shortcuts switch them apart (<see cref="ShortcutPlan"/>).
    /// </summary>
    internal sealed partial class MainForm
    {
        // ---- Preset keys ----

        /// <summary>The first preset key's id, one more for each key in use (record 0x4650, sheet 0x4651).</summary>
        private const int PresetHotkeyBase = 0x4660;
        /// <summary>At most this many preset keys: their ids stay far inside the range Windows gives apps (up to 0xBFFF).</summary>
        private const int MaxPresetHotkeys = 64;

        /// <summary>What one preset shortcut does: an overlay preset or the next one, a feel preset or the next one, or one of each.</summary>
        private sealed class ShortcutTarget
        {
            public Preset? Overlay;
            public bool OverlayNext;
            public FeelPreset? Feel;
            public bool FeelNext;
        }

        // The owners of a shortcut that are not a preset (presets are their own owners).
        private static readonly object RecordOwner = new object();
        private static readonly object SheetOwner = new object();
        private static readonly object EditOwner = new object();
        private static readonly object NextOverlayOwner = new object();
        private static readonly object NextFeelOwner = new object();

        /// <summary>The preset keys registered now, by id (only with the game in front).</summary>
        private readonly Dictionary<int, ShortcutTarget> _presetKeys = new Dictionary<int, ShortcutTarget>();
        /// <summary>Whether the game was in front when the preset keys were last put in place (Tick follows it).</summary>
        private bool _presetKeysFront;
        /// <summary>Why a key cannot work, by its owner (a preset, or the next preset of either kind): another key has it, or another program.</summary>
        private readonly Dictionary<object, string> _keyErrors = new Dictionary<object, string>();

        /// <summary>Why a preset's key cannot work ("" when it works, or there is none).</summary>
        public string PresetHotkeyError(Preset preset) => _keyErrors.TryGetValue(preset, out var error) ? error : "";

        /// <summary>Why the next-preset key cannot work ("" when it works, or there is none).</summary>
        public string NextPresetHotkeyError => _keyErrors.TryGetValue(NextOverlayOwner, out var error) ? error : "";

        /// <summary>Why a feel preset's key cannot work ("" when it works, or there is none).</summary>
        public string FeelHotkeyError(FeelPreset preset) => _keyErrors.TryGetValue(preset, out var error) ? error : "";

        /// <summary>Why the next-feel-preset key cannot work ("" when it works, or there is none).</summary>
        public string NextFeelHotkeyError => _keyErrors.TryGetValue(NextFeelOwner, out var error) ? error : "";

        /// <summary>
        /// Every key a preset's key could meet, with its owner: the recording's and the sheet mode's first (never shared), then
        /// the overlay presets', the next overlay preset's, the feel presets' and the next feel preset's. One text per key.
        /// </summary>
        private List<(ShortcutClaim claim, object owner)> KeyClaims()
        {
            var list = new List<(ShortcutClaim claim, object owner)>
            {
                (new ShortcutClaim(Hotkey.Canonical(Settings.RecordHotkey), ShortcutSide.App), RecordOwner),
                // The edit mode's key (A5 of the 2026-12-21 sweep): the app's own, never shared.
                (new ShortcutClaim(Hotkey.Canonical(Settings.EditHotkey), ShortcutSide.App), EditOwner),
            };
#if OWNER
            if (SheetMode != null) list.Add((new ShortcutClaim(Hotkey.Canonical(Settings.SheetHotkey), ShortcutSide.App), SheetOwner));
#endif
            foreach (var preset in Presets) list.Add((new ShortcutClaim(Hotkey.Canonical(preset.Hotkey, bare: true), ShortcutSide.Overlay), preset));
            list.Add((new ShortcutClaim(Hotkey.Canonical(Settings.NextPresetHotkey, bare: true), ShortcutSide.Overlay), NextOverlayOwner));
            foreach (var feel in FeelPresets) list.Add((new ShortcutClaim(Hotkey.Canonical(feel.Hotkey, bare: true), ShortcutSide.Feel), feel));
            list.Add((new ShortcutClaim(Hotkey.Canonical(Settings.NextFeelHotkey, bare: true), ShortcutSide.Feel), NextFeelOwner));
            return list;
        }

        /// <summary>Whose a shortcut is, in words: why another may not have it.</summary>
        private string UsedBy(object owner, bool pad)
        {
            if (owner == RecordOwner) return T.Get("presets.hotkey.usedBy.record");
            if (owner == SheetOwner) return T.Get("presets.hotkey.usedBy.sheet");
            if (owner == EditOwner) return T.Get("presets.hotkey.usedBy.edit");
            if (owner is Preset preset) return T.Format(pad ? "presets.pad.usedBy.preset" : "presets.hotkey.usedBy.preset", preset.Name);
            if (owner == NextOverlayOwner) return T.Get(pad ? "presets.pad.usedBy.next" : "presets.hotkey.usedBy.next");
            if (owner is FeelPreset feel) return T.Format(pad ? "feelpreset.pad.usedBy.preset" : "feelpreset.usedBy.preset", feel.Name);
            return T.Get(pad ? "feelpreset.pad.usedBy.next" : "feelpreset.usedBy.next");
        }

        /// <summary>
        /// Which other key already is <paramref name="key"/> and may not share it with <paramref name="self"/>, in words ("" =
        /// none): a key of the app's own, a preset of the same kind or the next preset of the same kind. A preset of the
        /// other kind may share it (2026-12-15).
        /// </summary>
        private string KeyHolder(object self, string key, ShortcutSide side)
        {
            var claims = KeyClaims();
            var at = ShortcutPlan.Holder(claims.Select(c => c.claim).ToList(), key, side, claims.FindIndex(c => c.owner == self));
            return at < 0 ? "" : UsedBy(claims[at].owner, pad: false);
        }

        /// <summary>
        /// Registers the presets' keys, both kinds, while the game is in front, and lets go of them when it is not, so a key
        /// alone (Delete, a keypad key) still works in every other program (the agent's suggestion). With the game behind,
        /// each key is only tried (registered and let go at once), so a key another program holds is said at once. A key
        /// shared by an overlay preset and a feel preset is registered once, for both. A key another of the app's keys has is
        /// not registered, with the reason.
        /// </summary>
        private void ApplyPresetHotkeys()
        {
            if (IsPreview || !IsHandleCreated) return;
            // The controller shortcuts follow the same lists (and start afresh when the game comes or goes).
            ArmPadShortcuts();
            UnregisterPresetKeys();
            var live = Game.InFront;
            _presetKeysFront = live;
            if (HotkeyField.Capturing != null) return;
            _keyErrors.Clear();
            var claims = KeyClaims();
            var plan = ShortcutPlan.Of(claims.Select(c => c.claim).ToList());
            for (var i = 0; i < claims.Count; i++)
                if (plan.Clash[i] >= 0 && claims[i].claim.Side != ShortcutSide.App) _keyErrors[claims[i].owner] = UsedBy(claims[plan.Clash[i]].owner, pad: false);
            var next = PresetHotkeyBase;
            foreach (var group in plan.Groups)
            {
                if (next >= PresetHotkeyBase + MaxPresetHotkeys) break;
                if (!Hotkey.TryParse(claims[group[0]].claim.Key, out var keys, bare: true)) continue;
                var id = next++;
                if (!Hotkey.Register(Handle, id, keys))
                {
                    foreach (var i in group) _keyErrors[claims[i].owner] = T.Format("laps.hotkey.taken", Hotkey.Text(keys));
                }
                else if (live) _presetKeys[id] = TargetOf(group.Select(i => claims[i].owner));
                else Hotkey.Unregister(Handle, id);
            }
        }

        /// <summary>Lets go of every preset key (both kinds).</summary>
        private void UnregisterPresetKeys()
        {
            foreach (var id in _presetKeys.Keys) Hotkey.Unregister(Handle, id);
            _presetKeys.Clear();
        }

        private static ShortcutTarget TargetOf(IEnumerable<object> owners)
        {
            var target = new ShortcutTarget();
            foreach (var owner in owners)
            {
                if (owner is Preset preset) target.Overlay = preset;
                else if (owner == NextOverlayOwner) target.OverlayNext = true;
                else if (owner is FeelPreset feel) target.Feel = feel;
                else if (owner == NextFeelOwner) target.FeelNext = true;
            }
            return target;
        }

        /// <summary>
        /// Gives a preset its key ("" = none). Refused, with the reason given back, when another of the app's keys already is
        /// that key (a feel preset's may share it); "" when it was set.
        /// </summary>
        public string SetPresetHotkey(Preset preset, string keys)
        {
            var holder = KeyHolder(preset, Hotkey.Canonical(keys, bare: true), ShortcutSide.Overlay);
            if (holder.Length > 0) return holder;
            preset.Hotkey = keys;
            if (!IsPreview) PresetStore.Save(preset);
            ApplyPresetHotkeys();
            return "";
        }

        /// <summary>The next-preset key, the same way as <see cref="SetPresetHotkey"/>.</summary>
        public string SetNextPresetHotkey(string keys)
        {
            var holder = KeyHolder(NextOverlayOwner, Hotkey.Canonical(keys, bare: true), ShortcutSide.Overlay);
            if (holder.Length > 0) return holder;
            Settings.NextPresetHotkey = keys;
            SaveSettings();
            ApplyPresetHotkeys();
            return "";
        }

        /// <summary>A feel preset's key, the same way (an overlay preset's may share it).</summary>
        public string SetFeelHotkey(FeelPreset preset, string keys)
        {
            var holder = KeyHolder(preset, Hotkey.Canonical(keys, bare: true), ShortcutSide.Feel);
            if (holder.Length > 0) return holder;
            preset.Hotkey = keys;
            if (!IsPreview) FeelPresetStore.Save(preset);
            ApplyPresetHotkeys();
            return "";
        }

        /// <summary>The next-feel-preset key, the same way.</summary>
        public string SetNextFeelHotkey(string keys)
        {
            var holder = KeyHolder(NextFeelOwner, Hotkey.Canonical(keys, bare: true), ShortcutSide.Feel);
            if (holder.Length > 0) return holder;
            Settings.NextFeelHotkey = keys;
            SaveSettings();
            ApplyPresetHotkeys();
            return "";
        }

        /// <summary>A preset key pressed with the game in front (WndProc).</summary>
        private void PresetFromKey(int id)
        {
            if (_presetKeys.TryGetValue(id, out var target)) RunShortcut(target);
        }

        /// <summary>The overlay preset after the one in use in the list (after the last, the first).</summary>
        private Preset? NextOverlayPreset() => Presets.Count == 0 ? null : Presets[(Presets.IndexOf(Current) + 1) % Presets.Count];

        /// <summary>
        /// What a preset's key and a preset's controller shortcut do (2026-12-14; both kinds of presets since 2026-12-15): the
        /// same as "Usar" in the window for each preset the shortcut names, and their names over the game for 1.5 s, without
        /// taking the focus from the game. An overlay preset linked to a feel preset brings it (said too); a feel preset the
        /// same shortcut names comes after it, so it wins.
        /// </summary>
        private void RunShortcut(ShortcutTarget target)
        {
            var parts = new List<string>();
            var warn = false;
            var feelBefore = CurrentFeel;
            var overlay = target.Overlay ?? (target.OverlayNext ? NextOverlayPreset() : null);
            if (overlay != null && Presets.Contains(overlay))
            {
                if (overlay != Current) UsePreset(overlay);
                // Its changes given back from its draft are said too, and a speedometer's design gone since, in amber.
                var name = overlay.Name + (CurrentModified ? " · " + T.Get("presets.modified") : "");
                var text = T.Format(Overlay.Loaded ? "presets.hotkey.notice" : "presets.hotkey.notice.off", name);
                if (PresetNotice.Length > 0)
                {
                    text += " · " + T.Get("presets.hotkey.notice.speedoGone");
                    warn = true;
                }
                parts.Add(text);
            }
            var feel = target.Feel ?? (target.FeelNext ? NextFeelPreset() : null);
            if (feel != null && FeelPresets.Contains(feel)) UseFeelPreset(feel);
            if (feel != null || CurrentFeel != feelBefore) parts.Add(FeelNoticeText());
            if (parts.Count == 0) return;
            Overlay.Notice(string.Join(" · ", parts), warn ? Color.FromArgb(0xff, 0xb0, 0x20) : Color.FromArgb(0xc6, 0xf0, 0x1e), warn ? 3000 : 1500);
        }

        // ---- Preset controller shortcuts (the owner, 2026-12-14: switch presets from the controller, the DualSense Edge's Fn) ----

        /// <summary>What each watched controller shortcut does, by its index.</summary>
        private readonly List<ShortcutTarget> _padTargets = new List<ShortcutTarget>();
        /// <summary>The <see cref="PresetPadShortcuts.Arm"/> generation <see cref="_padTargets"/> belongs to.</summary>
        private int _padGeneration;
        /// <summary>Why a controller shortcut cannot work, by its owner (another of the same kind has the same one).</summary>
        private readonly Dictionary<object, string> _padErrors = new Dictionary<object, string>();

        /// <summary>Why a preset's controller shortcut cannot work ("" when it works, or there is none).</summary>
        public string PresetPadError(Preset preset) => _padErrors.TryGetValue(preset, out var error) ? error : "";

        /// <summary>Why the next-preset controller shortcut cannot work ("" when it works, or there is none).</summary>
        public string NextPresetPadError => _padErrors.TryGetValue(NextOverlayOwner, out var error) ? error : "";

        /// <summary>Why a feel preset's controller shortcut cannot work ("" when it works, or there is none).</summary>
        public string FeelPadError(FeelPreset preset) => _padErrors.TryGetValue(preset, out var error) ? error : "";

        /// <summary>Why the next-feel-preset controller shortcut cannot work ("" when it works, or there is none).</summary>
        public string NextFeelPadError => _padErrors.TryGetValue(NextFeelOwner, out var error) ? error : "";

        /// <summary>One text per shortcut ("" for none or one the app does not read).</summary>
        private static string PadText(string? stored) => PadShortcut.TryParse(stored, out var shortcut) ? shortcut.Text : "";

        /// <summary>Every controller shortcut of the presets, with its owner, in the order of the keys'.</summary>
        private List<(ShortcutClaim claim, object owner)> PadClaims()
        {
            var list = new List<(ShortcutClaim claim, object owner)>();
            foreach (var preset in Presets) list.Add((new ShortcutClaim(PadText(preset.PadShortcut), ShortcutSide.Overlay), preset));
            list.Add((new ShortcutClaim(PadText(Settings.NextPresetPadShortcut), ShortcutSide.Overlay), NextOverlayOwner));
            foreach (var feel in FeelPresets) list.Add((new ShortcutClaim(PadText(feel.PadShortcut), ShortcutSide.Feel), feel));
            list.Add((new ShortcutClaim(PadText(Settings.NextFeelPadShortcut), ShortcutSide.Feel), NextFeelOwner));
            return list;
        }

        /// <summary>
        /// Gives the shortcut watch every preset's controller shortcut, both kinds, and the next presets', in list order: one
        /// watched shortcut for each, or for an overlay preset and a feel preset that share one. One that another of the same
        /// kind already is (a file changed by hand: the window refuses it) is left out, with the reason, like the keys.
        /// </summary>
        private void ArmPadShortcuts()
        {
            _padTargets.Clear();
            _padErrors.Clear();
            var claims = PadClaims();
            var plan = ShortcutPlan.Of(claims.Select(c => c.claim).ToList());
            for (var i = 0; i < claims.Count; i++)
                if (plan.Clash[i] >= 0) _padErrors[claims[i].owner] = UsedBy(claims[plan.Clash[i]].owner, pad: true);
            var shortcuts = new List<PadShortcut>();
            foreach (var group in plan.Groups)
            {
                if (!PadShortcut.TryParse(claims[group[0]].claim.Key, out var shortcut)) continue;
                shortcuts.Add(shortcut);
                _padTargets.Add(TargetOf(group.Select(i => claims[i].owner)));
            }
            _padGeneration = PadShortcuts.Arm(shortcuts);
        }

        /// <summary>Which other controller shortcut already is this one and may not share it, in words ("" = none).</summary>
        private string PadHolder(object self, string shortcut, ShortcutSide side)
        {
            var claims = PadClaims();
            var at = ShortcutPlan.Holder(claims.Select(c => c.claim).ToList(), shortcut, side, claims.FindIndex(c => c.owner == self));
            return at < 0 ? "" : UsedBy(claims[at].owner, pad: true);
        }

        /// <summary>
        /// Gives a preset its controller shortcut ("" = none). Refused, with the reason given back, when another preset or the
        /// next preset already has it (a feel preset's may share it); "" when it was set. Kept in the preset's file, outside
        /// its snapshot (no "alterado").
        /// </summary>
        public string SetPresetPadShortcut(Preset preset, string shortcut)
        {
            var holder = PadHolder(preset, PadText(shortcut), ShortcutSide.Overlay);
            if (holder.Length > 0) return holder;
            preset.PadShortcut = shortcut;
            if (!IsPreview) PresetStore.Save(preset);
            ArmPadShortcuts();
            return "";
        }

        /// <summary>The next-preset controller shortcut, the same way as <see cref="SetPresetPadShortcut"/>.</summary>
        public string SetNextPresetPadShortcut(string shortcut)
        {
            var holder = PadHolder(NextOverlayOwner, PadText(shortcut), ShortcutSide.Overlay);
            if (holder.Length > 0) return holder;
            Settings.NextPresetPadShortcut = shortcut;
            SaveSettings();
            ArmPadShortcuts();
            return "";
        }

        /// <summary>A feel preset's controller shortcut, the same way (an overlay preset's may share it).</summary>
        public string SetFeelPadShortcut(FeelPreset preset, string shortcut)
        {
            var holder = PadHolder(preset, PadText(shortcut), ShortcutSide.Feel);
            if (holder.Length > 0) return holder;
            preset.PadShortcut = shortcut;
            if (!IsPreview) FeelPresetStore.Save(preset);
            ArmPadShortcuts();
            return "";
        }

        /// <summary>The next-feel-preset controller shortcut, the same way.</summary>
        public string SetNextFeelPadShortcut(string shortcut)
        {
            var holder = PadHolder(NextFeelOwner, PadText(shortcut), ShortcutSide.Feel);
            if (holder.Length > 0) return holder;
            Settings.NextFeelPadShortcut = shortcut;
            SaveSettings();
            ArmPadShortcuts();
            return "";
        }

        /// <summary>
        /// The DualSense is read for the shortcuts only while one can fire (one is set and the game is in front; the agent's
        /// suggestion, like the preset keys) or the shortcut field waits for the controller. At every tick.
        /// </summary>
        private void HoldPadReader()
        {
            if (IsPreview) return;
            PadShortcuts.Hold(PadShortcutField.Capturing != null || (PadShortcuts.Any && Game.InFront));
        }

        /// <summary>The shortcut field started or stopped waiting: the watch stops meanwhile, and the controller is read at once.</summary>
        private void PadCapturingChanged()
        {
            if (PadShortcutField.Capturing != null) PadShortcuts.StartTaking();
            else PadShortcuts.StopTaking();
            HoldPadReader();
        }

        /// <summary>
        /// A controller shortcut was pressed (posted by the reader's thread): with the game in front and no shortcut field
        /// waiting, the same as the preset's key (<see cref="RunShortcut"/>). One from a list changed since is ignored.
        /// </summary>
        private void PresetFromPad(int generation, int index)
        {
            if (IsPreview || generation != _padGeneration || index < 0 || index >= _padTargets.Count) return;
            if (!Game.InFront || PadShortcutField.Capturing != null || HotkeyField.Capturing != null) return;
            RunShortcut(_padTargets[index]);
        }

        /// <summary>
        /// What the shortcut field says while it waits for the controller: no DualSense found, the buttons held, a button
        /// that may not be alone, Bluetooth's short report (no Fn, back or mute buttons) or the controller read.
        /// </summary>
        public (string text, bool warn) PadCaptureHint()
        {
            if (!PadShortcuts.IsTaking) return ("", false);
            var sense = PadReader.Shared.Sense;
            if ((sense & SenseStatus.Open) == 0)
                return PadShortcuts.TakingMs > PadHintWaitMs ? (T.Get("padkey.hint.none"), true) : ("", false);
            var down = PadShortcuts.TakingDown;
            if (down != Core.Pad.PadButtons.None)
            {
                var alone = Core.Pad.PadShortcuts.IsOne(down) && (down & Core.Pad.PadShortcuts.Alone) != 0;
                return (T.Format(alone ? "padkey.hint.holdingAlone" : "padkey.hint.holding", PadShortcutField.Names(down)), false);
            }
            if (PadShortcuts.TakingRefused) return (T.Get("padkey.hint.alone"), true);
            if ((sense & SenseStatus.Bluetooth) != 0 && (sense & SenseStatus.Reported) != 0 && (sense & SenseStatus.Full) == 0)
                return (T.Get("padkey.hint.short"), true);
            var model = (sense & SenseStatus.Edge) != 0 ? "DualSense Edge" : "DualSense";
            var link = T.Get((sense & SenseStatus.Bluetooth) != 0 ? "padkey.link.bluetooth" : "padkey.link.usb");
            return (T.Format("padkey.hint.reading", model + " (" + link + ")"), false);
        }

        /// <summary>How long the field waits for a DualSense to be found before it says there is none (the first look is at once).</summary>
        private const long PadHintWaitMs = 1500;
    }
}
