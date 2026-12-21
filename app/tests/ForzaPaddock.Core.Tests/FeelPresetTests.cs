using System.Text.Json;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// The feel presets (the owner, 2026-12-15): a named copy of the DualSense's and the Xbox's feel, its file, the "alterado"
/// check, the shortcuts an overlay preset and a feel preset may share, the race category of every route and the
/// automatic switch at a race start.
/// </summary>
public class FeelPresetTests
{
    // --- The preset and its file ---

    private static (PadFeel pad, XboxFeel xbox) Feel()
    {
        var pad = new PadFeel();
        var xbox = new XboxFeel();
        pad.Clean();
        xbox.Clean();
        return (pad, xbox);
    }

    [Fact]
    public void A_preset_comes_back_whole_from_its_file()
    {
        var (pad, xbox) = Feel();
        pad.body = 0.37f;
        pad.kerbs!.strength = 0.123456f;
        xbox.overall = 0.61f;
        xbox.engine!.on = !xbox.engine.on;
        var preset = FeelSnapshot.Take("Terra", pad, xbox);
        preset.Hotkey = "Ctrl+Alt+T";
        preset.PadShortcut = "Fn";

        var back = Json.Read<FeelPreset>(Json.Write(preset))!.Clean();

        Assert.Equal("Terra", back.Name);
        Assert.Equal("Ctrl+Alt+T", back.Hotkey);
        Assert.Equal("Fn", back.PadShortcut);
        Assert.Equal(0.37f, back.DualSense!.body);
        Assert.Equal(0.123456f, back.DualSense.kerbs!.strength);
        Assert.Equal(0.61f, back.Xbox!.overall);
        Assert.Equal(FeelSnapshot.Key(pad, xbox), FeelSnapshot.Key(back));
    }

    [Fact]
    public void A_file_without_a_controller_part_gets_its_defaults()
    {
        var back = Json.Read<FeelPreset>("{\"Name\":\"Velho\",\"DualSense\":null}")!.Clean();
        Assert.Equal("Velho", back.Name);
        Assert.Equal("", back.Hotkey);
        Assert.Equal("", back.PadShortcut);
        var (pad, xbox) = Feel();
        Assert.Equal(FeelSnapshot.Key(pad, xbox), FeelSnapshot.Key(back));
    }

    [Fact]
    public void Putting_a_preset_on_keeps_the_app_wide_switches_and_shares_nothing()
    {
        var (pad, xbox) = Feel();
        pad.live = true;
        pad.tryOnChange = true;
        xbox.live = true;
        xbox.foldTriggers = false;
        var (otherPad, otherXbox) = Feel();
        otherPad.body = 0.2f;
        otherPad.live = false;
        otherXbox.overall = 0.3f;
        otherXbox.live = false;
        otherXbox.foldTriggers = true;
        var preset = FeelSnapshot.Take("Asfalto", otherPad, otherXbox);
        var kerbsBefore = pad.kerbs;

        FeelSnapshot.Apply(preset, pad, xbox);

        Assert.Equal(0.2f, pad.body);
        Assert.Equal(0.3f, xbox.overall);
        Assert.True(pad.live);
        Assert.True(pad.tryOnChange);
        Assert.True(xbox.live);
        Assert.False(xbox.foldTriggers);
        // Each effect is a fresh object: a change on the page never writes into the preset.
        Assert.NotSame(kerbsBefore, pad.kerbs);
        Assert.NotSame(preset.DualSense!.kerbs, pad.kerbs);
        pad.kerbs!.strength = 0.99f;
        Assert.NotEqual(0.99f, preset.DualSense.kerbs!.strength);
    }

