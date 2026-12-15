param(
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $PSScriptRoot 'InjusticeCore.cs')

$VanDir = Join-Path $Root 'Vanilla_Files'
$OrigDir = Join-Path $Root 'Original_Files'
$WorkDir = Join-Path $Root 'Workspace'

[InjusticeKorTools.InjusticeCore]::InitAesKeyFromExe((Join-Path $VanDir 'Injustice.exe'), (Join-Path $VanDir 'Config\Coalesced.ini'))

if ((Test-Path $WorkDir) -and -not $Force) {
    Write-Host "Workspace already exists at $WorkDir. Re-run with -Force to overwrite." -ForegroundColor Yellow
    exit 1
}

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$Utf8Bom   = New-Object System.Text.UTF8Encoding($true)

function Ensure-Dir($p) {
    if (-not (Test-Path $p)) { [void](New-Item -ItemType Directory -Path $p -Force) }
}

Ensure-Dir (Join-Path $WorkDir 'Config')
Ensure-Dir (Join-Path $WorkDir 'Localization\eng')
Ensure-Dir (Join-Path $WorkDir 'Localization\kor')
Ensure-Dir (Join-Path $WorkDir 'Localization\dlc_eng')
Ensure-Dir (Join-Path $WorkDir 'Localization\dlc_kor')
Ensure-Dir (Join-Path $WorkDir 'Font')
Ensure-Dir (Join-Path $WorkDir 'Translation')

# -------------------------------------------------------------------------
# 1. Unpack Vanilla Config\Coalesced.ini + add clean [GFxFonts.kor] sections
# -------------------------------------------------------------------------
Write-Host "[1/5] Unpacking Vanilla Config\Coalesced.ini..." -ForegroundColor Cyan
$iniEntries = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced((Join-Path $VanDir 'Config\Coalesced.ini'))
$cfgManifest = @()
for ($i = 0; $i -lt $iniEntries.Count; $i++) {
    $e = $iniEntries[$i]
    $fileName = [System.IO.Path]::GetFileName($e.Path)
    $content = $e.Content

    # Cleanly add [GFxFonts.kor] and [GFxFontLib.kor] to PCG-DCFEngine.ini without touching global [GFxFonts]!
    if ($fileName -eq 'PCG-DCFEngine.ini' -and $content -notmatch '\[GFxFonts\.kor\]') {
        $korFontBlock = "`r`n[GFxFonts.kor]`r`nHUDText=Injustice`r`nSmallText=Injustice`r`nMainText=Injustice`r`nTimerText=Injustice`r`nTitleText=Injustice`r`n[GFxFontLib.kor]`r`nFontLib=ui_c_inGameFonts_kor.gfx`r`n"
        $marker = "FontLib=ui_c_inGameFonts_jpn.gfx"
        $idx = $content.IndexOf($marker)
        if ($idx -ge 0) {
            $insertPos = $idx + $marker.Length
            $content = $content.Insert($insertPos, "`r`n" + $korFontBlock)
            Write-Host "  Added [GFxFonts.kor] & [GFxFontLib.kor] into PCG-DCFEngine.ini (global [GFxFonts] preserved untouched)" -ForegroundColor Green
        } else {
            $content += $korFontBlock
        }
    }

    $outPath = Join-Path $WorkDir ("Config\" + $fileName)
    [System.IO.File]::WriteAllText($outPath, $content, $Utf8NoBom)
    $cfgManifest += [PSCustomObject]@{
        Order = $i
        InternalPath = $e.Path
        LocalFile = $fileName
        IsUnicode = $e.IsUnicode
    }
}
$cfgManifest | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $WorkDir 'Config\manifest.json') -Encoding UTF8

# -------------------------------------------------------------------------
# 2. Unpack Vanilla Coalesced.eng (DCFGame.eng & Launch.eng) and Patch Coalesced.kor
# -------------------------------------------------------------------------
Write-Host "[2/5] Unpacking Localization Coalesced.eng & Coalesced.kor..." -ForegroundColor Cyan
$engEntries = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced((Join-Path $VanDir 'Localization\Coalesced.eng'))
foreach ($e in $engEntries) {
    if ($e.Path -like '*\DCFGame\Localization\eng\DCFGame.eng' -or $e.Path -like '*\DCFGame\Localization\eng\Launch.eng') {
        $fn = [System.IO.Path]::GetFileName($e.Path)
        [System.IO.File]::WriteAllText((Join-Path $WorkDir "Localization\eng\$fn"), $e.Content, $Utf8NoBom)
    }
}

