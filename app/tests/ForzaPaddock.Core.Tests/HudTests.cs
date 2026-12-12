using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>Feeds a session packet by packet, 16 ms apart, and keeps each frame.</summary>
internal sealed class HudFeed
{
    public readonly TelemetrySession Session = new();
    public long Now;

    public Frame Push(Packet p)
    {
        Now += 16;
        Session.Update(p, Now);
        return Session.Snapshot(Now);
    }

    public List<(Packet P, Frame F)> PushAll(IEnumerable<Packet> packets) => packets.Select(p => (p, Push(p))).ToList();

    /// <summary>
    /// A frame of a packet with the lap clock. Over the packet at each line, which has none, the HUD holds
    /// the reading before it (<see cref="HudTracker.HoldMs"/>): its values are not that packet's.
    /// </summary>
    public static bool Clocked((Packet P, Frame F) x) => x.F.Delta.InEvent;

    /// <summary>"Race off" packets: a pause, a menu or the zeroed packets of a rewind.</summary>
    public void Pause(float seconds)
    {
        for (var i = 0; i < seconds * SyntheticDrive.Rate; i++) Push(SyntheticDrive.Menu(1));
    }
}

/// <summary>Made-up packets the way FH6 sends them in a race (the owner's recordings of 2026-11-27).</summary>
internal static class GameRace
{
    public const float Radius = 300f;
    public static readonly float LapMetres = (float)(2 * Math.PI * Radius);
    /// <summary>DistanceTraveled per metre on this circle (the game counts about 5,950 a lap on any route).</summary>
    public static readonly float Units = HudTracker.GameLapUnits / LapMetres;

    /// <summary>
    /// A circuit race: the go with the car on the grid behind the line (DistanceTraveled negative, the
    /// lap and race clocks from the go, LapNumber 0); at the line the lap clock starts again while the
    /// race clock goes on and LapNumber stays 0; at each later line LapNumber goes up with one packet
    /// without the lap clock; at the finish the game goes to "race off" with no last line.
    /// </summary>
    public static List<Packet> Circuit(int laps, Func<int, float>? lapSeconds = null, float gridUnits = 200f,
                                       Func<float, int>? position = null, int carOrdinal = 412)
    {
        lapSeconds ??= _ => 60f;
        var dt = 1f / SyntheticDrive.Rate;
        var list = new List<Packet>();
        var s = -gridUnits / Units;
        float t = 0f, lineAt = 0f, last = 0f, best = 0f;
        var lap = 0;
        var crossed = false;
        uint clock = 1000;
        while (true)
        {
            var speed = LapMetres / lapSeconds(s < 0f ? 0 : Math.Min(laps - 1, (int)(s / LapMetres)));
            t += dt;
            s += speed * dt;
            clock += 1000u / SyntheticDrive.Rate;
            if (s >= laps * LapMetres) break;
            var line = false;
            if (!crossed && s >= 0f)
            {
                crossed = true;
                lineAt = t - s / speed;
            }
            else if (crossed && (int)(s / LapMetres) > lap)
            {
                lap = (int)(s / LapMetres);
                var at = t - (s - lap * LapMetres) / speed;
                last = at - lineAt;
                best = best == 0f ? last : Math.Min(best, last);
                lineAt = at;
                line = true;
            }
            var a = s / Radius;
            list.Add(new Packet
            {
                IsRaceOn = true,
                TimestampMs = clock,
                CarOrdinal = carOrdinal,
                CarClass = 4,
                CarPerformanceIndex = 800,
                PositionX = Radius * (float)Math.Cos(a),
                PositionY = 100f,
                PositionZ = Radius * (float)Math.Sin(a),
                Yaw = (float)Math.Atan2(-Math.Sin(a), Math.Cos(a)),
                Speed = speed,
                DistanceTraveled = s * Units,
                CurrentRaceTime = t,
                CurrentLap = line ? 0f : crossed ? Math.Max(0.001f, t - lineAt) : t,
                LapNumber = lap,
                LastLap = last,
                BestLap = best,
                RacePosition = position?.Invoke(s / (laps * LapMetres)) ?? 1,
            });
        }
        for (var i = 0; i < SyntheticDrive.Rate; i++) list.Add(SyntheticDrive.Menu(clock));
        return list;
    }

    /// <summary>
    /// A sprint along a straight road (+Z) as long as a lap of <see cref="Circuit"/>: the go on the grid
    /// behind the line, the lap clock equal to the race clock all the way, LapNumber 0; "race off" at the
    /// finish.
    /// </summary>
    public static List<Packet> Sprint(float seconds = 120f, float gridUnits = 200f, int carOrdinal = 412)
    {
        var dt = 1f / SyntheticDrive.Rate;
        var speed = LapMetres / seconds;
        var list = new List<Packet>();
        var s = -gridUnits / Units;
        var t = 0f;
        uint clock = 1000;
        while (true)
        {
            t += dt;
            s += speed * dt;
            clock += 1000u / SyntheticDrive.Rate;
            if (s >= LapMetres) break;
            list.Add(new Packet
            {
                IsRaceOn = true,
                TimestampMs = clock,
                CarOrdinal = carOrdinal,
                CarClass = 4,
                CarPerformanceIndex = 800,
                PositionY = 100f,
                PositionZ = s,
                Speed = speed,
                DistanceTraveled = s * Units,
                CurrentRaceTime = t,
                CurrentLap = t,
                RacePosition = 1,
            });
        }
        for (var i = 0; i < SyntheticDrive.Rate; i++) list.Add(SyntheticDrive.Menu(clock));
        return list;
    }

    /// <summary>A copy of a packet (through its bytes).</summary>
    public static Packet Copy(Packet p) => Packet.Parse(p.ToBytes(), Packet.Length)!;
}

public class HudTrackerTests
{
    [Fact]
    public void TheLapShownIsZeroOnTheGridThenCountsFromTheLineLikeTheGame()
    {
        var feed = new HudFeed();
        feed.Session.HudRace = new HudRace(3, true);
        var frames = feed.PushAll(GameRace.Circuit(3));

        var inEvent = frames.Where(HudFeed.Clocked).ToList();
        Assert.True(inEvent.Count > frames.Count * 0.9);
        foreach (var (p, f) in inEvent)
        {
            Assert.Equal(p.DistanceTraveled < 0f ? 0 : p.LapNumber + 1, f.Hud.Lap);
            Assert.Equal(3, f.Hud.TotalLaps);
            Assert.True(f.Hud.Circuit);
            Assert.Equal(p.CurrentRaceTime, f.Hud.RaceTime);
            Assert.Equal(p.CurrentLap, f.Hud.LapTime);
        }
        Assert.Equal(new[] { 0, 1, 2, 3 }, inEvent.Select(x => x.F.Hud.Lap).Distinct().ToArray());

        // On the grid both clocks run from the go; from the line the lap clock starts again, the race clock goes on.
        var grid = inEvent.Last(x => x.P.DistanceTraveled < 0f).F.Hud;
        var line = inEvent.First(x => x.P.DistanceTraveled >= 0f).F.Hud;
        Assert.Equal(grid.RaceTime, grid.LapTime);
        Assert.True(grid.RaceTime > 1.5f);
        Assert.True(line.LapTime < 0.05f, $"lap clock {line.LapTime}");
        Assert.True(line.RaceTime > grid.RaceTime);
        Assert.Equal(1, line.Lap);
        // The packet at a later line has no lap clock: the reading before it stays over it (the boxes do
        // not blink), the new lap shows from the next packet.
        var at = frames.FindIndex(x => x.P.LapNumber == 1 && x.P.CurrentLap == 0f);
        var held = frames[at].F;
        Assert.False(held.Delta.InEvent);
        Assert.True(held.Hud.InEvent);
        Assert.Equal(1, held.Hud.Lap);
        Assert.Equal(frames[at - 1].F.Hud.RaceTime, held.Hud.RaceTime);
        Assert.Equal(2, frames[at + 1].F.Hud.Lap);
    }

