using System.Runtime.Serialization;
using ForzaPaddock.Core.Cues;

namespace ForzaPaddock.Core.Training
{
    /// <summary>
    /// The Treino part's settings (ADR-0036), kept in training.json, apart from settings.json: an older copy of the app
    /// that writes settings.json never wipes them. Stage 0 has only the sounds; the training mode, its hotkey and the
    /// cues' own lines come with the next stages.
    /// </summary>
    [DataContract]
    public sealed class TrainingSettings
    {
        public const int CurrentVersion = 1;

        [DataMember(Order = 1)] public int version = CurrentVersion;
        [DataMember(Order = 2)] public CueSettings? cues = new CueSettings();

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            version = CurrentVersion;
            cues = new CueSettings();
        }

        /// <summary>Every part present and in range.</summary>
        public void Clean()
        {
            cues ??= new CueSettings();
            cues.Clean();
        }
    }
}
