using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The lap files say whether a rewind took the car back (ADR-0036, item 8), and the tracker says when a finish is taken back.</summary>
public class RewindMarkTests
{
    private static void Feed(LapTracker tracker, IEnumerable<Packet> packets)
    {
        foreach (var p in packets) tracker.Update(p);
    }

    private static void Pause(LapTracker tracker, int seconds = 2)
    {
        for (var i = 0; i < seconds * SyntheticDrive.Rate; i++) tracker.Update(SyntheticDrive.Menu(1));
    }

    [Fact]
    public void A_clean_lap_says_no_rewind()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        Feed(tracker, SyntheticDrive.Event(2));
        Feed(tracker, SyntheticDrive.FreeRoam(12));
        Assert.Equal(2, laps.Count);
        Assert.All(laps, l => Assert.False(l.Rewound));
    }

    [Fact]
    public void A_lap_with_a_rewind_in_it_says_so()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        var packets = SyntheticDrive.Event(2, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.LapNumber == 1) + 600;
        Feed(tracker, packets.Take(mid));
        Pause(tracker);
        Feed(tracker, packets.Skip(mid - 4 * SyntheticDrive.Rate));

        Assert.Equal(2, laps.Count);
        Assert.False(laps[0].Rewound);
        Assert.True(laps[1].Rewound);
    }

    [Fact]
    public void A_rewind_across_the_line_takes_that_finish_back_once_and_gives_the_lap_again_marked()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        var taken = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        tracker.LapTakenBack += taken.Add;
        var packets = SyntheticDrive.Event(3, paceGain: 0f).ToList();
        var line = packets.FindIndex(p => p.LapNumber == 2);
        Feed(tracker, packets.Take(line + 2 * SyntheticDrive.Rate));
        Assert.Equal(2, laps.Count);
        var first = laps[1];
        Assert.False(first.Rewound);
        Assert.Empty(taken);

        Pause(tracker);
        Feed(tracker, packets.Skip(line - 3 * SyntheticDrive.Rate).Take(3 * SyntheticDrive.Rate));
        var back = Assert.Single(taken);
        Assert.Same(first, back);

        // Over the line again: the lap is given again, marked; nothing else is taken back.
        Feed(tracker, packets.Skip(line).Take(SyntheticDrive.Rate));
        Assert.Equal(3, laps.Count);
        Assert.True(laps[2].Rewound);
        Assert.Equal(first.LapNumber, laps[2].LapNumber);
        Assert.Single(taken);
    }

    [Fact]
    public void A_rewind_in_the_lap_after_the_line_takes_nothing_back()
    {
        var tracker = new LapTracker();
        var taken = new List<RecordedLap>();
        tracker.LapTakenBack += taken.Add;
        var packets = SyntheticDrive.Event(3, paceGain: 0f).ToList();
        var line = packets.FindIndex(p => p.LapNumber == 2);
        Feed(tracker, packets.Take(line + 20 * SyntheticDrive.Rate));
        Pause(tracker);
        Feed(tracker, packets.Skip(line + 10 * SyntheticDrive.Rate));
        Assert.Empty(taken);
    }

    [Fact]
    public void Old_files_read_without_the_mark_and_new_ones_keep_it_on_the_same_version()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l => lap ??= l;
        Feed(tracker, SyntheticDrive.Event(2));
        Feed(tracker, SyntheticDrive.FreeRoam(12));
        Assert.NotNull(lap);
        Assert.Equal(2, lap!.Version);

        // A file from before 2026-12-13: no field at all.
        lap.Rewound = null;
        var old = Json.Write(lap);
        Assert.DoesNotContain("Rewound", old);
        Assert.Null(Json.Read<RecordedLap>(old)!.Rewound);

        lap.Rewound = false;
        var clean = Json.Write(lap, indent: false);
        Assert.Contains("\"Rewound\":false", clean.Replace(" ", ""));
        Assert.False(Json.Read<RecordedLap>(clean)!.Rewound);

        lap.Rewound = true;
        var text = SharedLap.Write(lap, "", "test");
        var back = SharedLap.Read(text, out _, out var problem);
        Assert.Equal(SharedLap.Problem.None, problem);
        Assert.True(back!.Rewound);
        Assert.Equal(2, back.Version);
        Assert.Equal(lap.FileName(), back.FileName());
    }
}
