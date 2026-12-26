using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace YtDlpSimple
{
    static class AppInfo
    {
        public const string Name = "Segundo Ato Hub";
        public const string Version = "5.0.2";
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
}
