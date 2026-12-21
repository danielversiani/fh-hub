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
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// A windowless check of the car's dynamics (2026-12-19), from <c>--preview-pads &lt;folder&gt; dynamics [names]</c>: the tyres,
    /// slip, pedals, drift, G-force, suspension, minimap and controller boxes in every model and in made-up moments, as cards
    /// (dyn-&lt;case&gt;-pt.png, -en.png: opaque, 35% over a bright scene, the dot matrix) and in the classic look
    /// (classic-&lt;case&gt;.png: to compare byte by byte with an older build), and what a paint costs (dynamics-timing.txt).
    /// </summary>
    internal static class DynamicsChecks
    {
        private sealed class Case
        {
            public string Name = "";
            public BoxKind Kind;
            public Size Demo;
            public Action<BoxOptions>? Set;
            public Action<Frame>? Moment;
            public Action<GhostRadarDesign>? Radar;
        }

        private static IEnumerable<Case> Cases()
        {
            Case Of(string name, BoxKind kind, int w, int h, Action<BoxOptions>? set = null, Action<Frame>? moment = null, Action<GhostRadarDesign>? radar = null) =>
                new Case { Name = name, Kind = kind, Demo = new Size(w, h), Set = set, Moment = moment, Radar = radar };

            void Tyres(Frame f, float fl, float fr, float rl, float rr, WheelSet grip)
            {
                f.Packet!.TireTempF = new WheelSet(fl * 1.8f + 32f, fr * 1.8f + 32f, rl * 1.8f + 32f, rr * 1.8f + 32f);
                f.Slip = new SlipState { Grip = grip };
            }
            yield return Of("tyres-mixed", BoxKind.Tyres, 330, 300, null, f => Tyres(f, 78f, 81f, 58f, 124f, new WheelSet(0.5f, 0.62f, 0.9f, 1.3f)));
            yield return Of("tyres-edge", BoxKind.Tyres, 330, 300, null, f => Tyres(f, 59.6f, 59.4f, 104.6f, 119.6f, new WheelSet(0.5f, 0.62f, 0.9f, 0.85f)));
            yield return Of("tyres-ok", BoxKind.Tyres, 330, 300, null, f => Tyres(f, 78f, 81f, 88f, 91f, new WheelSet(0.5f, 0.62f, 0.4f, 0.3f)));
            yield return Of("tyres-grid-cold", BoxKind.Tyres, 330, 300, o => o.tyres = nameof(TyresModel.Grid), f => Tyres(f, 42f, 45f, 38f, 39f, new WheelSet(0.5f, 0.62f, 0.4f, 0.3f)));
            yield return Of("tyres-hot", BoxKind.Tyres, 330, 300, null, f => Tyres(f, 96f, 99f, 111f, 109f, new WheelSet(0.7f, 0.85f, 1.1f, 1.4f)));
            yield return Of("slip-none", BoxKind.Slip, 340, 300);
            foreach (var (name, state) in Slides()) yield return Of("slip-" + name, BoxKind.Slip, 340, 300, null, f => { f.SlipAlert = state; f.LastSlip = state; f.Slip = state; G(f, state.SideG, 0.2f); });
            yield return Of("slip-after", BoxKind.Slip, 340, 300, null, f => { f.SlipAlert = new SlipState(); f.LastSlip = Slides().ElementAt(1).state; });
            void Busy(Frame f)
            {
                // A drive's pedals and steering: never flat for long, a ghost beside them (the sample frame's are straight lines).
                var trace = new InputSample[501];
                for (var i = 0; i < trace.Length; i++)
                {
                    float Wave(double from) => (float)Math.Max(0.0, Math.Min(1.0, 0.5 + 0.9 * Math.Sin(i * 0.045 + from) + 0.12 * Math.Sin(i * 0.31 + from)));
                    trace[i] = new InputSample
                    {
                        T = (uint)(i * 16), Throttle = Wave(0.0), Brake = Wave(3.1) * 0.8f, Steer = (float)Math.Sin(i * 0.033) * 0.6f,
                        GhostThrottle = Wave(0.3), GhostBrake = Wave(3.4) * 0.8f,
                    };
                }
                f.Trace = trace;
            }
            yield return Of("inputs-busy", BoxKind.Inputs, 420, 130, null, Busy);
            yield return Of("inputs-classic-busy", BoxKind.Inputs, 420, 130, o => o.inputs = nameof(InputsModel.Classic), Busy);
            yield return Of("inputs-telemetry", BoxKind.Inputs, 420, 130);
            yield return Of("inputs-classic", BoxKind.Inputs, 420, 130, o => o.inputs = nameof(InputsModel.Classic));
            yield return Of("inputs-wheel", BoxKind.Inputs, 420, 130, o => o.inputs = nameof(InputsModel.Wheel));
            void Angle(Frame f, float angle) => f.Drift = new DriftReading
            {
                Angle = angle, Valid = true, Drifting = true, Side = Math.Sign(angle), Peak = Math.Abs(angle) + 6f, PeakSide = Math.Sign(angle), DriftSeconds = 2f, SinceEnd = 0f,
            };
            yield return Of("drift-ruler", BoxKind.Drift, 440, 150, null, f => Angle(f, 34f));
            yield return Of("drift-left", BoxKind.Drift, 440, 110, o => o.driftReadout = nameof(DriftReadoutPlace.Left), f => Angle(f, -52f));
            yield return Of("drift-above", BoxKind.Drift, 440, 150, o => { o.driftReadout = nameof(DriftReadoutPlace.Above); o.driftReadoutSize = 130; }, f => Angle(f, 71f));
            yield return Of("drift-hidden", BoxKind.Drift, 440, 90, o => { o.driftReadout = nameof(DriftReadoutPlace.Hidden); o.driftPeak = false; }, f => Angle(f, 6f));
            yield return Of("drift-minimal", BoxKind.Drift, 300, 170, o => o.driftLook = nameof(DriftLook.Minimal), f => Angle(f, -34f));
            yield return Of("gforce", BoxKind.GForce, 260, 300, null, f => G(f, 0.9f, -0.5f));
            yield return Of("gforce-limit", BoxKind.GForce, 260, 260, o => o.gforceFelt = false, f => G(f, -1.28f, 0.1f));
            yield return Of("gforce-minimal", BoxKind.GForce, 260, 260, o => o.gforceLook = nameof(GForceLook.Minimal), f => G(f, 0.9f, -0.5f));
            yield return Of("suspension", BoxKind.Suspension, 280, 240);
            yield return Of("suspension-trace", BoxKind.Suspension, 340, 240, o => o.suspensionLook = nameof(SuspensionLook.Trace));
            yield return Of("minimap", BoxKind.Radar, 300, 360, null, null, d => d.model = nameof(RadarModel.Map));
            yield return Of("radar", BoxKind.Radar, 250, 300, null, null, d => d.model = nameof(RadarModel.Close));
            void Pad(Frame f)
            {
                f.Pad = new PadInputs
                {
                    Source = PadSource.Controller, Family = PadFamily.Xbox, LeftX = -0.42f, RightX = 0.3f, RightY = 0.5f, LeftTrigger = 0.2f, RightTrigger = 0.86f,
                    Buttons = PadButtons.South | PadButtons.LeftBumper | PadButtons.Up, HasSticks = true, HasRightStick = true, HasButtons = true, HasGame = true, Gear = 3,
                };
                f.GhostPad = new PadInputs { Source = PadSource.Ghost, LeftX = 0.3f, LeftTrigger = 0.6f, HasSticks = true, HasGame = true, Gear = 4, Buttons = PadButtons.East };
            }
            yield return Of("pad-little", BoxKind.Pad, 410, 245, o => o.padLook = nameof(PadLook.Minimal), f => { Pad(f); f.Pad.LeftX = -0.12f; });
            yield return Of("pad-minimal", BoxKind.Pad, 410, 245, o => o.padLook = nameof(PadLook.Minimal), Pad);
            yield return Of("ghostpad-minimal", BoxKind.GhostPad, 410, 245, o => o.ghostPadLook = nameof(PadLook.Minimal), Pad);
            yield return Of("pad-drawn", BoxKind.Pad, 410, 245, o => { o.padLook = nameof(PadLook.Xbox); o.padBackground = true; }, Pad);
        }

        /// <summary>A G with a trail and records made by hand.</summary>
        private static void G(Frame f, float x, float z)
        {
            var trail = new GPoint[120];
            for (var i = 0; i < trail.Length; i++)
            {
                var t = i / (trail.Length - 1f);
                trail[i] = new GPoint(x * t + 0.2f * (float)Math.Sin(t * 9f) * (1f - t), z * t + 0.5f * (1f - t), (1f - t) * 2f);
            }
            var envelope = new float[GForceTracker.Sectors];
            for (var i = 0; i < envelope.Length; i++) envelope[i] = 1.1f + 0.2f * (float)Math.Abs(Math.Cos(GForceTracker.SectorAngle(i)));
            f.GForce = new GForceReading
            {
                Valid = true, X = x, Z = z, Trail = trail, Right = 1.31f, Left = 1.28f, Accel = 0.84f, Brake = 1.12f, Envelope = envelope, DrivingSeconds = 100f, Limit = 1.31f, Scale = 1.5f,
                Nearness = Math.Min(1f, (float)Math.Sqrt(x * x + z * z) / 1.28f),
            };
        }

        private static IEnumerable<(string name, SlipState state)> Slides()
        {
            yield return ("under", new SlipState { Balance = Balance.Understeer, SpeedLost = 4.4f, Angle = 3f, SideG = 1.1f, Grip = new WheelSet(1.5f, 1.3f, 0.6f, 0.5f) });
            yield return ("over", new SlipState { Balance = Balance.Oversteer, SpeedLost = 1.8f, Angle = -12f, SideG = -1.4f, Grip = new WheelSet(0.4f, 0.5f, 1.25f, 1.45f) });
            yield return ("spin", new SlipState { WheelSpin = true, Angle = 1f, Ratio = new WheelSet(0f, 0f, 1.6f, 2.4f), Grip = new WheelSet(0.3f, 0.3f, 1.2f, 1.9f) });
            yield return ("lock", new SlipState { Lockup = true, Ratio = new WheelSet(-3.4f, -0.4f, 0f, 0f), Grip = new WheelSet(1.6f, 0.9f, 0.4f, 0.4f) });
            yield return ("lock-under", new SlipState
            {
                Lockup = true, Balance = Balance.Understeer, SideG = 0.9f, SpeedLost = 2f, Ratio = new WheelSet(-3.4f, -0.4f, 0f, 0f), Grip = new WheelSet(1.7f, 1.2f, 0.4f, 0.4f),
            });
            yield return ("over-spin", new SlipState { Balance = Balance.Oversteer, WheelSpin = true, SpeedLost = 0f, Angle = 34f, SideG = 0.8f, Grip = new WheelSet(0.4f, 0.5f, 1.6f, 1.8f) });
        }

        private static BoxStyle Style(Action<BoxStyle>? change = null)
        {
            var style = BoxStyle.Standard();
            change?.Invoke(style);
            style.Clean();
            return style;
        }

        public static void Run(string folder, string[] names)
        {
            Directory.CreateDirectory(folder);
            // "classic" alone: only the classic look, so the fonts the cards keep first never change it (to compare with an older build).
            var classicOnly = names.Length == 1 && names[0] == "classic";
            if (classicOnly) names = new string[0];
            var savedOptions = BoxPainter.Options;
            var savedRadar = BoxPainter.Radar;
            var language = T.Portuguese;
            var timing = new StringBuilder("Average ms per paint over 40 paints, after 3 to warm up, at the demo's size and at 1440p's default.\r\n");
            try
            {
                foreach (var portuguese in new[] { true, false })
                {
                    T.Use(portuguese ? "pt" : "en");
                    foreach (var c in Cases())
                    {
                        if (names.Length > 0 && !names.Any(n => c.Name.StartsWith(n, StringComparison.Ordinal))) continue;
                        var options = new BoxOptions();
                        c.Set?.Invoke(options);
                        BoxPainter.Options = options;
                        var radar = new GhostRadarDesign();
                        c.Radar?.Invoke(radar);
                        BoxPainter.Radar = radar;
                        var frame = OverlayManager.SampleFrame();
                        c.Moment?.Invoke(frame);
                        if (!classicOnly) Sheet(Path.Combine(folder, "dyn-" + c.Name + (portuguese ? "-pt" : "-en") + ".png"), c, frame, cards: true);
                        if (!portuguese) continue;
                        Sheet(Path.Combine(folder, "classic-" + c.Name + ".png"), c, frame, cards: false);
                        if (classicOnly) continue;
                        timing.Append(c.Name.PadRight(20));
                        foreach (var cards in new[] { false, true })
                            foreach (var size in new[] { c.Demo, Default(c.Kind) })
                                timing.Append(cards ? "  card " : "  classic ").Append(Time(c.Kind, size, frame, cards).ToString("0.000", CultureInfo.InvariantCulture));
                        timing.Append("\r\n");
                    }
                }
            }
            finally
            {
                T.Use(language ? "pt" : "en");
                BoxPainter.Options = savedOptions;
                BoxPainter.Radar = savedRadar;
            }
            File.WriteAllText(Path.Combine(folder, "dynamics-timing.txt"), timing.ToString());
        }

        private static Size Default(BoxKind kind)
        {
            var b = Preset.Placement(kind);
            return new Size((int)(b.Width * 2560), (int)(b.Height * 1440));
        }

        private static void Sheet(string file, Case c, Frame frame, bool cards)
        {
            var d = c.Demo;
            var own = Default(c.Kind);
            var sizes = new[]
            {
                d, own, new Size(own.Width * 3 / 4, own.Height * 3 / 4), new Size(d.Width * 62 / 100, d.Height * 62 / 100), new Size(d.Width * 3 / 4, d.Height * 3 / 2),
                new Size(d.Width * 3 / 2, d.Height * 3 / 4), new Size(d.Width, d.Height / 2),
            };
            const int gap = 16;
            var height = sizes.Max(s => s.Height) + gap * 2;
            var look = cards ? nameof(BoxLookStyle.Cards) : nameof(BoxLookStyle.Classic);
            var styles = new[]
            {
                Style(s => { s.look = look; s.opacity = 1f; }),
                Style(s => { s.look = look; s.opacity = 0.35f; }),
                Style(s => { s.look = look; s.opacity = 1f; s.font = BoxFonts.Dots; }),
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
                            using (var box = Box(c.Kind, size, frame, styles[row])) g.DrawImage(box, x, area.Top + gap, size.Width, size.Height);
                            x += size.Width + gap;
                        }
                    }
                all.Save(file, ImageFormat.Png);
            }
        }

        private static Bitmap Box(BoxKind kind, Size size, Frame frame, BoxStyle style)
        {
            var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(box)) Paint(kind, g, size, frame, style);
            return box;
        }

        private static void Paint(BoxKind kind, Graphics g, Size size, Frame frame, BoxStyle style)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            BoxPainter.Paint(kind, g, new Rectangle(Point.Empty, size), frame, style);
        }

        private static double Time(BoxKind kind, Size size, Frame frame, bool cards)
        {
            var style = Style(s => s.look = cards ? nameof(BoxLookStyle.Cards) : nameof(BoxLookStyle.Classic));
            using (var box = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(box))
            {
                for (var i = 0; i < 3; i++) Paint(kind, g, size, frame, style);
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < 40; i++)
                {
                    g.Clear(Color.Transparent);
                    Paint(kind, g, size, frame, style);
                }
                return watch.Elapsed.TotalMilliseconds / 40;
            }
        }
    }
}
