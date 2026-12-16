using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The player's own pictures over the game (a player's suggestion, passed on by the owner on 2026-12-14: a team's
    /// logo, the channel's name, a gamertag, better from the app than from OBS). Four boxes, each showing one picture
    /// the player picked; the app keeps its own copy of it, under a plain name, in its images folder. Each box is a box
    /// kind of its own, so its place, its OBS link and its opacity work like any box's. Four is the agent's suggestion,
    /// to be confirmed by the owner. Since the same day a GIF is taken too, animated or not (the owner: "seria ideal que
    /// elas aceitassem outros formatos como .gif também, pra quem quiser colocar alguma logo com animação"), and every
    /// box can have a picture as its background (<see cref="BoxPicture"/>), from the same folder.
    /// </summary>
    public static class ImageBoxes
    {
        public const int Count = 4;

        /// <summary>The picture boxes' kinds, in the order of their slots (and of their chips on the Layout tab).</summary>
        public static IReadOnlyList<BoxKind> Kinds { get; } = new[] { BoxKind.Image, BoxKind.Image2, BoxKind.Image3, BoxKind.Image4 };

        /// <summary>
        /// The kinds of file taken, by their extension: pictures with see-through parts (PNG, GIF) or without, a GIF
        /// animated or not (2026-12-14). WebP and APNG are not: GDI+, which reads the pictures, knows neither (an APNG
        /// would show its first frame only, so it is taken as the PNG it also is).
        /// </summary>
        public static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        /// <summary>
        /// The longest side a picture is kept at once read (px): a bigger one is shrunk to it, its shape kept. A box is
        /// never that big, even on a 4K screen, and a 2048 × 2048 picture already takes 16 MB once read.
        /// </summary>
        public const int MaxSide = 2048;

        /// <summary>The biggest file taken (bytes): pictures bigger than that are photos, not logos.</summary>
        public const long MaxBytes = 32L * 1024 * 1024;

        /// <summary>
        /// The most pixels a picture may have, and its longest side (px): it is read whole once, when picked, before it
        /// is shrunk to <see cref="MaxSide"/> (4 bytes a pixel, 200 MB at the most), and a small file that packs well can
        /// say it is far bigger than its bytes. Its size is read from its header before its pixels (the review of
        /// 2026-12-14). A phone's 48-megapixel photo passes; the limits are the agent's suggestion.
        /// </summary>
        public const int MaxPixels = 50_000_000, MaxPixelSide = 16384;

        /// <summary>Whether a picture of <paramref name="width"/> × <paramref name="height"/> is too big to read (<see cref="MaxPixels"/>, <see cref="MaxPixelSide"/>).</summary>
        public static bool TooManyPixels(int width, int height) =>
            width > MaxPixelSide || height > MaxPixelSide || (long)width * height > MaxPixels;

        /// <summary>
        /// The kind of picture a file's first bytes say it is, whatever its name: ".png", ".jpg", ".bmp" or ".gif" (since
        /// 2026-12-14), or null for any other (a TIFF, an icon, a Windows metafile, a HEIC or WebP photo…) and for too few
        /// bytes. A file of another kind renamed to one of the <see cref="Extensions"/> is refused this way before
        /// anything reads it (the review of 2026-12-14).
        /// </summary>
        public static string? FileKindOf(byte[]? bytes)
        {
            if (bytes == null) return null;
            if (Starts(bytes, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return ".png";
            if (Starts(bytes, 0xFF, 0xD8, 0xFF)) return ".jpg";
            if (Starts(bytes, 0x42, 0x4D)) return ".bmp";
            // "GIF87a" or "GIF89a".
            if (Starts(bytes, 0x47, 0x49, 0x46, 0x38, 0x37, 0x61) || Starts(bytes, 0x47, 0x49, 0x46, 0x38, 0x39, 0x61)) return ".gif";
            return null;
        }

        private static bool Starts(byte[] bytes, params byte[] head)
        {
            if (bytes.Length < head.Length) return false;
            for (var i = 0; i < head.Length; i++)
                if (bytes[i] != head[i]) return false;
            return true;
        }

        /// <summary>The longest name a copy may have, and the longest part of it taken from the picture's own name.</summary>
        public const int MaxNameLength = 80, MaxStem = 40;

        /// <summary>Whether a box is a picture box.</summary>
        public static bool Is(BoxKind kind) => SlotOf(kind) >= 0;

        /// <summary>A picture box's slot (0 for the first), or -1 for any other box.</summary>
        public static int SlotOf(BoxKind kind)
        {
            switch (kind)
            {
                case BoxKind.Image: return 0;
                case BoxKind.Image2: return 1;
                case BoxKind.Image3: return 2;
                case BoxKind.Image4: return 3;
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
        /// Whether a name kept for a box is one the app gave a copy: small letters, digits, "-", "_" and dots, no ".."
        /// and one of the <see cref="Extensions"/>. Nothing else is ever opened or deleted, so a settings file edited by
        /// hand never points outside the images folder.
        /// </summary>
        public static bool IsSafeName(string? name)
        {
            if (name == null || name.Length == 0 || name.Length > MaxNameLength || name[0] == '.' || name.Contains("..")) return false;
            foreach (var c in name)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.'))
                    return false;
            foreach (var extension in Extensions)
                if (name.Length > extension.Length && name.EndsWith(extension, StringComparison.Ordinal))
                    return true;
            return false;
        }

        /// <summary>
        /// The name for the copy of a picture the player picked (<paramref name="fileName"/>, with or without its
        /// folder): its own name in plain small letters and digits (accents dropped, anything else a "-", at most
        /// <see cref="MaxStem"/>; "image" when nothing is left), "-", <paramref name="unique"/> (its letters and digits,
        /// at most 16) and its extension in small letters. Null when the extension is not one taken or the mark is empty.
        /// </summary>
        public static string? NameFor(string fileName, string unique)
        {
            var cut = fileName.LastIndexOfAny(new[] { '\\', '/' });
            var file = cut >= 0 ? fileName.Substring(cut + 1) : fileName;
            var dot = file.LastIndexOf('.');
            if (dot < 0) return null;
            var extension = file.Substring(dot).ToLowerInvariant();
            if (Array.IndexOf(Extensions, extension) < 0) return null;
            var plain = new StringBuilder();
            foreach (var c in file.Substring(0, dot).Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                var low = char.ToLowerInvariant(c);
                if ((low >= 'a' && low <= 'z') || (low >= '0' && low <= '9')) plain.Append(low);
                else if (plain.Length > 0 && plain[plain.Length - 1] != '-') plain.Append('-');
            }
            var stem = plain.ToString().Trim('-');
            if (stem.Length > MaxStem) stem = stem.Substring(0, MaxStem).TrimEnd('-');
            if (stem.Length == 0) stem = "image";
            var mark = new string(unique.ToLowerInvariant().Where(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')).Take(16).ToArray());
            if (mark.Length == 0) return null;
            return stem + "-" + mark + extension;
        }

        /// <summary>A copy's name as the player knows it: without the mark <see cref="NameFor"/> added ("logo-equipe.png").</summary>
        public static string ShownName(string name)
        {
            var dot = name.LastIndexOf('.');
            var dash = dot > 0 ? name.LastIndexOf('-', dot - 1) : -1;
            return dash > 0 ? name.Substring(0, dash) + name.Substring(dot) : name;
        }

        /// <summary>Whether a copy is still shown by one of these (a picture box, a box's background, a snapshot…): it is kept when another lets it go.</summary>
        public static bool InUse(IEnumerable<string>? names, string name) =>
            names != null && names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>One name per box, "" for none and for any name that is not one the app gives (<see cref="IsSafeName"/>).</summary>
        public static string[] CleanNames(string[]? names)
        {
            var clean = new string[Count];
            for (var i = 0; i < Count; i++)
            {
                var name = names != null && i < names.Length ? names[i] : null;
                clean[i] = name != null && IsSafeName(name) ? name : "";
            }
            return clean;
        }

        /// <summary>One switch per box, off for any missing.</summary>
        public static bool[] CleanFlags(bool[]? flags)
        {
            var clean = new bool[Count];
            if (flags != null) Array.Copy(flags, clean, Math.Min(Count, flags.Length));
            return clean;
        }

        /// <summary>
        /// Where a picture of <paramref name="width"/> × <paramref name="height"/> goes in an area: as big as it fits
        /// whole (bigger or smaller than it is), its shape kept, in the middle. No size for a picture or an area with none.
        /// </summary>
        public static (float x, float y, float width, float height) Fit(float width, float height, float areaX, float areaY, float areaWidth, float areaHeight)
        {
            if (width <= 0f || height <= 0f || areaWidth <= 0f || areaHeight <= 0f) return (areaX, areaY, 0f, 0f);
            var k = Math.Min(areaWidth / width, areaHeight / height);
            var w = width * k;
            var h = height * k;
            return (areaX + (areaWidth - w) / 2f, areaY + (areaHeight - h) / 2f, w, h);
        }

        /// <summary>The size a picture is kept at once read: its own when its longest side fits <paramref name="max"/>, else shrunk to it, its shape kept.</summary>
        public static (int width, int height) Kept(int width, int height, int max = MaxSide)
        {
            if (width <= max && height <= max) return (width, height);
            var k = (double)max / Math.Max(width, height);
            return (Math.Max(1, (int)Math.Round(width * k)), Math.Max(1, (int)Math.Round(height * k)));
        }
    }
}
