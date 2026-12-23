using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The delta bar's card models in pictures (2026-12-19), from <c>--preview-delta &lt;folder&gt;</c>: never a window, so safe with
    /// the game open. delta-cards-pt.png and -en.png: both models over a dark and a bright scene in the moments that differ
    /// (gaining, losing, zero, nothing to compare with, past the scale; none, one, two and three sectors done).
    /// delta-cards-sizes.png: each from 1.5 times the demo's size down to the smallest. delta-cards-options.png: the player's
    /// options on them. delta-tiles.png: the page's miniatures. delta-cards-timing.txt: what a picture costs, and whether the
    /// kept still layer changes any pixel.
    /// </summary>
    internal static class DeltaCardChecks
    {
        private static readonly DeltaModel[] Models = { DeltaModel.Card, DeltaModel.CardWide };

        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var portuguese = T.Portuguese;
            try
            {
                foreach (var pt in new[] { true, false })
                {
                    T.Use(pt ? "pt" : "en");
                    Moments(Path.Combine(folder, pt ? "delta-cards-pt.png" : "delta-cards-en.png"));
                    Options(Path.Combine(folder, pt ? "delta-cards-options-pt.png" : "delta-cards-options-en.png"));
                    TwoRefs(Path.Combine(folder, pt ? "delta-cards-two-pt.png" : "delta-cards-two-en.png"));
                    Fonts(Path.Combine(folder, pt ? "delta-fonts-pt.png" : "delta-fonts-en.png"));
                }
                T.Use("pt");
                Sizes(Path.Combine(folder, "delta-cards-sizes.png"));
                Tiles(Path.Combine(folder, "delta-tiles.png"));
                File.WriteAllText(Path.Combine(folder, "delta-cards-timing.txt"), Timing());
            }
            finally
            {
                T.Use(portuguese ? "pt" : "en");
            }
        }

        private static DeltaBarDesign Design(DeltaModel model, Action<DeltaBarDesign>? change = null)
        {
            var d = new DeltaBarDesign { model = model.ToString() };
            change?.Invoke(d);
            d.Clean();
            return d;
        }

        /// <summary>A moment: the gap to the upper reference and the sectors done.</summary>
        private static DeltaBarReading At(float? gap, int current, params float?[] sectors)
        {
            var upper = gap.HasValue ? new RefGap { Delta = gap.Value, Time = 102.318f, IsLap = true } : null;
            var r = DeltaBarReading.Of(DeltaTop.CarBest, upper, gap.HasValue ? new RefGap { Delta = gap.Value - 0.4f, Time = 102.9f, IsLap = true } : null);
            r.Sectors = new SectorGaps { Current = current, Finished = current < 0 && gap.HasValue };
            for (var i = 0; i < sectors.Length; i++) r.Sectors.Gaps[i] = sectors[i];
            return r;
        }

        /// <summary>The sectors still the lap before's (2026-12-20).</summary>
        private static DeltaBarReading Held(DeltaBarReading r, params int[] sectors)
        {
            foreach (var k in sectors) r.Sectors.Held[k] = true;
            return r;
        }

        private static void Dark(Graphics g, RectangleF area)
        {
            using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f)) g.FillRectangle(sky, area);
        }

        private static void Bar(Graphics g, DeltaBarDesign d, DeltaBarReading r, float x, float y, float width, double time = 0.3)
        {
            var size = new Size((int)Math.Round(width), (int)Math.Round(width * d.Aspect));
            using (var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            {
                using (var pg = Graphics.FromImage(picture))
                {
                    pg.SmoothingMode = SmoothingMode.AntiAlias;
                    DeltaBarPainter.Paint(pg, new RectangleF(0f, 0f, size.Width, size.Height), d, r, time);
                }
                g.DrawImage(picture, (int)x, (int)y, size.Width, size.Height);
            }
        }

        private static void Moments(string file)
        {
            var moments = new (string name, DeltaBarReading reading)[]
            {
                ("gaining, two sectors done", At(-0.214f, 2, -0.11f, -0.10f)),
                ("losing, one done", At(0.482f, 1, 0.31f)),
                ("zero, none done", At(0.001f, 0)),
                ("no reference yet", At(null, -1)),
                ("past the scale, the finished lap's three", At(2.63f, -1, 0.92f, -0.04f, 1.75f)),
                ("the lap before's two held, this lap's first done", Held(At(-0.12f, 1, -0.08f, 0.21f, -0.35f), 1, 2)),
            };
            const int gap = 20, caption = 22, high = 210;
            var widths = new[] { 576, 768 };
            using (var sheet = new Bitmap((widths[0] + widths[1] + gap * 2) * 2 + gap, moments.Length * (high + caption) + gap, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 11f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                var half = sheet.Width / 2f;
                for (var row = 0; row < moments.Length; row++)
                {
                    var y = row * (high + caption);
                    for (var side = 0; side < 2; side++)
                    {
                        var area = new RectangleF(side * half, y, half, high);
                        if (side == 0) Dark(g, area);
                        else DeltaBarPainter.Scene(g, area, night: false);
                        var x = area.Left + gap;
                        for (var i = 0; i < Models.Length; i++)
                        {
                            Bar(g, Design(Models[i], d => d.Box.opacity = side == 0 ? 0.94f : 0.35f), moments[row].reading, x, y + gap, widths[i]);
                            x += widths[i] + gap;
                        }
                    }
                    g.DrawString(moments[row].name, font, Brushes.White, 6f, y + high);
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }

        private static void Sizes(string file)
        {
            const int gap = 20;
            using (var sheet = new Bitmap(3300, 940, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                var y = 0;
                foreach (var model in Models)
                    foreach (var bright in new[] { false, true })
                    {
                        var d = Design(model, o => o.Box.opacity = bright ? 0.35f : 0.94f);
                        var area = new RectangleF(0f, y, sheet.Width, 235f);
                        if (bright) DeltaBarPainter.Scene(g, area, night: false);
                        else Dark(g, area);
                        var x = gap;
                        foreach (var k in new[] { 1.5f, 1f, 0.63f, 0.6f, DeltaBarPainter.MinScale })
                        {
                            var width = (int)Math.Ceiling(d.CanvasWidth * k);
                            // Around 0.62 the small texts go.
                            if (x + width + gap > sheet.Width) break;
                            Bar(g, d, At(-0.214f, 2, -0.11f, -0.10f), x, y + gap / 2, width);
                            x += width + gap;
                        }
                        y += 235;
                    }
                sheet.Save(file, ImageFormat.Png);
            }
        }

        private static void Options(string file)
        {
            var long1 = DeltaBarReading.Of(DeltaTop.Imported, new RefGap { Delta = -12.345f, Time = 100f, IsLap = true, Source = new LapReference { Driver = "Tunador 1 com um nome bem comprido que não cabe" } }, null);
            long1.Sectors = new SectorGaps { Current = 2 };
            long1.Sectors.Gaps[0] = -11.2f;
            long1.Sectors.Gaps[1] = 10.35f;
            var looks = new (string name, Action<DeltaBarDesign> set, DeltaBarReading reading)[]
            {
                ("estimated lap", d => d.cardEstimate = true, At(-0.214f, 2, -0.11f, -0.10f)),
                ("3 decimals, scale 1 s, even", d => { d.decimals = 3; d.range = 1f; d.light = nameof(DeltaLight.Even); }, At(-0.214f, 2, -0.11f, -0.10f)),
                ("scale 5 s, tip only, blue and yellow", d => { d.range = 5f; d.light = nameof(DeltaLight.Tip); DeltaPalette.All[3].ApplyTo(d); }, At(3.4f, 1, 3.1f)),
                ("no names, no seconds", d => { d.showNames = false; d.scaleNumbers = false; }, At(-0.734f, 1, -0.51f)),
                ("his colours for text, ruler and times", d => { d.textColour = "#FFFFD9A0"; d.scaleColour = "#FF6FB7FF"; d.accentColour = "#FFFF77CC"; d.cardEstimate = true; }, At(0.482f, 1, 0.31f)),
                ("no card behind, strong outline, two held", d => { d.Box.fill = nameof(BoxFill.None); d.outline = nameof(DeltaOutline.Strong); }, Held(At(0.482f, 1, 0.31f, -0.2f, 0.4f), 1, 2)),
                ("soft shadow behind", d => d.Box.fill = nameof(BoxFill.Shadow), At(-0.734f, 1, -0.51f)),
                ("long name, long numbers, first lap", d => { d.top = nameof(DeltaTop.Imported); d.decimals = 3; d.cardEstimate = true; }, long1),
            };
            const int gap = 16, caption = 22, high = 180, columns = 2;
            const int tile = 440 + 694 + gap * 3;
            using (var sheet = new Bitmap(tile * columns, (looks.Length + 1) / columns * (high + caption), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 11f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < looks.Length; i++)
                {
                    var area = new RectangleF(i % columns * tile, i / columns * (high + caption), tile, high);
                    DeltaBarPainter.Scene(g, area, night: false);
                    Bar(g, Design(DeltaModel.Card, looks[i].set), looks[i].reading, area.Left + gap, area.Top + gap, 440f);
                    Bar(g, Design(DeltaModel.CardWide, looks[i].set), looks[i].reading, area.Left + gap * 2 + 440, area.Top + gap, 694f);
                    g.DrawString(looks[i].name, font, Brushes.White, area.Left + 6f, area.Bottom);
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }

        /// <summary>
        /// The cards following two references (2026-12-20): both models over a dark and a bright scene in the moments that differ
        /// (both ahead, one ahead and one behind, the session's first lap, the upper one with no lap yet, past the scale), at
        /// their size and at their smallest; then with the estimated lap, without names, and the classic box's three fills.
        /// </summary>
        private static void TwoRefs(string file)
        {
            DeltaBarReading Two(float? upper, float? session, int current, params float?[] sectors)
            {
                var r = DeltaBarReading.Of(DeltaTop.CarBest, upper.HasValue ? new RefGap { Delta = upper.Value, Time = 102.318f, IsLap = true } : null,
                                           session.HasValue ? new RefGap { Delta = session.Value, Time = 103.120f, IsLap = true } : null);
                r.Sectors = new SectorGaps { Current = current };
                for (var i = 0; i < sectors.Length; i++) r.Sectors.Gaps[i] = sectors[i];
                return r;
            }
            var moments = new (string name, DeltaBarReading reading, Action<DeltaBarDesign>? set)[]
            {
                ("ahead of both", Two(-0.214f, -0.633f, 2, -0.11f, -0.10f), null),
                ("behind the best, ahead of the session", Two(0.482f, -0.271f, 1, 0.31f), null),
                ("first lap of the session", Two(-0.35f, null, 1, -0.2f), null),
                ("no lap with this car yet (upper waits)", Two(null, 0.12f, 0), null),
                ("past the scale on both", Two(2.63f, -2.2f, -1, 0.92f, -0.04f), null),
                ("estimated lap, previous lap above", Two(-0.214f, -0.633f, 2, -0.11f, -0.10f), d => { d.cardEstimate = true; d.top = nameof(DeltaTop.Previous); }),
                ("no names, no seconds", Two(0.482f, -0.271f, 1, 0.31f), d => { d.showNames = false; d.scaleNumbers = false; }),
                ("no card behind, soft outline", Two(-0.214f, 0.633f, 2, -0.11f, -0.10f), d => d.Box.fill = nameof(BoxFill.None)),
            };
            const int gap = 20, caption = 22;
            var widths = new[] { 576, 768 };
            var small = new[] { (int)Math.Ceiling(DeltaBarDesign.CardWidth * DeltaBarPainter.MinScale), (int)Math.Ceiling(DeltaBarDesign.CardWideWidth * DeltaBarPainter.MinScale) };
            var high = (int)Math.Ceiling(widths[0] * Design(DeltaModel.Card, d => { d.cardTwoRefs = true; d.cardEstimate = true; }).Aspect) + gap;
            var half = widths[0] + widths[1] + small[0] + small[1] + gap * 5;
            using (var sheet = new Bitmap(half * 2, moments.Length * (high + caption), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 11f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var row = 0; row < moments.Length; row++)
                {
                    var y = row * (high + caption);
                    for (var side = 0; side < 2; side++)
                    {
                        var area = new RectangleF(side * half, y, half, high);
                        if (side == 0) Dark(g, area);
                        else DeltaBarPainter.Scene(g, area, night: false);
                        var x = area.Left + gap;
                        for (var i = 0; i < Models.Length; i++)
                            foreach (var width in new[] { widths[i], small[i] })
                            {
                                var d = Design(Models[i], o =>
                                {
                                    o.cardTwoRefs = true;
                                    o.Box.opacity = side == 0 ? 0.94f : 0.35f;
                                    moments[row].set?.Invoke(o);
                                });
                                Bar(g, d, moments[row].reading, x, y + gap / 2, width);
                                x += width + gap;
                            }
                    }
                    g.DrawString(moments[row].name, font, Brushes.White, 6f, y + high);
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }

        /// <summary>
        /// The older models in the boxes' fonts (2026-12-20): each model in the bar's own and in several of the list (the dot
        /// matrix, the cards', the app's other ones, one of Windows'), at its size and at its smallest, with another player's
        /// long name on the last row.
        /// </summary>
        private static void Fonts(string file)
        {
            var faces = new[] { "", BoxFonts.Dots, "Barlow Condensed SemiBold", "Space Mono", "Orbitron Medium", "Rajdhani SemiBold", "Oswald Medium", "Georgia" };
            var older = new[] { DeltaModel.Ruler, DeltaModel.TwoRulers, DeltaModel.Marker, DeltaModel.Fill, DeltaModel.Compact };
            var reading = DeltaBarDemo.Still(DeltaTop.CarBest);
            var imported = DeltaBarReading.Of(DeltaTop.Imported, new RefGap { Delta = -0.734f, Time = 100.874f, IsLap = true, Source = new LapReference { Driver = "Tunador 1 com um nome bem comprido" }, Mark = ConditionMark.NotKnown },
                                              new RefGap { Delta = 0.215f, Time = 103.12f, IsLap = true, Mark = ConditionMark.Other });
            const int gap = 16, caption = 20, normal = 576;
            var rows = new System.Collections.Generic.List<(string name, DeltaBarDesign design, DeltaBarReading reading)>();
            foreach (var face in faces)
                foreach (var model in older)
                    rows.Add((model + " · " + (face.Length == 0 ? "bar's own" : face), Design(model, d => d.typeface = face), reading));
            foreach (var face in new[] { "", "Orbitron Medium", BoxFonts.Dots })
                foreach (var model in new[] { DeltaModel.Ruler, DeltaModel.TwoRulers, DeltaModel.Compact })
                    rows.Add((model + " · " + (face.Length == 0 ? "bar's own" : face) + " · long imported name, condensed", Design(model, d =>
                    {
                        d.typeface = face;
                        d.top = nameof(DeltaTop.Imported);
                        d.font = nameof(DeltaFont.Condensed);
                    }), imported));
            var columns = older.Length;
            var tile = normal + (int)Math.Ceiling(DeltaBarDesign.Width * DeltaBarPainter.MinScale) + gap * 3;
            var tallest = 0;
            foreach (var row in rows) tallest = Math.Max(tallest, (int)Math.Ceiling(normal * row.design.Aspect));
            var lines = (rows.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(tile * columns, lines * (tallest + caption + gap), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 10f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < rows.Count; i++)
                {
                    var area = new RectangleF(i % columns * tile, i / columns * (tallest + caption + gap), tile, tallest + gap);
                    DeltaBarPainter.Scene(g, area, night: false);
                    var d = rows[i].design;
                    Bar(g, d, rows[i].reading, area.Left + gap, area.Top + gap / 2, normal);
                    Bar(g, d, rows[i].reading, area.Left + gap * 2 + normal, area.Top + gap / 2, (float)Math.Ceiling(d.CanvasWidth * DeltaBarPainter.MinScale));
                    g.DrawString(rows[i].name, font, Brushes.White, area.Left + 6f, area.Bottom + 2f);
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }

        private static void Tiles(string file)
        {
            using (var tiles = new Ui.DeltaModelTiles { Width = Ui.Theme.S(300), BackColor = Ui.Theme.Surface })
            {
                tiles.Height = tiles.HeightFor(tiles.Width);
                tiles.SetQuietly(nameof(DeltaModel.Card));
                using (var picture = new Bitmap(tiles.Width, tiles.Height))
                {
                    tiles.DrawToBitmap(picture, new Rectangle(Point.Empty, tiles.Size));
                    picture.Save(file, ImageFormat.Png);
                }
            }
        }

        /// <summary>The time a picture takes as the gap moves, at the default place's size on two screens, kept and whole; and the pixels the kept layer changes.</summary>
        private static string Timing()
        {
            var report = new StringBuilder();
            var kept = DeltaBarPainter.KeepStill;
            try
            {
                foreach (DeltaModel model in Enum.GetValues(typeof(DeltaModel)))
                    foreach (var width in new[] { 576, 768, 1032 })
                    {
                        var d = Design(model);
                        var size = new Size(width, (int)Math.Round(width * d.Aspect));
                        var times = new double[2];
                        var differ = 0;
                        using (var a = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                        using (var b = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                            for (var round = 0; round < 2; round++)
                                for (var i = 0; i < 150; i++)
                                {
                                    var reading = DeltaBarDemo.At(i * 0.05, DeltaTop.CarBest);
                                    for (var keep = 0; keep < 2; keep++)
                                    {
                                        DeltaBarPainter.KeepStill = keep == 1;
                                        var clock = Stopwatch.StartNew();
                                        using (var g = Graphics.FromImage(keep == 1 ? a : b))
                                        {
                                            g.Clear(Color.Transparent);
                                            g.SmoothingMode = SmoothingMode.AntiAlias;
                                            DeltaBarPainter.Paint(g, new RectangleF(0f, 0f, size.Width, size.Height), d, reading, i * 0.05);
                                        }
                                        if (round == 1) times[keep] += clock.Elapsed.TotalMilliseconds;
                                    }
                                    if (round == 1 && i % 50 == 0) differ += Differences(a, b);
                                }
                        report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-10} {1,4}x{2,-4} kept {3:0.00} ms, whole {4:0.00} ms, pixels that differ by more than 2: {5}",
                                                        model, size.Width, size.Height, times[1] / 150, times[0] / 150, differ));
                    }
            }
            finally
            {
                DeltaBarPainter.KeepStill = kept;
            }
            return report.ToString();
        }

        private static int Differences(Bitmap a, Bitmap b)
        {
            var n = 0;
            for (var y = 0; y < a.Height; y++)
                for (var x = 0; x < a.Width; x++)
                {
                    var p = a.GetPixel(x, y);
                    var q = b.GetPixel(x, y);
                    if (Math.Abs(p.A - q.A) > 2 || (p.A > 8 && (Math.Abs(p.R - q.R) > 2 || Math.Abs(p.G - q.G) > 2 || Math.Abs(p.B - q.B) > 2))) n++;
                }
            return n;
        }
    }
}
