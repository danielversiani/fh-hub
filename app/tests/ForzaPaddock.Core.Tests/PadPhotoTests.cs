using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>The photo DualSense look (2026-12-12): its place among the looks and the maths of the owner's HTML calibration.</summary>
public class PadPhotoTests
{
    [Fact]
    public void ThePhotoLookComesLastSoStoredLooksKeepTheirMeaning()
    {
        Assert.Equal(new[] { "Auto", "DualSense", "Xbox", "Minimal", "DualSensePhoto", "XboxPhotoBlack", "XboxPhotoWhite" }, Enum.GetNames(typeof(PadLook)));
        Assert.Equal(4, (int)PadLook.DualSensePhoto);
        // The photo Xbox looks (2026-12-15) after it, for the same reason.
        Assert.Equal(5, (int)PadLook.XboxPhotoBlack);
        Assert.Equal(6, (int)PadLook.XboxPhotoWhite);

        var chosen = new BoxOptions { padLook = nameof(PadLook.DualSensePhoto), ghostPadLook = nameof(PadLook.DualSense) };
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.Equal(nameof(PadLook.DualSensePhoto), back.padLook);
        Assert.Equal(PadLook.DualSensePhoto, back.PadLook);
        // The drawn DualSense chosen before this version stays the drawn one.
        Assert.Equal(PadLook.DualSense, back.GhostPadLook);
    }

    [Fact]
    public void AutoPicksThePhotoWhereItPickedTheDrawnDualSense()
    {
        var o = new BoxOptions();
        Assert.Equal(PadLook.DualSensePhoto, o.ResolvePadLook(PadFamily.DualSense));
        // Since 2026-12-15 the black photo Xbox where it picked the Xbox drawing.
        Assert.Equal(PadLook.XboxPhotoBlack, o.ResolvePadLook(PadFamily.Xbox));
        Assert.Equal(PadLook.XboxPhotoBlack, o.ResolvePadLook(PadFamily.Unknown));
        Assert.Equal(PadLook.DualSensePhoto, o.ResolveGhostPadLook(PadFamily.DualSense));

        // Chosen looks stay, whatever the controller: the drawn one, and the photo with an Xbox in hand.
        o.padLook = nameof(PadLook.DualSense);
        Assert.Equal(PadLook.DualSense, o.ResolvePadLook(PadFamily.DualSense));
        Assert.Equal(PadLook.DualSense, o.ResolveGhostPadLook(PadFamily.DualSense));
        o.padLook = nameof(PadLook.DualSensePhoto);
        Assert.Equal(PadLook.DualSensePhoto, o.ResolvePadLook(PadFamily.Xbox));
        Assert.Equal(PadLook.DualSensePhoto, o.ResolveGhostPadLook(PadFamily.Unknown));
        o.ghostPadLook = nameof(PadLook.Minimal);
        Assert.Equal(PadLook.Minimal, o.ResolveGhostPadLook(PadFamily.DualSense));
        o.padLook = nameof(PadLook.Auto);
        o.ghostPadLook = nameof(PadLook.DualSensePhoto);
        Assert.Equal(PadLook.DualSensePhoto, o.ResolveGhostPadLook(PadFamily.Xbox));
    }

    [Fact]
    public void TheOptionsOfferEveryLookOnceWithThePhotoFirstOfTheDualSenses()
    {
        Assert.Equal(new[] { PadLook.Auto, PadLook.DualSensePhoto, PadLook.DualSense, PadLook.XboxPhotoBlack, PadLook.XboxPhotoWhite, PadLook.Xbox, PadLook.Minimal },
                     BoxOptions.PadLookChoices);
        Assert.Equal(Enum.GetValues(typeof(PadLook)).Cast<PadLook>().OrderBy(l => l), BoxOptions.PadLookChoices.OrderBy(l => l));
        Assert.True(PadLook.DualSense.IsDualSense());
        Assert.True(PadLook.DualSensePhoto.IsDualSense());
        Assert.False(PadLook.Xbox.IsDualSense());
        Assert.False(PadLook.Auto.IsDualSense());
        Assert.False(PadLook.Minimal.IsDualSense());
        Assert.False(PadLook.XboxPhotoBlack.IsDualSense());
        Assert.True(PadLook.XboxPhotoBlack.IsXboxPhoto());
        Assert.True(PadLook.XboxPhotoWhite.IsXboxPhoto());
        Assert.False(PadLook.Xbox.IsXboxPhoto());
        Assert.False(PadLook.Auto.IsXboxPhoto());
    }

    [Fact]
    public void TheSpritesBoxesAreWhereTheirPixelsWereCutFromThePhoto()
    {
        // The trigger and bumper pictures are crops of the photo at these places, at their own sizes.
        AssertBox(PadPhoto.L2, 276f, 17f, 287f, 176f);
        AssertBox(PadPhoto.R2, 1649f, 17f, 285f, 176f);
        AssertBox(PadPhoto.L1, 244f, 132f, 333f, 190f);
        AssertBox(PadPhoto.R1, 1633f, 132f, 333f, 190f);
        AssertBox(PadPhoto.LeftCap, 628f, 859f, 264f, 222f);
        AssertBox(PadPhoto.RightCap, 1319f, 859f, 264f, 222f);
        // R1 is L1's mirror; the photo is symmetric about its middle.
        var mirrored = PadPhoto.L1.Mirrored();
        Assert.Equal(PadPhoto.R1.X, mirrored.X, 0.5f);
        Assert.Equal(0f, mirrored.Angle);
        Assert.Equal(16f, PadPhoto.Create.Mirrored().Angle);
    }

