using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Tests;

/// <summary>The kept pictures of the Painel's still parts, one shelf per speedometer (2026-12-13).</summary>
public class KeptLayersTests
{
    private sealed class Layer : IDisposable
    {
        public Layer(string key) => Key = key;
        public string Key { get; }
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void KeepsTheMostRecentAndDisposesOnlyTheOldest()
    {
        var shelf = new KeptLayers<Layer>(2);
        var made = new List<Layer>();
        Layer Make(string key)
        {
            var layer = new Layer(key);
            made.Add(layer);
            return layer;
        }
        var a = shelf.Get("a", () => Make("a"));
        var b = shelf.Get("b", () => Make("b"));
        Assert.Equal(2, shelf.Count);
        Assert.Equal(2, shelf.Made);
        // Got again: the same picture, not made again, and now the most recent.
        Assert.Same(a, shelf.Get("a", () => Make("a again")));
        Assert.Equal(2, shelf.Made);
        // A third: only the one used longest ago goes.
        var c = shelf.Get("c", () => Make("c"));
        Assert.True(b.Disposed);
        Assert.False(a.Disposed);
        Assert.False(c.Disposed);
        Assert.Equal(2, shelf.Count);
        Assert.Equal(3, shelf.Made);
        // The dropped one is made again when asked for.
        var b2 = shelf.Get("b", () => Make("b2"));
        Assert.NotSame(b, b2);
        Assert.True(a.Disposed);
        Assert.False(c.Disposed);
        shelf.Clear();
        Assert.Equal(0, shelf.Count);
        Assert.True(made.All(l => l.Disposed));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeptLayers<Layer>(0));
    }

    [Fact]
    public void TwoBoxesDrawingInTurnNeverRebuildEachOthersLayers()
    {
        // Two Painel speedometers at two sizes, each drawn on the screen and for OBS at every frame, each on its shelf.
        var first = new KeptLayers<Layer>(2);
        var second = new KeptLayers<Layer>(2);
        for (var round = 0; round < 200; round++)
        {
            first.Get("panel|1720x355|screen", () => new Layer("1"));
            second.Get("panel|860x178|screen", () => new Layer("2"));
            first.Get("panel|960x198|obs", () => new Layer("1 obs"));
            second.Get("panel|480x99|obs", () => new Layer("2 obs"));
        }
        Assert.Equal(2, first.Made);
        Assert.Equal(2, second.Made);

        // Why one shelf each: on one shared shelf with room for three, four pictures in turn are all made at every frame.
        var shared = new KeptLayers<Layer>(3);
        for (var round = 0; round < 50; round++)
            foreach (var key in new[] { "1 screen", "2 screen", "1 obs", "2 obs" })
                shared.Get(key, () => new Layer(key));
        Assert.Equal(200, shared.Made);
    }
}
