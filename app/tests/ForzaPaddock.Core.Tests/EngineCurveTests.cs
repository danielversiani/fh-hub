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
        Assert.False(SpeedoMath.ShiftUp(r, 0.9f));
        Assert.False(r.ShiftDown);
        var lit = SpeedoMath.ShiftLightsOn(r, 0.9f, 0f, 10);
        Assert.InRange(lit, 1, 9);

        // Past the point: shift up, all lights.
        for (var i = 0; i < 5; i++) tracker.Update(Pull(6600f, 2, LowDown), now += 16);
        r = tracker.Reading;
        Assert.True(SpeedoMath.ShiftUp(r, 0.9f));
        Assert.True(SpeedoMath.PastShift(r, 0.9f));
        Assert.Equal(10, SpeedoMath.ShiftLightsOn(r, 0.9f, 0f, 10));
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
        var r = new SpeedoReading { MaxRpm = 8000f, Rpm = 7000f, Gear = 3, Throttle = 1f };
        Assert.Equal(7200f, SpeedoMath.ShiftTarget(r, 0.9f));
        Assert.False(SpeedoMath.ShiftUp(r, 0.9f));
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
        // Red zone at 90% of 8,000: the zone is 5,040 to 7,200; the first light halfway at 6,120.
        var r = new SpeedoReading { MaxRpm = 8000f, Gear = 3 };
        r.Rpm = 6000f;
        Assert.Equal(0, SpeedoMath.ShiftLightsOn(r, 0.9f, 0.5f, 10));
        r.Rpm = 6200f;
        Assert.Equal(1, SpeedoMath.ShiftLightsOn(r, 0.9f, 0.5f, 10));
        r.Rpm = 6660f;
        Assert.Equal(5, SpeedoMath.ShiftLightsOn(r, 0.9f, 0.5f, 10));
        r.Rpm = 7200f;
        Assert.Equal(10, SpeedoMath.ShiftLightsOn(r, 0.9f, 0.5f, 10));
    }
}
