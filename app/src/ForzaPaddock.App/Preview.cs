using System;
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

            var form = new AnalysisForm(store) { Size = new Size(1400, 860), StartPosition = FormStartPosition.CenterScreen };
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
                // A moment 45% into the lap: the two cars apart, the readout and the charts' cursor.
                await form.Core!.ExecuteScriptAsync("(() => { const r = document.querySelector('input[type=range]'); r.value = '450'; r.dispatchEvent(new Event('input')); })()");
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
                // Lap A on the next track in the list, if there is one: the view must turn to it.
                var moved = await form.Core!.ExecuteScriptAsync(
                    "(() => { const s = document.querySelector('#lapA'); const g = s && s.querySelectorAll('optgroup');" +
                    " const other = g && [...g].find((x) => x.label.split(' · ')[0] !== s.selectedOptions[0].parentElement.label.split(' · ')[0]);" +
                    " if (!other) return false; s.value = other.querySelector('option').value; s.dispatchEvent(new Event('change')); return true; })()");
                if (moved == "true")
                {
                    await System.Threading.Tasks.Task.Delay(1500);
                    await form.CaptureAsync(Path.Combine(folder, "analysis-other-track.png"));
                }
                form.Close();
            };
            var timeout = new Timer { Interval = 30000 };
            timeout.Tick += (s, e) => form.Close();
            timeout.Start();
            Application.Run(form);
            GC.KeepAlive(timeout);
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

        /// <summary>
        /// <c>--see-through &lt;file&gt;</c>: checks that this PC can read the game behind the app's
        /// boxes. Shows a small dark box in the bottom left corner for about a second, copies the
        /// screen with it and behind it, and writes to &lt;file&gt; what each copy has there.
        /// </summary>
        public static void SeeThroughCheck(string file)
        {
            var screen = Screen.PrimaryScreen.Bounds;
            var spot = new Rectangle(screen.Left, screen.Bottom - 32, 64, 32);
            var colour = Color.FromArgb(30, 45, 60);
            var report = new StringBuilder();
            using (var window = new OverlayWindow { Bounds = spot })
            using (var shot = new Bitmap(spot.Width, spot.Height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(shot))
            {
                void Copy() => g.CopyFromScreen(spot.Location, Point.Empty, spot.Size, CopyPixelOperation.SourceCopy);
                void Wait(int ms)
                {
                    var until = DateTime.UtcNow.AddMilliseconds(ms);
                    while (DateTime.UtcNow < until)
                    {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(5);
                    }
                }
                void Report(string what)
                {
                    var same = 0;
                    for (var y = 0; y < spot.Height; y++)
                        for (var x = 0; x < spot.Width; x++)
                            if (shot.GetPixel(x, y).ToArgb() == colour.ToArgb()) same++;
                    var middle = shot.GetPixel(spot.Width / 2, spot.Height / 2);
                    report.AppendLine(what + ": " + 100 * same / (spot.Width * spot.Height) + "% box · middle " + middle.R + "," + middle.G + "," + middle.B);
                }

                Copy();
                Report("before the box");
                window.Show();
                window.Bounds = spot;
                window.Render((gg, r) => gg.Clear(colour));
                Wait(250);
                Copy();
                Report("with the box");
                var boxes = new[] { new OwnBox(window.Bounds, window.Handle) };
                for (var i = 0; i < 5; i++)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var done = SeeThrough.Copy(boxes, Copy);
                    clock.Stop();
                    if (done) Report("behind the box (" + clock.ElapsedMilliseconds + " ms)");
                    else report.AppendLine("behind the box: Windows cannot");
                    Wait(80);
                    Copy();
                    Report("with the box again");
                }
            }
            File.WriteAllText(file, report.ToString(), new UTF8Encoding(false));
        }

        private static void SpeedoSheet(string path, Core.Speedo.SpeedoReading reading)
        {
            const int tile = 360;
            const int columns = 4;
            var styles = Core.Speedo.SpeedoStyles.BuiltIn;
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

        /// <summary>
        /// <c>--obs-bench &lt;folder&gt;</c>: the real boxes (every box of the default preset and the
        /// speedometer) on the made-up drive, sent to OBS on a test port, and how many pictures a second
        /// each box gets to a page: first with the boxes only in OBS, then also on the screen (they show
        /// for a few seconds). Nothing of the player's is read or written. Writes obs-bench.txt.
        /// </summary>
        public static void ObsBench(string folder)
        {
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            var settings = new AppSettings();
            var speedo = new Speedo.SpeedoStore(settings, saves: false);
            var deltaBar = new DeltaBarStore(settings, saves: false);
            var hub = new TelemetryHub(new NoReferences(), new LapStore(Path.Combine(folder, "laps")), new NoEngines());
            hub.SetSpeedoThresholds(speedo.ThresholdsFor);
            hub.SetDemo(true);
            var preset = Preset.Default("bench");
            preset.Boxes.Add(Preset.Placement(BoxKind.Speedometer));
            const int seconds = 6;
            using (var server = new Obs.ObsServer(8939, network: false))
            {
                server.Start();
                report.AppendLine("server: " + server.Running);
                foreach (var onScreen in new[] { false, true })
                {
                    using (var overlay = new OverlayManager(hub, new GameWindow(), null, null, speedo, deltaBar) { OnlyWithGameInFront = false, OnScreen = onScreen, Obs = server })
                    {
                        overlay.Preset = preset;
                        overlay.Loaded = true;
                        var ids = string.Join(",", preset.Boxes.Select(b => OverlayManager.ObsId(b.KindValue!.Value)));
                        var counts = new System.Collections.Generic.Dictionary<string, int>();
                        var reader = new System.Threading.Thread(() => counts = CountFramesById(8939, "/events?ids=" + ids, seconds * 1000));
                        reader.Start();
                        using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), Size = new Size(10, 10) })
                        {
                            var stop = new Timer { Interval = seconds * 1000 + 300 };
                            stop.Tick += (s, e) =>
                            {
                                stop.Stop();
                                host.Close();
                            };
                            stop.Start();
                            Application.Run(host);
                            stop.Dispose();
                        }
                        reader.Join(4000);
                        report.AppendLine(onScreen ? "boxes on the screen and in OBS:" : "boxes only in OBS:");
                        foreach (var id in ids.Split(','))
                            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0}: {1:0.0} pictures a second", id, (counts.TryGetValue(id, out var n) ? n : 0) / (double)seconds));
                    }
                }
            }
            hub.SetDemo(false);
            File.WriteAllText(Path.Combine(folder, "obs-bench.txt"), report.ToString(), new UTF8Encoding(false));
        }

        private sealed class NoReferences : IReferenceStore
        {
            public System.Collections.Generic.IEnumerable<LapReference> Load() => new LapReference[0];

            public void Save(LapReference reference, LapReference? replaced)
            {
            }
        }

        private sealed class NoEngines : Core.Speedo.IEngineStore
        {
            public System.Collections.Generic.IEnumerable<Core.Speedo.EngineCurve> Load() => new Core.Speedo.EngineCurve[0];

            public void Save(System.Collections.Generic.IEnumerable<Core.Speedo.EngineCurve> curves)
            {
            }
        }

        /// <summary>"frame" events per box that a page gets in the given time.</summary>
        private static System.Collections.Generic.Dictionary<string, int> CountFramesById(int port, string path, int milliseconds)
        {
            var counts = new System.Collections.Generic.Dictionary<string, int>();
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
                        var frame = false;
                        while (clock.ElapsedMilliseconds < milliseconds && (line = reader.ReadLine()) != null)
                        {
                            if (line == "event: frame") frame = true;
                            else if (frame && line.StartsWith("data: ", StringComparison.Ordinal))
                            {
                                var id = line.Substring(6, Math.Max(0, line.IndexOf(' ', 6) - 6));
                                counts[id] = (counts.TryGetValue(id, out var n) ? n : 0) + 1;
                                frame = false;
                            }
                        }
                    }
                    catch (IOException)
                    {
                        // Timed out waiting: done.
                    }
                }
            }
            return counts;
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

        /// <summary>
        /// <c>--obs-demo &lt;seconds&gt;</c>: serves a moving delta bar on port 8939 (/layout, /box/delta),
        /// to check the OBS page in a browser without the game. Then exits.
        /// </summary>
        public static void ObsDemo(int seconds)
        {
            using (var server = new Obs.ObsServer(8939, network: false))
            {
                server.Start();
                if (!server.Running) return;
                var design = new DeltaBarDesign();
                server.SetLayout(new[] { DemoPlace(design) });
                using (var picture = new Bitmap(768, (int)(768 * design.Aspect), PixelFormat.Format32bppArgb))
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    while (clock.Elapsed.TotalSeconds < seconds)
                    {
                        var time = clock.Elapsed.TotalSeconds;
                        using (var g = Graphics.FromImage(picture))
                        {
                            g.Clear(Color.Transparent);
                            DeltaBarPainter.Paint(g, new RectangleF(0, 0, picture.Width, picture.Height), design, DeltaBarDemo.At(time, design.Top), time);
                        }
                        server.Publish("delta", picture);
                        System.Threading.Thread.Sleep(16);
                    }
                }
            }
        }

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
            DeltaSheet(Path.Combine(folder, "deltabar-looks.png"));
            ModelsSheets(folder, frame);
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
                // Laid out off screen: controls only draw once the window has been shown.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                // One picture per page: main-home.png, main-overlays.png and so on.
                form.RenderPages(folder);
                var laps = form.Laps.List();
                using (var clean = Ui.LapCleanup.Make(laps, out _)) ShootDialog(clean, Path.Combine(folder, "laps-clean.png"));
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
