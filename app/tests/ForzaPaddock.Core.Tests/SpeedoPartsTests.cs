using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Tests;

/// <summary>The pieces the player moves, resizes and hides inside the box (the owner's request of 2026-12-08).</summary>
public class SpeedoPartsTests
{
    [Fact]
    public void ANewDesignHasTheModelsOwnArrangement()
    {
        var d = new SpeedoDesign();
        Assert.Empty(d.places);
        Assert.Equal(d.NaturalAspect, d.Aspect);
        Assert.Null(d.PlaceOf(SpeedoPart.Speed));
        Assert.All(d.Parts, p => Assert.Equal(p != SpeedoPart.Clock && p != SpeedoPart.ShiftLights && p != SpeedoPart.Pedals
                                              && p != SpeedoPart.Rpm && p != SpeedoPart.Power && p != SpeedoPart.Boost
                                              && p != SpeedoPart.DialTop && p != SpeedoPart.DialBottom, d.Shows(p)));
    }

    [Fact]
    public void EachModelHasItsOwnPieces()
    {
        Assert.DoesNotContain(SpeedoPart.SpeedDial, SpeedoDesign.PartsOf(SpeedoLayout.Dial));
        Assert.Contains(SpeedoPart.SpeedDial, SpeedoDesign.PartsOf(SpeedoLayout.Twin));
        Assert.Contains(SpeedoPart.DialTop, SpeedoDesign.PartsOf(SpeedoLayout.Legacy));
        Assert.Contains(SpeedoPart.DialBottom, SpeedoDesign.PartsOf(SpeedoLayout.Legacy));
        Assert.Contains(SpeedoPart.PaddleUp, SpeedoDesign.PartsOf(SpeedoLayout.Panel));
        Assert.DoesNotContain(SpeedoPart.PaddleUp, SpeedoDesign.PartsOf(SpeedoLayout.Legacy));
        foreach (SpeedoLayout layout in Enum.GetValues(typeof(SpeedoLayout)))
        {
            var parts = SpeedoDesign.PartsOf(layout);
            Assert.Equal(parts.Count, parts.Distinct().Count());
            // Those of light have fields that take pieces, and none to drag (2026-12-20).
            if (layout == SpeedoLayout.Light)
            {
                Assert.Empty(parts);
                continue;
            }
            // The values the owner asked to be pieces of their own ("sim", 2026-12-08), in every model.
            foreach (var p in new[] { SpeedoPart.Tach, SpeedoPart.Speed, SpeedoPart.Gear, SpeedoPart.Rpm, SpeedoPart.Power, SpeedoPart.Boost, SpeedoPart.Clock })
                Assert.Contains(p, parts);
            // Legacy's small dials, every model's since 2026-12-15.
            Assert.Contains(SpeedoPart.DialTop, parts);
            Assert.Contains(SpeedoPart.DialBottom, parts);
        }
    }

    [Fact]
    public void AMovedPieceKeepsItsPlaceAndTheBoxItsSize()
    {
        var d = SpeedoStyles.Find("Legacy")!.Copy();
        Assert.Equal(1f, d.Aspect, 4);
        d.Move(SpeedoPart.Gear, 60f, 240f, 1.5f);
        d.Clean();
        var place = d.PlaceOf(SpeedoPart.Gear)!;
        Assert.Equal((60f, 240f, 1.5f), (place.x, place.y, place.size));
        // Lights over the dial would make Legacy's box taller: once a piece is placed, it stays.
        d.showShiftLights = true;
        d.lightShape = nameof(SpeedoLightShape.Straight);
        Assert.True(d.NaturalAspect > 1.1f);
        Assert.Equal(1f, d.Aspect, 4);
        // Saved and read again.
        var back = SpeedoDesign.FromJson(d.ToJson())!;
        Assert.Equal((60f, 240f, 1.5f), (back.PlaceOf(SpeedoPart.Gear)!.x, back.PlaceOf(SpeedoPart.Gear)!.y, back.PlaceOf(SpeedoPart.Gear)!.size));
        Assert.Equal(1f, back.Aspect, 4);
        // A copy has its own places.
        var copy = d.Copy();
        copy.Move(SpeedoPart.Gear, 10f, 10f, 1f);
        Assert.Equal(60f, d.PlaceOf(SpeedoPart.Gear)!.x);
        // Back to the model's own: the box follows what is turned on again.
        d.ResetPlaces();
        Assert.Null(d.PlaceOf(SpeedoPart.Gear));
        Assert.Equal(d.NaturalAspect, d.Aspect);
    }

