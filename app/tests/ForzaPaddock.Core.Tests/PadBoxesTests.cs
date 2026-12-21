using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The controller boxes (2026-12-12): their kinds, options, looks, places and when they show.</summary>
public class PadBoxesTests
{
    [Fact]
    public void TheControllerKindsKeepTheirPlaceAndTheirNames()
    {
        // Presets, opacity lists and OBS links ("/box/pad", "/box/ghostpad") keep the names: never rename them. Only
        // kinds added later come after them (the extra speedometers, 2026-12-13, then the picture boxes, ImageBoxesTests).
        var names = Enum.GetNames(typeof(BoxKind)).ToList();
        var at = names.IndexOf("Suspension");
        Assert.Equal(new[] { "Suspension", "Pad", "GhostPad" }, names.Skip(at).Take(3).ToArray());
        Assert.Equal(new[] { "Speedometer2", "Speedometer3" }, names.Skip(at + 3).Take(2).ToArray());
        Assert.Equal(BoxKind.GhostPad, new BoxPlacement { Kind = "GhostPad" }.KindValue);
    }

    [Fact]
    public void TheOptionsHaveDefaultsAndComeBackClean()
    {
        var fresh = new BoxOptions();
        Assert.Equal(PadLook.Auto, fresh.PadLook);
        Assert.Equal(PadLook.Auto, fresh.GhostPadLook);
        Assert.Equal(PadSourceChoice.Controller, fresh.PadSource);
        Assert.Equal(PadGlow.Soft, fresh.PadGlow);
        Assert.Equal("#FFFFFF", fresh.padHighlight);
        Assert.Equal("#FFFFFF", fresh.padFace);
        Assert.False(fresh.padBackground || fresh.ghostPadBackground);

        // A file from before these boxes: their options take the defaults.
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Wheel\",\"suspensionLook\":\"Trace\"}")!;
        old.Clean();
        Assert.Equal(InputsModel.Wheel, old.Inputs);
        Assert.Equal(SuspensionLook.Trace, old.SuspensionLook);
        Assert.Equal(PadLook.Auto, old.PadLook);
        Assert.Equal(PadSourceChoice.Controller, old.PadSource);
        Assert.Equal("#FFFFFF", old.padHighlight);
        Assert.Equal("#FFFFFF", old.padFace);
        Assert.False(old.padBackground || old.ghostPadBackground);

        var broken = Json.Read<BoxOptions>(
            "{\"padLook\":\"Switch\",\"ghostPadLook\":\"7\",\"padSource\":\"Wheel\",\"padGlow\":\"Laser\"," +
            "\"padHighlight\":\"lime\",\"padFace\":\"#12345\"}")!;
        broken.Clean();
        Assert.Equal(nameof(PadLook.Auto), broken.padLook);
        Assert.Equal(nameof(PadLook.Auto), broken.ghostPadLook);
        Assert.Equal(nameof(PadSourceChoice.Controller), broken.padSource);
        Assert.Equal(nameof(PadGlow.Soft), broken.padGlow);
        Assert.Equal("#FFFFFF", broken.padHighlight);
        Assert.Equal("#FFFFFF", broken.padFace);

