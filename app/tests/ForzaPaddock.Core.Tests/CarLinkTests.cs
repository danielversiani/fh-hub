using System.Runtime.Serialization;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Which car each game number is (2026-12-11): strict tune names, where each link came from, the
/// tunes screen correcting guesses, the player's choice and the one-time clean-up of old files.
/// Creators are made up.
/// </summary>
public class CarLinkTests
{
    private const string Handling = "Road Handling 54.8 Shira Clean (buffed meta)";
    private const string Allround = "Road Allround 54.3 Shira Clean (buffed meta)";
    private const string Shared = "Road Allround 55.1 Shira Clean";

    private static readonly DateTime Now = new DateTime(2026, 12, 11, 20, 0, 0);

    private static SavedTune Saved(int ordinal, string name, string creator, DateTime? written = null) =>
        new SavedTune { Folder = "Tuning_" + ordinal + "_20261201000000", Ordinal = ordinal, Name = name, Creator = creator, WrittenAt = written ?? Now.AddDays(-3) };

    private static TuneCatalog Catalog(params (string car, string name, string creator)[] tunes)
    {
        var catalog = new TuneCatalog();
        foreach (var id in new[] { "1993-schuppan-962cr", "2014-porsche-918-spyder", "2013-mclaren-p1", "car-a", "car-b", "car-c", "car-d" })
            catalog.cars.Add(new CatalogCar { id = id, name = id, year = 2000, make = "Make", model = id });
        foreach (var (car, name, creator) in tunes)
            catalog.tunes.Add(new CatalogTune { id = car + "-" + name, car = car, name = name, tunerName = creator });
        return catalog;
    }

    [Fact]
    public void TemplateNamesOfOneCreatorOnDifferentCarsAreNotTheSameTune()
    {
        Assert.False(TuneNames.SameTune(Handling, Allround));
        // The OCR reads a comma; the tune is still its own.
        Assert.True(TuneNames.SameTune("Road Handling 54,8 Shira Clean (buffed meta)", Handling));
        Assert.True(TuneNames.SameTune("0:54.8 Grip", "0:54,8 grip"));
        Assert.False(TuneNames.SameTune("Grip V1.1", "Grip V1.2"));
        Assert.False(TuneNames.SameTune("Grip 54.8", "Grip 54 8 extra"));
        // A sheet that fixed a typo is the same tune.
        Assert.True(TuneNames.SameTune("Murci finally useable in a game? Wow.", "Murci finally usable in a game? Wow."));
        Assert.False(TuneNames.SameTune("", ""));

        // The owner's case (2026-12-11), with made-up creators: his car is not on the site, a tune of
        // the same template by the same creator is, on another car. No guess.
        var catalog = Catalog(("1993-schuppan-962cr", Allround, "TunerA"));
        var save = new[] { Saved(2290, Handling, "TunerA") };
        var ordinals = new CarOrdinals();
        Assert.False(ordinals.LearnFromSave(save, catalog));
        Assert.Null(ordinals.CarOf(2290));
        // The tunes screen of his car shows that tune: now its number is known for sure.
        Assert.True(ordinals.LearnFromTuneScreen(save, "2014-porsche-918-spyder", "Road Handling 54,8 Shira Clean (buffed meta)", "TunerA", Now, catalog));
        Assert.Equal("2014-porsche-918-spyder", ordinals.CarOf(2290));
        Assert.Equal(CarLinkSource.Screen, ordinals.SourceOf(2290));
    }

    [Fact]
    public void AnotherWordOrClassLetterIsAnotherTune()
    {
        // Tuners name tunes by template: the class, the surface or the style is the only difference.
        Assert.False(TuneNames.SameTune("A Road - Allround Meta", "B Road - Allround Meta"));
        Assert.False(TuneNames.SameTune("A Road - Allround Meta", "A Dirt - Allround Meta"));
        Assert.False(TuneNames.SameTune("Road Handling 55.1 Shira Clean (buffed meta)", "Road Allround 55.1 Shira Clean (buffed meta)"));
        Assert.False(TuneNames.SameTune("Road Allround Shira Clean", "Road Handling Shira Clean"));
        Assert.False(TuneNames.SameTune("S1 Road - Grip", "S2 Road - Grip"));
        // A word more or less, or a short word changed, is another tune too.
        Assert.False(TuneNames.SameTune("Road Allround Meta", "Road Allround Meta Buffed"));
        Assert.False(TuneNames.SameTune("Grip Tune", "Drip Tune"));
        // A slip of a letter, and spaces the OCR lost, are the same tune.
        Assert.True(TuneNames.SameTune("Road Allround Shira Clean", "Road Allround ShiraClean"));
        Assert.True(TuneNames.SameTune("Road Allround Shira Clean", "Road Allrouhd Shira Clean"));
        Assert.True(TuneNames.SameTune("A Road - Allround Meta", "a road allround meta"));

        // A site tune of one class does not prove a car for a saved tune of another.
        var catalog = Catalog(("car-a", "A Road - Allround Meta", "TunerK"));
        Assert.Empty(CarOrdinals.SaveGuesses(new[] { Saved(500, "B Road - Allround Meta", "TunerK") }, catalog));
        Assert.Single(CarOrdinals.SaveGuesses(new[] { Saved(500, "A Road - Allround Meta", "TunerK") }, catalog));
    }