    [Fact]
    public void PiecesStayInsideTheBoxAndWithinTheirSizes()
    {
        var d = new SpeedoDesign { layout = nameof(SpeedoLayout.Bar) };
        d.Move(SpeedoPart.Speed, -50f, 900f, 9f);
        d.Move(SpeedoPart.Gear, 150f, 20f, 0.01f);
        d.Clean();
        var speed = d.PlaceOf(SpeedoPart.Speed)!;
        Assert.Equal(0f, speed.x);
        Assert.Equal(300f * d.Aspect, speed.y, 3);
        Assert.Equal(SpeedoDesign.MaxPartSize, speed.size);
        Assert.Equal(SpeedoDesign.MinPartSize, d.PlaceOf(SpeedoPart.Gear)!.size);
    }

    [Fact]
    public void AFileWrittenByHandKeepsOnlyWhatMakesSense()
    {
        var text = "{\"layout\":\"twin\",\"placesLayout\":\"Twin\",\"placesAspect\":-3,\"places\":[" +
                   "{\"part\":\"Banana\",\"moved\":true,\"x\":1,\"y\":1}," +
                   "{\"part\":\"paddleup\",\"moved\":true,\"x\":1,\"y\":1}," +
                   "{\"part\":\"gear\",\"moved\":true,\"x\":10,\"y\":10}," +
                   "{\"part\":\"Gear\",\"moved\":true,\"x\":20,\"y\":20}," +
                   "{\"part\":\"Speed\",\"hidden\":true}," +
                   "{\"part\":\"SpeedDial\",\"hidden\":true}," +
                   "{\"part\":\"Rpm\"}]}";
        var d = SpeedoDesign.FromJson(text)!;
        Assert.Equal(SpeedoLayout.Twin, d.Layout);
        // Unknown pieces and pieces of another model go; the last of a repeated piece wins; the speed has its own
        // "show" option, so the tray's mark is dropped; an entry with nothing in it goes.
        Assert.Equal(new[] { "Gear", "SpeedDial" }, d.places.Select(p => p.part));
        Assert.Equal(20f, d.PlaceOf(SpeedoPart.Gear)!.x);
        Assert.True(d.Shows(SpeedoPart.Speed));
        Assert.False(d.Shows(SpeedoPart.SpeedDial));
        Assert.Equal(d.NaturalAspect, d.Aspect, 4);
        Assert.Equal(1f, d.PlaceOf(SpeedoPart.Gear)!.size);
    }

    [Fact]
    public void AnotherModelStartsFromItsOwnArrangement()
    {
        var d = new SpeedoDesign { layout = nameof(SpeedoLayout.Arc) };
        d.Move(SpeedoPart.Gear, 150f, 100f, 1f);
        d.Show(SpeedoPart.Tach, false);
        Assert.Equal(2, d.places.Count);
        d.layout = nameof(SpeedoLayout.Dial);
        d.Clean();
        Assert.Empty(d.places);
        Assert.True(d.Shows(SpeedoPart.Tach));
        Assert.Equal(1f, d.Aspect);
    }