    [Fact]
    public void The_modified_check_sees_every_kept_setting_and_ignores_the_app_wide_ones()
    {
        var (pad, xbox) = Feel();
        var preset = FeelSnapshot.Take("Padrão", pad, xbox);
        var saved = FeelSnapshot.Key(preset);
        Assert.Equal(saved, FeelSnapshot.Key(pad, xbox));

        pad.live = !pad.live;
        pad.tryOnChange = !pad.tryOnChange;
        xbox.live = !xbox.live;
        xbox.foldTriggers = !xbox.foldTriggers;
        Assert.Equal(saved, FeelSnapshot.Key(pad, xbox));

        pad.wheelspin!.hz += 1f;
        Assert.NotEqual(saved, FeelSnapshot.Key(pad, xbox));
        pad.wheelspin.hz -= 1f;
        Assert.Equal(saved, FeelSnapshot.Key(pad, xbox));

        xbox.cuePlace = nameof(CuePlace.Trigger);
        Assert.NotEqual(saved, FeelSnapshot.Key(pad, xbox));

        // The Xbox's slip sensitivity and the kerbs' fade are kept settings too.
        xbox.cuePlace = nameof(CuePlace.Body);
        Assert.Equal(saved, FeelSnapshot.Key(pad, xbox));
        xbox.understeer!.sens = 0.6f;
        Assert.NotEqual(saved, FeelSnapshot.Key(pad, xbox));
        xbox.understeer.sens = 0.3f;
        xbox.kerbsFadeAfterMs = 5000;
        Assert.NotEqual(saved, FeelSnapshot.Key(pad, xbox));
    }

    [Fact]
    public void A_preset_from_before_the_two_stages_moves_like_the_settings_and_leaves_the_DualSense_alone()
    {
        // A preset saved with beta 5: the Xbox brake at the old gate (3%) and no sensitivity or kerbs' fade.
        var file = "{\"Name\":\"Terra\",\"DualSense\":{\"live\":false,\"body\":0.8,"
            + "\"brakeLock\":{\"on\":true,\"strength\":1,\"hz\":3,\"hzTop\":87,\"slipStart\":0.25,\"slipFull\":6.2,\"pedal\":0.03,\"slipStartRear\":0.25}},"
            + "\"Xbox\":{\"live\":false,\"overall\":0.3,"
            + "\"brakeLock\":{\"on\":true,\"strength\":1,\"hz\":2,\"hzTop\":15,\"slipStart\":0.05,\"slipFull\":0.25,\"pedal\":0,\"slipStartRear\":0.05,\"strengthStart\":0.1},"
            + "\"understeer\":{\"on\":true,\"strength\":0.55,\"hz\":9,\"hzTop\":13,\"strengthStart\":0.25}}}";
        var preset = Json.Read<FeelPreset>(file)!.Clean();
        Assert.Equal(0.3f, preset.Xbox!.brakeLock!.sens);
        Assert.Equal(0.5f, preset.Xbox.brakeLock.pedal);
        Assert.Equal(0.05f, preset.Xbox.brakeLock.slipStart);
        Assert.Equal(0.3f, preset.Xbox.understeer!.sens);
        Assert.True(preset.Xbox.kerbsFade);
        Assert.Equal(3000, preset.Xbox.kerbsFadeAfterMs);
        Assert.Null(preset.DualSense!.brakeLock!.sens);
        Assert.Equal(0.03f, preset.DualSense.brakeLock.pedal);

        // Put on, the live feel gets the same; taking it back and cleaning again changes nothing.
        var (pad, xbox) = Feel();
        FeelSnapshot.Apply(preset, pad, xbox);
        Assert.Equal(0.3f, xbox.brakeLock!.sens);
        Assert.Equal(0.5f, xbox.brakeLock.pedal);
        Assert.Equal(FeelSnapshot.Key(preset), FeelSnapshot.Key(pad, xbox));
        var again = Json.Read<FeelPreset>(Json.Write(preset))!.Clean();
        Assert.Equal(FeelSnapshot.Key(preset), FeelSnapshot.Key(again));
        Assert.DoesNotContain("\"sens\"", Json.Write(pad));
    }

    // --- Shortcuts an overlay preset and a feel preset may share ---

    private static ShortcutClaim App(string key) => new ShortcutClaim(key, ShortcutSide.App);
    private static ShortcutClaim Overlay(string key) => new ShortcutClaim(key, ShortcutSide.Overlay);
    private static ShortcutClaim Feel(string key) => new ShortcutClaim(key, ShortcutSide.Feel);

    [Fact]
    public void An_overlay_preset_and_a_feel_preset_share_one_shortcut()
    {
        var claims = new[] { App("Ctrl+Alt+R"), Overlay("F5"), Overlay("F6"), Feel("F5"), Feel("F7") };
        var plan = ShortcutPlan.Of(claims);
        Assert.All(plan.Clash, c => Assert.Equal(-1, c));
        Assert.Equal(3, plan.Groups.Count);
        Assert.Equal(new[] { 1, 3 }, plan.Groups[0]);
        Assert.Equal(new[] { 2 }, plan.Groups[1]);
        Assert.Equal(new[] { 4 }, plan.Groups[2]);
    }

