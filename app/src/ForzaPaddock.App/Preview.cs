using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Text;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Screens;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// <c>ForzaPaddock.exe --preview &lt;folder&gt; [laps folder]</c>: draws every box (with a moment of a
    /// made-up lap) and the main window to PNG files, to review the look without the game. Then exits.
    /// </summary>
    internal static class Preview
    {
        /// <summary>
        /// <c>--preview-3d &lt;folder&gt; [laps folder]</c>: opens the 3D analysis and saves pictures of some
        /// graphs to &lt;folder&gt;, then exits. Without a laps folder it records three made-up laps into
        /// &lt;folder&gt;\laps first; with one, it only reads the laps there (use a copy).
        /// </summary>
        public static void Render3D(string folder, string? lapsFrom = null)
        {
            Directory.CreateDirectory(folder);
            var store = new LapStore(lapsFrom ?? Path.Combine(folder, "laps"));
            if (lapsFrom == null)
            {
                if (Directory.Exists(store.Folder))
                    foreach (var f in Directory.GetFiles(store.Folder, "*.json")) File.Delete(f);
                var tracker = new LapTracker();
                tracker.LapFinished += store.Save;
                foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f)) tracker.Update(p);
            }

            // A copy of the laps with a "-imported" folder beside it: the view as in the app, with other
            // players' laps and the export and import buttons; a main window kept hidden lends it the lists.
            MainForm? app = null;
            if (lapsFrom != null && Directory.Exists(store.Folder.TrimEnd('\\', '/') + "-imported"))
            {
                app = new MainForm(startHidden: true, preview: true, lapsFolder: lapsFrom);
                app.FillRoutesNow();
            }
            var form = new AnalysisForm(app?.Laps ?? store, app) { Size = new Size(1400, 860), StartPosition = FormStartPosition.CenterScreen };
            var done = false;
            form.Shown3D += async (s, e) =>
            {
                if (done) return;
                done = true;
                await System.Threading.Tasks.Task.Delay(1200);
                await form.CaptureAsync(Path.Combine(folder, "analysis-pedals.png"));
                // Speed on too: two channels at once, each with its own top line.
                await form.PressAsync("7");
                await System.Threading.Tasks.Task.Delay(600);
                await form.CaptureAsync(Path.Combine(folder, "analysis-two-channels.png"));
                // A moment 45% into the lap: the two cars apart, the readout and the 2D strips.
                await form.Core!.ExecuteScriptAsync("(() => { const r = document.querySelector('.timeline input[type=range]'); r.value = '450'; r.dispatchEvent(new Event('input')); })()");
                await System.Threading.Tasks.Task.Delay(600);
                await form.CaptureAsync(Path.Combine(folder, "analysis-cars.png"));
                await form.PressAsync("s");
                await System.Threading.Tasks.Task.Delay(800);
                await form.CaptureAsync(Path.Combine(folder, "analysis-split.png"));
                await form.PressAsync("s");
                await form.PressAsync(" ");
                await System.Threading.Tasks.Task.Delay(1500);
                await form.CaptureAsync(Path.Combine(folder, "analysis-playing.png"));
                await form.PressAsync(" ");
                await form.PressAsync("7");
                // Slip on: its curtains and the limit beside the chips.
                await form.PressAsync("8");
                await System.Threading.Tasks.Task.Delay(800);
                await form.CaptureAsync(Path.Combine(folder, "analysis-slip.png"));
                await form.PressAsync("8");
                // Balance and front tyres on, each with its limit beside the chips; balance from 0.30.
                await form.PressAsync("2");
                await form.PressAsync("5");
                await form.Core!.ExecuteScriptAsync("(() => { const r = document.querySelector('.limit input'); if (!r) return; r.value = '0.3'; r.dispatchEvent(new Event('input')); })()");
                await System.Threading.Tasks.Task.Delay(800);
                await form.CaptureAsync(Path.Combine(folder, "analysis-limits.png"));
                await form.Core!.ExecuteScriptAsync("(() => { const r = document.querySelector('.limit input'); if (!r) return; r.value = '0'; r.dispatchEvent(new Event('input')); })()");
                await form.PressAsync("2");
                await form.PressAsync("5");
                // The first wall hit of lap A, from its mark over the timeline: the cars there and the readout.
                var hit = await form.Core!.ExecuteScriptAsync("(() => { const m = [...document.querySelectorAll('.marks .mark')].pop(); if (!m) return false; m.click(); return true; })()");
                if (hit == "true")
                {
                    await System.Threading.Tasks.Task.Delay(800);
                    await form.CaptureAsync(Path.Combine(folder, "analysis-hit.png"));
                }
                // The box of 2D readings, with more of them on, and the strips under the 3D view.
                await form.Core!.ExecuteScriptAsync("document.querySelector('.views button[aria-haspopup]').click()");
                await System.Threading.Tasks.Task.Delay(300);
                await form.Core!.ExecuteScriptAsync(
                    "(() => { for (const id of ['Giro', 'RPM', 'Aceleração lateral', 'Lateral g', 'Temperatura DE', 'Temperature FL'])" +
                    " for (const b of document.querySelectorAll('.pop .chip')) if (b.textContent === id) b.click(); })()");
                await System.Threading.Tasks.Task.Delay(400);
                await form.CaptureAsync(Path.Combine(folder, "analysis-2d-box.png"));
                await form.PressAsync("Escape");
                await System.Threading.Tasks.Task.Delay(400);
                await form.CaptureAsync(Path.Combine(folder, "analysis-2d.png"));
                // The lap picker, open on top of the view.
                await form.Core!.ExecuteScriptAsync("document.querySelector('.pick.a').click()");
                await System.Threading.Tasks.Task.Delay(400);
                await form.CaptureAsync(Path.Combine(folder, "analysis-picker.png"));
                // Lap A on another track, if there is one: the view must turn to it.
                var moved = await form.Core!.ExecuteScriptAsync(
                    "(() => { const tracks = [...document.querySelectorAll('.pop .track')];" +
                    " const other = tracks.find((t) => !t.querySelector('.lap.on'));" +
                    " const lap = other && other.querySelector('.lap'); if (!lap) return false; lap.click(); return true; })()");
                if (moved == "true")
                {
                    await System.Threading.Tasks.Task.Delay(1500);
                    await form.CaptureAsync(Path.Combine(folder, "analysis-other-track.png"));
                }
                if (app != null)
                {
                    // Another player's lap as lap B: A on the track of the first imported lap, then B's list.
                    var onTrack = await form.Core!.ExecuteScriptAsync(
                        "(() => { document.querySelector('.pick.a').click();" +
                        " const t = [...document.querySelectorAll('.pop .track')].find((x) => x.querySelector('.lap.theirs'));" +
                        " const own = t && [...t.querySelectorAll('.lap')].find((l) => !l.classList.contains('theirs'));" +
                        " if (!own) return false; own.click(); return true; })()");
                    if (onTrack == "true")
                    {
                        await System.Threading.Tasks.Task.Delay(1500);
                        await form.Core!.ExecuteScriptAsync("document.querySelector('.pick.b').click()");
                        await System.Threading.Tasks.Task.Delay(400);
                        await form.CaptureAsync(Path.Combine(folder, "analysis-picker-imported.png"));
                        await form.Core!.ExecuteScriptAsync(
                            "(() => { const l = [...document.querySelectorAll('.pop .lap')].find((x) => x.classList.contains('theirs')); if (l) l.click(); })()");
                        await System.Threading.Tasks.Task.Delay(1500);
                        await form.CaptureAsync(Path.Combine(folder, "analysis-imported-b.png"));
                    }
                }
                form.Close();
            };
            var timeout = new Timer { Interval = 45000 };
            timeout.Tick += (s, e) => form.Close();
            timeout.Start();
            Application.Run(form);
            app?.Dispose();
            GC.KeepAlive(timeout);
        }

        /// <summary>
        /// <c>--routes-check &lt;laps folder&gt; &lt;report&gt;</c>: names every lap of the folder by the
        /// shape of its line, as the lap list and the 3D analysis do, and writes the closest route and its
        /// score for each, accepted or not (ADR-0021). Only reads the laps; use a copy all the same.
        /// </summary>
        public static void RoutesCheck(string lapsFrom, string report)
        {
            var store = new LapStore(lapsFrom);
            var matcher = RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json"));
            var rows = new List<(string name, string line)>();
            foreach (var info in store.List())
            {
                var text = store.Read(info.file);
                var lap = text == null ? null : Json.Read<RecordedLap>(text);
                if (lap == null) continue;
                var route = matcher.Closest(RouteMatcher.Line(lap), info.isLap, out var score);
                var name = route?.name ?? "-";
                var verdict = score <= RouteMatcher.Limit ? "ok" : "custom";
                rows.Add((name, string.Format(CultureInfo.InvariantCulture, "{0,-7} {1,-24} {2,6:0.000}  {3,-7} {4,6:0} m  {5}  {6}",
                    info.isLap ? "circuit" : "sprint", name, score, verdict, info.metres, info.recordedAt, info.file)));
            }
            var lines = new List<string> { matcher.Count + " route shapes; limit " + RouteMatcher.Limit.ToString(CultureInfo.InvariantCulture) };
            lines.AddRange(rows.OrderBy(r => r.name, StringComparer.Ordinal).Select(r => r.line));
            File.WriteAllLines(report, lines);
        }

        /// <summary>
        /// <c>--ocr &lt;folder&gt; &lt;image&gt;…</c>: reads screenshots as the app reads the game's screen
        /// (lime frame, OCR, screen rules, the site's data) and writes, per image, what it understood and
        /// the tunes box it would show. For checking the screen rules on captures, without the game.
        /// </summary>
        public static void Ocr(string folder, string[] images)
        {
            Directory.CreateDirectory(folder);
            var ocr = new OcrReader();
            var catalog = new CatalogStore().LoadNow();
            var report = new StringBuilder();
            var names = new Core.Races.RouteNames(RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json")).Routes.Values);
            report.AppendLine("OCR: " + (ocr.Available ? ocr.Language : "not available") + " · site data: " + (catalog == null ? "none" : catalog.cars.Count + " cars, " + catalog.tunes.Count + " tunes"));
            foreach (var image in images)
            {
                var pixels = OcrReader.LoadImage(image, out var width, out var height);
                var highlight = Highlight.Find(pixels, width, height, width * 4);
                var context = ScreenWatcher.Read(ocr, pixels, width, height, width * 4, catalog);
                var info = context.Info;
                report.AppendLine();
                report.AppendLine(Path.GetFileName(image) + " (" + width + "x" + height + ")");
                report.AppendLine("  frame: " + (highlight.HasValue ? highlight.Value.X + "," + highlight.Value.Y + " " + highlight.Value.Width + "x" + highlight.Value.Height : "none"));
                report.AppendLine("  screen: " + info.Kind + " · car read: " + info.CarYear + " " + info.CarText);
                if (info.Kind == ScreenKind.Tunes) report.AppendLine("  tune read: " + info.TuneName + " · by " + info.TuneCreator);
                report.AppendLine("  car found: " + (context.Car?.name ?? "-") + " · tunes: " + context.Tunes.Count + (context.Verdict != null ? " · verdict: " + context.Verdict.Match : ""));
                var lines = ocr.Read(pixels, width, height);
                // What the owner's sheet mode would take from this screen (ADR-0033).
                if (info.Kind == ScreenKind.Tunes)
                {
                    var details = Core.Sheet.DetailsReader.Read(lines, height);
                    var badge = Core.Sheet.DetailsReader.NewBadge(lines, width, height);
                    var fromBadge = badge.HasValue ? Core.Sheet.DetailsReader.ClassAndPi(ocr.ReadPart(pixels, width, height, width * 4, badge.Value, 3f)) : null;
                    var fromCard = highlight.HasValue ? Core.Sheet.DetailsReader.ClassAndPi(ocr.ReadPart(pixels, width, height, width * 4, highlight.Value)) : null;
                    string Pi((string? Class, int Pi)? p) => p.HasValue ? (p.Value.Class ?? "?") + " " + p.Value.Pi : "-";
                    report.AppendLine("  sheet: created " + (details.Created ?? "-") + " · power " + (details.Power ?? "-") + " · weight " + (details.Weight ?? "-")
                        + " · suspension " + (details.Suspension ?? "-") + " · tyres " + (details.Tyres ?? "-") + " · drive " + (details.Drivetrain ?? "-")
                        + " · badge " + Pi(fromBadge) + " · card " + Pi(fromCard)
                        + " · surfaces " + string.Join("+", Core.Sheet.SheetRules.Surfaces(info.TuneName ?? "")));
                }
                if (Core.Sheet.ShareCodeReader.Title(lines) is Core.Screens.OcrLine codeTitle)
                {
                    var whole = Core.Sheet.ShareCodeReader.Read(lines, width, height);
                    var part = Core.Sheet.ShareCodeReader.Code(ocr.ReadPart(pixels, width, height, width * 4, Core.Sheet.ShareCodeReader.Area(codeTitle, width, height)));
                    report.AppendLine("  share code: " + (whole ?? "-") + " · read again: " + (part ?? "-"));
                }
                // Every line, with where it is: to write the rules of a new screen from a print.
                if (Environment.GetEnvironmentVariable("FP_OCR_LINES") == "1")
                {
                    foreach (var line in lines)
                        report.AppendLine("    | " + line.Text + " @" + (int)line.Box.X + "," + (int)line.Box.Y + " " + (int)line.Box.Width + "x" + (int)line.Box.Height);
                    // The chosen card read again on its own, larger, as the app does when its name was missed.
                    if (highlight.HasValue)
                        foreach (var line in ocr.ReadPart(pixels, width, height, width * 4, highlight.Value))
                            report.AppendLine("    card | " + line.Text + " @" + (int)line.Box.X + "," + (int)line.Box.Y + " " + (int)line.Box.Width + "x" + (int)line.Box.Height);
                }
                // A championship screen (ADR-0030): what was read, and the races box drawn over the print.
                var race = Core.Races.RaceReader.Read(lines, width, height, names);
                if (race != null && race.Kind == Core.Races.RaceScreenKind.SignUp && race.Header.HasValue)
                    race.Class = Core.Races.ClassBadge.Find(pixels, width, height, width * 4, race.Header.Value);
                if (race != null) Core.Races.RaceReader.ReadSeasons(race, pixels, width, height, width * 4);
                report.AppendLine("  races: " + (race == null ? "-" : race.Kind + " " + race.Number + "/" + race.Total + " · class " + (race.Class ?? "-") + (race.Pi.HasValue ? " " + race.Pi : "") + " · "
                    + string.Join(" | ", race.Rows.Select(r => (r.Route?.name ?? "?") + " " + (r.Km?.ToString("0.0", CultureInfo.InvariantCulture) ?? "-") + " km" + (r.Laps.HasValue ? " " + r.Laps + " laps" : "") + (r.Conditions.Any ? " " + r.Conditions : "")))));
                if (race != null)
                {
                    var tracker = new Core.Races.ChampionshipTracker();
                    tracker.Seen(race, DateTime.UtcNow);
                    var board = RacesWatch.FromView(tracker.View(DateTime.UtcNow)!, new BoxOptions());
                    using (var shot = FromPixels(pixels, width, height))
                    using (var g = Graphics.FromImage(shot))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        var b = Preset.Placement(BoxKind.Races);
                        var r = new Rectangle((int)(b.X * width), (int)(b.Y * height), (int)(b.Width * width), (int)(b.Height * height));
                        using (var box = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb))
                        {
                            using (var bg = Graphics.FromImage(box))
                            {
                                bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                BoxPainter.Paint(BoxKind.Races, bg, new Rectangle(Point.Empty, r.Size), new Frame { Races = board });
                            }
                            g.DrawImage(box, r.Location);
                        }
                        shot.Save(Path.Combine(folder, Path.GetFileNameWithoutExtension(image) + "-races.png"), ImageFormat.Png);
                    }
                }
                using (var box = new Bitmap(560, 360, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(box))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        BoxPainter.Paint(BoxKind.Tunes, g, new Rectangle(Point.Empty, box.Size), new Frame { Screen = context });
                    }
                    box.Save(Path.Combine(folder, Path.GetFileNameWithoutExtension(image) + "-tunes.png"), ImageFormat.Png);
                }
            }
            File.WriteAllText(Path.Combine(folder, "ocr-report.txt"), report.ToString(), new UTF8Encoding(false));
        }

        private static void SpeedoSheet(string path, Core.Speedo.SpeedoReading reading, IReadOnlyList<Core.Speedo.SpeedoDesign>? only = null)
        {
            const int tile = 360;
            const int columns = 4;
            var styles = only ?? Core.Speedo.SpeedoStyles.BuiltIn;
            var rows = (styles.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(tile * columns, (tile + 28) * rows, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                var units = new Speedo.SpeedoUnits();
                for (var i = 0; i < styles.Count; i++)
                {
                    var area = new RectangleF(i % columns * tile, i / columns * (tile + 28), tile, tile);
                    Speedo.SpeedoPainter.Backdrop(g, RectangleF.Inflate(area, -6f, -6f));
                    Speedo.SpeedoPainter.Paint(g, RectangleF.Inflate(area, -16f, -16f), styles[i], reading, 0.0, units);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(Ui.Workbench.Shown(styles[i]) + " · " + styles[i].layout, font, Brushes.White, area.Left + 8f, area.Bottom + 4f);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>
        /// The Legacy speedometer at the moments of the owner's prints of 2026-12-04 (standing in first, 219
        /// km/h in eighth, 22 km/h spinning in third at the limiter), the same in mph, and braking with ABS.
        /// </summary>
        private static void LegacySheet(string path)
        {
            var style = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.Layout == Core.Speedo.SpeedoLayout.Legacy);
            Core.Speedo.SpeedoReading At(float rpm, float trail, float kmh, int gear, float throttle, bool abs = false) => new Core.Speedo.SpeedoReading
            {
                // The game sends 9,000 as the max of an engine that cuts near 8,300 and peaks near 7,500: red
                // from the peak, as in the owner's prints of 2026-12-04.
                Rpm = rpm, TrailRpm = trail, MaxRpm = 9000f, LimiterRpm = 8300f, RedRpm = 7490f, IdleRpm = 900f, Speed = kmh / 3.6f, Gear = gear, Throttle = throttle, Abs = abs,
                CarOrdinal = 1,
            };
            var moments = new (string name, Core.Speedo.SpeedoReading reading, bool mph)[]
            {
                ("parado, 1ª", At(900f, 1250f, 0f, 1, 0f), false),
                ("219 km/h, 8ª", At(6820f, 6650f, 219.6f, 8, 1f), false),
                ("22 km/h, 3ª, no corte", At(8300f, 7600f, 22.7f, 3, 1f), false),
                ("219 km/h em mph", At(6820f, 6650f, 219.6f, 8, 1f), true),
                ("freando com ABS", At(4200f, 4600f, 120f, 4, 0f, abs: true), false),
            };
            const int tile = 400;
            using (var sheet = new Bitmap(tile * moments.Length, tile + 30, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < moments.Length; i++)
                {
                    var area = new RectangleF(i * tile, 0, tile, tile);
                    Speedo.SpeedoPainter.Backdrop(g, RectangleF.Inflate(area, -4f, -4f));
                    Speedo.SpeedoPainter.Paint(g, RectangleF.Inflate(area, -12f, -12f), style, moments[i].reading, 0.0, new Speedo.SpeedoUnits { Mph = moments[i].mph });
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(moments[i].name, font, Brushes.White, area.Left + 8f, area.Bottom + 5f);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>
        /// <c>--preview-speedo &lt;folder&gt;</c>: only the speedometer's pictures (every style, Legacy with and
        /// without its extras, the Painel), quicker than the whole <c>--preview</c>.
        /// </summary>
        public static void RenderSpeedo(string folder)
        {
            Directory.CreateDirectory(folder);
            SpeedoSheet(Path.Combine(folder, "speedo-accelerating.png"), Core.Speedo.SpeedoDemo.At(6.8));
            SpeedoSheet(Path.Combine(folder, "speedo-braking.png"), Core.Speedo.SpeedoDemo.At(8.4));
            LegacySheet(Path.Combine(folder, "speedo-legacy.png"));
            LegacyExtrasSheet(Path.Combine(folder, "speedo-legacy-extras.png"));
            PanelSheet(Path.Combine(folder, "speedo-panel.png"));
            TwoSpeedos(folder);
        }

        /// <summary>
        /// The delta bar at its old and new smallest sizes (the owner, 2026-12-13: "A regua da barra de delta tem um tamanho mínimo que não me permite diminuir, que pra algumas pessoas pode ser muito grande."): each model
        /// at the old floor on a 3440 px and a 1920 px screen, where its small texts go, and at its new floor, in
        /// deltabar-sizes.png. Only pictures, never a window: safe with the game open.
        /// </summary>
        public static void RenderDeltaSizes(string folder)
        {
            Directory.CreateDirectory(folder);
            var reading = DeltaBarDemo.At(DeltaBarDemo.Lap * 0.62, DeltaTop.CarBest);
            var rows = new List<(DeltaBarDesign design, int[] widths)>();
            foreach (DeltaModel model in Enum.GetValues(typeof(DeltaModel)))
            {
                // The cards came later and never had the old floor: their sizes are in DeltaCardChecks.
                if (DeltaBarDesign.IsCardModel(model)) continue;
                var design = new DeltaBarDesign();
                design.model = model.ToString();
                design.Clean();
                // The old floor was 30% of the screen for every model, the Compacta too.
                rows.Add((design, new[] { 1032, 576, (int)Math.Ceiling(design.CanvasWidth * DeltaBarPainter.SmallTextScale), DeltaBarPainter.MinWidth(design) }));
            }
            string Caption(DeltaBarDesign design, int column, int width) =>
                column == 0 ? design.Model + ": before, the smallest on a 3440 px screen (" + width + " px)"
                : column == 1 ? "before, the smallest on a 1920 px screen (" + width + " px)"
                : column == 2 ? "small texts go below this (" + width + " px)"
                : "the new smallest (" + width + " px)";
            const int gap = 24, caption = 26;
            var sheetWidth = rows.Max(row => row.widths.Sum() + gap * (row.widths.Length + 1));
            var sheetHeight = gap + rows.Sum(row => (int)Math.Round(row.widths.Max() * row.design.Aspect) + caption + gap);
            using (var sheet = new Bitmap(sheetWidth, sheetHeight, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 11f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                var y = gap;
                foreach (var (design, widths) in rows)
                {
                    var rowHeight = (int)Math.Round(widths.Max() * design.Aspect);
                    var x = gap;
                    for (var i = 0; i < widths.Length; i++)
                    {
                        var area = new RectangleF(x, y, widths[i], (int)Math.Round(widths[i] * design.Aspect));
                        DeltaBarPainter.Scene(g, area, false);
                        DeltaBarPainter.Paint(g, area, design, reading, 0.0);
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        g.DrawString(Caption(design, i, widths[i]), font, Brushes.White, x, y + rowHeight + 4f);
                        x += widths[i] + gap;
                    }
                    y += rowHeight + caption + gap;
                }
                sheet.Save(Path.Combine(folder, "deltabar-sizes.png"), ImageFormat.Png);
            }
        }

        /// <summary>
        /// Two speedometers over the game at once (the owner's request of 2026-12-13: "Se ela quiser mander o legacy (ou
        /// só algumas partes do legacy como os gauges extras) e usar um outro velocimetro em outro lugar"), each with its
        /// design at its place, at 1920 × 1080 and 3440 × 1440: Legacy whole with the first style on the second's place
        /// (speedo-two-legacy-*.png), and the first style with only Legacy's small dials on the third's place
        /// (speedo-two-gauges-*.png); the small dials alone too (speedo-two-gauges-alone.png). speedo-two.txt: the time
        /// a paint takes for each box at its size, and the Painel's still parts on one shelf per speedometer against one
        /// shelf for all.
        /// </summary>
        private static void TwoSpeedos(string folder)
        {
            var legacy = Core.Speedo.SpeedoStyles.Find("Legacy")!;
            var gauges = Core.Speedo.SpeedoStyles.Find("Legacy Mostradores")!;
            var first = Core.Speedo.SpeedoStyles.BuiltIn[0];
            var reading = Moment(5600f, 118f, 3, 1f, 0f, 9.6f, 0.9f, 0.35f, tc: true);
            var units = new Speedo.SpeedoUnits();
            var scenes = new (string name, (BoxKind kind, Core.Speedo.SpeedoDesign design)[] boxes)[]
            {
                ("legacy", new[] { (BoxKind.Speedometer, legacy), (BoxKind.Speedometer2, first) }),
                ("gauges", new[] { (BoxKind.Speedometer, first), (BoxKind.Speedometer3, gauges) }),
            };
            var report = new StringBuilder();
            report.AppendLine("Two speedometers (2026-12-13): ms per paint of each box at its size, average of 30 after 3 to warm up");
            foreach (var screen in new[] { new Size(1920, 1080), new Size(3440, 1440) })
                foreach (var (name, boxes) in scenes)
                    using (var all = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(all))
                    {
                        DeltaBarPainter.Scene(g, new Rectangle(Point.Empty, screen), night: false);
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        var caption = new List<string>();
                        foreach (var (kind, design) in boxes)
                        {
                            var place = Preset.Placement(kind);
                            var size = OverlayManager.SpeedoSize(place, screen, design.Aspect);
                            var area = new RectangleF((float)(place.X * screen.Width), (float)(place.Y * screen.Height), size.Width, size.Height);
                            var layers = new Core.Speedo.KeptLayers<Bitmap>(2);
                            Speedo.SpeedoPainter.Paint(g, area, design, reading, 0.0, units, layers: layers);
                            caption.Add(T.Get("box." + kind) + ": " + Ui.Workbench.Shown(design));
                            var ms = PaintTime(size, design, reading, layers);
                            layers.Clear();
                            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}x{1} {2,-7} {3,-13} {4,-22} {5,4}x{6,-4} ends at y {7:0.000}  {8:0.00} ms",
                                                            screen.Width, screen.Height, name, kind, design.name, size.Width, size.Height,
                                                            (area.Bottom) / screen.Height, ms));
                        }
                        using (var font = new Font("Segoe UI", screen.Height / 60f, GraphicsUnit.Pixel))
                        using (var shade = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
                        {
                            var text = string.Join("   ·   ", caption);
                            var measured = g.MeasureString(text, font);
                            g.FillRectangle(shade, 0f, screen.Height - measured.Height - 16f, measured.Width + 24f, measured.Height + 16f);
                            g.DrawString(text, font, Brushes.White, 12f, screen.Height - measured.Height - 8f);
                        }
                        all.Save(Path.Combine(folder, "speedo-two-" + name + "-" + screen.Width + "x" + screen.Height + ".png"), ImageFormat.Png);
                    }

            // Only the small dials, big, to see them fill their box.
            using (var alone = new Bitmap(640, 340, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(alone))
            {
                var area = new RectangleF(0f, 0f, alone.Width, alone.Height);
                Speedo.SpeedoPainter.Backdrop(g, area);
                Speedo.SpeedoPainter.Paint(g, RectangleF.Inflate(area, -20f, -20f), gauges, reading, 0.0, units);
                alone.Save(Path.Combine(folder, "speedo-two-gauges-alone.png"), ImageFormat.Png);
            }

            // The Painel in three speedometers at once, each on the screen and in OBS, and the tab's example: seven pictures
            // of its still parts. One shelf per speedometer makes each once; one shelf of six for all, every time.
            var panel = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.Layout == Core.Speedo.SpeedoLayout.Panel);
            var screen1440 = new Size(3440, 1440);
            var obsCanvas = new Size(1920, 1080);
            var sizes = new[] { 0.30, 0.24, 0.18 }.Select(w => new BoxPlacement(BoxKind.Speedometer, 0.1, 0.1, w, 0.1)).ToArray();
            var own = sizes.Select(_ => (screen: new Core.Speedo.KeptLayers<Bitmap>(2), obs: new Core.Speedo.KeptLayers<Bitmap>(2))).ToArray();
            var shared = new Core.Speedo.KeptLayers<Bitmap>(6);
            var example = new Size(900, (int)Math.Round(900 * panel.Aspect));
            const int rounds = 8;
            double ownMs = 0, sharedMs = 0;
            var clock = new System.Diagnostics.Stopwatch();
            for (var round = 0; round < rounds; round++)
                for (var i = 0; i < sizes.Length; i++)
                {
                    var onScreen = OverlayManager.SpeedoSize(sizes[i], screen1440, panel.Aspect);
                    var inObs = OverlayManager.SpeedoSize(sizes[i], obsCanvas, panel.Aspect);
                    clock.Restart();
                    PaintOnce(onScreen, panel, reading, own[i].screen);
                    PaintOnce(inObs, panel, reading, own[i].obs);
                    ownMs += clock.Elapsed.TotalMilliseconds;
                    clock.Restart();
                    PaintOnce(onScreen, panel, reading, shared);
                    PaintOnce(inObs, panel, reading, shared);
                    if (i == sizes.Length - 1) PaintOnce(example, panel, reading, shared);
                    sharedMs += clock.Elapsed.TotalMilliseconds;
                }
            report.AppendLine();
            report.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "Painel x3 on 3440x1440 + OBS 1920x1080, {0} rounds: own shelves made {1} (expected {2}), {3:0.0} ms a round; one shelf of 6 for all (+ the tab's example) made {4}, {5:0.0} ms a round",
                rounds, own.Sum(o => o.screen.Made + o.obs.Made), sizes.Length * 2, ownMs / rounds, shared.Made, sharedMs / rounds));
            report.AppendLine("own shelves, each: " + string.Join(", ", own.Select(o => o.screen.Made + "+" + o.obs.Made)));
            // The same picture from a speedometer's own shelf and from the shared one.
            using (var mine = PaintOnce(OverlayManager.SpeedoSize(sizes[0], screen1440, panel.Aspect), panel, reading, own[0].screen))
            using (var common = PaintOnce(OverlayManager.SpeedoSize(sizes[0], screen1440, panel.Aspect), panel, reading, null))
                report.AppendLine("own shelf and shared shelf draw the same pixels: " + (SamePixels(mine, common) ? "yes" : "NO"));
            foreach (var o in own)
            {
                o.screen.Clear();
                o.obs.Clear();
            }
            shared.Clear();
            File.WriteAllText(Path.Combine(folder, "speedo-two.txt"), report.ToString());
        }

        /// <summary>A speedometer painted once into a picture of its size (the caller disposes it).</summary>
        private static Bitmap PaintOnce(Size size, Core.Speedo.SpeedoDesign design, Core.Speedo.SpeedoReading reading, Core.Speedo.KeptLayers<Bitmap>? layers)
        {
            var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                Speedo.SpeedoPainter.Paint(g, new RectangleF(0f, 0f, size.Width, size.Height), design, reading, 0.0, new Speedo.SpeedoUnits(), layers: layers);
            }
            return picture;
        }

        /// <summary>The average ms a paint of this box takes at its size, on its own shelf (3 to warm up, then 30).</summary>
        private static double PaintTime(Size size, Core.Speedo.SpeedoDesign design, Core.Speedo.SpeedoReading reading, Core.Speedo.KeptLayers<Bitmap> layers)
        {
            for (var i = 0; i < 3; i++) PaintOnce(size, design, reading, layers).Dispose();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < 30; i++) PaintOnce(size, design, reading, layers).Dispose();
            return clock.Elapsed.TotalMilliseconds / 30.0;
        }

        private static bool SamePixels(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return false;
            var rect = new Rectangle(Point.Empty, a.Size);
            var da = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var db = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var pa = new byte[da.Stride * da.Height];
                var pb = new byte[db.Stride * db.Height];
                System.Runtime.InteropServices.Marshal.Copy(da.Scan0, pa, 0, pa.Length);
                System.Runtime.InteropServices.Marshal.Copy(db.Scan0, pb, 0, pb.Length);
                return pa.SequenceEqual(pb);
            }
            finally
            {
                a.UnlockBits(da);
                b.UnlockBits(db);
            }
        }

        /// <summary>How one controller look paints (<see cref="RenderPads"/>).</summary>
        private delegate void PadPainter(Graphics g, RectangleF r, in Core.Pad.PadInputs v, PadColours c);

        /// <summary>
        /// The controller boxes' looks (2026-12-12), for <see cref="RenderPads"/>: the name in the files, the
        /// controller its demo moments act out, and how it paints. A new look adds one line here.
        /// </summary>
        private static readonly (string name, Core.Pad.PadFamily family, PadPainter paint)[] PadLooks =
        {
            // The owner's photo (2026-12-12), Auto's look for a DualSense.
            ("dualsense-photo", Core.Pad.PadFamily.DualSense, BoxPainter.PadDualSensePhoto),
            ("dualsense", Core.Pad.PadFamily.DualSense, BoxPainter.PadDualSense),
            // The Elite Series 2 photos (2026-12-15), the black one Auto's look for anything but a DualSense.
            ("xbox-photo-black", Core.Pad.PadFamily.Xbox, BoxPainter.PadXboxPhotoBlack),
            ("xbox-photo-white", Core.Pad.PadFamily.Xbox, BoxPainter.PadXboxPhotoWhite),
            ("xbox", Core.Pad.PadFamily.Xbox, BoxPainter.PadXbox),
        };

        /// <summary>The looks that keep pictures per size (the DualSense ones and the photo Xbox): timed at new sizes and as big as an OBS canvas too.</summary>
        private static bool Sized(string name, Core.Pad.PadFamily family) => family == Core.Pad.PadFamily.DualSense || name.StartsWith("xbox-photo", StringComparison.Ordinal);

        /// <summary>
        /// <c>--preview-pads &lt;folder&gt;</c>: the controller looks drawn straight into pictures, never in a
        /// window (nothing can take the focus from the game). Each look at rest, in a few demo moments, with
        /// everything pressed in each glow, in lime, as the ghost and with no controller, at 410 × 245 (the
        /// box's default place on a 1080p screen), 480 × 270 and 960 × 540: alone (see-through PNGs) and on
        /// sheets over a dark and a bright scene. timing.txt gets the average time a paint takes, the same
        /// moment painted again and the inputs moving at every paint (the player's and the ghost's demo), also
        /// at 1920 × 1080 for the two DualSense looks (a box as big as an OBS canvas); for the DualSense looks,
        /// what a paint at a new size costs (its pictures and kept layer made: a box shown at a size for the first
        /// time, or each step of a corner dragged, made roughly then); and first, how long the photo's pictures
        /// take to read (once, on a worker thread in the app).
        /// </summary>
        public static void RenderPads(string folder)
        {
            Directory.CreateDirectory(folder);
            var timing = new StringBuilder();
            var reading = System.Diagnostics.Stopwatch.StartNew();
            var art = Pad.PadPhotoArt.Get();
            timing.AppendLine("Photo pictures read, joined and halved: " + reading.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms"
                              + (art == null ? " (NOT READ: the photo look draws the drawn DualSense)" : "") + ".");
            XboxReading(timing);
            timing.AppendLine("Average ms per paint (after the first, which builds the kept layer), " + Environment.ProcessorCount + " logical processors."
                              + " new / new-ghost: a paint at a new size; rough / rough-ghost: the same while a corner is dragged.");
            foreach (var size in new[] { new Size(410, 245), new Size(480, 270), new Size(960, 540) })
                foreach (var (name, family, paint) in PadLooks)
                {
                    var moments = PadMoments(family);
                    var tag = name + "-" + size.Width + "x" + size.Height;
                    foreach (var (moment, v, c) in moments)
                        using (var one = PadPicture(paint, size, v, c, null))
                            one.Save(Path.Combine(folder, tag + "-" + moment + ".png"), ImageFormat.Png);
                    foreach (var night in new[] { true, false })
                        PadSheet(Path.Combine(folder, "sheet-" + tag + (night ? "-dark" : "-bright") + ".png"), paint, size, moments, night);
                    timing.Append(tag).Append(':');
                    foreach (var (moment, v, c) in moments)
                        // demo-1.3: like driving (both triggers part-way, the sticks pushed, one button down).
                        if (moment == "idle" || moment == "demo-1.3" || moment == "all-soft" || moment == "all-bloom" || moment == "ghost-1" || moment == "empty")
                            timing.Append("  ").Append(moment).Append(' ').Append(PadTiming(paint, size, v, c).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                    PadTimingMoving(timing, paint, size, family);
                    if (Sized(name, family)) PadTimingNewSizes(timing, paint, size, family);
                    timing.AppendLine();
                }
            // The looks kept per size as big as a 1080p OBS canvas: timing only.
            var big = new Size(1920, 1080);
            foreach (var (name, family, paint) in PadLooks)
            {
                if (!Sized(name, family)) continue;
                timing.Append(name).Append('-').Append(big.Width).Append('x').Append(big.Height).Append(':');
                foreach (var (moment, v, c) in PadMoments(family))
                    if (moment == "idle" || moment == "demo-1.3" || moment == "all-soft" || moment == "all-bloom" || moment == "ghost-1" || moment == "empty")
                        timing.Append("  ").Append(moment).Append(' ').Append(PadTiming(paint, big, v, c).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                PadTimingMoving(timing, paint, big, family);
                PadTimingNewSizes(timing, paint, big, family);
                timing.AppendLine();
            }
            PadMinimalPictures(folder, timing);
            File.WriteAllText(Path.Combine(folder, "timing.txt"), timing.ToString());
        }

        /// <summary>How long each photo Xbox's pictures take to read, join and halve (once per colour, on a worker thread in the app).</summary>
        private static void XboxReading(StringBuilder timing)
        {
            foreach (var white in new[] { false, true })
            {
                var reading = System.Diagnostics.Stopwatch.StartNew();
                var art = Pad.XboxPhotoArt.Get(white);
                timing.AppendLine("Xbox photo (" + (white ? "white" : "black") + ") read, joined and halved: "
                                  + reading.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + " ms"
                                  + (art == null ? " (NOT READ: the look draws the drawn Xbox)" : ", " + art.Body.Width + " x " + art.Body.Height) + ".");
            }
        }

        /// <summary>
        /// <c>--preview-pads &lt;folder&gt; xbox</c> (2026-12-15): the photo Xbox looks, black and white, drawn straight
        /// into pictures (never a window) in the moments that show what the owner asked: at rest; both triggers at 0,
        /// 25, 50, 75 and 100% (they fill from the bottom, the arcs round them segment by segment); the sticks pushed
        /// (also all the way up and right, and inside the dead zone, where they stay still) and clicked; A, B, X and Y; the bumpers; the d-pad; View, Menu, the Xbox button and Share; everything
        /// pressed in each glow, in lime and in a colour of the player's own; the game's values; the ghost; no
        /// controller. At 410 × 245 (the box's default place on a 1080p screen), 200 × 120 (small) and 960 × 540:
        /// alone (see-through PNGs) and on sheets over a dark and a bright scene. calibration-black.png and
        /// calibration-white.png: each photo at its own size with the measured places drawn over it. timing.txt: the
        /// pictures' reading and what each paint costs (as for --preview-pads).
        /// </summary>
        public static void RenderXboxPhotos(string folder)
        {
            Directory.CreateDirectory(folder);
            var timing = new StringBuilder();
            XboxReading(timing);
            timing.AppendLine("Average ms per paint (after the first, which builds the kept layer), " + Environment.ProcessorCount + " logical processors."
                              + " new / new-ghost: a paint at a new size; rough / rough-ghost: the same while a corner is dragged.");
            var looks = new (string name, PadPainter paint)[]
            {
                ("xbox-photo-black", BoxPainter.PadXboxPhotoBlack),
                ("xbox-photo-white", BoxPainter.PadXboxPhotoWhite),
            };
            var moments = XboxMoments();
            foreach (var size in new[] { new Size(410, 245), new Size(200, 120), new Size(960, 540) })
                foreach (var (name, paint) in looks)
                {
                    var tag = name + "-" + size.Width + "x" + size.Height;
                    foreach (var (moment, v, c) in moments)
                        using (var one = PadPicture(paint, size, v, c, null))
                            one.Save(Path.Combine(folder, tag + "-" + moment + ".png"), ImageFormat.Png);
                    foreach (var night in new[] { true, false })
                        PadSheet(Path.Combine(folder, "sheet-" + tag + (night ? "-dark" : "-bright") + ".png"), paint, size, moments, night);
                    timing.Append(tag).Append(':');
                    foreach (var (moment, v, c) in moments)
                        if (moment == "idle" || moment == "triggers-50" || moment == "demo-1.3" || moment == "all-soft" || moment == "all-bloom" || moment == "ghost-1" || moment == "empty")
                            timing.Append("  ").Append(moment).Append(' ').Append(PadTiming(paint, size, v, c).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                    PadTimingMoving(timing, paint, size, Core.Pad.PadFamily.Xbox);
                    PadTimingNewSizes(timing, paint, size, Core.Pad.PadFamily.Xbox);
                    timing.AppendLine();
                }
            var big = new Size(1920, 1080);
            foreach (var (name, paint) in looks)
            {
                timing.Append(name).Append('-').Append(big.Width).Append('x').Append(big.Height).Append(':');
                foreach (var (moment, v, c) in moments)
                    if (moment == "idle" || moment == "demo-1.3" || moment == "all-soft" || moment == "ghost-1")
                        timing.Append("  ").Append(moment).Append(' ').Append(PadTiming(paint, big, v, c).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                PadTimingMoving(timing, paint, big, Core.Pad.PadFamily.Xbox);
                PadTimingNewSizes(timing, paint, big, Core.Pad.PadFamily.Xbox);
                timing.AppendLine();
            }
            foreach (var white in new[] { false, true }) XboxCalibration(folder, white);
            File.WriteAllText(Path.Combine(folder, "timing.txt"), timing.ToString());
        }

        /// <summary>The photo Xbox's moments (<see cref="RenderXboxPhotos"/>).</summary>
        private static List<(string name, Core.Pad.PadInputs v, PadColours c)> XboxMoments()
        {
            var white = Color.White;
            var lime = Color.FromArgb(0xb8, 0xe6, 0x00);
            // A colour of the player's own (the RGB field since 2026-12-15).
            var own = Color.FromArgb(0xff, 0x3c, 0x8c);
            PadColours Colours(Core.Pad.PadGlow glow = Core.Pad.PadGlow.Soft, bool ghost = false, string caption = "") => new PadColours(white, white, glow, ghost, caption);
            var rest = Core.Pad.PadInputs.Nothing;
            rest.Source = Core.Pad.PadSource.Controller;
            rest.Family = Core.Pad.PadFamily.Xbox;
            rest.HasSticks = rest.HasRightStick = rest.HasButtons = true;
            Core.Pad.PadInputs With(Core.Pad.PadButtons buttons)
            {
                var v = rest;
                v.Buttons = buttons;
                return v;
            }
            var list = new List<(string, Core.Pad.PadInputs, PadColours)> { ("idle", rest, Colours()) };
            foreach (var percent in new[] { 0, 25, 50, 75, 100 })
            {
                var v = rest;
                v.LeftTrigger = v.RightTrigger = percent / 100f;
                list.Add(("triggers-" + percent, v, Colours()));
            }
            var lt = rest;
            lt.LeftTrigger = 0.6f;
            lt.RightTrigger = 0.15f;
            list.Add(("triggers-60-15", lt, Colours()));
            var sticks = rest;
            sticks.LeftX = -0.8f;
            sticks.LeftY = 0.6f;
            sticks.RightX = 0.7f;
            sticks.RightY = -0.7f;
            list.Add(("sticks", sticks, Colours()));
            var clicked = sticks;
            clicked.Buttons = Core.Pad.PadButtons.LeftStick | Core.Pad.PadButtons.RightStick;
            list.Add(("sticks-clicked", clicked, Colours()));
            // gamepadviewer.com's stick (2026-12-16): all the way on each axis, and a push inside its dead zone (still).
            var full = rest;
            full.LeftY = 1f;
            full.RightX = 1f;
            list.Add(("sticks-up-right-full", full, Colours()));
            var small = rest;
            small.LeftX = 0.2f;
            small.RightY = -0.15f;
            list.Add(("sticks-dead-zone", small, Colours()));
            list.Add(("abxy", With(Core.Pad.PadButtons.South | Core.Pad.PadButtons.East | Core.Pad.PadButtons.West | Core.Pad.PadButtons.North), Colours()));
            list.Add(("bumpers", With(Core.Pad.PadButtons.LeftBumper | Core.Pad.PadButtons.RightBumper), Colours()));
            list.Add(("dpad-up-right", With(Core.Pad.PadButtons.Up | Core.Pad.PadButtons.Right), Colours()));
            list.Add(("dpad-down-left", With(Core.Pad.PadButtons.Down | Core.Pad.PadButtons.Left), Colours()));
            list.Add(("view-menu-xbox-share", With(Core.Pad.PadButtons.View | Core.Pad.PadButtons.Menu | Core.Pad.PadButtons.Guide | Core.Pad.PadButtons.Share), Colours()));
            var all = sticks;
            all.Buttons = (Core.Pad.PadButtons)0x1FFFF;
            all.LeftTrigger = 0.7f;
            all.RightTrigger = 0.35f;
            list.Add(("all-soft", all, Colours()));
            list.Add(("all-neon", all, Colours(Core.Pad.PadGlow.Neon)));
            list.Add(("all-bloom", all, Colours(Core.Pad.PadGlow.Bloom)));
            list.Add(("all-lime", all, new PadColours(lime, lime, Core.Pad.PadGlow.Neon, false, "")));
            list.Add(("all-own-colour", all, new PadColours(own, own, Core.Pad.PadGlow.Soft, false, "")));
            list.Add(("demo-1.3", Core.Pad.PadDemo.At(1.3, Core.Pad.PadFamily.Xbox), Colours()));
            list.Add(("game", Core.Pad.PadInputs.FromGame(0.82f, 0.3f, -0.35f, 1f, 1f, 3, true, true, false, Core.Pad.PadSource.Game), Colours()));
            list.Add(("ghost-1", Core.Pad.PadDemo.Ghost(1.0), Colours(ghost: true)));
            list.Add(("ghost-5.3", Core.Pad.PadDemo.Ghost(5.3), Colours(ghost: true)));
            list.Add(("empty", Core.Pad.PadInputs.Nothing, Colours(caption: "SEM CONTROLE")));
            return list;
        }

        /// <summary>
        /// A photo Xbox at its own size over grey, with the places measured on it (Core/Pad/XboxPhoto.cs) drawn
        /// over: the caps and the d-pad's disc and arms in green, A, B, X, Y, View, Menu, Xbox and Share in cyan, the
        /// bumpers in magenta, the triggers' outlines in yellow, the arcs in orange, the controller's middle and the bounds'
        /// top in red. To check the calibration by eye.
        /// </summary>
        private static void XboxCalibration(string folder, bool white)
        {
            var art = Pad.XboxPhotoArt.Get(white);
            if (art == null) return;
            var l = art.Layout;
            var top = (int)Math.Ceiling(-l.Top) + 20;
            using (var picture = new Bitmap(l.Width + 40, l.Height + top + 20, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(picture))
            {
                g.Clear(Color.FromArgb(128, 128, 128));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TranslateTransform(20f, top);
                g.DrawImage(art.Body, 0, 0, l.Width, l.Height);
                var w = Math.Max(1.5f, l.Width / 700f);
                void Circle(Pen pen, float x, float y, float r) => g.DrawEllipse(pen, x - r, y - r, 2f * r, 2f * r);
                using (var green = new Pen(Color.FromArgb(220, 0, 255, 90), w))
                using (var cyan = new Pen(Color.FromArgb(220, 0, 230, 255), w))
                using (var magenta = new Pen(Color.FromArgb(220, 255, 0, 200), w))
                using (var yellow = new Pen(Color.FromArgb(220, 255, 230, 0), w))
                using (var orange = new Pen(Color.FromArgb(200, 255, 140, 0), w))
                using (var red = new Pen(Color.FromArgb(220, 255, 40, 40), w))
                {
                    Circle(green, l.LeftCap.X, l.LeftCap.Y, l.LeftCap.Radius);
                    Circle(green, l.RightCap.X, l.RightCap.Y, l.RightCap.Radius);
                    Circle(green, l.Dpad.X, l.Dpad.Y, l.Dpad.Radius);
                    g.DrawRectangle(green, l.Dpad.X - l.DpadArm, l.Dpad.Y - l.Dpad.Radius, 2f * l.DpadArm, 2f * l.Dpad.Radius);
                    g.DrawRectangle(green, l.Dpad.X - l.Dpad.Radius, l.Dpad.Y - l.DpadArm, 2f * l.Dpad.Radius, 2f * l.DpadArm);
                    foreach (var c in new[] { l.A, l.B, l.X, l.Y, l.View, l.Menu, l.Guide }) Circle(cyan, c.X, c.Y, c.Radius);
                    g.DrawRectangle(cyan, l.Share.X - l.Share.Width / 2f, l.Share.Y - l.Share.Height / 2f, l.Share.Width, l.Share.Height);
                    foreach (var bumper in new[] { l.LeftBumper, l.RightBumper })
                        g.DrawPolygon(magenta, bumper.Select(p => new PointF(p.X, p.Y)).ToArray());
                    foreach (var trigger in new[] { l.LeftTrigger, l.RightTrigger })
                        g.DrawBeziers(yellow, trigger.Select(p => new PointF(p.X, p.Y)).ToArray());
                    foreach (var arc in new[] { l.LeftArc, l.RightArc })
                    {
                        var r = arc.Radius;
                        orange.Width = arc.Thickness;
                        orange.Color = Color.FromArgb(110, 255, 140, 0);
                        g.DrawArc(orange, arc.CentreX - r, arc.CentreY - r, 2f * r, 2f * r, arc.Start, arc.Sweep);
                    }
                    g.DrawLine(red, l.Axis, l.Top, l.Axis, l.Height);
                    g.DrawLine(red, 0f, l.Top, l.Width, l.Top);
                }
                picture.Save(Path.Combine(folder, "calibration-" + (white ? "white" : "black") + ".png"), ImageFormat.Png);
            }
        }

        /// <summary>
        /// The minimal look (BoxPainter.PadMinimal.cs), through the boxes' own painter with their background:
        /// the player's box with a DualSense and an Xbox (demo moments, everything pressed), with the game's
        /// values, the ghost (also one recorded before 2026-12-12, without its steering, handbrake and clutch)
        /// and empty in each case; at the default place's size on a 1080p and a 1440p screen, wide and small.
        /// minimal-&lt;size&gt;-&lt;moment&gt;.png and a sheet per size over a dark and a bright scene; times in timing.txt.
        /// </summary>
        private static void PadMinimalPictures(string folder, StringBuilder timing)
        {
            var chosen = BoxPainter.Options;
            var place = Preset.Placement(BoxKind.Pad);
            var sizes = new[]
            {
                new Size((int)Math.Round(place.Width * 1920), (int)Math.Round(place.Height * 1080)),
                new Size((int)Math.Round(place.Width * 2560), (int)Math.Round(place.Height * 1440)),
                new Size(480, 160),
                new Size(200, 120),
            };
            Core.Pad.PadInputs All(Core.Pad.PadFamily family)
            {
                var all = Core.Pad.PadDemo.At(0.0, family);
                all.Buttons = (Core.Pad.PadButtons)0x1FFFF;
                all.LeftTrigger = all.Brake = 0.7f;
                all.RightTrigger = all.Throttle = 0.35f;
                all.LeftX = all.Steer = -0.7f;
                all.RightX = 0.6f;
                all.RightY = -0.6f;
                all.Handbrake = all.Clutch = 1f;
                return all;
            }
            const string controller = nameof(Core.Pad.PadSourceChoice.Controller), game = nameof(Core.Pad.PadSourceChoice.Game);
            var moments = new (string name, BoxKind kind, Core.Pad.PadInputs v, string source)[]
            {
                ("dualsense-demo", BoxKind.Pad, Core.Pad.PadDemo.At(1.3, Core.Pad.PadFamily.DualSense), controller),
                ("dualsense-all", BoxKind.Pad, All(Core.Pad.PadFamily.DualSense), controller),
                ("xbox-demo", BoxKind.Pad, Core.Pad.PadDemo.At(3.7, Core.Pad.PadFamily.Xbox), controller),
                ("xbox-all", BoxKind.Pad, All(Core.Pad.PadFamily.Xbox), controller),
                ("game", BoxKind.Pad, Core.Pad.PadInputs.FromGame(0.82f, 0f, -0.35f, 1f, 0f, 3, true, true, false, Core.Pad.PadSource.Game), game),
                ("ghost", BoxKind.GhostPad, Core.Pad.PadDemo.Ghost(5.3), controller),
                ("ghost-old", BoxKind.GhostPad, Core.Pad.PadInputs.FromGame(0.4f, 0.55f, 0f, 0f, 0f, 2, false, false, true, Core.Pad.PadSource.Ghost), controller),
                ("empty", BoxKind.Pad, Core.Pad.PadInputs.Nothing, controller),
                ("empty-game", BoxKind.Pad, Core.Pad.PadInputs.Nothing, game),
                ("empty-ghost", BoxKind.GhostPad, Core.Pad.PadInputs.Nothing, controller),
            };
            Bitmap Picture(Size size, BoxKind kind, Core.Pad.PadInputs v, string source, bool? night)
            {
                BoxPainter.Options = new BoxOptions { padLook = nameof(Core.Pad.PadLook.Minimal), ghostPadLook = nameof(Core.Pad.PadLook.Minimal), padSource = source };
                var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(picture))
                {
                    if (night != null) DeltaBarPainter.Scene(g, new Rectangle(Point.Empty, size), night.Value);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    var frame = kind == BoxKind.GhostPad ? new Frame { GhostPad = v } : new Frame { Pad = v };
                    BoxPainter.Paint(kind, g, new Rectangle(Point.Empty, size), frame, BoxStyle.Standard());
                }
                return picture;
            }
            foreach (var size in sizes)
            {
                var tag = "minimal-" + size.Width + "x" + size.Height;
                foreach (var (name, kind, v, source) in moments)
                    using (var one = Picture(size, kind, v, source, null))
                        one.Save(Path.Combine(folder, tag + "-" + name + ".png"), ImageFormat.Png);
                // Both languages: the Portuguese words are the longer ones.
                var portuguese = T.Portuguese;
                foreach (var (night, language) in new[] { (true, "en"), (false, "en"), (true, "pt") })
                {
                    T.Use(language);
                    const int columns = 4;
                    var label = 22;
                    var rows = (moments.Length + columns - 1) / columns;
                    using (var sheet = new Bitmap(columns * (size.Width + 8) + 8, rows * (size.Height + label + 8) + 8, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(sheet))
                    using (var font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        g.Clear(Color.FromArgb(24, 26, 30));
                        for (var i = 0; i < moments.Length; i++)
                        {
                            var x = 8 + (i % columns) * (size.Width + 8);
                            var y = 8 + (i / columns) * (size.Height + label + 8);
                            using (var cell = Picture(size, moments[i].kind, moments[i].v, moments[i].source, night))
                                g.DrawImage(cell, x, y, size.Width, size.Height);
                            g.DrawString(moments[i].name, font, Brushes.White, x, y + size.Height + 3);
                        }
                        sheet.Save(Path.Combine(folder, "sheet-" + tag + (night ? "-dark" : "-bright") + (language == "pt" ? "-pt" : "") + ".png"), ImageFormat.Png);
                    }
                }
                T.Use(portuguese ? "pt" : "en");
                timing.Append(tag).Append(':');
                foreach (var (name, kind, v, source) in moments)
                {
                    if (name != "xbox-all" && name != "game" && name != "ghost") continue;
                    BoxPainter.Options = new BoxOptions { padLook = nameof(Core.Pad.PadLook.Minimal), ghostPadLook = nameof(Core.Pad.PadLook.Minimal), padSource = source };
                    var frame = kind == BoxKind.GhostPad ? new Frame { GhostPad = v } : new Frame { Pad = v };
                    using (var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                    using (var g = Graphics.FromImage(picture))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        var r = new Rectangle(Point.Empty, size);
                        BoxPainter.Paint(kind, g, r, frame, BoxStyle.Standard());
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        for (var i = 0; i < 300; i++)
                        {
                            g.Clear(Color.Transparent);
                            BoxPainter.Paint(kind, g, r, frame, BoxStyle.Standard());
                        }
                        timing.Append("  ").Append(name).Append(' ').Append((clock.Elapsed.TotalMilliseconds / 300).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                    }
                }
                timing.AppendLine();
            }
            BoxPainter.Options = chosen;
        }

        /// <summary>The moments every look is drawn in: a name for the file, the inputs and the colours.</summary>
        private static List<(string name, Core.Pad.PadInputs v, PadColours c)> PadMoments(Core.Pad.PadFamily family)
        {
            var white = Color.White;
            var lime = Color.FromArgb(0xb8, 0xe6, 0x00);
            PadColours Colours(Core.Pad.PadGlow glow, bool ghost = false, string caption = "") => new PadColours(white, white, glow, ghost, caption);
            var rest = Core.Pad.PadInputs.Nothing;
            rest.Source = Core.Pad.PadSource.Controller;
            rest.Family = family;
            rest.HasSticks = rest.HasRightStick = rest.HasButtons = true;
            // Everything down at once, like the HTML overlay's calibrate mode, the sticks pushed.
            var all = rest;
            all.Buttons = (Core.Pad.PadButtons)0x1FFFF;
            all.LeftTrigger = 0.7f;
            all.RightTrigger = 0.35f;
            all.LeftX = -0.7f;
            all.LeftY = 0.5f;
            all.RightX = 0.6f;
            all.RightY = -0.6f;
            // Both triggers to the floor and the sticks at their corners, no button.
            var full = rest;
            full.LeftTrigger = full.RightTrigger = 1f;
            full.LeftX = -1f;
            full.LeftY = 1f;
            full.RightX = 1f;
            full.RightY = -1f;
            return new List<(string, Core.Pad.PadInputs, PadColours)>
            {
                ("idle", rest, Colours(Core.Pad.PadGlow.Soft)),
                ("demo-0.2", Core.Pad.PadDemo.At(0.2, family), Colours(Core.Pad.PadGlow.Soft)),
                ("demo-1.3", Core.Pad.PadDemo.At(1.3, family), Colours(Core.Pad.PadGlow.Soft)),
                ("demo-3.7", Core.Pad.PadDemo.At(3.7, family), Colours(Core.Pad.PadGlow.Soft)),
                ("demo-5.4", Core.Pad.PadDemo.At(5.4, family), Colours(Core.Pad.PadGlow.Soft)),
                ("all-soft", all, Colours(Core.Pad.PadGlow.Soft)),
                ("all-neon", all, Colours(Core.Pad.PadGlow.Neon)),
                ("all-bloom", all, Colours(Core.Pad.PadGlow.Bloom)),
                ("all-lime", all, new PadColours(lime, lime, Core.Pad.PadGlow.Neon, false, "")),
                ("full", full, Colours(Core.Pad.PadGlow.Soft)),
                ("ghost-1", Core.Pad.PadDemo.Ghost(1.0), Colours(Core.Pad.PadGlow.Soft, ghost: true)),
                ("ghost-5.3", Core.Pad.PadDemo.Ghost(5.3), Colours(Core.Pad.PadGlow.Soft, ghost: true)),
                // The caption is the box's own text in the app; a fixed one is enough for the pictures.
                ("empty", Core.Pad.PadInputs.Nothing, Colours(Core.Pad.PadGlow.Soft, caption: "SEM CONTROLE")),
            };
        }

        /// <summary>One controller box as the overlay paints it (a see-through picture), over a scene when <paramref name="night"/> is given.</summary>
        private static Bitmap PadPicture(PadPainter paint, Size size, Core.Pad.PadInputs v, PadColours c, bool? night)
        {
            var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(picture))
            {
                if (night != null) DeltaBarPainter.Scene(g, new Rectangle(Point.Empty, size), night.Value);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                paint(g, new RectangleF(0f, 0f, size.Width, size.Height), v, c);
            }
            return picture;
        }

        /// <summary>A look's moments on one sheet, four a row, each over the scene with its name under it.</summary>
        private static void PadSheet(string path, PadPainter paint, Size size, List<(string name, Core.Pad.PadInputs v, PadColours c)> moments, bool night)
        {
            const int columns = 4;
            var label = 22;
            var rows = (moments.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(columns * (size.Width + 8) + 8, rows * (size.Height + label + 8) + 8, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(24, 26, 30));
                for (var i = 0; i < moments.Count; i++)
                {
                    var x = 8 + (i % columns) * (size.Width + 8);
                    var y = 8 + (i / columns) * (size.Height + label + 8);
                    using (var cell = PadPicture(paint, size, moments[i].v, moments[i].c, night))
                        g.DrawImage(cell, x, y, size.Width, size.Height);
                    g.DrawString(moments[i].name, font, Brushes.White, x, y + size.Height + 3);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>The average time one paint takes (ms), into the overlay's kind of picture, after a first paint that builds the kept layer.</summary>
        private static double PadTiming(PadPainter paint, Size size, Core.Pad.PadInputs v, PadColours c)
        {
            const int paints = 300;
            using (var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var r = new RectangleF(0f, 0f, size.Width, size.Height);
                g.Clear(Color.Transparent);
                paint(g, r, v, c);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 0; i < paints; i++)
                {
                    g.Clear(Color.Transparent);
                    paint(g, r, v, c);
                }
                return clock.Elapsed.TotalMilliseconds / paints;
            }
        }

        /// <summary>
        /// The same with the inputs changing at every paint, like a lap (the demo's fingers and the ghost's, 60 a
        /// second): what the looks cost while the pedals and sticks move, nothing kept from the paint before.
        /// </summary>
        private static void PadTimingMoving(StringBuilder timing, PadPainter paint, Size size, Core.Pad.PadFamily family)
        {
            const int paints = 300;
            using (var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var r = new RectangleF(0f, 0f, size.Width, size.Height);
                foreach (var ghost in new[] { false, true })
                {
                    var colours = new PadColours(Color.White, Color.White, Core.Pad.PadGlow.Soft, ghost, "");
                    Core.Pad.PadInputs At(int i) => ghost ? Core.Pad.PadDemo.Ghost(i / 60.0) : Core.Pad.PadDemo.At(i / 60.0, family);
                    g.Clear(Color.Transparent);
                    paint(g, r, At(0), colours);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    for (var i = 1; i <= paints; i++)
                    {
                        g.Clear(Color.Transparent);
                        paint(g, r, At(i), colours);
                    }
                    timing.Append("  ").Append(ghost ? "ghost-moving " : "moving ").Append((clock.Elapsed.TotalMilliseconds / paints).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                }
            }
        }

        /// <summary>
        /// What a paint at a new size costs: the average of 12 paints, each a little bigger than the last (its
        /// pictures and kept layer made each time), for the player's box and the ghost's, made properly and
        /// roughly (as while a box's corner is dragged, <see cref="BoxPainter.Resizing"/>; the drawn looks do not
        /// change with it).
        /// </summary>
        private static void PadTimingNewSizes(StringBuilder timing, PadPainter paint, Size size, Core.Pad.PadFamily family)
        {
            const int steps = 12;
            var round = 0;
            foreach (var rough in new[] { false, true })
                foreach (var ghost in new[] { false, true })
                {
                    BoxPainter.Resizing = rough;
                    var colours = new PadColours(Color.White, Color.White, Core.Pad.PadGlow.Soft, ghost, "");
                    var v = ghost ? Core.Pad.PadDemo.Ghost(1.0) : Core.Pad.PadDemo.At(1.3, family);
                    var total = 0.0;
                    for (var i = 1; i <= steps; i++)
                    {
                        // Sizes never drawn before: each round 50 × 30 px apart, each step 2 × 1 px.
                        var at = new Size(size.Width + 50 * round + 2 * i, size.Height + 30 * round + i);
                        using (var picture = new Bitmap(at.Width, at.Height, PixelFormat.Format32bppPArgb))
                        using (var g = Graphics.FromImage(picture))
                        {
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            var clock = System.Diagnostics.Stopwatch.StartNew();
                            paint(g, new RectangleF(0f, 0f, at.Width, at.Height), v, colours);
                            total += clock.Elapsed.TotalMilliseconds;
                        }
                    }
                    round++;
                    timing.Append("  ").Append(rough ? "rough" : "new").Append(ghost ? "-ghost " : " ").Append((total / steps).ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
                }
            BoxPainter.Resizing = false;
        }

        /// <summary>A moment for the Legacy extras and the Painel: a turbo car that cuts at 8,250 rpm (9,000 for the game), its curve learned.</summary>
        private static Core.Speedo.SpeedoReading Moment(float rpm, float kmh, int gear, float throttle, float brake, float boost, float latG, float longG,
                                                        bool abs = false, bool tc = false, int stab = 0, bool down = false, bool ghost = false)
        {
            var r = new Core.Speedo.SpeedoReading
            {
                Rpm = rpm, TrailRpm = rpm - (throttle > 0.5f ? 260f : -320f), MaxRpm = 9000f, LimiterRpm = 8250f, RedRpm = 7400f, IdleRpm = 900f, Speed = kmh / 3.6f, Gear = gear,
                Throttle = throttle, Brake = brake, Abs = abs, Tc = tc, Stab = stab, ShiftDown = down, Boost = boost, TrailBoost = boost - 1.2f,
                Power = 352000f * Math.Max(0.05f, rpm / 7400f) * (throttle > 0.1f ? 1f : 0.1f), PeakPower = 352000f, MaxBoost = 17.4f,
                ShiftRpm = 7650f, ZoneStartRpm = 5900f, LatG = latG, LongG = longG, LapTime = 71.4f, CarOrdinal = 1,
                GTrail = new[] { latG * 0.92f, longG * 0.9f, latG * 0.8f, longG * 0.75f, latG * 0.65f, longG * 0.6f },
            };
            r.TrailPower = r.Power * 0.94f;
            if (ghost)
                r.Ghost = new GhostValues { Rpm = rpm + 420f, Speed = (kmh + 6f) / 3.6f, Gear = gear, Throttle = 1f, Brake = 0f, Power = r.Power, Boost = boost };
            return r;
        }

        /// <summary>
        /// Legacy's extras (the owner's request of 2026-12-07): the two styles that use them at four moments,
        /// then each piece on its own.
        /// </summary>
        private static void LegacyExtrasSheet(string path)
        {
            var coroa = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.name == "Legacy Coroa");
            var instrumentos = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.name == "Legacy Instrumentos");
            var plain = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.name == "Legacy");
            Core.Speedo.SpeedoDesign With(Core.Speedo.SpeedoDesign from, string name, Action<Core.Speedo.SpeedoDesign> change)
            {
                var copy = from.Copy();
                change(copy);
                copy.name = name;
                return copy;
            }
            var moments = new (string name, Core.Speedo.SpeedoReading reading)[]
            {
                ("3ª, 5.600 rpm, curva à direita", Moment(5600f, 118f, 3, 1f, 0f, 9.6f, 0.9f, 0.35f, tc: true)),
                ("no ponto de troca", Moment(7700f, 162f, 3, 1f, 0f, 17.1f, 0.2f, 0.42f)),
                ("freando, ABS, reduzir", Moment(3900f, 96f, 4, 0f, 0.85f, -6.5f, -0.3f, -1.25f, abs: true, stab: 1, down: true)),
                ("com fantasma", Moment(6200f, 140f, 4, 1f, 0f, 13f, -0.6f, 0.3f, ghost: true)),
            };
            var pieces = new[]
            {
                With(plain, "pontos (Linha)", d => { d.showShiftLights = true; d.shiftLights = 10; }),
                With(plain, "Coroa, cores clássicas", d => { d.showShiftLights = true; d.shiftLights = 15; d.lightShape = "Crown"; }),
                With(plain, "Barra, cores do desenho, das pontas", d => { d.showShiftLights = true; d.shiftLights = 15; d.lightShape = "Straight"; d.lightColours = "Design"; d.lightsFromEnds = true; }),
                With(plain, "mostradores: potência + G", d => { d.dialTop = "Power"; d.dialBottom = "GForce"; }),
                With(plain, "só turbo embaixo", d => { d.dialBottom = "Boost"; }),
                With(plain, "TC e STAB no anel, pedais, setas", d => { d.ringChips = true; d.showPedals = true; d.gearChevrons = true; d.showTc = true; d.showAbs = true; }),
                // The ring with the STAB light off (the owner, 2026-12-13): its place stays empty.
                With(plain, "anel com a Luz STAB desligada", d => { d.ringChips = true; d.showTc = true; d.showAbs = true; d.showStability = false; }),
            };
            const int tile = 420;
            var rows = new List<(Core.Speedo.SpeedoDesign design, string name, Core.Speedo.SpeedoReading reading)>();
            foreach (var style in new[] { coroa, instrumentos })
                foreach (var (name, reading) in moments)
                    rows.Add((style, Ui.Workbench.Shown(style) + " · " + name, reading));
            foreach (var d in pieces) rows.Add((d, d.name, moments[1].reading));
            const int columns = 4;
            var count = (rows.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(tile * columns, (tile + 30) * count, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < rows.Count; i++)
                {
                    var area = new RectangleF(i % columns * tile, i / columns * (tile + 30), tile, tile);
                    Speedo.SpeedoPainter.Backdrop(g, RectangleF.Inflate(area, -4f, -4f));
                    Speedo.SpeedoPainter.Paint(g, RectangleF.Inflate(area, -12f, -12f), rows[i].design, rows[i].reading, 0.0, new Speedo.SpeedoUnits());
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 10f))
                        g.DrawString(rows[i].name, font, Brushes.White, area.Left + 8f, area.Bottom + 5f);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>The Painel at five moments, wide as it sits at the bottom of the screen; then without its hood.</summary>
        private static void PanelSheet(string path)
        {
            var style = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.Layout == Core.Speedo.SpeedoLayout.Panel);
            var bare = style.Copy();
            bare.plate = false;
            bare.showShiftArrow = false;
            var moments = new (string name, Core.Speedo.SpeedoDesign design, Core.Speedo.SpeedoReading reading)[]
            {
                ("3ª, 5.600 rpm (TC)", style, Moment(5600f, 118f, 3, 1f, 0f, 9.6f, 0.9f, 0.35f, tc: true)),
                ("no ponto de troca: luzes cheias, borboleta +", style, Moment(7700f, 162f, 3, 1f, 0f, 17.1f, 0.2f, 0.42f)),
                ("freando com ABS: borboleta − (reduzir)", style, Moment(3900f, 96f, 4, 0f, 0.85f, -6.5f, -0.3f, -1.25f, abs: true, stab: 1, down: true)),
                ("com fantasma", style, Moment(6200f, 140f, 4, 1f, 0f, 13f, -0.6f, 0.3f, ghost: true)),
                ("sem capô nem borboletas", bare, Moment(6800f, 150f, 4, 1f, 0f, 14.2f, 0.1f, 0.3f)),
            };
            const int width = 1400;
            var height = (int)Math.Round(width * style.Aspect);
            using (var sheet = new Bitmap(width, (height + 34) * moments.Length, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < moments.Length; i++)
                {
                    var area = new RectangleF(0f, i * (height + 34), width, height);
                    Speedo.SpeedoPainter.Backdrop(g, area);
                    Speedo.SpeedoPainter.Paint(g, area, moments[i].design, moments[i].reading, 0.0, new Speedo.SpeedoUnits());
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(moments[i].name, font, Brushes.White, 8f, area.Bottom + 6f);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>The delta bar in several looks and moments, over the preview's sky and night.</summary>
        private static void DeltaSheet(string path)
        {
            // A moment of the made-up lap where the previous lap is more than 2 s behind: the arrow shows.
            var past = 0.0;
            for (var t = 0.0; t < DeltaBarDemo.Lap; t += 0.05)
                if (DeltaBarDemo.At(t, DeltaTop.Previous).Top!.Delta < -2.1f)
                {
                    past = t;
                    break;
                }
            var still = DeltaBarDemo.Lap * 0.62;
            var looks = new (string name, bool night, Action<DeltaBarDesign> set, DeltaBarReading reading)[]
            {
                ("default", false, d => { }, DeltaBarDemo.At(still, DeltaTop.CarBest)),
                ("default at night", true, d => { }, DeltaBarDemo.At(still, DeltaTop.CarBest)),
                ("tag + box with a 2 px border", false, d => { d.number = nameof(DeltaNumber.Tag); d.Box.fill = nameof(BoxFill.Box); d.Box.opacity = 0.7f; d.Box.border = true; d.Box.borderWidth = 2f; d.Box.borderColour = "#80FFFFFF"; }, DeltaBarDemo.At(still, DeltaTop.CarBest)),
                ("first lap of the session", false, d => { }, DeltaBarDemo.At(still, DeltaTop.CarBest, firstLap: true)),
                ("no upper half, cyan-magenta", false, d => { d.top = nameof(DeltaTop.None); DeltaPalette.All[2].ApplyTo(d); }, DeltaBarDemo.At(still, DeltaTop.None)),
                ("previous lap past the scale, soft shadow box", false, d => { d.top = nameof(DeltaTop.Previous); d.Box.fill = nameof(BoxFill.Shadow); }, DeltaBarDemo.At(past, DeltaTop.Previous)),
                ("blue-yellow, even, 3 decimals, thin", false, d => { DeltaPalette.All[3].ApplyTo(d); d.light = nameof(DeltaLight.Even); d.decimals = 3; d.outline = nameof(DeltaOutline.Thin); }, DeltaBarDemo.At(4.0, DeltaTop.AnyCar)),
                ("green-orange, tip, little glow, no estimate", true, d => { DeltaPalette.All[1].ApplyTo(d); d.light = nameof(DeltaLight.Tip); d.glow = 0.3f; d.showEstimate = false; }, DeltaBarDemo.At(9.0, DeltaTop.CarBest)),
            };
            const int tileW = 840, tileH = 230, columns = 2;
            var rows = (looks.Length + columns - 1) / columns;
            using (var sheet = new Bitmap(tileW * columns, (tileH + 28) * rows, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < looks.Length; i++)
                {
                    var look = looks[i];
                    var design = new DeltaBarDesign();
                    look.set(design);
                    design.Clean();
                    var area = new RectangleF(i % columns * tileW + 4, i / columns * (tileH + 28) + 4, tileW - 8, tileH - 8);
                    DeltaBarPainter.Scene(g, area, look.night);
                    DeltaBarPainter.Paint(g, new RectangleF(area.Left + (area.Width - DeltaBarDesign.Width) / 2f, area.Top + 18f, DeltaBarDesign.Width, DeltaBarDesign.Width * design.Aspect), design, look.reading, 0.0);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(look.name, font, Brushes.White, area.Left + 4f, area.Bottom + 6f);
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>
        /// The delta bar's models (deltabar-models.png) and the boxes' models, the slip warnings and the
        /// ghost radar (box-models.png), each at its size on a 1080p screen.
        /// </summary>
        private static void ModelsSheets(string folder, Frame frame)
        {
            var still = DeltaBarDemo.Lap * 0.62;
            var models = new System.Collections.Generic.List<(string name, bool night, Action<DeltaBarDesign> set, DeltaBarReading reading)>();
            foreach (DeltaModel model in Enum.GetValues(typeof(DeltaModel)))
            {
                var m = model.ToString();
                models.Add((m, false, d => d.model = m, DeltaBarDemo.At(still, DeltaTop.CarBest)));
                models.Add((m + ", first lap, at night", true, d => d.model = m, DeltaBarDemo.At(still, DeltaTop.CarBest, firstLap: true)));
            }
            models.Add(("Fill, tip, no upper half", false, d => { d.model = "Fill"; d.light = nameof(DeltaLight.Tip); d.top = nameof(DeltaTop.None); }, DeltaBarDemo.At(4.0, DeltaTop.None)));
            models.Add(("TwoRulers, no names, blue-yellow", false, d => { d.model = "TwoRulers"; d.showNames = false; DeltaPalette.All[3].ApplyTo(d); }, DeltaBarDemo.At(9.0, DeltaTop.AnyCar)));
            const int tileW = 840, tileH = 250, columns = 2;
            var rows = (models.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(tileW * columns, (tileH + 28) * rows, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < models.Count; i++)
                {
                    var look = models[i];
                    var design = new DeltaBarDesign();
                    look.set(design);
                    design.Clean();
                    var area = new RectangleF(i % columns * tileW + 4, i / columns * (tileH + 28) + 4, tileW - 8, tileH - 8);
                    DeltaBarPainter.Scene(g, area, look.night);
                    var w = design.CanvasWidth;
                    DeltaBarPainter.Paint(g, new RectangleF(area.Left + (area.Width - w) / 2f, area.Top + 14f, w, w * design.Aspect), design, look.reading, 0.0);
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(look.name, font, Brushes.White, area.Left + 4f, area.Bottom + 6f);
                }
                sheet.Save(Path.Combine(folder, "deltabar-models.png"), ImageFormat.Png);
            }

            // The boxes: each model, the slip warnings and the radar, at their default sizes on 1080p.
            Frame Slip(SlipState s)
            {
                var f = OverlayManager.SampleFrame();
                f.SlipAlert = s;
                f.LastSlip = s;
                return f;
            }
            var hot = OverlayManager.SampleFrame();
            hot.Slip = new SlipState { Grip = new WheelSet(0.86f, 0.82f, 1.35f, 1.2f) };
            var options = BoxPainter.Options;
            var tiles = new (string name, BoxKind kind, Size size, Action set, Frame f)[]
            {
                ("inputs: telemetry", BoxKind.Inputs, new Size(576, 108), () => options.inputs = "Telemetry", frame),
                ("inputs: classic", BoxKind.Inputs, new Size(576, 108), () => options.inputs = "Classic", frame),
                ("inputs: wheel", BoxKind.Inputs, new Size(576, 108), () => options.inputs = "Wheel", frame),
                ("tyres: car, near and past the limit", BoxKind.Tyres, new Size(192, 173), () => options.tyres = "Car", hot),
                ("tyres: grid", BoxKind.Tyres, new Size(192, 173), () => options.tyres = "Grid", hot),
                ("slip: understeer, cost", BoxKind.Slip, new Size(269, 54), () => { }, Slip(new SlipState { Balance = Balance.Understeer, SpeedLost = 4.4f })),
                ("slip: oversteer", BoxKind.Slip, new Size(269, 54), () => { }, Slip(new SlipState { Balance = Balance.Oversteer, SpeedLost = 1.8f })),
                ("slip: wheelspin", BoxKind.Slip, new Size(269, 54), () => { }, Slip(new SlipState { WheelSpin = true })),
                ("radar: the sample lap", BoxKind.Radar, new Size(288, 324), () => { }, frame),
            };
            const int cellW = 600, cellH = 360;
            using (var sheet = new Bitmap(cellW * 3, (cellH + 28) * 3, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < tiles.Length; i++)
                {
                    var tile = tiles[i];
                    tile.set();
                    var area = new Rectangle(i % 3 * cellW + 4, i / 3 * (cellH + 28) + 4, cellW - 8, cellH - 8);
                    using (var backdrop = new System.Drawing.Drawing2D.LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                        g.FillRectangle(backdrop, area);
                    using (var box = new Bitmap(tile.size.Width, tile.size.Height, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Graphics.FromImage(box))
                        {
                            bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            BoxPainter.Paint(tile.kind, bg, new Rectangle(Point.Empty, tile.size), tile.f);
                        }
                        g.DrawImage(box, area.Left + (area.Width - tile.size.Width) / 2, area.Top + (area.Height - tile.size.Height) / 2);
                    }
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(tile.name, font, Brushes.White, area.Left + 4f, area.Bottom + 6f);
                }
                sheet.Save(Path.Combine(folder, "box-models.png"), ImageFormat.Png);
            }
            BoxPainter.Options = new BoxOptions();

            // The minimap with one ghost and with three chosen for the track (ADR-0029, stage 3), at twice its 1080p size.
            // And following the car, 150 m to the edge (the owner, 2026-12-04: a zoom with the exact distance).
            var maps = new[] { ("whole track, one ghost (the session best)", 1, false), ("whole track, three ghosts chosen", 3, false), ("following the car, 150 m, three ghosts", 3, true) };
            using (var sheet = new Bitmap(1860, 740, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                for (var i = 0; i < maps.Length; i++)
                {
                    var area = new Rectangle(i * 620 + 4, 4, 612, 700);
                    using (var backdrop = new System.Drawing.Drawing2D.LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                        g.FillRectangle(backdrop, area);
                    using (var box = new Bitmap(576, 648, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Graphics.FromImage(box))
                        {
                            bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            var radar = new GhostRadarDesign();
                            if (maps[i].Item3)
                            {
                                radar.mapView = nameof(MapView.Follow);
                                radar.mapRange = 150f;
                            }
                            BoxPainter.PaintMinimapBox(bg, new Rectangle(0, 0, 576, 648), BoxStyle.Standard(), radar, new DeltaBarDesign(),
                                                       MinimapDemo.At(still, GhostRef.Session, maps[i].Item2));
                        }
                        g.DrawImage(box, area.Left + 18, area.Top + 18);
                    }
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString("minimap: " + maps[i].Item1, font, Brushes.White, area.Left + 4f, area.Bottom + 8f);
                }
                sheet.Save(Path.Combine(folder, "minimap-ghosts.png"), ImageFormat.Png);
            }
        }

        /// <summary>
        /// The boxes that stand in for the game's HUD (2026-12-10): each alone at its size in the HUD preset
        /// on a 1080p screen, in each look or model it has (box-laps.png, box-laps-legacy.png…), and the
        /// whole HUD preset with the minimap and the speedometer over a dark and a bright sky, in the app's
        /// look and in the game's (hud-preset.png, hud-preset-bright.png, hud-preset-legacy.png,
        /// hud-preset-legacy-bright.png).
        /// </summary>
        private static void HudSheets(string folder, Frame frame)
        {
            var screen = new Size(1920, 1080);
            var preset = Preset.Hud("preview");
            Rectangle At(BoxPlacement b) => new Rectangle((int)(b.X * screen.Width), (int)(b.Y * screen.Height),
                                                          (int)(b.Width * screen.Width), (int)(b.Height * screen.Height));
            Bitmap Draw(BoxKind kind, Size size)
            {
                var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(box))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    BoxPainter.Paint(kind, g, new Rectangle(Point.Empty, size), frame);
                }
                return box;
            }
            const string legacy = nameof(HudLook.Legacy);
            var alone = new (BoxKind kind, string suffix, Action<BoxOptions> set)[]
            {
                (BoxKind.Laps, "", o => { }),
                (BoxKind.Laps, "-legacy", o => o.lapsLook = legacy),
                (BoxKind.Times, "", o => { }),
                (BoxKind.Times, "-legacy", o => o.timesLook = legacy),
                (BoxKind.Position, "", o => { }),
                (BoxKind.Position, "-legacy", o => o.positionLook = legacy),
                (BoxKind.Compass, "", o => { }),
                (BoxKind.Compass, "-ring", o => o.compassModel = nameof(CompassModel.Ring)),
            };
            foreach (var (kind, suffix, set) in alone)
            {
                var options = new BoxOptions();
                set(options);
                BoxPainter.Options = options;
                using (var box = Draw(kind, At(preset.Find(kind)!).Size))
                    box.Save(Path.Combine(folder, "box-" + kind.ToString().ToLowerInvariant() + suffix + ".png"), ImageFormat.Png);
            }
            // The whole preset, as over a 1080p game: legible over a dark and a bright sky (like the delta bar's "Céu claro").
            foreach (var game in new[] { false, true })
                foreach (var bright in new[] { false, true })
                {
                    var options = new BoxOptions();
                    if (game) options.lapsLook = options.timesLook = options.positionLook = legacy;
                    BoxPainter.Options = options;
                    using (var all = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
                    using (var g = Graphics.FromImage(all))
                    {
                        var area = new Rectangle(Point.Empty, screen);
                        if (bright) DeltaBarPainter.Scene(g, area, night: false);
                        else
                            using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                                g.FillRectangle(sky, area);
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        foreach (var b in preset.Boxes)
                        {
                            var kind = b.KindValue!.Value;
                            // The upcoming races box (it gives the laps box its total) shows only between the
                            // races, standing: never in this moment of a race.
                            if (kind == BoxKind.Races) continue;
                            var r = At(b);
                            if (kind == BoxKind.Speedometer)
                            {
                                // Its height follows its design, as over the game; in the game's look, the Legacy style.
                                var style = game ? Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.Layout == Core.Speedo.SpeedoLayout.Legacy) : Core.Speedo.SpeedoStyles.BuiltIn[0];
                                Speedo.SpeedoPainter.Paint(g, new RectangleF(r.X, r.Y, r.Width, r.Width * style.Aspect), style, Core.Speedo.SpeedoDemo.At(6.8), 0.0, new Speedo.SpeedoUnits());
                                continue;
                            }
                            using (var box = Draw(kind, r.Size)) g.DrawImage(box, r.Location);
                        }
                        all.Save(Path.Combine(folder, "hud-preset" + (game ? "-legacy" : "") + (bright ? "-bright" : "") + ".png"), ImageFormat.Png);
                    }
                }
            BoxPainter.Options = new BoxOptions();
        }

        /// <summary>
        /// The car's dynamics (2026-12-11): each box alone in each look, at its default size on a 1080p screen
        /// (box-drift-ruler.png and its -above, -left, -right and -hidden places, box-drift-minimal.png,
        /// box-gforce-classic.png, box-gforce-minimal.png, box-suspension-bars.png, box-suspension-trace.png;
        /// box-drift-ruler-big.png, at 160%, on a 3440 × 1440 screen), and the three with the default preset and the
        /// speedometer over a dark and a bright sky (dynamics-1080p.png, dynamics-1080p-bright.png), to see
        /// that they read over the game and sit clear of the others.
        /// </summary>
        private static void DynamicsSheets(string folder, Frame frame)
        {
            var screen = new Size(1920, 1080);
            Rectangle At(BoxPlacement b) => new Rectangle((int)(b.X * screen.Width), (int)(b.Y * screen.Height),
                                                          (int)(b.Width * screen.Width), (int)(b.Height * screen.Height));
            Bitmap Draw(BoxKind kind, Size size)
            {
                var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(box))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    BoxPainter.Paint(kind, g, new Rectangle(Point.Empty, size), frame);
                }
                return box;
            }
            var alone = new (BoxKind kind, string suffix, Action<BoxOptions> set)[]
            {
                // The ruler with its number under it (the default), then in the other places and at 160%
                // (that one in a 1440p screen's default box, below).
                (BoxKind.Drift, "-ruler", o => o.driftLook = nameof(DriftLook.Ruler)),
                (BoxKind.Drift, "-ruler-above", o => o.driftReadout = nameof(DriftReadoutPlace.Above)),
                (BoxKind.Drift, "-ruler-left", o => o.driftReadout = nameof(DriftReadoutPlace.Left)),
                (BoxKind.Drift, "-ruler-right", o => o.driftReadout = nameof(DriftReadoutPlace.Right)),
                (BoxKind.Drift, "-ruler-hidden", o => o.driftReadout = nameof(DriftReadoutPlace.Hidden)),
                (BoxKind.Drift, "-ruler-big", o => o.driftReadoutSize = 160),
                (BoxKind.Drift, "-minimal", o => o.driftLook = nameof(DriftLook.Minimal)),
                (BoxKind.GForce, "-classic", o => o.gforceLook = nameof(GForceLook.Classic)),
                (BoxKind.GForce, "-minimal", o => o.gforceLook = nameof(GForceLook.Minimal)),
                (BoxKind.Suspension, "-bars", o => o.suspensionLook = nameof(SuspensionLook.Bars)),
                (BoxKind.Suspension, "-trace", o => o.suspensionLook = nameof(SuspensionLook.Trace)),
            };
            foreach (var (kind, suffix, set) in alone)
            {
                var options = new BoxOptions();
                set(options);
                BoxPainter.Options = options;
                // The big number at its default size on a 3440 × 1440 screen (1032 × 158), where 160% fits
                // whole: on a 1080p screen the default box takes it up to about 140%.
                var placement = Preset.Placement(kind);
                var boxSize = suffix == "-ruler-big" ? new Size((int)(placement.Width * 3440), (int)(placement.Height * 1440)) : At(placement).Size;
                using (var box = Draw(kind, boxSize))
                    box.Save(Path.Combine(folder, "box-" + kind.ToString().ToLowerInvariant() + suffix + ".png"), ImageFormat.Png);
            }
            DriftPlacesSheet(Path.Combine(folder, "drift-places.png"), frame);
            BoxPainter.Options = new BoxOptions();
            foreach (var bright in new[] { false, true })
                using (var all = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(all))
                {
                    var area = new Rectangle(Point.Empty, screen);
                    if (bright) DeltaBarPainter.Scene(g, area, night: false);
                    else
                        using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                            g.FillRectangle(sky, area);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    // The driving boxes only: the tunes and notes show in the menus.
                    var boxes = Preset.Default("preview").Boxes.Select(b => b.KindValue!.Value)
                                      .Where(k => k != BoxKind.Tunes && k != BoxKind.CarNotes)
                                      .Concat(Ui.DynamicsPage.Kinds);
                    foreach (var kind in boxes)
                    {
                        var r = At(Preset.Placement(kind));
                        // The delta bar's height follows its look, as over the game.
                        if (kind == BoxKind.Delta) r.Height = (int)Math.Round(r.Width * new DeltaBarDesign().Aspect);
                        using (var box = Draw(kind, r.Size)) g.DrawImage(box, r.Location);
                    }
                    var speedo = Preset.Placement(BoxKind.Speedometer);
                    var style = Core.Speedo.SpeedoStyles.BuiltIn[0];
                    var sw = (int)(speedo.Width * screen.Width);
                    Speedo.SpeedoPainter.Paint(g, new RectangleF((float)(speedo.X * screen.Width), (float)(speedo.Y * screen.Height), sw, sw * style.Aspect), style, Core.Speedo.SpeedoDemo.At(6.8), 0.0, new Speedo.SpeedoUnits());
                    all.Save(Path.Combine(folder, "dynamics-1080p" + (bright ? "-bright" : "") + ".png"), ImageFormat.Png);
                }
        }

        /// <summary>
        /// The drift number's places and sizes (2026-12-11, drift-places.png): each place of the ruler and the
        /// minimal look, a row each, at 50% (8°, under the threshold), 100% (47° to the left, in the amber
        /// zone) and 200% over the dark box, at 100% with no box over a bright sky, and with no valid angle;
        /// first at the default size on a 1080p screen, then at the first default's 0.07 of its height
        /// (boxes placed before the number went under the ruler), so nothing is clipped and a thin box still reads.
        /// </summary>
        private static void DriftPlacesSheet(string path, Frame frame)
        {
            var wide = (int)(Preset.Placement(BoxKind.Drift).Width * 1920);
            var heights = new[] { (int)(Preset.Placement(BoxKind.Drift).Height * 1080), (int)(0.07 * 1080) };
            var left = frame.Drift.Clone();
            left.Angle = -47f;
            left.Side = -1;
            left.Peak = 52f;
            left.PeakSide = -1;
            var small = frame.Drift.Clone();
            small.Angle = 8f;
            small.Side = 1;
            small.Peak = 0f;
            small.PeakSide = 0;
            var none = frame.Drift.Clone();
            none.Valid = false;
            none.Angle = 0f;
            none.Side = 0;
            var columns = new (string name, int size, Core.Dynamics.DriftReading drift, bool bare)[]
            {
                ("50%, 8° (under the threshold)", 50, small, false),
                ("100%, 47° to the left", 100, left, false),
                ("200%, 25°", 200, frame.Drift, false),
                ("100%, no box, bright sky", 100, frame.Drift, true),
                ("100%, not valid (a dash)", 100, none, false),
            };
            var rows = Enum.GetNames(typeof(DriftReadoutPlace)).Concat(new[] { "Minimal" }).ToArray();
            const int gap = 14, label = 22;
            var rowHeight = heights.Select(h => h + label + gap).ToArray();
            var sheetHeight = label + rows.Length * rowHeight.Sum() + gap * 2;
            using (var sheet = new Bitmap(gap + columns.Length * (wide + gap), sheetHeight, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 9f))
            using (var ink = new SolidBrush(Color.FromArgb(220, 230, 235)))
            {
                var all = new Rectangle(0, 0, sheet.Width, sheet.Height);
                using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(all, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                    g.FillRectangle(sky, all);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var y = gap;
                for (var size = 0; size < heights.Length; size++)
                    foreach (var row in rows)
                    {
                        var h = heights[size];
                        g.DrawString(row + " — " + wide + "×" + h, font, ink, gap, y);
                        y += label;
                        for (var c = 0; c < columns.Length; c++)
                        {
                            var (name, percent, drift, bare) = columns[c];
                            var at = new Rectangle(gap + c * (wide + gap), y, wide, h);
                            if (size == 0 && row == rows[0]) g.DrawString(name, font, ink, at.Left + 200, y - label);
                            var options = new BoxOptions { driftReadoutSize = percent };
                            if (row == "Minimal") options.driftLook = nameof(DriftLook.Minimal);
                            else options.driftReadout = row;
                            BoxPainter.Options = options;
                            if (bare) DeltaBarPainter.Scene(g, at, night: false);
                            using (var box = new Bitmap(wide, h, PixelFormat.Format32bppArgb))
                            {
                                using (var bg = Graphics.FromImage(box))
                                {
                                    bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                    bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                    BoxPainter.Paint(BoxKind.Drift, bg, new Rectangle(0, 0, wide, h), new Frame { Drift = drift }, bare ? BoxStyle.Bare() : null);
                                }
                                g.DrawImage(box, at.Location);
                            }
                        }
                        y += h + gap;
                    }
                sheet.Save(path, ImageFormat.Png);
            }
            BoxPainter.Options = new BoxOptions();
        }

        /// <summary>
        /// The OBS server end to end, on a test port: the layout, the viewer page and one picture of the
        /// delta bar through its stream, written to obs-check.txt and obs-frame.png.
        /// </summary>
        private static void ObsCheck(string folder, Frame frame)
        {
            var report = new StringBuilder();
            using (var server = new Obs.ObsServer(8939, network: false))
            {
                server.Start();
                report.AppendLine("running: " + server.Running + (server.Error != null ? " (" + server.Error + ")" : ""));
                var design = new DeltaBarDesign();
                server.SetLayout(new[] { DemoPlace(design) });
                using (var picture = new Bitmap(768, (int)(768 * design.Aspect), PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(picture))
                        DeltaBarPainter.Paint(g, new RectangleF(0, 0, picture.Width, picture.Height), design, DeltaBarReading.From(frame.Delta, design.Top), 0.0);
                    report.AppendLine("layout.json: " + Get(8939, "/layout.json"));
                    var page = Get(8939, "/box/delta");
                    report.AppendLine("viewer page: " + page.Length + " chars, has EventSource: " + page.Contains("EventSource"));
                    // A page watches the stream; the picture is published while it waits.
                    string? data = null;
                    var reader = new System.Threading.Thread(() => data = FirstFrame(8939, "/events?ids=delta&v=" + Obs.ObsPages.Version.ToString(CultureInfo.InvariantCulture)));
                    reader.Start();
                    System.Threading.Thread.Sleep(300);
                    report.AppendLine("watched: " + server.Watched("delta"));
                    server.Publish("delta", picture);
                    reader.Join(5000);
                    // "delta <drawn at> <PNG>" (the time since 2026-12-16).
                    var parts = data?.Split(' ') ?? new string[0];
                    if (parts.Length == 3 && parts[0] == "delta" && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    {
                        var png = Convert.FromBase64String(parts[2]);
                        File.WriteAllBytes(Path.Combine(folder, "obs-frame.png"), png);
                        using (var back = new Bitmap(new MemoryStream(png)))
                        {
                            // The PNG must hold the same pixels as the picture drawn.
                            var differ = 0;
                            for (var y = 0; y < back.Height; y += 3)
                                for (var x = 0; x < back.Width; x += 3)
                                    if (back.GetPixel(x, y).ToArgb() != picture.GetPixel(x, y).ToArgb()) differ++;
                            report.AppendLine("frame: " + png.Length + " bytes, " + back.Width + "x" + back.Height + ", corner alpha " + back.GetPixel(0, 0).A + ", pixels unlike the picture: " + differ);
                        }
                    }
                    else
                    {
                        report.AppendLine("frame: none (" + (data ?? "null") + ")");
                    }
                    // A page from before 2026-12-16 (no v=) must still get "delta <PNG>": OBS keeps pages open for days.
                    var old = FirstFrame(8939, "/events?ids=delta");
                    var oldParts = old?.Split(' ') ?? new string[0];
                    var oldOk = false;
                    if (oldParts.Length == 2 && oldParts[0] == "delta")
                        try
                        {
                            using (var back = new Bitmap(new MemoryStream(Convert.FromBase64String(oldParts[1]))))
                                oldOk = back.Width == picture.Width && back.Height == picture.Height;
                        }
                        catch (Exception e) when (e is FormatException || e is ArgumentException)
                        {
                            // Not a PNG: reported below.
                        }
                    report.AppendLine("old page format: " + (oldOk ? "ok" : "WRONG (" + (old == null ? "null" : old.Substring(0, Math.Min(40, old.Length))) + ")") + ", old page noticed: " + server.OldPage());
                }

                // Speed: a PNG from GDI+ against FastPng, for the delta bar and a speedometer at 1080p sizes.
                var speedo = new Bitmap(420, 420, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(speedo))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    Speedo.SpeedoPainter.Paint(g, new RectangleF(0, 0, 420, 420), Core.Speedo.SpeedoStyles.BuiltIn[0], Core.Speedo.SpeedoDemo.At(6.8), 0.0, new Speedo.SpeedoUnits());
                }
                using (speedo)
                {
                    foreach (var (name, bitmap) in new[] { ("speedometer 420x420", speedo) })
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        for (var i = 0; i < 20; i++)
                            using (var m = new MemoryStream()) bitmap.Save(m, ImageFormat.Png);
                        var gdi = clock.Elapsed.TotalMilliseconds / 20;
                        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var pixels = new byte[data.Stride * data.Height];
                        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                        var stride = data.Stride;
                        bitmap.UnlockBits(data);
                        clock.Restart();
                        byte[] fast = new byte[0];
                        for (var i = 0; i < 20; i++) fast = Obs.FastPng.Encode(pixels, bitmap.Width, bitmap.Height, stride);
                        var mine = clock.Elapsed.TotalMilliseconds / 20;
                        report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}: GDI+ PNG {1:0.0} ms, FastPng {2:0.0} ms ({3} bytes)", name, gdi, mine, fast.Length));
                    }

                    // Pictures a second that reach a page: the speedometer published 60 times a second for 3 s.
                    var received = 0;
                    var counting = new System.Threading.Thread(() => received = CountFrames(8939, "/events?ids=speedometer", 3200));
                    counting.Start();
                    System.Threading.Thread.Sleep(300);
                    var start = System.Diagnostics.Stopwatch.StartNew();
                    var published = 0;
                    var demo = 0.0;
                    while (start.ElapsedMilliseconds < 3000)
                    {
                        using (var g = Graphics.FromImage(speedo))
                        {
                            g.Clear(Color.Transparent);
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            Speedo.SpeedoPainter.Paint(g, new RectangleF(0, 0, 420, 420), Core.Speedo.SpeedoStyles.BuiltIn[0], Core.Speedo.SpeedoDemo.At(demo), 0.0, new Speedo.SpeedoUnits());
                        }
                        demo += 1.0 / 60.0;
                        server.Publish("speedometer", speedo);
                        published++;
                        var rest = 16 - (int)start.ElapsedMilliseconds % 16;
                        System.Threading.Thread.Sleep(Math.Max(1, rest));
                    }
                    counting.Join(5000);
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "speedometer stream: {0} pictures published, {1} reached the page in 3 s ({2:0} a second)", published, received, received / 3.0));
                }

                // What one picture of each box costs to draw, at its 1080p size (the app's thread pays it).
                void Time(string name, int w, int h, Action<Graphics, Rectangle> paint)
                {
                    using (var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        for (var i = 0; i < 30; i++)
                            using (var g = Graphics.FromImage(bitmap))
                            {
                                g.Clear(Color.Transparent);
                                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                paint(g, new Rectangle(0, 0, w, h));
                            }
                        report.AppendLine(string.Format(CultureInfo.InvariantCulture, "draw {0} {1}x{2}: {3:0.0} ms", name, w, h, clock.Elapsed.TotalMilliseconds / 30));
                    }
                }
                var styles = Core.Speedo.SpeedoStyles.BuiltIn;
                for (var i = 0; i < styles.Count; i++)
                {
                    var style = styles[i];
                    Time("speedometer " + style.name, 420, (int)(420 * style.Aspect), (g, r) => Speedo.SpeedoPainter.Paint(g, r, style, Core.Speedo.SpeedoDemo.At(6.8), 0.0, new Speedo.SpeedoUnits()));
                }
                var bar = new DeltaBarDesign();
                Time("delta bar", 768, (int)(768 * bar.Aspect), (g, r) => DeltaBarPainter.Paint(g, r, bar, DeltaBarReading.From(frame.Delta, bar.Top), 0.0));
                foreach (var kind in new[] { BoxKind.Inputs, BoxKind.Tyres, BoxKind.Slip, BoxKind.Car })
                    Time(kind.ToString(), 576, kind == BoxKind.Inputs ? 108 : 200, (g, r) => BoxPainter.Paint(kind, g, r, frame, BoxStyle.Standard()));
                // The boxes that stand in for the game's HUD, at their sizes in the HUD preset (2026-12-10).
                foreach (var b in Preset.Hud("preview").Boxes)
                {
                    var kind = b.KindValue!.Value;
                    if (Array.IndexOf(Ui.HudPage.Kinds, kind) < 0) continue;
                    Time(kind.ToString(), (int)(b.Width * 1920), (int)(b.Height * 1080), (g, r) => BoxPainter.Paint(kind, g, r, frame, BoxStyle.Standard()));
                }
                // The car's dynamics (2026-12-11), at their default sizes.
                foreach (var kind in Ui.DynamicsPage.Kinds)
                {
                    var b = Preset.Placement(kind);
                    Time(kind.ToString(), (int)(b.Width * 1920), (int)(b.Height * 1080), (g, r) => BoxPainter.Paint(kind, g, r, frame, BoxStyle.Standard()));
                }
            }
            File.WriteAllText(Path.Combine(folder, "obs-check.txt"), report.ToString(), new UTF8Encoding(false));
        }

        /// <summary>How many "frame" events a page gets in the given time.</summary>
        private static int CountFrames(int port, string path, int milliseconds)
        {
            var count = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using (var client = new System.Net.Sockets.TcpClient("127.0.0.1", port))
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = 2500;
                var request = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\n\r\n");
                stream.Write(request, 0, request.Length);
                using (var reader = new StreamReader(stream, Encoding.ASCII))
                {
                    try
                    {
                        string? line;
                        while (clock.ElapsedMilliseconds < milliseconds && (line = reader.ReadLine()) != null)
                            if (line == "event: frame") count++;
                    }
                    catch (IOException)
                    {
                        // Timed out waiting: done.
                    }
                }
            }
            return count;
        }

        /// <summary>Where the demo's delta bar sits on a 1920 × 1080 scene, with its design's own shape, as the app places it.</summary>
        private static Obs.ObsServer.Place DemoPlace(DeltaBarDesign design) =>
            new Obs.ObsServer.Place { Id = "delta", X = 0.3, Y = 0.02, W = 0.4, H = 0.4 * 1920 * design.Aspect / 1080 };

        private static string Get(int port, string path)
        {
            using (var client = new System.Net.Sockets.TcpClient("127.0.0.1", port))
            using (var stream = client.GetStream())
            {
                var request = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\n\r\n");
                stream.Write(request, 0, request.Length);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var all = reader.ReadToEnd();
                    var body = all.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    return body >= 0 ? all.Substring(body + 4) : all;
                }
            }
        }

        private static string? FirstFrame(int port, string path)
        {
            using (var client = new System.Net.Sockets.TcpClient("127.0.0.1", port))
            using (var stream = client.GetStream())
            {
                stream.ReadTimeout = 5000;
                var request = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.1\r\nHost: 127.0.0.1\r\n\r\n");
                stream.Write(request, 0, request.Length);
                using (var reader = new StreamReader(stream, Encoding.ASCII))
                {
                    string? line;
                    var frame = false;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line == "event: frame") frame = true;
                        else if (frame && line.StartsWith("data: ", StringComparison.Ordinal)) return line.Substring(6);
                    }
                }
            }
            return null;
        }

        /// <param name="lapsFrom">A folder of laps to show (use a copy); the player's when null. Only read.</param>
        public static void Render(string folder, string? lapsFrom = null)
        {
            Directory.CreateDirectory(folder);
            var frame = OverlayManager.SampleFrame();
            frame.Screen = OverlayManager.SampleScreen(null);
            var screen = new Size(1920, 1080);
            var preset = Preset.Default("preview");

            // All boxes in place over a plain backdrop, as they would sit on a 1080p game screen.
            using (var all = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(all))
            {
                using (var backdrop = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(Point.Empty, screen), Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                    g.FillRectangle(backdrop, new Rectangle(Point.Empty, screen));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                foreach (var b in preset.Boxes)
                {
                    var r = new Rectangle((int)(b.X * screen.Width), (int)(b.Y * screen.Height),
                                          (int)(b.Width * screen.Width), (int)(b.Height * screen.Height));
                    // The delta bar's height follows its look, as over the game.
                    if (b.KindValue == BoxKind.Delta) r.Height = (int)Math.Round(r.Width * new DeltaBarDesign().Aspect);
                    using (var box = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Graphics.FromImage(box))
                        {
                            bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            BoxPainter.Paint(b.KindValue!.Value, bg, new Rectangle(Point.Empty, r.Size), frame);
                        }
                        box.Save(Path.Combine(folder, "box-" + b.Kind.ToLowerInvariant() + ".png"), ImageFormat.Png);
                        g.DrawImage(box, r.Location);
                    }
                }
                // The speedometer too (not in the default preset), in its first style.
                var speedo = Preset.Placement(BoxKind.Speedometer);
                var style = Core.Speedo.SpeedoStyles.BuiltIn[0];
                var sw = (int)(speedo.Width * screen.Width);
                var sr = new RectangleF((float)(speedo.X * screen.Width), (float)(speedo.Y * screen.Height), sw, sw * style.Aspect);
                Speedo.SpeedoPainter.Paint(g, sr, style, Core.Speedo.SpeedoDemo.At(6.8), 0.0, new Speedo.SpeedoUnits());
                all.Save(Path.Combine(folder, "overlay-1080p.png"), ImageFormat.Png);
            }

            // Every built-in speedometer style, accelerating and braking.
            SpeedoSheet(Path.Combine(folder, "speedo-accelerating.png"), Core.Speedo.SpeedoDemo.At(6.8));
            SpeedoSheet(Path.Combine(folder, "speedo-braking.png"), Core.Speedo.SpeedoDemo.At(8.4));
            // "RPM as a number" off and on in every style (the owner found it did nothing on the bar, 2026-12-04).
            var rpmBoth = new List<Core.Speedo.SpeedoDesign>();
            foreach (var style in Core.Speedo.SpeedoStyles.BuiltIn)
                foreach (var on in new[] { false, true })
                {
                    var copy = style.Copy();
                    copy.showRpm = on;
                    copy.name = style.name + (on ? " + rpm" : " − rpm");
                    rpmBoth.Add(copy);
                }
            // The race dash, where the rpm number takes the right: every mix of rpm, power and boost.
            foreach (var (rpm, power, boost) in new[] { (false, false, false), (false, true, false), (false, true, true), (true, true, true) })
            {
                var copy = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.layout == "Digital").Copy();
                copy.showRpm = rpm;
                copy.showPower = power;
                copy.showBoost = boost;
                copy.name = (rpm ? "rpm " : "") + (power ? "cv " : "") + (boost ? "psi" : "") + (rpm || power || boost ? "" : "nada");
                rpmBoth.Add(copy);
            }
            SpeedoSheet(Path.Combine(folder, "speedo-rpm-number.png"), Core.Speedo.SpeedoDemo.At(6.8), rpmBoth);
            LegacySheet(Path.Combine(folder, "speedo-legacy.png"));
            LegacyExtrasSheet(Path.Combine(folder, "speedo-legacy-extras.png"));
            PanelSheet(Path.Combine(folder, "speedo-panel.png"));
            DeltaSheet(Path.Combine(folder, "deltabar-looks.png"));
            ModelsSheets(folder, frame);
            RacesSheet(folder);
            HudSheets(folder, frame);
            DynamicsSheets(folder, frame);
            ObsCheck(folder, frame);
            // The learned engine curve of a made-up car, in third gear at 5,600 rpm.
            using (var chart = new Ui.EngineChart { Size = new Size(900, 260), Curve = Core.Speedo.EngineDemo.Curve(), Gear = 3, Rpm = 5600f })
            using (var picture = new Bitmap(900, 260))
            {
                chart.DrawToBitmap(picture, new Rectangle(0, 0, 900, 260));
                picture.Save(Path.Combine(folder, "engine-curve.png"), ImageFormat.Png);
            }

            using (var form = new MainForm(startHidden: false, preview: true, lapsFolder: lapsFrom))
            {
                // The home page's news: a news.json put in the folder (the site's /data/news.json), if any.
                var news = Path.Combine(folder, "news.json");
                if (File.Exists(news)) form.News.Use(Screens.NewsStore.Parse(File.ReadAllText(news)));
                // The new-version notice: an app.json put in the folder (the site's /data/app.json), if any.
                var version = Path.Combine(folder, "app.json");
                if (File.Exists(version)) form.Updates.Use(Core.AppVersion.FromSite(File.ReadAllText(version)));
                // On a copy of the laps, the lists with their route names (worked out in the background otherwise).
                if (lapsFrom != null) form.FillRoutesNow();
                // Laid out off screen: controls only draw once the window has been shown.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                // Two laps of the newest track chosen as ghosts, to show their marks in the list (--preview saves no settings).
                var newest = LapLibrary.Tracks(form.Laps.List()).FirstOrDefault();
                if (newest != null)
                    foreach (var lap in newest.Laps.Skip(1).Take(2)) GhostPicks.Toggle(form.Settings.Ghosts!, lap);
                // One picture per page: main-home.png, main-overlays.png and so on.
                form.RenderPages(folder);
                // The HUD tab with each of its four boxes chosen (main-hud-laps.png…).
                form.RenderHudBoxes(folder);
                // The Dynamics tab with each of its three boxes chosen (main-dynamics-drift.png…).
                form.RenderDynamicsBoxes(folder);
                // The Inputs tab with each of its three boxes chosen (main-commands-inputs.png, -pad, -ghostpad).
                form.RenderCommandsBoxes(folder);
                SpeedoArranging(form, folder);
                // More than one speedometer (2026-12-13): the tab with the second one picked.
                form.RenderSpeedoSlots(folder);
                if (File.Exists(news)) form.RenderNewsOpen(folder);
                var laps = form.Laps.List();
                using (var clean = Ui.LapCleanup.Make(laps, form.GhostFiles(), out _)) ShootDialog(clean, Path.Combine(folder, "laps-clean.png"));
                // Settings › About: the two licence windows (ADR-0032).
                using (var licence = Ui.Dialogs.TextWindow(T.Get("about.licence.read"), Ui.Licences.Project())) ShootDialog(licence, Path.Combine(folder, "about-licence.png"));
                using (var notices = Ui.Dialogs.TextWindow(T.Get("about.thirdparty.read"), Ui.Licences.ThirdParty())) ShootDialog(notices, Path.Combine(folder, "about-notices.png"));
#if COLLABORATOR
                if (laps.Count > 0)
                    using (var send = Collab.CollabUi.SendForm(form, laps[0], out _, out _)) ShootDialog(send, Path.Combine(folder, "collab-send.png"));
#endif
                // The narrowest window, and one as wide as the screen: a row must still be easy to follow.
                form.ClientSize = new Size(Ui.Theme.S(760), Ui.Theme.S(760));
                Application.DoEvents();
                form.RenderPages(folder, "narrow-");
                form.RenderDynamicsBoxes(folder, "narrow-dynamics-");
                form.RenderCommandsBoxes(folder, "narrow-commands-");
                form.Size = new Size(Math.Min(SystemInformation.MaxWindowTrackSize.Width, Ui.Theme.S(2560)), Ui.Theme.S(1200));
                Application.DoEvents();
                form.RenderPages(folder, "wide-");
            }
        }

        /// <summary>
        /// Arranging the speedometer's pieces (the owner's request of 2026-12-08), on Rali with its shift lights: as
        /// the model puts them, then the owner's example (the rev counter at the bottom, the gear on the other side),
        /// while arranging and done. Shown, never saved.
        /// </summary>
        private static void SpeedoArranging(MainForm form, string folder)
        {
            // Tall enough for the whole designs card above the tabs.
            var size = form.ClientSize;
            form.ClientSize = new Size(Ui.Theme.S(1400), Ui.Theme.S(1040));
            Application.DoEvents();
            var builtIn = Core.Speedo.SpeedoStyles.BuiltIn.First(s => s.name == "Rali");
            var rali = builtIn.Copy();
            // The name the player sees, in the app's language ("Rally" in English).
            rali.name = Ui.Workbench.Shown(builtIn);
            rali.showShiftLights = true;
            rali.Clean();
            form.RenderSpeedoBench(Path.Combine(folder, "speedo-arrange.png"), bench => bench.ShowForPicture(rali, true, Core.Speedo.SpeedoPart.Gear));
            var moved = rali.Copy();
            var home = new List<Speedo.SpeedoPartBox>();
            using (var bmp = new Bitmap(300, (int)Math.Ceiling(300 * moved.Aspect)))
            using (var g = Graphics.FromImage(bmp))
                Speedo.SpeedoPainter.Paint(g, new RectangleF(0f, 0f, bmp.Width, bmp.Height), moved, Core.Speedo.SpeedoDemo.At(6.8), 6.8, new Speedo.SpeedoUnits(), home);
            RectangleF Home(Core.Speedo.SpeedoPart part) => home.First(b => b.Part == part).Home;
            var height = Core.Speedo.SpeedoDesign.Units * moved.Aspect;
            var tach = Home(Core.Speedo.SpeedoPart.Tach);
            var gear = Home(Core.Speedo.SpeedoPart.Gear);
            var speed = Home(Core.Speedo.SpeedoPart.Speed);
            var middle = (speed.Top + speed.Bottom) / 2f - tach.Height;
            moved.Move(Core.Speedo.SpeedoPart.Tach, 150f, height - 4f - tach.Height / 2f, 1f);
            moved.Move(Core.Speedo.SpeedoPart.Gear, 300f - gear.Left - gear.Width / 2f, middle, 1f);
            moved.Move(Core.Speedo.SpeedoPart.Speed, gear.Left + speed.Width / 2f, middle, 1f);
            moved.Move(Core.Speedo.SpeedoPart.Assists, 185f, middle, 1f);
            moved.Clean();
            form.RenderSpeedoBench(Path.Combine(folder, "speedo-arrange-moved.png"), bench => bench.ShowForPicture(moved, true, Core.Speedo.SpeedoPart.Tach));
            form.RenderSpeedoBench(Path.Combine(folder, "speedo-arrange-done.png"), bench => bench.ShowForPicture(moved, false, null));
            ArrangeByMouse(form, folder, rali);
            form.RenderSpeedoBench(Path.Combine(folder, "speedo-arrange-back.png"), bench => bench.ShowForPicture(form.Speedo.Current, false, null));
            form.ClientSize = size;
            Application.DoEvents();
        }

        /// <summary>
        /// Arranging with the mouse and the keys, through the preview's own handlers (--preview saves no designs):
        /// drag the gear (a picture with the snapping lines, the button still held), a corner, the wheel, the
        /// arrows, Delete and the tray. Writes speedo-arrange.txt, a line per step.
        /// </summary>
        private static void ArrangeByMouse(MainForm form, string folder, Core.Speedo.SpeedoDesign design)
        {
            var report = new StringBuilder();
            Ui.Workbench? held = null;
            var gear = Core.Speedo.SpeedoPart.Gear;
            // Off screen, a control only paints when drawn into a picture.
            void Paint(Control c)
            {
                using (var picture = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height))) c.DrawToBitmap(picture, new Rectangle(0, 0, picture.Width, picture.Height));
            }
            void Call(Control c, string name, EventArgs e) =>
                typeof(Control).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(c, new object[] { e });
            void Mouse(string name, MouseButtons button, Point at, int delta = 0)
            {
                Call(held!.View, name, new MouseEventArgs(button, name == "OnMouseDown" ? 1 : 0, at.X, at.Y, delta));
                Paint(held.View);
            }
            void Key(Keys key)
            {
                Call(held!.View, "OnKeyDown", new KeyEventArgs(key));
                Paint(held.View);
            }
            Point Middle(Rectangle r) => new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            string Place(Core.Speedo.SpeedoPart part)
            {
                var d = held!.ShownDesign;
                var p = d.PlaceOf(part);
                return part + (d.Shows(part) ? "" : " hidden") + (p == null ? " where the model puts it"
                    : string.Format(CultureInfo.InvariantCulture, " at {0:0.0}, {1:0.0}, size {2:0.00}", p.x, p.y, p.size));
            }
            form.RenderSpeedoBench(Path.Combine(folder, "speedo-arrange-drag.png"), bench =>
            {
                held = bench;
                bench.ShowForPicture(design.Copy(), true, null);
                Paint(bench.View);
                var from = Middle(bench.View.PixelsOf(gear)!.Value);
                report.AppendLine("gear's box before: " + bench.View.PixelsOf(gear) + ", " + Place(gear));
                Mouse("OnMouseDown", MouseButtons.Left, from);
                for (var i = 1; i <= 8; i++) Mouse("OnMouseMove", MouseButtons.Left, new Point(from.X + i * 20, from.Y + i * 2));
                report.AppendLine("dragged 160 px right, 16 down (button held): " + Place(gear) + " · design " + bench.ShownDesign.name);
            });
            Mouse("OnMouseUp", MouseButtons.Left, Point.Empty);
            var box = held!.View.PixelsOf(gear)!.Value;
            Mouse("OnMouseDown", MouseButtons.Left, new Point(box.Right, box.Bottom));
            Mouse("OnMouseMove", MouseButtons.Left, new Point(box.Right + 30, box.Bottom + 10));
            Mouse("OnMouseUp", MouseButtons.Left, Point.Empty);
            report.AppendLine("bottom right corner pulled 30 px: " + Place(gear) + ", box " + held.View.PixelsOf(gear));
            Mouse("OnMouseWheel", MouseButtons.None, Middle(held.View.PixelsOf(gear)!.Value), -120);
            report.AppendLine("wheel down over it: " + Place(gear));
            Key(Keys.Left | Keys.Shift);
            report.AppendLine("Shift+Left: " + Place(gear));
            Key(Keys.Delete);
            report.AppendLine("Delete: " + Place(gear) + ", showGear " + held.ShownDesign.showGear + ", in the tray " + held.View.ChipOf(gear));
            Mouse("OnMouseDown", MouseButtons.Left, Middle(held.View.ChipOf(gear)!.Value));
            Mouse("OnMouseUp", MouseButtons.Left, Point.Empty);
            report.AppendLine("its chip clicked: " + Place(gear) + ", showGear " + held.ShownDesign.showGear);
            var tach = Core.Speedo.SpeedoPart.Tach;
            Mouse("OnMouseDown", MouseButtons.Left, Middle(held.View.PixelsOf(tach)!.Value));
            Mouse("OnMouseUp", MouseButtons.Left, Point.Empty);
            Key(Keys.Delete);
            report.AppendLine("rev counter chosen, Delete: " + Place(tach) + ", entries " + held.ShownDesign.places.Count);
            Mouse("OnMouseDown", MouseButtons.Left, Middle(held.View.ChipOf(tach)!.Value));
            Mouse("OnMouseUp", MouseButtons.Left, Point.Empty);
            report.AppendLine("its chip clicked: " + Place(tach) + ", entries " + held.ShownDesign.places.Count);
            File.WriteAllText(Path.Combine(folder, "speedo-arrange.txt"), report.ToString());
        }

        /// <summary>The app's window alone (Program.cs, <c>--preview-window</c>): the pages asked, in the look asked.</summary>
        public static void RenderWindow(string folder, string[] options)
        {
            Directory.CreateDirectory(folder);
            string? Value(string name) => options.Where(o => o.StartsWith(name + "=", StringComparison.Ordinal)).Select(o => o.Substring(name.Length + 1)).FirstOrDefault();
            using (var form = new MainForm(startHidden: false, preview: true, lapsFolder: Value("laps")))
            {
                var look = form.Look;
                if (Value("ground") is string ground)
                {
                    look.ground = ground[0] == '#' ? Core.Look.AppLook.CustomGround : ground;
                    if (ground[0] == '#') look.groundColour = ground;
                }
                if (Value("glasstone") is string tone) look.glassTone = tone;
                if (Value("cards") is string cards) look.cardColour = cards;
                if (Value("through") is string through) look.cardGlass = int.Parse(through, CultureInfo.InvariantCulture);
                if (Value("power") is string power)
                {
                    look.glowStrength = int.Parse(power, CultureInfo.InvariantCulture);
                    look.glow = look.glowStrength > 0;
                }
                if (Value("accent") is string accent) look.UseCustom(accent, Value("accent2") ?? "");
                if (Value("text") is string text) look.textSize = int.Parse(text, CultureInfo.InvariantCulture);
                look.menuNames = options.Contains("names");
                if (Value("lang") is string lang) T.Use(lang);
                look.dots = !options.Contains("plain");
                Ui.HomePage.StepsInPictures = options.Contains("steps");
                var news = Path.Combine(folder, "news.json");
                if (File.Exists(news)) form.News.Use(Screens.NewsStore.Parse(File.ReadAllText(news)));
                if (Value("laps") != null) form.FillRoutesNow();
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-9000, -9000);
                form.ShowInTaskbar = false;
                form.Show();
                // "dpi=144": as on a monitor at 150%.
                if (Value("dpi") is string dpi) Ui.Theme.SetDpi(int.Parse(dpi, CultureInfo.InvariantCulture));
                // "live": the look changed with the pages already made, as in Settings › Appearance; else a window made in it.
                if (options.Contains("live")) form.OpenAll();
                form.ApplyLook();
                if (!options.Contains("live")) form.RebuildUi();
                var size = (Value("size") ?? "1280x860").Split('x').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
                form.ClientSize = new Size(Ui.Theme.S(size[0]), Ui.Theme.S(size[1]));
                Application.DoEvents();
                if (Value("clicks") is string part)
                {
                    WindowClicks.Run(form, folder, part);
                    return;
                }
                // "motion=home-overlays,overlays-delta": the changes of page in pictures, and how long each takes to draw.
                if (options.Contains("open"))
                {
                    form.RenderOpenings(folder, options.Contains("warm"));
                    return;
                }
                if (options.Contains("glass"))
                {
                    form.CheckGlass(folder);
                    return;
                }
                if (Value("motion") is string turns)
                {
                    foreach (var turn in turns.Split(',')) form.RenderMotion(folder, turn.Split('-')[0], turn.Split('-')[1]);
                    return;
                }
                // "design=Monocelha": the speedometer's page with this one shown; "game": where it goes on the game's screen.
                if (Value("design") is string named) form.ShowDesign(named, options.Contains("game"), Value("scene"));
                // "feel=dualsense:2": the vibration page with this controller and this effect open; "link": its closed part too; "lit": the photo as in a test.
                if (Value("feel") is string feel)
                {
                    form.Go("feel");
                    var vibration = (Ui.FeelPage)form.PageOf("feel");
                    vibration.Pose(feel.Split(':')[0], int.Parse(feel.Split(':')[1], CultureInfo.InvariantCulture), options.Contains("link"));
                    if (options.Contains("lit")) vibration.PoseLit();
                    vibration.PoseTop(options.Contains("changed"), options.Contains("presets"));
                    if (options.Contains("changed"))
                        for (var i = 0; i < 12; i++)
                        {
                            // The window's tick works out that the preset changed.
                            System.Threading.Thread.Sleep(60);
                            Application.DoEvents();
                        }
                }
                form.RenderPages(folder, "", Value("pages")?.Split(','));
                if (Value("search") is string sought) form.RenderSearch(folder, sought);
                if (!options.Contains("parts")) return;
                form.RenderSearch(folder, "delta");
                RenderParts(folder);
                using (var dialog = Ui.Dialogs.TextWindow("Licença", string.Join("\n", Enumerable.Repeat("Um texto para ler e copiar.", 40))))
                    ShootAlone(dialog.Controls[0], dialog.ClientSize, Path.Combine(folder, "dialog.png"));
            }
        }

        /// <summary>A window that never comes to the front.</summary>
        private sealed class QuietForm : Form
        {
            protected override bool ShowWithoutActivation => true;
        }

        /// <summary>Photographs a control alone, off the screen.</summary>
        private static void ShootAlone(Control control, Size size, string path)
        {
            using (var form = new QuietForm { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Location = new Point(-9000, -9000), ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None, ClientSize = size })
            {
                form.Controls.Add(control);
                form.Show();
                Application.DoEvents();
                using (var shot = new Bitmap(size.Width, size.Height))
                {
                    control.DrawToBitmap(shot, new Rectangle(Point.Empty, size));
                    shot.Save(path, ImageFormat.Png);
                }
            }
        }

        /// <summary>Every piece of the window's cards on one page (2026-12-19), for who builds a page: parts.png.</summary>
        private static void RenderParts(string folder)
        {
            var page = new Ui.Page("Peças") { Dock = DockStyle.Fill };
            var chips = page.Content.Add(new Ui.Row());
            chips.Add(new Ui.TextBlock("Na página", Ui.Theme.Body(), Ui.Theme.Muted));
            chips.Add(new Ui.Segmented(new[] { ("a", "Pontos"), ("b", "Contínuo") }) { Value = "a" });
            chips.Add(new Ui.StatusPill("Recebendo · 60/s", Ui.Theme.Accent));
            chips.Add(new Ui.PillButton("Ligar overlays", Ui.PillKind.Primary, Ui.Theme.Glyph.Play));
            chips.Add(new Ui.PillButton("Ajustar", Ui.PillKind.Secondary));
            var grid = page.Content.Add(new Ui.CardGrid());
            Ui.Card Card(string eyebrow, string title, string description, int span = 1) => grid.Add(new Ui.Card(eyebrow, title, description) { PinLast = true }, span);

            var overlays = Card("Overlays", "Preset em uso", "");
            overlays.Add(new Ui.BigNumber("13", "caixas que aparecem e somem sozinhas"));
            var dots = overlays.Add(new Ui.DotCount());
            dots.Set(Enumerable.Range(0, 13).Select(i => i < 11).ToArray());
            overlays.Add(new Ui.Row()).Add(new Ui.PillButton("Ajustar", Ui.PillKind.Secondary));

            var data = Card("Data Out", "", "");
            data.Add(new Ui.BigNumber("5300", "porta · telemetria do jogo"));
            data.Add(new Ui.DotPulse());
            data.Add(new Ui.StatusPill("60 pacotes por segundo", Ui.Theme.Accent) { AlignLeft = true });

            var lap = Card("Última volta", "", "");
            lap.Add(Ui.Parts.Number("1:42.318", points: 30f));
            lap.Add(Ui.Parts.Label("Circuito · 5,2 km"));
            lap.Add(new Ui.DotProgress(0.62f));
            lap.Add(new Ui.CodeBox("http://127.0.0.1:5310/obs/velocimetro"));

            var steps = Card("Primeiros passos", "", "", 2);
            var track = steps.Add(new Ui.StepTrack("Data Out", "Telemetria", "Preset", "Na pista"));
            track.Set(0, true);
            track.Set(1, true);
            steps.Add(new Ui.DotProgress(track.Share));

            var look = Card("Aparência", "Cor de destaque", "");
            look.Add(new Ui.Swatches(new[] { ("a", "Laranja vivo", Color.FromArgb(0xff, 0x4d, 0x1f), Color.FromArgb(0xff, 0x4d, 0x1f)), ("b", "Limão", Color.FromArgb(0xca, 0xff, 0x02), Color.FromArgb(0xca, 0xff, 0x02)), ("c", "Vaporwave", Color.FromArgb(0xff, 0x6a, 0xd5), Color.FromArgb(0x00, 0xcc, 0xff)), ("d", "Branco", Color.FromArgb(0xf2, 0xf4, 0xf6), Color.FromArgb(0xf2, 0xf4, 0xf6)) }) { Value = "b" });
            look.Add(new Ui.Segmented(new[] { ("a", "Pontos"), ("b", "Contínuo") }) { Value = "a" });

            var rows = Card("Opções", "Linhas de ajuste", "As mesmas de antes, no visual novo.", Ui.CardGrid.WholeRow);
            rows.Highlight = true;
            rows.Add(new Ui.Toggle("Ligado", "", true));
            rows.Add(new Ui.Toggle("Desligado", "", false));
            rows.Add(new Ui.SliderRow("Opacidade", 0, 100, 1)).SetQuietly(62);
            rows.Add(new Ui.CheckRow("Marcado")).SetQuietly(true);
            rows.Add(new Ui.CheckRow("Desmarcado"));
            rows.Add(new Ui.ColourRow("Cor"));
            rows.Add(new Ui.Field("Texto numa caixa"));
            ShootAlone(page, new Size(Ui.Theme.S(1100), Ui.Theme.S(1180)), Path.Combine(folder, "parts.png"));
        }

        /// <summary>
        /// The upcoming races box (ADR-0030) in its three formats, at their sizes on 1080p, with the
        /// made-up championship: at the sign-up with the car to pick (and off-meta only), joined midway
        /// before the start, and over.
        /// </summary>
        private static void RacesSheet(string folder)
        {
            var routes = RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json")).Routes;
            var options = new BoxOptions();
            RacesBoard Board(Action<BoxOptions> set, Action<RacesBoard>? change = null)
            {
                var o = new BoxOptions();
                set(o);
                var board = RacesWatch.Sample(routes, o);
                change?.Invoke(board);
                return board;
            }
            void Midway(RacesBoard b)
            {
                b.View.AtSignUp = false;
                b.ShowPicks = false;
                b.View.Slots[0].State = Core.Races.RaceState.Missed;
            }
            void Over(RacesBoard b)
            {
                b.View.AtSignUp = false;
                b.View.Over = true;
                b.ShowPicks = false;
                foreach (var s in b.View.Slots) s.State = Core.Races.RaceState.Done;
            }
            var looks = new (string name, RacesModel model, Size size, RacesBoard board)[]
            {
                ("B (default): sign-up", RacesModel.List, new Size(303, 562), Board(o => { })),
                ("B: off-meta only", RacesModel.List, new Size(303, 562), Board(o => o.racesOffMeta = true)),
                ("B: midway, race 2", RacesModel.List, new Size(303, 562), Board(o => { }, Midway)),
                ("B: over", RacesModel.List, new Size(303, 562), Board(o => { }, Over)),
                ("A (side by side): sign-up", RacesModel.SideBySide, new Size(864, 400), Board(o => { })),
                ("C (focus on now): sign-up", RacesModel.Focus, new Size(864, 440), Board(o => { })),
                ("A: before the start", RacesModel.SideBySide, new Size(864, 300), Board(o => { }, Midway)),
                ("C: before the start", RacesModel.Focus, new Size(640, 360), Board(o => { }, Midway)),
            };
            using (var sheet = new Bitmap(2240, 1760, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                var x = 10;
                var y = 10;
                for (var i = 0; i < looks.Length; i++)
                {
                    var look = looks[i];
                    if (i == 4)
                    {
                        x = 1330;
                        y = 10;
                    }
                    var area = new Rectangle(x, y, look.size.Width + 20, look.size.Height + 20);
                    using (var backdrop = new System.Drawing.Drawing2D.LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                        g.FillRectangle(backdrop, area);
                    BoxPainter.Options = new BoxOptions { races = look.model.ToString(), racesOffMeta = look.board.OffMeta };
                    using (var box = new Bitmap(look.size.Width, look.size.Height, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Graphics.FromImage(box))
                        {
                            bg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            bg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            BoxPainter.Paint(BoxKind.Races, bg, new Rectangle(Point.Empty, look.size), new Frame { Races = look.board }, BoxStyle.Standard());
                        }
                        g.DrawImage(box, x + 10, y + 10);
                    }
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (var font = new Font("Segoe UI", 11f))
                        g.DrawString(look.name, font, Brushes.White, x + 4f, area.Bottom + 4f);
                    if (i < 4) x += look.size.Width + 20;
                    else y += look.size.Height + 60;
                }
                sheet.Save(Path.Combine(folder, "races-models.png"), ImageFormat.Png);
            }
            BoxPainter.Options = options;
        }

        /// <summary>A picture from the pixels the OCR reads (BGRA, top-down), to draw on.</summary>
        private static Bitmap FromPixels(byte[] bgra, int width, int height)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (var y = 0; y < height; y++)
                    System.Runtime.InteropServices.Marshal.Copy(bgra, y * width * 4, data.Scan0 + y * data.Stride, width * 4);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }

        private static void ShootDialog(Form dialog, string path)
        {
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-4000, -4000);
            dialog.ShowInTaskbar = false;
            dialog.Show();
            Application.DoEvents();
            using (var picture = new Bitmap(dialog.ClientSize.Width, dialog.ClientSize.Height))
            {
                dialog.Controls[0].DrawToBitmap(picture, new Rectangle(Point.Empty, dialog.ClientSize));
                picture.Save(path, ImageFormat.Png);
            }
        }
    }
}
