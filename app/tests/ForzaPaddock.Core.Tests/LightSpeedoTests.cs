using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Speedo.Light;
using ForzaPaddock.Core.Telemetry;
using Xunit;

namespace ForzaPaddock.Core.Tests;

/// <summary>The speedometers of light (2026-12-20): their settings, the situation they switch by, and what they read from the game.</summary>
public class LightSpeedoTests
{
    private static readonly LightUnits Metric = new LightUnits(false, "cv");

    // ---- The settings ----

    [Fact]
    public void Built_in_models_keep_their_settings_through_a_file()
    {
        var mine = SpeedoStyles.Find("Arco com caixa")!.Copy();
        Assert.Equal(SpeedoLayout.Light, mine.Layout);
        mine.light!.Separate(true);
        mine.light.dirt.c1 = "#ff8800";
        mine.light.dirt.SetPick("caixa", "turbo");
        mine.light.free.d3 = true;
        var back = SpeedoDesign.FromJson(mine.ToJson())!;
        Assert.Equal(6, back.light!.model);
        Assert.Equal(540f / 950f, back.Aspect, 3);
        Assert.Equal("#FF8800", back.light.For(LightMode.Dirt).c1);
        Assert.Equal("turbo", back.light.For(LightMode.Dirt).Pick("caixa"));
        Assert.Null(back.light.For(LightMode.Road).Pick("caixa"));
        Assert.True(back.light.For(LightMode.Free).d3);
        Assert.False(back.light.For(LightMode.Road).d3);
    }

    [Fact]
    public void The_other_models_write_nothing_about_light()
    {
        foreach (var d in SpeedoStyles.BuiltIn.Where(d => d.Layout != SpeedoLayout.Light))
        {
            Assert.Null(d.light);
            Assert.DoesNotContain("\"light\"", d.Copy().ToJson());
        }
    }

    [Fact]
    public void A_file_written_by_hand_comes_back_in_range()
    {
        var d = SpeedoDesign.FromJson("{\"name\":\"x\",\"layout\":\"Light\",\"light\":{\"model\":-3,\"aspect\":99,\"road\":{\"glow\":50,\"opacity\":0,\"c1\":\"red\",\"picks\":null}}}")!;
        Assert.Equal(1, d.light!.model);
        Assert.Equal(0.6f, d.Aspect, 3);
        Assert.Equal(1.8f, d.light.road.glow);
        Assert.Equal(0.3f, d.light.road.opacity);
        Assert.Equal("", d.light.road.c1);
        Assert.Empty(d.light.road.picks);
        Assert.Equal(1f, d.light.road.shade);
        Assert.NotNull(SpeedoDesign.FromJson("{\"layout\":\"Light\"}")!.light);
    }

    [Fact]
    public void Until_set_apart_the_three_situations_share_one_look()
    {
        var setup = new LightSetup();
        setup.Change(LightMode.Dirt, l => l.c1 = "#112233");
        Assert.Equal("#112233", setup.For(LightMode.Free).c1);
        setup.Separate(true);
        setup.Change(LightMode.Dirt, l => l.c1 = "#445566");
        Assert.Equal("#112233", setup.For(LightMode.Free).c1);
        Assert.Equal("#112233", setup.For(LightMode.Road).c1);
        Assert.Equal("#445566", setup.For(LightMode.Dirt).c1);
        var copy = setup.Clone();
        copy.dirt.c1 = "#000000";
        Assert.Equal("#445566", setup.dirt.c1);
        setup.Separate(false);
        Assert.Equal("#112233", setup.For(LightMode.Dirt).c1);
    }

    // ---- The situation ----

    private static LightMode Drive(LightContext c, ref double now, double seconds, bool inEvent, int rough, RaceSurface known = RaceSurface.Unknown)
    {
        for (var end = now + seconds; now < end; now += 0.016) c.Update(now, inEvent, true, rough, known);
        return c.Mode;
    }

