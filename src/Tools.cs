using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace YtDlpSimple
{
    static partial class ToolManager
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

        public static long GetDirectorySizeBytes(string dir)
        {
            long total = 0;
            try
            {
                if (!Directory.Exists(dir)) return 0;
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return total;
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
                p.SizeBytes = GetDirectorySizeBytes(dir);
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
                p.SizeBytes = GetDirectorySizeBytes(AdobeHostDir);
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
