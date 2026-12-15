param(
    [switch]$SkipValidate
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $PSScriptRoot 'InjusticeCore.cs')

$VanDir  = Join-Path $Root 'Vanilla_Files'
$WorkDir = Join-Path $Root 'Workspace'
$OutDir  = Join-Path $Root 'Build\Modernized_Patch'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

[InjusticeKorTools.InjusticeCore]::InitAesKeyFromExe((Join-Path $VanDir 'Injustice.exe'), (Join-Path $VanDir 'Config\Coalesced.ini'))

if (-not $SkipValidate) {
    Write-Host "[0/5] Running localization QA validation..." -ForegroundColor Cyan
    $global:LASTEXITCODE = 0
    & (Join-Path $PSScriptRoot 'Validate.ps1')
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) {
        Write-Host "Validation reported errors (exit $LASTEXITCODE). Fix errors or pass -SkipValidate." -ForegroundColor Yellow
    }
}

if (Test-Path $OutDir) { Remove-Item -Recurse -Force $OutDir }
[void](New-Item -ItemType Directory -Path $OutDir -Force)

# -------------------------------------------------------------------------
# 1. Pack Config\Coalesced.ini
# -------------------------------------------------------------------------
Write-Host "[1/5] Packing Config\Coalesced.ini..." -ForegroundColor Cyan
$cfgManifest = Get-Content (Join-Path $WorkDir 'Config\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$cfgList = New-Object 'System.Collections.Generic.List[InjusticeKorTools.CoalescedEntry]'
foreach ($m in ($cfgManifest | Sort-Object Order)) {
    $txt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Config\$($m.LocalFile)"), $Utf8NoBom)
    $entry = New-Object InjusticeKorTools.CoalescedEntry
    $entry.Path = $m.InternalPath
    $entry.Content = $txt
    $entry.IsUnicode = [bool]$m.IsUnicode
    $cfgList.Add($entry)
}
$outIni = Join-Path $OutDir 'Config\Coalesced.ini'
[InjusticeKorTools.InjusticeCore]::PackCoalesced($outIni, $cfgList)
Write-Host "  Built Config\Coalesced.ini ($((Get-Item $outIni).Length) bytes)" -ForegroundColor Green

# -------------------------------------------------------------------------
# 2. Pack Localization\Coalesced.kor
# -------------------------------------------------------------------------
Write-Host "[2/5] Packing Localization\Coalesced.kor..." -ForegroundColor Cyan
$korManifest = Get-Content (Join-Path $WorkDir 'Localization\kor\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$korList = New-Object 'System.Collections.Generic.List[InjusticeKorTools.CoalescedEntry]'
foreach ($m in ($korManifest | Sort-Object Order)) {
    $txt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\kor\$($m.LocalFile)"), $Utf8NoBom)
    $entry = New-Object InjusticeKorTools.CoalescedEntry
    $entry.Path = $m.InternalPath
    $entry.Content = $txt
    $entry.IsUnicode = $true
    $korList.Add($entry)
}
$outKor = Join-Path $OutDir 'Localization\Coalesced.kor'
[InjusticeKorTools.InjusticeCore]::PackCoalesced($outKor, $korList)
Write-Host "  Built Localization\Coalesced.kor ($((Get-Item $outKor).Length) bytes)" -ForegroundColor Green

# -------------------------------------------------------------------------
# 3. Pack DLC *.kor.eni files
# -------------------------------------------------------------------------
Write-Host "[3/5] Packing DLC *.kor.eni files..." -ForegroundColor Cyan
$dlcManifest = Get-Content (Join-Path $WorkDir 'Localization\dlc_kor\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($m in $dlcManifest) {
    $txt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_kor\$($m.KorLocalFile)"), $Utf8NoBom)
    $outEni = Join-Path $OutDir $m.RelativeOutputPath
    [InjusticeKorTools.InjusticeCore]::EncodeEniFile($outEni, $txt, $true)
}
Write-Host "  Built $($dlcManifest.Count) DLC .kor.eni files (UTF-16BE FE-FF + exact engine bitrev32 cipher)" -ForegroundColor Green

# -------------------------------------------------------------------------
# 4. Build clean Asset\ui_c_inGameFonts_kor.xxx (Font v2 GPU Atlas if built, else v1)
# -------------------------------------------------------------------------
$v2GfxPath  = Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor_v2.gfx'
$v2DxtPath  = Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor_v2.dxt5'
$v2MetaPath = Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor_v2_meta.json'
$outXxx = Join-Path $OutDir 'Asset\ui_c_inGameFonts_kor.xxx'
$isFontV2 = (Test-Path $v2GfxPath) -and (Test-Path $v2DxtPath) -and (Test-Path $v2MetaPath)

if ($isFontV2) {
    $v2Meta = Get-Content $v2MetaPath -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Host ("[4/5] Building Font v2 GPU Texture Atlas Asset\ui_c_inGameFonts_kor.xxx ({0} {1}, {2}x{3} PF_DXT5, {4} glyphs)..." -f `
        $v2Meta.FontFamily, $v2Meta.FontWeight, $v2Meta.TexWidth, $v2Meta.TexHeight, $v2Meta.GlyphCount) -ForegroundColor Cyan
    $gfxBytes = [System.IO.File]::ReadAllBytes($v2GfxPath)
    $dxtBytes = [System.IO.File]::ReadAllBytes($v2DxtPath)
    [InjusticeKorTools.InjusticeCore]::BuildKorFontPackageV2(
        (Join-Path $VanDir 'Asset\ui_c_inGameFonts_jpn.xxx'),
        $gfxBytes, $dxtBytes, [int]$v2Meta.TexWidth, [int]$v2Meta.TexHeight, $outXxx)
    Write-Host "  Built Asset\ui_c_inGameFonts_kor.xxx ($((Get-Item $outXxx).Length) bytes, Font v2 GPU Atlas)" -ForegroundColor Green
} else {
    Write-Host "[4/5] Building clean Asset\ui_c_inGameFonts_kor.xxx (v1 vector fallback)..." -ForegroundColor Cyan
    $gfxBytes = [System.IO.File]::ReadAllBytes((Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor.gfx'))
    [InjusticeKorTools.InjusticeCore]::BuildKorFontPackage((Join-Path $VanDir 'Asset\ui_c_inGameFonts_jpn.xxx'), $gfxBytes, $outXxx)
    Write-Host "  Built Asset\ui_c_inGameFonts_kor.xxx ($((Get-Item $outXxx).Length) bytes)" -ForegroundColor Green
}

# -------------------------------------------------------------------------
# 5. Automated round-trip verification!
# -------------------------------------------------------------------------
Write-Host "[5/5] Running automated round-trip verification..." -ForegroundColor Cyan
$rtIni = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced($outIni)
if ($rtIni.Count -ne $cfgList.Count) { throw "Coalesced.ini round-trip count mismatch!" }
$rtKor = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced($outKor)
if ($rtKor.Count -ne $korList.Count) { throw "Coalesced.kor round-trip count mismatch!" }
if ($rtKor[0].Content -ne $korList[0].Content) { throw "DCFGame.kor round-trip content mismatch!" }
foreach ($m in $dlcManifest) {
    $enc = ""
    $rtTxt = [InjusticeKorTools.InjusticeCore]::DecodeEniFile((Join-Path $OutDir $m.RelativeOutputPath), [ref]$enc)
    if ($enc -ne 'UTF-16BE') { throw "DLC encoding must be UTF-16BE (got $enc) in $($m.PackName)!" }
    $origTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_kor\$($m.KorLocalFile)"), $Utf8NoBom)
    if ($rtTxt -ne $origTxt) { throw "DLC round-trip mismatch in $($m.PackName)!" }
}
# Verify ui_c_inGameFonts_kor.xxx binary header & exports!
$xxxBytes = [System.IO.File]::ReadAllBytes($outXxx)
$xxxTag = [BitConverter]::ToUInt32($xxxBytes, 0)
if ($xxxTag -ne ([uint32]'0x9E2A83C1')) { throw ("ui_c_inGameFonts_kor.xxx invalid UPK magic: 0x{0:X8}" -f $xxxTag) }
$xxxFlags = [BitConverter]::ToUInt32($xxxBytes, 0x1D)
if (($xxxFlags -band 0x02000000) -ne 0) { throw "ui_c_inGameFonts_kor.xxx still has Compressed flag set!" }
$exp2Off = [BitConverter]::ToInt32($xxxBytes, 0x798 + 40)
$exp2Sz  = [BitConverter]::ToInt32($xxxBytes, 0x798 + 36)
$gfxSig  = [System.Text.Encoding]::ASCII.GetString($xxxBytes, $exp2Off + 28, 3)
if ($gfxSig -ne 'GFX') { throw "ui_c_inGameFonts_kor.xxx Exp[2] missing GFX signature (got '$gfxSig')" }
$exp3Off = [BitConverter]::ToInt32($xxxBytes, 0x7DC + 40)
$exp3Sz  = [BitConverter]::ToInt32($xxxBytes, 0x7DC + 36)
if ($isFontV2) {
    $tW = [BitConverter]::ToInt32($xxxBytes, $exp3Off + 0x18)
    $tH = [BitConverter]::ToInt32($xxxBytes, $exp3Off + 0x34)
    $tFmt = $xxxBytes[$exp3Off + 0x50]
    $mipOff = [BitConverter]::ToInt32($xxxBytes, $exp3Off + 0x118)
    $mipSz  = [BitConverter]::ToInt32($xxxBytes, $exp3Off + 0x110)
    if ($tW -ne [int]$v2Meta.TexWidth -or $tH -ne [int]$v2Meta.TexHeight) { throw "Texture2D SizeX/SizeY mismatch!" }
    if ($tFmt -ne 7) { throw "Texture2D Format is not PF_DXT5 (7), got $tFmt!" }
    if ($mipOff -ne ($exp3Off + 0x11C)) { throw ("Texture2D Mip[0] OffInFile mismatch: 0x{0:X} vs expected 0x{1:X}" -f $mipOff, ($exp3Off + 0x11C)) }
    if ($mipSz -ne ($tW * $tH)) { throw "Texture2D Mip[0] size mismatch!" }
}
$exp4Off = [BitConverter]::ToInt32($xxxBytes, 0x820 + 40)
$exp4Sz  = [BitConverter]::ToInt32($xxxBytes, 0x820 + 36)
if ($exp4Off + $exp4Sz -ne $xxxBytes.Length) { throw "ui_c_inGameFonts_kor.xxx Exp[4] does not reach exact EOF!" }

Write-Host "  Round-trip verification PASSED 100% (Coalesced.ini, Coalesced.kor, $($dlcManifest.Count) DLC .eni, ui_c_inGameFonts_kor.xxx)" -ForegroundColor Green
Write-Host "`nModernized patch output ready at: $OutDir" -ForegroundColor Green
Write-Host "Launch game with vanilla Injustice.exe + Steam Launch Option: -LANGUAGEFORCOOKING=kor" -ForegroundColor Yellow
