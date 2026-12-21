using System;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// The rules of the car's cards that need no drawing (the owner, 2026-12-19: the car, the site's tunes and the notes in
    /// the demo's language): the year apart from the name, which columns the tunes' table keeps in a narrow box, and how many
    /// rows fill its height.
    /// </summary>
    public static class CarCards
    {
        /// <summary>"1987 FIAT Panda" as the year and the name, for the year to go to the quiet line; no year gives "" and the name whole.</summary>
        public static (string Year, string Name) SplitYear(string name)
        {
            name = name.Trim();
            if (name.Length < 6 || name[4] != ' ') return ("", name);
            for (var i = 0; i < 4; i++)
                if (name[i] < '0' || name[i] > '9') return ("", name);
            if (name[0] != '1' && name[0] != '2') return ("", name);
            return (name.Substring(0, 4), name.Substring(5).TrimStart());
        }

        /// <summary>A share code in threes ("118 442 905"), as the game shows it; anything that is not nine digits stays as it is.</summary>
        public static string ShareCode(string code)
        {
            var digits = code.Replace(" ", "");
            if (digits.Length != 9) return code.Trim();
            foreach (var c in digits)
                if (c < '0' || c > '9') return code.Trim();
            return digits.Substring(0, 3) + " " + digits.Substring(3, 3) + " " + digits.Substring(6);
        }

        /// <summary>The columns the tunes' table keeps beside the name and the code, which never go.</summary>
        public readonly struct TuneColumns
        {
            public TuneColumns(bool cls, bool surface, float name)
            {
                Class = cls;
                Surface = surface;
                Name = name;
            }

            public bool Class { get; }
            public bool Surface { get; }
            /// <summary>The room left for the tune's name.</summary>
            public float Name { get; }
        }

        /// <summary>The least share of the table the names keep before a column gives way.</summary>
        public const float NameShare = 0.45f;

        /// <summary>
        /// Which columns fit: the surface gives way first, then the class, until the names have their whole width or
        /// <see cref="NameShare"/> of the table. All in pixels; <paramref name="name"/> is the longest name's own width.
        /// </summary>
        public static TuneColumns Columns(float width, float name, float code, float cls, float surface, float gap)
        {
            var need = Math.Min(name, width * NameShare);
            var room = width - code - gap;
            if (room - cls - gap - surface - gap >= need) return new TuneColumns(true, true, room - cls - gap - surface - gap);
            if (room - cls - gap >= need) return new TuneColumns(true, false, room - cls - gap);
            return new TuneColumns(false, false, Math.Max(0f, room));
        }

        /// <summary>The table's rows: how many, how tall, and whether the tuner has a line of its own under the name.</summary>
        public readonly struct TuneRows
        {
            public TuneRows(int shown, float height, bool twoLines)
            {
                Shown = shown;
                Height = height;
                TwoLines = twoLines;
            }

            public int Shown { get; }
            public float Height { get; }
            public bool TwoLines { get; }
        }

        /// <summary>
        /// The rows that fill <paramref name="room"/> pixels: as many as fit, evenly spread, at most
        /// <paramref name="stretch"/> times their own height when the tunes are few. Where not even two tall rows fit, the
        /// tuner joins the name on one line. At least one row.
        /// </summary>
        public static TuneRows Rows(float room, int count, float tall, float low, float stretch)
        {
            if (count <= 0) return new TuneRows(0, tall, true);
            var twoLines = (int)(room / tall) >= Math.Min(2, count);
            var own = twoLines ? tall : low;
            var shown = Math.Max(1, Math.Min(count, (int)(room / own)));
            return new TuneRows(shown, Math.Max(Math.Min(own, Math.Max(1f, room)), Math.Min(own * stretch, room / shown)), twoLines);
        }
    }
}
