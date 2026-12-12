using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>What sits behind a box: a box, a soft shadow, or nothing.</summary>
    public enum BoxFill { Box, Shadow, None }

    /// <summary>
    /// The background of the boxes over the game (the owner's request of 2026-11-28: with or without a
    /// box, its opacity, a border and its thickness, for every overlay). The standard boxes share one; the
    /// delta bar has its own, with no box by default.
    /// </summary>
    [DataContract]
    public sealed class BoxStyle
    {
        [DataMember(Order = 1)] public string fill = nameof(BoxFill.Box);
        /// <summary>0–1.</summary>
        [DataMember(Order = 2)] public float opacity = 0.88f;
        [DataMember(Order = 3)] public string colour = "#FF0E1012";
        [DataMember(Order = 4)] public bool border = true;
        /// <summary>Pixels at 1080p.</summary>
        [DataMember(Order = 5)] public float borderWidth = 1f;
        [DataMember(Order = 6)] public string borderColour = "#3CFFFFFF";
        /// <summary>
        /// The site's lime bar on the left. Off since 2026-12-04 (the owner: it "polui o visual"); stored
        /// under a new name so the old "stripe": true of every saved style is dropped and the bar goes away.
        /// </summary>
        [DataMember(Name = "accentBar", Order = 7)] public bool stripe;
        /// <summary>Corner radius in pixels: 2 is the site's (the owner chose square corners).</summary>
        [DataMember(Order = 8)] public float corner = 2f;
        /// <summary>
        /// The whole box's opacity, text and drawings included, 0.5–1 (the owner's request of 2026-12-04:
        /// "de 50 a 100% está bom"). Over the game Windows applies it, at no cost; <see cref="opacity"/> is
        /// the background's alone.
        /// </summary>
        [DataMember(Order = 9)] public float boxOpacity = 1f;
        /// <summary>
        /// Boxes with an opacity of their own (the owner's request of 2026-12-08: the tunes box more solid,
        /// the minimap lighter). A box not listed follows <see cref="boxOpacity"/>.
        /// </summary>
        [DataMember(Order = 10)] public List<OwnOpacity>? ownOpacity;
        /// <summary>
        /// Each box's own background opacity, 0–1 (the owner's request of 2026-12-08: set on each overlay's
        /// own page, no longer one for all in Layout). A box not listed keeps <see cref="opacity"/>, the
        /// value all of them shared until then.
        /// </summary>
        [DataMember(Order = 11)] public List<OwnOpacity>? ownBackground;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new BoxStyle();
            foreach (var field in typeof(BoxStyle).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        /// <summary>The lowest <see cref="boxOpacity"/>: below half, a box would be hard to read.</summary>
        public const float MinBoxOpacity = 0.5f;

        /// <summary><see cref="boxOpacity"/> as the 0–255 a layered window takes.</summary>
        public byte WindowAlpha => Alpha(boxOpacity);

        /// <summary>A box's own opacity, or null when it follows the others.</summary>
        public float? OwnOpacityOf(BoxKind kind) => ownOpacity?.FirstOrDefault(o => o.box == kind.ToString())?.opacity is float v ? WholeBox(v) : (float?)null;

        /// <summary>
        /// The whole-box opacity a box is drawn with: its own, or the shared one. The speedometer never
        /// followed the shared one (it has no box): it is whole unless given its own.
        /// </summary>
        public float BoxOpacityOf(BoxKind kind) => OwnOpacityOf(kind) ?? (kind == BoxKind.Speedometer ? 1f : WholeBox(boxOpacity));

        /// <summary><see cref="BoxOpacityOf"/> as the 0–255 a layered window takes.</summary>
        public byte WindowAlphaOf(BoxKind kind) => Alpha(BoxOpacityOf(kind));

        /// <summary>Gives a box its own opacity, or (null) makes it follow the others again.</summary>
        public void SetOwnOpacity(BoxKind kind, float? value)
        {
            ownOpacity?.RemoveAll(o => o.box == kind.ToString());
            if (value == null)
            {
                if (ownOpacity?.Count == 0) ownOpacity = null;
                return;
            }
            (ownOpacity ??= new List<OwnOpacity>()).Add(new OwnOpacity { box = kind.ToString(), opacity = WholeBox(value.Value) });
        }

        /// <summary>A box's background opacity: its own, or the one all boxes shared before 2026-12-08.</summary>
        public float BackgroundOf(BoxKind kind) =>
            ownBackground?.FirstOrDefault(o => o.box == kind.ToString())?.opacity is float v ? Unit(v, opacity) : opacity;

        /// <summary>Gives a box its own background opacity (0–1).</summary>
        public void SetBackground(BoxKind kind, float value)
        {
            ownBackground?.RemoveAll(o => o.box == kind.ToString());
            (ownBackground ??= new List<OwnOpacity>()).Add(new OwnOpacity { box = kind.ToString(), opacity = Unit(value, opacity) });
        }

        /// <summary>
        /// The style one box is drawn with: its own background opacity in place of the shared one. Only
        /// for drawing (a light copy: it shares the lists with this one).
        /// </summary>
        public BoxStyle ForBox(BoxKind kind)
        {
            var background = BackgroundOf(kind);
            if (background == opacity) return this;
            var copy = (BoxStyle)MemberwiseClone();
            copy.opacity = background;
            return copy;
        }

        private static float WholeBox(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Math.Max(MinBoxOpacity, Math.Min(1f, value));

        private static byte Alpha(float value) => (byte)Math.Round(255f * WholeBox(value));

        public BoxFill Fill =>Enum.TryParse(fill, out BoxFill f) && Enum.IsDefined(typeof(BoxFill), f) ? f : BoxFill.Box;

        /// <summary>Text needs its own shadow to read over the game: no box, or a see-through one.</summary>
        public bool TextNeedsShadow => Fill != BoxFill.Box || opacity < 0.55f;

        /// <summary>The look of the standard boxes until the player changes it: the site's dark box.</summary>
        public static BoxStyle Standard() => new BoxStyle();

        /// <summary>No box (the delta bar's default); picking "box" gives a light, borderless one.</summary>
        public static BoxStyle Bare() => new BoxStyle { fill = nameof(BoxFill.None), opacity = 0.6f, border = false };

        public BoxStyle Copy()
        {
            var copy = (BoxStyle)MemberwiseClone();
            copy.ownOpacity = ownOpacity?.Select(o => new OwnOpacity { box = o.box, opacity = o.opacity }).ToList();
            copy.ownBackground = ownBackground?.Select(o => new OwnOpacity { box = o.box, opacity = o.opacity }).ToList();
            return copy;
        }

        public void Clean()
        {
            fill = Fill.ToString();
            opacity = Unit(opacity, 0.88f);
            boxOpacity = WholeBox(boxOpacity);
            // One entry per box, of a box that exists: the whole box within 50–100%, a background 0–100%.
            ownOpacity = PerBox(ownOpacity, WholeBox);
            var shared = opacity;
            ownBackground = PerBox(ownBackground, v => Unit(v, shared));
            borderWidth = float.IsNaN(borderWidth) ? 1f : Math.Max(0.5f, Math.Min(8f, borderWidth));
            corner = float.IsNaN(corner) ? 2f : Math.Max(0f, Math.Min(12f, corner));
            colour = SpeedoColour.TryParse(colour, out var c) ? SpeedoColour.Text(c) : "#FF0E1012";
            borderColour = SpeedoColour.TryParse(borderColour, out var b) ? SpeedoColour.Text(b) : "#3CFFFFFF";
        }

        private static List<OwnOpacity>? PerBox(List<OwnOpacity>? list, Func<float, float> clamp)
        {
            if (list == null) return null;
            var clean = list
                .Where(o => o != null && Enum.TryParse(o.box, out BoxKind k) && Enum.IsDefined(typeof(BoxKind), k) && k.ToString() == o.box)
                .GroupBy(o => o.box).Select(g => new OwnOpacity { box = g.Key, opacity = clamp(g.Last().opacity) }).ToList();
            return clean.Count == 0 ? null : clean;
        }

        private static float Unit(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(0f, Math.Min(1f, value));
    }

    /// <summary>One box's own opacity: of the whole box (<see cref="BoxStyle.ownOpacity"/>) or of its background (<see cref="BoxStyle.ownBackground"/>).</summary>
    [DataContract]
    public sealed class OwnOpacity
    {
        /// <summary>The box's kind, as in the presets ("Tunes", "Radar"…).</summary>
        [DataMember(Order = 1)] public string box = "";
        /// <summary>0.5–1 for the whole box, 0–1 for a background.</summary>
        [DataMember(Order = 2)] public float opacity = 1f;
    }
}
