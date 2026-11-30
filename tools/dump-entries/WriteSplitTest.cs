using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
using GarminMusicManager.Core.Import;
using GarminMusicManager.Core.Safety;
using GarminMusicManager.Core.Services;
using GarminMusicManager.Core.Wpd;

public static class WriteSplitTest
{
    public static int Main(string[] args)
    {
        string reportPath = args.Length > 0 ? args[0] : "reports\\scan-20261130.json";
        string sourceName = args.Length > 1 ? args[1] : "洛天依";
        string targetName = args.Length > 2 ? args[2] : "_gmm_test_split";
        List<string> paths = ReadPlaylistPaths(reportPath, sourceName);
        if (paths == null || paths.Count == 0) { Console.WriteLine("SOURCE_NOT_FOUND"); return 5; }
        Console.WriteLine("source entries=" + paths.Count);

        WpdDeviceInfo target = FindForerunner();
        if (target == null) { Console.WriteLine("WATCH_NOT_READY"); return 3; }
        Preflight.AcquireSingleInstance();
        Preflight.RefuseIfExpressRunning();
        using (WpdSession session = new WpdSession())
        {
            session.Open(target.PnpId);
            GarminPaths garminPaths = LoadPaths(session);
            if (!garminPaths.RootTrusted) { Console.WriteLine("ROOT_UNTRUSTED"); return 9; }
            WriteApprovalStore.Require(target.PnpId, session.StorageObjectId);
            string expectedPath = DevicePaths.Normalize(garminPaths.PlaylistRoot + "\\" + targetName + ".m3u8");
            if (WpdLookup.Find(session, expectedPath) != null)
            { Console.WriteLine("ALREADY_EXISTS: " + expectedPath); return 7; }

            ImportPlan plan = new ImportPlan();
            plan.Options.CreatePlaylist = true;
            plan.Options.PlaylistName = targetName;
            ImportPlaylistPlan list = new ImportPlaylistPlan();
            list.Name = targetName;
            foreach (string path in paths)
            {
                ImportItem item = new ImportItem();
                item.Local = new GarminMusicManager.Core.Library.LocalTrack();
                item.Status = ImportItemStatus.AlreadyOnDevice;
                item.ExistingPath = path;
                plan.Items.Add(item);
                list.Items.Add(item);
            }
            plan.Playlists.Add(list);

            ImportResult result = ImportService.Execute(plan, session, garminPaths, null, null, null);
            Console.WriteLine("failed=" + result.Failed + " playlists=" + result.Playlists.Count
                + (string.IsNullOrEmpty(result.Error) ? "" : " error=" + result.Error));
            foreach (ImportPlaylistOutcome outcome in result.Playlists)
                Console.WriteLine("  chunk=" + outcome.Name + " entries=" + outcome.Entries
                    + (string.IsNullOrEmpty(outcome.Error) ? "" : " error=" + outcome.Error));
            WpdEntry first = WpdLookup.Find(session, expectedPath);
            WpdEntry second = WpdLookup.Find(session,
                DevicePaths.Normalize(garminPaths.PlaylistRoot + "\\" + targetName + " (2).m3u8"));
            Console.WriteLine("chunk1=" + (first != null) + " chunk2=" + (second != null));
            if (first != null) Console.WriteLine("  chunk1 bytes=" + session.ReadFile(first.ObjectId).Length);
            if (second != null) Console.WriteLine("  chunk2 bytes=" + session.ReadFile(second.ObjectId).Length);
        }
        Console.WriteLine("SPLIT_TEST_POSTED");
        return 0;
    }

    private static List<string> ReadPlaylistPaths(string reportPath, string name)
    {
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        Dictionary<string, object> report = (Dictionary<string, object>)serializer.DeserializeObject(
            File.ReadAllText(reportPath, Encoding.UTF8));
        object[] playlists = (object[])report["Playlists"];
        foreach (object item in playlists)
        {
            Dictionary<string, object> playlist = (Dictionary<string, object>)item;
            if (!string.Equals(Convert.ToString(playlist["Name"]), name,
                StringComparison.OrdinalIgnoreCase)) continue;
            List<string> paths = new List<string>();
            foreach (object entryObject in (object[])playlist["Entries"])
            {
                Dictionary<string, object> entry = (Dictionary<string, object>)entryObject;
                Dictionary<string, object> track = entry.ContainsKey("Track") && entry["Track"] != null
                    ? (Dictionary<string, object>)entry["Track"] : null;
                if (track == null) continue;
                paths.Add(Convert.ToString(track["Path"]));
            }
            return paths;
        }
        return null;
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
