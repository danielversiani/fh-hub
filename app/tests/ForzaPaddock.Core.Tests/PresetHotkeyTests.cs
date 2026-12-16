using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>Each preset's shortcut (a player's suggestion, passed on by the owner on 2026-12-14).</summary>
public class PresetHotkeyTests
{
    [Fact]
    public void APresetFileFromBeforeTheShortcutsComesBackWithNoneNotNull()
    {
        const string old = "{\n  \"Name\": \"Corrida\",\n  \"Boxes\": [\n    {\n      \"Kind\": \"Delta\",\n      \"X\": 0.35,\n      \"Y\": 0.03,\n      \"Width\": 0.3,\n      \"Height\": 0.11\n    }\n  ]\n}\n";
        var preset = Json.Read<Preset>(old)!;
        Assert.Equal("Corrida", preset.Name);
        Assert.Equal("", preset.Hotkey);
        Assert.Equal(BoxKind.Delta, Assert.Single(preset.Boxes).KindValue);
    }

    [Fact]
    public void TheShortcutIsKeptInThePresetsOwnFile()
    {
        var preset = Preset.Default("Corrida");
        Assert.Equal("", preset.Hotkey);
        Assert.Equal("", Preset.Hud("HUD").Hotkey);

        preset.Hotkey = "Delete";
        var back = Json.Read<Preset>(Json.Write(preset))!;
        Assert.Equal("Delete", back.Hotkey);
        Assert.Equal("Corrida", back.Name);
        Assert.Equal(preset.Boxes.Select(b => b.Kind), back.Boxes.Select(b => b.Kind));

        // A rename writes the same preset under its new name: the shortcut goes with it.
        back.Name = "Drift";
        Assert.Equal("Delete", Json.Read<Preset>(Json.Write(back))!.Hotkey);
    }
}
