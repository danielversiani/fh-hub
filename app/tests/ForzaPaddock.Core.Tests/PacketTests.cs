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

    [Fact]
    public void ReadsTheHorizonBytesAndTheDrivingLine()
    {
        // FH6's own fields (2026-12-15): the car's group and the smashable objects at 232–243, the driving line and the
        // AI's braking at 321–322 (signed bytes).
        var original = SyntheticDrive.Event(1).Skip(500).First();
        original.CarGroup = 21;
        original.SmashableVelDiff = 0.8125f;
        original.SmashableMass = 0.05f;
        original.NormalizedDrivingLine = -127;
        original.NormalizedAIBrakeDifference = 42;
        var bytes = original.ToBytes();
        Assert.Equal(21, BitConverter.ToInt32(bytes, 232));
        Assert.Equal(0.8125f, BitConverter.ToSingle(bytes, 236));
        Assert.Equal(0.05f, BitConverter.ToSingle(bytes, 240));
        Assert.Equal(0x81, bytes[321]);
        Assert.Equal(42, bytes[322]);
        Assert.Equal(0, bytes[323]);

        var copy = Packet.Parse(bytes, Packet.Length)!;
        Assert.Equal(21, copy.CarGroup);
        Assert.Equal(0.8125f, copy.SmashableVelDiff);
        Assert.Equal(0.05f, copy.SmashableMass);
        Assert.Equal(-127, copy.NormalizedDrivingLine);
        Assert.Equal(42, copy.NormalizedAIBrakeDifference);
        // The neighbours are where they were.
        Assert.Equal(original.NumCylinders, copy.NumCylinders);
        Assert.Equal(original.PositionX, copy.PositionX);
        Assert.Equal(original.Steer, copy.Steer);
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
