using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The Xbox controller's four motors from the telemetry (ADR-0028, ADR-0035).</summary>
public class XboxFeelTests
{
    private static Packet Driving(int brake = 0, int throttle = 0, float speed = 30f) => new Packet
    {
        IsRaceOn = true,
        CarOrdinal = 3921,
        DrivetrainType = 1,
        NumCylinders = 6,
        Speed = speed,
        Brake = brake,
        Accel = throttle,
        Gear = 3,
        EngineMaxRpm = 8000,
        CurrentEngineRpm = 5000,
        AccelerationY = 9.8f,
    };

    private static XboxFeel Read(string json) =>
        ((XboxFeel)new DataContractJsonSerializer(typeof(XboxFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!).Clean();

    private static string Write<T>(T value)
    {
        var stream = new MemoryStream();
        new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>What a trigger motor is told for a level, in the motors' 2% steps.</summary>
    private static float Trigger(float level) => new XboxMotors(0f, 0f, LiveXbox.Drive(level), 0f).LeftTrigger;

    [Fact]
    public void DefaultsLeaveTheBrakeWeightAndTheEngineOffAndLiveOff()
    {
        var f = new XboxFeel();
        Assert.False(f.live);
        Assert.Equal(1f, f.Overall);
        Assert.False(f.brakeWeight!.on);
        Assert.False(f.engine!.on);
        Assert.True(f.brakeLock!.on && f.wheelspin!.on && f.shiftCue!.on && f.kerbs!.on && f.impacts!.on);
        Assert.True(f.understeer!.on && f.oversteer!.on);

        // A file from before an effect existed, or with numbers out of range.
        var old = Read("{\"live\":true,\"kerbs\":{\"on\":false,\"strength\":3}}");
        Assert.True(old.live);
        Assert.Equal(1f, old.overall);
        Assert.False(old.kerbs!.on);
        Assert.Equal(1f, old.kerbs.strength);
        Assert.Equal(XboxFeel.Default(XboxEffect.BrakeLock).slipStart, old.brakeLock!.slipStart);
        var fast = Read("{\"wheelspin\":{\"on\":true,\"strength\":0.5,\"hz\":40,\"hzTop\":2}}");
        Assert.Equal(XboxFeel.Steady, fast.wheelspin!.hz);
        Assert.Equal(fast.wheelspin.hz, fast.wheelspin.hzTop);
    }

    [Fact]
    public void NothingMovesOutOfTheCar()
    {
        var x = new LiveXbox();
        Assert.True(x.Update(new Packet(), new XboxFeel(), 0, shiftNow: true).IsOff);
        Assert.True(x.Update(Driving(), new XboxFeel(), 16).IsOff);
    }

    /// <summary>Packets every 16 ms from <paramref name="from"/> to <paramref name="to"/> (both in): the motors of the last.</summary>
    private static XboxMotors Run(LiveXbox x, Packet p, XboxFeel feel, long from, long to)
    {
        var m = XboxMotors.Off;
        for (var t = from; t <= to; t += 16) m = x.Update(p, feel, t);
        return m;
    }

    [Fact]
    public void ALockTapsTheLeftTriggerBeforeItAndIsSteadyOnceAWheelLocks()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(brake: 255);
        // Grip: the brake's rumble is off by default, so nothing.
        Assert.True(x.Update(p, feel, 0).IsOff);

        // The rears near locking (past the rear's line at sensitivity 30, 1.82, short of "perdeu", 3; the rear warns
        // first, it is the axle that locks): weak taps with the motor off between them, on the left trigger only.
        p.TireSlipRatio = new WheelSet(-0.3f, -0.3f, -2f, -2f);
        int on = 0, off = 0;
        for (long t = 16; t <= 1008; t += 16)
        {
            var m = x.Update(p, feel, t);
            Assert.Equal(0f, m.RightTrigger);
            Assert.Equal(0f, m.LeftMotor);
            Assert.Equal(0f, m.RightMotor);
            if (m.LeftTrigger == 0f) off++;
            else
            {
                on++;
                Assert.InRange(m.LeftTrigger, Trigger(0.35f), Trigger(0.55f));
            }
        }
        Assert.True(on >= 15 && off >= 30, $"{on} on, {off} off");
        Assert.Equal(SlipStage.Warn, x.Slip.LockStage);

        // Locked: after three readings over 20 ms or more, the whole strength, steady. A lock in a straight line is
        // not understeer: the grips stay still.
        p.TireSlipRatio = new WheelSet(-4f, -4f, -3f, -3f);
        x.Update(p, feel, 1024);
        x.Update(p, feel, 1040);
        for (long t = 1056; t < 2000; t += 16) Assert.Equal(new XboxMotors(0f, 0f, 1f, 0f), x.Update(p, feel, t));
        Assert.Equal(SlipStage.Lost, x.Slip.LockStage);
        Assert.Equal(4f, x.Slip.LockValue);

        // The foot comes off past half the pedal (the default gate): over at once.
        var lighter = Driving(brake: 100);
        lighter.TireSlipRatio = p.TireSlipRatio;
        Assert.Equal(0f, x.Update(lighter, feel, 2000).LeftTrigger);
        // Lost again, then the wheels roll again with the brake down: it lasts a moment more, then stops.
        Run(x, p, feel, 2016, 2496);
        p.TireSlipRatio = default;
        Assert.Equal(1f, x.Update(p, feel, 2512).LeftTrigger);
        Assert.Equal(0f, Run(x, p, feel, 2528, 2800).LeftTrigger);
    }

    [Fact]
    public void TheBrakeRumbleStaysQuietWhileTheLockWarnsOrIsLost()
    {
        var feel = new XboxFeel();
        feel.brakeWeight!.on = true;
        var x = new LiveXbox();
        var p = Driving(brake: 255);
        var weight = Trigger(0.25f);
        Assert.Equal(weight, Run(x, p, feel, 0, 160).LeftTrigger);
        // Warning (the rears past their line): the gaps between the taps stay empty, never the rumble.
        p.TireSlipRatio = new WheelSet(0f, 0f, -2f, -2f);
        Run(x, p, feel, 176, 240);
        Assert.Equal(SlipStage.Warn, x.Slip.LockStage);
        var gaps = 0;
        for (long t = 256; t <= 1200; t += 16)
        {
            var level = x.Update(p, feel, t).LeftTrigger;
            Assert.NotEqual(weight, level);
            if (level == 0f) gaps++;
        }
        Assert.True(gaps > 20, gaps.ToString());
        // Lost: steady, no rumble under it.
        p.TireSlipRatio = new WheelSet(-4f, -4f, 0f, 0f);
        Assert.Equal(1f, Run(x, p, feel, 1216, 1600).LeftTrigger);
        // Grip again: the rumble comes back once the lock is over.
        p.TireSlipRatio = default;
        Assert.Equal(weight, Run(x, p, feel, 1616, 2200).LeftTrigger);
    }

    [Fact]
    public void TheSlipEffectsReadOnlyTheirStrengthSensitivityAndPedal()
    {
        // A rear-wheel drive spinning its rears hard: lost, the whole strength on the right trigger.
        var feel = new XboxFeel();
        var p = Driving(throttle: 255);
        p.TireSlipRatio = new WheelSet(0f, 0f, 2f, 2f);
        var spin = Run(new LiveXbox(), p, feel, 0, 400);
        Assert.Equal(new XboxMotors(0f, 0f, 0f, Trigger(0.8f)), spin);

        // The numbers of beta 5 (start and top intensity and rhythm, slip starts and top) change nothing now.
        var odd = new XboxFeel();
        foreach (var e in new[] { XboxEffect.BrakeLock, XboxEffect.Wheelspin, XboxEffect.Understeer, XboxEffect.Oversteer })
        {
            var s = odd[e];
            s.strengthStart = 0.05f;
            s.hz = 1f;
            s.hzTop = 2f;
            s.slipStart = 4f;
            s.slipStartRear = 4f;
            s.slipFull = 8f;
        }
        odd.Clean();
        var a = new LiveXbox();
        var b = new LiveXbox();
        var slide = Driving(throttle: 255, brake: 0);
        for (long t = 0; t <= 2000; t += 16)
        {
            // Spin, then understeer, then oversteer, with the warning stage on the way to each.
            slide.TireSlipRatio = t < 700 ? new WheelSet(0f, 0f, 0.3f + t / 400f, 0.3f + t / 400f) : default;
            slide.TireSlipAngle = t < 700 ? default : t < 1400 ? new WheelSet(0.4f + (t - 700) / 500f, 0.4f + (t - 700) / 500f, 0.1f, 0.1f)
                : new WheelSet(0.1f, 0.1f, 0.4f + (t - 1400) / 400f, 0.4f + (t - 1400) / 400f);
            Assert.Equal(a.Update(slide, new XboxFeel(), t), b.Update(slide, odd, t));
        }

        // Turned off at the top, the effect is silent; its old start follows it down, for beta 5.
        feel.wheelspin!.strength = 0f;
        feel.Clean();
        Assert.Equal(0f, feel.wheelspin.strengthStart);
        Assert.Equal(0f, Run(new LiveXbox(), p, feel, 0, 400).RightTrigger);
    }

    [Fact]
    public void ATriggerNeverGetsLessThanTheMinimumDriveButStaysVariable()
    {
        Assert.Equal(0f, LiveXbox.Drive(0f));
        Assert.Equal(0f, LiveXbox.Drive(0.005f));
        Assert.InRange(LiveXbox.Drive(0.01f), LiveXbox.MinDrive, LiveXbox.MinDrive + 0.01f);
        Assert.Equal(0.6f, LiveXbox.Drive(0.5f), 3);
        Assert.Equal(1f, LiveXbox.Drive(1f));
        Assert.Equal(1f, LiveXbox.Drive(3f));
        Assert.Equal(0f, LiveXbox.Drive(float.NaN));

        // A light brake rumble still moves the trigger, and more brake is still more.
        var feel = new XboxFeel();
        feel.brakeWeight!.on = true;
        feel.brakeWeight.strength = 0.1f;
        var x = new LiveXbox();
        var light = x.Update(Driving(brake: 40), feel, 0).LeftTrigger;
        var full = x.Update(Driving(brake: 255), feel, 16).LeftTrigger;
        Assert.True(light >= LiveXbox.MinDrive && full > light, $"{light} {full}");
        // The grips have no such floor: a weak engine stays weak.
        feel.engine!.on = true;
        feel.engine.strength = 0.05f;
        Assert.InRange(x.Update(Driving(throttle: 255), feel, 32).RightMotor, 0.02f, 0.04f);
    }

    [Fact]
    public void AtALowOverallStrengthTheWarningTapsStillMoveTheTrigger()
    {
        // The owner's overall 10% with the wheelspin at 30%: the first round's taps (0.3 × 20–40% × 0.1, under
        // 1.2%) fell under the trigger's 1% cut and the warning was never felt. Each tap gets at least just over the
        // cut, after the overall strength, with the motor still at 0 between the taps.
        var feel = new XboxFeel { overall = 0.1f };
        feel.wheelspin!.strength = 0.3f;
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        // Past the line at sensitivity 30 (0.77), short of "perdeu" (1.5).
        p.TireSlipRatio = new WheelSet(0f, 0f, 1.2f, 1.2f);
        int on = 0, off = 0;
        for (long t = 0; t <= 1200; t += 16)
        {
            var level = x.Update(p, feel, t).RightTrigger;
            if (level == 0f) off++;
            else
            {
                on++;
                Assert.True(level >= LiveXbox.MinDrive, level.ToString());
            }
        }
        Assert.Equal(SlipStage.Warn, x.Slip.SpinStage);
        Assert.True(on >= 15 && off >= 30, $"{on} on, {off} off");

        // "Perdeu" stays the effect's strength times the overall, never weaker than a tap.
        p.TireSlipRatio = new WheelSet(0f, 0f, 2f, 2f);
        var lost = Run(x, p, feel, 1216, 1600).RightTrigger;
        Assert.Equal(Trigger(0.03f), lost);
        Assert.True(lost >= Trigger(0.0105f));
        // The test button the same way.
        Assert.Equal(Trigger(0.0105f), LiveXbox.Sample(XboxEffect.Wheelspin, feel, 0f, 0).RightTrigger);
        Assert.Equal(0f, LiveXbox.Sample(XboxEffect.Wheelspin, feel, 0f, 150).RightTrigger);
        // A strength too weak for "perdeu" to pass the cut leaves the taps silent too: never above "perdeu".
        feel.wheelspin.strength = 0.05f;
        Assert.True(LiveXbox.Sample(XboxEffect.Wheelspin, feel, 0f, 0).IsOff);
    }

    [Fact]
    public void TheShiftCueIsABumpOnBothGripsByDefaultAndLeavesTheTriggerToTheSpin()
    {
        var feel = new XboxFeel();
        Assert.Equal(CuePlace.Body, feel.Cue);
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        p.TireSlipRatio = new WheelSet(0f, 0f, 3.6f, 3.6f);
        var spin = Trigger(0.8f);
        Assert.Equal(spin, Run(x, p, feel, 0, 992).RightTrigger);
        Assert.Equal(0f, x.Update(p, feel, 992).LeftMotor);
        // The shift point: both grips bump, firm, for the hold; the spin goes on on the trigger.
        var m = x.Update(p, feel, 1000, shiftNow: true);
        Assert.Equal(new XboxMotors(0.8f, 0.8f, 0f, spin), m);
        Assert.Equal(m, x.Update(p, feel, 1000 + LiveXbox.CueHold - 10));
        Assert.Equal(new XboxMotors(0f, 0f, 0f, spin), x.Update(p, feel, 1000 + LiveXbox.CueHold));
    }

    [Fact]
    public void TheGripsBumpOnceEachTimeThePointComesNotForAsLongAsTheFootStaysDown()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        // Flat on the limiter for 2 s: "shift now" on every packet, one bump, then the grips are free.
        for (long t = 0; t <= 2000; t += 16)
        {
            var m = x.Update(p, feel, t, shiftNow: true);
            Assert.Equal(t < LiveXbox.CueHold ? new XboxMotors(0.8f, 0.8f, 0f, 0f) : XboxMotors.Off, m);
        }
        // ...so an understeer meanwhile (near its "perdeu", 1.5) is felt as itself, not hidden under the cue: its
        // first warning pulse, opening with its 90 ms kick (0.75 × 0.55 = 0.41, 0.42 in 2% steps), once the grips'
        // mean of readings passes the line at the third reading (2048).
        var slide = Driving(throttle: 255);
        slide.TireSlipAngle = new WheelSet(1.4f, 1.4f, 0.3f, 0.3f);
        var felt = 0f;
        for (long t = 2016; t <= 2128; t += 16)
        {
            var m = x.Update(slide, feel, t, shiftNow: true);
            Assert.Equal(0f, m.LeftMotor);
            felt = Math.Max(felt, m.RightMotor);
        }
        Assert.Equal(0.42f, felt, 2);
        // The slide over: the warning holds 420 ms from 2048 with the pulse's gap (240 ms from its end at 2208) empty.
        for (long t = 2144; t <= 2224; t += 16) x.Update(p, feel, t);

        // A throttle or rpm that wavers at the point is the same point: no second bump (the understeer's pulse is over).
        Assert.True(x.Update(p, feel, 2240).IsOff);
        Assert.True(x.Update(p, feel, 2128 + LiveXbox.CueReArm, shiftNow: true).IsOff);
        // Gone for longer, the point comes again: a new bump.
        Assert.Equal(0.8f, x.Update(p, feel, 2800, shiftNow: true).LeftMotor);
        Assert.True(x.Update(p, feel, 2800 + LiveXbox.CueHold + 50, shiftNow: true).IsOff);
        // The next gear's point, even with "shift now" never gone: a new bump.
        p.Gear = 4;
        Assert.Equal(0.8f, x.Update(p, feel, 2800 + LiveXbox.CueHold + 66, shiftNow: true).RightMotor);

        // On the trigger the cue lasts while "shift now" does, as on the DualSense; on both, the
        // trigger lasts and the grips bump once.
        foreach (var place in new[] { CuePlace.Trigger, CuePlace.Both })
        {
            feel.cuePlace = place.ToString();
            var y = new LiveXbox();
            for (long t = 0; t <= 1000; t += 16)
            {
                var grips = place == CuePlace.Both && t < LiveXbox.CueHold ? 0.8f : 0f;
                Assert.Equal(new XboxMotors(grips, grips, 0f, Trigger(0.8f)), y.Update(p, feel, t, shiftNow: true));
            }
        }
    }

    [Fact]
    public void TheShiftCueCanGoOnTheTriggerOrOnBoth()
    {
        var feel = new XboxFeel { cuePlace = nameof(CuePlace.Trigger) };
        feel.wheelspin!.strength = 0.5f;
        feel.Clean();
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        p.TireSlipRatio = new WheelSet(0f, 0f, 3.6f, 3.6f);
        Assert.Equal(Trigger(0.5f), Run(x, p, feel, 0, 992).RightTrigger);
        // On the trigger the cue goes before the spin, and the grips stay still.
        Assert.Equal(new XboxMotors(0f, 0f, 0f, Trigger(0.8f)), x.Update(p, feel, 1000, shiftNow: true));
        Assert.Equal(Trigger(0.5f), x.Update(p, feel, 1000 + LiveXbox.CueHold).RightTrigger);

        feel.cuePlace = nameof(CuePlace.Both);
        Assert.Equal(new XboxMotors(0.8f, 0.8f, 0f, Trigger(0.8f)), x.Update(p, feel, 2000, shiftNow: true));

        // A cue with a rhythm starts on its strong half, whenever it comes.
        feel.cuePlace = nameof(CuePlace.Body);
        feel.shiftCue!.hz = 5f;
        Assert.Equal(0.8f, x.Update(p, feel, 3037, shiftNow: true).LeftMotor);
        Assert.Equal(0.8f, x.Update(p, feel, 3037 + 50).LeftMotor);
        Assert.Equal(0f, x.Update(p, feel, 3037 + 150).LeftMotor);
    }

    [Fact]
    public void OldFilesGetTheBumpAndTheirOldCueRhythmTheNewOne()
    {
        // A file from before the choice: the bump, and the old default rhythm (10) becomes the firm bump.
        var old = Read("{\"live\":true,\"shiftCue\":{\"on\":true,\"strength\":0.6,\"hz\":10}}");
        Assert.Equal(CuePlace.Body, old.Cue);
        Assert.Equal(nameof(CuePlace.Body), old.cuePlace);
        Assert.Equal(XboxFeel.Steady, old.shiftCue!.hz);
        Assert.Equal(0.6f, old.shiftCue.strength);
        // A rhythm the player chose stays; a file with the choice keeps it.
        Assert.Equal(4f, Read("{\"shiftCue\":{\"on\":true,\"strength\":0.6,\"hz\":4}}").shiftCue!.hz);
        var chosen = Read("{\"cuePlace\":\"Trigger\",\"shiftCue\":{\"on\":true,\"strength\":0.6,\"hz\":10}}");
        Assert.Equal(CuePlace.Trigger, chosen.Cue);
        Assert.Equal(10f, chosen.shiftCue!.hz);
        Assert.Equal(CuePlace.Both, Read("{\"cuePlace\":\"Both\"}").Cue);
        Assert.Equal(CuePlace.Body, Read("{\"cuePlace\":\"Nowhere\"}").Cue);
        // Cleaning again changes nothing.
        old.shiftCue.hz = 10f;
        Assert.Equal(10f, old.Clean().shiftCue!.hz);
    }

    [Fact]
    public void UndersteerTapsTheRightGripAndOversteerTheLeftThenBothGoSteady()
    {
        var feel = new XboxFeel();
        // The fronts past the line (0.77 at sensitivity 30), short of "perdeu" (1.5): pulses with nothing between,
        // each opening with its kick (0.75 × 0.55 = 0.41, 0.42 in 2% steps; the body 0.27, 0.28), on the light
        // right grip only.
        var under = Driving();
        under.TireSlipAngle = new WheelSet(1.25f, 1.25f, 0.3f, 0.3f);
        var x = new LiveXbox();
        int on = 0, off = 0;
        for (long t = 0; t <= 1000; t += 10)
        {
            var m = x.Update(under, feel, t);
            Assert.Equal(0f, m.LeftMotor);
            Assert.Equal(0f, m.LeftTrigger + m.RightTrigger);
            if (m.RightMotor == 0f) off++;
            else
            {
                on++;
                Assert.InRange(m.RightMotor, LiveXbox.GripTapFloor, 0.42f);
            }
        }
        Assert.True(on >= 25 && off >= 40, $"{on} on, {off} off");
        Assert.Equal(SlipStage.Warn, x.Slip.Understeer);
        // Past "perdeu": the whole strength, steady.
        under.TireSlipAngle = new WheelSet(1.8f, 1.8f, 0.3f, 0.3f);
        for (long t = 1010; t < 1040; t += 10) x.Update(under, feel, t);
        for (long t = 1040; t < 2000; t += 10) Assert.Equal(new XboxMotors(0f, 0.55f, 0f, 0f), x.Update(under, feel, t));

        // The rear stepping out: the heavy left grip, stronger.
        var over = Driving();
        over.TireSlipAngle = new WheelSet(0.3f, 0.3f, 1.8f, 1.8f);
        Assert.Equal(new XboxMotors(0.7f, 0f, 0f, 0f), Run(new LiveXbox(), over, feel, 0, 400));

        // Never with the handbrake pulled, never slow, and off when turned off.
        over.HandBrake = 255;
        Assert.True(Run(new LiveXbox(), over, feel, 0, 400).IsOff);
        var slow = Driving(speed: 7f);
        slow.TireSlipAngle = under.TireSlipAngle;
        Assert.True(Run(new LiveXbox(), slow, feel, 0, 400).IsOff);
        feel.understeer!.on = false;
        Assert.True(Run(new LiveXbox(), under, feel, 0, 400).IsOff);
    }

    [Fact]
    public void UndersteerAndOversteerFollowTheirOwnSensitivityNotTheSlipBox()
    {
        var p = Driving();
        p.TireSlipAngle = new WheelSet(0.7f, 0.7f, 0.3f, 0.3f);
        // At 30 the warning starts at 0.77: nothing yet. At 50 (0.58, about 85% of the grip): pulses.
        var feel = new XboxFeel();
        Assert.True(Run(new LiveXbox(), p, feel, 0, 400).IsOff);
        feel.understeer!.sens = 0.5f;
        var x = new LiveXbox();
        // From the third reading: one or two are not a mean yet.
        Assert.True(x.Update(p, feel, 0).IsOff);
        x.Update(p, feel, 16);
        Assert.True(x.Update(p, feel, 32).RightMotor > 0f);
        Assert.Equal(SlipStage.Warn, x.Slip.Understeer);
        // At 0, only once it is lost.
        feel.understeer.sens = 0f;
        Assert.True(Run(new LiveXbox(), p, feel, 0, 400).IsOff);
        p.TireSlipAngle = new WheelSet(1.6f, 1.6f, 0.3f, 0.3f);
        var y = new LiveXbox();
        Assert.True(y.Update(p, feel, 0).IsOff);
        Assert.True(y.Update(p, feel, 16).IsOff);
        Assert.Equal(new XboxMotors(0f, 0.55f, 0f, 0f), y.Update(p, feel, 32));
        // Both axles sliding alike is neither.
        p.TireSlipAngle = new WheelSet(2f, 2f, 1.9f, 1.9f);
        feel.understeer.sens = 1f;
        feel.oversteer!.sens = 1f;
        Assert.True(Run(new LiveXbox(), p, feel, 0, 400).IsOff);
    }

    [Fact]
    public void SpinningOrLockingInAStraightLineIsNeitherUndersteerNorOversteer()
    {
        var feel = new XboxFeel();
        // A RWD car flat out, the rears spinning straight ahead: the right trigger (from the third reading, when it
        // is lost), never the grips.
        var spin = Driving(throttle: 255, speed: 15f);
        spin.TireSlipRatio = new WheelSet(0f, 0f, 2f, 2f);
        spin.TireCombinedSlip = new WheelSet(0.2f, 0.2f, 2f, 2f);
        var x = new LiveXbox();
        for (long t = 0; t < 1000; t += 16)
        {
            var m = x.Update(spin, feel, t);
            Assert.True((t < 32 || m.RightTrigger > 0f) && m.LeftMotor == 0f && m.RightMotor == 0f, m.ToString());
        }

        // Braking hard in a straight line, the wheels locked, or the fronts held by the ABS with the rears at the
        // edge of locking: the left trigger only (steady when locked, taps when held at the edge).
        foreach (var slip in new[] { new WheelSet(4f, 4f, 3f, 3f), new WheelSet(1.6f, 1.6f, 2f, 2f) })
        {
            var brake = Driving(brake: 255);
            brake.TireSlipRatio = new WheelSet(-slip.FrontLeft, -slip.FrontRight, -slip.RearLeft, -slip.RearRight);
            brake.TireCombinedSlip = slip;
            var y = new LiveXbox();
            var felt = 0;
            for (long t = 0; t < 1000; t += 16)
            {
                var m = y.Update(brake, feel, t);
                Assert.True(m.RightTrigger == 0f && m.LeftMotor == 0f && m.RightMotor == 0f, m.ToString());
                if (m.LeftTrigger > 0f) felt++;
            }
            Assert.True(felt > 15, felt.ToString());
        }

        // A slide that is mostly sideways still counts, even with the rears spinning (power oversteer)
        // or the fronts braked (understeer into a corner).
        var powerSlide = Driving(throttle: 255);
        powerSlide.TireSlipRatio = new WheelSet(0f, 0f, 1.5f, 1.5f);
        powerSlide.TireSlipAngle = new WheelSet(0.2f, 0.2f, 1.6f, 1.6f);
        powerSlide.TireCombinedSlip = new WheelSet(0.2f, 0.2f, 2.2f, 2.2f);
        Assert.True(Run(new LiveXbox(), powerSlide, feel, 0, 32).LeftMotor > 0f);
        var pushing = Driving(brake: 120);
        pushing.TireSlipRatio = new WheelSet(-0.5f, -0.5f, -0.3f, -0.3f);
        pushing.TireSlipAngle = new WheelSet(1.6f, 1.6f, 0.4f, 0.4f);
        pushing.TireCombinedSlip = new WheelSet(1.7f, 1.7f, 0.5f, 0.5f);
        Assert.True(Run(new LiveXbox(), pushing, feel, 0, 32).RightMotor > 0f);
    }

    [Fact]
    public void AGripsWarningTapIsLiftedToAQuarterAfterTheOverallStrengthNeverAboveItsOwnStrength()
    {
        // The owner's overall 90% with the understeer at 55%: the taps' body (35% of 0.55, times 0.9 = 0.17) was
        // under what the grips' motors show. It is lifted to 0.25 on the wire (0.24 in 2% steps), the kick stays
        // 0.41 × 0.9 = 0.37 (0.38) and "perdeu" stays 0.55 × 0.9 = 0.50; the test button plays the same.
        var feel = new XboxFeel { overall = 0.9f };
        Assert.InRange(LiveXbox.Sample(XboxEffect.Understeer, feel, 0f, 0).RightMotor, 0.36f, 0.39f);
        Assert.InRange(LiveXbox.Sample(XboxEffect.Understeer, feel, 0f, 100).RightMotor, 0.24f, 0.26f);
        Assert.Equal(0f, LiveXbox.Sample(XboxEffect.Understeer, feel, 0f, 200).RightMotor);
        Assert.Equal(0.5f, LiveXbox.Sample(XboxEffect.Understeer, feel, 0.75f, 1500).RightMotor, 2);
        // On the road the same: no pulse under 0.24, nothing added between them.
        var under = Driving();
        under.TireSlipAngle = new WheelSet(1f, 1f, 0.3f, 0.3f);
        var x = new LiveXbox();
        var low = 1f;
        var off = 0;
        for (long t = 0; t <= 1000; t += 10)
        {
            var m = x.Update(under, feel, t);
            if (m.RightMotor > 0f) low = Math.Min(low, m.RightMotor);
            else off++;
        }
        Assert.Equal(SlipStage.Warn, x.Slip.Understeer);
        Assert.InRange(low, 0.24f, 0.26f);
        Assert.True(off >= 40, off.ToString());
        // A strength under the floor: the taps are the strength itself (0.2 × 0.9 = 0.18), never above "perdeu".
        feel.understeer!.strength = 0.2f;
        Assert.Equal(0.18f, LiveXbox.Sample(XboxEffect.Understeer, feel, 0f, 0).RightMotor, 2);
        Assert.Equal(0.18f, LiveXbox.Sample(XboxEffect.Understeer, feel, 0f, 100).RightMotor, 2);
        Assert.Equal(0.18f, LiveXbox.Sample(XboxEffect.Understeer, feel, 0.75f, 1500).RightMotor, 2);
        // The floor lifts only the slip taps: a weak engine on the same grip stays weak.
        feel.understeer.on = false;
        feel.engine!.on = true;
        feel.engine.strength = 0.05f;
        Assert.InRange(new LiveXbox().Update(Driving(throttle: 255), feel, 0).RightMotor, 0.02f, 0.04f);
    }

    [Fact]
    public void AKerbShakesOnlyItsOwnSide()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(speed: 50f);
        p.SurfaceRumble = new WheelSet(0.6f, 0f, 0.6f, 0f);
        // At speed the knocks run together: the left grip stays on.
        var m = x.Update(p, feel, 0);
        Assert.Equal(0.7f, m.LeftMotor, 2);
        Assert.Equal(0f, m.RightMotor);
        p.SurfaceRumble = new WheelSet(0f, 0.1f, 0f, 0.1f);
        m = x.Update(p, feel, 16);
        Assert.Equal(0f, m.LeftMotor);
        Assert.InRange(m.RightMotor, 0.3f, 0.34f);
        // Slow, it knocks: off for part of each beat.
        p.Speed = 12f;
        var off = 0;
        for (long t = 0; t < 1000; t += 10)
            if (x.Update(p, feel, 32 + t).RightMotor == 0f) off++;
        Assert.InRange(off, 40, 60);
    }

