using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.CompilerServices;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The minimap (ADR-0029, the owner's request of 2026-12-04): the route from above, each sector in
    /// its colour (red slower, green faster, magenta the session's best), you as a white dot, the ghost
    /// as a purple one with its tag; under it the lap times and, apart, the possible best. With more than
    /// one ghost chosen for the track (stage 3), "fantasma 1", "2" and "3", the 2nd and 3rd lighter.
    /// The whole route turned to fill the box, or the part around the car following it (the owner,
    /// 2026-12-04: the map was small in its box, the times hard to read, the ghost's dot too big).
    /// </summary>
    internal static partial class BoxPainter
    {
        private static readonly Color Idle = Color.FromArgb(0x6b, 0x75, 0x7c);
        private static readonly Color FirstPass = Color.FromArgb(0xb8, 0xc0, 0xc6);
        private static readonly Color Casing = Color.FromArgb(170, 0x16, 0x1a, 0x1d);

        /// <summary>The minimap, background included, for the Radar page's preview.</summary>
        public static void PaintMinimapBox(Graphics g, Rectangle r, BoxStyle style, GhostRadarDesign design, DeltaBarDesign look, MinimapReading reading)
        {
            _shadow = style.TextNeedsShadow;
            BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            PaintMinimap(g, r, design, look, reading);
        }

        /// <summary>The times under the map: two columns, each a small name over a big time.</summary>
        private static readonly string[] TimeKeys = { "minimap.lap", "minimap.estimate", "minimap.last", "minimap.sessionBest", "minimap.carBest" };

        /// <summary>Where the minimap's parts sit in its box.</summary>
        private struct MinimapLayout
        {
            public float Pad, TitleSize, Row, CellHeight;
            public Font TitleFont, LabelFont, ValueFont;
            public RectangleF Map, Times, Best;

            public static MinimapLayout Of(Rectangle r, GhostRadarDesign design)
            {
                var l = new MinimapLayout { Pad = Pad(r) };
                l.TitleSize = Math.Max(7.5f, Math.Min(12f, r.Height * 0.045f));
                l.TitleFont = FontOf(l.TitleSize, true);
                l.Row = Math.Max(13f, Math.Min(30f, r.Height * 0.058f));
                l.LabelFont = FontOf(Math.Max(7f, l.Row * 0.5f), false);
                l.ValueFont = Display(Math.Max(9f, l.Row * 0.82f));
                l.CellHeight = l.LabelFont.Height * 0.92f + l.ValueFont.Height * 0.95f + l.Row * 0.12f;
                var top = r.Top + l.Pad * 0.6f + l.TitleFont.Height * 1.25f;
                var bottom = r.Bottom - l.Pad * 0.7f;
                var best = design.showPossibleBest ? l.Row * 2.15f : 0f;
                l.Best = new RectangleF(r.Left + l.Pad, bottom - best, r.Width - l.Pad * 2f, best);
                if (best > 0f) bottom -= best + l.Row * 0.35f;
                var times = design.showTimes ? l.CellHeight * ((TimeKeys.Length + 1) / 2) : 0f;
                l.Times = new RectangleF(r.Left + l.Pad, bottom - times, r.Width - l.Pad * 2f, times);
                if (times > 0f) bottom -= times + l.Row * 0.25f;
                l.Map = new RectangleF(r.Left + l.Pad * 0.6f, top, r.Width - l.Pad * 1.2f, Math.Max(0f, bottom - top));
                return l;
            }

            /// <summary>The cell of time <paramref name="i"/>: two to a row, left then right.</summary>
            public RectangleF Cell(int i)
            {
                var gap = Row * 0.5f;
                var w = (Times.Width - gap) / 2f;
                return new RectangleF(Times.Left + i % 2 * (w + gap), Times.Top + i / 2 * CellHeight, w, CellHeight);
            }
        }

        /// <summary>Puts game metres into the map's area: turned by a fixed angle (never with the car), scaled and centred.</summary>
        private sealed class MapFit
        {
            private readonly float _scale, _cos, _sin, _cx, _cz, _ox, _oy;

            private MapFit(float scale, float angle, float cx, float cz, float ox, float oy)
            {
                _scale = scale;
                _cos = (float)Math.Cos(angle);
                _sin = (float)Math.Sin(angle);
                _cx = cx;
                _cz = cz;
                _ox = ox;
                _oy = oy;
            }

            /// <summary>
            /// The whole route as big as the area allows: turned to the angle that fills it best when
            /// <paramref name="turn"/> and that is at least 8% bigger, else north up.
            /// </summary>
            public static MapFit Whole(IReadOnlyList<LapSample> path, RectangleF area, bool turn)
            {
                var inset = Math.Max(4f, Math.Min(area.Width, area.Height) * 0.03f);
                var w = Math.Max(1f, area.Width - inset * 2f);
                var h = Math.Max(1f, area.Height - inset * 2f);
                var step = Math.Max(1, path.Count / 400);
                MapFit? north = null, turned = null;
                float northScale = 0f, turnedScale = 0f;
                for (var k = 0; k < (turn ? 36 : 1); k++)
                {
                    var angle = (float)(k * Math.PI / 36);
                    float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                    float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                    for (var i = 0; i < path.Count; i += step)
                    {
                        var x = path[i].X * cos - path[i].Z * sin;
                        var z = path[i].X * sin + path[i].Z * cos;
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minZ = Math.Min(minZ, z);
                        maxZ = Math.Max(maxZ, z);
                    }
                    var scale = Math.Min(w / Math.Max(1f, maxX - minX), h / Math.Max(1f, maxZ - minZ));
                    var fit = new MapFit(scale, angle, (minX + maxX) / 2f, (minZ + maxZ) / 2f, area.Left + area.Width / 2f, area.Top + area.Height / 2f);
                    if (k == 0)
                    {
                        north = fit;
                        northScale = scale;
                    }
                    else if (scale > turnedScale)
                    {
                        turned = fit;
                        turnedScale = scale;
                    }
                }
                return turned != null && turnedScale > northScale * 1.08f ? turned : north!;
            }

            /// <summary>The car in the middle, <paramref name="metres"/> from it to the top edge, north up.</summary>
            public static MapFit Around(float x, float z, float metres, RectangleF area) =>
                new MapFit(area.Height / 2f / Math.Max(1f, metres), 0f, x, z, area.Left + area.Width / 2f, area.Top + area.Height / 2f);

            /// <summary>Seen from above with +Z up when not turned: the game's +X is to the right.</summary>
            public PointF At(float x, float z)
            {
                var rx = x * _cos - z * _sin;
                var rz = x * _sin + z * _cos;
                return new PointF(_ox + (rx - _cx) * _scale, _oy - (rz - _cz) * _scale);
            }
        }

        /// <summary>The whole-route fit of the last outline, kept: finding the best angle reads the route 36 times.</summary>
        private static readonly object FitLock = new object();
        private static object? _fitKey;
        private static int _fitCount;
        private static RectangleF _fitArea;
        private static bool _fitTurn;
        private static MapFit? _fit;

        private static MapFit WholeFit(MinimapReading reading, RectangleF area, bool turn)
        {
            // A route still being drawn is never turned: its best angle would change as it grows.
            turn = turn && reading.Whole;
            lock (FitLock)
            {
                if (_fit != null && ReferenceEquals(_fitKey, reading.PathKey) && _fitCount == reading.Path.Count && _fitArea == area && _fitTurn == turn) return _fit;
                _fit = MapFit.Whole(reading.Path, area, turn);
                _fitKey = reading.PathKey;
                _fitCount = reading.Path.Count;
                _fitArea = area;
                _fitTurn = turn;
                return _fit;
            }
        }

        private static void MinimapBox(Graphics g, Rectangle r, Frame f, GhostRadarDesign design, DeltaBarDesign look, GhostRef kind)
        {
            var reading = MinimapReading.From(f.Delta, kind, design.alsoReference);
            if (reading.Path.Count < 2 && Editing) reading = MinimapDemo.At(Environment.TickCount / 1000.0, kind);
            PaintMinimap(g, r, design, look, reading);
        }

        private static Color SectorColour(SectorMark mark, DeltaBarDesign look)
        {
            switch (mark)
            {
                case SectorMark.First: return FirstPass;
                case SectorMark.Slower: return SpeedoPainter.ColourOf(look.slowerColour);
                case SectorMark.Faster: return SpeedoPainter.ColourOf(look.fasterColour);
                case SectorMark.SessionBest: return SpeedoPainter.ColourOf(GhostRadarDesign.SessionBestColour);
                default: return Idle;
            }
        }

        /// <summary>The route's line width for a map area.</summary>
        private static float RouteWidth(RectangleF map) => Math.Max(2.2f, Math.Min(5f, Math.Min(map.Width, map.Height) * 0.016f));

        /// <summary>The route with its sectors' colours, the sectors' ends and the start line.</summary>
        private static void DrawRoute(Graphics g, MapFit fit, MinimapReading reading, GhostRadarDesign design, DeltaBarDesign look, float width)
        {
            var points = new PointF[reading.Path.Count];
            for (var i = 0; i < points.Length; i++) points[i] = fit.At(reading.Path[i].X, reading.Path[i].Z);
            using (var casing = new Pen(Casing, width * 2.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(casing, points);
            var sectors = design.showSectors && reading.Whole ? reading.Sectors : null;
            if (sectors == null || sectors.RouteLength <= 0f)
            {
                using (var pen = new Pen(Idle, width) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, points);
            }
            else
            {
                // Each sector in its colour, from a third of the route to the next.
                var from = 0;
                for (var k = 0; k < SectorState.Count; k++)
                {
                    var end = k == SectorState.Count - 1 ? reading.Path.Count - 1 : IndexAt(reading.Path, sectors.Cut(k + 1));
                    if (end - from >= 1)
                    {
                        var part = new PointF[end - from + 1];
                        Array.Copy(points, from, part, 0, part.Length);
                        var mark = sectors.Marks[k];
                        using (var pen = new Pen(SectorColour(mark, look), mark == SectorMark.None || mark == SectorMark.InProgress ? width : width * 1.25f)
                               { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawLines(pen, part);
                    }
                    if (k < SectorState.Count - 1) Tick(g, points, end, width * 1.9f, Color.FromArgb(220, 230, 234, 237), Math.Max(1.2f, width * 0.5f));
                    from = end;
                }
            }
            if (reading.Whole) Tick(g, points, 0, width * 2.2f, Color.White, Math.Max(1.5f, width * 0.65f));
        }

        /// <summary>What moves little: the title, the whole route with its sectors' colours, and the names of the times.</summary>
        private static void MinimapStill(Graphics g, Rectangle r, GhostRadarDesign design, DeltaBarDesign look, MinimapReading reading)
        {
            var l = MinimapLayout.Of(r, design);
            DrawText(g, T.Get("minimap.title"), l.TitleFont, Muted, r.Left + l.Pad, r.Top + l.Pad * 0.6f);
            var small = FontOf(Math.Max(7f, l.TitleSize * 0.92f), false);
            DrawTextRight(g, RefLabel(reading), small, SpeedoPainter.ColourOf(design.ghostColour), r.Right - l.Pad,
                          r.Top + l.Pad * 0.6f + (l.TitleFont.Height - small.Height) / 2f);

            // Following the car, the route moves every frame: it is drawn with the dots.
            if (design.View == MapView.Whole && l.Map.Height >= 24f && reading.Path.Count >= 2)
                DrawRoute(g, WholeFit(reading, l.Map, design.fitTurn), reading, design, look, RouteWidth(l.Map));

            if (design.showTimes && l.Times.Height > 0f)
            {
                for (var i = 0; i < TimeKeys.Length; i++)
                {
                    var cell = l.Cell(i);
                    DrawText(g, T.Get(TimeKeys[i]), l.LabelFont, Muted, cell.Left, cell.Top);
                }
            }
            if (design.showPossibleBest && l.Best.Height > 0f)
            {
                using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, l.Best);
                using (var pen = new Pen(Border, 1f)) g.DrawRectangle(pen, l.Best.X, l.Best.Y, l.Best.Width, l.Best.Height);
                var title = FontOf(Math.Max(7f, l.Row * 0.48f), true);
                DrawText(g, T.Get("minimap.possibleBest"), title, Muted, l.Best.Left + l.Row * 0.35f, l.Best.Top + l.Row * 0.2f);
            }
        }

        /// <summary>The minimap's drawing (over a box already painted).</summary>
        private static void PaintMinimap(Graphics g, Rectangle r, GhostRadarDesign design, DeltaBarDesign look, MinimapReading reading)
        {
            var follow = design.View == MapView.Follow;
            var marks = reading.Sectors == null ? "" : string.Join(",", reading.Sectors.Marks) + "@" + reading.Sectors.RouteLength.ToString(CultureInfo.InvariantCulture);
            var still = string.Join("|", reading.PathKey == null ? 0 : RuntimeHelpers.GetHashCode(reading.PathKey), reading.Path.Count, reading.Whole, follow ? "" : marks, RefLabel(reading),
                                    design.View, design.fitTurn, design.showSectors, design.showTimes, design.showPossibleBest, design.ghostColour, look.fasterColour, look.slowerColour,
                                    _shadow, T.Get("minimap.title"));
            DrawKept(g, "minimap", r, still, kg => MinimapStill(kg, r, design, look, reading));
            var l = MinimapLayout.Of(r, design);
            var ghost = SpeedoPainter.ColourOf(design.ghostColour);

            if (l.Map.Height >= 24f && reading.Path.Count >= 2)
            {
                var fit = follow ? MapFit.Around(reading.CarX, reading.CarZ, design.mapRange, l.Map) : WholeFit(reading, l.Map, design.fitTurn);
                var state = g.Save();
                if (follow)
                {
                    g.SetClip(l.Map);
                    DrawRoute(g, fit, reading, design, look, RouteWidth(l.Map));
                }
                // Small dots (the owner: the ghost's was too big to see the gap when close). The ghost's
                // is a little bigger than yours, so side by side a purple ring shows around the white.
                // With more ghosts, the first is drawn last, on top; then the tags, apart.
                var dot = Math.Max(2.2f, Math.Min(5f, Math.Min(l.Map.Width, l.Map.Height) * 0.0135f)) * design.dotSize;
                var ghosts = reading.Ghosts.Length > 0 ? reading.Ghosts
                    : reading.HasGhost ? new[] { new MapGhost { X = reading.GhostX, Z = reading.GhostZ } } : new MapGhost[0];
                var places = new PointF[ghosts.Length];
                var colours = new Color[ghosts.Length];
                var inside = RectangleF.Inflate(l.Map, -dot, -dot);
                for (var i = ghosts.Length - 1; i >= 0; i--)
                {
                    places[i] = fit.At(ghosts[i].X, ghosts[i].Z);
                    colours[i] = i == 0 ? ghost : SpeedoPainter.ColourOf(Ghosts.Shade(design.ghostColour, i));
                    if (follow && !inside.Contains(places[i])) continue;
                    Dot(g, places[i], dot * (i == 0 ? 1.15f : 1.05f), colours[i], Math.Max(1f, dot * 0.3f));
                }
                if (reading.InEvent) Dot(g, fit.At(reading.CarX, reading.CarZ), dot * 0.85f, Color.White, Math.Max(1f, dot * 0.3f));
                g.Restore(state);
                var taken = new List<RectangleF>();
                var tagFont = FontOf(Math.Max(7f, l.TitleSize * 0.88f), false);
                for (var i = 0; i < ghosts.Length; i++)
                {
                    // Off the map while following: an arrow on its edge points to the ghost.
                    if (follow && !inside.Contains(places[i]))
                    {
                        EdgeArrow(g, l.Map, places[i], colours[i], Math.Max(4f, dot * 1.6f));
                        continue;
                    }
                    var tag = ghosts.Length == 1 ? T.Get("minimap.ghostTag") : T.Format("minimap.ghostTagN", i + 1);
                    taken.Add(GhostTag(g, places[i], dot * 1.15f, tag, tagFont, colours[i], r, taken));
                }
            }
            else if (l.Map.Height >= 24f)
            {
                var note = FontOf(Math.Max(7.5f, l.TitleSize), false);
                DrawCentered(g, T.Get(reading.InEvent ? "minimap.drawing" : "minimap.none"), note, Muted, l.Map);
            }

            if (design.showTimes && l.Times.Height > 0f)
            {
                var value = l.ValueFont;
                var gapFont = Display(Math.Max(7.5f, l.Row * 0.56f));
                float?[] values = { reading.InEvent ? reading.LapTime : (float?)null, reading.Estimate, reading.Last, reading.SessionBest, reading.CarBest };
                for (var i = 0; i < values.Length; i++)
                {
                    var cell = l.Cell(i);
                    var y = cell.Top + l.LabelFont.Height * 0.92f;
                    var text = values[i].HasValue ? Clock(values[i]!.Value) : "—";
                    DrawText(g, text, value, values[i].HasValue ? Text : Muted, cell.Left, y);
                    if (i == 1 && reading.EstimateGap.HasValue && values[i].HasValue)
                    {
                        var gap = reading.EstimateGap.Value;
                        var colour = DeltaText.IsZero(gap, look.decimals) ? Muted
                            : gap < 0f ? SpeedoPainter.ColourOf(look.fasterColour) : SpeedoPainter.ColourOf(look.slowerColour);
                        var width = g.MeasureString(text, value).Width;
                        DrawText(g, DeltaText.Gap(gap, look.decimals, T.Culture), gapFont, colour, cell.Left + width + l.Row * 0.1f, y + (value.Height - gapFont.Height) * 0.75f);
                    }
                }
            }

            if (design.showPossibleBest && l.Best.Height > 0f)
            {
                var sectors = reading.Sectors;
                var big = Display(Math.Max(9f, l.Row * 0.86f));
                var possible = sectors?.PossibleBest;
                DrawTextRight(g, possible.HasValue ? Clock(possible.Value) : "—", big, possible.HasValue ? Text : Muted, l.Best.Right - l.Row * 0.35f, l.Best.Top + l.Row * 0.08f);
                if (sectors != null)
                {
                    var part = FontOf(Math.Max(7f, l.Row * 0.5f), false);
                    var magenta = SpeedoPainter.ColourOf(GhostRadarDesign.SessionBestColour);
                    var column = (l.Best.Width - l.Row * 0.7f) / SectorState.Count;
                    var y = l.Best.Bottom - part.Height - l.Row * 0.18f;
                    for (var k = 0; k < SectorState.Count; k++)
                    {
                        var x = l.Best.Left + l.Row * 0.35f + k * column;
                        var name = "S" + (k + 1).ToString(CultureInfo.InvariantCulture) + " ";
                        DrawText(g, name, part, Muted, x, y);
                        var best = sectors.Best[k];
                        var nameWidth = g.MeasureString(name, part).Width * 0.9f;
                        var time = best.HasValue ? best.Value.ToString("0.00", T.Culture) : "—";
                        DrawText(g, time, part, best.HasValue ? magenta : Muted, x + nameWidth, y);
                        if (!best.HasValue) continue;
                        var lap = T.Format("minimap.fromLap", sectors.BestLap[k].ToString(CultureInfo.InvariantCulture));
                        var used = nameWidth + g.MeasureString(time, part).Width * 0.92f;
                        if (used + g.MeasureString(lap, part).Width < column) DrawText(g, lap, part, Muted, x + used, y);
                    }
                }
            }
        }

        /// <summary>The first sample at or past <paramref name="d"/>.</summary>
        private static int IndexAt(IReadOnlyList<LapSample> path, float d)
        {
            int lo = 0, hi = path.Count - 1;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (path[mid].D < d) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        /// <summary>A short line across the route at a point (the start line, a sector's end).</summary>
        private static void Tick(Graphics g, PointF[] points, int i, float half, Color colour, float width)
        {
            var a = points[Math.Max(0, i - 2)];
            var b = points[Math.Min(points.Length - 1, i + 2)];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f) return;
            var nx = -dy / length * half;
            var ny = dx / length * half;
            var p = points[i];
            using (var pen = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, p.X - nx, p.Y - ny, p.X + nx, p.Y + ny);
        }

        private static void Dot(Graphics g, PointF c, float radius, Color colour, float rimWidth)
        {
            using (var rim = new SolidBrush(Color.FromArgb(230, 7, 9, 10)))
                g.FillEllipse(rim, c.X - radius - rimWidth, c.Y - radius - rimWidth, (radius + rimWidth) * 2f, (radius + rimWidth) * 2f);
            using (var fill = new SolidBrush(colour)) g.FillEllipse(fill, c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
        }

        /// <summary>A small arrow on the map's edge, toward a ghost outside it (following the car).</summary>
        private static void EdgeArrow(Graphics g, RectangleF map, PointF target, Color colour, float size)
        {
            var cx = map.Left + map.Width / 2f;
            var cy = map.Top + map.Height / 2f;
            var dx = target.X - cx;
            var dy = target.Y - cy;
            var length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f) return;
            var halfW = Math.Max(1f, map.Width / 2f - size * 1.4f);
            var halfH = Math.Max(1f, map.Height / 2f - size * 1.4f);
            var t = Math.Min(Math.Abs(dx) > 0.01f ? halfW / Math.Abs(dx) : float.MaxValue, Math.Abs(dy) > 0.01f ? halfH / Math.Abs(dy) : float.MaxValue);
            var ux = dx / length;
            var uy = dy / length;
            var tip = new PointF(cx + dx * t, cy + dy * t);
            var back = new PointF(tip.X - ux * size * 1.6f, tip.Y - uy * size * 1.6f);
            var points = new[]
            {
                new PointF(tip.X + ux * size * 0.4f, tip.Y + uy * size * 0.4f),
                new PointF(back.X - uy * size, back.Y + ux * size),
                new PointF(back.X + uy * size, back.Y - ux * size),
            };
            using (var rim = new Pen(Color.FromArgb(230, 7, 9, 10), 2f) { LineJoin = LineJoin.Round }) g.DrawPolygon(rim, points);
            using (var fill = new SolidBrush(colour)) g.FillPolygon(fill, points);
        }

        /// <summary>Whose ghost: the radar's reference, or the ghosts chosen for the track.</summary>
        private static string RefLabel(MinimapReading reading)
        {
            if (!reading.Chosen) return T.Get("radar.ref." + reading.Kind);
            return reading.Ghosts.Length > 1 ? T.Format("radar.ref.ChosenN", reading.Ghosts.Length) : T.Get("radar.ref.Chosen");
        }

        /// <summary>
        /// The ghost's tag beside its dot (the owner: "uma tag ao lado"): above on the right, or on the
        /// left, or below, whichever has room and covers no tag already drawn; failing all, under the
        /// first place. Where it went.
        /// </summary>
        private static RectangleF GhostTag(Graphics g, PointF at, float dot, string text, Font font, Color colour, Rectangle box, List<RectangleF>? taken = null)
        {
            var size = g.MeasureString(text, font);
            var w = size.Width + font.Size * 0.4f;
            var h = size.Height + font.Size * 0.1f;
            float Clamp(float y) => Math.Max(box.Top + 2f, Math.Min(box.Bottom - h - 2f, y));
            var gap = dot + font.Size * 0.35f;
            var right = at.X + gap;
            var left = at.X - gap - w;
            var above = Clamp(at.Y - gap - h * 0.6f);
            var below = Clamp(at.Y + gap * 0.6f);
            var first = right + w > box.Right - 4f ? left : right;
            var second = first == right ? left : right;
            RectangleF? place = null;
            foreach (var (x, y) in new[] { (first, above), (second, above), (first, below), (second, below) })
            {
                var r = new RectangleF(x, y, w, h);
                if (x < box.Left + 2f || x + w > box.Right - 2f) continue;
                if (taken != null && taken.Exists(t => t.IntersectsWith(r))) continue;
                place = r;
                break;
            }
            var rect = place ?? new RectangleF(first, above, w, h);
            for (var tries = 0; place == null && taken != null && tries < 4 && taken.Exists(t => t.IntersectsWith(rect)); tries++)
                rect = new RectangleF(first, Clamp(rect.Y + h + 2f), w, h);
            using (var fill = new SolidBrush(Color.FromArgb(225, 7, 9, 10))) g.FillRectangle(fill, rect);
            using (var pen = new Pen(colour, 1.2f)) g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
            using (var b = new SolidBrush(colour)) g.DrawString(text, font, b, rect.X + font.Size * 0.2f, rect.Y + (h - size.Height) / 2f);
            return rect;
        }

        /// <summary>A lap time as the game shows it: 1:00.412.</summary>
        private static string Clock(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            // Rounded to the whole millisecond first, so 59.9996 s reads 1:00.000 (not 0:60.000), the same rule as
            // the HUD boxes' clocks (BoxPainter.Hud.cs HudClock).
            var ms = (long)Math.Round(seconds * 1000.0, MidpointRounding.AwayFromZero);
            var m = ms / 60000;
            var s = (ms - m * 60000) / 1000.0;
            return m.ToString(CultureInfo.InvariantCulture) + ":" + s.ToString("00.000", CultureInfo.InvariantCulture);
        }
    }
}
