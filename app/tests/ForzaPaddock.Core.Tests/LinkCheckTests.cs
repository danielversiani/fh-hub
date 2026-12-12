using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// A car picked on a car list (<see cref="CarLinkSource.Pick"/>, and the card alone, <see cref="CarLinkSource.Card"/>),
/// guesses the player's own laps contradict (<see cref="LinkCheck"/>) and the clean-up to version 3 (2026-12-12).
/// Made-up cars and numbers.
/// </summary>
public class LinkCheckTests
{
    private const int C = 1, B = 2, A = 3, S1 = 4, S2 = 5, X = 7;

    /// <summary>A number's laps by class: one lap for each class given (a class given twice is two laps).</summary>
    private static int[] Classes(params int[] classes)
    {
        var laps = new Dictionary<int, int[]>();
        foreach (var c in classes) LinkCheck.Count(laps, 1, c);
        return laps.TryGetValue(1, out var counts) ? counts : new int[LinkCheck.Classes];
    }

    /// <summary>car-s2: stock S2, built S1 on the site; car-down: stock S2 with a site tune in A; car-bare: stock S1, no site tune; car-old: no stock class.</summary>
    private static TuneCatalog Catalog()
    {
        var catalog = new TuneCatalog();
        catalog.cars.Add(new CatalogCar { id = "car-s2", name = "Car S2", year = 2017, make = "Make", model = "S2", cls = "S2", pi = 835 });
        catalog.cars.Add(new CatalogCar { id = "car-down", name = "Car Down", year = 2014, make = "Make", model = "Down", cls = "S2", pi = 880 });
        catalog.cars.Add(new CatalogCar { id = "car-bare", name = "Car Bare", year = 2010, make = "Make", model = "Bare", cls = "S1", pi = 760 });
        catalog.cars.Add(new CatalogCar { id = "car-old", name = "Car Old", year = 2000, make = "Make", model = "Old" });
        catalog.cars.Add(new CatalogCar { id = "car-a", name = "Car A", year = 2001, make = "Make", model = "A", cls = "A", pi = 700 });
        catalog.tunes.Add(new CatalogTune { id = "t1", car = "car-s2", name = "Grip S1", tunerName = "TunerA", cls = "S1" });
        catalog.tunes.Add(new CatalogTune { id = "t2", car = "car-down", name = "Grip A", tunerName = "TunerA", cls = "A" });
        catalog.tunes.Add(new CatalogTune { id = "t3", car = "car-a", name = "Road A", tunerName = "TunerB", cls = "A" });
        return catalog;
    }

    private static LinkCheck Check(params (int ordinal, int[] classes)[] driven) =>
        new LinkCheck(Catalog(), driven.ToDictionary(d => d.ordinal, d => d.classes));

