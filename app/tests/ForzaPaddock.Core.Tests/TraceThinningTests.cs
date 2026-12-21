using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The pedals' trace with only what its graph can show (2026-12-19).</summary>
public sealed class TraceThinningTests
{
    private static InputSample[] Trace(int count, Func<int, float> throttle, Func<int, float>? ghost = null, uint from = 0) =>
        Enumerable.Range(0, count).Select(i => new InputSample
        {
            T = from + (uint)i * 16, Throttle = throttle(i + (int)(from / 16)), Steer = 0.01f * (i % 2), GhostThrottle = ghost?.Invoke(i) ?? float.NaN, GhostBrake = ghost == null ? float.NaN : 0f,
        }).ToArray();

    [Fact]
    public void AFlatStretchKeepsItsEnds()
    {
        var thin = TraceThinning.Thin(Trace(100, i => i < 40 ? 0f : 1f), 30f, 0.01f, steering: false);
        // The start, both sides of the press and the end: the line is the same.
        Assert.Equal(new uint[] { 0, 39 * 16, 40 * 16, 99 * 16 }, thin.Select(s => s.T));
    }

    [Fact]
    public void TheLineStaysWithinTheStep()
    {
        var trace = Trace(500, i => 0.5f + 0.5f * (float)Math.Sin(i * 0.07));
        var thin = TraceThinning.Thin(trace, 40f, 0.02f, steering: false);
        Assert.InRange(thin.Length, 150, 260);
        var at = 0;
        foreach (var s in trace)
        {
            while (at + 1 < thin.Length - 1 && thin[at + 1].T <= s.T) at++;
            var (a, b) = (thin[at], thin[at + 1]);
            var share = (s.T - a.T) / (float)(b.T - a.T);
            Assert.InRange(a.Throttle + (b.Throttle - a.Throttle) * share - s.Throttle, -0.02f, 0.02f);
        }
    }

    [Fact]
    public void TheSameSamplesStayAsTheGraphMoves()
    {
        float Pedal(int i) => 0.5f + 0.5f * (float)Math.Sin(i * 0.21);
        var first = TraceThinning.Thin(Trace(300, Pedal), 40f, 0.05f, steering: false);
        var later = TraceThinning.Thin(Trace(300, Pedal, from: 1600), 40f, 0.05f, steering: false);
        // Between the two windows' ends (a few samples in, past the first slot).
        Assert.Equal(first.Where(s => s.T > 1700 && s.T < 4700).Select(s => s.T), later.Where(s => s.T > 1700 && s.T < 4700).Select(s => s.T));
    }

    [Fact]
    public void AGhostThatComesKeepsItsEdgeAndTheSteeringCountsOnlyWhenDrawn()
    {
        var trace = Trace(100, _ => 1f, i => i < 50 ? float.NaN : 1f);
        Assert.Equal(new uint[] { 0, 49 * 16, 50 * 16, 99 * 16 }, TraceThinning.Thin(trace, 30f, 0.01f, steering: false).Select(s => s.T));
        Assert.True(TraceThinning.Thin(trace, 16f, 0.001f, steering: true).Length > 90);
        var two = trace.Take(2).ToArray();
        Assert.Same(two, TraceThinning.Thin(two, 30f, 0.01f, steering: false));
    }
}
