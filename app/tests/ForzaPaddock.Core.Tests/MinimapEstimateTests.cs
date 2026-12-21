using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The minimap's times (the sweep of 2026-12-20): the main delta's estimate whatever ghost the radar shows, and sprint wording.</summary>
public class MinimapEstimateTests
{
    [Fact]
    public void The_estimate_is_the_main_deltas_whatever_the_radars_ghost()
    {
        var tracker = new LapTracker();
        var checkedFrames = 0;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || s.Session == null || s.Previous == null) continue;
            foreach (var top in new[] { DeltaTop.CarBest, DeltaTop.Previous, DeltaTop.None })
            {
                var classic = new DeltaMainRule(top, upperFirst: false, decimals: 2);
                // The radar shows the previous lap's ghost: the estimate stays the bar's (the session best's time plus the gap).
                var map = MinimapReading.From(s, GhostRef.Previous, main: classic);
                Assert.Equal(DeltaBarReading.From(s, top).Estimate!.Value, map.Estimate!.Value, 3);
                Assert.Equal(s.Session.Delta, map.EstimateGap);
                Assert.Equal(DeltaRef.Session, map.EstimateRef);
                // A card bar puts its upper reference first: so does the estimate.
                var card = MinimapReading.From(s, GhostRef.Session, main: new DeltaMainRule(top, upperFirst: true, decimals: 2));
                var main = new DeltaMainRule(top, true, 2).Pick(s)!;
                Assert.Equal(main.Delta, card.EstimateGap);
                Assert.Equal(main.Reference, card.EstimateRef);
            }
            checkedFrames++;
        }
        Assert.True(checkedFrames > 100);
    }

    [Fact]
    public void Before_any_session_best_the_estimate_is_the_upper_references()
    {
        var s = new DeltaState
        {
            InEvent = true,
            LapTime = 30f,
            CarBest = new RefGap { Time = 60f, Delta = -0.4f, IsLap = true },
            Previous = new RefGap { Time = 61f, Delta = 0.7f, IsLap = true },
        };
        var map = MinimapReading.From(s, GhostRef.Session, main: new DeltaMainRule(DeltaTop.Previous, false, 2));
        Assert.Equal(61.7f, map.Estimate!.Value, 3);
        Assert.Equal(0.7f, map.EstimateGap!.Value, 3);
        Assert.Equal(DeltaRef.Previous, map.EstimateRef);
        var none = MinimapReading.From(new DeltaState { InEvent = true, LapTime = 3f }, GhostRef.Session);
        Assert.Null(none.Estimate);
        Assert.Null(none.EstimateGap);
        Assert.Null(none.EstimateRef);
    }

    [Fact]
    public void A_circuit_and_a_sprint_are_told_apart()
    {
        var tracker = new LapTracker();
        bool? circuit = null;
        foreach (var p in SyntheticDrive.Event(2))
        {
            tracker.Update(p);
            if (tracker.State.InEvent && p.LapNumber == 1) circuit = MinimapReading.From(tracker.State, GhostRef.Session).Circuit;
        }
        Assert.True(circuit);

        // Two runs of the same sprint: the second knows the first, a whole run.
        var sprint = new LapTracker();
        bool? second = null;
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 6200f).Concat(SyntheticDrive.Event(0, sprintMeters: 6200f, startClockMs: 900000)))
        {
            sprint.Update(p);
            var s = sprint.State;
            if (s.InEvent && s.WholeRoute != null) second = MinimapReading.From(s, GhostRef.Session).Circuit;
        }
        Assert.False(second);
        Assert.True(MinimapDemo.At(12.0, GhostRef.Session).Circuit);
    }
}
