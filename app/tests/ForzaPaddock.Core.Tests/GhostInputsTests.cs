using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The steering, clutch and handbrake kept with the laps since 2026-12-12, for the ghost's controller box.</summary>
public class GhostInputsTests
{
    /// <summary>A reference of 100 units in 10 s, every 5 units, steering from full left to full right.</summary>
    private static LapReference WithInputs()
    {
        var r = new LapReference { CarKey = "1/4", IsLap = true, Time = 10f, Distance = 100f };
        for (var d = 0f; d <= 100f; d += 5f)
        {
            r.Samples.Add(new LapSample(d, d / 10f, 0f, d)
            {
                Speed = 20f,
                Rpm = 5000f,
                Gear = 3,
                Throttle = 1f,
                Steer = -1f + d / 50f,
                Clutch = d >= 50f ? 1f : 0f,
                Handbrake = d >= 80f ? 0.5f : 0f,
            });
        }
        return r;
    }

    [Fact]
    public void The_inputs_are_recorded_from_the_packet_and_rounded()
    {
        var p = new Packet { IsRaceOn = true, CarOrdinal = 3, CurrentEngineRpm = 4000f, Steer = -50, Clutch = 128, HandBrake = 255 };
        var s = new LapSample(1f, 2f, p);
        Assert.True(s.HasInputs);
        Assert.Equal((float)Math.Round(-50 / 127f, 3), s.Steer!.Value);
        Assert.Equal((float)Math.Round(128 / 255f, 2), s.Clutch);
        Assert.Equal(1f, s.Handbrake);
        var moved = s.Moved(9f, 9f, 9f, 9f);
        Assert.Equal(s.Steer, moved.Steer);
        Assert.Equal(s.Clutch, moved.Clutch);
        Assert.Equal(s.Handbrake, moved.Handbrake);
        Assert.False(new LapSample(0f, 0f, 0f, 0f).HasInputs);
    }

    [Fact]
    public void The_ghosts_steering_is_interpolated_between_points()
    {
        var r = WithInputs();
        var g = r.GhostAt(52.5f)!.Value;
        Assert.True(g.HasInputs);
        Assert.Equal(0.05f, g.Steer, 3);
        // Between released (45) and pressed (50) for the clutch; the handbrake not yet.
        Assert.Equal(0.5f, r.GhostAt(47.5f)!.Value.Clutch, 3);
        Assert.Equal(1f, g.Clutch, 3);
        Assert.Equal(0f, g.Handbrake, 3);
        Assert.Equal(0.5f, r.GhostAt(90f)!.Value.Handbrake, 3);
    }

    [Fact]
    public void The_inputs_survive_the_file_and_straight_is_not_missing()
    {
        var r = WithInputs();
        var back = Json.Read<LapReference>(Json.Write(r))!;
        Assert.All(back.Samples, s => Assert.True(s.HasInputs));
        // The point in the middle steers 0: written, so still known.
        Assert.Equal(0f, back.Samples[10].Steer);
        Assert.Equal(0.05f, back.GhostAt(52.5f)!.Value.Steer, 3);
        Assert.Equal(1f, back.Samples[12].Clutch);
        Assert.False(back.LacksInputs);
    }

    [Fact]
    public void A_released_clutch_and_handbrake_stay_out_of_the_file()
    {
        var json = Json.Write(new LapSample(0f, 0f, 0f, 0f) { Rpm = 3000f, Steer = 0f }, indent: false);
        Assert.Contains("\"Steer\":0", json);
        Assert.DoesNotContain("Clutch", json);
        Assert.DoesNotContain("Handbrake", json);
        Assert.DoesNotContain("Steer", Json.Write(new LapSample(0f, 0f, 0f, 0f), indent: false));
    }

