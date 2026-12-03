using System.Collections.Generic;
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
            var car = catalog.FindCar(info.CarYear, info.CarText);
            if (car == null) return context;
            context.Car = car;
            context.Tunes = catalog.TunesFor(car.id);
            if (info.Kind == ScreenKind.Tunes) context.Verdict = catalog.Judge(car.id, info.TuneName, info.TuneCreator);
            if (garage == null) return context;
            context.SaveFound = garage.SaveFound;
            context.Note = garage.Notes.Of(car.id);
            context.Ordinal = garage.Ordinals.OrdinalOf(car.id);
            if (context.Ordinal.HasValue)
            {
                context.Applied = SavedTune.LikelyApplied(garage.Saved, context.Ordinal.Value);
                if (context.Applied != null)
                    context.AppliedVerdict = catalog.Judge(car.id, context.Applied.Name, context.Applied.Creator);
            }
            return context;
        }
    }
}
