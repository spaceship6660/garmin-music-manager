using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

public static class HashDeviceFiles
{
    public static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        string[] want =
        {
            "003 七万滴雨与唯一的你(1).mp3",
            "004 那就来点亮夏天(1).mp3",
            "005 回忆与旅途 (feat.洛天依)(1).mp3",
            "006 初心未眠.mp3",
            "007 暗恋人类日记.mp3",
            "009 毕竟我是一条鱼.mp3"
        };
        IList<WpdDeviceInfo> devices = WpdSessionFactory.FindDevices();
        WpdDeviceInfo target = null;
        foreach (WpdDeviceInfo d in devices)
            if ((d.FriendlyName ?? "").IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0)
                target = d;
        if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
        Directory.CreateDirectory(outDir);
        using (WpdSession session = new WpdSession())
        {
            session.Open(target.PnpId);
            IList<WpdEntry> all = session.EnumerateAll();
            foreach (WpdEntry e in all)
            {
                bool hit = false;
                foreach (string w in want)
                    if (string.Equals(e.OriginalFileName, w, StringComparison.OrdinalIgnoreCase)) hit = true;
                if (!hit) continue;
                byte[] data = session.ReadFile(e.ObjectId);
                string sha;
                using (SHA256 sha256 = SHA256.Create())
                    sha = BitConverter.ToString(sha256.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
                string safe = e.OriginalFileName.Replace(" ", "_").Replace("(", "_").Replace(")", "_");
                File.WriteAllBytes(Path.Combine(outDir, safe), data);
                Console.WriteLine(sha + "\t" + data.Length + "\t" + e.OriginalFileName + "\t" + e.Path);
            }
        }
        return 0;
    }
}
