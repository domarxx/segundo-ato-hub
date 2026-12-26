using System;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private bool _batchMode = false;
        private bool _advancedExpanded = false;
        private string _loadedStreamsUrl = "";
        private static readonly Regex ProgressRegex = new Regex(@"\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+(.+)", RegexOptions.Compiled);

        // Download tab controls
        private GlassPanel _panelDownload;
        private enum DownloadMode { VideoAudio, Images, DirectTorrent }
        private DownloadMode _downloadMode = DownloadMode.VideoAudio;
        private ChipButton _chipDlModeVideo;
        private ChipButton _chipDlModeImages;
        private ChipButton _chipDlModeDirect;
        private CrispLabel _lblDlDirectHint;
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
        private GlassPanel _videoOptions;
        private CrispLabel _cookiesLabel, _sizeLabel, _templateLabel, _rateLabel, _proxyLabel;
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
        private StyledTextBox _txtDlTargetMb;
        private StyledTextBox _txtProxy;
        private StyledTextBox _txtOutputTemplate;

        private PillButton _btnDownload;
        private IconButton _btnOpenFolder;


        private void BuildDownloadTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelDownload = new GlassPanel();
            _panelDownload.Location = new Point(cardPad, cardPad);
            _panelDownload.Width = contentW;

            // Mode selector chips (clear, beginner-friendly — no bloated dropdown)
            int modeGap = S(6);
            int modeW = (contentW - (modeGap * 2)) / 3;
            int modeLastW = contentW - (modeW * 2) - (modeGap * 2);
            _chipDlModeVideo = CreateDownloadModeChip("Vídeo / Áudio", DownloadMode.VideoAudio, 0, 0, modeW, tip,
                "Baixar vídeos ou áudios de mais de 1.000 sites (YouTube, Instagram, TikTok, X, Vimeo, SoundCloud...) via yt-dlp.");
            _chipDlModeImages = CreateDownloadModeChip("Imagens / Galerias", DownloadMode.Images, modeW + modeGap, 0, modeW, tip,
                "Baixar fotos, carrosséis, portfólios e mangás (Instagram, Pinterest, Behance, ArtStation, Flickr, Reddit...) via gallery-dl.\nPode salvar no formato original, converter para WebP/JPG/PNG ou empacotar em .cbz / .zip.");
            _chipDlModeDirect = CreateDownloadModeChip("Arquivo / Torrent (Beta)", DownloadMode.DirectTorrent, (modeW + modeGap) * 2, 0, modeLastW, tip,
                "Baixar arquivos diretos grandes (.zip, .iso, instaladores) ou links Magnet / Torrent via aria2c.\nDivide o arquivo em várias conexões simultâneas para usar a velocidade máxima da internet e retomar se a conexão cair.");
            _chipDlModeVideo.IsActive = true;

            _lblDlDirectHint = new CrispLabel();
            _lblDlDirectHint.Font = BrandAssets.CreateBodyFont(8.1f, FontStyle.Regular);
            _lblDlDirectHint.ForeColor = BrandTheme.MutedForeground;
            _lblDlDirectHint.Size = new Size(contentW, S(22));
            _lblDlDirectHint.Text = "O arquivo mantém o formato original. Se a conexão cair, tente baixar novamente na mesma pasta.";
            _lblDlDirectHint.Visible = false;
            _panelDownload.Controls.Add(_lblDlDirectHint);

            _lblUrl = CreateSectionLabel("ORIGEM · LINK DO VÍDEO OU ÁUDIO", 0, 0, contentW);
            _lblUrl.LeadingIcon = LabelIconKind.SourceOut;
            _lblUrl.IconColor = BrandTheme.Accent;
            _panelDownload.Controls.Add(_lblUrl);

            int iconBtnW = S(34);
            int urlW = contentW - (iconBtnW * 3) - (gap * 3);

            _txtUrl = new StyledTextBox(false);
            _txtUrl.Placeholder = "Cole o link do YouTube, Instagram, X, Vimeo...";
            _txtUrl.Size = new Size(urlW, S(34));
            _txtUrl.Inner.TextChanged += delegate
            {
                ClearUrlError();
                string raw = _txtUrl.Text.Trim();
                if (_downloadMode != DownloadMode.DirectTorrent && ToolManager.IsDirectArchiveOrTorrentUrl(raw))
                {
                    SelectDownloadMode(DownloadMode.DirectTorrent);
                }
                if (!string.IsNullOrEmpty(_loadedStreamsUrl) && raw != _loadedStreamsUrl)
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
                ClearUrlError();
                UpdateDownloadLabels();
                ReflowLayout();
            };
            _panelDownload.Controls.Add(_btnToggleBatch);
            tip.SetToolTip(_btnToggleBatch, "Alternar modo fila (colar vários links)");

            // Folder
            _lblFolder = CreateSectionLabel("DESTINO · PASTA NO PC", 0, 0, contentW);
            _lblFolder.LeadingIcon = LabelIconKind.DestIn;
            _lblFolder.IconColor = BrandTheme.Foreground;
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

            _lblQuality = CreateSectionLabel("QUALIDADE", formatW + halfGap, 0, qualityW);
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
            _lblAdvancedHint.AlignRight = true;
            _lblAdvancedHint.Size = new Size(S(286), S(22));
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

        private void LayoutDownload(int contentW, int gap)
        {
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
                bool canFetch = _downloadMode == DownloadMode.VideoAudio;
                _btnFetchFormats.Visible = canFetch;
                _txtUrl.Width = contentW - (canFetch ? 3 : 2) * (_btnPaste.Width + gap);
                _txtUrl.Location = new Point(0, dy);
                _btnPaste.Location = new Point(_txtUrl.Right + gap, dy);
                _btnFetchFormats.Location = new Point(_btnPaste.Right + gap, dy);
                _btnToggleBatch.Location = new Point(contentW - _btnToggleBatch.Width, dy);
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
            _lblAdvancedHint.Text = _advancedExpanded ? "Recolher opções" :
                isDirect ? "Limite de velocidade e proxy" :
                isImages ? "Cookies, velocidade e proxy" : "Corte, legendas e outras opções";
            _chkPlaylist.Location = new Point(0, dy + S(4));
            _btnToggleAdvanced.Location = new Point(contentW - _btnToggleAdvanced.Width, dy);
            _lblAdvancedHint.Location = new Point(_btnToggleAdvanced.Left - _lblAdvancedHint.Width - S(4), dy + S(4));
            dy += S(34);

            _panelAdvanced.Visible = _advancedExpanded;
            if (_advancedExpanded)
            {
                LayoutAdvanced();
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
        }

        private void ToggleAdvancedPanel()
        {
            if (_isBusy) return;
            _advancedExpanded = !_advancedExpanded;
            _btnToggleAdvanced.IsActive = _advancedExpanded;
            _lblAdvancedHint.ForeColor = _advancedExpanded ? BrandTheme.Foreground : BrandTheme.MutedForeground;
            ReflowLayout();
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

        private ChipButton CreateDownloadModeChip(string label, DownloadMode mode, int x, int y, int width, ToolTip tip, string tooltipText)
        {
            ChipButton chip = new ChipButton(label);
            chip.Location = new Point(x, y);
            chip.Size = new Size(width, S(30));
            chip.Click += delegate
            {
                if (_isBusy) return;
                SelectDownloadMode(mode);
            };
            _panelDownload.Controls.Add(chip);
            tip.SetToolTip(chip, tooltipText);
            return chip;
        }

        private void SelectDownloadMode(DownloadMode mode)
        {
            if (_downloadMode == mode) return;
            _downloadMode = mode;
            if (_chipDlModeVideo != null) _chipDlModeVideo.IsActive = (mode == DownloadMode.VideoAudio);
            if (_chipDlModeImages != null) _chipDlModeImages.IsActive = (mode == DownloadMode.Images);
            if (_chipDlModeDirect != null) _chipDlModeDirect.IsActive = (mode == DownloadMode.DirectTorrent);
            ClearUrlError();
            UpdateDownloadLabels();
            PopulateDownloadFormatsForMode(mode);
            UpdateDownloadFormatControlStates();
            ReflowLayout();
        }

        private void UpdateDownloadLabels()
        {
            DownloadMode mode = _downloadMode;
            if (mode == DownloadMode.Images)
            {
                _lblUrl.Text = _batchMode ? "ORIGEM · FILA DE GALERIAS" : "ORIGEM · LINK DA IMAGEM OU GALERIA";
                _txtUrl.Placeholder = "Cole o link do Instagram, Pinterest, Behance, ArtStation, Mangá...";
                if (!_isBusy) _btnDownload.Text = _batchMode ? "BAIXAR FILA DE IMAGENS" : "BAIXAR IMAGENS";
            }
            else if (mode == DownloadMode.DirectTorrent)
            {
                _lblUrl.Text = _batchMode ? "ORIGEM · FILA DE ARQUIVOS / TORRENTS" : "ORIGEM · LINK DIRETO OU MAGNET / TORRENT";
                _txtUrl.Placeholder = "Cole o link direto (.zip, .iso, .exe...) ou link Magnet / .torrent...";
                if (!_isBusy) _btnDownload.Text = _batchMode ? "BAIXAR FILA DE ARQUIVOS" : "BAIXAR ARQUIVO";
            }
            else
            {
                _lblUrl.Text = _batchMode ? "ORIGEM · FILA DE LINKS" : "ORIGEM · LINK DO VÍDEO OU ÁUDIO";
                _txtUrl.Placeholder = "Cole o link do YouTube, Instagram, TikTok, X, Vimeo...";
                if (!_isBusy) _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
            }

        }

        private void PopulateDownloadFormatsForMode(DownloadMode mode)
        {
            _cmbFormat.Items.Clear();
            if (mode == DownloadMode.Images)
            {
                _cmbFormat.Items.Add(new FormatPreset("img_gallery", "Formato original do site (na pasta)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("img_webp", "Converter para WEBP (super leve para web)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("img_jpg", "Converter para JPG (compatível)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("img_png", "Converter para PNG (sem perda)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("img_cbz", "Empacotar como quadrinho / mangá (.cbz)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("img_zip", "Empacotar galeria inteira (.zip)", false, "", false));
                _cmbFormat.SelectedIndex = 0;
            }
            else if (mode == DownloadMode.DirectTorrent)
            {
                _cmbFormat.Items.Add(new FormatPreset("dl_aria2", "Arquivo original · Acelerado + Retomada (aria2c)", false, "", false));
                _cmbFormat.SelectedIndex = 0;
            }
            else
            {
                _cmbFormat.Items.Add(new FormatPreset("sep_v", "── VÍDEO ──", false, "", true));
                _cmbFormat.Items.Add(new FormatPreset("video_best", "Melhor original (sem converter)", false, "", false));
                _cmbFormat.Items.Add(new FormatPreset("video_mp4_compat", "MP4 (compatível H.264/AAC)", false,
                    "--merge-output-format mp4 --remux-video mp4 -S vcodec:h264,lang,quality,res,fps,hdr:12,acodec:aac", false));
                _cmbFormat.Items.Add(new FormatPreset("video_mp4", "MP4 (qualidade original)", false, "--merge-output-format mp4 --remux-video mp4", false));
                _cmbFormat.Items.Add(new FormatPreset("video_mkv", "MKV", false, "--merge-output-format mkv --remux-video mkv", false));
                _cmbFormat.Items.Add(new FormatPreset("video_webm", "WEBM", false, "--merge-output-format webm --remux-video webm", false));
                _cmbFormat.Items.Add(new FormatPreset("video_mov", "MOV", false, "--merge-output-format mov --remux-video mov", false));
                _cmbFormat.Items.Add(new FormatPreset("video_avi", "AVI (recodificar)", false, "--recode-video avi", false));
                _cmbFormat.Items.Add(new FormatPreset("video_flv", "FLV (recodificar)", false, "--recode-video flv", false));
                _cmbFormat.Items.Add(new FormatPreset("video_gif", "GIF (recodificar)", false, "--recode-video gif --postprocessor-args \"VideoConvertor:-an -vf fps=15\"", false));

                _cmbFormat.Items.Add(new FormatPreset("sep_a", "── ÁUDIO ──", true, "", true));
                _cmbFormat.Items.Add(new FormatPreset("audio_best", "Áudio original (sem converter)", true, "-x --audio-format best", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_mp3", "MP3 (melhor qualidade)", true, "-x --audio-format mp3 --audio-quality 0", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_m4a", "M4A", true, "-x --audio-format m4a --audio-quality 0", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_wav", "WAV (sem compressão)", true, "-x --audio-format wav", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_flac", "FLAC (lossless)", true, "-x --audio-format flac", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_opus", "OPUS", true, "-x --audio-format opus --audio-quality 0", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_aac", "AAC", true, "-x --audio-format aac --audio-quality 0", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_vorbis", "OGG / Vorbis", true, "-x --audio-format vorbis --audio-quality 0", false));
                _cmbFormat.Items.Add(new FormatPreset("audio_alac", "ALAC (Apple lossless)", true, "-x --audio-format alac", false));
                _cmbFormat.SelectedIndex = 1;
            }
        }

        private void PopulateDownloadPresets()
        {
            PopulateDownloadFormatsForMode(DownloadMode.VideoAudio);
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

        private static bool IsGalleryPreset(FormatPreset preset)
        {
            return preset != null && preset.Key != null && preset.Key.StartsWith("img_", StringComparison.Ordinal);
        }

        private static bool IsAria2Preset(FormatPreset preset)
        {
            return preset != null && preset.Key == "dl_aria2";
        }

        private void UpdateDownloadFormatControlStates()
        {
            if (_isBusy || _cmbFormat == null) return;
            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            bool nonYt = IsGalleryPreset(preset) || IsAria2Preset(preset);
            _cmbQuality.Enabled = !nonYt;
            _chkPlaylist.Enabled = !nonYt;
            _btnFetchFormats.Enabled = !nonYt;
            if (_txtDlTargetMb != null) _txtDlTargetMb.Enabled = !nonYt && (preset == null || !preset.IsAudio);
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
            UpdateDownloadFormatControlStates();
            SaveConfig();
        }

        private void SetDownloadBusy(bool busy)
        {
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
        }
    }
}
