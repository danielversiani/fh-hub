using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Tests;

/// <summary>
/// Which car is about to be driven (ADR-0025, item 5; 2026-12-12): the cards and top bars the screen
/// reading sees in the car menus, and the Data Out's car number. Made-up cars and numbers.
/// </summary>
public class CarChoiceTests
{
    private static readonly DateTime T0 = new DateTime(2026, 12, 12, 20, 0, 0, DateTimeKind.Utc);

    private static DateTime At(double seconds) => T0.AddSeconds(seconds);

    private static MenuCar Car(string id, string cls, int pi, double seconds) => new MenuCar(id, cls, pi, At(seconds));

    /// <summary>Driving car 100 (car-a, A 700) before the menus.</summary>
    private static CarChoice Driving()
    {
        var choice = new CarChoice();
        Assert.Null(choice.Packet(100, "A", 700, 80f, At(0)));
        return choice;
    }

    /// <summary>A car list in a championship capped at A 700: the top bar shows car-a, the card car-b, both A 700.</summary>
    private static CarChoice PickedOnTheList(string card = "car-b", string cls = "A", int pi = 700)
    {
        var choice = Driving();
        choice.TopBar(Car("car-a", "A", 700, 10));
        choice.Card(Car(card, cls, pi, 10), At(10));
        choice.CardStill(At(10.4));
        Assert.StartsWith("pick " + card, choice.GridLeft(At(10.8)));
        return choice;
    }

    [Fact]
    public void ACarPickedInAClassCappedListIsLearnedFromTheNewNumber()
    {
        // The rule of 2026-12-08 saw two A 700 cars (the top bar's and the card's) and learned nothing.
        var choice = PickedOnTheList();
        Assert.Equal("car-b", choice.Picked?.CarId);
        var made = choice.Packet(200, "A", 700, 0f, At(15));
        Assert.NotNull(made);
        Assert.Equal(200, made!.Ordinal);
        Assert.Equal(100, made.Before);
        Assert.Equal("car-b", made.CarId);
        // The card alone: one look, a guess (review of 2026-12-12).
        Assert.Equal(CarLinkSource.Card, made.Source);
        Assert.False(made.Agreed);
        Assert.Contains("pick car-b A 700", made.Why);
        // Used once.
        Assert.Null(choice.Picked);
        Assert.Null(choice.Packet(200, "A", 700, 40f, At(20)));
    }

    [Fact]
    public void TheSameNumberIsTheTopBarsCarNotTheCard()
    {
        // The player looked at car-b, backed out and drove off in car-a again.
        var choice = PickedOnTheList();
        Assert.Null(choice.Packet(100, "A", 700, 0f, At(15)));
        var made = choice.Packet(100, "A", 700, 30f, At(16));
        Assert.NotNull(made);
        Assert.Equal("car-a", made!.CarId);
        Assert.Equal(CarLinkSource.Drive, made.Source);
        Assert.False(made.Agreed);
        // A pick not taken goes when the car moves: a later new number does not take it.
        var later = choice.Packet(300, "A", 700, 0f, At(30));
        Assert.NotNull(later);
        Assert.Null(later!.CarId);
    }

    [Fact]
    public void AnotherClassOrPiLearnsNothing()
    {
        var choice = PickedOnTheList();
        var made = choice.Packet(200, "S1", 800, 0f, At(15));
        Assert.NotNull(made);
        Assert.Null(made!.CarId);
        Assert.Contains("another class or PI", made.Why);
    }

    [Fact]
    public void ACardNotSeenJustBeforeTheListWentIsNoPick()
    {
        var choice = Driving();
        choice.Card(Car("car-b", "A", 700, 10), At(10));
        // Not looked at for 3 s (a busy PC): the card highlighted at the end may be another.
        Assert.StartsWith("no pick", choice.GridLeft(At(13)));
        Assert.Null(choice.Picked);
        Assert.Null(choice.Packet(200, "A", 700, 0f, At(15))!.CarId);
    }

    [Fact]
    public void ACardTheOcrCouldNotNameIsNoPick()
    {
        var choice = Driving();
        choice.Card(Car("car-b", "A", 700, 10), At(10));
        // Moved to a card the OCR could not name: car-b must not stand in for it.
        choice.Card(null, At(10.4));
        Assert.StartsWith("no pick", choice.GridLeft(At(10.8)));
        Assert.Null(choice.Packet(200, "A", 700, 0f, At(15))!.CarId);
    }

    [Fact]
    public void AnOldPickIsNotUsed()
    {
        var choice = PickedOnTheList();
        var made = choice.Packet(200, "A", 700, 0f, At(10.8 + CarChoice.PickFor.TotalSeconds + 1));
        Assert.Null(made!.CarId);
    }

