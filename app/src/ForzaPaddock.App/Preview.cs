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
