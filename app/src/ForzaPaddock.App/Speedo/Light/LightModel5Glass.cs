using System;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.HologramInk;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>How the light inside a dial's glass is painted: where the scale was passed, near the value, or all of it for the shift cue.</summary>
    internal enum HologramGlow { Cold, Hot, Full }

    /// <summary>The holographic panel's still parts, which the model paints once and keeps: smoke, glass, ticks and the light poured in the rings.</summary>
    internal sealed class HologramGlass
    {
        private SKMatrix _base;
        private LightInk _o = new LightInk();
        private double _dx;
        private bool _apart, _clash;

        public void Set(SKMatrix start, LightInk o, double dx, bool apart, bool clash)
        {
            _base = start;
            _o = o;
            _dx = dx;
            _apart = apart;
            _clash = clash;
        }

        /// <summary>Half the panel's width, at its top.</summary>
        public double HalfPanel => _dx - Math.Sqrt((RGlass + 8) * (RGlass + 8) - (Lift - 6) * (Lift - 6));
        /// <summary>The player's shade, for what must not get darker than drawn.</summary>
        public double Dim => Math.Min(1, _o.Shade);
        private Layer? _scratch;

        private Ctx Scratch(Layer like)
        {
            if (_scratch == null) _scratch = new Layer(like.Width, like.Height);
            else if (!_scratch.Fit(like.Width, like.Height)) _scratch.Wipe();
            return _scratch.C;
        }

        /// <summary>Puts the scratch picture on the one it was made for, pixel on pixel.</summary>
        private void Stamp(Ctx c)
        {
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.DrawImage(_scratch!, 0, 0);
            c.Restore();
        }

        /// <summary>The panel's glass: it fades before its edges, and the light pools at the bottom.</summary>
        public void Panel(Ctx c)
        {
            var g = Scratch(c.Target);
            g.Save();
            g.SetTransform(_base);
            PanelShape(g);
            g.Composite = "source-in";
            g.FillStyle = Kit.Rgba(Smoke(_o), (_apart ? .34 : .62) * Dim);
            Everywhere(g);
            g.Composite = "source-atop";
            g.FillStyle = g.CreateLinearGradient(0, Cy + 30, 0, Cy + Lift).Add(0, Kit.Rgba(_o.C1, 0)).Add(.6, Kit.Rgba(_o.C1, .14)).Add(1, Kit.Rgba(_o.C1, .42));
            Everywhere(g);
            g.Restore();
            Stamp(c);
        }

        private static void Everywhere(Ctx g) => g.FillRect(-2 * Wide, -2 * Wide, 5 * Wide, 5 * Wide);

        /// <summary>The panel's shape: sides that follow the circles, fading away above, below and toward the dials.</summary>
        public void PanelShape(Ctx g)
        {
            const double r = RGlass + 14;
            var a = Math.Asin((Lift - 8) / r);
            g.Save();
            g.FilterBlur = 12 * g.PixelsPerUnit;
            g.BeginPath();
            g.Arc(Cx - _dx, Cy, r, -a, a);
            g.Arc(Cx + _dx, Cy, r, Math.PI - a, Math.PI + a);
            g.ClosePath();
            g.FillStyle = SKColors.Black;
            g.Fill();
            g.FilterBlur = 0;
            g.Composite = "destination-in";
            g.FillStyle = g.CreateLinearGradient(0, Cy - Lift, 0, Cy + Lift).Add(0, Black(.15)).Add(.2, Black(.8)).Add(.4, Black(1)).Add(.8, Black(1)).Add(1, Black(.25));
            Everywhere(g);
            var e = HalfPanel;
            g.FillStyle = g.CreateLinearGradient(Cx - e, 0, Cx + e, 0).Add(0, Black(.3)).Add(.3, Black(.85)).Add(.42, Black(1)).Add(.58, Black(1)).Add(.7, Black(.85)).Add(1, Black(.3));
            Everywhere(g);
            g.Restore();
        }

        /// <summary>A bath of light on the ring: a gradient from the middle out times one that goes round with the angle.</summary>
        private void Wash(Ctx c, double r0, double r1, (double p, SKColor colour)[] outward, (double angle, double alpha)[]? round = null, double start = 0)
        {
            var g = Scratch(c.Target);
            g.Save();
            g.SetTransform(c.GetTransform());
            var q = g.CreateRadialGradient(0, 0, r0, 0, 0, r1);
            foreach (var (p, colour) in outward) q.Add(p, colour);
            g.FillStyle = q;
            Ring(g, r1, r0, 0, Tau);
            g.Fill();
            if (round != null)
            {
                q = g.CreateConicGradient(start, 0, 0);
                foreach (var (angle, alpha) in round) q.Add(angle / Tau, Black(alpha));
                g.Composite = "destination-in";
                g.FillStyle = q;
                Everywhere(g);
            }
            g.Restore();
            Stamp(c);
        }

        /// <summary>A dial's still part: smoke, the glass ring and its finest ticks.</summary>
        public void Plate(Ctx c, HologramDial d)
        {
            var o = _o;
            var smoke = Smoke(o);
            double k = .16 + .84 * Dim, red = d.Red ?? 1;
            // In 3D the front glass slides: the smoke ends earlier, so it never shows past it.
            var far = o.D3 ? RGlass - 7 : RGlass;
            c.FillStyle = c.CreateRadialGradient(0, 0, 0, 0, 0, far).Add(0, Kit.Rgba(smoke, .46 * k)).Add(.42, Kit.Rgba(smoke, .46 * k)).Add(.58, Kit.Rgba(smoke, .54 * k))
                .Add(.87, Kit.Rgba(smoke, .54 * k)).Add(.93, Kit.Rgba(smoke, .3 * k)).Add(1, Kit.Rgba(smoke, (o.D3 ? 0 : .12) * k));
            Dot(c, 0, 0, far);
            // The glass: next to nothing at the top, the light pools at the bottom; the lit inner edge gives it thickness.
            c.FillStyle = c.CreateLinearGradient(0, -ROut, 0, ROut).Add(0, Kit.Rgba(o.C1, .06)).Add(.5, Kit.Rgba(o.C1, .08)).Add(.8, Kit.Rgba(o.C1, .1)).Add(1, Kit.Rgba(o.C1, .12));
            Ring(c, ROut, RIn, 0, Tau);
            c.Fill();
            var pool = Deep(o.C1, 1.25);
            Wash(c, RIn, ROut, new[] { (0, Kit.Rgba(Lite(o.C1, .25), .46)), (.22, Kit.Rgba(pool, .24)), (.6, Kit.Rgba(pool, .07)), (1, Kit.Rgba(pool, 0)) },
                 new[] { (0, 0), (.5, .25), (Math.PI / 2, 1), (Math.PI - .5, .25), (Math.PI, 0), (Tau, 0) });
            Wash(c, RIn, ROut, new[] { (0, Kit.Rgba(Lite(o.C1, .25), .3)), (.06, Kit.Rgba(o.C1, .16)), (.35, Kit.Rgba(o.C1, .03)), (.9, Kit.Rgba(o.C1, 0)), (1, Kit.Rgba(Lite(o.C1, .4), .14)) });
            if (red < 1)
            {
                Ring(c, ROut, RIn, Angle(red), Angle(1));
                c.FillStyle = c.CreateRadialGradient(0, 0, RIn, 0, 0, ROut).Add(0, Kit.Rgba(o.Hot, _clash ? .85 : .5)).Add(1, Kit.Rgba(o.Hot, _clash ? .55 : .14));
                c.Fill();
            }
            // A crown of the finest ticks, fading at both ends.
            var ticks = d.Scale.Ticks;
            var n = ticks.Length - 1;
            var per = n > 0 ? Math.Max(1, (int)Kit.Round(150.0 / n)) : 0;
            c.LineWidth = 1;
            for (var i = 0; i < n; i++)
                for (var j = 1; j < per; j++)
                {
                    var p = Kit.Lerp(ticks[i].p, ticks[i + 1].p, j / (double)per);
                    c.StrokeStyle = Kit.Rgba(p >= red ? o.Hot : Lite(o.C1, .3), .26 * Smooth(Math.Min(p, 1 - p), 0, .2));
                    c.BeginPath();
                    Radial(c, Angle(p), ROut - 2, ROut - 13);
                    c.Stroke();
                }
            // A truly dark divider, whatever the landscape behind.
            Carve(c, d);
            Gaps(c, d, 2.6, Kit.Rgba(smoke, .72 * Dim));
        }

        /// <summary>The middle disc: lighter downwards, with a soft veil only behind the number.</summary>
        public void Disc(Ctx c, HologramDial d)
        {
            if (d.Open) return;
            var o = _o;
            if (d.Big != null) Kit.Shade(c, 0, d.Unit != null ? -8 : 0, RDisc, RDisc * .86, .22, o);
            c.FillStyle = c.CreateRadialGradient(0, RDisc * .75, 0, 0, RDisc * .35, RDisc * 1.25).Add(0, Kit.Rgba(o.C1, .3)).Add(.5, Kit.Rgba(o.C1, .13)).Add(1, Kit.Rgba(o.C1, .03));
            Dot(c, 0, 0, RDisc);
            if (d.Art != HologramArt.Target) return;
            c.StrokeStyle = Kit.Rgba(Lite(o.C1, .3), .35);
            c.LineWidth = 1.3;
            c.BeginPath();
            c.Arc(0, 0, RDisc / 2, 0, Tau);
            for (var i = 0; i < 4; i++) Radial(c, i * Math.PI / 2, RDisc * .62, RDisc - 8);
            c.Stroke();
        }

        /// <summary>The spaces between the ring's segments, cut out of every layer that passes over the ring.</summary>
        private static void Gaps(Ctx c, HologramDial d, double width, SKColor colour)
        {
            if (d.Scale.Marks.Length == 0) return;
            c.LineWidth = width;
            c.StrokeStyle = colour;
            c.BeginPath();
            foreach (var m in d.Scale.Marks) Radial(c, Angle(m.p), RIn - 2, ROut + 1);
            c.Stroke();
        }

        public static void Carve(Ctx c, HologramDial d)
        {
            c.Save();
            c.Composite = "destination-out";
            Gaps(c, d, 3.2, Black(.95));
            c.Restore();
        }

        public void PaintGlow(Ctx c, SKColor colour, HologramGlow glow)
        {
            if (glow == HologramGlow.Cold)
            {
                var dim = Deep(colour, 1.5);
                Wash(c, RIn, ROut, new[] { (0, Kit.Rgba(Lite(colour, .25), .5)), (.12, Kit.Rgba(colour, .4)), (.5, Kit.Rgba(dim, .26)), (1, Kit.Rgba(dim, .1)) },
                     new[] { (0, .25), (Sweep * .5, .8), (Sweep, 1), (Tau, .25) }, Start);
                return;
            }
            (double, double)[]? Around(double length, double top) => glow == HologramGlow.Full ? null
                : new[] { (0, 0), (Tau - length, 0), (Tau - length * .55, .42), (Tau - top, 1), (Tau - 1e-4, .86), (Tau, 0) };
            SKColor deep = Deep(colour, 1.7), deepest = Deep(colour, 3);
            // The heat that runs down to the bottom, the body, and the bright core.
            Wash(c, RWarm, RIn, new[] { (0, Kit.Rgba(deepest, 0)), (.5, Kit.Rgba(deepest, .13)), (1, Kit.Rgba(deep, .5)) }, Around(1, .2));
            Wash(c, RIn, ROut, new[] { (0, deep), (.6, Kit.Rgba(deep, .82)), (1, Kit.Rgba(deepest, .5)) }, Around(Ray, .22));
            Wash(c, RIn, ROut, new[] { (0, colour), (.35, Kit.Rgba(colour, .8)), (.8, Kit.Rgba(colour, .12)), (1, Kit.Rgba(colour, 0)) }, Around(.95, .24));
            Wash(c, RIn, ROut, new[] { (0, Kit.Rgba(Lite(colour, .62), .95)), (.16, Kit.Rgba(Lite(colour, .4), .6)), (.45, Kit.Rgba(Lite(colour, .2), 0)), (1, Kit.Rgba(colour, 0)) }, Around(.68, .26));
        }
    }
}
