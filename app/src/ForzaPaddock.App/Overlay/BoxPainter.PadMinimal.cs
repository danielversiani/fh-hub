using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The controller boxes (the owner, 2026-12-12): the player's own inputs (<see cref="Frame.Pad"/>) and
    /// the ghost's (<see cref="Frame.GhostPad"/>), in the look chosen. The DualSense and Xbox drawings are in
    /// BoxPainter.PadLooks.cs; here the choice of look and the minimal one, which the owner asked as "um mais
    /// simples e minimalista que priorize mais a informação do que estética. Pra ficar fácil de ver os inputs".
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The percentages (0–100), made once, so drawing the box makes no strings.</summary>
        private static readonly string[] PadPercents = new string[101];

        /// <summary>The gears as the box writes them (0 = R, 11 = N), made once.</summary>
        private static readonly string[] PadGears = new string[12];

        /// <summary>The dark label on a lit chip.</summary>
        private static readonly Color PadInk = Color.FromArgb(0x0d, 0x0f, 0x10);

        /// <summary>An unlit chip's fill: a faint plate that still shows where the button is.</summary>
        private static readonly Color PadChipOff = Color.FromArgb(26, 255, 255, 255);

        /// <summary>
        /// A controller box: the look its option asks for (Auto follows the controller read; the ghost's Auto
        /// the player's box's look, so the two match side by side), with the caption of its empty state. The
        /// minimal look always sits on the boxes' background; the controller drawings only when its option asks.
        /// </summary>
        private static void PadBox(Graphics g, Rectangle r, Frame f, BoxStyle style, bool ghost)
        {
            var o = Options;
            var v = ghost ? f.GhostPad : f.Pad;
            var look = ghost ? o.ResolveGhostPadLook(f.Pad.Family) : o.ResolvePadLook(f.Pad.Family);
            // A build without a photo's pictures (app/README.md) draws that controller instead, Auto included.
            if (look == PadLook.DualSensePhoto && !ForzaPaddock.App.Pad.PadPhotoArt.Shipped) look = PadLook.DualSense;
            if (look.IsXboxPhoto() && !ForzaPaddock.App.Pad.XboxPhotoArt.Shipped) look = PadLook.Xbox;
            var caption = v.Source != PadSource.None ? ""
                : T.Get(ghost ? "padbox.noGhost" : o.PadSource == PadSourceChoice.Game ? "padbox.noGame" : "padbox.noController");
            var area = new RectangleF(0f, 0f, r.Width, r.Height);
            if (look == PadLook.Minimal)
            {
                BoxBackground.Paint(g, area, style);
                PadMinimal(g, r, v, ghost, caption);
                return;
            }
            // The box's background picture (2026-12-14) shows even when the drawing floats over the game.
            if (ghost ? o.ghostPadBackground : o.padBackground) BoxBackground.Paint(g, area, style);
            else BoxBackground.PaintPicture(g, area, style);
            var colours = new PadColours(PadColour(o.padHighlight), PadColour(o.padFace), o.PadGlow, ghost, caption);
            if (look == PadLook.DualSensePhoto) PadDualSensePhoto(g, area, v, colours);
            else if (look == PadLook.DualSense) PadDualSense(g, area, v, colours);
            else if (look == PadLook.XboxPhotoBlack) PadXboxPhotoBlack(g, area, v, colours);
            else if (look == PadLook.XboxPhotoWhite) PadXboxPhotoWhite(g, area, v, colours);
            else PadXbox(g, area, v, colours);
        }

        /// <summary>An option's "#RRGGBB" as a colour (white when it is not one).</summary>
        private static Color PadColour(string hex) =>
            Core.Look.AppLook.TryParse(hex, out var rgb) ? Color.FromArgb(255, Color.FromArgb(rgb)) : Color.White;

        private static string PadPercent(float value01)
        {
            var n = (int)Math.Round(Math.Max(0f, Math.Min(1f, float.IsNaN(value01) ? 0f : value01)) * 100f);
            return PadPercents[n] ??= n.ToString(CultureInfo.InvariantCulture);
        }

        private static string PadGear(int gear)
        {
            if (gear < 0 || gear >= PadGears.Length) return "–";
            return PadGears[gear] ??= gear == 0 ? "R" : gear == GearFlash.Neutral ? "N" : gear.ToString(CultureInfo.InvariantCulture);
        }

        // ---- The minimal look ----

        /// <summary>
        /// The minimal look, information first: on the left the two triggers as bars filling up, the brake
        /// (LT / L2) red and the throttle (RT / R2) lime, each with its percentage under it; on the right the
        /// steering as a bar from the middle with its value, the gear large, the handbrake and clutch as chips
        /// lit when on, and for a real controller the right stick as a dot in a square and the buttons as chips
        /// named for its family (✕ ○ □ △ drawn as shapes on a DualSense), lit while pressed. The game's and the
        /// ghost's values have no other buttons: two chips light at each gear change instead, with what they
        /// mean written (on the ghost's, two arrows beside its purple tag). With nothing to show, only the caption.
        /// </summary>
        private static void PadMinimal(Graphics g, Rectangle r, in PadInputs v, bool ghost, string caption)
        {
            float w = r.Width, h = r.Height;
            var margin = Math.Max(4f, Math.Min(16f, Math.Min(w, h) * 0.065f));
            var c = new RectangleF(r.Left + margin, r.Top + margin, Math.Max(1f, w - 2f * margin), Math.Max(1f, h - 2f * margin));
            if (_cards && h >= 110f && w >= 150f)
            {
                // The card's numbered label over it (2026-12-19).
                CardLabel(g, r);
                var under = CardLabelBase(r) + CardLabelSize(r) * 0.9f;
                c = new RectangleF(c.Left, under, c.Width, Math.Max(1f, r.Bottom - margin - under));
            }
            // Everything is sized from one unit: the content's height, or less in a narrow box.
            var u = Math.Min(c.Height, c.Width * 0.6f);
            if (u < 8f) return;
            if (v.Source == PadSource.None)
            {
                var font = FontOf(Math.Max(MinWords, SoftCap(u * 0.13f, 18f)), true);
                DrawCentered(g, caption, font, Muted, c);
                return;
            }
            var controller = v.HasButtons;
            var dualSense = v.Family == PadFamily.DualSense;
            var labelFont = FontOf(Math.Max(6.5f, u * 0.085f), true);
            var valueCap = Math.Max(5f, u * 0.1f);

            // The triggers: two bars, the brake on the left like the controller's own.
            var barWidth = Math.Max(4f, u * 0.13f);
            var columnWidth = Math.Max(barWidth, SuspensionValueWidth(valueCap, false));
            var columnGap = Math.Max(3f, u * (_cards && !controller ? 0.12f : 0.06f));
            var triggers = new RectangleF(c.Left, c.Top, columnWidth * 2f + columnGap, c.Height);
            string leftName, rightName;
            if (controller)
            {
                leftName = dualSense ? "L2" : "LT";
                rightName = dualSense ? "R2" : "RT";
            }
            else
            {
                leftName = T.Get("padbox.brake");
                rightName = T.Get("padbox.throttle");
            }
            var labelLine = c.Top + labelFont.Size * SuspensionCapHeight;
            var barTop = labelLine + u * 0.06f;
            var barBottom = c.Bottom - valueCap - u * 0.07f;
            for (var i = 0; i < 2; i++)
            {
                var x = triggers.Left + i * (columnWidth + columnGap);
                var mid = x + columnWidth / 2f;
                var value = i == 0 ? v.LeftTrigger : v.RightTrigger;
                // The throttle in the player's "good" colour in both looks, like the pedals box's (2026-12-21; it was the fixed lime in the classic one).
                var colour = i == 0 ? Bad : Good;
                if (_cards) CardMono(g, i == 0 ? leftName : rightName, labelFont.Size / TextScale * 0.95f, CardMuted, mid, labelLine, 0, columnWidth + columnGap);
                else SuspensionLabel(g, i == 0 ? leftName : rightName, labelFont, Muted, mid, labelLine, 0);
                PadBar(g, new RectangleF(mid - barWidth / 2f, barTop, barWidth, Math.Max(1f, barBottom - barTop)), value, colour);
                SuspensionValue(g, PadPercent(value), "%", valueCap, value > 0.005f ? Text : Muted, mid, c.Bottom, 0);
            }

            // The rest, right of the triggers.
            var right = new RectangleF(triggers.Right + Math.Max(4f, u * 0.1f), c.Top, 0f, c.Height);
            right.Width = Math.Max(1f, c.Right - right.Left);
            var gap = Math.Max(2f, u * 0.045f);

            // The steering: a bar from the middle, with its value and the side it turns to.
            var steerHeight = u * 0.2f;
            var steerRow = new RectangleF(right.Left, right.Top, right.Width, steerHeight);
            var steerValueWidth = SuspensionValueWidth(valueCap, false) + valueCap * 0.9f;
            var track = new RectangleF(steerRow.Left, steerRow.Top + (steerHeight - u * 0.09f) / 2f, Math.Max(1f, steerRow.Width - steerValueWidth - gap), u * 0.09f);
            PadSteer(g, track, v.LeftX, v.HasSticks, controller && v.Pressed(PadButtons.LeftStick));
            var steerBottom = steerRow.Top + (steerHeight + valueCap) / 2f;
            if (v.HasSticks)
            {
                var magnitude = Math.Abs(v.LeftX);
                SuspensionValue(g, PadPercent(magnitude), "%", valueCap, Text, steerRow.Right, steerBottom, 1);
                if (magnitude >= 0.005f)
                {
                    // The side it turns to, before the value.
                    var arrow = valueCap * 0.7f;
                    var ax = steerRow.Right - SuspensionValueWidth(valueCap, false) - arrow * 0.9f;
                    PadArrow(g, new RectangleF(ax, steerBottom - valueCap + (valueCap - arrow) / 2f, arrow * 0.8f, arrow), v.LeftX < 0f ? 3 : 1, Text);
                }
            }
            else SuspensionValue(g, "–", "", valueCap, Muted, steerRow.Right, steerBottom, 1);

            // The gear large, in one figure's room ("10" shrinks into it), the handbrake and the clutch beside
            // it and a real controller's right stick at the end.
            var middleTop = steerRow.Bottom + gap;
            var middleHeight = 0.36f * u;
            var gearCap = middleHeight * 0.8f;
            var gear = PadGear(v.HasGame ? v.Gear : -1);
            var gearFace = BigFace(gearCap);
            var gearRoom = OutlineWidth(gearFace, "8", gearCap, 0f, true, 1f);
            var gearWidth = OutlineWidth(gearFace, gear, gearCap, 0f, true, 1f);
            if (gearWidth > gearRoom * 1.05f)
            {
                gearCap *= gearRoom / gearWidth;
                gearWidth = gearRoom;
            }
            Figures(g, gearFace, gear, gearCap, v.HasGame && v.Gear >= 0 ? Text : Muted, right.Left + (gearRoom - gearWidth) / 2f,
                    middleTop + (middleHeight + gearCap) / 2f);
            // A real controller's right stick at the row's end.
            var chipsRight = right.Right;
            if (controller && v.HasRightStick)
            {
                PadStick(g, new RectangleF(right.Right - middleHeight, middleTop, middleHeight, middleHeight), v.RightX, v.RightY, v.Pressed(PadButtons.RightStick));
                chipsRight = right.Right - middleHeight - gap;
            }
            // The handbrake and the clutch, in the same place for the player and the ghost side by side.
            var chipsLeft = right.Left + gearRoom + Math.Max(4f, u * 0.06f);
            var chipWidth = Math.Max(1f, chipsRight - chipsLeft);
            var chipHeight = (middleHeight - gap) / 2f;
            var chipFont = FontOf(Math.Max(6.5f, Math.Min(chipHeight * 0.6f, u * 0.085f)), true);
            PadWordChip(g, new RectangleF(chipsLeft, middleTop, chipWidth, chipHeight), T.Get("padbox.handbrake"), chipFont, v.HasGame && v.Handbrake >= 0.5f, Warn, -1);
            PadWordChip(g, new RectangleF(chipsLeft, middleTop + chipHeight + gap, chipWidth, chipHeight), T.Get("padbox.clutch"), chipFont, v.HasGame && v.Clutch >= 0.5f, Clutch, -1);

            // A real controller's buttons; the game's and the ghost's values have none but the gear changes,
            // with their meaning, at the bottom.
            var gridTop = middleTop + middleHeight + gap * 1.5f;
            var grid = new RectangleF(right.Left, gridTop, right.Width, Math.Max(1f, c.Bottom - gridTop));
            if (controller)
            {
                PadButtonGrid(g, grid, v, dualSense, gap);
                return;
            }
            var height = Math.Min(grid.Height, Math.Max(chipHeight, u * 0.2f));
            var top = grid.Bottom - height;
            var gearFont = FontOf(Math.Max(6.5f, Math.Min(height * 0.5f, u * 0.09f)), true);
            if (!ghost)
            {
                var half = (grid.Width - gap) / 2f;
                PadWordChip(g, new RectangleF(grid.Left, top, half, height), T.Get("padbox.gear"), gearFont, v.Pressed(PadButtons.East), Text, 0);
                PadWordChip(g, new RectangleF(grid.Left + half + gap, top, half, height), T.Get("padbox.gear"), gearFont, v.Pressed(PadButtons.West), Text, 2);
                return;
            }
            // The ghost's tag in purple, as the ghost is everywhere in the app, and the gear changes as arrows
            // beside it: the words would leave the tag no room.
            // The arrows give way to the tag's word first (Portuguese "FANTASMA" in a small box), down to square.
            var tagFont = gearFont;
            var need = SuspensionLabelWidth(g, T.Get("padbox.ghost"), tagFont) + height * 0.5f;
            var arrows = Math.Max(Math.Min(height, (grid.Width - gap * 2f) * 0.2f),
                                  Math.Min(Math.Min(height * 1.6f, (grid.Width - gap * 2f) * 0.22f), (grid.Width - gap * 2f - need) / 2f));
            var tag = new RectangleF(grid.Left, top, Math.Max(1f, grid.Width - arrows * 2f - gap * 2f), height);
            using (var path = _cards ? Corners(tag, Math.Min(6f, height * 0.28f)) : Rounded(tag, 2f))
            using (var b = new SolidBrush(GhostColour))
                g.FillPath(b, path);
            while (SuspensionLabelWidth(g, T.Get("padbox.ghost"), tagFont) > tag.Width - height * 0.3f && tagFont.Size > 6.5f)
                // Half a pixel smaller as drawn: the font's size already carries the box's text size (2026-12-20).
                tagFont = FontOf((tagFont.Size - 0.5f) / TextScale, true);
            var shadow = _shadow;
            var quiet = _quiet;
            _shadow = false;
            _quiet = true;
            SuspensionLabel(g, T.Get("padbox.ghost"), tagFont, PadInk, tag.Left + tag.Width / 2f, top + (height + tagFont.Size * SuspensionCapHeight) / 2f, 0);
            _shadow = shadow;
            _quiet = quiet;
            PadArrowChip(g, new RectangleF(tag.Right + gap, top, arrows, height), 0, v.Pressed(PadButtons.East));
            PadArrowChip(g, new RectangleF(tag.Right + gap * 2f + arrows, top, arrows, height), 2, v.Pressed(PadButtons.West));
        }

        /// <summary>A trigger: a track filling from the bottom, with a notch at half.</summary>
        private static void PadBar(Graphics g, RectangleF r, float value, Color colour)
        {
            value = Math.Max(0f, Math.Min(1f, float.IsNaN(value) ? 0f : value));
            if (_cards)
            {
                CardColumn(g, r, r.Width >= 8f ? 2 : 1, value, colour);
                return;
            }
            using (var track = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillRectangle(track, r);
            var fill = r.Height * value;
            if (fill > 0.5f)
                using (var b = new SolidBrush(colour)) g.FillRectangle(b, r.Left, r.Bottom - fill, r.Width, fill);
            using (var notch = new Pen(Color.FromArgb(70, 0, 0, 0), 1f))
                g.DrawLine(notch, r.Left, r.Top + r.Height / 2f, r.Right, r.Top + r.Height / 2f);
        }

        /// <summary>The steering: a track with its middle marked, lit from the middle to the value (dim when not known).</summary>
        private static void PadSteer(Graphics g, RectangleF r, float x, bool known, bool clicked)
        {
            var mid = r.Left + r.Width / 2f;
            if (_cards) PadSteerDots(g, r, known && !float.IsNaN(x) ? Math.Max(-1f, Math.Min(1f, x)) : 0f);
            else
                using (var track = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillRectangle(track, r);
            if (known && !_cards)
            {
                x = Math.Max(-1f, Math.Min(1f, float.IsNaN(x) ? 0f : x));
                var to = mid + x * r.Width / 2f;
                using (var b = new SolidBrush(Text))
                    g.FillRectangle(b, Math.Min(mid, to), r.Top, Math.Abs(to - mid), r.Height);
            }
            using (var centre = new Pen(Muted, Math.Max(1f, r.Height * 0.12f)))
                g.DrawLine(centre, mid, r.Top - r.Height * 0.35f, mid, r.Bottom + r.Height * 0.35f);
            // The left stick pressed in (L3 / LS).
            if (clicked)
                using (var ring = new Pen(Accent, Math.Max(1f, r.Height * 0.15f)))
                    g.DrawRectangle(ring, r.Left, r.Top, r.Width, r.Height);
        }

        /// <summary>The steering in a card (2026-12-19): a row of dots lit from the middle to the value, the first one as soon as the stick leaves its centre.</summary>
        private static void PadSteerDots(Graphics g, RectangleF r, float x)
        {
            var half = Math.Max(2, (int)Math.Round(r.Width / 2f / r.Height));
            var cell = r.Width / (half * 2);
            var dot = Math.Min(cell, r.Height) * DotText.DotShare;
            var reach = DotLevels.FromMiddle(half, x);
            using (var on = new SolidBrush(CardText))
            using (var off = new SolidBrush(CardUnlit))
                for (var i = 0; i < half * 2; i++)
                {
                    var lit = x < 0f ? i < half && i >= half - reach : i >= half && i < half + reach;
                    g.FillEllipse(lit ? on : off, r.Left + (i + 0.5f) * cell - dot / 2f, r.Top + (r.Height - dot) / 2f, dot, dot);
                }
        }

        /// <summary>The right stick: a dot in a square, the square lit when it is pressed in.</summary>
        private static void PadStick(Graphics g, RectangleF r, float x, float y, bool clicked)
        {
            if (_cards)
            {
                using (var shape = Corners(r, r.Width * 0.14f))
                using (var edge = new Pen(clicked ? Accent : _shadow ? Color.FromArgb(110, 255, 255, 255) : CardLine, clicked ? Math.Max(1.5f, r.Width * 0.04f) : 1f))
                    g.DrawPath(edge, shape);
            }
            else
            {
                using (var plate = new SolidBrush(PadChipOff)) g.FillRectangle(plate, r);
                using (var edge = new Pen(clicked ? Accent : Border, clicked ? Math.Max(1.5f, r.Width * 0.04f) : 1f))
                    g.DrawRectangle(edge, r.Left, r.Top, r.Width, r.Height);
            }
            using (var cross = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
            {
                g.DrawLine(cross, r.Left + r.Width / 2f, r.Top + 2f, r.Left + r.Width / 2f, r.Bottom - 2f);
                g.DrawLine(cross, r.Left + 2f, r.Top + r.Height / 2f, r.Right - 2f, r.Top + r.Height / 2f);
            }
            x = Math.Max(-1f, Math.Min(1f, float.IsNaN(x) ? 0f : x));
            y = Math.Max(-1f, Math.Min(1f, float.IsNaN(y) ? 0f : y));
            var dot = Math.Max(3f, r.Width * 0.2f);
            var reach = (r.Width - dot) / 2f - 1f;
            var cx = r.Left + r.Width / 2f + x * reach;
            var cy = r.Top + r.Height / 2f - y * reach;
            using (var b = new SolidBrush(Text)) g.FillEllipse(b, cx - dot / 2f, cy - dot / 2f, dot, dot);
        }

        /// <summary>
        /// A real controller's buttons, two rows of chips: the bumpers and the d-pad, then the face buttons
        /// and View / Menu (Create / Options on a DualSense).
        /// </summary>
        private static void PadButtonGrid(Graphics g, RectangleF r, in PadInputs v, bool dualSense, float gap)
        {
            const int columns = 6;
            var cellWidth = (r.Width - gap * (columns - 1)) / columns;
            var cellHeight = (r.Height - gap) / 2f;
            if (cellWidth < 3f || cellHeight < 3f) return;
            var font = FontOf(Math.Max(6.5f, Math.Min(cellHeight * 0.6f, cellWidth * 0.42f)), true);
            RectangleF Cell(int row, int column) => new RectangleF(r.Left + column * (cellWidth + gap), r.Top + row * (cellHeight + gap), cellWidth, cellHeight);
            PadWordChip(g, Cell(0, 0), dualSense ? "L1" : "LB", font, v.Pressed(PadButtons.LeftBumper), Text, -1);
            PadWordChip(g, Cell(0, 1), dualSense ? "R1" : "RB", font, v.Pressed(PadButtons.RightBumper), Text, -1);
            PadArrowChip(g, Cell(0, 2), 0, v.Pressed(PadButtons.Up));
            PadArrowChip(g, Cell(0, 3), 2, v.Pressed(PadButtons.Down));
            PadArrowChip(g, Cell(0, 4), 3, v.Pressed(PadButtons.Left));
            PadArrowChip(g, Cell(0, 5), 1, v.Pressed(PadButtons.Right));
            var faces = new[] { PadButtons.South, PadButtons.East, PadButtons.West, PadButtons.North };
            for (var i = 0; i < faces.Length; i++) PadFaceChip(g, Cell(1, i), faces[i], dualSense, font, v.Pressed(faces[i]));
            PadIconChip(g, Cell(1, 4), false, v.Pressed(PadButtons.View));
            PadIconChip(g, Cell(1, 5), true, v.Pressed(PadButtons.Menu));
        }

        /// <summary>A chip's plate: lit in <paramref name="lit"/>'s colour, or a faint plate with a thin edge. Returns the colour to draw on it.</summary>
        private static Color PadChip(Graphics g, RectangleF r, bool on, Color lit)
        {
            using (var path = _cards ? Corners(r, Math.Min(6f, Math.Min(r.Width, r.Height) * 0.28f)) : Rounded(r, 2f))
            {
                if (on)
                {
                    using (var b = new SolidBrush(lit)) g.FillPath(b, path);
                    return PadInk;
                }
                if (_cards)
                {
                    using (var edge = new Pen(_shadow ? Color.FromArgb(110, 255, 255, 255) : CardLine, 1f)) g.DrawPath(edge, path);
                    return _shadow ? CardText : CardMuted;
                }
                using (var b = new SolidBrush(PadChipOff)) g.FillPath(b, path);
                using (var p = new Pen(Border, 1f)) g.DrawPath(p, path);
                return Muted;
            }
        }

        /// <summary>
        /// A chip with a word, and for the gear changes a small arrow before it (<paramref name="arrow"/> 0 up,
        /// 2 down, −1 none). The word shrinks to fit.
        /// </summary>
        private static void PadWordChip(Graphics g, RectangleF r, string word, Font font, bool on, Color lit, int arrow)
        {
            if (r.Width < 2f || r.Height < 2f) return;
            var ink = PadChip(g, r, on, lit);
            var arrowSize = arrow == 0 || arrow == 2 ? Math.Min(r.Height * 0.42f, font.Size * 0.8f) : 0f;
            var room = r.Width - r.Height * 0.3f - (arrowSize > 0f ? arrowSize * 1.5f : 0f);
            var fit = font;
            var width = SuspensionLabelWidth(g, word, fit);
            while (width > room && fit.Size > 6.5f)
            {
                fit = FontOf((fit.Size - 0.5f) / TextScale, true);
                width = SuspensionLabelWidth(g, word, fit);
            }
            var total = width + (arrowSize > 0f ? arrowSize * 1.5f : 0f);
            var left = r.Left + (r.Width - total) / 2f;
            var baseline = r.Top + (r.Height + fit.Size * SuspensionCapHeight) / 2f;
            if (arrowSize > 0f)
            {
                PadArrow(g, new RectangleF(left, r.Top + (r.Height - arrowSize) / 2f, arrowSize, arrowSize), arrow, ink);
                left += arrowSize * 1.5f;
            }
            // The text's own shadow is for the box's surface, not for a lit chip.
            var shadow = _shadow;
            var quiet = _quiet;
            if (on) _shadow = false;
            if (on) _quiet = true;
            SuspensionLabel(g, word, fit, ink, left, baseline, -1);
            _shadow = shadow;
            _quiet = quiet;
        }

        /// <summary>A d-pad chip: an arrow (<paramref name="direction"/> 0 up, 1 right, 2 down, 3 left).</summary>
        private static void PadArrowChip(Graphics g, RectangleF r, int direction, bool on)
        {
            var ink = PadChip(g, r, on, Text);
            var size = Math.Min(r.Width, r.Height) * 0.46f;
            PadArrow(g, new RectangleF(r.Left + (r.Width - size) / 2f, r.Top + (r.Height - size) / 2f, size, size), direction, ink);
        }

        /// <summary>A face button: its letter on an Xbox controller, its shape on a DualSense (✕ ○ □ △, drawn).</summary>
        private static void PadFaceChip(Graphics g, RectangleF r, PadButtons button, bool dualSense, Font font, bool on)
        {
            var ink = PadChip(g, r, on, Text);
            if (!dualSense)
            {
                var letter = button == PadButtons.South ? "A" : button == PadButtons.East ? "B" : button == PadButtons.West ? "X" : "Y";
                var shadow = _shadow;
                var quiet = _quiet;
                if (on) _shadow = false;
                if (on) _quiet = true;
                SuspensionLabel(g, letter, font, ink, r.Left + r.Width / 2f, r.Top + (r.Height + font.Size * SuspensionCapHeight) / 2f, 0);
                _shadow = shadow;
                _quiet = quiet;
                return;
            }
            var size = Math.Min(r.Width, r.Height) * 0.5f;
            var s = new RectangleF(r.Left + (r.Width - size) / 2f, r.Top + (r.Height - size) / 2f, size, size);
            using (var pen = new Pen(ink, Math.Max(1.2f, size * 0.14f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                switch (button)
                {
                    case PadButtons.South:
                        g.DrawLine(pen, s.Left, s.Top, s.Right, s.Bottom);
                        g.DrawLine(pen, s.Right, s.Top, s.Left, s.Bottom);
                        break;
                    case PadButtons.East:
                        g.DrawEllipse(pen, s);
                        break;
                    case PadButtons.West:
                        g.DrawRectangle(pen, s.Left, s.Top, s.Width, s.Height);
                        break;
                    default:
                        g.DrawPolygon(pen, new[] { new PointF(s.Left + s.Width / 2f, s.Top), new PointF(s.Right, s.Bottom - s.Height * 0.05f), new PointF(s.Left, s.Bottom - s.Height * 0.05f) });
                        break;
                }
            }
        }

        /// <summary>View / Create (two small windows) or Menu / Options (three lines).</summary>
        private static void PadIconChip(Graphics g, RectangleF r, bool menu, bool on)
        {
            var ink = PadChip(g, r, on, Text);
            var size = Math.Min(r.Width, r.Height) * 0.48f;
            var s = new RectangleF(r.Left + (r.Width - size) / 2f, r.Top + (r.Height - size) / 2f, size, size);
            using (var pen = new Pen(ink, Math.Max(1.1f, size * 0.12f)))
            {
                if (menu)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var y = s.Top + s.Height * (0.18f + 0.32f * i);
                        g.DrawLine(pen, s.Left, y, s.Right, y);
                    }
                    return;
                }
                g.DrawRectangle(pen, s.Left, s.Top, s.Width * 0.62f, s.Height * 0.62f);
                g.DrawRectangle(pen, s.Left + s.Width * 0.38f, s.Top + s.Height * 0.38f, s.Width * 0.62f, s.Height * 0.62f);
            }
        }

        /// <summary>A filled triangle pointing up (0), right (1), down (2) or left (3), inside <paramref name="r"/>.</summary>
        private static void PadArrow(Graphics g, RectangleF r, int direction, Color colour)
        {
            PointF[] points;
            switch (direction)
            {
                case 1:
                    points = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top + r.Height / 2f), new PointF(r.Left, r.Bottom) };
                    break;
                case 2:
                    points = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left + r.Width / 2f, r.Bottom) };
                    break;
                case 3:
                    points = new[] { new PointF(r.Right, r.Top), new PointF(r.Left, r.Top + r.Height / 2f), new PointF(r.Right, r.Bottom) };
                    break;
                default:
                    points = new[] { new PointF(r.Left + r.Width / 2f, r.Top), new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom) };
                    break;
            }
            using (var b = new SolidBrush(colour)) g.FillPolygon(b, points);
        }
    }
}
