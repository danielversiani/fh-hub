using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The Xbox's four slip effects in two stages (the test build of 2026-12-17, ADR-0039 proposal): signals, lines, stages and taps.</summary>
public class SlipFeelTests
{
    private static Packet Car(int brake = 0, int throttle = 0, float speed = 30f, int drivetrain = 1, int handbrake = 0) => new Packet
    {
        IsRaceOn = true,
        CarOrdinal = 3921,
        DrivetrainType = drivetrain,
        Speed = speed,
        Brake = brake,
        Accel = throttle,
        HandBrake = handbrake,
        Gear = 3,
    };

    private static FeelSetting Setting(float strength = 1f, float pedal = 0.5f) => new FeelSetting(true, strength, pedal: pedal, sens: 0.3f);

    // --- Signals and gates ---

    [Fact]
    public void A_lock_reads_only_the_wheels_turning_slower_than_the_car()
    {
        var p = Car();
        p.TireSlipRatio = new WheelSet(2f, 2f, 3f, 3f);
        Assert.Equal(0f, SlipSignals.LockFront(p));
        Assert.Equal(0f, SlipSignals.LockRear(p));
        p.TireSlipRatio = new WheelSet(-3.5f, -1f, 0.5f, -2f);
        Assert.Equal(3.5f, SlipSignals.LockFront(p));
        Assert.Equal(2f, SlipSignals.LockRear(p));
        // A rear locked with the handbrake pulled is on purpose; the front still counts.
        p.HandBrake = 255;
        Assert.Equal(0f, SlipSignals.LockRear(p));
        Assert.Equal(3.5f, SlipSignals.LockFront(p));
        p.HandBrake = 20;
        Assert.Equal(2f, SlipSignals.LockRear(p));
    }

    [Fact]
    public void The_spin_reads_the_driven_wheels_of_each_drivetrain()
    {
        var p = Car();
        p.TireSlipRatio = new WheelSet(2f, 0f, 0f, 1f);
        p.DrivetrainType = 0;
        Assert.Equal(2f, SlipSignals.Spin(p));
        p.DrivetrainType = 1;
        Assert.Equal(1f, SlipSignals.Spin(p));
        p.DrivetrainType = 2;
        Assert.Equal(2f, SlipSignals.Spin(p));
        p.DrivetrainType = 7;
        Assert.Equal(2f, SlipSignals.Spin(p));
        // A front-wheel drive with its rears spinning (a lift-off, a jump) is no wheelspin; a locked wheel is not one either.
        p.TireSlipRatio = new WheelSet(0f, 0f, 3f, 3f);
        p.DrivetrainType = 0;
        Assert.Equal(0f, SlipSignals.Spin(p));
        p.TireSlipRatio = new WheelSet(-2f, -2f, -2f, -2f);
        p.DrivetrainType = 2;
        Assert.Equal(0f, SlipSignals.Spin(p));
    }

    [Fact]
    public void Understeer_and_oversteer_need_the_other_axle_well_below()
    {
        var p = Car();
        p.TireSlipAngle = new WheelSet(1.5f, -1.5f, 0.97f, 0.97f);
        Assert.Equal(1.5f, SlipSignals.Understeer(p));
        Assert.Equal(0f, SlipSignals.Oversteer(p));
        // The rears at more than 0.65 of the fronts: both sliding, neither.
        p.TireSlipAngle = new WheelSet(1.5f, 1.5f, 1f, 1f);
        Assert.Equal(0f, SlipSignals.Understeer(p));
        Assert.Equal(0f, SlipSignals.Oversteer(p));
        p.TireSlipAngle = new WheelSet(0.5f, 0.5f, -2f, -2f);
        Assert.Equal(2f, SlipSignals.Oversteer(p));
        Assert.Equal(0f, SlipSignals.Understeer(p));
        // Never with the handbrake pulled.
        p.HandBrake = 255;
        Assert.Equal(0f, SlipSignals.Oversteer(p));
    }

