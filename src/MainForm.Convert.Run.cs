using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void StartConvert()
        {
            if (_isBusy) return;
            if (_convInputFiles.Count == 0)
            {
                _txtConvFiles.HasError = true;
                _lblConvFilesError.Text = "Escolha ou arraste um vídeo, áudio, imagem ou arquivo CBZ.";
                _lblConvFilesError.Visible = true;
                _btnPickFiles.Focus();
                return;
            }

            bool sameFolder = _sameFolderAsInput;
            string customOutDir = sameFolder ? "" : _txtConvFolder.Text.Trim();
            if (!sameFolder)
            {
                if (string.IsNullOrEmpty(customOutDir)) { SetStatus("Escolha uma pasta de saída.", true); return; }
                try { if (!Directory.Exists(customOutDir)) Directory.CreateDirectory(customOutDir); }
                catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }
            }

            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            if (fmt == null || fmt.IsSeparator) return;

            bool isUpscale = (fmt.Key == "i_upscale_2x" || fmt.Key == "i_upscale_4x");
            bool isWhisper = (fmt.Key == "v_auto_srt" || fmt.Key == "v_auto_burn_srt");
            bool isNativeIconJob = (fmt.Key == "i_twitch_emotes" || fmt.Key == "i_favicon_pack");
            if (isUpscale)
            {
                if (!EnsureSingleToolReadyOrPrompt("realesrgan", delegate { StartConvert(); })) return;
            }
            else if (isWhisper)
            {
                if (!EnsureToolsReadyOrPrompt(false, true, delegate { StartConvert(); })) return;
                if (!EnsureSingleToolReadyOrPrompt("whisper", delegate { StartConvert(); })) return;
            }
            else if (!isNativeIconJob)
            {
                if (!EnsureToolsReadyOrPrompt(false, true, delegate { StartConvert(); })) return;
            }

            SaveConfig();

            List<string> filesSnapshot = new List<string>(_convInputFiles);

            string qualKey = _convQualityKey;
            string resKey = _cmbConvRes.Enabled ? GetSelectedOptionKey(_cmbConvRes) : "orig";
            string[] fpsKeys = new string[] { "orig", "60", "30", "24" };
            string fpsKey = _btnConvFps.Enabled ? fpsKeys[_convFpsStep] : "orig";
            string[] rotKeys = new string[] { "none", "cw90", "rot180", "ccw90" };
            string rotKey = _btnConvRotate.Enabled ? rotKeys[_convRotStep] : "none";
            string trimStart = fmt.IsImage ? "" : _txtConvTrimStart.Text.Trim();
            string trimEnd = fmt.IsImage ? "" : _txtConvTrimEnd.Text.Trim();
            string audioKey = _btnConvMute.Enabled && _btnConvMute.IsActive ? "mute"
                : (_btnConvNormalize.Enabled && _btnConvNormalize.IsActive ? "loudnorm" : "keep");
            double targetMb = _txtConvTargetMb.Enabled
                ? ToolManager.ParseTargetSizeMb(_txtConvTargetMb.Text) : 0;

            BeginBusyState("CONVERTENDO", true, true);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                int succeeded = 0;
                int failed = 0;
                string lastError = "";
                string ffmpegExe = ToolManager.GetFfmpegPath();

                // Concat all video files in queue into one compilation
                if (fmt.Key == "v_concat")
                {
                    if (filesSnapshot.Count < 2)
                    {
                        failed = 1;
                        lastError = "Adicione pelo menos 2 vídeos na fila para juntar em compilado.";
                    }
                    else
                    {
                        string outDir = sameFolder ? Path.GetDirectoryName(filesSnapshot[0]) : customOutDir;
                        string outConcat = ToolManager.BuildUniqueOutputPath(filesSnapshot[0], outDir, "mp4");
                        string cErr;
                        int ec = ConcatVideosWithFfmpeg(filesSnapshot, outConcat, out cErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded = 1;
                            RunOnUi(delegate { AppendLog("Salvo compilado: " + outConcat); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed = 1;
                            lastError = string.IsNullOrEmpty(cErr) ? "Erro ao juntar vídeos." : cErr;
                        }
                    }
                    filesSnapshot.Clear();
                }

                // Pack a queue of loose images into one optimized .cbz when format is CBZ
                if (fmt.Key == "i_cbz")
                {
                    List<string> looseImages = new List<string>();
                    List<string> cbzArchives = new List<string>();
                    for (int i = 0; i < filesSnapshot.Count; i++)
                    {
                        if (filesSnapshot[i].EndsWith(".cbz", StringComparison.OrdinalIgnoreCase)) cbzArchives.Add(filesSnapshot[i]);
                        else if (ToolManager.IsImageFile(filesSnapshot[i])) looseImages.Add(filesSnapshot[i]);
                        else { failed++; lastError = "Formato CBZ aceita apenas imagens ou arquivos .cbz."; }
                    }

                    for (int i = 0; i < cbzArchives.Count && !_cancelRequested; i++)
                    {
                        string inCbz = cbzArchives[i];
                        string outDir = sameFolder ? Path.GetDirectoryName(inCbz) : customOutDir;
                        string outCbz = ToolManager.BuildUniqueOutputPath(inCbz, outDir, "cbz");
                        string prefix = cbzArchives.Count > 1 ? string.Format("[{0}/{1}] ", i + 1, cbzArchives.Count) : "";
                        string cbzErr;
                        int ec = OptimizeCbzArchive(inCbz, outCbz, qualKey, resKey, rotKey, prefix, out cbzErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded++;
                            string sizeNote = FormatFileSavingsNote(inCbz, outCbz);
                            RunOnUi(delegate { AppendLog("Salvo: " + outCbz + sizeNote); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed++;
                            if (!string.IsNullOrEmpty(cbzErr)) lastError = cbzErr;
                        }
                    }

                    if (looseImages.Count > 0 && !_cancelRequested)
                    {
                        string firstImg = looseImages[0];
                        string outDir = sameFolder ? Path.GetDirectoryName(firstImg) : customOutDir;
                        string outCbz = ToolManager.BuildUniqueOutputPath(firstImg, outDir, "cbz");
                        string packErr;
                        int ec = PackImagesToCbz(looseImages, outCbz, qualKey, resKey, rotKey, out packErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded += looseImages.Count;
                            RunOnUi(delegate { AppendLog("Salvo CBZ (" + looseImages.Count + " páginas): " + outCbz); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed++;
                            if (!string.IsNullOrEmpty(packErr)) lastError = packErr;
                        }
                    }
                }
                else
                for (int i = 0; i < filesSnapshot.Count && !_cancelRequested; i++)
                {
                    string inFile = filesSnapshot[i];
                    if (inFile.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
                    {
                        failed++;
                        lastError = "Arquivo .cbz exige o formato 'CBZ · Otimizar / Empacotar quadrinho (.cbz)'.";
                        continue;
                    }
                    string outDir = sameFolder ? Path.GetDirectoryName(inFile) : customOutDir;
                    string outExt = (targetMb > 0) ? "mp4" : fmt.Extension;
                    string outFile = ToolManager.BuildUniqueOutputPath(inFile, outDir, outExt);
                    string prefix = filesSnapshot.Count > 1 ? string.Format("[{0}/{1}] ", i + 1, filesSnapshot.Count) : "";

                    double totalDur = fmt.IsImage ? 0 : ToolManager.ProbeDurationSeconds(inFile);
                    double sSec = ToolManager.ParseTimecodeSeconds(trimStart);
                    double eSec = ToolManager.ParseTimecodeSeconds(trimEnd);
                    if (sSec >= 0 && eSec > sSec) totalDur = eSec - sSec;
                    else if (sSec > 0 && totalDur > sSec) totalDur -= sSec;
                    else if (eSec > 0 && (totalDur <= 0 || eSec < totalDur)) totalDur = eSec;

                    FfmpegJobOptions job = new FfmpegJobOptions();
                    job.InputFile = inFile;
                    job.OutputFile = outFile;
                    job.Format = fmt;
                    job.QualityKey = qualKey;
                    job.ResolutionKey = resKey;
                    job.FpsKey = fpsKey;
                    job.RotationKey = rotKey;
                    job.TrimStart = trimStart;
                    job.TrimEnd = trimEnd;
                    job.AudioModeKey = audioKey;
                    job.TargetSizeMb = targetMb;

                    int exitCode = -1;
                    if (isUpscale)
                    {
                        int scale = (fmt.Key == "i_upscale_2x") ? 2 : 4;
                        string esrganExe = ToolManager.GetRealEsrganPath();
                        string uArgs = ToolManager.BuildRealEsrganArguments(inFile, outFile, scale);
                        RunOnUi(delegate
                        {
                            AppendLog("> realesrgan-ncnn-vulkan " + uArgs);
                            _progressBar.Indeterminate = true;
                            SetStatus(prefix + "Upscale IA " + scale + "x: " + Path.GetFileName(inFile) + "...", false);
                        });
                        try
                        {
                            exitCode = RunToolProcess(esrganExe, uArgs,
                                delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                                delegate(string line)
                                {
                                    if (!string.IsNullOrWhiteSpace(line)) lastError = line.Trim();
                                    RunOnUi(delegate { AppendLog(line); });
                                });
                        }
                        catch (Exception ex) { lastError = ex.Message; }
                    }
                    else if (fmt.Key == "v_cut_silence")
                    {
                        string silErr;
                        exitCode = CutSilenceWithFfmpeg(inFile, outFile, prefix, out silErr);
                        if (!string.IsNullOrEmpty(silErr)) lastError = silErr;
                    }
                    else if (fmt.Key == "v_mix_tracks")
                    {
                        string mixErr;
                        exitCode = MixObsAudioTracksWithFfmpeg(inFile, outFile, prefix, out mixErr);
                        if (!string.IsNullOrEmpty(mixErr)) lastError = mixErr;
                    }
                    else if (fmt.Key == "v_thumb_grid")
                    {
                        string gridErr;
                        exitCode = ExtractThumbnailGridWithFfmpeg(inFile, outFile, totalDur, prefix, out gridErr);
                        if (!string.IsNullOrEmpty(gridErr)) lastError = gridErr;
                    }
                    else if (fmt.Key == "a_detect_peaks")
                    {
                        string peakErr;
                        exitCode = DetectAudioPeaksWithFfmpeg(inFile, outFile, prefix, out peakErr);
                        if (!string.IsNullOrEmpty(peakErr)) lastError = peakErr;
                    }
                    else if (fmt.Key == "v_auto_srt" || fmt.Key == "v_auto_burn_srt")
                    {
                        string wErr;
                        exitCode = GenerateWhisperSubtitles(inFile, outFile, fmt.Key == "v_auto_burn_srt", prefix, out wErr);
                        if (!string.IsNullOrEmpty(wErr)) lastError = wErr;
                    }
                    else if (fmt.Key == "i_twitch_emotes")
                    {
                        string emErr;
                        exitCode = GenerateTwitchEmotesNative(inFile, outDir, out emErr);
                        if (!string.IsNullOrEmpty(emErr)) lastError = emErr;
                    }
                    else if (fmt.Key == "i_favicon_pack")
                    {
                        string favErr;
                        exitCode = GenerateFaviconPackNative(inFile, outDir, out favErr);
                        if (!string.IsNullOrEmpty(favErr)) lastError = favErr;
                    }
                    else if (targetMb > 0)
                    {
                        string passErr;
                        exitCode = RunFfmpegTwoPassTargetSize(job, prefix, out passErr);
                        if (!string.IsNullOrEmpty(passErr)) lastError = passErr;
                    }
                    else
                    {
                        string args = ToolManager.BuildFfmpegArguments(job);
                        RunOnUi(delegate
                        {
                            AppendLog("> ffmpeg " + args);
                            _progressBar.Value = 0;
                            _progressBar.Indeterminate = (totalDur <= 0);
                            SetStatus(prefix + "Convertendo: " + Path.GetFileName(inFile), false);
                        });

                        string speedStr = "";
                        try
                        {
                            exitCode = RunToolProcess(ffmpegExe, args,
                                delegate(string line)
                                {
                                    if (line.StartsWith("speed="))
                                    {
                                        speedStr = line.Substring(6).Trim();
                                    }
                                    else if (line.StartsWith("out_time_us=") && totalDur > 0)
                                    {
                                        long us;
                                        if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                                        {
                                            double pct = Math.Min(99.5, (us / 1000000.0) / totalDur * 100.0);
                                            string spd = string.IsNullOrEmpty(speedStr) || speedStr == "N/A" ? "" : (" · " + speedStr);
                                            RunOnUi(delegate
                                            {
                                                _progressBar.Indeterminate = false;
                                                _progressBar.Value = pct;
                                                SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Convertendo {1:0.0}%{2} — {3}",
                                                    prefix, pct, spd, Path.GetFileName(inFile)), false);
                                            });
                                        }
                                    }
                                },
                                delegate(string line)
                                {
                                    if (!string.IsNullOrWhiteSpace(line)) lastError = line.Trim();
                                    RunOnUi(delegate { AppendLog(line); });
                                });
                        }
                        catch (Exception ex)
                        {
                            lastError = ex.Message;
                            RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                        }
                    }

                    if (exitCode == 0 && !_cancelRequested)
                    {
                        succeeded++;
                        if (!isNativeIconJob)
                        {
                            string sizeNote = FormatFileSavingsNote(inFile, outFile);
                            RunOnUi(delegate
                            {
                                AppendLog("Salvo: " + outFile + sizeNote);
                                if (!string.IsNullOrEmpty(sizeNote)) UpdateConvertOutputPreview("✓" + sizeNote);
                            });
                        }
                    }
                    else if (_cancelRequested)
                    {
                        try
                        {
                            if (!string.Equals(Path.GetFullPath(outFile), Path.GetFullPath(inFile), StringComparison.OrdinalIgnoreCase) && File.Exists(outFile))
                            {
                                File.Delete(outFile);
                            }
                        }
                        catch { }
                    }
                    else
                    {
                        failed++;
                    }
                }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Conversão cancelada após " + elapsedStr + ".", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(filesSnapshot.Count > 1
                            ? string.Format("Conversão concluída ({0} arquivos em {1})!", succeeded, elapsedStr)
                            : ("Conversão concluída em " + elapsedStr + "!"), false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastError) ? "Erro na conversão. Consulte os detalhes." : lastError, true);
                    }
                });
            });
        }
    }
}
