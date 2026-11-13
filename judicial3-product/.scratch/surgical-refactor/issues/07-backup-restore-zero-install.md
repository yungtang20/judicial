# 07: 備份還原＋零安裝 E2E

**What to build:** 兩項可攜性驗證合併一票：(1) R-14 備份還原——備份後還原到另一目錄，`integrity_check`、`foreign_key_check`、manifest 與每個文件 SHA-256 逐項一致，還原結果不覆寫原案件目錄；(2) 零安裝約束驗證——self-contained 資料夾版在無安裝動作下可執行（對應公司機禁裝軟體、使用者已實測 EXE 正常運行的部署事實），驗證項含 WebView2 Runtime 相依（Win11 內建）與 DPAPI 本機往返。

**Blocked by:** 05（驗證腳本需先穩定；備份還原不依賴分層重構 04）

**Status:** implemented（實作與驗證腳本完成；清單項目待主線執行腳本後填證據）

- [ ] 備份→還原另一目錄→integrity_check/foreign_key_check/SHA-256 逐項比對一致
- [ ] 還原目錄與原目錄隔離：原案件目錄零變動（可驗證）
- [ ] Release 發行包（self-contained 資料夾版）零安裝執行驗證清單全過（含 DPAPI 往返、WebView2 虛擬主機載入）
- [ ] 還原後資料關係與名稱歷史一致（對照 v8 Phase 4 退出條件的先行子集）
- [ ] 驗證腳本可重跑、落 .audit 證據

> 勾選規則：本票 agent 依工作契約不代跑 build／test，故勾選留給主線執行下列命令並檢視證據後填寫；腳本以結束碼 0／1 fail-closed。

## 定案：`backup.restore` 路徑政策（回應票 08 觀察 3；v8 §3.4）

**決定——訊息通道不提供任何檔案路徑；還原的兩條路徑都只由桌面程式自己取得。**

1. 備份檔名一律由 `Judicial3.Application.BackupFilePolicy` 產生，且只能落在案件資料資料夾的 `backups/`：`development-yyyyMMdd-HHmmss.sqlite3`（建立備份）、`case-archive-<8 hex>-yyyyMMdd-HHmmss.sqlite3`（封存整案）。`CreateBackup` 與 `ArchiveCase` 不再自組檔名。
2. `backup.restore` 只接受 `backupFile`（純檔名）。信任邊界把它列為 PathField（`IsPlainFileName`：不得含分隔符、磁碟代號、控制字元），Desktop 再用 `BackupFilePolicy.ResolveProductBackupPath` 要求「符合產品檔名格式」且「解析後位於 `backups/` 內」且存在。契約不再有 `backupPath`／`targetDirectory` 兩個任意絕對路徑欄位。
3. `backup.restore_from_file` 無任何欄位：使用者以原生 `OpenFileDialog`（初始目錄＝`backups/`）挑選外部備份檔（例如別台電腦帶來的備份）。路徑只由對話框提供，不經訊息通道。
4. 還原目標資料夾一律由原生 `FolderBrowserDialog` 選擇；`CaseApplication.RestoreBackupToNewDirectory` 再驗證「不是目前資料資料夾、必須為空」，複製後驗證資料庫身分與 schema（失敗即刪除半成品，不留可用檔案），並回傳還原檔 SHA-256。
5. UI 移除自由輸入路徑欄位（原本也沒有事件處理，屬死 UI），改為 `backup.list` 清單＋「還原所選備份」＋「從外部備份檔還原（檔案對話框）」。
6. 一般性原則：`backup.create`／`backup.list` 供前端使用時只回傳檔名與雜湊（絕對路徑 `backupPath` 仍回傳供顯示，但不被任何後續命令接受為輸入）。

## 落地檔案

| 檔案 | 內容 |
| --- | --- |
| `src/Judicial3.Application/BackupFilePolicy.cs`（新） | 備份檔名格式、產品檔名判斷、`backups/` 內路徑解析 |
| `src/Judicial3.Application/CaseApplication.cs` | `DataDirectory`、`RestoreBackupToNewDirectory`（隔離、空目標、驗證失敗清半成品、回傳 SHA-256） |
| `src/Judicial3.Application/WebMessageTrustBoundary.cs` | `backup.list` 契約；`backup.restore` 改為 `backupFile` 且列入 PathFields；新增 `backup.restore_from_file` |
| `src/Judicial3.Desktop/Program.cs` | `backup.list`／`backup.restore`（產品備份）／`backup.restore_from_file`（對話框）與原生對話框；備份檔名改用政策 |
| `src/Judicial3.Desktop/ui/index.html`、`ui/app.js` | 還原卡片改為清單＋對話框流程；`loadBackupList`／`runRestore` |
| `tests/Judicial3.Storage.Tests/RestorePolicyTests.cs`（新） | 檔名政策、訊息契約（含舊欄位被拒）、還原隔離與負向情境 |
| `tools/Judicial3.RestoreCheck/`（新） | 備份還原 E2E（16 項檢查，輸出 `restore-evidence.json`） |
| `tools/verify-backup-restore.ps1`（新） | 驅動上述工具、要求證據目錄不存在、寫 log 與摘要 |
| `tools/verify-zero-install.ps1`（新） | 零安裝清單 11 項：發行包結構／SHA-256 清單、WebView2 Runtime、資料夾版直接執行＋虛擬主機載入、無入站 TCP 監聽、DPAPI 本機往返（基準＋程式讀／寫）、實際產出資料庫 |

