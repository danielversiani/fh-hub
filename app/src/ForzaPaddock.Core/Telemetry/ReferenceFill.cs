using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// Loads the player's best laps and, for those kept before the car values (2026-12-04) or before the
    /// steering, clutch and handbrake (2026-12-12, the ghost's controller box), fills them from the same
    /// lap's recording in LABS › Voltas when the player recorded it, then saves them, so it happens once
    /// (ADR-0029, stage 2). A best lap with no recording keeps working for the delta bar and the map,
    /// without what it lacks, until the player beats it.
    /// </summary>
    public sealed class FillingReferenceStore : IReferenceStore
    {
        private readonly IReferenceStore _inner;
        private readonly LapStore _laps;

        public FillingReferenceStore(IReferenceStore inner, LapStore laps)
        {
            _inner = inner;
            _laps = laps;
        }

        /// <summary>How many references the last load filled (for the tests and the log).</summary>
        public int Filled { get; private set; }

        public IEnumerable<LapReference> Load()
        {
            Filled = 0;
            List<LapInfo>? recorded = null;
            foreach (var r in _inner.Load())
            {
                if (r.Samples.Count > 0 && (r.LacksChannels || r.LacksInputs))
                {
                    recorded ??= _laps.List();
                    if (Fill(r, recorded))
                    {
                        _inner.Save(r, null);
                        Filled++;
                    }
                }
                yield return r;
            }
        }

        public void Save(LapReference reference, LapReference? replaced) => _inner.Save(reference, replaced);

        private bool Fill(LapReference r, List<LapInfo> recorded)
        {
            var first = r.Samples[0];
            foreach (var info in recorded)
            {
                // The file name says car, class, kind, time (to the thousandth), length and start.
                if (info.imported || info.isLap != r.IsLap || Math.Abs(info.time - r.Time) > 0.0015) continue;
                if (r.CarKey != info.carOrdinal + "/" + info.carClass) continue;
                if (Math.Abs(info.distance - r.Distance) > 2.0 || Math.Abs(info.startX - first.X) > 3.0 || Math.Abs(info.startZ - first.Z) > 3.0) continue;
                var text = _laps.Read(info.file);
                var lap = text == null ? null : Json.Read<RecordedLap>(text);
                if (lap != null && r.FillFrom(lap)) return true;
            }
            return false;
        }
    }
}
