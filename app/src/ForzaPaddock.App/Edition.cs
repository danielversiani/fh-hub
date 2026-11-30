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

        /// <summary>The app's name in the window and the tray.</summary>
        public static string Title => Collaborator ? "Forza Paddock " + T.Get("edition.collab") : "Forza Paddock";
    }
}
