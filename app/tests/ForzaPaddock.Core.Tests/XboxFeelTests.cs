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

    [Fact]
    public void ALockThrobsTheLeftTriggerTheWholeTimeAndGrowsWithTheSlip()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(brake: 200);
        // Grip: the brake's rumble is off by default, so nothing.
        Assert.True(x.Update(p, feel, 0).IsOff);

        // Just past the start: a slow throb that starts on its strong half and never drops to nothing.
        p.TireCombinedSlip = new WheelSet(0.3f, 0.3f, 0.1f, 0.1f);
        var share = 0.4f / 6.2f;
        var level = LiveXbox.LevelAt(feel.brakeLock!, share);
        Assert.Equal(Trigger(level), x.Update(p, feel, 10).LeftTrigger);
        int strong = 0, weak = 0;
        for (long t = 20; t < 1020; t += 10)
        {
            var m = x.Update(p, feel, t);
            Assert.Equal(0f, m.RightTrigger);
            if (m.LeftTrigger == Trigger(level)) strong++;
            else if (m.LeftTrigger == Trigger(level * LiveXbox.PulseFloor)) weak++;
        }
        Assert.Equal(100, strong + weak);
        Assert.InRange(strong, 40, 60);
        // Near the start the level is near the start intensity, well under the top.
        Assert.InRange(level, 0.45f, 0.5f);

        // Locked hard: the top intensity, and the rhythm reaches the top, so the motor stays on. A lock
        // in a straight line is not understeer: the grips stay still.
        p.TireCombinedSlip = new WheelSet(4f, 4f, 3f, 3f);
        p.TireSlipRatio = new WheelSet(-4f, -4f, -3f, -3f);
        for (long t = 1020; t < 2000; t += 10) Assert.Equal(new XboxMotors(0f, 0f, 1f, 0f), x.Update(p, feel, t));
        p.TireSlipRatio = default;

        // The slip ends with the brake still down (the last slipping packet was at 1990): held a moment
        // so the motor spins up, then off.
        p.TireCombinedSlip = default;
        Assert.Equal(1f, x.Update(p, feel, 1990 + LiveXbox.SlipHold - 10).LeftTrigger);
        Assert.Equal(0f, x.Update(p, feel, 1990 + LiveXbox.SlipHold + 10).LeftTrigger);

        // Off the brake, no hold; with the brake's rumble on, it follows the pedal.
        p.TireCombinedSlip = new WheelSet(4f, 4f, 3f, 3f);
        x.Update(p, feel, 3000);
        Assert.Equal(0f, x.Update(Driving(), feel, 3016).LeftTrigger);
        feel.brakeWeight!.on = true;
        Assert.Equal(0f, x.Update(Driving(), feel, 3032).LeftTrigger);
        Assert.Equal(Trigger(0.2f), x.Update(Driving(brake: 204), feel, 3048).LeftTrigger);
    }

    [Fact]
    public void TheSlipEffectsGrowFromTheStartIntensityToTheTop()
    {
        var spin = new XboxFeel().wheelspin!;
        Assert.Equal(0.35f, LiveXbox.LevelAt(spin, 0f), 3);
        Assert.Equal(0.575f, LiveXbox.LevelAt(spin, 0.5f), 3);
        Assert.Equal(0.8f, LiveXbox.LevelAt(spin, 1f), 3);
        Assert.Equal(6f, LiveXbox.RateAt(spin, 0f));
        Assert.Equal(XboxFeel.Steady, LiveXbox.RateAt(spin, 1f));

        // On the road: a little spin is weaker than a big one, both on the right trigger.
        var feel = new XboxFeel();
        var little = Driving(throttle: 255);
        little.TireCombinedSlip = new WheelSet(0.1f, 0.1f, 0.3f, 0.3f);
        var big = Driving(throttle: 255);
        big.TireCombinedSlip = new WheelSet(0.5f, 0.5f, 2f, 2f);
        var low = new LiveXbox().Update(little, feel, 0).RightTrigger;
        var high = new LiveXbox().Update(big, feel, 0).RightTrigger;
        Assert.True(low > 0f && low < high && high < Trigger(0.8f), $"{low} {high}");
        // Spinning in a straight line is not oversteer: the grips stay still.
        Assert.Equal(new XboxMotors(0f, 0f, 0f, high), new LiveXbox().Update(big, feel, 0));

        // Turned off at the top, the effect is silent.
        feel.wheelspin!.strength = 0f;
        feel.Clean();
        Assert.Equal(0f, feel.wheelspin.strengthStart);
        Assert.Equal(0f, new LiveXbox().Update(big, feel, 0).RightTrigger);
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
    public void TheShiftCueIsABumpOnBothGripsByDefaultAndLeavesTheTriggerToTheSpin()
    {
        var feel = new XboxFeel();
        Assert.Equal(CuePlace.Body, feel.Cue);
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        p.TireCombinedSlip = new WheelSet(3.6f, 3.6f, 3.6f, 3.6f);
        var spin = Trigger(0.8f);
        Assert.Equal(spin, x.Update(p, feel, 0).RightTrigger);
        Assert.Equal(0f, x.Update(p, feel, 0).LeftMotor);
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
        // ...so an understeer meanwhile is felt as itself, not hidden under the cue.
        var slide = Driving(throttle: 255);
        slide.TireSlipAngle = new WheelSet(1.5f, 1.5f, 0.3f, 0.3f);
        Assert.Equal(new XboxMotors(0f, LiveXbox.LevelAt(feel.understeer!, 0.5f), 0f, 0f), x.Update(slide, feel, 2016, shiftNow: true));

        // A throttle or rpm that wavers at the point is the same point: no second bump.
        Assert.True(x.Update(p, feel, 2100).IsOff);
        Assert.True(x.Update(p, feel, 2016 + LiveXbox.CueReArm, shiftNow: true).IsOff);
        // Gone for longer, the point comes again: a new bump.
        Assert.Equal(0.8f, x.Update(p, feel, 2700, shiftNow: true).LeftMotor);
        Assert.True(x.Update(p, feel, 2700 + LiveXbox.CueHold + 50, shiftNow: true).IsOff);
        // The next gear's point, even with "shift now" never gone: a new bump.
        p.Gear = 4;
        Assert.Equal(0.8f, x.Update(p, feel, 2700 + LiveXbox.CueHold + 66, shiftNow: true).RightMotor);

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
        p.TireCombinedSlip = new WheelSet(3.6f, 3.6f, 3.6f, 3.6f);
        Assert.Equal(Trigger(0.5f), x.Update(p, feel, 0).RightTrigger);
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
    public void UndersteerThrobsTheRightGripAndOversteerTheLeft()
    {
        var feel = new XboxFeel();
        var under = Driving();
        under.TireSlipAngle = new WheelSet(1.5f, 1.5f, 0.3f, 0.3f);
        under.TireCombinedSlip = under.TireSlipAngle;
        // Half way from the slip box's limit (1.1) to its "well past" (1.9).
        Assert.Equal(Balance.Understeer, LiveXbox.BalanceOf(under, SlipSensitivity.Medium, out var past));
        Assert.Equal(0.5f, past, 3);
        var m = new LiveXbox().Update(under, feel, 0);
        Assert.Equal(new XboxMotors(0f, LiveXbox.LevelAt(feel.understeer!, 0.5f), 0f, 0f), m);
        Assert.Equal(0.4f, m.RightMotor, 3);

        var over = Driving();
        over.TireSlipAngle = new WheelSet(0.3f, 0.3f, 1.5f, 1.5f);
        over.TireCombinedSlip = over.TireSlipAngle;
        m = new LiveXbox().Update(over, feel, 0);
        Assert.Equal(new XboxMotors(LiveXbox.LevelAt(feel.oversteer!, 0.5f), 0f, 0f, 0f), m);

        // Oversteer is a slower throb than understeer, and it never drops to nothing between beats.
        Assert.True(LiveXbox.RateAt(feel.oversteer!, 0.5f) < LiveXbox.RateAt(feel.understeer!, 0.5f));
        var x = new LiveXbox();
        for (long t = 0; t < 1000; t += 10) Assert.True(x.Update(over, feel, t).LeftMotor > 0f);

        // Never with the handbrake pulled, never slow, and off when turned off.
        over.HandBrake = 255;
        Assert.True(new LiveXbox().Update(over, feel, 0).IsOff);
        Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(Driving(speed: 5f), SlipSensitivity.High, out _));
        feel.understeer!.on = false;
        Assert.True(new LiveXbox().Update(under, feel, 0).IsOff);
    }

    [Fact]
    public void UndersteerAndOversteerFollowTheSlipBoxSensitivity()
    {
        var p = Driving();
        p.TireSlipAngle = new WheelSet(1.12f, 1.12f, 0.3f, 0.3f);
        Assert.Equal(Balance.Understeer, LiveXbox.BalanceOf(p, SlipSensitivity.Medium, out _));
        Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(p, SlipSensitivity.Low, out _));
        p.TireSlipAngle = new WheelSet(1.08f, 1.08f, 0.3f, 0.3f);
        Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(p, SlipSensitivity.Medium, out _));
        Assert.Equal(Balance.Understeer, LiveXbox.BalanceOf(p, SlipSensitivity.High, out _));
        // Both axles sliding alike is neither.
        p.TireSlipAngle = new WheelSet(2f, 2f, 1.9f, 1.9f);
        Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(p, SlipSensitivity.High, out _));
        // The sensitivity reaches the motors through the update.
        p.TireSlipAngle = new WheelSet(1.08f, 1.08f, 0.3f, 0.3f);
        Assert.True(new LiveXbox().Update(p, new XboxFeel(), 0).IsOff);
        Assert.True(new LiveXbox().Update(p, new XboxFeel(), 0, sensitivity: SlipSensitivity.High).RightMotor > 0f);
    }

    [Fact]
    public void SpinningOrLockingInAStraightLineIsNeitherUndersteerNorOversteer()
    {
        var feel = new XboxFeel();
        // A RWD car flat out, the rears spinning straight ahead: the right trigger, never the grips.
        var spin = Driving(throttle: 255, speed: 15f);
        spin.TireSlipRatio = new WheelSet(0f, 0f, 2f, 2f);
        spin.TireCombinedSlip = new WheelSet(0.2f, 0.2f, 2f, 2f);
        Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(spin, SlipSensitivity.High, out _));
        var x = new LiveXbox();
        for (long t = 0; t < 1000; t += 16)
        {
            var m = x.Update(spin, feel, t);
            Assert.True(m.RightTrigger > 0f && m.LeftMotor == 0f && m.RightMotor == 0f, m.ToString());
        }

        // Braking hard in a straight line, the fronts locked or held by the ABS: the left trigger only.
        foreach (var slip in new[] { new WheelSet(4f, 4f, 3f, 3f), new WheelSet(1.6f, 1.6f, 0.9f, 0.9f) })
        {
            var brake = Driving(brake: 255);
            brake.TireSlipRatio = new WheelSet(-slip.FrontLeft, -slip.FrontRight, -slip.RearLeft, -slip.RearRight);
            brake.TireCombinedSlip = slip;
            Assert.Equal(Balance.Neutral, LiveXbox.BalanceOf(brake, SlipSensitivity.High, out _));
            var y = new LiveXbox();
            for (long t = 0; t < 1000; t += 16)
            {
                var m = y.Update(brake, feel, t);
                Assert.True(m.LeftTrigger > 0f && m.LeftMotor == 0f && m.RightMotor == 0f, m.ToString());
            }
        }

        // A slide that is mostly sideways still counts, even with the rears spinning (power oversteer)
        // or the fronts braked (understeer into a corner).
        var powerSlide = Driving(throttle: 255);
        powerSlide.TireSlipRatio = new WheelSet(0f, 0f, 1.5f, 1.5f);
        powerSlide.TireSlipAngle = new WheelSet(0.2f, 0.2f, 1.6f, 1.6f);
        powerSlide.TireCombinedSlip = new WheelSet(0.2f, 0.2f, 2.2f, 2.2f);
        Assert.Equal(Balance.Oversteer, LiveXbox.BalanceOf(powerSlide, SlipSensitivity.Medium, out _));
        Assert.True(new LiveXbox().Update(powerSlide, feel, 0).LeftMotor > 0f);
        var pushing = Driving(brake: 120);
        pushing.TireSlipRatio = new WheelSet(-0.5f, -0.5f, -0.3f, -0.3f);
        pushing.TireSlipAngle = new WheelSet(1.6f, 1.6f, 0.4f, 0.4f);
        pushing.TireCombinedSlip = new WheelSet(1.7f, 1.7f, 0.5f, 0.5f);
        Assert.Equal(Balance.Understeer, LiveXbox.BalanceOf(pushing, SlipSensitivity.Medium, out _));
        Assert.True(new LiveXbox().Update(pushing, feel, 0).RightMotor > 0f);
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
        Assert.Equal(1f, LiveXbox.Sample(XboxEffect.BrakeLock, feel, 1f, 0).LeftTrigger);
        Assert.Equal(Trigger(0.45f), LiveXbox.Sample(XboxEffect.BrakeLock, feel, 0f, 0).LeftTrigger);
        Assert.Equal(Trigger(0.8f), LiveXbox.Sample(XboxEffect.Wheelspin, feel, 1f, 0).RightTrigger);
        // The cue: three bumps on the grips by default.
        Assert.Equal(new XboxMotors(0.8f, 0.8f, 0f, 0f), LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 0));
        Assert.True(LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 400).IsOff);
        Assert.Equal(0.8f, LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 1250).LeftMotor);
        Assert.Equal(1400, LiveXbox.SampleMs(XboxEffect.ShiftCue));
        feel.cuePlace = nameof(CuePlace.Trigger);
        Assert.Equal(new XboxMotors(0f, 0f, 0f, Trigger(0.8f)), LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 0));
        Assert.Equal(new XboxMotors(0f, 0.55f, 0f, 0f), LiveXbox.Sample(XboxEffect.Understeer, feel, 1f, 0));
        Assert.Equal(new XboxMotors(0.7f, 0f, 0f, 0f), LiveXbox.Sample(XboxEffect.Oversteer, feel, 1f, 0));
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: -1).LeftMotor, 2);
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: 1).RightMotor, 2);
        Assert.Equal(0.9f, LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, 0).LeftMotor, 2);
        Assert.True(LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, LiveXbox.HitMs).IsOff);
        // A climbing test never drops to nothing between its beats.
        for (long t = 0; t < 2500; t += 15)
            Assert.True(LiveXbox.Sample(XboxEffect.Oversteer, feel, t / 2500f, t).LeftMotor > 0f);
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
        Assert.Equal(0.45f, old.brakeLock!.strengthStart, 3);
        Assert.Equal(0.35f, old.wheelspin!.strengthStart, 3);
        foreach (var e in new[] { XboxEffect.BrakeWeight, XboxEffect.Kerbs, XboxEffect.Impacts, XboxEffect.Engine })
            Assert.Equal(XboxFeel.Steady, old[e].hz);
        Assert.True(old.understeer!.on && old.oversteer!.on);
        Assert.Equal(XboxFeel.Default(XboxEffect.Understeer).strength, old.understeer.strength);

        // Written and read back, nothing changes.
        var again = Read(Write(old));
        Assert.Equal(Write(old), Write(again));
        Assert.Contains("\"strengthStart\"", Write(old));
    }

    [Fact]
    public void TheDualSenseIgnoresTheStartIntensity()
    {
        var pad = new PadFeel();
        Assert.DoesNotContain("strengthStart", Write(pad));
        Assert.Equal(0f, pad.brakeLock!.strengthStart);
        // A DualSense slip shake keeps one strength whatever the start intensity says.
        pad.wheelspin!.strengthStart = 0.1f;
        Assert.Equal(LiveTriggers.SlipShake(new PadFeel().wheelspin!, 0.5f), LiveTriggers.SlipShake(pad.wheelspin, 0.5f));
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
}
