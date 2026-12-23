using System.Globalization;
using ForzaPaddock.Core.Telemetry;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.Core.Tests;

public class RecordBookTests
{
    private static readonly DateTime Start = new DateTime(2026, 12, 13, 18, 0, 0, DateTimeKind.Utc);

    private static string At(double seconds) => Start.AddSeconds(seconds).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    /// <summary>A circuit lap: a circle of 300 m radius around (cx, cz), from its east point; or a straight sprint going north.</summary>
    private static LapFacts Lap(float time, double end, int car = 100, int carClass = 4, bool isLap = true, float cx = 0f, float cz = 0f,
        float length = 1885f, bool? rewound = false, string file = "f.json")
    {
        var line = new List<float[]>();
        for (var i = 0; i <= 200; i++)
        {
            var d = length * i / 200f;
            if (isLap)
            {
                var a = 2 * Math.PI * d / 1885f;
                line.Add(new[] { d, cx + 300f * (float)Math.Cos(a), cz + 300f * (float)Math.Sin(a) });
            }
            else line.Add(new[] { d, cx, cz + d });
        }
        return new LapFacts
        {
            At = At(end), Car = car, CarClass = carClass, IsLap = isLap, Time = time, Distance = length, Metres = length,
            Rewound = rewound, File = file, Line = line,
        };
    }

    [Fact]
    public void The_first_lap_sets_the_base_and_a_faster_one_breaks_all_three_kinds()
    {
        var book = new RecordBook();
        Assert.Null(book.Add(Lap(62f, 0)));
        Assert.Empty(book.Rows);
        Assert.Single(book.Routes);

        // An hour later: another event.
        var row = book.Add(Lap(61f, 3600, file: "b.json"));
        Assert.NotNull(row);
        Assert.Equal(new[] { "any", "class", "car" }, row!.kinds!.Select(k => k.kind));
        Assert.All(row.kinds!, k => Assert.Equal(62f, k.previous));
        Assert.Equal("any", row.Shown(null)!.kind);
        Assert.Equal("b.json", row.file);
        Assert.Equal(1, row.laps);
        Assert.False(row.unknownRewind);

        // Slower: nothing.
        Assert.Null(book.Add(Lap(61.5f, 7200)));
        Assert.Single(book.Rows);
    }

    private static LapFacts In(LapFacts lap, TrackSurface surface)
    {
        lap.Track = new TrackState(null, null, surface);
        return lap;
    }

    [Fact]
    public void Each_condition_of_the_track_has_records_of_its_own()
    {
        var book = new RecordBook();
        book.Add(In(Lap(62f, 0), TrackSurface.Dry));
        // Snow: far slower, and a base of its own, not a record.
        Assert.Null(book.Add(In(Lap(80f, 3600), TrackSurface.Snow)));
        var snow = book.Add(In(Lap(78f, 7200), TrackSurface.Snow))!;
        Assert.All(snow.kinds!, k => Assert.Equal(80f, k.previous));
        Assert.All(snow.kinds!, k => Assert.False(k.unsure));
        Assert.Equal("Snow", snow.surface);
        var dry = book.Add(In(Lap(61f, 10800), TrackSurface.Dry))!;
        Assert.All(dry.kinds!, k => Assert.Equal(62f, k.previous));
    }

