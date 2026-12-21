using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The delta bar's card models (2026-12-19): what they show, when the bar becomes a card by itself, and the sectors' gaps.</summary>
public class DeltaCardTests
{
    private static BoxStyle Cards(Action<BoxStyle>? change = null)
    {
        var style = BoxStyle.Standard();
        style.look = nameof(BoxLookStyle.Cards);
        change?.Invoke(style);
        style.Clean();
        return style;
    }

    [Fact]
    public void TheCardsHaveTheDemosShapeAndTheirOwnFrame()
    {
        var d = new DeltaBarDesign { model = nameof(DeltaModel.Card) };
        Assert.Equal(440f, d.CanvasWidth);
        Assert.Equal(123f, d.Height);
        Assert.True(d.Box.IsCards);
        Assert.Equal(BoxFill.Box, d.Box.Fill);
        Assert.False(d.ShowsEstimate);
        d.cardEstimate = true;
        Assert.True(d.ShowsEstimate);
        Assert.True(d.Height > 123f);

        d.model = nameof(DeltaModel.CardWide);
        Assert.Equal(694f, d.CanvasWidth);
        Assert.Equal(118f, d.Height);

        // The card's frame changed: the other models' box stays none.
        d.Box.opacity = 0.4f;
        d.model = nameof(DeltaModel.Ruler);
        Assert.Equal(BoxFill.None, d.Box.Fill);
        Assert.True(d.ShowsEstimate);
        d.model = nameof(DeltaModel.Card);
        Assert.Equal(0.4f, d.Box.opacity);
    }

    [Fact]
    public void AnUntouchedBarIsACardWhileTheBoxesAre()
    {
        var d = new DeltaBarDesign();
        Assert.Same(d, d.ForBoxes(BoxStyle.Standard()));
        Assert.Same(d, d.ForBoxes(null));

        var boxes = Cards(s => s.SetBackground(BoxKind.Delta, 0.5f));
        var shown = d.ForBoxes(boxes);
        Assert.Equal(DeltaModel.Card, shown.Model);
        Assert.Equal(0.5f, shown.Box.opacity);
        // The kept design is still the owner's ruler: the classic look brings it back.
        Assert.Equal(DeltaModel.Ruler, d.Model);

        // Only this box kept classic, or only this one a card.
        boxes.SetLook(BoxKind.Delta, l => l.look = nameof(BoxLookStyle.Classic));
        Assert.Same(d, d.ForBoxes(boxes));
        var own = BoxStyle.Standard();
        own.SetLook(BoxKind.Delta, l => l.look = nameof(BoxLookStyle.Cards));
        Assert.Equal(DeltaModel.Card, d.ForBoxes(own).Model);
    }

    [Fact]
    public void WhatTheBarMeasuresAndTheColourBlindColoursDoNotCountAsADesign()
    {
        var d = new DeltaBarDesign { top = nameof(DeltaTop.Previous), range = 1f, decimals = 3 };
        ColourBlindPalette.Apply(d);
        var shown = d.ForBoxes(Cards());
        Assert.Equal(DeltaModel.Card, shown.Model);
        Assert.Equal(DeltaTop.Previous, shown.Top);
        Assert.Equal(1f, shown.range);
        Assert.Equal(3, shown.decimals);
        Assert.Equal(ColourBlindPalette.Faster, shown.fasterColour);
    }

    [Fact]
    public void TheAutomaticCardsFrameIsFilledLikeTheBoxes()
    {
        var d = new DeltaBarDesign();
        Assert.Equal(BoxFill.None, d.ForBoxes(Cards(s => s.fill = nameof(BoxFill.None))).Box.Fill);
        Assert.Equal(BoxFill.Shadow, d.ForBoxes(Cards(s => s.fill = nameof(BoxFill.Shadow))).Box.Fill);
        Assert.Equal(BoxFill.Box, d.ForBoxes(Cards()).Box.Fill);
    }

