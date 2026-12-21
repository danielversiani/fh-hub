using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>
    /// Windowless checks of the speedometers (2026-12-15), from <c>--preview-speedo &lt;folder&gt; &lt;what&gt; ...</c>.
    /// Never a window, so safe with the game open; never the player's own files, only copies of them.
    /// <list type="bullet">
    /// <item><c>tiles</c>: every built-in style at fixed moments, one picture each (and a sheet per style), for a pixel
    /// compare between two builds; the extras turned on in every layout as well (tiles-extras).</item>
    /// <item><c>compare &lt;before folder&gt;</c>: this folder's tiles against another's: compare.txt, and a picture of
    /// each difference.</item>
    /// <item><c>cards</c>: the two speedometers of the cards' demo (2026-12-19) with each option turned on, at several sizes
    /// and over a bright scene, and what each takes to paint (cards-timing.txt).</item>
    /// <item><c>designs &lt;designs folder&gt; &lt;engines.json&gt; &lt;width px&gt;</c>: the player's designs (copies) at the
    /// width of their box, through a pull from idle to the limiter with a learned engine and with an unlearned one, and
    /// a pull played at 60 pictures a second through the needle's easing.</item>
    /// <item><c>light</c>: each built-in speedometer of light at the size it has on a 3440x1440 screen, flat and in 3D, over
    /// 4 seconds of the made-up drive at 60 pictures a second: what a picture takes (light-timing.txt) and the last one.</item>
    /// </list>
    /// </summary>
    internal static class SpeedoChecks
    {
        private static void LightTiming(string folder)
        {
            var report = new StringBuilder();
            var units = new SpeedoUnits();
            if (!Light.SkiaHost.Ready) report.AppendLine("Skia did not load.");
            foreach (var builtIn in SpeedoStyles.BuiltIn.Where(d => d.light != null))
            {
                var model = Light.LightModel.Of(builtIn.light!.model);
                int w = (int)Math.Round(model.Place.w * 3440), h = (int)Math.Round(w * model.H / model.W);
                foreach (var deep in new[] { false, true })
                {
                    var d = SpeedoDesign.FromJson(builtIn.ToJson())!;
                    d.light!.Change(ForzaPaddock.Core.Speedo.Light.LightMode.Road, l => l.d3 = deep);
                    var times = new List<double>();
                    using (var shelf = new Light.LightShelf())
                    using (var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        var clock = new System.Diagnostics.Stopwatch();
                        for (var i = 0; i < 270; i++)
                        {
                            var time = 2 + i / 60.0;
                            var state = ForzaPaddock.Core.Speedo.Light.LightFeed.Of(SpeedoDemo.At(time), time, units.ForLight);
                            g.Clear(Color.Transparent);
                            clock.Restart();
                            Light.LightPainter.Paint(g, new RectangleF(0, 0, w, h), d, state, units, shelf);
                            clock.Stop();
                            // The first second warms up: the pictures kept, the code compiled.
                            if (i >= 30) times.Add(clock.Elapsed.TotalMilliseconds);
                        }
                        bitmap.Save(Path.Combine(folder, "light-" + model.Id + (deep ? "-3d" : "") + ".png"), ImageFormat.Png);
                        // The same picture over a night and a snow-like ground, to judge it as it is seen in the game.
                        foreach (var (name, ground) in new[] { ("dark", Color.FromArgb(16, 20, 26)), ("light", Color.FromArgb(226, 232, 238)) })
                            using (var over = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                            {
                                using (var o = Graphics.FromImage(over))
                                {
                                    o.Clear(ground);
                                    o.DrawImageUnscaled(bitmap, 0, 0);
                                }
                                over.Save(Path.Combine(folder, "light-" + model.Id + (deep ? "-3d" : "") + "-" + name + ".png"), ImageFormat.Png);
                            }
                    }
                    times.Sort();
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}x{3}: mean {4:0.0} ms, p95 {5:0.0} ms, max {6:0.0} ms",
                        model.Id + " " + builtIn.name, deep ? "3D  " : "flat", w, h, times.Average(), times[(int)(times.Count * .95)], times[times.Count - 1]));
                }
            }
            File.WriteAllText(Path.Combine(folder, "light-timing.txt"), report.ToString());
        }

        public static void Run(string folder, string[] args)
        {
            Directory.CreateDirectory(folder);
            // The "Real" clock at a fixed time, so two runs draw the same pictures.
            SpeedoPainter.FixedNow = new DateTime(2026, 12, 15, 14, 30, 0);
            switch (args[0])
            {
                case "tiles":
                    Tiles(folder);
                    break;
                case "compare":
                    Compare(args[1], folder);
                    break;
                case "cards":
                    Cards(folder);
                    break;
                case "light":
                    LightTiming(folder);
                    break;
                case "designs":
                    Designs(folder, args[1], args[2], int.Parse(args[3], CultureInfo.InvariantCulture), args.Length > 4 ? args[4] : "");
                    break;
                default:
                    throw new ArgumentException("--preview-speedo <folder> [tiles | compare <before> | cards | light | designs <folder> <engines.json> <width> [extras | straight]]");
            }
        }

        // ---- Readings ----

        /// <summary>The made-up turbo engine of the other previews: 9,000 for the game, cuts at 8,250, red from 7,400, shifts at 7,650 in third.</summary>
        private static SpeedoReading Made(float rpm, int gear = 3, float throttle = 1f, bool learned = true)
        {
            var r = new SpeedoReading
            {
                Rpm = rpm, MaxRpm = 9000f, IdleRpm = 900f, Gear = gear, Throttle = throttle, Speed = rpm / 9000f * 190f / 3.6f, CarOrdinal = 1,
                Power = 352000f * Math.Max(0.05f, rpm / 7400f), Boost = 17.4f * Math.Min(1f, rpm / 7400f), Torque = 520f, LapTime = 71.4f, RaceTime = 134.2f,
                LatG = 0.4f, LongG = 0.3f, PeakPower = 352000f, MaxBoost = 17.4f,
            };
            if (learned)
            {
                r.LimiterRpm = 8250f;
                r.RedRpm = 7400f;
                r.ShiftRpm = 7650f;
                r.ZoneStartRpm = 5900f;
            }
            return r;
        }

        /// <summary>A reading of a learned engine at an rpm in a gear, as SpeedoTracker makes it (no slope lead).</summary>
        private static SpeedoReading FromCurve(EngineCurve? curve, float maxRpm, float idle, float rpm, int gear)
        {
            var r = new SpeedoReading
            {
                Rpm = rpm, MaxRpm = maxRpm, IdleRpm = idle, Gear = gear, Throttle = 1f, CarOrdinal = 7, Speed = 20f + gear * 12f * rpm / maxRpm,
                LapTime = 71.4f, RaceTime = 134.2f, Torque = 400f, Power = 250000f * rpm / maxRpm, Boost = 8f * rpm / maxRpm,
            };
            if (curve == null) return r;
            r.PeakPower = curve.PeakPower;
            r.MaxBoost = curve.MaxBoost;
            r.LimiterRpm = curve.Limiter;
            r.RedRpm = curve.RedLine;
            var power = curve.PowerAt(rpm);
            if (!float.IsNaN(power)) r.Power = power;
            if (curve.Ready)
            {
                r.ShiftRpm = curve.ShiftPoint(gear);
                r.ZoneStartRpm = curve.ZoneStart(gear);
            }
            return r;
        }

        // ---- Drawing ----

        private static Bitmap Draw(SpeedoDesign d, SpeedoReading r, double time, int width, int height, bool backdrop = true)
        {
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                var area = new RectangleF(0f, 0f, width, height);
                if (backdrop) SpeedoPainter.Backdrop(g, area);
                SpeedoPainter.Paint(g, area, d, r, time, new SpeedoUnits());
            }
            return bmp;
        }

        private static string Slug(string name)
        {
            var sb = new StringBuilder();
            foreach (var ch in name.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-');
            }
            var s = sb.ToString();
            while (s.Contains("--")) s = s.Replace("--", "-");
            return s.Trim('-');
        }

        /// <summary>Pictures in a grid, each with its caption under it; scaled by <paramref name="zoom"/> without smoothing.</summary>
        private static void Sheet(string path, string title, IList<(Bitmap picture, string caption)> frames, int columns, int zoom)
        {
            if (frames.Count == 0) return;
            var cellW = frames.Max(f => f.picture.Width) * zoom;
            var cellH = frames.Max(f => f.picture.Height) * zoom;
            const int caption = 40, gap = 10, head = 30;
            columns = Math.Max(1, Math.Min(columns, frames.Count));
            var rows = (frames.Count + columns - 1) / columns;
            using (var sheet = new Bitmap(gap + columns * (cellW + gap), head + rows * (cellH + caption + gap), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(sheet))
            using (var font = new Font("Segoe UI", 9.5f))
            using (var bold = new Font("Segoe UI Semibold", 11f))
            {
                g.Clear(Color.FromArgb(0x0d, 0x0f, 0x10));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(title, bold, Brushes.White, gap, 6f);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                for (var i = 0; i < frames.Count; i++)
                {
                    var x = gap + i % columns * (cellW + gap);
                    var y = head + i / columns * (cellH + caption + gap);
                    var p = frames[i].picture;
                    g.DrawImage(p, new Rectangle(x, y, p.Width * zoom, p.Height * zoom));
                    g.DrawString(frames[i].caption, font, Brushes.White, new RectangleF(x, y + p.Height * zoom + 2, cellW, caption));
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        // ---- tiles ----

        private static List<(string name, SpeedoReading reading, double time)> TileMoments() => new List<(string, SpeedoReading, double)>
        {
            ("demo-accelerating", SpeedoDemo.At(6.8), 0.0),
            ("demo-braking", SpeedoDemo.At(8.4), 0.0),
            ("idle", Made(1100f, gear: 1, throttle: 0f), 0.0),
            ("zone-6500", Made(6500f), 0.0),
            ("zone-7000", Made(7000f), 0.0),
            ("red-7500", Made(7500f), 0.0),
            ("shift-7700-flash-on", Made(7700f), 0.0),
            ("shift-7700-flash-off", Made(7700f), 0.07),
            ("limiter-8250-flash-on", Made(8250f), 0.0),
            ("limiter-8250-flash-off", Made(8250f), 0.07),
            ("unlearned-6500", Made(6500f, learned: false), 0.0),
            ("unlearned-7480", Made(7480f, learned: false), 0.0),
            ("unlearned-8900", Made(8900f, learned: false), 0.0),
        };

        /// <summary>
        /// Every built-in style at the moments above (tiles\), the same with every extra turned on (tiles-extras\), and
        /// with the straight bar, one small dial and the chevrons (tiles-straight\).
        /// </summary>
        private static void Tiles(string folder)
        {
            var moments = TileMoments();
            foreach (var (sub, extras) in new[] { ("tiles", false), ("tiles-extras", true), ("tiles-straight", true) })
            {
                var dir = Path.Combine(folder, sub);
                Directory.CreateDirectory(dir);
                foreach (var style in SpeedoStyles.BuiltIn)
                {
                    var design = style;
                    if (extras)
                    {
                        design = style.Copy();
                        if (sub == "tiles-straight") TurnStraightOn(design);
                        else TurnExtrasOn(design);
                    }
                    var slug = Slug(style.name);
                    var frames = new List<(Bitmap, string)>();
                    foreach (var (name, reading, time) in moments)
                    {
                        var width = 340;
                        var height = (int)Math.Round(width * design.Aspect);
                        if (height > 400)
                        {
                            height = 400;
                            width = (int)Math.Round(height / design.Aspect);
                        }
                        var picture = Draw(design, reading, time, width, height);
                        picture.Save(Path.Combine(dir, slug + "--" + name + ".png"), ImageFormat.Png);
                        frames.Add((picture, name + "  (" + Math.Round(reading.Rpm) + " rpm, " + SpeedoMath.ShiftLightsOn(reading, design.shiftLightsFrom, design.shiftLights) + "/" + design.shiftLights + ")"));
                    }
                    Sheet(Path.Combine(folder, sub + "-" + slug + ".png"), style.name + " · " + style.layout + (extras ? " · " + sub.Substring(6) + " on" : ""), frames, 5, 1);
                    foreach (var (picture, _) in frames) picture.Dispose();
                }
            }
        }

        /// <summary>Every extra of the speedometers on, for the pictures (the crown of lights, two small dials, the ring's TC and STAB, the chevrons).</summary>
        internal static void TurnExtrasOn(SpeedoDesign d)
        {
            d.showShiftLights = true;
            d.lightShape = nameof(SpeedoLightShape.Crown);
            // As the page does: the pieces the player moved go with the model.
            d.SetDial(SpeedoPart.DialTop, SpeedoSatellite.Boost);
            d.SetDial(SpeedoPart.DialBottom, SpeedoSatellite.GForce);
            d.ringChips = true;
            d.gearChevrons = true;
            d.showTc = true;
            d.showAbs = true;
            d.showStability = true;
            d.Clean();
        }

        /// <summary>The straight bar of lights, one small dial (power) and the chevrons, the ring's lights off.</summary>
        internal static void TurnStraightOn(SpeedoDesign d)
        {
            d.showShiftLights = true;
            d.lightShape = nameof(SpeedoLightShape.Straight);
            d.SetDial(SpeedoPart.DialTop, SpeedoSatellite.Power);
            d.SetDial(SpeedoPart.DialBottom, SpeedoSatellite.None);
            d.ringChips = false;
            d.gearChevrons = true;
            d.Clean();
        }

        // ---- cards ----

        private static void Cards(string folder)
        {
            var timing = new StringBuilder();
            foreach (var name in new[] { "Compacto", "Painel largo" })
            {
                var style = SpeedoStyles.Find(name)!;
                var slug = Slug(name);
                var driving = SpeedoDemo.At(6.8);
                var calm = SpeedoDemo.At(5.3);
                // The demo's own moment: 187 km/h in fourth, 7,400 of 9,000 rpm, red (and the shift) from 8,300.
                var demo = new SpeedoReading
                {
                    Rpm = 7400f, MaxRpm = 9000f, IdleRpm = 900f, Gear = 4, Throttle = 1f, Speed = 187f / 3.6f, CarOrdinal = 1, Power = 330000f, Boost = 12f,
                    LimiterRpm = 8800f, RedRpm = 8300f, ShiftRpm = 8300f, ZoneStartRpm = 6700f, PeakPower = 350000f, MaxBoost = 14f, LapTime = 73.8f, RaceTime = 190f,
                };
                var variants = new List<(string caption, SpeedoReading reading, Action<SpeedoDesign> change)>
                {
                    ("the demo's moment", demo, d => { }),
                    ("the demo's moment, dots", demo, d => d.fill = "Dots"),
                    ("with a ghost", calm, d => { }),
                    ("crown of lights", driving, d => d.lightShape = "Crown"),
                    ("smooth", driving, d => d.fill = "Smooth"),
                    ("blocks", driving, d => d.fill = "Blocks"),
                    ("ticks", driving, d => d.fill = "Ticks"),
                    ("lights off", calm, d => d.showShiftLights = false),
                    ("straight lights", driving, d => d.lightShape = "Straight"),
                    ("everything on", driving, d => { d.showPedals = true; d.showPower = true; d.showBoost = true; d.clock = "LapTime"; d.tickNumbers = true; }),
                    ("everything on, dots", calm, d => { d.fill = "Dots"; d.showPedals = true; d.showPower = true; d.showBoost = true; d.clock = "LapTime"; d.tickNumbers = true; }),
                    ("power in the RPM's place", calm, d => { d.showRpm = false; d.showPower = true; }),
                    ("only speed and gear", calm, d => { d.showRpm = false; d.showTc = d.showAbs = d.showStability = false; d.showShiftLights = false; }),
                    ("sizes 140%", driving, d => { d.speedSize = 1.4f; d.gearSize = 1.4f; }),
                    ("sizes 60%", driving, d => { d.speedSize = 0.6f; d.gearSize = 0.6f; }),
                    ("condensed", driving, d => d.font = "Condensed"),
                    ("wide", driving, d => d.font = "Wide"),
                    ("simple", driving, d => d.font = "Simple"),
                    ("mono", driving, d => d.font = "Mono"),
                    ("Barlow italic", driving, d => { d.font = "Barlow"; d.italic = true; }),
                    ("full turn, thick", driving, d => { d.startAngle = 100f; d.sweepAngle = 340f; d.thickness = 24f; }),
                    ("full turn, sizes 140%", calm, d => { d.startAngle = 90f; d.sweepAngle = 360f; d.thickness = 28f; d.speedSize = d.gearSize = 1.4f; }),
                    ("wide, sizes 250%", demo, d => { d.font = "Wide"; d.speedSize = d.gearSize = 2.5f; }),
                    ("condensed, sizes 250%, ghost", calm, d => { d.font = "Condensed"; d.speedSize = d.gearSize = 2.5f; }),
                    ("half turn", driving, d => { d.startAngle = 180f; d.sweepAngle = 180f; }),
                    ("glow, gradient", driving, d => { d.glow = 0.8f; d.gradient = true; d.lowColour = "#FF56B4E9"; }),
                    ("no plate", driving, d => d.plate = false),
                    ("35% background", calm, d => d.background = "#59100F0E"),
                    ("metal rim", calm, d => d.frame = "Bezel"),
                    ("chevrons, ring lights", driving, d => { d.gearChevrons = true; d.ringChips = true; }),
                    ("pieces moved", calm, d => { d.Move(SpeedoPart.Gear, 110f, 100f, 0.8f); d.Move(SpeedoPart.Speed, 200f, 60f, 1.2f); d.Show(SpeedoPart.Tach, false); }),
                };
                var frames = new List<(Bitmap, string)>();
                foreach (var (caption, reading, change) in variants)
                {
                    var d = style.Copy();
                    change(d);
                    d.Clean();
                    frames.Add((Scene(d, reading, 330), caption));
                }
                Sheet(Path.Combine(folder, "cards-" + slug + "-options.png"), name, frames, 7, 1);
                foreach (var (picture, _) in frames) picture.Dispose();
                frames.Clear();
                foreach (var width in new[] { 130, 180, 260, 390, 600 }) frames.Add((Scene(style, demo, width), width + " px"));
                Sheet(Path.Combine(folder, "cards-" + slug + "-sizes.png"), name, frames, 5, 1);
                foreach (var (picture, _) in frames) picture.Dispose();

                var dotted = style.Copy();
                dotted.fill = "Dots";
                var full = style.Copy();
                variants.Find(v => v.caption == "everything on").change(full);
                full.Clean();
                foreach (var (what, design) in new[] { (name, style), (name + ", dots", dotted), (name + ", everything on", full) })
                    foreach (var width in new[] { 260, 520 })
                        timing.AppendLine(what + " at " + width + " px: " + Cost(design, width).ToString("0.00", CultureInfo.InvariantCulture) + " ms (median)");
            }
            File.WriteAllText(Path.Combine(folder, "cards-timing.txt"), timing.ToString(), new UTF8Encoding(false));
        }

        /// <summary>A speedometer over a made-up daylight scene (sky, road, a bright line), the hardest ground to read on.</summary>
        private static Bitmap Scene(SpeedoDesign d, SpeedoReading r, int width)
        {
            var height = (int)Math.Round(width * d.Aspect);
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(0xb9, 0xd3, 0xe6));
                using (var road = new SolidBrush(Color.FromArgb(0x8a, 0x86, 0x80))) g.FillRectangle(road, 0f, height * 0.55f, width, height * 0.45f);
                using (var line = new Pen(Color.White, width * 0.03f)) g.DrawLine(line, width * 0.5f, height * 0.55f, width * 0.2f, height);
                SpeedoPainter.Paint(g, new RectangleF(0f, 0f, width, height), d, r, 0.0, new SpeedoUnits());
            }
            return bmp;
        }

        /// <summary>The median of what a speedometer takes to paint (ms) while the RPM climbs, as over the game.</summary>
        private static double Cost(SpeedoDesign d, int width)
        {
            var height = (int)Math.Round(width * d.Aspect);
            var times = new List<double>();
            using (var target = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(target))
            {
                var units = new SpeedoUnits();
                for (var i = 0; i < 260; i++)
                {
                    var reading = SpeedoDemo.At(i / 60.0);
                    g.Clear(Color.Transparent);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    SpeedoPainter.Paint(g, new RectangleF(0f, 0f, width, height), d, reading, i / 60.0, units);
                    if (i >= 20) times.Add(clock.Elapsed.TotalMilliseconds);
                }
            }
            times.Sort();
            return times[times.Count / 2];
        }

        // ---- compare ----

        private static void Compare(string before, string after)
        {
            var report = new StringBuilder();
            report.AppendLine("Pixel compare of the speedometer tiles: " + before + " (before) against " + after + " (after)");
            var outDir = Path.Combine(after, "compare");
            Directory.CreateDirectory(outDir);
            // The extras' tiles too: Legacy's must stay the same; the other models' change where an extra is drawn.
            foreach (var sub in new[] { "tiles", "tiles-extras" })
            {
                int same = 0, different = 0, missing = 0;
                var dir = Path.Combine(before, sub);
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.Ordinal))
                {
                    var other = Path.Combine(after, sub, Path.GetFileName(file));
                    if (!File.Exists(other))
                    {
                        missing++;
                        report.AppendLine("MISSING " + sub + "/" + Path.GetFileName(file));
                        continue;
                    }
                    using (var a = new Bitmap(file))
                    using (var b = new Bitmap(other))
                    {
                        var (count, max, diff) = Differ(a, b);
                        if (count == 0)
                        {
                            same++;
                            diff?.Dispose();
                            continue;
                        }
                        different++;
                        report.AppendLine("DIFFERENT " + sub + "/" + Path.GetFileName(file) + ": " + count + " pixels, largest channel change " + max);
                        if (diff != null)
                        {
                            diff.Save(Path.Combine(outDir, sub + "--" + Path.GetFileName(file)), ImageFormat.Png);
                            diff.Dispose();
                        }
                    }
                }
                report.AppendLine(sub + ": same: " + same + ", different: " + different + ", missing: " + missing);
            }
            File.WriteAllText(Path.Combine(after, "compare.txt"), report.ToString(), new UTF8Encoding(false));
        }

        /// <summary>How many pixels differ, the largest channel change, and a picture of the second with the differences in magenta.</summary>
        private static (int count, int max, Bitmap? diff) Differ(Bitmap a, Bitmap b)
        {
            if (a.Width != b.Width || a.Height != b.Height) return (a.Width * a.Height, 255, null);
            var rect = new Rectangle(0, 0, a.Width, a.Height);
            var da = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var db = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var pa = new int[a.Width * a.Height];
            var pb = new int[pa.Length];
            System.Runtime.InteropServices.Marshal.Copy(da.Scan0, pa, 0, pa.Length);
            System.Runtime.InteropServices.Marshal.Copy(db.Scan0, pb, 0, pb.Length);
            a.UnlockBits(da);
            b.UnlockBits(db);
            var count = 0;
            var max = 0;
            var marks = new bool[pa.Length];
            for (var i = 0; i < pa.Length; i++)
            {
                if (pa[i] == pb[i]) continue;
                count++;
                marks[i] = true;
                for (var s = 0; s < 32; s += 8)
                    max = Math.Max(max, Math.Abs(((pa[i] >> s) & 0xFF) - ((pb[i] >> s) & 0xFF)));
            }
            if (count == 0) return (0, 0, null);
            var diff = new Bitmap(b);
            for (var i = 0; i < marks.Length; i++)
                if (marks[i]) diff.SetPixel(i % a.Width, i / a.Width, Color.Magenta);
            return (count, max, diff);
        }

        // ---- designs ----

        /// <summary>
        /// The player's designs (copies) at their box's width, through a pull, with a learned engine and an unlearned one;
        /// with <paramref name="extras"/> "extras" or "straight", with those extras turned on as the page would.
        /// </summary>
        private static void Designs(string folder, string designsFolder, string enginesPath, int width, string extras)
        {
            var report = new StringBuilder();
            var curves = Json.Read<List<EngineCurve>>(File.ReadAllText(enginesPath)) ?? new List<EngineCurve>();
            // The engine learned last that knows its third and fourth gears: the car the player drove most recently.
            var learned = curves.Where(c => c.Ready && c.KnowsGear(3) && c.KnowsGear(4) && c.Limiter > 0f && c.RedLine > 0f)
                                .OrderByDescending(c => c.UpdatedAt, StringComparer.Ordinal).FirstOrDefault();
            report.AppendLine("Curves: " + curves.Count + ", ready: " + curves.Count(c => c.Ready));
            if (learned != null)
            {
                report.AppendLine("Learned engine: " + learned.Key + " (updated " + learned.UpdatedAt + "), max " + learned.MaxRpm.ToString("0") + ", idle " + learned.IdleRpm.ToString("0")
                                  + ", power peak " + learned.PeakPowerRpm.ToString("0") + ", red line " + learned.RedLine.ToString("0") + ", limiter " + learned.Limiter.ToString("0"));
                for (var gear = 1; gear <= 7; gear++)
                    report.AppendLine("  gear " + gear + ": zone " + learned.ZoneStart(gear).ToString("0") + " to shift " + learned.ShiftPoint(gear).ToString("0")
                                      + (learned.KnowsGear(gear) ? "" : " (ratio not known)"));
                ReportAllCurves(curves, report);
            }
            foreach (var file in Directory.GetFiles(designsFolder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                var design = SpeedoDesign.FromJson(File.ReadAllText(file));
                if (design == null) continue;
                if (extras == "extras") TurnExtrasOn(design);
                else if (extras == "straight") TurnStraightOn(design);
                var slug = Slug(Path.GetFileNameWithoutExtension(file)) + (extras.Length > 0 ? "-" + extras : "");
                var height = (int)Math.Round(width * design.Aspect);
                report.AppendLine();
                report.AppendLine(Path.GetFileName(file) + ": \"" + design.name + "\", " + design.layout + ", box " + width + " x " + height + ", smoothing " + design.smoothing
                                  + ", lights " + (design.showShiftLights ? design.shiftLights + " " + design.lightShape + " from " + design.shiftLightsFrom : "off"));
                foreach (var (car, curve, maxRpm, idle) in new[]
                {
                    ("learned", learned, learned?.MaxRpm ?? 9000f, learned?.IdleRpm ?? 900f),
                    ("unlearned", (EngineCurve?)null, learned?.MaxRpm ?? 9000f, learned?.IdleRpm ?? 900f),
                })
                {
                    const int gear = 3;
                    var probe = FromCurve(curve, maxRpm, idle, idle, gear);
                    var end = SpeedoMath.ShiftTarget(probe);
                    var zone = SpeedoMath.ZoneStart(probe);
                    var start = zone + (end - zone) * Math.Max(0f, Math.Min(0.95f, design.shiftLightsFrom));
                    var red = SpeedoMath.RedFrom(probe);
                    var limit = probe.LimiterRpm > 0f ? probe.LimiterRpm : maxRpm * 0.985f;
                    var points = new List<(float rpm, string what)>
                    {
                        (idle, "marcha lenta"), (zone, "início da faixa ideal"), (start, "primeira luz"), (start + (end - start) * 0.25f, "25% das luzes"),
                        (start + (end - start) * 0.5f, "50% das luzes"), (start + (end - start) * 0.75f, "75% das luzes"), (end - 30f, "logo antes da troca"),
                        (end, "ponto de troca"), (red, "início do vermelho"), (Math.Max(red, end) + (limit - Math.Max(red, end)) * 0.5f, "entre troca/vermelho e corte"),
                        (limit, "no corte"), (maxRpm, "fim da escala"),
                    };
                    points.Sort((a, b) => a.rpm.CompareTo(b.rpm));
                    report.AppendLine("  " + car + ": zone " + zone.ToString("0") + ", first light " + start.ToString("0") + ", shift " + end.ToString("0") + ", red " + red.ToString("0")
                                      + ", limiter " + limit.ToString("0") + ", max " + maxRpm.ToString("0"));
                    var frames = new List<(Bitmap, string)>();
                    foreach (var (rpm, what) in points)
                    {
                        var r = FromCurve(curve, maxRpm, idle, rpm, gear);
                        var on = SpeedoMath.ShiftLightsOn(r, design.shiftLightsFrom, design.shiftLights);
                        var flags = (SpeedoMath.PastShift(r) ? " pisca" : "") + (r.AtLimiter ? " corte" : "") + (rpm >= red ? " vermelho" : "");
                        foreach (var time in SpeedoMath.PastShift(r) || r.AtLimiter ? new[] { 0.0, 0.07 } : new[] { 0.0 })
                        {
                            var picture = Draw(design, r, time, width, height);
                            var caption = what + ": " + rpm.ToString("N0", CultureInfo.GetCultureInfo("pt-BR")) + " rpm · luzes " + on + "/" + design.shiftLights + flags
                                          + (time > 0 ? " (fase apagada)" : "");
                            frames.Add((picture, caption));
                            report.AppendLine("    " + caption);
                        }
                    }
                    Sheet(Path.Combine(folder, slug + "-" + car + "-sweep.png"), design.name + " · " + design.layout + " · " + (curve != null ? "motor aprendido" : "motor não aprendido (83%)")
                          + " · 3ª marcha · caixa " + width + " x " + height + " px (aumentada 2x)", frames, 4, 2);
                    // A few frames alone, at their real size.
                    foreach (var i in new[] { 2, 5, 7, frames.Count - 1 }.Where(i => i >= 0 && i < frames.Count).Distinct())
                        frames[i].Item1.Save(Path.Combine(folder, slug + "-" + car + "-frame-" + (i + 1).ToString("00") + ".png"), ImageFormat.Png);
                    foreach (var (picture, _) in frames) picture.Dispose();
                }
                Pull(folder, slug, design, learned, width, height, report);
            }
            File.WriteAllText(Path.Combine(folder, "designs.txt"), report.ToString(), new UTF8Encoding(false));
        }

        /// <summary>Each ready curve's red line and third gear's shift point, as shares of its max (to see how they sit).</summary>
        private static void ReportAllCurves(List<EngineCurve> curves, StringBuilder report)
        {
            var ready = curves.Where(c => c.Ready && c.Limiter > 0f && c.RedLine > 0f).ToList();
            var shiftPastRed = ready.Count(c => c.ShiftPoint(3) > c.RedLine + 1f);
            report.AppendLine("Ready curves with a red line: " + ready.Count + "; third gear's shift point past the red line in " + shiftPastRed);
            foreach (var c in ready.OrderBy(c => c.Key, StringComparer.Ordinal))
                report.AppendLine("  " + c.Key + ": red " + (c.RedLine / c.MaxRpm).ToString("0.00") + ", limiter " + (c.Limiter / c.MaxRpm).ToString("0.00")
                                  + ", shift 3rd " + (c.ShiftPoint(3) / c.MaxRpm).ToString("0.00") + ", zone 3rd " + (c.ZoneStart(3) / c.MaxRpm).ToString("0.00"));
        }

        /// <summary>
        /// A pull in third played at 60 pictures a second through the needle's easing (the design's smoothing), shifting to
        /// fourth at the shift point: what the box shows a tenth of a second apart.
        /// </summary>
        private static void Pull(string folder, string slug, SpeedoDesign design, EngineCurve? curve, int width, int height, StringBuilder report)
        {
            var maxRpm = curve?.MaxRpm ?? 9000f;
            var idle = curve?.IdleRpm ?? 900f;
            var probe = FromCurve(curve, maxRpm, idle, idle, 3);
            var end = SpeedoMath.ShiftTarget(probe);
            var zone = SpeedoMath.ZoneStart(probe);
            var step = curve != null && !float.IsNaN(curve.Step(3)) ? curve.Step(3) : 0.75f;
            // About how fast a third gear climbs: across the zone in a second and a half.
            var rate = Math.Max(1500f, (end - zone) / 1.5f * 1.4f);
            var animator = new SpeedoAnimator();
            var frames = new List<(Bitmap, string)>();
            report.AppendLine("  pull (smoothing " + design.smoothing + ", " + rate.ToString("0") + " rpm/s, shift at " + end.ToString("0") + "):");
            var rpm = zone - 600f;
            var gear = 3;
            var shiftedAt = -1.0;
            for (var i = 0; i <= 150; i++)
            {
                var t = i / 60.0;
                var target = FromCurve(curve, maxRpm, idle, rpm, gear);
                target.RpmRate = rate;
                target.LeadRpm = Math.Max(0f, Math.Min(maxRpm * 0.08f, rate * 0.2f));
                target.SinceGearChange = shiftedAt < 0 ? 5f : (float)(t - shiftedAt);
                var shown = animator.Step(target, design.smoothing, t);
                if (i % 6 == 0 && frames.Count < 24)
                {
                    var onShown = SpeedoMath.ShiftLightsOn(shown, design.shiftLightsFrom, design.shiftLights);
                    var onLive = SpeedoMath.ShiftLightsOn(target, design.shiftLightsFrom, design.shiftLights);
                    var caption = t.ToString("0.00", CultureInfo.InvariantCulture) + " s · " + gear + "ª · motor " + rpm.ToString("0") + " / mostrado " + shown.Rpm.ToString("0")
                                  + " rpm · luzes " + onShown + " (pelo motor: " + onLive + ")";
                    frames.Add((Draw(design, shown, t, width, height), caption));
                    report.AppendLine("    " + caption);
                }
                rpm += rate / 60f;
                if (gear == 3 && rpm >= end)
                {
                    // Shifts at the point, as the player would by the engine's sound.
                    gear = 4;
                    rpm *= step;
                    shiftedAt = t;
                    target.RpmRate = 0f;
                }
            }
            Sheet(Path.Combine(folder, slug + "-pull.png"), design.name + " · puxada em 3ª a " + rate.ToString("0") + " rpm/s, trocando no ponto · suavização " + (design.smoothing * 100f).ToString("0") + "%"
                  + " · um quadro a cada 0,1 s", frames, 4, 2);
            foreach (var (picture, _) in frames) picture.Dispose();
        }
    }
}
