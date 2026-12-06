using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;

namespace YtDlpSimple
{
    static class BrandTheme
    {
        // Exact Site Segundo Ato /crm palette (CrmGlassBackdrop + index.css)
        public static readonly Color Background = Color.FromArgb(5, 5, 7);                 // #050507
        public static readonly Color HeaderBg = Color.FromArgb(170, 8, 8, 11);             // rgba(8,8,11,0.67)
        public static readonly Color Surface = Color.FromArgb(182, 16, 16, 22);            // glass input/card
        public static readonly Color SurfaceSolid = Color.FromArgb(16, 16, 22);            // TextBox inner fill
        public static readonly Color SurfaceElevated = Color.FromArgb(168, 14, 14, 20);    // glass panel
        public static readonly Color Secondary = Color.FromArgb(175, 24, 24, 32);
        public static readonly Color SecondaryHover = Color.FromArgb(205, 36, 36, 46);
        public static readonly Color Border = Color.FromArgb(38, 255, 255, 255);           // rgba(255,255,255,0.15)
        public static readonly Color BorderSubtle = Color.FromArgb(26, 255, 255, 255);     // rgba(255,255,255,0.10)
        public static readonly Color TopHighlight = Color.FromArgb(32, 255, 255, 255);     // inset 0 1px 0 rgba(255,255,255,0.12)
        public static readonly Color Foreground = Color.FromArgb(250, 250, 250);
        public static readonly Color MutedForeground = Color.FromArgb(168, 170, 180);
        public static readonly Color Accent = Color.FromArgb(225, 29, 59);                 // #E11D3B
        public static readonly Color AccentHover = Color.FromArgb(200, 22, 50);
        public static readonly Color AccentPressed = Color.FromArgb(172, 18, 42);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);
        public static readonly Color ErrorText = Color.FromArgb(255, 92, 114);
        public static readonly Color LogBg = Color.FromArgb(10, 10, 14);
        public static readonly Color GlassCardTop = Color.FromArgb(158, 20, 20, 26);
        public static readonly Color GlassCardBottom = Color.FromArgb(188, 10, 10, 14);

