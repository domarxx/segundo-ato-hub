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

            TextFormatFlags flags = (AlignRight ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            if (WordWrap) flags |= TextFormatFlags.WordBreak | TextFormatFlags.Top;
            else flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 0, Math.Max(10, Width - textX), Height), ForeColor, flags);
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
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 0x0002;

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

        // Integrated window controls (minimize & close) + clickable brand logo with tooltip
        private RectangleF _logoRect;
        private RectangleF _minRect;
        private RectangleF _closeRect;
        private int _hoverWinBtn = 0; // 0=none, 1=min, 2=close, 3=logo
        private readonly ToolTip _logoTip;
        private string _activeTipText = "";

        public BrandHeader()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = BrandTheme.Background;
            _subFont = BrandAssets.CreateBodyFont(8.4f, FontStyle.Bold);
            _verFont = BrandAssets.CreateBodyFont(8.2f, FontStyle.Regular);
            _badgeFont = BrandAssets.CreateBodyFont(7.5f, FontStyle.Bold);

            _logoTip = new ToolTip();
            _logoTip.InitialDelay = 220;
            _logoTip.AutoPopDelay = 7000;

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
            string up = (text ?? "").Trim().ToUpperInvariant();
            BadgeKind inferred = BadgeKind.Idle;
            if (_fastSpin) inferred = BadgeKind.Working;
            else if (up == "CONCLUÍDO" || up == "CONECTADO" || (up == "PRONTO" && dotColor == BrandTheme.Success)) inferred = BadgeKind.Success;
            else if (up == "ERRO" || up == "AVISO" || up == "PENDENTE" || up == "PORTA" || up == "ESPAÇO") inferred = BadgeKind.Error;
            Color finalColor = (inferred == BadgeKind.Error) ? BrandTheme.ErrorText : dotColor;
            SetBadge(text, finalColor, inferred);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int next = 0;
            if (_closeRect.Contains(e.X, e.Y)) next = 2;
            else if (_minRect.Contains(e.X, e.Y)) next = 1;
            else if (_logoRect.Contains(e.X, e.Y)) next = 3;
            Cursor = next > 0 ? Cursors.Hand : Cursors.Default;
            if (next != _hoverWinBtn)
            {
                _hoverWinBtn = next;
                string desiredTip = next == 3
                    ? "Segundo Ato — Produtora audiovisual & motion design · Clique para acessar 2ato.com.br"
                    : (next == 1 ? "Minimizar" : (next == 2 ? "Fechar" : ""));
                if (desiredTip != _activeTipText)
                {
                    _activeTipText = desiredTip;
                    _logoTip.SetToolTip(this, desiredTip);
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverWinBtn != 0)
            {
                _hoverWinBtn = 0;
                Cursor = Cursors.Default;
                if (!string.IsNullOrEmpty(_activeTipText))
                {
                    _activeTipText = "";
                    _logoTip.SetToolTip(this, "");
                }
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            Form parent = FindForm();
            if (parent == null) return;

            if (_closeRect.Contains(e.X, e.Y))
            {
                parent.Close();
                return;
            }
            if (_minRect.Contains(e.X, e.Y))
            {
                parent.WindowState = FormWindowState.Minimized;
                return;
            }
            if (_logoRect.Contains(e.X, e.Y))
            {
                try { Process.Start(new ProcessStartInfo(AppInfo.BrandSiteUrl) { UseShellExecute = true }); } catch { }
                return;
            }

            // Drag frameless window by header bar
            ReleaseCapture();
            SendMessage(parent.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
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

            float scale = Height / 52f;
            float padX = 20f * scale;
            float centerY = Height / 2f;

            // Official 1-line horizontal SegundoAto_Negativo.svg with continuously rotating crimson 'o'
            float logoH = 22f * scale;
            float logoW = logoH * (BrandAssets.OfficialLogoViewW / BrandAssets.OfficialLogoViewH);
            float logoY = centerY - logoH / 2f + (1f * scale);
            _logoRect = new RectangleF(padX - 4f, logoY - 4f, logoW + 8f, logoH + 8f);
            BrandAssets.DrawOfficialLogo(g, padX, logoY, logoH, _angle);

            float sepX = padX + logoW + 12f * scale;
            using (Pen sepPen = new Pen(BrandTheme.Border, 1.2f))
            {
                g.DrawLine(sepPen, sepX, centerY - 8f * scale, sepX, centerY + 8f * scale);
            }

            // "HUB · v3.0.0" on the same line
            int textX = (int)Math.Round(sepX + 11f * scale);
            string appLabel = "HUB";
            Size appSz = TextRenderer.MeasureText(g, appLabel, _subFont, new Size(200, 30), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, appLabel, _subFont,
                new Rectangle(textX, 0, appSz.Width + 4, Height),
                BrandTheme.Foreground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            string verLabel = "·  v" + AppInfo.Version;
            int verX = textX + appSz.Width + (int)Math.Round(6f * scale);
            Size verSz = TextRenderer.MeasureText(g, verLabel, _verFont, new Size(120, 30), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, verLabel, _verFont,
                new Rectangle(verX, 0, verSz.Width + 6, Height),
                BrandTheme.MutedForeground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // Integrated Window Controls (Minimize & Close) on top-right
            float btnSz = 26f * scale;
            float btnGap = 6f * scale;
            float rightEdge = Width - (14f * scale);

            _closeRect = new RectangleF(rightEdge - btnSz, centerY - btnSz / 2f, btnSz, btnSz);
            _minRect = new RectangleF(_closeRect.X - btnGap - btnSz, centerY - btnSz / 2f, btnSz, btnSz);

            DrawWindowControlButton(g, _minRect, false, _hoverWinBtn == 1);
            DrawWindowControlButton(g, _closeRect, true, _hoverWinBtn == 2);

            // 3-channel status pill just to the left of window controls
            Size badgeTextSize = TextRenderer.MeasureText(g, _badgeText, _badgeFont, new Size(200, 30), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int iconW = 11;
            int pillW = badgeTextSize.Width + iconW + 22;
            int pillH = (int)Math.Round(23f * scale);
            RectangleF pillRect = new RectangleF(_minRect.X - (12f * scale) - pillW, centerY - pillH / 2f, pillW, pillH);

            using (GraphicsPath pillPath = BrandAssets.CreateRoundedRect(pillRect, pillH / 2f))
            using (SolidBrush pillBg = new SolidBrush(Color.FromArgb(155, 16, 16, 22)))
            using (Pen pillBorder = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.FillPath(pillBg, pillPath);
                g.DrawPath(pillBorder, pillPath);
            }

            DrawStatusIcon(g, pillRect.X + 8.5f, centerY, _badgeKind, _badgeDotColor, _angle);

            TextRenderer.DrawText(g, _badgeText, _badgeFont,
                new Rectangle((int)(pillRect.X + 9 + iconW + 4), (int)pillRect.Y, badgeTextSize.Width + 6, pillH),
                _badgeKind == BadgeKind.Idle ? BrandTheme.MutedForeground : BrandTheme.Foreground,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            using (Pen divider = new Pen(BrandTheme.BorderSubtle, 1f))
            {
                g.DrawLine(divider, 0, Height - 1, Width, Height - 1);
            }
        }

        private static void DrawWindowControlButton(Graphics g, RectangleF rect, bool isClose, bool hovered)
        {
            Color bg = hovered
                ? (isClose ? BrandTheme.Accent : Color.FromArgb(32, 255, 255, 255))
                : Color.FromArgb(14, 255, 255, 255);
            Color border = hovered
                ? (isClose ? BrandTheme.Accent : Color.FromArgb(46, 255, 255, 255))
                : Color.FromArgb(20, 255, 255, 255);
            Color fg = hovered ? BrandTheme.Foreground : BrandTheme.MutedForeground;

            using (GraphicsPath p = BrandAssets.CreateRoundedRect(rect, 7f))
            using (SolidBrush sb = new SolidBrush(bg))
            using (Pen bp = new Pen(border, 1f))
            {
                g.FillPath(sb, p);
                g.DrawPath(bp, p);
            }

            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            using (Pen ip = new Pen(fg, 1.5f))
            {
                ip.StartCap = LineCap.Round;
                ip.EndCap = LineCap.Round;
                if (isClose)
                {
                    float r = 4.0f;
                    g.DrawLine(ip, cx - r, cy - r, cx + r, cy + r);
                    g.DrawLine(ip, cx + r, cy - r, cx - r, cy + r);
                }
                else
                {
                    g.DrawLine(ip, cx - 4.5f, cy + 0.5f, cx + 4.5f, cy + 0.5f);
                }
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
                if (_logoTip != null) _logoTip.Dispose();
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

        private string[] _labels;
        private string[] _tooltips;
        private ToolTip _tipHost;
        private int _lastTipIndex = -1;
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

        public void SetTooltips(ToolTip tip, string[] tips)
        {
            _tipHost = tip;
            _tooltips = tips;
            _lastTipIndex = -1;
        }

        public void SetLabels(string[] labels, int selectedIndex)
        {
            if (labels == null || labels.Length == 0) return;
            _labels = labels;
            _selectedIndex = Math.Max(0, Math.Min(selectedIndex, _labels.Length - 1));
            _hoverIndex = -1;
            _animPhase = 0;
            _animTimer.Stop();
            RectangleF r = GetSegmentRect(_selectedIndex);
            _pillLeft = r.X;
            _pillWidth = r.Width;
            _hasLayout = true;
            Invalidate();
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
            if (found != _hoverIndex)
            {
                _hoverIndex = found;
                Invalidate();
                if (_tipHost != null && _tooltips != null && found != _lastTipIndex)
                {
                    _lastTipIndex = found;
                    string text = (found >= 0 && found < _tooltips.Length) ? _tooltips[found] : "";
                    _tipHost.SetToolTip(this, text);
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1) { _hoverIndex = -1; _lastTipIndex = -1; Invalidate(); }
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

                DrawSegmentIcon(g, _labels[i], startX, centerY - iconSize / 2f, iconSize, fg);

                TextRenderer.DrawText(g, _labels[i], useFont,
                    new Rectangle((int)Math.Round(startX + iconSize + iconGap), (int)Math.Round(seg.Y), textSz.Width + 4, (int)Math.Round(seg.Height)),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawSegmentIcon(Graphics g, string label, float x, float y, float sz, Color col)
        {
            string key = (label ?? "").Trim().ToLowerInvariant();
            using (Pen p = new Pen(col, 1.45f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (key == "baixar")
                {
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
                else if (key == "mídia" || key == "midia" || key == "converter")
                {
                    RectangleF arcR = new RectangleF(x + 1.5f, y + 1.5f, sz - 3f, sz - 3f);
                    g.DrawArc(p, arcR, 200, 145);
                    g.DrawArc(p, arcR, 20, 145);
                    g.DrawLine(p, x + sz - 2.2f, y + 2.2f, x + sz - 2.0f, y + 5.0f);
                    g.DrawLine(p, x + 2.2f, y + sz - 2.2f, x + 2.0f, y + sz - 5.0f);
                }
                else if (key == "arquivos")
                {
                    g.DrawRectangle(p, x + 1.5f, y + 2f, sz - 3f, sz - 4f);
                    g.DrawLine(p, x + 1.5f, y + 5.2f, x + sz - 1.5f, y + 5.2f);
                    g.DrawLine(p, x + sz * 0.38f, y + 7.6f, x + sz * 0.62f, y + 7.6f);
                }
                else if (key == "adobe")
                {
                    float cx = x + sz * 0.5f;
                    float cy = y + sz * 0.5f;
                    g.DrawPolygon(p, new PointF[]
                    {
                        new PointF(cx, y + 1.2f),
                        new PointF(x + sz - 1.5f, cy),
                        new PointF(cx, y + sz - 1.2f),
                        new PointF(x + 1.5f, cy)
                    });
                }
                else if (key == "dev")
                {
                    float cy = y + sz * 0.5f;
                    g.DrawLines(p, new PointF[] { new PointF(x + 4.2f, y + 2.5f), new PointF(x + 1.4f, cy), new PointF(x + 4.2f, y + sz - 2.5f) });
                    g.DrawLines(p, new PointF[] { new PointF(x + sz - 4.2f, y + 2.5f), new PointF(x + sz - 1.4f, cy), new PointF(x + sz - 4.2f, y + sz - 2.5f) });
                    g.DrawLine(p, x + sz * 0.58f, y + 2.0f, x + sz * 0.42f, y + sz - 2.0f);
                }
                else
                {
                    g.DrawArc(p, x + 1.0f, y + 4.8f, 4.6f, 4.6f, 90, 180);
                    g.DrawArc(p, x + 2.8f, y + 2.2f, 5.6f, 5.6f, 185, 165);
                    g.DrawArc(p, x + 6.4f, y + 4.8f, 4.6f, 4.6f, 270, 180);
                    g.DrawLine(p, x + 3.2f, y + 9.4f, x + 8.8f, y + 9.4f);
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

    enum IconKind
    {
        Paste,
        Formats,
        Batch,
        FolderPick,
        FolderOpen,
        FilePick,
        Trash,
        Refresh,
        Terminal,
        Sliders,
        SameFolder,
        MuteAudio,
        NormalizeAudio,
        VerifyCheck,
        History,
        Gear
    }

    // Compact CRM-style vector icon button with smooth hover/press feedback and accessible label
    class IconButton : Control
    {
        private readonly IconKind _kind;
        private bool _hover = false;
        private bool _pressed = false;
        private bool _isActive = false;
        private bool _isGhost = false;
        private float _hoverAmt = 0f;
        private float _pressAmt = 0f;
        private readonly System.Windows.Forms.Timer _animTimer;

        public IconButton(IconKind kind, string accessibleName)
        {
            _kind = kind;
            AccessibleName = accessibleName;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            Size = new Size(34, 34);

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

        public bool IsActive
        {
            get { return _isActive; }
            set { if (_isActive != value) { _isActive = value; Invalidate(); } }
        }

        public bool IsGhost
        {
            get { return _isGhost; }
            set { if (_isGhost != value) { _isGhost = value; Invalidate(); } }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; _animTimer.Start(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; _animTimer.Start(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; _animTimer.Start(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; _animTimer.Start(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            float shrink = 1.2f * _pressAmt;
            RectangleF rect = new RectangleF(0.5f + shrink, 0.5f + shrink, Width - 1.5f - (shrink * 2f), Height - 1.5f - (shrink * 2f));
            float radius = 8f;

            Color bg;
            Color border;
            Color fg;

            if (!Enabled)
            {
                bg = _isGhost ? Color.Transparent : Color.FromArgb(110, 18, 18, 24);
                border = _isGhost ? Color.Transparent : Color.FromArgb(18, 255, 255, 255);
                fg = Color.FromArgb(85, 85, 96);
            }
            else if (_isActive)
            {
                bg = MotionEase.LerpColor(Color.FromArgb(52, 225, 29, 59), Color.FromArgb(74, 225, 29, 59), _hoverAmt);
                border = BrandTheme.Accent;
                fg = BrandTheme.Foreground;
            }
            else if (_isGhost)
            {
                bg = Color.FromArgb((int)(28 * _hoverAmt), 255, 255, 255);
                border = Color.FromArgb((int)(34 * _hoverAmt), 255, 255, 255);
                fg = MotionEase.LerpColor(BrandTheme.MutedForeground, BrandTheme.Foreground, _hoverAmt);
            }
            else
            {
                bg = MotionEase.LerpColor(BrandTheme.Surface, BrandTheme.SecondaryHover, _hoverAmt);
                border = MotionEase.LerpColor(BrandTheme.Border, Color.FromArgb(110, 255, 255, 255), _hoverAmt);
                fg = MotionEase.LerpColor(Color.FromArgb(220, 222, 230), BrandTheme.Foreground, _hoverAmt);
            }

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, radius))
            {
                if (bg.A > 0)
                {
                    using (SolidBrush sb = new SolidBrush(bg)) g.FillPath(sb, path);
                }
                if (border.A > 0)
                {
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
            }

            DrawIconGlyph(g, rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f, fg);
        }

        private void DrawIconGlyph(Graphics g, float cx, float cy, Color col)
        {
            using (Pen p = new Pen(col, 1.55f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                switch (_kind)
                {
                    case IconKind.Paste:
                        // Clipboard icon
                        g.DrawRectangle(p, cx - 5f, cy - 5.5f, 10f, 12f);
                        g.DrawRectangle(p, cx - 2.5f, cy - 7.5f, 5f, 2.5f);
                        g.DrawLine(p, cx - 2.5f, cy - 0.5f, cx + 2.5f, cy - 0.5f);
                        g.DrawLine(p, cx - 2.5f, cy + 2.8f, cx + 1.5f, cy + 2.8f);
                        break;

                    case IconKind.Formats:
                        // Equalizer / Stream sliders
                        g.DrawLine(p, cx - 6f, cy - 4f, cx + 6f, cy - 4f);
                        g.DrawLine(p, cx - 6f, cy, cx + 6f, cy);
                        g.DrawLine(p, cx - 6f, cy + 4f, cx + 6f, cy + 4f);
                        using (SolidBrush b = new SolidBrush(col))
                        {
                            g.FillEllipse(b, cx - 3.5f, cy - 6f, 4f, 4f);
                            g.FillEllipse(b, cx + 1.0f, cy - 2f, 4f, 4f);
                            g.FillEllipse(b, cx - 2.0f, cy + 2f, 4f, 4f);
                        }
                        break;

                    case IconKind.Batch:
                        // Queue / Multi-link list
                        g.DrawLine(p, cx - 2f, cy - 4f, cx + 6f, cy - 4f);
                        g.DrawLine(p, cx - 2f, cy, cx + 6f, cy);
                        g.DrawLine(p, cx - 2f, cy + 4f, cx + 6f, cy + 4f);
                        using (SolidBrush b = new SolidBrush(col))
                        {
                            g.FillEllipse(b, cx - 6f, cy - 5.2f, 2.4f, 2.4f);
                            g.FillEllipse(b, cx - 6f, cy - 1.2f, 2.4f, 2.4f);
                            g.FillEllipse(b, cx - 6f, cy + 2.8f, 2.4f, 2.4f);
                        }
                        break;

                    case IconKind.FolderPick:
                        // Folder outline
                        g.DrawPolygon(p, new PointF[]
                        {
                            new PointF(cx - 6.5f, cy - 4.5f),
                            new PointF(cx - 1.5f, cy - 4.5f),
                            new PointF(cx + 0.2f, cy - 2.5f),
                            new PointF(cx + 6.5f, cy - 2.5f),
                            new PointF(cx + 6.5f, cy + 5.2f),
                            new PointF(cx - 6.5f, cy + 5.2f)
                        });
                        break;

                    case IconKind.FolderOpen:
                        // Folder + external open arrow
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx + 1f, cy - 3.2f),
                            new PointF(cx - 1f, cy - 5.2f),
                            new PointF(cx - 6.5f, cy - 5.2f),
                            new PointF(cx - 6.5f, cy + 5.2f),
                            new PointF(cx + 5.5f, cy + 5.2f),
                            new PointF(cx + 5.5f, cy + 1f)
                        });
                        g.DrawLine(p, cx + 0.5f, cy + 0.5f, cx + 6.2f, cy - 5.2f);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx + 2.2f, cy - 5.2f),
                            new PointF(cx + 6.2f, cy - 5.2f),
                            new PointF(cx + 6.2f, cy - 1.2f)
                        });
                        break;

                    case IconKind.FilePick:
                        // Media file with +
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - 5f, cy - 6.5f),
                            new PointF(cx + 1.5f, cy - 6.5f),
                            new PointF(cx + 5f, cy - 3f),
                            new PointF(cx + 5f, cy + 6.5f),
                            new PointF(cx - 5f, cy + 6.5f),
                            new PointF(cx - 5f, cy - 6.5f)
                        });
                        g.DrawLine(p, cx, cy - 1f, cx, cy + 3.5f);
                        g.DrawLine(p, cx - 2.2f, cy + 1.2f, cx + 2.2f, cy + 1.2f);
                        break;

                    case IconKind.Trash:
                        // Trash bin
                        g.DrawLine(p, cx - 5.5f, cy - 4.2f, cx + 5.5f, cy - 4.2f);
                        g.DrawLine(p, cx - 2f, cy - 6.2f, cx + 2f, cy - 6.2f);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - 4.2f, cy - 4.2f),
                            new PointF(cx - 3.6f, cy + 5.8f),
                            new PointF(cx + 3.6f, cy + 5.8f),
                            new PointF(cx + 4.2f, cy - 4.2f)
                        });
                        g.DrawLine(p, cx - 1.4f, cy - 1.2f, cx - 1.4f, cy + 3.0f);
                        g.DrawLine(p, cx + 1.4f, cy - 1.2f, cx + 1.4f, cy + 3.0f);
                        break;

                    case IconKind.Refresh:
                        // Circular refresh arrow
                        g.DrawArc(p, cx - 5.5f, cy - 5.5f, 11f, 11f, 35, 290);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx + 2.2f, cy - 5.5f),
                            new PointF(cx + 5.5f, cy - 5.2f),
                            new PointF(cx + 4.8f, cy - 2.0f)
                        });
                        break;

                    case IconKind.Terminal:
                        // Terminal >_
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - 5.5f, cy - 3.5f),
                            new PointF(cx - 1.5f, cy),
                            new PointF(cx - 5.5f, cy + 3.5f)
                        });
                        g.DrawLine(p, cx + 0.5f, cy + 3.5f, cx + 5.8f, cy + 3.5f);
                        break;

                    case IconKind.Sliders:
                        // Tune / Settings icon
                        g.DrawLine(p, cx - 5.5f, cy - 3f, cx + 5.5f, cy - 3f);
                        g.DrawLine(p, cx - 5.5f, cy + 3f, cx + 5.5f, cy + 3f);
                        using (SolidBrush b = new SolidBrush(col))
                        {
                            g.FillEllipse(b, cx - 3.5f, cy - 5f, 4f, 4f);
                            g.FillEllipse(b, cx + 0.5f, cy + 1f, 4f, 4f);
                        }
                        break;

                    case IconKind.SameFolder:
                        // Link / Anchor to original file folder
                        g.DrawArc(p, cx - 6.5f, cy - 3.2f, 6.4f, 6.4f, 90, 180);
                        g.DrawArc(p, cx + 0.1f, cy - 3.2f, 6.4f, 6.4f, 270, 180);
                        g.DrawLine(p, cx - 3.3f, cy - 3.2f, cx + 3.3f, cy - 3.2f);
                        g.DrawLine(p, cx - 3.3f, cy + 3.2f, cx + 3.3f, cy + 3.2f);
                        g.DrawLine(p, cx - 2.2f, cy, cx + 2.2f, cy);
                        break;

                    case IconKind.MuteAudio:
                        // Speaker with X
                        g.DrawPolygon(p, new PointF[]
                        {
                            new PointF(cx - 6.2f, cy - 2.2f),
                            new PointF(cx - 3.4f, cy - 2.2f),
                            new PointF(cx - 0.5f, cy - 5.2f),
                            new PointF(cx - 0.5f, cy + 5.2f),
                            new PointF(cx - 3.4f, cy + 2.2f),
                            new PointF(cx - 6.2f, cy + 2.2f)
                        });
                        g.DrawLine(p, cx + 2.0f, cy - 2.5f, cx + 6.5f, cy + 2.5f);
                        g.DrawLine(p, cx + 6.5f, cy - 2.5f, cx + 2.0f, cy + 2.5f);
                        break;

                    case IconKind.NormalizeAudio:
                        // Audio equalizer / loudnorm waves
                        g.DrawLine(p, cx - 5.5f, cy - 1.8f, cx - 5.5f, cy + 1.8f);
                        g.DrawLine(p, cx - 2.8f, cy - 4.8f, cx - 2.8f, cy + 4.8f);
                        g.DrawLine(p, cx, cy - 3.2f, cx, cy + 3.2f);
                        g.DrawLine(p, cx + 2.8f, cy - 5.6f, cx + 2.8f, cy + 5.6f);
                        g.DrawLine(p, cx + 5.5f, cy - 2.2f, cx + 5.5f, cy + 2.2f);
                        break;

                    case IconKind.VerifyCheck:
                        // Shield with checkmark (integrity verification)
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx, cy - 6.8f),
                            new PointF(cx + 5.6f, cy - 4.4f),
                            new PointF(cx + 5.2f, cy + 1.2f),
                            new PointF(cx, cy + 6.6f),
                            new PointF(cx - 5.2f, cy + 1.2f),
                            new PointF(cx - 5.6f, cy - 4.4f),
                            new PointF(cx, cy - 6.8f)
                        });
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx - 2.5f, cy + 0.2f),
                            new PointF(cx - 0.5f, cy + 2.2f),
                            new PointF(cx + 2.8f, cy - 1.6f)
                        });
                        break;

                    case IconKind.History:
                        // Clock circle + hands (recent links history)
                        g.DrawEllipse(p, cx - 6.0f, cy - 6.0f, 12.0f, 12.0f);
                        g.DrawLines(p, new PointF[]
                        {
                            new PointF(cx, cy - 3.4f),
                            new PointF(cx, cy + 0.2f),
                            new PointF(cx + 2.8f, cy + 1.8f)
                        });
                        break;

                    case IconKind.Gear:
                        // Minimalist settings gear
                        g.DrawEllipse(p, cx - 2.4f, cy - 2.4f, 4.8f, 4.8f);
                        g.DrawEllipse(p, cx - 5.2f, cy - 5.2f, 10.4f, 10.4f);
                        for (int t = 0; t < 8; t++)
                        {
                            double ang = t * Math.PI / 4.0;
                            float x1 = cx + (float)(Math.Cos(ang) * 5.2);
                            float y1 = cy + (float)(Math.Sin(ang) * 5.2);
                            float x2 = cx + (float)(Math.Cos(ang) * 6.9);
                            float y2 = cy + (float)(Math.Sin(ang) * 6.9);
                            g.DrawLine(p, x1, y1, x2, y2);
                        }
                        break;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
            base.Dispose(disposing);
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

    // Compact selectable chip button (used for Quality presets & FPS/Rotation quick toggles)
    class ChipButton : Control
    {
        private bool _hover = false;
        private bool _pressed = false;
        private bool _isActive = false;
        private readonly Font _font;

        public ChipButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            _font = BrandAssets.CreateBodyFont(8.1f, FontStyle.Bold);
            Size = new Size(56, 30);
        }

        public bool IsActive
        {
            get { return _isActive; }
            set { if (_isActive != value) { _isActive = value; Invalidate(); } }
        }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            CrmBackdropRenderer.PaintBackdropBehind(this, g);

            float shrink = _pressed ? 0.9f : 0f;
            RectangleF rect = new RectangleF(0.5f + shrink, 0.5f + shrink, Width - 1.5f - (shrink * 2f), Height - 1.5f - (shrink * 2f));
            float radius = 8f;

            Color bg;
            Color border;
            Color fg;

            if (!Enabled)
            {
                bg = Color.FromArgb(110, 18, 18, 24);
                border = Color.FromArgb(18, 255, 255, 255);
                fg = Color.FromArgb(85, 85, 96);
            }
            else if (_isActive)
            {
                bg = _hover ? Color.FromArgb(76, 225, 29, 59) : Color.FromArgb(56, 225, 29, 59);
                border = BrandTheme.Accent;
                fg = BrandTheme.Foreground;
            }
            else
            {
                bg = _hover ? BrandTheme.SecondaryHover : BrandTheme.Surface;
                border = _hover ? Color.FromArgb(95, 255, 255, 255) : BrandTheme.Border;
                fg = _hover ? BrandTheme.Foreground : BrandTheme.MutedForeground;
            }

            using (GraphicsPath path = BrandAssets.CreateRoundedRect(rect, radius))
            using (SolidBrush sb = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(sb, path);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(g, Text, _font, new Rectangle(2, 0, Width - 4, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) _font.Dispose();
            base.Dispose(disposing);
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
