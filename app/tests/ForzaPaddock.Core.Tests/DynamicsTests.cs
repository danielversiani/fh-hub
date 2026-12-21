using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>Made-up packets for the drift angle, G-force and suspension trackers.</summary>
internal static class Dyn
{
    public const float G = 9.80665f;

    /// <summary>A car at <paramref name="kmh"/> whose nose points <paramref name="degrees"/> right of the way it goes.</summary>
    public static Packet Sliding(float degrees, float kmh = 100f, int steer = 0, float accelX = 0f, int car = 77)
    {
        var v = kmh / 3.6f;
        var rad = degrees * Math.PI / 180.0;
        return new Packet
        {
            IsRaceOn = true,
            CarOrdinal = car,
            Speed = v,
            VelocityX = (float)(-v * Math.Sin(rad)),
            VelocityZ = (float)(v * Math.Cos(rad)),
            Steer = steer,
            AccelerationX = accelX,
        };
    }

    /// <summary>A car accelerating <paramref name="gx"/> G to its right and <paramref name="gz"/> G forwards.</summary>
    public static Packet Pull(float gx, float gz, float speed = 30f, int car = 77, float gy = 0f) => new()
    {
        IsRaceOn = true,
        CarOrdinal = car,
        Speed = speed,
        AccelerationX = gx * G,
        AccelerationY = gy * G,
        AccelerationZ = gz * G,
    };

    /// <summary>The four wheels' travel, with the metres the way FH6 sends them (13 cm front, 12 cm rear, 0 at 0.36).</summary>
    public static Packet Wheels(float fl, float fr, float rl, float rr, int car = 77, bool metres = true) => new()
    {
        IsRaceOn = true,
        CarOrdinal = car,
        Speed = 20f,
        SuspensionTravel = new WheelSet(fl, fr, rl, rr),
        SuspensionMetres = metres
            ? new WheelSet(0.13f * (fl - 0.36f), 0.13f * (fr - 0.36f), 0.12f * (rl - 0.36f), 0.12f * (rr - 0.36f))
            : default,
    };
}

public class DriftTests
{
    private sealed class Feed
    {
        public readonly DriftTracker Tracker = new();
        public long Now;

        public DriftReading Push(float degrees, long ms, float kmh = 100f)
        {
            var end = Now + ms;
            var r = Tracker.Read(true, Now);
            while (Now < end)
            {
                Now += 16;
                Tracker.Update(Dyn.Sliding(degrees, kmh), Now);
                r = Tracker.Read(true, Now);
            }
            return r;
        }
    }

    [Fact]
    public void TheAngleIsPositiveWithTheNoseRightOfTheWayTheCarGoes()
    {
        // The car moves to its own left (VelocityX < 0): its nose points right of the way it goes.
        Assert.Equal(20f, DriftTracker.AngleOf(Dyn.Sliding(20f))!.Value, 3);
        Assert.Equal(-35f, DriftTracker.AngleOf(Dyn.Sliding(-35f))!.Value, 3);
        Assert.Equal(0f, DriftTracker.AngleOf(Dyn.Sliding(0f))!.Value, 3);

        // As measured on the owner's recordings: in a right-hand corner (the car accelerating to its right)
        // the tail goes out to the left, so the nose points right of the way the car goes; and in a big
        // slide the wheel is counter-steered to the left.
        var slide = Dyn.Sliding(30f, steer: -70, accelX: 9f);
        var angle = DriftTracker.AngleOf(slide)!.Value;
        Assert.True(angle > 0f);
        Assert.Equal(Math.Sign(slide.AccelerationX), Math.Sign(angle));
        Assert.Equal(-Math.Sign(slide.Steer), Math.Sign(angle));

        var t = new DriftTracker();
        t.Update(Dyn.Sliding(-25f), 16);
        var r = t.Read(true, 16);
        Assert.True(r.Valid);
        Assert.Equal(-25f, r.Angle, 3);
        Assert.Equal(-1, r.Side);
    }

    [Fact]
    public void TheAngleIsReadOnlyMovingForwardsAboveTwentyKmh()
    {
        Assert.Null(DriftTracker.AngleOf(Dyn.Sliding(20f, kmh: 19f)));
        Assert.Null(DriftTracker.AngleOf(Dyn.Sliding(20f, kmh: 20f)));
        Assert.NotNull(DriftTracker.AngleOf(Dyn.Sliding(20f, kmh: 21f)));
        var backwards = Dyn.Sliding(0f);
        backwards.VelocityZ = -10f;
        Assert.Null(DriftTracker.AngleOf(backwards));
        // Sideways at 90° (VelocityZ 0) or more is not read either.
        var sideways = Dyn.Sliding(0f);
        sideways.VelocityZ = 0f;
        sideways.VelocityX = -25f;
        Assert.Null(DriftTracker.AngleOf(sideways));
        var menu = Dyn.Sliding(20f);
        menu.IsRaceOn = false;
        Assert.Null(DriftTracker.AngleOf(menu));

        var feed = new Feed();
        var slow = feed.Push(25f, 500, kmh: 12f);
        Assert.False(slow.Valid);
        Assert.Equal(0f, slow.Angle);
        Assert.Equal(0, slow.Side);
        Assert.False(slow.Drifting);
        // Nothing when the packets are not fresh.
        var stale = feed.Tracker.Read(false, feed.Now);
        Assert.False(stale.Valid);
        Assert.False(stale.Recently);
    }

    [Fact]
    public void TheAngleIsLightlySmoothed()
    {
        var feed = new Feed();
        feed.Push(0f, 200);
        // One packet after a step to 30°: about a fifth of the way (16 ms of a 70 ms time constant).
        var r = feed.Push(30f, 16);
        Assert.InRange(r.Angle, 4f, 8f);
        // 210 ms later (three time constants): nearly there.
        r = feed.Push(30f, 208);
        Assert.InRange(r.Angle, 28f, 30f);
    }

    [Fact]
    public void ADriftStartsAfterAQuarterSecondOverTheThresholdAndEndsAfterSixTenthsUnder()
    {
        var feed = new Feed();
        Assert.False(feed.Push(15f, 224).Drifting);
        var on = feed.Push(15f, 48);
        Assert.True(on.Drifting);
        Assert.True(on.Recently);
        Assert.Equal(0f, on.SinceEnd);
        Assert.InRange(on.DriftSeconds, 0.24f, 0.3f);

        // Under the threshold, the drift goes on for 0.6 s.
        var under = feed.Push(4f, 500);
        Assert.True(under.Drifting);
        var ended = feed.Push(4f, 200);
        Assert.False(ended.Drifting);
        Assert.True(ended.Recently);
        Assert.InRange(ended.SinceEnd, 0f, 0.2f);
        Assert.Equal(15f, ended.Peak, 2);
        Assert.Equal(1, ended.PeakSide);
        // It lasted from the first packet over the threshold until the angle went under it.
        Assert.InRange(ended.DriftSeconds, 0.27f, 0.36f);

        // The box (with "while drifting") stays 1.5 s after the end; the peak 2 s.
        Assert.True(feed.Push(4f, 1300).Recently);
        var later = feed.Push(4f, 200);
        Assert.False(later.Recently);
        Assert.Equal(15f, later.Peak, 2);
        var gone = feed.Push(4f, 600);
        Assert.Equal(0f, gone.Peak);
        Assert.Equal(0, gone.PeakSide);
        Assert.Equal(0f, gone.DriftSeconds);
    }

