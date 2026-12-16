using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>Each overlay's own opacity (the owner's request of 2026-12-08).</summary>
public sealed class BoxStyleTests
{
    [Fact]
    public void A_box_follows_the_shared_opacity_until_given_its_own()
    {
        var style = new BoxStyle { boxOpacity = 0.8f };
        Assert.Null(style.OwnOpacityOf(BoxKind.Tunes));
        Assert.Equal(0.8f, style.BoxOpacityOf(BoxKind.Tunes), 3);

        style.SetOwnOpacity(BoxKind.Tunes, 1f);
        style.SetOwnOpacity(BoxKind.Radar, 0.55f);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Tunes), 3);
        Assert.Equal(0.55f, style.BoxOpacityOf(BoxKind.Radar), 3);
        Assert.Equal(0.8f, style.BoxOpacityOf(BoxKind.Inputs), 3);
        Assert.Equal(255, style.WindowAlphaOf(BoxKind.Tunes));
        Assert.Equal(140, style.WindowAlphaOf(BoxKind.Radar));

        // Changing the shared one leaves the boxes with their own alone.
        style.boxOpacity = 0.6f;
        Assert.Equal(0.55f, style.BoxOpacityOf(BoxKind.Radar), 3);
        Assert.Equal(0.6f, style.BoxOpacityOf(BoxKind.Car), 3);

        // Back to following the others.
        style.SetOwnOpacity(BoxKind.Radar, null);
        style.SetOwnOpacity(BoxKind.Tunes, null);
        Assert.Null(style.ownOpacity);
        Assert.Equal(0.6f, style.BoxOpacityOf(BoxKind.Radar), 3);
    }

    [Fact]
    public void The_speedometer_stays_whole_unless_given_its_own()
    {
        var style = new BoxStyle { boxOpacity = 0.7f };
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Speedometer), 3);
        style.SetOwnOpacity(BoxKind.Speedometer, 0.75f);
        Assert.Equal(0.75f, style.BoxOpacityOf(BoxKind.Speedometer), 3);
    }

    [Fact]
    public void Every_extra_speedometer_is_whole_until_given_its_own_opacity()
    {
        // More than one speedometer (2026-12-13): each like the first, and each with its own.
        var style = new BoxStyle { boxOpacity = 0.6f };
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Speedometer2), 3);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Speedometer3), 3);
        style.SetOwnOpacity(BoxKind.Speedometer2, 0.7f);
        Assert.Equal(0.7f, style.BoxOpacityOf(BoxKind.Speedometer2), 3);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Speedometer), 3);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Speedometer3), 3);
        // Kept when the settings are read again, like any box's; a speedometer this version does not know is dropped.
        style.ownOpacity!.Add(new OwnOpacity { box = "Speedometer9", opacity = 0.8f });
        style.Clean();
        Assert.Equal(new[] { "Speedometer2" }, style.ownOpacity!.Select(o => o.box));
        Assert.Equal(0.7f, style.BoxOpacityOf(BoxKind.Speedometer2), 3);
    }

    [Fact]
    public void Own_opacities_are_kept_within_half_and_whole()
    {
        var style = new BoxStyle();
        style.SetOwnOpacity(BoxKind.Tunes, 0.2f);
        Assert.Equal(BoxStyle.MinBoxOpacity, style.BoxOpacityOf(BoxKind.Tunes), 3);
        style.SetOwnOpacity(BoxKind.Tunes, 3f);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Tunes), 3);
    }

    [Fact]
    public void Clean_drops_unknown_boxes_and_repeats()
    {
        var style = new BoxStyle
        {
            ownOpacity = new List<OwnOpacity>
            {
                new OwnOpacity { box = "Tunes", opacity = 0.9f },
                new OwnOpacity { box = "Tunes", opacity = 0.7f },
                new OwnOpacity { box = "Nothing", opacity = 0.7f },
                new OwnOpacity { box = "3", opacity = 0.7f },
                new OwnOpacity { box = "Radar", opacity = float.NaN },
            },
        };
        style.Clean();
        Assert.Equal(2, style.ownOpacity!.Count);
        Assert.Equal(0.7f, style.BoxOpacityOf(BoxKind.Tunes), 3);
        Assert.Equal(1f, style.BoxOpacityOf(BoxKind.Radar), 3);
    }

    [Fact]
    public void Copies_do_not_share_own_opacities_and_survive_the_file()
    {
        var style = new BoxStyle();
        style.SetOwnOpacity(BoxKind.Tunes, 0.9f);
        var copy = style.Copy();
        copy.SetOwnOpacity(BoxKind.Tunes, 0.6f);
        Assert.Equal(0.9f, style.BoxOpacityOf(BoxKind.Tunes), 3);

        var read = Json.Read<BoxStyle>(Json.Write(style))!;
        Assert.Equal(0.9f, read.BoxOpacityOf(BoxKind.Tunes), 3);

        // A style saved before 2026-12-08 has none: every box follows the shared one.
        var old = Json.Read<BoxStyle>("{\"fill\":\"Box\",\"boxOpacity\":0.7}")!;
        Assert.Null(old.ownOpacity);
        Assert.Equal(0.7f, old.BoxOpacityOf(BoxKind.Radar), 3);
    }
    [Fact]
    public void Each_box_has_its_own_background_and_keeps_the_old_shared_one_until_set()
    {
        // A style saved before 2026-12-08 had one background opacity for all boxes.
        var style = Json.Read<BoxStyle>("{\"fill\":\"Box\",\"opacity\":0.7}")!;
        Assert.Null(style.ownBackground);
        Assert.Equal(0.7f, style.BackgroundOf(BoxKind.Tunes), 3);
        Assert.Same(style, style.ForBox(BoxKind.Tunes));

        style.SetBackground(BoxKind.Tunes, 1f);
        style.SetBackground(BoxKind.Radar, 0.2f);
        Assert.Equal(1f, style.BackgroundOf(BoxKind.Tunes), 3);
        Assert.Equal(0.2f, style.BackgroundOf(BoxKind.Radar), 3);
        Assert.Equal(0.7f, style.BackgroundOf(BoxKind.Inputs), 3);

        // Drawing a box takes its own; the shared style is left as it was.
        var radar = style.ForBox(BoxKind.Radar);
        Assert.Equal(0.2f, radar.opacity, 3);
        Assert.True(radar.TextNeedsShadow);
        Assert.False(style.ForBox(BoxKind.Tunes).TextNeedsShadow);
        Assert.Equal(0.7f, style.opacity, 3);

        // Set again: one entry per box, within 0–100%.
        style.SetBackground(BoxKind.Radar, 1.5f);
        style.SetBackground(BoxKind.Car, -1f);
        Assert.Equal(1f, style.BackgroundOf(BoxKind.Radar), 3);
        Assert.Equal(0f, style.BackgroundOf(BoxKind.Car), 3);
        Assert.Equal(3, style.ownBackground!.Count);

        var read = Json.Read<BoxStyle>(Json.Write(style))!;
        Assert.Equal(1f, read.BackgroundOf(BoxKind.Tunes), 3);
        Assert.Equal(0f, read.BackgroundOf(BoxKind.Car), 3);
        var copy = style.Copy();
        copy.SetBackground(BoxKind.Tunes, 0.4f);
        Assert.Equal(1f, style.BackgroundOf(BoxKind.Tunes), 3);
    }

    [Fact]
    public void Clean_keeps_one_background_per_existing_box()
    {
        var style = new BoxStyle
        {
            opacity = 0.6f,
            ownBackground = new List<OwnOpacity>
            {
                new OwnOpacity { box = "Tunes", opacity = 0.9f },
                new OwnOpacity { box = "Tunes", opacity = 0.3f },
                new OwnOpacity { box = "Nothing", opacity = 0.7f },
                new OwnOpacity { box = "Radar", opacity = float.NaN },
            },
        };
        style.Clean();
        Assert.Equal(2, style.ownBackground!.Count);
        Assert.Equal(0.3f, style.BackgroundOf(BoxKind.Tunes), 3);
        Assert.Equal(0.6f, style.BackgroundOf(BoxKind.Radar), 3);
        style.ownBackground = new List<OwnOpacity> { new OwnOpacity { box = "x" } };
        style.Clean();
        Assert.Null(style.ownBackground);
    }
}
