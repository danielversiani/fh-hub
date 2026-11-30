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
