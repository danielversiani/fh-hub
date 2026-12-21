using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Tests;

/// <summary>The photo Xbox looks (2026-12-15): the places measured on the two Elite Series 2 pictures and how the triggers fill.</summary>
public class XboxPhotoTests
{
    public static TheoryData<string> Photos => new() { "xbox-black", "xbox-white" };

    [Theory]
    [MemberData(nameof(Photos))]
    public void EveryButtonSitsInsideItsPicture(string name)
    {
        var l = XboxPhoto.Named(name)!;
        foreach (var c in new[] { l.LeftCap, l.RightCap, l.A, l.B, l.X, l.Y, l.View, l.Menu, l.Guide, l.Dpad })
        {
            Assert.True(c.Radius > 0f);
            Assert.InRange(c.X - c.Radius, 0f, l.Width);
            Assert.InRange(c.X + c.Radius, 0f, l.Width);
            Assert.InRange(c.Y - c.Radius, 0f, l.Height);
            Assert.InRange(c.Y + c.Radius, 0f, l.Height);
        }
        Assert.InRange(l.Share.X - l.Share.Width / 2f, 0f, l.Width);
        Assert.InRange(l.Share.Y + l.Share.Height / 2f, 0f, l.Height);
        Assert.InRange(l.DpadArm, l.Dpad.Radius * 0.2f, l.Dpad.Radius * 0.5f);
    }

    [Theory]
    [MemberData(nameof(Photos))]
    public void TheFaceButtonsAreInTheirUsualDiamond(string name)
    {
        var l = XboxPhoto.Named(name)!;
        // Y on top, A at the bottom, X left, B right; all four the same size.
        Assert.True(l.Y.Y < l.X.Y && l.Y.Y < l.B.Y);
        Assert.True(l.A.Y > l.X.Y && l.A.Y > l.B.Y);
        Assert.True(l.X.X < l.Y.X && l.X.X < l.A.X);
        Assert.True(l.B.X > l.Y.X && l.B.X > l.A.X);
        Assert.Equal(l.A.Radius, l.B.Radius);
        Assert.Equal(l.A.Radius, l.X.Radius);
        Assert.Equal(l.A.Radius, l.Y.Radius);
        // Left stick high on the left, right stick low on the right (the Xbox layout), the d-pad low on the left.
        Assert.True(l.LeftCap.X < l.Axis && l.RightCap.X > l.Axis);
        Assert.True(l.LeftCap.Y < l.RightCap.Y);
        Assert.True(l.Dpad.X < l.Axis && l.Dpad.Y > l.LeftCap.Y);
        // The Xbox button, View, Menu and the middle button about the controller's middle.
        Assert.InRange(l.Guide.X, l.Axis - 3f, l.Axis + 3f);
        Assert.InRange(l.Share.X, l.Axis - 3f, l.Axis + 3f);
        Assert.InRange((l.View.X + l.Menu.X) / 2f, l.Axis - 3f, l.Axis + 3f);
    }

    [Fact]
    public void TheWhitePictureIsTheBlackOneAtHalfItsSize()
    {
        var b = XboxPhoto.Black;
        var w = XboxPhoto.White;
        Assert.Equal((1600, 1124), (b.Width, b.Height));
        Assert.Equal((817, 575), (w.Width, w.Height));
        // Measured on each picture, the parts agree with the scale to 3 px of the white one (the caps by their
        // places only: the white controller's sticks are other ones, a little bigger).
        void Near(PhotoCircle black, PhotoCircle white, bool size = true)
        {
            Assert.InRange(white.X - (black.X * XboxPhoto.WhiteScale - 0.8f), -3f, 3f);
            Assert.InRange(white.Y - (black.Y * XboxPhoto.WhiteScale + 1.3f), -3f, 3f);
            if (size) Assert.InRange(white.Radius - black.Radius * XboxPhoto.WhiteScale, -3f, 3f);
        }
        Near(b.LeftCap, w.LeftCap, size: false);
        Near(b.RightCap, w.RightCap, size: false);
        Near(b.Guide, w.Guide);
        Near(b.Dpad, w.Dpad);
        Near(b.A, w.A);
        Near(b.Y, w.Y);
        // The shoulders (not in the photos) are the black ones scaled.
        Assert.Equal(b.LeftArc.Radius * XboxPhoto.WhiteScale, w.LeftArc.Radius, 3);
        Assert.Equal(b.LeftTrigger.Count, w.LeftTrigger.Count);
        Assert.Equal(b.LeftTrigger[5].X * XboxPhoto.WhiteScale - 0.8f, w.LeftTrigger[5].X, 3);
        Assert.False(b.Light);
        Assert.True(w.Light);
    }

