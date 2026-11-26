using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class LapTrackerTests
{
    private sealed class MemoryStore : IReferenceStore
    {
        public readonly List<LapReference> Saved = new();
        public readonly List<LapReference> Replaced = new();

        public IEnumerable<LapReference> Load() => Saved.ToList();

        public void Save(LapReference reference, LapReference? replaced)
        {
            if (replaced != null)
            {
                Saved.Remove(replaced);
                Replaced.Add(replaced);
            }
            Saved.Add(reference);
        }
    }

    private static void Feed(LapTracker tracker, IEnumerable<Packet> packets)
    {
        foreach (var p in packets) tracker.Update(p);
    }

    private static void Menu(LapTracker tracker) => tracker.Update(SyntheticDrive.Menu(1));

    [Fact]
    public void KeepsTheFastestLapAndShowsTheGainAgainstIt()
    {
        var tracker = new LapTracker();
        var deltasInLap2 = new List<float>();
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            tracker.Update(p);
            if (p.LapNumber == 1 && tracker.State.Delta.HasValue) deltasInLap2.Add(tracker.State.Delta.Value);
        }
        Menu(tracker);

        var reference = Assert.Single(tracker.References);
        Assert.True(reference.IsLap);
        Assert.True(deltasInLap2.Count > 100);
        // 2% faster: the gain grows along the lap.
        Assert.True(deltasInLap2[^1] < -0.4f, $"last delta {deltasInLap2[^1]}");
        Assert.True(deltasInLap2[^1] < deltasInLap2[deltasInLap2.Count / 2]);
    }

    [Fact]
    public void SamePaceGivesADeltaNearZero()
    {
        var tracker = new LapTracker();
        var worst = 0f;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0f))
        {
            tracker.Update(p);
            if (p.LapNumber == 1 && tracker.State.Delta.HasValue) worst = Math.Max(worst, Math.Abs(tracker.State.Delta.Value));
        }
        Assert.True(worst < 0.1f, $"worst {worst}");
    }

    [Fact]
    public void FreeRoamHasNoDelta()
    {
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(1).Take(300))
        {
            p.CurrentRaceTime = 0f;
            p.CurrentLap = 0f;
            tracker.Update(p);
            Assert.False(tracker.State.InEvent);
        }
        Assert.Empty(tracker.References);
    }

    [Fact]
    public void ReferencesSurviveBetweenSessions()
    {
        var store = new MemoryStore();
        Feed(new LapTracker(store), SyntheticDrive.Event(1));
        Assert.Single(store.Saved);

        var next = new LapTracker(store);
        var sawDelta = false;
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.03f).Take(1000))
        {
            next.Update(p);
            sawDelta |= next.State.Delta.HasValue;
        }
        Assert.True(sawDelta);
    }

    [Fact]
    public void ASprintKeepsTheBestFullRunAndIgnoresAnAbandonedOne()
    {
        var store = new MemoryStore();
        var tracker = new LapTracker(store);
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        Menu(tracker);
        var first = Assert.Single(tracker.References);
        Assert.False(first.IsLap);

        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 1.05f));
        Menu(tracker);
        var faster = Assert.Single(tracker.References);
        Assert.True(faster.Time < first.Time);

        // Abandoned halfway, and faster up to there: not a reference.
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 1.2f).Take(900));
        Menu(tracker);
        Assert.Same(faster, Assert.Single(tracker.References));
        Assert.Single(store.Saved);
    }

    [Fact]
    public void ALongerRunReplacesAnAbandonedReference()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f).Take(900));
        Menu(tracker);
        var partial = Assert.Single(tracker.References);

        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 0.9f));
        Menu(tracker);
        var full = Assert.Single(tracker.References);
        Assert.True(full.Distance > partial.Distance * 1.5f);
    }

    [Fact]
    public void AnotherCarHasItsOwnReference()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        Menu(tracker);

        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 1500f, carOrdinal: 99).Take(600))
        {
            tracker.Update(p);
            Assert.Null(tracker.State.Delta);
        }
    }

    [Fact]
    public void ADifferentPathFromTheSameStartHasNoDelta()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        Menu(tracker);

        var deltas = new List<float?>();
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 1500f).Take(1200))
        {
            p.PositionZ = -p.PositionZ;
            tracker.Update(p);
            deltas.Add(tracker.State.Delta);
        }
        Assert.NotNull(deltas[30]);
        Assert.Null(deltas[^1]);
    }

    [Fact]
    public void JoiningMidwayDoesNotStoreThatLap()
    {
        var tracker = new LapTracker();
        var packets = SyntheticDrive.Event(2).ToList();
        var lap2Start = packets.FindIndex(p => p.LapNumber == 1);
        Feed(tracker, packets.Skip(lap2Start / 2).Take(lap2Start - lap2Start / 2 + 10));
        Assert.Empty(tracker.References);

        Feed(tracker, packets.Skip(lap2Start + 10));
        Assert.Single(tracker.References);
    }

    [Fact]
    public void ARewindDropsTheSamplesAfterThePointItWentBackTo()
    {
        var tracker = new LapTracker();
        var packets = SyntheticDrive.Event(1).ToList();
        var mid = packets.Count / 2;
        Feed(tracker, packets.Take(mid));
        // Rewind three seconds and drive on.
        Feed(tracker, packets.Skip(mid - 3 * SyntheticDrive.Rate));
        Menu(tracker);

        var lap = Assert.Single(tracker.References);
        for (var i = 1; i < lap.Samples.Count; i++)
        {
            Assert.True(lap.Samples[i].D > lap.Samples[i - 1].D);
            Assert.True(lap.Samples[i].T > lap.Samples[i - 1].T);
        }
    }

    [Fact]
    public void ARestartUsesTheLapsOfTheFirstAttempt()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(1));
        var sawDelta = false;
        foreach (var p in SyntheticDrive.Event(1).Take(400))
        {
            tracker.Update(p);
            sawDelta |= tracker.State.Delta.HasValue;
        }
        Assert.True(sawDelta);
    }
}

