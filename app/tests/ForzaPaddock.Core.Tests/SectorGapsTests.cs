using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The wide delta card's sector gaps stay until replaced (the owner, 2026-12-20: the third sector "tem que ficar mais tempo na
/// tela. Até ser substituído"): held through the next lap, kept after a finish, gone at a restart or a new event.
/// </summary>
public class SectorGapsTests
{
    private const double Step = 1.0 / SyntheticDrive.Rate;

    private static SectorGaps Shown(SectorGapsHold hold, DeltaState s, double now) =>
        hold.Next(s, DeltaBarReading.From(s, DeltaTop.CarBest), now).Sectors;

    [Fact]
    public void ALapsGapsStayHeldUntilTheNextLapsReplaceThem()
    {
        // Each lap 2% faster: every gap is a gain.
        var tracker = new LapTracker();
        float?[]? summary = null;
        var held = new bool[3];
        var replaced = new bool[3];
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || p.LapNumber != 2) continue;
            var gaps = DeltaBarReading.From(s, DeltaTop.CarBest).Sectors;
            if (gaps.Finished)
            {
                // The lap's summary: its three, none held, no sector marked.
                Assert.DoesNotContain(true, replaced);
                summary ??= (float?[])gaps.Gaps.Clone();
                Assert.Equal(-1, gaps.Current);
                Assert.All(gaps.Held, h => Assert.False(h));
                continue;
            }
            Assert.NotNull(summary);
            var current = s.Sectors?.Current ?? -1;
            Assert.Equal(current, gaps.Current);
            for (var k = 0; k < 3; k++)
            {
                Assert.NotNull(gaps.Gaps[k]);
                if (k < current)
                {
                    // This lap's, as soon as it is known.
                    Assert.False(gaps.Held[k]);
                    Assert.True(gaps.Gaps[k] < 0f);
                    replaced[k] = true;
                }
                else
                {
                    // The lap before's, unchanged, until then; the third all the lap long.
                    Assert.True(gaps.Held[k]);
                    Assert.Equal(summary![k], gaps.Gaps[k]);
                    held[k] = true;
                }
            }
        }
        Assert.All(summary!, g => Assert.True(g < 0f));
        Assert.Equal(new[] { true, true, true }, held);
        Assert.Equal(new[] { true, true, false }, replaced);
    }

    [Fact]
    public void ARestartDropsTheHeldGaps()
    {
        var tracker = new LapTracker();
        var hold = new SectorGapsHold();
        var now = 0.0;
        var first = SyntheticDrive.Event(3).ToList();
        var cut = first.FindIndex(p => p.LapNumber == 2 && p.CurrentLap > 20f);
        SectorGaps? before = null;
        foreach (var p in first.Take(cut))
        {
            tracker.Update(p);
            before = Shown(hold, tracker.State, now += Step);
        }
        Assert.Contains(true, before!.Held);

        var restarted = false;
        foreach (var p in SyntheticDrive.Event(3))
        {
            tracker.Update(p);
            var s = tracker.State;
            var gaps = Shown(hold, s, now += Step);
            if (!s.InEvent || p.LapNumber != 0) continue;
            restarted = true;
            // Only this lap's: the sectors done have their gap (the earlier laps are references), the rest none.
            Assert.False(gaps.Finished);
            Assert.All(gaps.Held, h => Assert.False(h));
            for (var k = 0; k < 3; k++) Assert.Equal(k < gaps.Current, gaps.Gaps[k].HasValue);
        }
        Assert.True(restarted);
    }

    [Fact]
    public void ASprintKeepsItsThreeGapsAfterTheFinishForAWhile()
    {
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(0)) tracker.Update(p);
        var hold = new SectorGapsHold();
        var now = 0.0;
        DeltaState? last = null;
        SectorGaps? lastShown = null, end = null;
        double endedAt = 0;
        // The second run 2% slower: every gap is a loss.
        foreach (var p in SyntheticDrive.Event(0, paceFactor: 0.98f))
        {
            tracker.Update(p);
            var s = tracker.State;
            var shown = Shown(hold, s, now += Step);
            if (s.InEvent)
            {
                last = s;
                lastShown = shown;
                Assert.False(shown.Finished);
                Assert.All(shown.Held, h => Assert.False(h));
            }
            else if (last != null && end == null)
            {
                end = shown;
                endedAt = now;
            }
            // Through the roll after the line, the same three.
            else if (end != null) Assert.Same(end, shown);
        }
        Assert.NotNull(end);
        Assert.True(end!.Finished);
        Assert.Equal(-1, end.Current);
        Assert.All(end.Held, h => Assert.False(h));
        Assert.All(end.Gaps, g => Assert.True(g > 0f, $"{g}"));
        Assert.Equal(lastShown!.Gaps[0], end.Gaps[0]);
        Assert.Equal(lastShown.Gaps[1], end.Gaps[1]);
        // They add up to the gap at the line: the run's time less the reference's.
        var sum = end.Gaps.Sum(g => g!.Value);
        Assert.InRange(sum, last!.CarBest!.Delta - 0.001f, last.CarBest.Delta + 0.001f);
        Assert.InRange(sum, last.LapTime - last.CarBest.Time - 0.05f, last.LapTime - last.CarBest.Time + 0.05f);

        // Kept through the finish with the gap at the line, the box up meanwhile; then gone.
        var kept = hold.Next(DeltaState.None, DeltaBarReading.From(DeltaState.None, DeltaTop.CarBest), endedAt + SectorGapsHold.EndHoldSeconds - 1);
        Assert.Same(end, kept.Sectors);
        Assert.Equal(last.CarBest.Delta, kept.Main!.Delta);
        Assert.True(hold.KeepsFinish(endedAt + SectorGapsHold.EndHoldSeconds - 1));
        var after = Shown(hold, DeltaState.None, endedAt + SectorGapsHold.EndHoldSeconds + 1);
        Assert.All(after.Gaps, g => Assert.Null(g));
        Assert.False(hold.KeepsFinish(endedAt + SectorGapsHold.EndHoldSeconds + 1));
    }

    [Fact]
    public void TheLastLapsThreeStayAfterTheFinishAndTheNextEventStartsClean()
    {
        var tracker = new LapTracker();
        var hold = new SectorGapsHold();
        var now = 0.0;
        SectorGaps? end = null;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            tracker.Update(p);
            var shown = Shown(hold, tracker.State, now += Step);
            if (!tracker.State.InEvent && p.LapNumber == 2) end ??= shown;
        }
        Assert.True(end!.Finished);
        Assert.All(end.Gaps, g => Assert.True(g < 0f, $"{g}"));
        Assert.All(end.Held, h => Assert.False(h));

        // The next event: nothing of the last one's.
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            var shown = Shown(hold, s, now += Step);
            if (s.InEvent && p.LapNumber == 0)
            {
                Assert.False(shown.Finished);
                Assert.All(shown.Held, h => Assert.False(h));
                for (var k = 0; k < 3; k++) Assert.Equal(k < shown.Current, shown.Gaps[k].HasValue);
            }
        }
    }

    [Fact]
    public void APauseMidLapKeepsNothingAndTheGapsComeBackAfterIt()
    {
        var tracker = new LapTracker();
        var hold = new SectorGapsHold();
        var now = 0.0;
        // An event before, for references: the first lap's sectors have gaps too.
        foreach (var p in SyntheticDrive.Event(1)) tracker.Update(p);
        var drive = SyntheticDrive.Event(3).ToList();
        var cut = drive.FindIndex(p => p.LapNumber == 1 && p.CurrentLap > 15f);
        SectorGaps? before = null;
        foreach (var p in drive.Take(cut))
        {
            tracker.Update(p);
            before = Shown(hold, tracker.State, now += Step);
        }
        Assert.Contains(true, before!.Held);
        // The box hides in a pause, as it always did: no finish to keep.
        for (var i = 0; i < SyntheticDrive.Rate; i++)
        {
            tracker.Update(SyntheticDrive.Menu(1));
            Assert.All(Shown(hold, tracker.State, now += Step).Gaps, g => Assert.Null(g));
            Assert.False(hold.KeepsFinish(now));
        }
        // Back in the race, the same gaps, the lap before's still held.
        tracker.Update(drive[cut]);
        var back = Shown(hold, tracker.State, now += Step);
        Assert.Equal(before.Held, back.Held);
        Assert.Equal(before.Current, back.Current);
        for (var k = 0; k < 3; k++)
        {
            Assert.Equal(before.Gaps[k].HasValue, back.Gaps[k].HasValue);
            if (before.Gaps[k].HasValue) Assert.InRange(back.Gaps[k]!.Value, before.Gaps[k]!.Value - 0.001f, before.Gaps[k]!.Value + 0.001f);
        }
    }

    [Fact]
    public void ThePacketWithoutTheClockAtEachLineDoesNotBlink()
    {
        // The game's own way (GameRace): one packet without the lap clock at each line, "race off" at the finish.
        var tracker = new LapTracker();
        var hold = new SectorGapsHold();
        var now = 0.0;
        SectorGaps? previous = null;
        foreach (var p in GameRace.Circuit(3, lap => 60f - lap))
        {
            tracker.Update(p);
            var shown = Shown(hold, tracker.State, now += Step);
            // The "race off" packets at the finish have no lap number.
            if (p.LapNumber < 2 && previous == null) continue;
            // From the second line on, the three are always there: a lap's summary, held or new, or the race's last.
            Assert.All(shown.Gaps, g => Assert.True(g < 0f, $"{g}"));
            if (previous != null && previous.Finished && shown.Finished)
                for (var k = 0; k < 3; k++) Assert.InRange(shown.Gaps[k]!.Value, previous.Gaps[k]!.Value - 0.02f, previous.Gaps[k]!.Value + 0.02f);
            previous = shown;
        }
        Assert.True(previous!.Finished);
    }
}
