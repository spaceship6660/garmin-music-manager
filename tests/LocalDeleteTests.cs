using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class LocalDeleteTests
    {
        private static string NewRoot()
        {
            string root = Path.Combine(Path.GetTempPath(),
                "gmm-delete-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return root;
        }

        private static string NewFile(string path, int size)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, new byte[size]);
            return path;
        }

        private static LibraryIndex Index(string root)
        {
            LibraryIndex index = new LibraryIndex();
            LibraryFolder folder = new LibraryFolder();
            folder.Root = root;
            folder.Recursive = true;
            folder.Status = LibraryFolderStatus.Online;
            index.Folders.Add(folder);
            return index;
        }

        private static LocalTrack Track(LibraryIndex index, string path, long size)
        {
            LocalTrack track = new LocalTrack();
            track.TrackId = Guid.NewGuid().ToString("N");
            track.Path = path;
            track.FolderRoot = index.Folders[0].Root;
            track.Size = size;
            track.Status = LocalTrackStatus.Ok;
            index.Tracks.Add(track);
            return track;
        }

        [Test]
        public static void FolderWinsOverTrackInsideIt()
        {
            string root = NewRoot();
            try
            {
                string sub = Path.Combine(root, "Album");
                string file = NewFile(Path.Combine(sub, "a.mp3"), 10);
                LibraryIndex index = Index(root);
                LocalTrack track = Track(index, file, 10);

                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Folders.Add(sub);
                selection.Tracks.Add(track);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);

                Check.Equal("", plan.BlockedReason, "not blocked");
                Check.Equal(1, plan.Folders.Count, "folder");
                Check.Equal(0, plan.Files.Count, "file is covered by folder");
                Check.Equal(1, plan.TrackCount, "track record");
                Check.Equal(1, plan.Targets.Count, "target");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void RootRemovesNestedWatchRoot()
        {
            string root = NewRoot();
            try
            {
                string child = Path.Combine(root, "child");
                string file = NewFile(Path.Combine(child, "a.mp3"), 10);
                LibraryIndex index = Index(root);
                LibraryFolder childRoot = new LibraryFolder();
                childRoot.Root = child;
                childRoot.Recursive = true;
                childRoot.Status = LibraryFolderStatus.Online;
                index.Folders.Add(childRoot);
                LocalTrack track = Track(index, file, 10);

                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.WatchedRoots.Add(index.Folders[0]);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);

                Check.Equal("", plan.BlockedReason, "not blocked");
                Check.Equal(2, plan.WatchedRoots.Count, "nested root record");
                Check.Equal(1, plan.TrackCount, "track");
                Check.Equal(1, plan.Folders.Count, "one directory delete");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void MissingTrackOnlyRemovesRecord()
        {
            string root = NewRoot();
            try
            {
                LibraryIndex index = Index(root);
                LocalTrack track = Track(index, Path.Combine(root, "gone.mp3"), 10);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Tracks.Add(track);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);

                Check.Equal("", plan.BlockedReason, "not blocked");
                Check.Equal(0, plan.Files.Count, "no file delete");
                Check.Equal(1, plan.TrackCount, "record");
                Check.Equal(1, plan.Missing, "missing");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void CloudOnlyBlocksDeletion()
        {
            string root = NewRoot();
            try
            {
                string file = NewFile(Path.Combine(root, "cloud.mp3"), 10);
                LibraryIndex index = Index(root);
                LocalTrack track = Track(index, file, 10);
                track.Status = LocalTrackStatus.CloudOnly;
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Tracks.Add(track);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                Check.True(plan.BlockedReason.Contains("云端"), "cloud blocked");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void OutsideWatchRootIsBlocked()
        {
            string root = NewRoot();
            string outside = NewRoot();
            try
            {
                LibraryIndex index = Index(root);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Folders.Add(outside);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                Check.Equal("不在监视文件夹内", plan.BlockedReason, "outside blocked");
            }
            finally
            {
                Directory.Delete(root, true);
                Directory.Delete(outside, true);
            }
        }

        [Test]
        public static void DriveRootIsBlocked()
        {
            string root = NewRoot();
            try
            {
                string drive = Path.GetPathRoot(root);
                LibraryIndex index = new LibraryIndex();
                LibraryFolder folder = new LibraryFolder();
                folder.Root = drive;
                folder.Recursive = true;
                folder.Status = LibraryFolderStatus.Online;
                index.Folders.Add(folder);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.WatchedRoots.Add(folder);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                Check.True(plan.BlockedReason.Contains("盘符根"), "drive root blocked");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void AppDirectoryIsBlocked()
        {
            string app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            LibraryIndex index = new LibraryIndex();
            LibraryFolder folder = new LibraryFolder();
            folder.Root = app;
            folder.Recursive = true;
            folder.Status = LibraryFolderStatus.Online;
            index.Folders.Add(folder);
            LocalDeleteSelection selection = new LocalDeleteSelection();
            selection.WatchedRoots.Add(folder);
            LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
            Check.True(plan.BlockedReason.Contains("程序目录"), "app dir blocked");
        }

        [Test]
        public static void ApplyIndexKeepsFailedAndUnrelatedRecords()
        {
            string root = NewRoot();
            try
            {
                string file = NewFile(Path.Combine(root, "a.mp3"), 10);
                LibraryIndex index = Index(root);
                LocalTrack track = Track(index, file, 10);
                LocalTrack unrelated = Track(index, Path.Combine(root, "other-missing.mp3"), 5);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Tracks.Add(track);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                LocalDeleteResult result = new LocalDeleteResult();
                LocalDeleteFailure failure = new LocalDeleteFailure();
                failure.Path = file;
                failure.Error = "locked";
                failure.IsFolder = false;
                result.Failed.Add(failure);

                int removed = LocalDeleteService.ApplyIndex(plan, result, index);
                Check.Equal(0, removed, "failed file kept");
                Check.Equal(2, index.Tracks.Count, "unrelated missing kept");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void ApplyIndexRemovesDeletedFolderAndRoot()
        {
            string root = NewRoot();
            try
            {
                string file = NewFile(Path.Combine(root, "Album", "a.mp3"), 10);
                LibraryIndex index = Index(root);
                Track(index, file, 10);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.WatchedRoots.Add(index.Folders[0]);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                LocalDeleteResult result = new LocalDeleteResult();
                result.DeletedFolders.Add(root);
                LocalDeleteService.ApplyIndex(plan, result, index);
                Check.Equal(0, index.Tracks.Count, "track removed");
                Check.Equal(0, index.Folders.Count, "root removed");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void ServiceReportsFailureAndKeepsFile()
        {
            string root = NewRoot();
            try
            {
                string file = NewFile(Path.Combine(root, "a.mp3"), 10);
                LibraryIndex index = Index(root);
                LocalTrack track = Track(index, file, 10);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Tracks.Add(track);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                FakeFileDeleter deleter = new FakeFileDeleter();
                deleter.FailPath = file;
                LocalDeleteResult result = LocalDeleteService.Execute(plan, true, deleter, null, null);
                Check.Equal(1, result.Failed.Count, "failure");
                LocalDeleteService.ApplyIndex(plan, result, index);
                Check.Equal(1, index.Tracks.Count, "record kept");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void ServiceDeletesFolderAndFile()
        {
            string root = NewRoot();
            try
            {
                string folder = Path.Combine(root, "Album");
                string file = NewFile(Path.Combine(folder, "a.mp3"), 10);
                string outside = NewFile(Path.Combine(root, "b.mp3"), 5);
                LibraryIndex index = Index(root);
                Track(index, file, 10);
                Track(index, outside, 5);
                LocalDeleteSelection selection = new LocalDeleteSelection();
                selection.Folders.Add(folder);
                selection.Tracks.Add(index.Tracks[0]);
                selection.Tracks.Add(index.Tracks[1]);
                LocalDeletePlan plan = LocalDeletePlanner.Build(index, selection);
                FakeFileDeleter deleter = new FakeFileDeleter();
                LocalDeleteResult result = LocalDeleteService.Execute(plan, true, deleter, null, null);
                Check.Equal(0, result.Failed.Count, "no failures");
                Check.Equal(1, result.DeletedFolders.Count, "folder deleted");
                Check.Equal(1, result.DeletedFiles.Count, "file deleted");
                LocalDeleteService.ApplyIndex(plan, result, index);
                Check.Equal(0, index.Tracks.Count, "records removed");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public static void ShellDeleterDeletesFileAndFolderPermanently()
        {
            string root = NewRoot();
            try
            {
                string file = NewFile(Path.Combine(root, "a.mp3"), 10);
                string folder = Path.Combine(root, "Album");
                NewFile(Path.Combine(folder, "b.mp3"), 10);
                ShellFileDeleter deleter = new ShellFileDeleter();
                deleter.DeleteFile(file, true);
                deleter.DeleteFolder(folder, true);
                Check.True(!File.Exists(file), "file deleted");
                Check.True(!Directory.Exists(folder), "folder deleted");
            }
            finally { Directory.Delete(root, true); }
        }

        private sealed class FakeFileDeleter : ILocalFileDeleter
        {
            public string FailPath = "";
            public void DeleteFile(string path, bool permanent)
            {
                if (string.Equals(path, FailPath, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("simulated failure");
                File.Delete(path);
            }
            public void DeleteFolder(string path, bool permanent)
            {
                if (string.Equals(path, FailPath, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("simulated failure");
                Directory.Delete(path, true);
            }
        }
    }
}