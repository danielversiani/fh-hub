using System.Collections.Generic;

namespace ForzaPaddock.Core.Races
{
    /// <summary>What the upcoming races box draws at one moment (ADR-0030).</summary>
    public sealed class RacesBoard
    {
        public ChampionshipView View = new ChampionshipView();
        /// <summary>One per race, in order.</summary>
        public List<RaceTile> Tiles = new List<RaceTile>();
        /// <summary>The cars to pick, best first (empty when the player has no lap on these routes).</summary>
        public List<CarPickLine> Picks = new List<CarPickLine>();
        /// <summary>The car suggestion shows: at the sign-up, with the option on.</summary>
        public bool ShowPicks;
        /// <summary>Only cars off the meta lists (the box's own button).</summary>
        public bool OffMeta;
        /// <summary>The class the suggestion is for ("A"), or null for every class.</summary>
        public string? Class;
        /// <summary>The class was not read on the screen: it is the last car's.</summary>
        public bool ClassFromCar;
        /// <summary>The box shows now (it hides a while after the last screen, when the player chose so).</summary>
        public bool Visible = true;
    }

    /// <summary>One race of the box: the slot, the line to draw and the player's best there.</summary>
    public sealed class RaceTile
    {
        public RaceSlot Slot = new RaceSlot();
        /// <summary>The route's line, x and y with y pointing south (north up), any scale; null = the name only.</summary>
        public List<(double x, double y)>? Line;
        /// <summary>
        /// With no line: the route's points as they are, in no order (x, y pointing south). The cards' dotted drawing needs
        /// none, so every known route draws (2026-12-19), without a start, which the points do not tell.
        /// </summary>
        public List<double[]>? Points;
        /// <summary>The line is closed (a circuit).</summary>
        public bool Closed;
        /// <summary>The player's best here with the car driven last: a lap on a circuit, a run on a sprint (s).</summary>
        public double? Best;
        /// <summary>The race on now: a tune of the car driven last that serves it (2026-12-19), or null. Only the cards show it.</summary>
        public RaceTune? Tune;
    }

    /// <summary>A car the box suggests, with its name and whether it is on a meta list in this class.</summary>
    public sealed class CarPickLine
    {
        public string Name = "";
        public CarPickRow Row = new CarPickRow();
        public bool Meta;
        /// <summary>The name is the app's guess (the save's tunes), not proven by a screen: shown with a "?" (2026-12-12).</summary>
        public bool Guess;
        /// <summary>No name to trust: <see cref="Name"/> is "Car no. 77" (no link, or a guess the number's laps contradict).</summary>
        public bool Unnamed;
    }
}
