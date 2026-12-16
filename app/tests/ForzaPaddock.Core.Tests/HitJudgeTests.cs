using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.Core.Tests;

/// <summary>Wall and car hits estimated from the Data Out (the owner, 2026-12-15), and the lap flag they give.</summary>
public class HitJudgeTests
{
    private const float G = 9.81f;
    private const uint Step = 16;

    /// <summary>A packet with the car: speed in km/h, accelerations in g (x sideways, z lengthways, y vertical).</summary>
    private static Packet Car(uint ms, float kmh, float gx = 0f, float gz = 0f, float gy = 0f, float travel = 0.4f) => new Packet
    {
        IsRaceOn = true,
        CarOrdinal = 412,
        CarClass = 4,
        TimestampMs = ms,
        Speed = kmh / 3.6f,
        AccelerationX = gx * G,
        AccelerationY = gy * G,
        AccelerationZ = gz * G,
        SuspensionTravel = new WheelSet(travel, travel, travel, travel),
    };

    /// <summary>
    /// A second of steady cornering at <paramref name="kmh"/>, a blow (the sideways g of each packet in
    /// <paramref name="blow"/>) that takes <paramref name="loss"/> km/h over six packets, and a second more.
    /// </summary>
    private static List<Packet> Blow(float[] blow, float loss, float kmh = 150f, float gy = 0f, float travelBefore = 0.4f)
    {
        var list = new List<Packet>();
        uint ms = 5000;
        for (var i = 0; i < 60; i++, ms += Step) list.Add(Car(ms, kmh, gx: 1f, travel: i >= 48 ? travelBefore : 0.4f));
        for (var i = 0; i < 70; i++, ms += Step)
        {
            var g = i < blow.Length ? blow[i] : 1f;
            var speed = kmh - loss * Math.Min(1f, i / 6f);
            list.Add(Car(ms, speed, gx: g, gy: i < blow.Length ? gy : 0f));
        }
        return list;
    }

    private static List<HitSize> Hits(HitJudge judge, IEnumerable<Packet> packets) =>
        packets.Select(judge.Update).Where(s => s != HitSize.None).ToList();

    [Fact]
    public void A_wall_crash_is_a_strong_hit_weighed_once()
    {
        var judge = new HitJudge();
        var hits = Hits(judge, Blow(new[] { 6f, 12f, 8f, 3f }, loss: 25f));
        Assert.Equal(new[] { HitSize.Strong }, hits);
        var report = judge.Last!.Value;
        Assert.Equal(12f, report.PeakG, 2);
        Assert.Equal(150f, report.SpeedBefore, 2);
        Assert.Equal(125f, report.SpeedAfter, 2);
        Assert.Equal(25f, report.Loss, 2);
    }

    [Fact]
    public void Smaller_blows_are_medium_and_light()
    {
        Assert.Equal(new[] { HitSize.Medium }, Hits(new HitJudge(), Blow(new[] { 4f, 7f, 3f }, loss: 8f)));
        Assert.Equal(new[] { HitSize.Light }, Hits(new HitJudge(), Blow(new[] { 3.5f, 5f, 2f }, loss: 4f)));
        // A medium blow that costs a lot of speed is strong.
        Assert.Equal(new[] { HitSize.Strong }, Hits(new HitJudge(), Blow(new[] { 4f, 7f, 3f }, loss: 35f)));
    }

    [Fact]
    public void Hard_braking_builds_up_and_is_no_hit()
    {
        var judge = new HitJudge();
        var list = new List<Packet>();
        uint ms = 1000;
        var speed = 200f;
        for (var i = 0; i < 120; i++, ms += Step)
        {
            // Up to 3.8 g over eight packets, held for a second and a half: 40+ km/h lost, never a blow.
            var g = Math.Min(3.8f, i * 0.475f);
            speed -= g * G * 3.6f * Step / 1000f;
            list.Add(Car(ms, Math.Max(0f, speed), gz: -g));
        }
        Assert.Empty(Hits(judge, list));
        Assert.Null(judge.Last);
    }

    [Fact]
    public void A_spike_that_costs_no_speed_is_no_hit()
    {
        var judge = new HitJudge();
        Assert.Empty(Hits(judge, Blow(new[] { 15f }, loss: 0f)));
        // It was weighed, and found to cost nothing.
        Assert.Equal(HitSize.None, judge.Last!.Value.Size);
        Assert.Equal(15f, judge.Last!.Value.PeakG, 2);
    }

    [Fact]
    public void Kerbs_landings_and_a_car_at_a_stand_are_no_hits()
    {
        // Mostly vertical: a kerb or the bump stops.
        Assert.Empty(Hits(new HitJudge(), Blow(new[] { 4f, 7f, 3f }, loss: 12f, gy: 15f)));
        // The four wheels hung in the air just before: a landing.
        Assert.Empty(Hits(new HitJudge(), Blow(new[] { 9f, 12f, 4f }, loss: 15f, travelBefore: 0f)));
        // Below 20 km/h (a car put back on the road).
        Assert.Empty(Hits(new HitJudge(), Blow(new[] { 9f, 14f, 4f }, loss: 8f, kmh: 12f)));
    }

