using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Tests;

public class ColourBlindPaletteTests
{
    [Fact]
    public void TheMeaningsAreDistinctValidColours()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var colour in ColourBlindPalette.Meanings)
        {
            Assert.True(SpeedoColour.TryParse(colour, out var argb), colour);
            Assert.Equal(0xFFu, argb >> 24);
            Assert.True(seen.Add(colour), "repeated: " + colour);
        }
        // What shows together is never the same colour.
        Assert.NotEqual(ColourBlindPalette.Faster, ColourBlindPalette.Slower);
        Assert.NotEqual(ColourBlindPalette.Good, ColourBlindPalette.Bad);
        Assert.NotEqual(ColourBlindPalette.Good, ColourBlindPalette.Warn);
        Assert.NotEqual(ColourBlindPalette.Warn, ColourBlindPalette.Bad);
        Assert.NotEqual(ColourBlindPalette.Cold, ColourBlindPalette.Bad);
        Assert.NotEqual(ColourBlindPalette.Low, ColourBlindPalette.Redline);
        Assert.NotEqual(ColourBlindPalette.High, ColourBlindPalette.Redline);
        Assert.Equal("#56B4E9", ColourBlindPalette.Rgb(ColourBlindPalette.SkyBlue));
    }

    [Fact]
    public void DeltaBarRoundTrip()
    {
        var d = new DeltaBarDesign();
        ColourBlindPalette.Apply(d);
        Assert.Equal(ColourBlindPalette.Faster, d.fasterColour);
        Assert.Equal(ColourBlindPalette.Slower, d.slowerColour);

        // Through its file and Clean, the palette's colours stay.
        var back = Json.Read<DeltaBarDesign>(Json.Write(d))!;
        back.Clean();
        Assert.Equal(ColourBlindPalette.Faster, back.fasterColour);
        Assert.Equal(ColourBlindPalette.Slower, back.slowerColour);

        ColourBlindPalette.RestoreDefaults(back);
        var fresh = new DeltaBarDesign();
        Assert.Equal(fresh.fasterColour, back.fasterColour);
        Assert.Equal(fresh.slowerColour, back.slowerColour);
        // Nothing else moved.
        Assert.Equal(fresh.scaleColour, back.scaleColour);
        Assert.Equal(fresh.accentColour, back.accentColour);
    }

    [Fact]
    public void BoxOptionsRoundTripAndOldFiles()
    {
        // A file from before the colours reads with the overlays' own.
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Classic\"}")!;
        old.Clean();
        Assert.Equal(BoxOptions.DefaultGoodColour, old.goodColour);
        Assert.Equal(BoxOptions.DefaultBadColour, old.badColour);
        Assert.Equal(BoxOptions.DefaultWarnColour, old.warnColour);
        Assert.Equal(BoxOptions.DefaultColdColour, old.coldColour);
        Assert.Equal(InputsModel.Classic, old.Inputs);

        var o = new BoxOptions();
        ColourBlindPalette.Apply(o);
        Assert.Equal("#009E73", o.goodColour);
        Assert.Equal("#D55E00", o.badColour);
        Assert.Equal("#F0E442", o.warnColour);
        Assert.Equal("#56B4E9", o.coldColour);

        var back = Json.Read<BoxOptions>(Json.Write(o))!;
        back.Clean();
        Assert.Equal(o.goodColour, back.goodColour);
        Assert.Equal(o.badColour, back.badColour);
        Assert.Equal(o.warnColour, back.warnColour);
        Assert.Equal(o.coldColour, back.coldColour);

        ColourBlindPalette.RestoreDefaults(back);
        Assert.Equal(BoxOptions.DefaultGoodColour, back.goodColour);
        Assert.Equal(BoxOptions.DefaultBadColour, back.badColour);
        Assert.Equal(BoxOptions.DefaultWarnColour, back.warnColour);
        Assert.Equal(BoxOptions.DefaultColdColour, back.coldColour);
    }

    [Fact]
    public void BoxOptionsCleanRejectsWhatIsNotAColour()
    {
        var o = new BoxOptions { goodColour = "green", badColour = "#12", warnColour = "f0e442", coldColour = "#abc" };
        o.Clean();
        Assert.Equal(BoxOptions.DefaultGoodColour, o.goodColour);
        Assert.Equal(BoxOptions.DefaultBadColour, o.badColour);
        Assert.Equal("#F0E442", o.warnColour);
        Assert.Equal("#AABBCC", o.coldColour);
    }

    [Fact]
    public void SpeedoDesignWithAGradientAndARedNeedle()
    {
        // The class's defaults: lime fill with a gradient, a red needle the colour of the red zone.
        var d = new SpeedoDesign { name = "Meu" };
        Assert.True(d.gradient);
        Assert.Equal(d.redlineColour, d.needleColour);
        ColourBlindPalette.Apply(d);
        Assert.Equal(ColourBlindPalette.Low, d.lowColour);
        Assert.Equal(ColourBlindPalette.High, d.highColour);
        Assert.Equal(ColourBlindPalette.Redline, d.redlineColour);
        Assert.Equal(ColourBlindPalette.Redline, d.needleColour);
        Assert.Equal(SpeedoLightColours.Design, d.LightColours);

        var back = SpeedoDesign.FromJson(d.ToJson())!;
        Assert.Equal(ColourBlindPalette.Low, back.lowColour);
        Assert.Equal(SpeedoLightColours.Design, back.LightColours);

        // Not a twin of any built-in style: the class's defaults come back.
        Assert.Null(ColourBlindPalette.ShippedTwin(back));
        ColourBlindPalette.RestoreDefaults(back);
        var fresh = new SpeedoDesign();
        Assert.Equal(fresh.lowColour, back.lowColour);
        Assert.Equal(fresh.highColour, back.highColour);
        Assert.Equal(fresh.redlineColour, back.redlineColour);
        Assert.Equal(fresh.needleColour, back.needleColour);
        Assert.Equal(fresh.lightColours, back.lightColours);
    }

    [Fact]
    public void ACopyOfLegacyKeepsItsWhiteAndGoesBackToItsPink()
    {
        var legacy = SpeedoStyles.Find("Legacy")!;
        var copy = legacy.Copy();
        copy.name = "Legacy (meu)";
        ColourBlindPalette.Apply(copy);
        // No gradient: the white arc is the design's own. The white needle is not the red zone's colour: it stays.
        Assert.Equal(legacy.lowColour, copy.lowColour);
        Assert.Equal(legacy.highColour, copy.highColour);
        Assert.Equal(legacy.needleColour, copy.needleColour);
        Assert.Equal(ColourBlindPalette.Redline, copy.redlineColour);
        Assert.Equal(SpeedoLightColours.Design, copy.LightColours);

        // Through its file it is still Legacy's twin, and Legacy's colours come back.
        var back = SpeedoDesign.FromJson(copy.ToJson())!;
        Assert.Same(legacy, ColourBlindPalette.ShippedTwin(back));
        ColourBlindPalette.RestoreDefaults(back);
        Assert.Equal(legacy.redlineColour, back.redlineColour);
        Assert.Equal(legacy.lightColours, back.lightColours);
        Assert.Equal(legacy.lowColour, back.lowColour);
        Assert.Equal("Legacy (meu)", back.name);

        // A copy changed in anything else is nobody's twin.
        var other = legacy.Copy();
        other.layout = nameof(SpeedoLayout.Dial);
        Assert.Null(ColourBlindPalette.ShippedTwin(other));
    }

    [Fact]
    public void EveryBuiltInStyleIsItsOwnTwin()
    {
        foreach (var style in SpeedoStyles.BuiltIn)
        {
            var copy = style.Copy();
            copy.name = style.name + " (meu)";
            ColourBlindPalette.Apply(copy);
            Assert.Same(style, ColourBlindPalette.ShippedTwin(copy));
            ColourBlindPalette.RestoreDefaults(copy);
            Assert.Equal(style.lowColour, copy.lowColour);
            Assert.Equal(style.highColour, copy.highColour);
            Assert.Equal(style.redlineColour, copy.redlineColour);
            Assert.Equal(style.needleColour, copy.needleColour);
            Assert.Equal(style.LightColours, copy.LightColours);
        }
    }

    [Fact]
    public void PresetSnapshotTakesBothParts()
    {
        var looks = PresetLooks.Capture(new DeltaBarDesign(), new GhostRadarDesign(), BoxStyle.Standard(), new BoxOptions(), new string?[] { "", null, "X" });
        ColourBlindPalette.Apply(looks);
        Assert.Equal(ColourBlindPalette.Faster, looks.DeltaBar!.fasterColour);
        Assert.Equal("#D55E00", looks.Options!.badColour);
        // The radar's ghost colour and the boxes' style are not meanings: untouched.
        Assert.Equal(GhostRadarDesign.DefaultGhost, looks.Radar!.ghostColour);
        Assert.Equal(new[] { "", "", "X" }, looks.Speedometers);

        var back = Json.Read<PresetLooks>(Json.Write(looks))!;
        back.Clean();
        Assert.Equal(ColourBlindPalette.Slower, back.DeltaBar!.slowerColour);
        Assert.Equal("#56B4E9", back.Options!.coldColour);

        ColourBlindPalette.RestoreDefaults(back);
        Assert.Equal(new DeltaBarDesign().fasterColour, back.DeltaBar.fasterColour);
        Assert.Equal(BoxOptions.DefaultBadColour, back.Options.badColour);

        // A snapshot without its parts (a hand-edited file) is left alone, not filled.
        var empty = new PresetLooks();
        ColourBlindPalette.Apply(empty);
        ColourBlindPalette.RestoreDefaults(empty);
        Assert.Null(empty.DeltaBar);
        Assert.Null(empty.Options);
    }
}
