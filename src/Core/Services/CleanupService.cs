using System;
using System.Collections.Generic;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Services
{
    public sealed class CleanupPlan
    {
        public List<TrackInfo> DuplicateTracks { get; set; }
        public List<TrackInfo> Orphans { get; set; }

        public CleanupPlan()
        {
            DuplicateTracks = new List<TrackInfo>();
            Orphans = new List<TrackInfo>();
        }
    }

    public static class CleanupService
    {
        public static CleanupPlan BuildPlan(ScanReport report, IWpdSession session, bool includeOrphans)
        {
            if (!report.ReferenceResolutionComplete)
                throw new InvalidOperationException("Reference resolution incomplete; refusing cleanup");

            CleanupPlan plan = new CleanupPlan();
            DuplicateFinder.VerifyCandidates(report.Duplicates, session);
            report.VerifiedDuplicateGroupCount = 0;
            report.SuspectedDuplicateGroupCount = 0;

            HashSet<string> duplicateGroupPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DuplicateGroup group in report.Duplicates)
            {
                if (group.Verified) report.VerifiedDuplicateGroupCount++;
                else report.SuspectedDuplicateGroupCount++;
                foreach (TrackInfo track in group.Tracks)
                    duplicateGroupPaths.Add(DevicePaths.Normalize(track.Path));
                if (group.Verified) plan.DuplicateTracks.AddRange(group.Candidates);
            }

            if (includeOrphans)
            {
                foreach (TrackInfo track in report.Orphans)
                    if (!duplicateGroupPaths.Contains(DevicePaths.Normalize(track.Path)))
                        plan.Orphans.Add(track);
            }
            return plan;
        }

        public static void Execute(CleanupPlan plan, GarminPaths paths, IWpdSession session)
        {
            if (!paths.RootTrusted)
                throw new InvalidOperationException("Untrusted media root; refusing cleanup");

            Dictionary<string, TrackInfo> planned =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in plan.DuplicateTracks) AddPlanned(planned, track);
            foreach (TrackInfo track in plan.Orphans) AddPlanned(planned, track);

            Dictionary<string, WpdEntry> current = new Dictionary<string, WpdEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (WpdEntry entry in session.EnumerateAll())
            {
                string key = DevicePaths.Normalize(entry.Path);
                if (key.Length > 0) current[key] = entry;
            }
            foreach (KeyValuePair<string, TrackInfo> pair in planned)
            {
                paths.WriteGuard.ThrowIfNotAllowed(pair.Value.Path);
                WpdEntry entry;
                if (!current.TryGetValue(pair.Key, out entry) || entry.IsFolder
                    || entry.ObjectId != pair.Value.ObjectId)
                    throw new InvalidOperationException("Track changed or missing: " + pair.Value.Path);
            }

            DeleteTracks(plan.DuplicateTracks, session);
            DeleteTracks(plan.Orphans, session);
        }

        private static void AddPlanned(Dictionary<string, TrackInfo> planned, TrackInfo track)
        {
            string key = DevicePaths.Normalize(track.Path);
            if (planned.ContainsKey(key))
                throw new InvalidOperationException("Duplicate cleanup entry: " + track.Path);
            planned[key] = track;
        }

        private static void DeleteTracks(IEnumerable<TrackInfo> tracks, IWpdSession session)
        {
            foreach (TrackInfo track in tracks)
            {
                try { session.DeleteObject(track.ObjectId); }
                catch (Exception) { }
                if (WpdLookup.Find(session, track.Path) != null)
                    throw new InvalidOperationException("Delete did not take effect: " + track.Path);
            }
        }
    }
}