    [Fact]
    public void TheThresholdIsTheOption()
    {
        var feed = new Feed();
        feed.Tracker.Threshold = 20f;
        Assert.False(feed.Push(15f, 2000).Drifting);
        Assert.True(feed.Push(22f, 400).Drifting);
        Assert.Equal(20f, feed.Tracker.Read(true, feed.Now).Threshold);

        feed.Tracker.Threshold = 2f;
        Assert.Equal(DriftTracker.MinThreshold, feed.Tracker.Threshold);
        feed.Tracker.Threshold = 45f;
        Assert.Equal(DriftTracker.MaxThreshold, feed.Tracker.Threshold);
        feed.Tracker.Threshold = float.NaN;
        Assert.Equal(DriftTracker.DefaultThreshold, feed.Tracker.Threshold);
    }

    [Fact]
    public void ThePeakIsTheLargestAngleOfTheDriftEitherSide()
    {
        var feed = new Feed();
        feed.Push(12f, 400);
        feed.Push(30f, 400);
        var r = feed.Push(18f, 400);
        Assert.True(r.Drifting);
        Assert.InRange(r.Peak, 29.5f, 30f);
        Assert.Equal(1, r.PeakSide);

        // A quick switch to the other side (under the threshold for less than 0.6 s) is the same drift.
        r = feed.Push(-35f, 400);
        Assert.True(r.Drifting);
        Assert.InRange(r.Peak, 34.5f, 35f);
        Assert.Equal(-1, r.PeakSide);
        Assert.Equal(-1, r.Side);
        Assert.InRange(r.DriftSeconds, 1.4f, 1.7f);

        // A new drift starts its own peak.
        feed.Push(0f, 3000);
        r = feed.Push(14f, 400);
        Assert.True(r.Drifting);
        Assert.InRange(r.Peak, 13.5f, 14f);
    }

    [Fact]
    public void TheDriftBoxShowsAroundADriftOrAlways()
    {
        var session = new TelemetrySession();
        long now = 0;
        Frame Push(Packet p, long ms)
        {
            var end = now + ms;
            while (now < end)
            {
                now += 16;
                // A moving car: the same numbers over and over would be a frozen world (a loading screen).
                p.PositionZ += 0.5f;
                session.Update(Packet.Parse(p.ToBytes(), Packet.Length)!, now);
            }
            return session.Snapshot(now);
        }

        var straight = Push(Dyn.Sliding(1f), 1000);
        Assert.False(BoxRules.ShouldShow(BoxKind.Drift, straight));
        Assert.True(BoxRules.ShouldShow(BoxKind.GForce, straight));
        Assert.True(BoxRules.ShouldShow(BoxKind.Suspension, straight));

        var sliding = Push(Dyn.Sliding(25f), 500);
        Assert.True(sliding.Drift.Drifting);
        Assert.True(BoxRules.ShouldShow(BoxKind.Drift, sliding));
        var after = Push(Dyn.Sliding(1f), 1500);
        Assert.False(after.Drift.Drifting);
        Assert.True(BoxRules.ShouldShow(BoxKind.Drift, after));
        Assert.False(BoxRules.ShouldShow(BoxKind.Drift, Push(Dyn.Sliding(1f), 1000)));

        // The option: always while driving, and the threshold comes from the session too.
        session.DriftShow = DriftShow.Always;
        session.DriftThreshold = 28f;
        var always = Push(Dyn.Sliding(1f), 100);
        Assert.True(BoxRules.ShouldShow(BoxKind.Drift, always));
        Assert.Equal(28f, always.Drift.Threshold);
        Assert.False(Push(Dyn.Sliding(25f), 600).Drift.Drifting);

        // Not driving: no box at all.
        var menu = Push(SyntheticDrive.Menu(1), 100);
        Assert.False(BoxRules.ShouldShow(BoxKind.Drift, menu));
        Assert.False(BoxRules.ShouldShow(BoxKind.GForce, menu));
        Assert.False(BoxRules.ShouldShow(BoxKind.Suspension, menu));
    }
}

public class GForceTests
{
    private sealed class Feed
    {
        public readonly GForceTracker Tracker;
        public long Now;

        public Feed(IGForceStore? store = null) => Tracker = new GForceTracker(store);

        public GForceReading Push(float gx, float gz, long ms, float speed = 30f, int car = 77, long step = 16)
        {
            var end = Now + ms;
            while (Now < end)
            {
                Now += step;
                Tracker.Update(Dyn.Pull(gx, gz, speed, car), Now);
            }
            return Tracker.Read(true, Now);
        }

        public GForceReading One(Packet p)
        {
            Now += 16;
            Tracker.Update(p, Now);
            return Tracker.Read(true, Now);
        }
    }

    private sealed class Store : IGForceStore
    {
        public GForceRecords? Kept;
        public int Saves;

        public GForceRecords? Load() => Kept;

        public void Save(GForceRecords records)
        {
            Saves++;
            Kept = Json.Read<GForceRecords>(Json.Write(records));
        }
    }

    [Fact]
    public void AOnePacketSpikeNeverBecomesAPeak()
    {
        var feed = new Feed();
        feed.Push(1f, 0f, 2000);
        Assert.InRange(feed.Tracker.Read(true, feed.Now).Right, 0.999f, 1.001f);
        // A kerb: one packet at 6 G. A contact: 0.1 s at 3 G.
        feed.One(Dyn.Pull(6f, 0f));
        feed.Push(1f, 0f, 1000);
        feed.Push(3f, 0f, 96);
        var r = feed.Push(1f, 0f, 1000);
        Assert.InRange(r.Right, 0.999f, 1.001f);
        Assert.Equal(0f, r.Left);
    }

    [Fact]
    public void AValueHeldLongEnoughBecomesAPeak()
    {
        // The rule: the 100 ms mean must stay there over a 0.25 s window, so a value counts whole once
        // held about 0.35 s; held 0.3 s it counts in part (the window still sees the mean filling up).
        var whole = new Feed();
        whole.Push(0f, 0f, 1000);
        whole.Push(1.5f, 0f, 352);
        var r = whole.Push(0f, 0f, 1000);
        Assert.InRange(r.Right, 1.499f, 1.501f);

        var part = new Feed();
        part.Push(0f, 0f, 1000);
        part.Push(1.5f, 0f, 304);
        r = part.Push(0f, 0f, 1000);
        Assert.InRange(r.Right, 0.8f, 1.2f);

        // Braking and accelerating are peaks of their own.
        var brake = new Feed();
        brake.Push(0f, -1.3f, 1000);
        r = brake.Push(0f, 0.6f, 1000);
        Assert.InRange(r.Brake, 1.299f, 1.301f);
        Assert.InRange(r.Accel, 0.599f, 0.601f);
        Assert.Equal(0f, r.Right);
    }

