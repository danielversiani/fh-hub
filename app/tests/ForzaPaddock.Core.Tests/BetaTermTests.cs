using System;
using ForzaPaddock.Core;
using Xunit;

namespace ForzaPaddock.Core.Tests;

public class BetaTermTests
{
    private static readonly DateTime Built = new DateTime(2026, 12, 21);

    [Fact]
    public void ABetaWorksFortyFiveDaysAndWarnsInTheLastSeven()
    {
        var first = BetaTerm.Of("0.1.1-beta.6", Built, Built, null);
        Assert.Equal(BetaTerm.State.Fine, first.Is);
        Assert.Equal(45, first.DaysLeft);
        Assert.Equal(BetaTerm.State.Fine, BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(37), null).Is);
        var warn = BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(38), null);
        Assert.Equal(BetaTerm.State.Ending, warn.Is);
        Assert.Equal(7, warn.DaysLeft);
        Assert.Equal(1, BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(44).AddHours(23), null).DaysLeft);
        var over = BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(45), null);
        Assert.Equal(BetaTerm.State.Over, over.Is);
        Assert.False(over.Retired);
    }

    [Fact]
    public void TheSiteCanRetireABetaSooner()
    {
        var retired = BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(2), "0.1.1-beta.7");
        Assert.Equal(BetaTerm.State.Over, retired.Is);
        Assert.True(retired.Retired);
        // The same or an older accepted beta changes nothing.
        Assert.Equal(BetaTerm.State.Fine, BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(2), "0.1.1-beta.6").Is);
        Assert.Equal(BetaTerm.State.Fine, BetaTerm.Of("0.1.1-beta.6", Built, Built.AddDays(2), "0.1.1-beta.5").Is);
    }

    [Fact]
    public void AFinalVersionOrAnUnknownBuildDayNeverEnds()
    {
        Assert.Equal(BetaTerm.State.None, BetaTerm.Of("0.2.0", Built, Built.AddDays(400), "0.3.0-beta.1").Is);
        Assert.Equal(BetaTerm.State.None, BetaTerm.Of("0.1.1-beta.6", null, Built.AddDays(400), null).Is);
    }

    [Fact]
    public void AClockTurnedBackGivesNoMoreDays()
    {
        Assert.Equal(Built.AddDays(30), BetaTerm.Today(Built.AddDays(1), Built.AddDays(30)));
        Assert.Equal(Built.AddDays(31), BetaTerm.Today(Built.AddDays(31).AddHours(5), Built.AddDays(30)));
        Assert.Equal(Built, BetaTerm.Today(Built, null));
    }

    [Fact]
    public void TheSiteNamesTheOldestAcceptedBeta()
    {
        Assert.Equal("0.1.1-beta.6", AppVersion.OldestBetaFromSite("{\"version\":\"0.1.1-beta.6\",\"oldestBeta\":\"0.1.1-beta.6\"}"));
        Assert.Null(AppVersion.OldestBetaFromSite("{\"version\":\"0.1.1-beta.6\"}"));
        Assert.Equal("0.1.1-beta.6", AppVersion.FromSite("{\"version\":\"0.1.1-beta.6\",\"oldestBeta\":\"x\"}"));
    }
}