    [Fact]
    public void TheCapsSitInThePhotosWells()
    {
        // The calibrated caps are centred on the holes measured in the photo (to 3 px).
        Assert.Equal(PadPhoto.LeftWell.X, PadPhoto.LeftCap.CentreX, 3f);
        Assert.Equal(PadPhoto.LeftWell.Y, PadPhoto.LeftCap.CentreY, 3f);
        Assert.Equal(PadPhoto.RightWell.X, PadPhoto.RightCap.CentreX, 3f);
        Assert.Equal(PadPhoto.RightWell.Y, PadPhoto.RightCap.CentreY, 3f);
        Assert.Equal(PadPhoto.Width, PadPhoto.LeftWell.X + PadPhoto.RightWell.X, 0.01f);
    }

    [Fact]
    public void ATriggerTiltsBackAboutItsBottomEdge()
    {
        var rest = PadPhoto.Tilt(0f);
        Assert.Equal(0f, rest.Top, 4);
        Assert.Equal(1f, rest.Bottom, 4);
        // Full: rotateX(-52°) and a 10% drop through the 700 px perspective (worked out by hand: 42.4 and 101.7 of 96.35 px).
        var full = PadPhoto.Tilt(1f);
        Assert.Equal(0.440f, full.Top, 3);
        Assert.Equal(1.0555f, full.Bottom, 3);
        var last = rest;
        for (var p = 0.1f; p <= 1.001f; p += 0.1f)
        {
            var t = PadPhoto.Tilt(p);
            // The top comes down all the way; the bottom drops below the box and stays there (the perspective
            // brings it back a hair past 90%: 1.0566 then 1.0555).
            Assert.True(t.Top > last.Top);
            Assert.InRange(t.Bottom, 1.005f, 1.06f);
            last = t;
        }
        // Barely pressed, the top coming nearer looks a hair taller; pressed, it gets shorter.
        Assert.True(full.Bottom - full.Top < 0.62f);
        Assert.Equal(full.Top, PadPhoto.Tilt(3f).Top);
        Assert.Equal(rest.Top, PadPhoto.Tilt(float.NaN).Top);
    }

    [Fact]
    public void TheArcsFollowTheHtmlPathInItsTurnedBox()
    {
        var arc = PadPhoto.LeftArc;
        // The path's ends (8, 78) and (92, 40) in the box fitted and turned -3° (worked out by hand).
        AssertPoint(114.4f, 268.0f, At(arc, arc.Start));
        AssertPoint(612.7f, 10.4f, At(arc, arc.Start + arc.Sweep));
        Assert.Equal(280.5f, arc.Radius, 0.2f);
        Assert.Equal(60.85f, arc.Thickness, 0.05f);
        Assert.Equal(180f, arc.Sweep);
        // Its highest point is over the trigger, above the photo's top.
        Assert.True(arc.CentreY - arc.Radius < 0f);
        Assert.InRange(At(arc, 270f).X, PadPhoto.L2.X, PadPhoto.L2.X + PadPhoto.L2.W);

        var right = PadPhoto.RightArc;
        AssertPoint(PadPhoto.Width - 114.4f, 268.0f, At(right, right.Start));
        AssertPoint(PadPhoto.Width - 612.7f, 10.4f, At(right, right.Start + right.Sweep));
    }

    [Fact]
    public void ASticksCapMovesTurnsAndGlowsWithThePush()
    {
        var rest = PadPhoto.Stick(0f, 0f);
        Assert.Equal((0f, 0f, 1f, 1f), rest);
        var right = PadPhoto.Stick(1f, 0f);
        Assert.Equal(0.26f * 0.85f, right.X, 4);
        Assert.Equal(0f, right.Y, 4);
        Assert.Equal((float)Math.Cos(24 * Math.PI / 180), right.ScaleX, 4);
        // +Y is up: the cap goes up the screen, foreshortened by the 35° view.
        var up = PadPhoto.Stick(0f, 1f);
        Assert.Equal(-0.26f * 0.7f, up.Y, 4);
        Assert.Equal(PadPhoto.Stick(1f, 1f), PadPhoto.Stick(5f, 9f));
        Assert.Equal(rest, PadPhoto.Stick(float.NaN, float.NaN));

        Assert.Equal(0f, PadPhoto.Halo(0f, 0f));
        Assert.Equal(0.75f, PadPhoto.Halo(-1f, 0f), 4);
        Assert.Equal(0.75f, PadPhoto.Halo(1f, 1f), 4);
        Assert.Equal(0.375f, PadPhoto.Halo(0f, 0.5f), 4);
    }

    private static (float X, float Y) At(PhotoArc arc, float degrees)
    {
        var a = degrees * Math.PI / 180.0;
        return (arc.CentreX + arc.Radius * (float)Math.Cos(a), arc.CentreY + arc.Radius * (float)Math.Sin(a));
    }

    private static void AssertPoint(float x, float y, (float X, float Y) actual)
    {
        Assert.Equal(x, actual.X, 0.2f);
        Assert.Equal(y, actual.Y, 0.2f);
    }

    private static void AssertBox(PhotoBox box, float x, float y, float w, float h)
    {
        Assert.Equal(x, box.X, 0.6f);
        Assert.Equal(y, box.Y, 0.6f);
        Assert.Equal(w, box.W, 0.6f);
        Assert.Equal(h, box.H, 0.6f);
    }
}
