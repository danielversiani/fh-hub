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
    /// <c>--perf-bench &lt;folder&gt; [preset.json | hud]</c>: what each box of the player's preset (or of a
    /// preset file, or of the HUD preset with "hud") costs per picture at the screen's size, on the made-up
    /// drive: drawing it, putting it on a window (placed off every screen, so nothing shows) and making its
    /// OBS picture; then each HUD box and each of the car's dynamics boxes in each of its looks. Reads the
    /// settings, the preset and the speedometer designs; writes nothing of the player's. Writes
    /// perf-bench.txt. For developers.
    /// </summary>
    internal static class PerfBench
    {
        private const int Pictures = 240;
        // Pictures drawn before measuring (the first ones pay for compiling the code), from other moments of the drive.
        private const int WarmUp = 60;

        /// <param name="presetFrom">A preset file to measure instead of the player's, or "hud" for <see cref="Preset.Hud"/>.</param>
        public static void Run(string folder, string? presetFrom = null)
        {
            Directory.CreateDirectory(folder);
            Application.EnableVisualStyles();
            var settings = AppSettings.Load();
            Preset? preset;
            if (string.Equals(presetFrom, "hud", StringComparison.OrdinalIgnoreCase)) preset = Preset.Hud("HUD");
            // The boxes on screen (2026-12-14, presets as a snapshot): moves and boxes turned on or off without "Atualizar
            // preset" are only in settings.json, never in the preset's file (the review of the same day).
            else if (presetFrom == null && settings.LiveBoxes != null && settings.LivePreset == settings.PresetName)
                preset = new Preset { Name = settings.PresetName, Boxes = settings.LiveBoxes };
            else
            {
                var text = Paths.ReadText(presetFrom ?? PresetStore.FileOf(settings.PresetName));
                preset = text == null ? null : Json.Read<Preset>(text);
            }
            preset ??= Preset.Default("bench");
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
                // Each speedometer with its own design (2026-12-13) and its own shelf for the Painel's still parts, as over the game.
                var isSpeedo = Core.Speedo.SpeedoSlots.Is(kind);
                var design = isSpeedo ? speedo.DesignOf(Core.Speedo.SpeedoSlots.SlotOf(kind)) : speedo.Current;
                var layers = isSpeedo ? new Core.Speedo.KeptLayers<Bitmap>(2) : null;
                if (isSpeedo) height = OverlayManager.SpeedoSize(b, screen.Size, design.Aspect).Height;
                if (kind == BoxKind.Delta)
                {
                    width = Math.Max(width, DeltaBarPainter.MinWidth(deltaBar.Design));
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
                            if (isSpeedo) SpeedoPainter.Paint(g, r, design, animator.Step(f.Speedo, design.smoothing), 0.0, speedo.Units, layers: layers);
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
                            if (isSpeedo) SpeedoPainter.Paint(g, r, design, animator.Step(f.Speedo, design.smoothing), time, speedo.Units, layers: layers);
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
                    layers?.Clear();
                    // Pictures a second while driving: the speedometer and the bar at the packets' rate, the others at their ticks.
                    var rate = isSpeedo || kind == BoxKind.Delta ? 60.0 : 32.0 / OverlayManager.EveryTicks(kind);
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
            // The boxes that stand in for the game's HUD (2026-12-10), in each look or model, at their size in the HUD preset.
            report.AppendLine();
            report.AppendLine("HUD and dynamics boxes, each look (draw ms at the HUD preset's size or the default one; a second at their rate)");
            var hud = Preset.Hud("HUD");
            var looks = new (BoxKind kind, string name, Action<BoxOptions> set)[]
            {
                (BoxKind.Laps, "Paddock", o => o.lapsLook = nameof(HudLook.Paddock)),
                (BoxKind.Laps, "Legacy", o => o.lapsLook = nameof(HudLook.Legacy)),
                (BoxKind.Times, "Paddock", o => o.timesLook = nameof(HudLook.Paddock)),
                (BoxKind.Times, "Legacy", o => o.timesLook = nameof(HudLook.Legacy)),
                (BoxKind.Position, "Paddock", o => o.positionLook = nameof(HudLook.Paddock)),
                (BoxKind.Position, "Legacy", o => o.positionLook = nameof(HudLook.Legacy)),
                (BoxKind.Compass, "Tape", o => o.compassModel = nameof(CompassModel.Tape)),
                (BoxKind.Compass, "Ring", o => o.compassModel = nameof(CompassModel.Ring)),
            };
            var chosen = BoxPainter.Options;
            // The car's dynamics (2026-12-11), at their default places.
            var dynamics = new (BoxKind kind, string name, Action<BoxOptions> set)[]
            {
                (BoxKind.Drift, "Ruler", o => o.driftLook = nameof(DriftLook.Ruler)),
                (BoxKind.Drift, "Minimal", o => o.driftLook = nameof(DriftLook.Minimal)),
                (BoxKind.GForce, "Classic", o => o.gforceLook = nameof(GForceLook.Classic)),
                (BoxKind.GForce, "Minimal", o => o.gforceLook = nameof(GForceLook.Minimal)),
                (BoxKind.Suspension, "Bars", o => o.suspensionLook = nameof(SuspensionLook.Bars)),
                (BoxKind.Suspension, "Trace", o => o.suspensionLook = nameof(SuspensionLook.Trace)),
            };
            foreach (var (kind, name, set) in looks.Concat(dynamics))
            {
                var options = Json.Read<BoxOptions>(Json.Write(chosen)) ?? new BoxOptions();
                set(options);
                BoxPainter.Options = options;
                var b = hud.Find(kind) ?? Preset.Placement(kind);
                var width = Math.Max(60, (int)Math.Round(b.Width * screen.Width));
                var height = Math.Max(30, (int)Math.Round(b.Height * screen.Height));
                using (var picture = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                {
                    for (var i = 0; i < WarmUp; i++) DrawBox(picture, kind, frames[i % frames.Count], style);
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < Pictures; i++) DrawBox(picture, kind, frames[(WarmUp + i) % frames.Count], style);
                    var ms = clock.Elapsed.TotalMilliseconds / Pictures;
                    var rate = 32.0 / OverlayManager.EveryTicks(kind);
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-10} {1,-8} {2,-9} {3,6:0.00} ms  {4,3:0}/s  {5,5:0.0} ms/s",
                                                    kind, name, width + "x" + height, ms, rate, ms * rate));
                }
            }
            // The controller boxes (2026-12-12), each look at their default places: the frames get the demo's
            // fingers (the recorded ones have no controller) and the ghost's demo, and get their own back after.
            report.AppendLine("controller boxes, each look (the demo's inputs on the recorded frames)");
            var pads = frames.Select(f => (f.Pad, f.GhostPad)).ToList();
            var controls = new (BoxKind kind, string name, Core.Pad.PadFamily family, Action<BoxOptions> set)[]
            {
                (BoxKind.Pad, "DualSensePhoto", Core.Pad.PadFamily.DualSense, o => o.padLook = nameof(Core.Pad.PadLook.DualSensePhoto)),
                (BoxKind.Pad, "DualSense", Core.Pad.PadFamily.DualSense, o => o.padLook = nameof(Core.Pad.PadLook.DualSense)),
                // The photo Xbox (2026-12-15), black (Auto's pick for an Xbox) and white.
                (BoxKind.Pad, "XboxPhotoBlack", Core.Pad.PadFamily.Xbox, o => o.padLook = nameof(Core.Pad.PadLook.XboxPhotoBlack)),
                (BoxKind.Pad, "XboxPhotoWhite", Core.Pad.PadFamily.Xbox, o => o.padLook = nameof(Core.Pad.PadLook.XboxPhotoWhite)),
                (BoxKind.Pad, "Xbox", Core.Pad.PadFamily.Xbox, o => o.padLook = nameof(Core.Pad.PadLook.Xbox)),
                (BoxKind.Pad, "Minimal", Core.Pad.PadFamily.Xbox, o => o.padLook = nameof(Core.Pad.PadLook.Minimal)),
                (BoxKind.GhostPad, "DualSensePhoto", Core.Pad.PadFamily.DualSense, o => o.ghostPadLook = nameof(Core.Pad.PadLook.DualSensePhoto)),
                (BoxKind.GhostPad, "DualSense", Core.Pad.PadFamily.DualSense, o => o.ghostPadLook = nameof(Core.Pad.PadLook.DualSense)),
                (BoxKind.GhostPad, "XboxPhotoBlack", Core.Pad.PadFamily.Xbox, o => o.ghostPadLook = nameof(Core.Pad.PadLook.XboxPhotoBlack)),
                (BoxKind.GhostPad, "XboxPhotoWhite", Core.Pad.PadFamily.Xbox, o => o.ghostPadLook = nameof(Core.Pad.PadLook.XboxPhotoWhite)),
                (BoxKind.GhostPad, "Xbox", Core.Pad.PadFamily.Xbox, o => o.ghostPadLook = nameof(Core.Pad.PadLook.Xbox)),
                (BoxKind.GhostPad, "Minimal", Core.Pad.PadFamily.Xbox, o => o.ghostPadLook = nameof(Core.Pad.PadLook.Minimal)),
            };
            foreach (var (kind, name, family, set) in controls)
            {
                for (var i = 0; i < frames.Count; i++)
                {
                    frames[i].Pad = Core.Pad.PadDemo.At(i / 60.0, family);
                    frames[i].GhostPad = Core.Pad.PadDemo.Ghost(i / 60.0);
                }
                var options = Json.Read<BoxOptions>(Json.Write(chosen)) ?? new BoxOptions();
                options.padSource = nameof(Core.Pad.PadSourceChoice.Controller);
                set(options);
                BoxPainter.Options = options;
                var b = Preset.Placement(kind);
                var width = Math.Max(60, (int)Math.Round(b.Width * screen.Width));
                var height = Math.Max(30, (int)Math.Round(b.Height * screen.Height));
                using (var picture = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                {
                    for (var i = 0; i < WarmUp; i++) DrawBox(picture, kind, frames[i % frames.Count], style);
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < Pictures; i++) DrawBox(picture, kind, frames[(WarmUp + i) % frames.Count], style);
                    var ms = clock.Elapsed.TotalMilliseconds / Pictures;
                    var rate = 32.0 / OverlayManager.EveryTicks(kind);
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-10} {1,-14} {2,-9} {3,6:0.00} ms  {4,3:0}/s  {5,5:0.0} ms/s",
                                                    kind, name, width + "x" + height, ms, rate, ms * rate));
                }
            }
            for (var i = 0; i < frames.Count; i++) (frames[i].Pad, frames[i].GhostPad) = pads[i];
            BoxPainter.Options = chosen;
            // Every built-in speedometer, at a fifth of the screen's width (the Painel at half, as at the bottom of the screen).
            report.AppendLine();
            report.AppendLine("speedometer styles (draw ms, 60 a second while driving)");
            foreach (var design in Core.Speedo.SpeedoStyles.BuiltIn)
            {
                var width = design.Layout == Core.Speedo.SpeedoLayout.Panel ? screen.Width / 2 : screen.Width / 5;
                var height = Math.Max(30, (int)Math.Round(width * design.Aspect));
                var animator = new SpeedoAnimator();
                using (var picture = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (var g = Graphics.FromImage(picture))
                {
                    var r = new RectangleF(0f, 0f, width, height);
                    for (var i = 0; i < WarmUp; i++)
                    {
                        g.Clear(Color.Transparent);
                        SpeedoPainter.Paint(g, r, design, animator.Step(frames[i % frames.Count].Speedo, design.smoothing), i / 60.0, speedo.Units);
                    }
                    var clock = Stopwatch.StartNew();
                    for (var i = 0; i < Pictures; i++)
                    {
                        g.Clear(Color.Transparent);
                        SpeedoPainter.Paint(g, r, design, animator.Step(frames[(WarmUp + i) % frames.Count].Speedo, design.smoothing), i / 60.0, speedo.Units);
                    }
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0,-22} {1,-11} {2,7:0.00}", design.name, width + "x" + height, clock.Elapsed.TotalMilliseconds / Pictures));
                }
            }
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
                // 30% of the screen's width: the bar's old minimum, kept so the numbers compare with older runs.
                var w = Math.Max((int)Math.Round(screen.Width * 0.3), 60);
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
                var w = (int)Math.Round(screen.Width * 0.3 * design.CanvasWidth / 760f);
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
            // And for the G-force radar's plate (2026-12-11), in the player's look.
            var gforce = preset.Boxes.FirstOrDefault(x => x.KindValue == BoxKind.GForce) ?? Preset.Placement(BoxKind.GForce);
            var gw = Math.Max(60, (int)Math.Round(gforce.Width * screen.Width));
            var gh = Math.Max(30, (int)Math.Round(gforce.Height * screen.Height));
            using (var a = new Bitmap(gw, gh, PixelFormat.Format32bppPArgb))
            using (var b = new Bitmap(gw, gh, PixelFormat.Format32bppPArgb))
            {
                double whole = 0, kept = 0;
                long differ = 0;
                var most = 0;
                for (var i = 0; i < 120; i++)
                {
                    var f = frames[(WarmUp + i * 3) % frames.Count];
                    var clock = Stopwatch.StartNew();
                    BoxPainter.KeepStill = false;
                    DrawBox(a, BoxKind.GForce, f, style);
                    whole += clock.Elapsed.TotalMilliseconds;
                    clock.Restart();
                    BoxPainter.KeepStill = true;
                    DrawBox(b, BoxKind.GForce, f, style);
                    kept += clock.Elapsed.TotalMilliseconds;
                    if (i % 10 != 0) continue;
                    var (n, m) = Compare(a, b);
                    differ += n;
                    most = Math.Max(most, m);
                }
                report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-10} {1}x{2}  {3:0.00} / {4:0.00}  {5} px, {6}", "g-force", gw, gh, whole / 120, kept / 120, differ, most));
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
            // The championship's laps, as the app gives them (the laps box reads "2/3" and the distance left).
            var session = new TelemetrySession { HudRace = OverlayManager.SampleRace };
            var list = new List<Frame>();
            long now = 0;
            foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f))
            {
                now += 16;
                session.Update(p, now);
                if (p.LapNumber >= 1 && list.Count < WarmUp + Pictures * 2) list.Add(session.Snapshot(now));
            }
            return list.Count > 0 ? list : new List<Frame> { session.Snapshot(now) };
        }
    }
}