    [Fact]
    public void CrashesAreLeftOutAndNothingCountsJustAfterThem()
    {
        var feed = new Feed();
        var before = feed.Push(1f, 0f, 1000);
        Assert.InRange(before.X, 0.99f, 1.01f);
        // Over 8 G on any axis: a crash, not shown either.
        var hit = feed.One(Dyn.Pull(9f, 0f));
        Assert.InRange(hit.X, 0.99f, 1.01f);
        Assert.InRange(feed.One(Dyn.Pull(0f, 0f, gy: 8.5f)).X, 0.99f, 1.01f);
        // The run-off after it, held but within a second of the hit: not the car's limit.
        var runOff = feed.Push(0f, -4.5f, 600);
        Assert.Equal(0f, runOff.Brake);
        Assert.InRange(runOff.Z, -4.6f, -4.4f);
        // Later it counts again.
        var after = feed.Push(1.2f, 0f, 1000);
        Assert.InRange(after.Right, 1.199f, 1.201f);
    }

    [Fact]
    public void PeaksCountOnlyWhileDriving()
    {
        var feed = new Feed();
        var standing = feed.Push(1.5f, 0f, 2000, speed: 0.5f);
        Assert.Equal(0f, standing.Right);
        Assert.Equal(0f, standing.DrivingSeconds);
        // The G now still shows.
        Assert.InRange(standing.X, 1.49f, 1.51f);
        var off = new Packet { IsRaceOn = false, CarOrdinal = 0 };
        feed.One(off);
        Assert.False(feed.Tracker.Read(true, feed.Now).Valid);
        var driving = feed.Push(1.5f, 0f, 2000);
        Assert.InRange(driving.Right, 1.499f, 1.501f);
        Assert.InRange(driving.DrivingSeconds, 1.9f, 2.1f);
    }

    [Fact]
    public void TheEnvelopeKeepsTheMostHeldInEachTenDegrees()
    {
        Assert.Equal(18, GForceTracker.SectorOf(1f, 0f));
        Assert.Equal(9, GForceTracker.SectorOf(0f, -1f));
        Assert.Equal(27, GForceTracker.SectorOf(0f, 1f));
        Assert.Equal(0, GForceTracker.SectorOf(-1f, -0.001f));
        Assert.Equal(35, GForceTracker.SectorOf(-1f, 0.001f));
        Assert.Equal(5.0, GForceTracker.SectorAngle(18) * 180 / Math.PI, 6);

        var feed = new Feed();
        feed.Push(1.2f, 0f, 1000);
        feed.Push(0f, -1f, 1000);
        feed.Push(0.8f, -0.8f, 1000);
        var r = feed.Push(0f, 0f, 500);
        Assert.Equal(GForceTracker.Sectors, r.Envelope.Length);
        Assert.InRange(r.Envelope[18], 1.199f, 1.201f);
        Assert.InRange(r.Envelope[9], 0.999f, 1.001f);
        Assert.InRange(r.Envelope[13], 1.13f, 1.133f);
        Assert.InRange(r.Limit, 1.199f, 1.201f);
        // Left and accelerating were never held: nothing there.
        Assert.Equal(0f, r.Envelope[0]);
        Assert.Equal(0f, r.Envelope[27]);
    }

    [Fact]
    public void TheScaleFollowsTheCarOnRoundValues()
    {
        Assert.Equal(1.75f, GForceTracker.RoundScale(1.65f));
        Assert.Equal(2f, GForceTracker.RoundScale(2f));
        Assert.Equal(2.5f, GForceTracker.RoundScale(2.01f));
        Assert.Equal(3.5f, GForceTracker.RoundScale(3.19f));
        Assert.Equal(4f, GForceTracker.RoundScale(4f));
        Assert.Equal(5f, GForceTracker.RoundScale(4.4f));
        Assert.Equal(0.5f, GForceTracker.RoundScale(0.1f));
        Assert.Equal(8f, GForceTracker.RoundScale(12f));

        Assert.Equal(GForceTracker.DefaultScale, GForceTracker.AutoScale(1.5f, 19f));
        Assert.Equal(1.75f, GForceTracker.AutoScale(1.5f, 21f));
        Assert.Equal(GForceTracker.DefaultScale, GForceTracker.AutoScale(0.2f, 100f));

        var feed = new Feed();
        var early = feed.Push(1.5f, 0f, 10_000);
        Assert.Equal(2f, early.Scale);
        var known = feed.Push(1.5f, 0f, 11_000);
        Assert.Equal(1.75f, known.Scale);
        // The option can fix it instead.
        Assert.Equal(1.75f, known.ScaleFor(GForceScale.Auto));
        Assert.Equal(1.5f, known.ScaleFor(GForceScale.G1_5));
        Assert.Equal(4f, known.ScaleFor(GForceScale.G4));
    }

    [Fact]
    public void NearnessWaitsForAMinuteOfDrivingAndARealLimit()
    {
        var feed = new Feed();
        var early = feed.Push(1.2f, 0f, 30_000);
        Assert.Equal(0f, early.Nearness);
        Assert.False(early.LimitKnown);
        feed.Push(1.2f, 0f, 31_000);
        var half = feed.Push(0.6f, 0f, 1000);
        Assert.True(half.LimitKnown);
        Assert.InRange(half.Nearness, 0.49f, 0.51f);
        // Too little G, or a direction the car never held.
        Assert.Equal(0f, feed.Push(0.1f, 0f, 1000).Nearness);
        Assert.Equal(0f, feed.Push(0f, -0.9f, 200).Nearness);
        // At its record and past it.
        Assert.InRange(feed.Push(1.2f, 0f, 1000).Nearness, 0.99f, 1.01f);
    }

    [Fact]
    public void TheReadingIsTheCarsAccelerationTheFeltForceIsThePaintersFlip()
    {
        // Turning right the car accelerates to its right: X is +. The force the driver feels points left;
        // the painter flips both signs for that (its option), the reading does not.
        var feed = new Feed();
        var r = feed.Push(1.1f, -0.4f, 1000);
        Assert.True(r.X > 0f);
        Assert.True(r.Z < 0f);
        Assert.InRange(r.Right, 1.099f, 1.101f);
        Assert.Equal(0f, r.Left);
        Assert.InRange(r.Brake, 0.399f, 0.401f);
        Assert.InRange(r.Combined, 1.16f, 1.18f);
    }

    [Fact]
    public void TheTrailKeepsTheLongestTheBoxDrawsAtMostSixtyPointsASecond()
    {
        var feed = new Feed();
        var r = feed.Push(0.5f, 0f, 12_000, step: 11);
        Assert.Equal((float)BoxOptions.MaxTrailSeconds, GForceTracker.TrailSeconds);
        Assert.InRange(r.Trail.Length, 270, 320);
        Assert.True(r.Trail[0].Age <= GForceTracker.TrailSeconds);
        Assert.True(r.Trail[0].Age > GForceTracker.TrailSeconds - 0.1f);
        Assert.Equal(0f, r.Trail[^1].Age);
        for (var i = 1; i < r.Trail.Length; i++) Assert.True(r.Trail[i].Age < r.Trail[i - 1].Age);
        Assert.Empty(new Feed().Tracker.Read(true, 0).Trail);
    }

