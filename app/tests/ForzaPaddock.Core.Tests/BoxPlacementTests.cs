using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Where a box goes when it is turned on, on screens of other shapes (2026-12-21): the round G-force radar gets a square
/// box on any screen, as tall as at 16:9 and in the same middle; the other boxes keep their place.
/// </summary>
public class BoxPlacementTests
{
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    [InlineData(2560, 1080)]
    [InlineData(1600, 1200)]
    public void TheGForceRadarIsSquareOnAnyScreen(int width, int height)
    {
        var b = Preset.PlacementOn(BoxKind.GForce, width / (double)height);
        Assert.Equal(b.Width * width, b.Height * height, 6);
        var standard = Preset.Placement(BoxKind.GForce);
        Assert.Equal(standard.Height, b.Height, 9);
        Assert.Equal(standard.X + standard.Width / 2, b.X + b.Width / 2, 9);
    }

    [Fact]
    public void At16By9ItIsTheUsualPlace()
    {
        var b = Preset.PlacementOn(BoxKind.GForce, 16.0 / 9.0);
        var standard = Preset.Placement(BoxKind.GForce);
        Assert.Equal(standard.X, b.X, 9);
        Assert.Equal(standard.Width, b.Width, 9);
    }

    [Theory]
    [InlineData(BoxKind.Tunes)]
    [InlineData(BoxKind.Speedometer3)]
    [InlineData(BoxKind.Races)]
    public void OtherBoxesKeepTheirPlace(BoxKind kind)
    {
        var b = Preset.PlacementOn(kind, 3440 / 1440.0);
        var standard = Preset.Placement(kind);
        Assert.Equal((standard.X, standard.Y, standard.Width, standard.Height), (b.X, b.Y, b.Width, b.Height));
    }

    [Fact]
    public void NoShapeKnownKeepsThePlace()
    {
        var b = Preset.PlacementOn(BoxKind.GForce, 0);
        Assert.Equal(Preset.Placement(BoxKind.GForce).Width, b.Width, 9);
    }
}