    [Fact]
    public void ProgressCountsFromTheLineOnTheGameScaleAndTheRaceFromTheChampionship()
    {
        var feed = new HudFeed();
        feed.Session.HudRace = new HudRace(3, true);
        var frames = feed.PushAll(GameRace.Circuit(3)).Where(HudFeed.Clocked).ToList();

        foreach (var (p, f) in frames.Where(x => x.P.DistanceTraveled < 0f))
        {
            Assert.Equal(0f, f.Hud.Progress);
            Assert.Equal(0f, f.Hud.RaceProgress);
        }
        // A new route: nothing stored gives its length, so the game's own 5,950 a lap.
        var half = frames.First(x => x.P.DistanceTraveled >= 2975f).F.Hud;
        Assert.InRange(half.Progress!.Value, 0.49f, 0.51f);
        Assert.InRange(half.RaceProgress!.Value, 0.49f / 3, 0.51f / 3);
        Assert.Null(half.RemainingMetres);

        // Lap 2: lap 1 is stored, so its length (units and metres) is known.
        var second = frames.First(x => x.P.LapNumber == 1 && x.P.DistanceTraveled >= 5950f * 1.5f);
        Assert.Equal(2, second.F.Hud.Lap);
        Assert.InRange(second.F.Hud.Progress!.Value, 0.49f, 0.51f);
        Assert.InRange(second.F.Hud.RaceProgress!.Value, 1.49f / 3, 1.51f / 3);
        Assert.InRange(second.F.Hud.RemainingMetres!.Value, 1.48f * GameRace.LapMetres, 1.52f * GameRace.LapMetres);
        Assert.InRange(second.F.Delta.RouteLength!.Value, 5940f, 5960f);
        Assert.InRange(second.F.Delta.RouteMetres!.Value, GameRace.LapMetres * 0.99f, GameRace.LapMetres * 1.01f);

        // The last lap: the race is almost over.
        var end = frames.Last().F.Hud;
        Assert.Equal(3, end.Lap);
        Assert.True(end.RaceProgress > 0.99f);
        Assert.True(end.RemainingMetres < 20f);

        // Progress never goes back while driving on.
        var race = frames.Select(x => x.F.Hud.RaceProgress!.Value).ToList();
        for (var i = 1; i < race.Count; i++) Assert.True(race[i] >= race[i - 1] - 1e-4f, $"race progress back at {i}");
    }

    [Fact]
    public void WithoutTheChampionshipTheKindComesFromTheLapClockAndTheRaceIsNotKnown()
    {
        var feed = new HudFeed();
        var frames = feed.PushAll(GameRace.Circuit(2)).Where(HudFeed.Clocked).ToList();

        // On the grid nothing tells a circuit from a sprint…
        Assert.All(frames.Where(x => x.P.DistanceTraveled < 0f), x => Assert.Null(x.F.Hud.Circuit));
        // …from the line the lap clock runs behind the race clock: only circuits start it again there.
        Assert.All(frames.Where(x => x.P.DistanceTraveled >= 0f), x => Assert.True(x.F.Hud.Circuit));

        var first = frames.First(x => x.P.DistanceTraveled > 1000f).F.Hud;
        Assert.Null(first.TotalLaps);
        Assert.Null(first.RaceProgress);
        Assert.InRange(first.Progress!.Value, 0.16f, 0.18f);

        var second = frames.First(x => x.P.LapNumber == 1 && x.P.DistanceTraveled > 7000f).F.Hud;
        Assert.Null(second.TotalLaps);
        Assert.Null(second.RaceProgress);
        // Metres to the finish need the laps left.
        Assert.Null(second.RemainingMetres);
    }

    [Fact]
    public void ASprintCountsOnTheGameScaleAndAStoredRunTellsItsKindAndTheMetresLeft()
    {
        var feed = new HudFeed();
        var first = feed.PushAll(GameRace.Sprint()).Where(HudFeed.Clocked).ToList();
        // A new route: on the grid nothing says circuit or sprint yet…
        Assert.All(first.Where(x => x.P.DistanceTraveled <= HudTracker.MinLapUnits), x => Assert.Null(x.F.Hud.Circuit));
        // …past the line the lap clock still runs with the race clock: a circuit would have started it again.
        Assert.All(first.Where(x => x.P.DistanceTraveled > HudTracker.MinLapUnits), x => Assert.False(x.F.Hud.Circuit));
        var half = first.First(x => x.P.DistanceTraveled >= 2975f).F.Hud;
        Assert.InRange(half.Progress!.Value, 0.49f, 0.51f);
        Assert.Equal(half.Progress, half.RaceProgress);
        Assert.Null(half.RemainingMetres);
        Assert.All(first, x => Assert.Null(x.F.Hud.EventBest));

        // The same sprint again: the whole run stored tells a sprint, and how far the finish is (from
        // the line: the stored run also has its grid stretch).
        var again = feed.PushAll(GameRace.Sprint(seconds: 118f)).Where(HudFeed.Clocked).ToList();
        var grid = again.Last(x => x.P.DistanceTraveled < 0f).F;
        Assert.False(grid.Delta.WholeRoute!.IsLap);
        Assert.InRange(grid.Delta.RouteLength!.Value, 5950f + 190f, 5950f + 210f);
        Assert.False(grid.Hud.Circuit);
        Assert.Equal(0f, grid.Hud.Progress);
        Assert.Equal(0f, grid.Hud.RaceProgress);
        Assert.InRange(grid.Hud.RemainingMetres!.Value, GameRace.LapMetres * 0.99f, GameRace.LapMetres * 1.01f);
        var mid = again.First(x => x.P.DistanceTraveled >= 2975f).F.Hud;
        Assert.InRange(mid.Progress!.Value, 0.49f, 0.51f);
        Assert.Equal(mid.Progress, mid.RaceProgress);
        Assert.InRange(mid.RemainingMetres!.Value, GameRace.LapMetres * 0.49f, GameRace.LapMetres * 0.51f);
        Assert.True(again.Last().F.Hud.RemainingMetres < 10f);
        Assert.All(again, x => Assert.Null(x.F.Hud.EventBest));

        // The championship's word comes first, from the grid on.
        var told = new HudFeed();
        told.Session.HudRace = new HudRace(null, false);
        var said = told.PushAll(GameRace.Sprint()).Where(HudFeed.Clocked).ToList();
        Assert.All(said, x =>
        {
            Assert.False(x.F.Hud.Circuit);
            Assert.Null(x.F.Hud.TotalLaps);
            Assert.Equal(x.F.Hud.Progress, x.F.Hud.RaceProgress);
        });
    }

