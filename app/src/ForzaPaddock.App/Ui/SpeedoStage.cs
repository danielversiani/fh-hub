using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.App.Speedo.Light;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Speedo.Light;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The top of the speedometer's page (2026-12-20, the owner: the mock-up's way of setting them "tá bem melhor"): the
    /// speedometer big, moving, on a road, and under it how near it is seen, the pause and the engine's speed by hand. It
    /// stays in place while the settings under it scroll.
    /// </summary>
    internal sealed class SpeedoHead : Surface
    {
        private readonly Segmented _zoom = new Segmented(new[] { ("near", T.Get("stage.near")), ("game", T.Get("stage.game")) });
        private readonly PillButton _play;
        private readonly SliderRow _rpm = new SliderRow(T.Get("stage.rpm"), 0, 100, 0.5f, v => v.ToString("0", T.Culture) + "%") { LabelShare = 0.12f };
        private readonly Row _bar = new Row { Gap = Theme.S(10) };
        private bool _following;

        public SpeedoHead(SpeedoPreview stage, PillButton use)
        {
            Stage = stage;
            Controls.Add(stage);
            Controls.Add(_bar);
            _bar.Add(_zoom);
            _play = _bar.Add(new PillButton(T.Get("stage.pause"), PillKind.Secondary, null, (s, e) => Pause(!Stage.Paused)));
            _bar.Add(_rpm, fill: true);
            _bar.Add(use);
            _zoom.SetQuietly(stage.InGame ? "game" : "near");
            _zoom.ValueChanged += (s, e) => Stage.InGame = _zoom.Value == "game";
            _rpm.ValueChanged += (s, e) =>
            {
                if (_following) return;
                Pause(true);
                Stage.Hold(_rpm.Value / 100f);
            };
            stage.RpmShown += share =>
            {
                _following = true;
                _rpm.SetQuietly(share * 100f);
                _following = false;
            };
        }

        public SpeedoPreview Stage { get; }

        private void Pause(bool paused)
        {
            if (Stage.Paused == paused) return;
            Stage.Paused = paused;
            _play.Set(T.Get(paused ? "stage.play" : "stage.pause"), paused ? PillKind.Primary : PillKind.Secondary);
            PerformLayout();
            _bar.PerformLayout();
        }

        private static int Side => Theme.S(24);

        /// <summary>How tall it is in a window with this room: the settings always keep more than half of it.</summary>
        public int HeightIn(Size room)
        {
            var w = Math.Max(1, room.Width - Side * 2);
            return StageHeight(w, room.Height) + Theme.S(10) + _bar.HeightFor(w) + Theme.S(10);
        }

        private static int StageHeight(int width, int room) =>
            Math.Max(Theme.S(170), Math.Min((int)(width * 0.42f), room < Theme.S(800) ? (int)(room * 0.36f) : (int)(room * 0.46f)));

        protected override void OnLayout(LayoutEventArgs e)
        {
            var w = Math.Max(1, ClientSize.Width - Side * 2);
            var bar = _bar.HeightFor(w);
            var stage = Math.Max(1, ClientSize.Height - bar - Theme.S(20));
            Stage.SetBounds(Side, 0, w, stage);
            _bar.SetBounds(Side, stage + Theme.S(10), w, bar);
        }
    }

    /// <summary>
    /// Cards of any height in as many columns as fit, each put in the shortest column: the groups of settings, some of
    /// three rows and some of sixteen, leave no holes.
    /// </summary>
    internal sealed class CardColumns : Surface, IMeasure
    {
        private readonly List<Card> _cards = new List<Card>();

        public int Gap { get; set; } = Theme.S(16);

        public int MinWidth { get; set; } = Theme.S(330);

        public int MaxColumns { get; set; } = 4;

        public Card Add(Card card)
        {
            _cards.Add(card);
            Controls.Add(card);
            PerformLayout();
            return card;
        }

        private int Place(int width, Action<Control, Rectangle>? put)
        {
            var n = Math.Max(1, Math.Min(Math.Min(MaxColumns, Math.Max(1, _cards.Count)), (width + Gap) / (MinWidth + Gap)));
            var one = (width - Gap * (n - 1)) / n;
            var tops = new int[n];
            foreach (var card in _cards)
            {
                var at = 0;
                for (var i = 1; i < n; i++) if (tops[i] < tops[at]) at = i;
                var h = card.HeightFor(one);
                put?.Invoke(card, new Rectangle(at * (one + Gap), tops[at], one, h));
                tops[at] += h + Gap;
            }
            return Math.Max(0, tops.Max() - Gap);
        }

        public int HeightFor(int width) => width <= 0 ? 0 : Place(width, null);

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (ClientSize.Width <= 0) return;
            Place(ClientSize.Width, (c, r) => c.Bounds = r);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CardGround.Shadows(e.Graphics, this);
        }
    }

    /// <summary>
    /// The settings of a speedometer of light, in the mock-up's four groups: the colours, the light and the 3D, the pieces
    /// and options of its model, and the situation they are for.
    /// </summary>
    internal sealed class LightCards
    {
        /// <summary>Ready-made pairs of colours (the mock-up's).</summary>
        private static readonly (string key, string c1, string c2)[] Pairs =
        {
            ("coral", "#F05C55", "#F5AD48"), ("sea", "#19C8FF", "#3DFFA8"), ("fire", "#FF9A2E", "#FF3D2E"), ("violet", "#7A5CFF", "#FF4FC3"), ("teal", "#35F0D0", "#35F0D0"),
            ("blue", "#3A7BFF", "#4FD2FF"), ("lime", "#B6FF3D", "#3DDC6A"), ("gold", "#FFC83D", "#FF8A1F"), ("white", "#F4F7FF", "#9FC4FF"),
        };

        private readonly Action<Action<LightSetup>> _edit;
        private readonly SpeedoPreview _stage;
        private readonly Swatches _pairs;
        private readonly Card _pieces;
        private readonly Stack _choices = new Stack { Gap = Theme.S(2) };
        private readonly Segmented _mode;
        private readonly CheckRow _apart;
        private readonly TextBlock _d3Note;
        private readonly List<Action<LightModel, LightLook>> _loaders = new List<Action<LightModel, LightLook>>();
        private int _built = -1;
        private bool _loading;
        private LightSetup? _setup;

        /// <param name="edit">Changes the design shown (a ready-made one is copied first).</param>
        /// <param name="place">Puts the speedometer's box where the model is meant to be.</param>
        public LightCards(CardColumns into, SpeedoPreview stage, Action<Action<LightSetup>> edit, Action place)
        {
            _edit = edit;
            _stage = stage;

            var colours = into.Add(new Card("", T.Get("light.colours")));
            _pairs = colours.Add(new Swatches(Pairs.Select(p => (p.c1 + p.c2, T.Get("light.pair." + p.key), ColorTranslator.FromHtml(p.c1), ColorTranslator.FromHtml(p.c2)))));
            _pairs.ValueChanged += (s, e) =>
            {
                if (_pairs.Value.Length != 14) return;
                Look(l =>
                {
                    l.c1 = _pairs.Value.Substring(0, 7);
                    l.c2 = _pairs.Value.Substring(7);
                }, reload: true);
            };
            _loaders.Add((m, l) => _pairs.SetQuietly((Or(l.c1, m.C1) + Or(l.c2, m.C2)).ToUpperInvariant()));
            Colour(colours, "light.c1", m => m.C1, l => l.c1, (l, v) => l.c1 = v);
            Colour(colours, "light.c2", m => m.C2, l => l.c2, (l, v) => l.c2 = v);
            Colour(colours, "light.hot", m => m.Hot, l => l.hot, (l, v) => l.hot = v);
            Colour(colours, "light.ink", m => m.Ink, l => l.ink, (l, v) => l.ink = v);
            colours.Add(new Row()).Add(new PillButton(T.Get("light.one"), PillKind.Secondary, null, (s, e) =>
            {
                if (_setup == null) return;
                var one = Or(_setup.For(_stage.Mode).c1, LightModel.Of(_setup.model).C1);
                Look(l => l.c2 = one, reload: true);
            }));

            var light = into.Add(new Card("", T.Get("light.light")));
            Slider(light, "light.glow", 0f, 180f, l => l.glow, (l, v) => l.glow = v);
            Slider(light, "light.shade", 0f, 140f, l => l.shade, (l, v) => l.shade = v);
            Slider(light, "light.opacity", 30f, 100f, l => l.opacity, (l, v) => l.opacity = v);
            Check(light, "light.d3", l => l.d3, (l, v) => l.d3 = v);
            _d3Note = light.Add(new TextBlock(T.Get("light.d3.note"), Theme.Body(9f), Theme.Muted));
            Check(light, "light.sway", l => l.sway, (l, v) => l.sway = v, l => l.d3);
            _loaders.Add((m, l) =>
            {
                if (light.Shown.Contains(_d3Note) == l.d3) return;
                light.Show(_d3Note, l.d3);
                // The card grows with the note.
                Sizing.Relayout(light);
            });

            _pieces = into.Add(new Card("", T.Get("light.pieces")));
            _pieces.Add(_choices);
            Check(_pieces, "light.mirror", l => l.mirror, (l, v) => l.mirror = v);
            // The ghost's marks (the owner, 2026-12-21) and the small texts' size (C7 of the 2026-12-21 sweep).
            Check(_pieces, "light.ghost", l => l.ghost, (l, v) => l.ghost = v);
            // The assist lights, one check each as on the classic speedometers (the owner, 2026-12-21).
            Check(_pieces, "light.tc", l => l.tc, (l, v) => l.tc = v);
            Check(_pieces, "light.abs", l => l.abs, (l, v) => l.abs = v);
            Check(_pieces, "light.stab", l => l.stab, (l, v) => l.stab = v);
            Slider(_pieces, "light.text", LightLook.MinText * 100f, LightLook.MaxText * 100f, l => l.text, (l, v) => l.text = v, 5f);
            _pieces.Add(new Row()).Add(new PillButton(T.Get("light.place"), PillKind.Secondary, Theme.Glyph.Grid, (s, e) => place()));
            _pieces.Add(new TextBlock(T.Get("light.place.note"), Theme.Body(9f), Theme.Muted));

            var when = into.Add(new Card("", T.Get("light.when")));
            _mode = when.Add(new Segmented(new[] { (nameof(LightMode.Free), T.Get("light.mode.free")), (nameof(LightMode.Road), T.Get("light.mode.road")), (nameof(LightMode.Dirt), T.Get("light.mode.dirt")) }));
            _mode.SetQuietly(_stage.Mode.ToString());
            _mode.ValueChanged += (s, e) =>
            {
                if (!Enum.TryParse(_mode.Value, out LightMode mode)) return;
                _stage.Mode = mode;
                Reload();
            };
            _apart = when.Add(new CheckRow(T.Get("light.apart")));
            _apart.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                _edit(x => x.Separate(_apart.Checked));
                Reload();
            };
            when.Add(new TextBlock(T.Get("light.apart.note"), Theme.Body(9f), Theme.Muted));
            when.Add(new Row()).Add(new PillButton(T.Get("light.reset"), PillKind.Secondary, Theme.Glyph.Undo, (s, e) =>
            {
                // Asked first, like every "Voltar ao padrão" (A10 of the 2026-12-21 sweep).
                if (!Dialogs.Confirm(_stage.FindForm(), T.Get("light.reset"), T.Get("look.reset.light.question"), T.Get("look.reset.yes"))) return;
                Look(l =>
                {
                    var fresh = new LightLook();
                    l.c1 = fresh.c1;
                    l.c2 = fresh.c2;
                    l.hot = fresh.hot;
                    l.ink = fresh.ink;
                    l.glow = fresh.glow;
                    l.shade = fresh.shade;
                    l.opacity = fresh.opacity;
                    l.d3 = fresh.d3;
                    l.sway = fresh.sway;
                    l.mirror = fresh.mirror;
                    l.ghost = fresh.ghost;
                    l.tc = fresh.tc;
                    l.abs = fresh.abs;
                    l.stab = fresh.stab;
                    l.text = fresh.text;
                    l.picks.Clear();
                }, reload: true);
            }));
            when.Add(Parts.Label(T.Get("stage.demo")));
            var car = when.Add(new ChoiceRow(T.Get("stage.car"), LightDemo.Cars.Select(c => (c.Key, T.Portuguese ? c.NamePt : c.NameEn))));
            car.SetQuietly(_stage.Car);
            car.ValueChanged += (s, e) => _stage.Car = car.Value;
            if (!SkiaHost.Ready) return;
            var scene = when.Add(new ChoiceRow(T.Get("stage.scene"), LightPainter.Scenes));
            scene.SetQuietly(_stage.Scene);
            scene.ValueChanged += (s, e) => _stage.Scene = scene.Value;
        }

        private static string Or(string own, string model) => own.Length > 0 ? own : model;

        /// <summary>Shows a design's settings, for the situation the stage shows.</summary>
        public void Load(LightSetup setup)
        {
            _setup = setup;
            Reload();
        }

        private void Reload()
        {
            if (_setup == null || !SkiaHost.Ready) return;
            _loading = true;
            var model = LightModel.Of(_setup.model);
            if (_built != model.Id) BuildChoices(model);
            var look = _setup.For(_stage.Mode);
            foreach (var load in _loaders) load(model, look);
            _apart.SetQuietly(_setup.separate);
            _loading = false;
            _stage.Invalidate();
        }

        private readonly List<Action<LightLook>> _choiceLoaders = new List<Action<LightLook>>();

        /// <summary>The fields and options are the model's own: made again when another model is shown.</summary>
        private void BuildChoices(LightModel model)
        {
            if (_built < 0) _loaders.Add((m, l) =>
            {
                foreach (var load in _choiceLoaders) load(l);
            });
            _built = model.Id;
            _choices.Clear();
            _choiceLoaders.Clear();
            foreach (var choice in model.Choices)
            {
                var c = choice;
                var row = _choices.Add(new ChoiceRow(c.Name, c.Values) { LabelShare = 0.4f, Help = ChoiceHelp(c) });
                row.ValueChanged += (s, e) =>
                {
                    if (!_loading) Look(l => l.SetPick(c.Key, row.Value == c.Own ? null : row.Value));
                };
                _choiceLoaders.Add(l => row.SetQuietly(l.Pick(c.Key) is string own && c.Has(own) ? own : c.Own));
            }
            Sizing.Relayout(_pieces);
        }

        /// <summary>The "i" of a model's choice: its own when it has one, else the one for a field or for an option.</summary>
        private static string ChoiceHelp(LightChoice c)
        {
            var own = T.Help("light.pick." + c.Key);
            return own.Length > 0 ? own : T.Help(c.IsField ? "light.field" : "light.option");
        }

        private void Look(Action<LightLook> change, bool reload = false)
        {
            if (_loading) return;
            _edit(x => x.Change(_stage.Mode, change));
            if (reload) Reload();
        }

        private void Colour(Card card, string key, Func<LightModel, string> model, Func<LightLook, string> get, Action<LightLook, string> set)
        {
            var row = card.Add(new ColourRow(T.Get(key)) { Help = T.Help(key) });
            row.ColourChanged += (s, e) => Look(l => set(l, "#" + (row.Colour.ToArgb() & 0xFFFFFF).ToString("X6")), reload: true);
            _loaders.Add((m, l) => row.SetQuietly(ColorTranslator.FromHtml(Or(get(l), model(m)))));
        }

        private void Slider(Card card, string key, float min, float max, Func<LightLook, float> get, Action<LightLook, float> set, float step = 1f)
        {
            var row = card.Add(new SliderRow(T.Get(key), min, max, step, v => v.ToString("0", T.Culture) + "%") { Help = T.Help(key) });
            row.ValueChanged += (s, e) => Look(l => set(l, row.Value / 100f));
            _loaders.Add((m, l) => row.SetQuietly(get(l) * 100f));
        }

        private void Check(Card card, string key, Func<LightLook, bool> get, Action<LightLook, bool> set, Func<LightLook, bool>? applies = null)
        {
            var row = card.Add(new CheckRow(T.Get(key)) { Help = T.Help(key) });
            row.CheckedChanged += (s, e) => Look(l => set(l, row.Checked), reload: true);
            _loaders.Add((m, l) =>
            {
                row.SetQuietly(get(l));
                if (applies != null) row.Enabled = applies(l);
            });
        }
    }

    /// <summary>The road behind the speedometer on the stage, and where the speedometer goes on it.</summary>
    internal static class StageLayout
    {
        /// <summary>The width over the height of the screen the game is on.</summary>
        public static float ScreenShape
        {
            get
            {
                var b = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 16, 9);
                return b.Height > 0 ? b.Width / (float)b.Height : 16f / 9f;
            }
        }

        /// <summary>
        /// Where the speedometer is drawn, and the whole screen of the game behind it: with the game's screen as wide as the
        /// stage, or near, with the same piece of road behind it.
        /// </summary>
        /// <param name="room">The stage's size.</param>
        /// <param name="centre">The speedometer's centre, in shares of the screen.</param>
        /// <param name="width">Its width, in shares of the screen.</param>
        /// <param name="aspect">Its height over its width.</param>
        public static (RectangleF box, RectangleF screen) Of(SizeF room, PointF centre, float width, float aspect, bool inGame, float top)
        {
            var shape = ScreenShape;
            width = Math.Max(0.05f, width);
            if (inGame)
            {
                var w = Math.Max(room.Width, room.Height * shape);
                var h = w / shape;
                // The bottom of the screen shows: what is cut off is the sky.
                float x = (room.Width - w) / 2f, y = room.Height - h;
                var bw = w * width;
                return (new RectangleF(x + centre.X * w - bw / 2f, y + centre.Y * h - bw * aspect / 2f, bw, bw * aspect), new RectangleF(x, y, w, h));
            }
            var free = new RectangleF(room.Width * 0.03f, top + room.Height * 0.03f, room.Width * 0.94f, room.Height * 0.94f - top);
            var near = Math.Min(free.Width, free.Height / aspect);
            var box = new RectangleF(free.X + (free.Width - near) / 2f, free.Y + (free.Height - near * aspect) / 2f, near, near * aspect);
            var sw = near / width;
            var sh = sw / shape;
            // The road covers the whole stage.
            if (sh < room.Height)
            {
                sh = room.Height;
                sw = sh * shape;
            }
            if (sw < room.Width)
            {
                sw = room.Width;
                sh = sw / shape;
            }
            var sx = Math.Min(0f, Math.Max(room.Width - sw, room.Width / 2f - centre.X * sw));
            var sy = Math.Min(0f, Math.Max(room.Height - sh, room.Height / 2f - centre.Y * sh));
            return (box, new RectangleF(sx, sy, sw, sh));
        }
    }
}
