// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using InjusticeKorTools;

namespace InjusticeKorEditor
{
    public class TranslationEntry
    {
        public int Index;
        public string Source;           // "본편" or DLC PackName
        public bool IsDlc;
        public string Category;
        public string Section;
        public string Key;
        public string TimingPrefix;     // e.g. "80,255," (locked from editing)
        public bool WasQuoted;
        public string English;          // Raw single-line with \n escapes (no outer quotes, no timing prefix)
        public string BaseKorean;       // Retranslation before user override (for Revert)
        public string SavedKorean;      // Value currently persisted on disk
        public string CurrentKorean;    // Live edited value
        public bool HasSavedUserOverride;
        public string ValidationSeverity; // "", "WARN", "ERROR"
        public string ValidationMessage;

        public bool IsDirty { get { return CurrentKorean != SavedKorean; } }
        public bool IsModifiedFromBase { get { return CurrentKorean != BaseKorean; } }

        public string UniqueId { get { return Source + "\t" + Section + "\t" + Key; } }
    }

    public class DlcManifestItem
    {
        public string PackName { get; set; }
        public string RelativeOutputPath { get; set; }
        public string EngLocalFile { get; set; }
        public string KorLocalFile { get; set; }
    }

    public static class EditorCore
    {
        public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        public static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);

        private static readonly Regex PureButtonSeqRx = new Regex(@"^""?(\[[^\]]+\]|\s|\+|,|/|->)+""?$", RegexOptions.Compiled);
        private static readonly Regex TimingPrefixRx = new Regex(@"^(\d+,\d+,)(.*)$", RegexOptions.Compiled);
        private static readonly Regex PrintfRx = new Regex(@"%(?:\d+\$)?[-+#0]*(?:\d+|\*)?(?:\.(?:\d+|\*))?(?:hh|h|ll|l|j|z|t|L)?[diuoxXfFeEgGaAcspn]", RegexOptions.Compiled);
        private static readonly Regex BracketTagRx = new Regex(@"\[[A-Za-z0-9_+]+\]", RegexOptions.Compiled);

        public static readonly string[] CategoryList = new string[]
        {
            "전체",
            "★ 수정됨 (사용자 변경)",
            "⚠ 경고 / 오류 있음",
            "본편 - UI / 메뉴 / 캐릭터 선택",
            "본편 - 스토리 / 시네마틱 자막",
            "본편 - 아케이드 엔딩 / 갤러리",
            "본편 - 기술표 / 튜토리얼 / 연습",
            "본편 - S.T.A.R. 연구소",
            "DLC - 캐릭터 6종",
            "DLC - 미션 / 코스튬 팩"
        };