    [Fact]
    public void TheTunesScreenNeverUndoesAProof()
    {
        // (1) The tune shown is saved only under another car's proven number: a tune of this car with the
        // same name, only browsed. Nothing changes.
        var only = new[] { Saved(100, Shared, "TunerK") };
        var browsed = new CarOrdinals();
        Assert.True(browsed.Learn(100, "car-a", CarLinkSource.Drive));
        Assert.True(browsed.Learn(200, "car-b", CarLinkSource.Drive));
        Assert.False(browsed.LearnFromTuneScreen(only, "car-b", Shared, "TunerK", Now));
        Assert.Equal("car-a", browsed.CarOf(100));
        Assert.Equal("car-b", browsed.CarOf(200));
        // Nor does it take this car from its proven number when that number has another link only.
        var unproven = new CarOrdinals();
        Assert.True(unproven.Learn(100, "car-a", CarLinkSource.Screen));
        Assert.False(unproven.LearnFromTuneScreen(only, "car-b", Shared, "TunerK", Now));
        Assert.Equal("car-a", unproven.CarOf(100));

        // (2) The tune was just applied on another car (its container is the fresh one): this car's own
        // number is confirmed, the other car keeps its own.
        var applied = new[] { Saved(100, Shared, "TunerK", Now.AddSeconds(-60)), Saved(200, Shared, "TunerK") };
        var both = new CarOrdinals();
        Assert.True(both.Learn(100, "car-a", CarLinkSource.Drive));
        Assert.True(both.Learn(200, "car-b", CarLinkSource.Drive));
        Assert.True(both.LearnFromTuneScreen(applied, "car-b", Shared, "TunerK", Now));
        Assert.Equal("car-a", both.CarOf(100));
        Assert.Equal(CarLinkSource.Drive, both.SourceOf(100));
        Assert.Equal("car-b", both.CarOf(200));
        Assert.Equal(CarLinkSource.Screen, both.SourceOf(200));
        // This car not known yet: the number proven to be the other car is left out, the one left is this car.
        var one = new CarOrdinals();
        Assert.True(one.Learn(100, "car-a", CarLinkSource.Drive));
        Assert.True(one.LearnFromTuneScreen(applied, "car-b", Shared, "TunerK", Now));
        Assert.Equal("car-a", one.CarOf(100));
        Assert.Equal("car-b", one.CarOf(200));

        // (3) The shared tune is on a car proven by the screen and on a guess the site backs with that very
        // tune (the container is that car's own copy): a third car's screen links neither.
        var catalog = Catalog(("car-b", Shared, "TunerK"));
        var shared = new[] { Saved(100, Shared, "TunerK"), Saved(200, Shared, "TunerK") };
        var third = new CarOrdinals();
        Assert.True(third.Learn(100, "car-a", CarLinkSource.Screen));
        third.cars["200"] = "car-b";
        Assert.False(third.LearnFromTuneScreen(shared, "car-c", Shared, "TunerK", Now, catalog));
        Assert.Equal("car-b", third.CarOf(200));
        Assert.Equal(CarLinkSource.Legacy, third.SourceOf(200));
        // A car whose number is proven is never moved by the screen, even to a container just written.
        var moved = new CarOrdinals();
        Assert.True(moved.Learn(300, "car-c", CarLinkSource.Screen));
        Assert.False(moved.LearnFromTuneScreen(new[] { Saved(400, "Grip 1", "TunerK", Now.AddSeconds(-5)) }, "car-c", "Grip 1", "TunerK", Now));
        Assert.Equal("car-c", moved.CarOf(300));
        Assert.Null(moved.CarOf(400));
        // Driving off with the top bar and the card agreeing, or the player, still move it.
        Assert.True(moved.Learn(400, "car-c", CarLinkSource.Drive, agreed: true));
        Assert.Null(moved.CarOf(300));

        // The rule itself: the screen replaces guesses only.
        var rule = new CarOrdinals();
        Assert.True(rule.Learn(50, "car-a", CarLinkSource.Drive));
        Assert.False(rule.Learn(50, "car-b", CarLinkSource.Screen));
        Assert.False(rule.Learn(51, "car-a", CarLinkSource.Screen));
        Assert.True(rule.Learn(50, "car-a", CarLinkSource.Screen));
    }

