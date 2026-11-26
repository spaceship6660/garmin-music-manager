using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Core.Services
{
    public enum DeleteMode { PlaylistOnly, ExclusiveTracks, AllTracks }

    public sealed class DeletePlan
    {
        public string PlaylistPath { get; set; }
        public string PlaylistName { get; set; }
        public string PlaylistObjectId { get; set; }
        public DeleteMode Mode { get; set; }
        public List<string> TrackPaths { get; set; }
        public List<string> SharedTrackPaths { get; set; }
        public List<PlaylistRewrite> Rewrites { get; set; }

        public DeletePlan()
        {
            PlaylistPath = "";
            PlaylistName = "";
            PlaylistObjectId = "";
            TrackPaths = new List<string>();
            SharedTrackPaths = new List<string>();
            Rewrites = new List<PlaylistRewrite>();
        }
    }

    public sealed class PlaylistRewrite
    {
        public string PlaylistPath { get; set; }
        public string ObjectId { get; set; }
        public string NewContent { get; set; }

        public PlaylistRewrite()
        {
            PlaylistPath = "";
            ObjectId = "";
            NewContent = "";
        }
    }

    public sealed class DeleteResult
    {
        public int DeletedTracks { get; set; }
        public string DeletedPlaylist { get; set; }
        public List<TrackInfo> FailedTracks { get; set; }
        public List<string> CompletedSteps { get; set; }

        public DeleteResult()
        {
            DeletedPlaylist = "";
            FailedTracks = new List<TrackInfo>();
            CompletedSteps = new List<string>();
        }
    }

    public static class PlaylistDeleteService
    {
        public static bool TryParseMode(string text, out DeleteMode mode)
        {
            if (text == "playlist") { mode = DeleteMode.PlaylistOnly; return true; }
            if (text == "exclusive") { mode = DeleteMode.ExclusiveTracks; return true; }
            if (text == "all") { mode = DeleteMode.AllTracks; return true; }
            mode = DeleteMode.PlaylistOnly;
            return false;
        }

        public static DeletePlan BuildPlan(ScanReport report, PlaylistIndex index, GarminPaths paths,
            string playlistPath, DeleteMode mode)
        {
            string key = DevicePaths.Normalize(playlistPath);
            PlaylistInfo target = null;
            foreach (PlaylistInfo playlist in report.Playlists)
                if (string.Equals(DevicePaths.Normalize(playlist.File.Path), key,
                    StringComparison.OrdinalIgnoreCase)) target = playlist;
            if (target == null) throw new InvalidOperationException("Playlist not found: " + playlistPath);
            if (!paths.RootTrusted) throw new InvalidOperationException("Untrusted media root; refusing write");
            paths.WriteGuard.ThrowIfNotAllowed(target.File.Path);
            if (mode != DeleteMode.PlaylistOnly && !report.ReferenceResolutionComplete)
                throw new InvalidOperationException(
                    "Reference resolution incomplete; refusing refcount-based deletion");

            DeletePlan plan = new DeletePlan();
            plan.PlaylistPath = target.File.Path;
            plan.PlaylistName = target.Name;
            plan.PlaylistObjectId = target.File.ObjectId;
            plan.Mode = mode;
            if (mode == DeleteMode.PlaylistOnly) return plan;

            IList<string> references = index.GetReferencedTracks(target.File.Path);
            HashSet<string> toDelete = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> shared = new List<string>();
            foreach (string track in references)
            {
                int count = index.GetReferenceCount(track);
                if (mode == DeleteMode.ExclusiveTracks && count > 1) continue;
                if (mode == DeleteMode.AllTracks && count > 1) shared.Add(track);
                toDelete.Add(track);
            }
            plan.TrackPaths.AddRange(toDelete);
            foreach (string track in plan.TrackPaths) paths.WriteGuard.ThrowIfNotAllowed(track);

            plan.SharedTrackPaths.AddRange(shared);
            if (shared.Count > 0)
            {
                Dictionary<string, HashSet<string>> removals =
                    new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (string track in shared)
                {
                    foreach (string other in index.GetPlaylistsReferencing(track))
                    {
                        if (string.Equals(DevicePaths.Normalize(other),
                            DevicePaths.Normalize(target.File.Path), StringComparison.OrdinalIgnoreCase))
                            continue;
                        HashSet<string> set;
                        if (!removals.TryGetValue(other, out set))
                        {
                            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            removals[other] = set;
                        }
                        set.Add(track);
                    }
                }
                foreach (KeyValuePair<string, HashSet<string>> pair in removals)
                {
                    paths.WriteGuard.ThrowIfNotAllowed(pair.Key);
                    string newText = index.BuildRewrittenContent(pair.Key, pair.Value);
                    if (CountEntries(newText) == 0)
                        throw new InvalidOperationException(
                            "Aborting: deleting shared tracks would empty playlist " + pair.Key);
                    PlaylistRewrite rewrite = new PlaylistRewrite();
                    rewrite.PlaylistPath = pair.Key;
                    rewrite.ObjectId = index.GetPlaylistObjectId(pair.Key);
                    if (string.IsNullOrEmpty(rewrite.ObjectId))
                        throw new InvalidOperationException("Missing playlist object: " + pair.Key);
                    rewrite.NewContent = newText;
                    plan.Rewrites.Add(rewrite);
                }
            }
            return plan;
        }

        public static DeleteResult Execute(DeletePlan plan, ScanReport report,
            IWpdSession session, GarminPaths paths)
        {
            Dictionary<string, TrackInfo> tracks =
                new Dictionary<string, TrackInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (PlaylistInfo playlist in report.Playlists)
                foreach (PlaylistEntry entry in playlist.Entries)
                    if (entry.Track != null) tracks[entry.Track.Path] = entry.Track;

            foreach (string path in plan.TrackPaths)
            {
                paths.WriteGuard.ThrowIfNotAllowed(path);
                if (!tracks.ContainsKey(path)) throw new InvalidOperationException("Track not found: " + path);
            }

            DeleteResult result = new DeleteResult();

            foreach (PlaylistRewrite rewrite in plan.Rewrites)
            {
                WpdEntry old = WpdLookup.Find(session, rewrite.PlaylistPath);
                if (old == null) throw new InvalidOperationException(
                    "Playlist not found: " + rewrite.PlaylistPath);
                if (old.ObjectId != rewrite.ObjectId) throw new InvalidOperationException(
                    "Playlist object changed: " + rewrite.PlaylistPath);
                string parentPath = Path.GetDirectoryName(rewrite.PlaylistPath.Replace('/', '\\'));
                WpdEntry parent = WpdLookup.Find(session, parentPath);
                if (parent == null || !parent.IsFolder) throw new InvalidOperationException(
                    "Playlist parent not found: " + parentPath);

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
                result.CompletedSteps.Add("rewrite:" + rewrite.PlaylistPath);
            }

            foreach (string path in plan.TrackPaths)
            {
                TrackInfo track = tracks[path];
                WpdEntry current = WpdLookup.Find(session, path);
                if (current == null || current.ObjectId != track.ObjectId || current.IsFolder)
                {
                    result.FailedTracks.Add(track);
                    continue;
                }
                if (!WpdRetry.DeleteWithReconcile(session, track.ObjectId, path))
                {
                    result.FailedTracks.Add(track);
                    continue;
                }
                result.DeletedTracks++;
                result.CompletedSteps.Add("delete-track:" + path);
            }
            if (result.FailedTracks.Count > 0) return result;

            WpdEntry target = WpdLookup.Find(session, plan.PlaylistPath);
            if (target == null || target.ObjectId != plan.PlaylistObjectId)
                throw new InvalidOperationException("Playlist object changed: " + plan.PlaylistPath);
            if (!WpdRetry.DeleteWithReconcile(session, plan.PlaylistObjectId, plan.PlaylistPath))
                throw new InvalidOperationException(
                    "Playlist deletion did not take effect: " + plan.PlaylistPath);
            result.DeletedPlaylist = plan.PlaylistPath;
            result.CompletedSteps.Add("delete-playlist:" + plan.PlaylistPath);
            return result;
        }

        private static int CountEntries(string text)
        {
            return M3uCodec.Parse(text, "").Count;
        }
    }

    public static class WpdLookup
    {
        public static WpdEntry Find(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry entry in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(entry.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }
    }
}
