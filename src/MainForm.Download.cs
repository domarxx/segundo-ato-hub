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
            _lblDlDirectHint.Text = "● Download acelerado com retomada automática — ideal para arquivos grandes (.zip, .iso) e links Magnet / Torrent.";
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
                _lblUrl.Text = _batchMode ? "ORIGEM · FILA DE LINKS" : "ORIGEM · LINK DO VÍDEO OU ÁUDIO";
                _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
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

            _lblQuality = CreateSectionLabel("QUALIDADE · STREAM", formatW + halfGap, 0, qualityW);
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

            _panelAdvanced.Controls.Add(CreateSectionLabel("LEGENDAS · PT/EN", subStartX, y, S(188)));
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

            // Row 3: Cookies | Rate Limit | Target Max MB | Proxy | Output Filename Template
            int cookW = S(108);
            int rateW = S(72);
            int targetW = S(74);
            int proxyW = S(116);
            int tplW = innerW - cookW - rateW - targetW - proxyW - (colGap * 4);

            int rx = pad;
            _panelAdvanced.Controls.Add(CreateSectionLabel("COOKIES", rx, y, cookW)); rx += cookW + colGap;
            _panelAdvanced.Controls.Add(CreateSectionLabel("VELOC.", rx, y, rateW)); rx += rateW + colGap;
            _panelAdvanced.Controls.Add(CreateSectionLabel("TAM. MÁX", rx, y, targetW)); rx += targetW + colGap;
            _panelAdvanced.Controls.Add(CreateSectionLabel("PROXY", rx, y, proxyW)); rx += proxyW + colGap;
            _panelAdvanced.Controls.Add(CreateSectionLabel("NOME DO ARQUIVO", rx, y, tplW));
            y += S(18);

            rx = pad;
            _cmbCookies = new CleanSelectBox();
            _cmbCookies.Location = new Point(rx, y);
            _cmbCookies.Size = new Size(cookW, S(30));
            _panelAdvanced.Controls.Add(_cmbCookies);
            rx += cookW + colGap;

            _txtRateLimit = new StyledTextBox(false);
            _txtRateLimit.Placeholder = "ex: 5M";
            _txtRateLimit.Location = new Point(rx, y);
            _txtRateLimit.Size = new Size(rateW, S(30));
            _panelAdvanced.Controls.Add(_txtRateLimit);
            rx += rateW + colGap;

            _txtDlTargetMb = new StyledTextBox(false);
            _txtDlTargetMb.Placeholder = "ex: 10M";
            _txtDlTargetMb.Location = new Point(rx, y);
            _txtDlTargetMb.Size = new Size(targetW, S(30));
            _panelAdvanced.Controls.Add(_txtDlTargetMb);
            string dlTargetTip = "Tamanho máximo do vídeo em MB após baixar (ex: 10 para Discord, 16 para WhatsApp, 25, 50).\nDeixe vazio para manter o tamanho original.";
            tip.SetToolTip(_txtDlTargetMb, dlTargetTip);
            tip.SetToolTip(_txtDlTargetMb.Inner, dlTargetTip);
            rx += targetW + colGap;

            _txtProxy = new StyledTextBox(false);
            _txtProxy.Placeholder = "http://host:porta";
            _txtProxy.Location = new Point(rx, y);
            _txtProxy.Size = new Size(proxyW, S(30));
            _panelAdvanced.Controls.Add(_txtProxy);
            rx += proxyW + colGap;

            _txtOutputTemplate = new StyledTextBox(false);
            _txtOutputTemplate.Text = "%(title)s.%(ext)s";
            _txtOutputTemplate.Location = new Point(rx, y);
            _txtOutputTemplate.Size = new Size(tplW, S(30));
            _panelAdvanced.Controls.Add(_txtOutputTemplate);

            _panelAdvanced.Height = y + S(42);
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
            _downloadMode = mode;
            if (_chipDlModeVideo != null) _chipDlModeVideo.IsActive = (mode == DownloadMode.VideoAudio);
            if (_chipDlModeImages != null) _chipDlModeImages.IsActive = (mode == DownloadMode.Images);
            if (_chipDlModeDirect != null) _chipDlModeDirect.IsActive = (mode == DownloadMode.DirectTorrent);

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
                if (!_isBusy) _btnDownload.Text = _batchMode ? "BAIXAR FILA ACELERADA" : "BAIXAR ARQUIVO ACELERADO";
            }
            else
            {
                _lblUrl.Text = _batchMode ? "ORIGEM · FILA DE LINKS" : "ORIGEM · LINK DO VÍDEO OU ÁUDIO";
                _txtUrl.Placeholder = "Cole o link do YouTube, Instagram, TikTok, X, Vimeo...";
                if (!_isBusy) _btnDownload.Text = _batchMode ? "BAIXAR FILA" : "BAIXAR ARQUIVO";
            }

            PopulateDownloadFormatsForMode(mode);
            UpdateDownloadFormatControlStates();
            ReflowLayout();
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

        private void RunAllToolsUpdate()
        {
            if (_isBusy) return;
            string ytPath = ToolManager.GetYtDlpPath();
            string rcPath = ToolManager.GetRclonePath();
            string glPath = ToolManager.GetGalleryDlPath();
            if (string.IsNullOrEmpty(ytPath) && string.IsNullOrEmpty(rcPath) && string.IsNullOrEmpty(glPath))
            {
                if (!EnsureToolsReadyOrPrompt(true, false, delegate { RunAllToolsUpdate(); })) return;
                ytPath = ToolManager.GetYtDlpPath();
            }

            BeginBusyState("ATUALIZANDO", false, true);
            SetStatus("Verificando atualizações dos motores instalados...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> results = new List<string>();
                bool anyError = false;

                if (!string.IsNullOrEmpty(ytPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando yt-dlp...", false);
                        AppendLog("> yt-dlp -U");
                    });
                    int code = -1;
                    try
                    {
                        code = RunToolProcess(ytPath, "-U",
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); });
                    }
                    catch (Exception ex) { RunOnUi(delegate { AppendLog("ERRO yt-dlp: " + ex.Message); }); }

                    if (code == 0) results.Add("yt-dlp OK");
                    else { results.Add("yt-dlp (aviso)"); anyError = true; }
                }

                if (!string.IsNullOrEmpty(rcPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando rclone...", false);
                        AppendLog("> rclone selfupdate");
                    });
                    int code = -1;
                    try
                    {
                        code = RunToolProcess(rcPath, "selfupdate",
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); },
                            delegate(string line) { RunOnUi(delegate { AppendLog(line); }); });
                    }
                    catch (Exception ex) { RunOnUi(delegate { AppendLog("ERRO rclone: " + ex.Message); }); }

                    if (code == 0) results.Add("rclone OK");
                    else { results.Add("rclone (aviso)"); anyError = true; }
                }

                if (!string.IsNullOrEmpty(glPath))
                {
                    RunOnUi(delegate
                    {
                        SetStatus("Atualizando gallery-dl...", false);
                        AppendLog("> Baixando última versão de gallery-dl...");
                    });
                    try
                    {
                        string tmpExe = glPath + ".part";
                        DownloadFileWithProgress(ToolManager.GalleryDlDownloadUrl, tmpExe, "Atualizando gallery-dl");
                        if (File.Exists(tmpExe) && new FileInfo(tmpExe).Length > 100000)
                        {
                            if (File.Exists(glPath)) File.Delete(glPath);
                            File.Move(tmpExe, glPath);
                            results.Add("gallery-dl OK");
                        }
                        else
                        {
                            if (File.Exists(tmpExe)) File.Delete(tmpExe);
                            results.Add("gallery-dl (aviso)");
                            anyError = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        RunOnUi(delegate { AppendLog("ERRO gallery-dl: " + ex.Message); });
                        results.Add("gallery-dl (aviso)");
                        anyError = true;
                    }
                }

                if (!string.IsNullOrEmpty(ToolManager.GetFfmpegPath()))
                {
                    results.Add("FFmpeg OK");
                }

                RunOnUi(delegate
                {
                    EndBusyState();
                    string summary = results.Count > 0 ? string.Join(" · ", results.ToArray()) : "Nenhum motor instalado.";
                    if (!anyError)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("PRONTO", BrandTheme.Success);
                        SetStatus("Motores atualizados: " + summary, false);
                    }
                    else
                    {
                        _header.SetBadge("AVISO", BrandTheme.Accent);
                        SetStatus("Atualização concluída com avisos (" + summary + "). Clique em >_.", true);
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

            BeginBusyState("LENDO", false, false);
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
                    EndBusyState();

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

            FormatPreset preset = _cmbFormat.SelectedItem as FormatPreset;
            bool isGallery = IsGalleryPreset(preset);
            bool isAria2 = IsAria2Preset(preset);
            string galleryConvertKey = (preset != null && (preset.Key == "img_webp" || preset.Key == "img_jpg" || preset.Key == "img_png"))
                ? ("i_" + preset.Key.Substring(4))
                : "";
            double dlTargetMb = (isGallery || isAria2 || (preset != null && preset.IsAudio)) ? 0 : ToolManager.ParseTargetSizeMb(_txtDlTargetMb.Text);

            if (isAria2)
            {
                if (!EnsureSingleToolReadyOrPrompt("aria2", delegate { StartDownload(); })) return;
            }
            else if (isGallery)
            {
                if (!EnsureToolsReadyOrPrompt(false, !string.IsNullOrEmpty(galleryConvertKey), false, true, delegate { StartDownload(); })) return;
            }
            else
            {
                if (!EnsureToolsReadyOrPrompt(true, true, delegate { StartDownload(); })) return;
            }

            SaveConfig();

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

            BeginBusyState("BAIXANDO", true, true);
            SetStatus(urls.Count > 1 ? string.Format("Iniciando fila ({0} links)...", urls.Count) : "Iniciando download...", false);

            ThreadPool.QueueUserWorkItem(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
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

                    string exeToRun = isAria2 ? ToolManager.GetAria2Path() : (isGallery ? ToolManager.GetGalleryDlPath() : ToolManager.GetYtDlpPath());
                    string args = isAria2 ? ToolManager.BuildAria2Arguments(job) : (isGallery ? ToolManager.BuildGalleryDlArguments(job) : ToolManager.BuildYtDlpArguments(job));
                    string toolTag = isAria2 ? "aria2c " : (isGallery ? "gallery-dl " : "yt-dlp ");
                    RunOnUi(delegate
                    {
                        AppendLog("> " + toolTag + args);
                        _progressBar.Indeterminate = true;
                        SetStatus(prefix + (isAria2 ? "Baixando em 16 conexões (aria2c)..." : (isGallery ? "Baixando imagens/galeria..." : "Iniciando download...")), false);
                    });

                    int exitCode = -1;
                    string downloadedFilePath = "";
                    List<string> galleryDownloadedImages = new List<string>();
                    try
                    {
                        exitCode = RunToolProcess(exeToRun, args,
                            delegate(string line)
                            {
                                if (isGallery && !string.IsNullOrEmpty(galleryConvertKey))
                                {
                                    string p = line.Trim().TrimStart('#', ' ');
                                    if (ToolManager.IsImageFile(p) && File.Exists(p) && !galleryDownloadedImages.Contains(p))
                                    {
                                        galleryDownloadedImages.Add(p);
                                    }
                                }
                                else if (!isGallery && dlTargetMb > 0)
                                {
                                    string found = TryExtractYtDlpOutputPath(line);
                                    if (!string.IsNullOrEmpty(found)) downloadedFilePath = found;
                                }
                                HandleDownloadLine(line, prefix);
                            },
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

                    if (exitCode == 0 && !_cancelRequested && isGallery && !string.IsNullOrEmpty(galleryConvertKey) && galleryDownloadedImages.Count > 0)
                    {
                        string extOut = galleryConvertKey.Substring(2);
                        ConvertFormatPreset imgFmt = new ConvertFormatPreset(galleryConvertKey, extOut.ToUpperInvariant(), extOut, false, false, false, false, true, false);
                        string ffmpegExe = ToolManager.GetFfmpegPath();
                        int convOk = 0;
                        for (int k = 0; k < galleryDownloadedImages.Count && !_cancelRequested; k++)
                        {
                            string srcImg = galleryDownloadedImages[k];
                            string dstImg = Path.ChangeExtension(srcImg, "." + extOut);
                            if (string.Equals(srcImg, dstImg, StringComparison.OrdinalIgnoreCase)) { convOk++; continue; }
                            FfmpegJobOptions imgJob = new FfmpegJobOptions();
                            imgJob.InputFile = srcImg;
                            imgJob.OutputFile = dstImg;
                            imgJob.Format = imgFmt;
                            imgJob.QualityKey = "balanced";
                            imgJob.ResolutionKey = "orig";
                            imgJob.RotationKey = "none";
                            if (RunToolProcess(ffmpegExe, ToolManager.BuildFfmpegArguments(imgJob), null, null) == 0 && File.Exists(dstImg))
                            {
                                convOk++;
                                try { File.Delete(srcImg); } catch { }
                            }
                            int cur = k + 1;
                            int tot = galleryDownloadedImages.Count;
                            RunOnUi(delegate
                            {
                                _progressBar.Indeterminate = false;
                                _progressBar.Value = Math.Min(99.0, cur * 100.0 / tot);
                                SetStatus(string.Format("{0}Convertendo imagens para {1} ({2}/{3})...", prefix, extOut.ToUpperInvariant(), cur, tot), false);
                            });
                        }
                        int doneCount = convOk;
                        RunOnUi(delegate { AppendLog(string.Format("✓ {0} imagem(ns) convertida(s) para {1}.", doneCount, extOut.ToUpperInvariant())); });
                    }

                    if (exitCode == 0 && !_cancelRequested && !isGallery && !isAria2 && dlTargetMb > 0 && !string.IsNullOrEmpty(downloadedFilePath) && File.Exists(downloadedFilePath))
                    {
                        FileInfo dlFi = new FileInfo(downloadedFilePath);
                        if (dlFi.Length > (long)(dlTargetMb * 1048576.0))
                        {
                            string targetOut = ToolManager.BuildUniqueOutputPath(downloadedFilePath, folder, "mp4");
                            FfmpegJobOptions cJob = new FfmpegJobOptions();
                            cJob.InputFile = downloadedFilePath;
                            cJob.OutputFile = targetOut;
                            cJob.TargetSizeMb = dlTargetMb;
                            cJob.AudioModeKey = "keep";
                            cJob.RotationKey = "none";
                            cJob.ResolutionKey = "orig";
                            cJob.FpsKey = "orig";
                            string compErr;
                            int cExit = RunFfmpegTwoPassTargetSize(cJob, prefix, out compErr);
                            if (cExit == 0 && !_cancelRequested)
                            {
                                string note = FormatFileSavingsNote(downloadedFilePath, targetOut);
                                RunOnUi(delegate { AppendLog("Salvo (alvo " + dlTargetMb.ToString("0.#", CultureInfo.InvariantCulture) + " MB): " + targetOut + note); });
                            }
                            else if (cExit != 0 && !_cancelRequested)
                            {
                                exitCode = cExit;
                                if (!string.IsNullOrEmpty(compErr)) lastErrorLine = compErr;
                            }
                        }
                    }

                    if (exitCode == 0) succeeded++;
                    else if (!_cancelRequested) failed++;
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
                        SetStatus("Download cancelado após " + elapsedStr + ".", false);
                    }
                    else if (failed == 0)
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _progressBar.Value = 100;
                        _header.SetBadge("CONCLUÍDO", BrandTheme.Success);
                        AppendLog("✓ Tempo total: " + elapsedStr);
                        SetStatus(urls.Count > 1
                            ? string.Format("Fila concluída ({0} baixados em {1})!", succeeded, elapsedStr)
                            : ("Download concluído em " + elapsedStr + "!"), false);
                    }
                    else
                    {
                        _progressBar.FillColor = BrandTheme.Accent;
                        _header.SetBadge("ERRO", BrandTheme.Accent);
                        string msg = urls.Count > 1
                            ? string.Format("Concluído com erros: {0} OK, {1} falhas ({2}). Clique em >_ para ver o log.", succeeded, failed, elapsedStr)
                            : (string.IsNullOrEmpty(lastErrorLine) ? "Erro no download. Clique em >_ para ver o log." : lastErrorLine);
                        SetStatus(msg, true);
                    }
                });
            });
        }

        private static string TryExtractYtDlpOutputPath(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return "";
            Match mMerge = Regex.Match(line, @"\[Merger\]\s+Merging formats into\s+""([^""]+)""");
            if (mMerge.Success) return mMerge.Groups[1].Value.Trim();
            Match mRemux = Regex.Match(line, @"\[VideoRemuxer\]\s+(?:Remuxing video from .+? to|Not remuxing media file)\s+""([^""]+)""");
            if (mRemux.Success) return mRemux.Groups[1].Value.Trim();
            Match mDest = Regex.Match(line, @"\[(?:download|ExtractAudio)\]\s+Destination:\s+(.+)$");
            if (mDest.Success) return mDest.Groups[1].Value.Trim();
            Match mAlready = Regex.Match(line, @"\[download\]\s+(.+?)\s+has already been downloaded");
            if (mAlready.Success) return mAlready.Groups[1].Value.Trim();
            return "";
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
                Match mAria = Regex.Match(line, @"\((\d+)%\)\s+CN:(\d+)\s+DL:([^\s\]]+)");
                if (mAria.Success)
                {
                    double pct;
                    if (double.TryParse(mAria.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                    {
                        _progressBar.Indeterminate = false;
                        _progressBar.Value = Math.Min(100, Math.Max(0, pct));
                        SetStatus(string.Format("{0}aria2c {1}% · {2} conexões · {3}/s", prefix, mAria.Groups[1].Value, mAria.Groups[2].Value, mAria.Groups[3].Value), false);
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
                    string sizeText = size > 0 ? " · " + ToolManager.FormatBytesReadable(size) : "";
                    entry.Label = string.Format("[{0}] {1} · {2} · {3} · {4}{5}", id, res, ext, ShortCodec(vcodec), audioTag, sizeText);
                    entry.Selector = hasAudio ? id : (id + "+ba/" + id);
                    videos.Add(entry);
                }
                else
                {
                    string brText = entry.Bitrate > 0 ? ((int)Math.Round(entry.Bitrate) + "k") : "";
                    string sizeText = size > 0 ? " · " + ToolManager.FormatBytesReadable(size) : "";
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

    }
}