using System;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The inputs box's models (the owner, 2026-11-28: "the previous one, this current one, maybe another
    /// kind"): his TELEMETRY reference (the default), the first box (trace and bars) and a wheel.
    /// </summary>
    public enum InputsModel
    {
        /// <summary>A vertical label, the trace, three bars and a round dial with the gear and speed.</summary>
        Telemetry,
        /// <summary>The first box: the last seconds of throttle, brake and steering, and two bars.</summary>
        Classic,
        /// <summary>A steering wheel that turns, the pedals as bars, and the gear.</summary>
        Wheel,
    }

    /// <summary>The tyres box: around a car seen from above (the default), or the first 2 × 2 grid.</summary>
    public enum TyresModel { Car, Grid }

    /// <summary>
    /// The upcoming races box's formats (ADR-0030, item 5; the owner chose to have all three): a list
    /// down one side (B, the default: it fits beside the game's menus at 16:9), the routes side by side
    /// (A), or the race on now large with the others small (C).
    /// </summary>
    public enum RacesModel { List, SideBySide, Focus }

    /// <summary>
    /// What the standard boxes show and when the slip box warns: the player's, kept in the app's settings
    /// (Overlays page). The look of the boxes is <see cref="BoxStyle"/>; this is their content.
    /// </summary>
    [DataContract]
    public sealed class BoxOptions
    {
        [DataMember(Order = 1)] public string inputs = nameof(InputsModel.Telemetry);
        [DataMember(Order = 2)] public string tyres = nameof(TyresModel.Car);
        [DataMember(Order = 3)] public string slipSensitivity = nameof(SlipSensitivity.Medium);
        [DataMember(Order = 4)] public bool warnSpin = true;
        [DataMember(Order = 5)] public bool warnLock = true;
        [DataMember(Order = 6)] public bool warnUnder = true;
        [DataMember(Order = 7)] public bool warnOver = true;
        /// <summary>The slip box says what the slide cost ("−4 km/h").</summary>
        [DataMember(Order = 8)] public bool slipCost = true;
        /// <summary>The ghost on the pedals' bars (ADR-0029): a thin purple tick at its level.</summary>
        [DataMember(Order = 9)] public bool ghostBars = true;
        /// <summary>The ghost on the pedals' graph: its throttle in solid purple, its brake dashed.</summary>
        [DataMember(Order = 10)] public bool ghostGraph = true;
        /// <summary>Only the ghost's brake, so the box does not fill up.</summary>
        [DataMember(Order = 11)] public bool ghostBrakeOnly;
        /// <summary>The upcoming races box's format (<see cref="RacesModel"/>).</summary>
        [DataMember(Order = 12)] public string races = nameof(RacesModel.List);
        /// <summary>The car suggestion under the routes, at the sign-up (ADR-0030, item 6).</summary>
        [DataMember(Order = 13)] public bool racesCarPick = true;
        /// <summary>Only cars off the meta lists in the suggestion (the box's own button).</summary>
        [DataMember(Order = 14)] public bool racesOffMeta;
        /// <summary>The box hides this many seconds after the last championship screen; 0 = it stays in the menus.</summary>
        [DataMember(Order = 15)] public int racesHide;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new BoxOptions();
            foreach (var field in typeof(BoxOptions).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public InputsModel Inputs => Parse(inputs, InputsModel.Telemetry);
        public TyresModel Tyres => Parse(tyres, TyresModel.Car);
        public SlipSensitivity SlipSensitivity => Parse(slipSensitivity, SlipSensitivity.Medium);
        public RacesModel Races => Parse(races, RacesModel.List);

        /// <summary>The choices for <see cref="racesHide"/>, in seconds.</summary>
        public static readonly int[] RacesHideChoices = { 0, 15, 30, 60 };

        public void Clean()
        {
            inputs = Inputs.ToString();
            tyres = Tyres.ToString();
            slipSensitivity = SlipSensitivity.ToString();
            races = Races.ToString();
            if (Array.IndexOf(RacesHideChoices, racesHide) < 0) racesHide = 0;
        }

        /// <summary>Puts the slip choices on the session's judge.</summary>
        public void ApplyTo(SlipJudge judge)
        {
            judge.Sensitivity = SlipSensitivity;
            judge.WarnSpin = warnSpin;
            judge.WarnLock = warnLock;
            judge.WarnUnder = warnUnder;
            judge.WarnOver = warnOver;
        }

        private static T Parse<T>(string? text, T fallback) where T : struct =>
            text != null && Enum.TryParse(text, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;
    }
}