    [Fact]
    public void AStopInTheMenusMidRaceIsTheSameRaceAndItsShortPartIsNotTheRoutesLength()
    {
        // Measured 2026-11-27: the menus mid-race (packets with the car and everything else zero), then
        // the car put back on the road some way behind, the clocks going on. The lap tracker ends its
        // event there and keeps the part driven as a short run.
        var feed = new HudFeed();
        feed.Session.HudRace = new HudRace(2, true);
        var packets = GameRace.Circuit(2);
        var at = packets.FindIndex(p => p.DistanceTraveled >= 3000f);
        feed.PushAll(packets.Take(at));
        var stop = packets[at - 1];
        for (var i = 0; i < 4 * SyntheticDrive.Rate; i++)
            feed.Push(new Packet { IsRaceOn = true, CarOrdinal = stop.CarOrdinal, CarClass = 4, CarPerformanceIndex = 800, TimestampMs = stop.TimestampMs });
        var back = packets.FindIndex(p => p.DistanceTraveled >= 2600f);
        var resumed = packets.Skip(back).Select(GameRace.Copy).ToList();
        var shift = stop.CurrentRaceTime + 4f - resumed[0].CurrentRaceTime;
        foreach (var p in resumed)
        {
            p.CurrentRaceTime += shift;
            if (p.LapNumber == 0 && p.CurrentLap > 0f) p.CurrentLap += shift;
        }
        var after = feed.PushAll(resumed).Where(HudFeed.Clocked).ToList();

        Assert.Contains(after, x => x.F.Delta.MapRoute is { IsLap: false } r && r.Distance < 3100f);
        foreach (var (p, f) in after.Where(x => x.P.LapNumber == 0))
        {
            Assert.Equal(1, f.Hud.Lap);
            Assert.Null(f.Delta.WholeRoute);
            Assert.Equal(p.DistanceTraveled / HudTracker.GameLapUnits, f.Hud.Progress!.Value, 4);
        }
        var lap2 = after.First(x => x.P.LapNumber == 1 && x.P.DistanceTraveled >= 5950f * 1.5f).F.Hud;
        Assert.Equal(2, lap2.Lap);
        Assert.InRange(lap2.Progress!.Value, 0.49f, 0.51f);
        Assert.InRange(lap2.RaceProgress!.Value, 0.74f, 0.76f);
    }

    [Fact]
    public void AChampionshipThatDoesNotFitTheRaceIsIgnored()
    {
        var feed = new HudFeed();
        // A sprint, says the championship; but the game counts laps.
        feed.Session.HudRace = new HudRace(null, false);
        var lap2 = feed.PushAll(GameRace.Circuit(2)).Where(x => HudFeed.Clocked(x) && x.P.LapNumber == 1).Select(x => x.F.Hud).ToList();
        Assert.All(lap2, h => Assert.True(h.Circuit));

        var other = new HudFeed();
        // Two laps, says the championship; the race goes on to a third.
        other.Session.HudRace = new HudRace(2, true);
        var hud = other.PushAll(GameRace.Circuit(3)).Where(HudFeed.Clocked).Select(x => x.F.Hud).ToList();
        Assert.Contains(hud, h => h.Lap == 2 && h.TotalLaps == 2);
        Assert.All(hud.Where(h => h.Lap == 3), h => Assert.Null(h.TotalLaps));
        Assert.Null(new HudRace(0, true).TotalLaps);
    }

    [Fact]
    public void AChampionshipCircuitIsCorrectedWhenTheClocksShowASprint()
    {
        // The championship's race "now" can be another one (its next race, a sprint restarted, a stray
        // number read as laps): three laps, it says, but past the line the lap clock still runs with the
        // race clock, which only a sprint does.
        var feed = new HudFeed();
        feed.Session.HudRace = new HudRace(3, true);
        var frames = feed.PushAll(GameRace.Sprint()).Where(HudFeed.Clocked).ToList();

        // On the grid nothing contradicts it yet.
        var grid = frames.Last(x => x.P.DistanceTraveled < 0f).F.Hud;
        Assert.True(grid.Circuit);
        Assert.Equal(3, grid.TotalLaps);
        var past = frames.Where(x => x.P.DistanceTraveled > HudTracker.MinLapUnits).ToList();
        Assert.True(past.Count > frames.Count * 0.9);
        Assert.All(past, x =>
        {
            Assert.False(x.F.Hud.Circuit);
            Assert.Null(x.F.Hud.TotalLaps);
            Assert.Equal(x.F.Hud.Progress, x.F.Hud.RaceProgress);
            Assert.Null(x.F.Hud.EventBest);
        });
        var half = frames.First(x => x.P.DistanceTraveled >= 2975f).F.Hud;
        Assert.InRange(half.RaceProgress!.Value, 0.49f, 0.51f);

        // A real circuit stays one, with the championship's word or without it: its lap clock starts again
        // at the line.
        foreach (var race in new[] { new HudRace(3, true), null })
        {
            var circuit = new HudFeed();
            circuit.Session.HudRace = race;
            var laps = circuit.PushAll(GameRace.Circuit(3)).Where(HudFeed.Clocked).ToList();
            Assert.DoesNotContain(laps, x => x.F.Hud.Circuit == false);
            Assert.All(laps.Where(x => x.P.DistanceTraveled >= 0f), x => Assert.True(x.F.Hud.Circuit));
            if (race != null) Assert.All(laps, x => Assert.Equal(3, x.F.Hud.TotalLaps));
        }

        // The demo's made-up circuit has no grid behind the line, so its clocks run together on its first
        // lap: with its lap's length given (the app's word for the demo) it stays a circuit.
        var demo = new HudFeed();
        demo.Session.HudRace = new HudRace(2, true, SyntheticDrive.LapLength);
        Assert.All(demo.PushAll(SyntheticDrive.Event(2)).Where(HudFeed.Clocked), x => Assert.True(x.F.Hud.Circuit));
    }

    [Fact]
    public void TheReadingIsHeldAcrossALineGapOf175Ms()
    {
        // Measured 2026-12-10 (the owner's recordings): the packets with the lap clock either side of a
        // line were up to 201 ms apart (135 and 175 ms in one race), the line's own packet without it in
        // between. The overlay reads every 15 ms meanwhile.
        var feed = new HudFeed();
        feed.Session.HudRace = new HudRace(3, true);
        var packets = GameRace.Circuit(3);
        var line = packets.FindIndex(p => p.LapNumber == 1 && p.CurrentLap == 0f);
        var before = feed.PushAll(packets.Take(line)).Last().F.Hud;
        var lastClock = feed.Now;
        feed.Now = lastClock + 60 - 16;
        feed.Push(packets[line]);
        for (var t = lastClock + 60; t < lastClock + 175; t += 15)
        {
            var f = feed.Session.Snapshot(t);
            Assert.False(f.Delta.InEvent);
            Assert.True(f.Hud.InEvent, $"{t - lastClock} ms");
            Assert.Equal(before.Lap, f.Hud.Lap);
            Assert.Equal(before.RaceTime, f.Hud.RaceTime);
            Assert.Equal(before.Progress, f.Hud.Progress);
            Assert.Equal(before.Position, f.Hud.Position);
            Assert.True(f.Hud.HasHeading);
            foreach (var kind in new[] { BoxKind.Laps, BoxKind.Times, BoxKind.Position })
                Assert.True(BoxRules.ShouldShow(kind, f), kind.ToString());
            // The delta bar has no such hold (as before).
            Assert.False(BoxRules.ShouldShow(BoxKind.Delta, f));
        }
        feed.Now = lastClock + 175 - 16;
        var next = feed.Push(packets[line + 1]);
        Assert.True(next.Delta.InEvent);
        Assert.Equal(2, next.Hud.Lap);
    }

