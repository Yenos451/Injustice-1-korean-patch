# This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this
# file, You can obtain one at https://mozilla.org/MPL/2.0/.

param(
    [string]$Version = "1.0.0",
    [switch]$SkipSelfTest
)

$ErrorActionPreference = 'Stop'
$Root       = Split-Path -Parent $PSScriptRoot
$PatcherDir = Join-Path $Root 'Patcher'
$WorkDir    = Join-Path $Root 'Workspace'
$VanDir     = Join-Path $Root 'Vanilla_Files'
$BuildDir   = Join-Path $Root 'Build'
$OutExe     = Join-Path $BuildDir 'InjusticeKorPatcher.exe'
$TempDir    = Join-Path $BuildDir '_patcher_tmp'
$StageDir   = Join-Path $TempDir 'DynamicPayload'
$ZipPath    = Join-Path $TempDir 'PatchPayload.zip'
$MetaPath   = Join-Path $TempDir 'PatchMeta.txt'
$IcoPath    = Join-Path $TempDir 'InjusticeKorPatcher.ico'
$Utf8NoBom  = New-Object System.Text.UTF8Encoding($false)

$BatchDir    = Join-Path $WorkDir 'Translation\Batches'
$DlcBatchDir = Join-Path $WorkDir 'Translation\Batches_DLC'
$DlcUserDir  = Join-Path $WorkDir 'Translation\Batches_DLC_User'
$FontDir     = Join-Path $WorkDir 'Font'

$v2Gfx  = Join-Path $FontDir 'ui_c_inGameFonts_kor_v2.gfx'
$v2Dxt5 = Join-Path $FontDir 'ui_c_inGameFonts_kor_v2.dxt5'
$v2Meta = Join-Path $FontDir 'ui_c_inGameFonts_kor_v2_meta.json'

if (-not (Test-Path $v2Gfx) -or -not (Test-Path $v2Dxt5) -or -not (Test-Path $v2Meta)) {
    throw "Font v2 artifacts missing in $FontDir. Run Tools\BuildFontV2.ps1 first."
}

if (Test-Path $TempDir) { Remove-Item $TempDir -Recurse -Force }
[void](New-Item -ItemType Directory -Path (Join-Path $StageDir 'translation\dlc') -Force)
[void](New-Item -ItemType Directory -Path (Join-Path $StageDir 'font') -Force)

