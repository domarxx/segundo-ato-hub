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
using System.Xml;

namespace YtDlpSimple
{
    static class BrandTheme
    {
        // Exact Site Segundo Ato palette (src/index.css + logo2ato.svg)
        public static readonly Color Background = Color.FromArgb(0, 0, 0);
        public static readonly Color HeaderBg = Color.FromArgb(10, 10, 10);
        public static readonly Color Surface = Color.FromArgb(20, 20, 20);
        public static readonly Color SurfaceElevated = Color.FromArgb(14, 14, 14);
        public static readonly Color Secondary = Color.FromArgb(30, 30, 30);
        public static readonly Color SecondaryHover = Color.FromArgb(42, 42, 42);
        public static readonly Color Border = Color.FromArgb(46, 46, 46);
        public static readonly Color BorderSubtle = Color.FromArgb(32, 32, 32);
        public static readonly Color Foreground = Color.FromArgb(250, 250, 250);
        public static readonly Color MutedForeground = Color.FromArgb(153, 153, 153);
        public static readonly Color Accent = Color.FromArgb(225, 29, 59); // #E11D3B
        public static readonly Color AccentHover = Color.FromArgb(200, 22, 50);
        public static readonly Color AccentPressed = Color.FromArgb(172, 18, 42);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);
        public static readonly Color ErrorText = Color.FromArgb(255, 92, 114);
        public static readonly Color LogBg = Color.FromArgb(11, 11, 11);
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
        private static IntPtr _fontMemPtr = IntPtr.Zero;

        private static List<GraphicsPath> _officialLogoWhitePaths = new List<GraphicsPath>();
        private static GraphicsPath _officialLogoRedMarkPath = null;
        public const float OfficialLogoViewW = 834.59f;
        public const float OfficialLogoViewH = 302.85f;
        public const float OfficialLogoPivotX = 777.9f;
        public const float OfficialLogoPivotY = 87.9f;

        private static bool _initialized = false;

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    foreach (FontFamily ff in ifc.Families)
                    {
                        if (string.Equals(ff.Name, "Poppins", StringComparison.OrdinalIgnoreCase))
                        {
                            _bodyFontName = ff.Name;
                            break;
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

            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream stream = asm.GetManifestResourceStream("SegundoAto_Negativo_Alt.svg"))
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
                            bool isRedMark = (cls == "st1") || (node.ParentNode != null && node.ParentNode.Attributes != null && node.ParentNode.Attributes["id"] != null && node.ParentNode.Attributes["id"].Value == "o1");
                            GraphicsPath gp = SvgPathParser.Parse(d);
                            if (isRedMark) _officialLogoRedMarkPath = gp;
                            else _officialLogoWhitePaths.Add(gp);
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
            try { return new Font(_bodyFontName, sizePt, style, GraphicsUnit.Point); }
            catch { return new Font("Segoe UI", sizePt, style, GraphicsUnit.Point); }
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

            using (SolidBrush whiteBrush = new SolidBrush(BrandTheme.Foreground))
            {
                foreach (GraphicsPath p in _officialLogoWhitePaths)
                {
                    g.FillPath(whiteBrush, p);
                }
            }

            GraphicsState markState = g.Save();
            g.TranslateTransform(OfficialLogoPivotX, OfficialLogoPivotY);
            g.RotateTransform(markAngleDeg);
            g.TranslateTransform(-OfficialLogoPivotX, -OfficialLogoPivotY);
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
