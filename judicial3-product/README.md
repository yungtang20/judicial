# judicial3 開發測試版

此專案仍在開發中，**僅限虛構資料**。已有案件建立、原始來源追加、Gemini／NVIDIA 出站整合（`Program.cs`，含 `GeminiClientTests`）、假名化出站預覽、人工輸入分析與 STALE 測試；尚無完整 Privacy Gateway 政策流程、詢問筆錄、正式 Word 範本或完整案件作業。不得用於真實案件，也不能稱為完成的 MVP。

## 建置與桌面操作

需要 Windows、.NET 10 SDK 及 WebView2 Runtime。在專案根目錄執行：

```powershell
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

使用者介面僅載入隨程式發行的本機 HTML，沒有提供本機 HTTP 服務。選擇「建立虛構案件」，輸入並追加虛構來源；可由 AI（Gemini／NVIDIA）產生分析草稿與問句，經假名化預覽後人工確認或拒絕，再追加來源觀察其變為 STALE。AI 輸出皆為草稿，不聲稱分析內容經法律驗證。

預設測試資料路徑為 `%LOCALAPPDATA%\Judicial3-Development`，與 L0 路徑分離；不應放置真實案件。啟動時若已有未知或不支援版本的資料庫，程式不會自動覆寫或遷移。開發測試可透過 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定獨立資料夾；此開發用途設定不是正式產品的資料位置政策。

## 可重跑驗證

```powershell
dotnet test tests/Judicial3.Domain.Tests/Judicial3.Domain.Tests.csproj
dotnet test tests/Judicial3.Storage.Tests/Judicial3.Storage.Tests.csproj
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\reception-brief-v1.docx reception-brief
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\indictment-brief-v1.docx indictment-brief
pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\artifacts\desktop\Judicial3.Desktop.exe
pwsh -NoProfile -File tools/verify.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-evidence-unique"
```

最後一個命令要求證據目錄不存在，執行 xUnit 並產生 TRX 與需求追溯 JSON。`PARTIAL` 代表只連結部分子行為；所有 v8 驗收項目仍維持 NOT VERIFIED，測試通過不構成業務或安全核准。兩個 TemplateCheck 命令只檢查實體 DOCX 的技術結構，不代表公司 Word 開啟、另存或正式範本驗收通過。UI 腳本使用獨立虛構資料庫並列印其位置；它不檢查 Gemini、Word、備份或其他未實作功能。

可用 `dotnet run --project tools/Judicial3.SourceCheck -- <尚不存在的測試資料庫路徑>` 重跑來源追加、跨案隔離、重開與過期版本拒絕的合成資料檢查；此命令會建立指定的新檔案，不覆寫現有檔。

備份還原與零安裝（self-contained 資料夾版）另有兩支可重跑腳本，兩者都要求證據目錄不存在，並把證據（JSON、SHA-256 清單、log）寫在指定目錄：

```powershell
pwsh -NoProfile -File tools/verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-restore-evidence-unique"
pwsh -NoProfile -File tools/verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-zero-install-evidence-unique"
```

第一個命令以虛構案建立資料、建立產品備份、還原到另一個空資料夾，逐項比對 `integrity_check`、`foreign_key_check`、備份與還原檔的 SHA-256、每個文件版本的 SHA-256，並驗證原案件目錄零變動與還原後的資料關係。第二個命令（未指定 `-DesktopFolder` 時會自行發行 self-contained 資料夾版到暫存目錄）驗證發行包結構與 SHA-256 清單、資料夾版直接執行時本機 HTML 經 WebView2 虛擬主機載入、主程序無入站 TCP 監聽，以及 DPAPI 本機往返（PowerShell 基準、發行包程式載入與儲存兩個方向）。

## 已知限制

- 公司端 L0、機關外傳核准範圍、B0/G0 專家評測、UI v1.4 原件及正式受理／破獲 Word 範本仍須取得對應證據。
- 開啟 v2 測試資料庫時會依既有遷移鏈（v2→v3→…→v11，每步先寫一份遷移前備份）升級至目前 schema v11；正式資料遷移與公司實機驗收仍未完成。早期錯誤版本已建立的 v6 缺表資料庫不在本次自動補建範圍。
- 備份還原只接受本程式產生的備份檔名（解析到資料資料夾的 `backups/`），或以原生檔案對話框挑選的外部備份檔；還原目標資料夾一律由原生資料夾對話框選擇，還原只寫入該空資料夾，不會覆蓋目前資料庫。驗證方式見 `tools/verify-backup-restore.ps1`。
- WebView2 NuGet 參考產生 `MSB3277` 的 WindowsBase 版本衝突警告；尚未完成根因排除與公司環境驗證。
- AI 產出的分析與問句皆為草稿，須人工確認；來源定位型別與分析資料尚未串接，尚不能提供法律來源追溯。