    [Fact]
    public void ABarWithHisColoursIsTheCardInThemUntilHePicksAModel()
    {
        foreach (var change in new Action<DeltaBarDesign>[]
                 {
                     d => d.glow = 0.2f,
                     d => d.fasterColour = "#FF00FF00",
                     d => d.showEstimate = false,
                     d => d.Box.fill = nameof(BoxFill.Box),
                     // From before the cards: nothing says it was picked, and it comes back with the classic look.
                     d => d.model = nameof(DeltaModel.Fill),
                 })
        {
            var d = new DeltaBarDesign();
            change(d);
            d.Clean();
            var before = Json.Write(d);
            var shown = d.ForBoxes(Cards());
            Assert.Equal(DeltaModel.Card, shown.Model);
            Assert.Equal(d.fasterColour, shown.fasterColour);
            Assert.Equal(before, Json.Write(d));
            Assert.Same(d, d.ForBoxes(BoxStyle.Standard()));
            d.modelPicked = true;
            Assert.Same(d, d.ForBoxes(Cards()));
        }
    }

    [Fact]
    public void OnlyPickingAModelOnTheAutomaticCardPinsIt()
    {
        var boxes = Cards(s => s.SetBackground(BoxKind.Delta, 0.7f));
        var d = new DeltaBarDesign();
        var shown = d.ForBoxes(boxes);
        shown.range = 5f;
        shown.slowerColour = "#FF112233";
        shown.cardEstimate = true;
        d.TakeEdit(shown, boxes);
        Assert.Equal(5f, d.range);
        Assert.Equal("#FF112233", d.slowerColour);
        Assert.Equal(DeltaModel.Ruler, d.Model);
        Assert.False(d.modelPicked);
        // The classic look brings the ruler back; the cards, the card with all he changed.
        Assert.Same(d, d.ForBoxes(BoxStyle.Standard()));
        shown = d.ForBoxes(boxes);
        Assert.Equal(DeltaModel.Card, shown.Model);
        Assert.Equal("#FF112233", shown.slowerColour);
        Assert.True(shown.cardEstimate);
        // The frame was not touched: it still follows the boxes'.
        boxes.SetBackground(BoxKind.Delta, 0.4f);
        Assert.Equal(0.4f, d.ForBoxes(boxes).Box.opacity);

        // The frame, changed in place: his from then on, still only while the boxes are cards.
        shown = d.ForBoxes(boxes);
        shown.Box.opacity = 0.3f;
        d.TakeEdit(shown, boxes);
        boxes.SetBackground(BoxKind.Delta, 0.9f);
        Assert.Equal(0.3f, d.ForBoxes(boxes).Box.opacity);
        Assert.Equal(DeltaModel.Ruler, d.Model);
        Assert.Equal(BoxFill.None, d.Box.Fill);

        // The card picked by hand stays beside the classic boxes, with the frame he saw.
        d = new DeltaBarDesign();
        shown = d.ForBoxes(boxes);
        shown.modelPicked = true;
        d.TakeEdit(shown, boxes);
        Assert.Same(d, d.ForBoxes(BoxStyle.Standard()));
        Assert.Equal(DeltaModel.Card, d.Model);
        Assert.Equal(0.9f, d.Box.opacity);

        // The ruler picked by hand: it stays beside the cards, with its own estimate and no box.
        d = new DeltaBarDesign();
        shown = d.ForBoxes(boxes);
        shown.model = nameof(DeltaModel.Ruler);
        shown.modelPicked = true;
        d.TakeEdit(shown, boxes);
        Assert.Same(d, d.ForBoxes(boxes));
        Assert.Equal(DeltaModel.Ruler, d.Model);
        Assert.True(d.ShowsEstimate);
        Assert.Equal(BoxFill.None, d.Box.Fill);
        Assert.Equal(new DeltaBarDesign().cardBox!.opacity, d.cardBox!.opacity);
    }

