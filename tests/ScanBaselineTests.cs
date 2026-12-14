using System;
using System.IO;
using GarminMusicManager.Core.Scan;

namespace GarminMusicManager.Tests
{
    public static class ScanBaselineTests
    {
        private static string TempFile()
        {
            return Path.Combine(Path.GetTempPath(),
                "gmm-scan-baseline-" + Guid.NewGuid().ToString("N") + ".json");
        }

        [Test]
        public static void RoundTripsObjectCount()
        {
            string path = TempFile();
            try
            {
                ScanBaseline saved = new ScanBaseline();
                saved.PnpId = "PNP-A";
                saved.ObjectCount = 2720;
                saved.TrackCount = 704;
                saved.PlaylistCount = 11;
                ScanBaseline.SaveTo(path, saved);

                ScanBaseline loaded = ScanBaseline.LoadFrom(path, "PNP-A");
                Check.Equal(2720, loaded.ObjectCount, "object count");
                Check.Equal(704, loaded.TrackCount, "track count");
                Check.Equal(11, loaded.PlaylistCount, "playlist count");
                Check.True(loaded.RecordedAt.Length > 0, "timestamp recorded");
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); }
                catch (Exception) { }
            }
        }

        [Test]
        public static void MissingFileReturnsEmptyBaseline()
        {
            ScanBaseline loaded = ScanBaseline.LoadFrom(TempFile(), "PNP-B");
            Check.Equal(0, loaded.ObjectCount, "no baseline");
            Check.Equal("PNP-B", loaded.PnpId, "pnp kept");
        }

        [Test]
        public static void CorruptFileFallsBackToEmptyBaseline()
        {
            string path = TempFile();
            try
            {
                File.WriteAllText(path, "{not json");
                ScanBaseline loaded = ScanBaseline.LoadFrom(path, "PNP-C");
                Check.Equal(0, loaded.ObjectCount, "corrupt file ignored");
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); }
                catch (Exception) { }
            }
        }
    }
}