    [Theory]
    [MemberData(nameof(Photos))]
    public void TheRightShoulderIsTheLeftOneMirrored(string name)
    {
        var l = XboxPhoto.Named(name)!;
        for (var i = 0; i < l.LeftBumper.Count; i++)
        {
            Assert.Equal(2f * l.Axis - l.LeftBumper[i].X, l.RightBumper[i].X, 3);
            Assert.Equal(l.LeftBumper[i].Y, l.RightBumper[i].Y, 3);
        }
        for (var i = 0; i < l.LeftTrigger.Count; i++)
            Assert.Equal(2f * l.Axis - l.LeftTrigger[i].X, l.RightTrigger[i].X, 3);
        Assert.Equal(2f * l.Axis - l.LeftArc.CentreX, l.RightArc.CentreX, 3);
        Assert.Equal(l.LeftArc.CentreY, l.RightArc.CentreY, 3);
        // RT's arc runs the other way: from its lower outer end (the right) over the top.
        Assert.Equal(180f - l.LeftArc.Start, l.RightArc.Start, 3);
        Assert.Equal(-l.LeftArc.Sweep, l.RightArc.Sweep, 3);
    }

    [Theory]
    [MemberData(nameof(Photos))]
    public void EachTriggerStandsOnItsShoulderInsideItsArc(string name)
    {
        var l = XboxPhoto.Named(name)!;
        var arc = l.LeftArc;
        var inner = arc.Radius - arc.Thickness / 2f;
        var top = float.MaxValue;
        foreach (var (x, y) in l.LeftTrigger)
        {
            top = Math.Min(top, y);
            // Every point (and so the trigger, a bezier staying inside its points' hull) clear of the arc's inside.
            var d = (float)Math.Sqrt((x - arc.CentreX) * (x - arc.CentreX) + (y - arc.CentreY) * (y - arc.CentreY));
            if (y <= arc.CentreY) Assert.True(d < inner - 5f, $"({x}, {y}) is {d} from the arc's middle");
        }
        // The trigger's top is above the picture (it shows).
        Assert.True(top < 0f);
        // A fin, as the owner's references (2026-12-16): 188 px wide at its bottom on the black photo (over the gap),
        // standing taller above the picture than that, its inner edge upright (the rejected wide, low tab fails all three).
        var k = l.Width / (float)XboxPhoto.Black.Width;
        var xs = l.LeftTrigger.Select(p => p.X).ToList();
        var width = xs.Max() - xs.Min();
        Assert.InRange(width, 187f * k, 189f * k);
        Assert.True(-top > width, $"the trigger stands {-top} above the picture, {width} wide");
        var innerEdge = l.LeftTrigger.Skip(9).Take(4).Select(p => p.X).ToList();
        Assert.True(innerEdge.Max() - innerEdge.Min() <= 2.5f * k, "its inner edge upright");
        Assert.Contains(l.LeftTrigger, p => p.Y > 0f);
        // The arc reaches higher than the trigger, and its ends hang below its middle (10° under level).
        Assert.True(l.Top < top);
        Assert.Equal(arc.CentreY - arc.Radius - arc.Thickness / 2f, l.Top, 3);
        Assert.InRange(arc.Start, 90f, 180f);
        // Even about the upright through its middle: it ends as far under level on the other side.
        Assert.Equal(540f - 2f * arc.Start, arc.Sweep, 3);
        // Both arcs left and right of the Xbox button: the ghost's tag fits between them.
        Assert.True(arc.CentreX + arc.Radius + arc.Thickness / 2f < l.Guide.X - l.Guide.Radius);
    }

