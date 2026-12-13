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
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    static class AppInfo
    {
        public const string Name = "Segundo Ato Hub";
        public const string Version = "4.1.0";
        public const string BrandSiteUrl = "https://2ato.com.br";
        public const string RepoOwner = "domarxx";
        public const string RepoName = "segundo-ato-hub";
        public const string RepoUrl = "https://github.com/domarxx/segundo-ato-hub";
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
            return string.Format("https://github.com/{0}/{1}/raw/refs/tags/{2}/dist/Segundo%20Ato%20Hub.exe",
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
                req.UserAgent = "SegundoAto-Hub/" + AppInfo.Version;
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
        public bool IsImage;
        public bool IsSeparator { get; set; }

        public ConvertFormatPreset(string key, string label, string ext, bool isAudioOnly, bool isCopy, bool isGif, bool isProRes, bool isSeparator)
            : this(key, label, ext, isAudioOnly, isCopy, isGif, isProRes, false, isSeparator)
        {
        }

        public ConvertFormatPreset(string key, string label, string ext, bool isAudioOnly, bool isCopy, bool isGif, bool isProRes, bool isImage, bool isSeparator)
        {
            Key = key;
            Label = label;
            Extension = ext;
            IsAudioOnly = isAudioOnly;
            IsCopy = isCopy;
            IsGif = isGif;
            IsProRes = isProRes;
            IsImage = isImage;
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
        public double TargetSizeMb; // >0 enables 2-pass target size encoding (e.g. 10 MB for Discord)
    }

    enum CloudProvider
    {
        GoogleDrive,
        OneDrive,
        Dropbox,
        Zoho
    }

    enum RcloneTransferMode
    {
        DriveToPc,
        DriveToDrive,
        PcToDrive
    }

    class RcloneJobOptions
    {
        public RcloneTransferMode Mode;
        public CloudProvider SourceProvider;
        public CloudProvider DestinationProvider;
        public string SourceDriveId;
        public string SourceRemoteSpec;
        public string SourceLocalPath;
        public bool IsSingleFile;
        public string DestinationFolder;
        public string DestinationDriveId;
        public string DestinationRemoteSpec;
        public string SubfolderName;
        public int Transfers;
        public string BwLimit;
    }

    class ToolPackageInfo
    {
        public string Key;
        public string Name;
        public string Description;
        public string RepoUrl;
        public bool Installed;
        public bool IsSystemPath;
        public long SizeBytes;
        public string PathInfo;
    }

    static class ToolManager
    {
        public const string YtDlpRepoUrl = "https://github.com/yt-dlp/yt-dlp";
        public const string YtDlpDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        public const string FfmpegRepoUrl = "https://github.com/yt-dlp/FFmpeg-Builds";
        public const string FfmpegDownloadUrl = "https://github.com/yt-dlp/FFmpeg-Builds/releases/latest/download/ffmpeg-master-latest-win64-gpl-shared.zip";
        public const string RcloneRepoUrl = "https://github.com/rclone/rclone";
        public const string RcloneDownloadUrl = "https://downloads.rclone.org/rclone-current-windows-amd64.zip";
        public const string GalleryDlRepoUrl = "https://github.com/mikf/gallery-dl";
        public const string GalleryDlDownloadUrl = "https://github.com/mikf/gallery-dl/releases/latest/download/gallery-dl.exe";
        public const string Aria2RepoUrl = "https://github.com/aria2/aria2";
        public const string Aria2DownloadUrl = "https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip";
        public const string RealEsrganRepoUrl = "https://github.com/xinntao/Real-ESRGAN";
        public const string RealEsrganDownloadUrl = "https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesrgan-ncnn-vulkan-20220424-windows.zip";
        public const string SevenZipRepoUrl = "https://github.com/ip7z/7zip";
        public const string SevenZipRunnerUrl = "https://github.com/ip7z/7zip/releases/download/26.06/7zr.exe";
        public const string SevenZipPackageUrl = "https://github.com/ip7z/7zip/releases/download/26.06/7z2606-x64.exe";
        public const string PdfCpuRepoUrl = "https://github.com/pdfcpu/pdfcpu";
        public const string PdfCpuDownloadUrl = "https://github.com/pdfcpu/pdfcpu/releases/download/v0.16.4/pdfcpu_0.16.4_Windows_x86_64.zip";
        public const string WhisperRepoUrl = "https://github.com/ggml-org/whisper.cpp";
        public const string WhisperDownloadUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip";
        public const string WhisperModelUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin";

        public static string RcloneConfigPath
        {
            get { return Path.Combine(AppDataDir, "rclone.conf"); }
        }

        private static string _resolvedAppDataDir = null;
        private static bool _isPortableDataDir = false;

        public static bool IsPortableDataDir
        {
            get
            {
                string ignored = AppDataDir;
                return _isPortableDataDir;
            }
        }

        public static string AppDataDir
        {
            get
            {
                if (_resolvedAppDataDir != null) return _resolvedAppDataDir;
                string appDataFallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SegundoAtoHub");
                try
                {
                    string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
                    string portableDir = Path.Combine(exeDir, "dados");
                    if (Directory.Exists(portableDir))
                    {
                        _resolvedAppDataDir = portableDir;
                        _isPortableDataDir = true;
                        return _resolvedAppDataDir;
                    }
                    if (!Directory.Exists(appDataFallback) && IsSafePortableDirectory(exeDir))
                    {
                        Directory.CreateDirectory(portableDir);
                        _resolvedAppDataDir = portableDir;
                        _isPortableDataDir = true;
                        return _resolvedAppDataDir;
                    }
                }
                catch { }
                _resolvedAppDataDir = appDataFallback;
                _isPortableDataDir = false;
                return _resolvedAppDataDir;
            }
        }

        private static bool IsSafePortableDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            try
            {
                string full = Path.GetFullPath(dir).TrimEnd('\\').ToLowerInvariant();
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory).TrimEnd('\\').ToLowerInvariant();
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\').ToLowerInvariant();
                string downloads = Path.Combine(profile, "downloads");
                string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\').ToLowerInvariant();
                string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd('\\').ToLowerInvariant();
                if (full == desktop || full == downloads || full == profile) return false;
                if (!string.IsNullOrEmpty(progFiles) && full.StartsWith(progFiles)) return false;
                if (!string.IsNullOrEmpty(progFilesX86) && full.StartsWith(progFilesX86)) return false;

                string probe = Path.Combine(dir, ".sato_write_probe_" + Process.GetCurrentProcess().Id);
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        public static string AdobeHostDir
        {
            get { return Path.Combine(AppDataDir, "adobe", "host"); }
        }

        public static string RealEsrganDir
        {
            get { return Path.Combine(LocalBinDir, "realesrgan"); }
        }

        public static string WhisperDir
        {
            get { return Path.Combine(LocalBinDir, "whisper"); }
        }

        public static bool IsAdobeHostInstalled()
        {
            return File.Exists(Path.Combine(AdobeHostDir, "index.jsx"));
        }

        public static bool EnsureAdobeHostScriptsExtracted()
        {
            try
            {
                if (IsAdobeHostInstalled()) return true;
                System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (Stream st = asm.GetManifestResourceStream("hub2ato_host.zip"))
                {
                    if (st == null) return false;
                    if (!Directory.Exists(AdobeHostDir)) Directory.CreateDirectory(AdobeHostDir);
                    string tmpZip = Path.Combine(Path.GetTempPath(), "sato_hub2ato_" + Guid.NewGuid().ToString("N") + ".zip");
                    try
                    {
                        using (FileStream fs = File.Create(tmpZip))
                        {
                            st.CopyTo(fs);
                        }
                        System.IO.Compression.ZipFile.ExtractToDirectory(tmpZip, AdobeHostDir);
                    }
                    finally
                    {
                        try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    }
                }
                return IsAdobeHostInstalled();
            }
            catch { return false; }
        }

        public static string FindAfterEffectsExe(string customPath)
        {
            if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath)) return customPath;
            try
            {
                Process[] procs = Process.GetProcessesByName("AfterFX");
                if (procs != null && procs.Length > 0)
                {
                    try
                    {
                        string runningPath = procs[0].MainModule.FileName;
                        if (!string.IsNullOrEmpty(runningPath) && File.Exists(runningPath)) return runningPath;
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                string adobeRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Adobe");
                if (Directory.Exists(adobeRoot))
                {
                    string[] dirs = Directory.GetDirectories(adobeRoot, "Adobe After Effects*");
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    for (int i = dirs.Length - 1; i >= 0; i--)
                    {
                        string candidate = Path.Combine(dirs[i], "Support Files", "AfterFX.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
            catch { }
            return "";
        }

        public static List<ToolPackageInfo> GetManagedPackages()
        {
            List<ToolPackageInfo> list = new List<ToolPackageInfo>();
            list.Add(BuildSingleFilePkg("yt-dlp", "yt-dlp", "Download de vídeos e áudios (1.000+ sites)", "yt-dlp.exe", YtDlpRepoUrl));
            list.Add(BuildFfmpegPkg());
            list.Add(BuildSingleFilePkg("rclone", "rclone", "Transferências multi-nuvem (Drive, OneDrive, Dropbox, Zoho)", "rclone.exe", RcloneRepoUrl));
            list.Add(BuildSingleFilePkg("gallery-dl", "gallery-dl", "Download de imagens, galerias, CBZ e ZIP", "gallery-dl.exe", GalleryDlRepoUrl));
            list.Add(BuildSingleFilePkg("aria2", "aria2c", "Download direto acelerado 16x com retomada", "aria2c.exe", Aria2RepoUrl));
            list.Add(BuildDirPkg("realesrgan", "Real-ESRGAN (IA)", "Upscale IA 2x / 4x de imagens usando GPU Vulkan", RealEsrganDir, "realesrgan-ncnn-vulkan.exe", RealEsrganRepoUrl));
            list.Add(BuildSingleFilePkg("7zip", "7-Zip CLI (7z)", "Extrair e compactar .zip, .7z, .rar, .tar.gz e .iso", "7z.exe", SevenZipRepoUrl));
            list.Add(BuildSingleFilePkg("pdfcpu", "pdfcpu (PDF)", "Comprimir, juntar, dividir e extrair páginas de PDFs", "pdfcpu.exe", PdfCpuRepoUrl));
            list.Add(BuildDirPkg("whisper", "whisper.cpp (IA)", "Legenda automática local em PT-BR (.SRT e embutida)", WhisperDir, "whisper-cli.exe", WhisperRepoUrl));
            list.Add(BuildAdobePkg());
            return list;
        }

        private static ToolPackageInfo BuildDirPkg(string key, string name, string desc, string dir, string markerExe, string repoUrl)
        {
            ToolPackageInfo p = new ToolPackageInfo();
            p.Key = key;
            p.Name = name;
            p.Description = desc;
            p.RepoUrl = repoUrl;
            if (File.Exists(Path.Combine(dir, markerExe)))
            {
                p.Installed = true;
                p.PathInfo = dir;
                long total = 0;
                try
                {
                    foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try { total += new FileInfo(f).Length; } catch { }
                    }
                }
                catch { }
                p.SizeBytes = total;
            }
            return p;
        }

        private static ToolPackageInfo BuildSingleFilePkg(string key, string name, string desc, string exeName, string repoUrl)
        {
            ToolPackageInfo p = new ToolPackageInfo();
            p.Key = key;
            p.Name = name;
            p.Description = desc;
            p.RepoUrl = repoUrl;
            string local = Path.Combine(LocalBinDir, exeName);
            if (File.Exists(local))
            {
                p.Installed = true;
                p.IsSystemPath = false;
                p.PathInfo = local;
                try { p.SizeBytes = new FileInfo(local).Length; } catch { }
            }
            else
            {
                string resolved = ResolveToolPath(exeName);
                if (!string.IsNullOrEmpty(resolved))
                {
                    p.Installed = true;
                    p.IsSystemPath = true;
                    p.PathInfo = resolved;
                    try { p.SizeBytes = new FileInfo(resolved).Length; } catch { }
                }
            }
            return p;
        }

        private static ToolPackageInfo BuildFfmpegPkg()
        {
            ToolPackageInfo p = new ToolPackageInfo();
            p.Key = "ffmpeg";
            p.Name = "FFmpeg + ffprobe";
            p.Description = "Conversão de mídia, otimização web, CBZ e tamanho alvo";
            p.RepoUrl = FfmpegRepoUrl;
            string ff = Path.Combine(LocalBinDir, "ffmpeg.exe");
            if (File.Exists(ff))
            {
                p.Installed = true;
                p.IsSystemPath = false;
                p.PathInfo = LocalBinDir;
                long total = 0;
                try
                {
                    foreach (string f in Directory.GetFiles(LocalBinDir))
                    {
                        string fn = Path.GetFileName(f).ToLowerInvariant();
                        if (fn == "ffmpeg.exe" || fn == "ffprobe.exe" || fn.EndsWith(".dll"))
                        {
                            try { total += new FileInfo(f).Length; } catch { }
                        }
                    }
                }
                catch { }
                p.SizeBytes = total;
            }
            else
            {
                string resolved = GetFfmpegPath();
                if (!string.IsNullOrEmpty(resolved))
                {
                    p.Installed = true;
                    p.IsSystemPath = true;
                    p.PathInfo = resolved;
                    try
                    {
                        long total = new FileInfo(resolved).Length;
                        string ffprobe = GetFfprobePath();
                        if (!string.IsNullOrEmpty(ffprobe) && File.Exists(ffprobe)) total += new FileInfo(ffprobe).Length;
                        p.SizeBytes = total;
                    }
                    catch { }
                }
            }
            return p;
        }

        private static ToolPackageInfo BuildAdobePkg()
        {
            ToolPackageInfo p = new ToolPackageInfo();
            p.Key = "adobe";
            p.Name = "Scripts Adobe (HUB2ATO)";
            p.Description = "Módulos ExtendScript para After Effects (aba Adobe)";
            p.RepoUrl = AppInfo.RepoUrl;
            if (IsAdobeHostInstalled())
            {
                p.Installed = true;
                p.PathInfo = AdobeHostDir;
                long total = 0;
                try
                {
                    foreach (string f in Directory.GetFiles(AdobeHostDir, "*", SearchOption.AllDirectories))
                    {
                        try { total += new FileInfo(f).Length; } catch { }
                    }
                }
                catch { }
                p.SizeBytes = total;
            }
            return p;
        }

        public static bool UninstallPackage(string key)
        {
            try
            {
                if (key == "yt-dlp") { DeleteFileQuiet(Path.Combine(LocalBinDir, "yt-dlp.exe")); return true; }
                if (key == "rclone") { DeleteFileQuiet(Path.Combine(LocalBinDir, "rclone.exe")); return true; }
                if (key == "gallery-dl") { DeleteFileQuiet(Path.Combine(LocalBinDir, "gallery-dl.exe")); return true; }
                if (key == "aria2") { DeleteFileQuiet(Path.Combine(LocalBinDir, "aria2c.exe")); return true; }
                if (key == "7zip") { DeleteFileQuiet(Path.Combine(LocalBinDir, "7z.exe")); DeleteFileQuiet(Path.Combine(LocalBinDir, "7z.dll")); return true; }
                if (key == "pdfcpu") { DeleteFileQuiet(Path.Combine(LocalBinDir, "pdfcpu.exe")); return true; }
                if (key == "realesrgan")
                {
                    if (Directory.Exists(RealEsrganDir)) Directory.Delete(RealEsrganDir, true);
                    return true;
                }
                if (key == "whisper")
                {
                    if (Directory.Exists(WhisperDir)) Directory.Delete(WhisperDir, true);
                    return true;
                }
                if (key == "ffmpeg")
                {
                    if (Directory.Exists(LocalBinDir))
                    {
                        foreach (string f in Directory.GetFiles(LocalBinDir))
                        {
                            string fn = Path.GetFileName(f).ToLowerInvariant();
                            if (fn == "ffmpeg.exe" || fn == "ffprobe.exe" || fn.EndsWith(".dll")) DeleteFileQuiet(f);
                        }
                    }
                    return true;
                }
                if (key == "adobe")
                {
                    string adobeRoot = Path.Combine(AppDataDir, "adobe");
                    if (Directory.Exists(adobeRoot)) Directory.Delete(adobeRoot, true);
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static bool UninstallSystemPackageViaWinget(string key, out string outputMsg)
        {
            outputMsg = "";
            string[] ids = null;
            if (key == "yt-dlp") ids = new string[] { "yt-dlp.yt-dlp" };
            else if (key == "ffmpeg") ids = new string[] { "Gyan.FFmpeg", "yt-dlp.FFmpeg" };
            else if (key == "rclone") ids = new string[] { "Rclone.Rclone" };
            else if (key == "gallery-dl") ids = new string[] { "mikf.gallery-dl" };
            else if (key == "aria2") ids = new string[] { "aria2.aria2" };
            else if (key == "7zip") ids = new string[] { "7zip.7zip" };
            if (ids == null) { outputMsg = "Pacote sem identificador WinGet conhecido."; return false; }

            bool anyOk = false;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < ids.Length; i++)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("winget", "uninstall --id " + ids[i] + " --exact --silent --accept-source-agreements");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd();
                        string e = p.StandardError.ReadToEnd();
                        p.WaitForExit(45000);
                        if (p.ExitCode == 0) anyOk = true;
                        if (!string.IsNullOrWhiteSpace(o)) sb.AppendLine(o.Trim());
                        if (!string.IsNullOrWhiteSpace(e)) sb.AppendLine(e.Trim());
                    }
                }
                catch (Exception ex) { sb.AppendLine(ex.Message); }
            }
            outputMsg = sb.ToString().Trim();
            return anyOk;
        }

        private static void DeleteFileQuiet(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        public static string LegacyAppDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YTDlpSimple"); }
        }

        public static void MigrateLegacyAppDataIfNeeded()
        {
            try
            {
                string legacy = LegacyAppDataDir;
                string current = AppDataDir;
                if (!Directory.Exists(legacy)) return;

                if (!Directory.Exists(current))
                {
                    try
                    {
                        Directory.Move(legacy, current);
                        return;
                    }
                    catch { }
                    Directory.CreateDirectory(current);
                }

                // Merge any missing files (e.g. rclone.conf, bin\rclone.exe) without overwriting newer data
                string legacyRclone = Path.Combine(legacy, "rclone.conf");
                string currRclone = Path.Combine(current, "rclone.conf");
                if (File.Exists(legacyRclone) && !File.Exists(currRclone))
                {
                    try { File.Copy(legacyRclone, currRclone, false); } catch { }
                }

                string legacyCfg = Path.Combine(legacy, "config.txt");
                string currCfg = Path.Combine(current, "config.txt");
                if (File.Exists(legacyCfg))
                {
                    bool shouldCopyCfg = !File.Exists(currCfg);
                    if (!shouldCopyCfg)
                    {
                        try
                        {
                            string curTxt = File.ReadAllText(currCfg, Encoding.UTF8);
                            string legTxt = File.ReadAllText(legacyCfg, Encoding.UTF8);
                            if (curTxt.IndexOf("drive_email=", StringComparison.OrdinalIgnoreCase) < 0
                                && legTxt.IndexOf("drive_email=", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                shouldCopyCfg = true;
                            }
                        }
                        catch { }
                    }
                    if (shouldCopyCfg)
                    {
                        try { File.Copy(legacyCfg, currCfg, true); } catch { }
                    }
                }

                string legacyBin = Path.Combine(legacy, "bin");
                if (Directory.Exists(legacyBin))
                {
                    string newBin = Path.Combine(current, "bin");
                    if (!Directory.Exists(newBin)) Directory.CreateDirectory(newBin);
                    foreach (string f in Directory.GetFiles(legacyBin))
                    {
                        string dst = Path.Combine(newBin, Path.GetFileName(f));
                        if (!File.Exists(dst))
                        {
                            try { File.Copy(f, dst, false); } catch { }
                        }
                    }
                }
            }
            catch { }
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
        public static string GetRclonePath() { return ResolveToolPath("rclone.exe"); }
        public static string GetGalleryDlPath() { return ResolveToolPath("gallery-dl.exe"); }
        public static string GetAria2Path() { return ResolveToolPath("aria2c.exe"); }
        public static string GetSevenZipPath()
        {
            string local = Path.Combine(LocalBinDir, "7z.exe");
            if (File.Exists(local)) return local;
            string found = ResolveToolPath("7z.exe");
            if (!string.IsNullOrEmpty(found)) return found;
            string pf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip", "7z.exe");
            return File.Exists(pf) ? pf : null;
        }
        public static string GetPdfCpuPath() { return ResolveToolPath("pdfcpu.exe"); }

        public static bool IsArchiveFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".zip" || ext == ".7z" || ext == ".rar" || ext == ".tar" || ext == ".gz" || ext == ".tgz" || ext == ".xz" || ext == ".iso";
        }

        public static string GetRealEsrganPath()
        {
            string local = Path.Combine(RealEsrganDir, "realesrgan-ncnn-vulkan.exe");
            if (File.Exists(local)) return local;
            return ResolveToolPath("realesrgan-ncnn-vulkan.exe");
        }

        public static string GetWhisperExePath()
        {
            string local = Path.Combine(WhisperDir, "whisper-cli.exe");
            if (File.Exists(local)) return local;
            return ResolveToolPath("whisper-cli.exe");
        }

        public static string GetWhisperModelPath()
        {
            string local = Path.Combine(WhisperDir, "ggml-small-q5_1.bin");
            return File.Exists(local) ? local : null;
        }

        public static string BuildAria2Arguments(YtDlpJobOptions o)
        {
            List<string> args = new List<string>();
            args.Add("-x 16 -s 16 -k 1M -c --file-allocation=none --console-log-level=notice --summary-interval=1");
            args.Add("-d");
            args.Add(QuoteArg(o.Folder));
            if (!string.IsNullOrWhiteSpace(o.RateLimit))
            {
                args.Add("--max-overall-download-limit=" + o.RateLimit.Trim());
            }
            if (!string.IsNullOrWhiteSpace(o.ProxyUrl))
            {
                args.Add("--all-proxy=" + QuoteArg(o.ProxyUrl.Trim()));
            }
            args.Add(QuoteArg(o.Url));
            return string.Join(" ", args.ToArray());
        }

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

        public static bool IsDirectArchiveOrTorrentUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string s = url.Trim();
            if (s.StartsWith("magnet:?", StringComparison.OrdinalIgnoreCase)) return true;
            string clean = s.Split('?')[0].ToLowerInvariant();
            return clean.EndsWith(".torrent") || clean.EndsWith(".iso") || clean.EndsWith(".zip")
                || clean.EndsWith(".7z") || clean.EndsWith(".rar") || clean.EndsWith(".exe") || clean.EndsWith(".msi");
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

        public static string BuildGalleryDlArguments(YtDlpJobOptions o)
        {
            List<string> args = new List<string>();
            if (o.Preset != null && o.Preset.Key == "img_cbz")
            {
                args.Add("--cbz");
            }
            else if (o.Preset != null && o.Preset.Key == "img_zip")
            {
                args.Add("--zip");
            }
            // -d sets base destination dir so --cbz/--zip creates archives safely inside Folder
            args.Add("-d");
            args.Add(QuoteArg(o.Folder));
            if (!string.IsNullOrEmpty(o.CookiesBrowser) && o.CookiesBrowser != "none")
            {
                args.Add("--cookies-from-browser");
                args.Add(o.CookiesBrowser);
            }
            if (!string.IsNullOrWhiteSpace(o.RateLimit))
            {
                args.Add("--limit-rate");
                args.Add(QuoteArg(o.RateLimit.Trim()));
            }
            if (!string.IsNullOrWhiteSpace(o.ProxyUrl))
            {
                args.Add("--proxy");
                args.Add(QuoteArg(o.ProxyUrl.Trim()));
            }
            args.Add(QuoteArg(o.Url));
            return string.Join(" ", args.ToArray());
        }

        public static string GetCloudRemoteName(CloudProvider p)
        {
            if (p == CloudProvider.OneDrive) return "onedrive";
            if (p == CloudProvider.Dropbox) return "dropbox";
            if (p == CloudProvider.Zoho) return "zoho";
            return "gdrive";
        }

        public static string GetCloudDisplayName(CloudProvider p)
        {
            if (p == CloudProvider.OneDrive) return "OneDrive";
            if (p == CloudProvider.Dropbox) return "Dropbox";
            if (p == CloudProvider.Zoho) return "Zoho WorkDrive";
            return "Google Drive";
        }

        public static string GetCloudShortName(CloudProvider p)
        {
            if (p == CloudProvider.OneDrive) return "OneDrive";
            if (p == CloudProvider.Dropbox) return "Dropbox";
            if (p == CloudProvider.Zoho) return "Zoho";
            return "Google Drive";
        }

        public static string GetCloudKey(CloudProvider p)
        {
            return GetCloudRemoteName(p);
        }

        public static CloudProvider ParseCloudKey(string key)
        {
            if (string.Equals(key, "onedrive", StringComparison.OrdinalIgnoreCase)) return CloudProvider.OneDrive;
            if (string.Equals(key, "dropbox", StringComparison.OrdinalIgnoreCase)) return CloudProvider.Dropbox;
            if (string.Equals(key, "zoho", StringComparison.OrdinalIgnoreCase)) return CloudProvider.Zoho;
            return CloudProvider.GoogleDrive;
        }

        private static string GetRcloneConfigSection(string remoteName)
        {
            try
            {
                if (!File.Exists(RcloneConfigPath)) return "";
                string[] lines = File.ReadAllLines(RcloneConfigPath, Encoding.UTF8);
                string header = "[" + remoteName + "]";
                StringBuilder sb = new StringBuilder();
                bool inside = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                    {
                        if (inside) break;
                        if (string.Equals(trimmed, header, StringComparison.OrdinalIgnoreCase))
                        {
                            inside = true;
                        }
                        continue;
                    }
                    if (inside) sb.AppendLine(lines[i]);
                }
                return sb.ToString();
            }
            catch { return ""; }
        }

        public static bool IsRcloneCloudConnected(CloudProvider provider)
        {
            string sec = GetRcloneConfigSection(GetCloudRemoteName(provider));
            return !string.IsNullOrEmpty(sec) && sec.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsRcloneDriveConnected()
        {
            return IsRcloneCloudConnected(CloudProvider.GoogleDrive);
        }

        public static bool IsRcloneDriveReadOnly()
        {
            string sec = GetRcloneConfigSection("gdrive");
            return !string.IsNullOrEmpty(sec) && sec.IndexOf("drive.readonly", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static void DisconnectRcloneCloud(CloudProvider provider)
        {
            string remote = GetCloudRemoteName(provider);
            string rcloneExe = GetRclonePath();
            if (!string.IsNullOrEmpty(rcloneExe) && File.Exists(RcloneConfigPath))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(rcloneExe, "config delete " + remote + " --config " + QuoteArg(RcloneConfigPath));
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null) p.WaitForExit(5000);
                    }
                    return;
                }
                catch { }
            }
            RemoveRcloneSectionManual(remote);
        }

        private static void RemoveRcloneSectionManual(string remoteName)
        {
            try
            {
                if (!File.Exists(RcloneConfigPath)) return;
                string[] lines = File.ReadAllLines(RcloneConfigPath, Encoding.UTF8);
                string header = "[" + remoteName + "]";
                List<string> kept = new List<string>();
                bool skipping = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                    {
                        skipping = string.Equals(trimmed, header, StringComparison.OrdinalIgnoreCase);
                    }
                    if (!skipping) kept.Add(lines[i]);
                }
                File.WriteAllLines(RcloneConfigPath, kept.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        public static void DisconnectRcloneDrive()
        {
            DisconnectRcloneCloud(CloudProvider.GoogleDrive);
        }

        public static string FetchConnectedDriveEmail()
        {
            string email = TryQueryGoogleDriveEmailFromConf();
            if (!string.IsNullOrEmpty(email)) return email;

            if (RefreshRcloneTokenOnce()) return TryQueryGoogleDriveEmailFromConf();
            return "";
        }

        public static string FetchGoogleDriveItemName(string itemId)
        {
            long ignoredSize;
            return FetchGoogleDriveItemMeta(itemId, out ignoredSize);
        }

        public static string FetchGoogleDriveItemMeta(string itemId, out long fileSizeBytes)
        {
            fileSizeBytes = -1;
            if (string.IsNullOrWhiteSpace(itemId)) return "";
            string name = TryQueryGoogleDriveItemMetaFromConf(itemId, out fileSizeBytes);
            if (!string.IsNullOrEmpty(name)) return name;

            if (RefreshRcloneTokenOnce()) return TryQueryGoogleDriveItemMetaFromConf(itemId, out fileSizeBytes);
            return "";
        }

        public static string SanitizeFolderName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = (c == '/' || c == '\\' || c == ':');
                if (!bad)
                {
                    for (int j = 0; j < invalid.Length; j++)
                    {
                        if (c == invalid[j]) { bad = true; break; }
                    }
                }
                sb.Append(bad ? '_' : c);
            }
            return sb.ToString().Trim().TrimEnd('.');
        }

        private static bool RefreshRcloneTokenOnce()
        {
            string rcloneExe = GetRclonePath();
            if (string.IsNullOrEmpty(rcloneExe) || !File.Exists(RcloneConfigPath)) return false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(rcloneExe, "about gdrive: --json --config " + QuoteArg(RcloneConfigPath));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(8000);
                }
                return true;
            }
            catch { return false; }
        }

        private static string ReadAccessTokenFromConf()
        {
            try
            {
                string sec = GetRcloneConfigSection("gdrive");
                if (string.IsNullOrEmpty(sec)) return "";
                Match m = Regex.Match(sec, "\"access_token\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        private static string TryQueryGoogleDriveItemMetaFromConf(string itemId, out long fileSizeBytes)
        {
            fileSizeBytes = -1;
            try
            {
                string token = ReadAccessTokenFromConf();
                if (string.IsNullOrEmpty(token)) return "";

                string url = "https://www.googleapis.com/drive/v3/files/" + Uri.EscapeDataString(itemId) + "?fields=name,size&supportsAllDrives=true";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Headers["Authorization"] = "Bearer " + token;
                req.UserAgent = "SegundoAto-Hub/" + AppInfo.Version;
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream st = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(st, Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root != null)
                    {
                        if (root.ContainsKey("size") && root["size"] != null)
                        {
                            long sz;
                            if (long.TryParse(root["size"].ToString(), out sz) && sz >= 0) fileSizeBytes = sz;
                        }
                        if (root.ContainsKey("name") && root["name"] != null)
                        {
                            return root["name"].ToString().Trim();
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        private static string TryQueryGoogleDriveEmailFromConf()
        {
            try
            {
                string token = ReadAccessTokenFromConf();
                if (string.IsNullOrEmpty(token)) return "";

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/about?fields=user(emailAddress)");
                req.Method = "GET";
                req.Headers["Authorization"] = "Bearer " + token;
                req.UserAgent = "SegundoAto-Hub/" + AppInfo.Version;
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream st = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(st, Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root != null && root.ContainsKey("user"))
                    {
                        Dictionary<string, object> user = root["user"] as Dictionary<string, object>;
                        if (user != null && user.ContainsKey("emailAddress") && user["emailAddress"] != null)
                        {
                            return user["emailAddress"].ToString().Trim();
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        public static bool ParseGoogleDriveLink(string input, out string id, out bool isFile)
        {
            if (TryParseGoogleDriveUrlStrict(input, out id, out isFile)) return true;
            if (!string.IsNullOrWhiteSpace(input) && Regex.IsMatch(input.Trim(), @"^[A-Za-z0-9_-]{15,80}$"))
            {
                id = input.Trim();
                isFile = false;
                return true;
            }
            return false;
        }

        public static bool TryParseGoogleDriveUrlStrict(string input, out string id, out bool isFile)
        {
            id = "";
            isFile = false;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();

            Match mFolder = Regex.Match(s, @"drive\.google\.com/(?:drive/(?:u/\d+/|mobile/)?folders/)([A-Za-z0-9_-]{10,})", RegexOptions.IgnoreCase);
            if (mFolder.Success)
            {
                id = mFolder.Groups[1].Value;
                isFile = false;
                return true;
            }

            Match mFile = Regex.Match(s, @"drive\.google\.com/file/d/([A-Za-z0-9_-]{10,})", RegexOptions.IgnoreCase);
            if (mFile.Success)
            {
                id = mFile.Groups[1].Value;
                isFile = true;
                return true;
            }

            if (s.IndexOf("drive.google.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Match mQuery = Regex.Match(s, @"[?&]id=([A-Za-z0-9_-]{10,})", RegexOptions.IgnoreCase);
                if (mQuery.Success)
                {
                    id = mQuery.Groups[1].Value;
                    isFile = (s.IndexOf("/uc", StringComparison.OrdinalIgnoreCase) >= 0);
                    return true;
                }
            }

            return false;
        }

        public static bool IsLocalWindowsPath(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
            if (Regex.IsMatch(s, @"^[A-Za-z]:[\\/]")) return true;
            if (s.StartsWith(@"\\")) return true;
            try { return Directory.Exists(s); } catch { return false; }
        }

        public static bool IsZohoExternalPublicLink(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            return input.IndexOf("zohoexternal.com/external/", StringComparison.OrdinalIgnoreCase) >= 0
                || input.IndexOf("zohoexternal.", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsDropboxPublicShareLink(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            return Regex.IsMatch(input, @"dropbox\.com/(?:scl|sh|s)/", RegexOptions.IgnoreCase);
        }

        public static bool IsOneDrivePublicShareLink(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            return input.IndexOf("1drv.ms/", StringComparison.OrdinalIgnoreCase) >= 0
                || input.IndexOf("onedrive.live.com/", StringComparison.OrdinalIgnoreCase) >= 0
                || input.IndexOf("sharepoint.com/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool TryParseZohoFolderUrl(string input, out string folderId)
        {
            folderId = "";
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (IsZohoExternalPublicLink(s)) return false;
            Match m = Regex.Match(s, @"workdrive\.zoho\.[a-z.]+/(?:.*/)?folders?/([A-Za-z0-9_-]{8,})", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                folderId = m.Groups[1].Value;
                return true;
            }
            return false;
        }

        public static bool TryParseDropboxHomeUrl(string input, out string folderPath)
        {
            folderPath = "";
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            Match m = Regex.Match(s, @"dropbox\.com/home(?:/([^?#]*))?", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string rawPath = m.Groups[1].Success ? m.Groups[1].Value : "";
                folderPath = Uri.UnescapeDataString(rawPath).Trim('/');
                return true;
            }
            return false;
        }

        public static bool DetectCloudFromInput(string input, out CloudProvider provider)
        {
            provider = CloudProvider.GoogleDrive;
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s = input.Trim();
            if (s.IndexOf("drive.google.com", StringComparison.OrdinalIgnoreCase) >= 0 || s.StartsWith("gdrive:", StringComparison.OrdinalIgnoreCase))
            {
                provider = CloudProvider.GoogleDrive;
                return true;
            }
            if (s.IndexOf("workdrive.zoho.", StringComparison.OrdinalIgnoreCase) >= 0 || IsZohoExternalPublicLink(s) || s.StartsWith("zoho:", StringComparison.OrdinalIgnoreCase))
            {
                provider = CloudProvider.Zoho;
                return true;
            }
            if (s.IndexOf("dropbox.com/", StringComparison.OrdinalIgnoreCase) >= 0 || s.StartsWith("dropbox:", StringComparison.OrdinalIgnoreCase))
            {
                provider = CloudProvider.Dropbox;
                return true;
            }
            if (IsOneDrivePublicShareLink(s) || s.StartsWith("onedrive:", StringComparison.OrdinalIgnoreCase))
            {
                provider = CloudProvider.OneDrive;
                return true;
            }
            return false;
        }

        public static bool TryParseCloudTarget(CloudProvider selectedProvider, string rawInput, bool allowRelativePath,
            out CloudProvider resolvedProvider, out string remoteSpec, out string itemId, out string displayName, out bool isSingleFile, out string unsupportedError)
        {
            resolvedProvider = selectedProvider;
            remoteSpec = "";
            itemId = "";
            displayName = "";
            isSingleFile = false;
            unsupportedError = "";

            if (string.IsNullOrWhiteSpace(rawInput)) return false;
            string s = rawInput.Trim();
            if (IsLocalWindowsPath(s)) return false;

            if (IsZohoExternalPublicLink(s))
            {
                resolvedProvider = CloudProvider.Zoho;
                unsupportedError = "Link externo público do Zoho (zohoexternal.com) não funciona via CLI, mesmo conectado. Baixe pelo navegador ou use um link da sua conta (workdrive.zoho.com/folder/...).";
                return false;
            }
            if (IsDropboxPublicShareLink(s))
            {
                resolvedProvider = CloudProvider.Dropbox;
                unsupportedError = "Links públicos do Dropbox (/scl/ ou /sh/) não funcionam direto. Salve a pasta na sua conta e cole dropbox.com/home/... ou o caminho (ex: Pasta/Subpasta).";
                return false;
            }
            if (IsOneDrivePublicShareLink(s))
            {
                resolvedProvider = CloudProvider.OneDrive;
                unsupportedError = "Links públicos do OneDrive (1drv.ms) não funcionam direto. Adicione o atalho ao seu OneDrive e digite o caminho da pasta (ex: Projetos/Brutos).";
                return false;
            }

            // Google Drive strict URL (always recognized regardless of active provider chip)
            string gId;
            bool gFile;
            if (TryParseGoogleDriveUrlStrict(s, out gId, out gFile))
            {
                resolvedProvider = CloudProvider.GoogleDrive;
                itemId = gId;
                isSingleFile = gFile;
                remoteSpec = "gdrive,root_folder_id=" + gId + ":";
                return true;
            }

            // Zoho internal folder URL
            string zId;
            if (TryParseZohoFolderUrl(s, out zId))
            {
                resolvedProvider = CloudProvider.Zoho;
                itemId = zId;
                remoteSpec = "zoho,root_folder_id=" + zId + ":";
                displayName = "Zoho (" + zId.Substring(0, Math.Min(8, zId.Length)) + ")";
                return true;
            }

            // Dropbox /home/ URL
            string dbxPath;
            if (TryParseDropboxHomeUrl(s, out dbxPath))
            {
                resolvedProvider = CloudProvider.Dropbox;
                itemId = dbxPath;
                remoteSpec = "dropbox:" + dbxPath;
                displayName = ExtractRemoteLeafName(dbxPath, "Dropbox (Raiz)");
                return true;
            }

            // Explicit rclone prefix (gdrive:, onedrive:, dropbox:, zoho:)
            Match mPrefix = Regex.Match(s, @"^(gdrive|onedrive|dropbox|zoho):(.*)$", RegexOptions.IgnoreCase);
            if (mPrefix.Success)
            {
                resolvedProvider = ParseCloudKey(mPrefix.Groups[1].Value);
                string rel = mPrefix.Groups[2].Value.Trim().Replace('\\', '/').TrimStart('/');
                itemId = rel;
                remoteSpec = GetCloudRemoteName(resolvedProvider) + ":" + rel;
                displayName = ExtractRemoteLeafName(rel, GetCloudShortName(resolvedProvider) + " (Raiz)");
                return true;
            }

            // Any other unrecognized HTTP(S) URL
            if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                unsupportedError = "Link não suportado. Use Google Drive (link de pasta/arquivo), Zoho interno (workdrive.zoho.com/folder/...), Dropbox (/home/...) ou o caminho da pasta na nuvem.";
                return false;
            }

            // Google Drive bare ID fallback
            if (selectedProvider == CloudProvider.GoogleDrive)
            {
                if (ParseGoogleDriveLink(s, out gId, out gFile))
                {
                    resolvedProvider = CloudProvider.GoogleDrive;
                    itemId = gId;
                    isSingleFile = gFile;
                    remoteSpec = "gdrive,root_folder_id=" + gId + ":";
                    return true;
                }
                return false;
            }

            // Relative cloud folder path for OneDrive / Dropbox / Zoho (e.g. "Projetos/Brutos" or "/")
            if (allowRelativePath)
            {
                string rel = s.Replace('\\', '/').Trim().TrimStart('/');
                resolvedProvider = selectedProvider;
                itemId = rel;
                remoteSpec = GetCloudRemoteName(selectedProvider) + ":" + rel;
                displayName = ExtractRemoteLeafName(rel, GetCloudShortName(selectedProvider) + " (Raiz)");
                return true;
            }

            return false;
        }

        private static string ExtractRemoteLeafName(string relPath, string fallback)
        {
            if (string.IsNullOrWhiteSpace(relPath)) return fallback;
            string cleaned = relPath.Trim('/');
            if (string.IsNullOrEmpty(cleaned)) return fallback;
            int idx = cleaned.LastIndexOf('/');
            return (idx >= 0 && idx < cleaned.Length - 1) ? cleaned.Substring(idx + 1) : cleaned;
        }

        public static string BuildRcloneConnectArgs(CloudProvider provider)
        {
            if (provider == CloudProvider.OneDrive)
            {
                return "config create onedrive onedrive --no-output --config " + QuoteArg(RcloneConfigPath);
            }
            if (provider == CloudProvider.Dropbox)
            {
                return "config create dropbox dropbox --no-output --config " + QuoteArg(RcloneConfigPath);
            }
            if (provider == CloudProvider.Zoho)
            {
                return "config create zoho zoho region com --no-output --config " + QuoteArg(RcloneConfigPath);
            }
            return "config create gdrive drive scope drive --no-output --config " + QuoteArg(RcloneConfigPath);
        }

        public static string BuildRcloneConnectArgs()
        {
            return BuildRcloneConnectArgs(CloudProvider.GoogleDrive);
        }

        public static string BuildRcloneSizeArgs(string remoteSpec)
        {
            return "size --json --fast-list --config " + QuoteArg(RcloneConfigPath)
                + " " + QuoteArg(remoteSpec);
        }

        public static string BuildRcloneCopyArgs(RcloneJobOptions o)
        {
            List<string> args = new List<string>();
            int transfers = o.Transfers > 0 ? o.Transfers : 4;
            int checkers = Math.Max(8, transfers * 2);
            bool involvesGdrive = (o.SourceProvider == CloudProvider.GoogleDrive && o.Mode != RcloneTransferMode.PcToDrive)
                || (o.DestinationProvider == CloudProvider.GoogleDrive && o.Mode != RcloneTransferMode.DriveToPc);

            if (o.IsSingleFile && o.SourceProvider == CloudProvider.GoogleDrive && o.Mode != RcloneTransferMode.PcToDrive)
            {
                args.Add("backend copyid");
                args.Add("--config");
                args.Add(QuoteArg(RcloneConfigPath));
                args.Add("--stats=1s");
                args.Add("--stats-one-line");
                args.Add("--stats-log-level=NOTICE");
                args.Add("--drive-acknowledge-abuse");
                if (o.Mode == RcloneTransferMode.DriveToDrive)
                {
                    args.Add(o.DestinationProvider == CloudProvider.GoogleDrive
                        ? "--drive-server-side-across-configs"
                        : "--server-side-across-configs");
                }
                else if (!string.IsNullOrWhiteSpace(o.BwLimit))
                {
                    args.Add("--bwlimit");
                    args.Add(QuoteArg(o.BwLimit.Trim()));
                }
                args.Add("gdrive:");
                args.Add(QuoteArg(o.SourceDriveId));
                string destTarget = o.Mode == RcloneTransferMode.DriveToDrive
                    ? AppendRemoteSubfolder(o.DestinationRemoteSpec, "")
                    : (o.DestinationFolder.TrimEnd('\\', '/') + "/");
                args.Add(QuoteArg(destTarget));
                return string.Join(" ", args.ToArray());
            }

            args.Add("copy");
            args.Add("--config");
            args.Add(QuoteArg(RcloneConfigPath));
            args.Add("--transfers=" + transfers);
            args.Add("--checkers=" + checkers);
            args.Add("--fast-list");
            args.Add("--stats=1s");
            args.Add("--stats-one-line");
            args.Add("--stats-log-level=NOTICE");
            if (involvesGdrive)
            {
                args.Add("--drive-acknowledge-abuse");
            }
            if (o.Mode == RcloneTransferMode.DriveToDrive)
            {
                args.Add((o.SourceProvider == CloudProvider.GoogleDrive && o.DestinationProvider == CloudProvider.GoogleDrive)
                    ? "--drive-server-side-across-configs"
                    : "--server-side-across-configs");
            }
            else if (!string.IsNullOrWhiteSpace(o.BwLimit))
            {
                args.Add("--bwlimit");
                args.Add(QuoteArg(o.BwLimit.Trim()));
            }

            string srcSpec, dstSpec;
            BuildRcloneEndpoints(o, out srcSpec, out dstSpec);
            args.Add(QuoteArg(srcSpec));
            args.Add(QuoteArg(dstSpec));
            return string.Join(" ", args.ToArray());
        }

        public static string BuildRcloneCheckArgs(RcloneJobOptions o)
        {
            List<string> args = new List<string>();
            bool involvesGdrive = (o.SourceProvider == CloudProvider.GoogleDrive && o.Mode != RcloneTransferMode.PcToDrive)
                || (o.DestinationProvider == CloudProvider.GoogleDrive && o.Mode != RcloneTransferMode.DriveToPc);

            args.Add("check");
            args.Add("--config");
            args.Add(QuoteArg(RcloneConfigPath));
            args.Add("--one-way");
            args.Add("--fast-list");
            args.Add("--checkers=8");
            if (involvesGdrive)
            {
                args.Add("--drive-acknowledge-abuse");
            }

            string srcSpec, dstSpec;
            BuildRcloneEndpoints(o, out srcSpec, out dstSpec);
            args.Add(QuoteArg(srcSpec));
            args.Add(QuoteArg(dstSpec));
            return string.Join(" ", args.ToArray());
        }

        private static string AppendRemoteSubfolder(string remoteSpec, string sub)
        {
            string baseSpec = string.IsNullOrEmpty(remoteSpec) ? "gdrive:" : remoteSpec;
            if (string.IsNullOrEmpty(sub))
            {
                return baseSpec.EndsWith(":") ? (baseSpec + "/") : (baseSpec.TrimEnd('/') + "/");
            }
            return baseSpec.EndsWith(":") ? (baseSpec + sub) : (baseSpec.TrimEnd('/') + "/" + sub);
        }

        private static void BuildRcloneEndpoints(RcloneJobOptions o, out string srcSpec, out string dstSpec)
        {
            string sub = SanitizeFolderName(o.SubfolderName);
            string resolvedSrcRemote = !string.IsNullOrEmpty(o.SourceRemoteSpec)
                ? o.SourceRemoteSpec
                : ("gdrive,root_folder_id=" + o.SourceDriveId + ":");
            string resolvedDstRemote = !string.IsNullOrEmpty(o.DestinationRemoteSpec)
                ? o.DestinationRemoteSpec
                : ("gdrive,root_folder_id=" + o.DestinationDriveId + ":");

            if (o.Mode == RcloneTransferMode.PcToDrive)
            {
                srcSpec = o.SourceLocalPath;
                dstSpec = string.IsNullOrEmpty(sub) ? resolvedDstRemote : AppendRemoteSubfolder(resolvedDstRemote, sub);
            }
            else if (o.Mode == RcloneTransferMode.DriveToDrive)
            {
                srcSpec = resolvedSrcRemote;
                dstSpec = string.IsNullOrEmpty(sub) ? resolvedDstRemote : AppendRemoteSubfolder(resolvedDstRemote, sub);
            }
            else
            {
                srcSpec = resolvedSrcRemote;
                dstSpec = string.IsNullOrEmpty(sub) ? o.DestinationFolder : Path.Combine(o.DestinationFolder, sub);
            }
        }

        public static long GetAvailableDiskSpace(string folderPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(folderPath)) return -1;
                string root = Path.GetPathRoot(Path.GetFullPath(folderPath.Trim()));
                if (string.IsNullOrEmpty(root)) return -1;
                DriveInfo di = new DriveInfo(root);
                return di.IsReady ? di.AvailableFreeSpace : -1;
            }
            catch { return -1; }
        }

        public static string FormatBytesReadable(long bytes)
        {
            if (bytes < 0) return "—";
            if (bytes < 1024L) return bytes + " B";
            if (bytes < 1048576L) return string.Format(CultureInfo.InvariantCulture, "{0:0.0} KB", bytes / 1024.0);
            if (bytes < 1073741824L) return string.Format(CultureInfo.InvariantCulture, "{0:0.0} MB", bytes / 1048576.0);
            if (bytes < 1099511627776L) return string.Format(CultureInfo.InvariantCulture, "{0:0.00} GB", bytes / 1073741824.0);
            return string.Format(CultureInfo.InvariantCulture, "{0:0.00} TB", bytes / 1099511627776.0);
        }

        public static string FormatElapsedDuration(TimeSpan elapsed)
        {
            if (elapsed.TotalSeconds < 1.0) return "< 1s";
            int totalSec = (int)Math.Round(elapsed.TotalSeconds);
            int hours = totalSec / 3600;
            int mins = (totalSec % 3600) / 60;
            int secs = totalSec % 60;
            if (hours > 0) return string.Format("{0}h {1:00}m {2:00}s", hours, mins, secs);
            if (mins > 0) return string.Format("{0}m {1:00}s", mins, secs);
            return string.Format("{0}s", secs);
        }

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
}
