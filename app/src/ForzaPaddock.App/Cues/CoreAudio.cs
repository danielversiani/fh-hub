using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ForzaPaddock.App.Cues
{
    /// <summary>A sound output as Windows lists it.</summary>
    internal sealed class AudioOutput
    {
        public AudioOutput(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
    }

    /// <summary>
    /// Windows' own audio (Core Audio, WASAPI) for the training cues (ADR-0036, item 6). The same COM calls the
    /// DualSense's sound card uses (<c>Pad/PadSpeaker.cs</c>), copied rather than shared: the ADR leaves the two apart
    /// until the work on the controllers is closed.
    /// </summary>
    internal static class CoreAudio
    {
        /// <summary>The active outputs (speakers, headphones, the controller's own…), in Windows' order.</summary>
        public static List<AudioOutput> Outputs(out string error)
        {
            var outputs = new List<AudioOutput>();
            error = "";
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                try
                {
                    enumerator.EnumAudioEndpoints(DataFlowRender, DeviceStateActive, out var devices);
                    try
                    {
                        devices.GetCount(out var count);
                        for (uint i = 0; i < count; i++)
                        {
                            devices.Item(i, out var device);
                            try
                            {
                                device.GetId(out var id);
                                outputs.Add(new AudioOutput(id, FriendlyName(device)));
                            }
                            catch (COMException)
                            {
                                // A leftover of another USB port can fail to read: left out.
                            }
                            finally
                            {
                                Marshal.ReleaseComObject(device);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(devices);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(enumerator);
                }
            }
            catch (Exception e) when (e is COMException || e is InvalidCastException)
            {
                error = T.SystemError(e);
            }
            return outputs;
        }

        /// <summary>Opens an output by id, or Windows' default output (for games and music) when <paramref name="id"/> is "".</summary>
        public static IMMDevice Open(IMMDeviceEnumerator enumerator, string id)
        {
            IMMDevice device;
            if (id.Length == 0) enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleConsole, out device);
            else enumerator.GetDevice(id, out device);
            return device;
        }

        /// <summary>The default output's id now ("" when there is none or it cannot be read).</summary>
        public static string DefaultId(IMMDeviceEnumerator enumerator)
        {
            try
            {
                enumerator.GetDefaultAudioEndpoint(DataFlowRender, RoleConsole, out var device);
                try
                {
                    device.GetId(out var id);
                    return id;
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
            catch (COMException)
            {
                return "";
            }
        }

        /// <summary>Whether this output is plugged in and on.</summary>
        public static bool IsActive(IMMDeviceEnumerator enumerator, string id)
        {
            try
            {
                enumerator.GetDevice(id, out var device);
                try
                {
                    device.GetState(out var state);
                    return state == DeviceStateActive;
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
            catch (COMException)
            {
                return false;
            }
        }

        public static IAudioClient Activate(IMMDevice device)
        {
            var iid = typeof(IAudioClient).GUID;
            device.Activate(ref iid, ClsctxAll, IntPtr.Zero, out var client);
            return (IAudioClient)client;
        }

        public static string FriendlyName(IMMDevice device)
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

        public enum SampleKind
        {
            Unknown,
            Float32,
            Pcm16,
            Pcm24,
            Pcm32,
        }

        /// <summary>The output's own sample format; the app writes in it, so Windows converts nothing.</summary>
        public struct Format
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

        public const int DataFlowRender = 0;
        /// <summary>The default output for games and system sounds (Windows' "eConsole").</summary>
        public const int RoleConsole = 0;
        public const int DeviceStateActive = 0x1;
        public const int ClsctxAll = 0x17;
        public const int StgmRead = 0;
        public const int SharedMode = 0;
        public const int StreamFlagsEventCallback = 0x00040000;
        private const ushort VtLpwstr = 31;
        private static readonly PropertyKey FriendlyNameKey = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };

        [StructLayout(LayoutKind.Sequential)]
        public struct PropertyKey
        {
            public Guid Format;
            public int Id;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct PropVariant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Pointer;
            [FieldOffset(16)] public IntPtr Padding;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        public class MMDeviceEnumerator
        {
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            void RegisterEndpointNotificationCallback(IntPtr client);
            void UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDeviceCollection
        {
            void GetCount(out uint count);
            void Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IMMDevice
        {
            void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            void OpenPropertyStore(int access, out IPropertyStore store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetState(out int state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAudioClient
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
        public interface IAudioRenderClient
        {
            void GetBuffer(uint frames, out IntPtr data);
            void ReleaseBuffer(uint frames, int flags);
        }
    }
}
