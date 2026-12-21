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

        /// <summary>
        /// The speedometers of light (ADR-0040, models 1 to 10): the owner's edition only for now (the owner, 2026-12-21: "só no
        /// meu por enquanto", a paid version may come later). Elsewhere they are offered nowhere, and a saved design or preset
        /// that names one shows the first style instead (SpeedoStore, SpeedoPainter).
        /// </summary>
        public static bool LightSpeedos => Owner;

        /// <summary>
        /// The models of light every edition offers (the owner, 2026-12-21, for beta 6: "Dos velocímetros novos coloca só o que
        /// eu usei no último vídeo"): model 2, "Barra dobrada". The others stay in the owner's edition.
        /// </summary>
        private static readonly int[] SharedLightModels = { 2 };

        /// <summary>Whether this app offers a model of light.</summary>
        public static bool LightModel(int model) => LightSpeedos || System.Array.IndexOf(SharedLightModels, model) >= 0;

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
