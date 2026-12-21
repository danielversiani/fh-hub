using System;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One overlay's own look, on its tab (the owner's answer of 2026-12-15, "Todas as caixas": one look for all, in Layout,
    /// and each box may have its own, as its opacity and background picture): the typeface, the text's colour, the shadow
    /// (with its colour and distance) and the background (one colour or a gradient, with its colours). Each starts at "Seguir
    /// o padrão" and follows the shared look until the player picks something else (<see cref="BoxStyle.ownLook"/>). The
    /// picture boxes have only the background's rows (they have no text). Since 2026-12-19 the style too (this box as a card
    /// or classic, whatever the shared one); the background's rows are greyed while the box is a card. Since the sweep of
    /// 2026-12-21: the background before the text, as in Layout (A6), and the style and fill rows greyed while the box draws
    /// no background (<see cref="Background"/>; A2, A3).
    /// </summary>
    internal sealed class OwnLookRows
    {
        private const string Follow = "Follow";
        private readonly MainForm _app;
        private readonly BoxKind _kind;
        private readonly Action _changed;
        private readonly FontRow? _font;
        private readonly StepperRow? _textSize;
        private readonly StepperRow? _titleSize;
        private readonly ChoiceRow? _textColour;
        private readonly ColourRow? _textPick;
        private readonly ChoiceRow? _shadow;
        private readonly ColourRow? _shadowColour;
        private readonly SliderRow? _distance;
        private readonly ChoiceRow _look;
        private readonly ChoiceRow _background;
        private readonly ColourRow _colour;
        private readonly ColourRow _colour2;
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        /// <param name="text">The box writes something: the typeface, colour and shadow rows too.</param>
        /// <param name="changed">Called after each change (to draw the example again).</param>
        /// <param name="add">Puts a row where it belongs.</param>
        public OwnLookRows(MainForm app, BoxKind kind, bool text, Action changed, Func<Control, Control> add)
        {
            _app = app;
            _kind = kind;
            _changed = changed;
            add(Parts.Heading(T.Get("style.own.title")));
            add(new TextBlock(T.Get(text ? "style.own.follow" : "style.own.follow.picture"), Theme.Body(9f), Theme.Muted));
            // The visual language (2026-12-19): this box as a card or classic, or the shared style.
            _look = (ChoiceRow)add(new ChoiceRow(T.Get("style.own.look"),
                new[] { (Follow, T.Get("style.follow")) }.Concat(Enum.GetNames(typeof(BoxLookStyle)).Select(n => (n, T.Get("style.look." + n)))))
                { Help = T.Help("style.own.look") });
            _look.ValueChanged += (s, e) => Change(l => l.look = _look.Value == Follow ? null : _look.Value);

            // The background before the text, as in Layout (A6 of the 2026-12-21 sweep). Called "Preenchimento" there and
            // "Preenchimento desta caixa" here: "Fundo" is Layout's Caixa / Sombra suave / Sem caixa.
            _background = (ChoiceRow)add(new ChoiceRow(T.Get("style.own.background"),
                new[] { (Follow, T.Get("style.follow")) }.Concat(Enum.GetNames(typeof(BoxGradient)).Select(n => (n, T.Get("style.gradient." + n)))))
                { Help = T.Help("style.own.background") });
            // The background is one choice with its colours: taking it takes them too (the shared ones to start).
            _background.ValueChanged += (s, e) => Change(l =>
            {
                var own = _background.Value != Follow;
                l.gradient = own ? _background.Value : null;
                l.colour = own ? Shown.colour : null;
                l.colour2 = own ? Shown.colour2 : null;
            });
            _colour = (ColourRow)add(new ColourRow(T.Get("boxstyle.colour")) { Help = T.Help("boxstyle.colour") });
            _colour.ColourChanged += (s, e) => Change(l => l.colour = Text(_colour));
            _colour2 = (ColourRow)add(new ColourRow(T.Get("style.colour2")) { Help = T.Help("style.colour2") });
            _colour2.ColourChanged += (s, e) => Change(l => l.colour2 = Text(_colour2));

            if (text)
            {
                // The size of its letters (the owner, 2026-12-20: "controlar o tamanho das letras"), also set with the box's own
                // A− and A+ while the boxes are placed (OverlayWindow): first of the text's rows, as the one the owner asked for.
                if (Overlay.OverlayManager.HasTextSize(kind))
                {
                    var size = (StepperRow)add(TextSizeRow());
                    size.ValueChanged += (s, e) => Change(l => l.textSize = size.Value);
                    _textSize = size;
                }
                // Its title's size on top of it (the owner, 2026-12-21: "o título está gigante enquanto o texto de dentro da caixa
                // ficou bom"), also set with the box's own T− and T+ while the boxes are placed.
                if (Overlay.OverlayManager.HasTitleSize(kind))
                {
                    var title = (StepperRow)add(new StepperRow(T.Get("style.titleSize"), BoxStyle.MinTitleSize, BoxStyle.MaxTitleSize, BoxStyle.TextSizeStep, 1f,
                                                               v => ((int)Math.Round(v * 100f)).ToString(T.Culture) + "%", T.Get("style.textSize.reset")) { Help = T.Help("style.titleSize") });
                    title.ValueChanged += (s, e) => Change(l => l.titleSize = title.Value);
                    _titleSize = title;
                }
                _font = (FontRow)add(new FontRow(T.Get("style.font"), follow: true) { Help = T.Help("style.own.font") });
                _font.ValueChanged += (s, e) => Change(l => l.font = _font.Value);

                _textColour = (ChoiceRow)add(new ChoiceRow(T.Get("style.textColour"), new[]
                {
                    (Follow, T.Get("style.follow")), ("App", T.Get("style.textColour.App")), ("Own", T.Get("style.textColour.Own")),
                }) { Help = T.Help("style.own.textColour") });
                _textColour.ValueChanged += (s, e) => Change(l => l.textColour = _textColour.Value == Follow ? null
                    : _textColour.Value == "App" ? "" : Shown.textColour.Length > 0 ? Shown.textColour : BoxStyleRows.WhiteText);
                _textPick = (ColourRow)add(new ColourRow(T.Get("style.textColour.pick")) { Help = T.Help("style.textColour.pick") });
                _textPick.ColourChanged += (s, e) => Change(l => l.textColour = Text(_textPick));

                _shadow = (ChoiceRow)add(new ChoiceRow(T.Get("style.shadow"),
                    new[] { (Follow, T.Get("style.follow")) }.Concat(Enum.GetNames(typeof(ShadowLook)).Select(n => (n, T.Get("style.shadow." + n)))))
                    { Help = T.Help("style.own.shadow") });
                // The shadow is one choice with its colour and distance: taking it takes them too (the shared ones to start).
                _shadow.ValueChanged += (s, e) => Change(l =>
                {
                    var own = _shadow.Value != Follow;
                    l.textShadow = own ? _shadow.Value : null;
                    l.shadowColour = own ? Shown.shadowColour : null;
                    l.shadowDistance = own ? Shown.ShadowDistance : (float?)null;
                });
                _shadowColour = (ColourRow)add(new ColourRow(T.Get("style.shadowColour")) { Help = T.Help("style.shadowColour") });
                _shadowColour.ColourChanged += (s, e) => Change(l => l.shadowColour = Text(_shadowColour));
                _distance = (SliderRow)add(new SliderRow(T.Get("style.shadowDistance"), BoxStyle.MinShadowDistance, BoxStyle.MaxShadowDistance, 0.5f,
                    v => v.ToString("0.#", T.Culture) + " px") { Help = T.Help("style.shadowDistance") });
                _distance.ValueChanged += (s, e) => Change(l => l.shadowDistance = _distance.Value);
            }

            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
        }

        private BoxStyle Style => _app.Settings.Boxes ??= BoxStyle.Standard();

        /// <summary>
        /// Whether the box draws its background now (null = always): not the HUD boxes in the game's Legacy look, a picture
        /// box or a drawn controller with "Fundo atrás…" off (A2 and A3 of the 2026-12-21 sweep). Without it, the style and
        /// fill rows are greyed: they changed nothing on screen.
        /// </summary>
        public Func<bool>? Background { get; set; }

        /// <summary>
        /// Every part of a box's own look and opacities back to the shared ones (A10 of the 2026-12-21 sweep, "Voltar ao
        /// padrão" on its page): its style, fill, colours, text size, font, text colour and shadow, its whole-box opacity and
        /// its background opacity. Its background picture stays: the player's own file, taken out with its own button.
        /// </summary>
        internal static void ForgetOwn(BoxStyle style, BoxKind kind)
        {
            style.SetLook(kind, l =>
            {
                l.look = l.font = l.textColour = l.textShadow = l.shadowColour = l.gradient = l.colour = l.colour2 = null;
                l.shadowDistance = l.textSize = l.titleSize = null;
            });
            style.SetOwnOpacity(kind, null);
            var name = kind.ToString();
            style.ownBackground?.RemoveAll(o => o.box == name);
            if (style.ownBackground?.Count == 0) style.ownBackground = null;
        }

        /// <summary>
        /// The text size's row (2026-12-20): −, the size in percent, +, and back to 100%, from 60% to 180% in steps of 10% (the
        /// range and step of <see cref="BoxStyle.MinTextSize"/>). For the boxes' own looks and the delta bar's tab.
        /// </summary>
        internal static StepperRow TextSizeRow() =>
            new StepperRow(T.Get("style.textSize"), BoxStyle.MinTextSize, BoxStyle.MaxTextSize, BoxStyle.TextSizeStep, 1f,
                           v => ((int)Math.Round(v * 100f)).ToString(T.Culture) + "%", T.Get("style.textSize.reset")) { Help = T.Help("style.textSize") };

        /// <summary>The look the box is drawn with now: its own parts, the shared ones for the rest.</summary>
        private BoxStyle Shown => Style.ForBox(_kind);

        private static string Text(ColourRow row) => SpeedoColour.Text(unchecked((uint)row.Colour.ToArgb()));

        /// <summary>Shows the saved values (when the tab opens, and after each change).</summary>
        public void Load()
        {
            _loading = true;
            var own = Style.LookOf(_kind);
            var shown = Shown;
            if (_font != null) _font.SetQuietly(own?.font);
            _textSize?.SetQuietly(Style.TextSizeOf(_kind));
            _titleSize?.SetQuietly(Style.TitleSizeOf(_kind));
            var drawn = Background?.Invoke() ?? true;
            if (_textColour != null && _textPick != null)
            {
                _textColour.SetQuietly(own?.textColour == null ? Follow : own.textColour.Length == 0 ? "App" : "Own");
                _textPick.SetQuietly(SpeedoPainter.ColourOf(shown.textColour.Length > 0 ? shown.textColour : BoxStyleRows.WhiteText));
                _textPick.Enabled = own?.textColour?.Length > 0;
            }
            if (_shadow != null && _shadowColour != null && _distance != null)
            {
                _shadow.SetQuietly(own?.textShadow ?? Follow);
                _shadowColour.SetQuietly(SpeedoPainter.ColourOf(shown.shadowColour));
                _distance.SetQuietly(shown.ShadowDistance);
                var mine = own?.textShadow != null && BoxStyleRows.OwnShadow(shown.TextShadow);
                _shadowColour.Enabled = mine;
                _distance.Enabled = mine;
            }
            _look.SetQuietly(own?.look ?? Follow);
            _background.SetQuietly(own?.gradient ?? Follow);
            _colour.SetQuietly(SpeedoPainter.ColourOf(shown.colour));
            _colour2.SetQuietly(SpeedoPainter.ColourOf(shown.colour2));
            // A box's background shows only with "Fundo: Caixa" (in Layout), and a card (2026-12-19) draws its own. A box that
            // draws no background now has nothing for the style or the fill to change (A2, A3).
            _look.Enabled = drawn;
            var box = drawn && BoxStyleRows.ClassicBox(shown);
            _background.Enabled = box;
            _colour.Enabled = box && own?.gradient != null;
            _colour2.Enabled = box && own?.gradient != null && shown.Gradient != BoxGradient.Solid;
            _loading = false;
        }

        private void Change(Action<BoxLook> change)
        {
            if (_loading) return;
            Style.SetLook(_kind, change);
            Load();
            _changed();
            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }
}
