using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// OCR lines as the Windows OCR read the owner's screenshots of 2026-11-27 (game in English, a
/// 2000×837 capture). Only the lines that matter and some neighbours are kept: no gamertag or credits.
/// </summary>
public class ScreenTests
{
    private const int W = 2000, H = 837;

    private static OcrLine L(float x, float y, float w, float h, string text) => new(text, new Box(x, y, w, h));

    private static readonly OcrLine[] MyCars =
    {
        L(298, 36, 413, 23, "A' 700 2010 Lamborghini Murciélago LP 670-4 SV"),
        L(366, 85, 92, 22, "My Cars"),
        L(409, 182, 94, 21, "LAMBORGHINI"),
        L(355, 389, 50, 19, "Speed"),
        L(637, 130, 111, 15, "CURRENT CAR"),
        L(583, 173, 141, 17, "GO LP 670-4 SV"),
        L(625, 193, 145, 15, "2010 LAMBORGHINI"),
        L(863, 130, 64, 15, "ABARTH"),
        L(915, 172, 101, 18, "124 SPIDER"),
        L(916, 193, 98, 14, "2017 ABARTH"),
        L(1414, 172, 153, 18, "INTEGRA A-SPEC"),
        L(1444, 193, 93, 15, "2023 ACURA"),
    };

    private static readonly OcrLine[] Tunes =
    {
        L(355, 84, 67, 18, "Tunes"),
        L(439, 130, 80, 14, "TRENDING"),
        L(563, 129, 137, 15, "ALL TIME GREATS"),
        L(403, 170, 228, 18, "Road Allround Widebody"),
        L(399, 222, 235, 21, "MURCIÉLAGO LP 670-4 SV"),
        L(432, 253, 168, 17, "2010 LAMBORGHINI"),
        L(502, 456, 55, 15, "LetzeLU"),
        L(879, 170, 120, 14, "Performance"),
        L(741, 308, 55, 16, "Handling"),
        L(748, 428, 45, 13, "Launch"),
        L(351, 502, 82, 14, "Tuner Rank"),
        L(662, 501, 19, 15, "20"),
        L(352, 543, 94, 15, "Date Created"),
        L(595, 543, 86, 15, "11/26/2026"),
        L(1195, 298, 44, 15, "Power"),
    };

    /// <summary>The car choice before an event (2026-11-27), with the app's own box in the corner.</summary>
    private static readonly OcrLine[] CarSelect =
    {
        L(298, 36, 413, 23, "A 700 2010 Lamborghini Murciélago LP 670-4 SV"),
        L(366, 85, 117, 22, "Car Select"),
        L(30, 108, 90, 8, "TUNES NO FORZA PADDOCK"),
        L(30, 118, 220, 12, "2010 Lamborghini Murciélago LP 670-4 SV"),
        L(431, 130, 118, 15, "ASTON MARTIN"),
        L(674, 130, 38, 15, "AUDI"),
        L(634, 172, 126, 19, "RS E-TRON GT"),
        L(660, 192, 75, 15, "2021 AUDI"),
        L(901, 172, 108, 19, "RS 3 SEDAN"),
        L(917, 192, 77, 15, "2020 AUDI"),
    };

    private static readonly OcrLine[] Search =
    {
        L(950, 259, 100, 23, "Search"),
        L(759, 313, 144, 16, "Performance Class"),
        L(758, 437, 58, 15, "Creator"),
        L(758, 519, 88, 16, "Share Code"),
        L(1061, 519, 81, 15, "Enter Text"),
    };

    [Fact]
    public void ReadsTheTuneOnTheTunesScreen()
    {
        var info = ScreenParser.Read(Tunes, W, H, null);
        Assert.Equal(ScreenKind.Tunes, info.Kind);
        Assert.Equal(2010, info.CarYear);
        Assert.Equal("LAMBORGHINI MURCIÉLAGO LP 670-4 SV", info.CarText);
        Assert.Equal("Road Allround Widebody", info.TuneName);
        Assert.Equal("LetzeLU", info.TuneCreator);
    }

