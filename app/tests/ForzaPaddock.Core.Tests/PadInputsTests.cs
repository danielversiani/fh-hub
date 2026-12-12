using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The controller boxes' inputs (the owner, 2026-12-12): the game's values on a controller, the gear flashes, the reports.</summary>
public class PadInputsTests
{
    [Fact]
    public void Nothing_shows_nothing()
    {
        var n = PadInputs.Nothing;
        Assert.Equal(PadSource.None, n.Source);
        Assert.Equal(-1, n.Gear);
        Assert.False(n.HasGame);
        Assert.Equal(PadButtons.None, n.Buttons);
    }

    [Fact]
    public void The_games_values_go_on_the_triggers_the_left_stick_and_four_buttons()
    {
        var p = PadInputs.FromGame(0.8f, 0.3f, -0.4f, 0.6f, 0.7f, 3, true, true, false, PadSource.Game);
        Assert.Equal(PadSource.Game, p.Source);
        Assert.Equal(0.8f, p.RightTrigger);
        Assert.Equal(0.3f, p.LeftTrigger);
        Assert.Equal(-0.4f, p.LeftX);
        Assert.Equal(0f, p.LeftY);
        Assert.True(p.Pressed(PadButtons.South));
        Assert.True(p.Pressed(PadButtons.LeftBumper));
        Assert.True(p.Pressed(PadButtons.East));
        Assert.False(p.Pressed(PadButtons.West));
        Assert.True(p.HasSticks);
        Assert.False(p.HasRightStick);
        Assert.False(p.HasButtons);
        Assert.True(p.HasGame);
        Assert.Equal(3, p.Gear);
        Assert.Equal(0.6f, p.Clutch);
        Assert.Equal(0.7f, p.Handbrake);
        Assert.Equal(PadButtons.None, p.Buttons & ~PadInputs.MappedButtons);

        // Below half: not pressed. Values out of range are clamped; no steering, no stick.
        var q = PadInputs.FromGame(1.5f, -1f, 0.9f, 0.49f, 0.2f, 11, false, false, true, PadSource.Ghost);
        Assert.Equal(1f, q.RightTrigger);
        Assert.Equal(0f, q.LeftTrigger);
        Assert.Equal(0f, q.LeftX);
        Assert.False(q.HasSticks);
        Assert.Equal(PadButtons.West, q.Buttons);
        Assert.Equal(PadSource.Ghost, q.Source);
    }

    [Fact]
    public void A_gear_change_lights_its_button_for_a_moment()
    {
        var f = new GearFlash();
        f.Update(1, 0);
        Assert.False(f.Up(0));
        f.Update(2, 100);
        Assert.True(f.Up(100));
        Assert.True(f.Up(100 + GearFlash.FlashMs - 1));
        Assert.False(f.Up(100 + GearFlash.FlashMs));
        Assert.False(f.Down(150));
        f.Update(2, 150);
        Assert.True(f.Up(150));
        // Down: the up flash ends at once (only the last change shows).
        f.Update(1, 200);
        Assert.True(f.Down(200));
        Assert.False(f.Up(200));
    }

    [Fact]
    public void Neutral_sits_between_reverse_and_first()
    {
        var f = new GearFlash();
        f.Update(0, 0);
        f.Update(GearFlash.Neutral, 10);
        Assert.True(f.Up(10));
        f.Update(1, 20);
        Assert.True(f.Up(20));
        f.Update(GearFlash.Neutral, 30);
        Assert.True(f.Down(30));
        f.Update(0, 40);
        Assert.True(f.Down(40));
        Assert.False(f.Up(40));
    }

    [Fact]
    public void An_unknown_gear_starts_over_without_a_flash()
    {
        var f = new GearFlash();
        f.Update(3, 0);
        f.Update(-1, 10);
        f.Update(5, 20);
        Assert.False(f.Up(20));
        Assert.False(f.Down(20));
        f.Update(4, 30);
        Assert.True(f.Down(30));
    }

