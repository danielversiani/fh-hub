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

    /// <summary>Back to free roam, driving well over 150 m: the event is over.</summary>
    private static void Leave(LapTracker tracker) => Feed(tracker, SyntheticDrive.FreeRoam(12));

    /// <summary>Some seconds of "race off" packets: a pause, a menu or a rewind.</summary>
    private static void Pause(LapTracker tracker, int seconds = 2)
    {
        for (var i = 0; i < seconds * SyntheticDrive.Rate; i++) tracker.Update(SyntheticDrive.Menu(1));
    }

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
        Leave(tracker);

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
        Leave(tracker);
        var first = Assert.Single(tracker.References);
        Assert.False(first.IsLap);

        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 1.05f));
        Leave(tracker);
        var faster = Assert.Single(tracker.References);
        Assert.True(faster.Time < first.Time);

        // Abandoned halfway, and faster up to there: not a reference.
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 1.2f).Take(900));
        Leave(tracker);
        Assert.Same(faster, Assert.Single(tracker.References));
        Assert.Single(store.Saved);
    }

    [Fact]
    public void ALongerRunReplacesAnAbandonedReference()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f).Take(900));
        Leave(tracker);
        var partial = Assert.Single(tracker.References);

        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f, paceFactor: 0.9f));
        Leave(tracker);
        var full = Assert.Single(tracker.References);
        Assert.True(full.Distance > partial.Distance * 1.5f);
    }

    [Fact]
    public void AnotherCarHasItsOwnReference()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        Leave(tracker);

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
        Leave(tracker);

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
        Leave(tracker);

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

    [Fact]
    public void ASprintIsKeptAtTheFinishWhenTheGameGoesToRaceOff()
    {
        // As on 2026-11-27: the clock runs to the line (about 5,950 units), then only "race off".
        var tracker = new LapTracker();
        var runs = new List<RecordedLap>();
        tracker.LapFinished += runs.Add;
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 5960f).Where(p => p.CurrentLap > 0f));
        Assert.Empty(runs);
        Pause(tracker, seconds: 1);
        Assert.Empty(runs);
        Pause(tracker, seconds: 3);
        var run = Assert.Single(runs);
        Assert.False(run.IsLap);
        Assert.Single(tracker.References);
    }

    [Fact]
    public void ABriefRaceOffAtTheLineIsTheNextLapInRivals()
    {
        // Rivals: the first lap ends, 1.2 s of "race off", then the next lap with the lap number up.
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        var first = SyntheticDrive.Event(0, sprintMeters: 5960f).Where(p => p.CurrentLap > 0f).ToList();
        Feed(tracker, first);
        Pause(tracker, seconds: 1);
        var lapTime = first[^1].CurrentLap;
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 3000f).Take(300))
        {
            p.LapNumber = 1;
            p.LastLap = lapTime;
            p.DistanceTraveled += first[^1].DistanceTraveled;
            tracker.Update(p);
        }
        var lap = Assert.Single(laps);
        Assert.True(lap.IsLap);
        Assert.Equal(0, lap.LapNumber);
    }

    [Fact]
    public void APauseBeforeTheEndOfTheRouteIsOnlyAPause()
    {
        var tracker = new LapTracker();
        var runs = new List<RecordedLap>();
        tracker.LapFinished += runs.Add;
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 5960f).Where(p => p.CurrentLap > 0f).Take(4000));
        Pause(tracker, seconds: 3);
        Assert.Empty(runs);
    }

    [Fact]
    public void TheRollInBeforeTheGoIsNotARun()
    {
        var tracker = new LapTracker();
        var runs = new List<RecordedLap>();
        tracker.LapFinished += runs.Add;
        // 2.8 s of clock before the go, then the clock starts again: the 2026-11-27 junk run.
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f).Take(170));
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f).Take(300));
        Assert.Empty(runs);
    }

    [Fact]
    public void APauseDoesNotStopTheDelta()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        var packets = SyntheticDrive.Event(2, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.LapNumber == 1) + 400;
        Feed(tracker, packets.Take(mid));
        Pause(tracker);
        Assert.False(tracker.State.InEvent);

        var worst = 0f;
        foreach (var p in packets.Skip(mid).Where(p => p.LapNumber == 1))
        {
            tracker.Update(p);
            Assert.True(tracker.State.Delta.HasValue);
            worst = Math.Max(worst, Math.Abs(tracker.State.Delta!.Value));
        }
        Assert.True(worst < 0.1f, $"worst {worst}");
        // The paused lap is still whole: it is recorded when it ends.
        Feed(tracker, packets.Skip(mid).Where(p => p.LapNumber == 2));
        Assert.Equal(2, laps.Count);
    }

    [Fact]
    public void ARewindInTheMenusGoesOnFromThePointItWentBackTo()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        var packets = SyntheticDrive.Event(2, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.LapNumber == 1) + 600;
        Feed(tracker, packets.Take(mid));
        Pause(tracker);

        var back = mid - 4 * SyntheticDrive.Rate;
        tracker.Update(packets[back]);
        Assert.True(tracker.State.Delta.HasValue);
        Assert.True(Math.Abs(tracker.State.Delta!.Value) < 0.1f);
        Feed(tracker, packets.Skip(back + 1));

        Assert.Equal(2, laps.Count);
        var row = laps[1].Samples;
        for (var i = 1; i < row.Count; i++) Assert.True(row[i][0] > row[i - 1][0] && row[i][1] > row[i - 1][1]);
    }

    [Fact]
    public void ARewindAcrossTheLineGoesBackToTheLapBefore()
    {
        var tracker = new LapTracker();
        var packets = SyntheticDrive.Event(3, paceGain: 0f).ToList();
        var line = packets.FindIndex(p => p.LapNumber == 2);
        Feed(tracker, packets.Take(line + 2 * SyntheticDrive.Rate));
        Pause(tracker);

        foreach (var p in packets.Skip(line - 3 * SyntheticDrive.Rate).Take(3 * SyntheticDrive.Rate))
        {
            tracker.Update(p);
            Assert.Equal(1, tracker.State.LapNumber);
            Assert.True(tracker.State.Delta.HasValue);
        }
    }

    [Fact]
    public void ACarFarFromWhereTheLapCanTakeItEndsTheEvent()
    {
        var tracker = new LapTracker();
        var runs = new List<RecordedLap>();
        tracker.LapFinished += runs.Add;
        var packets = SyntheticDrive.Event(0, sprintMeters: 1500f).ToList();
        Feed(tracker, packets.Take(900));
        Pause(tracker);

        // A fast travel to another event, whose clock is already running when the packets come back.
        var other = packets[200];
        other.PositionX += 3000f;
        tracker.Update(other);

        var abandoned = Assert.Single(runs);
        Assert.False(abandoned.IsLap);
        Assert.True(tracker.State.InEvent);
        Assert.Null(tracker.State.Delta);
    }

    [Fact]
    public void DrivingAwayInFreeRoamEndsTheEvent()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        // The roll after the finish, and a countdown where the car does not move: the event goes on.
        Feed(tracker, SyntheticDrive.FreeRoam(2));
        Feed(tracker, SyntheticDrive.FreeRoam(5).Select(p => { p.PositionX = 0f; return p; }));
        Assert.Empty(tracker.References);
        Assert.False(tracker.State.InEvent);
        // Driving on with the lap clock stopped: free roam.
        Feed(tracker, SyntheticDrive.FreeRoam(9));
        Assert.Single(tracker.References);
    }

    [Fact]
    public void FreeRoamWithTheRaceTimeRunningHasNoDelta()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(1));
        foreach (var p in SyntheticDrive.FreeRoam(5))
        {
            p.CurrentRaceTime = 300f + p.TimestampMs / 1000f;
            tracker.Update(p);
            Assert.False(tracker.State.InEvent);
        }
    }

    [Fact]
    public void JoiningMidwayLocksOntoTheReference()
    {
        var store = new MemoryStore();
        Feed(new LapTracker(store), SyntheticDrive.Event(1));
        // The app opens halfway round the next lap, whose DistanceTraveled counts from elsewhere.
        var tracker = new LapTracker(store);
        var deltas = new List<float?>();
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.05f).Skip(700).Take(400))
        {
            p.DistanceTraveled += 12345f;
            tracker.Update(p);
            deltas.Add(tracker.State.Delta);
        }
        Assert.All(deltas.Skip(2), d => Assert.True(d.HasValue && d.Value < 0f, $"delta {d}"));
        Assert.Single(store.Saved);
    }

    [Fact]
    public void TheClockJumpingBackAtTheGoStartsTheLap()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        // The roll-in: the clock runs while the car comes up to the line from 60 m back...
        uint clock = 1000;
        for (var i = 1; i <= 4 * SyntheticDrive.Rate; i++, clock += 1000u / SyntheticDrive.Rate)
        {
            var roll = SyntheticDrive.FreeRoam(0.02f, clock).First();
            roll.PositionX = SyntheticDrive.Radius;
            roll.PositionZ = -60f + 15f * i / SyntheticDrive.Rate;
            roll.CurrentLap = roll.CurrentRaceTime = (float)i / SyntheticDrive.Rate;
            roll.DistanceTraveled = 0f;
            tracker.Update(roll);
        }
        // ...and at the go it jumps back, here to 2.8 s, as FH Companion saw.
        foreach (var p in SyntheticDrive.Event(1).Skip(1))
        {
            p.CurrentLap += 2.8f;
            p.LastLap = p.LastLap > 0f ? p.LastLap + 2.8f : 0f;
            tracker.Update(p);
        }
        var lap = Assert.Single(laps);
        Assert.True(lap.IsLap);
        Assert.True(lap.Samples[0][1] >= 2.7f, $"starts at {lap.Samples[0][1]}");
    }

    [Fact]
    public void TheNextRaceOfAChampionshipStartsAfresh()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(0, sprintMeters: 1500f));
        Pause(tracker, seconds: 5);
        // Next race elsewhere: the clock starts again from zero.
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 1500f).Take(300))
        {
            p.PositionX += 3000f;
            tracker.Update(p);
            Assert.Null(tracker.State.Delta);
            Assert.True(tracker.State.LapTime < 6f);
        }
        Assert.Single(tracker.References);
    }

    [Fact]
    public void TheSessionBestStartsEmptyAndIsKeptApartFromTheBestEver()
    {
        var store = new MemoryStore();
        Feed(new LapTracker(store), SyntheticDrive.Event(2, paceGain: 0.05f));

        // The app opens again: the best ever is there, the session has no lap yet.
        var tracker = new LapTracker(store);
        var firstLap = new List<DeltaState>();
        var secondLap = new List<DeltaState>();
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0f, paceFactor: 0.9f))
        {
            tracker.Update(p);
            if (!tracker.State.InEvent) continue;
            (p.LapNumber == 0 ? firstLap : secondLap).Add(tracker.State);
        }

        Assert.True(firstLap.Count > 100);
        Assert.All(firstLap, s => Assert.Null(s.Session));
        Assert.Contains(firstLap, s => s.CarBest != null);
        var late = secondLap[secondLap.Count * 3 / 4];
        // Same pace as the session's first lap, slower than the best ever.
        Assert.NotNull(late.Session);
        Assert.InRange(late.Session!.Delta, -0.1f, 0.1f);
        Assert.True(late.CarBest!.Delta > 1f, $"car best delta {late.CarBest.Delta}");
        Assert.True(late.Session.Time > late.CarBest.Time);
        Assert.Equal(late.Delta, late.CarBest.Delta);
    }

    [Fact]
    public void ThePreviousLapIsTheLastOneEvenWhenItWasSlower()
    {
        var tracker = new LapTracker();
        DeltaState? late = null;
        foreach (var p in SyntheticDrive.Event(3, paceGain: -0.03f))
        {
            tracker.Update(p);
            if (p.LapNumber == 2 && tracker.State.Previous != null) late = tracker.State;
        }

        // Each lap is 3% slower: the session best is the first lap, the previous lap is the second.
        Assert.NotNull(late);
        Assert.True(late!.Previous!.Time > late.Session!.Time);
        Assert.True(late.Previous.Delta > 0f);
        Assert.True(late.Session.Delta > late.Previous.Delta);
        Assert.True(late.Previous.IsLap);
    }

    [Fact]
    public void AnyCarComparesWithTheFastestCarOnTheRoute()
    {
        var tracker = new LapTracker();
        Feed(tracker, SyntheticDrive.Event(1, carOrdinal: 99, paceFactor: 1.1f));
        Leave(tracker);

        DeltaState? late = null;
        foreach (var p in SyntheticDrive.Event(1, carOrdinal: 247).Take(2000))
        {
            tracker.Update(p);
            if (tracker.State.InEvent) late = tracker.State;
        }

        // This car has no reference of its own yet; the other car's lap is there for "any car".
        Assert.NotNull(late);
        Assert.Null(late!.CarBest);
        Assert.Null(late.Delta);
        Assert.NotNull(late.AnyCar);
        Assert.True(late.AnyCar!.Delta > 0.5f, $"any car delta {late.AnyCar.Delta}");
    }

    [Fact]
    public void AnyCarIsAnyCarOfTheSameClass()
    {
        // The owner, 2026-12-08: "any car" means any car of the class being driven. Here a faster lap
        // in class 6 (S2) is there, and a slower one in class 4 (A), the class driven.
        var both = DriveAfter((99, 6, 1.2f), (98, 4, 1.1f));
        var classA = DriveAfter((98, 4, 1.1f));
        var classS2 = DriveAfter((99, 6, 1.2f));

        Assert.NotNull(both?.AnyCar);
        Assert.NotNull(classA?.AnyCar);
        Assert.Equal(classA!.AnyCar!.Time, both!.AnyCar!.Time);
        Assert.NotNull(classS2);
        Assert.Null(classS2!.AnyCar);
    }

    /// <summary>Drives car 247 in class 4 after other cars' laps of the same circuit.</summary>
    private static DeltaState? DriveAfter(params (int ordinal, int carClass, float pace)[] before)
    {
        var tracker = new LapTracker();
        foreach (var (ordinal, carClass, pace) in before)
        {
            Feed(tracker, SyntheticDrive.Event(1, carOrdinal: ordinal, carClass: carClass, paceFactor: pace));
            Leave(tracker);
        }
        DeltaState? late = null;
        foreach (var p in SyntheticDrive.Event(1, carOrdinal: 247, carClass: 4).Take(2000))
        {
            tracker.Update(p);
            if (tracker.State.InEvent) late = tracker.State;
        }
        return late;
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
        Assert.Matches(@"^\d{8}-\d{6}_247-4_lap_\d+\.\d{3}_d\d+_m\d+_s-?\d+_-?\d+\.json$", lap.FileName());
        var info = RecordedLap.Describe(lap.FileName())!;
        Assert.Equal(247, info.carOrdinal);
        Assert.True(info.isLap);
        Assert.Equal(Math.Round(lap.Time, 3), info.time, 3);
        Assert.Equal(Math.Round(lap.Distance), info.distance);
        // The circle is about 942 m round.
        Assert.InRange(info.metres, 930, 950);
        // Files from before the length in metres still read.
        Assert.Equal(0, RecordedLap.Describe("20261127-145153_1173-3_lap_31.445_d5952_s-1844_1572.json")!.metres);
        Assert.Null(RecordedLap.Describe("notes.json"));
    }
}
