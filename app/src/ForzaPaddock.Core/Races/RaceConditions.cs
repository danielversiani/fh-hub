using System;
using System.Collections.Generic;
using System.Text;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Races
{
    public enum RaceSeason { Spring, Summer, Autumn, Winter }

    /// <summary>The time of day a race starts at, as finely as the game says it.</summary>
    public enum RaceTime { Sunrise, Morning, Midday, EarlyAfternoon, Afternoon, LateAfternoon, Sunset, Evening, Night }

    public enum RaceWeather { Clear, PartlyCloudy, Cloudy, LightRain, Rain, HeavyRain, Storm, Fog, Snow, Blizzard }

    /// <summary>
    /// A race's season, time of day and weather (the owner, 2026-12-19: "através da leitura da tela qual o estado da pista
    /// (inverno, primavera, verão. Se vai ter chuva, neblina, etc...)"). The sign-up says the three on one line under each
    /// route ("Summer / Late Afternoon / Clear"). A part not read stays null: nothing here is guessed.
    /// </summary>
    public struct RaceConditions : IEquatable<RaceConditions>
    {
        public RaceSeason? Season;
        public RaceTime? Time;
        public RaceWeather? Weather;

        public bool Any => Season.HasValue || Time.HasValue || Weather.HasValue;

        /// <summary>What is missing here, from another read of the same race.</summary>
        public void Fill(RaceConditions read)
        {
            Season ??= read.Season;
            Time ??= read.Time;
            Weather ??= read.Weather;
        }

        /// <summary>
        /// Another read of the sign-up on screen (the review of 2026-12-19: the first read was kept for the whole championship,
        /// and it can come from a sign-up still sliding in). What was missing comes in at once; a part that differs takes the
        /// place of the one shown when two reads say the same, so one bad read changes nothing. A part not read takes nothing away.
        /// </summary>
        /// <param name="waiting">What the last read said that is not what is shown; kept between the calls.</param>
        internal void Settle(RaceConditions read, ref RaceConditions waiting)
        {
            Season = Settled(Season, read.Season, ref waiting.Season);
            Time = Settled(Time, read.Time, ref waiting.Time);
            Weather = Settled(Weather, read.Weather, ref waiting.Weather);
        }

        private static TValue? Settled<TValue>(TValue? shown, TValue? read, ref TValue? waiting) where TValue : struct
        {
            if (!read.HasValue) return shown;
            var same = EqualityComparer<TValue?>.Default;
            if (!shown.HasValue || same.Equals(shown, read) || same.Equals(waiting, read))
            {
                waiting = null;
                return read;
            }
            waiting = read;
            return shown;
        }

        /// <summary>A part that both read, and read differently: two different races.</summary>
        internal bool Differs(RaceConditions other) =>
            (Season.HasValue && other.Season.HasValue && Season != other.Season) || (Time.HasValue && other.Time.HasValue && Time != other.Time)
            || (Weather.HasValue && other.Weather.HasValue && Weather != other.Weather);

        public bool Equals(RaceConditions other) => Season == other.Season && Time == other.Time && Weather == other.Weather;
        public override bool Equals(object? obj) => obj is RaceConditions other && Equals(other);
        public override int GetHashCode() => ((Season.HasValue ? (int)Season.Value + 1 : 0) * 31 + (Time.HasValue ? (int)Time.Value + 1 : 0)) * 31 + (Weather.HasValue ? (int)Weather.Value + 1 : 0);

        /// <summary>"Summer/Evening/Cloudy", "?" for a part not read: for the races log (the app's own words, never what the OCR read).</summary>
        public override string ToString() => (Season?.ToString() ?? "?") + "/" + (Time?.ToString() ?? "?") + "/" + (Weather?.ToString() ?? "?");

        // The game's words. English as on the owner's prints of 2026-12-04 (Summer, Winter; Sunrise, Morning, Early Afternoon,
        // Late Afternoon, Evening; Clear, Cloudy), the others of each list and all the Portuguese ones the natural words,
        // not confirmed on a screen.
        private static readonly (string word, RaceSeason value)[] Seasons = Folded(
            ("Spring", RaceSeason.Spring), ("Primavera", RaceSeason.Spring),
            ("Summer", RaceSeason.Summer), ("Verão", RaceSeason.Summer),
            ("Autumn", RaceSeason.Autumn), ("Fall", RaceSeason.Autumn), ("Outono", RaceSeason.Autumn),
            ("Winter", RaceSeason.Winter), ("Inverno", RaceSeason.Winter));

        /// <summary>The season a word of the line names ("Summer Season", "Temporada de verão"), or null (ADR-0042: the Rivals page).</summary>
        public static RaceSeason? SeasonIn(string line)
        {
            foreach (var word in line.Split(new[] { ' ', '/', '|', '\\', ',', '.', ':', ';', '-', '(', ')' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var text = Fold(word);
                foreach (var (season, value) in Seasons)
                    if (text == season || (season.Length >= 6 && Math.Abs(text.Length - season.Length) <= 1 && RouteNames.Distance(text, season) == 1)) return value;
            }
            return null;
        }

        private static readonly (string word, RaceTime value)[] Times = Folded(
            ("Sunrise", RaceTime.Sunrise), ("Dawn", RaceTime.Sunrise), ("Amanhecer", RaceTime.Sunrise), ("Nascer do sol", RaceTime.Sunrise), ("Alvorada", RaceTime.Sunrise),
            ("Morning", RaceTime.Morning), ("Early Morning", RaceTime.Morning), ("Late Morning", RaceTime.Morning), ("Mid Morning", RaceTime.Morning),
            ("Manhã", RaceTime.Morning), ("Início da manhã", RaceTime.Morning), ("Começo da manhã", RaceTime.Morning), ("Fim da manhã", RaceTime.Morning), ("Final da manhã", RaceTime.Morning),
            ("Midday", RaceTime.Midday), ("Noon", RaceTime.Midday), ("Meio-dia", RaceTime.Midday),
            ("Early Afternoon", RaceTime.EarlyAfternoon), ("Início da tarde", RaceTime.EarlyAfternoon), ("Começo da tarde", RaceTime.EarlyAfternoon),
            ("Afternoon", RaceTime.Afternoon), ("Mid Afternoon", RaceTime.Afternoon), ("Tarde", RaceTime.Afternoon), ("Meio da tarde", RaceTime.Afternoon),
            ("Late Afternoon", RaceTime.LateAfternoon), ("Fim da tarde", RaceTime.LateAfternoon), ("Fim de tarde", RaceTime.LateAfternoon), ("Final da tarde", RaceTime.LateAfternoon),
            ("Sunset", RaceTime.Sunset), ("Pôr do sol", RaceTime.Sunset), ("Entardecer", RaceTime.Sunset),
            ("Evening", RaceTime.Evening), ("Early Evening", RaceTime.Evening), ("Late Evening", RaceTime.Evening), ("Dusk", RaceTime.Evening), ("Anoitecer", RaceTime.Evening),
            ("Night", RaceTime.Night), ("Late Night", RaceTime.Night), ("Midnight", RaceTime.Night), ("Noite", RaceTime.Night), ("Meia-noite", RaceTime.Night), ("Madrugada", RaceTime.Night));

        private static readonly (string word, RaceWeather value)[] Weathers = Folded(
            ("Clear", RaceWeather.Clear), ("Sunny", RaceWeather.Clear), ("Limpo", RaceWeather.Clear), ("Céu limpo", RaceWeather.Clear), ("Ensolarado", RaceWeather.Clear),
            ("Partly Cloudy", RaceWeather.PartlyCloudy), ("Parcialmente nublado", RaceWeather.PartlyCloudy),
            ("Cloudy", RaceWeather.Cloudy), ("Overcast", RaceWeather.Cloudy), ("Nublado", RaceWeather.Cloudy), ("Encoberto", RaceWeather.Cloudy),
            ("Light Rain", RaceWeather.LightRain), ("Drizzle", RaceWeather.LightRain), ("Chuva fraca", RaceWeather.LightRain), ("Chuva leve", RaceWeather.LightRain), ("Chuvisco", RaceWeather.LightRain), ("Garoa", RaceWeather.LightRain),
            ("Rain", RaceWeather.Rain), ("Rainy", RaceWeather.Rain), ("Raining", RaceWeather.Rain), ("Chuva", RaceWeather.Rain), ("Chuvoso", RaceWeather.Rain),
            ("Heavy Rain", RaceWeather.HeavyRain), ("Chuva forte", RaceWeather.HeavyRain), ("Chuva intensa", RaceWeather.HeavyRain),
            ("Storm", RaceWeather.Storm), ("Stormy", RaceWeather.Storm), ("Thunderstorm", RaceWeather.Storm), ("Tempestade", RaceWeather.Storm), ("Trovoada", RaceWeather.Storm), ("Trovoadas", RaceWeather.Storm),
            ("Fog", RaceWeather.Fog), ("Foggy", RaceWeather.Fog), ("Mist", RaceWeather.Fog), ("Misty", RaceWeather.Fog), ("Neblina", RaceWeather.Fog), ("Nevoeiro", RaceWeather.Fog), ("Névoa", RaceWeather.Fog),
            ("Snow", RaceWeather.Snow), ("Snowy", RaceWeather.Snow), ("Snowing", RaceWeather.Snow), ("Light Snow", RaceWeather.Snow), ("Heavy Snow", RaceWeather.Snow), ("Neve", RaceWeather.Snow), ("Nevando", RaceWeather.Snow),
            ("Blizzard", RaceWeather.Blizzard), ("Snowstorm", RaceWeather.Blizzard), ("Nevasca", RaceWeather.Blizzard), ("Tempestade de neve", RaceWeather.Blizzard));

        /// <summary>
        /// The three parts of a line ("Summer / Late Afternoon / Clear"), whatever the OCR made of the slashes ("I", "l", "1",
        /// "|", or nothing) and of a letter or two. The season comes first; a line with none the app knows is taken only with
        /// both a time and a weather it knows.
        /// </summary>
        public static RaceConditions Read(string text)
        {
            var found = new RaceConditions();
            var line = Fold(text);
            if (line.Length < 3) return found;
            if (Starts(line, Seasons, out var season, out var used))
            {
                found.Season = season;
                ReadRest(line.Substring(used), ref found);
                return found;
            }
            // A season in another language, misread or cut off: the other two, only where both are there. The longest time of
            // day wins: "late afternoon" holds an "afternoon" (the review of 2026-12-19). Letters may be wrong only at the start.
            var most = int.MinValue;
            for (var at = 0; at < line.Length - 5; at++)
            {
                var rest = line.Substring(at);
                if (!Starts(rest, Times, out var time, out used, exact: at > 0, out var timeScore) || timeScore <= most
                    || !AfterSlash(rest.Substring(used), Weathers, exact: true, out var weather, out _, out var weatherScore)) continue;
                // "Light rain" alone is a weather, not "night, rain".
                if (at == 0 && Starts(rest, Weathers, out _, out _, exact: true, out var alone) && alone >= timeScore + weatherScore) continue;
                most = timeScore;
                found.Time = time;
                found.Weather = weather;
            }
            return found;
        }

        /// <summary>The time of day and the weather after the season, each with a slash read as a letter before it or not.</summary>
        private static void ReadRest(string rest, ref RaceConditions found)
        {
            var hasTime = AfterSlash(rest, Times, exact: false, out var time, out var used, out var score);
            RaceWeather? after = null;
            if (hasTime && AfterSlash(rest.Substring(used), Weathers, exact: false, out var weather, out _, out var weatherScore))
            {
                after = weather;
                score += weatherScore;
            }
            // The time not read, the weather right after the season: "light rain" is one letter away from "night, rain", and
            // the reading with the most letters right wins (the review of 2026-12-19).
            if (AfterSlash(rest, Weathers, exact: false, out var alone, out _, out var aloneScore) && (!hasTime || aloneScore > score))
            {
                found.Weather = alone;
                return;
            }
            if (hasTime)
            {
                found.Time = time;
                found.Weather = after;
                return;
            }
            // A time the app does not know: the weather is what ends the line.
            for (var at = 0; at < rest.Length - 2; at++)
                if (Starts(rest.Substring(at), Weathers, out var last, out var length, exact: true) && at + length == rest.Length)
                {
                    found.Weather = last;
                    return;
                }
        }

        private static bool AfterSlash<TValue>(string text, (string word, TValue value)[] words, bool exact, out TValue value, out int used, out int score)
        {
            var found = Starts(text, words, out value, out used, exact, out score);
            if (text.Length < 2 || Slashes.IndexOf(text[0]) < 0
                || !Starts(text.Substring(1), words, out var other, out var otherUsed, exact, out var otherScore) || otherScore <= score) return found;
            value = other;
            used = otherUsed + 1;
            score = otherScore;
            return true;
        }

        /// <summary>What a slash is read as, once folded (I, l and 1 are all "L").</summary>
        private const string Slashes = "LJ7V";

        private static bool Starts<TValue>(string text, (string word, TValue value)[] words, out TValue value, out int used, bool exact = false) =>
            Starts(text, words, out value, out used, exact, out _);

        /// <summary>The word a text starts with: the longest with the fewest letters wrong (one in five letters or more, two in eight).</summary>
        private static bool Starts<TValue>(string text, (string word, TValue value)[] words, out TValue value, out int used, bool exact, out int score)
        {
            value = default!;
            used = 0;
            score = int.MinValue;
            foreach (var (word, means) in words)
            {
                if (text.StartsWith(word, StringComparison.Ordinal))
                {
                    if (word.Length * 4 <= score) continue;
                    score = word.Length * 4;
                    value = means;
                    used = word.Length;
                    continue;
                }
                if (exact) continue;
                var allowed = word.Length >= 8 ? 2 : word.Length >= 5 ? 1 : 0;
                if (allowed == 0) continue;
                // As many letters as the word first: "afternoom" is that, not "afternoo" with an "m" left for the weather.
                for (var i = 0; i < 3; i++)
                {
                    var length = word.Length + (i == 0 ? 0 : i == 1 ? -1 : 1);
                    if (length > text.Length) continue;
                    var wrong = RouteNames.Distance(text.Substring(0, length), word);
                    if (wrong == 0 || wrong > allowed) continue;
                    var points = word.Length * 4 - wrong * 10;
                    if (points <= score) continue;
                    score = points;
                    value = means;
                    used = length;
                }
            }
            return score > int.MinValue;
        }

        private static (string word, TValue value)[] Folded<TValue>(params (string word, TValue value)[] words)
        {
            for (var i = 0; i < words.Length; i++) words[i].word = Fold(words[i].word);
            return words;
        }

        /// <summary>Letters and digits only, in capitals without accents, the ones the OCR mixes up made the same.</summary>
        private static string Fold(string text)
        {
            var folded = new StringBuilder(text.Length);
            foreach (var c in ScreenParser.Normalize(text))
                switch (c)
                {
                    case ' ':
                        break;
                    case 'I':
                    case '1':
                        folded.Append('L');
                        break;
                    case '0':
                        folded.Append('O');
                        break;
                    case '5':
                        folded.Append('S');
                        break;
                    case '8':
                        folded.Append('B');
                        break;
                    default:
                        folded.Append(c);
                        break;
                }
            return folded.ToString();
        }
    }

    /// <summary>
    /// The season from the colour of its square beside a route's name, for a line whose season was not read (a game in a
    /// language the app has no words for). Only the two colours seen on the owner's prints of 2026-12-04: summer's
    /// orange-yellow (255, 182, 0) and winter's light blue (42, 205, 255); any other square says nothing.
    /// </summary>
    public static class SeasonSquare
    {
        /// <summary>Where the square is from the route's name: its left edge and its side, in parts of the screen's height.</summary>
        private const float Left = 0.1083f, Side = 0.0463f;

        public static Box Beside(Box name, float height) => new Box(name.X - Left * height, name.Y, Side * height, Side * height);

        /// <summary>The season whose colour is nearly all around the square's drawing, or null.</summary>
        public static RaceSeason? Find(byte[] bgra, int width, int height, int stride, Box square)
        {
            if (square.X < 0 || square.Y < 0 || square.Right >= width || square.Bottom >= height || square.Width < 6) return null;
            int summer = 0, winter = 0, all = 0;
            // Along two rings near the square's edges: the drawing is in the middle.
            foreach (var inset in new[] { 0.1f, 0.16f })
                for (var i = 0; i <= 8; i++)
                {
                    var along = inset + (1f - 2f * inset) * i / 8f;
                    Look(along, inset);
                    Look(along, 1f - inset);
                    Look(inset, along);
                    Look(1f - inset, along);
                }
            if (summer >= all * 0.85f) return RaceSeason.Summer;
            return winter >= all * 0.85f ? RaceSeason.Winter : (RaceSeason?)null;

            void Look(float x, float y)
            {
                var at = (int)(square.Y + y * square.Height) * stride + (int)(square.X + x * square.Width) * 4;
                if (at < 0 || at + 2 >= bgra.Length) return;
                int b = bgra[at], g = bgra[at + 1], r = bgra[at + 2];
                all++;
                if (r >= 225 && g >= 150 && g <= 212 && b <= 70) summer++;
                else if (r <= 95 && g >= 175 && g <= 235 && b >= 220) winter++;
            }
        }
    }
}
