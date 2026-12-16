using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using ForzaPaddock.Core.Cues;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace ForzaPaddock.App.Cues
{
    /// <summary>A voice installed in Windows.</summary>
    internal sealed class VoiceChoice
    {
        public VoiceChoice(string id, string name, string language)
        {
            Id = id;
            Name = name;
            Language = language;
        }

        public string Id { get; }
        public string Name { get; }
        /// <summary>"pt-BR", "en-US"…</summary>
        public string Language { get; }
    }

    /// <summary>
    /// The Windows voice (ADR-0036, item 6; the owner, 2026-12-13: "pode ser a voz do windows inicialmente pra testar e
    /// depois qq coisa mudamos"): the phrase is made on the player's PC by Windows' own speech, in the app's language,
    /// and played like any other cue. Nothing recorded of Microsoft's voices ships with the app. Making a phrase takes a
    /// moment, so it is always made away from the window's thread.
    /// </summary>
    internal static class WindowsVoice
    {
        /// <summary>Every phrase's peak, before the voice's volume (a little under full, for the resampling's ripples).</summary>
        public const float VoicePeak = 0.9f;

        /// <summary>The voices Windows has, or an empty list when its speech cannot be used here.</summary>
        public static List<VoiceChoice> Voices(out string error)
        {
            error = "";
            try
            {
                return SpeechSynthesizer.AllVoices.Select(v => new VoiceChoice(v.Id, v.DisplayName, v.Language)).ToList();
            }
            catch (Exception e) when (e is TypeLoadException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.COMException)
            {
                error = T.SystemError(e);
                return new List<VoiceChoice>();
            }
        }

        /// <summary>Whether a voice speaks the app's language ("pt" or "en").</summary>
        public static bool SpeaksAppLanguage(VoiceChoice voice) =>
            voice.Language.StartsWith(T.Portuguese ? "pt" : "en", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The voice to use: the chosen one when it is installed, else the first in the app's language (Brazilian
        /// Portuguese first in Portuguese); null when Windows has none in the app's language.
        /// </summary>
        public static VoiceChoice? Pick(IReadOnlyList<VoiceChoice> voices, string chosenId)
        {
            var chosen = voices.FirstOrDefault(v => v.Id == chosenId);
            if (chosen != null) return chosen;
            var own = voices.Where(SpeaksAppLanguage).ToList();
            return own.FirstOrDefault(v => v.Language.Equals(T.Portuguese ? "pt-BR" : "en-US", StringComparison.OrdinalIgnoreCase)) ?? own.FirstOrDefault();
        }

        /// <summary>
        /// A phrase as a clip at the app's rate, its silences cut, or null with the reason. Takes a moment: never on the
        /// window's thread.
        /// </summary>
        public static CueClip? Speak(string text, VoiceChoice voice, out string problem)
        {
            problem = "";
            try
            {
                using (var synth = new SpeechSynthesizer())
                {
                    var info = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Id == voice.Id);
                    if (info == null)
                    {
                        problem = T.Get("training.voice.gone");
                        return null;
                    }
                    synth.Voice = info;
                    using (var stream = synth.SynthesizeTextToStreamAsync(text).AsTask().GetAwaiter().GetResult())
                    {
                        var size = (uint)Math.Min(stream.Size, (ulong)WavFile.MaxBytes);
                        var bytes = new byte[size];
                        using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                        {
                            reader.LoadAsync(size).AsTask().GetAwaiter().GetResult();
                            reader.ReadBytes(bytes);
                        }
                        var clip = WavFile.Read(bytes, out var wav);
                        if (clip == null)
                        {
                            problem = T.Format("training.voice.failed", wav.ToString());
                            return null;
                        }
                        // The same peak for every voice: some come out at half the level of others.
                        return clip.TrimLeadingSilence().TrimTrailingSilence().Canonical().Normalise(VoicePeak);
                    }
                }
            }
            catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException)
            {
                problem = T.Format("training.voice.failed", T.SystemError(e));
                return null;
            }
        }
    }
}
