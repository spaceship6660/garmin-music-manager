using System.Collections.Generic;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Scan;

namespace GarminMusicManager.Tests
{
    public static class ScannerTests
    {
        [Test]
        public static void ScansTracksAndPlaylists()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\A", true, 0);
            Add(fake, "T1", "F1", "Music\\A\\x.mp3", false, 100);
            Add(fake, "T2", "F1", "Music\\A\\y.mp3", false, 200);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("T2", new byte[] { 2 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Music\\A\\x.mp3\r\nMusic\\A\\y.mp3\r\n"));
            GarminPaths paths = GarminDeviceXml.Parse("<Device />");
            ScanReport report = DeviceScanner.Scan(fake, paths);
            Check.Equal(2, report.TrackCount, "tracks");
            Check.Equal(1, report.PlaylistCount, "playlists");
            Check.Equal(2, report.PlaylistEntryCount, "entries");
            Check.Equal(0, report.DanglingEntryCount, "dangling");
            Check.Equal(0, report.OrphanTrackCount, "orphans");
        }

        [Test]
        public static void ResolvesRelativeEntryAgainstPlaylistFolder()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\Sub", true, 0);
            Add(fake, "F2", "F1", "Music\\Sub\\Album", true, 0);
            Add(fake, "T1", "F2", "Music\\Sub\\Album\\song.mp3", false, 100);
            Add(fake, "P1", "F1", "Music\\Sub\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Album\\song.mp3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(report.ReferenceResolutionComplete, "complete");
            Check.Equal(1, report.Playlists[0].Entries.Count, "entries");
            Check.Equal("T1", report.Playlists[0].Entries[0].Track.ObjectId, "resolved to T1");
        }

        [Test]
        public static void UnresolvedEntryMarksReportIncomplete()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "T1", "D", "Music\\x.mp3", false, 100);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("Missing\\song.mp3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(!report.ReferenceResolutionComplete, "incomplete");
            Check.Equal(1, report.UnresolvedReferenceCount, "unresolved");
        }

        [Test]
        public static void ResolvesVolumePrefixedPlaylistLine()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            Add(fake, "F1", "D", "Music\\A", true, 0);
            Add(fake, "T1", "F1", "Music\\A\\x.MP3", false, 100);
            Add(fake, "P1", "D", "Music\\list.m3u8", false, 10);
            fake.AddFile("T1", new byte[] { 1 });
            fake.AddFile("P1", Encoding.UTF8.GetBytes("0:/MUSIC/A/x.MP3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.True(report.ReferenceResolutionComplete, "complete");
            Check.Equal("T1", report.Playlists[0].Entries[0].Track.ObjectId, "resolved");
        }

        [Test]
        public static void UsesOriginalFileNameForExtensionAndPath()
        {
            FakeWpdSession fake = new FakeWpdSession();
            Add(fake, "D", "", "Music", true, 0);
            WpdEntry p = new WpdEntry();
            p.ObjectId = "P1";
            p.ParentId = "D";
            p.Name = "洛天依";
            p.OriginalFileName = "洛天依.m3u8";
            p.Path = "Music\\洛天依.m3u8";
            fake.AddEntry(p);
            fake.AddFile("P1", Encoding.UTF8.GetBytes("0:/MUSIC/x.MP3\r\n"));
            ScanReport report = DeviceScanner.Scan(fake, GarminDeviceXml.Parse("<Device />"));
            Check.Equal(1, report.PlaylistCount, "playlist by original name");
            Check.Equal("洛天依", report.Playlists[0].Name, "display name");
        }

        private static void Add(FakeWpdSession fake, string id, string parentId, string path, bool folder, ulong size)
        {
            WpdEntry e = new WpdEntry();
            e.ObjectId = id;
            e.ParentId = parentId;
            e.Path = path;
            e.IsFolder = folder;
            e.Size = size;
            e.Name = path.Substring(path.LastIndexOf('\\') + 1);
            fake.AddEntry(e);
        }
    }
}
