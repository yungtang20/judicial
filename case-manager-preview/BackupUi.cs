using System.Drawing;
using System.Windows.Forms;

namespace CaseManagerPreview;

internal sealed partial class CaseManagerForm
{
    private readonly TextBox rootDirectoryText = new() { ReadOnly = true, Width = 690 };
    private readonly TextBox backupStatus = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private TabPage BuildBackupPage()
    {
        var tab = new TabPage("案件資料夾／備份") { BackColor = Color.White };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tab.Controls.Add(layout);

        var rootRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        rootDirectoryText.Text = CaseFolderService.GetActiveRoot();
        rootRow.Controls.Add(Caption("新案件存放根目錄")); rootRow.Controls.Add(rootDirectoryText);
        var chooseRoot = MakeButton("修改新案件根目錄");
        chooseRoot.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog { Description = "只影響未來新案件；不移動舊案件" };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                CaseFolderService.SetActiveRoot(picker.SelectedPath);
                rootDirectoryText.Text = CaseFolderService.GetActiveRoot();
                backupStatus.Text = "已切換新案件根目錄。已存在案件仍保留其原先資料夾，沒有搬移任何檔案。";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "根目錄設定失敗"); }
        };
        rootRow.Controls.Add(chooseRoot);
        layout.Controls.Add(rootRow, 0, 0);

        var caseRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        var newFolder = MakeButton("為本案建立暫存資料夾");
        newFolder.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            try
            {
                CaseFolderService.EnsureTemporaryFolder(current);
                WorkflowSave(false);
                RefreshWorkflowViews();
                backupStatus.Text = "本案資料夾：" + current.CaseFolder;
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "建立資料夾失敗"); }
        };
        var import = MakeButton("匯入正式受理／破獲 PDF");
        import.Click += (_, _) =>
        {
            if (!Writable() || current is null) return;
            using var picker = new OpenFileDialog { Filter = "PDF 檔案|*.pdf", Title = "僅匯入你已自行核對檔名的正式 PDF" };
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                string path = CaseFolderService.ImportOfficialPdf(current, picker.FileName, cases);
                WorkflowSave(false);
                RefreshWorkflowViews();
                ScanCaseFolder();
                backupStatus.Text = "已複製 PDF：" + path + "\r\n僅驗證檔名與檔案可讀性；未驗證內容。";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "匯入失敗（沒有覆寫既有 PDF）"); }
        };
        caseRow.Controls.Add(newFolder); caseRow.Controls.Add(import);
        caseRow.Controls.Add(Caption("首份正式 PDF 決定本案名稱與資料夾名稱；撞名會在「案」後加 -1、-2。"));
        layout.Controls.Add(caseRow, 0, 1);

        var backupRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true };
        var save = MakeButton("建立完整備份（ZIP + SHA-256）");
        save.Click += (_, _) =>
        {
            try
            {
                SaveAll();
                using var picker = new SaveFileDialog
                {
                    Filter = "ZIP 備份|*.zip", Title = "選擇新的備份檔名（不得覆寫）",
                    FileName = "judicial3-preview-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
                    OverwritePrompt = true
                };
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (File.Exists(picker.FileName)) { MessageBox.Show("已存在同名檔案，禁止覆寫。"); return; }
                string file = LocalBackup.CreateVerifiedBackup(cases, picker.FileName);
                var result = LocalBackup.VerifyBackup(file);
                backupStatus.Text = "備份已成功，逐檔 SHA-256 驗證通過。\r\n" + file +
                    "\r\n檔案數：" + result.Entries.Count + "；備份為未加密 ZIP，僅用於虛構測試資料。";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "備份失敗"); }
        };
        var restore = MakeButton("還原到新資料夾（不覆寫）");
        restore.Click += (_, _) =>
        {
            using var source = new OpenFileDialog { Filter = "ZIP 備份|*.zip" };
            if (source.ShowDialog(this) != DialogResult.OK) return;
            using var target = new FolderBrowserDialog { Description = "選擇還原目的地的「上層目錄」；程式會建立全新獨立子目錄" };
            if (target.ShowDialog(this) != DialogResult.OK) return;
            string dest = Path.Combine(target.SelectedPath, "Judicial3-Restored-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                LocalBackup.RestoreToNewDirectory(source.FileName, dest);
                backupStatus.Text = "已在新的獨立資料夾還原，原始資料完全沒有覆寫：\r\n" + dest +
                    "\r\n請自行核對後再決定是否使用，系統不會直接切換現行資料。";
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "還原失敗"); }
        };
        backupRow.Controls.Add(save); backupRow.Controls.Add(restore);
        layout.Controls.Add(backupRow, 0, 2);
        backupStatus.Text = "安全提醒：本預覽版使用未加密的本機資料庫與 ZIP 備份，只允許虛構資料；不能處理真實刑事案件。";
        layout.Controls.Add(Group("檔案管理／完整性回報", backupStatus), 0, 3);
        return tab;
    }
}