    [Fact]
    public void Points_kept_before_the_inputs_read_without_them()
    {
        // A reference of 2026-12-04 to 2026-12-11: car values, no steering.
        var old = Json.Read<LapReference>("{\"CarKey\":\"1/4\",\"IsLap\":true,\"Time\":10,\"Distance\":10,\"RecordedAt\":\"2026-12-05\",\"Samples\":[" +
                                          "{\"D\":0,\"T\":0,\"X\":0,\"Z\":0,\"Speed\":10,\"Rpm\":3000,\"Gear\":2,\"Throttle\":1,\"Brake\":0,\"Power\":0,\"Boost\":0}," +
                                          "{\"D\":10,\"T\":10,\"X\":0,\"Z\":10,\"Speed\":12,\"Rpm\":3200,\"Gear\":2,\"Throttle\":1,\"Brake\":0,\"Power\":0,\"Boost\":0}]}")!;
        Assert.True(old.Samples[0].HasChannels);
        Assert.False(old.Samples[0].HasInputs);
        Assert.True(old.LacksInputs);
        var g = old.GhostAt(5f)!.Value;
        Assert.False(g.HasInputs);
        Assert.Equal(0f, g.Steer);
        Assert.Equal(11f, g.Speed, 3);

        // One point with inputs and one without: none in between.
        old.Samples[0].Steer = 0.5f;
        Assert.False(old.GhostAt(5f)!.Value.HasInputs);
    }

    private static RecordedLap Recorded()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l =>
        {
            if (l.IsLap && lap == null) lap = l;
        };
        foreach (var p in SyntheticDrive.Event(2)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        Assert.NotNull(lap);
        return lap!;
    }

    [Fact]
    public void An_imported_lap_brings_its_steering_clutch_and_handbrake()
    {
        var lap = Recorded();
        int steer = lap.Channels.IndexOf("steer"), clutch = lap.Channels.IndexOf("clutch"), handbrake = lap.Channels.IndexOf("handbrake");
        // Made-up pedals, so the copy shows.
        for (var i = 0; i < lap.Samples.Count; i++)
        {
            lap.Samples[i][clutch] = i % 2 == 0 ? 0.25f : 0f;
            lap.Samples[i][handbrake] = i % 3 == 0 ? 1f : 0f;
        }
        var r = SharedLap.Reference(lap, "Fulano");
        Assert.All(r.Samples, s => Assert.True(s.HasInputs));
        for (var i = 0; i < r.Samples.Count; i += 37)
        {
            Assert.Equal(lap.Samples[i][steer], r.Samples[i].Steer);
            Assert.Equal(lap.Samples[i][clutch], r.Samples[i].Clutch);
            Assert.Equal(lap.Samples[i][handbrake], r.Samples[i].Handbrake);
        }
    }

    [Fact]
    public void An_imported_lap_of_version_1_has_the_steering_only()
    {
        var lap = Recorded();
        // Version 1 files have the first 16 channels.
        lap.Version = 1;
        lap.Channels = lap.Channels.Take(16).ToList();
        lap.Samples = lap.Samples.Select(row => row.Take(16).ToArray()).ToList();
        var r = SharedLap.Reference(lap, "");
        Assert.All(r.Samples, s => Assert.True(s.HasInputs));
        Assert.All(r.Samples, s => Assert.Equal(0f, s.Clutch));
        Assert.True(r.GhostAt(r.Distance / 2f)!.Value.HasInputs);
    }

    [Fact]
    public void An_old_best_lap_gets_its_inputs_from_its_own_recording()
    {
        var tracker = new LapTracker();
        var recorded = new List<RecordedLap>();
        tracker.LapFinished += recorded.Add;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        var best = tracker.References.First(r => r.IsLap);
        var recording = recorded.First(l => l.IsLap && l.Time == best.Time);
        // The same best lap as kept from 2026-12-04 to 2026-12-11: car values, no inputs.
        var old = Json.Read<LapReference>(Json.Write(best))!;
        foreach (var s in old.Samples)
        {
            s.Steer = null;
            s.Clutch = s.Handbrake = 0f;
        }
        Assert.False(old.LacksChannels);
        Assert.True(old.LacksInputs);
        Assert.True(old.FillFrom(recording));
        foreach (var d in new[] { 100f, best.Distance / 2f, best.Distance - 50f })
        {
            var want = best.GhostAt(d)!.Value;
            var got = old.GhostAt(d)!.Value;
            Assert.True(got.HasInputs);
            Assert.InRange(got.Steer, want.Steer - 0.05f, want.Steer + 0.05f);
            // The car values were not touched.
            Assert.Equal(want.Rpm, got.Rpm, 1);
        }
    }
}
