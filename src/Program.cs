using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Xml;

[assembly: AssemblyTitle("Segundo Ato YTDLP Simple")]
[assembly: AssemblyProduct("Segundo Ato YTDLP Simple")]
[assembly: AssemblyDescription("Interface grafica minimalista Segundo Ato para yt-dlp")]
[assembly: AssemblyCompany("Segundo Ato")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace YtDlpSimple
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            // Enable TLS 1.2 for GitHub downloads on .NET Framework 4.x
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            BrandAssets.Init();

            bool testSetupDialog = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--test-setup", StringComparison.OrdinalIgnoreCase))
                    {
                        testSetupDialog = true;
                    }
                }
            }

            if (testSetupDialog)
            {
                using (DependencyPromptForm dlg = new DependencyPromptForm(true, true, ToolManager.LocalBinDir))
                {
                    dlg.ShowDialog();
                }
                return;
            }

            Application.Run(new MainForm());
        }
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
            // 1. Portable bin\ next to .exe
            if (!string.IsNullOrEmpty(PortableBinDir))
            {
                string portable = Path.Combine(PortableBinDir, exeName);
                if (File.Exists(portable)) return portable;
            }

            // 2. AppData bin\ (auto-downloaded)
            string local = Path.Combine(LocalBinDir, exeName);
            if (File.Exists(local)) return local;

            // 3. System PATH
            string fromPath = FindInPath(exeName);
            if (!string.IsNullOrEmpty(fromPath)) return fromPath;

            return null;
        }

        public static string GetYtDlpPath()
        {
            return ResolveToolPath("yt-dlp.exe");
        }

        public static string GetFfmpegPath()
        {
            return ResolveToolPath("ffmpeg.exe");
        }

        public static string GetLocalFfmpegDirIfNeeded()
        {
            if (!string.IsNullOrEmpty(PortableBinDir) && File.Exists(Path.Combine(PortableBinDir, "ffmpeg.exe")))
            {
                return PortableBinDir;
            }
            if (File.Exists(Path.Combine(LocalBinDir, "ffmpeg.exe")))
            {
                return LocalBinDir;
            }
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
                        if (lines.Length > 0 && File.Exists(lines[0].Trim()))
                        {
                            return lines[0].Trim();
                        }
                    }
                }
            }
            catch { }
            return null;
        }
    }

    class DependencyPromptForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;

        public DependencyPromptForm(bool missingYtDlp, bool missingFfmpeg, string targetDir)
        {
            SuspendLayout();
            Text = "Segundo Ato YTDLP Simple · Componentes necessários";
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
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            int margin = 24;
            int contentW = 472;
            int fullW = contentW + (margin * 2);

            // Top brand bar
            Panel topBar = new Panel();
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(fullW, 56);
            topBar.BackColor = BrandTheme.HeaderBg;
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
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
            lblIntro.Text = "Este aplicativo é apenas uma interface gráfica. O motor responsável pelos downloads por trás dele é o projeto open-source yt-dlp (com apoio do FFmpeg para juntar vídeo+áudio e converter formatos).";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 58);
            Controls.Add(lblIntro);

            y += 66;

            // Missing items card
            Panel card = new Panel();
            card.Location = new Point(margin, y);
            card.BackColor = BrandTheme.Surface;
            card.Padding = new Padding(14, 12, 14, 12);

            int cyCard = 12;
            Label lblCardTitle = new Label();
            lblCardTitle.Text = "O QUE SERÁ BAIXADO AUTOMATICAMENTE:";
            lblCardTitle.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
            lblCardTitle.ForeColor = BrandTheme.Accent;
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
                l1.AutoSize = true;
                l1.Location = new Point(14, cyCard);
                card.Controls.Add(l1);
                cyCard += 22;
            }

            if (missingFfmpeg)
            {
                Label l2 = new Label();
                l2.Text = "• FFmpeg (~88 MB) — conversão de formatos (MP4, MP3, WAV...)";
                l2.Font = BrandAssets.CreateBodyFont(8.8f, FontStyle.Regular);
                l2.ForeColor = BrandTheme.Foreground;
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
            lblDest.Location = new Point(14, cyCard);
            lblDest.Size = new Size(contentW - 28, 34);
            card.Controls.Add(lblDest);
            cyCard += 42;

            card.Size = new Size(contentW, cyCard);
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen p = new Pen(BrandTheme.Border, 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1);
                }
            };
            Controls.Add(card);

            y += card.Height + 16;

            // Official GitHub links section
            Label lblLinksTitle = new Label();
            lblLinksTitle.Text = "REPOSITÓRIOS OFICIAIS NO GITHUB (CONFIRA ANTES DE INSTALAR):";
            lblLinksTitle.Font = BrandAssets.CreateBodyFont(7.5f, FontStyle.Bold);
            lblLinksTitle.ForeColor = BrandTheme.MutedForeground;
            lblLinksTitle.AutoSize = true;
            lblLinksTitle.Location = new Point(margin, y);
            Controls.Add(lblLinksTitle);
            y += 20;

            LinkLabel lnkYtDlp = CreateGithubLink("yt-dlp  →  " + ToolManager.YtDlpRepoUrl, ToolManager.YtDlpRepoUrl, margin, y);
            Controls.Add(lnkYtDlp);
            y += 22;

            if (missingFfmpeg)
            {
                LinkLabel lnkFfmpeg = CreateGithubLink("FFmpeg  →  " + ToolManager.FfmpegRepoUrl, ToolManager.FfmpegRepoUrl, margin, y);
                Controls.Add(lnkFfmpeg);
                y += 24;
            }
            else
            {
                y += 6;
            }

            y += 10;

            // Buttons row
            int gap = 10;
            int cancelW = 132;
            int okW = contentW - cancelW - gap;

            PillButton btnOk = new PillButton();
            btnOk.Text = "OK, BAIXAR AGORA";
            btnOk.ButtonStyle = PillButtonStyle.Accent;
            btnOk.UseDisplayFont = true;
            btnOk.Location = new Point(margin, y);
            btnOk.Size = new Size(okW, 42);
            btnOk.Click += delegate
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnOk);

            PillButton btnCancel = new PillButton();
            btnCancel.Text = "Desistir";
            btnCancel.ButtonStyle = PillButtonStyle.Secondary;
            btnCancel.Location = new Point(margin + okW + gap, y);
            btnCancel.Size = new Size(cancelW, 42);
            btnCancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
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
            lnk.BackColor = BrandTheme.Background;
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

    static class BrandTheme
    {
        // Exact Site Segundo Ato palette (src/index.css + logo2ato.svg)
        public static readonly Color Background = Color.FromArgb(0, 0, 0);          // --background: 0 0% 0%
        public static readonly Color HeaderBg = Color.FromArgb(10, 10, 10);         // elevated pure dark
        public static readonly Color Surface = Color.FromArgb(20, 20, 20);          // --card: ~8-10%
        public static readonly Color Secondary = Color.FromArgb(30, 30, 30);        // --secondary: ~12-15%
        public static readonly Color SecondaryHover = Color.FromArgb(42, 42, 42);
        public static readonly Color Border = Color.FromArgb(46, 46, 46);           // --border: ~18-20%
        public static readonly Color BorderSubtle = Color.FromArgb(32, 32, 32);
        public static readonly Color Foreground = Color.FromArgb(250, 250, 250);    // --foreground: 0 0% 98%
        public static readonly Color MutedForeground = Color.FromArgb(153, 153, 153); // --muted-foreground: 0 0% 60%
        public static readonly Color Accent = Color.FromArgb(225, 29, 59);          // #E11D3B (hsl 351 78% 49%)
        public static readonly Color AccentHover = Color.FromArgb(200, 22, 50);
        public static readonly Color AccentPressed = Color.FromArgb(172, 18, 42);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);
        public static readonly Color ErrorText = Color.FromArgb(255, 92, 114);
        public static readonly Color LogBg = Color.FromArgb(11, 11, 11);
    }

    static class SvgPathParser
    {
        private static readonly Regex TokenRegex = new Regex(
            @"[MmLlHhVvCcSsZz]|[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?",
            RegexOptions.Compiled);

        public static GraphicsPath Parse(string d)
        {
            GraphicsPath path = new GraphicsPath(FillMode.Alternate);
            if (string.IsNullOrEmpty(d)) return path;

            MatchCollection matches = TokenRegex.Matches(d);
            List<string> tokens = new List<string>(matches.Count);
            foreach (Match m in matches) tokens.Add(m.Value);

            int i = 0;
            char cmd = ' ';
            char prevCmd = ' ';
            float cx = 0f, cy = 0f;
            float sx = 0f, sy = 0f;
            float prevCtrlX = 0f, prevCtrlY = 0f;

            while (i < tokens.Count)
            {
                string tok = tokens[i];
                if (tok.Length == 1 && char.IsLetter(tok[0]))
                {
                    cmd = tok[0];
                    i++;
                    if (cmd == 'Z' || cmd == 'z')
                    {
                        path.CloseFigure();
                        cx = sx;
                        cy = sy;
                        prevCmd = cmd;
                        continue;
                    }
                }
                else
                {
                    if (cmd == 'M') cmd = 'L';
                    else if (cmd == 'm') cmd = 'l';
                }

                switch (cmd)
                {
                    case 'M':
                    case 'm':
                    {
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'm') { x += cx; y += cy; }
                        path.StartFigure();
                        cx = x; cy = y;
                        sx = x; sy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'L':
                    case 'l':
                    {
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'l') { x += cx; y += cy; }
                        path.AddLine(cx, cy, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'H':
                    case 'h':
                    {
                        float x = ReadFloat(tokens, ref i);
                        if (cmd == 'h') x += cx;
                        path.AddLine(cx, cy, x, cy);
                        cx = x;
                        prevCmd = cmd;
                        break;
                    }
                    case 'V':
                    case 'v':
                    {
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'v') y += cy;
                        path.AddLine(cx, cy, cx, y);
                        cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'C':
                    case 'c':
                    {
                        float x1 = ReadFloat(tokens, ref i);
                        float y1 = ReadFloat(tokens, ref i);
                        float x2 = ReadFloat(tokens, ref i);
                        float y2 = ReadFloat(tokens, ref i);
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'c')
                        {
                            x1 += cx; y1 += cy;
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        prevCtrlX = x2; prevCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'S':
                    case 's':
                    {
                        float x1, y1;
                        if (prevCmd == 'C' || prevCmd == 'c' || prevCmd == 'S' || prevCmd == 's')
                        {
                            x1 = 2f * cx - prevCtrlX;
                            y1 = 2f * cy - prevCtrlY;
                        }
                        else
                        {
                            x1 = cx;
                            y1 = cy;
                        }
                        float x2 = ReadFloat(tokens, ref i);
                        float y2 = ReadFloat(tokens, ref i);
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 's')
                        {
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        prevCtrlX = x2; prevCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    default:
                        i++;
                        break;
                }
            }

            return path;
        }

        private static float ReadFloat(List<string> tokens, ref int idx)
        {
            if (idx >= tokens.Count) return 0f;
            float val;
            if (!float.TryParse(tokens[idx], NumberStyles.Float, CultureInfo.InvariantCulture, out val))
            {
                val = 0f;
            }
            idx++;
            return val;
        }
    }

    static class BrandAssets
    {
        private static PrivateFontCollection _pfc;
        private static FontFamily _urbanistFamily;
        private static string _bodyFontName = "Segoe UI";
        private static IntPtr _fontMemPtr = IntPtr.Zero;

        // Official SegundoAto_Negativo_Alt.svg parsed vector paths (viewBox 0 0 834.59 302.85)
        private static List<GraphicsPath> _officialLogoWhitePaths = new List<GraphicsPath>();
        private static GraphicsPath _officialLogoRedMarkPath = null;
        public const float OfficialLogoViewW = 834.59f;
        public const float OfficialLogoViewH = 302.85f;
        public const float OfficialLogoPivotX = 777.9f;
        public const float OfficialLogoPivotY = 87.9f;

        public static void Init()
        {
            // Detect Poppins on system
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    foreach (FontFamily ff in ifc.Families)
                    {
                        if (string.Equals(ff.Name, "Poppins", StringComparison.OrdinalIgnoreCase))
                        {
                            _bodyFontName = ff.Name;
                            break;
                        }
                    }
                }
            }
            catch { }

            // Load embedded Urbanist-Black.ttf
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("Urbanist-Black.ttf"))
                {
                    if (stream != null)
                    {
                        byte[] data = new byte[stream.Length];
                        stream.Read(data, 0, data.Length);
                        _fontMemPtr = Marshal.AllocCoTaskMem(data.Length);
                        Marshal.Copy(data, 0, _fontMemPtr, data.Length);
                        _pfc = new PrivateFontCollection();
                        _pfc.AddMemoryFont(_fontMemPtr, data.Length);
                        if (_pfc.Families.Length > 0)
                        {
                            _urbanistFamily = _pfc.Families[0];
                        }
                    }
                }
            }
            catch { }

            // Load official SegundoAto_Negativo_Alt.svg from embedded resource
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("SegundoAto_Negativo_Alt.svg"))
                {
                    if (stream != null)
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.Load(stream);
                        XmlNodeList pathNodes = doc.GetElementsByTagName("path");
                        foreach (XmlNode node in pathNodes)
                        {
                            if (node.Attributes == null || node.Attributes["d"] == null) continue;
                            string d = node.Attributes["d"].Value;
                            string cls = node.Attributes["class"] != null ? node.Attributes["class"].Value : "";
                            bool isRedMark = (cls == "st1") || (node.ParentNode != null && node.ParentNode.Attributes != null && node.ParentNode.Attributes["id"] != null && node.ParentNode.Attributes["id"].Value == "o1");
                            GraphicsPath gp = SvgPathParser.Parse(d);
                            if (isRedMark)
                            {
                                _officialLogoRedMarkPath = gp;
                            }
                            else
                            {
                                _officialLogoWhitePaths.Add(gp);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public static void DrawOfficialLogo(Graphics g, float x, float y, float height, float markAngleDeg)
        {
            if (_officialLogoWhitePaths.Count == 0 || _officialLogoRedMarkPath == null)
            {
                // Fallback to mark only if resource missing
                DrawSegundoAtoMark(g, x + height / 2f, y + height / 2f, height, markAngleDeg, BrandTheme.Accent);
                return;
            }

            float scale = height / OfficialLogoViewH;
            GraphicsState outer = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);

            // White wordmark letters
            using (SolidBrush whiteBrush = new SolidBrush(BrandTheme.Foreground))
            {
                foreach (GraphicsPath p in _officialLogoWhitePaths)
                {
                    g.FillPath(whiteBrush, p);
                }
            }

            // Rotating crimson emblem ("o1") around exact SVG pivot (777.9, 87.9)
            GraphicsState markState = g.Save();
            g.TranslateTransform(OfficialLogoPivotX, OfficialLogoPivotY);
            g.RotateTransform(markAngleDeg);
            g.TranslateTransform(-OfficialLogoPivotX, -OfficialLogoPivotY);
            using (SolidBrush redBrush = new SolidBrush(BrandTheme.Accent))
            {
                g.FillPath(redBrush, _officialLogoRedMarkPath);
            }
            g.Restore(markState);

            g.Restore(outer);
        }

        public static Font CreateDisplayFont(float sizePt)
        {
            if (_urbanistFamily != null)
            {
                try
                {
                    FontStyle style = _urbanistFamily.IsStyleAvailable(FontStyle.Regular)
                        ? FontStyle.Regular
                        : FontStyle.Bold;
                    return new Font(_urbanistFamily, sizePt, style, GraphicsUnit.Point);
                }
                catch { }
            }
            return new Font(_bodyFontName, sizePt, FontStyle.Bold, GraphicsUnit.Point);
        }

        public static Font CreateBodyFont(float sizePt, FontStyle style)
        {
            try
            {
                return new Font(_bodyFontName, sizePt, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font("Segoe UI", sizePt, style, GraphicsUnit.Point);
            }
        }

        // Exact vector geometry from public/logo2ato.svg (viewBox 0 0 113.38 113.39)
        public static GraphicsPath CreateSegundoAtoMarkPath()
        {
            GraphicsPath path = new GraphicsPath();
            float cx = 60.65f, cy = 0.14f;

            // c-15.23-1.04-29.29,3.99-40.04,12.88
            AddRelBezier(path, ref cx, ref cy, -15.23f, -1.04f, -29.29f, 3.99f, -40.04f, 12.88f);
            // c-1.69,1.4-1.23,4.1.83,4.86
            AddRelBezier(path, ref cx, ref cy, -1.69f, 1.4f, -1.23f, 4.1f, 0.83f, 4.86f);
            // l12.67,4.65
            AddRelLine(path, ref cx, ref cy, 12.67f, 4.65f);
            // c.78.29,1.4.9,1.68,1.68
            AddRelBezier(path, ref cx, ref cy, 0.78f, 0.29f, 1.4f, 0.9f, 1.68f, 1.68f);
            // l4.22,11.49
            AddRelLine(path, ref cx, ref cy, 4.22f, 11.49f);
            // c.62,1.68,2.64,2.4,4.15,1.43
            AddRelBezier(path, ref cx, ref cy, 0.62f, 1.68f, 2.64f, 2.4f, 4.15f, 1.43f);
            // c4.07-2.61,9.01-4,14.29-3.61
            AddRelBezier(path, ref cx, ref cy, 4.07f, -2.61f, 9.01f, -4.0f, 14.29f, -3.61f);
            // c11.58.85,20.9,10.43,21.45,22.03
            AddRelBezier(path, ref cx, ref cy, 11.58f, 0.85f, 20.9f, 10.43f, 21.45f, 22.03f);
            // c.66,13.73-10.61,25-24.35,24.35
            AddRelBezier(path, ref cx, ref cy, 0.66f, 13.73f, -10.61f, 25.0f, -24.35f, 24.35f);
            // c-11.46-.55-20.96-9.61-22-21.03
            AddRelBezier(path, ref cx, ref cy, -11.46f, -0.55f, -20.96f, -9.61f, -22.0f, -21.03f);
            // c-.34-3.69.19-7.22,1.4-10.41
            AddRelBezier(path, ref cx, ref cy, -0.34f, -3.69f, 0.19f, -7.22f, 1.4f, -10.41f);
            // c.25-.66.28-1.38.03-2.03
            AddRelBezier(path, ref cx, ref cy, 0.25f, -0.66f, 0.28f, -1.38f, 0.03f, -2.03f);
            // l-5.75-15.67
            AddRelLine(path, ref cx, ref cy, -5.75f, -15.67f);
            // c-.29-.78-.9-1.4-1.68-1.68
            AddRelBezier(path, ref cx, ref cy, -0.29f, -0.78f, -0.9f, -1.4f, -1.68f, -1.68f);
            // l-14.41-5.29
            AddRelLine(path, ref cx, ref cy, -14.41f, -5.29f);
            // c-1.23-.45-2.6,0-3.34,1.08
            AddRelBezier(path, ref cx, ref cy, -1.23f, -0.45f, -2.6f, 0.0f, -3.34f, 1.08f);
            // C2.76,35.21-.96,47.99.21,61.66
            AddAbsBezier(path, ref cx, ref cy, 2.76f, 35.21f, -0.96f, 47.99f, 0.21f, 61.66f);
            // c2.37,27.74,25.01,49.85,52.79,51.62
            AddRelBezier(path, ref cx, ref cy, 2.37f, 27.74f, 25.01f, 49.85f, 52.79f, 51.62f);
            // c34.17,2.17,62.45-26.11,60.26-60.28
            AddRelBezier(path, ref cx, ref cy, 34.17f, 2.17f, 62.45f, -26.11f, 60.26f, -60.28f);
            // C111.46,24.84,88.78,2.07,60.63.15
            AddAbsBezier(path, ref cx, ref cy, 111.46f, 24.84f, 88.78f, 2.07f, 60.63f, 0.15f);
            path.CloseFigure();
            return path;
        }

        private static void AddRelBezier(GraphicsPath p, ref float cx, ref float cy, float dx1, float dy1, float dx2, float dy2, float dx, float dy)
        {
            p.AddBezier(cx, cy, cx + dx1, cy + dy1, cx + dx2, cy + dy2, cx + dx, cy + dy);
            cx += dx;
            cy += dy;
        }

        private static void AddAbsBezier(GraphicsPath p, ref float cx, ref float cy, float x1, float y1, float x2, float y2, float x, float y)
        {
            p.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
            cx = x;
            cy = y;
        }

        private static void AddRelLine(GraphicsPath p, ref float cx, ref float cy, float dx, float dy)
        {
            p.AddLine(cx, cy, cx + dx, cy + dy);
            cx += dx;
            cy += dy;
        }

        public static void DrawSegundoAtoMark(Graphics g, float centerX, float centerY, float size, float angleDeg, Color color)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            g.TranslateTransform(centerX, centerY);
            if (Math.Abs(angleDeg) > 0.01f)
            {
                g.RotateTransform(angleDeg);
            }
            float scale = size / 113.39f;
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-56.69f, -56.71f);

            using (GraphicsPath path = CreateSegundoAtoMarkPath())
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }

            g.Restore(state);
        }

        public static Icon CreateWindowIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    DrawSegundoAtoMark(g, 16f, 16f, 28f, 0f, BrandTheme.Accent);
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    class FormatPreset
    {
        public string Key;
        public string Label;
        public bool IsAudio;
        public bool IsSeparator;
        public string ExtraArgs;

        public FormatPreset(string key, string label, bool isAudio, string extraArgs, bool isSeparator)
        {
            Key = key;
            Label = label;
            IsAudio = isAudio;
            ExtraArgs = extraArgs;
            IsSeparator = isSeparator;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    class QualityOption
    {
        public string Label;
        public string FormatSelector;
        public bool IsCustomStream;
        public bool IsAudioOnly;
        public bool IsSeparator;

        public QualityOption(string label, string selector, bool isCustomStream, bool isAudioOnly, bool isSeparator)
        {
            Label = label;
            FormatSelector = selector;
            IsCustomStream = isCustomStream;
            IsAudioOnly = isAudioOnly;
            IsSeparator = isSeparator;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    static class NativeFolderDialog
    {
        [ComImport]
        [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        [ClassInterface(ClassInterfaceType.None)]
        private class FileOpenDialogRCW { }

        [ComImport]
        [Guid("42f85136-db7e-439c-85f1-e4075d135fc8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int alignment);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        private const uint FOS_PICKFOLDERS = 0x00000020;
        private const uint FOS_FORCEFILESYSTEM = 0x00000040;
        private const uint FOS_PATHMUSTEXIST = 0x00000800;
        private const uint SIGDN_FILESYSPATH = 0x80058000;

        public static string SelectFolder(IntPtr ownerHandle, string initialPath)
        {
            IFileOpenDialog dialog = null;
            try
            {
                dialog = (IFileOpenDialog)new FileOpenDialogRCW();
                uint options;
                dialog.GetOptions(out options);
                dialog.SetOptions(options | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
                dialog.SetTitle("Escolher pasta de destino");

                if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                {
                    IShellItem folderItem;
                    Guid shellItemGuid = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(initialPath, IntPtr.Zero, ref shellItemGuid, out folderItem) == 0 && folderItem != null)
                    {
                        dialog.SetFolder(folderItem);
                        Marshal.ReleaseComObject(folderItem);
                    }
                }

                int hr = dialog.Show(ownerHandle);
                if (hr == 0)
                {
                    IShellItem resultItem;
                    dialog.GetResult(out resultItem);
                    if (resultItem != null)
                    {
                        string path;
                        resultItem.GetDisplayName(SIGDN_FILESYSPATH, out path);
                        Marshal.ReleaseComObject(resultItem);
                        return path;
                    }
                }
                return null;
            }
            catch
            {
                using (FolderBrowserDialog fallback = new FolderBrowserDialog())
                {
                    fallback.Description = "Escolher pasta de destino";
                    if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                    {
                        fallback.SelectedPath = initialPath;
                    }
                    if (fallback.ShowDialog() == DialogResult.OK)
                    {
                        return fallback.SelectedPath;
                    }
                }
                return null;
            }
            finally
            {
                if (dialog != null)
                {
                    Marshal.ReleaseComObject(dialog);
                }
            }
        }
    }

    // Segundo Ato Official Brand Header with continuously rotating SVG emblem (5s loop like site)
    class BrandHeader : Control
    {
        private bool _fastSpin = false;
        private float _angle = 0f;
        private long _lastTickMs = 0;
        private Stopwatch _watch;
        private string _badgeText = "PRONTO";
        private Color _badgeDotColor = BrandTheme.MutedForeground;
        private System.Windows.Forms.Timer _spinTimer;
        private Font _subFont;
        private Font _badgeFont;

        public BrandHeader()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.HeaderBg;
            _subFont = BrandAssets.CreateBodyFont(8.2f, FontStyle.Bold);
            _badgeFont = BrandAssets.CreateBodyFont(7.2f, FontStyle.Bold);

            _watch = Stopwatch.StartNew();
            _lastTickMs = _watch.ElapsedMilliseconds;

            _spinTimer = new System.Windows.Forms.Timer();
            _spinTimer.Interval = 25; // ~40fps smooth rotation matching SVG dur="5s" (72 deg/s)
            _spinTimer.Tick += delegate
            {
                long now = _watch.ElapsedMilliseconds;
                float dtSec = (now - _lastTickMs) / 1000f;
                _lastTickMs = now;
                float degPerSec = _fastSpin ? 180f : 72f; // 5s per revolution idle (exact site speed), faster while active
                _angle = (_angle + degPerSec * dtSec) % 360f;
                Invalidate();
            };
            _spinTimer.Start();
        }

        public bool Spinning
        {
            get { return _fastSpin; }
            set
            {
                _fastSpin = value;
                Invalidate();
            }
        }

        public void SetBadge(string text, Color dotColor)
        {
            _badgeText = text;
            _badgeDotColor = dotColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            g.Clear(BrandTheme.HeaderBg);

            float scale = Height / 60f;
            float padX = 22f * scale;
            float centerY = Height / 2f;

            // Official SegundoAto_Negativo_Alt.svg with continuously rotating crimson mark
            float logoH = Height * 0.56f;
            float logoW = logoH * (BrandAssets.OfficialLogoViewW / BrandAssets.OfficialLogoViewH);
            float logoY = centerY - logoH / 2f;
            BrandAssets.DrawOfficialLogo(g, padX, logoY, logoH, _angle);

            float sepX = padX + logoW + 12f * scale;
            using (Pen sepPen = new Pen(BrandTheme.Border, 1.2f))
            {
                g.DrawLine(sepPen, sepX, centerY - 9f * scale, sepX, centerY + 9f * scale);
            }

            SizeF subSize = g.MeasureString("YTDLP SIMPLE", _subFont);
            using (SolidBrush mutedBrush = new SolidBrush(BrandTheme.MutedForeground))
            {
                g.DrawString("YTDLP SIMPLE", _subFont, mutedBrush, sepX + 10f * scale, centerY - subSize.Height / 2f + 0.5f);
            }

            // Right status pill badge
            SizeF badgeTextSize = g.MeasureString(_badgeText, _badgeFont);
            float dotSize = 6f;
            float pillW = badgeTextSize.Width + dotSize + 20f;
            float pillH = 22f;
            RectangleF pillRect = new RectangleF(Width - padX - pillW, centerY - pillH / 2f, pillW, pillH);

            using (GraphicsPath pillPath = BrandAssets.CreateRoundedRect(pillRect, pillH / 2f))
            using (SolidBrush pillBg = new SolidBrush(BrandTheme.Surface))
            using (Pen pillBorder = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.FillPath(pillBg, pillPath);
                g.DrawPath(pillBorder, pillPath);
            }

            using (SolidBrush dotBrush = new SolidBrush(_badgeDotColor))
            {
                g.FillEllipse(dotBrush, pillRect.X + 8f, centerY - dotSize / 2f, dotSize, dotSize);
            }

            using (SolidBrush badgeTextBrush = new SolidBrush(BrandTheme.MutedForeground))
            {
                g.DrawString(_badgeText, _badgeFont, badgeTextBrush, pillRect.X + 8f + dotSize + 5f, centerY - badgeTextSize.Height / 2f + 0.5f);
            }

            // Subtle bottom divider line
            using (Pen divider = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.DrawLine(divider, 0, Height - 1, Width, Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_spinTimer != null) { _spinTimer.Stop(); _spinTimer.Dispose(); }
                if (_subFont != null) _subFont.Dispose();
                if (_badgeFont != null) _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    enum PillButtonStyle
    {
        Accent,
        Secondary,
        OutlineDanger,
        Ghost
    }

    // Segundo Ato rounded-full pill button (matches button.tsx)
    class PillButton : Control
    {
        private bool _hover = false;
        private bool _pressed = false;
        private PillButtonStyle _style = PillButtonStyle.Secondary;
        private bool _useDisplayFont = false;
        private Font _customFont;

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            ForeColor = BrandTheme.Foreground;
            _customFont = BrandAssets.CreateBodyFont(8.8f, FontStyle.Bold);
        }

        public PillButtonStyle ButtonStyle
        {
            get { return _style; }
            set { _style = value; Invalidate(); }
        }

        public bool UseDisplayFont
        {
            get { return _useDisplayFont; }
            set
            {
                _useDisplayFont = value;
                if (_customFont != null) _customFont.Dispose();
                _customFont = _useDisplayFont
                    ? BrandAssets.CreateDisplayFont(10.5f)
                    : BrandAssets.CreateBodyFont(8.8f, FontStyle.Bold);
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            Color bg = BrandTheme.Secondary;
            Color border = BrandTheme.Border;
            Color fg = BrandTheme.Foreground;
            float borderW = 1f;

            if (!Enabled)
            {
                bg = Color.FromArgb(20, 20, 20);
                border = Color.FromArgb(34, 34, 34);
                fg = Color.FromArgb(90, 90, 90);
            }
            else if (_style == PillButtonStyle.Accent)
            {
                bg = _pressed ? BrandTheme.AccentPressed : (_hover ? BrandTheme.AccentHover : BrandTheme.Accent);
                border = bg;
                fg = BrandTheme.Foreground;
                borderW = 0f;
            }
            else if (_style == PillButtonStyle.OutlineDanger)
            {
                bg = _pressed ? Color.FromArgb(45, 14, 18) : (_hover ? Color.FromArgb(36, 12, 16) : BrandTheme.Surface);
                border = BrandTheme.Accent;
                fg = BrandTheme.Foreground;
                borderW = 1.5f;
            }
            else if (_style == PillButtonStyle.Ghost)
            {
                bg = _hover ? Color.FromArgb(24, 24, 24) : Color.Transparent;
                border = Color.Transparent;
                fg = _hover ? BrandTheme.Foreground : BrandTheme.MutedForeground;
                borderW = 0f;
            }
            else // Secondary
            {
                bg = _pressed ? Color.FromArgb(24, 24, 24) : (_hover ? BrandTheme.SecondaryHover : BrandTheme.Surface);
                border = _hover ? BrandTheme.Foreground : BrandTheme.Border;
                fg = BrandTheme.Foreground;
            }

            RectangleF rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            float radius = rect.Height / 2f;

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, radius))
            {
                if (bg.A > 0)
                {
                    using (SolidBrush b = new SolidBrush(bg))
                    {
                        g.FillPath(b, path);
                    }
                }
                if (borderW > 0f && border.A > 0)
                {
                    using (Pen p = new Pen(border, borderW))
                    {
                        g.DrawPath(p, path);
                    }
                }
            }

            using (SolidBrush tb = new SolidBrush(fg))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                RectangleF textRect = new RectangleF(0, _useDisplayFont ? 0.5f : 0f, Width, Height);
                g.DrawString(Text, _customFont, tb, textRect, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _customFont != null)
            {
                _customFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Rounded dark input container with crimson focus ring
    class StyledTextBox : Panel
    {
        private TextBox _inner;
        private bool _focused = false;

        public StyledTextBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;
            Padding = new Padding(10, 6, 10, 6);

            _inner = new TextBox();
            _inner.BorderStyle = BorderStyle.None;
            _inner.BackColor = BrandTheme.Surface;
            _inner.ForeColor = BrandTheme.Foreground;
            _inner.Font = BrandAssets.CreateBodyFont(9.5f, FontStyle.Regular);
            _inner.GotFocus += delegate { _focused = true; Invalidate(); };
            _inner.LostFocus += delegate { _focused = false; Invalidate(); };
            Controls.Add(_inner);

            Click += delegate { _inner.Focus(); };
        }

        public TextBox Inner { get { return _inner; } }

        public override string Text
        {
            get { return _inner.Text; }
            set { _inner.Text = value; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PositionInner();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            PositionInner();
        }

        private void PositionInner()
        {
            if (_inner == null) return;
            int padX = 11;
            int innerH = _inner.PreferredHeight;
            _inner.Location = new Point(padX, Math.Max(2, (Height - innerH) / 2));
            _inner.Width = Math.Max(20, Width - (padX * 2));
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _inner.Enabled = Enabled;
            _inner.BackColor = Enabled ? BrandTheme.Surface : Color.FromArgb(16, 16, 16);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BrandTheme.Background);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Enabled ? BrandTheme.Surface : Color.FromArgb(16, 16, 16);
            Color border = _focused ? BrandTheme.Accent : BrandTheme.Border;

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, 6f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, _focused ? 1.4f : 1f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // 100% custom-painted dark select box (eliminates all Win32 ComboBox artifacts)
    class CleanSelectBox : Control
    {
        private readonly List<object> _items = new List<object>();
        private int _selectedIndex = -1;
        private bool _hover = false;
        private bool _focused = false;
        private bool _isOpen = false;
        private DateTime _lastCloseUtc = DateTime.MinValue;
        private int _dropDownWidth = 0;

        private ToolStripDropDown _dropDown;
        private ListBox _listBox;
        private int _hoverListIndex = -1;
        private Font _sepFont;

        public event EventHandler SelectedIndexChanged;

        public CleanSelectBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            _sepFont = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
        }

        public List<object> Items { get { return _items; } }

        public int DropDownWidth
        {
            get { return _dropDownWidth; }
            set { _dropDownWidth = value; }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = (value >= 0 && value < _items.Count) ? value : -1;
                if (_selectedIndex != clamped)
                {
                    _selectedIndex = clamped;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
                else
                {
                    Invalidate();
                }
            }
        }

        public object SelectedItem
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count) return _items[_selectedIndex];
                return null;
            }
        }

        public bool DroppedDown
        {
            get { return _isOpen; }
            set
            {
                if (value) OpenDropDown();
                else CloseDropDown();
            }
        }

        private static bool IsSeparatorItem(object item)
        {
            FormatPreset fp = item as FormatPreset;
            if (fp != null && fp.IsSeparator) return true;
            QualityOption qo = item as QualityOption;
            if (qo != null && qo.IsSeparator) return true;
            return false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            _focused = true;
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _focused = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            // Avoid immediately re-opening if user clicked the control to close it
            if ((DateTime.UtcNow - _lastCloseUtc).TotalMilliseconds < 180) return;
            if (_isOpen) CloseDropDown();
            else OpenDropDown();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.F4)
            {
                e.Handled = true;
                OpenDropDown();
            }
            else if (e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                StepSelection(1);
            }
            else if (e.KeyCode == Keys.Up)
            {
                e.Handled = true;
                StepSelection(-1);
            }
        }

        private void StepSelection(int delta)
        {
            if (_items.Count == 0) return;
            int idx = _selectedIndex;
            for (int tries = 0; tries < _items.Count; tries++)
            {
                idx += delta;
                if (idx < 0 || idx >= _items.Count) return;
                if (!IsSeparatorItem(_items[idx]))
                {
                    SelectedIndex = idx;
                    return;
                }
            }
        }

        private void OpenDropDown()
        {
            if (_isOpen || _items.Count == 0 || !Enabled) return;

            DisposeDropDown();

            int itemH = Math.Max(26, (int)Math.Round(Height * 0.82));
            int visibleCount = Math.Min(12, _items.Count);
            int listH = visibleCount * itemH;
            int popupW = Math.Max(Width, _dropDownWidth);

            _listBox = new ListBox();
            _listBox.BorderStyle = BorderStyle.None;
            _listBox.DrawMode = DrawMode.OwnerDrawFixed;
            _listBox.ItemHeight = itemH;
            _listBox.IntegralHeight = false;
            _listBox.BackColor = BrandTheme.Surface;
            _listBox.ForeColor = BrandTheme.Foreground;
            _listBox.Font = Font;
            _listBox.Size = new Size(popupW - 2, listH);
            _listBox.Cursor = Cursors.Hand;

            foreach (object it in _items) _listBox.Items.Add(it);
            if (_selectedIndex >= 0 && _selectedIndex < _listBox.Items.Count)
            {
                _listBox.SelectedIndex = _selectedIndex;
            }
            _hoverListIndex = -1;

            _listBox.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _listBox.Items.Count) return;
                object item = _listBox.Items[e.Index];
                bool isSep = IsSeparatorItem(item);
                bool isCurrent = (e.Index == _selectedIndex) && !isSep;
                bool isHovered = (e.Index == _hoverListIndex) && !isSep;

                Color bg = isSep ? BrandTheme.HeaderBg : (isCurrent ? BrandTheme.Accent : (isHovered ? BrandTheme.SecondaryHover : BrandTheme.Surface));
                Color fg = isSep ? BrandTheme.Accent : BrandTheme.Foreground;

                using (SolidBrush sb = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(sb, e.Bounds);
                }

                Font f = isSep ? _sepFont : Font;
                Rectangle tr = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, item.ToString(), f, tr, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            _listBox.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx != _hoverListIndex)
                {
                    _hoverListIndex = idx;
                    _listBox.Invalidate();
                }
            };

            _listBox.MouseLeave += delegate
            {
                if (_hoverListIndex != -1)
                {
                    _hoverListIndex = -1;
                    _listBox.Invalidate();
                }
            };

            _listBox.MouseClick += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _items.Count && !IsSeparatorItem(_items[idx]))
                {
                    SelectedIndex = idx;
                    CloseDropDown();
                }
            };

            _listBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    CloseDropDown();
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    int idx = _listBox.SelectedIndex;
                    if (idx >= 0 && idx < _items.Count && !IsSeparatorItem(_items[idx]))
                    {
                        SelectedIndex = idx;
                        CloseDropDown();
                    }
                }
            };

            Panel wrapper = new Panel();
            wrapper.BackColor = BrandTheme.Border;
            wrapper.Padding = new Padding(1);
            wrapper.Size = new Size(popupW, listH + 2);
            _listBox.Dock = DockStyle.Fill;
            wrapper.Controls.Add(_listBox);

            ToolStripControlHost host = new ToolStripControlHost(wrapper);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = wrapper.Size;

            _dropDown = new ToolStripDropDown();
            _dropDown.Padding = Padding.Empty;
            _dropDown.Margin = Padding.Empty;
            _dropDown.AutoSize = false;
            _dropDown.Size = wrapper.Size;
            _dropDown.DropShadowEnabled = true;
            _dropDown.Items.Add(host);
            _dropDown.Closed += delegate
            {
                _isOpen = false;
                _lastCloseUtc = DateTime.UtcNow;
                Invalidate();
            };

            // Keep popup within right edge of parent form if DropDownWidth > Width
            int offsetX = 0;
            Form parentForm = FindForm();
            if (parentForm != null)
            {
                Point screenPos = PointToScreen(new Point(0, Height + 4));
                Rectangle formRect = parentForm.Bounds;
                if (screenPos.X + popupW > formRect.Right - 10)
                {
                    offsetX = (formRect.Right - 10) - (screenPos.X + popupW);
                }
            }

            _isOpen = true;
            Invalidate();
            _dropDown.Show(this, new Point(offsetX, Height + 4));
            _listBox.Focus();
        }

        private void CloseDropDown()
        {
            if (_dropDown != null && _dropDown.Visible)
            {
                _dropDown.Close();
            }
            _isOpen = false;
            Invalidate();
        }

        private void DisposeDropDown()
        {
            if (_dropDown != null)
            {
                try { _dropDown.Dispose(); } catch { }
                _dropDown = null;
            }
            _listBox = null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BrandTheme.Background);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = !Enabled ? Color.FromArgb(16, 16, 16) : (_hover && !_isOpen ? Color.FromArgb(26, 26, 26) : BrandTheme.Surface);
            bool active = (_focused || _isOpen) && Enabled;
            Color border = active ? BrandTheme.Accent : (_hover && Enabled ? Color.FromArgb(72, 72, 72) : BrandTheme.Border);

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, 6f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, active ? 1.4f : 1f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }

            // Text
            string displayText = SelectedItem != null ? SelectedItem.ToString() : "";
            Rectangle textRect = new Rectangle(11, 0, Math.Max(10, Width - 36), Height);
            Color textColor = Enabled ? BrandTheme.Foreground : Color.FromArgb(100, 100, 100);
            TextRenderer.DrawText(g, displayText, Font, textRect, textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Crisp chevron (flips up when open)
            float cx = Width - 15f;
            float cy = Height / 2f;
            Color arrowColor = active ? BrandTheme.Accent : (Enabled ? BrandTheme.MutedForeground : Color.FromArgb(75, 75, 75));
            using (Pen arrowPen = new Pen(arrowColor, 1.6f))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;
                if (_isOpen)
                {
                    g.DrawLines(arrowPen, new PointF[]
                    {
                        new PointF(cx - 4f, cy + 2f),
                        new PointF(cx, cy - 2.2f),
                        new PointF(cx + 4f, cy + 2f)
                    });
                }
                else
                {
                    g.DrawLines(arrowPen, new PointF[]
                    {
                        new PointF(cx - 4f, cy - 2f),
                        new PointF(cx, cy + 2.2f),
                        new PointF(cx + 4f, cy - 2f)
                    });
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeDropDown();
                if (_sepFont != null) _sepFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    class CleanProgressBar : Control
    {
        private double _value = 0;
        private bool _indeterminate = false;
        private int _marqueePos = 0;
        private System.Windows.Forms.Timer _timer;

        public Color TrackColor { get; set; }
        public Color FillColor { get; set; }

        public CleanProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            TrackColor = BrandTheme.Secondary;
            FillColor = BrandTheme.Accent;
            Height = 5;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 22;
            _timer.Tick += delegate
            {
                _marqueePos = (_marqueePos + 7) % Math.Max(1, Width + 140);
                Invalidate();
            };
        }

        public double Value
        {
            get { return _value; }
            set
            {
                double clamped = Math.Max(0, Math.Min(100, value));
                if (Math.Abs(_value - clamped) > 0.01)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public bool Indeterminate
        {
            get { return _indeterminate; }
            set
            {
                _indeterminate = value;
                if (_indeterminate)
                {
                    _marqueePos = 0;
                    _timer.Start();
                }
                else
                {
                    _timer.Stop();
                }
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BrandTheme.Background);

            RectangleF rect = new RectangleF(0, 0, Width, Height);
            float r = Height / 2f;

            using (GraphicsPath trackPath = BrandAssets.CreateRoundedRect(rect, r))
            using (SolidBrush bg = new SolidBrush(TrackColor))
            {
                g.FillPath(bg, trackPath);
                g.SetClip(trackPath);

                if (_indeterminate)
                {
                    float barW = Math.Max(56f, Width / 3.8f);
                    float x = _marqueePos - barW;
                    using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(new RectangleF(x, 0, barW, Height), r))
                    using (SolidBrush fg = new SolidBrush(FillColor))
                    {
                        g.FillPath(fg, fgPath);
                    }
                }
                else if (_value > 0)
                {
                    float fillW = (float)(Width * (_value / 100.0));
                    if (fillW > 1f)
                    {
                        using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(new RectangleF(0, 0, fillW, Height), r))
                        using (SolidBrush fg = new SolidBrush(FillColor))
                        {
                            g.FillPath(fg, fgPath);
                        }
                    }
                }
                g.ResetClip();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Clean dark checkbox matching Segundo Ato design system
    class CleanCheckBox : Control
    {
        private bool _checked = false;
        private bool _hover = false;

        public CleanCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.MutedForeground;
            Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
            Height = 22;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            Checked = !Checked;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                Checked = !Checked;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BrandTheme.Background);

            float boxSize = 15f;
            float boxY = (Height - boxSize) / 2f;
            RectangleF boxRect = new RectangleF(0.5f, boxY, boxSize, boxSize);

            Color fill = _checked ? BrandTheme.Accent : BrandTheme.Surface;
            Color border = _checked ? BrandTheme.Accent : (_hover ? BrandTheme.Foreground : BrandTheme.Border);
            if (!Enabled)
            {
                fill = Color.FromArgb(18, 18, 18);
                border = Color.FromArgb(36, 36, 36);
            }

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(boxRect, 4f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1.2f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }

            if (_checked)
            {
                using (Pen checkPen = new Pen(BrandTheme.Foreground, 1.8f))
                {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    checkPen.LineJoin = LineJoin.Round;
                    g.DrawLines(checkPen, new PointF[]
                    {
                        new PointF(boxRect.X + 3.6f, boxRect.Y + 7.8f),
                        new PointF(boxRect.X + 6.4f, boxRect.Y + 10.6f),
                        new PointF(boxRect.X + 11.4f, boxRect.Y + 4.8f)
                    });
                }
            }

            Color textCol = !Enabled ? Color.FromArgb(85, 85, 85) : (_hover || _checked ? BrandTheme.Foreground : BrandTheme.MutedForeground);
            Rectangle tr = new Rectangle((int)boxSize + 8, 0, Width - (int)boxSize - 8, Height);
            TextRenderer.DrawText(g, Text, Font, tr, textCol, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    public class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;

        private BrandHeader _header;
        private StyledTextBox _txtUrl;
        private PillButton _btnPaste;
        private PillButton _btnFetchFormats;
        private StyledTextBox _txtFolder;
        private PillButton _btnBrowse;
        private CleanSelectBox _cmbFormat;
        private CleanSelectBox _cmbQuality;
        private CleanCheckBox _chkPlaylist;
        private PillButton _btnDownload;
        private PillButton _btnOpenFolder;
        private PillButton _btnTestSetup;
        private PillButton _btnToggleLog;
        private CleanProgressBar _progressBar;
        private Label _lblStatus;
        private TextBox _txtLog;

        private Process _activeProcess;
        private WebClient _activeWebClient;
        private readonly object _procLock = new object();
        private bool _isDownloading = false;
        private bool _isFetching = false;
        private bool _isInstallingDeps = false;
        private bool _cancelRequested = false;
        private bool _logExpanded = false;
        private int _lastValidFormatIndex = 1;
        private int _lastValidQualityIndex = 0;
        private string _loadedStreamsUrl = "";

        private readonly string _configPath;
        private static readonly Regex ProgressRegex = new Regex(@"\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+(.+)", RegexOptions.Compiled);

        public MainForm()
        {
            _configPath = Path.Combine(ToolManager.AppDataDir, "config.txt");

            InitializeUi();
            PopulateFormatPresets();
            ResetQualityPresets();
            LoadConfig();
            Shown += delegate { CheckToolsOnStartup(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                // Pure dark title bar matching Segundo Ato header (#0A0A0A in COLORREF 0x00BBGGRR)
                int captionColor = 0x000A0A0A;
                DwmSetWindowAttribute(Handle, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));
            }
            catch { }
        }

        private void InitializeUi()
        {
            SuspendLayout();
            Text = "Segundo Ato YTDLP Simple";
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            int margin = 22;
            int contentW = 556;
            int fullW = contentW + (margin * 2);

            // Top brand header
            _header = new BrandHeader();
            _header.Location = new Point(0, 0);
            _header.Size = new Size(fullW, 60);
            Controls.Add(_header);

            int y = 78;

            // Row 1: Link
            Controls.Add(CreateSectionLabel("LINK DO VÍDEO OU ÁUDIO", margin, y));
            y += 20;

            int btnFetchW = 92;
            int btnPasteW = 68;
            int gap = 8;
            int urlW = contentW - btnPasteW - btnFetchW - (gap * 2);

            _txtUrl = new StyledTextBox();
            _txtUrl.Location = new Point(margin, y);
            _txtUrl.Size = new Size(urlW, 34);
            _txtUrl.Inner.TextChanged += delegate
            {
                if (!string.IsNullOrEmpty(_loadedStreamsUrl) && _txtUrl.Text.Trim() != _loadedStreamsUrl)
                {
                    _loadedStreamsUrl = "";
                    ResetQualityPresets();
                }
            };
            _txtUrl.Inner.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (!_isDownloading && !_isFetching) StartDownload();
                }
            };
            Controls.Add(_txtUrl);

            _btnPaste = new PillButton();
            _btnPaste.Text = "Colar";
            _btnPaste.ButtonStyle = PillButtonStyle.Secondary;
            _btnPaste.Location = new Point(margin + urlW + gap, y);
            _btnPaste.Size = new Size(btnPasteW, 34);
            _btnPaste.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        _txtUrl.Text = Clipboard.GetText().Trim();
                        _txtUrl.Inner.SelectionStart = _txtUrl.Text.Length;
                    }
                }
                catch { }
            };
            Controls.Add(_btnPaste);

            _btnFetchFormats = new PillButton();
            _btnFetchFormats.Text = "Formatos";
            _btnFetchFormats.ButtonStyle = PillButtonStyle.Secondary;
            _btnFetchFormats.Location = new Point(margin + urlW + gap + btnPasteW + gap, y);
            _btnFetchFormats.Size = new Size(btnFetchW, 34);
            _btnFetchFormats.Click += delegate { FetchFormatsForUrl(); };
            Controls.Add(_btnFetchFormats);

            ToolTip tip = new ToolTip();
            tip.SetToolTip(_btnFetchFormats, "Consulta e lista todas as resoluções e streams exatos disponíveis neste link");

            y += 48;

            // Row 2: Folder
            Controls.Add(CreateSectionLabel("PASTA DE DESTINO", margin, y));
            y += 20;

            int btnBrowseW = 104;
            int folderW = contentW - btnBrowseW - gap;

            _txtFolder = new StyledTextBox();
            _txtFolder.Location = new Point(margin, y);
            _txtFolder.Size = new Size(folderW, 34);
            Controls.Add(_txtFolder);

            _btnBrowse = new PillButton();
            _btnBrowse.Text = "Escolher...";
            _btnBrowse.ButtonStyle = PillButtonStyle.Secondary;
            _btnBrowse.Location = new Point(margin + folderW + gap, y);
            _btnBrowse.Size = new Size(btnBrowseW, 34);
            _btnBrowse.Click += delegate
            {
                string chosen = NativeFolderDialog.SelectFolder(Handle, _txtFolder.Text.Trim());
                if (!string.IsNullOrEmpty(chosen))
                {
                    _txtFolder.Text = chosen;
                    SaveConfig();
                }
            };
            Controls.Add(_btnBrowse);

            y += 48;

            // Row 3: Format + Quality side by side
            int halfGap = 12;
            int formatW = 256;
            int qualityW = contentW - formatW - halfGap;

            Controls.Add(CreateSectionLabel("FORMATO DO ARQUIVO", margin, y));
            Controls.Add(CreateSectionLabel("QUALIDADE / STREAM", margin + formatW + halfGap, y));
            y += 20;

            _cmbFormat = new CleanSelectBox();
            _cmbFormat.Location = new Point(margin, y);
            _cmbFormat.Size = new Size(formatW, 34);
            _cmbFormat.SelectedIndexChanged += OnFormatChanged;
            Controls.Add(_cmbFormat);

            _cmbQuality = new CleanSelectBox();
            _cmbQuality.Location = new Point(margin + formatW + halfGap, y);
            _cmbQuality.Size = new Size(qualityW, 34);
            _cmbQuality.DropDownWidth = 430;
            _cmbQuality.SelectedIndexChanged += OnQualityChanged;
            Controls.Add(_cmbQuality);

            y += 44;

            // Row 4: Playlist checkbox + Test setup preview + Details toggle
            _chkPlaylist = new CleanCheckBox();
            _chkPlaylist.Text = "Baixar playlist inteira";
            _chkPlaylist.Location = new Point(margin, y + 2);
            _chkPlaylist.Size = new Size(210, 22);
            Controls.Add(_chkPlaylist);

            _btnToggleLog = new PillButton();
            _btnToggleLog.Text = "Ver detalhes";
            _btnToggleLog.ButtonStyle = PillButtonStyle.Ghost;
            _btnToggleLog.Size = new Size(102, 26);
            _btnToggleLog.Location = new Point(margin + contentW - 102, y);
            _btnToggleLog.Click += delegate { ToggleLogPanel(); };
            Controls.Add(_btnToggleLog);

            _btnTestSetup = new PillButton();
            _btnTestSetup.Text = "Testar aviso";
            _btnTestSetup.ButtonStyle = PillButtonStyle.Ghost;
            _btnTestSetup.Size = new Size(96, 26);
            _btnTestSetup.Location = new Point(_btnToggleLog.Left - 96 - 6, y);
            _btnTestSetup.Click += delegate { PreviewSetupDialog(); };
            Controls.Add(_btnTestSetup);

            tip.SetToolTip(_btnTestSetup, "Simula a janela de aviso e confirmação exibida para quem não tem yt-dlp/FFmpeg");

            y += 38;

            // Row 5: Action buttons (Segundo Ato pill CTA)
            int btnOpenW = 122;
            int btnDownloadW = contentW - btnOpenW - gap;

            _btnDownload = new PillButton();
            _btnDownload.Text = "BAIXAR";
            _btnDownload.ButtonStyle = PillButtonStyle.Accent;
            _btnDownload.UseDisplayFont = true;
            _btnDownload.Location = new Point(margin, y);
            _btnDownload.Size = new Size(btnDownloadW, 42);
            _btnDownload.Click += delegate
            {
                if (_isDownloading || _isInstallingDeps) CancelActiveProcess();
                else StartDownload();
            };
            Controls.Add(_btnDownload);

            _btnOpenFolder = new PillButton();
            _btnOpenFolder.Text = "Abrir pasta";
            _btnOpenFolder.ButtonStyle = PillButtonStyle.Secondary;
            _btnOpenFolder.Location = new Point(margin + btnDownloadW + gap, y);
            _btnOpenFolder.Size = new Size(btnOpenW, 42);
            _btnOpenFolder.Click += delegate
            {
                string dir = _txtFolder.Text.Trim();
                if (Directory.Exists(dir))
                {
                    try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
                }
                else
                {
                    SetStatus("Pasta não encontrada.", true);
                }
            };
            Controls.Add(_btnOpenFolder);

            y += 56;

            // Row 6: Progress bar + status
            _progressBar = new CleanProgressBar();
            _progressBar.Location = new Point(margin, y);
            _progressBar.Size = new Size(contentW, 5);
            Controls.Add(_progressBar);

            y += 13;

            _lblStatus = new Label();
            _lblStatus.Text = "Pronto para baixar.";
            _lblStatus.Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
            _lblStatus.ForeColor = BrandTheme.MutedForeground;
            _lblStatus.AutoEllipsis = true;
            _lblStatus.Location = new Point(margin, y);
            _lblStatus.Size = new Size(contentW, 22);
            Controls.Add(_lblStatus);

            y += 32;

            // Collapsible log
            _txtLog = new TextBox();
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.BackColor = BrandTheme.LogBg;
            _txtLog.ForeColor = Color.FromArgb(204, 204, 204);
            _txtLog.BorderStyle = BorderStyle.FixedSingle;
            _txtLog.Font = new Font("Consolas", 8.5f);
            _txtLog.Location = new Point(margin, y);
            _txtLog.Size = new Size(contentW, 140);
            _txtLog.Visible = false;
            Controls.Add(_txtLog);

            ClientSize = new Size(fullW, y + 14);
            ResumeLayout(true);
            PerformAutoScale();
            UpdateWindowHeight();

            FormClosing += delegate
            {
                SaveConfig();
                KillActiveProcessQuietly();
            };
        }

        private void UpdateWindowHeight()
        {
            int pad = Math.Max(14, _lblStatus.Left - 2);
            int targetH = _logExpanded ? (_txtLog.Bottom + pad) : (_lblStatus.Bottom + pad);
            ClientSize = new Size(ClientSize.Width, targetH);
        }

        private Label CreateSectionLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = BrandAssets.CreateBodyFont(7.5f, FontStyle.Bold);
            lbl.ForeColor = BrandTheme.MutedForeground;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            return lbl;
        }

        private void PopulateFormatPresets()
        {
            _cmbFormat.Items.Clear();

            // Video formats
            _cmbFormat.Items.Add(new FormatPreset("sep_v", "── VÍDEO ──", false, "", true));
            _cmbFormat.Items.Add(new FormatPreset("video_mp4_compat", "MP4 (compatível H.264/AAC)", false,
                "--merge-output-format mp4 --remux-video mp4 -S vcodec:h264,lang,quality,res,fps,hdr:12,acodec:aac", false));
            _cmbFormat.Items.Add(new FormatPreset("video_best", "Melhor original (sem converter)", false, "", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mp4", "MP4 (qualidade original)", false,
                "--merge-output-format mp4 --remux-video mp4", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mkv", "MKV", false,
                "--merge-output-format mkv --remux-video mkv", false));
            _cmbFormat.Items.Add(new FormatPreset("video_webm", "WEBM", false,
                "--merge-output-format webm --remux-video webm", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mov", "MOV", false,
                "--merge-output-format mov --remux-video mov", false));
            _cmbFormat.Items.Add(new FormatPreset("video_avi", "AVI (recodificar)", false,
                "--recode-video avi", false));
            _cmbFormat.Items.Add(new FormatPreset("video_flv", "FLV (recodificar)", false,
                "--recode-video flv", false));
            _cmbFormat.Items.Add(new FormatPreset("video_gif", "GIF (recodificar)", false,
                "--recode-video gif", false));

            // Audio formats (all official yt-dlp --audio-format options)
            _cmbFormat.Items.Add(new FormatPreset("sep_a", "── ÁUDIO ──", true, "", true));
            _cmbFormat.Items.Add(new FormatPreset("audio_mp3", "MP3 (melhor qualidade)", true,
                "-x --audio-format mp3 --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_m4a", "M4A", true,
                "-x --audio-format m4a --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_wav", "WAV (sem compressão)", true,
                "-x --audio-format wav", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_flac", "FLAC (lossless)", true,
                "-x --audio-format flac", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_opus", "OPUS", true,
                "-x --audio-format opus --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_aac", "AAC", true,
                "-x --audio-format aac --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_vorbis", "OGG / Vorbis", true,
                "-x --audio-format vorbis --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_alac", "ALAC (Apple lossless)", true,
                "-x --audio-format alac", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_best", "Áudio original (sem converter)", true,
                "-x --audio-format best", false));

            _cmbFormat.SelectedIndex = 1;
            _lastValidFormatIndex = 1;
        }

        private void ResetQualityPresets()
        {
            _cmbQuality.Items.Clear();
            _cmbQuality.Items.Add(new QualityOption("Melhor disponível (automático)", "", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 2160p (4K)", "bv*[height<=2160]+ba/b[height<=2160]/b", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 1440p (2K)", "bv*[height<=1440]+ba/b[height<=1440]/b", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 1080p (Full HD)", "bv*[height<=1080]+ba/b[height<=1080]/b", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 720p (HD)", "bv*[height<=720]+ba/b[height<=720]/b", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 480p", "bv*[height<=480]+ba/b[height<=480]/b", false, false, false));
            _cmbQuality.Items.Add(new QualityOption("Até 360p", "bv*[height<=360]+ba/b[height<=360]/b", false, false, false));
            _cmbQuality.SelectedIndex = 0;
            _lastValidQualityIndex = 0;
        }

        private void OnFormatChanged(object sender, EventArgs e)
        {
            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            if (preset == null) return;
            if (preset.IsSeparator)
            {
                int next = _cmbFormat.SelectedIndex + 1;
                if (next < _cmbFormat.Items.Count) _cmbFormat.SelectedIndex = next;
                else _cmbFormat.SelectedIndex = _lastValidFormatIndex;
                return;
            }
            _lastValidFormatIndex = _cmbFormat.SelectedIndex;

            QualityOption q = _cmbQuality.SelectedItem as QualityOption;
            if (preset.IsAudio && q != null && !q.IsCustomStream && !string.IsNullOrEmpty(q.FormatSelector))
            {
                _cmbQuality.SelectedIndex = 0;
            }
            SaveConfig();
        }

        private void OnQualityChanged(object sender, EventArgs e)
        {
            QualityOption q = _cmbQuality.SelectedItem as QualityOption;
            if (q == null) return;
            if (q.IsSeparator)
            {
                int next = _cmbQuality.SelectedIndex + 1;
                if (next < _cmbQuality.Items.Count) _cmbQuality.SelectedIndex = next;
                else _cmbQuality.SelectedIndex = _lastValidQualityIndex;
                return;
            }
            _lastValidQualityIndex = _cmbQuality.SelectedIndex;
        }

        private void ToggleLogPanel()
        {
            _logExpanded = !_logExpanded;
            _txtLog.Visible = _logExpanded;
            _btnToggleLog.Text = _logExpanded ? "Ocultar detalhes" : "Ver detalhes";
            UpdateWindowHeight();
        }

        private void LoadConfig()
        {
            string defaultDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            _txtFolder.Text = defaultDownloads;

            try
            {
                if (!File.Exists(_configPath)) return;
                string[] lines = File.ReadAllLines(_configPath, Encoding.UTF8);
                foreach (string line in lines)
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string key = line.Substring(0, idx).Trim();
                    string val = line.Substring(idx + 1).Trim();
                    if (key == "folder" && !string.IsNullOrEmpty(val))
                    {
                        _txtFolder.Text = val;
                    }
                    else if (key == "format")
                    {
                        for (int i = 0; i < _cmbFormat.Items.Count; i++)
                        {
                            FormatPreset p = _cmbFormat.Items[i] as FormatPreset;
                            if (p != null && !p.IsSeparator && p.Key == val)
                            {
                                _cmbFormat.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                FormatPreset p = _cmbFormat.SelectedItem as FormatPreset;
                string fmtKey = (p != null && !p.IsSeparator) ? p.Key : "video_mp4_compat";
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("folder=" + _txtFolder.Text.Trim());
                sb.AppendLine("format=" + fmtKey);
                File.WriteAllText(_configPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private void CheckToolsOnStartup()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool hasYtDlp = !string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
                bool hasFfmpeg = !string.IsNullOrEmpty(ToolManager.GetFfmpegPath());

                if (!hasYtDlp || !hasFfmpeg)
                {
                    RunOnUi(delegate
                    {
                        PromptAndInstallMissingTools(!hasYtDlp, !hasFfmpeg, null);
                    });
                }
            });
        }

        private bool EnsureToolsReadyOrPrompt(Action onReadyAfterInstall)
        {
            bool hasYtDlp = !string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
            bool hasFfmpeg = !string.IsNullOrEmpty(ToolManager.GetFfmpegPath());
            if (hasYtDlp && hasFfmpeg) return true;

            PromptAndInstallMissingTools(!hasYtDlp, !hasFfmpeg, onReadyAfterInstall);
            return false;
        }

        private void PreviewSetupDialog()
        {
            if (_isDownloading || _isFetching || _isInstallingDeps) return;

            using (DependencyPromptForm dlg = new DependencyPromptForm(true, true, ToolManager.LocalBinDir))
            {
                DialogResult res = dlg.ShowDialog(this);
                if (res == DialogResult.OK)
                {
                    SetStatus("Simulação: clicou em 'OK, BAIXAR AGORA' (nenhum download foi iniciado).", false);
                }
                else
                {
                    SetStatus("Simulação: aviso fechado em 'Desistir'.", false);
                }
            }
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, Action onSuccess)
        {
            if (_isInstallingDeps || _isDownloading || _isFetching) return;

            using (DependencyPromptForm dlg = new DependencyPromptForm(missingYtDlp, missingFfmpeg, ToolManager.LocalBinDir))
            {
                DialogResult res = dlg.ShowDialog(this);
                if (res != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. Clique em BAIXAR quando quiser instalar o yt-dlp.", true);
                    return;
                }
            }

            StartDependenciesInstall(missingYtDlp, missingFfmpeg, onSuccess);
        }

        private void StartDependenciesInstall(bool needYtDlp, bool needFfmpeg, Action onSuccess)
        {
            _isInstallingDeps = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("INSTALANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;

                try
                {
                    if (!Directory.Exists(ToolManager.LocalBinDir))
                    {
                        Directory.CreateDirectory(ToolManager.LocalBinDir);
                    }

                    if (needYtDlp && !_cancelRequested)
                    {
                        string destExe = Path.Combine(ToolManager.LocalBinDir, "yt-dlp.exe");
                        string tmpExe = destExe + ".part";
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando yt-dlp de " + ToolManager.YtDlpDownloadUrl);
                            SetStatus("Baixando yt-dlp oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.YtDlpDownloadUrl, tmpExe, "Baixando yt-dlp");
                        if (!_cancelRequested)
                        {
                            if (File.Exists(destExe)) File.Delete(destExe);
                            File.Move(tmpExe, destExe);
                            RunOnUi(delegate { AppendLog("yt-dlp salvo em: " + destExe); });
                        }
                        else if (File.Exists(tmpExe))
                        {
                            try { File.Delete(tmpExe); } catch { }
                        }
                    }

                    if (needFfmpeg && !_cancelRequested)
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "ffmpeg.zip.part");
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando FFmpeg de " + ToolManager.FfmpegDownloadUrl);
                            SetStatus("Baixando FFmpeg oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.FfmpegDownloadUrl, tmpZip, "Baixando FFmpeg");

                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = true;
                                _header.SetBadge("EXTRAINDO", BrandTheme.Accent);
                                SetStatus("Extraindo FFmpeg...", false);
                                AppendLog("> Extraindo binários do FFmpeg...");
                            });

                            ExtractFfmpegBinaries(tmpZip, ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                            RunOnUi(delegate { AppendLog("FFmpeg extraído em: " + ToolManager.LocalBinDir); });
                        }
                        else if (File.Exists(tmpZip))
                        {
                            try { File.Delete(tmpZip); } catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (!_cancelRequested)
                    {
                        errorMsg = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO na instalação: " + ex.Message); });
                    }
                }
                finally
                {
                    lock (_procLock) { _activeWebClient = null; }
                }

                RunOnUi(delegate
                {
                    _isInstallingDeps = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PENDENTE", BrandTheme.MutedForeground);
                        SetStatus("Download de componentes cancelado.", false);
                    }
                    else if (!string.IsNullOrEmpty(errorMsg))
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Falha ao baixar componentes: " + errorMsg, true);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Success;
                        _progressBar.Value = 100;
                        _header.SetBadge("PRONTO", BrandTheme.Success);
                        SetStatus("yt-dlp e FFmpeg prontos para uso!", false);
                        if (onSuccess != null) onSuccess();
                    }
                });
            });
        }

        private void DownloadFileWithProgress(string url, string destinationPath, string label)
        {
            using (ManualResetEvent done = new ManualResetEvent(false))
            using (WebClient wc = new WebClient())
            {
                Exception downloadError = null;
                wc.Headers.Add("User-Agent", "SegundoAto-YTDLPSimple/1.2.2");

                wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                {
                    RunOnUi(delegate
                    {
                        if (e.TotalBytesToReceive > 0)
                        {
                            double pct = (e.BytesReceived * 100.0) / e.TotalBytesToReceive;
                            _progressBar.Indeterminate = false;
                            _progressBar.Value = pct;
                            SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}... {1:0.0}% ({2} / {3})",
                                label, pct, FormatBytes(e.BytesReceived), FormatBytes(e.TotalBytesToReceive)), false);
                        }
                        else
                        {
                            _progressBar.Indeterminate = true;
                            SetStatus(string.Format("{0}... ({1})", label, FormatBytes(e.BytesReceived)), false);
                        }
                    });
                };

                wc.DownloadFileCompleted += delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
                {
                    if (e.Cancelled)
                    {
                        _cancelRequested = true;
                    }
                    else if (e.Error != null)
                    {
                        downloadError = e.Error;
                    }
                    done.Set();
                };

                lock (_procLock) { _activeWebClient = wc; }
                wc.DownloadFileAsync(new Uri(url), destinationPath);
                done.WaitOne();
                lock (_procLock) { _activeWebClient = null; }

                if (downloadError != null && !_cancelRequested)
                {
                    throw downloadError;
                }
            }
        }

        private static void ExtractFfmpegBinaries(string zipPath, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string fullNorm = entry.FullName.Replace('\\', '/');
                    if (fullNorm.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    string lower = entry.Name.ToLowerInvariant();
                    if (lower == "ffplay.exe") continue;
                    if (!lower.EndsWith(".exe") && !lower.EndsWith(".dll")) continue;

                    string outFile = Path.Combine(destDir, entry.Name);
                    entry.ExtractToFile(outFile, true);
                }
            }
        }

        private void FetchFormatsForUrl()
        {
            if (_isDownloading || _isFetching || _isInstallingDeps) return;

            string url = _txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                SetStatus("Cole um link primeiro para listar os formatos.", true);
                _txtUrl.Inner.Focus();
                return;
            }

            if (!EnsureToolsReadyOrPrompt(delegate { FetchFormatsForUrl(); }))
            {
                return;
            }

            _isFetching = true;
            SetControlsBusy(true, false);
            _header.Spinning = true;
            _header.SetBadge("LENDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus("Consultando formatos disponíveis no yt-dlp...", false);
            AppendLog("> yt-dlp --no-playlist --dump-single-json --no-warnings " + QuoteArg(url));

            ThreadPool.QueueUserWorkItem(delegate
            {
                string stdout = "";
                string stderr = "";
                int exitCode = -1;

                try
                {
                    ProcessStartInfo psi = CreateYtDlpStartInfo("--no-playlist --dump-single-json --no-warnings " + QuoteArg(url));
                    using (Process proc = new Process())
                    {
                        proc.StartInfo = psi;
                        StringBuilder outSb = new StringBuilder();
                        StringBuilder errSb = new StringBuilder();
                        proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (e.Data != null) outSb.AppendLine(e.Data);
                        };
                        proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (e.Data != null) errSb.AppendLine(e.Data);
                        };

                        lock (_procLock) { _activeProcess = proc; }
                        proc.Start();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        proc.WaitForExit();
                        exitCode = proc.ExitCode;
                        stdout = outSb.ToString();
                        stderr = errSb.ToString();
                    }
                }
                catch (Exception ex)
                {
                    stderr = ex.Message;
                }
                finally
                {
                    lock (_procLock) { _activeProcess = null; }
                }

                RunOnUi(delegate
                {
                    _isFetching = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
                    {
                        if (!string.IsNullOrWhiteSpace(stderr)) AppendLog(stderr.Trim());
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Não foi possível listar formatos. Abra 'Detalhes' para ver o erro.", true);
                        return;
                    }

                    try
                    {
                        int count;
                        string title;
                        List<QualityOption> streams = ParseYtDlpJsonFormats(stdout, out title, out count);
                        ResetQualityPresets();
                        if (streams.Count > 0)
                        {
                            _cmbQuality.Items.Add(new QualityOption("── STREAMS DESTE LINK (" + streams.Count + ") ──", "", false, false, true));
                            foreach (QualityOption opt in streams)
                            {
                                _cmbQuality.Items.Add(opt);
                            }
                            _loadedStreamsUrl = url;
                            string shortTitle = string.IsNullOrEmpty(title) ? "Link carregado" : title;
                            if (shortTitle.Length > 48) shortTitle = shortTitle.Substring(0, 48) + "...";
                            _header.SetBadge("PRONTO", BrandTheme.Success);
                            SetStatus(shortTitle + " · " + count + " streams carregados", false);
                            _cmbQuality.DroppedDown = true;
                        }
                        else
                        {
                            _header.SetBadge("PRONTO", BrandTheme.MutedForeground);
                            SetStatus("Nenhum stream extra listado para este link.", false);
                        }
                    }
                    catch (Exception ex)
                    {
                        AppendLog("Erro ao ler JSON: " + ex.Message);
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Erro ao interpretar os formatos retornados.", true);
                    }
                });
            });
        }

        private List<QualityOption> ParseYtDlpJsonFormats(string json, out string title, out int totalCount)
        {
            title = "";
            totalCount = 0;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
            List<QualityOption> result = new List<QualityOption>();
            if (root == null) return result;

            title = GetDictString(root, "title");
            object[] formatsObj = root.ContainsKey("formats") ? root["formats"] as object[] : null;
            if (formatsObj == null) return result;

            List<StreamEntry> videos = new List<StreamEntry>();
            List<StreamEntry> audios = new List<StreamEntry>();

            foreach (object item in formatsObj)
            {
                Dictionary<string, object> f = item as Dictionary<string, object>;
                if (f == null) continue;

                string id = GetDictString(f, "format_id");
                string ext = GetDictString(f, "ext");
                string vcodec = GetDictString(f, "vcodec");
                string acodec = GetDictString(f, "acodec");
                if (string.IsNullOrEmpty(id)) continue;
                if (ext == "mhtml" || id.StartsWith("sb")) continue;

                bool hasVideo = !string.IsNullOrEmpty(vcodec) && vcodec != "none";
                bool hasAudio = !string.IsNullOrEmpty(acodec) && acodec != "none";
                if (!hasVideo && !hasAudio) continue;

                int height = GetDictInt(f, "height");
                double fps = GetDictDouble(f, "fps");
                double tbr = GetDictDouble(f, "tbr");
                double abr = GetDictDouble(f, "abr");
                long size = GetDictLong(f, "filesize");
                if (size <= 0) size = GetDictLong(f, "filesize_approx");
                string note = GetDictString(f, "format_note");

                StreamEntry entry = new StreamEntry();
                entry.Id = id;
                entry.Height = height;
                entry.Fps = fps;
                entry.Bitrate = hasVideo ? tbr : (abr > 0 ? abr : tbr);
                entry.IsAudioOnly = !hasVideo && hasAudio;

                if (hasVideo)
                {
                    string res = height > 0 ? (height + "p" + (fps >= 48 ? ((int)Math.Round(fps)).ToString() : "")) : (!string.IsNullOrEmpty(note) ? note : "Vídeo");
                    string codecShort = ShortCodec(vcodec);
                    string audioTag = hasAudio ? "V+A" : "Vídeo (+áudio)";
                    string sizeText = size > 0 ? " · " + FormatBytes(size) : "";
                    entry.Label = string.Format("[{0}] {1} · {2} · {3} · {4}{5}", id, res, ext, codecShort, audioTag, sizeText);
                    entry.Selector = hasAudio ? id : (id + "+ba/" + id);
                    videos.Add(entry);
                }
                else
                {
                    string codecShort = ShortCodec(acodec);
                    string brText = entry.Bitrate > 0 ? ((int)Math.Round(entry.Bitrate) + "k") : "";
                    string sizeText = size > 0 ? " · " + FormatBytes(size) : "";
                    string parts = string.IsNullOrEmpty(brText) ? codecShort : (codecShort + " · " + brText);
                    entry.Label = string.Format("[{0}] Áudio · {1} · {2}{3}", id, ext, parts, sizeText);
                    entry.Selector = id;
                    audios.Add(entry);
                }
            }

            videos.Sort(delegate(StreamEntry a, StreamEntry b)
            {
                int c = b.Height.CompareTo(a.Height);
                if (c != 0) return c;
                c = b.Fps.CompareTo(a.Fps);
                if (c != 0) return c;
                return b.Bitrate.CompareTo(a.Bitrate);
            });

            audios.Sort(delegate(StreamEntry a, StreamEntry b)
            {
                return b.Bitrate.CompareTo(a.Bitrate);
            });

            foreach (StreamEntry v in videos)
            {
                result.Add(new QualityOption(v.Label, v.Selector, true, false, false));
            }
            foreach (StreamEntry a in audios)
            {
                result.Add(new QualityOption(a.Label, a.Selector, true, true, false));
            }

            totalCount = result.Count;
            return result;
        }

        private class StreamEntry
        {
            public string Id;
            public string Label;
            public string Selector;
            public int Height;
            public double Fps;
            public double Bitrate;
            public bool IsAudioOnly;
        }

        private static string ShortCodec(string codec)
        {
            if (string.IsNullOrEmpty(codec)) return "";
            int dot = codec.IndexOf('.');
            return dot > 0 ? codec.Substring(0, dot) : codec;
        }

        private static string FormatBytes(long bytes)
        {
            double mb = bytes / (1024.0 * 1024.0);
            if (mb >= 1024.0) return string.Format(CultureInfo.InvariantCulture, "{0:0.00} GB", mb / 1024.0);
            return string.Format(CultureInfo.InvariantCulture, "{0:0.1} MB", mb);
        }

        private static string GetDictString(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key], CultureInfo.InvariantCulture);
        }

        private static int GetDictInt(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToInt32(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private static double GetDictDouble(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToDouble(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private static long GetDictLong(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return 0;
            try { return Convert.ToInt64(d[key], CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private void StartDownload()
        {
            if (_isDownloading || _isFetching || _isInstallingDeps) return;

            string url = _txtUrl.Text.Trim();
            string folder = _txtFolder.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                SetStatus("Cole o link antes de baixar.", true);
                _txtUrl.Inner.Focus();
                return;
            }

            if (!EnsureToolsReadyOrPrompt(delegate { StartDownload(); }))
            {
                return;
            }

            if (string.IsNullOrEmpty(folder))
            {
                SetStatus("Escolha uma pasta de destino.", true);
                return;
            }

            try
            {
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                SetStatus("Pasta inválida: " + ex.Message, true);
                return;
            }

            SaveConfig();

            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            QualityOption quality = _cmbQuality.SelectedItem as QualityOption;
            string args = BuildYtDlpArguments(url, folder, preset, quality, _chkPlaylist.Checked);

            _isDownloading = true;
            _cancelRequested = false;
            _txtLog.Clear();
            AppendLog("> yt-dlp " + args);
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("BAIXANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus("Iniciando download...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = -1;
                string lastErrorLine = "";

                try
                {
                    ProcessStartInfo psi = CreateYtDlpStartInfo(args);
                    using (Process proc = new Process())
                    {
                        proc.StartInfo = psi;
                        proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (e.Data == null) return;
                            HandleDownloadLine(e.Data, false);
                        };
                        proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (e.Data == null) return;
                            if (e.Data.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                lastErrorLine = e.Data;
                            }
                            HandleDownloadLine(e.Data, true);
                        };

                        lock (_procLock) { _activeProcess = proc; }
                        proc.Start();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        proc.WaitForExit();
                        exitCode = proc.ExitCode;
                    }
                }
                catch (Exception ex)
                {
                    lastErrorLine = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }
                finally
                {
                    lock (_procLock) { _activeProcess = null; }
                }

                RunOnUi(delegate
                {
                    _isDownloading = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Download cancelado.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Success;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        SetStatus("Download concluído!", false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        string msg = string.IsNullOrEmpty(lastErrorLine)
                            ? "Erro no download (código " + exitCode + "). Abra 'Detalhes'."
                            : lastErrorLine;
                        SetStatus(msg, true);
                    }
                });
            });
        }

        private static string BuildYtDlpArguments(string url, string folder, FormatPreset preset, QualityOption quality, bool allowPlaylist)
        {
            List<string> args = new List<string>();
            args.Add("--newline");
            args.Add("--progress");
            args.Add(allowPlaylist ? "--yes-playlist" : "--no-playlist");

            string localFfmpegDir = ToolManager.GetLocalFfmpegDirIfNeeded();
            if (!string.IsNullOrEmpty(localFfmpegDir))
            {
                args.Add("--ffmpeg-location");
                args.Add(QuoteArg(localFfmpegDir));
            }

            string outputTemplate = Path.Combine(folder, "%(title)s.%(ext)s");
            args.Add("-o");
            args.Add(QuoteArg(outputTemplate));

            if (quality != null && !quality.IsSeparator && !string.IsNullOrEmpty(quality.FormatSelector))
            {
                if (preset != null && preset.IsAudio && !quality.IsCustomStream)
                {
                    // Ignore video-height preset when extracting audio
                }
                else
                {
                    args.Add("-f");
                    args.Add(QuoteArg(quality.FormatSelector));
                }
            }

            if (preset != null && !preset.IsSeparator && !string.IsNullOrEmpty(preset.ExtraArgs))
            {
                bool skipVideoFlagsForAudioStream = (quality != null && quality.IsCustomStream && quality.IsAudioOnly && !preset.IsAudio);
                if (!skipVideoFlagsForAudioStream)
                {
                    string extra = preset.ExtraArgs;
                    if (quality != null && quality.IsCustomStream && preset.Key == "video_mp4_compat")
                    {
                        extra = "--merge-output-format mp4 --remux-video mp4";
                    }
                    args.Add(extra);
                }
            }

            args.Add(QuoteArg(url));
            return string.Join(" ", args.ToArray());
        }

        private void HandleDownloadLine(string line, bool isError)
        {
            RunOnUi(delegate
            {
                AppendLog(line);

                Match m = ProgressRegex.Match(line);
                if (m.Success)
                {
                    double pct;
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = pct;
                        SetStatus(string.Format("Baixando {0:0.0}% · {1}", pct, m.Groups[2].Value.Trim()), false);
                        return;
                    }
                }

                if (line.StartsWith("[ExtractAudio]") || line.StartsWith("[Merger]") || line.StartsWith("[VideoRemuxer]") || line.StartsWith("[VideoConvertor]"))
                {
                    _progressBar.Indeterminate = true;
                    _header.SetBadge("CONVERTENDO", BrandTheme.Accent);
                    SetStatus("Convertendo / finalizando arquivo...", false);
                }
                else if (line.StartsWith("[download] Destination:"))
                {
                    string file = Path.GetFileName(line.Substring("[download] Destination:".Length).Trim());
                    SetStatus("Baixando: " + file, false);
                }
                else if (line.IndexOf("has already been downloaded", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _progressBar.Indeterminate = false;
                    _progressBar.Value = 100;
                    SetStatus("Arquivo já existe na pasta.", false);
                }
            });
        }

        private static ProcessStartInfo CreateYtDlpStartInfo(string arguments)
        {
            string ytDlpExe = ToolManager.GetYtDlpPath();
            if (string.IsNullOrEmpty(ytDlpExe)) ytDlpExe = "yt-dlp";

            ProcessStartInfo psi = new ProcessStartInfo(ytDlpExe, arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            return psi;
        }

        private void CancelActiveProcess()
        {
            _cancelRequested = true;
            SetStatus("Cancelando...", false);
            KillActiveProcessQuietly();
        }

        private void KillActiveProcessQuietly()
        {
            int pid = -1;
            lock (_procLock)
            {
                try
                {
                    if (_activeWebClient != null)
                    {
                        _activeWebClient.CancelAsync();
                    }
                }
                catch { }

                try
                {
                    if (_activeProcess != null && !_activeProcess.HasExited)
                    {
                        pid = _activeProcess.Id;
                    }
                }
                catch { }
            }

            if (pid > 0)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
                catch { }
            }
        }

        private void SetControlsBusy(bool busy, bool downloading)
        {
            _txtUrl.Enabled = !busy;
            _btnPaste.Enabled = !busy;
            _btnFetchFormats.Enabled = !busy;
            _txtFolder.Enabled = !busy;
            _btnBrowse.Enabled = !busy;
            _cmbFormat.Enabled = !busy;
            _cmbQuality.Enabled = !busy;
            _chkPlaylist.Enabled = !busy;
            _btnTestSetup.Enabled = !busy;

            if (downloading)
            {
                _btnDownload.Enabled = true;
                _btnDownload.Text = "CANCELAR";
                _btnDownload.ButtonStyle = PillButtonStyle.OutlineDanger;
            }
            else
            {
                _btnDownload.Enabled = !busy;
                _btnDownload.Text = "BAIXAR";
                _btnDownload.ButtonStyle = PillButtonStyle.Accent;
            }
        }

        private void SetStatus(string text, bool isError)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = isError ? BrandTheme.ErrorText : BrandTheme.MutedForeground;
        }

        private void AppendLog(string line)
        {
            if (_txtLog.TextLength > 24000)
            {
                _txtLog.Clear();
            }
            _txtLog.AppendText(line + Environment.NewLine);
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        private static string QuoteArg(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
