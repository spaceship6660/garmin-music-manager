using System;
using System.IO;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class LibraryScannerTests
    {
        [Test]
        public static void ScansFilesAndTracksMoves()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-scan-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string a = Path.Combine(dir, "a.wav");
                string b = Path.Combine(dir, "b.wav");
                File.WriteAllBytes(a, ToneWav.CreateSilence(8000, 1));
                File.WriteAllBytes(b, ToneWav.CreateSilence(8000, 2));

                LibraryIndex index = new LibraryIndex();
                index.AddFolder(dir, true);
                LibraryScanResult first = LibraryScanner.Scan(index, null, null);
                Check.Equal(2, index.Tracks.Count, "first scan");
                Check.Equal(2, first.Total, "first total");
                LocalTrack trackA = index.FindTrack(a);
                LocalTrack trackB = index.FindTrack(b);
                Check.True(trackA != null && trackB != null, "both tracks");
                string idA = trackA.TrackId;
                string idB = trackB.TrackId;

                string moved = Path.Combine(dir, "renamed.wav");
                File.Move(a, moved);
                LibraryScanResult second = LibraryScanner.Scan(index, null, null);
                Check.Equal(2, index.Tracks.Count, "no duplicate after move");
                Check.Equal(1, second.Relinked, "relinked");
                Check.True(index.FindTrack(a) == null, "old path gone");
                LocalTrack movedTrack = index.FindTrack(moved);
                Check.True(movedTrack != null, "new path");
                Check.Equal(idA, movedTrack.TrackId, "track id preserved");

                File.Delete(b);
                LibraryScanResult third = LibraryScanner.Scan(index, null, null);
                Check.Equal(2, index.Tracks.Count, "record kept when missing");
                Check.Equal(1, third.Missing, "missing");
                Check.Equal(LocalTrackStatus.Missing, index.FindTrack(b).Status, "missing status");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void NestedFoldersIndexEachFileOnce()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-scan-" + Guid.NewGuid().ToString("N"));
            string sub = Path.Combine(dir, "sub");
            Directory.CreateDirectory(sub);
            try
            {
                string file = Path.Combine(sub, "a.wav");
                File.WriteAllBytes(file, ToneWav.CreateSilence(8000, 1));

                LibraryIndex index = new LibraryIndex();
                index.Folders.Add(new LibraryFolder { Root = dir, Recursive = true });
                index.Folders.Add(new LibraryFolder { Root = sub, Recursive = true });

                LibraryScanner.Scan(index, null, null);
                Check.Equal(1, index.Tracks.Count, "one record despite overlapping roots");
                Check.Equal(LocalTrackStatus.Ok, index.Tracks[0].Status, "status after first scan");
                Check.Equal(LibraryIndex.NormalizeRoot(sub),
                    LibraryIndex.NormalizeRoot(index.Tracks[0].FolderRoot), "most specific root");

                LibraryScanResult second = LibraryScanner.Scan(index, null, null);
                Check.Equal(1, index.Tracks.Count, "still one record after rescan");
                Check.Equal(0, second.Missing, "no phantom missing");
                Check.Equal(LocalTrackStatus.Ok, index.Tracks[0].Status, "status after rescan");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void MergesDuplicateRecordsForSamePath()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-scan-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "a.wav");
                File.WriteAllBytes(file, ToneWav.CreateSilence(8000, 1));

                LibraryIndex index = new LibraryIndex();
                index.AddFolder(dir, true);
                LocalTrack stale = new LocalTrack();
                stale.TrackId = "stale";
                stale.Path = file;
                stale.FolderRoot = dir;
                stale.Status = LocalTrackStatus.Missing;
                stale.LastSeenAtUtcTicks = 100;
                LocalTrack live = new LocalTrack();
                live.TrackId = "live";
                live.Path = file;
                live.FolderRoot = dir;
                live.Status = LocalTrackStatus.Ok;
                live.LastSeenAtUtcTicks = 200;
                index.Tracks.Add(stale);
                index.Tracks.Add(live);

                LibraryScanResult result = LibraryScanner.Scan(index, null, null);
                Check.Equal(1, index.Tracks.Count, "merged duplicate records");
                Check.Equal("live", index.Tracks[0].TrackId, "kept the live record");
                Check.Equal(0, result.Missing, "no phantom missing");
                Check.Equal(LocalTrackStatus.Ok, index.Tracks[0].Status, "status ok");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }

        [Test]
        public static void FallsBackToFilenameMetadata()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-scan-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "Song Title - Artist Name.wav");
                File.WriteAllBytes(file, ToneWav.CreateSilence(8000, 1));
                LibraryIndex index = new LibraryIndex();
                index.AddFolder(dir, true);
                LibraryScanner.Scan(index, null, null);
                LocalTrack track = index.FindTrack(file);
                Check.True(track != null, "track");
                Check.Equal("Song Title", track.Title, "title fallback");
                Check.Equal("Artist Name", track.Artist, "artist fallback");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }
    }
}
