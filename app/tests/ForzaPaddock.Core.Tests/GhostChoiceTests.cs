using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The ghosts chosen per track and more than one ghost (ADR-0029, stage 3).</summary>
public class GhostChoiceTests
{
    private static LapInfo Lap(string file, double startX, bool isLap = true, double distance = 5950) =>
        new() { file = file, isLap = isLap, startX = startX, startZ = 0, distance = distance };

    [Fact]
    public void Ghosts_are_numbered_per_track_in_the_order_chosen_up_to_three()
    {
        var picks = new List<GhostPick>();
        var a1 = Lap("a1", 0);
        var a2 = Lap("a2", 10);
        var b1 = Lap("b1", 2000);
        var a3 = Lap(ImportedLaps.Id("a3"), 5);
        var a4 = Lap("a4", 0);
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, a1));
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, b1));
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, a2));
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, a3));
        Assert.Equal(1, GhostPicks.Number(picks, a1));
        Assert.Equal(2, GhostPicks.Number(picks, a2));
        Assert.Equal(3, GhostPicks.Number(picks, a3));
        Assert.Equal(1, GhostPicks.Number(picks, b1));
        Assert.Equal(0, GhostPicks.Number(picks, a4));
        // A fourth on the same track is refused; another track still takes more.
        Assert.Equal(GhostToggle.Full, GhostPicks.Toggle(picks, a4));
        Assert.Equal(0, GhostPicks.Number(picks, a4));
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, Lap("b2", 2000)));

        // Taking the first away moves the others up.
        Assert.Equal(GhostToggle.Removed, GhostPicks.Toggle(picks, a1));
        Assert.Equal(1, GhostPicks.Number(picks, a2));
        Assert.Equal(2, GhostPicks.Number(picks, a3));
        Assert.Equal(GhostToggle.Added, GhostPicks.Toggle(picks, a4));
        Assert.Equal(3, GhostPicks.Number(picks, a4));
    }

    [Fact]
    public void A_circuit_and_a_sprint_from_the_same_start_are_different_tracks()
    {
        var picks = new List<GhostPick>();
        GhostPicks.Toggle(picks, Lap("lap", 0));
        Assert.Equal(1, GhostPicks.Number(picks, Lap("lap", 0)));
        Assert.Equal(0, GhostPicks.Number(picks, Lap("run", 0, isLap: false)));
        Assert.Single(GhostPicks.OnTrackOf(picks, Lap("other", 20)));
        Assert.Empty(GhostPicks.OnTrackOf(picks, Lap("long", 0, distance: 9000)));
    }

    [Fact]
    public void Ghosts_whose_lap_is_gone_come_off_the_list()
    {
        var picks = new List<GhostPick>();
        GhostPicks.Toggle(picks, Lap("kept", 0));
        GhostPicks.Toggle(picks, Lap("gone", 0));
        Assert.False(GhostPicks.Prune(picks, new[] { "never-chosen" }));
        Assert.True(GhostPicks.Prune(picks, new[] { "gone" }));
        Assert.Equal("kept", Assert.Single(picks).file);
    }

    [Fact]
    public void The_picks_survive_the_settings_file()
    {
        var picks = new List<GhostPick>();
        GhostPicks.Toggle(picks, Lap(ImportedLaps.Id("x.json"), 12.5));
        var back = Json.Read<List<GhostPick>>(Json.Write(picks))!;
        Assert.Equal(1, GhostPicks.Number(back, Lap(ImportedLaps.Id("x.json"), 12.5)));
    }

    [Fact]
    public void The_second_and_third_ghosts_are_lighter_shades_of_the_ghost_colour()
    {
        var first = GhostRadarDesign.DefaultGhost;
        Assert.Equal(first, Ghosts.Shade(first, 0));
        Assert.True(SpeedoColour.TryParse(first, out var c0));
        Assert.True(SpeedoColour.TryParse(Ghosts.Shade(first, 1), out var c1));
        Assert.True(SpeedoColour.TryParse(Ghosts.Shade(first, 2), out var c2));
        foreach (var shift in new[] { 16, 8, 0 })
        {
            var a = (c0 >> shift) & 0xFF;
            var b = (c1 >> shift) & 0xFF;
            var c = (c2 >> shift) & 0xFF;
            Assert.True(a <= b && b <= c, $"channel {shift}: {a} {b} {c}");
        }
        Assert.NotEqual(c0, c1);
        Assert.NotEqual(c1, c2);
        Assert.Equal(c0 >> 24, c1 >> 24);
        // A colour the player typed wrong stays as it is.
        Assert.Equal("nope", Ghosts.Shade("nope", 2));
    }

    [Fact]
    public void A_clean_up_never_deletes_a_lap_chosen_as_a_ghost()
    {
        var laps = new List<LapInfo>
        {
            new() { file = "a", time = 60, carOrdinal = 1, carClass = 4, isLap = true, recordedAt = "2026-12-01" },
            new() { file = "b", time = 61, carOrdinal = 1, carClass = 4, isLap = true, recordedAt = "2026-12-02" },
            new() { file = "c", time = 62, carOrdinal = 1, carClass = 4, isLap = true, recordedAt = "2026-12-03" },
        };
        var going = LapLibrary.ToDelete(laps, keepFavorites: false, keepBest: true, ghosts: new HashSet<string> { "c" });
        Assert.Equal(new[] { "b" }, going.Select(l => l.file));
        Assert.Equal(3, LapLibrary.ToDelete(laps, false, false).Count);
    }

    // ---- In a drive ----

    /// <summary>The laps of a made-up event, as recorded in LABS › Voltas.</summary>
    private static List<RecordedLap> Recorded(int laps, float paceGain = 0f)
    {
        var tracker = new LapTracker();
        var recorded = new List<RecordedLap>();
        tracker.LapFinished += l =>
        {
            if (l.IsLap) recorded.Add(l);
        };
        foreach (var p in SyntheticDrive.Event(laps, paceGain: paceGain)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        return recorded;
    }

    /// <summary>A copy of a reference moved far away: another track.</summary>
    private static LapReference Elsewhere(LapReference r)
    {
        var moved = new LapReference { CarKey = r.CarKey, IsLap = r.IsLap, Time = r.Time, Distance = r.Distance };
        foreach (var s in r.Samples) moved.Samples.Add(new LapSample(s.D, s.T, s.X + 5000f, s.Z));
        return moved;
    }

    [Fact]
    public void A_chosen_ghost_is_there_from_the_first_lap_on_its_track_only()
    {
        var lap = Recorded(2)[0];
        var chosen = SharedLap.Reference(lap, "");
        var tracker = new LapTracker();
        tracker.SetChosen(new[] { Elsewhere(chosen), chosen });
        var seen = 0;
        var marks = 0;
        var maps = 0;
        foreach (var p in SyntheticDrive.Event(2))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || p.LapNumber != 0 || !p.HasCar) continue;
            if (s.Chosen.Length == 0) continue;
            seen++;
            // Only the one on this track, and no session best yet: it is the ghost.
            Assert.Single(s.Chosen);
            Assert.Same(chosen, s.Chosen[0].Source);
            Assert.Null(s.Session);
            Assert.Same(chosen, Ghosts.First(s, GhostRef.Session)!.Source);
            if (GhostMarks.At(s, GhostRef.Session).HasValue) marks++;
            var map = MinimapReading.From(s, GhostRef.Session);
            Assert.True(map.Chosen);
            Assert.True(map.HasGhost);
            Assert.Single(map.Ghosts);
            if (map.Whole) maps++;
        }
        Assert.True(seen > 100);
        Assert.True(marks > seen * 0.9);
        // The chosen lap also draws the whole map from the first lap.
        Assert.True(maps > seen * 0.9);
    }

    [Fact]
    public void More_ghosts_come_in_the_order_chosen_and_the_reference_only_when_asked()
    {
        var laps = Recorded(3, paceGain: 0.02f);
        var first = SharedLap.Reference(laps[0], "");
        var second = SharedLap.Reference(laps[1], "Fulano");
        var tracker = new LapTracker();
        tracker.SetChosen(new[] { second, first });
        var checkedLaps = 0;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || p.LapNumber != 1 || !p.HasCar || s.Session == null || s.Chosen.Length < 2) continue;
            checkedLaps++;
            Assert.Same(second, s.Chosen[0].Source);
            Assert.Same(first, s.Chosen[1].Source);
            var alone = Ghosts.Of(s, GhostRef.Session, alsoReference: false);
            Assert.Equal(2, alone.Count);
            var with = Ghosts.Of(s, GhostRef.Session, alsoReference: true);
            Assert.Equal(3, with.Count);
            Assert.Same(s.Session, with[2]);
            var map = MinimapReading.From(s, GhostRef.Session, alsoReference: true);
            Assert.Equal(3, map.Ghosts.Length);
            Assert.Equal(map.GhostX, map.Ghosts[0].X);
            // The marks follow the first chosen ghost.
            Assert.Equal(second.GhostAt(s.Chosen[0].At)!.Value.Rpm, GhostMarks.At(s, GhostRef.Session)!.Value.Rpm);
        }
        Assert.True(checkedLaps > 100);
    }

    [Fact]
    public void Three_chosen_leave_no_room_for_the_reference()
    {
        var laps = Recorded(3);
        var tracker = new LapTracker();
        tracker.SetChosen(laps.Select(l => SharedLap.Reference(l, "")).ToList());
        var three = false;
        foreach (var p in SyntheticDrive.Event(2))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (s.Chosen.Length != 3 || s.Session == null) continue;
            three = true;
            Assert.Equal(3, Ghosts.Of(s, GhostRef.Session, alsoReference: true).Count);
            Assert.DoesNotContain(s.Session, Ghosts.Of(s, GhostRef.Session, alsoReference: true));
        }
        Assert.True(three);
    }

    [Fact]
    public void Without_chosen_ghosts_the_radar_reference_is_the_ghost()
    {
        var tracker = new LapTracker();
        var seen = false;
        foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (s.Session == null) continue;
            seen = true;
            Assert.Empty(s.Chosen);
            Assert.Same(s.Session, Assert.Single(Ghosts.Of(s, GhostRef.Session, alsoReference: true)));
            var map = MinimapReading.From(s, GhostRef.Session);
            Assert.False(map.Chosen);
            Assert.Single(map.Ghosts);
        }
        Assert.True(seen);
    }

    [Fact]
    public void The_demo_map_shows_up_to_three_ghosts()
    {
        Assert.Single(MinimapDemo.At(12.0, GhostRef.Session).Ghosts);
        var three = MinimapDemo.At(12.0, GhostRef.Session, ghosts: 3);
        Assert.Equal(3, three.Ghosts.Length);
        Assert.True(three.Chosen);
        Assert.Equal(3, MinimapDemo.At(12.0, GhostRef.Session, ghosts: 7).Ghosts.Length);
    }
}

