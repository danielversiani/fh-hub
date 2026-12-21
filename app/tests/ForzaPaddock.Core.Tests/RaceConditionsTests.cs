using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// A race's season, time of day and weather from the sign-up (the owner, 2026-12-19). The English lines are what the app's
/// OCR read on his prints of 2026-12-04 (2000×1124); the Portuguese words are the natural ones, not seen on a screen yet.
/// </summary>
public sealed class RaceConditionsTests
{
    private const int W = 2000, H = 1124;

    private static RouteShape Route(string name, string kind) => new RouteShape { id = name.ToLowerInvariant().Replace(' ', '-'), name = name, kind = kind };

    private static readonly RouteNames Names = new RouteNames(new[]
    {
        Route("Legend Island Circuit", "circuit"), Route("Daikoku Circuit", "circuit"), Route("Highway Circuit", "circuit"),
        Route("Seaside Park Sprint", "sprint"), Route("Shikisai Sprint", "sprint"),
    });

    private static OcrLine L(string text, float x, float y, float w = 200, float h = 20) => new OcrLine(text, new Box(x, y, w, h));

    /// <summary>The two prints' sign-ups with their conditions, in the order the OCR gave the lines.</summary>
    private static List<OcrLine> Joining2() => new List<OcrLine>
    {
        L("02", 357, 443, 32),
        L("Event Sign Up", 430, 145),
        L("Joining Horizon Play Racing 213 - 43.3 KM", 419, 209, 449),
        L("Legend Island Circuit", 546, 270, 227),
        L("14.2 KM - 3 LAPS", 545, 303, 166),
        L("Summer I Late Afternoon I Clear", 424, 340, 298),
        L("Daikoku Circuit", 545, 407, 165),
        L("8.1 KM - 3 LAPS", 545, 440, 152),
        L("Summer / Evening I Cloudy", 425, 478, 246),
        L("Highway Circuit", 545, 545, 170),
        L("21.0 KM - 3 LAPS", 545, 578, 166),
        L("Summer / Early Afternoon I Cloudy", 425, 616, 317),
        L("In Progress", 1049, 270, 115),
        L("Up Next", 1084, 407, 80),
        L("HORIZON", 1218, 617, 88),
    };

    private static List<OcrLine> Start() => new List<OcrLine>
    {
        L("Joining Horizon Play Racing 1/3", 419, 209, 340),
        L("Seaside Park Sprint", 545, 269, 213),
        L("7.3 KM", 545, 303, 64),
        L("Winter / Early Afternoon / Clear", 424, 341, 288),
        L("Daikoku Circuit", 546, 407, 164),
        L("8.1 KM - 3 LAPS", 545, 440, 152),
        L("Winter / Morning I Cloudy", 424, 478, 235),
        L("Shikisai Sprint", 545, 544, 156),
        L("7.7 KM", 545, 578, 61),
        L("Up Next", 1084, 270, 80),
        L("Winter / Sunrise I Cloudy", 424, 616, 228),
    };

    private static string[] Conditions(IReadOnlyList<OcrLine> lines) =>
        RaceReader.Read(lines, W, H, Names)!.Rows.Select(r => r.Conditions.ToString()).ToArray();

    [Fact]
    public void Reads_the_conditions_of_every_race_on_the_owners_prints()
    {
        Assert.Equal(new[] { "Summer/LateAfternoon/Clear", "Summer/Evening/Cloudy", "Summer/EarlyAfternoon/Cloudy" }, Conditions(Joining2()));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy", "Winter/Sunrise/Cloudy" }, Conditions(Start()));
    }

