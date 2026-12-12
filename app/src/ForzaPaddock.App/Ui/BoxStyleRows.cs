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
    /// border and its thickness, for every overlay), added to a card or an editor section.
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
        public BoxStyleRows(Func<BoxStyle> style, Action changed, Func<Control, Control> add, bool backgroundOpacity = true)
        {
            _style = style;
            _changed = changed;
            _add = add;
            Choice("boxstyle.fill", Enum.GetNames(typeof(BoxFill)).Select(n => (n, T.Get("boxstyle.fill." + n))), s => s.fill, (s, v) => s.fill = v);
            Slider("boxstyle.boxOpacity", BoxStyle.MinBoxOpacity * 100f, 100, 1, s => s.boxOpacity * 100f, (s, v) => s.boxOpacity = v / 100f,
                   v => v.ToString("0", T.Culture) + "%", null);
            if (backgroundOpacity)
                Slider("boxstyle.opacity", 0, 100, 1, s => s.opacity * 100f, (s, v) => s.opacity = v / 100f, v => v.ToString("0", T.Culture) + "%", s => s.Fill != BoxFill.None);
            Colour("boxstyle.colour", s => s.colour, (s, v) => s.colour = v, s => s.Fill == BoxFill.Box);
            Check("boxstyle.border", s => s.border, (s, v) => s.border = v, s => s.Fill == BoxFill.Box);
            Slider("boxstyle.borderWidth", 0.5f, 6f, 0.5f, s => s.borderWidth, (s, v) => s.borderWidth = v, v => v.ToString("0.#", T.Culture) + " px",
                   s => s.Fill == BoxFill.Box && s.border);
            Colour("boxstyle.borderColour", s => s.borderColour, (s, v) => s.borderColour = v, s => s.Fill == BoxFill.Box && s.border);
            Check("boxstyle.stripe", s => s.stripe, (s, v) => s.stripe = v, s => s.Fill == BoxFill.Box);
            Slider("boxstyle.corner", 0, 12, 1, s => s.corner, (s, v) => s.corner = v, v => v.ToString("0", T.Culture) + " px", s => s.Fill == BoxFill.Box);
        }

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

        private void Choice(string key, IEnumerable<(string, string)> options, Func<BoxStyle, string> get, Action<BoxStyle, string> set)
        {
            var row = (ChoiceRow)_add(new ChoiceRow(T.Get(key), options) { Help = T.Help(key) });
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
