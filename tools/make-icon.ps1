# Генерирует assets/app.ico: значок приложения и значка в трее.
# Запускается из build.ps1.
param(
  [string]$Output = ""
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Output)) {
  $root = Split-Path -Parent $PSScriptRoot
  $Output = Join-Path $root 'assets\app.ico'
}

Add-Type -AssemblyName System.Drawing

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class IconGen
{
    static Color Hex(string hex)
    {
        return ColorTranslator.FromHtml(hex);
    }

    static void Draw(Graphics g, float scale)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(scale, scale);

        RectangleF bg = new RectangleF(8f, 8f, 240f, 240f);
        using (GraphicsPath path = RoundRect(bg, 56f))
        using (SolidBrush brush = new SolidBrush(Hex("#111827")))
        {
            g.FillPath(brush, path);
        }

        RectangleF circle = new RectangleF(58f, 58f, 140f, 140f);
        using (SolidBrush sun = new SolidBrush(Hex("#FBBF24")))
        {
            g.FillEllipse(sun, circle);
        }
        using (SolidBrush shade = new SolidBrush(Hex("#334155")))
        {
            g.FillPie(shade, 58f, 58f, 140f, 140f, -90f, 180f);
        }
        using (Pen ring = new Pen(Hex("#E2E8F0"), 12f))
        {
            g.DrawEllipse(ring, circle);
        }
    }

    static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        GraphicsPath path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(r.X, r.Y, d, d, 180f, 90f);
        path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
        path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    static byte[] Png(int size)
    {
        using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Draw(g, size / 256f);
            }
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }
    }

    public static void Build(string path)
    {
        int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        List<byte[]> images = new List<byte[]>();
        for (int i = 0; i < sizes.Length; i++) images.Add(Png(sizes[i]));

        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)sizes.Length);

            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)images[i].Length);
                bw.Write((uint)offset);
                offset += images[i].Length;
            }

            for (int i = 0; i < images.Count; i++) bw.Write(images[i]);
        }
    }
}
'@

[IconGen]::Build($Output)
Write-Output "icon: $Output"
