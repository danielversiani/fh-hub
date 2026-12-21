using System;
using System.Drawing;
using ForzaPaddock.App.Speedo;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The cards' typefaces, the demo's (the owner's OK of 2026-12-19 to download them; all SIL OFL, inside the app): Space
    /// Mono for the numbered label, Barlow Condensed for the numbers that run (times, temperatures, the drift) and Doto for
    /// the big calm ones (the lap, the place). Doto only from <see cref="DotsFrom"/> pixels up: its dots melt under that.
    /// The plain text stays in the app's own typeface, which reads better in lists. A typeface the player chose for the box
    /// comes before all of them, and one that would not load falls back to the app's own.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The smallest figures drawn in dots, in pixels of their height (the agent's suggestion, from a sample sheet).</summary>
        private const float DotsFrom = 22f;

        /// <summary>
        /// The smallest figures drawn in dots when the player chose the dot matrix for the box (2026-12-19: "a opção de usar a
        /// fonte dotted matrix em outras caixas como a de tempo"): lower than the cards' own rule, as it was asked for. Under
        /// it the figures take the box's usual face.
        /// </summary>
        private const float OwnDotsFrom = 11f;

        /// <summary>The box has a typeface of the player's for all its text (the dot matrix is only for the numbers).</summary>
        private static bool OwnFamily => _ink?.Family != null && !_ink.Dots;

        private static readonly object CardFacesLock = new object();
        private static bool _cardFacesTried;
        private static Face? _cardNumbers, _cardDots;

        private static void LoadCardFaces()
        {
            lock (CardFacesLock)
            {
                if (_cardFacesTried) return;
                _cardFacesTried = true;
                if (BoxFonts.Family("Barlow Condensed SemiBold") is FontFamily numbers) _cardNumbers = FaceOf(numbers, italic: false);
                if (EmbeddedFonts.Named("Doto Black") is FontFamily dots) _cardDots = FaceOf(dots, italic: false);
            }
        }

        /// <summary>The running numbers' face in a card; null when this box is not one, or has the player's typeface.</summary>
        private static Face? CardNumbers
        {
            get
            {
                if (!_cards || OwnFamily) return null;
                LoadCardFaces();
                return _cardNumbers;
            }
        }

        /// <summary>The face of a box's one big calm number, <paramref name="cap"/> pixels tall: dots in a card, else the numbers' own.</summary>
        private static Face BigFace(float cap)
        {
            if (!_cards || _ink?.Family != null || cap < DotsFrom) return DisplayFace;
            LoadCardFaces();
            return _cardDots ?? DisplayFace;
        }

        /// <summary>Whether a face is one of the box's own (not the game-like look's), so its text takes the app's shadow rule.</summary>
        private static bool IsBoxFace(Face face) => face == DisplayFace || face == UsualFace || (_cards && face == _cardDots);

        /// <summary>One of the cards' fonts at a size (times the box's text size, 2026-12-20), or null when this box is not a card, has the player's typeface, or it would not load.</summary>
        private static Font? CardFont(string name, float pixels, bool bold) => CardFontAt(name, pixels * TextScale, bold);

        /// <summary><see cref="CardFont"/> at a size already scaled (from <see cref="FontOf"/> and <see cref="Display"/>).</summary>
        private static Font? CardFontAt(string name, float pixels, bool bold)
        {
            if (!_cards || OwnFamily) return null;
            return BoxFonts.Family(name) is FontFamily family ? KeptFont(name, family, pixels, bold) : null;
        }

        /// <summary>
        /// The face a figure of this height is drawn in: the dot matrix the player chose for the box gives way to the box's
        /// usual face (the game-like look's, to its own) under <see cref="OwnDotsFrom"/>, where its dots melt. Any other face stays.
        /// </summary>
        private static Face Sized(Face face, float cap)
        {
            if (cap >= OwnDotsFrom || !(_ink is Ink ink) || !ink.Dots) return face;
            return face == ink.Display ? UsualFace : face == ink.Legacy ? UsualLegacyFace : face;
        }

        /// <summary>The smallest words drawn in Barlow in a card; smaller ones stay in Segoe UI, hinted for small sizes.</summary>
        private const float CardWordsFrom = 12f;

        /// <summary>A card's words (the demo's Barlow), or null to use the app's own typeface.</summary>
        private static Font? CardWords(float pixels) => pixels >= CardWordsFrom ? CardFontAt("Barlow Medium", pixels, false) : null;

        /// <summary>The numbered label's font: Space Mono in bold, as in the demo.</summary>
        private static Font CardLabelFont(float pixels) => CardFont("Space Mono", pixels, true) ?? FontOf(pixels, false);
    }
}