        var chosen = new BoxOptions
        {
            padLook = nameof(PadLook.Minimal),
            ghostPadLook = nameof(PadLook.DualSense),
            padSource = nameof(PadSourceChoice.Game),
            padGlow = nameof(PadGlow.Bloom),
            padHighlight = "b8e600",
            padFace = "#f5455f",
            padBackground = true,
            ghostPadBackground = true,
        };
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.Equal(PadLook.Minimal, back.PadLook);
        Assert.Equal(PadLook.DualSense, back.GhostPadLook);
        Assert.Equal(PadSourceChoice.Game, back.PadSource);
        Assert.Equal(PadGlow.Bloom, back.PadGlow);
        // Written the same way as the swatches offer them.
        Assert.Equal("#B8E600", back.padHighlight);
        Assert.Equal("#F5455F", back.padFace);
        Assert.True(back.padBackground && back.ghostPadBackground);
    }

    [Fact]
    public void TheOfferedColoursAreTheOwnersAndAlreadyClean()
    {
        Assert.Equal(new[] { "#FFFFFF", "#B8E600", "#3B82F6", "#10B981" }, BoxOptions.PadHighlightChoices);
        Assert.Equal(new[] { "#FFFFFF", "#B8E600", "#3B82F6", "#F5455F" }, BoxOptions.PadFaceChoices);
        foreach (var colour in BoxOptions.PadHighlightChoices.Concat(BoxOptions.PadFaceChoices))
            Assert.Equal(colour, BoxOptions.CleanColour(colour));
        Assert.Equal("#AABBCC", BoxOptions.CleanColour("abc"));
        Assert.Equal("#3B82F6", BoxOptions.CleanColour(" #3b82f6 "));
        Assert.Equal("#000000", BoxOptions.CleanColour("nope", "#000000"));
        Assert.Equal(BoxOptions.DefaultPadColour, BoxOptions.CleanColour(null));
    }

    [Fact]
    public void AutoFollowsTheControllerAndTheGhostFollowsThePlayer()
    {
        var o = new BoxOptions();
        // A DualSense: the owner's photo since 2026-12-12 (the drawn one before).
        Assert.Equal(PadLook.DualSensePhoto, o.ResolvePadLook(PadFamily.DualSense));
        // An Xbox: the black photo since 2026-12-15 (the drawing before).
        Assert.Equal(PadLook.XboxPhotoBlack, o.ResolvePadLook(PadFamily.Xbox));
        // No controller (the game's values) or one not known: the same black photo (the drawing before 2026-12-15).
        Assert.Equal(PadLook.XboxPhotoBlack, o.ResolvePadLook(PadFamily.Unknown));
        Assert.Equal(PadLook.DualSensePhoto, o.ResolveGhostPadLook(PadFamily.DualSense));
        Assert.Equal(PadLook.XboxPhotoBlack, o.ResolveGhostPadLook(PadFamily.Unknown));

        // A look chosen stays, whatever the controller; the ghost's Auto takes it too.
        o.padLook = nameof(PadLook.Minimal);
        Assert.Equal(PadLook.Minimal, o.ResolvePadLook(PadFamily.DualSense));
        Assert.Equal(PadLook.Minimal, o.ResolveGhostPadLook(PadFamily.DualSense));
        o.padLook = nameof(PadLook.Xbox);
        Assert.Equal(PadLook.Xbox, o.ResolveGhostPadLook(PadFamily.DualSense));

        // The ghost's own choice wins over the player's look.
        o.ghostPadLook = nameof(PadLook.DualSense);
        Assert.Equal(PadLook.DualSense, o.ResolveGhostPadLook(PadFamily.Xbox));
        o.ghostPadLook = nameof(PadLook.Minimal);
        Assert.Equal(PadLook.Minimal, o.ResolveGhostPadLook(PadFamily.Unknown));
    }

    /// <summary>Two boxes do not cover each other (touching edges are fine).</summary>
    private static bool Apart(BoxPlacement a, BoxPlacement c)
    {
        const double edge = 1e-9;
        return a.X + a.Width <= c.X + edge || c.X + c.Width <= a.X + edge || a.Y + a.Height <= c.Y + edge || c.Y + c.Height <= a.Y + edge;
    }

    [Fact]
    public void TheControllerBoxesSitClearOfTheOthersAndOutOfTheDefaultPreset()
    {
        var own = Preset.Placement(BoxKind.Pad);
        var ghost = Preset.Placement(BoxKind.GhostPad);
        Assert.Equal(BoxKind.Pad, own.KindValue);
        Assert.Equal(BoxKind.GhostPad, ghost.KindValue);
        // Every other box's place: the default preset's and where each box goes when turned on.
        var others = Preset.Default("x").Boxes
                           .Concat(Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>()
                                       .Where(k => k != BoxKind.Pad && k != BoxKind.GhostPad)
                                       .Select(Preset.Placement))
                           .ToList();
        foreach (var b in new[] { own, ghost })
        {
            var copy = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height };
            copy.Clamp();
            Assert.Equal((b.X, b.Y, b.Width, b.Height), (copy.X, copy.Y, copy.Width, copy.Height));
            foreach (var o in others)
                Assert.True(Apart(b, o), $"{b.Kind} overlaps {o.Kind}");
        }
        Assert.True(Apart(own, ghost));
        // Side by side at the bottom, the player's on the left, about 5:3 at 16:9.
        Assert.Equal(own.Y, ghost.Y);
        Assert.True(own.X + own.Width <= ghost.X);
        Assert.True(own.X < 0.5 && ghost.X + ghost.Width > 0.5);
        Assert.InRange(own.Width * 1920 / (own.Height * 1080), 1.5, 1.9);
        // Off until the player turns them on.
        Assert.DoesNotContain(Preset.Default("x").Boxes, b => b.KindValue == BoxKind.Pad || b.KindValue == BoxKind.GhostPad);
        Assert.DoesNotContain(Preset.Hud("x").Boxes, b => b.KindValue == BoxKind.Pad || b.KindValue == BoxKind.GhostPad);
    }

    [Fact]
    public void ThePlayersBoxShowsDrivingAndTheGhostsInEvents()
    {
        var driving = new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 } };
        Assert.True(BoxRules.ShouldShow(BoxKind.Pad, driving));
        Assert.False(BoxRules.ShouldShow(BoxKind.GhostPad, driving));
        var racing = new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 }, Delta = new DeltaState { InEvent = true } };
        Assert.True(BoxRules.ShouldShow(BoxKind.Pad, racing));
        Assert.True(BoxRules.ShouldShow(BoxKind.GhostPad, racing));
        var menu = new Frame { Fresh = true, Packet = new Packet { IsRaceOn = false } };
        Assert.False(BoxRules.ShouldShow(BoxKind.Pad, menu));
        Assert.False(BoxRules.ShouldShow(BoxKind.GhostPad, menu));
    }
}