    [Fact]
    public void TheHeldReadingGoesAfterAboutThreeHundredMilliseconds()
    {
        var feed = new HudFeed();
        var packets = GameRace.Circuit(3);
        var line = packets.FindIndex(p => p.LapNumber == 1 && p.CurrentLap == 0f);
        feed.PushAll(packets.Take(line));
        var lastClock = feed.Now;
        // Packets with the car and no lap clock go on (the roll after a finish, a stop): held a moment, then gone.
        var shown = 0;
        for (var i = 0; i < 30; i++)
        {
            var f = feed.Push(packets[line]);
            Assert.Equal(feed.Now - lastClock <= HudTracker.HoldMs, f.Hud.InEvent);
            Assert.Equal(f.Hud.InEvent, BoxRules.ShouldShow(BoxKind.Laps, f));
            Assert.True(f.Hud.HasHeading);
            if (f.Hud.InEvent) shown++;
        }
        Assert.Equal((int)(HudTracker.HoldMs / 16), shown);
    }

    [Fact]
    public void NothingIsHeldIntoANewEventOrForAnotherCar()
    {
        var packets = GameRace.Circuit(2);
        var mid = packets.FindIndex(p => p.DistanceTraveled > 3000f);
        HudFeed Driven()
        {
            var feed = new HudFeed();
            feed.PushAll(packets.Take(mid));
            return feed;
        }
        static Packet NoClock(Packet p, Action<Packet>? change = null)
        {
            var copy = GameRace.Copy(p);
            copy.CurrentLap = 0f;
            change?.Invoke(copy);
            return copy;
        }

        // The same car, the race clock going on: held.
        Assert.True(Driven().Push(NoClock(packets[mid])).Hud.InEvent);
        // Another car (changed in the menus): not held.
        Assert.False(Driven().Push(NoClock(packets[mid], p => p.CarOrdinal = 247)).Hud.InEvent);
        // The race clock gone back (the next event's start before its lap clock runs): not held.
        Assert.False(Driven().Push(NoClock(packets[mid], p => p.CurrentRaceTime = 0.02f)).Hud.InEvent);
        // An event begun since the last reading (a restart seen between two reads): not held, even with
        // the same car and clock.
        var restarted = Driven();
        restarted.Now += 16;
        restarted.Session.Update(packets[0], restarted.Now);
        Assert.False(restarted.Push(NoClock(packets[mid])).Hud.InEvent);
    }

    [Fact]
    public void TheDemoReadsRightWithItsLapLengthOrFromItsSecondLap()
    {
        var lapLength = SyntheticDrive.LapLength;
        Assert.InRange(lapLength, 942f, 943f);

        var feed = new HudFeed();
        var frames = feed.PushAll(SyntheticDrive.Event(2)).Where(HudFeed.Clocked).ToList();
        // The made-up drive counts metres (942 a lap): on its first lap the game's scale reads low (and,
        // with no grid behind its line, its clocks run together, so without the app's word that lap reads
        // as a sprint)…
        var early = frames.First(x => x.P.DistanceTraveled > lapLength / 2).F.Hud;
        Assert.InRange(early.Progress!.Value, 0.07f, 0.09f);
        // …and from the line on, the lap measured in this event.
        foreach (var (p, f) in frames.Where(x => x.P.LapNumber == 1))
            Assert.InRange(f.Hud.Progress!.Value, (p.DistanceTraveled - lapLength) / lapLength - 0.01f, (p.DistanceTraveled - lapLength) / lapLength + 0.01f);
        Assert.True(frames.Last().F.Hud.Circuit);

        // The demo gives its lap's length (and its laps): right from the start, metres left included.
        var demo = new HudFeed();
        demo.Session.HudRace = new HudRace(2, true, lapLength);
        var told = demo.PushAll(SyntheticDrive.Event(2)).Where(HudFeed.Clocked).ToList();
        foreach (var (p, f) in told)
        {
            var share = p.DistanceTraveled / lapLength;
            Assert.InRange(f.Hud.RaceProgress!.Value, share / 2 - 0.01f, share / 2 + 0.01f);
        }
        var lap2 = told.First(x => x.P.LapNumber == 1 && x.P.DistanceTraveled > lapLength * 1.5f).F.Hud;
        Assert.InRange(lap2.RemainingMetres!.Value, lapLength * 0.49f, lapLength * 0.51f);
        Assert.Null(new HudRace(2, true, 0f).LapUnits);
    }

    [Fact]
    public void TheLastAndBestLapsAreThisEventsOwn()
    {
        var feed = new HudFeed();
        var frames = feed.PushAll(GameRace.Circuit(3, lapSeconds: k => new[] { 60f, 58f, 59f }[k])).Where(HudFeed.Clocked).ToList();

        foreach (var (_, f) in frames.Where(x => x.P.LapNumber == 0))
        {
            Assert.Null(f.Hud.LastLap);
            Assert.Null(f.Hud.EventBest);
            Assert.False(f.Hud.LastWasEventBest);
        }
        var lap2 = frames.First(x => x.P.LapNumber == 1);
        Assert.Equal(lap2.P.LastLap, lap2.F.Hud.LastLap!.Value, 3);
        Assert.InRange(lap2.F.Hud.LastLap!.Value, 59.9f, 60.1f);
        Assert.Equal(lap2.F.Hud.LastLap, lap2.F.Hud.EventBest);
        Assert.True(lap2.F.Hud.LastWasEventBest);

        var lap3 = frames.First(x => x.P.LapNumber == 2);
        Assert.InRange(lap3.F.Hud.LastLap!.Value, 57.9f, 58.1f);
        Assert.Equal(lap3.F.Hud.LastLap, lap3.F.Hud.EventBest);
        Assert.True(lap3.F.Hud.LastWasEventBest);
        Assert.False(lap3.F.Hud.LastRewound);

        // The next event starts again from nothing, best included.
        var next = feed.PushAll(GameRace.Circuit(2, lapSeconds: _ => 61f)).Where(HudFeed.Clocked).ToList();
        Assert.All(next.Where(x => x.P.LapNumber == 0), x => Assert.Null(x.F.Hud.EventBest));
        var again = next.First(x => x.P.LapNumber == 1).F.Hud;
        Assert.InRange(again.EventBest!.Value, 60.9f, 61.1f);
        Assert.True(again.LastWasEventBest);
    }

    [Fact]
    public void ASlowerLapIsNotTheBest()
    {
        var feed = new HudFeed();
        var frames = feed.PushAll(SyntheticDrive.Event(3, paceGain: -0.03f)).Where(HudFeed.Clocked).ToList();
        var third = frames.First(x => x.P.LapNumber == 2).F.Hud;
        Assert.True(third.LastLap > third.EventBest);
        Assert.False(third.LastWasEventBest);
        Assert.Equal(frames.First(x => x.P.LapNumber == 1).F.Hud.LastLap, third.EventBest);
    }