$korEntries = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced((Join-Path $OrigDir 'Localization\Coalesced.kor'))
$korManifest = @()
for ($i = 0; $i -lt $korEntries.Count; $i++) {
    $e = $korEntries[$i]
    $fn = [System.IO.Path]::GetFileName($e.Path)
    $content = $e.Content

    # Fix missing middot U+00B7 in 2014 font (causes tofu box in Movelist)
    if ($content.Contains([char]0x00B7)) {
        $content = $content.Replace(([char]0x00B7).ToString(), '- ')
        Write-Host "  Fixed missing glyph U+00B7 ('·' -> '- ') in $fn" -ForegroundColor Green
    }
    # Fix printf format specifier bugs present in original 2014 DCFGame.kor
    if ($fn -eq 'DCFGame.kor') {
        $content = $content.Replace('TotalXP=획득한 XP 합계 +%d XP x %.2f', 'TotalXP=획득한 XP 합계 +%d XP x %d')
        $content = $content.Replace('ChallengeHealthBonus=도전 체력 보너스: +%d%% x %d', 'ChallengeHealthBonus=도전 체력 보너스: +%d%%')
    }

    [System.IO.File]::WriteAllText((Join-Path $WorkDir "Localization\kor\$fn"), $content, $Utf8NoBom)
    $korManifest += [PSCustomObject]@{
        Order = $i
        InternalPath = $e.Path
        LocalFile = $fn
        IsUnicode = $true
    }
}
$korManifest | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $WorkDir 'Localization\kor\manifest.json') -Encoding UTF8

# -------------------------------------------------------------------------
# 3. Unpack DLC *.eng.eni & *.kor.eni
# -------------------------------------------------------------------------
Write-Host "[3/5] Unpacking DLC *.eng.eni & *.kor.eni..." -ForegroundColor Cyan
$dlcManifest = @()
$dlcDirs = Get-ChildItem -Directory (Join-Path $VanDir 'DLC\Localization') | Sort-Object Name
foreach ($d in $dlcDirs) {
    $packName = $d.Name
    $vanLangDir = Join-Path $d.FullName 'Config\Lang'
    $engEni = Get-ChildItem -File $vanLangDir -Filter '*.eng.eni' | Select-Object -First 1
    if (-not $engEni) { continue }

    $encEng = ""
    $engTxt = [InjusticeKorTools.InjusticeCore]::DecodeEniFile($engEni.FullName, [ref]$encEng)
    $engOutName = "${packName}__$([System.IO.Path]::GetFileNameWithoutExtension($engEni.Name)).ini"
    [System.IO.File]::WriteAllText((Join-Path $WorkDir "Localization\dlc_eng\$engOutName"), $engTxt, $Utf8NoBom)

    $korEniRel = Join-Path "DLC\Localization\$packName\Config\Lang" ($engEni.Name -replace '\.eng\.eni$', '.kor.eni')
    $origKorEniPath = Join-Path $OrigDir $korEniRel
    $korTxt = $engTxt
    if (Test-Path $origKorEniPath) {
        $encKor = ""
        $korTxt = [InjusticeKorTools.InjusticeCore]::DecodeEniFile($origKorEniPath, [ref]$encKor)
    }

    # Fix CP949 mojibake bug: 0x92 0x73 ('s) corrupted to U+BB69 ('뭩')
    if ($korTxt.Contains([char]0xBB69)) {
        $korTxt = $korTxt.Replace(([char]0xBB69).ToString(), "'s")
        Write-Host "  Fixed CP949 mojibake U+BB69 ('뭩' -> ''s') in $packName" -ForegroundColor Green
    }

    $korFileName = $engEni.Name -replace '\.eng\.eni$', '.kor.eni'
    $korOutName = "${packName}__$([System.IO.Path]::GetFileNameWithoutExtension($korFileName)).ini"
    [System.IO.File]::WriteAllText((Join-Path $WorkDir "Localization\dlc_kor\$korOutName"), $korTxt, $Utf8NoBom)

    $dlcManifest += [PSCustomObject]@{
        PackName = $packName
        RelativeOutputPath = $korEniRel
        EngLocalFile = $engOutName
        KorLocalFile = $korOutName
    }
}
$dlcManifest | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $WorkDir 'Localization\dlc_kor\manifest.json') -Encoding UTF8

