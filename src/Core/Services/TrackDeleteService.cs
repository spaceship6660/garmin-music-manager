using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Services
{
    public sealed class TrackDeleteTarget
    {
        public string PlaylistPath { get; set; }
        public string ObjectId { get; set; }

        public TrackDeleteTarget()
        {
            PlaylistPath = "";
            ObjectId = "";
        }
    }

    public sealed class TrackDeletePlan
    {
        public List<TrackInfo> Tracks { get; set; }
        public List<PlaylistRewrite> Rewrites { get; set; }
        public List<TrackDeleteTarget> EmptiedPlaylists { get; set; }

        public TrackDeletePlan()
        {
            Tracks = new List<TrackInfo>();
            Rewrites = new List<PlaylistRewrite>();
            EmptiedPlaylists = new List<TrackDeleteTarget>();
        }
    }

    public sealed class TrackDeleteResult
    {
        public int DeletedTracks { get; set; }
        public List<TrackInfo> FailedTracks { get; set; }
        public List<string> RewrittenPlaylists { get; set; }
        public List<string> DeletedEmptyPlaylists { get; set; }
        public List<string> CompletedSteps { get; set; }

        public TrackDeleteResult()
        {
            FailedTracks = new List<TrackInfo>();
            RewrittenPlaylists = new List<string>();
            DeletedEmptyPlaylists = new List<string>();
            CompletedSteps = new List<string>();
        }
    }

    public static class TrackDeleteService
    {
        public static TrackDeletePlan BuildPlan(ScanReport report, PlaylistIndex index,
            GarminPaths paths, IEnumerable<TrackInfo> selectedTracks)
        {
            if (!paths.RootTrusted)
                throw new InvalidOperationException("Untrusted media root; refusing write");
            if (!report.ReferenceResolutionComplete)
                throw new InvalidOperationException(
                    "Reference resolution incomplete; refusing refcount-based deletion");

            Dictionary<string, TrackInfo> known =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in report.Tracks)
                known[DevicePaths.Normalize(track.Path)] = track;

            TrackDeletePlan plan = new TrackDeletePlan();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selectedTracks != null)
            {
                foreach (TrackInfo candidate in selectedTracks)
                {
                    if (candidate == null) continue;
                    string key = DevicePaths.Normalize(candidate.Path);
                    if (!seen.Add(key)) continue;
                    TrackInfo current;
                    if (!known.TryGetValue(key, out current))
                        throw new InvalidOperationException("Track not found: " + candidate.Path);
                    paths.WriteGuard.ThrowIfNotAllowed(current.Path);
                    plan.Tracks.Add(current);
                }
            }
            if (plan.Tracks.Count == 0)
                throw new InvalidOperationException("No tracks selected");

            Dictionary<string, HashSet<string>> removals =
                new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in plan.Tracks)
            {
                foreach (string playlistPath in index.GetPlaylistsReferencing(track.Path))
                {
                    paths.WriteGuard.ThrowIfNotAllowed(playlistPath);
                    HashSet<string> remove;
                    if (!removals.TryGetValue(playlistPath, out remove))
                    {
                        remove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        removals[playlistPath] = remove;
                    }
                    remove.Add(DevicePaths.Normalize(track.Path));
                }
            }

            foreach (KeyValuePair<string, HashSet<string>> pair in removals)
            {
                string objectId = index.GetPlaylistObjectId(pair.Key);
                if (string.IsNullOrEmpty(objectId))
                    throw new InvalidOperationException("Missing playlist object: " + pair.Key);
                string newContent = index.BuildRewrittenContent(pair.Key, pair.Value);
                if (CountEntries(newContent) == 0)
                {
                    TrackDeleteTarget emptied = new TrackDeleteTarget();
                    emptied.PlaylistPath = pair.Key;
                    emptied.ObjectId = objectId;
                    plan.EmptiedPlaylists.Add(emptied);
                    continue;
                }
                PlaylistRewrite rewrite = new PlaylistRewrite();
                rewrite.PlaylistPath = pair.Key;
                rewrite.ObjectId = objectId;
                rewrite.NewContent = newContent;
                plan.Rewrites.Add(rewrite);
            }
            return plan;
        }

        public static TrackDeleteResult Execute(TrackDeletePlan plan, ScanReport report,
            IWpdSession session, GarminPaths paths)
        {
            return Execute(plan, report, session, paths, null);
        }

        public static TrackDeleteResult Execute(TrackDeletePlan plan, ScanReport report,
            IWpdSession session, GarminPaths paths, Action<string, int, int> progress)
        {
            if (!paths.RootTrusted)
                throw new InvalidOperationException("Untrusted media root; refusing write");

            Dictionary<string, TrackInfo> known =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo track in report.Tracks)
                known[DevicePaths.Normalize(track.Path)] = track;

            foreach (TrackInfo track in plan.Tracks)
            {
                paths.WriteGuard.ThrowIfNotAllowed(track.Path);
                if (!known.ContainsKey(DevicePaths.Normalize(track.Path)))
                    throw new InvalidOperationException("Track not found: " + track.Path);
            }

            Dictionary<string, WpdEntry> snapshot = Snapshot(session);
            foreach (TrackInfo track in plan.Tracks)
            {
                WpdEntry entry;
                if (!snapshot.TryGetValue(DevicePaths.Normalize(track.Path), out entry)
                    || entry.IsFolder || entry.ObjectId != track.ObjectId)
                    throw new InvalidOperationException("Track changed or missing: " + track.Path);
            }
            foreach (PlaylistRewrite rewrite in plan.Rewrites)
            {
                WpdEntry entry;
                if (!snapshot.TryGetValue(DevicePaths.Normalize(rewrite.PlaylistPath), out entry)
                    || entry.IsFolder || entry.ObjectId != rewrite.ObjectId)
                    throw new InvalidOperationException(
                        "Playlist object changed: " + rewrite.PlaylistPath);
            }
            foreach (TrackDeleteTarget emptied in plan.EmptiedPlaylists)
            {
                WpdEntry entry;
                if (!snapshot.TryGetValue(DevicePaths.Normalize(emptied.PlaylistPath), out entry)
                    || entry.IsFolder || entry.ObjectId != emptied.ObjectId)
                    throw new InvalidOperationException(
                        "Playlist object changed: " + emptied.PlaylistPath);
            }

            TrackDeleteResult result = new TrackDeleteResult();
            if (plan.Rewrites.Count > 0)
            {
                if (progress != null) progress("正在重写引用歌单…", 0, plan.Rewrites.Count);
                int rewritten = 0;
                foreach (PlaylistRewrite rewrite in plan.Rewrites)
                {
                    ApplyRewrite(rewrite, snapshot, session);
                    result.RewrittenPlaylists.Add(rewrite.PlaylistPath);
                    result.CompletedSteps.Add("rewrite:" + rewrite.PlaylistPath);
                    rewritten++;
                    if (progress != null)
                        progress("正在重写引用歌单…", rewritten, plan.Rewrites.Count);
                }
            }

            if (plan.EmptiedPlaylists.Count > 0)
            {
                if (progress != null) progress("正在删除变空的歌单…", 0, plan.EmptiedPlaylists.Count);
                int removed = 0;
                foreach (TrackDeleteTarget emptied in plan.EmptiedPlaylists)
                {
                    WpdEntry entry;
                    snapshot.TryGetValue(DevicePaths.Normalize(emptied.PlaylistPath), out entry);
                    if (entry == null
                        || !WpdRetry.DeleteWithReconcile(session, entry.ObjectId,
                            emptied.PlaylistPath))
                        throw new InvalidOperationException(
                            "Empty playlist deletion did not take effect: "
                            + emptied.PlaylistPath);
                    result.DeletedEmptyPlaylists.Add(emptied.PlaylistPath);
                    result.CompletedSteps.Add("delete-empty-playlist:" + emptied.PlaylistPath);
                    removed++;
                    if (progress != null)
                        progress("正在删除变空的歌单…", removed, plan.EmptiedPlaylists.Count);
                }
            }

            if (plan.Tracks.Count > 0)
            {
                if (progress != null) progress("正在删除曲目…", 0, plan.Tracks.Count);
                int attempted = 0;
                foreach (TrackInfo track in plan.Tracks)
                {
                    try { session.DeleteObject(track.ObjectId); }
                    catch (COMException) { }
                    attempted++;
                    if (progress != null)
                        progress("正在删除曲目…", attempted, plan.Tracks.Count);
                }

                if (progress != null)
                    progress("正在复核删除结果…", plan.Tracks.Count, plan.Tracks.Count);
                Dictionary<string, WpdEntry> after = Snapshot(session);
                foreach (TrackInfo track in plan.Tracks)
                {
                    WpdEntry remaining;
                    if (after.TryGetValue(DevicePaths.Normalize(track.Path), out remaining))
                    {
                        result.FailedTracks.Add(track);
                    }
                    else
                    {
                        result.DeletedTracks++;
                        result.CompletedSteps.Add("delete-track:" + track.Path);
                    }
                }
            }
            return result;
        }

        private static void ApplyRewrite(PlaylistRewrite rewrite,
            IDictionary<string, WpdEntry> snapshot, IWpdSession session)
        {
            WpdEntry old;
            if (!snapshot.TryGetValue(DevicePaths.Normalize(rewrite.PlaylistPath), out old)
                || old.IsFolder || old.ObjectId != rewrite.ObjectId)
                throw new InvalidOperationException(
                    "Playlist object changed: " + rewrite.PlaylistPath);

            string parentPath = Path.GetDirectoryName(
                rewrite.PlaylistPath.Replace('/', '\\'));
            WpdEntry parent;
            if (!snapshot.TryGetValue(DevicePaths.Normalize(parentPath), out parent)
                || !parent.IsFolder)
                throw new InvalidOperationException("Playlist parent not found: " + parentPath);

            if (!WpdRetry.DeleteWithReconcile(session, old.ObjectId, rewrite.PlaylistPath))
                throw new InvalidOperationException(
                    "Playlist rewrite delete did not take effect: " + rewrite.PlaylistPath);

            string name = Path.GetFileName(rewrite.PlaylistPath.Replace('/', '\\'));
            try { session.WriteTextFile(parent.ObjectId, name, rewrite.NewContent); }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "OUTCOME_UNKNOWN: rewrite may or may not have been written: "
                    + rewrite.PlaylistPath, ex);
            }
            WpdEntry written = WpdLookup.Find(session, rewrite.PlaylistPath);
            if (written == null || session.ReadTextFile(written.ObjectId) != rewrite.NewContent)
                throw new InvalidOperationException(
                    "Rewrite verification failed for " + rewrite.PlaylistPath);
        }

        private static Dictionary<string, WpdEntry> Snapshot(IWpdSession session)
        {
            Dictionary<string, WpdEntry> map =
                new Dictionary<string, WpdEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (WpdEntry entry in session.EnumerateAll())
            {
                string key = DevicePaths.Normalize(entry.Path);
                if (key.Length > 0) map[key] = entry;
            }
            return map;
        }

        private static int CountEntries(string text)
        {
            return M3uCodec.Parse(text, "").Count;
        }
    }
}
