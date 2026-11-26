using System;
using System.Collections.Generic;
using System.Text;

namespace GarminMusicManager.Core
{
    public static class M3uCodec
    {
        public static IList<PlaylistEntry> Parse(string text, string playlistFolder)
        {
            List<PlaylistEntry> result = new List<PlaylistEntry>();
            if (text == null) return result;
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string folder = "";
            try { folder = DevicePaths.Normalize(playlistFolder).TrimEnd('\\'); }
            catch (ArgumentException) { folder = ""; }
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                PlaylistEntry entry = new PlaylistEntry();
                entry.RawLine = line;
                try { entry.RawPath = DevicePaths.Normalize(trimmed); }
                catch (ArgumentException)
                {
                    entry.RawPath = trimmed;
                    entry.Path = trimmed;
                    entry.IsDangling = true;
                    result.Add(entry);
                    continue;
                }
                if (entry.RawPath.Length == 0) continue;
                entry.Path = entry.RawPath;
                if (entry.RawPath.IndexOf('\\') < 0 && folder.Length > 0)
                    entry.Path = folder + "\\" + entry.RawPath;
                result.Add(entry);
            }
            return result;
        }

        public static string Write(IEnumerable<string> paths)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string path in paths) sb.Append(path).Append("\r\n");
            return sb.ToString();
        }
    }
}