/// <summary>The minimap's zoom and dots (the owner, 2026-12-04).</summary>
public class MinimapViewTests
{
    [Fact]
    public void The_zoom_and_the_dots_stay_in_their_range()
    {
        var d = new GhostRadarDesign { mapView = "Nope", mapRange = 7f, dotSize = 9f };
        d.Clean();
        Assert.Equal(MapView.Whole, d.View);
        Assert.Equal("Whole", d.mapView);
        Assert.Equal(GhostRadarDesign.MinMapRange, d.mapRange);
        Assert.Equal(GhostRadarDesign.MaxDot, d.dotSize);
        d = new GhostRadarDesign { mapView = "Follow", mapRange = 254f, dotSize = 0.73f };
        d.Clean();
        Assert.Equal(MapView.Follow, d.View);
        Assert.Equal(250f, d.mapRange);
        Assert.Equal(0.75f, d.dotSize, 3);
    }

    [Fact]
    public void Settings_from_before_the_zoom_show_the_whole_track_turned_to_fit()
    {
        var old = Json.Read<GhostRadarDesign>("{\"ghost\":\"Session\",\"range\":40,\"model\":\"Map\"}")!;
        Assert.Equal(MapView.Whole, old.View);
        Assert.True(old.fitTurn);
        Assert.Equal(1f, old.dotSize);
        Assert.Equal(250f, old.mapRange);
        Assert.False(old.alsoReference);
    }
}
