using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void FetchFormatsForUrl()
        {
            if (_isBusy) return;
            string url = _txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                ShowUrlError("Cole um link válido antes de listar os formatos.");
                return;
            }
            if (!EnsureToolsReadyOrPrompt(true, false, delegate { FetchFormatsForUrl(); })) return;

            BeginBusyState("LENDO", false, false);
            SetStatus("Consultando formatos disponíveis no yt-dlp...", false);

            string cookiesKey = GetSelectedOptionKey(_cmbCookies);
            string extraCookie = (!string.IsNullOrEmpty(cookiesKey) && cookiesKey != "none") ? ("--cookies-from-browser " + cookiesKey + " ") : "";
            string args = extraCookie + "--no-playlist --dump-single-json --no-warnings " + ToolManager.QuoteArg(url);
            AppendLog("> yt-dlp " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string stdout = "";
                string stderr = "";
                int exitCode = -1;
                try
                {
                    StringBuilder outSb = new StringBuilder();
                    StringBuilder errSb = new StringBuilder();
                    exitCode = RunToolProcess(ToolManager.GetYtDlpPath(), args,
                        delegate(string line) { outSb.AppendLine(line); },
                        delegate(string line) { errSb.AppendLine(line); });
                    stdout = outSb.ToString();
                    stderr = errSb.ToString();
                }
                catch (Exception ex) { stderr = ex.Message; }

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
                    {
                        if (!string.IsNullOrWhiteSpace(stderr)) AppendLog(stderr.Trim());
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Não foi possível listar formatos. Consulte os detalhes.", true);
                        return;
                    }

                    try
                    {
                        int count;
                        string title;
                        double durationSec;
                        List<QualityOption> streams = ParseYtDlpJsonFormats(stdout, out title, out count, out durationSec);
                        if (durationSec > 0)
                        {
                            _syncingDlTrim = true;
                            _dlTrimSlider.SetDuration(durationSec, true);
                            _syncingDlTrim = false;
                        }
                        ResetQualityPresets();
                        if (streams.Count > 0)
                        {
                            _cmbQuality.Items.Add(new QualityOption("── STREAMS DESTE LINK (" + streams.Count + ") ──", "", false, false, true));
                            foreach (QualityOption opt in streams) _cmbQuality.Items.Add(opt);
                            _loadedStreamsUrl = url;
                            string shortTitle = string.IsNullOrEmpty(title) ? "Link carregado" : title;
                            if (shortTitle.Length > 46) shortTitle = shortTitle.Substring(0, 46) + "...";
                            _header.SetBadge("PRONTO", BrandTheme.Success);
                            SetStatus(shortTitle + " · " + count + " streams carregados", false);
                            _cmbQuality.DroppedDown = true;
                        }
                        else
                        {
                            _header.SetBadge("PRONTO", BrandTheme.MutedForeground);
                            SetStatus("Nenhum stream extra listado para este link.", false);
                        }
                    }
                    catch (Exception ex)
                    {
                        AppendLog("Erro ao ler JSON: " + ex.Message);
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Erro ao interpretar os formatos retornados.", true);
                    }
                });
            });
        }

        private void StartDownload()
        {
            if (_isBusy) return;

            List<string> urls = new List<string>();
            if (_batchMode)
            {
                string[] lines = _txtBatchUrls.Text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string l in lines)
                {
                    string t = l.Trim();
                    if (!string.IsNullOrEmpty(t)) urls.Add(t);
                }
            }
            else
            {
                string single = _txtUrl.Text.Trim();
                if (!string.IsNullOrEmpty(single)) urls.Add(single);
            }

            if (urls.Count == 0)
            {
                ShowUrlError(_batchMode ? "Adicione pelo menos um link na fila." : "Cole um link antes de baixar.");
                return;
            }

            string folder = _txtFolder.Text.Trim();
            if (string.IsNullOrEmpty(folder)) { SetStatus("Escolha uma pasta de destino.", true); return; }
            try { if (!Directory.Exists(folder)) Directory.CreateDirectory(folder); }
            catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }

            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            bool isGallery = IsGalleryPreset(preset);
            bool isAria2 = IsAria2Preset(preset);
            string galleryConvertKey = (preset != null && (preset.Key == "img_webp" || preset.Key == "img_jpg" || preset.Key == "img_png"))
                ? ("i_" + preset.Key.Substring(4))
                : "";
            double dlTargetMb = (isGallery || isAria2 || (preset != null && preset.IsAudio)) ? 0 : ToolManager.ParseTargetSizeMb(_txtDlTargetMb.Text);

            if (isAria2)
            {
                if (!EnsureSingleToolReadyOrPrompt("aria2", delegate { StartDownload(); })) return;
            }
            else if (isGallery)
            {
                if (!EnsureToolsReadyOrPrompt(false, !string.IsNullOrEmpty(galleryConvertKey), false, true, delegate { StartDownload(); })) return;
            }
            else
            {
                if (!EnsureToolsReadyOrPrompt(true, true, delegate { StartDownload(); })) return;
            }

            SaveConfig();

            QualityOption quality = _cmbQuality.SelectedItem as QualityOption;
            bool allowPlaylist = _chkPlaylist.Checked;
            string trimStart = _txtDlTrimStart.Text.Trim();
            string trimEnd = _txtDlTrimEnd.Text.Trim();
            string subsKey = "none";
            if (_chipSubEmbed.IsActive) subsKey = _chipSubAuto.IsActive ? "embed_auto" : "embed";
            else if (_chipSubSrt.IsActive) subsKey = _chipSubAuto.IsActive ? "srt_auto" : "srt";
            string cookiesKey = GetSelectedOptionKey(_cmbCookies);
            string sbKey = _chipSbAll.IsActive ? "all" : (_chipSbSponsor.IsActive ? "sponsor" : "none");
            bool embedMeta = _chipEmbedMeta.IsActive;
            bool splitChap = _chipSplitChapters.IsActive;
            string rateLimit = _txtRateLimit.Text.Trim();
            string proxyUrl = _txtProxy.Text.Trim();
            string outTpl = _txtOutputTemplate.Text.Trim();

            BeginBusyState("BAIXANDO", true, true);
            SetStatus(urls.Count > 1 ? string.Format("Iniciando fila ({0} links)...", urls.Count) : "Iniciando download...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                int succeeded = 0;
                int failed = 0;
                string lastErrorLine = "";

                for (int i = 0; i < urls.Count && !_cancelRequested; i++)
                {
                    int idx = i + 1;
                    int total = urls.Count;
                    string prefix = total > 1 ? string.Format("[{0}/{1}] ", idx, total) : "";

                    YtDlpJobOptions job = new YtDlpJobOptions();
                    job.Url = urls[i];
                    job.Folder = folder;
                    job.Preset = preset;
                    job.Quality = quality;
                    job.AllowPlaylist = allowPlaylist;
                    job.TrimStart = trimStart;
                    job.TrimEnd = trimEnd;
                    job.SubtitlesKey = subsKey;
                    job.CookiesBrowser = cookiesKey;
                    job.SponsorBlockKey = sbKey;
                    job.EmbedThumbMeta = embedMeta;
                    job.SplitChapters = splitChap;
                    job.RateLimit = rateLimit;
                    job.ProxyUrl = proxyUrl;
                    job.OutputTemplate = outTpl;

                    string exeToRun = isAria2 ? ToolManager.GetAria2Path() : (isGallery ? ToolManager.GetGalleryDlPath() : ToolManager.GetYtDlpPath());
                    string args = isAria2 ? ToolManager.BuildAria2Arguments(job) : (isGallery ? ToolManager.BuildGalleryDlArguments(job) : ToolManager.BuildYtDlpArguments(job));
                    string toolTag = isAria2 ? "aria2c " : (isGallery ? "gallery-dl " : "yt-dlp ");
                    RunOnUi(delegate
                    {
                        AppendLog("> " + toolTag + args);
                        _progressBar.Indeterminate = true;
                        SetStatus(prefix + (isAria2 ? "Baixando em 16 conexões (aria2c)..." : (isGallery ? "Baixando imagens/galeria..." : "Iniciando download...")), false);
                    });

                    int exitCode = -1;
                    string downloadedFilePath = "";
                    List<string> galleryDownloadedImages = new List<string>();
                    try
                    {
                        exitCode = RunToolProcess(exeToRun, args,
                            delegate(string line)
                            {
                                if (isGallery && !string.IsNullOrEmpty(galleryConvertKey))
                                {
                                    string p = line.Trim().TrimStart('#', ' ');
                                    if (ToolManager.IsImageFile(p) && File.Exists(p) && !galleryDownloadedImages.Contains(p))
                                    {
                                        galleryDownloadedImages.Add(p);
                                    }
                                }
                                else if (!isGallery && dlTargetMb > 0)
                                {
                                    string found = TryExtractYtDlpOutputPath(line);
                                    if (!string.IsNullOrEmpty(found)) downloadedFilePath = found;
                                }
                                HandleDownloadLine(line, prefix);
                            },
                            delegate(string line)
                            {
                                if (line.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0) lastErrorLine = line;
                                HandleDownloadLine(line, prefix);
                            });
                    }
                    catch (Exception ex)
                    {
                        lastErrorLine = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                    }

                    if (exitCode == 0 && !_cancelRequested && isGallery && !string.IsNullOrEmpty(galleryConvertKey) && galleryDownloadedImages.Count > 0)
                    {
                        string extOut = galleryConvertKey.Substring(2);
                        ConvertFormatPreset imgFmt = new ConvertFormatPreset(galleryConvertKey, extOut.ToUpperInvariant(), extOut, false, false, false, false, true, false);
                        string ffmpegExe = ToolManager.GetFfmpegPath();
                        int convOk = 0;
                        for (int k = 0; k < galleryDownloadedImages.Count && !_cancelRequested; k++)
                        {
                            string srcImg = galleryDownloadedImages[k];
                            string dstImg = Path.ChangeExtension(srcImg, "." + extOut);
                            if (string.Equals(srcImg, dstImg, StringComparison.OrdinalIgnoreCase)) { convOk++; continue; }
                            FfmpegJobOptions imgJob = new FfmpegJobOptions();
                            imgJob.InputFile = srcImg;
                            imgJob.OutputFile = dstImg;
                            imgJob.Format = imgFmt;
                            imgJob.QualityKey = "balanced";
                            imgJob.ResolutionKey = "orig";
                            imgJob.RotationKey = "none";
                            if (RunToolProcess(ffmpegExe, ToolManager.BuildFfmpegArguments(imgJob), null, null) == 0 && File.Exists(dstImg))
                            {
                                convOk++;
                                try { File.Delete(srcImg); } catch { }
                            }
                            int cur = k + 1;
                            int tot = galleryDownloadedImages.Count;
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = false;
                                _progressBar.Value = Math.Min(99.0, cur * 100.0 / tot);
                                SetStatus(string.Format("{0}Convertendo imagens para {1} ({2}/{3})...", prefix, extOut.ToUpperInvariant(), cur, tot), false);
                            });
                        }
                        int doneCount = convOk;
                        RunOnUi(delegate { AppendLog(string.Format("✓ {0} {1} para {2}.", doneCount, doneCount == 1 ? "imagem convertida" : "imagens convertidas", extOut.ToUpperInvariant())); });
                    }

                    if (exitCode == 0 && !_cancelRequested && !isGallery && !isAria2 && dlTargetMb > 0 && !string.IsNullOrEmpty(downloadedFilePath) && File.Exists(downloadedFilePath))
                    {
                        FileInfo dlFi = new FileInfo(downloadedFilePath);
                        if (dlFi.Length > (long)(dlTargetMb * 1048576.0))
                        {
                            string targetOut = ToolManager.BuildUniqueOutputPath(downloadedFilePath, folder, "mp4");
                            FfmpegJobOptions cJob = new FfmpegJobOptions();
                            cJob.InputFile = downloadedFilePath;
                            cJob.OutputFile = targetOut;
                            cJob.TargetSizeMb = dlTargetMb;
                            cJob.AudioModeKey = "keep";
                            cJob.RotationKey = "none";
                            cJob.ResolutionKey = "orig";
                            cJob.FpsKey = "orig";
                            string compErr;
                            int cExit = RunFfmpegTwoPassTargetSize(cJob, prefix, out compErr);
                            if (cExit == 0 && !_cancelRequested)
                            {
                                string note = FormatFileSavingsNote(downloadedFilePath, targetOut);
                                RunOnUi(delegate { AppendLog("Salvo (alvo " + dlTargetMb.ToString("0.#", CultureInfo.InvariantCulture) + " MB): " + targetOut + note); });
                            }
                            else if (cExit != 0 && !_cancelRequested)
                            {
                                exitCode = cExit;
                                if (!string.IsNullOrEmpty(compErr)) lastErrorLine = compErr;
                            }
                        }
                    }

                    if (exitCode == 0) succeeded++;
                    else if (!_cancelRequested) failed++;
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
                        SetStatus("Download cancelado após " + elapsedStr + ".", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(urls.Count > 1
                            ? string.Format("Fila concluída ({0} baixados em {1})!", succeeded, elapsedStr)
                            : ("Download concluído em " + elapsedStr + "!"), false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        string msg = urls.Count > 1
                            ? string.Format("Concluído com erros: {0} OK, {1} falhas ({2}). Consulte os detalhes.", succeeded, failed, elapsedStr)
                            : (string.IsNullOrEmpty(lastErrorLine) ? "Erro no download. Consulte os detalhes." : lastErrorLine);
                        SetStatus(msg, true);
                    }
                });
            });
        }

        private static string TryExtractYtDlpOutputPath(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return "";
            Match mMerge = Regex.Match(line, @"\[Merger\]\s+Merging formats into\s+""([^""]+)""");
            if (mMerge.Success) return mMerge.Groups[1].Value.Trim();
            Match mRemux = Regex.Match(line, @"\[VideoRemuxer\]\s+(?:Remuxing video from .+? to|Not remuxing media file)\s+""([^""]+)""");
            if (mRemux.Success) return mRemux.Groups[1].Value.Trim();
            Match mDest = Regex.Match(line, @"\[(?:download|ExtractAudio)\]\s+Destination:\s+(.+)$");
            if (mDest.Success) return mDest.Groups[1].Value.Trim();
            Match mAlready = Regex.Match(line, @"\[download\]\s+(.+?)\s+has already been downloaded");
            if (mAlready.Success) return mAlready.Groups[1].Value.Trim();
            return "";
        }

        private void HandleDownloadLine(string line, string prefix)
        {
            RunOnUi(delegate
            {
                AppendLog(line);
                Match m = ProgressRegex.Match(line);
                if (m.Success)
                {
                    double pct;
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = pct;
                        SetStatus(string.Format("{0}Baixando {1:0.0}% · {2}", prefix, pct, m.Groups[2].Value.Trim()), false);
                        return;
                    }
                }
                Match mAria = Regex.Match(line, @"\((\d+)%\)\s+CN:(\d+)\s+DL:([^\s\]]+)");
                if (mAria.Success)
                {
                    double pct;
                    if (double.TryParse(mAria.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(100, Math.Max(0, pct));
                        SetStatus(string.Format("{0}aria2c {1}% · {2} conexões · {3}/s", prefix, mAria.Groups[1].Value, mAria.Groups[2].Value, mAria.Groups[3].Value), false);
                        return;
                    }
                }
                if (line.StartsWith("[ExtractAudio]") || line.StartsWith("[Merger]") || line.StartsWith("[VideoRemuxer]") || line.StartsWith("[VideoConvertor]") || line.StartsWith("[EmbedThumbnail]") || line.StartsWith("[SplitChapters]"))
                {
                    _progressBar.Indeterminate = true;
                    _header.SetBadge("CONVERTENDO", BrandTheme.Accent);
                    SetStatus(prefix + "Processando / finalizando arquivo...", false);
                }
                else if (line.StartsWith("[download] Destination:"))
                {
                    string file = Path.GetFileName(line.Substring("[download] Destination:".Length).Trim());
                    SetStatus(prefix + "Baixando: " + file, false);
                }
            });
        }

        private List<QualityOption> ParseYtDlpJsonFormats(string json, out string title, out int totalCount, out double durationSec)
        {
            title = "";
            totalCount = 0;
            durationSec = 0;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
            List<QualityOption> result = new List<QualityOption>();
            if (root == null) return result;

            title = GetDictString(root, "title");
            durationSec = GetDictDouble(root, "duration");
            object[] formatsObj = root.ContainsKey("formats") ? root["formats"] as object[] : null;
            if (formatsObj == null) return result;

            List<StreamEntry> videos = new List<StreamEntry>();
            List<StreamEntry> audios = new List<StreamEntry>();

            foreach (object item in formatsObj)
            {
                Dictionary<string, object> f = item as Dictionary<string, object>;
                if (f == null) continue;
                string id = GetDictString(f, "format_id");
                string ext = GetDictString(f, "ext");
                string vcodec = GetDictString(f, "vcodec");
                string acodec = GetDictString(f, "acodec");
                if (string.IsNullOrEmpty(id) || ext == "mhtml" || id.StartsWith("sb")) continue;

                bool hasVideo = !string.IsNullOrEmpty(vcodec) && vcodec != "none";
                bool hasAudio = !string.IsNullOrEmpty(acodec) && acodec != "none";
                if (!hasVideo && !hasAudio) continue;

                int height = GetDictInt(f, "height");
                double fps = GetDictDouble(f, "fps");
                double tbr = GetDictDouble(f, "tbr");
                double abr = GetDictDouble(f, "abr");
                long size = GetDictLong(f, "filesize");
                if (size <= 0) size = GetDictLong(f, "filesize_approx");
                string note = GetDictString(f, "format_note");

                StreamEntry entry = new StreamEntry();
                entry.Height = height;
                entry.Fps = fps;
                entry.Bitrate = hasVideo ? tbr : (abr > 0 ? abr : tbr);

                if (hasVideo)
                {
                    string res = height > 0 ? (height + "p" + (fps >= 48 ? ((int)Math.Round(fps)).ToString() : "")) : (!string.IsNullOrEmpty(note) ? note : "Vídeo");
                    string audioTag = hasAudio ? "V+A" : "Vídeo (+áudio)";
                    string sizeText = size > 0 ? " · " + ToolManager.FormatBytesReadable(size) : "";
                    entry.Label = string.Format("[{0}] {1} · {2} · {3} · {4}{5}", id, res, ext, ShortCodec(vcodec), audioTag, sizeText);
                    entry.Selector = hasAudio ? id : (id + "+ba/" + id);
                    videos.Add(entry);
                }
                else
                {
                    string brText = entry.Bitrate > 0 ? ((int)Math.Round(entry.Bitrate) + "k") : "";
                    string sizeText = size > 0 ? " · " + ToolManager.FormatBytesReadable(size) : "";
                    string parts = string.IsNullOrEmpty(brText) ? ShortCodec(acodec) : (ShortCodec(acodec) + " · " + brText);
                    entry.Label = string.Format("[{0}] Áudio · {1} · {2}{3}", id, ext, parts, sizeText);
                    entry.Selector = id;
                    audios.Add(entry);
                }
            }

            videos.Sort(delegate(StreamEntry a, StreamEntry b)
            {
                int c = b.Height.CompareTo(a.Height);
                if (c != 0) return c;
                c = b.Fps.CompareTo(a.Fps);
                if (c != 0) return c;
                return b.Bitrate.CompareTo(a.Bitrate);
            });
            audios.Sort(delegate(StreamEntry a, StreamEntry b) { return b.Bitrate.CompareTo(a.Bitrate); });

            foreach (StreamEntry v in videos) result.Add(new QualityOption(v.Label, v.Selector, true, false, false));
            foreach (StreamEntry a in audios) result.Add(new QualityOption(a.Label, a.Selector, true, true, false));
            totalCount = result.Count;
            return result;
        }

        private class StreamEntry
        {
            public string Label;
            public string Selector;
            public int Height;
            public double Fps;
            public double Bitrate;
        }

        private static string ShortCodec(string codec)
        {
            if (string.IsNullOrEmpty(codec)) return "";
            int dot = codec.IndexOf('.');
            return dot > 0 ? codec.Substring(0, dot) : codec;
        }
    }
}
