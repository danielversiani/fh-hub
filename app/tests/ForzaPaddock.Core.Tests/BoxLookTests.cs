using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The boxes' look (the owner, 2026-12-15: fonts, text colours, shadows, a solid or gradient background; his answer the same
/// day: one default for all boxes, and each box may have its own): defaults, files, each box's own parts and the presets.
/// </summary>
public sealed class BoxLookTests
{
    [Fact]
    public void ANewStyleKeepsTheAppsOwnLook()
    {
        var style = BoxStyle.Standard();
        Assert.Equal("", style.font);
        Assert.Equal("", style.textColour);
        Assert.Equal(ShadowLook.Auto, style.TextShadow);
        Assert.Equal(BoxGradient.Solid, style.Gradient);
        Assert.Equal(BoxStyle.DefaultShadowColour, style.shadowColour);
        Assert.Equal(BoxStyle.DefaultShadowDistance, style.ShadowDistance);
        Assert.Equal(BoxStyle.DefaultColour2, style.colour2);
        Assert.Null(style.ownLook);
        // The painters draw exactly as before with it.
        Assert.True(style.PlainText);
        Assert.True(style.ForBox(BoxKind.Times).PlainText);
        Assert.True(BoxStyle.Bare().PlainText);
    }

    [Fact]
    public void AnOldSettingsFileGetsTheDefaults()
    {
        // A style written before 2026-12-15: none of the new parts.
        var old = Json.Read<BoxStyle>("{\"fill\":\"Box\",\"opacity\":0.5,\"colour\":\"#FF102030\",\"ownBackground\":[{\"box\":\"Tunes\",\"opacity\":0.3}]}")!;
        old.Clean();
        Assert.Equal(0.5f, old.opacity, 3);
        Assert.Equal("#FF102030", old.colour);
        Assert.Equal("", old.font);
        Assert.Equal("", old.textColour);
        Assert.Equal(nameof(ShadowLook.Auto), old.textShadow);
        Assert.Equal(nameof(BoxGradient.Solid), old.gradient);
        Assert.Equal(BoxStyle.DefaultColour2, old.colour2);
        Assert.Equal(BoxStyle.DefaultShadowColour, old.shadowColour);
        Assert.Equal(BoxStyle.DefaultShadowDistance, old.shadowDistance);
        Assert.Null(old.ownLook);
        Assert.True(old.PlainText);
    }

    [Fact]
    public void EveryPartComesBackFromItsFile()
    {
        var style = BoxStyle.Standard();
        style.font = "Arial";
        style.textColour = "#FFFF8800";
        style.textShadow = nameof(ShadowLook.Soft);
        style.shadowColour = "#80102030";
        style.shadowDistance = 3.5f;
        style.gradient = nameof(BoxGradient.Radial);
        style.colour2 = "#FF334455";
        style.SetLook(BoxKind.Times, l =>
        {
            l.font = "Barlow Medium";
            l.textShadow = nameof(ShadowLook.Hard);
            l.shadowDistance = 1f;
        });
        style.SetLook(BoxKind.Tunes, l =>
        {
            l.gradient = nameof(BoxGradient.Vertical);
            l.colour = "#FF000000";
            l.colour2 = "#FFFFFFFF";
            l.textColour = "";
        });
        style.Clean();

        var back = Json.Read<BoxStyle>(Json.Write(style))!;
        back.Clean();
        Assert.Equal(Json.Write(style), Json.Write(back));
        Assert.Equal("Arial", back.font);
        Assert.Equal(ShadowLook.Soft, back.TextShadow);
        Assert.Equal(3.5f, back.shadowDistance, 3);
        Assert.Equal(BoxGradient.Radial, back.Gradient);
        Assert.Equal(new[] { "Times", "Tunes" }, back.ownLook!.Select(l => l.box));
        var times = back.LookOf(BoxKind.Times)!;
        Assert.Equal("Barlow Medium", times.font);
        Assert.Null(times.textColour);
        Assert.Equal(1f, times.shadowDistance);
        // "" (the app's own colours) is kept apart from null (follow the default).
        Assert.Equal("", back.LookOf(BoxKind.Tunes)!.textColour);
    }

