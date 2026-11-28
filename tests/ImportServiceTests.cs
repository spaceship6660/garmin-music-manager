using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class ImportServiceTests
    {
        private static GarminPaths Paths()
        {
            GarminPaths paths = new GarminPaths();
            paths.TrackRoot = "Music";
            paths.PlaylistRoot = "Music";
            paths.Guard = new PathGuard(new string[] { "Music" });
            paths.WriteGuard = new PathGuard(new string[] { "Music" }, true);
            paths.RootTrusted = true;
            return paths;
        }

        private static FakeWpdSession Device()
        {
            FakeWpdSession fake = new FakeWpdSession();
            WpdEntry root = new WpdEntry();
            root.ObjectId = "D";
            root.Path = "Music";
            root.Name = "Music";
            root.IsFolder = true;
            fake.AddEntry(root);
            return fake;
        }

        private static LocalTrack Local(string dir, string name, byte[] data)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, data);
            LocalTrack track = new LocalTrack();
            track.TrackId = Guid.NewGuid().ToString("N");
            track.Path = path;
            track.Size = data.Length;
            track.ContentHash = "hash-" + name;
            track.Title = "Song";
            track.Artist = "Artist";
            track.Album = "Album";
            track.DurationTicks = 100;
            track.Status = LocalTrackStatus.Ok;
            return track;
        }

        private static ImportPlan Plan(LocalTrack track, string playlist)
        {
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = !string.IsNullOrEmpty(playlist);
            plan.Options.PlaylistName = playlist ?? "";
            ImportItem item = new ImportItem();
            item.Local = track;
            item.Status = ImportItemStatus.New;
            item.TargetPath = "Music\\Artist\\Album\\" + Path.GetFileName(track.Path);
            item.Size = track.Size;
            plan.Items.Add(item);
            return plan;
        }

        private static WpdEntry FindByPath(FakeWpdSession fake, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry entry in fake.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(entry.Path), key,
                    StringComparison.OrdinalIgnoreCase)) return entry;
            return null;
        }

        [Test]
        public static void WritesFileAndPlaylist()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                byte[] data = new byte[] { 1, 2, 3, 4, 5 };
                LocalTrack track = Local(dir, "a.mp3", data);
                FakeWpdSession fake = Device();
                ImportPlan plan = Plan(track, "Test");
                DeviceLedger ledger = new DeviceLedger();
                ledger.PnpId = "test-" + Guid.NewGuid().ToString("N");
                ImportResult result = ImportService.Execute(plan, fake, Paths(), ledger, null, null);

                Check.Equal(1, result.Succeeded, "succeeded");
                Check.Equal(5L, result.BytesWritten, "bytes");
                WpdEntry written = FindByPath(fake, "Music\\Artist\\Album\\a.mp3");
                Check.True(written != null, "file");
                Check.Equal(5, fake.ReadFile(written.ObjectId).Length, "bytes written");
                Check.True(ledger.FindByHash(track.ContentHash) != null, "ledger");
                WpdEntry playlist = FindByPath(fake, "Music\\Test.m3u8");
                Check.True(playlist != null, "playlist");
                string text = fake.ReadTextFile(playlist.ObjectId);
                Check.True(text.Contains("0:/Music/Artist/Album/a.mp3"), "playlist line");
                File.Delete(DeviceLedger.PathFor(ledger.PnpId));
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void OverwriteReplacesTarget()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack track = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                FakeWpdSession fake = Device();
                WpdEntry old = new WpdEntry();
                old.ObjectId = "OLD";
                old.ParentId = "D";
                old.Path = "Music\\Artist\\Album\\a.mp3";
                old.Name = "a.mp3";
                old.Size = 3;
                fake.AddEntry(old);
                fake.AddFile("OLD", new byte[] { 9, 9, 9 });
                ImportPlan plan = Plan(track, null);
                plan.Items[0].ExistingPath = plan.Items[0].TargetPath;
                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(1, result.Succeeded, "succeeded");
                WpdEntry written = FindByPath(fake, plan.Items[0].TargetPath);
                Check.True(written != null, "new file");
                Check.Equal(1, fake.ReadFile(written.ObjectId)[0], "new bytes");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void FailedWriteIsReportedAndNoPlaylist()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack track = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                FakeWpdSession fake = Device();
                fake.FailWrites.Add("a.mp3");
                ImportPlan plan = Plan(track, "Test");
                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(0, result.Succeeded, "no success");
                Check.Equal(1, result.Failed, "failed");
                Check.True(result.PlaylistName.Length == 0, "no playlist");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void PlaylistIncludesSkippedConflictAndSuspected()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack track = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                FakeWpdSession fake = Device();
                WpdEntry conflict = new WpdEntry();
                conflict.ObjectId = "C1";
                conflict.ParentId = "D";
                conflict.Path = "Music\\Other\\same.mp3";
                conflict.Name = "same.mp3";
                conflict.Size = 9;
                fake.AddEntry(conflict);
                fake.AddFile("C1", new byte[9]);
                WpdEntry suspected = new WpdEntry();
                suspected.ObjectId = "S1";
                suspected.ParentId = "D";
                suspected.Path = "Music\\Other\\b.mp3";
                suspected.Name = "b.mp3";
                suspected.Size = 7;
                fake.AddEntry(suspected);
                fake.AddFile("S1", new byte[7]);

                ImportPlan plan = Plan(track, "Mix");
                ImportItem conflictItem = new ImportItem();
                conflictItem.Local = Local(dir, "c.mp3", new byte[] { 4, 5 });
                conflictItem.Status = ImportItemStatus.Conflict;
                conflictItem.ExistingPath = "Music\\Other\\same.mp3";
                plan.Items.Add(conflictItem);
                ImportItem suspectedItem = new ImportItem();
                suspectedItem.Local = Local(dir, "d.mp3", new byte[] { 6, 7 });
                suspectedItem.Status = ImportItemStatus.SuspectedAlready;
                suspectedItem.ExistingPath = "Music\\Other\\b.mp3";
                plan.Items.Add(suspectedItem);

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(1, result.Succeeded, "succeeded");
                WpdEntry playlist = FindByPath(fake, "Music\\Mix.m3u8");
                Check.True(playlist != null, "playlist");
                string text = fake.ReadTextFile(playlist.ObjectId);
                Check.True(text.Contains("0:/Music/Artist/Album/a.mp3"), "imported track");
                Check.True(text.Contains("0:/Music/Other/same.mp3"), "conflict track");
                Check.True(text.Contains("0:/Music/Other/b.mp3"), "suspected track");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void PlaylistCanBeCreatedWithoutNewWrites()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack track = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                FakeWpdSession fake = Device();
                WpdEntry existing = new WpdEntry();
                existing.ObjectId = "E1";
                existing.ParentId = "D";
                existing.Path = "Music\\Other\\b.mp3";
                existing.Name = "b.mp3";
                existing.Size = 7;
                fake.AddEntry(existing);
                fake.AddFile("E1", new byte[7]);

                ImportPlan plan = new ImportPlan();
                plan.Options.CreatePlaylist = true;
                plan.Options.PlaylistName = "OnlyExisting";
                ImportItem item = new ImportItem();
                item.Local = track;
                item.Status = ImportItemStatus.AlreadyOnDevice;
                item.ExistingPath = "Music\\Other\\b.mp3";
                plan.Items.Add(item);

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(0, result.Succeeded, "nothing written");
                Check.Equal(0, result.Failed, "no failures");
                Check.Equal(1, result.Playlists.Count, "one playlist");
                WpdEntry playlist = FindByPath(fake, "Music\\OnlyExisting.m3u8");
                Check.True(playlist != null, "playlist");
                Check.True(fake.ReadTextFile(playlist.ObjectId)
                    .Contains("0:/Music/Other/b.mp3"), "existing path");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void WritesSeparatePlaylists()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack first = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                LocalTrack second = Local(dir, "b.mp3", new byte[] { 4, 5, 6 });
                FakeWpdSession fake = Device();
                ImportPlan plan = new ImportPlan();
                plan.Options.CreatePlaylist = true;
                plan.Options.PlaylistName = "ignored";
                ImportItem itemA = new ImportItem();
                itemA.Local = first;
                itemA.Status = ImportItemStatus.New;
                itemA.TargetPath = "Music\\Artist\\Album\\a.mp3";
                itemA.Size = first.Size;
                ImportItem itemB = new ImportItem();
                itemB.Local = second;
                itemB.Status = ImportItemStatus.New;
                itemB.TargetPath = "Music\\Artist\\Album\\b.mp3";
                itemB.Size = second.Size;
                plan.Items.Add(itemA);
                plan.Items.Add(itemB);
                ImportPlaylistPlan listA = new ImportPlaylistPlan();
                listA.Name = "FolderA";
                listA.Items.Add(itemA);
                ImportPlaylistPlan listB = new ImportPlaylistPlan();
                listB.Name = "FolderB";
                listB.Items.Add(itemB);
                plan.Playlists.Add(listA);
                plan.Playlists.Add(listB);

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(2, result.Succeeded, "two files");
                Check.Equal(2, result.Playlists.Count, "two playlists");
                WpdEntry playlistA = FindByPath(fake, "Music\\FolderA.m3u8");
                WpdEntry playlistB = FindByPath(fake, "Music\\FolderB.m3u8");
                Check.True(playlistA != null, "playlist a");
                Check.True(playlistB != null, "playlist b");
                Check.True(fake.ReadTextFile(playlistA.ObjectId)
                    .Contains("0:/Music/Artist/Album/a.mp3"), "a entry");
                Check.True(fake.ReadTextFile(playlistB.ObjectId)
                    .Contains("0:/Music/Artist/Album/b.mp3"), "b entry");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void ImportVerifiesWritesOncePerBatch()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                FakeWpdSession fake = Device();
                ImportPlan plan = new ImportPlan();
                plan.Options.CreatePlaylist = true;
                plan.Options.PlaylistName = "Batch";
                for (int i = 0; i < 6; i++)
                {
                    LocalTrack track = Local(dir, "t" + i + ".mp3",
                        new byte[] { (byte)(i + 1) });
                    ImportItem item = new ImportItem();
                    item.Local = track;
                    item.Status = ImportItemStatus.New;
                    item.TargetPath = "Music\\Artist\\Album\\t" + i + ".mp3";
                    item.Size = track.Size;
                    plan.Items.Add(item);
                }

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                int calls = fake.EnumerateCalls;
                Check.Equal(6, result.Succeeded, "succeeded");
                Check.True(calls <= 6, "enumerations=" + calls);
                Check.True(FindByPath(fake, "Music\\Batch.m3u8") != null, "playlist");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void DuplicateInSecondPlaylistResolvesFirstImport()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack first = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                LocalTrack duplicate = Local(dir, "copy.mp3", new byte[] { 1, 2, 3 });
                duplicate.ContentHash = first.ContentHash;
                FakeWpdSession fake = Device();
                ImportPlan plan = new ImportPlan();
                plan.Options.CreatePlaylist = true;
                ImportItem itemA = new ImportItem();
                itemA.Local = first;
                itemA.Status = ImportItemStatus.New;
                itemA.TargetPath = "Music\\Artist\\Album\\a.mp3";
                itemA.Size = first.Size;
                ImportItem itemB = new ImportItem();
                itemB.Local = duplicate;
                itemB.Status = ImportItemStatus.Duplicate;
                plan.Items.Add(itemA);
                plan.Items.Add(itemB);
                ImportPlaylistPlan listA = new ImportPlaylistPlan();
                listA.Name = "FolderA";
                listA.Items.Add(itemA);
                ImportPlaylistPlan listB = new ImportPlaylistPlan();
                listB.Name = "FolderB";
                listB.Items.Add(itemB);
                plan.Playlists.Add(listA);
                plan.Playlists.Add(listB);

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(1, result.Succeeded, "one write");
                WpdEntry playlistB = FindByPath(fake, "Music\\FolderB.m3u8");
                Check.True(playlistB != null, "second playlist");
                Check.True(fake.ReadTextFile(playlistB.ObjectId)
                    .Contains("0:/Music/Artist/Album/a.mp3"), "resolved duplicate");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void PlaylistIncludesAlreadyPresentTracks()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                LocalTrack track = Local(dir, "a.mp3", new byte[] { 1, 2, 3 });
                FakeWpdSession fake = Device();
                WpdEntry existing = new WpdEntry();
                existing.ObjectId = "E1";
                existing.ParentId = "D";
                existing.Path = "Music\\Other\\b.mp3";
                existing.Name = "b.mp3";
                existing.Size = 7;
                fake.AddEntry(existing);
                fake.AddFile("E1", new byte[7]);

                ImportPlan plan = Plan(track, "Mix");
                ImportItem already = new ImportItem();
                LocalTrack other = new LocalTrack();
                other.TrackId = "other";
                other.Path = Path.Combine(dir, "b.mp3");
                other.Size = 7;
                other.Title = "Other";
                other.Artist = "Artist";
                other.Album = "Album";
                other.Status = LocalTrackStatus.Ok;
                already.Local = other;
                already.Status = ImportItemStatus.AlreadyOnDevice;
                already.ExistingPath = "Music\\Other\\b.mp3";
                plan.Items.Add(already);

                ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);
                Check.Equal(1, result.Succeeded, "succeeded");
                WpdEntry playlist = FindByPath(fake, "Music\\Mix.m3u8");
                Check.True(playlist != null, "playlist");
                string text = fake.ReadTextFile(playlist.ObjectId);
                Check.True(text.Contains("0:/Music/Artist/Album/a.mp3"), "new track");
                Check.True(text.Contains("0:/Music/Other/b.mp3"), "already track");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }
    }
}
