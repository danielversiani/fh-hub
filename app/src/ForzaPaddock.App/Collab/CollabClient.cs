using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Collab
{
    /// <summary>
    /// Talks to the site's receiving point for collaborators' laps (worker/collab.ts; ADR-0021 step
    /// 5). Only two calls: check an invite code, and send one lap the player chose. Nothing else
    /// leaves the PC, and nothing is sent by itself.
    /// </summary>
    internal static class CollabClient
    {
        /// <summary>The site; `--collab-api http://127.0.0.1:8787` points at a local test server.</summary>
        public static string Api = "https://forzapaddock.racing";

        private static readonly HttpClient Http = MakeClient();

        private static HttpClient MakeClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ForzaPaddockCollaborator/" + Application.ProductVersion);
            return http;
        }

        /// <summary>What the site answered, already in the player's words.</summary>
        public sealed class Answer
        {
            public bool Ok;
            /// <summary>The invite's name (check) or the stored lap's id (send).</summary>
            public string Value = "";
            public string Problem = "";
        }

        [DataContract]
        private sealed class Reply
        {
#pragma warning disable IDE1006, CS0649 // JSON names, filled by the reader
            [DataMember] public string? name;
            [DataMember] public string? id;
            [DataMember] public string? error;
#pragma warning restore IDE1006, CS0649
        }

        /// <summary>The invite's name for a code, or why not.</summary>
        public static Task<Answer> CheckAsync(string code) =>
            CallAsync(HttpMethod.Get, "me", code, null, r => r.name ?? "");

        /// <summary>Sends one recorded lap file, as it is, with its kind ("lap" or "benchmark") and a note.</summary>
        public static Task<Answer> SendAsync(string code, string lapJson, string kind, string note)
        {
            var body = new StringBuilder(lapJson.Length + 300);
            body.Append("{\"kind\":").Append(Quote(kind))
                .Append(",\"note\":").Append(Quote(note))
                .Append(",\"app\":").Append(Quote(Application.ProductVersion))
                .Append(",\"lap\":").Append(lapJson.Trim())
                .Append('}');
            return CallAsync(HttpMethod.Post, "laps", code, body.ToString(), r => r.id ?? "");
        }

        private static async Task<Answer> CallAsync(HttpMethod method, string route, string code, string? json, Func<Reply, string> value)
        {
            try
            {
                using (var request = new HttpRequestMessage(method, Api.TrimEnd('/') + "/api/collab/" + route))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", code.Trim());
                    if (json != null) request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                    using (var response = await Http.SendAsync(request).ConfigureAwait(true))
                    {
                        var text = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                        var reply = Json.Read<Reply>(text) ?? new Reply();
                        if (response.IsSuccessStatusCode) return new Answer { Ok = true, Value = value(reply) };
                        return new Answer { Problem = Explain((int)response.StatusCode, reply.error ?? "") };
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is WebException || e is IOException)
            {
                return new Answer { Problem = T.Get("collab.error.offline") };
            }
        }

        private static string Explain(int status, string error)
        {
            switch (status)
            {
                case 401: return T.Get("collab.error.code");
                case 413: return T.Get("collab.error.big");
                case 429: return T.Get("collab.error.limit");
                default: return T.Format("collab.error.other", status, error);
            }
        }

        /// <summary>A JSON string.</summary>
        internal static string Quote(string text)
        {
            var b = new StringBuilder(text.Length + 2).Append('"');
            foreach (var c in text)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else b.Append(c);
                        break;
                }
            }
            return b.Append('"').ToString();
        }
    }

    /// <summary>The laps this PC already sent, so the list can say so (collab-sent.json).</summary>
    [DataContract]
    internal sealed class SentLaps
    {
        [DataContract]
        internal sealed class Entry
        {
            [DataMember(Order = 1)] public string File = "";
            [DataMember(Order = 2)] public string Kind = "";
            [DataMember(Order = 3)] public string Id = "";
            [DataMember(Order = 4)] public string SentAt = "";
        }

        [DataMember(Order = 1)] public List<Entry> Laps = new List<Entry>();

        /// <summary>On their way now (not kept in the file).</summary>
        public HashSet<string> Sending { get; private set; } = new HashSet<string>();

        /// <summary>"lap" or "benchmark" for a lap already sent, "sending" meanwhile, "" otherwise.</summary>
        public string StateOf(string file) => Sending.Contains(file) ? "sending" : Find(file)?.Kind ?? "";

        /// <summary>The reader does not run the initialisers above.</summary>
        [OnDeserialized]
        private void Ready(StreamingContext context) => Sending = new HashSet<string>();

        private string _path = "";

        /// <param name="lapsFolder">The list is kept beside this folder (a copy of the laps has its own).</param>
        public static SentLaps Load(string lapsFolder)
        {
            var path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(lapsFolder))!, "collab-sent.json");
            var text = Paths.ReadText(path);
            var sent = (text == null ? null : Json.Read<SentLaps>(text)) ?? new SentLaps();
            if (sent.Laps == null) sent.Laps = new List<Entry>();
            sent._path = path;
            return sent;
        }

        public Entry? Find(string file) => Laps.Find(e => e.File == file);

        public void Add(string file, string kind, string id)
        {
            Laps.RemoveAll(e => e.File == file);
            Laps.Add(new Entry { File = file, Kind = kind, Id = id, SentAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) });
            try
            {
                Paths.WriteText(_path, Json.Write(this));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // It was sent: the lists say so until the app closes.
            }
        }
    }
}
