namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// A tab of the Treino part whose stage of ADR-0036 is not built yet: what it will do and when it comes (the
    /// skeleton of stage 0, so the part already has its five tabs and the "Setores" one the owner placed there).
    /// </summary>
    internal sealed class SoonPage : Page
    {
        /// <param name="key">The texts' key: "training.soon.&lt;key&gt;.title" and ".description".</param>
        public SoonPage(string key) : base(T.Get("page.training." + key))
        {
            var card = Content.Add(new Card(T.Get("training.soon.eyebrow"), T.Get("training.soon." + key + ".title"), T.Get("training.soon." + key + ".description")));
            card.Add(new TextBlock(T.Get("training.soon.stage"), Theme.Body(9f), Theme.Muted));
        }
    }
}
