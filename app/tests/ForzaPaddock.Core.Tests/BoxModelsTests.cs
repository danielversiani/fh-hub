using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class SlipJudgeTests
{
    private static Packet Driving(float kmh) => new()
    {
        IsRaceOn = true,
        CarOrdinal = 1,
        DrivetrainType = 1,
        Speed = kmh / 3.6f,
    };

    /// <summary>Feeds the judge 60 packets a second for so long; returns whether it ever warned.</summary>
    private static (bool warned, SlipState last) Drive(SlipJudge judge, float seconds, Func<int, Packet> packet, long start = 0)
    {
        var warned = false;
        var last = new SlipState();
        var count = (int)(seconds * 60);
        for (var i = 0; i < count; i++)
        {
            var p = packet(i);
            var s = judge.Update(p, start + i * 16, SlipAnalyzer.Analyze(p));
            if (s.Any)
            {
                warned = true;
                last = s;
            }
        }
        return (warned, last);
    }

    [Fact]
    public void ASmallShortSlideIsNotWorthAWarning()
    {
        var judge = new SlipJudge();
        // A quarter of a second of mild understeer: the old box said "saindo de frente" at once.
        var (warned, _) = Drive(judge, 0.25f, i =>
        {
            var p = Driving(120f);
            p.TireCombinedSlip = new WheelSet(1.3f, 1.3f, 0.6f, 0.6f);
            return p;
        });
        Assert.False(warned);
        Assert.Equal(Balance.Understeer, SlipAnalyzer.Analyze(new Packet { IsRaceOn = true, CarOrdinal = 1, Speed = 30f, TireCombinedSlip = new WheelSet(1.3f, 1.3f, 0.6f, 0.6f) }).Balance);
    }

    [Fact]
    public void UndersteerThatCostsSpeedWarnsAndSaysTheCost()
    {
        var judge = new SlipJudge();
        // Off the brakes, running wide and scrubbing 10 km/h a second.
        var (warned, last) = Drive(judge, 0.8f, i =>
        {
            var p = Driving(120f - i * 10f / 60f);
            p.Accel = 120;
            p.TireCombinedSlip = new WheelSet(1.3f, 1.3f, 0.6f, 0.6f);
            return p;
        });
        Assert.True(warned);
        Assert.Equal(Balance.Understeer, last.Balance);
        Assert.InRange(last.SpeedLost, 3f, 9f);
    }

    [Fact]
    public void SlowingUnderBrakesIsNotTheSlidesCost()
    {
        var judge = new SlipJudge();
        // The same slide while braking hard: the speed lost is the brakes', and it is short and mild.
        var (warned, _) = Drive(judge, 0.8f, i =>
        {
            var p = Driving(120f - i * 30f / 60f);
            p.Brake = 255;
            p.TireCombinedSlip = new WheelSet(1.3f, 1.3f, 0.6f, 0.6f);
            return p;
        });
        Assert.False(warned);
    }

    [Fact]
    public void AStrongSlideWarnsWithoutACost()
    {
        var judge = new SlipJudge();
        var (warned, last) = Drive(judge, 0.6f, i =>
        {
            var p = Driving(90f);
            p.TireCombinedSlip = new WheelSet(0.5f, 0.5f, 2.2f, 2.3f);
            return p;
        });
        Assert.True(warned);
        Assert.Equal(Balance.Oversteer, last.Balance);
    }

    [Fact]
    public void OversteerWithTheHandbrakeIsOnPurpose()
    {
        var judge = new SlipJudge();
        var (warned, _) = Drive(judge, 2f, i =>
        {
            var p = Driving(70f - i * 0.1f);
            p.HandBrake = 255;
            p.TireCombinedSlip = new WheelSet(0.5f, 0.5f, 2.5f, 2.5f);
            return p;
        });
        Assert.False(warned);
    }

    [Fact]
    public void WheelspinWarnsWhenItLastsOrSpikes()
    {
        Packet Spin(float ratio)
        {
            var p = Driving(40f);
            p.Accel = 255;
            p.TireSlipRatio = new WheelSet(0f, 0f, ratio, ratio);
            return p;
        }
        // A tenth of a second past what traction control lets through: no.
        Assert.False(Drive(new SlipJudge(), 0.1f, _ => Spin(1.8f)).warned);
        // Half a second of it: yes.
        Assert.True(Drive(new SlipJudge(), 0.5f, _ => Spin(1.8f)).warned);
        // A big spike: soon.
        Assert.True(Drive(new SlipJudge(), 0.15f, _ => Spin(3.5f)).warned);
    }

    [Fact]
    public void TheGamesAbsIsNotALock()
    {
        Packet Lock(float ratio)
        {
            var p = Driving(100f);
            p.Brake = 255;
            p.TireSlipRatio = new WheelSet(ratio, ratio, 0f, 0f);
            return p;
        }
        // The game's ABS keeps the wheel near -1.6: not a lock worth a warning.
        Assert.False(Drive(new SlipJudge(), 1f, _ => Lock(-1.6f)).warned);
        Assert.True(Drive(new SlipJudge(), 0.4f, _ => Lock(-4f)).warned);
    }

    [Fact]
    public void SensitivityAndKindsChangeWhatWarns()
    {
        Packet Mild(int i)
        {
            var p = Driving(120f);
            p.TireCombinedSlip = new WheelSet(1.3f, 1.3f, 0.6f, 0.6f);
            return p;
        }
        // A second of mild understeer without a cost: a warning only with the high sensitivity.
        Assert.False(Drive(new SlipJudge(), 1f, Mild).warned);
        Assert.True(Drive(new SlipJudge { Sensitivity = SlipSensitivity.High }, 1f, Mild).warned);
        Assert.False(Drive(new SlipJudge { Sensitivity = SlipSensitivity.High, WarnUnder = false }, 1f, Mild).warned);
    }

    [Fact]
    public void TheOptionsReachTheJudgeAndComeBackClean()
    {
        var options = Json.Read<BoxOptions>("{\"inputs\":\"Radar\",\"slipSensitivity\":\"Low\",\"warnOver\":false}")!;
        options.Clean();
        Assert.Equal(InputsModel.Telemetry, options.Inputs);
        Assert.Equal(TyresModel.Car, options.Tyres);
        Assert.True(options.warnSpin);
        var judge = new SlipJudge();
        options.ApplyTo(judge);
        Assert.Equal(SlipSensitivity.Low, judge.Sensitivity);
        Assert.False(judge.WarnOver);
    }

    [Fact]
    public void TheSessionWarnsFromTheJudgeAndKeepsTheInstantSlipForTheTyres()
    {
        var session = new TelemetrySession();
        long now = 0;
        var instant = false;
        foreach (var p in SyntheticDrive.Event(1))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            if (f.Slip.Any) instant = true;
            Assert.True(!f.SlipAlert.Any || f.Slip.Any || f.SlipRecently);
        }
        Assert.True(instant);
    }
}