    [Fact]
    public void ReadsTheHighlightedCardOnMyCars()
    {
        var info = ScreenParser.Read(MyCars, W, H, new Box(568, 160, 260, 196));
        Assert.Equal(ScreenKind.CarList, info.Kind);
        Assert.Equal(2010, info.CarYear);
        Assert.Equal("LAMBORGHINI GO LP 670-4 SV", info.CarText);

        // Another card highlighted.
        var other = ScreenParser.Read(MyCars, W, H, new Box(1365, 160, 250, 190));
        Assert.Equal(2023, other.CarYear);
        Assert.Equal("ACURA INTEGRA A-SPEC", other.CarText);
    }

    [Fact]
    public void WithoutAHighlightMyCarsNamesTheCurrentCar()
    {
        var info = ScreenParser.Read(MyCars, W, H, null);
        Assert.Equal(ScreenKind.CarList, info.Kind);
        Assert.Equal(2010, info.CarYear);
        Assert.Equal("Lamborghini Murciélago LP 670-4 SV", info.CarText);
    }

    [Fact]
    public void ReadsTheCarChoiceBeforeAnEvent()
    {
        var info = ScreenParser.Read(CarSelect, W, H, new Box(568, 160, 260, 196));
        Assert.Equal(ScreenKind.CarList, info.Kind);
        Assert.Equal(2021, info.CarYear);
        Assert.Equal("AUDI RS E-TRON GT", info.CarText);
        // The top bar: the car the player has now.
        Assert.Equal("A", info.CurrentClass);
        Assert.Equal(700, info.CurrentPi);
        Assert.Equal(2010, info.CurrentYear);
        Assert.Equal("Lamborghini Murciélago LP 670-4 SV", info.CurrentText);

        // Without the frame, the title still says it is a car list: the top bar's car.
        var bare = ScreenParser.Read(CarSelect, W, H, null);
        Assert.Equal(ScreenKind.CarList, bare.Kind);
        Assert.Equal(2010, bare.CarYear);
    }

    [Fact]
    public void ReadsTheTopBarOnTheOtherScreens()
    {
        var info = ScreenParser.Read(MyCars, W, H, new Box(568, 160, 260, 196));
        Assert.Equal("A", info.CurrentClass);
        Assert.Equal(700, info.CurrentPi);
        Assert.Equal("Lamborghini Murciélago LP 670-4 SV", info.CurrentText);
        Assert.Null(ScreenParser.Read(Tunes, W, H, null).CurrentPi);
    }

    [Fact]
    public void OtherScreensAreNotRead()
    {
        Assert.Equal(ScreenKind.None, ScreenParser.Read(Search, W, H, null).Kind);
        Assert.Equal(ScreenKind.None, ScreenParser.Read(Array.Empty<OcrLine>(), W, H, null).Kind);
    }

