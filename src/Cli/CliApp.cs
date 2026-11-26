using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using GarminMusicManager.Core;
using GarminMusicManager.Core.Garmin;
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
        }
    }
}