    [Fact]
    public void A_gap_or_the_menus_drop_an_open_blow()
    {
        var crash = Blow(new[] { 6f, 12f, 5f, 3f }, loss: 25f);
        var open = crash.FindIndex(p => p.AccelerationX >= 6f * G);

        // Packets lost for 0.4 s right after the blow opened: nothing to weigh it with. (What comes after the gap is
        // under OutrightG, so it opens nothing either; a bigger one would: see the next test.)
        var gap = crash.Take(open + 2).ToList();
        foreach (var p in crash.Skip(open + 2))
        {
            p.TimestampMs += 400;
            gap.Add(p);
        }
        Assert.Empty(Hits(new HitJudge(), gap));

        // A "race off" packet (a rewind, the menus) in the middle.
        var menu = crash.Take(open + 2).Append(SyntheticDrive.Menu(0)).Concat(crash.Skip(open + 2)).ToList();
        Assert.Empty(Hits(new HitJudge(), menu));
    }

    [Fact]
    public void A_big_blow_after_lost_packets_still_counts()
    {
        // The packet before came 100 ms earlier (more than StepMs): no rise to measure, but 9 g is an impact outright.
        var list = Blow(new[] { 9f, 11f, 4f }, loss: 20f);
        var at = list.FindIndex(p => p.AccelerationX >= 9f * G);
        for (var i = at; i < list.Count; i++) list[i].TimestampMs += 84;
        Assert.Equal(new[] { HitSize.Strong }, Hits(new HitJudge(), list));
    }

    [Fact]
    public void The_made_up_drive_has_no_hits()
    {
        var judge = new HitJudge();
        Assert.Empty(Hits(judge, SyntheticDrive.Event(3)));
        Assert.Empty(Hits(judge, SyntheticDrive.Event(1, paceGain: 0f)));
        Assert.Empty(Hits(judge, SyntheticDrive.FreeRoam(20)));
    }

    [Fact]
    public void The_option_says_from_which_size_a_hit_flags()
    {
        Assert.False(HitJudge.Flags(HitSize.None, HitSize.Light));
        Assert.True(HitJudge.Flags(HitSize.Light, HitSize.Light));
        Assert.False(HitJudge.Flags(HitSize.Light, HitSize.Medium));
        Assert.True(HitJudge.Flags(HitSize.Medium, HitSize.Medium));
        Assert.True(HitJudge.Flags(HitSize.Strong, HitSize.Medium));
        Assert.False(HitJudge.Flags(HitSize.Medium, HitSize.Strong));
        // "None" as the smallest would flag nothing sensible: it means the default, Medium.
        Assert.False(HitJudge.Flags(HitSize.Light, HitSize.None));
        Assert.True(HitJudge.Flags(HitSize.Medium, HitSize.None));
    }

    [Fact]
    public void The_options_default_to_hits_on_from_medium()
    {
        var fresh = new BoxOptions();
        Assert.True(fresh.timesHits);
        Assert.Equal(HitSize.Medium, fresh.TimesHitMin);

        // A file from before 2026-12-15.
        var old = Json.Read<BoxOptions>("{\"timesFlag\":false}")!;
        old.Clean();
        Assert.False(old.timesFlag);
        Assert.True(old.timesHits);
        Assert.Equal(HitSize.Medium, old.TimesHitMin);

        foreach (var bad in new[] { "None", "Huge", "2" })
        {
            var broken = Json.Read<BoxOptions>("{\"timesHitMin\":\"" + bad + "\"}")!;
            broken.Clean();
            Assert.Equal(nameof(HitSize.Medium), broken.timesHitMin);
        }

        var chosen = new BoxOptions { timesHits = false, timesHitMin = nameof(HitSize.Light) };
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.False(back.timesHits);
        Assert.Equal(HitSize.Light, back.TimesHitMin);
        Assert.Equal(new[] { "Light", "Medium", "Strong" }, BoxOptions.HitSizeChoices);
    }

    /// <summary>The made-up race with a wall crash a third into its first lap (12 g, 25 km/h lost).</summary>
    private static (List<Packet> Packets, int At) CrashInFirstLap()
    {
        var packets = SyntheticDrive.Event(3, paceGain: 0f).ToList();
        var at = packets.FindIndex(p => p.LapNumber == 0 && p.DistanceTraveled > 500f);
        var blow = new[] { 6f, 12f, 8f, 3f };
        for (var i = 0; i < blow.Length; i++) packets[at + i].AccelerationX = blow[i] * G;
        for (var i = 0; i < 40; i++) packets[at + i].Speed -= 25f / 3.6f * Math.Min(1f, i / 6f) * (i < 30 ? 1f : (40 - i) / 10f);
        return (packets, at);
    }

