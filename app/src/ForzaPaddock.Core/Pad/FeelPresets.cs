using System;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// A feel preset, "preset de vibração" (the name is the agent's suggestion; the owner, 2026-12-15: "Quero também colocar a
    /// possibilidade de criar presets de configurações do feedback do controle que podem ser salvos e com a opção de atalho
    /// também. Se a pessoa quiser ter uma configuração pra pista e outra pra terra, por exemplo."): a whole copy of the
    /// DualSense's live effects (<see cref="PadFeel"/>) and the Xbox's (<see cref="XboxFeel"/>, which the tablet output uses
    /// too), with a keyboard shortcut and a controller shortcut of its own, like an overlay preset's. One JSON file each, in
    /// the app's feel-presets folder. What says whether the app drives a controller at all stays app-wide
    /// (<see cref="FeelSnapshot"/>).
    /// </summary>
    [DataContract]
    public sealed class FeelPreset
    {
        [DataMember(Order = 1)] public string Name = "";
        [DataMember(Order = 2)] public PadFeel? DualSense;
        [DataMember(Order = 3)] public XboxFeel? Xbox;

        /// <summary>The key that switches to it with the game in front ("" = none), as the app's Hotkey.Text writes it.</summary>
        [DataMember(Order = 4)] public string Hotkey = "";

        /// <summary>The controller shortcut that switches to it ("" = none), as <see cref="Pad.PadShortcut.Text"/> writes it.</summary>
        [DataMember(Order = 5)] public string PadShortcut = "";

        /// <summary>The reader does not run the initialisers: a file without a part comes back with none, not null.</summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            Name = "";
            DualSense = null;
            Xbox = null;
            Hotkey = "";
            PadShortcut = "";
        }

        /// <summary>Fills what an older or hand-edited file lacks (a controller's part missing: its defaults) and pulls numbers into range.</summary>
        public FeelPreset Clean()
        {
            if (Name == null) Name = "";
            if (Hotkey == null) Hotkey = "";
            if (PadShortcut == null) PadShortcut = "";
            DualSense = (DualSense ?? new PadFeel()).Clean();
            Xbox = (Xbox ?? new XboxFeel()).Clean();
            return this;
        }
    }

    /// <summary>
    /// The feel in use against a preset's: taking it, putting it back and telling whether it changed. A preset keeps every
    /// setting of <see cref="PadFeel"/> and <see cref="XboxFeel"/> but the app-wide switches (the agent's suggestion): the
    /// live effects' own on/off on each page (the player may use another program for one controller), "test on change"
    /// (how the page behaves) and the XInput fold (a fact of how the Xbox controller is connected). A setting added to
    /// either later goes into the presets by itself.
    /// </summary>
    public static class FeelSnapshot
    {
        private static readonly string[] PadAppWide = { nameof(PadFeel.live), nameof(PadFeel.tryOnChange) };
        private static readonly string[] XboxAppWide = { nameof(XboxFeel.live), nameof(XboxFeel.foldTriggers) };

        /// <summary>A preset of this name with copies of the feel now (nothing shared with the live objects).</summary>
        public static FeelPreset Take(string name, PadFeel pad, XboxFeel xbox) =>
            new FeelPreset { Name = name, DualSense = Copy(pad), Xbox = Copy(xbox) };

        /// <summary>A copy that shares nothing with <paramref name="feel"/> (through its own JSON: every field, exactly).</summary>
        public static PadFeel Copy(PadFeel feel) => Json.Read<PadFeel>(Json.Write(feel, indent: false)) ?? new PadFeel();

        /// <inheritdoc cref="Copy(PadFeel)"/>
        public static XboxFeel Copy(XboxFeel feel) => Json.Read<XboxFeel>(Json.Write(feel, indent: false)) ?? new XboxFeel();

        /// <summary>
        /// Puts the preset's feel into the live objects, in place: the controllers' labs, the tablet output and the settings
        /// hold them, and the telemetry thread reads them. Every field is replaced whole (a fresh copy of each effect), so a
        /// packet sees one effect's old settings or its new ones, never half of each. The app-wide switches stay.
        /// </summary>
        public static void Apply(FeelPreset preset, PadFeel pad, XboxFeel xbox)
        {
            preset.Clean();
            Into(Copy(preset.DualSense!), pad, PadAppWide);
            Into(Copy(preset.Xbox!), xbox, XboxAppWide);
        }

        /// <summary>
        /// A text that is the same for two feels exactly when every setting a preset keeps is the same (the app-wide switches
        /// left out): the "alterado" check compares the live feel's with the preset's. Both are cleaned first (a missing effect
        /// is its default), so a file filled in when read matches the feel it was taken from.
        /// </summary>
        public static string Key(PadFeel pad, XboxFeel xbox)
        {
            var p = Copy(pad).Clean();
            var x = Copy(xbox).Clean();
            p.live = false;
            p.tryOnChange = false;
            x.live = false;
            x.foldTriggers = true;
            return Json.Write(p, indent: false) + Json.Write(x, indent: false);
        }

        /// <summary>The same text for a preset's feel (as read: the store cleans each file once).</summary>
        public static string Key(FeelPreset preset) => Key(preset.DualSense ?? new PadFeel(), preset.Xbox ?? new XboxFeel());

        private static void Into<T>(T from, T to, string[] keep)
        {
            foreach (var field in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (Array.IndexOf(keep, field.Name) >= 0 || field.GetCustomAttribute<DataMemberAttribute>() == null) continue;
                field.SetValue(to, field.GetValue(from));
            }
        }
    }
}
