using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>Whose a shortcut is: one of the app's own keys, the overlay presets' or the feel presets'.</summary>
    public enum ShortcutSide
    {
        /// <summary>A key of its own (recording laps, the sheet mode): never shared.</summary>
        App,
        /// <summary>An overlay preset's, or the next overlay preset's.</summary>
        Overlay,
        /// <summary>A feel preset's, or the next feel preset's.</summary>
        Feel,
    }

    /// <summary>One shortcut the app keeps: its text ("" = none; one text per key, as the app writes it) and whose it is.</summary>
    public readonly struct ShortcutClaim
    {
        public ShortcutClaim(string? key, ShortcutSide side)
        {
            Key = key ?? "";
            Side = side;
        }

        public string Key { get; }
        public ShortcutSide Side { get; }
    }

    /// <summary>
    /// Which shortcuts work and what each press sets off, for the keyboard and for the controller alike. The owner's point
    /// (2026-12-15): "se só de ter um atalho, a pessoa pode colocar o mesmo atalho pras duas coisas se quiser que mude junto
    /// ou atalhos diferentes se quiser que mude coisas separadas pra situações específicas". So one shortcut may be one
    /// overlay action (a preset or the next preset) and one feel action (a preset or the next feel preset) at once: one
    /// press switches both. Any other two on the same shortcut clash, and both are left out (a file changed by hand: the
    /// window refuses them before), as before the feel presets.
    /// </summary>
    public sealed class ShortcutPlan
    {
        private ShortcutPlan(int[] clash, List<int[]> groups)
        {
            Clash = clash;
            Groups = groups;
        }

        /// <summary>For each claim, the first other claim it clashes with, or -1 when it works (or has no shortcut).</summary>
        public IReadOnlyList<int> Clash { get; }

        /// <summary>
        /// The claims that work, one group per shortcut, in the order of each group's first claim: what one press sets off
        /// (at most one overlay claim and one feel claim). The app's own keys are left out: they are registered apart.
        /// </summary>
        public IReadOnlyList<int[]> Groups { get; }

        /// <summary>Two claims may be the same shortcut: one overlay action and one feel action.</summary>
        public static bool MayShare(ShortcutSide a, ShortcutSide b) =>
            (a == ShortcutSide.Overlay && b == ShortcutSide.Feel) || (a == ShortcutSide.Feel && b == ShortcutSide.Overlay);

        /// <summary>
        /// The first claim, other than <paramref name="self"/>, that already is <paramref name="key"/> and may not share it with
        /// a claim of <paramref name="side"/>; -1 when the key is free for it (or empty). The window refuses a new shortcut then.
        /// </summary>
        public static int Holder(IReadOnlyList<ShortcutClaim> claims, string? key, ShortcutSide side, int self = -1)
        {
            if (string.IsNullOrEmpty(key)) return -1;
            for (var i = 0; i < claims.Count; i++)
            {
                if (i == self || !string.Equals(claims[i].Key, key, StringComparison.Ordinal)) continue;
                if (!MayShare(side, claims[i].Side)) return i;
            }
            return -1;
        }

        public static ShortcutPlan Of(IReadOnlyList<ShortcutClaim> claims)
        {
            var clash = new int[claims.Count];
            var groups = new List<int[]>();
            var byKey = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var order = new List<string>();
            for (var i = 0; i < claims.Count; i++)
            {
                var c = claims[i];
                clash[i] = Holder(claims, c.Key, c.Side, i);
                if (c.Key.Length == 0 || clash[i] >= 0 || c.Side == ShortcutSide.App) continue;
                if (!byKey.TryGetValue(c.Key, out var list))
                {
                    byKey[c.Key] = list = new List<int>();
                    order.Add(c.Key);
                }
                list.Add(i);
            }
            foreach (var key in order) groups.Add(byKey[key].ToArray());
            return new ShortcutPlan(clash, groups);
        }
    }
}