    [Fact]
    public void TheTrayAndTheShowOptionsAlwaysAgree()
    {
        var d = new SpeedoDesign();
        d.Show(SpeedoPart.Rpm, true);
        Assert.True(d.showRpm);
        d.Show(SpeedoPart.Speed, false);
        Assert.False(d.showSpeed);
        // TC, ABS and STAB are one piece: hiding it turns the three options off, showing it the three on;
        // any one light on shows it.
        d.Show(SpeedoPart.Assists, false);
        Assert.False(d.showTc || d.showAbs || d.showStability);
        Assert.False(d.Shows(SpeedoPart.Assists));
        d.showStability = true;
        Assert.True(d.Shows(SpeedoPart.Assists));
        d.showStability = false;
        d.showAbs = true;
        Assert.True(d.Shows(SpeedoPart.Assists));
        d.Show(SpeedoPart.Assists, true);
        Assert.True(d.showTc && d.showAbs && d.showStability);
        // The clock comes back as the PC's clock, and keeps a lap time it already had.
        d.Show(SpeedoPart.Clock, true);
        Assert.Equal(SpeedoClock.Real, d.Clock);
        d.Clock = SpeedoClock.LapTime;
        d.Show(SpeedoPart.Clock, true);
        Assert.Equal(SpeedoClock.LapTime, d.Clock);
        d.Show(SpeedoPart.Clock, false);
        Assert.Equal(SpeedoClock.Off, d.Clock);
        // Pieces without an option: a mark in the places, which also locks the box.
        d.Show(SpeedoPart.Tach, false);
        Assert.False(d.Shows(SpeedoPart.Tach));
        Assert.Single(d.places);
        d.Show(SpeedoPart.Tach, true);
        Assert.True(d.Shows(SpeedoPart.Tach));
        Assert.Empty(d.places);
    }

    [Fact]
    public void LegacysSmallDialsAndThePainelsPaddles()
    {
        var legacy = SpeedoStyles.Find("Legacy")!.Copy();
        Assert.False(legacy.Shows(SpeedoPart.DialTop));
        legacy.Show(SpeedoPart.DialTop, true);
        legacy.Show(SpeedoPart.DialBottom, true);
        Assert.Equal((SpeedoSatellite.Boost, SpeedoSatellite.GForce), (legacy.DialTop, legacy.DialBottom));
        // Legacy's ring of chips: LC and ABS, and TC and STAB when asked for.
        legacy.ringChips = true;
        legacy.Show(SpeedoPart.Assists, false);
        Assert.False(legacy.showTc || legacy.showAbs || legacy.showStability || legacy.ringChips);
        legacy.Show(SpeedoPart.Assists, true);
        Assert.True(legacy.showTc && legacy.showAbs && legacy.showStability);
        // The ring with only the STAB light on still shows; with TC and STAB off it has nothing left to show
        // (the owner, 2026-12-13: turning the STAB light off did not take it off Legacy).
        legacy.ringChips = true;
        legacy.showAbs = false;
        legacy.showTc = false;
        Assert.True(legacy.Shows(SpeedoPart.Assists));
        legacy.showStability = false;
        Assert.False(legacy.Shows(SpeedoPart.Assists));
        legacy.ringChips = false;
        legacy.showTc = true;
        legacy.showAbs = true;
        // The TC light alone, without the ring's extra pieces, has no place on Legacy.
        legacy.showAbs = false;
        Assert.False(legacy.Shows(SpeedoPart.Assists));

        var panel = SpeedoStyles.BuiltIn.First(x => x.Layout == SpeedoLayout.Panel).Copy();
        Assert.True(panel.Shows(SpeedoPart.PaddleUp));
        panel.Show(SpeedoPart.PaddleUp, false);
        Assert.False(panel.Shows(SpeedoPart.PaddleUp));
        Assert.True(panel.Shows(SpeedoPart.PaddleDown));
        // The gear still turns green and blue: the shift arrow's option stays on.
        Assert.True(panel.showShiftArrow);
        panel.showShiftArrow = false;
        panel.Show(SpeedoPart.PaddleUp, true);
        Assert.True(panel.showShiftArrow && panel.Shows(SpeedoPart.PaddleUp));
    }

