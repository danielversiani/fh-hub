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
        // Saved and read again, a copy keeps the layout.
        Assert.Equal(SpeedoLayout.Legacy, SpeedoDesign.FromJson(d.Copy().ToJson())!.Layout);
        // The needle's trail is unknown until the animator sets it, and a copy of the reading keeps it.
        var r = new SpeedoReading();
        Assert.True(float.IsNaN(r.TrailRpm));
        r.TrailRpm = 4200f;
        Assert.Equal(4200f, r.Clone().TrailRpm);
    }

    [Fact]
    public void AFileWrittenByHandComesBackInRange()
    {
        var text = "{\"name\":\"  \",\"layout\":\"Spaceship\",\"sweepAngle\":999,\"segments\":-4,\"glow\":7," +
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
    public void TheShiftArrowComesAlittleEarly()
    {
        var r = new SpeedoReading { MaxRpm = 8000f, Rpm = 7000f, Gear = 3, Throttle = 1f };
        Assert.False(SpeedoMath.ShiftUp(r, 0.9f)); // 7,200 is the target.
        r.RpmRate = 1500f; // 300 more in 0.2 s.
        Assert.True(SpeedoMath.ShiftUp(r, 0.9f));
        r.Throttle = 0.5f;
        Assert.False(SpeedoMath.ShiftUp(r, 0.9f));
        r.Throttle = 1f;
        r.Gear = 11; // Neutral.
        Assert.False(SpeedoMath.ShiftUp(r, 0.9f));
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
