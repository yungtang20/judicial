using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace CaseManagerPreview;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new CaseManagerForm());
    }
}

internal sealed partial class CaseManagerForm : Form
{
    private readonly List<CaseRecord> cases;
    private CaseRecord? current;
    private BindingList<PersonRecord> people = new();
    private readonly ComboBox casePicker = new() { Width = 430, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox caseName = new() { Width = 420 };
    private readonly TextBox transferNumber = new() { Width = 260 };
    private readonly TextBox caseSummary = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly TextBox personStatement = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly Label personHeader = new() { AutoSize = true, Text = "請選擇人物" };
    private readonly DataGridView grid = new();
    private readonly RichTextBox original = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White };
    private readonly RichTextBox redacted = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.White };
    private readonly CheckBox reviewed = new() { AutoSize = true, Text = "我已核對原文與實際送出全文，確認沒有漏抓個資" };
    private readonly Button approvalButton = MakeButton("核准本次內容");
    private readonly Button simulateButton = MakeButton("模擬傳送（不連網）");
    private readonly Label reviewStatus = new() { AutoSize = true, ForeColor = Color.DarkSlateGray };
    private readonly Label footer = new() { AutoSize = true, Text = "僅供虛構資料測試｜尚未連接外部 AI、正式 Word 或案件卷證", ForeColor = Color.DarkRed };
    private PreviewResult? preview;
    private string baselineText = "";
    private ApprovalTicket? approval;
    private bool loading;
    private bool rendering;
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };

    public CaseManagerForm()
    {
        Text = "案件管理系統｜安全流程測試版";
        Width = 1500;
        Height = 940;
        MinimumSize = new Size(1030, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft JhengHei UI", 10);
        BackColor = Color.FromArgb(246, 248, 251);
        cases = LocalStore.Load();
        if (cases.Count == 0) { cases.Add(SampleCase()); LocalStore.Save(cases); }
        BuildLayout();
        RefreshPicker(cases[0]);
        FormClosing += (_, e) =>
        {
            try { SaveAll(); }
            catch (Exception ex) { MessageBox.Show("儲存失敗：" + ex.Message, "本機資料", MessageBoxButtons.OK, MessageBoxIcon.Error); e.Cancel = true; }
        };
    }

    private static Button MakeButton(string label) => new()
    {
        Text = label, AutoSize = true, Height = 34, FlatStyle = FlatStyle.System, Margin = new Padding(4, 3, 4, 3)
    };

    private static Label Caption(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(6, 9, 4, 3)
    };

    private static GroupBox Group(string title, Control content)
    {
        var outer = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(9) };
        outer.Controls.Add(content);
        return outer;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        Controls.Add(root);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        toolbar.Controls.Add(Caption("案件"));
        toolbar.Controls.Add(casePicker);
        var create = MakeButton("新增案件");
        create.Click += (_, _) => CreateCase();
        toolbar.Controls.Add(create);
        var save = MakeButton("儲存本機資料");
        save.Click += (_, _) => { try { SaveAll(); MessageBox.Show("已儲存至本機測試資料夾。", "儲存成功"); } catch (Exception ex) { MessageBox.Show(ex.Message, "儲存失敗"); } };
        toolbar.Controls.Add(save);
        casePicker.SelectedIndexChanged += (_, _) =>
        {
            if (!loading && casePicker.SelectedItem is CaseRecord picked && picked != current) SelectCase(picked);
        };
        root.Controls.Add(toolbar, 0, 0);

        tabs.TabPages.Add(BuildPeoplePage());
        tabs.TabPages.Add(BuildPrivacyPage());
        tabs.TabPages.Add(BuildLegalPage());
        tabs.TabPages.Add(BuildInterviewPage());
        tabs.TabPages.Add(BuildBriefPage());
        tabs.TabPages.Add(BuildFilePage());
        tabs.TabPages.Add(BuildBackupPage());
        root.Controls.Add(tabs, 0, 1);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        bottom.Controls.Add(footer);
        root.Controls.Add(bottom, 0, 2);
    }

    private static TabPage Placeholder(string name, string note)
    {
        var p = new TabPage(name) { BackColor = Color.White };
        p.Controls.Add(new Label { Text = note, Dock = DockStyle.Top, Padding = new Padding(25), Height = 100, Font = new Font("Microsoft JhengHei UI", 11) });
        return p;
    }

    private TabPage BuildPeoplePage()
    {
        var tab = new TabPage("人物與案情") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 69));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        tab.Controls.Add(layout);

        var info = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Padding = new Padding(3) };
        info.Controls.Add(Caption("案件名稱"));
        info.Controls.Add(caseName);
        info.Controls.Add(Caption("移送書號（本案共用）"));
        info.Controls.Add(transferNumber);
        caseName.TextChanged += (_, _) =>
        {
            if (loading || current is null) return;
            current.Name = caseName.Text;
            InvalidatePreview();
        };
        transferNumber.TextChanged += (_, _) =>
        {
            if (loading || current is null) return;
            current.TransferNumber = transferNumber.Text;
            foreach (PersonRecord p in current.People) p.TransferNumber = current.TransferNumber;
            grid.Refresh();
            InvalidatePreview();
        };
        layout.Controls.Add(info, 0, 0);
        caseSummary.TextChanged += (_, _) =>
        {
            if (loading || current is null) return;
            current.Summary = caseSummary.Text;
            InvalidatePreview();
        };
        layout.Controls.Add(Group("本案案情摘要（人、事、時、地、物）", caseSummary), 0, 1);

        var peopleLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        peopleLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        peopleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var add = MakeButton("＋ 新增人物");
        add.Click += (_, _) => AddPerson();
        var remove = MakeButton("刪除選取人物");
        remove.Click += (_, _) => RemovePerson();
        actions.Controls.Add(add);
        actions.Controls.Add(remove);
        actions.Controls.Add(Caption("點選姓名／任一欄位，可在下方編輯該人物案情。表格不支援 Excel 批量貼上。"));
        peopleLayout.Controls.Add(actions, 0, 0);

        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor = Color.White;
        grid.RowHeadersVisible = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(226, 241, 235);
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeight = 39;
        grid.RowTemplate.Height = 31;
        grid.DataError += (_, e) => e.ThrowException = false;
        string[,] columns =
        {
            { "姓名", "Name" }, { "身分證字號", "NationalId" }, { "出生地", "BirthPlace" },
            { "電話號碼", "Phone" }, { "出生年月日", "BirthDate" }, { "戶籍地", "RegisteredAddress" },
            { "現住地", "CurrentAddress" }, { "職業", "Occupation" }, { "教育程度", "Education" },
            { "年齡", "Age" }, { "性別", "Gender" }, { "關係人", "Relationship" },
            { "移送書號", "TransferNumber" }
        };
        for (int i = 0; i < columns.GetLength(0); i++)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = columns[i, 0], DataPropertyName = columns[i, 1],
                Width = i is 5 or 6 ? 205 : i == 12 ? 180 : i == 0 ? 135 : 125,
                ReadOnly = i == 12
            };
            grid.Columns.Add(col);
        }
        grid.SelectionChanged += (_, _) => LoadSelectedPerson();
        grid.CellEndEdit += (_, _) => { InvalidatePreview(); LoadSelectedPerson(); };
        peopleLayout.Controls.Add(grid, 0, 1);
        layout.Controls.Add(Group("人物總表（橫向捲動，完整個資只留本機）", peopleLayout), 0, 2);

        var personLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
        personLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        personLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        personLayout.Controls.Add(personHeader, 0, 0);
        personLayout.Controls.Add(personStatement, 0, 1);
        personStatement.TextChanged += (_, _) =>
        {
            if (loading) return;
            if (SelectedPerson() is PersonRecord p) { p.CaseStatement = personStatement.Text; InvalidatePreview(); }
        };
        layout.Controls.Add(Group("所選人物｜案情說明", personLayout), 0, 3);
        return tab;
    }

    private TabPage BuildPrivacyPage()
    {
        var tab = new TabPage("AI 去識別化／人工覆核") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(10) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        tab.Controls.Add(layout);

        var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        var regenerate = MakeButton("產生／重新檢查預覽");
        regenerate.Click += (_, _) => RegeneratePreview();
        var catchMiss = MakeButton("補抓右側選取文字");
        catchMiss.Click += (_, _) => CatchSelected();
        var learn = MakeButton("記住單一手動修改");
        learn.Click += (_, _) => LearnEdit();
        controls.Controls.Add(regenerate);
        controls.Controls.Add(catchMiss);
        controls.Controls.Add(learn);
        controls.Controls.Add(Caption("黃色＝已去識別化；請找出未標黃的漏抓內容。"));
        layout.Controls.Add(controls, 0, 0);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 7 };
        split.Panel1.Controls.Add(Group("本機原始文字（不傳出）", original));
        split.Panel2.Controls.Add(Group("實際預定外送文字（可人工修改）", redacted));
        split.SizeChanged += (_, _) => { if (split.Width > 400) split.SplitterDistance = split.Width / 2; };
        layout.Controls.Add(split, 0, 1);
        redacted.TextChanged += (_, _) =>
        {
            if (rendering) return;
            approval = null;
            reviewed.Checked = false;
            reviewStatus.Text = "文字已修改：舊核准失效，須重新人工確認。";
            UpdateButtons();
        };

        var reviewArea = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
        reviewArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        reviewArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        reviewArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        reviewArea.Controls.Add(reviewed, 0, 0);
        var bottomButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        approvalButton.Click += (_, _) => Approve();
        simulateButton.Click += (_, _) => SimulateSend();
        bottomButtons.Controls.Add(approvalButton);
        bottomButtons.Controls.Add(simulateButton);
        bottomButtons.Controls.Add(Caption("此版沒有任何外部 AI 網路呼叫，模擬傳送只檢查核准票據。"));
        reviewArea.Controls.Add(bottomButtons, 0, 1);
        reviewArea.Controls.Add(reviewStatus, 0, 2);
        layout.Controls.Add(reviewArea, 0, 2);
        UpdateButtons();
        return tab;
    }

    private PersonRecord? SelectedPerson() => grid.CurrentRow?.DataBoundItem as PersonRecord;

    private void LoadSelectedPerson()
    {
        if (loading) return;
        loading = true;
        try
        {
            PersonRecord? p = SelectedPerson();
            personHeader.Text = p is null ? "請先在上方選取人物" : p.Name + "｜" + p.Alias + "｜" + p.Relationship;
            personStatement.Text = p?.CaseStatement ?? "";
            personStatement.Enabled = p is not null;
        }
        finally { loading = false; }
    }

    private void SelectCase(CaseRecord c)
    {
        loading = true;
        try
        {
            current = c;
            caseName.Text = c.Name;
            transferNumber.Text = c.TransferNumber;
            caseSummary.Text = c.Summary;
            foreach (PersonRecord p in c.People) p.TransferNumber = c.TransferNumber;
            people = new BindingList<PersonRecord>(c.People);
            grid.DataSource = people;
            personStatement.Text = "";
        }
        finally { loading = false; }
        LoadSelectedPerson();
        RefreshWorkflowViews();
        InvalidatePreview();
    }

    private void RefreshPicker(CaseRecord chosen)
    {
        loading = true;
        try
        {
            casePicker.DataSource = null;
            casePicker.DisplayMember = nameof(CaseRecord.Name);
            casePicker.DataSource = cases;
            casePicker.SelectedItem = chosen;
        }
        finally { loading = false; }
        SelectCase(chosen);
    }

    private void CreateCase()
    {
        var c = new CaseRecord { Name = "新案件（僅限虛構資料）" };
        cases.Add(c);
        SaveAll();
        RefreshPicker(c);
        tabs.SelectedIndex = 0;
    }

    private void AddPerson()
    {
        if (current is null) return;
        var p = new PersonRecord { Alias = current.CreateAlias(), TransferNumber = current.TransferNumber };
        people.Add(p);
        grid.ClearSelection();
        if (grid.Rows.Count > 0) grid.CurrentCell = grid.Rows[grid.Rows.Count - 1].Cells[0];
        InvalidatePreview();
    }

    private void RemovePerson()
    {
        if (current is null || SelectedPerson() is not PersonRecord p) return;
        if (MessageBox.Show("確定刪除「" + p.Name + "」的人物資料？此操作不會刪除其他案件。", "確認刪除", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        people.Remove(p);
        InvalidatePreview();
        LoadSelectedPerson();
    }

    private void SaveAll()
    {
        grid.EndEdit();
        if (current is not null) current.UpdatedUtc = DateTime.UtcNow;
        LocalStore.Save(cases);
        casePicker.Refresh();
    }

    private void InvalidatePreview()
    {
        preview = null;
        approval = null;
        baselineText = "";
        reviewed.Checked = false;
        rendering = true;
        original.Clear();
        redacted.Clear();
        rendering = false;
        reviewStatus.Text = "案件資料已有變動。請重新產生去識別化預覽。";
        UpdateButtons();
    }

    private void RegeneratePreview()
    {
        if (current is null) return;
        grid.EndEdit();
        preview = PrivacyEngine.Create(current);
        baselineText = preview.Redacted;
        approval = null;
        reviewed.Checked = false;
        rendering = true;
        try
        {
            original.Text = preview.Original;
            redacted.Text = preview.Redacted;
            foreach (RedactionMark m in preview.Marks)
            {
                redacted.Select(m.Start, m.Length);
                redacted.SelectionBackColor = Color.LightGoldenrodYellow;
            }
            redacted.Select(0, 0);
            redacted.SelectionBackColor = Color.White;
        }
        finally { rendering = false; }
        reviewStatus.Text = preview.Warnings.Count == 0
            ? "已標黃 " + preview.Marks.Count + " 處；自動辨識不能保證零漏抓，需人工確認。"
            : "禁止核准：" + string.Join("；", preview.Warnings);
        UpdateButtons();
    }

    private void CatchSelected()
    {
        if (current is null || preview is null) { MessageBox.Show("請先產生預覽。"); return; }
        string selected = redacted.SelectedText;
        if (selected.Length < 2 || selected.Length > 64 || selected.Contains('\n')
            || selected.StartsWith("[", StringComparison.Ordinal) || selected.StartsWith("人物", StringComparison.Ordinal))
        {
            MessageBox.Show("請在右側選取 2–64 個尚未遮蔽的文字，不可選取已處理的標記。");
            return;
        }
        string replacement = "第三人" + (current.Corrections.Count + 1).ToString();
        PrivacyEngine.Remember(current, selected, replacement);
        SaveAll();
        RegeneratePreview();
        reviewStatus.Text = "已記住並標黃「" + selected + "」→「" + replacement + "」；請重新檢查全文。";
    }

    private void LearnEdit()
    {
        if (current is null || preview is null) { MessageBox.Show("請先產生預覽。"); return; }
        if (!PrivacyEngine.TryLearnSingleEdit(current, baselineText, redacted.Text, out string message))
        {
            MessageBox.Show(message, "無法自動記憶");
            return;
        }
        SaveAll();
        RegeneratePreview();
        reviewStatus.Text = message;
    }

    private void Approve()
    {
        if (current is null || preview is null)
        {
            MessageBox.Show("請先產生目前案件的去識別化預覽。");
            return;
        }
        var residual = PrivacyEngine.CheckResidualPii(current, redacted.Text);
        approval = ApprovalGate.Approve(current.Id, redacted.Text, reviewed.Checked, preview.Warnings.Count != 0 || residual.Count > 0);
        if (approval is null)
        {
            MessageBox.Show(residual.Count > 0
                ? "待傳送內容仍包含可自動辨識的敏感資訊，禁止核准：" + string.Join("、", residual)
                : "尚未勾選人工檢查，或仍有無法確定的同名人物，禁止核准。");
            return;
        }
        reviewStatus.Text = "本次已人工核准（僅本機），SHA-256：" + approval.PayloadHash[..16] + "…；任何修改都必須重新核准。";
        UpdateButtons();
    }

    private void SimulateSend()
    {
        if (current is null || !ApprovalGate.IsValid(approval, current.Id, redacted.Text))
        {
            MessageBox.Show("未有符合目前內容的人工核准票據，不允許出站。", "已阻擋");
            return;
        }
        MessageBox.Show("模擬出站通過核准檢查。\n沒有發送任何網路請求，沒有接觸外部 AI。\n本版僅適用虛構資料。", "離線測試");
        approval = null; // Single-use, never a standing approval.
        reviewed.Checked = false;
        reviewStatus.Text = "此次模擬已結束；下一次請求仍需重新人工核准。";
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        approvalButton.Enabled = preview is not null;
        simulateButton.Enabled = preview is not null && current is not null
                                 && ApprovalGate.IsValid(approval, current.Id, redacted.Text);
    }

    private static CaseRecord SampleCase()
    {
        var c = new CaseRecord
        {
            Name = "借款糾紛示範案（虛構）",
            Summary = "王測試表示於115年11月10日向陳範例借款15,000元，雙方約定月底返還。王測試又提到阿明在場，聯絡電話0900000000。"
        };
        c.People.Add(new PersonRecord { Name = "王測試", Alias = c.CreateAlias(), NationalId = "A100000000", Phone = "0900000000",
            Relationship = "涉嫌人", CaseStatement = "我有向陳範例借款，但並沒有一開始就不想還錢。阿明可以作證。" });
        c.People.Add(new PersonRecord { Name = "陳範例", Alias = c.CreateAlias(), Relationship = "被害人",
            CaseStatement = "王測試當初說可以在月底還款，我有交付款項。" });
        return c;
    }
}