    [Fact]
    public void AGuessIsDoubtfulBelowTheStockClassAndEverySiteBuild()
    {
        var catalog = Catalog();
        CatalogCar Car(string id) => catalog.cars.Single(c => c.id == id);
        // A stock S2 car the site builds in S1, driven only or mostly in A: not that car.
        Assert.True(LinkCheck.Doubtful(Car("car-s2"), Classes(A), catalog));
        Assert.True(LinkCheck.Doubtful(Car("car-s2"), Classes(A, A, S1), catalog));
        // Most of the laps, not one (review of 2026-12-12): built down once for an event, or half and half.
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(A, S1, S1, S1, S1), catalog));
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(A, S1), catalog));
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(S1), catalog));
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(S2), catalog));
        // Upgrades are always possible.
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(X), catalog));
        // A downgrade the site's own tunes list (FH6 lets cars go far below stock).
        Assert.False(LinkCheck.Doubtful(Car("car-down"), Classes(A), catalog));
        Assert.True(LinkCheck.Doubtful(Car("car-down"), Classes(B), catalog));
        // No site tune: one class below stock is allowed, two are not.
        Assert.False(LinkCheck.Doubtful(Car("car-bare"), Classes(A), catalog));
        Assert.True(LinkCheck.Doubtful(Car("car-bare"), Classes(B), catalog));
        // No stock class (an old copy of the site's data), or no lap: never.
        Assert.False(LinkCheck.Doubtful(Car("car-old"), Classes(0), catalog));
        Assert.False(LinkCheck.Doubtful(Car("car-s2"), Classes(), catalog));
        // By number.
        var check = Check((77, Classes(A, A, S1)));
        Assert.True(check.Doubtful(77, "car-s2"));
        Assert.Equal("A 2, S1 1", LinkCheck.Describe(check.LapsOf(77)));
        Assert.Equal("", LinkCheck.Describe(check.LapsOf(413)));
        Assert.False(check.Doubtful(413, "car-s2"));
        Assert.False(check.Doubtful(77, "car-unknown"));
        Assert.Equal(-1, LinkCheck.Rank("Z"));
        Assert.Equal(S2, LinkCheck.Rank("S2"));
    }

    [Fact]
    public void TheSaveDoesNotGuessACarTheLapsContradict()
    {
        var saved = new[] { new SavedTune { Folder = "Tuning_77_1", Ordinal = 77, Name = "Grip S1", Creator = "TunerA", WrittenAt = new DateTime(2026, 12, 1) } };
        var ordinals = new CarOrdinals();
        Assert.False(ordinals.LearnFromSave(saved, Catalog(), Check((77, Classes(A)))));
        Assert.Null(ordinals.CarOf(77));
        // Driven in S1 it fits.
        Assert.True(ordinals.LearnFromSave(saved, Catalog(), Check((77, Classes(S1)))));
        Assert.Equal("car-s2", ordinals.CarOf(77));
    }

    /// <summary>
    /// A file of version 2: a legacy link the laps contradict, a proof of the same kind of car, a save guess
    /// that fits, a save guess the laps contradict and a legacy link with one downgraded lap.
    /// </summary>
    private static string Version2File() =>
        "{\"version\":2,\"cars\":[" +
        "{\"Key\":\"77\",\"Value\":\"car-s2\"}," +
        "{\"Key\":\"500\",\"Value\":\"car-down\"}," +
        "{\"Key\":\"600\",\"Value\":\"car-bare\"}," +
        "{\"Key\":\"700\",\"Value\":\"car-a\"}," +
        "{\"Key\":\"800\",\"Value\":\"car-s2\"}" +
        "],\"sources\":[" +
        "{\"Key\":\"77\",\"Value\":\"legacy\"}," +
        "{\"Key\":\"500\",\"Value\":\"screen\"}," +
        "{\"Key\":\"600\",\"Value\":\"save\"}," +
        "{\"Key\":\"700\",\"Value\":\"save\"}," +
        "{\"Key\":\"800\",\"Value\":\"legacy\"}" +
        "],\"blocked\":[]}";

    [Fact]
    public void TheCleanUpToVersion3DropsOnlyContradictedGuesses()
    {
        var ordinals = Json.Read<CarOrdinals>(Version2File())!;
        Assert.Equal(2, ordinals.version);
        Assert.True(ordinals.NeedsCleanUp);
        Assert.Equal(CarOrdinals.Version2FileName, CarOrdinals.BackupName(ordinals.version));
        // Before the laps are listed, it waits.
        Assert.False(ordinals.CleanUp(Array.Empty<SavedTune>(), Catalog(), check: null, saveRead: false));
        Assert.Equal(2, ordinals.version);

        var check = Check((77, Classes(A)), (500, Classes(B)), (600, Classes(A)), (700, Classes(C, C, A)), (800, Classes(A, S1, S1)));
        Assert.True(check.Doubtful(700, "car-a"));
        var dropped = new List<CarLink>();
        Assert.True(ordinals.CleanUp(Array.Empty<SavedTune>(), Catalog(), check, saveRead: false, dropped));
        Assert.Equal(CarOrdinals.CurrentVersion, ordinals.version);
        Assert.False(ordinals.NeedsCleanUp);
        Assert.Null(CarOrdinals.BackupName(ordinals.version));
        // The legacy guess went, and is not blocked: a proof may still make it.
        Assert.Equal(new[] { 77 }, dropped.Select(l => l.Ordinal));
        Assert.Null(ordinals.CarOf(77));
        Assert.False(ordinals.IsBlocked(77, "car-s2"));
        // A proof stays, whatever the laps; a guess that fits stays.
        Assert.Equal("car-down", ordinals.CarOf(500));
        Assert.Equal("car-bare", ordinals.CarOf(600));
        // A save guess stays even when the laps contradict it (review of 2026-12-12): the guessing would never make it again.
        Assert.Equal("car-a", ordinals.CarOf(700));
        // One downgraded lap among others is no contradiction.
        Assert.Equal("car-s2", ordinals.CarOf(800));
        // Once.
        Assert.False(ordinals.CleanUp(Array.Empty<SavedTune>(), Catalog(), check, saveRead: false));
    }

    [Fact]
    public void AVersion1FileRunsBothStepsInOrder()
    {
        var ordinals = Json.Read<CarOrdinals>("{\"cars\":[{\"Key\":\"77\",\"Value\":\"car-s2\"},{\"Key\":\"7\",\"Value\":\"car-a\"}]}")!;
        Assert.Equal(CarOrdinals.OldFileName, CarOrdinals.BackupName(ordinals.version));
        var check = Check((77, Classes(A)), (7, Classes(A)));
        // Without the save, neither step runs (the first needs it).
        Assert.False(ordinals.CleanUp(Array.Empty<SavedTune>(), Catalog(), check, saveRead: false));
        Assert.True(ordinals.CleanUp(Array.Empty<SavedTune>(), Catalog(), check));
        Assert.Equal(CarOrdinals.CurrentVersion, ordinals.version);
        Assert.Null(ordinals.CarOf(77));
        Assert.Equal("car-a", ordinals.CarOf(7));
        Assert.Equal(CarLinkSource.Legacy, ordinals.SourceOf(7));
    }

    [Fact]
    public void APickReplacesOnlyWhatHasLessProof()
    {
        var ordinals = new CarOrdinals();
        // An empty number.
        Assert.True(ordinals.Learn(1, "car-a", CarLinkSource.Pick));
        Assert.Equal(CarLinkSource.Pick, ordinals.SourceOf(1));
        Assert.True(ordinals.IsConfirmed(1));
        // A legacy link has no proof.
        ordinals.cars["2"] = "car-s2";
        ordinals.sources["2"] = CarLinkSource.Legacy;
        Assert.True(ordinals.Learn(2, "car-down", CarLinkSource.Pick));
        Assert.Equal("car-down", ordinals.CarOf(2));
        // A save guess and driving off only when the top bar named the same car.
        Assert.True(ordinals.Learn(3, "car-bare", CarLinkSource.Save));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(3, "car-old", CarLinkSource.Pick, false, out var holder));
        Assert.Equal(3, holder);
        Assert.False(ordinals.Learn(3, "car-old", CarLinkSource.Pick));
        Assert.True(ordinals.Learn(3, "car-old", CarLinkSource.Pick, agreed: true));
        // Never another proof, agreed or not.
        Assert.True(ordinals.Learn(4, "car-s2", CarLinkSource.Screen));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(4, "car-bare", CarLinkSource.Pick, true, out _));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(1, "car-bare", CarLinkSource.Pick, true, out _));
        Assert.True(ordinals.Choose(5, "car-bare"));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(5, "car-s2", CarLinkSource.Pick, true, out _));
        // The same car: a pick upgrades driving off, and is old news after the tunes screen.
        Assert.True(ordinals.Learn(6, "car-x", CarLinkSource.Drive));
        Assert.True(ordinals.Learn(6, "car-x", CarLinkSource.Pick));
        Assert.Equal(CarLinkSource.Pick, ordinals.SourceOf(6));
        Assert.Equal(LinkRefusal.Known, ordinals.Refusal(4, "car-s2", CarLinkSource.Pick, false, out _));
        // A pair the player rejected.
        Assert.True(ordinals.Forget(6));
        Assert.Equal(LinkRefusal.Blocked, ordinals.Refusal(6, "car-x", CarLinkSource.Pick, true, out _));
    }

    [Fact]
    public void APickTakesACarFromAnotherNumberOnlyWithoutProof()
    {
        var ordinals = new CarOrdinals();
        ordinals.cars["10"] = "car-a";
        ordinals.sources["10"] = CarLinkSource.Legacy;
        Assert.True(ordinals.Learn(11, "car-a", CarLinkSource.Pick));
        Assert.Null(ordinals.CarOf(10));

        Assert.True(ordinals.Learn(20, "car-s2", CarLinkSource.Save));
        Assert.Equal(LinkRefusal.CarElsewhere, ordinals.Refusal(21, "car-s2", CarLinkSource.Pick, false, out var holder));
        Assert.Equal(20, holder);
        Assert.True(ordinals.Learn(21, "car-s2", CarLinkSource.Pick, agreed: true));
        Assert.Null(ordinals.CarOf(20));

        // A pick never moves a car another pick proved.
        Assert.Equal(LinkRefusal.CarElsewhere, ordinals.Refusal(30, "car-a", CarLinkSource.Pick, true, out holder));
        Assert.Equal(11, holder);
    }

    [Fact]
    public void TheCardAloneIsAGuessThatNeverMovesACar()
    {
        // One look at the card (review of 2026-12-12): the player may have moved and picked between two looks.
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.Learn(1, "car-a", CarLinkSource.Card));
        Assert.Equal(CarLinkSource.Card, ordinals.SourceOf(1));
        Assert.False(ordinals.IsConfirmed(1));
        Assert.True(CarLinkSource.IsGuess(CarLinkSource.Card));
        // It fills in for a legacy link of this number, and nothing else.
        ordinals.cars["2"] = "car-s2";
        ordinals.sources["2"] = CarLinkSource.Legacy;
        Assert.True(ordinals.Learn(2, "car-down", CarLinkSource.Card));
        Assert.True(ordinals.Learn(3, "car-bare", CarLinkSource.Save));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(3, "car-old", CarLinkSource.Card, false, out _));
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(1, "car-old", CarLinkSource.Card, false, out _));
        // It never takes a car from another number, even a legacy one: the player settles that.
        ordinals.cars["4"] = "car-old";
        ordinals.sources["4"] = CarLinkSource.Legacy;
        Assert.Equal(LinkRefusal.CarElsewhere, ordinals.Refusal(5, "car-old", CarLinkSource.Card, false, out var holder));
        Assert.Equal(4, holder);
        // The same car: a save guess becomes the card, which driving off makes a proof.
        Assert.True(ordinals.Learn(3, "car-bare", CarLinkSource.Card));
        Assert.Equal(CarLinkSource.Card, ordinals.SourceOf(3));
        Assert.True(ordinals.Learn(3, "car-bare", CarLinkSource.Drive));
        Assert.True(ordinals.IsConfirmed(3));
        // A proof replaces it: the card and the top bar together, the tunes screen.
        Assert.True(ordinals.Learn(1, "car-x", CarLinkSource.Pick, agreed: true));
        Assert.Equal(CarLinkSource.Pick, ordinals.SourceOf(1));
        Assert.Null(ordinals.Refusal(2, "car-y", CarLinkSource.Screen, false, out _));
        // Driving off with the top bar alone changes no other car, as for any link.
        Assert.Equal(LinkRefusal.NumberTaken, ordinals.Refusal(2, "car-y", CarLinkSource.Drive, false, out _));
    }

    [Fact]
    public void TheTunesScreenCorrectsACardPickedBetweenTwoLooks()
    {
        // The look saw car-a, the player moved to car-b and picked it before the next look: number 200 (car-b)
        // was linked to car-a from the card alone. car-b's tunes screen shows a tune downloaded under 200.
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.Learn(200, "car-a", CarLinkSource.Card));
        var saved = new[] { new SavedTune { Folder = "Tuning_200_1", Ordinal = 200, Name = "Grip B", Creator = "TunerC", WrittenAt = new DateTime(2026, 12, 1) } };
        Assert.True(ordinals.LearnFromTuneScreen(saved, "car-b", "Grip B", "TunerC", new DateTime(2026, 12, 12)));
        Assert.Equal("car-b", ordinals.CarOf(200));
        Assert.Equal(CarLinkSource.Screen, ordinals.SourceOf(200));
    }

    [Fact]
    public void ThePickSourceRanksAndRoundTrips()
    {
        Assert.True(CarLinkSource.Strength(CarLinkSource.Manual) > CarLinkSource.Strength(CarLinkSource.Screen));
        Assert.True(CarLinkSource.Strength(CarLinkSource.Screen) > CarLinkSource.Strength(CarLinkSource.Pick));
        Assert.True(CarLinkSource.Strength(CarLinkSource.Pick) > CarLinkSource.Strength(CarLinkSource.Drive));
        Assert.True(CarLinkSource.Strength(CarLinkSource.Drive) > CarLinkSource.Strength(CarLinkSource.Card));
        Assert.True(CarLinkSource.Strength(CarLinkSource.Card) > CarLinkSource.Strength(CarLinkSource.Save));
        Assert.True(CarLinkSource.Strength(CarLinkSource.Save) > CarLinkSource.Strength(CarLinkSource.Legacy));
        Assert.True(CarLinkSource.IsGuess(CarLinkSource.Save));
        Assert.True(CarLinkSource.IsGuess(CarLinkSource.Legacy));
        Assert.False(CarLinkSource.IsGuess(CarLinkSource.Pick));

        var ordinals = new CarOrdinals();
        ordinals.Learn(9, "car-a", CarLinkSource.Pick);
        ordinals.Learn(10, "car-s2", CarLinkSource.Card);
        var back = Json.Read<CarOrdinals>(Json.Write(ordinals))!;
        Assert.Equal(CarLinkSource.Pick, back.SourceOf(9));
        Assert.Equal(CarLinkSource.Card, back.SourceOf(10));
        Assert.Equal(CarOrdinals.CurrentVersion, back.version);
    }

    [Fact]
    public void TheSitesCarsCarryTheirStockClass()
    {
        var catalog = Json.Read<TuneCatalog>("{\"cars\":[{\"id\":\"car-s2\",\"name\":\"Car S2\",\"year\":2017,\"make\":\"Make\",\"model\":\"S2\",\"cls\":\"S2\",\"pi\":835},{\"id\":\"car-old\",\"name\":\"Car Old\"}],\"tunes\":[]}")!;
        Assert.Equal("S2", catalog.cars[0].cls);
        Assert.Equal(835, catalog.cars[0].pi);
        Assert.Null(catalog.cars[1].cls);
        Assert.Equal(0, catalog.cars[1].pi);
    }
}
