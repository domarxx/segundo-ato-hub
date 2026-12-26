using System;
using System.Drawing;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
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
            _videoOptions = new GlassPanel();
            _videoOptions.Controls.Add(CreateSectionLabel("CORTAR TRECHO", pad, y + S(6), S(160)));

            _txtDlTrimEnd = new StyledTextBox(false);
            _txtDlTrimEnd.Placeholder = "Fim";
            _txtDlTrimEnd.Size = new Size(miniTrimW, S(28));
            _txtDlTrimEnd.Location = new Point(pad + innerW - miniTrimW, y);
            _txtDlTrimEnd.Inner.TextChanged += delegate { SyncDlTrimSliderFromText(); };
            _videoOptions.Controls.Add(_txtDlTrimEnd);

            _txtDlTrimStart = new StyledTextBox(false);
            _txtDlTrimStart.Placeholder = "Início";
            _txtDlTrimStart.Size = new Size(miniTrimW, S(28));
            _txtDlTrimStart.Location = new Point(_txtDlTrimEnd.Left - miniTrimW - S(8), y);
            _txtDlTrimStart.Inner.TextChanged += delegate { SyncDlTrimSliderFromText(); };
            _videoOptions.Controls.Add(_txtDlTrimStart);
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
            _videoOptions.Controls.Add(_dlTrimSlider);
            y += S(44);

            // Row 2: Tactile 1-click chips — Subtitles (left) | SponsorBlock (mid) | Extras (right)
            int subStartX = pad;
            int sbStartX = pad + S(200);
            int extStartX = pad + S(366);

            _videoOptions.Controls.Add(CreateSectionLabel("LEGENDAS · PT/EN", subStartX, y, S(188)));
            _videoOptions.Controls.Add(CreateSectionLabel("SPONSORBLOCK", sbStartX, y, S(156)));
            _videoOptions.Controls.Add(CreateSectionLabel("EXTRAS", extStartX, y, innerW - S(366)));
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
            _videoOptions.Controls.Add(_chipSubEmbed);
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
            _videoOptions.Controls.Add(_chipSubSrt);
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
            _videoOptions.Controls.Add(_chipSubAuto);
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
            _videoOptions.Controls.Add(_chipSbSponsor);
            tip.SetToolTip(_chipSbSponsor, "Remover segmentos patrocinados (SponsorBlock)");

            _chipSbAll = new ChipButton("Tudo");
            _chipSbAll.Location = new Point(_chipSbSponsor.Right + chipGap, y);
            _chipSbAll.Size = new Size(S(56), S(30));
            _chipSbAll.Click += delegate
            {
                _chipSbAll.IsActive = !_chipSbAll.IsActive;
                if (_chipSbAll.IsActive) _chipSbSponsor.IsActive = false;
            };
            _videoOptions.Controls.Add(_chipSbAll);
            tip.SetToolTip(_chipSbAll, "Remover patrocinadores, intros, outros e avisos (SponsorBlock)");

            // Extras chips
            _chipEmbedMeta = new ChipButton("Capa/Meta");
            _chipEmbedMeta.Location = new Point(extStartX, y);
            _chipEmbedMeta.Size = new Size(S(86), S(30));
            _chipEmbedMeta.Click += delegate { _chipEmbedMeta.IsActive = !_chipEmbedMeta.IsActive; };
            _videoOptions.Controls.Add(_chipEmbedMeta);
            tip.SetToolTip(_chipEmbedMeta, "Embutir capa (thumbnail) e metadados no arquivo");

            _chipSplitChapters = new ChipButton("Capítulos");
            _chipSplitChapters.Location = new Point(_chipEmbedMeta.Right + chipGap, y);
            _chipSplitChapters.Size = new Size(pad + innerW - (_chipEmbedMeta.Right + chipGap), S(30));
            _chipSplitChapters.Click += delegate { _chipSplitChapters.IsActive = !_chipSplitChapters.IsActive; };
            _videoOptions.Controls.Add(_chipSplitChapters);
            tip.SetToolTip(_chipSplitChapters, "Dividir vídeo em arquivos separados por capítulo");
            y += S(42);

            _videoOptions.Size = new Size(contentW, y);
            _panelAdvanced.Controls.Add(_videoOptions);
            _cookiesLabel = CreateSectionLabel("COOKIES", 0, 0, 0);
            _rateLabel = CreateSectionLabel("LIMITE/S", 0, 0, 0);
            _sizeLabel = CreateSectionLabel("MÁX. (MB)", 0, 0, 0);
            _proxyLabel = CreateSectionLabel("PROXY", 0, 0, 0);
            _templateLabel = CreateSectionLabel("NOME DO ARQUIVO", 0, 0, 0);
            _panelAdvanced.Controls.AddRange(new Control[] { _cookiesLabel, _rateLabel, _sizeLabel, _proxyLabel, _templateLabel });
            _cmbCookies = new CleanSelectBox();
            _cmbCookies.Height = S(30);
            _panelAdvanced.Controls.Add(_cmbCookies);

            _txtRateLimit = new StyledTextBox(false);
            _txtRateLimit.Placeholder = "ex: 5M";
            _txtRateLimit.Height = S(30);
            _panelAdvanced.Controls.Add(_txtRateLimit);

            _txtDlTargetMb = new StyledTextBox(false);
            _txtDlTargetMb.Placeholder = "ex: 10M";
            _txtDlTargetMb.Height = S(30);
            _panelAdvanced.Controls.Add(_txtDlTargetMb);
            string dlTargetTip = "Tamanho máximo do vídeo em MB após baixar (ex: 10 para Discord, 16 para WhatsApp, 25, 50).\nDeixe vazio para manter o tamanho original.";
            tip.SetToolTip(_txtDlTargetMb, dlTargetTip);
            tip.SetToolTip(_txtDlTargetMb.Inner, dlTargetTip);

            _txtProxy = new StyledTextBox(false);
            _txtProxy.Placeholder = "http://host:porta";
            _txtProxy.Height = S(30);
            _panelAdvanced.Controls.Add(_txtProxy);

            _txtOutputTemplate = new StyledTextBox(false);
            _txtOutputTemplate.Text = "%(title)s.%(ext)s";
            _txtOutputTemplate.Height = S(30);
            _panelAdvanced.Controls.Add(_txtOutputTemplate);

            LayoutAdvanced();
        }

        private static void PlaceOption(CrispLabel label, Control input, int x, int y, int width)
        {
            label.SetBounds(x, y, width, label.Height);
            input.SetBounds(x, y + label.Height + 2, width, input.Height);
        }

        private void LayoutAdvanced()
        {
            bool video = _downloadMode == DownloadMode.VideoAudio;
            bool cookies = _downloadMode != DownloadMode.DirectTorrent;
            _videoOptions.Visible = video;
            _cookiesLabel.Visible = _cmbCookies.Visible = cookies;
            _sizeLabel.Visible = _txtDlTargetMb.Visible = video;
            _templateLabel.Visible = _txtOutputTemplate.Visible = video;
            int pad = S(12), gap = S(8);
            int y = video ? _videoOptions.Bottom : pad;
            int right = _panelAdvanced.Width - pad;
            int x = pad;
            if (cookies)
            {
                PlaceOption(_cookiesLabel, _cmbCookies, x, y, video ? S(108) : S(174));
                x = _cmbCookies.Right + gap;
            }
            PlaceOption(_rateLabel, _txtRateLimit, x, y, video ? S(72) : S(150));
            x = _txtRateLimit.Right + gap;
            if (video)
            {
                PlaceOption(_sizeLabel, _txtDlTargetMb, x, y, S(74));
                x = _txtDlTargetMb.Right + gap;
            }
            PlaceOption(_proxyLabel, _txtProxy, x, y, video ? S(116) : right - x);
            x = _txtProxy.Right + gap;
            if (video) PlaceOption(_templateLabel, _txtOutputTemplate, x, y, right - x);
            _panelAdvanced.Height = _txtProxy.Bottom + pad;
        }
    }
}
