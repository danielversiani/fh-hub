using System;
using System.Collections.Generic;
using System.Linq;

namespace ForzaPaddock.Core.Races
{
    /// <summary>One of the player's own laps or sprint runs, with the route it was on.</summary>
    public sealed class DrivenTime
    {
        public int CarOrdinal;
        /// <summary>The game's class number (0 = D … 7 = X).</summary>
        public int CarClass;
        public string RouteId = "";
        /// <summary>A circuit lap; false for a whole sprint run.</summary>
        public bool IsLap;
        public double Seconds;
    }

    /// <summary>A car the box suggests, and how it did on the championship's routes.</summary>
    public sealed class CarPickRow
    {
        public int CarOrdinal;
        /// <summary>On how many of the routes it has a time, and of how many.</summary>
        public int Routes, Of;
        /// <summary>Its estimated time for the routes it has (best lap × laps on a circuit, best run on a sprint).</summary>
        public double Seconds;
        /// <summary>Seconds behind the first car with every route; 0 for that car; NaN for a car without every route.</summary>
        public double Gap = double.NaN;
        /// <summary>How far, on average, its times are from the best one on each route (1 = always the best).</summary>
        public double Pace;

        public bool Complete => Routes == Of;
    }

    /// <summary>
    /// Which car to pick for a championship (ADR-0030, item 6, the owner's request of 2026-12-04:
    /// "fundamentado na própria experiência do jogador"): only from the player's own laps kept on the
    /// PC, in the championship's class. Each car's best on each route; the cars with a time on every
    /// route first, by their total, then the others by how close they are to the best on the routes
    /// they have. Another player's imported laps do not count.
    /// </summary>
    public static class CarPick
    {
        public const int Shown = 5;

        /// <param name="carClass">The championship's class number, or −1 for every class.</param>
        /// <param name="hide">Cars to leave out (the meta ones, when the player asks).</param>
        public static List<CarPickRow> Rank(IEnumerable<DrivenTime> times, IReadOnlyList<RaceSlot> slots, int carClass, Func<int, bool>? hide = null, int max = Shown)
        {
            var routes = slots
                .Where(s => s.Route != null && s.State != RaceState.Missed)
                .GroupBy(s => s.Route!.id)
                .Select(g => g.First())
                .ToList();
            if (routes.Count == 0) return new List<CarPickRow>();

            // Each car's estimated time on each route.
            var byCar = new Dictionary<int, Dictionary<string, double>>();
            foreach (var t in times)
            {
                if (t.Seconds <= 0 || t.CarOrdinal == 0 || (carClass >= 0 && t.CarClass != carClass)) continue;
                var slot = routes.FirstOrDefault(s => s.Route!.id == t.RouteId);
                if (slot == null || slot.Route!.IsCircuit != t.IsLap) continue;
                var estimate = t.IsLap ? t.Seconds * (slot.Laps ?? 1) : t.Seconds;
                if (!byCar.TryGetValue(t.CarOrdinal, out var best)) byCar[t.CarOrdinal] = best = new Dictionary<string, double>(StringComparer.Ordinal);
                if (!best.TryGetValue(t.RouteId, out var old) || estimate < old) best[t.RouteId] = estimate;
            }
            if (byCar.Count == 0) return new List<CarPickRow>();

            var fastest = routes.ToDictionary(
                s => s.Route!.id,
                s => byCar.Values.Where(b => b.ContainsKey(s.Route!.id)).Select(b => b[s.Route!.id]).DefaultIfEmpty(0).Min(),
                StringComparer.Ordinal);
            var rows = byCar
                .Where(c => hide == null || !hide(c.Key))
                .Select(c => new CarPickRow
                {
                    CarOrdinal = c.Key,
                    Routes = c.Value.Count,
                    Of = routes.Count,
                    Seconds = c.Value.Values.Sum(),
                    Pace = c.Value.Average(r => fastest[r.Key] > 0 ? r.Value / fastest[r.Key] : 1),
                })
                .ToList();
            var complete = rows.Where(r => r.Complete).OrderBy(r => r.Seconds).ThenBy(r => r.CarOrdinal).ToList();
            if (complete.Count > 0)
                foreach (var r in complete) r.Gap = r.Seconds - complete[0].Seconds;
            var partial = rows.Where(r => !r.Complete).OrderByDescending(r => r.Routes).ThenBy(r => r.Pace).ThenBy(r => r.CarOrdinal);
            return complete.Concat(partial).Take(max).ToList();
        }
    }
}
