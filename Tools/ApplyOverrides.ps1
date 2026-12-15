param(
    [switch]$RebuildPatch
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Add-Type -Path (Join-Path $PSScriptRoot 'InjusticeCore.cs')

$WorkDir   = Join-Path $Root 'Workspace'
$BatchDir  = Join-Path $WorkDir 'Translation\Batches'
$DlcBatDir = Join-Path $WorkDir 'Translation\Batches_DLC'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

if (-not (Test-Path $BatchDir))  { [void](New-Item -ItemType Directory -Path $BatchDir -Force) }
if (-not (Test-Path $DlcBatDir)) { [void](New-Item -ItemType Directory -Path $DlcBatDir -Force) }

# Helper: apply overrides dictionary (Section -> Key -> Value) onto an INI template (preserving comments, blank lines, order, and all keys)
function Apply-IniOverrides {
    param(
        [string]$EngTemplatePath,
        [string]$BaseKorPath,
        [hashtable]$Overrides,
        [string]$OutKorPath
    )

    $engLines = [System.IO.File]::ReadAllLines($EngTemplatePath, $Utf8NoBom)
    $baseKorMap = if (Test-Path $BaseKorPath) {
        [InjusticeKorTools.InjusticeCore]::ParseIniSections([System.IO.File]::ReadAllText($BaseKorPath, $Utf8NoBom))
    } else {
        New-Object 'System.Collections.Generic.Dictionary[string,System.Collections.Generic.Dictionary[string,string]]'([System.StringComparer]::OrdinalIgnoreCase)
    }

    $outLines = New-Object System.Collections.Generic.List[string]
    $curSec = ""
    $appliedCount = 0

    foreach ($line in $engLines) {
        $t = $line.Trim()
        if ($t.StartsWith("[") -and $t.EndsWith("]")) {
            $curSec = $t.Substring(1, $t.Length - 2)
            $outLines.Add($line)
            continue
        }
        $eq = $line.IndexOf('=')
        if ($eq -gt 0 -and -not $t.StartsWith(";")) {
            $key = $line.Substring(0, $eq).Trim()
            $engVal = $line.Substring($eq + 1)
            $engQuoted = ($engVal.Length -ge 2 -and $engVal.StartsWith('"') -and $engVal.EndsWith('"'))

            $chosenVal = $null
            $isPureButtonSeq = ($engVal -match '^"?(\[[^\]]+\]|\s|\+|,|/|->)+"?$')
            if (-not $isPureButtonSeq -and $Overrides.ContainsKey($curSec) -and $Overrides[$curSec].ContainsKey($key)) {
                $val = [string]$Overrides[$curSec][$key]
                # Automatically preserve subtitle frame timing prefix (e.g. "120,240,") from English source
                $engUnquoted = if ($engQuoted) { $engVal.Substring(1, $engVal.Length - 2) } else { $engVal }
                if ($engUnquoted -match '^(\d+,\d+,)' -and $val -notmatch '^"?\d+,\d+,') {
                    $prefix = $Matches[1]
                    if ($val.Length -ge 2 -and $val.StartsWith('"') -and $val.EndsWith('"')) {
                        $val = '"' + $prefix + $val.Substring(1)
                    } else {
                        $val = $prefix + $val
                    }
                }
                # Preserve quoting conventions cleanly
                if ($engQuoted -and -not ($val.Length -ge 2 -and $val.StartsWith('"') -and $val.EndsWith('"'))) {
                    $val = '"' + $val + '"'
                } elseif (-not $engQuoted -and ($val.StartsWith(' ') -or $val.EndsWith(' ')) -and -not ($val.StartsWith('"') -and $val.EndsWith('"'))) {
                    $val = '"' + $val + '"'
                }
                $chosenVal = $val
                $appliedCount++
            } elseif ($baseKorMap.ContainsKey($curSec) -and $baseKorMap[$curSec].ContainsKey($key)) {
                $chosenVal = $baseKorMap[$curSec][$key]
            } else {
                # Restores any keys missing in the old 2014 patch from Vanilla English (sanitize U+00B7 middot missing in v1 font)
                $chosenVal = $engVal.Replace(([char]0x00B7).ToString(), '-')
            }
            $outLines.Add("$key=$chosenVal")
        } else {
            $outLines.Add($line)
        }
    }

    [System.IO.File]::WriteAllText($OutKorPath, ($outLines -join "`r`n") + "`r`n", $Utf8NoBom)
    return $appliedCount
}

# Load all main DCFGame batch JSONs (sorted by name)
$mainOverrides = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
$batchFiles = Get-ChildItem -File $BatchDir -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name
foreach ($bf in $batchFiles) {
    $json = Get-Content $bf.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($secProp in $json.PSObject.Properties) {
        $sec = $secProp.Name
        if (-not $mainOverrides.ContainsKey($sec)) {
            $mainOverrides[$sec] = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
        }
        foreach ($kvProp in $secProp.Value.PSObject.Properties) {
            $mainOverrides[$sec][$kvProp.Name] = [string]$kvProp.Value
        }
    }
    Write-Host "  Loaded main batch: $($bf.Name)" -ForegroundColor Cyan
}

# Use original unpacked DCFGame.kor as base fallback if snapshot doesn't exist yet
$korPath = Join-Path $WorkDir 'Localization\kor\DCFGame.kor'
$baseSnap = Join-Path $WorkDir 'Localization\kor\DCFGame.kor.v0_base'
if (-not (Test-Path $baseSnap)) {
    Copy-Item -Path $korPath -Destination $baseSnap -Force
}

$applied = Apply-IniOverrides `
    -EngTemplatePath (Join-Path $WorkDir 'Localization\eng\DCFGame.eng') `
    -BaseKorPath $baseSnap `
    -Overrides $mainOverrides `
    -OutKorPath $korPath

Write-Host "Applied $applied override entries to DCFGame.kor (all Vanilla keys preserved)." -ForegroundColor Green

# Load and apply DLC batch JSONs if present (filename matches PackName, e.g. Batgirl.json)
# Optional user overrides in Batches_DLC_User\<PackName>.json layer cleanly on top of base DLC batches.
$DlcUserDir = Join-Path $WorkDir 'Translation\Batches_DLC_User'
$dlcManifest = Get-Content (Join-Path $WorkDir 'Localization\dlc_kor\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($m in $dlcManifest) {
    $dlcBatch = Join-Path $DlcBatDir "$($m.PackName).json"
    $dlcUserBatch = Join-Path $DlcUserDir "$($m.PackName).json"
    if ((Test-Path $dlcBatch) -or (Test-Path $dlcUserBatch)) {
        $dlcOv = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
        foreach ($srcJson in @($dlcBatch, $dlcUserBatch)) {
            if (Test-Path $srcJson) {
                $json = Get-Content $srcJson -Raw -Encoding UTF8 | ConvertFrom-Json
                foreach ($secProp in $json.PSObject.Properties) {
                    $sec = $secProp.Name
                    if (-not $dlcOv.ContainsKey($sec)) {
                        $dlcOv[$sec] = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
                    }
                    foreach ($kvProp in $secProp.Value.PSObject.Properties) {
                        $dlcOv[$sec][$kvProp.Name] = [string]$kvProp.Value
                    }
                }
            }
        }
        $kFile = Join-Path $WorkDir "Localization\dlc_kor\$($m.KorLocalFile)"
        $kSnap = "$kFile.v0_base"
        if (-not (Test-Path $kSnap)) { Copy-Item -Path $kFile -Destination $kSnap -Force }
        $c = Apply-IniOverrides `
            -EngTemplatePath (Join-Path $WorkDir "Localization\dlc_eng\$($m.EngLocalFile)") `
            -BaseKorPath $kSnap `
            -Overrides $dlcOv `
            -OutKorPath $kFile
        Write-Host "  Applied $c override entries to DLC $($m.PackName)" -ForegroundColor Green
    }
}

if ($RebuildPatch) {
    & (Join-Path $PSScriptRoot 'BuildPatch.ps1')
} else {
    & (Join-Path $PSScriptRoot 'Validate.ps1')
}
