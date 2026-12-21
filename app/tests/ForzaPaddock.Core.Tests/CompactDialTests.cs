using ForzaPaddock.Core.Speedo;
using Xunit;

namespace ForzaPaddock.Core.Tests
{
    public class CompactDialTests
    {
        // The card's numbers: the ring's middle and top, the speed's line (SpeedoPainter.Compact).
        private static float Over(float start, float sweep, float size) =>
            CompactDial.RadiusOver(start, sweep, 150f, 36f, 16f + 110.5f * size, 278f - 45.5f * size);

        [Theory]
        [InlineData(0.4f)]
        [InlineData(1f)]
        [InlineData(SpeedoDesign.CompactSpeedSizeTo)]
        public void The_cards_own_arc_keeps_its_size_at_every_speed_size(float size) =>
            Assert.Equal(CompactDial.Radius, Over(140f, 260f, size));

        [Theory]
        [InlineData(100f, 340f)]
        [InlineData(90f, 360f)]
        [InlineData(-270f, 360f)]
        public void A_full_turn_clears_the_speed_under_it(float start, float sweep)
        {
            foreach (var size in new[] { 1f, 1.2f, SpeedoDesign.CompactSpeedSizeTo })
            {
                var radius = Over(start, sweep, size);
                Assert.InRange(radius, CompactDial.SmallestRadius + 0.1f, CompactDial.Radius - 0.1f);
                // Its lowest point over the figures, worked out by itself: the bottom, or where the figures end.
                var right = 16f + 110.5f * size;
                var lowest = right >= 150f ? 36f + radius * 2f : 36f + radius + (float)System.Math.Sqrt(radius * radius - (150f - right) * (150f - right));
                Assert.True(lowest <= 278f - 45.5f * size - 4f, size + ": " + lowest);
            }
        }

        [Fact]
        public void A_bigger_speed_never_gets_a_bigger_ring()
        {
            var last = float.MaxValue;
            for (var size = 0.4f; size <= SpeedoDesign.CompactSpeedSizeTo; size += 0.05f)
            {
                var radius = Over(100f, 340f, size);
                Assert.True(radius <= last + 0.01f);
                last = radius;
            }
        }

        [Fact]
        public void The_size_sliders_end_where_the_layout_stops_growing()
        {
            var compact = SpeedoStyles.Find("Compacto")!;
            Assert.Equal(SpeedoDesign.CompactSpeedSizeTo, compact.SpeedSizeTo);
            Assert.Equal(SpeedoDesign.CompactGearSizeTo, compact.GearSizeTo);
            var round = new SpeedoDesign { layout = nameof(SpeedoLayout.Dial) };
            Assert.Equal(2.5f, round.SpeedSizeTo);
            Assert.Equal(2.5f, round.GearSizeTo);
            // What the player kept for another layout stays in the design.
            var kept = new SpeedoDesign { layout = nameof(SpeedoLayout.Compact), speedSize = 2.5f, gearSize = 2.5f };
            kept.Clean();
            Assert.Equal(2.5f, kept.speedSize);
            Assert.Equal(2.5f, kept.gearSize);
        }
    }
}
