using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// <c>--perf-bench &lt;folder&gt;</c>: what each box of the player's preset costs per picture at the
    /// screen's size, on the made-up drive: drawing it, putting it on a window (placed off every screen,
    /// so nothing shows) and making its OBS picture. Reads the settings, the preset and the speedometer
    /// designs; writes nothing of the player's. Writes perf-bench.txt. For developers.
    /// </summary>
    internal static class PerfBench
    {
        private const int Pictures = 240;
        // Pictures drawn before measuring (the first ones pay for compiling the code), from other moments of the drive.
        private const int WarmUp = 60;

        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            Application.EnableVisualStyles();
            var settings = AppSettings.Load();
            var presetFile = Path.Combine(Paths.Presets, settings.PresetName + ".json");
            var text = Paths.ReadText(presetFile);
            var preset = (text == null ? null : Json.Read<Preset>(text)) ?? Preset.Default("bench");
            var speedo = new SpeedoStore(settings, saves: true);
            var deltaBar = new DeltaBarStore(settings, saves: false);
            var style = settings.Boxes ?? BoxStyle.Standard();
            style.Clean();
            BoxPainter.Options = settings.BoxOptions ?? new BoxOptions();
            BoxPainter.Radar = settings.Radar ?? new GhostRadarDesign();
            BoxPainter.DeltaLook = deltaBar.Design;
            var screen = Screen.PrimaryScreen.Bounds;
            var frames = Frames();
            var report = new StringBuilder();
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "screen {0}x{1}, preset {2}, {3} pictures per box", screen.Width, screen.Height, preset.Name, Pictures));
            report.AppendLine("box            size        draw ms  window ms  obs copy ms  png ms  png KB  a second  screen ms/s  obs live ms/s  sent/skipped");
            double screenTotal = 0, obsTotal = 0;
            var off = SystemInformation.VirtualScreen.Right + 200;
            foreach (var b in preset.Boxes.Where(b => b.KindValue.HasValue))
            {
                var kind = b.KindValue!.Value;
                // The races box draws a made-up championship (it shows only in the menus).
                if (kind == BoxKind.Races)
                {
                    var sample = Screens.RacesWatch.Sample(null, BoxPainter.Options);
                    foreach (var f in frames) f.Races = sample;
                }
                var width = Math.Max(60, (int)Math.Round(b.Width * screen.Width));
                var height = Math.Max(30, (int)Math.Round(b.Height * screen.Height));
                if (kind == BoxKind.Speedometer) height = Math.Max(30, (int)Math.Round(width * speedo.Current.Aspect));
                if (kind == BoxKind.Delta)
                {
                    width = Math.Max(width, (int)Math.Round(screen.Width * OverlayManager.DeltaMinWidth));
                    height = Math.Max(30, (int)Math.Round(width * deltaBar.Design.Aspect));
                }
                using (var window = new OverlayWindow { Bounds = new Rectangle(off, 0, width, height) })
                {
                    window.Show();
                    var animator = new SpeedoAnimator();
                    double draw = 0, total = 0, copy = 0, png = 0, bytes = 0;
                    var clock = new Stopwatch();
                    var inner = new Stopwatch();
                    for (var w = 0; w < WarmUp; w++)
                    {
                        var f = frames[w % frames.Count];
                        window.Render((g, r) =>
                        {
                            if (kind == BoxKind.Speedometer) SpeedoPainter.Paint(g, r, speedo.Current, animator.Step(f.Speedo, speedo.Current.smoothing), 0.0, speedo.Units);
                            else if (kind == BoxKind.Delta) DeltaBarPainter.Paint(g, r, deltaBar.Design, DeltaBarReading.From(f.Delta, deltaBar.Design.Top), 0.0);
                            else BoxPainter.Paint(kind, g, r, f, style);
                        });
                    }
                    var sent = window.Sent;
                    var skipped = window.Skipped;
                    for (var i = 0; i < Pictures; i++)
                    {
                        var f = frames[(WarmUp + i) % frames.Count];
                        var time = i / 60.0;
                        inner.Reset();
                        clock.Restart();
                        window.Render((g, r) =>
                        {
                            inner.Start();
                            if (kind == BoxKind.Speedometer) SpeedoPainter.Paint(g, r, speedo.Current, animator.Step(f.Speedo, speedo.Current.smoothing), time, speedo.Units);
                            else if (kind == BoxKind.Delta) DeltaBarPainter.Paint(g, r, deltaBar.Design, DeltaBarReading.From(f.Delta, deltaBar.Design.Top), time);
                            else BoxPainter.Paint(kind, g, r, f, style);
                            inner.Stop();
                        });
                        clock.Stop();
                        draw += inner.Elapsed.TotalMilliseconds;
                        total += clock.Elapsed.TotalMilliseconds;
                        var picture = window.Picture;
                        if (picture == null) continue;
                        clock.Restart();
                        var rect = new Rectangle(0, 0, picture.Width, picture.Height);
                        var data = picture.LockBits(rect, ImageLockMode.ReadOnly, picture.PixelFormat);
                        var pixels = new byte[data.Stride * data.Height];
                        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                        var stride = data.Stride;
                        picture.UnlockBits(data);
                        clock.Stop();
                        copy += clock.Elapsed.TotalMilliseconds;
                        clock.Restart();
                        var encoded = Obs.FastPng.Encode(pixels, picture.Width, picture.Height, stride, picture.PixelFormat == PixelFormat.Format32bppPArgb);
                        clock.Stop();
                        png += clock.Elapsed.TotalMilliseconds;
                        bytes += encoded.Length;
                    }
                    window.Hide();
                    // Pictures a second while driving: the speedometer and the bar at the packets' rate, the others at their ticks.
                    var rate = kind == BoxKind.Speedometer || kind == BoxKind.Delta ? 60.0 : 32.0 / OverlayManager.EveryTicks(kind);
                    var screenCost = total / Pictures * rate;
                    var obsCost = (copy + png) / Pictures * rate;
                    if (kind != BoxKind.Tunes && kind != BoxKind.CarNotes && kind != BoxKind.Races)
                    {
                        screenTotal += screenCost;
                        obsTotal += obsCost;
                    }
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-14} {1,-11} {2,7:0.00}  {3,9:0.00}  {4,11:0.00}  {5,6:0.00}  {6,6:0}  {7,8:0}  {8,11:0}  {9,13:0}  {10}/{11}",
                                                    kind, width + "x" + height, draw / Pictures, (total - draw) / Pictures, copy / Pictures, png / Pictures, bytes / Pictures / 1024,
                                                    rate, screenCost, obsCost, window.Sent - sent, window.Skipped - skipped));
                }
            }
            report.AppendLine(string.Format(CultureInfo.InvariantCulture, "driving (all but the menu boxes): {0:0} ms a second on the screen, {1:0} ms a second more for OBS recording", screenTotal, obsTotal));
            // The delta bar's parts: what each option costs to draw.
            report.AppendLine();
            report.AppendLine("delta bar variants (draw ms)");
            var variants = new (string name, Action<DeltaBarDesign> set)[]
            {
                ("as set", d => { }),
                ("no glow", d => d.glow = 0f),
                ("no scale numbers", d => d.scaleNumbers = false),
                ("no names, no estimate", d => { d.showNames = false; d.showEstimate = false; }),
                ("no tint", d => d.tintScale = false),
            };
            foreach (var v in variants)
            {
                var design = deltaBar.Design.Copy();
                v.set(design);
                var w = Math.Max((int)Math.Round(screen.Width * OverlayManager.DeltaMinWidth), 60);
                var h = (int)Math.Round(w * design.Aspect);
                using (var picture = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < Pictures; i++)
                        using (var g = Graphics.FromImage(picture))
                        {
                            g.Clear(Color.Transparent);
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            DeltaBarPainter.Paint(g, new RectangleF(0, 0, w, h), design, DeltaBarReading.From(frames[(WarmUp + Pictures + i) % frames.Count].Delta, design.Top), i / 60.0);
                        }
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-24} {1:0.00}", v.name, clock.Elapsed.TotalMilliseconds / Pictures));
                }
            }
            // The kept still layer must not change the picture: every model, kept and drawn whole, pixel by pixel.
            report.AppendLine();
            report.AppendLine("delta bar models, kept still layer against whole picture (draw ms whole / kept, pixels that differ by more than 2, most)");
            foreach (DeltaModel model in Enum.GetValues(typeof(DeltaModel)))
            {
                var design = deltaBar.Design.Copy();
                design.model = model.ToString();
                design.Clean();
                var w = (int)Math.Round(screen.Width * OverlayManager.DeltaMinWidth * design.CanvasWidth / 760f);
                var h = (int)Math.Round(w * design.Aspect);
                double whole = 0, kept = 0;
                long differ = 0;
                var most = 0;
                using (var a = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                using (var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    for (var i = 0; i < 120; i++)
                    {
                        var reading = DeltaBarReading.From(frames[(WarmUp + i * 3) % frames.Count].Delta, design.Top);
                        var clock = Stopwatch.StartNew();
                        DeltaBarPainter.KeepStill = false;
                        Draw(a, design, reading, i / 60.0);
                        whole += clock.Elapsed.TotalMilliseconds;
                        clock.Restart();
                        DeltaBarPainter.KeepStill = true;
                        Draw(b, design, reading, i / 60.0);
                        kept += clock.Elapsed.TotalMilliseconds;
                        if (i % 10 != 0) continue;
                        var (n, m) = Compare(a, b);
                        differ += n;
                        most = Math.Max(most, m);
                    }
                }
                report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-10} {1}x{2}  {3:0.00} / {4:0.00}  {5} px, {6}", model, w, h, whole / 120, kept / 120, differ, most));
            }
            // The same for the radar box.
            var radar = preset.Boxes.FirstOrDefault(x => x.KindValue == BoxKind.Radar) ?? Preset.Placement(BoxKind.Radar);
            var rw = Math.Max(60, (int)Math.Round(radar.Width * screen.Width));
            var rh = Math.Max(30, (int)Math.Round(radar.Height * screen.Height));
            using (var a = new Bitmap(rw, rh, PixelFormat.Format32bppPArgb))
            using (var b = new Bitmap(rw, rh, PixelFormat.Format32bppPArgb))
            {
                double whole = 0, kept = 0;
                long differ = 0;
                var most = 0;
                for (var i = 0; i < 120; i++)
                {
                    var f = frames[(WarmUp + i * 3) % frames.Count];
                    var clock = Stopwatch.StartNew();
                    BoxPainter.KeepStill = false;
                    DrawBox(a, BoxKind.Radar, f, style);
                    whole += clock.Elapsed.TotalMilliseconds;
                    clock.Restart();
                    BoxPainter.KeepStill = true;
                    DrawBox(b, BoxKind.Radar, f, style);
                    kept += clock.Elapsed.TotalMilliseconds;
                    if (i % 10 != 0) continue;
                    var (n, m) = Compare(a, b);
                    differ += n;
                    most = Math.Max(most, m);
                }
                report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-10} {1}x{2}  {3:0.00} / {4:0.00}  {5} px, {6}", "radar box", rw, rh, whole / 120, kept / 120, differ, most));
            }
            File.WriteAllText(Path.Combine(folder, "perf-bench.txt"), report.ToString(), new UTF8Encoding(false));
        }

        private static void DrawBox(Bitmap picture, BoxKind kind, Frame f, BoxStyle style)
        {
            using (var g = Graphics.FromImage(picture))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                BoxPainter.Paint(kind, g, new Rectangle(0, 0, picture.Width, picture.Height), f, style);
            }
        }

        private static void Draw(Bitmap picture, DeltaBarDesign design, DeltaBarReading reading, double time)
        {
            using (var g = Graphics.FromImage(picture))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                DeltaBarPainter.Paint(g, new RectangleF(0, 0, picture.Width, picture.Height), design, reading, time);
            }
        }

        /// <summary>Pixels whose colour or alpha differ by more than 2 between two pictures, and the largest difference.</summary>
        private static (long count, int most) Compare(Bitmap a, Bitmap b)
        {
            var rect = new Rectangle(0, 0, a.Width, a.Height);
            var da = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var db = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                var pa = new byte[da.Stride * da.Height];
                var pb = new byte[db.Stride * db.Height];
                System.Runtime.InteropServices.Marshal.Copy(da.Scan0, pa, 0, pa.Length);
                System.Runtime.InteropServices.Marshal.Copy(db.Scan0, pb, 0, pb.Length);
                long count = 0;
                var most = 0;
                for (var i = 0; i < pa.Length; i += 4)
                {
                    var d = 0;
                    for (var c = 0; c < 4; c++) d = Math.Max(d, Math.Abs(pa[i + c] - pb[i + c]));
                    if (d > 2) count++;
                    most = Math.Max(most, d);
                }
                return (count, most);
            }
            finally
            {
                a.UnlockBits(da);
                b.UnlockBits(db);
            }
        }

        /// <summary>Moments of a made-up event, one every 16 ms, while the car drives its first laps.</summary>
        private static List<Frame> Frames()
        {
            var session = new TelemetrySession();
            var list = new List<Frame>();
            long now = 0;
            foreach (var p in SyntheticDrive.Event(2, paceGain: 0.02f))
            {
                now += 16;
                session.Update(p, now);
                if (p.LapNumber >= 1 && list.Count < WarmUp + Pictures * 2) list.Add(session.Snapshot(now));
            }
            return list.Count > 0 ? list : new List<Frame> { session.Snapshot(now) };
        }
    }
}
