using System;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.HologramInk;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Speedometer 5, the holographic panel (2026-12-20): two glass dials and a map of light between them, held together by
    /// a single thread. It is the widest of the models, so everything that stands still is painted once and each picture adds
    /// only what moves. What the dials show is in <see cref="HologramDials"/>, the map in <see cref="HologramMap"/>.
    /// </summary>
    internal sealed class HologramModel : LightModel
    {
        private const string Face = "Barlow Condensed";
        private static readonly SKColor White = SKColors.White, Amber = Kit.Hex("#ffb02e");
        // The floors, for the 3D.
        private const double ZRing = -1, ZNumbers = -.8, ZThread = -.5, ZDisc = -.4, ZPanel = -.4, ZValue = -.32, ZGlass = .6;

        public override int Id => 5;
        public override string Name => Kit.Say("Painel holográfico", "Holographic panel");
        public override double W => Wide;
        public override double H => High;
        public override (double x, double y, double w) Place => (.5, .826, .46);
        public override (double light, double front) Bloom => (.5, .3);
        public override string C1 => "#9db9ff";
        public override string C2 => "#ffae57";

        // ---- Choices ----

        private static readonly (string, string, string)[] SideValues =
        {
            ("velocimetro", "Velocímetro", "Speedometer"), ("contagiros", "Conta-giros com a marcha", "Rev counter with the gear"),
            ("radar", "Radar do fantasma", "Ghost radar"), ("minimapa", "Minimapa", "Minimap"), ("delta", "Delta", "Delta"), ("forcag", "Força G", "G-force"),
            ("marcha", "Marcha", "Gear"), ("giro", "Giro em número", "RPM number"), ("turbo", "Turbo", "Boost"), ("potencia", "Potência", "Power"),
            ("drift", "Ângulo de drift", "Drift angle"), ("inclinacao", "Inclinação da pista", "Road tilt"), ("pedais", "Freio e acelerador", "Brake and throttle"),
            ("volta", "Tempo da volta", "Lap time"), ("vazio", "Nada", "Nothing"),
        };

        private static readonly (string, string, string)[] ArcValues =
        {
            ("turbo", "Turbo", "Boost"), ("forcag", "Força G para os lados", "Sideways G-force"), ("pedais", "Freio e acelerador", "Brake and throttle"),
            ("potencia", "Potência", "Power"), ("nada", "Nada", "Nothing"),
        };

        private static readonly LightChoice[] Own =
        {
            new LightChoice("meio", "Painel do meio", "Middle panel", "minimapa"),
            new LightChoice("esquerda", "Mostrador da esquerda", "Left dial", "velocimetro", SideValues),
            new LightChoice("direita", "Mostrador da direita", "Right dial", "contagiros", SideValues),
            new LightChoice("arcoEsquerda", "Arco de baixo, esquerda", "Lower arc, left", "pedais", ArcValues),
            new LightChoice("arcoDireita", "Arco de baixo, direita", "Lower arc, right", "turbo", ArcValues),
            new LightChoice("arranjo", "Arranjo", "Layout", "juntos", ("juntos", "Juntos", "Close together"), ("afastados", "Afastados, meio mais leve", "Apart, lighter middle")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Flashing"), ("fixo", "Aceso, sem piscar", "Steady light")),
        };

        public override LightChoice[] Choices => Own;

        // ---- The picture being drawn ----

        private readonly HologramDials _dials = new HologramDials();
        private readonly HologramDial[] _dial = { new HologramDial(), new HologramDial() };
        private readonly HologramArc[] _low = { new HologramArc(), new HologramArc() };
        private readonly bool[] _has = new bool[2];
        private readonly HologramMap _map = new HologramMap();
        private LightState _t = new LightState();
        private LightInk _o = new LightInk();
        private LightLayer _layer;
        /// <summary>The layer's transform before any depth: what the kept pictures are painted with.</summary>
        private SKMatrix _base;
        /// <summary>From the middle to each dial, and whether the dials stand apart.</summary>
        private double _dx;
        private bool _apart;
        /// <summary>The red is too close to one of the player's colours to be told from it.</summary>
        private bool _clash;
        /// <summary>The shift cue's colour: the red zone's, or white when that would be lost among the player's colours.</summary>
        private SKColor _warn;
        private double _pulse;

        public override void Draw(LightLayer layer, Ctx c, LightState t, LightInk o)
        {
            t = Checked(t);
            _t = t;
            _o = o;
            _layer = layer;
            _base = c.GetTransform();
            _apart = o["arranjo"] == "afastados";
            _dx = _apart ? 522 : 455;
            _clash = Near(o.Hot, o.C1) || Near(o.Hot, o.C2);
            _warn = _clash ? White : o.Hot;
            _spot = new Spot(_base, c.Target, _apart);
            _glass.Set(_base, o, _dx, _apart, _clash);
            // Four times a second, and it never goes dark altogether.
            _pulse = t.ShiftNow && o["troca"] != "fixo" && Math.Floor(t.Time * 8) % 2 != 0 ? .4 : 1;
            // Each place shows what the player put in it, also without a lap (the owner, 2026-12-21: the delta gave its place
            // to the boost outside a race); a lap's dial then shows its empty mark.
            _has[0] = _dials.Fill(_dial[0], o["esquerda"], t, o);
            _has[1] = _dials.Fill(_dial[1], o["direita"], t, o);
            _low[0].Fill(o["arcoEsquerda"], t, o);
            _low[1].Fill(o["arcoDireita"], t, o);
            var middle = o["meio"];
            if (layer == LightLayer.Back) Back(c, middle != "vazio");
            else if (layer == LightLayer.Light) Lights(c, middle);
            else Front(c);
        }

        private static bool Good(double v) => !double.IsNaN(v) && Math.Abs(v) < 1e7;
        private static double Fix(double v) => Good(v) ? v : 0;

        /// <summary>The same moment with numbers that can be drawn (before the game sends a car there are none).</summary>
        private static LightState Checked(LightState t)
        {
            if (t.MaxRpm > 0 && t.Red > 0 && t.Red <= t.MaxRpm && t.PowerMax > 0 && Good(t.MaxRpm) && Good(t.PowerMax) && Good(t.Rpm) && Good(t.Speed) && Good(t.Power) && Good(t.Boost) &&
                Good(t.BoostMax) && Good(t.Shift) && Good(t.Thr) && Good(t.Brk) && Good(t.Gx) && Good(t.Gz) && Good(t.Drift) && Good(t.Bank) && Good(t.Pitch) && Good(t.Prog) && Good(t.Time) &&
                Good(t.Delta ?? 0) && Good(t.LapTime ?? 0) && (t.Ghost == null || Good(t.Ghost.Prog))) return t;
            t = t.Clone();
            if (!(t.MaxRpm > 0) || !Good(t.MaxRpm))
            {
                t.MaxRpm = 8000;
                t.Red = 7200;
                t.Rpm = t.Shift = 0;
                t.ShiftNow = false;
            }
            if (!(t.Red > 0 && t.Red <= t.MaxRpm)) t.Red = t.MaxRpm;
            t.Rpm = Fix(t.Rpm);
            t.Speed = Fix(t.Speed);
            t.Power = Fix(t.Power);
            t.Boost = Fix(t.Boost);
            t.BoostMax = Fix(t.BoostMax);
            t.Shift = Fix(t.Shift);
            t.Thr = Fix(t.Thr);
            t.Brk = Fix(t.Brk);
            t.Gx = Fix(t.Gx);
            t.Gz = Fix(t.Gz);
            t.Drift = Fix(t.Drift);
            t.Bank = Fix(t.Bank);
            t.Pitch = Fix(t.Pitch);
            t.Prog = Fix(t.Prog);
            t.Time = Fix(t.Time);
            if (!(t.PowerMax > 0) || !Good(t.PowerMax)) t.PowerMax = Math.Max(1, t.Power);
            if (!Good(t.Delta ?? 0)) t.Delta = null;
            if (!Good(t.LapTime ?? 0)) t.LapTime = null;
            if (t.Ghost != null && !Good(t.Ghost.Prog)) t.Ghost = null;
            return t;
        }

        // ---- Small help ----

        private double Middle(int i) => Cx + (i == 0 ? -_dx : _dx);

        // ---- Depth ----

        /// <summary>
        /// Starts drawing something that should look like it stands on another floor than its layer's (only matters in 3D).
        /// The dials (side -1 or 1) set their floors further apart. Ends with Restore.
        /// </summary>
        private void Enter(Ctx c, double z, int side = 0)
        {
            c.Save();
            if (!_o.D3) return;
            double floor = (int)_layer - 1, z0 = 1 + floor * .022, size = (1 + z * .022) / z0, sway = _o.Sway ? 1 : 0, d = z - floor;
            double gx = Kit.Clamp(_t.Gx, -3, 3), gz = Kit.Clamp(_t.Gz, -3, 3);
            c.Translate(Cx - (side * 3 * z + sway * Wide * gx * .006 * d) / z0, High / 2 + (High * (-.012 + sway * gz * .010) * d - (side != 0 ? 3 * z : 0)) / z0);
            c.Scale(size, size);
            c.Translate(-Cx, -High / 2);
        }

        private static int Side(int i) => i == 0 ? -1 : 1;

        /// <summary>The same for dial i, with its middle at zero.</summary>
        private void EnterDial(Ctx c, double z, int i)
        {
            Enter(c, z, Side(i));
            c.Translate(Middle(i), Cy);
        }

        // ---- Kept pictures ----

        /// <summary>Where a kept thing belongs: the layer's size and units, and the dials' places.</summary>
        private readonly struct Spot : IEquatable<Spot>
        {
            private readonly SKMatrix _start;
            private readonly bool _apart;
            public readonly int Width, Height;

            public Spot(SKMatrix start, Layer layer, bool apart)
            {
                _start = start;
                _apart = apart;
                Width = layer.Width;
                Height = layer.Height;
            }

            public bool Equals(Spot o) => Width == o.Width && Height == o.Height && _apart == o._apart && _start.Equals(o._start);
            public override bool Equals(object? o) => o is Spot s && Equals(s);
            public override int GetHashCode() => Width * 397 ^ Height;
        }

        private Spot _spot;
        private readonly HologramGlass _glass = new HologramGlass();
        private readonly HologramKept<(Spot, (bool, bool), (SKColor, SKColor, SKColor), double, (string, double?, HologramScale), (string, double?, HologramScale)), Layer> _backs =
            new HologramKept<(Spot, (bool, bool), (SKColor, SKColor, SKColor), double, (string, double?, HologramScale), (string, double?, HologramScale)), Layer>(5);
        private readonly HologramKept<(Spot, int, SKColor, double, string), Layer> _discs = new HologramKept<(Spot, int, SKColor, double, string), Layer>(10);
        private readonly HologramKept<(Spot, int, SKColor, HologramGlow), Layer> _glows = new HologramKept<(Spot, int, SKColor, HologramGlow), Layer>(32);
        private readonly HologramKept<(Spot, int), Layer> _masks = new HologramKept<(Spot, int), Layer>(8);

        /// <summary>The whole pixels around dial i, as far as r from its middle, in the layer without depth.</summary>
        private SKRectI Around(int i, double r)
        {
            double x = Middle(i) * _base.ScaleX + _base.TransX, y = Cy * _base.ScaleY + _base.TransY;
            // Two pixels more, for what reads between them.
            return new SKRectI((int)Math.Floor(x - r * _base.ScaleX) - 2, (int)Math.Floor(y - r * _base.ScaleY) - 2, (int)Math.Ceiling(x + r * _base.ScaleX) + 2,
                               (int)Math.Ceiling(y + r * _base.ScaleY) + 2);
        }

        /// <summary>The middle of dial i, in pixels of the layer without depth.</summary>
        private SKPoint Centre(int i) => new SKPoint((float)(Middle(i) * _base.ScaleX + _base.TransX), (float)(Cy * _base.ScaleY + _base.TransY));

        /// <summary>A kept picture's drawing side, in the model's units: the box was cut from the layer. Ends with Restore.</summary>
        private Ctx Into(Layer layer, SKRectI box)
        {
            var g = layer.C;
            g.Save();
            g.SetTransform(_base.ScaleX, 0, 0, _base.ScaleY, _base.TransX - box.Left, _base.TransY - box.Top);
            return g;
        }

        // ---- Back: the panel, the glass rings and the discs ----

        private (string, double?, HologramScale) Look(int i) => _has[i] ? (_dial[i].Id, _dial[i].Red, _dial[i].Scale) : ("", null, HologramScale.None);

        private void Back(Ctx c, bool panel)
        {
            var o = _o;
            var key = (_spot, (o.D3, panel), (o.C1, o.C2, o.Hot), o.Shade, Look(0), Look(1));
            if (!_backs.Find(key, out var still))
            {
                still = _backs.Add(key, new Layer(_spot.Width, _spot.Height));
                var g = still.C;
                g.Save();
                g.SetTransform(_base);
                if (panel) _glass.Panel(g);
                for (var i = 0; i < 2; i++)
                {
                    if (!_has[i]) continue;
                    EnterDial(g, ZRing, i);
                    _glass.Plate(g, _dial[i]);
                    g.Restore();
                    // Without depth the discs never move: they go in the same picture.
                    if (o.D3) continue;
                    EnterDial(g, ZDisc, i);
                    _glass.Disc(g, _dial[i]);
                    g.Restore();
                }
                g.Restore();
            }
            // The layer is still empty: copied, not blended.
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.Composite = "copy";
            c.DrawImage(still, 0, 0);
            c.Restore();
            if (!o.D3) return;
            for (var i = 0; i < 2; i++)
                if (_has[i]) Shadow(c, i);
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i] || _dial[i].Open) continue;
                var box = Around(i, RDisc + 2);
                if (!_discs.Find((_spot, i, o.C1, o.Shade, _dial[i].Id), out var disc))
                {
                    disc = _discs.Add((_spot, i, o.C1, o.Shade, _dial[i].Id), new Layer(box.Width, box.Height));
                    var g = Into(disc, box);
                    g.Translate(Middle(i), Cy);
                    _glass.Disc(g, _dial[i]);
                    g.Restore();
                }
                Enter(c, ZDisc, Side(i));
                c.DrawImage(disc, (box.Left - _base.TransX) / _base.ScaleX, (box.Top - _base.TransY) / _base.ScaleY, box.Width / (double)_base.ScaleX, box.Height / (double)_base.ScaleY);
                c.Restore();
            }
        }

        /// <summary>The light above casts the thread's shadow on the glass ring.</summary>
        private void Shadow(Ctx c, int i)
        {
            var d = _dial[i];
            var dark = Black(.16 * _glass.Dim);
            EnterDial(c, ZRing, i);
            c.Translate(0, 7);
            for (var k = 0; k < d.Count; k++)
            {
                double a = Angle(d.Runs[k].From), b = Angle(d.Runs[k].To);
                var soft = Along(c, a, b, (0, Black(0)), (.15, dark), (.92, dark), (1, Black(0)));
                for (var w = 15; w > 0; w -= 5) Curve(c, RThread - 3, a, b, w, soft);
            }
            c.Restore();
        }

        // ---- Light ----

        private void Lights(Ctx c, string middle)
        {
            for (var i = 0; i < 2; i++)
                if (_has[i] && _dial[i].Count > 0) Segments(c, i);
            if (middle != "vazio")
            {
                Enter(c, ZPanel);
                if (middle == "minimapa") PanelMap(c);
                else Kit.Piece(c, middle, Cx - 190, Cy - Lift + 10, 380, Lift * 2 - 36, _t, _o.With(Face), "s5m");
                c.Restore();
            }
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i] || !_dial[i].Map) continue;
                Enter(c, ZPanel, Side(i));
                RoundMap(c, i);
                c.Restore();
            }
            Still(c, Part.Rails);
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i]) continue;
                var d = _dial[i];
                if (d.Art != HologramArt.None)
                {
                    EnterDial(c, ZDisc, i);
                    if (d.Art == HologramArt.Target) TargetLight(c);
                    else HorizonLight(c);
                    c.Restore();
                }
                EnterDial(c, ZThread, i);
                Threads(c, i);
                if (d.Piece != null) Kit.Piece(c, d.Piece, -118, -118, 236, 236, _t, _o.With(Face), i == 0 ? "s50" : "s51");
                c.Restore();
            }
            Still(c, Part.Link);
            Enter(c, ZGlass);
            if (_o.Tc(_t) || _o.Abs(_t) || _o.Stab(_t))
            {
                // The thread makes room for the assists.
                c.Save();
                c.Composite = "destination-out";
                c.FillStyle = c.CreateLinearGradient(0, Cy + Lift - 48, 0, Cy + Lift - 20).Add(0, Black(0)).Add(1, SKColors.Black);
                c.FillRect(Cx - 142, Cy + Lift - 48, 284, 70);
                c.Restore();
            }
            ShiftLight(c);
            c.Restore();
            Still(c, Part.Glass);
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i]) continue;
                EnterDial(c, ZGlass, i);
                Reflections(c, i);
                c.Restore();
            }
        }

        // ---- Light that stands still ----

        private enum Part { Rails, Link, Glass }

        private readonly HologramKept<(Spot, Part, (SKColor, SKColor, SKColor), (string, double?, HologramScale), (string, double?, HologramScale), (bool, bool, bool, bool)), HologramPixels> _stills =
            new HologramKept<(Spot, Part, (SKColor, SKColor, SKColor), (string, double?, HologramScale), (string, double?, HologramScale), (bool, bool, bool, bool)), HologramPixels>(18);
        private Layer? _page;

        /// <summary>A part that only changes with the player's choices or the car. In 3D its floors slide, so it is drawn each time.</summary>
        private void Still(Ctx c, Part part)
        {
            if (_o.D3)
            {
                Paint(c, part);
                return;
            }
            var key = (_spot, part, (_o.C1, _o.C2, _o.Hot), Look(0), Look(1), (_low[0].Shown, _low[0].Mid, _low[1].Shown, _low[1].Mid));
            if (!_stills.Find(key, out var pixels))
            {
                var g = Page();
                Paint(g, part);
                g.Restore();
                pixels = _stills.Add(key, new HologramPixels(_page!));
            }
            pixels.Put(c.Target);
        }

        /// <summary>An empty picture the size of the layer, to take a shape's pixels from. Ends with Restore.</summary>
        private Ctx Page()
        {
            if (_page == null) _page = new Layer(_spot.Width, _spot.Height);
            else if (!_page.Fit(_spot.Width, _spot.Height)) _page.Wipe();
            var g = _page.C;
            g.Save();
            g.SetTransform(_base);
            return g;
        }

        private void Paint(Ctx c, Part part)
        {
            if (part == Part.Link)
            {
                Enter(c, ZGlass);
                Link(c);
                c.Restore();
                return;
            }
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i]) continue;
                if (part == Part.Glass)
                {
                    EnterDial(c, ZGlass, i);
                    FrontGlass(c);
                    c.Restore();
                    if (_o.D3) Thickness(c, i);
                    continue;
                }
                if (!_dial[i].Open)
                {
                    EnterDial(c, ZDisc, i);
                    DiscEdge(c, i);
                    c.Restore();
                }
                EnterDial(c, ZThread, i);
                Rails(c, _dial[i], _low[i]);
                c.Restore();
            }
        }

        /// <summary>The disc's edge shines only on the panel's side.</summary>
        private void DiscEdge(Ctx c, int i)
        {
            var a = (i == 0 ? .28 : .72) * Math.PI;
            SKColor edge = Kit.Rgba(Lite(_o.C1, .45), .95), side = Kit.Rgba(_o.C1, .4), dark = Kit.Rgba(_o.C1, .08);
            Curve(c, RDisc, 0, Tau, 1.6, Along(c, a, a + Tau, (0, edge), (.17, side), (.36, dark), (.64, dark), (.83, side), (1, edge)));
        }

        /// <summary>What the threads of light run on: the dial's scale with its red stretch, and the short arc below.</summary>
        private void Rails(Ctx c, HologramDial d, HologramArc low)
        {
            var o = _o;
            var red = d.Red ?? 1;
            if (d.Open)
            {
                SKColor top = Kit.Rgba(Lite(o.C1, .4), .95), side = Kit.Rgba(o.C1, .5);
                Curve(c, RThread, 0, Tau, 1.6, Along(c, Math.PI / 2, Math.PI / 2 + Tau, (0, top), (.28, side), (.5, Kit.Rgba(Lite(o.C1, .3), .7)), (.72, side), (1, top)));
            }
            else
            {
                Curve(c, RThread, Start, Angle(red), 1.3, Kit.Rgba(Lite(o.C1, .15), .3));
                if (red < 1) Curve(c, RThread, Angle(red), Angle(1), 3.2, _clash ? White : Kit.Rgba(o.Hot, .8));
                if (red < 1 && _clash)
                {
                    c.BeginPath();
                    Radial(c, Angle(red), RIn, RThread + 1.6);
                    c.Stroke();
                }
            }
            if (!low.Shown) return;
            Curve(c, RThread, LowFrom, LowTo, 1.4, Kit.Rgba(Lite(o.C1, .2), .42));
            if (!low.Mid) return;
            c.LineWidth = 2;
            c.StrokeStyle = Kit.Rgba(Lite(o.C1, .35), .8);
            c.BeginPath();
            Radial(c, LowAngle(.5), RThread - 6, RThread + 6);
            c.Stroke();
        }

        private void FrontGlass(Ctx c)
        {
            SKColor low = Kit.Rgba(Lite(_o.C1, .4), .75), side = Kit.Rgba(_o.C1, .32);
            Curve(c, RGlass, 0, Tau, 1.5, Along(c, Math.PI / 2, Math.PI / 2 + Tau, (0, low), (.22, side), (.5, Kit.Rgba(_o.C1, .2)), (.78, side), (1, low)));
        }

        /// <summary>In 3D the front glass has a thickness, and a short reflection at its top.</summary>
        private void Thickness(Ctx c, int i)
        {
            EnterDial(c, ZGlass - .22, i);
            var edge = Lite(_o.C1, .5);
            var a = i == 0 ? -2.5 : -2.15;
            Curve(c, RGlass - 1, 0, Tau, 1, Kit.Rgba(edge, .2));
            Curve(c, RGlass - 4, a, a + 1.5, 3, Along(c, a, a + 1.5, (0, Kit.Rgba(edge, 0)), (.5, Kit.Rgba(edge, .34)), (1, Kit.Rgba(edge, 0))));
            c.Restore();
        }

        // ---- The light in the rings ----

        private SKColor Heat(HologramDial d, in HologramRun run) => d.Alarm ? _warn : run.Tint ?? (run.To >= (d.Red ?? 2) ? _o.Hot : _o.C2);

        /// <summary>The light inside the ring's glass, painted once and then only turned until it points at the value.</summary>
        private void Segments(Ctx c, int i)
        {
            var d = _dial[i];
            // The large area hardly flashes: the threads do that.
            var alpha = _pulse < 1 ? .85 : 1;
            EnterDial(c, ZRing, i);
            for (var k = 0; k < d.Count; k++)
            {
                ref readonly var run = ref d.Runs[k];
                double a = Angle(run.From), b = Angle(run.To), from = Math.Min(a, b), to = Math.Max(a, b);
                if (to - from < .004) continue;
                if (d.Alarm)
                {
                    Pour(c, i, Heat(d, run), HologramGlow.Full, from, to, 0, false, alpha);
                    continue;
                }
                Pour(c, i, run.Tint ?? _o.C1, HologramGlow.Cold, from, to, 0, false, alpha);
                // Only the stretch near the value is hot: the rest of that picture is empty.
                if (b > a) Pour(c, i, Heat(d, run), HologramGlow.Hot, Math.Max(a, b - Ray), b, b, false, alpha);
                else Pour(c, i, Heat(d, run), HologramGlow.Hot, b, Math.Min(a, b + Ray), b, true, alpha);
            }
            if (_o.D3) HologramGlass.Carve(c, d);
            c.Restore();
        }

        private readonly SKPath _sector = new SKPath();
        private readonly SKPaint _pour = new SKPaint();

        /// <summary>Circles (their radius and width) and the rings of the segments (with their scale), as pixels.</summary>
        private readonly HologramKept<(Spot, int, double, double, HologramScale?), HologramPixels> _shapes = new HologramKept<(Spot, int, double, double, HologramScale?), HologramPixels>(80);
        private readonly HologramKept<(Spot, int, SKColor, HologramGlow, HologramScale), HologramPixels> _lit =
            new HologramKept<(Spot, int, SKColor, HologramGlow, HologramScale), HologramPixels>(24);
        private readonly HologramKept<(Spot, int, SKColor), uint[]> _unrolled = new HologramKept<(Spot, int, SKColor), uint[]>(16);

        /// <summary>The ring's light, as a picture of its own.</summary>
        private Layer Light(int i, SKColor colour, HologramGlow glow, SKRectI box)
        {
            if (_glows.Find((_spot, i, colour, glow), out var light)) return light;
            light = _glows.Add((_spot, i, colour, glow), new Layer(box.Width, box.Height));
            var g = Into(light, box);
            g.Translate(Middle(i), Cy);
            _glass.PaintGlow(g, colour, glow);
            g.Restore();
            return light;
        }

        /// <summary>The light of the whole ring, cut by the spaces between the segments, as pixels.</summary>
        private HologramPixels Lit(int i, SKColor colour, HologramGlow glow, SKRectI box)
        {
            var key = (_spot, i, colour, glow, _dial[i].Scale);
            if (_lit.Find(key, out var lit)) return lit;
            var light = Light(i, colour, glow, box);
            var g = Page();
            g.Save();
            g.SetTransform(1, 0, 0, 1, 0, 0);
            g.DrawImage(light, box.Left, box.Top);
            g.Restore();
            g.Translate(Middle(i), Cy);
            HologramGlass.Carve(g, _dial[i]);
            g.Restore();
            return _lit.Add(key, new HologramPixels(_page!, Centre(i)));
        }

        /// <summary>The light near the value, unrolled so it can be laid anywhere on the ring.</summary>
        private uint[] Unrolled(int i, SKColor colour, SKRectI box)
        {
            if (_unrolled.Find((_spot, i, colour), out var hot)) return hot;
            var centre = Centre(i);
            centre.Offset(-box.Left, -box.Top);
            return _unrolled.Add((_spot, i, colour), HologramPixels.Unroll(Light(i, colour, HologramGlow.Hot, box), centre, RWarm * _base.ScaleX, ROut * _base.ScaleX, Ray));
        }

        /// <summary>The ring itself, from the heat's end to the outer edge, cut by the spaces between the segments.</summary>
        private HologramPixels Segmented(int i)
        {
            var key = (_spot, i, 0, 0, _dial[i].Scale);
            if (_shapes.Find(key, out var ring)) return ring;
            var g = Page();
            g.Translate(Middle(i), Cy);
            g.FillStyle = White;
            Ring(g, ROut, RWarm, 0, Tau);
            g.Fill();
            HologramGlass.Carve(g, _dial[i]);
            g.Restore();
            return _shapes.Add(key, new HologramPixels(_page!, Centre(i)).Measure(Centre(i), RWarm * _base.ScaleX, ROut * _base.ScaleX));
        }

        /// <summary>Fills a stretch of the ring with its light, turned and perhaps flipped.</summary>
        private void Pour(Ctx c, int i, SKColor colour, HologramGlow glow, double from, double to, double turn, bool flip, double alpha)
        {
            var box = Around(i, ROut);
            if (_o.D3)
            {
                PourDeep(c, i, Light(i, colour, glow, box), box, from, to, turn, flip, alpha);
                return;
            }
            var radius = (ROut + RWarm) / 2 * _base.ScaleX;
            if (glow == HologramGlow.Hot)
            {
                Segmented(i).PutTurned(c.Target, from, to, radius, Unrolled(i, colour, box), turn, Ray, alpha);
                return;
            }
            if (_dial[i].Red != null && !_lit.Find((_spot, i, colour, glow, _dial[i].Scale), out _))
            {
                // The red zone's light and the shift cue's are painted now, with the rest: never in the middle of a gear.
                Unrolled(i, _o.Hot, box);
                Lit(i, _warn, HologramGlow.Full, box);
            }
            Lit(i, colour, glow, box).PutStretch(c.Target, from, to, radius, alpha);
        }

        private void PourDeep(Ctx c, int i, Layer light, SKRectI box, double from, double to, double turn, bool flip, double alpha)
        {
            // One fill with the picture as its colour: cutting the layer to the stretch and laying the whole picture on it costs several times more.
            _sector.Rewind();
            Ctx.AddArc(_sector, 0, 0, ROut, ROut, from, to, false);
            Ctx.AddArc(_sector, 0, 0, RWarm, RWarm, to, from, true);
            _sector.Close();
            // From the picture's pixels to the dial's units.
            var m = new SKMatrix(1 / _base.ScaleX, 0, (float)((box.Left - _base.TransX) / _base.ScaleX - Middle(i)),
                0, 1 / _base.ScaleY, (float)((box.Top - _base.TransY) / _base.ScaleY - Cy), 0, 0, 1);
            if (flip) m = SKMatrix.Concat(SKMatrix.CreateScale(1, -1), m);
            if (turn != 0) m = SKMatrix.Concat(SKMatrix.CreateRotation((float)turn), m);
            using (var look = light.Look())
            using (var shader = look.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear), m))
            {
                _pour.Reset();
                _pour.IsAntialias = true;
                _pour.Shader = shader;
                _pour.Color = Black(alpha);
                c.G.DrawPath(_sector, _pour);
                _pour.Shader = null;
            }
        }

        // ---- The threads of light ----

        private readonly uint[] _table = new uint[512];

        /// <summary>The pixels of a whole circle around dial i.</summary>
        private HologramPixels Shape(int i, double r, double width)
        {
            var key = (_spot, i, r, width, (HologramScale?)null);
            if (_shapes.Find(key, out var shape)) return shape;
            var g = Page();
            g.Translate(Middle(i), Cy);
            Curve(g, r, 0, Tau, width, White);
            g.Restore();
            return _shapes.Add(key, new HologramPixels(_page!, Centre(i)));
        }

        /// <summary>A stretch of a thread around dial i, its colours running from angle a to angle b.</summary>
        private void Trail(Ctx c, int i, double r, double a, double b, double width, params (double p, SKColor colour)[] stops)
        {
            if (_o.D3) Curve(c, r, a, b, width, Along(c, a, b, stops));
            else Shape(i, r, width).PutAlong(c.Target, a, b, r * _base.ScaleX, HologramPixels.Table(_table, 0, _table.Length, 0, 1, stops));
        }

        private void Threads(Ctx c, int i)
        {
            var o = _o;
            var d = _dial[i];
            for (var n = 0; n < d.Count; n++)
            {
                ref readonly var run = ref d.Runs[n];
                double a = Angle(run.From), b = Angle(run.To), length = Math.Abs(b - a), x = Math.Cos(b) * RThread, y = Math.Sin(b) * RThread;
                SKColor hot = Heat(d, run), cold = run.Tint ?? o.C1;
                if (length < .004)
                {
                    if (d.Count < 2) Spark(c, x, y, Lite(cold, .3), Ball);
                    continue;
                }
                double near = Kit.Clamp(1 - .8 / length), end = Math.Max(0, 1 - .035 / length);
                for (var pass = 0; pass < 2; pass++)
                {
                    var white = pass == 0 ? 0 : .65;
                    SKColor F(SKColor colour, double alpha) => Kit.Rgba(Lite(colour, white), alpha);
                    if (d.Alarm) Curve(c, RThread, a, b, pass == 0 ? 6 : 3, F(hot, _pulse));
                    else
                        Trail(c, i, RThread, a, b, pass == 0 ? 4.4 : 2, (0, F(cold, .35)), (near * .5, F(Lite(cold, .12), .9)), (near, F(Lite(cold, .4), 1)),
                              (Kit.Lerp(near, end, .6), F(Kit.Mix(Lite(cold, .5), hot, .6), 1)), (1, F(hot, 1)));
                }
                Spark(c, x, y, d.Alarm ? Lite(hot, .2) : hot, d.Alarm ? Ball + 1.5 : Ball);
            }
            var low = _low[i];
            for (var n = 0; low.Shown && n < low.Count; n++)
            {
                ref readonly var run = ref low.Runs[n];
                if (Math.Abs(run.To - run.From) <= .012) continue;
                var ink = run.Tint ?? Lite(o.C1, .35);
                double a = LowAngle(run.From), b = LowAngle(run.To);
                if (Math.Abs(b - a) > 1e-4) Trail(c, i, RThread, a, b, 3, (0, Kit.Rgba(ink, .35)), (1, ink));
                c.FillStyle = Lite(ink, .45);
                Dot(c, Math.Cos(b) * RThread, Math.Sin(b) * RThread, 3.2);
            }
        }

        /// <summary>The front glass takes the tip's colour where it passes behind; at the shift it lights up whole.</summary>
        private void Reflections(Ctx c, int i)
        {
            var d = _dial[i];
            if (_t.ShiftNow)
            {
                Curve(c, RGlass, 0, Tau, 2.8, Kit.Rgba(Lite(_warn, .15), _pulse));
                return;
            }
            for (var n = 0; n < d.Count; n++)
            {
                ref readonly var run = ref d.Runs[n];
                if (Math.Abs(run.To - run.From) < .01) continue;
                const double half = .42;
                var a = Angle(run.To);
                var hot = Lite(Heat(d, run), .35);
                Trail(c, i, RGlass, a - half, a + half, 2.2, (0, Kit.Rgba(hot, 0)), (.5, Kit.Rgba(hot, .5)), (1, Kit.Rgba(hot, 0)));
            }
        }

        /// <summary>The G-force: the ball runs to the side away from the corner.</summary>
        private void TargetLight(Ctx c)
        {
            double g = Math.Sqrt(_t.Gx * _t.Gx + _t.Gz * _t.Gz), k = Math.Min(1, g / 1.6) * (RDisc - 13) / (g > 0 ? g : 1), x = -_t.Gx * k, y = _t.Gz * k;
            c.LineCap = "round";
            c.LineWidth = 4;
            c.StrokeStyle = c.CreateLinearGradient(0, 0, x, y == 0 ? .01 : y).Add(0, Kit.Rgba(_o.C2, 0)).Add(1, Kit.Rgba(_o.C2, .9));
            c.BeginPath();
            c.MoveTo(0, 0);
            c.LineTo(x, y);
            c.Stroke();
            Spark(c, x, y, _o.C2, 9);
        }

        /// <summary>The road's tilt: a horizon on the disc.</summary>
        private void HorizonLight(Ctx c)
        {
            c.Save();
            c.BeginPath();
            c.Arc(0, 0, RDisc - 3, 0, Tau);
            c.Clip();
            c.Rotate(_t.Bank * Rad * 1.6);
            c.Translate(0, Kit.Clamp(_t.Pitch / 14, -1, 1) * RDisc * .7);
            c.FillStyle = c.CreateLinearGradient(0, 0, 0, -RDisc * 1.3).Add(0, Kit.Rgba(_o.C1, .55)).Add(1, Kit.Rgba(_o.C1, .04));
            c.FillRect(-RDisc * 2, -RDisc * 3, RDisc * 4, RDisc * 3);
            var line = Lite(_o.C2, .3);
            c.FillStyle = c.CreateLinearGradient(-RDisc, 0, RDisc, 0).Add(0, Kit.Rgba(line, 0)).Add(.2, line).Add(.8, line).Add(1, Kit.Rgba(line, 0));
            c.FillRect(-RDisc, -1.6, RDisc * 2, 3.2);
            c.Restore();
        }

        private static void HorizonCar(Ctx c)
        {
            c.Save();
            c.StrokeStyle = White;
            c.LineWidth = 3;
            c.LineCap = "round";
            c.LineJoin = "round";
            c.BeginPath();
            for (var s = -1; s <= 1; s += 2)
            {
                c.MoveTo(58 * s, 0);
                c.LineTo(24 * s, 0);
                c.LineTo(24 * s, 9);
            }
            c.Stroke();
            c.FillStyle = White;
            Dot(c, 0, 0, 3.6);
            c.Restore();
        }

        // ---- The maps ----

        private void PanelMap(Ctx c)
        {
            var w = _glass.HalfPanel;
            var view = new HologramMap.View { X = Cx - w, Y = Cy - Lift, W = w * 2, H = Lift * 2, CarX = Cx, CarY = Cy + 74, Depth = 430, Rise = 268, Zoom = 1.12, Calm = _apart };
            var box = HologramMap.Box(_base, view);
            if (!_masks.Find((_spot, -1), out var mask))
            {
                mask = _masks.Add((_spot, -1), new Layer(box.Width, box.Height));
                var g = Into(mask, box);
                _glass.PanelShape(g);
                g.Restore();
            }
            _map.Draw(c, _t, _o, view, mask, _base);
        }

        private void RoundMap(Ctx c, int i)
        {
            var x = Middle(i);
            var view = new HologramMap.View { X = x - RIn, Y = Cy - RIn, W = RIn * 2, H = RIn * 2, CarX = x, CarY = Cy + 62, Depth = 400, Rise = 250, Zoom = .95 };
            var box = HologramMap.Box(_base, view);
            if (!_masks.Find((_spot, i), out var mask))
            {
                mask = _masks.Add((_spot, i), new Layer(box.Width, box.Height));
                var g = Into(mask, box);
                g.FillStyle = g.CreateRadialGradient(x, Cy, RIn * .6, x, Cy, RIn - 2).Add(0, SKColors.Black).Add(1, Black(0));
                g.FillRect(view.X - 9, view.Y - 9, view.W + 18, view.H + 18);
                g.Restore();
            }
            _map.Draw(c, _t, _o, view, mask, _base);
        }

        // ---- The thread that makes one thing of the three parts ----

        /// <summary>Where the thread leaves a dial: the middle of its bend (across) and the angle on the dial.</summary>
        private void Hug(out double x, out double angle)
        {
            var across = Math.Sqrt((RGlass + RBend) * (RGlass + RBend) - (Lift + RBend) * (Lift + RBend));
            x = Cx - _dx + across;
            angle = Math.Atan2(-(Lift + RBend), across);
        }

        /// <summary>
        /// Half the thread, from a dial to the middle: it hugs the dial, comes down to the panel and runs along it. Above or
        /// below it; without a dial on that side, only the straight part.
        /// </summary>
        private void Thread(Ctx c, int i, bool above, double from)
        {
            Hug(out var x, out var a);
            c.Save();
            c.Translate(Cx, Cy);
            c.Scale(i == 0 ? 1 : -1, above ? 1 : -1);
            c.Translate(-Cx, -Cy);
            if (_has[i])
            {
                c.MoveTo(Cx - _dx + Math.Cos(from) * RGlass, Cy + Math.Sin(from) * RGlass);
                c.Arc(Cx - _dx, Cy, RGlass, from, a);
                c.Arc(x, Cy - Lift - RBend, RBend, a + Math.PI, Math.PI / 2, true);
            }
            else c.MoveTo(x, Cy - Lift);
            c.LineTo(Cx, Cy - Lift);
            c.Restore();
        }

        private void Link(Ctx c)
        {
            var v = _apart ? .5 : .8;
            var l = Lite(_o.C1, .35);
            c.StrokeStyle = c.CreateLinearGradient(Cx - _dx - RGlass, 0, Cx + _dx + RGlass, 0).Add(0, Kit.Rgba(l, 0)).Add(.2, Kit.Rgba(l, .5 * v)).Add(.36, Kit.Rgba(l, v))
                .Add(.5, Kit.Rgba(l, (_apart ? .12 : .32) * v)).Add(.64, Kit.Rgba(l, v)).Add(.8, Kit.Rgba(l, .5 * v)).Add(1, Kit.Rgba(l, 0));
            c.LineWidth = 1.7;
            for (var s = 0; s < 2; s++)
            {
                c.GlobalAlpha = s == 0 ? 1 : .5;
                c.BeginPath();
                for (var i = 0; i < 2; i++) Thread(c, i, s == 0, (s == 0 ? 150 : 250) * Rad);
                c.Stroke();
            }
            c.GlobalAlpha = 1;
        }

        /// <summary>The shift cue: two comets run along the thread, from the dials to the middle, and meet when it is time.</summary>
        private void ShiftLight(Ctx c)
        {
            if (_t.ShiftNow)
            {
                var all = new (double, double)[] { (0, 0), (.3, 1), (1, 1) };
                Comet(c, 7, _warn, _pulse, all);
                Comet(c, 2.8, Lite(_warn, .75), _pulse, all);
                return;
            }
            var s = _t.Shift;
            if (s < .02) return;
            // The tail fades away behind, the tip gets thin ahead.
            var tail = new (double, double)[] { (0, 0), (s * .35, .1), (s * .75, .5), (s * .95, 1), (s, 0) };
            var head = new (double, double)[] { (s * .6, 0), (s * .95, 1), (s, 0) };
            Comet(c, 2.2, _o.C2, 1, tail);
            Comet(c, 4.6, _o.C2, .8, head);
            Comet(c, 1.6, Lite(_o.C2, .75), 1, head);
        }

        private readonly HologramKept<(Spot, double, bool, bool), HologramPixels> _tracks = new HologramKept<(Spot, double, bool, bool), HologramPixels>(24);
        private uint[] _columns = new uint[0];

        private void Comet(Ctx c, double width, SKColor colour, double alpha, params (double p, double k)[] stops)
        {
            Hug(out var x, out var a);
            var from = a - .7;
            var colours = new (double p, SKColor colour)[stops.Length];
            for (var i = 0; i < stops.Length; i++) colours[i] = (stops[i].p, Kit.Rgba(colour, alpha * stops[i].k));
            if (_o.D3)
            {
                c.LineWidth = width;
                for (var i = 0; i < 2; i++)
                {
                    var q = c.CreateLinearGradient(Tail(i, x, from), 0, Cx, 0);
                    foreach (var (p, shade) in colours) q.Add(p, shade);
                    c.StrokeStyle = q;
                    c.BeginPath();
                    Thread(c, i, true, from);
                    c.Stroke();
                }
                return;
            }
            // The path never moves; its colours do, and they change only across the picture.
            var key = (_spot, width, _has[0], _has[1]);
            if (!_tracks.Find(key, out var track))
            {
                var g = Page();
                g.StrokeStyle = White;
                g.LineWidth = width;
                g.BeginPath();
                for (var i = 0; i < 2; i++) Thread(g, i, true, from);
                g.Stroke();
                g.Restore();
                track = _tracks.Add(key, new HologramPixels(_page!));
            }
            if (_columns.Length != _spot.Width) _columns = new uint[_spot.Width];
            var middle = Math.Max(1, Math.Min(_columns.Length - 1, (int)(Cx * _base.ScaleX + _base.TransX)));
            for (var i = 0; i < 2; i++)
            {
                var tail = Tail(i, x, from);
                double Place(int column) => ((column + .5 - _base.TransX) / _base.ScaleX - tail) / (Cx - tail);
                int first = i == 0 ? 0 : middle, end = i == 0 ? middle : _columns.Length;
                HologramPixels.Table(_columns, first, end - first, Place(first), Place(end - 1), colours);
            }
            track.PutAcross(c.Target, _columns);
        }

        /// <summary>How far across the picture a comet starts, on each side.</summary>
        private double Tail(int i, double x, double from)
        {
            var left = _has[i] ? Cx - _dx + Math.Cos(from) * RGlass : x;
            return i == 0 ? left : Wide - left;
        }

        // ---- Front: ticks, numbers and words ----

        private void Front(Ctx c)
        {
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i] || _dial[i].Scale.Ticks.Length == 0) continue;
                EnterDial(c, ZRing, i);
                Comb(c, i);
                c.Restore();
            }
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i] || _dial[i].Scale.Marks.Length == 0) continue;
                EnterDial(c, ZNumbers, i);
                Figures(c, _dial[i]);
                c.Restore();
            }
            for (var i = 0; i < 2; i++)
            {
                if (!_has[i]) continue;
                EnterDial(c, ZValue, i);
                Words(c, _dial[i]);
                if (_dial[i].Art == HologramArt.Horizon) HorizonCar(c);
                c.Restore();
            }
            // The ghost's marks (the owner, 2026-12-21), as on the classic speedometers: a tip on the ring at its value, its gear
            // or its speed small under ours.
            for (var i = 0; i < 2; i++)
            {
                var d = _dial[i];
                if (!_has[i] || !(d.Ghost is double share)) continue;
                EnterDial(c, ZRing, i);
                var a = Angle(share);
                Kit.GhostTip(c, Math.Cos(a) * (RThread + 5), Math.Sin(a) * (RThread + 5), -Math.Cos(a), -Math.Sin(a), 15, _o);
                c.Restore();
                if (d.GhostText == null) continue;
                EnterDial(c, ZValue, i);
                if (d.Id == "contagiros") Kit.GhostGear(c, d.GhostText, 64, 60, 26, _o);
                else Kit.GhostText(c, d.GhostText, 0, 88, 28, _o, font: Face);
                c.Restore();
            }
            if (!_o.Tc(_t) && !_o.Abs(_t) && !_o.Stab(_t)) return;
            // The assists show only while one acts, each in its own place, over the thread below.
            Enter(c, ZGlass);
            Assist(c, 0, "TC", _t.Tc);
            Assist(c, 1, "ABS", _t.Abs);
            Assist(c, 2, "STAB", _t.Stab);
            c.Restore();
        }

        private void Assist(Ctx c, int i, string name, bool on)
        {
            // A light the player turned off is not drawn, lit or not (the owner, 2026-12-21).
            if (!_o.ShowsLamp(i)) return;
            var x = Cx + (i - 1) * 92;
            if (on)
            {
                c.BeginPath();
                c.RoundRect(x - 41, Cy + Lift - 18, 82, 36, 6);
                c.LineWidth = 1.6;
                c.StrokeStyle = Amber;
                c.FillStyle = Kit.Rgba(Smoke(_o), .6 * _glass.Dim);
                c.Fill();
                c.FillStyle = Kit.Rgba(Amber, .18);
                c.Fill();
                c.Stroke();
            }
            var ink = Kit.Rgba(Lite(Amber, .35), on ? 1 : .22);
            Write(c, name, x, Cy + Lift, 30, 600, ink, ink);
        }

        private readonly HologramKept<(Spot, int, (SKColor, SKColor), (bool, bool, bool), HologramScale, double?), HologramPixels> _combs =
            new HologramKept<(Spot, int, (SKColor, SKColor), (bool, bool, bool), HologramScale, double?), HologramPixels>(24);

        /// <summary>The scale's ticks, held by the ring: bright where the light has passed.</summary>
        private void Comb(Ctx c, int i)
        {
            var d = _dial[i];
            double from = 2, to = -1;
            if (d.Count > 0)
            {
                from = Math.Min(d.Runs[0].From, d.Runs[0].To);
                to = Math.Max(d.Runs[0].From, d.Runs[0].To) + 1e-6;
            }
            if (_o.D3)
            {
                Ticks(c, d, from, to);
                return;
            }
            // Both looks are kept whole; only where one ends and the other starts moves, always halfway between two ticks.
            var ticks = d.Scale.Ticks;
            int first = 0, end = ticks.Length;
            while (first < ticks.Length && ticks[first].p < from) first++;
            while (end > first && ticks[end - 1].p > to) end--;
            double Between(int tick) => tick == 0 ? Start - .1 : tick == ticks.Length ? Start + Sweep + .1 : Angle((ticks[tick - 1].p + ticks[tick].p) / 2);
            double a = Between(first), b = Between(end), radius = ROut * _base.ScaleX;
            if (end > first) Row(true).PutStretch(c.Target, a, b, radius, 1);
            else b = a;
            if (first > 0) Row(false).PutStretch(c.Target, Between(0), a, radius, 1);
            if (end < ticks.Length) Row(false).PutStretch(c.Target, b, Between(ticks.Length), radius, 1);

            HologramPixels Row(bool lit)
            {
                var key = (_spot, i, (_o.C1, _o.Hot), (_clash, lit, lit && d.Alarm && _clash), d.Scale, d.Red);
                if (_combs.Find(key, out var look)) return look;
                var g = Page();
                g.Translate(Middle(i), Cy);
                Ticks(g, d, -1, lit ? 2 : -2);
                g.Restore();
                return _combs.Add(key, new HologramPixels(_page!, Centre(i)));
            }
        }

        /// <summary>The ticks, the ones between two places of the scale lit.</summary>
        private void Ticks(Ctx c, HologramDial d, double from, double to)
        {
            var o = _o;
            var red = d.Red ?? 2;
            SKColor plain = Lite(o.C1, .72), hotInk = _clash ? White : Lite(o.Hot, .42);
            for (var kind = 0; kind < 8; kind++)
            {
                bool big = kind >= 4, on = (kind & 2) != 0, hot = (kind & 1) != 0, any = false;
                c.BeginPath();
                foreach (var k in d.Scale.Ticks)
                {
                    if (k.big != big || (k.p >= from && k.p <= to) != on || (k.p >= red) != hot) continue;
                    Radial(c, Angle(k.p), ROut - 3, big ? ROut - 18 : ROut - 12);
                    any = true;
                }
                if (!any) continue;
                c.LineWidth = big ? 2.4 : 1.8;
                c.StrokeStyle = on && d.Alarm && _clash ? Smoke(o) : Kit.Rgba(hot ? hotInk : plain, on ? 1 : hot ? .8 : .5);
                c.Stroke();
            }
        }

        /// <summary>The scale's numbers: those near the value light up.</summary>
        private void Figures(Ctx c, HologramDial d)
        {
            double red = d.Red ?? 2, tip = d.Count > 0 ? d.Runs[0].To : -9;
            SKColor plain = Lite(_o.C1, .6), hotInk = _clash ? White : Lite(_o.Hot, .42);
            foreach (var m in d.Scale.Marks)
            {
                if (m.s.Length == 0) continue;
                var near = Kit.Clamp(1.25 - Math.Abs(m.p - tip) / .13);
                var ink = m.p >= red ? hotInk : Kit.Rgba(Kit.Mix(plain, _o.Ink, near), .7 + .3 * near);
                var a = Angle(m.p);
                Write(c, m.s, Math.Cos(a) * RNumbers, Math.Sin(a) * RNumbers, 29, 400, ink, ink);
            }
        }

        private void Words(Ctx c, HologramDial d)
        {
            var o = _o;
            var plain = d.Ink == null && !d.Alarm;
            var ink = d.Ink != null ? Lite(d.Ink.Value, .3) : d.Alarm ? Lite(_warn, .5) : o.Ink;
            if (d.Big != null) Digits(c, d.Big, d.Unit != null ? -13 : 0, d.Size, ink, plain ? Kit.Mix(o.Ink, o.C1, .3) : ink);
            if (d.Unit != null)
            {
                var soft = Kit.Rgba(Lite(o.C1, .5), .88);
                Write(c, d.Unit, 0, 54, 28 * o.TextScale, 400, soft, soft, 150);
            }
            if (d.Foot == null) return;
            var foot = Kit.Mix(o.Ink, o.C1, .2);
            Write(c, d.Foot, 0, RNumbers + 1, 34 * o.TextScale, 400, foot, foot, 170);
        }

        /// <summary>A text with its figures centred on a point; its colour may run from the top to the bottom.</summary>
        private static void Write(Ctx c, string s, double x, double y, double size, int weight, SKColor top, SKColor bottom, double max = 0)
        {
            c.Save();
            c.Translate(x, y);
            c.Font(weight, size, Face);
            c.TextAlign = "center";
            var h = c.Ascent("0");
            if (max > 0)
            {
                var w = c.MeasureText(s);
                if (w > max) c.Scale(max / w, max / w);
            }
            c.FillStyle = top == bottom ? (Style)top : c.CreateLinearGradient(0, -h / 2, 0, h / 2).Add(0, top).Add(1, bottom);
            c.FillText(s, 0, h / 2);
            c.Restore();
        }

        private static double Cell(char ch) => ch >= '0' && ch <= '9' ? .445 : ch == '+' || ch == '−' ? .42 : .2;

        /// <summary>The big number, each figure in a cell of its own so nothing jumps. The sign and the degree hang outside: the figures are what is centred.</summary>
        private static void Digits(Ctx c, string s, double y, double size, SKColor top, SKColor bottom)
        {
            const int thin = 300;
            int first = 0, last = s.Length;
            if (last > 0 && (s[0] == '+' || s[0] == '−')) first = 1;
            if (last > first && s[last - 1] == '°') last--;
            double wide = 0;
            for (var i = first; i < last; i++) wide += Cell(s[i]) * size;
            var x = -wide / 2;
            if (first == 1) Write(c, Letter(s[0]), x - Cell('+') * size / 2, y, size, thin, top, bottom);
            if (last < s.Length) Write(c, "°", x + wide + size * .13, y - size * .13, size * .56, thin, top, bottom);
            for (var i = first; i < last; i++)
            {
                var cell = Cell(s[i]) * size;
                Write(c, Letter(s[i]), x + cell / 2, y, size, thin, top, bottom);
                x += cell;
            }
        }

        private static readonly string[] Letters = new string[128];
        private static string Letter(char ch) => ch < 128 ? Letters[ch] ??= ch.ToString() : ch.ToString();
    }
}
