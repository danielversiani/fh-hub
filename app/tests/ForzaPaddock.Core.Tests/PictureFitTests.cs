using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

public class PictureFitTests
{
    /// <summary>A box that takes this share of a screen or scene, in pixels, as the app sizes it.</summary>
    private static (int width, int height) Box(double w, double h, int screenWidth, int screenHeight) =>
        ((int)Math.Round(w * screenWidth), (int)Math.Round(h * screenHeight));

    private static bool Reused(double w, double h, (int, int) screen, (int, int) scene)
    {
        var drawn = Box(w, h, screen.Item1, screen.Item2);
        var wanted = Box(w, h, scene.Item1, scene.Item2);
        return PictureFit.CanStandIn(drawn.width, drawn.height, wanted.width, wanted.height);
    }

    [Theory]
    [InlineData(0.2, 0.2)]
    [InlineData(0.137, 0.061)]
    [InlineData(0.041, 0.43)]
    [InlineData(0.4, 0.05)]
    public void ThePictureOnTheScreenIsReusedWhenTheSceneHasItsShape(double w, double h)
    {
        Assert.True(Reused(w, h, (3440, 1440), (3440, 1440)));
        Assert.True(Reused(w, h, (2560, 1440), (1920, 1080)));
        Assert.True(Reused(w, h, (3840, 2160), (1280, 720)));
    }

    [Theory]
    [InlineData(0.2, 0.2)]
    [InlineData(0.137, 0.061)]
    [InlineData(0.041, 0.43)]
    public void AnotherShapeIsDrawnAgain(double w, double h)
    {
        // Bigger on both sides, but 21:9 against 16:9 (the owner's screen and the app's old sizes).
        Assert.False(Reused(w, h, (3440, 1440), (2560, 1440)));
        Assert.False(Reused(w, h, (3440, 1440), (1920, 1080)));
        Assert.False(Reused(w, h, (5120, 1440), (3440, 1440)));
    }

    [Fact]
    public void ASmallerPictureIsDrawnAgain()
    {
        Assert.False(Reused(0.2, 0.2, (1920, 1080), (2560, 1440)));
        Assert.False(Reused(0.2, 0.2, (2560, 1080), (3440, 1440)));
    }

    [Fact]
    public void ABoxThatKeepsItsOwnShapeIsReusedAcrossShapes()
    {
        // The delta bar and the speedometer: the height follows the width, whatever the screen.
        const double aspect = 0.117;
        var drawn = (int)Math.Round(0.4 * 3440);
        var wanted = (int)Math.Round(0.4 * 1920);
        Assert.True(PictureFit.CanStandIn(drawn, (int)Math.Round(drawn * aspect), wanted, (int)Math.Round(wanted * aspect)));
    }

    [Fact]
    public void AnEmptySizeIsNeverMatched() => Assert.False(PictureFit.CanStandIn(100, 100, 0, 0));
}
