using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

public static class DumpPlaylists
{
    public static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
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
                if (e.IsFolder) continue;
                string ext = Path.GetExtension(e.OriginalFileName ?? "");
                if (!string.Equals(ext, ".m3u8", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ext, ".m3u", StringComparison.OrdinalIgnoreCase)) continue;
                byte[] data = session.ReadFile(e.ObjectId);
                string safe = (e.OriginalFileName ?? "playlist").Replace("/", "_");
                File.WriteAllBytes(Path.Combine(outDir, safe + ".bin"), data);
                string text = Encoding.UTF8.GetString(data);
                int lines = text.Split('\n').Length;
                Console.WriteLine(data.Length + " bytes, " + lines + " lines, " + e.Path);
            }
        }
        return 0;
    }
}
