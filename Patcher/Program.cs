// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InjusticeKorPatcher
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            // Support headless CLI switches for automated CI/round-trip verification!
            if (args != null && args.Length > 0)
            {
                try
                {
                    string cmd = args[0].ToLowerInvariant();
                    if (cmd == "--verify")
                    {
                        var meta = PatcherCore.GetPayloadMeta();
                        if (meta.PayloadFileCount < 15)
                            throw new Exception("Unexpected payload file count: " + meta.PayloadFileCount);
                        Console.WriteLine(string.Format("VERIFY OK: v{0} | {1} files | {2:N0} bytes | {3}",
                            meta.Version, meta.PayloadFileCount, meta.PayloadUncompressedBytes, meta.FontSummary));
                        return 0;
                    }
                    if (cmd == "--install" && args.Length >= 2)
                    {
                        PatcherCore.Install(args[1], Console.WriteLine, null);
                        return 0;
                    }
                    if (cmd == "--uninstall" && args.Length >= 2)
                    {
                        PatcherCore.Uninstall(args[1], Console.WriteLine, null);
                        return 0;
                    }
                    if (cmd == "--status" && args.Length >= 2)
                    {
                        var st = PatcherCore.GetStatus(args[1]);
                        Console.WriteLine(st.State + ": " + st.Summary);
                        return 0;
                    }
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("ERROR: " + ex.Message);
                    return 1;
                }
            }

            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
