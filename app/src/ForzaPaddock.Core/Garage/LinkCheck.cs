using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Garage
{
    /// <summary>
    /// Whether a guessed link fits the player's own laps (2026-12-12): a car number driven mostly in a class
    /// below both the car's stock class and every class the site lists a tune for it in was probably linked
    /// to the wrong car. One of the owner's numbers was linked to a 2017 Saleen S7 LM (stock S2, every site
    /// tune S1) by the old loose tune-name matching while most of its laps are class A, so the races box
    /// listed a Saleen S7 LM among his class A cars.
    ///
    /// The class, not a PI threshold: FH6 lets cars go far below their stock class (the site lists 138
    /// cars built below stock, up to 200 PI lower, such as the 918 Spyder in A), and a "more than 30 PI
    /// below stock" rule flagged many of the owner's numbers that were right, downgrades the site's own
    /// tunes list. With no site tune for the car, one class below stock is allowed. And most of the laps,
    /// not one (review of 2026-12-12): a player who takes a car down a class once for an event has not
    /// shown that the link is wrong.
    /// </summary>
    public sealed class LinkCheck
    {
        /// <summary>The game's classes, D (0) to X (7).</summary>
        public const int Classes = 8;

        private readonly TuneCatalog _catalog;
        private readonly IReadOnlyDictionary<int, int[]> _laps;
        private Dictionary<string, CatalogCar>? _cars;

        /// <param name="laps">Each car number's laps in the player's own recordings, counted by the game's class number (<see cref="Count"/>).</param>
        public LinkCheck(TuneCatalog catalog, IReadOnlyDictionary<int, int[]> laps)
        {
            _catalog = catalog;
            _laps = laps;
        }

        /// <summary>The class's rank in the game's PI order (D 0 … X 7), or −1 for one it does not know.</summary>
        public static int Rank(string? cls)
        {
            if (cls == null) return -1;
            for (var i = 0; i < Classes; i++)
                if (Packet.ClassName(i) == cls) return i;
            return -1;
        }

        /// <summary>Counts one lap of a number in a class (the game's class number) in <paramref name="laps"/>; other classes are left out.</summary>
        public static void Count(Dictionary<int, int[]> laps, int ordinal, int carClass)
        {
            if (carClass < 0 || carClass >= Classes) return;
            if (!laps.TryGetValue(ordinal, out var counts)) laps[ordinal] = counts = new int[Classes];
            counts[carClass]++;
        }

        /// <summary>A number's laps by class (all 0 when it has none).</summary>
        public IReadOnlyList<int> LapsOf(int ordinal) => _laps.TryGetValue(ordinal, out var counts) ? counts : new int[Classes];

        /// <summary>"A 110, S1 24": a number's laps by class, for the log.</summary>
        public static string Describe(IReadOnlyList<int> lapsByClass) =>
            string.Join(", ", Enumerable.Range(0, Math.Min(Classes, lapsByClass.Count)).Where(c => lapsByClass[c] > 0)
                .Select(c => Packet.ClassName(c) + " " + lapsByClass[c].ToString(CultureInfo.InvariantCulture)));

        /// <summary>
        /// A link of <paramref name="ordinal"/> to <paramref name="carId"/> that its laps contradict
        /// (<see cref="Doubtful(CatalogCar, IReadOnlyList{int}, TuneCatalog)"/>). False for a car the site does not know.
        /// </summary>
        public bool Doubtful(int ordinal, string carId)
        {
            _cars ??= _catalog.cars.GroupBy(c => c.id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            return _cars.TryGetValue(carId, out var car) && Doubtful(car, LapsOf(ordinal), _catalog);
        }

        /// <summary>
        /// Most of the laps (more than half) in classes below both the car's stock class and the lowest class
        /// the site lists a tune for it in; with no site tune, more than one class below stock. False when the
        /// stock class is unknown (an old copy of the site's data) or there is no lap. Driving above stock
        /// never counts: any car can be upgraded.
        /// </summary>
        public static bool Doubtful(CatalogCar car, IReadOnlyList<int> lapsByClass, TuneCatalog catalog)
        {
            var stock = Rank(car.cls);
            if (stock < 0) return false;
            var built = LowestBuild(car.id, catalog);
            var floor = built >= 0 ? Math.Min(stock, built) : stock - 1;
            int total = 0, below = 0;
            for (var c = 0; c < Math.Min(Classes, lapsByClass.Count); c++)
            {
                total += lapsByClass[c];
                if (c < floor) below += lapsByClass[c];
            }
            return total > 0 && below * 2 > total;
        }

        /// <summary>The lowest class among the site's tunes for a car, or −1 when the site has none.</summary>
        public static int LowestBuild(string carId, TuneCatalog catalog)
        {
            var lowest = -1;
            foreach (var tune in catalog.TunesFor(carId))
            {
                var rank = Rank(tune.cls);
                if (rank >= 0 && (lowest < 0 || rank < lowest)) lowest = rank;
            }
            return lowest;
        }
    }
}
