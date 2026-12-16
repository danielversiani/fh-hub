using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The looks in a preset's snapshot, its "foto" (the owner's decision of 2026-12-14: "cada preset vai guardar um combo
    /// específico de overlays, posições, tamanhos, tipos, e tudo mais. Se quiser usar diferentes velocimetros pra
    /// diferentes contextos, e assim por diante"): the delta bar's look, the ghost radar's, the boxes' background and
    /// opacities, what each box shows (<see cref="BoxOptions"/>, but its <see cref="BoxOptions.AppWide"/> members) and which
    /// design each speedometer shows. Where the boxes sit is the preset's own <see cref="Preset.Boxes"/>.
    /// The speedometers' designs stay one library for every preset (the agent's suggestion): a snapshot keeps only their
    /// names, so editing a design changes it wherever it is used, and a variant is a copy of the design.
    /// </summary>
    [DataContract]
    public sealed class PresetLooks
    {
        [DataMember(Order = 1)] public DeltaBarDesign? DeltaBar;
        [DataMember(Order = 2)] public GhostRadarDesign? Radar;
        /// <summary>The standard boxes' background, the whole box's opacity and each box's own ones.</summary>
        [DataMember(Order = 3)] public BoxStyle? Boxes;
        [DataMember(Order = 4)] public BoxOptions? Options;
        /// <summary>The design each speedometer shows, in slot order (<see cref="SpeedoSlots"/>): its name, "" for the first style.</summary>
        [DataMember(Order = 5)] public string[]? Speedometers;

        /// <summary>
        /// A snapshot of the looks in use now: copies, so changing the live ones later never changes it. The app-wide
        /// members of <paramref name="options"/> come along but are never compared nor put back (<see cref="BoxOptions.AppWide"/>).
        /// </summary>
        public static PresetLooks Capture(DeltaBarDesign deltaBar, GhostRadarDesign radar, BoxStyle boxes, BoxOptions options, IReadOnlyList<string?> speedometers)
        {
            var looks = new PresetLooks
            {
                DeltaBar = Clone(deltaBar),
                Radar = Clone(radar),
                Boxes = Clone(boxes),
                Options = Clone(options),
                Speedometers = Names(speedometers),
            };
            looks.Clean();
            return looks;
        }

        /// <summary>A copy that shares nothing with this one, every part in its range.</summary>
        public PresetLooks Copy()
        {
            var copy = Clone(this);
            copy.Clean();
            return copy;
        }

        /// <summary>
        /// Every part present and in its range: a part a file does not have (written by a later version without it, or
        /// edited by hand) gets its default.
        /// </summary>
        public void Clean()
        {
            DeltaBar ??= new DeltaBarDesign();
            DeltaBar.Clean();
            Radar ??= new GhostRadarDesign();
            Radar.Clean();
            Boxes ??= BoxStyle.Standard();
            Boxes.Clean();
            Options ??= new BoxOptions();
            Options.Clean();
            Speedometers = Names(Speedometers);
        }

        /// <summary>
        /// Puts this snapshot's looks into the live ones, in place (the pages and the boxes keep their references), the
        /// app-wide members of <paramref name="options"/> kept as they are. Gives back the design names for the
        /// speedometers, in slot order.
        /// </summary>
        public string[] ApplyTo(DeltaBarDesign deltaBar, GhostRadarDesign radar, BoxStyle boxes, BoxOptions options)
        {
            var from = Copy();
            CopyFields(from.DeltaBar!, deltaBar);
            CopyFields(from.Radar!, radar);
            CopyFields(from.Boxes!, boxes);
            from.Options!.KeepAppWide(options);
            CopyFields(from.Options, options);
            return from.Speedometers!.ToArray();
        }

        /// <summary>
        /// Whether two snapshots look the same: the app-wide options aside, and the speedometers' names compared
        /// through <paramref name="speedometer"/> (the app gives the design each name shows, so a design deleted since
        /// and the default count as one); without it, the names without case.
        /// </summary>
        public bool Same(PresetLooks other, Func<string, string>? speedometer = null) => Key(speedometer) == other.Key(speedometer);

        /// <summary>The text two snapshots that look the same share (what <see cref="Same"/> compares).</summary>
        public string Key(Func<string, string>? speedometer = null)
        {
            var c = Copy();
            c.Options!.KeepAppWide(new BoxOptions());
            c.Speedometers = c.Speedometers!.Select(n => (speedometer == null ? n : speedometer(n) ?? "").ToLowerInvariant()).ToArray();
            return Json.Write(c, indent: false);
        }

        /// <summary>
        /// The pictures this snapshot shows (the names of the app's copies): the picture boxes' and, since 2026-12-14, the
        /// boxes' background pictures, the delta bar's included.
        /// </summary>
        public IEnumerable<string> Images => ImagesOf(Options, Boxes, DeltaBar);

        /// <summary>The pictures these looks show: the picture boxes', the boxes' backgrounds' and the delta bar's background's.</summary>
        public static IEnumerable<string> ImagesOf(BoxOptions? options, BoxStyle? boxes, DeltaBarDesign? deltaBar)
        {
            var names = new List<string>();
            if (options != null) names.AddRange(ImageBoxes.CleanNames(options.images).Where(n => n.Length > 0));
            if (boxes != null) names.AddRange(boxes.Images);
            if (deltaBar?.box != null) names.AddRange(deltaBar.box.Images);
            return names;
        }

        /// <summary>
        /// The speedometers whose design is gone (deleted, or its file taken away): their slot and the name kept.
        /// <paramref name="exists"/> says whether a design of that name is there (the player's or a built-in style).
        /// </summary>
        public IReadOnlyList<(int slot, string name)> MissingSpeedometers(Func<string, bool> exists)
        {
            var names = Names(Speedometers);
            var missing = new List<(int, string)>();
            for (var slot = 0; slot < names.Length; slot++)
                if (names[slot].Length > 0 && !exists(names[slot])) missing.Add((slot, names[slot]));
            return missing;
        }

        /// <summary>
        /// A design of the library was renamed: the speedometers that showed it follow it (names without case). True when
        /// one did, and the snapshot is to be written again.
        /// </summary>
        public bool RenameSpeedometer(string from, string to)
        {
            var names = Names(Speedometers);
            var renamed = SpeedoSlots.Renamed(names, from, to);
            if (renamed.SequenceEqual(names)) return false;
            Speedometers = renamed;
            return true;
        }

        /// <summary>One name per speedometer, "" for none.</summary>
        public static string[] Names(IReadOnlyList<string?>? names)
        {
            var clean = new string[SpeedoSlots.Count];
            for (var i = 0; i < clean.Length; i++) clean[i] = names != null && i < names.Count ? names[i] ?? "" : "";
            return clean;
        }

        /// <summary>A copy through the files' own format, so it shares no list or nested part with the original.</summary>
        private static T Clone<T>(T value) where T : class =>
            Json.Read<T>(Json.Write(value, indent: false)) ?? throw new InvalidOperationException("A " + typeof(T).Name + " did not survive its own format.");

        /// <summary>Every public field from one object to another of the same kind (the classes kept in files have only those).</summary>
        private static void CopyFields<T>(T from, T to) where T : class
        {
            foreach (var field in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(to, field.GetValue(from));
        }
    }

    /// <summary>
    /// A preset's snapshot against the setup on screen (the owner's decision of 2026-12-14: the preset keeps a "foto" of
    /// the overlays "no momento em que a pessoa salva ou atualiza"). What is on screen is the live setup: moves, sizes,
    /// boxes turned on or off and looks change it at once and mark the preset changed, until "Atualizar preset" writes it
    /// into the preset or "Descartar alterações" puts the preset's snapshot back. Switching presets keeps the changes as
    /// the preset's draft, given back when the player comes back to it (the agent's suggestion).
    /// </summary>
    public static class PresetSnapshot
    {
        /// <summary>How far apart (a fraction of the screen) two places may be and still be the same: far below a pixel.</summary>
        public const double Tolerance = 1e-6;

        /// <summary>A copy of the places, sharing nothing with them.</summary>
        public static List<BoxPlacement> CopyBoxes(IEnumerable<BoxPlacement> boxes) =>
            boxes.Select(b => new BoxPlacement { Kind = b.Kind, X = b.X, Y = b.Y, Width = b.Width, Height = b.Height }).ToList();

        /// <summary>The same boxes in the same places and sizes, in any order.</summary>
        public static bool SameBoxes(IEnumerable<BoxPlacement> a, IEnumerable<BoxPlacement> b)
        {
            var x = a.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.X).ThenBy(p => p.Y).ToList();
            var y = b.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.X).ThenBy(p => p.Y).ToList();
            if (x.Count != y.Count) return false;
            for (var i = 0; i < x.Count; i++)
            {
                if (!string.Equals(x[i].Kind, y[i].Kind, StringComparison.Ordinal)) return false;
                if (Math.Abs(x[i].X - y[i].X) > Tolerance || Math.Abs(x[i].Y - y[i].Y) > Tolerance
                    || Math.Abs(x[i].Width - y[i].Width) > Tolerance || Math.Abs(x[i].Height - y[i].Height) > Tolerance)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Whether the setup on screen differs from the preset's snapshot ("alterado"): a box in another place or size,
        /// a box more or less, or another look. A preset without a snapshot yet always differs.
        /// </summary>
        public static bool Modified(Preset saved, IEnumerable<BoxPlacement> liveBoxes, PresetLooks liveLooks, Func<string, string>? speedometer = null) =>
            !SameBoxes(saved.Boxes, liveBoxes) || saved.Looks == null || !saved.Looks.Same(liveLooks, speedometer);

        /// <summary>
        /// A preset from before the snapshots (2026-12-14) gets the looks in use when it is read, once, so nothing
        /// changes on screen for a player who updates the app. True when it got them (its file is to be written again).
        /// </summary>
        public static bool Migrate(Preset preset, PresetLooks inUse)
        {
            if (preset.Looks != null)
            {
                preset.Looks.Clean();
                return false;
            }
            preset.Looks = inUse.Copy();
            return true;
        }

        /// <summary>
        /// The draft kept when the player leaves a preset with changes not written into it: the setup on screen, under
        /// the preset's name. Null when nothing changed (any draft before is then dropped).
        /// </summary>
        public static Preset? DraftOnLeave(Preset saved, IEnumerable<BoxPlacement> liveBoxes, PresetLooks liveLooks, Func<string, string>? speedometer = null)
        {
            var boxes = CopyBoxes(liveBoxes);
            if (!Modified(saved, boxes, liveLooks, speedometer)) return null;
            return new Preset { Name = saved.Name, Boxes = boxes, Looks = liveLooks.Copy() };
        }

        /// <summary>
        /// What goes on screen when the player picks a preset: its draft when it has one (the changes left there, still
        /// marked changed), else its snapshot. Copies, never the preset's own lists. A snapshot without looks (not
        /// migrated yet) takes <paramref name="inUse"/>.
        /// </summary>
        public static (List<BoxPlacement> boxes, PresetLooks looks) OnEnter(Preset saved, Preset? draft, PresetLooks inUse)
        {
            var source = draft != null && draft.Name == saved.Name ? draft : saved;
            return (CopyBoxes(source.Boxes), (source.Looks ?? saved.Looks ?? inUse).Copy());
        }

        /// <summary>
        /// Every picture still shown somewhere: on screen (<paramref name="live"/>, the picture boxes' and the boxes'
        /// backgrounds' names now, <see cref="PresetLooks.ImagesOf"/>), in a preset's snapshot or in a draft. A picture's
        /// copy is deleted only when none of them has it.
        /// </summary>
        public static HashSet<string> ImagesInUse(IEnumerable<string>? live, IEnumerable<Preset?> presets)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (live != null)
                foreach (var name in live)
                    if (ImageBoxes.IsSafeName(name)) names.Add(name);
            foreach (var preset in presets)
                if (preset?.Looks != null)
                    foreach (var name in preset.Looks.Images) names.Add(name);
            return names;
        }
    }
}
