using System;
using System.Text;

namespace GarminMusicManager
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; }
            catch { }
            if (args.Length > 0)
            {
                try
                {
                    Environment.ExitCode = GarminMusicManager.Cli.CliApp.Run(args);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("ERROR " + ex.GetType().FullName + " 0x" + ex.HResult.ToString("X8") + ": " + ex.Message);
                    Environment.ExitCode = 1;
                }
                return;
            }
            Console.WriteLine("UI not implemented yet");
        }
    }
}
