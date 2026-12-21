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
    /// The box's colour (the owner, 2026-12-15: "cor sólida (RGB) ou gradiente (com diferentes tipos, vertical, horizontal,
    /// radial...)"): one colour, or a gradient from <see cref="BoxStyle.colour"/> to <see cref="BoxStyle.colour2"/> from top
    /// to bottom, left to right, top left to bottom right, or the middle out.
    /// </summary>
    public enum BoxGradient { Solid, Vertical, Horizontal, Diagonal, Radial }

    /// <summary>
    /// The text's shadow (the owner, 2026-12-15: "com ou sem sombra, sombra dura ou macia"): the app's rule (a dark copy a
    /// pixel away, only over a see-through box or none), none at all, a hard one (a sharp copy, no blur: the site's hard
    /// shadows) or a soft one (blurred).
    /// </summary>
    public enum ShadowLook { Auto, None, Hard, Soft }

    /// <summary>
    /// The boxes' visual language (the owner, 2026-12-19, after the demo in the look of the pixel-art cards he liked: "dá pra
    /// ter esses que vc criou como uma opção a mais, mas manter os outros estilos"): the site's look (graphite box, square
    /// corners, the box's own colours), or the cards (a black rounded card with a soft top light, a numbered small label,
    /// dotted meters). One more option beside the others; the classic stays the default.
    /// </summary>
    public enum BoxLookStyle { Classic, Cards }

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
        /// <summary>
        /// Each box's own background picture (the owner, 2026-12-14: "pode entrar como fundo de um overlay com
        /// transparência configurável"), with its opacity and how it fills the box. A box not listed has none.
        /// </summary>
        [DataMember(Order = 12)] public List<BoxPicture>? ownPicture;
        /// <summary>
        /// The typeface of the boxes' text (the owner, 2026-12-15: "Outras opções de fontes"; his answer the same day: "Lista
        /// + do Windows"): "" for the app's own (Segoe UI for the words, Bahnschrift for the numbers, Barlow for the game-like
        /// look), else a family's name, one that ships with the app or one installed on the player's PC. A name the PC does
        /// not have draws the app's own, without a word.
        /// </summary>
        [DataMember(Order = 13)] public string font = "";
        /// <summary>
        /// The colour of the boxes' plain text, the white and grey of names, numbers and labels (the owner, 2026-12-15: "mudar
        /// as cores das fontes (RGB)"): "" for the app's own, else "#AARRGGBB". The colours that mean something (better and
        /// worse, warnings, the classes, the ghost, the lime accent) stay as they are (the agent's suggestion).
        /// </summary>
        [DataMember(Order = 14)] public string textColour = "";
        /// <summary>The text's shadow: a <see cref="ShadowLook"/> name; the app's rule by default.</summary>
        [DataMember(Order = 15)] public string textShadow = nameof(ShadowLook.Auto);
        /// <summary>The colour of a hard or soft shadow, "#AARRGGBB" (its alpha is the shadow's strength).</summary>
        [DataMember(Order = 16)] public string shadowColour = DefaultShadowColour;
        /// <summary>
        /// How far a hard or soft shadow falls down and right, in pixels, <see cref="MinShadowDistance"/>–<see cref="MaxShadowDistance"/>
        /// (0 makes a soft one a glow all round).
        /// </summary>
        [DataMember(Order = 17)] public float shadowDistance = DefaultShadowDistance;
        /// <summary>The box's colour: a <see cref="BoxGradient"/> name, one colour by default.</summary>
        [DataMember(Order = 18)] public string gradient = nameof(BoxGradient.Solid);
        /// <summary>A gradient's second colour, "#AARRGGBB", under the same background opacity as <see cref="colour"/>.</summary>
        [DataMember(Order = 19)] public string colour2 = DefaultColour2;
        /// <summary>
        /// Each box's own look (the owner's answer of 2026-12-15, "Todas as caixas": one look for all, and each box may have
        /// its own, as its opacity and background): every part null follows the shared one. A box not listed follows them all.
        /// </summary>
        [DataMember(Order = 20)] public List<BoxLook>? ownLook;
        /// <summary>
        /// The visual language (2026-12-19): a <see cref="BoxLookStyle"/> name, the classic by default. The cards draw their
        /// own frame (rounded <see cref="CardCorner"/>, their own dark gradient, no border, no bar): the colour, gradient,
        /// border, bar and corner options do not apply to them, the opacities and the picture do.
        /// </summary>
        [DataMember(Order = 21)] public string look = nameof(BoxLookStyle.Classic);

        /// <summary>The app's text shadow, as a colour of its own: black at 190 of 255.</summary>
        public const string DefaultShadowColour = "#BE000000";
        /// <summary>Two pixels: a hard shadow that shows, like the site's (the agent's suggestion).</summary>
        public const float DefaultShadowDistance = 2f;
        public const float MinShadowDistance = 0f, MaxShadowDistance = 8f;
        /// <summary>A gradient's second colour until the player picks one: a lighter graphite than the box's (the agent's suggestion).</summary>
        public const string DefaultColour2 = "#FF2A3037";
        /// <summary>The longest family name kept (Windows' own are far shorter).</summary>
        public const int MaxFontName = 100;
        /// <summary>The cards' corner radius in pixels at 1080p (the demo's 14 px), above the classic corner's range.</summary>
        public const float CardCorner = 14f;

        /// <summary>
        /// The range of a box's text size (<see cref="BoxLook.textSize"/>; the owner, 2026-12-20: "O que precisa ser possível é a
        /// pessoa controlar o tamanho das letras ali na hora de editar o layout"), as a share of the app's own size, and its
        /// step: 60% to 180% in steps of 10% (the agent's suggestion: under 60% nothing reads, past 180% the texts leave their box).
        /// </summary>
        public const float MinTextSize = 0.6f, MaxTextSize = 1.8f, TextSizeStep = 0.1f;

        /// <summary>
        /// The range of a box's title size (<see cref="BoxLook.titleSize"/>; the owner, 2026-12-21: "o título está gigante enquanto
        /// o texto de dentro da caixa ficou bom ... dar esse controle pro usuário"), on top of its text size: 40% to 160% in steps
        /// of 10% (the agent's suggestion: the titles were the ones too big, so the range goes further down than up).
        /// </summary>
        public const float MinTitleSize = 0.4f, MaxTitleSize = 1.6f;

        /// <summary>
        /// The box's text size as drawn, 1 for the app's own: set by <see cref="ForBox"/> on the copy a box is drawn with (from
        /// its own look), never written to a file.
        /// </summary>
        public float TextScale => _textScale ?? 1f;

        private float? _textScale;

        /// <summary>The box's title size as drawn, on top of <see cref="TextScale"/>; 1 for the app's own. Set like it.</summary>
        public float TitleScale => _titleScale ?? 1f;

        private float? _titleScale;

        /// <summary>
        /// The background picture to draw with this style: set by <see cref="ForBox"/> on the light copy a box is drawn
        /// with, never written to a file.
        /// </summary>
        public BoxPicture? Picture { get; private set; }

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
        /// followed the shared one (it has no box): it is whole unless given its own, and so is every extra
        /// speedometer (2026-12-13).
        /// </summary>
        public float BoxOpacityOf(BoxKind kind) => OwnOpacityOf(kind) ?? (SpeedoSlots.Is(kind) ? 1f : WholeBox(boxOpacity));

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
        /// The style one box is drawn with: its own background opacity in place of the shared one, and its background
        /// picture (<see cref="Picture"/>, 2026-12-14). Only for drawing (a light copy: it shares the lists with this one).
        /// </summary>
        public BoxStyle ForBox(BoxKind kind)
        {
            var background = BackgroundOf(kind);
            var picture = PictureShown(kind);
            // Its own look (2026-12-15): each part it has in place of the shared one.
            var look = LookOf(kind);
            if (background == opacity && picture == Picture && look == null && _textScale == null) return this;
            var copy = (BoxStyle)MemberwiseClone();
            copy.opacity = background;
            copy.Picture = picture;
            // Its text size (2026-12-20): only a box's own, there is no shared one.
            copy._textScale = look?.textSize;
            copy._titleScale = look?.titleSize;
            if (look != null)
            {
                copy.font = look.font ?? font;
                copy.textColour = look.textColour ?? textColour;
                copy.textShadow = look.textShadow ?? textShadow;
                copy.shadowColour = look.shadowColour ?? shadowColour;
                copy.shadowDistance = look.shadowDistance ?? shadowDistance;
                copy.gradient = look.gradient ?? gradient;
                copy.colour = look.colour ?? colour;
                copy.colour2 = look.colour2 ?? colour2;
                copy.look = look.look ?? this.look;
            }
            return copy;
        }

        /// <summary>The visual language (a broken name is the classic).</summary>
        public BoxLookStyle LookStyle =>
            Enum.TryParse(look, out BoxLookStyle v) && Enum.IsDefined(typeof(BoxLookStyle), v) && v.ToString() == look ? v : BoxLookStyle.Classic;

        /// <summary>The box is drawn as a card (2026-12-19).</summary>
        public bool IsCards => LookStyle == BoxLookStyle.Cards;

        /// <summary>The box's colour: one colour or a gradient's kind (a broken name is one colour).</summary>
        public BoxGradient Gradient =>
            Enum.TryParse(gradient, out BoxGradient v) && Enum.IsDefined(typeof(BoxGradient), v) && v.ToString() == gradient ? v : BoxGradient.Solid;

        /// <summary>The text's shadow (a broken name is the app's rule).</summary>
        public ShadowLook TextShadow =>
            Enum.TryParse(textShadow, out ShadowLook v) && Enum.IsDefined(typeof(ShadowLook), v) && v.ToString() == textShadow ? v : ShadowLook.Auto;

        /// <summary>The shadow's distance as drawn: within its range, the default for a broken value.</summary>
        public float ShadowDistance => Distance(shadowDistance) ?? DefaultShadowDistance;

        /// <summary>
        /// Whether a box drawn with this style keeps the app's own text in every way (font, colour and shadow): the painters
        /// then draw exactly as before 2026-12-15.
        /// </summary>
        public bool PlainText => font.Length == 0 && textColour.Length == 0 && TextShadow == ShadowLook.Auto;

        /// <summary>A box's text size (2026-12-20), 1 for the app's own.</summary>
        public float TextSizeOf(BoxKind kind) => LookOf(kind)?.textSize ?? 1f;

        /// <summary>Gives a box a text size (kept in its range and step; 1, or null, for the app's own).</summary>
        public void SetTextSize(BoxKind kind, float? size) => SetLook(kind, l => l.textSize = size);

        /// <summary>A box's title size (2026-12-21), 1 for the app's own.</summary>
        public float TitleSizeOf(BoxKind kind) => LookOf(kind)?.titleSize ?? 1f;

        /// <summary>Gives a box a title size (kept in its range and step; 1, or null, for the app's own).</summary>
        public void SetTitleSize(BoxKind kind, float? size) => SetLook(kind, l => l.titleSize = size);

        /// <summary>The title size one step away from <paramref name="current"/>, like <see cref="NextTextSize"/>.</summary>
        public static float NextTitleSize(float current, int steps) =>
            steps == 0 ? 1f : TitleSize(current + steps * TextSizeStep) ?? 1f;

        /// <summary>A title size as kept: within its range, on the text size's step; null for none, a broken one, or 1.</summary>
        internal static float? TitleSize(float? value) => Stepped(value, MinTitleSize, MaxTitleSize);

        /// <summary>
        /// The text size one step away from <paramref name="current"/>: <paramref name="steps"/> of <see cref="TextSizeStep"/>
        /// up or down, within the range; 0 steps is back to the app's own (1).
        /// </summary>
        public static float NextTextSize(float current, int steps) =>
            steps == 0 ? 1f : TextSize(current + steps * TextSizeStep) ?? 1f;

        /// <summary>A text size as kept: within its range, on its step; null for none, a broken one, or the app's own (1).</summary>
        internal static float? TextSize(float? value) => Stepped(value, MinTextSize, MaxTextSize);

        private static float? Stepped(float? value, float min, float max)
        {
            if (!(value is float v) || float.IsNaN(v) || float.IsInfinity(v)) return null;
            v = Math.Max(min, Math.Min(max, v));
            var steps = (float)Math.Round(v / TextSizeStep, MidpointRounding.AwayFromZero);
            var kept = (float)Math.Round(steps * TextSizeStep, 2);
            return Math.Abs(kept - 1f) < 0.001f ? (float?)null : kept;
        }

        /// <summary>A box's own look, or null when it follows the shared one in every part.</summary>
        public BoxLook? LookOf(BoxKind kind)
        {
            if (ownLook == null) return null;
            var name = kind.ToString();
            for (var i = ownLook.Count - 1; i >= 0; i--)
                if (ownLook[i] != null && ownLook[i].box == name) return ownLook[i].Empty ? null : ownLook[i];
            return null;
        }

        /// <summary>
        /// Changes a box's own look: <paramref name="change"/> sets the parts it has (null = follows the shared one). The
        /// entry goes once it says nothing; the list, once it is empty.
        /// </summary>
        public void SetLook(BoxKind kind, Action<BoxLook> change)
        {
            var name = kind.ToString();
            BoxLook? entry = null;
            if (ownLook != null)
                for (var i = ownLook.Count - 1; i >= 0 && entry == null; i--)
                    if (ownLook[i] != null && ownLook[i].box == name) entry = ownLook[i];
            if (entry == null)
            {
                entry = new BoxLook { box = name };
                (ownLook ??= new List<BoxLook>()).Add(entry);
            }
            change(entry);
            entry.Clean();
            if (!entry.Empty) return;
            ownLook!.RemoveAll(l => l == null || l.box == name);
            if (ownLook.Count == 0) ownLook = null;
        }

        /// <summary>A box's background picture entry, with or without a picture (its fill and opacity are kept without one), or null.</summary>
        public BoxPicture? PictureOf(BoxKind kind)
        {
            if (ownPicture == null) return null;
            var name = kind.ToString();
            for (var i = ownPicture.Count - 1; i >= 0; i--)
                if (ownPicture[i] != null && ownPicture[i].box == name) return ownPicture[i];
            return null;
        }

        /// <summary>A box's background picture when it has one to draw (a name the app gives), or null.</summary>
        public BoxPicture? PictureShown(BoxKind kind)
        {
            var picture = PictureOf(kind);
            return picture != null && picture.Shows ? picture : null;
        }

        /// <summary>Gives a box a background picture ("" for none; a name the app does not give counts as none), its fill and opacity kept.</summary>
        public void SetPicture(BoxKind kind, string image) => Entry(kind).image = ImageBoxes.IsSafeName(image) ? image : "";

        /// <summary>A box's background picture's own opacity, 0–1.</summary>
        public void SetPictureOpacity(BoxKind kind, float value) => Entry(kind).opacity = Unit(value, BoxPicture.DefaultOpacity);

        /// <summary>How a box's background picture fills it.</summary>
        public void SetPictureFill(BoxKind kind, PictureFill fill) =>
            Entry(kind).fill = (Enum.IsDefined(typeof(PictureFill), fill) ? fill : BoxPicture.DefaultFill).ToString();

        private BoxPicture Entry(BoxKind kind)
        {
            var found = PictureOf(kind);
            if (found != null) return found;
            var made = new BoxPicture { box = kind.ToString() };
            (ownPicture ??= new List<BoxPicture>()).Add(made);
            return made;
        }

        /// <summary>The pictures the boxes' backgrounds show (the names of the app's copies), for keeping them while in use.</summary>
        public IEnumerable<string> Images =>
            ownPicture == null ? Enumerable.Empty<string>() : ownPicture.Where(p => p != null && p.Shows).Select(p => p.image).ToList();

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
            copy.ownPicture = ownPicture?.Where(p => p != null).Select(p => p.Copy()).ToList();
            copy.ownLook = ownLook?.Where(l => l != null).Select(l => l.Copy()).ToList();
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
            ownPicture = Pictures(ownPicture);
            borderWidth = float.IsNaN(borderWidth) ? 1f : Math.Max(0.5f, Math.Min(8f, borderWidth));
            corner = float.IsNaN(corner) ? 2f : Math.Max(0f, Math.Min(12f, corner));
            colour = SpeedoColour.TryParse(colour, out var c) ? SpeedoColour.Text(c) : "#FF0E1012";
            borderColour = SpeedoColour.TryParse(borderColour, out var b) ? SpeedoColour.Text(b) : "#3CFFFFFF";
            // The look of 2026-12-15: a broken part goes back to the app's own.
            font = FontName(font) ?? "";
            textColour = Colour(textColour) ?? "";
            textShadow = TextShadow.ToString();
            shadowColour = Colour(shadowColour) ?? DefaultShadowColour;
            shadowDistance = ShadowDistance;
            gradient = Gradient.ToString();
            colour2 = Colour(colour2) ?? DefaultColour2;
            look = LookStyle.ToString();
            ownLook = Looks(ownLook);
        }

        /// <summary>A family's name as kept: trimmed, not too long; null for none ("" or only spaces).</summary>
        internal static string? FontName(string? name)
        {
            var t = name?.Trim();
            if (string.IsNullOrEmpty(t)) return null;
            return t!.Length > MaxFontName ? t.Substring(0, MaxFontName) : t;
        }

        /// <summary>A colour as kept ("#AARRGGBB"), or null for none or a broken one.</summary>
        internal static string? Colour(string? text) => SpeedoColour.TryParse(text, out var argb) ? SpeedoColour.Text(argb) : null;

        /// <summary>A shadow's distance within its range, or null for a broken one.</summary>
        internal static float? Distance(float? value) =>
            value is float v && !float.IsNaN(v) && !float.IsInfinity(v) ? Math.Max(MinShadowDistance, Math.Min(MaxShadowDistance, v)) : (float?)null;

        /// <summary>One look per box, of a box that exists, each part in its range; an entry that says nothing goes.</summary>
        private static List<BoxLook>? Looks(List<BoxLook>? list)
        {
            if (list == null) return null;
            var clean = list
                .Where(l => l != null && l.box != null && Enum.TryParse(l.box, out BoxKind k) && Enum.IsDefined(typeof(BoxKind), k) && k.ToString() == l.box)
                .GroupBy(l => l.box).Select(g => g.Last().Copy())
                .ToList();
            foreach (var look in clean) look.Clean();
            clean = clean.Where(l => !l.Empty).OrderBy(l => l.box, StringComparer.Ordinal).ToList();
            return clean.Count == 0 ? null : clean;
        }

        private static List<OwnOpacity>? PerBox(List<OwnOpacity>? list, Func<float, float> clamp)
        {
            if (list == null) return null;
            var clean = list
                .Where(o => o != null && Enum.TryParse(o.box, out BoxKind k) && Enum.IsDefined(typeof(BoxKind), k) && k.ToString() == o.box)
                .GroupBy(o => o.box).Select(g => new OwnOpacity { box = g.Key, opacity = clamp(g.Last().opacity) })
                // In one order whatever the order of the changes (a box's entry is taken out and added again at the end):
                // a snapshot that looks the same reads the same (PresetLooks.Key; the review of 2026-12-14).
                .OrderBy(o => o.box, StringComparer.Ordinal).ToList();
            return clean.Count == 0 ? null : clean;
        }

        /// <summary>
        /// One background picture per box, of a box that exists: a name the app gives or "", the opacity 0–1 and a fill
        /// it knows. An entry with no picture and the default fill and opacity says nothing and goes.
        /// </summary>
        private static List<BoxPicture>? Pictures(List<BoxPicture>? list)
        {
            if (list == null) return null;
            var clean = list
                .Where(p => p != null && p.box != null && Enum.TryParse(p.box, out BoxKind k) && Enum.IsDefined(typeof(BoxKind), k) && k.ToString() == p.box)
                .GroupBy(p => p.box).Select(g => g.Last())
                .Select(p => new BoxPicture
                {
                    box = p.box,
                    image = ImageBoxes.IsSafeName(p.image) ? p.image : "",
                    opacity = Unit(p.opacity, BoxPicture.DefaultOpacity),
                    fill = p.Fill.ToString(),
                })
                .Where(p => p.image.Length > 0 || p.opacity != BoxPicture.DefaultOpacity || p.fill != BoxPicture.DefaultFill.ToString())
                .OrderBy(p => p.box, StringComparer.Ordinal)
                .ToList();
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

    /// <summary>
    /// One box's own look (<see cref="BoxStyle.ownLook"/>, 2026-12-15): each part it has in place of the shared one, null
    /// to follow it. The pages set them in groups (the shadow with its colour and distance, the background with its colours),
    /// but each part is followed on its own.
    /// </summary>
    [DataContract]
    public sealed class BoxLook
    {
        /// <summary>The box's kind, as in the presets ("Tunes", "Times"…).</summary>
        [DataMember(Order = 1)] public string box = "";
        /// <summary>The typeface: "" for the app's own, else a family's name (<see cref="BoxStyle.font"/>).</summary>
        [DataMember(Order = 2, EmitDefaultValue = false)] public string? font;
        /// <summary>The plain text's colour: "" for the app's own, else "#AARRGGBB" (<see cref="BoxStyle.textColour"/>).</summary>
        [DataMember(Order = 3, EmitDefaultValue = false)] public string? textColour;
        /// <summary>A <see cref="ShadowLook"/> name.</summary>
        [DataMember(Order = 4, EmitDefaultValue = false)] public string? textShadow;
        [DataMember(Order = 5, EmitDefaultValue = false)] public string? shadowColour;
        [DataMember(Order = 6, EmitDefaultValue = false)] public float? shadowDistance;
        /// <summary>A <see cref="BoxGradient"/> name.</summary>
        [DataMember(Order = 7, EmitDefaultValue = false)] public string? gradient;
        /// <summary>The box's colour (a gradient's first).</summary>
        [DataMember(Order = 8, EmitDefaultValue = false)] public string? colour;
        /// <summary>A gradient's second colour.</summary>
        [DataMember(Order = 9, EmitDefaultValue = false)] public string? colour2;
        /// <summary>A <see cref="BoxLookStyle"/> name (2026-12-19): this box as a card, or classic, whatever the shared look.</summary>
        [DataMember(Order = 10, EmitDefaultValue = false)] public string? look;
        /// <summary>
        /// The size of the box's text, as a share of the app's own (the owner, 2026-12-20: "Um botão em cada caixa com aumentar
        /// e diminuir fonte"): <see cref="BoxStyle.MinTextSize"/>–<see cref="BoxStyle.MaxTextSize"/> in steps of
        /// <see cref="BoxStyle.TextSizeStep"/>; null for the app's own (100%). Only a box's own: there is no shared one.
        /// </summary>
        [DataMember(Order = 11, EmitDefaultValue = false)] public float? textSize;
        /// <summary>
        /// The size of the box's title (its label in a card) on top of <see cref="textSize"/> (the owner, 2026-12-21: "o título
        /// está gigante enquanto o texto de dentro da caixa ficou bom"): <see cref="BoxStyle.MinTitleSize"/>–<see
        /// cref="BoxStyle.MaxTitleSize"/>; null for the app's own (100%).
        /// </summary>
        [DataMember(Order = 12, EmitDefaultValue = false)] public float? titleSize;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            box = "";
            font = textColour = textShadow = shadowColour = gradient = colour = colour2 = look = null;
            shadowDistance = textSize = titleSize = null;
        }

        /// <summary>Follows the shared look in every part.</summary>
        public bool Empty => font == null && textColour == null && textShadow == null && shadowColour == null && shadowDistance == null
                             && gradient == null && colour == null && colour2 == null && look == null && textSize == null && titleSize == null;

        public BoxLook Copy() => (BoxLook)MemberwiseClone();

        /// <summary>Every part it has in its range; a broken one follows the shared look again.</summary>
        public void Clean()
        {
            if (font != null) font = BoxStyle.FontName(font) ?? "";
            if (textColour != null) textColour = textColour.Trim().Length == 0 ? "" : BoxStyle.Colour(textColour);
            if (textShadow != null)
                textShadow = Enum.TryParse(textShadow, out ShadowLook s) && Enum.IsDefined(typeof(ShadowLook), s) && s.ToString() == textShadow ? textShadow : null;
            shadowColour = BoxStyle.Colour(shadowColour);
            shadowDistance = BoxStyle.Distance(shadowDistance);
            if (gradient != null)
                gradient = Enum.TryParse(gradient, out BoxGradient g) && Enum.IsDefined(typeof(BoxGradient), g) && g.ToString() == gradient ? gradient : null;
            colour = BoxStyle.Colour(colour);
            colour2 = BoxStyle.Colour(colour2);
            if (look != null)
                look = Enum.TryParse(look, out BoxLookStyle l) && Enum.IsDefined(typeof(BoxLookStyle), l) && l.ToString() == look ? look : null;
            textSize = BoxStyle.TextSize(textSize);
            titleSize = BoxStyle.TitleSize(titleSize);
        }
    }
}