    [Fact]
    public void ARestartStartsTheEventAgain()
    {
        var feed = new HudFeed();
        var packets = GameRace.Circuit(3);
        var line2 = packets.FindIndex(p => p.LapNumber == 1) + 300;
        feed.PushAll(packets.Take(line2));
        Assert.NotNull(feed.Session.Snapshot(feed.Now).Hud.LastLap);

        // The same race from the start, after a few seconds of menus.
        feed.Pause(3);
        var restart = feed.PushAll(packets.Take(300)).Where(HudFeed.Clocked).ToList();
        Assert.All(restart, x => Assert.Null(x.F.Hud.LastLap));
        Assert.All(restart, x => Assert.False(x.F.Hud.LapRewound));
    }

    [Fact]
    public void ARewindFlagsTheLapAndThenTheLastLap()
    {
        var feed = new HudFeed();
        var packets = SyntheticDrive.Event(3, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.LapNumber == 0 && p.DistanceTraveled > 500f);
        var before = feed.PushAll(packets.Take(mid)).Where(HudFeed.Clocked).ToList();
        Assert.All(before, x => Assert.False(x.F.Hud.LapRewound));

        // The game sends zeroed packets while rewinding, then goes on from 4 s before.
        feed.Pause(2);
        var after = feed.PushAll(packets.Skip(mid - 4 * SyntheticDrive.Rate)).Where(HudFeed.Clocked).ToList();
        Assert.All(after.Where(x => x.P.LapNumber == 0), x => Assert.True(x.F.Hud.LapRewound));
        // The lap tracker saw it too (the car was where the lap had been).
        Assert.True(after.First().F.Delta.LapRewound);

        var lap2 = after.Where(x => x.P.LapNumber == 1).ToList();
        Assert.All(lap2, x =>
        {
            Assert.False(x.F.Hud.LapRewound);
            Assert.True(x.F.Hud.LastRewound);
            Assert.True(x.F.Delta.LastRewound);
        });
        // The event's best is that lap, flagged.
        Assert.True(lap2[0].F.Hud.EventBestRewound);
        // A clean lap after it.
        var lap3 = after.First(x => x.P.LapNumber == 2).F.Hud;
        Assert.False(lap3.LastRewound);
        Assert.False(lap3.LapRewound);
    }

    [Fact]
    public void ARewindAcrossTheLineTakesThatLapBack()
    {
        var feed = new HudFeed();
        var packets = SyntheticDrive.Event(3, paceGain: 0.02f).ToList();
        var line = packets.FindIndex(p => p.LapNumber == 2);
        var frames = feed.PushAll(packets.Take(line + 2 * SyntheticDrive.Rate));
        var lap1 = frames.First(x => x.P.LapNumber == 1 && HudFeed.Clocked(x)).F.Hud.LastLap;
        var lap2 = frames.Last().F.Hud.LastLap;
        Assert.True(lap2 < lap1);

        feed.Pause(2);
        var back = feed.PushAll(packets.Skip(line - 3 * SyntheticDrive.Rate).Take(3 * SyntheticDrive.Rate)).Where(HudFeed.Clocked).ToList();
        Assert.All(back, x =>
        {
            Assert.Equal(2, x.F.Hud.Lap);
            Assert.Equal(lap1, x.F.Hud.LastLap);
            Assert.Equal(lap1, x.F.Hud.EventBest);
            Assert.True(x.F.Hud.LapRewound);
        });

        // Over the line again: that lap counts once, with its flag.
        var on = feed.PushAll(packets.Skip(line).Take(SyntheticDrive.Rate)).Where(HudFeed.Clocked).ToList();
        Assert.All(on, x =>
        {
            Assert.Equal(3, x.F.Hud.Lap);
            Assert.True(x.F.Hud.LastRewound);
            Assert.False(x.F.Hud.LapRewound);
        });
    }

    [Fact]
    public void JoinedMidwayTheGameGivesTheLapsBefore()
    {
        var feed = new HudFeed();
        var packets = GameRace.Circuit(4, lapSeconds: k => new[] { 60f, 59f, 58f, 61f }[k]);
        var middle = packets.FindIndex(p => p.LapNumber == 2 && p.DistanceTraveled > 5950f * 2.5f);
        var frames = feed.PushAll(packets.Skip(middle)).Where(HudFeed.Clocked).ToList();

        var now = frames.First().F.Hud;
        Assert.Equal(3, now.Lap);
        Assert.InRange(now.LastLap!.Value, 58.9f, 59.1f);
        Assert.InRange(now.EventBest!.Value, 58.9f, 59.1f);

        var last = frames.First(x => x.P.LapNumber == 3).F.Hud;
        Assert.InRange(last.LastLap!.Value, 57.9f, 58.1f);
        Assert.InRange(last.EventBest!.Value, 57.9f, 58.1f);
        Assert.True(last.LastWasEventBest);
    }

    [Fact]
    public void TheTargetFollowsTheChosenReference()
    {
        var feed = new HudFeed();
        var packets = SyntheticDrive.Event(2, paceGain: 0.02f).ToList();
        var first = feed.PushAll(packets.Where(p => p.LapNumber == 0)).Where(HudFeed.Clocked).ToList();
        Assert.All(first, x => Assert.Null(x.F.Hud.Target));

        var lap2 = packets.Where(p => p.LapNumber == 1).ToList();
        var f = feed.PushAll(lap2.Take(100)).Last().F;
        var lap1Time = f.Hud.LastLap!.Value;
        Assert.Equal(lap1Time, f.Hud.Target!.Value, 3);
        Assert.Equal(f.Delta.CarBest!.Time, f.Hud.Target!.Value);

        feed.Session.HudTarget = HudTarget.None;
        Assert.Null(feed.PushAll(lap2.Skip(100).Take(10)).Last().F.Hud.Target);
        feed.Session.HudTarget = HudTarget.Imported;
        Assert.Null(feed.PushAll(lap2.Skip(110).Take(10)).Last().F.Hud.Target);
        feed.Session.HudTarget = HudTarget.Session;
        Assert.Equal(lap1Time, feed.PushAll(lap2.Skip(120).Take(10)).Last().F.Hud.Target!.Value, 3);
        feed.Session.HudTarget = HudTarget.AnyCar;
        Assert.Equal(lap1Time, feed.PushAll(lap2.Skip(130).Take(10)).Last().F.Hud.Target!.Value, 3);
    }

    [Fact]
    public void APositionChangeShowsForFourSecondsAndTheGridSlotIsNotOne()
    {
        var feed = new HudFeed();
        var frames = new List<(long At, Frame F)>();
        foreach (var p in SyntheticDrive.Event(1))
        {
            var f = feed.Push(p);
            if (f.Hud.InEvent) frames.Add((feed.Now, f));
        }

        var start = frames.First().F.Hud;
        Assert.Equal(4, start.Position);
        Assert.Equal(0, start.PositionChange);
        Assert.False(start.PositionChangedRecently);
        Assert.True(BoxRules.ShouldShow(BoxKind.Position, frames.First().F));

        var change = frames.FindIndex(x => x.F.Hud.Position == 3);
        var at = frames[change].At;
        Assert.Equal(1, frames[change].F.Hud.PositionChange);
        Assert.True(frames[change].F.Hud.PositionChangedRecently);
        foreach (var (now, f) in frames.Skip(change).TakeWhile(x => x.F.Hud.Position == 3))
            Assert.Equal(now - at <= HudTracker.ChangeHoldMs, f.Hud.PositionChangedRecently);
        Assert.Contains(frames, x => x.F.Hud.Position == 3 && !x.F.Hud.PositionChangedRecently);
        Assert.Equal(2, frames.Last().F.Hud.Position);
        Assert.Equal(1, frames.Last().F.Hud.PositionChange);
    }

