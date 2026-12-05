using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The minimap's sectors (ADR-0029): three equal parts of the route, coloured as the car leaves each.</summary>
public class SectorTests
{
    /// <summary>The sector state seen at the first packet of each (lap, sector) pair.</summary>
    private static Dictionary<(int lap, int sector), SectorState> Watch(LapTracker tracker, IEnumerable<Packet> packets)
    {
        var seen = new Dictionary<(int, int), SectorState>();
        foreach (var p in packets)
        {
            tracker.Update(p);
            var sectors = tracker.State.Sectors;
            if (sectors != null && !seen.ContainsKey((p.LapNumber, sectors.Current))) seen[(p.LapNumber, sectors.Current)] = sectors;
        }
        return seen;
    }

    [Fact]
    public void FasterSectorsAreTheSessionBestAsTheCarLeavesThem()
    {
        var tracker = new LapTracker();
        var seen = Watch(tracker, SyntheticDrive.Event(3, paceGain: 0.02f));

        // The first lap on a new route: its length is not known until it ends.
        Assert.DoesNotContain(seen.Keys, k => k.lap == 0);
        // The second lap starts with the first lap's colours ahead: nothing to compare with then.
        var start = seen[(1, 0)];
        Assert.Equal(SectorMark.InProgress, start.Marks[0]);
        Assert.Equal(SectorMark.First, start.Marks[1]);
        Assert.Equal(SectorMark.First, start.Marks[2]);
        Assert.Equal(1, start.Laps);
        // Leaving the first sector, 2% faster than the first lap: the session's best.
        var second = seen[(1, 1)];
        Assert.Equal(SectorMark.SessionBest, second.Marks[0]);
        Assert.Equal(SectorMark.InProgress, second.Marks[1]);
        Assert.True(second.Times[0] < start.Best[0], $"{second.Times[0]} vs {start.Best[0]}");
        Assert.Null(second.Times[1]);
    }

    [Fact]
    public void SlowerSectorsAreRedAgainstThePreviousLap()
    {
        var tracker = new LapTracker();
        var seen = Watch(tracker, SyntheticDrive.Event(3, paceGain: -0.02f));
        Assert.Equal(SectorMark.Slower, seen[(1, 1)].Marks[0]);
        Assert.Equal(SectorMark.Slower, seen[(2, 2)].Marks[1]);
    }

    [Fact]
    public void AgainstTheBestSectorOnlyRedAndMagentaShow()
    {
        // Laps slower, then faster: the third lap beats the second but not the first.
        var tracker = new LapTracker { SectorBasis = SectorBasis.SessionBestSector };
        Watch(tracker, SyntheticDrive.Event(1, paceFactor: 1.04f));
        Watch(tracker, SyntheticDrive.Event(1, paceFactor: 1.00f));
        var third = Watch(tracker, SyntheticDrive.Event(1, paceFactor: 1.02f));
        Assert.Equal(SectorMark.Slower, third[(0, 1)].Marks[0]);

        var previous = new LapTracker { SectorBasis = SectorBasis.Previous };
        Watch(previous, SyntheticDrive.Event(1, paceFactor: 1.04f));
        Watch(previous, SyntheticDrive.Event(1, paceFactor: 1.00f));
        var against = Watch(previous, SyntheticDrive.Event(1, paceFactor: 1.02f));
        Assert.Equal(SectorMark.Faster, against[(0, 1)].Marks[0]);
    }

    [Fact]
    public void ThePossibleBestAddsTheBestOfEachSector()
    {
        var tracker = new LapTracker();
        var seen = Watch(tracker, SyntheticDrive.Event(3, paceGain: 0.02f));
        Watch(tracker, SyntheticDrive.Event(1, paceFactor: 1.10f).Take(60));
        var now = tracker.State.Sectors;
        Assert.NotNull(now);
        Assert.Equal(3, now!.Laps);
        var best = tracker.References.Single().Time;
        Assert.InRange(now.PossibleBest!.Value, best - 0.05f, best + 0.05f);
        Assert.All(now.BestLap, lap => Assert.Equal(3, lap));
    }

    [Fact]
    public void SectorTimesSplitAWholeLapAtThirds()
    {
        var samples = Enumerable.Range(0, 301).Select(i => new LapSample(i * 10f, i * 0.2f, 0f, 0f)).ToList();
        var times = SectorTimes.Of(samples, 60f, 3000f);
        Assert.NotNull(times);
        Assert.Equal(20f, times![0], 3);
        Assert.Equal(20f, times[1], 3);
        Assert.Equal(20f, times[2], 3);
        Assert.Null(SectorTimes.Of(samples.Take(150).ToList(), 30f, 3000f));
    }
}
