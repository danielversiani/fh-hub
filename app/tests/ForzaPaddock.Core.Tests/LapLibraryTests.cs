using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public sealed class LapLibraryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fp-laps-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    /// <summary>A lap as the list knows it. Starts as in the owner's laps of 2026-11-27.</summary>
    private static LapInfo Info(string file, string at, double x, double z, double time = 31.5, int car = 1173, int cls = 3, double metres = 0, bool isLap = true, bool favorite = false) =>
        new LapInfo
        {
            file = file, recordedAt = at, carOrdinal = car, carClass = cls, isLap = isLap, time = time,
            distance = 5950, startX = x, startZ = z, metres = metres, favorite = favorite,
        };

    private static RecordedLap Lap(int second, float time, float x = -1844, float z = 1572, int car = 1173, int cls = 3) => new RecordedLap
    {
        RecordedAt = $"2026-11-30T{10 + second / 3600:00}:{second / 60 % 60:00}:{second % 60:00}.0000000Z",
        CarOrdinal = car,
        CarClass = cls,
        IsLap = true,
        Time = time,
        Distance = 5950,
        Metres = 1082,
        Samples = { new float[] { 0, 0, x, 0, z }, new float[] { 2, 0.1f, x + 2, 0, z } },
    };

    // The same cases as src/telemetry3d/lap.test.ts: the list and the 3D analysis name the same tracks.
    [Fact]
    public void GroupsByTrackLikeThe3DAnalysis()
    {
        var short1 = Info("a", "2026-11-27T14:49:15Z", -1844, 1572, metres: 1082);
        var short2 = Info("b", "2026-11-27T14:51:53Z", -1845, 1572, car: 3978);
        var long1 = Info("c", "2026-11-27T14:38:56Z", 2441, -3060, time: 140.9, metres: 7166);

        Assert.True(LapLibrary.SameTrack(short1, short2));
        Assert.False(LapLibrary.SameTrack(short1, long1));

        var tracks = LapLibrary.Tracks(new[] { short1, long1, short2 });
        Assert.Equal(new[] { 2, 1 }, tracks.Select(t => t.Number));
        Assert.Equal(new[] { "b", "a" }, tracks[0].Laps.Select(l => l.file));
        Assert.Equal(1082, tracks[0].Metres);
        Assert.Equal(7166, tracks[1].Metres);
    }

    [Fact]
    public void NumbersCircuitsAndSprintsApart()
    {
        var tracks = LapLibrary.Tracks(new[]
        {
            Info("lap", "2026-11-27T10:00:00Z", 0, 0),
            Info("run", "2026-11-27T11:00:00Z", 0, 0, isLap: false),
        });
        Assert.Equal(new[] { (1, false), (1, true) }, tracks.Select(t => (t.Number, t.IsLap)));
    }

    [Fact]
    public void BestIsPerCarClassAndTrack()
    {
        var laps = new[]
        {
            Info("slow", "2026-11-27T10:00:00Z", 0, 0, time: 60),
            Info("fast", "2026-11-27T10:01:00Z", 0, 0, time: 58),
            Info("same time, later", "2026-11-27T10:02:00Z", 0, 0, time: 58),
            Info("other class", "2026-11-27T10:03:00Z", 0, 0, time: 70, cls: 2),
            Info("other car", "2026-11-27T10:04:00Z", 0, 0, time: 80, car: 412),
            Info("other track", "2026-11-27T10:05:00Z", 900, 0, time: 90),
        };
        Assert.Equal(new[] { "fast", "other car", "other class", "other track" }, LapLibrary.Best(laps).OrderBy(f => f, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(true, true, new[] { "plain" })]
    [InlineData(true, false, new[] { "best", "plain" })]
    [InlineData(false, true, new[] { "favourite", "plain" })]
    [InlineData(false, false, new[] { "best", "favourite", "plain" })]
    public void ACleanUpKeepsWhatThePlayerChose(bool keepFavorites, bool keepBest, string[] gone)
    {
        var laps = new[]
        {
            Info("best", "2026-11-27T10:00:00Z", 0, 0, time: 58),
            Info("favourite", "2026-11-27T10:01:00Z", 0, 0, time: 61, favorite: true),
            Info("plain", "2026-11-27T10:02:00Z", 0, 0, time: 60),
        };
        Assert.Equal(gone, LapLibrary.ToDelete(laps, keepFavorites, keepBest).Select(l => l.file).OrderBy(f => f, StringComparer.Ordinal));
    }

    [Fact]
    public void NoLapIsDeletedByRecordingMore()
    {
        var store = new LapStore(_folder);
        for (var i = 0; i < 260; i++) store.Save(Lap(i, 60 + i / 100f));
        var laps = store.List();
        Assert.Equal(260, laps.Count);
        Assert.StartsWith("20261130-100419", laps[0].file);
        Assert.All(laps, l => Assert.True(l.Bytes > 0));
    }

    [Fact]
    public void FavouritesStayWithTheFolder()
    {
        var store = new LapStore(_folder);
        store.Save(Lap(0, 60));
        store.Save(Lap(1, 59));
        var changes = 0;
        store.Changed += () => changes++;
        var old = store.List()[1].file;
        Assert.True(store.SetFavorite(old, true));
        Assert.True(store.SetFavorite(old, true));
        Assert.Equal(1, changes);

        var again = new LapStore(_folder);
        Assert.Equal(new[] { false, true }, again.List().Select(l => l.favorite));
        Assert.True(again.SetFavorite(old, false));
        Assert.DoesNotContain(new LapStore(_folder).List(), l => l.favorite);
    }

    [Fact]
    public void DeletingALapForgetsItsMark()
    {
        var store = new LapStore(_folder);
        store.Save(Lap(0, 60));
        store.Save(Lap(1, 59));
        var file = store.List()[0].file;
        store.SetFavorite(file, true);
        Assert.Equal(1, store.Delete(new[] { file, file }));
        Assert.Single(store.List());
        Assert.DoesNotContain(file, File.ReadAllText(Path.Combine(_folder, "favorites.json")));
        Assert.False(store.SetFavorite(file, true));
    }

    [Fact]
    public void OnlyItsOwnFilesAreReadMarkedOrDeleted()
    {
        var store = new LapStore(_folder);
        store.Save(Lap(0, 60));
        var other = Path.Combine(_folder, "notes.json");
        File.WriteAllText(other, "{}");
        var file = store.List()[0].file;
        Assert.Equal(0, store.Delete(new[] { "notes.json", "..\\" + file, Path.Combine(_folder, file) }));
        Assert.Null(store.Read("notes.json"));
        Assert.Null(store.Read(Path.Combine(_folder, file)));
        Assert.False(store.SetFavorite("notes.json", true));
        Assert.True(File.Exists(other));
        Assert.NotNull(store.Read(file));
    }

    [Fact]
    public void AListOfFavouritesThatCannotBeReadIsNeverWrittenOver()
    {
        var store = new LapStore(_folder);
        store.Save(Lap(0, 60));
        var path = Path.Combine(_folder, "favorites.json");
        File.WriteAllText(path, "[\"half a fi");
        Assert.False(new LapStore(_folder).FavoritesKnown);
        var again = new LapStore(_folder);
        Assert.False(again.SetFavorite(again.List()[0].file, true));
        Assert.Equal("[\"half a fi", File.ReadAllText(path));
        File.Delete(path);
        Assert.True(again.FavoritesKnown);
    }

    [Fact]
    public void ACleanUpOnRealFilesKeepsFavouritesAndBestLaps()
    {
        var store = new LapStore(_folder);
        store.Save(Lap(0, 60));
        store.Save(Lap(1, 58));
        store.Save(Lap(2, 61));
        store.Save(Lap(3, 90, x: 3000));
        var slowest = store.List().Single(l => l.time == 61).file;
        store.SetFavorite(slowest, true);
        var gone = LapLibrary.ToDelete(store.List(), keepFavorites: true, keepBest: true);
        Assert.Equal(1, store.Delete(gone.Select(l => l.file)));
        Assert.Equal(new[] { 90.0, 61.0, 58.0 }, new LapStore(_folder).List().Select(l => l.time));
        Assert.True(store.List().Single(l => l.file == slowest).favorite);
    }
}
