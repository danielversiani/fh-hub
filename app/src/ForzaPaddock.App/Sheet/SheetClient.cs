using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Sheet;

namespace ForzaPaddock.App.Sheet
{
    /// <summary>
    /// Sends rows to the Apps Script bound to the Forza Paddock sheet (tools/sheet-writer, ADR-0033
    /// item 7), with the secret it checks. Rows wait in a file until the script took them, so a
    /// dropped connection loses nothing.
    /// </summary>
    internal sealed class SheetClient
    {
        /// <summary>The script takes at most 25 rows a call.</summary>
        private const int Batch = 25;
        /// <summary>A row the script could not write ("write", "busy") is tried this many times, a minute apart.</summary>
        private const int MaxTries = 5;

        private static readonly HttpClient Http = MakeClient();
        private readonly Func<(string Url, string Token)> _where;
        private readonly string _file;
        private readonly object _lock = new object();
        private List<QueuedRow> _queue;
        private int _sending;

        public SheetClient(Func<(string Url, string Token)> where, string file)
        {
            _where = where;
            _file = file;
            _queue = Load(file);
        }

        private static HttpClient MakeClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            // Google answers a web app's POST with a redirect to the result, which is read with a GET.
            var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ForzaPaddockOwner/" + Application.ProductVersion);
            return http;
        }

        /// <summary>Rows not yet taken by the script.</summary>
        public int Waiting
        {
            get
            {
                lock (_lock) return _queue.Count;
            }
        }

        /// <summary>What the script did with one row, for the notice.</summary>
        public sealed class Result
        {
            public SheetRow Row = new SheetRow();
            public bool Ok;
            /// <summary>"added", "updated", "unchanged", or "elsewhere" (the code is already in another tab).</summary>
            public string Action = "";
            /// <summary>For "elsewhere": the tab that already has the code.</summary>
            public string Where = "";
            /// <summary>The row was tried <see cref="MaxTries"/> times and left out.</summary>
            public bool GaveUp;
            /// <summary>The script's error ("no-tab", "token"…) or "offline".</summary>
            public string Error = "";
        }

        /// <summary>Queues rows and sends everything waiting; the results of these rows come back.</summary>
        public async Task<List<Result>> SendAsync(IEnumerable<SheetRow> rows)
        {
            lock (_lock)
            {
                foreach (var row in rows)
                {
                    // The same code in the same tab: the newer row replaces the older one still waiting.
                    _queue.RemoveAll(q => q.tab == row.Tab && q.code == row.Code);
                    _queue.Add(QueuedRow.Of(row));
                }
                Save();
            }
            return await FlushAsync().ConfigureAwait(false);
        }

        /// <summary>Sends what is waiting (again after a failure). Nothing happens while another send is on.</summary>
        public async Task<List<Result>> FlushAsync()
        {
            var results = new List<Result>();
            if (Interlocked.Exchange(ref _sending, 1) == 1) return results;
            // Each row is posted once per flush: one the script could not write waits for the next minute.
            var tried = new HashSet<QueuedRow>();
            try
            {
                while (true)
                {
                    List<QueuedRow> batch;
                    lock (_lock) batch = _queue.Where(q => !tried.Contains(q)).Take(Batch).ToList();
                    if (batch.Count == 0) return results;
                    tried.UnionWith(batch);
                    var where = _where();
                    if (where.Url.Length == 0 || where.Token.Length == 0)
                    {
                        results.AddRange(batch.Select(q => new Result { Row = q.ToRow(), Error = "not-configured" }));
                        return results;
                    }
                    var reply = await PostAsync(where.Url, new Request { token = where.Token, rows = batch.ToArray() }).ConfigureAwait(false);
                    if (reply == null || !reply.ok || reply.results == null)
                    {
                        // The script did not take the call: everything stays queued.
                        var error = reply == null ? "offline" : reply.error ?? "unknown";
                        results.AddRange(batch.Select(q => new Result { Row = q.ToRow(), Error = error }));
                        return results;
                    }
                    lock (_lock)
                    {
                        for (var i = 0; i < batch.Count; i++)
                        {
                            var answer = i < reply.results.Length ? reply.results[i] : null;
                            var result = new Result
                            {
                                Row = batch[i].ToRow(), Ok = answer?.ok == true, Action = answer?.action ?? "", Where = answer?.where ?? "",
                                Error = answer?.error ?? (answer == null ? "unknown" : ""),
                            };
                            results.Add(result);
                            // A row the script turned down for itself (no tab, a bad code) would never go: it leaves the queue
                            // too. One it could not write is tried again, a few times.
                            var again = answer == null || answer.error == "busy" || answer.error == "write";
                            if (again && ++batch[i].tries < MaxTries) continue;
                            result.GaveUp = again;
                            _queue.Remove(batch[i]);
                        }
                        Save();
                    }
                }
            }
            finally
            {
                Interlocked.Exchange(ref _sending, 0);
            }
        }

