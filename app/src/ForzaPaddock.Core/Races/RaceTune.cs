using System;
using System.Linq;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Races
{
    /// <summary>
    /// A tune that serves a race (the card of the demo of 2026-12-19: "A tune Road GT3 Strong serve"): of the car driven last,
    /// in the championship's class and for the race's surface. The one on the car when the site lists it and it fits; else the
    /// site's first for that car that does. Nothing when the class or the surface is not known, or no tune fits.
    /// </summary>
    public sealed class RaceTune
    {
        private RaceTune(string name, bool onCar)
        {
            Name = name;
            OnCar = onCar;
        }

        /// <summary>The tune's name as the site lists it.</summary>
        public string Name { get; }
        /// <summary>It is, most likely, the one on the car now (<see cref="SavedTune.LikelyApplied"/>).</summary>
        public bool OnCar { get; }

        /// <param name="applied">The tune on the car, or null when the save does not say.</param>
        public static RaceTune? Of(TuneCatalog? catalog, string? carId, SavedTune? applied, string? cls, RaceSurface surface)
        {
            var wanted = SurfaceId(surface);
            if (catalog == null || carId == null || cls == null || wanted == null) return null;
            bool Fits(CatalogTune t) => t.cls == cls && (t.surface ?? "road") == wanted && !string.IsNullOrWhiteSpace(t.name);
            if (applied != null)
            {
                var verdict = catalog.Judge(carId, applied.Name, applied.Creator);
                if (verdict.Match == TuneMatch.Listed && verdict.Tune != null && Fits(verdict.Tune)) return new RaceTune(verdict.Tune.name.Trim(), onCar: true);
            }
            var first = catalog.TunesFor(carId).FirstOrDefault(Fits);
            return first == null ? null : new RaceTune(first.name.Trim(), onCar: false);
        }

        /// <summary>The site's word for a surface, or null for one not known.</summary>
        private static string? SurfaceId(RaceSurface surface)
        {
            switch (surface)
            {
                case RaceSurface.Asphalt: return "road";
                case RaceSurface.Dirt: return "dirt";
                case RaceSurface.CrossCountry: return "cross-country";
                default: return null;
            }
        }

        /// <summary>One made up, for the box's example.</summary>
        public static RaceTune Example(string name) => new RaceTune(name, onCar: true);
    }
}