    [Theory]
    // What the OCR makes of the slashes, of the capitals and of a letter or two.
    [InlineData("Summer / Late Afternoon / Clear", "Summer/LateAfternoon/Clear")]
    [InlineData("SUMMER | LATE AFTERNOON | CLEAR", "Summer/LateAfternoon/Clear")]
    [InlineData("Summer l Late Afternoon l CIear", "Summer/LateAfternoon/Clear")]
    [InlineData("SummerILate AfternoonlClear", "Summer/LateAfternoon/Clear")]
    [InlineData("Summer Late Afternoon Clear", "Summer/LateAfternoon/Clear")]
    [InlineData("  Sumner  /Late  Afternoom/  Clear ", "Summer/LateAfternoon/Clear")]
    [InlineData("Winter 1 Night 1 Snow", "Winter/Night/Snow")]
    [InlineData("Autumn / Sunset / Light Rain", "Autumn/Sunset/LightRain")]
    [InlineData("Fall / Midday / Fog", "Autumn/Midday/Fog")]
    [InlineData("Spring / Afternoon / Heavy Rain", "Spring/Afternoon/HeavyRain")]
    [InlineData("Spring / Morning / Partly Cloudy", "Spring/Morning/PartlyCloudy")]
    [InlineData("Summer / Night / Thunderstorm", "Summer/Night/Storm")]
    // In Portuguese, with the accents or without.
    [InlineData("Verão / Fim de tarde / Limpo", "Summer/LateAfternoon/Clear")]
    [InlineData("Verao I Inicio da tarde I Nublado", "Summer/EarlyAfternoon/Cloudy")]
    [InlineData("Inverno / Noite / Neve", "Winter/Night/Snow")]
    [InlineData("Inverno / Manhã / Tempestade de neve", "Winter/Morning/Blizzard")]
    [InlineData("Outono / Amanhecer / Neblina", "Autumn/Sunrise/Fog")]
    [InlineData("Primavera / Entardecer / Chuva", "Spring/Sunset/Rain")]
    [InlineData("Primavera / Tarde / Chuva forte", "Spring/Afternoon/HeavyRain")]
    [InlineData("Outono / Anoitecer / Tempestade", "Autumn/Evening/Storm")]
    // What is not known stays blank.
    [InlineData("Summer", "Summer/?/?")]
    [InlineData("Winter / Morning", "Winter/Morning/?")]
    [InlineData("Summer / Witching Hour / Clear", "Summer/?/Clear")]
    [InlineData("Summer / Evening / Meteors", "Summer/Evening/?")]
    [InlineData("Zomer / Evening / Cloudy", "?/Evening/Cloudy")]
    // The season's piece missing: the whole time of day, not the end of it (the review of 2026-12-19).
    [InlineData("Late Afternoon / Clear", "?/LateAfternoon/Clear")]
    [InlineData("Early Afternoon I Cloudy", "?/EarlyAfternoon/Cloudy")]
    [InlineData("Early Afternoom I Cloudy", "?/EarlyAfternoon/Cloudy")]
    [InlineData("Sunrise I Cloudy", "?/Sunrise/Cloudy")]
    [InlineData("Evening / Cloudy", "?/Evening/Cloudy")]
    [InlineData("/ Late Afternoon / Clear", "?/LateAfternoon/Clear")]
    [InlineData("I Night I Rain", "?/Night/Rain")]
    [InlineData("Zomer / Late Afternoon / Clear", "?/LateAfternoon/Clear")]
    [InlineData("Fim de tarde / Limpo", "?/LateAfternoon/Clear")]
    [InlineData("Light Rain", "?/?/?")]
    [InlineData("I Light Rain", "?/?/?")]
    // The time's piece missing: "light rain" is not "night, rain".
    [InlineData("Summer / Light Rain", "Summer/?/LightRain")]
    [InlineData("Summer I Light Rain", "Summer/?/LightRain")]
    [InlineData("Summer / Lighl Rain", "Summer/?/LightRain")]
    [InlineData("Winter / Light Snow", "Winter/?/Snow")]
    [InlineData("Summer / Night / Light Rain", "Summer/Night/LightRain")]
    [InlineData("Summer / Night / Rain", "Summer/Night/Rain")]
    [InlineData("Summer / Nighl / Rain", "Summer/Night/Rain")]
    [InlineData("Summer / Rain", "Summer/?/Rain")]
    [InlineData("Verão / Chuva fraca", "Summer/?/LightRain")]
    [InlineData("Evening", "?/?/?")]
    [InlineData("Clear", "?/?/?")]
    [InlineData("Daikoku Circuit", "?/?/?")]
    [InlineData("8.1 KM - 3 LAPS", "?/?/?")]
    [InlineData("", "?/?/?")]
    public void Reads_a_line_of_three_parts(string text, string expected) => Assert.Equal(expected, RaceConditions.Read(text).ToString());

