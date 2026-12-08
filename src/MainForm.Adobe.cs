using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        // Adobe tab controls (After Effects — HUB2ATO ExtendScript runner via AfterFX.exe -r)
        private GlassPanel _panelAdobe;
        private CrispLabel _lblAdobeHostStatus;
        private ChipButton _btnAdobeBrowse;
        private IconButton _btnAdobeDetect;
        private string _customAfterEffectsPath = "";
        private string _detectedAfterEffectsPath = "";
        private StyledTextBox _txtAdobeGap;
        private StyledTextBox _txtAdobeFrames;
        private CleanSelectBox _cmbAdobeTools;
        private PillButton _btnAdobeRunTool;
        private readonly List<ChipButton> _adobeActionButtons = new List<ChipButton>();

        private void BuildAdobeTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelAdobe = new GlassPanel();
            _panelAdobe.Location = new Point(cardPad, cardPad);
            _panelAdobe.Width = contentW;
            _panelAdobe.Visible = false;

            int y = 0;
            int iconBtnW = S(34);

            // Row 0: Host detection (After Effects — expandable to Premiere/Photoshop later)
            _panelAdobe.Controls.Add(CreateSectionLabel("ADOBE · AFTER EFFECTS (HUB2ATO · BETA)", 0, y, contentW));
            y += S(20);

            int locW = S(96);
            _btnAdobeDetect = new IconButton(IconKind.Refresh, "Re-detectar After Effects");
            _btnAdobeDetect.Size = new Size(iconBtnW, S(32));
            _btnAdobeDetect.Location = new Point(contentW - iconBtnW, y);
            _btnAdobeDetect.Click += delegate { RefreshAdobeHostUi(); };
            _panelAdobe.Controls.Add(_btnAdobeDetect);
            tip.SetToolTip(_btnAdobeDetect, "Detectar automaticamente o AfterFX.exe aberto ou instalado");

            _btnAdobeBrowse = new ChipButton("Localizar");
            _btnAdobeBrowse.Size = new Size(locW, S(32));
            _btnAdobeBrowse.Location = new Point(_btnAdobeDetect.Left - locW - gap, y);
            _btnAdobeBrowse.Click += delegate { BrowseAfterEffectsExe(); };
            _panelAdobe.Controls.Add(_btnAdobeBrowse);
            tip.SetToolTip(_btnAdobeBrowse, "Selecionar manualmente o executável AfterFX.exe");

            _lblAdobeHostStatus = new CrispLabel();
            _lblAdobeHostStatus.Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            _lblAdobeHostStatus.Location = new Point(0, y + S(4));
            _lblAdobeHostStatus.Size = new Size(_btnAdobeBrowse.Left - gap, S(24));
            _panelAdobe.Controls.Add(_lblAdobeHostStatus);
            y += S(44);

            // Row 1: Core HUB2ATO 1-click actions (2 crisp rows of 4 chips)
            int miniW = S(58);
            int miniGap = S(8);
            _panelAdobe.Controls.Add(CreateSectionLabel("AÇÕES RÁPIDAS · TIMELINE E PROJETO", 0, y + S(5), contentW - (miniW * 2) - S(110)));

            CrispLabel lblGap = CreateSectionLabel("GAP", contentW - (miniW * 2) - miniGap - S(82), y + S(6), S(28));
            lblGap.AlignRight = true;
            _panelAdobe.Controls.Add(lblGap);

            _txtAdobeGap = new StyledTextBox(false);
            _txtAdobeGap.Text = "20";
            _txtAdobeGap.Location = new Point(lblGap.Right + S(4), y);
            _txtAdobeGap.Size = new Size(miniW, S(26));
            _panelAdobe.Controls.Add(_txtAdobeGap);
            tip.SetToolTip(_txtAdobeGap, "Espaçamento em pixels usado em Distribuir X/Y");
            tip.SetToolTip(_txtAdobeGap.Inner, "Espaçamento em pixels usado em Distribuir X/Y");

            CrispLabel lblFrames = CreateSectionLabel("FRAMES", _txtAdobeGap.Right + miniGap, y + S(6), S(46));
            lblFrames.AlignRight = true;
            _panelAdobe.Controls.Add(lblFrames);

            _txtAdobeFrames = new StyledTextBox(false);
            _txtAdobeFrames.Text = "10";
            _txtAdobeFrames.Location = new Point(lblFrames.Right + S(4), y);
            _txtAdobeFrames.Size = new Size(miniW, S(26));
            _panelAdobe.Controls.Add(_txtAdobeFrames);
            tip.SetToolTip(_txtAdobeFrames, "Quantidade de frames para deslocar no Scooter (+ / -)");
            tip.SetToolTip(_txtAdobeFrames.Inner, "Quantidade de frames para deslocar no Scooter (+ / -)");
            y += S(32);

            int chipGap = S(6);
            int colW = (contentW - (chipGap * 3)) / 4;
            int lastColW = contentW - (colW * 3) - (chipGap * 3);

            AddAdobeActionChip("Distribuir Y", 0, y, colW, tip, "Distribui camadas selecionadas verticalmente com o Gap informado", delegate
            {
                int gVal = ParsePositiveInt(_txtAdobeGap.Text, 20);
                RunAdobeHubCommand("distributeSpacing", "{\"axis\":\"y\",\"mode\":\"fixed\",\"gap\":" + gVal + ",\"order\":\"geometric\",\"method\":\"edges\"}", "Distribuir Y");
            });
            AddAdobeActionChip("Distribuir X", colW + chipGap, y, colW, tip, "Distribui camadas selecionadas horizontalmente com o Gap informado", delegate
            {
                int gVal = ParsePositiveInt(_txtAdobeGap.Text, 20);
                RunAdobeHubCommand("distributeSpacing", "{\"axis\":\"x\",\"mode\":\"fixed\",\"gap\":" + gVal + ",\"order\":\"geometric\",\"method\":\"edges\"}", "Distribuir X");
            });
            AddAdobeActionChip("Auto Crop", (colW + chipGap) * 2, y, colW, tip, "Recorta a composição ativa exatamente aos limites visíveis (Auto Crop)", delegate
            {
                RunAdobeHubCommand("autoCrop", "{}", "Auto Crop");
            });
            AddAdobeActionChip("Organizar Proj.", (colW + chipGap) * 3, y, lastColW, tip, "Organiza os itens do projeto em pastas (Videos, Images, Audio, Comp, Solid, Other)", delegate
            {
                string orgJson = "{\"Videos\":{\"enabled\":true,\"folder\":\"Videos\",\"extensions\":\"mp4,mov,avi,mkv\"},\"Images\":{\"enabled\":true,\"folder\":\"Images\",\"extensions\":\"jpg,jpeg,png,gif,tif,bmp,webp\"},\"Audio\":{\"enabled\":true,\"folder\":\"Audio\",\"extensions\":\"mp3,wav,aiff,aac\"},\"Comp\":{\"enabled\":true,\"folder\":\"Comp\"},\"Solid\":{\"enabled\":true,\"folder\":\"Solid\"},\"Other\":{\"enabled\":true,\"folder\":\"Other\"},\"exclusion\":{\"type\":\"name\",\"text\":\"\"}}";
                RunAdobeHubCommand("organizeProject", orgJson, "Organizar Projeto");
            });
            y += S(38);

            AddAdobeActionChip("Aparar Quadros", 0, y, colW, tip, "Apara entrada/saída da camada onde a opacidade é 0% (avaliação por quadros)", delegate
            {
                RunAdobeHubCommand("trimZeroOpacity", "{\"mode\":\"evaluate\"}", "Aparar por Quadros");
            });
            AddAdobeActionChip("Aparar Keys", colW + chipGap, y, colW, tip, "Apara camada pelos keyframes de opacidade 0%", delegate
            {
                RunAdobeHubCommand("trimZeroOpacity", "{\"mode\":\"keyframes\"}", "Aparar por Keyframes");
            });
            AddAdobeActionChip("Scooter +", (colW + chipGap) * 2, y, colW, tip, "Avança camadas/keyframes/marcadores selecionados (+Frames)", delegate
            {
                int fVal = ParsePositiveInt(_txtAdobeFrames.Text, 10);
                RunAdobeHubCommand("scootLayers", "{\"frames\":" + fVal + ",\"layerSrc\":true,\"layerInOut\":true,\"layerMarkers\":true,\"kfsMode\":\"all\"}", "Scooter +" + fVal + "f");
            });
            AddAdobeActionChip("Scooter −", (colW + chipGap) * 3, y, lastColW, tip, "Recua camadas/keyframes/marcadores selecionados (-Frames)", delegate
            {
                int fVal = ParsePositiveInt(_txtAdobeFrames.Text, 10);
                RunAdobeHubCommand("scootLayers", "{\"frames\":" + (-fVal) + ",\"layerSrc\":true,\"layerInOut\":true,\"layerMarkers\":true,\"kfsMode\":\"all\"}", "Scooter -" + fVal + "f");
            });
            y += S(38);

            int halfW = (contentW - chipGap) / 2;
            AddAdobeActionChip("Ordenar Camadas (A→Z)", 0, y, halfW, tip, "Ordena camadas selecionadas por nome (Kinda Sorta)", delegate
            {
                RunAdobeHubCommand("sortLayers", "{\"affect\":1,\"orderBy\":4,\"reverse\":false}", "Ordenar Camadas");
            });
            AddAdobeActionChip("Ordenar por In-Point", halfW + chipGap, y, contentW - halfW - chipGap, tip, "Ordena camadas selecionadas pela ordem de entrada na timeline", delegate
            {
                RunAdobeHubCommand("sortLayers", "{\"affect\":1,\"orderBy\":2,\"reverse\":false}", "Ordenar por In-Point");
            });
            y += S(46);

            // Row 2: Integrated HUB2ATO Tools launcher
            _panelAdobe.Controls.Add(CreateSectionLabel("FERRAMENTAS INTEGRADAS · HUB2ATO", 0, y, contentW));
            y += S(20);

            _cmbAdobeTools = new CleanSelectBox();
            _cmbAdobeTools.Location = new Point(0, y);
            _cmbAdobeTools.Size = new Size(contentW, S(34));
            _cmbAdobeTools.Items.Add(new OptionItem("fxconsole", "FX Console — Busca rápida de efeitos", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("truecompduplicator", "True Comp Duplicator — Duplicar sub-composições", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("cropprecomps", "Crop Precomps — Cortar pré-comps aos limites", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("layermarkers", "Layer Markers — Gerenciador de marcadores", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("cameraprojection", "Camera Projection — Setup de projeção 3D", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("duplink", "Duplink — Vincular efeitos entre camadas", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("lightwrap", "Light Wrap — Vazamento de luz nas bordas", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("mergeprojects", "Merge Projects — Mesclar projetos", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("renderlayers", "Render Layers — Renderizar camadas individuais", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("slated", "Slated — Criar claquetes para composições", "", false));
            _cmbAdobeTools.Items.Add(new OptionItem("slicer", "Slicer — Fatiar camadas proceduralmente", "", false));
            _cmbAdobeTools.SelectedIndex = 0;
            _panelAdobe.Controls.Add(_cmbAdobeTools);
            y += S(48);

            // Row 3: Primary CTA
            _btnAdobeRunTool = new PillButton();
            _btnAdobeRunTool.Text = "EXECUTAR NO AFTER EFFECTS";
            _btnAdobeRunTool.ButtonStyle = PillButtonStyle.Accent;
            _btnAdobeRunTool.UseDisplayFont = true;
            _btnAdobeRunTool.Location = new Point(0, y);
            _btnAdobeRunTool.Size = new Size(contentW, S(42));
            _btnAdobeRunTool.Click += delegate
            {
                string toolKey = GetSelectedOptionKey(_cmbAdobeTools);
                if (string.IsNullOrEmpty(toolKey)) return;
                RunAdobeHubCommand("launchTool", "{\"tool\":\"" + toolKey + "\"}", toolKey);
            };
            _panelAdobe.Controls.Add(_btnAdobeRunTool);
            tip.SetToolTip(_btnAdobeRunTool, "Envia a ferramenta selecionada para o After Effects aberto via AfterFX.exe -r");

            _panelAdobe.Height = y + S(44);
            _mainCard.Controls.Add(_panelAdobe);

            RefreshAdobeHostUi();
        }

        private void AddAdobeActionChip(string text, int x, int y, int w, ToolTip tip, string tooltipText, Action onClick)
        {
            ChipButton btn = new ChipButton(text);
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, S(32));
            btn.Click += delegate { if (!_isBusy && onClick != null) onClick(); };
            _panelAdobe.Controls.Add(btn);
            _adobeActionButtons.Add(btn);
            tip.SetToolTip(btn, tooltipText);
        }

        private static int ParsePositiveInt(string raw, int fallback)
        {
            int v;
            return (int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v > 0) ? v : fallback;
        }

        private void BrowseAfterEffectsExe()
        {
            if (_isBusy) return;
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Localizar AfterFX.exe";
                ofd.Filter = "After Effects (AfterFX.exe)|AfterFX.exe|Executáveis (*.exe)|*.exe";
                if (ofd.ShowDialog(this) == DialogResult.OK && File.Exists(ofd.FileName))
                {
                    _customAfterEffectsPath = ofd.FileName;
                    SaveConfig();
                    RefreshAdobeHostUi();
                }
            }
        }

        private void RefreshAdobeHostUi()
        {
            if (_lblAdobeHostStatus == null) return;
            _detectedAfterEffectsPath = ToolManager.FindAfterEffectsExe(_customAfterEffectsPath);
            if (!string.IsNullOrEmpty(_detectedAfterEffectsPath))
            {
                string verLabel = ExtractAdobeVersionLabel(_detectedAfterEffectsPath);
                bool running = Process.GetProcessesByName("AfterFX").Length > 0;
                _lblAdobeHostStatus.Text = running
                    ? ("● " + verLabel + " aberto e pronto")
                    : ("● " + verLabel + " detectado (abra o AE para rodar)");
                _lblAdobeHostStatus.ForeColor = running ? BrandTheme.Success : BrandTheme.Foreground;
            }
            else
            {
                _lblAdobeHostStatus.Text = "○ After Effects não encontrado — clique em Localizar";
                _lblAdobeHostStatus.ForeColor = BrandTheme.MutedForeground;
            }
        }

        private static string ExtractAdobeVersionLabel(string exePath)
        {
            try
            {
                DirectoryInfo di = Directory.GetParent(Path.GetDirectoryName(exePath));
                if (di != null && di.Name.IndexOf("After Effects", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return di.Name.Replace("Adobe ", "");
                }
            }
            catch { }
            return "After Effects";
        }

        private void RunAdobeHubCommand(string command, string paramsJson, string label)
        {
            if (_isBusy) return;
            RefreshAdobeHostUi();
            if (string.IsNullOrEmpty(_detectedAfterEffectsPath) || !File.Exists(_detectedAfterEffectsPath))
            {
                SetStatus("After Effects não encontrado. Clique em 'Localizar' e aponte para AfterFX.exe.", true);
                return;
            }

            if (!ToolManager.EnsureAdobeHostScriptsExtracted())
            {
                SetStatus("Não foi possível extrair os scripts HUB2ATO em " + ToolManager.AdobeHostDir, true);
                return;
            }

            string aeExe = _detectedAfterEffectsPath;
            string hostIndexJs = Path.Combine(ToolManager.AdobeHostDir, "index.jsx").Replace('\\', '/');
            string runId = Guid.NewGuid().ToString("N");
            string runnerPath = Path.Combine(Path.GetTempPath(), "sato_ae_run_" + runId + ".jsx");
            string resultPath = Path.Combine(Path.GetTempPath(), "sato_ae_res_" + runId + ".json");
            string resultPathJs = resultPath.Replace('\\', '/');

            StringBuilder jsx = new StringBuilder();
            jsx.AppendLine("#include \"" + hostIndexJs + "\"");
            jsx.AppendLine("(function(){");
            jsx.AppendLine("  var outStr = \"\";");
            jsx.AppendLine("  try {");
            jsx.AppendLine("    outStr = HUB2ATO.run(" + JsQuote(command) + ", " + JsQuote(paramsJson) + ");");
            jsx.AppendLine("  } catch (e) {");
            jsx.AppendLine("    outStr = '{\"status\":\"error\",\"message\":\"' + String(e).replace(/\"/g, \"'\") + '\"}';");
            jsx.AppendLine("  }");
            jsx.AppendLine("  var f = new File(" + JsQuote(resultPathJs) + ");");
            jsx.AppendLine("  f.encoding = \"UTF-8\";");
            jsx.AppendLine("  if (f.open(\"w\")) { f.write(outStr); f.close(); }");
            jsx.AppendLine("})();");

            try { File.WriteAllText(runnerPath, jsx.ToString(), new UTF8Encoding(false)); }
            catch (Exception ex) { SetStatus("Erro ao preparar script AE: " + ex.Message, true); return; }

            BeginBusyState("ADOBE", false, false);
            SetStatus("Enviando \"" + label + "\" para o After Effects...", false);
            AppendLog("> AfterFX -r [" + label + "]");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string status = "ok";
                string msg = "Comando \"" + label + "\" enviado ao After Effects.";
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(aeExe, "-r " + ToolManager.QuoteArg(runnerPath));
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi)) { }

                    // Poll up to 6s for ExtendScript JSON response
                    for (int i = 0; i < 40; i++)
                    {
                        if (File.Exists(resultPath))
                        {
                            Thread.Sleep(60);
                            string json = File.ReadAllText(resultPath, Encoding.UTF8).Trim();
                            if (!string.IsNullOrEmpty(json))
                            {
                                JavaScriptSerializer ser = new JavaScriptSerializer();
                                Dictionary<string, object> data = ser.DeserializeObject(json) as Dictionary<string, object>;
                                if (data != null)
                                {
                                    status = GetDictString(data, "status");
                                    string m = GetDictString(data, "message");
                                    if (!string.IsNullOrEmpty(m)) msg = m;
                                }
                                break;
                            }
                        }
                        Thread.Sleep(150);
                    }
                }
                catch (Exception ex)
                {
                    status = "error";
                    msg = "Erro ao acionar After Effects: " + ex.Message;
                }
                finally
                {
                    try { if (File.Exists(runnerPath)) File.Delete(runnerPath); } catch { }
                    try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
                }

                RunOnUi(delegate
                {
                    EndBusyState();
                    bool isErr = string.Equals(status, "error", StringComparison.OrdinalIgnoreCase);
                    _progressBar.Value = isErr ? 0 : 100;
                    _header.SetBadge(isErr ? "ERRO" : "CONCLUÍDO", isErr ? BrandTheme.Accent : BrandTheme.Success);
                    AppendLog((isErr ? "✕ " : "✓ ") + msg);
                    SetStatus(msg, isErr);
                });
            });
        }

        private static string JsQuote(string s)
        {
            if (s == null) return "\"\"";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";
        }
    }
}