    private static TuneCatalog Catalog() => new()
    {
        cars =
        {
            new CatalogCar { id = "2010-lamborghini-murcielago-lp-670-4-sv", name = "2010 Lamborghini Murciélago LP 670-4 SV", year = 2010, make = "Lamborghini", model = "Murciélago LP 670-4 SV" },
            new CatalogCar { id = "2010-audi-r8-coupe-5-2-fsi-quattro", name = "2010 Audi R8 Coupé 5.2 FSI quattro", year = 2010, make = "Audi", model = "R8 Coupé 5.2 FSI quattro" },
            new CatalogCar { id = "2012-lamborghini-aventador-lp700-4", name = "2012 Lamborghini Aventador LP700-4", year = 2012, make = "Lamborghini", model = "Aventador LP700-4" },
            new CatalogCar { id = "2023-acura-integra-a-spec", name = "2023 Acura Integra A-Spec", year = 2023, make = "Acura", model = "Integra A-Spec" },
        },
        tunes =
        {
            new CatalogTune { id = "sc-880277117", car = "2010-lamborghini-murcielago-lp-670-4-sv", code = "880277117", name = "A Allround", tuner = "k1z-bard", tunerName = "K1Z Bard", cls = "A", surface = "road", score = 0.4 },
            new CatalogTune { id = "nc-1", car = "2010-lamborghini-murcielago-lp-670-4-sv", name = "S1 Grip", tuner = "esv-lawrence", tunerName = "ESV Lawrence", cls = "S1", surface = "road", tier = "t1", score = 0.7 },
            new CatalogTune { id = "sc-109207577", car = "2010-lamborghini-murcielago-lp-670-4-sv", code = "109207577", name = "What the fricker?", tuner = "thedannny", tunerName = "TheDannny", cls = "A", surface = "road", recommended = true, score = 0.2 },
        },
    };

    [Fact]
    public void FindsTheCarFromWhatTheScreenSays()
    {
        var catalog = Catalog();
        Assert.Equal("2010-lamborghini-murcielago-lp-670-4-sv", catalog.FindCar(2010, "LAMBORGHINI GO LP 670-4 SV")?.id);
        Assert.Equal("2010-lamborghini-murcielago-lp-670-4-sv", catalog.FindCar(2010, "Lamborghini Murciélago LP 670-4 SV")?.id);
        Assert.Equal("2023-acura-integra-a-spec", catalog.FindCar(2023, "ACURA INTEGRA A-SPEC")?.id);
        // A year with no such car, or words of no car: unsure, so nothing.
        Assert.Null(catalog.FindCar(2011, "LAMBORGHINI GO LP 670-4 SV"));
        Assert.Null(catalog.FindCar(2010, "ABARTH 124 SPIDER"));
    }

    [Fact]
    public void ListsTheForzaPaddockPicksFirst()
    {
        var tunes = Catalog().TunesFor("2010-lamborghini-murcielago-lp-670-4-sv");
        Assert.Equal(new[] { "What the fricker?", "S1 Grip", "A Allround" }, tunes.Select(t => t.name));
        Assert.Empty(Catalog().TunesFor("2012-lamborghini-aventador-lp700-4"));
    }

    [Fact]
    public void NamesTheSheetsATuneComesFrom()
    {
        Assert.Equal("Noa, Kleis", new CatalogTune { sources = new() { "noa-miyako", "kleis" } }.Sources());
        Assert.Equal("Letz", new CatalogTune { sources = new() { "letzelu-shirakawa" } }.Sources());
        Assert.Equal("LogikJ", new CatalogTune { sources = new() { "logikj", "logikj-playlist" } }.Sources());
        Assert.Equal("new-sheet", new CatalogTune { sources = new() { "new-sheet" } }.Sources());
        Assert.Equal("", new CatalogTune().Sources());
    }

    [Fact]
    public void JudgesTheTuneOnScreen()
    {
        var catalog = Catalog();
        const string car = "2010-lamborghini-murcielago-lp-670-4-sv";
        Assert.Equal(TuneMatch.NotListed, catalog.Judge(car, "Road Allround Widebody", "LetzeLU").Match);
        var listed = catalog.Judge(car, "A Allround", "K1Z Bard");
        Assert.Equal(TuneMatch.Listed, listed.Match);
        Assert.Equal("880277117", listed.Tune?.code);
        Assert.Equal(TuneMatch.TunerListed, catalog.Judge(car, "Drift Build", "k1z bard").Match);
        Assert.Equal(TuneMatch.Unknown, catalog.Judge(car, "A Allround", null).Match);
    }

