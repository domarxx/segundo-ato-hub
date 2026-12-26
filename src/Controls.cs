using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YtDlpSimple
{
    static class NativeFolderDialog
    {
        [ComImport]
        [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        [ClassInterface(ClassInterfaceType.None)]
        private class FileOpenDialogRCW { }

        [ComImport]
        [Guid("42f85136-db7e-439c-85f1-e4075d135fc8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int alignment);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        private const uint FOS_PICKFOLDERS = 0x00000020;
        private const uint FOS_FORCEFILESYSTEM = 0x00000040;
        private const uint FOS_PATHMUSTEXIST = 0x00000800;
        private const uint SIGDN_FILESYSPATH = 0x80058000;

        public static string SelectFolder(IntPtr ownerHandle, string initialPath)
        {
            IFileOpenDialog dialog = null;
            try
            {
                dialog = (IFileOpenDialog)new FileOpenDialogRCW();
                uint options;
                dialog.GetOptions(out options);
                dialog.SetOptions(options | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
                dialog.SetTitle("Escolher pasta de destino");

                if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                {
                    IShellItem folderItem;
                    Guid shellItemGuid = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                    if (SHCreateItemFromParsingName(initialPath, IntPtr.Zero, ref shellItemGuid, out folderItem) == 0 && folderItem != null)
                    {
                        dialog.SetFolder(folderItem);
                        Marshal.ReleaseComObject(folderItem);
                    }
                }

                if (dialog.Show(ownerHandle) == 0)
                {
                    IShellItem resultItem;
                    dialog.GetResult(out resultItem);
                    if (resultItem != null)
                    {
                        string path;
                        resultItem.GetDisplayName(SIGDN_FILESYSPATH, out path);
                        Marshal.ReleaseComObject(resultItem);
                        return path;
                    }
                }
                return null;
            }
            catch
            {
                using (FolderBrowserDialog fallback = new FolderBrowserDialog())
                {
                    fallback.Description = "Escolher pasta de destino";
                    if (!string.IsNullOrEmpty(initialPath) && Directory.Exists(initialPath))
                    {
                        fallback.SelectedPath = initialPath;
                    }
                    if (fallback.ShowDialog() == DialogResult.OK) return fallback.SelectedPath;
                }
                return null;
            }
            finally
            {
                if (dialog != null) Marshal.ReleaseComObject(dialog);
            }
        }
    }

    // Transparent/Glass container that composites directly over the CRM backdrop bitmap
    class GlassPanel : Panel
    {
        public bool DrawGlassCard { get; set; }
        public float CornerRadius { get; set; }

        public GlassPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            DrawGlassCard = false;
            CornerRadius = 10f;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            CrmBackdropRenderer.PaintBackdropBehind(this, e.Graphics);
            if (DrawGlassCard)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, CornerRadius))
                using (LinearGradientBrush fill = BrandTheme.CreateGlassCardBrush(rect))
                using (Pen border = new Pen(BrandTheme.BorderSubtle, 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(border, path);
                }
                // Subtle glass top highlight (inset 0 1px 0 rgba(255,255,255,0.12))
                using (Pen hi = new Pen(BrandTheme.TopHighlight, 1f))
                {
                    g.DrawLine(hi, CornerRadius, 1.5f, Width - CornerRadius, 1.5f);
                }
            }
        }
    }

    enum LabelIconKind
    {
        None,
        SourceOut,
        DestIn
    }

    // Crisp native GDI label composited over the CRM backdrop/glass card (zero ClearType RGB fringing)
    class CrispLabel : Control
    {
        public bool WordWrap { get; set; }
        public bool AlignRight { get; set; }
        public bool AlignCenter { get; set; }
        public LabelIconKind LeadingIcon { get; set; }
        public Color IconColor { get; set; }

        public CrispLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.MutedForeground;
            IconColor = BrandTheme.Accent;
            Font = BrandAssets.CreateBodyFont(8.5f, FontStyle.Regular);
            TabStop = false;
        }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            int textX = 0;
            if (LeadingIcon != LabelIconKind.None && !AlignRight)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float cy = Height / 2f;
                float ix = 1f;
                Color ic = IconColor.A > 0 ? IconColor : ForeColor;
                using (Pen p = new Pen(ic, 1.45f))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    if (LeadingIcon == LabelIconKind.SourceOut)
                    {
                        // Outgoing arrow (origin / from)
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(ix + 1f, cy + 3.5f),
                            new PointF(ix + 1f, cy - 3.5f),
                            new PointF(ix + 5.5f, cy - 3.5f)
                        });
                        g.DrawLine(p, ix + 3.5f, cy + 2.5f, ix + 9.5f, cy - 3.5f);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(ix + 6.5f, cy - 3.5f),
                            new PointF(ix + 9.5f, cy - 3.5f),
                            new PointF(ix + 9.5f, cy - 0.5f)
                        });
                    }
                    else if (LeadingIcon == LabelIconKind.DestIn)
                    {
                        // Incoming arrow into tray (destination / to)
                        float cx = ix + 5.2f;
                        g.DrawLine(p, cx, cy - 4.2f, cx, cy + 1.5f);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - 2.6f, cy - 0.8f),
                            new PointF(cx, cy + 1.8f),
                            new PointF(cx + 2.6f, cy - 0.8f)
                        });
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(ix + 1.2f, cy + 1.6f),
                            new PointF(ix + 1.2f, cy + 4.0f),
                            new PointF(ix + 9.2f, cy + 4.0f),
                            new PointF(ix + 9.2f, cy + 1.6f)
                        });
                    }
                }
                textX = 16;
            }

            TextFormatFlags alignment = AlignCenter ? TextFormatFlags.HorizontalCenter :
                (AlignRight ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextFormatFlags flags = alignment | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            if (WordWrap) flags |= TextFormatFlags.WordBreak | TextFormatFlags.Top;
            else flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 0, Math.Max(10, Width - textX), Height), ForeColor, flags);
        }
    }

    class StyledTextBox : Panel
    {
        private TextBox _inner;
        private bool _focused = false;
        private bool _hasError = false;
        private string _placeholder = "";
        private bool _multiline = false;

        public StyledTextBox() : this(false) { }

        public StyledTextBox(bool multiline)
        {
            _multiline = multiline;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;

            _inner = new TextBox();
            _inner.HandleCreated += delegate { ApplyCueBanner(); };
            _inner.BorderStyle = BorderStyle.None;
            _inner.Multiline = multiline;
            _inner.ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None;
            _inner.BackColor = BrandTheme.SurfaceSolid;
            _inner.ForeColor = BrandTheme.Foreground;
            _inner.Font = BrandAssets.CreateBodyFont(9.2f, FontStyle.Regular);
            _inner.GotFocus += delegate { _focused = true; Invalidate(); };
            _inner.LostFocus += delegate { _focused = false; Invalidate(); };
            _inner.TextChanged += delegate
            {
                if (_hasError && !string.IsNullOrWhiteSpace(_inner.Text)) _hasError = false;
                Invalidate();
            };
            Controls.Add(_inner);

            Click += delegate { _inner.Focus(); };
        }

        public bool HasError
        {
            get { return _hasError; }
            set { if (_hasError != value) { _hasError = value; Invalidate(); } }
        }

        public TextBox Inner { get { return _inner; } }

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? "";
                _inner.AccessibleDescription = _placeholder;
                ApplyCueBanner();
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        private void ApplyCueBanner()
        {
            if (!_multiline && _inner.IsHandleCreated)
            {
                try { SendMessage(_inner.Handle, EM_SETCUEBANNER, (IntPtr)1, _placeholder); } catch { }
            }
        }

        public override string Text
        {
            get { return _inner.Text; }
            set { _inner.Text = value; }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); PositionInner(); }
        protected override void OnLayout(LayoutEventArgs levent) { base.OnLayout(levent); PositionInner(); }

        private void PositionInner()
        {
            if (_inner == null) return;
            int padX = 11;
            if (_multiline)
            {
                _inner.Location = new Point(padX, 7);
                _inner.Size = new Size(Math.Max(20, Width - (padX * 2)), Math.Max(20, Height - 14));
            }
            else
            {
                int innerH = _inner.PreferredHeight;
                _inner.Location = new Point(padX, Math.Max(2, (Height - innerH) / 2));
                _inner.Width = Math.Max(20, Width - (padX * 2));
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _inner.Enabled = Enabled;
            _inner.BackColor = Enabled ? BrandTheme.SurfaceSolid : Color.FromArgb(12, 12, 17);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Enabled ? BrandTheme.SurfaceSolid : Color.FromArgb(12, 12, 17);
            Color border = _hasError ? BrandTheme.ErrorText : (_focused ? BrandTheme.Accent : BrandTheme.Border);

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, 7f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, (_focused || _hasError) ? 1.4f : 1f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }
        }
    }

    class CleanSelectBox : Control
    {
        private readonly List<object> _items = new List<object>();
        private int _selectedIndex = -1;
        private bool _hover = false;
        private bool _focused = false;
        private bool _isOpen = false;
        private DateTime _lastCloseUtc = DateTime.MinValue;
        private int _dropDownWidth = 0;

        private ToolStripDropDown _dropDown;
        private ListBox _listBox;
        private int _hoverListIndex = -1;
        private Font _sepFont;

        public event EventHandler SelectedIndexChanged;

        public CleanSelectBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.ComboBox;
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.Foreground;
            Font = BrandAssets.CreateBodyFont(8.8f, FontStyle.Regular);
            _sepFont = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);
        }

        public List<object> Items { get { return _items; } }

        public int DropDownWidth
        {
            get { return _dropDownWidth; }
            set { _dropDownWidth = value; }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = (value >= 0 && value < _items.Count) ? value : -1;
                if (_selectedIndex != clamped)
                {
                    _selectedIndex = clamped;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
                else
                {
                    Invalidate();
                }
            }
        }

        public object SelectedItem
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count) return _items[_selectedIndex];
                return null;
            }
        }

        public bool DroppedDown
        {
            get { return _isOpen; }
            set { if (value) OpenDropDown(); else CloseDropDown(); }
        }

        private static bool IsSeparatorItem(object item)
        {
            ISeparatorItem sep = item as ISeparatorItem;
            return sep != null && sep.IsSeparator;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); _focused = true; Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); _focused = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            Focus();
            if ((DateTime.UtcNow - _lastCloseUtc).TotalMilliseconds < 180) return;
            if (_isOpen) CloseDropDown();
            else OpenDropDown();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.F4)
            {
                e.Handled = true;
                OpenDropDown();
            }
            else if (e.KeyCode == Keys.Down) { e.Handled = true; StepSelection(1); }
            else if (e.KeyCode == Keys.Up) { e.Handled = true; StepSelection(-1); }
        }

        private void StepSelection(int delta)
        {
            if (_items.Count == 0) return;
            int idx = _selectedIndex;
            for (int tries = 0; tries < _items.Count; tries++)
            {
                idx += delta;
                if (idx < 0 || idx >= _items.Count) return;
                if (!IsSeparatorItem(_items[idx])) { SelectedIndex = idx; return; }
            }
        }

        private void OpenDropDown()
        {
            if (_isOpen || _items.Count == 0 || !Enabled) return;
            DisposeDropDown();

            int itemH = Math.Max(26, (int)Math.Round(Height * 0.82));
            int visibleCount = Math.Min(12, _items.Count);
            int listH = visibleCount * itemH;
            int popupW = Math.Max(Width, _dropDownWidth);

            _listBox = new ListBox();
            _listBox.BorderStyle = BorderStyle.None;
            _listBox.DrawMode = DrawMode.OwnerDrawFixed;
            _listBox.ItemHeight = itemH;
            _listBox.IntegralHeight = false;
            _listBox.BackColor = BrandTheme.SurfaceSolid;
            _listBox.ForeColor = BrandTheme.Foreground;
            _listBox.Font = Font;
            _listBox.Size = new Size(popupW - 2, listH);
            _listBox.Cursor = Cursors.Hand;

            foreach (object it in _items) _listBox.Items.Add(it);
            if (_selectedIndex >= 0 && _selectedIndex < _listBox.Items.Count) _listBox.SelectedIndex = _selectedIndex;
            _hoverListIndex = -1;

            _listBox.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _listBox.Items.Count) return;
                object item = _listBox.Items[e.Index];
                bool isSep = IsSeparatorItem(item);
                bool isCurrent = (e.Index == _selectedIndex) && !isSep;
                bool isHovered = (e.Index == _hoverListIndex) && !isSep;

                Color bg = isSep ? Color.FromArgb(10, 10, 14) : (isCurrent ? BrandTheme.Accent : (isHovered ? Color.FromArgb(32, 32, 42) : BrandTheme.SurfaceSolid));
                Color fg = isSep ? BrandTheme.Accent : BrandTheme.Foreground;

                using (SolidBrush sb = new SolidBrush(bg)) e.Graphics.FillRectangle(sb, e.Bounds);

                Font f = isSep ? _sepFont : Font;
                Rectangle tr = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, item.ToString(), f, tr, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            _listBox.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx != _hoverListIndex) { _hoverListIndex = idx; _listBox.Invalidate(); }
            };
            _listBox.MouseLeave += delegate { if (_hoverListIndex != -1) { _hoverListIndex = -1; _listBox.Invalidate(); } };
            _listBox.MouseClick += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _items.Count && !IsSeparatorItem(_items[idx]))
                {
                    SelectedIndex = idx;
                    CloseDropDown();
                }
            };
            _listBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { CloseDropDown(); Focus(); }
                else if (e.KeyCode == Keys.Enter)
                {
                    int idx = _listBox.SelectedIndex;
                    if (idx >= 0 && idx < _items.Count && !IsSeparatorItem(_items[idx]))
                    {
                        SelectedIndex = idx;
                        CloseDropDown();
                        Focus();
                    }
                }
            };

            Panel wrapper = new Panel();
            wrapper.BackColor = Color.FromArgb(52, 52, 64);
            wrapper.Padding = new Padding(1);
            wrapper.Size = new Size(popupW, listH + 2);
            _listBox.Dock = DockStyle.Fill;
            wrapper.Controls.Add(_listBox);

            ToolStripControlHost host = new ToolStripControlHost(wrapper);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = wrapper.Size;

            _dropDown = new ToolStripDropDown();
            _dropDown.Padding = Padding.Empty;
            _dropDown.Margin = Padding.Empty;
            _dropDown.AutoSize = false;
            _dropDown.Size = wrapper.Size;
            _dropDown.DropShadowEnabled = true;
            _dropDown.Items.Add(host);
            _dropDown.Closed += delegate
            {
                _isOpen = false;
                _lastCloseUtc = DateTime.UtcNow;
                Invalidate();
            };

            int offsetX = 0;
            Form parentForm = FindForm();
            if (parentForm != null)
            {
                Point screenPos = PointToScreen(new Point(0, Height + 4));
                Rectangle formRect = parentForm.Bounds;
                if (screenPos.X + popupW > formRect.Right - 10)
                {
                    offsetX = (formRect.Right - 10) - (screenPos.X + popupW);
                }
            }

            _isOpen = true;
            Invalidate();
            _dropDown.Show(this, new Point(offsetX, Height + 4));
            _listBox.Focus();
        }

        private void CloseDropDown()
        {
            if (_dropDown != null && _dropDown.Visible) _dropDown.Close();
            _isOpen = false;
            Invalidate();
        }

        private void DisposeDropDown()
        {
            if (_dropDown != null) { try { _dropDown.Dispose(); } catch { } _dropDown = null; }
            _listBox = null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = !Enabled ? Color.FromArgb(150, 12, 12, 17) : (_hover && !_isOpen ? Color.FromArgb(200, 24, 24, 34) : BrandTheme.Surface);
            bool active = (_focused || _isOpen) && Enabled;
            Color border = active ? BrandTheme.Accent : (_hover && Enabled ? Color.FromArgb(80, 255, 255, 255) : BrandTheme.Border);

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, 7f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, active ? 1.4f : 1f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }

            string displayText = SelectedItem != null ? SelectedItem.ToString() : "";
            Rectangle textRect = new Rectangle(11, 0, Math.Max(10, Width - 34), Height);
            Color textColor = Enabled ? BrandTheme.Foreground : Color.FromArgb(100, 100, 100);
            TextRenderer.DrawText(g, displayText, Font, textRect, textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            float cx = Width - 15f;
            float cy = Height / 2f;
            Color arrowColor = active ? BrandTheme.Accent : (Enabled ? BrandTheme.MutedForeground : Color.FromArgb(75, 75, 75));
            using (Pen arrowPen = new Pen(arrowColor, 1.6f))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;
                if (_isOpen)
                {
                    g.DrawLines(arrowPen, new PointF[] { new PointF(cx - 4f, cy + 2f), new PointF(cx, cy - 2.2f), new PointF(cx + 4f, cy + 2f) });
                }
                else
                {
                    g.DrawLines(arrowPen, new PointF[] { new PointF(cx - 4f, cy - 2f), new PointF(cx, cy + 2.2f), new PointF(cx + 4f, cy - 2f) });
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeDropDown();
                if (_sepFont != null) _sepFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    class CleanCheckBox : Control
    {
        private bool _checked = false;
        private bool _hover = false;
        public event EventHandler CheckedChanged;

        public CleanCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.CheckButton;
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.MutedForeground;
            Font = BrandAssets.CreateBodyFont(8.4f, FontStyle.Regular);
            Height = 22;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) Checked = !Checked; }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)) { e.Handled = true; Checked = !Checked; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            float boxSize = 15f;
            float boxY = (Height - boxSize) / 2f;
            RectangleF boxRect = new RectangleF(0.5f, boxY, boxSize, boxSize);

            Color fill = _checked ? BrandTheme.Accent : BrandTheme.Surface;
            Color border = _checked ? BrandTheme.Accent : (_hover ? BrandTheme.Foreground : BrandTheme.Border);
            if (!Enabled)
            {
                fill = Color.FromArgb(140, 16, 16, 22);
                border = Color.FromArgb(22, 255, 255, 255);
            }

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(boxRect, 4f))
            using (SolidBrush sb = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1.2f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }

            if (_checked)
            {
                using (Pen checkPen = new Pen(BrandTheme.Foreground, 1.8f))
                {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    checkPen.LineJoin = LineJoin.Round;
                    g.DrawLines(checkPen, new PointF[]
                    {
                        new PointF(boxRect.X + 3.6f, boxRect.Y + 7.8f),
                        new PointF(boxRect.X + 6.4f, boxRect.Y + 10.6f),
                        new PointF(boxRect.X + 11.4f, boxRect.Y + 4.8f)
                    });
                }
            }

            Color textCol = !Enabled ? Color.FromArgb(85, 85, 85) : (_hover || _checked || Focused ? BrandTheme.Foreground : BrandTheme.MutedForeground);
            Rectangle tr = new Rectangle((int)boxSize + 8, 0, Width - (int)boxSize - 8, Height);
            TextRenderer.DrawText(g, Text, Font, tr, textCol, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -1, -1), BrandTheme.Foreground, BrandTheme.Background);
        }
    }

    // Dark glass ContextMenuStrip renderer matching Segundo Ato /crm palette
    class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColors()) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            if (e.Item.Selected && e.Item.Enabled)
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(46, BrandTheme.Accent)))
                using (Pen bp = new Pen(Color.FromArgb(120, BrandTheme.Accent), 1f))
                using (GraphicsPath gp = BrandAssets.CreateRoundedRect(r, 6f))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.FillPath(sb, gp);
                    e.Graphics.DrawPath(bp, gp);
                }
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Color.FromArgb(36, 255, 255, 255), 1f))
            {
                e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = BrandTheme.MutedForeground;
            }
            else if (e.Item.Tag as string == "danger")
            {
                e.TextColor = BrandTheme.ErrorText;
            }
            else if (e.Item.Tag as string == "pair")
            {
                e.TextColor = BrandTheme.Foreground;
            }
            else
            {
                e.TextColor = BrandTheme.Foreground;
            }
            base.OnRenderItemText(e);
        }

        private class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Color.FromArgb(18, 18, 24); } }
            public override Color MenuBorder { get { return Color.FromArgb(52, 255, 255, 255); } }
            public override Color ImageMarginGradientBegin { get { return Color.FromArgb(18, 18, 24); } }
            public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(18, 18, 24); } }
            public override Color ImageMarginGradientEnd { get { return Color.FromArgb(18, 18, 24); } }
        }
    }

    // Interactive 2-handle timeline slider for visual Start/End trimming (DaVinci/CRM style)
    class RangeTrimSlider : Control
    {
        public event EventHandler RangeChanged;

        private double _durationSec = 600.0; // default 10:00 scale until media duration is probed
        private bool _hasRealDuration = false;
        private double _startSec = 0.0;
        private double _endSec = 600.0;
        private int _dragging = 0; // 0=none, 1=start, 2=end
        private int _hoverHandle = 0;
        private readonly Font _timeFont;

        public RangeTrimSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            _timeFont = BrandAssets.CreateBodyFont(7.5f, FontStyle.Regular);
            Height = 36;
        }

        public double DurationSeconds { get { return _durationSec; } }
        public double StartSeconds { get { return _startSec; } }
        public double EndSeconds { get { return _endSec; } }
        public bool HasRealDuration { get { return _hasRealDuration; } }

        public bool IsFullRange
        {
            get { return _startSec <= 0.4 && Math.Abs(_endSec - _durationSec) <= 0.4; }
        }

        public void SetDuration(double durationSeconds, bool isReal)
        {
            if (durationSeconds <= 1.0)
            {
                _durationSec = 600.0;
                _hasRealDuration = false;
            }
            else
            {
                _durationSec = durationSeconds;
                _hasRealDuration = isReal;
            }
            _startSec = 0.0;
            _endSec = _durationSec;
            Invalidate();
        }

        public void SetRangeFromSeconds(double startSec, double endSec)
        {
            double s = startSec < 0 ? 0 : startSec;
            double e = endSec <= 0 ? _durationSec : endSec;
            if (e > _durationSec)
            {
                _durationSec = Math.Max(_durationSec, e);
            }
            if (s > _durationSec - 1.0) s = Math.Max(0, _durationSec - 1.0);
            if (e < s + 0.5) e = Math.Min(_durationSec, s + 0.5);
            _startSec = s;
            _endSec = e;
            Invalidate();
        }

        public static string FormatTimecode(double seconds)
        {
            if (seconds < 0) seconds = 0;
            int total = (int)Math.Round(seconds);
            int h = total / 3600;
            int m = (total % 3600) / 60;
            int s = total % 60;
            if (h > 0) return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
            return string.Format("{0:00}:{1:00}", m, s);
        }

        private float TrackLeft { get { return 10f; } }
        private float TrackRight { get { return Math.Max(20f, Width - 10f); } }
        private float TrackWidth { get { return Math.Max(10f, TrackRight - TrackLeft); } }

        private float SecToX(double sec)
        {
            double frac = _durationSec > 0 ? Math.Max(0, Math.Min(1, sec / _durationSec)) : 0;
            return TrackLeft + (float)(frac * TrackWidth);
        }

        private double XToSec(int x)
        {
            double frac = Math.Max(0, Math.Min(1, (x - TrackLeft) / TrackWidth));
            return Math.Round(frac * _durationSec);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (!Enabled) return;
            _startSec = 0;
            _endSec = _durationSec;
            Invalidate();
            if (RangeChanged != null) RangeChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;

            float sx = SecToX(_startSec);
            float ex = SecToX(_endSec);
            float distS = Math.Abs(e.X - sx);
            float distE = Math.Abs(e.X - ex);

            if (distS <= distE) _dragging = 1;
            else _dragging = 2;

            UpdateDrag(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Enabled) return;
            if (_dragging != 0)
            {
                UpdateDrag(e.X);
                return;
            }

            float sx = SecToX(_startSec);
            float ex = SecToX(_endSec);
            int h = 0;
            if (Math.Abs(e.X - sx) <= 10f) h = 1;
            else if (Math.Abs(e.X - ex) <= 10f) h = 2;
            if (h != _hoverHandle) { _hoverHandle = h; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = 0;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_dragging == 0 && _hoverHandle != 0) { _hoverHandle = 0; Invalidate(); }
        }

        private void UpdateDrag(int mouseX)
        {
            double sec = XToSec(mouseX);
            double minGap = Math.Max(1.0, Math.Round(_durationSec * 0.01));
            if (_dragging == 1)
            {
                _startSec = Math.Max(0, Math.Min(sec, _endSec - minGap));
            }
            else if (_dragging == 2)
            {
                _endSec = Math.Min(_durationSec, Math.Max(sec, _startSec + minGap));
            }
            Invalidate();
            if (RangeChanged != null) RangeChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            float trackY = 11f;
            float trackH = 6f;
            RectangleF trackRect = new RectangleF(TrackLeft, trackY, TrackWidth, trackH);

            // Base rail
            using (GraphicsPath tp = BrandAssets.CreateRoundedRect(trackRect, 3f))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(180, 26, 26, 36)))
            using (Pen tpen = new Pen(Color.FromArgb(28, 255, 255, 255), 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }

            // Active crimson trimmed range
            float sx = SecToX(_startSec);
            float ex = SecToX(_endSec);
            float selW = Math.Max(2f, ex - sx);
            RectangleF selRect = new RectangleF(sx, trackY, selW, trackH);
            using (GraphicsPath sp = BrandAssets.CreateRoundedRect(selRect, 3f))
            using (SolidBrush sb = new SolidBrush(Enabled ? BrandTheme.Accent : Color.FromArgb(95, 95, 105)))
            {
                g.FillPath(sb, sp);
            }

            // Two draggable handles
            DrawHandle(g, sx, trackY + trackH / 2f, _dragging == 1 || _hoverHandle == 1);
            DrawHandle(g, ex, trackY + trackH / 2f, _dragging == 2 || _hoverHandle == 2);

            // Time labels below track
            int textY = 21;
            string leftTxt = FormatTimecode(_startSec);
            string rightTxt = _hasRealDuration ? FormatTimecode(_endSec) : (IsFullRange ? "Fim" : FormatTimecode(_endSec));
            string midTxt = IsFullRange
                ? (_hasRealDuration ? ("Vídeo inteiro · " + FormatTimecode(_durationSec)) : "Arraste as alças para cortar (duplo-clique reseta)")
                : ("Trecho: " + FormatTimecode(_endSec - _startSec));

            TextRenderer.DrawText(g, leftTxt, _timeFont, new Rectangle((int)TrackLeft, textY, 70, 14),
                BrandTheme.Foreground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, midTxt, _timeFont, new Rectangle((int)TrackLeft + 66, textY, Math.Max(40, (int)TrackWidth - 132), 14),
                IsFullRange ? BrandTheme.MutedForeground : BrandTheme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, rightTxt, _timeFont, new Rectangle((int)TrackRight - 70, textY, 70, 14),
                BrandTheme.Foreground, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void DrawHandle(Graphics g, float cx, float cy, bool highlighted)
        {
            float r = highlighted ? 6.5f : 5.5f;
            RectangleF hr = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
            using (SolidBrush fill = new SolidBrush(BrandTheme.Foreground))
            using (Pen ring = new Pen(highlighted ? BrandTheme.Accent : Color.FromArgb(200, 225, 29, 59), highlighted ? 2.2f : 1.6f))
            {
                g.FillEllipse(fill, hr);
                g.DrawEllipse(ring, hr);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timeFont != null) _timeFont.Dispose();
            base.Dispose(disposing);
        }
    }

    class CleanProgressBar : Control
    {
        private double _targetValue = 0;
        private double _displayValue = 0;
        private bool _indeterminate = false;
        private int _marqueePos = 0;
        private System.Windows.Forms.Timer _timer;

        public Color TrackColor { get; set; }
        public Color FillColor { get; set; }

        public CleanProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            TrackColor = BrandTheme.Secondary;
            FillColor = BrandTheme.Accent;
            Height = 5;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 16;
            _timer.Tick += delegate
            {
                if (_indeterminate)
                {
                    _marqueePos = (_marqueePos + 6) % Math.Max(1, Width + 140);
                    Invalidate();
                }
                else
                {
                    double diff = _targetValue - _displayValue;
                    if (Math.Abs(diff) < 0.15)
                    {
                        _displayValue = _targetValue;
                        _timer.Stop();
                    }
                    else
                    {
                        _displayValue += diff * 0.22;
                    }
                    Invalidate();
                }
            };
        }

        public double Value
        {
            get { return _targetValue; }
            set
            {
                double clamped = Math.Max(0, Math.Min(100, value));
                _targetValue = clamped;
                if (clamped == 0)
                {
                    _displayValue = 0;
                    if (!_indeterminate) _timer.Stop();
                    Invalidate();
                }
                else if (!_indeterminate)
                {
                    _timer.Start();
                }
            }
        }

        public bool Indeterminate
        {
            get { return _indeterminate; }
            set
            {
                _indeterminate = value;
                if (_indeterminate) { _marqueePos = 0; _timer.Start(); }
                else if (Math.Abs(_targetValue - _displayValue) < 0.15) { _timer.Stop(); }
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            RectangleF rect = new RectangleF(0, 0, Width, Height);
            float r = Height / 2f;

            using (GraphicsPath trackPath = BrandAssets.CreateRoundedRect(rect, r))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(150, 28, 28, 36)))
            {
                g.FillPath(bg, trackPath);
                g.SetClip(trackPath);

                if (_indeterminate)
                {
                    float barW = Math.Max(56f, Width / 3.8f);
                    float x = _marqueePos - barW;
                    RectangleF fgR = new RectangleF(x, 0, barW, Height);
                    using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(fgR, r))
                    using (LinearGradientBrush fg = new LinearGradientBrush(fgR, Color.FromArgb(255, 58, 88), BrandTheme.Accent, LinearGradientMode.Horizontal))
                    {
                        g.FillPath(fg, fgPath);
                    }
                }
                else if (_displayValue > 0)
                {
                    float fillW = (float)(Width * (_displayValue / 100.0));
                    if (fillW > 1f)
                    {
                        RectangleF fgR = new RectangleF(0, 0, fillW, Height);
                        using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(fgR, r))
                        using (LinearGradientBrush fg = new LinearGradientBrush(fgR, BrandTheme.Accent, Color.FromArgb(255, 58, 88), LinearGradientMode.Horizontal))
                        {
                            g.FillPath(fg, fgPath);
                        }
                    }
                }
                g.ResetClip();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) { _timer.Stop(); _timer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
