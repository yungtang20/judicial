
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace CaseManagerPreview;

/// <summary>UI workflow extension: local drafting, no external AI and no formal Word templates.</summary>
internal sealed partial class CaseManagerForm
{
    private readonly DataGridView legalIssuesGrid = NewGrid();
    private readonly DataGridView legalElementsGrid = NewGrid();
    private readonly ComboBox legalPersonPicker = new() { Width = 185, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox offenseInput = new() { Width = 160 };
    private readonly TextBox lawInput = new() { Width = 170 };

    private readonly DataGridView interviewGrid = NewGrid();
    private readonly DataGridView qaGrid = NewGrid();
    private readonly ComboBox interviewPersonPicker = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox interviewRolePicker = new() { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox interviewDate = new() { Width = 116, Text = DateTime.Now.ToString("yyyy-MM-dd") };
    private readonly TextBox colleagueSource = new() { Width = 310 };
    private readonly TextBox colleagueExcerpt = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly Label interviewState = new() { AutoSize = true, Text = "新增或選取筆錄場次" };

    private string selectedBriefKind = "受理";
    private readonly TextBox briefEditor = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Microsoft JhengHei UI", 11) };
    private readonly Label briefState = new() { AutoSize = true, Text = "尚未產製草稿" };

    private readonly TextBox caseFolderText = new() { Width = 690, ReadOnly = true };
    private readonly TextBox filingResult = new() { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
    private readonly Button archiveButton = MakeButton("封存目前案件");
    private readonly Button deleteRecordButton = MakeButton("刪除已封存案件之管理記錄");
    private bool workflowLoading;

    private static DataGridView NewGrid() => new()
    {
        Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false, BackgroundColor = Color.White, RowHeadersVisible = false,
        RowTemplate = { Height = 29 }
    };

    private static DataGridViewTextBoxColumn Col(string caption, string field, int width = 160, bool readOnly = false) =>
        new() { HeaderText = caption, DataPropertyName = field, Width = width, ReadOnly = readOnly };

    private sealed record PersonChoice(Guid Id, string Label)
    {
        public override string ToString() => Label;
    }

    private void RefreshWorkflowViews()
    {
        if (current is null) return;
        workflowLoading = true;
        try
        {
            var items = current.People.Select(p => new PersonChoice(p.Id, p.Name + "（" + p.Relationship + "）")).ToList();
            legalPersonPicker.DataSource = items.ToList();
            interviewPersonPicker.DataSource = items.ToList();
            legalIssuesGrid.DataSource = new BindingList<LegalIssue>(current.LegalIssues);
            interviewGrid.DataSource = new BindingList<InterviewSession>(current.Interviews);
            caseFolderText.Text = current.CaseFolder;
            archiveButton.Text = current.IsArchived ? "解除封存" : "封存目前案件";
            deleteRecordButton.Enabled = current.IsArchived;
            caseName.ReadOnly = current.IsArchived;
            transferNumber.ReadOnly = current.IsArchived;
            caseSummary.ReadOnly = current.IsArchived;
            personStatement.ReadOnly = current.IsArchived;
            grid.ReadOnly = current.IsArchived;
            legalIssuesGrid.ReadOnly = current.IsArchived;
            legalElementsGrid.ReadOnly = current.IsArchived;
            qaGrid.ReadOnly = current.IsArchived;
            colleagueSource.ReadOnly = current.IsArchived;
            colleagueExcerpt.ReadOnly = current.IsArchived;
            briefEditor.ReadOnly = current.IsArchived;
        }
        finally { workflowLoading = false; }
        RefreshLegalElementGrid();
        RefreshSelectedInterview();
        RefreshBrief();
        filingResult.Text = "選擇本案資料夾後，可唯讀掃描受理及破獲 PDF 的存在與可讀性。不讀取 PDF 內文，也不使用 OCR。";
    }

    private bool Writable()
    {
        if (current is null) return false;
        if (!current.IsArchived) return true;
        MessageBox.Show("此案件已封存。請先解除封存，才能修改資料。", "唯讀");
        return false;
    }

    private void WorkflowSave(bool invalidate = true)
    {
        if (current is null) return;
        current.UpdatedUtc = DateTime.UtcNow;
        LocalStore.Save(cases);
        if (invalidate) InvalidatePreview();
    }

    private TabPage BuildLegalPage()
    {
        var tab = new TabPage("司法分析（人工草稿）") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(9) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 41));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 57));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        tab.Controls.Add(layout);

