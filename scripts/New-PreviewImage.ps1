<#
.SYNOPSIS
    Generates a Steam Workshop Preview.png (1280x720, < 1 MB). Defaults produce the God Mode image; parameters customise it.

.DESCRIPTION
    Pure System.Drawing; no external assets. Re-run after changing the version or the feature list.
    Output defaults to assets\Preview.png in the repository.
#>
[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$Version = '1.0.0',
    [string]$Title = 'GOD MODE',
    [string]$Subtitle = 'for Going Medieval',
    [string[]]$LeftFeatures = @('Instant build & deconstruct', 'Instant mining & harvest', 'Item & resource spawner', 'Unlock all research'),
    [string[]]$RightFeatures = @('Invincible settlers', 'Max needs, mood & skills', 'Seasons, weather & events', 'Game speed up to 10x'),
    [string]$Badge = 'REQUIRES BEPINEX 5 (x64)   |   SAVE-SAFE'
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($OutputPath)) { $OutputPath = Join-Path $scriptDir '..\assets\Preview.png' }
Add-Type -AssemblyName System.Drawing

$width = 1280
$height = 720
$bmp = New-Object System.Drawing.Bitmap($width, $height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

function New-Color([int]$r, [int]$gr, [int]$b, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $gr, $b) }

$gold = New-Color 219 178 92
$parchment = New-Color 237 230 214
$muted = New-Color 168 160 148

try {
    # Background: deep vertical gradient with a warm glow behind the title.
    $rect = New-Object System.Drawing.Rectangle(0, 0, $width, $height)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, (New-Color 34 28 22), (New-Color 14 12 10), 90.0)
    $g.FillRectangle($bg, $rect)

    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowPath.AddEllipse(140, -140, 1000, 640)
    $glow = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
    $glow.CenterColor = New-Color 120 86 36 110
    $glow.SurroundColors = @((New-Color 0 0 0 0))
    $g.FillPath($glow, $glowPath)

    # Frame
    $framePen = New-Object System.Drawing.Pen((New-Color 219 178 92 160), 3)
    $g.DrawRectangle($framePen, 28, 28, $width - 56, $height - 56)
    $thinPen = New-Object System.Drawing.Pen((New-Color 219 178 92 70), 1)
    $g.DrawRectangle($thinPen, 40, 40, $width - 80, $height - 80)

    # Crown glyph (simple vector crown above the title)
    $crown = New-Object System.Drawing.Drawing2D.GraphicsPath
    $cx = $width / 2
    $pts = @(
        (New-Object System.Drawing.PointF(($cx - 70), 170)),
        (New-Object System.Drawing.PointF(($cx - 80), 95)),
        (New-Object System.Drawing.PointF(($cx - 35), 135)),
        (New-Object System.Drawing.PointF($cx, 80)),
        (New-Object System.Drawing.PointF(($cx + 35), 135)),
        (New-Object System.Drawing.PointF(($cx + 80), 95)),
        (New-Object System.Drawing.PointF(($cx + 70), 170))
    )
    $crown.AddPolygon($pts)
    $g.FillPath((New-Object System.Drawing.SolidBrush($gold)), $crown)
    $g.FillRectangle((New-Object System.Drawing.SolidBrush($gold)), ($cx - 72), 176, 144, 14)

    $center = New-Object System.Drawing.StringFormat
    $center.Alignment = [System.Drawing.StringAlignment]::Center

    $titleFont = New-Object System.Drawing.Font('Georgia', 86, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $g.DrawString($Title, $titleFont, (New-Object System.Drawing.SolidBrush((New-Color 0 0 0 150))), (New-Object System.Drawing.RectangleF(4, 214, $width, 110)), $center)
    $g.DrawString($Title, $titleFont, (New-Object System.Drawing.SolidBrush($gold)), (New-Object System.Drawing.RectangleF(0, 210, $width, 110)), $center)

    $subFont = New-Object System.Drawing.Font('Georgia', 30, [System.Drawing.FontStyle]::Italic, [System.Drawing.GraphicsUnit]::Pixel)
    $g.DrawString($Subtitle, $subFont, (New-Object System.Drawing.SolidBrush($parchment)), (New-Object System.Drawing.RectangleF(0, 318, $width, 44)), $center)

    # Divider
    $g.DrawLine((New-Object System.Drawing.Pen((New-Color 219 178 92 180), 2)), ($cx - 260), 382, ($cx + 260), 382)

    # Feature columns
    $featFont = New-Object System.Drawing.Font('Segoe UI', 25, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $left = $LeftFeatures
    $right = $RightFeatures
    $brush = New-Object System.Drawing.SolidBrush($parchment)
    $dot = New-Object System.Drawing.SolidBrush($gold)
    for ($i = 0; $i -lt [Math]::Min(4, [Math]::Max($left.Count, $right.Count)); $i++) {
        $y = 412 + $i * 44
        if ($i -lt $left.Count) { $g.FillEllipse($dot, 238, ($y + 12), 10, 10); $g.DrawString($left[$i], $featFont, $brush, 258, $y) }
        if ($i -lt $right.Count) { $g.FillEllipse($dot, 668, ($y + 12), 10, 10); $g.DrawString($right[$i], $featFont, $brush, 688, $y) }
    }

    # Requirement badge
    $badgeFont = New-Object System.Drawing.Font('Segoe UI', 21, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $badgeText = "$Badge   |   v$Version"
    $size = $g.MeasureString($badgeText, $badgeFont)
    $bw = [int]$size.Width + 48
    $bx = [int](($width - $bw) / 2)
    $g.FillRectangle((New-Object System.Drawing.SolidBrush((New-Color 64 92 52 235))), $bx, 616, $bw, 44)
    $g.DrawRectangle((New-Object System.Drawing.Pen((New-Color 127 199 107 200), 2)), $bx, 616, $bw, 44)
    $g.DrawString($badgeText, $badgeFont, (New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)), (New-Object System.Drawing.RectangleF(0, 624, $width, 36)), $center)

    $dir = Split-Path -Parent $OutputPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
    $full = [System.IO.Path]::GetFullPath($OutputPath)
    $bmp.Save($full, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $g.Dispose()
    $bmp.Dispose()
}

$info = Get-Item $full
if ($info.Length -ge 1MB) { throw "Preview.png is $($info.Length) bytes; Steam Workshop requires < 1 MB." }
Write-Host ("Preview written: {0} ({1:N0} KB, {2}x{3})" -f $full, ($info.Length / 1KB), $width, $height)
