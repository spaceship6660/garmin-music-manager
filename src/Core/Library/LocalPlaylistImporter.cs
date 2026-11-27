using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public sealed class LocalPlaylistImportResult
    {
        public List<LocalTrack> Tracks { get; set; }
        public int Total { get; set; }
        public int Missing { get; set; }

        public LocalPlaylistImportResult()
        {
            Tracks = new List<LocalTrack>();
        }
    }

    public static class LocalPlaylistImporter
    {
        public static LocalPlaylistImportResult Parse(string playlistPath, LibraryIndex index)
        {
            LocalPlaylistImportResult result = new LocalPlaylistImportResult();
            if (index == null) throw new ArgumentNullException("index");
            string full = Path.GetFullPath(playlistPath);
            string dir = Path.GetDirectoryName(full);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] lines = File.ReadAllLines(full);
            foreach (string raw in lines)
            {
                string line = (raw ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                result.Total++;
                string resolved = null;
                try
                {
                    if (line.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                    {
                        Uri uri = new Uri(line);
                        resolved = uri.LocalPath;
                    }
                    else if (Path.IsPathRooted(line))
                    {
                        resolved = line;
                    }
                    else
                    {
                        resolved = Path.Combine(dir, line);
                    }
                    resolved = Path.GetFullPath(resolved);
                }
                catch
                {
                    result.Missing++;
                    continue;
                }
                LocalTrack track = index.FindTrack(resolved);
                if (track == null)
                {
                    result.Missing++;
                    continue;
                }
                if (seen.Add(track.TrackId)) result.Tracks.Add(track);
            }
            return result;
        }
    }
}
