using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Pad
{
    /// <summary>The DualSense's sound card as Windows lists it.</summary>
    internal sealed class SpeakerProbe
    {
        public bool Found { get; set; }
        public string Name { get; set; } = "";
        public string Id { get; set; } = "";
        public int Channels { get; set; }
        public int Rate { get; set; }
        public string Error { get; set; } = "";

        /// <summary>
        /// Windows lists the controller's speaker but does not let programs use it (turned off in the sound
        /// settings: "Don't allow"). Then <see cref="Found"/> is false.
        /// </summary>
        public bool Disabled { get; set; }

        /// <summary>Windows' state of the best match (1 active, 2 off, 4 gone, 8 unplugged).</summary>
        public int State { get; set; }

        /// <summary>The body actuators are channels 3 and 4: a card set to fewer channels cannot reach them.</summary>
        public bool HasActuators => Found && Channels >= 4;
    }

    /// <summary>
    /// Plays the body haptics on the DualSense's sound card (ADR-0026): channels 3 and 4, by USB, through
    /// Windows' own audio (WASAPI, shared mode, so other sounds keep working). The sound runs only while
    /// something plays and stops by itself after a few quiet seconds.
    /// </summary>
    internal sealed class PadSpeaker : IDisposable
    {
        private const int LeftChannel = 2;
        private const int RightChannel = 3;
        private const double QueueSeconds = 0.025;
        private const double IdleStopSeconds = 8;

        private static readonly string[] PadNames = { "DualSense", "Wireless Controller" };

        private readonly object _gate = new object();
        private readonly string[] _names;
        private readonly bool _needActuators;
        private Thread? _thread;
        private long _frames;
        private volatile bool _stop;
        private float _volume = 1f;

        /// <param name="names">Parts of the sound card's name to look for (another card only for the silent self-test).</param>
        /// <param name="needActuators">Whether the card must have channels 3 and 4.</param>
        public PadSpeaker(string[]? names = null, bool needActuators = true)
        {
            _names = names ?? PadNames;
            _needActuators = needActuators;
        }

        public HapticMixer? Mixer { get; private set; }

        /// <summary>Frames handed to Windows since the app started (for the self-test).</summary>
        public long FramesWritten => Interlocked.Read(ref _frames);
        public SpeakerProbe Probe { get; private set; } = new SpeakerProbe();
        public string Error { get; private set; } = "";

        public float Volume
        {
            get => _volume;
            set
            {
                _volume = value;
                var m = Mixer;
                if (m != null) m.Volume = value;
            }
        }

        /// <summary>Whether the sound is running (cleared under the lock when it stops, so a new voice restarts it).</summary>
        public bool Running
        {
            get
            {
                lock (_gate) return _thread != null;
            }
        }

        /// <summary>Looks for the controller's sound card among the active outputs. Plays nothing.</summary>
        public static SpeakerProbe Find() => Find(PadNames);

        private static SpeakerProbe Find(string[] names)
        {
            var probe = new SpeakerProbe();
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                try
                {
                    // Every state, so a speaker turned off in Windows can be told apart from a missing one.
                    enumerator.EnumAudioEndpoints(DataFlowRender, DeviceStateAll, out var devices);
                    devices.GetCount(out var count);
                    for (uint i = 0; i < count; i++)
                    {
                        devices.Item(i, out var device);
                        int state;
                        string name;
                        try
                        {
                            device.GetState(out state);
                            name = FriendlyName(device);
                        }
                        catch (COMException)
                        {
                            // A leftover of another USB port can fail to read (0xE000020B, no such interface).
                            Marshal.ReleaseComObject(device);
                            continue;
                        }
                        if (!Array.Exists(names, n => name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) || state != DeviceStateActive)
                        {
                            // The best match that cannot be used: off beats unplugged beats gone.
                            if (Array.Exists(names, n => name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) && Rank(state) > Rank(probe.State))
                            {
                                probe.State = state;
                                probe.Name = name;
                                probe.Disabled = state == DeviceStateDisabled;
                            }
                            Marshal.ReleaseComObject(device);
                            continue;
                        }
                        device.GetId(out var id);
                        probe.Found = true;
                        probe.Disabled = false;
                        probe.State = state;
                        probe.Name = name;
                        probe.Id = id;
                        var client = Activate(device);
                        client.GetMixFormat(out var format);
                        try
                        {
                            probe.Channels = Marshal.ReadInt16(format, 2);
                            probe.Rate = Marshal.ReadInt32(format, 4);
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(format);
                            Marshal.ReleaseComObject(client);
                            Marshal.ReleaseComObject(device);
                        }
                        break;
                    }
                    Marshal.ReleaseComObject(devices);
                }
                finally
                {
                    Marshal.ReleaseComObject(enumerator);
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException)
            {
                probe.Error = e.Message;
            }
            return probe;
        }

        /// <summary>Plays one voice, starting the sound if it is not running.</summary>
        public bool Play(HapticVoice voice)
        {
            lock (_gate)
            {
                if (_thread == null && !Start()) return false;
                Mixer?.Play(voice);
                return true;
            }
        }

        public void StopAll() => Mixer?.Stop();

        private bool Start()
        {
            Probe = Find(_names);
            if (_needActuators ? !Probe.HasActuators : !Probe.Found)
            {
                Error = Probe.Error;
                return false;
            }
            Mixer = new HapticMixer(Probe.Rate) { Volume = _volume };
            _stop = false;
            Error = "";
            // Nothing to close afterwards: the thread may answer after the wait gave up.
            var ready = new TaskCompletionSource<bool>();
            var thread = new Thread(() => Run(Probe.Id, ready)) { IsBackground = true, Name = "Pad haptics" };
            thread.SetApartmentState(ApartmentState.MTA);
            _thread = thread;
            thread.Start();
            return ready.Task.Wait(TimeSpan.FromSeconds(3)) && ready.Task.Result;
        }

        public void Dispose()
        {
            Thread? thread;
            lock (_gate) thread = _thread;
            _stop = true;
            thread?.Join(1000);
        }

        private void Run(string id, TaskCompletionSource<bool> ready)
        {
            IMMDeviceEnumerator? enumerator = null;
            IMMDevice? device = null;
            IAudioClient? client = null;
            IAudioRenderClient? render = null;
            var signal = new AutoResetEvent(false);
            var running = false;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                enumerator.GetDevice(id, out device);
                client = Activate(device);
                client.GetMixFormat(out var formatPointer);
                Format format;
                try
                {
                    format = Format.Read(formatPointer);
                    if (format.Kind == SampleKind.Unknown) throw new NotSupportedException("The controller's sound format is not one the app knows.");
                    client.Initialize(SharedMode, StreamFlagsEventCallback, 400000, 0, formatPointer, IntPtr.Zero);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(formatPointer);
                }
                client.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
                client.GetBufferSize(out var bufferFrames);
                var iid = typeof(IAudioRenderClient).GUID;
                client.GetService(ref iid, out var service);
                render = (IAudioRenderClient)service;
                var mixer = Mixer!;
                var target = (int)Math.Min(bufferFrames, format.Rate * QueueSeconds);
                var scratch = new float[bufferFrames * format.Channels];
                client.Start();
                running = true;
                ready.TrySetResult(true);
                var quietSince = Environment.TickCount;
                while (!_stop)
                {
                    signal.WaitOne(200);
                    client.GetCurrentPadding(out var padding);
                    var frames = target - (int)padding;
                    if (frames <= 0) continue;
                    mixer.Render(scratch, frames, format.Channels, LeftChannel, RightChannel);
                    render.GetBuffer((uint)frames, out var data);
                    format.Write(scratch, frames, data);
                    render.ReleaseBuffer((uint)frames, 0);
                    Interlocked.Add(ref _frames, frames);
                    if (mixer.Playing) quietSince = Environment.TickCount;
                    else if (Environment.TickCount - quietSince > IdleStopSeconds * 1000)
                        lock (_gate)
                        {
                            // Checked again under the lock: a voice added meanwhile keeps the sound on.
                            if (!mixer.Playing) break;
                        }
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException || e is NotSupportedException)
            {
                // Most often the controller was unplugged.
                Error = e.Message;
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
                ready.TrySetResult(false);
                lock (_gate)
                {
                    if (_thread == Thread.CurrentThread) _thread = null;
                }
            }
        }

        private static int Rank(int state) => state == DeviceStateDisabled ? 3 : state == DeviceStateUnplugged ? 2 : state == DeviceStateNotPresent ? 1 : 0;

        private static IAudioClient Activate(IMMDevice device)
        {
            var iid = typeof(IAudioClient).GUID;
            device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var client);
            return (IAudioClient)client;
        }

        private static string FriendlyName(IMMDevice device)
        {
            device.OpenPropertyStore(StgmRead, out var store);
            try
            {
                var key = FriendlyNameKey;
                store.GetValue(ref key, out var value);
                try
                {
                    return value.Type == VtLpwstr ? Marshal.PtrToStringUni(value.Pointer) ?? "" : "";
                }
                finally
                {
                    PropVariantClear(ref value);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(store);
            }
        }

        private enum SampleKind
        {
            Unknown,
            Float32,
            Pcm16,
            Pcm24,
            Pcm32,
        }

        /// <summary>The sound card's own sample format; the app writes in it, so Windows converts nothing.</summary>
        private struct Format
        {
            public int Channels;
            public int Rate;
            public SampleKind Kind;

            private static readonly Guid FloatSubtype = new Guid("00000003-0000-0010-8000-00aa00389b71");
            private static readonly Guid PcmSubtype = new Guid("00000001-0000-0010-8000-00aa00389b71");

            public static Format Read(IntPtr p)
            {
                var tag = (ushort)Marshal.ReadInt16(p, 0);
                var f = new Format { Channels = Marshal.ReadInt16(p, 2), Rate = Marshal.ReadInt32(p, 4) };
                var bits = Marshal.ReadInt16(p, 14);
                var isFloat = tag == 3;
                var isPcm = tag == 1;
                if (tag == 0xFFFE)
                {
                    var bytes = new byte[16];
                    Marshal.Copy(p + 24, bytes, 0, 16);
                    var sub = new Guid(bytes);
                    isFloat = sub == FloatSubtype;
                    isPcm = sub == PcmSubtype;
                }
                if (isFloat && bits == 32) f.Kind = SampleKind.Float32;
                else if (isPcm && bits == 16) f.Kind = SampleKind.Pcm16;
                else if (isPcm && bits == 24) f.Kind = SampleKind.Pcm24;
                else if (isPcm && bits == 32) f.Kind = SampleKind.Pcm32;
                return f;
            }

            public void Write(float[] samples, int frames, IntPtr data)
            {
                var count = frames * Channels;
                switch (Kind)
                {
                    case SampleKind.Float32:
                        Marshal.Copy(samples, 0, data, count);
                        break;
                    case SampleKind.Pcm16:
                        for (var i = 0; i < count; i++) Marshal.WriteInt16(data, i * 2, (short)(samples[i] * short.MaxValue));
                        break;
                    case SampleKind.Pcm24:
                        for (var i = 0; i < count; i++)
                        {
                            var v = (int)(samples[i] * 8388607);
                            Marshal.WriteByte(data, i * 3, (byte)v);
                            Marshal.WriteByte(data, i * 3 + 1, (byte)(v >> 8));
                            Marshal.WriteByte(data, i * 3 + 2, (byte)(v >> 16));
                        }
                        break;
                    case SampleKind.Pcm32:
                        for (var i = 0; i < count; i++) Marshal.WriteInt32(data, i * 4, (int)(samples[i] * int.MaxValue));
                        break;
                }
            }
        }

        // Windows' audio (Core Audio) by COM.
        private const int DataFlowRender = 0;
        private const int DeviceStateActive = 0x1;
        private const int DeviceStateDisabled = 0x2;
        private const int DeviceStateNotPresent = 0x4;
        private const int DeviceStateUnplugged = 0x8;
        private const int DeviceStateAll = 0xF;
        private const int ClsctxAll = 0x17;
        private const int StgmRead = 0;
        private const int SharedMode = 0;
        private const int StreamFlagsEventCallback = 0x00040000;
        private const ushort VtLpwstr = 31;
        private static readonly PropertyKey FriendlyNameKey = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid Format;
            public int Id;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct PropVariant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Pointer;
            [FieldOffset(16)] public IntPtr Padding;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumerator
        {
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            void RegisterEndpointNotificationCallback(IntPtr client);
            void UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            void GetCount(out uint count);
            void Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            void OpenPropertyStore(int access, out IPropertyStore store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetState(out int state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            void Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
            void GetBufferSize(out uint frames);
            void GetStreamLatency(out long latency);
            void GetCurrentPadding(out uint frames);
            void IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
            void GetMixFormat(out IntPtr format);
            void GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
            void Start();
            void Stop();
            void Reset();
            void SetEventHandle(IntPtr handle);
            void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }

        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioRenderClient
        {
            void GetBuffer(uint frames, out IntPtr data);
            void ReleaseBuffer(uint frames, int flags);
        }
    }
}
