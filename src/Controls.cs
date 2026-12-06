using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(158, 20, 20, 26),
                    Color.FromArgb(188, 10, 10, 14),
                    LinearGradientMode.Vertical))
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

    // Crisp native GDI label composited over the CRM backdrop/glass card (zero ClearType RGB fringing)
    class CrispLabel : Control
    {
        public bool WordWrap { get; set; }

        public CrispLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;
            ForeColor = BrandTheme.MutedForeground;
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
            CrmBackdropRenderer.PaintBackdropBehind(this, e.Graphics);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            if (WordWrap) flags |= TextFormatFlags.WordBreak | TextFormatFlags.Top;
            else flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), ForeColor, flags);
        }
    }

    enum BadgeKind
    {
        Idle,
        Working,
        Success,
        Error
    }

    class BrandHeader : Control
    {
        private bool _fastSpin = false;
        private float _angle = 0f;
        private long _lastTickMs = 0;
        private Stopwatch _watch;
        private string _badgeText = "PRONTO";
        private Color _badgeDotColor = BrandTheme.MutedForeground;
        private BadgeKind _badgeKind = BadgeKind.Idle;
        private System.Windows.Forms.Timer _spinTimer;
        private Font _subFont;
        private Font _verFont;
        private Font _badgeFont;

        public BrandHeader()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;
            _subFont = BrandAssets.CreateBodyFont(8.6f, FontStyle.Bold);
            _verFont = BrandAssets.CreateBodyFont(7.8f, FontStyle.Regular);
            _badgeFont = BrandAssets.CreateBodyFont(7.6f, FontStyle.Bold);

            _watch = Stopwatch.StartNew();
            _lastTickMs = _watch.ElapsedMilliseconds;

            _spinTimer = new System.Windows.Forms.Timer();
            _spinTimer.Interval = 25;
            _spinTimer.Tick += delegate
            {
                long now = _watch.ElapsedMilliseconds;
                float dtSec = (now - _lastTickMs) / 1000f;
                _lastTickMs = now;
                float degPerSec = _fastSpin ? 180f : 72f;
                _angle = (_angle + degPerSec * dtSec) % 360f;
                Invalidate();
            };
            _spinTimer.Start();
        }

        public bool Spinning
        {
            get { return _fastSpin; }
            set { _fastSpin = value; Invalidate(); }
        }

        public void SetBadge(string text, Color dotColor, BadgeKind kind)
        {
            _badgeText = text;
            _badgeDotColor = dotColor;
            _badgeKind = kind;
            Invalidate();
        }

        public void SetBadge(string text, Color dotColor)
        {
            BadgeKind inferred = BadgeKind.Idle;
            if (dotColor == BrandTheme.Success) inferred = BadgeKind.Success;
            else if (dotColor == BrandTheme.Accent && _fastSpin) inferred = BadgeKind.Working;
            else if (dotColor == BrandTheme.Accent) inferred = BadgeKind.Error;
            SetBadge(text, dotColor, inferred);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            using (SolidBrush glass = new SolidBrush(BrandTheme.HeaderBg))
            {
                g.FillRectangle(glass, 0, 0, Width, Height);
            }

            float scale = Height / 60f;
            float padX = 22f * scale;
            float centerY = Height / 2f;

            float logoH = Height * 0.56f;
            float logoW = logoH * (BrandAssets.OfficialLogoViewW / BrandAssets.OfficialLogoViewH);
            BrandAssets.DrawOfficialLogo(g, padX, centerY - logoH / 2f, logoH, _angle);

            float sepX = padX + logoW + 12f * scale;
            using (Pen sepPen = new Pen(BrandTheme.Border, 1.2f))
            {
                g.DrawLine(sepPen, sepX, centerY - 10f * scale, sepX, centerY + 10f * scale);
            }

            int textX = (int)Math.Round(sepX + 11f * scale);
            TextRenderer.DrawText(g, "YTDLP SIMPLE", _subFont,
                new Rectangle(textX, (int)Math.Round(centerY - 15f * scale), (int)(160 * scale), (int)(16 * scale)),
                BrandTheme.Foreground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, "v" + AppInfo.Version, _verFont,
                new Rectangle(textX, (int)Math.Round(centerY + 1f * scale), (int)(120 * scale), (int)(15 * scale)),
                BrandTheme.MutedForeground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // 3-channel status pill (distinct icon shape + text + color, readable in grayscale)
            Size badgeTextSize = TextRenderer.MeasureText(g, _badgeText, _badgeFont, new Size(200, 30), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int iconW = 11;
            int pillW = badgeTextSize.Width + iconW + 24;
            int pillH = 24;
            RectangleF pillRect = new RectangleF(Width - padX - pillW, centerY - pillH / 2f, pillW, pillH);

            using (GraphicsPath pillPath = BrandAssets.CreateRoundedRect(pillRect, pillH / 2f))
            using (SolidBrush pillBg = new SolidBrush(Color.FromArgb(165, 16, 16, 22)))
            using (Pen pillBorder = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.FillPath(pillBg, pillPath);
                g.DrawPath(pillBorder, pillPath);
            }

            DrawStatusIcon(g, pillRect.X + 9f, centerY, _badgeKind, _badgeDotColor, _angle);

            TextRenderer.DrawText(g, _badgeText, _badgeFont,
                new Rectangle((int)(pillRect.X + 10 + iconW + 4), (int)pillRect.Y, badgeTextSize.Width + 6, pillH),
                _badgeKind == BadgeKind.Idle ? BrandTheme.MutedForeground : BrandTheme.Foreground,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            using (Pen divider = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.DrawLine(divider, 0, Height - 1, Width, Height - 1);
            }
        }

        private static void DrawStatusIcon(Graphics g, float x, float cy, BadgeKind kind, Color col, float angle)
        {
            if (kind == BadgeKind.Success)
            {
                // Distinct checkmark shape
                using (Pen p = new Pen(col, 1.7f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(x, cy + 0.5f), new PointF(x + 3.0f, cy + 3.5f), new PointF(x + 8.5f, cy - 3.0f) });
                }
            }
            else if (kind == BadgeKind.Error)
            {
                // Distinct exclamation triangle/alert
                using (Pen p = new Pen(col, 1.5f))
                {
                    p.LineJoin = LineJoin.Round;
                    g.DrawPolygon(p, new PointF[] { new PointF(x + 4.5f, cy - 4.2f), new PointF(x + 9f, cy + 3.8f), new PointF(x, cy + 3.8f) });
                }
            }
            else if (kind == BadgeKind.Working)
            {
                // Distinct spinning arc
                using (Pen p = new Pen(col, 1.7f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                    g.DrawArc(p, x + 0.5f, cy - 4f, 8f, 8f, angle * 2f, 230f);
                }
            }
            else
            {
                // Hollow neutral circle for idle/ready
                using (Pen p = new Pen(col, 1.4f))
                {
                    g.DrawEllipse(p, x + 1f, cy - 3.5f, 7f, 7f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_spinTimer != null) { _spinTimer.Stop(); _spinTimer.Dispose(); }
                if (_subFont != null) _subFont.Dispose();
                if (_verFont != null) _verFont.Dispose();
                if (_badgeFont != null) _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    enum PillButtonStyle
    {
        Accent,
        Secondary,
        OutlineDanger,
        Ghost,
        TabActive,
        TabInactive
    }

    // Exact GDI+ replica of CrmElasticSegmented.tsx (frosted glass pill + 2-stage stretch/compress physics)
    class ElasticSegmentedControl : Control
    {
        public event EventHandler SelectedIndexChanged;

        private readonly string[] _labels;
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;

        // Animation state (mirrors CrmElasticSegmented.tsx stages)
        private float _pillLeft = 0f;
        private float _pillWidth = 0f;
        private float _startLeft = 0f;
        private float _startWidth = 0f;
        private float _stretchLeft = 0f;
        private float _stretchWidth = 0f;
        private float _targetLeft = 0f;
        private float _targetWidth = 0f;
        private int _animPhase = 0; // 0=idle, 1=stretch (175ms), 2=compress (260ms)
        private long _phaseStartMs = 0;
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer _animTimer;
        private bool _hasLayout = false;

        private readonly Font _activeFont;
        private readonly Font _inactiveFont;

        public ElasticSegmentedControl(string[] labels)
        {
            _labels = labels;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            _activeFont = BrandAssets.CreateBodyFont(8.6f, FontStyle.Bold);
            _inactiveFont = BrandAssets.CreateBodyFont(8.6f, FontStyle.Regular);

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 16; // ~60fps
            _animTimer.Tick += OnAnimTick;
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set { SelectIndex(value, true); }
        }

        public void SetSelectedIndexImmediate(int idx)
        {
            SelectIndex(idx, false);
        }

        private void SelectIndex(int idx, bool animate)
        {
            if (idx < 0 || idx >= _labels.Length) return;
            if (idx == _selectedIndex && _hasLayout) return;

            int prev = _selectedIndex;
            _selectedIndex = idx;

            RectangleF target = GetSegmentRect(idx);
            if (!animate || !_hasLayout || prev == idx)
            {
                _animPhase = 0;
                _animTimer.Stop();
                _pillLeft = target.X;
                _pillWidth = target.Width;
                _hasLayout = true;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                return;
            }

            // Switch tab content first (instant ~2ms), then start elastic pill clock at t=0 for silky 60fps
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);

            _startLeft = _pillLeft;
            _startWidth = _pillWidth;
            _targetLeft = target.X;
            _targetWidth = target.Width;
            _stretchLeft = Math.Min(_startLeft, _targetLeft);
            float stretchRight = Math.Max(_startLeft + _startWidth, _targetLeft + _targetWidth);
            _stretchWidth = Math.Max(_targetWidth, stretchRight - _stretchLeft);

            _animPhase = 1;
            _phaseStartMs = _watch.ElapsedMilliseconds;
            _animTimer.Start();
            Invalidate();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            long elapsed = _watch.ElapsedMilliseconds - _phaseStartMs;
            if (_animPhase == 1)
            {
                float p = Math.Min(1f, elapsed / 175f);
                float eased = MotionEase.OutQuintSoft(p);
                _pillLeft = MotionEase.Lerp(_startLeft, _stretchLeft, eased);
                _pillWidth = MotionEase.Lerp(_startWidth, _stretchWidth, eased);
                if (p >= 1f)
                {
                    _startLeft = _pillLeft;
                    _startWidth = _pillWidth;
                    _animPhase = 2;
                    _phaseStartMs = _watch.ElapsedMilliseconds;
                }
                Invalidate();
            }
            else if (_animPhase == 2)
            {
                float p = Math.Min(1f, elapsed / 260f);
                float eased = MotionEase.EaseOut(p);
                _pillLeft = MotionEase.Lerp(_startLeft, _targetLeft, eased);
                _pillWidth = MotionEase.Lerp(_startWidth, _targetWidth, eased);
                if (p >= 1f)
                {
                    _pillLeft = _targetLeft;
                    _pillWidth = _targetWidth;
                    _animPhase = 0;
                    _animTimer.Stop();
                }
                Invalidate();
            }
            else
            {
                _animTimer.Stop();
            }
        }

        private RectangleF GetSegmentRect(int index)
        {
            float pad = 3.5f;
            float gap = 3f;
            int n = Math.Max(1, _labels.Length);
            float usableW = Math.Max(10f, Width - (pad * 2f) - (gap * (n - 1)));
            float segW = usableW / n;
            float x = pad + index * (segW + gap);
            return new RectangleF(x, pad, segW, Math.Max(10f, Height - (pad * 2f)));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_animPhase == 0)
            {
                RectangleF r = GetSegmentRect(_selectedIndex);
                _pillLeft = r.X;
                _pillWidth = r.Width;
                _hasLayout = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int found = -1;
            for (int i = 0; i < _labels.Length; i++)
            {
                if (GetSegmentRect(i).Contains(e.X, e.Y)) { found = i; break; }
            }
            if (found != _hoverIndex) { _hoverIndex = found; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1) { _hoverIndex = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            for (int i = 0; i < _labels.Length; i++)
            {
                if (GetSegmentRect(i).Contains(e.X, e.Y))
                {
                    SelectIndex(i, true);
                    break;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            if (!_hasLayout)
            {
                RectangleF initR = GetSegmentRect(_selectedIndex);
                _pillLeft = initR.X;
                _pillWidth = initR.Width;
                _hasLayout = true;
            }

            // Outer frosted track (.crm-segmented: rounded-12, bg-white/[0.04], border-white/12)
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float trackRadius = 12f;
            using (GraphicsPath trackPath = BrandAssets.CreateRoundedRect(trackRect, trackRadius))
            using (SolidBrush trackBg = new SolidBrush(Color.FromArgb(145, 14, 14, 19)))
            using (SolidBrush trackTint = new SolidBrush(Color.FromArgb(11, 255, 255, 255)))
            using (Pen trackBorder = new Pen(Color.FromArgb(32, 255, 255, 255), 1f))
            {
                g.FillPath(trackBg, trackPath);
                g.FillPath(trackTint, trackPath);
                g.DrawPath(trackBorder, trackPath);
            }
            using (Pen topGlow = new Pen(Color.FromArgb(18, 255, 255, 255), 1f))
            {
                g.DrawLine(topGlow, trackRadius, 1.5f, Width - trackRadius, 1.5f);
            }

            // Elastic frosted glass pill (bg-white/[0.13], border-white/20, inset top highlight)
            float pad = 3.5f;
            RectangleF pillRect = new RectangleF(_pillLeft, pad, Math.Max(8f, _pillWidth), Math.Max(8f, Height - (pad * 2f)));
            float pillRadius = 9f;

            // Subtle motion halo during stretch phase (mirrors blur(2.2px))
            if (_animPhase == 1)
            {
                RectangleF haloRect = new RectangleF(pillRect.X - 1.5f, pillRect.Y - 0.5f, pillRect.Width + 3f, pillRect.Height + 1f);
                using (GraphicsPath haloPath = BrandAssets.CreateRoundedRect(haloRect, pillRadius + 1f))
                using (SolidBrush haloBrush = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
                {
                    g.FillPath(haloBrush, haloPath);
                }
            }

            using (GraphicsPath pillPath = BrandAssets.CreateRoundedRect(pillRect, pillRadius))
            using (LinearGradientBrush pillFill = new LinearGradientBrush(
                pillRect,
                Color.FromArgb(44, 255, 255, 255),
                Color.FromArgb(26, 255, 255, 255),
                LinearGradientMode.Vertical))
            using (Pen pillBorder = new Pen(Color.FromArgb(56, 255, 255, 255), 1f))
            {
                g.FillPath(pillFill, pillPath);
                g.DrawPath(pillBorder, pillPath);
            }
            using (Pen pillHi = new Pen(Color.FromArgb(44, 255, 255, 255), 1f))
            {
                g.DrawLine(pillHi, pillRect.X + pillRadius, pillRect.Y + 1f, pillRect.Right - pillRadius, pillRect.Y + 1f);
            }

            // Labels + minimalist vector icons (crisp GDI TextRenderer — zero jaggies)
            for (int i = 0; i < _labels.Length; i++)
            {
                RectangleF seg = GetSegmentRect(i);
                bool active = (i == _selectedIndex);
                bool hovered = (i == _hoverIndex) && !active && Enabled;
                Color fg = !Enabled
                    ? Color.FromArgb(95, 95, 105)
                    : (active ? BrandTheme.Foreground : (hovered ? Color.FromArgb(232, 232, 238) : Color.FromArgb(165, 167, 178)));

                Font useFont = active ? _activeFont : _inactiveFont;
                Size textSz = TextRenderer.MeasureText(g, _labels[i], useFont, new Size(200, 30), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                float iconSize = 12f;
                float iconGap = 7f;
                float totalW = iconSize + iconGap + textSz.Width;
                float startX = seg.X + (seg.Width - totalW) / 2f;
                float centerY = seg.Y + seg.Height / 2f;

                DrawSegmentIcon(g, i, startX, centerY - iconSize / 2f, iconSize, fg);

                TextRenderer.DrawText(g, _labels[i], useFont,
                    new Rectangle((int)Math.Round(startX + iconSize + iconGap), (int)Math.Round(seg.Y), textSz.Width + 4, (int)Math.Round(seg.Height)),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawSegmentIcon(Graphics g, int idx, float x, float y, float sz, Color col)
        {
            using (Pen p = new Pen(col, 1.45f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (idx == 0)
                {
                    // Download arrow icon
                    float cx = x + sz * 0.5f;
                    g.DrawLine(p, cx, y + 1.5f, cx, y + sz * 0.68f);
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 3.0f, y + sz * 0.44f),
                        new PointF(cx, y + sz * 0.72f),
                        new PointF(cx + 3.0f, y + sz * 0.44f)
                    });
                    g.DrawLine(p, x + 2f, y + sz - 1.5f, x + sz - 2f, y + sz - 1.5f);
                }
                else
                {
                    // Convert / swap cycle icon
                    RectangleF arcR = new RectangleF(x + 1.5f, y + 1.5f, sz - 3f, sz - 3f);
                    g.DrawArc(p, arcR, 200, 145);
                    g.DrawArc(p, arcR, 20, 145);
                    g.DrawLine(p, x + sz - 2.2f, y + 2.2f, x + sz - 2.0f, y + 5.0f);
                    g.DrawLine(p, x + 2.2f, y + sz - 2.2f, x + 2.0f, y + sz - 5.0f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
                if (_activeFont != null) _activeFont.Dispose();
                if (_inactiveFont != null) _inactiveFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    class PillButton : Control
    {
        private bool _hover = false;
        private bool _pressed = false;
        private float _hoverAmt = 0f;
        private float _pressAmt = 0f;
        private System.Windows.Forms.Timer _animTimer;
        private PillButtonStyle _style = PillButtonStyle.Secondary;
        private bool _useDisplayFont = false;
        private Font _customFont;

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            ForeColor = BrandTheme.Foreground;
            _customFont = BrandAssets.CreateBodyFont(8.5f, FontStyle.Bold);

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 16;
            _animTimer.Tick += delegate
            {
                float targetH = _hover ? 1f : 0f;
                float targetP = _pressed ? 1f : 0f;
                _hoverAmt += (targetH - _hoverAmt) * 0.28f;
                _pressAmt += (targetP - _pressAmt) * 0.36f;
                if (Math.Abs(targetH - _hoverAmt) < 0.02f) _hoverAmt = targetH;
                if (Math.Abs(targetP - _pressAmt) < 0.02f) _pressAmt = targetP;
                Invalidate();
                if (_hoverAmt == targetH && _pressAmt == targetP) _animTimer.Stop();
            };
        }

        public PillButtonStyle ButtonStyle
        {
            get { return _style; }
            set { _style = value; Invalidate(); }
        }

        public bool UseDisplayFont
        {
            get { return _useDisplayFont; }
            set
            {
                _useDisplayFont = value;
                if (_customFont != null) _customFont.Dispose();
                _customFont = _useDisplayFont
                    ? BrandAssets.CreateDisplayFont(10.5f)
                    : BrandAssets.CreateBodyFont(8.5f, FontStyle.Bold);
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; _animTimer.Start(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; _animTimer.Start(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; _animTimer.Start(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; _animTimer.Start(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            Color bg = BrandTheme.Secondary;
            Color border = BrandTheme.Border;
            Color fg = BrandTheme.Foreground;
            float borderW = 1f;

            if (!Enabled)
            {
                bg = Color.FromArgb(120, 18, 18, 24);
                border = Color.FromArgb(20, 255, 255, 255);
                fg = Color.FromArgb(95, 95, 105);
            }
            else if (_style == PillButtonStyle.Accent)
            {
                Color baseBg = MotionEase.LerpColor(BrandTheme.Accent, BrandTheme.AccentHover, _hoverAmt);
                bg = MotionEase.LerpColor(baseBg, BrandTheme.AccentPressed, _pressAmt);
                border = Color.FromArgb(45, 255, 180, 190);
                fg = BrandTheme.Foreground;
                borderW = 1f;
            }
            else if (_style == PillButtonStyle.OutlineDanger)
            {
                bg = MotionEase.LerpColor(BrandTheme.Surface, Color.FromArgb(190, 42, 14, 18), _hoverAmt);
                border = BrandTheme.Accent;
                fg = BrandTheme.Foreground;
                borderW = 1.5f;
            }
            else if (_style == PillButtonStyle.Ghost)
            {
                bg = Color.FromArgb((int)(28 * _hoverAmt), 255, 255, 255);
                border = Color.Transparent;
                fg = MotionEase.LerpColor(BrandTheme.MutedForeground, BrandTheme.Foreground, _hoverAmt);
                borderW = 0f;
            }
            else
            {
                bg = MotionEase.LerpColor(BrandTheme.Surface, BrandTheme.SecondaryHover, _hoverAmt);
                border = MotionEase.LerpColor(BrandTheme.Border, Color.FromArgb(115, 255, 255, 255), _hoverAmt);
                fg = BrandTheme.Foreground;
            }

            // Micro active press scale (mirrors .crm-btn:active { transform: scale(0.97) })
            float shrinkX = (Width * 0.015f) * _pressAmt;
            float shrinkY = (Height * 0.03f) * _pressAmt;
            RectangleF rect = new RectangleF(1f + shrinkX, 1f + shrinkY, Width - 2.5f - (shrinkX * 2f), Height - 2.5f - (shrinkY * 2f));
            float radius = rect.Height / 2f;

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, radius))
            {
                if (bg.A > 0)
                {
                    using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                }
                if (borderW > 0f && border.A > 0)
                {
                    using (Pen p = new Pen(border, borderW)) g.DrawPath(p, path);
                }
            }

            if (_useDisplayFont)
            {
                // Urbanist Black (.ttf PrivateFontCollection) renders cleanest with smooth AntiAlias (no GridFit distortion)
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                using (SolidBrush tb = new SolidBrush(fg))
                {
                    StringFormat sf = new StringFormat(StringFormatFlags.NoWrap);
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    RectangleF textRect = new RectangleF(6f, 0.5f, Math.Max(4f, Width - 12f), Height);
                    g.DrawString(Text, _customFont, tb, textRect, sf);
                }
            }
            else
            {
                // Native GDI TextRenderer for Segoe UI / Semibold — razor sharp at all sizes
                Rectangle textRect = new Rectangle(6, 0, Math.Max(4, Width - 12), Height);
                TextRenderer.DrawText(g, Text, _customFont, textRect, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
                if (_customFont != null) _customFont.Dispose();
            }
            base.Dispose(disposing);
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
            set { _placeholder = value ?? ""; ApplyCueBanner(); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        private const int EM_SETCUEBANNER = 0x1501;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyCueBanner();
        }

        private void ApplyCueBanner()
        {
            if (!_multiline && _inner != null && _inner.IsHandleCreated && !string.IsNullOrEmpty(_placeholder))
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
                if (e.KeyCode == Keys.Escape) CloseDropDown();
                else if (e.KeyCode == Keys.Enter)
                {
                    int idx = _listBox.SelectedIndex;
                    if (idx >= 0 && idx < _items.Count && !IsSeparatorItem(_items[idx]))
                    {
                        SelectedIndex = idx;
                        CloseDropDown();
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
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) Checked = !Checked; }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (Enabled && e.KeyCode == Keys.Space) { e.Handled = true; Checked = !Checked; } }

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

            Color textCol = !Enabled ? Color.FromArgb(85, 85, 85) : (_hover || _checked ? BrandTheme.Foreground : BrandTheme.MutedForeground);
            Rectangle tr = new Rectangle((int)boxSize + 8, 0, Width - (int)boxSize - 8, Height);
            TextRenderer.DrawText(g, Text, Font, tr, textCol, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
                    using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(new RectangleF(x, 0, barW, Height), r))
                    using (SolidBrush fg = new SolidBrush(FillColor))
                    {
                        g.FillPath(fg, fgPath);
                    }
                }
                else if (_displayValue > 0)
                {
                    float fillW = (float)(Width * (_displayValue / 100.0));
                    if (fillW > 1f)
                    {
                        using (GraphicsPath fgPath = BrandAssets.CreateRoundedRect(new RectangleF(0, 0, fillW, Height), r))
                        using (SolidBrush fg = new SolidBrush(FillColor))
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
