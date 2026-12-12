using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>One wheel's suspension at one moment (see <see cref="SuspensionReading.Wheels"/>).</summary>
    public struct SuspensionWheel
    {
        /// <summary>The travel used, lightly smoothed: 0 = fully stretched, 1 = fully compressed.</summary>
        public float Travel01;
        /// <summary>
        /// The game's SuspensionTravelMeters, as sent: about 0 with the car at rest, negative stretched,
        /// positive compressed (see <see cref="SuspensionTracker"/>'s remarks). 0 when the game sends none.
        /// </summary>
        public float Metres;
        /// <summary>The compression from fully stretched in mm (<see cref="Travel01"/> × <see cref="RangeMm"/>), when <see cref="HasMillimetres"/>.</summary>
        public float Millimetres;
        /// <summary>The wheel's whole travel in mm, learned from the game's metres; 0 while not known.</summary>
        public float RangeMm;
        /// <summary>The millimetres are known for this wheel (the game sends metres and the wheel moved enough to learn them).</summary>
        public bool HasMillimetres;
        /// <summary>At the bump stop (travel ≥ <see cref="SuspensionTracker.BottomAt"/>), held at least <see cref="SuspensionTracker.FlagMs"/> so a flash is seen.</summary>
        public bool BottomOut;
        /// <summary>Hanging (travel ≤ <see cref="SuspensionTracker.TopAt"/>, a wheel in the air), held the same way.</summary>
        public bool TopOut;
        /// <summary>The highest travel of the last <see cref="SuspensionTracker.PeakMs"/> (unsmoothed).</summary>
        public float Peak;
        /// <summary>
        /// Bump-stop hits: this lap in an event (it starts again at each lap and when the event ends), the
        /// last <see cref="SuspensionTracker.FreeRoamCountMs"/> in free roam (<see cref="SuspensionReading.PerLap"/>).
        /// </summary>
        public int BottomOuts;
    }

    /// <summary>A moment of the suspension trace: how old it is (s) and the four wheels' travel (0–1).</summary>
    public struct SuspensionSample
    {
        public float Age;
        public WheelSet Travel;

        public SuspensionSample(float age, WheelSet travel)
        {
            Age = age;
            Travel = travel;
        }
    }

    /// <summary>
    /// What the suspension box draws, taken at one moment by <see cref="SuspensionTracker.Read"/>: the four
    /// wheels in the game's order (front left, front right, rear left, rear right) and the last seconds.
    /// </summary>
    public sealed class SuspensionReading
    {
        /// <summary>Nothing to show. Shared: never change it (<see cref="SuspensionTracker.Read"/> always gives a new one).</summary>
        public static readonly SuspensionReading None = new SuspensionReading();

        public const int FrontLeft = 0, FrontRight = 1, RearLeft = 2, RearRight = 3;

        private static readonly SuspensionSample[] NoHistory = new SuspensionSample[0];

        /// <summary>A fresh packet with a car: the values mean something.</summary>
        public bool Valid;
        /// <summary>The four wheels (<see cref="FrontLeft"/>, <see cref="FrontRight"/>, <see cref="RearLeft"/>, <see cref="RearRight"/>).</summary>
        public SuspensionWheel[] Wheels = new SuspensionWheel[4];
        /// <summary>Every wheel's millimetres are known (otherwise the box shows %).</summary>
        public bool HasMillimetres;
        /// <summary>The bump-stop counts are this lap's (an event), not the last minute's (free roam).</summary>
        public bool PerLap;
        /// <summary>The last seconds (up to <see cref="SuspensionTracker.HistorySeconds"/>, about 30 a second), oldest first.</summary>
        public SuspensionSample[] History = NoHistory;
    }
}