public class RecordedLapTests
{
    [Fact]
    public void EveryFinishedLapIsRecordedWithAllChannels()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f)) tracker.Update(p);
        tracker.Update(SyntheticDrive.Menu(1));

        Assert.Equal(3, laps.Count);
        Assert.All(laps, l => Assert.True(l.IsLap));
        // Each lap is faster than the one before, so each one becomes the best.
        Assert.All(laps, l => Assert.True(l.IsBest));
        var lap = laps[1];
        Assert.Equal(RecordedLap.ChannelNames.Length, lap.Channels.Count);
        Assert.All(lap.Samples, row => Assert.Equal(lap.Channels.Count, row.Length));
        // A row at least every 2 m; at 60 packets/s a fast car moves up to ~0.7 m between packets.
        Assert.InRange(lap.Samples.Count, (int)(lap.Distance / 3f), (int)(lap.Distance / RecordedLap.Step) + 2);
        Assert.Equal(247, lap.CarOrdinal);
        Assert.Equal(1, lap.LapNumber);
        // The slide out of the corner shows as oversteer in the balance channel.
        var balance = lap.Channels.IndexOf("balance");
        Assert.Contains(lap.Samples, row => row[balance] > 0.5f);
    }

    [Fact]
    public void ASlowerLapIsRecordedButIsNotTheBest()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        foreach (var p in SyntheticDrive.Event(2, paceGain: -0.02f)) tracker.Update(p);

        Assert.Equal(2, laps.Count);
        Assert.True(laps[0].IsBest);
        Assert.False(laps[1].IsBest);
    }

    [Fact]
    public void RoundTripsThroughJsonAndNamesItsFile()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l => lap = l;
        foreach (var p in SyntheticDrive.Event(1)) tracker.Update(p);

        var back = ForzaPaddock.Core.Presets.Json.Read<RecordedLap>(ForzaPaddock.Core.Presets.Json.Write(lap!))!;
        Assert.Equal(lap!.Samples.Count, back.Samples.Count);
        Assert.Equal(lap.Samples[100][3], back.Samples[100][3]);
        Assert.Matches(@"^\d{8}-\d{6}_247-4_lap_\d+\.\d{3}_d\d+_s-?\d+_-?\d+\.json$", lap.FileName());
        var info = RecordedLap.Describe(lap.FileName())!;
        Assert.Equal(247, info.carOrdinal);
        Assert.True(info.isLap);
        Assert.Equal(Math.Round(lap.Time, 3), info.time, 3);
        Assert.Equal(Math.Round(lap.Distance), info.distance);
        Assert.Null(RecordedLap.Describe("notes.json"));
    }
}
