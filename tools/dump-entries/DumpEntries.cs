using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Wpd;

public static class DumpEntries
{
    public static int Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "entries.txt";
        IList<WpdDeviceInfo> devices = WpdSessionFactory.FindDevices();
        WpdDeviceInfo target = null;
        foreach (WpdDeviceInfo d in devices)
            if ((d.FriendlyName ?? "").IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0)
                target = d;
        if (target == null && devices.Count > 0) target = devices[0];
        if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
        using (WpdSession session = new WpdSession())
        {
            session.Open(target.PnpId);
            IList<WpdEntry> all = session.EnumerateAll();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("ObjectId\tParentId\tIsFolder\tSize\tContentType\tName\tOriginalFileName\tPath\tTitle\tArtist\tAlbum");
            foreach (WpdEntry e in all)
            {
                sb.Append(e.ObjectId).Append('\t')
                  .Append(e.ParentId).Append('\t')
                  .Append(e.IsFolder).Append('\t')
                  .Append(e.Size).Append('\t')
                  .Append(e.ContentType).Append('\t')
                  .Append(e.Name).Append('\t')
                  .Append(e.OriginalFileName).Append('\t')
                  .Append(e.Path).Append('\t')
                  .Append(e.MediaTitle).Append('\t')
                  .Append(e.MediaArtist).Append('\t')
                  .Append(e.MediaAlbum).AppendLine();
            }
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine("entries=" + all.Count + " out=" + Path.GetFullPath(outPath));
        }
        return 0;
    }
}