        private static readonly HashSet<string> DlcCharPacks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Batgirl", "Lobo", "MartianManhunter", "Scorpion", "Zatanna", "Zod"
        };

        public static string FindProjectRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string check = Path.Combine(dir, @"Workspace\Localization\eng\DCFGame.eng");
                if (File.Exists(check)) return dir;
                dir = Path.GetDirectoryName(dir.TrimEnd('\\', '/'));
            }
            string cwd = Directory.GetCurrentDirectory();
            if (File.Exists(Path.Combine(cwd, @"Workspace\Localization\eng\DCFGame.eng")))
                return cwd;
            return null;
        }

        public static HashSet<char> LoadFontGlyphs(string root, out string fontSourceName)
        {
            string v2Gfx = Path.Combine(root, @"Workspace\Font\ui_c_inGameFonts_kor_v2.gfx");
            string v1Gfx = Path.Combine(root, @"Workspace\Font\ui_c_inGameFonts_kor.gfx");
            if (File.Exists(v2Gfx))
            {
                fontSourceName = "Font v2 (ui_c_inGameFonts_kor_v2.gfx)";
                return InjusticeCore.ExtractGfxGlyphs(File.ReadAllBytes(v2Gfx));
            }
            if (File.Exists(v1Gfx))
            {
                fontSourceName = "Font v1 (ui_c_inGameFonts_kor.gfx)";
                return InjusticeCore.ExtractGfxGlyphs(File.ReadAllBytes(v1Gfx));
            }
            fontSourceName = "(폰트 없음)";
            return new HashSet<char>();
        }

        public static string ClassifyCategory(string source, bool isDlc, string section)
        {
            if (isDlc)
            {
                return DlcCharPacks.Contains(source) ? "DLC - 캐릭터 6종" : "DLC - 미션 / 코스튬 팩";
            }

            if (section.Equals("ScenarioMissions", StringComparison.OrdinalIgnoreCase) ||
                section.IndexOf("MissionTable", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "본편 - S.T.A.R. 연구소";
            }

            if (section.Equals("Story", StringComparison.OrdinalIgnoreCase) ||
                section.StartsWith("DC", StringComparison.OrdinalIgnoreCase) ||
                section.StartsWith("CIN_DC", StringComparison.OrdinalIgnoreCase))
            {
                return "본편 - 스토리 / 시네마틱 자막";
            }

            if (section.EndsWith("_Ladder", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("Ladder", StringComparison.OrdinalIgnoreCase) ||
                section.StartsWith("Ladder.", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("ThemedLadders", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("Gallery", StringComparison.OrdinalIgnoreCase))
            {
                return "본편 - 아케이드 엔딩 / 갤러리";
            }

            if (section.Equals("Movelist", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("MovelistInfo", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("Training", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("Practice", StringComparison.OrdinalIgnoreCase) ||
                section.Equals("TutorialMissions", StringComparison.OrdinalIgnoreCase))
            {
                return "본편 - 기술표 / 튜토리얼 / 연습";
            }

            return "본편 - UI / 메뉴 / 캐릭터 선택";
        }

        private static string StripQuotes(string val, out bool wasQuoted)
        {
            if (val != null && val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"')
            {
                wasQuoted = true;
                return val.Substring(1, val.Length - 2);
            }
            wasQuoted = false;
            return val ?? "";
        }

        private static string SplitTiming(string text, out string timing)
        {
            var m = TimingPrefixRx.Match(text ?? "");
            if (m.Success)
            {
                timing = m.Groups[1].Value;
                return m.Groups[2].Value;
            }
            timing = "";
            return text ?? "";
        }

        private static Dictionary<string, Dictionary<string, string>> LoadOverrideJson(string jsonPath)
        {
            var map = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(jsonPath)) return map;

            string raw = File.ReadAllText(jsonPath, Utf8NoBom);
            if (string.IsNullOrWhiteSpace(raw)) return map;

            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var rootObj = ser.Deserialize<Dictionary<string, object>>(raw);
            if (rootObj == null) return map;

            foreach (var secKv in rootObj)
            {
                var sub = secKv.Value as Dictionary<string, object>;
                if (sub == null) continue;
                var secDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in sub)
                {
                    secDict[kv.Key] = kv.Value != null ? kv.Value.ToString() : "";
                }
                map[secKv.Key] = secDict;
            }
            return map;
        }

        private static Dictionary<string, Dictionary<string, string>> LoadBaseBatchesMerged(string batchDir, string excludeFileName)
        {
            var merged = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(batchDir)) return merged;

            var files = Directory.GetFiles(batchDir, "*.json").OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                if (!string.IsNullOrEmpty(excludeFileName) &&
                    Path.GetFileName(f).Equals(excludeFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                var d = LoadOverrideJson(f);
                foreach (var sec in d)
                {
                    Dictionary<string, string> target;
                    if (!merged.TryGetValue(sec.Key, out target))
                    {
                        target = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        merged[sec.Key] = target;
                    }
                    foreach (var kv in sec.Value) target[kv.Key] = kv.Value;
                }
            }
            return merged;
        }

        private static bool TryGetMapVal(Dictionary<string, Dictionary<string, string>> map, string sec, string key, out string val)
        {
            val = null;
            if (map == null) return false;
            Dictionary<string, string> d;
            if (map.TryGetValue(sec, out d) && d.TryGetValue(key, out val)) return true;
            return false;
        }

        public static List<TranslationEntry> LoadAllEntries(string root, HashSet<char> fontGlyphs)
        {
            var list = new List<TranslationEntry>(11000);

            // 1. Main game (DCFGame)
            string mainEngPath = Path.Combine(root, @"Workspace\Localization\eng\DCFGame.eng");
            string mainKorPath = Path.Combine(root, @"Workspace\Localization\kor\DCFGame.kor");
            string mainBatchDir = Path.Combine(root, @"Workspace\Translation\Batches");
            string mainUserPath = Path.Combine(mainBatchDir, "99_User_Overrides.json");

            var mainBaseBatches = LoadBaseBatchesMerged(mainBatchDir, "99_User_Overrides.json");
            var mainUserOverrides = LoadOverrideJson(mainUserPath);
            LoadIniPair(list, "본편", false, mainEngPath, mainKorPath, mainBaseBatches, mainUserOverrides, fontGlyphs);

            // 2. DLC 12 packs
            string manifestPath = Path.Combine(root, @"Workspace\Localization\dlc_kor\manifest.json");
            if (File.Exists(manifestPath))
            {
                var ser = new JavaScriptSerializer();
                var items = ser.Deserialize<List<DlcManifestItem>>(File.ReadAllText(manifestPath, Utf8NoBom));
                if (items != null)
                {
                    foreach (var item in items)
                    {
                        string engPath = Path.Combine(root, @"Workspace\Localization\dlc_eng\" + item.EngLocalFile);
                        string korPath = Path.Combine(root, @"Workspace\Localization\dlc_kor\" + item.KorLocalFile);
                        string baseBatch = Path.Combine(root, @"Workspace\Translation\Batches_DLC\" + item.PackName + ".json");
                        string userBatch = Path.Combine(root, @"Workspace\Translation\Batches_DLC_User\" + item.PackName + ".json");

                        var dlcBase = LoadOverrideJson(baseBatch);
                        var dlcUser = LoadOverrideJson(userBatch);
                        LoadIniPair(list, item.PackName, true, engPath, korPath, dlcBase, dlcUser, fontGlyphs);
                    }
                }
            }

            return list;
        }

        private static Dictionary<string, Dictionary<string, string>> ParseEditableIniSections(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return result;
            string curSec = "";
            foreach (string line in File.ReadAllLines(path, Utf8NoBom))
            {
                string t = line.Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    curSec = t.Substring(1, t.Length - 2);
                    if (!result.ContainsKey(curSec))
                        result[curSec] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }
                if (string.IsNullOrEmpty(t) || t.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1);
                bool dq;
                string unq = StripQuotes(val, out dq);
                if (PureButtonSeqRx.IsMatch(unq)) continue;
                if (!result.ContainsKey(curSec))
                    result[curSec] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (!result[curSec].ContainsKey(key))
                    result[curSec][key] = val;
            }
            return result;
        }

        private static void LoadIniPair(
            List<TranslationEntry> list,
            string source,
            bool isDlc,
            string engPath,
            string korPath,
            Dictionary<string, Dictionary<string, string>> baseBatchMap,
            Dictionary<string, Dictionary<string, string>> userOverrideMap,
            HashSet<char> fontGlyphs)
        {
            if (!File.Exists(engPath)) return;

            var korMap = ParseEditableIniSections(korPath);

            string[] lines = File.ReadAllLines(engPath, Utf8NoBom);
            string curSec = "";
            var seenInSec = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string line in lines)
            {
                string t = line.Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    curSec = t.Substring(1, t.Length - 2);
                    seenInSec.Clear();
                    continue;
                }
                if (string.IsNullOrEmpty(t) || t.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line.Substring(0, eq).Trim();
                string rawEng = line.Substring(eq + 1);
                bool engQuoted;
                string engUnq = StripQuotes(rawEng, out engQuoted);

                // Skip pure button input sequences (e.g. "[FP],[BP],[Towards]+[FK]") so users don't accidentally break controls
                if (PureButtonSeqRx.IsMatch(engUnq)) continue;

                // Skip duplicate keys within the same section (keep first editable occurrence)
                if (!seenInSec.Add(key)) continue;

                string timing;
                string engBody = SplitTiming(engUnq, out timing);

                // Current Korean from compiled .kor file
                string rawKor;
                if (!TryGetMapVal(korMap, curSec, key, out rawKor)) rawKor = rawEng;
                bool dummyQ;
                string korUnq = StripQuotes(rawKor, out dummyQ);
                string dummyT;
                string korBody = string.IsNullOrEmpty(timing) ? korUnq : SplitTiming(korUnq, out dummyT);

                // User override?
                string userVal;
                bool hasUserOv = TryGetMapVal(userOverrideMap, curSec, key, out userVal);

                // Base Korean (before user overrides): when no user override exists, compiled korBody IS the exact base!
                string baseBody = korBody;
                if (hasUserOv)
                {
                    string rawBaseOv;
                    if (TryGetMapVal(baseBatchMap, curSec, key, out rawBaseOv))
                    {
                        string bUnq = StripQuotes(rawBaseOv, out dummyQ);
                        baseBody = string.IsNullOrEmpty(timing) ? bUnq : SplitTiming(bUnq, out dummyT);
                    }
                    else
                    {
                        baseBody = engBody;
                    }
                    string uUnq = StripQuotes(userVal, out dummyQ);
                    korBody = string.IsNullOrEmpty(timing) ? uUnq : SplitTiming(uUnq, out dummyT);
                }

                var entry = new TranslationEntry
                {
                    Index = list.Count,
                    Source = source,
                    IsDlc = isDlc,
                    Category = ClassifyCategory(source, isDlc, curSec),
                    Section = curSec,
                    Key = key,
                    TimingPrefix = timing,
                    WasQuoted = engQuoted,
                    English = engBody,
                    BaseKorean = baseBody,
                    SavedKorean = korBody,
                    CurrentKorean = korBody,
                    HasSavedUserOverride = hasUserOv
                };

                ValidateEntry(entry, fontGlyphs);
                list.Add(entry);
            }
        }

        public static void ValidateEntry(TranslationEntry entry, HashSet<char> fontGlyphs)
        {
            var errors = new List<string>();
            var warns = new List<string>();

            string text = entry.CurrentKorean ?? "";

            // 1. Check unsupported font glyphs (skip unused Xbox 360 [Chatpad], ignore \n escape pairs)
            if (fontGlyphs != null && fontGlyphs.Count > 0 && !string.Equals(entry.Section, "Chatpad", StringComparison.OrdinalIgnoreCase))
            {
                var missing = new List<char>();
                var missingSet = new HashSet<char>();
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\\' && i + 1 < text.Length && (text[i + 1] == 'n' || text[i + 1] == 't' || text[i + 1] == '"'))
                    {
                        i++;
                        continue;
                    }
                    if (c == '\r' || c == '\n' || c == '\t' || c == ' ') continue;
                    if (!fontGlyphs.Contains(c) && missingSet.Add(c))
                    {
                        missing.Add(c);
                    }
                }
                if (missing.Count > 0)
                {
                    var sb = new StringBuilder("폰트 미지원 문자: ");
                    for (int i = 0; i < Math.Min(missing.Count, 8); i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.AppendFormat("'{0}'(U+{1:X4})", missing[i], (int)missing[i]);
                    }
                    if (missing.Count > 8) sb.AppendFormat(" 외 {0}자", missing.Count - 8);
                    errors.Add(sb.ToString());
                }
            }

            // 2. Check printf placeholders match English
            var engFmt = ExtractSortedMatches(PrintfRx, entry.English);
            var korFmt = ExtractSortedMatches(PrintfRx, text);
            if (!engFmt.SequenceEqual(korFmt))
            {
                warns.Add(string.Format("서식 지정자 불일치 (원문: {0} / 번역: {1})",
                    engFmt.Count == 0 ? "없음" : string.Join(", ", engFmt),
                    korFmt.Count == 0 ? "없음" : string.Join(", ", korFmt)));
            }

            // 3. Check [button/UI] tags match English
            var engTags = ExtractSortedMatches(BracketTagRx, entry.English);
            var korTags = ExtractSortedMatches(BracketTagRx, text);
            if (!engTags.SequenceEqual(korTags))
            {
                warns.Add(string.Format("버튼/UI 태그 불일치 (원문: {0} / 번역: {1})",
                    engTags.Count == 0 ? "없음" : string.Join(" ", engTags),
                    korTags.Count == 0 ? "없음" : string.Join(" ", korTags)));
            }

            if (errors.Count > 0)
            {
                entry.ValidationSeverity = "ERROR";
                entry.ValidationMessage = string.Join(" | ", errors.Concat(warns));
            }
            else if (warns.Count > 0)
            {
                entry.ValidationSeverity = "WARN";
                entry.ValidationMessage = string.Join(" | ", warns);
            }
            else
            {
                entry.ValidationSeverity = "";
                entry.ValidationMessage = "";
            }
        }

        private static List<string> ExtractSortedMatches(Regex rx, string s)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(s)) return res;
            foreach (Match m in rx.Matches(s)) res.Add(m.Value);
            res.Sort(StringComparer.Ordinal);
            return res;
        }

        /// <summary>
        /// Saves all entries modified from BaseKorean into 99_User_Overrides.json (Main)
        /// and Batches_DLC_User\<PackName>.json (DLC). Keeps all original AI batches untouched.
        /// </summary>
        public static int SaveUserOverrides(string root, List<TranslationEntry> entries)
        {
            var mainOut = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var dlcOut = new Dictionary<string, SortedDictionary<string, SortedDictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);

            int totalSavedOverrides = 0;

            foreach (var e in entries)
            {
                if (e.IsModifiedFromBase)
                {
                    string valToStore = string.IsNullOrEmpty(e.TimingPrefix)
                        ? e.CurrentKorean
                        : (e.TimingPrefix + e.CurrentKorean);

                    if (!e.IsDlc)
                    {
                        AddNested(mainOut, e.Section, e.Key, valToStore);
                    }
                    else
                    {
                        SortedDictionary<string, SortedDictionary<string, string>> packDict;
                        if (!dlcOut.TryGetValue(e.Source, out packDict))
                        {
                            packDict = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                            dlcOut[e.Source] = packDict;
                        }
                        AddNested(packDict, e.Section, e.Key, valToStore);
                    }
                    e.HasSavedUserOverride = true;
                    totalSavedOverrides++;
                }
                else
                {
                    e.HasSavedUserOverride = false;
                }
                e.SavedKorean = e.CurrentKorean;
            }

            // Write Main 99_User_Overrides.json (or remove if empty)
            string mainUserPath = Path.Combine(root, @"Workspace\Translation\Batches\99_User_Overrides.json");
            if (mainOut.Count > 0)
            {
                WritePrettyUtf8Json(mainUserPath, mainOut);
            }
            else if (File.Exists(mainUserPath))
            {
                File.Delete(mainUserPath);
            }

            // Write DLC Batches_DLC_User\<PackName>.json
            string dlcUserDir = Path.Combine(root, @"Workspace\Translation\Batches_DLC_User");
            if (dlcOut.Count > 0) Directory.CreateDirectory(dlcUserDir);

            if (Directory.Exists(dlcUserDir))
            {
                foreach (string existing in Directory.GetFiles(dlcUserDir, "*.json"))
                {
                    string pack = Path.GetFileNameWithoutExtension(existing);
                    if (!dlcOut.ContainsKey(pack)) File.Delete(existing);
                }
            }

            foreach (var kv in dlcOut)
            {
                string outPath = Path.Combine(dlcUserDir, kv.Key + ".json");
                WritePrettyUtf8Json(outPath, kv.Value);
            }

            return totalSavedOverrides;
        }

        private static void AddNested(
            SortedDictionary<string, SortedDictionary<string, string>> dict,
            string sec, string key, string val)
        {
            SortedDictionary<string, string> sub;
            if (!dict.TryGetValue(sec, out sub))
            {
                sub = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                dict[sec] = sub;
            }
            sub[key] = val;
        }

        private static string EscapeJsonString(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.AppendFormat("\\u{0:X4}", (int)c);
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static void WritePrettyUtf8Json(string path, SortedDictionary<string, SortedDictionary<string, string>> data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var sb = new StringBuilder();
            sb.AppendLine("{");
            int sIdx = 0;
            foreach (var sec in data)
            {
                sIdx++;
                sb.Append("  ").Append(EscapeJsonString(sec.Key)).AppendLine(": {");
                int kIdx = 0;
                foreach (var kv in sec.Value)
                {
                    kIdx++;
                    sb.Append("    ")
                      .Append(EscapeJsonString(kv.Key))
                      .Append(": ")
                      .Append(EscapeJsonString(kv.Value))
                      .AppendLine(kIdx < sec.Value.Count ? "," : "");
                }
                sb.Append("  }").AppendLine(sIdx < data.Count ? "," : "");
            }
            sb.AppendLine("}");
            File.WriteAllText(path, sb.ToString(), Utf8NoBom);
        }

        public static void ExportCsv(string path, IEnumerable<TranslationEntry> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine("소스,카테고리,섹션,키,자막타이밍,영문원문,현재번역,상태");
            foreach (var e in rows)
            {
                string status = e.ValidationSeverity != "" ? e.ValidationSeverity
                    : (e.IsModifiedFromBase ? "사용자수정" : "정상");
                sb.Append(CsvCell(e.Source)).Append(',')
                  .Append(CsvCell(e.Category)).Append(',')
                  .Append(CsvCell(e.Section)).Append(',')
                  .Append(CsvCell(e.Key)).Append(',')
                  .Append(CsvCell(e.TimingPrefix)).Append(',')
                  .Append(CsvCell(e.English)).Append(',')
                  .Append(CsvCell(e.CurrentKorean)).Append(',')
                  .AppendLine(CsvCell(status));
            }
            File.WriteAllText(path, sb.ToString(), Utf8Bom);
        }

        private static string CsvCell(string s)
        {
            if (string.IsNullOrEmpty(s)) return "\"\"";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        public static int RunPowerShellScript(string scriptPath, string extraArgs, Action<string> onOutput)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = string.Format("-NoProfile -ExecutionPolicy Bypass -File \"{0}\" {1}", scriptPath, extraArgs ?? ""),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var proc = new Process { StartInfo = psi })
            {
                proc.OutputDataReceived += (s, e) => { if (e.Data != null && onOutput != null) onOutput(e.Data); };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null && onOutput != null) onOutput("[ERR] " + e.Data); };
                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                proc.WaitForExit();
                return proc.ExitCode;
            }
        }
    }
}
