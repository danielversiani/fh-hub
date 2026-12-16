using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>The player's pictures over the game (a player's suggestion, passed on by the owner on 2026-12-14).</summary>
public class ImageBoxesTests
{
    [Fact]
    public void ThePictureKindsComeLastAndAreTheSlotsInOrder()
    {
        // Presets, opacity lists and OBS links ("/box/image", "/box/image2"…) keep the names: never rename them.
        var names = Enum.GetNames(typeof(BoxKind)).ToList();
        var at = names.IndexOf("Speedometer3");
        Assert.Equal(new[] { "Image", "Image2", "Image3", "Image4" }, names.Skip(at + 1).ToArray());
        Assert.Equal(BoxKind.Image3, new BoxPlacement { Kind = "Image3" }.KindValue);

        Assert.Equal(4, ImageBoxes.Count);
        Assert.Equal(new[] { BoxKind.Image, BoxKind.Image2, BoxKind.Image3, BoxKind.Image4 }, ImageBoxes.Kinds);
        for (var slot = 0; slot < ImageBoxes.Count; slot++)
        {
            Assert.Equal(slot, ImageBoxes.SlotOf(ImageBoxes.KindOf(slot)));
            Assert.True(ImageBoxes.Is(ImageBoxes.KindOf(slot)));
        }
        foreach (var kind in Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>().Where(k => !ImageBoxes.Kinds.Contains(k)))
        {
            Assert.False(ImageBoxes.Is(kind));
            Assert.Equal(-1, ImageBoxes.SlotOf(kind));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageBoxes.KindOf(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ImageBoxes.KindOf(-1));
    }

    /// <summary>Two boxes do not cover each other (touching edges are fine).</summary>
    private static bool Apart(BoxPlacement a, BoxPlacement c)
    {
        const double edge = 1e-9;
        return a.X + a.Width <= c.X + edge || c.X + c.Width <= a.X + edge || a.Y + a.Height <= c.Y + edge || c.Y + c.Height <= a.Y + edge;
    }

    /// <summary>The game's list of the cars in a race ("Time Splits", top right), taken as wide as in SpeedoSlotsTests.</summary>
    private static readonly BoxPlacement TimeSplits = new BoxPlacement { Kind = "GameTimeSplits", X = 0.66, Y = 0, Width = 0.34, Height = 0.5 };

    [Fact]
    public void ThePicturesSitSmallOnScreenClearOfTheOtherBoxesAndOffByDefault()
    {
        var pictures = ImageBoxes.Kinds.Select(Preset.Placement).ToList();
        // Every other box's place: the default preset's, the HUD preset's, where each box goes when turned on, and the
        // game's list of the cars in a race.
        var others = Preset.Default("x").Boxes
                           .Concat(Preset.Hud("x").Boxes)
                           .Concat(Enum.GetValues(typeof(BoxKind)).Cast<BoxKind>().Where(k => !ImageBoxes.Is(k)).Select(Preset.Placement))
                           .ToList();
        others.Add(TimeSplits);
        // The extra speedometers' real height follows their design: the default one's at 16:9 and 21:9.
        var aspect = SpeedoStyles.BuiltIn[0].Aspect;
        foreach (var (w, h) in new[] { (1920, 1080), (2560, 1080), (3440, 1440) })
            foreach (var speedo in new[] { BoxKind.Speedometer2, BoxKind.Speedometer3 }.Select(Preset.Placement))
                others.Add(new BoxPlacement { Kind = speedo.Kind, X = speedo.X, Y = speedo.Y, Width = speedo.Width, Height = speedo.Width * w / h * aspect });
        for (var slot = 0; slot < ImageBoxes.Count; slot++)
        {
            var b = pictures[slot];
            Assert.Equal(ImageBoxes.KindOf(slot), b.KindValue);
            var copy = new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height };
            copy.Clamp();
            Assert.Equal((b.X, b.Y, b.Width, b.Height), (copy.X, copy.Y, copy.Width, copy.Height));
            foreach (var o in others.Concat(pictures.Where(p => p != b)))
                Assert.True(Apart(b, o), $"{b.Kind} overlaps {o.Kind}");
            // Small: under a tenth of the width and of the height.
            Assert.True(b.Width <= 0.1 && b.Height <= 0.1, $"{b.Kind} is not small");
            Assert.Null(Preset.Default("x").Find(ImageBoxes.KindOf(slot)));
            Assert.Null(Preset.Hud("x").Find(ImageBoxes.KindOf(slot)));
        }
        // Side by side, in slot order.
        for (var slot = 1; slot < ImageBoxes.Count; slot++)
        {
            Assert.Equal(pictures[0].Y, pictures[slot].Y);
            Assert.True(pictures[slot - 1].X + pictures[slot - 1].Width <= pictures[slot].X);
        }
    }

