using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        // Files tab controls (7-Zip CLI + pdfcpu — zero dropdowns, tactile chips, context-aware)
        private GlassPanel _panelFiles;
        private enum FilesMode { Archive, Pdf }
        private FilesMode _filesMode = FilesMode.Archive;
        private ChipButton _chipFilesModeArchive;
        private ChipButton _chipFilesModePdf;
        private CrispLabel _lblFilesOriginHeader;
        private StyledTextBox _txtFilesInput;
        private IconButton _btnFilesPick;
        private IconButton _btnFilesPickFolder;
        private IconButton _btnFilesClear;
        private CrispLabel _lblFilesError;
        private CrispLabel _lblFilesOutputPreview;
        private StyledTextBox _txtFilesOutDir;
        private IconButton _btnFilesSameFolder;
        private IconButton _btnFilesBrowseOut;
        private bool _filesSameFolder = true;
        private string _customFilesOutDir = "";
        private readonly List<string> _filesInputList = new List<string>();

        // Archive action chips
        private CrispLabel _lblFilesActionHeader;
        private ChipButton _chipArchExtract;
        private ChipButton _chipArchZip;
        private ChipButton _chipArch7z;
        private string _archAction = "extract"; // extract | zip | 7z
        private CrispLabel _lblFilesExtraHeader;
        private StyledTextBox _txtFilesPassword;

        // PDF action chips
        private ChipButton _chipPdfCompress;
        private ChipButton _chipPdfMerge;
        private ChipButton _chipPdfSplit;
        private ChipButton _chipPdfTrim;
        private string _pdfAction = "compress"; // compress | merge | split | trim
        private StyledTextBox _txtPdfPages;

        private PillButton _btnFilesRun;
        private IconButton _btnOpenFilesOut;

        private void BuildFilesTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelFiles = new GlassPanel();
            _panelFiles.Location = new Point(cardPad, cardPad);
            _panelFiles.Width = contentW;
            _panelFiles.Visible = false;

            int y = 0;
            int iconBtnW = S(34);
            int chipGap = S(6);

            // Row 0: Mode chips (Compactar/Extrair | Ferramentas PDF)
            int halfModeW = (contentW - chipGap) / 2;
            _chipFilesModeArchive = new ChipButton("Compactar / Extrair (Beta)");
            _chipFilesModeArchive.Location = new Point(0, y);
            _chipFilesModeArchive.Size = new Size(halfModeW, S(30));
            _chipFilesModeArchive.IsActive = true;
            _chipFilesModeArchive.Click += delegate { if (!_isBusy) SelectFilesMode(FilesMode.Archive); };
            _panelFiles.Controls.Add(_chipFilesModeArchive);
            tip.SetToolTip(_chipFilesModeArchive, "Extrair arquivos .zip, .7z, .rar, .tar.gz e .iso, ou compactar arquivos/pastas em .zip ou .7z via 7-Zip CLI (sob demanda).");

            _chipFilesModePdf = new ChipButton("Ferramentas PDF (Beta)");
            _chipFilesModePdf.Location = new Point(halfModeW + chipGap, y);
            _chipFilesModePdf.Size = new Size(contentW - halfModeW - chipGap, S(30));
            _chipFilesModePdf.Click += delegate { if (!_isBusy) SelectFilesMode(FilesMode.Pdf); };
            _panelFiles.Controls.Add(_chipFilesModePdf);
            tip.SetToolTip(_chipFilesModePdf, "Comprimir PDFs pesados, juntar vários PDFs em um só, dividir páginas ou extrair um intervalo via pdfcpu (sob demanda).");
            y += S(38);

            // Row 1: Origin files/folder
            _lblFilesOriginHeader = CreateSectionLabel("ORIGEM · ARQUIVOS OU PASTA", 0, y, contentW);
            _lblFilesOriginHeader.LeadingIcon = LabelIconKind.SourceOut;
            _lblFilesOriginHeader.IconColor = BrandTheme.Accent;
            _panelFiles.Controls.Add(_lblFilesOriginHeader);
            y += S(20);

            int inputW = contentW - (iconBtnW * 3) - (gap * 3);
            _txtFilesInput = new StyledTextBox(false);
            _txtFilesInput.Placeholder = "Escolha ou arraste arquivos (.rar, .7z, .zip, .pdf) ou uma pasta...";
            _txtFilesInput.Inner.ReadOnly = true;
            _txtFilesInput.Location = new Point(0, y);
            _txtFilesInput.Size = new Size(inputW, S(34));
            _panelFiles.Controls.Add(_txtFilesInput);

            _btnFilesPick = new IconButton(IconKind.FilePick, "Escolher arquivo(s)");
            _btnFilesPick.Location = new Point(_txtFilesInput.Right + gap, y);
            _btnFilesPick.Size = new Size(iconBtnW, S(34));
            _btnFilesPick.Click += delegate { PickFilesTabInputs(); };
            _panelFiles.Controls.Add(_btnFilesPick);
            tip.SetToolTip(_btnFilesPick, "Escolher um ou vários arquivos");

            _btnFilesPickFolder = new IconButton(IconKind.FolderPick, "Escolher pasta para compactar");
            _btnFilesPickFolder.Location = new Point(_btnFilesPick.Right + gap, y);
            _btnFilesPickFolder.Size = new Size(iconBtnW, S(34));
            _btnFilesPickFolder.Click += delegate
            {
                string chosen = NativeFolderDialog.SelectFolder(Handle, _lastLocalDriveFolder);
                if (!string.IsNullOrEmpty(chosen))
                {
                    _filesInputList.Clear();
                    _filesInputList.Add(chosen);
                    SelectFilesMode(FilesMode.Archive);
                    SelectArchiveAction("zip");
                    UpdateFilesInputSummary();
                }
            };
            _panelFiles.Controls.Add(_btnFilesPickFolder);
            tip.SetToolTip(_btnFilesPickFolder, "Escolher uma pasta inteira para compactar em .zip ou .7z");

            _btnFilesClear = new IconButton(IconKind.Trash, "Limpar lista");
            _btnFilesClear.Location = new Point(_btnFilesPickFolder.Right + gap, y);
            _btnFilesClear.Size = new Size(iconBtnW, S(34));
            _btnFilesClear.Click += delegate
            {
                _filesInputList.Clear();
                UpdateFilesInputSummary();
            };
            _panelFiles.Controls.Add(_btnFilesClear);
            tip.SetToolTip(_btnFilesClear, "Limpar seleção");

            _lblFilesError = new CrispLabel();
            _lblFilesError.Font = BrandAssets.CreateBodyFont(8.1f, FontStyle.Regular);
            _lblFilesError.ForeColor = BrandTheme.ErrorText;
            _lblFilesError.Location = new Point(0, y + S(36));
            _lblFilesError.Size = new Size(contentW, S(16));
            _lblFilesError.Visible = false;
            _panelFiles.Controls.Add(_lblFilesError);
            y += S(50);

            // Row 2: Destination folder + live preview
            int previewW = S(260);
            CrispLabel lblDest = CreateSectionLabel("DESTINO · PASTA NO PC", 0, y, contentW - previewW - S(8));
            lblDest.LeadingIcon = LabelIconKind.DestIn;
            lblDest.IconColor = BrandTheme.Foreground;
            _panelFiles.Controls.Add(lblDest);

            _lblFilesOutputPreview = new CrispLabel();
            _lblFilesOutputPreview.AlignRight = true;
            _lblFilesOutputPreview.Font = BrandAssets.CreateBodyFont(7.7f, FontStyle.Bold);
            _lblFilesOutputPreview.ForeColor = BrandTheme.MutedForeground;
            _lblFilesOutputPreview.Location = new Point(contentW - previewW, y - S(1));
            _lblFilesOutputPreview.Size = new Size(previewW, S(18));
            _panelFiles.Controls.Add(_lblFilesOutputPreview);
            y += S(20);

            int outW = contentW - (iconBtnW * 2) - (gap * 2);
            _txtFilesOutDir = new StyledTextBox(false);
            _txtFilesOutDir.Location = new Point(0, y);
            _txtFilesOutDir.Size = new Size(outW, S(34));
            _panelFiles.Controls.Add(_txtFilesOutDir);

            _btnFilesSameFolder = new IconButton(IconKind.SameFolder, "Usar mesma pasta do original");
            _btnFilesSameFolder.IsActive = true;
            _btnFilesSameFolder.Location = new Point(_txtFilesOutDir.Right + gap, y);
            _btnFilesSameFolder.Size = new Size(iconBtnW, S(34));
            _btnFilesSameFolder.Click += delegate
            {
                _filesSameFolder = !_filesSameFolder;
                UpdateFilesFolderState();
            };
            _panelFiles.Controls.Add(_btnFilesSameFolder);

            _btnFilesBrowseOut = new IconButton(IconKind.FolderPick, "Escolher pasta de saída");
            _btnFilesBrowseOut.Location = new Point(_btnFilesSameFolder.Right + gap, y);
            _btnFilesBrowseOut.Size = new Size(iconBtnW, S(34));
            _btnFilesBrowseOut.Click += delegate
            {
                string initial = !string.IsNullOrEmpty(_customFilesOutDir) ? _customFilesOutDir : _txtFolder.Text.Trim();
                string chosen = NativeFolderDialog.SelectFolder(Handle, initial);
                if (!string.IsNullOrEmpty(chosen))
                {
                    _customFilesOutDir = chosen;
                    _filesSameFolder = false;
                    UpdateFilesFolderState();
                }
            };
            _panelFiles.Controls.Add(_btnFilesBrowseOut);
            tip.SetToolTip(_btnFilesBrowseOut, "Escolher pasta de destino personalizada");
            y += S(48);

            // Row 3: Action chips + optional extra field (Password for Archive, Pages for PDF)
            int extraW = S(138);
            int actionBlockW = contentW - extraW - S(14);
            _lblFilesActionHeader = CreateSectionLabel("AÇÃO", 0, y, actionBlockW);
            _panelFiles.Controls.Add(_lblFilesActionHeader);
            _lblFilesExtraHeader = CreateSectionLabel("SENHA (OPCIONAL)", actionBlockW + S(14), y, extraW);
            _panelFiles.Controls.Add(_lblFilesExtraHeader);
            y += S(20);

            // Archive chips
            int aW = (actionBlockW - (chipGap * 2)) / 3;
            _chipArchExtract = new ChipButton("Extrair");
            _chipArchExtract.Location = new Point(0, y);
            _chipArchExtract.Size = new Size(aW, S(32));
            _chipArchExtract.IsActive = true;
            _chipArchExtract.Click += delegate { SelectArchiveAction("extract"); };
            _panelFiles.Controls.Add(_chipArchExtract);
            tip.SetToolTip(_chipArchExtract, "Extrai o conteúdo do .zip / .7z / .rar / .tar.gz para uma subpasta limpa");

            _chipArchZip = new ChipButton("Criar .ZIP");
            _chipArchZip.Location = new Point(aW + chipGap, y);
            _chipArchZip.Size = new Size(aW, S(32));
            _chipArchZip.Click += delegate { SelectArchiveAction("zip"); };
            _panelFiles.Controls.Add(_chipArchZip);
            tip.SetToolTip(_chipArchZip, "Compacta os arquivos ou pasta selecionados em .ZIP (máxima compatibilidade)");

            _chipArch7z = new ChipButton("Criar .7Z");
            _chipArch7z.Location = new Point((aW + chipGap) * 2, y);
            _chipArch7z.Size = new Size(actionBlockW - (aW + chipGap) * 2, S(32));
            _chipArch7z.Click += delegate { SelectArchiveAction("7z"); };
            _panelFiles.Controls.Add(_chipArch7z);
            tip.SetToolTip(_chipArch7z, "Compacta em .7Z com alta taxa de compressão (gera arquivos bem menores)");

            _txtFilesPassword = new StyledTextBox(false);
            _txtFilesPassword.Placeholder = "opcional";
            _txtFilesPassword.Location = new Point(actionBlockW + S(14), y);
            _txtFilesPassword.Size = new Size(extraW, S(32));
            _panelFiles.Controls.Add(_txtFilesPassword);
            tip.SetToolTip(_txtFilesPassword, "Senha opcional para proteger ao compactar ou abrir arquivo protegido ao extrair");

            // PDF chips (same Y, shown only in PDF mode)
            int pW = (actionBlockW - (chipGap * 3)) / 4;
            _chipPdfCompress = new ChipButton("Comprimir");
            _chipPdfCompress.Location = new Point(0, y);
            _chipPdfCompress.Size = new Size(pW, S(32));
            _chipPdfCompress.IsActive = true;
            _chipPdfCompress.Visible = false;
            _chipPdfCompress.Click += delegate { SelectPdfAction("compress"); };
            _panelFiles.Controls.Add(_chipPdfCompress);
            tip.SetToolTip(_chipPdfCompress, "Otimiza e reduz o tamanho de PDFs pesados sem perder legibilidade");

            _chipPdfMerge = new ChipButton("Juntar");
            _chipPdfMerge.Location = new Point(pW + chipGap, y);
            _chipPdfMerge.Size = new Size(pW, S(32));
            _chipPdfMerge.Visible = false;
            _chipPdfMerge.Click += delegate { SelectPdfAction("merge"); };
            _panelFiles.Controls.Add(_chipPdfMerge);
            tip.SetToolTip(_chipPdfMerge, "Junta 2 ou mais PDFs selecionados em um único arquivo PDF");

            _chipPdfSplit = new ChipButton("Dividir");
            _chipPdfSplit.Location = new Point((pW + chipGap) * 2, y);
            _chipPdfSplit.Size = new Size(pW, S(32));
            _chipPdfSplit.Visible = false;
            _chipPdfSplit.Click += delegate { SelectPdfAction("split"); };
            _panelFiles.Controls.Add(_chipPdfSplit);
            tip.SetToolTip(_chipPdfSplit, "Separa cada página do PDF em um arquivo individual dentro de uma subpasta");

            _chipPdfTrim = new ChipButton("Extrair págs");
            _chipPdfTrim.Location = new Point((pW + chipGap) * 3, y);
            _chipPdfTrim.Size = new Size(actionBlockW - (pW + chipGap) * 3, S(32));
            _chipPdfTrim.Visible = false;
            _chipPdfTrim.Click += delegate { SelectPdfAction("trim"); };
            _panelFiles.Controls.Add(_chipPdfTrim);
            tip.SetToolTip(_chipPdfTrim, "Mantém apenas o intervalo de páginas informado ao lado (ex: 1-5 ou 1,3,7-10)");

            _txtPdfPages = new StyledTextBox(false);
            _txtPdfPages.Placeholder = "ex: 1-5";
            _txtPdfPages.Location = new Point(actionBlockW + S(14), y);
            _txtPdfPages.Size = new Size(extraW, S(32));
            _txtPdfPages.Visible = false;
            _txtPdfPages.Enabled = false;
            _panelFiles.Controls.Add(_txtPdfPages);
            tip.SetToolTip(_txtPdfPages, "Intervalo de páginas para extrair (ex: 1-5, 2,4,8-10)");
            y += S(48);

            // Row 4: Primary CTA + Open folder
            int btnOpenW = S(42);
            _btnFilesRun = new PillButton();
            _btnFilesRun.Text = "EXTRAIR ARQUIVO";
            _btnFilesRun.ButtonStyle = PillButtonStyle.Accent;
            _btnFilesRun.UseDisplayFont = true;
            _btnFilesRun.Location = new Point(0, y);
            _btnFilesRun.Size = new Size(contentW - btnOpenW - gap, S(42));
            _btnFilesRun.Click += delegate
            {
                if (_isRunningAction) CancelActiveProcess();
                else StartFilesAction();
            };
            _panelFiles.Controls.Add(_btnFilesRun);

            _btnOpenFilesOut = new IconButton(IconKind.FolderOpen, "Abrir pasta de destino");
            _btnOpenFilesOut.Location = new Point(_btnFilesRun.Right + gap, y);
            _btnOpenFilesOut.Size = new Size(btnOpenW, S(42));
            _btnOpenFilesOut.Click += delegate
            {
                string dir = _filesSameFolder
                    ? (_filesInputList.Count > 0 ? (Directory.Exists(_filesInputList[0]) ? Path.GetDirectoryName(_filesInputList[0].TrimEnd('\\')) : Path.GetDirectoryName(_filesInputList[0])) : _txtFolder.Text.Trim())
                    : _txtFilesOutDir.Text.Trim();
                OpenExplorerDir(dir);
            };
            _panelFiles.Controls.Add(_btnOpenFilesOut);
            tip.SetToolTip(_btnOpenFilesOut, "Abrir pasta de saída no Explorer");

            _panelFiles.Height = y + S(44);
            _mainCard.Controls.Add(_panelFiles);

            UpdateFilesFolderState();
            UpdateFilesActionUi();
        }

        private void SelectFilesMode(FilesMode mode)
        {
            _filesMode = mode;
            _chipFilesModeArchive.IsActive = (mode == FilesMode.Archive);
            _chipFilesModePdf.IsActive = (mode == FilesMode.Pdf);

            bool isArch = (mode == FilesMode.Archive);
            _chipArchExtract.Visible = isArch;
            _chipArchZip.Visible = isArch;
            _chipArch7z.Visible = isArch;
            _txtFilesPassword.Visible = isArch;
            _btnFilesPickFolder.Visible = isArch;
            int gap = _btnFilesClear.Left - _btnFilesPickFolder.Right;
            _btnFilesPick.Left = (isArch ? _btnFilesPickFolder.Left : _btnFilesClear.Left) - gap - _btnFilesPick.Width;
            _txtFilesInput.Width = _btnFilesPick.Left - gap;

            _chipPdfCompress.Visible = !isArch;
            _chipPdfMerge.Visible = !isArch;
            _chipPdfSplit.Visible = !isArch;
            _chipPdfTrim.Visible = !isArch;
            _txtPdfPages.Visible = !isArch;

            _lblFilesExtraHeader.Text = isArch ? "SENHA (OPCIONAL)" : "PÁGINAS";
            _txtFilesInput.Placeholder = isArch
                ? "Escolha ou arraste arquivos (.rar, .7z, .zip) ou uma pasta..."
                : "Escolha ou arraste um ou mais arquivos .PDF...";
            UpdateFilesActionUi();
        }

        private void SelectArchiveAction(string act)
        {
            _archAction = act;
            _chipArchExtract.IsActive = (act == "extract");
            _chipArchZip.IsActive = (act == "zip");
            _chipArch7z.IsActive = (act == "7z");
            UpdateFilesActionUi();
        }

        private void SelectPdfAction(string act)
        {
            _pdfAction = act;
            _chipPdfCompress.IsActive = (act == "compress");
            _chipPdfMerge.IsActive = (act == "merge");
            _chipPdfSplit.IsActive = (act == "split");
            _chipPdfTrim.IsActive = (act == "trim");
            _txtPdfPages.Enabled = (act == "trim") && !_isBusy;
            UpdateFilesActionUi();
        }

        private void UpdateFilesFolderState()
        {
            if (_btnFilesSameFolder == null) return;
            _btnFilesSameFolder.IsActive = _filesSameFolder;
            if (_tip != null)
            {
                _tip.SetToolTip(_btnFilesSameFolder, _filesSameFolder
                    ? "Salvar na mesma pasta do original (ativo)"
                    : "Salvar na mesma pasta do original (desativado)");
            }
            if (_filesSameFolder)
            {
                _txtFilesOutDir.Text = "Mesma pasta do arquivo original";
                _txtFilesOutDir.Inner.ReadOnly = true;
                _txtFilesOutDir.Inner.ForeColor = BrandTheme.MutedForeground;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_customFilesOutDir)) _customFilesOutDir = _txtFolder.Text.Trim();
                _txtFilesOutDir.Text = _customFilesOutDir;
                _txtFilesOutDir.Inner.ReadOnly = false;
                _txtFilesOutDir.Inner.ForeColor = BrandTheme.Foreground;
            }
        }

        private void UpdateFilesActionUi()
        {
            if (_btnFilesRun == null || _isBusy) return;
            if (_activeTab == ActiveTab.Files) RefreshGuide();
            bool showPages = _filesMode == FilesMode.Pdf && _pdfAction == "trim";
            _txtPdfPages.Visible = showPages;
            _txtPdfPages.Enabled = showPages;
            _lblFilesExtraHeader.Visible = _filesMode == FilesMode.Archive || showPages;
            if (_filesInputList.Count == 0)
                _lblFilesOriginHeader.Text = _filesMode == FilesMode.Pdf ? "ORIGEM · DOCUMENTOS PDF" : "ORIGEM · ARQUIVOS OU PASTA";
            if (_filesMode == FilesMode.Pdf)
            {
                int width = showPages ? _lblFilesActionHeader.Width : _panelFiles.Width;
                ChipButton[] actions = { _chipPdfCompress, _chipPdfMerge, _chipPdfSplit, _chipPdfTrim };
                int gap = S(6);
                int step = (width + gap) / actions.Length;
                for (int i = 0; i < actions.Length; i++)
                {
                    actions[i].Left = i * step;
                    actions[i].Width = i == actions.Length - 1 ? width - i * step : step - gap;
                }
            }
            if (_filesMode == FilesMode.Archive)
            {
                if (_archAction == "extract")
                {
                    _btnFilesRun.Text = _filesInputList.Count > 1 ? string.Format("EXTRAIR {0} ARQUIVOS", _filesInputList.Count) : "EXTRAIR ARQUIVO";
                    _lblFilesOutputPreview.Text = "→ Extrair em subpasta (7-Zip)";
                }
                else if (_archAction == "7z")
                {
                    _btnFilesRun.Text = "COMPACTAR EM .7Z";
                    _lblFilesOutputPreview.Text = "→ Arquivo .7z (alta compressão)";
                }
                else
                {
                    _btnFilesRun.Text = "COMPACTAR EM .ZIP";
                    _lblFilesOutputPreview.Text = "→ Arquivo .zip (universal)";
                }
            }
            else
            {
                if (_pdfAction == "merge")
                {
                    _btnFilesRun.Text = _filesInputList.Count > 1 ? string.Format("JUNTAR {0} PDFS", _filesInputList.Count) : "JUNTAR PDFS";
                    _lblFilesOutputPreview.Text = "→ 1 PDF unificado (pdfcpu)";
                }
                else if (_pdfAction == "split")
                {
                    _btnFilesRun.Text = "DIVIDIR PÁGINAS DO PDF";
                    _lblFilesOutputPreview.Text = "→ 1 PDF por página (subpasta)";
                }
                else if (_pdfAction == "trim")
                {
                    _btnFilesRun.Text = "EXTRAIR PÁGINAS DO PDF";
                    _lblFilesOutputPreview.Text = "→ Novo PDF com páginas escolhidas";
                }
                else
                {
                    _btnFilesRun.Text = _filesInputList.Count > 1 ? string.Format("COMPRIMIR {0} PDFS", _filesInputList.Count) : "COMPRIMIR PDF";
                    _lblFilesOutputPreview.Text = "→ PDF otimizado (pdfcpu)";
                }
            }
            _lblFilesOutputPreview.ForeColor = BrandTheme.MutedForeground;
        }

        private void PickFilesTabInputs()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Multiselect = true;
                if (_filesMode == FilesMode.Pdf)
                {
                    ofd.Title = "Escolher arquivo(s) PDF";
                    ofd.Filter = "Arquivos PDF (*.pdf)|*.pdf|Todos os arquivos|*.*";
                }
                else
                {
                    ofd.Title = "Escolher arquivo(s) para extrair ou compactar";
                    ofd.Filter = "Compactados (.zip, .7z, .rar, .tar.gz)|*.zip;*.7z;*.rar;*.tar;*.gz;*.tgz;*.xz;*.iso|Todos os arquivos|*.*";
                }
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    _filesInputList.Clear();
                    _filesInputList.AddRange(ofd.FileNames);
                    AutoAdjustFilesModeFromInputs();
                    UpdateFilesInputSummary();
                }
            }
        }

        private void AutoAdjustFilesModeFromInputs()
        {
            if (_filesInputList.Count == 0) return;
            bool allPdf = true;
            bool anyArchive = false;
            for (int i = 0; i < _filesInputList.Count; i++)
            {
                if (!_filesInputList[i].EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) allPdf = false;
                if (ToolManager.IsArchiveFile(_filesInputList[i])) anyArchive = true;
            }
            if (allPdf)
            {
                SelectFilesMode(FilesMode.Pdf);
                if (_filesInputList.Count > 1 && _pdfAction == "compress") SelectPdfAction("merge");
            }
            else
            {
                SelectFilesMode(FilesMode.Archive);
                SelectArchiveAction(anyArchive ? "extract" : "zip");
            }
        }

        private void UpdateFilesInputSummary()
        {
            _txtFilesInput.HasError = false;
            _lblFilesError.Visible = false;
            if (_filesInputList.Count == 0)
            {
                _txtFilesInput.Text = "";
                _lblFilesOriginHeader.ForeColor = BrandTheme.SectionText;
                UpdateFilesActionUi();
                return;
            }

            long totalBytes = 0;
            for (int i = 0; i < _filesInputList.Count; i++)
            {
                try
                {
                    if (File.Exists(_filesInputList[i])) totalBytes += new FileInfo(_filesInputList[i]).Length;
                }
                catch { }
            }
            string sizePart = totalBytes > 0 ? (" · " + ToolManager.FormatBytesReadable(totalBytes).ToUpperInvariant()) : "";
            if (_filesInputList.Count == 1)
            {
                _txtFilesInput.Text = _filesInputList[0];
                bool isDir = Directory.Exists(_filesInputList[0]);
                _lblFilesOriginHeader.Text = "ORIGEM · " + (isDir ? "PASTA LOCAL" : Path.GetExtension(_filesInputList[0]).TrimStart('.').ToUpperInvariant()) + sizePart;
            }
            else
            {
                _txtFilesInput.Text = string.Format("{0} itens selecionados ({1}, ...)", _filesInputList.Count, Path.GetFileName(_filesInputList[0]));
                _lblFilesOriginHeader.Text = string.Format("ORIGEM · {0} ITENS{1}", _filesInputList.Count, sizePart);
            }
            _lblFilesOriginHeader.ForeColor = BrandTheme.Foreground;
            UpdateFilesActionUi();
        }

        private void StartFilesAction()
        {
            if (_isBusy) return;
            if (_filesInputList.Count == 0)
            {
                _txtFilesInput.HasError = true;
                _lblFilesError.Text = "Escolha ou arraste pelo menos um arquivo ou pasta na Origem.";
                _lblFilesError.Visible = true;
                _btnFilesPick.Focus();
                return;
            }

            bool isArch = (_filesMode == FilesMode.Archive);
            if (!isArch && _pdfAction == "merge" && _filesInputList.Count < 2)
            {
                _txtFilesInput.HasError = true;
                _lblFilesError.Text = "Selecione pelo menos 2 arquivos PDF para juntar.";
                _lblFilesError.Visible = true;
                _btnFilesPick.Focus();
                return;
            }
            if (!isArch && _pdfAction == "trim" && string.IsNullOrWhiteSpace(_txtPdfPages.Text))
            {
                _txtPdfPages.HasError = true;
                _lblFilesError.Text = "Informe o intervalo de páginas (ex: 1-5 ou 1,3,7-10).";
                _lblFilesError.Visible = true;
                _txtPdfPages.Inner.Focus();
                return;
            }

            string reqTool = isArch ? "7zip" : "pdfcpu";
            if (!EnsureSingleToolReadyOrPrompt(reqTool, delegate { StartFilesAction(); })) return;

            bool sameFolder = _filesSameFolder;
            string customOut = sameFolder ? "" : _txtFilesOutDir.Text.Trim();
            if (!sameFolder)
            {
                if (string.IsNullOrEmpty(customOut)) { SetStatus("Escolha uma pasta de destino.", true); return; }
                try { if (!Directory.Exists(customOut)) Directory.CreateDirectory(customOut); }
                catch (Exception ex) { SetStatus("Pasta inválida: " + ex.Message, true); return; }
            }

            List<string> inputs = new List<string>(_filesInputList);
            string archAct = _archAction;
            string pdfAct = _pdfAction;
            string pass = _txtFilesPassword.Text;
            string pages = _txtPdfPages.Text.Trim();
            string exePath = isArch ? ToolManager.GetSevenZipPath() : ToolManager.GetPdfCpuPath();

            BeginBusyState("PROCESSANDO", true, true);
            SetStatus(isArch ? "Processando com 7-Zip..." : "Processando PDF com pdfcpu...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                int exitCode = 0;
                string lastErr = "";
                string finalNote = "";

                try
                {
                    string baseOutDir = sameFolder
                        ? (Directory.Exists(inputs[0]) ? Path.GetDirectoryName(inputs[0].TrimEnd('\\')) : Path.GetDirectoryName(inputs[0]))
                        : customOut;
                    if (string.IsNullOrEmpty(baseOutDir)) baseOutDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

                    if (isArch)
                    {
                        if (archAct == "extract")
                        {
                            for (int i = 0; i < inputs.Count && !_cancelRequested; i++)
                            {
                                string arc = inputs[i];
                                string targetDir = Path.Combine(baseOutDir, Path.GetFileNameWithoutExtension(arc));
                                string pFlag = string.IsNullOrEmpty(pass) ? "" : (" -p" + ToolManager.QuoteArg(pass));
                                string args = "x " + ToolManager.QuoteArg(arc) + " -o" + ToolManager.QuoteArg(targetDir) + " -y" + pFlag;
                                RunOnUi(delegate { AppendLog("> 7z " + args); SetStatus("Extraindo " + Path.GetFileName(arc) + "...", false); });
                                exitCode = RunToolProcess(exePath, args,
                                    delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                    delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                                if (exitCode != 0) break;
                            }
                            if (exitCode == 0) finalNote = "✓ Extraído com sucesso";
                        }
                        else
                        {
                            string ext = (archAct == "7z") ? "7z" : "zip";
                            string firstBase = Directory.Exists(inputs[0]) ? Path.GetFileName(inputs[0].TrimEnd('\\')) : Path.GetFileNameWithoutExtension(inputs[0]);
                            string outArc = ToolManager.BuildUniqueOutputPath(Path.Combine(baseOutDir, firstBase + "." + ext), baseOutDir, ext);
                            string pFlag = string.IsNullOrEmpty(pass) ? "" : (" -p" + ToolManager.QuoteArg(pass));
                            List<string> argList = new List<string>();
                            argList.Add("a -t" + ext + " -mx=7 -y" + pFlag);
                            argList.Add(ToolManager.QuoteArg(outArc));
                            foreach (string inp in inputs) argList.Add(ToolManager.QuoteArg(inp));
                            string args = string.Join(" ", argList.ToArray());
                            RunOnUi(delegate { AppendLog("> 7z " + args); SetStatus("Compactando em ." + ext.ToUpperInvariant() + "...", false); });
                            exitCode = RunToolProcess(exePath, args,
                                delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                            if (exitCode == 0 && File.Exists(outArc))
                            {
                                string sz = ToolManager.FormatBytesReadable(new FileInfo(outArc).Length);
                                finalNote = "✓ " + Path.GetFileName(outArc) + " (" + sz + ")";
                            }
                        }
                    }
                    else
                    {
                        if (pdfAct == "merge")
                        {
                            string outPdf = ToolManager.BuildUniqueOutputPath(Path.Combine(baseOutDir, "unificado.pdf"), baseOutDir, "pdf");
                            List<string> argList = new List<string>();
                            argList.Add("merge");
                            argList.Add(ToolManager.QuoteArg(outPdf));
                            foreach (string inp in inputs) argList.Add(ToolManager.QuoteArg(inp));
                            string args = string.Join(" ", argList.ToArray());
                            RunOnUi(delegate { AppendLog("> pdfcpu " + args); SetStatus("Juntando " + inputs.Count + " PDFs...", false); });
                            exitCode = RunToolProcess(exePath, args,
                                delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                            if (exitCode == 0 && File.Exists(outPdf)) finalNote = "✓ " + Path.GetFileName(outPdf) + " (" + ToolManager.FormatBytesReadable(new FileInfo(outPdf).Length) + ")";
                        }
                        else if (pdfAct == "split")
                        {
                            for (int i = 0; i < inputs.Count && !_cancelRequested; i++)
                            {
                                string pdf = inputs[i];
                                string outSub = Path.Combine(baseOutDir, Path.GetFileNameWithoutExtension(pdf) + "_paginas");
                                if (!Directory.Exists(outSub)) Directory.CreateDirectory(outSub);
                                string args = "split " + ToolManager.QuoteArg(pdf) + " " + ToolManager.QuoteArg(outSub) + " 1";
                                RunOnUi(delegate { AppendLog("> pdfcpu " + args); SetStatus("Dividindo páginas de " + Path.GetFileName(pdf) + "...", false); });
                                exitCode = RunToolProcess(exePath, args,
                                    delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                    delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                                if (exitCode != 0) break;
                            }
                            if (exitCode == 0) finalNote = "✓ Páginas divididas";
                        }
                        else if (pdfAct == "trim")
                        {
                            string pdf = inputs[0];
                            string outPdf = ToolManager.BuildUniqueOutputPath(pdf, baseOutDir, "pdf");
                            string args = "trim -pages " + ToolManager.QuoteArg(pages) + " " + ToolManager.QuoteArg(pdf) + " " + ToolManager.QuoteArg(outPdf);
                            RunOnUi(delegate { AppendLog("> pdfcpu " + args); SetStatus("Extraindo páginas " + pages + "...", false); });
                            exitCode = RunToolProcess(exePath, args,
                                delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                            if (exitCode == 0 && File.Exists(outPdf)) finalNote = "✓" + FormatFileSavingsNote(pdf, outPdf);
                        }
                        else
                        {
                            for (int i = 0; i < inputs.Count && !_cancelRequested; i++)
                            {
                                string pdf = inputs[i];
                                string outPdf = ToolManager.BuildUniqueOutputPath(pdf, baseOutDir, "pdf");
                                string args = "optimize " + ToolManager.QuoteArg(pdf) + " " + ToolManager.QuoteArg(outPdf);
                                RunOnUi(delegate { AppendLog("> pdfcpu " + args); SetStatus("Comprimindo " + Path.GetFileName(pdf) + "...", false); });
                                exitCode = RunToolProcess(exePath, args,
                                    delegate(string l) { RunOnUi(delegate { AppendLog(l); }); },
                                    delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) lastErr = l.Trim(); RunOnUi(delegate { AppendLog(l); }); });
                                if (exitCode != 0) break;
                                string note = FormatFileSavingsNote(pdf, outPdf);
                                finalNote = string.IsNullOrEmpty(note) ? "✓ PDF otimizado" : ("✓" + note);
                                RunOnUi(delegate { AppendLog("Salvo: " + outPdf + note); });
                            }
                        }
                    }
                }
                catch (Exception ex) { exitCode = -1; lastErr = ex.Message; }

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();
                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Operação cancelada após " + elapsedStr + ".", false);
                    }
                    else if (exitCode == 0)
                    {
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        if (!string.IsNullOrEmpty(finalNote))
                        {
                            _lblFilesOutputPreview.Text = finalNote;
                            _lblFilesOutputPreview.ForeColor = BrandTheme.Success;
                        }
                        SetStatus("Concluído em " + elapsedStr + "!", false);
                    }
                    else
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        SetStatus(string.IsNullOrEmpty(lastErr) ? "Erro ao processar arquivo. Consulte os detalhes." : lastErr, true);
                    }
                });
            });
        }

        private void SetFilesBusy(bool busy)
        {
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
        }
    }
}
