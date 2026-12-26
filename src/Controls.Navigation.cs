using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YtDlpSimple
{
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
            AccessibleRole = AccessibleRole.PageTabList;
            AccessibleName = "Abas principais";
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            _activeFont = BrandAssets.CreateBodyFont(8.6f, FontStyle.Bold);
            _inactiveFont = BrandAssets.CreateBodyFont(8.6f, FontStyle.Regular);

            _animTimer = new System.Windows.Forms.Timer();
            _animTimer.Interval = 16; // ~60fps
            _animTimer.Tick += OnAnimTick;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Home || keyData == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _labels == null || _labels.Length <= 1) return;
            if (e.KeyCode == Keys.Right) { e.Handled = true; SelectIndex((_selectedIndex + 1) % _labels.Length, true); }
            else if (e.KeyCode == Keys.Left) { e.Handled = true; SelectIndex((_selectedIndex - 1 + _labels.Length) % _labels.Length, true); }
            else if (e.KeyCode == Keys.Home) { e.Handled = true; SelectIndex(0, true); }
            else if (e.KeyCode == Keys.End) { e.Handled = true; SelectIndex(_labels.Length - 1, true); }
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
                Color.FromArgb(72, 73, 88),
                Color.FromArgb(47, 48, 61),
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
                bool showIcon = seg.Width >= textSz.Width + 27f;
                float iconSize = showIcon ? 12f : 0f;
                float iconGap = showIcon ? 7f : 0f;
                float totalW = iconSize + iconGap + textSz.Width;
                float startX = seg.X + (seg.Width - totalW) / 2f;
                float centerY = seg.Y + seg.Height / 2f;

                if (showIcon) DrawSegmentIcon(g, _labels[i], startX, centerY - iconSize / 2f, iconSize, active ? BrandTheme.ErrorText : fg);

                TextRenderer.DrawText(g, _labels[i], useFont,
                    new Rectangle((int)Math.Round(startX + iconSize + iconGap), (int)Math.Round(seg.Y), textSz.Width + 4, (int)Math.Round(seg.Height)),
                    fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -2, -2), BrandTheme.Foreground, BrandTheme.Background);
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
}
