using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Services;

namespace GarminMusicManager.Tests
{
    public static class TrackDeleteServiceTests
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

        private static TrackInfo AddTrack(ScanReport report, string path, string objectId)
        {
            TrackInfo track = new TrackInfo();
            track.Path = path;
            track.ObjectId = objectId;
            track.Title = System.IO.Path.GetFileNameWithoutExtension(path);
            report.Tracks.Add(track);
            return track;
        }

        private static PlaylistInfo AddPlaylist(ScanReport report, string name, string objectId,
            params TrackInfo[] tracks)
        {
            PlaylistInfo playlist = new PlaylistInfo();
            playlist.Name = name;
            playlist.File = new WpdEntry();
            playlist.File.Path = "Music\\" + name + ".m3u8";
            playlist.File.ObjectId = objectId;
            playlist.File.Name = name + ".m3u8";
            foreach (TrackInfo track in tracks)
            {
                PlaylistEntry entry = new PlaylistEntry();
                entry.Path = track.Path;
                entry.Track = track;
                playlist.Entries.Add(entry);
            }
            report.Playlists.Add(playlist);
            return playlist;
        }

        private static ScanReport Report()
        {
            ScanReport report = new ScanReport();
            report.ReferenceResolutionComplete = true;
            TrackInfo x = AddTrack(report, "Music\\x.mp3", "TX");
            TrackInfo y = AddTrack(report, "Music\\y.mp3", "TY");
            TrackInfo z = AddTrack(report, "Music\\z.mp3", "TZ");
            AddPlaylist(report, "A", "PA", x, y);
            AddPlaylist(report, "B", "PB", y, z);
            return report;
        }

        private static FakeWpdSession Fake(ScanReport report)
        {
            FakeWpdSession fake = new FakeWpdSession();
            AddFake(fake, "D", "", "Music", true);
            foreach (PlaylistInfo playlist in report.Playlists)
                AddFake(fake, playlist.File.ObjectId, "D", playlist.File.Path, false);
            foreach (TrackInfo track in report.Tracks)
                AddFake(fake, track.ObjectId, "D", track.Path, false);
            return fake;
        }

        private static void AddFake(FakeWpdSession fake, string id, string parentId,
            string path, bool folder)
        {
            WpdEntry entry = new WpdEntry();
            entry.ObjectId = id;
            entry.ParentId = parentId;
            entry.Path = path;
            entry.IsFolder = folder;
            entry.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(entry);
        }

        private static TrackInfo Track(ScanReport report, string path)
        {
            foreach (TrackInfo track in report.Tracks)
                if (string.Equals(track.Path, path, StringComparison.OrdinalIgnoreCase))
                    return track;
            throw new InvalidOperationException("missing test track " + path);
        }

