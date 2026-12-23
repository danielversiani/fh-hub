using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>Which tune is on which build of a car (ADR-0042).</summary>
public class TuneBuildTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 21, 0, 0);
    private const string S1 = "1173/900/1/8/8000", S1Too = "1173/900/1/8/9000", A = "1173/800/1/8/8000";

    private static SavedTune Tune(string name, double minutesAgo, int days = 30) => new()
    {
        Folder = "Tuning_1173_" + name, Ordinal = 1173, Name = name, Creator = "Tunador 1",
        SavedAt = Now.AddDays(-days), WrittenAt = Now.AddMinutes(-minutesAgo),
    };

    [Fact]
    public void The_tune_written_just_before_the_drive_is_the_one_on_the_car_and_the_build_keeps_it()
    {
        SavedTune one = Tune("one", 5), two = Tune("two", 600);
        var saved = new[] { two, one };
        var links = new TuneBuilds();
        Assert.Same(one, links.Resolve(saved, 1173, S1, Now, out var sure));
        Assert.True(sure);
        Assert.True(links.Learn(S1, one, sure, Now));
        Assert.False(links.Learn(S1, one, sure, Now));

        // Another copy of the car, taken right after: its tune is not the one just written.
        Assert.Same(two, links.Resolve(saved, 1173, A, Now.AddMinutes(2), out sure));
        Assert.False(sure);
        // Days later, the build still says it, whichever tune was written last.
        two.WrittenAt = Now.AddDays(3);
        Assert.Same(one, links.Resolve(saved, 1173, S1, Now.AddDays(4), out sure));
        Assert.True(sure);
        // Another tune put on that build.
        two.WrittenAt = Now.AddDays(5);
        Assert.Same(two, links.Resolve(saved, 1173, S1, Now.AddDays(5).AddMinutes(3), out sure));
        Assert.True(sure);
    }

    [Fact]
    public void Without_a_sign_of_it_the_tune_is_only_the_likeliest()
    {
        SavedTune one = Tune("one", 300), two = Tune("two", 600);
        var links = new TuneBuilds();
        Assert.Same(one, links.Resolve(new[] { two, one }, 1173, S1, Now, out var sure));
        Assert.False(sure);
        Assert.False(links.Learn(S1, one, sure, Now));
        Assert.Null(links.Resolve(new[] { one }, 9, "9/1/1/1/1", Now, out _));
    }

    [Fact]
    public void A_copy_of_the_whole_save_says_nothing_of_the_tunes_use()
    {
        // The owner's case of 2026-12-22: the save put back, every folder with the hour of the copy.
        var saved = Enumerable.Range(0, 20).Select(i => Tune("t" + i, 3 + i * 0.01, days: 100 - i)).ToList();
        var used = Tune("used", 1);
        saved.Add(used);
        TuneBuilds.MarkCopies(saved);
        Assert.True(saved[0].Copied);
        used.Copied = false;
        used.WrittenAt = Now.AddMinutes(30);
        TuneBuilds.MarkCopies(saved);
        Assert.False(used.Copied);
        Assert.Equal(20, saved.Count(t => t.Copied));

        // Without the tune used after it: the newest saved, never sure.
        saved.Remove(used);
        Assert.Equal("t19", new TuneBuilds().Resolve(saved, 1173, S1, Now, out var sure)!.Name);
        Assert.False(sure);
    }

    [Fact]
    public void The_garages_card_names_its_copys_tune_by_the_PI()
    {
        SavedTune one = Tune("one", 300), two = Tune("two", 600), three = Tune("three", 900);
        var saved = new[] { one, two, three };
        var links = new TuneBuilds();
        links.Learn(S1, one, true, Now);
        links.Learn(A, two, true, Now);
        Assert.Same(one, links.OfCard(saved, 1173, 900));
        Assert.Same(two, links.OfCard(saved, 1173, 800));
        // A copy never driven: not one of the others' tunes.
        Assert.Same(three, links.OfCard(saved, 1173, 700));
        // Two copies with that PI: the last used.
        links.Learn(S1Too, three, true, Now);
        Assert.Same(one, links.OfCard(saved, 1173, 900));

        var back = Json.Read<TuneBuilds>(Json.Write(links))!;
        Assert.Same(two, back.OfCard(saved, 1173, 800));
        Assert.Empty(Json.Read<TuneBuilds>("{}")!.names);
    }

    [Fact]
    public void One_id_for_one_tune()
    {
        var id = TuneStamp.IdOf("Tunador 1", "Tune A");
        Assert.True(TuneStamp.IsId(id));
        Assert.NotEqual(id, TuneStamp.IdOf("Tunador 2", "Tune A"));
        Assert.Equal(id, TuneStamp.IdOf("Tunador 1", "Tune A"));
        Assert.False(TuneStamp.IsId("../../x"));
        Assert.Null(TuneStamp.Of(new SavedTune { Name = " " }, true));
    }
}
