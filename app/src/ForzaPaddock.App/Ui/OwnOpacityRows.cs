using System;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One overlay's own opacity, on its tab (the owner's request of 2026-12-08: the tunes box more solid,
    /// the minimap lighter). A check says whether the box follows the opacity all boxes share (in Layout);
    /// when it does not, the slider sets its own, 50–100%. The speedometer never followed the shared one, so
    /// it has the slider alone (100% = as before). Below, the background's own opacity (the owner, the same
    /// day: "a opacidade do background do overlay, configurar individualmente na sua página"), which is no
    /// longer in Layout; the speedometer's is in its design. Every speedometer (2026-12-13) is like the first, and
    /// the Speedometer tab moves these rows to the one picked (<see cref="Kind"/>). Since the sweep of 2026-12-21 the whole
    /// box's opacity follows the shared one the way the look rows do, with a "Seguir o padrão" choice instead of a check
    /// (A14), and the background's opacity is greyed while the box draws no background (A3, <see cref="Background"/>).
    /// </summary>
    internal sealed class OwnOpacityRows
    {
        private readonly MainForm _app;
        private BoxKind _kind;
        private readonly Action _changed;
        private const string Follow = "Follow";
        private const string Own = "Own";
        private readonly ChoiceRow? _own;
        private readonly SliderRow _value;
        private readonly SliderRow? _background;
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        /// <param name="changed">Called after each change (to draw the example again).</param>
        /// <param name="add">Puts a row where it belongs.</param>
        public OwnOpacityRows(MainForm app, BoxKind kind, Action changed, Func<Control, Control> add)
        {
            _app = app;
            _kind = kind;
            _changed = changed;
            // A speedometer has the slider alone; the rows serve one kind or the other for good.
            var alone = Core.Speedo.SpeedoSlots.Is(kind);
            if (!alone)
            {
                _own = new ChoiceRow(T.Get("boxstyle.own"), new[] { (Follow, T.Get("style.follow")), (Own, T.Get("boxstyle.own.Own")) })
                    { Help = T.Get("boxstyle.own.help") };
                add(_own);
                _own.ValueChanged += (s, e) =>
                {
                    if (_loading) return;
                    Style.SetOwnOpacity(_kind, _own.Value == Own ? Style.BoxOpacityOf(_kind) : (float?)null);
                    Load();
                    Changed();
                };
            }
            var key = alone ? "speedo.opacity" : "boxstyle.own.value";
            _value = new SliderRow(T.Get(key), BoxStyle.MinBoxOpacity * 100f, 100, 1, v => v.ToString("0", T.Culture) + "%") { Help = T.Help(key) };
            add(_value);
            _value.ValueChanged += (s, e) =>
            {
                if (_loading || (_own != null && _own.Value != Own)) return;
                var value = _value.Value / 100f;
                // The speedometer at 100% is as it always was: nothing of its own to keep.
                Style.SetOwnOpacity(_kind, alone && value >= 0.999f ? (float?)null : value);
                Changed();
            };
            if (!alone)
            {
                _background = new SliderRow(T.Get("boxstyle.own.background"), 0, 100, 1, v => v.ToString("0", T.Culture) + "%")
                    { Help = T.Help("boxstyle.own.background") };
                add(_background);
                _background.ValueChanged += (s, e) =>
                {
                    if (_loading) return;
                    Style.SetBackground(_kind, _background.Value / 100f);
                    Changed();
                };
            }
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
        }

        private BoxStyle Style => _app.Settings.Boxes ??= BoxStyle.Standard();

        /// <summary>
        /// Whether the box draws its background now (null = always): a picture box or a drawn controller with "Fundo atrás…"
        /// off draws none, so its opacity row is greyed (A3 of the 2026-12-21 sweep).
        /// </summary>
        public Func<bool>? Background { get; set; }

        /// <summary>
        /// The overlay the rows set. Only from one speedometer to another (the Speedometer tab's pick): the rows of
        /// the other boxes have the check and the background, which a speedometer has not.
        /// </summary>
        public BoxKind Kind
        {
            get => _kind;
            set
            {
                if (Core.Speedo.SpeedoSlots.Is(value) != Core.Speedo.SpeedoSlots.Is(_kind)) throw new ArgumentException("Only from one speedometer to another.", nameof(value));
                _kind = value;
                Load();
            }
        }

        /// <summary>Shows the saved values (when the tab opens, and after the check changes).</summary>
        public void Load()
        {
            _loading = true;
            var own = Style.OwnOpacityOf(_kind) != null;
            _own?.SetQuietly(own ? Own : Follow);
            _value.SetQuietly(Style.BoxOpacityOf(_kind) * 100f);
            _value.Enabled = _own == null || own;
            if (_background != null)
            {
                _background.SetQuietly(Style.BackgroundOf(_kind) * 100f);
                // With no background (Layout's "Fundo: Sem caixa", or none drawn by this box now) there is nothing to make lighter.
                _background.Enabled = Style.Fill != BoxFill.None && (Background?.Invoke() ?? true);
            }
            _loading = false;
        }

        private void Changed()
        {
            _changed();
            _saveTimer.Stop();
            _saveTimer.Start();
        }
    }
}