    [Theory]
    [MemberData(nameof(Photos))]
    public void EachTriggerKeepsGamepadViewersGapOverItsShoulder(string name)
    {
        // The owner, 2026-12-16: "Coloca uma pequena distância entre os gatilhos e o resto do corpo do controle.
        // EXATAMENTE IGUAL a referência que eu mandei do gamepadviewer". Its 750 px Xbox: 25.4 px at the outer corner,
        // narrowest at 70% (16.4), 19.8 at the inner corner.
        Assert.Equal(25.4f / 750f, XboxPhoto.TriggerGapOuter, 6);
        Assert.Equal(16.4f / 750f, XboxPhoto.TriggerGapNarrowest, 6);
        Assert.Equal(19.8f / 750f, XboxPhoto.TriggerGapInner, 6);
        Assert.Equal(XboxPhoto.TriggerGapOuter, XboxPhoto.TriggerGap(0f), 6);
        Assert.Equal(20.5f / 750f, XboxPhoto.TriggerGap(0.25f), 6);
        Assert.Equal(17.4f / 750f, XboxPhoto.TriggerGap(0.5f), 6);
        Assert.Equal(XboxPhoto.TriggerGapNarrowest, XboxPhoto.TriggerGap(0.7f), 6);
        Assert.Equal(XboxPhoto.TriggerGapInner, XboxPhoto.TriggerGap(1f), 6);
        for (var i = 0; i <= 100; i++) Assert.True(XboxPhoto.TriggerGap(i / 100f) >= XboxPhoto.TriggerGapNarrowest - 1e-6f);
        var l = XboxPhoto.Named(name)!;
        var t = l.LeftTrigger;
        var edge = l.LeftShoulderEdge;
        // The bottom is the last curve, from the inner edge's foot back to the start: above the shoulder all along,
        // as far from it as gamepadviewer.com's gap is there (within 7%: one curve fits the measured edge).
        Assert.Equal(t[0], t[15]);
        float inner = t[12].X, outer = t[15].X;
        for (var i = 0; i <= 40; i++)
        {
            var (x, y) = Bezier(t[12], t[13], t[14], t[15], i / 40f);
            var want = XboxPhoto.TriggerGap((x - outer) / (inner - outer)) * l.ControllerWidth;
            Assert.True(y < EdgeY(edge, x), $"({x}, {y}) is under the shoulder");
            Assert.InRange(Distance(edge, x, y), want * 0.93f, want * 1.07f);
        }
        // Its outer edge and its inner edge (the curves down to the bottom's corners) no nearer the shoulder than the
        // narrowest gap either.
        foreach (var from in new[] { 0, 3, 9 })
            for (var i = 0; i <= 40; i++)
            {
                var (x, y) = Bezier(t[from], t[from + 1], t[from + 2], t[from + 3], i / 40f);
                if (x < edge[0].X || x > edge[edge.Count - 1].X) continue;
                Assert.True(Distance(edge, x, y) >= XboxPhoto.TriggerGapNarrowest * l.ControllerWidth * 0.93f, $"({x}, {y}) too near the shoulder");
            }
    }

    private static (float X, float Y) Bezier((float X, float Y) a, (float X, float Y) b, (float X, float Y) c, (float X, float Y) d, float u)
    {
        float p = (1 - u) * (1 - u) * (1 - u), q = 3 * u * (1 - u) * (1 - u), r = 3 * u * u * (1 - u), s = u * u * u;
        return (p * a.X + q * b.X + r * c.X + s * d.X, p * a.Y + q * b.Y + r * c.Y + s * d.Y);
    }

    private static float EdgeY(IReadOnlyList<(float X, float Y)> edge, float x)
    {
        for (var i = 1; i < edge.Count; i++)
            if (x <= edge[i].X) return edge[i - 1].Y + (edge[i].Y - edge[i - 1].Y) * (x - edge[i - 1].X) / (edge[i].X - edge[i - 1].X);
        return edge[edge.Count - 1].Y;
    }