    [Fact]
    public void A_line_in_pieces_or_missing_changes_only_its_own_row()
    {
        var lines = Start();
        lines.RemoveAll(l => l.Text.StartsWith("Winter / Morning", StringComparison.Ordinal));
        lines.Remove(lines.Single(l => l.Text == "Winter / Sunrise I Cloudy"));
        lines.Add(L("Sunrise I Cloudy", 500, 617, 150));
        lines.Add(L("Winter /", 424, 616, 70));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "?/?/?", "Winter/Sunrise/Cloudy" }, Conditions(lines));

        // A line far to the right, level with a row's conditions, is not them.
        lines = Start();
        lines.RemoveAll(l => l.Text.StartsWith("Winter / Morning", StringComparison.Ordinal));
        lines.Add(L("Summer / Night / Rain", 1221, 478));
        Assert.Equal("?/?/?", Conditions(lines)[1]);
    }

    [Fact]
    public void A_missing_row_leaves_the_others_their_own_conditions()
    {
        var lines = Start();
        lines.RemoveAll(l => l.Text == "Daikoku Circuit" || l.Text == "8.1 KM - 3 LAPS");
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "?/?/?", "Winter/Sunrise/Cloudy" }, Conditions(lines));
    }

    private static readonly DateTime T0 = new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_championship_keeps_the_conditions_and_fills_what_a_read_missed()
    {
        var tracker = new ChampionshipTracker();
        var first = Start();
        first.RemoveAll(l => l.Text.StartsWith("Winter / Morning", StringComparison.Ordinal));
        tracker.Seen(RaceReader.Read(first, W, H, Names)!, T0);
        Assert.False(tracker.View(T0)!.Slots[1].Conditions.Any);
        tracker.Seen(RaceReader.Read(Start(), W, H, Names)!, T0.AddSeconds(1));
        // A later read without them takes nothing away.
        tracker.Seen(RaceReader.Read(first, W, H, Names)!, T0.AddSeconds(2));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy", "Winter/Sunrise/Cloudy" },
                     tracker.View(T0.AddSeconds(2))!.Slots.Select(s => s.Conditions.ToString()));
        Assert.Null(tracker.View(T0.AddSeconds(2))!.Pi);

        // The screen before the start has no such line: they stay, and the class's PI comes with it.
        var lobby = new[]
        {
            L("Seaside Park Sprint", 357, 178), L("A 700", 1110, 300, 80), L("A 700", 1110, 357, 80), L("Event 1/3", 1421, 245, 120), L("7.3 km", 1414, 792, 134),
        };
        tracker.Seen(RaceReader.Read(lobby, W, H, Names)!, T0.AddSeconds(40));
        var view = tracker.View(T0.AddSeconds(40))!;
        Assert.Equal("Winter/Morning/Cloudy", view.Slots[1].Conditions.ToString());
        Assert.Equal(("A", 700), (view.Class, view.Pi));
    }

    [Fact]
    public void A_championship_first_seen_before_a_start_takes_the_conditions_of_the_sign_up_read_before()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(Start(), W, H, Names)!, T0);
        // The car took long to choose: the championship is forgotten, its sign-up is not.
        var later = T0.AddMinutes(4);
        Assert.Null(tracker.View(later));
        tracker.Seen(RaceReader.Read(new[] { L("Seaside Park Sprint", 357, 178), L("Event 1/3", 1421, 245, 120), L("7.3 km", 1414, 792, 134) }, W, H, Names)!, later);
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy", "Winter/Sunrise/Cloudy" },
                     tracker.View(later)!.Slots.Select(s => s.Conditions.ToString()));
    }

    /// <summary>The sign-up at the start, with the conditions of race 1 and race 2 as given.</summary>
    private static RaceScreen Read(string first, string second)
    {
        var lines = Start();
        lines.RemoveAll(l => l.Text.StartsWith("Winter / Early Afternoon", StringComparison.Ordinal) || l.Text.StartsWith("Winter / Morning", StringComparison.Ordinal));
        if (first.Length > 0) lines.Add(L(first, 424, 341));
        if (second.Length > 0) lines.Add(L(second, 424, 478));
        return RaceReader.Read(lines, W, H, Names)!;
    }

    private static string[] Shown(ChampionshipTracker tracker, DateTime at) => tracker.View(at)!.Slots.Take(2).Select(s => s.Conditions.ToString()).ToArray();

    [Fact]
    public void A_wrong_first_read_is_corrected_by_two_that_agree_and_one_bad_read_changes_nothing()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(Read("Summer / Night / Rain", "Winter / Morning / Cloudy"), T0);
        Assert.False(tracker.Unsettled);
        tracker.Seen(Read("Winter / Early Afternoon / Clear", "Winter / Morning / Cloudy"), T0.AddSeconds(1));
        Assert.Equal(new[] { "Summer/Night/Rain", "Winter/Morning/Cloudy" }, Shown(tracker, T0.AddSeconds(1)));
        Assert.True(tracker.Unsettled);
        tracker.Seen(Read("Winter / Early Afternoon / Clear", "Winter / Morning / Cloudy"), T0.AddSeconds(2));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy" }, Shown(tracker, T0.AddSeconds(2)));
        Assert.False(tracker.Unsettled);

        // One bad read between good ones, and a read without the line, change nothing.
        tracker.Seen(Read("Summer / Night / Fog", ""), T0.AddSeconds(3));
        tracker.Seen(Read("Winter / Early Afternoon / Clear", ""), T0.AddSeconds(4));
        tracker.Seen(Read("Summer / Night / Fog", "Winter / Morning / Cloudy"), T0.AddSeconds(5));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy" }, Shown(tracker, T0.AddSeconds(5)));

        // The sign-up kept apart has the settled ones too, and the screen before the start does not bring the old ones back.
        var lobby = RaceReader.Read(new[] { L("Seaside Park Sprint", 357, 178), L("Event 1/3", 1421, 245, 120), L("7.3 km", 1414, 792, 134) }, W, H, Names)!;
        tracker.Seen(lobby, T0.AddSeconds(30));
        tracker.Seen(lobby, T0.AddSeconds(31));
        Assert.Equal(new[] { "Winter/EarlyAfternoon/Clear", "Winter/Morning/Cloudy" }, Shown(tracker, T0.AddSeconds(31)));
        Assert.Null(tracker.View(T0.AddMinutes(8)));
        tracker.Seen(lobby, T0.AddMinutes(8));
        Assert.DoesNotContain("Summer", string.Join(" ", Shown(tracker, T0.AddMinutes(8))));
    }

    [Fact]
    public void The_same_routes_in_other_weather_do_not_keep_the_older_championships_conditions()
    {
        // Called off and still in the box: the new sign-up settles in.
        var tracker = new ChampionshipTracker();
        tracker.Seen(Read("Summer / Night / Rain", "Summer / Night / Fog"), T0);
        var soon = T0.AddMinutes(2);
        tracker.Seen(Read("Winter / Morning / Clear", ""), soon);
        tracker.Seen(Read("Winter / Morning / Clear", ""), soon.AddSeconds(1));
        Assert.Equal("Winter/Morning/Clear", Shown(tracker, soon.AddSeconds(1))[0]);

        // Forgotten by the box, its sign-up still kept apart: none of it comes back at the start.
        tracker = new ChampionshipTracker();
        tracker.Seen(Read("Summer / Night / Rain", "Summer / Night / Fog"), T0);
        var later = T0.AddMinutes(5);
        Assert.Null(tracker.View(later));
        tracker.Seen(Read("Winter / Morning / Clear", ""), later);
        var lobby = RaceReader.Read(new[] { L("Seaside Park Sprint", 357, 178), L("Event 1/3", 1421, 245, 120), L("7.3 km", 1414, 792, 134) }, W, H, Names)!;
        tracker.Seen(lobby, later.AddSeconds(40));
        Assert.Equal(new[] { "Winter/Morning/Clear", "?/?/?" }, Shown(tracker, later.AddSeconds(40)));
    }

    [Fact]
    public void A_short_read_whose_route_is_not_known_gives_its_conditions_to_no_race()
    {
        // Of four races, the first slid out with the fraction, and race 2's name misread: that row could be race 1 or race 2.
        var lines = Start();
        lines.RemoveAll(l => l.Text.StartsWith("Joining", StringComparison.Ordinal) || l.Box.Y < 400);
        lines[lines.FindIndex(l => l.Text == "Daikoku Circuit")] = L("D@1k0xx C1rq", 546, 407, 164);
        lines.Add(L("Highway Circuit", 545, 682, 170));
        lines.Add(L("21.0 KM - 3 LAPS", 545, 715, 166));
        var tracker = new ChampionshipTracker();
        var four = Start();
        four[0] = L("Joining Horizon Play Racing 1/4", 419, 209, 340);
        four.RemoveAll(l => l.Text.StartsWith("Winter", StringComparison.Ordinal));
        four.Add(L("Highway Circuit", 545, 682, 170));
        four.Add(L("21.0 KM - 3 LAPS", 545, 715, 166));
        tracker.Seen(RaceReader.Read(four, W, H, Names)!, T0);
        var piece = RaceReader.Read(lines, W, H, Names)!;
        Assert.Null(piece.Rows[0].Route);
        Assert.Equal("Winter/Morning/Cloudy", piece.Rows[0].Conditions.ToString());
        tracker.Seen(piece, T0.AddSeconds(1));
        Assert.Equal(new[] { "?/?/?", "?/?/?", "Winter/Sunrise/Cloudy", "?/?/?" }, tracker.View(T0.AddSeconds(1))!.Slots.Select(s => s.Conditions.ToString()));
    }

    /// <summary>A picture with a square of one colour and a white drawing in its middle.</summary>
    private static byte[] Square(Box at, (byte r, byte g, byte b) colour)
    {
        var pixels = new byte[W * H * 4];
        for (var y = (int)at.Y; y <= (int)at.Bottom; y++)
            for (var x = (int)at.X; x <= (int)at.Right; x++)
            {
                double dx = (x - at.X) / at.Width - 0.5, dy = (y - at.Y) / at.Height - 0.5;
                var white = dx * dx + dy * dy < 0.09;
                var i = (y * W + x) * 4;
                pixels[i] = white ? (byte)255 : colour.b;
                pixels[i + 1] = white ? (byte)255 : colour.g;
                pixels[i + 2] = white ? (byte)255 : colour.r;
            }
        return pixels;
    }

    [Theory]
    [InlineData(255, 182, 0, RaceSeason.Summer)]
    [InlineData(42, 205, 255, RaceSeason.Winter)]
    // Colours never seen on a print say nothing.
    [InlineData(240, 120, 180, null)]
    [InlineData(200, 90, 20, null)]
    [InlineData(255, 255, 255, null)]
    public void The_squares_colour_says_only_the_two_seasons_seen(int r, int g, int b, RaceSeason? expected)
    {
        var lines = Start();
        lines.RemoveAll(l => l.Text.StartsWith("Winter / Morning", StringComparison.Ordinal));
        lines.Add(L("Xyzzy / Morning / Cloudy", 424, 478));
        var screen = RaceReader.Read(lines, W, H, Names)!;
        Assert.Null(screen.Rows[1].Conditions.Season);
        // Beside the route's name on print 83: from (424, 407), 52 pixels.
        RaceReader.ReadSeasons(screen, Square(new Box(424, 407, 52, 52), ((byte)r, (byte)g, (byte)b)), W, H, W * 4);
        Assert.Equal(expected, screen.Rows[1].Conditions.Season);
        Assert.Equal(RaceTime.Morning, screen.Rows[1].Conditions.Time);
        // A season read in the line is not replaced.
        Assert.Equal(RaceSeason.Winter, screen.Rows[0].Conditions.Season);
    }

    [Fact]
    public void The_track_and_the_conditions_show_by_default_also_in_settings_saved_before()
    {
        var options = Json.Read<BoxOptions>("{\"races\":\"Focus\"}")!;
        Assert.True(options.racesTrack);
        Assert.True(options.racesConditions);
        options.racesTrack = options.racesConditions = false;
        var back = Json.Read<BoxOptions>(Json.Write(options))!;
        Assert.False(back.racesTrack);
        Assert.False(back.racesConditions);
    }
}