    [Fact]
    public void LegacyGaugesShowsOnlyTheSmallDials()
    {
        // A built-in style for a second speedometer (2026-12-13): Legacy's two small dials, nothing else.
        var d = SpeedoStyles.Find("Legacy Mostradores")!;
        Assert.True(d.BuiltIn);
        Assert.Equal(SpeedoLayout.Legacy, d.Layout);
        foreach (var part in d.Parts)
            Assert.Equal(part == SpeedoPart.DialTop || part == SpeedoPart.DialBottom, d.Shows(part));
        Assert.Equal((SpeedoSatellite.Boost, SpeedoSatellite.GForce), (d.DialTop, d.DialBottom));
        Assert.Equal(0.5f, d.Aspect);
        // Side by side inside its box, the left one first, each bigger than the model's own but within the limits.
        var top = d.PlaceOf(SpeedoPart.DialTop)!;
        var bottom = d.PlaceOf(SpeedoPart.DialBottom)!;
        Assert.True(top.x < bottom.x);
        Assert.Equal(top.y, bottom.y);
        foreach (var p in new[] { top, bottom })
        {
            Assert.InRange(p.x, 0f, SpeedoDesign.Units);
            Assert.InRange(p.y, 0f, SpeedoDesign.Units * d.Aspect);
            Assert.InRange(p.size, 1.5f, SpeedoDesign.MaxPartSize);
        }
        // A copy (the first change on the bench) keeps all of it.
        var copy = d.Copy();
        Assert.False(copy.BuiltIn);
        Assert.Equal(d.places.Count, copy.places.Count);
        Assert.False(copy.Shows(SpeedoPart.Tach));
        Assert.Equal(0.5f, copy.Aspect);
        Assert.Equal(d.ToJson(), SpeedoDesign.FromJson(copy.ToJson())!.ToJson());
    }

    [Fact]
    public void PuttingAPieceBackKeepsTheOthers()
    {
        var d = new SpeedoDesign();
        d.Move(SpeedoPart.Gear, 100f, 100f, 1f);
        d.Move(SpeedoPart.Speed, 150f, 200f, 1.2f);
        d.Unmove(SpeedoPart.Gear);
        Assert.Null(d.PlaceOf(SpeedoPart.Gear));
        Assert.NotNull(d.PlaceOf(SpeedoPart.Speed));
        d.Unmove(SpeedoPart.Speed);
        Assert.Empty(d.places);
        Assert.Equal(0f, d.placesAspect);
    }