    [Fact]
    public void TheSmoothingIsTheOption()
    {
        var none = new Feed();
        none.Tracker.Smoothing = 0f;
        none.Push(0f, 0f, 100);
        Assert.Equal(1f, none.Push(1f, 0f, 16).X, 4);

        var fhc = new Feed();
        fhc.Push(0f, 0f, 100);
        // FH Companion's 0.4 per 1/60 s: about 0.6 of a step after one packet.
        Assert.InRange(fhc.Push(1f, 0f, 16).X, 0.55f, 0.65f);
        fhc.Tracker.Smoothing = 2f;
        Assert.Equal(GForceTracker.MaxSmoothing, fhc.Tracker.Smoothing);
    }

    [Fact]
    public void RecordsArePerCarAndComeBackThroughTheFile()
    {
        var a = new Feed();
        a.Push(1.2f, 0f, 25_000);
        a.Push(0f, -0.9f, 2000, car: 78);
        var records = a.Tracker.Export();
        Assert.Equal(new[] { 77, 78 }, records.cars.Select(c => c.car).ToArray());
        var json = Json.Write(records, indent: false);
        var back = Json.Read<GForceRecords>(json)!;

        var b = new Feed();
        b.Tracker.Import(back);
        var r = b.Push(0.2f, 0f, 100);
        Assert.Equal(77, r.Car);
        Assert.InRange(r.Right, 1.199f, 1.201f);
        Assert.InRange(r.DrivingSeconds, 24.9f, 25.2f);
        Assert.Equal(1.5f, r.Scale);
        var other = b.Push(0.2f, 0f, 100, car: 78);
        Assert.Equal(78, other.Car);
        Assert.Equal(0f, other.Right);
        Assert.InRange(other.Brake, 0.899f, 0.901f);

        // The car in use keeps the larger of what it learned and what the file says.
        var c = new Feed();
        c.Push(0f, -1.6f, 1000);
        c.Tracker.Import(back);
        var merged = c.Push(0f, 0f, 100);
        Assert.InRange(merged.Brake, 1.599f, 1.601f);
        Assert.InRange(merged.Right, 1.199f, 1.201f);
    }

    [Fact]
    public void BrokenOrOlderRecordsAreCleaned()
    {
        var older = Json.Read<GForceRecords>("{\"version\":0,\"cars\":[{\"car\":5,\"right\":2.5}]}")!;
        older.Clean();
        Assert.Empty(older.cars);

        var broken = Json.Read<GForceRecords>(
            "{\"version\":1,\"cars\":[{\"car\":5,\"right\":20,\"left\":-1,\"envelope\":[1.5,2],\"seconds\":-3}," +
            "{\"car\":5,\"right\":1},{\"car\":0,\"right\":1}]}")!;
        broken.Clean();
        var car = Assert.Single(broken.cars);
        Assert.Equal(GForceTracker.CrashG, car.right);
        Assert.Equal(0f, car.left);
        Assert.Equal(GForceTracker.Sectors, car.envelope.Length);
        Assert.Equal(1.5f, car.envelope[0]);
        Assert.Equal(0f, car.envelope[35]);
        Assert.Equal(0f, car.seconds);
        Assert.Null(Json.Read<GForceRecords>("{ not json"));
    }

    [Fact]
    public void TheStoreIsWrittenEveryThirtySecondsAndAtEachCarChange()
    {
        var store = new Store();
        var feed = new Feed(store);
        feed.Push(1f, 0f, 29_000);
        Assert.Equal(0, store.Saves);
        feed.Push(1f, 0f, 2000);
        Assert.Equal(1, store.Saves);
        feed.Push(1f, 0f, 1000, car: 78);
        Assert.Equal(2, store.Saves);
        Assert.Contains(store.Kept!.cars, c => c.car == 77 && c.right > 0.99f);
        Assert.DoesNotContain(store.Kept!.cars, c => c.car == 78);
        feed.Tracker.Flush(feed.Now);
        Assert.Equal(3, store.Saves);
        Assert.Contains(store.Kept!.cars, c => c.car == 78 && c.right > 0.99f);

        // A new session loads them.
        var next = new Feed(store);
        Assert.InRange(next.Push(0f, 0f, 100).Right, 0.999f, 1.001f);

        // The box page's button clears the car in use, and writes at once.
        var saves = store.Saves;
        next.Tracker.ResetCar();
        Assert.Equal(saves + 1, store.Saves);
        var reset = next.Tracker.Read(true, next.Now);
        Assert.Equal(0f, reset.Right);
        Assert.Equal(0f, reset.DrivingSeconds);
        Assert.DoesNotContain(store.Kept!.cars, c => c.car == 77);
        Assert.Contains(store.Kept!.cars, c => c.car == 78);
        // Writing when the app closes.
        next.Push(1f, 0f, 1000);
        next.Tracker.Flush(next.Now);
        Assert.Equal(saves + 2, store.Saves);
        next.Tracker.Flush(next.Now);
        Assert.Equal(saves + 2, store.Saves);
    }

    [Fact]
    public void TheResetClearsTheCarConfirmedEvenAfterACarChange()
    {
        var store = new Store();
        var feed = new Feed(store);
        feed.Push(1f, 0f, 2000, car: 77);
        // The player confirms 77's reset while the game already drives 78.
        feed.Push(1.2f, 0f, 2000, car: 78);
        feed.Tracker.ResetCar(77);
        Assert.DoesNotContain(store.Kept!.cars, c => c.car == 77);
        Assert.Contains(store.Kept!.cars, c => c.car == 78 && c.right > 1.19f);
        var r = feed.Tracker.Read(true, feed.Now);
        Assert.Equal(78, r.Car);
        Assert.InRange(r.Right, 1.199f, 1.201f);
    }

    [Fact]
    public void TheDemoCarsRecordsAreNeverKept()
    {
        var store = new Store();
        var feed = new Feed(store);
        var demo = feed.Push(1f, 0f, 40_000, car: SyntheticDrive.DemoCar);
        // It learns in memory, for the box, but nothing is written.
        Assert.Equal(SyntheticDrive.DemoCar, demo.Car);
        Assert.InRange(demo.Right, 0.999f, 1.001f);
        Assert.Equal(0, store.Saves);
        feed.Push(1f, 0f, 1000, car: 77);
        feed.Tracker.Flush(feed.Now);
        Assert.DoesNotContain(store.Kept!.cars, c => c.car == SyntheticDrive.DemoCar);
        Assert.Contains(store.Kept!.cars, c => c.car == 77);

        // A file with a demo car (written before it was left out) loses it.
        var old = new Store { Kept = Json.Read<GForceRecords>("{\"version\":1,\"cars\":[{\"car\":9999,\"right\":1.5,\"seconds\":60},{\"car\":5,\"right\":1,\"seconds\":60}]}") };
        var next = new Feed(old);
        Assert.Contains(next.Tracker.Export().cars, c => c.car == 5);
        Assert.DoesNotContain(next.Tracker.Export().cars, c => c.car == SyntheticDrive.DemoCar);
    }
}

public class SuspensionTests
{
    private sealed class Feed
    {
        public readonly SuspensionTracker Tracker = new();
        public long Now;

        public SuspensionReading Push(Packet p, long ms = 16, DeltaState? state = null)
        {
            var end = Now + ms;
            while (Now < end)
            {
                Now += 16;
                Tracker.Update(p, state ?? DeltaState.None, Now);
            }
            return Tracker.Read(true, Now);
        }