# -------------------------------------------------------------------------
# 4. Extract GFX font blob from Original_Files\Asset\ui_c_inGameFonts.xxx
# -------------------------------------------------------------------------
Write-Host "[4/5] Extracting Korean Scaleform GFX font blob..." -ForegroundColor Cyan
$gfxBytes = [InjusticeKorTools.InjusticeCore]::ExtractGfxFromOriginalXxx((Join-Path $OrigDir 'Asset\ui_c_inGameFonts.xxx'))
[System.IO.File]::WriteAllBytes((Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor.gfx'), $gfxBytes)
Write-Host "  Extracted ui_c_inGameFonts_kor.gfx ($($gfxBytes.Length) bytes)" -ForegroundColor Green

# -------------------------------------------------------------------------
# 5. Generate side-by-side EN/KO comparison TSVs for retranslation workflow
# -------------------------------------------------------------------------
Write-Host "[5/5] Generating side-by-side EN/KO translation TSV tables..." -ForegroundColor Cyan

function Escape-Tsv([string]$s) {
    if ($null -eq $s) { return "" }
    return $s.Replace("`t", " ").Replace("`r", "").Replace("`n", "\n")
}

function Has-Hangul([string]$s) {
    return $s -match '[\uAC00-\uD7A3\u3131-\u318E]'
}

# Main DCFGame_compare.tsv
$engDcf = [System.IO.File]::ReadAllText((Join-Path $WorkDir 'Localization\eng\DCFGame.eng'), $Utf8NoBom)
$korDcf = [System.IO.File]::ReadAllText((Join-Path $WorkDir 'Localization\kor\DCFGame.kor'), $Utf8NoBom)
$engSecs = [InjusticeKorTools.InjusticeCore]::ParseIniSections($engDcf)
$korSecs = [InjusticeKorTools.InjusticeCore]::ParseIniSections($korDcf)

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("Section`tKey`tEnglish`tKorean`tStatus")
$cntTrans = 0; $cntUntrans = 0; $cntMissing = 0
foreach ($sec in $engSecs.Keys) {
    $eMap = $engSecs[$sec]
    $kMap = if ($korSecs.ContainsKey($sec)) { $korSecs[$sec] } else { $null }
    foreach ($k in $eMap.Keys) {
        $ev = $eMap[$k]
        $kv = if ($kMap -and $kMap.ContainsKey($k)) { $kMap[$k] } else { "" }
        $status = if ($kv -eq "" -and $ev -ne "") { $cntMissing++; "MISSING_KEY" }
                  elseif (Has-Hangul $kv) { $cntTrans++; "TRANSLATED" }
                  elseif ($kv -eq $ev) { $cntUntrans++; "SAME_AS_EN" }
                  else { $cntUntrans++; "NO_HANGUL" }
        [void]$sb.AppendLine("$sec`t$k`t$(Escape-Tsv $ev)`t$(Escape-Tsv $kv)`t$status")
    }
}
[System.IO.File]::WriteAllText((Join-Path $WorkDir 'Translation\DCFGame_compare.tsv'), $sb.ToString(), $Utf8Bom)
Write-Host "  DCFGame_compare.tsv: TRANSLATED=$cntTrans, UNTRANSLATED=$cntUntrans, MISSING_KEY=$cntMissing" -ForegroundColor Green

# DLC_compare.tsv
$sbDlc = New-Object System.Text.StringBuilder
[void]$sbDlc.AppendLine("DLC`tSection`tKey`tEnglish`tKorean`tStatus")
$dTrans = 0; $dUntrans = 0
foreach ($m in $dlcManifest) {
    $eTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_eng\$($m.EngLocalFile)"), $Utf8NoBom)
    $kTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_kor\$($m.KorLocalFile)"), $Utf8NoBom)
    $eS = [InjusticeKorTools.InjusticeCore]::ParseIniSections($eTxt)
    $kS = [InjusticeKorTools.InjusticeCore]::ParseIniSections($kTxt)
    foreach ($sec in $eS.Keys) {
        $eMap = $eS[$sec]
        $kMap = if ($kS.ContainsKey($sec)) { $kS[$sec] } else { $null }
        foreach ($k in $eMap.Keys) {
            $ev = $eMap[$k]
            $kv = if ($kMap -and $kMap.ContainsKey($k)) { $kMap[$k] } else { "" }
            $status = if (Has-Hangul $kv) { $dTrans++; "TRANSLATED" } else { $dUntrans++; "UNTRANSLATED" }
            [void]$sbDlc.AppendLine("$($m.PackName)`t$sec`t$k`t$(Escape-Tsv $ev)`t$(Escape-Tsv $kv)`t$status")
        }
    }
}
[System.IO.File]::WriteAllText((Join-Path $WorkDir 'Translation\DLC_compare.tsv'), $sbDlc.ToString(), $Utf8Bom)
Write-Host "  DLC_compare.tsv: TRANSLATED=$dTrans, UNTRANSLATED=$dUntrans" -ForegroundColor Green

Write-Host "`nUnpack complete! Editable workspace ready at: $WorkDir" -ForegroundColor Green
