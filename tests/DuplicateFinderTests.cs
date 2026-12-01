using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Tests
{
    public static class DuplicateFinderTests
    {
        private static TrackInfo T(string id, string path, ulong size, long duration)
        {
            TrackInfo t = new TrackInfo();
            t.ObjectId = id;
            t.Path = path;
            t.Size = size;
            t.DurationTicks = duration;
            return t;
        }

        private static PlaylistIndex IndexWithAReference(string trackPath)
        {
            PlaylistInfo p = new PlaylistInfo();
            p.Name = "A";
            p.File = new WpdEntry();
            p.File.Path = "Music\\A.m3u8";
            PlaylistEntry e = new PlaylistEntry();
            e.Path = trackPath;
            e.RawPath = trackPath;
            e.RawLine = trackPath;
            p.Entries.Add(e);
            p.OriginalText = trackPath + "\r\n";
            return PlaylistIndex.Build(new PlaylistInfo[] { p });
        }

        [Test]
        public static void GroupsBySizeAndDurationAndKeepsReferenced()
        {
            List<TrackInfo> tracks = new List<TrackInfo> {
                T("1", "Music\\a\\x.mp3", 100, 10),
                T("2", "Music\\b\\x.mp3", 100, 10),
                T("3", "Music\\c\\y.mp3", 200, 20)
            };
            IList<DuplicateGroup> groups = DuplicateFinder.Find(tracks, IndexWithAReference("Music\\a\\x.mp3"));
            Check.Equal(1, groups.Count, "groups");
            Check.Equal("Music\\a\\x.mp3", groups[0].Keeper.Path, "keeper");
            Check.Equal(1, groups[0].Candidates.Count, "candidates");
            Check.Equal("Music\\b\\x.mp3", groups[0].Candidates[0].Path, "candidate");
        }

        [Test]
        public static void MatchingHashKeepsCandidateVerified()
        {
            List<TrackInfo> tracks = new List<TrackInfo> {
                T("1", "Music\\a\\x.mp3", 100, 10),
                T("2", "Music\\b\\x.mp3", 100, 10)
            };
            IList<DuplicateGroup> groups = DuplicateFinder.Find(tracks, PlaylistIndex.Build(new PlaylistInfo[0]));
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1, 2, 3 });
            fake.AddFile("2", new byte[] { 1, 2, 3 });
            DuplicateFinder.VerifyCandidates(groups, fake);
            Check.Equal(1, groups[0].Candidates.Count, "candidate kept");
            Check.True(groups[0].Verified, "verified");
        }

        [Test]
        public static void HashMismatchIsNotDeletable()
        {
            List<TrackInfo> tracks = new List<TrackInfo> {
                T("1", "Music\\a\\x.mp3", 100, 10),
                T("2", "Music\\b\\x.mp3", 100, 10)
            };
            IList<DuplicateGroup> groups = DuplicateFinder.Find(tracks, PlaylistIndex.Build(new PlaylistInfo[0]));
            FakeWpdSession fake = new FakeWpdSession();
            fake.AddFile("1", new byte[] { 1, 2, 3 });
            fake.AddFile("2", new byte[] { 1, 2, 4 });
            DuplicateFinder.VerifyCandidates(groups, fake);
            Check.Equal(0, groups[0].Candidates.Count, "hash mismatch must remove candidate");
            Check.True(!groups[0].Verified, "not verified");
        }

        [Test]
        public static void SignatureIsOrderIndependent()
        {
            DuplicateGroup left = new DuplicateGroup();
            left.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            left.Tracks.Add(T("2", "Music\\b\\x.mp3", 100, 10));
            DuplicateGroup right = new DuplicateGroup();
            right.Tracks.Add(T("2", "Music\\b\\x.mp3", 100, 10));
            right.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            Check.True(DuplicateFinder.Signature(left) == DuplicateFinder.Signature(right),
                "track order must not change signature");
        }

        [Test]
        public static void SignatureChangesWithTrackIdentity()
        {
            DuplicateGroup original = new DuplicateGroup();
            original.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            original.Tracks.Add(T("2", "Music\\b\\x.mp3", 100, 10));
            DuplicateGroup differentPath = new DuplicateGroup();
            differentPath.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            differentPath.Tracks.Add(T("2", "Music\\c\\x.mp3", 100, 10));
            DuplicateGroup differentSize = new DuplicateGroup();
            differentSize.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            differentSize.Tracks.Add(T("2", "Music\\b\\x.mp3", 101, 10));
            DuplicateGroup differentDuration = new DuplicateGroup();
            differentDuration.Tracks.Add(T("1", "Music\\a\\x.mp3", 100, 10));
            differentDuration.Tracks.Add(T("2", "Music\\b\\x.mp3", 100, 11));
            string expected = DuplicateFinder.Signature(original);
            Check.True(expected != DuplicateFinder.Signature(differentPath), "path");
            Check.True(expected != DuplicateFinder.Signature(differentSize), "size");
            Check.True(expected != DuplicateFinder.Signature(differentDuration), "duration");
        }
    }
}
