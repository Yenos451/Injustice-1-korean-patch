// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using InjusticeKorTools;
using Microsoft.Win32;

namespace InjusticeKorPatcher
{
    public enum PatchInstallState
    {
        InvalidPath,
        Vanilla,
        Installed
    }

    public class PatchStatusInfo
    {
        public PatchInstallState State;
        public string ContentDir;
        public int AddedFileCount;
        public bool HasVanillaBackup;
        public bool HasFontPackage;
        public string InstalledVersion;
        public string Summary;
    }

    public class PayloadMeta
    {
        public string Version = "1.0.0";
        public string BuildDate = "";
        public string FontSummary = "Noto Sans KR SemiBold (4096x2048 GPU 아틀라스, 2,549자)";
        public string TranslationSummary = "본편 + DLC 12종 100% 전면 재번역 (10,188건)";
        public int PayloadFileCount = 0;
        public long PayloadUncompressedBytes = 0;
    }

    internal class DlcTargetInfo
    {
        public string PackName { get; set; }
        public string EngRelPath { get; set; }
        public string KorRelPath { get; set; }
    }

    internal class FontV2Meta
    {
        public int TexWidth { get; set; }
        public int TexHeight { get; set; }
        public int GlyphCount { get; set; }
        public string FontFamily { get; set; }
        public string FontWeight { get; set; }
    }

    public static class PatcherCore
    {
        public const string LaunchOption = "-LANGUAGEFORCOOKING=kor";
        public const string SteamAppId = "242700";
        public const string PayloadResourceName = "PatchPayload.zip";
        public const string MetaResourceName = "PatchMeta.txt";

