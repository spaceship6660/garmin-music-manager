using System;
using System.IO;
using GarminMusicManager.Core.Library;

namespace GarminMusicManager.Tests
{
    public static class LocalPlaylistImporterTests
    {
        [Test]
        public static void ParsesAbsoluteAndRelativeEntries()
        {
            string dir = Path.Combine(Path.GetTempPath(), "gmm-m3u-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string a = Path.Combine(dir, "a.mp3");
                string b = Path.Combine(dir, "b.mp3");
                File.WriteAllBytes(a, new byte[] { 1 });
                File.WriteAllBytes(b, new byte[] { 2 });
                LibraryIndex index = new LibraryIndex();
                LocalTrack ta = new LocalTrack();
                ta.TrackId = "A";
                ta.Path = a;
                index.Tracks.Add(ta);
                LocalTrack tb = new LocalTrack();
                tb.TrackId = "B";
                tb.Path = b;
                index.Tracks.Add(tb);

                string m3u = Path.Combine(dir, "list.m3u8");
                File.WriteAllText(m3u, "#EXTM3U\r\n" + a + "\r\nb.mp3\r\nmissing.mp3\r\n");
                LocalPlaylistImportResult result = LocalPlaylistImporter.Parse(m3u, index);
                Check.Equal(3, result.Total, "total entries");
                Check.Equal(2, result.Tracks.Count, "resolved");
                Check.Equal(1, result.Missing, "missing");
                Check.Equal("A", result.Tracks[0].TrackId, "first");
            }
            finally
            {
                try { Directory.Delete(dir, true); }
                catch { }
            }
        }
    }
}
