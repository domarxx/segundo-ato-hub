using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    static partial class ToolManager
    {
        public static string BuildRealEsrganArguments(string inputFile, string outputFile, int scale)
        {
            int s = (scale == 2) ? 2 : 4;
            return "-i " + QuoteArg(inputFile) + " -o " + QuoteArg(outputFile) + " -s " + s + " -n realesrgan-x4plus";
        }

        public static bool IsAudioFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".mp3" || ext == ".wav" || ext == ".flac" || ext == ".m4a"
                || ext == ".ogg" || ext == ".opus" || ext == ".aac" || ext == ".wma" || ext == ".aiff";
        }

        public static string FormatFfprobeCompactHeader(string json, string filePath)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return "";

                List<string> parts = new List<string>();
                object[] streams = root.ContainsKey("streams") ? root["streams"] as object[] : null;
                bool hasVideo = false;
                if (streams != null)
                {
                    foreach (object obj in streams)
                    {
                        Dictionary<string, object> st = obj as Dictionary<string, object>;
                        if (st == null || !st.ContainsKey("codec_type")) continue;
                        string type = Convert.ToString(st["codec_type"]);
                        string codec = st.ContainsKey("codec_name") ? Convert.ToString(st["codec_name"]).ToUpperInvariant() : "";
                        if (type == "video" && !hasVideo)
                        {
                            hasVideo = true;
                            if (!string.IsNullOrEmpty(codec)) parts.Add(codec);
                            if (st.ContainsKey("width") && st.ContainsKey("height"))
                                parts.Add(Convert.ToString(st["width"]) + "×" + Convert.ToString(st["height"]));
                            if (!IsImageFile(filePath) && st.ContainsKey("avg_frame_rate"))
                            {
                                string fps = FormatFractionFps(Convert.ToString(st["avg_frame_rate"]));
                                if (!string.IsNullOrEmpty(fps)) parts.Add(fps.ToUpperInvariant());
                            }
                        }
                        else if (type == "audio" && !hasVideo)
                        {
                            if (!string.IsNullOrEmpty(codec)) parts.Add(codec);
                            if (st.ContainsKey("sample_rate"))
                            {
                                double sr;
                                if (double.TryParse(Convert.ToString(st["sample_rate"]), NumberStyles.Any, CultureInfo.InvariantCulture, out sr) && sr > 0)
                                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.#}KHZ", sr / 1000.0));
                            }
                        }
                    }
                }

                Dictionary<string, object> fmt = root.ContainsKey("format") ? root["format"] as Dictionary<string, object> : null;
                if (fmt != null)
                {
                    long sz;
                    if (fmt.ContainsKey("size") && fmt["size"] != null && long.TryParse(fmt["size"].ToString(), out sz) && sz > 0)
                        parts.Add(FormatBytesReadable(sz).ToUpperInvariant());
                    double dur;
                    if (!IsImageFile(filePath) && fmt.ContainsKey("duration") && fmt["duration"] != null
                        && double.TryParse(fmt["duration"].ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out dur) && dur > 0.5)
                        parts.Add(FormatElapsedDuration(TimeSpan.FromSeconds(dur)).ToUpperInvariant());
                }
                return string.Join(" · ", parts.ToArray());
            }
            catch { return ""; }
        }

        public static string FormatFfprobeInspection(string json, string filePath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("--- INSPEÇÃO TÉCNICA (ffprobe) ---");
            sb.AppendLine("Arquivo: " + Path.GetFileName(filePath));
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return sb.ToString() + "Não foi possível ler os metadados.";

                Dictionary<string, object> fmt = root.ContainsKey("format") ? root["format"] as Dictionary<string, object> : null;
                if (fmt != null)
                {
                    long sz;
                    if (fmt.ContainsKey("size") && fmt["size"] != null && long.TryParse(fmt["size"].ToString(), out sz))
                        sb.AppendLine("Tamanho: " + FormatBytesReadable(sz));
                    double dur;
                    if (fmt.ContainsKey("duration") && fmt["duration"] != null && double.TryParse(fmt["duration"].ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out dur) && dur > 0)
                        sb.AppendLine("Duração: " + FormatElapsedDuration(TimeSpan.FromSeconds(dur)));
                    long br;
                    if (fmt.ContainsKey("bit_rate") && fmt["bit_rate"] != null && long.TryParse(fmt["bit_rate"].ToString(), out br) && br > 0)
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Bitrate geral: {0:0.0} Mbps", br / 1000000.0));
                }

                object[] streams = root.ContainsKey("streams") ? root["streams"] as object[] : null;
                if (streams != null)
                {
                    foreach (object obj in streams)
                    {
                        Dictionary<string, object> st = obj as Dictionary<string, object>;
                        if (st == null || !st.ContainsKey("codec_type")) continue;
                        string type = Convert.ToString(st["codec_type"]);
                        string codec = st.ContainsKey("codec_name") ? Convert.ToString(st["codec_name"]).ToUpperInvariant() : "?";
                        if (type == "video")
                        {
                            string w = st.ContainsKey("width") ? Convert.ToString(st["width"]) : "?";
                            string h = st.ContainsKey("height") ? Convert.ToString(st["height"]) : "?";
                            string fps = st.ContainsKey("avg_frame_rate") ? FormatFractionFps(Convert.ToString(st["avg_frame_rate"])) : "";
                            string pix = st.ContainsKey("pix_fmt") ? Convert.ToString(st["pix_fmt"]) : "";
                            string cs = st.ContainsKey("color_space") ? Convert.ToString(st["color_space"]) : "";
                            string extra = (!string.IsNullOrEmpty(fps) ? (" · " + fps) : "")
                                + (!string.IsNullOrEmpty(pix) ? (" · " + pix) : "")
                                + (!string.IsNullOrEmpty(cs) ? (" · " + cs) : "");
                            sb.AppendLine(string.Format("Vídeo: {0} · {1}x{2}{3}", codec, w, h, extra));
                        }
                        else if (type == "audio")
                        {
                            string sr = st.ContainsKey("sample_rate") ? (Convert.ToString(st["sample_rate"]) + " Hz") : "";
                            string ch = st.ContainsKey("channels") ? (Convert.ToString(st["channels"]) + " ch") : "";
                            sb.AppendLine(string.Format("Áudio: {0} · {1} · {2}", codec, ch, sr));
                        }
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine("Erro ao ler JSON: " + ex.Message); }
            return sb.ToString().TrimEnd();
        }

        private static string FormatFractionFps(string frac)
        {
            if (string.IsNullOrEmpty(frac) || frac == "0/0") return "";
            string[] p = frac.Split('/');
            double num, den;
            if (p.Length == 2 && double.TryParse(p[0], NumberStyles.Any, CultureInfo.InvariantCulture, out num)
                && double.TryParse(p[1], NumberStyles.Any, CultureInfo.InvariantCulture, out den) && den > 0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:0.##} fps", num / den);
            }
            return frac;
        }

        public static double ParseTargetSizeMb(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string s = raw.Trim().ToUpperInvariant().Replace("MB", "").Replace("M", "").Replace(",", ".").Trim();
            double val;
            if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out val) && val > 0.5 && val <= 100000.0)
            {
                return val;
            }
            return 0;
        }

        public static bool IsImageFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".webp"
                || ext == ".bmp" || ext == ".tif" || ext == ".tiff" || ext == ".avif";
        }

        public static bool IsImageOrCbzFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            return IsImageFile(path) || path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase);
        }

        public static double ProbeDurationSeconds(string inputFile)
        {
            string ffprobe = GetFfprobePath();
            if (string.IsNullOrEmpty(ffprobe)) return 0;

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(ffprobe,
                    "-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 " + QuoteArg(inputFile));
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string outStr = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(5000);
                    double dur;
                    if (double.TryParse(outStr, NumberStyles.Any, CultureInfo.InvariantCulture, out dur) && dur > 0)
                    {
                        return dur;
                    }
                }
            }
            catch { }
            return 0;
        }

        public static double ParseTimecodeSeconds(string tc)
        {
            if (string.IsNullOrWhiteSpace(tc)) return -1;
            string s = tc.Trim();
            string[] parts = s.Split(':');
            try
            {
                if (parts.Length == 1)
                {
                    double sec;
                    if (double.TryParse(parts[0], NumberStyles.Any, CultureInfo.InvariantCulture, out sec) && sec >= 0) return sec;
                }
                else if (parts.Length == 2)
                {
                    double m = double.Parse(parts[0], CultureInfo.InvariantCulture);
                    double sec = double.Parse(parts[1], CultureInfo.InvariantCulture);
                    return (m * 60.0) + sec;
                }
                else if (parts.Length == 3)
                {
                    double h = double.Parse(parts[0], CultureInfo.InvariantCulture);
                    double m = double.Parse(parts[1], CultureInfo.InvariantCulture);
                    double sec = double.Parse(parts[2], CultureInfo.InvariantCulture);
                    return (h * 3600.0) + (m * 60.0) + sec;
                }
            }
            catch { }
            return -1;
        }

        public static string BuildFfmpegArguments(FfmpegJobOptions o)
        {
            List<string> args = new List<string>();
            args.Add("-y");
            args.Add("-hide_banner");
            args.Add("-loglevel error");
            args.Add("-progress pipe:1");
            args.Add("-nostats");

            string start = (o.TrimStart ?? "").Trim();
            string end = (o.TrimEnd ?? "").Trim();

            // Place -ss before -i for fast seek when possible
            if (!string.IsNullOrEmpty(start))
            {
                args.Add("-ss");
                args.Add(QuoteArg(start));
            }
            if (!string.IsNullOrEmpty(end))
            {
                args.Add("-to");
                args.Add(QuoteArg(end));
            }

            args.Add("-i");
            args.Add(QuoteArg(o.InputFile));

            ConvertFormatPreset fmt = o.Format;
            bool isAudio = fmt.IsAudioOnly;
            bool isCopy = fmt.IsCopy || o.QualityKey == "copy";

            if (isAudio)
            {
                args.Add("-vn");
                if (fmt.Key == "a_clean_voice" || fmt.Key == "a_clean_voice_mp3")
                {
                    args.Add("-af");
                    args.Add(QuoteArg("afftdn=nf=-25,loudnorm=I=-14:TP=-1.5:LRA=11"));
                }
                else if (o.AudioModeKey == "loudnorm")
                {
                    args.Add("-af loudnorm");
                }

                switch (fmt.Key)
                {
                    case "a_clean_voice":
                        args.Add("-c:a pcm_s16le");
                        break;
                    case "a_clean_voice_mp3":
                    case "a_mp3":
                        args.Add("-c:a libmp3lame -b:a 320k");
                        break;
                    case "a_wav":
                        args.Add("-c:a pcm_s16le");
                        break;
                    case "a_flac":
                        args.Add("-c:a flac");
                        break;
                    case "a_m4a":
                        args.Add("-c:a aac -b:a 256k");
                        break;
                    case "a_opus":
                        args.Add("-c:a libopus -b:a 192k");
                        break;
                    case "a_ogg":
                        args.Add("-c:a libvorbis -q:a 6");
                        break;
                    default:
                        args.Add("-c:a aac -b:a 192k");
                        break;
                }
            }
            else if (fmt.IsImage)
            {
                List<string> vf = new List<string>();
                string rot = GetRotationFilter(o.RotationKey);
                if (!string.IsNullOrEmpty(rot)) vf.Add(rot);
                string scale = GetScaleFilter(o.ResolutionKey, false);
                if (!string.IsNullOrEmpty(scale)) vf.Add(scale);
                if (vf.Count > 0)
                {
                    args.Add("-vf");
                    args.Add(QuoteArg(string.Join(",", vf.ToArray())));
                }
                args.Add("-frames:v 1");
                if (fmt.Key == "i_webp")
                {
                    string q = o.QualityKey == "high" ? "90" : (o.QualityKey == "compact" ? "68" : "80");
                    args.Add("-c:v libwebp -quality " + q + " -compression_level 6");
                }
                else if (fmt.Key == "i_jpg")
                {
                    string q = o.QualityKey == "high" ? "2" : (o.QualityKey == "compact" ? "7" : "4");
                    args.Add("-c:v mjpeg -q:v " + q);
                }
                else if (fmt.Key == "i_avif")
                {
                    string crf = o.QualityKey == "high" ? "22" : (o.QualityKey == "compact" ? "38" : "30");
                    args.Add("-c:v libaom-av1 -still-picture 1 -crf " + crf + " -b:v 0 -cpu-used 6");
                }
                else
                {
                    args.Add("-c:v png -compression_level 9");
                }
            }
            else if (fmt.IsGif)
            {
                List<string> vf = new List<string>();
                string rot = GetRotationFilter(o.RotationKey);
                if (!string.IsNullOrEmpty(rot)) vf.Add(rot);

                string fpsVal = (o.FpsKey == "orig" || string.IsNullOrEmpty(o.FpsKey)) ? "15" : o.FpsKey;
                vf.Add("fps=" + fpsVal);

                string scaleFilter = GetScaleFilter(o.ResolutionKey, true);
                vf.Add(string.IsNullOrEmpty(scaleFilter) ? "scale=640:-1:flags=lanczos" : scaleFilter);

                string chain = string.Join(",", vf.ToArray());
                args.Add("-vf");
                args.Add(QuoteArg(chain + ",split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse"));
                args.Add("-loop 0");
            }
            else if (fmt.Key == "v_vertical_blur")
            {
                string crf = o.QualityKey == "high" ? "19" : (o.QualityKey == "compact" ? "26" : "22");
                args.Add("-filter_complex");
                args.Add(QuoteArg("[0:v]scale=1080:1920:force_original_aspect_ratio=increase,crop=1080:1920,boxblur=24:6[bg];[0:v]scale=1080:-2[fg];[bg][fg]overlay=(W-w)/2:(H-h)/2[vout]"));
                args.Add("-map \"[vout]\" -map 0:a?");
                if (!string.IsNullOrEmpty(o.FpsKey) && o.FpsKey != "orig") { args.Add("-r"); args.Add(o.FpsKey); }
                args.Add("-c:v libx264 -preset medium -crf " + crf + " -pix_fmt yuv420p");
                if (o.AudioModeKey == "mute") args.Add("-an");
                else
                {
                    if (o.AudioModeKey == "loudnorm") args.Add("-af loudnorm");
                    args.Add("-c:a aac -b:a 192k");
                }
                args.Add("-movflags +faststart");
            }
            else if (fmt.Key == "v_obs_alpha")
            {
                string vp9Crf = o.QualityKey == "high" ? "22" : (o.QualityKey == "compact" ? "34" : "28");
                args.Add("-c:v libvpx-vp9 -pix_fmt yuva420p -crf " + vp9Crf + " -b:v 0 -row-mt 1 -auto-alt-ref 0");
                if (o.AudioModeKey == "mute") args.Add("-an");
                else args.Add("-c:a libopus -b:a 160k");
            }
            else if (fmt.Key == "v_demo_pr")
            {
                args.Add("-vf");
                args.Add(QuoteArg("scale='min(1280,iw)':-2"));
                args.Add("-r");
                args.Add((!string.IsNullOrEmpty(o.FpsKey) && o.FpsKey != "orig") ? o.FpsKey : "30");
                args.Add("-c:v libx264 -preset slower -crf 28 -pix_fmt yuv420p");
                if (o.AudioModeKey == "mute") args.Add("-an");
                else args.Add("-c:a aac -b:a 96k");
                args.Add("-movflags +faststart");
            }
            else
            {
                // Video filters
                List<string> vf = new List<string>();
                string rot = GetRotationFilter(o.RotationKey);
                if (!string.IsNullOrEmpty(rot)) vf.Add(rot);

                string scale = GetScaleFilter(o.ResolutionKey, false);
                if (!string.IsNullOrEmpty(scale)) vf.Add(scale);

                bool hasVideoFilters = vf.Count > 0 || (!string.IsNullOrEmpty(o.FpsKey) && o.FpsKey != "orig");

                if (isCopy && !hasVideoFilters)
                {
                    args.Add("-c:v copy");
                }
                else
                {
                    if (vf.Count > 0)
                    {
                        args.Add("-vf");
                        args.Add(QuoteArg(string.Join(",", vf.ToArray())));
                    }
                    if (!string.IsNullOrEmpty(o.FpsKey) && o.FpsKey != "orig")
                    {
                        args.Add("-r");
                        args.Add(o.FpsKey);
                    }

                    string crf = o.QualityKey == "high" ? "18" : (o.QualityKey == "compact" ? "28" : "23");

                    if (fmt.IsProRes)
                    {
                        args.Add("-c:v prores_ks -profile:v 2 -pix_fmt yuv422p10le");
                    }
                    else if (fmt.Key == "v_mp4_hevc")
                    {
                        args.Add("-c:v libx265 -preset medium -crf " + crf + " -tag:v hvc1 -pix_fmt yuv420p");
                    }
                    else if (fmt.Key == "v_webm")
                    {
                        string vp9Crf = o.QualityKey == "high" ? "24" : (o.QualityKey == "compact" ? "36" : "31");
                        args.Add("-c:v libvpx-vp9 -crf " + vp9Crf + " -b:v 0 -row-mt 1");
                    }
                    else if (fmt.Key == "v_avi")
                    {
                        args.Add("-c:v mpeg4 -q:v 4");
                    }
                    else
                    {
                        // H.264 universal (MP4, MKV, MOV)
                        args.Add("-c:v libx264 -preset medium -crf " + crf + " -pix_fmt yuv420p");
                    }
                }

                // Audio stream handling
                if (o.AudioModeKey == "mute")
                {
                    args.Add("-an");
                }
                else if (isCopy && o.AudioModeKey != "loudnorm")
                {
                    args.Add("-c:a copy");
                }
                else
                {
                    if (o.AudioModeKey == "loudnorm")
                    {
                        args.Add("-af loudnorm");
                    }
                    if (fmt.IsProRes)
                    {
                        args.Add("-c:a pcm_s16le");
                    }
                    else if (fmt.Key == "v_webm")
                    {
                        args.Add("-c:a libopus -b:a 160k");
                    }
                    else
                    {
                        args.Add("-c:a aac -b:a 192k");
                    }
                }

                if (fmt.Extension == "mp4" || fmt.Extension == "mov")
                {
                    args.Add("-movflags +faststart");
                }
            }

            args.Add(QuoteArg(o.OutputFile));
            return string.Join(" ", args.ToArray());
        }

        public static string BuildFfmpegTargetSizePassArgs(FfmpegJobOptions o, double durationSec, int passNum, string passLogPrefix)
        {
            double dur = durationSec > 1.0 ? durationSec : 1.0;
            // 5% container/muxing overhead margin so the final file stays safely under TargetSizeMb
            double totalKbps = (o.TargetSizeMb * 8192.0 * 0.95) / dur;
            int audioKbps = (o.AudioModeKey == "mute") ? 0 : (totalKbps < 350.0 ? 64 : (totalKbps < 900.0 ? 96 : 128));
            int videoKbps = (int)Math.Max(80.0, Math.Floor(totalKbps - audioKbps));

            List<string> args = new List<string>();
            args.Add("-y -hide_banner -loglevel error -progress pipe:1 -nostats");
            if (!string.IsNullOrWhiteSpace(o.TrimStart)) { args.Add("-ss"); args.Add(QuoteArg(o.TrimStart.Trim())); }
            if (!string.IsNullOrWhiteSpace(o.TrimEnd)) { args.Add("-to"); args.Add(QuoteArg(o.TrimEnd.Trim())); }
            args.Add("-i");
            args.Add(QuoteArg(o.InputFile));

            List<string> vf = new List<string>();
            string rot = GetRotationFilter(o.RotationKey);
            if (!string.IsNullOrEmpty(rot)) vf.Add(rot);
            string scale = GetScaleFilter(o.ResolutionKey, false);
            if (!string.IsNullOrEmpty(scale)) vf.Add(scale);
            if (vf.Count > 0) { args.Add("-vf"); args.Add(QuoteArg(string.Join(",", vf.ToArray()))); }
            if (!string.IsNullOrEmpty(o.FpsKey) && o.FpsKey != "orig") { args.Add("-r"); args.Add(o.FpsKey); }

            args.Add("-c:v libx264 -preset medium -pix_fmt yuv420p -b:v " + videoKbps + "k -maxrate " + (int)(videoKbps * 1.4) + "k -bufsize " + (videoKbps * 2) + "k");
            args.Add("-pass " + passNum);
            args.Add("-passlogfile");
            args.Add(QuoteArg(passLogPrefix));

            if (passNum == 1)
            {
                args.Add("-an -f mp4 NUL");
            }
            else
            {
                if (o.AudioModeKey == "mute")
                {
                    args.Add("-an");
                }
                else
                {
                    if (o.AudioModeKey == "loudnorm") args.Add("-af loudnorm");
                    args.Add("-c:a aac -b:a " + audioKbps + "k");
                }
                if (o.OutputFile != null && (o.OutputFile.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || o.OutputFile.EndsWith(".mov", StringComparison.OrdinalIgnoreCase)))
                {
                    args.Add("-movflags +faststart");
                }
                args.Add(QuoteArg(o.OutputFile));
            }
            return string.Join(" ", args.ToArray());
        }

        private static string GetRotationFilter(string key)
        {
            if (key == "cw90") return "transpose=1";
            if (key == "ccw90") return "transpose=2";
            if (key == "rot180") return "transpose=1,transpose=1";
            return "";
        }

        private static string GetScaleFilter(string key, bool isGif)
        {
            string suffix = isGif ? ":flags=lanczos" : "";
            if (key == "2160") return "scale=-2:2160" + suffix;
            if (key == "1080") return "scale=-2:1080" + suffix;
            if (key == "720") return "scale=-2:720" + suffix;
            if (key == "480") return "scale=-2:480" + suffix;
            if (key == "vertical")
            {
                return isGif
                    ? "scale=540:960:force_original_aspect_ratio=decrease:flags=lanczos,pad=540:960:(ow-iw)/2:(oh-ih)/2:black"
                    : "scale=1080:1920:force_original_aspect_ratio=decrease,pad=1080:1920:(ow-iw)/2:(oh-ih)/2:black";
            }
            return "";
        }
    }
}
