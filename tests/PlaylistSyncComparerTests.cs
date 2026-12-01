using System;
using System.Collections.Generic;
using System.IO;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class PlaylistSyncComparerTests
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

        private static LocalTrack LocalTrack(string path, long size, string hash)
        {
            LocalTrack track = new LocalTrack();
            track.TrackId = Guid.NewGuid().ToString("N");
            track.Path = path;
            track.Size = size;
            track.ContentHash = hash;
            track.Title = "Song";
            track.Artist = "Artist";
            track.AlbumArtist = "Artist";
            track.Album = "Album";
            track.DurationTicks = 100;
            track.Status = LocalTrackStatus.Ok;
            return track;
        }

        private static TrackInfo DeviceTrack(string path, long size, string title, string artist)
        {
            TrackInfo track = new TrackInfo();
            track.ObjectId = Guid.NewGuid().ToString("N");
            track.Path = path;
            track.Size = (ulong)size;
            track.DurationTicks = 100;
            track.Title = title;
            track.Artist = artist;
            track.Album = "Album";
            return track;
        }

        private static DeviceIndex DeviceWith(params TrackInfo[] tracks)
        {
            DeviceIndex device = new DeviceIndex();
            foreach (TrackInfo track in tracks) device.Tracks.Add(track);
            return device;
        }

        private static void AddWatchPlaylist(DeviceIndex device, string name, params string[] paths)
        {
            PlaylistInfo playlist = new PlaylistInfo();
            playlist.Name = name;
            playlist.File = new WpdEntry();
            playlist.File.ObjectId = Guid.NewGuid().ToString("N");
            playlist.File.Path = "Music\\" + name + ".m3u8";
            playlist.File.Name = name + ".m3u8";
            foreach (string path in paths)
            {
                TrackInfo track = device.FindByPath(path);
                if (track == null) throw new Exception("test setup: missing device track " + path);
                PlaylistEntry entry = new PlaylistEntry();
                entry.Path = track.Path;
                entry.Track = track;
                playlist.Entries.Add(entry);
            }
            device.Playlists.Add(playlist);
        }

        private static WplPlaylist LocalPlaylist(string name)
        {
            WplPlaylist playlist = new WplPlaylist();
            playlist.FilePath = "C:\\Users\\x\\Music\\Playlists\\" + name + ".wpl";
            playlist.Name = name;
            return playlist;
        }

        private static bool InSync(WplPlaylist local, IList<LocalTrack> tracks,
            DeviceIndex device, DeviceLedger ledger, bool orderSensitive)
        {
            return PlaylistSyncComparer.IsInSync(local, tracks, device, ledger, Paths(),
                orderSensitive);
        }

        [Test]
        public static void TargetPathMatchIsInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, null, false), "in sync");
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, null, true), "in sync ordered");
        }

        [Test]
        public static void DifferentOrderDependsOnSetting()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\b.mp3", 200, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList",
                "Music\\Artist\\Album\\b.mp3", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1"),
                LocalTrack("C:\\Music\\b.mp3", 200, "h2")
            };
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, null, false), "ignores order");
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, true), "order matters");
        }

        [Test]
        public static void MissingWatchTrackIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\b.mp3", 200, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1"),
                LocalTrack("C:\\Music\\b.mp3", 200, "h2")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false), "extra local");
        }

        [Test]
        public static void ExtraWatchTrackIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\b.mp3", 200, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList",
                "Music\\Artist\\Album\\a.mp3", "Music\\Artist\\Album\\b.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false), "extra watch");
        }

        [Test]
        public static void MissingWatchPlaylistIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false), "no playlist");
        }

        [Test]
        public static void EmptyLocalPlaylistIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            Check.True(!InSync(LocalPlaylist("MyList"), new List<LocalTrack>(), device, null,
                false), "empty local");
        }

        [Test]
        public static void DanglingWatchEntryIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            PlaylistEntry dangling = new PlaylistEntry();
            dangling.Path = "Music\\Artist\\Album\\gone.mp3";
            dangling.IsDangling = true;
            device.Playlists[0].Entries.Add(dangling);
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false), "dangling");
        }

        [Test]
        public static void ChunkedWatchPlaylistMatches()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\b.mp3", 200, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\c.mp3", 300, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\d.mp3", 400, "Song", "Artist"));
            AddWatchPlaylist(device, "Big",
                "Music\\Artist\\Album\\a.mp3", "Music\\Artist\\Album\\b.mp3");
            AddWatchPlaylist(device, "Big (2)",
                "Music\\Artist\\Album\\c.mp3", "Music\\Artist\\Album\\d.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1"),
                LocalTrack("C:\\Music\\b.mp3", 200, "h2"),
                LocalTrack("C:\\Music\\c.mp3", 300, "h3"),
                LocalTrack("C:\\Music\\d.mp3", 400, "h4")
            };
            Check.True(InSync(LocalPlaylist("Big"), tracks, device, null, true), "chunks ordered");
        }

        [Test]
        public static void NonContiguousChunksAreNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"),
                DeviceTrack("Music\\Artist\\Album\\c.mp3", 300, "Song", "Artist"));
            AddWatchPlaylist(device, "Big", "Music\\Artist\\Album\\a.mp3");
            AddWatchPlaylist(device, "Big (3)", "Music\\Artist\\Album\\c.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1"),
                LocalTrack("C:\\Music\\c.mp3", 300, "h3")
            };
            Check.True(!InSync(LocalPlaylist("Big"), tracks, device, null, false), "gap chunk");
        }

        [Test]
        public static void LedgerHashMappingIsUsed()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Other\\place\\zz.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Other\\place\\zz.mp3");
            DeviceLedger ledger = new DeviceLedger();
            DeviceCopy copy = new DeviceCopy();
            copy.ContentHash = "h1";
            copy.DevicePath = "Music\\Other\\place\\zz.mp3";
            copy.Size = 100;
            ledger.Entries.Add(copy);
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, ledger, false), "ledger path");
        }

        [Test]
        public static void SuspectedIdentityMappingIsUsed()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Old\\a.mp3", 100, "song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Old\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "")
            };
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, null, false),
                "size/duration/title");
        }

        [Test]
        public static void UnsupportedFormatIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.flac", 100, "h1")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false), "flac");
        }

        [Test]
        public static void MissingStatusIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            LocalTrack track = LocalTrack("C:\\Music\\a.mp3", 100, "h1");
            track.Status = LocalTrackStatus.Missing;
            Check.True(!InSync(LocalPlaylist("MyList"), new List<LocalTrack> { track },
                device, null, false), "missing");
        }

        [Test]
        public static void SameNameDifferentSizeIsNotInSync()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 999, "Other", "Other"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(!InSync(LocalPlaylist("MyList"), tracks, device, null, false),
                "different content at same name");
        }

        [Test]
        public static void DuplicateLocalEntriesCollapse()
        {
            DeviceIndex device = DeviceWith(
                DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            AddWatchPlaylist(device, "MyList", "Music\\Artist\\Album\\a.mp3");
            List<LocalTrack> tracks = new List<LocalTrack>
            {
                LocalTrack("C:\\Music\\a.mp3", 100, "h1"),
                LocalTrack("C:\\Music\\a.mp3", 100, "h1")
            };
            Check.True(InSync(LocalPlaylist("MyList"), tracks, device, null, true), "dedupe");
        }

        [Test]
        public static void SettingsRoundTrip()
        {
            string path = Path.Combine(Path.GetTempPath(),
                "gmm-settings-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppSettings settings = new AppSettings();
                settings.PlaylistCompareOrderSensitive = true;
                settings.IgnoredDuplicateGroups.Add("signature-a");
                settings.IgnoredDuplicateGroups.Add("signature-b");
                AppSettingsStore.SaveTo(path, settings);
                AppSettings loaded = AppSettingsStore.LoadFrom(path);
                Check.True(loaded.PlaylistCompareOrderSensitive, "order setting");
                Check.Equal(2, loaded.IgnoredDuplicateGroups.Count, "ignored groups");
                File.WriteAllText(path, "{broken");
                Check.True(!AppSettingsStore.LoadFrom(path).PlaylistCompareOrderSensitive,
                    "broken json falls back");
                Check.True(!AppSettingsStore.LoadFrom(path + ".missing")
                    .PlaylistCompareOrderSensitive, "missing falls back");
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }
    }
}
