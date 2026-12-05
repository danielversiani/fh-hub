using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The overlay of upcoming races (ADR-0030). The lines are what the app's OCR read on the owner's
/// prints of 2026-12-04 (2000×1124, game in English), with where they were; no player's name.
/// </summary>
public sealed class RaceTests
{
    private const int W = 2000, H = 1124;

    private static RouteShape Route(string name, string kind) => new RouteShape
    {
        id = name.ToLowerInvariant().Replace(' ', '-').Replace(".", ""),
        name = name,
        kind = kind,
        shape = new List<double[]> { new[] { 0.0, 0.0 }, new[] { 1.0, 1.0 } },
    };

    private static readonly RouteShape[] Routes =
    {
        Route("Legend Island Circuit", "circuit"),
        Route("Legend Island Cross Country Circuit", "circuit"),
        Route("Legend Island Trail", "sprint"),
        Route("Daikoku Circuit", "circuit"),
        Route("Daikoku Chase Street Race", "sprint"),
        Route("Highway Circuit", "circuit"),
        Route("Seaside Park Sprint", "sprint"),
        Route("Shikisai Sprint", "sprint"),
        Route("Hokubu Circuit", "circuit"),
        Route("Hokubu Trail", "sprint"),
        Route("Hokubu Ascent Street Race", "sprint"),
        Route("Festival Sprint", "sprint"),
        Route("Horizon Festival Drag Strip", "sprint"),
        Route("Shimanoyama Circuit", "circuit"),
        Route("Shimanoyama Sprint", "sprint"),
        Route("Shimanoyama Cross Country", "sprint"),
    };

    private static readonly RouteNames Names = new RouteNames(Routes);

    private static OcrLine L(string text, float x, float y, float w = 200, float h = 30) => new OcrLine(text, new Box(x, y, w, h));

    /// <summary>Print 78: the sign-up when joining the 2nd of 3 races (the OCR read "2/3" as "213").</summary>
    private static readonly OcrLine[] SignUpJoining2 =
    {
        L("Event Sign Up", 430, 145),
        L("Joining Horizon Play Racing 213 - 43.3 KM", 419, 209, 450),
        L("Legend Island Circuit", 546, 270, 226),
        L("14.2 KM - 3 LAPS", 545, 303, 166),
        L("Summer I Late Afternoon I Clear", 424, 340, 297),
        L("In Progress", 1049, 270, 116),
        L("02", 357, 443, 32),
        L("Daikoku Circuit", 545, 407, 165),
        L("8.1 KM - 3 LAPS", 545, 440, 152),
        L("Up Next", 1084, 407, 80),
        L("03", 356, 581, 32),
        L("Highway Circuit", 545, 545, 168),
        L("21.0 KM - 3 LAPS", 545, 578, 166),
        L("Road Racing", 1221, 707, 178),
        L("3 Events", 1553, 709, 74),
        L("43.3 km", 1561, 729, 66),
    };

    /// <summary>Print 83: the sign-up at the start of a championship, with two sprints.</summary>
    private static readonly OcrLine[] SignUpStart =
    {
        L("Event Sign Up", 430, 145),
        L("Joining Horizon Play Racing 1/3", 419, 209, 340),
        L("- 23.0 KM", 766, 209, 100),
        L("Seaside Park Sprint", 545, 269, 205),
        L("7.3 KM", 545, 303, 70),
        L("Up Next", 1084, 270, 80),
        L("02", 357, 443, 32),
        L("Daikoku Circuit", 546, 407, 165),
        L("8.1 KM - 3 LAPS", 545, 440, 152),
        L("03", 356, 581, 32),
        L("Shikisai Sprint", 545, 544, 160),
        L("7.7 KM", 545, 578, 70),
    };

