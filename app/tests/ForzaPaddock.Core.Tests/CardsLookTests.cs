using System;
using System.Linq;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The cards' language (the owner, 2026-12-19, after the demo of the pixel-art cards): the style option on the boxes, the
/// numbered labels and the dot-matrix glyphs the app draws itself.
/// </summary>
public sealed class CardsLookTests
{
    [Fact]
    public void TheClassicLookIsTheDefaultAndOldFilesKeepIt()
    {
        Assert.Equal(BoxLookStyle.Classic, BoxStyle.Standard().LookStyle);
        Assert.False(BoxStyle.Standard().IsCards);
        var old = Json.Read<BoxStyle>("{\"fill\":\"Box\",\"opacity\":0.5}")!;
        old.Clean();
        Assert.Equal(nameof(BoxLookStyle.Classic), old.look);
        Assert.False(old.IsCards);
    }

    [Fact]
    public void TheCardsLookComesBackFromItsFileAndABrokenNameIsClassic()
    {
        var style = BoxStyle.Standard();
        style.look = nameof(BoxLookStyle.Cards);
        var back = Json.Read<BoxStyle>(Json.Write(style))!;
        back.Clean();
        Assert.True(back.IsCards);
        Assert.True(back.ForBox(BoxKind.Tyres).IsCards);

        var broken = BoxStyle.Standard();
        broken.look = "Neon";
        Assert.Equal(BoxLookStyle.Classic, broken.LookStyle);
        broken.Clean();
        Assert.Equal(nameof(BoxLookStyle.Classic), broken.look);
        broken.look = "cards";
        Assert.Equal(BoxLookStyle.Classic, broken.LookStyle);
    }

    [Fact]
    public void ABoxMayBeACardOrClassicOnItsOwn()
    {
        var style = BoxStyle.Standard();
        style.SetLook(BoxKind.Radar, l => l.look = nameof(BoxLookStyle.Cards));
        Assert.True(style.ForBox(BoxKind.Radar).IsCards);
        Assert.False(style.ForBox(BoxKind.Tyres).IsCards);
        Assert.False(style.IsCards);
        // The shared look as cards, one box kept classic.
        style.look = nameof(BoxLookStyle.Cards);
        style.SetLook(BoxKind.Tunes, l => l.look = nameof(BoxLookStyle.Classic));
        Assert.True(style.ForBox(BoxKind.Tyres).IsCards);
        Assert.False(style.ForBox(BoxKind.Tunes).IsCards);
        // A broken own name follows the shared look again.
        style.SetLook(BoxKind.Car, l => l.look = "Glass");
        style.Clean();
        Assert.Null(style.LookOf(BoxKind.Car)?.look);
        Assert.True(style.ForBox(BoxKind.Car).IsCards);
        // The file keeps it.
        var back = Json.Read<BoxStyle>(Json.Write(style))!;
        back.Clean();
        Assert.False(back.ForBox(BoxKind.Tunes).IsCards);
        Assert.True(back.ForBox(BoxKind.Tyres).IsCards);
    }

