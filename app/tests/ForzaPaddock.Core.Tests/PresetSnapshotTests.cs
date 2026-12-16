using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Presets as a snapshot ("foto") of the overlays (the owner's decision of 2026-12-14): places and looks, the setup on
/// screen against the saved one, the drafts kept when switching, and the pictures no copy of which may go while any
/// snapshot or draft shows them.
/// </summary>
public class PresetSnapshotTests
{
    private static PresetLooks Looks(Action<DeltaBarDesign, GhostRadarDesign, BoxStyle, BoxOptions>? change = null, params string[] speedometers)
    {
        var bar = new DeltaBarDesign();
        var radar = new GhostRadarDesign();
        var style = BoxStyle.Standard();
        var options = new BoxOptions();
        change?.Invoke(bar, radar, style, options);
        return PresetLooks.Capture(bar, radar, style, options, speedometers);
    }

    [Fact]
    public void ASnapshotComesBackWholeFromItsFile()
    {
        var preset = Preset.Default("Corrida");
        preset.Hotkey = "Ctrl+1";
        preset.Looks = Looks((bar, radar, style, options) =>
        {
            bar.model = nameof(DeltaModel.Compact);
            bar.fasterColour = "#FF00FF00";
            bar.Box.opacity = 0.3f;
            radar.model = nameof(RadarModel.Close);
            style.SetOwnOpacity(BoxKind.Tunes, 0.7f);
            style.SetBackground(BoxKind.Radar, 0.2f);
            options.inputs = nameof(InputsModel.Wheel);
            options.SetImage(BoxKind.Image2, "logo-abc123.png");
            options.SetImageBackground(BoxKind.Image2, true);
        }, "Legacy", "", "Rali (meu)");

        var back = Json.Read<Preset>(Json.Write(preset))!;
        Assert.Equal("Corrida", back.Name);
        Assert.Equal("Ctrl+1", back.Hotkey);
        Assert.True(PresetSnapshot.SameBoxes(preset.Boxes, back.Boxes));
        Assert.NotNull(back.Looks);
        Assert.True(back.Looks!.Same(preset.Looks));
        Assert.Equal(nameof(DeltaModel.Compact), back.Looks.DeltaBar!.model);
        Assert.Equal(0.3f, back.Looks.DeltaBar.Box.opacity);
        Assert.Equal(RadarModel.Close, back.Looks.Radar!.Model);
        Assert.Equal(0.7f, back.Looks.Boxes!.OwnOpacityOf(BoxKind.Tunes));
        Assert.Equal(0.2f, back.Looks.Boxes.BackgroundOf(BoxKind.Radar));
        Assert.Equal(InputsModel.Wheel, back.Looks.Options!.Inputs);
        Assert.Equal("logo-abc123.png", back.Looks.Options.ImageOf(BoxKind.Image2));
        Assert.True(back.Looks.Options.ImageBackgroundOf(BoxKind.Image2));
        Assert.Equal(new[] { "Legacy", "", "Rali (meu)" }, back.Looks.Speedometers);
    }

    [Fact]
    public void ACaptureIsACopyTheLiveLooksNeverChange()
    {
        var bar = new DeltaBarDesign();
        var radar = new GhostRadarDesign();
        var style = BoxStyle.Standard();
        var options = new BoxOptions();
        var names = new[] { "Legacy", "", "" };
        var snapshot = PresetLooks.Capture(bar, radar, style, options, names);
        var before = snapshot.Key();

        bar.model = nameof(DeltaModel.Fill);
        bar.Box.opacity = 0.1f;
        radar.dotSize = 2f;
        style.SetOwnOpacity(BoxKind.Car, 0.6f);
        options.images[0] = "x-1.png";
        names[0] = "Outro";

        Assert.Equal(before, snapshot.Key());
        Assert.False(snapshot.Same(PresetLooks.Capture(bar, radar, style, options, names)));
    }

    [Fact]
    public void APresetFileFromBeforeTheSnapshotsGetsTheLooksInUseOnce()
    {
        const string old = "{\n  \"Name\": \"Corrida\",\n  \"Boxes\": [\n    {\n      \"Kind\": \"Delta\",\n      \"X\": 0.35,\n      \"Y\": 0.03,\n      \"Width\": 0.3,\n      \"Height\": 0.11\n    }\n  ],\n  \"Hotkey\": \"Delete\"\n}\n";
        var preset = Json.Read<Preset>(old)!;
        Assert.Null(preset.Looks);
        Assert.Equal("Delete", preset.Hotkey);

        var inUse = Looks((bar, radar, style, options) => options.tyres = nameof(TyresModel.Grid), "Legacy");
        Assert.True(PresetSnapshot.Migrate(preset, inUse));
        Assert.True(preset.Looks!.Same(inUse));
        // Nothing changes on screen: the setup in use is the preset's.
        Assert.False(PresetSnapshot.Modified(preset, PresetSnapshot.CopyBoxes(preset.Boxes), inUse));

        // A copy: the looks in use changing later do not change the preset, and it is not migrated twice.
        inUse.Options!.tyres = nameof(TyresModel.Car);
        Assert.Equal(TyresModel.Grid, preset.Looks.Options!.Tyres);
        Assert.False(PresetSnapshot.Migrate(preset, Looks()));
        Assert.Equal(TyresModel.Grid, preset.Looks.Options.Tyres);

        // Written again, it keeps them.
        var back = Json.Read<Preset>(Json.Write(preset))!;
        Assert.True(back.Looks!.Same(preset.Looks));
    }

    [Fact]
    public void EveryPublicFieldOfTheLooksIsKeptInTheFile()
    {
        // ApplyTo copies every public field from a copy made through the file's format: a field not in the file would come
        // back with its default and wipe the player's value.
        foreach (var type in new[] { typeof(DeltaBarDesign), typeof(GhostRadarDesign), typeof(BoxStyle), typeof(BoxOptions), typeof(PresetLooks), typeof(BoxPicture) })
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                Assert.True(field.IsDefined(typeof(DataMemberAttribute), false), type.Name + "." + field.Name);
        foreach (var name in BoxOptions.AppWide)
            Assert.NotNull(typeof(BoxOptions).GetField(name, BindingFlags.Instance | BindingFlags.Public));
    }

    [Fact]
    public void ASnapshotWithoutSomePartsGetsTheirDefaults()
    {
        // Written by a later version without a part, or edited by hand.
        var looks = Json.Read<PresetLooks>("{\"Options\":{\"inputs\":\"Wheel\"},\"Speedometers\":[\"Legacy\"]}")!;
        looks.Clean();
        Assert.NotNull(looks.DeltaBar);
        Assert.NotNull(looks.Radar);
        Assert.NotNull(looks.Boxes);
        Assert.Equal(InputsModel.Wheel, looks.Options!.Inputs);
        Assert.Equal(new[] { "Legacy", "", "" }, looks.Speedometers);
        Assert.Equal(SpeedoSlots.Count, looks.Speedometers!.Length);
    }

    [Fact]
    public void AnyMoveResizeBoxOrLookMarksThePresetChanged()
    {
        var saved = Preset.Default("Corrida");
        saved.Looks = Looks(null, "Legacy");
        var live = PresetSnapshot.CopyBoxes(saved.Boxes);
        Assert.False(PresetSnapshot.Modified(saved, live, saved.Looks.Copy()));

        // The order of the boxes does not count; a move far below a pixel neither.
        live.Reverse();
        live[0].X += 1e-9;
        Assert.False(PresetSnapshot.Modified(saved, live, saved.Looks.Copy()));

        var moved = PresetSnapshot.CopyBoxes(saved.Boxes);
        moved[0].X += 0.01;
        Assert.True(PresetSnapshot.Modified(saved, moved, saved.Looks.Copy()));

        var resized = PresetSnapshot.CopyBoxes(saved.Boxes);
        resized[1].Height += 0.01;
        Assert.True(PresetSnapshot.Modified(saved, resized, saved.Looks.Copy()));

        var more = PresetSnapshot.CopyBoxes(saved.Boxes);
        more.Add(Preset.Placement(BoxKind.Speedometer));
        Assert.True(PresetSnapshot.Modified(saved, more, saved.Looks.Copy()));

        var fewer = PresetSnapshot.CopyBoxes(saved.Boxes);
        fewer.RemoveAt(0);
        Assert.True(PresetSnapshot.Modified(saved, fewer, saved.Looks.Copy()));

        void Changed(Action<PresetLooks> change)
        {
            var looks = saved.Looks!.Copy();
            change(looks);
            Assert.True(PresetSnapshot.Modified(saved, PresetSnapshot.CopyBoxes(saved.Boxes), looks));
        }
        Changed(l => l.DeltaBar!.model = nameof(DeltaModel.TwoRulers));
        Changed(l => l.DeltaBar!.Box.fill = nameof(BoxFill.Box));
        Changed(l => l.Radar!.mapView = nameof(MapView.Follow));
        Changed(l => l.Boxes!.boxOpacity = 0.6f);
        Changed(l => l.Boxes!.SetBackground(BoxKind.Tunes, 0.1f));
        Changed(l => l.Options!.compassModel = nameof(CompassModel.Ring));
        Changed(l => l.Options!.SetImage(BoxKind.Image, "logo-1.png"));
        Changed(l => l.Speedometers![1] = "Painel");

        // A snapshot not migrated yet always differs.
        var bare = Preset.Default("Sem foto");
        Assert.True(PresetSnapshot.Modified(bare, PresetSnapshot.CopyBoxes(bare.Boxes), Looks()));
    }

    [Fact]
    public void ABoxsOwnOpacityChangedAndSetBackIsNotAChange()
    {
        // The review of 2026-12-14: each slider tick takes the box's entry out and adds it again at the end, so the
        // lists came back in another order and the preset stayed "alterado" with nothing changed on screen.
        var saved = Preset.Default("Corrida");
        saved.Looks = Looks((bar, radar, style, options) =>
        {
            style.SetBackground(BoxKind.Tunes, 0.8f);
            style.SetBackground(BoxKind.Radar, 0.5f);
            style.SetOwnOpacity(BoxKind.Tunes, 0.9f);
            style.SetOwnOpacity(BoxKind.Radar, 0.7f);
            style.SetPictureOpacity(BoxKind.Tunes, 0.4f);
            style.SetPictureOpacity(BoxKind.Radar, 0.6f);
        });
        var live = saved.Looks.Copy();
        live.Boxes!.SetBackground(BoxKind.Tunes, 0.3f);
        live.Boxes.SetBackground(BoxKind.Tunes, 0.8f);
        live.Boxes.SetOwnOpacity(BoxKind.Tunes, 0.6f);
        live.Boxes.SetOwnOpacity(BoxKind.Tunes, 0.9f);
        live.Boxes.SetPicture(BoxKind.Car, "logo-1.png");
        live.Boxes.SetPicture(BoxKind.Car, "");
        Assert.True(saved.Looks.Same(live));
        Assert.False(PresetSnapshot.Modified(saved, PresetSnapshot.CopyBoxes(saved.Boxes), live));
        Assert.Null(PresetSnapshot.DraftOnLeave(saved, saved.Boxes, live));
    }

    [Fact]
    public void TheAppWideOptionsAreNeitherComparedNorPutBack()
    {
        Assert.Equal(new[] { "slipSensitivity", "driftThreshold", "racesOffMeta" }, BoxOptions.AppWide);
        var saved = Preset.Default("Corrida");
        saved.Looks = Looks((bar, radar, style, options) =>
        {
            options.slipSensitivity = nameof(SlipSensitivity.High);
            options.driftThreshold = 25;
            options.racesOffMeta = true;
            options.tyres = nameof(TyresModel.Grid);
        });

        var live = Looks();
        live.Options!.tyres = nameof(TyresModel.Grid);
        Assert.False(PresetSnapshot.Modified(saved, PresetSnapshot.CopyBoxes(saved.Boxes), live));

        // Put on screen: the looks come, the app's own choices stay.
        var bar = new DeltaBarDesign();
        var radar = new GhostRadarDesign();
        var style = BoxStyle.Standard();
        var options = new BoxOptions { slipSensitivity = nameof(SlipSensitivity.Low), driftThreshold = 7, racesOffMeta = false };
        saved.Looks.ApplyTo(bar, radar, style, options);
        Assert.Equal(TyresModel.Grid, options.Tyres);
        Assert.Equal(SlipSensitivity.Low, options.SlipSensitivity);
        Assert.Equal(7, options.driftThreshold);
        Assert.False(options.racesOffMeta);
    }

    [Fact]
    public void PuttingASnapshotOnScreenChangesTheLiveObjectsInPlace()
    {
        var snapshot = Looks((bar, radar, style, options) =>
        {
            bar.model = nameof(DeltaModel.Marker);
            bar.Box.fill = nameof(BoxFill.Box);
            radar.model = nameof(RadarModel.Close);
            style.boxOpacity = 0.7f;
            style.SetOwnOpacity(BoxKind.Tunes, 0.9f);
            options.SetImage(BoxKind.Image, "logo-1.png");
        }, "Legacy", "Painel", "");

        var liveBar = new DeltaBarDesign();
        var liveRadar = new GhostRadarDesign();
        var liveStyle = BoxStyle.Standard();
        var liveOptions = new BoxOptions();
        var names = snapshot.ApplyTo(liveBar, liveRadar, liveStyle, liveOptions);

        Assert.Equal(new[] { "Legacy", "Painel", "" }, names);
        Assert.Equal(DeltaModel.Marker, liveBar.Model);
        Assert.Equal(BoxFill.Box, liveBar.Box.Fill);
        Assert.Equal(RadarModel.Close, liveRadar.Model);
        Assert.Equal(0.7f, liveStyle.boxOpacity);
        Assert.Equal(0.9f, liveStyle.OwnOpacityOf(BoxKind.Tunes));
        Assert.Equal("logo-1.png", liveOptions.ImageOf(BoxKind.Image));
        Assert.True(snapshot.Same(PresetLooks.Capture(liveBar, liveRadar, liveStyle, liveOptions, names)));

        // The live objects share nothing with the snapshot: changing them leaves it as it was.
        liveStyle.SetOwnOpacity(BoxKind.Tunes, 0.5f);
        liveOptions.images[0] = "";
        liveBar.Box.opacity = 0.05f;
        Assert.Equal(0.9f, snapshot.Boxes!.OwnOpacityOf(BoxKind.Tunes));
        Assert.Equal("logo-1.png", snapshot.Options!.ImageOf(BoxKind.Image));
        Assert.NotEqual(0.05f, snapshot.DeltaBar!.Box.opacity);
    }

    [Fact]
    public void ADeletedSpeedometerDesignFallsBackAndCountsAsTheDefault()
    {
        var looks = Looks(null, "Meu velocímetro", "", "Legacy");
        var mine = new[] { "Legacy" };
        bool Exists(string n) => mine.Contains(n, StringComparer.OrdinalIgnoreCase);
        var missing = looks.MissingSpeedometers(Exists);
        Assert.Equal((0, "Meu velocímetro"), Assert.Single(missing));

        // Compared by the design each name shows: a design gone and the default are the same one.
        string Shown(string n) => n.Length > 0 && Exists(n) ? n : "Default";
        var live = Looks(null, "", "", "LEGACY");
        Assert.True(looks.Same(live, Shown));
        Assert.False(looks.Same(live));
    }

    [Fact]
    public void ARenamedDesignIsFollowedBySnapshots()
    {
        var looks = Looks(null, "Rali (meu)", "Legacy", "rali (meu)");
        Assert.True(looks.RenameSpeedometer("Rali (meu)", "Rali noturno"));
        Assert.Equal(new[] { "Rali noturno", "Legacy", "Rali noturno" }, looks.Speedometers);
        Assert.False(looks.RenameSpeedometer("Outro", "Novo"));
    }

    [Fact]
    public void ChangesLeftOnAPresetAreKeptAsItsDraftAndComeBack()
    {
        var corrida = Preset.Default("Corrida");
        corrida.Looks = Looks(null, "Legacy");

        // Nothing changed: no draft, and coming back gives the snapshot.
        Assert.Null(PresetSnapshot.DraftOnLeave(corrida, PresetSnapshot.CopyBoxes(corrida.Boxes), corrida.Looks.Copy()));

        var liveBoxes = PresetSnapshot.CopyBoxes(corrida.Boxes);
        liveBoxes[0].Y = 0.5;
        var liveLooks = corrida.Looks.Copy();
        liveLooks.Options!.tyres = nameof(TyresModel.Grid);
        liveLooks.Speedometers![1] = "Painel";
        var draft = PresetSnapshot.DraftOnLeave(corrida, liveBoxes, liveLooks)!;
        Assert.NotNull(draft);
        Assert.Equal("Corrida", draft.Name);
        Assert.Equal("", draft.Hotkey);

        // The draft is a copy: what happens on screen after it does not change it.
        liveBoxes[0].Y = 0.9;
        liveLooks.Options.tyres = nameof(TyresModel.Car);
        Assert.Equal(0.5, draft.Boxes[0].Y);
        Assert.Equal(TyresModel.Grid, draft.Looks!.Options!.Tyres);

        // Kept in its file and given back, still marked changed; the saved snapshot untouched.
        var kept = Json.Read<Preset>(Json.Write(draft))!;
        var (boxes, looks) = PresetSnapshot.OnEnter(corrida, kept, Looks());
        Assert.Equal(0.5, boxes[0].Y);
        Assert.Equal(TyresModel.Grid, looks.Options!.Tyres);
        Assert.Equal("Painel", looks.Speedometers![1]);
        Assert.True(PresetSnapshot.Modified(corrida, boxes, looks));
        Assert.Equal(TyresModel.Car, corrida.Looks.Options!.Tyres);
        Assert.NotEqual(0.5, corrida.Boxes[0].Y);

        // Copies again: the setup on screen never shares the draft's lists.
        boxes[0].Y = 0.1;
        Assert.Equal(0.5, kept.Boxes[0].Y);

        // Without a draft (or with another preset's), the snapshot comes back, not changed.
        var (plain, plainLooks) = PresetSnapshot.OnEnter(corrida, null, Looks());
        Assert.False(PresetSnapshot.Modified(corrida, plain, plainLooks));
        var other = new Preset { Name = "Drift", Boxes = new List<BoxPlacement>(), Looks = Looks() };
        var (notMine, notMineLooks) = PresetSnapshot.OnEnter(corrida, other, Looks());
        Assert.False(PresetSnapshot.Modified(corrida, notMine, notMineLooks));

        // A preset not migrated yet takes the looks in use.
        var bare = Preset.Default("Sem foto");
        var inUse = Looks(null, "Legacy");
        var (_, bareLooks) = PresetSnapshot.OnEnter(bare, null, inUse);
        Assert.True(bareLooks.Same(inUse));
    }

    [Fact]
    public void APictureStaysWhileAnySnapshotOrDraftShowsIt()
    {
        PresetLooks WithPicture(string name) => Looks((bar, radar, style, options) => options.SetImage(BoxKind.Image3, name));
        var corrida = Preset.Default("Corrida");
        corrida.Looks = WithPicture("logo-a1.png");
        var drift = Preset.Default("Drift");
        drift.Looks = WithPicture("canal-b2.png");
        var draft = new Preset { Name = "Drift", Looks = WithPicture("tag-c3.png") };
        var bare = Preset.Default("Sem foto");

        var live = ImageBoxes.CleanNames(new[] { "", "", "", "live-d4.png" });
        var inUse = PresetSnapshot.ImagesInUse(live, new[] { corrida, drift, draft, bare, null });
        Assert.Equal(new[] { "canal-b2.png", "live-d4.png", "logo-a1.png", "tag-c3.png" }, inUse.OrderBy(n => n, StringComparer.Ordinal));
        Assert.True(ImageBoxes.InUse(inUse, "LOGO-A1.PNG"));

        // The live box lets go of its picture: kept while another preset still shows it, deleted when nothing does.
        var after = PresetSnapshot.ImagesInUse(ImageBoxes.CleanNames(null), new[] { corrida, drift, draft });
        Assert.True(ImageBoxes.InUse(after, "tag-c3.png"));
        Assert.True(ImageBoxes.InUse(after, "logo-a1.png"));
        Assert.False(ImageBoxes.InUse(after, "live-d4.png"));

        // A name the app does not give is never counted (nor ever opened or deleted).
        Assert.Empty(PresetSnapshot.ImagesInUse(new[] { "..\\settings.json" }, Array.Empty<Preset>()));
    }
}
