using ForzaPaddock.Core.Cues;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.Core.Tests;

public class CueSettingsTests
{
    [Fact]
    public void A_fresh_file_has_every_sound_at_the_middle_pitch_and_the_default_output()
    {
        var s = new TrainingSettings();
        s.Clean();
        Assert.Equal("", s.cues!.output);
        Assert.Equal(80, s.cues.volume);
        Assert.Equal(Enum.GetValues(typeof(CueSound)).Length, s.cues.sounds!.Count);
        Assert.All(s.cues.sounds, p => Assert.Equal(CuePitch.Mid, p.Pitch));
        Assert.True(s.cues.testOnChange);
    }

    [Fact]
    public void An_empty_or_older_file_reads_with_the_defaults()
    {
        var s = Json.Read<TrainingSettings>("{}")!;
        s.Clean();
        Assert.Equal(TrainingSettings.CurrentVersion, s.version);
        Assert.Equal(80, s.cues!.volume);
        Assert.Equal(90, s.cues.voiceVolume);
        Assert.True(s.cues.testOnChange);
        Assert.Equal(Enum.GetValues(typeof(CueSound)).Length, s.cues.sounds!.Count);

        var partial = Json.Read<TrainingSettings>("{\"cues\":{\"volume\":40,\"sounds\":[{\"sound\":\"Bell\",\"pitch\":\"High\"}]}}")!;
        partial.Clean();
        Assert.Equal(40, partial.cues!.volume);
        Assert.Equal(90, partial.cues.voiceVolume);
        Assert.Equal(CuePitch.High, partial.cues.Pick(CueSound.Bell).Pitch);
        Assert.Equal(80, partial.cues.Pick(CueSound.Bell).volume);
        Assert.Equal(CuePitch.Mid, partial.cues.Pick(CueSound.Beep).Pitch);
    }

    [Fact]
    public void Values_out_of_range_and_strange_own_sounds_are_put_right()
    {
        var text = "{\"cues\":{\"volume\":300,\"voiceVolume\":-5,\"phrasePt\":\"a\\r\\nb\"," +
                   "\"sounds\":[{\"sound\":\"Beep\",\"pitch\":\"Shrill\",\"volume\":101},{\"sound\":\"Nope\"},null]," +
                   "\"own\":[{\"file\":\"..\\\\..\\\\x.wav\",\"name\":\"bad\"},{\"file\":\"own-0123abcd.wav\",\"name\":\"  ok  \",\"volume\":500}," +
                   "{\"file\":\"own-0123abcd.wav\",\"name\":\"twice\"}]}}";
        var s = Json.Read<TrainingSettings>(text)!;
        s.Clean();
        var c = s.cues!;
        Assert.Equal(100, c.volume);
        Assert.Equal(0, c.voiceVolume);
        Assert.Equal("a  b", c.phrasePt);
        Assert.Equal(CuePitch.Mid, c.Pick(CueSound.Beep).Pitch);
        Assert.Equal(100, c.Pick(CueSound.Beep).volume);
        Assert.Equal(Enum.GetValues(typeof(CueSound)).Length, c.sounds!.Count);
        var own = Assert.Single(c.own!);
        Assert.Equal("own-0123abcd.wav", own.file);
        Assert.Equal("ok", own.name);
        Assert.Equal(100, own.volume);
        Assert.True(CueSettings.IsOwnFile("own-89abcdef.wav"));
        Assert.False(CueSettings.IsOwnFile("own-89ABCDEF.wav"));
        Assert.False(CueSettings.IsOwnFile("C:\\own-89abcdef.wav"));
    }

    [Fact]
    public void Settings_written_and_read_come_back_the_same()
    {
        var s = new TrainingSettings();
        s.cues!.output = "{0.0.0.00000000}.{abc}";
        s.cues.outputName = "Alto-falantes";
        s.cues.Pick(CueSound.Arpeggio).pitch = nameof(CuePitch.Low);
        s.cues.own!.Add(new OwnSound { file = "own-00000001.wav", name = "Buzina", volume = 70, seconds = 0.4f });
        var back = Json.Read<TrainingSettings>(Json.Write(s))!;
        back.Clean();
        Assert.Equal(s.cues.output, back.cues!.output);
        Assert.Equal(CuePitch.Low, back.cues.Pick(CueSound.Arpeggio).Pitch);
        Assert.Equal("Buzina", back.cues.own![0].name);
        Assert.Equal(0.4f, back.cues.own[0].seconds);
    }
}
