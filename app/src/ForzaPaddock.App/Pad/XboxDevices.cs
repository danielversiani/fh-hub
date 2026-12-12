using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using ForzaPaddock.Core.Pad;
using Microsoft.Win32.SafeHandles;

namespace ForzaPaddock.App.Pad
{
    /// <summary>One Xbox controller found by its devices (ADR-0034). Ids only: nothing here names the player.</summary>
    internal sealed class XboxPadDevice
    {
        /// <summary>1, 2…: the controller's number in the log.</summary>
        public int Number;
        /// <summary>The device XInput opens on it (the XUSB interface), or null.</summary>
        public string? ReportPath;
        /// <summary>Its plain HID gamepad (Microsoft's controllers only), or null.</summary>
        public string? HidPath;
        public ushort Vendor, Product;
        /// <summary>From the device path: Bluetooth, or the cable or the adapter.</summary>
        public XboxLink Link;
        /// <summary>What ties its two devices together (the container id, else the device instance).</summary>
        public string Container = "";
    }

    /// <summary>What one look for Xbox controllers found.</summary>
    internal sealed class XboxScan
    {
        public readonly List<XboxPadDevice> Pads = new List<XboxPadDevice>();
        /// <summary>Virtual controllers (the ViGEm bus) left alone.</summary>
        public int Virtual;
        /// <summary>The XInput slots (0–3) with a controller.</summary>
        public int[] XInputSlots = new int[0];
        /// <summary>Lines for the log: ids and numbers only.</summary>
        public readonly List<string> Notes = new List<string>();
    }

    /// <summary>
    /// Finds Xbox controllers (ADR-0034): every device with the interface XInput opens, of any make, and
    /// the plain HID gamepads of Microsoft's controllers. It only reads what Windows lists: nothing is
    /// written here, and a virtual controller (the ViGEm bus) is skipped. Runs on the pump's thread.
    /// </summary>
    internal static class XboxDevices
    {
        public const ushort Microsoft = 0x045E;

        public static XboxScan Scan()
        {
            var scan = new XboxScan();
            var byContainer = new Dictionary<string, XboxPadDevice>(StringComparer.OrdinalIgnoreCase);
            var xusb = XboxReport.XusbInterface;
            foreach (var (path, devInst) in XboxNative.InterfacePaths(xusb))
            {
                if (IsVirtual(devInst))
                {
                    scan.Virtual++;
                    scan.Notes.Add("skipped a virtual controller on the ViGEm bus (XInput device)");
                    continue;
                }
                XboxReport.TryVendorProduct(path, out var vendor, out var product);
                var pad = new XboxPadDevice
                {
                    ReportPath = path,
                    Vendor = vendor,
                    Product = product,
                    Link = XboxReport.LinkFromDevicePath(path),
                    Container = ContainerOf(devInst),
                };
                scan.Pads.Add(pad);
                if (pad.Container.Length > 0) byContainer[pad.Container] = pad;
            }

            // The report's second way: the plain HID gamepad of a Microsoft controller (usage page 1, usage 5).
            XboxNative.HidD_GetHidGuid(out var hid);
            foreach (var (path, devInst) in XboxNative.InterfacePaths(hid))
            {
                if (!XboxNative.HidGamepad(path, out var vendor, out var product, out var outputLength) || vendor != Microsoft) continue;
                if (IsVirtual(devInst))
                {
                    scan.Virtual++;
                    scan.Notes.Add("skipped a virtual controller on the ViGEm bus (HID gamepad)");
                    continue;
                }
                if (outputLength < XboxReport.Length)
                {
                    scan.Notes.Add(string.Format(CultureInfo.InvariantCulture, "HID gamepad {0:X4}:{1:X4} takes no rumble report (output {2} bytes)", vendor, product, outputLength));
                    continue;
                }
                var container = ContainerOf(devInst);
                if (container.Length > 0 && byContainer.TryGetValue(container, out var same))
                {
                    if (same.HidPath == null) same.HidPath = path;
                    continue;
                }
                var pad = new XboxPadDevice
                {
                    HidPath = path,
                    Vendor = vendor,
                    Product = product,
                    Link = XboxReport.LinkFromDevicePath(path),
                    Container = container,
                };
                scan.Pads.Add(pad);
                if (container.Length > 0) byContainer[container] = pad;
            }

            scan.XInputSlots = XboxXInput.Slots(scan.Notes);
            return scan;
        }

        /// <summary>Whether the device or one above it is the ViGEm bus (a virtual controller, ADR-0028 item 1).</summary>
        private static bool IsVirtual(int devInst)
        {
            var node = devInst;
            for (var depth = 0; depth < 16 && node != 0; depth++)
            {
                if (Virtual(XboxNative.DeviceId(node)) || Virtual(XboxNative.HardwareIds(node))) return true;
                if (XboxNative.CM_Get_Parent(out var parent, node, 0) != 0) break;
                node = parent;
            }
            return false;
        }

