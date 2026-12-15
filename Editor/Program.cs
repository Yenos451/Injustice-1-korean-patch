// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InjusticeKorEditor
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0].Equals("--verify", StringComparison.OrdinalIgnoreCase))
            {
                return RunVerify();
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new EditorForm());
            return 0;
        }

        private static int RunVerify()
        {
            string root = EditorCore.FindProjectRoot();
            if (root == null)
            {
                Console.WriteLine("VERIFY FAIL: Project root not found.");
                return 1;
            }
            string fontName;
            var glyphs = EditorCore.LoadFontGlyphs(root, out fontName);
            var entries = EditorCore.LoadAllEntries(root, glyphs);

            int mainCount = entries.Count(e => !e.IsDlc);
            int dlcCount = entries.Count(e => e.IsDlc);
            int errCount = entries.Count(e => e.ValidationSeverity == "ERROR");
            int warnCount = entries.Count(e => e.ValidationSeverity == "WARN");
            int timedCount = entries.Count(e => !string.IsNullOrEmpty(e.TimingPrefix));

            Console.WriteLine("Loaded {0:N0} editable entries (Main={1:N0}, DLC={2:N0}, TimedSubtitles={3:N0}) | Font={4} ({5:N0} glyphs)",
                entries.Count, mainCount, dlcCount, timedCount, fontName, glyphs.Count);
            Console.WriteLine("Live QA check: {0} ERROR(s), {1} WARN(s)", errCount, warnCount);

            if (errCount > 0 || warnCount > 0)
            {
                foreach (var bad in entries.Where(e => !string.IsNullOrEmpty(e.ValidationSeverity)).Take(10))
                    Console.WriteLine("  [{0}] {1}/{2}/{3}: {4}", bad.ValidationSeverity, bad.Source, bad.Section, bad.Key, bad.ValidationMessage);
                return 2;
            }

            // Synthetic validator sanity test
            var testEntry = new TranslationEntry
            {
                English = "Press [R2] to deal %d damage.",
                CurrentKorean = "똠방각하 [R1] 테스트"
            };
            EditorCore.ValidateEntry(testEntry, glyphs);
            if (testEntry.ValidationSeverity != "ERROR" ||
                !testEntry.ValidationMessage.Contains("폰트 미지원") ||
                !testEntry.ValidationMessage.Contains("서식 지정자") ||
                !testEntry.ValidationMessage.Contains("버튼/UI 태그"))
            {
                Console.WriteLine("VERIFY FAIL: Synthetic QA detector failed: " + testEntry.ValidationMessage);
                return 3;
            }

            Console.WriteLine("Synthetic QA check PASSED: " + testEntry.ValidationMessage);
            Console.WriteLine("EDITOR VERIFY OK!");
            return 0;
        }
    }
}
