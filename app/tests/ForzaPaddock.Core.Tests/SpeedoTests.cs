using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class SpeedoDesignTests
{
    [Fact]
    public void BuiltInStylesHaveUniqueNamesAndCleanValues()
    {
        var names = SpeedoStyles.BuiltIn.Select(d => d.name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.True(names.Count >= 10);
        foreach (var d in SpeedoStyles.BuiltIn)
        {
            Assert.True(d.BuiltIn);
            var before = d.ToJson();
            Assert.Equal(before, d.Copy().Clean().ToJson().Replace("\"name\": \"" + d.name + "\"", "\"name\": \"" + d.name + "\""));
        }
        // One style for each layout, so the gallery shows them all.
        foreach (SpeedoLayout layout in Enum.GetValues(typeof(SpeedoLayout)))
            Assert.Contains(SpeedoStyles.BuiltIn, d => d.Layout == layout);
    }

    [Fact]
    public void TheLegacyStyleIsTheGamesOpenArcWithoutAPlate()
    {
        var d = SpeedoStyles.Find("Legacy")!;
        Assert.Equal(SpeedoLayout.Legacy, d.Layout);
        Assert.True(d.IsRound);
        Assert.Equal(1f, d.Aspect);
        Assert.False(d.plate);
        Assert.Equal(240f, d.sweepAngle);
        Assert.True(d.italic);
        // In Barlow, which ships inside the app (the closest free font to the game's).
        Assert.Equal(SpeedoFont.Barlow, d.Font);
        // Saved and read again, a copy keeps the layout.
        Assert.Equal(SpeedoLayout.Legacy, SpeedoDesign.FromJson(d.Copy().ToJson())!.Layout);
        // The needle's trail is unknown until the animator sets it, and a copy of the reading keeps it.
        var r = new SpeedoReading();
        Assert.True(float.IsNaN(r.TrailRpm));
        r.TrailRpm = 4200f;
        Assert.Equal(4200f, r.Clone().TrailRpm);
    }

    [Fact]
    public void LegacyMakesRoomForItsExtras()
    {
        var d = SpeedoStyles.Find("Legacy")!.Copy();
        Assert.Equal(1f, d.Aspect, 4);
        // Lights inside the dial take no room; over it, they make it taller (the bar more than the crown).
        d.showShiftLights = true;
        Assert.Equal(1f, d.Aspect, 4);
        d.lightShape = nameof(SpeedoLightShape.Crown);
        var crown = d.Aspect;
        Assert.True(crown > 1.05f, $"crown {crown}");
        d.lightShape = nameof(SpeedoLightShape.Straight);
        Assert.True(d.Aspect > crown);
        // A small dial on the left makes it wider, so the box is no longer taller than wide.
        d.dialBottom = nameof(SpeedoSatellite.Boost);
        Assert.True(d.HasSatellites);
        Assert.True(d.LegacyFrame.Left > 1.7f, $"left {d.LegacyFrame.Left}");
        Assert.True(d.Aspect < 1f, $"aspect {d.Aspect}");
        // Lights off: the room over the dial goes away, whatever their shape says.
        d.showShiftLights = false;
        Assert.Equal(150f / 138f, d.LegacyFrame.Top, 4);
        // The other models (every extra theirs too since 2026-12-15): the lights' shape takes no room, a small dial does.
        var dial = SpeedoStyles.BuiltIn.First(x => x.Layout == SpeedoLayout.Dial).Copy();
        var before = dial.Aspect;
        dial.lightShape = nameof(SpeedoLightShape.Straight);
        Assert.Equal(before, dial.Aspect);
        dial.dialTop = nameof(SpeedoSatellite.Power);
        Assert.True(dial.Aspect < before, $"aspect {dial.Aspect}");
        // Names it does not know come back as the defaults; the ones it knows stay.
        var read = SpeedoDesign.FromJson("{\"layout\":\"Legacy\",\"lightShape\":\"Halo\",\"lightColours\":\"Rainbow\",\"dialTop\":\"Oil\",\"dialBottom\":\"GForce\"}")!;
        Assert.Equal(SpeedoLightShape.Row, read.LightShape);
        Assert.Equal(SpeedoLightColours.Classic, read.LightColours);
        Assert.Equal(SpeedoSatellite.None, read.DialTop);
        Assert.Equal(SpeedoSatellite.GForce, read.DialBottom);
        Assert.Equal("Row", read.lightShape);
        // The two styles built on them use the pieces of mockups A and B.
        var coroa = SpeedoStyles.Find("Legacy Coroa")!;
        Assert.Equal(SpeedoLightShape.Crown, coroa.LightShape);
        Assert.True(coroa.ringChips);
        var instrumentos = SpeedoStyles.Find("Legacy Instrumentos")!;
        Assert.Equal(SpeedoLightShape.Straight, instrumentos.LightShape);
        Assert.Equal(SpeedoLightColours.Design, instrumentos.LightColours);
        Assert.True(instrumentos.lightsFromEnds && instrumentos.gearChevrons);
    }

    [Fact]
    public void ThePainelIsAWideDashWithAScale()
    {
        var d = SpeedoStyles.Find("Painel")!;
        Assert.Equal(SpeedoLayout.Panel, d.Layout);
        Assert.False(d.IsRound);
        Assert.True(d.HasDial);
        Assert.Equal(SpeedoDesign.PanelHeight / SpeedoDesign.PanelWidth, d.Aspect, 4);
        Assert.InRange(d.Aspect, 0.15f, 0.25f);
        Assert.Equal(SpeedoLayout.Panel, SpeedoDesign.FromJson(d.Copy().ToJson())!.Layout);
        Assert.False(SpeedoStyles.BuiltIn.First(x => x.Layout == SpeedoLayout.Bar).HasDial);
    }

    [Fact]
    public void ThePainelLargoIsTheCardsDashWithBarsByDefaultAndDotsAsAnOption()
    {
        // The owner, 2026-12-19: the rev counter up under the shift lights, bars rather than dots, both as options.
        var d = SpeedoStyles.Find("Painel largo")!;
        Assert.Equal(SpeedoLayout.Wide, d.Layout);
        Assert.False(d.IsRound);
        Assert.False(d.HasDial);
        Assert.Equal(SpeedoFill.Segments, d.Fill);
        Assert.Equal(SpeedoFont.Dots, d.Font);
        Assert.True(d.showShiftLights && d.showRpm && d.showUnit && d.plate);
        Assert.Equal(SpeedoClock.Off, d.Clock);
        // The demo's card, 420 × 246.
        Assert.InRange(d.Aspect, 0.5f, 0.65f);
        Assert.Equal(d.ToJson(), d.Copy().Clean().ToJson());
        Assert.Equal(SpeedoLayout.Wide, SpeedoDesign.FromJson(d.Copy().ToJson())!.Layout);
        // A file written by hand picks the dots for both the band and the digits.
        var hand = SpeedoDesign.FromJson("{\"layout\":\"Wide\",\"fill\":\"Dots\",\"font\":\"Dots\"}")!;
        Assert.Equal(SpeedoLayout.Wide, hand.Layout);
        Assert.Equal(SpeedoFill.Dots, hand.Fill);
        Assert.Equal(SpeedoFont.Dots, hand.Font);
        Assert.Equal(d.ModelAspect, hand.ModelAspect, 4);
        // Its pieces are the common ones with the small dials: no paddles, no second gauge.
        var parts = SpeedoDesign.PartsOf(SpeedoLayout.Wide);
        Assert.DoesNotContain(SpeedoPart.PaddleUp, parts);
        Assert.DoesNotContain(SpeedoPart.SpeedDial, parts);
        Assert.Contains(SpeedoPart.Tach, parts);
        Assert.Contains(SpeedoPart.ShiftLights, parts);
    }

    [Fact]
    public void TheCompactoIsTheDemosSmallCardWithBarsByDefaultAndDotsAsAnOption()
    {
        var d = SpeedoStyles.Find("Compacto")!;
        Assert.Equal(SpeedoLayout.Compact, d.Layout);
        Assert.Equal(SpeedoFill.Segments, d.Fill);
        Assert.Equal(SpeedoFont.Dots, d.Font);
        Assert.True(d.showShiftLights && d.showRpm && d.showUnit && d.showGear && d.plate);
        // The demo's card, 260 × 300, and its arc: from 140 degrees, 260 of sweep.
        Assert.Equal(300f / 260f, d.Aspect, 2);
        Assert.Equal(140f, d.startAngle);
        Assert.Equal(260f, d.sweepAngle);
        // Its RPM runs along an arc and can carry its numbers, but it has no dial: no needle, no tick marks.
        Assert.True(d.HasArc && d.HasScaleNumbers);
        Assert.False(d.IsRound || d.HasDial);
        // The same colours as the wide dash.
        var wide = SpeedoStyles.Find("Painel largo")!;
        Assert.Equal(wide.background, d.background);
        Assert.Equal(wide.redlineColour, d.redlineColour);
        Assert.Equal(wide.accentColour, d.accentColour);
        // It survives a copy and a file, with the dots too.
        Assert.Equal(d.ToJson(), d.Copy().Clean().ToJson());
        var copy = d.Copy();
        copy.fill = nameof(SpeedoFill.Dots);
        var back = SpeedoDesign.FromJson(copy.ToJson())!;
        Assert.Equal(SpeedoLayout.Compact, back.Layout);
        Assert.Equal(SpeedoFill.Dots, back.Fill);
        var parts = SpeedoDesign.PartsOf(SpeedoLayout.Compact);
        Assert.DoesNotContain(SpeedoPart.PaddleUp, parts);
        Assert.DoesNotContain(SpeedoPart.SpeedDial, parts);
        Assert.Contains(SpeedoPart.Tach, parts);
    }

    [Fact]
    public void OnlyTheLayoutsWithAnArcTakeItsAngles()
    {
        foreach (SpeedoLayout layout in Enum.GetValues(typeof(SpeedoLayout)))
        {
            var d = new SpeedoDesign { layout = layout.ToString() };
            Assert.Equal(d.IsRound || layout == SpeedoLayout.Compact, d.HasArc);
            Assert.Equal(d.HasDial || layout == SpeedoLayout.Compact, d.HasScaleNumbers);
        }
    }

    [Fact]
    public void AFileWrittenByHandComesBackInRange()
    {
        // "redline" was the red zone's slider until 2026-12-07: old files still carry it and still load.
        var text = "{\"name\":\"  \",\"layout\":\"Spaceship\",\"sweepAngle\":999,\"segments\":-4,\"glow\":7,\"redline\":0.6," +
                   "\"lowColour\":\"lime\",\"highColour\":\"#00FF00\",\"startAngle\":-90}";
        var d = SpeedoDesign.FromJson(text)!;
        Assert.Equal("Meu velocímetro", d.name);
        Assert.Equal(SpeedoLayout.Dial, d.Layout);
        Assert.Equal(340f, d.sweepAngle);
        Assert.Equal(4, d.segments);
        Assert.Equal(1f, d.glow);
        Assert.Equal(new SpeedoDesign().lowColour, d.lowColour);
        Assert.Equal("#FF00FF00", d.highColour);
        Assert.Equal(270f, d.startAngle);
        Assert.Null(SpeedoDesign.FromJson("not json"));
    }

    [Fact]
    public void TheTcAndAbsLightsSplitFromTheirOldSharedOption()
    {
        // Saved before 2026-12-12, one option held both lights: a design keeps the look it had.
        var off = SpeedoDesign.FromJson("{\"layout\":\"Dial\",\"showAssists\":false,\"showStability\":true}")!;
        Assert.False(off.showTc || off.showAbs);
        Assert.True(off.showStability);
        var on = SpeedoDesign.FromJson("{\"layout\":\"Dial\",\"showAssists\":true}")!;
        Assert.True(on.showTc && on.showAbs);
        var none = SpeedoDesign.FromJson("{\"layout\":\"Dial\"}")!;
        Assert.True(none.showTc && none.showAbs);
        // Saved since, each keeps its own; the old option is written as "either on", for an older app.
        var tcOnly = new SpeedoDesign { showTc = true, showAbs = false };
        Assert.Contains("\"showAssists\": true", tcOnly.ToJson());
        var back = SpeedoDesign.FromJson(tcOnly.ToJson())!;
        Assert.True(back.showTc);
        Assert.False(back.showAbs);
        var neither = SpeedoDesign.FromJson(new SpeedoDesign { showTc = false, showAbs = false }.ToJson())!;
        Assert.Contains("\"showAssists\": false", neither.ToJson());
        Assert.False(neither.showTc || neither.showAbs);
        // The built-in styles look as before: "Mínimo" without either, the others with both.
        Assert.False(SpeedoStyles.Find("Mínimo")!.showTc || SpeedoStyles.Find("Mínimo")!.showAbs);
        Assert.True(SpeedoStyles.Find("Forza Paddock")!.showTc && SpeedoStyles.Find("Legacy")!.showAbs);
    }

    [Fact]
    public void AnOldDesignKeepsItsLookNowThatEveryModelHasTheExtras()
    {
        // Saved before 2026-12-15: a copy of a Legacy style turned into Digital kept the extras it never showed. They go,
        // so it looks as it did; the colours and the lights from both ends were every model's already and stay.
        const string extras = "\"lightShape\":\"Crown\",\"lightColours\":\"Design\",\"lightsFromEnds\":true,\"dialTop\":\"Power\"," +
                              "\"dialBottom\":\"GForce\",\"ringChips\":true,\"gearChevrons\":true";
        var digital = SpeedoDesign.FromJson("{\"layout\":\"Digital\"," + extras + "}")!;
        Assert.Equal(SpeedoLightShape.Row, digital.LightShape);
        Assert.False(digital.HasSatellites);
        Assert.False(digital.ringChips || digital.gearChevrons);
        Assert.Equal(SpeedoLightColours.Design, digital.LightColours);
        Assert.True(digital.lightsFromEnds);
        // Legacy keeps them all.
        var legacy = SpeedoDesign.FromJson("{\"layout\":\"Legacy\"," + extras + "}")!;
        Assert.Equal(SpeedoLightShape.Crown, legacy.LightShape);
        Assert.Equal(SpeedoSatellite.Power, legacy.DialTop);
        Assert.True(legacy.ringChips && legacy.gearChevrons);
        // Saved since, the mark goes with it and the player's extras stay on any model, also through a copy.
        Assert.Contains("\"extrasEverywhere\": true", digital.ToJson());
        var mine = SpeedoStyles.BuiltIn.First(x => x.Layout == SpeedoLayout.Digital).Copy();
        mine.lightShape = nameof(SpeedoLightShape.Straight);
        mine.dialTop = nameof(SpeedoSatellite.Boost);
        mine.gearChevrons = true;
        var back = SpeedoDesign.FromJson(mine.ToJson())!;
        Assert.Equal(SpeedoLightShape.Straight, back.LightShape);
        Assert.Equal(SpeedoSatellite.Boost, back.DialTop);
        Assert.True(back.gearChevrons);
        Assert.Equal(SpeedoLightShape.Straight, mine.Copy().LightShape);
        // The mark is found wherever it sits in the file.
        var late = SpeedoDesign.FromJson("{\"layout\":\"Bar\",\"lightShape\":\"Crown\",\"extrasEverywhere\":true}")!;
        Assert.Equal(SpeedoLightShape.Crown, late.LightShape);
    }

    [Fact]
    public void ACopyIsTheSameDesignButNotBuiltIn()
    {
        var neon = SpeedoStyles.Find("Brilho neon")!;
        var copy = neon.Copy();
        Assert.False(copy.BuiltIn);
        Assert.Equal(neon.ToJson(), copy.ToJson());
        copy.glow = 0.1f;
        Assert.Equal(0.9f, neon.glow);
    }

    [Fact]
    public void FreeNamesForCopies()
    {
        Assert.Equal("Rali (meu)", SpeedoStyles.FreeName("Rali", new[] { "Rali" }));
        Assert.Equal("Rali (meu 2)", SpeedoStyles.FreeName("Rali (meu)", new[] { "Rali", "Rali (meu)" }));
        Assert.Equal("Rali (meu 3)", SpeedoStyles.FreeName("Rali", new[] { "rali (MEU)", "Rali (meu 2)" }));
        Assert.Equal("Rally (mine)", SpeedoStyles.FreeName("Rally", new[] { "Rali" }, "mine"));
        Assert.Equal("Rally (mine 2)", SpeedoStyles.FreeName("Rally (mine)", new[] { "Rally (mine)" }, "mine"));
    }

    [Fact]
    public void AThemeKeepsTheBackgroundsTransparency()
    {
        var d = new SpeedoDesign { background = "#40000000" };
        SpeedoTheme.All.First(t => t.Name == "Ouro").ApplyTo(d);
        Assert.Equal("#4014110A", d.background);
        Assert.Equal("#FFFFC94D", d.highColour);
    }

    [Fact]
    public void ColoursReadWithOrWithoutAlpha()
    {
        Assert.Equal(0xFF102030u, SpeedoColour.Parse("#102030", 0));
        Assert.Equal(0x80102030u, SpeedoColour.Parse("80102030", 0));
        Assert.Equal(7u, SpeedoColour.Parse("#12345", 7));
        Assert.Equal("#33AABBCC", SpeedoColour.WithAlpha("#FFAABBCC", 0x33));
    }
}

public class SpeedoReadingTests
{
    private static Packet Car(float speed = 30f) => new()
    {
        IsRaceOn = true,
        CarOrdinal = 7,
        DrivetrainType = 1,
        Speed = speed,
        EngineMaxRpm = 8000f,
        CurrentEngineRpm = 5000f,
        Gear = 3,
    };

    [Fact]
    public void SlidersHalveOrDoubleTheThresholds()
    {
        var d = LightThresholds.Default;
        Assert.Equal(1.5f, d.Spin, 3);
        Assert.Equal(3f, d.Lock, 3);
        Assert.Equal(2f, d.StabWarn, 3);
        Assert.Equal(3f, d.StabSlide, 3);
        Assert.Equal(3f, LightThresholds.From(0, 50, 50).Spin, 3);
        Assert.Equal(1.5f, LightThresholds.From(50, 100, 50).Lock, 3);
        Assert.Equal(0.5f, LightThresholds.Factor(150), 3);
    }

    [Fact]
    public void TcComesOnAfter80MsAndGoesOffAfter250Ms()
    {
        var t = new SpeedoTracker();
        var p = Car();
        p.Accel = 255;
        p.TireSlipRatio = new WheelSet(0f, 0f, 2f, 0.2f);
        t.Update(p, 0);
        Assert.False(t.Reading.Tc);
        t.Update(p, 50);
        Assert.False(t.Reading.Tc);
        t.Update(p, 90);
        Assert.True(t.Reading.Tc);

        // Front wheels do not drive a rear-wheel-drive car.
        p.TireSlipRatio = new WheelSet(2f, 2f, 0.1f, 0.1f);
        t.Update(p, 100);
        Assert.True(t.Reading.Tc);
        t.Update(p, 300);
        Assert.True(t.Reading.Tc);
        t.Update(p, 360);
        Assert.False(t.Reading.Tc);
    }

    [Fact]
    public void AbsOnlyUnderBrakesAndStabOnlyWhenMoving()
    {
        var t = new SpeedoTracker();
        var p = Car();
        p.TireSlipRatio = new WheelSet(-4f, 0f, 0f, 0f);
        t.Update(p, 0);
        t.Update(p, 100);
        Assert.False(t.Reading.Abs);
        p.Brake = 255;
        t.Update(p, 200);
        t.Update(p, 300);
        Assert.True(t.Reading.Abs);

        var slow = Car(speed: 5f);
        slow.TireSlipAngle = new WheelSet(0f, 0f, 1f, 1f);
        slow.TireCombinedSlip = new WheelSet(0f, 0f, 4f, 4f);
        var s = new SpeedoTracker();
        s.Update(slow, 0);
        s.Update(slow, 100);
        Assert.Equal(0, s.Reading.Stab);
        slow.Speed = 30f;
        s.Update(slow, 200);
        s.Update(slow, 300);
        Assert.Equal(2, s.Reading.Stab);
    }

    [Fact]
    public void PerCarThresholds()
    {
        var t = new SpeedoTracker { Thresholds = car => car == 7 ? LightThresholds.From(0, 50, 50) : LightThresholds.Default };
        var p = Car();
        p.Accel = 255;
        p.TireSlipRatio = new WheelSet(0f, 0f, 2f, 2f);
        t.Update(p, 0);
        t.Update(p, 100);
        Assert.False(t.Reading.Tc); // 2 is under this car's 3.
        p.CarOrdinal = 8;
        t.Update(p, 200);
        t.Update(p, 300);
        Assert.True(t.Reading.Tc);
    }

    [Fact]
    public void TheGForceIsWhereTheCarPushesAndThePeaksAreKept()
    {
        var t = new SpeedoTracker();
        var p = Car();
        p.Accel = 255;
        p.Boost = 12f;
        p.Power = 300000f;
        // Braking (the car slows: its acceleration points back) in a right turn (it points right).
        p.AccelerationZ = -9.80665f;
        p.AccelerationX = 4.9f;
        for (var i = 0; i < 60; i++) t.Update(p, i * 16);
        Assert.Equal(-1f, t.Reading.LongG, 2);
        Assert.Equal(0.5f, t.Reading.LatG, 2);
        // A spike from a hit is cut at 5 g.
        p.AccelerationX = 500f;
        for (var i = 0; i < 60; i++) t.Update(p, 1000 + i * 16);
        Assert.InRange(t.Reading.LatG, 4.9f, 5f);
        // Less boost and power now: the most seen stays.
        p.Boost = 5f;
        p.Power = 100000f;
        t.Update(p, 2000);
        Assert.Equal(12f, t.Reading.MaxBoost, 3);
        Assert.Equal(300000f, t.Reading.PeakPower, 0);
        // Off the throttle, boost does not count (a blow-off spike is not the turbo's top).
        p.Accel = 0;
        p.Boost = 20f;
        t.Update(p, 2016);
        Assert.Equal(12f, t.Reading.MaxBoost, 3);
        // Another car starts from nothing.
        p.CarOrdinal = 8;
        p.Accel = 255;
        p.Boost = 3f;
        t.Update(p, 2032);
        Assert.Equal(3f, t.Reading.MaxBoost, 3);
        Assert.Equal(100000f, t.Reading.PeakPower, 0);
    }

    [Fact]
    public void TheGearChangeIsTimed()
    {
        var t = new SpeedoTracker();
        var p = Car();
        t.Update(p, 1000);
        t.Update(p, 1500);
        Assert.Equal(0.5f, t.Reading.SinceGearChange, 3);
        p.Gear = 4;
        t.Update(p, 1600);
        Assert.Equal(0f, t.Reading.SinceGearChange, 3);
    }

    [Fact]
    public void TheSessionKeepsTheReading()
    {
        var session = new TelemetrySession();
        session.Update(Car(), 10);
        Assert.Equal(5000f, session.Snapshot(20).Speedo.Rpm);
    }

    [Fact]
    public void TheCuesFollowTheEngineNotTheNeedle()
    {
        // The owner's 2026-12-15 report on his race dash (smoothing 95%): the needle eased about 700 rpm behind the
        // engine, so the lights, the flash and the red came late. Engine like his last learned one: shift at 9,550.
        var r = new SpeedoReading { MaxRpm = 10000f, LimiterRpm = 9600f, RedRpm = 9133f, ShiftRpm = 9550f, ZoneStartRpm = 7197f, Gear = 3, Throttle = 1f, Rpm = 8770f };
        Assert.Equal(8770f, r.CueRpm); // Nothing apart: the needle's, as before.
        var eased = SpeedoMath.ShiftLightsOn(r, 0.4f, 17);
        Assert.False(SpeedoMath.InRed(r));
        r.EngineRpm = 9452f;
        Assert.Equal(9452f, r.CueRpm);
        Assert.True(SpeedoMath.ShiftLightsOn(r, 0.4f, 17) > eased);
        Assert.True(SpeedoMath.InRed(r));
        Assert.False(SpeedoMath.PastShift(r));
        Assert.False(r.AtLimiter);
        r.EngineRpm = 9560f;
        Assert.True(SpeedoMath.PastShift(r));
        Assert.True(SpeedoMath.ShiftUp(r));
        Assert.Equal(17, SpeedoMath.ShiftLightsOn(r, 0.4f, 17));
        Assert.True(r.AtLimiter);
        // Just after the shift the engine drops at once while the needle is still high: the cues go off with it.
        r.Rpm = 9300f;
        r.EngineRpm = 6800f;
        r.Gear = 4;
        Assert.Equal(0, SpeedoMath.ShiftLightsOn(r, 0.4f, 17));
        Assert.False(SpeedoMath.InRed(r));
        Assert.False(SpeedoMath.PastShift(r));
        Assert.False(r.AtLimiter);
        // A copy keeps the engine's rpm.
        Assert.Equal(6800f, r.Clone().CueRpm);
    }

    [Fact]
    public void TheShiftArrowComesAlittleEarly()
    {
        var r = new SpeedoReading { MaxRpm = 8000f, Rpm = 6400f, Gear = 3, Throttle = 1f };
        Assert.False(SpeedoMath.ShiftUp(r)); // 6,640 (83% of the max) is the target until the curve is known.
        r.RpmRate = 1500f; // 300 more in 0.2 s.
        Assert.True(SpeedoMath.ShiftUp(r));
        r.Throttle = 0.5f;
        Assert.False(SpeedoMath.ShiftUp(r));
        r.Throttle = 1f;
        r.Gear = 11; // Neutral.
        Assert.False(SpeedoMath.ShiftUp(r));
    }

    [Fact]
    public void Units()
    {
        Assert.Equal(100f, SpeedoMath.SpeedIn(100f / 3.6f, mph: false), 2);
        Assert.Equal(62.14f, SpeedoMath.SpeedIn(100f / 3.6f, mph: true), 2);
        Assert.Equal(100f, SpeedoMath.PowerIn(74_570f, "hp"), 0);
        Assert.Equal(101.4f, SpeedoMath.PowerIn(74_570f, "cv"), 1);
        Assert.Equal(74.57f, SpeedoMath.PowerIn(74_570f, "kw"), 2);
        Assert.Equal("R", SpeedoMath.GearText(0));
        Assert.Equal("N", SpeedoMath.GearText(11));
        Assert.Equal("4", SpeedoMath.GearText(4));
    }

    [Fact]
    public void TheDemoGoesThroughFiveGearsAndBrakes()
    {
        var gears = Enumerable.Range(0, 90).Select(i => SpeedoDemo.At(i * 0.1).Gear).Distinct().ToList();
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, gears.Where(g => g > 0).OrderBy(g => g).Distinct());
        Assert.True(SpeedoDemo.At(8.0).Brake > 0.5f);
        Assert.True(SpeedoDemo.At(6.9).RpmShare > 0.95f);
    }

    [Fact]
    public void TheSpeedometerIsNotInTheDefaultPresetButCanBeAdded()
    {
        Assert.Null(Preset.Default("x").Find(BoxKind.Speedometer));
        Assert.Equal("Speedometer", Preset.Placement(BoxKind.Speedometer).Kind);
        Assert.Equal(Preset.Default("x").Find(BoxKind.Delta)!.X, Preset.Placement(BoxKind.Delta).X);
    }
}
