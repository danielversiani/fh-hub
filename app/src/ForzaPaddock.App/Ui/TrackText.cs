using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>The track's condition in words (ADR-0042): what counts for the records first, then what the screen said.</summary>
    internal static class TrackText
    {
        /// <summary>"Seco (verão, limpo)", "Neve (inverno)", "Chuva"; "" when not known.</summary>
        public static string Of(TrackState? track)
        {
            if (track == null) return "";
            var said = new List<string>();
            if (track.Season.HasValue) said.Add(T.Get("races.season." + track.Season).ToLower(T.Culture));
            if (track.Weather.HasValue) said.Add(T.Get("races.weather." + track.Weather).ToLower(T.Culture));
            var surface = T.Get("track." + track.Surface);
            return said.Count == 0 ? surface : surface + " (" + string.Join(", ", said) + ")";
        }
    }
}