    [Fact]
    public void LosingAPlaceIsNegativeAndARewindThatGivesItBackIsNoChange()
    {
        var feed = new HudFeed();
        var packets = GameRace.Circuit(1, position: share => share < 0.5f ? 2 : 3);
        var lost = packets.FindIndex(p => p.RacePosition == 3);
        var frames = feed.PushAll(packets.Take(lost + SyntheticDrive.Rate));
        Assert.Equal(-1, frames.Last().F.Hud.PositionChange);
        Assert.True(frames.Last().F.Hud.PositionChangedRecently);

        // Rewound to before the place was lost: the places are as they were, no arrow.
        feed.Pause(1);
        var back = feed.PushAll(packets.Skip(lost - 3 * SyntheticDrive.Rate).Take(SyntheticDrive.Rate)).Where(HudFeed.Clocked).ToList();
        Assert.All(back, x =>
        {
            Assert.Equal(2, x.F.Hud.Position);
            Assert.False(x.F.Hud.PositionChangedRecently);
        });
    }

    [Fact]
    public void HeadingIsDegreesClockwiseFromPlusZ()
    {
        Assert.Equal(0f, HudTracker.Degrees(0f));
        Assert.Equal(90f, HudTracker.Degrees((float)(Math.PI / 2)), 3);
        Assert.Equal(180f, HudTracker.Degrees((float)Math.PI), 3);
        Assert.Equal(180f, HudTracker.Degrees((float)-Math.PI), 3);
        Assert.Equal(270f, HudTracker.Degrees((float)(-Math.PI / 2)), 3);
        Assert.InRange(HudTracker.Degrees((float)(2 * Math.PI)), 0f, 359.999f);

        // Free roam too: a heading, but no event.
        var feed = new HudFeed();
        var roam = feed.Push(SyntheticDrive.FreeRoam(1).First());
        Assert.True(roam.Hud.HasHeading);
        Assert.Equal(90f, roam.Hud.Heading, 3);
        Assert.False(roam.Hud.InEvent);
        Assert.True(BoxRules.ShouldShow(BoxKind.Compass, roam));

        // Menus, or no packet for a while: no heading.
        Assert.False(feed.Push(SyntheticDrive.Menu(1)).Hud.HasHeading);
        Assert.False(feed.Session.Snapshot(feed.Now + TelemetrySession.FreshMs + 1).Hud.HasHeading);
    }

    [Fact]
    public void TheSnapshotNeverHandsOutTheSharedEmptyReading()
    {
        var session = new TelemetrySession();
        var empty = session.Snapshot(0);
        Assert.NotSame(HudReading.None, empty.Hud);
        Assert.False(empty.Hud.InEvent);
        Assert.False(empty.Hud.HasHeading);
        Assert.Same(HudReading.None, new Frame().Hud);
    }
}

public class HudBoxTests
{
    private static Frame Driving(bool inEvent, int position = 0) => new()
    {
        Packet = new Packet { IsRaceOn = true, CarOrdinal = 412, Speed = 30f, CurrentLap = inEvent ? 12f : 0f },
        Fresh = true,
        Delta = inEvent ? new DeltaState { InEvent = true } : DeltaState.None,
        Hud = new HudReading { InEvent = inEvent, Position = position, HasHeading = true },
    };

    [Fact]
    public void TheHudBoxesFollowTheEvent()
    {
        var race = Driving(inEvent: true, position: 3);
        var solo = Driving(inEvent: true);
        var roam = Driving(inEvent: false);
        var menu = new Frame { Packet = SyntheticDrive.Menu(1), Fresh = true };

        foreach (var kind in new[] { BoxKind.Laps, BoxKind.Times })
        {
            Assert.True(BoxRules.ShouldShow(kind, race));
            Assert.True(BoxRules.ShouldShow(kind, solo));
            Assert.False(BoxRules.ShouldShow(kind, roam));
            Assert.False(BoxRules.ShouldShow(kind, menu));
        }
        Assert.True(BoxRules.ShouldShow(BoxKind.Position, race));
        Assert.False(BoxRules.ShouldShow(BoxKind.Position, solo));
        Assert.False(BoxRules.ShouldShow(BoxKind.Position, roam));

        // The HUD's reading held over the line's packet without the lap clock: its boxes stay, the delta
        // bar does not.
        var line = Driving(inEvent: false, position: 3);
        line.Hud.InEvent = true;
        foreach (var kind in new[] { BoxKind.Laps, BoxKind.Times, BoxKind.Position })
            Assert.True(BoxRules.ShouldShow(kind, line));
        Assert.False(BoxRules.ShouldShow(BoxKind.Delta, line));

        Assert.True(BoxRules.ShouldShow(BoxKind.Compass, race));
        Assert.True(BoxRules.ShouldShow(BoxKind.Compass, roam));
        Assert.False(BoxRules.ShouldShow(BoxKind.Compass, menu));
    }

    [Fact]
    public void TheNewKindsComeLastAndKeepTheirNames()
    {
        // Presets, opacity lists and OBS links keep the names: never rename them. The HUD four come right
        // after the races box (the car's dynamics boxes came after them, DynamicsTests).
        var names = Enum.GetNames(typeof(BoxKind));
        var races = Array.IndexOf(names, "Races");
        Assert.Equal(new[] { "Laps", "Times", "Position", "Compass" }, names.Skip(races + 1).Take(4).ToArray());
        Assert.Equal(BoxKind.Compass, new BoxPlacement { Kind = "Compass" }.KindValue);
    }

    [Fact]
    public void APresetWithABoxTakenOutStillLoadsWithoutIt()
    {
        // The wrong-way warning was built on 2026-12-10 and taken out the same day (the owner: "A de
        // contramão não precisava"): a HUD preset made with that build still names it. It loads, the box
        // is left out (no window, no OBS link, not counted), and its own opacity is dropped.
        var json = "{\"Name\":\"HUD Forza Paddock\",\"Boxes\":[" +
                   "{\"Kind\":\"Laps\",\"X\":0.02,\"Y\":0.035,\"Width\":0.13,\"Height\":0.065}," +
                   "{\"Kind\":\"WrongWay\",\"X\":0.4,\"Y\":0.3,\"Width\":0.2,\"Height\":0.08}," +
                   "{\"Kind\":\"Compass\",\"X\":0.02,\"Y\":0.555,\"Width\":0.14,\"Height\":0.04}]}";
        var preset = Json.Read<Preset>(json)!;
        Assert.Equal(3, preset.Boxes.Count);
        Assert.Null(preset.Boxes[1].KindValue);
        Assert.Equal(new BoxKind?[] { BoxKind.Laps, BoxKind.Compass }, preset.Boxes.Where(b => b.KindValue.HasValue).Select(b => b.KindValue).ToArray());
        Assert.Equal(0.555, preset.Find(BoxKind.Compass)!.Y);
        foreach (var b in preset.Boxes) b.Clamp();

        var style = new BoxStyle
        {
            ownOpacity = new List<OwnOpacity> { new OwnOpacity { box = "WrongWay", opacity = 0.7f }, new OwnOpacity { box = "Laps", opacity = 0.8f } },
            ownBackground = new List<OwnOpacity> { new OwnOpacity { box = "WrongWay", opacity = 0.3f } },
        };
        style.Clean();
        Assert.Equal("Laps", Assert.Single(style.ownOpacity!).box);
        Assert.Null(style.ownBackground);
    }