# Clean UTF-8 JSON serializer helper (no \uXXXX escaping for Korean, deterministic key order)
function Write-CleanJson($dict, $outPath) {
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine("{")
    $secKeys = @($dict.Keys | Sort-Object)
    for ($si = 0; $si -lt $secKeys.Count; $si++) {
        $sec = $secKeys[$si]
        $escSec = ($sec -replace '\\','\\' -replace '"','\"')
        [void]$sb.AppendLine("  `"$escSec`": {")
        $sub = $dict[$sec]
        $kKeys = @($sub.Keys | Sort-Object)
        for ($ki = 0; $ki -lt $kKeys.Count; $ki++) {
            $k = $kKeys[$ki]
            $v = [string]$sub[$k]
            $escK = ($k -replace '\\','\\' -replace '"','\"')
            $escV = ($v -replace '\\','\\' -replace '"','\"' -replace "`r",'\r' -replace "`n",'\n' -replace "`t",'\t')
            $comma = if ($ki -lt $kKeys.Count - 1) { "," } else { "" }
            [void]$sb.AppendLine("    `"$escK`": `"$escV`"$comma")
        }
        $sComma = if ($si -lt $secKeys.Count - 1) { "," } else { "" }
        [void]$sb.AppendLine("  }$sComma")
    }
    [void]$sb.AppendLine("}")
    [System.IO.File]::WriteAllText($outPath, $sb.ToString(), $Utf8NoBom)
}

try {
    Write-Host "[1/4] Staging ZERO-ORIGINAL-BYTES dynamic payload (JSON overrides + OFL Font v2)..." -ForegroundColor Cyan

    # 1a. Merge all main Batches/*.json (including 99_User_Overrides.json if present)
    $mainMerged = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
    $mainEntryCount = 0
    Get-ChildItem -File $BatchDir -Filter '*.json' | Sort-Object Name | ForEach-Object {
        $j = Get-Content $_.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        foreach ($sp in $j.PSObject.Properties) {
            if (-not $mainMerged.ContainsKey($sp.Name)) {
                $mainMerged[$sp.Name] = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
            }
            foreach ($kp in $sp.Value.PSObject.Properties) {
                $mainMerged[$sp.Name][$kp.Name] = [string]$kp.Value
            }
        }
    }
    foreach ($sec in $mainMerged.Keys) { $mainEntryCount += $mainMerged[$sec].Count }
    Write-CleanJson $mainMerged (Join-Path $StageDir 'translation\main_overrides.json')

    # 1b. Merge all 12 DLC packs (Batches_DLC + optional Batches_DLC_User) & write dlc_targets.json
    $dlcSpecs = @(
        @{ PackName='Batgirl';           EngRelPath='DLC\Localization\Batgirl\Config\Lang\Batgirl__DCFGame.eng.eni';                     KorRelPath='DLC\Localization\Batgirl\Config\Lang\Batgirl__DCFGame.kor.eni' },
        @{ PackName='BatgirlMissions';   EngRelPath='DLC\Localization\BatgirlMissions\Config\Lang\BatGirlMissions__DCFGame.eng.eni';     KorRelPath='DLC\Localization\BatgirlMissions\Config\Lang\BatGirlMissions__DCFGame.kor.eni' },
        @{ PackName='BlackestNightPack'; EngRelPath='DLC\Localization\BlackestNightPack\Config\Lang\BlackestNightPack__DCFGame.eng.eni'; KorRelPath='DLC\Localization\BlackestNightPack\Config\Lang\BlackestNightPack__DCFGame.kor.eni' },
        @{ PackName='Lobo';              EngRelPath='DLC\Localization\Lobo\Config\Lang\Lobo__DCFGame.eng.eni';                           KorRelPath='DLC\Localization\Lobo\Config\Lang\Lobo__DCFGame.kor.eni' },
        @{ PackName='LoboMissions';      EngRelPath='DLC\Localization\LoboMissions\Config\Lang\LoboMissions__DCFGame.eng.eni';           KorRelPath='DLC\Localization\LoboMissions\Config\Lang\LoboMissions__DCFGame.kor.eni' },
        @{ PackName='MartianManhunter';  EngRelPath='DLC\Localization\MartianManhunter\Config\Lang\MartianManhunter__DCFGame.eng.eni';   KorRelPath='DLC\Localization\MartianManhunter\Config\Lang\MartianManhunter__DCFGame.kor.eni' },
        @{ PackName='Scorpion';          EngRelPath='DLC\Localization\Scorpion\Config\Lang\Scorpion__DCFGame.eng.eni';                   KorRelPath='DLC\Localization\Scorpion\Config\Lang\Scorpion__DCFGame.kor.eni' },
        @{ PackName='ScorpionMissions';  EngRelPath='DLC\Localization\ScorpionMissions\Config\Lang\ScorpionMissions__DCFGame.eng.eni';   KorRelPath='DLC\Localization\ScorpionMissions\Config\Lang\ScorpionMissions__DCFGame.kor.eni' },
        @{ PackName='Superman_G';        EngRelPath='DLC\Localization\Superman_G\Config\Lang\Scorpion__DCFGame.eng.eni';                 KorRelPath='DLC\Localization\Superman_G\Config\Lang\Scorpion__DCFGame.kor.eni' },
        @{ PackName='Zatanna';           EngRelPath='DLC\Localization\Zatanna\Config\Lang\Zatanna__DCFGame.eng.eni';                     KorRelPath='DLC\Localization\Zatanna\Config\Lang\Zatanna__DCFGame.kor.eni' },
        @{ PackName='Zod';               EngRelPath='DLC\Localization\Zod\Config\Lang\Zod__DCFGame.eng.eni';                             KorRelPath='DLC\Localization\Zod\Config\Lang\Zod__DCFGame.kor.eni' },
        @{ PackName='ZodMissions';       EngRelPath='DLC\Localization\ZodMissions\Config\Lang\ZodMissions__DCFGame.eng.eni';             KorRelPath='DLC\Localization\ZodMissions\Config\Lang\ZodMissions__DCFGame.kor.eni' }
    )

    $dlcEntryCount = 0
    foreach ($sp in $dlcSpecs) {
        $dlcMerged = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
        foreach ($srcJson in @(
            (Join-Path $DlcBatchDir "$($sp.PackName).json"),
            (Join-Path $DlcUserDir  "$($sp.PackName).json")
        )) {
            if (Test-Path $srcJson) {
                $j = Get-Content $srcJson -Raw -Encoding UTF8 | ConvertFrom-Json
                foreach ($secProp in $j.PSObject.Properties) {
                    if (-not $dlcMerged.ContainsKey($secProp.Name)) {
                        $dlcMerged[$secProp.Name] = New-Object 'System.Collections.Hashtable'([System.StringComparer]::OrdinalIgnoreCase)
                    }
                    foreach ($kp in $secProp.Value.PSObject.Properties) {
                        $dlcMerged[$secProp.Name][$kp.Name] = [string]$kp.Value
                    }
                }
            }
        }
        foreach ($sec in $dlcMerged.Keys) { $dlcEntryCount += $dlcMerged[$sec].Count }
        Write-CleanJson $dlcMerged (Join-Path $StageDir "translation\dlc\$($sp.PackName).json")
    }
    [System.IO.File]::WriteAllText((Join-Path $StageDir 'translation\dlc_targets.json'), ($dlcSpecs | ConvertTo-Json -Depth 3), $Utf8NoBom)

    # 1c. Copy 100% original Noto Sans KR (SIL OFL 1.1) Font v2 atlas files
    Copy-Item $v2Gfx  (Join-Path $StageDir 'font\ui_c_inGameFonts_kor_v2.gfx') -Force
    Copy-Item $v2Dxt5 (Join-Path $StageDir 'font\ui_c_inGameFonts_kor_v2.dxt5') -Force
    Copy-Item $v2Meta (Join-Path $StageDir 'font\ui_c_inGameFonts_kor_v2_meta.json') -Force

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($StageDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $zipInfo = Get-Item $ZipPath
    $totalEntries = $mainEntryCount + $dlcEntryCount
    Write-Host ("  Dynamic PatchPayload.zip created: {0:N0} bytes ({1:N2} MB) | {2:N0} Korean entries | 0% original game bytes" -f $zipInfo.Length, ($zipInfo.Length / 1MB), $totalEntries) -ForegroundColor Green

    $fm = Get-Content $v2Meta -Raw -Encoding UTF8 | ConvertFrom-Json
    $fontSummary = "{0} {1} ({2}x{3} GPU 아틀라스, {4:N0}자)" -f $fm.FontFamily, $fm.FontWeight, $fm.TexWidth, $fm.TexHeight, $fm.GlyphCount
    $buildDate = (Get-Date).ToString("yyyy-MM-dd")
    $metaText = @(
        "Version=$Version",
        "BuildDate=$buildDate",
        "FontSummary=$fontSummary",
        ("TranslationSummary=본편 + DLC 12종 전면 재번역 ({0:N0}건)" -f $totalEntries)
    ) -join "`r`n"
    [System.IO.File]::WriteAllText($MetaPath, $metaText, $Utf8NoBom)

    Write-Host "[2/4] Generating custom InjusticeKorPatcher.ico..." -ForegroundColor Cyan
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap(256, 256)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $rect = New-Object System.Drawing.Rectangle(0, 0, 256, 256)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(30, 42, 72),
        [System.Drawing.Color]::FromArgb(14, 18, 28),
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
    $g.DrawString("한", $font, $shadowBrush, (New-Object System.Drawing.RectangleF(5, 11, 256, 256)), $sf)
    $g.DrawString("한", $font, $goldBrush, (New-Object System.Drawing.RectangleF(0, 6, 256, 256)), $sf)
    $g.Dispose()

    $pngMs = New-Object System.IO.MemoryStream
    $bmp.Save($pngMs, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytes = $pngMs.ToArray()
    $pngMs.Dispose(); $bmp.Dispose()

    $icoFs = [System.IO.File]::Create($IcoPath)
    $bw = New-Object System.IO.BinaryWriter($icoFs)
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$pngBytes.Length); $bw.Write([uint32]22)
    $bw.Write($pngBytes)
    $bw.Dispose(); $icoFs.Dispose()

    Write-Host "[3/4] Compiling standalone dynamic Build\InjusticeKorPatcher.exe..." -ForegroundColor Cyan
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    if (-not (Test-Path $csc)) { throw "csc.exe not found!" }

    $cscArgs = @(
        '/nologo',
        '/target:winexe',
        '/optimize+',
        '/platform:anycpu',
        '/utf8output',
        "/out:$OutExe",
        "/win32icon:$IcoPath",
        "/resource:$ZipPath,PatchPayload.zip",
        "/resource:$MetaPath,PatchMeta.txt",
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.IO.Compression.dll',
        '/r:System.IO.Compression.FileSystem.dll',
        '/r:System.Web.Extensions.dll',
        (Join-Path $Root 'Tools\InjusticeCore.cs'),
        (Join-Path $PatcherDir 'PatcherCore.cs'),
        (Join-Path $PatcherDir 'MainForm.cs'),
        (Join-Path $PatcherDir 'Program.cs'),
        (Join-Path $PatcherDir 'AssemblyInfo.cs')
    )

    $out = & $csc @cscArgs 2>&1
    if ($LASTEXITCODE -ne 0) {
        $out | ForEach-Object { Write-Host $_ -ForegroundColor Red }
        throw "csc.exe compilation failed with exit code $LASTEXITCODE"
    }
    $exeInfo = Get-Item $OutExe
    Write-Host ("  Built Build\InjusticeKorPatcher.exe ({0:N0} bytes / {1:N2} MB, dynamic zero-original-bytes)" -f $exeInfo.Length, ($exeInfo.Length / 1MB)) -ForegroundColor Green

    if (-not $SkipSelfTest) {
        if (-not (Test-Path (Join-Path $VanDir 'Injustice.exe'))) {
            Write-Host "[4/4] Vanilla_Files not present; running --verify only..." -ForegroundColor Yellow
            & $OutExe --verify
            if ($LASTEXITCODE -ne 0) { throw "--verify failed!" }
        } else {
            Write-Host "[4/4] Running full dynamic end-to-end install/reinstall/uninstall test against real Vanilla files..." -ForegroundColor Cyan
            $mockRoot = Join-Path $TempDir 'MockGame'
            $mockContent = Join-Path $mockRoot 'DiscContentPCG'
            [void](New-Item -ItemType Directory -Path (Join-Path $mockContent 'Config') -Force)
            [void](New-Item -ItemType Directory -Path (Join-Path $mockContent 'Localization') -Force)
            [void](New-Item -ItemType Directory -Path (Join-Path $mockContent 'Asset') -Force)

            # Copy real Vanilla files into mock game directory
            Copy-Item (Join-Path $VanDir 'Injustice.exe') (Join-Path $mockContent 'Injustice.exe') -Force
            Copy-Item (Join-Path $VanDir 'Config\Coalesced.ini') (Join-Path $mockContent 'Config\Coalesced.ini') -Force
            Copy-Item (Join-Path $VanDir 'Localization\Coalesced.eng') (Join-Path $mockContent 'Localization\Coalesced.eng') -Force
            Copy-Item (Join-Path $VanDir 'Asset\ui_c_inGameFonts_jpn.xxx') (Join-Path $mockContent 'Asset\ui_c_inGameFonts_jpn.xxx') -Force
            foreach ($sp in $dlcSpecs) {
                $src = Join-Path $VanDir $sp.EngRelPath
                $dst = Join-Path $mockContent $sp.EngRelPath
                [void](New-Item -ItemType Directory -Path (Split-Path -Parent $dst) -Force)
                Copy-Item $src $dst -Force
            }

            $vanIniHash = (Get-FileHash (Join-Path $mockContent 'Config\Coalesced.ini') -Algorithm SHA256).Hash

            function Invoke-ExeSync([string[]]$argList) {
                $p = Start-Process -FilePath $OutExe -ArgumentList $argList -Wait -PassThru -NoNewWindow
                return $p.ExitCode
            }

            # Test 1: --verify
            if ((Invoke-ExeSync @('--verify')) -ne 0) { throw "--verify failed!" }

            # Test 2: --install (dynamic assembly of all 15 files!)
            if ((Invoke-ExeSync @('--install', "`"$mockRoot`"")) -ne 0) { throw "--install failed!" }

            foreach ($req in @(
                'Config\Coalesced.ini',
                'Config\Coalesced.ini.vanilla_bak',
                'Localization\Coalesced.kor',
                'Asset\ui_c_inGameFonts_kor.xxx',
                'DLC\Localization\Batgirl\Config\Lang\Batgirl__DCFGame.kor.eni',
                'DLC\Localization\MartianManhunter\Config\Lang\MartianManhunter__DCFGame.kor.eni',
                'DLC\Localization\Zatanna\Config\Lang\Zatanna__DCFGame.kor.eni',
                'korean_patch_installed_files.txt'
            )) {
                if (-not (Test-Path (Join-Path $mockContent $req))) { throw "Dynamic install missing: $req" }
            }

            # Verify dynamically generated DLC .kor.eni is UTF-16BE (FE FF)!
            Add-Type -Path (Join-Path $Root 'Tools\InjusticeCore.cs')
            $enc = ""
            $bgTxt = [InjusticeKorTools.InjusticeCore]::DecodeEniFile((Join-Path $mockContent 'DLC\Localization\Batgirl\Config\Lang\Batgirl__DCFGame.kor.eni'), [ref]$enc)
            if ($enc -ne 'UTF-16BE' -or $bgTxt -notmatch 'Batgirl=배트걸') {
                throw "Dynamic DLC Batgirl verification failed (enc=$enc)!"
            }

            # Verify dynamically generated Font v2 .xxx matches Build\Modernized_Patch byte-for-byte!
            $modFont = Join-Path $BuildDir 'Modernized_Patch\Asset\ui_c_inGameFonts_kor.xxx'
            if (Test-Path $modFont) {
                $h1 = (Get-FileHash $modFont -Algorithm SHA256).Hash
                $h2 = (Get-FileHash (Join-Path $mockContent 'Asset\ui_c_inGameFonts_kor.xxx') -Algorithm SHA256).Hash
                if ($h1 -ne $h2) { throw "Dynamic Font v2 .xxx SHA-256 mismatch vs Build\Modernized_Patch!" }
            }

            # Verify dynamically generated Coalesced.kor decrypts cleanly and contains retranslated Korean!
            [InjusticeKorTools.InjusticeCore]::InitAesKeyFromExe((Join-Path $mockContent 'Injustice.exe'), (Join-Path $mockContent 'Config\Coalesced.ini.vanilla_bak'))
            $rtKor = [InjusticeKorTools.InjusticeCore]::UnpackCoalesced((Join-Path $mockContent 'Localization\Coalesced.kor'))
            if ($rtKor.Count -ne 2 -or $rtKor[0].Content -notmatch 'Batman=배트맨') {
                throw "Dynamic Coalesced.kor verification failed!"
            }

            # Test 3: Re-install (must keep vanilla backup intact!)
            if ((Invoke-ExeSync @('--install', "`"$mockRoot`"")) -ne 0) { throw "Re-install failed!" }
            if ((Get-FileHash (Join-Path $mockContent 'Config\Coalesced.ini.vanilla_bak') -Algorithm SHA256).Hash -ne $vanIniHash) {
                throw "Vanilla backup corrupted on reinstall!"
            }

            # Test 4: --uninstall (must restore vanilla Coalesced.ini byte-for-byte & clean all added files!)
            if ((Invoke-ExeSync @('--uninstall', "`"$mockRoot`"")) -ne 0) { throw "--uninstall failed!" }
            if ((Get-FileHash (Join-Path $mockContent 'Config\Coalesced.ini') -Algorithm SHA256).Hash -ne $vanIniHash) {
                throw "Uninstall failed to restore exact vanilla Coalesced.ini!"
            }
            if (Test-Path (Join-Path $mockContent 'Asset\ui_c_inGameFonts_kor.xxx')) { throw "Font package leftover after uninstall!" }
            if (Test-Path (Join-Path $mockContent 'Localization\Coalesced.kor')) { throw "Coalesced.kor leftover after uninstall!" }
            if (Test-Path (Join-Path $mockContent 'DLC\Localization\Batgirl\Config\Lang\Batgirl__DCFGame.kor.eni')) { throw "DLC .kor.eni leftover after uninstall!" }

            Write-Host "  ALL 4 DYNAMIC END-TO-END TESTS PASSED! (0% original bytes, AES runtime key, UTF-16BE DLC, SHA-256 Font v2 match, exact vanilla restore)" -ForegroundColor Green
        }
    }

    Write-Host "`nStandalone zero-original-bytes dynamic patcher ready at: $OutExe" -ForegroundColor Green
}
finally {
    if (Test-Path $TempDir) { Remove-Item $TempDir -Recurse -Force -ErrorAction SilentlyContinue }
}
