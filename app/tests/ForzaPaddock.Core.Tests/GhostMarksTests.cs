using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The ghost on the speedometers and the pedals (ADR-0029, stage 2): what it did at the same place.</summary>
public class GhostMarksTests
{
    /// <summary>A reference of 100 units in 10 s, every 5 units, with what the car did at each point.</summary>
    private static LapReference WithChannels()
    {
        var r = new LapReference { CarKey = "1/4", IsLap = true, Time = 10f, Distance = 100f };
        for (var d = 0f; d <= 100f; d += 5f)
        {
            r.Samples.Add(new LapSample(d, d / 10f, 0f, d)
            {
                Speed = 10f + d / 10f,
                Rpm = 3000f + d * 40f,
                Gear = d < 50f ? 2 : 3,
                Throttle = d < 60f ? 1f : 0f,
                Brake = d < 60f ? 0f : 0.8f,
                Power = 100_000f + d * 1000f,
                Boost = d / 10f,
            });
        }
        return r;
    }

    [Fact]
    public void The_ghost_values_come_from_the_same_place_in_between_points()
    {
        var r = WithChannels();
        var g = r.GhostAt(52f)!.Value;
        Assert.Equal(10f + 5.2f, g.Speed, 3);
        Assert.Equal(3000f + 52f * 40f, g.Rpm, 1);
        Assert.Equal(152_000f, g.Power, 0);
        Assert.Equal(5.2f, g.Boost, 3);
        // The gear is the nearer point's: 52 is nearer 50 (third) than 55.
        Assert.Equal(3, g.Gear);
        Assert.Equal(2, r.GhostAt(47f)!.Value.Gear);
        // Between full throttle (55) and the brake (60): part way.
        var lift = r.GhostAt(57.5f)!.Value;
        Assert.Equal(0.5f, lift.Throttle, 3);
        Assert.Equal(0.4f, lift.Brake, 3);
    }

    [Fact]
    public void Outside_the_recorded_part_there_is_no_ghost_except_just_past_the_end()
    {
        var r = WithChannels();
        Assert.Null(r.GhostAt(-1f));
        Assert.Equal(20f, r.GhostAt(100f + LapReference.EndSlack - 1f)!.Value.Speed, 3);
        Assert.Null(r.GhostAt(100f + LapReference.EndSlack + 1f));
        Assert.Null(new LapReference().GhostAt(10f));
    }

    [Fact]
    public void References_saved_before_the_car_values_still_load_but_give_no_marks()
    {
        // The file of a reference from before 2026-12-04: only place, clock and position.
        var old = Json.Read<LapReference>("{\"CarKey\":\"1/4\",\"IsLap\":true,\"Time\":10,\"Distance\":10,\"RecordedAt\":\"2026-12-01\",\"Samples\":[" +
                                          "{\"D\":0,\"T\":0,\"X\":0,\"Z\":0},{\"D\":5,\"T\":5,\"X\":0,\"Z\":5},{\"D\":10,\"T\":10,\"X\":0,\"Z\":10}]}")!;
        Assert.Equal(3, old.Samples.Count);
        Assert.False(old.Samples[1].HasChannels);
        Assert.Equal(7f, old.TimeAt(7f)!.Value, 3);
        Assert.Null(old.GhostAt(7f));
    }

    [Fact]
    public void The_car_values_survive_the_file()
    {
        var back = Json.Read<LapReference>(Json.Write(WithChannels()))!;
        var g = back.GhostAt(52f)!.Value;
        Assert.Equal(15.2f, g.Speed, 3);
        Assert.Equal(3, g.Gear);
        Assert.True(back.Samples[0].HasChannels);
    }