    /// <summary>Print 80: the screen before the start of race 2 of 3 (the drivers' names left out).</summary>
    private static readonly OcrLine[] Lobby =
    {
        L("A 700 2017 Chevrolet Camaro ZL1", 47, 50, 420),
        L("Daikoku Circuit", 357, 178, 228),
        L("Driver", 421, 245, 64),
        L("Car", 732, 245, 40),
        L("Class", 1107, 245, 58),
        L("Event 213", 1421, 245, 120),
        L("Lexus RC F", 727, 300, 106),
        L("A' 700", 1110, 300, 80),
        L("Chevy Camaro '17", 727, 357, 182),
        L("A', 700", 1110, 357, 80),
        L("BMW M4 '21", 727, 413, 120),
        L("All 700", 1110, 413, 80),
        L("Ford Mustang '24", 727, 750, 168),
        L("A' 700", 1110, 750, 80),
        L("Circuit Race", 1398, 645, 166),
        L("3 Laps - 2.7 km", 1414, 792, 134),
        L("Get to the front of the pack in this", 1316, 845, 296),
    };

    [Fact]
    public void Reads_the_sign_up_when_joining_a_championship_midway()
    {
        var screen = RaceReader.Read(SignUpJoining2, W, H, Names);
        Assert.NotNull(screen);
        Assert.Equal(RaceScreenKind.SignUp, screen!.Kind);
        Assert.Equal(2, screen.Number);
        Assert.Equal(3, screen.Total);
        Assert.Equal(new[] { "legend-island-circuit", "daikoku-circuit", "highway-circuit" }, screen.Rows.Select(r => r.Route?.id));
        Assert.Equal(new double?[] { 14.2, 8.1, 21.0 }, screen.Rows.Select(r => r.Km));
        Assert.All(screen.Rows, r => Assert.Equal(3, r.Laps));
        Assert.Equal(209f, screen.Header!.Value.Y);
    }

