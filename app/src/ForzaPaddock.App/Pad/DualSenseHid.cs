using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using ForzaPaddock.Core.Pad;
using Microsoft.Win32.SafeHandles;

namespace ForzaPaddock.App.Pad
{
    /// <summary>What the app found when it looked for a DualSense.</summary>
    internal enum PadState
    {
        /// <summary>No DualSense is plugged in or paired.</summary>
        Missing,
        /// <summary>Windows has the controller, but its HID side is hidden from this app (HidHide, used by DSX).</summary>
        Hidden,
        /// <summary>The controller is there but would not open for writing (another program holds it alone).</summary>
        Busy,
        Ready,
    }

    /// <summary>One look for the controller: what was found and how to reach it.</summary>
    internal sealed class PadProbe
    {
        public PadState State { get; set; }
        public PadLink Link { get; set; }
        public string Model { get; set; } = "";
        /// <summary>A DualSense Edge (Sony 054C:0DF2), with the Fn and back buttons.</summary>
        public bool Edge { get; set; }
        public string Path { get; set; } = "";
        public int OutputLength { get; set; }
        public string Error { get; set; } = "";
    }

    /// <summary>
    /// The DualSense's HID side (ADR-0026): finding it and writing trigger reports to it. The controller
    /// is opened in shared mode, so Steam Input and the game keep it; nothing is read from it.
    /// </summary>
    internal sealed class DualSenseHid : IDisposable
    {
        private const ushort Sony = 0x054C;
        private const ushort DualSense = 0x0CE6;
        private const ushort DualSenseEdge = 0x0DF2;

        private readonly SafeFileHandle _handle;
        private readonly object _gate = new object();
        private int _sequence;

        private DualSenseHid(SafeFileHandle handle, PadProbe probe)
        {
            _handle = handle;
            Probe = probe;
        }

        public PadProbe Probe { get; }

        public static string ModelName(ushort product) => product == DualSenseEdge ? "DualSense Edge" : "DualSense";

        /// <summary>Looks for the controller without writing anything to it.</summary>
        public static PadProbe Find()
        {
            string? blocked = null;
            foreach (var path in HidPaths())
            {
                using (var query = Open(path, 0))
                {
                    if (query.IsInvalid) continue;
                    var attributes = new HiddAttributes { Size = Marshal.SizeOf(typeof(HiddAttributes)) };
                    if (!HidD_GetAttributes(query, ref attributes)) continue;
                    if (attributes.VendorID != Sony || (attributes.ProductID != DualSense && attributes.ProductID != DualSenseEdge)) continue;
                    var length = OutputLength(query);
                    // The controller has several HID collections on some links; the one we want takes output reports.
                    if (length <= 0) continue;
                    var probe = new PadProbe
                    {
                        Path = path,
                        Model = ModelName(attributes.ProductID),
                        Edge = attributes.ProductID == DualSenseEdge,
                        Link = IsBluetooth(path) ? PadLink.Bluetooth : PadLink.Usb,
                        OutputLength = length,
                    };
                    using (var write = Open(path, GenericWrite))
                    {
                        if (write.IsInvalid)
                        {
                            blocked = T.SystemError(new Win32Exception(Marshal.GetLastWin32Error()));
                            probe.State = PadState.Busy;
                            probe.Error = blocked;
                            return probe;
                        }
                    }
                    probe.State = PadState.Ready;
                    return probe;
                }
            }
            return new PadProbe { State = PresentInWindows() ? PadState.Hidden : PadState.Missing };
        }

        /// <summary>
        /// The controller's HID collection that sends input reports, for the controller boxes to read (the
        /// owner, 2026-12-12), or null. Opens nothing for writing, and devices whose path is not a DualSense's
        /// are not even opened. <see cref="PadProbe.OutputLength"/> holds the input report's length here.
        /// </summary>
        public static PadProbe? FindForReading()
        {
            foreach (var path in HidPaths())
            {
                if (!SonyPad.IsMatch(path)) continue;
                using (var query = Open(path, 0))
                {
                    if (query.IsInvalid) continue;
                    var attributes = new HiddAttributes { Size = Marshal.SizeOf(typeof(HiddAttributes)) };
                    if (!HidD_GetAttributes(query, ref attributes)) continue;
                    if (attributes.VendorID != Sony || (attributes.ProductID != DualSense && attributes.ProductID != DualSenseEdge)) continue;
                    var length = InputLength(query);
                    if (length < 10) continue;
                    return new PadProbe
                    {
                        State = PadState.Ready,
                        Path = path,
                        Model = ModelName(attributes.ProductID),
                        Edge = attributes.ProductID == DualSenseEdge,
                        Link = IsBluetooth(path) ? PadLink.Bluetooth : PadLink.Usb,
                        OutputLength = length,
                    };
                }
            }
            return null;
        }

