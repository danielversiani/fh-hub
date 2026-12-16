using System;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.App.Cues
{
    /// <summary>
    /// Plays the training cues (ADR-0036, item 6) on Windows' default output or on another the player chose, through
    /// Windows' own audio in shared mode, so the game's sound keeps playing. It runs on a thread of its own only while
    /// something plays, and stops after <see cref="IdleStopSeconds"/> of quiet. Asking for a sound never waits for the
    /// output to open: the sound goes into the mixer and the thread starts playing it as soon as the output is open.
    /// </summary>
    internal sealed class CueOutput : IDisposable
    {
        private const double QueueSeconds = 0.025;
        private const double IdleStopSeconds = 8;
        /// <summary>How often the default output is checked while playing on it (the ADR: it follows Windows' changes).</summary>
        private const int DefaultCheckMs = 1000;
        /// <summary>AUDCLNT_E_DEVICE_INVALIDATED: the open output was unplugged, turned off or changed its format.</summary>
        private const int DeviceInvalidated = unchecked((int)0x88890004);
        /// <summary>AUDCLNT_E_RESOURCES_INVALIDATED: the same for the stream's resources (Windows 10 and later).</summary>
        private const int ResourcesInvalidated = unchecked((int)0x88890026);
        /// <summary>The output lost this many times in a row, each before it played for <see cref="LostResetMs"/>: an error.</summary>
        private const int MaxLost = 3;
        private const int LostResetMs = 2000;

        private readonly object _gate = new object();
        private Thread? _thread;
        private volatile bool _stop;
        private volatile bool _disposed;
        private volatile string _deviceId = "";
        /// <summary>Times in a row the open output was lost (only the sound thread touches it).</summary>
        private int _lost;

        public CueMixer Mixer { get; } = new CueMixer(CueClip.CanonicalRate);

        /// <summary>The chosen output's id; "" = Windows' default output. Taken at the next start.</summary>
        public string DeviceId
        {
            get => _deviceId;
            set
            {
                var id = value ?? "";
                if (id == _deviceId) return;
                _deviceId = id;
                // Playing on another output: closed now, reopened on the new one by the next sound.
                Restart();
            }
        }

        /// <summary>The name of the output playing now, or of the last one opened ("" before any).</summary>
        public string OpenName { get; private set; } = "";

        /// <summary>The chosen output was not there at the last start: the sounds went to the default output.</summary>
        public bool FellBack { get; private set; }

        /// <summary>Why the last start failed ("" when it did not).</summary>
        public string Error { get; private set; } = "";

        public bool Running
        {
            get
            {
                lock (_gate) return _thread != null;
            }
        }

        /// <summary>A tone: it plays at once, over whatever plays.</summary>
        public void Play(CueVoice tone)
        {
            Mixer.Play(tone);
            Ensure();
        }

        /// <summary>A phrase: it replaces the one speaking.</summary>
        public void Say(CueVoice speech)
        {
            Mixer.Say(speech);
            Ensure();
        }

        public void StopSounds() => Mixer.Stop();

        private void Ensure()
        {
            lock (_gate)
            {
                if (_thread != null) return;
                _stop = false;
                var thread = new Thread(Run) { IsBackground = true, Name = "Training cues", Priority = ThreadPriority.AboveNormal };
                thread.SetApartmentState(ApartmentState.MTA);
                _thread = thread;
                thread.Start();
            }
        }

        private void Restart()
        {
            Thread? thread;
            lock (_gate) thread = _thread;
            if (thread == null) return;
            _stop = true;
            thread.Join(500);
            if (Mixer.Playing) Ensure();
        }

        public void Dispose()
        {
            Thread? thread;
            lock (_gate) thread = _thread;
            _disposed = true;
            _stop = true;
            thread?.Join(1000);
        }

        private void Run()
        {
            CoreAudio.IMMDeviceEnumerator? enumerator = null;
            CoreAudio.IMMDevice? device = null;
            CoreAudio.IAudioClient? client = null;
            CoreAudio.IAudioRenderClient? render = null;
            var signal = new AutoResetEvent(false);
            var running = false;
            var startedAt = Environment.TickCount;
            try
            {
                enumerator = (CoreAudio.IMMDeviceEnumerator)new CoreAudio.MMDeviceEnumerator();
                var wanted = _deviceId;
                // The chosen output gone (unplugged, turned off): the default one, and the tab says so.
                var useDefault = wanted.Length == 0 || !CoreAudio.IsActive(enumerator, wanted);
                FellBack = wanted.Length > 0 && useDefault;
                device = CoreAudio.Open(enumerator, useDefault ? "" : wanted);
                device.GetId(out var openId);
                OpenName = CoreAudio.FriendlyName(device);
                client = CoreAudio.Activate(device);
                client.GetMixFormat(out var formatPointer);
                CoreAudio.Format format;
                try
                {
                    format = CoreAudio.Format.Read(formatPointer);
                    if (format.Kind == CoreAudio.SampleKind.Unknown || format.Channels < 1) throw new NotSupportedException("The output's sound format is not one the app knows.");
                    client.Initialize(CoreAudio.SharedMode, CoreAudio.StreamFlagsEventCallback, 400000, 0, formatPointer, IntPtr.Zero);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(formatPointer);
                }
                client.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
                client.GetBufferSize(out var bufferFrames);
                var iid = typeof(CoreAudio.IAudioRenderClient).GUID;
                client.GetService(ref iid, out var service);
                render = (CoreAudio.IAudioRenderClient)service;
                Mixer.SampleRate = format.Rate;
                var target = (int)Math.Min(bufferFrames, format.Rate * QueueSeconds);
                var scratch = new float[bufferFrames * format.Channels];
                client.Start();
                running = true;
                startedAt = Environment.TickCount;
                Error = "";
                var quietSince = Environment.TickCount;
                var checkedAt = Environment.TickCount;
                while (!_stop)
                {
                    signal.WaitOne(200);
                    client.GetCurrentPadding(out var padding);
                    var frames = target - (int)padding;
                    if (frames > 0)
                    {
                        // The front pair only (one channel on a mono output): nothing else a card does with its channels.
                        Mixer.Render(scratch, frames, format.Channels, 0, format.Channels > 1 ? 1 : 0);
                        render.GetBuffer((uint)frames, out var data);
                        format.Write(scratch, frames, data);
                        render.ReleaseBuffer((uint)frames, 0);
                    }
                    if (Mixer.Playing) quietSince = Environment.TickCount;
                    else if (Environment.TickCount - quietSince > IdleStopSeconds * 1000)
                        lock (_gate)
                        {
                            // Checked again under the lock: a sound added meanwhile keeps the output open.
                            if (!Mixer.Playing) break;
                        }
                    if (useDefault && Environment.TickCount - checkedAt > DefaultCheckMs)
                    {
                        checkedAt = Environment.TickCount;
                        var now = CoreAudio.DefaultId(enumerator);
                        // Windows' default output changed: the sounds follow it (opened again below).
                        if (now.Length > 0 && now != openId) break;
                    }
                }
            }
            catch (COMException e) when (e.HResult == DeviceInvalidated || e.HResult == ResourcesInvalidated)
            {
                // The open output went away (unplugged, turned off, its format changed), often before the default check
                // sees Windows switch: the sounds keep their place and play on the output there is now, opened again
                // below (the default one; in place of a chosen one that is gone, the default, and the tab says so).
                // Lost again and again right after opening, it is an error like any other.
                _lost = running && Environment.TickCount - startedAt > LostResetMs ? 1 : _lost + 1;
                if (_lost > MaxLost)
                {
                    _lost = 0;
                    Error = T.SystemError(e);
                    Mixer.Stop();
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is NotSupportedException)
            {
                // The output did not open (or failed in another way).
                _lost = 0;
                Error = T.SystemError(e);
                Mixer.Stop();
            }
            finally
            {
                try
                {
                    if (running) client?.Stop();
                }
                catch (COMException)
                {
                }
                if (render != null) Marshal.ReleaseComObject(render);
                if (client != null) Marshal.ReleaseComObject(client);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
                signal.Dispose();
                lock (_gate)
                {
                    if (_thread == Thread.CurrentThread) _thread = null;
                }
            }
            // Something still to play and the app not closing: on again, on the output there is now. That covers the
            // default output changing, the output lost, a new output chosen while this one took long to close (Restart's
            // own start found this thread still there), and a sound asked for while this thread was closing after the
            // quiet (Ensure found it still there too).
            if (!_disposed && Mixer.Playing) Ensure();
        }
    }
}