    [Fact]
    public void A_crash_flags_the_lap_then_the_last_lap_and_the_best()
    {
        var feed = new HudFeed();
        var laps = new List<RecordedLap>();
        feed.Session.Laps.LapFinished += laps.Add;
        var (packets, at) = CrashInFirstLap();
        var frames = feed.PushAll(packets).Where(HudFeed.Clocked).ToList();

        var lap1 = frames.Where(x => x.P.LapNumber == 0).ToList();
        Assert.All(lap1.Where(x => packets.IndexOf(x.P) < at), x => Assert.Equal(HitSize.None, x.F.Hud.LapHit));
        // Weighed 0.3 s after the blow, then flagged for the rest of the lap.
        var flagged = lap1.Where(x => packets.IndexOf(x.P) >= at + 20).ToList();
        Assert.NotEmpty(flagged);
        Assert.All(flagged, x =>
        {
            Assert.Equal(HitSize.Strong, x.F.Hud.LapHit);
            Assert.Equal(HitSize.Strong, x.F.Delta.LapHit);
            Assert.False(x.F.Hud.LapRewound);
        });

        var lap2 = frames.Where(x => x.P.LapNumber == 1).ToList();
        Assert.All(lap2, x =>
        {
            Assert.Equal(HitSize.None, x.F.Hud.LapHit);
            Assert.Equal(HitSize.Strong, x.F.Hud.LastHit);
            Assert.Equal(HitSize.Strong, x.F.Delta.LastHit);
        });
        // The event's best is that lap, flagged.
        Assert.Equal(HitSize.Strong, lap2[0].F.Hud.EventBestHit);
        // A clean lap after it.
        var lap3 = frames.First(x => x.P.LapNumber == 2).F.Hud;
        Assert.Equal(HitSize.None, lap3.LastHit);

        // The lap's file says so; the clean ones say 0.
        Assert.Equal(3, laps[0].Hit);
        Assert.All(laps.Skip(1), l => Assert.Equal(0, l.Hit));
    }

    [Fact]
    public void The_made_up_race_flags_nothing()
    {
        var feed = new HudFeed();
        var laps = new List<RecordedLap>();
        feed.Session.Laps.LapFinished += laps.Add;
        var frames = feed.PushAll(SyntheticDrive.Event(3)).Where(HudFeed.Clocked).ToList();
        Assert.All(frames, x =>
        {
            Assert.Equal(HitSize.None, x.F.Hud.LapHit);
            Assert.Equal(HitSize.None, x.F.Hud.LastHit);
        });
        Assert.NotEmpty(laps);
        Assert.All(laps, l => Assert.Equal(0, l.Hit));
    }

    [Fact]
    public void A_lap_file_keeps_its_hit_and_older_files_do_not_say()
    {
        var lap = new RecordedLap { Time = 60f, Hit = 2 };
        var text = Json.Write(lap, indent: false);
        Assert.Contains("\"Hit\":2", text.Replace(" ", ""));
        Assert.Equal(2, Json.Read<RecordedLap>(text)!.Hit);

        lap.Hit = null;
        var old = Json.Write(lap);
        Assert.DoesNotContain("\"Hit\"", old);
        Assert.Null(Json.Read<RecordedLap>(old)!.Hit);

        Assert.Equal(HitSize.Medium, LapFacts.HitOf(2));
        Assert.Equal(HitSize.None, LapFacts.HitOf(null));
        Assert.Equal(HitSize.None, LapFacts.HitOf(0));
        Assert.Equal(HitSize.None, LapFacts.HitOf(9));
    }

    [Fact]
    public void Records_skip_a_lap_with_a_medium_or_strong_hit()
    {
        static LapFacts Lap(float time, double end, HitSize hit)
        {
            var line = new List<float[]>();
            for (var i = 0; i <= 200; i++)
            {
                var d = 1885f * i / 200f;
                var a = 2 * Math.PI * d / 1885f;
                line.Add(new[] { d, 300f * (float)Math.Cos(a), 300f * (float)Math.Sin(a) });
            }
            var at = new DateTime(2026, 12, 15, 18, 0, 0, DateTimeKind.Utc).AddSeconds(end)
                .ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            return new LapFacts
            {
                At = at, Car = 100, CarClass = 4, IsLap = true, Time = time, Distance = 1885f, Metres = 1885f,
                Rewound = false, Hit = hit, File = "f.json", Line = line,
            };
        }

        var book = new RecordBook();
        Assert.Null(book.Add(Lap(62f, 0, HitSize.None)));
        // Faster, but with a wall crash: no record (and it sets no base).
        Assert.Null(book.Add(Lap(58f, 3600, HitSize.Strong)));
        Assert.Null(book.Add(Lap(59f, 7200, HitSize.Medium)));
        Assert.Empty(book.Rows);
        // A light touch still counts.
        var row = book.Add(Lap(61f, 10800, HitSize.Light));
        Assert.NotNull(row);
        Assert.All(row!.kinds!, k => Assert.Equal(62f, k.previous));
    }
}
