using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using ForzaPaddock.Core.Pad;
using Microsoft.Win32.SafeHandles;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// Reads the player's physical controller for the controller boxes (the owner, 2026-12-12): a DualSense
    /// by its HID input reports, any other pad by XInput. Read only: nothing is ever written to the
    /// controller from here, no administrator is needed, and it keeps reading with the game in front.
    /// </summary>
    /// <remarks>
    /// It runs only while someone needs it (<see cref="Use"/> / <see cref="Release"/>), on a thread of its
    /// own. Windows gives every open handle of a HID device its own copy of the input reports, so reading
    /// takes nothing from the game, Steam or DSX. A DualSense read by HID wins: Steam Input or DSX may show
    /// it as an XInput pad too. With a DualSense and another pad both there, the other one is shown only
    /// when it moves while the DualSense rests (<see cref="SwitchMs"/>).
    /// </remarks>
    internal sealed class PadReader : IDisposable
    {
        /// <summary>XInput's pace (about 125 a second); a DualSense sends its reports by itself.</summary>
        public const int PollMs = 8;
        /// <summary>How often a missing pad is looked for.</summary>
        public const int RescanMs = 2000;
        /// <summary>How often a DualSense is looked for while an XInput pad is already read.</summary>
        public const int RescanBesideMs = 5000;
        /// <summary>The XInput pad wins over a DualSense when it moved this long after the DualSense last did.</summary>
        public const long SwitchMs = 1000;
        private const int JoinMs = 500;

        /// <summary>The one reader of the app.</summary>
        public static PadReader Shared { get; } = new PadReader();

        private readonly object _gate = new object();
        private readonly object _state = new object();
        private int _users;
        private Run? _run;
        private PadInputs _latest = PadInputs.Nothing;
        private bool _has;

        /// <summary>One start of the thread, with its own stop flag (a stop and a quick start again never share one).</summary>
        private sealed class Run
        {
            public volatile bool Stop;
            public readonly ManualResetEvent Wake = new ManualResetEvent(false);
            public Thread? Thread;
        }

        /// <summary>Someone shows a controller box that reads the controller: the reader runs while at least one does.</summary>
        public void Use()
        {
            lock (_gate)
            {
                if (_users++ > 0) return;
                var run = new Run();
                run.Thread = new Thread(() => Loop(run)) { IsBackground = true, Name = "Pad reader", Priority = ThreadPriority.Normal };
                _run = run;
                run.Thread.Start();
            }
        }

        /// <summary>The end of one <see cref="Use"/>; the last one stops the reader (its thread ends by itself, at once).</summary>
        public void Release()
        {
            lock (_gate)
            {
                if (_users == 0 || --_users > 0) return;
                StopLocked();
            }
        }

        /// <summary>Someone uses the reader (it may still be looking for a pad).</summary>
        public bool Active
        {
            get
            {
                lock (_gate) return _users > 0;
            }
        }

        /// <summary>The controller's latest state (<see cref="PadSource.Controller"/>); false when none is read now.</summary>
        public bool TryRead(out PadInputs pad)
        {
            lock (_state)
            {
                pad = _has ? _latest : PadInputs.Nothing;
                return _has;
            }
        }

        /// <summary>The controller read now, or <see cref="PadFamily.Unknown"/> when none.</summary>
        public PadFamily Family
        {
            get
            {
                lock (_state) return _has ? _latest.Family : PadFamily.Unknown;
            }
        }

        /// <summary>Stops the reader whoever uses it (the app closing).</summary>
        public void Dispose()
        {
            Run? stopped;
            lock (_gate)
            {
                _users = 0;
                stopped = StopLocked();
            }
            stopped?.Thread?.Join(JoinMs);
        }

        private Run? StopLocked()
        {
            var run = _run;
            _run = null;
            if (run == null) return null;
            // Woken first: once it sees the stop, the thread lets go of its event, which is never touched after.
            run.Wake.Set();
            run.Stop = true;
            lock (_state)
            {
                _latest = PadInputs.Nothing;
                _has = false;
            }
            return run;
        }

        private void Publish(Run run, PadInputs pad, bool has)
        {
            lock (_state)
            {
                if (run.Stop) return;
                _latest = pad;
                _has = has;
            }
        }

        private void Loop(Run run)
        {
            var devices = new Devices();
            try
            {
                while (!run.Stop)
                {
                    try
                    {
                        devices.Step();
                        var pad = devices.Pick(out var has);
                        Publish(run, pad, has);
                        devices.Wait(run.Wake);
                    }
                    catch (Exception)
                    {
                        // Never take the app down: drop the pads, rest a moment, look for them again.
                        devices.Drop();
                        Publish(run, PadInputs.Nothing, false);
                        run.Wake.WaitOne(50);
                    }
                }
            }
            finally
            {
                devices.Dispose();
                run.Wake.Dispose();
            }
        }

        /// <summary>The pads one run of the thread reads, and when it looks and polls next (only that thread touches it).</summary>
        private sealed class Devices : IDisposable
        {
            private const long Never = long.MinValue / 2;

            private readonly Stopwatch _clock = Stopwatch.StartNew();
            private readonly IntPtr _timer = HighResolutionTimer();
            private readonly IntPtr[] _handles = new IntPtr[3];
            private SenseInput? _sense;
            private bool _xinput = true;
            private int _slot = -1;
            private long _senseScanAt, _slotScanAt, _pollAt;
            private long _senseMoved = Never, _slotMoved = Never;
            private PadInputs _sensePad = PadInputs.Nothing, _slotPad = PadInputs.Nothing;

            /// <summary>Looks for missing pads when due, takes every DualSense report that came and polls XInput when due.</summary>
            public void Step()
            {
                var now = _clock.ElapsedMilliseconds;
                if (_sense == null && now >= _senseScanAt)
                {
                    _sense = SenseInput.Open(DualSenseHid.FindForReading());
                    _senseScanAt = now + (_slot >= 0 ? RescanBesideMs : RescanMs);
                    _sensePad = PadInputs.Nothing;
                    _senseMoved = Never;
                }
                if (_xinput && _slot < 0 && now >= _slotScanAt)
                {
                    _slot = FirstSlot(ref _xinput);
                    _slotScanAt = now + RescanMs;
                    _pollAt = now;
                    _slotPad = PadInputs.Nothing;
                    _slotMoved = Never;
                }

                // Every report that came since the last pass: the newest wins.
                if (_sense != null)
                {
                    int got;
                    while ((got = _sense.Poll()) > 0)
                    {
                        if (!PadReports.DualSense(_sense.Report, _sense.Count, _sense.Bluetooth, out var pad)) continue;
                        _sensePad = pad;
                        if (!pad.AtRest) _senseMoved = now;
                    }
                    if (got < 0)
                    {
                        _sense.Dispose();
                        _sense = null;
                        _senseScanAt = now + RescanMs;
                        _sensePad = PadInputs.Nothing;
                    }
                }
                if (_slot >= 0 && now >= _pollAt)
                {
                    _pollAt = now + PollMs;
                    if (XInputGetState(_slot, out var s) == 0)
                    {
                        _slotPad = PadReports.XInput(s.Buttons, s.LeftTrigger, s.RightTrigger, s.ThumbLX, s.ThumbLY, s.ThumbRX, s.ThumbRY);
                        if (!_slotPad.AtRest) _slotMoved = now;
                    }
                    else
                    {
                        _slot = -1;
                        _slotScanAt = now + RescanMs;
                        _slotPad = PadInputs.Nothing;
                    }
                }
            }

            /// <summary>The pad to show: the DualSense, unless the other pad moved while it rested.</summary>
            public PadInputs Pick(out bool has)
            {
                var senseOk = _sense != null && _sensePad.Source == PadSource.Controller;
                var slotOk = _slot >= 0 && _slotPad.Source == PadSource.Controller;
                has = senseOk || slotOk;
                if (senseOk && (!slotOk || _slotMoved <= _senseMoved + SwitchMs)) return _sensePad;
                return slotOk ? _slotPad : PadInputs.Nothing;
            }

            /// <summary>
            /// Sleeps until the next XInput poll (on the high-resolution timer when Windows has one), the next
            /// look for a pad, a DualSense report or the stop, whichever comes first.
            /// </summary>
            public void Wait(ManualResetEvent wake)
            {
                var now = _clock.ElapsedMilliseconds;
                var untilPoll = _slot >= 0 ? _pollAt - now : long.MaxValue;
                var untilScan = Math.Min(_sense == null ? _senseScanAt - now : long.MaxValue, _xinput && _slot < 0 ? _slotScanAt - now : long.MaxValue);
                var ms = Math.Max(0L, Math.Min(1000L, Math.Min(untilPoll, untilScan)));
                if (ms == 0) return;
                var count = 0;
                _handles[count++] = wake.SafeWaitHandle.DangerousGetHandle();
                if (_sense != null && _sense.Pending) _handles[count++] = _sense.Event;
                var timed = false;
                if (untilPoll <= untilScan && _timer != IntPtr.Zero)
                {
                    // Negative: relative, in 100 ns steps.
                    var relative = -ms * 10000L;
                    timed = XboxNative.SetWaitableTimer(_timer, ref relative, 0, IntPtr.Zero, IntPtr.Zero, false);
                    if (timed) _handles[count++] = _timer;
                }
                // With the timer, the wait's own timeout is only a safety net.
                XboxNative.WaitForMultipleObjects(count, _handles, false, (uint)ms + (timed ? 50u : 0u));
            }

            /// <summary>Forgets both pads (after an error); they are looked for again after <see cref="RescanMs"/>, so an error that stays never spins.</summary>
            public void Drop()
            {
                _sense?.Dispose();
                _sense = null;
                _slot = -1;
                _senseScanAt = _slotScanAt = _clock.ElapsedMilliseconds + RescanMs;
                _sensePad = _slotPad = PadInputs.Nothing;
            }

            public void Dispose()
            {
                _sense?.Dispose();
                _sense = null;
                if (_timer != IntPtr.Zero) XboxNative.CloseHandle(_timer);
            }
        }

        private static IntPtr HighResolutionTimer()
        {
            try
            {
                return XboxNative.CreateWaitableTimerExW(IntPtr.Zero, null, XboxNative.TimerHighResolution, XboxNative.TimerAllAccess);
            }
            catch (EntryPointNotFoundException)
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>The first XInput slot (0–3) with a pad, or -1; <paramref name="available"/> turns false for good without XInput.</summary>
        private static int FirstSlot(ref bool available)
        {
            try
            {
                for (var i = 0; i < 4; i++)
                    if (XInputGetState(i, out _) == 0) return i;
            }
            catch (DllNotFoundException)
            {
                available = false;
            }
            catch (EntryPointNotFoundException)
            {
                available = false;
            }
            return -1;
        }

        /// <summary>
        /// A DualSense's HID collection opened for reading only (shared, overlapped), one report at a time.
        /// The buffer and the OVERLAPPED live in unmanaged memory, made once: no allocation per report.
        /// </summary>
        private sealed class SenseInput : IDisposable
        {
            private static readonly int OverlappedSize = 2 * IntPtr.Size + 8 + IntPtr.Size;
            private static readonly int EventOffset = 2 * IntPtr.Size + 8;
            private const int CancelWaitMs = 200;

            private readonly SafeFileHandle _handle;
            private readonly int _length;
            private IntPtr _buffer, _overlapped;

            private SenseInput(SafeFileHandle handle, int length, bool bluetooth)
            {
                _handle = handle;
                _length = length;
                Bluetooth = bluetooth;
                Report = new byte[length];
                _buffer = Marshal.AllocHGlobal(length);
                _overlapped = Marshal.AllocHGlobal(OverlappedSize);
                Event = XboxNative.CreateEvent(IntPtr.Zero, true, false, null);
            }

            public bool Bluetooth { get; }
            /// <summary>The last report read, its id first.</summary>
            public byte[] Report { get; }
            /// <summary>How many bytes of <see cref="Report"/> the last read filled.</summary>
            public int Count { get; private set; }
            /// <summary>A read is waiting for the next report.</summary>
            public bool Pending { get; private set; }
            /// <summary>Signalled when the pending read has a report.</summary>
            public IntPtr Event { get; }

            public static SenseInput? Open(PadProbe? probe)
            {
                if (probe == null || probe.OutputLength < 10) return null;
                var handle = XboxNative.CreateFile(probe.Path, XboxNative.GenericRead, XboxNative.ShareReadWrite, IntPtr.Zero,
                                                   XboxNative.OpenExisting, XboxNative.FileFlagOverlapped, IntPtr.Zero);
                if (handle.IsInvalid)
                {
                    handle.Dispose();
                    return null;
                }
                var input = new SenseInput(handle, probe.OutputLength, probe.Link == PadLink.Bluetooth);
                if (input.Event != IntPtr.Zero) return input;
                input.Dispose();
                return null;
            }

            /// <summary>1 when a report came (in <see cref="Report"/>), 0 while waiting for one, -1 when the controller is gone.</summary>
            public int Poll()
            {
                if (!Pending)
                {
                    Marshal.WriteIntPtr(_overlapped, 0, IntPtr.Zero);
                    Marshal.WriteIntPtr(_overlapped, IntPtr.Size, IntPtr.Zero);
                    Marshal.WriteInt64(_overlapped, 2 * IntPtr.Size, 0L);
                    Marshal.WriteIntPtr(_overlapped, EventOffset, Event);
                    if (!ReadFile(_handle, _buffer, _length, IntPtr.Zero, _overlapped))
                    {
                        if (Marshal.GetLastWin32Error() != XboxNative.IoPending) return -1;
                        Pending = true;
                        if (XboxNative.WaitForSingleObject(Event, 0) != XboxNative.WaitObject0) return 0;
                    }
                }
                else if (XboxNative.WaitForSingleObject(Event, 0) != XboxNative.WaitObject0) return 0;
                Pending = false;
                if (!XboxNative.GetOverlappedResult(_handle, _overlapped, out var read, false)) return -1;
                Count = Math.Min(read, Report.Length);
                Marshal.Copy(_buffer, Report, 0, Count);
                return 1;
            }

            public void Dispose()
            {
                var leave = false;
                if (Pending)
                {
                    XboxNative.CancelIoEx(_handle, _overlapped);
                    if (XboxNative.WaitForSingleObject(Event, CancelWaitMs) == XboxNative.WaitObject0)
                        XboxNative.GetOverlappedResult(_handle, _overlapped, out _, false);
                    // The driver still owns the buffer and the OVERLAPPED: freeing them would let it write into freed memory.
                    else leave = true;
                    Pending = false;
                }
                _handle.Dispose();
                if (!leave)
                {
                    if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
                    if (_overlapped != IntPtr.Zero) Marshal.FreeHGlobal(_overlapped);
                }
                if (Event != IntPtr.Zero) XboxNative.CloseHandle(Event);
                _buffer = _overlapped = IntPtr.Zero;
            }
        }

        // XINPUT_STATE: the packet number, then XINPUT_GAMEPAD (Microsoft's documentation).
        [StructLayout(LayoutKind.Sequential)]
        private struct XInputState
        {
            public uint PacketNumber;
            public ushort Buttons;
            public byte LeftTrigger;
            public byte RightTrigger;
            public short ThumbLX;
            public short ThumbLY;
            public short ThumbRX;
            public short ThumbRY;
        }

        [DllImport("xinput1_4.dll")]
        private static extern int XInputGetState(int user, out XInputState state);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int count, IntPtr read, IntPtr overlapped);
    }
}
