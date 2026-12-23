using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The track's condition of a lap (ADR-0042): its words, where it is read and how long it stands.</summary>
public class LapConditionTests
{
    [Theory]
    [InlineData(RaceSeason.Summer, null, TrackSurface.Dry)]
    [InlineData(RaceSeason.Winter, null, TrackSurface.Snow)]
    [InlineData(RaceSeason.Winter, RaceWeather.Clear, TrackSurface.Snow)]
    [InlineData(RaceSeason.Spring, RaceWeather.LightRain, TrackSurface.Wet)]
    [InlineData(RaceSeason.Autumn, RaceWeather.Blizzard, TrackSurface.Snow)]
    [InlineData(null, RaceWeather.Fog, TrackSurface.Dry)]
    [InlineData(null, null, TrackSurface.Unknown)]
    public void The_season_and_the_weather_say_the_state_of_the_track(RaceSeason? season, RaceWeather? weather, TrackSurface surface) =>
        Assert.Equal(surface, TrackState.SurfaceOf(season, weather));

    [Fact]
    public void Every_state_survives_its_file_words_and_its_code()
    {
        foreach (var season in new RaceSeason?[] { null, RaceSeason.Spring, RaceSeason.Summer, RaceSeason.Autumn, RaceSeason.Winter })
            foreach (var weather in new RaceWeather?[] { null }.Concat(Enum.GetValues(typeof(RaceWeather)).Cast<RaceWeather?>()))
            {
                var track = new TrackState(season, weather);
                if (track.Surface == TrackSurface.Unknown) continue;
                var words = TrackState.Of(season?.ToString(), weather?.ToString(), track.Surface.ToString())!;
                var code = TrackState.FromCode(track.Code())!;
                foreach (var back in new[] { words, code })
                    Assert.Equal((season, weather, track.Surface), (back.Season, back.Weather, back.Surface));
            }
        var picked = new TrackState(null, null, TrackSurface.Wet);
        Assert.True(picked.Picked);
        Assert.Equal(TrackSurface.Wet, TrackState.FromCode(picked.Code())!.Surface);
        // Words and codes the app does not know say nothing: a file can come from anyone.
        Assert.Null(TrackState.Of("Monsoon", "Hail", "Lava"));
        Assert.Null(TrackState.Of("1", "2", "3"));
        Assert.Null(TrackState.FromCode("9f9"));
        Assert.Null(TrackState.FromCode("000"));
    }

    [Fact]
    public void A_lap_of_another_length_is_not_of_the_event_the_screen_showed()
    {
        var track = new EventScreen { Season = RaceSeason.Summer, Km = 8.6, Laps = 3 }.Track()!;
        Assert.True(track.Fits(8650f));
        Assert.True(track.Fits(2900f));
        Assert.False(track.Fits(5000f));
        Assert.True(new TrackState(RaceSeason.Summer, null).Fits(5000f));
    }

    private static OcrLine Line(string text, float x, float y, float width = 200f, float height = 24f) => new(text, new Box(x, y, width, height));

    [Fact]
    public void The_rivals_page_says_the_season_on_the_routes_line()
    {
        var whole = EventReader.ReadRivals(new[] { Line("Rivals", 100, 60), Line("“S1” Performance Class / Summer Season / Route Length: 7.0 KM", 100, 900, 700) }, 1440)!;
        Assert.True(whole.Rivals);
        Assert.Equal(RaceSeason.Summer, whole.Season);
        Assert.Equal(7.0, whole.Km!.Value, 3);
        Assert.Equal(TrackSurface.Dry, whole.Track()!.Surface);
        // The same line in pieces.
        var pieces = EventReader.ReadRivals(new[] { Line("Winter Season /", 400, 902), Line("Route Length: 7.0 KM", 650, 900) }, 1440)!;
        Assert.Equal(TrackSurface.Snow, pieces.Track()!.Surface);
        // A season somewhere else on the screen is not the route's.
        Assert.Null(EventReader.ReadRivals(new[] { Line("Winter Season", 400, 200), Line("Route Length: 7.0 KM", 650, 900) }, 1440));
    }

    private const int W = 600, H = 900;

