using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
            _cmbConvRes.SelectedIndexChanged += delegate { UpdateConvertOutputPreview(""); };
            _panelConvert.Controls.Add(_cmbConvRes);
            y += S(46);

            // Row 2: Tactile 1-click controls — Quality chips (left) | Target Max MB (mid) | Audio/Rotate/FPS (right)
            _panelConvert.Controls.Add(CreateSectionLabel("QUALIDADE", 0, y, S(246)));
            _panelConvert.Controls.Add(CreateSectionLabel("TAM. MÁX", S(254), y, S(72)));
            _panelConvert.Controls.Add(CreateSectionLabel("ÁUDIO · ROTAÇÃO · FPS", S(334), y, S(246)));
            y += S(20);

            int chipGap = S(6);
            int qx = 0;
            _chipQualHigh = CreateQualityChip("Alta", "high", qx, y, S(54), tip, "Qualidade alta (CRF 18 / WebP 90)"); qx += S(54) + chipGap;
            _chipQualBalanced = CreateQualityChip("Padrão", "balanced", qx, y, S(64), tip, "Qualidade equilibrada (CRF 23 / WebP 80)"); qx += S(64) + chipGap;
            _chipQualCompact = CreateQualityChip("Leve", "compact", qx, y, S(54), tip, "Compacta / Web (CRF 28 / WebP 68)"); qx += S(54) + chipGap;
            _chipQualCopy = CreateQualityChip("Copy", "copy", qx, y, S(56), tip, "Copiar stream sem recodificar (instantâneo)");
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
            UpdateConvertOutputPreview("");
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

            double targetMb = (!fmt.IsAudioOnly && !fmt.IsGif && !fmt.IsImage && _txtConvTargetMb != null)
                ? ToolManager.ParseTargetSizeMb(_txtConvTargetMb.Text) : 0;
            string resKey = (_cmbConvRes != null) ? GetSelectedOptionKey(_cmbConvRes) : "orig";
            string resTag = (resKey == "orig" || string.IsNullOrEmpty(resKey)) ? "" : (" · " + (resKey == "vertical" ? "9:16" : (resKey + "p")));
            string qTag = _convQualityKey == "high" ? "Alta" : (_convQualityKey == "compact" ? "Leve" : (_convQualityKey == "copy" ? "Copy" : "Padrão"));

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
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_mp3", "MP3 · 320 kbps", "mp3", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_wav", "WAV · PCM 16-bit (edição)", "wav", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_clean_voice", "WAV · Limpar Voz (Tirar ruído + -14 LUFS)", "wav", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_detect_peaks", "TXT · Detectar picos de áudio / hype (VODs)", "txt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_auto_srt", "SRT · Legenda automática PT-BR (whisper.cpp · Beta)", "srt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_clean_voice_mp3", "MP3 · Limpar Voz (Tirar ruído + -14 LUFS)", "mp3", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_detect_peaks", "TXT · Detectar picos de áudio / hype (VODs)", "txt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_auto_srt", "SRT · Legenda automática PT-BR (whisper.cpp · Beta)", "srt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_flac", "FLAC · Lossless", "flac", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_m4a", "M4A · AAC 256 kbps", "m4a", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_opus", "OPUS · 192 kbps", "opus", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_ogg", "OGG · Vorbis", "ogg", true, false, false, false, false));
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
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_mp3", "MP3 · 320 kbps", "mp3", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_wav", "WAV · PCM 16-bit (edição)", "wav", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_clean_voice", "WAV · Limpar Voz (Tirar ruído + -14 LUFS)", "wav", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_detect_peaks", "TXT · Detectar picos de áudio / hype (VODs)", "txt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("v_auto_srt", "SRT · Legenda automática PT-BR (whisper.cpp · Beta)", "srt", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_flac", "FLAC · Lossless", "flac", true, false, false, false, false));
                _cmbConvFormat.Items.Add(new ConvertFormatPreset("a_m4a", "M4A · AAC 256 kbps", "m4a", true, false, false, false, false));
                _cmbConvFormat.SelectedIndex = 1;
            }
            UpdateConvertControlStates();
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

            // If user is already on Arquivos tab, add dropped files/folders there directly
            if (_activeTab == ActiveTab.Files)
            {
                int addedFilesTab = 0;
                foreach (string path in dropped)
                {
                    if ((File.Exists(path) || Directory.Exists(path)) && !_filesInputList.Contains(path))
                    {
                        _filesInputList.Add(path);
                        addedFilesTab++;
                    }
                }
                if (addedFilesTab > 0)
                {
                    AutoAdjustFilesModeFromInputs();
                    UpdateFilesInputSummary();
                    SetStatus(addedFilesTab == 1 ? "Item carregado em Arquivos." : (addedFilesTab + " itens carregados em Arquivos."), false);
                }
                return;
            }

            // Dropping a local folder sends it straight to the Drive tab (PC -> Drive upload)
            if (dropped.Length == 1 && Directory.Exists(dropped[0]))
            {
                SwitchTab(ActiveTab.Drive);
                _txtDriveUrl.Text = dropped[0];
                SetStatus("Pasta local carregada na Origem. Cole o link de destino do Drive para enviar.", false);
                return;
            }

            // Smart routing: PDFs and archives (.zip, .7z, .rar, .tar.gz, .iso) go straight to Arquivos
            bool allPdf = true;
            bool anyArchive = false;
            int validFiles = 0;
            foreach (string path in dropped)
            {
                if (!File.Exists(path)) continue;
                validFiles++;
                string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
                if (ext != ".pdf") allPdf = false;
                if (ToolManager.IsArchiveFile(path)) anyArchive = true;
            }
            if (validFiles > 0 && (allPdf || anyArchive))
            {
                int addedFiles = 0;
                foreach (string path in dropped)
                {
                    if (File.Exists(path) && !_filesInputList.Contains(path))
                    {
                        _filesInputList.Add(path);
                        addedFiles++;
                    }
                }
                if (addedFiles > 0)
                {
                    SwitchTab(ActiveTab.Files);
                    AutoAdjustFilesModeFromInputs();
                    UpdateFilesInputSummary();
                    SetStatus(allPdf
                        ? (addedFiles == 1 ? "PDF carregado em Arquivos." : (addedFiles + " PDFs carregados em Arquivos."))
                        : (addedFiles == 1 ? "Arquivo compactado carregado em Arquivos." : (addedFiles + " arquivos carregados em Arquivos.")), false);
                }
                return;
            }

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
                SetStatus(added == 1 ? "Arquivo carregado em Mídia." : (added + " arquivos carregados em Mídia."), false);
            }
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
                _btnConvert.Text = "CONVERTER ARQUIVO";
                if (_convInputKind != "video") PopulateConvertFormatsForKind("video");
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
                _btnConvert.Text = detectedKind == "image" ? "OTIMIZAR / CONVERTER IMAGEM" : "CONVERTER ARQUIVO";
            }
            else
            {
                _txtConvFiles.Text = string.Format("{0} arquivos na fila ({1}, ...)", _convInputFiles.Count, Path.GetFileName(first));
                _btnConvert.Text = string.Format("CONVERTER {0} ARQUIVOS", _convInputFiles.Count);
            }
            ProbeFirstConvertFileDuration();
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

            ConvertFormatPreset fmt = _cmbConvFormat.SelectedItem as ConvertFormatPreset;
            if (fmt == null || fmt.IsSeparator) return;

            bool isUpscale = (fmt.Key == "i_upscale_2x" || fmt.Key == "i_upscale_4x");
            bool isWhisper = (fmt.Key == "v_auto_srt" || fmt.Key == "v_auto_burn_srt");
            bool isNativeIconJob = (fmt.Key == "i_twitch_emotes" || fmt.Key == "i_favicon_pack");
            if (isUpscale)
            {
                if (!EnsureSingleToolReadyOrPrompt("realesrgan", delegate { StartConvert(); })) return;
            }
            else if (isWhisper)
            {
                if (!EnsureToolsReadyOrPrompt(false, true, delegate { StartConvert(); })) return;
                if (!EnsureSingleToolReadyOrPrompt("whisper", delegate { StartConvert(); })) return;
            }
            else if (!isNativeIconJob)
            {
                if (!EnsureToolsReadyOrPrompt(false, true, delegate { StartConvert(); })) return;
            }

            SaveConfig();

            List<string> filesSnapshot = new List<string>(_convInputFiles);

            string qualKey = _convQualityKey;
            string resKey = GetSelectedOptionKey(_cmbConvRes);
            string[] fpsKeys = new string[] { "orig", "60", "30", "24" };
            string fpsKey = fpsKeys[_convFpsStep];
            string[] rotKeys = new string[] { "none", "cw90", "rot180", "ccw90" };
            string rotKey = rotKeys[_convRotStep];
            string trimStart = _txtConvTrimStart.Text.Trim();
            string trimEnd = _txtConvTrimEnd.Text.Trim();
            string audioKey = _btnConvMute.IsActive ? "mute" : (_btnConvNormalize.IsActive ? "loudnorm" : "keep");
            double targetMb = (!fmt.IsAudioOnly && !fmt.IsGif && !fmt.IsImage && !IsSpecialVideoPreset(fmt.Key))
                ? ToolManager.ParseTargetSizeMb(_txtConvTargetMb.Text) : 0;

            BeginBusyState("CONVERTENDO", true, true);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                int succeeded = 0;
                int failed = 0;
                string lastError = "";
                string ffmpegExe = ToolManager.GetFfmpegPath();

                // Concat all video files in queue into one compilation
                if (fmt.Key == "v_concat")
                {
                    if (filesSnapshot.Count < 2)
                    {
                        failed = 1;
                        lastError = "Adicione pelo menos 2 vídeos na fila para juntar em compilado.";
                    }
                    else
                    {
                        string outDir = sameFolder ? Path.GetDirectoryName(filesSnapshot[0]) : customOutDir;
                        string outConcat = ToolManager.BuildUniqueOutputPath(filesSnapshot[0], outDir, "mp4");
                        string cErr;
                        int ec = ConcatVideosWithFfmpeg(filesSnapshot, outConcat, out cErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded = 1;
                            RunOnUi(delegate { AppendLog("Salvo compilado: " + outConcat); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed = 1;
                            lastError = string.IsNullOrEmpty(cErr) ? "Erro ao juntar vídeos." : cErr;
                        }
                    }
                    filesSnapshot.Clear();
                }

                // Pack a queue of loose images into one optimized .cbz when format is CBZ
                if (fmt.Key == "i_cbz")
                {
                    List<string> looseImages = new List<string>();
                    List<string> cbzArchives = new List<string>();
                    for (int i = 0; i < filesSnapshot.Count; i++)
                    {
                        if (filesSnapshot[i].EndsWith(".cbz", StringComparison.OrdinalIgnoreCase)) cbzArchives.Add(filesSnapshot[i]);
                        else if (ToolManager.IsImageFile(filesSnapshot[i])) looseImages.Add(filesSnapshot[i]);
                        else { failed++; lastError = "Formato CBZ aceita apenas imagens ou arquivos .cbz."; }
                    }

                    for (int i = 0; i < cbzArchives.Count && !_cancelRequested; i++)
                    {
                        string inCbz = cbzArchives[i];
                        string outDir = sameFolder ? Path.GetDirectoryName(inCbz) : customOutDir;
                        string outCbz = ToolManager.BuildUniqueOutputPath(inCbz, outDir, "cbz");
                        string prefix = cbzArchives.Count > 1 ? string.Format("[{0}/{1}] ", i + 1, cbzArchives.Count) : "";
                        string cbzErr;
                        int ec = OptimizeCbzArchive(inCbz, outCbz, qualKey, resKey, rotKey, prefix, out cbzErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded++;
                            string sizeNote = FormatFileSavingsNote(inCbz, outCbz);
                            RunOnUi(delegate { AppendLog("Salvo: " + outCbz + sizeNote); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed++;
                            if (!string.IsNullOrEmpty(cbzErr)) lastError = cbzErr;
                        }
                    }

                    if (looseImages.Count > 0 && !_cancelRequested)
                    {
                        string firstImg = looseImages[0];
                        string outDir = sameFolder ? Path.GetDirectoryName(firstImg) : customOutDir;
                        string outCbz = ToolManager.BuildUniqueOutputPath(firstImg, outDir, "cbz");
                        string packErr;
                        int ec = PackImagesToCbz(looseImages, outCbz, qualKey, resKey, rotKey, out packErr);
                        if (ec == 0 && !_cancelRequested)
                        {
                            succeeded += looseImages.Count;
                            RunOnUi(delegate { AppendLog("Salvo CBZ (" + looseImages.Count + " páginas): " + outCbz); });
                        }
                        else if (!_cancelRequested)
                        {
                            failed++;
                            if (!string.IsNullOrEmpty(packErr)) lastError = packErr;
                        }
                    }
                }
                else
                for (int i = 0; i < filesSnapshot.Count && !_cancelRequested; i++)
                {
                    string inFile = filesSnapshot[i];
                    if (inFile.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase))
                    {
                        failed++;
                        lastError = "Arquivo .cbz exige o formato 'CBZ · Otimizar / Empacotar quadrinho (.cbz)'.";
                        continue;
                    }
                    string outDir = sameFolder ? Path.GetDirectoryName(inFile) : customOutDir;
                    string outExt = (targetMb > 0) ? "mp4" : fmt.Extension;
                    string outFile = ToolManager.BuildUniqueOutputPath(inFile, outDir, outExt);
                    string prefix = filesSnapshot.Count > 1 ? string.Format("[{0}/{1}] ", i + 1, filesSnapshot.Count) : "";

                    double totalDur = fmt.IsImage ? 0 : ToolManager.ProbeDurationSeconds(inFile);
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
                    job.TargetSizeMb = targetMb;

                    int exitCode = -1;
                    if (isUpscale)
                    {
                        int scale = (fmt.Key == "i_upscale_2x") ? 2 : 4;
                        string esrganExe = ToolManager.GetRealEsrganPath();
                        string uArgs = ToolManager.BuildRealEsrganArguments(inFile, outFile, scale);
                        RunOnUi(delegate
                        {
                            AppendLog("> realesrgan-ncnn-vulkan " + uArgs);
                            _progressBar.Indeterminate = true;
                            SetStatus(prefix + "Upscale IA " + scale + "x: " + Path.GetFileName(inFile) + "...", false);
                        });
                        try
                        {
                            exitCode = RunToolProcess(esrganExe, uArgs,
                                delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                                delegate(string line)
                                {
                                    if (!string.IsNullOrWhiteSpace(line)) lastError = line.Trim();
                                    RunOnUi(delegate { AppendLog(line); });
                                });
                        }
                        catch (Exception ex) { lastError = ex.Message; }
                    }
                    else if (fmt.Key == "v_cut_silence")
                    {
                        string silErr;
                        exitCode = CutSilenceWithFfmpeg(inFile, outFile, prefix, out silErr);
                        if (!string.IsNullOrEmpty(silErr)) lastError = silErr;
                    }
                    else if (fmt.Key == "v_mix_tracks")
                    {
                        string mixErr;
                        exitCode = MixObsAudioTracksWithFfmpeg(inFile, outFile, prefix, out mixErr);
                        if (!string.IsNullOrEmpty(mixErr)) lastError = mixErr;
                    }
                    else if (fmt.Key == "v_thumb_grid")
                    {
                        string gridErr;
                        exitCode = ExtractThumbnailGridWithFfmpeg(inFile, outFile, totalDur, prefix, out gridErr);
                        if (!string.IsNullOrEmpty(gridErr)) lastError = gridErr;
                    }
                    else if (fmt.Key == "a_detect_peaks")
                    {
                        string peakErr;
                        exitCode = DetectAudioPeaksWithFfmpeg(inFile, outFile, prefix, out peakErr);
                        if (!string.IsNullOrEmpty(peakErr)) lastError = peakErr;
                    }
                    else if (fmt.Key == "v_auto_srt" || fmt.Key == "v_auto_burn_srt")
                    {
                        string wErr;
                        exitCode = GenerateWhisperSubtitles(inFile, outFile, fmt.Key == "v_auto_burn_srt", prefix, out wErr);
                        if (!string.IsNullOrEmpty(wErr)) lastError = wErr;
                    }
                    else if (fmt.Key == "i_twitch_emotes")
                    {
                        string emErr;
                        exitCode = GenerateTwitchEmotesNative(inFile, outDir, out emErr);
                        if (!string.IsNullOrEmpty(emErr)) lastError = emErr;
                    }
                    else if (fmt.Key == "i_favicon_pack")
                    {
                        string favErr;
                        exitCode = GenerateFaviconPackNative(inFile, outDir, out favErr);
                        if (!string.IsNullOrEmpty(favErr)) lastError = favErr;
                    }
                    else if (targetMb > 0)
                    {
                        string passErr;
                        exitCode = RunFfmpegTwoPassTargetSize(job, prefix, out passErr);
                        if (!string.IsNullOrEmpty(passErr)) lastError = passErr;
                    }
                    else
                    {
                        string args = ToolManager.BuildFfmpegArguments(job);
                        RunOnUi(delegate
                        {
                            AppendLog("> ffmpeg " + args);
                            _progressBar.Value = 0;
                            _progressBar.Indeterminate = (totalDur <= 0);
                            SetStatus(prefix + "Convertendo: " + Path.GetFileName(inFile), false);
                        });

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
                    }

                    if (exitCode == 0 && !_cancelRequested)
                    {
                        succeeded++;
                        if (!isNativeIconJob)
                        {
                            string sizeNote = FormatFileSavingsNote(inFile, outFile);
                            RunOnUi(delegate
                            {
                                AppendLog("Salvo: " + outFile + sizeNote);
                                if (!string.IsNullOrEmpty(sizeNote)) UpdateConvertOutputPreview("✓" + sizeNote);
                            });
                        }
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

                sw.Stop();
                string elapsedStr = ToolManager.FormatElapsedDuration(sw.Elapsed);

                RunOnUi(delegate
                {
                    EndBusyState();

                    if (_cancelRequested)
                    {
                        _progressBar.Value = 0;
                        _header.SetBadge("CANCELADO", BrandTheme.MutedForeground);
                        SetStatus("Conversão cancelada após " + elapsedStr + ".", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(filesSnapshot.Count > 1
                            ? string.Format("Conversão concluída ({0} arquivos em {1})!", succeeded, elapsedStr)
                            : ("Conversão concluída em " + elapsedStr + "!"), false);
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

        private int RunFfmpegTwoPassTargetSize(FfmpegJobOptions job, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            double totalDur = ToolManager.ProbeDurationSeconds(job.InputFile);
            double sSec = ToolManager.ParseTimecodeSeconds(job.TrimStart);
            double eSec = ToolManager.ParseTimecodeSeconds(job.TrimEnd);
            if (sSec >= 0 && eSec > sSec) totalDur = eSec - sSec;
            else if (sSec > 0 && totalDur > sSec) totalDur -= sSec;
            else if (eSec > 0 && (totalDur <= 0 || eSec < totalDur)) totalDur = eSec;
            if (totalDur <= 0) totalDur = 30.0;

            string passPrefix = Path.Combine(Path.GetTempPath(), "sato_2pass_" + Guid.NewGuid().ToString("N"));
            int exitCode = -1;
            try
            {
                for (int pass = 1; pass <= 2 && !_cancelRequested; pass++)
                {
                    int curPass = pass;
                    string passArgs = ToolManager.BuildFfmpegTargetSizePassArgs(job, totalDur, curPass, passPrefix);
                    RunOnUi(delegate
                    {
                        AppendLog(string.Format("> ffmpeg (pass {0}/2 · alvo {1:0.#} MB) {2}", curPass, job.TargetSizeMb, passArgs));
                        _progressBar.Indeterminate = false;
                        SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Ajustando para {1:0.#} MB (etapa {2}/2)...", prefix, job.TargetSizeMb, curPass), false);
                    });

                    string errCapture = "";
                    exitCode = RunToolProcess(ffmpegExe, passArgs,
                        delegate(string line)
                        {
                            if (line.StartsWith("out_time_us="))
                            {
                                long us;
                                if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                                {
                                    double basePct = (curPass == 1) ? 0.0 : 50.0;
                                    double pct = Math.Min(99.5, basePct + ((us / 1000000.0) / totalDur * 50.0));
                                    RunOnUi(delegate
                                    {
                                        _progressBar.Indeterminate = false;
                                        _progressBar.Value = pct;
                                        SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Alvo {1:0.#} MB · etapa {2}/2 ({3:0.0}%)",
                                            prefix, job.TargetSizeMb, curPass, pct), false);
                                    });
                                }
                            }
                        },
                        delegate(string line)
                        {
                            if (!string.IsNullOrWhiteSpace(line)) errCapture = line.Trim();
                            RunOnUi(delegate { AppendLog(line); });
                        });

                    if (!string.IsNullOrEmpty(errCapture)) lastError = errCapture;
                    if (exitCode != 0) break;
                }
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                exitCode = -1;
            }
            finally
            {
                try
                {
                    foreach (string f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(passPrefix) + "*"))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
                catch { }
            }
            return exitCode;
        }

        private int ConvertImageToWebp(string ffmpegExe, string src, string dst, string qualKey, string resKey, string rotKey)
        {
            FfmpegJobOptions imgJob = new FfmpegJobOptions();
            imgJob.InputFile = src;
            imgJob.OutputFile = dst;
            imgJob.Format = new ConvertFormatPreset("i_webp", "WEBP", "webp", false, false, false, false, true, false);
            imgJob.QualityKey = qualKey;
            imgJob.ResolutionKey = resKey;
            imgJob.RotationKey = rotKey;
            return RunToolProcess(ffmpegExe, ToolManager.BuildFfmpegArguments(imgJob), null, null);
        }

        private int PackImagesToCbz(List<string> images, string outCbz, string qualKey, string resKey, string rotKey, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            string outDir = Path.Combine(Path.GetTempPath(), "sato_cbzpack_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(outDir);
                for (int i = 0; i < images.Count && !_cancelRequested; i++)
                {
                    string src = images[i];
                    string pageName = string.Format("{0:0000}_{1}.webp", i + 1, Path.GetFileNameWithoutExtension(src));
                    string dst = Path.Combine(outDir, pageName);
                    if (ConvertImageToWebp(ffmpegExe, src, dst, qualKey, resKey, rotKey) != 0)
                    {
                        File.Copy(src, Path.Combine(outDir, string.Format("{0:0000}_{1}", i + 1, Path.GetFileName(src))), true);
                    }
                    int cur = i + 1;
                    int tot = images.Count;
                    RunOnUi(delegate
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(99.0, cur * 100.0 / tot);
                        SetStatus(string.Format("Empacotando CBZ ({0}/{1} páginas)...", cur, tot), false);
                    });
                }
                if (_cancelRequested) return -1;
                if (File.Exists(outCbz)) File.Delete(outCbz);
                System.IO.Compression.ZipFile.CreateFromDirectory(outDir, outCbz, System.IO.Compression.CompressionLevel.Optimal, false);
                return 0;
            }
            catch (Exception ex) { lastError = ex.Message; return -1; }
            finally
            {
                try { if (Directory.Exists(outDir)) Directory.Delete(outDir, true); } catch { }
            }
        }

        private int OptimizeCbzArchive(string inCbz, string outCbz, string qualKey, string resKey, string rotKey, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { lastError = "FFmpeg não encontrado."; return -1; }

            string workDir = Path.Combine(Path.GetTempPath(), "sato_cbz_" + Guid.NewGuid().ToString("N"));
            string extractDir = Path.Combine(workDir, "in");
            string outDir = Path.Combine(workDir, "out");
            try
            {
                Directory.CreateDirectory(extractDir);
                Directory.CreateDirectory(outDir);
                System.IO.Compression.ZipFile.ExtractToDirectory(inCbz, extractDir);

                string[] files = Directory.GetFiles(extractDir, "*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                int done = 0;
                for (int i = 0; i < files.Length && !_cancelRequested; i++)
                {
                    string src = files[i];
                    string rel = src.Substring(extractDir.Length).TrimStart('\\', '/');
                    bool isImg = ToolManager.IsImageFile(src);
                    string dstRel = isImg ? Path.ChangeExtension(rel, ".webp") : rel;
                    string dst = Path.Combine(outDir, dstRel);
                    string dstParent = Path.GetDirectoryName(dst);
                    if (!Directory.Exists(dstParent)) Directory.CreateDirectory(dstParent);

                    if (isImg)
                    {
                        if (ConvertImageToWebp(ffmpegExe, src, dst, qualKey, resKey, rotKey) != 0)
                        {
                            File.Copy(src, Path.Combine(outDir, rel), true);
                        }
                    }
                    else
                    {
                        File.Copy(src, dst, true);
                    }

                    done++;
                    double pct = files.Length > 0 ? (done * 100.0 / files.Length) : 100.0;
                    int cur = done;
                    int tot = files.Length;
                    RunOnUi(delegate
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(99.0, pct);
                        SetStatus(string.Format("{0}Otimizando CBZ ({1}/{2} páginas)...", prefix, cur, tot), false);
                    });
                }

                if (_cancelRequested) return -1;
                if (File.Exists(outCbz)) File.Delete(outCbz);
                System.IO.Compression.ZipFile.CreateFromDirectory(outDir, outCbz, System.IO.Compression.CompressionLevel.Optimal, false);
                return 0;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                return -1;
            }
            finally
            {
                try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
            }
        }

        private int CutSilenceWithFfmpeg(string inFile, string outFile, string prefix, out string lastError)
        {
            lastError = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            double totalDur = ToolManager.ProbeDurationSeconds(inFile);
            if (totalDur <= 0.5) { lastError = "Não foi possível detectar a duração do vídeo."; return -1; }

            RunOnUi(delegate
            {
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Detectando silêncios no áudio...", false);
                AppendLog("> ffmpeg silencedetect (-32dB / 0.6s) em " + Path.GetFileName(inFile));
            });

            List<double> silStarts = new List<double>();
            List<double> silEnds = new List<double>();
            Regex rxStart = new Regex(@"silence_start:\s*([0-9.]+)", RegexOptions.IgnoreCase);
            Regex rxEnd = new Regex(@"silence_end:\s*([0-9.]+)", RegexOptions.IgnoreCase);

            int detectExit = RunToolProcess(ffmpegExe,
                "-hide_banner -i " + ToolManager.QuoteArg(inFile) + " -af silencedetect=noise=-32dB:d=0.6 -f null NUL",
                null,
                delegate(string line)
                {
                    Match ms = rxStart.Match(line);
                    double v;
                    if (ms.Success && double.TryParse(ms.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) silStarts.Add(v);
                    Match me = rxEnd.Match(line);
                    if (me.Success && double.TryParse(me.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) silEnds.Add(v);
                });

            if (_cancelRequested) return -1;
            if (detectExit != 0 || silStarts.Count == 0)
            {
                lastError = (silStarts.Count == 0) ? "Nenhum trecho de silêncio detectado neste arquivo." : "Falha ao analisar áudio.";
                return -1;
            }

            List<string> betweenExprs = new List<string>();
            double cursor = 0.0;
            double keptSec = 0.0;
            double pad = 0.12;
            for (int i = 0; i < silStarts.Count; i++)
            {
                double sStart = Math.Min(totalDur, silStarts[i] + pad);
                double sEnd = (i < silEnds.Count) ? Math.Max(0.0, silEnds[i] - pad) : totalDur;
                if (sStart > cursor + 0.05)
                {
                    betweenExprs.Add(string.Format(CultureInfo.InvariantCulture, "between(t,{0:0.###},{1:0.###})", cursor, sStart));
                    keptSec += (sStart - cursor);
                }
                if (sEnd > cursor) cursor = sEnd;
            }
            if (totalDur > cursor + 0.05)
            {
                betweenExprs.Add(string.Format(CultureInfo.InvariantCulture, "between(t,{0:0.###},{1:0.###})", cursor, totalDur));
                keptSec += (totalDur - cursor);
            }
            if (betweenExprs.Count == 0) { lastError = "O vídeo inteiro parece estar em silêncio."; return -1; }

            double removedSec = Math.Max(0.0, totalDur - keptSec);
            string sel = string.Join("+", betweenExprs.ToArray());
            string filterScriptPath = Path.Combine(Path.GetTempPath(), "sato_sil_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string fc = "[0:v]select='" + sel + "',setpts=N/FRAME_RATE/TB[v];[0:a]aselect='" + sel + "',asetpts=N/SR/TB[a]";
                File.WriteAllText(filterScriptPath, fc, new UTF8Encoding(false));
                string cutArgs = "-y -hide_banner -loglevel error -progress pipe:1 -nostats -i " + ToolManager.QuoteArg(inFile)
                    + " -filter_complex_script " + ToolManager.QuoteArg(filterScriptPath)
                    + " -map \"[v]\" -map \"[a]\" -c:v libx264 -preset medium -crf 21 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart "
                    + ToolManager.QuoteArg(outFile);

                RunOnUi(delegate
                {
                    AppendLog(string.Format(CultureInfo.InvariantCulture, "✓ {0} pausas encontradas (~{1:0.0}s removidos). Exportando...", silStarts.Count, removedSec));
                    SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Cortando {1:0.0}s de silêncio...", prefix, removedSec), false);
                });

                string errLine = "";
                int ec = RunToolProcess(ffmpegExe, cutArgs,
                    delegate(string line)
                    {
                        if (line.StartsWith("out_time_us=") && keptSec > 0)
                        {
                            long us;
                            if (long.TryParse(line.Substring(12).Trim(), out us) && us >= 0)
                            {
                                double pct = Math.Min(99.5, (us / 1000000.0) / keptSec * 100.0);
                                RunOnUi(delegate
                                {
                                    _progressBar.Indeterminate = false;
                                    _progressBar.Value = pct;
                                    SetStatus(string.Format(CultureInfo.InvariantCulture, "{0}Cortando silêncios {1:0.0}%", prefix, pct), false);
                                });
                            }
                        }
                    },
                    delegate(string line)
                    {
                        if (!string.IsNullOrWhiteSpace(line)) errLine = line.Trim();
                        RunOnUi(delegate { AppendLog(line); });
                    });
                if (!string.IsNullOrEmpty(errLine)) lastError = errLine;
                return ec;
            }
            finally
            {
                try { if (File.Exists(filterScriptPath)) File.Delete(filterScriptPath); } catch { }
            }
        }

        private int MixObsAudioTracksWithFfmpeg(string inFile, string outFile, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            string ffprobeExe = ToolManager.GetFfprobePath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            int audioCount = 1;
            if (!string.IsNullOrEmpty(ffprobeExe))
            {
                try
                {
                    ProcessStartInfo psi = CreateToolStartInfo(ffprobeExe, "-v error -select_streams a -show_entries stream=index -of csv=p=0 " + ToolManager.QuoteArg(inFile));
                    using (Process p = Process.Start(psi))
                    {
                        string raw = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(4000);
                        string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        if (lines.Length > 0) audioCount = lines.Length;
                    }
                }
                catch { }
            }

            string args;
            if (audioCount <= 1)
            {
                args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) + " -c:v copy -c:a aac -b:a 192k -movflags +faststart " + ToolManager.QuoteArg(outFile);
            }
            else
            {
                StringBuilder pads = new StringBuilder();
                for (int i = 0; i < audioCount; i++) pads.AppendFormat("[0:a:{0}]", i);
                string fc = pads.ToString() + "amix=inputs=" + audioCount + ":duration=longest:normalize=0[aout]";
                args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -filter_complex " + ToolManager.QuoteArg(fc) +
                    " -map 0:v:0 -map \"[aout]\" -c:v copy -c:a aac -b:a 192k -movflags +faststart " + ToolManager.QuoteArg(outFile);
            }

            RunOnUi(delegate
            {
                AppendLog("> Mixando " + audioCount + " trilha(s) de áudio: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Mixando " + audioCount + " trilha(s) de áudio...", false);
            });

            string capturedErr = "";
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
            err = capturedErr;
            return ec;
        }

        private int ConcatVideosWithFfmpeg(List<string> files, string outFile, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            string listPath = Path.Combine(Path.GetTempPath(), "sato_concat_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < files.Count; i++)
                {
                    sb.AppendLine("file '" + files[i].Replace("\\", "/").Replace("'", "'\\''") + "'");
                }
                File.WriteAllText(listPath, sb.ToString(), new UTF8Encoding(false));

                string copyArgs = "-y -hide_banner -loglevel error -f concat -safe 0 -i " + ToolManager.QuoteArg(listPath) +
                    " -c copy -movflags +faststart " + ToolManager.QuoteArg(outFile);
                RunOnUi(delegate
                {
                    AppendLog("> Juntando " + files.Count + " vídeos (remux): ffmpeg " + copyArgs);
                    _progressBar.Indeterminate = true;
                    SetStatus("Juntando " + files.Count + " clipes em compilado...", false);
                });

                string capturedErr = "";
                int ec = RunToolProcess(ffmpegExe, copyArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                if (_cancelRequested) return ec;
                if (ec == 0 && File.Exists(outFile) && new FileInfo(outFile).Length > 0) return 0;

                // Fallback: re-encode if codecs/resolutions differ
                StringBuilder fc = new StringBuilder();
                StringBuilder inputs = new StringBuilder();
                for (int i = 0; i < files.Count; i++)
                {
                    inputs.Append("-i ").Append(ToolManager.QuoteArg(files[i])).Append(' ');
                    fc.AppendFormat("[{0}:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2:black,setsar=1[v{0}];", i);
                }
                for (int i = 0; i < files.Count; i++) fc.AppendFormat("[v{0}][{0}:a]", i);
                fc.AppendFormat("concat=n={0}:v=1:a=1[vout][aout]", files.Count);

                string encArgs = "-y -hide_banner -loglevel error " + inputs.ToString() +
                    "-filter_complex " + ToolManager.QuoteArg(fc.ToString()) +
                    " -map \"[vout]\" -map \"[aout]\" -c:v libx264 -preset medium -crf 22 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart " +
                    ToolManager.QuoteArg(outFile);
                RunOnUi(delegate { AppendLog("> Resoluções diferentes — recodificando compilado..."); });
                ec = RunToolProcess(ffmpegExe, encArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                err = capturedErr;
                return ec;
            }
            finally
            {
                try { if (File.Exists(listPath)) File.Delete(listPath); } catch { }
            }
        }

        private int ExtractThumbnailGridWithFfmpeg(string inFile, string outFile, double totalDur, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            double dur = totalDur > 2.0 ? totalDur : 9.0;
            double fps = 9.0 / dur;
            string vf = string.Format(CultureInfo.InvariantCulture, "fps={0:0.####},scale=640:-1,tile=3x3", fps);
            string args = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                " -frames:v 1 -vf " + ToolManager.QuoteArg(vf) + " " + ToolManager.QuoteArg(outFile);

            RunOnUi(delegate
            {
                AppendLog("> Gerando grade 3x3 de capas: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Extraindo grade 3x3 de thumbnails...", false);
            });
            string capturedErr = "";
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
            err = capturedErr;
            return ec;
        }

        private int DetectAudioPeaksWithFfmpeg(string inFile, string outFile, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }

            string args = "-hide_banner -nostats -i " + ToolManager.QuoteArg(inFile) + " -vn -af ebur128=peak=true -f null NUL";
            RunOnUi(delegate
            {
                AppendLog("> Analisando picos de áudio: ffmpeg " + args);
                _progressBar.Indeterminate = true;
                SetStatus(prefix + "Analisando picos de áudio (gritos / hype)...", false);
            });

            List<KeyValuePair<double, double>> samples = new List<KeyValuePair<double, double>>();
            Regex rx = new Regex(@"t:\s*([0-9]+(?:\.[0-9]+)?)\s+TARGET:[^\r\n]*?M:\s*(-?[0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase);
            int ec = RunToolProcess(ffmpegExe, args, null, delegate(string line)
            {
                Match m = rx.Match(line ?? "");
                if (m.Success)
                {
                    double tSec, lufs;
                    if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out tSec) &&
                        double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out lufs) &&
                        lufs > -60.0)
                    {
                        samples.Add(new KeyValuePair<double, double>(tSec, lufs));
                    }
                }
            });

            if (samples.Count == 0)
            {
                err = "Não foi possível detectar picos de áudio neste arquivo.";
                return ec != 0 ? ec : -1;
            }

            samples.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return b.Value.CompareTo(a.Value); });
            List<KeyValuePair<double, double>> peaks = new List<KeyValuePair<double, double>>();
            for (int i = 0; i < samples.Count && peaks.Count < 15; i++)
            {
                bool tooClose = false;
                for (int j = 0; j < peaks.Count; j++)
                {
                    if (Math.Abs(peaks[j].Key - samples[i].Key) < 12.0) { tooClose = true; break; }
                }
                if (!tooClose) peaks.Add(samples[i]);
            }
            peaks.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return a.Key.CompareTo(b.Key); });

            StringBuilder report = new StringBuilder();
            report.AppendLine("Picos de áudio detectados — " + Path.GetFileName(inFile));
            report.AppendLine("============================================================");
            for (int i = 0; i < peaks.Count; i++)
            {
                string tc = RangeTrimSlider.FormatTimecode(peaks[i].Key);
                string line = string.Format(CultureInfo.InvariantCulture, "{0:00}.  {1}   ({2:0.0} LUFS)", i + 1, tc, peaks[i].Value);
                report.AppendLine(line);
                string logLine = line;
                RunOnUi(delegate { AppendLog("★ Pico " + logLine); });
            }
            File.WriteAllText(outFile, report.ToString(), new UTF8Encoding(false));
            return 0;
        }

        private int GenerateWhisperSubtitles(string inFile, string outFile, bool burnToVideo, string prefix, out string err)
        {
            err = "";
            string ffmpegExe = ToolManager.GetFfmpegPath();
            string whisperExe = ToolManager.GetWhisperExePath();
            string modelPath = ToolManager.GetWhisperModelPath();
            if (string.IsNullOrEmpty(ffmpegExe)) { err = "FFmpeg não encontrado."; return -1; }
            if (string.IsNullOrEmpty(whisperExe) || string.IsNullOrEmpty(modelPath)) { err = "whisper.cpp não encontrado."; return -1; }

            string tmpDir = Path.Combine(Path.GetTempPath(), "sato_whisper_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            string tmpWav = Path.Combine(tmpDir, "audio16k.wav");
            string srtBase = burnToVideo ? Path.Combine(tmpDir, "subs") : Path.Combine(Path.GetDirectoryName(outFile), Path.GetFileNameWithoutExtension(outFile));
            string srtPath = srtBase + ".srt";

            try
            {
                RunOnUi(delegate
                {
                    _progressBar.Indeterminate = true;
                    SetStatus(prefix + "Extraindo áudio para legenda IA...", false);
                });
                string wavArgs = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -vn -acodec pcm_s16le -ar 16000 -ac 1 " + ToolManager.QuoteArg(tmpWav);
                string capturedErr = "";
                int ec = RunToolProcess(ffmpegExe, wavArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                if (ec != 0 || !File.Exists(tmpWav)) { err = string.IsNullOrEmpty(capturedErr) ? "Falha ao preparar áudio 16kHz." : capturedErr; return ec != 0 ? ec : -1; }

                RunOnUi(delegate
                {
                    SetStatus(prefix + "Transcrevendo fala (PT-BR) com whisper.cpp...", false);
                    AppendLog("> whisper-cli -m " + Path.GetFileName(modelPath) + " -l pt -osrt");
                });
                string wArgs = "-m " + ToolManager.QuoteArg(modelPath) + " -l pt -osrt -of " + ToolManager.QuoteArg(srtBase) + " -f " + ToolManager.QuoteArg(tmpWav);
                ec = RunToolProcess(whisperExe, wArgs,
                    delegate(string line) { if (!string.IsNullOrWhiteSpace(line)) RunOnUi(delegate { AppendLog(line); }); },
                    delegate(string line) { if (!string.IsNullOrWhiteSpace(line)) capturedErr = line.Trim(); });
                if (ec != 0 || !File.Exists(srtPath)) { err = string.IsNullOrEmpty(capturedErr) ? "Falha ao gerar legenda .SRT." : capturedErr; return ec != 0 ? ec : -1; }

                if (!burnToVideo) return 0;

                RunOnUi(delegate { SetStatus(prefix + "Queimando legenda no vídeo MP4...", false); });
                string escapedSrt = srtPath.Replace("\\", "/").Replace(":", "\\:").Replace("'", "\\'");
                string burnArgs = "-y -hide_banner -loglevel error -i " + ToolManager.QuoteArg(inFile) +
                    " -vf " + ToolManager.QuoteArg("subtitles='" + escapedSrt + "'") +
                    " -c:v libx264 -preset medium -crf 22 -pix_fmt yuv420p -c:a copy -movflags +faststart " + ToolManager.QuoteArg(outFile);
                ec = RunToolProcess(ffmpegExe, burnArgs, null, delegate(string l) { if (!string.IsNullOrWhiteSpace(l)) capturedErr = l.Trim(); });
                err = capturedErr;
                return ec;
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
            }
        }

        private static Bitmap ResizeSquareHighQuality(Image src, int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float scale = Math.Min((float)size / src.Width, (float)size / src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                int x = (size - w) / 2;
                int y = (size - h) / 2;
                g.DrawImage(src, x, y, w, h);
            }
            return bmp;
        }

        private int GenerateTwitchEmotesNative(string inFile, string outDir, out string err)
        {
            err = "";
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(inFile);
                int[] sizes = new int[] { 112, 56, 28 };
                using (Image src = Image.FromFile(inFile))
                {
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int sz = sizes[i];
                        string dest = Path.Combine(outDir, string.Format("{0}_emote_{1}x{1}.png", baseName, sz));
                        using (Bitmap bmp = ResizeSquareHighQuality(src, sz))
                        {
                            bmp.Save(dest, ImageFormat.Png);
                        }
                        string savedPath = dest;
                        RunOnUi(delegate { AppendLog("Salvo Emote Twitch: " + savedPath); });
                    }
                }
                return 0;
            }
            catch (Exception ex) { err = ex.Message; return -1; }
        }

        private int GenerateFaviconPackNative(string inFile, string outDir, out string err)
        {
            err = "";
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(inFile);
                string packDir = Path.Combine(outDir, "favicons_" + baseName);
                if (!Directory.Exists(packDir)) Directory.CreateDirectory(packDir);

                using (Image src = Image.FromFile(inFile))
                {
                    // Multi-resolution favicon.ico (PNG-encoded ICO entries)
                    int[] icoSizes = new int[] { 16, 32, 48, 64, 128, 256 };
                    List<byte[]> pngChunks = new List<byte[]>();
                    for (int i = 0; i < icoSizes.Length; i++)
                    {
                        using (Bitmap bmp = ResizeSquareHighQuality(src, icoSizes[i]))
                        using (MemoryStream ms = new MemoryStream())
                        {
                            bmp.Save(ms, ImageFormat.Png);
                            pngChunks.Add(ms.ToArray());
                        }
                    }

                    string icoPath = Path.Combine(packDir, "favicon.ico");
                    using (FileStream fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
                    using (BinaryWriter bw = new BinaryWriter(fs))
                    {
                        bw.Write((ushort)0);
                        bw.Write((ushort)1);
                        bw.Write((ushort)icoSizes.Length);
                        int offset = 6 + (16 * icoSizes.Length);
                        for (int i = 0; i < icoSizes.Length; i++)
                        {
                            int s = icoSizes[i];
                            bw.Write((byte)(s >= 256 ? 0 : s));
                            bw.Write((byte)(s >= 256 ? 0 : s));
                            bw.Write((byte)0);
                            bw.Write((byte)0);
                            bw.Write((ushort)1);
                            bw.Write((ushort)32);
                            bw.Write(pngChunks[i].Length);
                            bw.Write(offset);
                            offset += pngChunks[i].Length;
                        }
                        for (int i = 0; i < pngChunks.Count; i++) bw.Write(pngChunks[i]);
                    }

                    int[] appSizes = new int[] { 180, 192, 512 };
                    string[] appNames = new string[] { "apple-touch-icon.png", "icon-192.png", "icon-512.png" };
                    for (int i = 0; i < appSizes.Length; i++)
                    {
                        using (Bitmap bmp = ResizeSquareHighQuality(src, appSizes[i]))
                        {
                            bmp.Save(Path.Combine(packDir, appNames[i]), ImageFormat.Png);
                        }
                    }

                    string htmlSnippet = "<link rel=\"icon\" href=\"/favicon.ico\" sizes=\"any\">\r\n" +
                        "<link rel=\"apple-touch-icon\" href=\"/apple-touch-icon.png\">\r\n" +
                        "<!-- PWA: icon-192.png e icon-512.png inclusos -->\r\n";
                    File.WriteAllText(Path.Combine(packDir, "favicon-snippet.html"), htmlSnippet, new UTF8Encoding(false));
                }

                RunOnUi(delegate { AppendLog("Pacote Favicon + App Icons salvo em: " + packDir); });
                return 0;
            }
            catch (Exception ex) { err = ex.Message; return -1; }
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

    }
}