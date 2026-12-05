using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The Xbox controller's four motors from the telemetry (ADR-0028).</summary>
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

    [Fact]
    public void DefaultsLeaveTheBrakeWeightAndTheEngineOffAndLiveOff()
    {
        var f = new XboxFeel();
        Assert.False(f.live);
        Assert.Equal(1f, f.Overall);
        Assert.False(f.brakeWeight!.on);
        Assert.False(f.engine!.on);
        Assert.True(f.brakeLock!.on && f.wheelspin!.on && f.shiftCue!.on && f.kerbs!.on && f.impacts!.on);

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
    public void ALockPulsesTheLeftTriggerFasterAsItSlipsMore()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(brake: 200);
        // Grip: the brake's weight is off by default, so nothing.
        Assert.True(x.Update(p, feel, 0).IsOff);

        // Just past the start: a slow pulse, on for half of each beat.
        p.TireCombinedSlip = new WheelSet(0.3f, 0.3f, 0.1f, 0.1f);
        var on = 0;
        for (long t = 0; t < 1000; t += 10)
            if (x.Update(p, feel, t).LeftTrigger > 0f) on++;
        Assert.InRange(on, 40, 60);
        Assert.Equal(0f, x.Update(p, feel, 0).RightTrigger);

        // Locked hard: the rhythm reaches the top and the motor stays on.
        p.TireCombinedSlip = new WheelSet(4f, 4f, 3f, 3f);
        for (long t = 0; t < 1000; t += 10) Assert.Equal(1f, x.Update(p, feel, t).LeftTrigger);

        // Off the brake, no pulse; with the weight on, it follows the pedal.
        feel.brakeWeight!.on = true;
        Assert.Equal(0f, x.Update(Driving(), feel, 0).LeftTrigger);
        Assert.Equal(0.2f, x.Update(Driving(brake: 204), feel, 0).LeftTrigger, 2);
    }

    [Fact]
    public void TheShiftCueTakesTheRightTriggerBeforeTheSpinAndIsHeld()
    {
        var feel = new XboxFeel();
        var x = new LiveXbox();
        var p = Driving(throttle: 255);
        p.TireCombinedSlip = new WheelSet(0.1f, 0.1f, 3.6f, 3.6f);
        // Spinning: the right trigger pulses with the spin's strength.
        Assert.Equal(0.8f, x.Update(p, feel, 0).RightTrigger, 2);
        // The shift point: the cue (on its own beat), for a moment after it ends too.
        Assert.Equal(0.8f, x.Update(p, feel, 1000, shiftNow: true).RightTrigger, 2);
        Assert.Equal(0f, x.Update(p, feel, 1060).RightTrigger);
        Assert.Equal(0.8f, x.Update(p, feel, 1100).RightTrigger, 2);
        Assert.Equal(0f, x.Update(p, feel, 1199).LeftTrigger);
        // After the hold, the spin again.
        Assert.Equal(0.8f, x.Update(p, feel, 1300).RightTrigger, 2);
        feel.wheelspin!.on = false;
        Assert.Equal(0f, x.Update(p, feel, 1400).RightTrigger);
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
        Assert.Equal(0.8f, LiveXbox.Sample(XboxEffect.Wheelspin, feel, 1f, 0).RightTrigger, 2);
        Assert.Equal(0.8f, LiveXbox.Sample(XboxEffect.ShiftCue, feel, 0f, 0).RightTrigger, 2);
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: -1).LeftMotor, 2);
        Assert.Equal(0.7f, LiveXbox.Sample(XboxEffect.Kerbs, feel, 0f, 0, side: 1).RightMotor, 2);
        Assert.Equal(0.9f, LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, 0).LeftMotor, 2);
        Assert.True(LiveXbox.Sample(XboxEffect.Impacts, feel, 0f, LiveXbox.HitMs).IsOff);
    }
}
