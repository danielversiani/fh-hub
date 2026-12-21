using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// The cards' numbered labels ("01 VOLTAS", the owner's pick of 2026-12-19): each kind of box has a fixed number, in
    /// the order of the demo he approved (the race HUD first, then the context boxes, the speedometer, the radar and the
    /// car's dynamics), so a box keeps its number whatever the preset shows. The text beside it is the app's short name
    /// for the box, in its language.
    /// </summary>
    public static class CardLabels
    {
        private static readonly BoxKind[] Order =
        {
            BoxKind.Laps,
            BoxKind.Position,
            BoxKind.Times,
            BoxKind.Delta,
            BoxKind.Races,
            BoxKind.Car,
            BoxKind.Tunes,
            BoxKind.Speedometer,
            BoxKind.Radar,
            BoxKind.Tyres,
            BoxKind.Slip,
            BoxKind.Compass,
            BoxKind.Inputs,
            BoxKind.Drift,
            BoxKind.GForce,
            BoxKind.Suspension,
            BoxKind.Pad,
            BoxKind.GhostPad,
            BoxKind.CarNotes,
            BoxKind.Speedometer2,
            BoxKind.Speedometer3,
            BoxKind.Image,
            BoxKind.Image2,
            BoxKind.Image3,
            BoxKind.Image4,
            BoxKind.HudStrip,
        };

        private static readonly Dictionary<BoxKind, int> Numbers = Index();

        private static Dictionary<BoxKind, int> Index()
        {
            var numbers = new Dictionary<BoxKind, int>();
            for (var i = 0; i < Order.Length; i++) numbers[Order[i]] = i + 1;
            // A kind added later without a place here: after the last.
            foreach (BoxKind kind in Enum.GetValues(typeof(BoxKind)))
                if (!numbers.ContainsKey(kind)) numbers[kind] = numbers.Count + 1;
            return numbers;
        }

        /// <summary>The box's number, from 1.</summary>
        public static int NumberOf(BoxKind kind) => Numbers.TryGetValue(kind, out var n) ? n : Numbers.Count + 1;

        /// <summary>The number as the label writes it: two digits ("01", "12").</summary>
        public static string Number(BoxKind kind) => NumberOf(kind).ToString("00", CultureInfo.InvariantCulture);
    }
}
