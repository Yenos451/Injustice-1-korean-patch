param(
    [Parameter(Mandatory=$true)]
    [string]$GameDir,

    [Parameter(Mandatory=$true)]
    [ValidateSet('Install', 'Uninstall', 'Status')]
    [string]$Action
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$PatchDir = Join-Path $Root 'Build\Modernized_Patch'

# Accept either game root (containing DiscContentPCG) or DiscContentPCG itself
$ContentDir = if (Test-Path (Join-Path $GameDir 'DiscContentPCG\Config\Coalesced.ini')) {
    Join-Path $GameDir 'DiscContentPCG'
} elseif (Test-Path (Join-Path $GameDir 'Config\Coalesced.ini')) {
    $GameDir
} else {
    throw "Could not find Config\Coalesced.ini under '$GameDir'. Pass the Steam game folder or DiscContentPCG folder."
}

$IniPath   = Join-Path $ContentDir 'Config\Coalesced.ini'
$BackupIni = Join-Path $ContentDir 'Config\Coalesced.ini.vanilla_bak'
$StateFile = Join-Path $ContentDir 'korean_patch_installed_files.txt'

if ($Action -eq 'Status') {
    Write-Host "Target DiscContentPCG: $ContentDir" -ForegroundColor Cyan
    if (Test-Path $StateFile) {
        $files = Get-Content $StateFile
        Write-Host "Status: INSTALLED ($($files.Count) added files, vanilla Coalesced.ini backed up=$(Test-Path $BackupIni))" -ForegroundColor Green
    } else {
        Write-Host "Status: VANILLA (not installed)" -ForegroundColor Yellow
    }
    exit 0
}

if ($Action -eq 'Install') {
    if (-not (Test-Path $PatchDir)) {
        throw "Patch build not found at $PatchDir. Run Tools\BuildPatch.ps1 first."
    }
    if (-not (Test-Path $BackupIni)) {
        Copy-Item -Path $IniPath -Destination $BackupIni -Force
        Write-Host "Backed up vanilla Config\Coalesced.ini -> Coalesced.ini.vanilla_bak" -ForegroundColor Cyan
    }

    $addedFiles = @()
    $patchFiles = Get-ChildItem -File -Recurse $PatchDir
    foreach ($pf in $patchFiles) {
        $rel = $pf.FullName.Substring($PatchDir.Length + 1)
        $dest = Join-Path $ContentDir $rel
        $destDir = Split-Path -Parent $dest
        if (-not (Test-Path $destDir)) { [void](New-Item -ItemType Directory -Path $destDir -Force) }
        Copy-Item -Path $pf.FullName -Destination $dest -Force
        if ($rel -ne 'Config\Coalesced.ini') {
            $addedFiles += $rel
        }
    }
    $addedFiles | Set-Content -Path $StateFile -Encoding UTF8
    Write-Host "Modernized Korean patch INSTALLED cleanly! (Vanilla Injustice.exe & ui_c_inGameFonts.xxx untouched)" -ForegroundColor Green
    Write-Host "Remember to set Steam Launch Options to: -LANGUAGEFORCOOKING=kor" -ForegroundColor Yellow
    exit 0
}

if ($Action -eq 'Uninstall') {
    if (Test-Path $BackupIni) {
        Move-Item -Path $BackupIni -Destination $IniPath -Force
        Write-Host "Restored vanilla Config\Coalesced.ini" -ForegroundColor Cyan
    }
    if (Test-Path $StateFile) {
        $addedFiles = Get-Content $StateFile
        foreach ($rel in $addedFiles) {
            $p = Join-Path $ContentDir $rel
            if (Test-Path $p) { Remove-Item -Path $p -Force }
        }
        Remove-Item -Path $StateFile -Force
        Write-Host "Removed $($addedFiles.Count) Korean patch files." -ForegroundColor Cyan
    }
    Write-Host "Restored to 100% VANILLA state (multiplayer-ready)!" -ForegroundColor Green
}
