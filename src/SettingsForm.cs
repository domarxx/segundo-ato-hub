using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace YtDlpSimple
{
    class SettingsForm : BrandedDialogForm
    {
        private class AccordionRow
        {
            public string Key;
            public ToolPackageInfo Pkg;
            public Panel Container;
            public Label HeaderLabel;
            public ChipButton ToggleBtn;
            public Panel DetailPanel;
            public int TargetDetailHeight;
            public float CurrentDetailHeight;
            public float StartDetailHeight;
            public float EndDetailHeight;
        }

        private readonly Dictionary<string, CleanCheckBox> _tabChecks = new Dictionary<string, CleanCheckBox>();
        private readonly Panel _pkgContainer;
        private readonly GlassPanel _pkgCard;
        private readonly PillButton _btnSave;
        private readonly ChipButton _btnUninstallAll;
        private readonly int _margin = 24;
        private readonly int _contentW = 500;
        private readonly int _cardInnerW;
        private readonly Label _lblPkgSummary;
        private readonly List<AccordionRow> _rows = new List<AccordionRow>();
        private readonly ToolTip _tabTip;
        private readonly System.Windows.Forms.Timer _animTimer;
        private readonly Stopwatch _animWatch = Stopwatch.StartNew();
        private long _animStartMs = 0;
        private const float AnimDurationMs = 190f;
        private string _expandedPkgKey = "";
        public List<string> HiddenTabsResult { get; private set; }
        public bool PackagesChanged { get; private set; }

        public SettingsForm(List<string> allTabKeys, List<string> allTabLabels, List<string> allTabDescriptions, List<string> hiddenTabs)
            : base("Configurações · Segundo Ato Hub", FormStartPosition.CenterParent)
        {
            HiddenTabsResult = new List<string>(hiddenTabs ?? new List<string>());
            PackagesChanged = false;
            SuspendLayout();

            int margin = _margin;
            int contentW = _contentW;
            int fullW = contentW + (margin * 2);
            _cardInnerW = contentW - 28;

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 15;
            _animTimer.Tick += OnAccordionAnimTick;

            AddBrandedTopBar(fullW, margin, "CONFIGURAÇÕES");
            int y = 70;

            // 1. Storage card
            GlassPanel storeCard = new GlassPanel();
            storeCard.DrawGlassCard = true;
            storeCard.CornerRadius = 10f;
            storeCard.Location = new Point(margin, y);
            storeCard.Size = new Size(contentW, 66);

            Label lblStoreTitle = new Label();
            lblStoreTitle.Text = ToolManager.IsPortableDataDir
                ? "PASTA DE DADOS · MODO PORTÁTIL (APAGOU A PASTA = DESINSTALOU TUDO)"
                : "PASTA DE DADOS · APPDATA DO USUÁRIO";
            lblStoreTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblStoreTitle.ForeColor = BrandTheme.Accent;
            lblStoreTitle.BackColor = Color.Transparent;
            lblStoreTitle.Location = new Point(14, 11);
            lblStoreTitle.Size = new Size(_cardInnerW - 96, 16);
            storeCard.Controls.Add(lblStoreTitle);

            Label lblStorePath = new Label();
            lblStorePath.Text = ToolManager.AppDataDir;
            lblStorePath.Font = BrandAssets.CreateBodyFont(8.1f, FontStyle.Regular);
            lblStorePath.ForeColor = BrandTheme.MutedForeground;
            lblStorePath.BackColor = Color.Transparent;
            lblStorePath.AutoEllipsis = true;
            lblStorePath.Location = new Point(14, 32);
            lblStorePath.Size = new Size(_cardInnerW - 102, 22);
            storeCard.Controls.Add(lblStorePath);

            ChipButton btnOpenData = new ChipButton("Abrir pasta");
            btnOpenData.Size = new Size(92, 30);
            btnOpenData.Location = new Point(contentW - 14 - 92, 18);
            btnOpenData.Click += delegate
            {
                try
                {
                    if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
                    Process.Start("explorer.exe", "\"" + ToolManager.AppDataDir + "\"");
                }
                catch { }
            };
            storeCard.Controls.Add(btnOpenData);
            Controls.Add(storeCard);
            y += storeCard.Height + 14;

            // 2. Visible tabs card
            GlassPanel tabsCard = new GlassPanel();
            tabsCard.DrawGlassCard = true;
            tabsCard.CornerRadius = 10f;
            tabsCard.Location = new Point(margin, y);
            tabsCard.Size = new Size(contentW, 96);

            _tabTip = new ToolTip();
            _tabTip.InitialDelay = 200;
            _tabTip.AutoPopDelay = 12000;

            Label lblTabsTitle = new Label();
            lblTabsTitle.Text = "ABAS VISÍVEIS · MANTENHA PELO MENOS UMA MARCADA";
            lblTabsTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblTabsTitle.ForeColor = BrandTheme.MutedForeground;
            lblTabsTitle.BackColor = Color.Transparent;
            lblTabsTitle.Location = new Point(14, 11);
            lblTabsTitle.Size = new Size(_cardInnerW, 16);
            tabsCard.Controls.Add(lblTabsTitle);

            Label lblTabDesc = new Label();
            lblTabDesc.Text = (allTabDescriptions != null && allTabDescriptions.Count > 0)
                ? (allTabLabels[0] + " — " + allTabDescriptions[0])
                : "Passe o mouse sobre uma aba para ver o que ela faz.";
            lblTabDesc.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Regular);
            lblTabDesc.ForeColor = BrandTheme.MutedForeground;
            lblTabDesc.BackColor = Color.Transparent;
            lblTabDesc.AutoEllipsis = true;
            lblTabDesc.Location = new Point(14, 67);
            lblTabDesc.Size = new Size(_cardInnerW, 18);
            tabsCard.Controls.Add(lblTabDesc);

            int tabX = 14;
            int perTabW = _cardInnerW / Math.Max(1, allTabKeys.Count);
            for (int i = 0; i < allTabKeys.Count; i++)
            {
                string key = allTabKeys[i];
                string label = allTabLabels[i];
                string desc = (allTabDescriptions != null && i < allTabDescriptions.Count) ? allTabDescriptions[i] : "";
                CleanCheckBox chk = new CleanCheckBox();
                chk.Text = label;
                chk.Checked = !HiddenTabsResult.Contains(key);
                chk.Location = new Point(tabX, 37);
                chk.Size = new Size(perTabW - 4, 24);
                if (!string.IsNullOrEmpty(desc))
                {
                    _tabTip.SetToolTip(chk, label + ": " + desc);
                    string capturedDesc = label + " — " + desc;
                    chk.MouseEnter += delegate { lblTabDesc.Text = capturedDesc; };
                    chk.GotFocus += delegate { lblTabDesc.Text = capturedDesc; };
                }
                chk.CheckedChanged += delegate
                {
                    int checkedCount = 0;
                    foreach (KeyValuePair<string, CleanCheckBox> kv in _tabChecks)
                    {
                        if (kv.Value.Checked) checkedCount++;
                    }
                    if (checkedCount == 0) chk.Checked = true;
                };
                _tabChecks[key] = chk;
                tabsCard.Controls.Add(chk);
                tabX += perTabW;
            }
            Controls.Add(tabsCard);
            y += tabsCard.Height + 14;

            // 3. On-demand packages card (Smooth 60fps Accordion + batch uninstall)
            _pkgCard = new GlassPanel();
            _pkgCard.DrawGlassCard = true;
            _pkgCard.CornerRadius = 10f;
            _pkgCard.Location = new Point(margin, y);
            _pkgCard.Width = contentW;

            Label lblPkgTitle = new Label();
            lblPkgTitle.Text = "FERRAMENTAS INSTALADAS E DISPONÍVEIS";
            lblPkgTitle.Font = BrandAssets.CreateBodyFont(7.3f, FontStyle.Bold);
            lblPkgTitle.ForeColor = BrandTheme.MutedForeground;
            lblPkgTitle.BackColor = Color.Transparent;
            lblPkgTitle.Location = new Point(14, 13);
            lblPkgTitle.Size = new Size(165, 16);
            _pkgCard.Controls.Add(lblPkgTitle);

            _btnUninstallAll = new ChipButton("Desinstalar locais");
            _btnUninstallAll.Size = new Size(124, 24);
            _btnUninstallAll.Location = new Point(contentW - 14 - 124, 9);
            _btnUninstallAll.Click += delegate
            {
                List<ToolPackageInfo> current = ToolManager.GetManagedPackages();
                int localInstalled = 0;
                long localBytes = 0;
                foreach (ToolPackageInfo item in current)
                {
                    if (item.Installed && !item.IsSystemPath) { localInstalled++; localBytes += item.SizeBytes; }
                }
                if (localInstalled == 0) return;
                string summary = string.Format("Remover {0} {1} da pasta local ({2})?",
                    localInstalled, localInstalled == 1 ? "pacote instalado" : "pacotes instalados", ToolManager.FormatBytesReadable(localBytes));
                using (ConfirmActionForm warn = new ConfirmActionForm(
                    "Desinstalar pacotes locais",
                    "DESINSTALAR PACOTES LOCAIS",
                    summary,
                    "As ferramentas serão baixadas novamente quando você usar os módulos correspondentes.",
                    "REMOVER LOCAIS",
                    "Cancelar"))
                {
                    if (warn.ShowDialog(this) != DialogResult.OK) return;
                }
                bool any = false;
                foreach (ToolPackageInfo item in current)
                {
                    if (item.Installed && !item.IsSystemPath && ToolManager.UninstallPackage(item.Key)) any = true;
                }
                if (any)
                {
                    PackagesChanged = true;
                    _expandedPkgKey = "";
                    RebuildPackageRows();
                }
            };
            _pkgCard.Controls.Add(_btnUninstallAll);

            _lblPkgSummary = new Label();
            _lblPkgSummary.Font = BrandAssets.CreateBodyFont(7.5f, FontStyle.Regular);
            _lblPkgSummary.ForeColor = BrandTheme.MutedForeground;
            _lblPkgSummary.BackColor = Color.Transparent;
            _lblPkgSummary.TextAlign = ContentAlignment.MiddleRight;
            _lblPkgSummary.Location = new Point(176, 12);
            _lblPkgSummary.Size = new Size(_btnUninstallAll.Left - 184, 18);
            _pkgCard.Controls.Add(_lblPkgSummary);

            _pkgContainer = new Panel();
            _pkgContainer.BackColor = Color.Transparent;
            _pkgContainer.Location = new Point(14, 40);
            _pkgContainer.Size = new Size(_cardInnerW, 160);
            _pkgCard.Controls.Add(_pkgContainer);
            Controls.Add(_pkgCard);

            _btnSave = new PillButton();
            _btnSave.Text = "SALVAR E FECHAR";
            _btnSave.ButtonStyle = PillButtonStyle.Accent;
            _btnSave.UseDisplayFont = true;
            _btnSave.Size = new Size(contentW, 42);
            _btnSave.Click += delegate
            {
                HiddenTabsResult.Clear();
                foreach (KeyValuePair<string, CleanCheckBox> kv in _tabChecks)
                {
                    if (!kv.Value.Checked) HiddenTabsResult.Add(kv.Key);
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(_btnSave);

            RebuildPackageRows();
            ResumeLayout(true);
            PerformAutoScale();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
                if (_tabTip != null) _tabTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private void RebuildPackageRows()
        {
            _animTimer.Stop();
            _pkgContainer.SuspendLayout();
            _pkgContainer.Controls.Clear();
            _rows.Clear();

            List<ToolPackageInfo> pkgs = ToolManager.GetManagedPackages();
            long totalBytes = 0;
            int installedCount = 0;
            int localCount = 0;

            for (int i = 0; i < pkgs.Count; i++)
            {
                ToolPackageInfo pkg = pkgs[i];
                if (pkg.Installed)
                {
                    installedCount++;
                    totalBytes += pkg.SizeBytes;
                    if (!pkg.IsSystemPath) localCount++;
                }

                AccordionRow row = new AccordionRow();
                row.Key = pkg.Key;
                row.Pkg = pkg;
                row.Container = new Panel();
                row.Container.BackColor = Color.Transparent;
                row.Container.Width = _cardInnerW;

                string dot = pkg.Installed ? "● " : "○ ";
                row.HeaderLabel = new Label();
                row.HeaderLabel.Text = "▸ " + dot + pkg.Name;
                row.HeaderLabel.Font = BrandAssets.CreateBodyFont(8.4f, pkg.Installed ? FontStyle.Bold : FontStyle.Regular);
                row.HeaderLabel.ForeColor = pkg.Installed ? BrandTheme.Foreground : BrandTheme.MutedForeground;
                row.HeaderLabel.BackColor = Color.Transparent;
                row.HeaderLabel.Cursor = Cursors.Hand;
                row.HeaderLabel.Location = new Point(0, 4);
                row.HeaderLabel.Size = new Size(_cardInnerW - 180, 19);
                row.HeaderLabel.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(row.HeaderLabel);

                Label lblWeight = new Label();
                lblWeight.Text = !pkg.Installed
                    ? "não instalado"
                    : (pkg.SizeBytes > 0 ? ToolManager.FormatBytesReadable(pkg.SizeBytes) : "instalado") + (pkg.IsSystemPath ? " · PATH" : "");
                lblWeight.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
                lblWeight.ForeColor = BrandTheme.MutedForeground;
                lblWeight.BackColor = Color.Transparent;
                lblWeight.TextAlign = ContentAlignment.MiddleRight;
                lblWeight.Cursor = Cursors.Hand;
                lblWeight.Location = new Point(_cardInnerW - 180, 4);
                lblWeight.Size = new Size(106, 19);
                lblWeight.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(lblWeight);

                row.ToggleBtn = new ChipButton("Detalhes");
                row.ToggleBtn.Size = new Size(68, 22);
                row.ToggleBtn.Location = new Point(_cardInnerW - 68, 3);
                row.ToggleBtn.Click += delegate { ToggleAccordion(row.Key); };
                row.Container.Controls.Add(row.ToggleBtn);

                row.DetailPanel = new Panel();
                row.DetailPanel.BackColor = Color.Transparent;
                row.DetailPanel.Location = new Point(0, 28);
                row.DetailPanel.Size = new Size(_cardInnerW, 0);

                int dy = 2;
                Label lblDesc = new Label();
                lblDesc.Text = pkg.Description;
                lblDesc.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
                lblDesc.ForeColor = BrandTheme.Foreground;
                lblDesc.BackColor = Color.Transparent;
                lblDesc.Location = new Point(16, dy);
                lblDesc.Size = new Size(_cardInnerW - 20, 16);
                row.DetailPanel.Controls.Add(lblDesc);
                dy += 18;

                Label lblPath = new Label();
                lblPath.Text = pkg.Installed
                    ? ((pkg.IsSystemPath ? "Sistema (PATH): " : "Local do Hub: ") + pkg.PathInfo)
                    : "Baixado automaticamente na primeira vez que você usar este módulo.";
                lblPath.Font = BrandAssets.CreateBodyFont(7.4f, FontStyle.Regular);
                lblPath.ForeColor = BrandTheme.MutedForeground;
                lblPath.BackColor = Color.Transparent;
                lblPath.AutoEllipsis = true;
                lblPath.Location = new Point(16, dy);
                lblPath.Size = new Size(_cardInnerW - 20, 16);
                row.DetailPanel.Controls.Add(lblPath);
                dy += 18;

                if (!string.IsNullOrEmpty(pkg.RepoUrl))
                {
                    LinkLabel lnkRepo = CreateExternalLink("GitHub  →  " + pkg.RepoUrl, pkg.RepoUrl, 16, dy, 7.6f);
                    row.DetailPanel.Controls.Add(lnkRepo);
                    dy += 20;
                }

                if (pkg.Installed)
                {
                    int ax = 16;
                    string pathToOpen = File.Exists(pkg.PathInfo) ? Path.GetDirectoryName(pkg.PathInfo) : pkg.PathInfo;
                    ChipButton btnOpen = new ChipButton("Abrir pasta");
                    btnOpen.Size = new Size(88, 26);
                    btnOpen.Location = new Point(ax, dy);
                    btnOpen.Click += delegate
                    {
                        try { if (Directory.Exists(pathToOpen)) Process.Start("explorer.exe", "\"" + pathToOpen + "\""); } catch { }
                    };
                    row.DetailPanel.Controls.Add(btnOpen);
                    ax += 94;

                    if (!pkg.IsSystemPath)
                    {
                        ChipButton btnDel = new ChipButton("Desinstalar pacote");
                        btnDel.Size = new Size(126, 26);
                        btnDel.Location = new Point(ax, dy);
                        btnDel.Click += delegate
                        {
                            if (ToolManager.UninstallPackage(pkg.Key))
                            {
                                PackagesChanged = true;
                                _expandedPkgKey = "";
                                RebuildPackageRows();
                            }
                        };
                        row.DetailPanel.Controls.Add(btnDel);
                    }
                    else
                    {
                        ChipButton btnSysDel = new ChipButton("Desinstalar do sistema (WinGet)");
                        btnSysDel.Size = new Size(192, 26);
                        btnSysDel.Location = new Point(ax, dy);
                        btnSysDel.Click += delegate
                        {
                            using (ConfirmSystemUninstallForm warn = new ConfirmSystemUninstallForm(pkg.Name, pkg.PathInfo))
                            {
                                if (warn.ShowDialog(this) != DialogResult.OK) return;
                            }
                            btnSysDel.Enabled = false;
                            btnSysDel.Text = "Removendo...";
                            System.Threading.ThreadPool.QueueUserWorkItem(delegate
                            {
                                string msg;
                                ToolManager.UninstallSystemPackageViaWinget(pkg.Key, out msg);
                                if (!IsDisposed)
                                {
                                    BeginInvoke(new MethodInvoker(delegate
                                    {
                                        PackagesChanged = true;
                                        _expandedPkgKey = "";
                                        RebuildPackageRows();
                                    }));
                                }
                            });
                        };
                        row.DetailPanel.Controls.Add(btnSysDel);
                    }
                    dy += 34;
                }
                else
                {
                    dy += 6;
                }

                row.TargetDetailHeight = dy;
                bool expanded = string.Equals(_expandedPkgKey, pkg.Key, StringComparison.OrdinalIgnoreCase);
                row.CurrentDetailHeight = expanded ? dy : 0f;
                row.StartDetailHeight = row.CurrentDetailHeight;
                row.EndDetailHeight = row.CurrentDetailHeight;
                row.DetailPanel.Height = (int)row.CurrentDetailHeight;
                row.HeaderLabel.Text = (expanded ? "▾ " : "▸ ") + dot + pkg.Name;
                row.ToggleBtn.Text = expanded ? "Ocultar" : "Detalhes";
                row.ToggleBtn.AccessibleName = (expanded ? "Ocultar detalhes de " : "Ver detalhes de ") + pkg.Name;
                row.ToggleBtn.IsActive = expanded;

                row.Container.Controls.Add(row.DetailPanel);
                _pkgContainer.Controls.Add(row.Container);
                _rows.Add(row);
            }

            _btnUninstallAll.Visible = (localCount > 0);
            _lblPkgSummary.Width = (_btnUninstallAll.Visible ? _btnUninstallAll.Left : (_contentW - 14)) - 182;
            _lblPkgSummary.Text = installedCount == 0
                ? "Nenhum pacote instalado"
                : string.Format("{0} {1} · {2}", installedCount, installedCount == 1 ? "instalado" : "instalados", ToolManager.FormatBytesReadable(totalBytes));

            _pkgContainer.ResumeLayout(true);
            LayoutAccordionRows();
        }

        private void ToggleAccordion(string key)
        {
            _expandedPkgKey = string.Equals(_expandedPkgKey, key, StringComparison.OrdinalIgnoreCase) ? "" : key;
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                bool open = string.Equals(_expandedPkgKey, r.Key, StringComparison.OrdinalIgnoreCase);
                string dot = r.Pkg.Installed ? "● " : "○ ";
                r.HeaderLabel.Text = (open ? "▾ " : "▸ ") + dot + r.Pkg.Name;
                r.ToggleBtn.Text = open ? "Ocultar" : "Detalhes";
                r.ToggleBtn.AccessibleName = (open ? "Ocultar detalhes de " : "Ver detalhes de ") + r.Pkg.Name;
                r.ToggleBtn.IsActive = open;
                r.StartDetailHeight = r.CurrentDetailHeight;
                r.EndDetailHeight = open ? r.TargetDetailHeight : 0f;
            }
            _animStartMs = _animWatch.ElapsedMilliseconds;
            _animTimer.Start();
        }

        private void OnAccordionAnimTick(object sender, EventArgs e)
        {
            float p = Math.Min(1f, (_animWatch.ElapsedMilliseconds - _animStartMs) / AnimDurationMs);
            float eased = MotionEase.OutQuintSoft(p);
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                r.CurrentDetailHeight = MotionEase.Lerp(r.StartDetailHeight, r.EndDetailHeight, eased);
            }
            LayoutAccordionRows();
            if (p >= 1f) _animTimer.Stop();
        }

        private void LayoutAccordionRows()
        {
            int ry = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                AccordionRow r = _rows[i];
                int dh = (int)Math.Round(r.CurrentDetailHeight);
                r.DetailPanel.Height = dh;
                r.Container.Location = new Point(0, ry);
                r.Container.Height = 28 + dh;
                ry += r.Container.Height;
            }
            _pkgContainer.Height = ry;
            _pkgCard.Height = 40 + ry + 10;
            int saveY = _pkgCard.Bottom + 16;
            _btnSave.Location = new Point(_margin, saveY);
            int targetClientH = saveY + 42 + 22;
            if (ClientSize.Height != targetClientH || ClientSize.Width != _contentW + (_margin * 2))
            {
                ClientSize = new Size(_contentW + (_margin * 2), targetClientH);
            }
        }
    }
}
