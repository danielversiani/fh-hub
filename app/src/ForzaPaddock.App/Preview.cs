using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// <c>ForzaPaddock.exe --preview &lt;folder&gt;</c>: draws every box (with a moment of a made-up lap)
    /// and the main window to PNG files, to review the look without the game. Then exits.
    /// </summary>
    internal static class Preview
    {
        /// <summary>
        /// <c>--preview-3d &lt;folder&gt;</c>: records three made-up laps into &lt;folder&gt;\laps, opens the
        /// 3D analysis on them and saves pictures of some graphs. Then exits.
        /// </summary>
        public static void Render3D(string folder)
        {
            Directory.CreateDirectory(folder);
            var store = new LapStore(Path.Combine(folder, "laps"));
            if (Directory.Exists(store.Folder))
                foreach (var f in Directory.GetFiles(store.Folder, "*.json")) File.Delete(f);
            var tracker = new LapTracker();
            tracker.LapFinished += store.Save;
            foreach (var p in SyntheticDrive.Event(3, paceGain: 0.02f)) tracker.Update(p);
            tracker.Update(SyntheticDrive.Menu(1));

            var form = new AnalysisForm(store) { Size = new Size(1400, 860), StartPosition = FormStartPosition.CenterScreen };
            var done = false;
            form.Shown3D += async (s, e) =>
            {
                if (done) return;
                done = true;
                await System.Threading.Tasks.Task.Delay(1200);
                await form.CaptureAsync(Path.Combine(folder, "analysis-pedals.png"));
                foreach (var key in new[] { "2", "7" })
                {
                    await form.PressAsync(key);
                    await System.Threading.Tasks.Task.Delay(600);
                    await form.CaptureAsync(Path.Combine(folder, "analysis-key" + key + ".png"));
                }
                form.Close();
            };
            var timeout = new Timer { Interval = 30000 };
            timeout.Tick += (s, e) => form.Close();
            timeout.Start();
            Application.Run(form);
            GC.KeepAlive(timeout);
        }

        public static void Render(string folder)
        {
            Directory.CreateDirectory(folder);
            var frame = OverlayManager.SampleFrame();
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
                all.Save(Path.Combine(folder, "overlay-1080p.png"), ImageFormat.Png);
            }

            using (var form = new MainForm(startHidden: false, preview: true))
            {
                // Laid out off screen: controls only draw once the window has been shown.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                using (var shot = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(shot, new Rectangle(Point.Empty, form.Size));
                    shot.Save(Path.Combine(folder, "main-window.png"), ImageFormat.Png);
                }
            }
        }
    }
}
