using System;
using System.Collections.Generic;
using System.IO;

namespace YtDlpSimple
{
    static partial class ToolManager
    {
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

        public static bool IsDirectArchiveOrTorrentUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string s = url.Trim();
            if (s.StartsWith("magnet:?", StringComparison.OrdinalIgnoreCase)) return true;
            string clean = s.Split('?')[0].ToLowerInvariant();
            return clean.EndsWith(".torrent") || clean.EndsWith(".iso") || clean.EndsWith(".zip")
                || clean.EndsWith(".7z") || clean.EndsWith(".rar") || clean.EndsWith(".exe") || clean.EndsWith(".msi");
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
    }
}
