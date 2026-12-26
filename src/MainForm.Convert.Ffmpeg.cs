using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private int RunFfmpegTwoPassTargetSize(FfmpegJobOptions job, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            double totalDur = ToolManager.ProbeDurationSeconds(job.InputFile);
            double sSec = ToolManager.ParseTimecodeSeconds(job.TrimStart);
            double eSec = ToolManager.ParseTimecodeSeconds(job.TrimEnd);
            if (sSec >= 0 && eSec > sSec) totalDur = eSec - sSec;
            else if (sSec > 0 && totalDur > sSec) totalDur -= sSec;
            else if (eSec > 0 && (totalDur <= 0 || eSec < totalDur)) totalDur = eSec;
            if (totalDur <= 0) totalDur = 30.0;

            string passPrefix = Path.Combine(Path.GetTempPath(), "sato_2pass_" + Guid.NewGuid().ToString("N"));
            int exitCode = -1;
            try
            {
                for (int pass = 1; pass <= 2 && !_cancelRequested; pass++)
                {
                    int curPass = pass;
                    string passArgs = ToolManager.BuildFfmpegTargetSizePassArgs(job, totalDur, curPass, passPrefix);
                    RunOnUi(delegate
                    {
                        AppendLog(string.Format("> ffmpeg (pass {0}/2 · alvo {1:0.#} MB) {2}", curPass, job.TargetSizeMb, passArgs));
                        _progressBar.Indeterminate = false;
                        SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Ajustando para {1:0.#} MB (etapa {2}/2)...", prefix, job.TargetSizeMb, curPass), false);
                    });

                    string errCapture = "";
                    exitCode = RunToolProcess(ffmpegExe, passArgs,
                        delegate(string line)
                        {
                            if (line.StartsWith("out_time_us="))
                            {
                                long us;
                                if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                                {
                                    double basePct = (curPass == 1) ? 0.0 : 50.0;
                                    double pct = Math.Min(99.5, basePct + ((us / 1000000.0) / totalDur * 50.0));
                                    RunOnUi(delegate
                                    {
                                        _progressBar.Indeterminate = false;
                                        _progressBar.Value = pct;
                                        SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Alvo {1:0.#} MB · etapa {2}/2 ({3:0.0}%)",
                                            prefix, job.TargetSizeMb, curPass, pct), false);
                                    });
                                }
                            }
                        },
                        delegate(string line)
                        {
                            if (!string.IsNullOrWhiteSpace(line)) errCapture = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });

                    if (!string.IsNullOrEmpty(errCapture)) lastError = errCapture;
                    if (exitCode != 0) break;
                }
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                exitCode = -1;
            }
            finally
            {
                try
                {
                    foreach (string f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(passPrefix) + "*"))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
                catch { }
            }
            return exitCode;
        }

        private int CutSilenceWithFfmpeg(string inFile, string outFile, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            double totalDur = ToolManager.ProbeDurationSeconds(inFile);
            if (totalDur <= 0.5) { lastError = "Não foi possível detectar a duração do vídeo."; return -1; }

            RunOnUi(delegate
            {
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Detectando silêncios no áudio...", false);
                AppendLog("> ffmpeg silencedetect (-32dB / 0.6s) em " + Path.GetFileName(inFile));
            });

            List<double> silStarts = new List<double>();
            List<double> silEnds = new List<double>();
            Regex rxStart = new Regex(@"silence_start:\s*([0-9.]+)", RegexOptions.IgnoreCase);
            Regex rxEnd = new Regex(@"silence_end:\s*([0-9.]+)", RegexOptions.IgnoreCase);

            int detectExit = RunToolProcess(ffmpegExe,
                "-hide_banner -i " + ToolManager.QuoteArg(inFile) + " -af silencedetect=noise=-32dB:d=0.6 -f null NUL",
                null,
                delegate(string line)
                {
                    Match ms = rxStart.Match(line);
                    double v;
                    if (ms.Success && double.TryParse(ms.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) silStarts.Add(v);
                    Match me = rxEnd.Match(line);
                    if (me.Success && double.TryParse(me.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) silEnds.Add(v);
                });

            if (_cancelRequested) return -1;
            if (detectExit != 0 || silStarts.Count == 0)
            {
                lastError = (silStarts.Count == 0) ? "Nenhum trecho de silêncio detectado neste arquivo." : "Falha ao analisar áudio.";
                return -1;
            }

            List<string> betweenExprs = new List<string>();
            double cursor = 0.0;
            double keptSec = 0.0;
            double pad = 0.12;
            for (int i = 0; i < silStarts.Count; i++)
            {
                double sStart = Math.Min(totalDur, silStarts[i] + pad);
                double sEnd = (i < silEnds.Count) ? Math.Max(0.0, silEnds[i] - pad) : totalDur;
                if (sStart > cursor + 0.05)
                {
                    betweenExprs.Add(string.Format(CultureInfo.InvariantCulture, "between(t,{0:0.###},{1:0.###})", cursor, sStart));
                    keptSec += (sStart - cursor);
                }
                if (sEnd > cursor) cursor = sEnd;
            }
            if (totalDur > cursor + 0.05)
            {
                betweenExprs.Add(string.Format(CultureInfo.InvariantCulture, "between(t,{0:0.###},{1:0.###})", cursor, totalDur));
                keptSec += (totalDur - cursor);
            }
            if (betweenExprs.Count == 0) { lastError = "O vídeo inteiro parece estar em silêncio."; return -1; }

            double removedSec = Math.Max(0.0, totalDur - keptSec);
            string sel = string.Join("+", betweenExprs.ToArray());
            string filterScriptPath = Path.Combine(Path.GetTempPath(), "sato_sil_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string fc = "[0:v]select='" + sel + "',setpts=N/FRAME_RATE/TB[v];[0:a]aselect='" + sel + "',asetpts=N/SR/TB[a]";
                File.WriteAllText(filterScriptPath, fc, new UTF8Encoding(false));
                string cutArgs = "-y -hide_banner -loglevel error -progress pipe:1 -nostats -i " + ToolManager.QuoteArg(inFile)
                    + " -filter_complex_script " + ToolManager.QuoteArg(filterScriptPath)
                    + " -map \"[v]\" -map \"[a]\" -c:v libx264 -preset medium -crf 21 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart "
                    + ToolManager.QuoteArg(outFile);

                RunOnUi(delegate
                {
                    AppendLog(string.Format(CultureInfo.InvariantCulture, "✓ {0} pausas encontradas (~{1:0.0}s removidos). Exportando...", silStarts.Count, removedSec));
                    SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Cortando {1:0.0}s de silêncio...", prefix, removedSec), false);
                });

                string errLine = "";
                int ec = RunToolProcess(ffmpegExe, cutArgs,
                    delegate(string line)
                    {
                        if (line.StartsWith("out_time_us=") && keptSec > 0)
                        {
                            long us;
                            if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                            {
                                double pct = Math.Min(99.5, (us / 1000000.0) / keptSec * 100.0);
                                RunOnUi(delegate
                                {
                                    _progressBar.Indeterminate = false;
                                    _progressBar.Value = pct;
                                    SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Cortando silêncios {1:0.0}%", prefix, pct), false);
                                });
                            }
                        }
                    },
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line)) errLine = line.Trim();
                        RunOnUi(delegate { AppendLog(line); });
                    });
                if (!string.IsNullOrEmpty(errLine)) lastError = errLine;
                return ec;
            }
            finally
            {
                try { if (File.Exists(filterScriptPath)) File.Delete(filterScriptPath); } catch { }
            }
        }

        private int MixObsAudioTracksWithFfmpeg(string inFile, string outFile, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            string ffprobeExe = ToolManager.GetFfprobePath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            int audioCount = 1;
            if (!string.IsNullOrEmpty(ffprobeExe))
            {
                try
                {
                    ProcessStartInfo psi = CreateToolStartInfo(ffprobeExe, "-v error -select_streams a -show_entries stream=index -of csv=p=0 " + ToolManager.QuoteArg(inFile));
                    using (Process p = Process.Start(psi))
                    {
                        string raw = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(4000);
                        string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length > 0) audioCount = lines.Length;
                    }
                }
                catch { }
            }

            string args;
            if (audioCount <= 1)
            {
                args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) + " -c:v copy -c:a aac -b:a 192k -movflags +faststart " + ToolManager.QuoteArg(outFile);
            }
            else
            {
                StringBuilder pads = new StringBuilder();
                for (int i = 0; i < audioCount; i++) pads.AppendFormat("[0:a:{0}]", i);
                string fc = pads.ToString() + "amix=inputs=" + audioCount + ":duration=longest:normalize=0[aout]";
                args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -filter_complex " + ToolManager.QuoteArg(fc) +
                    " -map 0:v:0 -map \"[aout]\" -c:v copy -c:a aac -b:a 192k -movflags +faststart " + ToolManager.QuoteArg(outFile);
            }

            RunOnUi(delegate
            {
                string trackWord = audioCount == 1 ? "trilha" : "trilhas";
                AppendLog("> Mixando " + audioCount + " " + trackWord + " de áudio: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Mixando " + audioCount + " " + trackWord + " de áudio...", false);
            });

            string capturedErr = "";
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
            err = capturedErr;
            return ec;
        }

        private int ConcatVideosWithFfmpeg(List<string> files, string outFile, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            string listPath = Path.Combine(Path.GetTempPath(), "sato_concat_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < files.Count; i++)
                {
                    sb.AppendLine("file '" + files[i].Replace("\\", "/").Replace("'", "'\\''") + "'");
                }
                File.WriteAllText(listPath, sb.ToString(), new UTF8Encoding(false));

                string copyArgs = "-y -hide_banner -loglevel error -f concat -safe 0 -i " + ToolManager.QuoteArg(listPath) +
                    " -c copy -movflags +faststart " + ToolManager.QuoteArg(outFile);
                RunOnUi(delegate
                {
                    AppendLog("> Juntando " + files.Count + " vídeos (remux): ffmpeg " + copyArgs);
                    _progressBar.Indeterminate = true;
                    SetStatus("Juntando " + files.Count + " clipes em compilado...", false);
                });

                string capturedErr = "";
                int ec = RunToolProcess(ffmpegExe, copyArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                if (_cancelRequested) return ec;
                if (ec == 0 && File.Exists(outFile) && new FileInfo(outFile).Length > 0) return 0;

                // Fallback: re-encode if codecs/resolutions differ
                StringBuilder fc = new StringBuilder();
                StringBuilder inputs = new StringBuilder();
                for (int i = 0; i < files.Count; i++)
                {
                    inputs.Append("-i ").Append(ToolManager.QuoteArg(files[i])).Append(' ');
                    fc.AppendFormat("[{0}:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2:black,setsar=1[v{0}];", i);
                }
                for (int i = 0; i < files.Count; i++) fc.AppendFormat("[v{0}][{0}:a]", i);
                fc.AppendFormat("concat=n={0}:v=1:a=1[vout][aout]", files.Count);

                string encArgs = "-y -hide_banner -loglevel error " + inputs.ToString() +
                    "-filter_complex " + ToolManager.QuoteArg(fc.ToString()) +
                    " -map \"[vout]\" -map \"[aout]\" -c:v libx264 -preset medium -crf 22 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart " +
                    ToolManager.QuoteArg(outFile);
                RunOnUi(delegate { AppendLog("> Resoluções diferentes — recodificando compilado..."); });
                ec = RunToolProcess(ffmpegExe, encArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                err = capturedErr;
                return ec;
            }
            finally
            {
                try { if (File.Exists(listPath)) File.Delete(listPath); } catch { }
            }
        }

        private int ExtractThumbnailGridWithFfmpeg(string inFile, string outFile, double totalDur, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            double dur = totalDur > 2.0 ? totalDur : 9.0;
            double fps = 9.0 / dur;
            string vf = string.Format(CultureInfo.InvariantCulture, "fps={0:0.####},scale=640:-1,tile=3x3", fps);
            string args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                " -frames:v 1 -vf " + ToolManager.QuoteArg(vf) + " " + ToolManager.QuoteArg(outFile);

            RunOnUi(delegate
            {
                AppendLog("> Gerando grade 3x3 de capas: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Extraindo grade 3x3 de thumbnails...", false);
            });
            string capturedErr = "";
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
            err = capturedErr;
            return ec;
        }

        private int DetectAudioPeaksWithFfmpeg(string inFile, string outFile, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            string args = "-hide_banner -nostats -i " + ToolManager.QuoteArg(inFile) + " -vn -af ebur128=peak=true -f null NUL";
            RunOnUi(delegate
            {
                AppendLog("> Analisando picos de áudio: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Analisando picos de áudio (gritos / hype)...", false);
            });

            List<KeyValuePair<double, double>> samples = new List<KeyValuePair<double, double>>();
            Regex rx = new Regex(@"t:\s*([0-9]+(?:\.[0-9]+)?)\s+TARGET:[^\r\n]*?M:\s*(-?[0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase);
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string line)
            {
                Match m = rx.Match(line ?? "");
                if (m.Success)
                {
                    double tSec, lufs;
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out tSec) &&
                        double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lufs) &&
                        lufs > -60.0)
                    {
                        samples.Add(new KeyValuePair<double, double>(tSec, lufs));
                    }
                }
            });

            if (samples.Count == 0)
            {
                err = "Não foi possível detectar picos de áudio neste arquivo.";
                return ec != 0 ? ec : -1;
            }

            samples.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return b.Value.CompareTo(a.Value); });
            List<KeyValuePair<double, double>> peaks = new List<KeyValuePair<double, double>>();
            for (int i = 0; i < samples.Count && peaks.Count < 15; i++)
            {
                bool tooClose = false;
                for (int j = 0; j < peaks.Count; j++)
                {
                    if (Math.Abs(peaks[j].Key - samples[i].Key) < 12.0) { tooClose = true; break; }
                }
                if (!tooClose) peaks.Add(samples[i]);
            }
            peaks.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return a.Key.CompareTo(b.Key); });

            StringBuilder report = new StringBuilder();
            report.AppendLine("Picos de áudio detectados — " + Path.GetFileName(inFile));
            report.AppendLine("============================================================");
            for (int i = 0; i < peaks.Count; i++)
            {
                string tc = RangeTrimSlider.FormatTimecode(peaks[i].Key);
                string line = string.Format(CultureInfo.InvariantCulture, "{0:00}.  {1}   ({2:0.0} LUFS)", i + 1, tc, peaks[i].Value);
                report.AppendLine(line);
                string logLine = line;
                RunOnUi(delegate { AppendLog("★ Pico " + logLine); });
            }
            File.WriteAllText(outFile, report.ToString(), new UTF8Encoding(false));
            return 0;
        }

        private int GenerateWhisperSubtitles(string inFile, string outFile, bool burnToVideo, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            string whisperExe = ToolManager.GetWhisperExePath();
            string modelPath = ToolManager.GetWhisperModelPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }
            if (string.IsNullOrEmpty(whisperExe) || string.IsNullOrEmpty(modelPath)) { err = "whisper.cpp não encontrado."; return -1; }

            string tmpDir = Path.Combine(Path.GetTempPath(), "sato_whisper_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            string tmpWav = Path.Combine(tmpDir, "audio16k.wav");
            string srtBase = burnToVideo ? Path.Combine(tmpDir, "subs") : Path.Combine(Path.GetDirectoryName(outFile), Path.GetFileNameWithoutExtension(outFile));
            string srtPath = srtBase + ".srt";

            try
            {
                RunOnUi(delegate
                {
                    _progressBar.Indeterminate = true;
                    SetStatus(prefix + "Extraindo áudio para legenda IA...", false);
                });
                string wavArgs = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -vn -acodec pcm_s16le -ar 16000 -ac 1 " + ToolManager.QuoteArg(tmpWav);
                string capturedErr = "";
                int ec = RunToolProcess(ffmpegExe, wavArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                if (ec != 0 || !File.Exists(tmpWav)) { err = string.IsNullOrEmpty(capturedErr) ? "Falha ao preparar áudio 16kHz." : capturedErr; return ec != 0 ? ec : -1; }

                RunOnUi(delegate
                {
                    SetStatus(prefix + "Transcrevendo fala (PT-BR) com whisper.cpp...", false);
                    AppendLog("> whisper-cli -m " + Path.GetFileName(modelPath) + " -l pt -osrt");
                });
                string wArgs = "-m " + ToolManager.QuoteArg(modelPath) + " -l pt -osrt -of " + ToolManager.QuoteArg(srtBase) + " -f " + ToolManager.QuoteArg(tmpWav);
                ec = RunToolProcess(whisperExe, wArgs,
                    delegate(string line) { if (!string.IsNullOrWhiteSpace(line)) RunOnUi(delegate { AppendLog(line); }); },
                    delegate(string line) { if (!string.IsNullOrWhiteSpace(line)) capturedErr = line.Trim(); });
                if (ec != 0 || !File.Exists(srtPath)) { err = string.IsNullOrEmpty(capturedErr) ? "Falha ao gerar legenda .SRT." : capturedErr; return ec != 0 ? ec : -1; }

                if (!burnToVideo) return 0;

                RunOnUi(delegate { SetStatus(prefix + "Queimando legenda no vídeo MP4...", false); });
                string escapedSrt = srtPath.Replace("\\", "/").Replace(":", "\\:").Replace("'", "\\'");
                string burnArgs = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -vf " + ToolManager.QuoteArg("subtitles='" + escapedSrt + "'") +
                    " -c:v libx264 -preset medium -crf 22 -pix_fmt yuv420p -c:a copy -movflags +faststart " + ToolManager.QuoteArg(outFile);
                ec = RunToolProcess(ffmpegExe, burnArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                err = capturedErr;
                return ec;
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }
    }
}
