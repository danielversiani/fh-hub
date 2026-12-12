using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>How an Xbox controller reaches the PC (ADR-0034): it sets how fast the app resends.</summary>
    public enum XboxLink
    {
        /// <summary>Not known (an XInput slot): paced like Bluetooth, the slower of the two.</summary>
        Unknown,
        /// <summary>The device path does not tell the USB cable from the wireless adapter; both were measured at 1 ms.</summary>
        CableOrAdapter,
        Cable,
        Adapter,
        Bluetooth,
    }

    /// <summary>The ways the app writes to one controller (ADR-0034), in the order they are tried.</summary>
    public enum XboxPath
    {
        /// <summary>No way to this controller.</summary>
        None,
        /// <summary>The rumble report on the device XInput itself opens (the XUSB interface): all four motors.</summary>
        Report,
        /// <summary>The same report on the controller's plain HID gamepad (Microsoft's controllers only): all four motors.</summary>
        HidReport,
        /// <summary>XInput: the two grips only, used only when no controller takes the report.</summary>
        XInput,
    }

    /// <summary>
    /// The Xbox controller's rumble report (ADR-0034): 9 bytes, <c>03 0F LT RT LG RG DUR 00 00</c>, each
    /// strength 0–100, written to the device XInput opens on the controller. The second byte says which
    /// motors the report changes (1 right grip, 2 left grip, 4 right trigger, 8 left trigger); the app
    /// always sets all four, so one report never leaves a motor to another writer.
    /// </summary>
    /// <remarks>
    /// The layout is a public fact, written down by X1nput (MIT) and in SDL's issue 12071 (zlib); no
    /// code is copied from them. The owner's Elite Series 2 took it on the wireless adapter, on
    /// Bluetooth and on the cable, with the game in front (test programs, 2026-12-12).
    /// </remarks>
    public static class XboxReport
    {
        /// <summary>The report's id, its first byte.</summary>
        public const byte Id = 0x03;
        public const byte RightGripBit = 0x01;
        public const byte LeftGripBit = 0x02;
        public const byte RightTriggerBit = 0x04;
        public const byte LeftTriggerBit = 0x08;
        /// <summary>All four motors: the only mask the app sends.</summary>
        public const byte AllMotors = 0x0F;
        /// <summary>The report's own length; the plain HID gamepad takes it padded to <see cref="LongLength"/>.</summary>
        public const int Length = 9;
        public const int LongLength = 16;
        public const byte MaxLevel = 100;
        /// <summary>The duration byte counts in steps of this many milliseconds.</summary>
        public const int TickMs = 10;
        /// <summary>
        /// How long one report asks the motors to run (0.5 s). The app resends every 1–3 ms while a motor is
        /// on, so this never shortens an effect; if the app stops sending (a hang, a crash), the motors stop
        /// on their own after it.
        /// </summary>
        public const byte Duration = 50;
        public const int DurationMs = Duration * TickMs;

        /// <summary>The device interface XInput opens on an Xbox controller (GUID_DEVINTERFACE_XUSB).</summary>
        public static readonly Guid XusbInterface = new Guid("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");

        private const string BleHid = "00001812-0000-1000-8000-00805f9b34fb";
        private const string ClassicHid = "00001124-0000-1000-8000-00805f9b34fb";
        private static readonly Regex Ids = new Regex(@"vid[_&](?:0002)?([0-9a-f]{4})[^#]*?pid[_&]([0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>A motor's strength (0–1) as the report's 0–100; NaN or below 0 is 0, above 1 is 100.</summary>
        public static byte Level(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0;
            if (v >= 1f) return MaxLevel;
            return (byte)Math.Round(v * (double)MaxLevel, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// The report for <paramref name="m"/>, <paramref name="length"/> bytes long (9, or more padded with
        /// zeros). With <paramref name="into"/> (exactly that long) it is filled and returned, so a write
        /// allocates nothing. Off is the same report with every strength at 0: the mask stays 0x0F.
        /// </summary>
        public static byte[] Build(XboxMotors m, int length = Length, byte[]? into = null)
        {
            if (length < Length) throw new ArgumentOutOfRangeException(nameof(length), "The rumble report has 9 bytes at least.");
            var r = into ?? new byte[length];
            if (r.Length != length) throw new ArgumentException("The buffer must be exactly the report's length.", nameof(into));
            r[0] = Id;
            r[1] = AllMotors;
            r[2] = Level(m.LeftTrigger);
            r[3] = Level(m.RightTrigger);
            r[4] = Level(m.LeftMotor);
            r[5] = Level(m.RightMotor);
            r[6] = Duration;
            // No delay and no repeat: one finite run, renewed by the next report.
            r[7] = 0;
            r[8] = 0;
            if (length > Length) Array.Clear(r, Length, length - Length);
            return r;
        }

        /// <summary>A grip's strength (0–1) as XInput's 0–65535.</summary>
        public static ushort XInputLevel(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0;
            if (v >= 1f) return ushort.MaxValue;
            return (ushort)Math.Round(v * (double)ushort.MaxValue, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// The link from the controller's device path: Bluetooth when the path carries the Bluetooth LE
        /// HID service (00001812), the classic Bluetooth HID one (00001124) or a Bluetooth vendor id
        /// ("vid&amp;0002…"); otherwise the cable or the adapter, which the path does not tell apart.
        /// </summary>
        public static XboxLink LinkFromDevicePath(string? path)
        {
            if (path == null || path.Length == 0) return XboxLink.Unknown;
            if (path.IndexOf(BleHid, StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf(ClassicHid, StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("vid&0002", StringComparison.OrdinalIgnoreCase) >= 0)
                return XboxLink.Bluetooth;
            return XboxLink.CableOrAdapter;
        }

        /// <summary>
        /// The link made sharper by what Windows.Gaming.Input says of a matching controller: wireless means
        /// the adapter (Bluetooth is already known from the path), wired the cable.
        /// </summary>
        public static XboxLink Refine(XboxLink link, bool? wireless) =>
            link != XboxLink.CableOrAdapter || wireless == null ? link : wireless.Value ? XboxLink.Adapter : XboxLink.Cable;

        /// <summary>
        /// How often the motors go again while one is on (the owner's drives, 2026-12-12): every 1 ms on the
        /// adapter and the cable; every 3 ms on Bluetooth, where 1 ms started weak; 3 ms when not known.
        /// </summary>
        public static int ResendMs(XboxLink link) => link == XboxLink.Bluetooth || link == XboxLink.Unknown ? 3 : 1;

        /// <summary>The vendor and product ids in a device path (USB, adapter, Bluetooth LE or classic).</summary>
        public static bool TryVendorProduct(string? path, out ushort vendor, out ushort product)
        {
            vendor = product = 0;
            if (path == null) return false;
            var m = Ids.Match(path);
            if (!m.Success) return false;
            vendor = ushort.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            product = ushort.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>The first way to try on a controller: the report on XInput's device, else the plain HID gamepad, else XInput.</summary>
        public static XboxPath FirstPath(bool hasReportDevice, bool hasHidGamepad) =>
            hasReportDevice ? XboxPath.Report : hasHidGamepad ? XboxPath.HidReport : XboxPath.XInput;

        /// <summary>The way after <paramref name="path"/> failed on a controller.</summary>
        public static XboxPath NextPath(XboxPath path, bool hasHidGamepad) => path switch
        {
            XboxPath.Report => hasHidGamepad ? XboxPath.HidReport : XboxPath.XInput,
            XboxPath.HidReport => XboxPath.XInput,
            _ => XboxPath.None,
        };

        /// <summary>Whether a way writes the report (all four motors).</summary>
        public static bool WritesReport(XboxPath path) => path == XboxPath.Report || path == XboxPath.HidReport;

        /// <summary>Failed writes in a row before a controller leaves a way, and for how long at least (<see cref="FailingToMoveMs"/>).</summary>
        public const int FailuresToMove = 10;
        public const long FailingToMoveMs = 1000;

        /// <summary>
        /// Whether a controller leaves its way after <paramref name="failures"/> failed writes in a row over
        /// <paramref name="failingForMs"/>. Both must be reached: at a 1 ms resend, ten failures are only
        /// 10 ms, and a short run of errors (a Bluetooth link waking up, a busy driver) is no refusal.
        /// </summary>
        public static bool MoveOnAfter(int failures, long failingForMs) => failures >= FailuresToMove && failingForMs >= FailingToMoveMs;

        /// <summary>
        /// Whether a write's Windows error says the device does not take this form of the report: invalid
        /// function (1), bad length (24), not supported (50), invalid parameter (87), buffer too small (122)
        /// or invalid buffer size (1784). Any other error (the controller gone, a slow write, a link waking
        /// up) is not the form's fault, so the same form is tried again.
        /// </summary>
        public static bool WrongForm(int error) => error == 1 || error == 24 || error == 50 || error == 87 || error == 122 || error == 1784;

        /// <summary>
        /// XInput is used only when no controller takes the report: on the cable an XInput write zeroes the
        /// triggers the report set (2026-12-12), so the two never go to the same controller.
        /// </summary>
        public static bool UseXInput(IEnumerable<XboxPath> paths)
        {
            foreach (var p in paths)
                if (WritesReport(p)) return false;
            return true;
        }

        /// <summary>The best way in use, for the page: the report, then the plain HID one, then XInput.</summary>
        public static XboxPath Best(IEnumerable<XboxPath> paths)
        {
            var best = XboxPath.None;
            foreach (var p in paths)
                if (p != XboxPath.None && (best == XboxPath.None || p < best)) best = p;
            return best;
        }
    }

    /// <summary>
    /// When to write to one controller (ADR-0034). Deterministic: the time (ms) comes in. While any motor
    /// is on, the motors go again every <see cref="ResendMs"/>: the game writes its own rumble whenever the
    /// player touches the controller, and only a fast resend wins (the owner's drives, 2026-12-12). A
    /// change goes at once. When everything goes to zero, zero goes <see cref="ZeroRepeats"/> times,
    /// <see cref="ResendMs"/> apart, then nothing while it stays zero. A failed write is tried again when
    /// the next one is due. Before the first change nothing is due, so opening a controller writes nothing.
    /// </summary>
    public sealed class XboxPacer
    {
        public const int ZeroRepeats = 3;

        private XboxMotors _wanted = XboxMotors.Off;
        private int _zerosLeft;
        private int _resendMs;
        private long _due = long.MaxValue;

        public XboxPacer(int resendMs)
        {
            ResendMs = resendMs;
        }

        /// <summary>The gap between two writes while something is on (1 ms at least).</summary>
        public int ResendMs
        {
            get => _resendMs;
            set => _resendMs = Math.Max(1, value);
        }

        /// <summary>What the motors should do.</summary>
        public XboxMotors Wanted => _wanted;

        /// <summary>The last motors the controller took (Off before any).</summary>
        public XboxMotors Written { get; private set; }

        /// <summary>When the next write is due, or <see cref="long.MaxValue"/> when nothing is left to send.</summary>
        public long NextDue => _due;

        /// <summary>Nothing left to send: everything is zero and the zeros went.</summary>
        public bool Idle => _due == long.MaxValue;

        public bool IsDue(long nowMs) => nowMs >= _due;

        /// <summary>What the motors should do from now on. A change is due at once; the same again changes nothing.</summary>
        /// <returns>True when it was a change.</returns>
        public bool Want(XboxMotors m, long nowMs)
        {
            if (m.Equals(_wanted)) return false;
            Force(m, nowMs);
            return true;
        }

        /// <summary>
        /// Sends <paramref name="m"/> at once even when it is no change, zero included (the player's stop
        /// button, or a controller opened again that may still run the last report).
        /// </summary>
        public void Force(XboxMotors m, long nowMs)
        {
            _wanted = m;
            _zerosLeft = m.IsOff ? ZeroRepeats : 0;
            _due = nowMs;
        }

        /// <summary>How the write of <see cref="Wanted"/> that started at <paramref name="nowMs"/> went.</summary>
        public void Wrote(bool ok, long nowMs)
        {
            if (_due == long.MaxValue) return;
            if (ok)
            {
                Written = _wanted;
                if (_wanted.IsOff && --_zerosLeft <= 0)
                {
                    _zerosLeft = 0;
                    _due = long.MaxValue;
                    return;
                }
            }
            _due = nowMs + _resendMs;
        }
    }
}
