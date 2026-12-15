// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace InjusticeKorEditor
{
    public class EditorForm : Form
    {
        // Injustice Dark Navy / Gold Theme (matching InjusticeKorPatcher)
        private static readonly Color BgDark      = Color.FromArgb(15, 18, 26);
        private static readonly Color CardBg      = Color.FromArgb(24, 29, 42);
        private static readonly Color CardBorder  = Color.FromArgb(46, 56, 78);
        private static readonly Color InputBg     = Color.FromArgb(18, 22, 32);
        private static readonly Color GridAltBg   = Color.FromArgb(21, 26, 38);
        private static readonly Color GridSelBg   = Color.FromArgb(36, 74, 130);
        private static readonly Color GridModBg   = Color.FromArgb(22, 46, 44);
        private static readonly Color GridWarnBg  = Color.FromArgb(56, 44, 20);
        private static readonly Color GridErrBg   = Color.FromArgb(62, 24, 28);
        private static readonly Color AccentGold  = Color.FromArgb(232, 185, 78);
        private static readonly Color AccentBlue  = Color.FromArgb(46, 128, 232);
        private static readonly Color AccentGreen = Color.FromArgb(46, 178, 108);
        private static readonly Color AccentRed   = Color.FromArgb(220, 76, 76);
        private static readonly Color TextPrimary = Color.FromArgb(238, 242, 248);
        private static readonly Color TextMuted   = Color.FromArgb(156, 168, 190);

        private readonly string projectRoot;
        private readonly HashSet<char> fontGlyphs;
        private readonly string fontSourceName;
        private readonly List<TranslationEntry> allEntries;
        private List<TranslationEntry> filteredEntries = new List<TranslationEntry>();

        private ComboBox cboCategory;
        private ComboBox cboSection;
        private TextBox txtSearch;
        private Button btnClearSearch;
        private Button btnSave;
        private Button btnSaveRebuild;
        private Button btnLaunchPatcher;
        private Button btnExportCsv;

        private SplitContainer splitMain;
        private DataGridView grid;

        private Label lblMetaPath;
        private Label lblTimingBadge;
        private Label lblValidBadge;
        private TextBox txtEnglish;
        private TextBox txtKorean;
        private CheckBox chkRawNewlines;
        private Button btnRevert;
        private Button btnPrev;
        private Button btnNext;
        private Button btnNextIssue;
        private Label lblStatus;

        private TranslationEntry currentEntry;
        private bool suppressTextEvent;
        private bool suppressFilterEvent;
        private bool isBuilding;

        public EditorForm()
        {
            projectRoot = EditorCore.FindProjectRoot();
            if (projectRoot == null)
            {
                MessageBox.Show(
                    "프로젝트 Workspace\\Localization\\eng\\DCFGame.eng 파일을 찾을 수 없습니다.\nInjusticeKorEditor.exe를 프로젝트의 Build 폴더 안에서 실행해 주세요.",
                    "프로젝트 경로 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                allEntries = new List<TranslationEntry>();
                fontGlyphs = new HashSet<char>();
                fontSourceName = "";
            }
            else
            {
                fontGlyphs = EditorCore.LoadFontGlyphs(projectRoot, out fontSourceName);
                allEntries = EditorCore.LoadAllEntries(projectRoot, fontGlyphs);
            }

            Text = "Injustice 1 한글 번역 비교·수정 에디터";
            ClientSize = new Size(1260, 820);
            MinimumSize = new Size(1020, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Malgun Gothic", 9.5f);
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            BuildUi();
            PopulateSections();
            ApplyFilter(keepSelection: false);
            UpdateStatusBar();

            KeyDown += OnFormKeyDown;
            FormClosing += OnFormClosing;
        }

        private void BuildUi()
        {
            // 1. Top Header Banner
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.FromArgb(20, 26, 40)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using (var br = new LinearGradientBrush(pnlHeader.ClientRectangle,
                    Color.FromArgb(26, 35, 56), Color.FromArgb(16, 20, 30), LinearGradientMode.Horizontal))
                    e.Graphics.FillRectangle(br, pnlHeader.ClientRectangle);
                using (var pen = new Pen(AccentGold, 2))
                    e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = "INJUSTICE 1  한글 번역 에디터",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = AccentGold,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(16, 8)
            };
            var lblSub = new Label
            {
                Text = string.Format("총 {0:N0}개 번역 항목 (본편 + DLC 12종)  |  실시간 글리프 검증: {1:N0}자  |  원본 배치 보존(99_User_Overrides)",
                    allEntries.Count, fontGlyphs.Count),
                Font = new Font("Malgun Gothic", 8.5f),
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(18, 33)
            };

            var pnlHeaderBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 14, 0)
            };

            btnSave = MakeButton("저장 (Ctrl+S)", 116, 34, AccentBlue, Color.White);
            btnSave.Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold);
            btnSave.Click += (s, e) => SaveOverridesWithFeedback();

            btnSaveRebuild = MakeButton("저장 && 패치·EXE 재빌드", 184, 34, Color.FromArgb(34, 128, 82), Color.White);
            btnSaveRebuild.Font = new Font("Malgun Gothic", 9.2f, FontStyle.Bold);
            btnSaveRebuild.Click += async (s, e) => await SaveAndRebuildAsync();

            btnLaunchPatcher = MakeButton("패처 실행", 92, 34, Color.FromArgb(46, 58, 82), TextPrimary);
            btnLaunchPatcher.Click += (s, e) => LaunchPatcher();

            btnExportCsv = MakeButton("CSV 내보내기", 104, 34, Color.FromArgb(38, 46, 66), TextMuted);
            btnExportCsv.Click += (s, e) => ExportFilteredCsv();

            pnlHeaderBtns.Controls.Add(btnSave);
            pnlHeaderBtns.Controls.Add(btnSaveRebuild);
            pnlHeaderBtns.Controls.Add(btnLaunchPatcher);
            pnlHeaderBtns.Controls.Add(btnExportCsv);

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            pnlHeader.Controls.Add(pnlHeaderBtns);

            // 2. Filter Toolbar (responsive layout — zero overlap at any window width)
            var pnlFilter = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = CardBg,
                Padding = new Padding(12, 8, 12, 6)
            };
            pnlFilter.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                    e.Graphics.DrawLine(pen, 0, pnlFilter.Height - 1, pnlFilter.Width, pnlFilter.Height - 1);
            };

            var pnlFilterLeft = new Panel { Dock = DockStyle.Left, Width = 668, BackColor = Color.Transparent };
            var lblCat = new Label { Text = "분류:", ForeColor = TextMuted, AutoSize = true, Location = new Point(2, 6) };
            cboCategory = new ComboBox
            {
                Location = new Point(40, 2),
                Width = 236,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            cboCategory.Items.AddRange(EditorCore.CategoryList);
            cboCategory.SelectedIndex = 0;
            cboCategory.SelectedIndexChanged += (s, e) =>
            {
                if (suppressFilterEvent) return;
                PopulateSections();
                ApplyFilter(keepSelection: false);
            };

            var lblSec = new Label { Text = "섹션:", ForeColor = TextMuted, AutoSize = true, Location = new Point(288, 6) };
            cboSection = new ComboBox
            {
                Location = new Point(326, 2),
                Width = 232,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat
            };
            cboSection.SelectedIndexChanged += (s, e) =>
            {
                if (suppressFilterEvent) return;
                ApplyFilter(keepSelection: false);
            };

            var lblFind = new Label { Text = "검색 (Ctrl+F):", ForeColor = TextMuted, AutoSize = true, Location = new Point(572, 6) };
            pnlFilterLeft.Controls.AddRange(new Control[] { lblCat, cboCategory, lblSec, cboSection, lblFind });

            var pnlFilterRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 192,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(6, 1, 0, 0)
            };
            btnClearSearch = MakeButton("×", 28, 26, Color.FromArgb(46, 56, 78), TextPrimary);
            btnClearSearch.Click += (s, e) => { txtSearch.Text = ""; txtSearch.Focus(); };

            btnNextIssue = MakeButton("다음 수정/경고 (F8)", 148, 26, Color.FromArgb(56, 46, 26), AccentGold);
            btnNextIssue.Click += (s, e) => JumpToNextIssueOrModified();
            pnlFilterRight.Controls.Add(btnClearSearch);
            pnlFilterRight.Controls.Add(btnNextIssue);

            var pnlSearchWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 3, 0, 0), BackColor = Color.Transparent };
            txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtSearch.TextChanged += (s, e) => ApplyFilter(keepSelection: false);
            pnlSearchWrap.Controls.Add(txtSearch);

            pnlFilter.Controls.Add(pnlSearchWrap);
            pnlFilter.Controls.Add(pnlFilterRight);
            pnlFilter.Controls.Add(pnlFilterLeft);

            // 3. Bottom Status Bar
            var pnlStatus = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                BackColor = Color.FromArgb(18, 22, 32)
            };
            pnlStatus.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                    e.Graphics.DrawLine(pen, 0, 0, pnlStatus.Width, 0);
            };
            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = TextMuted,
                Font = new Font("Malgun Gothic", 8.5f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 12, 0)
            };
            pnlStatus.Controls.Add(lblStatus);

            // 4. Main SplitContainer (Top: Virtual DataGridView, Bottom: Side-by-Side Editor)
            splitMain = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                BackColor = CardBorder,
                SplitterWidth = 5,
                SplitterDistance = 420
            };
            splitMain.Panel1.BackColor = BgDark;
            splitMain.Panel2.BackColor = BgDark;

            BuildGrid();
            BuildDetailEditor();

            // WinForms dock order: Fill first, then Top/Bottom
            Controls.Add(splitMain);
            Controls.Add(pnlFilter);
            Controls.Add(pnlHeader);
            Controls.Add(pnlStatus);
        }

        private void BuildGrid()
        {
            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                VirtualMode = true,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = BgDark,
                BorderStyle = BorderStyle.None,
                GridColor = Color.FromArgb(34, 42, 60),
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 30,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                RowTemplate = { Height = 26 }
            };

            // Enable DoubleBuffered on DataGridView via reflection for buttery smooth scrolling
            typeof(DataGridView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.SetProperty,
                null, grid, new object[] { true });

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(26, 33, 48),
                ForeColor = AccentGold,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold),
                SelectionBackColor = Color.FromArgb(26, 33, 48),
                SelectionForeColor = AccentGold,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0)
            };
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgDark,
                ForeColor = TextPrimary,
                SelectionBackColor = GridSelBg,
                SelectionForeColor = Color.White,
                Font = new Font("Malgun Gothic", 9f),
                Padding = new Padding(4, 0, 4, 0)
            };

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColStatus", HeaderText = "상태", Width = 64, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColSource", HeaderText = "소스", Width = 110, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColSection", HeaderText = "섹션", Width = 155, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColKey", HeaderText = "키", Width = 165, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColEng", HeaderText = "영문 원문", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 48, SortMode = DataGridViewColumnSortMode.NotSortable });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ColKor", HeaderText = "한글 번역", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 52, SortMode = DataGridViewColumnSortMode.NotSortable });

            grid.CellValueNeeded += OnGridCellValueNeeded;
            grid.CellFormatting += OnGridCellFormatting;
            grid.SelectionChanged += (s, e) => LoadSelectedRowIntoEditor();
            grid.CurrentCellChanged += (s, e) => LoadSelectedRowIntoEditor();
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) txtKorean.Focus(); };

            splitMain.Panel1.Controls.Add(grid);
        }

        private void BuildDetailEditor()
        {
            var pnlRoot = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, Padding = new Padding(10, 8, 10, 8) };

            // Top metadata & validation bar
            var pnlMeta = new Panel { Dock = DockStyle.Top, Height = 32, BackColor = CardBg };
            pnlMeta.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, pnlMeta.Width - 1, pnlMeta.Height - 1);
            };

            lblMetaPath = new Label
            {
                Location = new Point(10, 7),
                AutoSize = true,
                ForeColor = AccentGold,
                Font = new Font("Consolas", 9.5f, FontStyle.Bold),
                Text = "항목을 선택하세요."
            };
            lblTimingBadge = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(255, 224, 130),
                BackColor = Color.FromArgb(62, 50, 22),
                Font = new Font("Malgun Gothic", 8.5f, FontStyle.Bold),
                Padding = new Padding(6, 2, 6, 2),
                Visible = false
            };
            lblValidBadge = new Label
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                ForeColor = AccentGreen,
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(8, 7, 12, 0),
                Text = ""
            };
            pnlMeta.Controls.Add(lblMetaPath);
            pnlMeta.Controls.Add(lblTimingBadge);
            pnlMeta.Controls.Add(lblValidBadge);

            // Side-by-side TableLayoutPanel (50% English / 50% Korean)
            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = BgDark,
                Padding = new Padding(0, 6, 0, 6)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Left Card: English Original
            var pnlLeft = new Panel { Dock = DockStyle.Fill, BackColor = CardBg, Margin = new Padding(0, 0, 5, 0), Padding = new Padding(10, 6, 10, 8) };
            pnlLeft.Paint += (s, e) => { using (var p = new Pen(CardBorder)) e.Graphics.DrawRectangle(p, 0, 0, pnlLeft.Width - 1, pnlLeft.Height - 1); };

            var lblEngHead = new Label
            {
                Text = "영문 원문 (Original English)",
                Dock = DockStyle.Top,
                Height = 24,
                ForeColor = TextMuted,
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold)
            };
            txtEnglish = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = Color.FromArgb(224, 232, 245),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10.5f)
            };

            pnlLeft.Controls.Add(txtEnglish);
            pnlLeft.Controls.Add(lblEngHead);

            // Right Card: Korean Editable
            var pnlRight = new Panel { Dock = DockStyle.Fill, BackColor = CardBg, Margin = new Padding(5, 0, 0, 0), Padding = new Padding(10, 6, 10, 8) };
            pnlRight.Paint += (s, e) => { using (var p = new Pen(CardBorder)) e.Graphics.DrawRectangle(p, 0, 0, pnlRight.Width - 1, pnlRight.Height - 1); };

            var pnlKorHead = new Panel { Dock = DockStyle.Top, Height = 24, BackColor = CardBg };
            var lblKorHead = new Label
            {
                Text = "한글 번역 편집 (엔터 입력 시 자동으로 \\n 줄바꿈으로 저장됩니다)",
                AutoSize = true,
                Location = new Point(0, 2),
                ForeColor = AccentGold,
                Font = new Font("Malgun Gothic", 8.8f, FontStyle.Bold)
            };
            chkRawNewlines = new CheckBox
            {
                Text = "\\n 그대로 보기",
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Malgun Gothic", 8.3f),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(pnlKorHead.Width - 115, 2)
            };
            chkRawNewlines.CheckedChanged += (s, e) => LoadSelectedRowIntoEditor();
            pnlKorHead.Controls.Add(lblKorHead);
            pnlKorHead.Controls.Add(chkRawNewlines);

            txtKorean = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 18, 28),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Malgun Gothic", 10.5f)
            };
            txtKorean.TextChanged += OnKoreanTextChanged;

            // Bottom action bar inside right pane
            var pnlEditBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 6, 0, 0),
                BackColor = CardBg
            };

            btnPrev = MakeButton("▲ 이전 (Alt+↑)", 118, 28, Color.FromArgb(40, 48, 68), TextPrimary);
            btnPrev.Click += (s, e) => MoveSelection(-1);

            btnNext = MakeButton("▼ 다음 (Alt+↓)", 118, 28, Color.FromArgb(40, 48, 68), TextPrimary);
            btnNext.Click += (s, e) => MoveSelection(+1);

            btnRevert = MakeButton("원래 번역으로 되돌리기", 158, 28, Color.FromArgb(72, 42, 44), Color.FromArgb(248, 200, 200));
            btnRevert.Click += (s, e) => RevertCurrentEntry();

            pnlEditBar.Controls.Add(btnPrev);
            pnlEditBar.Controls.Add(btnNext);
            pnlEditBar.Controls.Add(btnRevert);

            pnlRight.Controls.Add(txtKorean);
            pnlRight.Controls.Add(pnlKorHead);
            pnlRight.Controls.Add(pnlEditBar);

            tbl.Controls.Add(pnlLeft, 0, 0);
            tbl.Controls.Add(pnlRight, 1, 0);

            pnlRoot.Controls.Add(tbl);
            pnlRoot.Controls.Add(pnlMeta);

            splitMain.Panel2.Controls.Add(pnlRoot);
        }

        private Button MakeButton(string text, int w, int h, Color bg, Color fg)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(w, h),
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(74, 88, 120);
            return b;
        }

        private void PopulateSections()
        {
            suppressFilterEvent = true;
            try
            {
                string cat = cboCategory.SelectedItem != null ? cboCategory.SelectedItem.ToString() : "전체";
                IEnumerable<TranslationEntry> subset = FilterByCategory(allEntries, cat);
                var sections = subset.Select(e => e.Section).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();

                cboSection.BeginUpdate();
                cboSection.Items.Clear();
                cboSection.Items.Add("(전체 섹션)");
                foreach (string sec in sections) cboSection.Items.Add(sec);
                cboSection.SelectedIndex = 0;
                cboSection.EndUpdate();
            }
            finally
            {
                suppressFilterEvent = false;
            }
        }

        private static IEnumerable<TranslationEntry> FilterByCategory(IEnumerable<TranslationEntry> src, string cat)
        {
            if (string.IsNullOrEmpty(cat) || cat == "전체") return src;
            if (cat.StartsWith("★")) return src.Where(e => e.IsModifiedFromBase || e.IsDirty);
            if (cat.StartsWith("⚠")) return src.Where(e => !string.IsNullOrEmpty(e.ValidationSeverity));
            return src.Where(e => e.Category == cat);
        }

        private void ApplyFilter(bool keepSelection)
        {
            string prevId = keepSelection && currentEntry != null ? currentEntry.UniqueId : null;
            string cat = cboCategory.SelectedItem != null ? cboCategory.SelectedItem.ToString() : "전체";
            string sec = cboSection.SelectedIndex > 0 ? cboSection.SelectedItem.ToString() : null;
            string q = (txtSearch.Text ?? "").Trim();

            IEnumerable<TranslationEntry> seq = FilterByCategory(allEntries, cat);
            if (!string.IsNullOrEmpty(sec))
                seq = seq.Where(e => e.Section.Equals(sec, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(q))
            {
                seq = seq.Where(e =>
                    e.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Section.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Source.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.English.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.CurrentKorean.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            filteredEntries = seq.ToList();
            grid.RowCount = filteredEntries.Count;
            grid.Invalidate();

            if (filteredEntries.Count > 0)
            {
                int targetIdx = 0;
                if (prevId != null)
                {
                    int found = filteredEntries.FindIndex(e => e.UniqueId == prevId);
                    if (found >= 0) targetIdx = found;
                }
                grid.ClearSelection();
                grid.Rows[targetIdx].Selected = true;
                grid.CurrentCell = grid.Rows[targetIdx].Cells[0];
                LoadSelectedRowIntoEditor();
            }
            else
            {
                currentEntry = null;
                LoadSelectedRowIntoEditor();
            }
            UpdateStatusBar();
        }

        private void OnGridCellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= filteredEntries.Count) return;
            var item = filteredEntries[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case 0:
                    if (item.ValidationSeverity == "ERROR") e.Value = "✕ 오류";
                    else if (item.ValidationSeverity == "WARN") e.Value = "⚠ 경고";
                    else if (item.IsDirty) e.Value = "● 편집";
                    else if (item.IsModifiedFromBase) e.Value = "★ 수정";
                    else e.Value = "";
                    break;
                case 1: e.Value = item.Source; break;
                case 2: e.Value = item.Section; break;
                case 3: e.Value = item.Key; break;
                case 4: e.Value = item.English; break;
                case 5: e.Value = item.CurrentKorean; break;
            }
        }

        private void OnGridCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= filteredEntries.Count) return;
            var item = filteredEntries[e.RowIndex];
            if (item.ValidationSeverity == "ERROR")
            {
                e.CellStyle.BackColor = GridErrBg;
                if (e.ColumnIndex == 0) e.CellStyle.ForeColor = Color.FromArgb(255, 130, 130);
            }
            else if (item.ValidationSeverity == "WARN")
            {
                e.CellStyle.BackColor = GridWarnBg;
                if (e.ColumnIndex == 0) e.CellStyle.ForeColor = AccentGold;
            }
            else if (item.IsDirty || item.IsModifiedFromBase)
            {
                e.CellStyle.BackColor = GridModBg;
                if (e.ColumnIndex == 0) e.CellStyle.ForeColor = AccentGreen;
            }
            else
            {
                e.CellStyle.BackColor = (e.RowIndex % 2 == 1) ? GridAltBg : BgDark;
            }
        }

        private string ToDisplayText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (chkRawNewlines != null && chkRawNewlines.Checked) return raw;
            return raw.Replace("\\n", "\r\n");
        }

        private string FromDisplayText(string uiText)
        {
            if (string.IsNullOrEmpty(uiText)) return "";
            if (chkRawNewlines != null && chkRawNewlines.Checked)
                return uiText.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "");
            return uiText.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "");
        }

        private void LoadSelectedRowIntoEditor()
        {
            suppressTextEvent = true;
            try
            {
                if (grid.CurrentRow == null || grid.CurrentRow.Index < 0 || grid.CurrentRow.Index >= filteredEntries.Count)
                {
                    currentEntry = null;
                    lblMetaPath.Text = "선택된 항목 없음";
                    lblTimingBadge.Visible = false;
                    lblValidBadge.Text = "";
                    txtEnglish.Text = "";
                    txtKorean.Text = "";
                    txtKorean.Enabled = false;
                    btnRevert.Enabled = false;
                    return;
                }

                currentEntry = filteredEntries[grid.CurrentRow.Index];
                lblMetaPath.Text = string.Format("[{0}]  [{1}]  {2}", currentEntry.Source, currentEntry.Section, currentEntry.Key);

                if (!string.IsNullOrEmpty(currentEntry.TimingPrefix))
                {
                    string[] parts = currentEntry.TimingPrefix.TrimEnd(',').Split(',');
                    lblTimingBadge.Text = parts.Length == 2
                        ? string.Format("자막 타이밍 잠금: {0} ~ {1} 프레임", parts[0], parts[1])
                        : ("타이밍 잠금: " + currentEntry.TimingPrefix);
                    lblTimingBadge.Location = new Point(lblMetaPath.Right + 14, 6);
                    lblTimingBadge.Visible = true;
                }
                else
                {
                    lblTimingBadge.Visible = false;
                }

                txtEnglish.Text = ToDisplayText(currentEntry.English);
                txtKorean.Enabled = true;
                txtKorean.Text = ToDisplayText(currentEntry.CurrentKorean);
                btnRevert.Enabled = currentEntry.IsModifiedFromBase;
                UpdateValidationBadge();
            }
            finally
            {
                suppressTextEvent = false;
            }
        }

        private void OnKoreanTextChanged(object sender, EventArgs e)
        {
            if (suppressTextEvent || currentEntry == null) return;
            currentEntry.CurrentKorean = FromDisplayText(txtKorean.Text);
            EditorCore.ValidateEntry(currentEntry, fontGlyphs);
            btnRevert.Enabled = currentEntry.IsModifiedFromBase;
            UpdateValidationBadge();

            if (grid.CurrentRow != null) grid.InvalidateRow(grid.CurrentRow.Index);
            UpdateStatusBar();
        }

        private void UpdateValidationBadge()
        {
            if (currentEntry == null) { lblValidBadge.Text = ""; return; }
            if (currentEntry.ValidationSeverity == "ERROR")
            {
                lblValidBadge.ForeColor = AccentRed;
                lblValidBadge.Text = "✕ " + currentEntry.ValidationMessage;
            }
            else if (currentEntry.ValidationSeverity == "WARN")
            {
                lblValidBadge.ForeColor = AccentGold;
                lblValidBadge.Text = "⚠ " + currentEntry.ValidationMessage;
            }
            else
            {
                lblValidBadge.ForeColor = AccentGreen;
                lblValidBadge.Text = "✓ 폰트·태그 정상";
            }
        }

        private void RevertCurrentEntry()
        {
            if (currentEntry == null || !currentEntry.IsModifiedFromBase) return;
            currentEntry.CurrentKorean = currentEntry.BaseKorean;
            EditorCore.ValidateEntry(currentEntry, fontGlyphs);
            LoadSelectedRowIntoEditor();
            if (grid.CurrentRow != null) grid.InvalidateRow(grid.CurrentRow.Index);
            UpdateStatusBar();
        }

        private void MoveSelection(int delta)
        {
            if (filteredEntries.Count == 0) return;
            int idx = grid.CurrentRow != null ? grid.CurrentRow.Index : 0;
            int next = Math.Max(0, Math.Min(filteredEntries.Count - 1, idx + delta));
            grid.ClearSelection();
            grid.Rows[next].Selected = true;
            grid.CurrentCell = grid.Rows[next].Cells[0];
            if (next < grid.FirstDisplayedScrollingRowIndex || next >= grid.FirstDisplayedScrollingRowIndex + grid.DisplayedRowCount(false))
            {
                grid.FirstDisplayedScrollingRowIndex = Math.Max(0, next - 3);
            }
        }

        private void JumpToNextIssueOrModified()
        {
            if (filteredEntries.Count == 0) return;
            int start = grid.CurrentRow != null ? grid.CurrentRow.Index + 1 : 0;
            for (int step = 0; step < filteredEntries.Count; step++)
            {
                int i = (start + step) % filteredEntries.Count;
                var item = filteredEntries[i];
                if (!string.IsNullOrEmpty(item.ValidationSeverity) || item.IsDirty || item.IsModifiedFromBase)
                {
                    grid.ClearSelection();
                    grid.Rows[i].Selected = true;
                    grid.CurrentCell = grid.Rows[i].Cells[0];
                    grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 3);
                    return;
                }
            }
            MessageBox.Show("현재 목록에 수정된 항목이나 경고가 없습니다.", "탐색 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void UpdateStatusBar()
        {
            int userMod = 0, dirty = 0, issues = 0;
            foreach (var e in allEntries)
            {
                if (e.IsModifiedFromBase) userMod++;
                if (e.IsDirty) dirty++;
                if (!string.IsNullOrEmpty(e.ValidationSeverity)) issues++;
            }
            lblStatus.Text = string.Format(
                "표시: {0:N0} / {1:N0}건   |   사용자 수정: {2:N0}건   |   미저장: {3:N0}건   |   폰트·태그 경고: {4:N0}건   |   {5}",
                filteredEntries.Count, allEntries.Count, userMod, dirty, issues, fontSourceName);
            btnSave.Text = dirty > 0 ? string.Format("저장 ({0})", dirty) : "저장 (Ctrl+S)";
        }

        private bool SaveOverridesWithFeedback()
        {
            if (projectRoot == null) return false;
            int errCount = allEntries.Count(e => e.ValidationSeverity == "ERROR");
            if (errCount > 0)
            {
                var res = MessageBox.Show(
                    string.Format("폰트 미지원 문자(오류)가 {0}건 있습니다.\n이 문자들은 게임에서 네모(□)나 빈칸으로 표시될 수 있습니다.\n그래도 저장하시겠습니까?", errCount),
                    "폰트 오류 경고", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (res != DialogResult.Yes) return false;
            }

            try
            {
                int saved = EditorCore.SaveUserOverrides(projectRoot, allEntries);
                grid.Invalidate();
                UpdateStatusBar();
                lblStatus.Text = string.Format("✓ 저장 완료! (사용자 수정 오버라이드 {0:N0}건 저장됨 — 패치 반영은 '저장 & 패치·EXE 재빌드'를 누르세요)", saved);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("저장 중 오류 발생:\n" + ex.Message, "저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private async Task SaveAndRebuildAsync()
        {
            if (isBuilding || projectRoot == null) return;
            if (!SaveOverridesWithFeedback()) return;

            isBuilding = true;
            btnSave.Enabled = false;
            btnSaveRebuild.Enabled = false;

            using (var dlg = new BuildProgressDialog())
            {
                dlg.Show(this);
                try
                {
                    dlg.AppendLine("[1/2] 번역 오버라이드 적용 및 패치 검증·빌드 중 (ApplyOverrides.ps1 -RebuildPatch)...");
                    string applyScript = Path.Combine(projectRoot, @"Tools\ApplyOverrides.ps1");
                    int rc1 = await Task.Run(() => EditorCore.RunPowerShellScript(applyScript, "-RebuildPatch", line => dlg.AppendLine(line)));
                    if (rc1 != 0)
                    {
                        dlg.MarkFinished(false, "ApplyOverrides.ps1 실패 (종료 코드 " + rc1 + "). 위 로그에서 오류를 확인하세요.");
                        return;
                    }

                    dlg.AppendLine("\n[2/2] 단독 패처 EXE 재빌드 중 (BuildPatcherExe.ps1)...");
                    string exeScript = Path.Combine(projectRoot, @"Tools\BuildPatcherExe.ps1");
                    int rc2 = await Task.Run(() => EditorCore.RunPowerShellScript(exeScript, "", line => dlg.AppendLine(line)));
                    if (rc2 != 0)
                    {
                        dlg.MarkFinished(false, "BuildPatcherExe.ps1 실패 (종료 코드 " + rc2 + ").");
                        return;
                    }

                    dlg.MarkFinished(true, "✓ 번역 반영 + 패치 빌드 + InjusticeKorPatcher.exe 재빌드 완료!\n아래 '패처 실행' 버튼으로 게임에 바로 적용할 수 있습니다.", LaunchPatcher);
                }
                catch (Exception ex)
                {
                    dlg.MarkFinished(false, "빌드 중 예외 발생: " + ex.Message);
                }
                finally
                {
                    isBuilding = false;
                    btnSave.Enabled = true;
                    btnSaveRebuild.Enabled = true;
                    UpdateStatusBar();
                }

                // Keep dialog open until user closes it
                while (dlg.Visible)
                {
                    Application.DoEvents();
                    await Task.Delay(50);
                }
            }
        }

        private void LaunchPatcher()
        {
            if (projectRoot == null) return;
            string patcherExe = Path.Combine(projectRoot, @"Build\InjusticeKorPatcher.exe");
            if (!File.Exists(patcherExe))
            {
                MessageBox.Show("Build\\InjusticeKorPatcher.exe를 찾을 수 없습니다.\n먼저 '저장 & 패치·EXE 재빌드'를 실행해 주세요.", "파일 없음", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try { Process.Start(patcherExe); }
            catch (Exception ex) { MessageBox.Show("패처 실행 실패:\n" + ex.Message, "실행 오류", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ExportFilteredCsv()
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "현재 필터링된 번역 목록을 Excel용 CSV로 내보내기";
                sfd.Filter = "CSV 파일 (*.csv)|*.csv";
                sfd.FileName = "Injustice1_Korean_Review.csv";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        EditorCore.ExportCsv(sfd.FileName, filteredEntries);
                        MessageBox.Show(string.Format("{0:N0}개 항목을 저장했습니다:\n{1}", filteredEntries.Count, sfd.FileName),
                            "CSV 내보내기 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("CSV 저장 오류:\n" + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && !e.Shift && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                SaveOverridesWithFeedback();
            }
            else if (e.Control && e.Shift && e.KeyCode == Keys.B)
            {
                e.SuppressKeyPress = true;
                var _ = SaveAndRebuildAsync();
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                e.SuppressKeyPress = true;
                txtSearch.Focus();
                txtSearch.SelectAll();
            }
            else if (e.Alt && e.KeyCode == Keys.Up)
            {
                e.SuppressKeyPress = true;
                MoveSelection(-1);
            }
            else if (e.Alt && e.KeyCode == Keys.Down)
            {
                e.SuppressKeyPress = true;
                MoveSelection(+1);
            }
            else if (e.KeyCode == Keys.F8)
            {
                e.SuppressKeyPress = true;
                JumpToNextIssueOrModified();
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (isBuilding)
            {
                e.Cancel = true;
                return;
            }
            int dirty = allEntries.Count(x => x.IsDirty);
            if (dirty > 0)
            {
                var r = MessageBox.Show(
                    string.Format("저장하지 않은 번역 수정 사항이 {0:N0}건 있습니다.\n저장하고 종료하시겠습니까?", dirty),
                    "미저장 변경 사항", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.Yes && !SaveOverridesWithFeedback()) { e.Cancel = true; }
            }
        }
    }

    internal class BuildProgressDialog : Form
    {
        private readonly TextBox txtOut;
        private readonly Label lblBanner;
        private readonly Button btnClose;
        private readonly Button btnRunPatcher;
        private Action onRunPatcher;

        public BuildProgressDialog()
        {
            Text = "패치 및 EXE 재빌드 진행";
            ClientSize = new Size(720, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ControlBox = false;
            BackColor = Color.FromArgb(15, 18, 26);
            ForeColor = Color.FromArgb(238, 242, 248);
            Font = new Font("Malgun Gothic", 9.2f);

            lblBanner = new Label
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(14, 10, 14, 6),
                ForeColor = Color.FromArgb(232, 185, 78),
                Font = new Font("Malgun Gothic", 9.8f, FontStyle.Bold),
                Text = "패치 및 단독 EXE 재빌드를 진행 중입니다... (약 10~15초 소요)"
            };

            txtOut = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(12, 15, 22),
                ForeColor = Color.FromArgb(204, 216, 232),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };

            var pnlBot = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(12, 8, 12, 8),
                BackColor = Color.FromArgb(20, 25, 36)
            };

            btnClose = new Button
            {
                Text = "닫기",
                Size = new Size(100, 32),
                Enabled = false,
                BackColor = Color.FromArgb(46, 56, 78),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnClose.Click += (s, e) => Close();

            btnRunPatcher = new Button
            {
                Text = "패처 실행 (게임에 적용)",
                Size = new Size(176, 32),
                Visible = false,
                BackColor = Color.FromArgb(34, 128, 82),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Bold)
            };
            btnRunPatcher.Click += (s, e) => { if (onRunPatcher != null) onRunPatcher(); Close(); };

            pnlBot.Controls.Add(btnClose);
            pnlBot.Controls.Add(btnRunPatcher);

            var pnlPad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 8) };
            pnlPad.Controls.Add(txtOut);

            Controls.Add(pnlPad);
            Controls.Add(lblBanner);
            Controls.Add(pnlBot);
        }

        public void AppendLine(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLine), line); return; }
            txtOut.AppendText(line + Environment.NewLine);
            txtOut.SelectionStart = txtOut.TextLength;
            txtOut.ScrollToCaret();
        }

        public void MarkFinished(bool ok, string msg, Action runPatcherAction = null)
        {
            if (InvokeRequired) { BeginInvoke(new Action<bool, string, Action>(MarkFinished), ok, msg, runPatcherAction); return; }
            lblBanner.ForeColor = ok ? Color.FromArgb(64, 210, 132) : Color.FromArgb(245, 110, 110);
            lblBanner.Text = msg;
            onRunPatcher = runPatcherAction;
            btnRunPatcher.Visible = ok && runPatcherAction != null;
            btnClose.Enabled = true;
            ControlBox = true;
        }
    }
}
