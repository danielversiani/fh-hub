using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Garage
{
    /// <summary>A car the menus showed: the site's car, the class and PI read beside it, and when.</summary>
    public sealed class MenuCar
    {
        public MenuCar(string carId, string? carClass, int pi, DateTime at)
        {
            CarId = carId;
            Class = carClass;
            Pi = pi;
            At = at;
        }

        public string CarId { get; }
        /// <summary>"A", "S1"…, or null when the OCR did not read it.</summary>
        public string? Class { get; }
        public int Pi { get; }
        public DateTime At { get; }

        /// <summary>"car-id A 700", for the log (ids and numbers only).</summary>
        public override string ToString() => CarId + " " + (Class ?? "?") + " " + Pi.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>What <see cref="CarChoice.Packet"/> made of a car number: a link to try, or why there is none.</summary>
    public sealed class CarDecision
    {
        public int Ordinal;
        /// <summary>The number of the packets before this one (0: none). A new number is never that number's car.</summary>
        public int Before;
        /// <summary>The car to link, or null when nothing is learned (<see cref="Why"/> says why).</summary>
        public string? CarId;
        /// <summary>
        /// For a new number: <see cref="CarLinkSource.Pick"/> when the card and the top bar named the car,
        /// <see cref="CarLinkSource.Card"/> for the card alone, <see cref="CarLinkSource.Drive"/> for the top bar
        /// alone. For the same number, <see cref="CarLinkSource.Drive"/>.
        /// </summary>
        public string Source = "";
        /// <summary>Two reads named the car (the card and the top bar): see <see cref="CarOrdinals.Learn"/>.</summary>
        public bool Agreed;
        /// <summary>What was seen and decided, for the log (ids and numbers only).</summary>
        public string Why = "";
    }

    /// <summary>
    /// Which car the player is about to drive, from the menus the screen reading sees and the Data Out's
    /// car number (ADR-0025, item 5; 2026-12-12). Pure: every input comes with its time.
    ///
    /// The owner, 2026-12-12: a car picked for the first time kept showing only its number in the Car
    /// box. On a car list the top bar shows the car driven before, not the highlighted card, and in a
    /// championship capped at A 700 both are A 700: the rule of 2026-12-08 (one menu car with the
    /// packet's class and PI) found two and learned nothing.
    ///
    /// So the car number tells: a new number right after the menus is a car just picked, and the
    /// highlighted card when the car list went away names it; the top bar counts only once a car list went
    /// away and it names another car than before (the player got in a car and came back to a menu). The card
    /// and the top bar together are a proof (<see cref="CarLinkSource.Pick"/>); the card alone is one look
    /// at it, a guess (<see cref="CarLinkSource.Card"/>, review of 2026-12-12: the player may move and pick
    /// between two looks). A model has one number, so a new number is never the car driven before: the car
    /// lists open on the current car, and backing out of one leaves it highlighted. The same number means
    /// the same car: then only the top bar names it, the card only agrees (<see cref="CarLinkSource.Drive"/>,
    /// once the car moves).
    /// </summary>
    public sealed class CarChoice
    {
        /// <summary>A pick is good this long for a new number (a championship's lobby can take minutes).</summary>
        public static readonly TimeSpan PickFor = TimeSpan.FromMinutes(10);
        /// <summary>The top bar is good this long for the same number (the rule of 2026-12-08).</summary>
        public static readonly TimeSpan MenusFor = TimeSpan.FromMinutes(30);
        /// <summary>
        /// The card read must have been seen still highlighted by the look just before the car list went
        /// away (<see cref="Look"/>), and at most this long before: a card the player moved off and picked in
        /// between would be another car. The list is looked at every 0.4 s, but a whole read of the screen
        /// (every 3 s, and after a change the card alone does not name) takes up to about a second at
        /// 3440 × 1440, so 1 s lost picks (review of 2026-12-12); longer is a stalled reading.
        /// </summary>
        public static readonly TimeSpan SeenGap = TimeSpan.FromSeconds(2.5);
        /// <summary>Above this speed the car is driven: the menus are behind.</summary>
        public const float MovingKmh = 5f;

        // The card highlighted now, as last named (null: unknown since it changed), and the last look that saw it still there (its time and number).
        private MenuCar? _card;
        private DateTime _cardSeen;
        private long _looks, _cardLook;
        private bool _onGrid;
        private MenuCar? _pick;
        // The top bar: the cars it named while no car list had gone away yet since the menus started (the car
        // driven before, or a misreading of it), the last one read after a list went away, and the last one.
        private readonly HashSet<string> _topBefore = new HashSet<string>(StringComparer.Ordinal);
        private bool _listGone;
        private MenuCar? _topAfter, _topLast;
        // The last tunes screen that named a car.
        private string? _tunesCar;
        private DateTime _tunesAt;
        private int _lastDriven;
        // The menus were read since the car last moved.
        private bool _menus;
        // The number of the packets before the menus were read (0: none, the app opened in the menus).
        private int _beforeMenus;

        /// <summary>The number of the last car packet (0 before the first).</summary>
        public int LastDriven => _lastDriven;

        /// <summary>A car list with its highlighted card is on screen, as far as the reading knows.</summary>
        public bool OnGrid => _onGrid;

        /// <summary>The car picked when a car list went away, until a new number takes it or the old car moves.</summary>
        public MenuCar? Picked => _pick;

        /// <summary>
        /// The reading looks at the screen again: once per look, before what it saw is told. A card counts
        /// only when the look just before saw it (<see cref="SeenGap"/>): a look that failed saw nothing.
        /// </summary>
        public void Look() => _looks++;

        /// <summary>The top bar named its car (the one driven), with the class and PI it read.</summary>
        public void TopBar(MenuCar car)
        {
            if (_listGone) _topAfter = car;
            else _topBefore.Add(car.CarId);
            _topLast = car;
            _menus = true;
        }

        /// <summary>
        /// A card read on a car list: its car, or null when it was seen but not named (another card the
        /// OCR could not read is no pick, and the one before must not stand in for it).
        /// </summary>
        public void Card(MenuCar? card, DateTime at)
        {
            _onGrid = true;
            _card = card;
            _cardSeen = at;
            _cardLook = _looks;
            _menus = true;
        }

        /// <summary>The highlighted card looked as it did when it was read.</summary>
        public void CardStill(DateTime at)
        {
            if (!_onGrid) return;
            _cardSeen = at;
            _cardLook = _looks;
        }

        /// <summary>
        /// The car list is gone (another screen, or no frame): the card highlighted then is the pick, when
        /// it was named and seen just before. Returns what happened, for the log, or null when no list was up.
        /// </summary>
        public string? GridLeft(DateTime at)
        {
            if (!_onGrid) return null;
            _onGrid = false;
            _listGone = true;
            _pick = CardAt(at, out var why);
            _card = null;
            return _pick != null ? "pick " + _pick : "no pick: " + why;
        }

        /// <summary>
        /// A tunes screen named its car (not from a hint). A tune applied there changes the PI, so a pick of
        /// that car is taken whatever its PI; a tunes screen of another car after the pick makes it doubtful,
        /// and it is dropped. Returns a line for the log when the pick went.
        /// </summary>
        public string? TunesScreen(string carId, DateTime at)
        {
            _tunesCar = carId;
            _tunesAt = at;
            _menus = true;
            if (_pick == null || _pick.CarId == carId || at < _pick.At) return null;
            var gone = _pick;
            _pick = null;
            return "pick " + gone + " dropped: the tunes screen showed " + carId;
        }

        /// <summary>
        /// A packet with a car (any speed; the made-up car of "Test without the game" and number 0 are
        /// ignored). A new number decides at once with the pick; the same number decides when the car
        /// moves, with the top bar. Null when there is nothing to say.
        /// </summary>
        /// <param name="carOf">The car a number is linked to, if any: a new number is never the car of the number before.</param>
        public CarDecision? Packet(int ordinal, string carClass, int pi, float speedKmh, DateTime at, Func<int, string?>? carOf = null)
        {
            if (ordinal == 0 || ordinal == SyntheticDrive.DemoCar) return null;
            var before = _lastDriven;
            _lastDriven = ordinal;
            if (!_menus) _beforeMenus = ordinal;
            if (before != 0 && ordinal != before) return NewNumber(ordinal, before, carOf?.Invoke(before), carClass, pi, at);
            if (speedKmh <= MovingKmh) return null;
            // The car moves: what the menus said is used once and forgotten (a pick not taken goes too).
            var decision = _menus ? SameNumber(ordinal, _beforeMenus == 0, carClass, pi, at) : null;
            Forget();
            _beforeMenus = ordinal;
            return decision;
        }

        private CarDecision NewNumber(int ordinal, int before, string? beforeCar, string carClass, int pi, DateTime at)
        {
            var decision = new CarDecision { Ordinal = ordinal, Before = before };
            var head = "car number " + Number(ordinal) + " " + carClass + " " + Number(pi) + " (before " + Number(before) + "): ";
            // Still on the list for the reading: the car is in the world, so the list is behind.
            string? pickWhy = null;
            var pick = _onGrid ? CardAt(at, out pickWhy) : _pick;
            if (pick != null && at - pick.At > PickFor) pick = null;
            // A model has one number: the car driven before (the top bar's before a list went away, or the
            // number before's car) is not the new number's. Backing out of a list leaves it highlighted.
            var notes = new List<string>();
            if (pick != null && DrivenBefore(pick.CarId, beforeCar))
            {
                notes.Add("pick " + pick + " is the car driven before");
                pick = null;
            }
            var top = _topAfter != null && at - _topAfter.At <= PickFor ? _topAfter : null;
            if (top != null && DrivenBefore(top.CarId, beforeCar))
            {
                notes.Add("top bar " + top + " is the car driven before");
                top = null;
            }
            var fits = new[] { pick, top }.Where(c => c != null && Fits(c, carClass, pi)).Select(c => c!.CarId).Distinct().ToList();
            Forget();
            _beforeMenus = ordinal;
            var seen = new List<string>();
            if (pick != null) seen.Add("pick " + pick);
            if (top != null) seen.Add("top bar now " + top);
            var noted = notes.Count > 0 ? " (" + string.Join(", ", notes) + ")" : "";
            if (seen.Count == 0)
            {
                decision.Why = head + "no car picked on a car list" + (pickWhy != null ? " (" + pickWhy + ")" : "") + noted;
                return decision;
            }
            var said = string.Join(", ", seen) + noted;
            if (fits.Count == 0)
            {
                decision.Why = head + said + ": another class or PI";
            }
            else if (fits.Count > 1)
            {
                decision.Why = head + said + ": both fit, two cars";
            }
            else
            {
                decision.CarId = fits[0];
                decision.Agreed = pick != null && top != null && pick.CarId == top.CarId;
                // The card and the top bar: a proof. The card alone: one look, a guess. The top bar alone: the
                // car driven, as when driving off.
                decision.Source = decision.Agreed ? CarLinkSource.Pick : pick != null && pick.CarId == fits[0] ? CarLinkSource.Card : CarLinkSource.Drive;
                decision.Why = head + said + (decision.Agreed ? ": agree" : ": fits");
            }
            return decision;
        }

        /// <summary>
        /// The car driven before the new number: named by the top bar while no car list had gone away yet
        /// (a misreading there only loses a pick), or linked to the number before.
        /// </summary>
        private bool DrivenBefore(string carId, string? beforeCar) => _topBefore.Contains(carId) || carId == beforeCar;

        private CarDecision? SameNumber(int ordinal, bool unknownBefore, string carClass, int pi, DateTime at)
        {
            var top = _topLast != null && at - _topLast.At <= MenusFor ? _topLast : null;
            var card = _onGrid ? CardAt(at, out _) : _pick ?? _card;
            if (card != null && at - card.At > MenusFor) card = null;
            // The same number is the same car: the top bar names it. Only when the number before is not
            // known (the app opened in the menus) may the card name it too, as before 2026-12-12.
            var named = new List<MenuCar>();
            if (top != null) named.Add(top);
            if (unknownBefore && card != null) named.Add(card);
            if (named.Count == 0) return null;
            var head = "car number " + Number(ordinal) + " " + carClass + " " + Number(pi) + " moved" + (unknownBefore ? " (first number seen)" : "") + ": ";
            var said = (top != null ? "top bar " + top : "") + (card != null ? (top != null ? ", " : "") + "card " + card : "");
            var fits = named.Where(c => Fits(c, carClass, pi)).Select(c => c.CarId).Distinct().ToList();
            var decision = new CarDecision { Ordinal = ordinal, Source = CarLinkSource.Drive };
            if (fits.Count != 1)
            {
                decision.Why = head + said + (fits.Count == 0 ? ": another class or PI" : ": both fit, two cars");
                return decision;
            }
            decision.CarId = fits[0];
            decision.Agreed = top != null && card != null && top.CarId == fits[0] && card.CarId == fits[0];
            decision.Why = head + said + (decision.Agreed ? ": agree" : ": fits");
            return decision;
        }

        /// <summary>The same PI and class (or the class not read); any, when its tunes screen came after it.</summary>
        private bool Fits(MenuCar car, string carClass, int pi) =>
            (car.Pi == pi && (car.Class == null || car.Class == carClass))
            || (_tunesCar == car.CarId && _tunesAt >= car.At);

        private MenuCar? CardAt(DateTime at, out string? why)
        {
            why = null;
            if (_card == null)
            {
                why = "the card highlighted last was not named";
                return null;
            }
            if (_cardLook < _looks - 1)
            {
                why = "a look in between did not see it";
                return null;
            }
            var gap = at - _cardSeen;
            // Picked when the list went away: a pick's age, and a tunes screen after it, count from then.
            if (gap <= SeenGap) return new MenuCar(_card.CarId, _card.Class, _card.Pi, at);
            why = "the card was last seen " + gap.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s before";
            return null;
        }

        private void Forget()
        {
            _pick = null;
            _card = null;
            _onGrid = false;
            _topBefore.Clear();
            _listGone = false;
            _topAfter = _topLast = null;
            _tunesCar = null;
            _menus = false;
        }

        private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);
    }
}
