using System;
using System.Collections.Generic;
using GarminMusicManager.Core;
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

        private static void PrintUsage()
        {
            Console.WriteLine("GarminMusicManager devices");
        }
    }
}
