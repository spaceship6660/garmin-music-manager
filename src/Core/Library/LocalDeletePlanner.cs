using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public static class LocalDeletePlanner
    {
        public static LocalDeletePlan Build(LibraryIndex index, LocalDeleteSelection selection)
        {
            if (index == null) throw new ArgumentNullException("index");
            if (selection == null) selection = new LocalDeleteSelection();
            LocalDeletePlan plan = new LocalDeletePlan();
            Dictionary<string, string> trackKeys = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            HashSet<string> fileKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> folderKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> rootKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            List<LibraryFolder> roots = DistinctRoots(selection.WatchedRoots);
            List<string> folders = DistinctFolders(selection.Folders);
            folders = RemoveCoveredFolders(folders, roots);
            roots = RemoveCoveredRoots(roots, folders);

            foreach (string folder in folders)
            {
                string full = LibraryIndex.NormalizePath(folder);
                string reason;
                if (!LocalDeleteGuard.TryValidate(index, full, true, out reason))
                {
                    plan.BlockedReason = reason;
                    return plan;
                }
                List<LocalTrack> under = TracksUnder(index, full);
                if (HasCloudOnly(under))
                {
                    plan.BlockedReason = "文件夹内有 OneDrive 云端占位文件，拒绝删除";
                    return plan;
                }
                bool exists = Directory.Exists(full);
                if (exists && !folderKeys.Contains(full))
                {
                    folderKeys.Add(full);
                    plan.Folders.Add(full);
                    plan.HasFolderTargets = true;
                    plan.CanRecycle = plan.CanRecycle && LocalDeleteGuard.CanRecycle(full);
                }
                AddTracks(plan, trackKeys, under);
                AddTarget(plan, LocalDeleteTargetKind.Folder, full, under.Count, SumBytes(under), exists);
                AddWatchedRootsUnder(index, plan, rootKeys, full);
            }

            foreach (LibraryFolder root in roots)
            {
                string full = LibraryIndex.NormalizePath(root.Root);
                string reason;
                if (!LocalDeleteGuard.TryValidate(index, full, true, out reason))
                {
                    plan.BlockedReason = reason;
                    return plan;
                }
                List<LocalTrack> under = TracksUnder(index, full);
                if (HasCloudOnly(under))
                {
                    plan.BlockedReason = "监视文件夹内有 OneDrive 云端占位文件，拒绝删除";
                    return plan;
                }
                bool exists = Directory.Exists(full);
                if (exists && !folderKeys.Contains(full))
                {
                    folderKeys.Add(full);
                    plan.Folders.Add(full);
                    plan.HasFolderTargets = true;
                    plan.CanRecycle = plan.CanRecycle && LocalDeleteGuard.CanRecycle(full);
                }
                AddWatchedRoot(plan, rootKeys, root);
                AddWatchedRootsUnder(index, plan, rootKeys, full);
                AddTracks(plan, trackKeys, under);
                AddTarget(plan, LocalDeleteTargetKind.WatchedRoot, full, under.Count,
                    SumBytes(under), exists);
            }

            foreach (LocalTrack track in selection.Tracks)
            {
                if (track == null || string.IsNullOrEmpty(track.Path)) continue;
                string full = LibraryIndex.NormalizePath(track.Path);
                if (IsUnderAny(full, plan.Folders)) continue;
                string reason;
                if (!LocalDeleteGuard.TryValidate(index, full, false, out reason))
                {
                    plan.BlockedReason = reason;
                    return plan;
                }
                if (track.Status == LocalTrackStatus.CloudOnly)
                {
                    plan.BlockedReason = "包含 OneDrive 云端占位文件，拒绝删除";
                    return plan;
                }
                AddTrack(plan, trackKeys, track);
                bool exists = File.Exists(full);
                if (exists && fileKeys.Add(full))
                {
                    plan.Files.Add(full);
                    plan.CanRecycle = plan.CanRecycle && LocalDeleteGuard.CanRecycle(full);
                    AddTarget(plan, LocalDeleteTargetKind.File, full, 1, track.Size, true);
                }
            }

            plan.TrackCount = plan.Tracks.Count;
            long bytes = 0;
            int missing = 0;
            foreach (LocalTrack track in plan.Tracks)
            {
                if (!File.Exists(track.Path)) missing++;
                if (track.Size > 0) bytes += track.Size;
            }
            plan.Bytes = bytes;
            plan.Missing = missing;
            if (plan.TrackCount == 0 && plan.Files.Count == 0 && plan.Folders.Count == 0
                && plan.WatchedRoots.Count == 0)
                plan.BlockedReason = "没有可删除的内容";
            return plan;
        }

        private static List<LibraryFolder> DistinctRoots(IEnumerable<LibraryFolder> source)
        {
            List<LibraryFolder> list = new List<LibraryFolder>();
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return list;
            foreach (LibraryFolder root in source)
            {
                if (root == null || string.IsNullOrEmpty(root.Root)) continue;
                string key = LibraryIndex.NormalizeRoot(root.Root);
                if (keys.Add(key)) list.Add(root);
            }
            return list;
        }

        private static List<string> DistinctFolders(IEnumerable<string> source)
        {
            List<string> list = new List<string>();
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return list;
            foreach (string folder in source)
            {
                if (string.IsNullOrEmpty(folder)) continue;
                string key = LibraryIndex.NormalizePath(folder);
                if (keys.Add(key)) list.Add(key);
            }
            return list;
        }

        private static List<string> RemoveCoveredFolders(List<string> folders,
            IList<LibraryFolder> roots)
        {
            List<string> sorted = new List<string>(folders);
            sorted.Sort(delegate(string a, string b)
            {
                return a.Length.CompareTo(b.Length);
            });
            List<string> kept = new List<string>();
            foreach (string folder in sorted)
            {
                bool covered = false;
                foreach (LibraryFolder root in roots)
                    if (LibraryIndex.IsUnder(folder, root.Root)) { covered = true; break; }
                if (covered) continue;
                foreach (string parent in kept)
                    if (LibraryIndex.IsUnder(folder, parent)) { covered = true; break; }
                if (!covered) kept.Add(folder);
            }
            return kept;
        }

        private static List<LibraryFolder> RemoveCoveredRoots(List<LibraryFolder> roots,
            IList<string> folders)
        {
            List<LibraryFolder> sorted = new List<LibraryFolder>(roots);
            sorted.Sort(delegate(LibraryFolder a, LibraryFolder b)
            {
                return a.Root.Length.CompareTo(b.Root.Length);
            });
            List<LibraryFolder> kept = new List<LibraryFolder>();
            foreach (LibraryFolder root in sorted)
            {
                bool covered = false;
                foreach (string folder in folders)
                    if (LibraryIndex.IsUnder(root.Root, folder)) { covered = true; break; }
                if (covered) continue;
                foreach (LibraryFolder parent in kept)
                    if (LibraryIndex.IsUnder(root.Root, parent.Root)) { covered = true; break; }
                if (!covered) kept.Add(root);
            }
            return kept;
        }

        private static List<LocalTrack> TracksUnder(LibraryIndex index, string folder)
        {
            List<LocalTrack> list = new List<LocalTrack>();
            foreach (LocalTrack track in index.Tracks)
                if (LibraryIndex.IsUnder(track.Path, folder)) list.Add(track);
            return list;
        }

        private static bool HasCloudOnly(IEnumerable<LocalTrack> tracks)
        {
            foreach (LocalTrack track in tracks)
                if (track.Status == LocalTrackStatus.CloudOnly) return true;
            return false;
        }

        private static long SumBytes(IEnumerable<LocalTrack> tracks)
        {
            long bytes = 0;
            foreach (LocalTrack track in tracks)
                if (track.Size > 0) bytes += track.Size;
            return bytes;
        }

        private static void AddTracks(LocalDeletePlan plan, Dictionary<string, string> keys,
            IEnumerable<LocalTrack> tracks)
        {
            foreach (LocalTrack track in tracks) AddTrack(plan, keys, track);
        }

        private static void AddTrack(LocalDeletePlan plan, Dictionary<string, string> keys,
            LocalTrack track)
        {
            string key = !string.IsNullOrEmpty(track.TrackId)
                ? track.TrackId : LibraryIndex.NormalizePath(track.Path);
            if (keys.ContainsKey(key)) return;
            keys[key] = key;
            plan.Tracks.Add(track);
        }

        private static void AddWatchedRoot(LocalDeletePlan plan, HashSet<string> keys,
            LibraryFolder root)
        {
            string key = LibraryIndex.NormalizeRoot(root.Root);
            if (!keys.Add(key)) return;
            LibraryFolder copy = root;
            plan.WatchedRoots.Add(copy);
        }

        private static void AddWatchedRootsUnder(LibraryIndex index, LocalDeletePlan plan,
            HashSet<string> keys, string folder)
        {
            foreach (LibraryFolder root in index.Folders)
            {
                if (!LibraryIndex.IsUnder(root.Root, folder)) continue;
                AddWatchedRoot(plan, keys, root);
            }
        }

        private static void AddTarget(LocalDeletePlan plan, LocalDeleteTargetKind kind,
            string path, int trackCount, long bytes, bool exists)
        {
            LocalDeleteTarget target = new LocalDeleteTarget();
            target.Kind = kind;
            target.Path = path;
            target.TrackCount = trackCount;
            target.Bytes = bytes;
            target.Exists = exists;
            plan.Targets.Add(target);
        }

        private static bool IsUnderAny(string path, IEnumerable<string> folders)
        {
            foreach (string folder in folders)
                if (LibraryIndex.IsUnder(path, folder)) return true;
            return false;
        }
    }
}