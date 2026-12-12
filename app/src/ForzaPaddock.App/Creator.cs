namespace ForzaPaddock.App
{
    /// <summary>
    /// Who makes the app and how to back it (the owner, 2026-12-12: the "Apoie o projeto" button and page).
    /// The contacts are the owner's own, put here at his request; the gamertag is the only one the app's
    /// code may hold (no other player's name is ever written anywhere).
    /// </summary>
    internal static class Creator
    {
        /// <summary>The owner's Discord user.</summary>
        public const string Discord = "versiani_doc";

        /// <summary>The owner's gamertag, to add him in the game.</summary>
        public const string Gamertag = "SRT VersianiDoc";

        // The donation pages mirror the site's DONATE_LINKS (src/lib/site.ts), button for button: change
        // them there and here together.
        /// <summary>A one-off Pix (the main button).</summary>
        public const string Pix = "https://livepix.gg/danielversiani";

        /// <summary>A monthly Pix.</summary>
        public const string PixMonthly = "https://livepix.gg/danielversiani/assinatura";

        /// <summary>Ko-fi, for card and PayPal (supporters abroad).</summary>
        public const string Kofi = "https://ko-fi.com/danielversiani";

        /// <summary>The site's support page, in the app's language (src/pages/apoie.astro and src/pages/en/apoie.astro).</summary>
        public static string SupportPage => T.Portuguese ? "https://forzapaddock.racing/apoie/" : "https://forzapaddock.racing/en/apoie/";
    }
}
