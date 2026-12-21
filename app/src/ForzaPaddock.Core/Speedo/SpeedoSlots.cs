using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>
    /// More than one speedometer (the owner, 2026-12-13: "dar a possibilidade da pessoa usar mais de um velocímetro,
    /// se ela quiser. Se ela quiser mander o legacy (ou só algumas partes do legacy como os gauges extras) e usar um
    /// outro velocimetro em outro lugar"). Each speedometer is a box kind of its own, so its place, its OBS link and its
    /// opacity work like any box's; each shows a design chosen for it (the first's is the one chosen before). Three at
    /// most, two of them extras (the agent's suggestion, to be confirmed by the owner): each paints up to 60 pictures a
    /// second on the thread that paints every overlay.
    /// </summary>
    public static class SpeedoSlots
    {
        public const int Count = 3;

        /// <summary>The speedometers' box kinds, in the order of their slots (and of their chips on the Speedometer tab).</summary>
        public static IReadOnlyList<BoxKind> Kinds { get; } = new[] { BoxKind.Speedometer, BoxKind.Speedometer2, BoxKind.Speedometer3 };

        /// <summary>Whether a box is a speedometer.</summary>
        public static bool Is(BoxKind kind) => SlotOf(kind) >= 0;

        /// <summary>A speedometer's slot (0 for the first), or -1 for any other box.</summary>
        public static int SlotOf(BoxKind kind)
        {
            switch (kind)
            {
                case BoxKind.Speedometer: return 0;
                case BoxKind.Speedometer2: return 1;
                case BoxKind.Speedometer3: return 2;
                default: return -1;
            }
        }

        /// <summary>The box kind of a slot.</summary>
        public static BoxKind KindOf(int slot)
        {
            if (slot < 0 || slot >= Count) throw new ArgumentOutOfRangeException(nameof(slot));
            return Kinds[slot];
        }

        /// <summary>
        /// The design a slot shows from the name kept for it: the player's design of that name, else the built-in style
        /// of that name, else the first style (no name chosen yet, or the design is gone). Names compare without case.
        /// </summary>
        public static SpeedoDesign Resolve(string? name, IEnumerable<SpeedoDesign> mine) => Resolve(name, mine, true);

        /// <summary>
        /// The same, for an app that may not offer the speedometers of light (2026-12-21: the owner's edition only, for now; a
        /// paid version may come later): with <paramref name="light"/> false a design made of light, the player's or built in,
        /// counts as gone, so the slot shows the first style (never a light one) and nothing breaks or stays empty.
        /// </summary>
        public static SpeedoDesign Resolve(string? name, IEnumerable<SpeedoDesign> mine, bool light) =>
            Resolve(name, mine, d => light || !IsLight(d));

        /// <summary>
        /// The same with the designs an app offers told one by one (2026-12-21: the betas offer one model of light, the owner's
        /// edition all of them): a design not <paramref name="offered"/> counts as gone.
        /// </summary>
        public static SpeedoDesign Resolve(string? name, IEnumerable<SpeedoDesign> mine, Func<SpeedoDesign, bool> offered)
        {
            bool Allowed(SpeedoDesign d) => offered(d);
            var found = mine.FirstOrDefault(d => Same(d.name, name) && Allowed(d)) ?? SpeedoStyles.Find(name);
            if (found != null && Allowed(found)) return found;
            return SpeedoStyles.BuiltIn.First(Allowed);
        }

        /// <summary>A design made of light (<see cref="SpeedoLayout.Light"/>), whatever its file says of its model.</summary>
        public static bool IsLight(SpeedoDesign d) => d.Layout == SpeedoLayout.Light || d.light != null;

        /// <summary>The model of a design made of light (1, 2, …), 0 for any other.</summary>
        public static int LightModel(SpeedoDesign d) => IsLight(d) ? d.light?.model ?? 0 : 0;

        /// <summary>
        /// What the bench of a slot does at the first change to the design it shows: <c>copy</c> makes a copy of the
        /// player's and changes that instead, and <c>useHere</c> puts the copy on this slot's speedometer. A built-in
        /// style is always copied (it never changes). A design another speedometer turned on shows is copied too, so one
        /// speedometer's bench never changes what another one shows (the agent's suggestion, to be confirmed). The copy
        /// takes the design's place on this speedometer only when this one showed it; otherwise it only joins the
        /// player's designs, and nothing changes on screen until "use" puts it somewhere. With only the first
        /// speedometer turned on and its own bench (slot 0), this is the rule from before: only built-in styles are
        /// copied. On the bench of a speedometer that is off, a design the first one shows is copied too.
        /// </summary>
        /// <param name="shownBySlot">The design each slot shows now.</param>
        /// <param name="slotOn">Whether each slot's speedometer is in the preset in use.</param>
        public static (bool copy, bool useHere) FirstEdit(SpeedoDesign shown, int slot, IReadOnlyList<SpeedoDesign> shownBySlot, IReadOnlyList<bool> slotOn)
        {
            var elsewhere = false;
            for (var s = 0; s < shownBySlot.Count; s++)
                if (s != slot && s < slotOn.Count && slotOn[s] && ReferenceEquals(shownBySlot[s], shown)) elsewhere = true;
            var copy = shown.BuiltIn || elsewhere;
            var here = slot >= 0 && slot < shownBySlot.Count && ReferenceEquals(shownBySlot[slot], shown);
            return (copy, copy && here);
        }

        /// <summary>The slots another speedometer turned on shows this design in (for the bench's note); empty when none.</summary>
        public static IReadOnlyList<int> ShownElsewhere(SpeedoDesign shown, int slot, IReadOnlyList<SpeedoDesign> shownBySlot, IReadOnlyList<bool> slotOn)
        {
            var list = new List<int>();
            for (var s = 0; s < shownBySlot.Count; s++)
                if (s != slot && s < slotOn.Count && slotOn[s] && ReferenceEquals(shownBySlot[s], shown)) list.Add(s);
            return list;
        }

        /// <summary>The names kept for the slots after a design was renamed: each slot that named it follows it.</summary>
        public static string[] Renamed(IReadOnlyList<string> names, string from, string to) =>
            names.Select(n => from.Length > 0 && Same(n, from) ? to : n).ToArray();

        /// <summary>The names kept for the slots after a design was deleted: a slot that named it goes back to the default ("").</summary>
        public static string[] Deleted(IReadOnlyList<string> names, string name) =>
            names.Select(n => name.Length > 0 && Same(n, name) ? "" : n).ToArray();

        private static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
