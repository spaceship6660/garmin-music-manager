using System;
using System.IO;
using System.Text;

namespace GarminMusicManager.Core.Safety
{
    public static class OperationLog
    {
        private static readonly object Sync = new object();

        public static void Write(string command, string device, string plan, string result)
        {
            try
            {
                lock (Sync)
                {
                    string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, "gmm-" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                    string line = DateTime.UtcNow.ToString("o")
                        + " | " + Clean(command)
                        + " | device=" + Clean(device)
                        + " | plan=" + Clean(plan)
                        + " | result=" + Clean(result) + "\r\n";
                    File.AppendAllText(file, line, new UTF8Encoding(false));
                }
            }
            catch { }
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value)) return "-";
            return value.Replace("\r", " ").Replace("\n", " ");
        }
    }
}
