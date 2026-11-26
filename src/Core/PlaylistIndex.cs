using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GarminMusicManager.Core
{
    public sealed class PlaylistIndex
    {
        private readonly Dictionary<string, List<string>> _trackToPlaylists;
        private readonly Dictionary<string, PlaylistInfo> _playlists;

        private PlaylistIndex()
        {
            _trackToPlaylists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            _playlists = new Dictionary<string, PlaylistInfo>(StringComparer.OrdinalIgnoreCase);
        }

        public static PlaylistIndex Build(IEnumerable<PlaylistInfo> playlists)
        {
            PlaylistIndex idx = new PlaylistIndex();
            foreach (PlaylistInfo p in playlists)
            {
                string key = DevicePaths.Normalize(p.File.Path);
                idx._playlists[key] = p;
                foreach (PlaylistEntry e in p.Entries)
                {
                    string track = DevicePaths.Normalize(e.Path);
                    List<string> list;
                    if (!idx._trackToPlaylists.TryGetValue(track, out list))
                    {
                        list = new List<string>();
                        idx._trackToPlaylists[track] = list;
                    }
                    if (!list.Contains(key, StringComparer.OrdinalIgnoreCase)) list.Add(key);
                }
            }
            return idx;
        }

        public int GetReferenceCount(string trackPath)
        {
            string key = DevicePaths.Normalize(trackPath);
            List<string> list;
            return _trackToPlaylists.TryGetValue(key, out list) ? list.Count : 0;
        }

        public IList<string> GetReferencedTracks(string playlistPath)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            if (!_playlists.TryGetValue(key, out p)) return new List<string>();
            return p.Entries.Select(e => e.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public IList<string> GetExclusiveTracks(string playlistPath)
        {
            List<string> result = new List<string>();
            foreach (string track in GetReferencedTracks(playlistPath))
            {
                if (GetReferenceCount(track) == 1) result.Add(track);
            }
            return result;
        }

        public IList<string> GetPlaylistsReferencing(string trackPath)
        {
            string key = DevicePaths.Normalize(trackPath);
            List<string> list;
            return _trackToPlaylists.TryGetValue(key, out list) ? list : new List<string>();
        }

        public string GetPlaylistObjectId(string playlistPath)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            return _playlists.TryGetValue(key, out p) ? p.File.ObjectId : "";
        }

        public string BuildRewrittenContent(string playlistPath, ISet<string> removedTrackPaths)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo p;
            if (!_playlists.TryGetValue(key, out p))
                throw new InvalidOperationException("Unknown playlist: " + playlistPath);
            if (string.IsNullOrEmpty(p.OriginalText))
            {
                List<string> keepPaths = new List<string>();
                foreach (PlaylistEntry e in p.Entries)
                    if (!removedTrackPaths.Contains(e.Path)) keepPaths.Add(e.Path);
                return M3uCodec.Write(keepPaths);
            }
            string text = p.OriginalText;
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string newline = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (i == lines.Length - 1 && line.Length == 0) continue;
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    sb.Append(line).Append(newline);
                    continue;
                }
                PlaylistEntry entry = FindEntryByRawLine(p, line);
                if (entry == null) { sb.Append(line).Append(newline); continue; }
                if (removedTrackPaths.Contains(entry.Path)) continue;
                sb.Append(line).Append(newline);
            }
            return sb.ToString();
        }

        private static PlaylistEntry FindEntryByRawLine(PlaylistInfo p, string line)
        {
            foreach (PlaylistEntry e in p.Entries)
                if (e.RawLine == line) return e;
            return null;
        }
    }
}
