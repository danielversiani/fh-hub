using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// The feel presets (2026-12-15), one JSON file each in feel-presets\ (named like the overlay presets' files), and their
    /// drafts in feel-presets\drafts\: the changes not written into a preset when the player switched to another, given back
    /// when the player comes back to it (as the overlay presets' drafts). Only on this PC, in the player's AppData. Quiet when
    /// a file cannot be written: the feel in use is in settings.json anyway.
    /// </summary>
    internal static class FeelPresetStore
    {
        public static string Folder => Path.Combine(Paths.Root, "feel-presets");

        public static string DraftFolder => Path.Combine(Folder, "drafts");

        /// <summary>Every preset that can be read, in file-name order, with what an older file lacks filled in.</summary>
        public static List<FeelPreset> LoadAll() => Read(Folder);

        /// <summary>Every draft that can be read (some may be of a preset no longer there: they are dropped by the caller).</summary>
        public static List<FeelPreset> LoadDrafts() => Read(DraftFolder);

        private static List<FeelPreset> Read(string folder)
        {
            var list = new List<FeelPreset>();
            if (!Directory.Exists(folder)) return list;
            foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var text = Paths.ReadText(file);
                var preset = text == null ? null : Json.Read<FeelPreset>(text);
                if (preset == null || string.IsNullOrEmpty(preset.Name)) continue;
                list.Add(preset.Clean());
            }
            return list;
        }

        /// <summary>Writes the preset's file; false when it could not be written (kept in memory while the app is open).</summary>
        public static bool Save(FeelPreset preset) => Write(FileOf(preset.Name), preset);

        /// <summary>
        /// Writes a draft on a worker thread (the review of 2026-12-15): a switch comes as the car leaves the line, or over
        /// the game. In its turn with the draft's other writes and deletions (<see cref="Paths.WriteTextSoon"/>).
        /// </summary>
        public static void SaveDraft(FeelPreset draft) => Paths.WriteTextSoon(FileOf(draft.Name, DraftFolder), Json.Write(draft));

        public static void Delete(string name) => Remove(FileOf(name));

        /// <summary>Deletes a draft on a worker thread, in its turn (<see cref="SaveDraft"/>).</summary>
        public static void DeleteDraft(string name) => Paths.DeleteSoon(FileOf(name, DraftFolder));

        /// <summary>A file of this name is already there (case ignored, as Windows names files): a new preset would write over it.</summary>
        public static bool FileTaken(string name) => File.Exists(FileOf(name));

        /// <summary>The file a preset of this name goes to: the characters a file name cannot have replaced.</summary>
        public static string FileOf(string name, string? folder = null) => PresetStore.FileOf(name, folder ?? Folder);

        private static bool Write(string file, FeelPreset preset)
        {
            try
            {
                Paths.WriteText(file, Json.Write(preset));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void Remove(string file)
        {
            try
            {
                Paths.Delete(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Read again next time: a draft of a preset not there is dropped then, and a preset file shows again.
            }
        }
    }
}
