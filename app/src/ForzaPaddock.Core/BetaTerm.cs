using System;

namespace ForzaPaddock.Core
{
    /// <summary>
    /// How long a beta copy of the app keeps working (the owner, 2026-12-21: "45 dias tá bom. Venceu derruba tudo."). A beta
    /// works for <see cref="Days"/> days counted from the day it was built, warns in its last <see cref="WarnDays"/>, and then
    /// stops. The site can stop a beta sooner: its /data/app.json names the oldest beta still accepted (a copy that leaked, a
    /// bad one). A final version (no "-beta" in its number) never ends, nor does a copy whose build day is unknown.
    /// </summary>
    public static class BetaTerm
    {
        /// <summary>The days a beta works, from the day it was built.</summary>
        public const int Days = 45;

        /// <summary>The last days, in which the app says the beta is about to end.</summary>
        public const int WarnDays = 7;

        public enum State
        {
            /// <summary>Not a beta, or its build day is unknown: it never ends.</summary>
            None,
            /// <summary>A beta in its time.</summary>
            Fine,
            /// <summary>In its last days: the app warns.</summary>
            Ending,
            /// <summary>Over: the app stops.</summary>
            Over,
        }

        /// <summary>What the app makes of its own copy today.</summary>
        public readonly struct Verdict
        {
            public Verdict(State state, int daysLeft, bool retired)
            {
                Is = state;
                DaysLeft = daysLeft;
                Retired = retired;
            }

            public State Is { get; }

            /// <summary>The whole days still left (0 once over).</summary>
            public int DaysLeft { get; }

            /// <summary>Over because the site no longer accepts this beta, before its days ran out.</summary>
            public bool Retired { get; }
        }

        /// <summary>Whether a version is a beta ("0.1.1-beta.6"); a final one ("0.2.0") is not.</summary>
        public static bool IsBeta(string? version) =>
            version != null && version.IndexOf("-beta", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// The verdict for a copy: its <paramref name="version"/>, the day it was built, today, and the oldest beta the site still
        /// accepts (null when the site has not said or could not be reached).
        /// </summary>
        public static Verdict Of(string? version, DateTime? builtOn, DateTime today, string? oldestAccepted)
        {
            if (!IsBeta(version) || builtOn == null) return new Verdict(State.None, int.MaxValue, false);
            if (oldestAccepted != null && AppVersion.IsNewer(oldestAccepted, version)) return new Verdict(State.Over, 0, true);
            var left = Days - (int)Math.Floor((today.Date - builtOn.Value.Date).TotalDays);
            if (left <= 0) return new Verdict(State.Over, 0, false);
            return new Verdict(left <= WarnDays ? State.Ending : State.Fine, left, false);
        }

        /// <summary>
        /// Today as the app counts it: the clock's day, never before the latest day the app has already seen (a clock turned
        /// back does not give a beta more days).
        /// </summary>
        public static DateTime Today(DateTime clock, DateTime? latestSeen) =>
            latestSeen != null && latestSeen.Value.Date > clock.Date ? latestSeen.Value.Date : clock.Date;
    }
}
