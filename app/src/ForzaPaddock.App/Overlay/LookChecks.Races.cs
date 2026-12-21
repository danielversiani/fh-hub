using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The upcoming races' own pictures (2026-12-19), with <c>--preview-pads &lt;folder&gt; cards Races</c>: the three formats, every
    /// state (at the sign-up, joined midway, over, a route not read, nothing of the weather), the two options off, in the cards'
    /// look (card-races-states.png) and in the classic one (classic-races-states.png), every icon (races-icons.png), and what a
    /// paint costs (races-timing.txt). Never a window.
    /// </summary>
    internal static partial class LookChecks
    {
        private static void RacesStates(string folder)
        {
            var routes = RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json")).Routes;
            RouteShape Route(string id) => routes[id];
            RacesBoard Board(Action<RacesBoard>? change = null, bool offMeta = false)
            {
                var board = Screens.RacesWatch.Sample(routes, new BoxOptions { racesOffMeta = offMeta });
                change?.Invoke(board);
                return board;
            }
            void Set(RacesBoard b, int i, string? route, int? laps, double km, RaceState state)
            {
                var tile = b.Tiles[i];
                tile.Slot.Route = route == null ? null : Route(route);
                tile.Slot.Laps = laps;
                tile.Slot.Km = km;
                tile.Slot.State = state;
                tile.Closed = tile.Slot.IsCircuit;
                tile.Best = null;
                tile.Tune = null;
                tile.Points = tile.Slot.Route?.shape;
                tile.Line = tile.Slot.Route != null && RouteDrawing.InOrder(tile.Slot.Route) ? tile.Slot.Route.shape.Select(p => (p[0], p[1])).ToList() : null;
            }
            void Driving(RacesBoard b)
            {
                b.View.AtSignUp = false;
                b.ShowPicks = false;
                b.View.Pi = 700;
            }
            void Midway(RacesBoard b)
            {
                Driving(b);
                b.View.Slots[0].State = RaceState.Missed;
            }
            void Over(RacesBoard b)
            {
                Driving(b);
                b.View.Over = true;
                foreach (var s in b.View.Slots) s.State = RaceState.Done;
            }
            void Start(RacesBoard b)
            {
                Set(b, 0, "legend-island-cross-country-circuit", 3, 14.2, RaceState.Now);
                Set(b, 1, "kinkaku-ji-trail", null, 8.1, RaceState.Later);
                Set(b, 2, "okishinaimura-run-street-race", null, 11.0, RaceState.Later);
                b.Tiles[0].Tune = RaceTune.Of(new Core.Catalog.TuneCatalog { tunes = { new Core.Catalog.CatalogTune { car = "x", name = "Dust Master", cls = "A", surface = "cross-country" } } },
                                              "x", null, "A", Core.Pad.RaceSurface.CrossCountry);
                b.Picks[1].Guess = true;
                b.Picks[2].Unnamed = true;
                b.Picks[2].Name = T.Format("car.number", 412);
            }
            void Unread(RacesBoard b)
            {
                Driving(b);
                b.View.Pi = null;
                b.View.Class = null;
                foreach (var s in b.View.Slots) s.Conditions = default;
                Set(b, 1, null, null, 9.6, RaceState.Now);
                b.View.Slots[1].Km = null;
                Set(b, 2, null, null, 7.7, RaceState.Later);
            }
            // Five races, the longest names of the app's routes among them.
            void Five(RacesBoard b)
            {
                Set(b, 0, "legend-island-cross-country-circuit", 3, 14.2, RaceState.Now);
                b.Tiles[0].Tune = RaceTune.Example("Cross Country Monster V2 Final");
                var ids = new[] { "okishinaimura-run-street-race", "hokubu-circuit" };
                foreach (var id in ids)
                {
                    var slot = new RaceSlot { Number = b.Tiles.Count + 1, Conditions = b.View.Slots[b.Tiles.Count - 2].Conditions };
                    b.Tiles.Add(new RaceTile { Slot = slot });
                    Set(b, b.Tiles.Count - 1, id, id == "hokubu-circuit" ? 12 : (int?)null, 38.4, RaceState.Later);
                }
                Set(b, 1, "kinkaku-ji-trail", null, 8.1, RaceState.Later);
                Set(b, 2, "shirakawa-circuit", 3, 11.4, RaceState.Later);
                b.View.Slots = b.Tiles.Select(t => t.Slot).ToList();
            }
            void Bare(RacesBoard b)
            {
                foreach (var s in b.View.Slots) s.Conditions = default;
                b.Picks.Clear();
            }
            var column = new Size(403, 749);
            var small = new Size(303, 562);
            var looks = new (string name, RacesModel model, Size size, RacesBoard board, Action<BoxOptions>? set)[]
            {
                ("list, 1080p", RacesModel.List, small, Board(), null),
                ("off-meta only", RacesModel.List, small, Board(null, offMeta: true), null),
                ("race 1, long names, guess", RacesModel.List, small, Board(Start), null),
                ("midway", RacesModel.List, small, Board(Midway), null),
                ("over", RacesModel.List, small, Board(Over), null),
                ("routes not read", RacesModel.List, small, Board(Unread), null),
                ("nothing of the weather, no laps", RacesModel.List, small, Board(Bare), null),
                ("no drawing", RacesModel.List, small, Board(), o => o.racesTrack = false),
                ("no conditions", RacesModel.List, small, Board(), o => o.racesConditions = false),
                ("race 1, 1440p", RacesModel.List, column, Board(Start), null),
                ("midway, demo size", RacesModel.List, new Size(380, 294), Board(Midway), null),
                ("side by side", RacesModel.SideBySide, new Size(864, 400), Board(), null),
                ("side by side, before the start", RacesModel.SideBySide, new Size(864, 300), Board(Midway), null),
                ("side by side, no drawing", RacesModel.SideBySide, new Size(864, 330), Board(Start), o => o.racesTrack = false),
                ("side by side, over", RacesModel.SideBySide, new Size(640, 260), Board(Over), null),
                ("focus", RacesModel.Focus, new Size(864, 440), Board(), null),
                ("focus, race 1", RacesModel.Focus, new Size(864, 440), Board(Start), null),
                ("focus, before the start", RacesModel.Focus, new Size(640, 360), Board(Midway), null),
                ("focus, in a column", RacesModel.Focus, small, Board(), null),
                ("side by side, in a column", RacesModel.SideBySide, small, Board(), null),
                // The two formats in the narrow and tall boxes, and the small ones (the review of 2026-12-19).
                ("focus, column, race 1", RacesModel.Focus, small, Board(Start), null),
                ("side by side, column, race 1", RacesModel.SideBySide, small, Board(Start), null),
                ("focus, column, before the start", RacesModel.Focus, small, Board(Midway), null),
                ("side by side, column, before the start", RacesModel.SideBySide, small, Board(Midway), null),
                ("focus, column, over", RacesModel.Focus, small, Board(Over), null),
                ("side by side, column, not read", RacesModel.SideBySide, small, Board(Unread), null),
                ("focus, 1440p", RacesModel.Focus, column, Board(), null),
                ("side by side, 1440p", RacesModel.SideBySide, column, Board(), null),
                ("focus, demo size", RacesModel.Focus, new Size(380, 470), Board(), null),
                ("side by side, demo size", RacesModel.SideBySide, new Size(380, 470), Board(), null),
                ("focus, column, no drawing", RacesModel.Focus, small, Board(), o => o.racesTrack = false),
                ("side by side, column, no drawing", RacesModel.SideBySide, small, Board(), o => o.racesTrack = false),
                ("five, list", RacesModel.List, column, Board(Five), null),
                ("five, focus, column", RacesModel.Focus, column, Board(Five), null),
                ("five, side by side, column", RacesModel.SideBySide, column, Board(Five), null),
                ("five, side by side", RacesModel.SideBySide, new Size(864, 400), Board(Five), null),
                ("small, list", RacesModel.List, new Size(240, 340), Board(Start), null),
                ("small, focus", RacesModel.Focus, new Size(240, 340), Board(Start), null),
                ("small, side by side", RacesModel.SideBySide, new Size(240, 340), Board(Start), null),
                ("square, focus", RacesModel.Focus, new Size(480, 480), Board(Midway), null),
            };
            var saved = BoxPainter.Options;
            var timing = new StringBuilder();
            var wrong = new List<string>();
            try
            {
                foreach (var cards in new[] { true, false })
                {
                    var style = Look(s =>
                    {
                        if (cards) s.look = nameof(BoxLookStyle.Cards);
                    });
                    using (var sheet = new Bitmap(2460, 4900, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(sheet))
                    using (var font = new Font("Segoe UI", 11f))
                    {
                        var all = new Rectangle(Point.Empty, sheet.Size);
                        using (var sky = new LinearGradientBrush(all, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f)) g.FillRectangle(sky, all);
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        int x = 10, y = 10, high = 0;
                        foreach (var look in looks)
                        {
                            if (x + look.size.Width > sheet.Width)
                            {
                                x = 10;
                                y += high + 34;
                                high = 0;
                            }
                            var options = new BoxOptions { races = look.model.ToString(), racesOffMeta = look.board.OffMeta };
                            look.set?.Invoke(options);
                            BoxPainter.Options = options;
                            var frame = new Frame { Races = look.board };
                            using (var box = Box(BoxKind.Races, look.size, frame, style)) g.DrawImage(box, x, y);
                            // Where the box takes the mouse: it must lie on the button drawn.
                            if (BoxPainter.RacesButton is RectangleF hot)
                                using (var pen = new Pen(Color.FromArgb(120, 255, 0, 255)) { DashStyle = DashStyle.Dot }) g.DrawRectangle(pen, x + hot.X, y + hot.Y, hot.Width, hot.Height);
                            g.DrawString(look.name, font, Brushes.White, x, y + look.size.Height + 4);
                            // Drawn again from its kept picture, and after another board at the same size, the button stays where it is drawn.
                            var place = BoxPainter.RacesButton;
                            using (Box(BoxKind.Races, look.size, frame, style))
                                if (BoxPainter.RacesButton != place) wrong.Add(look.name + " (kept)");
                            using (Box(BoxKind.Races, look.size, new Frame { Races = Board(Midway) }, style))
                                if (BoxPainter.RacesButton != null) wrong.Add(look.name + " (a button with no cars shown)");
                            using (Box(BoxKind.Races, look.size, frame, style))
                                if (BoxPainter.RacesButton != place || look.board.ShowPicks != place.HasValue) wrong.Add(look.name + " (drawn again)");
                            if (place is RectangleF p && !new RectangleF(PointF.Empty, look.size).Contains(p)) wrong.Add(look.name + " (outside the box)");
                            x += look.size.Width + 12;
                            high = Math.Max(high, look.size.Height);
                            timing.AppendLine((cards ? "cards    " : "classic  ") + look.name.PadRight(36) + RacesTime(look.size, frame, style).ToString("0.00", CultureInfo.InvariantCulture) + " ms");
                        }
                        sheet.Save(Path.Combine(folder, (cards ? "card" : "classic") + "-races-states.png"), ImageFormat.Png);
                    }
                }
                BoxPainter.Options = new BoxOptions();
                BoxPainter.RaceIcons(Path.Combine(folder, "races-icons.png"));
            }
            finally
            {
                BoxPainter.Options = saved;
            }
            timing.AppendLine("the button's place: " + (wrong.Count == 0 ? "right in every look" : "WRONG in " + string.Join(", ", wrong)));
            File.WriteAllText(Path.Combine(folder, "races-timing.txt"), timing.ToString());
        }

        private static double RacesTime(Size size, Frame frame, BoxStyle style)
        {
            using (var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(box))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var r = new Rectangle(Point.Empty, size);
                BoxPainter.Paint(BoxKind.Races, g, r, frame, style);
                const int times = 20;
                var clock = Stopwatch.StartNew();
                for (var i = 0; i < times; i++) BoxPainter.Paint(BoxKind.Races, g, r, frame, style);
                return clock.Elapsed.TotalMilliseconds / times;
            }
        }
    }

    internal static partial class BoxPainter
    {
        /// <summary>Every season, weather and time icon with its word, large and at the sizes of the boxes (a check, <see cref="LookChecks"/>).</summary>
        internal static void RaceIcons(string file)
        {
            var sizes = new[] { 64f, 24f, 16f, 12f };
            using (var sheet = new Bitmap(1180, 420, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x10, 0x0f, 0x0f));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                _shadow = false;
                _ink = null;
                void Row<TValue>(int row, string prefix, Action<TValue, float, float, float> draw)
                {
                    var i = 0;
                    foreach (TValue value in Enum.GetValues(typeof(TValue)))
                    {
                        float x = 10 + i++ * 116, y = 10 + row * 136;
                        foreach (var size in sizes)
                        {
                            draw(value, x, y, size);
                            if (size == 64f) x += 70f;
                            else y += size + 6f;
                        }
                        DrawText(g, T.Get(prefix + value), FontOf(12f, false), CardWordsColour, 10 + (i - 1) * 116, 10 + row * 136 + 84);
                    }
                }
                Row<RaceSeason>(0, "races.season.", (v, x, y, size) => SeasonIcon(g, v, x, y, size, faded: false));
                Row<RaceWeather>(1, "races.weather.", (v, x, y, size) => WeatherIcon(g, v, x, y, size, faded: false));
                Row<RaceTime>(2, "races.time.", (v, x, y, size) => TimeIcon(g, v, x, y, size, faded: false));
                sheet.Save(file, ImageFormat.Png);
            }
        }
    }
}
