using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Measure;
using ForzaPaddock.Core.Speedo.Light;

namespace ForzaPaddock.Core.Tests;

/// <summary>The app's units (Ajustes › Geral › Unidades, 2026-12-21): one choice per kind, kept, and the numbers they write.</summary>
public class UnitsTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    private static UnitChoice Read(string json) =>
        (UnitChoice)new DataContractJsonSerializer(typeof(UnitChoice)).ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;

    [Fact]
    public void ANewPlayerGetsMetric()
    {
        var u = new UnitChoice();
        Assert.Equal("kmh,km,c,bar,cv,nm", u.Key);
        Assert.False(u.InMph);
        Assert.False(u.InMiles);
    }

    [Fact]
    public void AnOlderPlayerKeepsWhatTheSpeedometerShowed()
    {
        // km/h with hp: metric distances and bar, the power kept.
        Assert.Equal("kmh,km,c,bar,hp,nm", UnitChoice.FromSpeedometer("kmh", "hp").Key);
        // mph: miles, feet and psi followed it; the tyres stayed in °C and the torque in N·m.
        Assert.Equal("mph,mi,c,psi,kw,nm", UnitChoice.FromSpeedometer("mph", "kw").Key);
        // Nothing, or something unknown: the defaults.
        Assert.Equal(new UnitChoice().Key, UnitChoice.FromSpeedometer(null, "watts").Key);
    }

    [Fact]
    public void EachKindIsChosenOnItsOwn()
    {
        var u = new UnitChoice();
        Assert.True(u.Set("speed", UnitChoice.Mph));
        Assert.True(u.Set("boost", UnitChoice.Kpa));
        Assert.True(u.Set("torque", UnitChoice.KgfM));
        Assert.False(u.Set("boost", "atm"));
        Assert.False(u.Set("volume", "l"));
        Assert.Equal("mph,km,c,kpa,cv,kgfm", u.Key);
        Assert.Equal(UnitChoice.Kpa, u.Get("boost"));
        foreach (var kind in UnitChoice.Kinds) Assert.Contains(u.Get(kind), UnitChoice.ChoicesOf(kind));
        Assert.Equal("mph,mi,f,psi,hp,lbft", UnitChoice.Imperial().Key);
    }

    [Fact]
    public void AFileWithSomeKindsKeepsTheDefaultsForTheRest()
    {
        var u = Read("{\"speed\":\"mph\",\"temperature\":\"f\"}").Normalised();
        Assert.Equal("mph,km,f,bar,cv,nm", u.Key);
        // A value the app does not know becomes the kind's first choice.
        Assert.Equal("kmh,km,c,bar,cv,nm", Read("{\"speed\":\"knots\",\"boost\":\"\"}").Normalised().Key);
    }

    [Fact]
    public void SpeedsAndPowers()
    {
        Assert.Equal(100f, UnitText.Speed(100f / 3.6f, UnitChoice.Kmh), 2);
        Assert.Equal(62.14f, UnitText.Speed(100f / 3.6f, UnitChoice.Mph), 2);
        Assert.Equal("km/h", UnitText.SpeedLabel(UnitChoice.Kmh));
        Assert.Equal("mph", UnitText.SpeedLabel(UnitChoice.Mph));
        Assert.Equal(100f, UnitText.Power(74_570f, UnitChoice.Hp), 0);
        Assert.Equal(74.57f, UnitText.Power(74_570f, UnitChoice.Kw), 2);
    }

    [Fact]
    public void DistancesAsTheHudWritesThem()
    {
        Assert.Equal("2,4 km", UnitText.Distance(2400f, UnitChoice.Km, Pt));
        Assert.Equal("2.4 km", UnitText.Distance(2400f, UnitChoice.Km));
        Assert.Equal("850 m", UnitText.Distance(847f, UnitChoice.Km, Pt));
        Assert.Equal("1,5 mi", UnitText.Distance(2414f, UnitChoice.Mi, Pt));
        Assert.Equal("490 ft", UnitText.Distance(150f, UnitChoice.Mi));
        Assert.Equal("0 m", UnitText.Distance(float.NaN, UnitChoice.Km));
        Assert.Equal("12 m", UnitText.Near(12f, UnitChoice.Km));
        Assert.Equal("39 ft", UnitText.Near(12f, UnitChoice.Mi));
        Assert.Equal("160 ft", UnitText.Setting(50f, UnitChoice.Mi));
        Assert.Equal(7.7f, UnitText.Long(12.4f, UnitChoice.Mi), 1);
        Assert.Equal(12.4f, UnitText.Long(12.4f, UnitChoice.Km), 3);
    }

    [Fact]
    public void TyreTemperaturesInWholeDegrees()
    {
        Assert.Equal("85", UnitText.Degrees(85f, UnitChoice.Celsius));
        Assert.Equal("60", UnitText.Degrees(59.6f, UnitChoice.Celsius));
        Assert.Equal("185", UnitText.Degrees(85f, UnitChoice.Fahrenheit));
        Assert.Equal("140", UnitText.Degrees(60f, UnitChoice.Fahrenheit));
        Assert.Equal("221", UnitText.Degrees(105f, UnitChoice.Fahrenheit));
        Assert.Equal("°F", UnitText.TemperatureLabel(UnitChoice.Fahrenheit));
    }

    [Fact]
    public void BoostInEachUnit()
    {
        Assert.Equal("1,0", UnitText.BoostNumber(14.5f, UnitChoice.Bar, Pt));
        Assert.Equal("14,5", UnitText.BoostNumber(14.5f, UnitChoice.Psi, Pt));
        Assert.Equal("100", UnitText.BoostNumber(14.5f, UnitChoice.Kpa, Pt));
        Assert.Equal("0.0", UnitText.BoostNumber(-3f, UnitChoice.Bar));
        Assert.Equal("kPa", UnitText.BoostLabel(UnitChoice.Kpa));
        Assert.Equal(0, UnitText.BoostDecimals(UnitChoice.Kpa));
        Assert.Equal(1f, UnitText.BoostFactor(UnitChoice.Psi));
    }

    [Fact]
    public void TorqueInEachUnit()
    {
        Assert.Equal("520", UnitText.TorqueNumber(520f, UnitChoice.Nm, Pt));
        Assert.Equal("384", UnitText.TorqueNumber(520f, UnitChoice.LbFt, Pt));
        Assert.Equal("53,0", UnitText.TorqueNumber(520f, UnitChoice.KgfM, Pt));
        Assert.Equal("lb·ft", UnitText.TorqueLabel(UnitChoice.LbFt));
        Assert.Equal("N·m", UnitText.TorqueLabel("anything"));
    }

    [Fact]
    public void TheLightSpeedometersTakeTheBoostUnitChosen()
    {
        var r = new Speedo.SpeedoReading { MaxRpm = 8000, Rpm = 6000, Gear = 3, Boost = 14.5f, MaxBoost = 20f, Power = 300_000f, PeakPower = 400_000f, Speed = 50 };
        Assert.Equal(100.0, LightFeed.Of(r, 1, new LightUnits(false, "cv", UnitChoice.Kpa)).Boost, 0);
        Assert.Equal(14.5, LightFeed.Of(r, 1, new LightUnits(false, "cv", UnitChoice.Psi)).Boost, 2);
        // Without a boost unit: psi with mph and bar with km/h, as before.
        Assert.Equal(1.0, LightFeed.Of(r, 1, new LightUnits(false, "cv")).Boost, 2);
        Assert.Equal(14.5, LightFeed.Of(r, 1, new LightUnits(true, "cv")).Boost, 2);
    }
}
