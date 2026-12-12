using System.Text;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The cars of the owner's prints of 2026-12-08 (game in English, captures 2000 wide): the M4
/// Competition Coupé lost to its Welcome Pack, the M3 GTS on the top row whose year line the OCR
/// dropped, the M2 whose "M2" the Windows OCR never reads, and the top bar's class read apart.
/// </summary>
public class CarRecognitionTests
{
    private const int W = 2000, H = 837;

    private static OcrLine L(float x, float y, float w, float h, string text) => new(text, new Box(x, y, w, h));

    private static CatalogCar Car(int year, string make, string model, string rarity) => new()
    {
        id = (year + " " + make + " " + model).ToLowerInvariant().Replace(' ', '-'),
        name = year + " " + make + " " + model,
        year = year,
        make = make,
        model = model,
        rarity = rarity,
    };

    private static TuneCatalog Catalog() => new()
    {
        cars =
        {
            Car(2010, "BMW", "M3 GTS", "epic"),
            Car(1997, "BMW", "M3", "common"),
            Car(2008, "BMW", "M3", "common"),
            Car(2008, "BMW", "Z4 M Coupé", "rare"),
            Car(2021, "BMW", "M4 Competition Coupé", "rare"),
            Car(2021, "BMW", "M4 Competition Coupé Welcome Pack", "legendary"),
            Car(2023, "BMW", "M2", "rare"),
            Car(2023, "BMW", "M2 Forza Edition", "forza-edition"),
            Car(2020, "BMW", "M2 Competition Coupé", "rare"),
            Car(2020, "BMW", "M8 Competition Coupé", "rare"),
            Car(1968, "Ford", "Mustang GT 2+2 Fastback", "common"),
            Car(1968, "Ford", "Mustang GT 2+2 Fastback Forza Edition", "forza-edition"),
        },
    };

    [Fact]
    public void AWholeNameBeatsItsSpecialEditions()
    {
        var catalog = Catalog();
        Assert.Equal("2021 BMW M4 Competition Coupé", catalog.FindCar(2021, "BMW M4 COMPETITION coupÉ")?.name);
        Assert.Equal("2021 BMW M4 Competition Coupé Welcome Pack", catalog.FindCar(2021, "BMW M4 Competition Coupé Welcome Pack")?.name);
        Assert.Equal("2023 BMW M2", catalog.FindCar(2023, "BMW M2")?.name);
        Assert.Equal("2023 BMW M2 Forza Edition", catalog.FindCar(2023, "BMW M2 FORZA EDITION")?.name);
    }

    [Fact]
    public void LettersTheOcrMixesUpStillFindTheCar()
    {
        var catalog = Catalog();
        // Read live on the tunes screen (the overlay showed it): "M4" as "0.114".
        Assert.Equal("2021 BMW M4 Competition Coupé", catalog.FindCar(2021, "BMW 0.114 COMPETITION COUPÉ")?.name);
        // The top bar without the space.
        Assert.Equal("2010 BMW M3 GTS", catalog.FindCar(2010, "BMW M3GTS")?.name);
        // Not a car of that year: nothing.
        Assert.Null(catalog.FindCar(2010, "BMW M4 Competition Coupé"));
    }

    [Fact]
    public void ANameCutShortGoesToTheCardsRarityElseThePlainCar()
    {
        var catalog = Catalog();
        Assert.Equal("1968 Ford Mustang GT 2+2 Fastback Forza Edition", catalog.FindCar(1968, "FORD MUSTANG GT 2+2 FAS...", "FORZA EDITION")?.name);
        Assert.Equal("1968 Ford Mustang GT 2+2 Fastback", catalog.FindCar(1968, "FORD MUSTANG GT 2+2 FAS...", "COMMON")?.name);
        Assert.Equal("1968 Ford Mustang GT 2+2 Fastback", catalog.FindCar(1968, "FORD MUSTANG GT 2+2 FAS...")?.name);
        // Two different cars that start alike stay unknown.
        Assert.Null(catalog.FindCar(2020, "BMW M..."));
    }

    [Fact]
    public void AModelTheOcrLeftOutIsFoundByTheMakeAndTheRarity()
    {
        var catalog = Catalog();
        Assert.Equal("2023 BMW M2", catalog.FindByMake(2023, "BMW", "RARE")?.name);
        Assert.Equal("2023 BMW M2 Forza Edition", catalog.FindByMake(2023, "BMW", "FORZA EDITION")?.name);
        // Two cars of that year, make and rarity: unknown.
        Assert.Null(catalog.FindByMake(2020, "BMW", "RARE"));
        Assert.Null(catalog.FindByMake(2023, "BMW", null));
    }

