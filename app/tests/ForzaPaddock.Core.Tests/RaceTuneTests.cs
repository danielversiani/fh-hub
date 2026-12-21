using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Races;

namespace ForzaPaddock.Core.Tests;

/// <summary>The line "the tune … serves" of the races card (the demo of 2026-12-19): made-up tunes and tuners.</summary>
public sealed class RaceTuneTests
{
    private static readonly TuneCatalog Catalog = new TuneCatalog
    {
        cars = { new CatalogCar { id = "car-1", name = "2021 Maker One" } },
        tunes =
        {
            new CatalogTune { id = "a", car = "car-1", name = "Grip One", tunerName = "Tunador 1", cls = "A", surface = "road", tier = "meta", score = 9 },
            new CatalogTune { id = "b", car = "car-1", name = "Slow Corners", tunerName = "Tunador 2", cls = "A", surface = "road", score = 5 },
            new CatalogTune { id = "c", car = "car-1", name = "Mud Two", tunerName = "Tunador 1", cls = "A", surface = "dirt", score = 5 },
            new CatalogTune { id = "d", car = "car-1", name = "Big Speed", tunerName = "Tunador 2", cls = "S1", surface = null, score = 5 },
        },
    };

    private static string Of(string? car, SavedTune? applied, string? cls, RaceSurface surface)
    {
        var tune = RaceTune.Of(Catalog, car, applied, cls, surface);
        return tune == null ? "" : tune.Name + (tune.OnCar ? " (on the car)" : "");
    }

    private static SavedTune Saved(string name, string creator) => new SavedTune { Ordinal = 1, Name = name, Creator = creator };

    [Fact]
    public void The_tune_on_the_car_when_it_fits_else_the_sites_first_that_does()
    {
        Assert.Equal("Slow Corners (on the car)", Of("car-1", Saved("Slow Corners", "Tunador 2"), "A", RaceSurface.Asphalt));
        Assert.Equal("Grip One", Of("car-1", Saved("Mud Two", "Tunador 1"), "A", RaceSurface.Asphalt));
        Assert.Equal("Grip One", Of("car-1", Saved("My own", "Someone"), "A", RaceSurface.Asphalt));
        Assert.Equal("Grip One", Of("car-1", null, "A", RaceSurface.Asphalt));
        Assert.Equal("Mud Two (on the car)", Of("car-1", Saved("Mud Two", "Tunador 1"), "A", RaceSurface.Dirt));
        // A tune with no surface is a road one, as the tunes box says.
        Assert.Equal("Big Speed", Of("car-1", null, "S1", RaceSurface.Asphalt));
    }

    [Fact]
    public void Nothing_when_none_fits_or_something_is_not_known()
    {
        Assert.Equal("", Of("car-1", null, "A", RaceSurface.CrossCountry));
        Assert.Equal("", Of("car-1", null, "B", RaceSurface.Asphalt));
        Assert.Equal("", Of("car-1", null, null, RaceSurface.Asphalt));
        Assert.Equal("", Of("car-1", null, "A", RaceSurface.Unknown));
        Assert.Equal("", Of("car-2", null, "A", RaceSurface.Asphalt));
        Assert.Equal("", Of(null, null, "A", RaceSurface.Asphalt));
        Assert.Null(RaceTune.Of(null, "car-1", null, "A", RaceSurface.Asphalt));
    }
}