    [Fact]
    public void TheSmallDialsMakeRoomBesideEveryModel()
    {
        foreach (SpeedoLayout layout in Enum.GetValues(typeof(SpeedoLayout)))
        {
            // Those of light take no small dials: theirs go in a field.
            if (layout == SpeedoLayout.Legacy || layout == SpeedoLayout.Light) continue;
            var d = new SpeedoDesign { layout = layout.ToString() };
            // Without small dials, the model fills its box as it always has.
            Assert.Equal(d.ModelAspect, d.NaturalAspect);
            Assert.Equal((1f, 0f, 0f), d.ModelFrame(SpeedoDesign.Units * d.Aspect));
            foreach (var (top, bottom) in new[] { (SpeedoSatellite.Boost, SpeedoSatellite.None), (SpeedoSatellite.None, SpeedoSatellite.Power), (SpeedoSatellite.Boost, SpeedoSatellite.GForce) })
            {
                d.DialTop = top;
                d.DialBottom = bottom;
                var height = SpeedoDesign.Units * d.Aspect;
                var (s, x, y) = d.ModelFrame(height);
                // Smaller beside them; the Column keeps its width (they sit over it).
                Assert.True(s > 0.4f && (s < 1f || layout == SpeedoLayout.Column && s == 1f), $"{layout}: scale {s}");
                // The model inside the box.
                Assert.True(x >= -0.01f && y >= -0.01f, $"{layout}: model at {x}, {y}");
                Assert.True(x + SpeedoDesign.Units * s <= SpeedoDesign.Units + 0.01f, $"{layout}: model's right {x + SpeedoDesign.Units * s}");
                Assert.True(y + SpeedoDesign.Units * d.ModelAspect * s <= height + 0.01f, $"{layout}: model's bottom");
                // Each dial inside the box and clear of the model's own box (the round ones hug the round dial instead).
                var room = d.Satellites;
                var dials = new List<(float x, float y)>();
                if (top != SpeedoSatellite.None) dials.Add((room.TopX, room.TopY));
                if (bottom != SpeedoSatellite.None) dials.Add((room.BottomX, room.BottomY));
                foreach (var (cx, cy) in dials)
                {
                    var reach = room.Radius * 1.06f;
                    Assert.True(x + (cx - reach) * s >= -0.01f && x + (cx + reach) * s <= SpeedoDesign.Units + 0.01f, $"{layout}: dial across {cx}");
                    Assert.True(y + (cy - reach) * s >= -0.01f && y + (cy + reach) * s <= height + 0.01f, $"{layout}: dial down {cy}");
                    if (layout != SpeedoLayout.Dial && layout != SpeedoLayout.Arc)
                        Assert.True(cx + room.Radius <= 0f || cy + room.Radius <= 0f, $"{layout}: dial over the model at {cx}, {cy}");
                }
                if (dials.Count == 2)
                {
                    var apart = Math.Sqrt(Math.Pow(dials[0].x - dials[1].x, 2) + Math.Pow(dials[0].y - dials[1].y, 2));
                    Assert.True(apart >= 2f * room.Radius, $"{layout}: dials {apart} apart");
                }
            }
        }
    }

    [Fact]
    public void PlacedPiecesGoWithTheModelWhenTheDialsMakeRoom()
    {
        var d = new SpeedoDesign { layout = nameof(SpeedoLayout.Digital) };
        d.Move(SpeedoPart.Gear, 150f, 70f, 1.2f);
        d.Clean();
        Assert.Equal(0.5f, d.Aspect, 4);
        d.SetDial(SpeedoPart.DialTop, SpeedoSatellite.Boost);
        // The box keeps its size; the model is drawn smaller in it, and the moved gear goes with it.
        Assert.Equal(0.5f, d.Aspect, 4);
        var (s, x, y) = d.ModelFrame(SpeedoDesign.Units * d.Aspect);
        var gear = d.PlaceOf(SpeedoPart.Gear)!;
        Assert.Equal(x + 150f * s, gear.x, 3);
        Assert.Equal(y + 70f * s, gear.y, 3);
        Assert.Equal(1.2f, gear.size, 4);
        // A second dial, then none: back where it was.
        d.SetDial(SpeedoPart.DialBottom, SpeedoSatellite.GForce);
        d.Show(SpeedoPart.DialTop, false);
        d.SetDial(SpeedoPart.DialBottom, SpeedoSatellite.None);
        Assert.False(d.HasSatellites);
        Assert.Equal(150f, d.PlaceOf(SpeedoPart.Gear)!.x, 3);
        Assert.Equal(70f, d.PlaceOf(SpeedoPart.Gear)!.y, 3);
        // Legacy makes its own room, as before: its places stay.
        var legacy = SpeedoStyles.Find("Legacy")!.Copy();
        legacy.Move(SpeedoPart.Gear, 60f, 240f, 1f);
        legacy.SetDial(SpeedoPart.DialTop, SpeedoSatellite.Power);
        Assert.Equal((60f, 240f), (legacy.PlaceOf(SpeedoPart.Gear)!.x, legacy.PlaceOf(SpeedoPart.Gear)!.y));
    }
}