    [Fact]
    public void Each_effect_counts_only_inside_its_gate()
    {
        var brake = Setting(pedal: 0.5f);
        Assert.False(SlipSignals.LockGate(Car(brake: 127), brake));
        Assert.True(SlipSignals.LockGate(Car(brake: 128), brake));
        Assert.False(SlipSignals.LockGate(Car(brake: 255, speed: 2.7f), brake));
        Assert.True(SlipSignals.LockGate(Car(brake: 255, speed: 2.8f), brake));
        Assert.False(SlipSignals.LockGate(new Packet { Brake = 255, Speed = 30f }, brake));
        // A gate of 0 counts any touch of the pedal, never none.
        brake.pedal = 0f;
        Assert.True(SlipSignals.LockGate(Car(brake: 1), brake));
        Assert.False(SlipSignals.LockGate(Car(brake: 0), brake));
        brake.on = false;
        Assert.False(SlipSignals.LockGate(Car(brake: 255), brake));

        var spin = Setting(pedal: 0.15f);
        Assert.True(SlipSignals.SpinGate(Car(throttle: 255, brake: 7), spin));
        Assert.False(SlipSignals.SpinGate(Car(throttle: 255, brake: 8), spin));
        Assert.False(SlipSignals.SpinGate(Car(throttle: 30), spin));
        Assert.False(SlipSignals.SpinGate(Car(throttle: 255, speed: 1.3f), spin));
        Assert.True(SlipSignals.SpinGate(Car(throttle: 255, speed: 1.4f), spin));

        var slide = Setting();
        Assert.False(SlipSignals.SlideGate(Car(speed: 7.9f), slide));
        Assert.True(SlipSignals.SlideGate(Car(speed: 8f), slide));
        slide.strength = 0f;
        Assert.False(SlipSignals.SlideGate(Car(speed: 30f), slide));
    }

    // --- The lines ---

    [Fact]
    public void The_slide_line_runs_from_none_to_the_plateau_to_70_percent_of_the_grip()
    {
        Assert.True(float.IsPositiveInfinity(SlipScale.SlideWarnLine(0f)));
        // Just above 0 it warns barely before "perdeu"; up to 10 the line drops straight to the plateau's start, 1.2.
        Assert.InRange(SlipScale.SlideWarnLine(0.01f), 1.45f, 1.5f);
        Assert.Equal(1.35f, SlipScale.SlideWarnLine(0.05f), 3);
        Assert.Equal(1.2f, SlipScale.SlideWarnLine(0.1f), 3);
        // Then it follows the measured grip curve: 100% of the sideways grip in use at 10 down to 70% at 100.
        Assert.Equal(0.992f, SlipScale.SlideWarnLine(0.15f), 3);
        Assert.Equal(0.908f, SlipScale.SlideWarnLine(0.2f), 3);
        Assert.Equal(0.84f, SlipScale.SlideWarnLine(0.25f), 3);
        Assert.Equal(0.773f, SlipScale.SlideWarnLine(0.3f), 3);
        Assert.Equal(0.657f, SlipScale.SlideWarnLine(0.4f), 3);
        Assert.Equal(0.581f, SlipScale.SlideWarnLine(0.5f), 3);
        Assert.Equal(0.461f, SlipScale.SlideWarnLine(0.8f), 3);
        Assert.Equal(0.4f, SlipScale.SlideWarnLine(1f), 3);
        // Never higher as the sensitivity grows, always under "perdeu".
        var before = float.PositiveInfinity;
        for (var s = 1; s <= 100; s++)
        {
            var line = SlipScale.SlideWarnLine(s / 100f);
            Assert.True(line <= before && line < SlipScale.SlideLost, $"{s}: {line} after {before}");
            before = line;
        }
        Assert.Equal(3.0, SlipScale.LockLost);
        Assert.Equal(1.5, SlipScale.SpinLost);
        Assert.Equal(1.5f, SlipScale.SlideLost);
        // The grip curve itself, held at its ends.
        Assert.Equal(1.2f, SlipScale.GripToSlip(1f), 4);
        Assert.Equal(1.2f, SlipScale.GripToSlip(1.1f), 4);
        Assert.Equal(0.4f, SlipScale.GripToSlip(0.7f), 4);
        Assert.Equal(0.3f, SlipScale.GripToSlip(0.5f), 4);
        Assert.Equal(0.55f, SlipScale.GripToSlip(0.845f), 3);
    }

    [Fact]
    public void The_brake_lines_are_rear_led_and_the_front_stays_flat_up_to_28()
    {
        Assert.True(float.IsPositiveInfinity(SlipScale.LockRearLine(0f)));
        Assert.True(float.IsPositiveInfinity(SlipScale.LockFrontLine(0f)));
        // The rear, the axle that locks, warns first: 0.8 + 1.8 × (1 − s/100)^1.6.
        Assert.Equal(2.32f, SlipScale.LockRearLine(0.1f), 2);
        Assert.Equal(1.82f, SlipScale.LockRearLine(0.3f), 2);
        Assert.Equal(1.39f, SlipScale.LockRearLine(0.5f), 2);
        Assert.Equal(0.94f, SlipScale.LockRearLine(0.8f), 2);
        Assert.Equal(0.8f, SlipScale.LockRearLine(1f), 4);
        // The front a whole point above, never over 2.85.
        Assert.Equal(2.85f, SlipScale.LockFrontLine(0.1f), 4);
        Assert.Equal(2.85f, SlipScale.LockFrontLine(0.28f), 4);
        Assert.Equal(2.82f, SlipScale.LockFrontLine(0.3f), 2);
        Assert.Equal(2.39f, SlipScale.LockFrontLine(0.5f), 2);
        Assert.Equal(1.94f, SlipScale.LockFrontLine(0.8f), 2);
        Assert.Equal(1.8f, SlipScale.LockFrontLine(1f), 4);
        float rearBefore = float.PositiveInfinity, frontBefore = float.PositiveInfinity;
        for (var s = 1; s <= 100; s++)
        {
            var rear = SlipScale.LockRearLine(s / 100f);
            var front = SlipScale.LockFrontLine(s / 100f);
            Assert.True(rear <= rearBefore && front <= frontBefore, $"{s}: {rear} {front} after {rearBefore} {frontBefore}");
            Assert.True(rear < front && front < SlipScale.LockLost, $"{s}: {rear} {front}");
            rearBefore = rear;
            frontBefore = front;
        }
    }

