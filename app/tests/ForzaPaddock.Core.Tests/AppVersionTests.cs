using ForzaPaddock.Core;

namespace ForzaPaddock.Core.Tests;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("0.1.1-beta.2", "0.1.0-beta.1")]
    [InlineData("0.1.1-beta.10", "0.1.1-beta.2")]
    [InlineData("0.1.1", "0.1.1-beta.9")]
    [InlineData("0.2.0-beta.1", "0.1.9")]
    [InlineData("1.0.0", "0.99.99")]
    [InlineData("0.1.1-rc.1", "0.1.1-beta.3")]
    [InlineData("0.1.1-beta.2.1", "0.1.1-beta.2")]
    [InlineData("v0.1.1-beta.2", "0.1.1-beta.1+abc123")]
    public void A_later_version_is_newer(string candidate, string current)
    {
        Assert.True(AppVersion.IsNewer(candidate, current));
        Assert.False(AppVersion.IsNewer(current, candidate));
    }

    [Theory]
    [InlineData("0.1.1-beta.2", "0.1.1-beta.2")]
    [InlineData("0.1.1", "0.1.1.0")]
    [InlineData("0.1.1-beta.2", "0.1.1-beta.2+abc")]
    public void The_same_version_is_not_newer(string a, string b)
    {
        Assert.False(AppVersion.IsNewer(a, b));
        Assert.False(AppVersion.IsNewer(b, a));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("beta")]
    [InlineData("1.x.0")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0-beta..1")]
    public void Something_that_is_not_a_version_never_asks_for_an_update(string? text)
    {
        Assert.False(AppVersion.IsNewer(text, "0.1.0-beta.1"));
        Assert.False(AppVersion.IsNewer("9.9.9", text));
    }

    [Fact]
    public void The_sites_file_gives_the_version()
    {
        Assert.Equal("0.1.1-beta.2", AppVersion.FromSite("{\"version\":\"0.1.1-beta.2\",\"page\":\"/app/\"}"));
        Assert.Null(AppVersion.FromSite("{\"version\":\"soon\"}"));
        Assert.Null(AppVersion.FromSite("<html>not json</html>"));
        Assert.Null(AppVersion.FromSite("{}"));
    }
}
