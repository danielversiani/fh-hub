using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The options of a box's background (the owner's request: with or without a box, its opacity, a
    /// border and its thickness, for every overlay), added to a card or an editor section; since 2026-12-15 one colour or a
    /// gradient, and for the standard boxes the look of their text (typeface, colour, shadow), the default every box follows
    /// until it has its own (<see cref="OwnLookRows"/>); since 2026-12-19 the visual language first (classic or cards: the
    /// owner, "dá pra ter esses que vc criou como uma opção a mais, mas manter os outros estilos por enquanto"), the colour,
    /// border, bar and corner rows greyed for the cards, which draw their own frame.
    /// </summary>
    internal sealed class BoxStyleRows
    {
        private readonly Func<BoxStyle> _style;
        private readonly Action _changed;
        private readonly Func<Control, Control> _add;
        private readonly List<Action<BoxStyle>> _loaders = new List<Action<BoxStyle>>();
        private readonly List<(Control row, Func<BoxStyle, bool> applies)> _conditional = new List<(Control, Func<BoxStyle, bool>)>();
        private bool _loading;

        /// <param name="style">The style shown (read each time: it can be replaced).</param>
        /// <param name="changed">Called after each change.</param>
        /// <param name="add">Puts a row where it belongs.</param>
        /// <param name="backgroundOpacity">
        /// Show the background's opacity. The standard boxes have it on each overlay's own page since
        /// 2026-12-08 (<see cref="OwnOpacityRows"/>); the delta bar keeps it here, with the rest of its box.
        /// </param>
        /// <param name="text">
        /// Show the text's look (2026-12-15): the standard boxes' default. The delta bar's text is in its own design (the
        /// agent's suggestion), so it has the background's rows only.
        /// </param>
        /// <param name="look">
        /// Show the visual language. Overlays › Layout has it over the rows, as one click (<see cref="BoxLookSwitch"/>).
        /// </param>
        public BoxStyleRows(Func<BoxStyle> style, Action changed, Func<Control, Control> add, bool backgroundOpacity = true, bool text = false, bool look = true)
        {
            _style = style;
            _changed = changed;
            _add = add;
            // The visual language first (2026-12-19): what the rows below mean depends on it.
            if (look) Choice("style.look", Enum.GetNames(typeof(BoxLookStyle)).Select(n => (n, T.Get("style.look." + n))), s => s.look, (s, v) => s.look = v);
            Choice("boxstyle.fill", Enum.GetNames(typeof(BoxFill)).Select(n => (n, T.Get("boxstyle.fill." + n))), s => s.fill, (s, v) => s.fill = v);
            Slider("boxstyle.boxOpacity", BoxStyle.MinBoxOpacity * 100f, 100, 1, s => s.boxOpacity * 100f, (s, v) => s.boxOpacity = v / 100f,
                   v => v.ToString("0", T.Culture) + "%", null);
            if (backgroundOpacity)
                Slider("boxstyle.opacity", 0, 100, 1, s => s.opacity * 100f, (s, v) => s.opacity = v / 100f, v => v.ToString("0", T.Culture) + "%", s => s.Fill != BoxFill.None);
            // The box's own colours, border, bar and corners: of the classic box only (a card draws its own frame, 2026-12-19).
            Colour("boxstyle.colour", s => s.colour, (s, v) => s.colour = v, s => ClassicBox(s));
            // One colour or a gradient (2026-12-15), to the second colour.
            Choice("style.gradient", Enum.GetNames(typeof(BoxGradient)).Select(n => (n, T.Get("style.gradient." + n))), s => s.gradient, (s, v) => s.gradient = v,
                   s => ClassicBox(s));
            Colour("style.colour2", s => s.colour2, (s, v) => s.colour2 = v, s => ClassicBox(s) && s.Gradient != BoxGradient.Solid);
            Check("boxstyle.border", s => s.border, (s, v) => s.border = v, s => ClassicBox(s));
            Slider("boxstyle.borderWidth", 0.5f, 6f, 0.5f, s => s.borderWidth, (s, v) => s.borderWidth = v, v => v.ToString("0.#", T.Culture) + " px",
                   s => ClassicBox(s) && s.border);
            Colour("boxstyle.borderColour", s => s.borderColour, (s, v) => s.borderColour = v, s => ClassicBox(s) && s.border);
            Check("boxstyle.stripe", s => s.stripe, (s, v) => s.stripe = v, s => ClassicBox(s));
            Slider("boxstyle.corner", 0, 12, 1, s => s.corner, (s, v) => s.corner = v, v => v.ToString("0", T.Culture) + " px", s => ClassicBox(s));
            if (!text) return;
            // The text's look (2026-12-15): the default of every box.
            _add(Parts.Heading(T.Get("style.text.title")));
            _add(new TextBlock(T.Get("style.text.description"), Theme.Body(9f), Theme.Muted));
            Font("style.font", s => s.font, (s, v) => s.font = v ?? "");
            Choice("style.textColour", new[] { ("App", T.Get("style.textColour.App")), ("Own", T.Get("style.textColour.Own")) },
                   s => s.textColour.Length == 0 ? "App" : "Own", (s, v) => s.textColour = v == "App" ? "" : s.textColour.Length > 0 ? s.textColour : WhiteText);
            Colour("style.textColour.pick", s => s.textColour.Length > 0 ? s.textColour : WhiteText, (s, v) => s.textColour = v, s => s.textColour.Length > 0);
            Choice("style.shadow", Enum.GetNames(typeof(ShadowLook)).Select(n => (n, T.Get("style.shadow." + n))), s => s.textShadow, (s, v) => s.textShadow = v);
            Colour("style.shadowColour", s => s.shadowColour, (s, v) => s.shadowColour = v, s => OwnShadow(s.TextShadow));
            Slider("style.shadowDistance", BoxStyle.MinShadowDistance, BoxStyle.MaxShadowDistance, 0.5f, s => s.ShadowDistance, (s, v) => s.shadowDistance = v,
                   v => v.ToString("0.#", T.Culture) + " px", s => OwnShadow(s.TextShadow));
        }

        /// <summary>The text colour a first pick starts from: white.</summary>
        internal const string WhiteText = "#FFFFFFFF";

        /// <summary>A classic box is drawn: the rows of its colours, border, bar and corners apply (a card ignores them).</summary>
        internal static bool ClassicBox(BoxStyle s) => s.Fill == BoxFill.Box && !s.IsCards;

        /// <summary>A shadow with a colour and a distance of its own: hard or soft.</summary>
        internal static bool OwnShadow(ShadowLook shadow) => shadow == ShadowLook.Hard || shadow == ShadowLook.Soft;

        /// <summary>Shows the style's values in every row.</summary>
        public void Load()
        {
            _loading = true;
            var style = _style();
            foreach (var load in _loaders) load(style);
            foreach (var (row, applies) in _conditional) row.Enabled = applies(style);
            _loading = false;
        }

        private void Edit(Action<BoxStyle> change)
        {
            if (_loading) return;
            var style = _style();
            change(style);
            style.Clean();
            foreach (var (row, applies) in _conditional) row.Enabled = applies(style);
            _changed();
        }

        private void When(Control row, Func<BoxStyle, bool>? applies)
        {
            if (applies != null) _conditional.Add((row, applies));
        }

        private void Choice(string key, IEnumerable<(string, string)> options, Func<BoxStyle, string> get, Action<BoxStyle, string> set,
                            Func<BoxStyle, bool>? applies = null)
        {
            var row = (ChoiceRow)_add(new ChoiceRow(T.Get(key), options) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(style => set(style, row.Value));
            _loaders.Add(style => row.SetQuietly(get(style)));
            When(row, applies);
        }

        private void Font(string key, Func<BoxStyle, string> get, Action<BoxStyle, string?> set)
        {
            var row = (FontRow)_add(new FontRow(T.Get(key), follow: false) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(style => set(style, row.Value));
            _loaders.Add(style => row.SetQuietly(get(style)));
        }

        private void Slider(string key, float min, float max, float step, Func<BoxStyle, float> get, Action<BoxStyle, float> set, Func<float, string> format, Func<BoxStyle, bool>? applies)
        {
            var row = (SliderRow)_add(new SliderRow(T.Get(key), min, max, step, format) { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Edit(style => set(style, row.Value));
            _loaders.Add(style => row.SetQuietly(get(style)));
            When(row, applies);
        }

        private void Check(string key, Func<BoxStyle, bool> get, Action<BoxStyle, bool> set, Func<BoxStyle, bool>? applies)
        {
            var row = (CheckRow)_add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Edit(style => set(style, row.Checked));
            _loaders.Add(style => row.SetQuietly(get(style)));
            When(row, applies);
        }

        private void Colour(string key, Func<BoxStyle, string> get, Action<BoxStyle, string> set, Func<BoxStyle, bool>? applies)
        {
            var row = (ColourRow)_add(new ColourRow(T.Get(key)) { Help = T.Help(key) });
            row.ColourChanged += (s, e) => Edit(style => set(style, SpeedoColour.Text(unchecked((uint)row.Colour.ToArgb()))));
            _loaders.Add(style => row.SetQuietly(SpeedoPainter.ColourOf(get(style))));
            When(row, applies);
        }
    }
}
