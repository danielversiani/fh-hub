using System.Text.Json;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The rows of the lap being driven, for the live 3D view in LABS (the owner, 2026-12-20).</summary>
public class LiveLapTests
{
    private static void Pause(LapTracker tracker, int seconds = 2)
    {
        for (var i = 0; i < seconds * SyntheticDrive.Rate; i++) tracker.Update(SyntheticDrive.Menu(1));
    }

    /// <summary>Reads like the app does: a few times a second, adding new rows and starting again on a reset.</summary>
    private sealed class Reader
    {
        public LiveCursor Cursor;
        public readonly List<float[]> Rows = new();
        public int Resets;
        public long Lap;

        public LiveRows Read(LapTracker tracker)
        {
            var live = tracker.Live(Cursor);
            if (live.InLap)
            {
                if (live.Reset)
                {
                    Rows.Clear();
                    Resets++;
                }
                Rows.AddRange(live.Rows);
                Lap = live.Cursor.Lap;
            }
            Cursor = live.Cursor;
            return live;
        }
    }

    [Fact]
    public void Nothing_before_an_event()
    {
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.FreeRoam(5)) tracker.Update(p);
        var live = tracker.Live(default);
        Assert.False(live.InLap);
        Assert.Empty(live.Rows);
    }

    [Fact]
    public void The_rows_read_bit_by_bit_are_the_lap_that_is_recorded()
    {
        var tracker = new LapTracker();
        var laps = new List<RecordedLap>();
        tracker.LapFinished += laps.Add;
        var reader = new Reader();
        var readsInLap = 0;
        var growing = 0;
        var n = 0;
        foreach (var p in SyntheticDrive.Event(2))
        {
            tracker.Update(p);
            // Every 3rd packet, as a timer a few times a second would.
            if (++n % 3 != 0 || laps.Count > 0) continue;
            var before = reader.Rows.Count;
            reader.Read(tracker);
            readsInLap++;
            if (reader.Rows.Count > before) growing++;
        }
        Assert.NotEmpty(laps);
        Assert.True(readsInLap > 100);
        Assert.True(growing > readsInLap / 2, $"{growing} of {readsInLap}");
        // Read up to the line: the first lap's rows, the same arrays, in the same order.
        var first = laps[0].Samples;
        Assert.True(reader.Rows.Count <= first.Count);
        Assert.True(reader.Rows.Count > first.Count * 0.95);
        for (var i = 0; i < reader.Rows.Count; i++) Assert.Same(first[i], reader.Rows[i]);
        Assert.Equal(RecordedLap.ChannelNames.Length, reader.Rows[0].Length);
    }

    [Fact]
    public void A_new_lap_starts_the_rows_again()
    {
        var tracker = new LapTracker();
        var reader = new Reader();
        var laps = new HashSet<long>();
        var n = 0;
        foreach (var p in SyntheticDrive.Event(3))
        {
            tracker.Update(p);
            if (++n % 5 != 0) continue;
            var live = reader.Read(tracker);
            if (live.InLap) laps.Add(live.Cursor.Lap);
        }
        Assert.Equal(3, laps.Count);
        Assert.Equal(3, reader.Resets);
        // Each lap's rows start at its own line.
        Assert.True(reader.Rows[0][0] < 3f, $"first d {reader.Rows[0][0]}");
    }

    [Fact]
    public void A_rewind_sends_the_lap_again_without_the_part_undone()
    {
        var tracker = new LapTracker();
        var reader = new Reader();
        var packets = SyntheticDrive.Event(2, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.LapNumber == 1) + 600;
        foreach (var p in packets.Take(mid)) tracker.Update(p);
        reader.Read(tracker);
        var lap = reader.Lap;
        var before = reader.Rows.Count;
        var resets = reader.Resets;
        Pause(tracker);
        // Back 4 seconds, and a moment of driving from there.
        foreach (var p in packets.Skip(mid - 4 * SyntheticDrive.Rate).Take(SyntheticDrive.Rate)) tracker.Update(p);
        reader.Read(tracker);
        Assert.Equal(lap, reader.Lap);
        Assert.Equal(resets + 1, reader.Resets);
        Assert.True(reader.Rows.Count < before, $"{reader.Rows.Count} rows after, {before} before");
        // In order along the lap, nothing past where the car is now.
        for (var i = 1; i < reader.Rows.Count; i++) Assert.True(reader.Rows[i][0] > reader.Rows[i - 1][0]);
    }

    [Fact]
    public void After_a_sprint_the_cursor_stays_until_the_next_event()
    {
        var tracker = new LapTracker();
        var reader = new Reader();
        var n = 0;
        foreach (var p in SyntheticDrive.Event(0))
        {
            tracker.Update(p);
            if (++n % 4 == 0) reader.Read(tracker);
        }
        Assert.NotEmpty(reader.Rows);
        foreach (var p in SyntheticDrive.FreeRoam(12)) tracker.Update(p);
        var kept = reader.Cursor;
        var live = reader.Read(tracker);
        Assert.False(live.InLap);
        Assert.Equal(kept.Lap, reader.Cursor.Lap);
        Assert.Equal(kept.Count, reader.Cursor.Count);
    }

    [Fact]
    public void The_message_to_the_page_is_json_with_the_rows_the_columns_and_the_ghost()
    {
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(1).Take(400)) tracker.Update(p);
        var live = tracker.Live(default);
        live.Rows[1][5] = float.NaN;
        var ghost = LiveMessage.Ghost(new LapReference { CarKey = "247/4", IsLap = true, Time = 83.125f });
        var json = LiveMessage.Rows(live, ghost, "Porsche \"911\" \\ GT3\n");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("live", root.GetProperty("type").GetString());
        Assert.True(root.GetProperty("inLap").GetBoolean());
        Assert.True(root.GetProperty("reset").GetBoolean());
        Assert.Equal(live.Cursor.Lap, root.GetProperty("id").GetInt64());
        Assert.Equal(247, root.GetProperty("car").GetInt32());
        Assert.Equal("Porsche \"911\" \\ GT3\n", root.GetProperty("carName").GetString());
        Assert.Equal(RecordedLap.ChannelNames, root.GetProperty("channels").EnumerateArray().Select(c => c.GetString()).ToArray());
        var rows = root.GetProperty("rows");
        Assert.Equal(live.Rows.Length, rows.GetArrayLength());
        Assert.Equal(0, rows[1][5].GetDouble());
        Assert.Equal(live.Rows[2][0], rows[2][0].GetSingle());
        var g = root.GetProperty("ghost");
        Assert.Equal(4, g.GetProperty("cls").GetInt32());
        Assert.True(g.GetProperty("isLap").GetBoolean());
        Assert.Equal(83.125f, g.GetProperty("time").GetSingle());

        // The next batch: no columns or name, and "over" between events.
        var next = tracker.Live(live.Cursor);
        using var small = JsonDocument.Parse(LiveMessage.Rows(next, "null", null));
        Assert.False(small.RootElement.TryGetProperty("channels", out _));
        Assert.Equal(JsonValueKind.Null, small.RootElement.GetProperty("ghost").ValueKind);
        using var over = JsonDocument.Parse(LiveMessage.Over("null"));
        Assert.False(over.RootElement.GetProperty("inLap").GetBoolean());
        Assert.Equal("null", LiveMessage.Ghost(new LapReference { CarKey = "bad" }));
    }
}
