using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class SlipTests
{
    private static Packet Driving(int drivetrain = 1) => new()
    {
        IsRaceOn = true,
        CarOrdinal = 1,
        DrivetrainType = drivetrain,
        Speed = 20f,
    };

    [Fact]
    public void WheelspinOnTheDrivenWheelsWithThrottle()
    {
        var p = Driving(drivetrain: 1);
        p.Accel = 255;
        p.TireSlipRatio = new WheelSet(0f, 0f, 1.5f, 1.4f);
        Assert.True(SlipAnalyzer.Analyze(p).WheelSpin);

        p.DrivetrainType = 0;
        Assert.False(SlipAnalyzer.Analyze(p).WheelSpin);
    }

    [Fact]
    public void LockupUnderBrakesButNotWithTheHandbrake()
    {
        var p = Driving();
        p.Brake = 200;
        p.TireSlipRatio = new WheelSet(0f, 0f, -1.2f, -1.3f);
        Assert.True(SlipAnalyzer.Analyze(p).Lockup);

        p.HandBrake = 255;
        Assert.False(SlipAnalyzer.Analyze(p).Lockup);
    }

    [Fact]
    public void BalanceFollowsTheAxleThatSlidesMore()
    {
        var p = Driving();
        p.TireCombinedSlip = new WheelSet(1.4f, 1.3f, 0.6f, 0.5f);
        Assert.Equal(Balance.Understeer, SlipAnalyzer.Analyze(p).Balance);

        p.TireCombinedSlip = new WheelSet(0.6f, 0.5f, 1.5f, 1.6f);
        Assert.Equal(Balance.Oversteer, SlipAnalyzer.Analyze(p).Balance);

        p.Speed = 3f;
        Assert.Equal(Balance.Neutral, SlipAnalyzer.Analyze(p).Balance);
    }
}

public class SessionTests
{
    [Fact]
    public void BoxesFollowTheSituation()
    {
        var session = new TelemetrySession();
        Assert.False(BoxRules.ShouldShow(BoxKind.Inputs, session.Snapshot(0)));

        var freeRoam = new Packet { IsRaceOn = true, CarOrdinal = 247, Speed = 30f, TimestampMs = 10 };
        session.Update(freeRoam, 1000);
        var frame = session.Snapshot(1010);
        Assert.True(BoxRules.ShouldShow(BoxKind.Inputs, frame));
        Assert.True(BoxRules.ShouldShow(BoxKind.Tyres, frame));
        Assert.False(BoxRules.ShouldShow(BoxKind.Delta, frame));
        Assert.False(BoxRules.ShouldShow(BoxKind.Slip, frame));
        // A new car shows the car box for a few seconds, even when moving.
        Assert.True(BoxRules.ShouldShow(BoxKind.Car, frame));

        session.Update(freeRoam, 1000 + TelemetrySession.CarShowMs + 1);
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, session.Snapshot(1000 + TelemetrySession.CarShowMs + 2)));

        // No packets for a second: everything goes.
        Assert.False(BoxRules.ShouldShow(BoxKind.Inputs, session.Snapshot(1000 + TelemetrySession.CarShowMs + 1 + TelemetrySession.FreshMs + 1)));
    }

    [Fact]
    public void TheDeltaBoxShowsDuringAnEventAndTheSlipBoxStaysUpAMoment()
    {
        var session = new TelemetrySession();
        long now = 0;
        Frame? sliding = null;
        foreach (var p in SyntheticDrive.Event(1))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            // The lap clock is still at zero on the very first packet, and stops after the line.
            Assert.Equal(p.CurrentLap > 0f, BoxRules.ShouldShow(BoxKind.Delta, f));
            if (f.Slip.Any && sliding == null) sliding = f;
        }
        Assert.NotNull(sliding);

        var menu = SyntheticDrive.Menu(1);
        session.Update(menu, now + 16);
        Assert.False(BoxRules.ShouldShow(BoxKind.Delta, session.Snapshot(now + 20)));
    }

    [Fact]
    public void AFrozenWorldIsNotDriving()
    {
        // A loading screen (the owner's print of 2026-12-21): the game keeps sending the standing car, the very same numbers.
        var session = new TelemetrySession();
        var still = new Packet { IsRaceOn = true, CarOrdinal = 247, CurrentEngineRpm = 780f, PositionX = 10f, AccelerationY = 9.8f };
        long now = 0;
        for (var i = 0; i < 30; i++, now += 16) session.Update(still, now);
        Assert.True(session.Snapshot(now).Driving);
        for (var i = 0; i < 60; i++, now += 16) session.Update(still, now);
        var frozen = session.Snapshot(now);
        Assert.True(frozen.Frozen);
        Assert.False(frozen.Driving);
        Assert.False(BoxRules.ShouldShow(BoxKind.Speedometer, frozen));
        Assert.False(BoxRules.ShouldShow(BoxKind.Car, frozen, CarBoxShow.Driving));

        // The world moves again: a standing car still shakes a little in its numbers, and the boxes come back at once.
        var shaking = new Packet { IsRaceOn = true, CarOrdinal = 247, CurrentEngineRpm = 781.5f, PositionX = 10f, AccelerationY = 9.81f };
        session.Update(shaking, now += 16);
        Assert.True(session.Snapshot(now).Driving);
    }

    [Fact]
    public void RevvingOnTheGridIsDriving()
    {
        // The countdown holds the car in place, but the engine answers the throttle: never taken for a loading screen.
        var session = new TelemetrySession();
        long now = 0;
        for (var i = 0; i < 120; i++, now += 16)
            session.Update(new Packet { IsRaceOn = true, CarOrdinal = 247, CurrentEngineRpm = 3000f + i * 40f, PositionX = 10f }, now);
        Assert.True(session.Snapshot(now).Driving);
    }

    [Fact]
    public void TheTraceKeepsTheLastSecondsOnly()
    {
        var trace = new InputTrace();
        foreach (var p in SyntheticDrive.Event(1).Take(SyntheticDrive.Rate * 20)) trace.Add(p);
        var window = trace.Window(TelemetrySession.TraceWindowMs);
        Assert.InRange(window[^1].T - window[0].T, 7900u, 8000u);

        trace.Add(new Packet { IsRaceOn = true, CarOrdinal = 1, TimestampMs = 5 });
        Assert.Single(trace.Window(TelemetrySession.TraceWindowMs));
    }
}

public class PresetTests
{
    [Fact]
    public void RoundTripsThroughJson()
    {
        var preset = Preset.Default("Corrida");
        var json = Json.Write(preset);
        var back = Json.Read<Preset>(json)!;

        Assert.Equal("Corrida", back.Name);
        Assert.Equal(preset.Boxes.Count, back.Boxes.Count);
        Assert.Equal(BoxKind.Inputs, back.Boxes[1].KindValue);
        Assert.Equal(preset.Boxes[1].Width, back.Boxes[1].Width);
        Assert.Contains("\n  ", json);
    }

    [Fact]
    public void UnknownKindsAndBrokenFilesAreSafe()
    {
        Assert.Null(new BoxPlacement { Kind = "Weather" }.KindValue);
        Assert.Null(Json.Read<Preset>("{ not json"));
    }

    [Fact]
    public void ClampKeepsTheBoxOnScreen()
    {
        var box = new BoxPlacement(BoxKind.Car, 0.95, -0.2, 0.3, 0.001);
        box.Clamp();
        Assert.Equal(0.7, box.X, 6);
        Assert.Equal(0, box.Y);
        Assert.Equal(0.03, box.Height);
    }
}