    [Fact]
    public void ABoxFollowsTheDefaultInEveryPartItHasNotSet()
    {
        var style = BoxStyle.Standard();
        style.font = "Arial";
        style.textColour = "#FFFF0000";
        style.textShadow = nameof(ShadowLook.Hard);
        style.gradient = nameof(BoxGradient.Horizontal);
        style.colour2 = "#FF223344";
        style.SetLook(BoxKind.Times, l =>
        {
            l.font = "";
            l.textShadow = nameof(ShadowLook.None);
        });

        var times = style.ForBox(BoxKind.Times);
        // Its own parts…
        Assert.Equal("", times.font);
        Assert.Equal(ShadowLook.None, times.TextShadow);
        // …and the shared ones for the rest.
        Assert.Equal("#FFFF0000", times.textColour);
        Assert.Equal(BoxGradient.Horizontal, times.Gradient);
        Assert.Equal("#FF223344", times.colour2);
        // A box with nothing of its own is the shared look.
        var laps = style.ForBox(BoxKind.Laps);
        Assert.Equal("Arial", laps.font);
        Assert.Equal(ShadowLook.Hard, laps.TextShadow);

        // The default changing moves the boxes that follow it, not the parts a box has of its own.
        style.font = "Verdana";
        style.textShadow = nameof(ShadowLook.Soft);
        Assert.Equal("Verdana", style.ForBox(BoxKind.Laps).font);
        Assert.Equal("", style.ForBox(BoxKind.Times).font);
        Assert.Equal(ShadowLook.None, style.ForBox(BoxKind.Times).TextShadow);

        // The light copy never changes the style it came from.
        Assert.Equal("Verdana", style.font);
        Assert.Equal(ShadowLook.Soft, style.TextShadow);
    }

    [Fact]
    public void ABoxsOwnBackgroundCarriesItsColours()
    {
        var style = BoxStyle.Standard();
        style.SetLook(BoxKind.Car, l =>
        {
            l.gradient = nameof(BoxGradient.Diagonal);
            l.colour = "#FF101010";
            l.colour2 = "#FF808080";
        });
        var car = style.ForBox(BoxKind.Car);
        Assert.Equal(BoxGradient.Diagonal, car.Gradient);
        Assert.Equal("#FF101010", car.colour);
        Assert.Equal("#FF808080", car.colour2);
        Assert.Equal("#FF0E1012", style.ForBox(BoxKind.Tunes).colour);
        // Its text is still the app's own.
        Assert.True(car.PlainText);
    }

    [Fact]
    public void BackToTheDefaultLeavesNothingBehind()
    {
        var style = BoxStyle.Standard();
        style.SetLook(BoxKind.Times, l => l.font = "Arial");
        style.SetLook(BoxKind.Times, l => l.textColour = "#FF00FF00");
        Assert.Single(style.ownLook!);
        style.SetLook(BoxKind.Times, l => l.font = null);
        Assert.NotNull(style.LookOf(BoxKind.Times));
        style.SetLook(BoxKind.Times, l => l.textColour = null);
        Assert.Null(style.LookOf(BoxKind.Times));
        Assert.Null(style.ownLook);
    }

