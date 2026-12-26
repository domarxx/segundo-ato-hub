using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private bool EnsureSingleToolReadyOrPrompt(string toolKey, Action onReadyAfterInstall)
        {
            bool installed = (toolKey == "aria2" && !string.IsNullOrEmpty(ToolManager.GetAria2Path()))
                || (toolKey == "realesrgan" && !string.IsNullOrEmpty(ToolManager.GetRealEsrganPath()))
                || (toolKey == "7zip" && !string.IsNullOrEmpty(ToolManager.GetSevenZipPath()))
                || (toolKey == "pdfcpu" && !string.IsNullOrEmpty(ToolManager.GetPdfCpuPath()))
                || (toolKey == "whisper" && !string.IsNullOrEmpty(ToolManager.GetWhisperExePath()) && !string.IsNullOrEmpty(ToolManager.GetWhisperModelPath()));
            if (installed) return true;
            if (_isBusy) return false;

            using (DependencyPromptForm dlg = new DependencyPromptForm(new string[] { toolKey }, ToolManager.LocalBinDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. O componente é necessário para continuar.", true);
                    return false;
                }
            }

            BeginBusyState("INSTALANDO", true, true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    if (!Directory.Exists(ToolManager.LocalBinDir)) Directory.CreateDirectory(ToolManager.LocalBinDir);
                    if (toolKey == "aria2")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "aria2.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando aria2c de " + ToolManager.Aria2DownloadUrl); SetStatus("Baixando aria2c oficial...", false); });
                        DownloadFileWithProgress(ToolManager.Aria2DownloadUrl, tmpZip, "Baixando aria2c");
                        if (!_cancelRequested)
                        {
                            ExtractSingleExeFromZip(tmpZip, "aria2c.exe", ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "realesrgan")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "realesrgan.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando Real-ESRGAN de " + ToolManager.RealEsrganDownloadUrl); SetStatus("Baixando Real-ESRGAN oficial (~40 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.RealEsrganDownloadUrl, tmpZip, "Baixando Real-ESRGAN");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate { _progressBar.Indeterminate = true; SetStatus("Extraindo Real-ESRGAN e modelos IA...", false); });
                            if (!Directory.Exists(ToolManager.RealEsrganDir)) Directory.CreateDirectory(ToolManager.RealEsrganDir);
                            using (ZipArchive arch = ZipFile.OpenRead(tmpZip))
                            {
                                foreach (ZipArchiveEntry entry in arch.Entries)
                                {
                                    if (string.IsNullOrEmpty(entry.Name)) continue;
                                    string destPath = Path.Combine(ToolManager.RealEsrganDir, entry.FullName.Replace('/', '\\'));
                                    string parent = Path.GetDirectoryName(destPath);
                                    if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
                                    entry.ExtractToFile(destPath, true);
                                }
                            }
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "7zip")
                    {
                        string tmp7zr = Path.Combine(ToolManager.LocalBinDir, "7zr.tmp.exe");
                        string tmpPkg = Path.Combine(ToolManager.LocalBinDir, "7zpkg.tmp.exe");
                        RunOnUi(delegate { AppendLog("> Baixando 7-Zip oficial (portátil)..."); SetStatus("Baixando 7-Zip CLI oficial (~2 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.SevenZipRunnerUrl, tmp7zr, "Baixando 7zr");
                        if (!_cancelRequested) DownloadFileWithProgress(ToolManager.SevenZipPackageUrl, tmpPkg, "Baixando 7-Zip");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate { _progressBar.Indeterminate = true; SetStatus("Extraindo 7z.exe e 7z.dll...", false); });
                            RunToolProcess(tmp7zr, "x " + ToolManager.QuoteArg(tmpPkg) + " -o" + ToolManager.QuoteArg(ToolManager.LocalBinDir) + " -y 7z.exe 7z.dll", null, null);
                        }
                        try { if (File.Exists(tmp7zr)) File.Delete(tmp7zr); } catch { }
                        try { if (File.Exists(tmpPkg)) File.Delete(tmpPkg); } catch { }
                    }
                    else if (toolKey == "pdfcpu")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "pdfcpu.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando pdfcpu de " + ToolManager.PdfCpuDownloadUrl); SetStatus("Baixando pdfcpu oficial (~7 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.PdfCpuDownloadUrl, tmpZip, "Baixando pdfcpu");
                        if (!_cancelRequested)
                        {
                            ExtractSingleExeFromZip(tmpZip, "pdfcpu.exe", ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "whisper")
                    {
                        if (!Directory.Exists(ToolManager.WhisperDir)) Directory.CreateDirectory(ToolManager.WhisperDir);
                        if (string.IsNullOrEmpty(ToolManager.GetWhisperExePath()))
                        {
                            string tmpZip = Path.Combine(ToolManager.LocalBinDir, "whisper.zip.part");
                            RunOnUi(delegate { AppendLog("> Baixando whisper.cpp de " + ToolManager.WhisperDownloadUrl); SetStatus("Baixando motor whisper.cpp (~9 MB)...", false); });
                            DownloadFileWithProgress(ToolManager.WhisperDownloadUrl, tmpZip, "Baixando whisper.cpp");
                            if (!_cancelRequested)
                            {
                                using (ZipArchive arch = ZipFile.OpenRead(tmpZip))
                                {
                                    foreach (ZipArchiveEntry entry in arch.Entries)
                                    {
                                        if (string.IsNullOrEmpty(entry.Name)) continue;
                                        string n = entry.Name.ToLowerInvariant();
                                        if (n == "whisper-cli.exe" || n.EndsWith(".dll"))
                                        {
                                            entry.ExtractToFile(Path.Combine(ToolManager.WhisperDir, entry.Name), true);
                                        }
                                    }
                                }
                                try { File.Delete(tmpZip); } catch { }
                            }
                            else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                        }
                        if (!_cancelRequested && string.IsNullOrEmpty(ToolManager.GetWhisperModelPath()))
                        {
                            string modelDest = Path.Combine(ToolManager.WhisperDir, "ggml-small-q5_1.bin");
                            string modelPart = modelDest + ".part";
                            RunOnUi(delegate { AppendLog("> Baixando modelo PT-BR (ggml-small-q5_1.bin)..."); SetStatus("Baixando modelo IA PT-BR (~190 MB)...", false); });
                            DownloadFileWithProgress(ToolManager.WhisperModelUrl, modelPart, "Baixando modelo Whisper");
                            if (!_cancelRequested && File.Exists(modelPart))
                            {
                                if (File.Exists(modelDest)) File.Delete(modelDest);
                                File.Move(modelPart, modelDest);
                            }
                            else if (File.Exists(modelPart)) { try { File.Delete(modelPart); } catch { } }
                        }
                    }
                }
                catch (Exception ex) { if (!_cancelRequested) errorMsg = ex.Message; }
                finally { lock (_procLock) { _activeWebClient = null; } }

                RunOnUi(delegate
                {
                    EndBusyState();
                    if (_cancelRequested) { _progressBar.Value = 0; _header.SetBadge("CANCELADO", BrandTheme.MutedForeground); SetStatus("Instalação cancelada.", false); }
                    else if (errorMsg != null) { _progressBar.Value = 0; _header.SetBadge("ERRO", BrandTheme.Accent); SetStatus("Erro ao instalar: " + errorMsg, true); }
                    else { _progressBar.Value = 100; _header.SetBadge("PRONTO", BrandTheme.Success); SetStatus("Componente instalado! Iniciando...", false); if (onReadyAfterInstall != null) onReadyAfterInstall(); }
                });
            });
            return false;
        }

        private static void ExtractSingleExeFromZip(string zipPath, string exeName, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (!string.IsNullOrEmpty(entry.Name) && entry.Name.Equals(exeName, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(Path.Combine(destDir, exeName), true);
                        return;
                    }
                }
            }
            throw new Exception(exeName + " não encontrado no arquivo baixado.");
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, Action onReadyAfterInstall)
        {
            return EnsureToolsReadyOrPrompt(needYtDlp, needFfmpeg, false, onReadyAfterInstall);
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, bool needRclone, Action onReadyAfterInstall)
        {
            return EnsureToolsReadyOrPrompt(needYtDlp, needFfmpeg, needRclone, false, onReadyAfterInstall);
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, bool needRclone, bool needGalleryDl, Action onReadyAfterInstall)
        {
            bool missingYt = needYtDlp && string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
            bool missingFf = needFfmpeg && string.IsNullOrEmpty(ToolManager.GetFfmpegPath());
            bool missingRc = needRclone && string.IsNullOrEmpty(ToolManager.GetRclonePath());
            bool missingGl = needGalleryDl && string.IsNullOrEmpty(ToolManager.GetGalleryDlPath());
            if (!missingYt && !missingFf && !missingRc && !missingGl) return true;
            PromptAndInstallMissingTools(missingYt, missingFf, missingRc, missingGl, onReadyAfterInstall);
            return false;
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, Action onSuccess)
        {
            PromptAndInstallMissingTools(missingYtDlp, missingFfmpeg, false, false, onSuccess);
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, bool missingRclone, bool missingGalleryDl, Action onSuccess)
        {
            if (_isBusy) return;
            using (DependencyPromptForm dlg = new DependencyPromptForm(missingYtDlp, missingFfmpeg, missingRclone, missingGalleryDl, ToolManager.LocalBinDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. Os componentes são necessários para continuar.", true);
                    return;
                }
            }
            StartDependenciesInstall(missingYtDlp, missingFfmpeg, missingRclone, missingGalleryDl, onSuccess);
        }

        private void StartDependenciesInstall(bool needYtDlp, bool needFfmpeg, bool needRclone, bool needGalleryDl, Action onSuccess)
        {
            BeginBusyState("INSTALANDO", true, true);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    if (!Directory.Exists(ToolManager.LocalBinDir)) Directory.CreateDirectory(ToolManager.LocalBinDir);

                    if (needYtDlp && !_cancelRequested)
                    {
                        string destExe = Path.Combine(ToolManager.LocalBinDir, "yt-dlp.exe");
                        string tmpExe = destExe + ".part";
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando yt-dlp de " + ToolManager.YtDlpDownloadUrl);
                            SetStatus("Baixando yt-dlp oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.YtDlpDownloadUrl, tmpExe, "Baixando yt-dlp");
                        if (!_cancelRequested)
                        {
                            if (File.Exists(destExe)) File.Delete(destExe);
                            File.Move(tmpExe, destExe);
                        }
                        else if (File.Exists(tmpExe)) { try { File.Delete(tmpExe); } catch { } }
                    }

                    if (needFfmpeg && !_cancelRequested)
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "ffmpeg.zip.part");
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando FFmpeg de " + ToolManager.FfmpegDownloadUrl);
                            SetStatus("Baixando FFmpeg oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.FfmpegDownloadUrl, tmpZip, "Baixando FFmpeg");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = true;
                                _header.SetBadge("EXTRAINDO", BrandTheme.Accent);
                                SetStatus("Extraindo FFmpeg...", false);
                            });
                            ExtractFfmpegBinaries(tmpZip, ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }

                    if (needRclone && !_cancelRequested)
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "rclone.zip.part");
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando rclone de " + ToolManager.RcloneDownloadUrl);
                            SetStatus("Baixando rclone oficial...", false);
                        });
                        DownloadFileWithProgress(ToolManager.RcloneDownloadUrl, tmpZip, "Baixando rclone");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = true;
                                _header.SetBadge("EXTRAINDO", BrandTheme.Accent);
                                SetStatus("Extraindo rclone...", false);
                            });
                            ExtractRcloneBinary(tmpZip, ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }

                    if (needGalleryDl && !_cancelRequested)
                    {
                        string destExe = Path.Combine(ToolManager.LocalBinDir, "gallery-dl.exe");
                        string tmpExe = destExe + ".part";
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando gallery-dl de " + ToolManager.GalleryDlDownloadUrl);
                            SetStatus("Baixando gallery-dl oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.GalleryDlDownloadUrl, tmpExe, "Baixando gallery-dl");
                        if (!_cancelRequested)
                        {
                            if (File.Exists(destExe)) File.Delete(destExe);
                            File.Move(tmpExe, destExe);
                        }
                        else if (File.Exists(tmpExe)) { try { File.Delete(tmpExe); } catch { } }
                    }
                }
                catch (Exception ex)
                {
                    if (!_cancelRequested)
                    {
                        errorMsg = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                    }
                }
                finally
                {
                    lock (_procLock) { _activeWebClient = null; }
                }

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PENDENTE", BrandTheme.MutedForeground);
                        SetStatus("Download de componentes cancelado.", false);
                    }
                    else if (!string.IsNullOrEmpty(errorMsg))
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Falha ao baixar componentes: " + errorMsg, true);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("PRONTO", BrandTheme.Success);
                        SetStatus("yt-dlp e FFmpeg prontos para uso!", false);
                        if (onSuccess != null) onSuccess();
                    }
                });
            });
        }

        private void DownloadFileWithProgress(string url, string destinationPath, string label)
        {
            using (ManualResetEvent done = new ManualResetEvent(false))
            using (WebClient wc = new WebClient())
            {
                Exception downloadError = null;
                wc.Headers.Add("User-Agent", "SegundoAto-Hub/" + AppInfo.Version);
                wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                {
                    RunOnUi(delegate
                    {
                        if (e.TotalBytesToReceive > 0)
                        {
                            double pct = (e.BytesReceived * 100.0) / e.TotalBytesToReceive;
                            _progressBar.Indeterminate = false;
                            _progressBar.Value = pct;
                            SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}... {1:0.0}% ({2} / {3})",
                                label, pct, ToolManager.FormatBytesReadable(e.BytesReceived), ToolManager.FormatBytesReadable(e.TotalBytesToReceive)), false);
                        }
                    });
                };
                wc.DownloadFileCompleted += delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
                {
                    if (e.Cancelled) _cancelRequested = true;
                    else if (e.Error != null) downloadError = e.Error;
                    done.Set();
                };

                lock (_procLock) { _activeWebClient = wc; }
                wc.DownloadFileAsync(new Uri(url), destinationPath);
                done.WaitOne();
                lock (_procLock) { _activeWebClient = null; }

                if (downloadError != null && !_cancelRequested) throw downloadError;
            }
        }

        private static void ExtractFfmpegBinaries(string zipPath, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string fullNorm = entry.FullName.Replace('\\', '/');
                    if (fullNorm.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string lower = entry.Name.ToLowerInvariant();
                    if (lower == "ffplay.exe") continue;
                    if (!lower.EndsWith(".exe") && !lower.EndsWith(".dll")) continue;
                    entry.ExtractToFile(Path.Combine(destDir, entry.Name), true);
                }
            }
        }

        private static void ExtractRcloneBinary(string zipPath, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    if (entry.Name.Equals("rclone.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(Path.Combine(destDir, "rclone.exe"), true);
                        return;
                    }
                }
            }
            throw new Exception("rclone.exe não encontrado no arquivo baixado.");
        }
    }
}
