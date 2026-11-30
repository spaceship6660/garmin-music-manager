using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Wpd;

public static class WriteTestPlaylist
{
    private static readonly string[] Tracks =
    {
        "Music\\飴心甜橙酱\\七万滴雨\\003 七万滴雨与唯一的你(1).mp3",
        "Music\\Wu_alan66886\\那就来点亮夏天\\004 那就来点亮夏天(1).mp3",
        "Music\\QGRay\\实力至上\\005 回忆与旅途 (feat.洛天依)(1).mp3",
        "Music\\LaterDawn\\初心未眠\\006 初心未眠.mp3",
        "Music\\Bo Peep\\暗恋人类日记\\007 暗恋人类日记.mp3",
        "Music\\三省\\毕竟我是一条鱼\\009 毕竟我是一条鱼.mp3"
    };

    public static int Main(string[] args)
    {
        string name = args.Length > 0 ? args[0] : "_gmm_test_tail5.m3u8";
        if (!name.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)) name += ".m3u8";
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

            Dictionary<string, WpdEntry> map = new Dictionary<string, WpdEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (WpdEntry e in session.EnumerateAll())
                if (!map.ContainsKey(e.Path)) map[e.Path] = e;

            List<string> lines = new List<string>();
            foreach (string t in Tracks)
            {
                WpdEntry track;
                if (!map.TryGetValue(t, out track) || track.IsFolder)
                {
                    Console.WriteLine("TRACK_MISSING: " + t);
                    return 6;
                }
                lines.Add("0:/" + track.Path.Replace('\\', '/'));
            }

            WpdEntry folder = null;
            foreach (WpdEntry e in map.Values)
                if (e.IsFolder && string.Equals(DevicePaths.Normalize(e.Path),
                    DevicePaths.Normalize(paths.PlaylistRoot), StringComparison.OrdinalIgnoreCase))
                    folder = e;
            if (folder == null) { Console.WriteLine("PLAYLIST_ROOT_NOT_FOUND: " + paths.PlaylistRoot); return 5; }
            string expectedPath = DevicePaths.Normalize(paths.PlaylistRoot + "\\" + name);
            foreach (WpdEntry e in map.Values)
                if (string.Equals(DevicePaths.Normalize(e.Path), expectedPath, StringComparison.OrdinalIgnoreCase))
                { Console.WriteLine("ALREADY_EXISTS: " + expectedPath); return 7; }
            paths.WriteGuard.ThrowIfNotAllowed(expectedPath);

            StringBuilder sb = new StringBuilder();
            foreach (string line in lines) sb.Append(line).Append("\r\n");
            string text = sb.ToString();
            session.WriteTextFile(folder.ObjectId, name, text);
            WpdEntry created = null;
            foreach (WpdEntry e in session.EnumerateAll())
                if (string.Equals(DevicePaths.Normalize(e.Path), expectedPath, StringComparison.OrdinalIgnoreCase))
                    created = e;
            if (created == null) { Console.WriteLine("CREATED_NOT_FOUND"); return 6; }
            string readBack = session.ReadTextFile(created.ObjectId);
            int found = 0;
            foreach (string line in lines)
                if (readBack.IndexOf(line, StringComparison.OrdinalIgnoreCase) >= 0) found++;
            Console.WriteLine("created=" + expectedPath + " bytes=" + Encoding.UTF8.GetByteCount(readBack)
                + " linesMatched=" + found + "/" + lines.Count);
            if (found != lines.Count) { Console.WriteLine("READBACK_MISMATCH"); return 6; }
            foreach (string line in readBack.Replace("\r", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                Console.WriteLine("  " + line);
        }
        Console.WriteLine("WRITE_TEST_PLAYLIST_OK");
        return 0;
    }

    private static GarminPaths LoadPaths(WpdSession session)
    {
        foreach (WpdEntry e in session.EnumerateAll())
            if (string.Equals(DevicePaths.Normalize(e.Path), "Garmin\\GarminDevice.xml", StringComparison.OrdinalIgnoreCase))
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
