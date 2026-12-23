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
            _kind = BoxKind.Radar; // the card's label number, as Paint sets it on the overlay path
            Begin(style);
            BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            PaintMinimap(g, r, design, look, reading);
        }

        /// <summary>The times under the map: two columns, each a small name over a big time.</summary>
        private static readonly string[] TimeKeys = { "minimap.lap", "minimap.estimate", "minimap.last", "minimap.sessionBest", "minimap.carBest" };

        /// <summary>
        /// A time's name: in a sprint the first three are named as a run's ("Tempo", "Chegada estimada", "Última tentativa"),
        /// as the Times box and the delta bar do (the sweep of 2026-12-20); a route not yet known keeps the lap's names.
        /// </summary>
        private static string TimeName(int i, bool? circuit) => T.Get(circuit == false && i <= 2 ? TimeKeys[i] + ".run" : TimeKeys[i]);

        /// <summary>
        /// The smallest size the minimap's words are drawn at, before the box's text size (the owner, 2026-12-20: "Vc consegue
        /// ler alguma coisa nos textos do minimapa? Pq eu não consigo"). They grow with the box from there, with no ceiling;
        /// one that would not fit at this size is left out rather than shrunk under it (the agent's suggestion: about 10 px at 1080p).
        /// </summary>
        private const float MapMinText = 10f;

        /// <summary>Where the minimap's parts sit in its box.</summary>
        private struct MinimapLayout
        {
            public float Pad, TitleSize, Row, CellHeight;
            public Font TitleFont, LabelFont, ValueFont;
            public RectangleF Map, Times, Best;

            public static MinimapLayout Of(Rectangle r, GhostRadarDesign design)
            {
                var l = new MinimapLayout { Pad = Pad(r) };
                // No ceiling (the sweep of 2026-12-20: they stopped at 12 and 30 px however big the box): the title and the rows grow
                // with the box; its width holds them, so the two columns of times never run over each other.
                l.TitleSize = Math.Max(MapMinText, Math.Min(r.Height * 0.042f, r.Width * 0.06f)) * TitleScale;
                l.TitleFont = FontOf(l.TitleSize, true);
                l.Row = Math.Max(13f, Math.Min(r.Height * 0.058f, r.Width * 0.09f));
                // A narrow card makes its rows smaller, so the times never run over each other (2026-12-19).
                if (_cards) l.Row = Math.Max(11f, Math.Min(l.Row, r.Width * (_ink?.Dots == true ? 0.068f : 0.079f)));
                l.LabelFont = FontOf(Math.Max(MapMinText, l.Row * 0.56f), false);
                l.ValueFont = Display(Math.Max(9f, l.Row * 0.82f));
                l.CellHeight = l.LabelFont.Height * 0.92f + l.ValueFont.Height * 0.95f + l.Row * 0.12f;
                var top = r.Top + l.Pad * 0.6f + l.TitleFont.Height * 1.25f;
                var bottom = r.Bottom - l.Pad * 0.7f;
                // The best lap's band holds two lines of text (the time, then the sectors): it grows with the box's text size
                // (2026-12-20), and so do the times' cells (their fonts' heights) and the title's band; the map takes what is left.
                // At least its two lines' fonts (they no longer go under the readable size).
                var best = design.showPossibleBest
                    ? Math.Max(l.Row * 2.15f * TextScale, Display(Math.Max(9f, l.Row * 0.86f)).Height + FontOf(MapSectorSize(l.Row), false).Height + l.Row * 0.3f) : 0f;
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
            var reading = MinimapReading.From(f.Delta, kind, design.alsoReference, DeltaMainRule.Of(look));
            // Circuit or sprint as the HUD boxes know it (HudTracker: the championship's word, the game's two clocks), which
            // tells a sprint on its first run too; the minimap's own guess needs a whole run of the route (the review of the
            // 2026-12-21 sweep, T15).
            if (reading.InEvent && !ReferenceEquals(reading, MinimapReading.None) && f.Hud.InEvent && f.Hud.Circuit.HasValue)
                reading.Circuit = f.Hud.Circuit;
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
            // A card has its numbered label in the title's place (2026-12-19); the map itself keeps its look for now.
            // The reference at the right of the title, drawn as the close radar draws it (GhostRefLabel, the sweep of 2026-12-20).
            if (_cards) GhostRefLabel(g, r, l.Pad, CardLabel(g, r, T.Get("minimap.title")), RefLabel(reading), SpeedoPainter.ColourOf(design.ghostColour), 0f);
            else
            {
                DrawText(g, T.Get("minimap.title"), l.TitleFont, Muted, r.Left + l.Pad, r.Top + l.Pad * 0.6f);
                GhostRefLabel(g, r, l.Pad, r.Left + l.Pad + g.MeasureString(T.Get("minimap.title"), l.TitleFont).Width, RefLabel(reading),
                              SpeedoPainter.ColourOf(design.ghostColour), l.TitleSize);
            }

            // Following the car, the route moves every frame: it is drawn with the dots.
            if (design.View == MapView.Whole && l.Map.Height >= 24f && reading.Path.Count >= 2)
                DrawRoute(g, WholeFit(reading, l.Map, design.fitTurn), reading, design, look, RouteWidth(l.Map));

            if (design.showTimes && l.Times.Height > 0f)
            {
                for (var i = 0; i < TimeKeys.Length; i++)
                {
                    var cell = l.Cell(i);
                    var room = i == TimeKeys.Length - 1 && i % 2 == 0 ? l.Times.Width : cell.Width - 2f;
                    var size = Math.Max(MapMinText, l.Row * (_cards ? 0.54f : 0.56f));
                    var name = TimeName(i, reading.Circuit);
                    // The estimate says which reference it is from ("vs. sessão") where its cell has room at full size (the sweep of 2026-12-20).
                    if (i == 1 && reading.EstimateRef is DeltaRef from && MapFits(g, name + " " + T.Get(DeltaMainRule.TagKey(from)) + (reading.EstimateUnsure ? " !" : ""), size, room))
                        name += " " + T.Get(DeltaMainRule.TagKey(from)) + (reading.EstimateUnsure ? " !" : "");
                    if (_cards) MapMono(g, name, size, CardMuted, cell.Left + l.LabelFont.Size / 6f, cell.Top + l.LabelFont.Size, room);
                    else MapWord(g, name, size, false, Muted, cell.Left, cell.Top, room);
                }
            }
            if (design.showPossibleBest && l.Best.Height > 0f)
            {
                if (_cards)
                {
                    var plate = new RectangleF(l.Best.X + 0.5f, l.Best.Y + 0.5f, l.Best.Width - 1f, l.Best.Height - 1f);
                    using (var shape = Corners(plate, Math.Min(10f, plate.Height * 0.2f)))
                    using (var edge = new Pen(_shadow ? Color.FromArgb(90, 255, 255, 255) : CardLine, 1f))
                        g.DrawPath(edge, shape);
                    var time = g.MeasureString(Clock(88.888f), Display(Math.Max(9f, l.Row * 0.86f))).Width;
                    MapMono(g, T.Get("minimap.possibleBest"), Math.Max(MapMinText, l.Row * 0.54f), CardMuted, l.Best.Left + l.Row * 0.45f, l.Best.Top + l.Row * 0.75f,
                            l.Best.Width - l.Row * 0.9f - time);
                    return;
                }
                using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, l.Best);
                using (var pen = new Pen(Border, 1f)) g.DrawRectangle(pen, l.Best.X, l.Best.Y, l.Best.Width, l.Best.Height);
                var clock = g.MeasureString(Clock(88.888f), Display(Math.Max(9f, l.Row * 0.86f))).Width;
                MapWord(g, T.Get("minimap.possibleBest"), Math.Max(MapMinText, l.Row * 0.54f), true, Muted, l.Best.Left + l.Row * 0.35f, l.Best.Top + l.Row * 0.2f,
                        l.Best.Width - l.Row * 0.9f - clock);
            }
        }

        /// <summary>The minimap's drawing (over a box already painted).</summary>
        private static void PaintMinimap(Graphics g, Rectangle r, GhostRadarDesign design, DeltaBarDesign look, MinimapReading reading)
        {
            var follow = design.View == MapView.Follow;
            var marks = reading.Sectors == null ? "" : string.Join(",", reading.Sectors.Marks) + "@" + reading.Sectors.RouteLength.ToString(CultureInfo.InvariantCulture);
            var still = string.Join("|", reading.PathKey == null ? 0 : RuntimeHelpers.GetHashCode(reading.PathKey), reading.Path.Count, reading.Whole, follow ? "" : marks, RefLabel(reading), reading.Circuit, reading.EstimateRef, reading.EstimateUnsure,
                                    design.View, design.fitTurn, design.showSectors, design.showTimes, design.showPossibleBest, design.ghostColour, look.fasterColour, look.slowerColour,
                                    _shadow, T.Get("minimap.title"), Options.timesDecimals);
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
                // In a card the tags stay under its label (2026-12-19).
                var tags = _cards ? Rectangle.FromLTRB(r.Left, (int)(CardLabelBase(r) + 2f), r.Right, r.Bottom) : r;
                var taken = new List<RectangleF>();
                var tagFont = FontOf(Math.Max(MapMinText, l.TitleSize * 0.85f), false);
                for (var i = 0; i < ghosts.Length; i++)
                {
                    // Off the map while following: an arrow on its edge points to the ghost.
                    if (follow && !inside.Contains(places[i]))
                    {
                        EdgeArrow(g, l.Map, places[i], colours[i], Math.Max(4f, dot * 1.6f));
                        continue;
                    }
                    var tag = ghosts.Length == 1 ? T.Get("minimap.ghostTag") : T.Format("minimap.ghostTagN", i + 1);
                    taken.Add(GhostTag(g, places[i], dot * 1.15f, tag, tagFont, colours[i], tags, taken));
                }
            }
            else if (l.Map.Height >= 24f)
            {
                var note = FontOf(l.TitleSize, false);
                DrawCentered(g, T.Get(reading.InEvent ? "minimap.drawing" : "minimap.none"), note, Muted, l.Map);
            }

            if (design.showTimes && l.Times.Height > 0f)
            {
                var value = l.ValueFont;
                float?[] values = { reading.InEvent ? reading.LapTime : (float?)null, reading.Estimate, reading.Last, reading.SessionBest, reading.CarBest };
                for (var i = 0; i < values.Length; i++)
                {
                    var cell = l.Cell(i);
                    var y = cell.Top + l.LabelFont.Height * 0.92f;
                    var text = values[i].HasValue ? Clock(values[i]!.Value) : Dashes();
                    // Bigger text (2026-12-20) stays in its column: back toward 100% where it would run into the next one.
                    var shown = Roomy(g, text, value, Display, Math.Max(9f, l.Row * 0.82f), i == TimeKeys.Length - 1 && i % 2 == 0 ? l.Times.Width : cell.Width);
                    DrawText(g, text, shown, values[i].HasValue ? Text : Muted, cell.Left, y);
                    if (i == 1 && reading.EstimateGap.HasValue && values[i].HasValue)
                    {
                        var gap = reading.EstimateGap.Value;
                        // The main delta's decimals (the bar's, DeltaMainRule).
                        var decimals = DeltaMainRule.Of(look).Decimals;
                        var colour = DeltaText.IsZero(gap, decimals) ? Muted
                            : gap < 0f ? SpeedoPainter.ColourOf(look.fasterColour) : SpeedoPainter.ColourOf(look.slowerColour);
                        var width = g.MeasureString(text, shown).Width;
                        var gapText = DeltaText.Gap(gap, decimals, T.Culture);
                        // The estimate's gap (the owner's photo of 2026-12-20: "+32.469") keeps inside its cell, at any text size (the
                        // sweep of 2026-12-20: at 100% it ran past the box's right edge): smaller down to the readable size, else left out.
                        var gapShown = Shrunk(g, gapText, px => Display(px), Math.Max(MapMinText, l.Row * 0.56f), cell.Right - cell.Left - width - l.Row * 0.1f);
                        if (gapShown != null)
                            DrawText(g, gapText, gapShown, colour, cell.Left + width + l.Row * 0.1f, y + (shown.Height - gapShown.Height) * 0.75f);
                    }
                }
            }

            if (design.showPossibleBest && l.Best.Height > 0f)
            {
                var sectors = reading.Sectors;
                var big = Display(Math.Max(9f, l.Row * 0.86f));
                var possible = sectors?.PossibleBest;
                DrawTextRight(g, possible.HasValue ? Clock(possible.Value) : Dashes(), big, possible.HasValue ? Text : Muted, l.Best.Right - l.Row * 0.35f, l.Best.Top + l.Row * 0.08f);
                if (sectors != null)
                {
                    var partSize = MapSectorSize(l.Row);
                    var magenta = SpeedoPainter.ColourOf(GhostRadarDesign.SessionBestColour);
                    var column = (l.Best.Width - l.Row * 0.7f) / SectorState.Count;
                    // The widest sector ("S2 34,56") stays in its column at any text size: smaller down to the readable size; failing
                    // that the "S1" names go, then the line (the sweep of 2026-12-20: never under the readable size).
                    var names = true;
                    var part = Shrunk(g, Widest(g, sectors, FontOf(partSize, false), true), px => FontOf(px, false), partSize, column - l.Row * 0.1f);
                    if (part == null)
                    {
                        names = false;
                        part = Shrunk(g, Widest(g, sectors, FontOf(partSize, false), false), px => FontOf(px, false), partSize, column - l.Row * 0.1f);
                    }
                    var y = part == null ? 0f : l.Best.Bottom - part.Height - l.Row * 0.18f;
                    for (var k = 0; part != null && k < SectorState.Count; k++)
                    {
                        var x = l.Best.Left + l.Row * 0.35f + k * column;
                        var name = names ? "S" + (k + 1).ToString(CultureInfo.InvariantCulture) + " " : "";
                        if (names) DrawText(g, name, part, Muted, x, y);
                        var best = sectors.Best[k];
                        var nameWidth = names ? g.MeasureString(name, part).Width * 0.9f : 0f;
                        var time = best.HasValue ? best.Value.ToString("0.00", T.Culture) : DeltaText.None;
                        DrawText(g, time, part, best.HasValue ? magenta : Muted, x + nameWidth, y);
                        // The lap it came from ("v3"); a sprint has no laps.
                        if (!best.HasValue || reading.Circuit == false) continue;
                        var lap = T.Format("minimap.fromLap", sectors.BestLap[k].ToString(CultureInfo.InvariantCulture));
                        var used = nameWidth + g.MeasureString(time, part).Width * 0.92f;
                        if (used + g.MeasureString(lap, part).Width < column) DrawText(g, lap, part, Muted, x + used, y);
                    }
                }
            }
        }

        /// <summary>
        /// A text drawn bigger than the app's own (<see cref="TextScale"/> over 1, 2026-12-20) that would run past
        /// <paramref name="width"/>: smaller until it fits, never under the app's own size. At 100% or less, the font given.
        /// </summary>
        /// <param name="at">The font helper the text is drawn with (<see cref="Display"/> or <see cref="FontOf"/>), which scales.</param>
        /// <param name="pixels">The size asked of <paramref name="at"/> for <paramref name="font"/>.</param>
        private static Font Roomy(Graphics g, string text, Font font, Func<float, Font> at, float pixels, float width)
        {
            if (TextScale <= 1f || text.Length == 0) return font;
            var w = g.MeasureString(text, font).Width;
            if (w <= width || w <= 0f) return font;
            return at(Math.Max(pixels / TextScale, width > 0f ? pixels * width / w : 0f));
        }

        /// <summary>The possible best's sector line's size for a row (never under the readable size).</summary>
        private static float MapSectorSize(float row) => Math.Max(MapMinText, row * 0.56f);

        /// <summary>The widest of the three sectors' texts ("S2 34,56", or the time alone), for the line's fit.</summary>
        private static string Widest(Graphics g, SectorState sectors, Font font, bool names)
        {
            var widest = "";
            var most = 0f;
            for (var k = 0; k < SectorState.Count; k++)
            {
                var said = (names ? "S" + (k + 1).ToString(CultureInfo.InvariantCulture) + " " : "") + (sectors.Best[k]?.ToString("0.00", T.Culture) ?? DeltaText.None);
                var w = g.MeasureString(said, font).Width;
                if (w <= most) continue;
                most = w;
                widest = said;
            }
            return widest;
        }

        /// <summary>
        /// The font a text fits <paramref name="width"/> in: asked at <paramref name="pixels"/> (before the box's text size),
        /// smaller where it does not fit, but never under <see cref="MapMinText"/>; null when it does not fit even so (the text
        /// is then left out, the sweep of 2026-12-20).
        /// </summary>
        private static Font? Shrunk(Graphics g, string text, Func<float, Font> at, float pixels, float width)
        {
            var font = at(pixels);
            if (text.Length == 0) return font;
            var w = g.MeasureString(text, font).Width;
            if (w <= width) return font;
            if (width <= 0f || pixels <= MapMinText) return null;
            font = at(Math.Max(MapMinText, (float)Math.Floor(pixels * width / w * 4f) / 4f));
            return g.MeasureString(text, font).Width <= width ? font : null;
        }

        /// <summary>A small word (classic) or a card's label fits its room at <paramref name="pixels"/>, unshrunk (a card's without its air).</summary>
        private static bool MapFits(Graphics g, string text, float pixels, float room) =>
            (_cards ? TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(pixels), 0f) : g.MeasureString(text, FontOf(pixels, false)).Width) <= room;

        /// <summary>A small word of the minimap (classic look) in its room: <see cref="Shrunk"/>, so readable or not drawn.</summary>
        private static void MapWord(Graphics g, string text, float pixels, bool bold, Color colour, float x, float y, float room)
        {
            var font = Shrunk(g, text, px => FontOf(px, bold), pixels, room);
            if (font != null) DrawText(g, text, font, colour, x, y);
        }

        /// <summary>
        /// A card's small label (<see cref="CardMono"/>, tracked capitals) in its room, never under the readable size: it loses
        /// its air first, then shrinks down to <see cref="MapMinText"/>; past that it is left out, not drawn at 6.5 px.
        /// </summary>
        private static void MapMono(Graphics g, string text, float pixels, Color colour, float x, float baseline, float room)
        {
            var label = text.ToUpper(T.Culture);
            var bare = TrackedWidth(g, label, CardLabelFont(pixels), 0f);
            if (bare > room)
            {
                if (room <= 0f || pixels <= MapMinText) return;
                var smaller = Math.Max(MapMinText, (float)Math.Floor(pixels * room / bare * 4f) / 4f);
                if (TrackedWidth(g, label, CardLabelFont(smaller), 0f) > room) return;
                pixels = smaller;
            }
            CardMono(g, text, pixels, colour, x, baseline, -1, room);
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
            if (reading.Ghosts.Length > 1 && reading.Chosen) return T.Format("radar.ref.ChosenN", reading.Ghosts.Length);
            return T.Get(reading.Chosen ? "radar.ref.Chosen" : "radar.ref." + reading.Kind) + (reading.GhostUnsure ? " !" : "");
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
            using (var fill = new SolidBrush(Color.FromArgb(225, 7, 9, 10)))
            using (var pen = new Pen(colour, 1.2f))
            {
                if (_cards)
                    using (var shape = Corners(rect, rect.Height * 0.4f))
                    {
                        g.FillPath(fill, shape);
                        g.DrawPath(pen, shape);
                    }
                else
                {
                    g.FillRectangle(fill, rect);
                    g.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                }
            }
            using (var b = new SolidBrush(colour)) g.DrawString(text, font, b, rect.X + font.Size * 0.2f, rect.Y + (h - size.Height) / 2f);
            return rect;
        }

        /// <summary>
        /// A lap time: the HUD boxes' clock (<see cref="HudClock"/>), the one time formatter of the boxes (the sweep of
        /// 2026-12-20: the minimap kept its own copy), so its decimal sign follows the app's language like theirs, and its
        /// decimals the Times box's option (T14: with 2 the Times box read 1:23.45 and the minimap 1:23.456 for one lap).
        /// </summary>
        private static string Clock(float seconds) => HudClock(seconds, Options.timesDecimals, false);

        /// <summary>A time that does not exist yet, in the same decimals: "-:--,---" (T18: the dashed clock for times, "–" for other numbers).</summary>
        private static string Dashes() => HudDashes(Options.timesDecimals, false);
    }
}