    [Fact]
    public void BrokenPartsGoBackToTheDefault()
    {
        var style = Json.Read<BoxStyle>(
            "{\"font\":\"   \",\"textColour\":\"red\",\"textShadow\":\"Glow\",\"shadowColour\":\"#12\",\"shadowDistance\":99,\"gradient\":\"Conic\",\"colour2\":\"\"," +
            "\"ownLook\":[{\"box\":\"Nope\",\"font\":\"Arial\"},{\"box\":\"Times\",\"textShadow\":\"soft\",\"shadowDistance\":-3,\"gradient\":\"Radial\",\"colour\":\"x\"}," +
            "{\"box\":\"Laps\",\"textColour\":\"zz\"},{\"box\":\"Car\"},{\"box\":\"Tunes\",\"font\":\"" + new string('a', 300) + "\"}]}")!;
        style.Clean();
        Assert.Equal("", style.font);
        Assert.Equal("", style.textColour);
        Assert.Equal(ShadowLook.Auto, style.TextShadow);
        Assert.Equal(BoxStyle.DefaultShadowColour, style.shadowColour);
        Assert.Equal(BoxStyle.MaxShadowDistance, style.shadowDistance);
        Assert.Equal(BoxGradient.Solid, style.Gradient);
        Assert.Equal(BoxStyle.DefaultColour2, style.colour2);
        // A box this version does not know goes; one with nothing left to say goes; the rest keep their good parts.
        Assert.Equal(new[] { "Times", "Tunes" }, style.ownLook!.Select(l => l.box));
        var times = style.LookOf(BoxKind.Times)!;
        Assert.Null(times.textShadow);
        Assert.Equal(BoxStyle.MinShadowDistance, times.shadowDistance);
        Assert.Equal(nameof(BoxGradient.Radial), times.gradient);
        Assert.Null(times.colour);
        Assert.Equal(BoxStyle.MaxFontName, style.LookOf(BoxKind.Tunes)!.font!.Length);
        // A NaN distance is the default.
        var nan = new BoxStyle { shadowDistance = float.NaN };
        nan.Clean();
        Assert.Equal(BoxStyle.DefaultShadowDistance, nan.shadowDistance);
    }

    [Fact]
    public void ACopySharesNoLookWithTheOriginal()
    {
        var style = BoxStyle.Standard();
        style.SetLook(BoxKind.Times, l => l.font = "Arial");
        var copy = style.Copy();
        copy.SetLook(BoxKind.Times, l => l.font = "Verdana");
        Assert.Equal("Arial", style.LookOf(BoxKind.Times)!.font);
        Assert.Equal("Verdana", copy.LookOf(BoxKind.Times)!.font);
    }

    [Fact]
    public void EveryPartOfABoxsLookIsKeptInTheFile()
    {
        foreach (var field in typeof(BoxLook).GetFields(BindingFlags.Instance | BindingFlags.Public))
            Assert.True(field.IsDefined(typeof(DataMemberAttribute), false), "BoxLook." + field.Name);
    }

