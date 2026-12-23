using System.Globalization;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The tablet output (ADR-0038): the "FPVB" datagram, held to the tablet's own test vectors, its pace and the feed.</summary>
public class TabletLinkTests
{
    // --- The datagram, against app/android/protocol/vectors.txt (the same file the Java tests read) ---

    private sealed record Vector(string Name, uint Code, byte[] Bytes, string Expected);

    private static string? FindVectors()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "android", "protocol", "vectors.txt");
            if (File.Exists(file)) return file;
        }
        return null;
    }

    private static string VectorsFile() => FindVectors() ?? throw new FileNotFoundException("app/android/protocol/vectors.txt");

    /// <summary>
    /// A test on the tablet's vectors, skipped (not passed) where app/android is not in the checkout: the Windows
    /// app's releases leave the tablet app out (0.1.1-beta.5), and the PC's other tests still run there.
    /// </summary>
    public sealed class VectorsFactAttribute : FactAttribute
    {
        public VectorsFactAttribute()
        {
            if (FindVectors() == null) Skip = "app/android/protocol/vectors.txt is not in this checkout";
        }
    }

    private static List<Vector> Vectors()
    {
        var list = new List<Vector>();
        foreach (var raw in File.ReadAllLines(VectorsFile()))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
            var cols = line.Split('|');
            Assert.Equal(4, cols.Length);
            var hex = cols[2].Replace(" ", "").Trim();
            Assert.True(hex.Length % 2 == 0, cols[0]);
            var bytes = new byte[hex.Length / 2];
            for (var i = 0; i < bytes.Length; i++) bytes[i] = byte.Parse(hex.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            list.Add(new Vector(cols[0].Trim(), uint.Parse(cols[1].Trim(), CultureInfo.InvariantCulture), bytes, cols[3].Trim()));
        }
        return list;
    }

    private static string Describe(TabletReject reject, TabletDatagram d) =>
        reject == TabletReject.None ? d.Describe() : "reject " + reject.ToString().ToLowerInvariant();

    [VectorsFact]
    public void Every_vector_reads_as_the_tablet_reads_it()
    {
        var vectors = Vectors();
        // The file has accepted cases and a refusal of every kind, in the tablet's order.
        Assert.True(vectors.Count >= 20);
        foreach (var reject in new[] { "length", "magic", "version", "level", "code" })
            Assert.Contains(vectors, v => v.Expected == "reject " + reject);
        foreach (var v in vectors)
        {
            var reject = TabletLink.Parse(v.Bytes, v.Bytes.Length, v.Code, out var d);
            Assert.True(v.Expected == Describe(reject, d), v.Name + ": " + Describe(reject, d));
        }
    }

    [VectorsFact]
    public void Every_accepted_vector_is_what_the_PC_builds()
    {
        var accepted = Vectors().Where(v => v.Expected.StartsWith("ok", StringComparison.Ordinal)).ToList();
        Assert.True(accepted.Count >= 5);
        foreach (var v in accepted)
        {
            Assert.Equal(TabletReject.None, TabletLink.Parse(v.Bytes, v.Bytes.Length, v.Code, out var d));
            Assert.Equal(v.Code, d.Code);
            Assert.Equal(v.Bytes, TabletLink.Build(d));
            // Into a buffer of its own too, with nothing left from before.
            var into = Enumerable.Repeat((byte)0xEE, TabletLink.Length).ToArray();
            Assert.Same(into, TabletLink.Build(d, into));
            Assert.Equal(v.Bytes, into);
        }
    }

    [Fact]
    public void The_builder_refuses_what_the_tablet_would_refuse()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TabletLink.Build(new TabletDatagram(0, 250, 1, 1, 1000000, 0, 0, 0, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => TabletLink.Build(new TabletDatagram(0, 250, 1, 1, 1, 0, 0, 0, 101)));
        Assert.Throws<ArgumentException>(() => TabletLink.Build(new TabletDatagram(0, 250, 1, 1, 1, 0, 0, 0, 0), new byte[25]));
        // No bytes at all is a wrong length; a bigger buffer counts only the datagram's own length.
        Assert.Equal(TabletReject.Length, TabletLink.Parse(null, 24, 1, out _));
        Assert.Equal(TabletReject.Length, TabletLink.Parse(new byte[10], 24, 1, out _));
        Assert.Equal(TabletReject.Magic, TabletLink.Parse(new byte[30], 24, 1, out _));
    }

    [Fact]
    public void The_fields_take_the_tablet_s_forms()
    {
        Assert.True(TabletLink.TryCode("012 345", out var code));
        Assert.Equal(12345, code);
        Assert.True(TabletLink.TryCode(" 999999 ", out code));
        Assert.Equal(999999, code);
        Assert.True(TabletLink.TryCode("000000", out code));
        Assert.Equal(0, code);
        foreach (var bad in new[] { null, "", "12345", "1234567", "12a456", "123-456", "１２３４５６" })
            Assert.False(TabletLink.TryCode(bad, out _), bad);
        Assert.Equal("012 345", TabletLink.CodeText(12345));
        Assert.Equal("000 000", TabletLink.CodeText(0));

        Assert.True(TabletLink.TryAddress(" 192.168.000.023 ", out var address));
        Assert.Equal("192.168.0.23", address);
        Assert.True(TabletLink.TryAddress("10.0.0.5", out address));
        Assert.True(TabletLink.TryAddress("127.0.0.1", out _));
        foreach (var bad in new[] { null, "", "192.168.0", "192.168.0.256", "0.1.2.3", "224.0.0.1", "255.255.255.255", "tablet.local", "192.168.0.23:5310", "1.2.3.-4", "1..2.3" })
            Assert.False(TabletLink.TryAddress(bad, out _), bad);

        Assert.True(TabletLink.UsablePort(TabletLink.DefaultPort));
        Assert.True(TabletLink.UsablePort(1024));
        Assert.True(TabletLink.UsablePort(65535));
        foreach (var bad in new[] { 0, 80, 1023, 5200, 5300, 5250, 65536 })
            Assert.False(TabletLink.UsablePort(bad), bad.ToString(CultureInfo.InvariantCulture));
    }

    // --- The pace (ADR-0038 item 4) ---

    private sealed class FakeClock
    {
        public long Now = 10_000;
        public long Read() => Now;
    }

    private static readonly XboxMotors Some = new XboxMotors(0.4f, 0.2f, 0.6f, 0f);
    private static readonly XboxMotors Other = new XboxMotors(0.4f, 0.2f, 0.8f, 0f);

    private static TabletSend Take(TabletPacer pacer)
    {
        Assert.True(pacer.Next(out var send));
        return send;
    }

    [Fact]
    public void Idle_sends_zeros_at_once_then_once_a_second()
    {
        var clock = new FakeClock();
        var pacer = new TabletPacer(clock.Read);
        var first = Take(pacer);
        Assert.Equal(TabletSendKind.Heartbeat, first.Kind);
        Assert.True(first.Motors.IsOff);
        Assert.Equal(0, first.Flags);
        Assert.Equal(250, first.ValidMs);
        Assert.False(pacer.Next(out _));
        Assert.Equal(clock.Now + TabletPacer.HeartbeatMs, pacer.NextDue);
        clock.Now += 999;
        Assert.False(pacer.Next(out _));
        clock.Now += 1;
        Assert.Equal(TabletSendKind.Heartbeat, Take(pacer).Kind);
        // Zeros again change nothing.
        Assert.False(pacer.Want(XboxMotors.Off));
    }

    [Fact]
    public void A_change_goes_at_once_and_the_same_levels_again_every_100_ms()
    {
        var clock = new FakeClock();
        var pacer = new TabletPacer(clock.Read);
        Take(pacer);
        clock.Now += 5;
        Assert.True(pacer.Want(Some));
        var levels = Take(pacer);
        Assert.Equal(TabletSendKind.Levels, levels.Kind);
        Assert.Equal(Some, levels.Motors);
        Assert.Equal(0, levels.Flags);
        Assert.Equal(TabletPacer.ValidMs, levels.ValidMs);
        // The same again: no datagram until the keep-alive.
        Assert.False(pacer.Want(Some));
        clock.Now += TabletPacer.KeepAliveMs - 1;
        Assert.False(pacer.Next(out _));
        clock.Now += 1;
        var again = Take(pacer);
        Assert.Equal(TabletSendKind.KeepAlive, again.Kind);
        Assert.Equal(Some, again.Motors);
        // Every change goes at once, however close to the last.
        clock.Now += 1;
        Assert.True(pacer.Want(Other));
        Assert.Equal(TabletSendKind.Levels, Take(pacer).Kind);
        // Back to what was sent before the next datagram: nothing to send.
        Assert.True(pacer.Want(Some));
        Assert.False(pacer.Want(Other));
        Assert.False(pacer.Next(out _));
        Assert.Equal(clock.Now + TabletPacer.KeepAliveMs, pacer.NextDue);
    }

    [Fact]
    public void Going_to_zero_sends_zero_now_three_times_then_the_heartbeat()
    {
        var clock = new FakeClock();
        var pacer = new TabletPacer(clock.Read);
        Take(pacer);
        pacer.Want(Some);
        Take(pacer);
        clock.Now += 30;
        Assert.True(pacer.Want(XboxMotors.Off));
        var times = new List<long>();
        for (var i = 0; i < TabletPacer.ZeroRepeats; i++)
        {
            clock.Now = Math.Max(clock.Now, pacer.NextDue);
            var zero = Take(pacer);
            Assert.Equal(TabletSendKind.ZeroNow, zero.Kind);
            Assert.Equal(TabletLink.FlagZeroNow, zero.Flags);
            Assert.True(zero.Motors.IsOff);
            times.Add(clock.Now);
        }
        Assert.Equal(new long[] { 10_030, 10_050, 10_070 }, times);
        // Then nothing until the heartbeat, a second after the last.
        Assert.Equal(clock.Now + TabletPacer.HeartbeatMs, pacer.NextDue);
        Assert.False(pacer.Next(out _));
    }

    [Fact]
    public void New_levels_cut_the_zeros_short()
    {
        var clock = new FakeClock();
        var pacer = new TabletPacer(clock.Read);
        Take(pacer);
        pacer.Want(Some);
        Take(pacer);
        pacer.Want(XboxMotors.Off);
        Assert.Equal(TabletSendKind.ZeroNow, Take(pacer).Kind);
        clock.Now += 5;
        Assert.True(pacer.Want(Some));
        var back = Take(pacer);
        Assert.Equal(TabletSendKind.Levels, back.Kind);
        Assert.Equal(Some, back.Motors);
        Assert.Equal(clock.Now + TabletPacer.KeepAliveMs, pacer.NextDue);
    }

    [Fact]
    public void Finishing_sends_zero_now_three_times_and_then_nothing()
    {
        var clock = new FakeClock();
        var pacer = new TabletPacer(clock.Read);
        Take(pacer);
        pacer.Want(Some);
        Take(pacer);
        pacer.Finish();
        Assert.True(pacer.Stopping);
        // Nothing wanted after the stop counts.
        Assert.False(pacer.Want(Other));
        for (var i = 0; i < TabletPacer.ZeroRepeats; i++)
        {
            Assert.False(pacer.Finished);
            clock.Now = Math.Max(clock.Now, pacer.NextDue);
            Assert.Equal(TabletSendKind.ZeroNow, Take(pacer).Kind);
        }
        Assert.True(pacer.Finished);
        Assert.Equal(long.MaxValue, pacer.NextDue);
        clock.Now += 60_000;
        Assert.False(pacer.Next(out _));

        // Turned off with nothing on: the zeros still go, so the tablet knows.
        var idle = new TabletPacer(clock.Read);
        Take(idle);
        idle.Finish();
        Assert.Equal(TabletSendKind.ZeroNow, Take(idle).Kind);
    }

    // --- The feed: the motors from the packets, the safety stops, the test and the bytes ---

    private static Packet Driving(float throttle = 1f) => new Packet
    {
        IsRaceOn = true,
        CarOrdinal = 3921,
        DrivetrainType = 1,
        NumCylinders = 6,
        Speed = 30f,
        Accel = (int)Math.Round(throttle * 255f),
        Gear = 3,
        EngineMaxRpm = 8000,
        CurrentEngineRpm = 6000,
        AccelerationY = 9.8f,
    };

    /// <summary>The engine's rumble on the right grip only: a level that stays on while the throttle is down.</summary>
    private static XboxFeel EngineOnly()
    {
        var feel = new XboxFeel { live = true };
        foreach (var effect in Enum.GetValues<XboxEffect>()) feel[effect].on = false;
        feel.engine!.on = true;
        feel.engine.strength = 1f;
        return feel;
    }

    private static (TabletDatagram datagram, TabletSendKind kind)? Step(TabletFeed feed, int code = 123456)
    {
        var bytes = new byte[TabletLink.Length];
        if (!feed.Next(code, bytes, out var send)) return null;
        Assert.Equal(TabletReject.None, TabletLink.Parse(bytes, bytes.Length, (uint)code, out var d));
        return (d, send.Kind);
    }

    [Fact]
    public void The_feed_sends_the_effects_as_the_tablet_reads_them()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(0xDEADBEEF, clock.Read);
        // Not started: nothing, whatever comes.
        Assert.False(feed.OnPacket(Driving(), EngineOnly(), false));
        Assert.Null(Step(feed));
        Assert.Equal(long.MaxValue, feed.NextDue);

        feed.Start();
        var hello = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.Heartbeat, hello.kind);
        Assert.Equal(0xDEADBEEFu, hello.datagram.Session);
        Assert.Equal(1u, hello.datagram.Sequence);
        Assert.Equal(123456u, hello.datagram.Code);

        clock.Now += 16;
        Assert.True(feed.OnPacket(Driving(), EngineOnly(), false));
        var rumble = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.Levels, rumble.kind);
        Assert.Equal(2u, rumble.datagram.Sequence);
        Assert.Equal(250, rumble.datagram.ValidMs);
        // The engine on the right grip (LiveXbox's right motor), nothing else.
        Assert.True(rumble.datagram.RightGrip > 0);
        Assert.Equal(0, rumble.datagram.LeftGrip);
        Assert.Equal(0, rumble.datagram.LeftTrigger);
        Assert.Equal(0, rumble.datagram.RightTrigger);

        // The menus and pauses: no car, so zero now.
        clock.Now += 16;
        Assert.True(feed.OnPacket(new Packet { IsRaceOn = false }, EngineOnly(), false));
        var stop = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.ZeroNow, stop.kind);
        Assert.True(stop.datagram.ZeroNow);
        Assert.Equal(3u, stop.datagram.Sequence);
    }

    [Fact]
    public void Two_seconds_without_telemetry_stop_the_motors()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(7, clock.Read);
        feed.Start();
        Step(feed);
        feed.OnPacket(Driving(), EngineOnly(), false);
        Assert.Equal(TabletSendKind.Levels, Step(feed)!.Value.kind);
        var keepAlives = 0;
        // The game freezes: the keep-alive goes on for 2 s, then zero now.
        while (true)
        {
            clock.Now = Math.Max(clock.Now, feed.NextDue);
            var step = Step(feed);
            if (step == null) continue;
            if (step.Value.kind == TabletSendKind.ZeroNow) break;
            Assert.Equal(TabletSendKind.KeepAlive, step.Value.kind);
            keepAlives++;
        }
        Assert.Equal(10_000 + TabletFeed.StaleMs, clock.Now);
        Assert.Equal(19, keepAlives);
        Assert.True(feed.Sent.IsOff);
    }

    [Fact]
    public void The_test_pulse_holds_the_car_s_levels_back_for_half_a_second()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(7, clock.Read);
        Assert.False(feed.Test());
        feed.Start();
        Step(feed);
        Assert.True(feed.Test());
        var test = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.Levels, test.kind);
        Assert.Equal(new byte[] { 50, 50, 50, 50 }, new[] { test.datagram.LeftTrigger, test.datagram.RightTrigger, test.datagram.LeftGrip, test.datagram.RightGrip });
        // Packets during the test do not reach the tablet.
        clock.Now += 50;
        Assert.False(feed.OnPacket(Driving(), EngineOnly(), false));
        Assert.True(feed.Testing);
        clock.Now = Math.Max(clock.Now, feed.NextDue);
        Assert.Equal(TabletSendKind.KeepAlive, Step(feed)!.Value.kind);
        // At its end, the car's newest levels.
        clock.Now = 10_000 + TabletFeed.TestMs;
        var after = Step(feed)!.Value;
        Assert.False(feed.Testing);
        Assert.Equal(TabletSendKind.Levels, after.kind);
        Assert.Equal(0, after.datagram.LeftTrigger);
        Assert.True(after.datagram.RightGrip > 0);

        // Without telemetry, the test ends in zeros.
        var quiet = new TabletFeed(8, clock.Read);
        quiet.Start();
        Step(quiet);
        quiet.Test();
        Step(quiet);
        clock.Now += TabletFeed.TestMs;
        Assert.Equal(TabletSendKind.ZeroNow, Step(quiet)!.Value.kind);
    }

    [Fact]
    public void Off_and_on_again_keeps_the_session_and_the_sequence()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(42, clock.Read);
        feed.Start();
        Step(feed);
        feed.Finish();
        var last = 0u;
        while (feed.Running)
        {
            clock.Now = Math.Max(clock.Now, feed.NextDue);
            var step = Step(feed);
            if (step == null) continue;
            Assert.Equal(TabletSendKind.ZeroNow, step.Value.kind);
            last = step.Value.datagram.Sequence;
        }
        Assert.Equal(4u, last);
        Assert.False(feed.Test());
        feed.Start();
        var again = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.Heartbeat, again.kind);
        Assert.Equal(42u, again.datagram.Session);
        // The tablet drops a sequence that is not newer: it goes on.
        Assert.Equal(5u, again.datagram.Sequence);

        // Turned on again while the last zeros are still going: it takes over at once.
        feed.Finish();
        Assert.True(feed.Running);
        Assert.False(feed.Test());
        feed.Start();
        clock.Now += 1;
        Assert.Equal(TabletSendKind.Heartbeat, Step(feed)!.Value.kind);
        Assert.True(feed.Running);
    }

    [Fact]
    public void The_master_switch_stops_the_tablet_and_the_link_stays()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(9, clock.Read);
        feed.Start();
        Step(feed);
        var feel = EngineOnly();
        clock.Now += 16;
        feed.OnPacket(Driving(), feel, false);
        Assert.True(Step(feed)!.Value.datagram.RightGrip > 0);

        feel.live = false;
        clock.Now += 16;
        Assert.True(feed.OnPacket(Driving(), feel, false));
        Assert.Equal(TabletSendKind.ZeroNow, Step(feed)!.Value.kind);
        // The heartbeat goes on, so the tablet still says the PC is connected.
        for (var i = 0; i < 200; i++)
        {
            clock.Now += 16;
            feed.OnPacket(Driving(), feel, false);
            var sent = Step(feed);
            if (sent != null) Assert.Equal(0, sent.Value.datagram.RightGrip);
        }
        Assert.True(feed.Running);

        feel.live = true;
        clock.Now += 16;
        feed.OnPacket(Driving(), feel, false);
        Assert.True(Step(feed)!.Value.datagram.RightGrip > 0);
    }

    [Fact]
    public void An_effect_is_tried_on_the_tablet_with_the_master_switch_off()
    {
        var clock = new FakeClock();
        var feed = new TabletFeed(9, clock.Read);
        var feel = new XboxFeel();
        Assert.False(feel.live);
        Func<long, XboxMotors> spin = t => LiveXbox.Sample(XboxEffect.Oversteer, feel, 0f, t);
        Assert.False(feed.Play(spin, 2000));
        feed.Start();
        Step(feed);

        Assert.True(feed.Play(spin, 2000));
        Assert.True(feed.Testing);
        var first = Step(feed)!.Value;
        Assert.Equal(TabletSendKind.Levels, first.kind);
        Assert.True(first.datagram.LeftGrip > 0);
        Assert.Equal(0, first.datagram.RightGrip);
        // The taps come and go as the effect plays: more than one level, silences between, then it ends by itself.
        var levels = new HashSet<byte>();
        for (var i = 0; i < 1000 && feed.Testing; i++)
        {
            clock.Now = Math.Max(clock.Now + 1, Math.Min(feed.NextDue, clock.Now + 10));
            var sent = Step(feed);
            if (sent != null) levels.Add(sent.Value.datagram.LeftGrip);
        }
        Assert.False(feed.Testing);
        Assert.Contains((byte)0, levels);
        Assert.True(levels.Count > 2);
        Assert.Equal(0, feed.Sent.LeftMotor);
    }
}
