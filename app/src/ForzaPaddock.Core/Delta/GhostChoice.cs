using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>
    /// A lap the player chose as a ghost for its track (ADR-0029, stage 3: LABS › Voltas, "Usar como
    /// fantasma nesta pista"): one of their own or another player's. The track is kept with it, by the
    /// same rule that puts laps on one track in the lists (<see cref="LapLibrary.SameTrack"/>).
    /// </summary>
    [DataContract]
    public sealed class GhostPick
    {
#pragma warning disable IDE1006 // the same names as LapInfo's
        /// <summary>The lap's file: the player's own, or <see cref="ImportedLaps.Prefix"/> + name for another player's.</summary>
        [DataMember(Order = 1)] public string file = "";
        [DataMember(Order = 2)] public bool isLap;
        [DataMember(Order = 3)] public double startX;
        [DataMember(Order = 4)] public double startZ;
        [DataMember(Order = 5)] public double distance;
#pragma warning restore IDE1006

        public static GhostPick From(LapInfo lap) =>
            new GhostPick { file = lap.file, isLap = lap.isLap, startX = lap.startX, startZ = lap.startZ, distance = lap.distance };

        public bool SameTrack(LapInfo lap) =>
            LapLibrary.SameTrack(new LapInfo { isLap = isLap, startX = startX, startZ = startZ, distance = distance }, lap);
    }

    /// <summary>What choosing a lap as a ghost did.</summary>
    public enum GhostToggle { Added, Removed, Full }

    /// <summary>The player's chosen ghosts: up to three per track, numbered in the order chosen.</summary>
    public static class GhostPicks
    {
        /// <summary>Ghosts on one track at most (ADR-0029: more would crowd the small map).</summary>
        public const int Max = 3;

        /// <summary>The lap's number among its track's ghosts (1 to 3), or 0 when it is not one.</summary>
        public static int Number(IReadOnlyList<GhostPick> picks, LapInfo lap)
        {
            var n = 0;
            foreach (var p in picks)
            {
                if (!p.SameTrack(lap)) continue;
                n++;
                if (p.file == lap.file) return n;
            }
            return 0;
        }

        /// <summary>The ghosts chosen on the lap's track, in their order.</summary>
        public static List<GhostPick> OnTrackOf(IReadOnlyList<GhostPick> picks, LapInfo lap) => picks.Where(p => p.SameTrack(lap)).ToList();

        /// <summary>Makes the lap a ghost of its track, or stops it being one. A track with three already takes no more.</summary>
        public static GhostToggle Toggle(List<GhostPick> picks, LapInfo lap)
        {
            var index = picks.FindIndex(p => p.file == lap.file);
            if (index >= 0)
            {
                picks.RemoveAt(index);
                return GhostToggle.Removed;
            }
            if (OnTrackOf(picks, lap).Count >= Max) return GhostToggle.Full;
            picks.Add(GhostPick.From(lap));
            return GhostToggle.Added;
        }

        /// <summary>Takes away the ghosts whose lap is gone (deleted); true when any went.</summary>
        public static bool Prune(List<GhostPick> picks, ICollection<string> gone) => picks.RemoveAll(p => gone.Contains(p.file)) > 0;
    }

    /// <summary>
    /// Which ghosts are on the track now (ADR-0029): the ones the player chose for it, in their order, up
    /// to three; with none chosen, the radar's reference (the session best by default). The radar's
    /// reference can also come after the chosen ones, when the player asks.
    /// </summary>
    public static class Ghosts
    {
        private static readonly RefGap[] NoGaps = new RefGap[0];

        public static IReadOnlyList<RefGap> Of(DeltaState s, GhostRef kind, bool alsoReference)
        {
            var chosen = s.Chosen;
            if (chosen.Length == 0)
            {
                var one = GhostRadarReading.Pick(s, kind);
                return one == null ? NoGaps : new[] { one };
            }
            if (!alsoReference || chosen.Length >= GhostPicks.Max) return chosen.Length <= GhostPicks.Max ? chosen : chosen.Take(GhostPicks.Max).ToArray();
            var reference = GhostRadarReading.Pick(s, kind);
            if (reference == null) return chosen;
            var all = new RefGap[chosen.Length + 1];
            Array.Copy(chosen, all, chosen.Length);
            all[chosen.Length] = reference;
            return all;
        }

        /// <summary>The first ghost: the one on the speedometers, the pedals and the close radar.</summary>
        public static RefGap? First(DeltaState s, GhostRef kind) => s.Chosen.Length > 0 ? s.Chosen[0] : GhostRadarReading.Pick(s, kind);

        /// <summary>
        /// The colour of ghost <paramref name="index"/> (0 first): the ghost colour, then lighter shades of
        /// it for the 2nd and 3rd (ADR-0029), so they follow the player's choice of colour.
        /// </summary>
        public static string Shade(string colour, int index)
        {
            if (index <= 0 || !SpeedoColour.TryParse(colour, out var c)) return colour;
            var toWhite = index == 1 ? 0.38f : 0.62f;
            byte Mix(byte v) => (byte)Math.Round(v + (255 - v) * toWhite);
            var a = (byte)(c >> 24);
            var r = Mix((byte)(c >> 16));
            var g = Mix((byte)(c >> 8));
            var b = Mix((byte)c);
            return SpeedoColour.Text(((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b);
        }
    }
}
