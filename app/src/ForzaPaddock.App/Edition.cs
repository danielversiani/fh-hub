namespace ForzaPaddock.App
{
    /// <summary>
    /// Which app this is (ADR-0025 item 3). The public app sends nothing. The collaborators' app
    /// (`dotnet build -p:Edition=Collaborator`, ForzaPaddockColaborador.exe) is the same app plus a
    /// way to send a chosen lap to the owner, for invited people only: its code lives in Collab/,
    /// which the public build does not even compile.
    /// </summary>
    internal static class Edition
    {
#if COLLABORATOR
        public static readonly bool Collaborator = true;
#else
        public static readonly bool Collaborator = false;
#endif

        /// <summary>
        /// The owner's own app (`-p:Edition=Owner`, ForzaPaddockDono.exe, ADR-0033): the collaborators'
        /// app plus the sheet mode in Sheet/. Built on his PC only, never released.
        /// </summary>
#if OWNER
        public static readonly bool Owner = true;
#else
        public static readonly bool Owner = false;
#endif

        /// <summary>The app's name in the window and the tray.</summary>
        public static string Title => Owner ? "Forza Paddock " + T.Get("edition.owner") : Collaborator ? "Forza Paddock " + T.Get("edition.collab") : "Forza Paddock";

        /// <summary>
        /// Where the player gets a newer copy: the download page, in the app's language, or for the
        /// Collaborator edition its file in the latest release (the same link as on its page).
        /// </summary>
        public static string DownloadUrl => Collaborator
            ? "https://github.com/danielversiani/fh-hub/releases/latest/download/ForzaPaddockColaborador.exe"
            : T.Portuguese ? "https://forzapaddock.racing/app/" : "https://forzapaddock.racing/en/app/";
    }
}
