using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>
    /// A piece of a speedometer that the player can move, resize and hide inside its box (the owner's
    /// request of 2026-12-08: "na parte de dentro fica livre pra organizar do jeito que cabe, sem distorcer o
    /// elemento"). Each model has its own set (<see cref="SpeedoDesign.PartsOf"/>); the box itself and its
    /// plate stay where they are.
    /// </summary>
    public enum SpeedoPart
    {
        /// <summary>The rev counter: its arc, dial, oval, bar or column, with its scale and needle.</summary>
        Tach,
        /// <summary>Twin's speed gauge (its numbers are <see cref="Speed"/>).</summary>
        SpeedDial,
        /// <summary>The speed in numbers, with its unit.</summary>
        Speed,
        /// <summary>The gear, with its frame or ring and the shift arrows.</summary>
        Gear,
        ShiftLights,
        /// <summary>TC, ABS and STAB (and Legacy's LC).</summary>
        Assists,
        Pedals,
        /// <summary>The RPM in numbers.</summary>
        Rpm,
        Power,
        Boost,
        Clock,
        /// <summary>The small dial on the upper left (Legacy's; every model's since 2026-12-15).</summary>
        DialTop,
        /// <summary>The small dial on the lower left.</summary>
        DialBottom,
        /// <summary>Painel's right paddle (shift up).</summary>
        PaddleUp,
        /// <summary>Painel's left paddle (shift down).</summary>
        PaddleDown,
    }

    /// <summary>Where the player put a piece: its centre and size, or that it is hidden.</summary>
    [DataContract]
    public sealed class SpeedoPlace
    {
        [DataMember(Order = 1)] public string part = "";
        /// <summary>Moved or resized: <see cref="x"/>, <see cref="y"/> and <see cref="size"/> say where.</summary>
        [DataMember(Order = 2)] public bool moved;
        /// <summary>The piece's centre, in the speedometer's own units: 300 across, 300 × Aspect down.</summary>
        [DataMember(Order = 3)] public float x;
        [DataMember(Order = 4)] public float y;
        /// <summary>Its size against the model's own (1 = as the model draws it); the same both ways, never stretched.</summary>
        [DataMember(Order = 5)] public float size = 1f;
        /// <summary>Hidden (only for pieces without a "show" option: the rev counter, Twin's speed gauge, the paddles).</summary>
        [DataMember(Order = 6)] public bool hidden;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            part = "";
            size = 1f;
        }

        public SpeedoPart? Part => Enum.TryParse(part, true, out SpeedoPart p) && Enum.IsDefined(typeof(SpeedoPart), p) ? p : (SpeedoPart?)null;
    }

    public sealed partial class SpeedoDesign
    {
        /// <summary>The smallest and largest size a piece can have, against the model's own.</summary>
        public const float MinPartSize = 0.25f;
        public const float MaxPartSize = 4f;

        /// <summary>The speedometer's own width, in its units (every model is drawn 300 across).</summary>
        public const float Units = 300f;

        private static readonly SpeedoPart[] Common = { SpeedoPart.Tach, SpeedoPart.Speed, SpeedoPart.Gear, SpeedoPart.ShiftLights, SpeedoPart.Assists, SpeedoPart.Pedals,
                                                        SpeedoPart.Rpm, SpeedoPart.Power, SpeedoPart.Boost, SpeedoPart.Clock };

        private static readonly SpeedoPart[] Dials = { SpeedoPart.DialTop, SpeedoPart.DialBottom };

        /// <summary>The pieces a model has, in the order the tray lists them. The small dials are every model's since 2026-12-15.</summary>
        public static IReadOnlyList<SpeedoPart> PartsOf(SpeedoLayout layout)
        {
            switch (layout)
            {
                case SpeedoLayout.Light:
                    // Its pieces go in the model's own fields.
                    return new SpeedoPart[0];
                case SpeedoLayout.Twin:
                    return new[] { SpeedoPart.Tach, SpeedoPart.SpeedDial }.Concat(Common.Skip(1)).Concat(Dials).ToArray();
                case SpeedoLayout.Panel:
                    return Common.Concat(Dials).Concat(new[] { SpeedoPart.PaddleUp, SpeedoPart.PaddleDown }).ToArray();
                default:
                    return Common.Concat(Dials).ToArray();
            }
        }

        public IReadOnlyList<SpeedoPart> Parts => PartsOf(Layout);

        /// <summary>Whether a piece is kept hidden by the tray rather than by a "show" option.</summary>
        public static bool HiddenByTray(SpeedoPart part) =>
            part == SpeedoPart.Tach || part == SpeedoPart.SpeedDial || part == SpeedoPart.PaddleUp || part == SpeedoPart.PaddleDown;

        /// <summary>Where the player put a piece, when they moved it (null: where the model puts it).</summary>
        public SpeedoPlace? PlaceOf(SpeedoPart part)
        {
            foreach (var p in places)
                if (p.moved && p.Part == part) return p;
            return null;
        }

        /// <summary>Puts a piece's centre at (<paramref name="x"/>, <paramref name="y"/>) in the speedometer's units, at a size against the model's own.</summary>
        public void Move(SpeedoPart part, float x, float y, float size)
        {
            var place = Entry(part);
            place.moved = true;
            place.x = x;
            place.y = y;
            place.size = Clamp(size, MinPartSize, MaxPartSize);
        }

        /// <summary>Puts a piece back where the model puts it.</summary>
        public void Unmove(SpeedoPart part)
        {
            foreach (var p in places)
                if (p.Part == part) p.moved = false;
            CleanPlaces();
        }

        /// <summary>Every piece back where the model puts it, the hidden ones shown again, and the box's own size.</summary>
        public void ResetPlaces()
        {
            places.Clear();
            placesAspect = 0f;
            placesLayout = "";
        }

        /// <summary>Whether a piece is on the speedometer (its "show" option, or not hidden by the tray).</summary>
        public bool Shows(SpeedoPart part)
        {
            switch (part)
            {
                case SpeedoPart.Speed: return showSpeed;
                case SpeedoPart.Gear: return showGear;
                case SpeedoPart.ShiftLights: return showShiftLights;
                // Legacy's ring: LC and ABS with the ABS light; TC and STAB, each with its own light, only with the
                // ring's two more pieces.
                case SpeedoPart.Assists:
                    return Layout == SpeedoLayout.Legacy ? showAbs || ringChips && (showTc || showStability) : showTc || showAbs || showStability;
                case SpeedoPart.Pedals: return showPedals;
                case SpeedoPart.Rpm: return showRpm;
                case SpeedoPart.Power: return showPower;
                case SpeedoPart.Boost: return showBoost;
                case SpeedoPart.Clock: return Clock != SpeedoClock.Off;
                case SpeedoPart.DialTop: return DialTop != SpeedoSatellite.None;
                case SpeedoPart.DialBottom: return DialBottom != SpeedoSatellite.None;
                case SpeedoPart.PaddleUp:
                case SpeedoPart.PaddleDown:
                    return showShiftArrow && !HiddenInTray(part);
                default:
                    return !HiddenInTray(part);
            }
        }

        /// <summary>
        /// Shows or hides a piece: its "show" option when it has one (so the tray and the boxes on the side
        /// always agree), the tray's mark otherwise.
        /// </summary>
        public void Show(SpeedoPart part, bool on)
        {
            switch (part)
            {
                case SpeedoPart.Speed: showSpeed = on; break;
                case SpeedoPart.Gear: showGear = on; break;
                case SpeedoPart.ShiftLights: showShiftLights = on; break;
                case SpeedoPart.Assists:
                    showTc = on;
                    showAbs = on;
                    showStability = on;
                    if (Layout == SpeedoLayout.Legacy && !on) ringChips = false;
                    break;
                case SpeedoPart.Pedals: showPedals = on; break;
                case SpeedoPart.Rpm: showRpm = on; break;
                case SpeedoPart.Power: showPower = on; break;
                case SpeedoPart.Boost: showBoost = on; break;
                case SpeedoPart.Clock:
                    if (!on) Clock = SpeedoClock.Off;
                    else if (Clock == SpeedoClock.Off) Clock = SpeedoClock.Real;
                    break;
                case SpeedoPart.DialTop:
                    if (!on) SetDial(part, SpeedoSatellite.None);
                    else if (DialTop == SpeedoSatellite.None) SetDial(part, SpeedoSatellite.Boost);
                    break;
                case SpeedoPart.DialBottom:
                    if (!on) SetDial(part, SpeedoSatellite.None);
                    else if (DialBottom == SpeedoSatellite.None) SetDial(part, SpeedoSatellite.GForce);
                    break;
                default:
                    if (on && (part == SpeedoPart.PaddleUp || part == SpeedoPart.PaddleDown)) showShiftArrow = true;
                    if (on)
                    {
                        foreach (var p in places)
                            if (p.Part == part) p.hidden = false;
                    }
                    else Entry(part).hidden = true;
                    break;
            }
            CleanPlaces();
        }

        /// <summary>
        /// Sets the small dial on top (<see cref="SpeedoPart.DialTop"/>) or below (2026-12-15). Beside a model other than
        /// Legacy, the dials make room by drawing the model smaller in a box whose size is locked; the pieces the player
        /// moved go with the model, so they stay where they were on it (the dials' own places stay where they are).
        /// </summary>
        public void SetDial(SpeedoPart part, SpeedoSatellite kind)
        {
            var height = Units * Aspect;
            var before = ModelFrame(height);
            if (part == SpeedoPart.DialBottom) DialBottom = kind;
            else DialTop = kind;
            if (Layout == SpeedoLayout.Legacy || places.Count == 0 || placesAspect <= 0f) return;
            var after = ModelFrame(height);
            foreach (var p in places)
            {
                if (!p.moved || p.Part == SpeedoPart.DialTop || p.Part == SpeedoPart.DialBottom) continue;
                p.x = after.x + (p.x - before.x) / before.scale * after.scale;
                p.y = after.y + (p.y - before.y) / before.scale * after.scale;
            }
            CleanPlaces();
        }

        private bool SameLayout => string.Equals(placesLayout, Layout.ToString(), StringComparison.OrdinalIgnoreCase);

        private bool HiddenInTray(SpeedoPart part)
        {
            foreach (var p in places)
                if (p.hidden && p.Part == part) return true;
            return false;
        }

        /// <summary>The piece's entry, made the first time; the first one locks the box's size.</summary>
        private SpeedoPlace Entry(SpeedoPart part)
        {
            if (places.Count == 0 || !SameLayout)
            {
                // The box as it is now: later options no longer change it.
                places.Clear();
                placesAspect = NaturalAspect;
                placesLayout = Layout.ToString();
            }
            foreach (var p in places)
                if (p.Part == part) return p;
            var place = new SpeedoPlace { part = part.ToString() };
            places.Add(place);
            return place;
        }

        /// <summary>
        /// Drops what does not belong: pieces of another model, unknown or repeated ones, empty entries;
        /// puts every number back in its range.
        /// </summary>
        private void CleanPlaces()
        {
            places ??= new List<SpeedoPlace>();
            if (!SameLayout) places.Clear();
            var parts = Parts;
            var seen = new HashSet<SpeedoPart>();
            var kept = new List<SpeedoPlace>();
            // The last entry of a piece wins.
            for (var i = places.Count - 1; i >= 0; i--)
            {
                var p = places[i];
                if (p == null || !(p.Part is SpeedoPart part) || !parts.Contains(part) || !seen.Add(part)) continue;
                p.part = part.ToString();
                if (!HiddenByTray(part)) p.hidden = false;
                if (p.moved && (float.IsNaN(p.x) || float.IsInfinity(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.y))) p.moved = false;
                if (!p.moved && !p.hidden) continue;
                kept.Insert(0, p);
            }
            places.Clear();
            places.AddRange(kept);
            if (places.Count == 0)
            {
                placesAspect = 0f;
                placesLayout = "";
                return;
            }
            placesLayout = Layout.ToString();
            if (float.IsNaN(placesAspect) || placesAspect <= 0f) placesAspect = NaturalAspect;
            placesAspect = Clamp(placesAspect, 0.05f, 5f);
            var height = Units * placesAspect;
            foreach (var p in places)
            {
                p.size = Clamp(float.IsNaN(p.size) ? 1f : p.size, MinPartSize, MaxPartSize);
                if (!p.moved) continue;
                // The centre stays inside the box, so a piece can always be grabbed again.
                p.x = Clamp(p.x, 0f, Units);
                p.y = Clamp(p.y, 0f, height);
            }
        }
    }
}
