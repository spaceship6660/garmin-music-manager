using System;
using System.Collections.Generic;
using System.IO;

namespace GarminMusicManager.Core.Library
{
    public interface ILocalFileDeleter
    {
        void DeleteFile(string path, bool permanent);
        void DeleteFolder(string path, bool permanent);
    }

    public static class LocalDeleteService
    {
        public static LocalDeleteResult Execute(LocalDeletePlan plan, bool permanent,
            ILocalFileDeleter deleter, Action<LocalDeleteProgress> progress,
            Func<bool> cancelled)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            if (deleter == null) throw new ArgumentNullException("deleter");
            LocalDeleteResult result = new LocalDeleteResult();
            int total = plan.Folders.Count + plan.Files.Count;
            int index = 0;
            foreach (string folder in plan.Folders)
            {
                index++;
                if (cancelled != null && cancelled())
                {
                    result.Cancelled = true;
                    break;
                }
                Report(progress, "删除文件夹", index, total, folder);
                try
                {
                    if (Directory.Exists(folder))
                    {
                        deleter.DeleteFolder(folder, permanent);
                        if (Directory.Exists(folder))
                            throw new IOException("删除后文件夹仍然存在");
                    }
                    result.DeletedFolders.Add(folder);
                }
                catch (Exception ex)
                {
                    AddFailure(result, folder, ex, true);
                }
            }
            if (!result.Cancelled)
            {
                foreach (string file in plan.Files)
                {
                    index++;
                    if (cancelled != null && cancelled())
                    {
                        result.Cancelled = true;
                        break;
                    }
                    Report(progress, "删除文件", index, total, file);
                    try
                    {
                        if (File.Exists(file))
                        {
                            deleter.DeleteFile(file, permanent);
                            if (File.Exists(file))
                                throw new IOException("删除后文件仍然存在");
                        }
                        result.DeletedFiles.Add(file);
                    }
                    catch (Exception ex)
                    {
                        AddFailure(result, file, ex, false);
                    }
                }
            }
            return result;
        }

        public static int ApplyIndex(LocalDeletePlan plan, LocalDeleteResult result,
            LibraryIndex index)
        {
            if (plan == null || result == null || index == null) return 0;
            HashSet<string> deletedFolders = NormalizeSet(result.DeletedFolders);
            HashSet<string> failedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalDeleteFailure failure in result.Failed)
                if (failure.IsFolder)
                    failedFolders.Add(LibraryIndex.NormalizePath(failure.Path));
            HashSet<string> deletedFiles = NormalizeSet(result.DeletedFiles);
            HashSet<string> failedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalDeleteFailure failure in result.Failed)
                if (!failure.IsFolder)
                    failedFiles.Add(LibraryIndex.NormalizePath(failure.Path));

            HashSet<string> plannedTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LocalTrack track in plan.Tracks)
            {
                string key = !string.IsNullOrEmpty(track.TrackId)
                    ? track.TrackId : LibraryIndex.NormalizePath(track.Path);
                plannedTracks.Add(key);
            }
            int removed = 0;
            for (int i = index.Tracks.Count - 1; i >= 0; i--)
            {
                LocalTrack track = index.Tracks[i];
                string path = LibraryIndex.NormalizePath(track.Path);
                bool underDeleted = IsUnderAny(path, deletedFolders);
                bool underFailed = IsUnderAny(path, failedFolders);
                bool fileDeleted = deletedFiles.Contains(path);
                bool fileFailed = failedFiles.Contains(path);
                if (underDeleted || fileDeleted)
                {
                    index.Tracks.RemoveAt(i);
                    removed++;
                    continue;
                }
                string key = !string.IsNullOrEmpty(track.TrackId)
                    ? track.TrackId : path;
                if (!plannedTracks.Contains(key)) continue;
                if (underFailed || fileFailed) continue;
                if (!File.Exists(path))
                {
                    index.Tracks.RemoveAt(i);
                    removed++;
                }
            }

            HashSet<string> plannedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LibraryFolder planned in plan.WatchedRoots)
                plannedRoots.Add(LibraryIndex.NormalizeRoot(planned.Root));
            for (int i = index.Folders.Count - 1; i >= 0; i--)
            {
                LibraryFolder root = index.Folders[i];
                string path = LibraryIndex.NormalizeRoot(root.Root);
                bool planned = plannedRoots.Contains(path)
                    || IsUnderAny(path, deletedFolders)
                    || IsUnderAny(path, failedFolders);
                if (!planned) continue;
                bool deleted = deletedFolders.Contains(path) || IsUnderAny(path, deletedFolders);
                bool failed = failedFolders.Contains(path) || IsUnderAny(path, failedFolders);
                bool remove = deleted || (!failed && !Directory.Exists(path));
                if (remove) index.Folders.RemoveAt(i);
            }
            return removed;
        }

        private static HashSet<string> NormalizeSet(IEnumerable<string> paths)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
                if (!string.IsNullOrEmpty(path)) set.Add(LibraryIndex.NormalizePath(path));
            return set;
        }

        private static bool IsUnderAny(string path, IEnumerable<string> folders)
        {
            foreach (string folder in folders)
                if (LibraryIndex.IsUnder(path, folder)) return true;
            return false;
        }

        private static void AddFailure(LocalDeleteResult result, string path,
            Exception ex, bool isFolder)
        {
            LocalDeleteFailure failure = new LocalDeleteFailure();
            failure.Path = path;
            failure.Error = ex.Message;
            failure.IsFolder = isFolder;
            result.Failed.Add(failure);
        }

        private static void Report(Action<LocalDeleteProgress> progress, string stage,
            int current, int total, string detail)
        {
            if (progress == null) return;
            LocalDeleteProgress value = new LocalDeleteProgress();
            value.Stage = stage;
            value.Current = current;
            value.Total = total;
            value.Detail = detail;
            progress(value);
        }
    }
}