    [Fact]
    public void OnARoughSurfaceThatGoesOnTheKerbsFadeAndComeBackAtTheNextKerb()
    {
        var feel = new XboxFeel();
        Assert.True(feel.kerbsFade);
        Assert.Equal(3000, feel.kerbsFadeAfterMs);
        var x = new LiveXbox();
        var dirt = Driving(speed: 50f);
        dirt.SurfaceRumble = new WheelSet(0.6f, 0.6f, 0.6f, 0.6f);
        // Three seconds whole, then down to nothing over two.
        for (long t = 0; t <= 3000; t += 10) Assert.Equal(0.7f, x.Update(dirt, feel, t).LeftMotor, 2);
        for (long t = 3010; t < 4000; t += 10) x.Update(dirt, feel, t);
        Assert.InRange(x.Update(dirt, feel, 4000).RightMotor, 0.33f, 0.37f);
        for (long t = 4010; t <= 5000; t += 10) x.Update(dirt, feel, t);
        Assert.True(x.Update(dirt, feel, 5010).IsOff);
        // A smooth patch of 400 ms is the same dirt; one of 500 ms is the end of it.
        var smooth = Driving(speed: 50f);
        for (long t = 5020; t < 5420; t += 10) x.Update(smooth, feel, t);
        Assert.True(x.Update(dirt, feel, 5420).IsOff);
        for (long t = 5430; t < 5930; t += 10) x.Update(smooth, feel, t);
        Assert.Equal(0.7f, x.Update(dirt, feel, 5930).LeftMotor, 2);

        // Turned off, the rumble stays; with a shorter delay it fades sooner. The test button is not faded.
        feel.kerbsFade = false;
        var y = new LiveXbox();
        for (long t = 0; t <= 8000; t += 10) Assert.Equal(0.7f, y.Update(dirt, feel, t).LeftMotor, 2);
        feel.kerbsFade = true;
        feel.kerbsFadeAfterMs = 1000;
        var z = new LiveXbox();
        Assert.True(Run(z, dirt, feel, 0, 3100).IsOff);
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 1f, 2400, side: -1).LeftMotor, 2);
    }

    [Fact]
    public void TheKerbsFollowTheSpeedUpToTheirFrequencyOrStayAtIt()
    {
        var kerbs = new XboxFeel().kerbs!;
        Assert.Equal(XboxFeel.Steady, kerbs.hz);
        Assert.Equal(4.8f, LiveXbox.KerbRateAt(kerbs, true, 12f), 3);
        Assert.Equal(XboxFeel.Steady, LiveXbox.KerbRateAt(kerbs, true, 50f));
        kerbs.hz = 3f;
        Assert.Equal(3f, LiveXbox.KerbRateAt(kerbs, true, 50f));
        kerbs.hz = 8f;
        Assert.Equal(8f, LiveXbox.KerbRateAt(kerbs, false, 1f));
        Assert.Equal(8f, LiveXbox.KerbRateAt(kerbs, false, 80f));

        // Fixed at a slow rhythm, a fast kerb knocks too.
        var feel = new XboxFeel { kerbsFollowSpeed = false };
        feel.kerbs!.hz = 5f;
        var x = new LiveXbox();
        var p = Driving(speed: 50f);
        p.SurfaceRumble = new WheelSet(0.6f, 0f, 0.6f, 0f);
        var off = 0;
        for (long t = 0; t < 1000; t += 10)
            if (x.Update(p, feel, t).LeftMotor == 0f) off++;
        Assert.InRange(off, 40, 60);
    }

    [Fact]
    public void AHitShakesBothGripsLeaningToItsSideAndFades()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        x.Update(Driving(), feel, 0);
        var hit = Driving();
        hit.AccelerationX = -60f;
        var m = x.Update(hit, feel, 16);
        Assert.True(m.LeftMotor > 0f && m.RightMotor > 0f);
        Assert.True(m.RightMotor > m.LeftMotor, m.ToString());
        var later = x.Update(hit, feel, 16 + LiveXbox.HitMs / 2);
        Assert.True(later.RightMotor < m.RightMotor);
        Assert.True(x.Update(hit, feel, 16 + LiveXbox.HitMs).IsOff);
    }

    [Fact]
    public void AHitCanBuzzAtARhythmInsideItsFade()
    {
        var feel = new XboxFeel();
        feel.impacts!.hz = 5f;
        var x = new LiveXbox();
        x.Update(Driving(), feel, 0);
        var hit = Driving();
        hit.AccelerationX = -60f;
        Assert.True(x.Update(hit, feel, 16).RightMotor > 0f);
        Assert.True(x.Update(hit, feel, 16 + 50).RightMotor > 0f);
        // 120 ms in at 5 a second: the off half.
        Assert.Equal(0f, x.Update(hit, feel, 16 + 120).RightMotor);
    }

    [Fact]
    public void TheEngineAndTheBrakeRumbleCanPulseToo()
    {
        var feel = new XboxFeel();
        feel.engine!.on = true;
        feel.engine.hz = 4f;
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        Assert.True(x.Update(p, feel, 0).RightMotor > 0f);
        Assert.Equal(0f, x.Update(p, feel, 150).RightMotor);
        Assert.True(x.Update(p, feel, 260).RightMotor > 0f);

        feel.brakeWeight!.on = true;
        feel.brakeWeight.hz = 4f;
        var b = Driving(brake: 255);
        Assert.True(x.Update(b, feel, 1000).LeftTrigger > 0f);
        Assert.Equal(0f, x.Update(b, feel, 1150).LeftTrigger);
    }

    [Fact]
    public void TheOverallStrengthScalesEverythingInSmallSteps()
    {
        var feel = new XboxFeel { overall = 0.5f };
        feel.engine!.on = true;
        feel.engine.strength = 0.5f;
        var m = new LiveXbox().Update(Driving(throttle: 255), feel, 0);
        // 0.5 × (0.3 + 0.7) × 5000 / 8000 = 0.3125, halved: 0.16 in 2% steps.
        Assert.Equal(0.16f, m.RightMotor, 3);
        Assert.Equal(m, new XboxMotors(0f, 0.161f, 0f, 0f));
        Assert.True(LiveXbox.Beat(4f, 0) && !LiveXbox.Beat(4f, 130) && LiveXbox.Beat(4f, 250));
        Assert.True(LiveXbox.Beat(XboxFeel.Steady, 37) && !LiveXbox.Beat(0f, 0));
    }

    [Fact]
    public void EveryEffectCanBeTriedAwayFromTheRoad()
    {
        var feel = new XboxFeel();
        // The slip effects: 1.2 s of warning taps, then 0.8 s of "perdeu", steady.
        Assert.Equal(Trigger(0.35f), LiveXbox.Sample(XboxEffect.BrakeLock, feel, 0f, 0).LeftTrigger);
        Assert.Equal(0f, LiveXbox.Sample(XboxEffect.BrakeLock, feel, 0.1f, 150).LeftTrigger);
        Assert.Equal(1f, LiveXbox.Sample(XboxEffect.BrakeLock, feel, 0.75f, 1500).LeftTrigger);
        Assert.Equal(Trigger(0.8f), LiveXbox.Sample(XboxEffect.Wheelspin, feel, 0.75f, 1500).RightTrigger);
        Assert.Equal(new XboxMotors(0f, 0.55f, 0f, 0f), LiveXbox.Sample(XboxEffect.Understeer, feel, 0.75f, 1500));
        Assert.Equal(new XboxMotors(0.7f, 0f, 0f, 0f), LiveXbox.Sample(XboxEffect.Oversteer, feel, 0.75f, 1500));
        Assert.Equal(2000, LiveXbox.SampleMs(XboxEffect.BrakeLock, feel));
        Assert.Equal(2000, LiveXbox.SampleMs(XboxEffect.Oversteer));
        // The warning's taps never fill their gaps; at sensitivity 0 the test is "perdeu" alone.
        var gaps = 0;
        for (long t = 0; t < 1200; t += 5)
        {
            var left = LiveXbox.Sample(XboxEffect.Oversteer, feel, t / 2000f, t).LeftMotor;
            // The kick is 0.75 of the strength up to KickTop: 0.45 for the oversteer's 0.7.
            Assert.InRange(left, 0f, Math.Min(SlipPulse.KickTop, SlipPulse.KickShare * 0.7f));
            if (left == 0f) gaps++;
        }
        Assert.True(gaps > 80, gaps.ToString());
        feel.oversteer!.sens = 0f;
        Assert.Equal(800, LiveXbox.SampleMs(XboxEffect.Oversteer, feel));
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Oversteer, feel, 0f, 0).LeftMotor);
        Assert.True(LiveXbox.Sample(XboxEffect.Oversteer, feel, 1f, 800).IsOff);
        // The cue: three bumps on the grips by default.
        Assert.Equal(new XboxMotors(0.8f, 0.8f, 0f, 0f), LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 0));
        Assert.True(LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 400).IsOff);
        Assert.Equal(0.8f, LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 1250).LeftMotor);
        Assert.Equal(1400, LiveXbox.SampleMs(XboxEffect.ShiftCue));
        feel.cuePlace = nameof(CuePlace.Trigger);
        Assert.Equal(new XboxMotors(0f, 0f, 0f, Trigger(0.8f)), LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 0));
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: -1).LeftMotor, 2);
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: 1).RightMotor, 2);
        Assert.Equal(0.9f, LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, 0).LeftMotor, 2);
        Assert.True(LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, LiveXbox.HitMs).IsOff);
        Assert.Equal(2500, LiveXbox.SampleMs(XboxEffect.Kerbs, feel));
    }

    [Fact]
    public void CleanKeepsEveryNewSettingInRange()
    {
        var f = Read("{\"brakeLock\":{\"on\":true,\"strength\":0.6,\"hz\":5,\"hzTop\":15,\"slipStart\":0.25,\"slipFull\":6.2,\"pedal\":0.03,\"slipStartRear\":0.25,\"strengthStart\":0.9},"
            + "\"wheelspin\":{\"on\":true,\"strength\":0.8,\"hz\":6,\"hzTop\":15,\"slipStart\":3.3,\"slipFull\":3.4,\"pedal\":0.15,\"slipStartRear\":0.25,\"strengthStart\":-1},"
            + "\"kerbs\":{\"on\":true,\"strength\":0.7,\"hz\":40,\"hzTop\":9,\"strengthStart\":0.5,\"slipStart\":2},"
            + "\"impacts\":{\"on\":true,\"strength\":0.9,\"hz\":0.5},"
            + "\"shiftCue\":{\"on\":true,\"strength\":0.8,\"hz\":1},"
            + "\"understeer\":{\"on\":false,\"strength\":0.5,\"hz\":20,\"hzTop\":3,\"strengthStart\":0.2},"
            + "\"oversteer\":{\"on\":true,\"strength\":2,\"hz\":-4}}");
        // The start intensity stays at or below the top; unset, it is a share of the top.
        Assert.Equal(0.6f, f.brakeLock!.strengthStart);
        Assert.Equal(0.35f, f.wheelspin!.strengthStart, 3);
        // An effect that does not grow keeps no start or top; every rhythm is in its range.
        Assert.Equal(0f, f.kerbs!.strengthStart);
        Assert.Equal(0f, f.kerbs.hzTop);
        Assert.Equal(0f, f.kerbs.slipStart);
        Assert.Equal(XboxFeel.Steady, f.kerbs.hz);
        Assert.Equal(1f, f.impacts!.hz);
        Assert.Equal(2f, f.shiftCue!.hz);
        Assert.False(f.understeer!.on);
        Assert.Equal(XboxFeel.Steady, f.understeer.hz);
        Assert.Equal(XboxFeel.Steady, f.understeer.hzTop);
        Assert.Equal(0.2f, f.understeer.strengthStart);
        Assert.Equal(1f, f.oversteer!.strength);
        Assert.Equal(XboxFeel.Default(XboxEffect.Oversteer).hz, f.oversteer.hz);
        Assert.Equal(XboxFeel.Default(XboxEffect.Oversteer).hzTop, f.oversteer.hzTop);
        Assert.Equal(0.45f, f.oversteer.strengthStart, 3);
        foreach (XboxEffect e in System.Enum.GetValues(typeof(XboxEffect)))
        {
            var s = f[e];
            var (min, max) = XboxFeel.RateRange(e);
            Assert.InRange(s.hz, min, max);
            Assert.InRange(s.strength, 0f, 1f);
            Assert.InRange(s.strengthStart, 0f, s.strength);
            if (XboxFeel.Grows(e)) Assert.InRange(s.hzTop, s.hz, max);
        }
    }

    [Fact]
    public void ASettingsFileFromBeforeLoadsWithTheNewDefaults()
    {
        // As the app wrote the Xbox settings until 2026-12-12.
        var old = Read("{\"live\":true,\"overall\":0.9,"
            + "\"brakeLock\":{\"on\":true,\"strength\":1,\"hz\":5,\"hzTop\":15,\"slipStart\":0.25,\"slipFull\":6.2,\"pedal\":0.03,\"slipStartRear\":0.25},"
            + "\"brakeWeight\":{\"on\":false,\"strength\":0.25,\"hz\":0,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
            + "\"wheelspin\":{\"on\":true,\"strength\":0.8,\"hz\":6,\"hzTop\":15,\"slipStart\":3.3,\"slipFull\":3.4,\"pedal\":0.15,\"slipStartRear\":0.25},"
            + "\"shiftCue\":{\"on\":true,\"strength\":0.8,\"hz\":10,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
            + "\"kerbs\":{\"on\":true,\"strength\":0.7,\"hz\":0,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
            + "\"impacts\":{\"on\":true,\"strength\":0.9,\"hz\":0,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
            + "\"engine\":{\"on\":false,\"strength\":0.2,\"hz\":0,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
            + "\"foldTriggers\":false}");
        Assert.True(old.live);
        Assert.Equal(0.9f, old.overall);
        Assert.False(old.foldTriggers);
        Assert.Equal(CuePlace.Body, old.Cue);
        Assert.Equal(XboxFeel.Steady, old.shiftCue!.hz);
        Assert.True(old.kerbsFollowSpeed);
        Assert.True(old.kerbsFade);
        Assert.Equal(XboxFeel.KerbFadeDefaultMs, old.kerbsFadeAfterMs);
        Assert.Equal(0.45f, old.brakeLock!.strengthStart, 3);
        Assert.Equal(0.35f, old.wheelspin!.strengthStart, 3);
        foreach (var e in new[] { XboxEffect.BrakeWeight, XboxEffect.Kerbs, XboxEffect.Impacts, XboxEffect.Engine })
            Assert.Equal(XboxFeel.Steady, old[e].hz);
        Assert.True(old.understeer!.on && old.oversteer!.on);
        Assert.Equal(XboxFeel.Default(XboxEffect.Understeer).strength, old.understeer.strength);
        // The two stages: the default sensitivity, and the brake's gate at half the pedal.
        Assert.Equal(SlipScale.DefaultSens, old.brakeLock.sens);
        Assert.Equal(XboxFeel.BrakePedal, old.brakeLock.pedal);
        Assert.Equal(0.15f, old.wheelspin.pedal);

        // Written and read back, nothing changes.
        var again = Read(Write(old));
        Assert.Equal(Write(old), Write(again));
        Assert.Contains("\"strengthStart\"", Write(old));
    }

    /// <summary>The Xbox part of the settings as beta 5 wrote them with its defaults.</summary>
    private const string Beta5 = "{\"live\":false,\"overall\":1,"
        + "\"brakeLock\":{\"on\":true,\"strength\":1,\"hz\":5,\"hzTop\":15,\"slipStart\":0.25,\"slipFull\":6.2,\"pedal\":0.03,\"slipStartRear\":0.25,\"strengthStart\":0.45},"
        + "\"brakeWeight\":{\"on\":false,\"strength\":0.25,\"hz\":15,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
        + "\"wheelspin\":{\"on\":true,\"strength\":0.8,\"hz\":6,\"hzTop\":15,\"slipStart\":3.3,\"slipFull\":3.4,\"pedal\":0.15,\"slipStartRear\":0.25,\"strengthStart\":0.35},"
        + "\"shiftCue\":{\"on\":true,\"strength\":0.8,\"hz\":15,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
        + "\"kerbs\":{\"on\":true,\"strength\":0.7,\"hz\":15,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
        + "\"impacts\":{\"on\":true,\"strength\":0.9,\"hz\":15,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
        + "\"engine\":{\"on\":false,\"strength\":0.2,\"hz\":15,\"hzTop\":0,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0},"
        + "\"foldTriggers\":true,\"cuePlace\":\"Body\",\"kerbsFollowSpeed\":true,"
        + "\"understeer\":{\"on\":true,\"strength\":0.55,\"hz\":9,\"hzTop\":13,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0,\"strengthStart\":0.25},"
        + "\"oversteer\":{\"on\":true,\"strength\":0.7,\"hz\":4,\"hzTop\":7,\"slipStart\":0,\"slipFull\":0,\"pedal\":0,\"slipStartRear\":0,\"strengthStart\":0.35}}";

    [Fact]
    public void ABeta5FileGetsTheSensitivityOnceAndKeepsItsOldNumbers()
    {
        var f = Read(Beta5);
        foreach (var e in new[] { XboxEffect.BrakeLock, XboxEffect.Wheelspin, XboxEffect.Understeer, XboxEffect.Oversteer })
            Assert.Equal(SlipScale.DefaultSens, f[e].sens);
        foreach (var e in new[] { XboxEffect.BrakeWeight, XboxEffect.ShiftCue, XboxEffect.Kerbs, XboxEffect.Impacts, XboxEffect.Engine })
            Assert.Null(f[e].sens);
        Assert.Equal(XboxFeel.BrakePedal, f.brakeLock!.pedal);
        Assert.Equal(0.15f, f.wheelspin!.pedal);
        // Kept for beta 5, even if no longer read.
        Assert.Equal(0.25f, f.brakeLock.slipStart);
        Assert.Equal(0.25f, f.brakeLock.slipStartRear);
        Assert.Equal(6.2f, f.brakeLock.slipFull);
        Assert.Equal(5f, f.brakeLock.hz);
        Assert.Equal(XboxFeel.Steady, f.brakeLock.hzTop);
        Assert.Equal(0.45f, f.brakeLock.strengthStart);
        Assert.Equal(3.3f, f.wheelspin.slipStart);
        Assert.Equal(9f, f.understeer!.hz);
        Assert.Equal(13f, f.understeer.hzTop);
        Assert.True(f.kerbsFade);
        Assert.Equal(3000, f.kerbsFadeAfterMs);
        // The same as a fresh feel, and the same again after another clean or a trip through the file.
        Assert.Equal(Write(new XboxFeel()), Write(f));
        var text = Write(f);
        Assert.Equal(text, Write(f.Clean()));
        Assert.Equal(text, Write(Read(text)));
        Assert.Equal(4, text.Split("\"sens\":").Length - 1);
    }

    [Fact]
    public void TheOwnersFileGetsTheSensitivityAndTheBrakeGateAtHalfOnce()
    {
        // His Xbox brake as it was on 2026-12-17: an early start, a quick top and no pedal gate.
        var f = Read("{\"overall\":0.1,\"brakeLock\":{\"on\":true,\"strength\":1,\"strengthStart\":0.1,\"hz\":2,\"hzTop\":15,"
            + "\"slipStart\":0.05,\"slipStartRear\":0.05,\"slipFull\":0.25,\"pedal\":0},"
            + "\"wheelspin\":{\"on\":true,\"strength\":1,\"strengthStart\":0.45,\"hz\":6,\"hzTop\":15,\"slipStart\":3.3,\"slipStartRear\":0.25,\"slipFull\":3.4,\"pedal\":0.15}}");
        var brake = f.brakeLock!;
        Assert.Equal(0.3f, brake.sens);
        Assert.Equal(0.5f, brake.pedal);
        Assert.Equal(1f, brake.strength);
        Assert.Equal(0.1f, brake.strengthStart);
        Assert.Equal(2f, brake.hz);
        Assert.Equal(15f, brake.hzTop);
        Assert.Equal(0.05f, brake.slipStart);
        Assert.Equal(0.05f, brake.slipStartRear);
        Assert.Equal(0.25f, brake.slipFull);
        Assert.Equal(0.3f, f.wheelspin!.sens);
        Assert.Equal(0.15f, f.wheelspin.pedal);
        Assert.Equal(0.1f, f.overall);
        var text = Write(f);
        Assert.Equal(text, Write(Read(text)));

        // Once moved, his choices stay: a gate of 0 now means it, and any gate up to the whole pedal.
        brake.pedal = 0f;
        brake.sens = 0f;
        var back = Read(Write(f));
        Assert.Equal(0f, back.brakeLock!.pedal);
        Assert.Equal(0f, back.brakeLock.sens);
        Assert.Equal(1f, Read("{\"brakeLock\":{\"on\":true,\"strength\":1,\"pedal\":1.5,\"sens\":0.3}}").brakeLock!.pedal);
        Assert.Equal(0.8f, Read("{\"brakeLock\":{\"on\":true,\"strength\":1,\"pedal\":0.8}}").brakeLock!.pedal);
        Assert.Equal(1f, Read("{\"brakeLock\":{\"on\":true,\"strength\":1,\"sens\":7}}").brakeLock!.sens);
        // A file without the slip effects gets their defaults; one with a fade delay out of range gets it pulled in.
        var bare = Read("{\"kerbsFade\":false,\"kerbsFadeAfterMs\":20000}");
        Assert.Equal(XboxFeel.BrakePedal, bare.brakeLock!.pedal);
        Assert.Equal(SlipScale.DefaultSens, bare.oversteer!.sens);
        Assert.False(bare.kerbsFade);
        Assert.Equal(XboxFeel.KerbFadeMaxMs, bare.kerbsFadeAfterMs);
        Assert.Equal(XboxFeel.KerbFadeMinMs, Read("{\"kerbsFadeAfterMs\":200}").kerbsFadeAfterMs);
        Assert.Equal(XboxFeel.KerbFadeDefaultMs, Read("{\"kerbsFadeAfterMs\":0}").kerbsFadeAfterMs);
        // A hand-edited delay lands on the page's half-second steps, so what the page shows is what is used.
        Assert.Equal(1000, Read("{\"kerbsFadeAfterMs\":1234}").kerbsFadeAfterMs);
        Assert.Equal(3500, Read("{\"kerbsFadeAfterMs\":3400}").kerbsFadeAfterMs);
    }

    [Fact]
    public void TheDualSenseIgnoresTheStartIntensityAndTheSensitivity()
    {
        var pad = new PadFeel();
        Assert.DoesNotContain("strengthStart", Write(pad));
        Assert.Equal(0f, pad.brakeLock!.strengthStart);
        // A DualSense slip shake keeps one strength whatever the start intensity says.
        pad.wheelspin!.strengthStart = 0.1f;
        Assert.Equal(LiveTriggers.SlipShake(new PadFeel().wheelspin!, 0.5f), LiveTriggers.SlipShake(pad.wheelspin, 0.5f));
        // The Xbox's two stages are not the DualSense's: no sensitivity there, never written, and its gate stays.
        var read = (PadFeel)new DataContractJsonSerializer(typeof(PadFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(Write(new PadFeel()))))!;
        read.Clean();
        foreach (FeelEffect e in System.Enum.GetValues(typeof(FeelEffect))) Assert.Null(read[e].sens);
        Assert.DoesNotContain("\"sens\"", Write(read));
        Assert.Equal(0.03f, read.brakeLock!.pedal);
    }

    [Fact]
    public void FoldingMovesEachTriggerToTheGripOnItsSide()
    {
        var m = new XboxMotors(0.2f, 0.6f, 0.9f, 0.4f).FoldTriggers();
        Assert.Equal(new XboxMotors(0.9f, 0.6f, 0f, 0f), m);
        Assert.True(XboxMotors.Off.FoldTriggers().IsOff);
        Assert.Equal(new XboxMotors(0f, 1f, 0f, 0f), new XboxMotors(0f, 0f, 0f, 1f).FoldTriggers());
    }

    [Fact]
    public void TheTriggerFoldStartsOnAndOldFilesKeepItOn()
    {
        Assert.True(new XboxFeel().foldTriggers);
        // A file from before the option existed.
        Assert.True(Read("{\"live\":true,\"overall\":0.5}").foldTriggers);
        Assert.False(Read("{\"foldTriggers\":false}").foldTriggers);
        Assert.False(Read("{\"kerbsFollowSpeed\":false}").kerbsFollowSpeed);
    }

    [Fact]
    public void TheSlidesGoToTheGripThePlayerPicks()
    {
        // A file from before the choice, or with a name nobody knows, keeps the motor each always had.
        foreach (var old in new[] { new XboxFeel(), Read("{\"live\":true}"), Read("{\"understeerPlace\":\"Up\",\"oversteerPlace\":\"7\"}") })
        {
            Assert.Equal(GripPlace.Right, old.UndersteerOn);
            Assert.Equal(GripPlace.Left, old.OversteerOn);
        }

        var slide = Driving(throttle: 255);
        slide.TireSlipRatio = new WheelSet(0f, 0f, 1.5f, 1.5f);
        slide.TireSlipAngle = new WheelSet(0.2f, 0.2f, 1.6f, 1.6f);
        slide.TireCombinedSlip = new WheelSet(0.2f, 0.2f, 2.2f, 2.2f);
        foreach (var place in new[] { GripPlace.Left, GripPlace.Right, GripPlace.Both })
        {
            var feel = Read("{\"understeerPlace\":\"" + place + "\",\"oversteerPlace\":\"" + place + "\"}");
            feel.live = true;
            feel.wheelspin!.on = feel.impacts!.on = false;
            bool left = place != GripPlace.Right, right = place != GripPlace.Left;
            foreach (var effect in new[] { XboxEffect.Understeer, XboxEffect.Oversteer })
            {
                var where = feel.Where(effect);
                Assert.Equal((left, right), (where.LeftMotor > 0f, where.RightMotor > 0f));
                var m = LiveXbox.Sample(effect, feel, 0.75f, 1500);
                Assert.Equal((left, right), (m.LeftMotor > 0f, m.RightMotor > 0f));
                if (left && right) Assert.Equal(m.LeftMotor, m.RightMotor);
            }
            // On the road, the same.
            var road = Run(new LiveXbox(), slide, feel, 0, 400);
            Assert.Equal((left, right), (road.LeftMotor > 0f, road.RightMotor > 0f));
            Assert.Equal(place, FeelSnapshot.Copy(feel).Clean().OversteerOn);
        }

        // A preset keeps the choice: another grip is another feel.
        var one = new XboxFeel();
        var two = new XboxFeel { oversteerPlace = nameof(GripPlace.Both) };
        Assert.NotEqual(FeelSnapshot.Key(new PadFeel(), one), FeelSnapshot.Key(new PadFeel(), two));
        FeelSnapshot.Apply(FeelSnapshot.Take("x", new PadFeel(), two), new PadFeel(), one);
        Assert.Equal(GripPlace.Both, one.OversteerOn);
    }

    [Fact]
    public void WhereSaysTheMotorsEachEffectMoves()
    {
        var feel = new XboxFeel();
        Assert.Equal(new XboxMotors(0f, 0f, 1f, 0f), feel.Where(XboxEffect.BrakeLock));
        Assert.Equal(new XboxMotors(0f, 0f, 0f, 1f), feel.Where(XboxEffect.Wheelspin));
        Assert.Equal(new XboxMotors(1f, 1f, 0f, 0f), feel.Where(XboxEffect.ShiftCue));
        feel.cuePlace = nameof(CuePlace.Both);
        Assert.Equal(new XboxMotors(1f, 1f, 0f, 1f), feel.Where(XboxEffect.ShiftCue));
        // Every motor a test moves is one the page lights.
        foreach (XboxEffect effect in System.Enum.GetValues(typeof(XboxEffect)))
        {
            feel[effect].on = true;
            var where = feel.Where(effect);
            for (var side = -1; side <= 1; side += 2)
                for (var t = 0L; t < LiveXbox.SampleMs(effect, feel); t += 10)
                {
                    var m = LiveXbox.Sample(effect, feel, 0.5f, t, side);
                    Assert.True((m.LeftMotor == 0f || where.LeftMotor > 0f) && (m.RightMotor == 0f || where.RightMotor > 0f)
                        && (m.LeftTrigger == 0f || where.LeftTrigger > 0f) && (m.RightTrigger == 0f || where.RightTrigger > 0f), effect.ToString());
                }
        }
    }
}
