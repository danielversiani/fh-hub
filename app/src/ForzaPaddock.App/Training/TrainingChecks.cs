using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.App.Cues;
using ForzaPaddock.Core.Cues;
using ForzaPaddock.Core.Telemetry;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.App.Training
{
    /// <summary>
    /// Checks of the Treino part without a window and without playing anything (ADR-0036, stage 0): the sounds as WAV
    /// files to listen to, and the records list built from a copy of the laps, as counts.
    /// </summary>
    internal static class TrainingChecks
    {
        private const int Rate = CueClip.CanonicalRate;

        /// <summary>
        /// <c>--preview-sounds &lt;folder&gt;</c>: every app sound at each pitch (at the default volume, through the same
        /// mixer and limiter the app uses), the voice dipping under a beep, a phrase of the Windows voice in Portuguese
        /// and in English, all the sounds and then the voices in a row in amostras-treino.wav, and sounds.txt with the
        /// numbers. Nothing is played.
        /// </summary>
        public static void Sounds(string folder)
        {
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            report.AppendLine("file\tseconds\tpeak\trms\tzeroCrossHz");
            var row = new List<float>();
            var gain = CueLevel.Gain(new CueSoundPick().volume);
            foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
            {
                foreach (CuePitch pitch in Enum.GetValues(typeof(CuePitch)))
                {
                    var samples = Mix(m => m.Play(CueSounds.Make(sound, pitch, gain)));
                    var name = sound.ToString().ToLowerInvariant() + "-" + pitch.ToString().ToLowerInvariant() + ".wav";
                    Save(folder, name, samples, report);
                    row.AddRange(samples);
                    Silence(row, 0.25);
                }
                Silence(row, 0.45);
            }

            // The voice: the language the app is in first (the owner's), then the other.
            var original = T.Portuguese;
            var voices = WindowsVoice.Voices(out var voiceError);
            report.AppendLine();
            report.AppendLine("voices installed\t" + voices.Count.ToString(CultureInfo.InvariantCulture) + (voiceError.Length > 0 ? "\terror" : ""));
            float[]? first = null;
            var spoken = new List<float[]>();
            foreach (var portuguese in original ? new[] { true, false } : new[] { false, true })
            {
                T.Use(portuguese ? "pt" : "en");
                var tag = portuguese ? "pt" : "en";
                var voice = WindowsVoice.Pick(voices, "");
                if (voice == null)
                {
                    report.AppendLine("voice-" + tag + "\tnone in this language");
                    continue;
                }
                var clock = Stopwatch.StartNew();
                var clip = WindowsVoice.Speak(T.Get("training.voice.sample"), voice, out var problem);
                var ms = clock.ElapsedMilliseconds;
                if (clip == null)
                {
                    report.AppendLine("voice-" + tag + "\tfailed\t" + problem.Length.ToString(CultureInfo.InvariantCulture));
                    continue;
                }
                var samples = Mix(m => m.Say(new ClipVoice(clip, CueLevel.Gain(new CueSettings().voiceVolume))));
                Save(folder, "voice-" + tag + ".wav", samples, report);
                report.AppendLine("voice-" + tag + "\tlanguage " + voice.Language + "\tmade in " + ms.ToString(CultureInfo.InvariantCulture) + " ms");
                first ??= samples;
                spoken.Add(samples);
            }
            T.Use(original ? "pt" : "en");

            // The voice going down under a beep (or a steady tone standing for it, without a voice).
            var speech = first != null ? new ClipVoice(new CueClip(first, Rate), 1f) : (CueVoice)new ToneVoice(new[] { 700f }, new[] { 1f }, 1.5f, 0.4f);
            var duck = Mix(m =>
            {
                m.Say(speech);
            }, beepAt: 0.4f);
            Save(folder, "duck.wav", duck, report);

            // Then each voice made, the app's language first.
            foreach (var voice in spoken)
            {
                Silence(row, 0.4);
                row.AddRange(voice);
            }
            Silence(row, 0.3);
            File.WriteAllBytes(Path.Combine(folder, "amostras-treino.wav"), WavFile.Write(new CueClip(row.ToArray(), Rate)));
            report.AppendLine("amostras-treino.wav\t" + (row.Count / (double)Rate).ToString("0.00", CultureInfo.InvariantCulture));
            File.WriteAllText(Path.Combine(folder, "sounds.txt"), report.ToString(), new UTF8Encoding(false));
        }

        /// <summary>What the app's mixer makes of a start (stereo at 48 kHz, the left channel), until it goes quiet.</summary>
        private static float[] Mix(Action<CueMixer> start, float beepAt = -1f)
        {
            var mixer = new CueMixer(Rate) { Volume = CueLevel.Gain(new CueSettings().volume) };
            start(mixer);
            var output = new List<float>();
            const int block = 480;
            var buffer = new float[block * 2];
            var beeped = beepAt < 0;
            while (mixer.Playing || !beeped)
            {
                if (!beeped && output.Count >= beepAt * Rate)
                {
                    mixer.Play(CueSounds.Make(CueSound.Beep, CuePitch.Mid, CueLevel.Gain(80)));
                    beeped = true;
                }
                mixer.Render(buffer, block, 2);
                for (var i = 0; i < block; i++) output.Add(buffer[i * 2]);
                if (output.Count > Rate * 30) break;
            }
            // The tail of silence of the last block.
            var last = output.FindLastIndex(v => v != 0f);
            return output.Take(last + 1).ToArray();
        }

        private static void Save(string folder, string name, float[] samples, StringBuilder report)
        {
            File.WriteAllBytes(Path.Combine(folder, name), WavFile.Write(new CueClip(samples, Rate)));
            double sum = 0;
            var crossings = 0;
            for (var i = 0; i < samples.Length; i++)
            {
                sum += samples[i] * samples[i];
                if (i > 0 && (samples[i - 1] < 0) != (samples[i] < 0)) crossings++;
            }
            var seconds = samples.Length / (double)Rate;
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}\t{1:0.000}\t{2:0.000}\t{3:0.000}\t{4:0}",
                name, seconds, samples.Length == 0 ? 0 : samples.Max(Math.Abs), samples.Length == 0 ? 0 : Math.Sqrt(sum / samples.Length),
                seconds > 0 ? crossings / 2.0 / seconds : 0));
        }

        private static void Silence(List<float> row, double seconds) => row.AddRange(new float[(int)(seconds * Rate)]);

        /// <summary>
        /// <c>--records-check &lt;laps folder&gt; &lt;report&gt;</c>: builds the records list from a folder of laps (a copy of
        /// the player's) as the app does the first time, and writes counts only (no car, route or player names). The list
        /// itself goes next to the report (&lt;report&gt;.records.json), for checking; the folder of laps is only read.
        /// </summary>
        public static void Records(string lapsFolder, string reportFile)
        {
            var laps = new LapStore(lapsFolder);
            var matcher = RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json"));
            var stored = laps.List();
            stored.Reverse();
            var book = new RecordBook();
            int read = 0, unreadable = 0, circuits = 0, sprints = 0, broke = 0, rewoundTrue = 0, rewoundFalse = 0, rewoundUnknown = 0;
            var perKind = new Dictionary<string, int> { ["car"] = 0, ["class"] = 0, ["any"] = 0 };
            var clock = Stopwatch.StartNew();
            foreach (var info in stored)
            {
                var facts = RecordsStore.Read(laps, info.file);
                if (facts == null)
                {
                    unreadable++;
                    continue;
                }
                read++;
                if (facts.IsLap) circuits++;
                else sprints++;
                if (facts.Rewound == true) rewoundTrue++;
                else if (facts.Rewound == false) rewoundFalse++;
                else rewoundUnknown++;
                if (book.Add(facts) == null) continue;
                broke++;
                foreach (var fall in book.LastFalls) perKind[fall.kind]++;
            }
            var buildMs = clock.ElapsedMilliseconds;
            var named = 0;
            var custom = 0;
            foreach (var route in book.Routes)
            {
                var points = (route.line ?? new List<float[]>()).Select(p => ((double)p[1], (double)p[2])).ToList();
                if (matcher.Match(points, route.isLap, out _) != null) named++;
                else custom++;
            }
            var bests = book.File.bests ?? new List<RecordBest>();
            var rows = book.Rows;
            var text = RecordsJson.Write(book.File);
            var again = RecordsJson.Read(text, out var problem);
            var roundTrip = again != null && RecordsJson.Write(again) == text;
            File.WriteAllText(reportFile + ".records.json", text, new UTF8Encoding(false));

            var r = new StringBuilder();
            void Line(string label, object value) => r.AppendLine(label + "\t" + Convert.ToString(value, CultureInfo.InvariantCulture));
            Line("lap files", stored.Count);
            Line("read", read);
            Line("unreadable or without a line", unreadable);
            Line("circuit laps", circuits);
            Line("sprint runs", sprints);
            Line("rewound: true / false / unknown (older files)", rewoundTrue + " / " + rewoundFalse + " / " + rewoundUnknown);
            Line("routes", book.Routes.Count);
            Line("routes the game's shapes name / own (custom)", named + " / " + custom);
            Line("first times of a car (class) on a route (bases, no record)", bests.Count(b => b.kind == "car"));
            Line("laps that broke a record", broke);
            Line("laps that broke: car / class / any car", perKind["car"] + " / " + perKind["class"] + " / " + perKind["any"]);
            Line("rows in the list (an event's laps share one)", rows.Count);
            Line("rows with: car / class / any car", rows.Count(x => x.Shown(RecordKind.Car) != null) + " / " + rows.Count(x => x.Shown(RecordKind.Class) != null) + " / " + rows.Count(x => x.Shown(RecordKind.Any) != null));
            Line("rows that joined several laps", rows.Count(x => x.laps > 1));
            Line("rows from older files (rewind unknown)", rows.Count(x => x.unknownRewind));
            Line("first lap / last lap (UTC)", (stored.Count > 0 ? stored[0].recordedAt : "-") + " / " + (stored.Count > 0 ? stored[stored.Count - 1].recordedAt : "-"));
            Line("build ms", buildMs);
            Line("records.json bytes", Encoding.UTF8.GetByteCount(text));
            Line("records.json reads back the same", roundTrip + " (" + problem + ")");
            File.WriteAllText(reportFile, r.ToString(), new UTF8Encoding(false));
        }
    }
}
