using System;
using System.Globalization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// Why the tablet refuses a datagram, in the order it checks them (ADR-0038 item 4). The names are the
    /// words of <c>app/android/protocol/vectors.txt</c>, lower-cased.
    /// </summary>
    public enum TabletReject
    {
        None,
        Length,
        Magic,
        Version,
        Level,
        Code,
    }

    /// <summary>The fields of one "FPVB" datagram (ADR-0038 item 4).</summary>
    public readonly struct TabletDatagram
    {
        public TabletDatagram(byte flags, ushort validMs, uint session, uint sequence, uint code, byte leftTrigger, byte rightTrigger, byte leftGrip, byte rightGrip)
        {
            Flags = flags;
            ValidMs = validMs;
            Session = session;
            Sequence = sequence;
            Code = code;
            LeftTrigger = leftTrigger;
            RightTrigger = rightTrigger;
            LeftGrip = leftGrip;
            RightGrip = rightGrip;
        }

        /// <summary>Bit 0 = "zero now"; the other bits are reserved (sent as 0, ignored by a version-1 reader).</summary>
        public byte Flags { get; }
        /// <summary>How long these levels hold, in ms.</summary>
        public ushort ValidMs { get; }
        /// <summary>Drawn at random each time the PC app opens.</summary>
        public uint Session { get; }
        /// <summary>Grows by one with each datagram of the session.</summary>
        public uint Sequence { get; }
        /// <summary>The 6 digits the tablet shows (0–999999).</summary>
        public uint Code { get; }
        public byte LeftTrigger { get; }
        public byte RightTrigger { get; }
        public byte LeftGrip { get; }
        public byte RightGrip { get; }

        public bool ZeroNow => (Flags & TabletLink.FlagZeroNow) != 0;

        /// <summary>"ok flags=F valid=V session=S seq=N levels=LT,RT,LG,RG", as the test vectors write it.</summary>
        public string Describe() => string.Format(CultureInfo.InvariantCulture, "ok flags={0} valid={1} session={2} seq={3} levels={4},{5},{6},{7}",
            Flags, ValidMs, Session, Sequence, LeftTrigger, RightTrigger, LeftGrip, RightGrip);
    }

    /// <summary>
    /// The datagram the PC sends to the tablet vibration app (ADR-0038 item 4): one UDP datagram of
    /// exactly 24 bytes, little-endian.
    /// <code>
    ///  0-3   "FPVB" in ASCII
    ///  4     version, 1
    ///  5     flags: bit 0 = "zero now"
    ///  6-7   valid for, ms (uint16)
    ///  8-11  session (uint32)
    ///  12-15 sequence (uint32)
    ///  16-19 pairing code (uint32, 0-999999)
    ///  20-23 levels 0-100: left trigger, right trigger, left grip, right grip
    /// </code>
    /// The tablet's reader (Java, app/android) and this one pass the same cases, in
    /// <c>app/android/protocol/vectors.txt</c>. The PC only builds datagrams; <see cref="Parse"/> is here
    /// so that the tests hold both sides to the same file.
    /// </summary>
    public static class TabletLink
    {
        public const int Length = 24;
        public const byte Version = 1;
        public const byte FlagZeroNow = 0x01;
        public const byte MaxLevel = 100;
        public const int MaxCode = 999999;
        /// <summary>The tablet's default port: outside 5200–5300, the range the game asks to keep free.</summary>
        public const int DefaultPort = 5310;

        private static readonly byte[] Magic = { (byte)'F', (byte)'P', (byte)'V', (byte)'B' };

        /// <summary>
        /// The 24 bytes of <paramref name="d"/>. With <paramref name="into"/> (exactly 24 bytes) it is filled
        /// and returned, so a send allocates nothing. A code above 999999 or a level above 100 is refused:
        /// the tablet would refuse the datagram.
        /// </summary>
        public static byte[] Build(TabletDatagram d, byte[]? into = null)
        {
            if (d.Code > MaxCode) throw new ArgumentOutOfRangeException(nameof(d), "The pairing code has 6 digits at most.");
            if (d.LeftTrigger > MaxLevel || d.RightTrigger > MaxLevel || d.LeftGrip > MaxLevel || d.RightGrip > MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(d), "A level goes from 0 to 100.");
            var b = into ?? new byte[Length];
            if (b.Length != Length) throw new ArgumentException("The buffer must be exactly 24 bytes.", nameof(into));
            Buffer.BlockCopy(Magic, 0, b, 0, Magic.Length);
            b[4] = Version;
            b[5] = d.Flags;
            b[6] = (byte)d.ValidMs;
            b[7] = (byte)(d.ValidMs >> 8);
            PutU32(b, 8, d.Session);
            PutU32(b, 12, d.Sequence);
            PutU32(b, 16, d.Code);
            b[20] = d.LeftTrigger;
            b[21] = d.RightTrigger;
            b[22] = d.LeftGrip;
            b[23] = d.RightGrip;
            return b;
        }

        /// <summary>
        /// Reads <paramref name="length"/> bytes as the tablet does: the length, the magic, the version, the
        /// levels and the code (it must be <paramref name="expectedCode"/>), in this order, refusing with the
        /// first that fails.
        /// </summary>
        public static TabletReject Parse(byte[]? data, int length, uint expectedCode, out TabletDatagram datagram)
        {
            datagram = default;
            if (data == null || length != Length || data.Length < Length) return TabletReject.Length;
            for (var i = 0; i < Magic.Length; i++)
                if (data[i] != Magic[i]) return TabletReject.Magic;
            if (data[4] != Version) return TabletReject.Version;
            for (var i = 20; i < 24; i++)
                if (data[i] > MaxLevel) return TabletReject.Level;
            var code = U32(data, 16);
            if (code != expectedCode) return TabletReject.Code;
            datagram = new TabletDatagram(data[5], (ushort)(data[6] | data[7] << 8), U32(data, 8), U32(data, 12), code, data[20], data[21], data[22], data[23]);
            return TabletReject.None;
        }

        /// <summary>A port the tablet may listen on: 1024–65535, outside 5200–5300 (the tablet app's own rule).</summary>
        public static bool UsablePort(int port) => port >= 1024 && port <= 65535 && (port < 5200 || port > 5300);

        /// <summary>
        /// The pairing code as typed: exactly 6 digits, with or without the tablet's space ("012 345" or
        /// "012345"); leading zeros count.
        /// </summary>
        public static bool TryCode(string? text, out int code)
        {
            code = -1;
            if (text == null) return false;
            var digits = 0;
            var value = 0;
            foreach (var c in text)
            {
                if (c == ' ') continue;
                if (c < '0' || c > '9' || ++digits > 6) return false;
                value = value * 10 + (c - '0');
            }
            if (digits != 6) return false;
            code = value;
            return true;
        }

        /// <summary>A code as the tablet shows it: "012 345".</summary>
        public static string CodeText(int code)
        {
            var digits = Math.Max(0, Math.Min(MaxCode, code)).ToString("000000", CultureInfo.InvariantCulture);
            return digits.Substring(0, 3) + " " + digits.Substring(3);
        }

        /// <summary>
        /// The tablet's IPv4 address as typed ("192.168.0.23"), written back without spaces or leading zeros.
        /// Only the dotted form with four numbers: no names (a name would need a lookup) and no address
        /// that cannot be one device (0.x.x.x, multicast, 240 and up).
        /// </summary>
        public static bool TryAddress(string? text, out string address)
        {
            address = "";
            if (text == null) return false;
            var parts = text.Trim().Split('.');
            if (parts.Length != 4) return false;
            var numbers = new int[4];
            for (var i = 0; i < 4; i++)
            {
                var p = parts[i];
                if (p.Length == 0 || p.Length > 3) return false;
                var n = 0;
                foreach (var c in p)
                {
                    if (c < '0' || c > '9') return false;
                    n = n * 10 + (c - '0');
                }
                if (n > 255) return false;
                numbers[i] = n;
            }
            if (numbers[0] == 0 || numbers[0] >= 224) return false;
            address = string.Join(".", Array.ConvertAll(numbers, n => n.ToString(CultureInfo.InvariantCulture)));
            return true;
        }

        private static uint U32(byte[] b, int at) => (uint)(b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24);

        private static void PutU32(byte[] b, int at, uint v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
            b[at + 2] = (byte)(v >> 16);
            b[at + 3] = (byte)(v >> 24);
        }
    }

    /// <summary>Why a datagram goes to the tablet.</summary>
    public enum TabletSendKind
    {
        /// <summary>Nothing on: zeros once a second, so the tablet shows "PC connected".</summary>
        Heartbeat,
        /// <summary>The levels changed.</summary>
        Levels,
        /// <summary>The same levels again, before the last ones stop being valid.</summary>
        KeepAlive,
        /// <summary>Everything went to zero (or the output stopped): zero now, without waiting.</summary>
        ZeroNow,
    }

    /// <summary>One datagram the pacer wants sent: why, and with which motors.</summary>
    public readonly struct TabletSend
    {
        public TabletSend(TabletSendKind kind, XboxMotors motors)
        {
            Kind = kind;
            Motors = kind == TabletSendKind.Levels || kind == TabletSendKind.KeepAlive ? motors : XboxMotors.Off;
        }

        public TabletSendKind Kind { get; }
        public XboxMotors Motors { get; }
        public byte Flags => Kind == TabletSendKind.ZeroNow ? TabletLink.FlagZeroNow : (byte)0;
        public ushort ValidMs => TabletPacer.ValidMs;
    }

    /// <summary>
    /// When the PC sends to the tablet (ADR-0038 item 4). Deterministic: the clock comes in. A change of
    /// the levels goes at once. While any motor is on, the same levels go again every
    /// <see cref="KeepAliveMs"/>, each valid for <see cref="ValidMs"/>, so two lost datagrams in a row still
    /// let the tablet stop the motors by itself. When everything goes to zero, "zero now" goes
    /// <see cref="ZeroRepeats"/> times, <see cref="ZeroGapMs"/> apart (UDP may lose one). With nothing on,
    /// zeros go once every <see cref="HeartbeatMs"/>, from the start, so the tablet shows "PC connected".
    /// <see cref="Finish"/> (turned off, closing) sends "zero now" three times and then nothing. Not
    /// thread-safe: the caller locks.
    /// </summary>
    public sealed class TabletPacer
    {
        public const ushort ValidMs = 250;
        public const int KeepAliveMs = 100;
        public const int HeartbeatMs = 1000;
        public const int ZeroRepeats = 3;
        /// <summary>The gap between the "zero now" datagrams (a suggestion: wide enough for a short burst of Wi-Fi loss, short enough to be over in 40 ms).</summary>
        public const int ZeroGapMs = 20;

        private readonly Func<long> _clock;
        private XboxMotors _wanted = XboxMotors.Off;
        private XboxMotors _sent = XboxMotors.Off;
        private int _zerosLeft;
        private long _zeroAt;
        // Far enough in the past that the first heartbeat is due at once, never so far that adding overflows.
        private long _lastSendAt = long.MinValue / 4;
        private bool _finishing;

        public TabletPacer(Func<long> clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>What the motors should do.</summary>
        public XboxMotors Wanted => _wanted;

        /// <summary>The motors of the last datagram (zeros after a "zero now" or a heartbeat).</summary>
        public XboxMotors Sent => _sent;

        /// <summary><see cref="Finish"/> was called: only the last "zero now" datagrams are left, if any.</summary>
        public bool Stopping => _finishing;

        /// <summary>Stopped and the last "zero now" went: nothing more will be sent.</summary>
        public bool Finished => _finishing && _zerosLeft == 0;

        /// <summary>
        /// What the motors should do from now on. True when a datagram became due at once (the sender
        /// thread should wake). The same again, or anything after <see cref="Finish"/>, changes nothing.
        /// </summary>
        public bool Want(XboxMotors m)
        {
            if (_finishing || m.Equals(_wanted)) return false;
            var wasOn = !_wanted.IsOff;
            _wanted = m;
            if (!m.IsOff)
            {
                // Newer levels replace a "zero now" not yet sent: they say more.
                _zerosLeft = 0;
                return !m.Equals(_sent);
            }
            if (!wasOn) return false;
            _zerosLeft = ZeroRepeats;
            _zeroAt = _clock();
            return true;
        }

        /// <summary>The output stops (turned off, the app closing): "zero now" three times, then nothing.</summary>
        public void Finish()
        {
            if (_finishing) return;
            _finishing = true;
            _wanted = XboxMotors.Off;
            _zerosLeft = ZeroRepeats;
            _zeroAt = _clock();
        }

        /// <summary>When <see cref="Next"/> has something to send (<see cref="long.MaxValue"/> = never again).</summary>
        public long NextDue
        {
            get
            {
                if (_zerosLeft > 0) return _zeroAt;
                if (_finishing) return long.MaxValue;
                if (!_wanted.IsOff) return _wanted.Equals(_sent) ? _lastSendAt + KeepAliveMs : long.MinValue;
                return _lastSendAt + HeartbeatMs;
            }
        }

        /// <summary>The datagram to send now, if one is due.</summary>
        public bool Next(out TabletSend send)
        {
            var now = _clock();
            if (now < NextDue)
            {
                send = default;
                return false;
            }
            if (_zerosLeft > 0)
            {
                _zerosLeft--;
                _zeroAt = now + ZeroGapMs;
                send = new TabletSend(TabletSendKind.ZeroNow, XboxMotors.Off);
            }
            else if (!_wanted.IsOff)
                send = new TabletSend(_wanted.Equals(_sent) ? TabletSendKind.KeepAlive : TabletSendKind.Levels, _wanted);
            else
                send = new TabletSend(TabletSendKind.Heartbeat, XboxMotors.Off);
            _sent = send.Motors;
            _lastSendAt = now;
            return true;
        }
    }

    /// <summary>
    /// The tablet output's logic (ADR-0038): the four motors from each Data Out packet (the same
    /// <see cref="LiveXbox"/> rules and settings as a controller on the PC), the pacer, the session and the
    /// sequence, the test pulse and the safety stops, ready as the bytes to send. The app only sends them.
    /// Deterministic: the clock comes in. Not thread-safe: the caller locks.
    /// </summary>
    /// <remarks>
    /// Like the PC path (ADR-0034 item 3): the motors stop in the menus and pauses (<see cref="LiveXbox"/>
    /// gives zeros without a car), after <see cref="StaleMs"/> without a packet, when the output is turned
    /// off and when the app closes (<see cref="Finish"/>).
    /// </remarks>
    public sealed class TabletFeed
    {
        /// <summary>No packet for this long: the game was closed or stopped sending.</summary>
        public const long StaleMs = 2000;
        /// <summary>The test pulse: the four motors at half strength for half a second (ADR-0038's test button, as on the tablet).</summary>
        public const long TestMs = 500;
        public static readonly XboxMotors TestMotors = new XboxMotors(0.5f, 0.5f, 0.5f, 0.5f);
        /// <summary>An effect's or a motor's test reads its levels this often, as the tests of a controller on the PC do.</summary>
        public const long TestStepMs = 10;

        private const long NoTime = long.MinValue;

        private readonly Func<long> _clock;
        private readonly LiveXbox _live = new LiveXbox();
        private TabletPacer? _pacer;
        private XboxMotors _fromCar = XboxMotors.Off;
        private long _lastPacket = NoTime;
        private long _testUntil = NoTime;
        /// <summary>The levels of the test playing, by the time into it; null for the link's pulse, which stays the same.</summary>
        private Func<long, XboxMotors>? _test;
        private long _testFrom, _testStepAt;
        private uint _sequence;

        /// <param name="session">Drawn at random once per app run: datagrams of a new session replace the old ones on the tablet.</param>
        public TabletFeed(uint session, Func<long> clock)
        {
            Session = session;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public uint Session { get; }

        /// <summary>The sequence of the last datagram (0 before the first). It goes on across a stop and a start: the session is the same.</summary>
        public uint Sequence => _sequence;

        /// <summary>Started and not yet done with the last "zero now".</summary>
        public bool Running => _pacer != null && !_pacer.Finished;

        public bool Testing => _testUntil != NoTime;

        /// <summary>The motors of the last datagram sent.</summary>
        public XboxMotors Sent { get; private set; } = XboxMotors.Off;

        /// <summary>
        /// Starts sending (heartbeat at once). Nothing changes while already running; a start while the
        /// last "zero now" of a stop is still going takes over at once (its heartbeat is zeros too).
        /// </summary>
        public void Start()
        {
            if (_pacer != null && !_pacer.Stopping) return;
            _pacer = new TabletPacer(_clock);
            _fromCar = XboxMotors.Off;
            _lastPacket = NoTime;
            _testUntil = NoTime;
        }

        /// <summary>Stops: "zero now" three times, then nothing (a test playing ends too).</summary>
        public void Finish()
        {
            _testUntil = NoTime;
            _pacer?.Finish();
        }

        /// <summary>
        /// One packet of the Data Out. True when a datagram became due at once (wake the sender). The levels
        /// of a test playing wait for its end.
        /// </summary>
        public bool OnPacket(Packet p, XboxFeel feel, bool shiftNow)
        {
            if (!Running) return false;
            var now = _clock();
            _lastPacket = now;
            // The page's master switch stops the tablet too (ADR-0043); the heartbeat goes on, so it still shows the PC connected.
            _fromCar = feel.live ? _live.Update(p, feel, now, shiftNow) : XboxMotors.Off;
            return !Testing && _pacer!.Want(_fromCar);
        }

        /// <summary>The test pulse. False when the output is not running or is stopping.</summary>
        public bool Test()
        {
            if (!Running || _pacer!.Stopping) return false;
            _test = null;
            _testUntil = _clock() + TestMs;
            _pacer!.Want(TestMotors);
            return true;
        }

        /// <summary>
        /// Plays an effect or a motor on the tablet's controller for <paramref name="lengthMs"/>, its levels read every
        /// <see cref="TestStepMs"/> (ADR-0043). Another test playing gives way. False when the output is not running or is stopping.
        /// </summary>
        public bool Play(Func<long, XboxMotors> at, long lengthMs)
        {
            if (!Running || _pacer!.Stopping) return false;
            _test = at ?? throw new ArgumentNullException(nameof(at));
            _testFrom = _clock();
            _testStepAt = _testFrom + TestStepMs;
            _testUntil = _testFrom + lengthMs;
            _pacer!.Want(at(0));
            return true;
        }

        /// <summary>When <see cref="Next"/> may have something to do (<see cref="long.MaxValue"/> = only after a packet, a start or a test).</summary>
        public long NextDue
        {
            get
            {
                if (!Running) return long.MaxValue;
                var due = _pacer!.NextDue;
                if (Testing) due = Math.Min(due, _test == null ? _testUntil : Math.Min(_testUntil, _testStepAt));
                else if (_lastPacket != NoTime) due = Math.Min(due, _lastPacket + StaleMs);
                return due;
            }
        }

        /// <summary>
        /// The datagram due now, if any, written into <paramref name="into"/> (24 bytes) with the next
        /// sequence and <paramref name="code"/> (0–999999).
        /// </summary>
        public bool Next(int code, byte[] into, out TabletSend send)
        {
            send = default;
            if (!Running) return false;
            if (code < 0 || code > TabletLink.MaxCode) throw new ArgumentOutOfRangeException(nameof(code));
            var now = _clock();
            var pacer = _pacer!;
            if (Testing && now >= _testUntil)
            {
                _testUntil = NoTime;
                _test = null;
                pacer.Want(Fresh(now) ? _fromCar : XboxMotors.Off);
            }
            else if (Testing && _test != null && now >= _testStepAt)
            {
                _testStepAt = now + TestStepMs;
                pacer.Want(_test(now - _testFrom));
            }
            if (!Testing && _lastPacket != NoTime && !Fresh(now))
            {
                // The telemetry stopped: the motors stop (the tablet would stop them after 250 ms, but the
                // keep-alive would go on).
                _lastPacket = NoTime;
                _fromCar = XboxMotors.Off;
                pacer.Want(XboxMotors.Off);
            }
            if (!pacer.Next(out send)) return false;
            unchecked
            {
                _sequence++;
            }
            var m = send.Motors;
            TabletLink.Build(new TabletDatagram(send.Flags, send.ValidMs, Session, _sequence, (uint)code,
                XboxReport.Level(m.LeftTrigger), XboxReport.Level(m.RightTrigger), XboxReport.Level(m.LeftMotor), XboxReport.Level(m.RightMotor)), into);
            Sent = m;
            return true;
        }

        private bool Fresh(long now) => _lastPacket != NoTime && now - _lastPacket < StaleMs;
    }
}