        [Test]
        public static void SelectTrackRewritesAllReferencingPlaylists()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\y.mp3") });
            Check.Equal(1, plan.Tracks.Count, "one track");
            Check.Equal(2, plan.Rewrites.Count, "two rewrites");
            Check.Equal(0, plan.EmptiedPlaylists.Count, "no emptied playlist");
            PlaylistRewrite a = FindRewrite(plan, "Music\\A.m3u8");
            PlaylistRewrite b = FindRewrite(plan, "Music\\B.m3u8");
            Check.True(a != null && a.NewContent.Contains("x.mp3"), "A keeps x");
            Check.True(a != null && !a.NewContent.Contains("y.mp3"), "A removes y");
            Check.True(b != null && b.NewContent.Contains("z.mp3"), "B keeps z");
            Check.True(b != null && !b.NewContent.Contains("y.mp3"), "B removes y");
        }

        [Test]
        public static void EmptyPlaylistIsMarkedForDeletion()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\x.mp3"), Track(report, "Music\\y.mp3") });
            Check.Equal(1, plan.EmptiedPlaylists.Count, "A becomes empty");
            Check.Equal("Music\\A.m3u8", plan.EmptiedPlaylists[0].PlaylistPath, "A");
            Check.Equal(1, plan.Rewrites.Count, "B rewritten");
            Check.Equal("Music\\B.m3u8", plan.Rewrites[0].PlaylistPath, "B");
        }

        [Test]
        public static void IncompleteReferencesAreRejected()
        {
            ScanReport report = Report();
            report.ReferenceResolutionComplete = false;
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            bool threw = false;
            try
            {
                TrackDeleteService.BuildPlan(report, index, Paths(),
                    new TrackInfo[] { Track(report, "Music\\y.mp3") });
            }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse incomplete refs");
        }

        [Test]
        public static void UnknownTrackIsRejected()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackInfo ghost = new TrackInfo();
            ghost.Path = "Music\\ghost.mp3";
            bool threw = false;
            try { TrackDeleteService.BuildPlan(report, index, Paths(), new TrackInfo[] { ghost }); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must refuse unknown track");
        }

        [Test]
        public static void DuplicateSelectionIsDeduplicated()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackInfo y = Track(report, "Music\\y.mp3");
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { y, y });
            Check.Equal(1, plan.Tracks.Count, "deduplicated");
            Check.Equal(2, plan.Rewrites.Count, "two rewrites");
        }

        [Test]
        public static void ExecuteRewritesPlaylistsAndDeletesTrack()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\y.mp3") });
            FakeWpdSession fake = Fake(report);
            TrackDeleteResult result = TrackDeleteService.Execute(plan, report, fake, Paths());
            Check.Equal(1, result.DeletedTracks, "y deleted");
            Check.Equal(0, result.FailedTracks.Count, "no failures");
            Check.Equal(2, result.RewrittenPlaylists.Count, "two rewrites");
            Check.True(WpdLookup.Find(fake, "Music\\y.mp3") == null, "y gone");
            Check.True(WpdLookup.Find(fake, "Music\\x.mp3") != null, "x kept");
            Check.True(WpdLookup.Find(fake, "Music\\z.mp3") != null, "z kept");
            string a = fake.ReadTextFile(WpdLookup.Find(fake, "Music\\A.m3u8").ObjectId);
            string b = fake.ReadTextFile(WpdLookup.Find(fake, "Music\\B.m3u8").ObjectId);
            Check.True(a.Contains("x.mp3") && !a.Contains("y.mp3"), "A rewritten");
            Check.True(b.Contains("z.mp3") && !b.Contains("y.mp3"), "B rewritten");
        }

        [Test]
        public static void ExecuteDeletesEmptiedPlaylist()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\x.mp3"), Track(report, "Music\\y.mp3") });
            FakeWpdSession fake = Fake(report);
            TrackDeleteResult result = TrackDeleteService.Execute(plan, report, fake, Paths());
            Check.Equal(2, result.DeletedTracks, "x and y deleted");
            Check.Equal(1, result.DeletedEmptyPlaylists.Count, "A deleted");
            Check.Equal("Music\\A.m3u8", result.DeletedEmptyPlaylists[0], "A");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") == null, "A gone");
            Check.True(WpdLookup.Find(fake, "Music\\B.m3u8") != null, "B kept");
        }

        [Test]
        public static void ExecuteAbortsWhenTrackChanged()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\y.mp3") });
            FakeWpdSession fake = Fake(report);
            fake.DeleteObject("TY");
            AddFake(fake, "TY2", "D", "Music\\y.mp3", false);
            bool threw = false;
            try { TrackDeleteService.Execute(plan, report, fake, Paths()); }
            catch (InvalidOperationException) { threw = true; }
            Check.True(threw, "must abort on changed track");
            Check.True(WpdLookup.Find(fake, "Music\\y.mp3") != null, "y still there");
            Check.True(WpdLookup.Find(fake, "Music\\A.m3u8") != null, "A untouched");
        }

        [Test]
        public static void ExecuteReportsFailedTrackDelete()
        {
            ScanReport report = Report();
            PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
            TrackDeletePlan plan = TrackDeleteService.BuildPlan(report, index, Paths(),
                new TrackInfo[] { Track(report, "Music\\y.mp3") });
            FakeWpdSession fake = Fake(report);
            fake.FailDeletes.Add("TY");
            TrackDeleteResult result = TrackDeleteService.Execute(plan, report, fake, Paths());
            Check.Equal(0, result.DeletedTracks, "none deleted");
            Check.Equal(1, result.FailedTracks.Count, "y failed");
            Check.Equal("Music\\y.mp3", result.FailedTracks[0].Path, "y");
            Check.Equal(2, result.RewrittenPlaylists.Count, "playlists still rewritten");
        }

        private static PlaylistRewrite FindRewrite(TrackDeletePlan plan, string path)
        {
            foreach (PlaylistRewrite rewrite in plan.Rewrites)
                if (string.Equals(rewrite.PlaylistPath, path, StringComparison.OrdinalIgnoreCase))
                    return rewrite;
            return null;
        }
    }
}