    [Fact]
    public void TheTunesBoxShowsOnTheTunesScreenAndForCarsTheSiteKnows()
    {
        var catalog = Catalog();
        bool Shows(ScreenContext? s) => BoxRules.ShouldShow(BoxKind.Tunes, new Frame { Screen = s });
        Assert.False(Shows(null));
        Assert.True(Shows(ScreenContext.Build(ScreenParser.Read(Tunes, W, H, null), catalog)));
        Assert.True(Shows(ScreenContext.Build(ScreenParser.Read(MyCars, W, H, new Box(568, 160, 260, 196)), catalog)));
        // A card the site does not know (the Abarth is not in this catalog): no box.
        Assert.False(Shows(ScreenContext.Build(ScreenParser.Read(MyCars, W, H, new Box(840, 160, 250, 190)), catalog)));
        Assert.False(Shows(ScreenContext.Build(ScreenParser.Read(Search, W, H, null), catalog)));
        // Without the site's data the box says so.
        Assert.True(Shows(ScreenContext.Build(ScreenParser.Read(MyCars, W, H, null), null)));

        var context = ScreenContext.Build(ScreenParser.Read(Tunes, W, H, null), catalog);
        Assert.Equal("2010-lamborghini-murcielago-lp-670-4-sv", context.Car?.id);
        Assert.Equal(TuneMatch.NotListed, context.Verdict?.Match);
        Assert.Equal(3, context.Tunes.Count);
    }

