using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The car, tunes and notes cards in every state (2026-12-19), drawn by <c>--preview-pads &lt;folder&gt; cards</c> beside the
    /// usual sheets (card-&lt;kind&gt;-states-pt.png): no car, a number only, a guess, no save, long names, a full list with the
    /// tune on screen and the one on the car, an unknown car, no data. Never a window; everything in it is made up.
    /// </summary>
    internal static class CarCardChecks
    {
        public static void Run(string folder, string[] kinds, Frame sample, string suffix)
        {
            var car = sample.Car;
            var screen = sample.Screen;
            try
            {
                foreach (var (kind, sizes) in new[]
                {
                    (BoxKind.Car, new[] { new Size(380, 120), new Size(256, 90), new Size(512, 144) }),
                    (BoxKind.Tunes, new[] { new Size(560, 246), new Size(360, 300), new Size(691, 490), new Size(520, 130) }),
                    (BoxKind.CarNotes, new[] { new Size(420, 240), new Size(300, 170), new Size(665, 345) }),
                })
                {
                    if (kinds.Length > 0 && !kinds.Contains(kind.ToString())) continue;
                    Sheet(Path.Combine(folder, "card-" + kind + "-states" + suffix + ".png"), kind, sizes, sample, kind == BoxKind.Car ? Cars(sample) : Screens(sample, kind == BoxKind.CarNotes));
                }
            }
            finally
            {
                sample.Car = car;
                sample.Screen = screen;
            }
        }

        private static List<Action> Cars(Frame f)
        {
            var ordinal = f.Packet!.CarOrdinal;
            void Set(CarInfo? info) => f.Car = info;
            CarInfo Long(bool confirmed, string source) => new CarInfo
            {
                Ordinal = ordinal, Name = "2010 Lamborghini Murciélago LP 670-4 SuperVeloce Forza Edition", Confirmed = confirmed, Source = source, SaveFound = true,
                TuneName = "S1 Road Allround Grip, stable on kerbs", TuneCreator = T.Get("tunes.sampleTuner") + " 1", TuneCode = "118442905",
            };
            return new List<Action>
            {
                () => Set(new CarInfo { Ordinal = ordinal, Name = "2019 Porsche 911 GT3 RS", Source = CarLinkSource.Manual, SaveFound = true, TuneName = "Road GT3 Strong", TuneCreator = T.Get("tunes.sampleTuner") + " 1" }),
                () => Set(Long(true, CarLinkSource.Pick)),
                () => Set(Long(false, CarLinkSource.Card)),
                () => Set(new CarInfo { Ordinal = ordinal, Name = "2008 BMW M3", Confirmed = false, Source = CarLinkSource.Save, SaveFound = true }),
                () => Set(new CarInfo { Ordinal = ordinal, Name = "2008 BMW M3", Source = CarLinkSource.Drive, SaveFound = false }),
                () => Set(new CarInfo { Ordinal = ordinal, SaveFound = true }),
                () => Set(null),
                () => Set(new CarInfo { Ordinal = ordinal + 1 }),
            };
        }

        private static List<Action> Screens(Frame f, bool notes)
        {
            var tuner = T.Get("tunes.sampleTuner");
            var names = new[]
            {
                "Road GT3 Strong", "Road Allround Stable", "Road Max Attack", "Dirt Rally Grip", "What a long name for a tune that wins every race online", "Drag 400 m", "Wet Grip",
                "S2 Power Build", "Cross Country Jump", "A Class Road Balanced", "Street Race Easy",
            };
            var classes = new[] { "S1", "S1", "S2", "A", "S1", "X", "B", "S2", "A", "A", "R" };
            TuneCatalog Catalog(int count)
            {
                var catalog = new TuneCatalog();
                catalog.cars.Add(new CatalogCar { id = "car", name = "2019 Porsche 911 GT3 RS", year = 2019, make = "Porsche", model = "911 GT3 RS" });
                for (var i = 0; i < count; i++)
                    catalog.tunes.Add(new CatalogTune
                    {
                        car = "car", name = names[i], tunerName = tuner + " " + (i + 1), cls = classes[i], surface = i == 3 ? "dirt" : i == 8 ? "cross-country" : "road", score = 100 - i,
                        code = i == 5 ? null : (118442905 + i * 71234567 % 800000000).ToString(System.Globalization.CultureInfo.InvariantCulture), recommended = i == 0 || i == 4 ? true : (bool?)null,
                        sources = i == 1 ? new List<string> { "kleis", "fhstats" } : null,
                    });
                return catalog;
            }
            void Set(TuneCatalog? catalog, ScreenInfo info, string? tune, string by, string note, string tuneNote, bool save = true, bool number = true)
            {
                var ordinals = new CarOrdinals();
                if (number) ordinals.Choose(1, "car");
                var kept = new CarNotes();
                if (note.Length > 0) kept.Edit("car").text = note;
                if (tune != null && tuneNote.Length > 0) kept.Edit("car").tunes[CarNotes.TuneKey(by, tune)] = tuneNote;
                var saved = tune == null ? new SavedTune[0] : new[] { new SavedTune { Folder = "x", Ordinal = 1, Name = tune, Creator = by, WrittenAt = DateTime.Now } };
                f.Screen = ScreenContext.Build(info, catalog, new GarageView(saved, ordinals, kept, save));
            }
            ScreenInfo List() => new ScreenInfo { Kind = ScreenKind.CarList, CarYear = 2019, CarText = "Porsche 911 GT3 RS" };
            ScreenInfo Tune(string name, string by) => new ScreenInfo { Kind = ScreenKind.Tunes, CarYear = 2019, CarText = "Porsche 911 GT3 RS", TuneName = name, TuneCreator = by };
            var lots = T.Portuguese
                ? "Sai de frente na entrada das curvas lentas: frear um pouco antes e entrar com o freio solto. Nas rápidas é um trilho. Quarta marcha curta, trocar cedo. Nos circuitos molhados usar o tune de chuva e não forçar a saída da curva fechada antes da reta dos boxes."
                : "Understeers into slow corners: brake a little earlier and turn in off the brake. In the fast ones it is on rails. Short fourth gear, shift early. On wet circuits use the rain tune and do not force the exit of the tight corner before the pit straight.";
            var some = T.Portuguese ? "Ótimo no Rivals, mas cansa os pneus depois da terceira volta." : "Great in Rivals, but hard on its tyres after the third lap.";
            return new List<Action>
            {
                () => Set(Catalog(11), List(), names[1], tuner + " 2", some, some),
                () => Set(Catalog(11), Tune(names[0], tuner + " 1"), names[10], tuner + " 11", lots, some),
                () => Set(Catalog(11), Tune("Other build", tuner + " 3"), "My own tune", "Me", lots, lots),
                () => Set(Catalog(1), Tune("Nothing like it", "Somebody else"), null, "", "", "", number: false),
                () => Set(Catalog(notes ? 1 : 0), List(), notes ? null : "My own tune", "Me", notes ? some : "", "", save: false),
                () => Set(Catalog(2), new ScreenInfo { Kind = ScreenKind.Tunes, CarYear = 2031, CarText = "SOMETHING NOT READ RIGHT" }, null, "", "", ""),
                () => Set(null, Tune("x", "y"), null, "", "", ""),
            };
        }

        private static void Sheet(string file, BoxKind kind, Size[] sizes, Frame f, List<Action> states)
        {
            const int gap = 16;
            var style = BoxStyle.Standard();
            style.look = nameof(BoxLookStyle.Cards);
            style.opacity = 1f;
            style.Clean();
            var wide = states.Count / 2 + states.Count % 2;
            using (var all = new Bitmap(gap + wide * (sizes.Max(s => s.Width) + gap), gap + 2 * sizes.Sum(s => s.Height + gap), PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(all))
                {
                    g.Clear(Color.FromArgb(60, 76, 92));
                    for (var i = 0; i < states.Count; i++)
                    {
                        states[i]();
                        var x = gap + i % wide * (sizes.Max(s => s.Width) + gap);
                        var y = gap + i / wide * sizes.Sum(s => s.Height + gap);
                        foreach (var size in sizes)
                        {
                            using (var box = LookChecks.Box(kind, size, f, style)) g.DrawImage(box, x, y, size.Width, size.Height);
                            y += size.Height + gap;
                        }
                    }
                }
                all.Save(file, ImageFormat.Png);
            }
        }
    }
}
