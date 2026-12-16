using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The presets' controller shortcuts (the owner, 2026-12-14): the DualSense (Edge) report's extra buttons, the stored text,
/// when a press fires and how the field takes a shortcut from the player's hands.
/// </summary>
public class PadShortcutTests
{
    private static byte[] Report(int length, params (int at, int value)[] bytes)
    {
        var r = new byte[length];
        r[1] = r[2] = r[3] = r[4] = 128;
        foreach (var (at, value) in bytes) r[at] = (byte)value;
        return r;
    }

    // ---- The report ----

    [Fact]
    public void AUsbReportCarriesTheMuteFnAndBackButtons()
    {
        // Report 0x01 over USB: the byte after the shoulders (10) has PS 0x01, touchpad 0x02, mute 0x04, left Fn 0x10,
        // right Fn 0x20, left back 0x40 and right back 0x80; the hat at 8 (none).
        var r = Report(64, (0, 0x01), (8, 0x08), (10, 0x04 | 0x10 | 0x20 | 0x40 | 0x80));
        Assert.True(PadReports.DualSense(r, r.Length, false, out var pad));
        Assert.Equal(PadButtons.Mute | PadButtons.LeftFunction | PadButtons.RightFunction | PadButtons.LeftPaddle | PadButtons.RightPaddle, pad.Buttons);
        Assert.True(PadReports.DualSenseFull(r, r.Length, false));

        r = Report(64, (0, 0x01), (8, 0x08), (10, 0x10));
        Assert.True(PadReports.DualSense(r, r.Length, false, out pad));
        Assert.Equal(PadButtons.LeftFunction, pad.Buttons);
        Assert.False(pad.AtRest);
    }

    [Fact]
    public void ABluetoothFullReportCarriesThemOneByteLater()
    {
        var r = Report(78, (0, 0x31), (1, 0x10), (2, 128), (3, 128), (4, 128), (5, 128), (9, 0x08), (10, 0x10), (11, 0x40 | 0x01));
        Assert.True(PadReports.DualSense(r, r.Length, true, out var pad));
        Assert.Equal(PadButtons.View | PadButtons.LeftPaddle | PadButtons.Guide, pad.Buttons);
        Assert.True(PadReports.DualSenseFull(r, r.Length, true));
    }

    [Fact]
    public void BluetoothsShortReportHasACounterThereNotTheExtraButtons()
    {
        // The short report keeps a counter in the rest of the PS byte: never read as the mute, Fn or back buttons.
        var r = Report(10, (0, 0x01), (5, 0x08), (6, 0x00), (7, 0xFC | 0x02));
        Assert.True(PadReports.DualSense(r, r.Length, true, out var pad));
        Assert.Equal(PadButtons.Touchpad, pad.Buttons);
        Assert.False(PadReports.DualSenseFull(r, r.Length, true));
        // A USB report over Bluetooth's link, or the other way round, is not a full one either.
        Assert.False(PadReports.DualSenseFull(Report(78, (0, 0x31)), 78, false));
        Assert.False(PadReports.DualSenseFull(Report(64, (0, 0x01)), 64, true));
    }

    // ---- The stored text ----

    [Fact]
    public void AShortcutIsStoredByStableNames()
    {
        Assert.True(PadShortcut.TryParse("LeftFn", out var fn));
        Assert.True(fn.IsAlone);
        Assert.Equal(PadButtons.LeftFunction, fn.Press);
        Assert.Equal("LeftFn", fn.Text);

        Assert.True(PadShortcut.TryParse(" create + right ", out var combo));
        Assert.Equal(PadButtons.View, combo.Hold);
        Assert.Equal(PadButtons.Right, combo.Press);
        Assert.Equal("Create+Right", combo.Text);
        Assert.Equal(combo, PadShortcut.Of(PadButtons.View, PadButtons.Right));
        Assert.NotEqual(combo, PadShortcut.Of(PadButtons.Right, PadButtons.View));

        foreach (var button in PadShortcuts.Buttons)
        {
            Assert.True(PadShortcut.TryParse("PS+" + PadShortcuts.Name(button), out var s) || button == PadButtons.Guide);
            if (button != PadButtons.Guide) Assert.Equal(button, s.Press);
        }
        Assert.Equal("", PadShortcut.None.Text);
    }

    [Fact]
    public void OnlyTheEdgeAndMuteButtonsMayBeAlone()
    {
        foreach (var name in new[] { "LeftFn", "RightFn", "LeftBack", "RightBack", "Mute" })
            Assert.True(PadShortcut.TryParse(name, out _), name);
        foreach (var name in new[] { "Cross", "Create", "PS", "Right", "L1" })
            Assert.False(PadShortcut.TryParse(name, out _), name);
    }

