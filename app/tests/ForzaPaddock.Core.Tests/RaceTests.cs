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
        // A speed on the tunes or garage screens is no length.
        Assert.False(RaceReader.ReadLength("309.4 km/h", out _, out _));
        Assert.False(RaceReader.ReadLength("Top speed 250 km / h", out _, out _));
    }

    /// <summary><see cref="SignUpStart"/> without the lines of the given routes (a row caught sliding out, or missed).</summary>
    private static OcrLine[] SignUpWithout(params string[] names)
    {
        var lines = SignUpStart.ToList();
        foreach (var name in names)
        {
            var at = lines.FindIndex(l => l.Text == name);
            lines.RemoveRange(at, 2);
        }
        return lines.ToArray();
    }

    /// <summary><see cref="Lobby"/> for another route, race and length.</summary>
    private static OcrLine[] LobbyOf(string route, string fraction, string length) =>
        Lobby.Select(l => l.Text == "Daikoku Circuit" ? new OcrLine(route, l.Box)
            : l.Text == "Event 213" ? new OcrLine(fraction, l.Box)
            : l.Text == "3 Laps - 2.7 km" ? new OcrLine(length, l.Box)
            : l).ToArray();

    [Fact]
    public void A_sign_up_read_with_a_row_missing_keeps_the_total_and_the_places()
    {
        var screen = RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!;
        Assert.True(screen.Partial);
        Assert.Equal((1, 3), (screen.Number, screen.Total));
        Assert.Equal(new[] { "seaside-park-sprint", null, "shikisai-sprint" }, screen.Rows.Select(r => r.Route?.id));

        // The first row missing: the fraction is further up, and the rows still go to their places.
        screen = RaceReader.Read(SignUpWithout("Seaside Park Sprint"), W, H, Names)!;
        Assert.True(screen.Partial);
        Assert.Equal(new[] { null, "daikoku-circuit", "shikisai-sprint" }, screen.Rows.Select(r => r.Route?.id));
        Assert.Equal(new double?[] { null, 8.1, 7.7 }, screen.Rows.Select(r => r.Km));

        // Read whole: as before.
        Assert.False(RaceReader.Read(SignUpStart, W, H, Names)!.Partial);
    }

    [Fact]
    public void A_screen_not_read_whole_is_read_again_and_the_log_has_route_ids_only()
    {
        var whole = RaceReader.Read(SignUpStart, W, H, Names)!;
        Assert.True(whole.Whole);
        Assert.False(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!.Whole);
        Assert.True(RaceReader.Read(Lobby, W, H, Names)!.Whole);
        Assert.Equal("sign-up 1/3 [seaside-park-sprint 7.3 km, daikoku-circuit 8.1 km 3 laps, shikisai-sprint 7.7 km]", whole.Describe());
        // The screen before the start lists the drivers and their cars: none of it goes to the log.
        Assert.Equal("screen before race 2/3 daikoku-circuit 8.1 km 3 laps class A", RaceReader.Read(Lobby, W, H, Names)!.Describe());
        // A sign-up sliding in with no route name read yet still looks like one.
        Assert.True(RaceReader.LooksLikeOne(new[] { L("Joining Horizon Play Racing 1/3", 419, 209), L("7.3 KM", 545, 303) }));
        Assert.False(RaceReader.LooksLikeOne(new[] { L("Top speed 309.4 km/h", 100, 100), L("Tunes 1/3", 100, 200) }));
    }

    [Fact]
    public void A_short_read_of_the_sign_up_never_replaces_the_one_read_whole()
    {
        // The owner, 2026-12-09: after choosing a new car the box knew only race 1. The sign-up's last
        // read, as it slid away, had 2 of its 3 rows and made a championship of 2 races; the screen
        // before race 1 ("1/3") then did not fit it and started one that knew only race 1.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        tracker.Seen(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!, T0.AddSeconds(1));
        // A shorter read whose fraction was missed too.
        var noFraction = SignUpWithout("Shikisai Sprint").Where(l => !l.Text.StartsWith("Joining")).ToArray();
        tracker.Seen(RaceReader.Read(noFraction, W, H, Names)!, T0.AddSeconds(2));
        tracker.CarMenus(T0.AddSeconds(10));
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, T0.AddSeconds(60));
        var view = tracker.View(T0.AddSeconds(60))!;
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, view.Slots.Select(s => s.Route?.id));
        Assert.Equal(new[] { RaceState.Now, RaceState.Later, RaceState.Later }, view.Slots.Select(s => s.State));
    }

    [Fact]
    public void The_screen_before_the_start_takes_the_routes_of_the_sign_up_read_before_it()
    {
        // The sign-up read, then the championship forgotten (free roam with the new car), or replaced:
        // the screen before race 1 starts it again with every route the sign-up said.
        var log = new List<string>();
        var tracker = new ChampionshipTracker { Log = log.Add };
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        var t = T0;
        for (var i = 0; i < 35; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.Null(tracker.View(t));
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, t);
        var view = tracker.View(t)!;
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, view.Slots.Select(s => s.Route?.id));
        Assert.Contains(log, l => l.Contains("routes from the sign-up"));

        // Joined midway: the race before the one joined stays "not raced" when the lobby of race 2 comes alone.
        tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpJoining2, W, H, Names)!, T0);
        t = T0;
        for (var k = 0; k < 35; k++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, t);
        view = tracker.View(t)!;
        Assert.Equal(new[] { "legend-island-circuit", "daikoku-circuit", "highway-circuit" }, view.Slots.Select(s => s.Route?.id));
        Assert.Equal(new[] { RaceState.Missed, RaceState.Now, RaceState.Later }, view.Slots.Select(s => s.State));
    }

    [Fact]
    public void A_finished_championships_sign_up_is_not_taken_by_the_next_one()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        var t = DriveAll(tracker, T0.AddMinutes(1));
        Assert.True(tracker.View(t)!.Over);
        // Its own sign-up read again after the last race: left aside, and not kept either.
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, t.AddSeconds(30));
        Assert.True(tracker.View(t.AddSeconds(30))!.Over);
        Assert.Null(tracker.View(t + ChampionshipTracker.OverShows));
        // Another championship whose race 1 is also Seaside Park, its sign-up not read: only that race.
        t = t + ChampionshipTracker.OverShows + TimeSpan.FromSeconds(10);
        Assert.True(t - T0 < ChampionshipTracker.SignUpKept);
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, t);
        var view = tracker.View(t)!;
        Assert.Equal(new[] { "seaside-park-sprint", null, null }, view.Slots.Select(s => s.Route?.id));
    }

    [Fact]
    public void A_sign_up_with_no_route_in_common_is_not_taken_for_the_finished_championships_own()
    {
        // A finished championship that knew only its race 2 (started by the screen before it).
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, T0);
        var t = T0.AddSeconds(30);
        for (var d = 0f; d <= 17900f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        for (var k = 0; k < 5; k++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        Assert.True(tracker.View(t)!.Over);
        // The next sign-up, its row 2 not read: nothing in common, so it is a new championship.
        tracker.Seen(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!, t.AddSeconds(30));
        var view = tracker.View(t.AddSeconds(30))!;
        Assert.False(view.Over);
        Assert.True(view.AtSignUp);
        Assert.Equal(new[] { "seaside-park-sprint", null, "shikisai-sprint" }, view.Slots.Select(s => s.Route?.id));
    }

    [Fact]
    public void The_packet_at_a_lap_line_does_not_end_the_next_race_too()
    {
        // Race 2's route not read: it is taken as a sprint and ends after one lap's worth. The packet
        // without the clock that comes at every lap line used to let the rest of the circuit end race
        // 3 as well.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!, T0);
        var t = T0.AddMinutes(1);
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        for (var k = 0; k < 10; k++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        Assert.Equal(new[] { RaceState.Done, RaceState.Done, RaceState.Now }, tracker.View(t)!.Slots.Select(s => s.State));
        // The lap line, then laps 2 and 3 of the same circuit.
        tracker.Packet(Roaming(150f), t);
        t = t.AddSeconds(0.1);
        for (var d = 6000f; d <= 17900f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        Assert.Equal(RaceState.Now, tracker.View(t)!.Slots[2].State);
        Assert.False(tracker.View(t)!.Over);
    }

    [Fact]
    public void A_circuit_taken_for_a_sprint_keeps_the_championship_for_its_other_laps()
    {
        // Race 2's route not read, so it ends after one lap's worth; its other laps take more than the
        // 5 minutes after which a championship with nothing seen is forgotten (review, 2026-12-09).
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!, T0);
        var t = T0.AddSeconds(30);
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, t);
        for (var d = 0f; d <= 6000f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        for (var k = 0; k < 20; k++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        for (var d = 0f; d <= 17900f; d += 100f, t = t.AddSeconds(3))
        {
            tracker.Packet(Racing(d), t);
            Assert.NotNull(tracker.View(t));
        }
        Assert.Equal("shikisai-sprint", tracker.View(t)!.Slots[2].Route?.id);
    }

    [Fact]
    public void A_short_read_without_its_fraction_fills_the_place_not_read()
    {
        // The sign-up sliding in, its row 2 missed, then sliding out with rows 2 and 3 and no fraction:
        // the short read fills the place, and never makes a championship of 2 races.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpWithout("Daikoku Circuit"), W, H, Names)!, T0);
        var slidingOut = SignUpWithout("Seaside Park Sprint").Where(l => !l.Text.StartsWith("Joining")).ToArray();
        var piece = RaceReader.Read(slidingOut, W, H, Names)!;
        Assert.Equal((2, false), (piece.Total, piece.Header.HasValue));
        tracker.Seen(piece, T0.AddSeconds(1));
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, tracker.View(T0.AddSeconds(1))!.Slots.Select(s => s.Route?.id));
        // Forgotten while the car is chosen: the screen before race 1 takes the routes from the sign-up kept.
        var t = T0.AddSeconds(1);
        for (var i = 0; i < 35; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, t);
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, tracker.View(t)!.Slots.Select(s => s.Route?.id));
    }

    [Fact]
    public void The_same_sign_up_read_again_from_race_1_does_not_mark_race_1_not_raced()
    {
        // A sign-up joined at race 2 and left; the same routes signed up again from race 1 within the
        // 10 minutes the sign-up is kept. Race 1 is raced, then the screen before race 2 comes.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpJoining2, W, H, Names)!, T0);
        var t = T0;
        for (var i = 0; i < 35; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.Null(tracker.View(t));
        var fromStart = SignUpJoining2.Select(l => l.Text.StartsWith("Joining") ? new OcrLine("Joining Horizon Play Racing 1/3 - 43.3 KM", l.Box) : l).ToArray();
        tracker.Seen(RaceReader.Read(fromStart, W, H, Names)!, t);
        tracker.Seen(RaceReader.Read(LobbyOf("Legend Island Circuit", "Event 1/3", "3 Laps - 4.7 km"), W, H, Names)!, t);
        for (var d = 0f; d <= 17900f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        for (var k = 0; k < 5; k++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, t);
        Assert.Equal(new[] { RaceState.Done, RaceState.Now, RaceState.Later }, tracker.View(t)!.Slots.Select(s => s.State));
    }

    [Fact]
    public void A_championship_left_after_its_start_lends_no_routes_to_the_next()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, T0.AddSeconds(30));
        // The player left it: the tunes screen after the start.
        tracker.CarMenus(T0.AddSeconds(60));
        Assert.Null(tracker.View(T0.AddSeconds(60)));
        // Another championship whose race 1 is also Seaside Park, its sign-up not read: only that race.
        tracker.Seen(RaceReader.Read(LobbyOf("Seaside Park Sprint", "Event 1/3", "7.3 km"), W, H, Names)!, T0.AddMinutes(4));
        Assert.Equal(new[] { "seaside-park-sprint", null, null }, tracker.View(T0.AddMinutes(4))!.Slots.Select(s => s.Route?.id));
    }

    [Theory]
    [InlineData("A 718 2017 Chevrolet Camaro ZL1")]
    [InlineData("Level 113")]
    public void A_car_or_a_number_far_from_the_routes_is_not_their_fraction(string top)
    {
        // The real fraction not read: the car's "A 718" in the top bar reads as "7/8" (review, 2026-12-09).
        var lines = new[] { L(top, 47, 50, 420) }.Concat(SignUpStart.Where(l => !l.Text.StartsWith("Joining"))).ToArray();
        var screen = RaceReader.Read(lines, W, H, Names)!;
        Assert.Null(screen.Header);
        Assert.Equal((0, 3), (screen.Number, screen.Total));
        Assert.Equal(new[] { "seaside-park-sprint", "daikoku-circuit", "shikisai-sprint" }, screen.Rows.Select(r => r.Route?.id));
        // One route alone takes only its own "1/1", never a row of a longer sign-up.
        var one = new[] { L("Something 1/3", 419, 209, 300), L("Daikoku Circuit", 545, 407), L("8.1 KM - 3 LAPS", 545, 440) };
        Assert.Null(RaceReader.Read(one, W, H, Names));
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
        for (var i = 0; i < 25; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.NotNull(tracker.View(t));
        for (var i = 0; i < 10; i++, t = t.AddSeconds(1)) tracker.Packet(Roaming(60f), t);
        Assert.Null(tracker.View(t));

        // Once a race is on its way, a long silence (the podium, the loading screens) is allowed.
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, T0);
        Assert.NotNull(tracker.View(T0.AddMinutes(4)));
        Assert.Null(tracker.View(T0 + ChampionshipTracker.Forgotten));
    }

    [Fact]
    public void A_sign_up_that_never_starts_is_forgotten_sooner()
    {
        // The owner, 2026-12-08: a championship called off for want of players left the box up.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        Assert.NotNull(tracker.View(T0.AddMinutes(2)));
        Assert.Null(tracker.View(T0 + ChampionshipTracker.SignUpForgotten));
    }

    [Fact]
    public void The_garage_or_the_tunes_screen_ends_a_started_championship_but_not_a_sign_up()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        // Choosing the car and its tune at the sign-up.
        tracker.CarMenus(T0.AddSeconds(20));
        Assert.NotNull(tracker.View(T0.AddSeconds(20)));
        // After a race, the garage or the tunes screen means it is over.
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, T0.AddMinutes(1));
        tracker.CarMenus(T0.AddMinutes(3));
        Assert.Null(tracker.View(T0.AddMinutes(3)));
    }

    /// <summary>Races 1 to 3 of <see cref="SignUpStart"/> driven to their ends (a sprint, 3 laps, a sprint).</summary>
    private static DateTime DriveAll(ChampionshipTracker tracker, DateTime t)
    {
        foreach (var length in new[] { 6000f, 17900f, 6000f })
        {
            for (var d = 0f; d <= length; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
            for (var i = 0; i < 5; i++, t = t.AddSeconds(1)) tracker.Packet(new Packet(), t);
        }
        return t;
    }

    [Fact]
    public void The_screens_after_a_race_do_not_bring_it_back()
    {
        // The owner, 2026-12-08: the box stayed after a championship. The results after a race can
        // read like the screen before it.
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, T0);
        var t = T0.AddMinutes(1);
        for (var d = 0f; d <= 17900f; d += 100f, t = t.AddSeconds(1)) tracker.Packet(Racing(d), t);
        var finished = t;
        Assert.Equal(new[] { RaceState.Done, RaceState.Done, RaceState.Now }, tracker.View(t)!.Slots.Select(s => s.State));

        // The screen of race 2, read again and again: race 2 stays done, and it keeps nothing alive.
        for (; t < finished.AddMinutes(4); t = t.AddSeconds(30)) tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, t);
        Assert.Equal(RaceState.Done, tracker.View(t)!.Slots[1].State);
        Assert.Null(tracker.View(finished + ChampionshipTracker.Forgotten));
    }

    [Fact]
    public void A_championship_over_is_not_started_again_by_its_own_screens()
    {
        var tracker = new ChampionshipTracker();
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, T0);
        var t = DriveAll(tracker, T0.AddMinutes(1));
        Assert.True(tracker.View(t)!.Over);

        // The routes or a race of it read on the screens after the last race.
        tracker.Seen(RaceReader.Read(SignUpStart, W, H, Names)!, t.AddSeconds(30));
        tracker.Seen(RaceReader.Read(Lobby, W, H, Names)!, t.AddSeconds(40));
        var view = tracker.View(t.AddSeconds(40))!;
        Assert.True(view.Over);
        Assert.False(view.AtSignUp);
        Assert.Null(tracker.View(t + ChampionshipTracker.OverShows));
    }

    [Fact]
    public void A_screen_with_a_fraction_and_a_length_but_no_route_starts_nothing()
    {
        var lines = Lobby.Select(l => l.Text == "Daikoku Circuit" ? new OcrLine("Championship Results", l.Box) : l).ToArray();
        var screen = RaceReader.Read(lines, W, H, Names);
        Assert.NotNull(screen);
        Assert.Null(screen!.Rows[0].Route);
        var tracker = new ChampionshipTracker();
        tracker.Seen(screen, T0);
        Assert.Null(tracker.View(T0));
    }

    [Fact]
    public void A_number_on_a_sprints_line_does_not_make_it_a_circuit()
    {
        // The owner, 2026-12-08: a sprint was drawn closed, with a straight line from its end to its start.
        var lines = (OcrLine[])SignUpStart.Clone();
        lines[4] = L("7.3 KM 4", 545, 303, 90);
        var screen = RaceReader.Read(lines, W, H, Names)!;
        Assert.Equal("seaside-park-sprint", screen.Rows[0].Route?.id);
        Assert.Null(screen.Rows[0].Laps);
        var tracker = new ChampionshipTracker();
        tracker.Seen(screen, T0);
        var slot = tracker.View(T0)!.Slots[0];
        Assert.False(slot.IsCircuit);
        // A route not known: the laps still say it is a circuit.
        Assert.True(new RaceSlot { Laps = 3 }.IsCircuit);
        Assert.False(new RaceSlot { Laps = 3, Route = Routes.First(r => r.id == "shikisai-sprint") }.IsCircuit);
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
