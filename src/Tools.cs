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
        public const string Version = "3.0.0";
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

    enum RcloneTransferMode
    {
        DriveToPc,
        DriveToDrive,
        PcToDrive
    }

    class RcloneJobOptions
    {
        public RcloneTransferMode Mode;
        public string SourceDriveId;
        public string SourceLocalPath;
        public bool IsSingleFile;
        public string DestinationFolder;
        public string DestinationDriveId;
        public string SubfolderName;
        public int Transfers;
        public string BwLimit;
    }

    static class ToolManager
    {
        public const string YtDlpRepoUrl = "https://github.com/yt-dlp/yt-dlp";
        public const string YtDlpDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        public const string FfmpegRepoUrl = "https://github.com/yt-dlp/FFmpeg-Builds";
        public const string FfmpegDownloadUrl = "https://github.com/yt-dlp/FFmpeg-Builds/releases/latest/download/ffmpeg-master-latest-win64-gpl-shared.zip";
        public const string RcloneRepoUrl = "https://github.com/rclone/rclone";
        public const string RcloneDownloadUrl = "https://downloads.rclone.org/rclone-current-windows-amd64.zip";

        public static string RcloneConfigPath
        {
            get { return Path.Combine(AppDataDir, "rclone.conf"); }
        }

        public static string AppDataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SegundoAtoHub"); }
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
                if (!Directory.Exists(legacy) || Directory.Exists(current)) return;

                try
                {
                    Directory.Move(legacy, current);
                    return;
                }
                catch { }

                Directory.CreateDirectory(current);
                foreach (string name in new string[] { "config.txt", "rclone.conf" })
                {
                    string src = Path.Combine(legacy, name);
                    if (File.Exists(src))
                    {
                        try { File.Copy(src, Path.Combine(current, name), true); } catch { }
                    }
                }
                string legacyBin = Path.Combine(legacy, "bin");
                if (Directory.Exists(legacyBin))
                {
                    string newBin = Path.Combine(current, "bin");
                    Directory.CreateDirectory(newBin);
                    foreach (string f in Directory.GetFiles(legacyBin))
                    {
                        try { File.Copy(f, Path.Combine(newBin, Path.GetFileName(f)), true); } catch { }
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

        public static bool IsRcloneDriveConnected()
        {
            try
            {
                if (!File.Exists(RcloneConfigPath)) return false;
                string txt = File.ReadAllText(RcloneConfigPath, Encoding.UTF8);
                return txt.IndexOf("[gdrive]", StringComparison.OrdinalIgnoreCase) >= 0
                    && txt.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        public static bool IsRcloneDriveReadOnly()
        {
            try
            {
                if (!File.Exists(RcloneConfigPath)) return false;
                string txt = File.ReadAllText(RcloneConfigPath, Encoding.UTF8);
                return txt.IndexOf("drive.readonly", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        public static void DisconnectRcloneDrive()
        {
            try { if (File.Exists(RcloneConfigPath)) File.Delete(RcloneConfigPath); } catch { }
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
                if (!File.Exists(RcloneConfigPath)) return "";
                string txt = File.ReadAllText(RcloneConfigPath, Encoding.UTF8);
                Match m = Regex.Match(txt, "\"access_token\"\\s*:\\s*\"([^\"]+)\"");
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

        public static string BuildRcloneConnectArgs()
        {
            return "config create gdrive drive scope drive --no-output --config " + QuoteArg(RcloneConfigPath);
        }

        public static string BuildRcloneSizeArgs(string folderId)
        {
            return "size --json --fast-list --config " + QuoteArg(RcloneConfigPath)
                + " " + QuoteArg("gdrive,root_folder_id=" + folderId + ":");
        }

        public static string BuildRcloneCopyArgs(RcloneJobOptions o)
        {
            List<string> args = new List<string>();
            int transfers = o.Transfers > 0 ? o.Transfers : 4;
            int checkers = Math.Max(8, transfers * 2);

            if (o.IsSingleFile && o.Mode != RcloneTransferMode.PcToDrive)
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
                    args.Add("--drive-server-side-across-configs");
                }
                else if (!string.IsNullOrWhiteSpace(o.BwLimit))
                {
                    args.Add("--bwlimit");
                    args.Add(QuoteArg(o.BwLimit.Trim()));
                }
                args.Add("gdrive:");
                args.Add(QuoteArg(o.SourceDriveId));
                string destTarget = o.Mode == RcloneTransferMode.DriveToDrive
                    ? ("gdrive,root_folder_id=" + o.DestinationDriveId + ":/")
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
            args.Add("--drive-acknowledge-abuse");
            if (o.Mode == RcloneTransferMode.DriveToDrive)
            {
                args.Add("--drive-server-side-across-configs");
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
            args.Add("check");
            args.Add("--config");
            args.Add(QuoteArg(RcloneConfigPath));
            args.Add("--one-way");
            args.Add("--fast-list");
            args.Add("--checkers=8");
            args.Add("--drive-acknowledge-abuse");

            string srcSpec, dstSpec;
            BuildRcloneEndpoints(o, out srcSpec, out dstSpec);
            args.Add(QuoteArg(srcSpec));
            args.Add(QuoteArg(dstSpec));
            return string.Join(" ", args.ToArray());
        }

        private static void BuildRcloneEndpoints(RcloneJobOptions o, out string srcSpec, out string dstSpec)
        {
            string sub = SanitizeFolderName(o.SubfolderName);
            if (o.Mode == RcloneTransferMode.PcToDrive)
            {
                srcSpec = o.SourceLocalPath;
                dstSpec = "gdrive,root_folder_id=" + o.DestinationDriveId + ":" + (string.IsNullOrEmpty(sub) ? "" : sub);
            }
            else if (o.Mode == RcloneTransferMode.DriveToDrive)
            {
                srcSpec = "gdrive,root_folder_id=" + o.SourceDriveId + ":";
                dstSpec = "gdrive,root_folder_id=" + o.DestinationDriveId + ":" + (string.IsNullOrEmpty(sub) ? "" : sub);
            }
            else
            {
                srcSpec = "gdrive,root_folder_id=" + o.SourceDriveId + ":";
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
}
