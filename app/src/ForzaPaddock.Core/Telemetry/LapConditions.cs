using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Races;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// The state of the track that makes laps comparable (ADR-0042; the owner, 2026-12-22: records split by condition, dry
    /// and snow no longer in one record). <see cref="Unknown"/> is a lap from before 2026-12-22 or one whose screen was not
    /// read: never guessed.
    /// </summary>
    public enum TrackSurface { Unknown, Dry, Wet, Snow }

    /// <summary>
    /// What is known of the track a lap is driven on: the season and weather the game's screens said, or the state the player
    /// picked when nothing was read. Never changed once made, so any thread may hold it.
    /// </summary>
    public sealed class TrackState
    {
        /// <summary>A lap's length may differ this much from the one the screen said.</summary>
        public const float KmSlack = 0.06f;

        public TrackState(RaceSeason? season, RaceWeather? weather, TrackSurface picked = TrackSurface.Unknown, IReadOnlyList<double>? lengths = null)
        {
            Season = season;
            Weather = weather;
            Surface = SurfaceOf(season, weather);
            if (Surface == TrackSurface.Unknown) Surface = picked;
            Lengths = lengths ?? new double[0];
            Picked = picked != TrackSurface.Unknown && !season.HasValue && !weather.HasValue;
        }

        /// <summary>The player's own pick, not a reading.</summary>
        public bool Picked { get; }

        public RaceSeason? Season { get; }
        public RaceWeather? Weather { get; }
        public TrackSurface Surface { get; }
        /// <summary>The lap lengths (km) the screen allows; empty when it said none. A finished lap of another length was not this event's.</summary>
        public IReadOnlyList<double> Lengths { get; }

        /// <summary>
        /// Snow when it snows or in winter; wet in any rain; dry otherwise, once the season or the weather is known (the
        /// agent's reading: the Rivals page says the season alone, and a summer with no weather said counts as dry).
        /// </summary>
        public static TrackSurface SurfaceOf(RaceSeason? season, RaceWeather? weather)
        {
            if (weather == RaceWeather.Snow || weather == RaceWeather.Blizzard || season == RaceSeason.Winter) return TrackSurface.Snow;
            if (weather == RaceWeather.LightRain || weather == RaceWeather.Rain || weather == RaceWeather.HeavyRain || weather == RaceWeather.Storm) return TrackSurface.Wet;
            return season.HasValue || weather.HasValue ? TrackSurface.Dry : TrackSurface.Unknown;
        }

        /// <summary>Whether a lap of so many metres can be of the event the screen showed.</summary>
        public bool Fits(float metres)
        {
            if (Lengths.Count == 0 || !(metres > 0f)) return true;
            foreach (var km in Lengths)
                if (Math.Abs(metres / 1000.0 - km) <= Math.Max(0.1, km * KmSlack)) return true;
            return false;
        }

        /// <summary>From the words a file keeps; a word the app does not know counts as not said (files come from other players too).</summary>
        public static TrackState? Of(string? season, string? weather, string? surface)
        {
            var state = new TrackState(Parse<RaceSeason>(season), Parse<RaceWeather>(weather), Parse<TrackSurface>(surface) ?? TrackSurface.Unknown);
            return state.Surface == TrackSurface.Unknown ? null : state;
        }

        internal static T? Parse<T>(string? word) where T : struct
        {
            if (string.IsNullOrEmpty(word)) return null;
            foreach (var name in Enum.GetNames(typeof(T)))
                if (name == word) return (T)Enum.Parse(typeof(T), name);
            return null;
        }

        /// <summary>
        /// The state in three characters for a lap's file name ("c211": season, weather and surface from 1, 0 = not known), so
        /// the lists show it without opening every file.
        /// </summary>
        public string Code() => string.Format(CultureInfo.InvariantCulture, "{0}{1:x}{2}",
            Season.HasValue ? (int)Season.Value + 1 : 0, Weather.HasValue ? (int)Weather.Value + 1 : 0, (int)Surface);

        /// <summary>The state a file name's three characters say, or null.</summary>
        public static TrackState? FromCode(string code)
        {
            if (code == null || code.Length != 3) return null;
            int season = code[0] - '0', surface = code[2] - '0';
            if (!int.TryParse(code.Substring(1, 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var weather)) return null;
            if (season < 0 || season > 4 || weather > 10 || surface < 0 || surface > 3) return null;
            var state = new TrackState(season == 0 ? (RaceSeason?)null : (RaceSeason)(season - 1), weather == 0 ? (RaceWeather?)null : (RaceWeather)(weather - 1), (TrackSurface)surface);
            return state.Surface == TrackSurface.Unknown ? null : state;
        }
    }

    /// <summary>
    /// The "!" beside a reference (the owner, 2026-12-22: the app always compares, and says when the reference lap has no
    /// condition of the track).
    /// </summary>
    public enum ConditionMark
    {
        /// <summary>The same condition, or laps of the same event.</summary>
        None,
        /// <summary>One of the two laps has no condition.</summary>
        NotKnown,
        /// <summary>Both are known and differ (dry against snow).</summary>
        Other,
    }

    public static class ConditionMarks
    {
        public static ConditionMark Of(TrackSurface now, TrackSurface reference) =>
            now == TrackSurface.Unknown || reference == TrackSurface.Unknown ? ConditionMark.NotKnown
            : now == reference ? ConditionMark.None : ConditionMark.Other;
    }
}
