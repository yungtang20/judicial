# judicial3 — 刑事偵查筆錄與條陳輔助系統（開發中）

本倉庫是 judicial3 專案的完整工作區：C#／.NET 桌面程式、公司電腦可行性驗證工具（L0）、
法律智慧引擎的評測資產，以及作為需求來源的警政署例稿與下達表單。

> **使用限制**
> 程式目前**僅限虛構資料**，不得輸入或處理真實案件。專案仍有多項功能未實作、
> 公司端關卡未實測，不得對外稱為完成的 MVP 或已通過驗收。
> 倉庫內含警詢筆錄例稿、偵查犯罪手冊、下達表單等機關內部文件與個資欄位範本，
> **必須維持 private**。

---

## 專案定位

承辦人在公司 Windows 11 電腦上雙擊執行，從原始案情開始，依序完成候選案名、法律分析、
被害人與涉嫌人詢問、筆錄，並保存受理、破獲、移送三份 Word 文件；同一案件可重開、修訂、
追溯、備份與還原。

**明確不做**：多人協作、雲端同步、公開網站、全自動法律裁決、電子簽章、本地 LLM、
語音辨識、向量檢索、PDF 排版引擎。

**五個關卡**（未取得證據者一律標記 `NOT VERIFIED` 或 `BLOCKED`，不得改寫為 PASS）

| 關卡 | 內容 |
| --- | --- |
| L0 | 公司電腦實機可行性（可寫路徑、EXE 執行、Word、Gemini 連線） |
| G0 | 外傳控制：Privacy Gateway 與機關核准基準一致 |
| G1 | 真實文字召回：機關內部離線量測 |
| B0 | 案件智慧：專家定稿虛構案例上的案名／分析／問句品質 |
| M0 | 端到端：受理 → 破獲 → 移送，重開與還原一致 |

---

## 目前狀態

**已可執行**

- 案件建立、不可變 `CaseId`、原始來源只追加不可覆寫
- 來源修訂使依賴結果轉為 `STALE`；人工草稿與人工確認分離
- 跨案隔離、SQLite schema v11 遷移鏈（含備份）、過期版本拒絕
- 可逆式假名化與未知標記阻擋（`Judicial3.Privacy`）
- 備份／還原驗證（`integrity_check`、`foreign_key_check`、逐檔 SHA-256）
- 零安裝 self-contained 資料夾版發行，本機 HTML 經 WebView2 虛擬主機載入，主程序無入站監聽
- DOCX 範本的技術結構檢查（`Judicial3.TemplateCheck`）

**尚未實作／未驗證**

- 完整 Privacy Gateway 人工預覽與政策決定流程（Gemini 出站本身已接通：`judicial3-product/src/Judicial3.Desktop/Program.cs:1124-1126`、`:1195-1197`，測試 `tests/Judicial3.Ai.Tests/GeminiClientTests.cs`）
- 正式受理／破獲／移送 Word 範本（`templates/reception-brief-v1.docx`、`indictment-brief-v1.docx` 實為署頒詢問紀錄範本，runtime 未使用，僅 TemplateCheck 技術驗證；條陳已改純文字產出，見依據 `required-tags.json` history 欄）
- 被害人／涉嫌人詢問筆錄的完整作業流程
- B0 專家評測人工核定、G0 政策核定、L0 公司端實測
- UI v1.4 原件對照

法律品質評測（`evaluation/`）為工程基線。權威黃金案例為 `judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json`（10 案，2026-11-11 已 `APPROVED`，依 `APPROVAL_RECORD_2026-11-11.md`）；`GOLD_CASES_v1.0.json`（7 案，2026-11-10）較舊，僅為 v0.2 的前版。測評結果仍**不得作為正式品質或驗收依據**（B0 專家評定未簽署）。

---

## 目錄結構

```
judicial/
├── judicial3-product/          主產品原始碼（C#／.NET 10）
├── L0/                         公司電腦可行性驗證工具（獨立小型 WinForms）
├── judicial3_goal_v1.1/        法律智慧引擎 Goal v1.1 與附件
├── judicial3_新專案開發計畫書_v8_pstack_CSharp_NET_MVP.md
│                               開發計畫書 v8（執行基準草案，待核定）
├── 1141211附件-下達版/          警政署下達的 38 項表單附件（移送書、拘票、搜索票等）
├── .audit/                     驗證產出（截圖、對齊紀錄）
└── .scratch/                   暫存與抓取頁面
```

根目錄其餘文件為需求來源與範本，非產品程式：

| 類別 | 檔案 |
| --- | --- |
| 偵查手冊 | `1150602-全文版-警察偵查犯罪手冊全文版.pdf` |
| 署頒筆錄例稿 | 性騷擾（被害人／行為人）、跟蹤騷擾罪、違反保護令罪、家庭暴力罪、性影像（被害人／嫌疑人）、兒剝犯保 |
| 通用筆錄 | `通用被害人筆錄.doc`、`通用涉嫌人筆錄.doc`、`通用涉嫌人筆錄（移送）.doc` |
| 表單 | `照片黏貼表.docx`、`新套表.xlsm` |
| 領域素材 | `常用法條.txt`、`條陳.txt`、`傷害家族問句樣板.md` |

---

## judicial3-product

### 分層架構

`Desktop → Application → Domain`；`Storage`、`Ai`、`Privacy` 實作上層抽象。
桌面介面只走固定命令，不提供任意檔案、URL 或執行程序通道。

