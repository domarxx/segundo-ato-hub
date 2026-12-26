using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace YtDlpSimple
{
    static partial class ToolManager
    {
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
    }
}