    private static PresetLooks Looks(Action<BoxStyle>? change = null)
    {
        var style = BoxStyle.Standard();
        change?.Invoke(style);
        return PresetLooks.Capture(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), style, new BoxOptions(), new string[0]);
    }

    [Fact]
    public void ALookChangeMarksThePresetChangedAndSettingItBackDoesNot()
    {
        var saved = Preset.Default("Corrida");
        saved.Looks = Looks(s => s.SetLook(BoxKind.Tunes, l => l.textColour = "#FF00FF00"));
        var boxes = PresetSnapshot.CopyBoxes(saved.Boxes);
        Assert.False(PresetSnapshot.Modified(saved, boxes, saved.Looks.Copy()));

        void Changed(Action<BoxStyle> change)
        {
            var looks = saved.Looks!.Copy();
            change(looks.Boxes!);
            Assert.True(PresetSnapshot.Modified(saved, PresetSnapshot.CopyBoxes(saved.Boxes), looks));
        }
        Changed(s => s.font = "Arial");
        Changed(s => s.textColour = "#FFFF0000");
        Changed(s => s.textShadow = nameof(ShadowLook.Soft));
        Changed(s => s.shadowColour = "#FF112233");
        Changed(s => s.shadowDistance = 4f);
        Changed(s => s.gradient = nameof(BoxGradient.Vertical));
        Changed(s => s.colour2 = "#FF000000");
        Changed(s => s.SetLook(BoxKind.Times, l => l.font = "Arial"));
        Changed(s => s.SetLook(BoxKind.Tunes, l => l.textColour = null));

        // Changed and set back, in another order: the same look.
        var live = saved.Looks.Copy();
        live.Boxes!.SetLook(BoxKind.Car, l => l.gradient = nameof(BoxGradient.Radial));
        live.Boxes.SetLook(BoxKind.Tunes, l => l.textColour = "#FF0000FF");
        live.Boxes.SetLook(BoxKind.Car, l => l.gradient = null);
        live.Boxes.SetLook(BoxKind.Tunes, l => l.textColour = "#FF00FF00");
        Assert.False(PresetSnapshot.Modified(saved, boxes, live));
    }

    [Fact]
    public void ABoxsTextSizeIsItsOwnKeptInItsRangeAndStep()
    {
        // The owner, 2026-12-20: "controlar o tamanho das letras ali na hora de editar o layout".
        var style = BoxStyle.Standard();
        Assert.Equal(1f, style.TextSizeOf(BoxKind.Radar));
        Assert.Equal(1f, style.ForBox(BoxKind.Radar).TextScale);
        style.SetTextSize(BoxKind.Radar, 1.3f);
        Assert.Equal(1.3f, style.TextSizeOf(BoxKind.Radar), 3);
        Assert.Equal(1.3f, style.ForBox(BoxKind.Radar).TextScale, 3);
        // Only that box: the others and the shared style keep the app's own size.
        Assert.Equal(1f, style.ForBox(BoxKind.Times).TextScale);
        Assert.Equal(1f, style.TextScale);
        // A copy made for one box and asked for another does not carry the first one's size.
        Assert.Equal(1f, style.ForBox(BoxKind.Radar).ForBox(BoxKind.Times).TextScale);

        style.SetTextSize(BoxKind.Times, 5f);
        Assert.Equal(BoxStyle.MaxTextSize, style.TextSizeOf(BoxKind.Times), 3);
        style.SetTextSize(BoxKind.Times, 0.1f);
        Assert.Equal(BoxStyle.MinTextSize, style.TextSizeOf(BoxKind.Times), 3);
        style.SetTextSize(BoxKind.Times, 1.14f);
        Assert.Equal(1.1f, style.TextSizeOf(BoxKind.Times), 3);
        style.SetTextSize(BoxKind.Times, float.NaN);
        Assert.Null(style.LookOf(BoxKind.Times));
        // Back to 100%: nothing left behind.
        style.SetTextSize(BoxKind.Radar, 1f);
        Assert.Null(style.ownLook);
    }

    [Fact]
    public void TheTextSizeStepsWithinItsRange()
    {
        Assert.Equal(1.1f, BoxStyle.NextTextSize(1f, 1), 3);
        Assert.Equal(0.9f, BoxStyle.NextTextSize(1f, -1), 3);
        Assert.Equal(1f, BoxStyle.NextTextSize(1.5f, 0), 3);
        Assert.Equal(BoxStyle.MaxTextSize, BoxStyle.NextTextSize(BoxStyle.MaxTextSize, 1), 3);
        Assert.Equal(BoxStyle.MinTextSize, BoxStyle.NextTextSize(BoxStyle.MinTextSize, -1), 3);
        // Twelve steps up from the smallest reach the biggest, one at a time.
        var size = BoxStyle.MinTextSize;
        for (var i = 0; i < 12; i++) size = BoxStyle.NextTextSize(size, 1);
        Assert.Equal(BoxStyle.MaxTextSize, size, 3);
    }

    [Fact]
    public void TheTitleSizeIsItsOwnAndComesBackFromItsFile()
    {
        // The owner, 2026-12-21: the titles too big while the text inside was right.
        Assert.Equal(0.9f, BoxStyle.NextTitleSize(1f, -1), 3);
        Assert.Equal(BoxStyle.MinTitleSize, BoxStyle.NextTitleSize(BoxStyle.MinTitleSize, -1), 3);
        Assert.Equal(BoxStyle.MaxTitleSize, BoxStyle.NextTitleSize(BoxStyle.MaxTitleSize, 1), 3);
        Assert.Equal(1f, BoxStyle.NextTitleSize(0.5f, 0), 3);

        var style = BoxStyle.Standard();
        style.SetTitleSize(BoxKind.Races, 0.6f);
        Assert.Equal(0.6f, style.ForBox(BoxKind.Races).TitleScale, 3);
        // The text keeps its own size, and another box is not touched.
        Assert.Equal(1f, style.ForBox(BoxKind.Races).TextScale, 3);
        Assert.Equal(1f, style.ForBox(BoxKind.Radar).TitleScale, 3);

        var read = Json.Read<BoxStyle>(Json.Write(style))!;
        read.Clean();
        Assert.Equal(0.6f, read.TitleSizeOf(BoxKind.Races), 3);
        // A broken size in a file is clamped to the range; 100% is kept as none.
        read.SetTitleSize(BoxKind.Races, 9f);
        read.Clean();
        Assert.Equal(BoxStyle.MaxTitleSize, read.TitleSizeOf(BoxKind.Races), 3);
        read.SetTitleSize(BoxKind.Races, 1f);
        read.Clean();
        Assert.Null(read.LookOf(BoxKind.Races));
    }

    [Fact]
    public void ATextSizeComesBackFromItsFileAndAPreset()
    {
        var style = BoxStyle.Standard();
        style.SetTextSize(BoxKind.Radar, 1.4f);
        var read = Json.Read<BoxStyle>(Json.Write(style))!;
        read.Clean();
        Assert.Equal(1.4f, read.TextSizeOf(BoxKind.Radar), 3);
        // A broken size in a file is clamped to the range.
        var broken = Json.Read<BoxStyle>("{\"ownLook\":[{\"box\":\"Times\",\"textSize\":9}]}")!;
        broken.Clean();
        Assert.Equal(BoxStyle.MaxTextSize, broken.TextSizeOf(BoxKind.Times), 3);

        // The preset's snapshot keeps it, a change marks the preset changed, and putting it on screen brings it back.
        var saved = Preset.Default("Corrida");
        saved.Looks = Looks(s => s.SetTextSize(BoxKind.Radar, 1.4f));
        Assert.Equal(1.4f, saved.Looks.Boxes!.TextSizeOf(BoxKind.Radar), 3);
        var boxes = PresetSnapshot.CopyBoxes(saved.Boxes);
        var live = saved.Looks.Copy();
        Assert.False(PresetSnapshot.Modified(saved, boxes, live));
        live.Boxes!.SetTextSize(BoxKind.Radar, 1.5f);
        Assert.True(PresetSnapshot.Modified(saved, boxes, live));
        var onScreen = BoxStyle.Standard();
        saved.Looks.ApplyTo(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), onScreen, new BoxOptions());
        Assert.Equal(1.4f, onScreen.ForBox(BoxKind.Radar).TextScale, 3);
    }

    [Fact]
    public void TheDeltaBarsTextSizeIsNeverWrittenWithItsDesign()
    {
        var design = new Delta.DeltaBarDesign { TextScale = 1.3f };
        Assert.Equal(1.3f, design.TextScale, 3);
        Assert.Equal(1f, design.Copy().TextScale);
        Assert.Equal(Json.Write(new Delta.DeltaBarDesign()), Json.Write(design));
        design.TextScale = 9f;
        Assert.Equal(BoxStyle.MaxTextSize, design.TextScale, 3);
        design.TextScale = 1f;
        Assert.Equal(1f, design.TextScale);
    }

    [Fact]
    public void PuttingASnapshotOnScreenBringsTheLooksBack()
    {
        var looks = Looks(s =>
        {
            s.font = "Arial";
            s.gradient = nameof(BoxGradient.Radial);
            s.SetLook(BoxKind.Times, l => l.textShadow = nameof(ShadowLook.Hard));
        });
        var live = BoxStyle.Standard();
        looks.ApplyTo(new Delta.DeltaBarDesign(), new Delta.GhostRadarDesign(), live, new BoxOptions());
        Assert.Equal("Arial", live.font);
        Assert.Equal(BoxGradient.Radial, live.Gradient);
        Assert.Equal(ShadowLook.Hard, live.ForBox(BoxKind.Times).TextShadow);
        // A copy: changing the live look leaves the snapshot alone.
        live.SetLook(BoxKind.Times, l => l.textShadow = null);
        Assert.Equal(nameof(ShadowLook.Hard), looks.Boxes!.LookOf(BoxKind.Times)!.textShadow);
    }
}