    /// <summary>A made-up event card: the season's square, the weather's beside it.</summary>
    private static byte[] Card((int r, int g, int b) season, bool sun, bool cloud = false)
    {
        var bgra = new byte[W * H * 4];
        void Dot(int x, int y, (int r, int g, int b) c)
        {
            var at = (y * W + x) * 4;
            bgra[at] = (byte)c.b;
            bgra[at + 1] = (byte)c.g;
            bgra[at + 2] = (byte)c.r;
            bgra[at + 3] = 255;
        }
        for (var y = 0; y < H; y++) for (var x = 0; x < W; x++) Dot(x, y, (90, 80, 70));
        // The card is the whole picture: squares of 0.068 of its width, 0.0725 from the left and 0.0735 apart.
        const int side = 41, top = 840;
        int left = 44, right = 88;
        for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                Dot(left + x, top + y, Math.Abs(x - 20) < 7 && Math.Abs(y - 20) < 7 ? (255, 255, 255) : season);
                double dx = x - 20.5, dy = y - 20.5, r = Math.Sqrt(dx * dx + dy * dy) / side, a = Math.Atan2(dy, dx);
                var ray = Math.Abs(Math.IEEERemainder(a, Math.PI / 4)) * r < 0.035 && r > 0.29 && r < 0.40;
                var white = sun ? r < 0.21 || ray : cloud && Math.Abs(dx) < 12 && Math.Abs(dy) < 6;
                Dot(right + x, top + y, white ? (255, 255, 255) : (0, 0, 0));
            }
        return bgra;
    }

    private static EventScreen? ReadCard(byte[] bgra, params OcrLine[] lines) => EventReader.ReadCard(lines, bgra, W, H, W * 4, new Box(0, 0, W, H));

    [Fact]
    public void The_event_card_says_it_in_two_squares()
    {
        OcrLine laps = Line("3 Laps", 480, 640, 100), length = Line("8.6 km", 480, 665, 100);
        var summer = ReadCard(Card((255, 180, 30), sun: true), laps, length)!;
        Assert.Equal((RaceSeason?)RaceSeason.Summer, summer.Season);
        Assert.Equal((RaceWeather?)RaceWeather.Clear, summer.Weather);
        Assert.Equal(3, summer.Laps);
        Assert.Equal(TrackSurface.Dry, summer.Track()!.Surface);

        Assert.Equal(RaceSeason.Spring, ReadCard(Card((250, 140, 240), sun: true), length)!.Season);
        // Another weather picture: dry or wet cannot be told, but winter is snow all the same.
        Assert.Null(ReadCard(Card((255, 180, 30), sun: false, cloud: true), length)!.Track());
        Assert.Equal(TrackSurface.Snow, ReadCard(Card((60, 200, 250), sun: false, cloud: true), length)!.Track()!.Surface);
        // No length on it: not an event's card (a car's has a coloured badge too).
        Assert.Null(ReadCard(Card((255, 180, 30), sun: true), Line("B 700", 480, 60)));
    }

    private static readonly DateTime Start = new(2026, 12, 22, 20, 0, 0, DateTimeKind.Utc);
    private static readonly EventScreen Winter = new() { Rivals = true, Season = RaceSeason.Winter, Km = 7 };
    private static readonly EventScreen Summer = new() { Rivals = true, Season = RaceSeason.Summer, Km = 5 };

    private static Packet Roam() => new() { IsRaceOn = true, CarOrdinal = 1, Speed = 30f };
    private static Packet Racing() => new() { IsRaceOn = true, CarOrdinal = 1, Speed = 30f, CurrentLap = 12f };

    private static DateTime Run(ConditionWatch watch, Packet? p, DateTime now, double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.5) watch.Packet(p, now = now.AddSeconds(0.5));
        return now;
    }

    [Fact]
    public void A_reading_stands_through_its_event_and_ends_in_free_roam()
    {
        var watch = new ConditionWatch();
        var now = Start;
        watch.Seen(Winter, now);
        now = Run(watch, Racing(), now, 1200);
        now = Run(watch, null, now, 300);
        Assert.Equal(TrackSurface.Snow, watch.Now(null, now)!.Surface);
        now = Run(watch, Roam(), now, 35);
        Assert.Null(watch.Now(null, now));
        // The next event's screen says its own.
        watch.Seen(Summer, now);
        Assert.Equal(TrackSurface.Dry, watch.Now(null, now)!.Surface);
        // An event whose condition cannot be told never keeps the one before's.
        watch.Seen(new EventScreen { Km = 3 }, now);
        Assert.Null(watch.Now(null, now));
    }

    [Fact]
    public void The_players_pick_is_for_the_next_event_and_goes_back_to_automatic()
    {
        var watch = new ConditionWatch();
        var now = Start;
        watch.Pick(TrackSurface.Wet, now);
        // Picked in free roam, on the way to the race.
        now = Run(watch, Roam(), now, 120);
        Assert.Equal(TrackSurface.Wet, watch.Now(null, now)!.Surface);
        now = Run(watch, Racing(), now, 100);
        Assert.True(watch.Now(null, now)!.Picked);
        now = Run(watch, Roam(), now, 40);
        Assert.Equal(TrackSurface.Unknown, watch.Picked);
        Assert.Null(watch.Now(null, now));
    }

    [Fact]
    public void The_newest_of_the_pick_and_the_screen_counts()
    {
        var watch = new ConditionWatch();
        watch.Seen(Summer, Start);
        watch.Pick(TrackSurface.Wet, Start.AddSeconds(5));
        Assert.Equal(TrackSurface.Wet, watch.Now(null, Start.AddSeconds(6))!.Surface);
        watch.Seen(Winter, Start.AddSeconds(10));
        Assert.Equal(TrackSurface.Snow, watch.Now(null, Start.AddSeconds(11))!.Surface);
        // A championship's race, read later, is the one on now.
        var view = new ChampionshipView
        {
            SeenAt = Start.AddSeconds(20),
            Slots = new[] { new RaceSlot { Number = 1, State = RaceState.Now, Conditions = new RaceConditions { Season = RaceSeason.Autumn, Weather = RaceWeather.Rain } } },
        };
        Assert.Equal(TrackSurface.Wet, watch.Now(view, Start.AddSeconds(21))!.Surface);
    }

    // ---- The laps -----------------------------------------------------------------------------------------------------

    private static readonly TrackState Dry = new(RaceSeason.Summer, RaceWeather.Clear), Snow = new(RaceSeason.Winter, null);

    private static LapTracker Drive(LapTracker tracker, TrackState? track, float pace, int laps = 1)
    {
        tracker.Track = track;
        foreach (var p in SyntheticDrive.Event(laps, paceGain: 0f, paceFactor: pace)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        return tracker;
    }

    /// <summary>The gap to this car's best late in a lap driven now.</summary>
    private static RefGap? BestOf(LapTracker tracker, TrackState? track)
    {
        tracker.Track = track;
        RefGap? gap = null;
        foreach (var p in SyntheticDrive.Event(1, paceFactor: 1.02f).Take(1000))
        {
            tracker.Update(p);
            if (tracker.State.InEvent) gap = tracker.State.CarBest;
        }
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        return gap;
    }

    [Fact]
    public void Each_condition_has_its_own_best_and_the_delta_takes_the_one_of_today()
    {
        var tracker = new LapTracker();
        Drive(tracker, Dry, 1f);
        Drive(tracker, Snow, 0.85f);
        Assert.Equal(new[] { TrackSurface.Dry, TrackSurface.Snow }, tracker.References.Where(r => r.IsLap).Select(r => r.Surface).OrderBy(s => s));

        var dry = BestOf(tracker, Dry)!;
        var snow = BestOf(tracker, Snow)!;
        Assert.Equal(ConditionMark.None, dry.Mark);
        Assert.Equal(ConditionMark.None, snow.Mark);
        Assert.True(snow.Time > dry.Time + 2f, $"{snow.Time} {dry.Time}");
        // Rain, never driven here: compared all the same, with the mark (the owner, 2026-12-22).
        var wet = BestOf(tracker, new TrackState(null, RaceWeather.Rain))!;
        Assert.Equal(ConditionMark.Other, wet.Mark);
        Assert.Equal(dry.Time, wet.Time, 3);
    }

    [Fact]
    public void A_lap_from_before_the_conditions_is_compared_with_the_mark()
    {
        var tracker = new LapTracker();
        Drive(tracker, null, 1f);
        Assert.Equal(TrackSurface.Unknown, Assert.Single(tracker.References).Surface);
        Assert.Equal(ConditionMark.NotKnown, BestOf(tracker, Dry)!.Mark);
        // That dry lap is now the dry best, though slower than the old one, which stays.
        Assert.Equal(2, Drive(tracker, Dry, 0.97f).References.Count(r => r.IsLap));
        Assert.Equal(ConditionMark.None, BestOf(tracker, Dry)!.Mark);
    }

    [Fact]
    public void The_laps_of_one_event_are_never_marked_against_each_other()
    {
        var tracker = new LapTracker();
        var marks = new HashSet<ConditionMark>();
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            tracker.Update(p);
            if (tracker.State.Session != null) marks.Add(tracker.State.Session.Mark);
        }
        Assert.Equal(new[] { ConditionMark.None }, marks);
    }

    [Fact]
    public void The_condition_and_the_tune_go_with_the_lap_and_its_file_name()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l => lap = l;
        var packet = SyntheticDrive.Event(1).First(p => p.HasCar);
        var id = Garage.TuneStamp.IdOf("Tunador 1", "Tune A");
        tracker.SetTune(Speedo.EngineCurve.KeyOf(packet), new Garage.TuneStamp(packet.CarOrdinal, id, "Tune A", sure: false));
        Drive(tracker, new TrackState(RaceSeason.Autumn, RaceWeather.HeavyRain), 1f);

        var back = Json.Read<RecordedLap>(Json.Write(lap!))!;
        Assert.Equal((RaceSeason.Autumn, RaceWeather.HeavyRain, TrackSurface.Wet), (back.Track!.Season!.Value, back.Track.Weather!.Value, back.Track.Surface));
        Assert.Equal((id, "Tune A", true), (back.TuneId, back.TuneName, back.TuneGuess));
        var info = RecordedLap.Describe(lap!.FileName())!;
        Assert.Equal((id, true), (info.TuneId, info.tuneGuess));
        Assert.Equal(("Autumn", "HeavyRain", "Wet"), (info.season, info.weather, info.surface));

        // A lap that leaves this PC: with the condition, without the tune.
        var shared = SharedLap.Write(lap, "Fulano", "1");
        Assert.DoesNotContain("Tune A", shared);
        Assert.DoesNotContain(id, shared);
        Assert.Equal(TrackSurface.Wet, SharedLap.Read(shared, out _, out _)!.Track!.Surface);
    }

    [Fact]
    public void A_lap_of_another_length_than_the_events_takes_no_condition()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l => lap = l;
        Drive(tracker, new TrackState(RaceSeason.Winter, null, TrackSurface.Unknown, new[] { 7.0 }), 1f);
        Assert.Null(lap!.Track);
    }

    [Fact]
    public void The_players_pick_midway_goes_for_the_lap_being_driven()
    {
        var tracker = new LapTracker();
        RecordedLap? lap = null;
        tracker.LapFinished += l => lap = l;
        var n = 0;
        foreach (var p in SyntheticDrive.Event(1))
        {
            if (n++ == 600) tracker.Track = new TrackState(null, null, TrackSurface.Snow);
            tracker.Update(p);
        }
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        Assert.Equal(TrackSurface.Snow, lap!.Track!.Surface);
    }

    [Fact]
    public void The_list_marks_the_best_of_each_condition()
    {
        const string name = "20261222-1200{0:00}_1173-3_lap_{1}_d5952_m900_s-1844_1572{2}.json";
        var laps = new[] { (0, "61.000", "_c211"), (1, "60.000", "_c211"), (2, "70.000", "_c403"), (3, "59.000", "") }
            .Select(l => RecordedLap.Describe(string.Format(name, l.Item1, l.Item2, l.Item3))).ToList();
        Assert.All(laps, Assert.NotNull);
        var best = LapLibrary.Best(laps!);
        Assert.Equal(new[] { laps[1]!.file, laps[2]!.file, laps[3]!.file }, best.OrderBy(f => f));
    }
}