        private static bool Virtual(string text) =>
            text.IndexOf("VIGEM", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("NEFARIUS", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The container id both devices of one controller share, else its device instance id.</summary>
        private static string ContainerOf(int devInst)
        {
            var container = XboxNative.ContainerId(devInst);
            return container ?? XboxNative.DeviceId(devInst);
        }
    }

    /// <summary>
    /// One opened device that takes the rumble report (ADR-0034): a controller's XUSB interface or its
    /// plain HID gamepad, opened shared. Only the pump's thread uses it. Each write reuses the same
    /// buffers, OVERLAPPED and event, so it allocates nothing; a write still pending after
    /// <see cref="CapMs"/> is cancelled and counted as a timeout.
    /// </summary>
    internal sealed class XboxReportWriter : IDisposable
    {
        public const int CapMs = 50;
        public const int TimedOut = 1460;
        public const int DeviceGone = 1167;
        private const int CancelWaitMs = 200;

        private sealed class Shape
        {
            public Shape(int length, string name)
            {
                Length = length;
                Name = name;
            }

            public int Length { get; }
            public string Name { get; }
        }

        // The forms tried in order until the device takes one; the first taken is kept. The XUSB
        // interface took the 9-byte form on every link (2026-12-12); the plain HID gamepad, 16 bytes.
        // Only overlapped writes: each one can be cancelled after CapMs (HidD_SetOutputReport cannot).
        private static readonly Shape[] ReportShapes =
        {
            new Shape(9, "9 bytes, WriteFile"),
            new Shape(16, "16 bytes, WriteFile"),
        };

        private static readonly Shape[] HidShapes =
        {
            new Shape(16, "16 bytes, WriteFile"),
            new Shape(9, "9 bytes, WriteFile"),
        };

        private static readonly int OverlappedSize = 2 * IntPtr.Size + 8 + IntPtr.Size;
        private static readonly int EventOffset = 2 * IntPtr.Size + 8;

        private readonly SafeFileHandle _handle;
        private readonly Shape[] _shapes;
        private readonly byte[] _short = new byte[XboxReport.Length];
        private readonly byte[] _long = new byte[XboxReport.LongLength];
        private IntPtr _buffer, _overlapped, _event;
        private int _shape = -1;

        private XboxReportWriter(SafeFileHandle handle, Shape[] shapes)
        {
            _handle = handle;
            _shapes = shapes;
            Allocate();
        }

        /// <summary>Every form of the report was refused as a wrong form: this way does not reach the controller.</summary>
        public bool Rejected { get; private set; }

        /// <summary>The form the device took, or "-" before the first write that went.</summary>
        public string ShapeName => _shape < 0 ? "-" : _shapes[_shape].Name;

        /// <summary>Writes stuck in the driver after a cancel, whose memory was left to it rather than freed.</summary>
        public int Leaked { get; private set; }

        /// <summary>Opens a device shared, for overlapped writes. Null with the Windows error when it would not open.</summary>
        public static XboxReportWriter? Open(string path, bool plainHid, out int error)
        {
            var handle = XboxNative.CreateFile(path, XboxNative.GenericRead | XboxNative.GenericWrite, XboxNative.ShareReadWrite, IntPtr.Zero, XboxNative.OpenExisting, XboxNative.FileFlagOverlapped, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                error = Marshal.GetLastWin32Error();
                handle.Dispose();
                if (error != XboxNative.AccessDenied) return null;
                // Some devices take writes only: the report needs nothing else.
                handle = XboxNative.CreateFile(path, XboxNative.GenericWrite, XboxNative.ShareReadWrite, IntPtr.Zero, XboxNative.OpenExisting, XboxNative.FileFlagOverlapped, IntPtr.Zero);
                if (handle.IsInvalid)
                {
                    handle.Dispose();
                    return null;
                }
            }
            error = 0;
            return new XboxReportWriter(handle, plainHid ? HidShapes : ReportShapes);
        }

        /// <summary>
        /// Sends the motors. 0 when the device took it, else the Windows error (<see cref="TimedOut"/> for a
        /// write cancelled after <see cref="CapMs"/>). Until one form is taken, each is tried in turn, and
        /// only while the device answers that the form is wrong (<see cref="XboxReport.WrongForm"/>).
        /// </summary>
        public int Write(XboxMotors m)
        {
            if (_shape >= 0) return Send(_shapes[_shape], m);
            var last = 0;
            for (var i = 0; i < _shapes.Length; i++)
            {
                last = Send(_shapes[i], m);
                if (last == 0)
                {
                    _shape = i;
                    return 0;
                }
                // Gone, slow or a link waking up is not the form's fault: the next write tries again from the first form.
                if (!XboxReport.WrongForm(last)) return last;
            }
            Rejected = true;
            return last;
        }

        private int Send(Shape shape, XboxMotors m)
        {
            var report = XboxReport.Build(m, shape.Length, shape.Length == XboxReport.Length ? _short : _long);
            Marshal.Copy(report, 0, _buffer, shape.Length);
            Marshal.WriteIntPtr(_overlapped, 0, IntPtr.Zero);
            Marshal.WriteIntPtr(_overlapped, IntPtr.Size, IntPtr.Zero);
            Marshal.WriteInt64(_overlapped, 2 * IntPtr.Size, 0L);
            Marshal.WriteIntPtr(_overlapped, EventOffset, _event);
            if (XboxNative.WriteFile(_handle, _buffer, shape.Length, IntPtr.Zero, _overlapped)) return 0;
            var error = Marshal.GetLastWin32Error();
            if (error != XboxNative.IoPending) return error;
            if (XboxNative.WaitForSingleObject(_event, CapMs) == XboxNative.WaitObject0)
                return XboxNative.GetOverlappedResult(_handle, _overlapped, out _, false) ? 0 : Marshal.GetLastWin32Error();
            XboxNative.CancelIoEx(_handle, _overlapped);
            if (XboxNative.WaitForSingleObject(_event, CancelWaitMs) == XboxNative.WaitObject0)
                XboxNative.GetOverlappedResult(_handle, _overlapped, out _, false);
            else
            {
                // The driver still owns the buffer and the OVERLAPPED: freeing them would let it write into
                // freed memory. They are left to it, and the next writes get new ones.
                Leaked++;
                Allocate();
            }
            return TimedOut;
        }

        private void Allocate()
        {
            _buffer = Marshal.AllocHGlobal(XboxReport.LongLength);
            _overlapped = Marshal.AllocHGlobal(OverlappedSize);
            _event = XboxNative.CreateEvent(IntPtr.Zero, true, false, null);
        }

        public void Dispose()
        {
            _handle.Dispose();
            if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
            if (_overlapped != IntPtr.Zero) Marshal.FreeHGlobal(_overlapped);
            if (_event != IntPtr.Zero) XboxNative.CloseHandle(_event);
            _buffer = _overlapped = _event = IntPtr.Zero;
        }
    }

    /// <summary>
    /// XInput, the last way (ADR-0034): the two grips only, for when no controller takes the report.
    /// Never used on a controller the report reaches: on the cable, an XInput write zeroes the triggers.
    /// </summary>
    internal static class XboxXInput
    {
        /// <summary>The slots (0–3) with a gamepad, asked without reading its buttons.</summary>
        public static int[] Slots(List<string> notes)
        {
            var slots = new List<int>();
            try
            {
                for (var i = 0; i < 4; i++)
                {
                    if (XboxNative.XInputGetCapabilities(i, XboxNative.XInputFlagGamepad, out _) == 0) slots.Add(i);
                }
            }
            catch (DllNotFoundException)
            {
                notes.Add("XInput is not on this Windows");
            }
            catch (EntryPointNotFoundException)
            {
                notes.Add("XInput is not on this Windows");
            }
            return slots.ToArray();
        }

        /// <summary>Sets the two grips of one slot: 0, or the Windows error (1167 when it is gone).</summary>
        public static int Set(int slot, XboxMotors m)
        {
            var v = new XboxNative.XInputVibration { Left = XboxReport.XInputLevel(m.LeftMotor), Right = XboxReport.XInputLevel(m.RightMotor) };
            return XboxNative.XInputSetState(slot, ref v);
        }
    }

    /// <summary>Win32 for the Xbox controller's devices and the pump's clock.</summary>
    internal static class XboxNative
    {
        public const uint GenericRead = 0x80000000;
        public const uint GenericWrite = 0x40000000;
        public const uint ShareReadWrite = 0x1 | 0x2;
        public const uint OpenExisting = 3;
        public const uint FileFlagOverlapped = 0x40000000;
        public const int AccessDenied = 5;
        public const int SharingViolation = 32;
        public const int IoPending = 997;
        public const uint WaitObject0 = 0;
        public const uint Infinite = 0xFFFFFFFF;
        public const int XInputFlagGamepad = 1;
        public const uint TimerHighResolution = 0x2;
        public const uint TimerAllAccess = 0x1F0003;
        private const int DigcfPresent = 0x2;
        private const int DigcfDeviceInterface = 0x10;
        private const int HidpStatusSuccess = 0x00110000;
        private const int CmDrpHardwareId = 0x2;
        private const int DevpropTypeGuid = 0x0D;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        /// <summary>Every present device with the interface, with its device node.</summary>
        public static List<(string path, int devInst)> InterfacePaths(Guid iface)
        {
            var found = new List<(string, int)>();
            var set = SetupDiGetClassDevs(ref iface, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
            if (set == InvalidHandle) return found;
            try
            {
                for (var i = 0; ; i++)
                {
                    var data = new SpDeviceInterfaceData { CbSize = Marshal.SizeOf(typeof(SpDeviceInterfaceData)) };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref iface, i, ref data)) break;
                    var info = new SpDevinfoData { CbSize = Marshal.SizeOf(typeof(SpDevinfoData)) };
                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out var size, ref info);
                    if (size <= 0) continue;
                    var detail = Marshal.AllocHGlobal(size);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 in a 64-bit process, 6 in a 32-bit one.
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, size, out _, ref info)) continue;
                        var path = Marshal.PtrToStringUni(detail + 4);
                        if (!string.IsNullOrEmpty(path)) found.Add((path!, info.DevInst));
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
            return found;
        }

