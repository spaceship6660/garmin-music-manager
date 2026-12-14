using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.Tests
{
    public static class DeleteServiceTests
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

        private static void Add(PlaylistInfo playlist, string path)
        {
            PlaylistEntry entry = new PlaylistEntry();
            entry.Path = path;
            TrackInfo track = new TrackInfo();
            track.Path = path;
            track.ObjectId = path;
            entry.Track = track;
            playlist.Entries.Add(entry);
        }

        private static ScanReport Report()
        {
            ScanReport report = new ScanReport();
            PlaylistInfo a = new PlaylistInfo();
            a.Name = "A";
            a.File = new WpdEntry();
            a.File.Path = "Music\\A.m3u8";
            a.File.ObjectId = "PA";
            Add(a, "Music\\x.mp3");
            Add(a, "Music\\y.mp3");
            PlaylistInfo b = new PlaylistInfo();
            b.Name = "B";
            b.File = new WpdEntry();
            b.File.Path = "Music\\B.m3u8";
            b.File.ObjectId = "PB";
            Add(b, "Music\\y.mp3");
            Add(b, "Music\\z.mp3");
            report.Playlists.Add(a);
            report.Playlists.Add(b);
            report.ReferenceResolutionComplete = true;
            return report;
        }

        private static ScanReport ReportBOnlyY()
        {
            ScanReport report = new ScanReport();
            PlaylistInfo a = new PlaylistInfo();
            a.Name = "A";
            a.File = new WpdEntry();
            a.File.Path = "Music\\A.m3u8";
            a.File.ObjectId = "PA";
            Add(a, "Music\\x.mp3");
            Add(a, "Music\\y.mp3");
            PlaylistInfo b = new PlaylistInfo();
            b.Name = "B";
            b.File = new WpdEntry();
            b.File.Path = "Music\\B.m3u8";
            b.File.ObjectId = "PB";
            Add(b, "Music\\y.mp3");
            report.Playlists.Add(a);
            report.Playlists.Add(b);
            report.ReferenceResolutionComplete = true;
            return report;
        }

        [Test]
        public static void InvalidModeIsRejected()
        {
            DeleteMode mode;
            Check.True(!PlaylistDeleteService.TryParseMode("exlusive", out mode), "invalid mode");
            Check.True(PlaylistDeleteService.TryParseMode("all", out mode), "valid mode");
        }

        [Test]
        public static void AllRefusesToEmptyOtherPlaylist()
        {
            ScanReport report = ReportBOnlyY();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            bool threw = false;
            try
            {
                PlaylistDeleteService.BuildPlan(report, index, Paths(),
                    "Music\\A.m3u8", DeleteMode.AllTracks);
            }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse to empty another playlist");
        }

        [Test]
        public static void PlaylistOnlyHasNoTracks()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.PlaylistOnly);
            Check.Equal(0, plan.TrackPaths.Count, "no tracks");
        }

        [Test]
        public static void ExclusiveSkipsSharedTrack()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.ExclusiveTracks);
            Check.Equal(1, plan.TrackPaths.Count, "only exclusive");
            Check.Equal("Music\\x.mp3", plan.TrackPaths[0], "x");
        }

        [Test]
        public static void AllPlansRewriteForSharedTrack()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.AllTracks);
            Check.Equal(2, plan.TrackPaths.Count, "all tracks");
            Check.Equal(1, plan.Rewrites.Count, "rewrite");
            Check.Equal("Music\\B.m3u8", plan.Rewrites[0].PlaylistPath, "rewrite target");
            Check.True(plan.Rewrites[0].NewContent.Contains("z.mp3"), "rewrite keeps z");
        }

        [Test]
        public static void ExclusiveBlockedWhenReferencesIncomplete()
        {
            ScanReport report = Report();
            report.ReferenceResolutionComplete = false;
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            bool threw = false;
            try
            {
                PlaylistDeleteService.BuildPlan(report, index, Paths(),
                    "Music\\A.m3u8", DeleteMode.ExclusiveTracks);
            }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse incomplete refs");
        }

        [Test]
        public static void ExecutePlaylistOnlyDeletesTarget()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.PlaylistOnly);
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            DeleteResult result = PlaylistDeleteService.Execute(plan, report, fake, Paths());
            Check.Equal("Music\\A.m3u8", result.DeletedPlaylist, "playlist deleted");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") == null, "playlist gone");
        }

        [Test]
        public static void ExecuteAllDeletesTracksAndTarget()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.AllTracks);
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            AddFake(fake, "PB", "D", "Music\\B.m3u8", false);
            AddFake(fake, "Music\\x.mp3", "D", "Music\\x.mp3", false);
            AddFake(fake, "Music\\y.mp3", "D", "Music\\y.mp3", false);
            AddFake(fake, "Music\\z.mp3", "D", "Music\\z.mp3", false);

            int maxTotal = 0;
            int maxCurrent = 0;
            DeleteResult result = PlaylistDeleteService.Execute(plan, report, fake, Paths(),
                delegate(string stage, int current, int total)
                {
                    if (total > 0)
                    {
                        maxTotal = Math.Max(maxTotal, total);
                        maxCurrent = Math.Max(maxCurrent, current);
                    }
                });
            Check.Equal(2, result.DeletedTracks, "two tracks");
            Check.Equal("Music\\A.m3u8", result.DeletedPlaylist, "target deleted");
            Check.Equal(0, result.FailedTracks.Count, "no failures");
            Check.True(WpdLookup.Find(fake, "Music\\x.mp3") == null, "x gone");
            Check.True(WpdLookup.Find(fake, "Music\\y.mp3") == null, "y gone");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") == null, "A gone");
            Check.True(WpdLookup.Find(fake, "Music\\B.m3u8") != null, "B kept");
            Check.Equal(2, maxTotal, "progress total");
            Check.Equal(2, maxCurrent, "progress complete");
        }

        [Test]
        public static void ExecuteStopsBeforePlaylistWhenTrackFails()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.AllTracks);
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            AddFake(fake, "PB", "D", "Music\\B.m3u8", false);
            AddFake(fake, "Music\\x.mp3", "D", "Music\\x.mp3", false);
            AddFake(fake, "Music\\y.mp3", "D", "Music\\y.mp3", false);
            AddFake(fake, "Music\\z.mp3", "D", "Music\\z.mp3", false);
            fake.FailDeletes.Add("Music\\y.mp3");
            DeleteResult result = PlaylistDeleteService.Execute(plan, report, fake, Paths());
            Check.Equal(1, result.FailedTracks.Count, "one failed track");
            Check.Equal("Music\\y.mp3", result.FailedTracks[0].Path, "y");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") != null, "playlist kept on failure");
        }

        [Test]
        public static void ExecuteBatchPlaylistOnlyDeletesEveryTarget()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            List<DeletePlan> plans = new List<DeletePlan>();
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.PlaylistOnly));
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\B.m3u8", DeleteMode.PlaylistOnly));

            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            AddFake(fake, "PB", "D", "Music\\B.m3u8", false);
            AddFake(fake, "Music\\x.mp3", "D", "Music\\x.mp3", false);

            BatchDeleteResult result = PlaylistDeleteService.ExecuteBatchPlaylistOnly(
                plans, fake, Paths(), null);
            // 一次快照校验 + 一次复核；不应按歌单数反复全表枚举。
            Check.Equal(2, fake.EnumerateCalls, "one snapshot and one verify");
            Check.Equal(2, result.DeletedPlaylists.Count, "both playlists deleted");
            Check.Equal(0, result.SurvivedPlaylists.Count, "none survived");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") == null, "A gone");
            Check.True(WpdLookup.Find(fake, "Music\\B.m3u8") == null, "B gone");
            Check.True(WpdLookup.Find(fake, "Music\\x.mp3") != null, "tracks untouched");
        }

        [Test]
        public static void ExecuteBatchRejectsTrackDeletingPlans()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            List<DeletePlan> plans = new List<DeletePlan>();
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.AllTracks));
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            bool threw = false;
            try { PlaylistDeleteService.ExecuteBatchPlaylistOnly(plans, fake, Paths(), null); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "batch must refuse track deletion");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") != null, "nothing deleted");
        }

        [Test]
        public static void ExecuteBatchReportsPlaylistsThatSurviveDelete()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            List<DeletePlan> plans = new List<DeletePlan>();
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.PlaylistOnly));
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\B.m3u8", DeleteMode.PlaylistOnly));

            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA", "D", "Music\\A.m3u8", false);
            AddFake(fake, "PB", "D", "Music\\B.m3u8", false);
            fake.FailDeletes.Add("PA");

            int lastCurrent = 0;
            int lastTotal = 0;
            BatchDeleteResult result = PlaylistDeleteService.ExecuteBatchPlaylistOnly(
                plans, fake, Paths(), delegate(int current, int total)
                {
                    lastCurrent = current;
                    lastTotal = total;
                });
            Check.Equal(1, result.DeletedPlaylists.Count, "B deleted");
            Check.Equal(1, result.SurvivedPlaylists.Count, "A survived");
            Check.Equal("Music\\A.m3u8", result.SurvivedPlaylists[0], "A reported");
            Check.Equal(2, lastTotal, "progress total");
            Check.Equal(2, lastCurrent, "progress complete");
            Check.Equal(3, fake.EnumerateCalls, "snapshot, verify, retry verify");
        }

        [Test]
        public static void ExecuteBatchAbortsWhenObjectChangedBeforeDelete()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            List<DeletePlan> plans = new List<DeletePlan>();
            plans.Add(PlaylistDeleteService.BuildPlan(report, index, Paths(),
                "Music\\A.m3u8", DeleteMode.PlaylistOnly));

            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            AddFake(fake, "PA_NEW", "D", "Music\\A.m3u8", false);
            bool threw = false;
            try { PlaylistDeleteService.ExecuteBatchPlaylistOnly(plans, fake, Paths(), null); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "changed object must abort");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") != null, "nothing deleted");
        }

        private static void AddFake(FakeWpdSession fake, string id, string parentId,
            string path, bool folder)        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = parentId;
            entry.Path = path;
            entry.IsFolder = folder;
            entry.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(entry);
        }
    }
}
