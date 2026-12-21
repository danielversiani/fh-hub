using System;
using System.Linq;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Made-up roads behind a speedometer, seen from behind the car, to judge how it reads over the game (the mock-up's
    /// scene.js): drawn by the app, nothing from the game.
    /// </summary>
    internal sealed class LightScene
    {
        public string Key = "", Pt = "", En = "", Far = "", Near = "", Line = "", Body = "", Glass = "", Sun = "";
        public string[] Sky = new string[0], Road = new string[0];

        public string Name => Kit.Say(Pt, En);

        public static readonly LightScene[] All =
        {
            new LightScene { Key = "poente", Pt = "Fim de tarde", En = "Dusk", Sky = new[] { "#14162a", "#2b2440", "#6b3a4c", "#c8683f", "#f0a05a" }, Far = "#2a2033", Near = "#17141d", Road = new[] { "#3a2f36", "#141317" }, Line = "#cdb9a4", Body = "#2a2c34", Glass = "#15131c", Sun = "#ffb469" },
            new LightScene { Key = "noite", Pt = "Asfalto à noite", En = "Road at night", Sky = new[] { "#0a1020", "#2b3350" }, Far = "#161d31", Near = "#10151f", Road = new[] { "#262a30", "#15181c" }, Line = "#d9d5c4", Body = "#7d1f24", Glass = "#0c1118" },
            new LightScene { Key = "dia", Pt = "Dia claro", En = "Bright day", Sky = new[] { "#5f9fdd", "#e9f3fa" }, Far = "#8fa9b8", Near = "#6d8a4c", Road = new[] { "#8b8d8f", "#5e6164" }, Line = "#ffffff", Body = "#1f5fae", Glass = "#1d2a36" },
            new LightScene { Key = "neve", Pt = "Neve", En = "Snow", Sky = new[] { "#c9d9e6", "#f7fafc" }, Far = "#d5e0e9", Near = "#f3f6f8", Road = new[] { "#dfe6eb", "#c3ccd3" }, Line = "#aab6bf", Body = "#c63a2d", Glass = "#22303b" },
            new LightScene { Key = "terra", Pt = "Terra", En = "Dirt", Sky = new[] { "#e2a868", "#f7e2bf" }, Far = "#b98a5b", Near = "#8f6a3d", Road = new[] { "#b88d5a", "#8a6238" }, Line = "#c9a473", Body = "#e9e6df", Glass = "#26292b" },
        };

        public static LightScene Of(string key) => All.FirstOrDefault(s => s.Key == key) ?? All[0];

        /// <summary>Paints the whole screen of the game, w by h units.</summary>
        public void Paint(Ctx c, double w, double h)
        {
            SKColor Dark(string x, double a) => Kit.Mix(x, SKColors.Black, a);
            SKColor Lite(string x, double a) => Kit.Mix(x, SKColors.White, a);
            var hz = h * .43;
            Gradient Grad(double y0, double y1, params SKColor[] l)
            {
                var q = c.CreateLinearGradient(0, y0, 0, y1);
                for (var i = 0; i < l.Length; i++) q.Add(i / (double)(l.Length - 1), l[i]);
                return q;
            }
            void Glow(double gx, double gy, double rx, double ry, double a)
            {
                c.Save();
                c.Translate(gx, gy);
                c.Scale(1, ry / rx);
                c.FillStyle = c.CreateRadialGradient(0, 0, 0, 0, 0, rx).Add(0, Kit.Rgba(Sun, a)).Add(.4, Kit.Rgba(Sun, a * .35)).Add(1, Kit.Rgba(Sun, 0));
                c.FillRect(-rx, -rx, rx * 2, rx * 2);
                c.Restore();
            }
            c.Save();
            c.FillStyle = Grad(0, hz, Sky.Select(Kit.Hex).ToArray());
            c.FillRect(0, 0, w, hz + 2);
            if (Sun.Length > 0) Glow(w * .56, hz, w * .34, h * .3, .75);
            c.FillStyle = Far;
            c.BeginPath();
            c.MoveTo(0, hz);
            for (var i = 0; i <= 60; i++) c.LineTo(i / 60.0 * w, hz - h * (.05 + .075 * Math.Abs(Math.Sin(i * .21 + 1)) + .02 * Math.Sin(i * .9)));
            c.LineTo(w, hz + 2);
            c.Fill();
            c.FillStyle = Grad(hz, h, Kit.Hex(Near), Dark(Near, .25));
            c.FillRect(0, hz, w, h - hz);
            void Strip(double x0, double x1, Style f)
            {
                c.FillStyle = f;
                c.BeginPath();
                c.MoveTo(w * .5 + w * x0 * .05, hz);
                c.LineTo(w * .5 + w * x1 * .05, hz);
                c.LineTo(w * .5 + w * x1, h);
                c.LineTo(w * .5 + w * x0, h);
                c.Fill();
            }
            Strip(-.62, .62, Grad(hz, h, Kit.Hex(Road[0]), Kit.Hex(Road[1])));
            Strip(-.6, -.585, Line);
            Strip(.585, .6, Line);
            for (var i = 0; i < 9; i++)
            {
                double a = Math.Pow(i / 9.0, 2.2), b = Math.Pow((i + .42) / 9, 2.2);
                double Y(double q) => hz + (h - hz) * q;
                double Half(double q) => w * (.0006 + .006 * q);
                double X(double q) => w * .5 - w * (.0105 + .2 * q) * .9;
                c.FillStyle = Line;
                c.GlobalAlpha = .75;
                c.BeginPath();
                c.MoveTo(X(a) - Half(a), Y(a));
                c.LineTo(X(a) + Half(a), Y(a));
                c.LineTo(X(b) + Half(b), Y(b));
                c.LineTo(X(b) - Half(b), Y(b));
                c.Fill();
                c.GlobalAlpha = 1;
            }
            if (Sun.Length > 0)
            {
                c.Save();
                c.BeginPath();
                c.Rect(0, hz, w, h);
                c.Clip();
                c.Composite = "lighter";
                Glow(w * .53, hz, w * .16, h * .42, .3);
                c.Restore();
            }

            // The car.
            double u = h * .30, x = w * .5, y = h * .885;
            void Block(double bx, double by, double bw, double bh, params double[] r)
            {
                c.BeginPath();
                c.RoundRect(x + bx * u, y + by * u, bw * u, bh * u, r.Select(v => v * u).ToArray());
                c.Fill();
            }
            void Roof()
            {
                c.BeginPath();
                c.MoveTo(x - u * .78, y - u * .55);
                c.BezierCurveTo(x - u * .62, y - u * .74, x - u * .56, y - u * 1.06, x - u * .4, y - u * 1.1);
                c.LineTo(x + u * .4, y - u * 1.1);
                c.BezierCurveTo(x + u * .56, y - u * 1.06, x + u * .62, y - u * .74, x + u * .78, y - u * .55);
            }
            c.FillStyle = SKColors.Black.WithAlpha(115);
            c.BeginPath();
            c.Ellipse(x, y + u * .04, u * .98, u * .1, 0, 0, 7);
            c.Fill();
            c.FillStyle = "#0b0c0e";
            Block(-.8, -.34, .3, .4, .07);
            Block(.5, -.34, .3, .4, .07);
            c.FillStyle = Grad(y - u * 1.1, y - u * .5, Lite(Body, .22), Dark(Body, .2));
            Roof();
            c.Fill();
            c.FillStyle = Grad(y - u * 1.04, y - u * .68, Lite(Glass, .22), Kit.Hex(Glass));
            c.BeginPath();
            c.MoveTo(x - u * .57, y - u * .69);
            c.LineTo(x - u * .41, y - u * 1.03);
            c.LineTo(x + u * .41, y - u * 1.03);
            c.LineTo(x + u * .57, y - u * .69);
            c.Fill();
            c.FillStyle = Grad(y - u * .66, y - u * .08, Lite(Body, .12), Dark(Body, .45));
            Block(-.86, -.65, 1.72, .56, .16, .16, .1, .1);
            c.FillStyle = "#ff3b2e";
            Block(-.78, -.53, .4, .085, .03);
            Block(.38, -.53, .4, .085, .03);
            c.FillStyle = "#101214";
            Block(-.6, -.23, 1.2, .16, .04);
            c.FillStyle = "#d9dcd9";
            Block(-.17, -.42, .34, .12, .02);
            c.FillStyle = Dark(Body, .3);
            Block(-.72, -.75, 1.44, .05, .02);
            if (Sun.Length > 0)
            {
                // The low sun draws a thread of light on the roof and the shoulders.
                c.StrokeStyle = c.CreateLinearGradient(x - u, 0, x + u, 0).Add(0, Kit.Rgba(Sun, 0)).Add(.5, Kit.Rgba(Sun, .55)).Add(.8, Kit.Rgba(Sun, .9)).Add(1, Kit.Rgba(Sun, 0));
                c.LineWidth = Math.Max(1, u * .012);
                Roof();
                c.Stroke();
            }
            c.Restore();
        }
    }
}