        public SuspensionReading FrontLeft(float travel, long ms = 16, DeltaState? state = null) =>
            Push(Dyn.Wheels(travel, 0.4f, 0.4f, 0.4f), ms, state);
    }

    private static DeltaState Lap(int lap, float lapTime) => new() { InEvent = true, LapNumber = lap, LapTime = lapTime };

    [Fact]
    public void BumpStopHitsCountOnceUntilTheWheelComesBackDown()
    {
        var feed = new Feed();
        feed.FrontLeft(0.5f, 200);
        Assert.Equal(1, feed.FrontLeft(0.99f).Wheels[0].BottomOuts);
        // Still near the stop: the same hit.
        feed.FrontLeft(0.95f, 100);
        Assert.Equal(1, feed.FrontLeft(0.99f, 100).Wheels[0].BottomOuts);
        // Down under 0.9, then again: a new hit.
        feed.FrontLeft(0.85f, 100);
        var r = feed.FrontLeft(0.985f);
        Assert.Equal(2, r.Wheels[0].BottomOuts);
        Assert.Equal(0, r.Wheels[1].BottomOuts);
        Assert.False(r.PerLap);
    }

    [Fact]
    public void TheBumpStopAndTheHangingWheelAreFlaggedLongEnoughToSee()
    {
        var feed = new Feed();
        feed.FrontLeft(0.5f, 200);
        var hit = feed.FrontLeft(0.99f);
        Assert.True(hit.Wheels[0].BottomOut);
        Assert.False(hit.Wheels[1].BottomOut);
        Assert.True(feed.FrontLeft(0.6f, 272).Wheels[0].BottomOut);
        Assert.False(feed.FrontLeft(0.6f, 48).Wheels[0].BottomOut);

        var air = feed.Push(Dyn.Wheels(0.01f, 0.015f, 0.3f, 0.02f));
        Assert.True(air.Wheels[0].TopOut);
        Assert.True(air.Wheels[1].TopOut);
        Assert.False(air.Wheels[2].TopOut);
        Assert.True(air.Wheels[3].TopOut);
        Assert.False(feed.Push(Dyn.Wheels(0.4f, 0.4f, 0.4f, 0.4f), 400).Wheels[0].TopOut);
    }

    [Fact]
    public void TheCountStartsAgainAtEachLapAndWhenTheEventEnds()
    {
        var feed = new Feed();
        var lap0 = Lap(0, 10f);
        feed.FrontLeft(0.5f, 100, lap0);
        feed.FrontLeft(0.99f, 16, lap0);
        feed.FrontLeft(0.5f, 100, lap0);
        var r = feed.FrontLeft(0.99f, 16, lap0);
        Assert.True(r.PerLap);
        Assert.Equal(2, r.Wheels[0].BottomOuts);

        // The packet at the line has no lap clock: the event goes on.
        Assert.Equal(2, feed.FrontLeft(0.5f, 16).Wheels[0].BottomOuts);
        var next = feed.FrontLeft(0.5f, 16, Lap(1, 0.1f));
        Assert.Equal(0, next.Wheels[0].BottomOuts);
        Assert.Equal(1, feed.FrontLeft(0.99f, 16, Lap(1, 0.2f)).Wheels[0].BottomOuts);

        // The event ends: free roam counts from there.
        feed.FrontLeft(0.5f, 400);
        var roam = feed.FrontLeft(0.5f, 16);
        Assert.False(roam.PerLap);
        Assert.Equal(0, roam.Wheels[0].BottomOuts);
        feed.FrontLeft(0.99f);
        Assert.Equal(1, feed.FrontLeft(0.5f, 100).Wheels[0].BottomOuts);
        // A minute later that hit is gone.
        Assert.Equal(0, feed.FrontLeft(0.5f, 60_100).Wheels[0].BottomOuts);
    }

    [Fact]
    public void TheLapClockStartingAgainAtTheLineIsANewLapARewindIsNot()
    {
        // A circuit's start: LapNumber stays 0 while the lap clock starts again at the line and the race
        // clock goes on.
        var feed = new Feed();
        Packet At(float travel, float raceTime)
        {
            var p = Dyn.Wheels(travel, 0.4f, 0.4f, 0.4f);
            p.CurrentRaceTime = raceTime;
            p.CurrentLap = raceTime;
            return p;
        }
        feed.Push(At(0.5f, 1f), 16, Lap(0, 1f));
        feed.Push(At(0.99f, 1.1f), 16, Lap(0, 1.1f));
        Assert.Equal(1, feed.Push(At(0.5f, 2.5f), 16, Lap(0, 2.5f)).Wheels[0].BottomOuts);
        Assert.Equal(0, feed.Push(At(0.5f, 2.6f), 16, Lap(0, 0.05f)).Wheels[0].BottomOuts);
        feed.Push(At(0.99f, 20f), 16, Lap(0, 17.5f));
        Assert.Equal(1, feed.Push(At(0.5f, 20.1f), 16, Lap(0, 17.6f)).Wheels[0].BottomOuts);
        // A rewind takes both clocks back: the same lap.
        Assert.Equal(1, feed.Push(At(0.5f, 15f), 16, Lap(0, 12.5f)).Wheels[0].BottomOuts);
    }

    [Fact]
    public void ThePeakIsTheHighestOfTheLastThreeSeconds()
    {
        var feed = new Feed();
        feed.FrontLeft(0.4f, 200);
        feed.FrontLeft(0.9f, 16);
        var r = feed.FrontLeft(0.5f, 2800);
        Assert.InRange(r.Wheels[0].Peak, 0.899f, 0.901f);
        Assert.InRange(r.Wheels[1].Peak, 0.399f, 0.401f);
        r = feed.FrontLeft(0.5f, 400);
        Assert.InRange(r.Wheels[0].Peak, 0.499f, 0.501f);
        // The travel itself is lightly smoothed; the peak is not.
        feed.FrontLeft(0.4f, 200);
        r = feed.FrontLeft(1f, 16);
        Assert.Equal(1f, r.Wheels[0].Peak);
        Assert.InRange(r.Wheels[0].Travel01, 0.5f, 0.75f);
    }

    [Fact]
    public void MillimetresComeFromTheGamesMetresOnceTheWheelMoved()
    {
        var feed = new Feed();
        var still = feed.Push(Dyn.Wheels(0.4f, 0.4f, 0.4f, 0.4f), 500);
        Assert.False(still.HasMillimetres);
        Assert.False(still.Wheels[0].HasMillimetres);
        Assert.InRange(still.Wheels[0].Metres, 0.0051f, 0.0053f);

        feed.Push(Dyn.Wheels(0.3f, 0.3f, 0.3f, 0.3f), 300);
        var known = feed.Push(Dyn.Wheels(0.5f, 0.5f, 0.5f, 0.5f), 500);
        Assert.True(known.HasMillimetres);
        Assert.InRange(known.Wheels[0].RangeMm, 129.9f, 130.1f);
        Assert.InRange(known.Wheels[3].RangeMm, 119.9f, 120.1f);
        Assert.InRange(known.Wheels[0].Millimetres, 64.9f, 65.1f);
        Assert.InRange(known.Wheels[2].Millimetres, 59.9f, 60.1f);

        // A game (or a recording) without the metres: % only.
        var none = new Feed();
        none.Push(Dyn.Wheels(0.3f, 0.3f, 0.3f, 0.3f, metres: false), 300);
        var r = none.Push(Dyn.Wheels(0.7f, 0.7f, 0.7f, 0.7f, metres: false), 300);
        Assert.False(r.HasMillimetres);
        Assert.Equal(0f, r.Wheels[0].Millimetres);

        // Another car learns again.
        var other = feed.Push(Dyn.Wheels(0.5f, 0.5f, 0.5f, 0.5f, car: 78), 100);
        Assert.False(other.HasMillimetres);
    }

