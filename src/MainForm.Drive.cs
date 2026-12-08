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
            _panelDrive.Controls.Add(CreateSectionLabel("NUVEM", 0, y, contentW));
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
                    _btnDriveDownload.Text = "COPIAR DO " + srcCloudName.ToUpperInvariant();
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

        private void UpdateDriveAccountUi()
        {
            if (_lblDriveAccountStatus == null) return;
            bool connected = ToolManager.IsRcloneCloudConnected(_selectedCloud);
            string cloudName = ToolManager.GetCloudDisplayName(_selectedCloud);
            string cloudShort = ToolManager.GetCloudShortName(_selectedCloud);

            if (connected)
            {
                if (_selectedCloud == CloudProvider.GoogleDrive)
                {
                    bool ro = ToolManager.IsRcloneDriveReadOnly();
                    if (!string.IsNullOrEmpty(_connectedDriveEmail))
                    {
                        _lblDriveAccountStatus.Text = ro
                            ? ("● " + _connectedDriveEmail + " (somente leitura)")
                            : ("● " + _connectedDriveEmail);
                    }
                    else
                    {
                        _lblDriveAccountStatus.Text = ro
                            ? "● Conta Google conectada (somente leitura)"
                            : "● Conta Google conectada";
                    }
                }
                else
                {
                    _lblDriveAccountStatus.Text = "● " + cloudName + " conectado";
                }
                _lblDriveAccountStatus.ForeColor = BrandTheme.Success;
                _btnDriveConnect.Text = "Trocar conta";
                _btnDriveConnect.IsActive = false;
                _btnDriveDisconnect.Visible = true;
                _btnDriveConnect.Left = _btnDriveDisconnect.Left - _btnDriveConnect.Width - S(8);
            }
            else
            {
                if (_selectedCloud == CloudProvider.GoogleDrive) _connectedDriveEmail = "";
                _lblDriveAccountStatus.Text = "○ Conecte sua conta " + cloudShort + " (1x) para copiar pastas";
                _lblDriveAccountStatus.ForeColor = BrandTheme.MutedForeground;
                _btnDriveConnect.Text = "Conectar " + (_selectedCloud == CloudProvider.GoogleDrive ? "Google" : cloudShort);
                _btnDriveConnect.IsActive = true;
                _btnDriveDisconnect.Visible = false;
                _btnDriveConnect.Left = _panelDrive.Width - _btnDriveConnect.Width;
            }
            _lblDriveAccountStatus.Width = Math.Max(S(120), _btnDriveConnect.Left - S(8));

            if (_tip != null)
            {
                string connTip = _selectedCloud == CloudProvider.Zoho
                    ? "Autorizar conta Zoho WorkDrive (.com) via navegador (1x).\nObs.: dá acesso às pastas da sua conta e compartilhadas com você; links externos públicos (zohoexternal.com) continuam exigindo navegador."
                    : ("Autorizar conta " + cloudName + " via navegador (1x para baixar, enviar ou copiar entre nuvens)");
                _tip.SetToolTip(_btnDriveConnect, connTip);
                _tip.SetToolTip(_btnDriveDisconnect, "Desconectar apenas " + cloudName + " (mantém as outras nuvens conectadas)");
            }
        }

        private void RefreshDriveEmailAsync()
        {
            if (!ToolManager.IsRcloneDriveConnected()) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string email = ToolManager.FetchConnectedDriveEmail();
                if (string.IsNullOrEmpty(email)) return;
                RunOnUi(delegate
                {
                    if (ToolManager.IsRcloneDriveConnected() && _connectedDriveEmail != email)
                    {
                        _connectedDriveEmail = email;
                        SaveConfig();
                        UpdateDriveAccountUi();
                    }
                });
            });
        }

        private void ShowDriveError(string msg)
        {
            _txtDriveUrl.HasError = true;
            _lblDriveError.Text = msg;
            _lblDriveError.Visible = true;
            _txtDriveUrl.Inner.Focus();
        }

        private void ClearDriveError()
        {
            _txtDriveUrl.HasError = false;
            if (_lblDriveError != null) _lblDriveError.Visible = false;
        }

        private void ConnectCloud(CloudProvider provider, Action onConnected)
        {
            if (_isBusy) return;
            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { ConnectCloud(provider, onConnected); })) return;

            CancelDriveBackgroundProbe();
            string rcloneExe = ToolManager.GetRclonePath();
            if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
            string args = ToolManager.BuildRcloneConnectArgs(provider);
            string cloudName = ToolManager.GetCloudDisplayName(provider);

            BeginBusyState("CONECTANDO", true, true);
            SetStatus("Abrindo navegador para autorizar " + cloudName + "...", false);
            AppendLog("> rclone " + args);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = -1;
                string lastErr = "";
                bool port53682Blocked = false;
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line)
                        {
                            if (line.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0) return;
                            RunOnUi(delegate { AppendLog(line); });
                        },
                        delegate(string line)
                        {
                            if (line.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0) return;
                            if (!string.IsNullOrWhiteSpace(line)) lastErr = line.Trim();
                            if (line.IndexOf("53682", StringComparison.OrdinalIgnoreCase) >= 0
                                && (line.IndexOf("bind:", StringComparison.OrdinalIgnoreCase) >= 0
                                    || line.IndexOf("auth webserver", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                port53682Blocked = true;
                            }
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex) { lastErr = ex.Message; }

                RunOnUi(delegate
                {
                    EndBusyState();
                    UpdateDriveAccountUi();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Autorização " + cloudName + " cancelada.", false);
                    }
                    else if (exitCode == 0 && ToolManager.IsRcloneCloudConnected(provider))
                    {
                        if (provider == CloudProvider.GoogleDrive) _connectedDriveEmail = "";
                        _progressBar.Value = 100;
                        _header.SetBadge("CONECTADO", BrandTheme.Success);
                        SetStatus("Conta " + cloudName + " conectada com sucesso!", false);
                        if (provider == CloudProvider.GoogleDrive) RefreshDriveEmailAsync();
                        if (!string.IsNullOrEmpty(_driveOriginRemoteSpec)) TriggerOriginAutoProbe();
                        if (!string.IsNullOrEmpty(_driveDestRemoteSpec)) TriggerDestAutoProbe();
                        if (onConnected != null) onConnected();
                    }
                    else if (port53682Blocked)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PORTA", BrandTheme.Accent);
                        SetStatus("Porta 53682 reservada pelo Windows (Hyper-V/WSL).", true);
                        PromptReleaseRclonePort(provider, onConnected);
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastErr) ? ("Não foi possível conectar ao " + cloudName + ". Clique em >_ para ver o log.") : lastErr, true);
                    }
                });
            });
        }

        private void PromptReleaseRclonePort(CloudProvider provider, Action onConnected)
        {
            using (PortBlockedPromptForm dlg = new PortBlockedPromptForm())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

            string cloudName = ToolManager.GetCloudDisplayName(provider);
            SetStatus("Reiniciando serviço WinNAT (aguardando permissão de Administrador)...", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                string err = "";
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/C net stop winnat & net start winnat");
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.WaitForExit();
                            ok = (p.ExitCode == 0);
                        }
                    }
                }
                catch (Exception ex) { err = ex.Message; }

                RunOnUi(delegate
                {
                    if (_isBusy || ToolManager.IsRcloneCloudConnected(provider)) return;
                    if (ok)
                    {
                        AppendLog("> WinNAT reiniciado com sucesso. Retomando login " + cloudName + "...");
                        ConnectCloud(provider, onConnected);
                    }
                    else
                    {
                        SetStatus(string.IsNullOrEmpty(err)
                            ? "Não foi possível reiniciar o WinNAT. Tente abrir o PowerShell como Administrador e rodar: net stop winnat; net start winnat"
                            : ("Permissão cancelada ou erro ao liberar porta: " + err), true);
                    }
                });
            });
        }

        private bool TryPrepareDriveJob(bool forVerify, Action retryAction, out RcloneJobOptions job, out string cachedName)
        {
            job = null;
            cachedName = "";

            string srcRaw = _txtDriveUrl.Text.Trim();
            string dstRaw = _txtDriveFolder.Text.Trim();

            CloudProvider srcProv = _selectedCloud;
            string srcSpec = "", srcId = "", srcDispName = "", srcUnsupported = "";
            bool srcIsFile = false;
            bool srcIsLocal = !string.IsNullOrEmpty(srcRaw) && Directory.Exists(srcRaw);
            bool srcIsCloud = !srcIsLocal && ToolManager.TryParseCloudTarget(_selectedCloud, srcRaw, true,
                out srcProv, out srcSpec, out srcId, out srcDispName, out srcIsFile, out srcUnsupported);

            if (!srcIsCloud && !srcIsLocal)
            {
                ShowDriveError(!string.IsNullOrEmpty(srcUnsupported)
                    ? srcUnsupported
                    : ("Informe um link/caminho válido do " + ToolManager.GetCloudDisplayName(_selectedCloud) + " ou escolha uma pasta local na Origem."));
                return false;
            }
            if (forVerify && srcIsFile)
            {
                SetStatus("A verificação de integridade (rclone check) funciona para pastas completas.", true);
                return false;
            }

            CloudProvider dstProv = _selectedCloud;
            string dstSpec = "", dstId = "", dstDispName = "", dstUnsupported = "";
            bool dstIsFile = false;
            bool dstIsCloud = ToolManager.TryParseCloudTarget(_selectedCloud, dstRaw, false,
                out dstProv, out dstSpec, out dstId, out dstDispName, out dstIsFile, out dstUnsupported);

            if (!string.IsNullOrEmpty(dstUnsupported))
            {
                _txtDriveFolder.HasError = true;
                SetStatus(dstUnsupported, true);
                _txtDriveFolder.Inner.Focus();
                return false;
            }

            RcloneTransferMode mode;
            if (srcIsLocal && dstIsCloud)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino na nuvem precisa ser uma pasta (não um arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                mode = RcloneTransferMode.PcToDrive;
            }
            else if (srcIsLocal && !dstIsCloud)
            {
                _txtDriveFolder.HasError = true;
                SetStatus("Para enviar uma pasta local (PC → Nuvem), informe um link de pasta ou prefixo (ex: onedrive:Pasta, zoho:Pasta) no Destino.", true);
                _txtDriveFolder.Inner.Focus();
                return false;
            }
            else if (srcIsCloud && dstIsCloud)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino na nuvem precisa ser uma pasta (não um arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                if (string.Equals(srcSpec, dstSpec, StringComparison.OrdinalIgnoreCase))
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("A pasta de destino precisa ser diferente da pasta de origem.", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                mode = RcloneTransferMode.DriveToDrive;
            }
            else
            {
                if (string.IsNullOrEmpty(dstRaw))
                {
                    SetStatus("Escolha uma pasta de destino no PC ou informe um destino na nuvem.", true);
                    return false;
                }
                if (!forVerify)
                {
                    try { if (!Directory.Exists(dstRaw)) Directory.CreateDirectory(dstRaw); }
                    catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return false; }
                }
                else if (!Directory.Exists(dstRaw))
                {
                    SetStatus("A pasta local de destino ainda não existe para verificar.", true);
                    return false;
                }
                mode = RcloneTransferMode.DriveToPc;
            }

            if (!EnsureToolsReadyOrPrompt(false, false, true, retryAction)) return false;

            if (srcIsCloud && !ToolManager.IsRcloneCloudConnected(srcProv))
            {
                SelectCloudProvider(srcProv, false);
                ConnectCloud(srcProv, retryAction);
                return false;
            }
            if (dstIsCloud && !ToolManager.IsRcloneCloudConnected(dstProv))
            {
                SelectCloudProvider(dstProv, false);
                ConnectCloud(dstProv, retryAction);
                return false;
            }

            bool needsGdriveWrite = !forVerify && dstIsCloud && dstProv == CloudProvider.GoogleDrive;
            if (needsGdriveWrite && ToolManager.IsRcloneDriveReadOnly())
            {
                ToolManager.DisconnectRcloneCloud(CloudProvider.GoogleDrive);
                UpdateDriveAccountUi();
                SetStatus("Reconectando conta Google com permissão para gravar na pasta de destino...", false);
                ConnectCloud(CloudProvider.GoogleDrive, retryAction);
                return false;
            }

            CancelDriveBackgroundProbe();
            SaveConfig();

            string srcLabelForHist = srcIsLocal
                ? GetShortLocalFolderName(srcRaw)
                : (!string.IsNullOrEmpty(_driveOriginName) && string.Equals(_driveOriginRemoteSpec, srcSpec, StringComparison.Ordinal) ? _driveOriginName : srcDispName);
            string dstLabelForHist = dstIsCloud
                ? (!string.IsNullOrEmpty(_driveDestName) && string.Equals(_driveDestRemoteSpec, dstSpec, StringComparison.Ordinal) ? _driveDestName : dstDispName)
                : GetShortLocalFolderName(dstRaw);
            RecordDriveHistory(srcIsCloud, srcProv, srcRaw, srcLabelForHist, dstIsCloud, dstProv, dstRaw, dstLabelForHist);

            job = new RcloneJobOptions();
            job.Mode = mode;
            job.SourceProvider = srcProv;
            job.DestinationProvider = dstProv;
            job.SourceDriveId = srcId;
            job.SourceRemoteSpec = srcSpec;
            job.SourceLocalPath = srcIsLocal ? srcRaw : "";
            job.IsSingleFile = srcIsFile;
            job.DestinationFolder = dstIsCloud ? "" : dstRaw;
            job.DestinationDriveId = dstId;
            job.DestinationRemoteSpec = dstSpec;
            job.Transfers = _driveTransfers;
            job.BwLimit = (mode == RcloneTransferMode.DriveToDrive) ? "" : _txtDriveBwLimit.Text.Trim();

            if (srcIsLocal) cachedName = GetShortLocalFolderName(srcRaw);
            else if (string.Equals(_driveOriginRemoteSpec, srcSpec, StringComparison.Ordinal) && !string.IsNullOrEmpty(_driveOriginName)) cachedName = _driveOriginName;
            else cachedName = srcDispName;
            return true;
        }

        private string ResolveDriveSubfolderName(RcloneJobOptions job, string cachedName, bool keepFolder)
        {
            if (!keepFolder || job.IsSingleFile) return "";
            string rawName = cachedName;
            if (string.IsNullOrEmpty(rawName))
            {
                if (job.Mode == RcloneTransferMode.PcToDrive)
                {
                    rawName = GetShortLocalFolderName(job.SourceLocalPath);
                }
                else if (job.SourceProvider == CloudProvider.GoogleDrive)
                {
                    rawName = ToolManager.FetchGoogleDriveItemName(job.SourceDriveId);
                }
            }
            string safe = ToolManager.SanitizeFolderName(rawName);
            if (string.IsNullOrEmpty(safe) && !string.IsNullOrEmpty(job.SourceDriveId))
            {
                safe = ToolManager.GetCloudShortName(job.SourceProvider) + "_" + job.SourceDriveId.Substring(0, Math.Min(8, job.SourceDriveId.Length));
            }
            return safe;
        }

        private void StartDriveDownload()
        {
            if (_isBusy) return;
            RcloneJobOptions job;
            string cachedName;
            if (!TryPrepareDriveJob(false, delegate { StartDriveDownload(); }, out job, out cachedName)) return;

            bool keepFolder = _driveKeepFolder;
            string rcloneExe = ToolManager.GetRclonePath();
            string badgeText = (job.Mode == RcloneTransferMode.PcToDrive) ? "ENVIANDO" : "COPIANDO";
            string srcCloudName = ToolManager.GetCloudDisplayName(job.SourceProvider);
            string dstCloudName = ToolManager.GetCloudDisplayName(job.DestinationProvider);

            BeginBusyState(badgeText, true, true);
            SetStatus(job.Mode == RcloneTransferMode.DriveToDrive
                ? ("Preparando cópia entre nuvens (" + ToolManager.GetCloudShortName(job.SourceProvider) + " → " + ToolManager.GetCloudShortName(job.DestinationProvider) + ")...")
                : (job.Mode == RcloneTransferMode.PcToDrive
                    ? ("Preparando envio da pasta para " + dstCloudName + "...")
                    : (job.IsSingleFile ? ("Copiando arquivo do " + srcCloudName + "...") : ("Preparando cópia da pasta do " + srcCloudName + "..."))), false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                if (!job.IsSingleFile && keepFolder && !_cancelRequested)
                {
                    job.SubfolderName = ResolveDriveSubfolderName(job, cachedName, true);
                    if (!string.IsNullOrEmpty(job.SubfolderName))
                    {
                        RunOnUi(delegate
                        {
                            string verb = (job.Mode == RcloneTransferMode.PcToDrive) ? "Enviando" : "Copiando";
                            SetStatus(verb + " pasta \"" + job.SubfolderName + "\"...", false);
                        });
                    }
                }

                string args = ToolManager.BuildRcloneCopyArgs(job);
                RunOnUi(delegate { AppendLog("> rclone " + args); });

                int exitCode = -1;
                string lastError = "";
                List<string> failedItems = new List<string>();
                Regex rxCopyErr = new Regex(@"ERROR\s*:\s*(.+?):\s*(.+)$", RegexOptions.IgnoreCase);
                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { HandleRcloneLine(line); },
                        delegate(string line)
                        {
                            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                lastError = line.Trim();
                                Match mErr = rxCopyErr.Match(line);
                                if (mErr.Success)
                                {
                                    string item = mErr.Groups[1].Value.Trim();
                                    string reason = mErr.Groups[2].Value.Trim();
                                    string entry = item + " — " + reason;
                                    if (!failedItems.Contains(entry)) failedItems.Add(entry);
                                }
                            }
                            HandleRcloneLine(line);
                        });
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PAUSADO", BrandTheme.MutedForeground);
                        AppendLog("⏸ Interrompido após " + elapsedStr + ".");
                        SetStatus("Transferência interrompida após " + elapsedStr + ". Clique novamente para retomar.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(job.Mode == RcloneTransferMode.PcToDrive
                            ? ("Envio para " + dstCloudName + " concluído em " + elapsedStr + "!")
                            : ("Cópia do " + srcCloudName + " concluída em " + elapsedStr + "!"), false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        if (failedItems.Count > 0)
                        {
                            AppendLog("");
                            AppendLog(string.Format("--- RESUMO DOS ERROS ({0} {1} · {2}) ---",
                                failedItems.Count, failedItems.Count == 1 ? "arquivo" : "arquivos", elapsedStr));
                            foreach (string f in failedItems) AppendLog("  ✕ " + f);
                        }
                        else
                        {
                            AppendLog("✕ Encerrado com erro após " + elapsedStr + ".");
                        }
                        SetStatus(TranslateRcloneError(lastError, job.Mode == RcloneTransferMode.PcToDrive ? dstCloudName : srcCloudName, failedItems.Count), true);
                    }
                });
            });
        }

        private void StartDriveVerify()
        {
            if (_isBusy) return;
            RcloneJobOptions job;
            string cachedName;
            if (!TryPrepareDriveJob(true, delegate { StartDriveVerify(); }, out job, out cachedName)) return;

            bool keepFolder = _driveKeepFolder;
            string rcloneExe = ToolManager.GetRclonePath();

            BeginBusyState("VERIFICANDO", true, true);
            SetStatus("Verificando integridade (MD5 e tamanho) entre origem e destino...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                if (keepFolder && !_cancelRequested)
                {
                    job.SubfolderName = ResolveDriveSubfolderName(job, cachedName, true);
                }

                string args = ToolManager.BuildRcloneCheckArgs(job);
                RunOnUi(delegate { AppendLog("> rclone " + args); });

                int exitCode = -1;
                int matchingFiles = 0;
                List<string> missingFiles = new List<string>();
                List<string> differFiles = new List<string>();
                string lastError = "";
                Regex rxMatching = new Regex(@"(\d+)\s+matching files", RegexOptions.IgnoreCase);
                Regex rxMissing = new Regex(@"ERROR\s*:\s*(.+?):\s*file not in\b", RegexOptions.IgnoreCase);
                Regex rxDiffer = new Regex(@"ERROR\s*:\s*(.+?):\s*(sizes differ|md5 differ|hashes differ|corrupted)", RegexOptions.IgnoreCase);

                try
                {
                    exitCode = RunToolProcess(rcloneExe, args,
                        delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                        delegate(string line)
                        {
                            Match mm = rxMatching.Match(line);
                            if (mm.Success)
                            {
                                int n;
                                if (int.TryParse(mm.Groups[1].Value, out n)) matchingFiles = n;
                            }
                            Match mMiss = rxMissing.Match(line);
                            if (mMiss.Success)
                            {
                                missingFiles.Add(mMiss.Groups[1].Value.Trim());
                            }
                            else
                            {
                                Match mDiff = rxDiffer.Match(line);
                                if (mDiff.Success) differFiles.Add(mDiff.Groups[1].Value.Trim());
                            }
                            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0) lastError = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                    RunOnUi(delegate { AppendLog("ERRO: " + ex.Message); });
                }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Verificação de integridade cancelada após " + elapsedStr + ".", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        string okMsg = matchingFiles > 0
                            ? string.Format("Tudo certo! Todos os {0} arquivos conferem 100% ({1}).", matchingFiles, elapsedStr)
                            : ("Tudo certo! Origem e destino conferem 100% (" + elapsedStr + ").");
                        AppendLog("");
                        AppendLog("--- RESUMO DA VERIFICAÇÃO ---");
                        AppendLog("✓ " + okMsg);
                        SetStatus(okMsg, false);
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("AVISO", BrandTheme.Accent);

                        int totalIssues = missingFiles.Count + differFiles.Count;
                        if (totalIssues > 0)
                        {
                            AppendLog("");
                            AppendLog("--- RESUMO DA VERIFICAÇÃO (" + elapsedStr + ") ---");
                            AppendLog(string.Format("✓ Arquivos já corretos: {0}", matchingFiles));
                            if (missingFiles.Count > 0)
                            {
                                AppendLog(string.Format("✕ Faltando no destino ({0}):", missingFiles.Count));
                                foreach (string f in missingFiles) AppendLog("  • " + f);
                            }
                            if (differFiles.Count > 0)
                            {
                                AppendLog(string.Format("⚠ Diferentes ou incompletos ({0}):", differFiles.Count));
                                foreach (string f in differFiles) AppendLog("  • " + f);
                            }
                            AppendLog("Dica: clique no botão principal para copiar apenas o que faltou ou corrigir divergências.");

                            string statusSummary = BuildHumanVerifySummary(matchingFiles, missingFiles, differFiles);
                            SetStatus(statusSummary, true);
                        }
                        else
                        {
                            string cloudLabel = ToolManager.GetCloudDisplayName(job.Mode == RcloneTransferMode.PcToDrive ? job.DestinationProvider : job.SourceProvider);
                            SetStatus(TranslateRcloneError(lastError, cloudLabel, 0), true);
                        }
                    }
                });
            });
        }

        private static string BuildHumanVerifySummary(int matching, List<string> missing, List<string> differ)
        {
            string okPart = matching > 0 ? string.Format("{0} OK · ", matching) : "";
            if (missing.Count == 1 && differ.Count == 0)
            {
                string shortName = Path.GetFileName(missing[0].Replace('/', '\\'));
                if (shortName.Length > 34) shortName = shortName.Substring(0, 31) + "...";
                return string.Format("{0}falta 1 arquivo (\"{1}\"). Clique em Copiar para completar.", okPart, shortName);
            }
            if (missing.Count > 1 && differ.Count == 0)
            {
                return string.Format("{0}faltam {1} arquivos (veja em >_). Clique em Copiar para completar.", okPart, missing.Count);
            }
            if (missing.Count == 0 && differ.Count == 1)
            {
                string shortName = Path.GetFileName(differ[0].Replace('/', '\\'));
                if (shortName.Length > 34) shortName = shortName.Substring(0, 31) + "...";
                return string.Format("{0}1 arquivo diferente/incompleto (\"{1}\"). Clique em Copiar para corrigir.", okPart, shortName);
            }
            return string.Format("{0}{1} faltando e {2} diferentes (veja a lista em >_).", okPart, missing.Count, differ.Count);
        }

        private static string TranslateRcloneError(string rawErr, string cloudName, int failedCount)
        {
            string cloud = string.IsNullOrEmpty(cloudName) ? "a nuvem" : cloudName;
            if (string.IsNullOrWhiteSpace(rawErr))
            {
                return "Ocorreu um erro na operação com " + cloud + ". Clique em >_ para ver os detalhes.";
            }
            string low = rawErr.ToLowerInvariant();
            if (low.IndexOf("cannotcopyfile") >= 0 || low.IndexOf("cannot be copied by the user") >= 0)
            {
                if (failedCount > 0)
                {
                    return string.Format("O dono bloqueou a cópia de {0} {1} no {2} (403). Veja a lista em >_.",
                        failedCount, failedCount == 1 ? "arquivo" : "arquivos", cloud);
                }
                return "O dono bloqueou a cópia/download desses arquivos no " + cloud + " (403 cannotCopyFile). Veja em >_.";
            }
            if (low.IndexOf("ratelimitexceeded") >= 0 || low.IndexOf("userratelimitexceeded") >= 0 || low.IndexOf("429") >= 0 || low.IndexOf("f7008") >= 0)
            {
                return cloud + " limitou a velocidade temporariamente. Reduza Conexões para 2x e tente de novo.";
            }
            if (low.IndexOf("storagequotaexceeded") >= 0 || low.IndexOf("quota") >= 0)
            {
                return "Sem espaço suficiente na sua conta " + cloud + " de destino.";
            }
            if (low.IndexOf("invalid_grant") >= 0 || low.IndexOf("token expired") >= 0 || low.IndexOf("couldn't fetch token") >= 0)
            {
                return "Sua conexão com " + cloud + " expirou. Clique em 'Trocar conta' para reconectar.";
            }
            if (low.IndexOf("not found") >= 0 || low.IndexOf("404") >= 0 || low.IndexOf("directory not found") >= 0)
            {
                return "Pasta não encontrada ou sem acesso em " + cloud + ". Confira o link/caminho e a opção 'No destino'.";
            }
            if (low.IndexOf("403") >= 0 || low.IndexOf("forbidden") >= 0 || low.IndexOf("permission") >= 0)
            {
                return "Sem permissão para ler ou gravar nessa pasta em " + cloud + ".";
            }
            return "Erro na operação com " + cloud + ". Clique em >_ para ver os detalhes.";
        }

        private static string GetDriveHistoryPath()
        {
            return Path.Combine(ToolManager.AppDataDir, "drive_recent.txt");
        }

        private void LoadDriveHistory()
        {
            _driveRecentLinks.Clear();
            _driveLastPairSrcLabel = "";
            _driveLastPairSrc = "";
            _driveLastPairDstLabel = "";
            _driveLastPairDst = "";
            try
            {
                string path = GetDriveHistoryPath();
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length >= 5 && parts[0] == "#PAIR")
                    {
                        _driveLastPairSrcLabel = parts[1];
                        _driveLastPairSrc = parts[2];
                        _driveLastPairDstLabel = parts[3];
                        _driveLastPairDst = parts[4];
                    }
                    else if (parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2]))
                    {
                        RecentDriveEntry e = new RecentDriveEntry();
                        e.Label = parts[0];
                        e.Cloud = parts[1];
                        e.Url = parts[2];
                        _driveRecentLinks.Add(e);
                    }
                }
            }
            catch { }
        }

        private void SaveDriveHistory()
        {
            try
            {
                if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(_driveLastPairSrc) && !string.IsNullOrWhiteSpace(_driveLastPairDst))
                {
                    sb.AppendLine("#PAIR\t" + CleanTab(_driveLastPairSrcLabel) + "\t" + CleanTab(_driveLastPairSrc)
                        + "\t" + CleanTab(_driveLastPairDstLabel) + "\t" + CleanTab(_driveLastPairDst));
                }
                int limit = Math.Min(12, _driveRecentLinks.Count);
                for (int i = 0; i < limit; i++)
                {
                    RecentDriveEntry e = _driveRecentLinks[i];
                    sb.AppendLine(CleanTab(e.Label) + "\t" + CleanTab(e.Cloud) + "\t" + CleanTab(e.Url));
                }
                File.WriteAllText(GetDriveHistoryPath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string CleanTab(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private void AddOrPromoteRecentDriveLink(CloudProvider provider, string url, string label)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            string cleanUrl = url.Trim();
            string cleanLabel = string.IsNullOrWhiteSpace(label) ? cleanUrl : label.Trim();
            string cloudTag = ToolManager.GetCloudShortName(provider);

            for (int i = _driveRecentLinks.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_driveRecentLinks[i].Url, cleanUrl, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(label) && !string.IsNullOrWhiteSpace(_driveRecentLinks[i].Label))
                    {
                        cleanLabel = _driveRecentLinks[i].Label;
                    }
                    _driveRecentLinks.RemoveAt(i);
                }
            }

            RecentDriveEntry entry = new RecentDriveEntry();
            entry.Label = cleanLabel;
            entry.Cloud = cloudTag;
            entry.Url = cleanUrl;
            _driveRecentLinks.Insert(0, entry);
            if (_driveRecentLinks.Count > 12) _driveRecentLinks.RemoveRange(12, _driveRecentLinks.Count - 12);
        }

        private void RecordDriveHistory(bool srcIsCloud, CloudProvider srcProv, string srcRaw, string srcLabel,
            bool dstIsCloud, CloudProvider dstProv, string dstRaw, string dstLabel)
        {
            if (dstIsCloud) AddOrPromoteRecentDriveLink(dstProv, dstRaw, dstLabel);
            if (srcIsCloud) AddOrPromoteRecentDriveLink(srcProv, srcRaw, srcLabel);
            _driveLastPairSrcLabel = string.IsNullOrWhiteSpace(srcLabel) ? ShortenForMenu(srcRaw, 22) : ShortenForMenu(srcLabel, 22);
            _driveLastPairSrc = srcRaw;
            _driveLastPairDstLabel = string.IsNullOrWhiteSpace(dstLabel) ? ShortenForMenu(dstRaw, 22) : ShortenForMenu(dstLabel, 22);
            _driveLastPairDst = dstRaw;
            SaveDriveHistory();
        }

        private void UpdateRecentDriveLabel(string url, string resolvedName)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(resolvedName)) return;
            bool changed = false;
            for (int i = 0; i < _driveRecentLinks.Count; i++)
            {
                if (string.Equals(_driveRecentLinks[i].Url, url, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(_driveRecentLinks[i].Label, resolvedName, StringComparison.Ordinal))
                {
                    _driveRecentLinks[i].Label = resolvedName;
                    changed = true;
                }
            }
            if (string.Equals(_driveLastPairSrc, url, StringComparison.OrdinalIgnoreCase))
            {
                _driveLastPairSrcLabel = ShortenForMenu(resolvedName, 22);
                changed = true;
            }
            if (string.Equals(_driveLastPairDst, url, StringComparison.OrdinalIgnoreCase))
            {
                _driveLastPairDstLabel = ShortenForMenu(resolvedName, 22);
                changed = true;
            }
            if (changed) SaveDriveHistory();
        }

        private static string ShortenForMenu(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text.Trim();
            return t.Length > maxLen ? (t.Substring(0, maxLen - 3) + "...") : t;
        }

        private void ShowDriveHistoryMenu(Control anchor, bool forOrigin)
        {
            if (_isBusy) return;
            if (_driveHistoryMenu == null)
            {
                _driveHistoryMenu = new ContextMenuStrip();
                _driveHistoryMenu.Renderer = new DarkMenuRenderer();
                _driveHistoryMenu.ShowImageMargin = false;
                _driveHistoryMenu.Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
                _driveHistoryMenu.BackColor = Color.FromArgb(18, 18, 24);
                _driveHistoryMenu.ForeColor = BrandTheme.Foreground;
            }
            else
            {
                _driveHistoryMenu.Close();
                _driveHistoryMenu.Items.Clear();
            }
            ContextMenuStrip menu = _driveHistoryMenu;

            bool hasPair = !string.IsNullOrWhiteSpace(_driveLastPairSrc) && !string.IsNullOrWhiteSpace(_driveLastPairDst);
            if (hasPair)
            {
                string pairTitle = "↻ Restaurar último par: " + ShortenForMenu(_driveLastPairSrcLabel, 20) + " → " + ShortenForMenu(_driveLastPairDstLabel, 20);
                ToolStripMenuItem pairItem = new ToolStripMenuItem(pairTitle);
                pairItem.Tag = "pair";
                pairItem.ToolTipText = "Origem: " + _driveLastPairSrc + "\nDestino: " + _driveLastPairDst;
                pairItem.Click += delegate
                {
                    _txtDriveUrl.Text = _driveLastPairSrc;
                    _txtDriveFolder.Text = _driveLastPairDst;
                };
                menu.Items.Add(pairItem);
                if (_driveRecentLinks.Count > 0) menu.Items.Add(new ToolStripSeparator());
            }

            if (_driveRecentLinks.Count == 0 && !hasPair)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("Nenhum link recente salvo ainda");
                empty.Enabled = false;
                menu.Items.Add(empty);
            }
            else
            {
                for (int i = 0; i < _driveRecentLinks.Count; i++)
                {
                    RecentDriveEntry itemEntry = _driveRecentLinks[i];
                    string text = string.Format("{0} · {1}", itemEntry.Cloud, ShortenForMenu(itemEntry.Label, 38));
                    ToolStripMenuItem mi = new ToolStripMenuItem(text);
                    mi.ToolTipText = itemEntry.Url;
                    string capturedUrl = itemEntry.Url;
                    mi.Click += delegate
                    {
                        if (forOrigin)
                        {
                            _txtDriveUrl.Text = capturedUrl;
                            _txtDriveUrl.Inner.SelectionStart = _txtDriveUrl.Text.Length;
                        }
                        else
                        {
                            _txtDriveFolder.Text = capturedUrl;
                            _txtDriveFolder.Inner.SelectionStart = _txtDriveFolder.Text.Length;
                        }
                    };
                    menu.Items.Add(mi);
                }

                menu.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem clearItem = new ToolStripMenuItem("Limpar histórico de links");
                clearItem.Tag = "danger";
                clearItem.Click += delegate
                {
                    _driveRecentLinks.Clear();
                    _driveLastPairSrcLabel = "";
                    _driveLastPairSrc = "";
                    _driveLastPairDstLabel = "";
                    _driveLastPairDst = "";
                    SaveDriveHistory();
                    SetStatus("Histórico de links recentes limpo.", false);
                };
                menu.Items.Add(clearItem);
            }

            menu.Show(anchor, new Point(anchor.Width - menu.PreferredSize.Width, anchor.Height + S(4)));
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
    }
}
