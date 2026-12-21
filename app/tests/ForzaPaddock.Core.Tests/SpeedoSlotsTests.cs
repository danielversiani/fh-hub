using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>More than one speedometer (the owner's request of 2026-12-13), each with its own design and place.</summary>
public class SpeedoSlotsTests
{
    [Fact]
    public void TheSpeedometerKindsAreTheSlotsInOrder()
    {
        Assert.Equal(3, SpeedoSlots.Count);
        Assert.Equal(new[] { BoxKind.Speedometer, BoxKind.Speedometer2, BoxKind.Speedometer3 }, SpeedoSlots.Kinds);
        for (var slot = 0; slot < SpeedoSlots.Count; slot++)
        {
            Assert.Equal(slot, SpeedoSlots.SlotOf(SpeedoSlots.KindOf(slot)));
            Assert.True(SpeedoSlots.Is(SpeedoSlots.KindOf(slot)));
        }
        foreach (var kind in Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>().Where(k => !SpeedoSlots.Kinds.Contains(k)))
        {
            Assert.False(SpeedoSlots.Is(kind));
            Assert.Equal(-1, SpeedoSlots.SlotOf(kind));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => SpeedoSlots.KindOf(3));
        // Saved by name in the presets and the opacities: the names never change.
        Assert.Equal("Speedometer2", BoxKind.Speedometer2.ToString());
        Assert.Equal("Speedometer3", BoxKind.Speedometer3.ToString());
        // The boxes before them keep their place in the list (the controller boxes were the last).
        Assert.True(BoxKind.Speedometer2 > BoxKind.GhostPad && BoxKind.Speedometer3 > BoxKind.Speedometer2);
    }

    [Fact]
    public void ExtraSpeedometersAreOffByDefault()
    {
        foreach (var kind in new[] { BoxKind.Speedometer2, BoxKind.Speedometer3 })
        {
            Assert.Null(Preset.Default("x").Find(kind));
            Assert.Null(Preset.Hud("x").Find(kind));
            Assert.Equal(kind.ToString(), Preset.Placement(kind).Kind);
            Assert.Equal(kind, Preset.Placement(kind).KindValue);
        }
    }

    /// <summary>Two boxes do not cover each other (touching edges are fine).</summary>
    private static bool Apart(BoxPlacement a, BoxPlacement c)
    {
        const double edge = 1e-9;
        return a.X + a.Width <= c.X + edge || c.X + c.Width <= a.X + edge || a.Y + a.Height <= c.Y + edge || c.Y + c.Height <= a.Y + edge;
    }

    /// <summary>
    /// The game's list of the cars in a race ("Time Splits", top right), which stays on because the Data Out has no
    /// other cars: about 0.73–0.975 of the width and down to 0.265 with six rows at 16:9 in the owner's recording of
    /// 2026-12-05. Taken wider and taller here: from 0.66 across (about where it would start if the game kept its HUD
    /// inside 16:9 at 21:9) and down to half the screen (a bigger lobby may have more rows).
    /// </summary>
    private static readonly BoxPlacement TimeSplits = new BoxPlacement { Kind = "GameTimeSplits", X = 0.66, Y = 0, Width = 0.34, Height = 0.5 };

    [Fact]
    public void ExtraSpeedometersSitOnScreenAndClearOfTheBoxesShowingWithThem()
    {
        var extras = new[] { BoxKind.Speedometer2, BoxKind.Speedometer3 }.Select(Preset.Placement).ToList();
        // What can show with them while driving: the default preset's boxes, where every other box goes when turned
        // on (the races column too: it shows before a start, with the speedometers), the HUD preset's boxes and the
        // game's list of the cars in a race. The tunes and notes boxes show only in the menus.
        var menus = new BoxKind?[] { BoxKind.Tunes, BoxKind.CarNotes };
        var others = Preset.Default("x").Boxes
                           .Concat(Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>().Where(k => k != BoxKind.Speedometer2 && k != BoxKind.Speedometer3).Select(Preset.Placement))
                           .Concat(Preset.Hud("x").Boxes)
                           .Where(b => !menus.Contains(b.KindValue))
                           .ToList();
        others.Add(TimeSplits);
        Assert.Contains(others, b => b.KindValue == BoxKind.Races);
        Assert.Contains(others, b => b.KindValue == BoxKind.Speedometer);
        foreach (var b in extras)
        {
            var copy = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height };
            copy.Clamp();
            Assert.Equal((b.X, b.Y, b.Width, b.Height), (copy.X, copy.Y, copy.Width, copy.Height));
            foreach (var o in others.Concat(extras.Where(x => x != b)))
                Assert.True(Apart(b, o), $"{b.Kind} overlaps {o.Kind}");
            // The height a square design would have at 16:9, like the first speedometer's place.
            Assert.InRange(b.Height, b.Width * 16 / 9 - 0.01, b.Width * 16 / 9 + 0.01);
        }

        // The real height follows the design: with the default style a new one starts with, at 16:9 and at 21:9, each
        // still ends on the screen and above the box under it.
        var aspect = SpeedoStyles.BuiltIn[0].Aspect;
        foreach (var (w, h) in new[] { (1920, 1080), (2560, 1080), (3440, 1440) })
        {
            foreach (var b in extras)
            {
                var real = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Width * w / h * aspect };
                Assert.True(real.Y + real.Height <= 1.0, $"{b.Kind} at {w}x{h} ends at {real.Y + real.Height:0.000}");
                foreach (var o in others)
                    Assert.True(Apart(real, o), $"{b.Kind} at {w}x{h} overlaps {o.Kind}");
            }
        }
    }

    [Fact]
    public void ExtraSpeedometersShowWhenTheFirstDoes()
    {
        var frames = new[]
        {
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 } },
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 }, Delta = new DeltaState { InEvent = true } },
            new Frame { Fresh = false, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 } },
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = false } },
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 0 } },
            new Frame(),
        };
        foreach (var f in frames)
        {
            var first = BoxRules.ShouldShow(BoxKind.Speedometer, f);
            Assert.Equal(first, BoxRules.ShouldShow(BoxKind.Speedometer2, f));
            Assert.Equal(first, BoxRules.ShouldShow(BoxKind.Speedometer3, f));
        }
        Assert.True(BoxRules.ShouldShow(BoxKind.Speedometer2, frames[0]));
        Assert.False(BoxRules.ShouldShow(BoxKind.Speedometer3, frames[3]));
    }

    [Fact]
    public void APresetKeepsEachSpeedometersPlaceThroughJson()
    {
        var preset = Preset.Default("x");
        preset.Boxes.Add(Preset.Placement(BoxKind.Speedometer));
        preset.Boxes.Add(new BoxPlacement(BoxKind.Speedometer2, 0.25, 0.4, 0.2, 0.1));
        preset.Boxes.Add(Preset.Placement(BoxKind.Speedometer3));
        // A speedometer of a later version: kept as it is, and left out by this one.
        preset.Boxes.Add(new BoxPlacement { Kind = "Speedometer9", X = 0.1, Y = 0.1, Width = 0.1, Height = 0.1 });
        var back = Json.Read<Preset>(Json.Write(preset))!;
        foreach (var kind in SpeedoSlots.Kinds)
        {
            var a = preset.Find(kind)!;
            var b = back.Find(kind)!;
            Assert.Equal((a.X, a.Y, a.Width, a.Height), (b.X, b.Y, b.Width, b.Height));
        }
        var unknown = back.Boxes.Single(b => b.Kind == "Speedometer9");
        Assert.Null(unknown.KindValue);
        Assert.Contains("\"Speedometer9\"", Json.Write(back));
    }

    [Fact]
    public void ASlotShowsThePlayersDesignThenTheBuiltInThenTheDefault()
    {
        var mine = new List<SpeedoDesign> { SpeedoStyles.Find("Legacy")!.Copy(), new SpeedoDesign { name = "Meu painel" } };
        mine[0].name = "Legacy (meu)";
        Assert.Same(mine[0], SpeedoSlots.Resolve("legacy (MEU)", mine));
        Assert.Same(mine[1], SpeedoSlots.Resolve("Meu painel", mine));
        Assert.Same(SpeedoStyles.Find("Legacy"), SpeedoSlots.Resolve("LEGACY", mine));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve("", mine));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve(null, mine));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve("Apagado", mine));
        // A player's design of a built-in's name (a hand-written file) comes first, as the first speedometer always did.
        var sameName = new SpeedoDesign { name = "Rali" };
        Assert.Same(sameName, SpeedoSlots.Resolve("Rali", new[] { sameName }));
    }

    [Fact]
    public void WithoutTheLightModelsALightDesignFallsBackToTheFirstStyle()
    {
        // 2026-12-21: the speedometers of light are the owner's edition's only; elsewhere a saved one must never break the box.
        var light = SpeedoStyles.Find("Clássico moderno")!;
        var mine = light.Copy();
        mine.name = "Clássico (meu)";
        var plain = new SpeedoDesign { name = "Meu painel" };
        var list = new List<SpeedoDesign> { mine, plain };
        Assert.Same(mine, SpeedoSlots.Resolve("Clássico (meu)", list, true));
        Assert.Same(light, SpeedoSlots.Resolve("Clássico moderno", list, true));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve("Clássico (meu)", list, false));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve("Clássico moderno", list, false));
        Assert.Same(plain, SpeedoSlots.Resolve("Meu painel", list, false));
        Assert.False(SpeedoSlots.IsLight(SpeedoSlots.Resolve("", list, false)));
        // A player's light design named like a plain built-in style gives way to the built-in one, never to nothing.
        var shadow = light.Copy();
        shadow.name = "Rali";
        Assert.Same(SpeedoStyles.Find("Rali"), SpeedoSlots.Resolve("Rali", new[] { shadow }, false));
        Assert.True(SpeedoSlots.IsLight(light));
        Assert.False(SpeedoSlots.IsLight(plain));
    }

    [Fact]
    public void ABetaOffersOnlyTheLightModelsItNames()
    {
        // 2026-12-21, beta 6: model 2 ("Barra dobrada") in every edition, the others in the owner's only.
        bool Offered(SpeedoDesign d) => !SpeedoSlots.IsLight(d) || SpeedoSlots.LightModel(d) == 2;
        var bar = SpeedoStyles.Find("Barra dobrada")!;
        Assert.Equal(2, SpeedoSlots.LightModel(bar));
        var mine = bar.Copy();
        mine.name = "Minha barra";
        Assert.Same(mine, SpeedoSlots.Resolve("Minha barra", new[] { mine }, Offered));
        Assert.Same(bar, SpeedoSlots.Resolve("Barra dobrada", new SpeedoDesign[0], Offered));
        Assert.Same(SpeedoStyles.BuiltIn[0], SpeedoSlots.Resolve("Turbina", new SpeedoDesign[0], Offered));
        Assert.Equal(0, SpeedoSlots.LightModel(SpeedoStyles.BuiltIn[0]));
    }

    [Fact]
    public void TheRoundFourLightModelsAreBuiltInWithTheirShapes()
    {
        foreach (var (name, model, aspect) in new[] { ("Clássico moderno", 7, 620f / 600f), ("Turbina", 9, 620f / 720f), ("Hexágono aberto", 10, 470f / 1200f) })
        {
            var d = SpeedoStyles.Find(name)!;
            Assert.Equal(SpeedoLayout.Light, d.Layout);
            Assert.Equal(model, d.light!.model);
            Assert.Equal(aspect, d.Aspect, 3);
        }
    }

    [Fact]
    public void TheBenchCopiesADesignThatAnotherSpeedometerShows()
    {
        var builtIn = SpeedoStyles.Find("Legacy")!;
        var mine = new SpeedoDesign { name = "Meu" };
        var other = new SpeedoDesign { name = "Outro" };
        var allOn = new[] { true, true, true };

        // A built-in style always makes a copy; the copy goes on this speedometer only when it showed the style.
        Assert.Equal((true, true), SpeedoSlots.FirstEdit(builtIn, 1, new[] { other, builtIn, other }, allOn));
        Assert.Equal((true, false), SpeedoSlots.FirstEdit(builtIn, 1, new[] { builtIn, other, other }, allOn));
        Assert.Equal((true, false), SpeedoSlots.FirstEdit(builtIn, 0, new[] { other, other, other }, allOn));

        // A player's design another speedometer shows (and that one is on) is copied, so it stays as it is there.
        Assert.Equal((true, true), SpeedoSlots.FirstEdit(mine, 1, new[] { mine, mine, other }, allOn));
        Assert.Equal((true, false), SpeedoSlots.FirstEdit(mine, 1, new[] { mine, other, other }, allOn));
        Assert.Equal(new[] { 0 }, SpeedoSlots.ShownElsewhere(mine, 1, new[] { mine, mine, other }, allOn));
        // The other one off (not in the preset): nothing to protect, the design is changed itself.
        Assert.Equal((false, false), SpeedoSlots.FirstEdit(mine, 1, new[] { mine, mine, other }, new[] { false, true, false }));
        Assert.Empty(SpeedoSlots.ShownElsewhere(mine, 1, new[] { mine, mine, other }, new[] { false, true, false }));
        // Shown only here, or nowhere: changed itself.
        Assert.Equal((false, false), SpeedoSlots.FirstEdit(mine, 2, new[] { other, other, mine }, allOn));
        Assert.Equal((false, false), SpeedoSlots.FirstEdit(mine, 0, new[] { other, other, other }, allOn));

        // With only the first speedometer on, the rule from before: only built-in styles are copied, and the copy is
        // used when the style was.
        var firstOnly = new[] { true, false, false };
        var fallback = SpeedoStyles.BuiltIn[0];
        foreach (var d in new[] { builtIn, mine })
            foreach (var used in new[] { true, false })
            {
                var shown = new[] { used ? d : other, fallback, fallback };
                Assert.Equal((d.BuiltIn, d.BuiltIn && used), SpeedoSlots.FirstEdit(d, 0, shown, firstOnly));
            }
    }

    [Fact]
    public void RenamingOrDeletingADesignFollowsEverySlot()
    {
        var names = new[] { "Meu", "Rali", "MEU" };
        Assert.Equal(new[] { "Novo", "Rali", "Novo" }, SpeedoSlots.Renamed(names, "meu", "Novo"));
        Assert.Equal(new[] { "", "Rali", "" }, SpeedoSlots.Deleted(names, "Meu"));
        Assert.Equal(names, SpeedoSlots.Deleted(names, "Outro"));
        // An empty name (the default) is never a design's: nothing follows it.
        Assert.Equal(new[] { "", "x" }, SpeedoSlots.Renamed(new[] { "", "x" }, "", "Novo"));
        Assert.Equal(new[] { "Meu", "Rali", "MEU" }, names);
    }
}