public class GhostRadarTests
{
    /// <summary>A reference along +Z: 100 m in 10 s, every 5 units (1 unit = 1 m here).</summary>
    private static LapReference Straight()
    {
        var r = new LapReference { CarKey = "1/4", IsLap = true, Time = 10f, Distance = 100f };
        for (var d = 0f; d <= 100f; d += 5f) r.Samples.Add(new LapSample(d, d / 10f, 0f, d));
        return r;
    }

    private static DeltaState At(LapReference r, float carZ, float carX, float clock, float heading = 0f) => new()
    {
        InEvent = true,
        LapTime = clock,
        X = carX,
        Z = carZ,
        Heading = heading,
        HasHeading = true,
        CarBest = new RefGap { Delta = clock - r.TimeAt(carZ)!.Value, Time = r.Time, IsLap = true, Source = r, At = carZ },
    };

    [Fact]
    public void TheGhostIsWhereTheReferenceWasAtThisLapTime()
    {
        var r = Straight();
        Assert.Equal(55f, r.DistanceAtTime(5.5f), 3);
        Assert.Equal(40f, r.MetresAt(40f), 3);
        Assert.Equal(40f, r.DistanceAtMetres(40f), 3);

        // 6 s in, you are at 50 m: the reference was at 60 m, 10 m ahead, and you are a second behind.
        var g = GhostRadarReading.From(At(r, 50f, 0f, 6f), GhostRef.CarBest, 40f);
        Assert.True(g.HasGhost);
        Assert.Equal(10f, g.Ahead, 2);
        Assert.Equal(10f, g.Forward, 2);
        Assert.Equal(0f, g.Right, 2);
        Assert.Equal(1f, g.Gap, 3);
        Assert.Equal(0f, g.Turn, 2);
        Assert.True(g.PathForward.Length > 10);
    }

