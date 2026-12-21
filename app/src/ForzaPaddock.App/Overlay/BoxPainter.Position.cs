using System;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The position box (the owner's request of 2026-12-10): the place in the race ("3º", "3rd"), and for a
    /// few seconds after it changes an arrow with the places won or lost. The game sends 1 all through
    /// solo events and Rivals, and nothing of how many cars race.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// The place, its ending and the change: the app's look. In a wide, short box (the HUD preset's, about
        /// one times row tall) a row like the times box's; otherwise the title over the big place.
        /// </summary>
        private static void Position(Graphics g, Rectangle r, Frame f)
        {
            if (r.Width >= r.Height * 3.5f)
            {
                PositionRow(g, r, f);
                return;
            }
            var hud = f.Hud;
            var h = (float)r.Height;
            var pad = Pad(r);
            Title(g, r, T.Get("hud.position.title"));
            // Under the title's line as Title() draws it (2026-12-21: from 10 px, none in a box too low; TitleBottom).
            var top = TitleBottom(r) + Math.Max(2f, h * 0.04f);
            var bottom = r.Bottom - pad * 0.8f;
            var cap = Math.Max(6f, bottom - top);
            // The place in a card's dots, its ending and the change in the plain numbers (2026-12-19).
            var bigFace = BigFace(cap);
            var face = DisplayFace;
            var left = r.Left + pad;
            var room = r.Width - pad * 2f;
            var known = hud.InEvent && hud.Position > 0;
            var number = known ? hud.Position.ToString(CultureInfo.InvariantCulture) : "–";
            var ending = known ? Ordinal(hud.Position) : "";
            var change = known && Options.positionChange && hud.PositionChangedRecently && hud.PositionChange != 0 ? hud.PositionChange : 0;
            var changeText = change > 0 ? "+" + change.ToString(CultureInfo.InvariantCulture) : change < 0 ? "−" + (-change).ToString(CultureInfo.InvariantCulture) : "";

            // The ending small and raised, the change beside it: all of it fits the box's width. "º" is a small
            // raised sign of its own, drawn at the figures' size; "st", "nd"... are made small and raised to their top.
            const float changeShare = 0.5f;
            var endingShare = T.Portuguese ? 1f : 0.46f;
            var gap = T.Portuguese ? 0f : 0.06f;
            float Wide(Face figures) => OutlineWidth(figures, number, cap, 0f, false, 1f) + cap * gap + OutlineWidth(face, ending, cap * endingShare, 0f, false, 1f) +
                        (change != 0 ? cap * 0.35f + cap * changeShare * 1.1f + OutlineWidth(face, changeText, cap * changeShare, 0f, true, 1f) : 0f);
            var width = Wide(bigFace);
            if (width > room && width > 0f)
            {
                // Narrowed under the dots' smallest size: the plain numbers (2026-12-19).
                if (cap * room / width < DotsFrom) bigFace = face;
                cap *= Math.Min(1f, room / Wide(bigFace));
            }
            // The place changes seldom: its figures keep their own widths.
            var x = left + Figures(g, bigFace, number, cap, known ? Text : Muted, left, bottom, tabular: false) + cap * gap;
            if (ending.Length > 0)
            {
                var endingCap = cap * endingShare;
                x += Figures(g, face, ending, endingCap, Muted, x, bottom - (cap - endingCap), tabular: false);
            }
            if (change == 0) return;
            var colour = change > 0 ? Good : Bad;
            var arrow = cap * changeShare;
            x += cap * 0.35f;
            Triangle(g, new PointF(x + arrow * 0.5f, bottom - cap / 2f), arrow, change > 0, colour);
            Figures(g, face, changeText, cap * changeShare, colour, x + arrow * 1.1f, bottom - cap / 2f + cap * changeShare / 2f);
        }

        /// <summary>
        /// The place as one of the times box's rows (sized like them in the HUD preset): the quiet label on the
        /// left, on the place's baseline; the place on the right, its ending small; for a few seconds after a
        /// change, the arrow and "+1"/"−1" before it.
        /// </summary>
        private static void PositionRow(Graphics g, Rectangle r, Frame f)
        {
            var hud = f.Hud;
            var pad = Pad(r);
            // As far in as the times box's rows (its pad at the HUD preset's sizes), so the two line up there.
            var side = Math.Max(pad, Math.Min(14f, r.Height * 0.36f));
            var left = r.Left + side;
            var right = r.Right - side;
            // About one of the times box's rows in the HUD preset (0.036 of the screen against its 0.125 / 4).
            var rowH = Math.Min(r.Height - pad, r.Height * 0.8f);
            var font = FontOf(Math.Max(7f, Math.Min(18f, rowH * 0.36f)), false);
            var cap = Math.Max(6f, rowH * 0.46f);
            var face = DisplayFace;
            var label = T.Get("hud.position.legacy");
            var known = hud.InEvent && hud.Position > 0;
            var number = known ? hud.Position.ToString(CultureInfo.InvariantCulture) : "–";
            var ending = known ? Ordinal(hud.Position) : "";
            var change = known && Options.positionChange && hud.PositionChangedRecently && hud.PositionChange != 0 ? hud.PositionChange : 0;
            var changeText = change > 0 ? "+" + change.ToString(CultureInfo.InvariantCulture) : change < 0 ? "−" + (-change).ToString(CultureInfo.InvariantCulture) : "";

            // As in the big layout: "º" is a raised sign of its own at the figures' size; "st", "nd"... small and raised.
            var endingShare = T.Portuguese ? 1f : 0.46f;
            var endingGap = T.Portuguese ? 0f : 0.06f;
            const float changeShare = 0.8f, arrowShare = 0.62f, arrowGap = 0.15f, changeGap = 0.45f;
            float PlaceWidth(float c) => OutlineWidth(face, number, c, 0f, false, 1f) + c * endingGap + OutlineWidth(face, ending, c * endingShare, 0f, false, 1f);
            float ChangeWidth(float c) => change == 0 ? 0f : c * arrowShare + c * arrowGap + OutlineWidth(face, changeText, c * changeShare, 0f, true, 1f) + c * changeGap;
            // The label, the change and the place must fit side by side: the figures get smaller first.
            var labelWidth = g.MeasureString(label, font).Width;
            var needed = labelWidth + cap * 0.5f + ChangeWidth(cap) + PlaceWidth(cap);
            if (needed > right - left && needed > labelWidth) cap *= Math.Max(0.5f, (right - left - labelWidth) / (needed - labelWidth));

            var bottom = r.Top + r.Height / 2f + cap / 2f;
            OnBaseline(g, label, font, Muted, left, bottom);
            var x = right - PlaceWidth(cap);
            var start = x;
            x += Figures(g, face, number, cap, known ? Text : Muted, x, bottom, tabular: false) + cap * endingGap;
            if (ending.Length > 0)
            {
                var endingCap = cap * endingShare;
                Figures(g, face, ending, endingCap, Muted, x, bottom - (cap - endingCap), tabular: false);
            }
            if (change == 0) return;
            var colour = change > 0 ? Good : Bad;
            var changeCap = cap * changeShare;
            var at = start - ChangeWidth(cap);
            var arrow = cap * arrowShare;
            Triangle(g, new PointF(at + arrow / 2f, bottom - cap / 2f), arrow, change > 0, colour);
            Figures(g, face, changeText, changeCap, colour, at + arrow + cap * arrowGap, bottom - (cap - changeCap) / 2f);
        }

        /// <summary>
        /// The position like the game's own row "Position 1": a grey plate, the label on the left, the place on
        /// the right; a small arrow before it for a few seconds after a change (the game has none).
        /// </summary>
        private static void PositionLegacy(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            var hud = f.Hud;
            // The box's background picture (2026-12-14) under the plate, the soft shadow over it.
            BoxBackground.PaintPicture(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            if (style.Fill == BoxFill.Shadow) BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style, picture: false);
            var fill = LegacyPlateOf(style);
            // About as tall as the times box's rows at the HUD preset's sizes: most of the box's height, kept to a fifth of its width.
            // At the top of the box, so it reads as the next row under the times box, as in the game.
            var plateH = Math.Min(r.Height * 0.8f, r.Width / 5.5f);
            var plate = new RectangleF(r.Left, r.Top, r.Width, plateH);
            var known = hud.InEvent && hud.Position > 0;
            var number = known ? hud.Position.ToString(CultureInfo.InvariantCulture) : "–";
            var cap = plateH * LegacyCap;
            LegacyRow(g, plate, cap, fill, T.Get("hud.position.legacy"), number, false, Color.White);
            var change = known && Options.positionChange && hud.PositionChangedRecently ? hud.PositionChange : 0;
            if (change == 0) return;
            var width = OutlineWidth(LegacyFace, number, cap, cap * LegacyWeight, true, LegacyFigureSqueeze);
            var right = plate.Right - plateH * LegacyRightIn - width - cap * 0.45f;
            var size = cap * 0.8f;
            var saved = _shadow;
            _shadow = true;
            Triangle(g, new PointF(right - size / 2f, plate.Top + plate.Height / 2f), size, change > 0, change > 0 ? Good : Bad);
            _shadow = saved;
        }
    }
}
