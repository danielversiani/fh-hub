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
