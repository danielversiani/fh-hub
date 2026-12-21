using System.Threading;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// How far a reader of <see cref="LapTracker.Live"/> got: which lap, which version of its rows (a rewind or a
    /// lock takes rows away) and how many rows it has.
    /// </summary>
    public readonly struct LiveCursor
    {
        public LiveCursor(long lap, int edits, int count)
        {
            Lap = lap;
            Edits = edits;
            Count = count;
        }

        /// <summary>The lap's number in this run of the app (0 = none read yet).</summary>
        public long Lap { get; }
        public int Edits { get; }
        public int Count { get; }
    }

    /// <summary>
    /// What the live 3D view in LABS gets of the lap being driven (the owner, 2026-12-20: "ser possível ver a volta 3d
    /// com telemetria em tempo real. A setinha andando e o gráfico se montando ao vivo"): the rows it has not had yet,
    /// with the same channels and spacing as a recorded lap (<see cref="RecordedLap.ChannelNames"/>, one row every
    /// <see cref="RecordedLap.Step"/> units), so the page draws them as it draws a lap file.
    /// </summary>
    public sealed class LiveRows
    {
        private static readonly float[][] NoRows = new float[0][];

        /// <summary>There is a lap being driven (an event with its clock running, or paused in one).</summary>
        public bool InLap;
        /// <summary>The rows start again from the lap's first: a new lap, or a rewind took rows away. The page drops what it had.</summary>
        public bool Reset;
        /// <summary>The new rows, in order. Shared with the tracker and never changed once added: read them anywhere.</summary>
        public float[][] Rows = NoRows;
        /// <summary>Where the reader is after these rows (give it back next time).</summary>
        public LiveCursor Cursor;
        public int CarOrdinal, CarClass;
        /// <summary>The game's lap number (0 = the first lap, and a whole sprint).</summary>
        public int LapNumber;
    }

    public sealed partial class LapTracker
    {
        /// <summary>
        /// The rows of the lap being driven that <paramref name="seen"/> has not had: all of them (with
        /// <see cref="LiveRows.Reset"/>) when the lap is another one or rows were taken away since, else only the new
        /// ones. Between events (free roam, after a sprint's finish) <see cref="LiveRows.InLap"/> is false and the cursor
        /// stays, so the page keeps the last lap until the next one starts. Not thread-safe: call it where
        /// <see cref="Update"/> is called (the hub: under the session's lock). Cheap: it only copies references.
        /// </summary>
        public LiveRows Live(LiveCursor seen)
        {
            var s = _segment;
            if (s == null) return new LiveRows { Cursor = seen };
            var count = s.Rows.Count;
            var reset = s.Id != seen.Lap || s.Edits != seen.Edits || count < seen.Count;
            var from = reset ? 0 : seen.Count;
            var rows = new float[count - from][];
            s.Rows.CopyTo(from, rows, 0, rows.Length);
            return new LiveRows
            {
                InLap = true,
                Reset = reset,
                Rows = rows,
                Cursor = new LiveCursor(s.Id, s.Edits, count),
                CarOrdinal = s.CarOrdinal,
                CarClass = s.CarClass,
                LapNumber = s.LapNumber,
            };
        }

        private static long _segmentIds;

        private sealed partial class Segment
        {
            /// <summary>This lap's number in this run of the app, for <see cref="Live"/>.</summary>
            public readonly long Id = Interlocked.Increment(ref _segmentIds);

            /// <summary>How many times rows were taken away (a rewind, or the lock of a lap joined midway), for <see cref="Live"/>.</summary>
            public int Edits;
        }
    }
}
