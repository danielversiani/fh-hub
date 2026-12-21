using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>The Home's "Primeiros passos" card (item A10 of the UX pass, 2026-12-18): when it shows and when it goes.</summary>
public class FirstStepsTests
{
    [Fact]
    public void AFreshInstallShowsTheCardWithNothingDone()
    {
        var steps = new FirstSteps();
        Assert.False(steps.editOpened);
        Assert.False(steps.dismissed);
        Assert.True(steps.Shown(receiving: false, overlaysOn: false));
        // Data Out and the overlays alone are not the three.
        Assert.False(steps.AllDone(receiving: true, overlaysOn: true));
        Assert.True(steps.Shown(receiving: true, overlaysOn: true));
    }

    [Fact]
    public void TheCardStaysWhileAStepIsMissing()
    {
        var steps = new FirstSteps();
        steps.MarkEditOpened();
        Assert.True(steps.Shown(receiving: true, overlaysOn: false));
        Assert.True(steps.Shown(receiving: false, overlaysOn: true));
        Assert.False(steps.Shown(receiving: true, overlaysOn: true));
    }

    [Fact]
    public void TheEditModeCountsOnceAndIsWorthWritingOnlyTheFirstTime()
    {
        var steps = new FirstSteps();
        Assert.True(steps.MarkEditOpened());
        Assert.False(steps.MarkEditOpened());
        Assert.True(steps.editOpened);
    }

    [Fact]
    public void TheButtonPutsTheCardAwayForGood()
    {
        var steps = new FirstSteps();
        Assert.True(steps.Dismiss());
        Assert.False(steps.Dismiss());
        Assert.False(steps.Shown(receiving: false, overlaysOn: false));
        // Done later or not, it never comes back.
        steps.MarkEditOpened();
        Assert.False(steps.Shown(receiving: true, overlaysOn: true));
        Assert.False(steps.Shown(receiving: false, overlaysOn: false));
    }

    [Fact]
    public void TheThreeStepsDoneTogetherPutTheCardAwayAndKeepItAway()
    {
        var steps = new FirstSteps();
        Assert.False(steps.Settle(receiving: true, overlaysOn: true));
        Assert.False(steps.dismissed);
        steps.MarkEditOpened();
        Assert.False(steps.Settle(receiving: true, overlaysOn: false));
        Assert.False(steps.Settle(receiving: false, overlaysOn: true));
        Assert.True(steps.Settle(receiving: true, overlaysOn: true));
        Assert.True(steps.dismissed);
        // Written once: the next tick has nothing to save.
        Assert.False(steps.Settle(receiving: true, overlaysOn: true));
        // Data Out stopping later (the game closed) never brings the card back.
        Assert.False(steps.Shown(receiving: false, overlaysOn: true));
    }

    [Fact]
    public void AnOlderOrEmptySettingsEntryReadsAsAFreshOne()
    {
        // settings.json written before 2026-12-18 has no FirstSteps member at all (the app's defaults stand); one
        // written as "{}" or with the flags comes back as it was, and a round trip keeps it.
        var empty = Json.Read<FirstSteps>("{}")!;
        Assert.False(empty.editOpened);
        Assert.False(empty.dismissed);
        Assert.True(empty.Shown(receiving: false, overlaysOn: false));

        var kept = Json.Read<FirstSteps>("{\"editOpened\":true,\"dismissed\":true}")!;
        Assert.True(kept.editOpened);
        Assert.True(kept.dismissed);
        var back = Json.Read<FirstSteps>(Json.Write(kept))!;
        Assert.True(back.editOpened);
        Assert.True(back.dismissed);
        Assert.Equal(Json.Write(kept), Json.Write(back));
    }
}
