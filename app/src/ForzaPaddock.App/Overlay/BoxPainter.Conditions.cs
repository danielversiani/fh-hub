using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.Core.Races;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// A race's season, weather and time of day as small icons with their words (the owner, 2026-12-19: "se vai ter chuva,
    /// neblina, etc... o jogo usa icones pra essas coisas"). The icons are the app's own simple shapes, on a grid of 24; the
    /// game's are never copied. Seasons are filled and in colour, the weather in lines, and the time of day is where the sun
    /// is over the horizon, or a moon (the agent's suggestions).
    /// </summary>
    internal static partial class BoxPainter
    {
        private static readonly Color SunYellow = Color.FromArgb(0xf0, 0xe4, 0x42);
        private static readonly Color RainBlue = Color.FromArgb(0x9e, 0xcb, 0xff);
        private static readonly Color LeafOrange = Color.FromArgb(0xe8, 0x74, 0x2a);
        private static readonly Color BlossomPink = Color.FromArgb(0xf2, 0xa0, 0xc4);
        private static readonly Color SkyGrey = Color.FromArgb(0xd6, 0xd1, 0xc9);

        /// <summary>
        /// The conditions on one line: an icon before each word, or (<paramref name="joined"/>, the demo's rows) the icons and
        /// then the words. Too narrow, the time of day loses its word first, then all do: the icons always show.
        /// </summary>
        private static void ConditionsLine(Graphics g, RaceConditions c, float x, float y, float width, Font font, Color colour, bool faded, bool joined = false)
        {
            var height = font.GetHeight(g);
            var icon = (float)Math.Round(height * 0.88f);
            var season = c.Season.HasValue ? T.Get("races.season." + c.Season) : "";
            var weather = c.Weather.HasValue ? T.Get("races.weather." + c.Weather) : "";
            var time = c.Time.HasValue ? T.Get("races.time." + c.Time) : "";
            // "Fim de tarde" is the afternoon where there is no room for it: its icon still says which part.
            var shorter = c.Time == RaceTime.EarlyAfternoon || c.Time == RaceTime.LateAfternoon ? T.Get("races.time." + RaceTime.Afternoon) : time;
            var count = (c.Season.HasValue ? 1 : 0) + (c.Weather.HasValue ? 1 : 0) + (c.Time.HasValue ? 1 : 0);
            var top = y + (height - icon) / 2f;
            var near = icon * 0.26f;

            if (joined)
            {
                var at = x + ConditionsIcons(g, c, x, y, font, faded) + near * 0.6f;
                var words = Join(season, weather, time);
                if (WordsWidth(g, words, font) > x + width - at) words = Join(season, weather, shorter);
                if (WordsWidth(g, words, font) > x + width - at) words = Join(season, weather, "");
                if (WordsWidth(g, words, font) <= x + width - at) OneLine(g, words, font, colour, at, y, x + width - at);
                return;
            }

            var far = icon * 0.65f;
            float Wide(string word) => word.Length > 0 ? near + WordsWidth(g, word, font) + 1f : 0f;
            float All() => count * icon + (count - 1) * far + Wide(season) + Wide(weather) + Wide(time);
            if (All() > width) far = icon * 0.42f;
            if (All() > width) time = shorter;
            if (All() > width) time = "";
            if (All() > width) season = weather = "";
            void Part(Action<float> draw, string word)
            {
                draw(x);
                x += icon;
                if (word.Length > 0) OneLine(g, word, font, colour, x + near, y, Wide(word) + 2f);
                x += Wide(word) + far;
            }
            if (c.Season.HasValue) Part(left => SeasonIcon(g, c.Season.Value, left, top, icon, faded), season);
            if (c.Weather.HasValue) Part(left => WeatherIcon(g, c.Weather.Value, left, top, icon, faded), weather);
            if (c.Time.HasValue) Part(left => TimeIcon(g, c.Time.Value, left, top, icon, faded), time);
        }

        /// <summary>The icons alone, near each other; returns the width they take with the air after the last.</summary>
        private static float ConditionsIcons(Graphics g, RaceConditions c, float x, float y, Font font, bool faded)
        {
            var height = font.GetHeight(g);
            var icon = (float)Math.Round(height * 0.88f);
            var top = y + (height - icon) / 2f;
            var at = x;
            void Put(Action<float> draw)
            {
                draw(at);
                at += icon + icon * 0.26f;
            }
            if (c.Season.HasValue) Put(left => SeasonIcon(g, c.Season.Value, left, top, icon, faded));
            if (c.Weather.HasValue) Put(left => WeatherIcon(g, c.Weather.Value, left, top, icon, faded));
            if (c.Time.HasValue) Put(left => TimeIcon(g, c.Time.Value, left, top, icon, faded));
            return at - x;
        }

        private static float ConditionsIconsWidth(Graphics g, RaceConditions c, Font font) =>
            ((c.Season.HasValue ? 1 : 0) + (c.Weather.HasValue ? 1 : 0) + (c.Time.HasValue ? 1 : 0)) * (float)Math.Round(font.GetHeight(g) * 0.88f) * 1.26f;

        /// <summary>The width the joined form takes with every word whole.</summary>
        private static float ConditionsWidth(Graphics g, RaceConditions c, Font font)
        {
            var icon = (float)Math.Round(font.GetHeight(g) * 0.88f);
            var count = (c.Season.HasValue ? 1 : 0) + (c.Weather.HasValue ? 1 : 0) + (c.Time.HasValue ? 1 : 0);
            return count * icon * 1.26f + icon * 0.16f + 1f + WordsWidth(g, Join(c.Season.HasValue ? T.Get("races.season." + c.Season) : "",
                c.Weather.HasValue ? T.Get("races.weather." + c.Weather) : "", c.Time.HasValue ? T.Get("races.time." + c.Time) : ""), font);
        }

        private static string Join(string a, string b, string c)
        {
            var text = a;
            if (b.Length > 0) text += (text.Length > 0 ? " · " : "") + b;
            if (c.Length > 0) text += (text.Length > 0 ? " · " : "") + c;
            return text;
        }

        // ---- The icons, on a grid of 24 ----

        /// <summary>Draws on the grid of 24 at a place and size; over a light or missing box, a dark copy a little wider first.</summary>
        private struct IconGrid
        {
            private readonly Graphics _g;
            private readonly float _x, _y, _k;
            private readonly bool _faded, _dark;

            public IconGrid(Graphics g, float x, float y, float size, bool faded, bool dark)
            {
                _g = g;
                _x = x;
                _y = y;
                _k = size / 24f;
                _faded = faded;
                _dark = dark;
            }

            private PointF P(float x, float y) => new PointF(_x + x * _k, _y + y * _k);
            private RectangleF R(float cx, float cy, float radius) => new RectangleF(_x + (cx - radius) * _k, _y + (cy - radius) * _k, radius * 2f * _k, radius * 2f * _k);
            private Color Of(Color c) => _faded ? Color.FromArgb(150, c) : c;

            private void Stroke(Color colour, float width, Action<Graphics, Pen> draw)
            {
                var w = Math.Max(1.15f, width * _k);
                if (_dark)
                    using (var pen = new Pen(Color.FromArgb(105, 0, 0, 0), w + 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) draw(_g, pen);
                using (var pen = new Pen(Of(colour), w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) draw(_g, pen);
            }

            /// <summary>Lines, four numbers each (from x, y to x, y).</summary>
            public void Lines(Color colour, float width, params float[] ends)
            {
                var path = new GraphicsPath();
                for (var i = 0; i + 3 < ends.Length; i += 4)
                {
                    path.StartFigure();
                    path.AddLine(P(ends[i], ends[i + 1]), P(ends[i + 2], ends[i + 3]));
                }
                using (path) Stroke(colour, width, (g, pen) => g.DrawPath(pen, path));
            }

            public void Arc(Color colour, float width, float cx, float cy, float radius, float from, float sweep)
            {
                var r = R(cx, cy, radius);
                Stroke(colour, width, (g, pen) => g.DrawArc(pen, r, from, sweep));
            }

            public void Disc(Color colour, float cx, float cy, float radius)
            {
                if (_dark)
                    using (var b = new SolidBrush(Color.FromArgb(105, 0, 0, 0))) _g.FillEllipse(b, RectangleF.Inflate(R(cx, cy, radius), 0.8f, 0.8f));
                using (var b = new SolidBrush(Of(colour))) _g.FillEllipse(b, R(cx, cy, radius));
            }

            /// <summary>A closed curved shape: a start, then three points for each curve.</summary>
            public void Shape(Color colour, params float[] at)
            {
                using (var path = new GraphicsPath())
                {
                    var from = P(at[0], at[1]);
                    for (var i = 2; i + 5 < at.Length; i += 6)
                    {
                        var to = P(at[i + 4], at[i + 5]);
                        path.AddBezier(from, P(at[i], at[i + 1]), P(at[i + 2], at[i + 3]), to);
                        from = to;
                    }
                    path.CloseFigure();
                    if (_dark)
                        using (var pen = new Pen(Color.FromArgb(105, 0, 0, 0), 1.6f)) _g.DrawPath(pen, path);
                    using (var b = new SolidBrush(Of(colour))) _g.FillPath(b, path);
                }
            }

            /// <summary>A cloud's outline: three round humps on a flat foot at <paramref name="foot"/>.</summary>
            public void Cloud(Color colour, float width, float foot)
            {
                var path = new GraphicsPath();
                path.AddArc(R(7f, foot - 4f, 4f), 90f, 165f);
                path.AddArc(R(12.4f, foot - 7f, 5.2f), 195f, 135f);
                path.AddArc(R(18f, foot - 3.8f, 3.8f), 285f, 165f);
                path.CloseFigure();
                using (path) Stroke(colour, width, (g, pen) => g.DrawPath(pen, path));
            }
        }

        private static void SeasonIcon(Graphics g, RaceSeason season, float x, float y, float size, bool faded)
        {
            var grid = new IconGrid(g, x, y, size, faded, _shadow);
            switch (season)
            {
                case RaceSeason.Spring:
                    for (var i = 0; i < 5; i++)
                    {
                        var a = -Math.PI / 2 + i * Math.PI * 2 / 5;
                        grid.Disc(BlossomPink, 12f + (float)Math.Cos(a) * 5.8f, 12.3f + (float)Math.Sin(a) * 5.8f, 4.3f);
                    }
                    grid.Disc(SunYellow, 12f, 12.3f, 2.6f);
                    break;
                case RaceSeason.Summer:
                    Sun(grid, SunYellow, 12f, 12f, 5.2f, 8.2f, 11f);
                    break;
                case RaceSeason.Autumn:
                    grid.Shape(LeafOrange, 5f, 19f, 4.2f, 9f, 10.5f, 4.4f, 20.5f, 3.5f, 19.8f, 13.5f, 15f, 19.8f, 5f, 19f);
                    grid.Lines(LeafOrange, 1.9f, 2.8f, 21.2f, 6.4f, 17.6f);
                    break;
                default:
                    // Three axes with a fork at each end.
                    for (var i = 0; i < 3; i++)
                    {
                        var a = Math.PI / 2 + i * Math.PI / 3;
                        float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                        grid.Lines(RainBlue, 2f, 12f - dx * 10f, 12f - dy * 10f, 12f + dx * 10f, 12f + dy * 10f);
                        foreach (var end in new[] { -1f, 1f })
                        {
                            float kx = 12f + dx * 6f * end, ky = 12f + dy * 6f * end;
                            foreach (var turn in new[] { -0.9, 0.9 })
                            {
                                var b = a + (end < 0f ? Math.PI : 0.0) + turn;
                                grid.Lines(RainBlue, 1.6f, kx, ky, kx + (float)Math.Cos(b) * 3.8f, ky + (float)Math.Sin(b) * 3.8f);
                            }
                        }
                    }
                    break;
            }
        }

        private static void Sun(IconGrid grid, Color colour, float cx, float cy, float disc, float from, float to)
        {
            grid.Disc(colour, cx, cy, disc);
            var rays = new float[32];
            for (var i = 0; i < 8; i++)
            {
                var a = i * Math.PI / 4;
                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                rays[i * 4] = cx + dx * from;
                rays[i * 4 + 1] = cy + dy * from;
                rays[i * 4 + 2] = cx + dx * to;
                rays[i * 4 + 3] = cy + dy * to;
            }
            grid.Lines(colour, 2f, rays);
        }

        private static void WeatherIcon(Graphics g, RaceWeather weather, float x, float y, float size, bool faded)
        {
            var grid = new IconGrid(g, x, y, size, faded, _shadow);
            switch (weather)
            {
                case RaceWeather.Clear:
                    // An open sky: a ring with rays, apart from summer's filled sun.
                    grid.Arc(SkyGrey, 2f, 12f, 12f, 4.4f, 0f, 360f);
                    grid.Lines(SkyGrey, 2f, 12f, 2f, 12f, 4f, 12f, 20f, 12f, 22f, 2f, 12f, 4f, 12f, 20f, 12f, 22f, 12f,
                               4.9f, 4.9f, 6.3f, 6.3f, 17.7f, 17.7f, 19.1f, 19.1f, 4.9f, 19.1f, 6.3f, 17.7f, 17.7f, 6.3f, 19.1f, 4.9f);
                    break;
                case RaceWeather.PartlyCloudy:
                    grid.Arc(SunYellow, 2f, 16f, 8.4f, 4f, 190f, 200f);
                    grid.Lines(SunYellow, 1.8f, 16f, 1f, 16f, 2f, 22.6f, 5.2f, 21.8f, 5.8f, 9.6f, 4.4f, 10.4f, 5f);
                    grid.Cloud(SkyGrey, 2f, 21f);
                    break;
                case RaceWeather.Cloudy:
                    grid.Cloud(SkyGrey, 2.1f, 18.6f);
                    break;
                case RaceWeather.LightRain:
                    grid.Cloud(SkyGrey, 2f, 14.6f);
                    grid.Lines(RainBlue, 2.1f, 9.4f, 18f, 8.4f, 20.6f, 15.4f, 18f, 14.4f, 20.6f);
                    break;
                case RaceWeather.Rain:
                    grid.Cloud(SkyGrey, 2f, 14.6f);
                    grid.Lines(RainBlue, 2.1f, 7.6f, 18f, 6.4f, 21.4f, 12.6f, 18f, 11.4f, 21.4f, 17.6f, 18f, 16.4f, 21.4f);
                    break;
                case RaceWeather.HeavyRain:
                    grid.Cloud(SkyGrey, 2f, 13.2f);
                    grid.Lines(RainBlue, 2.2f, 6.6f, 16.2f, 4.6f, 22.4f, 11f, 16.2f, 9f, 22.4f, 15.4f, 16.2f, 13.4f, 22.4f, 19.8f, 16.2f, 17.8f, 22.4f);
                    break;
                case RaceWeather.Storm:
                    grid.Cloud(SkyGrey, 2f, 14.2f);
                    grid.Lines(SunYellow, 2.2f, 13.2f, 13.4f, 10.2f, 18f, 10.2f, 18f, 14f, 18f, 14f, 18f, 11.2f, 22.6f);
                    break;
                case RaceWeather.Fog:
                    grid.Lines(SkyGrey, 2.1f, 6f, 5.6f, 20f, 5.6f, 3f, 10f, 17f, 10f, 7f, 14.4f, 21f, 14.4f, 4f, 18.8f, 15f, 18.8f);
                    break;
                case RaceWeather.Snow:
                    grid.Cloud(SkyGrey, 2f, 14.6f);
                    grid.Disc(Color.White, 7f, 19.4f, 1.5f);
                    grid.Disc(Color.White, 12f, 21.4f, 1.5f);
                    grid.Disc(Color.White, 17f, 19.4f, 1.5f);
                    break;
                default:
                    // Blizzard: wind with snow in it.
                    grid.Lines(RainBlue, 2.1f, 3f, 8.6f, 14f, 8.6f, 2f, 13f, 18f, 13f, 5f, 17.4f, 12f, 17.4f);
                    grid.Arc(RainBlue, 2.1f, 14f, 6f, 2.6f, 200f, 250f);
                    grid.Arc(RainBlue, 2.1f, 18f, 10.6f, 2.4f, 220f, 230f);
                    grid.Disc(Color.White, 16f, 18f, 1.5f);
                    grid.Disc(Color.White, 20f, 20.4f, 1.5f);
                    grid.Disc(Color.White, 10f, 21.6f, 1.5f);
                    break;
            }
        }

        /// <summary>The sun's place on its way over the horizon, from the left (sunrise) to the right (sunset); a moon from the evening on.</summary>
        private static void TimeIcon(Graphics g, RaceTime time, float x, float y, float size, bool faded)
        {
            var grid = new IconGrid(g, x, y, size, faded, _shadow);
            if (time == RaceTime.Night || time == RaceTime.Evening)
            {
                grid.Shape(SkyGrey, 10.6f, 3f, 8.4f, 9.4f, 14.4f, 16.4f, 21f, 14f, 18.6f, 20.6f, 11.4f, 22.8f, 6.4f, 18.8f, 0.8f, 14.2f, 2.8f, 5.2f, 10.6f, 3f);
                // The evening still has the horizon's light under its moon; the night, a star.
                if (time == RaceTime.Night) grid.Disc(SunYellow, 17.6f, 6.4f, 1.8f);
                else grid.Lines(SunYellow, 2f, 13f, 23f, 23f, 23f);
                return;
            }
            float angle;
            switch (time)
            {
                case RaceTime.Sunrise: angle = 180f; break;
                case RaceTime.Morning: angle = 222f; break;
                case RaceTime.EarlyAfternoon: angle = 296f; break;
                case RaceTime.Afternoon: angle = 310f; break;
                case RaceTime.LateAfternoon: angle = 332f; break;
                case RaceTime.Sunset: angle = 360f; break;
                default: angle = 270f; break;
            }
            grid.Arc(Color.FromArgb(0x8a, 0x85, 0x7d), 1.5f, 12f, 18f, 9f, 180f, 180f);
            grid.Lines(SkyGrey, 2f, 1.6f, 20.6f, 22.4f, 20.6f);
            var a = angle * Math.PI / 180;
            grid.Disc(SunYellow, 12f + 9f * (float)Math.Cos(a), 17.4f + 9f * (float)Math.Sin(a), 4f);
        }
    }
}
