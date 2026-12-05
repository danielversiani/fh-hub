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
            return Default("").Find(kind) ?? new BoxPlacement(kind, 0.4, 0.4, 0.2, 0.1);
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
