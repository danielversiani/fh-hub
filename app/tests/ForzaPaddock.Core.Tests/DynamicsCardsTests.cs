using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>What the cards of the tyres and the slip say (the owner, 2026-12-19): the words, the headline and the slide kept for a moment.</summary>
public sealed class DynamicsCardsTests
{
    [Theory]
    [InlineData(0f, TyreHeat.None)]
    [InlineData(float.NaN, TyreHeat.None)]
    [InlineData(59.9f, TyreHeat.Cold)]
    [InlineData(60f, TyreHeat.Window)]
    [InlineData(104.9f, TyreHeat.Window)]
    [InlineData(105f, TyreHeat.Hot)]
    [InlineData(120f, TyreHeat.VeryHot)]
    public void TheWordsFollowTheClassicColoursLimits(float celsius, TyreHeat heat) => Assert.Equal(heat, TyreWindow.HeatOf(celsius));

    [Fact]
    public void TheHeadlineNamesTheTyresThatNeedAttention()
    {
        Assert.Equal(TyreHeat.Window, TyreWindow.Headline(new WheelSet(78f, 81f, 90f, 91f), out var wheels));
        Assert.Equal(0, wheels);
        // Hot comes before cold.
        Assert.Equal(TyreHeat.Hot, TyreWindow.Headline(new WheelSet(50f, 81f, 107f, 112f), out wheels));
        Assert.Equal(12, wheels);
        // The very hot one alone.
        Assert.Equal(TyreHeat.VeryHot, TyreWindow.Headline(new WheelSet(50f, 81f, 107f, 124f), out wheels));
        Assert.Equal(8, wheels);
        Assert.Equal(TyreHeat.Cold, TyreWindow.Headline(new WheelSet(50f, 81f, 58f, 90f), out wheels));
        Assert.Equal(5, wheels);
        Assert.Equal(TyreHeat.None, TyreWindow.Headline(new WheelSet(), out wheels));
        Assert.Equal(0, wheels);
    }

    [Fact]
    public void TheMeterHoldsTheWindowInside()
    {
        Assert.Equal(0f, TyreWindow.Share(10f));
        Assert.Equal(1f, TyreWindow.Share(200f));
        Assert.Equal(0f, TyreWindow.Share(float.NaN));
        Assert.InRange(TyreWindow.Share(TyreWindow.ColdBelow), 0.2f, 0.4f);
        Assert.InRange(TyreWindow.Share(TyreWindow.HotFrom), 0.6f, 0.8f);
    }

    [Fact]
    public void TheVerdictIsOneThing()
    {
        Assert.Equal(SlipVerdict.None, SlipStory.Verdict(new SlipState()));
        Assert.Equal(SlipVerdict.WheelSpin, SlipStory.Verdict(new SlipState { WheelSpin = true }));
        var power = new SlipState { WheelSpin = true, Balance = Balance.Oversteer };
        Assert.Equal(SlipVerdict.Oversteer, SlipStory.Verdict(power));
        Assert.True(SlipStory.Has(power, SlipVerdict.WheelSpin));
        Assert.True(SlipStory.Has(power, SlipVerdict.Oversteer));
        Assert.False(SlipStory.Has(power, SlipVerdict.Lockup));
        Assert.False(SlipStory.Has(power, SlipVerdict.None));
        // The balance under a lock is still there to be said.
        var entry = new SlipState { Lockup = true, Balance = Balance.Understeer };
        Assert.Equal(SlipVerdict.Lockup, SlipStory.Verdict(entry));
        Assert.True(SlipStory.Has(entry, SlipVerdict.Understeer));
    }

