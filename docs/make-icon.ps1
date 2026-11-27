<#
.SYNOPSIS
    Draws the app icon ("Pulse": a heartbeat line in the violet-to-teal accent gradient on a
    navy rounded square) and writes it as a multi-size .ico.

.DESCRIPTION
    Every size is drawn on its own rather than scaled down from one big picture: the small
    ones (tray, title bar) get a proportionally thicker line and no outline, or they turn
    to mush. Frames up to 64 px are stored as plain 32-bit bitmaps, the two large ones as
    PNG -- the layout every Windows icon reader accepts.

    Also writes preview PNGs next to the icon (256 px, and the wizard image the installer
    uses), so the same drawing serves both.

    ASCII-only, like the other scripts of the repository.

.EXAMPLE
    pwsh -File docs/make-icon.ps1
#>
[CmdletBinding()]
param(
    [string]$IconPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'src\SystemBarIndicator.App\appicon.ico'),
    [string]$PreviewDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'installer\art')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# System.Drawing is spread over several assemblies whose set differs between .NET
# versions: reference whichever of them this PowerShell has.
$references = foreach ($name in 'System.Drawing.Common', 'System.Drawing.Primitives', 'System.Private.Windows.Core',
                                'System.Private.Windows.GdiPlus', 'System.Collections', 'System.Runtime',
                                'System.Runtime.InteropServices', 'System.Memory', 'netstandard') {
    try { [System.Reflection.Assembly]::Load($name).Location } catch { }
}

Add-Type -ReferencedAssemblies $references -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class PulseIcon
{
    static readonly Color Navy1 = Color.FromArgb(31, 39, 74);
    static readonly Color Navy2 = Color.FromArgb(14, 18, 38);
    static readonly Color Edge = Color.FromArgb(72, 86, 142);
    static readonly Color Teal = Color.FromArgb(22, 212, 180);
    static readonly Color Violet = Color.FromArgb(124, 92, 255);

    static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2f;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // The mark alone, in a square of the given side at (x, y): used by the icon and by the
    // installer's artwork.
    public static void DrawMark(Graphics g, float x, float y, float side, bool small)
    {
        float f = side / 256f;
        float inset = small ? 0f : 8f * f;
        var box = new RectangleF(x + inset, y + inset, side - 2f * inset, side - 2f * inset);
        using (GraphicsPath path = Round(box, (small ? 60f : 54f) * f))
        {
            using (var back = new LinearGradientBrush(box, Navy1, Navy2, 90f))
                g.FillPath(back, path);
            if (!small)
            {
                using (var pen = new Pen(Edge, Math.Max(1f, 3f * f)))
                    g.DrawPath(pen, path);
            }
        }

        // The heartbeat: flat, up, down, half-way back, flat. Wider and thicker when small.
        float w = (small ? 30f : 18f) * f;
        float l = (small ? 30f : 44f), r = (small ? 226f : 212f);
        var pts = new[]
        {
            new PointF(x + l * f, y + 142f * f),
            new PointF(x + 88f * f, y + 142f * f),
            new PointF(x + 110f * f, y + (small ? 70f : 78f) * f),
            new PointF(x + 140f * f, y + (small ? 194f : 186f) * f),
            new PointF(x + 162f * f, y + 122f * f),
            new PointF(x + r * f, y + 122f * f)
        };
        // The brush reaches past both ends: at its very edge a gradient brush wraps round
        // and would tip the line with the other colour.
        var span = new RectangleF(x + (l - 40f) * f, y, (r - l + 80f) * f, side);
        using (var brush = new LinearGradientBrush(span, Violet, Teal, 0f))
        using (var pen = new Pen(brush, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLines(pen, pts);
    }

    public static Bitmap Render(int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            DrawMark(g, 0, 0, size, size <= 32);
        }
        return bitmap;
    }

    static byte[] Png(Bitmap bitmap)
    {
        using (var ms = new MemoryStream())
        {
            bitmap.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
    }

    // A 32-bit icon bitmap: header (height doubled, as the format demands), the pixels
    // bottom-up as BGRA, then an all-zero 1-bit mask (the alpha channel does the masking).
    static byte[] Dib(Bitmap bitmap)
    {
        int n = bitmap.Width;
        int maskStride = ((n + 31) / 32) * 4;
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(n * n * 4 + maskStride * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[n * 4];
                for (int y = n - 1; y >= 0; y--)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    w.Write(row);
                }
            }
            finally { bitmap.UnlockBits(data); }
            w.Write(new byte[maskStride * n]);
            return ms.ToArray();
        }
    }

    public static void WriteIco(string path, int[] sizes)
    {
        var frames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            using (Bitmap bitmap = Render(sizes[i]))
                frames[i] = sizes[i] >= 128 ? Png(bitmap) : Dib(bitmap);
        }

        using (var fs = new FileStream(path, FileMode.Create))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(frames[i].Length); w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (byte[] frame in frames)
                w.Write(frame);
        }
    }
}
'@

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
[PulseIcon]::WriteIco($IconPath, [int[]]$sizes)
Write-Host "Icon:    $IconPath ($($sizes -join ', ') px)"

