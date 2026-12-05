using ForzaPaddock.Core.Look;

namespace ForzaPaddock.Core.Tests;

public sealed class AppLookTests
{
    [Theory]
    [InlineData("#caff02", 0xcaff02)]
    [InlineData("caff02", 0xcaff02)]
    [InlineData("#FFF", 0xffffff)]
    [InlineData(" #4da3ff ", 0x4da3ff)]
    public void Reads_colour_codes(string text, int rgb)
    {
        Assert.True(AppLook.TryParse(text, out var read));
        Assert.Equal(rgb, read);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#gg0000")]
    [InlineData("#1234567")]
    public void Refuses_what_is_not_a_colour(string text) => Assert.False(AppLook.TryParse(text, out _));

    [Theory]
    [InlineData("#caff02", true)]
    [InlineData("#f2f4f5", true)]
    [InlineData("#4da3ff", true)]
    [InlineData("#1e3a8a", false)]
    [InlineData("#000000", false)]
    public void Picks_the_more_legible_text(string accent, bool dark)
    {
        var look = new AppLook();
        look.UseCustom(accent, "");
        Assert.Equal(dark, look.DarkText);
    }

    [Fact]
    public void Two_tones_take_the_darker_one_for_the_text()
    {
        var look = new AppLook();
        look.UseCustom("#f2f4f5", "#1e3a8a");
        Assert.False(look.DarkText);
        look.textOnAccent = "dark";
        Assert.True(look.DarkText);
    }

    [Fact]
    public void Custom_colours_that_match_a_ready_accent_are_named_after_it()
    {
        var look = new AppLook();
        look.UseCustom("#FF71CE", "#01cdfe");
        Assert.Equal("vaporwave", look.preset);
        look.UseCustom("#123456", "");
        Assert.Equal("custom", look.preset);
        Assert.False(look.TwoTone);
    }

    [Fact]
    public void A_hand_written_file_comes_back_usable()
    {
        var look = new AppLook { accent = "nope", accent2 = "#caff02", textOnAccent = "x", textSize = 500, preset = "blue" };
        look.Clean();
        Assert.Equal(AppLook.DefaultAccent, look.accent);
        Assert.Equal("", look.accent2);
        Assert.Equal("auto", look.textOnAccent);
        Assert.Equal(AppLook.MaxTextSize, look.textSize);
        Assert.Equal("lime", look.preset);
    }

    [Fact]
    public void Every_ready_accent_is_a_colour_and_reads_with_dark_text()
    {
        foreach (var p in AppLook.Presets)
        {
            var look = new AppLook();
            look.Use(p);
            look.Clean();
            Assert.Equal(p.Key, look.preset);
            Assert.True(look.DarkText, p.Key);
        }
    }
}