        public static LinearGradientBrush CreateGlassCardBrush(RectangleF rect)
        {
            LinearGradientBrush brush = new LinearGradientBrush(
                rect,
                GlassCardTop,
                GlassCardBottom,
                LinearGradientMode.Vertical);
            brush.WrapMode = WrapMode.TileFlipXY;
            return brush;
        }
    }

    interface IBackdropHost
    {
        Bitmap GetBackdropBitmap();
    }

    static class CrmBackdropRenderer
    {
        // Renders the exact Site Segundo Ato /crm Raycast-style glass backdrop:
        // #050507 base + crimson/petrol radial bloom + -34deg fluted glass + radial veil + film grain
        public static Bitmap Render(int width, int height, bool strongerBloom)
        {
            int w = Math.Max(16, width);
            int h = Math.Max(16, height);
            Bitmap bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                // 1. Base #050507
                g.Clear(BrandTheme.Background);

                float bloomAlpha = strongerBloom ? 0.50f : 0.25f;

                // 2. Bloom layers (ultra-discreet, calm crimson + petrol whisper matching /crm dashboard)
                DrawRadialBlob(g, w * 0.48f, h * 0.56f, w * 0.56f, h * 0.56f,
                    Color.FromArgb((int)(140 * bloomAlpha), 170, 14, 38),
                    Color.FromArgb((int)(58 * bloomAlpha), 105, 10, 26));

                DrawRadialBlob(g, w * 0.56f, h * 0.44f, w * 0.44f, h * 0.48f,
                    Color.FromArgb((int)(122 * bloomAlpha), 225, 38, 68),
                    Color.FromArgb((int)(64 * bloomAlpha), 175, 20, 44));

                DrawRadialBlob(g, w * 0.74f, h * 0.48f, w * 0.40f, h * 0.46f,
                    Color.FromArgb((int)(100 * bloomAlpha), 14, 34, 54),
                    Color.FromArgb((int)(38 * bloomAlpha), 10, 20, 34));

                DrawRadialBlob(g, w * 0.28f, h * 0.66f, w * 0.34f, h * 0.38f,
                    Color.FromArgb((int)(64 * bloomAlpha), 140, 16, 36),
                    Color.FromArgb((int)(20 * bloomAlpha), 90, 10, 22));

                // 3. Wide, silky fluted glass ribs (-34 deg)
                DrawFlutes(g, w, h, strongerBloom ? 0.85f : 0.76f);

                // 4. Deep radial veil for a calm, near-#050507 dashboard surface
                DrawRadialVeil(g, w, h, strongerBloom);
            }

            // 5. Imperceptibly fine monochrome grain
            ApplyFilmGrain(bmp, 1);

            return bmp;
        }

        private static void DrawRadialBlob(Graphics g, float cx, float cy, float rx, float ry, Color centerCol, Color midCol)
        {
            RectangleF rect = new RectangleF(cx - rx, cy - ry, rx * 2f, ry * 2f);
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterPoint = new PointF(cx, cy);
                    ColorBlend cb = new ColorBlend(3);
                    cb.Positions = new float[] { 0.0f, 0.48f, 1.0f };
                    cb.Colors = new Color[] { Color.FromArgb(0, midCol), midCol, centerCol };
                    pgb.InterpolationColors = cb;
                    g.FillPath(pgb, path);
                }
            }
        }

        private static void DrawFlutes(Graphics g, int w, int h, float opacity)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(w * 0.5f, h * 0.5f);
            g.RotateTransform(-34f);

            float diag = (float)Math.Sqrt((w * w) + (h * h)) * 1.45f;
            float stripeW = 148f;
            float startX = -diag * 0.65f;
            float endX = diag * 0.65f;

            using (LinearGradientBrush fluteBrush = new LinearGradientBrush(
                new PointF(0f, 0f), new PointF(stripeW, 0f),
                Color.FromArgb((int)(210 * opacity), 4, 5, 9),
                Color.FromArgb((int)(210 * opacity), 4, 5, 9)))
            {
                ColorBlend cb = new ColorBlend(5);
                cb.Positions = new float[] { 0.0f, 0.32f, 0.52f, 0.72f, 1.0f };
                cb.Colors = new Color[]
                {
                    Color.FromArgb((int)(210 * opacity), 4, 5, 9),
                    Color.FromArgb((int)(46 * opacity), 4, 5, 9),
                    Color.FromArgb((int)(16 * opacity), 255, 96, 118),
                    Color.FromArgb((int)(62 * opacity), 4, 5, 9),
                    Color.FromArgb((int)(210 * opacity), 4, 5, 9)
                };
                fluteBrush.InterpolationColors = cb;
                fluteBrush.WrapMode = WrapMode.Tile;

                g.FillRectangle(fluteBrush, startX, -diag * 0.65f, endX - startX, diag * 1.3f);
            }

            g.Restore(st);
        }

        private static void DrawRadialVeil(Graphics g, int w, int h, bool strongerBloom)
        {
            float cx = w * 0.5f;
            float cy = h * 0.44f;
            float rx = w * 0.76f;
            float ry = h * 0.76f;
            RectangleF rect = new RectangleF(cx - rx, cy - ry, rx * 2f, ry * 2f);

            int centerA = strongerBloom ? 72 : 126;
            int midA = strongerBloom ? 168 : 206;
            int edgeA = strongerBloom ? 238 : 249;

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterPoint = new PointF(cx, cy);
                    ColorBlend cb = new ColorBlend(3);
                    cb.Positions = new float[] { 0.0f, 0.42f, 1.0f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(edgeA, 5, 5, 8),
                        Color.FromArgb(midA, 5, 5, 8),
                        Color.FromArgb(centerA, 5, 5, 8)
                    };
                    pgb.InterpolationColors = cb;
                    g.FillRectangle(pgb, 0, 0, w, h);
                }
            }
        }

        private static void ApplyFilmGrain(Bitmap bmp, int amplitude)
        {
            try
            {
                Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                System.Drawing.Imaging.BitmapData bd = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                int byteCount = Math.Abs(bd.Stride) * bmp.Height;
                byte[] pixels = new byte[byteCount];
                Marshal.Copy(bd.Scan0, pixels, 0, byteCount);

                uint seed = 0x5E60A701u;
                for (int i = 0; i < byteCount; i += 4)
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    int delta = (int)(seed % (uint)(amplitude * 2 + 1)) - amplitude;

                    int b = pixels[i] + delta;
                    int g = pixels[i + 1] + delta;
                    int r = pixels[i + 2] + delta;

                    pixels[i] = (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
                    pixels[i + 1] = (byte)(g < 0 ? 0 : (g > 255 ? 255 : g));
                    pixels[i + 2] = (byte)(r < 0 ? 0 : (r > 255 ? 255 : r));
                }

                Marshal.Copy(pixels, 0, bd.Scan0, byteCount);
                bmp.UnlockBits(bd);
            }
            catch { }
        }

        public static void PaintBackdropBehind(Control ctrl, Graphics g)
        {
            Form form = ctrl.FindForm();
            IBackdropHost host = form as IBackdropHost;
            Bitmap bg = host != null ? host.GetBackdropBitmap() : null;
            if (bg == null)
            {
                g.Clear(BrandTheme.Background);
                return;
            }

            Point offset = Point.Empty;
            Control cur = ctrl;
            while (cur != null && cur != form)
            {
                offset.X += cur.Left;
                offset.Y += cur.Top;
                cur = cur.Parent;
            }

            Rectangle destRect = new Rectangle(0, 0, ctrl.Width, ctrl.Height);
            Rectangle srcRect = new Rectangle(offset.X, offset.Y, ctrl.Width, ctrl.Height);

            GraphicsState savedState = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.None;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(bg, destRect, srcRect, GraphicsUnit.Pixel);

                g.CompositingMode = CompositingMode.SourceOver;

                // Composite ALL ancestor GlassPanel cards (outermost -> innermost) so nested cards & controls have zero seams
                List<GlassPanel> glassAncestors = new List<GlassPanel>();
                Control ancestor = ctrl.Parent;
                while (ancestor != null && ancestor != form)
                {
                    GlassPanel gp = ancestor as GlassPanel;
                    if (gp != null && gp.DrawGlassCard) glassAncestors.Add(gp);
                    ancestor = ancestor.Parent;
                }

                for (int i = glassAncestors.Count - 1; i >= 0; i--)
                {
                    GlassPanel gp = glassAncestors[i];
                    Point rel = Point.Empty;
                    Control p = ctrl;
                    while (p != null && p != gp)
                    {
                        rel.X += p.Left;
                        rel.Y += p.Top;
                        p = p.Parent;
                    }
                    RectangleF cardRect = new RectangleF(0.5f - rel.X, 0.5f - rel.Y, gp.Width - 1.5f, gp.Height - 1.5f);
                    using (LinearGradientBrush cardFill = BrandTheme.CreateGlassCardBrush(cardRect))
                    {
                        g.FillRectangle(cardFill, 0, 0, ctrl.Width, ctrl.Height);
                    }
                }
            }
            finally
            {
                g.Restore(savedState);
            }
        }
    }

    // Exact easing curves from Site Segundo Ato (index.css + CrmElasticSegmented.tsx)
    static class MotionEase
    {
        // cubic-bezier(0.22, 1, 0.36, 1) — stretch stage
        public static float OutQuintSoft(float t)
        {
            t = Clamp01(t);
            return 1f - (float)Math.Pow(1f - t, 3.6);
        }

        // cubic-bezier(0.23, 1, 0.32, 1) — Emil Kowalski --ease-out
        public static float EaseOut(float t)
        {
            t = Clamp01(t);
            return 1f - (float)Math.Pow(1f - t, 4.0);
        }

        // cubic-bezier(0.32, 0.72, 0, 1) — --ease-drawer
        public static float EaseDrawer(float t)
        {
            t = Clamp01(t);
            return 1f - (float)Math.Pow(1f - t, 3.2);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        public static Color LerpColor(Color a, Color b, float t)
        {
            t = Clamp01(t);
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }

    static class SvgPathParser
    {
        private static readonly Regex TokenRegex = new Regex(
            @"[MmLlHhVvCcSsZz]|[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?",
            RegexOptions.Compiled);

        public static GraphicsPath Parse(string d)
        {
            GraphicsPath path = new GraphicsPath(FillMode.Alternate);
            if (string.IsNullOrEmpty(d)) return path;

            MatchCollection matches = TokenRegex.Matches(d);
            List<string> tokens = new List<string>(matches.Count);
            foreach (Match m in matches) tokens.Add(m.Value);

            int i = 0;
            char cmd = ' ';
            char prevCmd = ' ';
            float cx = 0f, cy = 0f;
            float sx = 0f, sy = 0f;
            float prevCtrlX = 0f, prevCtrlY = 0f;

            while (i < tokens.Count)
            {
                string tok = tokens[i];
                if (tok.Length == 1 && char.IsLetter(tok[0]))
                {
                    cmd = tok[0];
                    i++;
                    if (cmd == 'Z' || cmd == 'z')
                    {
                        path.CloseFigure();
                        cx = sx;
                        cy = sy;
                        prevCmd = cmd;
                        continue;
                    }
                }
                else
                {
                    if (cmd == 'M') cmd = 'L';
                    else if (cmd == 'm') cmd = 'l';
                }

                switch (cmd)
                {
                    case 'M':
                    case 'm':
                    {
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'm') { x += cx; y += cy; }
                        path.StartFigure();
                        cx = x; cy = y;
                        sx = x; sy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'L':
                    case 'l':
                    {
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'l') { x += cx; y += cy; }
                        path.AddLine(cx, cy, x, y);
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'H':
                    case 'h':
                    {
                        float x = ReadFloat(tokens, ref i);
                        if (cmd == 'h') x += cx;
                        path.AddLine(cx, cy, x, cy);
                        cx = x;
                        prevCmd = cmd;
                        break;
                    }
                    case 'V':
                    case 'v':
                    {
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'v') y += cy;
                        path.AddLine(cx, cy, cx, y);
                        cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'C':
                    case 'c':
                    {
                        float x1 = ReadFloat(tokens, ref i);
                        float y1 = ReadFloat(tokens, ref i);
                        float x2 = ReadFloat(tokens, ref i);
                        float y2 = ReadFloat(tokens, ref i);
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 'c')
                        {
                            x1 += cx; y1 += cy;
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        prevCtrlX = x2; prevCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    case 'S':
                    case 's':
                    {
                        float x1, y1;
                        if (prevCmd == 'C' || prevCmd == 'c' || prevCmd == 'S' || prevCmd == 's')
                        {
                            x1 = 2f * cx - prevCtrlX;
                            y1 = 2f * cy - prevCtrlY;
                        }
                        else
                        {
                            x1 = cx;
                            y1 = cy;
                        }
                        float x2 = ReadFloat(tokens, ref i);
                        float y2 = ReadFloat(tokens, ref i);
                        float x = ReadFloat(tokens, ref i);
                        float y = ReadFloat(tokens, ref i);
                        if (cmd == 's')
                        {
                            x2 += cx; y2 += cy;
                            x += cx; y += cy;
                        }
                        path.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
                        prevCtrlX = x2; prevCtrlY = y2;
                        cx = x; cy = y;
                        prevCmd = cmd;
                        break;
                    }
                    default:
                        i++;
                        break;
                }
            }

            return path;
        }

        private static float ReadFloat(List<string> tokens, ref int idx)
        {
            if (idx >= tokens.Count) return 0f;
            float val;
            if (!float.TryParse(tokens[idx], NumberStyles.Float, CultureInfo.InvariantCulture, out val))
            {
                val = 0f;
            }
            idx++;
            return val;
        }
    }

    static class BrandAssets
    {
        private static PrivateFontCollection _pfc;
        private static FontFamily _urbanistFamily;
        private static string _bodyFontName = "Segoe UI";
        private static string _semiBoldFontName = "Segoe UI Semibold";
        private static bool _hasSemiBold = false;
        private static IntPtr _fontMemPtr = IntPtr.Zero;

        private static List<GraphicsPath> _officialLogoWhitePaths = new List<GraphicsPath>();
        private static GraphicsPath _officialLogoRedMarkPath = null;
        // Official horizontal 1-line SegundoAto_Negativo.svg (viewBox="468 449 990 152")
        public const float OfficialLogoViewX = 468f;
        public const float OfficialLogoViewY = 449f;
        public const float OfficialLogoViewW = 990f;
        public const float OfficialLogoViewH = 152f;
        private static float _officialLogoPivotX = 1123.5f;
        private static float _officialLogoPivotY = 523.5f;

        private static bool _initialized = false;

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            // Prefer native TrueType Segoe UI + Segoe UI Semibold (crisp hinting on Windows, avoids .otf CFF GDI+ jaggies)
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    foreach (FontFamily ff in ifc.Families)
                    {
                        if (string.Equals(ff.Name, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase))
                        {
                            _hasSemiBold = true;
                            _semiBoldFontName = ff.Name;
                        }
                    }
                }
            }
            catch { }

            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("Urbanist-Black.ttf"))
                {
                    if (stream != null)
                    {
                        byte[] data = new byte[stream.Length];
                        stream.Read(data, 0, data.Length);
                        _fontMemPtr = Marshal.AllocCoTaskMem(data.Length);
                        Marshal.Copy(data, 0, _fontMemPtr, data.Length);
                        _pfc = new PrivateFontCollection();
                        _pfc.AddMemoryFont(_fontMemPtr, data.Length);
                        if (_pfc.Families.Length > 0)
                        {
                            _urbanistFamily = _pfc.Families[0];
                        }
                    }
                }
            }
            catch { }

            // Load official horizontal 1-line SegundoAto_Negativo.svg from embedded resource
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("SegundoAto_Negativo.svg"))
                {
                    if (stream != null)
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.Load(stream);
                        XmlNodeList pathNodes = doc.GetElementsByTagName("path");
                        foreach (XmlNode node in pathNodes)
                        {
                            if (node.Attributes == null || node.Attributes["d"] == null) continue;
                            string d = node.Attributes["d"].Value;
                            string cls = node.Attributes["class"] != null ? node.Attributes["class"].Value : "";
                            string id = node.Attributes["id"] != null ? node.Attributes["id"].Value : "";
                            bool isRedMark = (cls == "st5") || (id.IndexOf("logo", StringComparison.OrdinalIgnoreCase) >= 0);
                            GraphicsPath gp = SvgPathParser.Parse(d);
                            if (isRedMark)
                            {
                                _officialLogoRedMarkPath = gp;
                                RectangleF b = gp.GetBounds();
                                _officialLogoPivotX = b.X + (b.Width / 2f);
                                _officialLogoPivotY = b.Y + (b.Height / 2f);
                            }
                            else
                            {
                                _officialLogoWhitePaths.Add(gp);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public static Font CreateDisplayFont(float sizePt)
        {
            if (_urbanistFamily != null)
            {
                try
                {
                    FontStyle style = _urbanistFamily.IsStyleAvailable(FontStyle.Regular)
                        ? FontStyle.Regular
                        : FontStyle.Bold;
                    return new Font(_urbanistFamily, sizePt, style, GraphicsUnit.Point);
                }
                catch { }
            }
            return new Font(_bodyFontName, sizePt, FontStyle.Bold, GraphicsUnit.Point);
        }

        public static Font CreateBodyFont(float sizePt, FontStyle style)
        {
            try
            {
                // Avoid synthetic bold thickening on dark UI (per /crm index.css rule)
                if (style == FontStyle.Bold && _hasSemiBold)
                {
                    return new Font(_semiBoldFontName, sizePt, FontStyle.Regular, GraphicsUnit.Point);
                }
                return new Font(_bodyFontName, sizePt, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font("Segoe UI", sizePt, style, GraphicsUnit.Point);
            }
        }

        public static void DrawOfficialLogo(Graphics g, float x, float y, float height, float markAngleDeg)
        {
            if (_officialLogoWhitePaths.Count == 0 || _officialLogoRedMarkPath == null)
            {
                DrawSegundoAtoMark(g, x + height / 2f, y + height / 2f, height, markAngleDeg, BrandTheme.Accent);
                return;
            }

            float scale = height / OfficialLogoViewH;
            GraphicsState outer = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-OfficialLogoViewX, -OfficialLogoViewY);

            using (SolidBrush whiteBrush = new SolidBrush(BrandTheme.Foreground))
            {
                foreach (GraphicsPath p in _officialLogoWhitePaths)
                {
                    g.FillPath(whiteBrush, p);
                }
            }

            GraphicsState markState = g.Save();
            g.TranslateTransform(_officialLogoPivotX, _officialLogoPivotY);
            g.RotateTransform(markAngleDeg);
            g.TranslateTransform(-_officialLogoPivotX, -_officialLogoPivotY);
            using (SolidBrush redBrush = new SolidBrush(BrandTheme.Accent))
            {
                g.FillPath(redBrush, _officialLogoRedMarkPath);
            }
            g.Restore(markState);

            g.Restore(outer);
        }

        public static GraphicsPath CreateSegundoAtoMarkPath()
        {
            return SvgPathParser.Parse(
                "M60.65.14c-15.23-1.04-29.29,3.99-40.04,12.88-1.69,1.4-1.23,4.1.83,4.86l12.67,4.65" +
                "c.78.29,1.4.9,1.68,1.68l4.22,11.49c.62,1.68,2.64,2.4,4.15,1.43,4.07-2.61,9.01-4,14.29-3.61," +
                "11.58.85,20.9,10.43,21.45,22.03.66,13.73-10.61,25-24.35,24.35-11.46-.55-20.96-9.61-22-21.03" +
                "-.34-3.69.19-7.22,1.4-10.41.25-.66.28-1.38.03-2.03l-5.75-15.67c-.29-.78-.9-1.4-1.68-1.68" +
                "l-14.41-5.29c-1.23-.45-2.6,0-3.34,1.08C2.76,35.21-.96,47.99.21,61.66c2.37,27.74,25.01,49.85," +
                "52.79,51.62,34.17,2.17,62.45-26.11,60.26-60.28C111.46,24.84,88.78,2.07,60.63.15h.02Z");
        }

        public static void DrawSegundoAtoMark(Graphics g, float centerX, float centerY, float size, float angleDeg, Color color)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(centerX, centerY);
            if (Math.Abs(angleDeg) > 0.01f) g.RotateTransform(angleDeg);
            float scale = size / 113.39f;
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-56.69f, -56.71f);

            using (GraphicsPath path = CreateSegundoAtoMarkPath())
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
            g.Restore(state);
        }

        public static Icon CreateWindowIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    DrawSegundoAtoMark(g, 16f, 16f, 28f, 0f, BrandTheme.Accent);
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { return SystemIcons.Application; }
        }

        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