    [Fact]
    public void TheCardChosenBeforeIsAHintThatTeachesNothing()
    {
        var catalog = new TuneCatalog();
        catalog.cars.Add(new CatalogCar { id = "2008-make-one", name = "2008 Make One", year = 2008, make = "Make", model = "One" });
        catalog.cars.Add(new CatalogCar { id = "2008-make-two", name = "2008 Make Two", year = 2008, make = "Make", model = "Two" });
        var info = new ScreenInfo { Kind = ScreenKind.Tunes, CarYear = 2008, CarText = "MAKE", ModelMissing = true, TuneName = "Grip 1", TuneCreator = "TunerA", ChosenCar = "2008-make-two" };
        var context = ScreenContext.Build(info, catalog);
        Assert.Equal("2008-make-two", context.Car?.id);
        Assert.True(context.CarFromHint);
        // Read on screen, the car is no hint.
        var read = ScreenContext.Build(new ScreenInfo { Kind = ScreenKind.Tunes, CarYear = 2008, CarText = "MAKE TWO" }, catalog);
        Assert.Equal("2008-make-two", read.Car?.id);
        Assert.False(read.CarFromHint);
    }

    [Fact]
    public void ANameOnTwoNumbersOrOnTwoCarsGivesNoGuess()
    {
        var catalog = Catalog(("2013-mclaren-p1", Shared, "TunerA"), ("car-a", "Grip 1", "TunerB"), ("car-b", "Grip 1", "TunerB"));
        // The same tune downloaded on two cars.
        var save = new[] { Saved(100, Shared, "TunerA"), Saved(200, Shared, "TunerA") };
        Assert.Empty(CarOrdinals.SaveGuesses(save, catalog));
        Assert.False(new CarOrdinals().LearnFromSave(save, catalog));
        // One number with a tune the site lists on two cars.
        Assert.Empty(CarOrdinals.SaveGuesses(new[] { Saved(300, "Grip 1", "TunerB") }, catalog));
        // Alone, it is a guess, and only a guess.
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.LearnFromSave(new[] { Saved(100, Shared, "TunerA") }, catalog));
        Assert.Equal("2013-mclaren-p1", ordinals.CarOf(100));
        Assert.Equal(CarLinkSource.Save, ordinals.SourceOf(100));
        Assert.False(ordinals.IsConfirmed(100));
    }

    [Fact]
    public void TheTunesScreenReplacesAGuess()
    {
        var save = new[] { Saved(2290, Handling, "TunerA") };
        // A link from before 2026-12-11: no source.
        var legacy = new CarOrdinals();
        legacy.cars["2290"] = "1993-schuppan-962cr";
        Assert.Equal(CarLinkSource.Legacy, legacy.SourceOf(2290));
        Assert.True(legacy.LearnFromTuneScreen(save, "2014-porsche-918-spyder", Handling, "TunerA", Now));
        Assert.Equal("2014-porsche-918-spyder", legacy.CarOf(2290));

        var guessed = new CarOrdinals();
        Assert.True(guessed.Learn(2290, "1993-schuppan-962cr", CarLinkSource.Save));
        Assert.True(guessed.LearnFromTuneScreen(save, "2014-porsche-918-spyder", Handling, "TunerA", Now));
        Assert.Equal(CarLinkSource.Screen, guessed.SourceOf(2290));
        // The screen does not replace the screen.
        Assert.False(guessed.LearnFromTuneScreen(save, "1993-schuppan-962cr", Handling, "TunerA", Now));
    }

    [Fact]
    public void WithSeveralNumbersTheContainerJustRewrittenDecides()
    {
        // The same tune on two cars; applying it on this one rewrote its container a few seconds ago.
        var fresh = new[] { Saved(100, Shared, "TunerA", Now.AddHours(-1)), Saved(200, Shared, "TunerA", Now.AddSeconds(-5)) };
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.LearnFromTuneScreen(fresh, "2013-mclaren-p1", Shared, "TunerA", Now));
        Assert.Equal("2013-mclaren-p1", ordinals.CarOf(200));
        Assert.Null(ordinals.CarOf(100));

        // No fresh container: nothing.
        var old = new[] { Saved(100, Shared, "TunerA", Now.AddHours(-2)), Saved(200, Shared, "TunerA", Now.AddHours(-1)) };
        Assert.False(new CarOrdinals().LearnFromTuneScreen(old, "2013-mclaren-p1", Shared, "TunerA", Now));
        // Two fresh ones, too close to tell apart: nothing.
        var both = new[] { Saved(100, Shared, "TunerA", Now.AddSeconds(-8)), Saved(200, Shared, "TunerA", Now.AddSeconds(-3)) };
        Assert.False(new CarOrdinals().LearnFromTuneScreen(both, "2013-mclaren-p1", Shared, "TunerA", Now));

        // The other number is proven to be another car: the one left is this car.
        var proven = new CarOrdinals();
        Assert.True(proven.Learn(100, "car-a", CarLinkSource.Screen));
        Assert.True(proven.LearnFromTuneScreen(old, "2013-mclaren-p1", Shared, "TunerA", Now));
        Assert.Equal("2013-mclaren-p1", proven.CarOf(200));
        // A guess on the other number proves nothing.
        var guess = new CarOrdinals();
        Assert.True(guess.Learn(100, "car-a", CarLinkSource.Save));
        Assert.False(guess.LearnFromTuneScreen(old, "2013-mclaren-p1", Shared, "TunerA", Now));
    }

    [Fact]
    public void ThePlayersChoiceBeatsEverything()
    {
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.Choose(5, "car-a"));
        Assert.Equal(CarLinkSource.Manual, ordinals.SourceOf(5));
        Assert.True(ordinals.IsConfirmed(5));
        Assert.False(ordinals.Learn(5, "car-b", CarLinkSource.Screen));
        Assert.False(ordinals.Learn(5, "car-b", CarLinkSource.Drive, agreed: true));
        // Nor does the car go to another number.
        Assert.False(ordinals.Learn(6, "car-a", CarLinkSource.Screen));
        Assert.False(ordinals.LearnFromTuneScreen(new[] { Saved(6, "Grip", "TunerA") }, "car-a", "Grip", "TunerA", Now));
        Assert.Equal(5, ordinals.OrdinalOf("car-a"));
        // The player changes his mind: the number's car before is not learned for it again.
        Assert.True(ordinals.Choose(5, "car-b"));
        Assert.True(ordinals.IsBlocked(5, "car-a"));
        Assert.Null(ordinals.OrdinalOf("car-a"));
    }

    [Fact]
    public void AForgottenPairIsNotLearnedAgain()
    {
        var catalog = Catalog(("car-a", "Grip 2.0", "TunerA"));
        var save = new[] { Saved(7, "Grip 2.0", "TunerA") };
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.LearnFromSave(save, catalog));
        Assert.Equal("car-a", ordinals.CarOf(7));
        Assert.True(ordinals.Forget(7));
        Assert.Null(ordinals.CarOf(7));
        Assert.False(ordinals.LearnFromSave(save, catalog));
        Assert.False(ordinals.LearnFromTuneScreen(save, "car-a", "Grip 2.0", "TunerA", Now));
        Assert.False(ordinals.Learn(7, "car-a", CarLinkSource.Drive, agreed: true));
        Assert.Null(ordinals.CarOf(7));
        // Another car for that number is still learned.
        Assert.True(ordinals.LearnFromTuneScreen(save, "car-b", "Grip 2.0", "TunerA", Now));
        // The player's own choice brings it back.
        Assert.True(ordinals.Choose(7, "car-a"));
        Assert.False(ordinals.IsBlocked(7, "car-a"));
        Assert.Equal("car-a", ordinals.CarOf(7));
    }

    [Fact]
    public void DrivingOffKeepsTodaysRule()
    {
        var ordinals = new CarOrdinals();
        ordinals.cars["10"] = "car-a";
        // A known link changes only when the top bar and the card agree.
        Assert.False(ordinals.Learn(10, "car-b", CarLinkSource.Drive));
        Assert.True(ordinals.Learn(10, "car-b", CarLinkSource.Drive, agreed: true));
        // Driving off the same car confirms its link.
        ordinals.cars["20"] = "car-c";
        Assert.True(ordinals.Learn(20, "car-c", CarLinkSource.Drive));
        Assert.Equal(CarLinkSource.Drive, ordinals.SourceOf(20));
        // A car on another number moves only with agreement, and then even from the tunes screen.
        Assert.True(ordinals.Learn(30, "car-d", CarLinkSource.Screen));
        Assert.False(ordinals.Learn(31, "car-d", CarLinkSource.Drive));
        Assert.True(ordinals.Learn(31, "car-d", CarLinkSource.Drive, agreed: true));
        Assert.Null(ordinals.CarOf(30));
        // The tunes screen does not take a car from the screen, but from a guess it does.
        Assert.True(ordinals.Learn(40, "car-a", CarLinkSource.Save));
        Assert.True(ordinals.Learn(41, "car-a", CarLinkSource.Screen));
        Assert.Null(ordinals.CarOf(40));
        Assert.False(ordinals.Learn(42, "car-a", CarLinkSource.Screen));
    }

    /// <summary>A file of version 1 shaped like the owner's (made-up cars and tunes).</summary>
    private static string OldFile() =>
        "{\"cars\":[" +
        "{\"Key\":\"10\",\"Value\":\"car-a\"}," +   // car-a on two numbers: the save proves 10
        "{\"Key\":\"11\",\"Value\":\"car-a\"}," +
        "{\"Key\":\"20\",\"Value\":\"car-c\"}," +   // the save proves car-b
        "{\"Key\":\"30\",\"Value\":\"car-d\"}," +   // no proof either way
        "{\"Key\":\"40\",\"Value\":\"2013-mclaren-p1\"}," +   // on two numbers, neither proven: both stay
        "{\"Key\":\"41\",\"Value\":\"2013-mclaren-p1\"}" +
        "]}";

    private static TuneCatalog CleanUpCatalog() =>
        Catalog(("car-a", "Grip Tune 1.0", "TunerA"), ("car-b", "Drift Tune 2.0", "TunerA"), ("car-c", "Rain Setup", "TunerB"));

    private static SavedTune[] CleanUpSave() => new[]
    {
        Saved(10, "Grip Tune 1.0", "TunerA"),
        Saved(11, "Something Else", "TunerC"),
        Saved(20, "Drift Tune 2.0", "TunerA"),
        Saved(30, "Own Tune", "TunerZ"),
    };

    [Fact]
    public void TheCleanUpOfAnOldFileKeepsWhatTheSaveProves()
    {
        var ordinals = Json.Read<CarOrdinals>(OldFile())!;
        Assert.True(ordinals.NeedsCleanUp);
        // The laps listed, none of them contradicting a guess (the step of 2026-12-12 runs too).
        Assert.True(ordinals.CleanUp(CleanUpSave(), CleanUpCatalog(), NoLaps()));
        Assert.False(ordinals.NeedsCleanUp);
        Assert.Equal(CarOrdinals.CurrentVersion, ordinals.version);
        // The duplicate car keeps its proven number.
        Assert.Equal("car-a", ordinals.CarOf(10));
        Assert.Equal(CarLinkSource.Save, ordinals.SourceOf(10));
        Assert.Null(ordinals.CarOf(11));
        // The contradicted link went.
        Assert.Null(ordinals.CarOf(20));
        // No proof: still there, as legacy.
        Assert.Equal("car-d", ordinals.CarOf(30));
        Assert.Equal(CarLinkSource.Legacy, ordinals.SourceOf(30));
        Assert.Equal("2013-mclaren-p1", ordinals.CarOf(40));
        Assert.Equal("2013-mclaren-p1", ordinals.CarOf(41));
        Assert.DoesNotContain(ordinals.sources.Keys, k => !ordinals.cars.ContainsKey(k));
        // Guessing afterwards puts the contradicted number on the car its tunes prove.
        Assert.True(ordinals.LearnFromSave(CleanUpSave(), CleanUpCatalog()));
        Assert.Equal("car-b", ordinals.CarOf(20));
        Assert.Equal(CarLinkSource.Save, ordinals.SourceOf(20));
        var written = Json.Write(ordinals);

        // Twice changes nothing.
        Assert.False(ordinals.CleanUp(CleanUpSave(), CleanUpCatalog(), NoLaps()));
        Assert.Equal(written, Json.Write(ordinals));
    }

    private static LinkCheck NoLaps() => new LinkCheck(CleanUpCatalog(), new Dictionary<int, int[]>());

    [Fact]
    public void TheOldFileIsKeptOnce()
    {
        var folder = Path.Combine(Path.GetTempPath(), "fp-carlinks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var file = Path.Combine(folder, CarOrdinals.FileName);
            var backup = Path.Combine(folder, CarOrdinals.OldFileName);
            File.WriteAllText(file, OldFile());
            CarOrdinals.KeepOldFile(file, backup);
            Assert.Equal(OldFile(), File.ReadAllText(backup));
            // The clean-up writes the new file; a second copy would lose the old one.
            var ordinals = Json.Read<CarOrdinals>(File.ReadAllText(file))!;
            ordinals.CleanUp(CleanUpSave(), CleanUpCatalog());
            File.WriteAllText(file, Json.Write(ordinals));
            CarOrdinals.KeepOldFile(file, backup);
            Assert.Equal(OldFile(), File.ReadAllText(backup));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AVersion1FileRoundTrips()
    {
        var old = Json.Read<CarOrdinals>("{\"cars\":[{\"Key\":\"2177\",\"Value\":\"1987-fiat-panda\"}]}")!;
        Assert.Equal("1987-fiat-panda", old.CarOf(2177));
        Assert.Equal(CarLinkSource.Legacy, old.SourceOf(2177));
        Assert.False(old.IsConfirmed(2177));
        Assert.Equal(0, old.version);
        Assert.NotNull(old.sources);
        Assert.NotNull(old.blocked);
        Assert.Equal(2177, old.OrdinalOf("1987-fiat-panda"));

        // The player chose before the clean-up could run: his choice stays his.
        Assert.True(old.Choose(2177, "1987-fiat-panda"));
        Assert.True(old.CleanUp(Array.Empty<SavedTune>(), new TuneCatalog(), new LinkCheck(new TuneCatalog(), new Dictionary<int, int[]>())));
        Assert.Equal(CarLinkSource.Manual, old.SourceOf(2177));
        var text = Json.Write(old);
        Assert.Contains("\"sources\"", text);
        Assert.Contains("\"version\"", text);
        Assert.Contains("\"blocked\"", text);
        var back = Json.Read<CarOrdinals>(text)!;
        Assert.Equal("1987-fiat-panda", back.CarOf(2177));
        Assert.Equal(CarLinkSource.Manual, back.SourceOf(2177));
        Assert.Equal(CarOrdinals.CurrentVersion, back.version);
        Assert.False(back.NeedsCleanUp);

        // An older app reads the new file too: it only knows the cars.
        var older = Json.Read<OldCarOrdinals>(text)!;
        Assert.Equal("1987-fiat-panda", older.cars["2177"]);
    }

    [DataContract]
    private sealed class OldCarOrdinals
    {
#pragma warning disable IDE1006
        [DataMember] public Dictionary<string, string> cars = new();
#pragma warning restore IDE1006
    }

    [Fact]
    public void TheTunesScreenPicksACarOfOneMakeOnlyByTheSameTune()
    {
        // Two cars of one year and make; the OCR left the model out.
        var catalog = new TuneCatalog();
        catalog.cars.Add(new CatalogCar { id = "2008-make-one", name = "2008 Make One", year = 2008, make = "Make", model = "One" });
        catalog.cars.Add(new CatalogCar { id = "2008-make-two", name = "2008 Make Two", year = 2008, make = "Make", model = "Two" });
        catalog.tunes.Add(new CatalogTune { id = "t1", car = "2008-make-one", name = Allround, tunerName = "TunerA" });
        var info = new ScreenInfo { Kind = ScreenKind.Tunes, CarYear = 2008, CarText = "MAKE", ModelMissing = true, TuneName = Handling, TuneCreator = "TunerA" };
        // A tune named alike is not this tune: unsure.
        Assert.Null(ScreenContext.Build(info, catalog).Car);
        info.TuneName = "Road Allround 54,3 Shira Clean (buffed meta)";
        Assert.Equal("2008-make-one", ScreenContext.Build(info, catalog).Car?.id);
    }

    [Fact]
    public void TheCarBoxMarksAGuess()
    {
        var catalog = Catalog();
        var ordinals = new CarOrdinals();
        ordinals.Learn(1, "car-a", CarLinkSource.Save);
        ordinals.Learn(2, "car-b", CarLinkSource.Screen);
        var garage = new GarageView(Array.Empty<SavedTune>(), ordinals, new CarNotes(), saveFound: true);
        var guess = CarInfo.Build(1, garage, catalog);
        Assert.NotNull(guess.Name);
        Assert.False(guess.Confirmed);
        Assert.True(CarInfo.Build(2, garage, catalog).Confirmed);
    }
}
