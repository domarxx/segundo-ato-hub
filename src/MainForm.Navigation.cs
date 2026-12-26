using System.Collections.Generic;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private sealed class Workspace
        {
            public readonly ActiveTab Id;
            public readonly string Key, Label, Title, Help;
            public readonly GlassPanel Panel;

            public Workspace(ActiveTab id, string key, string label, string title, string help, GlassPanel panel)
            {
                Id = id;
                Key = key;
                Label = label;
                Title = title;
                Help = help;
                Panel = panel;
                panel.AccessibleName = title;
            }
        }

        private Workspace[] _workspaces;
        private Workspace CurrentWorkspace
        {
            get { return System.Array.Find(_workspaces, w => w.Id == _activeTab); }
        }

        private void RegisterWorkspaces()
        {
            _workspaces = new Workspace[]
            {
                new Workspace(ActiveTab.Download, "baixar", "Baixar", "Baixar da internet",
                    "Escolha o tipo de conteúdo, cole o link e indique onde salvar.", _panelDownload),
                new Workspace(ActiveTab.Convert, "midia", "Mídia", "Converter mídia",
                    "Arraste vídeos, áudios ou imagens para ver os formatos disponíveis.", _panelConvert),
                new Workspace(ActiveTab.Files, "arquivos", "Arquivos", "Arquivos e PDFs",
                    "Extraia arquivos, crie um ZIP ou 7Z ou edite documentos PDF.", _panelFiles),
                new Workspace(ActiveTab.Drive, "drive", "Drive", "Copiar entre pastas",
                    "Escolha a nuvem e defina a origem e o destino. A cópia mantém os originais.", _panelDrive),
                new Workspace(ActiveTab.Adobe, "adobe", "Adobe", "Extensão do After Effects",
                    "Localize o After Effects e selecione um pacote .zxp ou .zip para instalar.", _panelAdobe),
                new Workspace(ActiveTab.Dev, "dev", "Dev", "Ferramentas de desenvolvimento",
                    "Consulte portas locais, inspecione dados offline ou limpe pastas de projetos.", _panelDev)
            };
        }

        private void RebuildVisibleTabs()
        {
            _visibleTabs.Clear();
            List<string> labels = new List<string>();
            List<string> tips = new List<string>();
            if (System.Array.TrueForAll(_workspaces, w => _hiddenTabKeys.Contains(w.Key)))
                _hiddenTabKeys.Remove(_workspaces[0].Key);

            foreach (Workspace w in _workspaces)
            {
                if (_hiddenTabKeys.Contains(w.Key)) continue;
                _visibleTabs.Add(w.Id);
                labels.Add(w.Label);
                tips.Add(w.Help + "  (Ctrl+" + labels.Count + ")");
            }
            int index = System.Math.Max(0, _visibleTabs.IndexOf(_activeTab));
            int right = _btnAppUpdate.Visible ? _btnAppUpdate.Left : _btnUpdateTools.Left;
            _segmentedTabs.Width = System.Math.Min(right - _segmentedTabs.Left - S(8), labels.Count * S(132));
            _segmentedTabs.SetLabels(labels.ToArray(), index);
            _segmentedTabs.SetTooltips(_tip, tips.ToArray());
            ApplyTabVisibility(_visibleTabs[index]);
        }

        private void OpenSettingsDialog()
        {
            if (_isBusy) return;
            List<string> keys = new List<string>(), labels = new List<string>(), help = new List<string>();
            foreach (Workspace w in _workspaces)
            {
                keys.Add(w.Key);
                labels.Add(w.Label);
                help.Add(w.Help);
            }
            using (SettingsForm dlg = new SettingsForm(keys, labels, help, _hiddenTabKeys))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _hasCustomTabPrefs = true;
                    _hiddenTabKeys.Clear();
                    _hiddenTabKeys.AddRange(dlg.HiddenTabsResult);
                    RebuildVisibleTabs();
                    SaveConfig();
                }
                if (dlg.PackagesChanged)
                {
                    UpdateDriveAccountUi();
                    SetStatus("Pacotes atualizados.", false);
                }
            }
        }

        private void SwitchTab(ActiveTab tab)
        {
            if (_isBusy) return;
            if (!_visibleTabs.Contains(tab))
            {
                _hiddenTabKeys.Remove(System.Array.Find(_workspaces, w => w.Id == tab).Key);
                RebuildVisibleTabs();
            }
            _segmentedTabs.SelectedIndex = _visibleTabs.IndexOf(tab);
        }

        private void ApplyTabVisibility(ActiveTab tab)
        {
            bool changed = tab != _activeTab;
            if (changed) _showTabHint = false;
            _activeTab = tab;
            SuspendLayout();
            try
            {
                foreach (Workspace w in _workspaces) w.Panel.Visible = w.Id == tab;
                if (changed) _mainCard.AutoScrollPosition = System.Drawing.Point.Empty;
                if (changed && !_isInitializing)
                {
                    if (tab == ActiveTab.Drive)
                    {
                        UpdateDriveAccountUi();
                        if (string.IsNullOrEmpty(_connectedDriveEmail)) RefreshDriveEmailAsync();
                    }
                    if (tab == ActiveTab.Adobe) RefreshAdobeHostUi();
                    if (tab == ActiveTab.Dev && _devMode == DevMode.Ports && _lstDevPorts.Items.Count == 0)
                        RefreshDevPortsAsync();
                }
                ReflowLayout();
            }
            finally { ResumeLayout(true); }
        }

        private void ShowGuide(string title, string help)
        {
            _lblTabTitle.Text = title;
            _lblTabHint.Text = help;
            _tip.SetToolTip(_lblTabHint, help);
        }

        private void RefreshGuide()
        {
            if (_workspaces == null) return;
            Workspace w = CurrentWorkspace;
            ShowGuide(w.Title, w.Help);
            switch (_activeTab)
            {
                case ActiveTab.Download:
                    if (_batchMode) ShowGuide("Baixar em lote", "Cole um link por linha. Todos usam a mesma pasta de destino.");
                    else if (_downloadMode == DownloadMode.Images)
                        ShowGuide("Baixar imagens", "Cole o link de uma foto ou galeria e escolha como salvar as imagens.");
                    else if (_downloadMode == DownloadMode.DirectTorrent)
                        ShowGuide("Baixar arquivo ou torrent", "Cole um link direto, um endereço magnet ou a URL de um arquivo .torrent.");
                    break;
                case ActiveTab.Drive:
                    if (_driveToDriveMode) ShowGuide("Copiar entre nuvens", "Confira as contas de origem e destino antes de iniciar a cópia.");
                    else if (_driveOriginIsLocal) ShowGuide("Enviar para a nuvem", "Indique a pasta de destino na nuvem. A pasta original fica no computador.");
                    else ShowGuide("Copiar da nuvem", "Conecte sua conta e informe a origem. O destino pode ser uma pasta local ou outra nuvem.");
                    break;
                case ActiveTab.Convert:
                    if (_convInputKind == "image" || _convInputKind == "cbz")
                        ShowGuide("Otimizar imagens", "Escolha o formato de saída ou uma ferramenta de imagem e confira a prévia no destino.");
                    else if (_convInputKind == "audio")
                        ShowGuide("Processar áudio", "Escolha um formato de áudio, limpe a voz ou gere uma legenda em português.");
                    break;
                case ActiveTab.Files:
                    if (_filesMode == FilesMode.Pdf)
                        ShowGuide("Organizar PDFs", _pdfAction == "merge" ? "Escolha dois ou mais PDFs na ordem em que devem aparecer." :
                            _pdfAction == "trim" ? "Informe as páginas que deseja salvar. Exemplo: 1,3,7-10." :
                            _pdfAction == "split" ? "Cada página será salva em um arquivo separado." :
                            "Escolha os PDFs e a pasta onde deseja salvar as cópias otimizadas.");
                    else ShowGuide("Compactar ou extrair", _archAction == "extract" ?
                        "Escolha um arquivo compactado e a pasta onde deseja extrair o conteúdo." :
                        "Selecione arquivos ou uma pasta. Para proteger o pacote, informe uma senha.");
                    break;
                case ActiveTab.Dev:
                    if (_devMode == DevMode.Ports) ShowGuide("Portas locais", "Selecione uma porta para identificar o processo. Liberar a porta encerra esse processo.");
                    if (_devMode == DevMode.Inspector) ShowGuide("Inspetor offline", "Escolha a ferramenta e cole o texto de entrada. O processamento é local.");
                    if (_devMode == DevMode.Cleaner) ShowGuide("Limpeza de projetos", "Escolha uma pasta, analise o espaço usado e selecione o que deseja apagar.");
                    break;
            }

            int width = TextRenderer.MeasureText(_lblTabTitle.Text, _lblTabTitle.Font,
                System.Drawing.Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + S(4);
            _lblTabTitle.Width = System.Math.Min(width, _mainCard.Width - 2 * _btnGuide.Width);
            _lblTabTitle.Left = _mainCard.Left + (_mainCard.Width - _lblTabTitle.Width) / 2;
            _btnGuide.Left = _lblTabTitle.Right;
            _btnGuide.Top = _lblTabTitle.Top;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.L)) { ToggleLogPanel(); return true; }
            if (keyData == Keys.F1) { ToggleGuide(); return true; }
            if (!_isBusy && _visibleTabs.Count > 0)
            {
                int index = _visibleTabs.IndexOf(_activeTab);
                if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab))
                {
                    int step = (keyData & Keys.Shift) == 0 ? 1 : -1;
                    SwitchTab(_visibleTabs[(index + step + _visibleTabs.Count) % _visibleTabs.Count]);
                    return true;
                }
                int number = (int)keyData - (int)(Keys.Control | Keys.D1);
                if (number >= 0 && number < _visibleTabs.Count) { SwitchTab(_visibleTabs[number]); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