        var addRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        addRow.Controls.Add(Caption("涉嫌人／人物"));
        addRow.Controls.Add(legalPersonPicker);
        addRow.Controls.Add(Caption("候選罪名"));
        addRow.Controls.Add(offenseInput);
        addRow.Controls.Add(Caption("法條"));
        addRow.Controls.Add(lawInput);
        var addIssue = MakeButton("新增罪名");
        addIssue.Click += (_, _) => {
            if (!Writable()) return;
            if (legalPersonPicker.SelectedItem is not PersonChoice choice) { MessageBox.Show("請先建立人物。"); return; }
            try
            {
                var issue = CaseWorkflow.AddLegalIssue(current!, choice.Id, offenseInput.Text, lawInput.Text);
                legalIssuesGrid.DataSource = new BindingList<LegalIssue>(current!.LegalIssues);
                SelectRowFor(legalIssuesGrid, issue);
                WorkflowSave();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        };
        addRow.Controls.Add(addIssue);
        layout.Controls.Add(addRow, 0, 0);

        legalIssuesGrid.Columns.AddRange(Col("候選罪名", nameof(LegalIssue.Offense), 185), Col("法條（由人核對版本）", nameof(LegalIssue.LawArticles), 235),
            Col("人工作成之分析意見", nameof(LegalIssue.Opinion), 480), Col("已確認", nameof(LegalIssue.Confirmed), 85, true));
        legalIssuesGrid.SelectionChanged += (_, _) => RefreshLegalElementGrid();
        legalIssuesGrid.CellEndEdit += (_, _) => {
            if (workflowLoading || current is null) return;
            if (SelectedIssue() is LegalIssue x) { x.Confirmed = false; x.ConfirmedUtc = null; }
            WorkflowSave();
        };
        layout.Controls.Add(Group("上方｜罪名總覽（須核對有效法條）", legalIssuesGrid), 0, 1);

        var elementActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var addElement = MakeButton("＋ 新增構成要件");
        addElement.Click += (_, _) =>
        {
            if (!Writable() || SelectedIssue() is not LegalIssue issue) return;
            issue.Elements.Add(new LegalElement());
            issue.Confirmed = false;
            RefreshLegalElementGrid();
            WorkflowSave();
        };
        var confirmIssue = MakeButton("確認所選罪名分析");
        confirmIssue.Click += (_, _) =>
        {
            if (!Writable() || SelectedIssue() is not LegalIssue issue) return;
            try { CaseWorkflow.ConfirmLegalIssue(issue); WorkflowSave(); legalIssuesGrid.Refresh(); MessageBox.Show("僅確認人工填入之草稿；尚未自動核對法源或產生法律意見。"); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "確認失敗"); }
        };
        elementActions.Controls.Add(addElement); elementActions.Controls.Add(confirmIssue);
        elementActions.Controls.Add(Caption("需分別填寫支持／反對／欠缺證據、原文引註及理由，不使用有罪機率。"));
        layout.Controls.Add(elementActions, 0, 2);
        legalElementsGrid.Columns.AddRange(Col("構成要件", nameof(LegalElement.ElementName), 170),
            Col("評估", nameof(LegalElement.Assessment), 95), Col("支持事實", nameof(LegalElement.SupportingFacts), 260),
            Col("反對事實", nameof(LegalElement.OpposingFacts), 260),
            Col("缺少證據", nameof(LegalElement.MissingEvidence), 200),
            Col("原文引述（勿捏造）", nameof(LegalElement.ExactSourceQuote), 250),
            Col("引文來源", nameof(LegalElement.Citation), 200),
            Col("判斷理由", nameof(LegalElement.Rationale), 250));
        legalElementsGrid.CellEndEdit += (_, _) =>
        {
            if (workflowLoading || current is null) return;
            if (SelectedIssue() is LegalIssue issue) { issue.Confirmed = false; issue.ConfirmedUtc = null; }
            WorkflowSave(); legalIssuesGrid.Refresh();
        };
        layout.Controls.Add(Group("下方｜構成要件逐項分析（可橫向捲動）", legalElementsGrid), 0, 3);
        layout.Controls.Add(new Label { Text = "此版僅提供人工資料與證據評估欄位。自動 AI 罪名建議、逐條法源版本與來源核驗尚未完成。", AutoSize = true, ForeColor = Color.DarkRed }, 0, 4);
        return tab;
    }

    private LegalIssue? SelectedIssue() => legalIssuesGrid.CurrentRow?.DataBoundItem as LegalIssue;
    private void RefreshLegalElementGrid()
    {
        workflowLoading = true;
        try
        {
            legalElementsGrid.DataSource = null;
            legalElementsGrid.DataSource = new BindingList<LegalElement>(SelectedIssue()?.Elements ?? new List<LegalElement>());
        }
        finally { workflowLoading = false; }
    }

    private static void SelectRowFor<T>(DataGridView g, T item) where T : class
    {
        foreach (DataGridViewRow row in g.Rows)
            if (ReferenceEquals(row.DataBoundItem, item)) { g.CurrentCell = row.Cells[0]; return; }
    }

    private TabPage BuildInterviewPage()
    {
        var tab = new TabPage("智慧問句／筆錄草稿") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(9) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        tab.Controls.Add(layout);

        interviewRolePicker.Items.AddRange(new object[] { "被害人", "證人", "涉嫌人" });
        interviewRolePicker.SelectedIndex = 0;
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        toolbar.Controls.Add(Caption("人物")); toolbar.Controls.Add(interviewPersonPicker);
        toolbar.Controls.Add(Caption("角色")); toolbar.Controls.Add(interviewRolePicker);
        toolbar.Controls.Add(Caption("實際日期")); toolbar.Controls.Add(interviewDate);
        var add = MakeButton("＋ 新增分次筆錄");
        add.Click += (_, _) =>
        {
            if (!Writable() || interviewPersonPicker.SelectedItem is not PersonChoice person) return;
            try
            {
                var rec = CaseWorkflow.AddInterview(current!, person.Id, interviewRolePicker.Text, interviewDate.Text);
                interviewGrid.DataSource = new BindingList<InterviewSession>(current!.Interviews);
                SelectRowFor(interviewGrid, rec);
                WorkflowSave();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        };
        toolbar.Controls.Add(add); layout.Controls.Add(toolbar, 0, 0);

        interviewGrid.Columns.AddRange(Col("角色", nameof(InterviewSession.Role), 120, true),
            Col("筆錄日期（實際）", nameof(InterviewSession.InterviewDate), 170),
            Col("第幾次", nameof(InterviewSession.SessionNumber), 95, true),
            Col("狀態", nameof(InterviewSession.Status), 160, true));
        interviewGrid.SelectionChanged += (_, _) => RefreshSelectedInterview();
        interviewGrid.CellEndEdit += (_, _) => { if (!workflowLoading && current is not null) WorkflowSave(); };
        layout.Controls.Add(Group("分次筆錄｜由同事製作也可註記，不阻擋條陳", interviewGrid), 0, 1);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        var addQuestion = MakeButton("＋ 新增問句"); addQuestion.Click += (_, _) => AddQa(false);
        var suggestSkeleton = MakeButton("按已確認構成要件產生問句骨架（非AI）");
        suggestSkeleton.Click += (_, _) =>
        {
            if (!Writable() || SelectedInterview() is not InterviewSession s) return;
            try
            {
                int n = QuestionScaffolder.AddFromConfirmedElements(current!, s);
                RefreshQuestionGrid();
                WorkflowSave();
                MessageBox.Show("已新增 " + n + " 道不重複的問句骨架。\n這不是 AI 智慧問句，也未核對法源、前案說法或法定權利，必須人工修正。");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "加入草稿失敗"); }
        };

        var followup = MakeButton("追問"); followup.Click += (_, _) => AddQa(true);
        var remove = MakeButton("刪除問句"); remove.Click += (_, _) =>
        {
            if (!Writable() || SelectedInterview() is not InterviewSession s || qaGrid.CurrentRow?.DataBoundItem is not InterviewQA qa) return;
            if (qa.IsMandatory) { MessageBox.Show("法定固定問句不可刪除。"); return; }
            s.Questions.Remove(qa); RefreshQuestionGrid(); WorkflowSave();
        };
        var exportDraft = MakeButton("匯出問答草稿 DOCX（非正式）");
        exportDraft.Click += (_, _) =>
        {
            if (current is null || SelectedInterview() is not InterviewSession s) return;
            using var picker = new SaveFileDialog
            {
                Filter = "Word 草稿|*.docx", DefaultExt = "docx", AddExtension = true,
                FileName = "問答草稿-" + (current.People.FirstOrDefault(p => p.Id == s.PersonId)?.Alias ?? "未知人物") + "-" + s.SessionNumber + ".docx"
            };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                string path = DraftWordExporter.Export(current, s, picker.FileName);
                MessageBox.Show("已匯出非正式 Word 草稿：" + path + "\\n不包含任何正式警詢告知、簽章或原始公版欄位。");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "匯出失敗"); }
        };
        var completed = MakeButton("確認此份筆錄已完成");
        completed.Click += (_, _) =>
        {
            if (!Writable() || SelectedInterview() is not InterviewSession s) return;
            try
            {
                CaseWorkflow.CompleteInterview(s); WorkflowSave(); interviewGrid.Refresh();
                DialogResult choice = MessageBox.Show(
                    "本份筆錄已標記完成。\n是：繼續製作下一份筆錄\n否：整合案情並製作條陳\n取消：停留此頁",
                    "下一步", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (choice == DialogResult.No) { tabs.SelectedIndex = 4; RefreshBrief(); }
                else if (choice == DialogResult.Yes) { qaGrid.DataSource = null; interviewPersonPicker.Focus(); }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "確認失敗"); }
        };
        var colleague = MakeButton("標記：其他同事製作");
        colleague.Click += (_, _) =>
        {
            if (!Writable() || SelectedInterview() is not InterviewSession s) return;
            s.Status = "由其他同事製作"; s.CompletedUtc = null;
            WorkflowSave(); interviewGrid.Refresh(); interviewState.Text = "此場次由其他同事製作：請自行核對來源與真實日期。";
        };
        actions.Controls.Add(addQuestion); actions.Controls.Add(suggestSkeleton); actions.Controls.Add(followup); actions.Controls.Add(remove); actions.Controls.Add(exportDraft);
        actions.Controls.Add(completed); actions.Controls.Add(colleague);
        layout.Controls.Add(actions, 0, 2);

        qaGrid.Columns.AddRange(Col("罪名", nameof(InterviewQA.Offense), 155),
            Col("構成要件", nameof(InterviewQA.LegalElement), 175),
            Col("建議原因", nameof(InterviewQA.Reason), 250),
            Col("問句", nameof(InterviewQA.Question), 400),
            Col("答句", nameof(InterviewQA.Answer), 400),
            Col("本案相關／案外陳述", nameof(InterviewQA.CaseRelevance), 170),
            Col("實際問過", nameof(InterviewQA.ActuallyAsked), 95));
        // The "實際問過" property is a boolean; use a checkbox to avoid text parsing.
        qaGrid.Columns.RemoveAt(qaGrid.Columns.Count - 1);
        qaGrid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "實際問過", DataPropertyName = nameof(InterviewQA.ActuallyAsked), Width = 95 });
        qaGrid.CellEndEdit += (_, _) => { if (!workflowLoading && current is not null) WorkflowSave(); };
        qaGrid.CurrentCellDirtyStateChanged += (_, _) => { if (qaGrid.IsCurrentCellDirty) qaGrid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        qaGrid.CellValueChanged += (_, _) => { if (!workflowLoading && current is not null) WorkflowSave(); };
        layout.Controls.Add(Group("問句／答句（可編輯，案外陳述不會自動寫入本案條陳）", qaGrid), 0, 3);

        var colleaguePanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 2 };
        colleaguePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
        colleaguePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        colleaguePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        colleaguePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var sourceFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        sourceFlow.Controls.Add(Caption("摘錄來源：日期／場次／角色"));
        sourceFlow.Controls.Add(colleagueSource);
        colleaguePanel.Controls.Add(sourceFlow, 0, 0);
        colleaguePanel.SetColumnSpan(sourceFlow, 2);
        colleaguePanel.Controls.Add(colleagueExcerpt, 0, 1);
        colleaguePanel.SetColumnSpan(colleagueExcerpt, 2);
        colleagueSource.TextChanged += (_, _) =>
        {
            if (!workflowLoading && WritableSilent() && SelectedInterview() is InterviewSession s)
            { s.ExcerptProvenance = colleagueSource.Text; WorkflowSave(); }
        };
        colleagueExcerpt.TextChanged += (_, _) =>
        {
            if (!workflowLoading && WritableSilent() && SelectedInterview() is InterviewSession s)
            { s.ColleagueExcerpt = colleagueExcerpt.Text; WorkflowSave(); }
        };
        layout.Controls.Add(Group("同事筆錄摘錄（人工登錄來源，不推定已取得 Word，無 OCR）", colleaguePanel), 0, 4);
        return tab;
    }

    private bool WritableSilent() => current is not null && !current.IsArchived;
    private InterviewSession? SelectedInterview() => interviewGrid.CurrentRow?.DataBoundItem as InterviewSession;
    private void RefreshSelectedInterview()
    {
        workflowLoading = true;
        try
        {
            var s = SelectedInterview();
            colleagueSource.Text = s?.ExcerptProvenance ?? "";
            colleagueExcerpt.Text = s?.ColleagueExcerpt ?? "";
            interviewState.Text = s is null ? "請先選擇一份筆錄" : s.Role + "／第" + s.SessionNumber + "次／" + s.Status;
            qaGrid.DataSource = null;
            qaGrid.DataSource = new BindingList<InterviewQA>(s?.Questions ?? new List<InterviewQA>());
        }
        finally { workflowLoading = false; }
    }
    private void RefreshQuestionGrid() => RefreshSelectedInterview();
    private void AddQa(bool followup)
    {
        if (!Writable() || SelectedInterview() is not InterviewSession s) return;
        if (s.Status != "草稿") { MessageBox.Show("筆錄已確認或由其他同事製作；不應直接改動已完成紀錄。"); return; }
        var qa = new InterviewQA { Question = followup ? "請就前述陳述進一步說明：" : "" };
        s.Questions.Add(qa);
        RefreshQuestionGrid(); SelectRowFor(qaGrid, qa); WorkflowSave();
    }

    private TabPage BuildBriefPage()
    {
        var tab = new TabPage("受理／破獲條陳") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(9) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        tab.Controls.Add(layout);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        var acceptance = MakeButton("受理條陳");
        acceptance.Click += (_, _) => { selectedBriefKind = "受理"; RefreshBrief(); };
        var solved = MakeButton("破獲條陳");
        solved.Click += (_, _) => { selectedBriefKind = "破獲"; RefreshBrief(); };
        var regen = MakeButton("重新整合已登錄案情");
        regen.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            var target = CaseWorkflow.GetOrCreateBrief(current, selectedBriefKind);
            if (target.Body.Length > 0 && MessageBox.Show("重新整合將取代目前未確認的編輯草稿（已確認版本保留）。繼續？", "草稿", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            CaseWorkflow.UpdateBrief(target, CaseWorkflow.ComposeBrief(current, selectedBriefKind));
            WorkflowSave(); RefreshBrief();
        };
        var save = MakeButton("儲存可編輯條陳");
        save.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            var target = CaseWorkflow.GetOrCreateBrief(current, selectedBriefKind);
            CaseWorkflow.UpdateBrief(target, briefEditor.Text);
            WorkflowSave(); RefreshBrief();
        };
        var confirm = MakeButton("確認條陳版本");
        confirm.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            try
            {
                var b = CaseWorkflow.GetOrCreateBrief(current, selectedBriefKind);
                if (!string.Equals(b.Body, briefEditor.Text, StringComparison.Ordinal)) CaseWorkflow.UpdateBrief(b, briefEditor.Text);
                CaseWorkflow.ConfirmBrief(b); WorkflowSave(); RefreshBrief();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        };
        var copy = MakeButton("複製條陳文字");
        copy.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(briefEditor.Text)) return;
            Clipboard.SetText(briefEditor.Text);
            MessageBox.Show("已複製文字；條陳不產生 Word，也不直接列印。");
        };
        actions.Controls.Add(acceptance); actions.Controls.Add(solved);
        actions.Controls.Add(regen); actions.Controls.Add(save);
        actions.Controls.Add(confirm); actions.Controls.Add(copy);
        layout.Controls.Add(actions, 0, 0);
        layout.Controls.Add(Group("A4 文字編輯區｜正式使用前仍需核對事實、法條與證據", briefEditor), 0, 1);
        layout.Controls.Add(briefState, 0, 2);
        return tab;
    }

    private void RefreshBrief()
    {
        workflowLoading = true;
        try
        {
            BriefDraft? b = current?.Briefs.FirstOrDefault(x => x.Kind == selectedBriefKind);
            briefEditor.Text = b?.Body ?? "";
            briefState.Text = (selectedBriefKind + "條陳｜") + (b is null
                ? "尚未整合；缺少本機 Word 不阻擋製作"
                : "版本 " + b.Version + "｜" + (b.IsConfirmed ? "已人工確認" : "編輯草稿")
                + "｜歷史確認版本 " + b.History.Count + " 份");
        }
        finally { workflowLoading = false; }
    }

    private TabPage BuildFilePage()
    {
        var tab = new TabPage("存卷／封存") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, Padding = new Padding(9) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        tab.Controls.Add(layout);
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        row.Controls.Add(Caption("本案資料夾"));
        row.Controls.Add(caseFolderText);
        var choose = MakeButton("選擇既有資料夾");
        choose.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            using var dialog = new FolderBrowserDialog { Description = "選擇本案的資料夾；此操作不會移動或刪除檔案" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                CaseFolderService.RelinkFolder(current, dialog.SelectedPath);
                caseFolderText.Text = current.CaseFolder;
                WorkflowSave();
                ScanCaseFolder();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "案件資料夾拒絕連結"); }
        };
        var scan = MakeButton("重新掃描 PDF"); scan.Click += (_, _) => ScanCaseFolder();
        row.Controls.Add(choose); row.Controls.Add(scan);
        layout.Controls.Add(row, 0, 0);
        layout.Controls.Add(Group("卷宗檔案（唯讀掃描，不解析 PDF 或 OCR）", filingResult), 0, 1);
        var archiveActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        archiveButton.Click += (_, _) =>
        {
            if (current is null) return;
            if (current.IsArchived)
                current.IsArchived = false;
            else if (MessageBox.Show("即使缺少 PDF 也可以封存；封存後程式改為唯讀，是否繼續？",
                     "封存確認", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                current.IsArchived = true;
            else return;
            WorkflowSave(); RefreshWorkflowViews();
        };
        deleteRecordButton.Click += (_, _) =>
        {
            if (current is null || !current.IsArchived) { MessageBox.Show("只能刪除已封存案件的管理記錄。"); return; }
            if (MessageBox.Show("刪除本機案件管理記錄？\n不會刪除任何資料夾或 PDF／Word 實體檔案。此操作不可復原，確定？",
                 "再次確認", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            var old = current;
            cases.Remove(old);
            LocalStore.Save(cases);
            if (cases.Count == 0) cases.Add(new CaseRecord { Name = "新案件（虛構測試）" });
            LocalStore.Save(cases);
            RefreshPicker(cases[0]);
        };
        archiveActions.Controls.Add(archiveButton);
        archiveActions.Controls.Add(deleteRecordButton);
        layout.Controls.Add(archiveActions, 0, 2);
        layout.Controls.Add(new Label { Text = "本機掃描僅確認檔名及檔案可讀性，不代表 PDF 內容正確或已完成正式存卷；所有外部雲端備份須由使用者手動處理。", AutoSize = true, ForeColor = Color.DarkRed }, 0, 3);
        return tab;
    }

    private void ScanCaseFolder()
    {
        if (current is null) return;
        var result = CaseFileScanner.Scan(current);
        current.LastDetectedReceptionPdf = result.ReceptionPdf ?? "";
        current.LastDetectedSolvedPdf = result.SolvedPdf ?? "";
        filingResult.Text = result.Message;
        WorkflowSave(invalidate: false);
    }
}
