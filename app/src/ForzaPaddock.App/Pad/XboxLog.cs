using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// What the Xbox live effects read and sent: one line a second while they are on and the telemetry
    /// comes in, plus what the player did on the page. It is there to tell, from a drive, whether the app
    /// asked the motors for something and sent it (2026-12-04: the tests moved the motors, the live
    /// effects did not). One text file per run in the diagnostics folder, on this PC only; a file starts
    /// only once the live effects are on or a test is played, and the newest <see cref="KeepFiles"/> stay.
    /// </summary>
    /// <remarks>
    /// The telemetry thread counts under this class's own lock; the window's timer writes the file.
    /// Callers may hold <see cref="XboxLab"/>'s lock: this class never calls back into it.
    /// </remarks>
    internal sealed class XboxLog
    {
        public const string Prefix = "xbox-";
        private const int KeepFiles = 10;
        private const int MaxLines = 20000;
        private const int MaxEarly = 20;

        private readonly bool _off;
        private readonly object _gate = new object();
        private readonly List<string> _pending = new List<string>();
        private readonly DateTime _started = DateTime.Now;
        private string? _path;
        private bool _armed;
        private int _lines;

        // The second being counted.
        private long _windowStart = -1;
        private int _packets, _withCar, _shift, _wanted, _sent, _failed, _held, _noPad;
        private float _brake, _throttle, _rumble, _slipFront, _slipRear, _left, _right, _leftTrigger, _rightTrigger;
        private string _error = "";

        public XboxLog(bool off)
        {
            _off = off;
        }

        /// <summary>The file being written, or null before the first line.</summary>
        public string? File => _path;

        /// <summary>
        /// Something the player or the app did. Before the log is <paramref name="arm"/>ed the last few
        /// notes wait (the controller list mostly) and go at the top of the file if one starts.
        /// </summary>
        public void Note(string text, bool arm = false)
        {
            if (_off) return;
            lock (_gate)
            {
                _pending.Add(Stamp(DateTime.Now) + "  " + text);
                if (arm) _armed = true;
                if (!_armed && _pending.Count > MaxEarly) _pending.RemoveAt(0);
            }
        }

        /// <summary>One packet while the live effects are on, and what they asked the motors for.</summary>
        public void Packet(Packet p, bool shiftNow, XboxMotors wanted, long nowMs)
        {
            if (_off) return;
            lock (_gate)
            {
                if (_windowStart < 0) _windowStart = nowMs;
                _packets++;
                if (!p.HasCar) return;
                _withCar++;
                if (shiftNow) _shift++;
                _brake = Math.Max(_brake, p.Brake01);
                _throttle = Math.Max(_throttle, p.Throttle01);
                var r = p.SurfaceRumble;
                _rumble = Math.Max(_rumble, Math.Max(Math.Max(r.FrontLeft, r.FrontRight), Math.Max(r.RearLeft, r.RearRight)));
                var s = p.TireCombinedSlip;
                _slipFront = Math.Max(_slipFront, Math.Max(s.FrontLeft, s.FrontRight));
                _slipRear = Math.Max(_slipRear, Math.Max(s.RearLeft, s.RearRight));
                if (wanted.IsOff) return;
                _wanted++;
                _left = Math.Max(_left, wanted.LeftMotor);
                _right = Math.Max(_right, wanted.RightMotor);
                _leftTrigger = Math.Max(_leftTrigger, wanted.LeftTrigger);
                _rightTrigger = Math.Max(_rightTrigger, wanted.RightTrigger);
            }
        }

        /// <summary>What became of a packet's motors: sent, or why not.</summary>
        public void Sent(bool ok, string error = "")
        {
            if (_off) return;
            lock (_gate)
            {
                if (ok) _sent++;
                else _failed++;
                if (error.Length > 0) _error = error;
            }
        }

        public void Held()
        {
            if (_off) return;
            lock (_gate) _held++;
        }

        public void NoPad()
        {
            if (_off) return;
            lock (_gate) _noPad++;
        }

        /// <summary>The window's timer: closes a second that is over and writes what waits (never throws).</summary>
        public void Flush(long nowMs, bool gameInFront)
        {
            if (_off) return;
            List<string> lines;
            lock (_gate)
            {
                if (_windowStart >= 0 && nowMs - _windowStart >= 1000)
                {
                    _pending.Add(Summary(gameInFront));
                    Reset();
                }
                if (!_armed || _pending.Count == 0) return;
                lines = new List<string>(_pending);
                _pending.Clear();
            }
            try
            {
                if (_path == null)
                {
                    Directory.CreateDirectory(Paths.Diagnostics);
                    Prune();
                    _path = Path.Combine(Paths.Diagnostics, Prefix + _started.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
                    lines.Insert(0, "Forza Paddock " + System.Windows.Forms.Application.ProductVersion +
                        " - Xbox controller (ADR-0028). One line a second while the live effects are on and telemetry comes in.");
                }
                if (_lines >= MaxLines) return;
                System.IO.File.AppendAllText(_path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
                _lines += lines.Count;
            }
            catch (IOException)
            {
                // A log that could not be written costs nothing else.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>The player's settings in one line, when the live effects are turned on.</summary>
        public static string Describe(XboxFeel feel)
        {
            var parts = Enum.GetValues(typeof(XboxEffect)).Cast<XboxEffect>().Select(e =>
            {
                var s = feel[e];
                return e + " " + (s.on ? Pct(s.strength) : "off");
            });
            return "settings: overall " + Pct(feel.Overall) + ", " + string.Join(", ", parts);
        }

        // Under _gate.
        private string Summary(bool gameInFront)
        {
            var b = new StringBuilder(Stamp(DateTime.Now));
            b.Append("  packets ").Append(_packets).Append(" (car ").Append(_withCar).Append(')');
            b.Append("  game in front ").Append(gameInFront ? "yes" : "no");
            b.Append("  |  brake ").Append(Pct(_brake)).Append(" throttle ").Append(Pct(_throttle));
            b.Append(" rumble ").Append(N(_rumble)).Append(" slip front ").Append(N(_slipFront)).Append(" rear ").Append(N(_slipRear));
            b.Append(" shift ").Append(_shift);
            b.Append("  |  asked ").Append(_wanted).Append(" sent ").Append(_sent).Append(" failed ").Append(_failed);
            if (_held > 0) b.Append(" held by a test ").Append(_held);
            if (_noPad > 0) b.Append(" no controller ").Append(_noPad);
            b.Append("  |  top L ").Append(N(_left)).Append(" R ").Append(N(_right))
                .Append(" LT ").Append(N(_leftTrigger)).Append(" RT ").Append(N(_rightTrigger));
            if (_error.Length > 0) b.Append("  |  error: ").Append(_error);
            return b.ToString();
        }

        // Under _gate.
        private void Reset()
        {
            _windowStart = -1;
            _packets = _withCar = _shift = _wanted = _sent = _failed = _held = _noPad = 0;
            _brake = _throttle = _rumble = _slipFront = _slipRear = _left = _right = _leftTrigger = _rightTrigger = 0f;
            _error = "";
        }

        /// <summary>Keeps the newest files only, so a log a run does not pile up.</summary>
        private static void Prune()
        {
            foreach (var old in Directory.GetFiles(Paths.Diagnostics, Prefix + "*.txt")
                .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).Skip(KeepFiles - 1))
            {
                try
                {
                    System.IO.File.Delete(old);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        private static string Stamp(DateTime t) => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        private static string Pct(float v) => (v * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";

        private static string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
