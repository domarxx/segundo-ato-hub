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

[assembly: AssemblyTitle("Segundo Ato YTDLP Simple")]
[assembly: AssemblyProduct("Segundo Ato YTDLP Simple")]
[assembly: AssemblyDescription("Interface grafica minimalista Segundo Ato para yt-dlp e FFmpeg")]
[assembly: AssemblyCompany("Segundo Ato")]
[assembly: AssemblyVersion("2.8.0.0")]
[assembly: AssemblyFileVersion("2.8.0.0")]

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

    public class MainForm : Form, IBackdropHost
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;

        private enum ActiveTab { Download, Convert, Drive }

        private Bitmap _backdropBitmap;
        private ToolTip _tip;

        // Header & Tabs
        private BrandHeader _header;
        private ElasticSegmentedControl _segmentedTabs;
        private PillButton _btnAppUpdate;
        private IconButton _btnUpdateYtDlp;
        private GlassPanel _mainCard;

        // Download tab controls
        private GlassPanel _panelDownload;
        private CrispLabel _lblUrl;
        private CrispLabel _lblUrlError;
        private StyledTextBox _txtUrl;
        private StyledTextBox _txtBatchUrls;
        private IconButton _btnPaste;
        private IconButton _btnFetchFormats;
        private IconButton _btnToggleBatch;
        private CrispLabel _lblFolder;
        private StyledTextBox _txtFolder;
        private IconButton _btnBrowse;
        private CrispLabel _lblFormat;
        private CrispLabel _lblQuality;
        private CleanSelectBox _cmbFormat;
        private CleanSelectBox _cmbQuality;
        private CleanCheckBox _chkPlaylist;
        private CrispLabel _lblAdvancedHint;
        private IconButton _btnToggleAdvanced;

        // Advanced yt-dlp panel (collapsible — tactile chips matching Converter tab)
        private GlassPanel _panelAdvanced;
        private RangeTrimSlider _dlTrimSlider;
        private bool _syncingDlTrim = false;
        private StyledTextBox _txtDlTrimStart;
        private StyledTextBox _txtDlTrimEnd;
        private ChipButton _chipSubEmbed;
        private ChipButton _chipSubSrt;
        private ChipButton _chipSubAuto;
        private ChipButton _chipSbSponsor;
        private ChipButton _chipSbAll;
        private ChipButton _chipEmbedMeta;
        private ChipButton _chipSplitChapters;
        private CleanSelectBox _cmbCookies;
        private StyledTextBox _txtRateLimit;
        private StyledTextBox _txtProxy;
        private StyledTextBox _txtOutputTemplate;

        private PillButton _btnDownload;
        private IconButton _btnOpenFolder;

        // Convert tab controls (FFmpeg — streamlined: 2 dropdowns + tactile buttons)
        private GlassPanel _panelConvert;
        private CrispLabel _lblConvFilesError;
        private StyledTextBox _txtConvFiles;
        private IconButton _btnPickFiles;
        private IconButton _btnClearFiles;
        private StyledTextBox _txtConvFolder;
        private IconButton _btnSameFolder;
        private IconButton _btnBrowseConvFolder;
        private bool _sameFolderAsInput = true;
        private string _customConvFolder = "";
        private CleanSelectBox _cmbConvFormat;
        private CleanSelectBox _cmbConvRes;
        private ChipButton _chipQualHigh;
        private ChipButton _chipQualBalanced;
        private ChipButton _chipQualCompact;
        private ChipButton _chipQualCopy;
        private string _convQualityKey = "balanced";
        private IconButton _btnConvMute;
        private IconButton _btnConvNormalize;
        private ChipButton _btnConvRotate;
        private int _convRotStep = 0; // 0=none, 1=cw90, 2=rot180, 3=ccw90
        private ChipButton _btnConvFps;
        private int _convFpsStep = 0; // 0=orig, 1=60, 2=30, 3=24
        private StyledTextBox _txtConvTrimStart;
        private StyledTextBox _txtConvTrimEnd;
        private RangeTrimSlider _convTrimSlider;
        private bool _syncingConvTrim = false;
        private PillButton _btnConvert;
        private IconButton _btnOpenConvFolder;

        // Drive tab controls (rclone — giant Google Drive folders & files)
        private GlassPanel _panelDrive;
        private CrispLabel _lblDriveAccountStatus;
        private ChipButton _btnDriveConnect;
        private IconButton _btnDriveDisconnect;
        private StyledTextBox _txtDriveUrl;
        private IconButton _btnDrivePaste;
        private IconButton _btnDriveEstimate;
        private CrispLabel _lblDriveError;
        private CrispLabel _lblDriveEstimate;
        private StyledTextBox _txtDriveFolder;
        private IconButton _btnBrowseDriveFolder;
        private ChipButton _chipDriveT2;
        private ChipButton _chipDriveT4;
        private ChipButton _chipDriveT8;
        private ChipButton _chipDriveT12;
        private int _driveTransfers = 4;
        private StyledTextBox _txtDriveBwLimit;
        private PillButton _btnDriveDownload;
        private IconButton _btnOpenDriveFolder;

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

            AllowDrop = true;
            DragEnter += OnFormDragEnter;
            DragDrop += OnFormDragDrop;
            Shown += delegate
            {
                CheckToolsOnStartup();
                CheckAppUpdateAsync();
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
            _segmentedTabs = new ElasticSegmentedControl(new string[] { "Baixar", "Converter", "Drive" });
            _segmentedTabs.Location = new Point(margin, navY);
            _segmentedTabs.Size = new Size(S(348), S(35));
            _segmentedTabs.SelectedIndexChanged += delegate
            {
                ActiveTab next = (_segmentedTabs.SelectedIndex == 0) ? ActiveTab.Download
                    : (_segmentedTabs.SelectedIndex == 1 ? ActiveTab.Convert : ActiveTab.Drive);
                if (next != _activeTab) ApplyTabVisibility(next);
            };
            Controls.Add(_segmentedTabs);

            _btnUpdateYtDlp = new IconButton(IconKind.Refresh, "Atualizar motor yt-dlp");
            _btnUpdateYtDlp.IsGhost = true;
            _btnUpdateYtDlp.Size = new Size(S(32), S(32));
            _btnUpdateYtDlp.Location = new Point(margin + cardW - _btnUpdateYtDlp.Width, navY + S(1));
            _btnUpdateYtDlp.Click += delegate { RunYtDlpUpdate(); };
            Controls.Add(_btnUpdateYtDlp);

            _btnAppUpdate = new PillButton();
            _btnAppUpdate.Text = "Nova versão";
            _btnAppUpdate.ButtonStyle = PillButtonStyle.Accent;
            _btnAppUpdate.Size = new Size(S(112), S(28));
            _btnAppUpdate.Location = new Point(_btnUpdateYtDlp.Left - _btnAppUpdate.Width - S(8), navY + S(3));
            _btnAppUpdate.Visible = false;
            _btnAppUpdate.Click += delegate { ShowUpdatePromptIfAvailable(); };
            Controls.Add(_btnAppUpdate);

            _tip = new ToolTip();
            _tip.InitialDelay = 250;
            _tip.SetToolTip(_btnUpdateYtDlp, "Atualizar motor yt-dlp (yt-dlp -U)");
            _tip.SetToolTip(_btnAppUpdate, "Há uma nova versão do aplicativo disponível no GitHub");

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
            BuildDriveTab(cardPad, contentW, gap, _tip);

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
            ReflowLayout();

            FormClosing += delegate
            {
                SaveConfig();
                KillActiveProcessQuietly();
            };
        }

        private void BuildDownloadTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelDownload = new GlassPanel();
            _panelDownload.Location = new Point(cardPad, cardPad);
            _panelDownload.Width = contentW;

            _lblUrl = CreateSectionLabel("LINK DO VÍDEO OU ÁUDIO", 0, 0, contentW);
            _panelDownload.Controls.Add(_lblUrl);

            int iconBtnW = S(34);
            int urlW = contentW - (iconBtnW * 3) - (gap * 3);

            _txtUrl = new StyledTextBox(false);
            _txtUrl.Placeholder = "Cole o link do YouTube, Instagram, X, Vimeo...";
            _txtUrl.Size = new Size(urlW, S(34));
            _txtUrl.Inner.TextChanged += delegate
            {
                ClearUrlError();
                if (!string.IsNullOrEmpty(_loadedStreamsUrl) && _txtUrl.Text.Trim() != _loadedStreamsUrl)
                {
                    _loadedStreamsUrl = "";
                    ResetQualityPresets();
                    _dlTrimSlider.SetDuration(600.0, false);
                }
            };
            _txtUrl.Inner.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (!_isBusy) StartDownload();
                }
            };
            _panelDownload.Controls.Add(_txtUrl);

            _txtBatchUrls = new StyledTextBox(true);
            _txtBatchUrls.Size = new Size(contentW, S(76));
            _txtBatchUrls.Visible = false;
            _txtBatchUrls.Inner.TextChanged += delegate { ClearUrlError(); };
            _panelDownload.Controls.Add(_txtBatchUrls);

            _lblUrlError = new CrispLabel();
            _lblUrlError.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            _lblUrlError.ForeColor = BrandTheme.ErrorText;
            _lblUrlError.Size = new Size(contentW, S(18));
            _lblUrlError.Visible = false;
            _panelDownload.Controls.Add(_lblUrlError);

            _btnPaste = new IconButton(IconKind.Paste, "Colar link");
            _btnPaste.Size = new Size(iconBtnW, S(34));
            _btnPaste.Click += delegate
            {
                try
                {
                    if (!Clipboard.ContainsText()) return;
                    string clip = Clipboard.GetText().Trim();
                    if (_batchMode)
                    {
                        string existing = _txtBatchUrls.Text.Trim();
                        _txtBatchUrls.Text = string.IsNullOrEmpty(existing) ? clip : (existing + Environment.NewLine + clip);
                    }
                    else
                    {
                        _txtUrl.Text = clip;
                        _txtUrl.Inner.SelectionStart = _txtUrl.Text.Length;
                    }
                }
                catch { }
            };
            _panelDownload.Controls.Add(_btnPaste);
            tip.SetToolTip(_btnPaste, "Colar link da área de transferência");

            _btnFetchFormats = new IconButton(IconKind.Formats, "Listar formatos e streams");
            _btnFetchFormats.Size = new Size(iconBtnW, S(34));
            _btnFetchFormats.Click += delegate { FetchFormatsForUrl(); };
            _panelDownload.Controls.Add(_btnFetchFormats);
            tip.SetToolTip(_btnFetchFormats, "Listar resoluções, streams e duração deste link");

            _btnToggleBatch = new IconButton(IconKind.Batch, "Modo fila (vários links)");
            _btnToggleBatch.Size = new Size(iconBtnW, S(34));
            _btnToggleBatch.Click += delegate
            {
                _batchMode = !_batchMode;
                if (_batchMode && !string.IsNullOrWhiteSpace(_txtUrl.Text) && string.IsNullOrWhiteSpace(_txtBatchUrls.Text))
                {
                    _txtBatchUrls.Text = _txtUrl.Text.Trim();
                }
                else if (!_batchMode && string.IsNullOrWhiteSpace(_txtUrl.Text) && !string.IsNullOrWhiteSpace(_txtBatchUrls.Text))
                {
                    string[] lines = _txtBatchUrls.Text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 0) _txtUrl.Text = lines[0].Trim();
                }
                _btnToggleBatch.IsActive = _batchMode;
                _lblUrl.Text = _batchMode ? "FILA DE LINKS (1 LINK POR LINHA)" : "LINK DO VÍDEO OU ÁUDIO";
                _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
                ReflowLayout();
            };
            _panelDownload.Controls.Add(_btnToggleBatch);
            tip.SetToolTip(_btnToggleBatch, "Alternar modo fila (colar vários links)");

            // Folder
            _lblFolder = CreateSectionLabel("PASTA DE DESTINO", 0, 0, contentW);
            _panelDownload.Controls.Add(_lblFolder);

            _txtFolder = new StyledTextBox(false);
            _txtFolder.Size = new Size(contentW - iconBtnW - gap, S(34));
            _panelDownload.Controls.Add(_txtFolder);

            _btnBrowse = new IconButton(IconKind.FolderPick, "Escolher pasta de destino");
            _btnBrowse.Size = new Size(iconBtnW, S(34));
            _btnBrowse.Click += delegate
            {
                string chosen = NativeFolderDialog.SelectFolder(Handle, _txtFolder.Text.Trim());
                if (!string.IsNullOrEmpty(chosen))
                {
                    _txtFolder.Text = chosen;
                    SaveConfig();
                }
            };
            _panelDownload.Controls.Add(_btnBrowse);
            tip.SetToolTip(_btnBrowse, "Escolher pasta de destino");

            // Format & Quality
            int halfGap = S(12);
            int formatW = S(268);
            int qualityW = contentW - formatW - halfGap;

            _lblFormat = CreateSectionLabel("FORMATO DO ARQUIVO", 0, 0, formatW);
            _panelDownload.Controls.Add(_lblFormat);

            _lblQuality = CreateSectionLabel("QUALIDADE / STREAM", formatW + halfGap, 0, qualityW);
            _panelDownload.Controls.Add(_lblQuality);

            _cmbFormat = new CleanSelectBox();
            _cmbFormat.Size = new Size(formatW, S(34));
            _cmbFormat.SelectedIndexChanged += OnFormatChanged;
            _panelDownload.Controls.Add(_cmbFormat);

            _cmbQuality = new CleanSelectBox();
            _cmbQuality.Size = new Size(qualityW, S(34));
            _cmbQuality.DropDownWidth = S(440);
            _panelDownload.Controls.Add(_cmbQuality);

            // Playlist + Advanced icon toggle with subtle "Avançado" label
            _chkPlaylist = new CleanCheckBox();
            _chkPlaylist.Text = "Baixar playlist inteira";
            _chkPlaylist.Size = new Size(S(210), S(22));
            _panelDownload.Controls.Add(_chkPlaylist);

            _lblAdvancedHint = new CrispLabel();
            _lblAdvancedHint.Text = "Avançado";
            _lblAdvancedHint.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            _lblAdvancedHint.ForeColor = BrandTheme.MutedForeground;
            _lblAdvancedHint.Cursor = Cursors.Hand;
            _lblAdvancedHint.Size = new Size(S(64), S(22));
            _lblAdvancedHint.Click += delegate { ToggleAdvancedPanel(); };
            _panelDownload.Controls.Add(_lblAdvancedHint);

            _btnToggleAdvanced = new IconButton(IconKind.Sliders, "Opções avançadas");
            _btnToggleAdvanced.IsGhost = true;
            _btnToggleAdvanced.Size = new Size(S(30), S(30));
            _btnToggleAdvanced.Click += delegate { ToggleAdvancedPanel(); };
            _panelDownload.Controls.Add(_btnToggleAdvanced);
            tip.SetToolTip(_btnToggleAdvanced, "Opções avançadas (corte visual, legendas, cookies, SponsorBlock...)");
            tip.SetToolTip(_lblAdvancedHint, "Abrir ou ocultar opções avançadas");

            // Collapsible Advanced Panel
            BuildAdvancedPanel(contentW, tip);
            _panelDownload.Controls.Add(_panelAdvanced);

            // Action Buttons (1 primary CTA + compact open-folder icon button)
            int btnOpenW = S(42);
            _btnDownload = new PillButton();
            _btnDownload.Text = "BAIXAR ARQUIVO";
            _btnDownload.ButtonStyle = PillButtonStyle.Accent;
            _btnDownload.UseDisplayFont = true;
            _btnDownload.Size = new Size(contentW - btnOpenW - gap, S(42));
            _btnDownload.Click += delegate
            {
                if (_isRunningAction) CancelActiveProcess();
                else StartDownload();
            };
            _panelDownload.Controls.Add(_btnDownload);

            _btnOpenFolder = new IconButton(IconKind.FolderOpen, "Abrir pasta de destino");
            _btnOpenFolder.Size = new Size(btnOpenW, S(42));
            _btnOpenFolder.Click += delegate { OpenExplorerDir(_txtFolder.Text.Trim()); };
            _panelDownload.Controls.Add(_btnOpenFolder);
            tip.SetToolTip(_btnOpenFolder, "Abrir pasta de destino no Explorer");

            _mainCard.Controls.Add(_panelDownload);
        }

        private void BuildAdvancedPanel(int contentW, ToolTip tip)
        {
            _panelAdvanced = new GlassPanel();
            _panelAdvanced.DrawGlassCard = true;
            _panelAdvanced.CornerRadius = 10f;
            _panelAdvanced.Width = contentW;
            _panelAdvanced.Visible = false;

            int pad = S(14);
            int innerW = contentW - (pad * 2);
            int colGap = S(10);
            int chipGap = S(6);
            int y = S(12);

            // Row 1: Compact Trim header (label + inline Start/End boxes) + Visual RangeTrimSlider
            int miniTrimW = S(78);
            _panelAdvanced.Controls.Add(CreateSectionLabel("CORTAR TRECHO", pad, y + S(6), S(160)));

            _txtDlTrimEnd = new StyledTextBox(false);
            _txtDlTrimEnd.Placeholder = "Fim";
            _txtDlTrimEnd.Size = new Size(miniTrimW, S(28));
            _txtDlTrimEnd.Location = new Point(pad + innerW - miniTrimW, y);
            _txtDlTrimEnd.Inner.TextChanged += delegate { SyncDlTrimSliderFromText(); };
            _panelAdvanced.Controls.Add(_txtDlTrimEnd);

            _txtDlTrimStart = new StyledTextBox(false);
            _txtDlTrimStart.Placeholder = "Início";
            _txtDlTrimStart.Size = new Size(miniTrimW, S(28));
            _txtDlTrimStart.Location = new Point(_txtDlTrimEnd.Left - miniTrimW - S(8), y);
            _txtDlTrimStart.Inner.TextChanged += delegate { SyncDlTrimSliderFromText(); };
            _panelAdvanced.Controls.Add(_txtDlTrimStart);
            y += S(32);

            _dlTrimSlider = new RangeTrimSlider();
            _dlTrimSlider.Location = new Point(pad, y);
            _dlTrimSlider.Size = new Size(innerW, S(36));
            _dlTrimSlider.RangeChanged += delegate
            {
                if (_syncingDlTrim) return;
                _syncingDlTrim = true;
                if (_dlTrimSlider.IsFullRange)
                {
                    _txtDlTrimStart.Text = "";
                    _txtDlTrimEnd.Text = "";
                }
                else
                {
                    _txtDlTrimStart.Text = RangeTrimSlider.FormatTimecode(_dlTrimSlider.StartSeconds);
                    _txtDlTrimEnd.Text = RangeTrimSlider.FormatTimecode(_dlTrimSlider.EndSeconds);
                }
                _syncingDlTrim = false;
            };
            _panelAdvanced.Controls.Add(_dlTrimSlider);
            y += S(44);

            // Row 2: Tactile 1-click chips — Subtitles (left) | SponsorBlock (mid) | Extras (right)
            int subStartX = pad;
            int sbStartX = pad + S(200);
            int extStartX = pad + S(366);

            _panelAdvanced.Controls.Add(CreateSectionLabel("LEGENDAS (PT/EN)", subStartX, y, S(188)));
            _panelAdvanced.Controls.Add(CreateSectionLabel("SPONSORBLOCK", sbStartX, y, S(156)));
            _panelAdvanced.Controls.Add(CreateSectionLabel("EXTRAS", extStartX, y, innerW - S(366)));
            y += S(18);

            // Subtitles chips
            _chipSubEmbed = new ChipButton("Embutir");
            _chipSubEmbed.Location = new Point(subStartX, y);
            _chipSubEmbed.Size = new Size(S(66), S(30));
            _chipSubEmbed.Click += delegate
            {
                _chipSubEmbed.IsActive = !_chipSubEmbed.IsActive;
                if (_chipSubEmbed.IsActive) _chipSubSrt.IsActive = false;
                if (!_chipSubEmbed.IsActive && !_chipSubSrt.IsActive) _chipSubAuto.IsActive = false;
            };
            _panelAdvanced.Controls.Add(_chipSubEmbed);
            tip.SetToolTip(_chipSubEmbed, "Embutir legendas no arquivo de vídeo (PT/EN)");

            _chipSubSrt = new ChipButton(".SRT");
            _chipSubSrt.Location = new Point(_chipSubEmbed.Right + chipGap, y);
            _chipSubSrt.Size = new Size(S(50), S(30));
            _chipSubSrt.Click += delegate
            {
                _chipSubSrt.IsActive = !_chipSubSrt.IsActive;
                if (_chipSubSrt.IsActive) _chipSubEmbed.IsActive = false;
                if (!_chipSubEmbed.IsActive && !_chipSubSrt.IsActive) _chipSubAuto.IsActive = false;
            };
            _panelAdvanced.Controls.Add(_chipSubSrt);
            tip.SetToolTip(_chipSubSrt, "Baixar legendas em arquivo .srt separado (PT/EN)");

            _chipSubAuto = new ChipButton("+Auto");
            _chipSubAuto.Location = new Point(_chipSubSrt.Right + chipGap, y);
            _chipSubAuto.Size = new Size(S(56), S(30));
            _chipSubAuto.Click += delegate
            {
                _chipSubAuto.IsActive = !_chipSubAuto.IsActive;
                if (_chipSubAuto.IsActive && !_chipSubEmbed.IsActive && !_chipSubSrt.IsActive)
                {
                    _chipSubEmbed.IsActive = true;
                }
            };
            _panelAdvanced.Controls.Add(_chipSubAuto);
            tip.SetToolTip(_chipSubAuto, "Incluir legendas geradas automaticamente pelo YouTube");

            // SponsorBlock chips
            _chipSbSponsor = new ChipButton("Patrocínio");
            _chipSbSponsor.Location = new Point(sbStartX, y);
            _chipSbSponsor.Size = new Size(S(82), S(30));
            _chipSbSponsor.Click += delegate
            {
                _chipSbSponsor.IsActive = !_chipSbSponsor.IsActive;
                if (_chipSbSponsor.IsActive) _chipSbAll.IsActive = false;
            };
            _panelAdvanced.Controls.Add(_chipSbSponsor);
            tip.SetToolTip(_chipSbSponsor, "Remover segmentos patrocinados (SponsorBlock)");

            _chipSbAll = new ChipButton("Tudo");
            _chipSbAll.Location = new Point(_chipSbSponsor.Right + chipGap, y);
            _chipSbAll.Size = new Size(S(56), S(30));
            _chipSbAll.Click += delegate
            {
                _chipSbAll.IsActive = !_chipSbAll.IsActive;
                if (_chipSbAll.IsActive) _chipSbSponsor.IsActive = false;
            };
            _panelAdvanced.Controls.Add(_chipSbAll);
            tip.SetToolTip(_chipSbAll, "Remover patrocinadores, intros, outros e avisos (SponsorBlock)");

            // Extras chips
            _chipEmbedMeta = new ChipButton("Capa/Meta");
            _chipEmbedMeta.Location = new Point(extStartX, y);
            _chipEmbedMeta.Size = new Size(S(86), S(30));
            _chipEmbedMeta.Click += delegate { _chipEmbedMeta.IsActive = !_chipEmbedMeta.IsActive; };
            _panelAdvanced.Controls.Add(_chipEmbedMeta);
            tip.SetToolTip(_chipEmbedMeta, "Embutir capa (thumbnail) e metadados no arquivo");

            _chipSplitChapters = new ChipButton("Capítulos");
            _chipSplitChapters.Location = new Point(_chipEmbedMeta.Right + chipGap, y);
            _chipSplitChapters.Size = new Size(pad + innerW - (_chipEmbedMeta.Right + chipGap), S(30));
            _chipSplitChapters.Click += delegate { _chipSplitChapters.IsActive = !_chipSplitChapters.IsActive; };
            _panelAdvanced.Controls.Add(_chipSplitChapters);
            tip.SetToolTip(_chipSplitChapters, "Dividir vídeo em arquivos separados por capítulo");
            y += S(42);

            // Row 3: Cookies (only dropdown needed) | Rate Limit | Proxy | Output Filename Template
            int cookW = S(132);
            int rateW = S(84);
            int proxyW = S(142);
            int tplW = innerW - cookW - rateW - proxyW - (colGap * 3);

            _panelAdvanced.Controls.Add(CreateSectionLabel("COOKIES", pad, y, cookW));
            _panelAdvanced.Controls.Add(CreateSectionLabel("VELOCIDADE", pad + cookW + colGap, y, rateW));
            _panelAdvanced.Controls.Add(CreateSectionLabel("PROXY", pad + cookW + rateW + (colGap * 2), y, proxyW));
            _panelAdvanced.Controls.Add(CreateSectionLabel("NOME DO ARQUIVO", pad + cookW + rateW + proxyW + (colGap * 3), y, tplW));
            y += S(18);

            _cmbCookies = new CleanSelectBox();
            _cmbCookies.Location = new Point(pad, y);
            _cmbCookies.Size = new Size(cookW, S(30));
            _panelAdvanced.Controls.Add(_cmbCookies);

            _txtRateLimit = new StyledTextBox(false);
            _txtRateLimit.Placeholder = "ex: 5M";
            _txtRateLimit.Location = new Point(pad + cookW + colGap, y);
            _txtRateLimit.Size = new Size(rateW, S(30));
            _panelAdvanced.Controls.Add(_txtRateLimit);

            _txtProxy = new StyledTextBox(false);
            _txtProxy.Placeholder = "http://host:porta";
            _txtProxy.Location = new Point(pad + cookW + rateW + (colGap * 2), y);
            _txtProxy.Size = new Size(proxyW, S(30));
            _panelAdvanced.Controls.Add(_txtProxy);

            _txtOutputTemplate = new StyledTextBox(false);
            _txtOutputTemplate.Text = "%(title)s.%(ext)s";
            _txtOutputTemplate.Location = new Point(pad + cookW + rateW + proxyW + (colGap * 3), y);
            _txtOutputTemplate.Size = new Size(tplW, S(30));
            _panelAdvanced.Controls.Add(_txtOutputTemplate);

            _panelAdvanced.Height = y + S(42);
        }

        private void BuildConvertTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelConvert = new GlassPanel();
            _panelConvert.Location = new Point(cardPad, cardPad);
            _panelConvert.Width = contentW;
            _panelConvert.Visible = false;

            int y = 0;
            int iconBtnW = S(34);

            // Input files
            _panelConvert.Controls.Add(CreateSectionLabel("ARQUIVO(S) DE ENTRADA (OU ARRASTE PARA ESTA JANELA)", 0, y, contentW));
            y += S(20);

            int filesW = contentW - (iconBtnW * 2) - (gap * 2);

            _txtConvFiles = new StyledTextBox(false);
            _txtConvFiles.Placeholder = "Arraste vídeos/áudios aqui ou clique no ícone ao lado...";
            _txtConvFiles.Inner.ReadOnly = true;
            _txtConvFiles.Location = new Point(0, y);
            _txtConvFiles.Size = new Size(filesW, S(34));
            _panelConvert.Controls.Add(_txtConvFiles);

            _btnPickFiles = new IconButton(IconKind.FilePick, "Escolher mídia");
            _btnPickFiles.Location = new Point(filesW + gap, y);
            _btnPickFiles.Size = new Size(iconBtnW, S(34));
            _btnPickFiles.Click += delegate { PickConvertFiles(); };
            _panelConvert.Controls.Add(_btnPickFiles);
            tip.SetToolTip(_btnPickFiles, "Escolher arquivo(s) de vídeo ou áudio");

            _btnClearFiles = new IconButton(IconKind.Trash, "Limpar arquivos");
            _btnClearFiles.Location = new Point(filesW + gap + iconBtnW + gap, y);
            _btnClearFiles.Size = new Size(iconBtnW, S(34));
            _btnClearFiles.Click += delegate
            {
                _convInputFiles.Clear();
                _convTrimSlider.SetDuration(600.0, false);
                _txtConvTrimStart.Text = "";
                _txtConvTrimEnd.Text = "";
                UpdateConvertFilesSummary();
            };
            _panelConvert.Controls.Add(_btnClearFiles);
            tip.SetToolTip(_btnClearFiles, "Limpar lista de arquivos");

            _lblConvFilesError = new CrispLabel();
            _lblConvFilesError.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            _lblConvFilesError.ForeColor = BrandTheme.ErrorText;
            _lblConvFilesError.Location = new Point(0, y + S(36));
            _lblConvFilesError.Size = new Size(contentW, S(16));
            _lblConvFilesError.Visible = false;
            _panelConvert.Controls.Add(_lblConvFilesError);
            y += S(50);

            // Output folder (inline toggle icon for "same folder as original" — zero floating checkbox)
            _panelConvert.Controls.Add(CreateSectionLabel("PASTA DE SAÍDA", 0, y, contentW));
            y += S(20);

            int folderW = contentW - (iconBtnW * 2) - (gap * 2);
            _txtConvFolder = new StyledTextBox(false);
            _txtConvFolder.Location = new Point(0, y);
            _txtConvFolder.Size = new Size(folderW, S(34));
            _panelConvert.Controls.Add(_txtConvFolder);

            _btnSameFolder = new IconButton(IconKind.SameFolder, "Usar mesma pasta do arquivo original");
            _btnSameFolder.IsActive = true;
            _btnSameFolder.Location = new Point(_txtConvFolder.Right + gap, y);
            _btnSameFolder.Size = new Size(iconBtnW, S(34));
            _btnSameFolder.Click += delegate
            {
                _sameFolderAsInput = !_sameFolderAsInput;
                UpdateConvFolderState();
            };
            _panelConvert.Controls.Add(_btnSameFolder);
            tip.SetToolTip(_btnSameFolder, "Salvar na mesma pasta do arquivo original (ativo)");

            _btnBrowseConvFolder = new IconButton(IconKind.FolderPick, "Escolher pasta de saída");
            _btnBrowseConvFolder.Location = new Point(_btnSameFolder.Right + gap, y);
            _btnBrowseConvFolder.Size = new Size(iconBtnW, S(34));
            _btnBrowseConvFolder.Click += delegate
            {
                string initial = !string.IsNullOrEmpty(_customConvFolder) ? _customConvFolder : _txtFolder.Text.Trim();
                string chosen = NativeFolderDialog.SelectFolder(Handle, initial);
                if (!string.IsNullOrEmpty(chosen))
                {
                    _customConvFolder = chosen;
                    _sameFolderAsInput = false;
                    UpdateConvFolderState();
                    SaveConfig();
                }
            };
            _panelConvert.Controls.Add(_btnBrowseConvFolder);
            tip.SetToolTip(_btnBrowseConvFolder, "Escolher pasta de saída personalizada");
            y += S(46);

            // Row 1: ONLY 2 essential dropdowns (Output Format + Resolution)
            int colGap = S(12);
            int fmtW = S(328);
            int resW = contentW - fmtW - colGap;

            _panelConvert.Controls.Add(CreateSectionLabel("FORMATO DE SAÍDA", 0, y, fmtW));
            _panelConvert.Controls.Add(CreateSectionLabel("RESOLUÇÃO", fmtW + colGap, y, resW));
            y += S(20);

            _cmbConvFormat = new CleanSelectBox();
            _cmbConvFormat.Location = new Point(0, y);
            _cmbConvFormat.Size = new Size(fmtW, S(34));
            _cmbConvFormat.SelectedIndexChanged += delegate { UpdateConvertControlStates(); };
            _panelConvert.Controls.Add(_cmbConvFormat);

            _cmbConvRes = new CleanSelectBox();
            _cmbConvRes.Location = new Point(fmtW + colGap, y);
            _cmbConvRes.Size = new Size(resW, S(34));
            _panelConvert.Controls.Add(_cmbConvRes);
            y += S(46);

            // Row 2: Tactile 1-click controls — Quality chips (left) + Audio/Rotate/FPS buttons (right)
            _panelConvert.Controls.Add(CreateSectionLabel("QUALIDADE", 0, y, S(240)));
            _panelConvert.Controls.Add(CreateSectionLabel("ÁUDIO · ROTAÇÃO · FPS", S(334), y, S(246)));
            y += S(20);

            int chipGap = S(6);
            int qx = 0;
            _chipQualHigh = CreateQualityChip("Alta", "high", qx, y, S(54), tip, "Qualidade alta (CRF 18)"); qx += S(54) + chipGap;
            _chipQualBalanced = CreateQualityChip("Padrão", "balanced", qx, y, S(64), tip, "Qualidade equilibrada (CRF 23)"); qx += S(64) + chipGap;
            _chipQualCompact = CreateQualityChip("Leve", "compact", qx, y, S(54), tip, "Compacta / WhatsApp (CRF 28)"); qx += S(54) + chipGap;
            _chipQualCopy = CreateQualityChip("Copy", "copy", qx, y, S(56), tip, "Copiar stream sem recodificar (instantâneo)");
            _chipQualBalanced.IsActive = true;

            // Right quick toggles: Mute | Normalize | Rotate cycle | FPS cycle
            int rx = S(334);
            _btnConvMute = new IconButton(IconKind.MuteAudio, "Mutar áudio do vídeo");
            _btnConvMute.Location = new Point(rx, y);
            _btnConvMute.Size = new Size(S(32), S(32));
            _btnConvMute.Click += delegate
            {
                _btnConvMute.IsActive = !_btnConvMute.IsActive;
                if (_btnConvMute.IsActive) _btnConvNormalize.IsActive = false;
            };
            _panelConvert.Controls.Add(_btnConvMute);
            tip.SetToolTip(_btnConvMute, "Mutar vídeo (remover áudio) — desligado mantém áudio original");
            rx += S(32) + chipGap;

            _btnConvNormalize = new IconButton(IconKind.NormalizeAudio, "Normalizar volume (loudnorm)");
            _btnConvNormalize.Location = new Point(rx, y);
            _btnConvNormalize.Size = new Size(S(32), S(32));
            _btnConvNormalize.Click += delegate
            {
                _btnConvNormalize.IsActive = !_btnConvNormalize.IsActive;
                if (_btnConvNormalize.IsActive) _btnConvMute.IsActive = false;
            };
            _panelConvert.Controls.Add(_btnConvNormalize);
            tip.SetToolTip(_btnConvNormalize, "Normalizar volume (loudnorm) — desligado mantém volume original");
            rx += S(32) + chipGap;

            _btnConvRotate = new ChipButton("↻ 0°");
            _btnConvRotate.Location = new Point(rx, y);
            _btnConvRotate.Size = new Size(S(68), S(32));
            _btnConvRotate.Click += delegate
            {
                _convRotStep = (_convRotStep + 1) % 4;
                string[] labels = new string[] { "↻ 0°", "↻ 90°", "↻ 180°", "↺ 90°" };
                _btnConvRotate.Text = labels[_convRotStep];
                _btnConvRotate.IsActive = (_convRotStep != 0);
            };
            _panelConvert.Controls.Add(_btnConvRotate);
            tip.SetToolTip(_btnConvRotate, "Clique para alternar rotação: 0° → 90° → 180° → 270°");
            rx += S(68) + chipGap;

            _btnConvFps = new ChipButton("FPS");
            _btnConvFps.Location = new Point(rx, y);
            _btnConvFps.Size = new Size(contentW - rx, S(32));
            _btnConvFps.Click += delegate
            {
                _convFpsStep = (_convFpsStep + 1) % 4;
                string[] labels = new string[] { "FPS", "60 fps", "30 fps", "24 fps" };
                _btnConvFps.Text = labels[_convFpsStep];
                _btnConvFps.IsActive = (_convFpsStep != 0);
            };
            _panelConvert.Controls.Add(_btnConvFps);
            tip.SetToolTip(_btnConvFps, "Clique para alterar FPS: Original → 60 → 30 → 24 fps");
            y += S(46);

            // Row 3: Compact Trim header (label + inline Start/End boxes) + Visual RangeTrimSlider
            int miniTrimW = S(78);
            _panelConvert.Controls.Add(CreateSectionLabel("CORTAR TRECHO", 0, y + S(6), S(160)));

            _txtConvTrimEnd = new StyledTextBox(false);
            _txtConvTrimEnd.Placeholder = "Fim";
            _txtConvTrimEnd.Size = new Size(miniTrimW, S(28));
            _txtConvTrimEnd.Location = new Point(contentW - miniTrimW, y);
            _txtConvTrimEnd.Inner.TextChanged += delegate { SyncConvTrimSliderFromText(); };
            _panelConvert.Controls.Add(_txtConvTrimEnd);

            _txtConvTrimStart = new StyledTextBox(false);
            _txtConvTrimStart.Placeholder = "Início";
            _txtConvTrimStart.Size = new Size(miniTrimW, S(28));
            _txtConvTrimStart.Location = new Point(_txtConvTrimEnd.Left - miniTrimW - S(8), y);
            _txtConvTrimStart.Inner.TextChanged += delegate { SyncConvTrimSliderFromText(); };
            _panelConvert.Controls.Add(_txtConvTrimStart);
            y += S(34);

            _convTrimSlider = new RangeTrimSlider();
            _convTrimSlider.Location = new Point(0, y);
            _convTrimSlider.Size = new Size(contentW, S(36));
            _convTrimSlider.RangeChanged += delegate
            {
                if (_syncingConvTrim) return;
                _syncingConvTrim = true;
                if (_convTrimSlider.IsFullRange)
                {
                    _txtConvTrimStart.Text = "";
                    _txtConvTrimEnd.Text = "";
                }
                else
                {
                    _txtConvTrimStart.Text = RangeTrimSlider.FormatTimecode(_convTrimSlider.StartSeconds);
                    _txtConvTrimEnd.Text = RangeTrimSlider.FormatTimecode(_convTrimSlider.EndSeconds);
                }
                _syncingConvTrim = false;
            };
            _panelConvert.Controls.Add(_convTrimSlider);
            y += S(44);

            // Action buttons (primary CTA + compact open-folder icon)
            int btnOpenW = S(42);
            _btnConvert = new PillButton();
            _btnConvert.Text = "CONVERTER ARQUIVO";
            _btnConvert.ButtonStyle = PillButtonStyle.Accent;
            _btnConvert.UseDisplayFont = true;
            _btnConvert.Location = new Point(0, y);
            _btnConvert.Size = new Size(contentW - btnOpenW - gap, S(42));
            _btnConvert.Click += delegate
            {
                if (_isRunningAction) CancelActiveProcess();
                else StartConvert();
            };
            _panelConvert.Controls.Add(_btnConvert);

            _btnOpenConvFolder = new IconButton(IconKind.FolderOpen, "Abrir pasta de saída");
            _btnOpenConvFolder.Location = new Point(_btnConvert.Right + gap, y);
            _btnOpenConvFolder.Size = new Size(btnOpenW, S(42));
            _btnOpenConvFolder.Click += delegate
            {
                string dir = _sameFolderAsInput
                    ? (_convInputFiles.Count > 0 ? Path.GetDirectoryName(_convInputFiles[0]) : _txtFolder.Text.Trim())
                    : _txtConvFolder.Text.Trim();
                OpenExplorerDir(dir);
            };
            _panelConvert.Controls.Add(_btnOpenConvFolder);
            tip.SetToolTip(_btnOpenConvFolder, "Abrir pasta de saída no Explorer");

            _panelConvert.Height = y + S(44);
            _mainCard.Controls.Add(_panelConvert);
        }

        private void BuildDriveTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelDrive = new GlassPanel();
            _panelDrive.Location = new Point(cardPad, cardPad);
            _panelDrive.Width = contentW;
            _panelDrive.Visible = false;

            int y = 0;
            int iconBtnW = S(34);

            // Row 0: Google Drive Account bar (1-click read-only OAuth — works for both public & private folders)
            _panelDrive.Controls.Add(CreateSectionLabel("CONTA GOOGLE DRIVE (RCLONE · SOMENTE LEITURA)", 0, y, contentW));
            y += S(20);

            int connW = S(132);
            _btnDriveDisconnect = new IconButton(IconKind.Trash, "Desconectar conta Google");
            _btnDriveDisconnect.Size = new Size(iconBtnW, S(32));
            _btnDriveDisconnect.Location = new Point(contentW - iconBtnW, y);
            _btnDriveDisconnect.Click += delegate
            {
                if (_isBusy) return;
                ToolManager.DisconnectRcloneDrive();
                UpdateDriveAccountUi();
                SetStatus("Conta Google Drive desconectada deste PC.", false);
            };
            _panelDrive.Controls.Add(_btnDriveDisconnect);
            tip.SetToolTip(_btnDriveDisconnect, "Desconectar e remover token salvo do Google Drive");

            _btnDriveConnect = new ChipButton("Conectar Google");
            _btnDriveConnect.Size = new Size(connW, S(32));
            _btnDriveConnect.Location = new Point(_btnDriveDisconnect.Left - connW - gap, y);
            _btnDriveConnect.Click += delegate { ConnectGoogleDrive(null); };
            _panelDrive.Controls.Add(_btnDriveConnect);
            tip.SetToolTip(_btnDriveConnect, "Autorizar acesso somente-leitura via navegador (necessário 1x para pastas públicas e privadas)");

            _lblDriveAccountStatus = new CrispLabel();
            _lblDriveAccountStatus.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            _lblDriveAccountStatus.Location = new Point(0, y + S(4));
            _lblDriveAccountStatus.Size = new Size(_btnDriveConnect.Left - gap, S(24));
            _panelDrive.Controls.Add(_lblDriveAccountStatus);
            y += S(44);

            // Row 1: Google Drive folder/file link + Paste + Estimate folder weight
            _panelDrive.Controls.Add(CreateSectionLabel("LINK DA PASTA OU ARQUIVO DO GOOGLE DRIVE", 0, y, contentW));
            y += S(20);

            int urlW = contentW - (iconBtnW * 2) - (gap * 2);
            _txtDriveUrl = new StyledTextBox(false);
            _txtDriveUrl.Placeholder = "Cole o link da pasta (drive.google.com/drive/folders/...) ou arquivo";
            _txtDriveUrl.Location = new Point(0, y);
            _txtDriveUrl.Size = new Size(urlW, S(34));
            _txtDriveUrl.Inner.TextChanged += delegate
            {
                ClearDriveError();
                if (_lblDriveEstimate != null && _lblDriveEstimate.Visible)
                {
                    _lblDriveEstimate.Visible = false;
                }
            };
            _txtDriveUrl.Inner.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (!_isBusy) StartDriveDownload();
                }
            };
            _panelDrive.Controls.Add(_txtDriveUrl);

            _btnDrivePaste = new IconButton(IconKind.Paste, "Colar link do Google Drive");
            _btnDrivePaste.Location = new Point(_txtDriveUrl.Right + gap, y);
            _btnDrivePaste.Size = new Size(iconBtnW, S(34));
            _btnDrivePaste.Click += delegate
            {
                try
                {
                    if (!Clipboard.ContainsText()) return;
                    _txtDriveUrl.Text = Clipboard.GetText().Trim();
                    _txtDriveUrl.Inner.SelectionStart = _txtDriveUrl.Text.Length;
                }
                catch { }
            };
            _panelDrive.Controls.Add(_btnDrivePaste);
            tip.SetToolTip(_btnDrivePaste, "Colar link do Google Drive");

            _btnDriveEstimate = new IconButton(IconKind.Estimate, "Calcular peso da pasta antes de baixar");
            _btnDriveEstimate.Location = new Point(_btnDrivePaste.Right + gap, y);
            _btnDriveEstimate.Size = new Size(iconBtnW, S(34));
            _btnDriveEstimate.Click += delegate { EstimateDriveFolderSize(); };
            _panelDrive.Controls.Add(_btnDriveEstimate);
            tip.SetToolTip(_btnDriveEstimate, "Calcular peso total, nº de arquivos e conferir espaço livre no disco (sem baixar)");

            _lblDriveError = new CrispLabel();
            _lblDriveError.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            _lblDriveError.ForeColor = BrandTheme.ErrorText;
            _lblDriveError.Location = new Point(0, y + S(37));
            _lblDriveError.Size = new Size(contentW, S(18));
            _lblDriveError.Visible = false;
            _panelDrive.Controls.Add(_lblDriveError);

            _lblDriveEstimate = new CrispLabel();
            _lblDriveEstimate.Font = BrandAssets.CreateBodyFont(8.3f, FontStyle.Bold);
            _lblDriveEstimate.ForeColor = BrandTheme.Success;
            _lblDriveEstimate.Location = new Point(0, y + S(37));
            _lblDriveEstimate.Size = new Size(contentW, S(18));
            _lblDriveEstimate.Visible = false;
            _panelDrive.Controls.Add(_lblDriveEstimate);
            y += S(64);

            // Row 2: Destination Folder
            _panelDrive.Controls.Add(CreateSectionLabel("PASTA DE DESTINO (RETOMA AUTOMATICAMENTE SE INTERROMPIDO)", 0, y, contentW));
            y += S(20);

            _txtDriveFolder = new StyledTextBox(false);
            _txtDriveFolder.Location = new Point(0, y);
            _txtDriveFolder.Size = new Size(contentW - iconBtnW - gap, S(34));
            _panelDrive.Controls.Add(_txtDriveFolder);

            _btnBrowseDriveFolder = new IconButton(IconKind.FolderPick, "Escolher pasta de destino");
            _btnBrowseDriveFolder.Location = new Point(_txtDriveFolder.Right + gap, y);
            _btnBrowseDriveFolder.Size = new Size(iconBtnW, S(34));
            _btnBrowseDriveFolder.Click += delegate
            {
                string chosen = NativeFolderDialog.SelectFolder(Handle, _txtDriveFolder.Text.Trim());
                if (!string.IsNullOrEmpty(chosen))
                {
                    _txtDriveFolder.Text = chosen;
                    SaveConfig();
                }
            };
            _panelDrive.Controls.Add(_btnBrowseDriveFolder);
            tip.SetToolTip(_btnBrowseDriveFolder, "Escolher pasta local onde os arquivos do Drive serão copiados");
            y += S(48);

            // Row 3: Parallel transfers chips + optional speed limit
            int chipGap = S(6);
            int bwW = S(150);
            _panelDrive.Controls.Add(CreateSectionLabel("CONEXÕES SIMULTÂNEAS", 0, y, S(280)));
            _panelDrive.Controls.Add(CreateSectionLabel("LIMITE DE VELOCIDADE", contentW - bwW, y, bwW));
            y += S(20);

            int tx = 0;
            _chipDriveT2 = CreateDriveTransferChip("2x", 2, tx, y, S(54), tip, "2 arquivos em paralelo (conexão lenta)"); tx += S(54) + chipGap;
            _chipDriveT4 = CreateDriveTransferChip("4x", 4, tx, y, S(54), tip, "4 arquivos em paralelo (padrão equilibrado)"); tx += S(54) + chipGap;
            _chipDriveT8 = CreateDriveTransferChip("8x", 8, tx, y, S(54), tip, "8 arquivos em paralelo (internet rápida)"); tx += S(54) + chipGap;
            _chipDriveT12 = CreateDriveTransferChip("12x", 12, tx, y, S(58), tip, "12 arquivos em paralelo (muitos arquivos pequenos)");
            _chipDriveT4.IsActive = true;

            _txtDriveBwLimit = new StyledTextBox(false);
            _txtDriveBwLimit.Placeholder = "ex: 20M (opcional)";
            _txtDriveBwLimit.Location = new Point(contentW - bwW, y);
            _txtDriveBwLimit.Size = new Size(bwW, S(32));
            _panelDrive.Controls.Add(_txtDriveBwLimit);
            y += S(48);

            // Row 4: Primary CTA + Open folder
            int btnOpenW = S(42);
            _btnDriveDownload = new PillButton();
            _btnDriveDownload.Text = "COPIAR DO GOOGLE DRIVE";
            _btnDriveDownload.ButtonStyle = PillButtonStyle.Accent;
            _btnDriveDownload.UseDisplayFont = true;
            _btnDriveDownload.Location = new Point(0, y);
            _btnDriveDownload.Size = new Size(contentW - btnOpenW - gap, S(42));
            _btnDriveDownload.Click += delegate
            {
                if (_isRunningAction) CancelActiveProcess();
                else StartDriveDownload();
            };
            _panelDrive.Controls.Add(_btnDriveDownload);

            _btnOpenDriveFolder = new IconButton(IconKind.FolderOpen, "Abrir pasta de destino");
            _btnOpenDriveFolder.Location = new Point(_btnDriveDownload.Right + gap, y);
            _btnOpenDriveFolder.Size = new Size(btnOpenW, S(42));
            _btnOpenDriveFolder.Click += delegate { OpenExplorerDir(_txtDriveFolder.Text.Trim()); };
            _panelDrive.Controls.Add(_btnOpenDriveFolder);
            tip.SetToolTip(_btnOpenDriveFolder, "Abrir pasta de destino no Explorer");

            _panelDrive.Height = y + S(44);
            _mainCard.Controls.Add(_panelDrive);

            UpdateDriveAccountUi();
        }

        private ChipButton CreateDriveTransferChip(string label, int transfers, int x, int y, int width, ToolTip tip, string tooltipText)
        {
            ChipButton chip = new ChipButton(label);
            chip.Location = new Point(x, y);
            chip.Size = new Size(width, S(32));
            chip.Click += delegate { SelectDriveTransfers(transfers); };
            _panelDrive.Controls.Add(chip);
            tip.SetToolTip(chip, tooltipText);
            return chip;
        }

        private void SelectDriveTransfers(int transfers)
        {
            _driveTransfers = transfers;
            _chipDriveT2.IsActive = (transfers == 2);
            _chipDriveT4.IsActive = (transfers == 4);
            _chipDriveT8.IsActive = (transfers == 8);
            _chipDriveT12.IsActive = (transfers == 12);
        }

        private void UpdateDriveAccountUi()
        {
            if (_lblDriveAccountStatus == null) return;
            bool connected = ToolManager.IsRcloneDriveConnected();
            if (connected)
            {
                _lblDriveAccountStatus.Text = "● Conta Google conectada (público e privado liberados)";
                _lblDriveAccountStatus.ForeColor = BrandTheme.Success;
                _btnDriveConnect.Text = "Trocar conta";
                _btnDriveConnect.IsActive = false;
                _btnDriveDisconnect.Visible = true;
                _btnDriveConnect.Left = _btnDriveDisconnect.Left - _btnDriveConnect.Width - S(8);
            }
            else
            {
                _lblDriveAccountStatus.Text = "○ Conecte uma conta Google (1x) para copiar pastas";
                _lblDriveAccountStatus.ForeColor = BrandTheme.MutedForeground;
                _btnDriveConnect.Text = "Conectar Google";
                _btnDriveConnect.IsActive = true;
                _btnDriveDisconnect.Visible = false;
                _btnDriveConnect.Left = _panelDrive.Width - _btnDriveConnect.Width;
            }
            _lblDriveAccountStatus.Width = Math.Max(S(120), _btnDriveConnect.Left - S(8));
        }

        private void ShowDriveError(string msg)
        {
            _txtDriveUrl.HasError = true;
            _lblDriveEstimate.Visible = false;
            _lblDriveError.Text = msg;
            _lblDriveError.Visible = true;
            _txtDriveUrl.Inner.Focus();
        }

        private void ClearDriveError()
        {
            _txtDriveUrl.HasError = false;
            if (_lblDriveError != null) _lblDriveError.Visible = false;
        }

        private ChipButton CreateQualityChip(string label, string key, int x, int y, int width, ToolTip tip, string tooltipText)
        {
            ChipButton chip = new ChipButton(label);
            chip.Location = new Point(x, y);
            chip.Size = new Size(width, S(32));
            chip.Click += delegate { SelectConvertQuality(key); };
            _panelConvert.Controls.Add(chip);
            tip.SetToolTip(chip, tooltipText);
            return chip;
        }

        private void SelectConvertQuality(string key)
        {
            _convQualityKey = key;
            _chipQualHigh.IsActive = (key == "high");
            _chipQualBalanced.IsActive = (key == "balanced");
            _chipQualCompact.IsActive = (key == "compact");
            _chipQualCopy.IsActive = (key == "copy");
        }

        private void ToggleAdvancedPanel()
        {
            if (_isBusy) return;
            _advancedExpanded = !_advancedExpanded;
            _btnToggleAdvanced.IsActive = _advancedExpanded;
            _lblAdvancedHint.ForeColor = _advancedExpanded ? BrandTheme.Foreground : BrandTheme.MutedForeground;
            ReflowLayout();
        }

        private void UpdateConvFolderState()
        {
            _btnSameFolder.IsActive = _sameFolderAsInput;
            if (_tip != null)
            {
                _tip.SetToolTip(_btnSameFolder, _sameFolderAsInput
                    ? "Salvar na mesma pasta do arquivo original (ativo — clique para usar pasta personalizada)"
                    : "Salvar na mesma pasta do arquivo original (desativado — clique para ativar)");
            }
            if (_sameFolderAsInput)
            {
                _txtConvFolder.Text = "Mesma pasta do arquivo original";
                _txtConvFolder.Inner.ReadOnly = true;
                _txtConvFolder.Inner.ForeColor = BrandTheme.MutedForeground;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_customConvFolder)) _customConvFolder = _txtFolder.Text.Trim();
                _txtConvFolder.Text = _customConvFolder;
                _txtConvFolder.Inner.ReadOnly = false;
                _txtConvFolder.Inner.ForeColor = BrandTheme.Foreground;
            }
        }

        private void UpdateConvertControlStates()
        {
            if (_isBusy || _cmbConvFormat == null) return;
            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            bool isAudio = (fmt != null && fmt.IsAudioOnly);
            bool isGif = (fmt != null && fmt.IsGif);
            bool isCopy = (fmt != null && fmt.IsCopy);

            bool videoControls = !isAudio;
            bool qualityControls = !isAudio && !isGif && !isCopy;

            _cmbConvRes.Enabled = videoControls;
            _btnConvRotate.Enabled = videoControls;
            _btnConvFps.Enabled = videoControls;
            _chipQualHigh.Enabled = qualityControls;
            _chipQualBalanced.Enabled = qualityControls;
            _chipQualCompact.Enabled = qualityControls;
            _chipQualCopy.Enabled = qualityControls;
            _btnConvMute.Enabled = videoControls && !isGif;
            _btnConvNormalize.Enabled = !isGif;
        }

        private void SwitchTab(ActiveTab tab)
        {
            if (_isBusy) return;
            _segmentedTabs.SelectedIndex = (tab == ActiveTab.Download) ? 0 : (tab == ActiveTab.Convert ? 1 : 2);
            ApplyTabVisibility(tab);
        }

        private void ApplyTabVisibility(ActiveTab tab)
        {
            if (_activeTab == tab) return;
            SuspendLayout();
            _activeTab = tab;
            _panelDownload.Visible = (tab == ActiveTab.Download);
            _panelConvert.Visible = (tab == ActiveTab.Convert);
            _panelDrive.Visible = (tab == ActiveTab.Drive);
            if (tab == ActiveTab.Drive) UpdateDriveAccountUi();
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

            _lblFormat.Location = new Point(0, dy);
            _lblQuality.Location = new Point(formatW + halfGap, dy);
            dy += S(20);
            _cmbFormat.Location = new Point(0, dy);
            _cmbQuality.Location = new Point(formatW + halfGap, dy);
            dy += _cmbFormat.Height + S(10);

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

            // Size main CRM Glass Card tightly around active tab
            GlassPanel activePanel = (_activeTab == ActiveTab.Download) ? _panelDownload
                : (_activeTab == ActiveTab.Convert ? _panelConvert : _panelDrive);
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

        private void SyncDlTrimSliderFromText()
        {
            if (_syncingDlTrim || _dlTrimSlider == null) return;
            _syncingDlTrim = true;
            double s = ToolManager.ParseTimecodeSeconds(_txtDlTrimStart.Text);
            double e = ToolManager.ParseTimecodeSeconds(_txtDlTrimEnd.Text);
            _dlTrimSlider.SetRangeFromSeconds(s < 0 ? 0 : s, e <= 0 ? _dlTrimSlider.DurationSeconds : e);
            _syncingDlTrim = false;
        }

        private void SyncConvTrimSliderFromText()
        {
            if (_syncingConvTrim || _convTrimSlider == null) return;
            _syncingConvTrim = true;
            double s = ToolManager.ParseTimecodeSeconds(_txtConvTrimStart.Text);
            double e = ToolManager.ParseTimecodeSeconds(_txtConvTrimEnd.Text);
            _convTrimSlider.SetRangeFromSeconds(s < 0 ? 0 : s, e <= 0 ? _convTrimSlider.DurationSeconds : e);
            _syncingConvTrim = false;
        }

        private void ProbeFirstConvertFileDuration()
        {
            if (_convInputFiles.Count == 0) return;
            string firstFile = _convInputFiles[0];
            ThreadPool.QueueUserWorkItem(delegate
            {
                double dur = ToolManager.ProbeDurationSeconds(firstFile);
                if (dur > 0)
                {
                    RunOnUi(delegate
                    {
                        if (_convInputFiles.Count > 0 && _convInputFiles[0] == firstFile)
                        {
                            _syncingConvTrim = true;
                            _convTrimSlider.SetDuration(dur, true);
                            _txtConvTrimStart.Text = "";
                            _txtConvTrimEnd.Text = "";
                            _syncingConvTrim = false;
                        }
                    });
                }
            });
        }

        private CrispLabel CreateSectionLabel(string text, int x, int y)
        {
            return CreateSectionLabel(text, x, y, S(240));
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

        private void ShowUrlError(string msg)
        {
            if (_batchMode) _txtBatchUrls.HasError = true;
            else _txtUrl.HasError = true;
            _lblUrlError.Text = msg;
            if (!_lblUrlError.Visible)
            {
                _lblUrlError.Visible = true;
                ReflowLayout();
            }
            if (_batchMode) _txtBatchUrls.Inner.Focus();
            else _txtUrl.Inner.Focus();
        }

        private void ClearUrlError()
        {
            _txtUrl.HasError = false;
            _txtBatchUrls.HasError = false;
            if (_lblUrlError.Visible)
            {
                _lblUrlError.Visible = false;
                ReflowLayout();
            }
        }

        private void PopulateDownloadPresets()
        {
            _cmbFormat.Items.Clear();
            _cmbFormat.Items.Add(new FormatPreset("sep_v", "── VÍDEO ──", false, "", true));
            _cmbFormat.Items.Add(new FormatPreset("video_mp4_compat", "MP4 (compatível H.264/AAC)", false,
                "--merge-output-format mp4 --remux-video mp4 -S vcodec:h264,lang,quality,res,fps,hdr:12,acodec:aac", false));
            _cmbFormat.Items.Add(new FormatPreset("video_best", "Melhor original (sem converter)", false, "", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mp4", "MP4 (qualidade original)", false, "--merge-output-format mp4 --remux-video mp4", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mkv", "MKV", false, "--merge-output-format mkv --remux-video mkv", false));
            _cmbFormat.Items.Add(new FormatPreset("video_webm", "WEBM", false, "--merge-output-format webm --remux-video webm", false));
            _cmbFormat.Items.Add(new FormatPreset("video_mov", "MOV", false, "--merge-output-format mov --remux-video mov", false));
            _cmbFormat.Items.Add(new FormatPreset("video_avi", "AVI (recodificar)", false, "--recode-video avi", false));
            _cmbFormat.Items.Add(new FormatPreset("video_flv", "FLV (recodificar)", false, "--recode-video flv", false));
            _cmbFormat.Items.Add(new FormatPreset("video_gif", "GIF (recodificar)", false, "--recode-video gif", false));

            _cmbFormat.Items.Add(new FormatPreset("sep_a", "── ÁUDIO ──", true, "", true));
            _cmbFormat.Items.Add(new FormatPreset("audio_mp3", "MP3 (melhor qualidade)", true, "-x --audio-format mp3 --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_m4a", "M4A", true, "-x --audio-format m4a --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_wav", "WAV (sem compressão)", true, "-x --audio-format wav", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_flac", "FLAC (lossless)", true, "-x --audio-format flac", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_opus", "OPUS", true, "-x --audio-format opus --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_aac", "AAC", true, "-x --audio-format aac --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_vorbis", "OGG / Vorbis", true, "-x --audio-format vorbis --audio-quality 0", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_alac", "ALAC (Apple lossless)", true, "-x --audio-format alac", false));
            _cmbFormat.Items.Add(new FormatPreset("audio_best", "Áudio original (sem converter)", true, "-x --audio-format best", false));
            _cmbFormat.SelectedIndex = 1;

            ResetQualityPresets();

            _cmbCookies.Items.Add(new OptionItem("none", "Nenhum", "", false));
            _cmbCookies.Items.Add(new OptionItem("chrome", "Chrome", "", false));
            _cmbCookies.Items.Add(new OptionItem("edge", "Edge", "", false));
            _cmbCookies.Items.Add(new OptionItem("firefox", "Firefox", "", false));
            _cmbCookies.Items.Add(new OptionItem("brave", "Brave", "", false));
            _cmbCookies.Items.Add(new OptionItem("opera", "Opera", "", false));
            _cmbCookies.Items.Add(new OptionItem("vivaldi", "Vivaldi", "", false));
            _cmbCookies.SelectedIndex = 0;
        }

        private void PopulateConvertPresets()
        {
            _cmbConvFormat.Items.Clear();
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("sep_cv", "── VÍDEO ──", "", false, false, false, false, true));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_h264", "MP4 · H.264 / AAC (universal)", "mp4", false, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_hevc", "MP4 · H.265 / HEVC (compacto)", "mp4", false, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_copy", "MP4 · Remux rápido (sem recodificar)", "mp4", false, true, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mov_prores", "MOV · ProRes 422 (edição Resolve/Premiere)", "mov", false, false, false, true, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mkv", "MKV · H.264 / AAC", "mkv", false, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_webm", "WEBM · VP9 / Opus (web)", "webm", false, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_avi", "AVI · MPEG-4", "avi", false, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_gif", "GIF animado (paleta otimizada)", "gif", false, false, true, false, false));

            _cmbConvFormat.Items.Add(new ConvertFormatPreset("sep_ca", "── ÁUDIO (EXTRAIR / CONVERTER) ──", "", true, false, false, false, true));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_mp3", "MP3 · 320 kbps", "mp3", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_wav", "WAV · PCM 16-bit (edição)", "wav", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_flac", "FLAC · Lossless", "flac", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_m4a", "M4A · AAC 256 kbps", "m4a", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_opus", "OPUS · 192 kbps", "opus", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_ogg", "OGG · Vorbis", "ogg", true, false, false, false, false));
            _cmbConvFormat.SelectedIndex = 1;

            _cmbConvRes.Items.Add(new OptionItem("orig", "Original (manter)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("2160", "4K (2160p)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("1080", "1080p (Full HD)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("720", "720p (HD)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("480", "480p", "", false));
            _cmbConvRes.Items.Add(new OptionItem("vertical", "Vertical 1080x1920 (Reels/Shorts)", "", false));
            _cmbConvRes.SelectedIndex = 0;
            UpdateConvertControlStates();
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
        }

        private void OnFormatChanged(object sender, EventArgs e)
        {
            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            if (preset == null || preset.IsSeparator) return;
            QualityOption q = _cmbQuality.SelectedItem as QualityOption;
            if (preset.IsAudio && q != null && !q.IsCustomStream && !string.IsNullOrEmpty(q.FormatSelector))
            {
                _cmbQuality.SelectedIndex = 0;
            }
            SaveConfig();
        }

        private void OnFormDragEnter(object sender, DragEventArgs e)
        {
            if (!_isBusy && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnFormDragDrop(object sender, DragEventArgs e)
        {
            if (_isBusy || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            int added = 0;
            foreach (string path in dropped)
            {
                if (File.Exists(path) && !_convInputFiles.Contains(path))
                {
                    _convInputFiles.Add(path);
                    added++;
                }
            }
            if (added > 0)
            {
                SwitchTab(ActiveTab.Convert);
                UpdateConvertFilesSummary();
                SetStatus(added == 1 ? "Arquivo carregado para conversão." : (added + " arquivos carregados para conversão."), false);
            }
        }

        private void PickConvertFiles()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Escolher arquivo(s) para converter";
                ofd.Multiselect = true;
                ofd.Filter = "Vídeos e Áudios|*.mp4;*.mkv;*.mov;*.webm;*.avi;*.flv;*.m4v;*.ts;*.wmv;*.mp3;*.wav;*.flac;*.m4a;*.ogg;*.opus;*.aac;*.wma;*.gif|Todos os arquivos|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    foreach (string f in ofd.FileNames)
                    {
                        if (!_convInputFiles.Contains(f)) _convInputFiles.Add(f);
                    }
                    UpdateConvertFilesSummary();
                }
            }
        }

        private void UpdateConvertFilesSummary()
        {
            _txtConvFiles.HasError = false;
            _lblConvFilesError.Visible = false;
            if (_convInputFiles.Count == 0)
            {
                _txtConvFiles.Text = "";
                _btnConvert.Text = "CONVERTER ARQUIVO";
            }
            else if (_convInputFiles.Count == 1)
            {
                _txtConvFiles.Text = _convInputFiles[0];
                _btnConvert.Text = "CONVERTER ARQUIVO";
                ProbeFirstConvertFileDuration();
            }
            else
            {
                _txtConvFiles.Text = string.Format("{0} arquivos na fila ({1}, ...)", _convInputFiles.Count, Path.GetFileName(_convInputFiles[0]));
                _btnConvert.Text = string.Format("CONVERTER {0} ARQUIVOS", _convInputFiles.Count);
                ProbeFirstConvertFileDuration();
            }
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
            _txtDriveFolder.Text = defaultDownloads;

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
                            _txtDriveFolder.Text = val;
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

            UpdateConvFolderState();
        }

        private void SaveConfig()
        {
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
                sb.AppendLine("drive_folder=" + _txtDriveFolder.Text.Trim());
                sb.AppendLine("format=" + fmtKey);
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

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("ATUALIZANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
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
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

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

        private void CheckToolsOnStartup()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool hasYtDlp = !string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
                bool hasFfmpeg = !string.IsNullOrEmpty(ToolManager.GetFfmpegPath());
                if (!hasYtDlp || !hasFfmpeg)
                {
                    RunOnUi(delegate { PromptAndInstallMissingTools(!hasYtDlp, !hasFfmpeg, null); });
                }
            });
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, Action onReadyAfterInstall)
        {
            return EnsureToolsReadyOrPrompt(needYtDlp, needFfmpeg, false, onReadyAfterInstall);
        }

        private bool EnsureToolsReadyOrPrompt(bool needYtDlp, bool needFfmpeg, bool needRclone, Action onReadyAfterInstall)
        {
            bool missingYt = needYtDlp && string.IsNullOrEmpty(ToolManager.GetYtDlpPath());
            bool missingFf = needFfmpeg && string.IsNullOrEmpty(ToolManager.GetFfmpegPath());
            bool missingRc = needRclone && string.IsNullOrEmpty(ToolManager.GetRclonePath());
            if (!missingYt && !missingFf && !missingRc) return true;
            PromptAndInstallMissingTools(missingYt, missingFf, missingRc, onReadyAfterInstall);
            return false;
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, Action onSuccess)
        {
            PromptAndInstallMissingTools(missingYtDlp, missingFfmpeg, false, onSuccess);
        }

        private void PromptAndInstallMissingTools(bool missingYtDlp, bool missingFfmpeg, bool missingRclone, Action onSuccess)
        {
            if (_isBusy) return;
            using (DependencyPromptForm dlg = new DependencyPromptForm(missingYtDlp, missingFfmpeg, missingRclone, ToolManager.LocalBinDir))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    _header.SetBadge("PENDENTE", BrandTheme.Accent);
                    SetStatus("Instalação cancelada. Os componentes são necessários para continuar.", true);
                    return;
                }
            }
            StartDependenciesInstall(missingYtDlp, missingFfmpeg, missingRclone, onSuccess);
        }

        private void StartDependenciesInstall(bool needYtDlp, bool needFfmpeg, bool needRclone, Action onSuccess)
        {
            _isBusy = true;
            _isRunningAction = true;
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
                    _isBusy = false;
                    _isRunningAction = false;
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
                wc.Headers.Add("User-Agent", "SegundoAto-YTDLPSimple/" + AppInfo.Version);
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

        private void ConnectGoogleDrive(Action onConnected)
        {
            if (_isBusy) return;
            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { ConnectGoogleDrive(onConnected); })) return;

            string rcloneExe = ToolManager.GetRclonePath();
            if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
            string args = ToolManager.BuildRcloneConnectArgs();

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("CONECTANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus("Abrindo navegador para autorizar Google Drive (somente leitura)...", false);
            AppendLog("> rclone " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = -1;
                string lastErr = "";
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                        delegate(string line)
                        {
                            if (!string.IsNullOrWhiteSpace(line)) lastErr = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex) { lastErr = ex.Message; }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);
                    UpdateDriveAccountUi();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Autorização Google Drive cancelada.", false);
                    }
                    else if (exitCode == 0 && ToolManager.IsRcloneDriveConnected())
                    {
                        _progressBar.Value = 100;
                        _header.SetBadge("CONECTADO", BrandTheme.Success);
                        SetStatus("Conta Google Drive conectada com sucesso!", false);
                        if (onConnected != null) onConnected();
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastErr) ? "Não foi possível conectar ao Google Drive. Clique em >_ para ver o log." : lastErr, true);
                    }
                });
            });
        }

        private void EstimateDriveFolderSize()
        {
            if (_isBusy) return;
            string driveId;
            bool isFile;
            if (!ToolManager.ParseGoogleDriveLink(_txtDriveUrl.Text, out driveId, out isFile))
            {
                ShowDriveError("Cole um link válido de pasta ou arquivo do Google Drive.");
                return;
            }
            if (isFile)
            {
                ClearDriveError();
                _lblDriveEstimate.ForeColor = BrandTheme.MutedForeground;
                _lblDriveEstimate.Text = "Arquivo único do Google Drive detectado · clique em Copiar para baixar.";
                _lblDriveEstimate.Visible = true;
                return;
            }

            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { EstimateDriveFolderSize(); })) return;
            if (!ToolManager.IsRcloneDriveConnected())
            {
                ConnectGoogleDrive(delegate { EstimateDriveFolderSize(); });
                return;
            }

            string rcloneExe = ToolManager.GetRclonePath();
            string args = ToolManager.BuildRcloneSizeArgs(driveId);
            string destFolder = _txtDriveFolder.Text.Trim();

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("CALCULANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus("Calculando peso e quantidade de arquivos da pasta no Google Drive...", false);
            AppendLog("> rclone " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                StringBuilder outSb = new StringBuilder();
                StringBuilder errSb = new StringBuilder();
                int exitCode = -1;
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { outSb.AppendLine(line); },
                        delegate(string line) { errSb.AppendLine(line); });
                }
                catch (Exception ex) { errSb.AppendLine(ex.Message); }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Cálculo de tamanho cancelado.", false);
                        return;
                    }

                    string stdout = outSb.ToString().Trim();
                    string stderr = errSb.ToString().Trim();
                    if (!string.IsNullOrEmpty(stderr)) AppendLog(stderr);

                    if (exitCode != 0 || string.IsNullOrEmpty(stdout))
                    {
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Não foi possível ler a pasta. Verifique se o link está acessível e clique em >_.", true);
                        return;
                    }

                    try
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> data = ser.DeserializeObject(stdout) as Dictionary<string, object>;
                        long count = data != null ? GetDictLong(data, "count") : 0;
                        long bytes = data != null ? GetDictLong(data, "bytes") : 0;
                        long freeDisk = ToolManager.GetAvailableDiskSpace(destFolder);

                        string sizeStr = ToolManager.FormatBytesReadable(bytes);
                        string filesLabel = count == 1 ? "1 arquivo" : string.Format(CultureInfo.InvariantCulture, "{0:N0} arquivos", count);

                        ClearDriveError();
                        if (freeDisk >= 0 && bytes > freeDisk)
                        {
                            _lblDriveEstimate.ForeColor = BrandTheme.ErrorText;
                            _lblDriveEstimate.Text = string.Format("⚠ {0} · {1} — espaço insuficiente no disco (livre: {2})",
                                filesLabel, sizeStr, ToolManager.FormatBytesReadable(freeDisk));
                            _header.SetBadge("ESPAÇO", BrandTheme.Accent);
                            SetStatus("Atenção: a pasta excede o espaço livre no disco de destino!", true);
                        }
                        else
                        {
                            string diskPart = freeDisk >= 0 ? ("  ·  Livre no disco: " + ToolManager.FormatBytesReadable(freeDisk)) : "";
                            _lblDriveEstimate.ForeColor = BrandTheme.Success;
                            _lblDriveEstimate.Text = string.Format("✓ {0} · {1}{2}", filesLabel, sizeStr, diskPart);
                            _header.SetBadge("PRONTO", BrandTheme.Success);
                            SetStatus(string.Format("Estimativa pronta: {0} ({1}).", filesLabel, sizeStr), false);
                        }
                        _lblDriveEstimate.Visible = true;
                        AppendLog("Estimativa: " + _lblDriveEstimate.Text);
                    }
                    catch (Exception ex)
                    {
                        AppendLog("Erro ao ler JSON rclone size: " + ex.Message);
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Erro ao interpretar o tamanho da pasta.", true);
                    }
                });
            });
        }

        private void StartDriveDownload()
        {
            if (_isBusy) return;
            string driveId;
            bool isFile;
            if (!ToolManager.ParseGoogleDriveLink(_txtDriveUrl.Text, out driveId, out isFile))
            {
                ShowDriveError("Cole um link válido de pasta ou arquivo do Google Drive.");
                return;
            }

            string folder = _txtDriveFolder.Text.Trim();
            if (string.IsNullOrEmpty(folder)) { SetStatus("Escolha uma pasta de destino.", true); return; }
            try { if (!Directory.Exists(folder)) Directory.CreateDirectory(folder); }
            catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }

            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { StartDriveDownload(); })) return;
            if (!ToolManager.IsRcloneDriveConnected())
            {
                ConnectGoogleDrive(delegate { StartDriveDownload(); });
                return;
            }

            SaveConfig();

            RcloneJobOptions job = new RcloneJobOptions();
            job.DriveId = driveId;
            job.IsSingleFile = isFile;
            job.DestinationFolder = folder;
            job.Transfers = _driveTransfers;
            job.BwLimit = _txtDriveBwLimit.Text.Trim();

            string rcloneExe = ToolManager.GetRclonePath();
            string args = ToolManager.BuildRcloneCopyArgs(job);

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("COPIANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus(isFile ? "Copiando arquivo do Google Drive..." : "Listando e copiando pasta do Google Drive...", false);
            AppendLog("> rclone " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = -1;
                string lastError = "";
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { HandleRcloneLine(line); },
                        delegate(string line)
                        {
                            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0) lastError = line.Trim();
                            HandleRcloneLine(line);
                        });
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PAUSADO", BrandTheme.MutedForeground);
                        SetStatus("Cópia interrompida. Clique novamente para retomar de onde parou.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        SetStatus("Cópia do Google Drive concluída com sucesso!", false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastError) ? "Erro ao copiar do Google Drive. Clique em >_ para ver o log." : lastError, true);
                    }
                });
            });
        }

        private void HandleRcloneLine(string line)
        {
            RunOnUi(delegate
            {
                AppendLog(line);
                Match m = RcloneStatsRegex.Match(line);
                if (m.Success)
                {
                    int pct;
                    if (int.TryParse(m.Groups[2].Value, out pct))
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(100, Math.Max(0, pct));
                        string bytesPart = m.Groups[1].Value.Trim();
                        string speedPart = m.Groups[3].Value.Trim();
                        string etaPart = m.Groups[4].Success ? (" · " + m.Groups[4].Value.Trim()) : "";
                        SetStatus(string.Format("Drive {0}% · {1} · {2}{3}", pct, bytesPart, speedPart, etaPart), false);
                    }
                }
            });
        }

        private void RunYtDlpUpdate()
        {
            if (_isBusy) return;
            if (!EnsureToolsReadyOrPrompt(true, false, delegate { RunYtDlpUpdate(); })) return;

            _isBusy = true;
            _isRunningAction = false;
            _txtLog.Clear();
            SetControlsBusy(true, false);
            _header.Spinning = true;
            _header.SetBadge("ATUALIZANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Indeterminate = true;
            SetStatus("Verificando atualização do yt-dlp...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string lastLine = "";
                int code = -1;
                try
                {
                    code = RunToolProcess(ToolManager.GetYtDlpPath(), "-U",
                        delegate(string line)
                        {
                            if (!string.IsNullOrWhiteSpace(line)) lastLine = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        },
                        delegate(string line)
                        {
                            if (!string.IsNullOrWhiteSpace(line)) lastLine = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex) { lastLine = ex.Message; }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (code == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("PRONTO", BrandTheme.Success);
                        SetStatus(string.IsNullOrEmpty(lastLine) ? "yt-dlp atualizado!" : lastLine, false);
                    }
                    else
                    {
                        _header.SetBadge("AVISO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastLine) ? "Clique em >_ para ver o log da atualização." : lastLine, true);
                    }
                });
            });
        }

        private void FetchFormatsForUrl()
        {
            if (_isBusy) return;
            string url = _txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                ShowUrlError("Cole um link válido antes de listar os formatos.");
                return;
            }
            if (!EnsureToolsReadyOrPrompt(true, false, delegate { FetchFormatsForUrl(); })) return;

            _isBusy = true;
            SetControlsBusy(true, false);
            _header.Spinning = true;
            _header.SetBadge("LENDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus("Consultando formatos disponíveis no yt-dlp...", false);

            string cookiesKey = GetSelectedOptionKey(_cmbCookies);
            string extraCookie = (!string.IsNullOrEmpty(cookiesKey) && cookiesKey != "none") ? ("--cookies-from-browser " + cookiesKey + " ") : "";
            string args = extraCookie + "--no-playlist --dump-single-json --no-warnings " + ToolManager.QuoteArg(url);
            AppendLog("> yt-dlp " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string stdout = "";
                string stderr = "";
                int exitCode = -1;
                try
                {
                    StringBuilder outSb = new StringBuilder();
                    StringBuilder errSb = new StringBuilder();
                    exitCode = RunToolProcess(ToolManager.GetYtDlpPath(), args,
                        delegate(string line) { outSb.AppendLine(line); },
                        delegate(string line) { errSb.AppendLine(line); });
                    stdout = outSb.ToString();
                    stderr = errSb.ToString();
                }
                catch (Exception ex) { stderr = ex.Message; }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
                    {
                        if (!string.IsNullOrWhiteSpace(stderr)) AppendLog(stderr.Trim());
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus("Não foi possível listar formatos. Clique em >_ para ver o log.", true);
                        return;
                    }

                    try
                    {
                        int count;
                        string title;
                        double durationSec;
                        List<QualityOption> streams = ParseYtDlpJsonFormats(stdout, out title, out count, out durationSec);
                        if (durationSec > 0)
                        {
                            _syncingDlTrim = true;
                            _dlTrimSlider.SetDuration(durationSec, true);
                            _syncingDlTrim = false;
                        }
                        ResetQualityPresets();
                        if (streams.Count > 0)
                        {
                            _cmbQuality.Items.Add(new QualityOption("── STREAMS DESTE LINK (" + streams.Count + ") ──", "", false, false, true));
                            foreach (QualityOption opt in streams) _cmbQuality.Items.Add(opt);
                            _loadedStreamsUrl = url;
                            string shortTitle = string.IsNullOrEmpty(title) ? "Link carregado" : title;
                            if (shortTitle.Length > 46) shortTitle = shortTitle.Substring(0, 46) + "...";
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

        private void StartDownload()
        {
            if (_isBusy) return;

            List<string> urls = new List<string>();
            if (_batchMode)
            {
                string[] lines = _txtBatchUrls.Text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string l in lines)
                {
                    string t = l.Trim();
                    if (!string.IsNullOrEmpty(t)) urls.Add(t);
                }
            }
            else
            {
                string single = _txtUrl.Text.Trim();
                if (!string.IsNullOrEmpty(single)) urls.Add(single);
            }

            if (urls.Count == 0)
            {
                ShowUrlError(_batchMode ? "Adicione pelo menos um link na fila." : "Cole um link antes de baixar.");
                return;
            }

            string folder = _txtFolder.Text.Trim();
            if (string.IsNullOrEmpty(folder)) { SetStatus("Escolha uma pasta de destino.", true); return; }
            try { if (!Directory.Exists(folder)) Directory.CreateDirectory(folder); }
            catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }

            if (!EnsureToolsReadyOrPrompt(true, true, delegate { StartDownload(); })) return;

            SaveConfig();

            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            QualityOption quality = _cmbQuality.SelectedItem as QualityOption;
            bool allowPlaylist = _chkPlaylist.Checked;
            string trimStart = _txtDlTrimStart.Text.Trim();
            string trimEnd = _txtDlTrimEnd.Text.Trim();
            string subsKey = "none";
            if (_chipSubEmbed.IsActive) subsKey = _chipSubAuto.IsActive ? "embed_auto" : "embed";
            else if (_chipSubSrt.IsActive) subsKey = _chipSubAuto.IsActive ? "srt_auto" : "srt";
            string cookiesKey = GetSelectedOptionKey(_cmbCookies);
            string sbKey = _chipSbAll.IsActive ? "all" : (_chipSbSponsor.IsActive ? "sponsor" : "none");
            bool embedMeta = _chipEmbedMeta.IsActive;
            bool splitChap = _chipSplitChapters.IsActive;
            string rateLimit = _txtRateLimit.Text.Trim();
            string proxyUrl = _txtProxy.Text.Trim();
            string outTpl = _txtOutputTemplate.Text.Trim();

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("BAIXANDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;
            SetStatus(urls.Count > 1 ? string.Format("Iniciando fila ({0} links)...", urls.Count) : "Iniciando download...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int succeeded = 0;
                int failed = 0;
                string lastErrorLine = "";

                for (int i = 0; i < urls.Count && !_cancelRequested; i++)
                {
                    int idx = i + 1;
                    int total = urls.Count;
                    string prefix = total > 1 ? string.Format("[{0}/{1}] ", idx, total) : "";

                    YtDlpJobOptions job = new YtDlpJobOptions();
                    job.Url = urls[i];
                    job.Folder = folder;
                    job.Preset = preset;
                    job.Quality = quality;
                    job.AllowPlaylist = allowPlaylist;
                    job.TrimStart = trimStart;
                    job.TrimEnd = trimEnd;
                    job.SubtitlesKey = subsKey;
                    job.CookiesBrowser = cookiesKey;
                    job.SponsorBlockKey = sbKey;
                    job.EmbedThumbMeta = embedMeta;
                    job.SplitChapters = splitChap;
                    job.RateLimit = rateLimit;
                    job.ProxyUrl = proxyUrl;
                    job.OutputTemplate = outTpl;

                    string args = ToolManager.BuildYtDlpArguments(job);
                    RunOnUi(delegate
                    {
                        AppendLog("> yt-dlp " + args);
                        _progressBar.Indeterminate = true;
                        SetStatus(prefix + "Iniciando download...", false);
                    });

                    int exitCode = -1;
                    try
                    {
                        exitCode = RunToolProcess(ToolManager.GetYtDlpPath(), args,
                            delegate(string line) { HandleDownloadLine(line, prefix); },
                            delegate(string line)
                            {
                                if (line.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0) lastErrorLine = line;
                                HandleDownloadLine(line, prefix);
                            });
                    }
                    catch (Exception ex)
                    {
                        lastErrorLine = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                    }

                    if (exitCode == 0) succeeded++;
                    else if (!_cancelRequested) failed++;
                }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Download cancelado.", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        SetStatus(urls.Count > 1 ? string.Format("Fila concluída ({0} baixados)!", succeeded) : "Download concluído!", false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        string msg = urls.Count > 1
                            ? string.Format("Concluído com erros: {0} OK, {1} falhas. Clique em >_ para ver o log.", succeeded, failed)
                            : (string.IsNullOrEmpty(lastErrorLine) ? "Erro no download. Clique em >_ para ver o log." : lastErrorLine);
                        SetStatus(msg, true);
                    }
                });
            });
        }

        private void HandleDownloadLine(string line, string prefix)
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
                        SetStatus(string.Format("{0}Baixando {1:0.0}% · {2}", prefix, pct, m.Groups[2].Value.Trim()), false);
                        return;
                    }
                }
                if (line.StartsWith("[ExtractAudio]") || line.StartsWith("[Merger]") || line.StartsWith("[VideoRemuxer]") || line.StartsWith("[VideoConvertor]") || line.StartsWith("[EmbedThumbnail]") || line.StartsWith("[SplitChapters]"))
                {
                    _progressBar.Indeterminate = true;
                    _header.SetBadge("CONVERTENDO", BrandTheme.Accent);
                    SetStatus(prefix + "Processando / finalizando arquivo...", false);
                }
                else if (line.StartsWith("[download] Destination:"))
                {
                    string file = Path.GetFileName(line.Substring("[download] Destination:".Length).Trim());
                    SetStatus(prefix + "Baixando: " + file, false);
                }
            });
        }

        private void StartConvert()
        {
            if (_isBusy) return;
            if (_convInputFiles.Count == 0)
            {
                _txtConvFiles.HasError = true;
                _lblConvFilesError.Text = "Escolha ou arraste pelo menos um arquivo de vídeo ou áudio.";
                _lblConvFilesError.Visible = true;
                return;
            }

            bool sameFolder = _sameFolderAsInput;
            string customOutDir = sameFolder ? "" : _txtConvFolder.Text.Trim();
            if (!sameFolder)
            {
                if (string.IsNullOrEmpty(customOutDir)) { SetStatus("Escolha uma pasta de saída.", true); return; }
                try { if (!Directory.Exists(customOutDir)) Directory.CreateDirectory(customOutDir); }
                catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }
            }

            if (!EnsureToolsReadyOrPrompt(false, true, delegate { StartConvert(); })) return;

            SaveConfig();

            List<string> filesSnapshot = new List<string>(_convInputFiles);
            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            if (fmt == null || fmt.IsSeparator) return;

            string qualKey = _convQualityKey;
            string resKey = GetSelectedOptionKey(_cmbConvRes);
            string[] fpsKeys = new string[] { "orig", "60", "30", "24" };
            string fpsKey = fpsKeys[_convFpsStep];
            string[] rotKeys = new string[] { "none", "cw90", "rot180", "ccw90" };
            string rotKey = rotKeys[_convRotStep];
            string trimStart = _txtConvTrimStart.Text.Trim();
            string trimEnd = _txtConvTrimEnd.Text.Trim();
            string audioKey = _btnConvMute.IsActive ? "mute" : (_btnConvNormalize.IsActive ? "loudnorm" : "keep");

            _isBusy = true;
            _isRunningAction = true;
            _cancelRequested = false;
            _txtLog.Clear();
            SetControlsBusy(true, true);
            _header.Spinning = true;
            _header.SetBadge("CONVERTENDO", BrandTheme.Accent);
            _progressBar.FillColor = BrandTheme.Accent;
            _progressBar.Value = 0;
            _progressBar.Indeterminate = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                int succeeded = 0;
                int failed = 0;
                string lastError = "";
                string ffmpegExe = ToolManager.GetFfmpegPath();

                for (int i = 0; i < filesSnapshot.Count && !_cancelRequested; i++)
                {
                    string inFile = filesSnapshot[i];
                    string outDir = sameFolder ? Path.GetDirectoryName(inFile) : customOutDir;
                    string outFile = ToolManager.BuildUniqueOutputPath(inFile, outDir, fmt.Extension);
                    string prefix = filesSnapshot.Count > 1 ? string.Format("[{0}/{1}] ", i + 1, filesSnapshot.Count) : "";

                    double totalDur = ToolManager.ProbeDurationSeconds(inFile);
                    double sSec = ToolManager.ParseTimecodeSeconds(trimStart);
                    double eSec = ToolManager.ParseTimecodeSeconds(trimEnd);
                    if (sSec >= 0 && eSec > sSec) totalDur = eSec - sSec;
                    else if (sSec > 0 && totalDur > sSec) totalDur -= sSec;
                    else if (eSec > 0 && (totalDur <= 0 || eSec < totalDur)) totalDur = eSec;

                    FfmpegJobOptions job = new FfmpegJobOptions();
                    job.InputFile = inFile;
                    job.OutputFile = outFile;
                    job.Format = fmt;
                    job.QualityKey = qualKey;
                    job.ResolutionKey = resKey;
                    job.FpsKey = fpsKey;
                    job.RotationKey = rotKey;
                    job.TrimStart = trimStart;
                    job.TrimEnd = trimEnd;
                    job.AudioModeKey = audioKey;

                    string args = ToolManager.BuildFfmpegArguments(job);
                    RunOnUi(delegate
                    {
                        AppendLog("> ffmpeg " + args);
                        _progressBar.Value = 0;
                        _progressBar.Indeterminate = (totalDur <= 0);
                        SetStatus(prefix + "Convertendo: " + Path.GetFileName(inFile), false);
                    });

                    int exitCode = -1;
                    string speedStr = "";
                    try
                    {
                        exitCode = RunToolProcess(ffmpegExe, args,
                            delegate(string line)
                            {
                                if (line.StartsWith("speed="))
                                {
                                    speedStr = line.Substring(6).Trim();
                                }
                                else if (line.StartsWith("out_time_us=") && totalDur > 0)
                                {
                                    long us;
                                    if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                                    {
                                        double pct = Math.Min(99.5, (us / 1000000.0) / totalDur * 100.0);
                                        string spd = string.IsNullOrEmpty(speedStr) || speedStr == "N/A" ? "" : (" · " + speedStr);
                                        RunOnUi(delegate
                                        {
                                            _progressBar.Indeterminate = false;
                                            _progressBar.Value = pct;
                                            SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Convertendo {1:0.0}%{2} — {3}",
                                                prefix, pct, spd, Path.GetFileName(inFile)), false);
                                        });
                                    }
                                }
                            },
                            delegate(string line)
                            {
                                if (!string.IsNullOrWhiteSpace(line)) lastError = line.Trim();
                                RunOnUi(delegate { AppendLog(line); });
                            });
                    }
                    catch (Exception ex)
                    {
                        lastError = ex.Message;
                        RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                    }

                    if (exitCode == 0 && !_cancelRequested)
                    {
                        succeeded++;
                        RunOnUi(delegate { AppendLog("Salvo: " + outFile); });
                    }
                    else if (_cancelRequested)
                    {
                        try
                        {
                            if (!string.Equals(Path.GetFullPath(outFile), Path.GetFullPath(inFile), StringComparison.OrdinalIgnoreCase) && File.Exists(outFile))
                            {
                                File.Delete(outFile);
                            }
                        }
                        catch { }
                    }
                    else
                    {
                        failed++;
                    }
                }

                RunOnUi(delegate
                {
                    _isBusy = false;
                    _isRunningAction = false;
                    _header.Spinning = false;
                    _progressBar.Indeterminate = false;
                    SetControlsBusy(false, false);

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Conversão cancelada.", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        SetStatus(filesSnapshot.Count > 1
                            ? string.Format("Conversão concluída ({0} arquivos)!", succeeded)
                            : "Conversão concluída!", false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastError) ? "Erro na conversão. Clique em >_ para ver o log." : lastError, true);
                    }
                });
            });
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

        private void SetControlsBusy(bool busy, bool canCancel)
        {
            _segmentedTabs.Enabled = !busy;
            _btnAppUpdate.Enabled = !busy;
            _btnUpdateYtDlp.Enabled = !busy;

            // Download tab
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
            _btnConvMute.Enabled = !busy;
            _btnConvNormalize.Enabled = !busy;
            _btnConvRotate.Enabled = !busy;
            _btnConvFps.Enabled = !busy;
            _txtConvTrimStart.Enabled = !busy;
            _txtConvTrimEnd.Enabled = !busy;
            _convTrimSlider.Enabled = !busy;

            // Drive tab
            _btnDriveConnect.Enabled = !busy;
            _btnDriveDisconnect.Enabled = !busy;
            _txtDriveUrl.Enabled = !busy;
            _btnDrivePaste.Enabled = !busy;
            _btnDriveEstimate.Enabled = !busy;
            _txtDriveFolder.Enabled = !busy;
            _btnBrowseDriveFolder.Enabled = !busy;
            _chipDriveT2.Enabled = !busy;
            _chipDriveT4.Enabled = !busy;
            _chipDriveT8.Enabled = !busy;
            _chipDriveT12.Enabled = !busy;
            _txtDriveBwLimit.Enabled = !busy;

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
            }
            else
            {
                _btnDownload.Enabled = !busy;
                _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
                _btnDownload.ButtonStyle = PillButtonStyle.Accent;
                _btnConvert.Enabled = !busy;
                _btnConvert.Text = _convInputFiles.Count > 1 ? string.Format("CONVERTER {0} ARQUIVOS", _convInputFiles.Count) : "CONVERTER ARQUIVO";
                _btnConvert.ButtonStyle = PillButtonStyle.Accent;
                _btnDriveDownload.Enabled = !busy;
                _btnDriveDownload.Text = "COPIAR DO GOOGLE DRIVE";
                _btnDriveDownload.ButtonStyle = PillButtonStyle.Accent;
            }

            if (!busy) UpdateConvertControlStates();
        }

        private void SetStatus(string text, bool isError)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = isError ? BrandTheme.ErrorText : BrandTheme.MutedForeground;
        }

        private void AppendLog(string line)
        {
            if (_txtLog.TextLength > 28000) _txtLog.Clear();
            _txtLog.AppendText(line + Environment.NewLine);
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(action); } catch { } }
            else action();
        }

        private List<QualityOption> ParseYtDlpJsonFormats(string json, out string title, out int totalCount, out double durationSec)
        {
            title = "";
            totalCount = 0;
            durationSec = 0;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
            List<QualityOption> result = new List<QualityOption>();
            if (root == null) return result;

            title = GetDictString(root, "title");
            durationSec = GetDictDouble(root, "duration");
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
                if (string.IsNullOrEmpty(id) || ext == "mhtml" || id.StartsWith("sb")) continue;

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
                entry.Height = height;
                entry.Fps = fps;
                entry.Bitrate = hasVideo ? tbr : (abr > 0 ? abr : tbr);

                if (hasVideo)
                {
                    string res = height > 0 ? (height + "p" + (fps >= 48 ? ((int)Math.Round(fps)).ToString() : "")) : (!string.IsNullOrEmpty(note) ? note : "Vídeo");
                    string audioTag = hasAudio ? "V+A" : "Vídeo (+áudio)";
                    string sizeText = size > 0 ? " · " + FormatBytes(size) : "";
                    entry.Label = string.Format("[{0}] {1} · {2} · {3} · {4}{5}", id, res, ext, ShortCodec(vcodec), audioTag, sizeText);
                    entry.Selector = hasAudio ? id : (id + "+ba/" + id);
                    videos.Add(entry);
                }
                else
                {
                    string brText = entry.Bitrate > 0 ? ((int)Math.Round(entry.Bitrate) + "k") : "";
                    string sizeText = size > 0 ? " · " + FormatBytes(size) : "";
                    string parts = string.IsNullOrEmpty(brText) ? ShortCodec(acodec) : (ShortCodec(acodec) + " · " + brText);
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
            audios.Sort(delegate(StreamEntry a, StreamEntry b) { return b.Bitrate.CompareTo(a.Bitrate); });

            foreach (StreamEntry v in videos) result.Add(new QualityOption(v.Label, v.Selector, true, false, false));
            foreach (StreamEntry a in audios) result.Add(new QualityOption(a.Label, a.Selector, true, true, false));
            totalCount = result.Count;
            return result;
        }

        private class StreamEntry
        {
            public string Label;
            public string Selector;
            public int Height;
            public double Fps;
            public double Bitrate;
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
    }
}
