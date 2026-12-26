using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void RunAllToolsUpdate()
        {
            if (_isBusy) return;
            string ytPath = ToolManager.GetYtDlpPath();
            string rcPath = ToolManager.GetRclonePath();
            string glPath = ToolManager.GetGalleryDlPath();
            if (string.IsNullOrEmpty(ytPath) && string.IsNullOrEmpty(rcPath) && string.IsNullOrEmpty(glPath))
            {
                if (!EnsureToolsReadyOrPrompt(true, false, delegate { RunAllToolsUpdate(); })) return;
                ytPath = ToolManager.GetYtDlpPath();
            }

            BeginBusyState("ATUALIZANDO", false, true);
            SetStatus("Verificando atualizações dos motores instalados...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> results = new List<string>();
                bool anyError = false;

                if (!string.IsNullOrEmpty(ytPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando yt-dlp...", false);
                        AppendLog("> yt-dlp -U");
                    });
                    int code = -1;
                    try
                    {
                        code = RunToolProcess(ytPath, "-U",
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); });
                    }
                    catch (Exception ex) { RunOnUi(delegate { AppendLog("ERRO yt-dlp: " + ex.Message); }); }

                    if (code == 0) results.Add("yt-dlp OK");
                    else { results.Add("yt-dlp (aviso)"); anyError = true; }
                }

                if (!string.IsNullOrEmpty(rcPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando rclone...", false);
                        AppendLog("> rclone selfupdate");
                    });
                    int code = -1;
                    try
                    {
                        code = RunToolProcess(rcPath, "selfupdate",
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); });
                    }
                    catch (Exception ex) { RunOnUi(delegate { AppendLog("ERRO rclone: " + ex.Message); }); }

                    if (code == 0) results.Add("rclone OK");
                    else { results.Add("rclone (aviso)"); anyError = true; }
                }

                if (!string.IsNullOrEmpty(glPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando gallery-dl...", false);
                        AppendLog("> Baixando última versão de gallery-dl...");
                    });
                    try
                    {
                        string tmpExe = glPath + ".part";
                        DownloadFileWithProgress(ToolManager.GalleryDlDownloadUrl, tmpExe, "Atualizando gallery-dl");
                        if (File.Exists(tmpExe) && new FileInfo(tmpExe).Length > 100000)
                        {
                            if (File.Exists(glPath)) File.Delete(glPath);
                            File.Move(tmpExe, glPath);
                            results.Add("gallery-dl OK");
                        }
                        else
                        {
                            if (File.Exists(tmpExe)) File.Delete(tmpExe);
                            results.Add("gallery-dl (aviso)");
                            anyError = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        RunOnUi(delegate { AppendLog("ERRO gallery-dl: " + ex.Message); });
                        results.Add("gallery-dl (aviso)");
                        anyError = true;
                    }
                }

                if (!string.IsNullOrEmpty(ToolManager.GetFfmpegPath()))
                {
                    results.Add("FFmpeg OK");
                }

                RunOnUi(delegate
                {
                    EndBusyState();
                    string summary = results.Count > 0 ? string.Join(" · ", results.ToArray()) : "Nenhum motor instalado.";
                    if (!anyError)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("PRONTO", BrandTheme.Success);
                        SetStatus("Motores atualizados: " + summary, false);
                    }
                    else
                    {
                        _header.SetBadge("AVISO", BrandTheme.Accent);
                        SetStatus("Atualização concluída com avisos (" + summary + "). Consulte os detalhes.", true);
                    }
                });
            });
        }
    }
}
