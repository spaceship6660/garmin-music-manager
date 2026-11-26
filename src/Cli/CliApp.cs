using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Scan;
using GarminMusicManager.Core.Wpd;

namespace GarminMusicManager.Cli
{
    public static class CliApp
    {
        public static int Run(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 2;
            }
            if (args[0] == "devices") return Devices();
            if (args[0] == "report") return Report(args);
            if (args[0] == "test-write") return TestWrite(args);
            if (args[0] == "create-test-playlist") return CreateTestPlaylist(args);
            PrintUsage();
            return 2;
        }

        private static int Devices()
        {
            IList<WpdDeviceInfo> devices = WpdSessionFactory.FindDevices();
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (devices.Count == 0 && DateTime.UtcNow < deadline)
            {
                System.Threading.Thread.Sleep(500);
                devices = WpdSessionFactory.FindDevices();
            }
            if (devices.Count == 0)
            {
                Console.WriteLine("WATCH_NOT_READY: no WPD devices. Unlock the watch, reconnect USB, confirm MTP, close Express/Explorer.");
                return 3;
            }
            foreach (WpdDeviceInfo d in devices)
                Console.WriteLine(string.Format("{0} | {1} | {2}", d.FriendlyName, d.Manufacturer, d.PnpId));
            return 0;
        }

        private static int Report(string[] args)
        {
            string outPath = "reports\\scan.json";
            for (int i = 1; i < args.Length - 1; i++)
                if (args[i] == "--out") outPath = args[i + 1];

            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY: no Forerunner WPD device. Unlock the watch, reconnect USB, confirm MTP.");
                return 3;
            }
            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                ScanReport report = DeviceScanner.Scan(session, paths);
                Console.WriteLine("tracks=" + report.TrackCount
                    + " playlists=" + report.PlaylistCount
                    + " entries=" + report.PlaylistEntryCount
                    + " dangling=" + report.DanglingEntryCount
                    + " ambiguous=" + report.AmbiguousReferenceCount
                    + " unresolved=" + report.UnresolvedReferenceCount
                    + " orphans=" + report.OrphanTrackCount
                    + " suspectedDup=" + report.SuspectedDuplicateGroupCount
                    + " verifiedDup=" + report.VerifiedDuplicateGroupCount
                    + " dupExtras=" + report.DuplicateExtraCount);
                string dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                File.WriteAllText(outPath, serializer.Serialize(report), new UTF8Encoding(false));
                Console.WriteLine("report=" + Path.GetFullPath(outPath));
            }
            return 0;
        }

        private static int TestWrite(string[] args)
        {
            if (Array.IndexOf(args, "--confirm") < 0)
            {
                Console.WriteLine("Refusing to write without --confirm");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                return 3;
            }

            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                if (!paths.RootTrusted)
                {
                    Console.WriteLine("ROOT_UNTRUSTED");
                    return 9;
                }
                WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
                if (folder == null)
                {
                    Console.WriteLine("Playlist root not found: " + paths.PlaylistRoot);
                    return 5;
                }
                if (session.GetFreeSpace() < 1024UL * 1024UL)
                {
                    Console.WriteLine("NOT_ENOUGH_SPACE");
                    return 10;
                }

                string name = "_gmm_write_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
                string text = "Music\\_gmm_test.mp3\r\n";
                string expectedPath = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
                paths.WriteGuard.ThrowIfNotAllowed(expectedPath);

                WpdEntry created = null;
                bool deletionConfirmed = false;
                try
                {
                    session.WriteTextFile(folder.ObjectId, name, text);
                    created = FindEntryByPath(session, expectedPath);
                    if (created == null || created.ParentId != folder.ObjectId)
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: created object not found in expected parent");
                        return 6;
                    }
                    string readBack = session.ReadTextFile(created.ObjectId);
                    if (readBack != text)
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: read-back mismatch");
                        return 6;
                    }

                    // The WPD delete result collection is unreliable; verify by re-enumeration.
                    try { session.DeleteObject(created.ObjectId); }
                    catch (Exception) { }
                    if (FindEntryByPath(session, expectedPath) != null)
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: delete did not take effect");
                        return 11;
                    }
                    deletionConfirmed = true;
                    WriteApprovalStore.Issue(target.PnpId, session.StorageObjectId);
                    Console.WriteLine("WRITE_TEST_OK");
                    return 0;
                }
                finally
                {
                    if (!deletionConfirmed) CleanupProbe(session, expectedPath);
                }
            }
        }

        private static void CleanupProbe(IWpdSession session, string expectedPath)
        {
            try
            {
                WpdEntry remaining = FindEntryByPath(session, expectedPath);
                if (remaining == null) return;
                try { session.DeleteObject(remaining.ObjectId); }
                catch (Exception) { }
                if (FindEntryByPath(session, expectedPath) != null)
                    Console.WriteLine("PROBE_CLEANUP_FAILED: " + expectedPath);
            }
            catch (Exception ex)
            {
                Console.WriteLine("PROBE_CLEANUP_FAILED: " + expectedPath + " (" + ex.Message + ")");
            }
        }

        private static int CreateTestPlaylist(string[] args)
        {
            if (Array.IndexOf(args, "--confirm") < 0)
            {
                Console.WriteLine("Refusing to write without --confirm");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                return 3;
            }

            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                if (!paths.RootTrusted)
                {
                    Console.WriteLine("ROOT_UNTRUSTED");
                    return 9;
                }
                WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
                WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
                if (folder == null)
                {
                    Console.WriteLine("Playlist root not found: " + paths.PlaylistRoot);
                    return 5;
                }
                if (session.GetFreeSpace() < 1024UL * 1024UL)
                {
                    Console.WriteLine("NOT_ENOUGH_SPACE");
                    return 10;
                }

                string name = "_gmm_delete_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
                string expectedPath = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
                paths.WriteGuard.ThrowIfNotAllowed(expectedPath);
                session.WriteTextFile(folder.ObjectId, name, "Music\\_gmm_test.mp3\r\n");
                WpdEntry created = FindEntryByPath(session, expectedPath);
                if (created == null || created.ParentId != folder.ObjectId)
                {
                    Console.WriteLine("CREATE_TEST_PLAYLIST_FAILED: created object not found in expected parent");
                    return 6;
                }
                Console.WriteLine("CREATE_TEST_PLAYLIST_OK name="
                    + Path.GetFileNameWithoutExtension(name) + " path=" + expectedPath);
            }
            return 0;
        }

        private static GarminPaths LoadPaths(IWpdSession session)
        {
            WpdEntry xmlEntry = FindEntryByPath(session, "Garmin\\GarminDevice.xml");
            return GarminDeviceXml.Parse(xmlEntry == null ? "" : session.ReadTextFile(xmlEntry.ObjectId));
        }

        private static WpdEntry FindEntryByPath(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry e in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(e.Path), key, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        private static WpdEntry FindFolderByPath(IWpdSession session, string path)
        {
            WpdEntry entry = FindEntryByPath(session, path);
            return entry != null && entry.IsFolder ? entry : null;
        }

        private static WpdDeviceInfo FindForerunner()
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                foreach (WpdDeviceInfo d in WpdSessionFactory.FindDevices())
                    if (d.FriendlyName.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0) return d;
                System.Threading.Thread.Sleep(500);
            }
            return null;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("GarminMusicManager devices");
            Console.WriteLine("GarminMusicManager report --out reports\\scan.json");
            Console.WriteLine("GarminMusicManager test-write --confirm");
            Console.WriteLine("GarminMusicManager create-test-playlist --confirm");
        }
    }
}
