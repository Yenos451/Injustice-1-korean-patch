param(
    [string]$FontFamily = "Noto Sans KR",
    [string]$FontWeight = "SemiBold",
    [int]$TexWidth = 4096,
    [int]$TexHeight = 2048,
    [int]$NominalSize = 75,
    [int]$PadPixels = 3,
    [string]$PreviewPngPath = ""
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$WorkDir = Join-Path $Root 'Workspace'
$FontDir = Join-Path $WorkDir 'Font'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
Add-Type -Path (Join-Path $PSScriptRoot 'InjusticeCore.cs')
Add-Type -Path (Join-Path $PSScriptRoot 'FontAtlasBuilder.cs') -ReferencedAssemblies @('PresentationCore', 'WindowsBase', 'System.Xaml')

Write-Host "[Font v2] Collecting character set (KS X 1001 + ASCII + symbols + all translated localization files)..." -ForegroundColor Cyan
$extraChars = New-Object 'System.Collections.Generic.HashSet[char]'

# Include all glyphs from v1 font so we are a strict superset
$v1GfxPath = Join-Path $FontDir 'ui_c_inGameFonts_kor.gfx'
if (Test-Path $v1GfxPath) {
    $v1Glyphs = [InjusticeKorTools.InjusticeCore]::ExtractGfxGlyphs([IO.File]::ReadAllBytes($v1GfxPath))
    foreach ($c in $v1Glyphs) { [void]$extraChars.Add($c) }
}

# Also scan all current Korean localization files to guarantee 100% coverage
$locFiles = @(
    (Join-Path $WorkDir 'Localization\kor\DCFGame.kor'),
    (Join-Path $WorkDir 'Localization\kor\Launch.kor')
) + (Get-ChildItem (Join-Path $WorkDir 'Localization\dlc_kor') -Filter '*.ini' | ForEach-Object { $_.FullName })

foreach ($lf in $locFiles) {
    if (Test-Path $lf) {
        $txt = [IO.File]::ReadAllText($lf, $Utf8NoBom)
        foreach ($ch in $txt.ToCharArray()) {
            if ([int]$ch -ge 0x20 -and [int]$ch -ne 0xFFFD) { [void]$extraChars.Add($ch) }
        }
    }
}

$charset = [InjusticeKorTools.FontAtlasBuilder]::BuildStandardKoreanCharset($extraChars)
Write-Host ("  Target charset: {0} unique sorted glyphs" -f $charset.Length) -ForegroundColor Green

Write-Host ("[Font v2] Rasterizing '{0}' ({1}) -> {2}x{3} PF_DXT5 GPU atlas (NomSz={4}, Pad={5})..." -f $FontFamily, $FontWeight, $TexWidth, $TexHeight, $NominalSize, $PadPixels) -ForegroundColor Cyan
$sw = [Diagnostics.Stopwatch]::StartNew()
$res = [InjusticeKorTools.FontAtlasBuilder]::Build(
    $FontFamily,
    $FontWeight,
    "Injustice",
    "ui_c_inGameFonts_kor_F0.tga",
    $TexWidth,
    $TexHeight,
    $NominalSize,
    $PadPixels,
    $charset
)
$sw.Stop()

Write-Host ("  Built in {0:F2}s: GFX={1:N0} bytes, DXT5={2:N0} bytes, UsedHeight={3}/{4} px ({5:F1}%)" -f `
    $sw.Elapsed.TotalSeconds, $res.GfxBlob.Length, $res.Dxt5Pixels.Length, $res.UsedHeight, $res.TexHeight, ($res.UsedHeight * 100.0 / $res.TexHeight)) -ForegroundColor Green

[IO.File]::WriteAllBytes((Join-Path $FontDir 'ui_c_inGameFonts_kor_v2.gfx'), $res.GfxBlob)
[IO.File]::WriteAllBytes((Join-Path $FontDir 'ui_c_inGameFonts_kor_v2.dxt5'), $res.Dxt5Pixels)

$meta = [ordered]@{
    Version = 2
    FontFamily = $FontFamily
    FontWeight = $FontWeight
    SwfFontName = "Injustice"
    TexFileName = "ui_c_inGameFonts_kor_F0.tga"
    TexWidth = $res.TexWidth
    TexHeight = $res.TexHeight
    NominalSize = $NominalSize
    PadPixels = $PadPixels
    GlyphCount = $res.GlyphCount
    UsedHeight = $res.UsedHeight
    GfxBytes = $res.GfxBlob.Length
    Dxt5Bytes = $res.Dxt5Pixels.Length
}
[IO.File]::WriteAllText((Join-Path $FontDir 'ui_c_inGameFonts_kor_v2_meta.json'), ($meta | ConvertTo-Json -Depth 3), $Utf8NoBom)

# Verify ExtractGfxGlyphs round-trip on the new stripped v2 GFX!
$rtGlyphs = [InjusticeKorTools.InjusticeCore]::ExtractGfxGlyphs($res.GfxBlob)
if ($rtGlyphs.Count -ne $res.GlyphCount) {
    throw "v2 GFX glyph extraction mismatch: expected $($res.GlyphCount), got $($rtGlyphs.Count)"
}
Write-Host ("  Verified v2 stripped DefineFont3 glyph table: {0} glyphs" -f $rtGlyphs.Count) -ForegroundColor Green

if ($PreviewPngPath -ne "") {
    Add-Type -AssemblyName System.Drawing
    # Decode DXT5 alpha back to a 1024x512 top-left crop preview (shows actual DXT5 compressed quality!)
    $cropW = 1024; $cropH = 512
    $bmp = New-Object System.Drawing.Bitmap($cropW, $cropH, [System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $rect = New-Object System.Drawing.Rectangle(0, 0, $cropW, $cropH)
    $bd = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::WriteOnly, $bmp.PixelFormat)
    $rgb = New-Object byte[] ($cropW * $cropH * 3)
    $bxTotal = $res.TexWidth / 4
    $dxt = $res.Dxt5Pixels
    $ap = New-Object int[] 8
    for ($by = 0; $by -lt ($cropH / 4); $by++) {
        for ($bx = 0; $bx -lt ($cropW / 4); $bx++) {
            $bo = ($by * $bxTotal + $bx) * 16
            $a0 = $dxt[$bo]; $a1 = $dxt[$bo+1]
            [uint64]$bits = 0
            for ($k = 0; $k -lt 6; $k++) { $bits = $bits -bor ([uint64]$dxt[$bo + 2 + $k] -shl ($k * 8)) }
            $ap[0] = $a0; $ap[1] = $a1
            if ($a0 -gt $a1) {
                $ap[2] = [int]((6*$a0 + 1*$a1)/7); $ap[3] = [int]((5*$a0 + 2*$a1)/7)
                $ap[4] = [int]((4*$a0 + 3*$a1)/7); $ap[5] = [int]((3*$a0 + 4*$a1)/7)
                $ap[6] = [int]((2*$a0 + 5*$a1)/7); $ap[7] = [int]((1*$a0 + 6*$a1)/7)
            } else {
                $ap[2] = [int]((4*$a0 + 1*$a1)/5); $ap[3] = [int]((3*$a0 + 2*$a1)/5)
                $ap[4] = [int]((2*$a0 + 3*$a1)/5); $ap[5] = [int]((1*$a0 + 4*$a1)/5)
                $ap[6] = 0; $ap[7] = 255
            }
            for ($py = 0; $py -lt 4; $py++) {
                for ($px = 0; $px -lt 4; $px++) {
                    $idx = [int](($bits -shr (($py * 4 + $px) * 3)) -band 7)
                    $av = [byte]$ap[$idx]
                    $o = (($by * 4 + $py) * $cropW + ($bx * 4 + $px)) * 3
                    $rgb[$o] = $av; $rgb[$o+1] = $av; $rgb[$o+2] = $av
                }
            }
        }
    }
    [Runtime.InteropServices.Marshal]::Copy($rgb, 0, $bd.Scan0, $rgb.Length)
    $bmp.UnlockBits($bd)
    $bmp.Save($PreviewPngPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "  Saved DXT5 decoded preview crop to $PreviewPngPath" -ForegroundColor Cyan
}
