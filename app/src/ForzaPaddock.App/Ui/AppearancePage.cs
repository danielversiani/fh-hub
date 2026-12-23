using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Settings › Appearance, in numbered cards since 2026-12-19 (the owner's demo: accent, ground, palette for colour-blind
    /// players, dots, then the rest). From the start (the owner, 2026-12-03: "dar a opção do usuário mudar a cor de highlight do
    /// app ... Customização granular é um conceito que deve ser transversal no projeto"): the accent, one
    /// or two tones, the text on it, a live preview, the corners, shadows, glow and glass, the background,
    /// the text size and the side menu. Everything changes at once: the colours and shapes on the controls
    /// and the background as they are, the text size by the window built again a moment after the last
    /// change (MainForm.RebuildUi; until 2026-12-18 they waited for the app to open again).
    /// </summary>
    internal sealed class AppearancePage : Page
    {
        private readonly MainForm _app;
        private readonly Swatches _swatches = new Swatches(AppLook.Presets.Select(p =>
        {
            var first = Theme.FromHex(p.Accent, Theme.Lime);
            return (p.Key, T.Get("look.accent." + p.Key), first, Theme.FromHex(p.Accent2, first));
        }));
        /// <summary>The accent's name, beside what is in use (the swatches themselves show it on hover).</summary>
        private readonly TextBlock _inUse = new TextBlock("", Theme.BodySemibold(9.75f), Theme.Accent) { SingleLine = true };
        private readonly GroundPicker _ground = new GroundPicker();
        private readonly Segmented _dots = new Segmented(new[] { ("dots", T.Get("look.dots.on")), ("plain", T.Get("look.dots.off")) }) { AccessibleName = T.Get("look.dots") };
        private readonly ColourRow _first = new ColourRow(T.Get("look.first")) { Help = T.Get("look.first.help"), LabelShare = 0.4f };
        private readonly CheckRow _twoTone = new CheckRow(T.Get("look.twoTone")) { Help = T.Get("look.twoTone.help") };
        private readonly ColourRow _second = new ColourRow(T.Get("look.second")) { Help = T.Get("look.second.help"), LabelShare = 0.4f };
        private readonly ChoiceRow _text = new ChoiceRow(T.Get("look.text"), new[] { ("auto", T.Get("look.text.auto")), ("dark", T.Get("look.text.dark")), ("light", T.Get("look.text.light")) })
        {
            Help = T.Get("look.text.help"),
            LabelShare = 0.4f,
        };
        private readonly LookPreview _preview = new LookPreview();
        // The four meaning colours of the boxes (BoxOptions, 2026-12-18, item A7): the palette writes them, and
        // here each is edited on its own, like any other colour of the app.
        private readonly ColourRow _good = new ColourRow(T.Get("look.cb.good")) { Help = T.Get("look.cb.good.help"), LabelShare = 0.4f };
        private readonly ColourRow _bad = new ColourRow(T.Get("look.cb.bad")) { Help = T.Get("look.cb.bad.help"), LabelShare = 0.4f };
        private readonly ColourRow _warn = new ColourRow(T.Get("look.cb.warn")) { Help = T.Get("look.cb.warn.help"), LabelShare = 0.4f };
        private readonly ColourRow _cold = new ColourRow(T.Get("look.cb.cold")) { Help = T.Get("look.cb.cold.help"), LabelShare = 0.4f };
        private readonly Toggle _soft = new Toggle(T.Get("look.soft"), T.Get("look.corners.help"));
        private readonly Toggle _shadows = new Toggle(T.Get("look.shade"), T.Get("look.shade.help"));
        // The player's own ground, glass and cards, and the light under what is chosen (the owner, 2026-12-22).
        private readonly ColourRow _groundColour = new ColourRow(T.Get("look.ground.own")) { Help = T.Get("look.ground.own.help"), LabelShare = 0.4f };
        private readonly Segmented _tone = new Segmented(new[] { ("dark", T.Get("look.tone.dark")), ("light", T.Get("look.tone.light")) }) { AccessibleName = T.Get("look.tone") };
        private readonly ColourRow _cardColour = new ColourRow(T.Get("look.cards.colour")) { Help = T.Get("look.cards.colour.help"), LabelShare = 0.4f };
        private readonly PillButton _cardFollow = new PillButton(T.Get("look.cards.follow"), PillKind.Ghost);
        private readonly SliderRow _cardGlass = new SliderRow(T.Get("look.cards.glass"), 0f, 100f, 5f, v => v <= 0f ? T.Get("look.cards.solid") : v.ToString("0", T.Culture) + "%") { Help = T.Get("look.cards.glass.help"), LabelShare = 0.4f };
        private readonly SliderRow _glow = new SliderRow(T.Get("look.glow"), 0f, AppLook.MaxGlowStrength, 5f, v => v.ToString("0", T.Culture) + "%") { Help = T.Get("look.glow.help"), LabelShare = 0.4f };
        private readonly Toggle _glass = new Toggle(T.Get("look.glass"), T.Get("look.glass.help"));
        private readonly SliderRow _size = new SliderRow(T.Get("look.size"), AppLook.MinTextSize, AppLook.MaxTextSize, 5f, v => v.ToString("0", T.Culture) + "%") { Help = T.Get("look.size.help") };
        private readonly Toggle _names = new Toggle(T.Get("look.names"), T.Get("look.names.help"));
        // A slider or the colour picker sends many changes: the file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;

        public AppearancePage(MainForm app) : base(T.Get("tab.appearance"))
        {
            _app = app;

            // Two side by side in a wide window, as before.
            var grid = Content.Add(new CardGrid { MinWidth = Theme.S(430), MaxColumns = 2, Stretch = true });
            var colour = grid.Add(new Card(T.Get("look.accent.title"), "", T.Get("look.accent.description")));
            colour.Add(_swatches);
            var use = colour.Add(new Row { Gap = Theme.S(10) });
            use.Add(Parts.Label(T.Get("look.inUse")));
            use.Add(_inUse, fill: true);
            colour.Add(_first);
            colour.Add(_twoTone);
            colour.Add(_second);
            colour.Add(_text);

            var ground = grid.Add(new Card(T.Get("look.ground"), "", T.Get("look.ground.help")));
            // A row with an "i": the settings search finds "preto" and "OLED" by it, as it did when this was a switch.
            ground.Add(_ground);
            ground.Add(_groundColour);
            var tone = ground.Add(new Row { Gap = Theme.S(10), Wrap = true });
            tone.Add(new TextBlock(T.Get("look.tone"), Theme.BodySemibold()) { SingleLine = true });
            tone.Group();
            tone.Add(_tone);
            tone.Add(new HelpIcon(T.Get("look.tone.help")));

            var cards = grid.Add(new Card(T.Get("look.cards")));
            cards.Add(_cardColour);
            cards.Add(new Row()).Add(_cardFollow);
            cards.Add(_cardGlass);
            cards.Add(_glow);
            cards.Add(_soft);
            cards.Add(_shadows);
            cards.Add(_glass);

            // The meanings' colours on the overlays (2026-12-18, item A7 of the UX pass): a ready palette for
            // colour-blind players, and the shipped colours back. Each asks first, like the other changes that
            // write many things at once (Dialogs.Confirm).
            var colours = grid.Add(new Card(T.Get("look.cb.card"), "", T.Get("look.cb.short")));
            colours.Add(new ColourDots(
                (T.Get("look.cb.good"), ColourBlindPalette.Good), (T.Get("look.cb.bad.short"), ColourBlindPalette.Bad),
                (T.Get("look.cb.warn"), ColourBlindPalette.Warn), (T.Get("look.cb.cold"), ColourBlindPalette.Cold)));
            var palettes = colours.Add(new Row());
            palettes.Add(new PillButton(T.Get("look.cb.apply"), PillKind.Primary, Theme.Glyph.Palette, (s, e) => Colours(colourBlind: true)));
            palettes.Add(new PillButton(T.Get("look.cb.restore"), PillKind.Secondary, null, (s, e) => Colours(colourBlind: false)));
            var meanings = colours.Add(new Row { Gap = Theme.S(8) });
            meanings.Add(Parts.Heading(T.Get("look.cb.each")));
            meanings.Add(new HelpIcon(T.Get("look.cb.description")));
            colours.Add(_good);
            colours.Add(_bad);
            colours.Add(_warn);
            colours.Add(_cold);

            var dots = grid.Add(new Card(T.Get("look.dots.card"), "", T.Get("look.dots.description")));
            dots.Add(new NumberSample());
            var style = dots.Add(new Row { Gap = Theme.S(10), Wrap = true });
            style.Add(new TextBlock(T.Get("look.dots"), Theme.BodySemibold()) { SingleLine = true });
            style.Group();
            style.Add(_dots);
            style.Add(new HelpIcon(T.Get("look.dots.help")));
            dots.Add(_size);
            dots.Add(_names);

            var preview = Content.Add(new Card(T.Get("look.preview.eyebrow"), "", T.Get("look.preview.description")));
            preview.Add(_preview);

            Content.Add(new Row()).Add(new PillButton(T.Get("look.reset"), PillKind.Secondary, Theme.Glyph.Undo, (s, e) => Reset()));

            _swatches.ValueChanged += (s, e) =>
            {
                var p = AppLook.Find(_swatches.Value);
                if (p != null) Change(() => _app.Look.Use(p));
            };
            _ground.ValueChanged += (s, e) => Change(() =>
            {
                var look = _app.Look;
                // The first time, the colour of their own starts as the ground in use.
                if (_ground.Value == AppLook.CustomGround && look.groundColour.Length == 0) look.groundColour = AppLook.Hex(WindowGround.From(look).Middle);
                look.ground = _ground.Value;
            });
            _groundColour.ColourChanged += (s, e) => Change(() =>
            {
                _app.Look.groundColour = Hex(_groundColour.Colour);
                _app.Look.ground = AppLook.CustomGround;
            });
            _tone.ValueChanged += (s, e) => Change(() => _app.Look.glassTone = _tone.Value);
            _cardColour.ColourChanged += (s, e) => Change(() => _app.Look.cardColour = Hex(_cardColour.Colour));
            _cardFollow.Click += (s, e) => Change(() => _app.Look.cardColour = "");
            _cardGlass.ValueChanged += (s, e) => Change(() => _app.Look.cardGlass = (int)_cardGlass.Value);
            _dots.ValueChanged += (s, e) => Change(() => _app.Look.dots = _dots.Value == "dots");
            _first.ColourChanged += (s, e) => Change(() => _app.Look.UseCustom(Hex(_first.Colour), _app.Look.accent2));
            _second.ColourChanged += (s, e) => Change(() => _app.Look.UseCustom(_app.Look.accent, Hex(_second.Colour)));
            _twoTone.CheckedChanged += (s, e) => Change(() =>
            {
                var look = _app.Look;
                // A second tone that is not the first: a shade of the accent, which the player then changes.
                var second = Theme.Mix(Theme.FromHex(look.accent, Theme.Lime), Color.FromArgb(0x01, 0xcd, 0xfe), 0.7f);
                look.UseCustom(look.accent, _twoTone.Checked ? (look.accent2.Length > 0 ? look.accent2 : Hex(second)) : "");
            });
            _text.ValueChanged += (s, e) => Change(() => _app.Look.textOnAccent = _text.Value);
            _soft.CheckedChanged += (s, e) => Change(() => _app.Look.softCorners = _soft.Checked);
            _shadows.CheckedChanged += (s, e) => Change(() => _app.Look.shadows = _shadows.Checked);
            _glow.ValueChanged += (s, e) => Change(() =>
            {
                _app.Look.glow = _glow.Value > 0f;
                _app.Look.glowStrength = (int)_glow.Value;
            });
            _glass.CheckedChanged += (s, e) => Change(() => _app.Look.glass = _glass.Checked);
            _names.CheckedChanged += (s, e) => Change(() => _app.Look.menuNames = _names.Checked);
            _size.ValueChanged += (s, e) => Change(() => _app.Look.textSize = (int)_size.Value);
            _good.ColourChanged += (s, e) => BoxColour(o => o.goodColour = Hex(_good.Colour));
            _bad.ColourChanged += (s, e) => BoxColour(o => o.badColour = Hex(_bad.Colour));
            _warn.ColourChanged += (s, e) => BoxColour(o => o.warnColour = Hex(_warn.Colour));
            _cold.ColourChanged += (s, e) => BoxColour(o => o.coldColour = Hex(_cold.Colour));
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };
        }

        private static string Hex(Color c) => AppLook.Hex((c.R << 16) | (c.G << 8) | c.B);

        public override void Entered() => Load();

        /// <summary>The page shows the look as it is.</summary>
        private void Load()
        {
            _loading = true;
            var look = _app.Look;
            // A colour of the player's own rings none of them.
            _swatches.SetQuietly(look.preset);
            _inUse.Text = T.Get("look.accent." + look.preset);
            _inUse.ForeColor = Theme.Accent;
            var now = WindowGround.From(look);
            _ground.Own = look.groundColour;
            _ground.SetQuietly(look.ground);
            _groundColour.SetQuietly(look.groundColour.Length > 0 ? Theme.FromHex(look.groundColour, Theme.Bg) : Theme.FromRgb(now.Middle));
            _tone.SetQuietly(now.Light ? "light" : "dark");
            _cardColour.SetQuietly(Theme.FromHex(look.cardColour, Theme.CardTop));
            _cardFollow.Enabled = look.cardColour.Length > 0;
            _cardGlass.SetQuietly(look.cardGlass);
            _dots.SetQuietly(look.dots ? "dots" : "plain");
            _first.SetQuietly(Theme.FromHex(look.accent, Theme.Lime));
            _twoTone.SetQuietly(look.TwoTone);
            _second.SetQuietly(Theme.FromHex(look.TwoTone ? look.accent2 : look.accent, Theme.Lime));
            _second.Enabled = look.TwoTone;
            _text.SetQuietly(look.textOnAccent);
            _soft.SetQuietly(look.softCorners);
            _shadows.SetQuietly(look.shadows);
            _glow.SetQuietly(look.glowStrength);
            _glass.SetQuietly(look.glass);
            _names.SetQuietly(look.menuNames);
            _size.SetQuietly(look.textSize);
            var boxes = _app.Settings.BoxOptions;
            if (boxes != null)
            {
                _good.SetQuietly(Theme.FromHex(boxes.goodColour, Theme.FromHex(BoxOptions.DefaultGoodColour, Color.White)));
                _bad.SetQuietly(Theme.FromHex(boxes.badColour, Theme.FromHex(BoxOptions.DefaultBadColour, Color.White)));
                _warn.SetQuietly(Theme.FromHex(boxes.warnColour, Theme.FromHex(BoxOptions.DefaultWarnColour, Color.White)));
                _cold.SetQuietly(Theme.FromHex(boxes.coldColour, Theme.FromHex(BoxOptions.DefaultColdColour, Color.White)));
            }
            _loading = false;
        }

        /// <summary>One of the boxes' meaning colours changed: the boxes draw again and the settings are written.</summary>
        private void BoxColour(Action<BoxOptions> set)
        {
            if (_loading) return;
            var boxes = _app.Settings.BoxOptions;
            if (boxes == null) return;
            set(boxes);
            _app.ApplyBoxOptions();
            _app.SaveSettings();
        }

        /// <summary>A choice changed: the window follows at once, the file is written in a moment.</summary>
        private void Change(Action change)
        {
            if (_loading) return;
            change();
            _app.ApplyLook();
            Load();
            _preview.Invalidate();
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void Reset()
        {
            // Asked first, like every "Voltar ao padrão" (A10 of the 2026-12-21 sweep).
            if (!Dialogs.Confirm(FindForm(), T.Get("look.reset"), T.Get("look.reset.app.question"), T.Get("look.reset.yes"))) return;
            var fresh = new AppLook();
            var look = _app.Look;
            Change(() =>
            {
                look.Use(AppLook.Presets[0]);
                look.textOnAccent = fresh.textOnAccent;
                look.softCorners = fresh.softCorners;
                look.shadows = fresh.shadows;
                look.glow = fresh.glow;
                look.glass = fresh.glass;
                look.menuNames = fresh.menuNames;
                // "" and not black: the cards' own ground (AppLook.Clean).
                look.ground = fresh.ground;
                look.glassTone = fresh.glassTone;
                look.cardColour = fresh.cardColour;
                look.cardGlass = fresh.cardGlass;
                look.glowStrength = fresh.glowStrength;
                look.blackBackground = fresh.blackBackground;
                look.dots = fresh.dots;
                look.textSize = fresh.textSize;
            });
        }

        /// <summary>
        /// The colour-blind palette on everything in use, or the shipped colours back (Core.Look.ColourBlindPalette),
        /// after the player says yes: the delta bar and the boxes on screen; the speedometers in the three slots (a
        /// built-in style is copied as the player's first, the app's way of changing one, and the copy takes its
        /// place); the player's designs every preset's snapshot names (a built-in there is pointed to the same copy);
        /// and every preset's snapshot itself, written to its file. The drafts of the other presets stay as they are.
        /// Then the overlays draw again and the settings are written, as after any other change of a look.
        /// </summary>
        private void Colours(bool colourBlind)
        {
            var key = colourBlind ? "look.cb.apply" : "look.cb.restore";
            if (!Dialogs.Confirm(_app, T.Get(key + ".title"), T.Get(key + ".question"), T.Get(key))) return;

            void Bar(DeltaBarDesign d)
            {
                if (colourBlind) ColourBlindPalette.Apply(d);
                else ColourBlindPalette.RestoreDefaults(d);
            }
            void Boxes(BoxOptions o)
            {
                if (colourBlind) ColourBlindPalette.Apply(o);
                else ColourBlindPalette.RestoreDefaults(o);
            }
            void Snapshot(PresetLooks looks)
            {
                if (colourBlind) ColourBlindPalette.Apply(looks);
                else ColourBlindPalette.RestoreDefaults(looks);
            }

            var speedo = _app.Speedo;
            // The player's designs already written, and the copy made for each built-in style (by the style's name).
            var written = new HashSet<SpeedoDesign>();
            var copies = new Dictionary<string, SpeedoDesign>(StringComparer.OrdinalIgnoreCase);
            void Mine(SpeedoDesign d)
            {
                if (d.BuiltIn || !written.Add(d)) return;
                if (colourBlind) ColourBlindPalette.Apply(d);
                else ColourBlindPalette.RestoreDefaults(d);
                speedo.Save(d);
            }
            // A built-in style has the shipped colours already: it is only copied for the palette.
            SpeedoDesign? CopyOf(SpeedoDesign style)
            {
                if (!colourBlind) return null;
                if (!copies.TryGetValue(style.name, out var copy))
                {
                    copy = speedo.CopyAsMine(style);
                    copies[style.name] = copy;
                    Mine(copy);
                }
                return copy;
            }

            // The looks on screen.
            Bar(_app.DeltaBar.Design);
            Boxes(_app.Settings.BoxOptions!);
            for (var slot = 0; slot < SpeedoSlots.Count; slot++)
            {
                var shown = speedo.DesignOf(slot);
                if (!shown.BuiltIn)
                {
                    Mine(shown);
                    continue;
                }
                var copy = CopyOf(shown);
                if (copy != null) speedo.Use(slot, copy);
            }

            // Every preset's snapshot, and the designs it names.
            foreach (var preset in _app.Presets)
            {
                var looks = preset.Looks;
                if (looks == null) continue;
                Snapshot(looks);
                var names = PresetLooks.Names(looks.Speedometers);
                for (var slot = 0; slot < names.Length; slot++)
                {
                    // A design gone since: the first style shows for it, but the name is kept, as the app keeps it.
                    if (names[slot].Length > 0 && !speedo.Exists(names[slot])) continue;
                    var shown = SpeedoSlots.Resolve(names[slot], speedo.Mine, Speedo.SpeedoStore.Offered);
                    if (!shown.BuiltIn)
                    {
                        Mine(shown);
                        continue;
                    }
                    var copy = CopyOf(shown);
                    if (copy != null) names[slot] = copy.name;
                }
                looks.Speedometers = names;
                if (!_app.IsPreview) PresetStore.SaveQuietly(preset);
            }

            _app.ApplyBoxOptions();
            _app.DeltaBar.Touch();
            _app.SaveSettings();
            Load();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_saveTimer.Enabled) _app.SaveSettings();
                _saveTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// The four grounds of the window, each a small picture of it (a black card on the ground) over its name; the chosen one
    /// ringed. The arrows move along them with the keyboard, as in <see cref="Swatches"/>.
    /// </summary>
    internal sealed class GroundPicker : Control, IMeasure
    {
        private string _value = "warm";
        private int _hover = -1;

        /// <summary>The ready grounds and, last, the player's own.</summary>
        private static readonly IReadOnlyList<string> All = AppLook.Grounds.Concat(new[] { AppLook.CustomGround }).ToList();

        /// <summary>The player's own colour, "" before the first pick.</summary>
        public string Own { get; set; } = "";

        public GroundPicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.RadioButton;
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                SetQuietly(value);
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            AccessibleName = T.Get("look.ground") + ": " + T.Get("look.ground." + value);
            Invalidate();
        }

        private static int Gap => Theme.S(12);

        private static int Tile => Theme.S(64);

        private static int NameHeight => Theme.S(34);

        private static int PerRow(int width) => width >= Theme.S(520) ? All.Count : width >= Theme.S(240) ? 3 : 2;

        public int HeightFor(int width) => (All.Count + PerRow(width) - 1) / PerRow(width) * (Tile + NameHeight) + Theme.S(4);

        private Rectangle Cell(int i)
        {
            var n = PerRow(Width);
            var w = (Width - Theme.S(8) - Gap * (n - 1)) / n;
            return new Rectangle(Theme.S(4) + i % n * (w + Gap), Theme.S(4) + i / n * (Tile + NameHeight), w, Tile);
        }

        private int At(Point p)
        {
            for (var i = 0; i < All.Count; i++)
            {
                var r = Cell(i);
                if (new Rectangle(r.Left, r.Top, r.Width, r.Height + NameHeight - Theme.S(6)).Contains(p)) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (i != _hover)
            {
                _hover = i;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0) Value = All[i];
            base.OnMouseClick(e);
        }

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var way = Keyboard.Arrow(e);
            if (way == 0) return;
            var i = All.ToList().IndexOf(_value);
            Value = All[Math.Max(0, Math.Min(All.Count - 1, i + way))];
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            for (var i = 0; i < All.Count; i++)
            {
                var name = All[i];
                var ground = name == AppLook.CustomGround && Own.Length > 0 ? WindowGround.From(new AppLook { ground = name, groundColour = Own }) : WindowGround.Of(name);
                RectangleF r = Cell(i);
                var corner = Theme.FieldCorner;
                var on = name == _value;
                using (var path = Theme.Round(r, corner))
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(RectangleF.Inflate(r, 1f, 1f), Theme.FromRgb(ground.Top), Theme.FromRgb(ground.Foot), 60f)) g.FillPath(b, path);
                Theme.Line(g, RectangleF.Inflate(r, -0.5f, -0.5f), corner, Color.FromArgb(60, 255, 255, 255));
                // The panel of glass on it; a "+" for a colour not picked yet.
                if (name == AppLook.CustomGround && Own.Length == 0)
                    TextRenderer.DrawText(g, Theme.Glyph.Palette, Theme.Icon(14f), Rectangle.Round(r), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                else
                    Theme.Fill(g, new RectangleF(r.Left + r.Width * 0.2f, r.Top + r.Height * 0.26f, r.Width * 0.6f, r.Height * 0.48f), Theme.Sf(6), Theme.FromRgb(ground.Back), Color.FromArgb(70, 255, 255, 255));
                if (on) Theme.Line(g, RectangleF.Inflate(r, Theme.Sf(3), Theme.Sf(3)), corner + Theme.Sf(3), Theme.On(BackColor, Theme.Text), 2f);
                else if (i == _hover) Theme.Line(g, RectangleF.Inflate(r, Theme.Sf(3), Theme.Sf(3)), corner + Theme.Sf(3), Theme.LineOn(BackColor));
                TextRenderer.DrawText(g, T.Get("look.ground." + name), on ? Theme.BodySemibold(9f) : Theme.Body(9f), new Rectangle((int)r.Left - Theme.S(4), (int)r.Bottom + Theme.S(6), (int)r.Width + Theme.S(8), NameHeight - Theme.S(8)),
                                      Theme.On(BackColor, on || i == _hover ? Theme.Text : Theme.Muted), TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            if (Focused && ShowFocusCues) Theme.FocusRing(g, new RectangleF(1f, 1f, Width - 2f, Height - 2f), Theme.FieldCorner, BackColor);
        }
    }

    /// <summary>A few colours with their names under them (the demo's palette): only to look at.</summary>
    internal sealed class ColourDots : CardPart
    {
        private readonly (string name, string colour)[] _items;

        public ColourDots(params (string name, string colour)[] items)
        {
            _items = items;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = string.Join(", ", items.Select(i => i.name));
        }

        public override int HeightFor(int width) => Theme.S(50);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var w = Width / (float)_items.Length;
            var d = Theme.Sf(26);
            for (var i = 0; i < _items.Length; i++)
            {
                Theme.Fill(g, new RectangleF(i * w + (w - d) / 2f, 0, d, d), d / 2f, Speedo.SpeedoPainter.ColourOf(_items[i].colour));
                Track.Draw(g, _items[i].name.ToUpper(T.Culture), Theme.Eyebrow, new Rectangle((int)(i * w), Theme.S(33), (int)w, Theme.S(17)), Theme.On(BackColor, Theme.Muted), Track.Normal,
                           TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// <summary>The same speed in dots and in plain numbers, side by side (the demo's example); the one in use is the bright one.</summary>
    internal sealed class NumberSample : CardPart
    {
        public NumberSample()
        {
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = T.Get("look.dots.description");
        }

        public override int HeightFor(int width) => Theme.S(74);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            for (var i = 0; i < 2; i++)
            {
                var dots = i == 0;
                var on = dots == Theme.Dots;
                var left = i * Width / 2f;
                var font = Theme.Big(46f, dots);
                var family = font.FontFamily;
                var perUnit = font.Size / 72f * g.DpiY / family.GetEmHeight(font.Style);
                using (var b = new SolidBrush(Theme.On(BackColor, on ? Theme.Text : Theme.Muted)))
                    g.DrawString("187", font, b, left - Theme.Sf(1), Theme.Sf(40) - family.GetCellAscent(font.Style) * perUnit, StringFormat.GenericTypographic);
                Track.Draw(g, T.Get(dots ? "look.dots.on" : "look.dots.off").ToUpper(T.Culture), Theme.Eyebrow, new Rectangle((int)left, Theme.S(54), Width / 2, Theme.S(18)), Theme.On(BackColor, on ? Theme.Accent : Theme.Muted),
                           Track.Normal, TextFormatFlags.SingleLine);
            }
        }
    }

    /// <summary>The parts that use the accent and the effects, drawn with the look as it is now.</summary>
    internal sealed class LookPreview : Control, IMeasure
    {
        public LookPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public int HeightFor(int width) => Theme.S(230);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            var w = Width - Theme.S(4);

            // A strip of the 3D view: the lap line in the accent, with the glow, and the play bar over it.
            var view = new RectangleF(0, 0, w, Theme.S(136));
            using (var path = Theme.Round(view, Theme.FieldCorner))
            {
                using (var b = new SolidBrush(Theme.Well)) g.FillPath(b, path);
                var clip = g.Clip;
                g.SetClip(path);
                // The ground, in dots.
                using (var b = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                    for (var dx = Theme.Sf(9); dx < view.Width; dx += Theme.Sf(14))
                        for (var dy = Theme.Sf(9); dy < view.Height; dy += Theme.Sf(14)) g.FillEllipse(b, dx, dy, Theme.Sf(2.4f), Theme.Sf(2.4f));
                var road = new[] { new PointF(-10, Theme.S(80)), new PointF(w * 0.25f, Theme.S(20)), new PointF(w * 0.55f, Theme.S(66)), new PointF(w + 10, Theme.S(18)) };
                using (var p = new Pen(Color.FromArgb(0x2a, 0x28, 0x26), Theme.Sf(16))) g.DrawCurve(p, road);
                if (Theme.Glow)
                    using (var p = new Pen(Color.FromArgb(60, Theme.Accent), Theme.Sf(8))) g.DrawCurve(p, road);
                using (var p = new Pen(Theme.Accent, Theme.Sf(3))) g.DrawCurve(p, road);
                var dot = new PointF(w * 0.55f, Theme.S(66));
                Theme.GlowDot(g, dot, Theme.Sf(5), Theme.Accent);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, dot.X - Theme.Sf(5), dot.Y - Theme.Sf(5), Theme.Sf(10), Theme.Sf(10));
                g.Clip = clip;
            }
            var bar = new RectangleF(Theme.S(10), view.Bottom - Theme.S(40), w - Theme.S(20) - Theme.S(3), Theme.S(30));
            Theme.Fill(g, bar, Theme.PillCorner, Theme.Surface2, Theme.BorderStrong);
            var play = new RectangleF(bar.Left + Theme.S(4), bar.Top + Theme.S(4), Theme.S(22), Theme.S(22));
            Theme.FillAccent(g, play, play.Width / 2f);
            TextRenderer.DrawText(g, Theme.Glyph.Play, Theme.Icon(8f), Rectangle.Round(play), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "0:48.2", Theme.Body(8.5f), new Rectangle((int)play.Right + Theme.S(8), (int)bar.Top, Theme.S(50), (int)bar.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Theme.DotTrack(g, new RectangleF(play.Right + Theme.S(62), bar.Top, bar.Right - play.Right - Theme.S(78), bar.Height), 0.46f);

            // The controls: the main button, a plain one, the two switches, a progress and what the app receives.
            var next = 0.5f;
            var y = view.Bottom + Theme.S(18);
            var h = Theme.S(36);
            float Pill(string text, bool main, bool go)
            {
                var label = text;
                var wide = Track.NameWidth(label) + Theme.S(main ? 58 : 32);
                var r = new RectangleF(next, y, wide, h);
                if (r.Right > w) return 0;
                if (main)
                {
                    Theme.Fill(g, r, Theme.PillCorner, Theme.PillOn(BackColor));
                    var disc = new RectangleF(r.Left + Theme.S(7), r.Top + (h - Theme.S(22)) / 2f, Theme.S(22), Theme.S(22));
                    Theme.FillAccent(g, disc, disc.Width / 2f);
                    TextRenderer.DrawText(g, Theme.Glyph.Play, Theme.Icon(8f), Rectangle.Round(disc), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else Theme.Line(g, r, Theme.PillCorner, Theme.LineOn(BackColor));
                if (go)
                {
                    var at = new PointF(r.Left + Theme.S(17), r.Top + h / 2f);
                    Theme.GlowDot(g, at, Theme.Sf(4), Theme.Accent);
                    Theme.Fill(g, new RectangleF(at.X - Theme.Sf(4), at.Y - Theme.Sf(4), Theme.Sf(8), Theme.Sf(8)), Theme.Sf(4), Theme.Accent);
                }
                var from = (int)r.Left + Theme.S(main ? 37 : go ? 28 : 16);
                Track.Name(g, label, new Rectangle(from, (int)y, (int)(r.Right - from), h), main ? Theme.OnPillOn(BackColor) : Theme.Text, TextFormatFlags.Left);
                next = r.Right + Theme.S(12);
                return wide;
            }
            Pill(T.Get("button.overlaysOn"), main: true, go: false);
            Pill(T.Get("look.preview.plain"), main: false, go: false);
            Pill(T.Get("home.connection.live") + "  ", main: false, go: true);
            foreach (var on in new[] { true, false })
            {
                var sw = new RectangleF(next, y + (h - Theme.S(22)) / 2f, Theme.S(42), Theme.S(22));
                if (sw.Right > w) break;
                Toggle.Switch(g, sw, on, false, BackColor);
                next = sw.Right + Theme.S(10);
            }
            y += h + Theme.S(20);
            TextRenderer.DrawText(g, T.Get("look.size"), Theme.Body(9f), new Rectangle(0, (int)y, Theme.S(130), Theme.S(18)), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Theme.DotTrack(g, new RectangleF(Theme.S(140), y, Math.Max(0, w - Theme.S(140)), Theme.S(18)), 0.62f);
        }
    }
}
