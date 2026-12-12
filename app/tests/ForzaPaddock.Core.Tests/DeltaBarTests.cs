using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class DeltaBarTests
{
    [Fact]
    public void DefaultsAreTheOwnersDesign()
    {
        var d = new DeltaBarDesign();
        Assert.Equal(DeltaTop.CarBest, d.Top);
        Assert.Equal(BoxFill.None, d.Box.Fill);
        Assert.Equal(DeltaOutline.Soft, d.Outline);
        Assert.Equal(DeltaFont.Regular, d.Font);
        Assert.Equal(DeltaNumber.Glow, d.Number);
        Assert.Equal(2f, d.range);
        Assert.Equal(2, d.decimals);
        Assert.True(d.showEstimate);
    }

    [Fact]
    public void AnOlderOrHandEditedFileComesBackClean()
    {
        var empty = Json.Read<DeltaBarDesign>("{}")!;
        Assert.Equal(new DeltaBarDesign().slowerColour, empty.slowerColour);
        Assert.True(empty.showNames);

        var bad = Json.Read<DeltaBarDesign>("{\"top\":\"Rivals\",\"range\":4.2,\"decimals\":9,\"light\":\"7\",\"glow\":4,\"fasterColour\":\"lime\",\"slowerColour\":\"#123456\"}")!;
        bad.Clean();
        Assert.Equal(DeltaTop.CarBest, bad.Top);
        Assert.Equal(5f, bad.range);
        Assert.Equal(3, bad.decimals);
        Assert.Equal(DeltaLight.Progressive, bad.Light);
        Assert.Equal(1f, bad.glow);
        Assert.Equal("#FFCAFF02", bad.fasterColour);
        Assert.Equal("#FF123456", bad.slowerColour);

        var box = Json.Read<DeltaBarDesign>("{\"box\":{\"fill\":\"Box\",\"opacity\":7,\"borderWidth\":40,\"corner\":-3}}")!;
        box.Clean();
        Assert.Equal(BoxFill.Box, box.Box.Fill);
        Assert.Equal(1f, box.Box.opacity);
        Assert.Equal(8f, box.Box.borderWidth);
        Assert.Equal(0f, box.Box.corner);
        // Missing box fields keep their defaults.
        Assert.Equal("#FF0E1012", box.Box.colour);
    }

    [Fact]
    public void TheShapeFollowsThePartsShown()
    {
        var d = new DeltaBarDesign();
        // Wider than tall: about 1 to 4.7 with everything shown (the owner found the first one too tall).
        Assert.Equal(160f, d.Height);
        Assert.True(d.Aspect < 0.22f);
        d.top = nameof(DeltaTop.None);
        Assert.Equal(122f, d.Height);
        d.showEstimate = false;
        Assert.Equal(122f, d.Height);
        d.showNames = false;
        Assert.Equal(88f, d.Height);
        Assert.Equal(88f / DeltaBarDesign.Width, d.Aspect);
    }

    [Fact]
    public void ACopyIsApart()
    {
        var d = new DeltaBarDesign();
        var copy = d.Copy();
        copy.fasterColour = "#FF000000";
        DeltaPalette.All[3].ApplyTo(copy);
        Assert.Equal("#FFCAFF02", d.fasterColour);
        Assert.Equal("#FF4FB2FF", copy.fasterColour);
    }

    [Fact]
    public void TheEstimateComesFromTheSessionBestThenTheOthers()
    {
        var state = new DeltaState
        {
            InEvent = true,
            CarBest = new RefGap { Delta = 0.5f, Time = 100f, IsLap = true },
            AnyCar = new RefGap { Delta = 1.5f, Time = 99f, IsLap = true },
            Session = new RefGap { Delta = -0.25f, Time = 101f, IsLap = true },
        };
        var r = DeltaBarReading.From(state, DeltaTop.AnyCar);
        Assert.Same(state.AnyCar, r.Top);
        Assert.Equal(100.75f, r.Estimate!.Value, 3);
        Assert.Null(r.EstimateFrom);

        // First lap of the session: the upper reference gives it.
        state.Session = null;
        r = DeltaBarReading.From(state, DeltaTop.AnyCar);
        Assert.Equal(100.5f, r.Estimate!.Value, 3);
        Assert.Equal(DeltaTop.AnyCar, r.EstimateFrom);

        // No upper half and no session: this car's best.
        r = DeltaBarReading.From(state, DeltaTop.None);
        Assert.Null(r.Top);
        Assert.Equal(100.5f, r.Estimate!.Value, 3);
        Assert.Equal(DeltaTop.CarBest, r.EstimateFrom);

        // A sprint run: the estimate is the finish.
        state.CarBest = new RefGap { Delta = 2f, Time = 180f, IsLap = false };
        r = DeltaBarReading.From(state, DeltaTop.CarBest);
        Assert.False(r.EstimateIsLap);
        Assert.Equal(182f, r.Estimate!.Value, 3);

        Assert.Null(DeltaBarReading.From(new DeltaState { InEvent = true }, DeltaTop.CarBest).Estimate);
    }

    [Fact]
    public void NumbersAreWrittenAsTheBarShowsThem()
    {
        Assert.Equal("−0.73", DeltaText.Gap(-0.734f, 2));
        Assert.Equal("+1.060", DeltaText.Gap(1.06f, 3));
        Assert.Equal("0.00", DeltaText.Gap(-0.004f, 2));
        Assert.Equal("—", DeltaText.Gap(null, 2));
        Assert.True(DeltaText.IsZero(0.0004f, 3));
        Assert.Equal("1:43.120", DeltaText.LapTime(103.12f));
        Assert.Equal("1:00.000", DeltaText.LapTime(59.9998f));
        Assert.Equal("−2", DeltaText.Mark(-2f));
        Assert.Equal("+0.5", DeltaText.Mark(0.5f));
        Assert.Equal("0", DeltaText.Mark(0f));
    }

    [Fact]
    public void NumbersFollowTheAppsLanguageWhenGiven()
    {
        var pt = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
        var en = System.Globalization.CultureInfo.GetCultureInfo("en-GB");
        Assert.Equal("−0,73", DeltaText.Gap(-0.734f, 2, pt));
        Assert.Equal("−0.73", DeltaText.Gap(-0.734f, 2, en));
        Assert.Equal("0,00", DeltaText.Gap(0.001f, 2, pt));
        Assert.Equal("—", DeltaText.Gap(null, 2, pt));
        Assert.Equal("+0,5", DeltaText.Mark(0.5f, pt));
        Assert.Equal("−2", DeltaText.Mark(-2f, pt));
        Assert.Equal("+0.5", DeltaText.Mark(0.5f, en));
    }

    [Fact]
    public void TheDemoLapDriftsBothWaysAndPastTheScale()
    {
        var sessions = new List<float>();
        var uppers = new List<float>();
        for (var t = 0.0; t < DeltaBarDemo.Lap; t += 0.1)
        {
            var r = DeltaBarDemo.At(t, DeltaTop.Previous);
            sessions.Add(r.Session!.Delta);
            uppers.Add(r.Top!.Delta);
            Assert.NotNull(r.Estimate);
        }
        Assert.Contains(sessions, v => v < -0.5f);
        Assert.Contains(sessions, v => v > 0.5f);
        // The previous lap was slower: late in the lap the gap to it goes past the scale.
        Assert.Contains(uppers, v => v < -2f);
        Assert.Equal(DeltaBarDemo.Still(DeltaTop.CarBest).Session!.Delta, DeltaBarDemo.Still(DeltaTop.CarBest).Session!.Delta);
        Assert.Null(DeltaBarDemo.At(3, DeltaTop.None).Top);
        Assert.Null(DeltaBarDemo.At(3, DeltaTop.CarBest, firstLap: true).Session);
    }
}