    [Fact]
    public void TheTraceKeepsTenSecondsAtAboutThirtyASecond()
    {
        var feed = new Feed();
        var r = feed.FrontLeft(0.5f, 12_000);
        Assert.InRange(r.History.Length, 200, 320);
        Assert.True(r.History[0].Age <= SuspensionTracker.HistorySeconds);
        Assert.True(r.History[0].Age > 9.8f);
        for (var i = 1; i < r.History.Length; i++) Assert.True(r.History[i].Age < r.History[i - 1].Age);
        Assert.InRange(r.History[^1].Travel.FrontLeft, 0.49f, 0.51f);
        Assert.InRange(r.History[^1].Travel.RearRight, 0.39f, 0.41f);
        Assert.False(feed.Tracker.Read(false, feed.Now).Valid);
        Assert.Empty(feed.Tracker.Read(false, feed.Now).History);
    }

    [Fact]
    public void AOnePacketBumpStopHitReachesTheTrace()
    {
        // Most real hits last one packet (the owner's recordings): the smoothing and the ~30 samples a
        // second must not cut them under the red band.
        var feed = new Feed();
        feed.FrontLeft(0.5f, 1000);
        feed.FrontLeft(0.99f, 16);
        var r = feed.FrontLeft(0.5f, 200);
        Assert.Equal(1, r.Wheels[0].BottomOuts);
        Assert.True(r.History.Max(s => s.Travel.FrontLeft) >= 0.95f);
        // The other wheels, and the line away from the hit, stay smoothed.
        Assert.True(r.History.Max(s => s.Travel.FrontRight) < 0.41f);
        Assert.InRange(r.History[^1].Travel.FrontLeft, 0.49f, 0.51f);
        // A wheel in the air for one packet reaches the bottom too.
        feed.FrontLeft(0.01f, 16);
        r = feed.FrontLeft(0.5f, 200);
        Assert.True(r.History.Min(s => s.Travel.FrontLeft) <= 0.05f);
    }

    [Fact]
    public void TheMetresAreReadFromTheDashFormatAndWrittenBack()
    {
        var bytes = new byte[Packet.Length];
        BitConverter.GetBytes(1).CopyTo(bytes, 0);
        BitConverter.GetBytes(0.25f).CopyTo(bytes, 180 + 12);
        BitConverter.GetBytes(-0.031f).CopyTo(bytes, 196);
        BitConverter.GetBytes(0.012f).CopyTo(bytes, 200);
        BitConverter.GetBytes(0.084f).CopyTo(bytes, 204);
        BitConverter.GetBytes(-0.002f).CopyTo(bytes, 208);
        BitConverter.GetBytes(3978).CopyTo(bytes, 212);
        var p = Packet.Parse(bytes, Packet.Length)!;
        Assert.Equal(new WheelSet(-0.031f, 0.012f, 0.084f, -0.002f), p.SuspensionMetres);
        Assert.Equal(0.25f, p.TireCombinedSlip.RearRight);
        Assert.Equal(3978, p.CarOrdinal);
        Assert.Equal(bytes, p.ToBytes());

        // A made-up packet from before: no metres, and it still goes through.
        var old = new Packet { IsRaceOn = true, CarOrdinal = 1 };
        Assert.Equal(default, Packet.Parse(old.ToBytes(), Packet.Length)!.SuspensionMetres);
        var drive = SyntheticDrive.Event(1).Skip(500).First();
        var back = Packet.Parse(drive.ToBytes(), Packet.Length)!;
        Assert.Equal(drive.SuspensionMetres, back.SuspensionMetres);
        Assert.Equal(drive.SuspensionTravel, back.SuspensionTravel);
        Assert.Equal(drive.VelocityX, back.VelocityX);
        Assert.Equal(drive.AccelerationZ, back.AccelerationZ);
    }
}

public class DynamicsOptionsTests
{
    [Fact]
    public void TheOptionsHaveDefaultsAndComeBackClean()
    {
        var fresh = new BoxOptions();
        Assert.Equal(DriftLook.Ruler, fresh.DriftLook);
        Assert.Equal(60, fresh.driftRange);
        Assert.Equal(10, fresh.driftThreshold);
        Assert.Equal(DriftShow.Drifting, fresh.DriftShow);
        Assert.True(fresh.driftPeak);
        Assert.Equal(GForceLook.Classic, fresh.GForceLook);
        Assert.Equal(GForceScale.Auto, fresh.GForceScale);
        Assert.True(fresh.gforceTrail && fresh.gforceEnvelope && fresh.gforcePeaks && fresh.gforceFelt && fresh.gforceColourByG);
        Assert.Equal(2, fresh.gforceTrailSeconds);
        Assert.Equal(40, fresh.gforceSmoothing);
        Assert.Equal(SuspensionLook.Bars, fresh.SuspensionLook);
        Assert.Equal(SuspensionUnit.Percent, fresh.SuspensionUnit);
        Assert.True(fresh.suspensionAlert && fresh.suspensionCount);
        Assert.Equal(5, fresh.suspensionTraceSeconds);

        // A file from before these boxes: their options take the defaults.
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Wheel\",\"compassModel\":\"Ring\"}")!;
        old.Clean();
        Assert.Equal(InputsModel.Wheel, old.Inputs);
        Assert.Equal(CompassModel.Ring, old.Compass);
        Assert.Equal(DriftLook.Ruler, old.DriftLook);
        Assert.Equal(60, old.driftRange);
        Assert.Equal(10, old.driftThreshold);
        Assert.True(old.driftPeak && old.gforceTrail && old.gforceFelt && old.suspensionAlert && old.suspensionCount);
        Assert.Equal(2, old.gforceTrailSeconds);
        Assert.Equal(40, old.gforceSmoothing);
        Assert.Equal(5, old.suspensionTraceSeconds);

        var broken = Json.Read<BoxOptions>(
            "{\"driftLook\":\"Fancy\",\"driftRange\":50,\"driftThreshold\":2,\"driftShow\":\"Never\",\"gforceLook\":\"3\"," +
            "\"gforceScale\":\"G7\",\"gforceTrailSeconds\":9,\"suspensionLook\":\"Graph\",\"suspensionUnit\":\"Inches\"," +
            "\"suspensionTraceSeconds\":1,\"gforceSmoothing\":-5}")!;
        broken.Clean();
        Assert.Equal(nameof(DriftLook.Ruler), broken.driftLook);
        Assert.Equal(60, broken.driftRange);
        Assert.Equal(BoxOptions.MinDriftThreshold, broken.driftThreshold);
        Assert.Equal(nameof(DriftShow.Drifting), broken.driftShow);
        Assert.Equal(nameof(GForceLook.Classic), broken.gforceLook);
        Assert.Equal(nameof(GForceScale.Auto), broken.gforceScale);
        Assert.Equal(BoxOptions.MaxTrailSeconds, broken.gforceTrailSeconds);
        Assert.Equal(nameof(SuspensionLook.Bars), broken.suspensionLook);
        Assert.Equal(nameof(SuspensionUnit.Percent), broken.suspensionUnit);
        Assert.Equal(BoxOptions.MinTraceSeconds, broken.suspensionTraceSeconds);
        Assert.Equal(0, broken.gforceSmoothing);
        broken.driftThreshold = 99;
        broken.suspensionTraceSeconds = 99;
        broken.gforceSmoothing = 99;
        broken.Clean();
        Assert.Equal(BoxOptions.MaxDriftThreshold, broken.driftThreshold);
        Assert.Equal(BoxOptions.MaxTraceSeconds, broken.suspensionTraceSeconds);
        Assert.Equal(BoxOptions.MaxGForceSmoothing, broken.gforceSmoothing);

