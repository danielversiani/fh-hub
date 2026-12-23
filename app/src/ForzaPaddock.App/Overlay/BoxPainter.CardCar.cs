using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The car, its tunes and its notes as cards (2026-12-19, after the demo). The names are in Barlow, never in the mono or
    /// the dots (the owner, of the tunes' list: "nessa caixa aqui no mockup eu acho que a fonte escolhida não favoreceu a
    /// melhor leitura"); Space Mono is for the labels and the share codes. All three change only now and then, so each is one
    /// kept layer (<see cref="DrawKept"/>), and its sizes are looked for only when it is made.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>When the copy of the site's data in use came (CatalogStore.UpdatedAt), for the tunes card's pill; null when not known.</summary>
        public static DateTime? SiteDataAt { get; set; }

        /// <summary>Draws a car box as its card; false leaves it to the classic painter.</summary>
        private static bool CardCar(BoxKind kind, Graphics g, Rectangle r, Frame f)
        {
            switch (kind)
            {
                case BoxKind.Car:
                    DrawKept(g, "card-car", r, CarCardKey(f), kg => CarCard(kg, r, f));
                    return true;
                case BoxKind.Tunes:
                    DrawKept(g, "card-tunes", r, CarCardKey(f.Screen, notes: false), kg => TunesCard(kg, r, f.Screen));
                    return true;
                case BoxKind.CarNotes:
                    DrawKept(g, "card-notes", r, CarCardKey(f.Screen, notes: true), kg => NotesCard(kg, r, f.Screen));
                    return true;
                default:
                    return false;
            }
        }

        // ---- What the kept layers show ----

        /// <summary>What every card here depends on besides its own data: the language, the shadow rule and the player's colours.</summary>
        private static StringBuilder CarCardKey() =>
            new StringBuilder(256).Append(T.Portuguese ? "pt" : "en").Append(_shadow ? "|s|" : "|-|").Append(Good.ToArgb()).Append('|').Append(Warn.ToArgb())
                                  .Append('|').Append(CardAccent.ToArgb());

        private static string CarCardKey(Frame f)
        {
            var key = CarCardKey();
            var p = f.Packet;
            if (p == null || !p.HasCar) return key.ToString();
            key.Append('|').Append(p.CarOrdinal).Append('|').Append(p.CarClass).Append('|').Append(p.CarPerformanceIndex).Append('|').Append(p.DrivetrainType)
               .Append('|').Append(p.NumCylinders);
            if (f.Car is CarInfo c && c.Ordinal == p.CarOrdinal)
                key.Append('|').Append(c.Name).Append('|').Append(c.Confirmed).Append('|').Append(c.Source).Append('|').Append(c.TuneName ?? "-").Append('|').Append(c.TuneCreator ?? "-")
                   .Append('|').Append(c.TuneCode).Append('|').Append(c.SaveFound);
            return key.ToString();
        }

        private static string CarCardKey(ScreenContext? screen, bool notes)
        {
            var key = CarCardKey();
            if (screen == null) return key.ToString();
            key.Append('|').Append(screen.CatalogLoaded).Append('|').Append(screen.Car?.name).Append('|').Append(screen.Applied?.Name).Append('|').Append(screen.Applied?.Creator)
               .Append('|').Append(screen.AppliedVerdict?.Match);
            if (screen.Car == null) key.Append('|').Append(screen.Info.CarYear).Append('|').Append(screen.Info.CarText);
            if (notes)
            {
                key.Append('|').Append(screen.SaveFound).Append('|').Append(screen.Ordinal).Append('|').Append(screen.Note?.text);
                if (screen.Applied != null) key.Append('|').Append(screen.Note?.TuneNote(screen.Applied.Creator, screen.Applied.Name));
                return key.ToString();
            }
            key.Append('|').Append(SiteDataAt?.Date.Ticks ?? 0L).Append('|').Append(DateTime.Today.Ticks).Append('|').Append(screen.Verdict?.Match).Append('|').Append(screen.Verdict?.Tune?.tunerName);
            foreach (var tune in screen.Tunes)
            {
                key.Append('|').Append(tune.name).Append('/').Append(tune.tunerName).Append('/').Append(tune.code).Append('/').Append(tune.cls).Append('/').Append(tune.surface)
                   .Append('/').Append(tune.recommended);
                if (tune.sources != null)
                    foreach (var source in tune.sources) key.Append('/').Append(source);
                if (tune == screen.Verdict?.Tune) key.Append("/v");
                if (tune == screen.AppliedVerdict?.Tune) key.Append("/a");
            }
            return key.ToString();
        }

        // ---- What the three share ----

        /// <summary>The quiet words: the cards' grey, or the demo's lighter one where the box is see-through and the game shows behind them.</summary>
        private static Color CarCardQuiet => CardMuted;

        /// <summary>Small capitals starting exactly at <paramref name="x"/>, in line with the words above and under them (<see cref="TrackedText"/> starts a sixth of the size later).</summary>
        private static void CarCardCaps(Graphics g, string text, Font font, Color colour, float x, float y, float tracking) =>
            TrackedText(g, text, font, colour, x - font.Size / 6f, y, tracking);

        private static float CarCardWidth(Graphics g, string text, Font font) =>
            text.Length == 0 ? 0f : g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width + 1f;

        /// <summary>One line standing on <paramref name="baseline"/>, cut with "…" to a width, whatever the typeface beside it; returns the width used.</summary>
        private static float CarCardLine(Graphics g, string text, Font font, Color colour, float x, float baseline, float width)
        {
            var family = font.FontFamily;
            var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
            return OneLine(g, text, font, colour, x, baseline - ascent, width);
        }

        /// <summary>The share codes' font: Space Mono, regular.</summary>
        private static Font CarCardCode(float pixels) => CardFont("Space Mono", pixels, false) ?? FontOf(pixels, true);

        /// <summary>A hairline across the card, one whole pixel.</summary>
        private static void CarCardRule(Graphics g, float x, float y, float width)
        {
            using (var b = new SolidBrush(CardLine)) g.FillRectangle(b, (float)Math.Round(x), (float)Math.Round(y), width, 1f);
        }

        /// <summary>The height a text takes wrapped to a width.</summary>
        private static float CarCardHeight(Graphics g, string text, Font font, float width)
        {
            if (text.Length == 0 || width <= 8f) return 0f;
            using (var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = 0 })
                return g.MeasureString(text, font, new SizeF(width, 10000f), format).Height;
        }

        /// <summary>A text wrapped to a width, whole lines only, the last one cut with "…" when <paramref name="room"/> is short; returns the height used.</summary>
        private static float CarCardWords(Graphics g, string text, Font font, Color colour, float x, float y, float width, float room)
        {
            var line = font.GetHeight(g);
            var lines = (float)Math.Floor(Math.Min(CarCardHeight(g, text, font, width), room) / line + 0.05f);
            if (lines < 1f) return 0f;
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisWord, FormatFlags = StringFormatFlags.LineLimit })
            {
                var area = new RectangleF(x, y, width, lines * line + 1f);
                ShadowOf(g, text, font, area, format);
                using (var b = new SolidBrush(InkOf(colour))) g.DrawString(text, font, b, area, format);
            }
            return lines * line;
        }

        private static float CarCardChipWidth(Graphics g, string text, float size) =>
            TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(size), size * 0.04f) + size * 1.1f;

        /// <summary>A small outlined chip with a few capitals, centred on <paramref name="middle"/> (the demo's META, as an outline); returns its right edge.</summary>
        private static float CarCardChip(Graphics g, float x, float middle, string text, float size, Color colour)
        {
            var font = CardLabelFont(size);
            var box = new RectangleF(x, middle - size * 0.85f, CarCardChipWidth(g, text, size), size * 1.7f);
            using (var path = Corners(box, Math.Min(4f, size * 0.4f)))
            using (var pen = new Pen(Color.FromArgb(190, colour), 1f))
            {
                // Over the game itself (a see-through box) the small coloured letters need their own ground.
                if (_shadow)
                    using (var b = new SolidBrush(Color.FromArgb(150, 10, 10, 10))) g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
            CarCardCaps(g, text.ToUpper(T.Culture), font, colour, box.Left + size * 0.55f, middle - font.GetHeight(g) / 2f, size * 0.04f);
            return box.Right;
        }

        /// <summary>
        /// The label's row: the numbered label, and the pill at the right where both fit whole. Returns the row's bottom;
        /// <paramref name="left"/> and <paramref name="right"/> are the edges of the room between them.
        /// </summary>
        private static float CarCardHead(Graphics g, Rectangle r, string? pill, Color dot, out float left, out float right)
        {
            var pad = Pad(r);
            var size = CardLabelSize(r);
            // The label's row grows with the box's text size (2026-12-20), as the label does; what is under it moves down.
            var middle = r.Top + pad * 0.6f + size * TextScale * 0.74f;
            right = r.Right - pad;
            if (pill != null)
            {
                var label = TrackedWidth(g, CardLabelText(null), CardLabelFont(size), 0f);
                var width = TrackedWidth(g, pill.ToUpper(T.Culture), CardLabelFont(size * 0.9f), size * 0.09f) + size * 0.9f * 3.2f;
                if (label + size + width <= r.Width - pad * 2f) right = CardPill(g, right, middle, pill, dot, size * 0.9f) - size;
            }
            left = CardLabel(g, r, null, right);
            return middle + size * TextScale * 0.95f;
        }

        /// <summary>A card with nothing to list: a headline and why, in the middle of the room between <paramref name="top"/> and <paramref name="bottom"/>.</summary>
        private static void CarCardMessage(Graphics g, Rectangle r, float top, float bottom, string headline, string text)
        {
            var pad = Pad(r);
            var width = r.Width - pad * 2f;
            // The text follows the box (2026-12-21: no hard ceiling, SoftCap).
            var scale = Math.Max(0.75f, SoftCap(Math.Min(r.Width / 420f, r.Height / 170f), 1.5f));
            Font big, small;
            float first, second, gap;
            while (true)
            {
                big = FontOf(19f * scale, true);
                small = FontOf((headline.Length > 0 ? 14f : 16f) * scale, false);
                first = CarCardHeight(g, headline, big, width);
                second = CarCardHeight(g, text, small, width);
                gap = first > 0f && second > 0f ? 4f * scale : 0f;
                if (first + gap + second <= bottom - top || scale <= 0.6f) break;
                scale *= 0.94f;
            }
            var y = Math.Max(top, top + (bottom - top - first - gap - second) / 2f);
            if (first > 0f) y += CarCardWords(g, headline, big, CardText, r.Left + pad, y, width, bottom - y) + gap;
            if (second > 0f) CarCardWords(g, text, small, CarCardQuiet, r.Left + pad, y, width, bottom - y);
        }

        /// <summary>The car a screen named and the app did not find, as read ("2008 BMW").</summary>
        private static string CarCardRead(ScreenContext screen) => (screen.Info.CarYear?.ToString(CultureInfo.InvariantCulture) + " " + screen.Info.CarText).Trim();

        // ---- The car ----

        /// <summary>
        /// The car being driven: what is known of it in the pill, the class and the PI, the name in two lines at most, the
        /// year, the drivetrain and the cylinders, then the tune most likely on it with its share code.
        /// </summary>
        private static void CarCard(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            var bottom = r.Bottom - pad * 0.8f;
            var p = f.Packet;
            if (p == null || !p.HasCar)
            {
                CarCardMessage(g, r, CarCardHead(g, r, null, CardMuted, out _, out _), bottom, "", T.Get("carcard.noCar"));
                return;
            }
            var info = f.Car != null && f.Car.Ordinal == p.CarOrdinal ? f.Car : null;
            var guess = info?.Name != null && !info.Confirmed;
            string? pill = null;
            var dot = CardAccent;
            if (info != null)
            {
                if (info.Name == null)
                {
                    pill = T.Get("carcard.unnamed");
                    dot = CardMuted;
                }
                else if (guess)
                {
                    pill = T.Get("carcard.guess");
                    dot = Warn;
                }
                else pill = T.Get(info.Source == null || info.Source == CarLinkSource.Manual ? "carcard.confirmed" : "carcard.read");
            }
            var top = CarCardHead(g, r, pill, dot, out _, out _) + pad * 0.35f;
            var left = r.Left + pad;
            var right = r.Right - pad;
            var width = right - left;

            var (year, name) = info?.Name != null ? CarCards.SplitYear(info.Name) : ("", T.Format("car.number", p.CarOrdinal));
            var detail = (year.Length > 0 ? year + "  \u00b7  " : "") + Packet.DrivetrainName(p.DrivetrainType) + "  \u00b7  " + T.Format("car.cylinders", p.NumCylinders);
            var cls = Packet.ClassName(p.CarClass);

            // The tune's line: what there is to say of it, or why there is nothing.
            string? tune = null, code = null;
            string by = "", why = "";
            if (info != null && info.TuneName == null && info.TuneCreator == null) why = T.Get(info.SaveFound ? "car.noTune" : "car.noSave");
            else if (info != null)
            {
                tune = string.IsNullOrEmpty(info.TuneName) ? "?" : info.TuneName!;
                by = info.TuneCreator ?? "";
                code = info.TuneCode != null ? CarCards.ShareCode(info.TuneCode) : null;
            }
            var hasTune = tune != null || why.Length > 0;
            var tag = T.Get("carcard.tune").ToUpper(T.Culture);

            // The largest size at which everything fits the height, the name in two lines at most and the tune uncut.
            // Under 0.85 of the demo's size the tune's name gives way instead ("…" on one line), so nothing gets tiny for its sake.
            const float least = 0.62f, small = 0.85f;
            var most = Math.Min(2.1f, r.Height / 80f);
            var s = most;
            var whole = true;
            float badgeH, nameLine, detailLine, tuneLine, secondLine, textLeft, nameWidth, tagWidth, blockA, blockB, gap;
            Font nameFont, detailFont, tuneFont, byFont, codeFont, tagFont;
            string first, second;
            bool split;
            while (true)
            {
                s = Math.Max(least, s);
                nameFont = FontOf(17f * s, true);
                detailFont = FontOf(Math.Max(9.5f, 13f * s), false);
                tuneFont = FontOf(Math.Max(10f, 14.5f * s), true);
                byFont = FontOf(Math.Max(9.5f, 13.5f * s), false);
                codeFont = CarCardCode(Math.Max(9.5f, 14.5f * s));
                tagFont = CardLabelFont(Math.Max(7f, 9f * s));
                nameLine = nameFont.GetHeight(g);
                detailLine = detailFont.GetHeight(g) * 1.05f;
                tuneLine = tuneFont.GetHeight(g);
                secondLine = byFont.GetHeight(g) * 1.1f;
                tagWidth = TrackedWidth(g, tag, tagFont, 1f) + 10f * s;
                badgeH = 36f * s;
                gap = 7f * s;
                textLeft = left + CarCardBadgeWidth(g, badgeH, cls, p.CarPerformanceIndex) + 12f * s;
                nameWidth = right - textLeft - (guess ? CarCardWidth(g, "?", nameFont) + 5f * s : 0f);
                var fits = CarCardTwoLines(g, name, nameFont, nameWidth, out first, out second) & CarCardWidth(g, detail, detailFont) <= right - textLeft;
                blockA = Math.Max(badgeH, nameLine * (second.Length > 0 ? 2f : 1f) + detailLine);
                blockB = hasTune ? tuneLine : 0f;
                split = false;
                if (tune != null)
                {
                    var codeWidth = code != null ? CarCardWidth(g, code, codeFont) + 14f * s : 0f;
                    var tuneWidth = tagWidth + CarCardWidth(g, tune, tuneFont);
                    // The tuner and the code go to a second line when one cannot hold it all.
                    split = tuneWidth + (by.Length > 0 ? CarCardWidth(g, "  \u00b7  " + by, byFont) : 0f) + codeWidth > width;
                    if (!whole) split = false;
                    else if (split)
                    {
                        fits &= tuneWidth <= width && CarCardWidth(g, by, byFont) + codeWidth <= width;
                        blockB += secondLine;
                    }
                }
                else if (why.Length > 0 && whole) fits &= CarCardWidth(g, why, byFont) <= width;
                if ((fits && blockA + (hasTune ? blockB + gap * 2f : 0f) <= bottom - top) || (s <= least && !whole)) break;
                s *= 0.96f;
                if (whole && s < small)
                {
                    whole = false;
                    s = most;
                }
            }
            // Still too tall at the least size: one line for the name, then less air.
            var tail = hasTune ? blockB + gap * 2f : 0f;
            if (blockA + tail > bottom - top && second.Length > 0)
            {
                first = name;
                second = "";
                blockA = Math.Max(badgeH, nameLine + detailLine);
            }
            var spare = bottom - top - blockA - tail;
            if (hasTune) gap = Math.Max(1f, gap + (spare < 0f ? spare / 2f : spare / 4f));

            var y = top + Math.Max(0f, hasTune ? spare / 4f : spare / 2f);
            CardBadge(g, left, y + (blockA - badgeH) / 2f, badgeH, cls, p.CarPerformanceIndex);
            var ty = y + (blockA - nameLine * (second.Length > 0 ? 2f : 1f) - detailLine) / 2f;
            var nameColour = info?.Name != null ? CardText : CarCardQuiet;
            var used = OneLine(g, first, nameFont, nameColour, textLeft, ty, nameWidth);
            if (second.Length > 0)
            {
                ty += nameLine;
                used = OneLine(g, second, nameFont, nameColour, textLeft, ty, nameWidth);
            }
            // A car the app only guessed keeps its muted "?" after the name.
            if (guess) OneLine(g, "?", nameFont, CarCardQuiet, textLeft + used + 5f * s, ty, nameFont.Size);
            OneLine(g, detail, detailFont, CarCardQuiet, textLeft, ty + nameLine, right - textLeft);
            if (!hasTune) return;

            y += blockA + gap;
            CarCardRule(g, left, y, width);
            y += gap;
            if (tune == null)
            {
                OneLine(g, why, byFont, CarCardQuiet, left, y, width);
                return;
            }
            var baseline = y + tuneLine * 0.8f;
            CarCardCaps(g, tag, tagFont, CarCardQuiet, left, baseline - tagFont.Size * 1.12f, 1f);
            var x = left + tagWidth;
            var under = split ? baseline + secondLine : baseline;
            var end = right;
            if (code != null)
            {
                var w = CarCardWidth(g, code, codeFont);
                CarCardLine(g, code, codeFont, CardText, right - w, under, w + 1f);
                end -= w + 14f * s;
            }
            if (split)
            {
                CarCardLine(g, tune, tuneFont, CardText, x, baseline, right - x);
                CarCardLine(g, by, byFont, CarCardQuiet, left, under, end - left);
                return;
            }
            if (by.Length > 0) by = "\u00b7  " + by;
            x += CarCardLine(g, tune, tuneFont, CardText, x, baseline, end - x - Math.Min(CarCardWidth(g, by, byFont) + 6f * s, (end - x) * 0.45f)) + 3.5f * s;
            CarCardLine(g, by, byFont, CarCardQuiet, x, baseline, end - x);
        }

        /// <summary>The width <see cref="CardBadge"/> will take.</summary>
        private static float CarCardBadgeWidth(Graphics g, float height, string cls, int? pi)
        {
            var font = CardFont("Barlow Condensed SemiBold", height * 0.68f, false) ?? FontOf(height * 0.58f, true);
            var pad = height * 0.52f;
            return Math.Max(height * 0.9f, TrackedWidth(g, cls, font, 0f) + pad)
                   + (pi.HasValue ? TrackedWidth(g, pi.Value.ToString(CultureInfo.InvariantCulture), font, 0f) + pad : 0f);
        }

        /// <summary>A name in one line, or broken at a space into two; false when even two lines cut it.</summary>
        private static bool CarCardTwoLines(Graphics g, string name, Font font, float width, out string first, out string second)
        {
            first = name;
            second = "";
            if (CarCardWidth(g, name, font) <= width) return true;
            for (var at = name.LastIndexOf(' '); at > 0; at = name.LastIndexOf(' ', at - 1))
            {
                if (CarCardWidth(g, name.Substring(0, at), font) > width) continue;
                first = name.Substring(0, at);
                second = name.Substring(at + 1);
                return CarCardWidth(g, second, font) <= width;
            }
            return false;
        }

        // ---- The site's tunes ----

        /// <summary>
        /// The site's tunes for the car on screen as a table: the tune with its tuner under it, the code, the class and the
        /// surface. The tune on screen and the one on the car in the good colour; the site's own picks with a chip.
        /// </summary>
        private static void TunesCard(Graphics g, Rectangle r, ScreenContext? screen)
        {
            if (screen == null)
            {
                CardLabel(g, r);
                return;
            }
            var pad = Pad(r);
            if (!screen.CatalogLoaded)
            {
                CarCardMessage(g, r, CarCardHead(g, r, T.Get("carcard.noData"), Warn, out _, out _), r.Bottom - pad, "", T.Get("tunes.noData"));
                return;
            }
            if (screen.Car == null)
            {
                CarCardMessage(g, r, CarCardHead(g, r, T.Get("carcard.read"), CardAccent, out _, out _), r.Bottom - pad, T.Get("tunes.unknownCar"), CarCardRead(screen));
                return;
            }
            var left = r.Left + pad;
            var width = r.Width - pad * 2f;
            // The text follows the box (2026-12-21: no 1.4 ceiling, SoftCap).
            var s = Math.Max(0.8f, SoftCap(Math.Min(r.Width / 560f, r.Height / 246f), 1.4f));
            var at = SiteDataAt;
            var pill = at == null ? T.Get("carcard.read") : at.Value.Date == DateTime.Today ? T.Get("carcard.dataToday")
                : T.Format("carcard.dataOf", at.Value.ToString(T.Portuguese ? "dd/MM" : "d MMM", T.Culture));
            var y = CarCardHead(g, r, pill, CardAccent, out var labelRight, out var headRight) + pad * 0.35f;

            // The car's name beside the label where it fits whole (a little smaller at most), else on a line of its own.
            var size = CardLabelSize(r);
            var nameLeft = labelRight + size * 1.4f;
            var room = headRight - nameLeft;
            var carFont = Fit(g, screen.Car.name, Math.Min(15f * s, size * 1.55f), true, room, 0.85f);
            if (CarCardWidth(g, screen.Car.name, carFont) <= room + 1f)
                CarCardLine(g, screen.Car.name, carFont, CardText, nameLeft, r.Top + pad * 0.6f + size * TextScale * 0.74f + carFont.Size * 0.34f, room + 2f);
            else
            {
                carFont = Fit(g, screen.Car.name, 16f * s, true, width, 0.8f);
                OneLine(g, screen.Car.name, carFont, CardText, left, y - 1f, width);
                y += carFont.GetHeight(g);
            }

            // Whether the tune on screen is one of the site's.
            var verdict = screen.Verdict;
            var onScreenTune = verdict?.Match == TuneMatch.Listed ? verdict.Tune : null;
            var lineFont = FontOf(Math.Max(11f, 13.5f * s), false);
            var lineH = lineFont.GetHeight(g) * 1.2f;
            var verdictEnd = left;
            if (verdict != null && verdict.Match != TuneMatch.Unknown)
            {
                var (text, colour) = verdict.Match == TuneMatch.Listed ? (T.Get("carcard.listed"), Good)
                    : verdict.Match == TuneMatch.TunerListed ? (T.Format("tunes.tunerListed", verdict.Tune?.tunerName ?? ""), Warn)
                    : (T.Get("tunes.notListed"), CarCardQuiet);
                verdictEnd = CarCardState(g, text, lineFont, colour, left, y, width, lineH) + 18f * s;
                y += lineH;
            }

            // The foot: how many of how many, and where the box shows.
            var footSize = Math.Max(7.5f, 9.5f * s);
            var footTop = r.Bottom - pad * 0.75f - CardLabelFont(footSize).GetHeight(g);
            var tunes = screen.Tunes;

            // The tune on the car, beside the line above when both fit whole, else on a line of its own; where the next thing starts.
            float Applied(Color colour)
            {
                var text = T.Format("tunes.applied", screen.Applied!.Name, screen.Applied.Creator);
                var beside = verdictEnd > left && verdictEnd + CarCardWidth(g, text, lineFont) + lineFont.Size <= left + width;
                CarCardState(g, text, lineFont, colour, beside ? verdictEnd : left, beside ? y - lineH : y, width, lineH);
                return beside ? y : y + lineH;
            }
            var appliedTune = screen.Applied != null && screen.AppliedVerdict?.Match == TuneMatch.Listed ? screen.AppliedVerdict.Tune : null;
            if (tunes.Count == 0)
            {
                if (screen.Applied != null) y = Applied(CarCardQuiet);
                CarCardMessage(g, r, y, footTop, "", T.Get("tunes.none"));
                CarCardFoot(g, "", "", footSize, left, footTop, width);
                return;
            }

            // The column names, where the box is tall enough for them.
            var headSize = Math.Max(7f, 9f * s);
            var showHead = r.Height >= 185f;
            var headH = headSize * (showHead ? 1.9f : 0.3f);
            var headTop = showHead ? 3f * s : 0f;
            // The tune on the car has a line of its own only when no row shown says it (the player need not open the tuning tab).
            var applied = -1;
            if (appliedTune != null)
                for (var i = 0; i < tunes.Count && applied < 0; i++)
                    if (tunes[i] == appliedTune) applied = i;
            const float tall = 39.5f, low = 25f, stretch = 1.9f;
            var rows = CarCards.Rows(footTop - 4f * s - y - headTop - headH, tunes.Count, tall * s, low * s, stretch);
            if (screen.Applied != null && (applied < 0 || applied >= rows.Shown))
            {
                y = Applied(appliedTune != null ? Good : CarCardQuiet);
                rows = CarCards.Rows(footTop - 4f * s - y - headTop - headH, tunes.Count, tall * s, low * s, stretch);
            }
            y += headTop;
            // Few tunes: the text grows into the room the rows leave, as long as no name and no column pays for it.
            var t = s;
            if (rows.Shown == tunes.Count && rows.TwoLines) t = Math.Max(s, Math.Min(Math.Min(s * 1.4f, s * rows.Height / (tall * s) * 0.94f), r.Width / 440f));

            var headFont = CardLabelFont(headSize);
            var headAir = headSize * 0.1f;
            float HeadWidth(string key) => showHead ? TrackedWidth(g, T.Get(key).ToUpper(T.Culture), headFont, headAir) : 0f;
            CarCards.TuneColumns columns;
            Font nameFont, subFont, codeFont, smallFont;
            float codeWidth, classWidth, surfaceWidth, gap, badgeH;
            while (true)
            {
                nameFont = FontOf(Math.Max(12.5f, 15.5f * t), true);
                subFont = FontOf(Math.Max(10.5f, 12.5f * t), false);
                codeFont = CarCardCode(Math.Max(11.5f, 15f * t));
                smallFont = FontOf(Math.Max(10.5f, 13f * t), false);
                badgeH = 21f * t;
                gap = 14f * t;
                var longest = 0f;
                codeWidth = HeadWidth("carcard.head.code");
                classWidth = HeadWidth("carcard.head.class");
                surfaceWidth = HeadWidth("carcard.head.surface");
                for (var i = 0; i < rows.Shown; i++)
                {
                    longest = Math.Max(longest, CarCardWidth(g, CarCardName(tunes[i], rows.TwoLines), nameFont));
                    codeWidth = Math.Max(codeWidth, string.IsNullOrEmpty(tunes[i].code) ? CarCardWidth(g, T.Get("tunes.noCode"), smallFont) : CarCardWidth(g, CarCards.ShareCode(tunes[i].code!), codeFont));
                    classWidth = Math.Max(classWidth, CarCardBadgeWidth(g, badgeH, tunes[i].cls ?? "?", null));
                    surfaceWidth = Math.Max(surfaceWidth, CarCardWidth(g, CarCardSurface(tunes[i]), smallFont));
                }
                columns = CarCards.Columns(width, longest, codeWidth, classWidth, surfaceWidth, gap);
                if (t <= s || (columns.Surface && longest <= columns.Name)) break;
                t = Math.Max(s, t * 0.95f);
            }
            var codeX = left + columns.Name + gap;
            var classX = codeX + codeWidth + gap;
            var right = r.Right - pad;
            if (showHead)
            {
                void Head(string key, float x) => CarCardCaps(g, T.Get(key).ToUpper(T.Culture), headFont, CarCardQuiet, x, y, headAir);
                Head("carcard.head.tune", left);
                Head("carcard.head.code", codeX);
                if (columns.Class) Head("carcard.head.class", classX);
                if (columns.Surface) Head("carcard.head.surface", right - HeadWidth("carcard.head.surface"));
            }
            y += headH;
            var litBefore = false;
            for (var i = 0; i < rows.Shown; i++)
            {
                var tune = tunes[i];
                var onScreen = onScreenTune == tune;
                var onCar = i == applied;
                var lit = onScreen || onCar;
                var middle = y + rows.Height / 2f;
                if (lit)
                {
                    using (var path = Corners(new RectangleF(left - pad * 0.5f, y + 1f, width + pad, rows.Height - 1f), 6f))
                    using (var b = new SolidBrush(Color.FromArgb(26, Good))) g.FillPath(b, path);
                }
                else if (i > 0 && !litBefore) CarCardRule(g, left, y, width);
                litBefore = lit;

                var name = CarCardName(tune, rows.TwoLines);
                var colour = lit ? Good : CardText;
                if (rows.TwoLines)
                {
                    var nameBase = middle - 2.5f * t;
                    CarCardLine(g, name, nameFont, colour, left, nameBase, columns.Name);
                    CarCardUnder(g, tune, onScreen, onCar, columns, subFont, t, left, nameBase + 16.5f * t);
                }
                else CarCardLine(g, tune.recommended == true ? "\u2605 " + name : name, nameFont, colour, left, middle + nameFont.Size * 0.34f, columns.Name);

                if (string.IsNullOrEmpty(tune.code)) CarCardLine(g, T.Get("tunes.noCode"), smallFont, CarCardQuiet, codeX, middle + smallFont.Size * 0.34f, codeWidth + 1f);
                else CarCardLine(g, CarCards.ShareCode(tune.code!), codeFont, CardText, codeX, middle + codeFont.Size * 0.34f, codeWidth + 1f);
                if (columns.Class) CardBadge(g, classX, middle - badgeH / 2f, badgeH, tune.cls ?? "?", null);
                if (columns.Surface)
                {
                    var surface = CarCardSurface(tune);
                    var w = CarCardWidth(g, surface, smallFont);
                    CarCardLine(g, surface, smallFont, CardText, right - w, middle + smallFont.Size * 0.34f, w + 1f);
                }
                y += rows.Height;
            }
            var count = rows.Shown < tunes.Count ? T.Format("carcard.count.some", rows.Shown, tunes.Count)
                : tunes.Count == 1 ? T.Get("carcard.count.one") : T.Format("carcard.count.all", tunes.Count);
            CarCardFoot(g, count, rows.Shown < tunes.Count ? T.Get("carcard.rest") : "", footSize, left, footTop, width);
        }

        /// <summary>
        /// Under a tune's name: the tuner, what the columns left out, the chips (on screen, on the car, the site's pick), and
        /// the sheets that list the tune when there is room.
        /// </summary>
        private static void CarCardUnder(Graphics g, CatalogTune tune, bool onScreen, bool onCar, CarCards.TuneColumns columns, Font font, float t, float left, float baseline)
        {
            var size = Math.Max(7f, 8.5f * t);
            var air = 6f * t;
            float Room(string key) => CarCardChipWidth(g, T.Get(key), size) + air;
            var chips = (onScreen ? Room("carcard.onScreen") : 0f) + (onCar ? Room("carcard.onCar") : 0f);
            var text = tune.tunerName;
            if (!columns.Class && !string.IsNullOrEmpty(tune.cls)) text += " \u00b7 " + tune.cls;
            if (!columns.Surface) text += " \u00b7 " + CarCardSurface(tune);
            // In a narrow column the chips that say where the tune is stay, and the site's pick becomes a star.
            var pick = tune.recommended == true;
            if (pick && CarCardWidth(g, text, font) + chips + Room("carcard.pick") > columns.Name)
            {
                text = "\u2605 " + text;
                pick = false;
            }
            if (pick) chips += Room("carcard.pick");
            var x = left + CarCardLine(g, text, font, CarCardQuiet, left, baseline, Math.Max(columns.Name * 0.35f, columns.Name - chips)) + air;
            var middle = baseline - font.Size * 0.34f;
            void Chip(string key, Color colour)
            {
                if (x + Room(key) - air <= left + columns.Name + 1f) x = CarCardChip(g, x, middle, T.Get(key), size, colour) + air;
            }
            if (onScreen) Chip("carcard.onScreen", Good);
            if (onCar) Chip("carcard.onCar", Good);
            if (pick) Chip("carcard.pick", CardAccent);
            var sources = tune.Sources();
            if (sources.Length > 0 && x + CarCardWidth(g, sources, font) <= left + columns.Name) CarCardLine(g, sources, font, CarCardQuiet, x, baseline, columns.Name);
        }

        /// <summary>The table's foot: the count (and where the rest is) at the left, where the box shows at the right, each only where it fits whole.</summary>
        private static void CarCardFoot(Graphics g, string count, string rest, float size, float left, float top, float width)
        {
            var font = CardLabelFont(size);
            var air = size * 0.1f;
            count = count.ToUpper(T.Culture);
            var where = T.Get("carcard.where").ToUpper(T.Culture);
            var used = TrackedWidth(g, count, font, air);
            var whereWidth = TrackedWidth(g, where, font, air);
            if (rest.Length > 0)
            {
                var more = count + " \u00b7 " + rest.ToUpper(T.Culture);
                var moreWidth = TrackedWidth(g, more, font, air);
                // With the rest first, unless only the count leaves room for where the box shows.
                if (moreWidth <= width && (moreWidth + whereWidth + size * 2f <= width || used + whereWidth + size * 2f > width))
                {
                    count = more;
                    used = moreWidth;
                }
            }
            CarCardCaps(g, count, font, CarCardQuiet, left, top, air);
            if (used + whereWidth + size * 2f <= width) CarCardCaps(g, where, font, CarCardQuiet, left + width - whereWidth, top, air);
        }

        /// <summary>A line that says how something stands: a dot and the words, in the meaning's colour; returns its right edge.</summary>
        private static float CarCardState(Graphics g, string text, Font font, Color colour, float x, float y, float width, float height)
        {
            var d = font.Size * 0.5f;
            var middle = y + height / 2f;
            using (var b = new SolidBrush(colour)) g.FillEllipse(b, x, middle - d / 2f, d, d);
            return x + d * 2f + CarCardLine(g, text, font, colour, x + d * 2f, middle + font.Size * 0.34f, width - d * 2f);
        }

        private static string CarCardName(CatalogTune tune, bool alone) => alone || tune.tunerName.Length == 0 ? tune.name : tune.name + " \u00b7 " + tune.tunerName;

        private static string CarCardSurface(CatalogTune tune) => T.Get("carcard.surface." + (tune.surface ?? "road"));

        // ---- The notes ----

        /// <summary>The car on screen, the tune most likely on it with what the site knows of it, and the player's own notes as paragraphs.</summary>
        private static void NotesCard(Graphics g, Rectangle r, ScreenContext? screen)
        {
            if (screen == null)
            {
                CardLabel(g, r);
                return;
            }
            var pad = Pad(r);
            if (screen.Car == null)
            {
                CarCardMessage(g, r, CarCardHead(g, r, T.Get("carcard.unknown"), Warn, out _, out _), r.Bottom - pad, CarCardRead(screen), T.Get("carnotes.unknownCar"));
                return;
            }
            var left = r.Left + pad;
            var right = r.Right - pad;
            var width = right - left;
            var bottom = r.Bottom - pad * 0.9f;
            var top = CarCardHead(g, r, null, CardMuted, out _, out _) + pad * 0.3f;
            var applied = screen.Applied;
            var listed = screen.AppliedVerdict?.Match == TuneMatch.Listed;
            var why = applied != null ? "" : T.Get(!screen.SaveFound ? "garage.noSave" : screen.Ordinal == null ? "garage.unknownNumber" : "garage.noTune");
            var carText = screen.Note?.text?.Trim() ?? "";
            var tuneText = (applied != null ? screen.Note?.TuneNote(applied.Creator, applied.Name) : null)?.Trim() ?? "";
            var none = carText.Length == 0 && tuneText.Length == 0;
            if (none) carText = T.Get("notes.none");

            // The largest size at which everything fits; at the least one the notes are cut with "…".
            const float least = 0.8f;
            // The text follows the box (2026-12-21: no 1.5 ceiling, SoftCap); the loop below still makes it fit.
            var s = Math.Max(least, SoftCap(Math.Min(r.Width / 400f, r.Height / 190f), 1.5f));
            Font nameFont, tuneFont, byFont, textFont, tagFont;
            float nameH, tuneH, gap, tagH, carH, noteH, need;
            while (true)
            {
                nameFont = Fit(g, screen.Car.name, 18f * s, true, width, 0.75f);
                tuneFont = FontOf(Math.Max(12f, 14.5f * s), true);
                byFont = FontOf(Math.Max(11f, 13.5f * s), false);
                textFont = FontOf(Math.Max(12f, 15f * s), false);
                tagFont = CardLabelFont(Math.Max(7f, 9f * s));
                nameH = nameFont.GetHeight(g);
                tuneH = why.Length > 0 ? CarCardHeight(g, why, byFont, width) : tuneFont.GetHeight(g) * 1.15f;
                gap = 7f * s;
                tagH = tagFont.GetHeight(g) * 1.2f;
                carH = CarCardHeight(g, carText, textFont, width) + (carText.Length > 0 && !none ? tagH : 0f);
                noteH = tuneText.Length > 0 ? CarCardHeight(g, tuneText, textFont, width) + tagH : 0f;
                need = nameH + tuneH + gap * 2f + carH + noteH + (carH > 0f && noteH > 0f ? gap * 1.5f : 0f);
                if (need <= bottom - top || s <= least) break;
                s = Math.Max(least, s * 0.95f);
            }
            var spare = Math.Max(0f, Math.Min(bottom - top - need, 60f * s)) / 4f;
            var y = top + spare * 0.5f;
            OneLine(g, screen.Car.name, nameFont, CardText, left, y, width);
            y += nameH;
            if (applied != null)
            {
                var baseline = y + tuneH * 0.75f;
                var tag = T.Get(listed ? "carcard.inPaddock" : "carcard.likely");
                var chip = Math.Max(7f, 8.5f * s);
                var tagWidth = CarCardChipWidth(g, tag, chip);
                var end = right - tagWidth - 10f * s;
                var by = applied.Creator.Length > 0 ? "\u00b7  " + applied.Creator : "";
                var byWidth = Math.Min(CarCardWidth(g, by, byFont) + 6f * s, (end - left) * 0.45f);
                var x = left + CarCardLine(g, applied.Name.Length > 0 ? applied.Name : "?", tuneFont, CardText, left, baseline, end - left - byWidth) + 3.5f * s;
                CarCardLine(g, by, byFont, CarCardQuiet, x, baseline, end - x);
                CarCardChip(g, right - tagWidth, baseline - tuneFont.Size * 0.34f, tag, chip, listed ? Good : CarCardQuiet);
            }
            else CarCardWords(g, why, byFont, CarCardQuiet, left, y, width, bottom - y);
            y += tuneH + gap + spare * 0.75f;
            CarCardRule(g, left, y, width);
            y += gap + spare * 0.75f;

            void Tag(string key)
            {
                CarCardCaps(g, T.Get(key).ToUpper(T.Culture), tagFont, CarCardQuiet, left, y, tagFont.Size * 0.1f);
                y += tagH;
            }
            // The tune's note first (ADR-0042: several copies of one car, each with its tune).
            if (tuneText.Length > 0)
            {
                // Both notes share a small box: the tune's leaves the car's its room, or takes about half.
                var until = carH > 0f ? Math.Max(bottom - carH - gap * 1.5f, y + (bottom - y) * 0.5f) : bottom;
                Tag("carcard.notes.tune");
                y += CarCardWords(g, tuneText, textFont, CardText, left, y, width, until - y) + gap * 1.5f + spare;
            }
            if (carText.Length > 0 && (none || y + tagH + textFont.GetHeight(g) <= bottom + 1f))
            {
                if (!none) Tag("carcard.notes.car");
                CarCardWords(g, carText, textFont, none ? CarCardQuiet : CardText, left, y, width, bottom + 1f - y);
            }
        }
    }
}
