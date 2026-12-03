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

        private static void AddExistingTrack(FakeWpdSession fake, string path)
        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = "T" + Guid.NewGuid().ToString("N");
            entry.ParentId = "D";
            entry.Path = path;
            entry.Name = Path.GetFileName(path);
            entry.Size = 10;
            fake.AddEntry(entry);
            fake.AddFile(entry.ObjectId, new byte[10]);
        }

        private static void AddPlaylist(FakeWpdSession fake, string objectId,
            string path, string text)
        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = objectId;
            entry.ParentId = "D";
            entry.Path = path;
            entry.Name = Path.GetFileName(path);
            fake.AddEntry(entry);
            fake.AddFile(objectId, System.Text.Encoding.UTF8.GetBytes(text));
        }

        private static ImportItem AlreadyOnDeviceItem(string path)
        {
            ImportItem item = new ImportItem();
            item.Local = new LocalTrack();
            item.Status = ImportItemStatus.AlreadyOnDevice;
            item.ExistingPath = path;
            return item;
        }

        private static int CountLines(string text)
        {
            int count = 0;
            foreach (string line in text.Split(new char[] { '\n' }))
                if (line.Trim().Length > 0) count++;
            return count;
        }

        [Test]
        public static void PlaylistOver200SplitsIntoChunks()
        {
            FakeWpdSession fake = Device();
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = "Big";
            for (int i = 0; i < 205; i++)
            {
                string path = "Music\\Artist\\Album\\t" + i.ToString("000") + ".mp3";
                AddExistingTrack(fake, path);
                plan.Items.Add(AlreadyOnDeviceItem(path));
            }

            ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);

            Check.Equal(2, result.Playlists.Count, "chunk count");
            Check.Equal(200, result.Playlists[0].Entries, "chunk1 entries");
            Check.Equal(5, result.Playlists[1].Entries, "chunk2 entries");
            WpdEntry first = FindByPath(fake, "Music\\Big.m3u8");
            WpdEntry second = FindByPath(fake, "Music\\Big (2).m3u8");
            Check.True(first != null, "chunk1 file");
            Check.True(second != null, "chunk2 file");
            string text1 = fake.ReadTextFile(first.ObjectId);
            string text2 = fake.ReadTextFile(second.ObjectId);
            Check.Equal(200, CountLines(text1), "chunk1 lines");
            Check.Equal(5, CountLines(text2), "chunk2 lines");
            Check.True(text1.Contains("t000.mp3"), "chunk1 first");
            Check.True(text1.Contains("t199.mp3"), "chunk1 last");
            Check.True(!text1.Contains("t200.mp3"), "chunk1 no overflow");
            Check.True(text2.Contains("t200.mp3"), "chunk2 first");
            Check.True(text2.Contains("t204.mp3"), "chunk2 last");
        }

        [Test]
        public static void ReplaceRemovesStaleChunksButKeepsOtherPlaylists()
        {
            FakeWpdSession fake = Device();
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = "Big";
            for (int i = 0; i < 3; i++)
            {
                string path = "Music\\Artist\\Album\\t" + i.ToString("000") + ".mp3";
                AddExistingTrack(fake, path);
                plan.Items.Add(AlreadyOnDeviceItem(path));
            }
            AddPlaylist(fake, "P1", "Music\\Big.m3u8", "0:/Music/old.mp3\r\n");
            AddPlaylist(fake, "P2", "Music\\Big (2).m3u8", "0:/Music/old2.mp3\r\n");
            AddPlaylist(fake, "P3", "Music\\Big (3).m3u8", "0:/Music/old3.mp3\r\n");
            AddPlaylist(fake, "P4", "Music\\Biggie.m3u8", "0:/Music/other.mp3\r\n");
            ImportPlaylistPlan list = new ImportPlaylistPlan();
            list.Name = "Big";
            foreach (ImportItem item in plan.Items) list.Items.Add(item);
            list.ReplaceObjectIds.Add("P1");
            plan.Playlists.Add(list);

            ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);

            Check.Equal(1, result.Playlists.Count, "one chunk");
            Check.Equal(3, result.Playlists[0].Entries, "entries");
            WpdEntry playlist = FindByPath(fake, "Music\\Big.m3u8");
            Check.True(playlist != null, "rewritten playlist");
            Check.Equal(3, CountLines(fake.ReadTextFile(playlist.ObjectId)), "rewritten lines");
            Check.True(FindByPath(fake, "Music\\Big (2).m3u8") == null, "stale chunk 2 removed");
            Check.True(FindByPath(fake, "Music\\Big (3).m3u8") == null, "stale chunk 3 removed");
            WpdEntry other = FindByPath(fake, "Music\\Biggie.m3u8");
            Check.True(other != null, "unrelated playlist kept");
            Check.Equal("0:/Music/other.mp3\r\n", fake.ReadTextFile(other.ObjectId), "unrelated content");
        }

        [Test]
        public static void ReplaceAbortsWhenStalePlaylistCannotBeDeleted()
        {
            FakeWpdSession fake = Device();
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = "Big";
            for (int i = 0; i < 3; i++)
            {
                string path = "Music\\Artist\\Album\\t" + i.ToString("000") + ".mp3";
                AddExistingTrack(fake, path);
                plan.Items.Add(AlreadyOnDeviceItem(path));
            }
            AddPlaylist(fake, "P0", "Music\\Big.m3u8", "0:/Music/old.mp3\r\n");
            fake.FailDeletes.Add("P0");
            ImportPlaylistPlan list = new ImportPlaylistPlan();
            list.Name = "Big";
            foreach (ImportItem item in plan.Items) list.Items.Add(item);
            list.ReplaceObjectIds.Add("P0");
            plan.Playlists.Add(list);

            ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);

            Check.True(!string.IsNullOrEmpty(result.PlaylistError), "replace failure surfaced");
            Check.Equal(1, result.Playlists.Count, "single failed outcome");
            Check.True(!string.IsNullOrEmpty(result.Playlists[0].Error), "outcome error");
            WpdEntry old = FindByPath(fake, "Music\\Big.m3u8");
            Check.True(old != null, "old playlist kept");
            Check.Equal(1, CountLines(fake.ReadTextFile(old.ObjectId)), "old content intact");
            Check.True(FindByPath(fake, "Music\\Big (2).m3u8") == null, "no chunk written");
        }

        [Test]
        public static void ReplaceRemovesStaleChunksWhenDeviceOmitsExtensionInName()
        {
            // 真机 WPD 的 ObjectName 不带扩展名（"Big (2)"），完整文件名只在 OriginalFileName/Path 里。
            FakeWpdSession fake = Device();
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = "Big";
            for (int i = 0; i < 205; i++)
            {
                string path = "Music\\Artist\\Album\\t" + i.ToString("000") + ".mp3";
                AddExistingTrack(fake, path);
                plan.Items.Add(AlreadyOnDeviceItem(path));
            }
            AddRealDevicePlaylist(fake, "P0", "Music\\Big.m3u8", "0:/Music/old.mp3\r\n");
            AddRealDevicePlaylist(fake, "P1", "Music\\Big (2).m3u8", "0:/Music/old2.mp3\r\n");
            ImportPlaylistPlan list = new ImportPlaylistPlan();
            list.Name = "Big";
            foreach (ImportItem item in plan.Items) list.Items.Add(item);
            list.ReplaceObjectIds.Add("P0");
            plan.Playlists.Add(list);

            ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);

            Check.Equal(2, result.Playlists.Count, "chunk count");
            WpdEntry second = FindByPath(fake, "Music\\Big (2).m3u8");
            Check.True(second != null, "chunk 2 recreated");
            Check.Equal(5, CountLines(fake.ReadTextFile(second.ObjectId)), "chunk 2 lines");
            Check.True(FindByPath(fake, "Music\\Big (3).m3u8") == null, "no chunk 3");
        }

        private static void AddRealDevicePlaylist(FakeWpdSession fake, string objectId,
            string path, string text)
        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = objectId;
            entry.ParentId = "D";
            entry.Path = path;
            entry.Name = Path.GetFileNameWithoutExtension(path);
            entry.OriginalFileName = Path.GetFileName(path);
            fake.AddEntry(entry);
            fake.AddFile(objectId, System.Text.Encoding.UTF8.GetBytes(text));
        }

        [Test]
        public static void ChunkNamesAvoidExistingPlaylistFiles()
        {
            FakeWpdSession fake = Device();
            AddPlaylist(fake, "USER", "Music\\Big (2).m3u8", "0:/Music/user.mp3\r\n");
            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = "Big";
            for (int i = 0; i < 205; i++)
            {
                string path = "Music\\Artist\\Album\\t" + i.ToString("000") + ".mp3";
                AddExistingTrack(fake, path);
                plan.Items.Add(AlreadyOnDeviceItem(path));
            }

            ImportResult result = ImportService.Execute(plan, fake, Paths(), null, null, null);

            Check.Equal(2, result.Playlists.Count, "chunk count");
            Check.True(FindByPath(fake, "Music\\Big.m3u8") != null, "chunk1");
            Check.Equal("Big (3).m3u8", result.Playlists[1].Name, "chunk2 avoids user file");
            Check.True(FindByPath(fake, "Music\\Big (3).m3u8") != null, "chunk2 file");
            WpdEntry user = FindByPath(fake, "Music\\Big (2).m3u8");
            Check.True(user != null, "user playlist kept");
            Check.Equal("0:/Music/user.mp3\r\n", fake.ReadTextFile(user.ObjectId), "user content");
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