    [Fact]
    public void BadTextsAreNoShortcut()
    {
        foreach (var text in new[] { "", "  ", "Create+", "Create+Create", "Create+Right+Up", "L2+Cross", "Share+Cross", "Fn", "LeftFn+" })
        {
            Assert.False(PadShortcut.TryParse(text, out var s), text);
            Assert.True(s.IsNone);
        }
        Assert.False(PadShortcut.TryParse(null, out _));
        Assert.False(PadShortcut.Of(PadButtons.View | PadButtons.Guide, PadButtons.Right).Valid);
        Assert.False(PadShortcut.Of(PadButtons.View, PadButtons.Right | PadButtons.Left).Valid);
        Assert.False(PadShortcut.None.Valid);
    }

    [Fact]
    public void ThePresetKeepsItsShortcutAndAnOldFileHasNone()
    {
        const string old = "{\n  \"Name\": \"Corrida\",\n  \"Boxes\": [],\n  \"Hotkey\": \"Delete\"\n}\n";
        var preset = Json.Read<Preset>(old)!;
        Assert.Equal("", preset.PadShortcut);
        Assert.Equal("Delete", preset.Hotkey);
        Assert.Equal("", Preset.Default("Corrida").PadShortcut);

        preset.PadShortcut = "Create+Right";
        var back = Json.Read<Preset>(Json.Write(preset))!;
        Assert.Equal("Create+Right", back.PadShortcut);
        Assert.Equal("Delete", back.Hotkey);
    }

    // ---- When a press fires ----

    private static PadShortcut S(string text)
    {
        Assert.True(PadShortcut.TryParse(text, out var s), text);
        return s;
    }