    [Fact]
    public void FromAboveThePlusXSideIsOnTheRight()
    {
        // The game's axes are left-handed: going toward +Z, +X is to the right. A car 3 m to the -X
        // side of the reference's line sees the ghost on its right.
        var r = Straight();
        var g = GhostRadarReading.From(At(r, 50f, -3f, 6f), GhostRef.CarBest, 40f);
        Assert.Equal(3f, g.Right, 2);

        // Going toward +X (heading 90°), the reference's line along +Z crosses from the left:
        // a point ahead on the +Z side is on the car's left.
        var across = GhostRadarReading.From(At(r, 50f, 0f, 6f, heading: (float)(Math.PI / 2)), GhostRef.CarBest, 40f);
        Assert.Equal(-10f, across.Right, 2);
        Assert.Equal(0f, across.Forward, 2);
    }

    [Fact]
    public void NoGhostWithoutAReferenceOrAHeading()
    {
        var r = Straight();
        var s = At(r, 50f, 0f, 6f);
        Assert.False(GhostRadarReading.From(s, GhostRef.Session, 40f).HasGhost);
        s.HasHeading = false;
        Assert.False(GhostRadarReading.From(s, GhostRef.CarBest, 40f).HasGhost);
    }

    [Fact]
    public void TheGhostIsTheSessionBestInPurpleByDefault()
    {
        // ADR-0029: the session's best lap, in purple, on the minimap.
        var d = new GhostRadarDesign();
        Assert.Equal(GhostRef.Session, d.Resolve(DeltaTop.CarBest));
        Assert.Equal(RadarModel.Map, d.Model);
        Assert.Equal(SectorBasis.Previous, d.Basis);
        Assert.Equal(GhostRadarDesign.DefaultGhost, d.ghostColour);
        d.reference = "DeltaTop";
        Assert.Equal(GhostRef.CarBest, d.Resolve(DeltaTop.CarBest));
        Assert.Equal(GhostRef.Previous, d.Resolve(DeltaTop.Previous));
        Assert.Equal(GhostRef.Session, d.Resolve(DeltaTop.None));
        d.reference = "AnyCar";
        Assert.Equal(GhostRef.AnyCar, d.Resolve(DeltaTop.CarBest));

        // The settings saved before: the bar's reference and the cyan ghost are left behind.
        var old = Json.Read<GhostRadarDesign>("{\"reference\":\"DeltaTop\",\"range\":80,\"ghostColour\":\"#FF5AD1FF\"}")!;
        old.Clean();
        Assert.Equal(GhostRef.Session, old.Reference);
        Assert.Equal(80f, old.range);
        Assert.Equal(GhostRadarDesign.DefaultGhost, old.ghostColour);

        var bad = Json.Read<GhostRadarDesign>("{\"ghost\":\"Rival\",\"range\":33,\"ghostTint\":\"blue\",\"model\":\"Globe\",\"sectorBasis\":\"Moon\"}")!;
        bad.Clean();
        Assert.Equal(GhostRef.Session, bad.Reference);
        Assert.Equal(40f, bad.range);
        Assert.Equal(GhostRadarDesign.DefaultGhost, bad.ghostColour);
        Assert.Equal(RadarModel.Map, bad.Model);
        Assert.Equal(SectorBasis.Previous, bad.Basis);
    }

