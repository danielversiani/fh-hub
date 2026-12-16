using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ForzaPaddock.App.Cues;
using ForzaPaddock.Core.Cues;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.App.Training
{
    /// <summary>
    /// The Treino part's settings and sound (ADR-0036, stage 0): training.json, the output the cues play on, the
    /// player's own sounds and the Windows voice. Stage 0 only plays sounds when the player presses "Testar" or
    /// changes one with "Testar ao mudar" on: nothing plays while driving yet.
    /// </summary>
    internal sealed class TrainingStore : IDisposable
    {
        /// <summary>The settings, apart from settings.json (an older app that writes that file never wipes them).</summary>
        public static string SettingsFile => Path.Combine(Paths.Root, "training.json");
        /// <summary>The records list (ADR-0036, item 8).</summary>
        public static string RecordsFile => Path.Combine(Paths.Root, "records.json");
        /// <summary>The player's own sounds, copied by the app (own-xxxxxxxx.wav).</summary>
        public static string SoundsFolder => Path.Combine(Paths.Root, "sounds");

        /// <summary>A sound of the player's is cut to this (the ADR: "até 5 s").</summary>
        public const float MaxOwnSeconds = 5f;
        /// <summary>Phrases of the voice kept ready (making one takes a moment).</summary>
        private const int PhraseCache = 16;

        private readonly bool _saves;
        private readonly object _gate = new object();
        private readonly Dictionary<string, CueClip> _ownClips = new Dictionary<string, CueClip>(StringComparer.Ordinal);
        private readonly Dictionary<string, CueClip> _phrases = new Dictionary<string, CueClip>(StringComparer.Ordinal);
        private readonly Queue<string> _phraseOrder = new Queue<string>();
        private Task<List<VoiceChoice>>? _voices;

        public TrainingStore(bool saves)
        {
            _saves = saves;
            var text = Paths.ReadText(SettingsFile);
            Settings = (text == null ? null : Json.Read<TrainingSettings>(text)) ?? new TrainingSettings();
            Settings.Clean();
            Output.DeviceId = Cues.output;
            ApplyVolume();
        }

        public TrainingSettings Settings { get; }

        public CueSettings Cues => Settings.cues!;

        public CueOutput Output { get; } = new CueOutput();

        public void Save()
        {
            Settings.Clean();
            if (!_saves) return;
            try
            {
                Paths.WriteText(SettingsFile, Json.Write(Settings));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Kept in memory; written with the next change.
            }
        }

        public void ApplyVolume() => Output.Mixer.Volume = CueLevel.Gain(Cues.volume);

        /// <summary>The output the cues should use now ("" = Windows' default).</summary>
        public void ApplyOutput() => Output.DeviceId = Cues.output;

        /// <summary>One of the app's sounds, with its pitch and volume.</summary>
        public void Play(CueSound sound)
        {
            var pick = Cues.Pick(sound);
            Output.Play(CueSounds.Make(sound, pick.Pitch, CueLevel.Gain(pick.volume)));
        }

        /// <summary>One of the player's own sounds; false when its file is gone or unreadable.</summary>
        public bool Play(OwnSound own)
        {
            var clip = OwnClip(own.file);
            if (clip == null) return false;
            Output.Play(new ClipVoice(clip, CueLevel.Gain(own.volume)));
            return true;
        }

        private CueClip? OwnClip(string file)
        {
            if (!CueSettings.IsOwnFile(file)) return null;
            lock (_gate)
            {
                if (_ownClips.TryGetValue(file, out var known)) return known;
            }
            CueClip? clip;
            try
            {
                var path = Path.Combine(SoundsFolder, file);
                clip = File.Exists(path) && new FileInfo(path).Length <= WavFile.MaxBytes ? WavFile.Read(File.ReadAllBytes(path), out _) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                clip = null;
            }
            if (clip == null) return null;
            clip = clip.Canonical();
            lock (_gate) _ownClips[file] = clip;
            return clip;
        }

        /// <summary>
        /// Copies a WAV of the player's into the app's folder: the silence at the start cut, at most 5 s, 48 kHz 16-bit
        /// mono. The original file is only read. Runs away from the window's thread.
        /// </summary>
        public Task<(OwnSound? sound, string problem, bool cut)> ImportAsync(string path) => Task.Run(() =>
        {
            var sound = Import(path, out var problem, out var cut);
            return (sound, problem, cut);
        });

        private OwnSound? Import(string path, out string problem, out bool cut)
        {
            cut = false;
            CueClip? clip;
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    problem = T.Get("training.own.missing");
                    return null;
                }
                if (info.Length > WavFile.MaxBytes)
                {
                    problem = T.Get("training.own.TooBig");
                    return null;
                }
                clip = WavFile.Read(File.ReadAllBytes(path), out var wav);
                if (clip == null)
                {
                    problem = T.Get("training.own." + wav);
                    return null;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                problem = T.Format("training.own.unreadable", T.SystemError(e));
                return null;
            }
            clip = clip.TrimLeadingSilence().TrimTrailingSilence();
            if (clip.Samples.Length == 0)
            {
                problem = T.Get("training.own.silent");
                return null;
            }
            cut = clip.Seconds > MaxOwnSeconds;
            clip = clip.Cut(MaxOwnSeconds).Canonical();
            var file = "own-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".wav";
            try
            {
                if (_saves)
                {
                    Directory.CreateDirectory(SoundsFolder);
                    File.WriteAllBytes(Path.Combine(SoundsFolder, file), WavFile.Write(clip));
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problem = T.Format("training.own.unwritable", T.SystemError(e));
                return null;
            }
            lock (_gate) _ownClips[file] = clip;
            var name = Path.GetFileNameWithoutExtension(path).Trim();
            if (name.Length > CueSettings.MaxName) name = name.Substring(0, CueSettings.MaxName);
            problem = "";
            return new OwnSound { file = file, name = name, volume = 80, seconds = (float)Math.Round(clip.Seconds, 2) };
        }

        /// <summary>Forgets a sound of the player's and deletes the app's copy (never the original file).</summary>
        public void Remove(OwnSound own)
        {
            Cues.own?.Remove(own);
            Save();
            lock (_gate) _ownClips.Remove(own.file);
            if (!_saves || !CueSettings.IsOwnFile(own.file)) return;
            try
            {
                File.Delete(Path.Combine(SoundsFolder, own.file));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // In use: an orphan copy in the app's folder, harmless.
            }
        }

        /// <summary>The voices Windows has, read once (until <see cref="ForgetVoices"/>), away from the window's thread.</summary>
        public Task<List<VoiceChoice>> VoicesAsync()
        {
            lock (_gate) return _voices ??= Task.Run(() => WindowsVoice.Voices(out _));
        }

        /// <summary>Reads the voices again next time (the player may have installed one meanwhile).</summary>
        public void ForgetVoices()
        {
            lock (_gate) _voices = null;
        }

        /// <summary>The test phrase in the app's language (the player's own, or the app's).</summary>
        public string Phrase
        {
            get
            {
                var own = T.Portuguese ? Cues.phrasePt : Cues.phraseEn;
                return own.Length > 0 ? own : T.Get("training.voice.sample");
            }
        }

        /// <summary>
        /// Says a phrase with the chosen voice (or the first in the app's language). "" when it plays, else why not;
        /// <paramref name="noVoice"/> when Windows has no voice in the app's language (then a tone plays instead, as the
        /// ADR says the cues will do).
        /// </summary>
        public Task<(string problem, bool noVoice)> SayAsync(string text) => Task.Run(async () =>
        {
            var voices = await VoicesAsync().ConfigureAwait(false);
            var voice = WindowsVoice.Pick(voices, Cues.voice);
            if (voice == null)
            {
                Play(CueSound.Beep);
                return (T.Get(voices.Count == 0 ? "training.voice.none" : "training.voice.noneInLanguage"), true);
            }
            var key = voice.Id + "\n" + text;
            CueClip? clip;
            lock (_gate) _phrases.TryGetValue(key, out clip);
            if (clip == null)
            {
                clip = WindowsVoice.Speak(text, voice, out var problem);
                if (clip == null) return (problem, false);
                lock (_gate)
                {
                    _phrases[key] = clip;
                    _phraseOrder.Enqueue(key);
                    while (_phraseOrder.Count > PhraseCache) _phrases.Remove(_phraseOrder.Dequeue());
                }
            }
            Output.Say(new ClipVoice(clip, CueLevel.Gain(Cues.voiceVolume)));
            return ("", false);
        });

        /// <summary>Every sound back to how it came (the output and the player's own sounds stay).</summary>
        public void Defaults()
        {
            var fresh = new CueSettings();
            Cues.volume = fresh.volume;
            Cues.sounds = CueSettings.DefaultSounds();
            Cues.voice = fresh.voice;
            Cues.voiceVolume = fresh.voiceVolume;
            Cues.phrasePt = "";
            Cues.phraseEn = "";
            Cues.testOnChange = fresh.testOnChange;
            foreach (var own in Cues.own ?? new List<OwnSound>()) own.volume = 80;
            ApplyVolume();
            Save();
        }

        public void Dispose() => Output.Dispose();
    }
}