    [Fact]
    public void AButtonAloneFiresOncePerPress()
    {
        var watch = new PadShortcutWatch(new[] { S("LeftFn") });
        Assert.Equal(-1, watch.Step(PadButtons.None, 0));
        Assert.Equal(0, watch.Step(PadButtons.LeftFunction, 10));
        // Held: never again.
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 20));
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 900));
        Assert.Equal(-1, watch.Step(PadButtons.None, 1000));
        Assert.Equal(0, watch.Step(PadButtons.LeftFunction, 1010));
    }

    [Fact]
    public void ABounceWithinTheRepeatTimeIsIgnored()
    {
        var watch = new PadShortcutWatch(new[] { S("RightBack") });
        watch.Step(PadButtons.None, 0);
        Assert.Equal(0, watch.Step(PadButtons.RightPaddle, 100));
        Assert.Equal(-1, watch.Step(PadButtons.None, 104));
        Assert.Equal(-1, watch.Step(PadButtons.RightPaddle, 108));
        Assert.Equal(-1, watch.Step(PadButtons.None, 200));
        Assert.Equal(0, watch.Step(PadButtons.RightPaddle, 100 + PadShortcuts.RepeatMs));
    }

    [Fact]
    public void AButtonHeldWhenTheWatchStartsNeverFires()
    {
        var watch = new PadShortcutWatch(new[] { S("LeftFn") });
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 0));
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 500));
        Assert.Equal(-1, watch.Step(PadButtons.None, 600));
        Assert.Equal(0, watch.Step(PadButtons.LeftFunction, 700));
        // The controller opened again with it held: it waits for the next press.
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 2000, fresh: true));
        Assert.Equal(-1, watch.Step(PadButtons.None, 2100));
        Assert.Equal(0, watch.Step(PadButtons.LeftFunction, 2200));
    }

    [Fact]
    public void ACombinationFiresWhenItsButtonIsPressedWithTheOtherHeld()
    {
        var watch = new PadShortcutWatch(new[] { S("Create+Right"), S("Create+Left") });
        watch.Step(PadButtons.None, 0);
        // Right alone (driving): nothing.
        Assert.Equal(-1, watch.Step(PadButtons.Right, 10));
        Assert.Equal(-1, watch.Step(PadButtons.None, 20));
        // Create held, then right: the first.
        Assert.Equal(-1, watch.Step(PadButtons.View, 30));
        Assert.Equal(0, watch.Step(PadButtons.View | PadButtons.Right, 40));
        Assert.Equal(-1, watch.Step(PadButtons.View, 50));
        // Still holding Create, left: the second.
        Assert.Equal(1, watch.Step(PadButtons.View | PadButtons.Left, 60));
        // The other way round (right held, then Create): nothing.
        watch.Step(PadButtons.None, 400);
        watch.Step(PadButtons.Right, 410);
        Assert.Equal(-1, watch.Step(PadButtons.Right | PadButtons.View, 420));
        // Other buttons held too (the handbrake on ✕) do not matter.
        watch.Step(PadButtons.None, 800);
        watch.Step(PadButtons.South | PadButtons.View, 810);
        Assert.Equal(0, watch.Step(PadButtons.South | PadButtons.View | PadButtons.Right, 820));
    }

    [Fact]
    public void AButtonAloneThatIsAlsoHeldForAnotherFiresWhenLetGo()
    {
        // Left Fn alone goes to one preset, left Fn + ↑ to another.
        var watch = new PadShortcutWatch(new[] { S("LeftFn"), S("LeftFn+Up") });
        watch.Step(PadButtons.None, 0);
        // Pressed and let go alone: the first, on release.
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 10));
        Assert.Equal(0, watch.Step(PadButtons.None, 80));
        // Held for the second: only the second.
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 500));
        Assert.Equal(1, watch.Step(PadButtons.LeftFunction | PadButtons.Up, 520));
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 540));
        Assert.Equal(-1, watch.Step(PadButtons.None, 560));
        // Another button already held (✕) when it goes down alone still counts as alone.
        watch.Step(PadButtons.South, 1000);
        Assert.Equal(-1, watch.Step(PadButtons.South | PadButtons.LeftFunction, 1010));
        Assert.Equal(0, watch.Step(PadButtons.South, 1050));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AButtonAloneGivesWayToACombinationItIsThePressedButtonOf(bool comboFirst)
    {
        // The review of 2026-12-14: "LeftFn" and "Create+LeftFn" both fired on the same press, and the first in the list won.
        var list = comboFirst ? new[] { S("Create+LeftFn"), S("LeftFn") } : new[] { S("LeftFn"), S("Create+LeftFn") };
        var alone = comboFirst ? 1 : 0;
        var combo = comboFirst ? 0 : 1;
        var watch = new PadShortcutWatch(list);
        watch.Step(PadButtons.None, 0);
        // Create held, then left Fn: the combination only.
        Assert.Equal(-1, watch.Step(PadButtons.View, 10));
        Assert.Equal(combo, watch.Step(PadButtons.View | PadButtons.LeftFunction, 20));
        Assert.Equal(-1, watch.Step(PadButtons.View, 40));
        Assert.Equal(-1, watch.Step(PadButtons.None, 60));
        // Left Fn alone: the button alone.
        Assert.Equal(alone, watch.Step(PadButtons.LeftFunction, 500));
        Assert.Equal(-1, watch.Step(PadButtons.None, 520));
        // Both going down in one report: the combination.
        Assert.Equal(combo, watch.Step(PadButtons.View | PadButtons.LeftFunction, 1000));
        Assert.Equal(-1, watch.Step(PadButtons.None, 1020));
    }

    [Fact]
    public void AButtonAloneHeldForOneCombinationAndPressedInAnotherNeverFiresTwice()
    {
        // Left Fn alone waits for its release (left Fn + ✕ exists); with Create held, left Fn is Create + left Fn's.
        var watch = new PadShortcutWatch(new[] { S("LeftFn"), S("LeftFn+Cross"), S("Create+LeftFn") });
        watch.Step(PadButtons.None, 0);
        watch.Step(PadButtons.View, 10);
        Assert.Equal(2, watch.Step(PadButtons.View | PadButtons.LeftFunction, 20));
        // Let go: before, left Fn alone fired too, switching the preset a second time.
        Assert.Equal(-1, watch.Step(PadButtons.View, 80));
        Assert.Equal(-1, watch.Step(PadButtons.None, 100));
        // Create let go first, then left Fn: nothing either.
        watch.Step(PadButtons.View, 600);
        Assert.Equal(2, watch.Step(PadButtons.View | PadButtons.LeftFunction, 620));
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 660));
        Assert.Equal(-1, watch.Step(PadButtons.None, 700));
        // Alone it still fires on release, and with ✕ it is the second.
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 1200));
        Assert.Equal(0, watch.Step(PadButtons.None, 1260));
        Assert.Equal(-1, watch.Step(PadButtons.LeftFunction, 1700));
        Assert.Equal(1, watch.Step(PadButtons.LeftFunction | PadButtons.South, 1720));
        Assert.Equal(-1, watch.Step(PadButtons.None, 1760));
    }

    [Fact]
    public void ButtonsNoShortcutUsesAreIgnored()
    {
        var watch = new PadShortcutWatch(new[] { S("Mute") });
        watch.Step(PadButtons.None, 0);
        // The Xbox's Share is not a DualSense button.
        Assert.Equal(-1, watch.Step(PadButtons.Share, 10));
        Assert.Equal(0, watch.Step(PadButtons.Share | PadButtons.Mute, 20));
        Assert.Equal(0, new PadShortcutWatch(Array.Empty<PadShortcut>()).Count);
    }

    // ---- Taking a shortcut from the player's hands ----

    [Fact]
    public void HoldOneAndPressAnother()
    {
        var take = new PadShortcutCapture();
        Assert.False(take.Step(PadButtons.None, out _));
        Assert.False(take.Step(PadButtons.View, out _));
        Assert.Equal(PadButtons.View, take.Down);
        Assert.True(take.Step(PadButtons.View | PadButtons.Right, out var s));
        Assert.Equal(S("Create+Right"), s);
    }

    [Fact]
    public void AnEdgeButtonAloneIsTakenWhenLetGo()
    {
        var take = new PadShortcutCapture();
        take.Step(PadButtons.None, out _);
        Assert.False(take.Step(PadButtons.RightFunction, out _));
        Assert.True(take.Step(PadButtons.None, out var s));
        Assert.Equal(S("RightFn"), s);

        // Held, it can still start a combination.
        take = new PadShortcutCapture();
        take.Step(PadButtons.None, out _);
        take.Step(PadButtons.LeftFunction, out _);
        Assert.True(take.Step(PadButtons.LeftFunction | PadButtons.Up, out s));
        Assert.Equal(S("LeftFn+Up"), s);
    }

    [Fact]
    public void AnOrdinaryButtonAloneIsRefusedWithAReason()
    {
        var take = new PadShortcutCapture();
        take.Step(PadButtons.None, out _);
        take.Step(PadButtons.South, out _);
        Assert.False(take.Step(PadButtons.None, out var s));
        Assert.True(s.IsNone);
        Assert.True(take.RefusedAlone);
        // The next press clears the reason, and a combination is still taken.
        take.Step(PadButtons.View, out _);
        Assert.False(take.RefusedAlone);
        Assert.True(take.Step(PadButtons.View | PadButtons.Guide, out s));
        Assert.Equal(S("Create+PS"), s);
    }

    [Fact]
    public void ButtonsHeldWhenItStartsCountOnlyOnceLetGo()
    {
        var take = new PadShortcutCapture();
        // ✕ held from before: pressing → now is not "✕ + →".
        take.Step(PadButtons.South, out _);
        take.Step(PadButtons.South | PadButtons.Right, out _);
        Assert.False(take.Step(PadButtons.South, out _));
        Assert.False(take.Step(PadButtons.None, out _));
        Assert.True(take.RefusedAlone);
        // Once let go, ✕ counts.
        take.Step(PadButtons.South, out _);
        Assert.True(take.Step(PadButtons.South | PadButtons.Right, out var s));
        Assert.Equal(S("Cross+Right"), s);
    }

    [Fact]
    public void TwoButtonsAtOnceWaitUntilEverythingIsLetGo()
    {
        var take = new PadShortcutCapture();
        take.Step(PadButtons.None, out _);
        Assert.False(take.Step(PadButtons.View | PadButtons.Right, out _));
        Assert.False(take.Step(PadButtons.View | PadButtons.Right | PadButtons.Up, out _));
        Assert.False(take.Step(PadButtons.View, out _));
        Assert.False(take.Step(PadButtons.None, out _));
        take.Step(PadButtons.Menu, out _);
        Assert.True(take.Step(PadButtons.Menu | PadButtons.Down, out var s));
        Assert.Equal(S("Options+Down"), s);
    }

    [Fact]
    public void TheButtonsAreNamedOnceEach()
    {
        var all = PadButtons.None;
        foreach (var button in PadShortcuts.Buttons)
        {
            Assert.True(PadShortcuts.IsOne(button));
            Assert.Equal(PadButtons.None, all & button);
            all |= button;
            Assert.True(PadShortcuts.TryButton(PadShortcuts.Name(button).ToUpperInvariant(), out var back));
            Assert.Equal(button, back);
        }
        Assert.Equal(PadShortcuts.Usable, all);
        Assert.Equal(21, PadShortcuts.Buttons.Count());
        Assert.Equal(PadButtons.None, PadShortcuts.Usable & PadButtons.Share);
        Assert.Equal(PadButtons.Up, PadShortcuts.Lowest(PadButtons.Up | PadButtons.Right));
    }
}
