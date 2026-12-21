using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// A windowless check of the boxes' looks (2026-12-15), from <c>--preview-pads &lt;folder&gt; looks</c>: never a window,
    /// so safe with the game open. Every standard box of the default and HUD presets at a 2560 × 1440 screen's sizes, in the
    /// app's own look and in a few of the player's (typefaces, text colours, hard and soft shadows, gradients, a box with its
    /// own look; since 2026-12-19 the cards too), over a dark and a bright sky (looks-&lt;name&gt;.png, looks-&lt;name&gt;-bright.png); that a typeface the PC does
    /// not have draws exactly the app's own look; and what a paint of each box costs in each look (looks-timing.txt). Also
    /// the Minimal drift box fading out after a drift in four looks (drift-fade.png) and what a whole fade costs.
    /// </summary>
    internal static partial class LookChecks
    {
        private static readonly Size Screen = new Size(2560, 1440);

        internal static BoxStyle Look(Action<BoxStyle>? change = null)
        {
            var style = BoxStyle.Standard();
            change?.Invoke(style);
            style.Clean();
            return style;
        }

        /// <summary>The looks drawn: the app's own first, then the player's.</summary>
        private static readonly (string name, Func<BoxStyle> style)[] Looks =
        {
            ("app", () => Look()),
            ("missing-font", () => Look(s => s.font = "No Such Font 4417")),
            ("hard-orange-arial", () => Look(s =>
            {
                s.font = "Arial";
                s.textColour = "#FFFFA040";
                s.textShadow = nameof(ShadowLook.Hard);
            })),
            ("soft-barlow-vertical", () => Look(s =>
            {
                s.font = "Barlow Medium";
                s.textShadow = nameof(ShadowLook.Soft);
                s.shadowDistance = 3f;
                s.gradient = nameof(BoxGradient.Vertical);
                s.colour = "#FF0E1012";
                s.colour2 = "#FF2E4A6A";
            })),
            ("none-georgia-cyan-radial", () => Look(s =>
            {
                s.font = "Georgia";
                s.textColour = "#FF60E0FF";
                s.textShadow = nameof(ShadowLook.None);
                s.gradient = nameof(BoxGradient.Radial);
                s.colour2 = "#FF3A1030";
            })),
            ("seethrough-soft-glow", () => Look(s =>
            {
                s.opacity = 0.3f;
                s.textShadow = nameof(ShadowLook.Soft);
                s.shadowDistance = 0f;
                s.gradient = nameof(BoxGradient.Diagonal);
            })),
            // One part at a time, for what each costs.
            ("only-georgia", () => Look(s => s.font = "Georgia")),
            ("only-colour", () => Look(s => s.textColour = "#FF60E0FF")),
            ("only-hard", () => Look(s => s.textShadow = nameof(ShadowLook.Hard))),
            ("only-soft", () => Look(s => s.textShadow = nameof(ShadowLook.Soft))),
            ("only-vertical", () => Look(s => s.gradient = nameof(BoxGradient.Vertical))),
            ("only-radial", () => Look(s => s.gradient = nameof(BoxGradient.Radial))),
            ("own-times", () => Look(s =>
            {
                s.font = "Arial";
                s.textShadow = nameof(ShadowLook.Hard);
                s.gradient = nameof(BoxGradient.Horizontal);
                // The times box keeps the app's own text and a solid red-brown box of its own.
                s.SetLook(BoxKind.Times, l =>
                {
                    l.font = "";
                    l.textShadow = nameof(ShadowLook.Auto);
                    l.gradient = nameof(BoxGradient.Solid);
                    l.colour = "#FF401810";
                });
            })),
            // The cards (2026-12-19): every box as a card, a see-through card, and one box kept classic among the cards.
            ("cards", () => Look(s => s.look = nameof(BoxLookStyle.Cards))),
            ("cards-seethrough", () => Look(s =>
            {
                s.look = nameof(BoxLookStyle.Cards);
                s.opacity = 0.3f;
            })),
            // The dot matrix chosen for every box (2026-12-19): the numbers in dots, the words and the small figures not.
            ("dots", () => Look(s => s.font = BoxFonts.Dots)),
            ("cards-dots", () => Look(s =>
            {
                s.look = nameof(BoxLookStyle.Cards);
                s.font = BoxFonts.Dots;
            })),
            ("cards-own-times-classic", () => Look(s =>
            {
                s.look = nameof(BoxLookStyle.Cards);
                s.SetLook(BoxKind.Times, l => l.look = nameof(BoxLookStyle.Classic));
            })),
        };

        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var frame = OverlayManager.SampleFrame();
            frame.Screen = OverlayManager.SampleScreen(null);
            var boxes = Preset.Default("looks").Boxes.Concat(Preset.Hud("looks").Boxes)
                              .Where(b => b.KindValue is BoxKind k && k != BoxKind.Delta && k != BoxKind.Speedometer)
                              .GroupBy(b => b.Kind).Select(g => g.First()).ToList();
            var timing = new StringBuilder();
            timing.AppendLine("Average ms per paint over 40 paints (after 3 to warm the kept layers and glyph pictures), " + Environment.ProcessorCount
                              + " logical processors, at a 2560 x 1440 screen's box sizes. HUD = laps + times + position + compass.");
            var saved = BoxPainter.Options;
            try
            {
                foreach (var legacy in new[] { false, true })
                {
                    var options = new BoxOptions();
                    if (legacy) options.lapsLook = options.timesLook = options.positionLook = nameof(HudLook.Legacy);
                    BoxPainter.Options = options;
                    foreach (var (name, make) in Looks)
                    {
                        var style = make();
                        var tag = name + (legacy ? "-legacy" : "");
                        foreach (var bright in new[] { false, true })
                        {
                            var all = Sheet(boxes, frame, style, bright);
                            all.Save(Path.Combine(folder, "looks-" + tag + (bright ? "-bright" : "") + ".png"), ImageFormat.Png);
                            all.Dispose();
                        }
                        timing.Append(tag.PadRight(34));
                        var hud = 0.0;
                        foreach (var b in boxes)
                        {
                            var kind = b.KindValue!.Value;
                            var ms = Time(kind, At(b).Size, frame, style);
                            if (kind == BoxKind.Laps || kind == BoxKind.Times || kind == BoxKind.Position || kind == BoxKind.Compass) hud += ms;
                            timing.Append("  ").Append(kind).Append(' ').Append(ms.ToString("0.000", CultureInfo.InvariantCulture));
                        }
                        timing.Append("  | HUD ").Append(hud.ToString("0.000", CultureInfo.InvariantCulture)).AppendLine(" ms");
                    }
                    // A typeface the PC does not have draws the app's own, pixel for pixel: each box drawn twice in a row.
                    var differ = new List<string>();
                    foreach (var b in boxes)
                    {
                        var kind = b.KindValue!.Value;
                        using (var plain = Box(kind, At(b).Size, frame, Looks[0].style()))
                        using (var missing = Box(kind, At(b).Size, frame, Looks[1].style()))
                            if (!Same(plain, missing)) differ.Add(kind.ToString());
                    }
                    timing.AppendLine("missing font = app's own" + (legacy ? " (game-like HUD)" : "") + ": "
                                      + (differ.Count == 0 ? "yes, every box identical" : "NO, these differ: " + string.Join(", ", differ)));
                }
                BoxPainter.Options = new BoxOptions { driftLook = nameof(DriftLook.Minimal) };
                DriftFade(folder, frame, timing);
            }
            finally
            {
                BoxPainter.Options = saved;
            }
            File.WriteAllText(Path.Combine(folder, "looks-timing.txt"), timing.ToString());
        }

        /// <summary>
        /// <c>--preview-pads &lt;folder&gt; cards [kinds]</c> (2026-12-19): each box as a card, in Portuguese and in English, at
        /// the demo's size at 100%, at that times 0.62 and 1.5, at its own place's size at 1440p, tall and wide, over a dark and a
        /// bright scene (card-&lt;kind&gt;-pt.png, -en.png); with the dot matrix chosen in the last row. Never a window.
        /// </summary>
        public static void Cards(string folder, string[] kinds)
        {
            Directory.CreateDirectory(folder);
            // The race HUD in the moments the sample has not (2026-12-19, HudLookChecks.cs).
            if (kinds.Contains("HudStates"))
            {
                HudLookChecks.Run(folder);
                return;
            }
            var demo = new Dictionary<BoxKind, Size>
            {
                [BoxKind.Laps] = new Size(150, 118), [BoxKind.Position] = new Size(130, 118), [BoxKind.Times] = new Size(210, 118),
                [BoxKind.HudStrip] = new Size(514, 118), [BoxKind.Races] = new Size(380, 470), [BoxKind.Car] = new Size(380, 120),
                [BoxKind.Tunes] = new Size(560, 246), [BoxKind.CarNotes] = new Size(420, 240), [BoxKind.Radar] = new Size(250, 300),
                [BoxKind.Tyres] = new Size(330, 300), [BoxKind.Slip] = new Size(340, 300), [BoxKind.Compass] = new Size(340, 66),
                [BoxKind.Inputs] = new Size(420, 130), [BoxKind.Drift] = new Size(440, 150), [BoxKind.GForce] = new Size(260, 260),
                [BoxKind.Suspension] = new Size(280, 240),
            };
            var savedOptions = BoxPainter.Options;
            var language = T.Portuguese;
            try
            {
                BoxPainter.Options = new BoxOptions();
                foreach (var portuguese in new[] { true, false })
                {
                    T.Use(portuguese ? "pt" : "en");
                    var frame = OverlayManager.SampleFrame();
                    frame.Screen = OverlayManager.SampleScreen(null);
                    frame.Races = Screens.RacesWatch.Sample(RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json")).Routes, BoxPainter.Options);
                    foreach (var pair in demo)
                    {
                        if (kinds.Length > 0 && !kinds.Contains(pair.Key.ToString())) continue;
                        CardSheet(Path.Combine(folder, "card-" + pair.Key + (portuguese ? "-pt" : "-en") + ".png"), pair.Key, pair.Value, frame);
                    }
                    // The car's cards in every state they can be in (CarCardChecks.cs).
                    CarCardChecks.Run(folder, kinds, frame, portuguese ? "-pt" : "-en");
                }
                T.Use("pt");
                // The races' formats, states and options (LookChecks.Races.cs).
                if (kinds.Contains(nameof(BoxKind.Races))) RacesStates(folder);
            }
            finally
            {
                T.Use(language ? "pt" : "en");
                BoxPainter.Options = savedOptions;
            }
        }

        private static void CardSheet(string file, BoxKind kind, Size demo, Frame frame)
        {
            Size Times(float k) => new Size((int)(demo.Width * k), (int)(demo.Height * k));
            var sizes = new[] { demo, At(Preset.Placement(kind)).Size, Times(1.5f), Times(0.62f), new Size(demo.Width * 3 / 4, demo.Height * 3 / 2), new Size(demo.Width * 3 / 2, demo.Height * 3 / 4) };
            const int gap = 20;
            var height = sizes.Max(s => s.Height) + gap * 2;
            var styles = new[]
            {
                Look(s => { s.look = nameof(BoxLookStyle.Cards); s.opacity = 1f; }),
                Look(s => { s.look = nameof(BoxLookStyle.Cards); s.opacity = 0.35f; }),
                Look(s => { s.look = nameof(BoxLookStyle.Cards); s.opacity = 1f; s.font = BoxFonts.Dots; }),
                // The title at 60% of its size (2026-12-21, the owner: the titles too big), as a card and in the classic look.
                Look(s => { s.look = nameof(BoxLookStyle.Cards); s.opacity = 1f; s.SetTitleSize(kind, 0.6f); }),
                Look(s => { s.look = nameof(BoxLookStyle.Classic); s.opacity = 1f; s.SetTitleSize(kind, 0.6f); }),
            };
            using (var all = new Bitmap(sizes.Sum(s => s.Width + gap) + gap, height * styles.Length, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(all))
                    for (var row = 0; row < styles.Length; row++)
                    {
                        var area = new Rectangle(0, row * height, all.Width, height);
                        if (row == 1) DeltaBarPainter.Scene(g, area, night: false);
                        else
                            using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f)) g.FillRectangle(sky, area);
                        var x = gap;
                        foreach (var size in sizes)
                        {
                            using (var box = Box(kind, size, frame, styles[row])) g.DrawImage(box, x, area.Top + gap, size.Width, size.Height);
                            x += size.Width + gap;
                        }
                    }
                all.Save(file, ImageFormat.Png);
            }
        }

        private static Rectangle At(BoxPlacement b) => new Rectangle((int)(b.X * Screen.Width), (int)(b.Y * Screen.Height), (int)(b.Width * Screen.Width), (int)(b.Height * Screen.Height));

        /// <summary>The boxes side by side in rows (not where the presets put them, where some lie on others), at their sizes.</summary>
        private static Bitmap Sheet(List<BoxPlacement> boxes, Frame frame, BoxStyle style, bool bright)
        {
            const int gap = 24;
            var places = new List<Rectangle>();
            int x = gap, y = gap, row = 0;
            foreach (var b in boxes)
            {
                var size = At(b).Size;
                if (x + size.Width + gap > Screen.Width && x > gap)
                {
                    x = gap;
                    y += row + gap;
                    row = 0;
                }
                places.Add(new Rectangle(new Point(x, y), size));
                x += size.Width + gap;
                row = Math.Max(row, size.Height);
            }
            var all = new Bitmap(Screen.Width, y + row + gap, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(all))
            {
                var area = new Rectangle(Point.Empty, all.Size);
                if (bright) DeltaBarPainter.Scene(g, area, night: false);
                else
                    using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                        g.FillRectangle(sky, area);
                for (var i = 0; i < boxes.Count; i++)
                    using (var box = Box(boxes[i].KindValue!.Value, places[i].Size, frame, style)) g.DrawImage(box, places[i].Location);
            }
            return all;
        }

        /// <summary>
        /// The Minimal drift box as a drift ends (the review of 2026-12-15): held, then fading out, in the app's look and three
        /// of the player's (a row each). The number keeps the look's colour and shadow to the end, and the box's gradient is
        /// laid on fainter, not made again for every shade. Then what every picture of a whole fade costs with the radial one.
        /// </summary>
        private static void DriftFade(string folder, Frame frame, StringBuilder timing)
        {
            var size = new Size(300, 170);
            var moments = new[] { 0.2f, 0.6f, 0.9f, 1.15f, 1.35f };
            var rows = new[] { 0, 2, 3, 4 };
            DriftReading At(float sinceEnd) => new DriftReading
            {
                Angle = 34f, Valid = true, Drifting = false, Side = 1, Peak = 41f, PeakSide = 1, DriftSeconds = 2.4f, SinceEnd = sinceEnd,
                Show = DriftShow.Drifting,
            };
            var kept = frame.Drift;
            try
            {
                using (var sheet = new Bitmap(size.Width * moments.Length, size.Height * rows.Length, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(sheet))
                    {
                        var area = new Rectangle(Point.Empty, sheet.Size);
                        using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f))
                            g.FillRectangle(sky, area);
                        for (var row = 0; row < rows.Length; row++)
                        {
                            var style = Looks[rows[row]].style();
                            for (var col = 0; col < moments.Length; col++)
                            {
                                frame.Drift = At(moments[col]);
                                using (var box = Box(BoxKind.Drift, size, frame, style)) g.DrawImage(box, col * size.Width, row * size.Height);
                            }
                        }
                    }
                    sheet.Save(Path.Combine(folder, "drift-fade.png"), ImageFormat.Png);
                }
                // A whole fade at the overlays' pace (a picture every 31 ms), with the radial gradient, against the box held.
                var radial = Looks[4].style();
                using (var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                using (var g = Graphics.FromImage(box))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    var r = new Rectangle(Point.Empty, size);
                    frame.Drift = At(0.2f);
                    BoxPainter.Paint(BoxKind.Drift, g, r, frame, radial);
                    var held = Stopwatch.StartNew();
                    for (var i = 0; i < 40; i++) BoxPainter.Paint(BoxKind.Drift, g, r, frame, radial);
                    var heldMs = held.Elapsed.TotalMilliseconds / 40;
                    var fading = Stopwatch.StartNew();
                    var pictures = 0;
                    for (var t = 0.35f; t < DriftTracker.ShowAfterSeconds; t += 0.031f, pictures++)
                    {
                        frame.Drift = At(t);
                        BoxPainter.Paint(BoxKind.Drift, g, r, frame, radial);
                    }
                    timing.AppendLine("drift fade, Minimal, radial gradient: held " + heldMs.ToString("0.000", CultureInfo.InvariantCulture) + " ms a picture, fading "
                                      + (fading.Elapsed.TotalMilliseconds / Math.Max(1, pictures)).ToString("0.000", CultureInfo.InvariantCulture) + " ms a picture over "
                                      + pictures + " pictures");
                }
            }
            finally
            {
                frame.Drift = kept;
            }
        }

        internal static Bitmap Box(BoxKind kind, Size size, Frame frame, BoxStyle style)
        {
            var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(box))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                BoxPainter.Paint(kind, g, new Rectangle(Point.Empty, size), frame, style);
            }
            return box;
        }

        internal static double Time(BoxKind kind, Size size, Frame frame, BoxStyle style)
        {
            using (var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(box))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var r = new Rectangle(Point.Empty, size);
                for (var i = 0; i < 3; i++)
                {
                    g.Clear(Color.Transparent);
                    BoxPainter.Paint(kind, g, r, frame, style);
                }
                var watch = Stopwatch.StartNew();
                const int paints = 40;
                for (var i = 0; i < paints; i++)
                {
                    g.Clear(Color.Transparent);
                    BoxPainter.Paint(kind, g, r, frame, style);
                }
                return watch.Elapsed.TotalMilliseconds / paints;
            }
        }

        private static bool Same(Bitmap a, Bitmap b)
        {
            if (a.Size != b.Size) return false;
            var rect = new Rectangle(Point.Empty, a.Size);
            var da = a.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var db = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = Math.Abs(da.Stride) * a.Height;
                var x = new byte[bytes];
                var y = new byte[bytes];
                System.Runtime.InteropServices.Marshal.Copy(da.Scan0, x, 0, bytes);
                System.Runtime.InteropServices.Marshal.Copy(db.Scan0, y, 0, bytes);
                return x.SequenceEqual(y);
            }
            finally
            {
                a.UnlockBits(da);
                b.UnlockBits(db);
            }
        }
    }
}