    [Fact]
    public void TheTrackerGivesTheGhostAndTheHeadingInARealEvent()
    {
        var session = new TelemetrySession();
        long now = 0;
        GhostRadarReading? seen = null;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            if (p.LapNumber == 1 && f.Delta.HasHeading)
            {
                var g = GhostRadarReading.From(f.Delta, GhostRef.Session, 40f);
                if (g.HasGhost) seen = g;
            }
        }
        Assert.NotNull(seen);
        // The second lap is 2% faster: the first lap's ghost is behind, a few metres from the line.
        Assert.True(seen!.Ahead < 0f);
        Assert.True(seen.Gap < 0f);
        Assert.InRange(Math.Abs(seen.Right), 0f, 3f);
    }
}

public class SlopeTests
{
    [Fact]
    public void TheSlopeComesFromTheRoadNotTheBody()
    {
        var tracker = new SpeedoTracker();
        long now = 0;
        // 8% up: 0.8 m higher every 10 m, at 20 m/s.
        for (var i = 0; i < 180; i++)
        {
            var z = i * 20f / 60f;
            var p = new Packet { IsRaceOn = true, CarOrdinal = 1, Speed = 20f, PositionZ = z, PositionY = 100f + z * 0.08f, EngineMaxRpm = 8000f, Gear = 3, Accel = 255 };
            now += 16;
            tracker.Update(p, now);
        }
        Assert.InRange(tracker.Reading.Grade, 0.07f, 0.09f);
    }

    [Fact]
    public void TheShiftLightsLookAheadByTheRpmsClimb()
    {
        var r = new SpeedoReading { MaxRpm = 8000f, Rpm = 6000f, Gear = 3, ShiftRpm = 7600f, ZoneStartRpm = 5200f };
        var flat = SpeedoMath.ShiftLightsOn(r, 0f, 10);
        r.LeadRpm = 600f;
        Assert.True(SpeedoMath.ShiftLightsOn(r, 0f, 10) > flat);
    }

    [Fact]
    public void AClimbThatBleedsSpeedBringsTheDownArrowSooner()
    {
        var curve = EngineDemo.Curve();
        // Find a gear and rpm where one gear down gains between 2% and 8%: the climb's case.
        var found = false;
        for (var gear = 2; gear <= 6 && !found; gear++)
        {
            for (var rpm = 3000f; rpm <= 7000f; rpm += 50f)
            {
                if (!curve.DownshiftWorth(gear, rpm, 1.02f) || curve.DownshiftWorth(gear, rpm)) continue;
                found = true;
                break;
            }
        }
        Assert.True(found);
    }
}

public class DeltaModelTests
{
    [Fact]
    public void EveryModelHasAShapeThatFollowsWhatItShows()
    {
        foreach (DeltaModel model in Enum.GetValues(typeof(DeltaModel)))
        {
            var d = new DeltaBarDesign { model = model.ToString() };
            var full = d.Height;
            Assert.True(full > 40f, model.ToString());
            d.top = "None";
            // A card shows one reference, the upper one or the session best: its shape does not follow which.
            if (DeltaBarDesign.IsCardModel(model)) Assert.Equal(full, d.Height);
            else Assert.True(d.Height < full, model.ToString());
            d.showNames = false;
            d.showEstimate = false;
            Assert.True(d.Height > 20f, model.ToString());
        }
        Assert.Equal(380f, new DeltaBarDesign { model = "Compact" }.CanvasWidth);
        Assert.Equal(DeltaBarDesign.Width, new DeltaBarDesign { model = "Fill" }.CanvasWidth);
    }

    [Fact]
    public void TheDefaultModelIsTheOwnersAndAnUnknownOneFallsBack()
    {
        Assert.Equal(DeltaModel.Ruler, new DeltaBarDesign().Model);
        var bad = Json.Read<DeltaBarDesign>("{\"model\":\"Spiral\"}")!;
        bad.Clean();
        Assert.Equal(DeltaModel.Ruler, bad.Model);
    }
}
