using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class ImportPlannerTests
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

        private static DeviceIndex Device(ulong freeSpace)
        {
            DeviceIndex device = new DeviceIndex();
            device.FreeSpace = freeSpace;
            return device;
        }

        private static LocalTrack Track(string path, long size, string hash)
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
            track.Path = path;
            track.Size = (ulong)size;
            track.DurationTicks = 100;
            track.Title = title;
            track.Artist = artist;
            track.Album = "Album";
            return track;
        }

        [Test]
        public static void NewTrackIsImportable()
        {
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                Device(1024UL * 1024UL * 1024UL), new DeviceLedger(), Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.New), "new");
            Check.Equal(100L, plan.NewBytes, "bytes");
            Check.True(plan.HasSpace, "space");
            Check.Equal("Music\\Artist\\Album\\a.mp3", plan.Items[0].TargetPath, "target");
        }

        [Test]
        public static void UnsupportedFormatIsSkipped()
        {
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.flac", 100, "h1") },
                Device(1024UL * 1024UL * 1024UL), null, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.Unsupported), "unsupported");
            Check.Equal(0, plan.Importable.Count, "not importable");
        }

        [Test]
        public static void MissingLocalIsUnavailable()
        {
            LocalTrack track = Track("C:\\Music\\a.mp3", 100, "h1");
            track.Status = LocalTrackStatus.Missing;
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { track }, Device(1024UL * 1024UL * 1024UL), null,
                Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.Unavailable), "unavailable");
        }

        [Test]
        public static void ExistingSameSizeIsAlreadyOnDevice()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Artist\\Album\\a.mp3", 100, "Song", "Artist"));
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.AlreadyOnDevice), "already");
            Check.Equal("Music\\Artist\\Album\\a.mp3", plan.Items[0].ExistingPath, "existing");
        }

        [Test]
        public static void ConflictPolicySkip()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Artist\\Album\\a.mp3", 999, "Other", "Other"));
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.Conflict), "conflict");
        }

        [Test]
        public static void ConflictPolicyOverwrite()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Artist\\Album\\a.mp3", 999, "Other", "Other"));
            ImportOptions options = new ImportOptions();
            options.ConflictPolicy = "overwrite";
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), options);
            Check.Equal(1, plan.Count(ImportItemStatus.New), "new");
            Check.Equal("Music\\Artist\\Album\\a.mp3", plan.Items[0].ExistingPath, "existing");
        }

        [Test]
        public static void ConflictPolicyKeepBoth()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Artist\\Album\\a.mp3", 999, "Other", "Other"));
            ImportOptions options = new ImportOptions();
            options.ConflictPolicy = "keepboth";
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), options);
            Check.Equal(1, plan.Count(ImportItemStatus.New), "new");
            Check.True(plan.Items[0].TargetPath.Contains(" (2)"), "suffix");
        }

        [Test]
        public static void SuspectedAlreadyIsSkippedByDefault()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Other\\b.mp3", 100, "Song", "Artist"));
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.SuspectedAlready), "suspected");
        }

        [Test]
        public static void SuspectedCanBeImportedWhenRequested()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Other\\b.mp3", 100, "Song", "Artist"));
            ImportOptions options = new ImportOptions();
            options.IncludeSuspected = true;
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, null, Paths(), options);
            Check.Equal(1, plan.Count(ImportItemStatus.New), "new");
            Check.Equal("Music\\Artist\\Album\\a.mp3", plan.Items[0].TargetPath, "target");
        }

        [Test]
        public static void LedgerMatchIsAlreadyOnDevice()
        {
            DeviceIndex device = Device(1024UL * 1024UL * 1024UL);
            device.Tracks.Add(DeviceTrack("Music\\Other\\b.mp3", 100, "Song", "Artist"));
            DeviceLedger ledger = new DeviceLedger();
            DeviceCopy copy = new DeviceCopy();
            copy.ContentHash = "h1";
            copy.DevicePath = "Music\\Other\\b.mp3";
            copy.Size = 100;
            ledger.Entries.Add(copy);
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                device, ledger, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.AlreadyOnDevice), "already");
        }

        [Test]
        public static void DuplicateSelectionIsSkipped()
        {
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[]
                {
                    Track("C:\\Music\\a.mp3", 100, "h1"),
                    Track("C:\\Music\\b.mp3", 100, "h1")
                },
                Device(1024UL * 1024UL * 1024UL), null, Paths(), new ImportOptions());
            Check.Equal(1, plan.Count(ImportItemStatus.New), "one new");
            Check.Equal(1, plan.Count(ImportItemStatus.Duplicate), "one duplicate");
        }

        [Test]
        public static void NotEnoughSpaceMarksNewItems()
        {
            ImportPlan plan = ImportPlanner.Build(
                new LocalTrack[] { Track("C:\\Music\\a.mp3", 100, "h1") },
                Device(100), null, Paths(), new ImportOptions());
            Check.True(!plan.HasSpace, "no space");
            Check.Equal(1, plan.Count(ImportItemStatus.NoSpace), "no space item");
        }
    }
}