    [Fact]
    public void ThePicturesShowWhileDrivingLikeTheCompass()
    {
        var frames = new[]
        {
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 } },
            new Frame { Fresh = false, Packet = new Packet { IsRaceOn = true, CarOrdinal = 7 } },
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = false } },
            new Frame { Fresh = true, Packet = new Packet { IsRaceOn = true, CarOrdinal = 0 } },
            new Frame(),
        };
        foreach (var f in frames)
            foreach (var kind in ImageBoxes.Kinds)
                Assert.Equal(BoxRules.ShouldShow(BoxKind.Compass, f), BoxRules.ShouldShow(kind, f));
        Assert.True(BoxRules.ShouldShow(BoxKind.Image, frames[0]));
        Assert.False(BoxRules.ShouldShow(BoxKind.Image4, frames[2]));
    }

    [Fact]
    public void ThePicturesOptionsHaveDefaultsAndComeBackClean()
    {
        var fresh = new BoxOptions();
        Assert.Equal(new[] { "", "", "", "" }, fresh.images);
        Assert.Equal(new[] { false, false, false, false }, fresh.imageBackgrounds);
        foreach (var kind in ImageBoxes.Kinds)
        {
            Assert.Equal("", fresh.ImageOf(kind));
            Assert.False(fresh.ImageBackgroundOf(kind));
        }

        // A file from before the pictures: none, with no background.
        var old = Json.Read<BoxOptions>("{\"inputs\":\"Wheel\",\"padBackground\":true}")!;
        Assert.Equal("", old.ImageOf(BoxKind.Image2));
        old.Clean();
        Assert.Equal(new[] { "", "", "", "" }, old.images);
        Assert.Equal(new[] { false, false, false, false }, old.imageBackgrounds);
        Assert.True(old.padBackground);

        // Missing, short or long lists and names the app never gives (a folder, "..", capitals, another kind of file).
        var broken = Json.Read<BoxOptions>("{\"images\":null,\"imageBackgrounds\":[true]}")!;
        Assert.Equal("", broken.ImageOf(BoxKind.Image));
        Assert.True(broken.ImageBackgroundOf(BoxKind.Image));
        Assert.False(broken.ImageBackgroundOf(BoxKind.Image2));
        broken.Clean();
        Assert.Equal(new[] { "", "", "", "" }, broken.images);
        Assert.Equal(new[] { true, false, false, false }, broken.imageBackgrounds);
        broken.images = new[] { "..\\settings.json", "C:\\logo.png", "Logo.png", "logo.webp", "logo-1a2b3c4d.png", "extra-1.png" };
        Assert.Equal("", broken.ImageOf(BoxKind.Image));
        Assert.Equal("", broken.ImageOf(BoxKind.Image2));
        broken.Clean();
        Assert.Equal(new[] { "", "", "", "" }, broken.images);
        // A GIF is taken since 2026-12-14 (the owner: "seria ideal que elas aceitassem outros formatos como .gif também").
        broken.images = new[] { "", "", "", "logo-1a2b.gif" };
        broken.Clean();
        Assert.Equal("logo-1a2b.gif", broken.ImageOf(BoxKind.Image4));
        broken.images = new[] { "../logo.png", "logo..png", ".png", "a-1.jpeg" };
        broken.imageBackgrounds = new[] { false, false, true, true, true };
        broken.Clean();
        Assert.Equal(new[] { "", "", "", "a-1.jpeg" }, broken.images);
        Assert.Equal(new[] { false, false, true, true }, broken.imageBackgrounds);

        // Set box by box; any other box is left alone.
        var chosen = new BoxOptions();
        chosen.SetImage(BoxKind.Image2, "logo-1a2b3c4d.png");
        chosen.SetImage(BoxKind.Image4, "canal-9f8e7d6c.jpg");
        chosen.SetImage(BoxKind.Image3, "C:\\logo.png");
        chosen.SetImage(BoxKind.Compass, "logo-1a2b3c4d.png");
        chosen.SetImageBackground(BoxKind.Image4, true);
        chosen.SetImageBackground(BoxKind.Pad, true);
        Assert.Equal(new[] { "", "logo-1a2b3c4d.png", "", "canal-9f8e7d6c.jpg" }, chosen.images);
        Assert.Equal(new[] { false, false, false, true }, chosen.imageBackgrounds);
        Assert.Equal("", chosen.ImageOf(BoxKind.Compass));
        Assert.False(chosen.ImageBackgroundOf(BoxKind.Pad));
        Assert.False(chosen.padBackground);

        // Through the file and back.
        var back = Json.Read<BoxOptions>(Json.Write(chosen))!;
        back.Clean();
        Assert.Equal(chosen.images, back.images);
        Assert.Equal(chosen.imageBackgrounds, back.imageBackgrounds);
        Assert.Equal("logo-1a2b3c4d.png", back.ImageOf(BoxKind.Image2));
        Assert.True(back.ImageBackgroundOf(BoxKind.Image4));
    }

    [Fact]
    public void ACopyGetsAPlainUniqueNameAndShowsTheOriginalOne()
    {
        Assert.Equal("logo-da-equipe-1a2b3c4d.png", ImageBoxes.NameFor("C:\\Users\\x\\Logo da Equipe!.PNG", "1A2B3C4D"));
        Assert.Equal("canal-sao-joao-ff00.jpeg", ImageBoxes.NameFor("D:/fotos/Canal São João.jpeg", "ff00"));
        Assert.Equal("image-abc.bmp", ImageBoxes.NameFor("★★★.bmp", "abc"));
        Assert.Equal("image-abc.png", ImageBoxes.NameFor(".png", "abc"));
        Assert.Equal("v1-0-final-0123456789abcdef.jpg", ImageBoxes.NameFor("v1.0 -- final.jpg", "0123456789abcdef-and-more"));
        // A GIF, animated or not, since 2026-12-14.
        Assert.Equal("anim-abc.gif", ImageBoxes.NameFor("Anim.GIF", "abc"));
        Assert.True(ImageBoxes.IsSafeName("anim-abc.gif"));
        // Not a picture the app reads (GDI+ knows no WebP), no extension, or no mark: no name.
        Assert.Null(ImageBoxes.NameFor("logo.webp", "abc"));
        Assert.Null(ImageBoxes.NameFor("logo.apng", "abc"));
        Assert.Null(ImageBoxes.NameFor("logo", "abc"));
        Assert.Null(ImageBoxes.NameFor("logo.png", "!!"));

        // Every name given is one the settings keep, and never too long.
        var made = ImageBoxes.NameFor(new string('x', 300) + ".png", "1a2b3c4d")!;
        Assert.True(ImageBoxes.IsSafeName(made));
        Assert.True(made.Length <= ImageBoxes.MaxNameLength);
        Assert.Equal(new string('x', ImageBoxes.MaxStem) + "-1a2b3c4d.png", made);
        foreach (var name in new[] { "logo-da-equipe-1a2b3c4d.png", "canal-sao-joao-ff00.jpeg", "image-abc.bmp" })
            Assert.True(ImageBoxes.IsSafeName(name), name);

        // The name the player knows: without the mark.
        Assert.Equal("logo-da-equipe.png", ImageBoxes.ShownName("logo-da-equipe-1a2b3c4d.png"));
        Assert.Equal("image.bmp", ImageBoxes.ShownName("image-abc.bmp"));
        Assert.Equal("plain.png", ImageBoxes.ShownName("plain.png"));

        // A copy another box still shows is kept.
        Assert.True(ImageBoxes.InUse(new[] { "", "logo-1a2b3c4d.png", "", "" }, "logo-1a2b3c4d.png"));
        Assert.False(ImageBoxes.InUse(new[] { "", "", "", "" }, "logo-1a2b3c4d.png"));
        Assert.False(ImageBoxes.InUse(null, "logo-1a2b3c4d.png"));
    }

    [Fact]
    public void APictureFitsWholeInTheMiddleAndBigOnesAreKeptSmaller()
    {
        // A wide picture in a tall box: as wide as the box, in the middle of its height.
        var (x, y, w, h) = ImageBoxes.Fit(200f, 100f, 10f, 20f, 100f, 300f);
        Assert.Equal((10f, 145f, 100f, 50f), (x, y, w, h));
        // A small square picture in a wide box: as tall as the box (made bigger), in the middle of its width.
        (x, y, w, h) = ImageBoxes.Fit(32f, 32f, 0f, 0f, 240f, 120f);
        Assert.Equal((60f, 0f, 120f, 120f), (x, y, w, h));
        // No size, nothing drawn.
        Assert.Equal(0f, ImageBoxes.Fit(0f, 10f, 0f, 0f, 100f, 100f).width);
        Assert.Equal(0f, ImageBoxes.Fit(10f, 10f, 0f, 0f, 0f, 100f).height);

        Assert.Equal((512, 512), ImageBoxes.Kept(512, 512));
        Assert.Equal((2048, 2048), ImageBoxes.Kept(2048, 2048));
        Assert.Equal((2048, 512), ImageBoxes.Kept(4096, 1024));
        Assert.Equal((1229, 2048), ImageBoxes.Kept(3000, 5000));
        Assert.Equal((2048, 1), ImageBoxes.Kept(10000, 2));
    }

    [Fact]
    public void OnlyPicturesOfAReadableSizeAreTaken()
    {
        // By the file's first bytes, whatever its name.
        Assert.Equal(".png", ImageBoxes.FileKindOf(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 }));
        Assert.Equal(".jpg", ImageBoxes.FileKindOf(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
        Assert.Equal(".bmp", ImageBoxes.FileKindOf(new byte[] { 0x42, 0x4D, 0x00, 0x00 }));
        // Both kinds of GIF since 2026-12-14; a "GIF" with another version is not one.
        Assert.Equal(".gif", ImageBoxes.FileKindOf(System.Text.Encoding.ASCII.GetBytes("GIF89a....")));
        Assert.Equal(".gif", ImageBoxes.FileKindOf(System.Text.Encoding.ASCII.GetBytes("GIF87a....")));
        Assert.Null(ImageBoxes.FileKindOf(System.Text.Encoding.ASCII.GetBytes("GIF90a....")));
        Assert.Null(ImageBoxes.FileKindOf(System.Text.Encoding.ASCII.GetBytes("GIF8")));
        // A WebP, a TIFF, an icon and a Windows metafile renamed; too few bytes; none.
        Assert.Null(ImageBoxes.FileKindOf(System.Text.Encoding.ASCII.GetBytes("RIFF....WEBPVP8 ")));
        Assert.Null(ImageBoxes.FileKindOf(new byte[] { 0x49, 0x49, 0x2A, 0x00 }));
        Assert.Null(ImageBoxes.FileKindOf(new byte[] { 0x00, 0x00, 0x01, 0x00 }));
        Assert.Null(ImageBoxes.FileKindOf(new byte[] { 0x01, 0x00, 0x00, 0x00, 0x6C, 0x00, 0x00, 0x00 }));
        Assert.Null(ImageBoxes.FileKindOf(new byte[] { 0x89, 0x50, 0x4E }));
        Assert.Null(ImageBoxes.FileKindOf(Array.Empty<byte>()));
        Assert.Null(ImageBoxes.FileKindOf(null));

        // A phone's photo passes, a 48-megapixel one too; a panorama, a huge picture or a long strip does not.
        Assert.False(ImageBoxes.TooManyPixels(4032, 3024));
        Assert.False(ImageBoxes.TooManyPixels(8000, 6000));
        Assert.True(ImageBoxes.TooManyPixels(12000, 9000));
        Assert.True(ImageBoxes.TooManyPixels(30000, 30000));
        Assert.False(ImageBoxes.TooManyPixels(ImageBoxes.MaxPixelSide, 100));
        Assert.True(ImageBoxes.TooManyPixels(ImageBoxes.MaxPixelSide + 1, 100));
        Assert.True(ImageBoxes.TooManyPixels(100, ImageBoxes.MaxPixelSide + 1));
    }
}
