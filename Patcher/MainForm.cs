// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace InjusticeKorPatcher
{
    public class MainForm : Form
    {
        private readonly Color BgDark = Color.FromArgb(18, 22, 31);
        private readonly Color CardBg = Color.FromArgb(28, 34, 48);
        private readonly Color CardBorder = Color.FromArgb(48, 58, 82);
        private readonly Color TextPrimary = Color.FromArgb(240, 244, 250);
        private readonly Color TextMuted = Color.FromArgb(158, 170, 194);
        private readonly Color AccentGold = Color.FromArgb(232, 185, 74);
        private readonly Color AccentBlue = Color.FromArgb(46, 125, 233);
        private readonly Color AccentGreen = Color.FromArgb(46, 178, 108);
        private readonly Color AccentRed = Color.FromArgb(198, 68, 68);
        private readonly Color InputBg = Color.FromArgb(15, 19, 27);

        private TextBox txtGameDir;
        private Button btnBrowse;
        private Button btnAutoDetect;
        private Label lblStatusDot;
        private Label lblStatusText;
        private Button btnInstall;
        private Button btnUninstall;
        private Button btnLaunchSteam;
        private TextBox txtLaunchOpt;
        private Button btnCopyOpt;
        private Panel pnlProgressTrack;
        private int progressValue = 0;
        private TextBox txtLog;

        private bool isBusy = false;

        public MainForm()
        {
            var meta = PatcherCore.GetPayloadMeta();

            Text = string.Format("Injustice 1 현대화 한글 패치 매니저 v{0}", meta.Version);
            ClientSize = new Size(740, 620);
            MinimumSize = new Size(700, 580);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Malgun Gothic", 9.5f, FontStyle.Regular);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            try { Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }

            BuildUi(meta);
            AutoDetectAndRefresh();
            Shown += (s, e) => { txtGameDir.SelectionLength = 0; ActiveControl = btnInstall; };
        }

        private void BuildUi(PayloadMeta meta)
        {
            // 1. Header Banner
            var pnlHeader = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(740, 86),
                BackColor = Color.FromArgb(22, 28, 42)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using (var br = new LinearGradientBrush(pnlHeader.ClientRectangle,
                    Color.FromArgb(26, 35, 56), Color.FromArgb(16, 20, 30), LinearGradientMode.Horizontal))
                {
                    e.Graphics.FillRectangle(br, pnlHeader.ClientRectangle);
                }
                using (var pen = new Pen(AccentGold, 2))
                {
                    e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
                }
            };

            var lblTitle = new Label
            {
                Text = "INJUSTICE: GODS AMONG US",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = AccentGold,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(22, 14)
            };
            var lblSubtitle = new Label
            {
                Text = string.Format("현대화 한글 패치 v{0}  |  {1}  |  {2}", meta.Version, meta.TranslationSummary, meta.FontSummary),
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Regular),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(24, 52)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSubtitle);
            Controls.Add(pnlHeader);

            // 2. Game Folder Card
            var cardPath = CreateCard(20, 102, 700, 112);
            cardPath.Controls.Add(new Label
            {
                Text = "1. 게임 설치 폴더 (Steam / DiscContentPCG)",
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(16, 12)
            });

            txtGameDir = new TextBox
            {
                Location = new Point(16, 40),
                Size = new Size(494, 27),
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Malgun Gothic", 9.5f)
            };
            txtGameDir.TextChanged += (s, e) => RefreshStatus();

            btnBrowse = CreateButton("폴더 찾기", 518, 39, 82, 29, Color.FromArgb(52, 63, 88), TextPrimary);
            btnBrowse.Click += (s, e) => BrowseGameFolder();

            btnAutoDetect = CreateButton("자동 탐색", 606, 39, 78, 29, Color.FromArgb(52, 63, 88), AccentGold);
            btnAutoDetect.Click += (s, e) => AutoDetectAndRefresh();

            lblStatusDot = new Label
            {
                Text = "●",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(16, 79)
            };
            lblStatusText = new Label
            {
                Text = "상태 확인 중...",
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(36, 80)
            };

            cardPath.Controls.AddRange(new Control[] { txtGameDir, btnBrowse, btnAutoDetect, lblStatusDot, lblStatusText });
            Controls.Add(cardPath);

            // 3. Action Buttons Row
            btnInstall = CreateButton("한글 패치 설치 / 업데이트", 20, 228, 275, 46, AccentBlue, Color.White);
            btnInstall.Font = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);
            btnInstall.Click += async (s, e) => await RunOperationAsync(true);

            btnUninstall = CreateButton("영문 순정으로 복원", 307, 228, 200, 46, Color.FromArgb(62, 42, 48), Color.FromArgb(255, 196, 196));
            btnUninstall.Font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
            btnUninstall.Click += async (s, e) => await RunOperationAsync(false);

            btnLaunchSteam = CreateButton("Steam 게임 실행", 519, 228, 201, 46, Color.FromArgb(35, 92, 68), Color.White);
            btnLaunchSteam.Font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
            btnLaunchSteam.Click += (s, e) => LaunchSteamGame();

            Controls.AddRange(new Control[] { btnInstall, btnUninstall, btnLaunchSteam });

            // 4. Steam Launch Option Guide Card
            var cardOpt = CreateCard(20, 288, 700, 114);
            cardOpt.Controls.Add(new Label
            {
                Text = "2. Steam 시작 옵션 설정 (순정 Injustice.exe 유지 · 도전과제 정상 작동)",
                Font = new Font("Malgun Gothic", 9.5f, FontStyle.Bold),
                ForeColor = AccentGold,
                AutoSize = true,
                Location = new Point(16, 11)
            });

            txtLaunchOpt = new TextBox
            {
                Text = PatcherCore.LaunchOption,
                ReadOnly = true,
                Location = new Point(16, 38),
                Size = new Size(574, 26),
                BackColor = InputBg,
                ForeColor = Color.FromArgb(130, 220, 255),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 10.5f, FontStyle.Bold)
            };

            btnCopyOpt = CreateButton("옵션 복사", 598, 37, 86, 28, Color.FromArgb(52, 63, 88), AccentGold);
            btnCopyOpt.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(PatcherCore.LaunchOption);
                    btnCopyOpt.Text = "복사됨!";
                    AppendLog("[안내] Steam 시작 옵션 '" + PatcherCore.LaunchOption + "' 이 클립보드에 복사되었습니다.");
                    var t = new Timer { Interval = 1600 };
                    t.Tick += (ts, te) => { btnCopyOpt.Text = "옵션 복사"; t.Stop(); t.Dispose(); };
                    t.Start();
                }
                catch { }
            };

            var lblGuide = new Label
            {
                Text = "Steam 라이브러리 → Injustice 우클릭 → [속성] → [일반] → [시작 옵션] 칸에 위 문구를 붙여넣으세요.\n(참고: 온라인 멀티플레이 매칭 시에는 '영문 순정으로 복원' 버튼을 누른 뒤 플레이하세요.)",
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(16, 71)
            };

            cardOpt.Controls.AddRange(new Control[] { txtLaunchOpt, btnCopyOpt, lblGuide });
            Controls.Add(cardOpt);

            // 5. Custom Dark Progress Bar & Log Panel
            pnlProgressTrack = new Panel
            {
                Location = new Point(20, 414),
                Size = new Size(700, 10),
                BackColor = InputBg
            };
            pnlProgressTrack.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, pnlProgressTrack.Width - 1, pnlProgressTrack.Height - 1);
                if (progressValue > 0)
                {
                    int fillW = (int)((pnlProgressTrack.Width - 2) * (progressValue / 100.0));
                    if (fillW > 0)
                    {
                        using (var br = new LinearGradientBrush(
                            new Rectangle(1, 1, Math.Max(1, fillW), pnlProgressTrack.Height - 2),
                            AccentBlue, AccentGold, LinearGradientMode.Horizontal))
                        {
                            e.Graphics.FillRectangle(br, 1, 1, fillW, pnlProgressTrack.Height - 2);
                        }
                    }
                }
            };

            var cardLog = CreateCard(20, 434, 700, 168);
            cardLog.Controls.Add(new Label
            {
                Text = "작업 로그",
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(12, 8)
            });

            txtLog = new TextBox
            {
                Location = new Point(12, 28),
                Size = new Size(676, 128),
                BackColor = InputBg,
                ForeColor = Color.FromArgb(208, 218, 232),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Malgun Gothic", 8.8f),
                WordWrap = true
            };

            cardLog.Controls.Add(txtLog);
            Controls.Add(pnlProgressTrack);
            Controls.Add(cardLog);

            AppendLog(string.Format("Injustice 1 현대화 한글 패치 매니저 v{0} 준비 완료.", meta.Version));
            AppendLog("동적 패치 방식: 원본 게임 파일 0% 내장 (사용자 PC의 순정 Steam 파일에서 실시간 조립)");
            AppendLog(string.Format("내장 리소스: {0}개 원본 번역/폰트 데이터 ({1:N1} MB) | {2}",
                meta.PayloadFileCount, meta.PayloadUncompressedBytes / (1024.0 * 1024.0), meta.FontSummary));
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            var p = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = CardBg
            };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                }
            };
            return p;
        }

        private Button CreateButton(string text, int x, int y, int w, int h, Color bg, Color fg)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(72, 86, 118);
            return b;
        }

        private void AutoDetectAndRefresh()
        {
            string detected = PatcherCore.DetectInjusticeDir();
            if (!string.IsNullOrEmpty(detected))
            {
                txtGameDir.Text = detected;
                AppendLog("[탐색] Steam 게임 폴더 자동 감지 성공: " + detected);
            }
            else
            {
                AppendLog("[탐색] 자동 감지에 실패했습니다. '폴더 찾기'로 게임 설치 폴더를 지정해 주세요.");
            }
            RefreshStatus();
        }

        private void BrowseGameFolder()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Injustice: Gods Among Us Ultimate Edition 설치 폴더(또는 DiscContentPCG 폴더)를 선택하세요.";
                if (Directory.Exists(txtGameDir.Text)) dlg.SelectedPath = txtGameDir.Text;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtGameDir.Text = dlg.SelectedPath;
                    RefreshStatus();
                }
            }
        }

        private void RefreshStatus()
        {
            var st = PatcherCore.GetStatus(txtGameDir.Text);
            if (st.State == PatchInstallState.Installed)
            {
                lblStatusDot.ForeColor = AccentGreen;
                lblStatusText.ForeColor = AccentGreen;
                lblStatusText.Text = st.Summary;
                btnInstall.Enabled = !isBusy;
                btnUninstall.Enabled = !isBusy;
            }
            else if (st.State == PatchInstallState.Vanilla)
            {
                lblStatusDot.ForeColor = AccentGold;
                lblStatusText.ForeColor = TextPrimary;
                lblStatusText.Text = st.Summary;
                btnInstall.Enabled = !isBusy;
                btnUninstall.Enabled = false;
            }
            else
            {
                lblStatusDot.ForeColor = AccentRed;
                lblStatusText.ForeColor = Color.FromArgb(245, 130, 130);
                lblStatusText.Text = st.Summary;
                btnInstall.Enabled = false;
                btnUninstall.Enabled = false;
            }
        }

        private async Task RunOperationAsync(bool install)
        {
            if (isBusy) return;
            string dir = txtGameDir.Text;

            if (!install)
            {
                var confirm = MessageBox.Show(
                    "추가된 한글 패치 파일을 제거하고 원본 영문 Config\\Coalesced.ini를 복원하시겠습니까?",
                    "영문 순정 복원 확인",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
            }

            SetBusy(true);
            SetProgress(0);

            try
            {
                await Task.Run(() =>
                {
                    if (install)
                        PatcherCore.Install(dir, msg => AppendLogThreadSafe(msg), pct => SetProgressThreadSafe(pct));
                    else
                        PatcherCore.Uninstall(dir, msg => AppendLogThreadSafe(msg), pct => SetProgressThreadSafe(pct));
                });

                MessageBox.Show(
                    install
                        ? "한글 패치 설치가 완료되었습니다!\n\nSteam 시작 옵션에\n" + PatcherCore.LaunchOption + "\n을 입력한 뒤 게임을 실행하세요."
                        : "영문 순정 상태로 깔끔하게 복원되었습니다!",
                    install ? "설치 완료" : "복원 완료",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("[오류] " + ex.Message);
                MessageBox.Show("작업 중 오류가 발생했습니다:\n" + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                SetBusy(false);
                RefreshStatus();
            }
        }

        private void LaunchSteamGame()
        {
            try
            {
                Process.Start(new ProcessStartInfo("steam://rungameid/" + PatcherCore.SteamAppId) { UseShellExecute = true });
                AppendLog("[실행] Steam을 통해 Injustice 실행 요청을 보냈습니다.");
            }
            catch (Exception ex)
            {
                AppendLog("[오류] Steam 실행 실패: " + ex.Message);
            }
        }

        private void SetBusy(bool busy)
        {
            isBusy = busy;
            btnInstall.Enabled = !busy;
            btnUninstall.Enabled = !busy;
            btnBrowse.Enabled = !busy;
            btnAutoDetect.Enabled = !busy;
            txtGameDir.Enabled = !busy;
        }

        private void AppendLogThreadSafe(string msg)
        {
            if (InvokeRequired) BeginInvoke(new Action<string>(AppendLog), msg);
            else AppendLog(msg);
        }

        private void SetProgress(int pct)
        {
            progressValue = Math.Max(0, Math.Min(100, pct));
            pnlProgressTrack.Invalidate();
        }

        private void SetProgressThreadSafe(int pct)
        {
            if (InvokeRequired) BeginInvoke(new Action<int>(SetProgress), pct);
            else SetProgress(pct);
        }

        private void AppendLog(string msg)
        {
            string line = string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine);
            txtLog.AppendText(line);
            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.ScrollToCaret();
        }
    }
}
