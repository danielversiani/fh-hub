using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Races
{
    /// <summary>What an event's own screen says of its track (ADR-0042): the Rivals page of a route, or the event card chosen in EventLab.</summary>
    public sealed class EventScreen
    {
        /// <summary>The Rivals page; false for an event's card.</summary>
        public bool Rivals;
        public RaceSeason? Season;
        public RaceWeather? Weather;
        /// <summary>The route's length as the screen says it.</summary>
        public double? Km;
        public int? Laps;
        /// <summary>A card's weather picture was there but is not one the app knows: a dry track cannot be told from a wet one.</summary>
        public bool WeatherUnread;

        /// <summary>The condition for the laps of this event, or null when the screen does not say enough.</summary>
        public TrackState? Track()
        {
            var lengths = new List<double>();
            if (Km.HasValue)
            {
                lengths.Add(Km.Value);
                // A card with laps does not say whether its length is one lap or all of them.
                if (Laps > 1) lengths.Add(Km.Value / Laps.Value);
            }
            var track = new TrackState(Season, Weather, TrackSurface.Unknown, lengths);
            if (track.Surface == TrackSurface.Unknown) return null;
            return WeatherUnread && track.Surface != TrackSurface.Snow ? null : track;
        }

        /// <summary>One line for the races log: the app's own words and numbers only.</summary>
        public string Describe() => (Rivals ? "rivals page " : "event card ") + (Season?.ToString() ?? "?") + "/" + (Weather?.ToString() ?? (WeatherUnread ? "unknown picture" : "?"))
            + (Km.HasValue ? " " + Km.Value.ToString("0.0", CultureInfo.InvariantCulture) + " km" : "") + (Laps.HasValue ? " " + Laps.Value + " laps" : "");
    }

    /// <summary>
    /// Reads the two event screens found in the owner's own videos (2026-12-22). The Rivals page says it in words on the
    /// route's line ("“S1” Performance Class / Summer Season / Route Length: 7.0 KM"), without the weather. The event card
    /// chosen in EventLab (the one in the lime frame) says it in two squares at its foot: the season's colour, then the
    /// weather's picture, white on black.
    /// </summary>
    public static class EventReader
    {
        /// <summary>Two pieces of one line of the screen (parts of its height).</summary>
        private const float SameLine = 0.012f;

        // A card's squares, in parts of the card's width (the owner's video): the side, from the card's left edge to the
        // season's, and from one square to the next.
        private const float Side = 0.068f, FromLeft = 0.0725f, Step = 0.0735f;
        /// <summary>The squares are looked for this far around that place, and this far up from the card's foot.</summary>
        private const float Slack = 0.02f, Foot = 0.30f;

        public static EventScreen? Read(IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride, Box? chosen) =>
            ReadRivals(lines, height) ?? (chosen.HasValue ? ReadCard(lines, bgra, width, height, stride, chosen.Value) : null);

        /// <summary>A line with both a season and a length; the pieces the OCR made of it are put together.</summary>
        public static EventScreen? ReadRivals(IReadOnlyList<OcrLine> lines, int height)
        {
            foreach (var length in lines)
            {
                if (!RaceReader.ReadLength(length.Text, out var km, out _)) continue;
                var text = string.Join(" / ", lines.Where(l => Math.Abs(l.Box.CenterY - length.Box.CenterY) <= height * SameLine).OrderBy(l => l.Box.X).Select(l => l.Text));
                var season = RaceConditions.SeasonIn(text);
                if (season == null) continue;
                return new EventScreen { Rivals = true, Season = season, Km = km };
            }
            return null;
        }

        /// <summary>
        /// The card in the lime frame, when it is an event's: one with a length on it (a car's card has a coloured class badge,
        /// never a length). Its squares unread, the length alone still says that the last event read is not this one.
        /// </summary>
        public static EventScreen? ReadCard(IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride, Box card)
        {
            var screen = new EventScreen();
            foreach (var line in lines)
            {
                if (!card.Contains(line.Box.CenterX, line.Box.CenterY) || !RaceReader.ReadLength(line.Text, out var km, out var laps)) continue;
                screen.Km = km;
                // "3 Laps" is its own line just above the length, on the same right edge.
                screen.Laps = laps ?? lines
                    .Where(l => l != line && l.Box.CenterY < line.Box.CenterY && line.Box.CenterY - l.Box.CenterY <= card.Width * 0.08f
                        && Math.Abs(l.Box.Right - line.Box.Right) <= card.Width * 0.06f)
                    .Select(l => l.Text.Split(' '))
                    .Where(w => w.Length == 2 && int.TryParse(w[0], NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= 99)
                    .Select(w => (int?)int.Parse(w[0], CultureInfo.InvariantCulture))
                    .FirstOrDefault();
                break;
            }
            if (screen.Km == null) return null;
            var squares = Squares(bgra, width, height, stride, card);
            if (squares == null) return screen;
            var (season, weather) = squares.Value;
            screen.Season = SeasonOf(season);
            screen.Weather = weather;
            screen.WeatherUnread = weather == null;
            return screen;
        }

        /// <summary>The season's square and the weather's beside it: one of a single strong colour, one black.</summary>
        private static ((int r, int g, int b) season, RaceWeather? weather)? Squares(byte[] bgra, int width, int height, int stride, Box card)
        {
            var side = card.Width * Side;
            if (side < 8f) return null;
            var step = Math.Max(1f, side / 14f);
            ((int, int, int), RaceWeather?)? found = null;
            var best = 0;
            for (var y = card.Bottom - card.Width * Foot; y + side <= card.Bottom + 1f; y += step)
                for (var x = card.X + card.Width * (FromLeft - Slack); x <= card.X + card.Width * (FromLeft + Slack); x += step)
                {
                    var ring = Ring(x, y);
                    if (ring == null || ring.Value.Max - ring.Value.Min < 70 || ring.Value.Max < 130) continue;
                    var beside = Ring(x + card.Width * Step, y);
                    if (beside == null || beside.Value.Max > 60) continue;
                    var score = ring.Value.Count + beside.Value.Count;
                    var weather = Sun(x + card.Width * Step, y) ? RaceWeather.Clear : (RaceWeather?)null;
                    // The squares found half a step off count the same: the place where the picture reads wins.
                    if (score < best || (score == best && weather == null)) continue;
                    best = score;
                    found = ((ring.Value.R, ring.Value.G, ring.Value.B), weather);
                }
            return found;

            (int r, int g, int b)? At(float x, float y)
            {
                int px = (int)x, py = (int)y;
                if (px < 0 || py < 0 || px >= width || py >= height) return null;
                var at = py * stride + px * 4;
                return at + 2 < bgra.Length ? (bgra[at + 2], bgra[at + 1], bgra[at]) : ((int, int, int)?)null;
            }

            // The colour just inside a square's four edges, or null when it is not one colour nearly all around.
            Tint? Ring(float x, float y)
            {
                var seen = new List<(int r, int g, int b)>(72);
                foreach (var inset in new[] { 0.09f, 0.16f })
                    for (var i = 0; i <= 8; i++)
                    {
                        var along = inset + (1f - 2f * inset) * i / 8f;
                        foreach (var (u, v) in new[] { (along, inset), (along, 1f - inset), (inset, along), (1f - inset, along) })
                        {
                            var c = At(x + u * side, y + v * side);
                            if (c == null) return null;
                            seen.Add(c.Value);
                        }
                    }
                int Middle(Func<(int r, int g, int b), int> of) => seen.Select(of).OrderBy(v => v).ElementAt(seen.Count / 2);
                var tint = new Tint { R = Middle(c => c.r), G = Middle(c => c.g), B = Middle(c => c.b) };
                tint.Count = seen.Count(c => Math.Abs(c.r - tint.R) <= 45 && Math.Abs(c.g - tint.G) <= 45 && Math.Abs(c.b - tint.B) <= 45);
                return tint.Count >= seen.Count * 0.85f ? tint : (Tint?)null;
            }

            // A clear sky's picture: a full disc, a black gap around it and eight rays. The rays are thin (3 of the square's 39
            // pixels in the owner's video), so its middle is looked for a pixel at a time around the square's.
            bool Sun(float x, float y)
            {
                for (var i = -3; i <= 3; i++)
                    for (var j = -3; j <= 3; j++)
                        if (SunAt(x + i * side / 40f, y + j * side / 40f)) return true;
                return false;
            }

            bool SunAt(float x, float y)
            {
                float cx = x + side / 2f, cy = y + side / 2f;
                bool White(double radius, double angle)
                {
                    var c = At(cx + (float)(Math.Cos(angle) * radius * side), cy + (float)(Math.Sin(angle) * radius * side));
                    return c != null && c.Value.r + c.Value.g + c.Value.b > 380;
                }
                int disc = 0, gap = 0, rays = 0, between = 0;
                for (var i = 0; i < 16; i++)
                {
                    var angle = Math.PI * i / 8;
                    if (White(0.08, angle)) disc++;
                    if (White(0.17, angle)) disc++;
                    if (White(0.265, angle)) gap++;
                    var ray = White(0.32, angle) || White(0.36, angle);
                    if (i % 2 == 0 && ray) rays++;
                    else if (i % 2 == 1 && ray) between++;
                }
                return disc >= 30 && gap <= 5 && rays >= 6 && between <= 2;
            }
        }

        private struct Tint
        {
            public int R, G, B, Count;
            public int Max => Math.Max(R, Math.Max(G, B));
            public int Min => Math.Min(R, Math.Min(G, B));
        }

        /// <summary>
        /// The seasons by their square's colour: summer's orange-yellow and winter's light blue as on the sign-up
        /// (<see cref="SeasonSquare"/>), and spring's pink with a flower, seen on the owner's card of 2026-12-22 (taken for
        /// spring by its flower). Autumn's was not seen: another colour says no season.
        /// </summary>
        private static RaceSeason? SeasonOf((int r, int g, int b) c)
        {
            if (c.r >= 225 && c.g >= 150 && c.g <= 212 && c.b <= 70) return RaceSeason.Summer;
            if (c.r <= 95 && c.g >= 175 && c.g <= 235 && c.b >= 220) return RaceSeason.Winter;
            if (c.r >= 215 && c.g >= 100 && c.g <= 190 && c.b >= 205) return RaceSeason.Spring;
            return null;
        }
    }

    /// <summary>
    /// The condition of the track of the event the player is in, or about to start (ADR-0042): from the championship's race on
    /// now, the Rivals page, the event card chosen in EventLab, or the player's own pick. The newest says it. Driving in free
    /// roam ends it, so an event the app could not read never takes the one before's. Safe to use from several threads.
    /// </summary>
    public sealed class ConditionWatch
    {
        /// <summary>Free roam this long, in all, since the last event: the reading was not for what comes next (as in <see cref="ChampionshipTracker"/>).</summary>
        public static readonly TimeSpan FreeRoamEnds = TimeSpan.FromSeconds(30);
        /// <summary>A reading not used by any lap for this long is forgotten (the menus left open, the game closed).</summary>
        public static readonly TimeSpan Forgotten = TimeSpan.FromMinutes(30);

        private readonly object _lock = new object();
        private TrackState? _read;
        private string _said = "";
        private TrackSurface _pick;
        private DateTime _readAt = DateTime.MinValue, _pickAt = DateTime.MinValue, _usedAt = DateTime.MinValue, _roamAt = DateTime.MinValue;
        private TimeSpan _roamed;
        /// <summary>A lap clock ran since the pick: free roam after it ends the pick.</summary>
        private bool _pickUsed;

        /// <summary>Each decision in one short line, for the races log.</summary>
        public Action<string>? Log { get; set; }

        /// <summary>An event's own screen was read. One whose condition could not be told clears the last one: it is another event.</summary>
        public void Seen(EventScreen screen, DateTime now)
        {
            lock (_lock)
            {
                var said = screen.Describe();
                _read = screen.Track();
                _readAt = _usedAt = now;
                _roamed = TimeSpan.Zero;
                if (said == _said) return;
                _said = said;
                Log?.Invoke("condition: " + said + " -> " + (_read?.Surface.ToString() ?? "not known"));
            }
        }

        /// <summary>What the player picked for the event on now or the next one (Unknown = automatic again).</summary>
        public void Pick(TrackSurface surface, DateTime now)
        {
            lock (_lock)
            {
                _pick = surface;
                _pickAt = _usedAt = now;
                _pickUsed = false;
                _roamed = TimeSpan.Zero;
                Log?.Invoke("condition picked by the player: " + surface);
            }
        }

        /// <summary>The player's pick still standing (Unknown = none).</summary>
        public TrackSurface Picked
        {
            get
            {
                lock (_lock) return _pick;
            }
        }

        /// <summary>Each tick, with the last packet when it is fresh (else null).</summary>
        public void Packet(Packet? p, DateTime now)
        {
            lock (_lock)
            {
                var elapsed = now - _roamAt;
                _roamAt = now;
                if (p != null && p.HasCar && p.InTimedEvent)
                {
                    _usedAt = now;
                    _roamed = TimeSpan.Zero;
                    if (_pick != TrackSurface.Unknown) _pickUsed = true;
                    return;
                }
                if (p != null && p.HasCar && p.SpeedKmh >= ChampionshipTracker.FreeRoamKmh && elapsed > TimeSpan.Zero && elapsed < TimeSpan.FromSeconds(2)) _roamed += elapsed;
                var over = _roamed >= FreeRoamEnds || now - _usedAt >= Forgotten;
                if (!over) return;
                if (_read != null) Log?.Invoke("condition: forgotten, free roam or a long wait");
                _read = null;
                _said = "";
                if (_pick != TrackSurface.Unknown && (_pickUsed || now - _usedAt >= Forgotten))
                {
                    _pick = TrackSurface.Unknown;
                    Log?.Invoke("condition: the player's pick ends with its event");
                }
            }
        }

        /// <summary>The condition now, or null when nothing said it. <paramref name="championship"/>: what the races box follows, when there is one.</summary>
        public TrackState? Now(ChampionshipView? championship, DateTime now)
        {
            lock (_lock)
            {
                var race = championship?.Now;
                var read = _read;
                var at = _readAt;
                if (race != null && championship!.SeenAt >= _readAt)
                {
                    // The championship's own race: its routes are known by name, so no length is asked of the laps.
                    var track = new TrackState(race.Conditions.Season, race.Conditions.Weather);
                    read = track.Surface == TrackSurface.Unknown ? null : track;
                    at = championship.SeenAt;
                }
                // The pick stands over what was read before it, and wherever nothing was read.
                if (_pick != TrackSurface.Unknown && (read == null || _pickAt >= at)) return new TrackState(null, null, _pick);
                return read;
            }
        }
    }
}
