using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;

        private enum ActiveTab { Download, Convert, Files, Drive, Adobe, Dev }

        private Bitmap _backdropBitmap;
        private ToolTip _tip;

        // Header & Tabs
        private BrandHeader _header;
        private ElasticSegmentedControl _segmentedTabs;
        private readonly List<ActiveTab> _visibleTabs = new List<ActiveTab>();
        private readonly List<string> _hiddenTabKeys = new List<string>();
        private bool _hasCustomTabPrefs = false;
        private PillButton _btnAppUpdate;
        private IconButton _btnUpdateTools;
        private IconButton _btnSettings;
        private CrispLabel _lblTabHint;
        private CrispLabel _lblTabTitle;
        private IconButton _btnGuide;
        private bool _showTabHint;
        private GlassPanel _mainCard;

        // Shared footer
        private CleanProgressBar _progressBar;
        private CrispLabel _lblStatus;
        private PillButton _btnToggleLog;
        private TextBox _txtLog;

        // State
        private ActiveTab _activeTab = ActiveTab.Download;
        private bool _logExpanded = false;
        private bool _isInitializing = true;
        private AppUpdateInfo _availableUpdate = null;

        private readonly string _configPath;
        private float _dpiScale = 1f;

        public MainForm()
        {
            _configPath = Path.Combine(ToolManager.AppDataDir, "config.txt");

            InitializeUi();
            PopulateDownloadPresets();
            PopulateConvertPresets();
            LoadConfig();
            _isInitializing = false;

            AllowDrop = true;
            DragEnter += OnFormDragEnter;
            DragDrop += OnFormDragDrop;
            Shown += delegate
            {
                ReflowLayout();
                if (_activeTab == ActiveTab.Dev && _devMode == DevMode.Ports) RefreshDevPortsAsync();
                CheckAppUpdateAsync();
                RefreshDriveEmailAsync();
            };
        }

        public Bitmap GetBackdropBitmap()
        {
            int w = Math.Max(16, ClientSize.Width);
            int h = Math.Max(16, ClientSize.Height);
            // Pre-render once at generous max height so tab/drawer switches never re-render the backdrop
            if (_backdropBitmap == null || _backdropBitmap.Width != w || _backdropBitmap.Height < h)
            {
                int allocH = Math.Max(h, S(860));
                if (_backdropBitmap != null) _backdropBitmap.Dispose();
                _backdropBitmap = CrmBackdropRenderer.Render(w, Math.Max(16, allocH), false);
            }
            return _backdropBitmap;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Bitmap bg = GetBackdropBitmap();
            if (bg != null) e.Graphics.DrawImage(bg, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            else base.OnPaintBackground(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeDriveProbes();
                if (_backdropBitmap != null) { _backdropBitmap.Dispose(); _backdropBitmap = null; }
                if (_tip != null) { _tip.Dispose(); _tip = null; }
            }
            base.Dispose(disposing);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x20000;      // WS_MINIMIZEBOX so taskbar click minimizes/restores
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW fallback on Win10
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                // Visible subtle glass border drawn natively along the exact rounded DWM corners (#3A3A44 in COLORREF 0x00BBGGRR)
                int borderCol = 0x00443A3A;
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref borderCol, sizeof(int));
            }
            catch { }
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        private void InitializeUi()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            using (Graphics g = CreateGraphics())
            {
                _dpiScale = g.DpiX / 96f;
            }

            SuspendLayout();
            Text = AppInfo.Name;
            Icon = BrandAssets.CreateWindowIcon();
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(9.0f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;

            int margin = S(20);
            int cardPad = S(18);
            int cardW = S(616);
            int contentW = cardW - (cardPad * 2);
            int fullW = cardW + (margin * 2);
            int gap = S(8);

            // Integrated frameless Header (1-line logo + version + status + min/close)
            _header = new BrandHeader();
            _header.Location = new Point(0, 0);
            _header.Size = new Size(fullW, S(52));
            Controls.Add(_header);

            // CRM Elastic Segmented Control (exact replica of CrmElasticSegmented.tsx)
            int navY = S(64);
            _segmentedTabs = new ElasticSegmentedControl(new string[] { "" });
            _segmentedTabs.Location = new Point(margin, navY);
            _segmentedTabs.Size = new Size(S(500), S(40));
            _segmentedTabs.SelectedIndexChanged += delegate
            {
                int idx = _segmentedTabs.SelectedIndex;
                if (idx >= 0 && idx < _visibleTabs.Count)
                {
                    ActiveTab next = _visibleTabs[idx];
                    if (next != _activeTab) ApplyTabVisibility(next);
                }
            };
            Controls.Add(_segmentedTabs);

            _btnSettings = new IconButton(IconKind.Gear, "Configurações, pacotes e abas");
            _btnSettings.IsGhost = true;
            _btnSettings.Size = new Size(S(32), S(32));
            _btnSettings.Location = new Point(margin + cardW - _btnSettings.Width, navY + S(4));
            _btnSettings.Click += delegate { OpenSettingsDialog(); };
            Controls.Add(_btnSettings);

            _btnUpdateTools = new IconButton(IconKind.Refresh, "Atualizar motores instalados");
            _btnUpdateTools.IsGhost = true;
            _btnUpdateTools.Size = new Size(S(32), S(32));
            _btnUpdateTools.Location = new Point(_btnSettings.Left - _btnUpdateTools.Width - S(4), navY + S(4));
            _btnUpdateTools.Click += delegate { RunAllToolsUpdate(); };
            Controls.Add(_btnUpdateTools);

            _btnAppUpdate = new PillButton();
            _btnAppUpdate.Text = "Nova versão";
            _btnAppUpdate.ButtonStyle = PillButtonStyle.Secondary;
            _btnAppUpdate.Size = new Size(S(102), S(28));
            _btnAppUpdate.Location = new Point(_btnUpdateTools.Left - _btnAppUpdate.Width - S(6), navY + S(6));
            _btnAppUpdate.Visible = false;
            _btnAppUpdate.Click += delegate { ShowUpdatePromptIfAvailable(); };
            Controls.Add(_btnAppUpdate);

            _tip = new ToolTip();
            _tip.InitialDelay = 250;
            _tip.AutoPopDelay = 16000;
            _tip.ReshowDelay = 120;
            _tip.SetToolTip(_btnSettings, "Configurações: gerenciar/desinstalar pacotes sob demanda e ocultar abas");
            _tip.SetToolTip(_btnUpdateTools, "Atualizar todos os motores instalados (yt-dlp, rclone e gallery-dl)");
            _tip.SetToolTip(_btnAppUpdate, "Há uma nova versão do aplicativo disponível no GitHub");

            _lblTabTitle = new CrispLabel();
            _lblTabTitle.Font = BrandAssets.CreateBodyFont(13.5f, FontStyle.Bold);
            _lblTabTitle.ForeColor = BrandTheme.Foreground;
            _lblTabTitle.AlignCenter = true;
            _lblTabTitle.SetBounds(margin, S(114), cardW, S(28));
            Controls.Add(_lblTabTitle);

            _lblTabHint = new CrispLabel();
            _lblTabHint.Font = BrandAssets.CreateBodyFont(9f, FontStyle.Regular);
            _lblTabHint.ForeColor = BrandTheme.MutedForeground;
            _lblTabHint.AlignCenter = true;
            _lblTabHint.Visible = false;
            _lblTabHint.SetBounds(margin, S(142), cardW, S(20));
            Controls.Add(_lblTabHint);

            _btnGuide = new IconButton(IconKind.Chevron, "Mostrar dica");
            _btnGuide.IsGhost = true;
            _btnGuide.Size = new Size(S(28), S(28));
            _btnGuide.Click += delegate { ToggleGuide(); };
            Controls.Add(_btnGuide);
            _tip.SetToolTip(_btnGuide, "Mostrar ou ocultar a dica desta área (F1)");

            // Main CRM Glass Surface Card (.crm-surface)
            _mainCard = new GlassPanel();
            _mainCard.DrawGlassCard = true;
            _mainCard.CornerRadius = 14f;
            _mainCard.Location = new Point(margin, S(110));
            _mainCard.Width = cardW;
            Controls.Add(_mainCard);

            // Build tab containers inside _mainCard
            BuildDownloadTab(cardPad, contentW, gap, _tip);
            BuildConvertTab(cardPad, contentW, gap, _tip);
            BuildFilesTab(cardPad, contentW, gap, _tip);
            BuildDriveTab(cardPad, contentW, gap, _tip);
            BuildAdobeTab(cardPad, contentW, gap, _tip);
            BuildDevTab(cardPad, contentW, gap, _tip);
            RegisterWorkspaces();
            _mainCard.AutoScroll = true;

            // Shared Footer
            _progressBar = new CleanProgressBar();
            _progressBar.Size = new Size(cardW, S(6));
            Controls.Add(_progressBar);

            _btnToggleLog = new PillButton();
            _btnToggleLog.Text = "Ver detalhes";
            _btnToggleLog.Size = new Size(S(110), S(28));
            _btnToggleLog.Click += delegate { ToggleLogPanel(); };
            Controls.Add(_btnToggleLog);
            _tip.SetToolTip(_btnToggleLog, "Mostrar ou ocultar o registro da tarefa (Ctrl+L)");

            _lblStatus = new CrispLabel();
            _lblStatus.Text = "Pronto  ·  Ctrl+Tab para mudar de aba";
            _lblStatus.Font = BrandAssets.CreateBodyFont(8.6f, FontStyle.Regular);
            _lblStatus.ForeColor = BrandTheme.MutedForeground;
            _lblStatus.Size = new Size(cardW - _btnToggleLog.Width - S(8), S(24));
            Controls.Add(_lblStatus);

            _txtLog = new TextBox();
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.BackColor = BrandTheme.LogBg;
            _txtLog.ForeColor = Color.FromArgb(204, 204, 204);
            _txtLog.BorderStyle = BorderStyle.FixedSingle;
            _txtLog.Font = new Font("Consolas", 8.5f);
            _txtLog.Size = new Size(cardW, S(136));
            _txtLog.Visible = false;
            Controls.Add(_txtLog);

            ClientSize = new Size(fullW, S(460));
            ResumeLayout(true);
            RebuildVisibleTabs();

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (_isBusy && e.CloseReason == CloseReason.UserClosing)
                {
                    using (ConfirmCloseBusyForm dlg = new ConfirmCloseBusyForm(GetActiveTaskDescription()))
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK)
                        {
                            e.Cancel = true;
                            return;
                        }
                    }
                }
                SaveConfig();
                CancelDriveBackgroundProbe();
                KillActiveProcessQuietly();
            };
        }

        private void ToggleGuide()
        {
            _showTabHint = !_showTabHint;
            ReflowLayout();
        }

        private void ReflowLayout()
        {
            if (_workspaces == null) return;
            int margin = S(20);
            int cardPad = S(18);
            int cardW = S(616);
            int contentW = cardW - (cardPad * 2);
            int gap = S(8);
            if (_activeTab == ActiveTab.Download) LayoutDownload(contentW, gap);
            RefreshGuide();
            _lblTabHint.Visible = _showTabHint;
            _btnGuide.IsActive = _showTabHint;
            _btnGuide.AccessibleName = _showTabHint ? "Ocultar dica" : "Mostrar dica";
            _mainCard.Top = _showTabHint ? S(174) : S(152);
            Rectangle desktop = Screen.FromControl(this).WorkingArea;
            int footerHeight = S(14) + _progressBar.Height + S(10) + S(30)
                + (_logExpanded ? _txtLog.Height + S(14) : S(10));
            int available = Math.Max(S(120), desktop.Height - _mainCard.Top - footerHeight - S(12));
            int desired = CurrentWorkspace.Panel.Height + 2 * cardPad;
            _mainCard.AutoScrollMinSize = new Size(0, desired);
            _mainCard.Height = Math.Min(available, desired);

            // Position Shared Footer below main CRM card
            int fy = _mainCard.Bottom + S(14);

            _progressBar.Location = new Point(margin, fy);
            fy += _progressBar.Height + S(10);

            _lblStatus.Location = new Point(margin, fy + S(2));
            _btnToggleLog.Location = new Point(margin + cardW - _btnToggleLog.Width, fy);
            fy += S(30);

            _txtLog.Visible = _logExpanded;
            if (_logExpanded)
            {
                _txtLog.Location = new Point(margin, fy);
                fy += _txtLog.Height + S(14);
            }
            else
            {
                fy += S(10);
            }

            if (ClientSize.Width != cardW + (margin * 2) || ClientSize.Height != fy)
            {
                ClientSize = new Size(cardW + (margin * 2), fy);
            }
            if (Visible && WindowState == FormWindowState.Normal && Bottom > desktop.Bottom)
                Top = Math.Max(desktop.Top, desktop.Bottom - Height);
        }

        private CrispLabel CreateSectionLabel(string text, int x, int y, int width)
        {
            CrispLabel lbl = new CrispLabel();
            lbl.Text = text;
            lbl.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Bold);
            lbl.ForeColor = BrandTheme.SectionText;
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(width, S(16));
            return lbl;
        }

        private void ToggleLogPanel()
        {
            _logExpanded = !_logExpanded;
            _btnToggleLog.Text = _logExpanded ? "Fechar detalhes" : "Ver detalhes";
            ReflowLayout();
        }

        private void OpenExplorerDir(string dir)
        {
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
            }
            else
            {
                SetStatus("Pasta não encontrada.", true);
            }
        }

    }
}
