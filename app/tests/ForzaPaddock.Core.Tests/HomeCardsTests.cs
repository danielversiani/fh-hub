using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>What the Home's cards say: the boxes' shared look in one click, and the last lap (2026-12-19).</summary>
public sealed class HomeCardsTests
{
    [Fact]
    public void TheSwitchChangesEveryBoxThatFollows()
    {
        var boxes = BoxStyle.Standard();
        Assert.False(boxes.ForBox(BoxKind.Radar).IsCards);
        SharedLook.Set(boxes, BoxLookStyle.Cards);
        Assert.True(boxes.ForBox(BoxKind.Radar).IsCards);
        Assert.Empty(SharedLook.Others(boxes));
        SharedLook.Set(boxes, BoxLookStyle.Classic);
        Assert.False(boxes.ForBox(BoxKind.Radar).IsCards);
    }

    [Fact]
    public void ABoxWithItsOwnLookKeepsItAndIsNamed()
    {
        var boxes = BoxStyle.Standard();
        boxes.SetLook(BoxKind.Car, own => { own.look = nameof(BoxLookStyle.Classic); own.font = "Arial"; });
        // Its own look is the shared one for now: nothing to say.
        Assert.Empty(SharedLook.Others(boxes));
        SharedLook.Set(boxes, BoxLookStyle.Cards);
        Assert.Equal(new[] { BoxKind.Car }, SharedLook.Others(boxes));
        Assert.False(boxes.ForBox(BoxKind.Car).IsCards);

        SharedLook.MakeAllFollow(boxes);
        Assert.Empty(SharedLook.Others(boxes));
        Assert.True(boxes.ForBox(BoxKind.Car).IsCards);
        // The rest of what the box has of its own stays.
        Assert.Equal("Arial", boxes.LookOf(BoxKind.Car)!.font);
    }

    [Fact]
    public void BoxesLeftOutByTheirOwnOptionsAreNamedAndCanComeAlong()
    {
        var boxes = BoxStyle.Standard();
        var options = new BoxOptions { timesLook = nameof(HudLook.Legacy) };
        var delta = new DeltaBarDesign { model = nameof(DeltaModel.Fill), modelPicked = true };
        // Beside classic boxes neither stands out.
        Assert.Empty(SharedLook.Others(boxes, options, delta));
        SharedLook.Set(boxes, BoxLookStyle.Cards);
        Assert.Equal(new[] { BoxKind.Times, BoxKind.Delta }.OrderBy(k => k), SharedLook.Others(boxes, options, delta).OrderBy(k => k));

        SharedLook.MakeAllFollow(boxes, options, delta);
        Assert.Empty(SharedLook.Others(boxes, options, delta));
        Assert.Equal(HudLook.Paddock, options.TimesLook);
        Assert.Equal(DeltaModel.Card, delta.ForBoxes(boxes).Model);
        // His model waits for the classic look.
        Assert.Equal(DeltaModel.Fill, delta.Model);

        // A card picked by hand stands out beside classic boxes; back with them it is the shipped ruler.
        delta = new DeltaBarDesign { model = nameof(DeltaModel.CardWide), modelPicked = true };
        Assert.Empty(SharedLook.Others(boxes, options, delta));
        SharedLook.Set(boxes, BoxLookStyle.Classic);
        options.lapsLook = nameof(HudLook.Legacy);
        Assert.Equal(new[] { BoxKind.Delta }, SharedLook.Others(boxes, options, delta));
        SharedLook.MakeAllFollow(boxes, options, delta);
        Assert.Equal(DeltaModel.Ruler, delta.ForBoxes(boxes).Model);
        // The game-like look is a classic one: left alone here.
        Assert.Equal(HudLook.Legacy, options.LapsLook);
    }

    private static LapInfo Info(string file, int minute, double time, int car = 1, int cls = 4, double x = 0) => new LapInfo
    {
        file = file, recordedAt = $"2026-12-19T10:{minute:00}:00Z", carOrdinal = car, carClass = cls, isLap = true, time = time, distance = 5950, startX = x,
    };

    [Fact]
    public void ALapIsComparedWithTheBestBeforeItOfTheSameCarAndTrack()
    {
        var last = Info("last", 30, 90);
        var laps = new[] { last, Info("a", 1, 92), Info("b", 2, 91), Info("later", 40, 80), Info("other car", 3, 70, car: 2), Info("other class", 4, 70, cls: 3), Info("other track", 5, 70, x: 900) };
        Assert.Equal("b", LapGlance.BestBefore(last, laps)!.file);
        Assert.Null(LapGlance.BestBefore(laps[1], laps));
    }

    [Fact]
    public void ACarsBestLapIsOnTheTrackItWasDrivenOnLast()
    {
        var laps = new[] { Info("old track", 1, 60, x: 900), Info("a", 2, 92), Info("b", 3, 91), Info("c", 4, 95), Info("another", 5, 10, car: 2) };
        Assert.Equal("b", LapGlance.BestOf(1, laps)!.file);
        Assert.Null(LapGlance.BestOf(3, laps));
    }

    [Fact]
    public void TheSectorsAreThirdsOfTheLap()
    {
        var lap = new RecordedLap { Time = 90, Distance = 300, Samples = { new float[] { 0, 0 }, new float[] { 100, 32 }, new float[] { 200, 62 }, new float[] { 299, 89.7f } } };
        Assert.Equal(new[] { 32f, 30f, 28f }, LapGlance.Sectors(lap)!);
        lap.Samples.RemoveRange(2, 2);
        Assert.Null(LapGlance.Sectors(lap));
        Assert.Null(LapGlance.Sectors(null));
    }

    [Fact]
    public void TheBestSectorIsTheOneThatGainedMost()
    {
        Assert.Equal(1, LapGlance.BestSector(new[] { 31f, 29f, 30f }, new[] { 31.2f, 30f, 29f }));
        Assert.Equal(-1, LapGlance.BestSector(new[] { 31f, 29f, 30f }, new[] { 30f, 28f, 30f }));
        Assert.Equal(-1, LapGlance.BestSector(new[] { 31f, 29f, 30f }, null));
    }
}
