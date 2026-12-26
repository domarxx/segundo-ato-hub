using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private bool _isBusy = false;
        private bool _isRunningAction = false;
        private bool _cancelRequested = false;
        private string _activeBusyBadge = "";
        private Process _activeProcess;
        private WebClient _activeWebClient;
        private readonly object _procLock = new object();

        private static string GetSelectedOptionKey(CleanSelectBox box)
        {
            OptionItem item = box.SelectedItem as OptionItem;
            return item != null ? item.Key : "";
        }

        private static ProcessStartInfo CreateToolStartInfo(string exePath, string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exePath, arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            return psi;
        }

        private int RunToolProcess(string exePath, string arguments, Action<string> onOutput, Action<string> onError)
        {
            ProcessStartInfo psi = CreateToolStartInfo(exePath, arguments);
            try
            {
                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null && onOutput != null) onOutput(e.Data);
                    };
                    proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null && onError != null) onError(e.Data);
                    };
                    lock (_procLock) { _activeProcess = proc; }
                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();
                    return proc.ExitCode;
                }
            }
            finally
            {
                lock (_procLock) { _activeProcess = null; }
            }
        }

        private void CancelActiveProcess()
        {
            _cancelRequested = true;
            SetStatus("Cancelando...", false);
            KillActiveProcessQuietly();
        }

        private void KillActiveProcessQuietly()
        {
            int pid = -1;
            lock (_procLock)
            {
                try { if (_activeWebClient != null) _activeWebClient.CancelAsync(); } catch { }
                try { if (_activeProcess != null && !_activeProcess.HasExited) pid = _activeProcess.Id; } catch { }
            }
            if (pid > 0)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    using (Process tk = Process.Start(psi)) { }
                }
                catch { }
            }
        }

        private string GetActiveTaskDescription()
        {
            string b = (_activeBusyBadge ?? "").ToUpperInvariant();
            if (b == "BAIXANDO") return "download de arquivo";
            if (b == "CONVERTENDO") return "conversão de mídia";
            if (b == "COPIANDO") return "cópia da nuvem";
            if (b == "ENVIANDO") return "envio para a nuvem";
            if (b == "VERIFICANDO") return "verificação de integridade";
            if (b == "ATUALIZANDO") return "atualização";
            if (b == "INSTALANDO") return "instalação de componentes";
            if (b == "CONECTANDO") return "conexão com a nuvem";
            return "operação em andamento";
        }

        private void BeginBusyState(string badgeText, bool canCancel, bool clearLog)
        {
            _isBusy = true;
            _isRunningAction = canCancel;
            _cancelRequested = false;
            _activeBusyBadge = badgeText ?? "";
            if (clearLog) _txtLog.Clear();
            SetControlsBusy(true, canCancel);
            _header.Spinning = true;
            _header.SetBadge(badgeText, BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
        }

        private void EndBusyState()
        {
            _isBusy = false;
            _isRunningAction = false;
            _activeBusyBadge = "";
            _header.Spinning = false;
            _header.SetBadge("PRONTO", BrandTheme.MutedForeground, BadgeKind.Idle);
            _progressBar.Indeterminate = false;
            SetControlsBusy(false, false);
        }

        private void SetControlsBusy(bool busy, bool canCancel)
        {
            _segmentedTabs.Enabled = !busy;
            _btnAppUpdate.Enabled = !busy;
            _btnUpdateTools.Enabled = !busy;
            _btnSettings.Enabled = !busy;
            SetDownloadBusy(busy);
            SetConvertBusy(busy);
            SetFilesBusy(busy);
            SetDriveBusy(busy);
            SetAdobeBusy(busy);

            _panelDev.Enabled = !busy;
            foreach (PillButton action in new[] { _btnDownload, _btnConvert, _btnDriveDownload, _btnFilesRun })
            {
                action.Enabled = !busy || canCancel;
                action.ButtonStyle = canCancel ? PillButtonStyle.OutlineDanger : PillButtonStyle.Accent;
                if (canCancel) action.Text = "CANCELAR TAREFA";
            }

            if (!busy)
            {
                UpdateConvertControlStates();
                UpdateDownloadLabels();
                UpdateDownloadFormatControlStates();
                UpdateFilesActionUi();
                UpdateDriveModeUi();
            }
        }

        private void SetStatus(string text, bool isError)
        {
            _lblStatus.Text = text;
            _tip.SetToolTip(_lblStatus, text);
            _lblStatus.ForeColor = isError ? BrandTheme.ErrorText : BrandTheme.MutedForeground;
        }

        private void AppendLog(string line)
        {
            if (_txtLog.TextLength > 60000)
            {
                string current = _txtLog.Text;
                int cut = current.IndexOf('\n', current.Length / 2);
                _txtLog.Text = (cut > 0 && cut + 1 < current.Length) ? current.Substring(cut + 1) : "";
            }
            _txtLog.AppendText(line + Environment.NewLine);
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(action); } catch { } }
            else action();
        }


        private static string GetDictString(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key], CultureInfo.InvariantCulture);
        }

        private static int GetDictInt(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToInt32(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private static double GetDictDouble(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToDouble(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private static long GetDictLong(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToInt64(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }
    }
}
