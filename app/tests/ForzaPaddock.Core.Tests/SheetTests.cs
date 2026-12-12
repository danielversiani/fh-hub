using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Sheet;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Filling the Forza Paddock sheet from the screen (ADR-0033). The lines are what the Windows OCR
/// read on the owner's prints of 2026-12-08 (game in English, 2000×1122): the tune details, the same
/// screen scrolled down, and the share code window.
/// </summary>
public class SheetTests
{
    private const int W = 2000, H = 1122;

    private static OcrLine L(float x, float y, float w, float h, string text) => new(text, new Box(x, y, w, h));

    private static readonly OcrLine[] Details =
    {
        L(122, 107, 91, 24, "Tunes"),
        L(648, 168, 48, 20, "NEW"),
        L(196, 222, 287, 20, "A Road - Allround Meta"),
        L(186, 293, 308, 29, "M4 COMPETITION COUPÉ"),
        L(280, 335, 120, 24, "2021 BMW"),
        L(315, 610, 85, 20, "KIZ Bard"),
        L(830, 222, 163, 20, "Performance"),
        L(117, 671, 110, 20, "Tuner Rank"),
        L(117, 728, 127, 20, "Date Created"),
        L(117, 788, 99, 24, "Popularity"),
        L(537, 671, 26, 20, "20"),
        L(446, 728, 117, 20, "12/01/2026"),
        L(743, 720, 102, 19, "O Previous"),
        L(1014, 720, 66, 19, "New O"),
        L(1258, 222, 103, 20, "Car Stat"),
        L(1258, 283, 101, 25, "Top Speed"),
        L(1259, 397, 60, 19, "Power"),
        L(1258, 453, 66, 25, "Torque"),
        L(1258, 510, 67, 25, "Weight"),
        L(1505, 222, 108, 20, "Previous"),
        L(1497, 283, 112, 20, "3094 km/h"),
        L(1498, 396, 63, 25, "616 hp"),
        L(1497, 510, 80, 25, "1,432 kg"),
        L(1690, 222, 56, 20, "New"),
        L(1717, 283, 119, 20, "309.4 km/h"),
        L(1717, 396, 67, 25, "616 hp"),
        L(1717, 453, 37, 20, "527"),
        L(1717, 510, 85, 25, "1,432 kg"),
        L(1077, 1040, 349, 17, "Tune Menu View Share Code"),
    };

    private static readonly OcrLine[] Scrolled =
    {
        L(200, 224, 286, 20, "A Road - Allround Meta"),
        L(189, 295, 308, 28, "M4 COMPETITION COUPÉ"),
        L(283, 337, 120, 23, "2021 BMW"),
        L(318, 611, 85, 20, "KIZ Bard"),
        L(120, 672, 110, 20, "Tuner Rank"),
        L(121, 728, 126, 20, "Date Created"),
        L(449, 728, 117, 20, "12/01/2026"),
        L(1016, 721, 37, 18, "New"),
        L(1259, 224, 103, 20, "Car Stat"),
        L(1259, 348, 68, 24, "Weight"),
        L(1259, 687, 111, 24, "Suspension"),
        L(1259, 743, 149, 25, "Tire Compound"),
        L(1260, 802, 93, 19, "Drivetrain"),
        L(1506, 224, 108, 20, "Previous"),
        L(1498, 347, 80, 25, "1,432 kg"),
        L(1498, 687, 53, 24, "Sport"),
        L(1497, 737, 88, 32, "@ Rally"),
        L(1508, 803, 41, 17, "AWD"),
        L(1690, 224, 56, 20, "New"),
        L(1718, 347, 84, 25, "1,432 kg"),
        L(1678, 687, 56, 24, "Sport"),
        L(1677, 737, 90, 32, "@ Rally"),
        L(1687, 803, 42, 17, "AWD"),
    };

    private static readonly OcrLine[] CodeWindow =
    {
        L(159, 1059, 28, 17, "0k"),
        L(887, 510, 225, 34, "Share Code"),
        L(937, 591, 128, 21, "179 646 498"),
        L(278, 1056, 48, 17, "Back"),
    };

    private static readonly CatalogCar M4 = new() { id = "2021-bmw-m4-competition-coupé", name = "2021 BMW M4 Competition Coupé", year = 2021, make = "BMW", model = "M4 Competition Coupé" };

