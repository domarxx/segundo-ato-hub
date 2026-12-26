using System;
using System.Reflection;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using YtDlpSimple;

[assembly: AssemblyTitle("Segundo Ato Hub")]
[assembly: AssemblyProduct("Segundo Ato Hub")]
[assembly: AssemblyDescription("Hub de ferramentas de midia da Segundo Ato (yt-dlp, FFmpeg e rclone)")]
[assembly: AssemblyCompany("Segundo Ato")]
[assembly: AssemblyVersion(AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(AppInfo.Version + ".0")]

namespace YtDlpSimple
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ToolManager.MigrateLegacyAppDataIfNeeded();
            BrandAssets.Init();

            bool testSetupDialog = false;
            bool testUpdateDialog = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--test-setup", StringComparison.OrdinalIgnoreCase)) testSetupDialog = true;
                    if (string.Equals(a, "--test-update", StringComparison.OrdinalIgnoreCase)) testUpdateDialog = true;
                }
            }

            if (testSetupDialog)
            {
                using (DependencyPromptForm dlg = new DependencyPromptForm(true, true, ToolManager.LocalBinDir))
                {
                    dlg.ShowDialog();
                }
                return;
            }

            if (testUpdateDialog)
            {
                AppUpdateInfo mock = new AppUpdateInfo();
                mock.TagName = "v2.4.0";
                mock.LatestVersion = new Version(2, 4, 0);
                mock.PageUrl = AppInfo.RepoUrl + "/releases";
                mock.DirectExeUrl = "";
                mock.ReleaseNotes = "Melhorias de desempenho e novos presets de conversão.";
                using (UpdateAvailableForm dlg = new UpdateAvailableForm(mock))
                {
                    dlg.ShowDialog();
                }
                return;
            }

            Application.Run(new MainForm());
        }
    }
}
