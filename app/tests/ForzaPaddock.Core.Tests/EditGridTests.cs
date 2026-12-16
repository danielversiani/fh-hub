using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The edit grid's magnet (the owner, 2026-12-15: "Com ímã"), the car box's "when it shows" and the free colours.</summary>
public class EditGridTests
{
    private static readonly SnapRect Screen1440 = new(0, 0, 3440, 1440);
    private static readonly SnapRect[] Alone = new SnapRect[0];

    private static SnapRect Box(int x, int y, int w, int h) => new(x, y, x + w, y + h);

    [Fact]
    public void TheGridStartsAtTheScreensCentreAndGoesOutwards()
    {
        var across = GridSnap.Lines(0, 3440, 32);
        Assert.Contains(1720, across);
        Assert.Equal(24, across[0]);
        Assert.True(across[^1] < 3440);
        Assert.All(across, x => Assert.Equal(0, (x - 1720) % 32));
        // On a screen to the right of another, the lines follow that screen.
        Assert.Contains(1920 + 960, GridSnap.Lines(1920, 3840, 48));
        Assert.Empty(GridSnap.Lines(10, 10, 32));
    }

    [Fact]
    public void OnlyTheOfferedSizesAreKept()
    {
        Assert.Equal(16, GridSnap.CleanSize(16));
        Assert.Equal(GridSnap.DefaultSize, GridSnap.CleanSize(0));
        Assert.Equal(GridSnap.DefaultSize, GridSnap.CleanSize(33));
        Assert.Contains(GridSnap.DefaultSize, GridSnap.SizeChoices);
    }

    [Fact]
    public void TheReachGrowsWithTheScreen()
    {
        Assert.Equal(8, GridSnap.Reach(1080));
        Assert.Equal(11, GridSnap.Reach(1440));
        Assert.Equal(6, GridSnap.Reach(400));
    }

    [Fact]
    public void ABoxNearTheCentreLandsCentred()
    {
        // 400 px wide, its centre 6 px left of the screen's: it lands with its centre on it.
        var moved = GridSnap.Move(Box(1514, 300, 400, 200), Screen1440, Alone, 32, grid: true, reach: 11);
        Assert.Equal(1720, moved.CentreX);
        Assert.Equal(400, moved.Width);
        Assert.Equal(200, moved.Height);
    }

    [Fact]
    public void ABoxLandsOnTheGridWhenNothingStrongerIsNear()
    {
        // Left edge at 90: the grid lines are at 88 and 120 (from 1720 every 32), the nearest wins. Down, its centre
        // (430) is 2 px from the line at 432 (from 720 every 32): nearer than its top or bottom to any line.
        var moved = GridSnap.Move(Box(90, 405, 100, 50), Screen1440, Alone, 32, grid: true, reach: 11);
        Assert.Equal(88, moved.Left);
        Assert.Equal(432, moved.CentreY);
        // Without the grid shown, its lines do not pull.
        var free = GridSnap.Move(Box(90, 405, 100, 50), Screen1440, Alone, 32, grid: false, reach: 11);
        Assert.Equal(90, free.Left);
        Assert.Equal(405, free.Top);
    }

    [Fact]
    public void TheScreensEdgesAndOtherBoxesWinOverTheGrid()
    {
        // Its left edge 5 px from the screen's, its centre 1 px from a grid line (at 56): the screen's edge wins.
        Assert.Equal(0, GridSnap.Move(Box(5, 600, 100, 50), Screen1440, Alone, 32, true, 11).Left);
        // Another box's right edge at 1000: a box dropped 7 px right of it lines up with it.
        var other = new[] { Box(800, 100, 200, 100) };
        var moved = GridSnap.Move(Box(1007, 700, 120, 60), Screen1440, other, 32, true, 11);
        Assert.Equal(1000, moved.Left);
    }

    [Fact]
    public void FarFromEveryLineTheBoxStaysWhereItWasPut()
    {
        var put = Box(1100, 610, 150, 37);
        Assert.Equal(put, GridSnap.Move(put, Screen1440, Alone, 64, grid: true, reach: 6));
    }

    [Fact]
    public void ResizingMovesOnlyTheRightAndBottomEdges()
    {
        var resized = GridSnap.Resize(Box(88, 408, 103, 51), Screen1440, Alone, 32, true, 11);
        Assert.Equal(88, resized.Left);
        Assert.Equal(408, resized.Top);
        Assert.Equal(184, resized.Right);
        Assert.Equal(464, resized.Bottom);
    }