    /// <summary>Print 92: My Cars, the M2 chosen on the top row ("M2" never read), the M3 GTS in the top bar.</summary>
    private static readonly OcrLine[] MyCarsM2 =
    {
        L(328, 41, 206, 13, "678 2010 BMW M3GTS"),
        L(366, 85, 92, 22, "My Cars"),
        L(673, 131, 39, 14, "BMW"),
        L(585, 330, 32, 11, "RARE"),
        L(658, 192, 80, 15, "2023 BMW"),
        L(761, 330, 12, 12, "A"),
        L(787, 330, 22, 11, "700"),
        L(670, 368, 56, 17, "M5 CS"),
        L(658, 388, 79, 15, "2022 BMW"),
    };

    [Fact]
    public void AChosenCardIsNeverTakenFromTheTopBar()
    {
        var info = ScreenParser.Read(MyCarsM2, W, H, new Box(568, 158, 260, 201));
        Assert.Equal(ScreenKind.CarList, info.Kind);
        // The top bar's car (the M3 GTS driven) is not the card's: until 2026-12-08 the box showed it.
        Assert.True(info.ModelMissing);
        Assert.True(info.CardUnread);
        Assert.Equal(2023, info.CarYear);
        Assert.Equal("BMW", info.CarText);
        Assert.Equal("RARE", info.CardRarity);
        var context = ScreenContext.Build(info, Catalog());
        Assert.Equal("2023 BMW M2", context.Car?.name);
        // The top bar is still read, without its class (the OCR missed the badge).
        Assert.Equal(678, info.CurrentPi);
        Assert.Null(info.CurrentClass);
        Assert.Equal("BMW M3GTS", info.CurrentText);
    }

    /// <summary>Print 90: My Cars, the M3 GTS chosen on the top row, its year line dropped by the OCR.</summary>
    private static readonly OcrLine[] MyCarsTopRow =
    {
        L(382, 45, 27, 30, "A'"),
        L(415, 53, 416, 20, "700 2021 BMW M4 Competition Coupé"),
        L(464, 110, 119, 29, "My Cars"),
        L(850, 223, 88, 22, "M3 GTS"),
        L(748, 427, 35, 15, "EPIC"),
        L(976, 427, 61, 17, "A' 678"),
        L(850, 476, 88, 22, "M3 GTS"),
        L(844, 502, 100, 19, "2010 BMW"),
    };

    [Fact]
    public void ACardWithoutItsYearIsReadAgainAndTheTopBarKeepsItsClass()
    {
        var info = ScreenParser.Read(MyCarsTopRow, W, H, new Box(724, 205, 338, 259));
        Assert.True(info.CardUnread);
        Assert.Equal("", info.CarText);
        Assert.Equal(678, info.CardPi);
        Assert.Equal("A", info.CardClass);
        Assert.Null(ScreenContext.Build(info, Catalog()).Car);
        // The second reading, of the card alone (its lines as the OCR gave them, in the card's pixels).
        Assert.True(ScreenParser.ReadCard(new[] { L(252, 36, 177, 45, "M3 GTS"), L(239, 89, 201, 38, "2010 BMW"), L(48, 444, 70, 30, "EPIC"), L(502, 436, 124, 48, "Ai 678") }, info));
        Assert.Equal("2010 BMW M3 GTS", ScreenContext.Build(info, Catalog()).Car?.name);
        // The class on a line of its own, left of the PI.
        Assert.Equal("A", info.CurrentClass);
        Assert.Equal(700, info.CurrentPi);
        Assert.Equal(2021, info.CurrentYear);
    }

    private static byte[] Header(string name, string creator)
    {
        var b = new List<byte>();
        void Int(int v) => b.AddRange(BitConverter.GetBytes(v));
        void Text(string s)
        {
            Int(s.Length);
            b.AddRange(Encoding.Unicode.GetBytes(s));
        }
        Int(7);
        Text(name);
        Text("");
        foreach (var v in new ushort[] { 2026, 7, 1, 13, 22, 9, 36, 0 }) b.AddRange(BitConverter.GetBytes(v));
        Int(0);
        b.AddRange(BitConverter.GetBytes(2533274800000000UL));
        Text(creator);
        Int(0);
        return b.ToArray();
    }

    [Fact]
    public void TheTunesScreenTeachesTheNumberOfACarWithADownloadedTune()
    {
        var saved = new[]
        {
            SavedTune.Parse("Tuning_3978_20261126153348", Header("A Road - Allround Meta", "K1Z Bard"), DateTime.Now)!,
            SavedTune.Parse("Tuning_412_20261120101010", Header("A Road - Allround Meta", "Someone Else"), DateTime.Now)!,
        };
        var ordinals = new CarOrdinals();
        // The OCR read "KIZ Bard" for "K1Z Bard".
        Assert.True(ordinals.LearnFromTuneScreen(saved, "2021-bmw-m4-competition-coupé", "A Road - Allround Meta", "KIZ Bard", DateTime.Now));
        Assert.Equal("2021-bmw-m4-competition-coupé", ordinals.CarOf(3978));
        Assert.Null(ordinals.CarOf(412));
        // A tune of that name by that creator on two unknown cars says nothing.
        var two = saved.Append(SavedTune.Parse("Tuning_5000_20261126153348", Header("A Road - Allround Meta", "K1Z Bard"), DateTime.Now)!).ToArray();
        Assert.False(new CarOrdinals().LearnFromTuneScreen(two, "2021-bmw-m4-competition-coupé", "A Road - Allround Meta", "K1Z Bard", DateTime.Now));
    }

