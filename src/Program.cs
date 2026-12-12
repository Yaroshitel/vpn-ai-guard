using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VpnAiGuard
{
    internal static class Program
    {
        private const string MutexName = "Global\\VpnAiGuard_SingleInstance_Mutex";
        private const int ATTACH_PARENT_PROCESS = -1;

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        private static int Main(string[] args)
        {
            bool checkMode = args != null && args.Any(a =>
                a.Equals("--check", StringComparison.OrdinalIgnoreCase));

            var config = ConfigManager.Load();

            if (checkMode)
            {
                AttachConsole(ATTACH_PARENT_PROCESS);
                var status = VpnDetector.Inspect(config);
                Console.WriteLine("VPN Connected: " + status.IsConnected);
                if (status.IsConnected)
                {
                    Console.WriteLine("Active Adapter: " + status.ActiveAdapterName + " (" + status.ActiveAdapterDescription + ")");
                }
                Console.WriteLine("Adapters:");
                foreach (var a in status.Adapters)
                {
                    Console.WriteLine(string.Format("  [{0}] {1} | {2} | {3}",
                        a.Status, a.Name, a.Description, a.MatchReason));
                }
                return status.IsConnected ? 0 : 2;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "VPN AI Guard is already running in your system tray.",
                        "VPN AI Guard",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool startMinimized = args != null && args.Any(a =>
                    a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

                Application.Run(new MainForm(config, startMinimized));
                return 0;
            }
        }
    }
}
