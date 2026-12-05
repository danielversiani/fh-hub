using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Look;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Settings › Appearance (the owner, 2026-12-03: "dar a opção do usuário mudar a cor de highlight do
    /// app ... Customização granular é um conceito que deve ser transversal no projeto"): the accent, one
    /// or two tones, the text on it, a live preview, the corners, shadows, glow and glass, the background,
    /// the text size and the side menu. The colours and shapes change at once; the background and the
    /// text size when the app opens again.
    /// </summary>
    internal sealed class AppearancePage : Page
    {
        private readonly MainForm _app;
        private readonly AccentSwatches _swatches = new AccentSwatches();
        private readonly ColourRow _first = new ColourRow(T.Get("look.first")) { Help = T.Get("look.first.help"), LabelShare = 0.4f };
        private readonly CheckRow _twoTone = new CheckRow(T.Get("look.twoTone")) { Help = T.Get("look.twoTone.help") };
        private readonly ColourRow _second = new ColourRow(T.Get("look.second")) { Help = T.Get("look.second.help"), LabelShare = 0.4f };
        private readonly ChoiceRow _text = new ChoiceRow(T.Get("look.text"), new[] { ("auto", T.Get("look.text.auto")), ("dark", T.Get("look.text.dark")), ("light", T.Get("look.text.light")) })
        {
            Help = T.Get("look.text.help"),
            LabelShare = 0.4f,
        };
        private readonly LookPreview _preview = new LookPreview();
        private readonly Toggle _soft = new Toggle(T.Get("look.soft"), T.Get("look.soft.help"));
        private readonly Toggle _shadows = new Toggle(T.Get("look.shadows"), T.Get("look.shadows.help"));
        private readonly Toggle _glow = new Toggle(T.Get("look.glow"), T.Get("look.glow.help"));
        private readonly Toggle _glass = new Toggle(T.Get("look.glass"), T.Get("look.glass.help"));
        private readonly Toggle _black = new Toggle(T.Get("look.black"), T.Get("look.black.help"));
        private readonly SliderRow _size = new SliderRow(T.Get("look.size"), AppLook.MinTextSize, AppLook.MaxTextSize, 5f, v => v.ToString("0", T.Culture) + "%") { Help = T.Get("look.size.help") };
        private readonly Toggle _names = new Toggle(T.Get("look.names"), T.Get("look.names.help"));
        private readonly Card _reading;
        private readonly Row _restartRow = new Row { Gap = Theme.S(10) };
        private bool _restartShown = true;
        // A slider or the colour picker sends many changes: the file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;
        private readonly bool _startBlack;
        private readonly int _startSize;

        public AppearancePage(MainForm app) : base(T.Get("tab.appearance"))
        {
            _app = app;
            _startBlack = app.Look.blackBackground;
            _startSize = app.Look.textSize;

            var columns = Content.Add(new Columns { StackBelow = Theme.S(900) });
            var colour = columns.Add(new Card(T.Get("look.accent.eyebrow"), T.Get("look.accent.title"), T.Get("look.accent.description")));
            colour.Add(_swatches);
            colour.Add(_first);
            colour.Add(_twoTone);
            colour.Add(_second);
            colour.Add(_text);
            var preview = columns.Add(new Card(T.Get("look.preview.eyebrow"), T.Get("look.preview.title"), T.Get("look.preview.description")));
            preview.Add(_preview);

            var more = Content.Add(new Columns { StackBelow = Theme.S(900) });
            var shape = more.Add(new Card(T.Get("look.shape.eyebrow"), T.Get("look.shape.title")));
            shape.Add(_soft);
            shape.Add(_shadows);
            shape.Add(_glow);
            shape.Add(_glass);
            _reading = more.Add(new Card(T.Get("look.reading.eyebrow"), T.Get("look.reading.title")));
            _reading.Add(_names);
            _reading.Add(_black);
            _reading.Add(_size);
            _reading.Add(_restartRow);
            _restartRow.Add(new TextBlock(T.Get("look.restart.note"), Theme.Body(9f), Theme.Warn), fill: true);
            _restartRow.Add(new PillButton(T.Get("look.restart.now"), PillKind.Secondary, null, (s, e) => _app.Restart()));

            Content.Add(new Row()).Add(new PillButton(T.Get("look.reset"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Reset()));

            _swatches.Chosen += key =>
            {
                var look = _app.Look;
                if (key == "custom")
                {
                    look.preset = "custom";
                    Change(() => { });
                    return;
                }
                var p = AppLook.Find(key);
                if (p != null) Change(() => look.Use(p));
            };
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
            _glow.CheckedChanged += (s, e) => Change(() => _app.Look.glow = _glow.Checked);
            _glass.CheckedChanged += (s, e) => Change(() => _app.Look.glass = _glass.Checked);
            _names.CheckedChanged += (s, e) => Change(() => _app.Look.menuNames = _names.Checked);
            _black.CheckedChanged += (s, e) => Change(() => _app.Look.blackBackground = _black.Checked);
            _size.ValueChanged += (s, e) => Change(() => _app.Look.textSize = (int)_size.Value);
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
            _swatches.Selected = look.preset;
            _first.SetQuietly(Theme.FromHex(look.accent, Theme.Lime));
            _twoTone.SetQuietly(look.TwoTone);
            _second.SetQuietly(Theme.FromHex(look.TwoTone ? look.accent2 : look.accent, Theme.Lime));
            _second.Enabled = look.TwoTone;
            _text.SetQuietly(look.textOnAccent);
            _soft.SetQuietly(look.softCorners);
            _shadows.SetQuietly(look.shadows);
            _glow.SetQuietly(look.glow);
            _glass.SetQuietly(look.glass);
            _names.SetQuietly(look.menuNames);
            _black.SetQuietly(look.blackBackground);
            _size.SetQuietly(look.textSize);
            var restart = look.blackBackground != _startBlack || look.textSize != _startSize;
            if (_restartShown != restart)
            {
                _restartShown = restart;
                _reading.Show(_restartRow, restart);
                PerformLayout();
            }
            _loading = false;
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
                look.blackBackground = fresh.blackBackground;
                look.textSize = fresh.textSize;
            });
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

    /// <summary>The ready accents and "your own", each a swatch with its name; the chosen one has a ring.</summary>
    internal sealed class AccentSwatches : Control, IMeasure
    {
        private int _hover = -1;

        public AccentSwatches()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        public string Selected
        {
            get => _selected;
            set
            {
                _selected = value;
                Invalidate();
            }
        }

        private string _selected = "lime";

        public event Action<string>? Chosen;

        private int Count => AppLook.Presets.Count + 1;

        private int Columns(int width) => Math.Max(3, Math.Min(6, width / Theme.S(84)));

        private int CellHeight => Theme.S(66);

        public int HeightFor(int width) => (Count + Columns(width) - 1) / Columns(width) * CellHeight;

        private Rectangle Cell(int i)
        {
            var columns = Columns(Width);
            var w = Width / columns;
            return new Rectangle(i % columns * w, i / columns * CellHeight, w, CellHeight);
        }

        private string KeyOf(int i) => i < AppLook.Presets.Count ? AppLook.Presets[i].Key : "custom";

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = -1;
            for (var i = 0; i < Count; i++) if (Cell(i).Contains(e.Location)) hover = i;
            if (hover != _hover)
            {
                _hover = hover;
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
            for (var i = 0; i < Count; i++)
                if (Cell(i).Contains(e.Location)) Chosen?.Invoke(KeyOf(i));
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            for (var i = 0; i < Count; i++)
            {
                var cell = Cell(i);
                var key = KeyOf(i);
                var on = key == _selected;
                var ring = new RectangleF(cell.Left + Theme.S(2), cell.Top + Theme.S(2), cell.Width - Theme.S(10), Theme.S(40));
                if (on)
                    using (var p = new Pen(Theme.Accent, Theme.Sf(2)))
                    using (var path = Theme.Round(ring, Theme.Corner))
                        g.DrawPath(p, path);
                else if (i == _hover)
                    using (var p = new Pen(Theme.BorderStrong, Theme.Sf(1)))
                    using (var path = Theme.Round(ring, Theme.Corner))
                        g.DrawPath(p, path);
                var chip = RectangleF.Inflate(ring, -Theme.Sf(4), -Theme.Sf(4));
                if (i < AppLook.Presets.Count)
                {
                    var p = AppLook.Presets[i];
                    var a = Theme.FromHex(p.Accent, Theme.Lime);
                    using (var b = new SolidBrush(a)) g.FillRectangle(b, chip);
                    if (p.Accent2.Length > 0)
                    {
                        // Two tones split on the diagonal, so both read at a glance.
                        using (var b = new SolidBrush(Theme.FromHex(p.Accent2, a)))
                            g.FillPolygon(b, new[] { new PointF(chip.Right, chip.Top), new PointF(chip.Right, chip.Bottom), new PointF(chip.Left, chip.Bottom) });
                    }
                }
                else
                {
                    if (on)
                    {
                        using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, chip);
                        if (Theme.TwoTone)
                            using (var b = new SolidBrush(Theme.Accent2))
                                g.FillPolygon(b, new[] { new PointF(chip.Right, chip.Top), new PointF(chip.Right, chip.Bottom), new PointF(chip.Left, chip.Bottom) });
                    }
                    else
                    {
                        using (var p = new Pen(Theme.BorderStrong) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                            g.DrawRectangle(p, chip.Left, chip.Top, chip.Width - 1, chip.Height - 1);
                        TextRenderer.DrawText(g, Theme.Glyph.Add, Theme.Icon(10f), Rectangle.Round(chip), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }
                var name = T.Get("look.accent." + key);
                TextRenderer.DrawText(g, name, on ? Theme.BodySemibold(8.5f) : Theme.Body(8.5f), new Rectangle(cell.Left + Theme.S(2), (int)ring.Bottom + Theme.S(4), cell.Width - Theme.S(8), Theme.S(18)),
                                      on || i == _hover ? Theme.Text : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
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

        public int HeightFor(int width) => Theme.S(250);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var w = Width - Theme.S(4);

            // A strip of the 3D view: the lap line in the accent, with the glow, and the play bar over it.
            var view = new RectangleF(0, 0, w, Theme.S(104));
            using (var path = Theme.Round(view, Theme.Corner))
            {
                using (var b = new SolidBrush(Theme.Mix(Theme.Bg, Color.Black, 0.3f))) g.FillPath(b, path);
                var clip = g.Clip;
                g.SetClip(path);
                using (var p = new Pen(Color.FromArgb(0x1b, 0x1f, 0x22), Theme.Sf(14)))
                    for (var x = -view.Height; x < view.Width; x += Theme.S(34)) g.DrawLine(p, x, view.Bottom, x + view.Height * 0.6f, view.Top);
                var road = new[] { new PointF(-10, Theme.S(80)), new PointF(w * 0.25f, Theme.S(20)), new PointF(w * 0.55f, Theme.S(66)), new PointF(w + 10, Theme.S(18)) };
                using (var p = new Pen(Color.FromArgb(0x2a, 0x30, 0x34), Theme.Sf(16))) g.DrawCurve(p, road);
                if (Theme.Glow)
                    using (var p = new Pen(Color.FromArgb(60, Theme.Accent), Theme.Sf(8))) g.DrawCurve(p, road);
                using (var p = new Pen(Theme.Accent, Theme.Sf(3))) g.DrawCurve(p, road);
                var dot = new PointF(w * 0.55f, Theme.S(66));
                Theme.GlowDot(g, dot, Theme.Sf(5), Theme.Accent);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, dot.X - Theme.Sf(5), dot.Y - Theme.Sf(5), Theme.Sf(10), Theme.Sf(10));
                g.Clip = clip;
            }
            var bar = new RectangleF(Theme.S(10), view.Bottom - Theme.S(40), w - Theme.S(20) - Theme.S(3), Theme.S(30));
            Theme.Shadow(g, bar, Theme.S(3));
            Theme.Fill(g, bar, Theme.BarCorner, Theme.Surface2, Theme.BorderStrong);
            var play = new RectangleF(bar.Left + Theme.S(4), bar.Top + Theme.S(4), Theme.S(22), Theme.S(22));
            Theme.FillAccent(g, play, Theme.Corner);
            TextRenderer.DrawText(g, Theme.Glyph.Play, Theme.Icon(8f), Rectangle.Round(play), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "0:48.2", Theme.Body(8.5f), new Rectangle((int)play.Right + Theme.S(8), (int)bar.Top, Theme.S(50), (int)bar.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var track = new RectangleF(play.Right + Theme.S(62), bar.Top + bar.Height / 2 - Theme.Sf(2), bar.Right - play.Right - Theme.S(74), Theme.Sf(4));
            Theme.Fill(g, track, Theme.Sf(1), Theme.Raised);
            Theme.FillAccent(g, new RectangleF(track.Left, track.Top, track.Width * 0.46f, track.Height), Theme.Sf(1));

            // The controls: the main button, a plain one, a switch on, a slider and what the app receives.
            var y = view.Bottom + Theme.S(16);
            var main = new RectangleF(0.5f, y, Theme.S(136), Theme.S(34));
            Theme.Shadow(g, main, Theme.ButtonShadow);
            Theme.FillAccent(g, main, Theme.Corner);
            TextRenderer.DrawText(g, T.Get("button.overlaysOn"), Theme.BodySemibold(9f), Rectangle.Round(main), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var plain = new RectangleF(main.Right + Theme.S(12), y, Theme.S(96), Theme.S(34));
            Theme.Fill(g, plain, Theme.Corner, Theme.Surface2, Theme.BorderStrong);
            TextRenderer.DrawText(g, T.Get("look.preview.plain"), Theme.BodySemibold(9f), Rectangle.Round(plain), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var sw = new RectangleF(plain.Right + Theme.S(16), y + Theme.S(6), Theme.S(42), Theme.S(22));
            if (sw.Right < w)
            {
                Theme.FillAccent(g, sw, Theme.Corner);
                Theme.Fill(g, new RectangleF(sw.Right - Theme.S(19), sw.Top + Theme.S(3), Theme.S(16), Theme.S(16)), Theme.Sf(1), Theme.OnAccent);
            }

            y += Theme.S(52);
            var slider = new RectangleF(0, y + Theme.S(8), Math.Min(w * 0.5f, Theme.S(220)), Theme.Sf(4));
            Theme.Fill(g, slider, Theme.Sf(1), Theme.Raised);
            Theme.FillAccent(g, new RectangleF(slider.Left, slider.Top, slider.Width * 0.62f, slider.Height), Theme.Sf(1));
            Theme.Fill(g, new RectangleF(slider.Left + slider.Width * 0.62f - Theme.Sf(6), slider.Top - Theme.Sf(6), Theme.Sf(12), Theme.Sf(16)), Theme.Corner, Theme.Accent, Theme.OnAccent);
            var dotAt = new PointF(slider.Right + Theme.S(28), y + Theme.S(10));
            Theme.GlowDot(g, dotAt, Theme.Sf(4), Theme.Ok);
            using (var b = new SolidBrush(Theme.Ok)) g.FillEllipse(b, dotAt.X - Theme.Sf(4), dotAt.Y - Theme.Sf(4), Theme.Sf(8), Theme.Sf(8));
            TextRenderer.DrawText(g, T.Format("status.receivingShort", 63), Theme.Body(8.75f), new Rectangle((int)dotAt.X + Theme.S(12), (int)y, Math.Max(0, w - (int)dotAt.X - Theme.S(12)), Theme.S(20)), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            // The tabs at the bottom, small.
            y += Theme.S(34);
            var labels = new[] { T.Get("nav.delta"), T.Get("box.Radar"), T.Get("nav.speedo") };
            var tw = Theme.S(84);
            var tabs = new RectangleF(0.5f, y, tw * labels.Length + Theme.S(8), Theme.S(40));
            Theme.Shadow(g, tabs, Theme.S(3));
            Theme.Fill(g, tabs, Theme.BarCorner, Theme.Mix(Theme.Surface, Theme.Bg, 0.3f), Theme.BorderStrong);
            for (var i = 0; i < labels.Length; i++)
            {
                var r = new RectangleF(tabs.Left + Theme.S(4) + i * tw, tabs.Top + Theme.S(4), tw - Theme.S(2), tabs.Height - Theme.S(8));
                if (i == 0) Theme.FillAccent(g, r, Theme.TabCorner);
                TextRenderer.DrawText(g, labels[i], i == 0 ? Theme.BodySemibold(8.5f) : Theme.Body(8.5f), Rectangle.Round(r), i == 0 ? Theme.OnAccent : Theme.Muted,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