    [Fact]
    public void Two_of_the_same_kind_on_one_shortcut_both_stop_but_the_other_kind_keeps_it()
    {
        var claims = new[] { Overlay("F5"), Overlay("F5"), Feel("F5") };
        var plan = ShortcutPlan.Of(claims);
        Assert.Equal(1, plan.Clash[0]);
        Assert.Equal(0, plan.Clash[1]);
        Assert.Equal(-1, plan.Clash[2]);
        Assert.Equal(new[] { 2 }, Assert.Single(plan.Groups));
    }

    [Fact]
    public void The_apps_own_keys_are_never_shared()
    {
        var claims = new[] { App("Ctrl+Alt+R"), Overlay("Ctrl+Alt+R"), Feel("Ctrl+Alt+R"), Feel("") };
        var plan = ShortcutPlan.Of(claims);
        Assert.Equal(0, plan.Clash[1]);
        Assert.Equal(0, plan.Clash[2]);
        Assert.Equal(-1, plan.Clash[3]);
        Assert.Empty(plan.Groups);
    }

    [Fact]
    public void The_window_refuses_only_a_shortcut_of_the_same_kind()
    {
        var claims = new[] { App("Ctrl+Alt+R"), Overlay("F5"), Feel("F6") };
        Assert.Equal(-1, ShortcutPlan.Holder(claims, "F5", ShortcutSide.Feel));
        Assert.Equal(1, ShortcutPlan.Holder(claims, "F5", ShortcutSide.Overlay));
        Assert.Equal(-1, ShortcutPlan.Holder(claims, "F5", ShortcutSide.Overlay, self: 1));
        Assert.Equal(2, ShortcutPlan.Holder(claims, "F6", ShortcutSide.Feel));
        Assert.Equal(0, ShortcutPlan.Holder(claims, "Ctrl+Alt+R", ShortcutSide.Feel));
        Assert.Equal(-1, ShortcutPlan.Holder(claims, "", ShortcutSide.Feel));
    }

    // --- The race category of every route ---

