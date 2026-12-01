using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core
{
    public static class DuplicateFinder
    {
        public static IList<DuplicateGroup> Find(IEnumerable<TrackInfo> tracks, PlaylistIndex index)
        {
            Dictionary<string, List<TrackInfo>> map = new Dictionary<string, List<TrackInfo>>();
            foreach (TrackInfo t in tracks)
            {
                string key = t.Size.ToString() + "|" + t.DurationTicks.ToString();
                List<TrackInfo> list;
                if (!map.TryGetValue(key, out list))
                {
                    list = new List<TrackInfo>();
                    map[key] = list;
                }
                list.Add(t);
            }

            List<DuplicateGroup> groups = new List<DuplicateGroup>();
            foreach (List<TrackInfo> list in map.Values)
            {
                if (list.Count < 2) continue;
                List<TrackInfo> sorted = list
                    .OrderByDescending(t => index.GetReferenceCount(t.Path))
                    .ThenBy(t => t.Path, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                DuplicateGroup g = new DuplicateGroup();
                g.Tracks.AddRange(sorted);
                g.Keeper = sorted[0];
                for (int i = 1; i < sorted.Count; i++)
                {
                    if (index.GetReferenceCount(sorted[i].Path) == 0) g.Candidates.Add(sorted[i]);
                }
                groups.Add(g);
            }
            return groups;
        }

        public static string Signature(DuplicateGroup group)
        {
            if (group == null) return "";
            List<string> parts = new List<string>();
            foreach (TrackInfo track in group.Tracks)
            {
                if (track == null) continue;
                parts.Add(DevicePaths.Normalize(track.Path) + "|"
                    + track.Size.ToString() + "|" + track.DurationTicks.ToString());
            }
            parts.Sort(StringComparer.OrdinalIgnoreCase);
            if (parts.Count == 0) return "";
            return Hash(Encoding.UTF8.GetBytes(string.Join("\n", parts.ToArray())));
        }

        public static void VerifyCandidates(IEnumerable<DuplicateGroup> groups, IWpdSession session)
        {
            foreach (DuplicateGroup g in groups)
            {
                if (g.Candidates.Count == 0) continue;
                int original = g.Candidates.Count;
                byte[] keeper = session.ReadFile(g.Keeper.ObjectId);
                string keeperHash = Hash(keeper);
                List<TrackInfo> keep = new List<TrackInfo>();
                foreach (TrackInfo candidate in g.Candidates)
                {
                    byte[] data = session.ReadFile(candidate.ObjectId);
                    if (Hash(data) == keeperHash) keep.Add(candidate);
                }
                g.Candidates = keep;
                g.Verified = (keep.Count == original && original > 0);
            }
        }

        private static string Hash(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                return BitConverter.ToString(hash);
            }
        }
    }
}
