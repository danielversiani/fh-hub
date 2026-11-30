using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

public class PacketTests
{
    [Fact]
    public void ReadsFieldsAtTheHorizonOffsets()
    {
        var b = new byte[Packet.Length];
        BitConverter.GetBytes(1).CopyTo(b, 0);
        BitConverter.GetBytes(247).CopyTo(b, 212);
        BitConverter.GetBytes(4).CopyTo(b, 216);
        BitConverter.GetBytes(812).CopyTo(b, 220);
        BitConverter.GetBytes(50f).CopyTo(b, 256);
        BitConverter.GetBytes(212f).CopyTo(b, 268);
        BitConverter.GetBytes(61.5f).CopyTo(b, 308);
        BitConverter.GetBytes((ushort)2).CopyTo(b, 312);
        b[315] = 255;
        b[316] = 51;
        b[319] = 0;
        b[320] = unchecked((byte)(sbyte)-127);

        var p = Packet.Parse(b, b.Length)!;

        Assert.True(p.IsRaceOn);
        Assert.Equal(247, p.CarOrdinal);
        Assert.Equal("S1", Packet.ClassName(p.CarClass));
        Assert.Equal(812, p.CarPerformanceIndex);
        Assert.Equal(180f, p.SpeedKmh, 3);
        Assert.Equal(100f, p.TireTempC.FrontLeft, 3);
        Assert.Equal(61.5f, p.CurrentRaceTime);
        Assert.Equal(2, p.LapNumber);
        Assert.Equal(1f, p.Throttle01);
        Assert.Equal(0.2f, p.Brake01, 3);
        Assert.Equal("R", Packet.GearName(p.Gear));
        Assert.Equal(-1f, p.Steer01);
    }

    [Fact]
    public void RoundTripsThroughBytes()
    {
        var original = SyntheticDrive.Event(1).Skip(500).First();
        var copy = Packet.Parse(original.ToBytes(), Packet.Length)!;

        Assert.Equal(original.PositionX, copy.PositionX);
        Assert.Equal(original.DistanceTraveled, copy.DistanceTraveled);
        Assert.Equal(original.TireCombinedSlip.RearLeft, copy.TireCombinedSlip.RearLeft);
        Assert.Equal(original.Steer, copy.Steer);
        Assert.Equal(original.TimestampMs, copy.TimestampMs);
    }

    [Theory]
    [InlineData(232)]
    [InlineData(311)]
    [InlineData(331)]
    public void RejectsOtherFormats(int length)
    {
        Assert.Null(Packet.Parse(new byte[400], length));
    }

    [Fact]
    public void MenusCarryNoCar()
    {
        Assert.False(SyntheticDrive.Menu(10).HasCar);
        Assert.False(new Packet { IsRaceOn = true, CarOrdinal = 3 }.InTimedEvent);
        // Free roam: the race time may run, the lap clock does not.
        Assert.False(new Packet { IsRaceOn = true, CarOrdinal = 3, CurrentRaceTime = 812f }.InTimedEvent);
        Assert.True(new Packet { IsRaceOn = true, CarOrdinal = 3, CurrentLap = 0.5f }.InTimedEvent);
    }
}
