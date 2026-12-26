using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private int ConvertImageToWebp(string ffmpegExe, string src, string dst, string qualKey, string resKey, string rotKey)
        {
            FfmpegJobOptions imgJob = new FfmpegJobOptions();
            imgJob.InputFile = src;
            imgJob.OutputFile = dst;
            imgJob.Format = new ConvertFormatPreset("i_webp", "WEBP", "webp", false, false, false, false, true, false);
            imgJob.QualityKey = qualKey;
            imgJob.ResolutionKey = resKey;
            imgJob.RotationKey = rotKey;
            return RunToolProcess(ffmpegExe, ToolManager.BuildFfmpegArguments(imgJob), null, null);
        }

        private int PackImagesToCbz(List<string> images, string outCbz, string qualKey, string resKey, string rotKey, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            string outDir = Path.Combine(Path.GetTempPath(), "sato_cbzpack_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(outDir);
                for (int i = 0; i < images.Count && !_cancelRequested; i++)
                {
                    string src = images[i];
                    string pageName = string.Format("{0:0000}_{1}.webp", i + 1, Path.GetFileNameWithoutExtension(src));
                    string dst = Path.Combine(outDir, pageName);
                    if (ConvertImageToWebp(ffmpegExe, src, dst, qualKey, resKey, rotKey) != 0)
                    {
                        File.Copy(src, Path.Combine(outDir, string.Format("{0:0000}_{1}", i + 1, Path.GetFileName(src))), true);
                    }
                    int cur = i + 1;
                    int tot = images.Count;
                    RunOnUi(delegate
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(99.0, cur * 100.0 / tot);
                        SetStatus(string.Format("Empacotando CBZ ({0}/{1} páginas)...", cur, tot), false);
                    });
                }
                if (_cancelRequested) return -1;
                if (File.Exists(outCbz)) File.Delete(outCbz);
                System.IO.Compression.ZipFile.CreateFromDirectory(outDir, outCbz, System.IO.Compression.CompressionLevel.Optimal, false);
                return 0;
            }
            catch (Exception ex) { lastError = ex.Message; return -1; }
            finally
            {
                try { if (Directory.Exists(outDir)) Directory.Delete(outDir, true); } catch { }
            }
        }

        private int OptimizeCbzArchive(string inCbz, string outCbz, string qualKey, string resKey, string rotKey, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            string workDir = Path.Combine(Path.GetTempPath(), "sato_cbz_" + Guid.NewGuid().ToString("N"));
            string extractDir = Path.Combine(workDir, "in");
            string outDir = Path.Combine(workDir, "out");
            try
            {
                Directory.CreateDirectory(extractDir);
                Directory.CreateDirectory(outDir);
                System.IO.Compression.ZipFile.ExtractToDirectory(inCbz, extractDir);

                string[] files = Directory.GetFiles(extractDir, "*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                int done = 0;
                for (int i = 0; i < files.Length && !_cancelRequested; i++)
                {
                    string src = files[i];
                    string rel = src.Substring(extractDir.Length).TrimStart('\\', '/');
                    bool isImg = ToolManager.IsImageFile(src);
                    string dstRel = isImg ? Path.ChangeExtension(rel, ".webp") : rel;
                    string dst = Path.Combine(outDir, dstRel);
                    string dstParent = Path.GetDirectoryName(dst);
                    if (!Directory.Exists(dstParent)) Directory.CreateDirectory(dstParent);

                    if (isImg)
                    {
                        if (ConvertImageToWebp(ffmpegExe, src, dst, qualKey, resKey, rotKey) != 0)
                        {
                            File.Copy(src, Path.Combine(outDir, rel), true);
                        }
                    }
                    else
                    {
                        File.Copy(src, dst, true);
                    }

                    done++;
                    double pct = files.Length > 0 ? (done * 100.0 / files.Length) : 100.0;
                    int cur = done;
                    int tot = files.Length;
                    RunOnUi(delegate
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(99.0, pct);
                        SetStatus(string.Format("{0}Otimizando CBZ ({1}/{2} páginas)...", prefix, cur, tot), false);
                    });
                }

                if (_cancelRequested) return -1;
                if (File.Exists(outCbz)) File.Delete(outCbz);
                System.IO.Compression.ZipFile.CreateFromDirectory(outDir, outCbz, System.IO.Compression.CompressionLevel.Optimal, false);
                return 0;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                return -1;
            }
            finally
            {
                try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
            }
        }
        private static Bitmap ResizeSquareHighQuality(Image src, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float scale = Math.Min((float)size / src.Width, (float)size / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                int x = (size - w) / 2;
                int y = (size - h) / 2;
                g.DrawImage(src, x, y, w, h);
            }
            return bmp;
        }

        private int GenerateTwitchEmotesNative(string inFile, string outDir, out string err)
        {
            err = "";
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(inFile);
                int[] sizes = new int[] { 112, 56, 28 };
                using (Image src = Image.FromFile(inFile))
                {
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int sz = sizes[i];
                        string dest = Path.Combine(outDir, string.Format("{0}_emote_{1}x{1}.png", baseName, sz));
                        using (Bitmap bmp = ResizeSquareHighQuality(src, sz))
                        {
                            bmp.Save(dest, ImageFormat.Png);
                        }
                        string savedPath = dest;
                        RunOnUi(delegate { AppendLog("Salvo Emote Twitch: " + savedPath); });
                    }
                }
                return 0;
            }
            catch (Exception ex) { err = ex.Message; return -1; }
        }

        private int GenerateFaviconPackNative(string inFile, string outDir, out string err)
        {
            err = "";
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(inFile);
                string packDir = Path.Combine(outDir, "favicons_" + baseName);
                if (!Directory.Exists(packDir)) Directory.CreateDirectory(packDir);

                using (Image src = Image.FromFile(inFile))
                {
                    // Multi-resolution favicon.ico (PNG-encoded ICO entries)
                    int[] icoSizes = new int[] { 16, 32, 48, 64, 128, 256 };
                    List<byte[]> pngChunks = new List<byte[]>();
                    for (int i = 0; i < icoSizes.Length; i++)
                    {
                        using (Bitmap bmp = ResizeSquareHighQuality(src, icoSizes[i]))
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            pngChunks.Add(ms.ToArray());
                        }
                    }

                    string icoPath = Path.Combine(packDir, "favicon.ico");
                    using (FileStream fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
                    using (BinaryWriter bw = new BinaryWriter(fs))
                    {
                        bw.Write((ushort)0);
                        bw.Write((ushort)1);
                        bw.Write((ushort)icoSizes.Length);
                        int offset = 6 + (16 * icoSizes.Length);
                        for (int i = 0; i < icoSizes.Length; i++)
                        {
                            int s = icoSizes[i];
                            bw.Write((byte)(s >= 256 ? 0 : s));
                            bw.Write((byte)(s >= 256 ? 0 : s));
                            bw.Write((byte)0);
                            bw.Write((byte)0);
                            bw.Write((ushort)1);
                            bw.Write((ushort)32);
                            bw.Write(pngChunks[i].Length);
                            bw.Write(offset);
                            offset += pngChunks[i].Length;
                        }
                        for (int i = 0; i < pngChunks.Count; i++) bw.Write(pngChunks[i]);
                    }

                    int[] appSizes = new int[] { 180, 192, 512 };
                    string[] appNames = new string[] { "apple-touch-icon.png", "icon-192.png", "icon-512.png" };
                    for (int i = 0; i < appSizes.Length; i++)
                    {
                        using (Bitmap bmp = ResizeSquareHighQuality(src, appSizes[i]))
                        {
                            bmp.Save(Path.Combine(packDir, appNames[i]), ImageFormat.Png);
                        }
                    }

                    string htmlSnippet = "<link rel=\"icon\" href=\"/favicon.ico\" sizes=\"any\">\r\n" +
                        "<link rel=\"apple-touch-icon\" href=\"/apple-touch-icon.png\">\r\n" +
                        "<!-- PWA: icon-192.png e icon-512.png inclusos -->\r\n";
                    File.WriteAllText(Path.Combine(packDir, "favicon-snippet.html"), htmlSnippet, new UTF8Encoding(false));
                }

                RunOnUi(delegate { AppendLog("Pacote Favicon + App Icons salvo em: " + packDir); });
                return 0;
            }
            catch (Exception ex) { err = ex.Message; return -1; }
        }
    }
}
