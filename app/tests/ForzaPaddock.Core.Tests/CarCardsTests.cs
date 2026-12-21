using ForzaPaddock.Core.Look;

namespace ForzaPaddock.Core.Tests;

/// <summary>The rules of the car's cards (the owner, 2026-12-19): the year, the code, the tunes' columns and rows.</summary>
public sealed class CarCardsTests
{
    [Theory]
    [InlineData("1987 FIAT Panda", "1987", "FIAT Panda")]
    [InlineData("FIAT Panda", "", "FIAT Panda")]
    [InlineData("2000GT Toyota", "", "2000GT Toyota")]
    [InlineData("9110 Something", "", "9110 Something")]
    [InlineData("1987", "", "1987")]
    public void TheYearLeavesTheName(string whole, string year, string name)
    {
        Assert.Equal((year, name), CarCards.SplitYear(whole));
    }

    [Theory]
    [InlineData("118442905", "118 442 905")]
    [InlineData("118 442 905", "118 442 905")]
    [InlineData("12345", "12345")]
    [InlineData("11844290X", "11844290X")]
    public void TheCodeIsWrittenInThrees(string code, string written)
    {
        Assert.Equal(written, CarCards.ShareCode(code));
    }

    [Fact]
    public void TheSurfaceGivesWayFirstThenTheClass()
    {
        var wide = CarCards.Columns(532f, 250f, 105f, 34f, 60f, 12f);
        Assert.True(wide.Class && wide.Surface);
        Assert.Equal(532f - 105f - 34f - 60f - 36f, wide.Name);
        var middle = CarCards.Columns(300f, 250f, 105f, 34f, 60f, 12f);
        Assert.True(middle.Class);
        Assert.False(middle.Surface);
        var narrow = CarCards.Columns(200f, 250f, 105f, 34f, 60f, 12f);
        Assert.False(narrow.Class || narrow.Surface);
        Assert.Equal(83f, narrow.Name);
        // Short names need no more than their own width.
        Assert.True(CarCards.Columns(300f, 50f, 105f, 34f, 60f, 12f).Surface);
    }

    [Fact]
    public void TheRowsFillTheHeightAndTheTunerJoinsTheNameWhenItIsShort()
    {
        var many = CarCards.Rows(180f, 11, 43f, 26f, 1.5f);
        Assert.Equal(4, many.Shown);
        Assert.Equal(45f, many.Height);
        Assert.True(many.TwoLines);

        var few = CarCards.Rows(400f, 3, 43f, 26f, 1.5f);
        Assert.Equal(3, few.Shown);
        Assert.Equal(64.5f, few.Height);

        var low = CarCards.Rows(60f, 11, 43f, 26f, 1.5f);
        Assert.False(low.TwoLines);
        Assert.Equal(2, low.Shown);

        Assert.Equal(1, CarCards.Rows(10f, 5, 43f, 26f, 1.5f).Shown);
        Assert.Equal(0, CarCards.Rows(100f, 0, 43f, 26f, 1.5f).Shown);
        // One tune keeps its two lines where one tall row fits.
        Assert.True(CarCards.Rows(50f, 1, 43f, 26f, 1.5f).TwoLines);
    }
}