        private static int InputLength(SafeFileHandle handle)
        {
            if (!HidD_GetPreparsedData(handle, out var data)) return 0;
            try
            {
                return HidP_GetCaps(data, out var caps) == HidpStatusSuccess ? caps.InputReportByteLength : 0;
            }
            finally
            {
                HidD_FreePreparsedData(data);
            }
        }

        /// <summary>Opens the controller found by <paramref name="probe"/> for writing.</summary>
        public static DualSenseHid? Open(PadProbe probe)
        {
            if (probe.State != PadState.Ready) return null;
            var handle = Open(probe.Path, GenericWrite);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return null;
            }
            return new DualSenseHid(handle, probe);
        }

        /// <summary>Sets the triggers given (null leaves one alone). False when the write failed (unplugged).</summary>
        public bool WriteTriggers(TriggerEffect? left, TriggerEffect? right)
        {
            lock (_gate)
            {
                var report = DualSenseReport.Triggers(Probe.Link, left, right, _sequence);
                _sequence = (_sequence + 1) & 0x0F;
                var buffer = DualSenseReport.Padded(report, Math.Max(report.Length, Probe.OutputLength));
                return WriteFile(_handle, buffer, buffer.Length, out _, IntPtr.Zero);
            }
        }

        public void Dispose() => _handle.Dispose();

        private static bool IsBluetooth(string path) =>
            path.IndexOf("00001124-0000-1000-8000-00805f9b34fb", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("&0002054c_", StringComparison.OrdinalIgnoreCase) >= 0;

        private static int OutputLength(SafeFileHandle handle)
        {
            if (!HidD_GetPreparsedData(handle, out var data)) return 0;
            try
            {
                return HidP_GetCaps(data, out var caps) == HidpStatusSuccess ? caps.OutputReportByteLength : 0;
            }
            finally
            {
                HidD_FreePreparsedData(data);
            }
        }

        private static SafeFileHandle Open(string path, uint access) =>
            CreateFile(path, access, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

        /// <summary>Every HID device interface Windows lets this app see.</summary>
        private static IEnumerable<string> HidPaths()
        {
            HidD_GetHidGuid(out var hid);
            var set = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
            if (set == InvalidHandle) yield break;
            try
            {
                for (var i = 0; ; i++)
                {
                    var data = new SpDeviceInterfaceData { CbSize = Marshal.SizeOf(typeof(SpDeviceInterfaceData)) };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref data)) break;
                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out var size, IntPtr.Zero);
                    if (size <= 0) continue;
                    var detail = Marshal.AllocHGlobal(size);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 in a 64-bit process, 6 in a 32-bit one.
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, size, out _, IntPtr.Zero)) continue;
                        var path = Marshal.PtrToStringUni(detail + 4);
                        if (!string.IsNullOrEmpty(path)) yield return path!;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detail);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
        }

        private static readonly Regex SonyPad = new Regex(@"VID[_&](0002)?054C[_&]PID[_&](0CE6|0DF2)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Whether Windows has a DualSense at all (USB or Bluetooth), seen or not by HID.</summary>
        private static bool PresentInWindows()
        {
            var set = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DigcfPresent | DigcfAllClasses);
            if (set == InvalidHandle) return false;
            try
            {
                var id = new StringBuilder(512);
                for (var i = 0; ; i++)
                {
                    var info = new SpDevinfoData { CbSize = Marshal.SizeOf(typeof(SpDevinfoData)) };
                    if (!SetupDiEnumDeviceInfo(set, i, ref info)) return false;
                    id.Clear();
                    if (SetupDiGetDeviceInstanceId(set, ref info, id, id.Capacity, out _) && SonyPad.IsMatch(id.ToString())) return true;
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
        }

        // Win32.
        private const uint GenericWrite = 0x40000000;
        private const uint FileShareRead = 0x1;
        private const uint FileShareWrite = 0x2;
        private const uint OpenExisting = 3;
        private const int DigcfPresent = 0x2;
        private const int DigcfAllClasses = 0x4;
        private const int DigcfDeviceInterface = 0x10;
        private const int HidpStatusSuccess = 0x00110000;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct SpDeviceInterfaceData
        {
            public int CbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SpDevinfoData
        {
            public int CbSize;
            public Guid ClassGuid;
            public int DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HiddAttributes
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        // HIDP_CAPS is 32 ushorts; only the first five are read.
        [StructLayout(LayoutKind.Sequential, Size = 64)]
        private struct HidpCaps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
        }

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetAttributes(SafeFileHandle device, ref HiddAttributes attributes);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);

        [DllImport("hid.dll")]
        private static extern bool HidD_FreePreparsedData(IntPtr data);

        [DllImport("hid.dll")]
        private static extern int HidP_GetCaps(IntPtr data, out HidpCaps caps);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(IntPtr classGuid, string? enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid classGuid, int index, ref SpDeviceInterfaceData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail, int size, out int required, IntPtr info);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref SpDevinfoData info);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref SpDevinfoData info, StringBuilder id, int size, out int required);

        [DllImport("setupapi.dll")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle file, byte[] buffer, int count, out int written, IntPtr overlapped);
    }
}