    [Fact]
    public void ACarHasOneNumber()
    {
        var ordinals = new CarOrdinals();
        ordinals.Learn(100, "2010-bmw-m3-gts", CarLinkSource.Drive);
        ordinals.Learn(200, "2010-bmw-m3-gts", CarLinkSource.Drive, agreed: true);
        Assert.Null(ordinals.CarOf(100));
        Assert.Equal(200, ordinals.OrdinalOf("2010-bmw-m3-gts"));
    }

    [Fact]
    public void TheTunersNameIsComparedWithoutTheLettersTheOcrMixesUp()
    {
        Assert.True(Gamertag.Same("KIZ Bard", "K1Z Bard"));
        Assert.True(Gamertag.Same("K1Z Bard ♛", "k1z bard"));
        Assert.False(Gamertag.Same("K1Z Gray", "K1Z Bard"));
        Assert.False(Gamertag.Same("", "K1Z Bard"));
    }

    /// <summary>
    /// The tunes screen of the 1997 M3 (the owner, 2026-12-08; made from his prints): the OCR leaves out
    /// "M3", and the tune's name above the year line was taken for the model.
    /// </summary>
    private static OcrLine[] TunesOf(string yearLine) => new[]
    {
        L(355, 84, 67, 18, "Tunes"),
        L(439, 130, 80, 14, "TRENDING"),
        L(410, 168, 220, 19, "A Road - Allround Meta"),
        L(467, 251, 98, 20, yearLine),
        L(497, 455, 70, 17, "K1Z Bard"),
        L(351, 502, 82, 14, "Tuner Rank"),
    };

    [Fact]
    public void ATunesScreenWithoutItsModelFindsTheOneCarOfThatYearAndMake()
    {
        var info = ScreenParser.Read(TunesOf("1997 BMW"), W, H, null);
        Assert.Equal(ScreenKind.Tunes, info.Kind);
        Assert.True(info.ModelMissing);
        Assert.Equal("BMW", info.CarText);
        Assert.Equal("A Road - Allround Meta", info.TuneName);
        Assert.Equal("K1Z Bard", info.TuneCreator);
        Assert.Equal("1997 BMW M3", ScreenContext.Build(info, Catalog()).Car?.name);
    }

    [Fact]
    public void BetweenCarsOfOneYearAndMakeTheTuneOrTheCardChosenDecides()
    {
        var catalog = Catalog();
        string Id(string name) => catalog.cars.Single(c => c.name == name).id;
        var info = ScreenParser.Read(TunesOf("2008 BMW"), W, H, null);
        // The 2008 M3 and the Z4 M Coupé: unsure.
        Assert.Null(ScreenContext.Build(info, catalog).Car);

        // The card chosen just before, on the car grid.
        info.ChosenCar = Id("2008 BMW Z4 M Coupé");
        Assert.Equal("2008 BMW Z4 M Coupé", ScreenContext.Build(info, catalog).Car?.name);
        // A card of another year says nothing here.
        info.ChosenCar = Id("2010 BMW M3 GTS");
        Assert.Null(ScreenContext.Build(info, catalog).Car);

        // The tune on screen is in the site's lists for one of them (a catalog is read once: a new one).
        var listing = Catalog();
        listing.tunes.Add(new CatalogTune { id = "sc-1", car = Id("2008 BMW M3"), name = "A Road - Allround Meta", tuner = "k1z-bard", tunerName = "K1Z Bard", cls = "A" });
        Assert.Equal("2008 BMW M3", ScreenContext.Build(info, listing).Car?.name);
    }

    [Fact]
    public void AModelOnTwoLinesIsReadWhole()
    {
        var lines = new[]
        {
            L(351, 84, 67, 18, "Tunes"),
            L(403, 158, 228, 18, "Road Allround Widebody"),
            L(420, 205, 190, 21, "MURCIÉLAGO LP"),
            L(450, 229, 120, 21, "670-4 SV"),
            L(432, 256, 168, 17, "2010 LAMBORGHINI"),
            L(502, 456, 55, 15, "LetzeLU"),
            L(351, 502, 82, 14, "Tuner Rank"),
        };
        var info = ScreenParser.Read(lines, W, H, null);
        Assert.False(info.ModelMissing);
        Assert.Equal("LAMBORGHINI MURCIÉLAGO LP 670-4 SV", info.CarText);
        Assert.Equal("Road Allround Widebody", info.TuneName);
    }
}