    [Fact]
    public void The_session_gives_the_games_pad_while_driving_and_the_ghosts_from_the_second_lap()
    {
        var session = new TelemetrySession { GhostKind = GhostRef.Session };
        long now = 0;
        bool sawGame = false, sawGhost = false, ghostOnFirstLap = false, sawFlash = false;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            if (f.Driving)
            {
                Assert.Equal(PadSource.Game, f.Pad.Source);
                Assert.Equal(p.Throttle01, f.Pad.RightTrigger, 3);
                Assert.Equal(p.Gear, f.Pad.Gear);
                sawGame = true;
                if (f.Pad.Pressed(PadButtons.East)) sawFlash = true;
            }
            if (f.GhostPad.Source == PadSource.Ghost)
            {
                if (p.LapNumber == 0) ghostOnFirstLap = true;
                Assert.True(f.GhostPad.HasSticks);
                Assert.False(f.GhostPad.HasRightStick);
                sawGhost = true;
            }
        }
        Assert.True(sawGame);
        Assert.True(sawGhost);
        Assert.True(sawFlash);
        Assert.False(ghostOnFirstLap);
        // Long after the last packet: nothing.
        var late = session.Snapshot(now + TelemetrySession.FreshMs + 1);
        Assert.Equal(PadSource.None, late.Pad.Source);
        Assert.Equal(PadSource.None, late.GhostPad.Source);
    }

    [Fact]
    public void A_controller_reading_takes_the_games_values_only_with_a_car()
    {
        var pad = PadReports.XInput(0, 0, 255, 0, 0, 0, 0);
        var p = new Packet { IsRaceOn = true, CarOrdinal = 5, Accel = 255, Brake = 0, Steer = -127, Gear = 4 };
        var with = pad.WithGame(p);
        Assert.True(with.HasGame);
        Assert.Equal(4, with.Gear);
        Assert.Equal(-1f, with.Steer);
        Assert.Equal(1f, with.Throttle);
        Assert.Equal(1f, with.RightTrigger);
        var without = with.WithGame(null);
        Assert.False(without.HasGame);
        Assert.Equal(-1, without.Gear);
        Assert.Equal(PadSource.Controller, without.Source);
    }

    private static byte[] Report(int length, params (int at, int value)[] bytes)
    {
        var r = new byte[length];
        // Sticks at rest unless set.
        foreach (var (at, value) in bytes) r[at] = (byte)value;
        return r;
    }

    [Fact]
    public void A_dualsense_usb_report_reads_every_part()
    {
        var r = Report(64, (0, 0x01), (1, 255), (2, 128), (3, 128), (4, 0), (5, 255), (6, 0),
                       (8, 0x02 | 0x20 | 0x80), (9, 0x01 | 0x20 | 0x40), (10, 0x01 | 0x02));
        Assert.True(PadReports.DualSense(r, r.Length, false, out var pad));
        Assert.Equal(PadSource.Controller, pad.Source);
        Assert.Equal(PadFamily.DualSense, pad.Family);
        Assert.Equal(1f, pad.LeftX, 3);
        Assert.Equal(0f, pad.LeftY, 3);
        Assert.Equal(0f, pad.RightX, 3);
        // 0 is the top: +Y up.
        Assert.Equal(1f, pad.RightY, 3);
        Assert.Equal(1f, pad.LeftTrigger, 3);
        Assert.Equal(0f, pad.RightTrigger, 3);
        Assert.Equal(PadButtons.Right | PadButtons.South | PadButtons.North | PadButtons.LeftBumper | PadButtons.Menu | PadButtons.LeftStick
                     | PadButtons.Guide | PadButtons.Touchpad, pad.Buttons);
        Assert.True(pad.HasButtons && pad.HasSticks && pad.HasRightStick);
        Assert.False(pad.HasGame);
    }

    [Fact]
    public void A_dualsense_bluetooth_full_report_has_the_same_fields_one_byte_later()
    {
        var r = Report(78, (0, 0x31), (1, 0x10), (2, 0), (3, 128), (4, 128), (5, 255), (6, 0), (7, 128),
                       (9, 0x08 | 0x10 | 0x40), (10, 0x02 | 0x10 | 0x80), (11, 0x00));
        Assert.True(PadReports.DualSense(r, r.Length, true, out var pad));
        Assert.Equal(-1f, pad.LeftX, 3);
        Assert.Equal(-1f, pad.RightY, 3);
        Assert.Equal(128 / 255f, pad.RightTrigger, 3);
        Assert.Equal(PadButtons.West | PadButtons.East | PadButtons.RightBumper | PadButtons.View | PadButtons.RightStick, pad.Buttons);
    }

    [Fact]
    public void A_dualsense_bluetooth_short_report_has_the_buttons_before_the_triggers()
    {
        var r = Report(10, (0, 0x01), (1, 128), (2, 128), (3, 128), (4, 128), (5, 0x06), (6, 0x02), (7, 0x01 | 0xFC), (8, 51), (9, 255));
        Assert.True(PadReports.DualSense(r, r.Length, true, out var pad));
        Assert.Equal(PadButtons.Left | PadButtons.RightBumper | PadButtons.Guide, pad.Buttons);
        Assert.Equal(0.2f, pad.LeftTrigger, 3);
        Assert.Equal(1f, pad.RightTrigger, 3);
        Assert.False(pad.AtRest);
    }

    [Fact]
    public void Other_reports_and_short_ones_are_not_read()
    {
        Assert.False(PadReports.DualSense(Report(64, (0, 0x05)), 64, false, out var pad));
        Assert.Equal(PadSource.None, pad.Source);
        Assert.False(PadReports.DualSense(Report(64, (0, 0x31)), 64, false, out _));
        Assert.False(PadReports.DualSense(Report(64, (0, 0x01)), 9, false, out _));
        Assert.False(PadReports.DualSense(Report(10, (0, 0x31)), 10, true, out _));
    }

    [Fact]
    public void A_resting_dualsense_reads_at_rest()
    {
        // A stick a little off the middle, the hat at 8 (none).
        var r = Report(64, (0, 0x01), (1, 131), (2, 125), (3, 128), (4, 129), (8, 0x08));
        Assert.True(PadReports.DualSense(r, r.Length, false, out var pad));
        Assert.Equal(0f, pad.LeftX);
        Assert.Equal(0f, pad.LeftY);
        Assert.Equal(PadButtons.None, pad.Buttons);
        Assert.True(pad.AtRest);
    }

    [Fact]
    public void Xinput_buttons_triggers_and_sticks_map_by_place()
    {
        var buttons = (ushort)(PadReports.XA | PadReports.XStart | PadReports.XBack | PadReports.XDpadUp | PadReports.XRightShoulder | PadReports.XY);
        var pad = PadReports.XInput(buttons, 255, 0, 32767, short.MinValue, 1000, -1500);
        Assert.Equal(PadFamily.Xbox, pad.Family);
        Assert.Equal(PadButtons.South | PadButtons.Menu | PadButtons.View | PadButtons.Up | PadButtons.RightBumper | PadButtons.North, pad.Buttons);
        Assert.Equal(1f, pad.LeftTrigger, 3);
        Assert.Equal(0f, pad.RightTrigger, 3);
        Assert.Equal(0.7071f, pad.LeftX, 3);
        Assert.Equal(-0.7071f, pad.LeftY, 3);
        // Inside the dead zone.
        Assert.Equal(0f, pad.RightX);
        Assert.Equal(0f, pad.RightY);
    }

    [Fact]
    public void The_dead_zone_keeps_the_whole_reach()
    {
        PadReports.Stick(0.5f, 0f, out var x, out var y);
        Assert.Equal((0.5f - PadReports.Deadzone) / (1f - PadReports.Deadzone), x, 4);
        Assert.Equal(0f, y);
        PadReports.Stick(0f, -1f, out x, out y);
        Assert.Equal(-1f, y, 4);
        PadReports.Stick(float.NaN, 0.5f, out x, out y);
        Assert.Equal(0f, x);
        Assert.Equal(0f, y);
    }

    [Fact]
    public void The_demo_moves_and_lights_its_buttons_in_turn()
    {
        var a = PadDemo.At(1.23, PadFamily.DualSense);
        Assert.Equal(a, PadDemo.At(1.23, PadFamily.DualSense));
        Assert.Equal(PadSource.Controller, a.Source);
        Assert.Equal(PadFamily.DualSense, a.Family);
        Assert.True(a.HasGame && a.Gear >= 1 && a.Gear <= 6);
        var seen = PadButtons.None;
        for (var t = 0.0; t < 20; t += 0.1)
        {
            var p = PadDemo.At(t, PadFamily.DualSense);
            Assert.InRange(p.LeftTrigger, 0f, 1f);
            Assert.InRange(p.RightTrigger, 0f, 1f);
            seen |= p.Buttons;
        }
        Assert.True(seen.HasFlag(PadButtons.Touchpad));
        Assert.False(seen.HasFlag(PadButtons.Share));
        Assert.NotEqual(PadDemo.At(0, PadFamily.Xbox).Buttons, PadDemo.At(PadDemo.ButtonSeconds, PadFamily.Xbox).Buttons);

        var ghostButtons = PadButtons.None;
        for (var t = 0.0; t < 20; t += 0.05)
        {
            var g = PadDemo.Ghost(t);
            Assert.Equal(PadSource.Ghost, g.Source);
            Assert.False(g.HasRightStick);
            Assert.False(g.HasButtons);
            ghostButtons |= g.Buttons;
        }
        Assert.Equal(PadButtons.None, ghostButtons & ~PadInputs.MappedButtons);
        Assert.True(ghostButtons.HasFlag(PadButtons.East));
        Assert.True(ghostButtons.HasFlag(PadButtons.West));
        Assert.True(ghostButtons.HasFlag(PadButtons.South));
    }
}
