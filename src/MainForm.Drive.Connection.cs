using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void UpdateDriveAccountUi()
        {
            if (_lblDriveAccountStatus == null) return;
            bool connected = ToolManager.IsRcloneCloudConnected(_selectedCloud);
            string cloudName = ToolManager.GetCloudDisplayName(_selectedCloud);
            string cloudShort = ToolManager.GetCloudShortName(_selectedCloud);

            if (connected)
            {
                if (_selectedCloud == CloudProvider.GoogleDrive)
                {
                    bool ro = ToolManager.IsRcloneDriveReadOnly();
                    if (!string.IsNullOrEmpty(_connectedDriveEmail))
                    {
                        _lblDriveAccountStatus.Text = ro
                            ? ("● " + _connectedDriveEmail + " (somente leitura)")
                            : ("● " + _connectedDriveEmail);
                    }
                    else
                    {
                        _lblDriveAccountStatus.Text = ro
                            ? "● Conta Google conectada (somente leitura)"
                            : "● Conta Google conectada";
                    }
                }
                else
                {
                    _lblDriveAccountStatus.Text = "● " + cloudName + " conectado";
                }
                _lblDriveAccountStatus.ForeColor = BrandTheme.Success;
                _btnDriveConnect.Text = "Trocar conta";
                _btnDriveConnect.IsActive = false;
                _btnDriveDisconnect.Visible = true;
                _btnDriveConnect.Left = _btnDriveDisconnect.Left - _btnDriveConnect.Width - S(8);
            }
            else
            {
                if (_selectedCloud == CloudProvider.GoogleDrive) _connectedDriveEmail = "";
                _lblDriveAccountStatus.Text = "○ Conecte sua conta " + cloudShort + " (1x) para copiar pastas";
                _lblDriveAccountStatus.ForeColor = BrandTheme.MutedForeground;
                _btnDriveConnect.Text = "Conectar " + (_selectedCloud == CloudProvider.GoogleDrive ? "Google" : cloudShort);
                _btnDriveConnect.IsActive = true;
                _btnDriveDisconnect.Visible = false;
                _btnDriveConnect.Left = _panelDrive.Width - _btnDriveConnect.Width;
            }
            _lblDriveAccountStatus.Width = Math.Max(S(120), _btnDriveConnect.Left - S(8));

            if (_tip != null)
            {
                string connTip = _selectedCloud == CloudProvider.Zoho
                    ? "Autorizar conta Zoho WorkDrive (.com) via navegador (1x).\nObs.: dá acesso às pastas da sua conta e compartilhadas com você; links externos públicos (zohoexternal.com) continuam exigindo navegador."
                    : ("Autorizar conta " + cloudName + " via navegador (1x para baixar, enviar ou copiar entre nuvens)");
                _tip.SetToolTip(_btnDriveConnect, connTip);
                _tip.SetToolTip(_btnDriveDisconnect, "Desconectar apenas " + cloudName + " (mantém as outras nuvens conectadas)");
            }
        }

        private void RefreshDriveEmailAsync()
        {
            if (!ToolManager.IsRcloneDriveConnected()) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string email = ToolManager.FetchConnectedDriveEmail();
                if (string.IsNullOrEmpty(email)) return;
                RunOnUi(delegate
                {
                    if (ToolManager.IsRcloneDriveConnected() && _connectedDriveEmail != email)
                    {
                        _connectedDriveEmail = email;
                        SaveConfig();
                        UpdateDriveAccountUi();
                    }
                });
            });
        }

        private void ShowDriveError(string msg)
        {
            _txtDriveUrl.HasError = true;
            _lblDriveError.Text = msg;
            _lblDriveError.Visible = true;
            _txtDriveUrl.Inner.Focus();
        }

        private void ClearDriveError()
        {
            _txtDriveUrl.HasError = false;
            if (_lblDriveError != null) _lblDriveError.Visible = false;
        }

        private void ConnectCloud(CloudProvider provider, Action onConnected)
        {
            if (_isBusy) return;
            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { ConnectCloud(provider, onConnected); })) return;

            CancelDriveBackgroundProbe();
            string rcloneExe = ToolManager.GetRclonePath();
            if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
            string args = ToolManager.BuildRcloneConnectArgs(provider);
            string cloudName = ToolManager.GetCloudDisplayName(provider);

            BeginBusyState("CONECTANDO", true, true);
            SetStatus("Abrindo navegador para autorizar " + cloudName + "...", false);
            AppendLog("> rclone " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = -1;
                string lastErr = "";
                bool port53682Blocked = false;
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line)
                        {
                            if (line.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0) return;
                            RunOnUi(delegate { AppendLog(line); });
                        },
                        delegate(string line)
                        {
                            if (line.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0) return;
                            if (!string.IsNullOrWhiteSpace(line)) lastErr = line.Trim();
                            if (line.IndexOf("53682", StringComparison.OrdinalIgnoreCase) >= 0
                                && (line.IndexOf("bind:", StringComparison.OrdinalIgnoreCase) >= 0
                                    || line.IndexOf("auth webserver", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                port53682Blocked = true;
                            }
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex) { lastErr = ex.Message; }

                RunOnUi(delegate
                {
                    EndBusyState();
                    UpdateDriveAccountUi();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Autorização " + cloudName + " cancelada.", false);
                    }
                    else if (exitCode == 0 && ToolManager.IsRcloneCloudConnected(provider))
                    {
                        if (provider == CloudProvider.GoogleDrive) _connectedDriveEmail = "";
                        _progressBar.Value = 100;
                        _header.SetBadge("CONECTADO", BrandTheme.Success);
                        SetStatus("Conta " + cloudName + " conectada com sucesso!", false);
                        if (provider == CloudProvider.GoogleDrive) RefreshDriveEmailAsync();
                        if (!string.IsNullOrEmpty(_driveOriginRemoteSpec)) TriggerOriginAutoProbe();
                        if (!string.IsNullOrEmpty(_driveDestRemoteSpec)) TriggerDestAutoProbe();
                        if (onConnected != null) onConnected();
                    }
                    else if (port53682Blocked)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PORTA", BrandTheme.Accent);
                        SetStatus("Porta 53682 reservada pelo Windows (Hyper-V/WSL).", true);
                        PromptReleaseRclonePort(provider, onConnected);
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastErr) ? ("Não foi possível conectar ao " + cloudName + ". Consulte os detalhes.") : lastErr, true);
                    }
                });
            });
        }

        private void PromptReleaseRclonePort(CloudProvider provider, Action onConnected)
        {
            using (PortBlockedPromptForm dlg = new PortBlockedPromptForm())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

            string cloudName = ToolManager.GetCloudDisplayName(provider);
            SetStatus("Reiniciando serviço WinNAT (aguardando permissão de Administrador)...", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                string err = "";
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/C net stop winnat & net start winnat");
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.WaitForExit();
                            ok = (p.ExitCode == 0);
                        }
                    }
                }
                catch (Exception ex) { err = ex.Message; }

                RunOnUi(delegate
                {
                    if (_isBusy || ToolManager.IsRcloneCloudConnected(provider)) return;
                    if (ok)
                    {
                        AppendLog("> WinNAT reiniciado com sucesso. Retomando login " + cloudName + "...");
                        ConnectCloud(provider, onConnected);
                    }
                    else
                    {
                        SetStatus(string.IsNullOrEmpty(err)
                            ? "Não foi possível reiniciar o WinNAT. Tente abrir o PowerShell como Administrador e rodar: net stop winnat; net start winnat"
                            : ("Permissão cancelada ou erro ao liberar porta: " + err), true);
                    }
                });
            });
        }
    }
}
