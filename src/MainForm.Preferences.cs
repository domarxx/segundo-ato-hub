using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace YtDlpSimple
{
    public partial class MainForm
    {
        private void LoadConfig()
        {
            string defaultDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            _txtFolder.Text = defaultDownloads;
            _customConvFolder = defaultDownloads;
            _lastLocalDriveFolder = defaultDownloads;
            _txtDriveFolder.Text = defaultDownloads;
            int savedWinX = int.MinValue;
            int savedWinY = int.MinValue;

            try
            {
                if (File.Exists(_configPath))
                {
                    string[] lines = File.ReadAllLines(_configPath, Encoding.UTF8);
                    foreach (string line in lines)
                    {
                        int idx = line.IndexOf('=');
                        if (idx <= 0) continue;
                        string key = line.Substring(0, idx).Trim();
                        string val = line.Substring(idx + 1).Trim();
                        if (key == "folder" && !string.IsNullOrEmpty(val))
                        {
                            _txtFolder.Text = val;
                        }
                        else if (key == "conv_folder" && !string.IsNullOrEmpty(val))
                        {
                            _customConvFolder = val;
                        }
                        else if (key == "drive_folder" && !string.IsNullOrEmpty(val))
                        {
                            _lastLocalDriveFolder = val;
                            _txtDriveFolder.Text = val;
                        }
                        else if (key == "drive_email" && !string.IsNullOrEmpty(val))
                        {
                            _connectedDriveEmail = val;
                        }
                        else if (key == "drive_cloud" && !string.IsNullOrEmpty(val))
                        {
                            _selectedCloud = ToolManager.ParseCloudKey(val);
                        }
                        else if (key == "hidden_tabs")
                        {
                            _hasCustomTabPrefs = true;
                            _hiddenTabKeys.Clear();
                            foreach (string part in val.Split(','))
                            {
                                string tk = part.Trim().ToLowerInvariant();
                                if (!string.IsNullOrEmpty(tk) && !_hiddenTabKeys.Contains(tk)) _hiddenTabKeys.Add(tk);
                            }
                        }
                        else if (key == "ae_path" && !string.IsNullOrEmpty(val))
                        {
                            _customAfterEffectsPath = val;
                        }
                        else if (key == "win_x")
                        {
                            int xVal;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out xVal)) savedWinX = xVal;
                        }
                        else if (key == "win_y")
                        {
                            int yVal;
                            if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out yVal)) savedWinY = yVal;
                        }
                        else if (key == "format")
                        {
                            for (int i = 0; i < _cmbFormat.Items.Count; i++)
                            {
                                FormatPreset p = _cmbFormat.Items[i] as FormatPreset;
                                if (p != null && !p.IsSeparator && p.Key == val) { _cmbFormat.SelectedIndex = i; break; }
                            }
                        }
                    }
                }
            }
            catch { }

            if (savedWinX != int.MinValue && savedWinY != int.MinValue && IsWindowPositionVisible(savedWinX, savedWinY))
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(savedWinX, savedWinY);
            }

            UpdateConvFolderState();
            UpdateDownloadFormatControlStates();
            LoadDriveHistory();
            SelectCloudProvider(_selectedCloud, false);
            RefreshAdobeHostUi();
            // Auto-hide Adobe tab when no supported Adobe host is detected (unless user customized tabs)
            if (!_hasCustomTabPrefs && string.IsNullOrEmpty(_detectedAfterEffectsPath) && !_hiddenTabKeys.Contains("adobe"))
            {
                _hiddenTabKeys.Add("adobe");
            }
            RebuildVisibleTabs();
        }

        private static bool IsWindowPositionVisible(int x, int y)
        {
            Rectangle headerProbe = new Rectangle(x + 20, y + 10, 120, 36);
            foreach (Screen scr in Screen.AllScreens)
            {
                if (scr.WorkingArea.IntersectsWith(headerProbe)) return true;
            }
            return false;
        }

        private void SaveConfig()
        {
            if (_isInitializing) return;
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                FormatPreset p = _cmbFormat.SelectedItem as FormatPreset;
                string fmtKey = (p != null && !p.IsSeparator) ? p.Key : "video_mp4_compat";
                if (!_sameFolderAsInput && !string.IsNullOrWhiteSpace(_txtConvFolder.Text))
                {
                    _customConvFolder = _txtConvFolder.Text.Trim();
                }
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("folder=" + _txtFolder.Text.Trim());
                sb.AppendLine("conv_folder=" + _customConvFolder);
                string localDriveToSave = (_driveToDriveMode || _drivePcToDriveMode) ? _lastLocalDriveFolder : _txtDriveFolder.Text.Trim();
                if (!string.IsNullOrEmpty(localDriveToSave)) sb.AppendLine("drive_folder=" + localDriveToSave);
                if (!string.IsNullOrEmpty(_connectedDriveEmail)) sb.AppendLine("drive_email=" + _connectedDriveEmail);
                sb.AppendLine("drive_cloud=" + ToolManager.GetCloudKey(_selectedCloud));
                if (_hasCustomTabPrefs) sb.AppendLine("hidden_tabs=" + string.Join(",", _hiddenTabKeys.ToArray()));
                if (!string.IsNullOrEmpty(_customAfterEffectsPath)) sb.AppendLine("ae_path=" + _customAfterEffectsPath);
                sb.AppendLine("format=" + fmtKey);
                if (WindowState == FormWindowState.Normal && IsWindowPositionVisible(Location.X, Location.Y))
                {
                    sb.AppendLine("win_x=" + Location.X.ToString(CultureInfo.InvariantCulture));
                    sb.AppendLine("win_y=" + Location.Y.ToString(CultureInfo.InvariantCulture));
                }
                File.WriteAllText(_configPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
