using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class SharedLapTests
{
    /// <summary>A finished lap as the app records it, from a made-up drive.</summary>
    private static RecordedLap Recorded(int carOrdinal = 99, int carClass = 4, float paceFactor = 1.05f)
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l =>
        {
            if (l.IsLap && lap == null) lap = l;
        };
        foreach (var p in SyntheticDrive.Event(2, carOrdinal: carOrdinal, carClass: carClass, paceFactor: paceFactor)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        Assert.NotNull(lap);
        return lap!;
    }

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "fp-imported-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void An_exported_lap_comes_back_the_same_with_its_drivers_name()
    {
        var lap = Recorded();
        var text = SharedLap.Write(lap, "  Fulano\r\n ", "0.1.1-beta.2");
        var back = SharedLap.Read(text, out var driver, out var problem);
        Assert.Equal(SharedLap.Problem.None, problem);
        Assert.NotNull(back);
        Assert.Equal("Fulano", driver);
        Assert.Equal(lap.Time, back!.Time);
        Assert.Equal(lap.Samples.Count, back.Samples.Count);
        Assert.Equal(lap.FileName(), back.FileName());
        Assert.False(back.IsBest);
    }

    [Fact]
    public void Files_that_are_not_laps_or_are_damaged_are_turned_away()
    {
        var lap = Recorded();
        Assert.Null(SharedLap.Read("not json at all", out _, out var p1));
        Assert.Equal(SharedLap.Problem.NotALap, p1);
        Assert.Null(SharedLap.Read(Json.Write(lap), out _, out var p2));
        Assert.Equal(SharedLap.Problem.NotALap, p2);

        var newer = new SharedLap { version = 2, lap = lap };
        Assert.Null(SharedLap.Read(Json.Write(newer), out _, out var p3));
        Assert.Equal(SharedLap.Problem.Newer, p3);

        // A row shorter than the columns.
        var shortRow = Json.Read<RecordedLap>(Json.Write(lap))!;
        shortRow.Samples[5] = new float[3];
        Assert.Null(SharedLap.Read(SharedLap.Write(shortRow, "", ""), out _, out var p4));
        Assert.Equal(SharedLap.Problem.Damaged, p4);

        // Time going back.
        var back = Json.Read<RecordedLap>(Json.Write(lap))!;
        back.Samples[20][1] = back.Samples[10][1] - 1f;
        Assert.Null(SharedLap.Read(SharedLap.Write(back, "", ""), out _, out var p5));
        Assert.Equal(SharedLap.Problem.Damaged, p5);

        // The columns the app needs first, in their place.
        var columns = Json.Read<RecordedLap>(Json.Write(lap))!;
        (columns.Channels[2], columns.Channels[4]) = (columns.Channels[4], columns.Channels[2]);
        Assert.Null(SharedLap.Read(SharedLap.Write(columns, "", ""), out _, out var p6));
        Assert.Equal(SharedLap.Problem.Damaged, p6);
    }

    [Fact]
    public void A_long_name_is_cut_and_control_characters_go()
    {
        Assert.Equal(SharedLap.MaxDriver, SharedLap.CleanName(new string('a', 100)).Length);
        Assert.Equal("ab", SharedLap.CleanName("a\u0007b"));
        Assert.Equal("", SharedLap.CleanName(null));
    }

    [Fact]
    public void Imported_laps_are_kept_apart_listed_with_their_driver_and_deleted()
    {
        var folder = TempFolder();
        try
        {
            var imported = new ImportedLaps(folder);
            var lap = Recorded();
            var text = SharedLap.Write(lap, "Fulano", "");
            var file = imported.Add(text, out var problem);
            Assert.Equal(SharedLap.Problem.None, problem);
            Assert.Equal(lap.FileName(), file);
            Assert.Null(imported.Add(text, out var again));
            Assert.Equal(SharedLap.Problem.AlreadyThere, again);

            var info = Assert.Single(imported.List());
            Assert.True(info.imported);
            Assert.Equal("Fulano", info.by);
            // A new list of the same folder reads the names from its file.
            Assert.Equal("Fulano", new ImportedLaps(folder).Driver(file!));

            var reference = Assert.Single(imported.References());
            Assert.Equal("Fulano", reference.Driver);
            Assert.Equal("99/4", reference.CarKey);

            Assert.True(ImportedLaps.IsId(ImportedLaps.Id(file!), out var back));
            Assert.Equal(file, back);
            Assert.False(ImportedLaps.IsId(file!, out _));

            Assert.Equal(1, imported.Delete(new[] { file! }));
            Assert.Empty(imported.List());
            Assert.Equal("", new ImportedLaps(folder).Driver(file!));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_file_too_big_is_not_read()
    {
        var folder = TempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "big" + SharedLap.Extension);
            using (var f = File.Create(path)) f.SetLength(SharedLap.MaxBytes + 1);
            var imported = new ImportedLaps(Path.Combine(folder, "laps"));
            Assert.Null(imported.Import(path, out var problem));
            Assert.Equal(SharedLap.Problem.TooBig, problem);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_delta_bar_compares_with_another_players_lap_of_the_same_class_first()
    {
        // Two players' laps of the route: a fast one in a higher class, a slower one in this class.
        var fastOtherClass = SharedLap.Reference(Recorded(carOrdinal: 50, carClass: 6, paceFactor: 1.3f), "Rápido");
        var sameClass = SharedLap.Reference(Recorded(carOrdinal: 99, carClass: 4, paceFactor: 1.05f), "Fulano");
        var tracker = new LapTracker();
        tracker.SetImported(new[] { fastOtherClass, sameClass });

        DeltaState? late = null;
        foreach (var p in SyntheticDrive.Event(1, carOrdinal: 247, carClass: 4).Take(2000))
        {
            tracker.Update(p);
            if (tracker.State.InEvent) late = tracker.State;
        }
        Assert.NotNull(late);
        Assert.Null(late!.CarBest);
        Assert.NotNull(late.Imported);
        Assert.Equal("Fulano", late.Imported!.Source!.Driver);
        // The imported lap is quicker (pace × 1.05): this lap is behind it.
        Assert.True(late.Imported.Delta > 0.2f, $"imported delta {late.Imported.Delta}");

        // In a class nobody imported, the fastest lap of any class.
        var other = new LapTracker();
        other.SetImported(new[] { fastOtherClass, sameClass });
        DeltaState? lateOther = null;
        foreach (var p in SyntheticDrive.Event(1, carOrdinal: 247, carClass: 2).Take(2000))
        {
            other.Update(p);
            if (other.State.InEvent) lateOther = other.State;
        }
        Assert.Equal("Rápido", lateOther!.Imported!.Source!.Driver);
    }
}