        /// <summary>Whether a HID device is a gamepad (usage page 1, usage 5), with its ids and output length. Opened for queries only.</summary>
        public static bool HidGamepad(string path, out ushort vendor, out ushort product, out int outputLength)
        {
            vendor = product = 0;
            outputLength = 0;
            using (var query = CreateFile(path, 0, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
            {
                if (query.IsInvalid) return false;
                var attributes = new HiddAttributes { Size = Marshal.SizeOf(typeof(HiddAttributes)) };
                if (!HidD_GetAttributes(query, ref attributes)) return false;
                vendor = attributes.VendorID;
                product = attributes.ProductID;
                if (!HidD_GetPreparsedData(query, out var data)) return false;
                try
                {
                    if (HidP_GetCaps(data, out var caps) != HidpStatusSuccess) return false;
                    outputLength = caps.OutputReportByteLength;
                    return caps.UsagePage == 1 && caps.Usage == 5;
                }
                finally
                {
                    HidD_FreePreparsedData(data);
                }
            }
        }

        public static string DeviceId(int devInst)
        {
            var id = new StringBuilder(512);
            return CM_Get_Device_ID(devInst, id, id.Capacity, 0) == 0 ? id.ToString() : "";
        }

        /// <summary>The device's hardware ids, joined (the list Windows keeps for it).</summary>
        public static string HardwareIds(int devInst)
        {
            var length = 0;
            CM_Get_DevNode_Registry_Property(devInst, CmDrpHardwareId, out _, null, ref length, 0);
            if (length <= 0) return "";
            var buffer = new byte[length];
            if (CM_Get_DevNode_Registry_Property(devInst, CmDrpHardwareId, out _, buffer, ref length, 0) != 0) return "";
            return Encoding.Unicode.GetString(buffer, 0, Math.Min(length, buffer.Length)).Replace('\0', ';');
        }

        /// <summary>The container id (one per physical device), or null.</summary>
        public static string? ContainerId(int devInst)
        {
            var key = new DevPropKey { FmtId = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), Pid = 2 };
            var buffer = new byte[16];
            var size = buffer.Length;
            if (CM_Get_DevNode_Property(devInst, ref key, out var type, buffer, ref size, 0) != 0 || type != DevpropTypeGuid || size != 16) return null;
            return new Guid(buffer).ToString();
        }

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

        [StructLayout(LayoutKind.Sequential)]
        private struct DevPropKey
        {
            public Guid FmtId;
            public int Pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XInputVibration
        {
            public ushort Left;
            public ushort Right;
        }

        // XINPUT_CAPABILITIES is 20 bytes; nothing in it is read.
        [StructLayout(LayoutKind.Sequential, Size = 20)]
        public struct XInputCapabilities
        {
            public byte Type;
        }

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid guid);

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

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid classGuid, int index, ref SpDeviceInterfaceData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail, int size, out int required, ref SpDevinfoData info);

        [DllImport("setupapi.dll")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("cfgmgr32.dll")]
        public static extern int CM_Get_Parent(out int parent, int devInst, int flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")]
        private static extern int CM_Get_Device_ID(int devInst, StringBuilder buffer, int length, int flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
        private static extern int CM_Get_DevNode_Registry_Property(int devInst, int property, out int type, byte[]? buffer, ref int length, int flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_PropertyW")]
        private static extern int CM_Get_DevNode_Property(int devInst, ref DevPropKey key, out int type, byte[] buffer, ref int size, int flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, int count, IntPtr written, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr overlapped, out int transferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateEvent(IntPtr attributes, bool manualReset, bool initialState, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForMultipleObjects(int count, IntPtr[] handles, bool waitAll, uint milliseconds);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr argument, bool resume);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint milliseconds);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint milliseconds);

        [DllImport("xinput1_4.dll")]
        public static extern int XInputGetCapabilities(int user, int flags, out XInputCapabilities capabilities);

        [DllImport("xinput1_4.dll")]
        public static extern int XInputSetState(int user, ref XInputVibration vibration);
    }
}