    [Fact]
    public void ABoxThatKeepsItsShapeTakesTheNearerEdge()
    {
        // Height over width 0.5: the right edge (314) is 2 px from a line, the bottom (521) 7 px: the width wins.
        var resized = GridSnap.Resize(Box(88, 408, 226, 113), Screen1440, Alone, 32, true, 11, aspect: 0.5);
        Assert.Equal(312, resized.Right);
        Assert.Equal(112, resized.Height);
        // The right edge (296) far from every line, the bottom (523) 5 px from one: the width follows the height.
        var byHeight = GridSnap.Resize(Box(88, 408, 208, 115), Screen1440, Alone, 32, true, 11, aspect: 0.5);
        Assert.Equal(528, byHeight.Bottom);
        Assert.Equal(240, byHeight.Width);
    }

    [Fact]
    public void TheMagnetNeverMakesABoxSmallerThanItsSmallest()
    {
        // 61 px wide, 5 px past another box's left edge at 56: with 60 px the smallest, the right edge stays.
        var other = new[] { new SnapRect(56, 500, 300, 600) };
        var resized = GridSnap.Resize(Box(0, 0, 61, 40), new SnapRect(0, 0, 1920, 1080), other, 8, true, 8, minWidth: 60, minHeight: 30);
        Assert.Equal(61, resized.Width);
        Assert.True(resized.Height >= 30);
    }

    [Fact]
    public void TheCarBoxCanStayWhileDriving()
    {
        var session = new TelemetrySession();
        long now = 0;
        Frame? moving = null;
        foreach (var p in SyntheticDrive.Event(1))
        {
            now += 16;
            session.Update(p, now);
            // Well past the car change, at speed.
            if (now > TelemetrySession.CarShowMs + 2000 && p.SpeedKmh > 60f)
            {
                moving = session.Snapshot(now);
                break;
            }
        }
        Assert.NotNull(moving);
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, moving!));
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, moving!, CarBoxShow.Change));
        Assert.True(BoxRules.ShouldShow(BoxKind.Car, moving!, CarBoxShow.Driving));
        // In the menus (the game sends no car) and with no packets (a loading screen), never.
        var menu = new TelemetrySession();
        menu.Update(new Packet { IsRaceOn = false, CarOrdinal = 0 }, 0);
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, menu.Snapshot(10), CarBoxShow.Driving));
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, session.Snapshot(now + TelemetrySession.FreshMs + 500), CarBoxShow.Driving));
    }

    [Fact]
    public void OldOptionsKeepTheCarBoxAndTheBarAsTheyWere()
    {
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Wheel\",\"lapsBar\":true}")!;
        old.Clean();
        Assert.Equal(CarBoxShow.Change, old.CarShow);
        Assert.Equal(BoxOptions.DefaultLapsBarColour, old.lapsBarColour);
        Assert.Equal(BoxOptions.DefaultLapsBarColour, BoxOptions.LapsBarChoices[0]);
    }

    [Fact]
    public void AnyColourIsKeptAndABrokenOneFallsBack()
    {
        var options = Json.Read<BoxOptions>("{\"carShow\":\"Driving\",\"lapsBarColour\":\"#12ab34\",\"padHighlight\":\"#7F00FF\",\"padFace\":\"abc\"}")!;
        options.Clean();
        Assert.Equal(CarBoxShow.Driving, options.CarShow);
        Assert.Equal("#12AB34", options.lapsBarColour);
        Assert.Equal("#7F00FF", options.padHighlight);
        Assert.Equal("#AABBCC", options.padFace);
        var broken = Json.Read<BoxOptions>("{\"carShow\":\"Sometimes\",\"lapsBarColour\":\"lime\"}")!;
        broken.Clean();
        Assert.Equal(CarBoxShow.Change, broken.CarShow);
        Assert.Equal(BoxOptions.DefaultLapsBarColour, broken.lapsBarColour);
        // The new options go into a preset's snapshot (they are not app-wide).
        Assert.DoesNotContain(nameof(BoxOptions.carShow), BoxOptions.AppWide);
        Assert.DoesNotContain(nameof(BoxOptions.lapsBarColour), BoxOptions.AppWide);
    }
}