        var chosen = new BoxOptions
        {
            driftLook = nameof(DriftLook.Minimal),
            driftRange = 90,
            driftThreshold = 18,
            driftShow = nameof(DriftShow.Always),
            driftPeak = false,
            gforceLook = nameof(GForceLook.Minimal),
            gforceScale = nameof(GForceScale.G1_5),
            gforceTrail = false,
            gforceTrailSeconds = 4,
            gforceEnvelope = false,
            gforcePeaks = false,
            gforceFelt = false,
            gforceColourByG = false,
            suspensionLook = nameof(SuspensionLook.Trace),
            suspensionUnit = nameof(SuspensionUnit.Millimetres),
            suspensionAlert = false,
            suspensionCount = false,
            suspensionTraceSeconds = 8,
            gforceSmoothing = 70,
        };
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.Equal(DriftLook.Minimal, back.DriftLook);
        Assert.Equal(90, back.driftRange);
        Assert.Equal(18, back.driftThreshold);
        Assert.Equal(DriftShow.Always, back.DriftShow);
        Assert.Equal(GForceLook.Minimal, back.GForceLook);
        Assert.Equal(GForceScale.G1_5, back.GForceScale);
        Assert.Equal(4, back.gforceTrailSeconds);
        Assert.Equal(SuspensionLook.Trace, back.SuspensionLook);
        Assert.Equal(SuspensionUnit.Millimetres, back.SuspensionUnit);
        Assert.Equal(8, back.suspensionTraceSeconds);
        Assert.Equal(70, back.gforceSmoothing);
        Assert.False(back.driftPeak || back.gforceTrail || back.gforceEnvelope || back.gforcePeaks || back.gforceFelt
                     || back.gforceColourByG || back.suspensionAlert || back.suspensionCount);

        // The session gets the choices its trackers use.
        var session = new TelemetrySession();
        back.ApplyDynamicsTo(session);
        Assert.Equal(18f, session.DriftThreshold);
        Assert.Equal(DriftShow.Always, session.DriftShow);
        Assert.Equal(0.7f, session.GForceSmoothing, 4);
    }

    [Fact]
    public void TheDriftNumberOptionsHaveDefaultsAndComeBackClean()
    {
        var fresh = new BoxOptions();
        Assert.Equal(DriftReadoutPlace.Below, fresh.DriftReadout);
        Assert.Equal(100, fresh.driftReadoutSize);
        Assert.True(fresh.driftArrow);

        // A file from before these options (with the drift box's first ones): under the ruler, 100%, with the arrow.
        var old = Json.Read<BoxOptions>("{\"driftLook\":\"Ruler\",\"driftRange\":45,\"driftPeak\":false,\"gforceSmoothing\":40}")!;
        old.Clean();
        Assert.Equal(DriftReadoutPlace.Below, old.DriftReadout);
        Assert.Equal(nameof(DriftReadoutPlace.Below), old.driftReadout);
        Assert.Equal(100, old.driftReadoutSize);
        Assert.True(old.driftArrow);
        Assert.Equal(45, old.driftRange);
        Assert.False(old.driftPeak);

        // Unknown places and sizes out of range come back to the default and the nearest end.
        var broken = Json.Read<BoxOptions>("{\"driftReadout\":\"Middle\",\"driftReadoutSize\":20}")!;
        broken.Clean();
        Assert.Equal(nameof(DriftReadoutPlace.Below), broken.driftReadout);
        Assert.Equal(BoxOptions.MinDriftReadoutSize, broken.driftReadoutSize);
        broken.driftReadout = "7";
        broken.driftReadoutSize = 500;
        broken.Clean();
        Assert.Equal(nameof(DriftReadoutPlace.Below), broken.driftReadout);
        Assert.Equal(BoxOptions.MaxDriftReadoutSize, broken.driftReadoutSize);

        // Every place, a size and the arrow off go through the file and come back.
        foreach (var place in (DriftReadoutPlace[])Enum.GetValues(typeof(DriftReadoutPlace)))
        {
            var chosen = new BoxOptions { driftReadout = place.ToString(), driftReadoutSize = 160, driftArrow = false };
            var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
            back.Clean();
            Assert.Equal(place, back.DriftReadout);
            Assert.Equal(160, back.driftReadoutSize);
            Assert.False(back.driftArrow);
        }
    }

    [Fact]
    public void TheNewKindsComeLastAndKeepTheirNames()
    {
        // Presets, opacity lists and OBS links keep the names: never rename them. The three come right after
        // the HUD's compass (the controller boxes came after them, PadBoxesTests).
        var names = Enum.GetNames(typeof(BoxKind));
        var compass = Array.IndexOf(names, "Compass");
        Assert.Equal(new[] { "Drift", "GForce", "Suspension" }, names.Skip(compass + 1).Take(3).ToArray());
        Assert.Equal(BoxKind.GForce, new BoxPlacement { Kind = "GForce" }.KindValue);
    }

    /// <summary>Two boxes do not cover each other (touching edges are fine).</summary>
    private static bool Apart(BoxPlacement a, BoxPlacement c)
    {
        const double edge = 1e-9;
        return a.X + a.Width <= c.X + edge || c.X + c.Width <= a.X + edge || a.Y + a.Height <= c.Y + edge || c.Y + c.Height <= a.Y + edge;
    }

    [Fact]
    public void TheNewBoxesSitClearOfTheBoxesShowingWithThem()
    {
        var kinds = new[] { BoxKind.Drift, BoxKind.GForce, BoxKind.Suspension };
        var placed = kinds.Select(Preset.Placement).ToList();
        // What can show while driving: the default preset's boxes and where the radar, the speedometer and
        // the HUD boxes go when turned on. The tunes, notes and upcoming races boxes show in the menus.
        var menus = new BoxKind?[] { BoxKind.Tunes, BoxKind.CarNotes, BoxKind.Races };
        var others = Preset.Default("x").Boxes.Where(b => !menus.Contains(b.KindValue))
                           .Concat(new[] { BoxKind.Radar, BoxKind.Speedometer, BoxKind.Laps, BoxKind.Times, BoxKind.Position, BoxKind.Compass }
                                   .Select(Preset.Placement))
                           .ToList();
        Assert.Equal(11, others.Count);
        for (var i = 0; i < kinds.Length; i++)
        {
            var b = placed[i];
            Assert.Equal(kinds[i], b.KindValue);
            var copy = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height };
            copy.Clamp();
            Assert.Equal((b.X, b.Y, b.Width, b.Height), (copy.X, copy.Y, copy.Width, copy.Height));
            foreach (var o in others.Concat(placed.Where(x => x != b)))
                Assert.True(Apart(b, o), $"{b.Kind} overlaps {o.Kind}");
        }

        // The drift angle wide and thin under the delta bar, as wide as it; the G-force radar square at 16:9.
        var delta = Preset.Default("x").Find(BoxKind.Delta)!;
        var drift = Preset.Placement(BoxKind.Drift);
        Assert.Equal((delta.X, delta.Width), (drift.X, drift.Width));
        Assert.True(drift.Y > delta.Y + delta.Height);
        Assert.True(drift.Width * 16 > drift.Height * 9 * 4);
        // Tall enough for the ruler with the number under it (the default place since 2026-12-11), at least
        // 0.1 of the screen's height (108 px at 1080p), where the first layout, the number on the left, had 0.07.
        Assert.InRange(drift.Height, 0.1, 0.13);
        var g = Preset.Placement(BoxKind.GForce);
        Assert.Equal(g.Width * 1920, g.Height * 1080, 6);
        Assert.True(g.X + g.Width / 2 > 0.5 && g.Y + g.Height / 2 > 0.5);
        // The default preset stays as it was.
        Assert.DoesNotContain(Preset.Default("x").Boxes, b => b.KindValue >= BoxKind.Drift);
    }
}

