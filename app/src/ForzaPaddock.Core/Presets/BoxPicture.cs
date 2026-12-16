using System;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// How a box's background picture fills the box: stretched to it (its shape lost), covering it (cut to its shape, the
    /// default), whole inside it (the rest left to the box's colour) or repeated at its own size from the top left.
    /// </summary>
    public enum PictureFill { Stretch, Cover, Contain, Tile }

    /// <summary>
    /// One box's background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay com transparência
    /// configurável", for "outros elementos estilísticos naquela mesma filosofia que o discord usa com os recursos
    /// 'nitro'"): a picture of the app's images folder (<see cref="ImageBoxes"/>), PNG, JPG, BMP or GIF, animated or not,
    /// drawn inside the box's shape over its background colour, with its own opacity and how it fills the box. Kept in the
    /// box's <see cref="BoxStyle"/> (the standard boxes' one, or the delta bar's own), so a preset's snapshot carries it.
    /// </summary>
    [DataContract]
    public sealed class BoxPicture
    {
        /// <summary>The box's kind, as in the presets ("Tunes", "Speedometer2"…).</summary>
        [DataMember(Order = 1)] public string box = "";
        /// <summary>The app's copy of the picture in its images folder (<see cref="ImageBoxes.IsSafeName"/>), "" for none.</summary>
        [DataMember(Order = 2)] public string image = "";
        /// <summary>The picture's own opacity, 0–1, over the box's colour (the box's whole opacity still applies after).</summary>
        [DataMember(Order = 3)] public float opacity = DefaultOpacity;
        /// <summary>A <see cref="PictureFill"/> name.</summary>
        [DataMember(Order = 4)] public string fill = nameof(PictureFill.Cover);

        /// <summary>The picture as it is: 100% (the agent's suggestion).</summary>
        public const float DefaultOpacity = 1f;

        /// <summary>Covering the box, cut to its shape (the agent's suggestion).</summary>
        public const PictureFill DefaultFill = PictureFill.Cover;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            box = "";
            image = "";
            opacity = DefaultOpacity;
            fill = DefaultFill.ToString();
        }

        public PictureFill Fill => Enum.TryParse(fill, out PictureFill f) && Enum.IsDefined(typeof(PictureFill), f) && f.ToString() == fill ? f : DefaultFill;

        /// <summary>Whether it has a picture to draw (a name the app gives).</summary>
        public bool Shows => ImageBoxes.IsSafeName(image);

        /// <summary>The opacity as drawn: 0–1, the default for a broken value.</summary>
        public float Opacity => float.IsNaN(opacity) || float.IsInfinity(opacity) ? DefaultOpacity : Math.Max(0f, Math.Min(1f, opacity));

        public BoxPicture Copy() => (BoxPicture)MemberwiseClone();
    }

    /// <summary>Where a background picture goes in a box, by its <see cref="PictureFill"/>.</summary>
    public static class BackgroundFit
    {
        /// <summary>
        /// The rectangle a picture of <paramref name="width"/> × <paramref name="height"/> is drawn at in an area of
        /// <paramref name="areaWidth"/> × <paramref name="areaHeight"/> (from the area's top left): the whole area
        /// (Stretch); as big as it covers it, in the middle, the rest cut (Cover); as big as it fits whole, in the middle
        /// (Contain); at its own size from the top left, the first of the tiles (Tile). Nothing for a picture or an area
        /// with no size.
        /// </summary>
        public static (float x, float y, float width, float height) Place(float width, float height, float areaWidth, float areaHeight, PictureFill fill)
        {
            if (width <= 0f || height <= 0f || areaWidth <= 0f || areaHeight <= 0f) return (0f, 0f, 0f, 0f);
            switch (fill)
            {
                case PictureFill.Stretch:
                    return (0f, 0f, areaWidth, areaHeight);
                case PictureFill.Tile:
                    return (0f, 0f, width, height);
                default:
                    var k = fill == PictureFill.Contain ? Math.Min(areaWidth / width, areaHeight / height) : Math.Max(areaWidth / width, areaHeight / height);
                    var w = width * k;
                    var h = height * k;
                    return ((areaWidth - w) / 2f, (areaHeight - h) / 2f, w, h);
            }
        }
    }
}