    [Fact]
    public void TheTailGoesTheOtherWayFromTheNoseAndTheFrontToTheOutside()
    {
        // Nose to the right of the way the car goes: a right-hand corner, the tail out to the left.
        Assert.Equal(-1, SlipStory.Side(new SlipState { Balance = Balance.Oversteer, Angle = 14f, SideG = 1f }));
        Assert.Equal(1, SlipStory.Side(new SlipState { Balance = Balance.Oversteer, Angle = -14f }));
        Assert.Equal(-1, SlipStory.Side(new SlipState { Balance = Balance.Understeer, SideG = 0.9f, Angle = -3f }));
        Assert.Equal(0, SlipStory.Side(new SlipState { Balance = Balance.Understeer }));
        Assert.Equal(0, SlipStory.Side(new SlipState { WheelSpin = true, SideG = 1f }));
    }

    [Fact]
    public void TheWheelsComeFromTheSlipRatioThenFromTheDrivetrain()
    {
        Assert.Equal(1, SlipStory.Wheels(new SlipState { Lockup = true, Ratio = new WheelSet(-3f, -0.4f, 0f, 0f) }, 1));
        Assert.Equal(8, SlipStory.Wheels(new SlipState { WheelSpin = true, Ratio = new WheelSet(0f, 0f, 0.8f, 2f) }, 1));
        Assert.Equal(12, SlipStory.Wheels(new SlipState { WheelSpin = true }, 1));
        Assert.Equal(3, SlipStory.Wheels(new SlipState { WheelSpin = true }, 0));
        Assert.Equal(15, SlipStory.Wheels(new SlipState { WheelSpin = true }, 2));
        Assert.Equal(3, SlipStory.Wheels(new SlipState { Lockup = true }, 1));
        Assert.Equal(12, SlipStory.Wheels(new SlipState { Balance = Balance.Oversteer }, 1));
    }

    [Fact]
    public void TheLastSlideIsKeptAtItsWorst()
    {
        var hold = new SlipHold();
        SlipState Over(float angle, float rear, float lost) => new SlipState { Balance = Balance.Oversteer, Angle = angle, SpeedLost = lost, Grip = new WheelSet(0.5f, 0.5f, rear, rear) };
        hold.Step(Over(8f, 1.3f, 1f));
        hold.Step(Over(21f, 1.8f, 3f));
        hold.Step(Over(5f, 1.12f, 4f));
        hold.Step(new SlipState());
        Assert.Equal(21f, hold.Last.Angle);
        Assert.Equal(1.8f, hold.Last.Grip.RearLeft);
        Assert.Equal(4f, hold.Last.SpeedLost);
        // Another slide of the same kind starts over.
        hold.Step(Over(-6f, 1.2f, 0f));
        Assert.Equal(-6f, hold.Last.Angle);
        Assert.Equal(1.2f, hold.Last.Grip.RearLeft);
        // And so does another kind in the same slide.
        hold.Step(new SlipState { Lockup = true, Angle = 2f });
        Assert.Equal(2f, hold.Last.Angle);
    }

    [Fact]
    public void ALockedRearWheelStaysTheRearOneUntilTheWarningGoes()
    {
        var hold = new SlipHold();
        SlipState Step(float rearLeft, Balance balance = Balance.Neutral)
        {
            var alert = new SlipState { Lockup = true, Balance = balance, Ratio = new WheelSet(0f, 0f, rearLeft, 0f), Grip = new WheelSet(0.2f, 0.2f, Math.Abs(rearLeft), 0.2f) };
            hold.Step(alert);
            return alert;
        }
        Assert.Equal(4, SlipStory.Wheels(Step(-3.2f), 1));
        // The wheel grips again, the judge still warns (150 ms): not the front wheels.
        Assert.Equal(4, SlipStory.Wheels(Step(-0.5f), 1));
        // Also when the balance joins in.
        Assert.Equal(4, SlipStory.Wheels(Step(-0.1f, Balance.Oversteer), 1));
        hold.Step(new SlipState());
        Assert.Equal(4, SlipStory.Wheels(hold.Last, 1));
        // The next one does not remember it.
        Assert.Equal(3, SlipStory.Wheels(Step(-0.5f), 1));
    }

