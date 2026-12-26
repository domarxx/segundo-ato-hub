using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;
using Microsoft.Win32;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        // Adobe tab controls — CEP Extension Installer & Manager (After Effects)
        private GlassPanel _panelAdobe;
        private CrispLabel _lblAdobeHostStatus;
        private CrispLabel _lblAdobeExtStatus;
        private CrispLabel _lblAdobeCepStatus;
        private ChipButton _btnAdobeBrowse;
        private IconButton _btnAdobeDetect;
        private ChipButton _btnAdobeEnableCep;
        private ChipButton _btnAdobeOpenCep;
        private ChipButton _btnAdobeLaunchAe;
        private PillButton _btnAdobeInstallExt;
        private IconButton _btnAdobeUninstallExt;
        private string _customAfterEffectsPath = "";
        private string _detectedAfterEffectsPath = "";

        private const string AdobeExtensionFolderId = "com.segundoato.hub2ato";

        private static string GetAdobeCepExtensionsDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Adobe", "CEP", "extensions");
        }

        private static string GetInstalledExtensionDir()
        {
            return Path.Combine(GetAdobeCepExtensionsDir(), AdobeExtensionFolderId);
        }

        private void BuildAdobeTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelAdobe = new GlassPanel();
            _panelAdobe.Location = new Point(cardPad, cardPad);
            _panelAdobe.Width = contentW;
            _panelAdobe.Visible = false;

            int y = 0;
            int iconBtnW = S(34);

            // Row 0: Adobe host detection
            _panelAdobe.Controls.Add(CreateSectionLabel("AFTER EFFECTS · STATUS", 0, y, contentW));
            y += S(20);

            int locW = S(96);
            _btnAdobeDetect = new IconButton(IconKind.Refresh, "Re-detectar After Effects");
            _btnAdobeDetect.Size = new Size(iconBtnW, S(32));
            _btnAdobeDetect.Location = new Point(contentW - iconBtnW, y);
            _btnAdobeDetect.Click += delegate { RefreshAdobeHostUi(); };
            _panelAdobe.Controls.Add(_btnAdobeDetect);
            tip.SetToolTip(_btnAdobeDetect, "Detectar automaticamente o AfterFX.exe instalado e o status da extensão");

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

            // Row 1: Extension status glass card
            GlassPanel extCard = new GlassPanel();
            extCard.DrawGlassCard = true;
            extCard.CornerRadius = 10f;
            extCard.Location = new Point(0, y);
            extCard.Size = new Size(contentW, S(104));

            extCard.Controls.Add(CreateSectionLabel("EXTENSÃO SEGUNDO ATO · PAINEL NATIVO (CEP)", S(14), S(12), contentW - S(28)));

            _lblAdobeExtStatus = new CrispLabel();
            _lblAdobeExtStatus.Font = BrandAssets.CreateBodyFont(8.6f, FontStyle.Bold);
            _lblAdobeExtStatus.Location = new Point(S(14), S(34));
            _lblAdobeExtStatus.Size = new Size(contentW - S(28), S(20));
            extCard.Controls.Add(_lblAdobeExtStatus);

            _lblAdobeCepStatus = new CrispLabel();
            _lblAdobeCepStatus.Font = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
            _lblAdobeCepStatus.ForeColor = BrandTheme.MutedForeground;
            _lblAdobeCepStatus.Location = new Point(S(14), S(56));
            _lblAdobeCepStatus.Size = new Size(contentW - S(28), S(18));
            extCard.Controls.Add(_lblAdobeCepStatus);

            CrispLabel lblNote = new CrispLabel();
            lblNote.Text = "Após instalar, reinicie o After Effects e abra Janela → Extensões → Segundo Ato.";
            lblNote.Font = BrandAssets.CreateBodyFont(7.6f, FontStyle.Regular);
            lblNote.ForeColor = BrandTheme.MutedForeground;
            lblNote.Location = new Point(S(14), S(77));
            lblNote.Size = new Size(contentW - S(28), S(18));
            extCard.Controls.Add(lblNote);

            _panelAdobe.Controls.Add(extCard);
            y += extCard.Height + S(14);

            // Row 2: Utility shortcut chips (CEP Dev Mode | Open CEP Folder | Open After Effects)
            int chipGap = S(6);
            int w3 = (contentW - (chipGap * 2)) / 3;

            _btnAdobeEnableCep = new ChipButton("Liberar modo CEP");
            _btnAdobeEnableCep.Location = new Point(0, y);
            _btnAdobeEnableCep.Size = new Size(w3, S(32));
            _btnAdobeEnableCep.Click += delegate { EnableAdobeCepDebugMode(); };
            _panelAdobe.Controls.Add(_btnAdobeEnableCep);
            tip.SetToolTip(_btnAdobeEnableCep, "Ativa PlayerDebugMode=1 no Registro do usuário (HKCU) para o After Effects carregar extensões locais sem Admin");

            _btnAdobeOpenCep = new ChipButton("Abrir pasta CEP");
            _btnAdobeOpenCep.Location = new Point(w3 + chipGap, y);
            _btnAdobeOpenCep.Size = new Size(w3, S(32));
            _btnAdobeOpenCep.Click += delegate { OpenAdobeCepFolder(); };
            _panelAdobe.Controls.Add(_btnAdobeOpenCep);
            tip.SetToolTip(_btnAdobeOpenCep, "Abre %APPDATA%\\Adobe\\CEP\\extensions no Explorer");

            _btnAdobeLaunchAe = new ChipButton("Abrir After Effects");
            _btnAdobeLaunchAe.Location = new Point((w3 + chipGap) * 2, y);
            _btnAdobeLaunchAe.Size = new Size(contentW - ((w3 + chipGap) * 2), S(32));
            _btnAdobeLaunchAe.Click += delegate { LaunchDetectedAfterEffects(); };
            _panelAdobe.Controls.Add(_btnAdobeLaunchAe);
            tip.SetToolTip(_btnAdobeLaunchAe, "Inicia o Adobe After Effects detectado");
            y += S(44);

            // Row 3: Primary CTA (Install / Update Extension + Uninstall button)
            int delW = S(42);
            _btnAdobeInstallExt = new PillButton();
            _btnAdobeInstallExt.Text = "INSTALAR EXTENSÃO (.ZXP / .ZIP)";
            _btnAdobeInstallExt.ButtonStyle = PillButtonStyle.Accent;
            _btnAdobeInstallExt.UseDisplayFont = true;
            _btnAdobeInstallExt.Location = new Point(0, y);
            _btnAdobeInstallExt.Size = new Size(contentW - delW - gap, S(42));
            _btnAdobeInstallExt.Click += delegate { InstallAdobeExtensionFromPackage(); };
            _panelAdobe.Controls.Add(_btnAdobeInstallExt);
            tip.SetToolTip(_btnAdobeInstallExt, "Selecionar pacote .zxp ou .zip da extensão para instalar direto na pasta CEP do After Effects");

            _btnAdobeUninstallExt = new IconButton(IconKind.Trash, "Desinstalar extensão");
            _btnAdobeUninstallExt.Location = new Point(_btnAdobeInstallExt.Right + gap, y);
            _btnAdobeUninstallExt.Size = new Size(delW, S(42));
            _btnAdobeUninstallExt.Click += delegate { UninstallAdobeExtension(); };
            _panelAdobe.Controls.Add(_btnAdobeUninstallExt);
            tip.SetToolTip(_btnAdobeUninstallExt, "Remover a extensão instalada da pasta CEP do After Effects");

            _panelAdobe.Height = y + S(44);
            _mainCard.Controls.Add(_panelAdobe);

            RefreshAdobeHostUi();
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
                    ? ("● " + verLabel + " aberto")
                    : ("● " + verLabel + " detectado");
                _lblAdobeHostStatus.ForeColor = running ? BrandTheme.Success : BrandTheme.Foreground;
            }
            else
            {
                _lblAdobeHostStatus.Text = "○ After Effects não encontrado — clique em Localizar";
                _lblAdobeHostStatus.ForeColor = BrandTheme.MutedForeground;
            }

            if (_btnAdobeLaunchAe != null) _btnAdobeLaunchAe.Enabled = !string.IsNullOrEmpty(_detectedAfterEffectsPath);

            string extDir = GetInstalledExtensionDir();
            bool installed = Directory.Exists(extDir) && File.Exists(Path.Combine(extDir, "CSXS", "manifest.xml"));
            if (_lblAdobeExtStatus != null)
            {
                _lblAdobeExtStatus.Text = installed
                    ? ("● Extensão instalada em CEP (" + AdobeExtensionFolderId + ")")
                    : "○ Extensão não instalada — pronta para receber pacote .zxp / .zip";
                _lblAdobeExtStatus.ForeColor = installed ? BrandTheme.Success : BrandTheme.Foreground;
            }
            if (_btnAdobeInstallExt != null)
            {
                _btnAdobeInstallExt.Text = installed ? "ATUALIZAR EXTENSÃO (.ZXP / .ZIP)" : "INSTALAR EXTENSÃO (.ZXP / .ZIP)";
            }
            if (_btnAdobeUninstallExt != null) _btnAdobeUninstallExt.Enabled = installed;

            bool cepReady = IsAdobeCepDebugEnabled();
            if (_lblAdobeCepStatus != null)
            {
                _lblAdobeCepStatus.Text = cepReady
                    ? "● Modo desenvolvedor CEP ativo (PlayerDebugMode = 1)"
                    : "○ Modo desenvolvedor CEP desativado — clique em 'Liberar modo CEP' antes de usar";
                _lblAdobeCepStatus.ForeColor = cepReady ? BrandTheme.Success : BrandTheme.MutedForeground;
            }
            if (_btnAdobeEnableCep != null)
            {
                _btnAdobeEnableCep.Text = cepReady ? "Modo CEP ativo" : "Liberar modo CEP";
                _btnAdobeEnableCep.Enabled = !cepReady && !_isBusy;
            }
        }

        private static bool IsAdobeCepDebugEnabled()
        {
            try
            {
                string[] keys = new string[] { @"Software\Adobe\CSXS.12", @"Software\Adobe\CSXS.11", @"Software\Adobe\CSXS.10" };
                for (int i = 0; i < keys.Length; i++)
                {
                    using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(keys[i], false))
                    {
                        if (rk != null && string.Equals(Convert.ToString(rk.GetValue("PlayerDebugMode")), "1", StringComparison.Ordinal))
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private void EnableAdobeCepDebugMode()
        {
            try
            {
                string[] versions = new string[] { "9", "10", "11", "12" };
                for (int i = 0; i < versions.Length; i++)
                {
                    using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(@"Software\Adobe\CSXS." + versions[i]))
                    {
                        if (rk != null) rk.SetValue("PlayerDebugMode", "1", RegistryValueKind.String);
                    }
                }
                RefreshAdobeHostUi();
                SetStatus("Modo CEP liberado (PlayerDebugMode=1). Reinicie o After Effects se estiver aberto.", false);
            }
            catch (Exception ex)
            {
                SetStatus("Não foi possível liberar o modo CEP: " + ex.Message, true);
            }
        }

        private void OpenAdobeCepFolder()
        {
            try
            {
                string dir = GetAdobeCepExtensionsDir();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                OpenExplorerDir(dir);
            }
            catch (Exception ex) { SetStatus("Erro ao abrir pasta CEP: " + ex.Message, true); }
        }

        private void LaunchDetectedAfterEffects()
        {
            if (string.IsNullOrEmpty(_detectedAfterEffectsPath) || !File.Exists(_detectedAfterEffectsPath))
            {
                SetStatus("After Effects não encontrado. Clique em Localizar.", true);
                return;
            }
            try
            {
                Process.Start(_detectedAfterEffectsPath);
                SetStatus("Abrindo Adobe After Effects...", false);
            }
            catch (Exception ex) { SetStatus("Erro ao abrir After Effects: " + ex.Message, true); }
        }

        private void InstallAdobeExtensionFromPackage()
        {
            if (_isBusy) return;
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Selecionar pacote da extensão (.zxp ou .zip)";
                ofd.Filter = "Extensão Adobe (*.zxp;*.zip)|*.zxp;*.zip|Todos os arquivos (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK || !File.Exists(ofd.FileName)) return;

                string pkgPath = ofd.FileName;
                string extDir = GetInstalledExtensionDir();
                try
                {
                    string cepRoot = GetAdobeCepExtensionsDir();
                    if (!Directory.Exists(cepRoot)) Directory.CreateDirectory(cepRoot);
                    if (Directory.Exists(extDir)) Directory.Delete(extDir, true);
                    Directory.CreateDirectory(extDir);

                    ZipFile.ExtractToDirectory(pkgPath, extDir);

                    // Flatten single nested root folder if package was zipped inside a subfolder
                    if (!File.Exists(Path.Combine(extDir, "CSXS", "manifest.xml")))
                    {
                        string[] subDirs = Directory.GetDirectories(extDir);
                        if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], "CSXS", "manifest.xml")))
                        {
                            string nested = subDirs[0];
                            foreach (string f in Directory.GetFiles(nested)) File.Move(f, Path.Combine(extDir, Path.GetFileName(f)));
                            foreach (string d in Directory.GetDirectories(nested)) Directory.Move(d, Path.Combine(extDir, Path.GetFileName(d)));
                            Directory.Delete(nested, true);
                        }
                    }

                    if (!IsAdobeCepDebugEnabled()) EnableAdobeCepDebugMode();
                    RefreshAdobeHostUi();
                    AppendLog("✓ Extensão instalada em: " + extDir);
                    SetStatus("Extensão instalada! Abra o After Effects → Janela → Extensões.", false);
                }
                catch (Exception ex)
                {
                    SetStatus("Erro ao instalar extensão: " + ex.Message, true);
                }
            }
        }

        private void UninstallAdobeExtension()
        {
            if (_isBusy) return;
            string extDir = GetInstalledExtensionDir();
            if (!Directory.Exists(extDir)) return;
            using (ConfirmActionForm warn = new ConfirmActionForm(
                "Desinstalar extensão Adobe",
                "REMOVER EXTENSÃO DO AFTER EFFECTS",
                "Remover a extensão instalada (" + AdobeExtensionFolderId + ")?",
                "A pasta será apagada de " + extDir + ". Você pode reinstalar depois com um pacote .zxp ou .zip.",
                "DESINSTALAR EXTENSÃO",
                "Cancelar"))
            {
                if (warn.ShowDialog(this) != DialogResult.OK) return;
            }
            try
            {
                Directory.Delete(extDir, true);
                RefreshAdobeHostUi();
                AppendLog("Extensão removida de: " + extDir);
                SetStatus("Extensão Adobe removida com sucesso.", false);
            }
            catch (Exception ex)
            {
                SetStatus("Erro ao desinstalar extensão (feche o After Effects se estiver em uso): " + ex.Message, true);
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

        private void SetAdobeBusy(bool busy)
        {
            _btnAdobeBrowse.Enabled = !busy;
            _btnAdobeDetect.Enabled = !busy;
            _btnAdobeEnableCep.Enabled = !busy && !IsAdobeCepDebugEnabled();
            _btnAdobeOpenCep.Enabled = !busy;
            _btnAdobeLaunchAe.Enabled = !busy && !string.IsNullOrEmpty(_detectedAfterEffectsPath);
            _btnAdobeInstallExt.Enabled = !busy;
            _btnAdobeUninstallExt.Enabled = !busy && File.Exists(Path.Combine(GetInstalledExtensionDir(), "CSXS", "manifest.xml"));
        }
    }
}
