using System.Globalization;
using System.Text;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// The "live" messages the app posts to the 3D page in LABS (src/telemetry3d/app-main.ts, its schema `inbound`): the
    /// rows of the lap being driven (<see cref="LapTracker.Live"/>), the car's number, class and name, the lap number,
    /// and the ghost the overlays follow. Numbers and the car's name only: nothing about the player.
    /// </summary>
    public static class LiveMessage
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>A batch of rows; with <see cref="LiveRows.Reset"/>, also the columns' names (and the car's name when given).</summary>
        /// <param name="ghost">From <see cref="Ghost"/>.</param>
        public static string Rows(LiveRows live, string ghost, string? carName)
        {
            var json = new StringBuilder(160 + live.Rows.Length * RecordedLap.ChannelNames.Length * 7);
            json.Append("{\"type\":\"live\",\"inLap\":true,\"reset\":").Append(live.Reset ? "true" : "false")
                .Append(",\"id\":").Append(live.Cursor.Lap.ToString(Inv))
                .Append(",\"car\":").Append(live.CarOrdinal.ToString(Inv))
                .Append(",\"cls\":").Append(live.CarClass.ToString(Inv))
                .Append(",\"lapNumber\":").Append(live.LapNumber.ToString(Inv))
                .Append(",\"ghost\":").Append(ghost);
            if (live.Reset)
            {
                json.Append(",\"channels\":[");
                var names = RecordedLap.ChannelNames;
                for (var i = 0; i < names.Length; i++)
                {
                    if (i > 0) json.Append(',');
                    Text(json, names[i]);
                }
                json.Append(']');
            }
            if (carName != null)
            {
                json.Append(",\"carName\":");
                Text(json, carName);
            }
            json.Append(",\"rows\":[");
            for (var r = 0; r < live.Rows.Length; r++)
            {
                if (r > 0) json.Append(',');
                json.Append('[');
                var row = live.Rows[r];
                for (var c = 0; c < row.Length; c++)
                {
                    if (c > 0) json.Append(',');
                    var v = row[c];
                    // JSON has no NaN or infinity.
                    json.Append(float.IsNaN(v) || float.IsInfinity(v) ? "0" : v.ToString("R", Inv));
                }
                json.Append(']');
            }
            return json.Append("]}").ToString();
        }

        /// <summary>No lap being driven now (between events): the page keeps the last one, marked as over.</summary>
        public static string Over(string ghost) => "{\"type\":\"live\",\"inLap\":false,\"ghost\":" + ghost + "}";

        /// <summary>The ghost's car, class, kind and time, for the page to find its recording; "null" when none.</summary>
        public static string Ghost(LapReference? ghost)
        {
            if (ghost == null) return "null";
            var key = ghost.CarKey.Split('/');
            if (key.Length != 2 || !int.TryParse(key[0], NumberStyles.Integer, Inv, out var car) ||
                !int.TryParse(key[1], NumberStyles.Integer, Inv, out var cls)) return "null";
            var time = float.IsNaN(ghost.Time) || float.IsInfinity(ghost.Time) ? 0f : ghost.Time;
            return "{\"car\":" + car.ToString(Inv) + ",\"cls\":" + cls.ToString(Inv) + ",\"isLap\":" + (ghost.IsLap ? "true" : "false") +
                   ",\"time\":" + time.ToString("R", Inv) + "}";
        }

        /// <summary>A JSON string.</summary>
        private static void Text(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (var ch in value)
            {
                switch (ch)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    default:
                        if (ch < ' ' || ch == '\u2028' || ch == '\u2029') json.Append("\\u").Append(((int)ch).ToString("x4", Inv));
                        else json.Append(ch);
                        break;
                }
            }
            json.Append('"');
        }
    }
}
