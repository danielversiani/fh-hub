using System.Text;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Tests;

public class GarageTests
{
    /// <summary>A tune container's header as the game writes it (version 7), made up here.</summary>
    private static byte[] Header(string name, string creator, string description = "")
    {
        var b = new List<byte>();
        void Int(int v) => b.AddRange(BitConverter.GetBytes(v));
        void Text(string s)
        {
            Int(s.Length);
            b.AddRange(Encoding.Unicode.GetBytes(s));
        }
        Int(7);
        Text(name);
        Text(description);
        foreach (var v in new ushort[] { 2026, 7, 1, 13, 22, 9, 36, 0 }) b.AddRange(BitConverter.GetBytes(v));
        Int(0);
        b.AddRange(BitConverter.GetBytes(2533274800000000UL));
        Text(creator);
        Int(0);
        return b.ToArray();
    }

    private static TuneCatalog Catalog() => new()
    {
        cars =
        {
            new CatalogCar { id = "2010-lamborghini-murcielago-lp-670-4-sv", name = "2010 Lamborghini Murciélago LP 670-4 SV", year = 2010, make = "Lamborghini", model = "Murciélago LP 670-4 SV" },
            new CatalogCar { id = "2021-audi-rs-e-tron-gt", name = "2021 Audi RS e-tron GT", year = 2021, make = "Audi", model = "RS e-tron GT" },
        },
        tunes =
        {
            new CatalogTune { car = "2010-lamborghini-murcielago-lp-670-4-sv", code = "109207577", name = "What the fricker? Murci finally usable in a horiSON game? Wow.", tunerName = "TheDannny", cls = "A", recommended = true },
            new CatalogTune { car = "2010-lamborghini-murcielago-lp-670-4-sv", code = "880277117", name = "A Allround", tunerName = "K1Z Bard", cls = "A" },
        },
    };

    [Fact]
    public void ReadsATuneContainer()
    {
        var at = new DateTime(2026, 11, 27, 11, 52, 0);
        var tune = SavedTune.Parse("Tuning_1173_20260713220936", Header("What the fricker? Murci finally usable in a horiSON game? Wow.", "TheDannny", "Balanced. Enjoy"), at)!;
        Assert.Equal(1173, tune.Ordinal);
        Assert.Equal(new DateTime(2026, 7, 13, 22, 9, 36), tune.SavedAt);
        Assert.Equal("TheDannny", tune.Creator);
        Assert.StartsWith("What the fricker?", tune.Name);

        // A header of another version still gives the car and the date.
        var odd = SavedTune.Parse("Tuning_0247_20260606114055", new byte[] { 9, 0, 0, 0 }, at)!;
        Assert.Equal(247, odd.Ordinal);
        Assert.Equal("", odd.Creator);
        Assert.Null(SavedTune.Parse("Livery_0247_20260606114055", Array.Empty<byte>(), at));
    }

    [Fact]
    public void TheTuneWrittenLastIsTheLikelyOne()
    {
        var older = SavedTune.Parse("Tuning_1173_20261111001856", Header("A Road Allround T1", "MSR Hokaze"), new DateTime(2026, 11, 10, 21, 22, 0))!;
        var newer = SavedTune.Parse("Tuning_1173_20260713220936", Header("What the fricker?", "TheDannny"), new DateTime(2026, 11, 27, 11, 52, 0))!;
        var other = SavedTune.Parse("Tuning_3921_20261009190045", Header("A Road - Very Strong Allround", "K1Z Bard"), new DateTime(2026, 11, 28, 0, 0, 0))!;
        Assert.Same(newer, SavedTune.LikelyApplied(new[] { older, newer, other }, 1173));
        Assert.Null(SavedTune.LikelyApplied(new[] { older, newer, other }, 9999));
    }

    [Fact]
    public void LearnsCarNumbersFromTunesTheSiteKnows()
    {
        var saved = new[]
        {
            // As in the owner's save: the game says "useable", the sheet "usable".
            SavedTune.Parse("Tuning_1173_20260713220936", Header("What the fricker? Murci finally useable in a horiSON game? Wow.", "TheDannny"), DateTime.Now)!,
            SavedTune.Parse("Tuning_3978_20261126153348", Header("A Road - Strong Allround (Circuits)", "K1Z Bard"), DateTime.Now)!,
        };
        var ordinals = new CarOrdinals();
        Assert.True(ordinals.LearnFromSave(saved, Catalog()));
        Assert.Equal("2010-lamborghini-murcielago-lp-670-4-sv", ordinals.CarOf(1173));
        // K1Z Bard's other tune is not in this catalog: car 3978 stays unknown.
        Assert.Null(ordinals.CarOf(3978));
        Assert.Equal(1173, ordinals.OrdinalOf("2010-lamborghini-murcielago-lp-670-4-sv"));
        Assert.False(ordinals.LearnFromSave(saved, Catalog()));
    }

    [Fact]
    public void TheScreenContextCarriesTheAppliedTuneAndTheNotes()
    {
        var saved = new[] { SavedTune.Parse("Tuning_1173_20260713220936", Header("What the fricker? Murci finally usable in a horiSON game? Wow.", "TheDannny"), DateTime.Now)! };
        var ordinals = new CarOrdinals();
        ordinals.Choose(1173, "2010-lamborghini-murcielago-lp-670-4-sv");
        var notes = new CarNotes();
        var note = notes.Edit("2010-lamborghini-murcielago-lp-670-4-sv");
        note.text = "Freia cedo na T3.";
        note.tunes[CarNotes.TuneKey("TheDannny", "What the fricker? Murci finally usable in a horiSON game? Wow.")] = "Bom em Shirakawa.";
        var info = new ScreenInfo { Kind = ScreenKind.CarList, CarYear = 2010, CarText = "LAMBORGHINI GO LP 670-4 SV" };

        var context = ScreenContext.Build(info, Catalog(), new GarageView(saved, ordinals, notes, saveFound: true));
        Assert.Equal(1173, context.Ordinal);
        Assert.Equal("TheDannny", context.Applied?.Creator);
        Assert.Equal(TuneMatch.Listed, context.AppliedVerdict?.Match);
        Assert.Equal("Freia cedo na T3.", context.Note?.text);
        Assert.Equal("Bom em Shirakawa.", context.Note?.TuneNote("thedannny", context.Applied!.Name));

        // Another car: its number is not known yet, so no tune is claimed.
        var audi = ScreenContext.Build(new ScreenInfo { Kind = ScreenKind.CarList, CarYear = 2021, CarText = "AUDI RS E-TRON GT" }, Catalog(),
            new GarageView(saved, ordinals, notes, saveFound: true));
        Assert.Equal("2021-audi-rs-e-tron-gt", audi.Car?.id);
        Assert.Null(audi.Ordinal);
        Assert.Null(audi.Applied);
        Assert.Null(audi.Note);
    }
}
