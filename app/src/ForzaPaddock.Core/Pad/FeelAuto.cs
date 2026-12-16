using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>A race's category, for the automatic switch of the feel presets (the owner's three: asfalto, terra and CC).</summary>
    public enum RaceSurface
    {
        /// <summary>Not known: no race read, a route the app does not know, or one of the wristband events.</summary>
        Unknown,
        Asphalt,
        Dirt,
        CrossCountry,
    }

    /// <summary>
    /// A route's category from its name, as the app ships the routes (pnpm app:routes writes ids, names and shapes, not the
    /// surface). The pipeline's routes do have it, from the race type each route is listed under on the public race list
    /// (pipeline/telemetry/routes.ts: Street, Road, Touge and Drag races are road; Dirt; Cross Country; the wristband events
    /// none), and the rule below gives the same answer for every one of the app's 91 routes (the tests list them): "Cross
    /// Country" in the name is cross country; "Scramble" or "Trail" (and "Rally" or "Dirt", none today) is dirt; the rest is
    /// asphalt; except the routes whose name does not say it, listed by id.
    /// </summary>
    public static class RaceSurfaces
    {
        private static readonly Dictionary<string, RaceSurface> ById = new Dictionary<string, RaceSurface>(StringComparer.Ordinal)
        {
            // The two long showcase races whose name does not say their surface.
            ["the-titan"] = RaceSurface.CrossCountry,
            ["the-gauntlet"] = RaceSurface.Dirt,
            // The wristband events: no race type on the list (some cross a beach, a dock or a field).
            ["flight-club"] = RaceSurface.Unknown,
            ["horizon-invitational"] = RaceSurface.Unknown,
            ["horizon-legend"] = RaceSurface.Unknown,
            ["launch-control"] = RaceSurface.Unknown,
            ["mech-my-day"] = RaceSurface.Unknown,
            ["off-piste"] = RaceSurface.Unknown,
            ["pier-pressure"] = RaceSurface.Unknown,
        };

        private static readonly string[] DirtWords = { "scramble", "trail", "rally", "dirt" };

        /// <summary>The category of a route the races box read, or <see cref="RaceSurface.Unknown"/> for none.</summary>
        public static RaceSurface Of(RouteShape? route) => route == null ? RaceSurface.Unknown : Of(route.id, route.name);

        public static RaceSurface Of(string? id, string? name)
        {
            if (id != null && ById.TryGetValue(id, out var known)) return known;
            var words = Words(name);
            if (words.Length == 0) return RaceSurface.Unknown;
            for (var i = 0; i + 1 < words.Length; i++)
                if (words[i] == "cross" && words[i + 1] == "country") return RaceSurface.CrossCountry;
            foreach (var word in words)
                if (Array.IndexOf(DirtWords, word) >= 0) return RaceSurface.Dirt;
            return RaceSurface.Asphalt;
        }

        /// <summary>The name's words in lower case ("Kinkaku-ji Trail" → kinkaku, ji, trail).</summary>
        private static string[] Words(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return new string[0];
            var clean = new char[name!.Length];
            for (var i = 0; i < name.Length; i++) clean[i] = char.IsLetterOrDigit(name[i]) ? char.ToLowerInvariant(name[i]) : ' ';
            return new string(clean).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }

    /// <summary>How the feel presets switch by themselves (the owner, 2026-12-15: "Automático é legal como opção").</summary>
    public enum FeelAutoMode
    {
        /// <summary>Only by the list, the shortcuts and the overlay presets' links (the default).</summary>
        Off,
        /// <summary>One preset for every race (the owner's "perfil global").</summary>
        Global,
        /// <summary>One preset for each category, asphalt, dirt and cross country (the owner's "um perfil pra cada categoria").</summary>
        ByCategory,
    }

    /// <summary>A moment the automatic switch acts at (the agent's suggestion).</summary>
    public enum RaceMoment
    {
        None,
        /// <summary>A race's clock started: a new race, or the same one started again.</summary>
        Start,
        /// <summary>Back in free roam after a race: driving a while without a race clock.</summary>
        FreeRoam,
    }

    /// <summary>
    /// The player's choices for the automatic switch: feel presets by name ("" = none). In <see cref="FeelAutoMode.Global"/>
    /// every race start takes <see cref="Global"/>. In <see cref="FeelAutoMode.ByCategory"/> a race takes its category's
    /// preset, or <see cref="Global"/> when the category has none or is not known; free roam after a race takes
    /// <see cref="Global"/> in both (the agent's suggestions). A switch by hand holds until the next moment.
    /// </summary>
    public sealed class FeelAutoChoices
    {
        public FeelAutoMode Mode;
        public string Global = "";
        public string Asphalt = "";
        public string Dirt = "";
        public string CrossCountry = "";

        /// <summary>A mode's name as the settings keep it; anything else is <see cref="FeelAutoMode.Off"/>.</summary>
        public static FeelAutoMode ModeOf(string? text) =>
            Enum.TryParse<FeelAutoMode>(text, out var mode) && Enum.IsDefined(typeof(FeelAutoMode), mode) ? mode : FeelAutoMode.Off;

        /// <summary>The preset to switch to at <paramref name="moment"/>, or "" to leave the feel as it is.</summary>
        public string Target(RaceMoment moment, RaceSurface surface)
        {
            if (Mode == FeelAutoMode.Off || moment == RaceMoment.None) return "";
            if (Mode == FeelAutoMode.Global || moment == RaceMoment.FreeRoam) return Global ?? "";
            var own = surface == RaceSurface.Asphalt ? Asphalt : surface == RaceSurface.Dirt ? Dirt : surface == RaceSurface.CrossCountry ? CrossCountry : "";
            return string.IsNullOrEmpty(own) ? Global ?? "" : own;
        }
    }

    /// <summary>
    /// Tells, packet by packet, when a race starts and when the player is back in free roam after one, from the Data Out
    /// alone (the rules of <see cref="ChampionshipTracker"/>): the race clock coming on is a start, and so is the distance
    /// going back by a race's worth while it runs (the race started again); one packet without the clock comes at every lap
    /// line, so only a while driving without it ends the race (packets without the car, as in the pause, count for
    /// nothing); driving faster than 10 km/h without the clock for 30 s after a race is free roam. Deterministic: time
    /// comes in. Not thread-safe (the window's timer).
    /// </summary>
    public sealed class RaceMoments
    {
        /// <summary>The clock off this long ends the race (the packet without it at every lap line is no end).</summary>
        public const long ClockOffEnds = 3000;
        /// <summary>Driving without the clock this long after a race is free roam (the tracker's <see cref="ChampionshipTracker.FreeRoamEnds"/>).</summary>
        public const long FreeRoamAfter = 30000;

        private bool _racing;
        private bool _afterRace;
        private float _maxDistance;
        private long _clockOffAt = long.MinValue;
        private long _roamingAt = long.MinValue;

        /// <summary>Forgets everything (the automatic switch turned off).</summary>
        public void Reset()
        {
            _racing = _afterRace = false;
            _clockOffAt = _roamingAt = long.MinValue;
        }

        public RaceMoment Step(Packet p, long nowMs) => Step(p.HasCar, p.InTimedEvent, p.DistanceTraveled, p.SpeedKmh, nowMs);

        /// <param name="timed">The race clock runs (<see cref="Packet.InTimedEvent"/>).</param>
        /// <param name="distance">The distance driven in the event (<see cref="Packet.DistanceTraveled"/>).</param>
        public RaceMoment Step(bool hasCar, bool timed, float distance, float kmh, long nowMs)
        {
            if (timed)
            {
                _clockOffAt = long.MinValue;
                _roamingAt = long.MinValue;
                if (!_racing || distance < _maxDistance - ChampionshipTracker.NewRace)
                {
                    _racing = true;
                    _afterRace = true;
                    _maxDistance = distance;
                    return RaceMoment.Start;
                }
                _maxDistance = Math.Max(_maxDistance, distance);
                return RaceMoment.None;
            }
            // No car: the pause, a menu, photo mode, a loading screen. The game keeps sending those packets, so they
            // neither end the race (a long pause would make the way back a "start" that undoes a switch by hand) nor
            // count towards its end: only a while driving without the clock does.
            if (!hasCar)
            {
                _clockOffAt = long.MinValue;
                return RaceMoment.None;
            }
            if (_racing)
            {
                if (_clockOffAt == long.MinValue) _clockOffAt = nowMs;
                else if (nowMs - _clockOffAt >= ClockOffEnds) _racing = false;
            }
            if (_racing || !_afterRace || kmh <= ChampionshipTracker.FreeRoamKmh) return RaceMoment.None;
            if (_roamingAt == long.MinValue) _roamingAt = nowMs;
            else if (nowMs - _roamingAt >= FreeRoamAfter)
            {
                _afterRace = false;
                _roamingAt = long.MinValue;
                return RaceMoment.FreeRoam;
            }
            return RaceMoment.None;
        }
    }
}