        private const string BackupIniRel = @"Config\Coalesced.ini.vanilla_bak";
        private const string StateFileName = "korean_patch_installed_files.txt";
        private const string VersionFileName = "korean_patch_version.txt";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static PayloadMeta GetPayloadMeta()
        {
            var meta = new PayloadMeta();
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(MetaResourceName))
            {
                if (s != null)
                {
                    using (var sr = new StreamReader(s, Encoding.UTF8))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            int eq = line.IndexOf('=');
                            if (eq <= 0) continue;
                            string k = line.Substring(0, eq).Trim();
                            string v = line.Substring(eq + 1).Trim();
                            if (k == "Version") meta.Version = v;
                            else if (k == "BuildDate") meta.BuildDate = v;
                            else if (k == "FontSummary") meta.FontSummary = v;
                            else if (k == "TranslationSummary") meta.TranslationSummary = v;
                        }
                    }
                }
            }

            using (var zs = asm.GetManifestResourceStream(PayloadResourceName))
            {
                if (zs != null)
                {
                    using (var zip = new ZipArchive(zs, ZipArchiveMode.Read))
                    {
                        int count = 0;
                        long bytes = 0;
                        foreach (var e in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(e.Name)) continue;
                            count++;
                            bytes += e.Length;
                        }
                        meta.PayloadFileCount = count;
                        meta.PayloadUncompressedBytes = bytes;
                    }
                }
            }

            return meta;
        }

        public static string DetectInjusticeDir()
        {
            var steamRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var v = k != null ? k.GetValue("SteamPath") as string : null;
                    if (!string.IsNullOrEmpty(v)) steamRoots.Add(v.Replace('/', '\\'));
                }
            }
            catch { }

            foreach (string regPath in new[] {
                @"SOFTWARE\WOW6432Node\Valve\Steam",
                @"SOFTWARE\Valve\Steam"
            })
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(regPath))
                    {
                        var v = k != null ? k.GetValue("InstallPath") as string : null;
                        if (!string.IsNullOrEmpty(v)) steamRoots.Add(v.Replace('/', '\\'));
                    }
                }
                catch { }
            }

            foreach (string drive in new[] { "C:", "D:", "E:", "F:" })
            {
                string p1 = drive + @"\Program Files (x86)\Steam";
                string p2 = drive + @"\SteamLibrary";
                if (Directory.Exists(p1)) steamRoots.Add(p1);
                if (Directory.Exists(p2)) steamRoots.Add(p2);
            }

            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in steamRoots)
            {
                libraries.Add(root);
                string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string text = File.ReadAllText(vdf, Encoding.UTF8);
                        foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                        {
                            string lib = m.Groups[1].Value.Replace(@"\\", @"\");
                            if (Directory.Exists(lib)) libraries.Add(lib);
                        }
                    }
                    catch { }
                }
            }

            foreach (string lib in libraries)
            {
                string acf = Path.Combine(lib, @"steamapps\appmanifest_" + SteamAppId + ".acf");
                if (File.Exists(acf))
                {
                    try
                    {
                        string text = File.ReadAllText(acf, Encoding.UTF8);
                        var m = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"");
                        if (m.Success)
                        {
                            string candidate = Path.Combine(lib, @"steamapps\common\" + m.Groups[1].Value);
                            if (ResolveContentDir(candidate) != null) return candidate;
                        }
                    }
                    catch { }
                }

                foreach (string folderName in new[] {
                    "InjusticeGodsAmongUs_UltimateEdition",
                    "Injustice Gods Among Us Ultimate Edition"
                })
                {
                    string candidate = Path.Combine(lib, @"steamapps\common\" + folderName);
                    if (ResolveContentDir(candidate) != null) return candidate;
                }
            }

            return null;
        }

        public static string ResolveContentDir(string inputDir)
        {
            if (string.IsNullOrWhiteSpace(inputDir)) return null;
            string dir = inputDir.Trim().TrimEnd('\\', '/');
            if (!Directory.Exists(dir)) return null;

            string sub = Path.Combine(dir, "DiscContentPCG");
            if (File.Exists(Path.Combine(sub, @"Config\Coalesced.ini")))
                return sub;

            if (File.Exists(Path.Combine(dir, @"Config\Coalesced.ini")))
                return dir;

            return null;
        }

        public static PatchStatusInfo GetStatus(string inputDir)
        {
            string contentDir = ResolveContentDir(inputDir);
            if (contentDir == null)
            {
                return new PatchStatusInfo
                {
                    State = PatchInstallState.InvalidPath,
                    Summary = "유효한 인저스티스 1 게임 폴더(DiscContentPCG)를 선택하세요."
                };
            }

            string stateFile = Path.Combine(contentDir, StateFileName);
            string bakFile = Path.Combine(contentDir, BackupIniRel);
            string fontFile = Path.Combine(contentDir, @"Asset\ui_c_inGameFonts_kor.xxx");
            string verFile = Path.Combine(contentDir, VersionFileName);

            bool hasBackup = File.Exists(bakFile);
            bool hasFont = File.Exists(fontFile);
            string installedVer = null;
            try
            {
                if (File.Exists(verFile)) installedVer = File.ReadAllText(verFile, Encoding.UTF8).Trim();
            }
            catch { }

            if (File.Exists(stateFile))
            {
                int count = 0;
                try { count = ReadNonEmptyLines(stateFile).Count; } catch { }
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(installedVer)) parts.Add(installedVer);
                if (count > 0) parts.Add(string.Format("추가 파일 {0}개", count));
                parts.Add("순정 백업 " + (hasBackup ? "보존됨" : "없음"));
                return new PatchStatusInfo
                {
                    State = PatchInstallState.Installed,
                    ContentDir = contentDir,
                    AddedFileCount = count,
                    HasVanillaBackup = hasBackup,
                    HasFontPackage = hasFont,
                    InstalledVersion = installedVer,
                    Summary = string.Format("한글 패치 설치됨 ({0})", string.Join(" | ", parts.ToArray()))
                };
            }

            if (hasFont)
            {
                return new PatchStatusInfo
                {
                    State = PatchInstallState.Installed,
                    ContentDir = contentDir,
                    AddedFileCount = 0,
                    HasVanillaBackup = hasBackup,
                    HasFontPackage = true,
                    Summary = "한글 패치 파일이 감지됨 (수동 설치 상태 - 업데이트 설치 권장)"
                };
            }

            return new PatchStatusInfo
            {
                State = PatchInstallState.Vanilla,
                ContentDir = contentDir,
                AddedFileCount = 0,
                HasVanillaBackup = hasBackup,
                HasFontPackage = false,
                Summary = "영문 순정 상태 (한글 패치 미설치)"
            };
        }

        private static byte[] ReadZipBytes(ZipArchive zip, string entryPath)
        {
            var e = zip.GetEntry(entryPath) ?? zip.GetEntry(entryPath.Replace('/', '\\'));
            if (e == null) throw new FileNotFoundException("내장 동적 패치 리소스를 찾을 수 없습니다: " + entryPath);
            using (var s = e.Open())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static string ReadZipUtf8(ZipArchive zip, string entryPath)
        {
            return Utf8NoBom.GetString(ReadZipBytes(zip, entryPath));
        }

        private static Dictionary<string, Dictionary<string, string>> ParseOverrideJson(string jsonText)
        {
            var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(jsonText)) return map;

            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var rootObj = ser.Deserialize<Dictionary<string, object>>(jsonText);
            if (rootObj == null) return map;

            foreach (var secKv in rootObj)
            {
                var sub = secKv.Value as Dictionary<string, object>;
                if (sub == null) continue;
                var secDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in sub)
                    secDict[kv.Key] = kv.Value != null ? kv.Value.ToString() : "";
                map[secKv.Key] = secDict;
            }
            return map;
        }

        /// <summary>
        /// Zero-Original-Bytes Dynamic Patcher:
        /// Reads user's locally installed vanilla Steam files (Injustice.exe, Coalesced.ini,
        /// Coalesced.eng, DLC *.eng.eni, ui_c_inGameFonts_jpn.xxx) and dynamically constructs
        /// all 15 Korean patch files using only embedded original translations &amp; OFL font atlas.
        /// </summary>
        public static void Install(string inputDir, Action<string> log, Action<int> progress)
        {
            string contentDir = ResolveContentDir(inputDir);
            if (contentDir == null)
                throw new DirectoryNotFoundException("유효한 게임 폴더(DiscContentPCG\\Config\\Coalesced.ini)를 찾을 수 없습니다.");

            string exePath = Path.Combine(contentDir, "Injustice.exe");
            string iniPath = Path.Combine(contentDir, @"Config\Coalesced.ini");
            string bakPath = Path.Combine(contentDir, BackupIniRel);
            string engCoalescedPath = Path.Combine(contentDir, @"Localization\Coalesced.eng");
            string korCoalescedPath = Path.Combine(contentDir, @"Localization\Coalesced.kor");
            string jpnFontPath = Path.Combine(contentDir, @"Asset\ui_c_inGameFonts_jpn.xxx");
            string korFontPath = Path.Combine(contentDir, @"Asset\ui_c_inGameFonts_kor.xxx");
            string statePath = Path.Combine(contentDir, StateFileName);
            string verPath = Path.Combine(contentDir, VersionFileName);

            if (!File.Exists(exePath))
                throw new FileNotFoundException("순정 Injustice.exe를 찾을 수 없습니다.", exePath);
            if (!File.Exists(engCoalescedPath))
                throw new FileNotFoundException("순정 Localization\\Coalesced.eng를 찾을 수 없습니다.", engCoalescedPath);
            if (!File.Exists(jpnFontPath))
                throw new FileNotFoundException("순정 Asset\\ui_c_inGameFonts_jpn.xxx를 찾을 수 없습니다.", jpnFontPath);

            if (log != null) log("대상 폴더: " + contentDir);
            if (progress != null) progress(5);

            // 1. Preserve original vanilla Coalesced.ini backup (never overwrite existing backup)
            if (!File.Exists(bakPath))
            {
                File.Copy(iniPath, bakPath, false);
                if (log != null) log("[1/6] 순정 Config\\Coalesced.ini -> Coalesced.ini.vanilla_bak 백업 완료");
            }
            else
            {
                if (log != null) log("[1/6] 기존 순정 백업(Coalesced.ini.vanilla_bak) 유지됨");
            }

            // 2. Dynamically read AES-256 key from user's own Injustice.exe
            if (log != null) log("[2/6] 사용자 Injustice.exe에서 동적 암호화 테이블 확인 중...");
            InjusticeCore.InitAesKeyFromExe(exePath, bakPath);
            if (progress != null) progress(15);

            var addedFiles = new List<string>();
            var asm = Assembly.GetExecutingAssembly();
            using (var zs = asm.GetManifestResourceStream(PayloadResourceName))
            {
                if (zs == null)
                    throw new InvalidOperationException("내장 동적 패치 데이터(PatchPayload.zip)를 찾을 수 없습니다.");

                using (var zip = new ZipArchive(zs, ZipArchiveMode.Read))
                {
                    // 3. Dynamically patch Config\Coalesced.ini from vanilla backup
                    if (log != null) log("[3/6] Config\\Coalesced.ini에 [GFxFonts.kor] / [GFxFontLib.kor] 동적 적용 중...");
                    var cfgEntries = InjusticeCore.UnpackCoalesced(bakPath);
                    bool patchedEngine = false;
                    foreach (var ce in cfgEntries)
                    {
                        if (ce.Path.EndsWith("PCG-DCFEngine.ini", StringComparison.OrdinalIgnoreCase))
                        {
                            ce.Content = InjusticeCore.PatchEngineIniForKor(ce.Content);
                            patchedEngine = true;
                            break;
                        }
                    }
                    if (!patchedEngine)
                        throw new InvalidOperationException("Coalesced.ini 내부에서 PCG-DCFEngine.ini를 찾을 수 없습니다.");
                    InjusticeCore.PackCoalesced(iniPath, cfgEntries);
                    if (log != null) log(string.Format("  생성 완료: Config\\Coalesced.ini ({0:N0} bytes)", new FileInfo(iniPath).Length));
                    if (progress != null) progress(30);

                    // 4. Dynamically assemble Localization\Coalesced.kor from user's Coalesced.eng + embedded overrides
                    if (log != null) log("[4/6] 순정 Coalesced.eng 기반 Localization\\Coalesced.kor 동적 조립 중...");
                    var engEntries = InjusticeCore.UnpackCoalesced(engCoalescedPath);
                    string engDcf = null, engLaunch = null;
                    foreach (var ee in engEntries)
                    {
                        if (ee.Path.Equals(@"..\DCFGame\Localization\eng\DCFGame.eng", StringComparison.OrdinalIgnoreCase))
                            engDcf = ee.Content;
                        else if (ee.Path.Equals(@"..\DCFGame\Localization\eng\Launch.eng", StringComparison.OrdinalIgnoreCase))
                            engLaunch = ee.Content;
                    }
                    if (engDcf == null || engLaunch == null)
                        throw new InvalidOperationException("순정 Coalesced.eng에서 DCFGame.eng 또는 Launch.eng를 찾을 수 없습니다.");

                    var mainOverrides = ParseOverrideJson(ReadZipUtf8(zip, "translation/main_overrides.json"));
                    int mainApplied;
                    string korDcf = InjusticeCore.ApplyIniOverridesToString(engDcf, mainOverrides, out mainApplied);

                    var korEntries = new List<CoalescedEntry>
                    {
                        new CoalescedEntry { Path = @"..\DCFGame\Localization\kor\DCFGame.kor", Content = korDcf, IsUnicode = true },
                        new CoalescedEntry { Path = @"..\DCFGame\Localization\kor\Launch.kor", Content = engLaunch, IsUnicode = true }
                    };
                    InjusticeCore.PackCoalesced(korCoalescedPath, korEntries);
                    addedFiles.Add(@"Localization\Coalesced.kor");
                    if (log != null) log(string.Format("  생성 완료: Localization\\Coalesced.kor ({0:N0} bytes, 번역 {1:N0}건 적용)", new FileInfo(korCoalescedPath).Length, mainApplied));
                    if (progress != null) progress(55);

                    // 5. Dynamically assemble all 12 DLC *.kor.eni files from user's *.eng.eni (UTF-16BE FE-FF)
                    var ser = new JavaScriptSerializer();
                    var dlcTargets = ser.Deserialize<List<DlcTargetInfo>>(ReadZipUtf8(zip, "translation/dlc_targets.json"));
                    if (log != null) log(string.Format("[5/6] DLC 한글화 파일 {0}종 동적 조립 중 (UTF-16BE)...", dlcTargets.Count));

                    int dlcIdx = 0;
                    int dlcBuilt = 0;
                    foreach (var dt in dlcTargets)
                    {
                        dlcIdx++;
                        string srcEngEni = Path.Combine(contentDir, dt.EngRelPath);
                        if (!File.Exists(srcEngEni))
                        {
                            if (log != null) log("  건너뜀 (미설치 DLC): " + dt.PackName);
                            continue;
                        }
                        string enc;
                        string engText = InjusticeCore.DecodeEniFile(srcEngEni, out enc);
                        var dlcOv = ParseOverrideJson(ReadZipUtf8(zip, "translation/dlc/" + dt.PackName + ".json"));
                        int dlcApplied;
                        string korText = InjusticeCore.ApplyIniOverridesToString(engText, dlcOv, out dlcApplied);

                        string outKorEni = Path.Combine(contentDir, dt.KorRelPath);
                        InjusticeCore.EncodeEniFile(outKorEni, korText, true);
                        addedFiles.Add(dt.KorRelPath);
                        dlcBuilt++;

                        if (log != null) log(string.Format("  생성 ({0}/{1}): {2} ({3:N0} bytes, {4}건)",
                            dlcIdx, dlcTargets.Count, dt.PackName, new FileInfo(outKorEni).Length, dlcApplied));
                        if (progress != null) progress(55 + (dlcIdx * 25) / Math.Max(1, dlcTargets.Count));
                    }

                    // 6. Dynamically assemble Font v2 GPU Texture Atlas Asset\ui_c_inGameFonts_kor.xxx
                    if (log != null) log("[6/6] 순정 일본어 폰트 컨테이너 기반 Font v2 GPU 아틀라스 동적 조립 중...");
                    var fontMeta = ser.Deserialize<FontV2Meta>(ReadZipUtf8(zip, "font/ui_c_inGameFonts_kor_v2_meta.json"));
                    byte[] gfxBytes = ReadZipBytes(zip, "font/ui_c_inGameFonts_kor_v2.gfx");
                    byte[] dxt5Bytes = ReadZipBytes(zip, "font/ui_c_inGameFonts_kor_v2.dxt5");

                    InjusticeCore.BuildKorFontPackageV2(jpnFontPath, gfxBytes, dxt5Bytes, fontMeta.TexWidth, fontMeta.TexHeight, korFontPath);
                    addedFiles.Add(@"Asset\ui_c_inGameFonts_kor.xxx");
                    if (log != null) log(string.Format("  생성 완료: Asset\\ui_c_inGameFonts_kor.xxx ({0:N0} bytes, {1}x{2} PF_DXT5, {3:N0}자)",
                        new FileInfo(korFontPath).Length, fontMeta.TexWidth, fontMeta.TexHeight, fontMeta.GlyphCount));
                    if (progress != null) progress(95);
                }
            }

            // 7. Save state & version manifest (100% compatible with Uninstall & TogglePatch.ps1)
            addedFiles.Add(VersionFileName);
            var meta = GetPayloadMeta();
            File.WriteAllText(verPath, string.Format("v{0} ({1})", meta.Version, meta.BuildDate), Utf8NoBom);
            File.WriteAllLines(statePath, addedFiles.ToArray(), Utf8NoBom);

            if (progress != null) progress(100);
            if (log != null)
            {
                log("------------------------------------------------------------");
                log(string.Format("[완료] 현대화 한글 패치 v{0} 동적 설치 완료! (총 {1}개 파일 생성/적용)", meta.Version, addedFiles.Count));
                log("Steam 시작 옵션에 '" + LaunchOption + "' 이 설정되어 있는지 확인하세요.");
            }
        }

        public static void Uninstall(string inputDir, Action<string> log, Action<int> progress)
        {
            string contentDir = ResolveContentDir(inputDir);
            if (contentDir == null)
                throw new DirectoryNotFoundException("유효한 게임 폴더(DiscContentPCG\\Config\\Coalesced.ini)를 찾을 수 없습니다.");

            string iniPath = Path.Combine(contentDir, @"Config\Coalesced.ini");
            string bakPath = Path.Combine(contentDir, BackupIniRel);
            string statePath = Path.Combine(contentDir, StateFileName);
            string verPath = Path.Combine(contentDir, VersionFileName);

            if (log != null) log("순정 복원 대상: " + contentDir);
            if (progress != null) progress(10);

            int removed = 0;
            if (File.Exists(statePath))
            {
                var files = ReadNonEmptyLines(statePath);
                int idx = 0;
                foreach (string rel in files)
                {
                    string target = Path.Combine(contentDir, rel);
                    if (File.Exists(target))
                    {
                        File.Delete(target);
                        removed++;
                        if (log != null) log("  삭제: " + rel);
                    }
                    idx++;
                    if (progress != null) progress(10 + (idx * 65) / Math.Max(1, files.Count));
                }
                File.Delete(statePath);
            }
            else
            {
                string fallbackFont = Path.Combine(contentDir, @"Asset\ui_c_inGameFonts_kor.xxx");
                string fallbackKor = Path.Combine(contentDir, @"Localization\Coalesced.kor");
                foreach (string p in new[] { fallbackFont, fallbackKor, verPath })
                {
                    if (File.Exists(p))
                    {
                        File.Delete(p);
                        removed++;
                        if (log != null) log("  삭제: " + p.Substring(contentDir.Length).TrimStart('\\'));
                    }
                }
            }

            if (File.Exists(verPath)) File.Delete(verPath);

            if (progress != null) progress(85);

            if (File.Exists(bakPath))
            {
                File.Copy(bakPath, iniPath, true);
                File.Delete(bakPath);
                if (log != null) log("[복원] 순정 Config\\Coalesced.ini 복원 완료!");
            }
            else
            {
                if (log != null) log("[주의] Coalesced.ini.vanilla_bak 백업 파일이 없습니다. Steam '게임 파일 무결성 검사'를 권장합니다.");
            }

            if (progress != null) progress(100);
            if (log != null)
            {
                log("------------------------------------------------------------");
                log(string.Format("[완료] 영문 순정 상태로 복원되었습니다. (추가 파일 {0}개 제거됨)", removed));
                log("온라인 멀티플레이 시 Steam 시작 옵션의 '" + LaunchOption + "'도 잠시 제거하면 영문 순정으로 실행됩니다.");
            }
        }

        private static List<string> ReadNonEmptyLines(string path)
        {
            var list = new List<string>();
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                string t = line.Trim();
                if (!string.IsNullOrEmpty(t)) list.Add(t);
            }
            return list;
        }
    }
}