    [Fact]
    public void SwitchingToCardsMarksThePresetChangedAndBackDoesNot()
    {
        var live = BoxStyle.Standard();
        var saved = PresetLooks.Capture(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), live, new BoxOptions(), new string?[] { "", "", "" });
        live.look = nameof(BoxLookStyle.Cards);
        var changed = PresetLooks.Capture(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), live, new BoxOptions(), new string?[] { "", "", "" });
        Assert.False(saved.Same(changed));
        live.look = nameof(BoxLookStyle.Classic);
        var back = PresetLooks.Capture(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), live, new BoxOptions(), new string?[] { "", "", "" });
        Assert.True(saved.Same(back));
    }

    [Fact]
    public void EveryBoxHasItsOwnNumber()
    {
        var kinds = Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>().ToList();
        var numbers = kinds.Select(CardLabels.NumberOf).ToList();
        Assert.Equal(kinds.Count, numbers.Distinct().Count());
        Assert.Equal(1, numbers.Min());
        Assert.Equal(kinds.Count, numbers.Max());
        // The demo's order: the race HUD first.
        Assert.Equal("01", CardLabels.Number(BoxKind.Laps));
        Assert.Equal("02", CardLabels.Number(BoxKind.Position));
        Assert.Equal("03", CardLabels.Number(BoxKind.Times));
        Assert.Equal("04", CardLabels.Number(BoxKind.Delta));
        Assert.Equal("05", CardLabels.Number(BoxKind.Races));
        Assert.Equal("09", CardLabels.Number(BoxKind.Radar));
        Assert.All(numbers, n => Assert.Equal(2, CardLabels.Number(kinds[numbers.IndexOf(n)]).Length));
    }

    [Fact]
    public void TheDotMatrixKnowsTheDigitsAndTheSignsOfTheNumbers()
    {
        foreach (var c in "0123456789:.,-+/% ")
        {
            var rows = DotMatrix.Rows(c);
            Assert.NotNull(rows);
            Assert.Equal(DotMatrix.Lines, rows!.Count);
            Assert.All(rows, r => Assert.Equal(rows[0].Length, r.Length));
        }
        // Letters for the gear and short labels, in either case; the gap's minus sign as the app writes it.
        Assert.NotNull(DotMatrix.Rows('R'));
        Assert.NotNull(DotMatrix.Rows('n'));
        Assert.Equal(DotMatrix.Rows('-'), DotMatrix.Rows('\u2212'));
        // An unknown sign is a blank of the usual width, lit nowhere.
        Assert.Null(DotMatrix.Rows('\u00e7'));
        Assert.Equal(DotMatrix.Columns, DotMatrix.WidthOf('\u00e7'));
        Assert.False(DotMatrix.Lit('\u00e7', 2, 3));
        // Every digit lights something in its top and bottom lines, and a 1 is narrower than it is tall.
        foreach (var c in "0123456789")
        {
            Assert.Contains('1', DotMatrix.Rows(c)![0]);
            Assert.Contains('1', DotMatrix.Rows(c)![DotMatrix.Lines - 1]);
        }
        Assert.Equal(5 + 1 + 5 + 1 + 2 + 1 + 5, DotMatrix.WidthOf("12:3"));
        Assert.Equal(0, DotMatrix.WidthOf(""));
        Assert.True(DotMatrix.Lit('1', 2, 0));
        Assert.False(DotMatrix.Lit('1', 0, 0));
    }

    [Fact]
    public void TheWideDashIsABuiltInStyleWithBarsAndDotsAsOptions()
    {
        var wide = Speedo.SpeedoStyles.Find("Painel largo");
        Assert.NotNull(wide);
        Assert.Equal(Speedo.SpeedoLayout.Wide, wide!.Layout);
        Assert.Equal(Speedo.SpeedoFill.Segments, wide.Fill);
        Assert.Equal(Speedo.SpeedoFont.Dots, wide.Font);
        Assert.False(wide.IsRound);
        Assert.False(wide.HasDial);
        Assert.True(wide.showShiftLights);
        Assert.InRange(wide.ModelAspect, 0.5f, 0.7f);
        var copy = wide.Copy();
        copy.fill = nameof(Speedo.SpeedoFill.Dots);
        var back = Speedo.SpeedoDesign.FromJson(copy.ToJson())!;
        Assert.Equal(Speedo.SpeedoFill.Dots, back.Fill);
        Assert.Equal(Speedo.SpeedoLayout.Wide, back.Layout);
    }

    [Fact]
    public void ACardKeepsTheBoxsOwnOpacityAndPicture()
    {
        // The card draws its own frame, but the opacities and the background picture are still the player's (2026-12-19).
        var style = BoxStyle.Standard();
        style.look = nameof(BoxLookStyle.Cards);
        style.opacity = 0.7f;
        style.SetBackground(BoxKind.Tunes, 0.95f);
        style.SetOwnOpacity(BoxKind.Tunes, 0.6f);
        style.SetPicture(BoxKind.Tunes, "logo-a1.gif");
        var tunes = style.ForBox(BoxKind.Tunes);
        Assert.True(tunes.IsCards);
        Assert.Equal(0.95f, tunes.opacity, 3);
        Assert.Equal(0.6f, tunes.BoxOpacityOf(BoxKind.Tunes), 3);
        Assert.NotNull(tunes.Picture);
        Assert.Equal("logo-a1.gif", tunes.Picture!.image);
        // A box without its own keeps the shared background opacity and no picture, as a card too.
        var tyres = style.ForBox(BoxKind.Tyres);
        Assert.True(tyres.IsCards);
        Assert.Equal(0.7f, tyres.opacity, 3);
        Assert.Null(tyres.Picture);
        // And a box kept classic among the cards keeps the same opacities and picture.
        style.SetLook(BoxKind.Tunes, l => l.look = nameof(BoxLookStyle.Classic));
        var classic = style.ForBox(BoxKind.Tunes);
        Assert.False(classic.IsCards);
        Assert.Equal(0.95f, classic.opacity, 3);
        Assert.Equal("logo-a1.gif", classic.Picture!.image);
    }

    [Fact]
    public void CleaningACardStyleKeepsItsOpacitiesAsTheClassicDoes()
    {
        var classic = BoxStyle.Standard();
        classic.opacity = 0.35f;
        classic.boxOpacity = 0.7f;
        classic.SetOwnOpacity(BoxKind.Radar, 0.6f);
        classic.SetBackground(BoxKind.Tunes, 1f);
        var card = classic.Copy();
        card.look = nameof(BoxLookStyle.Cards);
        classic.Clean();
        card.Clean();
        Assert.True(card.IsCards);
        Assert.Equal(classic.opacity, card.opacity);
        Assert.Equal(classic.boxOpacity, card.boxOpacity);
        Assert.Equal(classic.BoxOpacityOf(BoxKind.Radar), card.BoxOpacityOf(BoxKind.Radar));
        Assert.Equal(classic.BoxOpacityOf(BoxKind.Tyres), card.BoxOpacityOf(BoxKind.Tyres));
        Assert.Equal(classic.BackgroundOf(BoxKind.Tunes), card.BackgroundOf(BoxKind.Tunes));
        Assert.Equal(classic.BackgroundOf(BoxKind.Tyres), card.BackgroundOf(BoxKind.Tyres));
        // Values out of range are brought in the same way for a card.
        card.opacity = 1.5f;
        card.boxOpacity = 0.1f;
        card.SetOwnOpacity(BoxKind.Radar, 2f);
        card.Clean();
        Assert.Equal(1f, card.opacity);
        Assert.Equal(BoxStyle.MinBoxOpacity, card.boxOpacity);
        Assert.Equal(1f, card.BoxOpacityOf(BoxKind.Radar));
        Assert.Equal(nameof(BoxLookStyle.Cards), card.look);
    }
}
