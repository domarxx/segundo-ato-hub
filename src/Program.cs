using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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

[assembly: AssemblyTitle("Segundo Ato Hub")]
[assembly: AssemblyProduct("Segundo Ato Hub")]
[assembly: AssemblyDescription("Hub de ferramentas de midia da Segundo Ato (yt-dlp, FFmpeg e rclone)")]
[assembly: AssemblyCompany("Segundo Ato")]
[assembly: AssemblyVersion("4.1.0.0")]
[assembly: AssemblyFileVersion("4.1.0.0")]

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
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ToolManager.MigrateLegacyAppDataIfNeeded();
            BrandAssets.Init();

            bool testSetupDialog = false;
            bool testUpdateDialog = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--test-setup", StringComparison.OrdinalIgnoreCase)) testSetupDialog = true;
                    if (string.Equals(a, "--test-update", StringComparison.OrdinalIgnoreCase)) testUpdateDialog = true;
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

            if (testUpdateDialog)
            {
                AppUpdateInfo mock = new AppUpdateInfo();
                mock.TagName = "v2.4.0";
                mock.LatestVersion = new Version(2, 4, 0);
                mock.PageUrl = AppInfo.RepoUrl + "/releases";
                mock.DirectExeUrl = "";
                mock.ReleaseNotes = "Melhorias de desempenho e novos presets de conversão.";
                using (UpdateAvailableForm dlg = new UpdateAvailableForm(mock))
                {
                    dlg.ShowDialog();
                }
                return;
            }

            Application.Run(new MainForm());
        }
    }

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
        private IconButton _btnUpdateYtDlp;
        private IconButton _btnSettings;
        private CrispLabel _lblTabHint;
        private Label _btnCloseTabHint;
        private bool _showTabHint = true;
        private GlassPanel _mainCard;

        // Shared footer
        private CleanProgressBar _progressBar;
        private CrispLabel _lblStatus;
        private IconButton _btnToggleLog;
        private TextBox _txtLog;

        // State
        private ActiveTab _activeTab = ActiveTab.Download;
        private bool _batchMode = false;
        private bool _advancedExpanded = false;
        private bool _logExpanded = false;
        private bool _isBusy = false;
        private bool _isRunningAction = false;
        private bool _cancelRequested = false;
        private bool _isInitializing = true;
        private string _activeBusyBadge = "";
        private string _loadedStreamsUrl = "";
        private readonly List<string> _convInputFiles = new List<string>();
        private AppUpdateInfo _availableUpdate = null;

        private Process _activeProcess;
        private WebClient _activeWebClient;
        private readonly object _procLock = new object();

        private readonly string _configPath;
        private float _dpiScale = 1f;
        private static readonly Regex ProgressRegex = new Regex(@"\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+(.+)", RegexOptions.Compiled);
        private static readonly Regex RcloneStatsRegex = new Regex(@"(\d+(?:\.\d+)?\s*[KMGT]?i?B\s*/\s*\d+(?:\.\d+)?\s*[KMGT]?i?B),\s*(\d+)%,\s*([^,\r\n]+)(?:,\s*(ETA\s*[^\r\n]+))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
            _segmentedTabs = new ElasticSegmentedControl(new string[] { "Baixar", "Mídia", "Arquivos", "Drive", "Adobe" });
            _segmentedTabs.Location = new Point(margin, navY);
            _segmentedTabs.Size = new Size(S(500), S(35));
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
            _btnSettings.Location = new Point(margin + cardW - _btnSettings.Width, navY + S(1));
            _btnSettings.Click += delegate { OpenSettingsDialog(); };
            Controls.Add(_btnSettings);

            _btnUpdateYtDlp = new IconButton(IconKind.Refresh, "Atualizar motores instalados");
            _btnUpdateYtDlp.IsGhost = true;
            _btnUpdateYtDlp.Size = new Size(S(32), S(32));
            _btnUpdateYtDlp.Location = new Point(_btnSettings.Left - _btnUpdateYtDlp.Width - S(4), navY + S(1));
            _btnUpdateYtDlp.Click += delegate { RunAllToolsUpdate(); };
            Controls.Add(_btnUpdateYtDlp);

            _btnAppUpdate = new PillButton();
            _btnAppUpdate.Text = "Nova versão";
            _btnAppUpdate.ButtonStyle = PillButtonStyle.Accent;
            _btnAppUpdate.Size = new Size(S(102), S(28));
            _btnAppUpdate.Location = new Point(_btnUpdateYtDlp.Left - _btnAppUpdate.Width - S(6), navY + S(3));
            _btnAppUpdate.Visible = false;
            _btnAppUpdate.Click += delegate { ShowUpdatePromptIfAvailable(); };
            Controls.Add(_btnAppUpdate);

            _tip = new ToolTip();
            _tip.InitialDelay = 250;
            _tip.AutoPopDelay = 16000;
            _tip.ReshowDelay = 120;
            _tip.SetToolTip(_btnSettings, "Configurações: gerenciar/desinstalar pacotes sob demanda e ocultar abas");
            _tip.SetToolTip(_btnUpdateYtDlp, "Atualizar todos os motores instalados (yt-dlp, rclone e gallery-dl)");
            _tip.SetToolTip(_btnAppUpdate, "Há uma nova versão do aplicativo disponível no GitHub");

            // Subtle 1-line description below tabs (dismissible via ×)
            _lblTabHint = new CrispLabel();
            _lblTabHint.Font = BrandAssets.CreateBodyFont(7.7f, FontStyle.Regular);
            _lblTabHint.ForeColor = BrandTheme.MutedForeground;
            _lblTabHint.Location = new Point(margin + S(2), S(104));
            _lblTabHint.Size = new Size(cardW - S(24), S(16));
            Controls.Add(_lblTabHint);

            _btnCloseTabHint = new Label();
            _btnCloseTabHint.Text = "×";
            _btnCloseTabHint.Font = BrandAssets.CreateBodyFont(9.5f, FontStyle.Regular);
            _btnCloseTabHint.ForeColor = BrandTheme.MutedForeground;
            _btnCloseTabHint.BackColor = Color.Transparent;
            _btnCloseTabHint.TextAlign = ContentAlignment.MiddleCenter;
            _btnCloseTabHint.Cursor = Cursors.Hand;
            _btnCloseTabHint.Location = new Point(margin + cardW - S(18), S(102));
            _btnCloseTabHint.Size = new Size(S(18), S(18));
            _btnCloseTabHint.MouseEnter += delegate { _btnCloseTabHint.ForeColor = BrandTheme.Foreground; };
            _btnCloseTabHint.MouseLeave += delegate { _btnCloseTabHint.ForeColor = BrandTheme.MutedForeground; };
            _btnCloseTabHint.Click += delegate
            {
                _showTabHint = false;
                ReflowLayout();
                SaveConfig();
            };
            Controls.Add(_btnCloseTabHint);
            _tip.SetToolTip(_btnCloseTabHint, "Ocultar descrição da aba");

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

            // Shared Footer
            _progressBar = new CleanProgressBar();
            _progressBar.Size = new Size(cardW, S(6));
            Controls.Add(_progressBar);

            _btnToggleLog = new IconButton(IconKind.Terminal, "Mostrar ou ocultar detalhes");
            _btnToggleLog.IsGhost = true;
            _btnToggleLog.Size = new Size(S(28), S(28));
            _btnToggleLog.Click += delegate { ToggleLogPanel(); };
            Controls.Add(_btnToggleLog);
            _tip.SetToolTip(_btnToggleLog, "Mostrar / ocultar log de detalhes");

            _lblStatus = new CrispLabel();
            _lblStatus.Text = "Pronto para baixar, converter ou copiar do Drive.";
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

        private static string GetTabKey(ActiveTab tab)
        {
            if (tab == ActiveTab.Convert) return "midia";
            if (tab == ActiveTab.Files) return "arquivos";
            if (tab == ActiveTab.Drive) return "drive";
            if (tab == ActiveTab.Adobe) return "adobe";
            if (tab == ActiveTab.Dev) return "dev";
            return "baixar";
        }

        private static string GetTabLabel(ActiveTab tab)
        {
            if (tab == ActiveTab.Convert) return "Mídia";
            if (tab == ActiveTab.Files) return "Arquivos";
            if (tab == ActiveTab.Drive) return "Drive";
            if (tab == ActiveTab.Adobe) return "Adobe";
            if (tab == ActiveTab.Dev) return "Dev";
            return "Baixar";
        }

        private static string GetTabDescription(ActiveTab tab)
        {
            if (tab == ActiveTab.Download) return "Baixa vídeos, áudios, imagens, galerias e torrents de mais de 1.000 sites (YouTube, Instagram, etc.).";
            if (tab == ActiveTab.Convert) return "Converte vídeos, áudios e imagens, otimiza peso, corta silêncios e faz upscale IA.";
            if (tab == ActiveTab.Files) return "Extrai ou cria arquivos .zip, .7z e .rar, além de comprimir, juntar ou dividir PDFs.";
            if (tab == ActiveTab.Drive) return "Copia e sincroniza pastas entre Google Drive, OneDrive, Dropbox, Zoho e seu PC.";
            if (tab == ActiveTab.Adobe) return "Dispara automações e ferramentas HUB2ATO direto no Adobe After Effects aberto.";
            if (tab == ActiveTab.Dev) return "Libera portas localhost, inspeciona JSON/JWT/Base64/Hash offline e limpa node_modules/.venv.";
            return "";
        }

        private void RebuildVisibleTabs()
        {
            ActiveTab[] all = new ActiveTab[] { ActiveTab.Download, ActiveTab.Convert, ActiveTab.Files, ActiveTab.Drive, ActiveTab.Adobe, ActiveTab.Dev };
            _visibleTabs.Clear();
            List<string> labels = new List<string>();
            List<string> tips = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                if (!_hiddenTabKeys.Contains(GetTabKey(all[i])))
                {
                    _visibleTabs.Add(all[i]);
                    labels.Add(GetTabLabel(all[i]));
                    tips.Add(GetTabLabel(all[i]) + ": " + GetTabDescription(all[i]));
                }
            }
            if (_visibleTabs.Count == 0)
            {
                _visibleTabs.Add(ActiveTab.Download);
                labels.Add("Baixar");
                tips.Add("Baixar: " + GetTabDescription(ActiveTab.Download));
            }

            int activeIdx = _visibleTabs.IndexOf(_activeTab);
            if (activeIdx < 0)
            {
                activeIdx = 0;
                _activeTab = _visibleTabs[0];
            }

            int maxSegW = (_btnAppUpdate != null && _btnAppUpdate.Visible)
                ? (_btnAppUpdate.Left - _segmentedTabs.Left - S(8))
                : (_btnUpdateYtDlp.Left - _segmentedTabs.Left - S(8));
            int segW = Math.Min(maxSegW, Math.Max(S(120), _visibleTabs.Count * S(88)));
            _segmentedTabs.Width = segW;
            _segmentedTabs.SetLabels(labels.ToArray(), activeIdx);
            _segmentedTabs.SetTooltips(_tip, tips.ToArray());
            if (_lblTabHint != null) _lblTabHint.Text = GetTabDescription(_activeTab);

            _panelDownload.Visible = (_activeTab == ActiveTab.Download);
            _panelConvert.Visible = (_activeTab == ActiveTab.Convert);
            _panelFiles.Visible = (_activeTab == ActiveTab.Files);
            _panelDrive.Visible = (_activeTab == ActiveTab.Drive);
            _panelAdobe.Visible = (_activeTab == ActiveTab.Adobe);
            _panelDev.Visible = (_activeTab == ActiveTab.Dev);
            ReflowLayout();
        }

        private void OpenSettingsDialog()
        {
            if (_isBusy) return;
            List<string> keys = new List<string>(new string[] { "baixar", "midia", "arquivos", "drive", "adobe", "dev" });
            List<string> labels = new List<string>(new string[] { "Baixar", "Mídia", "Arquivos", "Drive", "Adobe", "Dev" });
            List<string> descs = new List<string>(new string[]
            {
                GetTabDescription(ActiveTab.Download),
                GetTabDescription(ActiveTab.Convert),
                GetTabDescription(ActiveTab.Files),
                GetTabDescription(ActiveTab.Drive),
                GetTabDescription(ActiveTab.Adobe),
                GetTabDescription(ActiveTab.Dev)
            });
            using (SettingsForm dlg = new SettingsForm(keys, labels, descs, _hiddenTabKeys))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _hasCustomTabPrefs = true;
                    _hiddenTabKeys.Clear();
                    _hiddenTabKeys.AddRange(dlg.HiddenTabsResult);
                    RebuildVisibleTabs();
                    SaveConfig();
                    if (dlg.PackagesChanged)
                    {
                        UpdateDriveAccountUi();
                        SetStatus("Configurações e pacotes atualizados.", false);
                    }
                }
                else if (dlg.PackagesChanged)
                {
                    UpdateDriveAccountUi();
                    SetStatus("Pacote desinstalado com sucesso.", false);
                }
            }
        }

        private void SwitchTab(ActiveTab tab)
        {
            if (_isBusy) return;
            int idx = _visibleTabs.IndexOf(tab);
            if (idx < 0)
            {
                _hiddenTabKeys.Remove(GetTabKey(tab));
                RebuildVisibleTabs();
                idx = _visibleTabs.IndexOf(tab);
            }
            if (idx >= 0) _segmentedTabs.SelectedIndex = idx;
            ApplyTabVisibility(tab);
        }

        private void ApplyTabVisibility(ActiveTab tab)
        {
            if (_activeTab == tab && _panelDownload.Visible == (tab == ActiveTab.Download)) return;
            SuspendLayout();
            _activeTab = tab;
            _panelDownload.Visible = (tab == ActiveTab.Download);
            _panelConvert.Visible = (tab == ActiveTab.Convert);
            _panelFiles.Visible = (tab == ActiveTab.Files);
            _panelDrive.Visible = (tab == ActiveTab.Drive);
            _panelAdobe.Visible = (tab == ActiveTab.Adobe);
            _panelDev.Visible = (tab == ActiveTab.Dev);
            if (_lblTabHint != null) _lblTabHint.Text = GetTabDescription(tab);
            if (tab == ActiveTab.Drive)
            {
                UpdateDriveAccountUi();
                if (string.IsNullOrEmpty(_connectedDriveEmail)) RefreshDriveEmailAsync();
            }
            else if (tab == ActiveTab.Adobe)
            {
                RefreshAdobeHostUi();
            }
            else if (tab == ActiveTab.Dev && _lstDevPorts.Items.Count == 0)
            {
                RefreshDevPortsAsync();
            }
            ReflowLayout();
            ResumeLayout(false);
        }

        private void ReflowLayout()
        {
            int margin = S(20);
            int cardPad = S(18);
            int cardW = S(616);
            int contentW = cardW - (cardPad * 2);
            int gap = S(8);
            int halfGap = S(12);
            int formatW = S(268);

            // Reflow Download Tab
            int dy = 0;
            _chipDlModeVideo.Location = new Point(0, dy);
            _chipDlModeImages.Location = new Point(_chipDlModeVideo.Right + S(6), dy);
            _chipDlModeDirect.Location = new Point(_chipDlModeImages.Right + S(6), dy);
            dy += S(38);

            _lblUrl.Location = new Point(0, dy);
            dy += S(20);

            if (_batchMode)
            {
                _txtUrl.Visible = false;
                _txtBatchUrls.Visible = true;
                _txtBatchUrls.Location = new Point(0, dy);
                dy += _txtBatchUrls.Height + S(6);

                _btnPaste.Location = new Point(0, dy);
                _btnFetchFormats.Visible = false;
                _btnToggleBatch.Location = new Point(contentW - _btnToggleBatch.Width, dy);
                dy += _btnPaste.Height;
            }
            else
            {
                _txtBatchUrls.Visible = false;
                _txtUrl.Visible = true;
                _btnFetchFormats.Visible = true;
                _txtUrl.Location = new Point(0, dy);
                _btnPaste.Location = new Point(_txtUrl.Right + gap, dy);
                _btnFetchFormats.Location = new Point(_btnPaste.Right + gap, dy);
                _btnToggleBatch.Location = new Point(_btnFetchFormats.Right + gap, dy);
                dy += _txtUrl.Height;
            }

            if (_lblUrlError.Visible)
            {
                _lblUrlError.Location = new Point(0, dy + S(3));
                dy += S(22);
            }
            else
            {
                dy += S(14);
            }

            _lblFolder.Location = new Point(0, dy);
            dy += S(20);
            _txtFolder.Location = new Point(0, dy);
            _btnBrowse.Location = new Point(_txtFolder.Right + gap, dy);
            dy += _txtFolder.Height + S(14);

            bool isDirect = (_downloadMode == DownloadMode.DirectTorrent);
            bool isImages = (_downloadMode == DownloadMode.Images);
            _lblFormat.Visible = !isDirect;
            _cmbFormat.Visible = !isDirect;
            _lblQuality.Visible = !isDirect && !isImages;
            _cmbQuality.Visible = !isDirect && !isImages;
            _lblDlDirectHint.Visible = isDirect;

            if (isDirect)
            {
                _lblDlDirectHint.Location = new Point(0, dy);
                dy += S(28);
            }
            else if (isImages)
            {
                _lblFormat.Location = new Point(0, dy);
                _lblFormat.Width = contentW;
                dy += S(20);
                _cmbFormat.Location = new Point(0, dy);
                _cmbFormat.Width = contentW;
                dy += _cmbFormat.Height + S(10);
            }
            else
            {
                _lblFormat.Location = new Point(0, dy);
                _lblFormat.Width = formatW;
                _lblQuality.Location = new Point(formatW + halfGap, dy);
                dy += S(20);
                _cmbFormat.Location = new Point(0, dy);
                _cmbFormat.Width = formatW;
                _cmbQuality.Location = new Point(formatW + halfGap, dy);
                dy += _cmbFormat.Height + S(10);
            }

            _chkPlaylist.Visible = !isDirect && !isImages;
            _chkPlaylist.Location = new Point(0, dy + S(4));
            _btnToggleAdvanced.Location = new Point(contentW - _btnToggleAdvanced.Width, dy);
            _lblAdvancedHint.Location = new Point(_btnToggleAdvanced.Left - _lblAdvancedHint.Width - S(4), dy + S(4));
            dy += S(34);

            _panelAdvanced.Visible = _advancedExpanded;
            if (_advancedExpanded)
            {
                _panelAdvanced.Location = new Point(0, dy);
                dy += _panelAdvanced.Height + S(12);
            }
            else
            {
                dy += S(2);
            }

            _btnDownload.Location = new Point(0, dy);
            _btnOpenFolder.Location = new Point(_btnDownload.Right + gap, dy);
            dy += _btnDownload.Height + S(2);
            _panelDownload.Height = dy;

            // Subtle tab description bar below segmented control
            if (_lblTabHint != null && _btnCloseTabHint != null)
            {
                _lblTabHint.Visible = _showTabHint;
                _btnCloseTabHint.Visible = _showTabHint;
                _mainCard.Location = new Point(margin, _showTabHint ? S(126) : S(110));
            }

            // Size main CRM Glass Card tightly around active tab
            GlassPanel activePanel = (_activeTab == ActiveTab.Download) ? _panelDownload
                : (_activeTab == ActiveTab.Convert ? _panelConvert
                : (_activeTab == ActiveTab.Files ? _panelFiles
                : (_activeTab == ActiveTab.Drive ? _panelDrive
                : (_activeTab == ActiveTab.Adobe ? _panelAdobe : _panelDev))));
            _mainCard.Height = activePanel.Height + (cardPad * 2);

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
        }

        private CrispLabel CreateSectionLabel(string text, int x, int y, int width)
        {
            CrispLabel lbl = new CrispLabel();
            lbl.Text = text;
            lbl.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
            lbl.ForeColor = BrandTheme.MutedForeground;
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(width, S(16));
            return lbl;
        }

        private void ToggleLogPanel()
        {
            _logExpanded = !_logExpanded;
            _btnToggleLog.IsActive = _logExpanded;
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

        private void LoadConfig()
        {
            string defaultDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            _txtFolder.Text = defaultDownloads;
            _customConvFolder = defaultDownloads;
            _lastLocalDriveFolder = defaultDownloads;
            _txtDriveFolder.Text = defaultDownloads;
            int savedWinX = int.MinValue;
            int savedWinY = int.MinValue;

            try
            {
                if (File.Exists(_configPath))
                {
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
                        else if (key == "conv_folder" && !string.IsNullOrEmpty(val))
                        {
                            _customConvFolder = val;
                        }
                        else if (key == "drive_folder" && !string.IsNullOrEmpty(val))
                        {
                            _lastLocalDriveFolder = val;
                            _txtDriveFolder.Text = val;
                        }
                        else if (key == "drive_email" && !string.IsNullOrEmpty(val))
                        {
                            _connectedDriveEmail = val;
                        }
                        else if (key == "drive_cloud" && !string.IsNullOrEmpty(val))
                        {
                            _selectedCloud = ToolManager.ParseCloudKey(val);
                        }
                        else if (key == "hidden_tabs")
                        {
                            _hasCustomTabPrefs = true;
                            _hiddenTabKeys.Clear();
                            foreach (string part in val.Split(','))
                            {
                                string tk = part.Trim().ToLowerInvariant();
                                if (!string.IsNullOrEmpty(tk) && !_hiddenTabKeys.Contains(tk)) _hiddenTabKeys.Add(tk);
                            }
                        }
                        else if (key == "ae_path" && !string.IsNullOrEmpty(val))
                        {
                            _customAfterEffectsPath = val;
                        }
                        else if (key == "hide_tab_hint")
                        {
                            _showTabHint = (val != "1");
                        }
                        else if (key == "win_x")
                        {
                            int xVal;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out xVal)) savedWinX = xVal;
                        }
                        else if (key == "win_y")
                        {
                            int yVal;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out yVal)) savedWinY = yVal;
                        }
                        else if (key == "format")
                        {
                            for (int i = 0; i < _cmbFormat.Items.Count; i++)
                            {
                                FormatPreset p = _cmbFormat.Items[i] as FormatPreset;
                                if (p != null && !p.IsSeparator && p.Key == val) { _cmbFormat.SelectedIndex = i; break; }
                            }
                        }
                    }
                }
            }
            catch { }

            if (savedWinX != int.MinValue && savedWinY != int.MinValue && IsWindowPositionVisible(savedWinX, savedWinY))
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(savedWinX, savedWinY);
            }

            UpdateConvFolderState();
            UpdateDownloadFormatControlStates();
            LoadDriveHistory();
            SelectCloudProvider(_selectedCloud, false);
            RefreshAdobeHostUi();
            // Auto-hide Adobe tab when no supported Adobe host is detected (unless user customized tabs)
            if (!_hasCustomTabPrefs && string.IsNullOrEmpty(_detectedAfterEffectsPath) && !_hiddenTabKeys.Contains("adobe"))
            {
                _hiddenTabKeys.Add("adobe");
            }
            RebuildVisibleTabs();
        }

        private static bool IsWindowPositionVisible(int x, int y)
        {
            Rectangle headerProbe = new Rectangle(x + 20, y + 10, 120, 36);
            foreach (Screen scr in Screen.AllScreens)
            {
                if (scr.WorkingArea.IntersectsWith(headerProbe)) return true;
            }
            return false;
        }

        private void SaveConfig()
        {
            if (_isInitializing) return;
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                FormatPreset p = _cmbFormat.SelectedItem as FormatPreset;
                string fmtKey = (p != null && !p.IsSeparator) ? p.Key : "video_mp4_compat";
                if (!_sameFolderAsInput && !string.IsNullOrWhiteSpace(_txtConvFolder.Text))
                {
                    _customConvFolder = _txtConvFolder.Text.Trim();
                }
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("folder=" + _txtFolder.Text.Trim());
                sb.AppendLine("conv_folder=" + _customConvFolder);
                string localDriveToSave = (_driveToDriveMode || _drivePcToDriveMode) ? _lastLocalDriveFolder : _txtDriveFolder.Text.Trim();
                if (!string.IsNullOrEmpty(localDriveToSave)) sb.AppendLine("drive_folder=" + localDriveToSave);
                if (!string.IsNullOrEmpty(_connectedDriveEmail)) sb.AppendLine("drive_email=" + _connectedDriveEmail);
                sb.AppendLine("drive_cloud=" + ToolManager.GetCloudKey(_selectedCloud));
                if (_hasCustomTabPrefs) sb.AppendLine("hidden_tabs=" + string.Join(",", _hiddenTabKeys.ToArray()));
                if (!string.IsNullOrEmpty(_customAfterEffectsPath)) sb.AppendLine("ae_path=" + _customAfterEffectsPath);
                if (!_showTabHint) sb.AppendLine("hide_tab_hint=1");
                sb.AppendLine("format=" + fmtKey);
                if (WindowState == FormWindowState.Normal && IsWindowPositionVisible(Location.X, Location.Y))
                {
                    sb.AppendLine("win_x=" + Location.X.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("win_y=" + Location.Y.ToString(CultureInfo.InvariantCulture));
                }
                File.WriteAllText(_configPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private void CheckAppUpdateAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                AppUpdateInfo update = AppUpdateChecker.CheckLatestUpdate();
                if (update == null) return;

                RunOnUi(delegate
                {
                    _availableUpdate = update;
                    _btnAppUpdate.Text = "Nova " + update.TagName;
                    _btnAppUpdate.Visible = true;
                    RebuildVisibleTabs();

                    if (!_isBusy)
                    {
                        SetStatus("Nova versão " + update.TagName + " disponível no GitHub!", false);
                        ShowUpdatePromptIfAvailable();
                    }
                });
            });
        }

        private void ShowUpdatePromptIfAvailable()
        {
            if (_isBusy || _availableUpdate == null) return;

            using (UpdateAvailableForm dlg = new UpdateAvailableForm(_availableUpdate))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    StartAppSelfUpdate(_availableUpdate);
                }
            }
        }

        private void StartAppSelfUpdate(AppUpdateInfo info)
        {
            if (_isBusy || info == null) return;
            if (string.IsNullOrEmpty(info.DirectExeUrl))
            {
                try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                return;
            }

            string currentExe = Application.ExecutablePath;
            string newExe = currentExe + ".new";

            BeginBusyState("ATUALIZANDO", true, true);
            SetStatus("Baixando " + info.TagName + " do GitHub...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    RunOnUi(delegate { AppendLog("> Baixando atualização de " + info.DirectExeUrl); });
                    DownloadFileWithProgress(info.DirectExeUrl, newExe, "Baixando " + info.TagName);

                    if (!_cancelRequested)
                    {
                        FileInfo fi = new FileInfo(newExe);
                        if (!fi.Exists || fi.Length < 40000)
                        {
                            throw new Exception("Arquivo baixado inválido ou incompleto.");
                        }
                        byte[] hdr = new byte[2];
                        using (FileStream fs = File.OpenRead(newExe))
                        {
                            fs.Read(hdr, 0, 2);
                        }
                        if (hdr[0] != (byte)'M' || hdr[1] != (byte)'Z')
                        {
                            throw new Exception("O download não retornou um executável Windows válido.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    errorMsg = ex.Message;
                    try { if (File.Exists(newExe)) File.Delete(newExe); } catch { }
                }

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        try { if (File.Exists(newExe)) File.Delete(newExe); } catch { }
                        _progressBar.Value = 0;
                        _header.SetBadge("PRONTO", BrandTheme.MutedForeground);
                        SetStatus("Atualização cancelada.", false);
                        return;
                    }

                    if (!string.IsNullOrEmpty(errorMsg))
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        AppendLog("ERRO na atualização: " + errorMsg);
                        SetStatus("Falha ao baixar atualização automaticamente. Abrindo GitHub...", true);
                        try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                        return;
                    }

                    // Apply replacement and relaunch cleanly via cmd
                    try
                    {
                        SaveConfig();
                        string script = string.Format(
                            "/C ping 127.0.0.1 -n 2 > nul & move /Y \"{0}\" \"{1}\" > nul & start \"\" \"{1}\"",
                            newExe, currentExe);
                        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", script);
                        psi.CreateNoWindow = true;
                        psi.UseShellExecute = false;
                        using (Process p = Process.Start(psi)) { }
                        Application.Exit();
                    }
                    catch (Exception ex)
                    {
                        AppendLog("ERRO ao aplicar atualização: " + ex.Message);
                        SetStatus("Não foi possível substituir o arquivo nesta pasta. Abrindo GitHub...", true);
                        try { Process.Start(new ProcessStartInfo(info.PageUrl) { UseShellExecute = true }); } catch { }
                    }
                });
            });
        }

        private bool EnsureSingleToolReadyOrPrompt(string toolKey, Action onReadyAfterInstall)
        {
            bool installed = (toolKey == "aria2" && !string.IsNullOrEmpty(ToolManager.GetAria2Path()))
                || (toolKey == "realesrgan" && !string.IsNullOrEmpty(ToolManager.GetRealEsrganPath()))
                || (toolKey == "7zip" && !string.IsNullOrEmpty(ToolManager.GetSevenZipPath()))
                || (toolKey == "pdfcpu" && !string.IsNullOrEmpty(ToolManager.GetPdfCpuPath()))
                || (toolKey == "whisper" && !string.IsNullOrEmpty(ToolManager.GetWhisperExePath()) && !string.IsNullOrEmpty(ToolManager.GetWhisperModelPath()));
            if (installed) return true;
            if (_isBusy) return false;

            using (DependencyPromptForm dlg = new DependencyPromptForm(new string[] { toolKey }, ToolManager.LocalBinDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. O componente é necessário para continuar.", true);
                    return false;
                }
            }

            BeginBusyState("INSTALANDO", true, true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    if (!Directory.Exists(ToolManager.LocalBinDir)) Directory.CreateDirectory(ToolManager.LocalBinDir);
                    if (toolKey == "aria2")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "aria2.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando aria2c de " + ToolManager.Aria2DownloadUrl); SetStatus("Baixando aria2c oficial...", false); });
                        DownloadFileWithProgress(ToolManager.Aria2DownloadUrl, tmpZip, "Baixando aria2c");
                        if (!_cancelRequested)
                        {
                            ExtractSingleExeFromZip(tmpZip, "aria2c.exe", ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "realesrgan")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "realesrgan.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando Real-ESRGAN de " + ToolManager.RealEsrganDownloadUrl); SetStatus("Baixando Real-ESRGAN oficial (~40 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.RealEsrganDownloadUrl, tmpZip, "Baixando Real-ESRGAN");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate { _progressBar.Indeterminate = true; SetStatus("Extraindo Real-ESRGAN e modelos IA...", false); });
                            if (!Directory.Exists(ToolManager.RealEsrganDir)) Directory.CreateDirectory(ToolManager.RealEsrganDir);
                            using (ZipArchive arch = ZipFile.OpenRead(tmpZip))
                            {
                                foreach (ZipArchiveEntry entry in arch.Entries)
                                {
                                    if (string.IsNullOrEmpty(entry.Name)) continue;
                                    string destPath = Path.Combine(ToolManager.RealEsrganDir, entry.FullName.Replace('/', '\\'));
                                    string parent = Path.GetDirectoryName(destPath);
                                    if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
                                    entry.ExtractToFile(destPath, true);
                                }
                            }
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "7zip")
                    {
                        string tmp7zr = Path.Combine(ToolManager.LocalBinDir, "7zr.tmp.exe");
                        string tmpPkg = Path.Combine(ToolManager.LocalBinDir, "7zpkg.tmp.exe");
                        RunOnUi(delegate { AppendLog("> Baixando 7-Zip oficial (portátil)..."); SetStatus("Baixando 7-Zip CLI oficial (~2 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.SevenZipRunnerUrl, tmp7zr, "Baixando 7zr");
                        if (!_cancelRequested) DownloadFileWithProgress(ToolManager.SevenZipPackageUrl, tmpPkg, "Baixando 7-Zip");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate { _progressBar.Indeterminate = true; SetStatus("Extraindo 7z.exe e 7z.dll...", false); });
                            RunToolProcess(tmp7zr, "x " + ToolManager.QuoteArg(tmpPkg) + " -o" + ToolManager.QuoteArg(ToolManager.LocalBinDir) + " -y 7z.exe 7z.dll", null, null);
                        }
                        try { if (File.Exists(tmp7zr)) File.Delete(tmp7zr); } catch { }
                        try { if (File.Exists(tmpPkg)) File.Delete(tmpPkg); } catch { }
                    }
                    else if (toolKey == "pdfcpu")
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "pdfcpu.zip.part");
                        RunOnUi(delegate { AppendLog("> Baixando pdfcpu de " + ToolManager.PdfCpuDownloadUrl); SetStatus("Baixando pdfcpu oficial (~7 MB)...", false); });
                        DownloadFileWithProgress(ToolManager.PdfCpuDownloadUrl, tmpZip, "Baixando pdfcpu");
                        if (!_cancelRequested)
                        {
                            ExtractSingleExeFromZip(tmpZip, "pdfcpu.exe", ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }
                    else if (toolKey == "whisper")
                    {
                        if (!Directory.Exists(ToolManager.WhisperDir)) Directory.CreateDirectory(ToolManager.WhisperDir);
                        if (string.IsNullOrEmpty(ToolManager.GetWhisperExePath()))
                        {
                            string tmpZip = Path.Combine(ToolManager.LocalBinDir, "whisper.zip.part");
                            RunOnUi(delegate { AppendLog("> Baixando whisper.cpp de " + ToolManager.WhisperDownloadUrl); SetStatus("Baixando motor whisper.cpp (~9 MB)...", false); });
                            DownloadFileWithProgress(ToolManager.WhisperDownloadUrl, tmpZip, "Baixando whisper.cpp");
                            if (!_cancelRequested)
                            {
                                using (ZipArchive arch = ZipFile.OpenRead(tmpZip))
                                {
                                    foreach (ZipArchiveEntry entry in arch.Entries)
                                    {
                                        if (string.IsNullOrEmpty(entry.Name)) continue;
                                        string n = entry.Name.ToLowerInvariant();
                                        if (n == "whisper-cli.exe" || n.EndsWith(".dll"))
                                        {
                                            entry.ExtractToFile(Path.Combine(ToolManager.WhisperDir, entry.Name), true);
                                        }
                                    }
                                }
                                try { File.Delete(tmpZip); } catch { }
                            }
                            else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                        }
                        if (!_cancelRequested && string.IsNullOrEmpty(ToolManager.GetWhisperModelPath()))
                        {
                            string modelDest = Path.Combine(ToolManager.WhisperDir, "ggml-small-q5_1.bin");
                            string modelPart = modelDest + ".part";
                            RunOnUi(delegate { AppendLog("> Baixando modelo PT-BR (ggml-small-q5_1.bin)..."); SetStatus("Baixando modelo IA PT-BR (~190 MB)...", false); });
                            DownloadFileWithProgress(ToolManager.WhisperModelUrl, modelPart, "Baixando modelo Whisper");
                            if (!_cancelRequested && File.Exists(modelPart))
                            {
                                if (File.Exists(modelDest)) File.Delete(modelDest);
                                File.Move(modelPart, modelDest);
                            }
                            else if (File.Exists(modelPart)) { try { File.Delete(modelPart); } catch { } }
                        }
                    }
                }
                catch (Exception ex) { if (!_cancelRequested) errorMsg = ex.Message; }
                finally { lock (_procLock) { _activeWebClient = null; } }

                RunOnUi(delegate
                {
                    EndBusyState();
                    if (_cancelRequested) { _progressBar.Value = 0; _header.SetBadge("CANCELADO", BrandTheme.MutedForeground); SetStatus("Instalação cancelada.", false); }
                    else if (errorMsg != null) { _progressBar.Value = 0; _header.SetBadge("ERRO", BrandTheme.Accent); SetStatus("Erro ao instalar: " + errorMsg, true); }
                    else { _progressBar.Value = 100; _header.SetBadge("PRONTO", BrandTheme.Success); SetStatus("Componente instalado! Iniciando...", false); if (onReadyAfterInstall != null) onReadyAfterInstall(); }
                });
            });
            return false;
        }

        private static void ExtractSingleExeFromZip(string zipPath, string exeName, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (!string.IsNullOrEmpty(entry.Name) && entry.Name.Equals(exeName, StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(Path.Combine(destDir, exeName), true);
                        return;
                    }
                }
            }
            throw new Exception(exeName + " não encontrado no arquivo baixado.");
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, Action onReadyAfterInstall)
        {
            return EnsureToolsReadyOrPrompt(needYtDlp, needFfmpeg, false, onReadyAfterInstall);
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, bool needRclone, Action onReadyAfterInstall)
        {
            return EnsureToolsReadyOrPrompt(needYtDlp, needFfmpeg, needRclone, false, onReadyAfterInstall);
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, bool needRclone, bool needGalleryDl, Action onReadyAfterInstall)
        {
            bool missingYt = needYtDlp && string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
            bool missingFf = needFfmpeg && string.IsNullOrEmpty(ToolManager.GetFfmpegPath());
            bool missingRc = needRclone && string.IsNullOrEmpty(ToolManager.GetRclonePath());
            bool missingGl = needGalleryDl && string.IsNullOrEmpty(ToolManager.GetGalleryDlPath());
            if (!missingYt && !missingFf && !missingRc && !missingGl) return true;
            PromptAndInstallMissingTools(missingYt, missingFf, missingRc, missingGl, onReadyAfterInstall);
            return false;
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, Action onSuccess)
        {
            PromptAndInstallMissingTools(missingYtDlp, missingFfmpeg, false, false, onSuccess);
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, bool missingRclone, bool missingGalleryDl, Action onSuccess)
        {
            if (_isBusy) return;
            using (DependencyPromptForm dlg = new DependencyPromptForm(missingYtDlp, missingFfmpeg, missingRclone, missingGalleryDl, ToolManager.LocalBinDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. Os componentes são necessários para continuar.", true);
                    return;
                }
            }
            StartDependenciesInstall(missingYtDlp, missingFfmpeg, missingRclone, missingGalleryDl, onSuccess);
        }

        private void StartDependenciesInstall(bool needYtDlp, bool needFfmpeg, bool needRclone, bool needGalleryDl, Action onSuccess)
        {
            BeginBusyState("INSTALANDO", true, true);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string errorMsg = null;
                try
                {
                    if (!Directory.Exists(ToolManager.LocalBinDir)) Directory.CreateDirectory(ToolManager.LocalBinDir);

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
                        }
                        else if (File.Exists(tmpExe)) { try { File.Delete(tmpExe); } catch { } }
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
                            });
                            ExtractFfmpegBinaries(tmpZip, ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }

                    if (needRclone && !_cancelRequested)
                    {
                        string tmpZip = Path.Combine(ToolManager.LocalBinDir, "rclone.zip.part");
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando rclone de " + ToolManager.RcloneDownloadUrl);
                            SetStatus("Baixando rclone oficial...", false);
                        });
                        DownloadFileWithProgress(ToolManager.RcloneDownloadUrl, tmpZip, "Baixando rclone");
                        if (!_cancelRequested)
                        {
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = true;
                                _header.SetBadge("EXTRAINDO", BrandTheme.Accent);
                                SetStatus("Extraindo rclone...", false);
                            });
                            ExtractRcloneBinary(tmpZip, ToolManager.LocalBinDir);
                            try { File.Delete(tmpZip); } catch { }
                        }
                        else if (File.Exists(tmpZip)) { try { File.Delete(tmpZip); } catch { } }
                    }

                    if (needGalleryDl && !_cancelRequested)
                    {
                        string destExe = Path.Combine(ToolManager.LocalBinDir, "gallery-dl.exe");
                        string tmpExe = destExe + ".part";
                        RunOnUi(delegate
                        {
                            AppendLog("> Baixando gallery-dl de " + ToolManager.GalleryDlDownloadUrl);
                            SetStatus("Baixando gallery-dl oficial do GitHub...", false);
                        });
                        DownloadFileWithProgress(ToolManager.GalleryDlDownloadUrl, tmpExe, "Baixando gallery-dl");
                        if (!_cancelRequested)
                        {
                            if (File.Exists(destExe)) File.Delete(destExe);
                            File.Move(tmpExe, destExe);
                        }
                        else if (File.Exists(tmpExe)) { try { File.Delete(tmpExe); } catch { } }
                    }
                }
                catch (Exception ex)
                {
                    if (!_cancelRequested)
                    {
                        errorMsg = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                    }
                }
                finally
                {
                    lock (_procLock) { _activeWebClient = null; }
                }

                RunOnUi(delegate
                {
                    EndBusyState();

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
                        _progressBar.FillColor = BrandTheme.Accent;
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
                wc.Headers.Add("User-Agent", "SegundoAto-Hub/" + AppInfo.Version);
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
                                label, pct, ToolManager.FormatBytesReadable(e.BytesReceived), ToolManager.FormatBytesReadable(e.TotalBytesToReceive)), false);
                        }
                    });
                };
                wc.DownloadFileCompleted += delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
                {
                    if (e.Cancelled) _cancelRequested = true;
                    else if (e.Error != null) downloadError = e.Error;
                    done.Set();
                };

                lock (_procLock) { _activeWebClient = wc; }
                wc.DownloadFileAsync(new Uri(url), destinationPath);
                done.WaitOne();
                lock (_procLock) { _activeWebClient = null; }

                if (downloadError != null && !_cancelRequested) throw downloadError;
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
                    entry.ExtractToFile(Path.Combine(destDir, entry.Name), true);
                }
            }
        }

        private static void ExtractRcloneBinary(string zipPath, string destDir)
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    if (entry.Name.Equals("rclone.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(Path.Combine(destDir, "rclone.exe"), true);
                        return;
                    }
                }
            }
            throw new Exception("rclone.exe não encontrado no arquivo baixado.");
        }

        private static string GetSelectedOptionKey(CleanSelectBox box)
        {
            OptionItem item = box.SelectedItem as OptionItem;
            return item != null ? item.Key : "";
        }

        private static ProcessStartInfo CreateToolStartInfo(string exePath, string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exePath, arguments);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            return psi;
        }

        private int RunToolProcess(string exePath, string arguments, Action<string> onOutput, Action<string> onError)
        {
            ProcessStartInfo psi = CreateToolStartInfo(exePath, arguments);
            try
            {
                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null && onOutput != null) onOutput(e.Data);
                    };
                    proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null && onError != null) onError(e.Data);
                    };
                    lock (_procLock) { _activeProcess = proc; }
                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();
                    return proc.ExitCode;
                }
            }
            finally
            {
                lock (_procLock) { _activeProcess = null; }
            }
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
                try { if (_activeWebClient != null) _activeWebClient.CancelAsync(); } catch { }
                try { if (_activeProcess != null && !_activeProcess.HasExited) pid = _activeProcess.Id; } catch { }
            }
            if (pid > 0)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/PID " + pid + " /T /F");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    using (Process tk = Process.Start(psi)) { }
                }
                catch { }
            }
        }

        private string GetActiveTaskDescription()
        {
            string b = (_activeBusyBadge ?? "").ToUpperInvariant();
            if (b == "BAIXANDO") return "download de arquivo";
            if (b == "CONVERTENDO") return "conversão de mídia";
            if (b == "COPIANDO") return "cópia da nuvem";
            if (b == "ENVIANDO") return "envio para a nuvem";
            if (b == "VERIFICANDO") return "verificação de integridade";
            if (b == "ATUALIZANDO") return "atualização";
            if (b == "INSTALANDO") return "instalação de componentes";
            if (b == "CONECTANDO") return "conexão com a nuvem";
            return "operação em andamento";
        }

        private void BeginBusyState(string badgeText, bool canCancel, bool clearLog)
        {
            _isBusy = true;
            _isRunningAction = canCancel;
            _cancelRequested = false;
            _activeBusyBadge = badgeText ?? "";
            if (clearLog) _txtLog.Clear();
            SetControlsBusy(true, canCancel);
            _header.Spinning = true;
            _header.SetBadge(badgeText, BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
        }

        private void EndBusyState()
        {
            _isBusy = false;
            _isRunningAction = false;
            _activeBusyBadge = "";
            _header.Spinning = false;
            _progressBar.Indeterminate = false;
            SetControlsBusy(false, false);
        }

        private void SetControlsBusy(bool busy, bool canCancel)
        {
            _segmentedTabs.Enabled = !busy;
            _btnAppUpdate.Enabled = !busy;
            _btnUpdateYtDlp.Enabled = !busy;
            _btnSettings.Enabled = !busy;

            // Download tab
            _chipDlModeVideo.Enabled = !busy;
            _chipDlModeImages.Enabled = !busy;
            _chipDlModeDirect.Enabled = !busy;
            _txtUrl.Enabled = !busy;
            _txtBatchUrls.Enabled = !busy;
            _btnPaste.Enabled = !busy;
            _btnFetchFormats.Enabled = !busy;
            _btnToggleBatch.Enabled = !busy;
            _txtFolder.Enabled = !busy;
            _btnBrowse.Enabled = !busy;
            _cmbFormat.Enabled = !busy;
            _cmbQuality.Enabled = !busy;
            _chkPlaylist.Enabled = !busy;
            _btnToggleAdvanced.Enabled = !busy;
            _panelAdvanced.Enabled = !busy;

            // Convert tab
            _btnPickFiles.Enabled = !busy;
            _btnClearFiles.Enabled = !busy;
            _btnSameFolder.Enabled = !busy;
            _txtConvFolder.Enabled = !busy;
            _btnBrowseConvFolder.Enabled = !busy;
            _cmbConvFormat.Enabled = !busy;
            _cmbConvRes.Enabled = !busy;
            _chipQualHigh.Enabled = !busy;
            _chipQualBalanced.Enabled = !busy;
            _chipQualCompact.Enabled = !busy;
            _chipQualCopy.Enabled = !busy;
            _txtConvTargetMb.Enabled = !busy;
            _btnConvMute.Enabled = !busy;
            _btnConvNormalize.Enabled = !busy;
            _btnConvRotate.Enabled = !busy;
            _btnConvFps.Enabled = !busy;
            _txtConvTrimStart.Enabled = !busy;
            _txtConvTrimEnd.Enabled = !busy;
            _convTrimSlider.Enabled = !busy;

            // Files tab
            _chipFilesModeArchive.Enabled = !busy;
            _chipFilesModePdf.Enabled = !busy;
            _btnFilesPick.Enabled = !busy;
            _btnFilesPickFolder.Enabled = !busy;
            _btnFilesClear.Enabled = !busy;
            _btnFilesSameFolder.Enabled = !busy;
            _txtFilesOutDir.Enabled = !busy;
            _btnFilesBrowseOut.Enabled = !busy;
            _chipArchExtract.Enabled = !busy;
            _chipArchZip.Enabled = !busy;
            _chipArch7z.Enabled = !busy;
            _txtFilesPassword.Enabled = !busy;
            _chipPdfCompress.Enabled = !busy;
            _chipPdfMerge.Enabled = !busy;
            _chipPdfSplit.Enabled = !busy;
            _chipPdfTrim.Enabled = !busy;
            _txtPdfPages.Enabled = !busy && (_pdfAction == "trim");

            // Drive tab
            _chipCloudGoogle.Enabled = !busy;
            _chipCloudOneDrive.Enabled = !busy;
            _chipCloudDropbox.Enabled = !busy;
            _chipCloudZoho.Enabled = !busy;
            _btnDriveConnect.Enabled = !busy;
            _btnDriveDisconnect.Enabled = !busy;
            _btnDriveOriginHistory.Enabled = !busy;
            _btnDriveDestHistory.Enabled = !busy;
            _txtDriveUrl.Enabled = !busy;
            _btnDrivePaste.Enabled = !busy;
            _btnBrowseDriveOrigin.Enabled = !busy;
            _txtDriveFolder.Enabled = !busy;
            _btnDriveDestPaste.Enabled = !busy;
            _btnBrowseDriveFolder.Enabled = !busy;
            _chipDriveT2.Enabled = !busy;
            _chipDriveT4.Enabled = !busy;
            _chipDriveT8.Enabled = !busy && !_driveToDriveMode;
            _chipDriveT12.Enabled = !busy && !_driveToDriveMode;
            _chipDriveKeepFolder.Enabled = !busy;
            _chipDriveFilesOnly.Enabled = !busy;
            _txtDriveBwLimit.Enabled = !busy && !_driveToDriveMode;
            _btnDriveVerify.Enabled = !busy;

            // Adobe tab
            _btnAdobeBrowse.Enabled = !busy;
            _btnAdobeDetect.Enabled = !busy;
            _txtAdobeGap.Enabled = !busy;
            _txtAdobeFrames.Enabled = !busy;
            _cmbAdobeTools.Enabled = !busy;
            _btnAdobeRunTool.Enabled = !busy;
            for (int i = 0; i < _adobeActionButtons.Count; i++) _adobeActionButtons[i].Enabled = !busy;

            if (canCancel)
            {
                _btnDownload.Enabled = true;
                _btnDownload.Text = "CANCELAR";
                _btnDownload.ButtonStyle = PillButtonStyle.OutlineDanger;
                _btnConvert.Enabled = true;
                _btnConvert.Text = "CANCELAR";
                _btnConvert.ButtonStyle = PillButtonStyle.OutlineDanger;
                _btnDriveDownload.Enabled = true;
                _btnDriveDownload.Text = "CANCELAR";
                _btnDriveDownload.ButtonStyle = PillButtonStyle.OutlineDanger;
                _btnFilesRun.Enabled = true;
                _btnFilesRun.Text = "CANCELAR";
                _btnFilesRun.ButtonStyle = PillButtonStyle.OutlineDanger;
            }
            else
            {
                _btnDownload.Enabled = !busy;
                _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
                _btnDownload.ButtonStyle = PillButtonStyle.Accent;
                _btnConvert.Enabled = !busy;
                _btnConvert.Text = _convInputFiles.Count > 1 ? string.Format("CONVERTER {0} ARQUIVOS", _convInputFiles.Count) : "CONVERTER ARQUIVO";
                _btnConvert.ButtonStyle = PillButtonStyle.Accent;
                _btnFilesRun.Enabled = !busy;
                _btnFilesRun.ButtonStyle = PillButtonStyle.Accent;
                _btnDriveDownload.Enabled = !busy;
                _btnDriveDownload.ButtonStyle = PillButtonStyle.Accent;
            }

            if (!busy)
            {
                UpdateConvertControlStates();
                UpdateDownloadFormatControlStates();
                UpdateFilesActionUi();
                UpdateDriveModeUi();
            }
        }

        private void SetStatus(string text, bool isError)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = isError ? BrandTheme.ErrorText : BrandTheme.MutedForeground;
        }

        private void AppendLog(string line)
        {
            if (_txtLog.TextLength > 60000)
            {
                string current = _txtLog.Text;
                int cut = current.IndexOf('\n', current.Length / 2);
                _txtLog.Text = (cut > 0 && cut + 1 < current.Length) ? current.Substring(cut + 1) : "";
            }
            _txtLog.AppendText(line + Environment.NewLine);
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(action); } catch { } }
            else action();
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
    }
}