    [Fact]
    public void Reads_a_sign_up_with_sprints_and_a_split_header()
    {
        var screen = RaceReader.Read(SignUpStart, W, H, Names)!;
        Assert.Equal(RaceScreenKind.SignUp, screen.Kind);
        Assert.Equal(1, screen.Number);
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, screen.Rows.Select(r => r.Route?.id));
        Assert.Equal(new int?[] { null, 3, null }, screen.Rows.Select(r => r.Laps));
    }

    [Fact]
    public void Reads_the_screen_before_the_start_with_its_class()
    {
        var screen = RaceReader.Read(Lobby, W, H, Names)!;
        Assert.Equal(RaceScreenKind.Lobby, screen.Kind);
        Assert.Equal(2, screen.Number);
        Assert.Equal(3, screen.Total);
        var row = Assert.Single(screen.Rows);
        Assert.Equal("daikoku-circuit", row.Route?.id);
        Assert.Equal(3, row.Laps);
        Assert.Equal(8.1, row.Km!.Value, 3);
        Assert.Equal("A", screen.Class);
        Assert.Equal(700, screen.Pi);
    }

    [Fact]
    public void Reads_the_same_screens_in_another_language_by_their_layout()
    {
        // Made-up Portuguese words in the same places: only numbers, names and places count.
        var signUp = new[]
        {
            L("Inscrição no evento", 430, 145),
            L("Entrando em Horizon Play Corrida 2/3 - 43,3 KM", 419, 209, 450),
            L("Circuito Legend Island", 546, 270, 226),
            L("14,2 KM - 3 VOLTAS", 545, 303, 166),
            L("Em andamento", 1049, 270, 116),
            L("Circuito Daikoku", 545, 407, 165),
            L("8,1 KM - 3 VOLTAS", 545, 440, 152),
            L("Circuito Highway", 545, 545, 168),
            L("21,0 KM - 3 VOLTAS", 545, 578, 166),
        };
        var screen = RaceReader.Read(signUp, W, H, Names)!;
        Assert.Equal(2, screen.Number);
        Assert.Equal(new[] { "legend-island-circuit", "daikoku-circuit", "highway-circuit" }, screen.Rows.Select(r => r.Route?.id));
        Assert.Equal(14.2, screen.Rows[0].Km);
    }

    [Theory]
    [InlineData("Legend Island Circuit", true, "legend-island-circuit")]
    [InlineData("Legend Island Cross Country Circuit", true, "legend-island-cross-country-circuit")]
    [InlineData("Legend Isiand Circuit", null, "legend-island-circuit")]
    [InlineData("Circuito Cross Country Legend Island", true, "legend-island-cross-country-circuit")]
    [InlineData("Circuito Legend Island", true, "legend-island-circuit")]
    [InlineData("Trilha Legend Island", false, "legend-island-trail")]
    [InlineData("Trilha Hokubu", false, "hokubu-trail")]
    [InlineData("Corrida de Rua Hokubu Ascent", false, "hokubu-ascent-street-race")]
    [InlineData("Circuito Hokubu", true, "hokubu-circuit")]
    public void Finds_a_route_by_its_name_even_translated_or_misread(string text, bool? circuit, string id)
    {
        Assert.Equal(id, Names.Find(text, circuit)?.id);
    }

    [Theory]
    [InlineData("Joining Horizon Play Racing", null)]
    [InlineData("Summer / Late Afternoon / Clear", null)]
    [InlineData("Legend Island", null)]
    [InlineData("Lexus RC F", null)]
    public void Leaves_out_what_is_no_route_or_could_be_two(string text, bool? circuit)
    {
        Assert.Null(Names.Find(text, circuit));
    }

    [Theory]
    [InlineData("Event 2/3", 2, 3)]
    [InlineData("Event 213", 2, 3)]
    [InlineData("Joining Horizon Play Racing 1/3", 1, 3)]
    [InlineData("Evento 3l3", 3, 3)]
    public void Reads_the_race_number_and_total(string text, int number, int total)
    {
        Assert.True(RaceReader.ReadFraction(text, out var n, out var t));
        Assert.Equal((number, total), (n, t));
    }

    [Theory]
    [InlineData("21.0 KM - 3 LAPS")]
    [InlineData("Ford Mustang '24")]
    [InlineData("Event 211")]
    [InlineData("43.3 km")]
    public void A_length_or_a_car_is_no_race_number(string text)
    {
        Assert.False(RaceReader.ReadFraction(text, out _, out _));
    }

    [Fact]
    public void Reads_lengths_and_laps_in_any_order_and_in_miles()
    {
        Assert.True(RaceReader.ReadLength("3 Laps - 2.7 km", out var km, out var laps));
        Assert.Equal((2.7, 3), (km, laps!.Value));
        Assert.True(RaceReader.ReadLength("7.3 KM", out km, out laps));
        Assert.Null(laps);
        Assert.True(RaceReader.ReadLength("5 mi", out km, out _));
        Assert.Equal(8.05, km, 2);
        Assert.False(RaceReader.ReadLength("Road Racing", out _, out _));
    }

    [Fact]
    public void A_screen_with_one_route_name_and_no_fraction_is_neither()
    {
        var lines = new[] { L("Daikoku Circuit", 545, 407), L("8.1 KM - 3 LAPS", 545, 440) };
        Assert.Null(RaceReader.Read(lines, W, H, Names));
    }

    // --- The championship ---

    private static readonly DateTime T0 = new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc);

    private static Packet Racing(float distance, float speedKmh = 150f) => new Packet
    {
        IsRaceOn = true,
        CarOrdinal = 412,
        CarClass = 3,
        CurrentLap = 30f,
        DistanceTraveled = distance,
        Speed = speedKmh / 3.6f,
    };

    private static Packet Roaming(float speedKmh) => new Packet { IsRaceOn = true, CarOrdinal = 412, Speed = speedKmh / 3.6f };

    [Fact]
    public void A_championship_joined_midway_marks_the_race_in_progress_as_not_raced()
    {
        var tracker = new ChampionshipTracker();
        var screen = RaceReader.Read(SignUpJoining2, W, H, Names)!;
        screen.Class = "A";
        tracker.Seen(screen, T0);
        var view = tracker.View(T0)!;
        Assert.Equal(new[] { RaceState.Missed, RaceState.Now, RaceState.Later }, view.Slots.Select(s => s.State));
        Assert.True(view.AtSignUp);
        Assert.Equal("A", view.Class);
    }

    [Fact]
    public void A_race_driven_to_its_end_makes_the_next_one_now_and_the_last_ends_it()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        var t = T0.AddMinutes(1);
        // Race 1 is a sprint: one route's worth of distance.
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        var view = tracker.View(t)!;
        Assert.False(view.AtSignUp);
        Assert.Equal(new[] { RaceState.Done, RaceState.Now, RaceState.Later }, view.Slots.Select(s => s.State));

        // The screen before race 2 agrees; race 2 has 3 laps: one lap's worth is not the end.
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, t);
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        Assert.Equal(RaceState.Now, tracker.View(t)!.Slots[1].State);
        for (var d = 6000f; d <= 17900f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        Assert.Equal(new[] { RaceState.Done, RaceState.Done, RaceState.Now }, tracker.View(t)!.Slots.Select(s => s.State));

        // Race 3: the clock stops after the run and stays stopped.
        for (var d = 0f; d <= 5000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        for (var i = 0; i < 25; i++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        var over = tracker.View(t)!;
        Assert.True(over.Over);
        Assert.All(over.Slots, s => Assert.Equal(RaceState.Done, s.State));
        Assert.Null(tracker.View(t + ChampionshipTracker.OverShows));
    }

    [Fact]
    public void The_screen_before_the_start_alone_starts_a_championship_with_only_that_race()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, T0);
        var view = tracker.View(T0)!;
        Assert.Equal(new[] { RaceState.Done, RaceState.Now, RaceState.Later }, view.Slots.Select(s => s.State));
        Assert.Equal(new[] { null, "daikoku-circuit", null }, view.Slots.Select(s => s.Route?.id));
        Assert.Equal("A", view.Class);
    }

    [Fact]
    public void Free_roam_or_a_long_silence_ends_the_championship()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        var t = T0;
        for (var i = 0; i < 80; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.NotNull(tracker.View(t));
        for (var i = 0; i < 15; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.Null(tracker.View(t));

        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        Assert.NotNull(tracker.View(T0.AddMinutes(9)));
        Assert.Null(tracker.View(T0 + ChampionshipTracker.Forgotten));
    }

    [Fact]
    public void Reading_the_same_sign_up_again_keeps_the_states()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpJoining2, W, H, Names)!, T0);
        var again = RaceReader.Read(SignUpJoining2, W, H, Names)!;
        again.Number = 1;
        tracker.Seen(again, T0.AddSeconds(2));
        Assert.Equal(new[] { RaceState.Missed, RaceState.Now, RaceState.Later }, tracker.View(T0.AddSeconds(2))!.Slots.Select(s => s.State));
    }

    [Fact]
    public void The_box_shows_with_the_car_standing_at_the_sign_up_and_hides_when_it_moves()
    {
        var frame = new Frame { Races = new RacesBoard(), Fresh = true, Packet = Roaming(0.4f) };
        Assert.True(BoxRules.ShouldShow(BoxKind.Races, frame));
        frame.Packet = Roaming(30f);
        Assert.False(BoxRules.ShouldShow(BoxKind.Races, frame));
        frame.Packet = Racing(100f, speedKmh: 0f);
        Assert.False(BoxRules.ShouldShow(BoxKind.Races, frame));
        frame.Packet = new Packet();
        Assert.True(BoxRules.ShouldShow(BoxKind.Races, frame));
        frame.Races.Visible = false;
        Assert.False(BoxRules.ShouldShow(BoxKind.Races, frame));
        frame.Races = null;
        Assert.False(BoxRules.ShouldShow(BoxKind.Races, frame));
    }

    // --- The car to pick ---

    private static List<RaceSlot> Slots() => new List<RaceSlot>
    {
        new RaceSlot { Number = 1, Route = Routes[6], State = RaceState.Now },              // Seaside Park Sprint
        new RaceSlot { Number = 2, Route = Routes[3], Laps = 3, State = RaceState.Later },  // Daikoku Circuit
        new RaceSlot { Number = 3, Route = Routes[7], State = RaceState.Later },            // Shikisai Sprint
    };

    private static DrivenTime T(int car, string route, bool lap, double s, int cls = 3) =>
        new DrivenTime { CarOrdinal = car, CarClass = cls, RouteId = route, IsLap = lap, Seconds = s };

    [Fact]
    public void Suggests_the_cars_fastest_on_every_route_then_the_others()
    {
        var times = new[]
        {
            T(1, "seaside-park-sprint", false, 200), T(1, "daikoku-circuit", true, 60), T(1, "shikisai-sprint", false, 210),
            T(1, "daikoku-circuit", true, 58),
            T(2, "seaside-park-sprint", false, 195), T(2, "daikoku-circuit", true, 62), T(2, "shikisai-sprint", false, 205),
            T(3, "seaside-park-sprint", false, 190), T(3, "daikoku-circuit", true, 57),
            // Another class, a lap of a sprint route and a route not in the championship do not count.
            T(4, "seaside-park-sprint", false, 100, cls: 4), T(4, "daikoku-circuit", true, 20, cls: 4), T(4, "shikisai-sprint", false, 100, cls: 4),
            T(5, "seaside-park-sprint", true, 50), T(5, "hokubu-circuit", true, 40),
        };
        var rows = CarPick.Rank(times, Slots(), carClass: 3);
        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(r => r.CarOrdinal));
        Assert.Equal(200 + 58 * 3 + 210, rows[0].Seconds, 3);
        Assert.Equal(0.0, rows[0].Gap);
        Assert.Equal(186.0 + 400 - (174 + 410), rows[1].Gap, 3);
        Assert.False(rows[2].Complete);
        Assert.Equal((2, 3), (rows[2].Routes, rows[2].Of));

        var offMeta = CarPick.Rank(times, Slots(), carClass: 3, hide: car => car == 1);
        Assert.Equal(new[] { 2, 3 }, offMeta.Select(r => r.CarOrdinal));
        Assert.Equal(0.0, offMeta[0].Gap);
    }

    [Fact]
    public void A_race_not_raced_is_left_out_of_the_suggestion()
    {
        var slots = Slots();
        slots[0].State = RaceState.Missed;
        var rows = CarPick.Rank(new[] { T(3, "daikoku-circuit", true, 57), T(3, "shikisai-sprint", false, 200) }, slots, carClass: 3);
        Assert.True(Assert.Single(rows).Complete);
    }

    // --- The app's own routes ---

    private static string RoutesFile()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "src", "ForzaPaddock.App", "Data", "routes.json");
            if (File.Exists(file)) return file;
        }
        throw new FileNotFoundException("routes.json");
    }

    [Fact]
    public void The_names_in_the_prints_are_routes_of_the_app_and_14_draw_as_lines()
    {
        var routes = Presets.Json.Read<List<RouteShape>>(File.ReadAllText(RoutesFile()))!;
        var names = new RouteNames(routes);
        foreach (var name in new[] { "Legend Island Circuit", "Daikoku Circuit", "Highway Circuit", "Seaside Park Sprint", "Shikisai Sprint" })
            Assert.Equal(name, names.Find(name)?.name);
        Assert.Equal(14, routes.Count(RouteDrawing.InOrder));
        // Every route's name finds itself, among all 91.
        Assert.All(routes, r => Assert.Equal(r.id, names.Find(r.name, r.IsCircuit)?.id));
    }
}