    [Fact]
    public void TheDetailsTopGivesTheDateThePowerAndTheWeightOfTheNewColumn()
    {
        var details = DetailsReader.Read(Details, H);
        // The game in English writes the month first: 12/01/2026 is 1 December.
        Assert.Equal("2026-12-01", details.Created);
        Assert.Equal("616 hp", details.Power);
        Assert.Equal("1432 kg", details.Weight);
        Assert.Null(details.Suspension);
        Assert.Null(details.Drivetrain);
    }

    [Fact]
    public void TheScrolledTableGivesTheSuspensionTheTyresAndTheDrivetrain()
    {
        var details = DetailsReader.Read(Scrolled, H);
        Assert.Equal("Sport", details.Suspension);
        Assert.Equal("Rally", details.Tyres);
        Assert.Equal("AWD", details.Drivetrain);
        Assert.Equal("1432 kg", details.Weight);
        Assert.Null(details.Power);
    }

    [Fact]
    public void TheValuesUnderPreviousAreNeverTaken()
    {
        // Only the "Previous" column read: nothing comes out.
        var lines = Scrolled.Where(l => l.Box.X < 1600 || l.Text == "New").ToArray();
        var details = DetailsReader.Read(lines, H);
        Assert.Null(details.Suspension);
        Assert.Null(details.Weight);
    }

    [Theory]
    [InlineData("12/01/2026", "2026-12-01")]
    [InlineData("6/15/2026", "2026-06-15")]
    [InlineData("25/10/2026", "2026-10-25")]
    [InlineData("13/13/2026", null)]
    [InlineData("2/30/2026", null)]
    public void TheDateIsReadMonthFirstUnlessItCannotBe(string text, string? expected)
    {
        var lines = new[] { L(117, 728, 127, 20, "Date Created"), L(446, 728, 117, 20, text) };
        Assert.Equal(expected, DetailsReader.Read(lines, H).Created);
    }

    [Fact]
    public void TheNewBadgeIsUnderTheNewLabelLeftOfTheTable()
    {
        var badge = DetailsReader.NewBadge(Details, W, H);
        Assert.NotNull(badge);
        // The badge "A 700" is about x 963–1078, y 752–792 on the print.
        Assert.True(badge!.Value.X <= 963 && badge.Value.Right >= 1078);
        Assert.True(badge.Value.Y <= 752 && badge.Value.Bottom >= 792);
        Assert.NotNull(DetailsReader.NewBadge(Scrolled, W, H));
    }

    [Theory]
    [InlineData("A 700", "A", 700)]
    [InlineData("Al 700", "A", 700)]
    [InlineData("Sl 750", "S1", 750)]
    [InlineData("100", null, 100)]
    public void AClassAndPiAreReadFromABadge(string text, string? cls, int pi)
    {
        var read = DetailsReader.ClassAndPi(new[] { L(0, 0, 100, 40, text) });
        Assert.Equal(((string?, int)?)(cls, pi), read);
    }

    [Fact]
    public void TheShareCodeIsTheNineDigitsUnderTheTitle()
    {
        Assert.Equal("179646498", ShareCodeReader.Read(CodeWindow, W, H));
        Assert.Equal("179 646 498", ShareCodeReader.Spaced("179646498"));
        // The details screen names the key, not the window.
        Assert.Null(ShareCodeReader.Read(Details, W, H));
        // Two different codes: none is trusted.
        Assert.Null(ShareCodeReader.Code(new[] { L(0, 0, 10, 10, "179 646 498"), L(0, 20, 10, 10, "179 646 499") }));
    }

    [Theory]
    [InlineData("A Road - Allround Meta", new[] { "Road" })]
    [InlineData("Dirt Trail Grip", new[] { "Dirt" })]
    [InlineData("Rally All-Rounder", new[] { "Dirt" })]
    [InlineData("CC Titan Heavy", new[] { "CC" })]
    [InlineData("Stadium Jump CC", new[] { "CC" })]
    [InlineData("Off-Road Beast", new[] { "CC" })]
    [InlineData("Cross-Country Meta", new[] { "CC" })]
    [InlineData("Dirt/CC Allrounder", new[] { "Dirt", "CC" })]
    [InlineData("Heavy Tank AWD", new[] { "Road" })]
    [InlineData("Accelerator", new[] { "Road" })]
    public void TheSurfaceComesFromTheTuneName(string name, string[] surfaces)
    {
        Assert.Equal(surfaces, SheetRules.Surfaces(name));
    }

