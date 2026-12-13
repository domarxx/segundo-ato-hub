using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YtDlpSimple
{
    abstract class BrandedDialogForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;
        private Bitmap _backdrop;

        protected BrandedDialogForm(string windowTitle, FormStartPosition startPos)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Text = AppInfo.Name + " · " + windowTitle;
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = startPos;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        public Bitmap GetBackdropBitmap()
        {
            int w = Math.Max(16, ClientSize.Width);
            int h = Math.Max(16, ClientSize.Height);
            if (_backdrop == null || _backdrop.Width != w || _backdrop.Height < h)
            {
                int allocH = Math.Max(h, 760);
                if (_backdrop != null) _backdrop.Dispose();
                _backdrop = CrmBackdropRenderer.Render(w, allocH, true);
            }
            return _backdrop;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Bitmap bg = GetBackdropBitmap();
            if (bg != null) e.Graphics.DrawImageUnscaled(bg, 0, 0);
            else base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen border = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
                int borderCol = 0x00262424;
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref borderCol, sizeof(int));
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backdrop != null) { _backdrop.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }

        protected void AddBrandedTopBar(int fullWidth, int margin, string headerTitle)
        {
            GlassPanel topBar = new GlassPanel();
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(fullWidth, 54);
            bool closeHover = false;
            RectangleF closeRect = new RectangleF(fullWidth - margin - 28f, (54f - 26f) / 2f, 28f, 26f);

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
                    SizeF sz = g.MeasureString(headerTitle, f);
                    g.DrawString(headerTitle, f, br, margin + 30f, cy - sz.Height / 2f + 1f);
                }

                // Close button matching BrandHeader
                Color cBg = closeHover ? BrandTheme.Accent : Color.FromArgb(14, 255, 255, 255);
                Color cBr = closeHover ? BrandTheme.Accent : Color.FromArgb(20, 255, 255, 255);
                Color cFg = closeHover ? BrandTheme.Foreground : BrandTheme.MutedForeground;
                using (GraphicsPath cp = BrandAssets.CreateRoundedRect(closeRect, 7f))
                using (SolidBrush sb = new SolidBrush(cBg))
                using (Pen bp = new Pen(cBr, 1f))
                {
                    g.FillPath(sb, cp);
                    g.DrawPath(bp, cp);
                }
                float ccx = closeRect.X + closeRect.Width / 2f;
                float ccy = closeRect.Y + closeRect.Height / 2f;
                using (Pen xp = new Pen(cFg, 1.5f))
                {
                    xp.StartCap = LineCap.Round; xp.EndCap = LineCap.Round;
                    g.DrawLine(xp, ccx - 4f, ccy - 4f, ccx + 4f, ccy + 4f);
                    g.DrawLine(xp, ccx + 4f, ccy - 4f, ccx - 4f, ccy + 4f);
                }

                using (Pen div = new Pen(BrandTheme.BorderSubtle, 1f))
                {
                    g.DrawLine(div, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                }
            };
            topBar.MouseMove += delegate(object s, MouseEventArgs e)
            {
                bool hit = closeRect.Contains(e.X, e.Y);
                if (hit != closeHover)
                {
                    closeHover = hit;
                    topBar.Cursor = hit ? Cursors.Hand : Cursors.Default;
                    topBar.Invalidate();
                }
            };
            topBar.MouseLeave += delegate
            {
                if (closeHover) { closeHover = false; topBar.Cursor = Cursors.Default; topBar.Invalidate(); }
            };
            topBar.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (closeRect.Contains(e.X, e.Y))
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                }
            };
            Controls.Add(topBar);
        }

        protected static LinkLabel CreateExternalLink(string text, string url, int x, int y, float fontSize)
        {
            LinkLabel lnk = new LinkLabel();
            lnk.Text = text;
            lnk.Font = BrandAssets.CreateBodyFont(fontSize, FontStyle.Regular);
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

        protected void AddActionFooter(int margin, int contentWidth, int y, string primaryText, string cancelText, int cancelWidth)
        {
            int gap = 10;
            int primaryW = contentWidth - cancelWidth - gap;

            PillButton btnOk = new PillButton();
            btnOk.Text = primaryText;
            btnOk.ButtonStyle = PillButtonStyle.Accent;
            btnOk.UseDisplayFont = true;
            btnOk.Location = new Point(margin, y);
            btnOk.Size = new Size(primaryW, 42);
            btnOk.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnOk);

            PillButton btnCancel = new PillButton();
            btnCancel.Text = cancelText;
            btnCancel.ButtonStyle = PillButtonStyle.Secondary;
            btnCancel.Location = new Point(margin + primaryW + gap, y);
            btnCancel.Size = new Size(cancelWidth, 42);
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);
        }
    }

    class DependencyPromptForm : BrandedDialogForm
    {
        public DependencyPromptForm(bool missingYtDlp, bool missingFfmpeg, string targetDir)
            : this(missingYtDlp, missingFfmpeg, false, false, targetDir)
        {
        }

        public DependencyPromptForm(bool missingYtDlp, bool missingFfmpeg, bool missingRclone, string targetDir)
            : this(missingYtDlp, missingFfmpeg, missingRclone, false, targetDir)
        {
        }

        public DependencyPromptForm(bool missingYtDlp, bool missingFfmpeg, bool missingRclone, bool missingGalleryDl, string targetDir)
            : this(BuildKeyList(missingYtDlp, missingFfmpeg, missingRclone, missingGalleryDl), targetDir)
        {
        }

        private static string[] BuildKeyList(bool yt, bool ff, bool rc, bool gl)
        {
            List<string> k = new List<string>();
            if (yt) k.Add("yt-dlp");
            if (ff) k.Add("ffmpeg");
            if (rc) k.Add("rclone");
            if (gl) k.Add("gallery-dl");
            return k.ToArray();
        }

        public DependencyPromptForm(string[] missingKeys, string targetDir)
            : base("Componentes necessários", FormStartPosition.CenterScreen)
        {
            SuspendLayout();

            HashSet<string> keys = new HashSet<string>(missingKeys ?? new string[0], StringComparer.OrdinalIgnoreCase);
            int margin = 24;
            int contentW = 472;
            int fullW = contentW + (margin * 2);

            AddBrandedTopBar(fullW, margin, "COMPONENTES NECESSÁRIOS");

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = "Este aplicativo é apenas uma interface gráfica leve. Os motores responsáveis pelas tarefas são projetos open-source oficiais, baixados sob demanda.";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 48);
            Controls.Add(lblIntro);
            y += 56;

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

            if (keys.Contains("yt-dlp")) cyCard = AddBullet(card, "• yt-dlp.exe (~23 MB) — motor principal de download", cyCard);
            if (keys.Contains("ffmpeg")) cyCard = AddBullet(card, "• FFmpeg (~88 MB) — conversão, corte de silêncio e tamanho alvo", cyCard);
            if (keys.Contains("rclone")) cyCard = AddBullet(card, "• rclone.exe (~20 MB) — cópia rápida e retomável na nuvem", cyCard);
            if (keys.Contains("gallery-dl")) cyCard = AddBullet(card, "• gallery-dl.exe (~15 MB) — download de imagens, galerias e CBZ", cyCard);
            if (keys.Contains("aria2")) cyCard = AddBullet(card, "• aria2c.exe (~5 MB) — download acelerado de arquivos e Torrents", cyCard);
            if (keys.Contains("realesrgan")) cyCard = AddBullet(card, "• Real-ESRGAN (~40 MB) — upscale IA 2x/4x de imagens (GPU Vulkan)", cyCard);
            if (keys.Contains("7zip")) cyCard = AddBullet(card, "• 7-Zip CLI (~2 MB) — extrair e compactar .zip, .7z, .rar e .tar.gz", cyCard);
            if (keys.Contains("pdfcpu")) cyCard = AddBullet(card, "• pdfcpu.exe (~7 MB) — comprimir, juntar, dividir e extrair PDFs", cyCard);
            if (keys.Contains("whisper")) cyCard = AddBullet(card, "• whisper.cpp + modelo PT-BR (~199 MB) — legendas automáticas locais", cyCard);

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

            if (keys.Contains("yt-dlp")) { Controls.Add(CreateExternalLink("yt-dlp  →  " + ToolManager.YtDlpRepoUrl, ToolManager.YtDlpRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("ffmpeg")) { Controls.Add(CreateExternalLink("FFmpeg  →  " + ToolManager.FfmpegRepoUrl, ToolManager.FfmpegRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("rclone")) { Controls.Add(CreateExternalLink("rclone  →  " + ToolManager.RcloneRepoUrl, ToolManager.RcloneRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("gallery-dl")) { Controls.Add(CreateExternalLink("gallery-dl  →  " + ToolManager.GalleryDlRepoUrl, ToolManager.GalleryDlRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("aria2")) { Controls.Add(CreateExternalLink("aria2  →  " + ToolManager.Aria2RepoUrl, ToolManager.Aria2RepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("realesrgan")) { Controls.Add(CreateExternalLink("Real-ESRGAN  →  " + ToolManager.RealEsrganRepoUrl, ToolManager.RealEsrganRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("7zip")) { Controls.Add(CreateExternalLink("7-Zip  →  " + ToolManager.SevenZipRepoUrl, ToolManager.SevenZipRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("pdfcpu")) { Controls.Add(CreateExternalLink("pdfcpu  →  " + ToolManager.PdfCpuRepoUrl, ToolManager.PdfCpuRepoUrl, margin, y, 8.5f)); y += 22; }
            if (keys.Contains("whisper")) { Controls.Add(CreateExternalLink("whisper.cpp  →  " + ToolManager.WhisperRepoUrl, ToolManager.WhisperRepoUrl, margin, y, 8.5f)); y += 22; }

            y += 12;
            AddActionFooter(margin, contentW, y, "OK, BAIXAR AGORA", "Desistir", 132);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }

        private static int AddBullet(Control parent, string text, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = BrandAssets.CreateBodyFont(8.8f, FontStyle.Regular);
            lbl.ForeColor = BrandTheme.Foreground;
            lbl.BackColor = Color.Transparent;
            lbl.AutoSize = true;
            lbl.Location = new Point(14, y);
            parent.Controls.Add(lbl);
            return y + 22;
        }
    }

    class UpdateAvailableForm : BrandedDialogForm
    {
        public UpdateAvailableForm(AppUpdateInfo info)
            : base("Nova versão disponível", FormStartPosition.CenterScreen)
        {
            SuspendLayout();

            int margin = 24;
            int contentW = 456;
            int fullW = contentW + (margin * 2);

            AddBrandedTopBar(fullW, margin, "NOVA VERSÃO DISPONÍVEL");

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

            Controls.Add(CreateExternalLink(
                "Ver no GitHub  →  github.com/" + AppInfo.RepoOwner + "/" + AppInfo.RepoName,
                info.PageUrl, margin, y, 8.4f));
            y += 32;

            AddActionFooter(margin, contentW, y, "ATUALIZAR AGORA", "Depois", 124);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }
    }

    class PortBlockedPromptForm : BrandedDialogForm
    {
        public PortBlockedPromptForm()
            : base("Porta 53682 bloqueada", FormStartPosition.CenterParent)
        {
            SuspendLayout();

            int margin = 24;
            int contentW = 456;
            int fullW = contentW + (margin * 2);

            AddBrandedTopBar(fullW, margin, "PORTA 53682 RESERVADA");

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = "O rclone precisa da porta local 53682 apenas durante o login no Google, mas o Windows (Hyper-V / WSL / Docker) reservou temporariamente essa faixa de portas.";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 54);
            Controls.Add(lblIntro);
            y += 62;

            GlassPanel card = new GlassPanel();
            card.DrawGlassCard = true;
            card.CornerRadius = 10f;
            card.Location = new Point(margin, y);
            card.Size = new Size(contentW, 94);

            Label lblTitle = new Label();
            lblTitle.Text = "CORREÇÃO AUTOMÁTICA (LEVA ~2 SEGUNDOS):";
            lblTitle.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
            lblTitle.ForeColor = BrandTheme.Accent;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(14, 12);
            card.Controls.Add(lblTitle);

            Label lblDetail = new Label();
            lblDetail.UseMnemonic = false;
            lblDetail.Text = "Reinicia o serviço de rede do Windows (net stop winnat & net start winnat) com permissão de Administrador e retoma a conexão com o Google automaticamente.\nDepois de conectado 1x, essa porta nunca mais é usada.";
            lblDetail.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            lblDetail.ForeColor = BrandTheme.MutedForeground;
            lblDetail.BackColor = Color.Transparent;
            lblDetail.Location = new Point(14, 32);
            lblDetail.Size = new Size(contentW - 28, 54);
            card.Controls.Add(lblDetail);

            Controls.Add(card);
            y += card.Height + 18;

            AddActionFooter(margin, contentW, y, "LIBERAR PORTA (ADMIN)", "Fechar", 112);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }
    }

    class ConfirmCloseBusyForm : BrandedDialogForm
    {
        public ConfirmCloseBusyForm(string activeTaskDescription)
            : base("Operação em andamento", FormStartPosition.CenterParent)
        {
            SuspendLayout();

            int margin = 24;
            int contentW = 446;
            int fullW = contentW + (margin * 2);

            AddBrandedTopBar(fullW, margin, "OPERAÇÃO EM ANDAMENTO");

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = "Você ainda tem uma tarefa em andamento (" + activeTaskDescription + ").\nSe fechar a janela agora, ela será interrompida imediatamente.";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 48);
            Controls.Add(lblIntro);
            y += 56;

            GlassPanel card = new GlassPanel();
            card.DrawGlassCard = true;
            card.CornerRadius = 10f;
            card.Location = new Point(margin, y);
            card.Size = new Size(contentW, 56);

            Label lblHint = new Label();
            lblHint.Text = "Arquivos já concluídos permanecem salvos. Downloads e cópias do Google Drive podem ser retomados de onde pararam depois.";
            lblHint.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            lblHint.ForeColor = BrandTheme.MutedForeground;
            lblHint.BackColor = Color.Transparent;
            lblHint.Location = new Point(14, 11);
            lblHint.Size = new Size(contentW - 28, 36);
            card.Controls.Add(lblHint);

            Controls.Add(card);
            y += card.Height + 18;

            int gap = 10;
            int closeW = 158;
            int keepW = contentW - closeW - gap;

            PillButton btnKeep = new PillButton();
            btnKeep.Text = "CONTINUAR ABERTO";
            btnKeep.ButtonStyle = PillButtonStyle.Accent;
            btnKeep.UseDisplayFont = true;
            btnKeep.Location = new Point(margin, y);
            btnKeep.Size = new Size(keepW, 42);
            btnKeep.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnKeep);

            PillButton btnClose = new PillButton();
            btnClose.Text = "Fechar assim mesmo";
            btnClose.ButtonStyle = PillButtonStyle.Secondary;
            btnClose.Location = new Point(margin + keepW + gap, y);
            btnClose.Size = new Size(closeW, 42);
            btnClose.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnClose);

            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }
    }

    class ConfirmSystemUninstallForm : BrandedDialogForm
    {
        public ConfirmSystemUninstallForm(string pkgName, string pathInfo)
            : base("Desinstalar pacote do sistema", FormStartPosition.CenterParent)
        {
            SuspendLayout();
            int margin = 24;
            int contentW = 452;
            int fullW = contentW + (margin * 2);

            AddBrandedTopBar(fullW, margin, "AVISO · PACOTE DO SISTEMA");
            int y = 70;

            Label lblIntro = new Label();
            lblIntro.Text = "O pacote \"" + pkgName + "\" foi instalado separadamente do Segundo Ato Hub (via WinGet / PATH do Windows).";
            lblIntro.Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Bold);
            lblIntro.ForeColor = BrandTheme.Foreground;
            lblIntro.BackColor = Color.Transparent;
            lblIntro.Location = new Point(margin, y);
            lblIntro.Size = new Size(contentW, 42);
            Controls.Add(lblIntro);
            y += 48;

            GlassPanel card = new GlassPanel();
            card.DrawGlassCard = true;
            card.CornerRadius = 10f;
            card.Location = new Point(margin, y);
            card.Size = new Size(contentW, 74);

            Label lblWarn = new Label();
            lblWarn.Text = "Outros programas, editores ou scripts no seu computador podem depender deste pacote.\nLocal atual: " + pathInfo;
            lblWarn.Font = BrandAssets.CreateBodyFont(8.0f, FontStyle.Regular);
            lblWarn.ForeColor = BrandTheme.MutedForeground;
            lblWarn.BackColor = Color.Transparent;
            lblWarn.Location = new Point(14, 11);
            lblWarn.Size = new Size(contentW - 28, 52);
            card.Controls.Add(lblWarn);
            Controls.Add(card);
            y += card.Height + 18;

            AddActionFooter(margin, contentW, y, "DESINSTALAR VIA WINGET", "Cancelar", 120);
            ClientSize = new Size(fullW, y + 42 + 22);
            ResumeLayout(true);
            PerformAutoScale();
        }
    }

    class SettingsForm : BrandedDialogForm
    {
        private class AccordionRow
        {
            public string Key;
            public ToolPackageInfo Pkg;
            public Panel Container;
            public Label HeaderLabel;
            public ChipButton ToggleBtn;
            public Panel DetailPanel;
            public int TargetDetailHeight;
            public float CurrentDetailHeight;
            public float StartDetailHeight;
            public float EndDetailHeight;
        }

        private readonly Dictionary<string, CleanCheckBox> _tabChecks = new Dictionary<string, CleanCheckBox>();
        private readonly Panel _pkgContainer;
        private readonly GlassPanel _pkgCard;
        private readonly PillButton _btnSave;
        private readonly ChipButton _btnUninstallAll;
        private readonly int _margin = 24;
        private readonly int _contentW = 500;
        private readonly int _cardInnerW;
        private readonly Label _lblPkgSummary;
        private readonly List<AccordionRow> _rows = new List<AccordionRow>();
        private readonly System.Windows.Forms.Timer _animTimer;
        private readonly Stopwatch _animWatch = Stopwatch.StartNew();
        private long _animStartMs = 0;
        private const float AnimDurationMs = 190f;
        private string _expandedPkgKey = "";
        public List<string> HiddenTabsResult { get; private set; }
        public bool PackagesChanged { get; private set; }

        public SettingsForm(List<string> allTabKeys, List<string> allTabLabels, List<string> hiddenTabs)
            : this(allTabKeys, allTabLabels, null, hiddenTabs)
        {
        }

        public SettingsForm(List<string> allTabKeys, List<string> allTabLabels, List<string> allTabDescriptions, List<string> hiddenTabs)
            : base("Configurações · Segundo Ato Hub", FormStartPosition.CenterParent)
        {
            HiddenTabsResult = new List<string>(hiddenTabs ?? new List<string>());
            PackagesChanged = false;
            SuspendLayout();

            int margin = _margin;
            int contentW = _contentW;
            int fullW = contentW + (margin * 2);
            _cardInnerW = contentW - 28;

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 15;
            _animTimer.Tick += OnAccordionAnimTick;

            AddBrandedTopBar(fullW, margin, "CONFIGURAÇÕES");
            int y = 70;

            // 1. Storage card
            GlassPanel storeCard = new GlassPanel();
            storeCard.DrawGlassCard = true;
            storeCard.CornerRadius = 10f;
            storeCard.Location = new Point(margin, y);
            storeCard.Size = new Size(contentW, 66);

            Label lblStoreTitle = new Label();
            lblStoreTitle.Text = ToolManager.IsPortableDataDir
                ? "PASTA DE DADOS · MODO PORTÁTIL (APAGOU A PASTA = DESINSTALOU TUDO)"
                : "PASTA DE DADOS · APPDATA DO USUÁRIO";
            lblStoreTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblStoreTitle.ForeColor = BrandTheme.Accent;
            lblStoreTitle.BackColor = Color.Transparent;
            lblStoreTitle.Location = new Point(14, 11);
            lblStoreTitle.Size = new Size(_cardInnerW - 96, 16);
            storeCard.Controls.Add(lblStoreTitle);

            Label lblStorePath = new Label();
            lblStorePath.Text = ToolManager.AppDataDir;
            lblStorePath.Font = BrandAssets.CreateBodyFont(8.1f, FontStyle.Regular);
            lblStorePath.ForeColor = BrandTheme.MutedForeground;
            lblStorePath.BackColor = Color.Transparent;
            lblStorePath.AutoEllipsis = true;
            lblStorePath.Location = new Point(14, 32);
            lblStorePath.Size = new Size(_cardInnerW - 102, 22);
            storeCard.Controls.Add(lblStorePath);

            ChipButton btnOpenData = new ChipButton("Abrir pasta");
            btnOpenData.Size = new Size(92, 30);
            btnOpenData.Location = new Point(contentW - 14 - 92, 18);
            btnOpenData.Click += delegate
            {
                try
                {
                    if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
                    Process.Start("explorer.exe", "\"" + ToolManager.AppDataDir + "\"");
                }
                catch { }
            };
            storeCard.Controls.Add(btnOpenData);
            Controls.Add(storeCard);
            y += storeCard.Height + 14;

            // 2. Visible tabs card
            GlassPanel tabsCard = new GlassPanel();
            tabsCard.DrawGlassCard = true;
            tabsCard.CornerRadius = 10f;
            tabsCard.Location = new Point(margin, y);
            tabsCard.Size = new Size(contentW, 96);

            ToolTip tabTip = new ToolTip();
            tabTip.InitialDelay = 200;
            tabTip.AutoPopDelay = 12000;

            Label lblTabsTitle = new Label();
            lblTabsTitle.Text = "ABAS VISÍVEIS (OCULTE O QUE VOCÊ NÃO USA)";
            lblTabsTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblTabsTitle.ForeColor = BrandTheme.MutedForeground;
            lblTabsTitle.BackColor = Color.Transparent;
            lblTabsTitle.Location = new Point(14, 11);
            lblTabsTitle.Size = new Size(_cardInnerW, 16);
            tabsCard.Controls.Add(lblTabsTitle);

            Label lblTabDesc = new Label();
            lblTabDesc.Text = (allTabDescriptions != null && allTabDescriptions.Count > 0)
                ? (allTabLabels[0] + " — " + allTabDescriptions[0])
                : "Passe o mouse sobre uma aba para ver o que ela faz.";
            lblTabDesc.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Regular);
            lblTabDesc.ForeColor = BrandTheme.MutedForeground;
            lblTabDesc.BackColor = Color.Transparent;
            lblTabDesc.AutoEllipsis = true;
            lblTabDesc.Location = new Point(14, 67);
            lblTabDesc.Size = new Size(_cardInnerW, 18);
            tabsCard.Controls.Add(lblTabDesc);

            int tabX = 14;
            int perTabW = _cardInnerW / Math.Max(1, allTabKeys.Count);
            for (int i = 0; i < allTabKeys.Count; i++)
            {
                string key = allTabKeys[i];
                string label = allTabLabels[i];
                string desc = (allTabDescriptions != null && i < allTabDescriptions.Count) ? allTabDescriptions[i] : "";
                CleanCheckBox chk = new CleanCheckBox();
                chk.Text = label;
                chk.Checked = !HiddenTabsResult.Contains(key);
                chk.Location = new Point(tabX, 37);
                chk.Size = new Size(perTabW - 4, 24);
                if (!string.IsNullOrEmpty(desc))
                {
                    tabTip.SetToolTip(chk, label + ": " + desc);
                    string capturedDesc = label + " — " + desc;
                    chk.MouseEnter += delegate { lblTabDesc.Text = capturedDesc; };
                }
                chk.CheckedChanged += delegate
                {
                    int checkedCount = 0;
                    foreach (KeyValuePair<string, CleanCheckBox> kv in _tabChecks)
                    {
                        if (kv.Value.Checked) checkedCount++;
                    }
                    if (checkedCount == 0) chk.Checked = true;
                };
                _tabChecks[key] = chk;
                tabsCard.Controls.Add(chk);
                tabX += perTabW;
            }
            Controls.Add(tabsCard);
            y += tabsCard.Height + 14;

            // 3. On-demand packages card (Smooth 60fps Accordion + batch uninstall)
            _pkgCard = new GlassPanel();
            _pkgCard.DrawGlassCard = true;
            _pkgCard.CornerRadius = 10f;
            _pkgCard.Location = new Point(margin, y);
            _pkgCard.Width = contentW;

            Label lblPkgTitle = new Label();
            lblPkgTitle.Text = "PACOTES SOB DEMANDA";
            lblPkgTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblPkgTitle.ForeColor = BrandTheme.MutedForeground;
            lblPkgTitle.BackColor = Color.Transparent;
            lblPkgTitle.Location = new Point(14, 13);
            lblPkgTitle.Size = new Size(165, 16);
            _pkgCard.Controls.Add(lblPkgTitle);

            _btnUninstallAll = new ChipButton("Desinstalar locais");
            _btnUninstallAll.Size = new Size(124, 24);
            _btnUninstallAll.Location = new Point(contentW - 14 - 124, 9);
            _btnUninstallAll.Click += delegate
            {
                List<ToolPackageInfo> current = ToolManager.GetManagedPackages();
                bool any = false;
                foreach (ToolPackageInfo item in current)
                {
                    if (item.Installed && !item.IsSystemPath && ToolManager.UninstallPackage(item.Key)) any = true;
                }
                if (any)
                {
                    PackagesChanged = true;
                    _expandedPkgKey = "";
                    RebuildPackageRows();
                }
            };
            _pkgCard.Controls.Add(_btnUninstallAll);

            _lblPkgSummary = new Label();
            _lblPkgSummary.Font = BrandAssets.CreateBodyFont(7.5f, FontStyle.Regular);
            _lblPkgSummary.ForeColor = BrandTheme.MutedForeground;
            _lblPkgSummary.BackColor = Color.Transparent;
            _lblPkgSummary.TextAlign = ContentAlignment.MiddleRight;
            _lblPkgSummary.Location = new Point(176, 12);
            _lblPkgSummary.Size = new Size(_btnUninstallAll.Left - 184, 18);
            _pkgCard.Controls.Add(_lblPkgSummary);

            _pkgContainer = new Panel();
            _pkgContainer.BackColor = Color.Transparent;
            _pkgContainer.Location = new Point(14, 40);
            _pkgContainer.Size = new Size(_cardInnerW, 160);
            _pkgCard.Controls.Add(_pkgContainer);
            Controls.Add(_pkgCard);

            _btnSave = new PillButton();
            _btnSave.Text = "SALVAR E FECHAR";
            _btnSave.ButtonStyle = PillButtonStyle.Accent;
            _btnSave.UseDisplayFont = true;
            _btnSave.Size = new Size(contentW, 42);
            _btnSave.Click += delegate
            {
                HiddenTabsResult.Clear();
                foreach (KeyValuePair<string, CleanCheckBox> kv in _tabChecks)
                {
                    if (!kv.Value.Checked) HiddenTabsResult.Add(kv.Key);
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_btnSave);

            RebuildPackageRows();
            ResumeLayout(true);
            PerformAutoScale();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
            base.Dispose(disposing);
        }

        private void RebuildPackageRows()
        {
            _animTimer.Stop();
            _pkgContainer.SuspendLayout();
            _pkgContainer.Controls.Clear();
            _rows.Clear();

            List<ToolPackageInfo> pkgs = ToolManager.GetManagedPackages();
            long totalBytes = 0;
            int installedCount = 0;
            int localCount = 0;

            for (int i = 0; i < pkgs.Count; i++)
            {
                ToolPackageInfo pkg = pkgs[i];
                if (pkg.Installed)
                {
                    installedCount++;
                    totalBytes += pkg.SizeBytes;
                    if (!pkg.IsSystemPath) localCount++;
                }

                AccordionRow row = new AccordionRow();
                row.Key = pkg.Key;
                row.Pkg = pkg;
                row.Container = new Panel();
                row.Container.BackColor = Color.Transparent;
                row.Container.Width = _cardInnerW;

                string dot = pkg.Installed ? "● " : "○ ";
                row.HeaderLabel = new Label();
                row.HeaderLabel.Text = "▸ " + dot + pkg.Name;
                row.HeaderLabel.Font = BrandAssets.CreateBodyFont(8.4f, pkg.Installed ? FontStyle.Bold : FontStyle.Regular);
                row.HeaderLabel.ForeColor = pkg.Installed ? BrandTheme.Foreground : BrandTheme.MutedForeground;
                row.HeaderLabel.BackColor = Color.Transparent;
                row.HeaderLabel.Cursor = Cursors.Hand;
                row.HeaderLabel.Location = new Point(0, 5);
                row.HeaderLabel.Size = new Size(_cardInnerW - 180, 20);
                row.HeaderLabel.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(row.HeaderLabel);

                Label lblWeight = new Label();
                lblWeight.Text = !pkg.Installed
                    ? "não instalado"
                    : (pkg.SizeBytes > 0 ? ToolManager.FormatBytesReadable(pkg.SizeBytes) : "instalado") + (pkg.IsSystemPath ? " · PATH" : "");
                lblWeight.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
                lblWeight.ForeColor = BrandTheme.MutedForeground;
                lblWeight.BackColor = Color.Transparent;
                lblWeight.TextAlign = ContentAlignment.MiddleRight;
                lblWeight.Cursor = Cursors.Hand;
                lblWeight.Location = new Point(_cardInnerW - 180, 5);
                lblWeight.Size = new Size(106, 20);
                lblWeight.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(lblWeight);

                row.ToggleBtn = new ChipButton("Detalhes");
                row.ToggleBtn.Size = new Size(68, 24);
                row.ToggleBtn.Location = new Point(_cardInnerW - 68, 3);
                row.ToggleBtn.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(row.ToggleBtn);

                row.DetailPanel = new Panel();
                row.DetailPanel.BackColor = Color.Transparent;
                row.DetailPanel.Location = new Point(0, 32);
                row.DetailPanel.Size = new Size(_cardInnerW, 0);

                int dy = 2;
                Label lblDesc = new Label();
                lblDesc.Text = pkg.Description;
                lblDesc.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
                lblDesc.ForeColor = BrandTheme.Foreground;
                lblDesc.BackColor = Color.Transparent;
                lblDesc.Location = new Point(16, dy);
                lblDesc.Size = new Size(_cardInnerW - 20, 16);
                row.DetailPanel.Controls.Add(lblDesc);
                dy += 18;

                Label lblPath = new Label();
                lblPath.Text = pkg.Installed
                    ? ((pkg.IsSystemPath ? "Sistema (PATH): " : "Local do Hub: ") + pkg.PathInfo)
                    : "Baixado automaticamente na primeira vez que você usar este módulo.";
                lblPath.Font = BrandAssets.CreateBodyFont(7.4f, FontStyle.Regular);
                lblPath.ForeColor = BrandTheme.MutedForeground;
                lblPath.BackColor = Color.Transparent;
                lblPath.AutoEllipsis = true;
                lblPath.Location = new Point(16, dy);
                lblPath.Size = new Size(_cardInnerW - 20, 16);
                row.DetailPanel.Controls.Add(lblPath);
                dy += 18;

                if (!string.IsNullOrEmpty(pkg.RepoUrl))
                {
                    LinkLabel lnkRepo = CreateExternalLink("GitHub  →  " + pkg.RepoUrl, pkg.RepoUrl, 16, dy, 7.6f);
                    row.DetailPanel.Controls.Add(lnkRepo);
                    dy += 20;
                }

                if (pkg.Installed)
                {
                    int ax = 16;
                    string pathToOpen = File.Exists(pkg.PathInfo) ? Path.GetDirectoryName(pkg.PathInfo) : pkg.PathInfo;
                    ChipButton btnOpen = new ChipButton("Abrir pasta");
                    btnOpen.Size = new Size(88, 26);
                    btnOpen.Location = new Point(ax, dy);
                    btnOpen.Click += delegate
                    {
                        try { if (Directory.Exists(pathToOpen)) Process.Start("explorer.exe", "\"" + pathToOpen + "\""); } catch { }
                    };
                    row.DetailPanel.Controls.Add(btnOpen);
                    ax += 94;

                    if (!pkg.IsSystemPath)
                    {
                        ChipButton btnDel = new ChipButton("Desinstalar pacote");
                        btnDel.Size = new Size(126, 26);
                        btnDel.Location = new Point(ax, dy);
                        btnDel.Click += delegate
                        {
                            if (ToolManager.UninstallPackage(pkg.Key))
                            {
                                PackagesChanged = true;
                                _expandedPkgKey = "";
                                RebuildPackageRows();
                            }
                        };
                        row.DetailPanel.Controls.Add(btnDel);
                    }
                    else
                    {
                        ChipButton btnSysDel = new ChipButton("Desinstalar do sistema (WinGet)");
                        btnSysDel.Size = new Size(192, 26);
                        btnSysDel.Location = new Point(ax, dy);
                        btnSysDel.Click += delegate
                        {
                            using (ConfirmSystemUninstallForm warn = new ConfirmSystemUninstallForm(pkg.Name, pkg.PathInfo))
                            {
                                if (warn.ShowDialog(this) != DialogResult.OK) return;
                            }
                            btnSysDel.Enabled = false;
                            btnSysDel.Text = "Removendo...";
                            System.Threading.ThreadPool.QueueUserWorkItem(delegate
                            {
                                string msg;
                                ToolManager.UninstallSystemPackageViaWinget(pkg.Key, out msg);
                                if (!IsDisposed)
                                {
                                    BeginInvoke(new MethodInvoker(delegate
                                    {
                                        PackagesChanged = true;
                                        _expandedPkgKey = "";
                                        RebuildPackageRows();
                                    }));
                                }
                            });
                        };
                        row.DetailPanel.Controls.Add(btnSysDel);
                    }
                    dy += 34;
                }
                else
                {
                    dy += 6;
                }

                row.TargetDetailHeight = dy;
                bool expanded = string.Equals(_expandedPkgKey, pkg.Key, StringComparison.OrdinalIgnoreCase);
                row.CurrentDetailHeight = expanded ? dy : 0f;
                row.StartDetailHeight = row.CurrentDetailHeight;
                row.EndDetailHeight = row.CurrentDetailHeight;
                row.DetailPanel.Height = (int)row.CurrentDetailHeight;
                row.HeaderLabel.Text = (expanded ? "▾ " : "▸ ") + dot + pkg.Name;
                row.ToggleBtn.Text = expanded ? "Ocultar" : "Detalhes";
                row.ToggleBtn.IsActive = expanded;

                row.Container.Controls.Add(row.DetailPanel);
                _pkgContainer.Controls.Add(row.Container);
                _rows.Add(row);
            }

            _btnUninstallAll.Visible = (localCount > 0);
            _lblPkgSummary.Width = (_btnUninstallAll.Visible ? _btnUninstallAll.Left : (_contentW - 14)) - 182;
            _lblPkgSummary.Text = installedCount == 0
                ? "Nenhum pacote instalado"
                : string.Format("{0} instalado(s) · {1}", installedCount, ToolManager.FormatBytesReadable(totalBytes));

            _pkgContainer.ResumeLayout(true);
            LayoutAccordionRows();
        }

        private void ToggleAccordion(string key)
        {
            _expandedPkgKey = string.Equals(_expandedPkgKey, key, StringComparison.OrdinalIgnoreCase) ? "" : key;
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                bool open = string.Equals(_expandedPkgKey, r.Key, StringComparison.OrdinalIgnoreCase);
                string dot = r.Pkg.Installed ? "● " : "○ ";
                r.HeaderLabel.Text = (open ? "▾ " : "▸ ") + dot + r.Pkg.Name;
                r.ToggleBtn.Text = open ? "Ocultar" : "Detalhes";
                r.ToggleBtn.IsActive = open;
                r.StartDetailHeight = r.CurrentDetailHeight;
                r.EndDetailHeight = open ? r.TargetDetailHeight : 0f;
            }
            _animStartMs = _animWatch.ElapsedMilliseconds;
            _animTimer.Start();
        }

        private void OnAccordionAnimTick(object sender, EventArgs e)
        {
            float p = Math.Min(1f, (_animWatch.ElapsedMilliseconds - _animStartMs) / AnimDurationMs);
            float eased = MotionEase.OutQuintSoft(p);
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                r.CurrentDetailHeight = MotionEase.Lerp(r.StartDetailHeight, r.EndDetailHeight, eased);
            }
            LayoutAccordionRows();
            if (p >= 1f) _animTimer.Stop();
        }

        private void LayoutAccordionRows()
        {
            int ry = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                int dh = (int)Math.Round(r.CurrentDetailHeight);
                r.DetailPanel.Height = dh;
                r.Container.Location = new Point(0, ry);
                r.Container.Height = 32 + dh;
                ry += r.Container.Height;
            }
            _pkgContainer.Height = ry;
            _pkgCard.Height = 40 + ry + 10;
            int saveY = _pkgCard.Bottom + 16;
            _btnSave.Location = new Point(_margin, saveY);
            int targetClientH = saveY + 42 + 22;
            if (ClientSize.Height != targetClientH || ClientSize.Width != _contentW + (_margin * 2))
            {
                ClientSize = new Size(_contentW + (_margin * 2), targetClientH);
            }
        }
    }
}
