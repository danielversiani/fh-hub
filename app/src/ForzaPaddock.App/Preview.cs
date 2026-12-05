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
                // Every line, with where it is: to write the rules of a new screen from a print.
                if (Environment.GetEnvironmentVariable("FP_OCR_LINES") == "1")
                    foreach (var line in lines)
                        report.AppendLine("    | " + line.Text + " @" + (int)line.Box.X + "," + (int)line.Box.Y + " " + (int)line.Box.Width + "x" + (int)line.Box.Height);
                // A championship screen (ADR-0030): what was read, and the races box drawn over the print.
                var race = Core.Races.RaceReader.Read(lines, width, height, names);
                if (race != null && race.Kind == Core.Races.RaceScreenKind.SignUp && race.Header.HasValue)
                    race.Class = Core.Races.ClassBadge.Find(pixels, width, height, width * 4, race.Header.Value);
                report.AppendLine("  races: " + (race == null ? "-" : race.Kind + " " + race.Number + "/" + race.Total + " · class " + (race.Class ?? "-") + (race.Pi.HasValue ? " " + race.Pi : "") + " · "
                    + string.Join(" | ", race.Rows.Select(r => (r.Route?.name ?? "?") + " " + (r.Km?.ToString("0.0", CultureInfo.InvariantCulture) ?? "-") + " km" + (r.Laps.HasValue ? " " + r.Laps + " laps" : "")))));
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
                        g.DrawString(styles[i].name + " · " + styles[i].layout, font, Brushes.White, area.Left + 8f, area.Bottom + 4f);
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
                Rpm = rpm, TrailRpm = trail, MaxRpm = 8290f, IdleRpm = 900f, Speed = kmh / 3.6f, Gear = gear, Throttle = throttle, Abs = abs,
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
                    var reader = new System.Threading.Thread(() => data = FirstFrame(8939, "/events?ids=delta"));
                    reader.Start();
                    System.Threading.Thread.Sleep(300);
                    report.AppendLine("watched: " + server.Watched("delta"));
                    server.Publish("delta", picture);
                    reader.Join(5000);
                    if (data != null && data.StartsWith("delta ", StringComparison.Ordinal))
                    {
                        var png = Convert.FromBase64String(data.Substring(6));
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
                {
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
            DeltaSheet(Path.Combine(folder, "deltabar-looks.png"));
            ModelsSheets(folder, frame);
            RacesSheet(folder);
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
                if (File.Exists(news)) form.RenderNewsOpen(folder);
                var laps = form.Laps.List();
                using (var clean = Ui.LapCleanup.Make(laps, form.GhostFiles(), out _)) ShootDialog(clean, Path.Combine(folder, "laps-clean.png"));
#if COLLABORATOR
                if (laps.Count > 0)
                    using (var send = Collab.CollabUi.SendForm(form, laps[0], out _, out _)) ShootDialog(send, Path.Combine(folder, "collab-send.png"));
#endif
                // The narrowest window, and one as wide as the screen: a row must still be easy to follow.
                form.ClientSize = new Size(Ui.Theme.S(760), Ui.Theme.S(760));
                Application.DoEvents();
                form.RenderPages(folder, "narrow-");
                form.Size = new Size(Math.Min(SystemInformation.MaxWindowTrackSize.Width, Ui.Theme.S(2560)), Ui.Theme.S(1200));
                Application.DoEvents();
                form.RenderPages(folder, "wide-");
            }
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
