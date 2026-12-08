using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YtDlpSimple
{
    abstract class BrandedDialogForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_CAPTION_COLOR = 35;
        private Bitmap _backdrop;

        protected BrandedDialogForm(string windowTitle, FormStartPosition startPos)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Text = AppInfo.Name + " · " + windowTitle;
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedDialog;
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

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backdrop != null) { _backdrop.Dispose(); _backdrop = null; }
            base.Dispose(disposing);
        }

        protected void AddBrandedTopBar(int fullWidth, int margin, string headerTitle)
        {
            GlassPanel topBar = new GlassPanel();
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(fullWidth, 56);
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
                using (Pen div = new Pen(BrandTheme.BorderSubtle, 1f))
                {
                    g.DrawLine(div, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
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
            : base("Componentes necessários", FormStartPosition.CenterScreen)
        {
            SuspendLayout();

            int margin = 24;
            int contentW = 472;
            int fullW = contentW + (margin * 2);
            bool onlyRclone = missingRclone && !missingYtDlp && !missingFfmpeg && !missingGalleryDl;
            bool onlyGallery = missingGalleryDl && !missingYtDlp && !missingFfmpeg && !missingRclone;

            AddBrandedTopBar(fullW, margin, onlyRclone ? "MOTOR RCLONE NECESSÁRIO" : (onlyGallery ? "MOTOR GALLERY-DL NECESSÁRIO" : "COMPONENTES NECESSÁRIOS"));

            int y = 72;

            Label lblIntro = new Label();
            lblIntro.Text = onlyRclone
                ? "Para copiar pastas grandes da nuvem com retomada automática e estimativa de tamanho, este aplicativo usa o motor open-source rclone."
                : (onlyGallery
                    ? "Para baixar imagens e galerias de sites protegidos (Instagram, Behance, Pinterest, ArtStation, etc.), este aplicativo usa o motor open-source gallery-dl."
                    : "Este aplicativo é apenas uma interface gráfica. Os motores responsáveis pelos downloads, conversões e nuvem são projetos open-source oficiais.");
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

            if (missingYtDlp) cyCard = AddBullet(card, "• yt-dlp.exe (~23 MB) — motor principal de download", cyCard);
            if (missingFfmpeg) cyCard = AddBullet(card, "• FFmpeg (~88 MB) — conversão de arquivos e junção de vídeo+áudio", cyCard);
            if (missingRclone) cyCard = AddBullet(card, "• rclone.exe (~20 MB) — cópia rápida e retomável na nuvem", cyCard);
            if (missingGalleryDl) cyCard = AddBullet(card, "• gallery-dl.exe (~15 MB) — download de imagens e galerias", cyCard);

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

            if (missingYtDlp)
            {
                Controls.Add(CreateExternalLink("yt-dlp  →  " + ToolManager.YtDlpRepoUrl, ToolManager.YtDlpRepoUrl, margin, y, 8.5f));
                y += 22;
            }
            if (missingFfmpeg)
            {
                Controls.Add(CreateExternalLink("FFmpeg  →  " + ToolManager.FfmpegRepoUrl, ToolManager.FfmpegRepoUrl, margin, y, 8.5f));
                y += 22;
            }
            if (missingRclone)
            {
                Controls.Add(CreateExternalLink("rclone  →  " + ToolManager.RcloneRepoUrl, ToolManager.RcloneRepoUrl, margin, y, 8.5f));
                y += 22;
            }
            if (missingGalleryDl)
            {
                Controls.Add(CreateExternalLink("gallery-dl  →  " + ToolManager.GalleryDlRepoUrl, ToolManager.GalleryDlRepoUrl, margin, y, 8.5f));
                y += 22;
            }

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
}
