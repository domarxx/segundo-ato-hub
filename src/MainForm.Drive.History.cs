using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private static string GetDriveHistoryPath()
        {
            return Path.Combine(ToolManager.AppDataDir, "drive_recent.txt");
        }

        private void LoadDriveHistory()
        {
            _driveRecentLinks.Clear();
            _driveLastPairSrcLabel = "";
            _driveLastPairSrc = "";
            _driveLastPairDstLabel = "";
            _driveLastPairDst = "";
            try
            {
                string path = GetDriveHistoryPath();
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length >= 5 && parts[0] == "#PAIR")
                    {
                        _driveLastPairSrcLabel = parts[1];
                        _driveLastPairSrc = parts[2];
                        _driveLastPairDstLabel = parts[3];
                        _driveLastPairDst = parts[4];
                    }
                    else if (parts.Length >= 3 && !string.IsNullOrWhiteSpace(parts[2]))
                    {
                        RecentDriveEntry e = new RecentDriveEntry();
                        e.Label = parts[0];
                        e.Cloud = parts[1];
                        e.Url = parts[2];
                        _driveRecentLinks.Add(e);
                    }
                }
            }
            catch { }
        }

        private void SaveDriveHistory()
        {
            try
            {
                if (!Directory.Exists(ToolManager.AppDataDir)) Directory.CreateDirectory(ToolManager.AppDataDir);
                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(_driveLastPairSrc) && !string.IsNullOrWhiteSpace(_driveLastPairDst))
                {
                    sb.AppendLine("#PAIR\t" + CleanTab(_driveLastPairSrcLabel) + "\t" + CleanTab(_driveLastPairSrc)
                        + "\t" + CleanTab(_driveLastPairDstLabel) + "\t" + CleanTab(_driveLastPairDst));
                }
                int limit = Math.Min(12, _driveRecentLinks.Count);
                for (int i = 0; i < limit; i++)
                {
                    RecentDriveEntry e = _driveRecentLinks[i];
                    sb.AppendLine(CleanTab(e.Label) + "\t" + CleanTab(e.Cloud) + "\t" + CleanTab(e.Url));
                }
                File.WriteAllText(GetDriveHistoryPath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string CleanTab(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private void AddOrPromoteRecentDriveLink(CloudProvider provider, string url, string label)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            string cleanUrl = url.Trim();
            string cleanLabel = string.IsNullOrWhiteSpace(label) ? cleanUrl : label.Trim();
            string cloudTag = ToolManager.GetCloudShortName(provider);

            for (int i = _driveRecentLinks.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_driveRecentLinks[i].Url, cleanUrl, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(label) && !string.IsNullOrWhiteSpace(_driveRecentLinks[i].Label))
                    {
                        cleanLabel = _driveRecentLinks[i].Label;
                    }
                    _driveRecentLinks.RemoveAt(i);
                }
            }

            RecentDriveEntry entry = new RecentDriveEntry();
            entry.Label = cleanLabel;
            entry.Cloud = cloudTag;
            entry.Url = cleanUrl;
            _driveRecentLinks.Insert(0, entry);
            if (_driveRecentLinks.Count > 12) _driveRecentLinks.RemoveRange(12, _driveRecentLinks.Count - 12);
        }

        private void RecordDriveHistory(bool srcIsCloud, CloudProvider srcProv, string srcRaw, string srcLabel,
            bool dstIsCloud, CloudProvider dstProv, string dstRaw, string dstLabel)
        {
            if (dstIsCloud) AddOrPromoteRecentDriveLink(dstProv, dstRaw, dstLabel);
            if (srcIsCloud) AddOrPromoteRecentDriveLink(srcProv, srcRaw, srcLabel);
            _driveLastPairSrcLabel = string.IsNullOrWhiteSpace(srcLabel) ? ShortenForMenu(srcRaw, 22) : ShortenForMenu(srcLabel, 22);
            _driveLastPairSrc = srcRaw;
            _driveLastPairDstLabel = string.IsNullOrWhiteSpace(dstLabel) ? ShortenForMenu(dstRaw, 22) : ShortenForMenu(dstLabel, 22);
            _driveLastPairDst = dstRaw;
            SaveDriveHistory();
        }

        private void UpdateRecentDriveLabel(string url, string resolvedName)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(resolvedName)) return;
            bool changed = false;
            for (int i = 0; i < _driveRecentLinks.Count; i++)
            {
                if (string.Equals(_driveRecentLinks[i].Url, url, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(_driveRecentLinks[i].Label, resolvedName, StringComparison.Ordinal))
                {
                    _driveRecentLinks[i].Label = resolvedName;
                    changed = true;
                }
            }
            if (string.Equals(_driveLastPairSrc, url, StringComparison.OrdinalIgnoreCase))
            {
                _driveLastPairSrcLabel = ShortenForMenu(resolvedName, 22);
                changed = true;
            }
            if (string.Equals(_driveLastPairDst, url, StringComparison.OrdinalIgnoreCase))
            {
                _driveLastPairDstLabel = ShortenForMenu(resolvedName, 22);
                changed = true;
            }
            if (changed) SaveDriveHistory();
        }

        private static string ShortenForMenu(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text.Trim();
            return t.Length > maxLen ? (t.Substring(0, maxLen - 3) + "...") : t;
        }

        private void ShowDriveHistoryMenu(Control anchor, bool forOrigin)
        {
            if (_isBusy) return;
            if (_driveHistoryMenu == null)
            {
                _driveHistoryMenu = new ContextMenuStrip();
                _driveHistoryMenu.Renderer = new DarkMenuRenderer();
                _driveHistoryMenu.ShowImageMargin = false;
                _driveHistoryMenu.Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
                _driveHistoryMenu.BackColor = Color.FromArgb(18, 18, 24);
                _driveHistoryMenu.ForeColor = BrandTheme.Foreground;
            }
            else
            {
                _driveHistoryMenu.Close();
                _driveHistoryMenu.Items.Clear();
            }
            ContextMenuStrip menu = _driveHistoryMenu;

            bool hasPair = !string.IsNullOrWhiteSpace(_driveLastPairSrc) && !string.IsNullOrWhiteSpace(_driveLastPairDst);
            if (hasPair)
            {
                string pairTitle = "↻ Restaurar último par: " + ShortenForMenu(_driveLastPairSrcLabel, 20) + " → " + ShortenForMenu(_driveLastPairDstLabel, 20);
                ToolStripMenuItem pairItem = new ToolStripMenuItem(pairTitle);
                pairItem.Tag = "pair";
                pairItem.ToolTipText = "Origem: " + _driveLastPairSrc + "\nDestino: " + _driveLastPairDst;
                pairItem.Click += delegate
                {
                    _txtDriveUrl.Text = _driveLastPairSrc;
                    _txtDriveFolder.Text = _driveLastPairDst;
                };
                menu.Items.Add(pairItem);
                if (_driveRecentLinks.Count > 0) menu.Items.Add(new ToolStripSeparator());
            }

            if (_driveRecentLinks.Count == 0 && !hasPair)
            {
                ToolStripMenuItem empty = new ToolStripMenuItem("Nenhum link recente salvo ainda");
                empty.Enabled = false;
                menu.Items.Add(empty);
            }
            else
            {
                for (int i = 0; i < _driveRecentLinks.Count; i++)
                {
                    RecentDriveEntry itemEntry = _driveRecentLinks[i];
                    string text = string.Format("{0} · {1}", itemEntry.Cloud, ShortenForMenu(itemEntry.Label, 38));
                    ToolStripMenuItem mi = new ToolStripMenuItem(text);
                    mi.ToolTipText = itemEntry.Url;
                    string capturedUrl = itemEntry.Url;
                    mi.Click += delegate
                    {
                        if (forOrigin)
                        {
                            _txtDriveUrl.Text = capturedUrl;
                            _txtDriveUrl.Inner.SelectionStart = _txtDriveUrl.Text.Length;
                        }
                        else
                        {
                            _txtDriveFolder.Text = capturedUrl;
                            _txtDriveFolder.Inner.SelectionStart = _txtDriveFolder.Text.Length;
                        }
                    };
                    menu.Items.Add(mi);
                }

                menu.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem clearItem = new ToolStripMenuItem("Limpar histórico de links");
                clearItem.Tag = "danger";
                clearItem.Click += delegate
                {
                    _driveRecentLinks.Clear();
                    _driveLastPairSrcLabel = "";
                    _driveLastPairSrc = "";
                    _driveLastPairDstLabel = "";
                    _driveLastPairDst = "";
                    SaveDriveHistory();
                    SetStatus("Histórico de links recentes limpo.", false);
                };
                menu.Items.Add(clearItem);
            }

            menu.Show(anchor, new Point(anchor.Width - menu.PreferredSize.Width, anchor.Height + S(4)));
        }
    }
}
