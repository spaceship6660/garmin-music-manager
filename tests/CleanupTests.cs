using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.Tests
{
    public static class CleanupTests
    {
        private static TrackInfo T(string id, string path)
        {
            TrackInfo track = new TrackInfo();
            track.ObjectId = id;
            track.Path = path;
            track.Size = 1;
            track.DurationTicks = 10;
            return track;
        }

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

        private static void AddFake(FakeWpdSession fake, string id, string path)
        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = "D";
            entry.Path = path;
            entry.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(entry);
        }

        [Test]
        public static void VerifiedDuplicateIsPlannedAndKeeperExcludedFromOrphans()
        {
            TrackInfo keeper = T("1", "Music\\a\\x.mp3");
            TrackInfo duplicate = T("2", "Music\\b\\x.mp3");
            ScanReport report = new ScanReport();
            report.ReferenceResolutionComplete = true;
            DuplicateGroup group = new DuplicateGroup();
            group.Tracks.Add(keeper);
            group.Tracks.Add(duplicate);
            group.Keeper = keeper;
            group.Candidates.Add(duplicate);
            report.Duplicates.Add(group);
            report.Orphans.Add(keeper);
            report.Orphans.Add(duplicate);
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1 });
            fake.AddFile("2", new byte[] { 1 });
            CleanupPlan plan = CleanupService.BuildPlan(report, fake, true);
            Check.Equal(1, plan.DuplicateTracks.Count, "one candidate");
            Check.Equal(0, plan.Orphans.Count, "keeper excluded");
            Check.Equal(1, report.VerifiedDuplicateGroupCount, "verified");
        }

        [Test]
        public static void HashMismatchIsNotDeleted()
        {
            TrackInfo keeper = T("1", "Music\\a\\x.mp3");
            TrackInfo duplicate = T("2", "Music\\b\\x.mp3");
            ScanReport report = new ScanReport();
            report.ReferenceResolutionComplete = true;
            DuplicateGroup group = new DuplicateGroup();
            group.Tracks.Add(keeper);
            group.Tracks.Add(duplicate);
            group.Keeper = keeper;
            group.Candidates.Add(duplicate);
            report.Duplicates.Add(group);
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1 });
            fake.AddFile("2", new byte[] { 2 });
            CleanupPlan plan = CleanupService.BuildPlan(report, fake, true);
            Check.Equal(0, plan.DuplicateTracks.Count, "mismatch must not be deleted");
            Check.Equal(0, report.VerifiedDuplicateGroupCount, "not verified");
        }

        [Test]
        public static void IncompleteReferencesRefuseCleanup()
        {
            ScanReport report = new ScanReport();
            report.ReferenceResolutionComplete = false;
            bool threw = false;
            try { CleanupService.BuildPlan(report, new FakeWpdSession(), true); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse incomplete references");
        }

        [Test]
        public static void ExecuteDeletesDuplicatesAndOrphans()
        {
            CleanupPlan plan = new CleanupPlan();
            plan.DuplicateTracks.Add(T("2", "Music\\b\\x.mp3"));
            plan.Orphans.Add(T("3", "Music\\c\\y.mp3"));
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "Music");
            AddFake(fake, "2", "Music\\b\\x.mp3");
            AddFake(fake, "3", "Music\\c\\y.mp3");
            CleanupService.Execute(plan, Paths(), fake);
            Check.True(WpdLookup.Find(fake, "Music\\b\\x.mp3") == null, "duplicate deleted");
            Check.True(WpdLookup.Find(fake, "Music\\c\\y.mp3") == null, "orphan deleted");
        }

        [Test]
        public static void ExecuteRejectsStaleObjectIdBeforeDeleting()
        {
            CleanupPlan plan = new CleanupPlan();
            plan.DuplicateTracks.Add(T("old", "Music\\b\\x.mp3"));
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "Music");
            AddFake(fake, "new", "Music\\b\\x.mp3");
            bool threw = false;
            try { CleanupService.Execute(plan, Paths(), fake); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "stale object must abort");
            Check.True(WpdLookup.Find(fake, "Music\\b\\x.mp3") != null, "track untouched");
        }
    }
}
