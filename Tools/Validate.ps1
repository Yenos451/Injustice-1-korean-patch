param(
    [switch]$ShowWarnings
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $PSScriptRoot 'InjusticeCore.cs')

$WorkDir = Join-Path $Root 'Workspace'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$v2Gfx = Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor_v2.gfx'
$gfxPath = if (Test-Path $v2Gfx) { $v2Gfx } else { Join-Path $WorkDir 'Font\ui_c_inGameFonts_kor.gfx' }
$gfxBytes = [System.IO.File]::ReadAllBytes($gfxPath)
$glyphs = [InjusticeKorTools.InjusticeCore]::ExtractGfxGlyphs($gfxBytes)
Write-Host "Loaded font glyph table ($(Split-Path -Leaf $gfxPath)): $($glyphs.Count) glyphs" -ForegroundColor Cyan

$allIssues = New-Object System.Collections.Generic.List[InjusticeKorTools.ValidationIssue]

# Validate DCFGame.kor & Launch.kor
foreach ($pair in @(
    @{ Name = 'DCFGame.kor'; Eng = 'Localization\eng\DCFGame.eng'; Kor = 'Localization\kor\DCFGame.kor' },
    @{ Name = 'Launch.kor';  Eng = 'Localization\eng\Launch.eng';  Kor = 'Localization\kor\Launch.kor' }
)) {
    $eTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir $pair.Eng), $Utf8NoBom)
    $kTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir $pair.Kor), $Utf8NoBom)
    $res = [InjusticeKorTools.InjusticeCore]::ValidatePair($pair.Name, $eTxt, $kTxt, $glyphs)
    foreach ($i in $res) { $allIssues.Add($i) }
}

# Validate DLC files
$dlcManifest = Get-Content (Join-Path $WorkDir 'Localization\dlc_kor\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($m in $dlcManifest) {
    $eTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_eng\$($m.EngLocalFile)"), $Utf8NoBom)
    $kTxt = [System.IO.File]::ReadAllText((Join-Path $WorkDir "Localization\dlc_kor\$($m.KorLocalFile)"), $Utf8NoBom)
    $res = [InjusticeKorTools.InjusticeCore]::ValidatePair($m.KorLocalFile, $eTxt, $kTxt, $glyphs)
    foreach ($i in $res) { $allIssues.Add($i) }
}

$errors = @($allIssues | Where-Object { $_.Severity -eq 'ERROR' })
$warns  = @($allIssues | Where-Object { $_.Severity -eq 'WARN' })

Write-Host "Validation summary: $($errors.Count) ERROR(s), $($warns.Count) WARN(s)" -ForegroundColor $(if ($errors.Count -eq 0) { 'Green' } else { 'Red' })

foreach ($e in $errors) {
    Write-Host "  [ERROR] $($e.File) [$($e.Section)] $($e.Key): $($e.Message)" -ForegroundColor Red
}

if ($ShowWarnings) {
    foreach ($w in $warns) {
        Write-Host "  [WARN]  $($w.File) [$($w.Section)] $($w.Key): $($w.Message)" -ForegroundColor Yellow
    }
} elseif ($warns.Count -gt 0) {
    Write-Host "  (Run with -ShowWarnings to inspect $($warns.Count) tag-mismatch warnings)" -ForegroundColor DarkYellow
}

if ($errors.Count -gt 0) { exit 2 }
exit 0
