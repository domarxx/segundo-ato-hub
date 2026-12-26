using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private readonly List<string> _convInputFiles = new List<string>();

        // Convert / Media tab controls (FFmpeg — context-aware + automatic ffprobe header)
        private GlassPanel _panelConvert;
        private CrispLabel _lblConvOriginHeader;
        private CrispLabel _lblConvOutputPreview;
        private CrispLabel _lblConvFilesError;
        private StyledTextBox _txtConvFiles;
        private IconButton _btnPickFiles;
        private IconButton _btnClearFiles;
        private string _convInputKind = "video"; // video | audio | image | cbz
        private int _convProbeGen = 0;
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
        private StyledTextBox _txtConvTargetMb;
        private IconButton _btnConvMute;
        private IconButton _btnConvNormalize;
        private ChipButton _btnConvRotate;
        private int _convRotStep = 0; // 0=none, 1=cw90, 2=rot180, 3=ccw90
        private ChipButton _btnConvFps;
        private int _convFpsStep = 0; // 0=orig, 1=60, 2=30, 3=24
        private StyledTextBox _txtConvTrimStart;
        private StyledTextBox _txtConvTrimEnd;
        private RangeTrimSlider _convTrimSlider;
        private CrispLabel _lblConvTrim;
        private CrispLabel _lblConvResolution, _lblConvQuality, _lblConvSize, _lblConvAdjustments;
        private bool _syncingConvTrim = false;
        private PillButton _btnConvert;
        private IconButton _btnOpenConvFolder;


        private void BuildConvertTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelConvert = new GlassPanel();
            _panelConvert.Location = new Point(cardPad, cardPad);
            _panelConvert.Width = contentW;
            _panelConvert.Visible = false;

            int y = 0;
            int iconBtnW = S(34);

            // Input files (automatic ffprobe summary in header)
            _lblConvOriginHeader = CreateSectionLabel("ORIGEM · ARQUIVOS LOCAIS", 0, y, contentW);
            _lblConvOriginHeader.LeadingIcon = LabelIconKind.SourceOut;
            _lblConvOriginHeader.IconColor = BrandTheme.Accent;
            _panelConvert.Controls.Add(_lblConvOriginHeader);
            y += S(20);

            int filesW = contentW - (iconBtnW * 2) - (gap * 2);

            _txtConvFiles = new StyledTextBox(false);
            _txtConvFiles.Placeholder = "Arraste vídeos, áudios, imagens ou .cbz aqui...";
            _txtConvFiles.Inner.ReadOnly = true;
            _txtConvFiles.Location = new Point(0, y);
            _txtConvFiles.Size = new Size(filesW, S(34));
            _panelConvert.Controls.Add(_txtConvFiles);

            _btnPickFiles = new IconButton(IconKind.FilePick, "Escolher mídia");
            _btnPickFiles.Location = new Point(filesW + gap, y);
            _btnPickFiles.Size = new Size(iconBtnW, S(34));
            _btnPickFiles.Click += delegate { PickConvertFiles(); };
            _panelConvert.Controls.Add(_btnPickFiles);
            tip.SetToolTip(_btnPickFiles, "Escolher arquivo(s) de vídeo, áudio, imagem ou CBZ — o Hub detecta o tipo e mostra os dados técnicos automaticamente");

            _btnClearFiles = new IconButton(IconKind.Trash, "Limpar arquivos");
            _btnClearFiles.Location = new Point(_btnPickFiles.Right + gap, y);
            _btnClearFiles.Size = new Size(iconBtnW, S(34));
            _btnClearFiles.Click += delegate
            {
                _convInputFiles.Clear();
                _convProbeGen++;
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

            // Output folder + live output preview badge
            int previewW = S(260);
            CrispLabel lblConvDest = CreateSectionLabel("DESTINO · PASTA NO PC", 0, y, contentW - previewW - S(8));
            lblConvDest.LeadingIcon = LabelIconKind.DestIn;
            lblConvDest.IconColor = BrandTheme.Foreground;
            _panelConvert.Controls.Add(lblConvDest);

            _lblConvOutputPreview = new CrispLabel();
            _lblConvOutputPreview.AlignRight = true;
            _lblConvOutputPreview.Font = BrandAssets.CreateBodyFont(7.7f, FontStyle.Bold);
            _lblConvOutputPreview.ForeColor = BrandTheme.MutedForeground;
            _lblConvOutputPreview.Location = new Point(contentW - previewW, y - S(1));
            _lblConvOutputPreview.Size = new Size(previewW, S(18));
            _lblConvOutputPreview.Text = "";
            _panelConvert.Controls.Add(_lblConvOutputPreview);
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
            _lblConvResolution = CreateSectionLabel("RESOLUÇÃO", fmtW + colGap, y, resW);
            _panelConvert.Controls.Add(_lblConvResolution);
            y += S(20);

            _cmbConvFormat = new CleanSelectBox();
            _cmbConvFormat.Location = new Point(0, y);
            _cmbConvFormat.Size = new Size(fmtW, S(34));
            _cmbConvFormat.SelectedIndexChanged += delegate { UpdateConvertControlStates(); };
            _panelConvert.Controls.Add(_cmbConvFormat);

            _cmbConvRes = new CleanSelectBox();
            _cmbConvRes.Location = new Point(fmtW + colGap, y);
            _cmbConvRes.Size = new Size(resW, S(34));
            _cmbConvRes.SelectedIndexChanged += delegate { UpdateConvertOutputPreview(""); };
            _panelConvert.Controls.Add(_cmbConvRes);
            y += S(46);

            // Row 2: Tactile 1-click controls — Quality chips (left) | Target Max MB (mid) | Audio/Rotate/FPS (right)
            _lblConvQuality = CreateSectionLabel("QUALIDADE", 0, y, S(246));
            _lblConvSize = CreateSectionLabel("MÁX. (MB)", S(254), y, S(72));
            _lblConvAdjustments = CreateSectionLabel("ÁUDIO · ROTAÇÃO · FPS", S(334), y, S(246));
            _panelConvert.Controls.AddRange(new Control[] { _lblConvQuality, _lblConvSize, _lblConvAdjustments });
            y += S(20);

            int chipGap = S(6);
            int qx = 0;
            _chipQualHigh = CreateQualityChip("Alta", "high", qx, y, S(54), tip, "Qualidade alta (CRF 18 / WebP 90)"); qx += S(54) + chipGap;
            _chipQualBalanced = CreateQualityChip("Padrão", "balanced", qx, y, S(64), tip, "Qualidade equilibrada (CRF 23 / WebP 80)"); qx += S(64) + chipGap;
            _chipQualCompact = CreateQualityChip("Leve", "compact", qx, y, S(54), tip, "Compacta / Web (CRF 28 / WebP 68)"); qx += S(54) + chipGap;
            _chipQualCopy = CreateQualityChip("Copiar", "copy", qx, y, S(56), tip, "Manter o vídeo original sem recodificar");
            _chipQualBalanced.IsActive = true;

            _txtConvTargetMb = new StyledTextBox(false);
            _txtConvTargetMb.Placeholder = "ex: 10M";
            _txtConvTargetMb.Location = new Point(S(254), y);
            _txtConvTargetMb.Size = new Size(S(72), S(32));
            _txtConvTargetMb.Inner.TextChanged += delegate { UpdateConvertOutputPreview(""); };
            _panelConvert.Controls.Add(_txtConvTargetMb);
            string convTargetTip = "Tamanho máximo do vídeo em MB (2-pass FFmpeg).\nEx: 10 (Discord), 16 (WhatsApp), 25, 50. Deixe vazio para livre.";
            tip.SetToolTip(_txtConvTargetMb, convTargetTip);
            tip.SetToolTip(_txtConvTargetMb.Inner, convTargetTip);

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
            _lblConvTrim = CreateSectionLabel("CORTAR TRECHO (OPCIONAL)", 0, y + S(6), S(260));
            _panelConvert.Controls.Add(_lblConvTrim);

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
            UpdateConvertOutputPreview("");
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

        private static bool IsSpecialVideoPreset(string key)
        {
            return key == "v_obs_alpha" || key == "v_vertical_blur" || key == "v_demo_pr"
                || key == "v_mix_tracks" || key == "v_concat" || key == "v_cut_silence"
                || key == "v_auto_burn_srt" || key == "v_thumb_grid";
        }

        private void UpdateConvertControlStates()
        {
            if (_isBusy || _cmbConvFormat == null) return;
            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            bool isAudio = (fmt != null && fmt.IsAudioOnly);
            bool isGif = (fmt != null && fmt.IsGif);
            bool isCopy = (fmt != null && fmt.IsCopy);
            bool isImage = (fmt != null && fmt.IsImage);
            bool isSpecial = (fmt != null && IsSpecialVideoPreset(fmt.Key));
            bool isVideoOnly = !isAudio && !isImage;

            bool qualityControls = !isAudio && !isGif && !isCopy;

            _cmbConvRes.Enabled = !isAudio && !isSpecial;
            _btnConvRotate.Enabled = !isAudio && !isSpecial;
            _btnConvFps.Enabled = isVideoOnly && !isSpecial;
            _chipQualHigh.Enabled = qualityControls;
            _chipQualBalanced.Enabled = qualityControls;
            _chipQualCompact.Enabled = qualityControls;
            _chipQualCopy.Enabled = isVideoOnly && !isGif && !isCopy && !isSpecial;
            if (_txtConvTargetMb != null) _txtConvTargetMb.Enabled = isVideoOnly && !isGif && !isCopy && !isSpecial;
            _btnConvMute.Enabled = isVideoOnly && !isGif;
            _btnConvNormalize.Enabled = !isGif && !isImage;
            if (_txtConvTrimStart != null) _txtConvTrimStart.Enabled = !isImage;
            if (_txtConvTrimEnd != null) _txtConvTrimEnd.Enabled = !isImage;
            if (_convTrimSlider != null) _convTrimSlider.Enabled = !isImage;
            if (_btnConvert != null)
            {
                LayoutConvertOptions(isAudio, isImage);
                _lblConvTrim.Visible = _txtConvTrimStart.Visible = _txtConvTrimEnd.Visible = _convTrimSlider.Visible = !isImage;
                UpdateConvertAction();
                if (_activeTab == ActiveTab.Convert) ReflowLayout();
            }
            UpdateConvertOutputPreview("");
        }

        private void LayoutConvertOptions(bool audio, bool image)
        {
            bool video = !audio && !image;
            _lblConvResolution.Visible = _cmbConvRes.Visible = !audio;
            _cmbConvFormat.Width = audio ? _panelConvert.Width - S(162) : S(328);
            _lblConvQuality.Visible = _chipQualHigh.Visible = _chipQualBalanced.Visible = _chipQualCompact.Visible = !audio;
            _lblConvSize.Visible = _txtConvTargetMb.Visible = _chipQualCopy.Visible = video;
            _btnConvMute.Visible = _btnConvFps.Visible = video;
            _btnConvRotate.Visible = !audio;
            _btnConvNormalize.Visible = !image;
            _lblConvAdjustments.Text = audio ? "NORMALIZAR VOLUME" : image ? "ROTAÇÃO" : "ÁUDIO · ROTAÇÃO · FPS";
            _lblConvAdjustments.Left = audio ? _cmbConvFormat.Right + S(12) : image ? _cmbConvRes.Left : _btnConvMute.Left;
            _lblConvAdjustments.Top = audio ? _lblConvResolution.Top : _lblConvQuality.Top;
            _lblConvAdjustments.Width = _panelConvert.Width - _lblConvAdjustments.Left;
            _btnConvNormalize.Left = audio ? _lblConvAdjustments.Left : _btnConvMute.Right + S(6);
            _btnConvNormalize.Top = audio ? _cmbConvFormat.Top : _btnConvMute.Top;
            _btnConvNormalize.Width = audio ? _lblConvAdjustments.Width : _btnConvMute.Width;
            _btnConvRotate.Left = image ? _lblConvAdjustments.Left : _btnConvNormalize.Right + S(6);
            _btnConvRotate.Width = image ? _panelConvert.Width - _btnConvRotate.Left : S(68);
            int trimTop = audio ? _lblConvQuality.Top : _chipQualHigh.Top + S(46);
            _lblConvTrim.Top = trimTop + S(6);
            _txtConvTrimStart.Top = _txtConvTrimEnd.Top = trimTop;
            _convTrimSlider.Top = trimTop + S(34);
            _btnConvert.Top = _btnOpenConvFolder.Top = image ? trimTop : _convTrimSlider.Bottom + S(8);
            _panelConvert.Height = _btnConvert.Bottom + S(2);
            if (image || audio)
            {
                _btnConvMute.IsActive = false;
                if (_convQualityKey == "copy") SelectConvertQuality("balanced");
            }
        }

        private void UpdateConvertAction()
        {
            if (_isBusy) return;
            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            string key = fmt == null ? "" : fmt.Key;
            switch (key)
            {
                case "v_concat": _btnConvert.Text = "JUNTAR VÍDEOS"; break;
                case "v_cut_silence": _btnConvert.Text = "REMOVER SILÊNCIOS"; break;
                case "v_auto_srt": _btnConvert.Text = "GERAR LEGENDAS"; break;
                case "v_auto_burn_srt": _btnConvert.Text = "EMBUTIR LEGENDAS"; break;
                case "a_detect_peaks": _btnConvert.Text = "DETECTAR PICOS DE ÁUDIO"; break;
                case "i_favicon_pack": _btnConvert.Text = "GERAR ÍCONES"; break;
                case "i_twitch_emotes": _btnConvert.Text = "GERAR EMOTES"; break;
                case "i_cbz": _btnConvert.Text = "GERAR CBZ"; break;
                case "i_upscale_2x": _btnConvert.Text = "AMPLIAR 2×"; break;
                case "i_upscale_4x": _btnConvert.Text = "AMPLIAR 4×"; break;
                default:
                    _btnConvert.Text = _convInputFiles.Count > 1 ? string.Format("CONVERTER {0} ARQUIVOS", _convInputFiles.Count)
                        : _convInputKind == "image" ? "CONVERTER IMAGEM" : "CONVERTER ARQUIVO";
                    break;
            }
        }

        private void UpdateConvertOutputPreview(string finishedSummary)
        {
            if (_lblConvOutputPreview == null) return;
            if (!string.IsNullOrEmpty(finishedSummary))
            {
                _lblConvOutputPreview.Text = finishedSummary;
                _lblConvOutputPreview.ForeColor = BrandTheme.Success;
                return;
            }
            ConvertFormatPreset fmt = _cmbConvFormat != null ? _cmbConvFormat.SelectedItem as ConvertFormatPreset : null;
            if (fmt == null || fmt.IsSeparator) { _lblConvOutputPreview.Text = ""; return; }

            double targetMb = (_txtConvTargetMb != null && _txtConvTargetMb.Enabled)
                ? ToolManager.ParseTargetSizeMb(_txtConvTargetMb.Text) : 0;
            string resKey = (_cmbConvRes != null && _cmbConvRes.Enabled) ? GetSelectedOptionKey(_cmbConvRes) : "orig";
            string resTag = (resKey == "orig" || string.IsNullOrEmpty(resKey)) ? "" : (" · " + (resKey == "vertical" ? "9:16" : (resKey + "p")));
            string qTag = _convQualityKey == "high" ? "Alta" : (_convQualityKey == "compact" ? "Leve" : (_convQualityKey == "copy" ? "Copiar" : "Padrão"));

            if (fmt.Key == "v_cut_silence")
                _lblConvOutputPreview.Text = "→ MP4 sem pausas (-32dB)";
            else if (fmt.Key == "v_vertical_blur")
                _lblConvOutputPreview.Text = "→ MP4 9:16 com Blur (1080×1920)";
            else if (fmt.Key == "v_demo_pr")
                _lblConvOutputPreview.Text = "→ MP4 Demo leve (≤1280p · 30fps)";
            else if (fmt.Key == "v_obs_alpha")
                _lblConvOutputPreview.Text = "→ WEBM VP9 com transparência OBS";
            else if (fmt.Key == "v_mix_tracks")
                _lblConvOutputPreview.Text = "→ MP4 com trilhas mixadas";
            else if (fmt.Key == "v_concat")
                _lblConvOutputPreview.Text = "→ MP4 compilado da fila";
            else if (fmt.Key == "v_thumb_grid")
                _lblConvOutputPreview.Text = "→ PNG grade 3×3 (9 frames)";
            else if (fmt.Key == "a_clean_voice" || fmt.Key == "a_clean_voice_mp3")
                _lblConvOutputPreview.Text = "→ Voz limpa (-14 LUFS · sem chiado)";
            else if (fmt.Key == "a_detect_peaks")
                _lblConvOutputPreview.Text = "→ TXT com timestamps de picos de áudio";
            else if (fmt.Key == "v_auto_srt")
                _lblConvOutputPreview.Text = "→ .SRT legenda PT-BR (whisper.cpp)";
            else if (fmt.Key == "v_auto_burn_srt")
                _lblConvOutputPreview.Text = "→ MP4 com legenda PT-BR embutida";
            else if (fmt.Key == "i_twitch_emotes")
                _lblConvOutputPreview.Text = "→ 3 PNGs (112 · 56 · 28 px)";
            else if (fmt.Key == "i_favicon_pack")
                _lblConvOutputPreview.Text = "→ .ico + 180/192/512 + HTML";
            else if (fmt.Key == "i_upscale_2x" || fmt.Key == "i_upscale_4x")
                _lblConvOutputPreview.Text = "→ IA " + (fmt.Key == "i_upscale_2x" ? "2x" : "4x") + " (PNG)";
            else if (fmt.Key == "i_cbz")
                _lblConvOutputPreview.Text = "→ CBZ otimizado (WebP · " + qTag + ")";
            else if (targetMb > 0)
                _lblConvOutputPreview.Text = string.Format(CultureInfo.InvariantCulture, "→ MP4 · Máx. {0:0.#} MB{1}", targetMb, resTag);
            else if (fmt.IsImage)
                _lblConvOutputPreview.Text = "→ " + fmt.Extension.ToUpperInvariant() + " · " + qTag + resTag;
            else if (fmt.IsAudioOnly)
                _lblConvOutputPreview.Text = "→ Áudio " + fmt.Extension.ToUpperInvariant();
            else
                _lblConvOutputPreview.Text = "→ " + fmt.Extension.ToUpperInvariant() + " · " + qTag + resTag;
            _lblConvOutputPreview.ForeColor = BrandTheme.MutedForeground;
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
            if (_convInputFiles.Count == 0)
            {
                if (_lblConvOriginHeader != null)
                {
                    _lblConvOriginHeader.Text = "ORIGEM · ARQUIVOS LOCAIS";
                    _lblConvOriginHeader.ForeColor = BrandTheme.MutedForeground;
                    if (_tip != null) _tip.SetToolTip(_lblConvOriginHeader, "");
                }
                return;
            }
            string firstFile = _convInputFiles[0];
            int gen = ++_convProbeGen;

            if (firstFile.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
            {
                _convTrimSlider.SetDuration(600.0, false);
                long sz = 0;
                try { sz = new FileInfo(firstFile).Length; } catch { }
                _lblConvOriginHeader.Text = "ORIGEM · CBZ · " + ToolManager.FormatBytesReadable(sz).ToUpperInvariant();
                _lblConvOriginHeader.ForeColor = BrandTheme.Foreground;
                return;
            }

            if (ToolManager.IsImageFile(firstFile)) _convTrimSlider.SetDuration(600.0, false);
            _lblConvOriginHeader.Text = "ORIGEM · ANALISANDO ARQUIVO...";
            _lblConvOriginHeader.ForeColor = BrandTheme.MutedForeground;

            ThreadPool.QueueUserWorkItem(delegate
            {
                string ffprobe = ToolManager.GetFfprobePath();
                string json = "";
                if (!string.IsNullOrEmpty(ffprobe))
                {
                    try
                    {
                        ProcessStartInfo psi = CreateToolStartInfo(ffprobe, "-v quiet -print_format json -show_format -show_streams " + ToolManager.QuoteArg(firstFile));
                        using (Process p = Process.Start(psi))
                        {
                            json = p.StandardOutput.ReadToEnd();
                            p.WaitForExit(6000);
                        }
                    }
                    catch { }
                }

                double dur = ToolManager.IsImageFile(firstFile) ? 0 : ToolManager.ProbeDurationSeconds(firstFile);
                string compact = !string.IsNullOrEmpty(json) ? ToolManager.FormatFfprobeCompactHeader(json, firstFile) : "";
                string fullTip = !string.IsNullOrEmpty(json) ? ToolManager.FormatFfprobeInspection(json, firstFile) : "";
                if (string.IsNullOrEmpty(compact))
                {
                    try
                    {
                        FileInfo fi = new FileInfo(firstFile);
                        compact = Path.GetExtension(firstFile).TrimStart('.').ToUpperInvariant() + " · " + ToolManager.FormatBytesReadable(fi.Length).ToUpperInvariant();
                    }
                    catch { }
                }

                RunOnUi(delegate
                {
                    if (gen != _convProbeGen || _convInputFiles.Count == 0 || _convInputFiles[0] != firstFile) return;
                    if (!string.IsNullOrEmpty(compact))
                    {
                        string multi = _convInputFiles.Count > 1 ? (" (+" + (_convInputFiles.Count - 1) + ")") : "";
                        _lblConvOriginHeader.Text = "ORIGEM · " + compact + multi;
                        _lblConvOriginHeader.ForeColor = BrandTheme.Foreground;
                    }
                    if (_tip != null && !string.IsNullOrEmpty(fullTip))
                    {
                        _tip.SetToolTip(_lblConvOriginHeader, fullTip);
                        _tip.SetToolTip(_txtConvFiles, fullTip);
                    }
                    if (dur > 0)
                    {
                        _syncingConvTrim = true;
                        _convTrimSlider.SetDuration(dur, true);
                        _txtConvTrimStart.Text = "";
                        _txtConvTrimEnd.Text = "";
                        _syncingConvTrim = false;
                    }
                });
            });
        }

        private void PopulateConvertPresets()
        {
            PopulateConvertFormatsForKind("video");

            _cmbConvRes.Items.Add(new OptionItem("orig", "Original (manter)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("2160", "4K (2160p)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("1080", "1080p (Full HD)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("720", "720p (HD)", "", false));
            _cmbConvRes.Items.Add(new OptionItem("480", "480p", "", false));
            _cmbConvRes.Items.Add(new OptionItem("vertical", "Vertical 1080x1920 (Reels/Shorts)", "", false));
            _cmbConvRes.SelectedIndex = 0;
            UpdateConvertControlStates();
        }

        private void AddAudioFormats(bool audioInput)
        {
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_mp3", "MP3 · 320 kbps", "mp3", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_wav", "WAV · PCM 16-bit (edição)", "wav", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_flac", "FLAC · Lossless", "flac", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_m4a", "M4A · AAC 256 kbps", "m4a", true, false, false, false, false));
            if (audioInput)
            {
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_opus", "OPUS · 192 kbps", "opus", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_ogg", "OGG · Vorbis", "ogg", true, false, false, false, false));
            }
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("sep_tools", "── VOZ E LEGENDAS ──", "", true, false, false, false, true));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_clean_voice", "WAV · Limpar Voz (Tirar ruído + -14 LUFS)", "wav", true, false, false, false, false));
            if (audioInput)
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_clean_voice_mp3", "MP3 · Limpar Voz (Tirar ruído + -14 LUFS)", "mp3", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_detect_peaks", "TXT · Detectar picos de áudio / hype (VODs)", "txt", true, false, false, false, false));
            _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_auto_srt", "SRT · Legenda automática PT-BR (whisper.cpp · Beta)", "srt", true, false, false, false, false));
        }

        private void PopulateConvertFormatsForKind(string kind)
        {
            _convInputKind = kind;
            _cmbConvFormat.Items.Clear();

            if (kind == "cbz")
            {
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_cbz", "CBZ · Otimizar páginas para WebP (.cbz)", "cbz", false, false, false, false, true, false));
                _cmbConvFormat.SelectedIndex = 0;
            }
            else if (kind == "image")
            {
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_webp", "WEBP · Otimizado para Web (super leve)", "webp", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_jpg", "JPG · Otimizado para Web", "jpg", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_png", "PNG · Compactado sem perda", "png", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_avif", "AVIF · Ultra compacto (web moderna)", "avif", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_upscale_2x", "IA Upscale 2x (Beta) · Ampliar resolução (Real-ESRGAN)", "png", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_upscale_4x", "IA Upscale 4x (Beta) · Ampliar resolução (Real-ESRGAN)", "png", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_twitch_emotes", "Emotes Twitch · Gerar 112 · 56 · 28 px (PNG)", "png", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_favicon_pack", "Favicon + App Icons (.ico + 180 · 192 · 512 px)", "ico", false, false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("i_cbz", "Empacotar fila em quadrinho (.cbz)", "cbz", false, false, false, false, true, false));
                _cmbConvFormat.SelectedIndex = 0;
            }
            else if (kind == "audio")
            {
                AddAudioFormats(true);
                _cmbConvFormat.SelectedIndex = 0;
            }
            else
            {
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("sep_cv", "── VÍDEO ──", "", false, false, false, false, true));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_h264", "MP4 · H.264 / AAC (universal)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_hevc", "MP4 · H.265 / HEVC (compacto)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mp4_copy", "MP4 · Remux rápido (sem recodificar)", "mp4", false, true, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_vertical_blur", "MP4 · Vertical 9:16 com fundo Blur (Reels/Shorts)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_demo_pr", "MP4 · Demo GitHub / PR (ultra leve)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_obs_alpha", "WEBM · Transparente OBS / Stinger (VP9 Alpha)", "webm", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mix_tracks", "MP4 · Mixar todas as trilhas de áudio (OBS)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_concat", "MP4 · Juntar vídeos da fila (Compilado)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_cut_silence", "MP4 · Cortar silêncios automático (Beta)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_auto_burn_srt", "MP4 · Legenda automática embutida PT-BR (Beta)", "mp4", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mov_prores", "MOV · ProRes 422 (Resolve / Premiere)", "mov", false, false, false, true, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_mkv", "MKV · H.264 / AAC", "mkv", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_webm", "WEBM · VP9 / Opus (web)", "webm", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_avi", "AVI · MPEG-4", "avi", false, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_gif", "GIF animado (paleta otimizada)", "gif", false, false, true, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_thumb_grid", "PNG · Grade 3x3 de capas / frames (Thumbnail)", "png", false, false, false, false, true, false));

                _cmbConvFormat.Items.Add(new ConvertFormatPreset("sep_ca", "── EXTRAIR ÁUDIO ──", "", true, false, false, false, true));
                AddAudioFormats(false);
                _cmbConvFormat.SelectedIndex = 1;
            }
            UpdateConvertControlStates();
        }

        private void PickConvertFiles()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Escolher arquivo(s) para converter";
                ofd.Multiselect = true;
                ofd.Filter = "Vídeos, Áudios, Imagens e CBZ|*.mp4;*.mkv;*.mov;*.webm;*.avi;*.flv;*.m4v;*.ts;*.wmv;*.mp3;*.wav;*.flac;*.m4a;*.ogg;*.opus;*.aac;*.wma;*.gif;*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tif;*.tiff;*.avif;*.cbz|Todos os arquivos|*.*";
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
                if (_convInputKind != "video") PopulateConvertFormatsForKind("video");
                UpdateConvertAction();
                ProbeFirstConvertFileDuration();
                return;
            }

            string first = _convInputFiles[0];
            string detectedKind = first.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase) ? "cbz"
                : (ToolManager.IsImageFile(first) ? "image"
                : (ToolManager.IsAudioFile(first) ? "audio" : "video"));
            if (detectedKind != _convInputKind) PopulateConvertFormatsForKind(detectedKind);

            if (_convInputFiles.Count == 1)
            {
                _txtConvFiles.Text = first;
            }
            else
            {
                _txtConvFiles.Text = string.Format("{0} arquivos na fila ({1}, ...)", _convInputFiles.Count, Path.GetFileName(first));
            }
            UpdateConvertAction();
            ProbeFirstConvertFileDuration();
        }

        private static string FormatFileSavingsNote(string inFile, string outFile)
        {
            try
            {
                long inLen = new FileInfo(inFile).Length;
                long outLen = new FileInfo(outFile).Length;
                if (inLen <= 0 || outLen <= 0) return "";
                int pct = (int)Math.Round((1.0 - ((double)outLen / (double)inLen)) * 100.0);
                string delta = pct >= 0 ? ("-" + pct + "%") : ("+" + (-pct) + "%");
                return string.Format(" ({0} → {1} · {2})", ToolManager.FormatBytesReadable(inLen), ToolManager.FormatBytesReadable(outLen), delta);
            }
            catch { return ""; }
        }


        private void SetConvertBusy(bool busy)
        {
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
        }
    }
}
