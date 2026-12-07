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
        // Drive tab controls (rclone — Drive -> PC, Drive -> Drive, PC -> Drive + integrity check)
        private GlassPanel _panelDrive;
        private CrispLabel _lblDriveAccountStatus;
        private ChipButton _btnDriveConnect;
        private IconButton _btnDriveDisconnect;
        private CrispLabel _lblDriveOriginHeader;
        private StyledTextBox _txtDriveUrl;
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
        private IconButton _btnDriveDestPaste;
        private IconButton _btnBrowseDriveFolder;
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
        private string _driveOriginId = "";
        private string _driveOriginName = "";
        private long _driveOriginFileCount = -1;
        private long _driveOriginBytes = -1;
        private bool _driveOriginSizing = false;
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

            // Row 0: Google Drive Account bar
            _panelDrive.Controls.Add(CreateSectionLabel("CONTA GOOGLE", 0, y, contentW));
            y += S(20);

            int connW = S(132);
            _btnDriveDisconnect = new IconButton(IconKind.Trash, "Desconectar conta Google");
            _btnDriveDisconnect.Size = new Size(iconBtnW, S(32));
            _btnDriveDisconnect.Location = new Point(contentW - iconBtnW, y);
            _btnDriveDisconnect.Click += delegate
            {
                if (_isBusy) return;
                CancelDriveBackgroundProbe();
                ToolManager.DisconnectRcloneDrive();
                _connectedDriveEmail = "";
                SaveConfig();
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
            tip.SetToolTip(_btnDriveConnect, "Autorizar conta Google via navegador (1x para baixar, enviar ou copiar Drive → Drive)");

            _lblDriveAccountStatus = new CrispLabel();
            _lblDriveAccountStatus.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            _lblDriveAccountStatus.Location = new Point(0, y + S(4));
            _lblDriveAccountStatus.Size = new Size(_btnDriveConnect.Left - gap, S(24));
            _panelDrive.Controls.Add(_lblDriveAccountStatus);
            y += S(44);

            // Row 1: Unified Origin (accepts Google Drive URL OR local PC folder — auto-detects direction & weight)
            _lblDriveOriginHeader = CreateSectionLabel("ORIGEM · DRIVE OU PASTA", 0, y, contentW);
            _lblDriveOriginHeader.LeadingIcon = LabelIconKind.SourceOut;
            _lblDriveOriginHeader.IconColor = BrandTheme.Accent;
            _panelDrive.Controls.Add(_lblDriveOriginHeader);
            y += S(20);

            int fieldW = contentW - (iconBtnW * 2) - (gap * 2);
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

            _btnDrivePaste = new IconButton(IconKind.Paste, "Colar link do Drive ou caminho local");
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
            tip.SetToolTip(_btnDrivePaste, "Colar link do Google Drive ou caminho de pasta local");

            _btnBrowseDriveOrigin = new IconButton(IconKind.FolderPick, "Escolher pasta local para enviar ao Drive");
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
            tip.SetToolTip(_btnBrowseDriveOrigin, "Escolher pasta local do PC para enviar (upload) ao Google Drive");

            _lblDriveError = new CrispLabel();
            _lblDriveError.Font = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            _lblDriveError.ForeColor = BrandTheme.ErrorText;
            _lblDriveError.Location = new Point(0, y + S(36));
            _lblDriveError.Size = new Size(contentW, S(16));
            _lblDriveError.Visible = false;
            _panelDrive.Controls.Add(_lblDriveError);
            y += S(54);

            // Row 2: Unified Destination (accepts Windows folder OR Google Drive folder URL)
            int badgeW = S(214);
            _lblDriveDestHeader = CreateSectionLabel("DESTINO · PASTA OU DRIVE", 0, y, contentW - badgeW - S(8));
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
            _txtDriveFolder.Placeholder = "Pasta no PC (ex: D:\\Brutos) ou cole o link de uma pasta do Google Drive...";
            _txtDriveFolder.Location = new Point(0, y);
            _txtDriveFolder.Size = new Size(fieldW, S(34));
            _txtDriveFolder.Inner.TextChanged += delegate
            {
                _txtDriveFolder.HasError = false;
                SyncDriveModeFromDestination();
            };
            _panelDrive.Controls.Add(_txtDriveFolder);

            _btnDriveDestPaste = new IconButton(IconKind.Paste, "Colar pasta ou link do Drive");
            _btnDriveDestPaste.Location = new Point(_txtDriveFolder.Right + gap, y);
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
            tip.SetToolTip(_btnDriveDestPaste, "Colar caminho local ou link de pasta do Google Drive");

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

            // Row 3: Parallel transfers (left) | Folder structure in destination (mid) | Optional speed limit (right)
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

            // Row 4: Primary CTA + Integrity Verify + Open destination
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

            _btnDriveVerify = new IconButton(IconKind.VerifyCheck, "Verificar integridade (MD5)");
            _btnDriveVerify.Location = new Point(_btnDriveDownload.Right + gap, y);
            _btnDriveVerify.Size = new Size(btnAuxW, S(42));
            _btnDriveVerify.Click += delegate { StartDriveVerify(); };
            _panelDrive.Controls.Add(_btnDriveVerify);
            tip.SetToolTip(_btnDriveVerify, "Comparar origem e destino (confere se falta algo ou se há arquivos corrompidos via MD5).\nDica: usa a opção selecionada em 'No destino' — escolha 'Só arquivos' para comparar o conteúdo direto das duas pastas, ou 'Manter pasta' para comparar dentro da subpasta criada.");

            _btnOpenDriveFolder = new IconButton(IconKind.FolderOpen, "Abrir pasta de destino");
            _btnOpenDriveFolder.Location = new Point(_btnDriveVerify.Right + gap, y);
            _btnOpenDriveFolder.Size = new Size(btnAuxW, S(42));
            _btnOpenDriveFolder.Click += delegate
            {
                if (_driveToDriveMode || _drivePcToDriveMode)
                {
                    string destId;
                    bool destIsFile;
                    if (ToolManager.TryParseGoogleDriveUrlStrict(_txtDriveFolder.Text, out destId, out destIsFile) && !destIsFile)
                    {
                        try { Process.Start(new ProcessStartInfo("https://drive.google.com/drive/folders/" + destId) { UseShellExecute = true }); } catch { }
                    }
                    else
                    {
                        SetStatus("Cole um link válido de pasta de destino no Google Drive para abrir.", true);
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

            UpdateDriveAccountUi();
            UpdateDriveModeUi();
        }

        private void DisposeDriveProbes()
        {
            CancelDriveBackgroundProbe();
            if (_driveOriginDebounce != null) { _driveOriginDebounce.Stop(); _driveOriginDebounce.Dispose(); _driveOriginDebounce = null; }
            if (_driveDestDebounce != null) { _driveDestDebounce.Stop(); _driveDestDebounce.Dispose(); _driveDestDebounce = null; }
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
            _driveOriginId = "";
            _driveOriginName = "";
            _driveOriginFileCount = -1;
            _driveOriginBytes = -1;
            _driveOriginSizing = false;
            _driveOriginIsLocal = false;

            string raw = _txtDriveUrl.Text.Trim();
            string driveId;
            bool isFile;
            if (ToolManager.TryParseGoogleDriveUrlStrict(raw, out driveId, out isFile))
            {
                _driveOriginId = driveId;
                if (ToolManager.IsRcloneDriveConnected())
                {
                    _driveOriginSizing = true;
                    _driveOriginDebounce.Stop();
                    _driveOriginDebounce.Start();
                }
            }
            else if (!string.IsNullOrEmpty(raw) && Directory.Exists(raw))
            {
                _driveOriginIsLocal = true;
                _driveOriginName = GetShortLocalFolderName(raw);
                _driveOriginSizing = true;
                _driveOriginDebounce.Stop();
                _driveOriginDebounce.Start();
            }
            else if (ToolManager.ParseGoogleDriveLink(raw, out driveId, out isFile))
            {
                _driveOriginId = driveId;
                if (ToolManager.IsRcloneDriveConnected())
                {
                    _driveOriginSizing = true;
                    _driveOriginDebounce.Stop();
                    _driveOriginDebounce.Start();
                }
            }
            else
            {
                _driveOriginDebounce.Stop();
            }

            RecomputeDriveTransferFlags();
            UpdateDriveOriginHeader();
            UpdateDriveModeUi();
        }

        private void TriggerOriginAutoProbe()
        {
            if (_isBusy) return;
            string raw = _txtDriveUrl.Text.Trim();

            // Local folder origin (PC -> Drive): fast local file count & byte scan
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

            if (!ToolManager.IsRcloneDriveConnected()) return;
            string driveId;
            bool isFile;
            if (!ToolManager.ParseGoogleDriveLink(raw, out driveId, out isFile)) return;

            int gen = ++_driveOriginProbeGen;
            string rcloneExe = ToolManager.GetRclonePath();

            ThreadPool.QueueUserWorkItem(delegate
            {
                // 1. Fast metadata call (~150 ms) — real folder/file name + single-file size
                long singleFileBytes;
                string itemName = ToolManager.FetchGoogleDriveItemMeta(driveId, out singleFileBytes);

                RunOnUi(delegate
                {
                    if (gen != _driveOriginProbeGen) return;
                    _driveOriginName = itemName;
                    if (isFile)
                    {
                        _driveOriginFileCount = 1;
                        _driveOriginBytes = singleFileBytes;
                        _driveOriginSizing = false;
                    }
                    UpdateDriveOriginHeader();
                    UpdateDriveModeUi();
                });

                if (isFile || string.IsNullOrEmpty(rcloneExe) || gen != _driveOriginProbeGen) return;

                // 2. Non-blocking background folder weight calculation (rclone size --fast-list)
                string args = ToolManager.BuildRcloneSizeArgs(driveId);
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
            if ((!_driveToDriveMode && !_drivePcToDriveMode) || !ToolManager.IsRcloneDriveConnected()) return;
            string destId;
            bool destIsFile;
            if (!ToolManager.TryParseGoogleDriveUrlStrict(_txtDriveFolder.Text, out destId, out destIsFile) || destIsFile) return;

            int gen = ++_driveDestProbeGen;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string destName = ToolManager.FetchGoogleDriveItemName(destId);
                RunOnUi(delegate
                {
                    if (gen != _driveDestProbeGen || (!_driveToDriveMode && !_drivePcToDriveMode)) return;
                    _driveDestName = destName;
                    UpdateDriveModeUi();
                });
            });
        }

        private void UpdateDriveOriginHeader()
        {
            if (_lblDriveOriginHeader == null) return;
            if (string.IsNullOrEmpty(_driveOriginId) && !_driveOriginIsLocal)
            {
                _lblDriveOriginHeader.Text = "ORIGEM · DRIVE OU PASTA";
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
                parts.Add(_driveOriginIsLocal ? "PASTA LOCAL" : "GOOGLE DRIVE");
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
            bool destIsDrive = !string.IsNullOrEmpty(_driveDestId);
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
            string destId;
            bool destIsFile;
            bool isDriveLink = ToolManager.TryParseGoogleDriveUrlStrict(destText, out destId, out destIsFile);

            if (!isDriveLink && !string.IsNullOrWhiteSpace(destText))
            {
                _lastLocalDriveFolder = destText;
            }

            if (isDriveLink)
            {
                if (!string.Equals(_driveDestId, destId, StringComparison.Ordinal))
                {
                    _driveDestId = destId;
                    _driveDestName = "";
                    _driveDestProbeGen++;
                    if (!destIsFile && ToolManager.IsRcloneDriveConnected())
                    {
                        _driveDestDebounce.Stop();
                        _driveDestDebounce.Start();
                    }
                }
            }
            else
            {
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

            bool destIsDrive = (_driveToDriveMode || _drivePcToDriveMode);
            if (destIsDrive)
            {
                string destLabel = string.IsNullOrEmpty(_driveDestName)
                    ? "GOOGLE DRIVE"
                    : (_driveDestName.Length > 28 ? (_driveDestName.Substring(0, 25) + "...") : _driveDestName).ToUpperInvariant();
                _lblDriveDestHeader.Text = "DESTINO · " + destLabel;
                _lblDriveDestHeader.ForeColor = string.IsNullOrEmpty(_driveDestName) ? BrandTheme.MutedForeground : BrandTheme.Foreground;
                _lblDriveDestHeader.IconColor = BrandTheme.Accent;
                _lblDriveDestHeader.Invalidate();

                _lblDriveModeBadge.Text = _drivePcToDriveMode ? "● PC → Drive" : "● Drive → Drive";
                _lblDriveModeBadge.ForeColor = BrandTheme.Accent;
                _lblDriveTransfersHeader.Text = _driveToDriveMode ? "CONEXÕES · MÁX. 4X" : "CONEXÕES";
                if (!_isBusy)
                {
                    _btnDriveDownload.Text = _drivePcToDriveMode ? "ENVIAR PARA O GOOGLE DRIVE" : "COPIAR ENTRE PASTAS DO DRIVE";
                }
            }
            else
            {
                string rawFolder = _txtDriveFolder != null ? _txtDriveFolder.Text.Trim() : "";
                string localName = GetShortLocalFolderName(rawFolder);
                _lblDriveDestHeader.Text = string.IsNullOrEmpty(localName)
                    ? "DESTINO · PASTA OU DRIVE"
                    : ("DESTINO · " + localName.ToUpperInvariant());
                _lblDriveDestHeader.ForeColor = BrandTheme.MutedForeground;
                _lblDriveDestHeader.IconColor = BrandTheme.Foreground;
                _lblDriveDestHeader.Invalidate();

                if (_driveOriginIsLocal)
                {
                    _lblDriveModeBadge.Text = "⚠ Cole um link do Drive";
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
                    _btnDriveDownload.Text = "COPIAR DO GOOGLE DRIVE";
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
                    ? "2 cópias simultâneas — ideal para pastas com milhares de arquivos pequenos (evita rate limit do Google)"
                    : "2 transferências simultâneas — recomendado para conexões lentas ou uso leve");
                _tip.SetToolTip(_chipDriveT4, _driveToDriveMode
                    ? "4 cópias simultâneas — recomendado para Drive → Drive (máxima velocidade sem disparar freio da API)"
                    : "4 transferências simultâneas — padrão equilibrado para download e upload");
                _tip.SetToolTip(_chipDriveT8, _driveToDriveMode
                    ? "Desativado em Drive → Drive: acima de 4x o Google aplica limite de requisições (403) e a cópia fica mais lenta"
                    : "8 transferências simultâneas — aproveita fibra rápida; usa mais disco e API");
                _tip.SetToolTip(_chipDriveT12, _driveToDriveMode
                    ? "Desativado em Drive → Drive: 12x dispara bloqueio temporário (403 rate limit) na API do Google Drive"
                    : "12 transferências simultâneas — atenção: útil só em lotes de arquivos pequenos; em excesso o Google reduz a velocidade");
                _tip.SetToolTip(_btnOpenDriveFolder, destIsDrive
                    ? "Abrir pasta de destino no Google Drive (navegador)"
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
            bool connected = ToolManager.IsRcloneDriveConnected();
            if (connected)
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
                        ? "● Conta conectada (somente leitura)"
                        : "● Conta Google conectada";
                }
                _lblDriveAccountStatus.ForeColor = BrandTheme.Success;
                _btnDriveConnect.Text = "Trocar conta";
                _btnDriveConnect.IsActive = false;
                _btnDriveDisconnect.Visible = true;
                _btnDriveConnect.Left = _btnDriveDisconnect.Left - _btnDriveConnect.Width - S(8);
            }
            else
            {
                _connectedDriveEmail = "";
                _lblDriveAccountStatus.Text = "○ Conecte uma conta Google (1x) para copiar pastas";
                _lblDriveAccountStatus.ForeColor = BrandTheme.MutedForeground;
                _btnDriveConnect.Text = "Conectar Google";
                _btnDriveConnect.IsActive = true;
                _btnDriveDisconnect.Visible = false;
                _btnDriveConnect.Left = _panelDrive.Width - _btnDriveConnect.Width;
            }
            _lblDriveAccountStatus.Width = Math.Max(S(120), _btnDriveConnect.Left - S(8));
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

        private void ConnectGoogleDrive(Action onConnected)
        {
            if (_isBusy) return;
            if (!EnsureToolsReadyOrPrompt(false, false, true, delegate { ConnectGoogleDrive(onConnected); })) return;

            CancelDriveBackgroundProbe();
            string rcloneExe = ToolManager.GetRclonePath();
            if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
            string args = ToolManager.BuildRcloneConnectArgs();

            BeginBusyState("CONECTANDO", true, true);
            SetStatus("Abrindo navegador para autorizar Google Drive...", false);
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
                        SetStatus("Autorização Google Drive cancelada.", false);
                    }
                    else if (exitCode == 0 && ToolManager.IsRcloneDriveConnected())
                    {
                        _connectedDriveEmail = "";
                        _progressBar.Value = 100;
                        _header.SetBadge("CONECTADO", BrandTheme.Success);
                        SetStatus("Conta Google Drive conectada com sucesso!", false);
                        RefreshDriveEmailAsync();
                        if (!string.IsNullOrEmpty(_driveOriginId)) TriggerOriginAutoProbe();
                        if (!string.IsNullOrEmpty(_driveDestId)) TriggerDestAutoProbe();
                        if (onConnected != null) onConnected();
                    }
                    else if (port53682Blocked)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PORTA", BrandTheme.Accent);
                        SetStatus("Porta 53682 reservada pelo Windows (Hyper-V/WSL).", true);
                        PromptReleaseRclonePort(onConnected);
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

        private void PromptReleaseRclonePort(Action onConnected)
        {
            using (PortBlockedPromptForm dlg = new PortBlockedPromptForm())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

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
                    if (_isBusy || ToolManager.IsRcloneDriveConnected()) return;
                    if (ok)
                    {
                        AppendLog("> WinNAT reiniciado com sucesso. Retomando login Google Drive...");
                        ConnectGoogleDrive(onConnected);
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

            string srcDriveId = "";
            bool srcIsFile = false;
            bool srcIsDrive = ToolManager.TryParseGoogleDriveUrlStrict(srcRaw, out srcDriveId, out srcIsFile);
            bool srcIsLocal = !srcIsDrive && !string.IsNullOrEmpty(srcRaw) && Directory.Exists(srcRaw);
            if (!srcIsDrive && !srcIsLocal)
            {
                srcIsDrive = ToolManager.ParseGoogleDriveLink(srcRaw, out srcDriveId, out srcIsFile);
            }

            if (!srcIsDrive && !srcIsLocal)
            {
                ShowDriveError("Cole um link do Google Drive ou escolha uma pasta local válida na Origem.");
                return false;
            }
            if (forVerify && srcIsFile)
            {
                SetStatus("A verificação de integridade (rclone check) funciona para pastas completas.", true);
                return false;
            }

            string dstDriveId = "";
            bool dstIsFile = false;
            bool dstIsDrive = ToolManager.TryParseGoogleDriveUrlStrict(dstRaw, out dstDriveId, out dstIsFile);

            RcloneTransferMode mode;
            if (srcIsLocal && dstIsDrive)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino no Google Drive precisa ser o link de uma pasta (não de arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                mode = RcloneTransferMode.PcToDrive;
            }
            else if (srcIsLocal && !dstIsDrive)
            {
                _txtDriveFolder.HasError = true;
                SetStatus("Para enviar uma pasta local (PC → Drive), cole o link de uma pasta do Google Drive no Destino.", true);
                _txtDriveFolder.Inner.Focus();
                return false;
            }
            else if (srcIsDrive && dstIsDrive)
            {
                if (dstIsFile)
                {
                    _txtDriveFolder.HasError = true;
                    SetStatus("O destino no Google Drive precisa ser o link de uma pasta (não de arquivo único).", true);
                    _txtDriveFolder.Inner.Focus();
                    return false;
                }
                if (string.Equals(srcDriveId, dstDriveId, StringComparison.OrdinalIgnoreCase))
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
                    SetStatus("Escolha uma pasta de destino ou cole um link do Google Drive.", true);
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
            if (!ToolManager.IsRcloneDriveConnected())
            {
                ConnectGoogleDrive(retryAction);
                return false;
            }

            bool needsWriteScope = !forVerify && (mode == RcloneTransferMode.DriveToDrive || mode == RcloneTransferMode.PcToDrive);
            if (needsWriteScope && ToolManager.IsRcloneDriveReadOnly())
            {
                ToolManager.DisconnectRcloneDrive();
                UpdateDriveAccountUi();
                SetStatus("Reconectando conta Google com permissão para gravar na pasta de destino...", false);
                ConnectGoogleDrive(retryAction);
                return false;
            }

            CancelDriveBackgroundProbe();
            SaveConfig();

            job = new RcloneJobOptions();
            job.Mode = mode;
            job.SourceDriveId = srcDriveId;
            job.SourceLocalPath = srcIsLocal ? srcRaw : "";
            job.IsSingleFile = srcIsFile;
            job.DestinationFolder = dstIsDrive ? "" : dstRaw;
            job.DestinationDriveId = dstDriveId;
            job.Transfers = _driveTransfers;
            job.BwLimit = (mode == RcloneTransferMode.DriveToDrive) ? "" : _txtDriveBwLimit.Text.Trim();

            if (srcIsLocal) cachedName = GetShortLocalFolderName(srcRaw);
            else if (string.Equals(_driveOriginId, srcDriveId, StringComparison.Ordinal)) cachedName = _driveOriginName;
            return true;
        }

        private string ResolveDriveSubfolderName(RcloneJobOptions job, string cachedName, bool keepFolder)
        {
            if (!keepFolder || job.IsSingleFile) return "";
            string rawName = cachedName;
            if (string.IsNullOrEmpty(rawName))
            {
                rawName = (job.Mode == RcloneTransferMode.PcToDrive)
                    ? GetShortLocalFolderName(job.SourceLocalPath)
                    : ToolManager.FetchGoogleDriveItemName(job.SourceDriveId);
            }
            string safe = ToolManager.SanitizeFolderName(rawName);
            if (string.IsNullOrEmpty(safe) && !string.IsNullOrEmpty(job.SourceDriveId))
            {
                safe = "Drive_" + job.SourceDriveId.Substring(0, Math.Min(8, job.SourceDriveId.Length));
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

            BeginBusyState(badgeText, true, true);
            SetStatus(job.Mode == RcloneTransferMode.DriveToDrive
                ? "Preparando cópia direta na nuvem (Drive → Drive)..."
                : (job.Mode == RcloneTransferMode.PcToDrive
                    ? "Preparando envio da pasta para o Google Drive..."
                    : (job.IsSingleFile ? "Copiando arquivo do Google Drive..." : "Preparando cópia da pasta do Google Drive...")), false);

            ThreadPool.QueueUserWorkItem(delegate
            {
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
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("PAUSADO", BrandTheme.MutedForeground);
                        SetStatus("Transferência interrompida. Clique novamente para retomar de onde parou.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        SetStatus(job.Mode == RcloneTransferMode.PcToDrive
                            ? "Envio para o Google Drive concluído!"
                            : "Cópia do Google Drive concluída!", false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(TranslateRcloneError(lastError), true);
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

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Verificação de integridade cancelada.", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        string okMsg = matchingFiles > 0
                            ? string.Format("Tudo certo! Todos os {0} arquivos conferem 100% (MD5 e tamanho iguais).", matchingFiles)
                            : "Tudo certo! Origem e destino conferem 100% (MD5 e tamanho iguais).";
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
                            AppendLog("--- RESUMO DA VERIFICAÇÃO ---");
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
                            SetStatus(TranslateRcloneError(lastError), true);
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

        private static string TranslateRcloneError(string rawErr)
        {
            if (string.IsNullOrWhiteSpace(rawErr))
            {
                return "Ocorreu um erro na operação com o Google Drive. Clique em >_ para ver os detalhes.";
            }
            string low = rawErr.ToLowerInvariant();
            if (low.IndexOf("ratelimitexceeded") >= 0 || low.IndexOf("userratelimitexceeded") >= 0)
            {
                return "O Google Drive limitou a velocidade temporariamente. Reduza Conexões para 2x e tente de novo.";
            }
            if (low.IndexOf("storagequotaexceeded") >= 0 || low.IndexOf("quota") >= 0)
            {
                return "Sem espaço suficiente na sua conta Google Drive de destino.";
            }
            if (low.IndexOf("invalid_grant") >= 0 || low.IndexOf("token expired") >= 0 || low.IndexOf("couldn't fetch token") >= 0)
            {
                return "Sua conexão com o Google expirou. Clique em 'Trocar conta' para reconectar.";
            }
            if (low.IndexOf("not found") >= 0 || low.IndexOf("404") >= 0 || low.IndexOf("directory not found") >= 0)
            {
                return "Pasta não encontrada ou sem acesso no Google Drive. Confira o link e a opção 'No destino'.";
            }
            if (low.IndexOf("403") >= 0 || low.IndexOf("forbidden") >= 0 || low.IndexOf("permission") >= 0)
            {
                return "Sem permissão para ler ou gravar nessa pasta do Google Drive.";
            }
            return "Erro na operação com o Google Drive. Clique em >_ para ver os detalhes.";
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
    }
}
