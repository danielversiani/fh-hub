using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Look;
using Xunit;

namespace ForzaPaddock.Core.Tests
{
    /// <summary>The player's own colours of the window (2026-12-22): whatever is picked, the texts read.</summary>
    public class WindowCardsTests
    {
        private static readonly string[] Colours =
        {
            "#000000", "#ffffff", "#808080", "#7a7a7a", "#ff0000", "#00ff00", "#0000ff", "#ffd400", "#5a1f2e", "#f4f4f0", "#1b2125", "#ff71ce", "#465154",
        };

        private static AppLook Read(string file)
        {
            using (var s = new MemoryStream(Encoding.UTF8.GetBytes(file)))
            {
                var look = (AppLook)new DataContractJsonSerializer(typeof(AppLook)).ReadObject(s)!;
                look.Clean();
                return look;
            }
        }

        [Fact]
        public void TheApprovedCardsStayToTheLetter()
        {
            var look = new AppLook();
            look.Clean();
            var cards = WindowCards.Of(look, WindowGround.From(look));
            Assert.Equal(255, cards.Alpha);
            Assert.False(cards.Light);
            Assert.Equal(0x20272c, cards.Top);
            Assert.Equal(0x151a1e, cards.Foot);
            Assert.Equal(0x1b2125, cards.Surface);
            Assert.Equal(0xf3f6f5, cards.Text);
            var black = new AppLook { ground = "black" };
            Assert.Equal(0x100f0e, WindowCards.Of(black, WindowGround.From(black)).Surface);
        }

        [Fact]
        public void LabelsReadOnGlassOfAnyColourAndTone()
        {
            foreach (var colour in Colours)
                foreach (var tone in new[] { "", "dark", "light" })
                {
                    var look = new AppLook { ground = AppLook.CustomGround, groundColour = colour, glassTone = tone };
                    look.Clean();
                    var ground = WindowGround.From(look);
                    Assert.Equal(AppLook.CustomGround, ground.Name);
                    if (tone.Length > 0) Assert.Equal(tone == "light", ground.Light);
                    var worst = ground.Light ? ground.FrostLow : ground.FrostHigh;
                    Assert.True(WindowGround.Contrast(ground.Muted, worst) >= WindowGround.TextContrast, colour + " " + tone);
                    Assert.True(WindowGround.Contrast(ground.Ink, worst) >= WindowGround.TextContrast, colour + " " + tone);
                }
        }

        [Fact]
        public void ReadyGroundsTakeTheOtherTone()
        {
            foreach (var name in AppLook.Grounds)
                foreach (var tone in new[] { "dark", "light" })
                {
                    var ground = WindowGround.From(new AppLook { ground = name, glassTone = tone });
                    Assert.Equal(tone == "light", ground.Light);
                    Assert.True(WindowGround.Contrast(ground.Muted, ground.Back) >= WindowGround.TextContrast, name + " " + tone);
                }
        }

        [Fact]
        public void TextsReadOnCardsOfAnyColourAndGlass()
        {
            var wrong = new List<string>();
            foreach (var back in Colours)
                foreach (var tone in new[] { "dark", "light" })
                {
                    var look = new AppLook { ground = AppLook.CustomGround, groundColour = back, glassTone = tone };
                    var ground = WindowGround.From(look);
                    foreach (var colour in Colours)
                        for (var glass = 0; glass <= 100; glass += 20)
                        {
                            look.cardColour = colour;
                            look.cardGlass = glass;
                            var c = WindowCards.Of(look, ground);
                            foreach (var behind in new[] { ground.FrostLow, ground.FrostHigh })
                                foreach (var end in new[] { c.Top, c.Foot })
                                {
                                    var seen = WindowGround.Mix(behind, end, c.Alpha / 255.0);
                                    // The rounding of the alpha takes a hair.
                                    foreach (var text in new[] { c.Text, c.TextSoft, c.Muted, c.Faint })
                                        if (WindowGround.Contrast(text, seen) < WindowGround.TextContrast - 0.1) wrong.Add(back + " " + tone + " " + colour + " " + glass);
                                }
                            Assert.NotEqual(ground.Back, c.Surface);
                            Assert.True(WindowGround.Contrast(c.KeyText, c.KeyTop) >= WindowGround.TextContrast);
                        }
                }
            Assert.Empty(wrong);
        }

        [Fact]
        public void MoreGlassIsNeverMoreSolid()
        {
            var look = new AppLook();
            var ground = WindowGround.From(look);
            var last = 256;
            for (var glass = 0; glass <= 100; glass += 10)
            {
                look.cardGlass = glass;
                var alpha = WindowCards.Of(look, ground).Alpha;
                Assert.True(alpha <= last);
                last = alpha;
            }
            Assert.True(last < 120);
        }

        [Theory]
        [InlineData("{}", 100)]
        [InlineData("{\"glow\":true}", 100)]
        [InlineData("{\"glow\":false}", 0)]
        [InlineData("{\"glow\":true,\"glowStrength\":40}", 40)]
        [InlineData("{\"glow\":true,\"glowStrength\":900}", 160)]
        public void TheGlowKeepsWhatAFileSaid(string file, int strength)
        {
            var look = Read(file);
            Assert.Equal(strength, look.glowStrength);
            Assert.Equal(strength > 0, look.glow);
        }

        [Fact]
        public void AHandWrittenFileComesBackUsable()
        {
            var look = Read("{\"edition\":2,\"ground\":\"custom\",\"groundColour\":\"nope\",\"cardColour\":\"x\",\"cardGlass\":400,\"glassTone\":\"pink\"}");
            Assert.NotEqual(AppLook.CustomGround, look.ground);
            Assert.Equal("", look.groundColour);
            Assert.Equal("", look.cardColour);
            Assert.Equal(100, look.cardGlass);
            Assert.Equal("", look.glassTone);
        }
    }
}