| 專案 | 職責 |
| --- | --- |
| `Judicial3.Domain` | 案件、來源、事實、證據、問句等領域模型與政策 |
| `Judicial3.Application` | 用例與命令 |
| `Judicial3.Storage` | SQLite schema v11、遷移鏈、來源與文件儲存 |
| `Judicial3.Ai` | 分析規則與 Prompt 資產 |
| `Judicial3.Privacy` | 可逆式假名化、未知標記阻擋 |
| `Judicial3.Composition` | 組裝根 |
| `Judicial3.Desktop` | WinForms 殼層 + WebView2 載入本機 `ui/`（HTML／CSS／JS） |
| `tests/` | 6 個測試專案（Domain／Storage／Ai／Privacy／Architecture／TemplateCheck） |
| `tools/` | L0Check、L0WordCheck、RestoreCheck、SourceCheck、TemplateCheck、UiHarness |
| `evaluation/` | 黃金案例、評分鎖版、各輪 raw 輸出與報告 |

### 建置與執行

需要 Windows、.NET 10 SDK（`global.json` 鎖 10.0.403）及 WebView2 Runtime。
於 `judicial3-product/` 執行：

```powershell
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

或使用整合腳本 `./build.ps1`（restore → locked-mode 驗證 → 全部測試 → 發行）。

預設資料路徑為 `%LOCALAPPDATA%\Judicial3-Development`，與 L0 路徑分離；
開發測試可用 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定獨立資料夾。**不要放置真實案件。**

### 可重跑驗證

```powershell
dotnet test Judicial3.sln
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\reception-brief-v1.docx reception-brief
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\indictment-brief-v1.docx indictment-brief
pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\artifacts\desktop\Judicial3.Desktop.exe
pwsh -NoProfile -File tools/verify.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-evidence-unique"
pwsh -NoProfile -File tools/verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-restore-evidence-unique"
pwsh -NoProfile -File tools/verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-zero-install-evidence-unique"
```

`verify*.ps1` 要求證據目錄不存在，並把 TRX、需求追溯 JSON、SHA-256 清單與 log 寫入該目錄。
`PARTIAL` 代表只連結部分子行為；測試通過不構成業務或安全核准。

### 法律智慧引擎評測

```powershell
bun evaluation/round0/pipeline/lock-check.mjs --evidence <run 目錄>...
```

`evaluation/round0/` 保存黃金案例（`GOLD_CASES_v1.0.json`）、計分鎖版
（`SCORING_LOCK_v1.1.json`）與 Round 0–8 的 raw 輸出與報告；
`evaluation/legal-sources/` 為官方法源抓取結果（`fetch-legal-sources.mjs` + `manifest.json`）。
評測規則見 `judicial3_goal_v1.1/docs/goals/`。

---

## L0 可行性工具

`L0/` 是獨立的 .NET 10 WinForms 小程式，用來在公司電腦實測資料寫入、Word 產生、
DPAPI、Gemini 連線與單一實例限制。**它不代表 v8 的 L0 關卡通過。**

```powershell
cd L0
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

將整個 `publish` 資料夾移到測試機（不可只複製 EXE），資料寫入
`%LOCALAPPDATA%\Judicial3-L0`。檢查紀錄：

```powershell
pwsh -NoProfile -File .\check-l0.ps1 -ExePath .\publish\Judicial3.L0.exe -ReportDirectory .
```

詳見 `L0/README.md`。

---

## 文件索引

| 文件 | 內容 |
| --- | --- |
| `judicial3_新專案開發計畫書_v8_...md` | 開發計畫書 v8：範圍、五關卡、RVE-01、ADR-101～104、R-23～R-30 |
| `judicial3-product/README.md` | 產品建置、操作與已知限制（細節最多） |
| `judicial3-product/CONTRACTS.md` | 跨層整合契約與紅線 |
| `judicial3-product/DEAD_CODE_CANDIDATES.md` | 待清理清單 |
| `judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md` | 法律智慧引擎 Goal v1.1 主文件 |
| `judicial3_goal_v1.1/docs/goals/annex/EVALUATION_v1.0.md` | A/B 評測方法與計分 |
| `judicial3_goal_v1.1/docs/goals/annex/PROCEDURAL_RULES_v1.0.md` | 問句程序規則（未人工核定） |
| `judicial3_goal_v1.1/docs/goals/annex/RE_v1.2.md` | 逆向研究授權、Gate 與停損規則 |
| `L0/README.md` | L0 工具操作與檢查步驟 |

---

## 資料與外傳邊界

- 所有 Gemini 出站必須經 Privacy Gateway 完成分類、假名化、人工預覽、政策決定與精確還原；
  核准文件缺失時，真實案件一律 `BLOCK`。
- 虛構測試不得使用真實案件或正式密鑰資料。
- 文件版本只追加；Word 檔與 SQLite 的跨資源提交需要可恢復的操作紀錄。
- 開發資料位置與 L0 資料位置分離，皆不得指向正式案件資料夾。
- 本倉庫含機關內部表單與個資欄位範本，**不得公開、不得改為 public**。

---

## 版本控制

| 分支 | 內容 |
| --- | --- |
| `main` | 完整工作區快照（程式、L0、評測資產、表單與例稿） |
| `round1-agnes-provider` | 舊 `judicial3-product` 獨立 repo 的 45 個 commit 歷史（路徑不含外層目錄） |

根目錄另有開發過程留下的暫存檔（`--nologo`、`)`、`Program.cs`、`.scratch/`、
`.claude/`、`skills-lock.json`），非產品內容。