    [Fact]
    public void In_a_real_event_the_speedometer_and_the_pedals_get_the_ghost_from_the_second_lap()
    {
        var session = new TelemetrySession { GhostKind = GhostRef.Session };
        long now = 0;
        var firstLapGhost = false;
        var seen = 0;
        var closeSpeed = 0;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            if (!p.HasCar) continue;
            var ghost = f.Speedo.Ghost;
            if (p.LapNumber == 0 && ghost.HasValue) firstLapGhost = true;
            if (p.LapNumber != 1 || !ghost.HasValue) continue;
            seen++;
            var last = f.Trace[f.Trace.Length - 1];
            Assert.True(last.HasGhost);
            Assert.Equal(ghost.Value.Throttle, last.GhostThrottle);
            Assert.Equal(ghost.Value.Brake, last.GhostBrake);
            Assert.True(ghost.Value.Rpm > 0f);
            // Same place, one lap 2% slower: the speeds are close.
            if (Math.Abs(ghost.Value.Speed - p.Speed) < p.Speed * 0.1f + 1f) closeSpeed++;
        }
        Assert.False(firstLapGhost);
        Assert.True(seen > 100);
        Assert.True(closeSpeed > seen * 0.9);
    }

    [Fact]
    public void A_lap_closed_at_the_line_keeps_the_car_values_to_its_last_point()
    {
        // The first lap, as the session's reference while the second runs.
        var session = new TelemetrySession();
        long now = 0;
        LapReference? reference = null;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            if (p.LapNumber == 1 && session.Snapshot(now).Delta.Session?.Source is LapReference r)
            {
                reference = r;
                break;
            }
        }
        Assert.NotNull(reference);
        Assert.All(reference!.Samples, s => Assert.True(s.HasChannels));
    }

    [Fact]
    public void An_imported_lap_brings_its_car_values()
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

        var r = SharedLap.Reference(lap!, "Fulano");
        Assert.True(r.Samples.Count > 10);
        Assert.All(r.Samples, s => Assert.True(s.HasChannels));
        var speed = lap!.Channels.IndexOf("speed");
        var row = lap.Samples[lap.Samples.Count / 2];
        var sample = r.Samples[lap.Samples.Count / 2];
        Assert.Equal(row[speed] / 3.6f, sample.Speed, 3);
        Assert.NotNull(r.GhostAt(sample.D));
    }

    /// <summary>A made-up event's stored best lap, its recording, and a copy of it as kept before the car values.</summary>
    private static (LapReference best, RecordedLap recording, LapReference old) BestAndRecording()
    {
        var tracker = new LapTracker(new MemoryStore());
        var recorded = new List<RecordedLap>();
        tracker.LapFinished += recorded.Add;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        var best = tracker.References.First(r => r.IsLap);
        var recording = recorded.First(l => l.IsLap && l.Time == best.Time);
        var old = new LapReference { CarKey = best.CarKey, IsLap = best.IsLap, Time = best.Time, Distance = best.Distance, RecordedAt = best.RecordedAt };
        foreach (var s in best.Samples) old.Samples.Add(new LapSample(s.D, s.T, s.X, s.Z));
        return (best, recording, old);
    }

    private sealed class MemoryStore : IReferenceStore
    {
        public readonly List<LapReference> Kept = new();
        public int Saves;

        public IEnumerable<LapReference> Load() => Kept.ToList();

        public void Save(LapReference reference, LapReference? replaced)
        {
            Saves++;
            if (replaced != null) Kept.Remove(replaced);
            if (!Kept.Contains(reference)) Kept.Add(reference);
        }
    }

    [Fact]
    public void An_old_best_lap_gets_its_car_values_from_its_own_recording()
    {
        var (best, recording, old) = BestAndRecording();
        Assert.True(old.LacksChannels);
        Assert.True(old.FillFrom(recording));
        Assert.False(old.LacksChannels);
        foreach (var d in new[] { 100f, best.Distance / 2f, best.Distance - 50f })
        {
            var want = best.GhostAt(d)!.Value;
            var got = old.GhostAt(d)!.Value;
            Assert.InRange(got.Speed, want.Speed - 0.6f, want.Speed + 0.6f);
            Assert.InRange(got.Rpm, want.Rpm - 250f, want.Rpm + 250f);
        }
    }

    [Fact]
    public void Another_laps_recording_fills_nothing()
    {
        var (_, recording, old) = BestAndRecording();
        recording.Time += 0.5f;
        Assert.False(old.FillFrom(recording));
        Assert.True(old.LacksChannels);
    }

    [Fact]
    public void The_store_fills_old_best_laps_once_when_their_recording_is_kept()
    {
        var (_, recording, old) = BestAndRecording();
        var folder = Path.Combine(Path.GetTempPath(), "fp-fill-" + Guid.NewGuid().ToString("N"));
        try
        {
            var laps = new LapStore(folder);
            laps.Save(recording);
            var inner = new MemoryStore();
            inner.Kept.Add(old);
            var store = new FillingReferenceStore(inner, laps);
            var loaded = store.Load().ToList();
            Assert.Single(loaded);
            Assert.Equal(1, store.Filled);
            Assert.Equal(1, inner.Saves);
            Assert.False(loaded[0].LacksChannels);
            // Next time there is nothing to fill.
            store.Load().ToList();
            Assert.Equal(0, store.Filled);
            Assert.Equal(1, inner.Saves);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