    [Fact]
    public void TheHudOptionsHaveDefaultsAndComeBackClean()
    {
        var fresh = new BoxOptions();
        Assert.Equal(HudLook.Paddock, fresh.LapsLook);
        Assert.Equal(HudLook.Paddock, fresh.TimesLook);
        Assert.Equal(HudLook.Paddock, fresh.PositionLook);
        Assert.Equal(HudTarget.CarBest, fresh.TimesTarget);
        Assert.Equal(CompassModel.Tape, fresh.Compass);
        Assert.True(fresh.lapsBar && fresh.lapsRemaining && fresh.timesRowTarget && fresh.timesRowLap && fresh.timesRowBest && fresh.timesRowTotal);
        Assert.False(fresh.timesRowLast);
        Assert.Equal(3, fresh.timesDecimals);
        Assert.True(fresh.timesFlag && fresh.positionChange && fresh.compassDegrees);

        // A file from before the HUD boxes: their options take the defaults.
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Wheel\",\"races\":\"Focus\"}")!;
        old.Clean();
        Assert.Equal(InputsModel.Wheel, old.Inputs);
        Assert.Equal(HudLook.Paddock, old.LapsLook);
        Assert.Equal(HudTarget.CarBest, old.TimesTarget);
        Assert.True(old.lapsBar);
        Assert.False(old.timesRowLast);
        Assert.Equal(3, old.timesDecimals);
        Assert.True(old.compassDegrees);

        var broken = Json.Read<BoxOptions>("{\"lapsLook\":\"Fancy\",\"timesTarget\":\"Ghost\",\"compassModel\":\"Needle\",\"timesDecimals\":7,\"positionLook\":\"3\"}")!;
        broken.Clean();
        Assert.Equal(nameof(HudLook.Paddock), broken.lapsLook);
        Assert.Equal(nameof(HudLook.Paddock), broken.positionLook);
        Assert.Equal(nameof(HudTarget.CarBest), broken.timesTarget);
        Assert.Equal(nameof(CompassModel.Tape), broken.compassModel);
        Assert.Equal(3, broken.timesDecimals);
        broken.timesDecimals = 0;
        broken.Clean();
        Assert.Equal(1, broken.timesDecimals);

        var chosen = new BoxOptions
        {
            lapsLook = nameof(HudLook.Legacy),
            timesLook = nameof(HudLook.Legacy),
            positionLook = nameof(HudLook.Legacy),
            lapsBar = false,
            lapsRemaining = false,
            timesTarget = nameof(HudTarget.Session),
            timesRowTarget = false,
            timesRowLap = false,
            timesRowLast = true,
            timesRowBest = false,
            timesRowTotal = false,
            timesDecimals = 2,
            timesFlag = false,
            positionChange = false,
            compassModel = nameof(CompassModel.Ring),
            compassDegrees = false,
        };
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.Equal(HudLook.Legacy, back.LapsLook);
        Assert.Equal(HudLook.Legacy, back.TimesLook);
        Assert.Equal(HudLook.Legacy, back.PositionLook);
        Assert.Equal(HudTarget.Session, back.TimesTarget);
        Assert.Equal(CompassModel.Ring, back.Compass);
        Assert.False(back.lapsBar || back.lapsRemaining || back.timesRowTarget || back.timesRowLap || back.timesRowBest || back.timesRowTotal);
        Assert.True(back.timesRowLast);
        Assert.Equal(2, back.timesDecimals);
        Assert.False(back.timesFlag || back.positionChange || back.compassDegrees);
    }

    /// <summary>Two boxes do not cover each other (touching edges are fine: sums of fractions are not exact).</summary>
    private static bool Apart(BoxPlacement a, BoxPlacement c)
    {
        const double edge = 1e-9;
        return a.X + a.Width <= c.X + edge || c.X + c.Width <= a.X + edge || a.Y + a.Height <= c.Y + edge || c.Y + c.Height <= a.Y + edge;
    }

    private static void AssertOnScreen(BoxPlacement b)
    {
        var copy = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height };
        copy.Clamp();
        Assert.Equal((b.X, b.Y, b.Width, b.Height), (copy.X, copy.Y, copy.Width, copy.Height));
    }

    [Fact]
    public void TheHudPresetHasEveryElementOnScreenWithoutOverlaps()
    {
        var hud = Preset.Hud("HUD");
        Assert.Equal("HUD", hud.Name);
        var kinds = hud.Boxes.Select(b => b.KindValue).ToList();
        Assert.Equal(new BoxKind?[] { BoxKind.Laps, BoxKind.Times, BoxKind.Position, BoxKind.Radar, BoxKind.Compass, BoxKind.Speedometer, BoxKind.Races }, kinds.ToArray());
        foreach (var b in hud.Boxes) AssertOnScreen(b);
        for (var i = 0; i < hud.Boxes.Count; i++)
            for (var j = i + 1; j < hud.Boxes.Count; j++)
                Assert.True(Apart(hud.Boxes[i], hud.Boxes[j]), $"{hud.Boxes[i].Kind} overlaps {hud.Boxes[j].Kind}");

        // The game's timing rows: four of 0.03125 of the screen (45 px apart at 1440), the position about one.
        Assert.Equal(0.125, hud.Find(BoxKind.Times)!.Height, 6);
        Assert.InRange(hud.Find(BoxKind.Position)!.Height, 0.03125, 0.04);

        // The upcoming races box comes too, at its own place: the race's laps come only from the
        // championship that box reads (ADR-0030, item 7).
        var races = hud.Find(BoxKind.Races)!;
        var own = Preset.Placement(BoxKind.Races);
        Assert.Equal((own.X, own.Y, own.Width, own.Height), (races.X, races.Y, races.Width, races.Height));
        // Both show on the screen before the start: the speedometer sits under its column. Its height
        // follows its width and its design's shape, so the default design stays on screen up to 21:9.
        var speedo = hud.Find(BoxKind.Speedometer)!;
        Assert.True(races.Y + races.Height <= speedo.Y + 1e-9);
        var aspect = SpeedoStyles.BuiltIn[0].Aspect;
        foreach (var (w, h) in new[] { (1920, 1080), (1920, 1200), (2560, 1080), (3440, 1440) })
        {
            var bottom = speedo.Y + speedo.Width * w / h * aspect;
            Assert.True(bottom <= 1.0, $"{w}x{h}: the speedometer ends at {bottom:0.000}");
        }

        var back = Json.Read<Preset>(Json.Write(hud))!;
        Assert.Equal(hud.Boxes.Count, back.Boxes.Count);
        Assert.Equal(BoxKind.Speedometer, back.Boxes[5].KindValue);
        Assert.Equal(BoxKind.Races, back.Boxes[6].KindValue);
    }

    [Fact]
    public void ANewHudBoxInAPresetOfOnesOwnSitsClearOfTheBoxesShowingWithIt()
    {
        var kinds = new[] { BoxKind.Laps, BoxKind.Times, BoxKind.Position, BoxKind.Compass };
        var placed = kinds.Select(Preset.Placement).ToList();
        // What can show with them: the default preset's boxes and where the radar and the speedometer go
        // when turned on. The tunes, notes and upcoming races boxes show in the menus, never in an event.
        var menus = new BoxKind?[] { BoxKind.Tunes, BoxKind.CarNotes, BoxKind.Races };
        var others = Preset.Default("x").Boxes.Where(b => !menus.Contains(b.KindValue))
                           .Concat(new[] { Preset.Placement(BoxKind.Radar), Preset.Placement(BoxKind.Speedometer) })
                           .ToList();
        Assert.Equal(7, others.Count);
        for (var i = 0; i < kinds.Length; i++)
        {
            var b = placed[i];
            Assert.Equal(kinds[i], b.KindValue);
            AssertOnScreen(b);
            foreach (var o in others.Concat(placed.Where(x => x != b)))
                Assert.True(Apart(b, o), $"{b.Kind} overlaps {o.Kind}");
        }

        // Laps, times and position as tall as the HUD preset's, stacked top left between the car box and
        // the delta bar, clear of the game's list of the cars (top right, kept on).
        var hud = Preset.Hud("");
        var car = Preset.Default("x").Find(BoxKind.Car)!;
        var delta = Preset.Default("x").Find(BoxKind.Delta)!;
        foreach (var kind in new[] { BoxKind.Laps, BoxKind.Times, BoxKind.Position })
        {
            var p = Preset.Placement(kind);
            var h = hud.Find(kind)!;
            Assert.Equal(h.Height, p.Height);
            Assert.True(p.X >= car.X + car.Width && p.X + p.Width <= delta.X, $"{kind} is not between the car box and the delta bar");
            Assert.True(p.X + p.Width < 0.5, $"{kind} is not on the left");
        }
        var radar = Preset.Placement(BoxKind.Radar);
        var compass = Preset.Placement(BoxKind.Compass);
        Assert.Equal(radar.X, compass.X);
        Assert.InRange(compass.Y - (radar.Y + radar.Height), 0.0, 0.02);

        // The default preset and the other boxes' places stay as they were.
        var start = Preset.Default("x");
        Assert.Equal(7, start.Boxes.Count);
        Assert.Equal(BoxKind.Inputs, start.Boxes[1].KindValue);
        Assert.DoesNotContain(start.Boxes, b => b.KindValue >= BoxKind.Laps);
        Assert.Equal(0.70, Preset.Placement(BoxKind.Speedometer).X);
        Assert.Equal(0.03, Preset.Placement(BoxKind.Radar).X);
    }
}

