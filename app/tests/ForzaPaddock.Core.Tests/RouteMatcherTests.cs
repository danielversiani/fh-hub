using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public sealed class RouteMatcherTests
{
    /// <summary>An oval: long straights and round ends, like many circuits.</summary>
    private static List<(double x, double y)> Oval(int n, double width, double height)
    {
        var pts = new List<(double, double)>();
        for (var i = 0; i < n; i++)
        {
            var a = 2 * Math.PI * i / n;
            pts.Add((Math.Cos(a) * width, Math.Sin(a) * height));
        }
        return pts;
    }

    /// <summary>A figure of eight, a shape no oval is.</summary>
    private static List<(double x, double y)> Eight(int n)
    {
        var pts = new List<(double, double)>();
        for (var i = 0; i < n; i++)
        {
            var a = 2 * Math.PI * i / n;
            pts.Add((Math.Sin(a), Math.Sin(a) * Math.Cos(a)));
        }
        return pts;
    }

    private static RouteShape Shape(string id, string kind, List<(double x, double y)> line) => new RouteShape
    {
        id = id,
        name = id + " name",
        kind = kind,
        shape = RouteMatcher.Normalise(line).Select(p => new[] { p.x, p.y }).ToList(),
    };

    private static readonly RouteMatcher Matcher = new RouteMatcher(new[]
    {
        Shape("oval-circuit", "circuit", Oval(300, 3, 1)),
        Shape("round-circuit", "circuit", Oval(300, 1, 1)),
        Shape("oval-sprint", "sprint", Oval(300, 3, 1)),
    });

    /// <summary>A lap driven on the game's map: somewhere else, much bigger, z pointing the other way.</summary>
    private static List<(double x, double z)> Driven(List<(double x, double y)> line) =>
        line.Select(p => (1200 + p.x * 400, -(300 + p.y * 400))).ToList();

    [Fact]
    public void Names_a_lap_by_its_shape_whatever_its_size_and_place()
    {
        var route = Matcher.Match(Driven(Oval(900, 3, 1)), isLap: true, out var score);
        Assert.Equal("oval-circuit", route?.id);
        Assert.True(score < 0.05, score.ToString());
        Assert.Equal("round-circuit", Matcher.Match(Driven(Oval(900, 1, 1)), isLap: true, out _)?.id);
    }

    [Fact]
    public void A_shape_no_route_has_is_custom()
    {
        Assert.Null(Matcher.Match(Driven(Eight(900)), isLap: true, out var score));
        Assert.True(score > RouteMatcher.Limit, score.ToString());
    }

    [Fact]
    public void The_closest_route_is_known_even_past_the_limit_for_checks()
    {
        var closest = Matcher.Closest(Driven(Eight(900)), isLap: true, out var score);
        Assert.NotNull(closest);
        Assert.True(closest!.IsCircuit);
        Matcher.Match(Driven(Eight(900)), isLap: true, out var matchScore);
        Assert.Equal(matchScore, score);
    }

    [Fact]
    public void A_run_is_compared_with_point_to_point_routes_only()
    {
        Assert.Equal("oval-sprint", Matcher.Match(Driven(Oval(900, 3, 1)), isLap: false, out _)?.id);
    }

    [Fact]
    public void The_app_file_loads_and_a_broken_one_gives_no_routes()
    {
        var json = "[{\"id\":\"a\",\"name\":\"A\",\"kind\":\"circuit\",\"shape\":[[0,1],[1,0],[0,-1],[-1,0]]}]";
        Assert.Equal(1, RouteMatcher.Load(json).Count);
        Assert.Equal("A", RouteMatcher.Load(json).Routes["a"].name);
        Assert.Equal(0, RouteMatcher.Load("nope").Count);
        Assert.Equal(0, RouteMatcher.Load(null).Count);
    }

    [Fact]
    public void Laps_get_their_route_once_and_the_players_name_for_the_track()
    {
        var folder = Path.Combine(Path.GetTempPath(), "fp-routes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LapStore(folder);
            store.Save(Lap(Oval(900, 3, 1), "2026-12-03T10:00:00Z"));
            store.Save(Lap(Eight(900), "2026-12-03T11:00:00Z"));
            var routes = new LapRoutes(store, Matcher, Path.Combine(folder, "routes.json"));
            var laps = store.List();
            Assert.True(routes.Fill(laps));
            Assert.False(routes.Fill(laps));

            var eight = laps.Single(l => l.recordedAt.StartsWith("2026-12-03T11", StringComparison.Ordinal));
            var names = new List<TrackName> { TrackName.From(eight, "Drift do bairro") };
            routes.Name(laps, names);
            var oval = laps.Single(l => l != eight);
            Assert.Equal("oval-circuit name", oval.route);
            Assert.False(oval.custom);
            Assert.True(eight.custom);
            Assert.Equal("Drift do bairro", eight.trackName);
            Assert.Equal("", oval.trackName);

            // Read again from its file, as when the app opens next time.
            var again = new LapRoutes(store, Matcher, Path.Combine(folder, "routes.json"));
            Assert.True(again.TryGet(oval.file, out var id));
            Assert.Equal("oval-circuit", id);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Laps_are_named_again_when_the_routes_change()
    {
        var folder = Path.Combine(Path.GetTempPath(), "fp-routes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LapStore(folder);
            store.Save(Lap(Eight(900), "2026-12-03T11:00:00Z"));
            var file = Path.Combine(folder, "routes.json");
            var laps = store.List();
            var before = new LapRoutes(store, Matcher, file);
            Assert.True(before.Fill(laps));
            Assert.True(before.TryGet(laps[0].file, out var custom));
            Assert.Equal("", custom);

            // The next version of the app knows the route (as the Edo Circuit came on 2026-12-04).
            var newer = new RouteMatcher(new[]
            {
                Shape("oval-circuit", "circuit", Oval(300, 3, 1)),
                Shape("eight-circuit", "circuit", Eight(300)),
            });
            Assert.NotEqual(Matcher.Signature, newer.Signature);
            var after = new LapRoutes(store, newer, file);
            Assert.False(after.TryGet(laps[0].file, out _));
            Assert.True(after.Fill(laps));
            Assert.True(after.TryGet(laps[0].file, out var id));
            Assert.Equal("eight-circuit", id);

            // The same routes again: nothing to work out.
            Assert.False(new LapRoutes(store, newer, file).Fill(laps));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private static RecordedLap Lap(List<(double x, double y)> line, string at)
    {
        var lap = new RecordedLap { RecordedAt = at, CarOrdinal = 1, IsLap = true, Time = 60, Distance = 5950, Metres = 3000 };
        var d = 0f;
        foreach (var (x, z) in Driven(line))
        {
            var row = new float[RecordedLap.ChannelNames.Length];
            row[0] = d;
            row[1] = d / 100f;
            row[2] = (float)x;
            row[4] = (float)z;
            lap.Samples.Add(row);
            d += 2;
        }
        return lap;
    }
}
