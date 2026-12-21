using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;
using Xunit;

namespace ForzaPaddock.Core.Tests;

/// <summary>The one-strip HUD (2026-12-19): its options, which cells it shows, what goes first when narrow, and its gap.</summary>
public class HudStripTests
{
    private static readonly HudReading Circuit = new HudReading { InEvent = true, Circuit = true };
    private static readonly HudReading Sprint = new HudReading { InEvent = true, Circuit = false };

    [Fact]
    public void ItsOptionsHaveDefaultsAndComeBack()
    {
        var fresh = new BoxOptions();
        Assert.True(fresh.stripBest && fresh.stripDelta);
        Assert.False(fresh.stripTotal || fresh.stripLeft);

        // A file from before the strip takes the defaults.
        var old = Json.Read<BoxOptions>("{\"lapsBar\":false}")!;
        old.Clean();
        Assert.True(old.stripBest && old.stripDelta);
        Assert.False(old.stripTotal || old.stripLeft);

        var back = Json.Read<BoxOptions>(Json.Write(new BoxOptions { stripBest = false, stripDelta = false, stripTotal = true, stripLeft = true }))!;
        back.Clean();
        Assert.False(back.stripBest || back.stripDelta);
        Assert.True(back.stripTotal && back.stripLeft);
    }

    [Fact]
    public void ACircuitShowsWhatWasAskedForInOrder()
    {
        var all = new BoxOptions { stripTotal = true, stripLeft = true };
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now, HudStripCell.Best, HudStripCell.Delta }, HudStrip.Cells(new BoxOptions(), Circuit));
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now, HudStripCell.Best, HudStripCell.Delta, HudStripCell.Total, HudStripCell.Left }, HudStrip.Cells(all, Circuit));
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now }, HudStrip.Cells(new BoxOptions { stripBest = false, stripDelta = false }, Circuit));
    }

    [Fact]
    public void ASprintHasTheTargetInTheBestsPlaceAndNoSecondClock()
    {
        var options = new BoxOptions { stripTotal = true };
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now, HudStripCell.Best, HudStripCell.Delta }, HudStrip.Cells(options, Sprint));
        options.timesTarget = nameof(HudTarget.None);
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now, HudStripCell.Delta }, HudStrip.Cells(options, Sprint));
        // On a circuit the best is this event's own, whatever the target.
        Assert.Contains(HudStripCell.Best, HudStrip.Cells(options, Circuit));
    }

    [Fact]
    public void TheBestLeavesBeforeTheDeltaAndTheLapAndTheTimeStay()
    {
        var left = new List<HudStripCell>();
        var cells = HudStrip.Cells(new BoxOptions { stripTotal = true, stripLeft = true }, Circuit);
        while (HudStrip.Fewer(cells) is List<HudStripCell> fewer)
        {
            left.Add(cells.Except(fewer).Single());
            cells = fewer;
        }
        Assert.Equal(new[] { HudStripCell.Left, HudStripCell.Total, HudStripCell.Best, HudStripCell.Delta }, left);
        Assert.Equal(new[] { HudStripCell.Lap, HudStripCell.Now }, cells);
    }

    [Fact]
    public void TheGapIsTheMainDeltaTheBarDrawsBiggest()
    {
        var ruler = new DeltaMainRule(DeltaTop.CarBest, upperFirst: false, decimals: 2);
        var card = new DeltaMainRule(DeltaTop.CarBest, upperFirst: true, decimals: 2);
        var state = new DeltaState { InEvent = true, Session = new RefGap { Delta = 0.4f, Time = 90f } };
        Assert.Equal(0.4f, HudStrip.Gap(state, ruler)!.Delta);
        Assert.Equal(0.4f, HudStrip.Gap(state, card)!.Delta);
        Assert.Equal(DeltaRef.Session, HudStrip.Gap(state, card)!.Reference);
        state.CarBest = new RefGap { Delta = -0.2f, Time = 89f };
        // The classic bar draws the session best biggest; the card, the upper reference.
        Assert.Equal(0.4f, HudStrip.Gap(state, ruler)!.Delta);
        Assert.Equal(-0.2f, HudStrip.Gap(state, card)!.Delta);
        Assert.Equal(DeltaRef.CarBest, HudStrip.Gap(state, card)!.Reference);
        Assert.Null(HudStrip.Gap(new DeltaState(), ruler));
    }

    [Theory]
    [InlineData(0.214f, 3, "+0.214")]
    [InlineData(-9.994f, 3, "−9.994")]
    [InlineData(-9.996f, 3, "−10.00")]
    [InlineData(12.345f, 2, "+12.3")]
    [InlineData(123.4f, 3, "+123.4")]
    [InlineData(123.4f, 2, "+123")]
    public void ABigGapLosesDecimalsSoItKeepsItsWidth(float gap, int decimals, string text) =>
        Assert.Equal(text, DeltaText.Gap(gap, HudStrip.GapDecimals(gap, decimals)));

    [Fact]
    public void TheFiguresAreAsBigAsTheRoomAllows()
    {
        var units = new[] { 1f, 4f };
        var labels = new[] { 30f, 10f };
        // Room to spare: the height decides.
        Assert.Equal(20f, HudStrip.Fit(units, labels, 500f, 10f, 20f));
        // 30 (the label holds the first cell) + 10 + 4 × 15 = 100.
        Assert.Equal(15f, HudStrip.Fit(units, labels, 100f, 10f, 20f), 2);
        // Not even the labels fit.
        Assert.Equal(0f, HudStrip.Fit(units, labels, 45f, 10f, 20f));
        Assert.Equal(0f, HudStrip.Fit(units, labels, 500f, 10f, -3f));
    }
}