    [Fact]
    public void TheCardInTheBarsPlaceKeepsItsHeightAndItsPlace()
    {
        var d = new DeltaBarDesign();
        Assert.Equal(1.0, DeltaCardPlace.Share(d, d));
        var shown = d.ForBoxes(Cards());
        var share = DeltaCardPlace.Share(d, shown);
        // As tall as the ruler, and the demo's size (440 px of 1920) at the default place, 30% of the width.
        Assert.Equal(d.Aspect, share * shown.Aspect, 3);
        Assert.InRange(0.30 * share * 1920, 420, 460);
        // A bar with few rows is very low: never less than the least share; one lower than the card's shape takes it all.
        d.showNames = d.showEstimate = false;
        Assert.Equal(DeltaCardPlace.MinShare, DeltaCardPlace.Share(d, d.ForBoxes(Cards())));
        d.model = nameof(DeltaModel.Compact);
        d.showEstimate = true;
        Assert.Equal(1.0, DeltaCardPlace.Share(d, d.ForBoxes(Cards())));

        // Centred stays centred, a side stays that side, and back to where it was.
        Assert.Equal(0.39, DeltaCardPlace.Left(0.35, 0.30, 0.22), 6);
        Assert.Equal(0.0, DeltaCardPlace.Left(0.0, 0.30, 0.22), 6);
        Assert.Equal(0.78, DeltaCardPlace.Left(0.70, 0.30, 0.22), 6);
        foreach (var x in new[] { 0.0, 0.13, 0.5, 0.7 })
            Assert.Equal(x, DeltaCardPlace.Left(DeltaCardPlace.Left(x, 0.30, 0.22), 0.22, 0.30), 9);
        Assert.Equal(0.1, DeltaCardPlace.Left(0.0, 1.0, 0.8), 6);
    }

    [Fact]
    public void AnOlderFileAndAPresetKeepTheCardsOptions()
    {
        var old = Json.Read<DeltaBarDesign>("{\"top\":\"CarBest\"}")!;
        old.Clean();
        Assert.Equal(DeltaModel.Card, old.ForBoxes(Cards()).Model);
        Assert.True(old.cardBox!.IsCards);

        var d = new DeltaBarDesign { model = nameof(DeltaModel.CardWide), cardEstimate = true };
        d.Box.opacity = 0.25f;
        var saved = PresetLooks.Capture(d, new GhostRadarDesign(), Cards(), new BoxOptions(), new string?[] { "", "", "" });
        var live = new DeltaBarDesign();
        saved.ApplyTo(live, new GhostRadarDesign(), BoxStyle.Standard(), new BoxOptions());
        Assert.Equal(DeltaModel.CardWide, live.Model);
        Assert.Equal(0.25f, live.Box.opacity);
        Assert.True(live.cardEstimate);
        Assert.Equal(BoxFill.None, live.box!.Fill);
    }

    [Fact]
    public void ThePicturesOfBothFramesAreKept()
    {
        var d = new DeltaBarDesign();
        d.Box.SetPicture(BoxKind.Delta, "one.png");
        d.model = nameof(DeltaModel.Card);
        d.Box.SetPicture(BoxKind.Delta, "two.png");
        Assert.Equal(new[] { "one.png", "two.png" }, d.Images.ToArray());
        Assert.Equal(new[] { "one.png", "two.png" }, PresetLooks.ImagesOf(null, null, d).ToArray());
    }

    [Fact]
    public void TheCardShowsTheChosenReferenceOrElseTheSessionBest()
    {
        var session = new RefGap { Delta = 0.2f, Time = 100f };
        var upper = new RefGap { Delta = -0.3f, Time = 101f };
        Assert.Same(upper, DeltaBarReading.Of(DeltaTop.CarBest, upper, session).Main);
        Assert.False(DeltaBarReading.Of(DeltaTop.CarBest, upper, session).MainIsSession);
        Assert.Same(session, DeltaBarReading.Of(DeltaTop.None, upper, session).Main);
        Assert.True(DeltaBarReading.Of(DeltaTop.Imported, null, session).MainIsSession);
        var none = DeltaBarReading.Of(DeltaTop.CarBest, null, null);
        Assert.Null(none.Main);
        Assert.False(none.MainIsSession);
        Assert.All(none.Sectors.Gaps, g => Assert.Null(g));
        Assert.Equal(-1, none.Sectors.Current);
    }

