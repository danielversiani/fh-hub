using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Animated GIFs and a background picture for every box (the owner, 2026-12-14: ".gif também, pra quem quiser colocar
/// alguma logo com animação", "pode entrar como fundo de um overlay com transparência configurável"): the frames' timing,
/// the memory they may take, where a background picture goes in its box, and how it is kept with the box's style.
/// </summary>
public class BoxPictureTests
{
    [Fact]
    public void AFramesDelayFollowsTheFileLikeABrowser()
    {
        // 0 and 1 hundredth mean "as the viewer likes" in old GIFs: 100 ms, as browsers show them. From 2 on, the file's.
        Assert.Equal(100, PictureMotion.DelayOf(0));
        Assert.Equal(100, PictureMotion.DelayOf(1));
        Assert.Equal(20, PictureMotion.DelayOf(2));
        Assert.Equal(70, PictureMotion.DelayOf(7));
        Assert.Equal(655_350, PictureMotion.DelayOf(65535));
        Assert.Equal(100, PictureMotion.DelayOf(-5));

        // One 4-byte number per frame, low byte first; a frame the property misses gets the slow default.
        var value = new byte[] { 5, 0, 0, 0, 0, 0, 0, 0, 0x2C, 0x01, 0, 0 };
        Assert.Equal(new[] { 50, 100, 3000, 100 }, PictureMotion.Delays(value, 4));
        Assert.Equal(new[] { 100, 100 }, PictureMotion.Delays(null, 2));
        Assert.Empty(PictureMotion.Delays(value, 0));
        Assert.Equal(3250, PictureMotion.Duration(PictureMotion.Delays(value, 4)));
    }

    [Fact]
    public void TheFrameShownLoopsForeverAndChangesAtMostThirtyTimesASecond()
    {
        var delays = new[] { 100, 50, 250 };
        Assert.Equal(0, PictureMotion.FrameAt(delays, 0));
        Assert.Equal(0, PictureMotion.FrameAt(delays, 99));
        Assert.Equal(1, PictureMotion.FrameAt(delays, 100));
        Assert.Equal(1, PictureMotion.FrameAt(delays, 149));
        Assert.Equal(2, PictureMotion.FrameAt(delays, 150));
        Assert.Equal(2, PictureMotion.FrameAt(delays, 399));
        // Round after round, whatever loop count the file gives.
        Assert.Equal(0, PictureMotion.FrameAt(delays, 400));
        Assert.Equal(1, PictureMotion.FrameAt(delays, 400 * 1000 + 120));
        // A still picture, or one with no time, is its first frame.
        Assert.Equal(0, PictureMotion.FrameAt(new[] { 100 }, 5000));
        Assert.Equal(0, PictureMotion.FrameAt(null, 5000));
        Assert.Equal(0, PictureMotion.FrameAt(new[] { 0, 0 }, 5000));

        // The clock a frame is picked by moves in 33 ms steps: a 20 ms GIF changes frame at most 30 times a second.
        Assert.Equal(33, PictureMotion.StepMs);
        Assert.Equal(0, PictureMotion.Paced(32));
        Assert.Equal(33, PictureMotion.Paced(33));
        Assert.Equal(990, PictureMotion.Paced(1000));
        Assert.Equal(0, PictureMotion.Paced(-10));
        var fast = Enumerable.Repeat(20, 50).ToArray();
        var changes = 0;
        var last = PictureMotion.FrameAt(fast, PictureMotion.Paced(0));
        for (var ms = 1; ms <= 1000; ms++)
        {
            var frame = PictureMotion.FrameAt(fast, PictureMotion.Paced(ms));
            if (frame != last) changes++;
            last = frame;
        }
        Assert.InRange(changes, 29, 30);
    }

    [Fact]
    public void AnAnimationTooBigForMemoryIsKeptSmallerOrShowsItsFirstFrame()
    {
        // A small logo: as it is.
        Assert.Equal((200, 100), PictureMotion.KeptAnimated(200, 100, 60));
        // A big one shrunk to the longest side kept, as a still picture would be.
        Assert.Equal((2048, 1024), ImageBoxes.Kept(4096, 2048));
        // Too many frames: the first frame only.
        Assert.Null(PictureMotion.KeptAnimated(64, 64, PictureMotion.MaxFrames + 1));
        Assert.NotNull(PictureMotion.KeptAnimated(64, 64, PictureMotion.MaxFrames));
        // 300 frames of 1024 × 512 do not fit 96 MB: kept smaller, its shape kept, within the budget.
        var kept = PictureMotion.KeptAnimated(1024, 512, 300)!.Value;
        Assert.True(PictureMotion.Bytes(300, kept.width, kept.height) <= PictureMotion.MaxKeptBytes);
        Assert.True(kept.width < 1024);
        Assert.InRange(kept.width / (double)kept.height, 1.98, 2.02);
        // The biggest picture taken, with the most frames: still about 289 px on its longest side.
        var huge = PictureMotion.KeptAnimated(16000, 16000, PictureMotion.MaxFrames)!.Value;
        Assert.InRange(huge.width, 280, 290);
        Assert.True(PictureMotion.Bytes(PictureMotion.MaxFrames, huge.width, huge.height) <= PictureMotion.MaxKeptBytes);
        Assert.Null(PictureMotion.KeptAnimated(0, 10, 2));

        // Read whole, or its first frame only, and why.
        Assert.Equal("", PictureMotion.StillReason(480, 270, 120));
        Assert.Equal("frames", PictureMotion.StillReason(16, 16, 301));
        Assert.Equal("pixels", PictureMotion.StillReason(1920, 1080, 200));
        Assert.Equal("", PictureMotion.StillReason(910, 910, 300));

        // At one box's size: 48 MB of frames.
        Assert.True(PictureMotion.FitsSize(100, 300, 200));
        Assert.False(PictureMotion.FitsSize(300, 400, 400));
        Assert.Equal(48L * 1024 * 1024, PictureMotion.MaxSizeBytes);

        // The budgets hold what they promise: a box's biggest size within all the sizes made, the biggest animation read
        // within all the pictures read, with room for others.
        Assert.True(PictureMotion.MaxSizeBytes * 4 <= PictureMotion.MaxMadeBytes);
        Assert.True(PictureMotion.MaxKeptBytes * 2 <= PictureMotion.MaxReadBytes);
        Assert.True(PictureMotion.Bytes(1, ImageBoxes.MaxSide, ImageBoxes.MaxSide) <= PictureMotion.MaxKeptBytes);
    }

    [Fact]
    public void ABackgroundPictureStretchesCoversFitsOrRepeats()
    {
        // A wide picture in a tall box.
        Assert.Equal((0f, 0f, 100f, 300f), BackgroundFit.Place(200f, 100f, 100f, 300f, PictureFill.Stretch));
        Assert.Equal((-250f, 0f, 600f, 300f), BackgroundFit.Place(200f, 100f, 100f, 300f, PictureFill.Cover));
        Assert.Equal((0f, 125f, 100f, 50f), BackgroundFit.Place(200f, 100f, 100f, 300f, PictureFill.Contain));
        Assert.Equal((0f, 0f, 200f, 100f), BackgroundFit.Place(200f, 100f, 100f, 300f, PictureFill.Tile));
        // A small square in a wide box: covering cuts its top and bottom, fitting leaves room on its sides.
        Assert.Equal((0f, -60f, 240f, 240f), BackgroundFit.Place(32f, 32f, 240f, 120f, PictureFill.Cover));
        Assert.Equal((60f, 0f, 120f, 120f), BackgroundFit.Place(32f, 32f, 240f, 120f, PictureFill.Contain));
        // Covering always covers the whole box; fitting always stays inside it.
        foreach (var (pw, ph, aw, ah) in new[] { (640f, 480f, 300f, 90f), (90f, 400f, 300f, 300f), (1f, 1f, 7f, 3f) })
        {
            var cover = BackgroundFit.Place(pw, ph, aw, ah, PictureFill.Cover);
            Assert.True(cover.x <= 0.001f && cover.y <= 0.001f && cover.x + cover.width >= aw - 0.001f && cover.y + cover.height >= ah - 0.001f);
            var contain = BackgroundFit.Place(pw, ph, aw, ah, PictureFill.Contain);
            Assert.True(contain.x >= -0.001f && contain.y >= -0.001f && contain.x + contain.width <= aw + 0.001f && contain.y + contain.height <= ah + 0.001f);
            Assert.InRange(cover.width / cover.height, pw / ph * 0.999f, pw / ph * 1.001f);
            Assert.InRange(contain.width / contain.height, pw / ph * 0.999f, pw / ph * 1.001f);
        }
        // No size, nothing drawn.
        Assert.Equal(0f, BackgroundFit.Place(0f, 10f, 100f, 100f, PictureFill.Cover).width);
        Assert.Equal(0f, BackgroundFit.Place(10f, 10f, 100f, 0f, PictureFill.Tile).height);
    }

    [Fact]
    public void EachBoxKeepsItsOwnBackgroundPictureWithTheBoxesStyle()
    {
        var style = BoxStyle.Standard();
        Assert.Null(style.PictureOf(BoxKind.Tunes));
        Assert.Same(style, style.ForBox(BoxKind.Tunes));
        Assert.Null(style.ForBox(BoxKind.Tunes).Picture);

        style.SetPicture(BoxKind.Tunes, "logo-a1.gif");
        style.SetPictureOpacity(BoxKind.Tunes, 0.4f);
        style.SetPictureFill(BoxKind.Tunes, PictureFill.Tile);
        style.SetPicture(BoxKind.Speedometer2, "carbono-b2.png");
        // A name the app never gives is none.
        style.SetPicture(BoxKind.Radar, "..\\settings.json");
        var tunes = style.PictureShown(BoxKind.Tunes)!;
        Assert.Equal(("logo-a1.gif", 0.4f, PictureFill.Tile), (tunes.image, tunes.Opacity, tunes.Fill));
        Assert.Null(style.PictureShown(BoxKind.Radar));
        Assert.Null(style.PictureShown(BoxKind.Car));
        // The defaults: the picture as it is, covering the box.
        var speedo = style.PictureShown(BoxKind.Speedometer2)!;
        Assert.Equal((1f, PictureFill.Cover), (speedo.Opacity, speedo.Fill));

        // Drawn with it: the light copy a box is drawn with carries its picture, the others none.
        var drawn = style.ForBox(BoxKind.Tunes);
        Assert.NotSame(style, drawn);
        Assert.Same(tunes, drawn.Picture);
        Assert.Same(drawn, drawn.ForBox(BoxKind.Tunes));
        Assert.Null(drawn.ForBox(BoxKind.Car).Picture);
        Assert.Null(style.Picture);
        Assert.Equal(new[] { "carbono-b2.png", "logo-a1.gif" }, style.Images.OrderBy(n => n, StringComparer.Ordinal));

        // Taking the picture out keeps how it fills the box and its opacity, for the next one.
        style.SetPicture(BoxKind.Tunes, "");
        Assert.Null(style.PictureShown(BoxKind.Tunes));
        Assert.Equal(PictureFill.Tile, style.PictureOf(BoxKind.Tunes)!.Fill);
        Assert.Equal(new[] { "carbono-b2.png" }, style.Images);

        // Through the file and back, and copies that share nothing.
        var back = Json.Read<BoxStyle>(Json.Write(style))!;
        back.Clean();
        Assert.Equal("carbono-b2.png", back.PictureShown(BoxKind.Speedometer2)!.image);
        Assert.Equal(0.4f, back.PictureOf(BoxKind.Tunes)!.Opacity);
        var copy = style.Copy();
        copy.SetPicture(BoxKind.Speedometer2, "outra-c3.png");
        Assert.Equal("carbono-b2.png", style.PictureShown(BoxKind.Speedometer2)!.image);
    }

    [Fact]
    public void BackgroundPicturesComeBackCleanFromAnyFile()
    {
        // A file from before the pictures: none.
        var old = Json.Read<BoxStyle>("{\"fill\":\"Box\",\"opacity\":0.5}")!;
        old.Clean();
        Assert.Null(old.ownPicture);

        // Unknown boxes, names the app never gives, broken numbers and fills, a box twice (the last counts), entries
        // that say nothing.
        var broken = Json.Read<BoxStyle>("{\"ownPicture\":[" +
                                         "{\"box\":\"Nope\",\"image\":\"a-1.png\"}," +
                                         "{\"box\":\"Car\",\"image\":\"C:\\\\x.png\",\"opacity\":7,\"fill\":\"Zoom\"}," +
                                         "{\"box\":\"Compass\",\"image\":\"..\\\\x.png\",\"opacity\":0.3}," +
                                         "{\"box\":\"Tyres\",\"image\":\"a-1.png\"}," +
                                         "{\"box\":\"Tyres\",\"image\":\"b-2.gif\",\"opacity\":-1,\"fill\":\"Contain\"}," +
                                         "{\"box\":\"Slip\"}," +
                                         "{\"box\":\"Races\",\"image\":null,\"fill\":\"tile\"}," +
                                         "null]}")!;
        broken.Clean();
        Assert.Equal(new[] { "Compass", "Tyres" }, broken.ownPicture!.Select(p => p.box));
        // No picture, but an opacity of its own: kept for the next picture.
        var compass = broken.PictureOf(BoxKind.Compass)!;
        Assert.Equal(("", 0.3f, PictureFill.Cover), (compass.image, compass.opacity, compass.Fill));
        // No picture, the opacity clamped to the default and an unknown fill: nothing left to say, so it goes.
        Assert.Null(broken.PictureOf(BoxKind.Car));
        var tyres = broken.PictureShown(BoxKind.Tyres)!;
        Assert.Equal(("b-2.gif", 0f, PictureFill.Contain), (tyres.image, tyres.opacity, tyres.Fill));
        // A fill written with other capitals is not one.
        Assert.Null(broken.PictureOf(BoxKind.Races));
        Assert.Equal(new[] { "b-2.gif" }, broken.Images);

        // A NaN opacity is the default.
        var nan = BoxStyle.Standard();
        nan.SetPicture(BoxKind.Laps, "x-1.png");
        nan.PictureOf(BoxKind.Laps)!.opacity = float.NaN;
        Assert.Equal(1f, nan.PictureOf(BoxKind.Laps)!.Opacity);
        nan.Clean();
        Assert.Equal(1f, nan.PictureOf(BoxKind.Laps)!.opacity);
    }

    [Fact]
    public void ABackgroundPictureIsPartOfThePresetsSnapshotAndKeptWhileShown()
    {
        PresetLooks With(Action<DeltaBarDesign, BoxStyle, BoxOptions> change)
        {
            var bar = new DeltaBarDesign();
            var style = BoxStyle.Standard();
            var options = new BoxOptions();
            change(bar, style, options);
            return PresetLooks.Capture(bar, new GhostRadarDesign(), style, options, Array.Empty<string>());
        }

        var plain = With((bar, style, options) => { });
        var pictured = With((bar, style, options) =>
        {
            style.SetPicture(BoxKind.Tunes, "fundo-a1.gif");
            bar.Box.SetPicture(BoxKind.Delta, "faixa-b2.png");
            options.SetImage(BoxKind.Image, "logo-c3.png");
        });
        // Another picture, opacity or fill is another look: the preset is "alterado".
        Assert.False(plain.Same(pictured));
        var fainter = With((bar, style, options) =>
        {
            style.SetPicture(BoxKind.Tunes, "fundo-a1.gif");
            bar.Box.SetPicture(BoxKind.Delta, "faixa-b2.png");
            options.SetImage(BoxKind.Image, "logo-c3.png");
            style.SetPictureOpacity(BoxKind.Tunes, 0.5f);
        });
        Assert.False(pictured.Same(fainter));
        Assert.True(pictured.Same(pictured.Copy()));
        Assert.True(Json.Read<PresetLooks>(Json.Write(pictured))!.Same(pictured));

        // Every picture of the snapshot: the picture box's, the box's background's and the delta bar's.
        Assert.Equal(new[] { "faixa-b2.png", "fundo-a1.gif", "logo-c3.png" }, pictured.Images.OrderBy(n => n, StringComparer.Ordinal));

        // On screen too, however many: more than the four picture boxes.
        var live = new[] { "a-1.png", "b-2.png", "c-3.png", "d-4.png", "e-5.gif", "..\\x.png", "" };
        var inUse = PresetSnapshot.ImagesInUse(live, Array.Empty<Preset>());
        Assert.Equal(new[] { "a-1.png", "b-2.png", "c-3.png", "d-4.png", "e-5.gif" }, inUse.OrderBy(n => n, StringComparer.Ordinal));
        var preset = Preset.Default("Corrida");
        preset.Looks = pictured;
        Assert.True(ImageBoxes.InUse(PresetSnapshot.ImagesInUse(null, new[] { preset }), "faixa-b2.png"));
    }
}