        /// <summary>Checks the address and the secret: the number of class tabs the script sees, or why not.</summary>
        public static async Task<(bool Ok, int Tabs, string Error)> TestAsync(string url, string token)
        {
            var reply = await PostAsync(url, new Request { token = token, test = true }).ConfigureAwait(false);
            if (reply == null) return (false, 0, "offline");
            return reply.ok ? (true, reply.tabs, "") : (false, 0, reply.error ?? "unknown");
        }

        private static async Task<Reply?> PostAsync(string url, Request request)
        {
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return new Reply { ok = false, error = "url" };
            try
            {
                using (var content = new StringContent(Json.Write(request, indent: false), Encoding.UTF8, "text/plain"))
                using (var response = await Http.PostAsync(uri, content).ConfigureAwait(false))
                {
                    var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    // A page instead of the script's answer: usually a sign-in page, the access not "Anyone".
                    return Json.Read<Reply>(text) ?? new Reply { ok = false, error = response.IsSuccessStatusCode ? "not-script" : "http-" + (int)response.StatusCode };
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is WebException)
            {
                return null;
            }
        }

        /// <summary>A new secret: 32 random bytes, as letters and digits.</summary>
        public static string NewToken()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>The script with the secret in it, ready to paste into the sheet's Apps Script.</summary>
        public static string Script(string token)
        {
            var text = WebView2Host.Text("ForzaPaddock.sheet-writer.gs");
            const string placeholder = "const TOKEN = '__FORZA_PADDOCK_TOKEN__';";
            if (text == null || !text.Contains(placeholder)) throw new InvalidOperationException("The sheet script has no token line.");
            return text.Replace(placeholder, "const TOKEN = '" + token + "';");
        }

        private void Save()
        {
            try
            {
                Paths.WriteText(_file, Json.Write(_queue));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The queue stays in memory; the file is written again with the next change.
            }
        }

        private static List<QueuedRow> Load(string file)
        {
            var text = Paths.ReadText(file);
            return (text == null ? null : Json.Read<List<QueuedRow>>(text)) ?? new List<QueuedRow>();
        }

#pragma warning disable IDE1006, CS0649 // JSON names, as the script reads and writes them
        [DataContract]
        private sealed class Request
        {
            [DataMember(Order = 1)] public string token = "";
            [DataMember(Order = 2, EmitDefaultValue = false)] public bool test;
            [DataMember(Order = 3, EmitDefaultValue = false)] public QueuedRow[]? rows;
        }

        [DataContract]
        private sealed class Reply
        {
            [DataMember] public bool ok;
            [DataMember] public string? error;
            [DataMember] public int tabs;
            [DataMember] public Answer[]? results;
        }

        [DataContract]
        private sealed class Answer
        {
            [DataMember] public string? code;
            [DataMember] public string? tab;
            [DataMember] public bool ok;
            [DataMember] public string? action;
            [DataMember] public int row;
            [DataMember] public string? error;
            [DataMember] public string? where;
        }

        /// <summary>A row as the script takes it (and as the queue file keeps it).</summary>
        [DataContract]
        private sealed class QueuedRow
        {
            [DataMember(Order = 1)] public string tab = "";
            [DataMember(Order = 2)] public string manufacturer = "";
            [DataMember(Order = 3)] public string model = "";
            [DataMember(Order = 4)] public string tuner = "";
            [DataMember(Order = 5)] public string tuneName = "";
            [DataMember(Order = 6, EmitDefaultValue = false)] public string? drivetrain;
            [DataMember(Order = 7, EmitDefaultValue = false)] public string? power;
            [DataMember(Order = 8, EmitDefaultValue = false)] public string? weight;
            [DataMember(Order = 9, EmitDefaultValue = false)] public string? suspension;
            [DataMember(Order = 10, EmitDefaultValue = false)] public string? tyres;
            [DataMember(Order = 11, EmitDefaultValue = false)] public string? date;
            [DataMember(Order = 12)] public string code = "";
            /// <summary>How many times the script could not write it (kept in the queue file; the script ignores it).</summary>
            [DataMember(Order = 13, EmitDefaultValue = false)] public int tries;

            public static QueuedRow Of(SheetRow r) => new QueuedRow
            {
                tab = r.Tab, manufacturer = r.Manufacturer, model = r.Model, tuner = r.Tuner, tuneName = r.TuneName,
                drivetrain = r.Drivetrain, power = r.Power, weight = r.Weight, suspension = r.Suspension, tyres = r.Tyres, date = r.Date, code = r.Code,
            };

            public SheetRow ToRow() => new SheetRow
            {
                Tab = tab, Manufacturer = manufacturer, Model = model, Tuner = tuner, TuneName = tuneName,
                Drivetrain = drivetrain, Power = power, Weight = weight, Suspension = suspension, Tyres = tyres, Date = date, Code = code,
            };
        }
#pragma warning restore IDE1006, CS0649
    }
}
