using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Pad
{
    /// <summary>What the pump shows the page: a new object on each change, read from any thread.</summary>
    internal sealed class XboxPumpView
    {
        public static readonly XboxPumpView Before = new XboxPumpView();

        /// <summary>The controllers were looked for at least once.</summary>
        public bool Scanned { get; set; }
        /// <summary>The best way in use.</summary>
        public XboxPath Path { get; set; }
        /// <summary>The link of the first controller on that way, from its device path.</summary>
        public XboxLink Link { get; set; }
        public ushort Vendor { get; set; }
        public ushort Product { get; set; }
        /// <summary>Controllers found by their devices.</summary>
        public int Pads { get; set; }
        /// <summary>XInput slots with a controller.</summary>
        public int Slots { get; set; }
        /// <summary>The Windows error of a controller that would not open (5 or 32: another program took or hid it), else 0.</summary>
        public int OpenError { get; set; }
    }

    /// <summary>
    /// The one thread that talks to the Xbox controllers (ADR-0034). The live effects and the tests only
    /// <see cref="Post"/> what the motors should do: a slot where the latest wins, which never blocks the
    /// telemetry or the window. This thread finds the controllers, opens them and writes, each controller
    /// at the pace of its link (<see cref="XboxPacer"/>): every 1 ms on the adapter and the cable, every 3
    /// ms on Bluetooth, while a motor is on; three zeros when everything stops; then it sleeps on the slot.
    /// </summary>
    /// <remarks>
    /// <para>While something is on it waits on a high-resolution timer (Windows 10 1803 and later); without
    /// one it asks Windows for 1 ms timers only while the motors run, and gives them back when they stop.</para>
    /// <para>Its own safety net: with a motor on and nothing posted for <see cref="SelfStopMs"/>, it writes
    /// zero by itself. Each report also runs the motors for 0.5 s at most, so a hung app stops them too.</para>
    /// </remarks>
    internal sealed class XboxPump : IDisposable
    {
        /// <summary>A motor on and nothing posted this long: the pump stops the motors itself.</summary>
        public const long SelfStopMs = 2000;
        /// <summary>How long closing waits for the zero to be written.</summary>
        public const int CloseWaitMs = 300;
        /// <summary>A controller that left its first way after a run of failed writes tries it again this much later…</summary>
        public const long RetryFirstWayMs = 5000;
        /// <summary>…this many times, until a write on its first way goes again.</summary>
        public const int MaxRetries = 3;
        private const long RescanDelayMs = 500;
        private const long RescanGapMs = 2000;
        private const int MaxErrorNotes = 5;

        private readonly XboxLog _log;
        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _slotGate = new object();
        private readonly double _msPerTick = 1000.0 / Stopwatch.Frequency;

        // The slot: written by any thread under _slotGate, taken by the pump.
        private XboxMotors _slotMotors = XboxMotors.Off;
        private string _slotReason = "";
        private bool _slotForce;
        private long _slotSeq;
        private string? _slotRescan;

        private volatile bool _stop;
        private volatile bool _fold;
        private volatile bool _gameInFront;
        private volatile XboxPumpView _view = XboxPumpView.Before;
        private long _doneSeq;
        private int _changes;
        private bool _disposed;

        // The pump thread's own.
        private readonly List<Pad> _pads = new List<Pad>();
        private readonly IntPtr[] _waitHandles = new IntPtr[2];
        private XInputSide? _xinput;
        private int[] _slots = new int[0];
        private int _virtual;
        private bool _xinputFailed;
        // XInput was let go after failed writes: a grip may still run (XInput holds it until the next
        // write), so the next XInput side, or closing, sends zero.
        private bool _xinputMayRun;
        // Per controller (its device path): retries of its first way after a run of failed writes.
        private readonly Dictionary<string, int> _retries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private XboxMotors _wanted = XboxMotors.Off;
        private string _zeroReason = "";
        private long _takenSeq;
        private long _lastPostAt;
        // The first look happens on the thread's first pass, inside its guard.
        private long _rescanAt = 0;
        private string _rescanWhy = "first use";
        private long _lastScanAt = long.MinValue / 2;
        private long _secondStart = -1;
        private IntPtr _timer;
        private bool _coarse;
        private int _errorNotes;

        public XboxPump(XboxLog log, bool foldTriggers)
        {
            _log = log;
            _fold = foldTriggers;
            // Above normal: each pass is a few microseconds, and a late one lets the game's rumble through.
            _thread = new Thread(Run) { IsBackground = true, Name = "Xbox motors", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        /// <summary>XInput only (no trigger motors): the trigger effects go to the grip on their side.</summary>
        public bool FoldTriggers
        {
            get => _fold;
            set => _fold = value;
        }

        /// <summary>For the log only, from the window's timer.</summary>
        public bool GameInFront
        {
            get => _gameInFront;
            set => _gameInFront = value;
        }

        public XboxPumpView View => _view;

        /// <summary>Goes up whenever <see cref="View"/> changed.</summary>
        public int Changes => Volatile.Read(ref _changes);

        /// <summary>
        /// What the motors should do from now on (any thread; never blocks on the controller). The latest
        /// post wins. <paramref name="reason"/> names a zero in the log; <paramref name="force"/> sends even
        /// what is no change (the stop button's zeros).
        /// </summary>
        /// <returns>The post's number.</returns>
        public long Post(XboxMotors m, string reason, bool force = false)
        {
            long seq;
            lock (_slotGate)
            {
                // Closing: only zeros from now on, so a late packet cannot take the place of the closing zero.
                if (_disposed && !m.IsOff) return _slotSeq;
                _slotMotors = m;
                _slotReason = reason;
                _slotForce |= force;
                seq = ++_slotSeq;
            }
            Wake();
            return seq;
        }

        /// <summary>Looks for the controllers again, a moment from now (any thread; several calls make one look).</summary>
        public void Rescan(string why)
        {
            lock (_slotGate) _slotRescan = why;
            Wake();
        }

        private void Wake()
        {
            try
            {
                _wake.Set();
            }
            catch (ObjectDisposedException)
            {
                // Closed: nothing more goes to the controller.
            }
        }

        private void Run()
        {
            // An exception leaving a background thread would close the app: none does.
            try
            {
                Loop();
            }
            catch (Exception e)
            {
                _log.Note("motors thread stopped: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8", CultureInfo.InvariantCulture));
            }
            finally
            {
                try
                {
                    Close();
                }
                catch (Exception)
                {
                    // Closing handles at the end: nothing more to do.
                }
            }
        }

        private void Loop()
        {
            try
            {
                _timer = XboxNative.CreateWaitableTimerExW(IntPtr.Zero, null, XboxNative.TimerHighResolution, XboxNative.TimerAllAccess);
            }
            catch (EntryPointNotFoundException)
            {
                _timer = IntPtr.Zero;
            }
            _waitHandles[0] = _wake.SafeWaitHandle.DangerousGetHandle();
            _waitHandles[1] = _timer;
            _log.Note(_timer != IntPtr.Zero
                ? "motors thread started (high-resolution timer)"
                : "motors thread started (no high-resolution timer: 1 ms system timer while the motors run)");
            while (true)
            {
                try
                {
                    var now = Now();
                    if (Take(now)) break;
                    if (now >= _rescanAt) Scan(_rescanWhy, now);
                    SelfStop(now);
                    WriteDue(now);
                    Second(Now(), false);
                    Settle();
                    Wait();
                }
                catch (Exception e)
                {
                    // Never take the app down: note it, rest a moment, go on.
                    if (_errorNotes++ < MaxErrorNotes)
                        _log.Note("motors thread error: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8", CultureInfo.InvariantCulture));
                    Thread.Sleep(50);
                }
            }
        }

        private long Now() => (long)(Stopwatch.GetTimestamp() * _msPerTick);

        /// <summary>Takes what was posted. True when the pump should stop.</summary>
        private bool Take(long now)
        {
            XboxMotors m;
            string reason;
            bool force;
            long seq;
            string? rescan;
            lock (_slotGate)
            {
                m = _slotMotors;
                reason = _slotReason;
                force = _slotForce;
                _slotForce = false;
                seq = _slotSeq;
                rescan = _slotRescan;
                _slotRescan = null;
            }
            if (rescan != null) ScheduleRescan(rescan, now);
            if (seq != _takenSeq)
            {
                _takenSeq = seq;
                _lastPostAt = now;
                Apply(m, reason, force, now);
            }
            return _stop;
        }

        private void Apply(XboxMotors m, string reason, bool force, long now)
        {
            if (m.IsOff && (!_wanted.IsOff || force)) _zeroReason = reason;
            _wanted = m;
            foreach (var pad in _pads)
            {
                if (!XboxReport.WritesReport(pad.Path)) continue;
                if (force) pad.Pacer.Force(m, now);
                else pad.Pacer.Want(m, now);
            }
            if (_xinput != null)
            {
                var grips = ForXInput(m);
                if (force) _xinput.Pacer.Force(grips, now);
                else _xinput.Pacer.Want(grips, now);
            }
        }

        /// <summary>XInput has the grips only: the triggers are folded into them, or left out.</summary>
        private XboxMotors ForXInput(XboxMotors m) => _fold ? m.FoldTriggers() : new XboxMotors(m.LeftMotor, m.RightMotor, 0f, 0f);

        private void SelfStop(long now)
        {
            if (_wanted.IsOff || now - _lastPostAt < SelfStopMs) return;
            _log.Note("nothing posted for " + SelfStopMs / 1000 + " s with a motor on: the motors thread sends zero");
            Apply(XboxMotors.Off, "motors thread, nothing posted", false, now);
        }

        private void WriteDue(long now)
        {
            for (var i = 0; i < _pads.Count; i++)
            {
                var pad = _pads[i];
                var writer = pad.Writer;
                if (writer == null || !pad.Pacer.IsDue(now)) continue;
                var wanted = pad.Pacer.Wanted;
                var start = Stopwatch.GetTimestamp();
                var error = writer.Write(wanted);
                pad.Counts.Add(error, (Stopwatch.GetTimestamp() - start) * _msPerTick, wanted.IsOff);
                pad.Pacer.Wrote(error == 0, (long)(start * _msPerTick));
                if (error == 0)
                {
                    pad.Failures = 0;
                    if (_retries.Count > 0 && pad.Path == pad.First) _retries.Remove(pad.Key);
                    if (!pad.ShapeNoted)
                    {
                        pad.ShapeNoted = true;
                        _log.Note("controller " + pad.Device.Number + ": " + PathName(pad.Path) + " took the report (" + writer.ShapeName + ")");
                    }
                    continue;
                }
                if (error == XboxReportWriter.DeviceGone)
                {
                    Gone(pad, now);
                    continue;
                }
                if (writer.Rejected)
                {
                    MoveOn(pad, "every form of the report was refused, error " + error, now);
                    continue;
                }
                var at = (long)(start * _msPerTick);
                if (pad.Failures++ == 0) pad.FailingSince = at;
                if (!XboxReport.MoveOnAfter(pad.Failures, at - pad.FailingSince)) continue;
                MoveOn(pad, pad.Failures + " failed writes in a row over " + (at - pad.FailingSince) + " ms, last error " + error, now);
                RetryLater(pad, now);
            }
            var x = _xinput;
            if (x == null || !x.Pacer.IsDue(now)) return;
            var m = x.Pacer.Wanted;
            var began = Stopwatch.GetTimestamp();
            var failed = 0;
            foreach (var slot in x.Slots)
            {
                var e = XboxXInput.Set(slot, m);
                if (e != 0) failed = e;
            }
            x.Counts.Add(failed, (Stopwatch.GetTimestamp() - began) * _msPerTick, m.IsOff);
            var wroteAt = (long)(began * _msPerTick);
            x.Pacer.Wrote(failed == 0, wroteAt);
            if (failed == 0)
            {
                x.Failures = 0;
                return;
            }
            if (x.Failures++ == 0) x.FailingSince = wroteAt;
            if (failed == XboxReportWriter.DeviceGone) ScheduleRescan("an XInput controller is gone", now);
            else if (!XboxReport.MoveOnAfter(x.Failures, wroteAt - x.FailingSince)) return;
            _log.Note("XInput: error " + failed + (failed == XboxReportWriter.DeviceGone ? " (gone)" : " after " + x.Failures + " failed writes in a row") +
                ": XInput left until the next look");
            // XInput holds a grip until the next write: the slots still there get zero before XInput is let
            // go, and the next XInput side sends zero again (one of them may come back).
            ZeroXInput();
            _xinputMayRun = true;
            _xinputFailed = true;
            _xinput = null;
            Publish();
        }

        /// <summary>
        /// A controller that left a way after a run of failed writes (not a refusal of the report) gets its
        /// first way back on a later look: a Bluetooth link or a busy driver may take the report again.
        /// <see cref="MaxRetries"/> times at most, until a write on its first way goes again.
        /// </summary>
        private void RetryLater(Pad pad, long now)
        {
            _retries.TryGetValue(pad.Key, out var n);
            if (n >= MaxRetries)
            {
                _log.Note("controller " + pad.Device.Number + ": stays on " + PathName(pad.Path) + " until the next look (" + MaxRetries + " retries of its first way)");
                return;
            }
            _retries[pad.Key] = n + 1;
            ScheduleRescan("controller " + pad.Device.Number + " tries its first way again", now, RetryFirstWayMs);
        }

        /// <summary>Unplugged or switched off: nothing more goes to it until the next look, a moment from now.</summary>
        private void Gone(Pad pad, long now)
        {
            pad.Writer?.Dispose();
            pad.Writer = null;
            pad.Path = XboxPath.None;
            _log.Note("controller " + pad.Device.Number + " is gone (error " + XboxReportWriter.DeviceGone + "): looking again");
            ScheduleRescan("a controller is gone", now);
            Publish();
        }

        /// <summary>A controller's way failed: the next one (ADR-0034 order). Its writer is closed first, so two ways never write to it.</summary>
        private void MoveOn(Pad pad, string why, long now)
        {
            var from = pad.Path;
            pad.Writer?.Dispose();
            pad.Writer = null;
            pad.Failures = 0;
            pad.ShapeNoted = false;
            pad.Path = XboxReport.NextPath(pad.Path, pad.Device.HidPath != null);
            _log.Note("controller " + pad.Device.Number + ": " + PathName(from) + " -> " + PathName(pad.Path) + " (" + why + ")");
            // Something on, or zeros still to go: the new way gets them at once.
            var resend = !_wanted.IsOff || !pad.Pacer.Idle;
            Open(pad, now, resend);
            UpdateXInput(now, resend);
            Publish();
        }

        /// <summary>Opens the controller's way, moving on while one will not open. <paramref name="resend"/>: send what is wanted at once.</summary>
        private void Open(Pad pad, long now, bool resend)
        {
            while (XboxReport.WritesReport(pad.Path))
            {
                var hid = pad.Path == XboxPath.HidReport;
                var path = hid ? pad.Device.HidPath : pad.Device.ReportPath;
                var error = 0;
                var writer = path == null ? null : XboxReportWriter.Open(path, hid, out error);
                if (writer != null)
                {
                    pad.Writer = writer;
                    if (resend) pad.Pacer.Force(_wanted, now);
                    return;
                }
                if (error == XboxNative.AccessDenied || error == XboxNative.SharingViolation) pad.OpenError = error;
                var next = XboxReport.NextPath(pad.Path, pad.Device.HidPath != null);
                _log.Note("controller " + pad.Device.Number + ": " + PathName(pad.Path) + " would not open (error " + error +
                    (error == XboxNative.AccessDenied || error == XboxNative.SharingViolation ? ": another program took or hid it" : "") + ") -> " + PathName(next));
                pad.Path = next;
            }
        }

        /// <summary>
        /// XInput only when no controller takes the report (ADR-0034): on the cable an XInput write zeroes
        /// the triggers the report set. Never with a virtual controller present: XInput cannot tell them apart.
        /// </summary>
        private void UpdateXInput(long now, bool resend)
        {
            var paths = new List<XboxPath>(_pads.Count);
            foreach (var pad in _pads) paths.Add(pad.Path);
            var use = _slots.Length > 0 && !_xinputFailed && XboxReport.UseXInput(paths);
            if (paths.Contains(XboxPath.XInput) && !XboxReport.UseXInput(paths))
                _log.Note("a controller left with XInput only stays still: another one takes the report, and XInput would zero the triggers on the cable");
            if (use && _virtual > 0)
            {
                _log.Note("XInput not used: a virtual controller is present, and XInput cannot tell it from a real one");
                use = false;
            }
            if (use == (_xinput != null)) return;
            if (use)
            {
                _xinput = new XInputSide(_slots);
                _log.Note("XInput (grips only) on slots " + string.Join(",", _slots) + ": no controller took the report; triggers " +
                    (_fold ? "folded into the grips" : "left out") + ", resend every " + _xinput.Pacer.ResendMs + " ms");
                // A grip left on by an XInput side let go after failures gets zero here too.
                if (resend || _xinputMayRun) _xinput.Pacer.Force(ForXInput(_wanted), now);
                _xinputMayRun = false;
            }
            else
            {
                ZeroXInput();
                _xinput = null;
                _log.Note("XInput left: a controller takes the report");
            }
        }

        /// <summary>Zero once through XInput before letting it go, if it may have left a grip on.</summary>
        private void ZeroXInput()
        {
            var x = _xinput;
            if (x == null || x.Pacer.Idle && x.Pacer.Written.IsOff) return;
            foreach (var slot in x.Slots) XboxXInput.Set(slot, XboxMotors.Off);
        }

        private void ScheduleRescan(string why, long now, long delayMs = RescanDelayMs)
        {
            var at = Math.Max(now + delayMs, _lastScanAt + RescanGapMs);
            if (at >= _rescanAt) return;
            _rescanAt = at;
            _rescanWhy = why;
        }

        /// <summary>Looks for the controllers (reads only) and opens their ways. Something on goes again at once on what is found.</summary>
        private void Scan(string why, long now)
        {
            _rescanAt = long.MaxValue;
            _lastScanAt = now;
            var pending = !_wanted.IsOff;
            foreach (var pad in _pads)
            {
                if (!pad.Pacer.Idle) pending = true;
                pad.Writer?.Dispose();
            }
            _pads.Clear();
            if (_xinput != null)
            {
                ZeroXInput();
                _xinput = null;
            }
            _xinputFailed = false;

            XboxScan scan;
            try
            {
                scan = XboxDevices.Scan();
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is DllNotFoundException || e is EntryPointNotFoundException || e is ArgumentException)
            {
                _log.Note("looking for controllers failed: " + e.GetType().Name);
                scan = new XboxScan();
            }
            _virtual = scan.Virtual;
            _slots = scan.XInputSlots;
            _log.Note("looking for controllers (" + why + "): " + scan.Pads.Count + " found, " + _slots.Length + " XInput slot(s)" +
                (scan.Virtual > 0 ? ", " + scan.Virtual + " virtual skipped" : ""));
            foreach (var note in scan.Notes) _log.Note(note);
            var number = 0;
            foreach (var device in scan.Pads)
            {
                device.Number = ++number;
                var pad = new Pad(device, XboxReport.FirstPath(device.ReportPath != null, device.HidPath != null));
                var because = pad.Path == XboxPath.Report ? "it has the XInput device" : pad.Path == XboxPath.HidReport ? "no XInput device, a Microsoft HID gamepad" : "no device for the report";
                _log.Note(string.Format(CultureInfo.InvariantCulture,
                    "controller {0}: {1:X4}:{2:X4}, {3} (from the device path), XInput device {4}, HID gamepad {5}, first way {6} ({7}), resend every {8} ms",
                    device.Number, device.Vendor, device.Product, LinkName(device.Link), device.ReportPath != null ? "yes" : "no",
                    device.HidPath != null ? "yes" : "no", PathName(pad.Path), because, pad.Pacer.ResendMs));
                Open(pad, now, pending);
                _pads.Add(pad);
            }
            UpdateXInput(now, pending);
            Publish();
        }

        /// <summary>The view for the page, after a change.</summary>
        private void Publish()
        {
            var view = new XboxPumpView { Scanned = true, Pads = _pads.Count, Slots = _slots.Length };
            var paths = new List<XboxPath>(_pads.Count + 1);
            foreach (var pad in _pads) paths.Add(XboxReport.WritesReport(pad.Path) ? pad.Path : XboxPath.None);
            if (_xinput != null) paths.Add(XboxPath.XInput);
            view.Path = XboxReport.Best(paths);
            Pad? shown = null;
            foreach (var pad in _pads)
            {
                if (pad.Path == view.Path && shown == null) shown = pad;
                if (pad.OpenError != 0 && view.OpenError == 0) view.OpenError = pad.OpenError;
            }
            if (shown == null && _pads.Count == 1) shown = _pads[0];
            if (shown != null)
            {
                view.Link = shown.Device.Link;
                view.Vendor = shown.Device.Vendor;
                view.Product = shown.Device.Product;
            }
            _view = view;
            Interlocked.Increment(ref _changes);
        }

        /// <summary>One line a second for the log while the motors are written: per controller, how the writes went.</summary>
        private void Second(long now, bool flush)
        {
            if (_secondStart < 0)
            {
                if (!AnyCounts()) return;
                _secondStart = now;
            }
            if (!flush && now - _secondStart < 1000) return;
            _secondStart = -1;
            if (!AnyCounts()) return;
            var b = new StringBuilder("motors");
            b.Append("  game in front ").Append(_gameInFront ? "yes" : "no");
            var zeros = 0;
            foreach (var pad in _pads)
            {
                if (!pad.Counts.Any) continue;
                zeros += pad.Counts.Zeros;
                b.Append("  |  controller ").Append(pad.Device.Number).Append(' ')
                    .Append(pad.Device.Vendor.ToString("X4", CultureInfo.InvariantCulture)).Append(':')
                    .Append(pad.Device.Product.ToString("X4", CultureInfo.InvariantCulture)).Append(' ')
                    .Append(LinkName(pad.Device.Link)).Append(", ").Append(PathName(pad.Path));
                if (pad.Writer != null) b.Append(" (").Append(pad.Writer.ShapeName).Append(')');
                pad.Counts.Describe(b, pad.Pacer.ResendMs);
                if (pad.Writer != null && pad.Writer.Leaked > 0) b.Append(", stuck writes left to the driver ").Append(pad.Writer.Leaked);
                pad.Counts.Reset();
            }
            var x = _xinput;
            if (x != null && x.Counts.Any)
            {
                zeros += x.Counts.Zeros;
                b.Append("  |  XInput slots ").Append(string.Join(",", x.Slots)).Append(_fold ? " (triggers folded)" : " (triggers left out)");
                x.Counts.Describe(b, x.Pacer.ResendMs);
                x.Counts.Reset();
            }
            if (zeros > 0 && _zeroReason.Length > 0) b.Append("  |  zeros sent for: ").Append(_zeroReason);
            _log.Note(b.ToString());
        }

        private bool AnyCounts()
        {
            foreach (var pad in _pads)
                if (pad.Counts.Any) return true;
            return _xinput != null && _xinput.Counts.Any;
        }

        /// <summary>Tells a closing app when the last post is written and everything is quiet.</summary>
        private void Settle()
        {
            if (!_wanted.IsOff) return;
            foreach (var pad in _pads)
                if (pad.Writer != null && !pad.Pacer.Idle) return;
            if (_xinput != null && !_xinput.Pacer.Idle) return;
            Interlocked.Exchange(ref _doneSeq, _takenSeq);
        }

        private long NextDue()
        {
            var due = long.MaxValue;
            foreach (var pad in _pads)
                if (pad.Writer != null && pad.Pacer.NextDue < due) due = pad.Pacer.NextDue;
            if (_xinput != null && _xinput.Pacer.NextDue < due) due = _xinput.Pacer.NextDue;
            return due;
        }

        /// <summary>Sleeps until the next write is due or something is posted; with nothing to send, until a post.</summary>
        private void Wait()
        {
            var due = NextDue();
            var now = Stopwatch.GetTimestamp() * _msPerTick;
            if (due == long.MaxValue)
            {
                Second((long)now, true);
                Coarse(false);
                var timeout = _rescanAt == long.MaxValue ? XboxNative.Infinite : (uint)Math.Max(1L, Math.Min(int.MaxValue, _rescanAt - (long)now));
                XboxNative.WaitForSingleObject(_waitHandles[0], timeout);
                return;
            }
            var ms = due - now;
            if (ms <= 0.02) return;
            if (_timer != IntPtr.Zero)
            {
                // Negative: relative, in 100 ns steps.
                var relative = -(long)Math.Ceiling(ms * 10000.0);
                if (XboxNative.SetWaitableTimer(_timer, ref relative, 0, IntPtr.Zero, IntPtr.Zero, false))
                {
                    XboxNative.WaitForMultipleObjects(2, _waitHandles, false, (uint)Math.Ceiling(ms) + 50);
                    return;
                }
            }
            Coarse(true);
            XboxNative.WaitForSingleObject(_waitHandles[0], (uint)Math.Max(1.0, Math.Ceiling(ms)));
        }

        /// <summary>Without a high-resolution timer: 1 ms system timers only while the motors run.</summary>
        private void Coarse(bool on)
        {
            if (_timer != IntPtr.Zero || on == _coarse) return;
            _coarse = on;
            if (on) XboxNative.timeBeginPeriod(1);
            else XboxNative.timeEndPeriod(1);
        }

        /// <summary>
        /// The end of the thread. The last zero is written here too: closing may come before the pacers
        /// wrote it (a busy pass, a write that timed out), and nothing may stay on after the app.
        /// </summary>
        private void Close()
        {
            foreach (var pad in _pads)
            {
                var writer = pad.Writer;
                if (writer == null) continue;
                if (!pad.Pacer.Idle || !pad.Pacer.Written.IsOff) writer.Write(XboxMotors.Off);
                writer.Dispose();
            }
            _pads.Clear();
            ZeroXInput();
            if (_xinput == null && _xinputMayRun)
                foreach (var slot in _slots) XboxXInput.Set(slot, XboxMotors.Off);
            _xinput = null;
            Coarse(false);
            if (_timer != IntPtr.Zero) XboxNative.CloseHandle(_timer);
            _timer = IntPtr.Zero;
        }

        /// <summary>
        /// Zero to the motors (waiting up to <see cref="CloseWaitMs"/> for it to be written), then the thread
        /// stops, writes one last zero where one may still be missing, and closes the devices. Only zeros are
        /// taken from here on.
        /// </summary>
        public void Dispose()
        {
            lock (_slotGate)
            {
                if (_disposed) return;
                _disposed = true;
            }
            var seq = Post(XboxMotors.Off, "app closing");
            var clock = Stopwatch.StartNew();
            while (Interlocked.Read(ref _doneSeq) < seq && clock.ElapsedMilliseconds < CloseWaitMs && _thread.IsAlive) Thread.Sleep(2);
            if (Interlocked.Read(ref _doneSeq) < seq) _log.Note("closing: the zero was not confirmed within " + CloseWaitMs + " ms; the motors thread sends one more as it stops");
            _stop = true;
            Wake();
            if (_thread.Join(CloseWaitMs)) _wake.Dispose();
        }

        public static string PathName(XboxPath path) => path switch
        {
            XboxPath.Report => "report",
            XboxPath.HidReport => "HID report",
            XboxPath.XInput => "XInput",
            _ => "none",
        };

        public static string LinkName(XboxLink link) => link switch
        {
            XboxLink.Bluetooth => "Bluetooth",
            XboxLink.Cable => "cable",
            XboxLink.Adapter => "adapter",
            XboxLink.CableOrAdapter => "cable or adapter",
            _ => "unknown link",
        };

        /// <summary>A second's writes to one controller (or to XInput), for the log.</summary>
        private sealed class Counts
        {
            private int _ok, _failed, _timeouts, _zeros, _lastError;
            private double _sumMs, _maxMs;

            public bool Any => _ok + _failed > 0;

            public int Zeros => _zeros;

            public void Add(int error, double ms, bool zero)
            {
                if (error == 0)
                {
                    _ok++;
                    if (zero) _zeros++;
                }
                else
                {
                    _failed++;
                    _lastError = error;
                    if (error == XboxReportWriter.TimedOut) _timeouts++;
                }
                _sumMs += ms;
                if (ms > _maxMs) _maxMs = ms;
            }

            public void Describe(StringBuilder b, int resendMs)
            {
                var n = _ok + _failed;
                b.Append(": ok ").Append(_ok).Append(", failed ").Append(_failed).Append(", timeouts ").Append(_timeouts)
                    .Append(", mean ").Append((n > 0 ? _sumMs / n : 0).ToString("0.000", CultureInfo.InvariantCulture)).Append(" ms")
                    .Append(", max ").Append(_maxMs.ToString("0.000", CultureInfo.InvariantCulture)).Append(" ms")
                    .Append(", every ").Append(resendMs).Append(" ms")
                    .Append(", zeros ").Append(_zeros);
                if (_lastError != 0) b.Append(", last error ").Append(_lastError);
            }

            public void Reset()
            {
                _ok = _failed = _timeouts = _zeros = _lastError = 0;
                _sumMs = _maxMs = 0;
            }
        }

        private sealed class Pad
        {
            public Pad(XboxPadDevice device, XboxPath first)
            {
                Device = device;
                First = first;
                Path = first;
                Pacer = new XboxPacer(XboxReport.ResendMs(device.Link));
            }

            public XboxPadDevice Device { get; }
            /// <summary>The way this controller starts on (the best it has).</summary>
            public XboxPath First { get; }
            /// <summary>Which controller this is across looks: its device path.</summary>
            public string Key => Device.ReportPath ?? Device.HidPath ?? "";
            public XboxPacer Pacer { get; }
            public Counts Counts { get; } = new Counts();
            public XboxPath Path { get; set; }
            public XboxReportWriter? Writer { get; set; }
            public int Failures { get; set; }
            /// <summary>When the run of failed writes began (ms).</summary>
            public long FailingSince { get; set; }
            public int OpenError { get; set; }
            public bool ShapeNoted { get; set; }
        }

        private sealed class XInputSide
        {
            public XInputSide(int[] slots)
            {
                Slots = slots;
                Pacer = new XboxPacer(XboxReport.ResendMs(XboxLink.Unknown));
            }

            public int[] Slots { get; }
            public XboxPacer Pacer { get; }
            public Counts Counts { get; } = new Counts();
            public int Failures { get; set; }
            public long FailingSince { get; set; }
        }
    }
}
