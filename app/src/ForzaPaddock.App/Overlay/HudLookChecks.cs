using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The race HUD's cards and the strip in the moments the sample drive has not (2026-12-19), from
    /// <c>--preview-pads &lt;folder&gt; cards HudStates</c>: a place won and lost, a flagged lap, a sprint, the grid, no
    /// reference yet, the options turned off, the ring, the player's own colour and typeface; a row each, over a dark and a
    /// bright scene, as a card and in the classic look (hud-states-*.png), and what each box costs (hud-timing.txt). No window.
    /// </summary>
    internal static class HudLookChecks
    {
        private static readonly (BoxKind kind, Size size)[] Boxes =
        {
            (BoxKind.Laps, new Size(150, 118)), (BoxKind.Laps, new Size(307, 94)), (BoxKind.Position, new Size(130, 118)), (BoxKind.Position, new Size(307, 52)),
            (BoxKind.Times, new Size(210, 118)), (BoxKind.Times, new Size(307, 180)), (BoxKind.Compass, new Size(384, 58)), (BoxKind.Compass, new Size(200, 180)),
            (BoxKind.HudStrip, new Size(512, 118)), (BoxKind.HudStrip, new Size(250, 70)), (BoxKind.HudStrip, new Size(300, 190)), (BoxKind.HudStrip, new Size(700, 60)),
        };

        private static readonly (string name, Action<HudReading, BoxOptions> change)[] Moments =
        {
            ("place won, flagged lap, two rows", (h, o) =>
            {
                h.Position = 3;
                h.PositionChange = 1;
                h.PositionChangedRecently = true;
                h.LapRewound = true;
                o.timesRowTarget = o.timesRowTotal = false;
            }),
            ("place lost, lap 12 of 25, one decimal, last lap the best", (h, o) =>
            {
                h.Position = 12;
                h.PositionChange = -10;
                h.PositionChangedRecently = true;
                h.Lap = 12;
                h.TotalLaps = 25;
                h.LastWasEventBest = true;
                o.timesDecimals = 1;
                o.timesRowLast = true;
                o.stripTotal = o.stripLeft = true;
            }),
            ("sprint, the ring", (h, o) =>
            {
                h.Circuit = false;
                h.TotalLaps = null;
                h.Progress = h.RaceProgress = 0.47f;
                h.RaceTime = 341.906f;
                h.Target = 702.118f;
                o.compassModel = nameof(CompassModel.Ring);
            }),
            ("the grid, nothing known yet", (h, o) =>
            {
                h.Lap = 0;
                h.TotalLaps = null;
                h.RemainingMetres = h.Target = h.EventBest = null;
                h.LapTime = h.RaceTime = 0f;
                h.HasHeading = false;
            }),
            ("everything optional off, north", (h, o) =>
            {
                h.Heading = 359.7f;
                o.lapsBar = o.lapsRemaining = o.positionChange = o.compassDegrees = o.stripBest = o.stripDelta = o.timesFlag = false;
                o.timesRowLap = o.timesRowBest = o.timesRowTarget = false;
            }),
        };

        public static void Run(string folder)
        {
            var saved = BoxPainter.Options;
            var looks = new (string name, BoxStyle style, bool bright)[]
            {
                ("card", LookChecks.Look(s => s.look = nameof(BoxLookStyle.Cards)), false),
                ("card-bright", LookChecks.Look(s => { s.look = nameof(BoxLookStyle.Cards); s.opacity = 0.35f; }), true),
                ("card-own", LookChecks.Look(s => { s.look = nameof(BoxLookStyle.Cards); s.font = "Georgia"; s.textColour = "#FF60E0FF"; }), false),
                ("classic", LookChecks.Look(), false),
                ("classic-bright", LookChecks.Look(s => s.opacity = 0.35f), true),
            };
            try
            {
                foreach (var (name, style, bright) in looks) Sheet(Path.Combine(folder, "hud-states-" + name + ".png"), style, bright);
                Timing(Path.Combine(folder, "hud-timing.txt"), looks[0].style, looks[1].style);
                TimesSheets(folder);
            }
            finally
            {
                BoxPainter.Options = saved;
            }
        }

        /// <summary>The times box's sizes in <see cref="TimesSheets"/>: the card demo's, the HUD preset's, a tall one and a wide one.</summary>
        private static readonly Size[] TimesSizes = { new Size(210, 118), new Size(307, 180), new Size(240, 260), new Size(430, 96) };

        /// <summary>A sprint: one run, no laps; the race clock past five minutes, the target near twelve.</summary>
        private static void Sprint(HudReading h)
        {
            h.Circuit = false;
            h.TotalLaps = null;
            h.LastLap = h.EventBest = null;
            h.RaceTime = h.LapTime = 341.906f;
            h.Target = 702.118f;
        }

        /// <summary>The times box's moments: circuits, then sprints with the same options (the owner, 2026-12-20: the box grew giant there).</summary>
        private static readonly (string name, Action<HudReading, BoxOptions> change)[] TimesMoments =
        {
            ("circuit", (h, o) => h.Circuit = true),
            ("sprint, same options", (h, o) => Sprint(h)),
            ("circuit, last lap on, flagged lap", (h, o) =>
            {
                h.Circuit = true;
                h.LapRewound = true;
                o.timesRowLast = true;
            }),
            ("sprint, last lap on", (h, o) =>
            {
                Sprint(h);
                o.timesRowLast = true;
            }),
            ("sprint, only the lap rows asked", (h, o) =>
            {
                Sprint(h);
                o.timesRowTarget = o.timesRowTotal = false;
            }),
            ("sprint, while the boxes are placed (whole background)", (h, o) =>
            {
                Sprint(h);
                BoxPainter.Editing = true;
            }),
        };

        /// <summary>
        /// The times box in circuits and sprints (2026-12-20), in Portuguese and in English, in the app's look, as a card and in the
        /// game's look (hud-times-&lt;look&gt;-&lt;language&gt;.png). A dotted frame marks the box the player sized.
        /// </summary>
        private static void TimesSheets(string folder)
        {
            var looks = new (string name, BoxStyle style, string timesLook)[]
            {
                ("classic", LookChecks.Look(), nameof(HudLook.Paddock)),
                ("cards", LookChecks.Look(s => s.look = nameof(BoxLookStyle.Cards)), nameof(HudLook.Paddock)),
                ("legacy", LookChecks.Look(), nameof(HudLook.Legacy)),
            };
            var portugueseBefore = T.Portuguese;
            try
            {
                foreach (var portuguese in new[] { true, false })
                {
                    T.Use(portuguese ? "pt" : "en");
                    foreach (var (name, style, timesLook) in looks)
                        TimesSheet(Path.Combine(folder, "hud-times-" + name + "-" + (portuguese ? "pt" : "en") + ".png"), style, timesLook);
                }
            }
            finally
            {
                T.Use(portugueseBefore ? "pt" : "en");
            }
        }

        private static void TimesSheet(string file, BoxStyle style, string timesLook)
        {
            const int gap = 16, caption = 18;
            var width = gap;
            var tallest = 0;
            foreach (var size in TimesSizes)
            {
                width += size.Width + gap;
                tallest = Math.Max(tallest, size.Height);
            }
            var band = caption + tallest + gap;
            using (var all = new Bitmap(width, gap + band * TimesMoments.Length, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(all))
                using (var words = new Font("Segoe UI", 9f))
                using (var outline = new Pen(Color.FromArgb(160, 255, 255, 255), 1f) { DashStyle = DashStyle.Dot })
                {
                    var area = new Rectangle(0, 0, all.Width, all.Height);
                    using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f)) g.FillRectangle(sky, area);
                    for (var i = 0; i < TimesMoments.Length; i++)
                    {
                        var change = TimesMoments[i].change;
                        var frame = Moment((h, o) =>
                        {
                            change(h, o);
                            o.timesLook = timesLook;
                        });
                        var y = gap + i * band;
                        g.DrawString(TimesMoments[i].name, words, Brushes.White, gap, y);
                        var x = gap;
                        try
                        {
                            foreach (var size in TimesSizes)
                            {
                                using (var box = LookChecks.Box(BoxKind.Times, size, frame, style))
                                    g.DrawImage(box, x, y + caption, size.Width, size.Height);
                                g.DrawRectangle(outline, x - 1, y + caption - 1, size.Width + 1, size.Height + 1);
                                x += size.Width + gap;
                            }
                        }
                        finally
                        {
                            // A moment may draw the boxes as while they are placed.
                            BoxPainter.Editing = false;
                        }
                    }
                }
                all.Save(file, ImageFormat.Png);
            }
        }

        private static Frame Moment(Action<HudReading, BoxOptions> change)
        {
            var frame = OverlayManager.SampleFrame();
            frame.Hud = frame.Hud.Clone();
            var options = new BoxOptions();
            change(frame.Hud, options);
            // No reference yet: the strip's delta is a dash.
            if (frame.Hud.Target == null) frame.Delta = new DeltaState();
            BoxPainter.Options = options;
            return frame;
        }

        private static void Sheet(string file, BoxStyle style, bool bright)
        {
            const int gap = 16;
            var places = new List<Rectangle>();
            int x = gap, y = gap, row = 0;
            foreach (var (_, size) in Boxes)
            {
                if (x + size.Width + gap > 1500)
                {
                    x = gap;
                    y += row + gap;
                    row = 0;
                }
                places.Add(new Rectangle(x, y, size.Width, size.Height));
                x += size.Width + gap;
                row = Math.Max(row, size.Height);
            }
            var height = y + row + gap * 2;
            using (var all = new Bitmap(1500, height * Moments.Length, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(all))
                    for (var i = 0; i < Moments.Length; i++)
                    {
                        var area = new Rectangle(0, i * height, all.Width, height - gap);
                        if (bright) DeltaBarPainter.Scene(g, area, night: false);
                        else
                            using (var sky = new LinearGradientBrush(area, Color.FromArgb(70, 95, 120), Color.FromArgb(40, 45, 40), 90f)) g.FillRectangle(sky, area);
                        var frame = Moment(Moments[i].change);
                        for (var n = 0; n < Boxes.Length; n++)
                            using (var box = LookChecks.Box(Boxes[n].kind, Boxes[n].size, frame, style))
                                g.DrawImage(box, places[n].X, area.Top + places[n].Y, places[n].Width, places[n].Height);
                    }
                all.Save(file, ImageFormat.Png);
            }
        }

        private static void Timing(string file, BoxStyle opaque, BoxStyle clear)
        {
            var text = new StringBuilder("Average ms per paint over 40 paints as a card: opaque, then see-through over a bright scene.").AppendLine();
            foreach (var (name, change) in Moments)
            {
                var frame = Moment(change);
                text.AppendLine(name);
                foreach (var (kind, size) in Boxes)
                    text.Append("  ").Append((kind + " " + size.Width + "x" + size.Height).PadRight(20))
                        .Append(LookChecks.Time(kind, size, frame, opaque).ToString("0.000", CultureInfo.InvariantCulture)).Append("  ")
                        .AppendLine(LookChecks.Time(kind, size, frame, clear).ToString("0.000", CultureInfo.InvariantCulture));
            }
            File.WriteAllText(file, text.ToString());
        }
    }
}