    private static string RoutesFile()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "src", "ForzaPaddock.App", "Data", "routes.json");
            if (File.Exists(file)) return file;
        }
        throw new FileNotFoundException("routes.json");
    }

    /// <summary>
    /// The routes that are not asphalt, as the pipeline's routes (pipeline/telemetry/routes.ts) list them from the race
    /// type each route is under on the public race list: Dirt Races, Cross Country Races and the wristband events (none).
    /// </summary>
    private static readonly Dictionary<string, RaceSurface> NotAsphalt = new()
    {
        ["airfield-trail"] = RaceSurface.Dirt,
        ["bamboo-forest-scramble"] = RaceSurface.Dirt,
        ["cherry-field-trail"] = RaceSurface.Dirt,
        ["chiheisen-scramble"] = RaceSurface.Dirt,
        ["hirosaki-scramble"] = RaceSurface.Dirt,
        ["hokubu-trail"] = RaceSurface.Dirt,
        ["horizon-stadium-scramble"] = RaceSurface.Dirt,
        ["ine-scramble"] = RaceSurface.Dirt,
        ["ito-trail"] = RaceSurface.Dirt,
        ["kawazu-nanadaru-scramble"] = RaceSurface.Dirt,
        ["kinkaku-ji-trail"] = RaceSurface.Dirt,
        ["legend-island-trail"] = RaceSurface.Dirt,
        ["nukabira-trail"] = RaceSurface.Dirt,
        ["oyashirazu-trail"] = RaceSurface.Dirt,
        ["sekibe-scramble"] = RaceSurface.Dirt,
        ["sotoyama-scramble"] = RaceSurface.Dirt,
        ["sunflower-scramble"] = RaceSurface.Dirt,
        ["taiyaki-scramble"] = RaceSurface.Dirt,
        ["takashiro-trail"] = RaceSurface.Dirt,
        ["the-gauntlet"] = RaceSurface.Dirt,
        ["city-docks-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["edogawa-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["izu-cross-country"] = RaceSurface.CrossCountry,
        ["legend-island-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["nangan-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["naruo-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["oka-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["ruriko-ji-cross-country"] = RaceSurface.CrossCountry,
        ["shimanoyama-cross-country"] = RaceSurface.CrossCountry,
        ["shinjuku-gyoen-cross-country"] = RaceSurface.CrossCountry,
        ["snow-forest-cross-country-circuit"] = RaceSurface.CrossCountry,
        ["soni-highlands-cross-country"] = RaceSurface.CrossCountry,
        ["takashiro-cross-country"] = RaceSurface.CrossCountry,
        ["tateyama-alpine-cross-country"] = RaceSurface.CrossCountry,
        ["temple-cross-country"] = RaceSurface.CrossCountry,
        ["the-titan"] = RaceSurface.CrossCountry,
        ["wind-farm-cross-country"] = RaceSurface.CrossCountry,
        ["yahikoyama-cross-country"] = RaceSurface.CrossCountry,
        ["flight-club"] = RaceSurface.Unknown,
        ["horizon-invitational"] = RaceSurface.Unknown,
        ["horizon-legend"] = RaceSurface.Unknown,
        ["launch-control"] = RaceSurface.Unknown,
        ["mech-my-day"] = RaceSurface.Unknown,
        ["off-piste"] = RaceSurface.Unknown,
        ["pier-pressure"] = RaceSurface.Unknown,
    };

    [Fact]
    public void Every_route_of_the_app_gets_the_category_of_its_race_type()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(RoutesFile()));
        var counts = new Dictionary<RaceSurface, int>();
        foreach (var route in doc.RootElement.EnumerateArray())
        {
            var id = route.GetProperty("id").GetString()!;
            var name = route.GetProperty("name").GetString()!;
            var expected = NotAsphalt.TryGetValue(id, out var surface) ? surface : RaceSurface.Asphalt;
            Assert.True(expected == RaceSurfaces.Of(id, name), id + " should be " + expected);
            counts[expected] = counts.GetValueOrDefault(expected) + 1;
        }
        // The pipeline's 88 routes from the race list (43 road + the 3 asphalt circuits added by hand, 20 dirt, 18 cross country, 7 wristband).
        Assert.Equal(46, counts[RaceSurface.Asphalt]);
        Assert.Equal(20, counts[RaceSurface.Dirt]);
        Assert.Equal(18, counts[RaceSurface.CrossCountry]);
        Assert.Equal(7, counts[RaceSurface.Unknown]);
    }

    [Fact]
    public void A_route_not_known_goes_by_its_name_and_none_is_unknown()
    {
        Assert.Equal(RaceSurface.Dirt, RaceSurfaces.Of("new-route", "Fuji Rally Scramble"));
        Assert.Equal(RaceSurface.CrossCountry, RaceSurfaces.Of(null, "Somewhere CROSS-COUNTRY"));
        Assert.Equal(RaceSurface.Asphalt, RaceSurfaces.Of("x", "Somewhere Circuit"));
        Assert.Equal(RaceSurface.Unknown, RaceSurfaces.Of(null, null));
        Assert.Equal(RaceSurface.Unknown, RaceSurfaces.Of((ForzaPaddock.Core.Telemetry.RouteShape?)null));
    }

    // --- The automatic switch ---

    private static FeelAutoChoices Choices(FeelAutoMode mode) => new FeelAutoChoices
    {
        Mode = mode,
        Global = "Global",
        Asphalt = "Asfalto",
        Dirt = "Terra",
        CrossCountry = "",
    };

    [Fact]
    public void The_switch_takes_the_category_or_the_global_preset()
    {
        var byCategory = Choices(FeelAutoMode.ByCategory);
        Assert.Equal("Asfalto", byCategory.Target(RaceMoment.Start, RaceSurface.Asphalt));
        Assert.Equal("Terra", byCategory.Target(RaceMoment.Start, RaceSurface.Dirt));
        // A category without its own preset, and a race not known, take the global one.
        Assert.Equal("Global", byCategory.Target(RaceMoment.Start, RaceSurface.CrossCountry));
        Assert.Equal("Global", byCategory.Target(RaceMoment.Start, RaceSurface.Unknown));
        Assert.Equal("Global", byCategory.Target(RaceMoment.FreeRoam, RaceSurface.Unknown));
        Assert.Equal("", byCategory.Target(RaceMoment.None, RaceSurface.Dirt));

        var global = Choices(FeelAutoMode.Global);
        Assert.Equal("Global", global.Target(RaceMoment.Start, RaceSurface.Dirt));
        Assert.Equal("", Choices(FeelAutoMode.Off).Target(RaceMoment.Start, RaceSurface.Dirt));
        Assert.Equal(FeelAutoMode.Off, FeelAutoChoices.ModeOf("nonsense"));
        Assert.Equal(FeelAutoMode.ByCategory, FeelAutoChoices.ModeOf("ByCategory"));
    }

    /// <summary>Feeds packets every 16 ms for <paramref name="ms"/>; the moments seen.</summary>
    private static List<RaceMoment> Drive(RaceMoments moments, ref long now, long ms, bool timed, float kmh, ref float distance)
    {
        var seen = new List<RaceMoment>();
        for (var end = now + ms; now < end; now += 16)
        {
            if (timed) distance += kmh / 3.6f * 0.016f;
            var moment = moments.Step(hasCar: true, timed, distance, kmh, now);
            if (moment != RaceMoment.None) seen.Add(moment);
        }
        return seen;
    }

    [Fact]
    public void A_switch_by_hand_holds_until_the_next_start_or_free_roam()
    {
        var moments = new RaceMoments();
        long now = 0;
        var distance = 0f;
        // Free roam before any race: nothing (the player's own choice stands).
        Assert.Empty(Drive(moments, ref now, 60_000, timed: false, kmh: 80, ref distance));
        // The race clock comes on: one start, then nothing while it runs (the player may switch by hand meanwhile).
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 60_000, timed: true, kmh: 150, ref distance));
        // One packet without the clock at a lap line is no end.
        Assert.Equal(RaceMoment.None, moments.Step(true, false, distance, 150, now));
        now += 16;
        Assert.Empty(Drive(moments, ref now, 30_000, timed: true, kmh: 150, ref distance));
        // The race restarted: the distance goes back by more than a race's worth.
        distance = 0f;
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 5_000, timed: true, kmh: 150, ref distance));
        // The race ends; parked on the results, then driving away: free roam once, after 30 s of driving.
        Assert.Empty(Drive(moments, ref now, 20_000, timed: false, kmh: 0, ref distance));
        var roam = Drive(moments, ref now, 40_000, timed: false, kmh: 60, ref distance);
        Assert.Equal(new[] { RaceMoment.FreeRoam }, roam);
        Assert.Empty(Drive(moments, ref now, 120_000, timed: false, kmh: 60, ref distance));
        // The next race starts afresh.
        distance = 0f;
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 1_000, timed: true, kmh: 100, ref distance));
    }

    [Fact]
    public void A_long_pause_in_a_race_is_no_new_start()
    {
        var moments = new RaceMoments();
        long now = 0;
        var distance = 0f;
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 20_000, timed: true, kmh: 150, ref distance));
        // The lap line's packet without the clock, then the pause (photo mode, menus): packets without the car for 5 s.
        Assert.Equal(RaceMoment.None, moments.Step(true, false, distance, 150, now));
        for (var end = now + 5_000; now < end; now += 16)
            Assert.Equal(RaceMoment.None, moments.Step(hasCar: false, timed: false, distance, 0, now));
        // Back in the race (even one packet without the clock first): the same race, no start, no switch.
        Assert.Equal(RaceMoment.None, moments.Step(true, false, distance, 150, now));
        now += 16;
        Assert.Empty(Drive(moments, ref now, 10_000, timed: true, kmh: 150, ref distance));
        // A while driving without the clock still ends it: the next clock is a start (even at the same distance).
        Assert.Empty(Drive(moments, ref now, 5_000, timed: false, kmh: 50, ref distance));
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 1_000, timed: true, kmh: 100, ref distance));
    }

    [Fact]
    public void Turned_off_and_on_again_the_next_clock_is_a_start()
    {
        var moments = new RaceMoments();
        long now = 0;
        var distance = 0f;
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 2_000, timed: true, kmh: 100, ref distance));
        moments.Reset();
        Assert.Equal(new[] { RaceMoment.Start }, Drive(moments, ref now, 2_000, timed: true, kmh: 100, ref distance));
    }

    // --- The overlay preset's link ---

    [Fact]
    public void An_overlay_preset_keeps_its_feel_link_and_an_old_file_has_none()
    {
        var preset = Preset.Default("Terra");
        preset.FeelPreset = "Rali";
        var back = Json.Read<Preset>(Json.Write(preset))!;
        Assert.Equal("Rali", back.FeelPreset);

        var old = Json.Write(Preset.Default("Velho"), indent: false).Replace(",\"FeelPreset\":\"\"", "").Replace("\"FeelPreset\":\"\",", "");
        Assert.DoesNotContain("FeelPreset", old);
        Assert.Equal("", Json.Read<Preset>(old)!.FeelPreset);
    }
}
