using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Library;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Scan;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

// 在真机上复现 UI「同步到手表」的核心路径：
// WPL 歌单 -> 本地库解析 -> 计划 -> 备份 -> 替换同名歌单并写入分片 -> 复扫导出结果。
public static class VerifySync
{
    public static int Main(string[] args)
    {
        string wplPath = args.Length > 0
            ? args[0]
            : Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? "",
                "Music", "Playlists", "洛天依.wpl");
        string outPath = args.Length > 1 ? args[1] : "verify-sync-after.tsv";
        if (!File.Exists(wplPath)) { Console.WriteLine("WPL_NOT_FOUND: " + wplPath); return 5; }
        WplPlaylist playlist = WplCodec.Read(wplPath);
        Console.WriteLine("local playlist entries=" + playlist.Entries.Count);

        LibraryIndex index = new LibraryStore().Load();
        Dictionary<string, LocalTrack> byPath =
            new Dictionary<string, LocalTrack>(StringComparer.OrdinalIgnoreCase);
        foreach (LocalTrack track in index.Tracks)
            byPath[LibraryIndex.NormalizePath(track.Path)] = track;
        List<LocalTrack> tracks = new List<LocalTrack>();
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int missing = 0, unindexed = 0;
        foreach (WplEntry entry in playlist.Entries)
        {
            LocalTrack track;
            byPath.TryGetValue(LibraryIndex.NormalizePath(entry.Path), out track);
            if (track == null)
            {
                bool exists = false;
                try { exists = !string.IsNullOrEmpty(entry.Path) && File.Exists(entry.Path); }
                catch { }
                if (exists) unindexed++; else missing++;
                continue;
            }
            if (seen.Add(track.TrackId)) tracks.Add(track);
        }
        Console.WriteLine("resolved=" + tracks.Count + " missing=" + missing + " unindexed=" + unindexed);
        if (tracks.Count == 0) { Console.WriteLine("NOTHING_TO_SYNC"); return 6; }

        Preflight.AcquireSingleInstance();
        int exit = 0;
        try
        {
            Preflight.RefuseIfExpressRunning();
            WpdDeviceInfo target = FindForerunner();
            if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
            using (WpdSession session = new WpdSession())
            {
                session.Open(target.PnpId);
                GarminPaths paths = GarminDeviceXml.Parse(session.ReadDeviceXml());
                if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
                ulong capacity, free;
                session.GetStorageSpace(out capacity, out free);
                ScanReport report = DeviceScanner.Scan(session, paths);
                DeviceLedger ledger = DeviceLedger.Load(target.PnpId);
                ledger.StorageObjectId = session.StorageObjectId;

                PlaylistInfo existing = null;
                foreach (PlaylistInfo candidate in report.Playlists)
                    if (string.Equals(candidate.Name, playlist.Name,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        existing = candidate;
                        break;
                    }
                Console.WriteLine("existing=" + (existing == null ? "none"
                    : existing.File.ObjectId + " entries=" + existing.Entries.Count));
                if (existing != null)
                {
                    WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
                    string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    string backupRoot = Path.Combine(Directory.GetCurrentDirectory(),
                        "backups", stamp + "-verify");
                    new BackupService(backupRoot).BackupPlaylists(session, report.Playlists);
                    Console.WriteLine("backup=" + backupRoot);
                }

                ImportOptions options = new ImportOptions();
                options.CreatePlaylist = true;
                options.PlaylistName = playlist.Name;
                options.ConflictPolicy = "skip";
                ImportPlan plan = ImportPlanner.Build(tracks,
                    DeviceIndex.FromReport(report, target.PnpId, session.StorageObjectId, free),
                    ledger, paths, options);
                ImportPlaylistPlan list = new ImportPlaylistPlan();
                list.Name = playlist.Name;
                list.Items.AddRange(plan.Items);
                if (existing != null) list.ReplaceObjectIds.Add(existing.File.ObjectId);
                plan.Playlists.Add(list);
                Console.WriteLine("plan new=" + plan.Count(ImportItemStatus.New)
                    + " onDevice=" + plan.Count(ImportItemStatus.AlreadyOnDevice)
                    + " suspected=" + plan.Count(ImportItemStatus.SuspectedAlready)
                    + " conflict=" + plan.Count(ImportItemStatus.Conflict)
                    + " unsupported=" + plan.Count(ImportItemStatus.Unsupported)
                    + " duplicate=" + plan.Count(ImportItemStatus.Duplicate));

                WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
                ImportResult result = ImportService.Execute(plan, session, paths, ledger,
                    null, null);
                Console.WriteLine("import ok=" + result.Succeeded + " failed=" + result.Failed
                    + " skipped=" + result.Skipped
                    + " playlistError=" + (result.PlaylistError ?? ""));
                foreach (ImportPlaylistOutcome outcome in result.Playlists)
                    Console.WriteLine("  chunk=" + outcome.Name + " entries=" + outcome.Entries
                        + (string.IsNullOrEmpty(outcome.Error) ? "" : " error=" + outcome.Error));

                ScanReport after = DeviceScanner.Scan(session, paths);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("ObjectId\tName\tOriginalFileName\tEntries");
                foreach (PlaylistInfo p in after.Playlists)
                    sb.Append(p.File.ObjectId).Append('\t')
                      .Append(p.File.Name).Append('\t')
                      .Append(p.File.OriginalFileName).Append('\t')
                      .Append(p.Entries.Count).AppendLine();
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
                Console.WriteLine("after playlists=" + after.Playlists.Count
                    + " out=" + Path.GetFullPath(outPath));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex.Message);
            exit = 1;
        }
        finally { Preflight.ReleaseSingleInstance(); }
        return exit;
    }

    private static WpdDeviceInfo FindForerunner()
    {
        foreach (WpdDeviceInfo d in WpdSessionFactory.FindDevices())
            if ((d.FriendlyName ?? "").IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0)
                return d;
        return null;
    }
}
