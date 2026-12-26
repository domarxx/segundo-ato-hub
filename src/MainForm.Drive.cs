using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private static readonly Regex RcloneStatsRegex = new Regex(@"(\d+(?:\.\d+)?\s*[KMGT]?i?B\s*/\s*\d+(?:\.\d+)?\s*[KMGT]?i?B),\s*(\d+)%,\s*([^,\r\n]+)(?:,\s*(ETA\s*[^\r\n]+))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Drive tab controls (rclone — multi-cloud: Google Drive, OneDrive, Dropbox, Zoho WorkDrive)
        private GlassPanel _panelDrive;
        private CloudProvider _selectedCloud = CloudProvider.GoogleDrive;
        private ChipButton _chipCloudGoogle;
        private ChipButton _chipCloudOneDrive;
        private ChipButton _chipCloudDropbox;
        private ChipButton _chipCloudZoho;
        private CrispLabel _lblDriveAccountStatus;
        private ChipButton _btnDriveConnect;
        private IconButton _btnDriveDisconnect;
        private CrispLabel _lblDriveOriginHeader;
        private StyledTextBox _txtDriveUrl;
        private IconButton _btnDriveOriginHistory;
        private IconButton _btnDrivePaste;
        private IconButton _btnBrowseDriveOrigin;
        private CrispLabel _lblDriveError;
        private CrispLabel _lblDriveDestHeader;
        private CrispLabel _lblDriveModeBadge;
        private CrispLabel _lblDriveTransfersHeader;
        private bool _driveOriginIsLocal = false;
        private bool _driveToDriveMode = false;
        private bool _drivePcToDriveMode = false;
        private StyledTextBox _txtDriveFolder;
        private IconButton _btnDriveDestHistory;
        private IconButton _btnDriveDestPaste;
        private IconButton _btnBrowseDriveFolder;
        private ContextMenuStrip _driveHistoryMenu;
        private readonly List<RecentDriveEntry> _driveRecentLinks = new List<RecentDriveEntry>();
        private string _driveLastPairSrcLabel = "";
        private string _driveLastPairSrc = "";
        private string _driveLastPairDstLabel = "";
        private string _driveLastPairDst = "";

        private class RecentDriveEntry
        {
            public string Label;
            public string Cloud;
            public string Url;
        }
        private string _lastLocalDriveFolder = "";
        private string _connectedDriveEmail = "";
        private ChipButton _chipDriveT2;
        private ChipButton _chipDriveT4;
        private ChipButton _chipDriveT8;
        private ChipButton _chipDriveT12;
        private int _driveTransfers = 4;
        private ChipButton _chipDriveKeepFolder;
        private ChipButton _chipDriveFilesOnly;
        private bool _driveKeepFolder = true;
        private StyledTextBox _txtDriveBwLimit;
        private PillButton _btnDriveDownload;
        private IconButton _btnDriveVerify;
        private IconButton _btnOpenDriveFolder;

        // Background auto-probe state (non-blocking folder names & weight)
        private System.Windows.Forms.Timer _driveOriginDebounce;
        private System.Windows.Forms.Timer _driveDestDebounce;
        private int _driveOriginProbeGen = 0;
        private int _driveDestProbeGen = 0;
        private Process _driveProbeProcess;
        private readonly object _driveProbeLock = new object();
        private CloudProvider _driveOriginProvider = CloudProvider.GoogleDrive;
        private string _driveOriginRemoteSpec = "";
        private string _driveOriginId = "";
        private string _driveOriginName = "";
        private long _driveOriginFileCount = -1;
        private long _driveOriginBytes = -1;
        private bool _driveOriginSizing = false;
        private CloudProvider _driveDestProvider = CloudProvider.GoogleDrive;
        private string _driveDestRemoteSpec = "";
        private string _driveDestId = "";
        private string _driveDestName = "";

        private void BuildDriveTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelDrive = new GlassPanel();
            _panelDrive.Location = new Point(cardPad, cardPad);
            _panelDrive.Width = contentW;
            _panelDrive.Visible = false;

            _driveOriginDebounce = new System.Windows.Forms.Timer();
            _driveOriginDebounce.Interval = 420;
            _driveOriginDebounce.Tick += delegate
            {
                _driveOriginDebounce.Stop();
                TriggerOriginAutoProbe();
            };

            _driveDestDebounce = new System.Windows.Forms.Timer();
            _driveDestDebounce.Interval = 320;
            _driveDestDebounce.Tick += delegate
            {
                _driveDestDebounce.Stop();
                TriggerDestAutoProbe();
            };

            int y = 0;
            int iconBtnW = S(34);

            // Row 0: Cloud provider selector (Google Drive | OneDrive | Dropbox | Zoho)
            _panelDrive.Controls.Add(CreateSectionLabel("SERVIÇO DE NUVEM", 0, y, contentW));
            y += S(20);

            int cloudGap = S(6);
            int cloudW = (contentW - (cloudGap * 3)) / 4;
            int cloudLastW = contentW - (cloudW * 3) - (cloudGap * 3);
            int cx = 0;
            _chipCloudGoogle = CreateCloudChip("Google Drive", CloudProvider.GoogleDrive, cx, y, cloudW, tip,
                "Google Drive — aceita links de pastas ou arquivos (inclusive links públicos e compartilhados com você).\nSuporta Drive → PC, Drive → Drive (na nuvem) e PC → Drive.");
            cx += cloudW + cloudGap;
            _chipCloudOneDrive = CreateCloudChip("OneDrive", CloudProvider.OneDrive, cx, y, cloudW, tip,
                "Microsoft OneDrive — requer conta conectada e o caminho da pasta na sua conta (ex: Projetos/Brutos ou /).\nLimitação: links públicos externos (1drv.ms) não funcionam direto via rclone; adicione o atalho ao seu OneDrive antes.");
            cx += cloudW + cloudGap;
            _chipCloudDropbox = CreateCloudChip("Dropbox", CloudProvider.Dropbox, cx, y, cloudW, tip,
                "Dropbox — requer conta conectada; aceita links dropbox.com/home/... ou caminho da pasta (ex: Projetos/Brutos).\nLimitação: links públicos de terceiros (/scl/ ou /sh/) não funcionam direto; salve a pasta na sua conta antes.");
            cx += cloudW + cloudGap;
            _chipCloudZoho = CreateCloudChip("Zoho", CloudProvider.Zoho, cx, y, cloudLastW, tip,
                "Zoho WorkDrive — requer conta conectada; aceita links internos da conta (workdrive.zoho.com/folder/...) ou caminho da pasta.\nLimitação: links públicos externos (workdrive.zohoexternal.com/external/...) NÃO funcionam mesmo com sua conta conectada — baixe esses pelo navegador.");
            _chipCloudGoogle.IsActive = true;
            y += S(40);

            // Row 1: Account bar for selected cloud
            int connW = S(136);
            _btnDriveDisconnect = new IconButton(IconKind.Trash, "Desconectar esta nuvem");
            _btnDriveDisconnect.Size = new Size(iconBtnW, S(32));
            _btnDriveDisconnect.Location = new Point(contentW - iconBtnW, y);
            _btnDriveDisconnect.Click += delegate
            {
                if (_isBusy) return;
                CancelDriveBackgroundProbe();
                CloudProvider target = _selectedCloud;
                ToolManager.DisconnectRcloneCloud(target);
                if (target == CloudProvider.GoogleDrive) _connectedDriveEmail = "";
                SaveConfig();
                UpdateDriveAccountUi();
                SetStatus("Conta " + ToolManager.GetCloudDisplayName(target) + " desconectada deste PC.", false);
            };
            _panelDrive.Controls.Add(_btnDriveDisconnect);
            tip.SetToolTip(_btnDriveDisconnect, "Desconectar apenas a nuvem selecionada (mantém as outras contas conectadas)");

            _btnDriveConnect = new ChipButton("Conectar Google");
            _btnDriveConnect.Size = new Size(connW, S(32));
            _btnDriveConnect.Location = new Point(_btnDriveDisconnect.Left - connW - gap, y);
            _btnDriveConnect.Click += delegate { ConnectCloud(_selectedCloud, null); };
            _panelDrive.Controls.Add(_btnDriveConnect);

            _lblDriveAccountStatus = new CrispLabel();
            _lblDriveAccountStatus.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            _lblDriveAccountStatus.Location = new Point(0, y + S(4));
            _lblDriveAccountStatus.Size = new Size(_btnDriveConnect.Left - gap, S(24));
            _panelDrive.Controls.Add(_lblDriveAccountStatus);
            y += S(44);

            // Row 2: Unified Origin (accepts Cloud URL/path OR local PC folder — auto-detects direction & weight)
            _lblDriveOriginHeader = CreateSectionLabel("ORIGEM · NUVEM OU PASTA", 0, y, contentW);
            _lblDriveOriginHeader.LeadingIcon = LabelIconKind.SourceOut;
            _lblDriveOriginHeader.IconColor = BrandTheme.Accent;
            _panelDrive.Controls.Add(_lblDriveOriginHeader);
            y += S(20);

            int fieldW = contentW - (iconBtnW * 3) - (gap * 3);
            _txtDriveUrl = new StyledTextBox(false);
            _txtDriveUrl.Placeholder = "Cole um link do Google Drive ou escolha/arraste uma pasta local para enviar...";
            _txtDriveUrl.Location = new Point(0, y);
            _txtDriveUrl.Size = new Size(fieldW, S(34));
            _txtDriveUrl.Inner.TextChanged += delegate
            {
                ClearDriveError();
                OnDriveOriginTextChanged();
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

            _btnDriveOriginHistory = new IconButton(IconKind.History, "Links recentes da Origem");
            _btnDriveOriginHistory.Location = new Point(_txtDriveUrl.Right + gap, y);
            _btnDriveOriginHistory.Size = new Size(iconBtnW, S(34));
            _btnDriveOriginHistory.Click += delegate { ShowDriveHistoryMenu(_btnDriveOriginHistory, true); };
            _panelDrive.Controls.Add(_btnDriveOriginHistory);
            tip.SetToolTip(_btnDriveOriginHistory, "Links recentes — clique para reutilizar links usados anteriormente ou restaurar o último par Origem → Destino");

            _btnDrivePaste = new IconButton(IconKind.Paste, "Colar link da nuvem ou caminho local");
            _btnDrivePaste.Location = new Point(_btnDriveOriginHistory.Right + gap, y);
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
            tip.SetToolTip(_btnDrivePaste, "Colar link da nuvem, caminho de pasta na nuvem ou pasta local");

            _btnBrowseDriveOrigin = new IconButton(IconKind.FolderPick, "Escolher pasta local para enviar à nuvem");
            _btnBrowseDriveOrigin.Location = new Point(_btnDrivePaste.Right + gap, y);
            _btnBrowseDriveOrigin.Size = new Size(iconBtnW, S(34));
            _btnBrowseDriveOrigin.Click += delegate
            {
                string initial = _driveOriginIsLocal ? _txtDriveUrl.Text.Trim() : _lastLocalDriveFolder;
                string chosen = NativeFolderDialog.SelectFolder(Handle, initial);
                if (!string.IsNullOrEmpty(chosen))
                {
                    _txtDriveUrl.Text = chosen;
                }
            };
            _panelDrive.Controls.Add(_btnBrowseDriveOrigin);
            tip.SetToolTip(_btnBrowseDriveOrigin, "Escolher pasta local do PC para enviar (upload) para a nuvem");

            _lblDriveError = new CrispLabel();
            _lblDriveError.Font = BrandAssets.CreateBodyFont(7.9f, FontStyle.Regular);
            _lblDriveError.ForeColor = BrandTheme.ErrorText;
            _lblDriveError.Location = new Point(0, y + S(36));
            _lblDriveError.Size = new Size(contentW, S(18));
            _lblDriveError.Visible = false;
            _panelDrive.Controls.Add(_lblDriveError);
            y += S(56);

            // Row 3: Unified Destination (accepts Windows folder OR Cloud URL/prefix)
            int badgeW = S(214);
            _lblDriveDestHeader = CreateSectionLabel("DESTINO · PASTA OU NUVEM", 0, y, contentW - badgeW - S(8));
            _lblDriveDestHeader.LeadingIcon = LabelIconKind.DestIn;
            _lblDriveDestHeader.IconColor = BrandTheme.Foreground;
            _panelDrive.Controls.Add(_lblDriveDestHeader);

            _lblDriveModeBadge = new CrispLabel();
            _lblDriveModeBadge.AlignRight = true;
            _lblDriveModeBadge.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Bold);
            _lblDriveModeBadge.ForeColor = BrandTheme.MutedForeground;
            _lblDriveModeBadge.Location = new Point(contentW - badgeW, y - S(1));
            _lblDriveModeBadge.Size = new Size(badgeW, S(18));
            _lblDriveModeBadge.Text = "● Este PC";
            _panelDrive.Controls.Add(_lblDriveModeBadge);
            y += S(20);

            _txtDriveFolder = new StyledTextBox(false);
            _txtDriveFolder.Placeholder = "Pasta no PC (ex: D:\\Brutos), link do Drive/Zoho/Dropbox ou onedrive:Pasta...";
            _txtDriveFolder.Location = new Point(0, y);
            _txtDriveFolder.Size = new Size(fieldW, S(34));
            _txtDriveFolder.Inner.TextChanged += delegate
            {
                _txtDriveFolder.HasError = false;
                SyncDriveModeFromDestination();
            };
            _panelDrive.Controls.Add(_txtDriveFolder);
            string destTip = "Destino da cópia:\n• Pasta no PC (ex: D:\\Brutos) para baixar\n• Link do Google Drive, Zoho interno (workdrive.zoho.com/folder/...) ou Dropbox (/home/...) para copiar/enviar à nuvem\n• Ou prefixo direto: onedrive:Pasta, dropbox:Pasta, zoho:Pasta";
            tip.SetToolTip(_txtDriveFolder, destTip);
            tip.SetToolTip(_txtDriveFolder.Inner, destTip);

            _btnDriveDestHistory = new IconButton(IconKind.History, "Links recentes do Destino");
            _btnDriveDestHistory.Location = new Point(_txtDriveFolder.Right + gap, y);
            _btnDriveDestHistory.Size = new Size(iconBtnW, S(34));
            _btnDriveDestHistory.Click += delegate { ShowDriveHistoryMenu(_btnDriveDestHistory, false); };
            _panelDrive.Controls.Add(_btnDriveDestHistory);
            tip.SetToolTip(_btnDriveDestHistory, "Links recentes — clique para preencher o Destino ou restaurar o último par Origem → Destino");

            _btnDriveDestPaste = new IconButton(IconKind.Paste, "Colar pasta ou destino na nuvem");
            _btnDriveDestPaste.Location = new Point(_btnDriveDestHistory.Right + gap, y);
            _btnDriveDestPaste.Size = new Size(iconBtnW, S(34));
            _btnDriveDestPaste.Click += delegate
            {
                try
                {
                    if (!Clipboard.ContainsText()) return;
                    _txtDriveFolder.Text = Clipboard.GetText().Trim();
                    _txtDriveFolder.Inner.SelectionStart = _txtDriveFolder.Text.Length;
                }
                catch { }
            };
            _panelDrive.Controls.Add(_btnDriveDestPaste);
            tip.SetToolTip(_btnDriveDestPaste, "Colar caminho local, link de pasta da nuvem ou prefixo (ex: onedrive:Pasta)");

            _btnBrowseDriveFolder = new IconButton(IconKind.FolderPick, "Escolher pasta no PC");
            _btnBrowseDriveFolder.Location = new Point(_btnDriveDestPaste.Right + gap, y);
            _btnBrowseDriveFolder.Size = new Size(iconBtnW, S(34));
            _btnBrowseDriveFolder.Click += delegate
            {
                string initial = (_driveToDriveMode || _drivePcToDriveMode) ? _lastLocalDriveFolder : _txtDriveFolder.Text.Trim();
                string chosen = NativeFolderDialog.SelectFolder(Handle, initial);
                if (!string.IsNullOrEmpty(chosen))
                {
                    _lastLocalDriveFolder = chosen;
                    _txtDriveFolder.Text = chosen;
                    SaveConfig();
                }
            };
            _panelDrive.Controls.Add(_btnBrowseDriveFolder);
            tip.SetToolTip(_btnBrowseDriveFolder, "Escolher pasta local no computador");
            y += S(48);

            // Row 4: Parallel transfers (left) | Folder structure in destination (mid) | Optional speed limit (right)
            int chipGap = S(6);
            int secGap = S(16);
            int txW = S(46);
            int tx12W = S(50);
            int transfersBlockW = (txW * 3) + tx12W + (chipGap * 3);
            int orgX = transfersBlockW + secGap;
            int keepW = S(104);
            int filesW = S(92);
            int orgBlockW = keepW + chipGap + filesW;
            int bwX = orgX + orgBlockW + secGap;
            int bwW = contentW - bwX;

            _lblDriveTransfersHeader = CreateSectionLabel("CONEXÕES", 0, y, transfersBlockW);
            _panelDrive.Controls.Add(_lblDriveTransfersHeader);
            _panelDrive.Controls.Add(CreateSectionLabel("NO DESTINO", orgX, y, orgBlockW));
            _panelDrive.Controls.Add(CreateSectionLabel("LIMITE VELOC.", bwX, y, bwW));
            y += S(20);

            int tx = 0;
            _chipDriveT2 = CreateDriveTransferChip("2x", 2, tx, y, txW, tip, ""); tx += txW + chipGap;
            _chipDriveT4 = CreateDriveTransferChip("4x", 4, tx, y, txW, tip, ""); tx += txW + chipGap;
            _chipDriveT8 = CreateDriveTransferChip("8x", 8, tx, y, txW, tip, ""); tx += txW + chipGap;
            _chipDriveT12 = CreateDriveTransferChip("12x", 12, tx, y, tx12W, tip, "");
            _chipDriveT4.IsActive = true;

            _chipDriveKeepFolder = new ChipButton("Manter pasta");
            _chipDriveKeepFolder.Location = new Point(orgX, y);
            _chipDriveKeepFolder.Size = new Size(keepW, S(32));
            _chipDriveKeepFolder.IsActive = true;
            _chipDriveKeepFolder.Click += delegate { SelectDriveFolderMode(true); };
            _panelDrive.Controls.Add(_chipDriveKeepFolder);
            tip.SetToolTip(_chipDriveKeepFolder, "Cria uma subpasta com o nome da origem dentro do destino (ex: Destino/PastaX/...).\nTambém vale para o botão Verificar integridade.");

            _chipDriveFilesOnly = new ChipButton("Só arquivos");
            _chipDriveFilesOnly.Location = new Point(orgX + keepW + chipGap, y);
            _chipDriveFilesOnly.Size = new Size(filesW, S(32));
            _chipDriveFilesOnly.Click += delegate { SelectDriveFolderMode(false); };
            _panelDrive.Controls.Add(_chipDriveFilesOnly);
            tip.SetToolTip(_chipDriveFilesOnly, "Copia os arquivos direto na raiz do destino (sem criar pasta extra).\nUse esta opção também ao comparar duas pastas que já têm o mesmo conteúdo na raiz.");

            _txtDriveBwLimit = new StyledTextBox(false);
            _txtDriveBwLimit.Placeholder = "ex: 20M";
            _txtDriveBwLimit.Location = new Point(bwX, y);
            _txtDriveBwLimit.Size = new Size(bwW, S(32));
            _panelDrive.Controls.Add(_txtDriveBwLimit);
            y += S(48);

            // Row 5: Primary CTA + Integrity Verify + Open destination
            int btnAuxW = S(42);
            _btnDriveDownload = new PillButton();
            _btnDriveDownload.Text = "COPIAR DO GOOGLE DRIVE";
            _btnDriveDownload.ButtonStyle = PillButtonStyle.Accent;
            _btnDriveDownload.UseDisplayFont = true;
            _btnDriveDownload.Location = new Point(0, y);
            _btnDriveDownload.Size = new Size(contentW - (btnAuxW * 2) - (gap * 2), S(42));
            _btnDriveDownload.Click += delegate
            {
                if (_isRunningAction) CancelActiveProcess();
                else StartDriveDownload();
            };
            _panelDrive.Controls.Add(_btnDriveDownload);

            _btnDriveVerify = new IconButton(IconKind.VerifyCheck, "Verificar integridade");
            _btnDriveVerify.Location = new Point(_btnDriveDownload.Right + gap, y);
            _btnDriveVerify.Size = new Size(btnAuxW, S(42));
            _btnDriveVerify.Click += delegate { StartDriveVerify(); };
            _panelDrive.Controls.Add(_btnDriveVerify);
            tip.SetToolTip(_btnDriveVerify, "Comparar origem e destino (confere se falta algo ou se há arquivos corrompidos via hash/tamanho).\nDica: usa a opção selecionada em 'No destino' — escolha 'Só arquivos' para comparar o conteúdo direto das duas pastas, ou 'Manter pasta' para comparar dentro da subpasta criada.");

            _btnOpenDriveFolder = new IconButton(IconKind.FolderOpen, "Abrir pasta de destino");
            _btnOpenDriveFolder.Location = new Point(_btnDriveVerify.Right + gap, y);
            _btnOpenDriveFolder.Size = new Size(btnAuxW, S(42));
            _btnOpenDriveFolder.Click += delegate
            {
                if (_driveToDriveMode || _drivePcToDriveMode)
                {
                    if (_driveDestProvider == CloudProvider.GoogleDrive && !string.IsNullOrEmpty(_driveDestId))
                    {
                        try { Process.Start(new ProcessStartInfo("https://drive.google.com/drive/folders/" + _driveDestId) { UseShellExecute = true }); } catch { }
                    }
                    else if (_driveDestProvider == CloudProvider.Zoho && !string.IsNullOrEmpty(_driveDestId) && _driveDestRemoteSpec.IndexOf("root_folder_id=", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        try { Process.Start(new ProcessStartInfo("https://workdrive.zoho.com/folder/" + _driveDestId) { UseShellExecute = true }); } catch { }
                    }
                    else if (_driveDestProvider == CloudProvider.Dropbox)
                    {
                        string dbxUrl = "https://www.dropbox.com/home/" + Uri.EscapeUriString(_driveDestId ?? "");
                        try { Process.Start(new ProcessStartInfo(dbxUrl) { UseShellExecute = true }); } catch { }
                    }
                    else if (_driveDestProvider == CloudProvider.OneDrive)
                    {
                        try { Process.Start(new ProcessStartInfo("https://onedrive.live.com/") { UseShellExecute = true }); } catch { }
                    }
                    else
                    {
                        SetStatus("Cole um destino válido na nuvem para abrir no navegador.", true);
                    }
                }
                else
                {
                    OpenExplorerDir(_txtDriveFolder.Text.Trim());
                }
            };
            _panelDrive.Controls.Add(_btnOpenDriveFolder);
            tip.SetToolTip(_btnOpenDriveFolder, "Abrir pasta de destino no Explorer");

            _panelDrive.Height = y + S(44);
            _mainCard.Controls.Add(_panelDrive);

            SelectCloudProvider(_selectedCloud, false);
        }

        private ChipButton CreateCloudChip(string label, CloudProvider provider, int x, int y, int width, ToolTip tip, string tooltipText)
        {
            ChipButton chip = new ChipButton(label);
            chip.Location = new Point(x, y);
            chip.Size = new Size(width, S(30));
            chip.Click += delegate
            {
                if (_isBusy) return;
                SelectCloudProvider(provider, true);
            };
            _panelDrive.Controls.Add(chip);
            tip.SetToolTip(chip, tooltipText);
            return chip;
        }

        private void SelectCloudProvider(CloudProvider provider, bool saveAndReeval)
        {
            _selectedCloud = provider;
            if (_chipCloudGoogle != null) _chipCloudGoogle.IsActive = (provider == CloudProvider.GoogleDrive);
            if (_chipCloudOneDrive != null) _chipCloudOneDrive.IsActive = (provider == CloudProvider.OneDrive);
            if (_chipCloudDropbox != null) _chipCloudDropbox.IsActive = (provider == CloudProvider.Dropbox);
            if (_chipCloudZoho != null) _chipCloudZoho.IsActive = (provider == CloudProvider.Zoho);

            UpdateDriveCloudHints();
            UpdateDriveAccountUi();
            if (saveAndReeval)
            {
                ClearDriveError();
                OnDriveOriginTextChanged();
                SaveConfig();
            }
            else
            {
                UpdateDriveModeUi();
            }
        }

        private void UpdateDriveCloudHints()
        {
            if (_txtDriveUrl == null) return;
            string originTip;
            if (_selectedCloud == CloudProvider.OneDrive)
            {
                _txtDriveUrl.Placeholder = "Caminho no OneDrive (ex: Projetos/Brutos ou /) ou pasta local para enviar...";
                originTip = "OneDrive — digite o caminho da pasta na sua conta (ex: Projetos/Brutos ou / para raiz) ou escolha uma pasta local.\nLimitação: links públicos externos (1drv.ms) não são suportados via CLI; adicione o atalho ao seu OneDrive antes.";
            }
            else if (_selectedCloud == CloudProvider.Dropbox)
            {
                _txtDriveUrl.Placeholder = "Link dropbox.com/home/..., caminho (ex: Projetos/Brutos) ou pasta local...";
                originTip = "Dropbox — cole um link dropbox.com/home/..., digite o caminho da pasta (ex: Projetos/Brutos) ou escolha uma pasta local.\nLimitação: links públicos de terceiros (/scl/ ou /sh/) não funcionam direto; salve na sua conta Dropbox antes.";
            }
            else if (_selectedCloud == CloudProvider.Zoho)
            {
                _txtDriveUrl.Placeholder = "Link workdrive.zoho.com/folder/..., caminho no workspace ou pasta local...";
                originTip = "Zoho WorkDrive — cole um link interno da sua conta (workdrive.zoho.com/folder/...), o caminho da pasta ou escolha uma pasta local.\nLimitação: links públicos externos (workdrive.zohoexternal.com/external/...) NÃO funcionam mesmo com conta Zoho conectada — baixe esses pelo navegador.";
            }
            else
            {
                _txtDriveUrl.Placeholder = "Cole um link do Google Drive ou escolha/arraste uma pasta local para enviar...";
                originTip = "Google Drive — cole qualquer link de pasta ou arquivo (inclusive links públicos e compartilhados com você) ou escolha uma pasta local para enviar.";
            }

            if (_tip != null)
            {
                _tip.SetToolTip(_txtDriveUrl, originTip);
                _tip.SetToolTip(_txtDriveUrl.Inner, originTip);
            }
        }

        private void DisposeDriveProbes()
        {
            CancelDriveBackgroundProbe();
            if (_driveOriginDebounce != null) { _driveOriginDebounce.Stop(); _driveOriginDebounce.Dispose(); _driveOriginDebounce = null; }
            if (_driveDestDebounce != null) { _driveDestDebounce.Stop(); _driveDestDebounce.Dispose(); _driveDestDebounce = null; }
            if (_driveHistoryMenu != null) { _driveHistoryMenu.Dispose(); _driveHistoryMenu = null; }
        }

        private void CancelDriveBackgroundProbe()
        {
            _driveOriginProbeGen++;
            _driveOriginSizing = false;
            lock (_driveProbeLock)
            {
                if (_driveProbeProcess != null)
                {
                    try { if (!_driveProbeProcess.HasExited) _driveProbeProcess.Kill(); } catch { }
                    _driveProbeProcess = null;
                }
            }
        }

        private void OnDriveOriginTextChanged()
        {
            CancelDriveBackgroundProbe();
            _driveOriginProvider = _selectedCloud;
            _driveOriginRemoteSpec = "";
            _driveOriginId = "";
            _driveOriginName = "";
            _driveOriginFileCount = -1;
            _driveOriginBytes = -1;
            _driveOriginSizing = false;
            _driveOriginIsLocal = false;

            string raw = _txtDriveUrl.Text.Trim();
            CloudProvider detected;
            if (ToolManager.DetectCloudFromInput(raw, out detected) && detected != _selectedCloud)
            {
                _selectedCloud = detected;
                if (_chipCloudGoogle != null) _chipCloudGoogle.IsActive = (_selectedCloud == CloudProvider.GoogleDrive);
                if (_chipCloudOneDrive != null) _chipCloudOneDrive.IsActive = (_selectedCloud == CloudProvider.OneDrive);
                if (_chipCloudDropbox != null) _chipCloudDropbox.IsActive = (_selectedCloud == CloudProvider.Dropbox);
                if (_chipCloudZoho != null) _chipCloudZoho.IsActive = (_selectedCloud == CloudProvider.Zoho);
                UpdateDriveCloudHints();
                UpdateDriveAccountUi();
            }

            if (!string.IsNullOrEmpty(raw) && Directory.Exists(raw))
            {
                _driveOriginIsLocal = true;
                _driveOriginName = GetShortLocalFolderName(raw);
                _driveOriginSizing = true;
                _driveOriginDebounce.Stop();
                _driveOriginDebounce.Start();
            }
            else
            {
                CloudProvider resolvedProv;
                string remoteSpec, itemId, dispName, unsupportedErr;
                bool isFile;
                if (ToolManager.TryParseCloudTarget(_selectedCloud, raw, true, out resolvedProv, out remoteSpec, out itemId, out dispName, out isFile, out unsupportedErr))
                {
                    _driveOriginProvider = resolvedProv;
                    _driveOriginRemoteSpec = remoteSpec;
                    _driveOriginId = itemId;
                    _driveOriginName = dispName;
                    if (ToolManager.IsRcloneCloudConnected(resolvedProv))
                    {
                        _driveOriginSizing = true;
                        _driveOriginDebounce.Stop();
                        _driveOriginDebounce.Start();
                    }
                }
                else
                {
                    _driveOriginDebounce.Stop();
                    if (!string.IsNullOrEmpty(unsupportedErr))
                    {
                        _txtDriveUrl.HasError = true;
                        _lblDriveError.Text = unsupportedErr;
                        _lblDriveError.Visible = true;
                    }
                }
            }

            RecomputeDriveTransferFlags();
            UpdateDriveOriginHeader();
            UpdateDriveModeUi();
        }

        private void TriggerOriginAutoProbe()
        {
            if (_isBusy) return;
            string raw = _txtDriveUrl.Text.Trim();

            // Local folder origin (PC -> Cloud): fast local file count & byte scan
            if (_driveOriginIsLocal && Directory.Exists(raw))
            {
                int localGen = ++_driveOriginProbeGen;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    long count = 0;
                    long totalBytes = 0;
                    try
                    {
                        foreach (string file in Directory.EnumerateFiles(raw, "*", SearchOption.AllDirectories))
                        {
                            if (localGen != _driveOriginProbeGen) return;
                            try
                            {
                                FileInfo fi = new FileInfo(file);
                                count++;
                                totalBytes += fi.Length;
                            }
                            catch { }
                        }
                    }
                    catch { }

                    RunOnUi(delegate
                    {
                        if (localGen != _driveOriginProbeGen) return;
                        _driveOriginSizing = false;
                        _driveOriginFileCount = count;
                        _driveOriginBytes = totalBytes;
                        UpdateDriveOriginHeader();
                        UpdateDriveModeUi();
                    });
                });
                return;
            }

            CloudProvider prov;
            string remoteSpec, itemId, dispName, unsupportedErr;
            bool isFile;
            if (!ToolManager.TryParseCloudTarget(_selectedCloud, raw, true, out prov, out remoteSpec, out itemId, out dispName, out isFile, out unsupportedErr)) return;
            if (!ToolManager.IsRcloneCloudConnected(prov)) return;

            int gen = ++_driveOriginProbeGen;
            string rcloneExe = ToolManager.GetRclonePath();

            ThreadPool.QueueUserWorkItem(delegate
            {
                // 1. Fast metadata call (~150 ms) for Google Drive (real folder/file name + single-file size)
                if (prov == CloudProvider.GoogleDrive)
                {
                    long singleFileBytes;
                    string itemName = ToolManager.FetchGoogleDriveItemMeta(itemId, out singleFileBytes);

                    RunOnUi(delegate
                    {
                        if (gen != _driveOriginProbeGen) return;
                        _driveOriginName = itemName;
                        if (!string.IsNullOrEmpty(itemName)) UpdateRecentDriveLabel(raw, itemName);
                        if (isFile)
                        {
                            _driveOriginFileCount = 1;
                            _driveOriginBytes = singleFileBytes;
                            _driveOriginSizing = false;
                        }
                        UpdateDriveOriginHeader();
                        UpdateDriveModeUi();
                    });

                    if (isFile) return;
                }

                if (string.IsNullOrEmpty(rcloneExe) || gen != _driveOriginProbeGen) return;

                // 2. Non-blocking background folder weight calculation (rclone size --fast-list)
                string args = ToolManager.BuildRcloneSizeArgs(remoteSpec);
                StringBuilder outSb = new StringBuilder();
                int exitCode = -1;
                try
                {
                    ProcessStartInfo psi = CreateToolStartInfo(rcloneExe, args);
                    using (Process proc = new Process())
                    {
                        proc.StartInfo = psi;
                        proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                        {
                            if (e.Data != null) outSb.AppendLine(e.Data);
                        };
                        lock (_driveProbeLock)
                        {
                            if (gen != _driveOriginProbeGen) return;
                            _driveProbeProcess = proc;
                        }
                        proc.Start();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        proc.WaitForExit();
                        exitCode = proc.ExitCode;
                    }
                }
                catch { }
                finally
                {
                    lock (_driveProbeLock) { _driveProbeProcess = null; }
                }

                if (gen != _driveOriginProbeGen) return;

                long count = -1;
                long bytes = -1;
                if (exitCode == 0)
                {
                    try
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> data = ser.DeserializeObject(outSb.ToString().Trim()) as Dictionary<string, object>;
                        if (data != null)
                        {
                            count = GetDictLong(data, "count");
                            bytes = GetDictLong(data, "bytes");
                        }
                    }
                    catch { }
                }

                RunOnUi(delegate
                {
                    if (gen != _driveOriginProbeGen) return;
                    _driveOriginSizing = false;
                    _driveOriginFileCount = count;
                    _driveOriginBytes = bytes;
                    UpdateDriveOriginHeader();
                    UpdateDriveModeUi();
                });
            });
        }

        private void TriggerDestAutoProbe()
        {
            if ((!_driveToDriveMode && !_drivePcToDriveMode) || _driveDestProvider != CloudProvider.GoogleDrive) return;
            if (!ToolManager.IsRcloneCloudConnected(CloudProvider.GoogleDrive)) return;
            string destId = _driveDestId;
            if (string.IsNullOrEmpty(destId)) return;

            int gen = ++_driveDestProbeGen;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string destName = ToolManager.FetchGoogleDriveItemName(destId);
                RunOnUi(delegate
                {
                    if (gen != _driveDestProbeGen || (!_driveToDriveMode && !_drivePcToDriveMode)) return;
                    _driveDestName = destName;
                    if (!string.IsNullOrEmpty(destName)) UpdateRecentDriveLabel(_txtDriveFolder.Text.Trim(), destName);
                    UpdateDriveModeUi();
                });
            });
        }

        private void UpdateDriveOriginHeader()
        {
            if (_lblDriveOriginHeader == null) return;
            if (string.IsNullOrEmpty(_driveOriginRemoteSpec) && !_driveOriginIsLocal)
            {
                _lblDriveOriginHeader.Text = "ORIGEM · " + ToolManager.GetCloudShortName(_selectedCloud).ToUpperInvariant() + " OU PASTA";
                _lblDriveOriginHeader.ForeColor = BrandTheme.MutedForeground;
                return;
            }

            List<string> parts = new List<string>();
            parts.Add("ORIGEM");
            if (!string.IsNullOrEmpty(_driveOriginName))
            {
                string shortName = _driveOriginName.Length > 32 ? (_driveOriginName.Substring(0, 29) + "...") : _driveOriginName;
                parts.Add(shortName.ToUpperInvariant());
            }
            else
            {
                parts.Add(_driveOriginIsLocal ? "PASTA LOCAL" : ToolManager.GetCloudDisplayName(_driveOriginProvider).ToUpperInvariant());
            }

            if (_driveOriginFileCount >= 0 && _driveOriginBytes >= 0)
            {
                string filesLabel = _driveOriginFileCount == 1
                    ? "1 ARQUIVO"
                    : string.Format(CultureInfo.InvariantCulture, "{0:N0} ARQUIVOS", _driveOriginFileCount);
                parts.Add(filesLabel);
                parts.Add(ToolManager.FormatBytesReadable(_driveOriginBytes).ToUpperInvariant());
                _lblDriveOriginHeader.ForeColor = BrandTheme.Foreground;
            }
            else if (_driveOriginSizing)
            {
                parts.Add("CALCULANDO...");
                _lblDriveOriginHeader.ForeColor = BrandTheme.MutedForeground;
            }
            else
            {
                _lblDriveOriginHeader.ForeColor = BrandTheme.MutedForeground;
            }

            _lblDriveOriginHeader.Text = string.Join(" · ", parts.ToArray());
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

        private void SelectDriveFolderMode(bool keepFolder)
        {
            _driveKeepFolder = keepFolder;
            _chipDriveKeepFolder.IsActive = keepFolder;
            _chipDriveFilesOnly.IsActive = !keepFolder;
        }

        private void RecomputeDriveTransferFlags()
        {
            bool destIsDrive = !string.IsNullOrEmpty(_driveDestRemoteSpec);
            bool prevD2D = _driveToDriveMode;
            _driveToDriveMode = destIsDrive && !_driveOriginIsLocal;
            _drivePcToDriveMode = destIsDrive && _driveOriginIsLocal;

            if (_driveToDriveMode && !prevD2D && _driveTransfers > 4)
            {
                SelectDriveTransfers(4);
            }
        }

        private void SyncDriveModeFromDestination()
        {
            if (_txtDriveFolder == null) return;
            string destText = _txtDriveFolder.Text.Trim();
            CloudProvider destProv;
            string destSpec, destId, destDispName, destUnsupported;
            bool destIsFile;
            bool isCloudDest = ToolManager.TryParseCloudTarget(_selectedCloud, destText, false,
                out destProv, out destSpec, out destId, out destDispName, out destIsFile, out destUnsupported);

            if (!isCloudDest && !string.IsNullOrWhiteSpace(destText) && ToolManager.IsLocalWindowsPath(destText))
            {
                _lastLocalDriveFolder = destText;
            }

            if (isCloudDest)
            {
                if (!string.Equals(_driveDestRemoteSpec, destSpec, StringComparison.Ordinal))
                {
                    _driveDestProvider = destProv;
                    _driveDestRemoteSpec = destSpec;
                    _driveDestId = destId;
                    _driveDestName = destDispName;
                    _driveDestProbeGen++;
                    if (destProv == CloudProvider.GoogleDrive && !destIsFile && ToolManager.IsRcloneCloudConnected(CloudProvider.GoogleDrive))
                    {
                        _driveDestDebounce.Stop();
                        _driveDestDebounce.Start();
                    }
                }
            }
            else
            {
                _driveDestProvider = _selectedCloud;
                _driveDestRemoteSpec = "";
                _driveDestId = "";
                _driveDestName = "";
                _driveDestProbeGen++;
                if (_driveDestDebounce != null) _driveDestDebounce.Stop();
            }

            RecomputeDriveTransferFlags();
            UpdateDriveModeUi();
        }

        private void UpdateDriveModeUi()
        {
            if (_lblDriveModeBadge == null) return;
            if (_activeTab == ActiveTab.Drive) RefreshGuide();

            CloudProvider activeSrcProv = string.IsNullOrEmpty(_driveOriginRemoteSpec) ? _selectedCloud : _driveOriginProvider;
            string srcCloudName = ToolManager.GetCloudDisplayName(activeSrcProv);
            string srcCloudShort = ToolManager.GetCloudShortName(activeSrcProv);
            bool destIsDrive = (_driveToDriveMode || _drivePcToDriveMode);
            if (destIsDrive)
            {
                string dstCloudShort = ToolManager.GetCloudShortName(_driveDestProvider);
                string dstCloudName = ToolManager.GetCloudDisplayName(_driveDestProvider);
                string destLabel = string.IsNullOrEmpty(_driveDestName)
                    ? dstCloudName.ToUpperInvariant()
                    : (_driveDestName.Length > 28 ? (_driveDestName.Substring(0, 25) + "...") : _driveDestName).ToUpperInvariant();
                _lblDriveDestHeader.Text = "DESTINO · " + destLabel;
                _lblDriveDestHeader.ForeColor = string.IsNullOrEmpty(_driveDestName) ? BrandTheme.MutedForeground : BrandTheme.Foreground;
                _lblDriveDestHeader.IconColor = BrandTheme.Accent;
                _lblDriveDestHeader.Invalidate();

                _lblDriveModeBadge.Text = _drivePcToDriveMode
                    ? ("● PC → " + dstCloudShort)
                    : ("● " + srcCloudShort + " → " + dstCloudShort);
                _lblDriveModeBadge.ForeColor = BrandTheme.Accent;
                _lblDriveTransfersHeader.Text = _driveToDriveMode ? "CONEXÕES · MÁX. 4X" : "CONEXÕES";
                if (!_isBusy)
                {
                    _btnDriveDownload.Text = _drivePcToDriveMode
                        ? ("ENVIAR PARA " + dstCloudName.ToUpperInvariant())
                        : "COPIAR ENTRE NUVENS";
                }
            }
            else
            {
                string rawFolder = _txtDriveFolder != null ? _txtDriveFolder.Text.Trim() : "";
                string localName = GetShortLocalFolderName(rawFolder);
                _lblDriveDestHeader.Text = string.IsNullOrEmpty(localName)
                    ? "DESTINO · PASTA OU NUVEM"
                    : ("DESTINO · " + localName.ToUpperInvariant());
                _lblDriveDestHeader.ForeColor = BrandTheme.MutedForeground;
                _lblDriveDestHeader.IconColor = BrandTheme.Foreground;
                _lblDriveDestHeader.Invalidate();

                if (_driveOriginIsLocal)
                {
                    _lblDriveModeBadge.Text = "⚠ Informe destino na nuvem";
                    _lblDriveModeBadge.ForeColor = BrandTheme.ErrorText;
                }
                else
                {
                    long freeDisk = _driveOriginBytes >= 0 ? ToolManager.GetAvailableDiskSpace(rawFolder) : -1;
                    if (freeDisk >= 0 && _driveOriginBytes > freeDisk)
                    {
                        _lblDriveModeBadge.Text = "⚠ Sem espaço · Livre: " + ToolManager.FormatBytesReadable(freeDisk);
                        _lblDriveModeBadge.ForeColor = BrandTheme.ErrorText;
                    }
                    else if (freeDisk >= 0)
                    {
                        _lblDriveModeBadge.Text = "● PC · Livre: " + ToolManager.FormatBytesReadable(freeDisk);
                        _lblDriveModeBadge.ForeColor = BrandTheme.MutedForeground;
                    }
                    else
                    {
                        _lblDriveModeBadge.Text = "● Este PC";
                        _lblDriveModeBadge.ForeColor = BrandTheme.MutedForeground;
                    }
                }

                _lblDriveTransfersHeader.Text = "CONEXÕES";
                if (!_isBusy)
                {
                    _btnDriveDownload.Text = _driveOriginIsLocal ? "SELECIONE UM DESTINO NA NUVEM" : "COPIAR DO " + srcCloudName.ToUpperInvariant();
                }
            }

            if (!_isBusy)
            {
                _chipDriveT8.Enabled = !_driveToDriveMode;
                _chipDriveT12.Enabled = !_driveToDriveMode;
                _txtDriveBwLimit.Enabled = !_driveToDriveMode;
            }

            if (_tip != null)
            {
                _tip.SetToolTip(_chipDriveT2, _driveToDriveMode
                    ? "2 cópias simultâneas — ideal para pastas com milhares de arquivos pequenos (evita rate limit da API)"
                    : "2 transferências simultâneas — recomendado para conexões lentas ou uso leve");
                _tip.SetToolTip(_chipDriveT4, _driveToDriveMode
                    ? "4 cópias simultâneas — recomendado para Nuvem → Nuvem (boa velocidade sem disparar freio da API)"
                    : "4 transferências simultâneas — padrão equilibrado para download e upload");
                _tip.SetToolTip(_chipDriveT8, _driveToDriveMode
                    ? "Desativado em Nuvem → Nuvem: acima de 4x as APIs aplicam limite de requisições (403/429) e a cópia fica mais lenta"
                    : "8 transferências simultâneas — aproveita fibra rápida; usa mais disco e API");
                _tip.SetToolTip(_chipDriveT12, _driveToDriveMode
                    ? "Desativado em Nuvem → Nuvem: 12x dispara bloqueio temporário (rate limit) na API da nuvem"
                    : "12 transferências simultâneas — atenção: útil só em lotes de arquivos pequenos; em excesso a nuvem reduz a velocidade");
                _tip.SetToolTip(_btnOpenDriveFolder, destIsDrive
                    ? ("Abrir pasta de destino no " + ToolManager.GetCloudDisplayName(_driveDestProvider) + " (navegador)")
                    : "Abrir pasta de destino no Explorer");
            }
        }

        private static string GetShortLocalFolderName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                string trimmed = path.Trim().TrimEnd('\\', '/');
                if (trimmed.Length <= 3 && trimmed.EndsWith(":")) return trimmed + "\\";
                string leaf = Path.GetFileName(trimmed);
                if (string.IsNullOrEmpty(leaf)) return trimmed;
                return leaf.Length > 28 ? (leaf.Substring(0, 25) + "...") : leaf;
            }
            catch { return ""; }
        }

        private void HandleRcloneLine(string line)
        {
            RunOnUi(delegate
            {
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
                    return;
                }
                if (line.IndexOf("0 B / 0 B,", StringComparison.OrdinalIgnoreCase) >= 0) return;
                AppendLog(line);
            });
        }

        private void SetDriveBusy(bool busy)
        {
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
        }
    }
}
