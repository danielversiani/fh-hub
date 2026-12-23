using System;
using ForzaPaddock.Core.Delta;

namespace ForzaPaddock.Core.Speedo.Light
{
    /// <summary>Where the player is driving: each light speedometer can have a look of its own for each (the owner, 2026-12-20).</summary>
    public enum LightMode { Free, Road, Dirt }

    /// <summary>A point of the track, in metres.</summary>
    public readonly struct TrackPoint
    {
        public TrackPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public readonly double X, Y;
    }

    /// <summary>The ghost as the light speedometers show it.</summary>
    public sealed class LightGhost
    {
        /// <summary>
        /// Metres ahead of the car along the reference's path (negative = behind), true to the track: where the reference was
        /// at this lap time (<see cref="GhostRadarReading.AlongPath"/>). Side: metres to the car's right where the ghost's
        /// line passes the car.
        /// </summary>
        public double Ahead, Side;
        /// <summary>Its place on the track, 0–1.</summary>
        public double Prog;
        /// <summary>Seconds the player is behind this ghost (positive: it is ahead), the gap of its own reference.</summary>
        public double Gap;
    }

    /// <summary>
    /// What the ghost did at the player's place on the track (the owner, 2026-12-21: "Os novos velocímetros não comportam as
    /// informações do fantasma, é importante que tenham essa opção"): the same marks the classic speedometers show, in the
    /// ghost's colour, from <see cref="GhostMarks"/>. Speeds in km/h; the power and the boost in the player's units.
    /// </summary>
    public sealed class LightGhostMarks
    {
        public double Speed, Rpm, Power, Boost;
        /// <summary>What to write: "R", "N", "1"…</summary>
        public string Gear = "N";
    }

    /// <summary>
    /// What a light speedometer draws at one moment (2026-12-20): the mock-up's "t", with the same names, so the models
    /// ported from it read the same. Speeds in km/h; the power and the boost already in the player's units.
    /// </summary>
    public sealed class LightState
    {
        public double Rpm, MaxRpm = 8000, Red = 7200, ShiftRpm = 7050;
        /// <summary>0 to 1 over the last stretch before this engine's shift point: what lights the shift cue.</summary>
        public double Shift;
        public bool ShiftNow;
        /// <summary>What to write: "R", "N", "1"…</summary>
        public string Gear = "N";
        /// <summary>The forward gear as a number, 0 for neutral and reverse.</summary>
        public int GearNumber;
        /// <summary>How many forward gears the car has, as far as known.</summary>
        public int Gears = 6;
        public double Speed, Thr, Brk, Steer;
        /// <summary>The acceleration in g: sideways (positive to the right) and lengthways (positive speeding up).</summary>
        public double Gx, Gz;
        public double Boost, BoostMax, Power, PowerMax = 1;
        /// <summary>
        /// Seconds to the main reference (negative = ahead of it), by the rule the delta bar, the HUD strip and the cards share;
        /// null without a lap to compare (free roam, a route not driven yet): the place chosen for it then shows an empty delta,
        /// never something else (the owner, 2026-12-21).
        /// </summary>
        public double? Delta;
        /// <summary>Which reference <see cref="Delta"/> is against; null with no delta.</summary>
        public GhostRef? DeltaRef;
        /// <summary>That reference gets the "!": its track's condition is not known, or is another (ADR-0042).</summary>
        public bool DeltaUnsure;
        public double? LapTime;
        /// <summary>The drift angle and the body's pitch and bank, in degrees.</summary>
        public double Drift, Pitch, Bank;
        public bool Tc, Abs, Stab;
        /// <summary>The handbrake pulled (past a third), for the handbrake light of model 9's side tab (2026-12-21).</summary>
        public bool Handbrake;
        public LightGhost? Ghost;
        /// <summary>The ghost's speed, revs and gear at the player's place; null without a ghost here.</summary>
        public LightGhostMarks? Marks;
        /// <summary>The track's outline (evenly spaced), or the path driven lately in free roam; empty when there is none.</summary>
        public TrackPoint[] Track = new TrackPoint[0];
        /// <summary>The outline comes back to its start (a circuit). False: a sprint, or a path that grows.</summary>
        public bool TrackClosed = true;
        /// <summary>The car's place on <see cref="Track"/>, 0–1.</summary>
        public double Prog;
        /// <summary>The car's class ("S1") and PI; empty and 0 when not known.</summary>
        public string Cls = "";
        public int Pi;
        public LightMode Mode = LightMode.Road;
        /// <summary>Seconds, for the pulses.</summary>
        public double Time;

        public LightState Clone() => (LightState)MemberwiseClone();
    }

    /// <summary>
    /// The player's units, as far as the state's numbers depend on them (Measure.UnitChoice, one choice for the whole app
    /// since 2026-12-21). Without a boost unit, psi with mph and bar with km/h, as before.
    /// </summary>
    public readonly struct LightUnits
    {
        public LightUnits(bool mph, string power) : this(mph, power, mph ? Measure.UnitChoice.Psi : Measure.UnitChoice.Bar)
        {
        }

        public LightUnits(bool mph, string power, string boost)
        {
            Mph = mph;
            Power = power;
            Boost = boost;
        }

        public bool Mph { get; }
        /// <summary>"bar", "psi" or "kpa" (Measure.UnitChoice); bar when not set.</summary>
        public string Boost { get; }
        /// <summary>"cv", "hp" or "kw".</summary>
        public string Power { get; }
    }
}
