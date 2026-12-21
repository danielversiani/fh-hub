using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// Where one box sits, as fractions of the screen (0–1), so a preset fits any resolution.
    /// </summary>
    [DataContract]
    public sealed class BoxPlacement
    {
        [DataMember(Order = 1)] public string Kind = "";
        [DataMember(Order = 2)] public double X;
        [DataMember(Order = 3)] public double Y;
        [DataMember(Order = 4)] public double Width;
        [DataMember(Order = 5)] public double Height;

        public BoxPlacement() { }

        public BoxPlacement(BoxKind kind, double x, double y, double width, double height)
        {
            Kind = kind.ToString();
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>The kind, or null for a kind this version does not know.</summary>
        public BoxKind? KindValue
        {
            get
            {
                BoxKind k;
                return Enum.TryParse(Kind, out k) ? k : (BoxKind?)null;
            }
        }

        /// <summary>Keeps the box on screen and at a usable size.</summary>
        public void Clamp()
        {
            Width = Math.Max(0.05, Math.Min(1, Width));
            Height = Math.Max(0.03, Math.Min(1, Height));
            X = Math.Max(0, Math.Min(1 - Width, X));
            Y = Math.Max(0, Math.Min(1 - Height, Y));
        }
    }

    /// <summary>A set of boxes the player arranged and saved (ADR-0025).</summary>
    [DataContract]
    public sealed class Preset
    {
        [DataMember(Order = 1)] public string Name = "";
        [DataMember(Order = 2)] public List<BoxPlacement> Boxes = new List<BoxPlacement>();

        /// <summary>
        /// The key that switches to this preset with the game in front ("Delete", "Ctrl+1"; "" = none), as the app's
        /// Hotkey.Text writes it (a player's suggestion, passed on by the owner on 2026-12-14). In the preset's own
        /// file, so a rename carries it; a new preset copied from another starts without one.
        /// </summary>
        [DataMember(Order = 3)] public string Hotkey = "";

        /// <summary>
        /// The looks of the preset's snapshot, its "foto" (the owner's decision of 2026-12-14): with <see cref="Boxes"/>,
        /// everything about the overlays as they were when the player saved or updated the preset. Null in a file from
        /// before it: the app gives it the looks in use the first time it reads it (<see cref="PresetSnapshot.Migrate"/>).
        /// </summary>
        [DataMember(Order = 4)] public PresetLooks? Looks;

        /// <summary>
        /// The controller button (or held button and pressed button) that switches to this preset with the game in front
        /// ("LeftFn", "Create+Right"; "" = none), as <see cref="Pad.PadShortcut.Text"/> writes it (the owner, 2026-12-14).
        /// Like <see cref="Hotkey"/>: in the preset's own file, not part of its snapshot, and a new preset copied from
        /// another starts without one.
        /// </summary>
        [DataMember(Order = 5)] public string PadShortcut = "";

        /// <summary>
        /// The feel preset (Pad.FeelPreset, by name) the controllers switch to whenever this preset becomes the one in use, by
        /// the list, its shortcut or the next-preset shortcut; "" = leave the feel as it is (the default). The owner, 2026-12-15,
        /// on tying the two kinds of presets: "vale ter a opção de ser atrelado e mudar junto ou não". Like the shortcuts: in
        /// the preset's own file, not part of its snapshot.
        /// </summary>
        [DataMember(Order = 6)] public string FeelPreset = "";

        /// <summary>The reader does not run the initialisers: a file from before the keys comes back with none, not null.</summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            Name = "";
            Boxes = new List<BoxPlacement>();
            Hotkey = "";
            Looks = null;
            PadShortcut = "";
            FeelPreset = "";
        }

        /// <summary>The preset a new player starts with: every box, around the edges of the screen.</summary>
        public static Preset Default(string name) => new Preset
        {
            Name = name,
            Boxes = new List<BoxPlacement>
            {
                new BoxPlacement(BoxKind.Delta, 0.35, 0.03, 0.30, 0.11),
                new BoxPlacement(BoxKind.Inputs, 0.02, 0.80, 0.30, 0.10),
                new BoxPlacement(BoxKind.Tyres, 0.88, 0.62, 0.10, 0.16),
                new BoxPlacement(BoxKind.Slip, 0.43, 0.70, 0.14, 0.05),
                new BoxPlacement(BoxKind.Car, 0.02, 0.06, 0.20, 0.10),
                new BoxPlacement(BoxKind.Tunes, 0.70, 0.22, 0.27, 0.34),
                new BoxPlacement(BoxKind.CarNotes, 0.02, 0.18, 0.26, 0.24),
            },
        };

        public BoxPlacement? Find(BoxKind kind) => Boxes.Find(b => b.KindValue == kind);

        /// <summary>
        /// A whole HUD in place of the game's own (the owner, 2026-12-10: "total substituição do hud do
        /// jogo"), laid out roughly where the game puts each element at 16:9 (the agent's suggestion, to be
        /// tuned by eye): laps, times and position top left, as wide as each other like the game's rows
        /// (from the composed preview, hud-preset*.png), the times 0.125 high for their four rows (0.03125
        /// each: 45 px apart at 1440, a Legacy plate about 41 px tall, like the game's) and the position
        /// about one such row; the minimap bottom left with the compass above it.
        /// The upcoming races box comes too, at its own place (<see cref="Placement"/>): the race's laps come
        /// only from the championship that box reads, and the screen is read only with it in the preset
        /// (ADR-0030, item 7), so without it the lap counter would never know the total (the agent's
        /// suggestion). It shows on the screen before the start, where the speedometer shows too, so the
        /// speedometer sits under its column, bottom right: its height follows its width and its design's
        /// shape, and at 0.15 wide the default design (0.86) still ends on screen at 21:9 (3440 × 1440).
        /// </summary>
        public static Preset Hud(string name) => new Preset
        {
            Name = name,
            Boxes = new List<BoxPlacement>
            {
                new BoxPlacement(BoxKind.Laps, 0.02, 0.035, 0.13, 0.065),
                new BoxPlacement(BoxKind.Times, 0.02, 0.105, 0.13, 0.125),
                new BoxPlacement(BoxKind.Position, 0.02, 0.235, 0.13, 0.036),
                new BoxPlacement(BoxKind.Radar, 0.02, 0.60, 0.14, 0.30),
                new BoxPlacement(BoxKind.Compass, 0.02, 0.555, 0.14, 0.04),
                new BoxPlacement(BoxKind.Speedometer, 0.82, 0.69, 0.15, 0.28),
                Placement(BoxKind.Races),
            },
        };

        /// <summary>
        /// Where a box goes when the player turns it on. The speedometer is not in the default preset (the
        /// game shows its own), so it comes from here: low on the right, its height set by its design. The
        /// ghost radar neither (it is new, and the delta bar already shows the gap).
        /// </summary>
        public static BoxPlacement Placement(BoxKind kind)
        {
            if (kind == BoxKind.Speedometer) return new BoxPlacement(BoxKind.Speedometer, 0.70, 0.62, 0.16, 0.28);
            // The radar is not in the default preset either: on the left, a little taller than wide.
            if (kind == BoxKind.Radar) return new BoxPlacement(BoxKind.Radar, 0.03, 0.44, 0.15, 0.30);
            // Nor the upcoming races (ADR-0030): a column on the right, where the sign-up and the screen
            // before the start leave the screen free at 16:9 (the owner's prints of 2026-12-04).
            if (kind == BoxKind.Races) return new BoxPlacement(BoxKind.Races, 0.836, 0.17, 0.158, 0.52);
            // Nor the boxes that stand in for the game's HUD. Turned on in a preset of the player's own, they
            // must not sit on the boxes that show with them (the HUD preset's places would put them on the
            // car box and across the radar), nor on the game's list of the cars ("Time Splits", top right),
            // which stays on because the Data Out has no other cars. Laps, times and position stacked top
            // left, between the default car box (to 0.22) and the delta bar (from 0.35), as tall as in the
            // HUD preset; below them only the notes box, which shows in the menus, never during an event.
            if (kind == BoxKind.Laps) return new BoxPlacement(BoxKind.Laps, 0.225, 0.035, 0.12, 0.065);
            if (kind == BoxKind.Times) return new BoxPlacement(BoxKind.Times, 0.225, 0.105, 0.12, 0.125);
            if (kind == BoxKind.Position) return new BoxPlacement(BoxKind.Position, 0.225, 0.235, 0.12, 0.036);
            // The one-strip HUD (2026-12-19) instead of the stack of three: the demo's 514 × 118 at 1440p, in the stack's place.
            if (kind == BoxKind.HudStrip) return new BoxPlacement(BoxKind.HudStrip, 0.02, 0.035, 0.20, 0.082);
            // The compass right under the radar's own place (0.44–0.74), above the inputs box (from 0.80).
            if (kind == BoxKind.Compass) return new BoxPlacement(BoxKind.Compass, 0.03, 0.75, 0.15, 0.04);
            // Nor the car's dynamics (2026-12-11), placed clear of the default boxes, of where the radar, the
            // speedometer and the HUD boxes go when turned on, and of each other (the agent's suggestion, to be
            // tuned by eye). The drift angle wide and thin right under the delta bar (0.35–0.65, which ends at
            // about 0.14 at its default shape), as wide as it: the HUD stack on its left ends at 0.345. Since
            // its number sits under the ruler (2026-12-11), 0.11 high instead of the first 0.07, for the two.
            if (kind == BoxKind.Drift) return new BoxPlacement(BoxKind.Drift, 0.35, 0.19, 0.30, 0.11);
            // The G-force radar square at 16:9 (height = width × 16/9), low right of the middle, between the
            // slip box (to 0.57) and the speedometer's place (from 0.70).
            if (kind == BoxKind.GForce) return new BoxPlacement(BoxKind.GForce, 0.585, 0.62, 0.11, 0.11 * 16.0 / 9.0);
            // The suspension on the right, above the speedometer's place (from 0.62).
            if (kind == BoxKind.Suspension) return new BoxPlacement(BoxKind.Suspension, 0.70, 0.40, 0.11, 0.17);
            // Nor the controller boxes (2026-12-12): side by side at the bottom, the player's left of the middle
            // and the ghost's right of it, between the inputs box (to 0.32) and the speedometer's place (from
            // 0.70), under the slip box (to 0.75) and the G-force radar's place (to 0.82); about 5:3 at 16:9.
            if (kind == BoxKind.Pad) return new BoxPlacement(BoxKind.Pad, 0.335, 0.82, 0.16, 0.17);
            if (kind == BoxKind.GhostPad) return new BoxPlacement(BoxKind.GhostPad, 0.505, 0.82, 0.16, 0.17);
            // Nor the extra speedometers (2026-12-13), their height nominal at 16:9 for a square design (width × 16/9,
            // like the first's 0.16 and 0.28; the real one follows the design), clear of every box that shows while
            // driving, of where each goes when turned on, of the HUD preset's, of the races column, which shows with
            // them before a start, and of the game's list of the cars ("Time Splits", top right: about 0.73–0.975 of
            // the width and down to 0.265 with six rows at 16:9 in the owner's recording of 2026-12-05), which shows
            // with them in a race (the agent's suggestion, to be tuned by eye). Both left of the middle, the only room
            // left that is not on the road ahead: right of the radar's place (to 0.18). The second 12% wide, under the
            // third, above the inputs box (from 0.80) even at 21:9. The third 10% wide, under the HUD stack (to 0.271)
            // and above the second (from 0.50) at 21:9 with the default design; a Legacy-shaped one there reaches 0.52
            // at 21:9.
            if (kind == BoxKind.Speedometer2) return new BoxPlacement(BoxKind.Speedometer2, 0.19, 0.50, 0.12, 0.21);
            if (kind == BoxKind.Speedometer3) return new BoxPlacement(BoxKind.Speedometer3, 0.19, 0.28, 0.10, 0.10 * 16.0 / 9.0);
            // Nor the player's pictures (2026-12-14, ImageBoxes): four small boxes side by side in the bottom-left
            // corner, where a stream's logo often goes, under the inputs box and the HUD preset's radar (both to 0.90),
            // left of the controller boxes (from 0.335) and below the extra speedometers, far from the road ahead and
            // from the game's list of the cars (top right). The agent's suggestion, to be tuned by eye: the player
            // moves each one where they want it.
            var image = ImageBoxes.SlotOf(kind);
            if (image >= 0) return new BoxPlacement(kind, 0.02 + 0.075 * image, 0.905, 0.07, 0.085);
            return Default("").Find(kind) ?? new BoxPlacement(kind, 0.4, 0.4, 0.2, 0.1);
        }

        /// <summary>
        /// <see cref="Placement(BoxKind)"/> on a screen of this shape (its width over its height). The round G-force radar
        /// gets a square box on any screen (2026-12-21: its "width × 16/9" height is square only at 16:9, and at 21:9 the
        /// radar sat small in the middle of a wide box): the same height and middle, narrower on a wider screen, so it is as
        /// big as on a 16:9 screen as tall. Every other box, or no shape known, is as <see cref="Placement(BoxKind)"/>.
        /// </summary>
        public static BoxPlacement PlacementOn(BoxKind kind, double screenAspect)
        {
            var b = Placement(kind);
            if (kind != BoxKind.GForce || double.IsNaN(screenAspect) || screenAspect <= 0) return b;
            var width = b.Height / screenAspect;
            return new BoxPlacement(kind, b.X + (b.Width - width) / 2.0, b.Y, width, b.Height);
        }
    }

    /// <summary>Readable JSON through the serializer that ships with .NET Framework (no extra DLL).</summary>
    public static class Json
    {
        /// <param name="indent">False for big files (recorded laps), where one number per line would triple the size.</param>
        public static string Write<T>(T value, bool indent = true)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, new UTF8Encoding(false), false, indent, "  "))
                {
                    new DataContractJsonSerializer(typeof(T)).WriteObject(writer, value);
                }
                return Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n") + "\n";
            }
        }

        /// <summary>The value, or null when the text is not valid for <typeparamref name="T"/>.</summary>
        public static T? Read<T>(string text) where T : class
        {
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(text)))
                {
                    return new DataContractJsonSerializer(typeof(T)).ReadObject(stream) as T;
                }
            }
            catch (SerializationException)
            {
                return null;
            }
        }
    }
}
