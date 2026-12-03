using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// The file the app writes while it sits between Race Element and DSX (ADR-0026): one JSON object
    /// per line. The first line says when and on which ports; each next line is one message, with the
    /// UTC time in ticks (the same clock as the telemetry recording), who sent it ("re" or "dsx") and the
    /// message as text, or in base64 when it is not text.
    /// </summary>
    /// <remarks>
    /// DSX takes its commands as JSON over UDP on the port written in its own settings file; Race
    /// Element sends to the port the player sets in its DSX options. Only facts of the protocol are used
    /// here; no code from either program. DSX answers every command with the same status, which only
    /// changes in its time; written each time, those answers filled 80% of the first recording
    /// (2026-12-03), so an answer is written only when something besides the time changed.
    /// </remarks>
    public static class DsxCapture
    {
        /// <summary>DSX's port when its settings file is missing or unreadable.</summary>
        public const int DefaultPort = 6969;

        /// <summary>The port the app listens on; the player points Race Element here.</summary>
        public const int RelayPort = 6970;

        /// <summary>The port in DSX's settings file (DSX_UDP_PortNumber.txt), or <see cref="DefaultPort"/>.</summary>
        public static int ParsePort(string? text)
        {
            if (text == null) return DefaultPort;
            return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port > 0 && port <= 65535
                ? port
                : DefaultPort;
        }

        /// <summary>The first line: when the recording began, the ports and the telemetry file beside it.</summary>
        public static string Header(long utcTicks, int dsxPort, int relayPort, string? telemetryFile)
        {
            var sb = new StringBuilder();
            sb.Append("{\"format\":\"fp-dsx-relay-1\",\"start\":").Append(utcTicks.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"dsxPort\":").Append(dsxPort.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"relayPort\":").Append(relayPort.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"telemetry\":");
            if (telemetryFile == null) sb.Append("null");
            else AppendString(sb, telemetryFile);
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>One message as a line: its time, who sent it and its content.</summary>
        public static string Line(long utcTicks, string from, byte[] data, int count)
        {
            count = Math.Max(0, Math.Min(count, data.Length));
            var sb = new StringBuilder(count + 64);
            sb.Append("{\"t\":").Append(utcTicks.ToString(CultureInfo.InvariantCulture)).Append(",\"from\":");
            AppendString(sb, from);
            var text = AsText(data, count);
            if (text != null)
            {
                sb.Append(",\"text\":");
                AppendString(sb, text);
            }
            else sb.Append(",\"b64\":\"").Append(Convert.ToBase64String(data, 0, count)).Append('"');
            sb.Append('}');
            return sb.ToString();
        }

        private static readonly Regex TimeField = new Regex(@"""TimeReceived""\s*:\s*""[^""]*""", RegexOptions.CultureInvariant);

        /// <summary>A DSX answer without its time, to tell a new answer from the same one again.</summary>
        public static string ReplyKey(byte[] data, int count)
        {
            var text = AsText(data, count);
            return text == null ? Convert.ToBase64String(data, 0, Math.Max(0, Math.Min(count, data.Length))) : TimeField.Replace(text, "");
        }

        /// <summary>The bytes as text when they are valid UTF-8 with no control characters but line breaks and tabs.</summary>
        public static string? AsText(byte[] data, int count)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(data, 0, count);
            }
            catch (ArgumentException)
            {
                return null;
            }
            foreach (var c in text)
                if (c < ' ' && c != '\n' && c != '\r' && c != '\t') return null;
            return text;
        }

        private static void AppendString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