    [Fact]
    public void EachSectorsGapIsTheDeltaItAdded()
    {
        // Laps of 4%, 0% and 2% over the pace: the third loses to the second in every sector.
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.04f)) tracker.Update(p);
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.00f)) tracker.Update(p);
        var ends = new float?[2];
        SectorGaps? inLast = null;
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (s.Sectors == null || s.CarBest == null) continue;
            var gaps = DeltaBarReading.From(s, DeltaTop.CarBest).Sectors;
            Assert.Equal(s.Sectors.Current, gaps.Current);
            for (var k = 0; k < 3; k++) Assert.Equal(k < gaps.Current, gaps.Gaps[k].HasValue);
            // The delta as the car leaves the first and the second sector.
            if (gaps.Current > 0 && ends[gaps.Current - 1] == null) ends[gaps.Current - 1] = s.CarBest.Delta;
            if (gaps.Current == 2) inLast = gaps;
        }
        Assert.NotNull(inLast);
        Assert.True(inLast!.Gaps[0] > 0f);
        Assert.InRange(inLast.Gaps[0]!.Value, ends[0]!.Value - 0.02f, ends[0]!.Value + 0.02f);
        Assert.InRange(inLast.Gaps[0]!.Value + inLast.Gaps[1]!.Value, ends[1]!.Value - 0.02f, ends[1]!.Value + 0.02f);
    }

    [Fact]
    public void TheFinishedLapsThreeSectorsStayForAMomentAgainstWhatItRanAgainst()
    {
        // Each lap 2% faster: every lap becomes the reference as it ends, yet its gaps are to the lap before.
        var tracker = new LapTracker();
        SectorGaps? held = null, after = null;
        FinishedSectors? finished = null;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || p.LapNumber != 2) continue;
            var gaps = DeltaBarReading.From(s, DeltaTop.CarBest).Sectors;
            if (held == null)
            {
                held = gaps;
                finished = s.FinishedSectors;
            }
            if (after == null && s.LapTime > SectorGaps.HoldSeconds) after = gaps;
        }
        Assert.True(held!.Finished);
        Assert.Equal(-1, held.Current);
        Assert.All(held.Gaps, g => Assert.True(g < -0.01f, $"{g}"));
        var sum = held.Gaps.Sum(g => g!.Value);
        Assert.InRange(sum, finished!.Times.Sum(t => t!.Value) - finished.CarBest!.Time - 0.01f, finished.Times.Sum(t => t!.Value) - finished.CarBest.Time + 0.01f);
        Assert.False(after!.Finished);
        Assert.True(after.Current >= 0);
    }

    [Fact]
    public void WithNothingToCompareWithTheSectorsAreEmpty()
    {
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (p.LapNumber == 0 && s.InEvent) Assert.All(DeltaBarReading.From(s, DeltaTop.CarBest).Sectors.Gaps, g => Assert.Null(g));
            if (s.InEvent) Assert.All(SectorGaps.Of(s, DeltaTop.Imported).Gaps, g => Assert.Null(g));
        }
        Assert.Equal(-1, SectorGaps.Of(DeltaState.None, DeltaTop.CarBest).Current);
    }

    [Fact]
    public void TheMadeUpLapHasNoneOneTwoAndThreeSectorsDone()
    {
        // Since 2026-12-20 the last lap's stay, held, until this lap's replace them.
        int Done(double share)
        {
            var sectors = DeltaBarDemo.At(DeltaBarDemo.Lap * share, DeltaTop.CarBest).Sectors;
            Assert.All(sectors.Gaps, g => Assert.NotNull(g));
            return sectors.Held.Count(h => !h);
        }
        Assert.Equal(3, Done(0.02));
        Assert.Equal(0, Done(0.2));
        Assert.Equal(1, Done(0.5));
        Assert.Equal(2, Done(0.9));
    }

    [Fact]
    public void TheCardsCanFollowTwoReferencesTallerNotWider()
    {
        foreach (var (model, height, extra) in new[] { (DeltaModel.Card, 123f, DeltaBarDesign.CardSecondRow), (DeltaModel.CardWide, 118f, DeltaBarDesign.CardWideSecondRow) })
        {
            var d = new DeltaBarDesign { model = model.ToString() };
            var width = d.CanvasWidth;
            Assert.False(d.CardTwoRows);
            d.cardTwoRefs = true;
            Assert.True(d.CardTwoRows);
            Assert.Equal(height + extra, d.Height);
            Assert.Equal(width, d.CanvasWidth);
            // No upper reference: the card shows the session alone, at its usual height.
            d.top = nameof(DeltaTop.None);
            Assert.False(d.CardTwoRows);
            Assert.Equal(height, d.Height);
        }
        // The older models always show both and do not read the option.
        var ruler = new DeltaBarDesign { cardTwoRefs = true };
        Assert.False(ruler.CardTwoRows);
        Assert.Equal(new DeltaBarDesign().Height, ruler.Height);
        // The estimated lap's row goes under the session's.
        var both = new DeltaBarDesign { model = nameof(DeltaModel.Card), cardTwoRefs = true, cardEstimate = true };
        Assert.Equal(123f + DeltaBarDesign.CardSecondRow + 28f, both.Height);
    }

    [Fact]
    public void TheNewOptionsLeaveAnOlderFileAsItWas()
    {
        var old = Json.Read<DeltaBarDesign>("{\"model\":\"Card\",\"top\":\"Previous\",\"font\":\"Condensed\"}")!;
        old.Clean();
        Assert.Equal("", old.typeface);
        Assert.False(old.cardTwoRefs);
        Assert.Equal(123f, old.Height);

        var mine = new DeltaBarDesign { typeface = "  Orbitron Medium  ", cardTwoRefs = true };
        mine.Clean();
        Assert.Equal("Orbitron Medium", mine.typeface);
        var back = Json.Read<DeltaBarDesign>(Json.Write(mine))!;
        Assert.Equal("Orbitron Medium", back.typeface);
        Assert.True(back.cardTwoRefs);
        var blank = new DeltaBarDesign { typeface = "   " };
        blank.Clean();
        Assert.Equal("", blank.typeface);
    }

    [Fact]
    public void WithTwoReferencesTheSectorsWaitForTheUpperOne()
    {
        // The session best has a lap here, the imported reference none: one reference shows the session's sectors.
        var r = DeltaBarReading.Of(DeltaTop.Imported, null, new RefGap { Delta = -0.3f, Time = 100f, IsLap = true });
        var session = new SectorGaps { Current = 1 };
        session.Gaps[0] = -0.2f;
        r.Sectors = session;
        Assert.Same(session, r.SectorsFor(twoRows: false));
        // Two: the sectors are the upper one's, and wait with it, the car's sector still marked.
        var waiting = r.SectorsFor(twoRows: true);
        Assert.All(waiting.Gaps, g => Assert.Null(g));
        Assert.Equal(1, waiting.Current);
        // Once it has a lap, its own.
        var both = DeltaBarReading.Of(DeltaTop.CarBest, new RefGap { Delta = 0.1f, Time = 99f, IsLap = true }, new RefGap { Delta = -0.3f, Time = 100f, IsLap = true });
        both.Sectors = session;
        Assert.Same(session, both.SectorsFor(twoRows: true));
    }

    [Fact]
    public void TheCardStandingInForTheBarKeepsTheSecondRow()
    {
        var d = new DeltaBarDesign { cardTwoRefs = true };
        var shown = d.ForBoxes(Cards());
        Assert.True(shown.CardTwoRows);
        Assert.Equal(123f + DeltaBarDesign.CardSecondRow, shown.Height);
        // Turning it off on the card is kept without pinning the model.
        shown.cardTwoRefs = false;
        d.TakeEdit(shown, Cards());
        Assert.False(d.cardTwoRefs);
        Assert.False(d.modelPicked);
        Assert.Equal(DeltaModel.Ruler, d.Model);
    }
}
