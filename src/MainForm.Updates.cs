using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void CheckAppUpdateAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                AppUpdateInfo update = AppUpdateChecker.CheckLatestUpdate();
                if (update == null) return;

                RunOnUi(delegate
                {
                    _availableUpdate = update;
                    _btnAppUpdate.Text = "Nova " + update.TagName;
                    _btnAppUpdate.Visible = true;
                    RebuildVisibleTabs();

                    if (!_isBusy)
                    {
                        SetStatus("Nova versão " + update.TagName + " disponível no GitHub!", false);
                        ShowUpdatePromptIfAvailable();
                    }
                });
            });
        }

        private void ShowUpdatePromptIfAvailable()
        {
            if (_isBusy || _availableUpdate == null) return;

            using (UpdateAvailableForm dlg = new UpdateAvailableForm(_availableUpdate))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    StartAppSelfUpdate(_availableUpdate);
                }
            }
        }

        private void StartAppSelfUpdate(AppUpdateInfo info)
        {
            if (_isBusy || info == null) return;
            if (string.IsNullOrEmpty(info.DirectExeUrl))
            {
                try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                return;
            }

            string currentExe = Application.ExecutablePath;
            string newExe = currentExe + ".new";

            BeginBusyState("ATUALIZANDO", true, true);
            SetStatus("Baixando " + info.TagName + " do GitHub...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    RunOnUi(delegate { AppendLog("> Baixando atualização de " + info.DirectExeUrl); });
                    DownloadFileWithProgress(info.DirectExeUrl, newExe, "Baixando " + info.TagName);

                    if (!_cancelRequested)
                    {
                        FileInfo fi = new FileInfo(newExe);
                        if (!fi.Exists || fi.Length < 40000)
                        {
                            throw new Exception("Arquivo baixado inválido ou incompleto.");
                        }
                        byte[] hdr = new byte[2];
                        using (FileStream fs = File.OpenRead(newExe))
                        {
                            fs.Read(hdr, 0, 2);
                        }
                        if (hdr[0] != (byte)'M' || hdr[1] != (byte)'Z')
                        {
                            throw new Exception("O download não retornou um executável Windows válido.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    errorMsg = ex.Message;
                    try { if (File.Exists(newExe)) File.Delete(newExe); } catch { }
                }

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        try { if (File.Exists(newExe)) File.Delete(newExe); } catch { }
                        _progressBar.Value = 0;
                        _header.SetBadge("PRONTO", BrandTheme.MutedForeground);
                        SetStatus("Atualização cancelada.", false);
                        return;
                    }

                    if (!string.IsNullOrEmpty(errorMsg))
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        AppendLog("ERRO na atualização: " + errorMsg);
                        SetStatus("Falha ao baixar atualização automaticamente. Abrindo GitHub...", true);
                        try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                        return;
                    }

                    // Apply replacement and relaunch cleanly via cmd
                    try
                    {
                        SaveConfig();
                        string script = string.Format(
                            "/C ping 127.0.0.1 -n 2 > nul & move /Y \"{0}\" \"{1}\" > nul & start \"\" \"{1}\"",
                            newExe, currentExe);
                        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", script);
                        psi.CreateNoWindow = true;
                        psi.UseShellExecute = false;
                        using (Process p = Process.Start(psi)) { }
                        Application.Exit();
                    }
                    catch (Exception ex)
                    {
                        AppendLog("ERRO ao aplicar atualização: " + ex.Message);
                        SetStatus("Não foi possível substituir o arquivo nesta pasta. Abrindo GitHub...", true);
                        try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                    }
                });
            });
        }
    }
}