    [Fact]
    public void ASpinningWheelStaysItselfAndTheLastSlideKeepsTheWorstOne()
    {
        var hold = new SlipHold();
        SlipState Step(WheelSet ratio, float grip)
        {
            var alert = new SlipState { WheelSpin = true, Ratio = ratio, Grip = new WheelSet(grip, grip, grip, grip) };
            hold.Step(alert);
            return alert;
        }
        Assert.Equal(8, SlipStory.Wheels(Step(new WheelSet(0f, 0f, 0.4f, 2.5f), 1.2f), 2));
        Assert.Equal(8, SlipStory.Wheels(Step(new WheelSet(0f, 0f, 0.4f, 0.6f), 1.9f), 2));
        // Another wheel that spins now is told at once.
        Assert.Equal(1, SlipStory.Wheels(Step(new WheelSet(1.4f, 0f, 0f, 0f), 1f), 2));
        hold.Step(new SlipState());
        Assert.Equal(2.5f, hold.Last.Ratio.RearRight);
        Assert.Equal(1.9f, hold.Last.Grip.FrontLeft);
    }

    [Theory]
    [InlineData(59.6f, 60f, TyreHeat.Window)]
    [InlineData(59.4f, 59f, TyreHeat.Cold)]
    [InlineData(104.5f, 105f, TyreHeat.Hot)]
    [InlineData(119.5f, 120f, TyreHeat.VeryHot)]
    [InlineData(0.2f, 0f, TyreHeat.None)]
    [InlineData(float.NaN, 0f, TyreHeat.None)]
    public void TheWordIsOfTheDegreesWritten(float celsius, float written, TyreHeat heat)
    {
        Assert.Equal(written, TyreWindow.Read(celsius));
        Assert.Equal(heat, TyreWindow.HeatOf(TyreWindow.Read(celsius)));
        Assert.Equal(written, TyreWindow.Read(new WheelSet(80f, 80f, celsius, 80f)).RearLeft);
    }

    [Theory]
    [InlineData(5, 0f, 0)]
    [InlineData(5, 0.02f, 1)]
    [InlineData(5, 0.29f, 1)]
    [InlineData(5, 0.31f, 2)]
    [InlineData(5, 1f, 5)]
    [InlineData(5, 1.4f, 5)]
    [InlineData(5, float.NaN, 0)]
    [InlineData(0, 1f, 0)]
    public void AnyValueLightsADot(int count, float value, int lit) => Assert.Equal(lit, DotLevels.Lit(count, value));

    [Fact]
    public void ALittleSteeringLightsADot()
    {
        Assert.Equal(0, DotLevels.FromMiddle(2, 0f));
        Assert.Equal(0, DotLevels.FromMiddle(2, -0.005f));
        Assert.Equal(1, DotLevels.FromMiddle(2, -0.15f));
        Assert.Equal(1, DotLevels.FromMiddle(3, 0.15f));
        Assert.Equal(2, DotLevels.FromMiddle(2, 1f));
        Assert.Equal(0, DotLevels.FromMiddle(2, float.NaN));
    }

    [Fact]
    public void AnEndIsTheMeanOfItsTyresButAWheelThatLocksCounts()
    {
        Assert.Equal(1f, SlipStory.Axle(new SlipState { Balance = Balance.Understeer, Grip = new WheelSet(1.2f, 0.8f, 0f, 0f) }, front: true), 3);
        Assert.Equal(1.6f, SlipStory.Axle(new SlipState { Lockup = true, Grip = new WheelSet(1.6f, 0.4f, 0f, 0f) }, front: true), 3);
        Assert.Equal(GripState.Holding, SlipStory.StateOf(0.8f));
        Assert.Equal(GripState.Limit, SlipStory.StateOf(1f));
        Assert.Equal(GripState.Sliding, SlipStory.StateOf(1.01f));
    }
}
