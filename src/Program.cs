using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GarminMusicManager
{
    public static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AllocConsole();

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length > 0)
            {
                AttachConsoleIfNeeded();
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
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                LogUiCrash(e.Exception);
                Application.Exit();
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LogUiCrash(e.ExceptionObject as Exception);
            };
            try
            {
                Application.Run(new GarminMusicManager.App.LibraryForm());
            }
            catch (Exception ex)
            {
                LogUiCrash(ex);
            }
        }

        private static void AttachConsoleIfNeeded()
        {
            if (!AttachConsole(-1)) AllocConsole();
            try
            {
                StreamWriter output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
                output.AutoFlush = true;
                Console.SetOut(output);
                Console.SetError(output);
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch { }
        }

        private static void LogUiCrash(Exception ex)
        {
            try
            {
                string path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-crash.log");
                System.IO.File.AppendAllText(path, DateTime.Now.ToString("s") + "\r\n"
                    + (ex == null ? "unknown" : ex.ToString()) + "\r\n\r\n");
            }
            catch { }
        }
    }
}