    [Fact]
    public void A_race_is_on_asphalt_until_the_wheels_say_otherwise()
    {
        var c = new LightContext();
        double now = 0;
        Assert.Equal(LightMode.Free, Drive(c, ref now, 20, false, 4));
        Assert.Equal(LightMode.Road, Drive(c, ref now, 20, true, 0));
        // A kerb is under two wheels, however long.
        Assert.Equal(LightMode.Road, Drive(c, ref now, 10, true, 2));
        // A moment over the grass is not a dirt race.
        Assert.Equal(LightMode.Road, Drive(c, ref now, 2, true, 4));
        Assert.Equal(LightMode.Road, Drive(c, ref now, 30, true, 0));
    }

    [Fact]
    public void A_race_on_both_counts_as_off_the_road_and_stays()
    {
        var c = new LightContext();
        double now = 0;
        Drive(c, ref now, 12, true, 0);
        Assert.Equal(LightMode.Dirt, Drive(c, ref now, 4, true, 4));
        Assert.Equal(LightMode.Dirt, Drive(c, ref now, 30, true, 0));
        // Every other stretch of it is rough: it never goes back and forth.
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(LightMode.Dirt, Drive(c, ref now, 8, true, 4));
            Assert.Equal(LightMode.Dirt, Drive(c, ref now, 20, true, 0));
        }
    }

    [Fact]
    public void The_route_decides_when_the_app_knows_it()
    {
        var c = new LightContext();
        double now = 0;
        Assert.Equal(LightMode.Dirt, Drive(c, ref now, 0.1, true, 0, RaceSurface.CrossCountry));
        Assert.Equal(LightMode.Road, Drive(new LightContext(), ref now, 20, true, 4, RaceSurface.Asphalt));
    }

    [Fact]
    public void The_lap_line_and_the_pause_do_not_count_as_free_roam()
    {
        var c = new LightContext();
        double now = 0;
        Drive(c, ref now, 10, true, 4);
        Assert.Equal(LightMode.Dirt, Drive(c, ref now, 2, false, 0));
        Assert.Equal(LightMode.Dirt, Drive(c, ref now, 1, true, 0));
        Assert.Equal(LightMode.Free, Drive(c, ref now, 5, false, 0));
        // The next race starts from nothing.
        Assert.Equal(LightMode.Road, Drive(c, ref now, 1, true, 0));
    }

    [Fact]
    public void The_next_race_of_a_championship_starts_from_nothing()
    {
        var c = new LightContext();
        double now = 0;
        LightMode At(double from, double seconds, int rough)
        {
            var start = now;
            for (var end = now + seconds; now < end; now += 0.016) c.Update(now, true, true, rough, RaceSurface.Unknown, from + (now - start) * 200);
            return c.Mode;
        }
        Assert.Equal(LightMode.Dirt, At(0, 300, 4));
        // A rewind does not start it again.
        Assert.Equal(LightMode.Dirt, At(59_400, 2, 0));
        Assert.Equal(LightMode.Road, At(0, 1, 0));
    }

    [Fact]
    public void The_packet_without_the_clock_at_the_line_does_not_blink()
    {
        var packets = SyntheticDrive.Event(3, paceGain: 0.02f).ToList();
        for (var i = 1; i < packets.Count; i++)
            if (packets[i].LapNumber > packets[i - 1].LapNumber) packets[i].CurrentLap = 0;
        var states = Play(packets, Metric).states;
        var first = states.FindIndex(t => t.TrackClosed);
        Assert.True(first > 0);
        var last = states.FindLastIndex(t => t.TrackClosed);
        for (var i = first; i <= last; i++)
        {
            Assert.True(states[i].TrackClosed, $"blinked at {i}");
            Assert.NotNull(states[i].LapTime);
        }
    }

    // ---- The track ----

    private static List<LapSample> Circle(double radius, int n)
    {
        // Bunched at one side, as a slow corner leaves them.
        var list = new List<LapSample>();
        for (var i = 0; i < n; i++)
        {
            var a = Math.PI * 2 * Math.Pow(i / (double)n, 1.6);
            list.Add(new LapSample(i, i, (float)(Math.Cos(a) * radius), (float)(Math.Sin(a) * radius)));
        }
        return list;
    }

    [Fact]
    public void The_outline_comes_out_evenly_spaced()
    {
        var track = LightFeed.Even(Circle(400, 900), closed: true, 200, out var metres);
        Assert.Equal(2 * Math.PI * 400, metres, 0);
        Assert.Equal(200, track.Length);
        var steps = track.Select((p, i) => Step(p, track[(i + 1) % track.Length])).ToArray();
        Assert.InRange(steps.Max() / steps.Min(), 1, 1.03);
        // A sprint keeps its two ends.
        var line = new List<LapSample> { new LapSample(0, 0, 0, 0), new LapSample(0, 0, 10, 0), new LapSample(0, 0, 1000, 0) };
        var sprint = LightFeed.Even(line, closed: false, 200, out metres);
        Assert.Equal(1000, metres, 3);
        Assert.Equal(0, sprint[0].X, 3);
        Assert.Equal(1000, sprint[sprint.Length - 1].X, 3);
        Assert.Empty(LightFeed.Even(new List<LapSample> { new LapSample(0, 0, 0, 0), new LapSample(0, 0, float.NaN, 0) }, true, 200, out _));
    }

    private static double Step(TrackPoint a, TrackPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    [Fact]
    public void A_road_that_comes_back_beside_itself_does_not_steal_the_car()
    {
        // Out 1 km and back 10 m to the side.
        var there = Enumerable.Range(0, 101).Select(i => new TrackPoint(i * 10, 0));
        var back = Enumerable.Range(0, 101).Select(i => new TrackPoint(1000 - i * 10, 10));
        var track = there.Concat(back).ToArray();
        // The car is nearer to the way back, but it was on the way out.
        var at = new TrackPoint(300, 6);
        var place = LightFeed.Nearest(track, false, at, .145, 2010);
        Assert.InRange(place, .14, .16);
        Assert.InRange(LightFeed.Nearest(track, false, at, double.NaN, 2010), .8, .9);
        // Far from where it was (put back on the road): found anywhere.
        Assert.InRange(LightFeed.Nearest(track, false, new TrackPoint(300, 10), .5, 2010), .8, .9);
    }

    // ---- The feed ----

    private static (LightFeed feed, List<LightState> states) Play(IEnumerable<Packet> packets, LightUnits units)
    {
        var session = new TelemetrySession();
        var feed = new LightFeed();
        var states = new List<LightState>();
        long now = 0;
        foreach (var p in packets)
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            states.Add(feed.Read(f, f.Speedo, now / 1000.0, units, GhostRef.Session));
        }
        return (feed, states);
    }

    [Fact]
    public void The_handbrake_lights_only_while_it_is_pulled()
    {
        var packets = SyntheticDrive.Event(1).Take(120).ToList();
        for (var i = 60; i < 90; i++) packets[i].HandBrake = 255;
        var states = Play(packets, Metric).states;
        Assert.All(states.Take(60), t => Assert.False(t.Handbrake));
        Assert.All(states.Skip(60).Take(30), t => Assert.True(t.Handbrake));
        Assert.All(states.Skip(90), t => Assert.False(t.Handbrake));
    }

    [Fact]
    public void An_event_gives_the_track_the_place_and_the_ghost()
    {
        var states = Play(SyntheticDrive.Event(3, paceGain: 0.02f), Metric).states;
        foreach (var t in states)
        {
            Assert.InRange(t.Prog, 0, 1);
            Assert.InRange(t.Shift, 0, 1);
            Assert.True(t.Rpm <= t.MaxRpm * 1.03);
            Assert.True(t.PowerMax >= t.Power);
            if (t.Ghost != null) Assert.InRange(t.Ghost.Prog, 0, 1);
        }
        // The first lap draws the path as it grows; after it the whole circuit is known.
        var first = states.First(t => t.Track.Length > 20);
        Assert.False(first.TrackClosed);
        var known = states.Where(t => t.TrackClosed && t.Track.Length > 20).ToList();
        Assert.NotEmpty(known);
        Assert.Contains(known, t => t.Ghost != null && t.Delta.HasValue && t.LapTime.HasValue);
        Assert.Equal(LightMode.Road, known[0].Mode);
        // The same outline object while the route is the same: the drawings keep their pictures by it.
        Assert.True(known.Select(t => t.Track).Distinct().Count() <= 3);
        // The place goes forward smoothly, never back across the lap.
        for (var i = 1; i < known.Count; i++)
        {
            var step = known[i].Prog - known[i - 1].Prog;
            if (step < -.5) step += 1;
            if (ReferenceEquals(known[i].Track, known[i - 1].Track)) Assert.InRange(step, -.01, .05);
        }
    }

    [Fact]
    public void Free_roam_draws_the_path_behind_and_no_lap()
    {
        var packets = Enumerable.Range(0, 3000).Select(i => new Packet
        {
            IsRaceOn = true, CarOrdinal = 7, CarClass = 3, CarPerformanceIndex = 800, EngineMaxRpm = 8000, EngineIdleRpm = 900, CurrentEngineRpm = 5000, Gear = 4,
            Speed = 40, PositionX = i * .64f, PositionZ = (float)Math.Sin(i * .01) * 60, Accel = 255, Pitch = .1f, Roll = -.05f,
        });
        var states = Play(packets, Metric).states;
        var t = states[states.Count - 1];
        Assert.Equal(LightMode.Free, t.Mode);
        Assert.Null(t.Delta);
        Assert.Null(t.LapTime);
        Assert.Null(t.Ghost);
        Assert.False(t.TrackClosed);
        Assert.Equal(LightFeed.TrailFree, t.Track.Length);
        Assert.Equal(144, t.Speed, 1);
        Assert.Equal("4", t.Gear);
        Assert.Equal(800, t.Pi);
        // Nose down reads negative, the left side down positive.
        Assert.InRange(t.Pitch, -6, -5);
        Assert.InRange(t.Bank, 2.5, 3.5);
        // The map slides: where the car shows moves with it, never in jumps.
        double before = double.NaN;
        foreach (var s in states.Skip(400))
        {
            var at = s.Prog * (s.Track.Length - 1);
            var k = Math.Min(s.Track.Length - 2, (int)at);
            var x = s.Track[k].X + (s.Track[k + 1].X - s.Track[k].X) * (at - k);
            if (!double.IsNaN(before)) Assert.InRange(x - before, -.3, 1.6);
            before = x;
        }
    }

    [Fact]
    public void A_moment_put_elsewhere_starts_the_path_again()
    {
        Packet At(float x) => new Packet { IsRaceOn = true, CarOrdinal = 7, EngineMaxRpm = 8000, CurrentEngineRpm = 4000, Gear = 3, Speed = 30, PositionX = x };
        var states = Play(Enumerable.Range(0, 400).Select(i => At(i)).Concat(Enumerable.Range(0, 40).Select(i => At(5000 + i))), Metric).states;
        Assert.True(states[399].Track.Length > 20);
        Assert.InRange(states[states.Count - 1].Track.Length, 2, 5);
    }

    [Fact]
    public void Strange_numbers_from_the_game_never_reach_the_drawing()
    {
        var bad = new Packet
        {
            IsRaceOn = true, CarOrdinal = 7, EngineMaxRpm = float.NaN, CurrentEngineRpm = float.PositiveInfinity, Gear = 11, Speed = float.NaN, PositionX = float.NaN,
            Power = float.NaN, Boost = float.NaN, Pitch = float.NaN, Roll = float.NegativeInfinity, AccelerationX = float.NaN, CurrentLap = 12,
        };
        foreach (var t in Play(Enumerable.Repeat(bad, 20), Metric).states)
        {
            foreach (var v in new[] { t.Rpm, t.MaxRpm, t.Red, t.ShiftRpm, t.Shift, t.Speed, t.Thr, t.Gx, t.Gz, t.Boost, t.BoostMax, t.Power, t.PowerMax, t.Pitch, t.Bank, t.Prog, t.Drift })
                Assert.False(double.IsNaN(v) || double.IsInfinity(v));
            Assert.Equal("N", t.Gear);
        }
    }

    // ---- The delta and the ghost's marks (the owner, 2026-12-21) ----

    private static Frame Moment(DeltaState delta, GhostValues? ghost = null) => new Frame
    {
        Packet = new Packet { IsRaceOn = true, CarOrdinal = 7, CarPerformanceIndex = 800, EngineMaxRpm = 8000, CurrentEngineRpm = 5000, Gear = 3, Speed = 30, CurrentLap = delta.LapTime },
        Fresh = true,
        Delta = delta,
        Speedo = new SpeedoReading { MaxRpm = 8000, Rpm = 5000, Gear = 3, Speed = 30, Ghost = ghost },
    };

    private static RefGap Gap(float delta) => new RefGap { Delta = delta, Time = 80, IsLap = true };

    [Fact]
    public void Free_roam_has_no_delta_and_no_marks_even_with_a_ghost_reading()
    {
        var feed = new LightFeed();
        var t = feed.Read(Moment(DeltaState.None, new GhostValues { Speed = 30, Rpm = 5200, Gear = 3 }), new SpeedoReading { MaxRpm = 8000, Rpm = 5000, Gear = 3, Ghost = new GhostValues { Rpm = 5200, Gear = 3 } }, 1, Metric, GhostRef.Session);
        Assert.Equal(LightMode.Free, t.Mode);
        Assert.Null(t.Delta);
        Assert.Null(t.DeltaRef);
        Assert.Null(t.Marks);
    }

    [Fact]
    public void A_first_lap_without_a_session_best_shows_the_cars_best_not_nothing()
    {
        // A Rivals event's first lap: no session best on this route yet, this car's best from another day.
        var feed = new LightFeed();
        var s = new DeltaState { InEvent = true, LapTime = 12, CarBest = Gap(.74f) };
        var t = feed.Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.Session);
        Assert.Equal(.74, t.Delta!.Value, 3);
        Assert.Equal(GhostRef.CarBest, t.DeltaRef);
        // The one asked wins as soon as it has a lap here.
        s = new DeltaState { InEvent = true, LapTime = 13, CarBest = Gap(.74f), Session = Gap(-.2f) };
        t = feed.Read(Moment(s), Moment(s).Speedo, 1.02, Metric, GhostRef.Session);
        Assert.Equal(-.2, t.Delta!.Value, 3);
        Assert.Equal(GhostRef.Session, t.DeltaRef);
    }

    [Fact]
    public void A_reference_that_appears_mid_session_is_taken_at_once_and_not_eased()
    {
        var feed = new LightFeed();
        var none = new DeltaState { InEvent = true, LapTime = 40 };
        var t = feed.Read(Moment(none), Moment(none).Speedo, 1, Metric, GhostRef.Session);
        Assert.Equal(LightMode.Road, t.Mode);
        Assert.Null(t.Delta);
        Assert.NotNull(t.LapTime);
        var later = new DeltaState { InEvent = true, LapTime = 3, Session = Gap(1.25f) };
        t = feed.Read(Moment(later), Moment(later).Speedo, 1.02, Metric, GhostRef.Session);
        Assert.Equal(1.25, t.Delta!.Value, 3);
        later = new DeltaState { InEvent = true, LapTime = 3.02f, Session = Gap(1.31f) };
        Assert.Equal(1.31, feed.Read(Moment(later), Moment(later).Speedo, 1.04, Metric, GhostRef.Session).Delta!.Value, 3);
    }

    [Fact]
    public void The_shared_main_rule_decides_when_the_app_gives_it()
    {
        var s = new DeltaState { InEvent = true, LapTime = 20, CarBest = Gap(.5f), Session = Gap(-.1f) };
        var feed = new LightFeed { Main = d => d.CarBest };
        var t = feed.Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.Session);
        Assert.Equal(.5, t.Delta!.Value, 3);
        Assert.Equal(GhostRef.CarBest, t.DeltaRef);
        Assert.Null(new LightFeed { Main = d => null }.Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.Session).Delta);
        Assert.Null(LightFeed.MainOf(DeltaState.None, GhostRef.Session));
        Assert.Null(LightFeed.MainOf(new DeltaState { InEvent = true, CarBest = Gap(float.NaN) }, GhostRef.CarBest));
    }

    [Fact]
    public void Wired_to_the_main_delta_rule_the_speedometer_shows_the_hud_strips_number()
    {
        // As the app wires it (OverlayManager): the number the delta bar draws biggest, the same the HUD strip shows (T1/T8).
        foreach (var rule in new[] { DeltaMainRule.Default, new DeltaMainRule(DeltaTop.CarBest, true, 3), new DeltaMainRule(DeltaTop.None, false, 2) })
        {
            var feed = new LightFeed { Main = d => rule.Pick(d)?.Gap };
            foreach (var s in new[]
            {
                new DeltaState { InEvent = true, LapTime = 12, CarBest = Gap(.74f) },
                new DeltaState { InEvent = true, LapTime = 20, CarBest = Gap(.5f), Session = Gap(-.1f) },
                new DeltaState { InEvent = true, LapTime = 20, AnyCar = Gap(.3f) },
            })
            {
                var t = feed.Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.Session);
                var strip = HudStrip.Gap(s, rule);
                Assert.Equal(strip?.Delta, t.Delta is double d ? (float?)d : null);
                if (strip != null) Assert.Equal(strip.Reference.ToString(), t.DeltaRef.ToString());
            }
        }
    }

    [Fact]
    public void In_an_event_the_ghost_marks_come_in_the_players_units()
    {
        var s = new DeltaState { InEvent = true, LapTime = 20, Session = Gap(.3f) };
        var ghost = new GhostValues { Speed = 50, Rpm = 6100, Gear = 4, Power = 300_000f, Boost = 14.5f };
        var f = Moment(s, ghost);
        var t = new LightFeed().Read(f, f.Speedo, 1, Metric, GhostRef.Session);
        Assert.NotNull(t.Marks);
        Assert.Equal(180, t.Marks!.Speed, 3);
        Assert.Equal(6100, t.Marks.Rpm, 3);
        Assert.Equal("4", t.Marks.Gear);
        Assert.Equal(408, t.Marks.Power, 0);
        Assert.Equal(1.0, t.Marks.Boost, 2);
        // The made-up drive has them too, but not in free roam.
        Assert.NotNull(LightFeed.Of(SpeedoDemo.At(2), 2, Metric).Marks);
        Assert.Null(LightFeed.Of(SpeedoDemo.At(2), 2, Metric, LightMode.Free).Marks);
        Assert.NotNull(LightDemo.Snap("subindo").Marks);
        Assert.Null(LightDemo.Snap("subindo", mode: LightMode.Free).Marks);
    }

    [Fact]
    public void The_ghost_marks_and_the_text_size_keep_through_a_file()
    {
        var mine = SpeedoStyles.Find("Arco com caixa")!.Copy();
        Assert.True(mine.light!.road.ghost);
        Assert.Equal(1f, mine.light.road.text);
        mine.light.road.ghost = false;
        mine.light.road.text = 1.4f;
        var back = SpeedoDesign.FromJson(mine.ToJson())!;
        Assert.False(back.light!.road.ghost);
        Assert.Equal(1.4f, back.light.road.text, 3);
        // An older file has neither: on, and the model's own size.
        var old = SpeedoDesign.FromJson("{\"layout\":\"Light\",\"light\":{\"road\":{\"glow\":1}}}")!;
        Assert.True(old.light!.road.ghost);
        Assert.Equal(1f, old.light.road.text);
        old.light.road.text = 9f;
        old.light.Clean();
        Assert.Equal(LightLook.MaxText, old.light.road.text);
    }

    [Fact]
    public void The_units_are_the_players()
    {
        var r = new SpeedoReading { MaxRpm = 8000, Rpm = 6000, Gear = 3, Boost = 14.5f, MaxBoost = 20f, Power = 300_000f, PeakPower = 400_000f, Speed = 50 };
        var metric = LightFeed.Of(r, 1, Metric);
        Assert.Equal(1.0, metric.Boost, 2);
        Assert.Equal(408, metric.Power, 0);
        Assert.Equal(180, metric.Speed, 3);
        var miles = LightFeed.Of(r, 1, new LightUnits(true, "hp"));
        Assert.Equal(14.5, miles.Boost, 2);
        Assert.Equal(402, miles.Power, 0);
        // A hair of boost is an engine without a turbo.
        r.MaxBoost = .4f;
        Assert.Equal(0, LightFeed.Of(r, 1, Metric).BoostMax);
    }

    [Fact]
    public void The_cue_follows_the_engine_and_the_learned_point()
    {
        var r = new SpeedoReading { MaxRpm = 8000, Rpm = 5000, EngineRpm = 7100, ShiftRpm = 7000, RedRpm = 6800, Gear = 3, Throttle = 1f };
        var t = LightFeed.Of(r, 1, Metric);
        Assert.Equal(5000, t.Rpm);
        Assert.Equal(1, t.Shift);
        Assert.True(t.ShiftNow);
        Assert.Equal(7000, t.ShiftRpm, 0);
        Assert.Equal(6800, t.Red, 0);
        r.EngineRpm = 5000;
        t = LightFeed.Of(r, 1, Metric);
        Assert.Equal(0, t.Shift);
        Assert.False(t.ShiftNow);
    }

    // ---- The ghost radar, true to the track (the owner, 2026-12-21: "o fantasma estava 1.5s na minha frente e no radar
    // mostrava como se ele estivesse só um pouco à frente") ----

    /// <summary>A reference driven straight along +Z at 200 km/h, a sample every 5 m, 2 km long.</summary>
    private static LapReference Straight200()
    {
        const float speed = 200f / 3.6f;
        var r = new LapReference { CarKey = "1/4", IsLap = true, Time = 2000f / speed, Distance = 2000f };
        for (var d = 0f; d <= 2000f; d += 5f) r.Samples.Add(new LapSample(d, d / speed, 0f, d));
        return r;
    }

    /// <summary>The car at <paramref name="z"/> on the reference's line (or <paramref name="x"/> beside it), its lap clock <paramref name="gap"/> s after the reference's there.</summary>
    private static DeltaState On(LapReference r, float z, float gap, float x = 0f) => new DeltaState
    {
        InEvent = true,
        LapTime = r.TimeAt(z)!.Value + gap,
        X = x,
        Z = z,
        HasHeading = true,
        CarBest = new RefGap { Delta = gap, Time = r.Time, IsLap = true, Source = r, At = z },
    };

    [Fact]
    public void A_ghost_one_and_a_half_seconds_ahead_at_200_is_83_m_ahead()
    {
        var r = Straight200();
        var s = On(r, 500f, 1.5f);
        var t = new LightFeed().Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.CarBest);
        Assert.NotNull(t.Ghost);
        Assert.Equal(83.3, t.Ghost!.Ahead, 0);
        Assert.Equal(1.5, t.Ghost.Gap, 3);
        Assert.Equal(0, t.Ghost.Side, 2);
        // The same number as the close radar's: one rule for both.
        Assert.Equal(GhostRadarReading.From(s, GhostRef.CarBest, 40f).Ahead, t.Ghost.Ahead, 3);
    }

    [Fact]
    public void A_ghost_one_and_a_half_seconds_behind_at_200_is_83_m_behind()
    {
        var r = Straight200();
        var s = On(r, 500f, -1.5f);
        var t = new LightFeed().Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.CarBest);
        Assert.Equal(-83.3, t.Ghost!.Ahead, 0);
        Assert.Equal(-1.5, t.Ghost.Gap, 3);
    }

    [Fact]
    public void The_ghost_line_beside_the_car_is_its_side()
    {
        // The car 3 m to the -X side of the reference's line: going toward +Z, the line passes 3 m to its right.
        var r = Straight200();
        var s = On(r, 500f, .5f, x: -3f);
        var t = new LightFeed().Read(Moment(s), Moment(s).Speedo, 1, Metric, GhostRef.CarBest);
        Assert.Equal(3, t.Ghost!.Side, 2);
        Assert.Equal(27.8, t.Ghost.Ahead, 0);
        s.X = 2f;
        t = new LightFeed().Read(Moment(s), Moment(s).Speedo, 1.02, Metric, GhostRef.CarBest);
        Assert.Equal(-2, t.Ghost!.Side, 2);
    }

    [Fact]
    public void The_assist_lights_are_on_by_default_and_survive_a_file()
    {
        var look = new LightLook();
        Assert.True(look.tc && look.abs && look.stab);
        var mine = SpeedoStyles.Find("Arco com caixa")!.Copy();
        mine.light!.road.stab = false;
        mine.light.road.tc = false;
        var back = SpeedoDesign.FromJson(mine.ToJson())!;
        Assert.False(back.light!.road.stab);
        Assert.False(back.light.road.tc);
        Assert.True(back.light.road.abs);
        // A file from before the option keeps them on.
        var old = ForzaPaddock.Core.Presets.Json.Read<LightLook>("{\"glow\": 1.2}")!;
        Assert.True(old.tc && old.abs && old.stab);
    }
}