## 驗證執行方式（主線；證據落 `.audit`）

```powershell
# (1) 備份還原 R-14：證據目錄必須不存在
pwsh -NoProfile -File tools/verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory .audit/ticket07-backup-restore

# (2) 零安裝發行包：未指定 -DesktopFolder 時自行 publish self-contained 到暫存目錄
pwsh -NoProfile -File tools/verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory .audit/ticket07-zero-install
#    重用 build.ps1 的發行輸出（不重新發行）：加上 -DesktopFolder artifacts/desktop
```

(1) 的檢查項目（`restore-evidence.json` 內 `checks[]`）：E2E-01 虛構資料建立、E2E-02 備份＋雜湊、E2E-03 備份 `integrity_check`／`foreign_key_check`、E2E-04 原目錄基準、E2E-05 還原到新目錄、E2E-06 還原檔與備份檔 SHA-256 一致、E2E-07 還原檔 `integrity_check`／`foreign_key_check`、E2E-08 備份與還原全表逐列 dump 一致、E2E-09 資料關係與名稱歷史（經產品 API 讀回）、E2E-10 每個 `document_version` 的實體檔 SHA-256 一致且還原後相同、E2E-11 原目錄零變動、E2E-12 原資料庫 dump 零變動、E2E-13 還原成品殘留、E2E-14 負向拒絕（目前資料夾／非空目標）、E2E-15 檔名政策、E2E-16 還原檔可由產品開啟。
(2) 的檢查項目：ZI-01 自帶執行階段、ZI-02 SHA-256 清單、ZI-03 WebView2 Runtime、ZI-04 直接執行＋虛擬主機載入、ZI-05 無入站 TCP 監聽、ZI-06 DPAPI 本機基準、ZI-07 程式載入外部 DPAPI 密文、ZI-08 程式寫入密文（PowerShell 解回）、ZI-09 清除 Key、ZI-10 無殘留程序、ZI-11 實際產出資料庫。

## 本輪已完成的驗證（腳本層，非最終驗收）

- `tools/verify-zero-install.ps1` 以**既有**發行資料夾 `artifacts/desktop-preview`（11-09 建置）乾跑（`-DesktopFolder` 模式，未執行任何 build）：ZI-01～ZI-06、ZI-10、ZI-11 全部 PASS（UIA 就緒、虛擬主機載入、netstat 取樣、PowerShell DPAPI 往返、資料庫產出均實測可用）；ZI-07～ZI-09 因該舊建置的 `ui/app.js` 完全沒有 AI 設定接線（已核對其檔案內容）而在狀態文字等待逾時——需對新發行包重跑。
- 乾跑同時暴露並修掉一個現行 UI 的真缺陷（與票 05 根因同型）：`loadAiSettings()` 宣告在 `initEventListeners()` 內，但 `switchTab()` 在模組層呼叫它 → 點「系統設定」頁籤會拋 `ReferenceError`，AI 設定永不載入。已把 `loadAiSettings` 連同新的 `loadBackupList`／`runRestore` 移到模組層，事件註冊留在 `initEventListeners()`。此修正同時是本票 ZI-07～ZI-09 能成立的前提。
- `node --check`（`ui/app.js`）與 PowerShell 剖析器（兩支 `.ps1`）皆無語法錯誤；`tools/Judicial3.RestoreCheck` 已產生 `packages.lock.json`（新專案不進 `Judicial3.sln`，比照 `Judicial3.UiHarness` 以專案路徑呼叫）。

## 未涵蓋（不得視為通過）

- 公司機實機：未簽章 EXE 政策（AppLocker／SmartScreen／白名單）、Word 開檔、USB 或內部共用搬入、預定程式資料夾可寫。
- 子程序與 UDP 監聽、冷啟動時間與記憶體等其餘 L0 檢查項。
- 還原後改用還原資料夾為正式資料位置的政策（現為人工以 `JUDICIAL3_DEV_DATA_DIRECTORY` 切換）。
- 兩支新腳本的 C#／xUnit 程式碼尚未在本票編譯或執行（依工作契約由主線 `build.ps1`／`dotnet test` 驗證）。