    [Theory]
    [InlineData(400, "Road", "D 400 - Road")]
    [InlineData(401, "Dirt", "C 500 - Dirt")]
    [InlineData(700, "Road", "A 700 - Road")]
    [InlineData(701, "CC", "S1 800 - CC")]
    [InlineData(900, "Road", "S2 900 - Road")]
    [InlineData(998, "Road", "R 998 - Road")]
    [InlineData(999, "Road", "X 999 - Road")]
    [InlineData(99, "Road", null)]
    public void TheTabIsTheClassOfThePiAndTheSurface(int pi, string surface, string? tab)
    {
        Assert.Equal(tab, SheetRules.Tab(pi, surface));
    }

    private static SheetBook Book(params string[] optedOut) =>
        new(t => OptOutList.Has(optedOut, t), t => Core.Garage.Gamertag.Same(t, "K1Z Bard") ? "K1Z Bard" : t);

    private static TuneSeen Seen(OcrLine[] lines, params (string?, int)[] pis)
    {
        var seen = new TuneSeen(M4, "KIZ Bard", "A Road - Allround Meta", DetailsReader.Read(lines, H));
        seen.Pis.AddRange(pis);
        return seen;
    }

    private static readonly DateTime T0 = new(2026, 12, 8, 20, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ATuneGoesToTheSheetOnlyAfterItsCodeAndWithEverythingReadAcrossScreens()
    {
        var book = Book();
        Assert.Equal(SheetNews.None, book.Seen(Seen(Details, ("A", 700), (null, 100)), T0).News);
        Assert.Equal(SheetNews.None, book.Seen(Seen(Scrolled, ("A", 700)), T0.AddSeconds(3)).News);
        // The code window: the code waits for the tune to come back after it.
        var code = book.Code("179646498", T0.AddSeconds(6));
        Assert.Equal(SheetNews.CodeRead, code.News);
        Assert.Empty(code.Rows);
        var ready = book.Seen(Seen(Scrolled), T0.AddSeconds(9));
        Assert.Equal(SheetNews.Ready, ready.News);
        var row = Assert.Single(ready.Rows);
        Assert.Equal("A 700 - Road", row.Tab);
        Assert.Equal("BMW", row.Manufacturer);
        Assert.Equal("2021 M4 Competition Coupé", row.Model);
        // The tuner as the site writes it, not as the OCR read it.
        Assert.Equal("K1Z Bard", row.Tuner);
        Assert.Equal("A Road - Allround Meta", row.TuneName);
        Assert.Equal("AWD", row.Drivetrain);
        Assert.Equal("616 hp", row.Power);
        Assert.Equal("1432 kg", row.Weight);
        Assert.Equal("Sport", row.Suspension);
        Assert.Equal("Rally", row.Tyres);
        Assert.Equal("2026-12-01", row.Date);
        Assert.Equal("179 646 498", row.Code);
        // Seen again as it is: nothing new to send.
        Assert.Equal(SheetNews.None, book.Seen(Seen(Scrolled), T0.AddSeconds(12)).News);
        Assert.Equal(SheetNews.None, book.Code("179646498", T0.AddSeconds(13)).News);
    }

    [Fact]
    public void AFieldReadAfterTheRowWasSentSendsItAgain()
    {
        var book = Book();
        book.Seen(Seen(Details, ("A", 700), ("A", 700)), T0);
        book.Code("179646498", T0.AddSeconds(2));
        var first = book.Seen(Seen(Details), T0.AddSeconds(4));
        Assert.Equal(SheetNews.Ready, first.News);
        Assert.Null(first.Rows[0].Drivetrain);
        // The table scrolled after the code: the same row again, now with the lower rows.
        var second = book.Seen(Seen(Scrolled), T0.AddSeconds(6));
        Assert.Equal(SheetNews.Ready, second.News);
        Assert.Equal("AWD", second.Rows[0].Drivetrain);
    }

    [Fact]
    public void AnotherTuneAfterTheCodeWindowDropsTheCode()
    {
        var book = Book();
        book.Seen(Seen(Details, ("A", 700), ("A", 700)), T0);
        book.Code("179646498", T0.AddSeconds(2));
        var other = new TuneSeen(M4, "KIZ Bard", "S2 Speed Build", DetailsReader.Read(Details, H));
        Assert.Equal(SheetNews.CodeDropped, book.Seen(other, T0.AddSeconds(4)).News);
        Assert.Equal(SheetNews.None, book.Seen(other, T0.AddSeconds(6)).News);
    }

    [Fact]
    public void ACodeWithNoTuneJustBeforeIsNotTaken()
    {
        var book = Book();
        Assert.Equal(SheetNews.CodeWithoutTune, book.Code("179646498", T0).News);
        book.Seen(Seen(Details, ("A", 700), ("A", 700)), T0);
        Assert.Equal(SheetNews.CodeWithoutTune, book.Code("179646498", T0 + SheetBook.CodeFor + TimeSpan.FromSeconds(1)).News);
    }

    [Fact]
    public void TheClassWaitsForAClearReading()
    {
        var book = Book();
        // The badge read "A 700" and the card "100" (a misreading of the print): not clear yet.
        book.Seen(Seen(Details, ("A", 700), (null, 100)), T0);
        book.Code("179646498", T0.AddSeconds(2));
        Assert.Equal(SheetNews.Waiting, book.Seen(Seen(Details), T0.AddSeconds(4)).News);
        Assert.Equal(SheetNews.None, book.Seen(Seen(Details), T0.AddSeconds(5)).News);
        // The badge again: now clear.
        var ready = book.Seen(Seen(Details, ("A", 700), (null, 100)), T0.AddSeconds(7));
        Assert.Equal(SheetNews.Ready, ready.News);
        Assert.Equal("A 700 - Road", ready.Rows[0].Tab);
    }

    [Fact]
    public void AClassLetterThatDoesNotFitThePiIsNotCounted()
    {
        var book = Book();
        book.Seen(Seen(Details, ("B", 700), ("B", 700), ("B", 700)), T0);
        Assert.Null(book.Current!.Pi);
    }

    private static TuneSeen Named(string name, params (string?, int)[] pis)
    {
        var seen = new TuneSeen(M4, "KIZ Bard", name, new TuneDetails());
        seen.Pis.AddRange(pis);
        return seen;
    }

    [Fact]
    public void ACardThatKeepsMisreadingNeverBlocksTheClass()
    {
        var book = Book();
        // A first reading with only the card, misread; then the badge and the card each time.
        book.Seen(Seen(Details, (null, 100)), T0);
        book.Code("179646498", T0.AddSeconds(2));
        Assert.Equal(SheetNews.Waiting, book.Seen(Seen(Details, ("A", 700), (null, 100)), T0.AddSeconds(4)).News);
        // Until 2026-12-08 the misread card kept pace with the badge and the class never came.
        var ready = book.Seen(Seen(Details, ("A", 700), (null, 100)), T0.AddSeconds(5));
        Assert.Equal(SheetNews.Ready, ready.News);
        Assert.Equal("A 700 - Road", ready.Rows[0].Tab);
        // A PI never read with its class letter never decides alone.
        var other = Book();
        other.Seen(Seen(Details, (null, 100), (null, 100), (null, 100)), T0);
        Assert.Null(other.Current!.Pi);
    }

    [Fact]
    public void TunesOfOneTunerNamedAlikeAreDifferentTunes()
    {
        var book = Book();
        book.Seen(Named("A Road - Allround Meta", ("A", 700), ("A", 700)), T0);
        book.Code("111222333", T0.AddSeconds(1));
        Assert.Equal("A 700 - Road", book.Seen(Named("A Road - Allround Meta"), T0.AddSeconds(2)).Rows.Single().Tab);
        // The Dirt one of the same family: its own row, with its own code.
        Assert.Equal(SheetNews.None, book.Seen(Named("A Dirt - Allround Meta", ("A", 700), ("A", 700)), T0.AddSeconds(4)).News);
        book.Code("444555666", T0.AddSeconds(5));
        var dirt = book.Seen(Named("A Dirt - Allround Meta", ("A", 700)), T0.AddSeconds(6));
        var row = dirt.Rows.Single();
        Assert.Equal(("A 700 - Dirt", "A Dirt - Allround Meta", "444 555 666"), (row.Tab, row.TuneName, row.Code));
        // The S1 one: another tune, and only its own code could send it.
        Assert.Equal(SheetNews.None, book.Seen(Named("S1 Road - Allround Meta", ("S1", 780), ("S1", 780)), T0.AddSeconds(8)).News);
        Assert.Null(book.Current!.Code);
    }

    [Fact]
    public void TheSameNameInAnotherClassIsAnotherTune()
    {
        var book = Book();
        book.Seen(Named("Allround Meta", ("A", 700), ("A", 700)), T0);
        book.Code("111222333", T0.AddSeconds(1));
        Assert.Equal(SheetNews.Ready, book.Seen(Named("Allround Meta"), T0.AddSeconds(2)).News);
        // The tune of the same name in S1, looked at for a while: the A tune's code never goes with it.
        for (var i = 0; i < 10; i++)
            Assert.Equal(SheetNews.None, book.Seen(Named("Allround Meta", ("S1", 780), ("S1", 780)), T0.AddSeconds(3 + i)).News);
        Assert.Null(book.Current!.Code);
    }

    [Fact]
    public void AnotherCodeForTheSameTuneStartsItAgain()
    {
        var book = Book();
        book.Seen(Named("Allround Meta", ("A", 700), ("A", 700)), T0);
        book.Code("111222333", T0.AddSeconds(1));
        book.Seen(Named("Allround Meta"), T0.AddSeconds(2));
        // A twin (same name and class) shows another code: nothing read before counts for it.
        Assert.Equal(SheetNews.CodeRead, book.Code("444555666", T0.AddSeconds(3)).News);
        Assert.Equal(SheetNews.Waiting, book.Seen(Named("Allround Meta"), T0.AddSeconds(4)).News);
        var ready = book.Seen(Named("Allround Meta", ("A", 698), ("A", 698)), T0.AddSeconds(5));
        Assert.Equal(("A 700 - Road", "444 555 666"), (ready.Rows.Single().Tab, ready.Rows.Single().Code));
    }

    [Theory]
    [InlineData("1,432 kg", "1432 kg")]
    [InlineData("1.432 kg", "1432 kg")]
    [InlineData("1 432 kg", "1432 kg")]
    [InlineData("3,157 lb", "3157 lb")]
    [InlineData("896 kg", "896 kg")]
    public void TheWeightKeepsAllItsDigits(string text, string expected)
    {
        var lines = new[]
        {
            L(1258, 222, 103, 20, "Car Stat"), L(1505, 222, 108, 20, "Previous"), L(1690, 222, 56, 20, "New"),
            L(1258, 510, 67, 25, "Weight"), L(1717, 510, 85, 25, text),
        };
        Assert.Equal(expected, DetailsReader.Read(lines, H).Weight);
    }

    [Fact]
    public void ATuneOfBothSurfacesGoesToBothTabs()
    {
        var book = Book();
        var seen = new TuneSeen(M4, "KIZ Bard", "Dirt/CC Allrounder", new TuneDetails());
        seen.Pis.Add(("S1", 800));
        seen.Pis.Add(("S1", 800));
        book.Seen(seen, T0);
        book.Code("123456789", T0.AddSeconds(1));
        var ready = book.Seen(new TuneSeen(M4, "KIZ Bard", "Dirt/CC Allrounder", new TuneDetails()), T0.AddSeconds(2));
        Assert.Equal(new[] { "S1 800 - Dirt", "S1 800 - CC" }, ready.Rows.Select(r => r.Tab));
    }

    [Fact]
    public void AnOptedOutTunerNeverGoesToTheSheet()
    {
        var book = Book("K1Z Bard");
        book.Seen(Seen(Details, ("A", 700), ("A", 700)), T0);
        book.Code("179646498", T0.AddSeconds(2));
        Assert.Equal(SheetNews.OptedOut, book.Seen(Seen(Details), T0.AddSeconds(4)).News);
        Assert.Equal(SheetNews.None, book.Seen(Seen(Scrolled), T0.AddSeconds(6)).News);
    }

    [Fact]
    public void TheOptOutFileGivesItsKeys()
    {
        const string yaml = "# Tuners who asked to leave\n# more comments\n'Some Tuner': 2026-10-01 by email\nOther_One: 2026-11-02 # note\n  nested: no\n";
        Assert.Equal(new[] { "Some Tuner", "Other_One" }, OptOutList.Parse(yaml));
        Assert.Empty(OptOutList.Parse("# only comments\n"));
    }
}
