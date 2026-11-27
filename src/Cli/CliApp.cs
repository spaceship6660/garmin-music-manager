using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Diagnostics;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Scan;
using GarminMusicManager.Core.Services;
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
            if (args[0] == "delete-playlist") return DeletePlaylist(args);
            if (args[0] == "clean") return Clean(args);
            if (args[0] == "spike-write") return SpikeCommands.Write(args);
            if (args[0] == "spike-cleanup") return SpikeCommands.Cleanup(args);
            if (args[0] == "diagnose") return Diagnose();
            if (args[0] == "library-add") return LibraryCommands.AddFolder(args);
            if (args[0] == "library-remove") return LibraryCommands.RemoveFolder(args);
            if (args[0] == "library-scan") return LibraryCommands.Scan(args);
            if (args[0] == "library-list") return LibraryCommands.List(args);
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
                OperationLog.Write("test-write", "-", "-", "REFUSED");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                OperationLog.Write("test-write", "-", "-", "WATCH_NOT_READY");
                return 3;
            }

            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                if (!paths.RootTrusted)
                {
                    Console.WriteLine("ROOT_UNTRUSTED");
                    OperationLog.Write("test-write", target.FriendlyName, "-", "ROOT_UNTRUSTED");
                    return 9;
                }
                WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
                if (folder == null)
                {
                    Console.WriteLine("Playlist root not found: " + paths.PlaylistRoot);
                    OperationLog.Write("test-write", target.FriendlyName, "-", "PLAYLIST_ROOT_NOT_FOUND");
                    return 5;
                }
                if (session.GetFreeSpace() < 1024UL * 1024UL)
                {
                    Console.WriteLine("NOT_ENOUGH_SPACE");
                    OperationLog.Write("test-write", target.FriendlyName, "-", "NOT_ENOUGH_SPACE");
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
                    try { session.WriteTextFile(folder.ObjectId, name, text); }
                    catch (Exception ex)
                    {
                        Console.WriteLine("OUTCOME_UNKNOWN: probe write failed: " + ex.Message);
                        OperationLog.Write("test-write", target.FriendlyName,
                            "probe=" + name, "OUTCOME_UNKNOWN");
                        return 15;
                    }
                    created = FindEntryByPath(session, expectedPath);
                    if (created == null || created.ParentId != folder.ObjectId)
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: created object not found in expected parent");
                        OperationLog.Write("test-write", target.FriendlyName,
                            "probe=" + name, "WRITE_TEST_FAILED");
                        return 6;
                    }
                    string readBack = session.ReadTextFile(created.ObjectId);
                    if (readBack != text)
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: read-back mismatch");
                        OperationLog.Write("test-write", target.FriendlyName,
                            "probe=" + name, "WRITE_TEST_FAILED");
                        return 6;
                    }

                    // The WPD delete result collection is unreliable; verify by re-enumeration.
                    if (!WpdRetry.DeleteWithReconcile(session, created.ObjectId, expectedPath))
                    {
                        Console.WriteLine("WRITE_TEST_FAILED: delete did not take effect");
                        OperationLog.Write("test-write", target.FriendlyName,
                            "probe=" + name, "WRITE_TEST_FAILED");
                        return 11;
                    }
                    deletionConfirmed = true;
                    WriteApprovalStore.Issue(target.PnpId, session.StorageObjectId);
                    Console.WriteLine("WRITE_TEST_OK");
                    OperationLog.Write("test-write", target.FriendlyName, "probe=" + name, "WRITE_TEST_OK");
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
                if (!WpdRetry.DeleteWithReconcile(session, remaining.ObjectId, expectedPath))
                {
                    Console.WriteLine("PROBE_CLEANUP_FAILED: " + expectedPath);
                    OperationLog.Write("probe-cleanup", "-", "probe=" + expectedPath,
                        "PROBE_CLEANUP_FAILED");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("PROBE_CLEANUP_FAILED: " + expectedPath + " (" + ex.Message + ")");
                OperationLog.Write("probe-cleanup", "-", "probe=" + expectedPath,
                    "PROBE_CLEANUP_FAILED: " + ex.Message);
            }
        }

        private static int CreateTestPlaylist(string[] args)
        {
            if (Array.IndexOf(args, "--confirm") < 0)
            {
                Console.WriteLine("Refusing to write without --confirm");
                OperationLog.Write("create-test-playlist", "-", "-", "REFUSED");
                return 4;
            }
            Preflight.AcquireSingleInstance();
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                OperationLog.Write("create-test-playlist", "-", "-", "WATCH_NOT_READY");
                return 3;
            }

            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                if (!paths.RootTrusted)
                {
                    Console.WriteLine("ROOT_UNTRUSTED");
                    OperationLog.Write("create-test-playlist", target.FriendlyName, "-", "ROOT_UNTRUSTED");
                    return 9;
                }
                try { WriteApprovalStore.Require(target.PnpId, session.StorageObjectId); }
                catch (Exception ex)
                {
                    Console.WriteLine("WRITE_NOT_APPROVED: " + ex.Message);
                    OperationLog.Write("create-test-playlist", target.FriendlyName, "-", "WRITE_NOT_APPROVED");
                    return 16;
                }
                WpdEntry folder = FindFolderByPath(session, paths.PlaylistRoot);
                if (folder == null)
                {
                    Console.WriteLine("Playlist root not found: " + paths.PlaylistRoot);
                    OperationLog.Write("create-test-playlist", target.FriendlyName, "-", "PLAYLIST_ROOT_NOT_FOUND");
                    return 5;
                }
                if (session.GetFreeSpace() < 1024UL * 1024UL)
                {
                    Console.WriteLine("NOT_ENOUGH_SPACE");
                    OperationLog.Write("create-test-playlist", target.FriendlyName, "-", "NOT_ENOUGH_SPACE");
                    return 10;
                }

                string name = "_gmm_delete_test_" + Guid.NewGuid().ToString("N") + ".m3u8";
                string text = "Music\\_gmm_test.mp3\r\n";
                string expectedPath = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
                paths.WriteGuard.ThrowIfNotAllowed(expectedPath);
                try { session.WriteTextFile(folder.ObjectId, name, text); }
                catch (Exception ex)
                {
                    try { CleanupProbe(session, expectedPath); }
                    catch { }
                    Console.WriteLine("OUTCOME_UNKNOWN: test playlist write failed: " + ex.Message);
                    OperationLog.Write("create-test-playlist", target.FriendlyName,
                        "playlist=" + name, "OUTCOME_UNKNOWN");
                    return 15;
                }
                WpdEntry created = FindEntryByPath(session, expectedPath);
                if (created == null || created.ParentId != folder.ObjectId)
                {
                    CleanupProbe(session, expectedPath);
                    Console.WriteLine("CREATE_TEST_PLAYLIST_FAILED: created object not found in expected parent");
                    OperationLog.Write("create-test-playlist", target.FriendlyName,
                        "playlist=" + name, "CREATE_TEST_PLAYLIST_FAILED");
                    return 6;
                }
                string readBack = session.ReadTextFile(created.ObjectId);
                if (readBack != text)
                {
                    WpdRetry.DeleteWithReconcile(session, created.ObjectId, expectedPath);
                    Console.WriteLine("CREATE_TEST_PLAYLIST_FAILED: read-back mismatch");
                    OperationLog.Write("create-test-playlist", target.FriendlyName,
                        "playlist=" + name, "CREATE_TEST_PLAYLIST_FAILED");
                    return 6;
                }
                Console.WriteLine("CREATE_TEST_PLAYLIST_OK name="
                    + Path.GetFileNameWithoutExtension(name) + " path=" + expectedPath);
                OperationLog.Write("create-test-playlist", target.FriendlyName,
                    "playlist=" + expectedPath, "CREATE_TEST_PLAYLIST_OK");
            }
            return 0;
        }

        private static int DeletePlaylist(string[] args)
        {
            string name = GetArg(args, "--name");
            string modeText = GetArg(args, "--mode");
            bool confirm = Array.IndexOf(args, "--confirm") >= 0;
            if (name == null || modeText == null)
            {
                Console.WriteLine("usage: delete-playlist --name <name> --mode playlist|exclusive|all [--confirm]");
                return 2;
            }
            DeleteMode mode;
            if (!PlaylistDeleteService.TryParseMode(modeText, out mode))
            {
                Console.WriteLine("Invalid --mode: " + modeText);
                return 2;
            }
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                return 3;
            }
            if (confirm)
            {
                Preflight.AcquireSingleInstance();
                Preflight.RefuseIfExpressRunning();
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
                ScanReport report = DeviceScanner.Scan(session, paths);
                PlaylistInfo found = null;
                foreach (PlaylistInfo playlist in report.Playlists)
                {
                    if (!string.Equals(playlist.Name, name, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (found != null)
                    {
                        Console.WriteLine("Ambiguous playlist name: " + name);
                        return 7;
                    }
                    found = playlist;
                }
                if (found == null)
                {
                    Console.WriteLine("Playlist not found: " + name);
                    return 8;
                }
                if (mode != DeleteMode.PlaylistOnly && !report.ReferenceResolutionComplete)
                {
                    Console.WriteLine("REFERENCE_RESOLUTION_INCOMPLETE: refusing refcount-based deletion");
                    return 12;
                }
                PlaylistIndex index = PlaylistIndex.Build(report.Playlists);
                DeletePlan plan = PlaylistDeleteService.BuildPlan(report, index, paths,
                    found.File.Path, mode);
                string summary = "playlist=" + plan.PlaylistPath + " mode=" + modeText
                    + " tracks=" + plan.TrackPaths.Count
                    + " shared=" + plan.SharedTrackPaths.Count
                    + " rewrites=" + plan.Rewrites.Count;
                Console.WriteLine(summary);
                foreach (string track in plan.TrackPaths) Console.WriteLine("  delete " + track);
                foreach (PlaylistRewrite rewrite in plan.Rewrites)
                    Console.WriteLine("  rewrite " + rewrite.PlaylistPath);
                if (!confirm)
                {
                    Console.WriteLine("DRY_RUN");
                    OperationLog.Write("delete-playlist", target.FriendlyName, summary, "DRY_RUN");
                    return 0;
                }

                try { WriteApprovalStore.Require(target.PnpId, session.StorageObjectId); }
                catch (Exception ex)
                {
                    Console.WriteLine("WRITE_NOT_APPROVED: " + ex.Message);
                    OperationLog.Write("delete-playlist", target.FriendlyName, summary, "WRITE_NOT_APPROVED");
                    return 16;
                }
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-"
                    + Guid.NewGuid().ToString("N").Substring(0, 6);
                BackupService backup;
                try
                {
                    backup = new BackupService(Path.Combine("backups", stamp));
                    backup.BackupPlaylists(session, report.Playlists);
                    backup.WritePlan(plan);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("BACKUP_FAILED: " + ex.Message);
                    OperationLog.Write("delete-playlist", target.FriendlyName, summary, "BACKUP_FAILED");
                    return 17;
                }
                DeleteResult result;
                try
                {
                    result = PlaylistDeleteService.Execute(plan, report, session, paths);
                }
                catch (Exception ex)
                {
                    backup.WriteResult("DELETE_FAILED: " + ex.Message);
                    Console.WriteLine("DELETE_FAILED: " + ex.Message
                        + " backup=" + Path.GetFullPath(backup.Root));
                    OperationLog.Write("delete-playlist", target.FriendlyName, summary,
                        "DELETE_FAILED: " + ex.Message);
                    return 14;
                }
                backup.WriteResult(result);
                string outcome = "DELETED playlist=" + result.DeletedPlaylist
                    + " tracks=" + result.DeletedTracks
                    + " failedTracks=" + result.FailedTracks.Count
                    + " backup=" + Path.GetFullPath(backup.Root);
                Console.WriteLine(outcome);
                OperationLog.Write("delete-playlist", target.FriendlyName, summary, outcome);
                if (result.FailedTracks.Count > 0) return 13;
            }
            return 0;
        }

        private static int Clean(string[] args)
        {
            bool dryRun = Array.IndexOf(args, "--dry-run") >= 0;
            bool confirm = Array.IndexOf(args, "--confirm") >= 0 && !dryRun;
            bool includeOrphans = Array.IndexOf(args, "--orphans") >= 0;
            WpdDeviceInfo target = FindForerunner();
            if (target == null)
            {
                Console.WriteLine("WATCH_NOT_READY");
                OperationLog.Write("clean", "-", "-", "WATCH_NOT_READY");
                return 3;
            }
            if (confirm)
            {
                Preflight.AcquireSingleInstance();
                Preflight.RefuseIfExpressRunning();
            }

            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = LoadPaths(session);
                if (!paths.RootTrusted)
                {
                    Console.WriteLine("ROOT_UNTRUSTED");
                    OperationLog.Write("clean", target.FriendlyName, "-", "ROOT_UNTRUSTED");
                    return 9;
                }
                ScanReport report = DeviceScanner.Scan(session, paths);
                CleanupPlan plan = CleanupService.BuildPlan(report, session, includeOrphans);
                string summary = "verifiedDupGroups=" + report.VerifiedDuplicateGroupCount
                    + " suspectedDupGroups=" + report.SuspectedDuplicateGroupCount
                    + " dupCandidates=" + plan.DuplicateTracks.Count
                    + " orphans=" + plan.Orphans.Count;
                Console.WriteLine(summary);
                Console.WriteLine("WARNING: cleanup deletes audio; backups contain plans only, not audio.");
                if (!confirm)
                {
                    Console.WriteLine("DRY_RUN");
                    OperationLog.Write("clean", target.FriendlyName, summary, "DRY_RUN");
                    return 0;
                }

                try { WriteApprovalStore.Require(target.PnpId, session.StorageObjectId); }
                catch (Exception ex)
                {
                    Console.WriteLine("WRITE_NOT_APPROVED: " + ex.Message);
                    OperationLog.Write("clean", target.FriendlyName, summary, "WRITE_NOT_APPROVED");
                    return 16;
                }
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-"
                    + Guid.NewGuid().ToString("N").Substring(0, 6);
                BackupService backup;
                try
                {
                    backup = new BackupService(Path.Combine("backups", stamp));
                    backup.BackupPlaylists(session, report.Playlists);
                    backup.WritePlan(plan);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("BACKUP_FAILED: " + ex.Message);
                    OperationLog.Write("clean", target.FriendlyName, summary, "BACKUP_FAILED");
                    return 17;
                }
                try
                {
                    CleanupService.Execute(plan, paths, session);
                }
                catch (Exception ex)
                {
                    backup.WriteResult("CLEAN_FAILED: " + ex.Message);
                    Console.WriteLine("CLEAN_FAILED: " + ex.Message
                        + " backup=" + Path.GetFullPath(backup.Root));
                    OperationLog.Write("clean", target.FriendlyName, summary,
                        "CLEAN_FAILED: " + ex.Message);
                    return 14;
                }
                backup.WriteResult("CLEANED");
                string outcome = "CLEANED dupTracks=" + plan.DuplicateTracks.Count
                    + " orphans=" + plan.Orphans.Count
                    + " backup=" + Path.GetFullPath(backup.Root);
                Console.WriteLine(outcome);
                OperationLog.Write("clean", target.FriendlyName, summary, outcome);
            }
            return 0;
        }

        private static int Diagnose()
        {
            DiagnosticReport report = DiagnosticsService.Run(new DefaultDiagnosticProbe());
            foreach (DiagnosticCheck check in report.Checks)
            {
                string tag = check.Status == DiagnosticStatus.Pass ? "PASS"
                    : check.Status == DiagnosticStatus.Warn ? "WARN" : "FAIL";
                Console.WriteLine("[" + tag + "] " + check.Name + ": " + check.Message);
                if (!string.IsNullOrEmpty(check.Fix))
                    Console.WriteLine("       -> " + check.Fix);
            }
            Console.WriteLine("CONCLUSION: " + report.Conclusion);
            return report.HasFailure ? 18 : 0;
        }

        private static string GetArg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        internal static GarminPaths LoadPaths(IWpdSession session)
        {
            WpdEntry xmlEntry = FindEntryByPath(session, "Garmin\\GarminDevice.xml");
            return GarminDeviceXml.Parse(xmlEntry == null ? "" : session.ReadTextFile(xmlEntry.ObjectId));
        }

        internal static WpdEntry FindEntryByPath(IWpdSession session, string path)
        {
            string key = DevicePaths.Normalize(path);
            foreach (WpdEntry e in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(e.Path), key, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        internal static WpdEntry FindFolderByPath(IWpdSession session, string path)
        {
            WpdEntry entry = FindEntryByPath(session, path);
            return entry != null && entry.IsFolder ? entry : null;
        }

        internal static WpdDeviceInfo FindForerunner()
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
            Console.WriteLine("GarminMusicManager delete-playlist --name <name> --mode playlist|exclusive|all [--confirm]");
            Console.WriteLine("GarminMusicManager clean [--orphans] [--confirm]");
            Console.WriteLine("GarminMusicManager spike-write --confirm");
            Console.WriteLine("GarminMusicManager spike-cleanup --confirm");
            Console.WriteLine("GarminMusicManager diagnose");
            Console.WriteLine("GarminMusicManager library-add --path <folder> [--flat]");
            Console.WriteLine("GarminMusicManager library-remove --path <folder>");
            Console.WriteLine("GarminMusicManager library-scan");
            Console.WriteLine("GarminMusicManager library-list [--status <status>] [--limit <n>]");
        }
    }
}