public class SyntheticDriveDynamicsTests
{
    [Fact]
    public void TheMadeUpLapsHaveSlidesWithCounterSteer()
    {
        var session = new TelemetrySession();
        long now = 0;
        var peaks = new List<float>();
        var drifting = 0;
        var counter = 0;
        DriftReading? last = null;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            var f = session.Snapshot(now);
            var d = f.Drift;
            if (d.Drifting)
            {
                drifting++;
                if (Math.Abs(d.Angle) > 15f && Math.Sign(p.Steer) == -Math.Sign(d.Angle)) counter++;
            }
            if (last != null && last.Drifting && !d.Drifting) peaks.Add(last.Peak);
            last = d;
        }
        // Two slides a lap: 26°, 32° and 38° out of the first corner, 17° later.
        Assert.Equal(6, peaks.Count);
        Assert.All(peaks, pk => Assert.InRange(pk, 15f, 40f));
        Assert.InRange(peaks[0], 24f, 28f);
        Assert.InRange(peaks[2], 30f, 34f);
        Assert.InRange(peaks[4], 36f, 40f);
        Assert.InRange(peaks[1], 16f, 20f);
        Assert.True(counter > drifting / 3, $"{counter} of {drifting}");
    }

    [Fact]
    public void TheEditingSampleMomentIsInADrift()
    {
        // The app's still sample (OverlayManager.SampleFrame) is lap 2 at 310–330 m: in the long slide.
        var session = new TelemetrySession();
        long now = 0;
        Frame? pick = null;
        foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
        {
            now += 16;
            session.Update(p, now);
            if (p.LapNumber == 1 && p.DistanceTraveled % 942f > 310f && p.DistanceTraveled % 942f < 330f)
            {
                pick = session.Snapshot(now);
                break;
            }
        }
        Assert.NotNull(pick);
        Assert.True(pick!.Drift.Drifting);
        Assert.InRange(pick.Drift.Angle, 20f, 34f);
        Assert.True(pick.GForce.Valid);
        Assert.True(pick.GForce.Trail.Length > 50);
        Assert.True(pick.Suspension.HasMillimetres);
        Assert.Equal(1, pick.Suspension.Wheels[1].BottomOuts);
        Assert.Equal(0, pick.Suspension.Wheels[0].BottomOuts);
    }

    [Fact]
    public void TheMadeUpAccelerationAndSuspensionAreBelievable()
    {
        var packets = SyntheticDrive.Event(3).ToList();
        var racing = packets.Where(p => p.CurrentLap > 0f).ToList();
        // Braking slows the car (−Z), the throttle speeds it up (+Z), out of the slides (in a slide part of
        // the turn's pull is along the car); turning right pushes it right (+X), slides too.
        var straight = racing.Where(p => Math.Abs(DriftTracker.AngleOf(p)!.Value) < 3f).ToList();
        var braking = straight.Where(p => p.Brake > 0).ToList();
        var throttle = straight.Where(p => p.Accel > 0).ToList();
        Assert.True(braking.Count(p => p.AccelerationZ < 0f) > braking.Count * 0.95);
        Assert.True(throttle.Count(p => p.AccelerationZ > 0f) > throttle.Count * 0.95);
        Assert.All(racing, p => Assert.True(p.AccelerationX > 0f));
        var most = racing.Max(p => Math.Sqrt(p.AccelerationX * p.AccelerationX + p.AccelerationZ * p.AccelerationZ)) / Dyn.G;
        Assert.InRange(most, 1.0, 2.0);
        // Smooth enough for the pads' jolt rule (over 20 m/s² between packets).
        for (var i = 1; i < packets.Count; i++)
        {
            float dx = packets[i].AccelerationX - packets[i - 1].AccelerationX, dz = packets[i].AccelerationZ - packets[i - 1].AccelerationZ;
            Assert.True(Math.Sqrt(dx * dx + dz * dz) < 20.0, $"jolt at {i}");
        }

        // Every wheel hits its bump stop on each lap, and hangs on the crest.
        foreach (var wheel in Enumerable.Range(0, 4))
        {
            foreach (var lap in Enumerable.Range(0, 3))
            {
                var travel = racing.Where(p => p.LapNumber == lap).Select(p => p.SuspensionTravel[wheel]).ToList();
                Assert.Contains(travel, t => t >= SuspensionTracker.BottomAt);
                Assert.Contains(travel, t => t <= SuspensionTracker.TopAt);
                // The made-up circuit only turns right: the left wheels carry more.
                Assert.InRange(travel.Average(), 0.25, 0.65);
            }
        }
        // The metres the way FH6 sends them: linear in the travel, about 0 at rest.
        Assert.All(packets, p => Assert.Equal(0.13f * (p.SuspensionTravel.FrontLeft - 0.36f), p.SuspensionMetres.FrontLeft, 5));
        Assert.All(packets, p => Assert.True(p.VelocityZ > 0f));
        Assert.All(SyntheticDrive.FreeRoam(1), p => Assert.Equal(18f, p.VelocityZ));
    }

    [Fact]
    public void TheGForceRadarLearnsTheMadeUpCar()
    {
        var session = new TelemetrySession();
        long now = 0;
        foreach (var p in SyntheticDrive.Event(3))
        {
            now += 16;
            session.Update(p, now);
        }
        var g = session.Snapshot(now).GForce;
        Assert.Equal(247, g.Car);
        Assert.InRange(g.Limit, 1.0f, 2.0f);
        Assert.InRange(g.Scale, 1.25f, 2.25f);
        Assert.True(g.Right > 0.8f);
        Assert.Equal(0f, g.Left);
        Assert.True(g.Brake > 0.3f && g.Accel > 0.3f);
        Assert.True(g.DrivingSeconds > 60f);
        Assert.Single(session.GForce.Export().cars);
    }
}

