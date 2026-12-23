using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using ForzaPaddock.App.Ui;
using ForzaPaddock.Core.Look;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The window's choices pressed by code, off the screen and without the focus (2026-12-19, <c>--preview-window &lt;folder&gt;
    /// clicks=pills|memory|&lt;a ground&gt;|&lt;an accent&gt;</c>, a part at a time to stay short): the boxes' style on the Home, the grounds, the numbers' style and the accents in Appearance, every choice of
    /// pills on three pages, by the mouse and by the keys. A window recoloured in place must be the same, pixel by pixel, as one
    /// built again; pages gone must leave the memory; a control the keyboard reaches must have a name. Nothing is written but
    /// clicks-&lt;part&gt;.txt: the preview never saves the settings.
    /// </summary>
    internal static class WindowClicks
    {
        private static readonly string[] Pages = { "home", "layout", "appearance", "connection", "speedo", "feel", "records" };

        public static void Run(MainForm form, string folder, string part)
        {
            var report = new StringBuilder();
            void Say(bool ok, string text)
            {
                report.AppendLine((ok ? "ok    " : "WRONG ") + text);
                File.WriteAllText(Path.Combine(folder, "clicks-" + part + ".txt"), report.ToString());
            }
            var watch = new Stopwatch();

            void Call(Control c, string name, EventArgs e) =>
                c.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(c, new object[] { e });
            Rectangle Place(Control c, string name, int i) => (Rectangle)c.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(c, new object[] { i });
            void Click(Control c, Rectangle r)
            {
                var at = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
                Call(c, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, at.X, at.Y, 0));
                watch.Restart();
                Call(c, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0));
                watch.Stop();
            }

            // Every choice of pills: each option by the mouse, then back to the first with the left arrow.
            foreach (var key in part == "pills" ? new[] { "home", "appearance", "speedo" } : new string[0])
            {
                form.Go(key);
                foreach (var choice in All(form.PageOf(key)).OfType<Segmented>().Where(s => s.Visible && s.Enabled).ToList())
                {
                    var options = (List<(string value, string label)>)typeof(Segmented).GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(choice);
                    var was = choice.Value;
                    for (var i = 0; i < options.Count; i++)
                    {
                        Click(choice, Place(choice, "RectOf", i));
                        Say(choice.Value == options[i].value, key + ": a click on \"" + options[i].label + "\" (" + watch.ElapsedMilliseconds + " ms)");
                        if (key == "home") Say(form.Settings.Boxes!.look == options[i].value, "      the boxes' style is " + form.Settings.Boxes.look);
                        if (options[i].value == "dots" || options[i].value == "plain") Say(Theme.Dots == (options[i].value == "dots"), "      dots " + Theme.Dots);
                    }
                    for (var i = 1; i < options.Count; i++) Call(choice, "OnKeyDown", new KeyEventArgs(Keys.Left));
                    Say(choice.Value == options[0].value, key + ": the left arrow back to \"" + options[0].label + "\"");
                    choice.Value = was;
                }
            }

            // The presets on the bar at the top and on the Home, by the mouse and by the keys (2026-12-22). The edit mode and the
            // overlays' switch are left alone: they would put boxes on the player's screen.
            if (part == "bar")
            {
                form.Go("home");
                var bar = All(form).OfType<PresetChips>().Single();
                var list = All(form.PageOf("home")).OfType<PresetList>().Single();
                var items = (System.Collections.IList)typeof(PresetChips).GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(bar);
                Rectangle Box(int i) => (Rectangle)items[i].GetType().GetField("Box")!.GetValue(items[i]);
                for (var i = 0; i < form.Presets.Count; i++)
                {
                    Click(bar, Box(i + 1));
                    Say(form.Current == form.Presets[i], "bar: a click on preset " + i + " (" + watch.ElapsedMilliseconds + " ms)");
                }
                for (var i = 0; i < form.Presets.Count; i++)
                {
                    Click(list, Place(list, "RowOf", i));
                    Say(form.Current == form.Presets[i], "Home: a click on preset " + i + " (" + watch.ElapsedMilliseconds + " ms)");
                }
                var last = form.Presets.Count - 1;
                Call(list, "OnKeyDown", new KeyEventArgs(Keys.Up));
                Call(list, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                Say(form.Current == form.Presets[Math.Max(0, last - 1)], "Home: up and Enter");
                Say(!string.IsNullOrEmpty(bar.AccessibleName) && !string.IsNullOrEmpty(list.AccessibleName), "both have a name");
                for (var i = 0; i < items.Count; i++) Say(Box(i).Right <= bar.Width && Box(i).Width > 0, "      item " + i + " is inside the bar");
            }

            // The vibration page (2026-12-23): its lines, switches, photo and pills by the mouse and by the keys. "Testar" and the
            // switch over everything are left alone: they would reach a controller.
            if (part == "feel")
            {
                form.Go("feel");
                var page = (FeelPage)form.PageOf("feel");
                foreach (var side in new[] { "xbox", "dualsense" })
                {
                    page.Pose(side, -1, false);
                    foreach (var row in page.RowsShown)
                    {
                        var head = row.Head;
                        Click(head, new Rectangle(Theme.S(60), 0, Theme.S(20), head.Height));
                        var ms = watch.ElapsedMilliseconds;
                        Say(row.IsOpen && page.RowsShown.Count(r => r.IsOpen) == 1, side + ": a click opens \"" + row.FullName + "\" alone (" + ms + " ms)");
                        var top = 0;
                        for (Control? c = head; c != page; c = c!.Parent) top += c!.Top;
                        Say(top >= 0 && top + head.Height <= page.ClientSize.Height, "      its line stays in sight (" + top + ")");
                        var was = row.On;
                        Click(head, new Rectangle(head.Width - Theme.S(68), 0, Theme.S(42), head.Height));
                        Say(row.On != was && row.IsOpen, "      a click on the switch turns it " + (row.On ? "on" : "off"));
                        Call(head, "OnKeyDown", new KeyEventArgs(Keys.Space));
                        Say(row.On == was, "      Space turns it back");
                        foreach (var choice in All(row).OfType<Segmented>())
                        {
                            var options = (List<(string value, string label)>)typeof(Segmented).GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(choice);
                            var first = choice.Value;
                            for (var i = 0; i < options.Count; i++)
                            {
                                Click(choice, Place(choice, "RectOf", i));
                                var w = row.Where;
                                Say(choice.Value == options[i].value, "      \"" + options[i].label + "\": LT " + w.LeftTrigger + " RT " + w.RightTrigger + " LG " + w.LeftMotor + " RG " + w.RightMotor);
                            }
                            choice.Value = first;
                        }
                        foreach (var c in All(row).Where(c => c.Visible && c.Width > 0 && c.Parent != null && c.Right > c.Parent.ClientSize.Width)) Say(false, "      " + c.GetType().Name + " \"" + c.Text + "\" passes its parent's edge");
                        Call(head, "OnKeyDown", new KeyEventArgs(Keys.Enter));
                        Say(!row.IsOpen, "      Enter closes it");
                    }
                    // The settings search: a row of the other controller, in an effect that is closed.
                    page.Pose(side == "xbox" ? "dualsense" : "xbox", -1, false);
                    var hidden = (Control)All(page).OfType<FeelRow>().Last(r => r.FindForm() != null && !page.RowsShown.Contains(r));
                    page.Reveal(All(hidden).OfType<SliderRow>().First());
                    Say(page.RowsShown.Contains(hidden) && ((FeelRow)hidden).IsOpen, side + ": the search brings out \"" + ((FeelRow)hidden).FullName + "\"");
                    page.Pose(side, -1, false);
                    Application.DoEvents();
                    form.Refresh();
                    page.Stage.DrawToBitmap(new Bitmap(page.Stage.Width, page.Stage.Height), new Rectangle(Point.Empty, page.Stage.Size));
                    var zones = (System.Drawing.Drawing2D.GraphicsPath[])typeof(FeelStage).GetField("_zones", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page.Stage);
                    for (var i = 0; i < 4; i++)
                    {
                        var b = zones[i].GetBounds();
                        // The middle of a grip is off its shape's box middle: the outer third.
                        var at = new Rectangle((int)(b.Left + b.Width * (i % 2 == 0 ? 0.3f : 0.7f)), (int)(b.Top + b.Height * 0.6f), 0, 0);
                        if (i < 2) at = new Rectangle((int)(b.Left + b.Width / 2), (int)(b.Top + b.Height / 3), 0, 0);
                        Click(page.Stage, at);
                        Say(page.RowsShown.All(r => r.Head.Dim == FeelStage.Lights(r.Where)[i] <= 0f), side + ": part " + i + " leaves " + page.RowsShown.Count(r => !r.Head.Dim) + " lit, \"" + page.Stage.AccessibleName + "\"");
                        Click(page.Stage, at);
                        Say(page.RowsShown.All(r => !r.Head.Dim), "      and again, all");
                    }
                }
            }

            // The grounds and the accents, recoloured in place against a window built again.
            form.Go("appearance");
            foreach (var ground in AppLook.Grounds.Where(g => part == g).ToList())
            {
                form.Go("appearance");
                var picker = All(form.PageOf("appearance")).OfType<GroundPicker>().First();
                Click(picker, Place(picker, "Cell", AppLook.Grounds.ToList().IndexOf(ground)));
                Say(form.Look.ground == ground && Theme.Bg.ToArgb() == Color.FromArgb(255, Color.FromArgb(WindowGround.Of(ground).Back)).ToArgb(), "ground " + ground + " (" + watch.ElapsedMilliseconds + " ms)");
                Same(form, folder, "ground " + ground, Say);
            }
            foreach (var accent in AppLook.Presets.Select(p => p.Key).Where(k => part == k))
            {
                form.Go("appearance");
                var swatches = All(form.PageOf("appearance")).OfType<Swatches>().First();
                var i = AppLook.Presets.ToList().FindIndex(p => p.Key == accent);
                if (i < 0) continue;
                Click(swatches, Place(swatches, "RectOf", i));
                Say(form.Look.preset == accent, "accent " + accent + " (" + watch.ElapsedMilliseconds + " ms)");
                Same(form, folder, "accent " + accent, Say);
            }

            // Nothing changed: what differs here is not the recolouring's.
            if (part == "same") Same(form, folder, "nothing changed", Say);
            if (part != "memory") return;
            // What a page leaves behind when the window is built again.
            foreach (var key in Pages) form.Go(key);
            var pages = Held(form);
            var gdi = GetGuiResources(Process.GetCurrentProcess().Handle, 0);
            watch.Restart();
            for (var i = 0; i < 4; i++) form.RebuildUi();
            Say(true, "built again: " + watch.ElapsedMilliseconds / 4 + " ms each time");
            Application.DoEvents();
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            var left = pages.Where(p => p.page.IsAlive).Select(p => p.name).ToList();
            Say(left.Count == 0, "pages still in memory after the window was built again: " + (left.Count == 0 ? "none" : string.Join(", ", left)));
            foreach (var key in Pages) form.Go(key);
            Say(true, "GDI objects: " + gdi + ", then " + GetGuiResources(Process.GetCurrentProcess().Handle, 0));

            // The keyboard's stops, named.
            foreach (var key in Pages)
                foreach (var c in All(form.PageOf(key)).Where(c => c.CanSelect && c.TabStop && !(c is Panel) && !(c is TextBoxBase) && c.Controls.Count == 0))
                    if ((c.AccessibleName ?? "").Length == 0 && c.Text.Length == 0) Say(false, key + ": a stop of the keyboard without a name, " + c.GetType().Name);

            Say(true, "end");
        }

        private static List<(string name, WeakReference page)> Held(MainForm form) =>
            Pages.Select(k => (k, new WeakReference(form.PageOf(k)))).ToList();

        /// <summary>The pages as they are now, then built again: the same pictures.</summary>
        private static void Same(MainForm form, string folder, string what, Action<bool, string> say)
        {
            var live = Pages.Select(k => Picture(form, k)).ToList();
            form.RebuildUi();
            for (var i = 0; i < Pages.Length; i++)
                using (live[i])
                using (var built = Picture(form, Pages[i]))
                {
                    var other = Different(live[i], built);
                    if (other > 0)
                    {
                        live[i].Save(Path.Combine(folder, Pages[i] + "-live.png"));
                        built.Save(Path.Combine(folder, Pages[i] + "-built.png"));
                    }
                    if (other > 0) say(false, what + ": " + Pages[i] + " recoloured in place differs from one built again in " + other.ToString(CultureInfo.InvariantCulture) + " pixels");
                }
        }

        private static Bitmap Picture(MainForm form, string key)
        {
            form.Go(key);
            form.PerformLayout();
            Application.DoEvents();
            var picture = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
            return picture;
        }

        private static int Different(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return int.MaxValue;
            int[] Read(Bitmap p)
            {
                var data = p.LockBits(new Rectangle(Point.Empty, p.Size), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                var pixels = new int[p.Width * p.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                p.UnlockBits(data);
                return pixels;
            }
            int[] x = Read(a), y = Read(b);
            return x.Where((c, i) => (c & 0xffffff) != (y[i] & 0xffffff)).Count();
        }

        private static IEnumerable<Control> All(Control root) => root.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(All(c)));

        [DllImport("user32.dll")]
        private static extern int GetGuiResources(IntPtr process, int kind);
    }
}
