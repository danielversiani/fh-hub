using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.App.Cues;
using ForzaPaddock.App.Training;
using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Treino › Avisos (ADR-0036, stage 0): where the cues play, the overall volume, the app's sounds with their pitch
    /// and volume, the player's own sounds and the Windows voice, each with "Testar". Nothing plays while driving yet:
    /// the cues come with the next stages.
    /// </summary>
    internal sealed class CuesPage : Page
    {
        private readonly MainForm _app;
        private readonly TrainingStore _store;
        private readonly Card _status;
        private readonly Stat _outputStat = new Stat(T.Get("training.stat.output"));
        private readonly Stat _voiceStat = new Stat(T.Get("training.stat.voice"));
        private readonly Stat _soundStat = new Stat(T.Get("training.stat.sound"));
        private readonly TextBlock _statusMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly ChoiceRow _output;
        private readonly SliderRow _volume;
        private readonly Toggle _testOnChange = new Toggle(T.Get("training.testOnChange"), T.Get("training.testOnChange.description"));
        private readonly List<(CueSound sound, ChoiceRow pitch, SliderRow volume)> _sounds = new List<(CueSound, ChoiceRow, SliderRow)>();
        private readonly Card _own;
        /// <summary>Made again with the own sounds' rows (clearing the card disposes its controls).</summary>
        private TextBlock _ownMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly ChoiceRow _voice;
        private readonly SliderRow _voiceVolume;
        private readonly Field _phrase = new Field();
        private readonly TextBlock _voiceMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        /// <summary>Waits for the player to stop moving a setting before "Testar ao mudar" plays it.</summary>
        private readonly Timer _tryTimer = new Timer { Interval = 450 };
        private Action? _tryLater;
        private List<VoiceChoice> _voices = new List<VoiceChoice>();
        private bool _listing;
        private bool _speaking;
        private string _shownState = "";

        public CuesPage(MainForm app, TrainingStore store) : base(T.Get("page.training.cues"))
        {
            _app = app;
            _store = store;
            var cues = store.Cues;

            _status = Content.Add(new Card(T.Get("training.eyebrow"), T.Get("training.cues.title"), T.Get("training.cues.description")) { Highlight = true });
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            stats.Add(_outputStat);
            stats.Add(_voiceStat);
            stats.Add(_soundStat);
            _status.Add(_statusMessage);

            var output = Content.Add(new Card(T.Get("training.output.eyebrow"), T.Get("training.output.title"), T.Get("training.output.description")));
            _output = output.Add(new ChoiceRow(T.Get("training.output"), Outputs(new List<AudioOutput>())) { Help = T.Get("training.output.help") });
            _output.SetQuietly(cues.output);
            _output.ValueChanged += (s, e) =>
            {
                cues.output = _output.Value;
                cues.outputName = _output.Value.Length == 0 ? "" : _outputNames.TryGetValue(_output.Value, out var name) ? name : "";
                _store.ApplyOutput();
                _store.Save();
                TryLater(() => _store.Play(CueSound.Beep));
                ShowStatus();
            };
            _volume = output.Add(new SliderRow(T.Get("training.volume.all"), 0, 100, 5, Percent) { Help = T.Get("training.volume.all.help") });
            _volume.SetQuietly(cues.volume);
            _volume.ValueChanged += (s, e) =>
            {
                cues.volume = (int)_volume.Value;
                _store.ApplyVolume();
                _store.Save();
                TryLater(() => _store.Play(CueSound.Beep));
            };
            output.Add(_testOnChange);
            _testOnChange.SetQuietly(cues.testOnChange);
            _testOnChange.CheckedChanged += (s, e) =>
            {
                cues.testOnChange = _testOnChange.Checked;
                _store.Save();
            };
            var outputButtons = output.Add(new Row { Gap = Theme.S(10) });
            outputButtons.Add(new PillButton(T.Get("training.output.refresh"), PillKind.Secondary, Theme.Glyph.Refresh, (s, e) => ListOutputs()));
            outputButtons.Add(new PillButton(T.Get("training.stop"), PillKind.Ghost, Theme.Glyph.Stop, (s, e) => _store.Output.StopSounds()));
            output.Add(new TextBlock(T.Get("training.output.latency"), Theme.Body(9f), Theme.Muted));

            var sounds = Content.Add(new Card(T.Get("training.sounds.eyebrow"), T.Get("training.sounds.title"), T.Get("training.sounds.description")));
            var pitches = Enum.GetValues(typeof(CuePitch)).Cast<CuePitch>().Select(p => (p.ToString(), T.Get("training.pitch." + p))).ToList();
            foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
            {
                var pick = cues.Pick(sound);
                var pitch = sounds.Add(new ChoiceRow(T.Get("training.sound." + sound), pitches) { Help = T.Get("training.sound." + sound + ".help") });
                pitch.SetQuietly(pick.Pitch.ToString());
                var volume = sounds.Add(new SliderRow(T.Get("training.volume"), 0, 100, 5, Percent));
                volume.SetQuietly(pick.volume);
                var s0 = sound;
                pitch.ValueChanged += (s, e) =>
                {
                    _store.Cues.Pick(s0).pitch = pitch.Value;
                    _store.Save();
                    TryLater(() => _store.Play(s0));
                };
                volume.ValueChanged += (s, e) =>
                {
                    _store.Cues.Pick(s0).volume = (int)volume.Value;
                    _store.Save();
                    TryLater(() => _store.Play(s0));
                };
                _sounds.Add((sound, pitch, volume));
            }
            Row? tests = null;
            var n = 0;
            foreach (CueSound sound in Enum.GetValues(typeof(CueSound)))
            {
                if (n++ % 4 == 0) tests = sounds.Add(new Row { Gap = Theme.S(8) });
                var s0 = sound;
                tests!.Add(new PillButton(T.Get("training.sound." + sound), PillKind.Secondary, Theme.Glyph.Play, (s, e) => _store.Play(s0)));
            }

            _own = Content.Add(new Card(T.Get("training.own.eyebrow"), T.Get("training.own.title"), T.Get("training.own.description")));
            ShowOwn();

            var voice = Content.Add(new Card(T.Get("training.voice.eyebrow"), T.Get("training.voice.title"), T.Get("training.voice.description")));
            _voice = voice.Add(new ChoiceRow(T.Get("training.voice"), Voices()) { Help = T.Get("training.voice.help") });
            _voice.SetQuietly(cues.voice);
            _voice.ValueChanged += (s, e) =>
            {
                _store.Cues.voice = _voice.Value;
                _store.Save();
                ShowStatus();
                TryLater(Speak);
            };
            _voiceVolume = voice.Add(new SliderRow(T.Get("training.volume"), 0, 100, 5, Percent));
            _voiceVolume.SetQuietly(cues.voiceVolume);
            _voiceVolume.ValueChanged += (s, e) =>
            {
                _store.Cues.voiceVolume = (int)_voiceVolume.Value;
                _store.Save();
                TryLater(Speak);
            };
            voice.Add(new TextBlock(T.Get("training.voice.phrase"), Theme.Body(9f), Theme.Text));
            voice.Add(_phrase);
            _phrase.Box.MaxLength = 120;
            _phrase.Box.Text = T.Portuguese ? cues.phrasePt : cues.phraseEn;
            _phrase.Cue = T.Get("training.voice.sample");
            _phrase.Box.TextChanged += (s, e) =>
            {
                if (T.Portuguese) _store.Cues.phrasePt = _phrase.Box.Text;
                else _store.Cues.phraseEn = _phrase.Box.Text;
                _store.Save();
            };
            var voiceButtons = voice.Add(new Row { Gap = Theme.S(10) });
            voiceButtons.Add(new PillButton(T.Get("training.voice.listen"), PillKind.Secondary, Theme.Glyph.Play, (s, e) => Speak()));
            voice.Add(_voiceMessage);

            var end = Content.Add(new Row { Gap = Theme.S(10) });
            end.Add(new PillButton(T.Get("training.defaults"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Defaults()));

            _tryTimer.Tick += (s, e) =>
            {
                _tryTimer.Stop();
                var action = _tryLater;
                _tryLater = null;
                if (action != null && _store.Cues.testOnChange) action();
            };
            ShowStatus();
        }

        private readonly Dictionary<string, string> _outputNames = new Dictionary<string, string>(StringComparer.Ordinal);

        private static string Percent(float v) => v.ToString("0", T.Culture) + "%";

        public override void Entered()
        {
            ListOutputs();
            _store.ForgetVoices();
            ListVoices();
            ShowStatus();
        }

        public override void Tick() => ShowStatus();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tryTimer.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>"Testar ao mudar": plays once the player stops moving the setting.</summary>
        private void TryLater(Action play)
        {
            if (!_store.Cues.testOnChange) return;
            _tryLater = play;
            _tryTimer.Stop();
            _tryTimer.Start();
        }

        /// <summary>The outputs Windows has, listed away from the window's thread.</summary>
        private void ListOutputs()
        {
            if (_listing) return;
            _listing = true;
            Task.Run(() => CoreAudio.Outputs(out _)).ContinueWith(t => Back(() =>
            {
                _listing = false;
                if (t.Status != TaskStatus.RanToCompletion) return;
                _outputNames.Clear();
                foreach (var o in t.Result) _outputNames[o.Id] = o.Name;
                _output.SetOptions(Outputs(t.Result));
                ShowStatus();
            }), TaskScheduler.Default);
        }

        private IEnumerable<(string value, string label)> Outputs(List<AudioOutput> outputs)
        {
            var list = new List<(string, string)> { ("", T.Get("training.output.default")) };
            list.AddRange(outputs.Select(o => (o.Id, o.Name)));
            var chosen = _store.Cues.output;
            // The chosen output, unplugged now: still listed, so the player sees what was chosen.
            if (chosen.Length > 0 && outputs.All(o => o.Id != chosen))
                list.Add((chosen, T.Format("training.output.gone", _store.Cues.outputName.Length > 0 ? _store.Cues.outputName : "?")));
            return list;
        }

        private void ListVoices()
        {
            _store.VoicesAsync().ContinueWith(t => Back(() =>
            {
                if (t.Status != TaskStatus.RanToCompletion) return;
                _voices = t.Result;
                _voice.SetOptions(Voices());
                ShowStatus();
            }), TaskScheduler.Default);
        }

        private IEnumerable<(string value, string label)> Voices()
        {
            var list = new List<(string, string)> { ("", T.Get("training.voice.auto")) };
            // The app's language first.
            foreach (var v in _voices.OrderBy(v => WindowsVoice.SpeaksAppLanguage(v) ? 0 : 1).ThenBy(v => v.Language, StringComparer.OrdinalIgnoreCase))
                list.Add((v.Id, v.Name + " (" + v.Language + ")"));
            return list;
        }

        private void Speak()
        {
            if (_speaking) return;
            _speaking = true;
            Say(_voiceMessage, T.Get("training.voice.making"), Theme.Muted);
            _store.SayAsync(_store.Phrase).ContinueWith(t => Back(() =>
            {
                _speaking = false;
                if (t.Status != TaskStatus.RanToCompletion) return;
                var (problem, noVoice) = t.Result;
                Say(_voiceMessage, noVoice ? problem + " " + T.Get("training.voice.install") : problem, problem.Length > 0 ? Theme.Bad : Theme.Muted);
                ShowStatus();
            }), TaskScheduler.Default);
        }

        /// <summary>The own sounds' rows, made again when one is added or removed.</summary>
        private void ShowOwn()
        {
            _own.Clear();
            var own = _store.Cues.own ?? new List<OwnSound>();
            foreach (var sound in own.ToList())
            {
                var s0 = sound;
                var row = _own.Add(new Row { Gap = Theme.S(10) });
                row.Add(new TextBlock(sound.name + "  ·  " + sound.seconds.ToString("0.0", T.Culture) + " s", Theme.BodySemibold(9.5f), Theme.Text) { SingleLine = true }, fill: true);
                row.Add(new PillButton(T.Get("training.test"), PillKind.Secondary, Theme.Glyph.Play, (s, e) =>
                {
                    if (!_store.Play(s0)) Say(_ownMessage, T.Get("training.own.lost"), Theme.Bad);
                }));
                row.Add(new PillButton(T.Get("training.own.remove"), PillKind.Ghost, Theme.Glyph.Delete, (s, e) =>
                {
                    _store.Remove(s0);
                    BeginInvoke((Action)ShowOwn);
                }));
                var volume = _own.Add(new SliderRow(T.Get("training.volume"), 0, 100, 5, Percent));
                volume.SetQuietly(sound.volume);
                volume.ValueChanged += (s, e) =>
                {
                    s0.volume = (int)volume.Value;
                    _store.Save();
                    TryLater(() => _store.Play(s0));
                };
            }
            if (own.Count == 0) _own.Add(new TextBlock(T.Get("training.own.none"), Theme.Body(9f), Theme.Muted));
            var buttons = _own.Add(new Row { Gap = Theme.S(10) });
            var add = buttons.Add(new PillButton(T.Get("training.own.add"), PillKind.Secondary, Theme.Glyph.Add, (s, e) => AddOwn()));
            add.Enabled = own.Count < CueSettings.MaxOwn;
            _ownMessage = _own.Add(new TextBlock("", Theme.Body(9f), Theme.Muted));
            Sizing.Relayout(_own);
        }

        private void AddOwn()
        {
            string path;
            using (var dialog = new OpenFileDialog { Filter = T.Get("training.own.filter") + " (*.wav)|*.wav", Title = T.Get("training.own.add"), CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                path = dialog.FileName;
            }
            Say(_ownMessage, T.Get("training.own.reading"), Theme.Muted);
            _store.ImportAsync(path).ContinueWith(t => Back(() =>
            {
                if (t.Status != TaskStatus.RanToCompletion) return;
                var (sound, problem, cut) = t.Result;
                if (sound == null)
                {
                    Say(_ownMessage, problem, Theme.Bad);
                    return;
                }
                (_store.Cues.own ??= new List<OwnSound>()).Add(sound);
                _store.Save();
                ShowOwn();
                Say(_ownMessage, cut ? T.Format("training.own.cut", TrainingStore.MaxOwnSeconds.ToString("0", T.Culture)) : T.Get("training.own.added"), Theme.Accent);
                _store.Play(sound);
            }), TaskScheduler.Default);
        }

        private void Defaults()
        {
            _store.Defaults();
            var cues = _store.Cues;
            _volume.SetQuietly(cues.volume);
            _testOnChange.SetQuietly(cues.testOnChange);
            foreach (var (sound, pitch, volume) in _sounds)
            {
                var pick = cues.Pick(sound);
                pitch.SetQuietly(pick.Pitch.ToString());
                volume.SetQuietly(pick.volume);
            }
            _voice.SetQuietly(cues.voice);
            _voiceVolume.SetQuietly(cues.voiceVolume);
            _phrase.Box.Text = "";
            ShowOwn();
        }

        /// <summary>Hands an answer from another thread back to the window's.</summary>
        private void Back(Action action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window closed meanwhile.
            }
        }

        private void ShowStatus()
        {
            var output = _store.Output;
            var cues = _store.Cues;
            var outputName = cues.output.Length == 0 ? T.Get("training.output.default")
                : _outputNames.TryGetValue(cues.output, out var name) ? name : cues.outputName;
            _outputStat.Value = outputName.Length > 0 ? outputName : "—";
            var voice = WindowsVoice.Pick(_voices, cues.voice);
            _voiceStat.Value = voice != null ? voice.Name : _voices.Count == 0 ? "—" : T.Get("training.voice.noneShort");
            _voiceStat.ValueColor = voice != null || _voices.Count == 0 ? Theme.Text : Theme.Bad;
            var playing = output.Running && output.Mixer.Playing;
            _soundStat.Value = playing ? T.Get("training.state.playing") : output.Running ? T.Get("training.state.open") : T.Get("training.state.closed");
            _soundStat.ValueColor = playing ? Theme.Accent : Theme.Text;
            var message = output.Error.Length > 0 ? T.Format("training.output.error", output.Error)
                : output.FellBack ? T.Format("training.output.fellBack", cues.outputName.Length > 0 ? cues.outputName : "?")
                : "";
            if (message != _shownState)
            {
                _shownState = message;
                Say(_statusMessage, message, Theme.Bad);
            }
        }

        private static void Say(TextBlock block, string text, System.Drawing.Color colour)
        {
            block.Text = text;
            block.ForeColor = colour;
            block.Parent?.PerformLayout();
            block.Invalidate();
        }
    }
}
