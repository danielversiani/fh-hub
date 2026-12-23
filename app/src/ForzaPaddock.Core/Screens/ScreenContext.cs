using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;

namespace ForzaPaddock.Core.Screens
{
    /// <summary>What the app knows of the player's garage: tunes in the save, car numbers, notes.</summary>
    public sealed class GarageView
    {
        public GarageView(IReadOnlyList<SavedTune> saved, CarOrdinals ordinals, CarNotes notes, bool saveFound)
        {
            Saved = saved;
            Ordinals = ordinals;
            Notes = notes;
            SaveFound = saveFound;
        }

        public IReadOnlyList<SavedTune> Saved { get; }
        public CarOrdinals Ordinals { get; }
        public CarNotes Notes { get; }
        /// <summary>The game's save folder was found on this PC.</summary>
        public bool SaveFound { get; }

        /// <summary>Which tune is on which build (ADR-0042); null where only the save counts.</summary>
        public TuneBuilds? Builds;
        /// <summary>The build driven last (<see cref="Speedo.EngineCurve.KeyOf"/>), or null.</summary>
        public string? Build;

        /// <summary>
        /// The tune on a car, as far as known: on the copy with this PI when a screen showed one, else on the one driven last.
        /// </summary>
        public SavedTune? Applied(int ordinal, int? pi = null)
        {
            if (Builds == null) return SavedTune.LikelyApplied(Saved, ordinal);
            var car = ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
            var mine = Build != null && Build.StartsWith(car, System.StringComparison.Ordinal) ? Build : null;
            if (pi == null || (mine != null && mine.StartsWith(car + pi.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/", System.StringComparison.Ordinal)))
                return Builds.Resolve(Saved, ordinal, mine, System.DateTime.Now, out _);
            return Builds.OfCard(Saved, ordinal, pi.Value);
        }
    }

    /// <summary>A screen read, with what the Forza Paddock and the player's garage know about its car and tune.</summary>
    public sealed class ScreenContext
    {
        private ScreenContext(ScreenInfo info, bool catalogLoaded)
        {
            Info = info;
            CatalogLoaded = catalogLoaded;
        }

        public ScreenInfo Info { get; }
        /// <summary>False when the site's data could not be had (first start without internet).</summary>
        public bool CatalogLoaded { get; }
        /// <summary>The car in the catalog, or null when the name read matches none for sure.</summary>
        public CatalogCar? Car { get; private set; }
        /// <summary>
        /// <see cref="Car"/> is the card chosen just before on a car grid, the model not read
        /// (<see cref="ScreenInfo.ChosenCar"/>): a hint good enough for the boxes, not proof enough to teach
        /// the garage a car's number (2026-12-11).
        /// </summary>
        public bool CarFromHint { get; private set; }
        /// <summary>
        /// The tunes box has something to say. On a car list, only for a car the site knows: another
        /// screen with a lime frame and a year in it must not bring the box up.
        /// </summary>
        public bool HasSomethingToShow =>
            Info.Kind != ScreenKind.None && (Info.Kind == ScreenKind.Tunes || Car != null || !CatalogLoaded);
        /// <summary>The car's tunes, the Forza Paddock's picks first.</summary>
        public IReadOnlyList<CatalogTune> Tunes { get; private set; } = new CatalogTune[0];
        /// <summary>On the tunes screen: what the catalog says of the tune shown.</summary>
        public TuneVerdict? Verdict { get; private set; }

        /// <summary>The game's number for this car, when this PC has learned it.</summary>
        public int? Ordinal { get; private set; }
        /// <summary>The save was read (so "no tune" means no tune).</summary>
        public bool SaveFound { get; private set; }
        /// <summary>The tune the game wrote last for this car: most likely the one applied.</summary>
        public SavedTune? Applied { get; private set; }
        /// <summary>What the catalog says of <see cref="Applied"/>.</summary>
        public TuneVerdict? AppliedVerdict { get; private set; }
        /// <summary>The player's notes on this car and its tunes.</summary>
        public CarNote? Note { get; private set; }

        public static ScreenContext Build(ScreenInfo info, TuneCatalog? catalog, GarageView? garage = null)
        {
            var context = new ScreenContext(info, catalog != null);
            if (catalog == null || info.Kind == ScreenKind.None) return context;
            var hinted = false;
            var car = info.ModelMissing ? ByMake(info, catalog, out hinted) : catalog.FindCar(info.CarYear, info.CarText, info.CardRarity);
            if (car == null) return context;
            context.Car = car;
            context.CarFromHint = hinted;
            context.Tunes = catalog.TunesFor(car.id);
            if (info.Kind == ScreenKind.Tunes) context.Verdict = catalog.Judge(car.id, info.TuneName, info.TuneCreator);
            if (garage == null) return context;
            context.SaveFound = garage.SaveFound;
            context.Note = garage.Notes.Of(car.id);
            context.Ordinal = garage.Ordinals.OrdinalOf(car.id);
            if (context.Ordinal.HasValue)
            {
                // The copy on the card, by its PI: the player can have several of one model, each with its tune (ADR-0042).
                context.Applied = garage.Applied(context.Ordinal.Value, info.Kind == ScreenKind.Tunes ? info.CurrentPi : info.CardPi);
                if (context.Applied != null)
                    context.AppliedVerdict = catalog.Judge(car.id, context.Applied.Name, context.Applied.Creator);
            }
            return context;
        }

        /// <summary>
        /// A model the OCR left out: the one car of that year and make (and the card's rarity). On the
        /// tunes screen, which shows no rarity, several can fit: the one with the tune on screen in the
        /// site's lists, else the car chosen last on a car grid, when it is one of them. The tune must be
        /// the same tune (<see cref="TuneNames.SameTune(string, string)"/>), not one named alike: the car
        /// chosen here teaches its number to the garage (2026-12-11). The card chosen before is only a hint
        /// (<paramref name="hinted"/>): it teaches nothing.
        /// </summary>
        private static CatalogCar? ByMake(ScreenInfo info, TuneCatalog catalog, out bool hinted)
        {
            hinted = false;
            var cars = catalog.CarsByMake(info.CarYear, info.CarText, info.CardRarity);
            if (cars.Count <= 1 || info.Kind != ScreenKind.Tunes) return cars.Count == 1 ? cars[0] : null;
            var listed = cars.Where(c => catalog.TunesFor(c.id).Any(t => Gamertag.Same(t.tunerName, info.TuneCreator) && TuneNames.SameTune(t.name, info.TuneName))).ToList();
            if (listed.Count == 1) return listed[0];
            var chosen = cars.FirstOrDefault(c => c.id == info.ChosenCar);
            hinted = chosen != null;
            return chosen;
        }
    }
}
