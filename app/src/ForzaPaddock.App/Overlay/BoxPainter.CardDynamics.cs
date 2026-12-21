using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The car's dynamics as cards (2026-12-19, after the demo's second round): the tyres here, the slip in
    /// BoxPainter.CardSlip.cs, the pedals in BoxPainter.CardInputs.cs and the G-force in BoxPainter.CardGForce.cs; and
    /// what they share (words and small labels that fit their room, meters of dots with marks).
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>Draws a dynamics box as its card; false leaves it to the classic painter.</summary>
        private static bool CardDynamics(BoxKind kind, Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            switch (kind)
            {
                case BoxKind.Tyres:
                    CardTyres(g, r, f);
                    return true;
                case BoxKind.Slip:
                    CardSlip(g, r, f);
                    return true;
                case BoxKind.Inputs:
                    // The Telemetry model comes by its own way (Inputs): it paints its own background.
                    CardInputs(g, r, f, Options.Inputs);
                    return true;
                default:
                    return false;
            }
        }

        // ---- What the dynamics' cards share ----

        /// <summary>A capital's height in the cards' label and word faces, per em (Space Mono, Barlow and Segoe UI are all near it).</summary>
        private const float CardCap = 0.7f;

        /// <summary>
        /// A card painted in two passes (2026-12-19, for the boxes drawn at every picture): what does not move between pictures
        /// goes in a kept layer (<see cref="DrawKept"/>), the rest over it. Both passes run the same layout.
        /// </summary>
        private enum CardPass { Both, Still, Live }

        /// <summary>An unlit dot: faint light on the card, dark over a see-through one, where light would melt into the sky.</summary>
        private static Color CardUnlit => _shadow ? Color.FromArgb(105, 0, 0, 0) : CardTrack;

        /// <summary>
        /// Words of a card (Barlow) standing on <paramref name="baseline"/>, from <paramref name="x"/> (<paramref name="align"/>
        /// −1), centred on it (0) or ending there (1): smaller, down to <paramref name="least"/> of the size, then cut, to
        /// fit <paramref name="room"/>. Returns the width drawn.
        /// </summary>
        private static float CardSay(Graphics g, string text, float pixels, Color colour, float x, float baseline, int align, float room, float least = 0.75f, bool strong = false)
        {
            if (text.Length == 0 || room < 4f) return 0f;
            Font Of(float size) => strong ? CardFont("Barlow Condensed SemiBold", size, false) ?? FontOf(size, true) : FontOf(size, false);
            var font = Of(pixels);
            var width = SuspensionLabelWidth(g, text, font);
            if (width > room)
            {
                var size = Math.Max(Math.Max(7f, pixels * least), pixels * room / width * 0.985f);
                font = Of(size);
                width = SuspensionLabelWidth(g, text, font);
                // Small hinted letters do not shrink evenly: a step or two more before anything is cut.
                for (var i = 0; i < 3 && width > room && size > 7f; i++)
                {
                    size = Math.Max(7f, size - 0.5f);
                    font = Of(size);
                    width = SuspensionLabelWidth(g, text, font);
                }
            }
            if (width <= room + 0.5f) return SuspensionLabel(g, text, font, colour, x, baseline, align);
            var ascent = font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
            return OneLine(g, text, font, colour, align > 0 ? x - room : align == 0 ? x - room / 2f : x, baseline - ascent, room);
        }

        /// <summary>The small labels' letter spacing inside a card (the demo's .1em).</summary>
        private const float CardAir = 0.1f;

        /// <summary>The width <see cref="CardMono"/> takes at a size, with its air.</summary>
        private static float CardMonoWidth(Graphics g, string text, float size) => TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(size), size * TextScale * CardAir);

        /// <summary>
        /// A small label in tracked capitals (Space Mono) standing on <paramref name="baseline"/>, aligned as
        /// <see cref="CardSay"/>; with no room it loses its air, then shrinks to 6.5 px. Returns its width; 0, nothing drawn,
        /// when it would not fit even so.
        /// </summary>
        private static float CardMono(Graphics g, string text, float size, Color colour, float x, float baseline, int align, float room)
        {
            if (text.Length == 0) return 0f;
            var label = text.ToUpper(T.Culture);
            var font = CardLabelFont(size);
            // Its air grows with the box's text size (2026-12-20), as its letters do.
            var tracking = size * TextScale * CardAir;
            var width = TrackedWidth(g, label, font, tracking);
            if (width > room)
            {
                tracking = 0f;
                width = TrackedWidth(g, label, font, tracking);
                if (width > room)
                {
                    font = CardLabelFont(Math.Max(6.5f, (float)Math.Floor(size * room / width * 4f) / 4f));
                    width = TrackedWidth(g, label, font, tracking);
                    if (width > room + 1f) return 0f;
                }
            }
            var ascent = font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
            var left = align > 0 ? x - width : align == 0 ? x - width / 2f : x;
            // GDI+ leaves a sixth of the size before a sign drawn at a point.
            TrackedText(g, label, font, colour, left - font.Size / 6f, baseline - ascent, tracking);
            return width;
        }

        /// <summary>The baseline of a card's numbered label (<see cref="CardLabel"/>), for what sits on the same row.</summary>
        private static float CardLabelBase(Rectangle r) => r.Top + Pad(r) * 0.6f + CardLabelSize(r) * TextScale * 1.12f;

        /// <summary>
        /// A level as a row of round dots, lit in <paramref name="colour"/> as far as the value reaches
        /// (<see cref="DotLevels.Lit"/>), the rest faint, with small upright marks. <paramref name="rows"/> over one makes it
        /// thicker, for a box with height to spare.
        /// </summary>
        private static void CardMeter(Graphics g, RectangleF r, float value, Color colour, float mark1 = -1f, float mark2 = -1f, CardPass pass = CardPass.Both, int rows = 1)
        {
            var tall = r.Height / rows;
            if (tall < 1.5f || r.Width < tall) return;
            var count = Math.Max(1, (int)Math.Round(r.Width / tall));
            var cell = r.Width / count;
            var dot = Math.Min(cell, tall) * DotText.DotShare;
            var lit = pass == CardPass.Still ? 0 : DotLevels.Lit(count, value);
            using (var on = new SolidBrush(colour))
            using (var off = new SolidBrush(CardUnlit))
                for (var i = 0; i < (pass == CardPass.Live ? lit : count); i++)
                    for (var row = 0; row < rows; row++)
                        g.FillEllipse(i < lit ? on : off, r.Left + i * cell + (cell - dot) / 2f, r.Top + row * tall + (tall - dot) / 2f, dot, dot);
            // Over the lit dots, so with them.
            if (pass == CardPass.Still || (mark1 < 0f && mark2 < 0f)) return;
            var reach = Math.Max(1.5f, tall * 0.3f);
            using (var pen = new Pen(_shadow ? CardText : CardMuted, Math.Max(1f, tall * 0.1f)))
            {
                if (mark1 >= 0f) Mark(mark1);
                if (mark2 >= 0f) Mark(mark2);
                void Mark(float at) => g.DrawLine(pen, r.Left + at * r.Width, r.Top - reach, r.Left + at * r.Width, r.Bottom + reach);
            }
        }

        /// <summary>
        /// A level as an upright field of dots (<paramref name="columns"/> across), lit from the bottom. With cells too small
        /// for dots, a plain fill. <paramref name="top"/> other than empty colours the last row while unlit (the bump stop).
        /// </summary>
        private static void CardColumn(Graphics g, RectangleF r, int columns, float value, Color colour, Color top = default, CardPass pass = CardPass.Both)
        {
            var cell = r.Width / columns;
            value = pass == CardPass.Still || float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(1f, value));
            if (cell < 2.4f)
            {
                if (pass != CardPass.Live)
                    using (var off = new SolidBrush(CardUnlit)) g.FillRectangle(off, r);
                using (var on = new SolidBrush(colour)) g.FillRectangle(on, r.Left, r.Bottom - r.Height * value, r.Width, r.Height * value);
                return;
            }
            var rows = Math.Max(1, (int)Math.Round(r.Height / cell));
            var step = r.Height / rows;
            var dot = Math.Min(cell, step) * DotText.DotShare;
            var lit = DotLevels.Lit(rows, value);
            using (var on = new SolidBrush(colour))
            using (var off = new SolidBrush(CardUnlit))
            using (var end = new SolidBrush(top.A == 0 ? CardUnlit : top))
                for (var row = 0; row < (pass == CardPass.Live ? lit : rows); row++)
                {
                    var brush = row < lit ? on : row == rows - 1 ? end : off;
                    var y = r.Bottom - (row + 0.5f) * step - dot / 2f;
                    for (var column = 0; column < columns; column++) g.FillEllipse(brush, r.Left + (column + 0.5f) * cell - dot / 2f, y, dot, dot);
                }
        }

        /// <summary>
        /// The degree sign's size beside its figures: small and raised, its top level with theirs (the lead's review,
        /// 2026-12-19: at their own size its ring was half a figure tall, and took the room the figures could use).
        /// </summary>
        private const float DegreeShare = 0.55f;

        /// <summary>The degree sign's face: the running numbers' (Barlow Condensed) even beside figures in dots; the player's typeface when the box has one.</summary>
        private static Face DegreeFace => OwnFamily ? DisplayFace : UsualFace;

        /// <summary>The width <see cref="Degrees"/> takes.</summary>
        private static float DegreesWidth(Face face, string digits, float cap) =>
            OutlineWidth(face, digits, cap, 0f, true, 1f) + cap * 0.03f + OutlineWidth(DegreeFace, "°", cap * DegreeShare, 0f, false, 1f);

        /// <summary>Figures <paramref name="cap"/> tall standing on <paramref name="bottom"/> and their small raised degree sign.</summary>
        private static void Degrees(Graphics g, Face face, string digits, float cap, Color colour, float x, float bottom)
        {
            x += Figures(g, face, digits, cap, colour, x, bottom) + cap * 0.03f;
            Figures(g, DegreeFace, "°", cap * DegreeShare, colour, x, bottom - cap * (1f - DegreeShare), tabular: false);
        }

        private static Color Dimmed(Color c, float share) => Color.FromArgb((int)(c.A * share), c.R, c.G, c.B);

        // ---- The tyres ----

        /// <summary>The words of <see cref="TyreHeat"/>, in its order.</summary>
        private static readonly string[] HeatKeys = { "tyrecard.heat.None", "tyrecard.heat.Cold", "tyrecard.heat.Window", "tyrecard.heat.Hot", "tyrecard.heat.VeryHot" };
        private static readonly string[] TyreAtKeys = { "tyrecard.at.0", "tyrecard.at.1", "tyrecard.at.2", "tyrecard.at.3" };

        /// <summary>A tyre's heat in the player's colours; in the window the quiet light, so a colour always means attention (the demo).</summary>
        private static Color HeatColour(TyreHeat heat) =>
            heat == TyreHeat.Cold ? Cold : heat == TyreHeat.Hot ? Warn : heat == TyreHeat.VeryHot ? Bad : CardText;

        private static Color GripColour(float slip)
        {
            var state = SlipStory.StateOf(slip);
            return state == GripState.Sliding ? Bad : state == GripState.Limit ? Warn : CardText;
        }

        /// <summary>
        /// The tyres' card (the demo, approved 2026-12-19): the headline in a pill (which tyre needs attention and why), a cell
        /// per tyre laid out like the car, front on top, each with its place, its word, the degrees big and a dotted meter with
        /// the window marked; under it, in smaller dots, the grip it is using, whose colour the cell's frame takes near the
        /// limit and past it. The legend at the foot. The Car model draws the car's frame between the cells; the Grid only them.
        /// What only a tyre's word changes is kept between pictures.
        /// </summary>
        private static void CardTyres(Graphics g, Rectangle r, Frame f)
        {
            var p = f.Packet;
            var driving = p != null && p.HasCar;
            // In whole degrees from here on: the word and the colour are of the number written.
            var temps = driving ? TyreWindow.Read(p!.TireTempC) : new WheelSet();
            var heats = 0;
            for (var i = 0; i < 4; i++) heats = heats * 8 + (int)TyreWindow.HeatOf(temps[i]);
            var key = string.Concat(heats.ToString(CultureInfo.InvariantCulture), Options.Tyres == TyresModel.Car ? "|car" : "|grid", _shadow ? "|s" : "|n", "|", ShownUnits.temperature);
            DrawKept(g, "tyres-card", r, key, kg => TyresParts(kg, r, f, temps, driving, CardPass.Still));
            TyresParts(g, r, f, temps, driving, CardPass.Live);
        }

        private static void TyresParts(Graphics g, Rectangle r, Frame f, WheelSet temps, bool driving, CardPass pass)
        {
            var pad = Pad(r);
            var still = pass == CardPass.Still;
            var body = new RectangleF(r.Left + pad, r.Top + pad * 0.6f + CardLabelSize(r) * TextScale * 2.1f, r.Width - pad * 2f, 0f);
            body.Height = r.Bottom - pad * 0.85f - body.Top;
            if (still) TyresHeadline(g, r, temps);

            // The legend, where there is room for it under cells that can still be read.
            // From 10 px and no hard ceiling (2026-12-21, C1: SoftCap); TyresLegend leaves it out when it does not fit.
            var legendSize = Math.Max(MinWords, SoftCap(Math.Min(r.Height * 0.032f, r.Width * 0.029f), 12f));
            if (body.Height > 150f && body.Width > 190f)
            {
                if (still) TyresLegend(g, body, legendSize);
                body.Height -= legendSize * 1.75f;
            }

            var car = Options.Tyres == TyresModel.Car;
            var gapY = Math.Max(4f, Math.Min(10f, body.Height * 0.035f));
            // The car's frame between the cells: a little room for it, more when the box is wide.
            var gapX = car ? Math.Max(12f, Math.Min(body.Width * 0.3f, Math.Max(body.Width * 0.09f, body.Width - body.Height * 1.9f))) : gapY;
            var w = (body.Width - gapX) / 2f;
            var h = (body.Height - gapY) / 2f;
            if (w < 24f || h < 14f) return;
            if (car && still) TyresFrame(g, body, gapX, h);
            for (var i = 0; i < 4; i++)
                TyreCell(g, new RectangleF(body.Left + i % 2 * (w + gapX), body.Top + i / 2 * (h + gapY), w, h), i, driving ? temps[i] : 0f, driving ? f.Slip.Grip[i] : 0f, driving, pass);
        }

        /// <summary>The label, and the headline in its pill at the right: the long words, the short ones or only the state, as they fit.</summary>
        private static void TyresHeadline(Graphics g, Rectangle r, WheelSet temps)
        {
            var pad = Pad(r);
            var size = CardLabelSize(r);
            var heat = TyreWindow.Headline(temps, out var wheels);
            if (heat == TyreHeat.None)
            {
                CardLabel(g, r);
                return;
            }
            var ok = heat == TyreHeat.Window;
            var many = (wheels & (wheels - 1)) != 0;
            var state = ok ? T.Get("tyrecard.ok") : T.Get((many ? "tyrecard.heats." : "tyrecard.heat.") + heat);
            var full = ok ? state : TyresWho(wheels) + " " + state;
            var shorter = ok || many ? full : T.Get(TyreAtKeys[wheels == 1 ? 0 : wheels == 2 ? 1 : wheels == 4 ? 2 : 3]) + " " + state;
            var room = r.Width - pad * 2.6f - TrackedWidth(g, CardLabelText(null), CardLabelFont(size), size * TextScale * CardTracking);
            float PillWidth(string text, float at) => TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(at), at * 0.1f) + at * 3.2f;
            var pill = size * 0.92f;
            var least = Math.Max(7f, size * 0.72f);
            var text = PillWidth(full, least) <= room ? full : PillWidth(shorter, least) <= room ? shorter : state;
            while (pill > least && PillWidth(text, pill) > room) pill = Math.Max(least, pill - 0.5f);
            if (PillWidth(text, pill) > room)
            {
                // A box this small gives the label's place to the news.
                room = r.Width - pad * 2f;
                text = PillWidth(shorter, least) <= room ? shorter : state;
                if (PillWidth(text, pill) > room) pill = Math.Max(6.5f, pill * room / PillWidth(text, pill));
                CardPill(g, r.Right - pad, CardLabelBase(r) - size * CardCap / 2f, text, ok ? Good : HeatColour(heat), pill, ok ? (Color?)null : HeatColour(heat));
                return;
            }
            var limit = CardPill(g, r.Right - pad, CardLabelBase(r) - size * CardCap / 2f, text, ok ? Good : HeatColour(heat), pill, ok ? (Color?)null : HeatColour(heat)) - pad * 0.4f;
            CardLabel(g, r, null, limit);
        }

        private static string TyresWho(int wheels)
        {
            switch (wheels)
            {
                case 1: case 2: case 4: case 8: case 3: case 12: case 5: case 10: case 15:
                    return T.Get("tyrecard.who." + wheels.ToString(CultureInfo.InvariantCulture));
            }
            var n = 0;
            for (var i = 0; i < 4; i++) n += wheels >> i & 1;
            return T.Format("tyrecard.who.n", n);
        }

        /// <summary>The meter's colours at the card's foot: cold, the window with its degrees, hot (two dots: hot and very hot).</summary>
        private static void TyresLegend(Graphics g, RectangleF body, float size)
        {
            var cold = T.Get("tyrecard.legend.cold");
            var hot = T.Get("tyrecard.legend.hot");
            // The window's bounds in the player's unit (Settings › Unidades): 60° to 105° in °C, 140° to 221° in °F.
            var from = Core.Measure.UnitText.Degrees(TyreWindow.ColdBelow, ShownUnits.temperature);
            var to = Core.Measure.UnitText.Degrees(TyreWindow.HotFrom, ShownUnits.temperature);
            var window = T.Format("tyrecard.legend.window", from, to);
            var dot = size * 0.85f;
            var gap = size * 1.5f;
            var near = size * 0.55f;
            float All(string middle) => CardMonoWidth(g, cold, size) + CardMonoWidth(g, middle, size) + CardMonoWidth(g, hot, size) + dot * 4.3f + near * 3f + gap * 2f;
            if (All(window) > body.Width) window = T.Format("tyrecard.legend.window.short", from, to);
            if (All(window) > body.Width) gap = Math.Max(size * 0.6f, gap - (All(window) - body.Width) / 2f);
            if (All(window) > body.Width + 1f) return;
            var baseline = body.Bottom;
            var y = baseline - size * CardCap / 2f - dot / 2f;
            var x = body.Left;
            void Spot(Color colour)
            {
                using (var b = new SolidBrush(colour)) g.FillEllipse(b, x, y, dot, dot);
                x += dot;
            }
            void Word(string text) => x += near + CardMono(g, text, size, CardMuted, x + near, baseline, -1, body.Right - x) + gap;
            Spot(Cold);
            Word(cold);
            Spot(CardText);
            Word(window);
            Spot(Warn);
            x += dot * 0.3f;
            Spot(Bad);
            Word(hot);
        }

        /// <summary>The car between its tyres, from above: the spine, the two axles to the cells and the nose, in hairlines.</summary>
        private static void TyresFrame(Graphics g, RectangleF body, float gap, float cell)
        {
            var x = (float)Math.Round(body.Left + body.Width / 2f) + 0.5f;
            var front = (float)Math.Round(body.Top + cell / 2f) + 0.5f;
            var rear = (float)Math.Round(body.Bottom - cell / 2f) + 0.5f;
            var nose = Math.Min(gap * 0.3f, 9f);
            using (var pen = new Pen(_shadow ? Color.FromArgb(120, CardText) : Color.FromArgb(70, CardText), Math.Max(1f, nose * 0.16f)) { LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, x - gap / 2f, front, x + gap / 2f, front);
                g.DrawLine(pen, x - gap / 2f, rear, x + gap / 2f, rear);
                if (gap < 34f)
                {
                    g.DrawLine(pen, x, front, x, rear);
                    g.DrawLines(pen, new[] { new PointF(x - nose, front - nose * 0.6f), new PointF(x, front - nose * 1.7f), new PointF(x + nose, front - nose * 0.6f) });
                    return;
                }
                // Room for the body: a slim outline with its windscreen.
                var half = Math.Min(gap * 0.28f, cell * 0.42f);
                var shell = new RectangleF(x - half, front - cell * 0.42f, half * 2f, rear - front + cell * 0.84f);
                using (var fill = new SolidBrush(Color.FromArgb(_shadow ? 90 : 255, 0x12, 0x11, 0x10)))
                using (var path = Corners(shell, half * 0.6f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(pen, path);
                }
                var glass = shell.Top + shell.Height * 0.3f;
                g.DrawLines(pen, new[]
                {
                    new PointF(x - half * 0.72f, glass + half * 0.5f), new PointF(x - half * 0.5f, glass), new PointF(x + half * 0.5f, glass), new PointF(x + half * 0.72f, glass + half * 0.5f),
                });
            }
        }

        /// <summary>One tyre: its place and word, the degrees, the meter with the window's marks and the grip in use.</summary>
        private static void TyreCell(Graphics g, RectangleF r, int wheel, float celsius, float grip, bool driving, CardPass pass)
        {
            var still = pass == CardPass.Still;
            var heat = TyreWindow.HeatOf(celsius);
            var tint = HeatColour(heat);
            // The frame says the grip: quiet with grip to spare, the warning's colour near the limit, thick past it.
            var state = SlipStory.StateOf(grip);
            if (still || state != GripState.Holding)
            {
                var edge = still ? 1f : state == GripState.Limit ? 1.5f : Math.Max(2f, Math.Min(3.5f, r.Height * 0.03f));
                using (var path = Corners(RectangleF.Inflate(r, -edge / 2f, -edge / 2f), Math.Min(10f, r.Height * 0.14f)))
                using (var pen = new Pen(still ? _shadow ? Color.FromArgb(90, 255, 255, 255) : CardLine : GripColour(grip), edge))
                    g.DrawPath(pen, path);
            }

            var pad = Math.Max(4f, Math.Min(12f, Math.Min(r.Width * 0.07f, r.Height * 0.085f)));
            var left = r.Left + pad + 1f;
            var right = r.Right - pad - 1f;
            var width = right - left;
            var known = heat != TyreHeat.None;
            var figure = known ? Core.Measure.UnitText.Degrees(celsius, ShownUnits.temperature) : "–";
            var label = Math.Max(7f, Math.Min(13f, Math.Min(r.Height * 0.1f, width * 0.075f)));
            var word = Math.Max(8.5f, label * 1.3f);
            var wordText = T.Get(HeatKeys[(int)heat]);
            var place = T.Get(TyreAtKeys[wheel]);
            var value = driving ? TyreWindow.Share(celsius) : 0f;
            var use = driving ? Math.Min(1f, grip / SlipStory.MeterTo) : 0f;
            var cold = TyreWindow.Share(TyreWindow.ColdBelow);
            var hot = TyreWindow.Share(TyreWindow.HotFrom);
            const float limit = SlipAnalyzer.Limit / SlipStory.MeterTo;
            var face = DisplayFace;
            // Room for three figures always, so a warming tyre's number and meters do not change size or place; more of it in
            // wide faces (the dot matrix).
            var widest = DegreesWidth(face, "188", 100f) / 100f;
            void Number(float cap, float bottom)
            {
                if (still) return;
                if (known) Degrees(g, face, figure, cap, tint, left, bottom);
                else Figures(g, face, figure, cap, tint, left, bottom);
            }

            // A short, wide cell: the degrees at the left, the meters beside them.
            if (r.Height < 62f || r.Width > r.Height * 2.5f)
            {
                var top = r.Top + pad;
                var foot = r.Bottom - pad;
                var cap = Math.Min(Math.Min((foot - top) * 0.62f, 60f), width * 0.42f / widest);
                var tall = foot - top >= label * CardCap + cap + 5f;
                var column = widest * cap;
                if (tall && still) CardMono(g, place, label, CardMuted, left, top + label * CardCap, -1, column + pad);
                Number(cap, tall ? foot : r.Top + (r.Height + cap) / 2f);
                var x = left + column + Math.Max(8f, pad * 1.5f);
                var room = right - x;
                if (room < 20f) return;
                var dots = Math.Max(3f, Math.Min(room / 10f, (foot - top) * 0.2f));
                var small = Math.Max(2f, dots * 0.55f);
                var worded = foot - top >= word * CardCap + dots + small + 9f;
                if (worded && still) CardSay(g, tall ? wordText : place, word, tall ? tint : CardMuted, right, top + word * CardCap, 1, room);
                var gripLine = foot - small;
                CardMeter(g, new RectangleF(x, gripLine, room, small), use, GripColour(grip), limit, pass: pass);
                var between = worded ? top + word * CardCap : top;
                CardMeter(g, new RectangleF(x, between + (gripLine - between - dots) * 0.6f, room, dots), value, tint, cold, hot, pass);
                return;
            }

            var quiet = tint == CardText && !_shadow ? Color.FromArgb(0xd6, 0xd1, 0xc9) : tint;
            var named = label * 0.9f;
            var gripText = T.Get("tyrecard.grip");
            if (r.Height > r.Width * 1.3f)
            {
                // A tall cell: everything on a row of its own, the meters thicker, so the height is used.
                var across = width / 12f;
                var fine = width / 18f;
                var thick = r.Height > r.Width * 1.65f ? 3 : 2;
                var says = Math.Max(9f, Math.Min(18f, width * 0.13f));
                label = Math.Max(7f, Math.Min(13f, width * 0.095f));
                named = label;
                var content = label * CardCap + says * CardCap + across * thick + label * CardCap + fine * 2f;
                var tallest = Math.Min(width / widest, (r.Height - pad * 2f - content) * 0.5f);
                var gap5 = (r.Height - pad * 2f - content - tallest) / 5f;
                var at = r.Top + pad + label * CardCap;
                if (still) CardMono(g, place, label, CardMuted, left, at, -1, width);
                at += gap5 + tallest;
                Number(tallest, at);
                at += gap5 * 0.8f + says * CardCap;
                if (still) CardSay(g, wordText, says, quiet, left, at, -1, width);
                at += gap5 * 0.8f;
                CardMeter(g, new RectangleF(left, at, width, across * thick), value, tint, cold, hot, pass, thick);
                at = r.Bottom - pad - fine * 2f;
                CardMeter(g, new RectangleF(left, at, width, fine * 2f), use, GripColour(grip), limit, pass: pass, rows: 2);
                if (!still) return;
                at -= gap5 * 0.6f;
                if (CardMono(g, gripText, named, CardMuted, left, at, -1, width) <= 0f) CardMono(g, T.Get("tyrecard.grip.short"), named, CardMuted, left, at, -1, width);
                return;
            }

            // The demo's cell: the row of words, the degrees, the meter, the grip.
            var meter = Math.Max(4f, Math.Min(18f, Math.Min(width / 12f, r.Height * 0.1f)));
            var thin = Math.Max(2.5f, meter * 0.52f);
            var free = r.Height - pad * 2f - label * CardCap - meter - thin;
            var number = Math.Min(free * 0.66f, width / widest);
            var gap = Math.Min((free - number) / 3f, number * 0.5f);
            // A cell with height to spare keeps its rows together, in the middle.
            var spare = free - number - gap * 3f;
            var line = r.Top + pad + spare / 2f + Math.Max(label, word * 0.9f) * CardCap;
            if (still)
            {
                // The word first (it is the news); the place takes what it leaves, or two letters.
                var wordWidth = SuspensionLabelWidth(g, wordText, FontOf(word, false));
                var fits = CardMonoWidth(g, place, label) + wordWidth + label * 0.8f <= width + wordWidth * 0.18f;
                var placed = CardMono(g, fits ? place : T.Get(SuspensionWheelKeys[wheel]), label, CardMuted, left, line, -1, width * 0.6f);
                CardSay(g, wordText, word, quiet, right, line, 1, width - placed - label * 0.5f);
            }
            line += gap * 0.95f + number;
            Number(number, line);
            line += gap;
            CardMeter(g, new RectangleF(left, line, width, meter), value, tint, cold, hot, pass);
            line = r.Bottom - pad - spare / 2f - thin;
            // The grip in use, named where its name fits beside at least half the row.
            var gripWidth = CardMonoWidth(g, gripText, named);
            if (gripWidth > width * 0.52f)
            {
                gripText = T.Get("tyrecard.grip.short");
                gripWidth = CardMonoWidth(g, gripText, named);
            }
            var from = left;
            if (gripWidth <= width * 0.58f && named >= 6.5f)
            {
                if (still) CardMono(g, gripText, named, CardMuted, left, line + thin / 2f + named * CardCap / 2f, -1, gripWidth + 1f);
                from += gripWidth + named * 0.7f;
            }
            CardMeter(g, new RectangleF(from, line, right - from, thin), use, GripColour(grip), limit, pass: pass);
        }
    }
}