    private static float Distance(IReadOnlyList<(float X, float Y)> edge, float x, float y)
    {
        var best = float.MaxValue;
        for (var i = 1; i < edge.Count; i++)
        {
            float ax = edge[i - 1].X, ay = edge[i - 1].Y, dx = edge[i].X - ax, dy = edge[i].Y - ay;
            var u = Math.Max(0f, Math.Min(1f, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
            best = Math.Min(best, (float)Math.Sqrt((x - ax - u * dx) * (x - ax - u * dx) + (y - ay - u * dy) * (y - ay - u * dy)));
        }
        return best;
    }

    [Fact]
    public void TheTriggersFillFromTheBottomAsFarAsTheyArePressed()
    {
        Assert.Equal(0f, XboxPhoto.Fill(0f));
        Assert.Equal(0.25f, XboxPhoto.Fill(0.25f));
        Assert.Equal(1f, XboxPhoto.Fill(1f));
        Assert.Equal(1f, XboxPhoto.Fill(1.4f));
        Assert.Equal(0f, XboxPhoto.Fill(-0.2f));
        Assert.Equal(0f, XboxPhoto.Fill(float.NaN));
        // A trigger seen from y 10 to y 50: nothing at rest, its bottom quarter at 25%, all of it at 100%.
        Assert.Equal(50f, XboxPhoto.Level(10f, 50f, 0f));
        Assert.Equal(40f, XboxPhoto.Level(10f, 50f, 0.25f));
        Assert.Equal(30f, XboxPhoto.Level(10f, 50f, 0.5f));
        Assert.Equal(10f, XboxPhoto.Level(10f, 50f, 1f));
        Assert.Equal(10f, XboxPhoto.Level(10f, 50f, 2f));
        Assert.Equal(50f, XboxPhoto.Level(10f, 50f, float.NaN));
        // The fill and the bumper's light as strong as the photo DualSense's.
        Assert.Equal(PadPhoto.TriggerLit, XboxPhoto.TriggerLit);
        Assert.Equal(PadPhoto.BumperLit, XboxPhoto.BumperLit);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.1f)]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.77f)]
    [InlineData(1f)]
    public void OneLevelRisesAcrossTheWholeTrigger(float pressure)
    {
        // A trigger seen from y 10 down to y 49 (its outer column); its inner column, over the higher part of the
        // sloping shoulder, ends at 34. The owner's references (2026-12-16) fill a trigger with one level rising from
        // its lowest row to its top.
        const int top = 10, lowest = 49;
        var level = XboxPhoto.Level(top, lowest + 1, pressure);
        foreach (var bottom in new[] { lowest, 34 })
        {
            float filled = 0f, line = 0f;
            for (var y = top - 2; y <= bottom; y++)
            {
                var (fill, lit) = XboxPhoto.Row(level, bottom, 2f, y);
                Assert.InRange(fill, 0f, 1f);
                Assert.InRange(lit, 0f, fill);
                // Nothing above the trigger's top nor above the level.
                if (y < top || y + 1 <= level) Assert.Equal(0f, fill);
                filled += fill;
                line += lit;
            }
            // Every column filled from the same level down to its own bottom (none while the level is under it).
            var expected = Math.Max(0f, bottom + 1 - level);
            Assert.Equal(expected, filled, 3);
            Assert.Equal(Math.Min(2f, expected), line, 3);
            // The rows under the column's lowest clear row (the trigger's faint edge) fill as the bottom row does.
            Assert.Equal(XboxPhoto.Row(level, bottom, 2f, bottom).Fill, XboxPhoto.Row(level, bottom, 2f, bottom + 2).Fill);
        }
        // The whole trigger shows as much as it is pressed.
        Assert.Equal(pressure * (lowest + 1 - top), lowest + 1 - level, 3);
    }

    [Fact]
    public void ALightBumperColourIsDarkenedOnTheWhitePhoto()
    {
        // White, the default, turns a mid grey (140); a dark or a saturated colour is kept.
        Assert.Equal(0.55f, XboxPhoto.LightBumperShade(255, 255, 255), 3);
        Assert.Equal(140, (int)(255 * XboxPhoto.LightBumperShade(255, 255, 255) + 0.5f));
        Assert.Equal(1f, XboxPhoto.LightBumperShade(0, 0, 0));
        Assert.Equal(1f, XboxPhoto.LightBumperShade(0xff, 0x3c, 0x8c));
        Assert.Equal(1f, XboxPhoto.LightBumperShade(30, 60, 200));
        // Lime is light: darkened, by less than white.
        var lime = XboxPhoto.LightBumperShade(0xb8, 0xe6, 0x00);
        Assert.InRange(lime, 0.55f, 0.99f);
    }

    [Fact]
    public void TheFillsTopMovesSmoothly()
    {
        // A quarter of a 14-row column: three rows and a half, the half row partly line.
        var level = XboxPhoto.Level(0f, 14f, 0.25f);
        Assert.Equal(10.5f, level, 3);
        Assert.Equal((0f, 0f), XboxPhoto.Row(level, 13, 1f, 9));
        Assert.Equal((0.5f, 0.5f), XboxPhoto.Row(level, 13, 1f, 10));
        Assert.Equal((1f, 0.5f), XboxPhoto.Row(level, 13, 1f, 11));
        Assert.Equal((1f, 0f), XboxPhoto.Row(level, 13, 1f, 12));
        // Not pressed: nothing, under the bottom row too.
        var rest = XboxPhoto.Level(0f, 14f, 0f);
        Assert.Equal((0f, 0f), XboxPhoto.Row(rest, 13, 1f, 13));
        Assert.Equal((0f, 0f), XboxPhoto.Row(rest, 13, 1f, 15));
    }

    [Fact]
    public void TheCapsMoveLikeGamepadViewersXbox()
    {
        // gamepadviewer.com (read 2026-12-16): 22 px on its 83 px cap, the same on both axes, turned 22° at full push.
        Assert.Equal(22f / 83f, XboxPhoto.StickTravel, 5);
        var right = XboxPhoto.Stick(1f, 0f);
        Assert.Equal(XboxPhoto.StickTravel, right.X, 5);
        Assert.Equal(0f, right.Y, 5);
        Assert.Equal((float)Math.Cos(22.0 * Math.PI / 180.0), right.ScaleX, 5);
        Assert.Equal(1f, right.ScaleY, 5);
        Assert.Equal(0f, right.Shear, 5);
        // Up on the stick is up on the screen (+Y down there), as far as sideways.
        var up = XboxPhoto.Stick(0f, 1f);
        Assert.Equal(0f, up.X, 5);
        Assert.Equal(-XboxPhoto.StickTravel, up.Y, 5);
        Assert.Equal(1f, up.ScaleX, 5);
        Assert.Equal((float)Math.Cos(22.0 * Math.PI / 180.0), up.ScaleY, 5);
        // Diagonally, rotateX(15.4°) rotateY(15.4°) seen flat: x' = 0.9641 u, y' = 0.9641 v + 0.0705 u (checked against
        // the browser's DOMMatrix, 2026-12-16).
        var diagonal = XboxPhoto.Stick(0.7f, 0.7f);
        Assert.Equal(0.9641f, diagonal.ScaleX, 4);
        Assert.Equal(0.9641f, diagonal.ScaleY, 4);
        Assert.Equal(0.0705f, diagonal.Shear, 4);
        // Inside the round dead zone (0.25) the cap stays put and its halo off; from its edge on, it moves.
        Assert.Equal(XboxStickPose.Still, XboxPhoto.Stick(0.2f, 0.1f));
        Assert.Equal(0f, XboxPhoto.Halo(0.2f, 0.1f));
        Assert.NotEqual(XboxStickPose.Still, XboxPhoto.Stick(0.25f, 0f));
        Assert.Equal(XboxStickPose.Still, XboxPhoto.Stick(float.NaN, float.NaN));
        // Past the dead zone, the halo is the photo DualSense's.
        Assert.Equal(PadPhoto.Halo(1f, 0f), XboxPhoto.Halo(1f, 0f));
        Assert.True(XboxPhoto.Halo(1f, 1f) > XboxPhoto.Halo(0.3f, 0f));
        // A click lights the cap as strongly as the lit buttons.
        Assert.Equal(PadPhoto.ButtonFill, XboxPhoto.StickClickLit);
    }

    [Fact]
    public void LayoutsAreFoundByTheirPicturesNames()
    {
        Assert.Same(XboxPhoto.Black, XboxPhoto.Named("xbox-black"));
        Assert.Same(XboxPhoto.White, XboxPhoto.Named("xbox-white"));
        Assert.Null(XboxPhoto.Named("body"));
    }
}
