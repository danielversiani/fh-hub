using System;
using System.IO;
using System.Text;

namespace ForzaPaddock.Core
{
    /// <summary>Small UTF-8 files on the player's PC.</summary>
    public static class TextFile
    {
        /// <summary>Writes through a temporary file, so a crash never leaves half a file.</summary>
        public static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>The text, or null when there is no file or it cannot be read now.</summary>
        public static string? Read(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
