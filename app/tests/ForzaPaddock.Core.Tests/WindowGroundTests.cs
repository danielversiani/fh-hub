using ForzaPaddock.Core.Look;
using Xunit;

namespace ForzaPaddock.Core.Tests
{
    public class WindowGroundTests
    {
        [Fact]
        public void TextOnEveryGroundReads()
        {
            foreach (var name in AppLook.Grounds)
            {
                var ground = WindowGround.Of(name);
                Assert.Equal(name, ground.Name);
                Assert.True(WindowGround.Contrast(ground.Ink, ground.Back) >= 4.5, name + " ink");
                Assert.True(WindowGround.Contrast(ground.Muted, ground.Back) >= 4.5, name + " muted");
                Assert.Equal(name == "sand", ground.Light);
            }
            Assert.Equal("slate", WindowGround.Of("").Name);
        }

        [Theory]
        [InlineData("{}", "slate")]
        [InlineData("{\"ground\":\"warm\"}", "slate")]
        [InlineData("{\"ground\":\"sand\"}", "slate")]
        [InlineData("{\"ground\":\"black\"}", "black")]
        [InlineData("{\"ground\":\"\",\"blackBackground\":true}", "black")]
        [InlineData("{\"ground\":\"sand\",\"edition\":2}", "sand")]
        [InlineData("{\"ground\":\"nope\",\"edition\":2}", "slate")]
        public void AFileFromBeforeTheGlassMovesToTheSlateOnce(string file, string ground)
        {
            var look = Read(file);
            Assert.Equal(ground, look.ground);
            Assert.Equal(AppLook.GlassEdition, look.edition);
            // Another ground picked after that is kept.
            look.ground = "sand";
            Assert.Equal("sand", Read(Write(look)).ground);
        }

        private static AppLook Read(string file)
        {
            using (var s = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(file)))
            {
                var look = (AppLook)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(AppLook)).ReadObject(s)!;
                look.Clean();
                return look;
            }
        }

        private static string Write(AppLook look)
        {
            using (var s = new System.IO.MemoryStream())
            {
                new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(AppLook)).WriteObject(s, look);
                return System.Text.Encoding.UTF8.GetString(s.ToArray());
            }
        }

        [Fact]
        public void ContrastIsWcags()
        {
            Assert.Equal(21, WindowGround.Contrast(0xffffff, 0x000000), 3);
            Assert.Equal(1, WindowGround.Contrast(0x123456, 0x123456), 3);
        }

        [Fact]
        public void ReadableKeepsWhatReadsAndMovesWhatDoesNot()
        {
            Assert.Equal(0xcaff02, WindowGround.Readable(0xcaff02, 0x100f0e));
            foreach (var back in new[] { 0x100f0e, 0x181614, 0xb9ab9c, 0x000000 })
                foreach (var accent in new[] { 0x10109a, 0x400000, 0xcaff02, 0xff4d1f, 0x808080, 0xb9ab9c })
                    Assert.True(WindowGround.Contrast(WindowGround.Readable(accent, back), back) >= 4.5, back.ToString("x6") + " " + accent.ToString("x6"));
        }
    }
}
