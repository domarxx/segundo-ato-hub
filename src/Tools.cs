using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    static class AppInfo
    {
        public const string Name = "Segundo Ato YTDLP Simple";
        public const string Version = "2.7.2";
        public const string BrandSiteUrl = "https://2ato.com.br";
        public const string RepoOwner = "domarxx";
        public const string RepoName = "segundo-ato-ytdlp-simple";
        public const string RepoUrl = "https://github.com/domarxx/segundo-ato-ytdlp-simple";
    }

    class AppUpdateInfo
    {
        public string TagName;
        public Version LatestVersion;
        public string PageUrl;
        public string DirectExeUrl;
        public string ReleaseNotes;
    }

    static class AppUpdateChecker
    {
        public static AppUpdateInfo CheckLatestUpdate()
        {
            Version current = ParseSemVer(AppInfo.Version);
            if (current == null) return null;

            // 1. Try GitHub Releases API first
            AppUpdateInfo relInfo = TryFromLatestRelease();
            if (relInfo != null && relInfo.LatestVersion != null)
            {
                return relInfo.LatestVersion > current ? relInfo : null;
            }

            // 2. Fallback to GitHub Tags (works even when only git tags are pushed)
            AppUpdateInfo tagInfo = TryFromTags();
            if (tagInfo != null && tagInfo.LatestVersion != null)
            {
                return tagInfo.LatestVersion > current ? tagInfo : null;
            }

            return null;
        }

        private static AppUpdateInfo TryFromLatestRelease()
        {
            string url = string.Format("https://api.github.com/repos/{0}/{1}/releases/latest", AppInfo.RepoOwner, AppInfo.RepoName);
            string json = FetchJson(url);
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return null;

                string tag = GetStr(root, "tag_name");
                Version ver = ParseSemVer(tag);
                if (ver == null) return null;

                string htmlUrl = GetStr(root, "html_url");
                string body = GetStr(root, "body");
                string directExe = "";

                object[] assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
                if (assets != null)
                {
                    foreach (object a in assets)
                    {
                        Dictionary<string, object> ad = a as Dictionary<string, object>;
                        if (ad == null) continue;
                        string name = GetStr(ad, "name");
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            directExe = GetStr(ad, "browser_download_url");
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(directExe))
                {
                    directExe = BuildRawExeUrlForTag(tag);
                }

                AppUpdateInfo info = new AppUpdateInfo();
                info.TagName = tag;
                info.LatestVersion = ver;
                info.PageUrl = string.IsNullOrEmpty(htmlUrl) ? AppInfo.RepoUrl : htmlUrl;
                info.DirectExeUrl = directExe;
                info.ReleaseNotes = body;
                return info;
            }
            catch { return null; }
        }

        private static AppUpdateInfo TryFromTags()
        {
            string url = string.Format("https://api.github.com/repos/{0}/{1}/tags?per_page=15", AppInfo.RepoOwner, AppInfo.RepoName);
            string json = FetchJson(url);
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                object[] items = ser.DeserializeObject(json) as object[];
                if (items == null) return null;

                Version bestVer = null;
                string bestTag = null;

                foreach (object it in items)
                {
                    Dictionary<string, object> d = it as Dictionary<string, object>;
                    if (d == null) continue;
                    string name = GetStr(d, "name");
                    Version v = ParseSemVer(name);
                    if (v != null && (bestVer == null || v > bestVer))
                    {
                        bestVer = v;
                        bestTag = name;
                    }
                }

                if (bestVer == null || string.IsNullOrEmpty(bestTag)) return null;

                AppUpdateInfo info = new AppUpdateInfo();
                info.TagName = bestTag;
                info.LatestVersion = bestVer;
                info.PageUrl = AppInfo.RepoUrl + "/releases/tag/" + Uri.EscapeDataString(bestTag);
                info.DirectExeUrl = BuildRawExeUrlForTag(bestTag);
                info.ReleaseNotes = "";
                return info;
            }
            catch { return null; }
        }

        private static string BuildRawExeUrlForTag(string tag)
        {
            return string.Format("https://github.com/{0}/{1}/raw/refs/tags/{2}/dist/Segundo%20Ato%20YTDLP%20Simple.exe",
                AppInfo.RepoOwner, AppInfo.RepoName, Uri.EscapeDataString(tag));
        }

        private static string FetchJson(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.UserAgent = "SegundoAto-YTDLPSimple/" + AppInfo.Version;
                req.Accept = "application/vnd.github+json";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch { return null; }
        }

        public static Version ParseSemVer(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            int plus = s.IndexOf('+');
            if (plus > 0) s = s.Substring(0, plus);
            Version v;
            if (Version.TryParse(s, out v)) return v;
            return null;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key], CultureInfo.InvariantCulture);
        }
    }

    interface ISeparatorItem
    {
        bool IsSeparator { get; }
    }

    class OptionItem : ISeparatorItem
    {
        public string Key;
        public string Label;
        public string Value;
        public bool IsSeparator { get; set; }

        public OptionItem(string key, string label, string value, bool isSeparator)
        {
            Key = key;
            Label = label;
            Value = value;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class FormatPreset : ISeparatorItem
    {
        public string Key;
        public string Label;
        public bool IsAudio;
        public bool IsSeparator { get; set; }
        public string ExtraArgs;

        public FormatPreset(string key, string label, bool isAudio, string extraArgs, bool isSeparator)
        {
            Key = key;
            Label = label;
            IsAudio = isAudio;
            ExtraArgs = extraArgs;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class QualityOption : ISeparatorItem
    {
        public string Label;
        public string FormatSelector;
        public bool IsCustomStream;
        public bool IsAudioOnly;
        public bool IsSeparator { get; set; }

        public QualityOption(string label, string selector, bool isCustomStream, bool isAudioOnly, bool isSeparator)
        {
            Label = label;
            FormatSelector = selector;
            IsCustomStream = isCustomStream;
            IsAudioOnly = isAudioOnly;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class ConvertFormatPreset : ISeparatorItem
    {
        public string Key;
        public string Label;
        public string Extension;
        public bool IsAudioOnly;
        public bool IsCopy;
        public bool IsGif;
        public bool IsProRes;
        public bool IsSeparator { get; set; }

        public ConvertFormatPreset(string key, string label, string ext, bool isAudioOnly, bool isCopy, bool isGif, bool isProRes, bool isSeparator)
        {
            Key = key;
            Label = label;
            Extension = ext;
            IsAudioOnly = isAudioOnly;
            IsCopy = isCopy;
            IsGif = isGif;
            IsProRes = isProRes;
            IsSeparator = isSeparator;
        }

        public override string ToString() { return Label; }
    }

    class YtDlpJobOptions
    {
        public string Url;
        public string Folder;
        public FormatPreset Preset;
        public QualityOption Quality;
        public bool AllowPlaylist;
        public string TrimStart;
        public string TrimEnd;
        public string SubtitlesKey;
        public string CookiesBrowser;
        public string SponsorBlockKey;
        public bool EmbedThumbMeta;
        public bool SplitChapters;
        public string RateLimit;
        public string ProxyUrl;
        public string OutputTemplate;
    }

    class FfmpegJobOptions
    {
        public string InputFile;
        public string OutputFile;
        public ConvertFormatPreset Format;
        public string QualityKey;   // high, balanced, compact, copy
        public string ResolutionKey; // orig, 2160, 1080, 720, 480, vertical
        public string FpsKey;       // orig, 60, 30, 24
        public string TrimStart;
        public string TrimEnd;
        public string AudioModeKey; // keep, loudnorm, mute
        public string RotationKey;  // none, cw90, ccw90, rot180
    }

    static class ToolManager
    {
        public const string YtDlpRepoUrl = "https://github.com/yt-dlp/yt-dlp";
        public const string YtDlpDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        public const string FfmpegRepoUrl = "https://github.com/yt-dlp/FFmpeg-Builds";
        public const string FfmpegDownloadUrl = "https://github.com/yt-dlp/FFmpeg-Builds/releases/latest/download/ffmpeg-master-latest-win64-gpl-shared.zip";

        public static string AppDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YTDlpSimple"); }
        }

        public static string LocalBinDir
        {
            get { return Path.Combine(AppDataDir, "bin"); }
        }

        public static string PortableBinDir
        {
            get
            {
                try { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin"); }
                catch { return ""; }
            }
        }

        public static string ResolveToolPath(string exeName)
        {
            if (!string.IsNullOrEmpty(PortableBinDir))
            {
                string portable = Path.Combine(PortableBinDir, exeName);
                if (File.Exists(portable)) return portable;
            }

            string local = Path.Combine(LocalBinDir, exeName);
            if (File.Exists(local)) return local;

            string fromPath = FindInPath(exeName);
            if (!string.IsNullOrEmpty(fromPath)) return fromPath;

            return null;
        }

        public static string GetYtDlpPath() { return ResolveToolPath("yt-dlp.exe"); }
        public static string GetFfmpegPath() { return ResolveToolPath("ffmpeg.exe"); }
        public static string GetFfprobePath() { return ResolveToolPath("ffprobe.exe"); }

        public static string GetLocalFfmpegDirIfNeeded()
        {
            if (!string.IsNullOrEmpty(PortableBinDir) && File.Exists(Path.Combine(PortableBinDir, "ffmpeg.exe"))) return PortableBinDir;
            if (File.Exists(Path.Combine(LocalBinDir, "ffmpeg.exe"))) return LocalBinDir;
            return null;
        }

        private static string FindInPath(string exeName)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("where", exeName);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    if (p.ExitCode == 0 && !string.IsNullOrWhiteSpace(output))
                    {
                        string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length > 0 && File.Exists(lines[0].Trim())) return lines[0].Trim();
                    }
                }
            }
            catch { }
            return null;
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

        public static string BuildYtDlpArguments(YtDlpJobOptions o)
        {
            List<string> args = new List<string>();
            args.Add("--newline");
            args.Add("--progress");
            args.Add(o.AllowPlaylist ? "--yes-playlist" : "--no-playlist");

            string localFfmpegDir = GetLocalFfmpegDirIfNeeded();
            if (!string.IsNullOrEmpty(localFfmpegDir))
            {
                args.Add("--ffmpeg-location");
                args.Add(QuoteArg(localFfmpegDir));
            }

            string tpl = string.IsNullOrWhiteSpace(o.OutputTemplate) ? "%(title)s.%(ext)s" : o.OutputTemplate.Trim();
            string outputTemplate = Path.Combine(o.Folder, tpl);
            args.Add("-o");
            args.Add(QuoteArg(outputTemplate));

            if (o.Quality != null && !o.Quality.IsSeparator && !string.IsNullOrEmpty(o.Quality.FormatSelector))
            {
                if (o.Preset != null && o.Preset.IsAudio && !o.Quality.IsCustomStream)
                {
                    // Ignore video-height preset when extracting audio
                }
                else
                {
                    args.Add("-f");
                    args.Add(QuoteArg(o.Quality.FormatSelector));
                }
            }

            if (o.Preset != null && !o.Preset.IsSeparator && !string.IsNullOrEmpty(o.Preset.ExtraArgs))
            {
                bool skipVideoFlagsForAudioStream = (o.Quality != null && o.Quality.IsCustomStream && o.Quality.IsAudioOnly && !o.Preset.IsAudio);
                if (!skipVideoFlagsForAudioStream)
                {
                    string extra = o.Preset.ExtraArgs;
                    if (o.Quality != null && o.Quality.IsCustomStream && o.Preset.Key == "video_mp4_compat")
                    {
                        extra = "--merge-output-format mp4 --remux-video mp4";
                    }
                    args.Add(extra);
                }
            }

            // Section / Trim (--download-sections)
            string start = (o.TrimStart ?? "").Trim();
            string end = (o.TrimEnd ?? "").Trim();
            if (!string.IsNullOrEmpty(start) || !string.IsNullOrEmpty(end))
            {
                string sVal = string.IsNullOrEmpty(start) ? "00:00" : start;
                string eVal = string.IsNullOrEmpty(end) ? "inf" : end;
                args.Add("--download-sections");
                args.Add(QuoteArg("*" + sVal + "-" + eVal));
                args.Add("--force-keyframes-at-cuts");
            }

            // Subtitles
            if (!string.IsNullOrEmpty(o.SubtitlesKey) && o.SubtitlesKey != "none")
            {
                if (o.SubtitlesKey == "embed")
                {
                    args.Add("--write-subs --embed-subs --sub-langs \"pt.*,en.*\"");
                }
                else if (o.SubtitlesKey == "srt")
                {
                    args.Add("--write-subs --convert-subs srt --sub-langs \"pt.*,en.*\"");
                }
                else if (o.SubtitlesKey == "embed_auto")
                {
                    args.Add("--write-subs --write-auto-subs --embed-subs --sub-langs \"pt.*,en.*\"");
                }
                else if (o.SubtitlesKey == "srt_auto")
                {
                    args.Add("--write-subs --write-auto-subs --convert-subs srt --sub-langs \"pt.*,en.*\"");
                }
            }

            // Cookies from browser
            if (!string.IsNullOrEmpty(o.CookiesBrowser) && o.CookiesBrowser != "none")
            {
                args.Add("--cookies-from-browser");
                args.Add(o.CookiesBrowser);
            }

            // SponsorBlock
            if (o.SponsorBlockKey == "sponsor")
            {
                args.Add("--sponsorblock-remove sponsor");
            }
            else if (o.SponsorBlockKey == "all")
            {
                args.Add("--sponsorblock-remove all");
            }

            // Metadata / Thumbnail
            if (o.EmbedThumbMeta)
            {
                args.Add("--embed-metadata --embed-thumbnail");
            }

            // Split chapters
            if (o.SplitChapters)
            {
                args.Add("--split-chapters");
            }

            // Rate limit
            if (!string.IsNullOrWhiteSpace(o.RateLimit))
            {
                args.Add("-r");
                args.Add(QuoteArg(o.RateLimit.Trim()));
            }

            // Proxy
            if (!string.IsNullOrWhiteSpace(o.ProxyUrl))
            {
                args.Add("--proxy");
                args.Add(QuoteArg(o.ProxyUrl.Trim()));
            }

            args.Add(QuoteArg(o.Url));
            return string.Join(" ", args.ToArray());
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
                if (o.AudioModeKey == "loudnorm")
                {
                    args.Add("-af loudnorm");
                }

                switch (fmt.Key)
                {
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

        public static string BuildUniqueOutputPath(string inputFile, string outputDir, string ext)
        {
            string baseName = Path.GetFileNameWithoutExtension(inputFile);
            string candidate = Path.Combine(outputDir, baseName + "." + ext);
            if (!string.Equals(Path.GetFullPath(candidate), Path.GetFullPath(inputFile), StringComparison.OrdinalIgnoreCase) && !File.Exists(candidate))
            {
                return candidate;
            }

            string conv = Path.Combine(outputDir, baseName + "_conv." + ext);
            if (!File.Exists(conv)) return conv;

            for (int n = 2; n < 9999; n++)
            {
                string numbered = Path.Combine(outputDir, baseName + "_conv_" + n + "." + ext);
                if (!File.Exists(numbered)) return numbered;
            }
            return Path.Combine(outputDir, baseName + "_" + DateTime.Now.Ticks + "." + ext);
        }

        public static string QuoteArg(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(c);
                }
            }
            if (backslashes > 0)
            {
                sb.Append('\\', backslashes * 2);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }

    class DependencyPromptForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;
        private Bitmap _backdrop;

        public Bitmap GetBackdropBitmap()
        {
            if (_backdrop == null || _backdrop.Width != ClientSize.Width || _backdrop.Height != ClientSize.Height)
            {
                if (_backdrop != null) _backdrop.Dispose();
                _backdrop = CrmBackdropRenderer.Render(Math.Max(16, ClientSize.Width), Math.Max(16, ClientSize.Height), true);
            }
            return _backdrop;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Bitmap bg = GetBackdropBitmap();
            if (bg != null) e.Graphics.DrawImageUnscaled(bg, 0, 0);
            else base.OnPaintBackground(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backdrop != null) { _backdrop.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }

        public DependencyPromptForm(bool missingYtDlp, bool missingFfmpeg, string targetDir)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SuspendLayout();
            Text = AppInfo.Name + " · Componentes necessários";
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            int margin = 24;
            int contentW = 472;
            int fullW = contentW + (margin * 2);

            GlassPanel topBar = new GlassPanel();
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(fullW, 56);
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (SolidBrush hdr = new SolidBrush(BrandTheme.HeaderBg))
                {
                    g.FillRectangle(hdr, 0, 0, topBar.Width, topBar.Height);
                }
                float cy = topBar.Height / 2f;
                BrandAssets.DrawSegundoAtoMark(g, margin + 11f, cy, 22f, 0f, BrandTheme.Accent);
                using (Font f = BrandAssets.CreateDisplayFont(11f))
                using (SolidBrush br = new SolidBrush(BrandTheme.Foreground))
                {
                    SizeF sz = g.MeasureString("MOTOR YT-DLP NECESSÁRIO", f);
                    g.DrawString("MOTOR YT-DLP NECESSÁRIO", f, br, margin + 30f, cy - sz.Height / 2f + 1f);
                }
                using (Pen div = new Pen(BrandTheme.BorderSubtle, 1f))
                {
                    g.DrawLine(div, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                }
            };
            Controls.Add(topBar);

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = "Este aplicativo é apenas uma interface gráfica. O motor responsável pelos downloads por trás dele é o projeto open-source yt-dlp, com apoio do FFmpeg para juntar vídeo+áudio e converter formatos.";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 58);
            Controls.Add(lblIntro);

            y += 66;

            GlassPanel card = new GlassPanel();
            card.DrawGlassCard = true;
            card.CornerRadius = 10f;
            card.Location = new Point(margin, y);
            card.Padding = new Padding(14, 12, 14, 12);

            int cyCard = 12;
            Label lblCardTitle = new Label();
            lblCardTitle.Text = "O QUE SERÁ BAIXADO AUTOMATICAMENTE:";
            lblCardTitle.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
            lblCardTitle.ForeColor = BrandTheme.Accent;
            lblCardTitle.BackColor = Color.Transparent;
            lblCardTitle.AutoSize = true;
            lblCardTitle.Location = new Point(14, cyCard);
            card.Controls.Add(lblCardTitle);
            cyCard += 22;

            if (missingYtDlp)
            {
                Label l1 = new Label();
                l1.Text = "• yt-dlp.exe (~23 MB) — motor principal de download";
                l1.Font = BrandAssets.CreateBodyFont(8.8f, FontStyle.Regular);
                l1.ForeColor = BrandTheme.Foreground;
                l1.BackColor = Color.Transparent;
                l1.AutoSize = true;
                l1.Location = new Point(14, cyCard);
                card.Controls.Add(l1);
                cyCard += 22;
            }

            if (missingFfmpeg)
            {
                Label l2 = new Label();
                l2.Text = "• FFmpeg (~88 MB) — conversão de arquivos e junção de vídeo+áudio";
                l2.Font = BrandAssets.CreateBodyFont(8.8f, FontStyle.Regular);
                l2.ForeColor = BrandTheme.Foreground;
                l2.BackColor = Color.Transparent;
                l2.AutoSize = true;
                l2.Location = new Point(14, cyCard);
                card.Controls.Add(l2);
                cyCard += 22;
            }

            cyCard += 4;
            Label lblDest = new Label();
            lblDest.Text = "Salvo apenas em: " + targetDir + "\nNada é instalado no Windows nem alterado no sistema.";
            lblDest.Font = BrandAssets.CreateBodyFont(8.0f, FontStyle.Regular);
            lblDest.ForeColor = BrandTheme.MutedForeground;
            lblDest.BackColor = Color.Transparent;
            lblDest.Location = new Point(14, cyCard);
            lblDest.Size = new Size(contentW - 28, 34);
            card.Controls.Add(lblDest);
            cyCard += 42;

            card.Size = new Size(contentW, cyCard);
            Controls.Add(card);

            y += card.Height + 16;

            Label lblLinksTitle = new Label();
            lblLinksTitle.Text = "REPOSITÓRIOS OFICIAIS NO GITHUB (CONFIRA ANTES DE INSTALAR):";
            lblLinksTitle.Font = BrandAssets.CreateBodyFont(7.5f, FontStyle.Bold);
            lblLinksTitle.ForeColor = BrandTheme.MutedForeground;
            lblLinksTitle.BackColor = Color.Transparent;
            lblLinksTitle.AutoSize = true;
            lblLinksTitle.Location = new Point(margin, y);
            Controls.Add(lblLinksTitle);
            y += 20;

            Controls.Add(CreateGithubLink("yt-dlp  →  " + ToolManager.YtDlpRepoUrl, ToolManager.YtDlpRepoUrl, margin, y));
            y += 22;

            if (missingFfmpeg)
            {
                Controls.Add(CreateGithubLink("FFmpeg  →  " + ToolManager.FfmpegRepoUrl, ToolManager.FfmpegRepoUrl, margin, y));
                y += 24;
            }
            else
            {
                y += 6;
            }

            y += 10;

            int gap = 10;
            int cancelW = 132;
            int okW = contentW - cancelW - gap;

            PillButton btnOk = new PillButton();
            btnOk.Text = "OK, BAIXAR AGORA";
            btnOk.ButtonStyle = PillButtonStyle.Accent;
            btnOk.UseDisplayFont = true;
            btnOk.Location = new Point(margin, y);
            btnOk.Size = new Size(okW, 42);
            btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnOk);

            PillButton btnCancel = new PillButton();
            btnCancel.Text = "Desistir";
            btnCancel.ButtonStyle = PillButtonStyle.Secondary;
            btnCancel.Location = new Point(margin + okW + gap, y);
            btnCancel.Size = new Size(cancelW, 42);
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }

        private static LinkLabel CreateGithubLink(string text, string url, int x, int y)
        {
            LinkLabel lnk = new LinkLabel();
            lnk.Text = text;
            lnk.Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
            lnk.LinkColor = BrandTheme.Accent;
            lnk.ActiveLinkColor = BrandTheme.Foreground;
            lnk.VisitedLinkColor = BrandTheme.Accent;
            lnk.BackColor = Color.Transparent;
            lnk.AutoSize = true;
            lnk.Location = new Point(x, y);
            lnk.LinkClicked += delegate
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
            };
            return lnk;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                int captionColor = 0x000A0A0A;
                DwmSetWindowAttribute(Handle, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));
            }
            catch { }
        }
    }

    class UpdateAvailableForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;
        private Bitmap _backdrop;

        public bool UserChoseOpenGithubOnly { get; private set; }

        public Bitmap GetBackdropBitmap()
        {
            if (_backdrop == null || _backdrop.Width != ClientSize.Width || _backdrop.Height != ClientSize.Height)
            {
                if (_backdrop != null) _backdrop.Dispose();
                _backdrop = CrmBackdropRenderer.Render(Math.Max(16, ClientSize.Width), Math.Max(16, ClientSize.Height), true);
            }
            return _backdrop;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Bitmap bg = GetBackdropBitmap();
            if (bg != null) e.Graphics.DrawImageUnscaled(bg, 0, 0);
            else base.OnPaintBackground(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backdrop != null) { _backdrop.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }

        public UpdateAvailableForm(AppUpdateInfo info)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SuspendLayout();
            Text = AppInfo.Name + " · Nova versão disponível";
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            int margin = 24;
            int contentW = 456;
            int fullW = contentW + (margin * 2);

            GlassPanel topBar = new GlassPanel();
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(fullW, 56);
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (SolidBrush hdr = new SolidBrush(BrandTheme.HeaderBg))
                {
                    g.FillRectangle(hdr, 0, 0, topBar.Width, topBar.Height);
                }
                float cy = topBar.Height / 2f;
                BrandAssets.DrawSegundoAtoMark(g, margin + 11f, cy, 22f, 0f, BrandTheme.Accent);
                using (Font f = BrandAssets.CreateDisplayFont(11f))
                using (SolidBrush br = new SolidBrush(BrandTheme.Foreground))
                {
                    SizeF sz = g.MeasureString("NOVA VERSÃO DISPONÍVEL", f);
                    g.DrawString("NOVA VERSÃO DISPONÍVEL", f, br, margin + 30f, cy - sz.Height / 2f + 1f);
                }
                using (Pen div = new Pen(BrandTheme.BorderSubtle, 1f))
                {
                    g.DrawLine(div, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                }
            };
            Controls.Add(topBar);

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = "Há uma versão mais recente do " + AppInfo.Name + " disponível no GitHub oficial.";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 40);
            Controls.Add(lblIntro);

            y += 46;

            GlassPanel card = new GlassPanel();
            card.DrawGlassCard = true;
            card.CornerRadius = 10f;
            card.Location = new Point(margin, y);

            Label lblVers = new Label();
            lblVers.Text = string.Format("Versão instalada:  v{0}\nNova versão:         {1}", AppInfo.Version, info.TagName);
            lblVers.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblVers.ForeColor = BrandTheme.Foreground;
            lblVers.BackColor = Color.Transparent;
            lblVers.Location = new Point(16, 14);
            lblVers.Size = new Size(contentW - 32, 42);
            card.Controls.Add(lblVers);

            int cardH = 68;
            if (!string.IsNullOrWhiteSpace(info.ReleaseNotes))
            {
                string notes = info.ReleaseNotes.Trim();
                if (notes.Length > 220) notes = notes.Substring(0, 220) + "...";
                Label lblNotes = new Label();
                lblNotes.Text = notes;
                lblNotes.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
                lblNotes.ForeColor = BrandTheme.MutedForeground;
                lblNotes.BackColor = Color.Transparent;
                lblNotes.Location = new Point(16, 62);
                lblNotes.Size = new Size(contentW - 32, 54);
                card.Controls.Add(lblNotes);
                cardH = 124;
            }

            card.Size = new Size(contentW, cardH);
            Controls.Add(card);

            y += cardH + 14;

            LinkLabel lnkRepo = new LinkLabel();
            lnkRepo.Text = "Ver no GitHub  →  github.com/" + AppInfo.RepoOwner + "/" + AppInfo.RepoName;
            lnkRepo.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            lnkRepo.LinkColor = BrandTheme.Accent;
            lnkRepo.ActiveLinkColor = BrandTheme.Foreground;
            lnkRepo.VisitedLinkColor = BrandTheme.Accent;
            lnkRepo.BackColor = Color.Transparent;
            lnkRepo.AutoSize = true;
            lnkRepo.Location = new Point(margin, y);
            lnkRepo.LinkClicked += delegate
            {
                try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
            };
            Controls.Add(lnkRepo);

            y += 32;

            int gap = 10;
            int laterW = 124;
            int updateW = contentW - laterW - gap;

            PillButton btnUpdate = new PillButton();
            btnUpdate.Text = "ATUALIZAR AGORA";
            btnUpdate.ButtonStyle = PillButtonStyle.Accent;
            btnUpdate.UseDisplayFont = true;
            btnUpdate.Location = new Point(margin, y);
            btnUpdate.Size = new Size(updateW, 42);
            btnUpdate.Click += delegate
            {
                UserChoseOpenGithubOnly = false;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnUpdate);

            PillButton btnLater = new PillButton();
            btnLater.Text = "Depois";
            btnLater.ButtonStyle = PillButtonStyle.Secondary;
            btnLater.Location = new Point(margin + updateW + gap, y);
            btnLater.Size = new Size(laterW, 42);
            btnLater.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(btnLater);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                int captionColor = 0x000B0808;
                DwmSetWindowAttribute(Handle, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));
            }
            catch { }
        }
    }
}
