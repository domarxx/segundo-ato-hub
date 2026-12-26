$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$version = (Get-Content -Raw (Join-Path $root "VERSION")).Trim()
$info = Get-Content -Raw -Encoding UTF8 (Join-Path $root "src\AppInfo.cs")
if ($version -notmatch '^\d+\.\d+\.\d+$' -or !$info.Contains(('const string Version = "{0}";' -f $version))) {
    throw "Confira VERSION e AppInfo.Version: use a mesma versao MAJOR.MINOR.PATCH."
}
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Compilador C# (.NET Framework 4) não encontrado em: $csc"
}

$distDir = Join-Path $root "dist"
$assetsDir = Join-Path $root "assets"
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }

$fontFile = Join-Path $assetsDir "Urbanist-Black.ttf"
$logoSvgFile = Join-Path $assetsDir "SegundoAto_Negativo.svg"
$icoFile = Join-Path $assetsDir "segundoato.ico"

# Generate crisp multi-size Windows .ico from official Segundo Ato vector mark (logo2ato.svg)
Add-Type -AssemblyName System.Drawing

$icoGenCode = @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class SegundoAtoIcoGen
{
    private static void AddRelBezier(GraphicsPath p, ref float cx, ref float cy, float dx1, float dy1, float dx2, float dy2, float dx, float dy)
    {
        p.AddBezier(cx, cy, cx + dx1, cy + dy1, cx + dx2, cy + dy2, cx + dx, cy + dy);
        cx += dx; cy += dy;
    }
    private static void AddAbsBezier(GraphicsPath p, ref float cx, ref float cy, float x1, float y1, float x2, float y2, float x, float y)
    {
        p.AddBezier(cx, cy, x1, y1, x2, y2, x, y);
        cx = x; cy = y;
    }
    private static void AddRelLine(GraphicsPath p, ref float cx, ref float cy, float dx, float dy)
    {
        p.AddLine(cx, cy, cx + dx, cy + dy);
        cx += dx; cy += dy;
    }

    public static void Generate(string outPath)
    {
        int[] sizes = new int[] { 16, 32, 48, 64, 256 };
        List<byte[]> pngs = new List<byte[]>();

        foreach (int sz in sizes)
        {
            using (Bitmap bmp = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                // Subtle black backing disc for legibility on light or dark taskbar
                float pad = sz * 0.04f;
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 0, 0, 0)))
                {
                    g.FillEllipse(bg, pad, pad, sz - pad * 2f, sz - pad * 2f);
                }

                float cx = 60.65f, cy = 0.14f;
                using (GraphicsPath path = new GraphicsPath())
                {
                    AddRelBezier(path, ref cx, ref cy, -15.23f, -1.04f, -29.29f, 3.99f, -40.04f, 12.88f);
                    AddRelBezier(path, ref cx, ref cy, -1.69f, 1.4f, -1.23f, 4.1f, 0.83f, 4.86f);
                    AddRelLine(path, ref cx, ref cy, 12.67f, 4.65f);
                    AddRelBezier(path, ref cx, ref cy, 0.78f, 0.29f, 1.4f, 0.9f, 1.68f, 1.68f);
                    AddRelLine(path, ref cx, ref cy, 4.22f, 11.49f);
                    AddRelBezier(path, ref cx, ref cy, 0.62f, 1.68f, 2.64f, 2.4f, 4.15f, 1.43f);
                    AddRelBezier(path, ref cx, ref cy, 4.07f, -2.61f, 9.01f, -4.0f, 14.29f, -3.61f);
                    AddRelBezier(path, ref cx, ref cy, 11.58f, 0.85f, 20.9f, 10.43f, 21.45f, 22.03f);
                    AddRelBezier(path, ref cx, ref cy, 0.66f, 13.73f, -10.61f, 25.0f, -24.35f, 24.35f);
                    AddRelBezier(path, ref cx, ref cy, -11.46f, -0.55f, -20.96f, -9.61f, -22.0f, -21.03f);
                    AddRelBezier(path, ref cx, ref cy, -0.34f, -3.69f, 0.19f, -7.22f, 1.4f, -10.41f);
                    AddRelBezier(path, ref cx, ref cy, 0.25f, -0.66f, 0.28f, -1.38f, 0.03f, -2.03f);
                    AddRelLine(path, ref cx, ref cy, -5.75f, -15.67f);
                    AddRelBezier(path, ref cx, ref cy, -0.29f, -0.78f, -0.9f, -1.4f, -1.68f, -1.68f);
                    AddRelLine(path, ref cx, ref cy, -14.41f, -5.29f);
                    AddRelBezier(path, ref cx, ref cy, -1.23f, -0.45f, -2.6f, 0.0f, -3.34f, 1.08f);
                    AddAbsBezier(path, ref cx, ref cy, 2.76f, 35.21f, -0.96f, 47.99f, 0.21f, 61.66f);
                    AddRelBezier(path, ref cx, ref cy, 2.37f, 27.74f, 25.01f, 49.85f, 52.79f, 51.62f);
                    AddRelBezier(path, ref cx, ref cy, 34.17f, 2.17f, 62.45f, -26.11f, 60.26f, -60.28f);
                    AddAbsBezier(path, ref cx, ref cy, 111.46f, 24.84f, 88.78f, 2.07f, 60.63f, 0.15f);
                    path.CloseFigure();

                    g.TranslateTransform(sz / 2f, sz / 2f);
                    float scale = (sz * 0.78f) / 113.39f;
                    g.ScaleTransform(scale, scale);
                    g.TranslateTransform(-56.69f, -56.71f);
                    using (SolidBrush crimson = new SolidBrush(Color.FromArgb(225, 29, 59)))
                    {
                        g.FillPath(crimson, path);
                    }
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            }
        }

        using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);

            int offset = 6 + (16 * sizes.Length);
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)(sz >= 256 ? 0 : sz));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)pngs[i].Length);
                bw.Write((uint)offset);
                offset += pngs[i].Length;
            }
            for (int i = 0; i < pngs.Count; i++)
            {
                bw.Write(pngs[i]);
            }
        }
    }
}
"@

if (-not ("SegundoAtoIcoGen" -as [type])) {
    Add-Type -TypeDefinition $icoGenCode -ReferencedAssemblies System.Drawing
}
[SegundoAtoIcoGen]::Generate($icoFile)

$srcFiles = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | Select-Object -ExpandProperty FullName
$outExe = Join-Path $distDir "Segundo Ato Hub.exe"

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/codepage:65001",
    "/utf8output",
    "/win32icon:$icoFile",
    "/out:$outExe",
    "/reference:System.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Web.Extensions.dll",
    "/reference:System.Xml.dll",
    "/reference:System.IO.Compression.dll",
    "/reference:System.IO.Compression.FileSystem.dll"
)

if (Test-Path $fontFile) {
    $cscArgs += "/resource:$fontFile,Urbanist-Black.ttf"
}
if (Test-Path $logoSvgFile) {
    $cscArgs += "/resource:$logoSvgFile,SegundoAto_Negativo.svg"
}
$adobeZipFile = Join-Path $assetsDir "hub2ato_host.zip"
if (Test-Path $adobeZipFile) {
    $cscArgs += "/resource:$adobeZipFile,hub2ato_host.zip"
}

$cscArgs += $srcFiles

& $csc @cscArgs

if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilação (exit code $LASTEXITCODE)."
}

$item = Get-Item $outExe
Write-Host ("Compilado com sucesso: {0} ({1:N1} KB)" -f $item.FullName, ($item.Length / 1KB))
