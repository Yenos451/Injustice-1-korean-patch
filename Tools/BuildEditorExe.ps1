param(
    [switch]$SkipSelfTest
)

$ErrorActionPreference = 'Stop'
$Root      = Split-Path -Parent $PSScriptRoot
$EditorDir = Join-Path $Root 'Editor'
$BuildDir  = Join-Path $Root 'Build'
$OutExe    = Join-Path $BuildDir 'InjusticeKorEditor.exe'
$TempDir   = Join-Path $BuildDir '_editor_tmp'
$IcoPath   = Join-Path $TempDir 'InjusticeKorEditor.ico'

if (-not (Test-Path $BuildDir)) { [void](New-Item -ItemType Directory -Path $BuildDir -Force) }
if (Test-Path $TempDir) { Remove-Item $TempDir -Recurse -Force }
[void](New-Item -ItemType Directory -Path $TempDir -Force)

try {
    Write-Host "[1/3] Generating custom InjusticeKorEditor.ico..." -ForegroundColor Cyan
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap(256, 256)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $rect = New-Object System.Drawing.Rectangle(0, 0, 256, 256)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(24, 42, 62),
        [System.Drawing.Color]::FromArgb(12, 18, 28),
        45.0
    )
    $g.FillRectangle($bgBrush, $rect)

    $goldPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(232, 185, 78), 10)
    $g.DrawRectangle($goldPen, 12, 12, 232, 232)

    $font = New-Object System.Drawing.Font("Malgun Gothic", 118, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(140, 0, 0, 0))
    $goldBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(240, 198, 92))
    $g.DrawString("번", $font, $shadowBrush, (New-Object System.Drawing.RectangleF(5, 11, 256, 256)), $sf)
    $g.DrawString("번", $font, $goldBrush, (New-Object System.Drawing.RectangleF(0, 6, 256, 256)), $sf)
    $g.Dispose()

    $pngMs = New-Object System.IO.MemoryStream
    $bmp.Save($pngMs, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytes = $pngMs.ToArray()
    $pngMs.Dispose()
    $bmp.Dispose()

    $icoFs = [System.IO.File]::Create($IcoPath)
    $bw = New-Object System.IO.BinaryWriter($icoFs)
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$pngBytes.Length); $bw.Write([uint32]22)
    $bw.Write($pngBytes)
    $bw.Dispose(); $icoFs.Dispose()

    Write-Host "[2/3] Compiling standalone Build\InjusticeKorEditor.exe..." -ForegroundColor Cyan
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }

    $cscArgs = @(
        '/nologo',
        '/target:winexe',
        '/optimize+',
        '/platform:anycpu',
        '/utf8output',
        "/out:$OutExe",
        "/win32icon:$IcoPath",
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.Web.Extensions.dll',
        (Join-Path $Root 'Tools\InjusticeCore.cs'),
        (Join-Path $EditorDir 'EditorCore.cs'),
        (Join-Path $EditorDir 'EditorForm.cs'),
        (Join-Path $EditorDir 'Program.cs'),
        (Join-Path $EditorDir 'AssemblyInfo.cs')
    )

    $out = & $csc @cscArgs 2>&1
    if ($LASTEXITCODE -ne 0) {
        $out | ForEach-Object { Write-Host $_ -ForegroundColor Red }
        throw "csc.exe compilation failed with exit code $LASTEXITCODE"
    }
    $exeInfo = Get-Item $OutExe
    Write-Host ("  Built Build\InjusticeKorEditor.exe ({0:N0} bytes / {1:N1} KB)" -f $exeInfo.Length, ($exeInfo.Length / 1024.0)) -ForegroundColor Green

    if (-not $SkipSelfTest) {
        Write-Host "[3/3] Running automated editor verification (--verify)..." -ForegroundColor Cyan
        $vOut = & $OutExe --verify 2>&1
        $vOut | ForEach-Object { Write-Host "  $_" }
        if ($LASTEXITCODE -ne 0) { throw "Editor --verify failed (exit $LASTEXITCODE)" }
    }

    Write-Host "`nEditor executable ready at: $OutExe" -ForegroundColor Green
}
finally {
    if (Test-Path $TempDir) { Remove-Item $TempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