    [Fact]
    public void A_record_from_before_the_conditions_is_compared_and_marked()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        var first = book.Add(In(Lap(61f, 3600), TrackSurface.Dry))!;
        Assert.All(first.kinds!, k => Assert.True(k.unsure));
        // From then on, dry against dry: no mark.
        var second = book.Add(In(Lap(60f, 7200), TrackSurface.Dry))!;
        Assert.All(second.kinds!, k => Assert.Equal((61f, false), (k.previous, k.unsure)));
        // A lap with no condition is a record only when faster than all of them.
        Assert.Null(book.Add(Lap(60.5f, 10800)));
        Assert.All(book.Add(Lap(59f, 14400))!.kinds!, k => Assert.Equal((60f, true), (k.previous, k.unsure)));
    }

    [Fact]
    public void Another_car_breaks_only_the_class_and_any_records_and_another_class_only_any()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        var other = book.Add(Lap(60f, 3600, car: 200));
        Assert.Equal(new[] { "any", "class" }, other!.kinds!.Select(k => k.kind));
        Assert.Equal(100, other.kinds![0].previousCar);

        // The same car in another class: a car record of its own, a class of its own; only any car falls.
        var s1 = book.Add(Lap(59f, 7200, car: 200, carClass: 5));
        Assert.Equal(new[] { "any" }, s1!.kinds!.Select(k => k.kind));
        Assert.Equal(4, s1.kinds![0].previousClass);
        Assert.Null(s1.Shown(RecordKind.Car));

        // Slower than any car, faster than its car's base: only the car record.
        var car = book.Add(Lap(61f, 10800));
        Assert.Equal(new[] { "car" }, car!.kinds!.Select(k => k.kind));
        Assert.Equal(3, book.Rows.Count);
        Assert.Same(car, book.Rows[0]);
    }

    [Fact]
    public void Rewound_laps_never_count_and_old_files_are_marked()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        Assert.Null(book.Add(Lap(55f, 3600, rewound: true)));
        Assert.Empty(book.Rows);
        // The rewound lap set no base: 61 still breaks 62.
        var row = book.Add(Lap(61f, 7200, rewound: null));
        Assert.Equal(62f, row!.kinds![0].previous);
        Assert.True(row.unknownRewind);

        // The demo's made-up car is never counted.
        Assert.Null(book.Add(Lap(10f, 9000, car: SyntheticDrive.DemoCar)));
        Assert.Single(book.Rows);
    }

    [Fact]
    public void Routes_are_told_apart_by_start_path_and_kind()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        // 20 m away: the same route.
        Assert.NotNull(book.Add(Lap(61f, 3600, cx: 20f)));
        // 100 m away: another.
        Assert.Null(book.Add(Lap(50f, 7200, cx: 100f)));
        Assert.Equal(2, book.Routes.Count);
        // A sprint from the same start: another.
        Assert.Null(book.Add(Lap(40f, 10800, isLap: false, cx: 300f, length: 1500f)));
        Assert.Equal(3, book.Routes.Count);
        // Same start, another way: another.
        var mirrored = Lap(40f, 14400, isLap: false, cx: 300f, length: 1500f);
        foreach (var p in mirrored.Line) p[2] = -p[2];
        Assert.Null(book.Add(mirrored));
        Assert.Equal(4, book.Routes.Count);
    }

    [Fact]
    public void A_shorter_run_never_counts_and_a_longer_one_replaces_its_base_silently()
    {
        var book = new RecordBook();
        // An abandoned run first: 900 of 1500 m.
        book.Add(Lap(30f, 0, isLap: false, length: 900f));
        var route = Assert.Single(book.Routes);
        // The whole run: longer, so the base, silently, and the route's shape.
        Assert.Null(book.Add(Lap(50f, 3600, isLap: false, length: 1500f)));
        Assert.Single(book.Routes);
        Assert.Equal(1500f, route.distance);
        // A run that stops short again, faster: ignored.
        Assert.Null(book.Add(Lap(29f, 7200, isLap: false, length: 900f)));
        // A whole run, faster: a record against 50.
        var row = book.Add(Lap(49f, 10800, isLap: false, length: 1500f));
        Assert.Equal(50f, row!.kinds![0].previous);
        // Within 3% (2% longer here), faster: a record.
        Assert.NotNull(book.Add(Lap(48f, 14400, isLap: false, length: 1530f)));
    }

    [Fact]
    public void The_laps_of_one_event_share_one_row_with_the_time_from_before_it()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        // A new event an hour later: laps back to back.
        double t = 3600;
        Assert.Null(book.Add(Lap(63f, t += 63)));
        var first = book.Add(Lap(61f, t += 61, file: "1.json"));
        var second = book.Add(Lap(60f, t += 60, file: "2.json"));
        Assert.Same(first, second);
        var row = Assert.Single(book.Rows);
        Assert.Equal(2, row.laps);
        Assert.Equal(60f, row.time);
        Assert.Equal("2.json", row.file);
        Assert.All(row.kinds!, k => Assert.Equal(62f, k.previous));
        Assert.Equal(At(t), row.at);

        // Another car in between does not split it; a minute's gap does.
        book.Add(Lap(70f, t + 70, car: 300));
        Assert.Same(row, book.Add(Lap(59f, t += 59)));
        Assert.Equal(3, row.laps);
        t += 120;
        var later = book.Add(Lap(58f, t += 58));
        Assert.NotSame(row, later);
        Assert.Equal(59f, later!.kinds![0].previous);
    }

    [Fact]
    public void A_lap_taken_back_by_a_rewind_is_undone()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        var lap = Lap(60f, 3600);
        Assert.NotNull(book.Add(lap));
        Assert.True(book.TakeBack(lap));
        Assert.Empty(book.Rows);
        // The newest lap read stays where the lap moved it: its file is not new any more.
        Assert.Equal(At(3600), book.LastAt);
        Assert.False(book.Unread(lap.At));
        // Taken back once only.
        Assert.False(book.TakeBack(lap));
        // Given again, marked: no record, and 61 still breaks 62.
        Assert.Null(book.Add(Lap(60f, 3610, rewound: true)));
        Assert.Equal(62f, book.Add(Lap(61f, 3671))!.kinds![0].previous);

        // In an event: the row goes back to what it was.
        var merged = new RecordBook();
        merged.Add(Lap(62f, 0));
        var a = Lap(61f, 3600);
        var b = Lap(60f, 3660);
        var row = merged.Add(a)!;
        merged.Add(b);
        Assert.Equal(2, row.laps);
        Assert.True(merged.TakeBack(b));
        Assert.Equal(1, row.laps);
        Assert.Equal(61f, row.time);
        Assert.Equal(At(3660), merged.LastAt);
        // A lap that set the first base of a new route: the route goes too.
        var fresh = new RecordBook();
        var only = Lap(62f, 0, cx: 5000f);
        fresh.Add(only);
        Assert.True(fresh.TakeBack(only));
        Assert.Empty(fresh.Routes);
        Assert.Empty(fresh.File.bests!);
        Assert.Equal(At(0), fresh.LastAt);
    }

    [Fact]
    public void A_lap_taken_back_is_not_read_again_from_its_file_at_the_next_start()
    {
        var book = new RecordBook();
        book.Add(Lap(62f, 0));
        var lap = Lap(60f, 3600, file: "taken.json");
        Assert.NotNull(book.Add(lap));
        Assert.True(book.TakeBack(lap));
        // The app closes before another lap ends: records.json is written as it is now.
        var again = new RecordBook(RecordsJson.Read(RecordsJson.Write(book.File), out var problem));
        Assert.Equal(RecordsProblem.None, problem);
        Assert.Empty(again.Rows);
        // At the next start only the laps after the newest read are read from their files: not the one taken back
        // (written before the rewind, without the mark), but any lap after it.
        Assert.False(again.Unread(lap.At));
        Assert.False(again.Unread(At(0)));
        Assert.True(again.Unread(At(3601)));
        // Its file, marked since (TelemetryHub writes it again with the mark), never counts in a list built again.
        var rebuilt = new RecordBook();
        rebuilt.Add(Lap(62f, 0));
        Assert.Null(rebuilt.Add(Lap(60f, 3600, rewound: true, file: "taken.json")));
        Assert.Empty(rebuilt.Rows);
    }

    [Fact]
    public void The_same_laps_always_give_the_same_file_and_it_reads_back()
    {
        string Build()
        {
            var book = new RecordBook();
            double t = 0;
            for (var i = 0; i < 6; i++) book.Add(Lap(62f - i * 0.5f, t += 3600, car: 100 + i % 2, rewound: i == 3 ? null : false));
            book.Add(Lap(40f, t += 3600, isLap: false, length: 1500f));
            return RecordsJson.Write(book.File);
        }

        var text = Build();
        Assert.Equal(text, Build());
        var back = RecordsJson.Read(text, out var problem);
        Assert.Equal(RecordsProblem.None, problem);
        Assert.Equal(text, RecordsJson.Write(back!));

        // Going on from the file gives what going on in memory gives.
        var going = new RecordBook(back);
        var row = going.Add(Lap(50f, 99999));
        Assert.NotNull(row);
        Assert.Equal(2, going.Routes.Count);
    }

    [Fact]
    public void A_file_it_cannot_use_says_why()
    {
        RecordsJson.Read("{\"format\":\"forza-paddock-records\",\"version\":99,\"rows\":\"not a list\"}", out var p);
        Assert.Equal(RecordsProblem.Newer, p);
        RecordsJson.Read("{\"format\":\"something-else\",\"version\":1}", out p);
        Assert.Equal(RecordsProblem.NotRecords, p);
        RecordsJson.Read("{\"format\":\"forza-paddock-records\",\"version\":1,\"rows\":", out p);
        Assert.Equal(RecordsProblem.Damaged, p);
        RecordsJson.Read("", out p);
        Assert.Equal(RecordsProblem.Damaged, p);
        // Bad entries are dropped, the rest kept.
        var file = RecordsJson.Read("{\"format\":\"forza-paddock-records\",\"version\":1,\"routes\":[{\"id\":1,\"line\":[[0,0,0],[1,0,1]]},{\"id\":2,\"line\":[[0,0]]}]," +
                                    "\"bests\":[{\"kind\":\"car\"},{\"kind\":\"???\"}],\"rows\":[{\"kinds\":[]},{\"kinds\":[{\"kind\":\"any\"}]}]}", out p);
        Assert.Equal(RecordsProblem.None, p);
        Assert.Single(file!.routes!);
        Assert.Single(file.bests!);
        Assert.Single(file.rows!);
    }

    [Fact]
    public void A_whole_drive_from_the_tracker_gives_one_route_and_one_row_for_its_event()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f)) tracker.Update(p);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        Assert.Equal(3, laps.Count);

        var book = new RecordBook();
        double t = 0;
        RecordRow? row = null;
        foreach (var lap in laps)
        {
            // The laps were driven back to back.
            lap.RecordedAt = At(t += lap.Time);
            var facts = LapFacts.From(lap, lap.FileName());
            Assert.NotNull(facts);
            Assert.InRange(facts!.Line.Count, 2, LapFacts.MaxLinePoints);
            Assert.False(facts.Rewound);
            row = book.Add(facts) ?? row;
        }
        Assert.Single(book.Routes);
        var only = Assert.Single(book.Rows);
        Assert.Same(row, only);
        Assert.Equal(2, only.laps);
        Assert.Equal(laps[0].Time, only.kinds![0].previous);
        Assert.Equal(laps[2].Time, only.time);
        Assert.Equal(laps[2].FileName(), only.file);
    }

    [Fact]
    public void A_line_is_thinned_evenly_with_its_ends_kept()
    {
        var rows = Enumerable.Range(0, 5000).Select(i => new[] { i * 1.2f, 0f, i * 0.37f, 0f, -i * 0.21f }).ToList();
        var line = LapFacts.Thin(rows, 0, 2, 4, LapFacts.MaxLinePoints);
        Assert.InRange(line.Count, 250, LapFacts.MaxLinePoints);
        Assert.Equal(0f, line[0][0]);
        Assert.Equal((float)Math.Round(4999 * 1.2f, 1), line[^1][0]);
        for (var i = 1; i < line.Count; i++) Assert.True(line[i][0] > line[i - 1][0]);
        LapFacts.PositionAt(line, 600f, out var x, out var z);
        Assert.Equal(185f, x, 0);
        Assert.Equal(-105f, z, 0);
    }
}
