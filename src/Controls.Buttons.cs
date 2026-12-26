using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace YtDlpSimple
{
    enum PillButtonStyle
    {
        Accent,
        Secondary,
        OutlineDanger,
        Ghost,
        TabActive,
        TabInactive
    }

    abstract class ActionControl : Control
    {
        protected ActionControl()
        {
            AccessibleRole = AccessibleRole.PushButton;
            TabStop = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Modifiers != Keys.None || (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter)) return;
            e.SuppressKeyPress = true;
            if (Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected sealed override void OnPaint(PaintEventArgs e)
        {
            PaintButton(e);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4),
                    BrandTheme.Foreground, BrandTheme.Background);
        }

        protected abstract void PaintButton(PaintEventArgs e);
    }

    abstract class AnimatedButton : ActionControl
    {
        private bool _hover = false;
        private bool _pressed = false;
        protected float _hoverAmt = 0f;
        protected float _pressAmt = 0f;
        private readonly System.Windows.Forms.Timer _animTimer;

        protected AnimatedButton()
        {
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

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; _animTimer.Start(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; _animTimer.Start(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; _animTimer.Start(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; _animTimer.Start(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null) { _animTimer.Stop(); _animTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }

    class PillButton : AnimatedButton
    {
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

        protected override void PaintButton(PaintEventArgs e)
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
                border = BrandTheme.ErrorText;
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
            float radius = Math.Min(10f, rect.Height / 2f);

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
                if (_customFont != null) _customFont.Dispose();
            }
            base.Dispose(disposing);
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
        Gear,
        Chevron
    }

    // Compact CRM-style vector icon button with smooth hover/press feedback and accessible label
    class IconButton : AnimatedButton
    {
        private readonly IconKind _kind;
        private bool _isActive = false;
        private bool _isGhost = false;

        public IconButton(IconKind kind, string accessibleName)
        {
            _kind = kind;
            AccessibleName = accessibleName;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = BrandTheme.Background;
            Size = new Size(34, 34);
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

        protected override void PaintButton(PaintEventArgs e)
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
            else if (_isActive && _kind != IconKind.Chevron)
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
                    case IconKind.Chevron:
                        float dx = Width * 0.16f;
                        float dy = (_isActive ? -1f : 1f) * dx / 2f;
                        g.DrawLines(p, new[] { new PointF(cx - dx, cy - dy),
                            new PointF(cx, cy + dy), new PointF(cx + dx, cy - dy) });
                        break;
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

    }

    // Compact selectable chip button (used for Quality presets & FPS/Rotation quick toggles)
    class ChipButton : ActionControl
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

        protected override void PaintButton(PaintEventArgs e)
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
                bg = _hover ? Color.FromArgb(76, 225, 29, 59) : Color.FromArgb(86, 225, 29, 59);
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
}
