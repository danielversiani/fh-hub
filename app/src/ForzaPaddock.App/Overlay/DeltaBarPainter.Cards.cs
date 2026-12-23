using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The delta bar's two models in the cards' language (2026-12-19, after the demo the owner approved: "04 Delta" and "Delta e
    /// setores · formato largo"): the card's own frame, the numbered label with the reference's name, a ruler of dots lit
    /// from the centre to the gap, the limits, the gap big in dots and, on the wide one, the gap of each sector. They take
    /// the player's scale, reference, decimals, lighting and colours; a colour still as shipped takes the cards' own tone.
    /// </summary>
    internal static partial class DeltaBarPainter
    {
        /// <summary>The frame of a card model on whole pixels: its textures are slow anywhere else (<see cref="BoxBackground"/>).</summary>
        private static void PaintFrame(Graphics g, RectangleF area, DeltaBarDesign d, BoxStyle box, float offsetX, float offsetY, float scale)
        {
            var left = (float)Math.Round(area.Left + offsetX);
            var top = (float)Math.Round(area.Top + offsetY);
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            BoxBackground.Paint(g, new RectangleF(left, top, (float)Math.Round(d.CanvasWidth * scale), (float)Math.Round(d.Height * scale)), box, scale);
            g.Restore(state);
        }

        private static FontFamily? _cardLabels, _cardFigures, _cardDots;

        /// <summary>The cards' label face (Space Mono), or the bar's own when it would not load.</summary>
        private static FontFamily CardLabelFace => _cardLabels ??= BoxFonts.Family("Space Mono") ?? RegularLabels;
        private static FontFamily CardFigures => _cardFigures ??= BoxFonts.Family("Barlow Condensed SemiBold") ?? CondensedNumbers;
        private static FontFamily CardDots => _cardDots ??= EmbeddedFonts.Named("Doto Black") ?? CardFigures;

        private sealed partial class Canvas
        {
            /// <summary>The demo's label: 10 units, .14 em of air.</summary>
            private const float LabelSize = 10f, LabelAir = 0.14f;
            /// <summary>A ruler's step and dot (the demo's 10 px cells).</summary>
            private const float Cell = 10f, Dot = 5.8f;
            /// <summary>The gap is drawn in dots from this height on, in pixels (the cards' rule): under it the dots melt.</summary>
            private const float DotsFrom = 22f;
            /// <summary>The height of a figure of each face, as a share of its size.</summary>
            private static readonly Dictionary<string, float> Caps = new Dictionary<string, float>();

            /// <summary>Pixels to a unit of the drawing.</summary>
            public float Pixels { get; set; } = 1f;

            // ---- Tones: the player's colours, or the cards' where his are still the shipped ones ----

            private static readonly Color ShippedWhite = Color.FromArgb(255, 255, 255, 255);
            private static readonly Color ShippedAccent = SpeedoPainter.ColourOf(new DeltaBarDesign().accentColour);
            private Color Ink => _text == ShippedWhite ? BoxPainter.CardText : _text;
            /// <summary>The quiet text; nearly the full one where there is no card to be quiet on.</summary>
            private Color Muted => SeeThrough ? WithAlpha(Ink, 0.85f) : _text == ShippedWhite ? BoxPainter.CardGrey : WithAlpha(_text, 0.66f);
            private Color Estimated => _accent == ShippedAccent ? BoxPainter.CardText : _accent;
            private Color Unlit => _scale == ShippedWhite ? Color.FromArgb(SeeThrough ? 120 : 56, 255, 246, 236) : WithAlpha(_scale, SeeThrough ? 0.5f : 0.28f);
            /// <summary>No card behind, or a faint one: the texts and the dots take the player's outline (the soft shadow by default).</summary>
            private bool SeeThrough => _d.Box.TextNeedsShadow;

            private Color Tone(float? gap, int decimals)
            {
                if (!gap.HasValue) return Muted;
                if (DeltaText.IsZero(gap.Value, decimals)) return Ink;
                return gap.Value < 0f ? _faster : _slower;
            }

            // ---- The two cards ----

            /// <summary>
            /// "04 Delta": label and reference, the ruler, the limits and the gap; with two references (2026-12-20), the session
            /// best's row under them: its name and gap on a line, then a slimmer ruler whose dots stand under the upper one's.
            /// </summary>
            private void DrawCard()
            {
                X0 = 20f;
                X1 = _w - 20f;
                var two = _d.CardTwoRows;
                var main = Upper;
                // The rows under the upper reference's start this much lower.
                var below = two ? DeltaBarDesign.CardSecondRow : 0f;
                if (_small)
                {
                    // Too small for the label and the limits: the ruler and the gap take all of the card.
                    DotRuler(main, 33f, 13f);
                    if (Moving) BigGap(main, Mid, 84f, 60f, _w - 32f);
                    if (two)
                    {
                        // The session best's slim ruler and its gap, big enough to read without its name.
                        DotRuler(_r.Session, 124f, 8f, SlimDot * SmallSlim);
                        if (Moving) SmallGap(_r.Session, Mid, 150f, 30f, Align.Centre);
                    }
                    if (_d.cardEstimate && Moving) Centred(Estimate, CardFigures, 26f, Mid, 134f + below, Align.Centre, Estimated);
                    return;
                }
                Header(_w - 16f, estimate: false);
                DotRuler(main, 48f, 13f);
                if (Still && _d.scaleNumbers)
                {
                    Label(Limit(-1f), 16f, 93f, Align.Left, Muted);
                    Label(Limit(1f), _w - 16f, 93f, Align.Right, Muted);
                }
                if (Moving) BigGap(main, Mid, 92f, 40f, 250f);
                if (two)
                {
                    if (Still) Rule(119f);
                    // Its name on the left, as the header's is on the right; its gap at the right end, in the sectors' figures.
                    var room = _w - 32f - Advance(_d.decimals == 3 ? "−0.000" : "−0.00", CardFigures, 22f, 0f) - 18f;
                    if (Still && _d.showNames) Label(Fit(SessionName(), room), 16f, 136f, Align.Left, _r.Session == null ? Muted : Ink);
                    if (Moving) SmallGap(_r.Session, _w - 16f, 136f, 22f, Align.Right);
                    DotRuler(_r.Session, 157f, 7f, SlimDot);
                }
                if (!_d.cardEstimate) return;
                if (Still)
                {
                    Rule(119f + below);
                    Label(Fit(EstimateTitle(source: true), _w - 110f), 16f, 134f + below, Align.Left, Muted);
                }
                if (Moving) Centred(Estimate, CardFigures, 20f, _w - 16f, 134f + below, Align.Right, Estimated);
            }

            /// <summary>The thin line between a card's rows.</summary>
            private void Rule(float y)
            {
                using (var pen = new Pen(Color.FromArgb(36, 255, 255, 255), 1f / Math.Max(0.5f, Pixels))) _g.DrawLine(pen, 16f, y, _w - 16f, y);
            }

            /// <summary>The slimmer row's dots: a little over half the upper ruler's, on the same steps, so the two zeros and scales line up.</summary>
            private const float SlimDot = 3.8f;

            /// <summary>How much bigger the slim dots are on a card too small for its names: at half size they would be under 2 px.</summary>
            private const float SmallSlim = 1.3f;

            /// <summary>
            /// The reference of the card's upper row: with two references, the one the player picked, even before it has a lap here
            /// (the row then waits, greyed); with one, that one or the session best (<see cref="DeltaBarReading.Main"/>).
            /// </summary>
            private RefGap? Upper => _d.CardTwoRows ? _r.Top : _r.Main;

            /// <summary>"vs. melhor da sessão", the name of the second row.</summary>
            private string SessionName() => Marked(T.Get(_r.Session == null || _r.Session.IsLap ? "deltabar.vs.Session" : "deltabar.vs.SessionRun"), _r.Session).ToUpper(T.Culture);

            /// <summary>The second row's gap: in the sectors' condensed figures, in its colour, "—" greyed before the session's first lap.</summary>
            private void SmallGap(RefGap? gap, float x, float middle, float size, Align align)
            {
                var text = DeltaText.Gap(gap?.Delta, _d.decimals, T.Culture);
                Centred(text, CardFigures, size, x, middle, align, gap == null ? WithAlpha(Muted, 0.65f) : Tone(gap.Delta, _d.decimals));
            }

            /// <summary>
            /// "Delta e setores": the same on one line, then the gap of each sector; with two references (2026-12-20), a slimmer
            /// line under it for the session best: its ruler under the upper one, its gap under the big one, its name at the right.
            /// </summary>
            private void DrawCardWide()
            {
                var main = Upper;
                var two = _d.CardTwoRows;
                // With two references the sectors are the upper one's: they wait with it, not show the session's under its name.
                var sectors = _r.SectorsFor(two);
                // The columns of the sectors, from the right.
                var column = _small ? 64f : 47f;
                var between = _small ? 10f : 15f;
                var first = _w - 16f - column * SectorState.Count - between * (SectorState.Count - 1);
                // The upper line keeps the place it has alone (the card only grows under it).
                var top = _d.Height - (two ? DeltaBarDesign.CardWideSecondRow : 0f);
                var middle = _small ? top / 2f : 70f;
                X0 = 16f;
                X1 = _small ? 296f : 356f;
                if (!_small) Header(_w - 16f, _d.cardEstimate);
                var limits = !_small && _d.scaleNumbers;
                DotRuler(main, limits ? middle - 6f : middle, 13f);
                if (Still && limits)
                {
                    Label(Limit(-1f), X0, middle + 22f, Align.Left, Muted, 9f);
                    Label(Limit(1f), X1, middle + 22f, Align.Right, Muted, 9f);
                }
                var room = first - X1;
                if (Moving) BigGap(main, X1 + room / 2f, middle, _small ? 50f : 40f, room - 20f);
                for (var k = 0; k < SectorState.Count; k++)
                {
                    var x = first + column / 2f + k * (column + between);
                    if (Still) SectorLabel(k, x, _small ? middle - 25f : middle - 17f, k == sectors.Current);
                    if (!Moving) continue;
                    var gap = sectors.Gaps[k];
                    // Two decimals, as in the demo: three columns have no room for more, and the big gap has the player's.
                    var text = DeltaText.Gap(gap, 2, T.Culture);
                    var size = Shrunk(text, CardFigures, _small ? 34f : 26f, column + between * 0.6f);
                    var colour = gap.HasValue ? Tone(gap, 2) : WithAlpha(Muted, 0.65f);
                    // The lap before's, until this lap's replaces it (2026-12-20): in its colour, dimmer and a little smaller (an
                    // outline keeps a dim figure dark over the sky: the size tells them apart too, not the light alone).
                    if (gap.HasValue && sectors.Held[k])
                    {
                        colour = WithAlpha(colour, SeeThrough ? HeldSeeThrough : HeldOnCard);
                        size *= HeldSize;
                    }
                    Centred(text, CardFigures, size, x, _small ? middle + 13f : middle + 9f, Align.Centre, colour);
                }
                if (!two) return;
                var second = _small ? top + 4f : top + 14f;
                if (Still && !_small) Rule(top - 8f);
                DotRuler(_r.Session, second, 7f, _small ? SlimDot * SmallSlim : SlimDot);
                if (Moving) SmallGap(_r.Session, X1 + room / 2f, second, _small ? 34f : 24f, Align.Centre);
                if (Still && !_small && _d.showNames) Label(Fit(SessionName(), _w - 16f - first + 8f), _w - 16f, second, Align.Right, _r.Session == null ? Muted : Ink);
            }

            /// <summary>How bright a held sector's gap is (the lap before's), on a card and with no card behind.</summary>
            private const float HeldOnCard = 0.42f, HeldSeeThrough = 0.5f;
            /// <summary>A held sector's gap, as a share of a new one's size.</summary>
            private const float HeldSize = 0.8f;

            /// <summary>"S2", and beside it the accent's dot while the car is in it (the letter also turns light: not by colour alone).</summary>
            private void SectorLabel(int k, float x, float middle, bool current)
            {
                var size = _small ? 14f : 10f;
                var text = "S" + (k + 1).ToString(CultureInfo.InvariantCulture);
                var width = Advance(text, CardLabelFace, size, LabelAir, FontStyle.Bold);
                var dot = size * 0.62f;
                var shift = current ? (dot + 4f) / 2f : 0f;
                Label(text, x + shift, middle, Align.Centre, current ? Ink : Muted, size);
                if (current) Disc(x + shift - width / 2f - 4f - dot / 2f, middle, dot, BoxPainter.CardAccent);
            }

            // ---- The parts ----

            /// <summary>The card's first row: its number and name, what the gap is to, and between them the estimated lap when asked.</summary>
            private void Header(float right, bool estimate)
            {
                const float middle = 18.5f;
                var title = Core.Look.CardLabels.Number(BoxKind.Delta) + " " + T.Get("card.Delta").ToUpper(T.Culture);
                var left = 16f + LabelWidth(title) + 18f;
                // The estimated lap keeps its room: a long name (another player's) is what gets shorter.
                const float value = 62f;
                var label = estimate ? EstimateTitle(source: false) : "";
                var width = estimate ? LabelWidth(label) : 0f;
                var kept = estimate ? width + 8f + value + 18f : 0f;
                var name = _d.showNames ? Fit(ReferenceName().ToUpper(T.Culture), right - left - kept) : "";
                if (Still)
                {
                    Label(title, 16f, middle, Align.Left, Muted);
                    if (name.Length > 0) Label(name, right, middle, Align.Right, Upper == null ? Muted : Ink);
                }
                if (!estimate) return;
                var end = name.Length > 0 ? right - LabelWidth(name) - 18f : right;
                if (left + width + 8f + value > end) return;
                var x = (left + end - width - 8f - value) / 2f;
                if (Still) Label(label, x, middle, Align.Left, Muted);
                if (Moving) Centred(Estimate, CardFigures, 18f, x + width + 8f, middle, Align.Left, Estimated);
            }

            private string Estimate => _r.Estimate.HasValue ? DeltaText.LapTime(_r.Estimate.Value, T.Culture) : DeltaText.Dashes(3, T.Culture);

            private string EstimateTitle(bool source)
            {
                var title = T.Get(_r.EstimateIsLap ? "deltabar.estimate" : "deltabar.estimateFinish");
                return source && _r.EstimateFrom.HasValue ? title + " · " + T.Get("deltabar.from." + _r.EstimateFrom.Value) : title;
            }

            /// <summary>"vs. melhor volta": the reference the gap is to, or that there is none yet.</summary>
            private string ReferenceName() => Marked(ReferenceNameAlone(), Upper);

            private string ReferenceNameAlone()
            {
                var main = Upper;
                // With two references the upper row keeps its name while it waits for a lap: the session's row says the rest.
                if (main == null) return _d.CardTwoRows ? T.Get("deltabar.vs." + _r.TopKind) : T.Get("deltabar.vs.none");
                var run = main.IsLap ? "" : "Run";
                if (!_d.CardTwoRows && _r.MainIsSession) return T.Get("deltabar.vs.Session" + run);
                var driver = main.Source?.Driver ?? "";
                if (_r.TopKind == DeltaTop.Imported && driver.Length > 0) return T.Format("deltabar.vs.ImportedBy", driver);
                return T.Get("deltabar.vs." + _r.TopKind + run);
            }

            /// <summary>"−1,0 S", an end of the ruler.</summary>
            private string Limit(float side) => DeltaText.Gap(side * Range, 1, T.Culture) + " S";

            /// <summary>
            /// The ruler of dots: the same number on each side of the centre line, lit from it to the gap. The last one lit is
            /// as bright as its share, so a gap that moves less than a dot still shows. Past the scale the end dots pulse.
            /// </summary>
            private void DotRuler(RefGap? gap, float middle, float tall, float dot = Dot)
            {
                var side = (int)Math.Round(Half / Cell);
                if (Still)
                {
                    var unlit = gap == null ? WithAlpha(Unlit, 0.7f) : Unlit;
                    for (var i = 0; i < side; i++)
                    {
                        Disc(Mid - (i + 0.5f) * Cell, middle, dot, unlit);
                        Disc(Mid + (i + 0.5f) * Cell, middle, dot, unlit);
                    }
                    if (SeeThrough && _outline != DeltaOutline.None)
                        using (var shadow = new SolidBrush(Color.FromArgb(130, 0, 0, 0))) _g.FillRectangle(shadow, Mid - 2f, middle - tall - 1f, 4f, tall * 2f + 2f);
                    using (var line = new SolidBrush(gap == null ? Muted : Ink)) _g.FillRectangle(line, Mid - 1f, middle - tall, 2f, tall * 2f);
                }
                if (!Moving || gap == null || DeltaText.IsZero(gap.Delta, _d.decimals)) return;
                var way = Math.Sign(gap.Delta);
                var length = Math.Min(1f, Math.Abs(gap.Delta) / Range) * side;
                var past = Math.Abs(gap.Delta) > Range;
                var pulse = 0.35f + 0.65f * (float)Math.Abs(Math.Sin(_time * 5.0));
                var colour = Tone(gap.Delta, _d.decimals);
                using (var brush = new SolidBrush(colour))
                    for (var i = 0; i < length; i++)
                    {
                        var alpha = Math.Min(1f, length - i) * Lighting((i + 1f) / length, length - i);
                        if (past && i >= side - 3) alpha = pulse;
                        if (alpha < 0.04f) continue;
                        brush.Color = WithAlpha(colour, alpha);
                        _g.FillEllipse(brush, Mid + way * (i + 0.5f) * Cell - dot / 2f, middle - dot / 2f, dot, dot);
                    }
            }

            /// <summary>How bright a dot is, by the player's choice: a little brighter toward the gap, all the same, or only the tip.</summary>
            private float Lighting(float share, float fromTip)
            {
                switch (_d.Light)
                {
                    case DeltaLight.Even: return 1f;
                    case DeltaLight.Tip: return fromTip <= 4f ? 1f - Math.Max(0f, fromTip - 1f) / 4f : 0f;
                    default: return 0.5f + 0.5f * Math.Min(1f, share);
                }
            }

            /// <summary>The gap, centred on a point: in dots while they read, steady while its digits change.</summary>
            private void BigGap(RefGap? gap, float x, float middle, float size, float room)
            {
                var text = DeltaText.Gap(gap?.Delta, _d.decimals, T.Culture);
                var family = size * CapOf(CardDots) * Pixels >= DotsFrom ? CardDots : CardFigures;
                // The size comes from a usual gap's width first, so the number never breathes as its digits change.
                size = Shrunk(_d.decimals == 3 ? "−0.000" : "−0.00", family, size, room);
                size = Shrunk(text, family, size, room);
                Centred(text, family, size, x, middle, Align.Centre, Tone(gap?.Delta, _d.decimals));
            }

            /// <summary>The size a text fits its room at: this one, or a smaller one in half units (few sizes, so few outlines kept).</summary>
            private float Shrunk(string text, FontFamily family, float size, float room)
            {
                var width = Advance(text, family, size, 0f);
                return width <= room ? size : (float)Math.Floor(size * room / width * 2f) / 2f;
            }

            /// <summary>A figure's height as a share of the size, measured once per face.</summary>
            private float CapOf(FontFamily family)
            {
                if (Caps.TryGetValue(family.Name, out var cap)) return cap;
                // Measured on the face itself, at no size of the bar's (Norm asks for it).
                RectangleF ink;
                using (var path = new GraphicsPath())
                {
                    DotFace.AddString(path, "0", family, Available(family, FontStyle.Regular), 100f, PointF.Empty);
                    ink = path.GetBounds();
                }
                return Caps[family.Name] = Math.Max(0.1f, ink.Height / 100f);
            }

            /// <summary>Figures with their middle at a height.</summary>
            private void Centred(string text, FontFamily family, float size, float x, float middle, Align align, Color colour) =>
                // Its middle stays at the height asked whatever the bar's text size (2026-12-20).
                Text(text, family, size, x, middle + size * _d.TextScale * CapOf(family) / 2f, align, colour, 0f, outlined: SeeThrough);

            /// <summary>The cards' small label: Space Mono in bold, letters apart, its capitals' middle at a height.</summary>
            private void Label(string text, float x, float middle, Align align, Color colour, float size = LabelSize) =>
                Text(Spaced(text), CardLabelFace, size, x, middle + size * 0.35f, align, colour, LabelAir, outlined: SeeThrough, style: FontStyle.Bold);

            private float LabelWidth(string text) => Advance(Spaced(text), CardLabelFace, LabelSize, LabelAir, FontStyle.Bold);

            /// <summary>The bar's text outlines have a narrow space, for Bahnschrift: two of them make Space Mono's.</summary>
            private static string Spaced(string text) => text.Replace(" ", "  ");

            /// <summary>A label cut to its room, with an ellipsis (another player's name can be any length).</summary>
            private string Fit(string text, float room)
            {
                if (LabelWidth(text) <= room) return text;
                // The "!" of another condition stays when the name does not (as in Cut).
                var end = text.EndsWith(" !", StringComparison.Ordinal) ? "… !" : "…";
                if (end.Length > 1) text = text.Substring(0, text.Length - 2);
                while (text.Length > 1 && LabelWidth(text + end) > room) text = text.Substring(0, text.Length - 1).TrimEnd();
                return text + end;
            }

            private void Disc(float x, float y, float size, Color colour)
            {
                if (SeeThrough && _outline != DeltaOutline.None)
                    using (var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
                        _g.FillEllipse(shadow, x - size / 2f - 0.8f, y - size / 2f - 0.8f, size + 1.6f, size + 1.6f);
                using (var b = new SolidBrush(colour)) _g.FillEllipse(b, x - size / 2f, y - size / 2f, size, size);
            }
        }
    }
}
