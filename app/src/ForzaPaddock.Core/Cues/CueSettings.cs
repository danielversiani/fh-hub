using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>
    /// How the training cues sound (Treino › Avisos; ADR-0036, item 6): the output, the volumes, the pitch and volume
    /// of each of the app's sounds, the player's own sounds and the Windows voice. Kept in training.json, apart from
    /// the app's settings. The numbers are the agent's suggestion, to be confirmed with the owner.
    /// </summary>
    [DataContract]
    public sealed class CueSettings
    {
        /// <summary>The player's own sounds kept at most.</summary>
        public const int MaxOwn = 8;
        /// <summary>The longest name of an own sound.</summary>
        public const int MaxName = 40;

        /// <summary>"" = Windows' default output (the owner: "Saída padrão do Windows"); else the output's id.</summary>
        [DataMember(Order = 1)] public string output = "";
        /// <summary>The chosen output's name, to say which one is missing when it is gone.</summary>
        [DataMember(Order = 2)] public string outputName = "";
        /// <summary>The overall volume, 0–100.</summary>
        [DataMember(Order = 3)] public int volume = 80;
        /// <summary>The pitch and volume of each of the app's sounds.</summary>
        [DataMember(Order = 4)] public List<CueSoundPick>? sounds = DefaultSounds();
        /// <summary>The player's own sounds, copied into the app's folder.</summary>
        [DataMember(Order = 5)] public List<OwnSound>? own = new List<OwnSound>();
        /// <summary>The Windows voice's id; "" = automatic (one in the app's language).</summary>
        [DataMember(Order = 6)] public string voice = "";
        /// <summary>The voice's volume, 0–100.</summary>
        [DataMember(Order = 7)] public int voiceVolume = 90;
        /// <summary>The test phrase in Portuguese and in English ("" = the app's own).</summary>
        [DataMember(Order = 8)] public string phrasePt = "";
        [DataMember(Order = 9)] public string phraseEn = "";
        /// <summary>"Testar ao mudar": a sound plays when its pitch or volume changes.</summary>
        [DataMember(Order = 10)] public bool testOnChange = true;

        /// <summary>The reader does not run the initialisers above: an older or smaller file would come back with zeros.</summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new CueSettings();
            foreach (var field in typeof(CueSettings).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public static List<CueSoundPick> DefaultSounds() =>
            Enum.GetValues(typeof(CueSound)).Cast<CueSound>().Select(s => new CueSoundPick { sound = s.ToString() }).ToList();

        private static readonly Regex OwnFile = new Regex("^own-[0-9a-f]{8}\\.wav$", RegexOptions.CultureInvariant);

        /// <summary>An own sound's file name the app makes (and the only kind it reads or deletes).</summary>
        public static bool IsOwnFile(string file) => file != null && OwnFile.IsMatch(file);

        /// <summary>Puts every value back in range, restores missing or unknown sounds and drops own sounds whose file name is not the app's.</summary>
        public void Clean()
        {
            output ??= "";
            outputName ??= "";
            if (outputName.Length > 120) outputName = outputName.Substring(0, 120);
            volume = Percent(volume);
            voice ??= "";
            voiceVolume = Percent(voiceVolume);
            phrasePt = Phrase(phrasePt);
            phraseEn = Phrase(phraseEn);
            var picks = new List<CueSoundPick>();
            foreach (CueSound s in Enum.GetValues(typeof(CueSound)))
            {
                var pick = sounds?.FirstOrDefault(p => p != null && p.sound == s.ToString()) ?? new CueSoundPick { sound = s.ToString() };
                if (!Enum.TryParse<CuePitch>(pick.pitch, out var pitch) || !Enum.IsDefined(typeof(CuePitch), pitch)) pick.pitch = nameof(CuePitch.Mid);
                pick.volume = Percent(pick.volume);
                picks.Add(pick);
            }
            sounds = picks;
            var kept = new List<OwnSound>();
            foreach (var o in own ?? new List<OwnSound>())
            {
                if (o == null || !IsOwnFile(o.file) || kept.Any(k => k.file == o.file)) continue;
                o.name = (o.name ?? "").Trim();
                if (o.name.Length > MaxName) o.name = o.name.Substring(0, MaxName);
                o.volume = Percent(o.volume);
                if (float.IsNaN(o.seconds) || o.seconds < 0f) o.seconds = 0f;
                kept.Add(o);
                if (kept.Count == MaxOwn) break;
            }
            own = kept;
        }

        /// <summary>The pick of one of the app's sounds (after <see cref="Clean"/>).</summary>
        public CueSoundPick Pick(CueSound sound)
        {
            var pick = sounds?.FirstOrDefault(p => p.sound == sound.ToString());
            if (pick != null) return pick;
            pick = new CueSoundPick { sound = sound.ToString() };
            (sounds ??= new List<CueSoundPick>()).Add(pick);
            return pick;
        }

        private static int Percent(int v) => Math.Max(0, Math.Min(100, v));

        private static string Phrase(string? text)
        {
            var t = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return t.Length > 120 ? t.Substring(0, 120) : t;
        }
    }

    /// <summary>One of the app's sounds: its pitch and volume.</summary>
    [DataContract]
    public sealed class CueSoundPick
    {
        /// <summary>A <see cref="CueSound"/> name.</summary>
        [DataMember(Order = 1)] public string sound = "";
        /// <summary>A <see cref="CuePitch"/> name.</summary>
        [DataMember(Order = 2)] public string pitch = nameof(CuePitch.Mid);
        /// <summary>0–100.</summary>
        [DataMember(Order = 3)] public int volume = 80;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            sound = "";
            pitch = nameof(CuePitch.Mid);
            volume = 80;
        }

        public CuePitch Pitch => Enum.TryParse<CuePitch>(pitch, out var p) ? p : CuePitch.Mid;
    }

    /// <summary>A sound of the player's own, copied (trimmed, 48 kHz, 16-bit mono) into the app's folder.</summary>
    [DataContract]
    public sealed class OwnSound
    {
        /// <summary>"own-xxxxxxxx.wav" in the app's sounds folder: never a path.</summary>
        [DataMember(Order = 1)] public string file = "";
        /// <summary>The original file's name without its extension (up to 40 characters).</summary>
        [DataMember(Order = 2)] public string name = "";
        /// <summary>0–100.</summary>
        [DataMember(Order = 3)] public int volume = 80;
        /// <summary>Its length (s), for the list.</summary>
        [DataMember(Order = 4)] public float seconds;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            file = "";
            name = "";
            volume = 80;
        }
    }
}