    [Fact]
    public void TheNewNumberWhileTheListIsStillReadTakesTheCard()
    {
        var choice = Driving();
        choice.Card(Car("car-b", "A", 700, 10), At(10));
        choice.CardStill(At(10.4));
        // The car is in the world before the reading saw the list go.
        var made = choice.Packet(200, "A", 700, 0f, At(10.8));
        Assert.Equal("car-b", made!.CarId);
        Assert.False(choice.OnGrid);
    }

    [Fact]
    public void TheTopBarNamesTheNewCarAfterTheList()
    {
        // The card was not named, but the garage's top bar shows the car just taken.
        var choice = Driving();
        choice.TopBar(Car("car-a", "A", 700, 10));
        choice.Card(null, At(11));
        choice.GridLeft(At(11.2));
        choice.TopBar(Car("car-c", "B", 600, 14));
        var made = choice.Packet(300, "B", 600, 0f, At(16));
        Assert.Equal("car-c", made!.CarId);
        // The top bar alone names the car driven, as when driving off.
        Assert.Equal(CarLinkSource.Drive, made.Source);
        Assert.False(made.Agreed);
    }

    [Fact]
    public void ThePickAndTheTopBarAgreeOrDisagree()
    {
        var agree = PickedOnTheList("car-c", "B", 600);
        agree.TopBar(Car("car-c", "B", 600, 14));
        var made = agree.Packet(300, "B", 600, 0f, At(16));
        Assert.Equal("car-c", made!.CarId);
        Assert.True(made.Agreed);
        Assert.Equal(CarLinkSource.Pick, made.Source);

        var disagree = PickedOnTheList("car-c", "B", 600);
        disagree.TopBar(Car("car-d", "B", 600, 14));
        made = disagree.Packet(300, "B", 600, 0f, At(16));
        Assert.Null(made!.CarId);
        Assert.Contains("two cars", made.Why);
    }

    [Fact]
    public void AnUpgradedCopyNeedsItsOwnPi()
    {
        // Two copies of one model share a number; the card read is the stock one, the packet the upgraded one.
        var choice = PickedOnTheList("car-b", "A", 700);
        Assert.Null(choice.Packet(200, "S1", 790, 0f, At(15))!.CarId);
    }

    [Fact]
    public void ItsTunesScreenAfterThePickTakesAnyPi()
    {
        // A tune applied after the pick changes the PI; the tunes screen showed that same car.
        var choice = PickedOnTheList("car-b", "A", 700);
        Assert.Null(choice.TunesScreen("car-b", At(12)));
        var made = choice.Packet(200, "S1", 790, 0f, At(15));
        Assert.Equal("car-b", made!.CarId);
    }

    [Fact]
    public void AnotherCarsTunesScreenDropsThePick()
    {
        var choice = PickedOnTheList();
        Assert.Contains("dropped", choice.TunesScreen("car-d", At(12)));
        Assert.Null(choice.Picked);
        Assert.Null(choice.Packet(200, "A", 700, 0f, At(15))!.CarId);
    }

    [Fact]
    public void TheFirstNumberSeenKeepsTheRuleOf2026_12_08()
    {
        // The app opened in the menus: the number before is not known, so the card may name the car.
        var choice = new CarChoice();
        choice.Card(Car("car-b", "A", 700, 10), At(10));
        choice.GridLeft(At(10.3));
        Assert.Null(choice.Packet(200, "A", 700, 0f, At(12)));
        var made = choice.Packet(200, "A", 700, 30f, At(13));
        Assert.Equal("car-b", made!.CarId);
        Assert.Equal(CarLinkSource.Drive, made.Source);
    }

    [Fact]
    public void TheMadeUpCarAndNoCarAreIgnored()
    {
        var choice = PickedOnTheList();
        Assert.Null(choice.Packet(SyntheticDrive.DemoCar, "A", 700, 0f, At(12)));
        Assert.Null(choice.Packet(0, "A", 700, 0f, At(12)));
        Assert.Equal(100, choice.LastDriven);
        Assert.Equal("car-b", choice.Packet(200, "A", 700, 0f, At(15))!.CarId);
    }

    /// <summary>Car lists open on the current car: car-a (number 100) highlighted, and the player backs out.</summary>
    private static CarChoice LeftOnTheCurrentCar(bool topBarRead = true)
    {
        var choice = Driving();
        if (topBarRead) choice.TopBar(Car("car-a", "A", 700, 10));
        choice.Card(Car("car-a", "A", 700, 10), At(10));
        choice.CardStill(At(10.4));
        Assert.StartsWith("pick car-a", choice.GridLeft(At(10.8)));
        return choice;
    }