public class SyntheticDriveHudTests
{
    [Fact]
    public void TheMadeUpRaceHasTwoOvertakes()
    {
        var places = SyntheticDrive.Event(2).Select(p => p.RacePosition).ToList();
        Assert.Equal(4, places[0]);
        Assert.Equal(2, places[^1]);
        var changes = places.Zip(places.Skip(1), (a, b) => b - a).Where(d => d != 0).ToList();
        Assert.Equal(new[] { -1, -1 }, changes.ToArray());
        Assert.All(SyntheticDrive.FreeRoam(1), p => Assert.Equal(0, p.RacePosition));
    }

    [Fact]
    public void TheYawFollowsTheWayTheCarGoes()
    {
        foreach (var packets in new[] { SyntheticDrive.Event(1).ToList(), SyntheticDrive.Event(0, sprintMeters: 1500f).ToList(), SyntheticDrive.FreeRoam(2).ToList() })
        {
            var checkedCount = 0;
            for (var i = 0; i + 1 < packets.Count; i++)
            {
                var a = packets[i];
                var b = packets[i + 1];
                var dx = b.PositionX - a.PositionX;
                var dz = b.PositionZ - a.PositionZ;
                if (dx * dx + dz * dz < 0.01f) continue;
                var way = Math.Atan2(dx, dz);
                var diff = Math.Abs(Math.IEEERemainder(a.Yaw - way, 2 * Math.PI));
                Assert.True(diff < Math.PI / 90, $"yaw {a.Yaw} way {way} at {i}");
                checkedCount++;
            }
            Assert.True(checkedCount > 50);
        }
    }

    [Fact]
    public void TheMadeUpDriveStaysTheSame()
    {
        var a = SyntheticDrive.Event(2).Select(p => Convert.ToBase64String(p.ToBytes())).ToList();
        var b = SyntheticDrive.Event(2).Select(p => Convert.ToBase64String(p.ToBytes())).ToList();
        Assert.Equal(a, b);
        var back = Packet.Parse(SyntheticDrive.Event(1).Skip(500).First().ToBytes(), Packet.Length)!;
        Assert.Equal(SyntheticDrive.Event(1).Skip(500).First().Yaw, back.Yaw);
        Assert.Equal(4, back.RacePosition);
    }
}

public class LapTrackerHudTests
{
    [Fact]
    public void AWholeLapGivesTheRoutesLength()
    {
        var tracker = new LapTracker();
        var lapLength = SyntheticDrive.LapLength;
        foreach (var p in SyntheticDrive.Event(2))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent) continue;
            if (p.LapNumber == 0)
            {
                Assert.Null(s.WholeRoute);
                Assert.Null(s.RouteLength);
                Assert.Null(s.RouteMetres);
            }
            else
            {
                Assert.True(s.WholeRoute!.IsLap);
                Assert.InRange(s.RouteLength!.Value, lapLength - 2f, lapLength + 2f);
                Assert.InRange(s.RouteMetres!.Value, lapLength * 0.99f, lapLength * 1.01f);
            }
        }
    }

    [Fact]
    public void AShortRunIsNotTheRoutesLength()
    {
        // The made-up sprint is 1,500 m: far less than a whole route of the game (5,920 units and more),
        // like a race left midway. Stored, it draws the minimap but does not give the route's length.
        var tracker = new LapTracker();
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 1500f)) tracker.Update(p);
        var seen = 0;
        foreach (var p in SyntheticDrive.Event(0, sprintMeters: 1500f).Take(600))
        {
            tracker.Update(p);
            var s = tracker.State;
            if (!s.InEvent || s.MapRoute == null) continue;
            seen++;
            Assert.False(s.MapRoute.IsLap);
            Assert.Null(s.WholeRoute);
            Assert.Null(s.RouteLength);
            Assert.Null(s.RouteMetres);
        }
        Assert.True(seen > 100);
    }

    [Fact]
    public void ARewindIsKeptWithTheLap()
    {
        var tracker = new LapTracker();
        var packets = SyntheticDrive.Event(2, paceGain: 0f).ToList();
        var mid = packets.FindIndex(p => p.DistanceTraveled > 400f);
        foreach (var p in packets.Take(mid)) tracker.Update(p);
        Assert.False(tracker.State.LapRewound);
        for (var i = 0; i < 2 * SyntheticDrive.Rate; i++) tracker.Update(SyntheticDrive.Menu(1));
        foreach (var p in packets.Skip(mid - 3 * SyntheticDrive.Rate).Take(SyntheticDrive.Rate)) tracker.Update(p);
        Assert.True(tracker.State.LapRewound);
        Assert.False(tracker.State.LastRewound);
        foreach (var p in packets.Skip(mid - 2 * SyntheticDrive.Rate).TakeWhile(p => p.LapNumber == 0 || p.CurrentLap < 5f)) tracker.Update(p);
        Assert.Equal(1, tracker.State.LapNumber);
        Assert.False(tracker.State.LapRewound);
        Assert.True(tracker.State.LastRewound);
    }
}
