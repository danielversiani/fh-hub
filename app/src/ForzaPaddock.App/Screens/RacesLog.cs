using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// What the upcoming races box read and decided (ADR-0030): the championship screens read, whether
    /// the screen was being read at all, and each step of the championship. It is there to tell, from a
    /// report, why a route was missing (2026-12-09: the owner saw only race 1's route after choosing a new
    /// car, and nothing on his PC could say why). Route ids, numbers and decisions only, never what the
    /// OCR read (the drivers' list has gamertags). A file starts with the first line while the races box
    /// is in the layout.
    /// </summary>
    internal sealed class RacesLog : TextLog
    {
        public const string Prefix = "races-";

        public RacesLog(bool off)
            : base(off, Prefix, "upcoming races box (ADR-0030): the screens read and what the app decided. Route ids, numbers and the races' season, time and weather only.")
        {
        }
    }

    /// <summary>
    /// How the app named each car number (ADR-0025, item 5; 2026-12-12): the cards and top bars read in the
    /// car menus, the car picked when a car list went away, each new car number and why it was or was not
    /// linked, the tunes screen's links and the clean-ups. The owner picked cars that day and their names
    /// never came, and nothing on his PC could say why. The site's car ids and numbers only, never what the
    /// OCR read (tune names and creators are on those screens).
    /// </summary>
    internal sealed class CarsLog : TextLog
    {
        public const string Prefix = "cars-";

        public CarsLog(bool off)
            : base(off, Prefix, "car numbers (ADR-0025, item 5): the car menus read and the links made or not. Site car ids and numbers only.")
        {
            On = true;
        }
    }

    /// <summary>
    /// A diagnostics text log: one file per run in the diagnostics folder, on this PC only, the newest
    /// <see cref="KeepFiles"/> kept. Lines are stamped and written on a pool thread, never blocking.
    /// </summary>
    internal abstract class TextLog
    {
        private const int KeepFiles = 10;
        private const int MaxLines = 20000;

        private readonly bool _off;
        private readonly string _prefix;
        private readonly string _title;
        private readonly object _gate = new object();
        private readonly List<string> _pending = new List<string>();
        private readonly DateTime _started = DateTime.Now;
        private string? _path;
        private int _lines;
        private int _writing;

        protected TextLog(bool off, string prefix, string title)
        {
            _off = off;
            _prefix = prefix;
            _title = title;
        }

        /// <summary>Lines are kept only while this is on (the races log: the races box in the layout).</summary>
        public bool On { get; set; }

        /// <summary>One line, stamped now; written soon on a pool thread (never blocks the caller).</summary>
        public void Note(string text)
        {
            if (_off || !On) return;
            // The day too: the app stays in the tray past midnight.
            lock (_gate) _pending.Add(DateTime.Now.ToString("MM-dd HH:mm:ss.f", CultureInfo.InvariantCulture) + "  " + text);
            if (Interlocked.Exchange(ref _writing, 1) == 0) ThreadPool.QueueUserWorkItem(_ => Write());
        }

        private void Write()
        {
            try
            {
                while (true)
                {
                    List<string> lines;
                    lock (_gate)
                    {
                        if (_pending.Count == 0) return;
                        lines = new List<string>(_pending);
                        _pending.Clear();
                    }
                    if (_lines > MaxLines) continue;
                    if (_lines + lines.Count > MaxLines)
                    {
                        lines = lines.Take(Math.Max(0, MaxLines - _lines)).ToList();
                        lines.Add("log full (" + MaxLines + " lines): later lines are dropped until the app is opened again");
                    }
                    if (_path == null)
                    {
                        Directory.CreateDirectory(Paths.Diagnostics);
                        Prune();
                        _path = Path.Combine(Paths.Diagnostics, _prefix + _started.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
                        lines.Insert(0, "Forza Paddock " + System.Windows.Forms.Application.ProductVersion + " - " + _title);
                    }
                    File.AppendAllText(_path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
                    _lines += lines.Count;
                    if (_lines >= MaxLines) _lines = MaxLines + 1;
                }
            }
            catch (IOException)
            {
                // A log that could not be written costs nothing else.
            }
            catch (UnauthorizedAccessException)
            {
            }
            finally
            {
                _writing = 0;
                // A line that came while the last one was being written.
                bool more;
                lock (_gate) more = _pending.Count > 0;
                if (more && Interlocked.Exchange(ref _writing, 1) == 0) ThreadPool.QueueUserWorkItem(_ => Write());
            }
        }

        /// <summary>Keeps the newest files only.</summary>
        private void Prune()
        {
            foreach (var old in Directory.GetFiles(Paths.Diagnostics, _prefix + "*.txt")
                .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).Skip(KeepFiles - 1))
            {
                try
                {
                    File.Delete(old);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