    [Fact]
    public void BackingOutOfAListOnTheCurrentCarTeachesNoNewNumber()
    {
        // Review of 2026-12-12: a model has one number, so a new number is never the car driven before.
        foreach (var pi in new[] { 700, 820 })
        {
            var choice = LeftOnTheCurrentCar();
            // Its tunes screen (the current car's) would take any PI.
            Assert.Null(choice.TunesScreen("car-a", At(12)));
            // Then another car through a way the reading does not see as a list: a new number.
            var made = choice.Packet(200, "A", pi, 0f, At(60));
            Assert.NotNull(made);
            Assert.Null(made!.CarId);
            Assert.Contains("is the car driven before", made.Why);
        }
    }

    [Fact]
    public void TheNumberBeforesCarIsNotANewNumbersEither()
    {
        // The top bar was not read; the number before is linked to car-a.
        var choice = LeftOnTheCurrentCar(topBarRead: false);
        var made = choice.Packet(200, "A", 700, 0f, At(15), ordinal => ordinal == 100 ? "car-a" : null);
        Assert.Null(made!.CarId);
        Assert.Contains("is the car driven before", made.Why);
        // Another number's car does not count.
        var other = LeftOnTheCurrentCar(topBarRead: false);
        Assert.Equal("car-a", other.Packet(200, "A", 700, 0f, At(15), ordinal => ordinal == 300 ? "car-a" : null)!.CarId);
    }

    [Fact]
    public void AMisreadFirstTopBarDoesNotMakeTheCarBeforeNew()
    {
        // The first top bar was misread as car-x; the next ones read car-a, before and after the list.
        var choice = Driving();
        choice.TopBar(Car("car-x", "A", 700, 9));
        choice.TopBar(Car("car-a", "A", 700, 10));
        choice.Card(Car("car-a", "A", 700, 10), At(10));
        Assert.StartsWith("pick car-a", choice.GridLeft(At(10.3)));
        choice.TopBar(Car("car-a", "A", 700, 12));
        var made = choice.Packet(200, "A", 700, 0f, At(15));
        Assert.Null(made!.CarId);
        Assert.Contains("pick car-a A 700 is the car driven before", made.Why);
        Assert.Contains("top bar car-a A 700 is the car driven before", made.Why);
    }

    [Fact]
    public void AMoveAndPickBetweenTwoLooksIsOnlyAGuess()
    {
        // A look at t = 0 saw car-a; the player moved to car-b and picked it before the look at 0.4 s, which
        // saw no list. The reading cannot tell: the card it saw is linked, as a guess the tunes screen corrects.
        var choice = Driving();
        choice.Look();
        choice.Card(Car("car-a", "A", 700, 0), At(0));
        choice.Look();
        Assert.StartsWith("pick car-a", choice.GridLeft(At(0.4)));
        var made = choice.Packet(200, "A", 700, 0f, At(3));
        Assert.Equal("car-a", made!.CarId);
        Assert.Equal(CarLinkSource.Card, made.Source);
        Assert.False(CarLinkSource.IsConfirmed(made.Source));
    }

    [Fact]
    public void ALongWholeReadDoesNotLoseThePick()
    {
        // Review of 2026-12-12: a whole read at t = 3 saw the card and took 1 s; the list went at 3.5, and the
        // next look, at 4.1, saw it gone. No look in between: the card is the pick.
        var choice = Driving();
        choice.Look();
        choice.Card(Car("car-b", "A", 700, 3), At(3));
        choice.Look();
        Assert.StartsWith("pick car-b", choice.GridLeft(At(4.1)));
    }

    [Fact]
    public void ALookInBetweenThatSawNothingLosesThePick()
    {
        // A look failed (the screen could not be copied): the card may have changed meanwhile.
        var choice = Driving();
        choice.Look();
        choice.Card(Car("car-b", "A", 700, 3), At(3));
        choice.Look();
        choice.Look();
        Assert.Equal("no pick: a look in between did not see it", choice.GridLeft(At(3.8)));
    }

    [Fact]
    public void WithoutTheMenusNothingIsSaid()
    {
        var choice = Driving();
        Assert.Null(choice.Packet(100, "A", 700, 90f, At(5)));
        // A new number with nothing read (the Car box not in the layout): said, for the log, with no car.
        var made = choice.Packet(200, "A", 700, 0f, At(6));
        Assert.Null(made!.CarId);
        Assert.Contains("no car picked", made.Why);
    }
}
