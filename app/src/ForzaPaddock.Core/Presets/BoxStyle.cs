using System;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Speedo;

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
        public byte WindowAlpha => (byte)Math.Round(255f * (float.IsNaN(boxOpacity) ? 1f : Math.Max(MinBoxOpacity, Math.Min(1f, boxOpacity))));

        public BoxFill Fill =>Enum.TryParse(fill, out BoxFill f) && Enum.IsDefined(typeof(BoxFill), f) ? f : BoxFill.Box;

        /// <summary>Text needs its own shadow to read over the game: no box, or a see-through one.</summary>
        public bool TextNeedsShadow => Fill != BoxFill.Box || opacity < 0.55f;

        /// <summary>The look of the standard boxes until the player changes it: the site's dark box.</summary>
        public static BoxStyle Standard() => new BoxStyle();

        /// <summary>No box (the delta bar's default); picking "box" gives a light, borderless one.</summary>
        public static BoxStyle Bare() => new BoxStyle { fill = nameof(BoxFill.None), opacity = 0.6f, border = false };

        public BoxStyle Copy() => (BoxStyle)MemberwiseClone();

        public void Clean()
        {
            fill = Fill.ToString();
            opacity = Unit(opacity, 0.88f);
            boxOpacity = float.IsNaN(boxOpacity) || float.IsInfinity(boxOpacity) ? 1f : Math.Max(MinBoxOpacity, Math.Min(1f, boxOpacity));
            borderWidth = float.IsNaN(borderWidth) ? 1f : Math.Max(0.5f, Math.Min(8f, borderWidth));
            corner = float.IsNaN(corner) ? 2f : Math.Max(0f, Math.Min(12f, corner));
            colour = SpeedoColour.TryParse(colour, out var c) ? SpeedoColour.Text(c) : "#FF0E1012";
            borderColour = SpeedoColour.TryParse(borderColour, out var b) ? SpeedoColour.Text(b) : "#3CFFFFFF";
        }

        private static float Unit(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(0f, Math.Min(1f, value));
    }
}
