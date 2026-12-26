using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private enum DevMode { Ports, Inspector, Cleaner }

        private GlassPanel _panelDev;
        private ChipButton _chipDevPorts;
        private ChipButton _chipDevInspector;
        private ChipButton _chipDevCleaner;
        private DevMode _devMode = DevMode.Ports;

        // Ports panel
        private Panel _panelDevPorts;
        private ListBox _lstDevPorts;
        private PillButton _btnDevRefreshPorts;
        private PillButton _btnDevKillPort;

        // Inspector panel
        private Panel _panelDevInspector;
        private ChipButton _chipInspJson;
        private ChipButton _chipInspJwt;
        private ChipButton _chipInspB64;
        private ChipButton _chipInspHash;
        private string _inspTool = "json"; // json | jwt | b64 | hash
        private TextBox _txtDevInspIn;
        private TextBox _txtDevInspOut;
        private PillButton _btnDevInspRun1;
        private PillButton _btnDevInspRun2;
        private IconButton _btnDevInspFile;

        // Cleaner panel
        private Panel _panelDevCleaner;
        private StyledTextBox _txtDevCleanRoot;
        private IconButton _btnDevCleanBrowse;
        private ListBox _lstDevCleanItems;
        private CrispLabel _lblDevCleanSummary;
        private PillButton _btnDevCleanScan;
        private PillButton _btnDevCleanDelete;
        private readonly List<DevFolderEntry> _devCleanEntries = new List<DevFolderEntry>();

        private class DevPortEntry
        {
            public int Port;
            public int Pid;
            public string ProcessName;
            public string Endpoint;
            public bool IsCommonDev;
            public override string ToString()
            {
                string tag = IsCommonDev ? "★ " : "  ";
                return string.Format("{0}:{1,-6}  {2,-24}  PID {3}  ({4})", tag, Port, ProcessName, Pid, Endpoint);
            }
        }

        private class DevFolderEntry
        {
            public string FullPath;
            public string RelativeLabel;
            public long SizeBytes;
            public override string ToString()
            {
                return string.Format("{0,-10}  {1}", ToolManager.FormatBytesReadable(SizeBytes), RelativeLabel);
            }
        }

        private void BuildDevTab(int cardPad, int contentW, int gap, ToolTip tip)
        {
            _panelDev = new GlassPanel();
            _panelDev.Location = new Point(cardPad, cardPad);
            _panelDev.Width = contentW;
            _panelDev.Visible = false;

            int y = 0;
            int chipGap = S(6);
            int w3 = (contentW - (chipGap * 2)) / 3;

            _chipDevPorts = new ChipButton("Portas (localhost)");
            _chipDevPorts.Location = new Point(0, y);
            _chipDevPorts.Size = new Size(w3, S(30));
            _chipDevPorts.IsActive = true;
            _chipDevPorts.Click += delegate { SelectDevMode(DevMode.Ports); };
            _panelDev.Controls.Add(_chipDevPorts);
            tip.SetToolTip(_chipDevPorts, "Listar portas TCP locais (3000, 5173, 8080, etc.) e liberar processo em 1 clique");

            _chipDevInspector = new ChipButton("Inspetor Offline");
            _chipDevInspector.Location = new Point(w3 + chipGap, y);
            _chipDevInspector.Size = new Size(w3, S(30));
            _chipDevInspector.Click += delegate { SelectDevMode(DevMode.Inspector); };
            _panelDev.Controls.Add(_chipDevInspector);
            tip.SetToolTip(_chipDevInspector, "JSON, JWT, Base64, UUID e SHA-256/MD5 100% locais sem enviar nada para a nuvem");

            _chipDevCleaner = new ChipButton("Limpeza Dev");
            _chipDevCleaner.Location = new Point((w3 + chipGap) * 2, y);
            _chipDevCleaner.Size = new Size(contentW - ((w3 + chipGap) * 2), S(30));
            _chipDevCleaner.Click += delegate { SelectDevMode(DevMode.Cleaner); };
            _panelDev.Controls.Add(_chipDevCleaner);
            tip.SetToolTip(_chipDevCleaner, "Escanear node_modules, .next, dist, .venv e bin/obj para liberar espaço em disco");
            y += S(38);

            // 1. Ports sub-panel
            _panelDevPorts = new Panel();
            _panelDevPorts.BackColor = Color.Transparent;
            _panelDevPorts.Location = new Point(0, y);
            _panelDevPorts.Size = new Size(contentW, S(254));

            _panelDevPorts.Controls.Add(CreateSectionLabel("PORTAS LOCAIS EM ESCUTA (★ = PORTAS COMUNS DE DEV)", 0, 0, contentW));
            _lstDevPorts = new ListBox();
            _lstDevPorts.BackColor = Color.FromArgb(14, 14, 18);
            _lstDevPorts.ForeColor = BrandTheme.Foreground;
            _lstDevPorts.BorderStyle = BorderStyle.FixedSingle;
            _lstDevPorts.Font = new Font("Consolas", 8.8f, FontStyle.Regular);
            _lstDevPorts.Location = new Point(0, S(20));
            _lstDevPorts.Size = new Size(contentW, S(182));
            _panelDevPorts.Controls.Add(_lstDevPorts);

            int halfBtn = (contentW - gap) / 2;
            _btnDevRefreshPorts = new PillButton();
            _btnDevRefreshPorts.Text = "ATUALIZAR PORTAS";
            _btnDevRefreshPorts.ButtonStyle = PillButtonStyle.Secondary;
            _btnDevRefreshPorts.Location = new Point(0, S(210));
            _btnDevRefreshPorts.Size = new Size(halfBtn, S(40));
            _btnDevRefreshPorts.Click += delegate { RefreshDevPortsAsync(); };
            _panelDevPorts.Controls.Add(_btnDevRefreshPorts);

            _btnDevKillPort = new PillButton();
            _btnDevKillPort.Text = "ENCERRAR PROCESSO";
            _btnDevKillPort.ButtonStyle = PillButtonStyle.OutlineDanger;
            _btnDevKillPort.UseDisplayFont = true;
            _btnDevKillPort.Location = new Point(halfBtn + gap, S(210));
            _btnDevKillPort.Size = new Size(contentW - halfBtn - gap, S(40));
            _btnDevKillPort.Click += delegate { KillSelectedDevPort(); };
            _panelDevPorts.Controls.Add(_btnDevKillPort);
            _panelDev.Controls.Add(_panelDevPorts);

            // 2. Offline Inspector sub-panel
            _panelDevInspector = new Panel();
            _panelDevInspector.BackColor = Color.Transparent;
            _panelDevInspector.Location = new Point(0, y);
            _panelDevInspector.Size = new Size(contentW, S(254));
            _panelDevInspector.Visible = false;

            int iw4 = (contentW - (chipGap * 3)) / 4;
            _chipInspJson = new ChipButton("JSON");
            _chipInspJson.Location = new Point(0, 0);
            _chipInspJson.Size = new Size(iw4, S(26));
            _chipInspJson.IsActive = true;
            _chipInspJson.Click += delegate { SelectInspectorTool("json"); };
            _panelDevInspector.Controls.Add(_chipInspJson);

            _chipInspJwt = new ChipButton("JWT");
            _chipInspJwt.Location = new Point(iw4 + chipGap, 0);
            _chipInspJwt.Size = new Size(iw4, S(26));
            _chipInspJwt.Click += delegate { SelectInspectorTool("jwt"); };
            _panelDevInspector.Controls.Add(_chipInspJwt);

            _chipInspB64 = new ChipButton("Base64");
            _chipInspB64.Location = new Point((iw4 + chipGap) * 2, 0);
            _chipInspB64.Size = new Size(iw4, S(26));
            _chipInspB64.Click += delegate { SelectInspectorTool("b64"); };
            _panelDevInspector.Controls.Add(_chipInspB64);

            _chipInspHash = new ChipButton("UUID · Hash");
            _chipInspHash.Location = new Point((iw4 + chipGap) * 3, 0);
            _chipInspHash.Size = new Size(contentW - ((iw4 + chipGap) * 3), S(26));
            _chipInspHash.Click += delegate { SelectInspectorTool("hash"); };
            _panelDevInspector.Controls.Add(_chipInspHash);

            int boxW = (contentW - gap) / 2;
            _panelDevInspector.Controls.Add(CreateSectionLabel("ENTRADA", 0, S(36), boxW));
            _panelDevInspector.Controls.Add(CreateSectionLabel("RESULTADO", boxW + gap, S(36), boxW));
            _txtDevInspIn = new TextBox();
            _txtDevInspIn.AccessibleName = "Entrada";
            _txtDevInspIn.Multiline = true;
            _txtDevInspIn.ScrollBars = ScrollBars.Vertical;
            _txtDevInspIn.BackColor = Color.FromArgb(14, 14, 18);
            _txtDevInspIn.ForeColor = BrandTheme.Foreground;
            _txtDevInspIn.BorderStyle = BorderStyle.FixedSingle;
            _txtDevInspIn.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            _txtDevInspIn.Location = new Point(0, S(56));
            _txtDevInspIn.Size = new Size(boxW, S(148));
            _panelDevInspector.Controls.Add(_txtDevInspIn);

            _txtDevInspOut = new TextBox();
            _txtDevInspOut.AccessibleName = "Resultado";
            _txtDevInspOut.Multiline = true;
            _txtDevInspOut.ReadOnly = true;
            _txtDevInspOut.ScrollBars = ScrollBars.Vertical;
            _txtDevInspOut.BackColor = Color.FromArgb(11, 11, 15);
            _txtDevInspOut.ForeColor = Color.FromArgb(215, 225, 235);
            _txtDevInspOut.BorderStyle = BorderStyle.FixedSingle;
            _txtDevInspOut.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            _txtDevInspOut.Location = new Point(boxW + gap, S(56));
            _txtDevInspOut.Size = new Size(contentW - boxW - gap, S(148));
            _panelDevInspector.Controls.Add(_txtDevInspOut);

            int iconW = S(38);
            int runBtnW = (contentW - iconW - (gap * 2)) / 2;
            _btnDevInspRun1 = new PillButton();
            _btnDevInspRun1.ButtonStyle = PillButtonStyle.Accent;
            _btnDevInspRun1.Location = new Point(0, S(212));
            _btnDevInspRun1.Size = new Size(runBtnW, S(38));
            _btnDevInspRun1.Click += delegate { RunInspectorAction(1); };
            _panelDevInspector.Controls.Add(_btnDevInspRun1);

            _btnDevInspRun2 = new PillButton();
            _btnDevInspRun2.ButtonStyle = PillButtonStyle.Secondary;
            _btnDevInspRun2.Location = new Point(runBtnW + gap, S(212));
            _btnDevInspRun2.Size = new Size(runBtnW, S(38));
            _btnDevInspRun2.Click += delegate { RunInspectorAction(2); };
            _panelDevInspector.Controls.Add(_btnDevInspRun2);

            _btnDevInspFile = new IconButton(IconKind.FilePick, "Carregar arquivo para Base64 ou SHA-256/MD5");
            _btnDevInspFile.Location = new Point(contentW - iconW, S(212));
            _btnDevInspFile.Size = new Size(iconW, S(38));
            _btnDevInspFile.Click += delegate { PickInspectorFile(); };
            _panelDevInspector.Controls.Add(_btnDevInspFile);
            _panelDev.Controls.Add(_panelDevInspector);

            // 3. Dev Cleaner sub-panel
            _panelDevCleaner = new Panel();
            _panelDevCleaner.BackColor = Color.Transparent;
            _panelDevCleaner.Location = new Point(0, y);
            _panelDevCleaner.Size = new Size(contentW, S(254));
            _panelDevCleaner.Visible = false;

            _lblDevCleanSummary = CreateSectionLabel("PASTA RAIZ DE PROJETOS (node_modules · .next · .venv · dist · bin/obj)", 0, 0, contentW);
            _panelDevCleaner.Controls.Add(_lblDevCleanSummary);

            int folderW = contentW - S(34) - gap;
            _txtDevCleanRoot = new StyledTextBox(false);
            _txtDevCleanRoot.Placeholder = "Escolha sua pasta de projetos...";
            _txtDevCleanRoot.Location = new Point(0, S(20));
            _txtDevCleanRoot.Size = new Size(folderW, S(34));
            _panelDevCleaner.Controls.Add(_txtDevCleanRoot);

            _btnDevCleanBrowse = new IconButton(IconKind.FolderPick, "Escolher pasta raiz");
            _btnDevCleanBrowse.Location = new Point(folderW + gap, S(20));
            _btnDevCleanBrowse.Size = new Size(S(34), S(34));
            _btnDevCleanBrowse.Click += delegate
            {
                string chosen = NativeFolderDialog.SelectFolder(Handle, _txtDevCleanRoot.Text.Trim());
                if (!string.IsNullOrEmpty(chosen)) _txtDevCleanRoot.Text = chosen;
            };
            _panelDevCleaner.Controls.Add(_btnDevCleanBrowse);

            _lstDevCleanItems = new ListBox();
            _lstDevCleanItems.SelectionMode = SelectionMode.MultiExtended;
            _lstDevCleanItems.BackColor = Color.FromArgb(14, 14, 18);
            _lstDevCleanItems.ForeColor = BrandTheme.Foreground;
            _lstDevCleanItems.BorderStyle = BorderStyle.FixedSingle;
            _lstDevCleanItems.Font = new Font("Consolas", 8.6f, FontStyle.Regular);
            _lstDevCleanItems.Location = new Point(0, S(62));
            _lstDevCleanItems.Size = new Size(contentW, S(142));
            _panelDevCleaner.Controls.Add(_lstDevCleanItems);

            _btnDevCleanScan = new PillButton();
            _btnDevCleanScan.Text = "ANALISAR PASTAS";
            _btnDevCleanScan.ButtonStyle = PillButtonStyle.Secondary;
            _btnDevCleanScan.Location = new Point(0, S(212));
            _btnDevCleanScan.Size = new Size(halfBtn, S(40));
            _btnDevCleanScan.Click += delegate { ScanDevCleanFoldersAsync(); };
            _panelDevCleaner.Controls.Add(_btnDevCleanScan);

            _btnDevCleanDelete = new PillButton();
            _btnDevCleanDelete.Text = "APAGAR SELECIONADAS";
            _btnDevCleanDelete.ButtonStyle = PillButtonStyle.OutlineDanger;
            _btnDevCleanDelete.UseDisplayFont = true;
            _btnDevCleanDelete.Location = new Point(halfBtn + gap, S(212));
            _btnDevCleanDelete.Size = new Size(contentW - halfBtn - gap, S(40));
            _btnDevCleanDelete.Click += delegate { DeleteSelectedDevFoldersAsync(); };
            _panelDevCleaner.Controls.Add(_btnDevCleanDelete);
            _panelDev.Controls.Add(_panelDevCleaner);

            SelectInspectorTool("json");
            _panelDev.Height = y + S(256);
            _mainCard.Controls.Add(_panelDev);
        }

        private void SelectDevMode(DevMode mode)
        {
            _devMode = mode;
            if (_activeTab == ActiveTab.Dev) RefreshGuide();
            _chipDevPorts.IsActive = (mode == DevMode.Ports);
            _chipDevInspector.IsActive = (mode == DevMode.Inspector);
            _chipDevCleaner.IsActive = (mode == DevMode.Cleaner);
            _panelDevPorts.Visible = (mode == DevMode.Ports);
            _panelDevInspector.Visible = (mode == DevMode.Inspector);
            _panelDevCleaner.Visible = (mode == DevMode.Cleaner);
            if (mode == DevMode.Ports && _lstDevPorts.Items.Count == 0) RefreshDevPortsAsync();
        }

        private void SelectInspectorTool(string tool)
        {
            _inspTool = tool;
            _chipInspJson.IsActive = (tool == "json");
            _chipInspJwt.IsActive = (tool == "jwt");
            _chipInspB64.IsActive = (tool == "b64");
            _chipInspHash.IsActive = (tool == "hash");

            if (tool == "json")
            {
                _btnDevInspRun1.Text = "FORMATAR JSON";
                _btnDevInspRun2.Text = "MINIFICAR JSON";
            }
            else if (tool == "jwt")
            {
                _btnDevInspRun1.Text = "DECODIFICAR JWT";
                _btnDevInspRun2.Text = "COPIAR SAÍDA";
            }
            else if (tool == "b64")
            {
                _btnDevInspRun1.Text = "CODIFICAR BASE64";
                _btnDevInspRun2.Text = "DECODIFICAR BASE64";
            }
            else
            {
                _btnDevInspRun1.Text = "GERAR UUID v4";
                _btnDevInspRun2.Text = "HASH DO TEXTO";
            }
        }

        private void RefreshDevPortsAsync()
        {
            SetStatus("Escaneando portas TCP locais...", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<DevPortEntry> found = new List<DevPortEntry>();
                HashSet<string> seen = new HashSet<string>();
                HashSet<int> common = new HashSet<int>(new int[] { 3000, 3001, 4200, 5000, 5173, 5174, 5432, 6379, 8000, 8080, 8787, 9000, 27017 });
                try
                {
                    ProcessStartInfo psi = CreateToolStartInfo("netstat.exe", "-ano -p TCP");
                    using (Process p = Process.Start(psi))
                    {
                        string output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(5000);
                        string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string raw in lines)
                        {
                            string line = raw.Trim();
                            if (line.IndexOf("LISTENING", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            string[] cols = Regex.Split(line, @"\s+");
                            if (cols.Length < 5) continue;
                            string local = cols[1];
                            int colon = local.LastIndexOf(':');
                            int port, pid;
                            if (colon < 0 || !int.TryParse(local.Substring(colon + 1), out port)) continue;
                            if (!int.TryParse(cols[cols.Length - 1], out pid) || pid <= 4) continue;
                            string dedup = port + ":" + pid;
                            if (!seen.Add(dedup)) continue;

                            string procName = "PID " + pid;
                            try { procName = Process.GetProcessById(pid).ProcessName; } catch { }
                            DevPortEntry entry = new DevPortEntry();
                            entry.Port = port;
                            entry.Pid = pid;
                            entry.ProcessName = procName;
                            entry.Endpoint = local;
                            entry.IsCommonDev = common.Contains(port);
                            found.Add(entry);
                        }
                    }
                }
                catch { }

                found.Sort(delegate(DevPortEntry a, DevPortEntry b)
                {
                    if (a.IsCommonDev != b.IsCommonDev) return a.IsCommonDev ? -1 : 1;
                    return a.Port.CompareTo(b.Port);
                });

                RunOnUi(delegate
                {
                    _lstDevPorts.Items.Clear();
                    foreach (DevPortEntry item in found) _lstDevPorts.Items.Add(item);
                    SetStatus(found.Count == 0
                        ? "Nenhuma porta TCP em escuta encontrada."
                        : string.Format("{0} {1}.", found.Count, found.Count == 1 ? "porta em escuta encontrada" : "portas em escuta encontradas"), false);
                });
            });
        }

        private void KillSelectedDevPort()
        {
            DevPortEntry sel = _lstDevPorts.SelectedItem as DevPortEntry;
            if (sel == null) { SetStatus("Selecione uma porta na lista primeiro.", true); return; }
            if (sel.Pid == Process.GetCurrentProcess().Id)
            {
                SetStatus("Não é possível encerrar o próprio Segundo Ato Hub.", true);
                return;
            }
            using (ConfirmActionForm warn = new ConfirmActionForm(
                "Encerrar processo",
                "ENCERRAR PROCESSO LOCAL",
                string.Format("Encerrar {0} (PID {1}) na porta :{2}?", sel.ProcessName, sel.Pid, sel.Port),
                "O processo será finalizado imediatamente com taskkill /T /F. Alterações não salvas nele podem ser perdidas.",
                "ENCERRAR PROCESSO",
                "Cancelar"))
            {
                if (warn.ShowDialog(this) != DialogResult.OK) return;
            }
            _btnDevKillPort.Enabled = false;
            SetStatus(string.Format("Liberando porta :{0} (PID {1})...", sel.Port, sel.Pid), false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill.exe", "/PID " + sel.Pid + " /T /F");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    using (Process p = Process.Start(psi)) { p.WaitForExit(3000); }
                }
                catch (Exception ex) { err = ex.Message; }

                RunOnUi(delegate
                {
                    _btnDevKillPort.Enabled = true;
                    if (err != null) SetStatus("Erro ao encerrar processo: " + err, true);
                    else
                    {
                        SetStatus(string.Format("Porta :{0} ({1} · PID {2}) liberada!", sel.Port, sel.ProcessName, sel.Pid), false);
                        RefreshDevPortsAsync();
                    }
                });
            });
        }

        private void RunInspectorAction(int btnNum)
        {
            string input = _txtDevInspIn.Text ?? "";
            try
            {
                if (_inspTool == "json")
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = int.MaxValue;
                    object obj = ser.DeserializeObject(input);
                    if (btnNum == 1) _txtDevInspOut.Text = PrettyFormatJson(input);
                    else _txtDevInspOut.Text = ser.Serialize(obj);
                    SetStatus("JSON válido!", false);
                }
                else if (_inspTool == "jwt")
                {
                    if (btnNum == 2)
                    {
                        if (!string.IsNullOrEmpty(_txtDevInspOut.Text)) Clipboard.SetText(_txtDevInspOut.Text);
                        SetStatus("Payload JWT copiado!", false);
                        return;
                    }
                    string[] parts = input.Trim().Split('.');
                    if (parts.Length < 2) { SetStatus("JWT inválido (esperado header.payload.signature).", true); return; }
                    string hdr = Encoding.UTF8.GetString(DecodeBase64Url(parts[0]));
                    string pay = Encoding.UTF8.GetString(DecodeBase64Url(parts[1]));
                    _txtDevInspOut.Text = "=== HEADER ===\r\n" + PrettyFormatJson(hdr) + "\r\n\r\n=== PAYLOAD ===\r\n" + PrettyFormatJson(pay);
                    SetStatus("JWT decodificado localmente.", false);
                }
                else if (_inspTool == "b64")
                {
                    if (btnNum == 1)
                    {
                        _txtDevInspOut.Text = Convert.ToBase64String(Encoding.UTF8.GetBytes(input));
                        SetStatus("Texto codificado em Base64.", false);
                    }
                    else
                    {
                        _txtDevInspOut.Text = Encoding.UTF8.GetString(Convert.FromBase64String(input.Trim()));
                        SetStatus("Base64 decodificado.", false);
                    }
                }
                else
                {
                    if (btnNum == 1)
                    {
                        string guid = Guid.NewGuid().ToString();
                        _txtDevInspOut.Text = guid + "\r\n" + guid.ToUpperInvariant() + "\r\n" + guid.Replace("-", "");
                        SetStatus("UUID v4 gerado.", false);
                    }
                    else
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(input);
                        _txtDevInspOut.Text = "SHA-256: " + ComputeHexHash(SHA256.Create(), bytes) +
                            "\r\nMD5:     " + ComputeHexHash(MD5.Create(), bytes);
                        SetStatus("Hash calculado.", false);
                    }
                }
            }
            catch (Exception ex)
            {
                _txtDevInspOut.Text = "Erro: " + ex.Message;
                SetStatus("Entrada inválida para esta operação.", true);
            }
        }

        private void PickInspectorFile()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Escolher arquivo para Base64 ou Checksum SHA-256/MD5";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                string path = ofd.FileName;
                long len = 0;
                try { len = new FileInfo(path).Length; } catch { }

                if (_inspTool == "b64")
                {
                    if (len > 10 * 1024 * 1024)
                    {
                        SetStatus("Base64 limitado a arquivos de até 10 MB para não travar a interface.", true);
                        return;
                    }
                    byte[] raw = File.ReadAllBytes(path);
                    string ext = (Path.GetExtension(path) ?? "").TrimStart('.').ToLowerInvariant();
                    string b64 = Convert.ToBase64String(raw);
                    if (ToolManager.IsImageFile(path))
                        _txtDevInspOut.Text = "data:image/" + (ext == "jpg" ? "jpeg" : ext) + ";base64," + b64;
                    else
                        _txtDevInspOut.Text = b64;
                    SetStatus("Arquivo convertido para Base64.", false);
                }
                else
                {
                    SelectInspectorTool("hash");
                    _txtDevInspOut.Text = "Calculando SHA-256 e MD5 de " + Path.GetFileName(path) + "...";
                    SetStatus("Calculando checksum do arquivo...", false);
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            string sha = ComputeFileHexHash(SHA256.Create(), path);
                            string md5 = ComputeFileHexHash(MD5.Create(), path);
                            RunOnUi(delegate
                            {
                                _txtDevInspOut.Text = "Arquivo: " + Path.GetFileName(path) +
                                    "\r\nTamanho: " + ToolManager.FormatBytesReadable(len) +
                                    "\r\nSHA-256: " + sha +
                                    "\r\nMD5:     " + md5;
                                SetStatus("Checksum SHA-256/MD5 calculado!", false);
                            });
                        }
                        catch (Exception ex)
                        {
                            RunOnUi(delegate
                            {
                                _txtDevInspOut.Text = "Erro: " + ex.Message;
                                SetStatus("Erro ao ler arquivo.", true);
                            });
                        }
                    });
                }
            }
        }

        private void ScanDevCleanFoldersAsync()
        {
            string root = _txtDevCleanRoot.Text.Trim();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                SetStatus("Escolha uma pasta raiz válida primeiro.", true);
                return;
            }
            string fullRoot = Path.GetFullPath(root).TrimEnd('\\', '/');
            if (fullRoot.Length <= 3)
            {
                SetStatus("Escolha uma pasta específica de projetos (não a raiz do disco).", true);
                return;
            }
            SetStatus("Escaneando pastas pesadas (node_modules, .next, .venv, dist, bin/obj)...", false);
            _btnDevCleanScan.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                HashSet<string> targets = new HashSet<string>(new string[] { "node_modules", ".next", "dist", ".venv", "venv", "bin", "obj", "target" }, StringComparer.OrdinalIgnoreCase);
                List<DevFolderEntry> found = new List<DevFolderEntry>();
                long total = 0;
                ScanDevDirRecursive(root, root, targets, found, 0);
                found.Sort(delegate(DevFolderEntry a, DevFolderEntry b) { return b.SizeBytes.CompareTo(a.SizeBytes); });
                for (int i = 0; i < found.Count; i++) total += found[i].SizeBytes;

                RunOnUi(delegate
                {
                    _btnDevCleanScan.Enabled = true;
                    _devCleanEntries.Clear();
                    _devCleanEntries.AddRange(found);
                    _lstDevCleanItems.Items.Clear();
                    foreach (DevFolderEntry e in found) _lstDevCleanItems.Items.Add(e);
                    if (found.Count == 0)
                    {
                        _lblDevCleanSummary.Text = "NENHUMA PASTA DE CACHE/BUILD ENCONTRADA";
                        SetStatus("Nenhuma pasta recuperável encontrada nesse diretório.", false);
                    }
                    else
                    {
                        _lblDevCleanSummary.Text = string.Format("{0} {1} · TOTAL {2}",
                            found.Count, found.Count == 1 ? "PASTA ENCONTRADA" : "PASTAS ENCONTRADAS", ToolManager.FormatBytesReadable(total));
                        SetStatus("Varredura concluída: " + ToolManager.FormatBytesReadable(total) + " recuperáveis.", false);
                    }
                });
            });
        }

        private static void ScanDevDirRecursive(string root, string dir, HashSet<string> targets, List<DevFolderEntry> results, int depth)
        {
            if (depth > 5) return;
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (targets.Contains(name))
                    {
                        long sz = ToolManager.GetDirectorySizeBytes(sub);
                        DevFolderEntry e = new DevFolderEntry();
                        e.FullPath = sub;
                        e.RelativeLabel = sub.Length > root.Length ? sub.Substring(root.Length).TrimStart('\\', '/') : sub;
                        e.SizeBytes = sz;
                        results.Add(e);
                    }
                    else if (!name.StartsWith(".git", StringComparison.OrdinalIgnoreCase))
                    {
                        ScanDevDirRecursive(root, sub, targets, results, depth + 1);
                    }
                }
            }
            catch { }
        }

        private void DeleteSelectedDevFoldersAsync()
        {
            if (_lstDevCleanItems.SelectedItems.Count == 0)
            {
                SetStatus("Selecione uma ou mais pastas na lista para apagar.", true);
                return;
            }
            List<DevFolderEntry> toDel = new List<DevFolderEntry>();
            long bytes = 0;
            foreach (object obj in _lstDevCleanItems.SelectedItems)
            {
                DevFolderEntry e = obj as DevFolderEntry;
                if (e != null) { toDel.Add(e); bytes += e.SizeBytes; }
            }
            string delSummary = string.Format("Apagar permanentemente {0} {1} ({2})?",
                toDel.Count, toDel.Count == 1 ? "pasta selecionada" : "pastas selecionadas", ToolManager.FormatBytesReadable(bytes));
            using (ConfirmActionForm warn = new ConfirmActionForm(
                "Limpeza Dev",
                "APAGAR PASTAS PERMANENTEMENTE",
                delSummary,
                "As pastas serão removidas diretamente do disco, sem passar pela Lixeira.",
                "APAGAR PERMANENTEMENTE",
                "Cancelar"))
            {
                if (warn.ShowDialog(this) != DialogResult.OK) return;
            }

            _btnDevCleanDelete.Enabled = false;
            _btnDevCleanScan.Enabled = false;
            SetStatus("Removendo pastas selecionadas...", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                int removed = 0;
                foreach (DevFolderEntry e in toDel)
                {
                    try { Directory.Delete(e.FullPath, true); removed++; } catch { }
                }
                RunOnUi(delegate
                {
                    _btnDevCleanDelete.Enabled = true;
                    _btnDevCleanScan.Enabled = true;
                    SetStatus(string.Format("{0} {1}!", removed, removed == 1 ? "pasta removida" : "pastas removidas"), false);
                    ScanDevCleanFoldersAsync();
                });
            });
        }

        private static string ComputeFileHexHash(HashAlgorithm alg, string filePath)
        {
            using (alg)
            using (FileStream fs = File.OpenRead(filePath))
            {
                byte[] hash = alg.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static byte[] DecodeBase64Url(string s)
        {
            string b = s.Replace('-', '+').Replace('_', '/');
            while (b.Length % 4 != 0) b += "=";
            return Convert.FromBase64String(b);
        }

        private static string ComputeHexHash(HashAlgorithm alg, byte[] data)
        {
            using (alg)
            {
                byte[] hash = alg.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static string PrettyFormatJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            bool escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped) { sb.Append(ch); escaped = false; continue; }
                if (ch == '\\' && inQuotes) { sb.Append(ch); escaped = true; continue; }
                if (ch == '"') { sb.Append(ch); inQuotes = !inQuotes; continue; }
                if (inQuotes) { sb.Append(ch); continue; }
                if (char.IsWhiteSpace(ch)) continue;
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch).AppendLine();
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2)).Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch).AppendLine().Append(new string(' ', indent * 2));
                }
                else if (ch == ':') sb.Append(": ");
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}
