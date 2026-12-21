using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Tests;

public class CarInfoTests
{
    private static TuneCatalog Catalog() => new TuneCatalog
    {
        cars = { new CatalogCar { id = "1987-fiat-panda", name = "FIAT Panda", year = 1987, make = "FIAT", model = "Panda" } },
        tunes =
        {
            new CatalogTune { id = "t1", car = "1987-fiat-panda", name = "Rally Dirt Build", tuner = "someone", tunerName = "Some Tuner", code = "123 456 789" },
        },
    };

    private static SavedTune Saved(int ordinal, string name, string creator, int minutesAgo) => new SavedTune
    {
        Ordinal = ordinal,
        Name = name,
        Creator = creator,
        SavedAt = new DateTime(2026, 11, 1),
        WrittenAt = new DateTime(2026, 11, 28, 12, 0, 0).AddMinutes(-minutesAgo),
    };

    private static GarageView View(IReadOnlyList<SavedTune> saved, int? ordinal = 2177)
    {
        var ordinals = new CarOrdinals();
        if (ordinal.HasValue) ordinals.Choose(ordinal.Value, "1987-fiat-panda");
        return new GarageView(saved, ordinals, new CarNotes(), saveFound: true);
    }

    [Fact]
    public void NamesTheCarWithItsYearAndTheTuneLastWritten()
    {
        var saved = new[] { Saved(2177, "Old Road Tune", "Other", 60), Saved(2177, "Rally Dirt Build", "Some Tuner", 5), Saved(999, "Elsewhere", "X", 1) };
        var info = CarInfo.Build(2177, View(saved), Catalog());
        Assert.Equal("1987 FIAT Panda", info.Name);
        Assert.Equal(CarLinkSource.Manual, info.Source);
        Assert.Equal("Rally Dirt Build", info.TuneName);
        Assert.Equal("Some Tuner", info.TuneCreator);
        Assert.True(info.TuneListed);
        Assert.Equal("123 456 789", info.TuneCode);
    }

    [Fact]
    public void KeepsTheTuneWithoutACodeWhenTheSiteDoesNotListIt()
    {
        var info = CarInfo.Build(2177, View(new[] { Saved(2177, "My Own Tune", "Me", 1) }), Catalog());
        Assert.Equal("My Own Tune", info.TuneName);
        Assert.False(info.TuneListed);
        Assert.Null(info.TuneCode);
    }

    [Fact]
    public void HasNoNameUntilTheNumberIsLearned()
    {
        var info = CarInfo.Build(2177, View(new SavedTune[0], ordinal: null), Catalog());
        Assert.Null(info.Name);
        Assert.Null(info.TuneName);
        Assert.True(info.SaveFound);
    }

    [Fact]
    public void DoesNotRepeatTheYear()
    {
        Assert.Equal("1987 FIAT Panda", CarInfo.WithYear(new CatalogCar { name = "1987 FIAT Panda", year = 1987 }));
        Assert.Equal("1987 FIAT Panda", CarInfo.WithYear(new CatalogCar { name = "FIAT Panda", year = 1987 }));
    }
}