    /// <summary>A grid of white cards with a thin lime frame around one of them, as bytes.</summary>
    private static byte[] Picture(int column, int row, int width = 1720, int height = 720)
    {
        var bgra = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (inX, inY) = (x % 240, y % 190);
                var card = inX < 220 && inY < 170;
                var edge = inX < 2 || inX >= 218 || inY < 2 || inY >= 168;
                var lime = card && edge && x / 240 == column && y / 190 == row;
                var (b, g, r) = lime ? (2, 255, 202) : card ? (255, 255, 255) : (110, 120, 40);
                var at = (y * width + x) * 4;
                bgra[at] = (byte)b;
                bgra[at + 1] = (byte)g;
                bgra[at + 2] = (byte)r;
                bgra[at + 3] = 255;
            }
        }
        return bgra;
    }

    private static ScreenLook Look(byte[] bgra, params Box[] covered) => ScreenLook.Of(bgra, 1720, 720, 1720 * 4, covered);

    [Fact]
    public void AScreenWithNothingNewIsNotReadAgain()
    {
        var read = Look(Picture(2, 1));
        Assert.True(Look(Picture(2, 1)).AddsNothingTo(read));
        Assert.False(Look(Picture(2, 1)).AddsNothingTo(null));

        // A counter in the corner (a frames-per-second number) is not a new screen.
        var counter = Picture(2, 1);
        for (var y = 2; y < 12; y++)
            for (var x = 1650; x < 1690; x++)
                counter[(y * 1720 + x) * 4 + 1] = 0;
        Assert.True(Look(counter).AddsNothingTo(read));

        // Another card is chosen, and only the thin frame tells.
        Assert.False(Look(Picture(3, 1)).AddsNothingTo(read));
        Assert.False(Look(Picture(2, 2)).AddsNothingTo(read));
        // Another size of screen.
        Assert.False(ScreenLook.Of(Picture(2, 1, 1280), 1280, 720, 1280 * 4, new Box[0]).AddsNothingTo(read));
    }

    [Fact]
    public void TheHighlightedCardAloneTellsAnotherCar()
    {
        // The card at column 2, row 1, frame included (2026-12-12: looked at every 0.4 s on a car list).
        var card = new Box(480, 190, 220, 170);
        ScreenLook Part(byte[] bgra) => ScreenLook.OfPart(bgra, 1720, 720, 1720 * 4, card, new Box[0]);
        var read = Part(Picture(2, 1));
        Assert.True(Part(Picture(2, 1)).AddsNothingTo(read));
        // A shine on the car's picture is the same card.
        var shine = Picture(2, 1);
        for (var y = 260; y < 263; y++)
            for (var x = 560; x < 563; x++)
                shine[(y * 1720 + x) * 4] = 0;
        Assert.True(Part(shine).AddsNothingTo(read));
        // Another car's name in the same frame (the grid scrolled under it).
        var name = Picture(2, 1);
        for (var y = 330; y < 342; y++)
            for (var x = 500; x < 580; x++)
                name[(y * 1720 + x) * 4] = name[(y * 1720 + x) * 4 + 1] = name[(y * 1720 + x) * 4 + 2] = 20;
        Assert.False(Part(name).AddsNothingTo(read));
        // The frame moved off this card.
        Assert.False(Part(Picture(3, 1)).AddsNothingTo(read));
        // A whole screen's look is another thing.
        Assert.False(Look(Picture(2, 1)).AddsNothingTo(read));
    }

    [Fact]
    public void TheAppsOwnBoxesAreNotAChangeInTheScreen()
    {
        // Over the chosen card (column 2, row 1), whole.
        var box = new Box(460, 180, 260, 200);
        var read = Look(Picture(2, 1));
        // The box came up over the card: what can still be seen is the same.
        Assert.True(Look(Picture(2, 1), box).AddsNothingTo(read));
        // Another card is chosen, outside the box.
        Assert.False(Look(Picture(4, 1), box).AddsNothingTo(read));
        // It was read with the box in the way, and the box is gone: there is something new to see.
        Assert.False(Look(Picture(2, 1)).AddsNothingTo(Look(Picture(2, 1), box)));
        // Nothing can be seen at all: it cannot be called the same.
        Assert.False(Look(Picture(600, 200), new Box(0, 0, 1720, 720)).AddsNothingTo(read));
    }

    [Fact]
    public void OneBadReadingDoesNotHideTheBoxes()
    {
        var catalog = Catalog();
        ScreenContext Of(ScreenInfo info) => ScreenContext.Build(info, catalog);
        var car = Of(ScreenParser.Read(MyCars, W, H, new Box(568, 160, 260, 196)));
        var tunes = Of(ScreenParser.Read(Tunes, W, H, null));
        var nothing = Of(new ScreenInfo());
        Assert.NotNull(car.Car);
        Assert.NotNull(tunes.Car);

        var hold = new ScreenHold();
        Assert.Same(nothing, hold.Take(nothing));
        Assert.False(hold.Unsure);

        // Something to show comes up at once, and so does another screen.
        Assert.Same(car, hold.Take(car));
        Assert.Same(tunes, hold.Take(tunes));

        // One bad reading: the box stays, and the app reads again soon.
        Assert.Same(tunes, hold.Take(nothing));
        Assert.True(hold.Unsure);
        Assert.Same(tunes, hold.Take(tunes));
        Assert.False(hold.Unsure);

        // Two in a row: the player left that screen.
        Assert.Same(tunes, hold.Take(nothing));
        Assert.Same(nothing, hold.Take(nothing));
        Assert.False(hold.Unsure);

        // Driving, or another window in front: nothing is kept.
        hold.Take(car);
        hold.Clear();
        Assert.Null(hold.Shown);
        Assert.Same(nothing, hold.Take(nothing));
    }

    [Fact]
    public void FindsTheFrameInABandOfTheScreenWithTheScreensSizes()
    {
        // 2026-12-12 (review): a look at the card copies only a band of the screen around it.
        const int w = 400, h = 200, stride = w * 4;
        var pixels = new byte[stride * h];
        void Lime(int x, int y)
        {
            var i = y * stride + x * 4;
            pixels[i] = 2;
            pixels[i + 1] = 255;
            pixels[i + 2] = 202;
            pixels[i + 3] = 255;
        }
        for (var y = 40; y < 150; y++)
        {
            for (var x = 100; x < 104; x++) Lime(x, y);
            for (var x = 196; x < 200; x++) Lime(x, y);
        }
        for (var x = 100; x < 200; x++)
        {
            for (var y = 40; y < 44; y++) Lime(x, y);
            for (var y = 146; y < 150; y++) Lime(x, y);
        }
        byte[] Band(int x0, int y0, int bw, int bh)
        {
            var band = new byte[bw * 4 * bh];
            for (var y = 0; y < bh; y++) Buffer.BlockCopy(pixels, (y0 + y) * stride + x0 * 4, band, y * bw * 4, bw * 4);
            return band;
        }
        var whole = Highlight.Find(pixels, w, h, stride);
        Assert.NotNull(whole);
        // A band 160 wide: the frame is more than half of it, but not of the screen.
        var part = Band(70, 10, 160, 180);
        Assert.Null(Highlight.Find(part, 160, 180, 160 * 4));
        var found = Highlight.Find(part, 160, 180, 160 * 4, w, h);
        Assert.NotNull(found);
        Assert.Equal(whole!.Value.X, found!.Value.X + 70);
        Assert.Equal(whole.Value.Y, found.Value.Y + 10);
        Assert.Equal(whole.Value.Width, found.Value.Width);
        Assert.Equal(whole.Value.Height, found.Value.Height);
        // A band that cuts the frame finds none: the whole screen is read then.
        Assert.Null(Highlight.Find(Band(150, 10, 200, 180), 200, 180, 200 * 4, w, h));
    }

    [Fact]
    public void FindsTheLimeFrameAroundTheChosenCard()
    {
        const int w = 400, h = 200, stride = w * 4;
        var pixels = new byte[stride * h];
        void Clear(int x, int y) => Array.Clear(pixels, y * stride + x * 4, 4);
        void Lime(int x, int y)
        {
            var i = y * stride + x * 4;
            pixels[i] = 2;
            pixels[i + 1] = 255;
            pixels[i + 2] = 202;
            pixels[i + 3] = 255;
        }
        // A tab's underline (a horizontal bar) and a card's frame.
        for (var x = 20; x < 380; x++) for (var y = 10; y < 13; y++) Lime(x, y);
        for (var y = 40; y < 150; y++)
        {
            for (var x = 100; x < 104; x++) Lime(x, y);
            for (var x = 196; x < 200; x++) Lime(x, y);
        }
        for (var x = 100; x < 200; x++)
        {
            for (var y = 40; y < 44; y++) Lime(x, y);
            for (var y = 146; y < 150; y++) Lime(x, y);
        }
        // Rounded corners, as in the game: the sides start 6 px below the top edge.
        for (var y = 40; y < 46; y++)
        {
            for (var x = 100; x < 104; x++) Clear(x, y);
            for (var x = 196; x < 200; x++) Clear(x, y);
        }
        // The app's own box: a lime stripe down its left edge, taller than a card. Not a frame.
        for (var y = 20; y < 190; y++) for (var x = 10; x < 13; x++) Lime(x, y);
        // A lime car in a card: lime in a blob, no frame.
        for (var y = 60; y < 120; y++) for (var x = 250; x < 330; x++) Lime(x, y);
        var frame = Highlight.Find(pixels, w, h, stride);
        Assert.NotNull(frame);
        Assert.InRange(frame!.Value.X, 99, 102);
        Assert.InRange(frame.Value.Right, 194, 200);
        Assert.InRange(frame.Value.Y, 39, 44);
        Assert.InRange(frame.Value.Bottom, 144, 150);

        Assert.Null(Highlight.Find(new byte[stride * h], w, h, stride));

        // Only the stripe and the lime car: no frame.
        Array.Clear(pixels);
        for (var y = 20; y < 190; y++) for (var x = 10; x < 13; x++) Lime(x, y);
        for (var y = 60; y < 120; y++) for (var x = 250; x < 330; x++) Lime(x, y);
        Assert.Null(Highlight.Find(pixels, w, h, stride));
    }
}
