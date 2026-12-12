using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// "Apoie o projeto" (the owner, 2026-12-12: "aba que vc cria tipo um sobre mim onde tem meu contato do
    /// discord, meu gamertag e mais direcionamento pra doação ... pede feedback e um 'cafezinho'"): who makes
    /// the app, how to reach him and the donation pages, the same as the site's. The header's heart opens it too.
    /// </summary>
    internal sealed class CreatorPage : Page
    {
        public CreatorPage() : base(T.Get("nav.creator"))
        {
            var who = Content.Add(new Card(T.Get("creator.who.eyebrow"), T.Get("creator.who.title")) { Highlight = true });
            who.Add(new TextBlock(T.Get("creator.who.text"), Theme.Body(9.75f)));

            // The owner's own contacts, at his request (Creator.cs).
            var talk = Content.Add(new Card(T.Get("creator.talk.eyebrow"), T.Get("creator.talk.title")));
            talk.Add(new TextBlock(T.Get("creator.talk.text"), Theme.Body(9.75f)));
            Contact(talk, T.Get("creator.discord"), Creator.Discord);
            Contact(talk, T.Get("creator.gamertag"), Creator.Gamertag);

            var coffee = Content.Add(new Card(T.Get("creator.coffee.eyebrow"), T.Get("creator.coffee.title")));
            coffee.Add(new TextBlock(T.Get("creator.coffee.text"), Theme.Body(9.75f)));
            // One button per page, as in the site's donation box; in a narrow window they go to more lines.
            var links = coffee.Add(new Row { Gap = Theme.S(10), Wrap = true });
            links.Add(new PillButton(T.Get("creator.pix"), PillKind.Primary, Theme.Glyph.Heart, (s, e) => Open(Creator.Pix)));
            links.Group();
            links.Add(new PillButton(T.Get("creator.pixMonthly"), PillKind.Secondary, Theme.Glyph.Open, (s, e) => Open(Creator.PixMonthly)));
            links.Group();
            links.Add(new PillButton(T.Get("creator.kofi"), PillKind.Secondary, Theme.Glyph.Open, (s, e) => Open(Creator.Kofi)));
            links.Group();
            links.Add(new PillButton(T.Get("creator.site"), PillKind.Ghost, Theme.Glyph.Open, (s, e) => Open(Creator.SupportPage)));
        }

        /// <summary>A contact: its name small over it, the value, and a button that copies the value.</summary>
        private static void Contact(Card card, string name, string value)
        {
            // Placed before it is filled, so each part takes the card's colour.
            var row = card.Add(new Row { Ruled = true, Gap = Theme.S(12) });
            var text = row.Add(new Stack { Gap = Theme.S(2) }, fill: true);
            text.Add(new TextBlock(name.ToUpper(T.Culture), Theme.Eyebrow, Theme.Muted) { SingleLine = true });
            text.Add(new TextBlock(value, Theme.BodySemibold(11f)) { SingleLine = true });
            var copy = row.Add(new PillButton(T.Get("creator.copy")));
            // "Copied" for two seconds, then the button is as before.
            var back = new Timer { Interval = 2000 };
            back.Tick += (s, e) =>
            {
                back.Stop();
                copy.Set(T.Get("creator.copy"));
            };
            copy.Disposed += (s, e) => back.Dispose();
            copy.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(value);
                    copy.Set(T.Get("creator.copied"));
                    back.Stop();
                    back.Start();
                }
                catch (ExternalException)
                {
                    // The clipboard is busy: the value is on the screen to copy by hand.
                }
            };
        }

        private static void Open(string url)
        {
            try
            {
                System.Diagnostics.Process.Start(url);
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                // Windows has no browser to open it with: the click does nothing.
            }
        }
    }
}