    [Fact]
    public void The_progress_climbs_on_a_log_scale_from_the_line_to_lost()
    {
        var line = SlipScale.LockRearLine(0.3f);
        Assert.Equal(0f, SlipScale.Progress(line, line, 3f));
        Assert.Equal(0f, SlipScale.Progress(1f, line, 3f));
        Assert.Equal(1f, SlipScale.Progress(3f, line, 3f), 4);
        Assert.Equal(1f, SlipScale.Progress(9f, line, 3f));
        Assert.Equal(0.5f, SlipScale.Progress((float)Math.Sqrt(line * 3f), line, 3f), 3);
        Assert.Equal(0f, SlipScale.Progress(5f, float.PositiveInfinity, 3f));
        Assert.Equal(0f, SlipScale.Progress(float.NaN, line, 3f));
    }

    [Fact]
    public void The_page_words_and_the_grip_share_follow_the_sensitivity()
    {
        // The lock has no "at the limit": its scale was not measured in grip.
        var brake = XboxEffect.BrakeLock;
        Assert.Equal(SlipBand.OnlyWhenLost, SlipScale.Band(brake, 0f));
        Assert.Equal(SlipBand.RightBefore, SlipScale.Band(brake, 0.01f));
        Assert.Equal(SlipBand.RightBefore, SlipScale.Band(brake, 0.2f));
        Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(brake, 0.21f));
        Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(brake, 0.3f));
        Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(brake, 0.5f));
        Assert.Equal(SlipBand.BeforeTheLimit, SlipScale.Band(brake, 0.51f));
        Assert.Equal(SlipBand.BeforeTheLimit, SlipScale.Band(brake, 1f));
        // The slides: from 10 to 25 the line sits on the grip's plateau, the tyre's limit.
        foreach (var effect in new[] { XboxEffect.Wheelspin, XboxEffect.Understeer, XboxEffect.Oversteer })
        {
            Assert.Equal(SlipBand.OnlyWhenLost, SlipScale.Band(effect, 0f));
            Assert.Equal(SlipBand.RightBefore, SlipScale.Band(effect, 0.01f));
            Assert.Equal(SlipBand.RightBefore, SlipScale.Band(effect, 0.09f));
            Assert.Equal(SlipBand.AtTheLimit, SlipScale.Band(effect, 0.1f));
            Assert.Equal(SlipBand.AtTheLimit, SlipScale.Band(effect, 0.25f));
            Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(effect, 0.26f));
            Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(effect, 0.3f));
            Assert.Equal(SlipBand.ABitBefore, SlipScale.Band(effect, 0.55f));
            Assert.Equal(SlipBand.BeforeTheLimit, SlipScale.Band(effect, 0.56f));
            Assert.Equal(SlipBand.BeforeTheLimit, SlipScale.Band(effect, 1f));
        }

        // The grip share for understeer and oversteer, from 10 up, in steps of 5.
        Assert.Null(SlipScale.GripPercent(0f));
        Assert.Null(SlipScale.GripPercent(0.09f));
        Assert.Equal(100, SlipScale.GripPercent(0.1f));
        Assert.Equal(95, SlipScale.GripPercent(0.2f));
        Assert.Equal(95, SlipScale.GripPercent(0.3f));
        Assert.Equal(90, SlipScale.GripPercent(0.4f));
        Assert.Equal(85, SlipScale.GripPercent(0.5f));
        Assert.Equal(85, SlipScale.GripPercent(0.6f));
        Assert.Equal(80, SlipScale.GripPercent(0.7f));
        Assert.Equal(75, SlipScale.GripPercent(0.8f));
        Assert.Equal(75, SlipScale.GripPercent(0.9f));
        Assert.Equal(70, SlipScale.GripPercent(1f));
        var before = 100;
        for (var s = 10; s <= 100; s += 1)
        {
            var x = SlipScale.GripPercent(s / 100f)!.Value;
            Assert.Equal(0, x % 5);
            Assert.True(x <= before, $"{s}: {x}");
            before = x;
        }
        Assert.Equal(30, SlipScale.Rounded(0.3f));
    }

    // --- The stages ---

    /// <summary>Feeds one watch at a packet rate: each reading high (P) or low (0), with no warning (sensitivity 0).</summary>
    private static SlipStage[] Feed(SlipWatch watch, double perSecond, params bool[] high)
    {
        var stages = new SlipStage[high.Length];
        for (var i = 0; i < high.Length; i++)
            stages[i] = watch.Update(true, high[i] ? watch.Lost : 0f, float.PositiveInfinity, (long)Math.Round(i * 1000 / perSecond));
        return stages;
    }

    [Fact]
    public void Two_readings_past_lost_are_ignored_three_of_five_are_lost_at_60_and_100_a_second()
    {
        const bool H = true, L = false;
        foreach (var rate in new[] { 60.0, 100.0 })
        {
            Assert.DoesNotContain(SlipStage.Lost, Feed(SlipWatch.Trigger(3f), rate, H, H, L, L, L, L, L, L, L, L));
            // Lone touches three readings apart never gather three in five.
            Assert.DoesNotContain(SlipStage.Lost, Feed(SlipWatch.Trigger(3f), rate, H, L, L, H, L, L, H, L, L, H));
            var row = Feed(SlipWatch.Trigger(3f), rate, H, H, H);
            Assert.Equal(new[] { SlipStage.None, SlipStage.None, SlipStage.Lost }, row);
            // Three of five, not in a row: lost on the third.
            row = Feed(SlipWatch.Trigger(3f), rate, H, L, H, L, H);
            Assert.Equal(SlipStage.None, row[3]);
            Assert.Equal(SlipStage.Lost, row[4]);
        }
    }

    [Fact]
    public void Three_readings_bunched_within_20_ms_are_not_lost_yet()
    {
        var w = SlipWatch.Trigger(3f);
        Assert.Equal(SlipStage.None, w.Update(true, 3f, float.PositiveInfinity, 0));
        Assert.Equal(SlipStage.None, w.Update(true, 3f, float.PositiveInfinity, 5));
        Assert.Equal(SlipStage.None, w.Update(true, 3f, float.PositiveInfinity, 10));
        Assert.Equal(SlipStage.Lost, w.Update(true, 3f, float.PositiveInfinity, 25));
    }

    [Fact]
    public void Lost_lasts_at_least_120_ms_on_a_trigger_and_200_on_a_grip()
    {
        foreach (var (watch, min) in new[] { (SlipWatch.Trigger(3f), SlipWatch.TriggerMinLostMs), (SlipWatch.Grip(1.5f), SlipWatch.GripMinLostMs) })
        {
            for (long t = 0; t <= 20; t += 10) watch.Update(true, watch.Lost, float.PositiveInfinity, t);
            Assert.Equal(SlipStage.Lost, watch.Stage);
            // Back under at once: it still lasts its minimum from its start at 20.
            for (long t = 30; t < 20 + min; t += 10)
                Assert.Equal(SlipStage.Lost, watch.Update(true, 0f, float.PositiveInfinity, t));
            Assert.Equal(SlipStage.None, watch.Update(true, 0f, float.PositiveInfinity, 20 + min));
        }
    }

    [Fact]
    public void Dips_shorter_than_80_ms_are_joined_and_a_long_one_ends_it()
    {
        var w = SlipWatch.Trigger(3f);
        for (long t = 0; t <= 200; t += 10) w.Update(true, 3.2f, float.PositiveInfinity, t);
        Assert.Equal(SlipStage.Lost, w.Stage);
        // 70 ms under (210 to 280), then past again: one lost all along.
        for (long t = 210; t <= 280; t += 10) Assert.Equal(SlipStage.Lost, w.Update(true, 0.5f, float.PositiveInfinity, t));
        Assert.Equal(SlipStage.Lost, w.Update(true, 3.2f, float.PositiveInfinity, 290));
        // Between 0.9 P and P is not "under": it holds.
        for (long t = 300; t <= 800; t += 10) Assert.Equal(SlipStage.Lost, w.Update(true, 2.8f, float.PositiveInfinity, t));
        // Under for 80 ms: over.
        for (long t = 810; t < 890; t += 10) Assert.Equal(SlipStage.Lost, w.Update(true, 2.6f, float.PositiveInfinity, t));
        Assert.Equal(SlipStage.None, w.Update(true, 2.6f, float.PositiveInfinity, 890));
    }

    [Fact]
    public void Letting_go_of_the_pedal_ends_it_at_once_and_forgets()
    {
        var w = SlipWatch.Trigger(3f);
        for (long t = 0; t <= 20; t += 10) w.Update(true, 4f, float.PositiveInfinity, t);
        Assert.Equal(SlipStage.Lost, w.Stage);
        Assert.Equal(SlipStage.None, w.Update(false, 4f, float.PositiveInfinity, 30));
        // Back on the pedal, the readings from before do not count.
        Assert.Equal(SlipStage.None, w.Update(true, 4f, float.PositiveInfinity, 40));
        Assert.Equal(SlipStage.None, w.Update(true, 4f, float.PositiveInfinity, 50));
        Assert.Equal(SlipStage.Lost, w.Update(true, 4f, float.PositiveInfinity, 60));
        // A gap in the telemetry starts afresh too.
        Assert.Equal(SlipStage.None, w.Update(true, 4f, float.PositiveInfinity, 60 + SlipWatch.StaleMs + 1));
    }

    [Fact]
    public void A_trigger_warns_on_the_top_of_its_last_three_readings_and_holds_370_ms_before_it_goes_off()
    {
        // The spin at sensitivity 30: the line at 0.773, "perdeu" at 1.5.
        var line = SlipScale.SlideWarnLine(0.3f);
        var w = SlipWatch.Trigger(1.5f);
        long t = 0;
        // It needs three readings since the gate opened: one or two are not a window yet.
        Assert.Equal(SlipStage.None, w.Update(true, 0.8f, line, t += 10));
        Assert.Equal(SlipStage.None, w.Update(true, 0.8f, line, t += 10));
        Assert.Equal(SlipStage.Warn, w.Update(true, 0.8f, line, t += 10));
        for (var i = 0; i < 3; i++) w.Update(true, 0.8f, line, t += 10);
        // Under the line but above 0.9 of it: stays on.
        for (var i = 0; i < 10; i++) Assert.Equal(SlipStage.Warn, w.Update(true, 0.72f, line, t += 10));
        // Well under (the window's top at 0.5 from t = 190): still on until 370 ms after it came on at 30, off at 400.
        while (t < 390) Assert.Equal(SlipStage.Warn, w.Update(true, 0.5f, line, t += 10));
        Assert.Equal(0f, w.Progress);
        Assert.Equal(SlipStage.None, w.Update(true, 0.5f, line, 400));
        // From nothing, the same 0.72 never turns it on.
        var fresh = SlipWatch.Trigger(1.5f);
        for (var i = 0; i < 10; i++) Assert.Equal(SlipStage.None, fresh.Update(true, 0.72f, line, i * 10));

        // The top of the window, not its mean: two readings at 0 and one past the line warn (a lock or a spin comes
        // in 10–20 ms touches that a mean diluted). So the brake hovering around its pedal setting, with a reading
        // past the line among the first three of a press, warns at the third; the gate closing still ends it at
        // once, hold or no hold (the first round's mean kept such a press quiet).
        var hover = SlipWatch.Trigger(1.5f);
        for (var press = 0; press < 3; press++)
        {
            Assert.Equal(SlipStage.None, hover.Update(true, 0.8f, line, press * 100));
            Assert.Equal(SlipStage.None, hover.Update(true, 0.2f, line, press * 100 + 10));
            Assert.Equal(SlipStage.Warn, hover.Update(true, 0.2f, line, press * 100 + 20));
            Assert.Equal(SlipStage.None, hover.Update(false, 0f, line, press * 100 + 30));
        }

        // "Perdeu" wins over the hold, and a gap in the telemetry drops the hold with everything else.
        var lost = SlipWatch.Trigger(1.5f);
        for (long at = 0; at <= 20; at += 10) lost.Update(true, 0.8f, line, at);
        Assert.Equal(SlipStage.Warn, lost.Stage);
        for (long at = 30; at <= 50; at += 10) lost.Update(true, 1.6f, line, at);
        Assert.Equal(SlipStage.Lost, lost.Stage);
        Assert.Equal(SlipStage.None, lost.Update(true, 0f, line, 50 + SlipWatch.StaleMs + 1));

        // Half way from the line to "perdeu" on the log scale.
        var half = SlipWatch.Trigger(1.5f);
        for (var i = 0; i < 5; i++) half.Update(true, (float)Math.Sqrt(line * 1.5f), line, i * 10);
        Assert.Equal(0.5f, half.Progress, 2);
    }

    [Fact]
    public void A_grip_warns_on_the_mean_of_its_last_eight_readings_and_holds_420_ms()
    {
        var line = SlipScale.SlideWarnLine(0.3f);
        var grip = SlipWatch.Grip(1.5f);
        // Seven readings at 0 and one at 6: a mean of 0.75, under the line (0.773). The next makes it 1.5: a warning,
        // not "perdeu" (two readings at P, not three).
        for (var i = 0; i < 7; i++) Assert.Equal(SlipStage.None, grip.Update(true, 0f, line, i * 10));
        Assert.Equal(SlipStage.None, grip.Update(true, 6f, line, 70));
        Assert.Equal(SlipStage.Warn, grip.Update(true, 6f, line, 80));
        // Back at 0: the mean is under 0.9 of the line from t = 140, but the warning holds 420 ms from 80.
        for (long t = 90; t < 500; t += 10) Assert.Equal(SlipStage.Warn, grip.Update(true, 0f, line, t));
        Assert.Equal(SlipStage.None, grip.Update(true, 0f, line, 500));
        // The gate closing ends it at once.
        var gate = SlipWatch.Grip(1.5f);
        for (long t = 0; t < 30; t += 10) gate.Update(true, 1f, line, t);
        Assert.Equal(SlipStage.Warn, gate.Stage);
        Assert.Equal(SlipStage.None, gate.Update(false, 1f, line, 30));
    }

    [Fact]
    public void The_brake_rear_warns_on_its_own_lower_line_and_sensitivity_0_only_on_lost()
    {
        var front = SlipScale.LockFrontLine(0.3f);   // 2.82
        var rear = SlipScale.LockRearLine(0.3f);     // 1.82
        var w = SlipWatch.Trigger(3f);
        // The rear at 1.9, past its line: warns at the third reading.
        Assert.Equal(SlipStage.None, w.Update(true, 0f, 1.9f, front, rear, 0));
        Assert.Equal(SlipStage.None, w.Update(true, 0f, 1.9f, front, rear, 10));
        Assert.Equal(SlipStage.Warn, w.Update(true, 0f, 1.9f, front, rear, 20));
        Assert.InRange(w.Progress, 0.05f, 0.15f);
        // A front at 2, under its 2.82, never warns, however long; one at 2.9 does.
        var quiet = SlipWatch.Trigger(3f);
        for (var i = 0; i < 20; i++) Assert.Equal(SlipStage.None, quiet.Update(true, 2f, 0f, front, rear, i * 10));
        var loud = SlipWatch.Trigger(3f);
        loud.Update(true, 2.9f, 0f, front, rear, 0);
        loud.Update(true, 2.9f, 0f, front, rear, 10);
        Assert.Equal(SlipStage.Warn, loud.Update(true, 2.9f, 0f, front, rear, 20));

        // At 0 nothing warns, whatever the slip, until it is lost.
        var only = SlipWatch.Trigger(3f);
        var noFront = SlipScale.LockFrontLine(0f);
        var noRear = SlipScale.LockRearLine(0f);
        for (var i = 0; i < 20; i++) Assert.Equal(SlipStage.None, only.Update(true, 2.9f, 2.9f, noFront, noRear, i * 10));
        only.Update(true, 3f, 0f, noFront, noRear, 200);
        only.Update(true, 0f, 3f, noFront, noRear, 210);
        Assert.Equal(SlipStage.Lost, only.Update(true, 3f, 0f, noFront, noRear, 220));
    }

    // --- The taps ---

    /// <summary>The level of one motor over time, 1 ms apart, at a fixed stage and progress.</summary>
    private static float[] Play(SlipPulse pulse, SlipStage stage, float progress, float strength, int ms)
    {
        var levels = new float[ms];
        for (var t = 0; t < ms; t++) levels[t] = pulse.Level(stage, progress, strength, t);
        return levels;
    }

    /// <summary>The (start, length) of each stretch where the motor is on.</summary>
    private static List<(int start, int length)> Taps(float[] levels)
    {
        var taps = new List<(int, int)>();
        var start = -1;
        for (var t = 0; t <= levels.Length; t++)
        {
            var on = t < levels.Length && levels[t] > 0f;
            if (on && start < 0) start = t;
            if (!on && start >= 0)
            {
                taps.Add((start, t - start));
                start = -1;
            }
        }
        return taps;
    }

    [Fact]
    public void A_warning_taps_140_ms_with_nothing_between_and_the_gap_shrinks_from_210_to_110()
    {
        var slow = Play(new SlipPulse(SlipBeat.Trigger), SlipStage.Warn, 0f, 1f, 1500);
        Assert.Equal(new[] { (0, 140), (350, 140), (700, 140), (1050, 140), (1400, 100) }, Taps(slow));
        Assert.All(slow, l => Assert.True(l == 0f || Math.Abs(l - 0.35f) < 1e-6f, l.ToString()));
        var fast = Play(new SlipPulse(SlipBeat.Trigger), SlipStage.Warn, 1f, 1f, 700);
        Assert.Equal(new[] { (0, 140), (250, 140), (500, 140) }, Taps(fast));
        Assert.All(fast, l => Assert.True(l == 0f || Math.Abs(l - 0.55f) < 1e-6f, l.ToString()));
        // Never above 55% of the strength, never below 1% while on.
        foreach (var strength in new[] { 1f, 0.5f, 0.03f, 0.001f })
            foreach (var x in new[] { 0f, 0.5f, 1f })
            {
                var tap = SlipPulse.TapLevel(strength, x);
                Assert.InRange(tap, SlipPulse.MinTap, Math.Max(SlipPulse.MinTap, 0.55f * strength + 1e-6f));
            }
        Assert.Equal(0f, SlipPulse.TapLevel(0f, 1f));
        Assert.All(Play(new SlipPulse(SlipBeat.Trigger), SlipStage.Warn, 1f, 0f, 300), l => Assert.Equal(0f, l));
    }

    [Fact]
    public void A_started_tap_finishes_a_new_warning_taps_at_once_and_lost_is_steady_at_the_strength()
    {
        var pulse = new SlipPulse(SlipBeat.Trigger);
        Assert.Equal(0.35f, pulse.Level(SlipStage.Warn, 0f, 1f, 0));
        for (long t = 10; t < 140; t += 10) Assert.Equal(0.35f, pulse.Level(SlipStage.None, 0f, 1f, t));
        Assert.Equal(0f, pulse.Level(SlipStage.None, 0f, 1f, 140));
        // A new warning right after: its first tap comes at once, not after the gap the last tap left behind.
        Assert.Equal(0.35f, pulse.Level(SlipStage.Warn, 0f, 1f, 150));
        for (long t = 160; t < 290; t += 10) pulse.Level(SlipStage.Warn, 0f, 1f, t);
        // A warning that goes on waits its gap (210 at progress 0): the tap ended at 290, the next comes at 500.
        Assert.Equal(0f, pulse.Level(SlipStage.Warn, 0f, 1f, 290));
        Assert.Equal(0f, pulse.Level(SlipStage.Warn, 0f, 1f, 499));
        Assert.Equal(0.35f, pulse.Level(SlipStage.Warn, 0f, 1f, 500));

        var steady = new SlipPulse(SlipBeat.Trigger);
        for (long t = 200; t <= 590; t += 10) Assert.Equal(0.8f, steady.Level(SlipStage.Lost, 0f, 0.8f, t));
        // Back to a warning (the last lost packet at 590): the next tap waits 120 ms, so the two stay apart.
        Assert.Equal(0f, steady.Level(SlipStage.Warn, 0f, 0.8f, 600));
        Assert.Equal(0f, steady.Level(SlipStage.Warn, 0f, 0.8f, 590 + 119));
        Assert.Equal(0.28f, steady.Level(SlipStage.Warn, 0f, 0.8f, 590 + 120), 4);
        // Lost straight from a tap: steady at once.
        Assert.Equal(0.8f, steady.Level(SlipStage.Lost, 0f, 0.8f, 590 + 130));
        // The rest after "perdeu" stays through a quiet spell: a warning 50 ms after it still waits the 120.
        Assert.Equal(0f, steady.Level(SlipStage.None, 0f, 0.8f, 740));
        Assert.Equal(0f, steady.Level(SlipStage.Warn, 0f, 0.8f, 770));
        Assert.Equal(0.28f, steady.Level(SlipStage.Warn, 0f, 0.8f, 840), 4);
    }

    [Fact]
    public void A_grip_pulse_opens_with_a_kick_of_three_quarters_of_the_strength_never_above_lost()
    {
        var levels = Play(new SlipPulse(SlipBeat.Grip), SlipStage.Warn, 0f, 1f, 600);
        Assert.Equal(new[] { (0, 160), (400, 160) }, Taps(levels));
        Assert.Equal(0.45f, levels[0]);
        Assert.Equal(0.45f, levels[89]);
        Assert.Equal(0.35f, levels[90]);
        Assert.Equal(0.35f, levels[159]);
        var fast = Play(new SlipPulse(SlipBeat.Grip), SlipStage.Warn, 1f, 1f, 600);
        Assert.Equal(new[] { (0, 160), (280, 160), (560, 40) }, Taps(fast));
        foreach (var strength in new[] { 1f, 0.7f, 0.55f, 0.2f, 0.05f })
            foreach (var x in new[] { 0f, 1f })
            {
                var tap = SlipPulse.TapLevel(strength, x);
                var kick = SlipPulse.Kick(strength, tap);
                Assert.True(kick <= strength + 1e-6f, $"{strength} {x}: {kick}");
                Assert.True(kick >= tap);
                Assert.True(kick <= Math.Max(tap, Math.Min(SlipPulse.KickTop, SlipPulse.KickShare * strength)) + 1e-6f, $"{strength} {x}: {kick}");
            }
        // The owner's understeer (55%) and oversteer (70%): kicks of 0.41 and 0.45 against a "perdeu" of 0.55 and 0.70.
        Assert.Equal(0.4125f, SlipPulse.Kick(0.55f, SlipPulse.TapLevel(0.55f, 0f)), 4);
        Assert.Equal(0.45f, SlipPulse.Kick(0.7f, SlipPulse.TapLevel(0.7f, 0f)), 4);
        Assert.Equal(0.15f, SlipPulse.Kick(0.2f, SlipPulse.TapLevel(0.2f, 0f)), 4);
    }

    [Fact]
    public void The_test_button_warns_for_1_2_s_then_is_lost_for_0_8_s()
    {
        Assert.Equal(2000, SlipPulse.SampleMs(0.3f));
        Assert.Equal(800, SlipPulse.SampleMs(0f));
        var levels = new float[2100];
        for (var t = 0; t < levels.Length; t++) levels[t] = SlipPulse.Sample(SlipBeat.Trigger, 1f, 0.3f, t);
        Assert.Equal(0.35f, levels[0]);
        Assert.Equal(0f, levels[140]);
        for (var t = 0; t < 1200; t++) Assert.True(levels[t] <= 0.55f + 1e-6f, $"{t}: {levels[t]}");
        for (var t = 1200; t < 2000; t++) Assert.Equal(1f, levels[t]);
        Assert.Equal(0f, levels[2000]);
        var taps = Taps(levels[..1200]);
        Assert.InRange(taps.Count, 4, 6);
        Assert.All(taps.Take(taps.Count - 1), tap => Assert.Equal(140, tap.length));
        // The gaps shrink as the warning nears "perdeu".
        Assert.True(taps[1].start - taps[0].start > taps[^1].start - taps[^2].start);

        // At 0: "perdeu" alone, at once.
        Assert.Equal(1f, SlipPulse.Sample(SlipBeat.Trigger, 1f, 0f, 0));
        Assert.Equal(1f, SlipPulse.Sample(SlipBeat.Trigger, 1f, 0f, 799));
        Assert.Equal(0f, SlipPulse.Sample(SlipBeat.Trigger, 1f, 0f, 800));
        // A grip's test opens each pulse with its 90 ms kick, then the tap.
        Assert.Equal(0.45f, SlipPulse.Sample(SlipBeat.Grip, 0.7f, 0.3f, 0));
        Assert.Equal(0.45f, SlipPulse.Sample(SlipBeat.Grip, 0.7f, 0.3f, 89));
        Assert.Equal(0.245f, SlipPulse.Sample(SlipBeat.Grip, 0.7f, 0.3f, 100), 4);
    }

    // --- The kerbs' fade ---

    [Fact]
    public void The_kerbs_fade_after_a_rough_stretch_and_come_back_after_a_smooth_one()
    {
        var fade = new KerbFade();
        for (long t = 0; t <= 3000; t += 10) Assert.Equal(1f, fade.Gain(true, true, 3000, t));
        for (long t = 3010; t < 4000; t += 10) Assert.True(fade.Gain(true, true, 3000, t) < 1f);
        Assert.Equal(0.5f, fade.Gain(true, true, 3000, 4000), 4);
        for (long t = 4010; t < 5000; t += 10) fade.Gain(true, true, 3000, t);
        Assert.Equal(0f, fade.Gain(true, true, 3000, 5000));
        // Rough readings a whole second apart are two stretches, not one.
        var apart = new KerbFade();
        for (long t = 0; t <= 6000; t += 1000) Assert.Equal(1f, apart.Gain(true, true, 3000, t));
        // A 400 ms gap is the same stretch: still faded.
        Assert.Equal(0f, fade.Gain(false, true, 3000, 5200));
        Assert.Equal(0f, fade.Gain(true, true, 3000, 5400));
        // 500 ms smooth: the next kerb is whole again.
        Assert.Equal(0f, fade.Gain(false, true, 3000, 5600));
        Assert.Equal(1f, fade.Gain(true, true, 3000, 5900));
        Assert.Equal(0, fade.RoughMs(5900));
        // Off, it stays whole, but the stretch is still followed: turned on 4 s in, half faded at once.
        for (long t = 6000; t < 9900; t += 100) Assert.Equal(1f, fade.Gain(true, false, 3000, t));
        Assert.Equal(0.5f, fade.Gain(true, true, 3000, 9900), 4);
        // A shorter delay starts it sooner.
        var quick = new KerbFade();
        for (long t = 0; t <= 1000; t += 10) Assert.Equal(1f, quick.Gain(true, true, 1000, t));
        for (long t = 1010; t < 2000; t += 10) quick.Gain(true, true, 1000, t);
        Assert.Equal(0.5f, quick.Gain(true, true, 1000, 2000), 4);
    }
}
