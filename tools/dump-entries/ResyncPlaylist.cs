using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

public static class ResyncPlaylist
{
    public static int Main(string[] args)
    {
        string name = args.Length > 0 ? args[0] : "洛天依";
        WpdDeviceInfo target = FindForerunner();
        if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
        Preflight.AcquireSingleInstance();
        Preflight.RefuseIfExpressRunning();
        using (WpdSession session = new WpdSession())
        {
            session.Open(target.PnpId);
            GarminPaths paths = LoadPaths(session);
            if (!paths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
            WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);

            Dictionary<string, WpdEntry> tracks = new Dictionary<string, WpdEntry>(StringComparer.OrdinalIgnoreCase);
            List<WpdEntry> playlists = new List<WpdEntry>();
            string playlistRoot = DevicePaths.Normalize(paths.PlaylistRoot);
            foreach (WpdEntry e in session.EnumerateAll())
            {
                if (e.IsFolder) continue;
                string ext = Path.GetExtension(e.Path ?? e.Name ?? "").ToLowerInvariant();
                if (ext != ".m3u8" && ext != ".m3u") continue;
                string parent = DevicePaths.Normalize(Path.GetDirectoryName(e.Path ?? "") ?? "");
                if (!string.Equals(parent, playlistRoot, StringComparison.OrdinalIgnoreCase)) continue;
                playlists.Add(e);
            }
            foreach (WpdEntry e in session.EnumerateAll())
            {
                if (e.IsFolder) continue;
                if (!DevicePaths.IsUnder(e.Path, paths.TrackRoot)) continue;
                string key = DevicePaths.Normalize(e.Path);
                if (!tracks.ContainsKey(key)) tracks[key] = e;
            }

            WpdEntry current = null;
            foreach (WpdEntry e in playlists)
            {
                string playlistName = Path.GetFileNameWithoutExtension(e.Path ?? e.Name ?? "");
                if (string.Equals(playlistName, name, StringComparison.OrdinalIgnoreCase))
                    current = e;
            }
            if (current == null) { Console.WriteLine("PLAYLIST_NOT_FOUND: " + name); return 8; }
            Console.WriteLine("current=" + current.Path
                + " bytes=" + session.ReadFile(current.ObjectId).Length);

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string backupRoot = Path.Combine(Directory.GetCurrentDirectory(), "backups", stamp + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            BackupService backup = new BackupService(backupRoot);
            List<PlaylistInfo> infos = new List<PlaylistInfo>();
            foreach (WpdEntry e in playlists)
            {
                PlaylistInfo info = new PlaylistInfo();
                info.File = e;
                info.Name = Path.GetFileNameWithoutExtension(e.Name);
                infos.Add(info);
            }
            backup.BackupPlaylists(session, infos);
            Console.WriteLine("backup=" + backupRoot + " playlists=" + infos.Count);

            string oldText = session.ReadTextFile(current.ObjectId);
            List<string> resolved = new List<string>();
            List<string> missing = new List<string>();
            foreach (PlaylistEntry entry in M3uCodec.Parse(oldText, ""))
            {
                WpdEntry track;
                if (tracks.TryGetValue(DevicePaths.Normalize(entry.Path), out track))
                    resolved.Add(track.Path);
                else missing.Add(entry.Path);
            }
            Console.WriteLine("resolved=" + resolved.Count + " missing=" + missing.Count);
            if (missing.Count > 0)
            {
                foreach (string m in missing) Console.WriteLine("  MISSING: " + m);
                return 6;
            }

            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = name;
            ImportPlaylistPlan list = new ImportPlaylistPlan();
            list.Name = name;
            list.ReplaceObjectIds.Add(current.ObjectId);
            foreach (string path in resolved)
            {
                ImportItem item = new ImportItem();
                item.Local = new GarminMusicManager.Core.Library.LocalTrack();
                item.Status = ImportItemStatus.AlreadyOnDevice;
                item.ExistingPath = path;
                plan.Items.Add(item);
                list.Items.Add(item);
            }
            plan.Playlists.Add(list);

            ImportResult result = ImportService.Execute(plan, session, paths, null, null, null);
            Console.WriteLine("failed=" + result.Failed + " playlists=" + result.Playlists.Count
                + (string.IsNullOrEmpty(result.Error) ? "" : " error=" + result.Error));
            foreach (ImportPlaylistOutcome outcome in result.Playlists)
                Console.WriteLine("  chunk=" + outcome.Name + " entries=" + outcome.Entries
                    + (string.IsNullOrEmpty(outcome.Error) ? "" : " error=" + outcome.Error));
            foreach (string chunkName in new string[] { name + ".m3u8", name + " (2).m3u8", name + " (3).m3u8" })
            {
                WpdEntry chunk = WpdLookup.Find(session, DevicePaths.Normalize(paths.PlaylistRoot + "\\" + chunkName));
                if (chunk == null) { Console.WriteLine("chunk " + chunkName + " absent"); continue; }
                int lines = 0;
                foreach (PlaylistEntry entry in M3uCodec.Parse(session.ReadTextFile(chunk.ObjectId), ""))
                    if (!string.IsNullOrEmpty(entry.Path)) lines++;
                Console.WriteLine("chunk " + chunkName + " lines=" + lines);
            }
        }
        Console.WriteLine("RESYNC_DONE");
        return 0;
    }

    private static GarminPaths LoadPaths(WpdSession session)
    {
        foreach (WpdEntry e in session.EnumerateAll())
            if (string.Equals(DevicePaths.Normalize(e.Path), "Garmin\\GarminDevice.xml",
                StringComparison.OrdinalIgnoreCase))
                return GarminDeviceXml.Parse(session.ReadTextFile(e.ObjectId));
        return GarminDeviceXml.Parse("");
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
}
