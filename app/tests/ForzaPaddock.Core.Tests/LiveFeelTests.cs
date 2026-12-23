using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class LiveFeelTests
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

    [Fact]
    public void DefaultsLeaveShiftsAndEngineOffAndLiveOff()
    {
        var f = new PadFeel();
        Assert.False(f.live);
        Assert.False(f.shifts!.on);
        Assert.False(f.engine!.on);
        Assert.True(f.kerbs!.on);
        Assert.True(f.brakeLock!.on);
        Assert.Equal(0.8f, f.body);
    }

    [Fact]
    public void AFileFromBeforeTheFrequenciesGetsTheDefaultsAndTheCue()
    {
        var json = "{\"live\":true,\"limiter\":{\"on\":true,\"strength\":1},\"kerbs\":{\"on\":true,\"strength\":0.3}}";
        var f = (PadFeel)new DataContractJsonSerializer(typeof(PadFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;
        f.Clean();
        Assert.Equal(0.3f, f.kerbs!.strength);
        Assert.Equal(80f, f.kerbs.hz);
        Assert.True(f.shiftCue!.on);
        Assert.Equal(CuePlace.Trigger, f.Cue);
        Assert.Equal(0f, f.brakeWeight!.hz);
    }

    [Fact]
    public void FrequenciesStayInTheirRange()
    {
        var f = new PadFeel();
        f.kerbs!.hz = 5000f;
        f.wheelspin!.hz = 500f;
        f.cuePlace = "nowhere";
        f.Clean();
        Assert.Equal(300f, f.kerbs.hz);
        Assert.Equal(150f, f.wheelspin.hz);
        Assert.Equal(nameof(CuePlace.Trigger), f.cuePlace);
    }

    [Fact]
    public void AnOlderFileComesBackComplete()
    {
        var json = "{\"live\":true}";
        var f = (PadFeel)new DataContractJsonSerializer(typeof(PadFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;
        f.Clean();
        Assert.True(f.live);
        Assert.Equal(0.8f, f.body);
        Assert.Equal(TriggerSamples.DefaultCurve, f.brakeCurve);
        Assert.NotNull(f.engine);
        Assert.False(f.shifts!.on);
    }

    [Fact]
    public void NoCarMeansFreeTriggers()
    {
        var t = new LiveTriggers();
        var (left, right) = t.Update(new Packet(), new PadFeel(), 0);
        Assert.Equal(TriggerEffect.Off, left);
        Assert.Equal(TriggerEffect.Off, right);
    }

    [Fact]
    public void BrakingWithGripGivesTheRamp()
    {
        var feel = new PadFeel();
        var (left, _) = new LiveTriggers().Update(Driving(brake: 200), feel, 0);
        Assert.Equal(TriggerSamples.BrakeCurve(feel.brakeWeight!.strength, feel.brakeCurve), left);
    }

    [Fact]
    public void TheBrakeCurveSettingShapesTheLiveBrake()
    {
        var feel = new PadFeel { brakeCurve = 1f };
        var (left, _) = new LiveTriggers().Update(Driving(brake: 200), feel, 0);
        Assert.Equal(TriggerSamples.BrakeCurve(feel.brakeWeight!.strength, 1f), left);
        Assert.NotEqual(TriggerSamples.BrakeCurve(feel.brakeWeight.strength, 0f), left);
    }

    [Fact]
    public void ALockingWheelShakesTheBrakeAtTheTopUntilTheGripIsBack()
    {
        var t = new LiveTriggers();
        var feel = new PadFeel();
        var locking = Driving(brake: 255);
        locking.TireCombinedSlip = new WheelSet(3.2f, 2f, 3.1f, 1f);
        var (left, _) = t.Update(locking, feel, 1000);
        Assert.Equal(TriggerKind.Vibration, left.Kind);
        Assert.Equal(87, left[9]);
        // Grip back: the ramp returns with the next packet, as Race Element's shake stops.
        var gripping = Driving(brake: 255);
        Assert.Equal(TriggerKind.Feedback, t.Update(gripping, feel, 1017).left.Kind);
    }

    [Fact]
    public void ARearSlideShakesTheThrottleAndTheFrontAloneNeedsMuchMore()
    {
        var p = Driving(throttle: 255);
        p.TireCombinedSlip = new WheelSet(0.1f, 0.1f, 2f, 2.2f);
        var (_, right) = new LiveTriggers().Update(p, new PadFeel(), 0);
        Assert.Equal(TriggerKind.Vibration, right.Kind);
        // Front plus rear 2.3 of 3.4: 6 + 90 × 0.68.
        Assert.Equal(67, right[9]);
        // As Race Element was set: the front starts the throttle shake only past 3.3.
        p.TireCombinedSlip = new WheelSet(2f, 2f, 0.1f, 0.1f);
        Assert.Equal(TriggerKind.Feedback, new LiveTriggers().Update(p, new PadFeel(), 0).right.Kind);
        p.TireCombinedSlip = new WheelSet(3.5f, 2f, 0.1f, 0.1f);
        Assert.Equal(TriggerKind.Vibration, new LiveTriggers().Update(p, new PadFeel(), 0).right.Kind);
    }

    [Fact]
    public void TheLimiterAloneNoLongerBuzzes()
    {
        var p = Driving(throttle: 255);
        p.CurrentEngineRpm = 7990;
        var (_, right) = new LiveTriggers().Update(p, new PadFeel(), 0);
        Assert.Equal(TriggerKind.Feedback, right.Kind);
    }

    [Fact]
    public void TheShiftCueBuzzesTheThrottleAtItsFrequency()
    {
        var feel = new PadFeel();
        feel.shiftCue!.hz = 90f;
        var t = new LiveTriggers();
        var (_, right) = t.Update(Driving(throttle: 255), feel, 0, shiftNow: true);
        Assert.Equal(TriggerKind.Vibration, right.Kind);
        Assert.Equal(90, right[9]);
        // Shifted: the cue holds a moment, then the weight comes back.
        Assert.Equal(TriggerKind.Feedback, t.Update(Driving(throttle: 255), feel, LiveTriggers.Hold + 10).right.Kind);
    }

    [Fact]
    public void TheShiftCueComesBeforeWheelspin()
    {
        var p = Driving(throttle: 255);
        p.TireCombinedSlip = new WheelSet(0.1f, 0.1f, 2f, 2.2f);
        var feel = new PadFeel();
        var (_, right) = new LiveTriggers().Update(p, feel, 0, shiftNow: true);
        Assert.Equal((int)feel.shiftCue!.hz, right[9]);
    }

    [Fact]
    public void AShiftCueOnTheBodyLeavesTheTriggerAndShakesBothSides()
    {
        var feel = new PadFeel { cuePlace = nameof(CuePlace.Body) };
        var (_, right) = new LiveTriggers().Update(Driving(throttle: 255), feel, 0, shiftNow: true);
        Assert.Equal(TriggerKind.Feedback, right.Kind);
        var h = new LiveHaptics();
        h.Update(Driving(throttle: 255), feel, 0, v => { }, shiftNow: true);
        var (l, r) = Energy(h);
        Assert.True(l > 1);
        Assert.True(r > 1);
    }

    [Fact]
    public void TheBrakeShakeStartsBeforeTheLimitAndClimbsWithBothAxles()
    {
        var feel = new PadFeel();
        int? Hz(float front, float rear)
        {
            var p = Driving(brake: 255);
            // The combined slip: braking and cornering together, so a slide in a corner counts too.
            p.TireCombinedSlip = new WheelSet(front, front * 0.5f, rear, rear * 0.5f);
            var left = new LiveTriggers().Update(p, feel, 0).left;
            return left.Kind == TriggerKind.Vibration ? left[9] : null;
        }
        Assert.Null(Hz(0.2f, 0.2f));
        Assert.Equal(7, Hz(0.3f, 0f));
        Assert.Equal(7, Hz(0f, 0.3f));
        Assert.Equal(24, Hz(1f, 0.55f));
        Assert.Equal(87, Hz(3.2f, 3.1f));
        Assert.Equal(87, Hz(5f, 5f));
    }

    [Fact]
    public void TheSlipShakeKeepsItsStrengthAndCoversTheWholeTravel()
    {
        var feel = new PadFeel();
        var shake = LiveTriggers.SlipShake(feel.wheelspin!, 0.5f);
        Assert.Equal(TriggerKind.Vibration, shake.Kind);
        Assert.Equal(TriggerEffect.Vibration(0, 7, 51), shake);
        feel.wheelspin!.strength = 0.01f;
        Assert.Equal(TriggerEffect.Vibration(0, 1, 51), LiveTriggers.SlipShake(feel.wheelspin, 0.5f));
    }

    [Fact]
    public void ALightThrottleBelowItsThresholdDoesNotShake()
    {
        var feel = new PadFeel();
        var p = Driving(throttle: 25);
        p.TireCombinedSlip = new WheelSet(0f, 0f, 2f, 2f);
        Assert.Equal(TriggerKind.Feedback, new LiveTriggers().Update(p, feel, 0).right.Kind);
        p.Accel = 60;
        Assert.Equal(TriggerKind.Vibration, new LiveTriggers().Update(p, feel, 0).right.Kind);
        // A brake slip without the pedal (engine braking) does not shake L2.
        var coasting = Driving();
        coasting.TireCombinedSlip = new WheelSet(2f, 2f, 0f, 0f);
        Assert.Equal(TriggerKind.Feedback, new LiveTriggers().Update(coasting, feel, 0).left.Kind);
    }

    [Fact]
    public void AFileFromBeforeTheSlipEffectsGetsTheNewNumbersButKeepsOnOrOff()
    {
        var json = "{\"live\":true,\"brakeLock\":{\"on\":false,\"strength\":0.7,\"hz\":25},\"wheelspin\":{\"on\":true,\"strength\":0.6,\"hz\":45},\"kerbs\":{\"on\":true,\"strength\":0.3,\"hz\":90}}";
        var f = (PadFeel)new DataContractJsonSerializer(typeof(PadFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;
        f.Clean();
        Assert.False(f.brakeLock!.on);
        Assert.Equal(1f, f.brakeLock.strength);
        Assert.Equal(3f, f.brakeLock.hz);
        Assert.Equal(87f, f.brakeLock.hzTop);
        Assert.Equal(0.25f, f.brakeLock.slipStart);
        Assert.Equal(0.25f, f.brakeLock.slipStartRear);
        Assert.Equal(6.2f, f.brakeLock.slipFull);
        Assert.Equal(0.03f, f.brakeLock.pedal);
        Assert.True(f.wheelspin!.on);
        Assert.Equal(96f, f.wheelspin.hzTop);
        Assert.Equal(3.3f, f.wheelspin.slipStart);
        Assert.Equal(3.4f, f.wheelspin.slipFull);
        Assert.Equal(0.15f, f.wheelspin.pedal);
        // The other effects keep their numbers and carry none of the slip ones.
        Assert.Equal(90f, f.kerbs!.hz);
        Assert.Equal(0f, f.kerbs.hzTop);
        Assert.Equal(0f, f.kerbs.slipStart);
        Assert.Equal(0f, f.kerbs.slipStartRear);
    }

    [Fact]
    public void AFileFromTheFirstSlipVersionGetsTheAxleNumbers()
    {
        // Saved by the build before the Race Element recording: a peak at the limit, no rear start.
        var json = "{\"brakeLock\":{\"on\":true,\"strength\":0.9,\"hz\":3,\"hzTop\":87,\"slipStart\":0.25,\"slipFull\":1,\"pedal\":0.03}}";
        var f = (PadFeel)new DataContractJsonSerializer(typeof(PadFeel)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;
        f.Clean();
        Assert.True(f.brakeLock!.on);
        Assert.Equal(6.2f, f.brakeLock.slipFull);
        Assert.Equal(0.25f, f.brakeLock.slipStartRear);
        Assert.Equal(1f, f.brakeLock.strength);
    }

    [Fact]
    public void SlipNumbersStayInRange()
    {
        var f = new PadFeel();
        f.brakeLock!.slipFull = 20f;
        f.brakeLock.pedal = 0.9f;
        f.brakeLock.slipStartRear = 9f;
        f.wheelspin!.slipStart = 0f;
        f.wheelspin.slipFull = 0f;
        f.Clean();
        Assert.Equal(PadFeel.SlipFullMax, f.brakeLock.slipFull);
        Assert.Equal(0.5f, f.brakeLock.pedal);
        Assert.Equal(PadFeel.SlipMax, f.brakeLock.slipStartRear);
        Assert.Equal(PadFeel.SlipMin, f.wheelspin.slipStart);
        Assert.Equal(0.25f, f.wheelspin.slipFull);
    }

    [Fact]
    public void TheSlipTestSweepsFromTheStartToTheTop()
    {
        var feel = new PadFeel();
        Assert.Equal(3, LiveTriggers.Sample(FeelEffect.BrakeLock, feel, 0f).left![9]);
        Assert.Equal(87, LiveTriggers.Sample(FeelEffect.BrakeLock, feel, 1f).left![9]);
        Assert.Equal(6, LiveTriggers.Sample(FeelEffect.Wheelspin, feel, 0f).right![9]);
        Assert.True(PadFeel.FollowsSlip(FeelEffect.Wheelspin));
        Assert.False(PadFeel.FollowsSlip(FeelEffect.ShiftCue));
    }

    [Fact]
    public void EffectsTurnedOffLeaveTheTriggersFree()
    {
        var feel = new PadFeel();
        foreach (var e in new[] { FeelEffect.BrakeWeight, FeelEffect.BrakeLock, FeelEffect.ThrottleWeight, FeelEffect.Wheelspin, FeelEffect.ShiftCue })
            feel[e].on = false;
        var p = Driving(brake: 255, throttle: 255);
        p.TireCombinedSlip = new WheelSet(3f, 3f, 3f, 3f);
        var (left, right) = new LiveTriggers().Update(p, feel, 0, shiftNow: true);
        Assert.Equal(TriggerEffect.Off, left);
        Assert.Equal(TriggerEffect.Off, right);
    }

    private static (double left, double right) Energy(LiveHaptics h, int frames = 4800)
    {
        var l = new float[frames];
        var r = new float[frames];
        h.Rumble.Mix(l, r, frames, 48000);
        return (l.Sum(x => (double)x * x), r.Sum(x => (double)x * x));
    }

    [Fact]
    public void SmoothAsphaltIsSilent()
    {
        var h = new LiveHaptics();
        h.Update(Driving(), new PadFeel(), 0, v => Assert.Fail("nothing should play"));
        var (l, r) = Energy(h);
        Assert.Equal(0, l);
        Assert.Equal(0, r);
    }

    [Fact]
    public void AKerbOnTheLeftShakesOnlyTheLeft()
    {
        var h = new LiveHaptics();
        var p = Driving(speed: 50);
        p.SurfaceRumble = new WheelSet(0.6f, 0f, 0.6f, 0f);
        h.Update(p, new PadFeel(), 0, v => { });
        var (l, r) = Energy(h);
        Assert.True(l > 1);
        Assert.Equal(0, r);
    }

    [Fact]
    public void TheSmallestKerbValueIsStillFelt()
    {
        Assert.Equal(0f, LiveHaptics.KerbLevel(0f));
        Assert.InRange(LiveHaptics.KerbLevel(0.1f), 0.4f, 0.5f);
        Assert.Equal(1f, LiveHaptics.KerbLevel(0.6f));
    }

    [Fact]
    public void AHitPlaysOnceThenWaits()
    {
        var h = new LiveHaptics();
        var played = new List<HapticVoice>();
        var feel = new PadFeel();
        h.Update(Driving(), feel, 0, played.Add);
        var hit = Driving();
        hit.AccelerationZ = -60f;
        h.Update(hit, feel, 16, played.Add);
        Assert.Single(played);
        var again = Driving();
        again.AccelerationZ = 30f;
        h.Update(again, feel, 32, played.Add);
        Assert.Single(played);
    }

    [Fact]
    public void ALateHitIsNotComparedAcrossAGap()
    {
        var h = new LiveHaptics();
        var played = new List<HapticVoice>();
        h.Update(Driving(), new PadFeel(), 0, played.Add);
        var later = Driving();
        later.AccelerationZ = -60f;
        h.Update(later, new PadFeel(), 500, played.Add);
        Assert.Empty(played);
    }

    [Fact]
    public void GearChangesKnockOnlyWhenWanted()
    {
        var feel = new PadFeel();
        var played = new List<HapticVoice>();
        var h = new LiveHaptics();
        h.Update(Driving(), feel, 0, played.Add);
        var up = Driving();
        up.Gear = 4;
        h.Update(up, feel, 16, played.Add);
        Assert.Empty(played);

        feel.shifts!.on = true;
        var up2 = Driving();
        up2.Gear = 5;
        h.Update(up2, feel, 32, played.Add);
        Assert.Single(played);
    }

    [Fact]
    public void AnEndedRumbleLeavesTheMixer()
    {
        var mixer = new HapticMixer(48000);
        var h = new LiveHaptics();
        mixer.Play(h.Rumble);
        mixer.Render(new float[480 * 4], 480, 4);
        Assert.True(mixer.Playing);
        h.Rumble.End();
        mixer.Render(new float[480 * 4], 480, 4);
        Assert.False(mixer.Playing);
    }

    [Fact]
    public void PuddleAndSurfaceSurviveTheBytes()
    {
        var p = Driving();
        p.PuddleDepth = new WheelSet(0.1f, 0.2f, 0.3f, 0.4f);
        p.SurfaceRumble = new WheelSet(0.6f, 0f, 0.12f, 0f);
        var copy = Packet.Parse(p.ToBytes(), Packet.Length)!;
        Assert.Equal(0.4f, copy.PuddleDepth.RearRight);
        Assert.Equal(0.12f, copy.SurfaceRumble.RearLeft);
    }

    [Fact]
    public void AKerbTestPlaysOnItsSideAndEnds()
    {
        var feel = new PadFeel();
        var voice = LiveHaptics.Sample(FeelEffect.Kerbs, feel, side: 1)!;
        var mixer = new HapticMixer(48000);
        mixer.Play(voice);
        var l = new float[4800];
        var r = new float[4800];
        voice.Mix(l, r, 4800, 48000);
        Assert.Equal(0, l.Sum(x => (double)x * x));
        Assert.True(r.Sum(x => (double)x * x) > 1);
        // 1.2 s at 48 kHz: it ends by itself.
        for (var i = 0; i < 20 && mixer.Playing; i++) mixer.Render(new float[4800 * 4], 4800, 4);
        Assert.False(mixer.Playing);
    }

    [Fact]
    public void TriggerTestsTouchOnlyTheirTrigger()
    {
        var feel = new PadFeel();
        var (left, right) = LiveTriggers.Sample(FeelEffect.BrakeWeight, feel);
        Assert.Equal(TriggerSamples.BrakeCurve(feel.brakeWeight!.strength, feel.brakeCurve), left);
        Assert.Null(right);
        Assert.Equal((null, null), LiveTriggers.Sample(FeelEffect.Kerbs, feel));
        Assert.Null(LiveHaptics.Sample(FeelEffect.ShiftCue, feel));
        Assert.NotNull(LiveHaptics.Sample(FeelEffect.ShiftCue, new PadFeel { cuePlace = nameof(CuePlace.Both) }));
    }

    [Fact]
    public void ADeeperWaterCutoffKeepsItsStrength()
    {
        double Water(float hz)
        {
            var voice = new LiveRumble(1f);
            voice.Set(new RumbleTarget { Puddle = 1f, PuddleHz = hz });
            var l = new float[48000];
            var r = new float[48000];
            voice.Mix(l, r, 48000, 48000);
            return Math.Sqrt(l.Sum(x => (double)x * x) / l.Length);
        }
        var low = Water(40f);
        var high = Water(240f);
        Assert.InRange(low / high, 0.7, 1.4);
    }

    [Theory]
    [InlineData(FeelEffect.BrakeLock)]
    [InlineData(FeelEffect.Wheelspin)]
    public void WhenToWarnReadsTheShakeAsItComesSetWithoutChangingIt(FeelEffect effect)
    {
        var fresh = PadFeel.Default(effect);
        Assert.Equal(1f, PadWarn.SensOf(effect, fresh));
        var set = PadFeel.Default(effect);
        PadWarn.Set(effect, set, 1f);
        Assert.Equal((fresh.slipStart, fresh.slipStartRear, fresh.slipFull), (set.slipStart, set.slipStartRear, set.slipFull));
    }

    [Theory]
    [InlineData(FeelEffect.BrakeLock, 3f)]
    [InlineData(FeelEffect.Wheelspin, 1.5f)]
    public void WhenToWarnGoesFromLostToEarlyAndBack(FeelEffect effect, float lost)
    {
        Assert.Equal(lost, PadWarn.Line(effect, 0f));
        Assert.Equal(SlipBand.OnlyWhenLost, PadWarn.Band(effect, 0f));
        Assert.Equal(SlipBand.BeforeTheLimit, PadWarn.Band(effect, 1f));
        var before = float.MaxValue;
        for (var v = 0; v <= 100; v += 5)
        {
            var s = PadFeel.Default(effect);
            var front = s.slipStart;
            PadWarn.Set(effect, s, v / 100f);
            Assert.True(s.slipStartRear < before);
            before = s.slipStartRear;
            Assert.Equal(v, SlipScale.Rounded(PadWarn.SensOf(effect, s)));
            // Nothing the file would pull back into range.
            Assert.InRange(s.slipStartRear, PadFeel.SlipMin, PadFeel.SlipMax);
            Assert.Equal(effect == FeelEffect.BrakeLock ? s.slipStartRear : front, s.slipStart);
        }
    }

    [Fact]
    public void WhenToWarnHoldsAtTheEndsForNumbersSetByHand()
    {
        var s = PadFeel.Default(FeelEffect.BrakeLock);
        s.slipStart = 4f;
        s.slipStartRear = 0.05f;
        Assert.Equal(1f, PadWarn.SensOf(FeelEffect.BrakeLock, s));
        s.slipStartRear = 4f;
        Assert.Equal(0f, PadWarn.SensOf(FeelEffect.BrakeLock, s));
    }
}