New-Item -ItemType Directory -Force -Path $PreviewDir | Out-Null
$preview = [PulseIcon]::Render(256)
$preview.Save((Join-Path $PreviewDir 'icon-256.png'))
$preview.Dispose()
Write-Host "Preview: $(Join-Path $PreviewDir 'icon-256.png')"

# --- The installer's artwork (installer/AzzaSystemMonitor.iss: WizardImageFile and
# WizardSmallImageFile), from the same drawing ---

# Top right corner of the inner wizard pages.
$small = New-Object System.Drawing.Bitmap 147, 147
$g = [System.Drawing.Graphics]::FromImage($small)
$g.SmoothingMode = 'AntiAlias'
$g.Clear([System.Drawing.Color]::Transparent)
[PulseIcon]::DrawMark($g, 6, 6, 135, $false)
$g.Dispose()
$small.Save((Join-Path $PreviewDir 'wizard-small.png'))
$small.Dispose()

# The tall panel on the welcome and finish pages: the navy of the settings window, the icon
# and the app's name.
$tall = New-Object System.Drawing.Bitmap 410, 797
$g = [System.Drawing.Graphics]::FromImage($tall)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
$area = New-Object System.Drawing.RectangleF 0, 0, 410, 797
$back = New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, ([System.Drawing.Color]::FromArgb(31, 39, 74)), ([System.Drawing.Color]::FromArgb(13, 17, 35)), 90
$g.FillRectangle($back, $area)
[PulseIcon]::DrawMark($g, 105, 150, 200, $false)
$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(236, 240, 255))
$dim = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(150, 162, 204))
$centre = New-Object System.Drawing.StringFormat
$centre.Alignment = 'Center'
$title = New-Object System.Drawing.Font 'Segoe UI Semibold', 30, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$sub = New-Object System.Drawing.Font 'Segoe UI', 17, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$g.DrawString("Azza's", $title, $white, (New-Object System.Drawing.RectangleF 0, 392, 410, 44), $centre)
$g.DrawString('System Monitor', $title, $white, (New-Object System.Drawing.RectangleF 0, 430, 410, 44), $centre)
$line = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.RectangleF 144, 492, 122, 4), ([System.Drawing.Color]::FromArgb(124, 92, 255)), ([System.Drawing.Color]::FromArgb(22, 212, 180)), 0
$g.FillRectangle($line, 145, 492, 120, 4)
$g.DrawString('CPU, GPU, memory, power, disk', $sub, $dim, (New-Object System.Drawing.RectangleF 0, 516, 410, 26), $centre)
$g.DrawString('and network at a glance', $sub, $dim, (New-Object System.Drawing.RectangleF 0, 540, 410, 26), $centre)
$g.Dispose()
$tall.Save((Join-Path $PreviewDir 'wizard.png'))
$tall.Dispose()
Write-Host "Artwork: $(Join-Path $PreviewDir 'wizard.png'), wizard-small.png"
