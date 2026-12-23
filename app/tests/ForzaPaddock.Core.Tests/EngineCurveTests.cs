using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class EngineCurveTests
{
    /// <summary>Engine rpm per wheel rad/s in gears 1 to 6.</summary>
    private static readonly float[] Ratios = { 110f, 78f, 58f, 45f, 37f, 31f };

    /// <summary>Lots of torque low down (650 N·m to 3,000 rpm, then falling): the power peaks near 5,560 rpm.</summary>
    private static float LowDown(float rpm) => rpm <= 3000f ? 650f : 650f - 0.08f * (rpm - 3000f);

    /// <summary>Torque that keeps rising: the power climbs to the limiter.</summary>
    private static float Peaky(float rpm) => 300f + 0.04f * (rpm - 2000f);

    /// <summary>Where the next gear pulls harder, worked out by hand: r(890 − 0.08r) = kr(890 − 0.08kr).</summary>
    private static float LowDownShift(int gear) => 11125f / (1f + Ratios[gear] / Ratios[gear - 1]);

    private static Packet Pull(float rpm, int gear, Func<float, float> torque, float throttle = 1f, float clutch = 0f, int pi = 800)
    {
        var wheel = rpm / Ratios[gear - 1];
        var t = torque(rpm) * throttle;
        return new Packet
        {
            IsRaceOn = true,
            CarOrdinal = 101,
            CarPerformanceIndex = pi,
            DrivetrainType = 1,
            NumCylinders = 6,
            EngineMaxRpm = 8000f,
            EngineIdleRpm = 900f,
            CurrentEngineRpm = rpm,
            Gear = gear,
            Accel = (int)Math.Round(throttle * 255f),
            Clutch = (int)Math.Round(clutch * 255f),
            Torque = t,
            Power = t * rpm * 2f * (float)Math.PI / 60f,
            Speed = wheel * 0.33f,
            WheelRotationSpeed = new WheelSet(wheel, wheel, wheel, wheel),
        };
    }

    /// <summary>Full throttle through gears 1 to 5, from 2,000 rpm to the limiter in each.</summary>
    private static long Drive(SpeedoTracker tracker, Func<float, float> torque, long now = 0, int pi = 800)
    {
        for (var gear = 1; gear <= 5; gear++)
            for (var rpm = 2000f; rpm <= 7950f; rpm += 15f)
            {
                now += 16;
                tracker.Update(Pull(rpm, gear, torque, pi: pi), now);
            }
        return now;
    }

    [Fact]
    public void TheShiftPointFollowsTheCurveNotAPercentage()
    {
        var low = new SpeedoTracker();
        Drive(low, LowDown);
        var curve = low.Engines.Current!;
        Assert.True(curve.Ready);
        Assert.InRange(curve.PeakPowerRpm, 5400f, 5700f);
        Assert.InRange(curve.PeakTorqueRpm, 2000f, 3100f);
        for (var gear = 1; gear <= 4; gear++)
            Assert.InRange(curve.ShiftPoint(gear), LowDownShift(gear) - 150f, LowDownShift(gear) + 150f);
        // Torque low down: the shift comes well before the limiter.
        Assert.True(curve.ShiftPoint(2) < 8000f * 0.85f, $"shift {curve.ShiftPoint(2)}");

        var peaky = new SpeedoTracker();
        Drive(peaky, Peaky);
        // Power climbing to the end: shift at the limiter.
        Assert.True(peaky.Engines.Current!.ShiftPoint(2) >= 7800f, $"shift {peaky.Engines.Current.ShiftPoint(2)}");
    }

    [Fact]
    public void TheCurveKeepsTheMostBoostAtFullThrottle()
    {
        var tracker = new SpeedoTracker();
        long now = 0;
        foreach (var (rpm, boost) in new[] { (3000f, 4f), (4500f, 13.5f), (6000f, 16.2f), (7000f, 15.8f) })
            for (var i = 0; i < 10; i++)
            {
                var p = Pull(rpm, 3, LowDown);
                p.Boost = boost;
                tracker.Update(p, now += 16);
            }
        var curve = tracker.Engines.Current!;
        Assert.Equal(16.2f, curve.MaxBoost, 3);
        // Part throttle is not the turbo's top.
        var part = Pull(6500f, 3, LowDown, throttle: 0.3f);
        part.Boost = 30f;
        tracker.Update(part, now += 16);
        Assert.Equal(16.2f, curve.MaxBoost, 3);
        Assert.Equal(16.2f, tracker.Reading.MaxBoost, 3);
        Assert.True(tracker.Reading.PeakPower >= curve.PeakPower - 1f);
    }

    [Fact]
    public void TheIdealZoneStartsWhereTheShiftLands()
    {
        var tracker = new SpeedoTracker();
        Drive(tracker, LowDown);
        var curve = tracker.Engines.Current!;
        Assert.Equal(curve.ShiftPoint(2) * Ratios[2] / Ratios[1], curve.ZoneStart(3), 1f);
        // The fifth gear is the last driven: its shift point is past the power peak, where power fell 4%.
        Assert.True(float.IsNaN(curve.Step(5)));
        Assert.True(curve.ShiftPoint(5) > curve.PeakPowerRpm);
    }

    [Fact]
    public void TheReadingCarriesTheShiftPointAndTheArrowsFollowIt()
    {
        var tracker = new SpeedoTracker();
        var now = Drive(tracker, LowDown);

        // Second gear at 5,000 rpm: inside the zone, no arrow yet.
        for (var i = 0; i < 40; i++) tracker.Update(Pull(5000f, 2, LowDown), now += 16);
        var r = tracker.Reading;
        Assert.InRange(r.ShiftRpm, LowDownShift(2) - 150f, LowDownShift(2) + 150f);
        Assert.False(SpeedoMath.ShiftUp(r));
        Assert.False(r.ShiftDown);
        var lit = SpeedoMath.ShiftLightsOn(r, 0f, 10);
        Assert.InRange(lit, 1, 9);

        // Past the point: shift up, all lights.
        for (var i = 0; i < 5; i++) tracker.Update(Pull(6600f, 2, LowDown), now += 16);
        r = tracker.Reading;
        Assert.True(SpeedoMath.ShiftUp(r));
        Assert.True(SpeedoMath.PastShift(r));
        Assert.Equal(10, SpeedoMath.ShiftLightsOn(r, 0f, 10));
        // With the old red zone (90% of 8,000 = 7,200) it would still wait.
        Assert.True(r.ShiftRpm < 7200f);
    }

    [Fact]
    public void TheDownArrowComesWhenTheGearBelowPullsClearlyHarder()
    {
        var tracker = new SpeedoTracker();
        var now = Drive(tracker, LowDown);

        // Fourth gear at 3,000 rpm, on the throttle: third would be at 3,870 rpm with 15% more power.
        for (var i = 0; i < 70; i++) tracker.Update(Pull(3000f, 4, LowDown), now += 16);
        Assert.True(tracker.Reading.ShiftDown);

        // At 5,500 rpm, third would pass its shift point: no arrow.
        for (var i = 0; i < 40; i++) tracker.Update(Pull(5500f, 4, LowDown), now += 16);
        Assert.False(tracker.Reading.ShiftDown);

        // Cruising at a tenth of throttle: no arrow either.
        for (var i = 0; i < 70; i++) tracker.Update(Pull(3000f, 4, LowDown, throttle: 0.1f), now += 16);
        Assert.False(tracker.Reading.ShiftDown);
    }

    [Fact]
    public void UntilTheCurveIsKnownTheRedZoneCounts()
    {
        var tracker = new SpeedoTracker();
        long now = 0;
        for (var rpm = 6000f; rpm <= 7000f; rpm += 15f) tracker.Update(Pull(rpm, 3, LowDown), now += 16);
        Assert.False(tracker.Engines.Current!.Ready);
        Assert.Equal(0f, tracker.Reading.ShiftRpm);
        Assert.Equal(0f, tracker.Reading.LimiterRpm);
        var r = new SpeedoReading { MaxRpm = 8000f, Rpm = 6500f, Gear = 3, Throttle = 1f };
        // Until the cut is known, the red zone starts at 83% of the max, and the shift with it.
        Assert.Equal(6640f, SpeedoMath.RedFrom(r), 1);
        Assert.Equal(0.83f, SpeedoMath.RedShare(r), 3);
        Assert.Equal(6640f, SpeedoMath.ShiftTarget(r), 1);
        Assert.False(SpeedoMath.ShiftUp(r));
        Assert.False(r.AtLimiter);
        r.Rpm = 7890f;
        Assert.True(r.AtLimiter);
    }

    /// <summary>The engine's own cut: full throttle gives no power past it (as the game does, under its max).</summary>
    private static Func<float, float> CutAt(float cut, Func<float, float> torque) => rpm => rpm < cut ? torque(rpm) : 0f;

    [Fact]
    public void EachEngineCutsAtItsOwnRpm()
    {
        // Two engines with the same max (8,000 for the game): one cuts at 7,400, the other at 7,800.
        var early = new SpeedoTracker();
        var now = Drive(early, CutAt(7400f, LowDown));
        var late = new SpeedoTracker();
        Drive(late, CutAt(7800f, LowDown));

        var curve = early.Engines.Current!;
        Assert.True(curve.Ready);
        Assert.Equal(EngineCurve.CutReady, curve.CutSamples);
        Assert.Equal(7400f, curve.Limiter);
        Assert.Equal(7800f, late.Engines.Current!.Limiter);
        // No shift point past the cut.
        for (var gear = 1; gear <= 4; gear++) Assert.True(curve.ShiftPoint(gear) < 7400f);

        // The reading carries the cut, for the limiter.
        early.Update(Pull(7000f, 3, CutAt(7400f, LowDown)), now += 16);
        var r = early.Reading;
        Assert.Equal(7400f, r.LimiterRpm);
        r.Rpm = 7300f;
        Assert.False(r.AtLimiter);
        r.Rpm = 7350f;
        Assert.True(r.AtLimiter);
    }

    [Fact]
    public void TheRedZoneStartsWhereThePowerFallsPastItsPeak()
    {
        // Same max (8,000 for the game), same cut (7,800): one engine with its torque low down (power
        // peaking near 5,560 rpm and falling 0.5% by about 5,950), one whose power climbs to the cut.
        var low = new SpeedoTracker();
        var now = Drive(low, CutAt(7800f, LowDown));
        var peaky = new SpeedoTracker();
        var then = Drive(peaky, CutAt(7800f, Peaky));

        var curve = low.Engines.Current!;
        Assert.InRange(curve.RedLine, 5850f, 6100f);
        Assert.True(curve.RedLine > curve.PeakPowerRpm + 200f);
        Assert.InRange(curve.PowerAt(curve.RedLine) / curve.PeakPower, 0.99f, 0.998f);
        Assert.InRange(peaky.Engines.Current!.RedLine, 7650f, 7800f);

        // The reading carries it, and every speedometer's red zone starts there.
        low.Update(Pull(5000f, 3, CutAt(7800f, LowDown)), now += 16);
        peaky.Update(Pull(5000f, 3, CutAt(7800f, Peaky)), then += 16);
        Assert.Equal(low.Engines.Current!.RedLine, low.Reading.RedRpm);
        Assert.Equal(low.Reading.RedRpm, SpeedoMath.RedFrom(low.Reading));
        Assert.Equal(peaky.Reading.RedRpm, SpeedoMath.RedFrom(peaky.Reading));
        Assert.InRange(SpeedoMath.RedShare(low.Reading), 0.73f, 0.76f);
        Assert.InRange(SpeedoMath.RedShare(peaky.Reading), 0.95f, 0.98f);
    }

    /// <summary>Power flat from 6,000 to 7,000 rpm, then falling (an engine with a long flat top).</summary>
    private static float FlatTop(float rpm) =>
        rpm <= 6000f ? 600f : rpm <= 7000f ? 600f * 6000f / rpm : 600f * 6000f / 7000f * (1f - (rpm - 7000f) / 4000f);

    [Fact]
    public void ALongFlatTopTakesTheRedZoneToItsEnd()
    {
        // The owner's video of 2026-12-07: on an engine whose power stays flat over 600 rpm, the game's red
        // zone starts where the flat top ends, not where it begins.
        var tracker = new SpeedoTracker();
        Drive(tracker, CutAt(7800f, FlatTop));
        var curve = tracker.Engines.Current!;
        Assert.InRange(curve.RedLine, 6950f, 7250f);
        Assert.True(curve.RedLine > curve.PeakPowerRpm);
    }

    [Fact]
    public void AnEngineThatCutsLowIsLearnedOnceTheCutIsSeen()
    {
        // Cutting at 6,900 of 8,000 (86%): under the 88% the curve used to need, so it waited forever.
        var tracker = new SpeedoTracker();
        Drive(tracker, CutAt(6900f, Peaky));
        var curve = tracker.Engines.Current!;
        Assert.True(curve.Ready);
        Assert.Equal(6900f, curve.Limiter);
        // The power climbs to the cut: shift there.
        Assert.InRange(curve.ShiftPoint(2), 6800f, 6900f);
    }

    [Fact]
    public void ACutIsNotGuessedFromACurveThatStopsShort()
    {
        // Full throttle only up to 6,000 rpm, never at the cut: nothing known, 83% of the max still counts.
        var tracker = new SpeedoTracker();
        long now = 0;
        for (var gear = 1; gear <= 5; gear++)
            for (var rpm = 2000f; rpm <= 6000f; rpm += 15f)
                tracker.Update(Pull(rpm, gear, LowDown), now += 16);
        Assert.False(tracker.Engines.Current!.Ready);
        Assert.Equal(0f, tracker.Engines.Current!.Limiter);
        Assert.Equal(0f, tracker.Engines.Current!.RedLine);
        Assert.Equal(6640f, SpeedoMath.RedFrom(tracker.Reading), 1);
    }

    [Fact]
    public void PartThrottleAndTheClutchAreNotTheCurve()
    {
        var tracker = new SpeedoTracker();
        long now = 0;
        for (var rpm = 2000f; rpm <= 7900f; rpm += 15f) tracker.Update(Pull(rpm, 2, LowDown, throttle: 0.5f), now += 16);
        var curve = tracker.Engines.Current!;
        Assert.All(curve.Samples, n => Assert.Equal(0, n));
        // The gear ratio still learns: it does not need the throttle.
        Assert.True(curve.KnowsGear(2));
        Assert.Equal(78f, curve.Ratios[1], 1f);

        var clutch = new SpeedoTracker();
        for (var rpm = 2000f; rpm <= 7900f; rpm += 15f) clutch.Update(Pull(rpm, 2, LowDown, clutch: 1f), now += 16);
        Assert.False(clutch.Engines.Current!.KnowsGear(2));
    }

    private sealed class MemoryEngines : IEngineStore
    {
        public List<EngineCurve> Saved = new();
        public int Writes;

        public IEnumerable<EngineCurve> Load() => Saved.Select(c => c.Copy()).ToList();

        public void Save(IEnumerable<EngineCurve> curves)
        {
            Saved = curves.Select(c => c.Copy()).ToList();
            Writes++;
        }
    }

    [Fact]
    public void CurvesAreKeptPerBuildAndSurviveAJsonRoundTrip()
    {
        var store = new MemoryEngines();
        var tracker = new SpeedoTracker(store);
        var now = Drive(tracker, LowDown);
        // Every 30 s of learning, the curves are written.
        Assert.True(store.Writes >= 1);
        Assert.Contains(store.Saved, c => c.PerformanceIndex == 800);
        // Another tune (another PI): a new curve.
        Drive(tracker, Peaky, now, pi: 812);
        tracker.Engines.Flush();
        Assert.Equal(2, store.Saved.Count);
        Assert.NotEqual(store.Saved[0].Key, store.Saved[1].Key);

        var low = store.Saved.Single(c => c.PerformanceIndex == 800);
        var back = Json.Read<EngineCurve>(Json.Write(low))!;
        Assert.True(back.Ready);
        Assert.Equal(low.ShiftPoint(2), back.ShiftPoint(2), 1f);

        // Back in the first build next time: its curve is ready at once.
        var next = new SpeedoTracker(store);
        next.Update(Pull(5000f, 2, LowDown), 10);
        Assert.True(next.Engines.Current!.Ready);
        Assert.True(next.Reading.ShiftRpm > 0f);

        next.Engines.Forget(low.Key);
        Assert.DoesNotContain(store.Saved, c => c.Key == low.Key);
    }

    [Fact]
    public void WithoutACurveTheLightsFillTheLastPartBeforeTheRedZone()
    {
        // Red zone at 83% of 8,000 until the cut is known: the zone is 4,648 to 6,640; the first light
        // halfway at 5,644.
        var r = new SpeedoReading { MaxRpm = 8000f, Gear = 3 };
        r.Rpm = 5600f;
        Assert.Equal(0, SpeedoMath.ShiftLightsOn(r, 0.5f, 10));
        r.Rpm = 5700f;
        Assert.Equal(1, SpeedoMath.ShiftLightsOn(r, 0.5f, 10));
        r.Rpm = 6142f;
        Assert.Equal(5, SpeedoMath.ShiftLightsOn(r, 0.5f, 10));
        r.Rpm = 6640f;
        Assert.Equal(10, SpeedoMath.ShiftLightsOn(r, 0.5f, 10));
    }

    // ---- One curve per tune (ADR-0042; the owner, 2026-12-20) ------------------------------------------------------------

    private static string Build(int pi = 800) => EngineCurve.KeyOf(Pull(3000f, 1, LowDown, pi: pi));

    [Fact]
    public void TwoTunesWithTheSamePiHaveACurveEach()
    {
        var tracker = new SpeedoTracker();
        tracker.Engines.SetTune(Build(), "aaaaaaaa");
        var now = Drive(tracker, LowDown);
        var low = tracker.Engines.Current!.PeakPowerRpm;
        tracker.Engines.SetTune(Build(), "bbbbbbbb");
        now = Drive(tracker, Peaky, now);
        var peaky = tracker.Engines.Current!;
        Assert.Equal("bbbbbbbb", peaky.Tune);
        Assert.Null(peaky.StandsInAt);
        Assert.True(peaky.PeakPowerRpm > low + 1500f, $"{peaky.PeakPowerRpm} {low}");
        // Back to the first: its own again, at once.
        tracker.Engines.SetTune(Build(), "aaaaaaaa");
        tracker.Update(Pull(3000f, 2, LowDown), now + 16);
        Assert.Equal(low, tracker.Engines.Current!.PeakPowerRpm);
    }

    [Fact]
    public void WhileATuneIsNewTheSameEnginesCurveStandsIn()
    {
        var tracker = new SpeedoTracker();
        tracker.Engines.SetTune(Build(), "aaaaaaaa");
        var now = Drive(tracker, LowDown);
        var known = tracker.Engines.Current!.PeakPowerRpm;
        tracker.Engines.SetTune(Build(780), "bbbbbbbb");
        for (var rpm = 3000f; rpm < 4000f; rpm += 10f) tracker.Update(Pull(rpm, 2, LowDown, pi: 780), now += 16);
        var standIn = tracker.Engines.Current!;
        Assert.InRange(standIn.StandsInAt!.Value, 0f, 0.99f);
        Assert.Equal(known, standIn.PeakPowerRpm);
        Assert.Equal(Build(780) + "#bbbbbbbb", standIn.Key);
        // The other tune's gears are not taken for this one's.
        Assert.False(standIn.KnowsGear(4));
        Drive(tracker, LowDown, now, pi: 780);
        Assert.Null(tracker.Engines.Current!.StandsInAt);
    }

    [Fact]
    public void AMixedCurveIsLearnedAgainWhenTheEngineGivesClearlyLess()
    {
        // Tunes the app could not tell apart: the kept curve has the stronger one's power.
        var tracker = new SpeedoTracker();
        var now = Drive(tracker, rpm => LowDown(rpm) * 1.25f);
        var strong = tracker.Engines.Current!.PeakPower;
        for (var i = 0; i < 80; i++) tracker.Update(new Packet(), now += 16);
        now = Drive(tracker, LowDown, now);
        Assert.InRange(tracker.Engines.Current!.PeakPower, strong / 1.25f * 0.97f, strong / 1.25f * 1.03f);
        // The same engine again after a menu: nothing starts over.
        for (var i = 0; i < 80; i++) tracker.Update(new Packet(), now += 16);
        var kept = tracker.Engines.Current;
        Drive(tracker, LowDown, now);
        Assert.Same(kept, tracker.Engines.Current);
    }
}
