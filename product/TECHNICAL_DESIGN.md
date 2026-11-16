---
doc_id: TECH-001
title: judicial3 技術選型、實作設計與驗證方法
status: DRAFT
version: 1.5
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_reported_head: b70f289dba7b6d14e6e7ea709ea3b5454403be17
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED

ssot_references:
  - ./ACCEPTANCE.md
  - ./Architecture.md
  - ./process.md
  - ./DATA_MODEL.md
  - ../judicial3-product/global.json
  - ../judicial3-product/Directory.Packages.props
  - ../judicial3-product/Directory.Build.props
  - ../judicial3-product/Judicial3.sln
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
---

# judicial3 — TECHNICAL_DESIGN.md

> **用途**：回答「要使用什麼程式／語言／套件、為什麼、放在哪一層、怎麼編譯與驗證」。本文件只記錄與已選技術直接相關的不可替換約束；案件操作順序由 [`process.md`](./process.md) 維護，架構邊界由 [`Architecture.md`](./Architecture.md) 維護，不重複定義法律規則。
>
> **重要**：以下「已選」表示程式及組態中可找到，不表示經機關驗收、公司電腦可執行或正式准用。`MAIN`／`LOCAL_REPORTED`／`PR7` 的版本界線沿用 `Architecture.md`。使用者已確認**授權範圍內經去識別化且由使用者逐次確認的副本可放行**（`SEC-DEC-20261114-01`），但目前真實案件的實作/公司實機安全驗收仍未完成，本次測試僅限虛構資料。

## 1. 技術選型總表（源自實際 repo）

| 領域 | 已選語言／框架／程式 | 已確認的版本或來源 | 為何採用／限制 |
| --- | --- | --- | --- |
| 產品執行環境 | **Windows x64 桌面** | `net10.0-windows`、`win-x64` | 配合公司電腦單人案件工作台；不是公開網站 |
| 核心語言 | **C# + .NET 10** | [`global.json`](../judicial3-product/global.json)：SDK **10.0.403**（`latestPatch`） | 強型別 Domain 與 Windows 原生整合；禁止臨時改成 Node/Python 後端 |
| 桌面殼 | **WinForms** | [`Judicial3.Desktop.csproj`](../judicial3-product/src/Judicial3.Desktop/Judicial3.Desktop.csproj)：`UseWindowsForms=true` | Windows 執行入口、本機對話框與系統能力；不引進 Electron |
| 介面 | **WebView2 + 本機 HTML/CSS/JavaScript** | `Microsoft.Web.WebView2` **1.0.4314.35** | 可用 HTML 排版，Desktop 控制固定命令；**不是遠端網站或本機 HTTP server** |
| 儲存引擎 | **SQLite** | `Microsoft.Data.Sqlite` **10.0.14** | 單機、可備份、可加 transaction 與 FK；不引進雲端資料庫 |
| 祕密保護 | **Windows DPAPI (CurrentUser)** | `System.Security.Cryptography.ProtectedData` **10.0.14** | 本機 API key 保護；不輸出密鑰、不可共用跨使用者裸密鑰 |
| 外部 AI | **Gemini / NVIDIA HTTP adapter** | `GeminiClient`、`NvidiaClient`、`IAiClient` | provider 可替換而 policy seam 固定；**NVIDIA 不得以 Gemini 的聲明授權真實案件** |
| DOCX 技術 | **OpenXML** | `DocumentFormat.OpenXml` **3.5.1** | 既有照片／文件技術仍可能使用；**條陳純文字不應走 Word**；正式公文另待核定 |
| 單元測試 | **xUnit + Microsoft.NET.Test.Sdk** | `xunit` **2.9.3**、Test SDK **17.14.1** | 保護 Domain、Storage、Privacy、AI、範本邏輯 |
| 架構測試 | **NetArchTest.Rules + Mono.Cecil** | **1.3.2** + **0.11.3** | 檢查依賴方向、Desktop/Storage 及 AI/DB seam |
| JS UI 測試 | **Node.js 22** | **PR7** GitHub Actions／`tests/*.test.cjs` | PR 候選使用 Node 內建 test runner；`main` 不得假稱已有同一套 CI |
| 法律品質評測 | **Bun/JavaScript 評測工具** | `evaluation/round0/pipeline/`（原產品文件記載） | 僅評測與基準比較，不當作桌面產品執行依賴 |
| 本機腳本 | **PowerShell** | `build.ps1`、`tools/verify*.ps1` | Windows 發行／證據蒐集／備份還原自動化 |
| CI/CD | **GitHub Actions** | `PR7`：`.github/workflows/judicial3-validation.yml`；`main` 尚無同檔 | Windows .NET 測試 + Ubuntu Node regression + 發行與 SHA-256；不代表正式上線 |

以上套件版本從 `main` 的 `Directory.Packages.props` 查得；若本機 HEAD 或 PR lockfile 不一致，**應以選定施工分支的實體檔案及 package lock 為準**，不得在文件裡手工把版本寫大卻沒改程式。

## 2. 程式目錄、執行方式與相對路徑

假設使用者報告的 clone 根目錄成立：

```text
D:\工作用\judicial\                      ← repository root（需本機驗證）
├── product\
│   ├── Architecture.md
│   ├── process.md
│   └── TECHNICAL_DESIGN.md
├── GLOSSARY.md
├── judicial3-product\
│   ├── global.json
│   ├── Directory.Packages.props
│   ├── Judicial3.sln
│   ├── src\
│   │   ├── Judicial3.Domain\
│   │   ├── Judicial3.Application\
│   │   ├── Judicial3.Storage\
│   │   ├── Judicial3.Ai\
│   │   ├── Judicial3.Privacy\
│   │   ├── Judicial3.Composition\
│   │   └── Judicial3.Desktop\ui\
│   ├── tests\
│   ├── tools\
│   ├── templates\
│   └── evaluation\
├── L0\
└── judicial3_goal_v1.1\
```

**路徑規則**：文中可點的 Markdown 連結一律相對於 `product/`，例如 `../judicial3-product/src/Judicial3.Desktop/Program.cs`；PowerShell 指令以「Git repo 根目錄」為工作目錄；程式內不寫死 `D:` 路徑。若 `product` 實際是另一份 clone 或在 `judicial3-product` 裡，應**先改整套連結映射**再落地。

### 本機位置確認（僅查詢，不修改）

```powershell
$repo = 'D:\工作用\judicial'
git -C $repo rev-parse --show-toplevel
git -C $repo rev-parse HEAD
git -C $repo branch --show-current
git -C $repo status --short
Test-Path "$repo\judicial3-product\Judicial3.sln"
Test-Path "$repo\product"
```

如果實際 repo root 或分支不同，先修本文 metadata 與所有 docs 的 link；**不可以只依上傳報告宣稱本機檢查 PASS**。

## 3. 執行期組裝與模組 Seam

```mermaid
flowchart LR
  UI["HTML / JS（不受信任）"] --> B["WebMessageTrustBoundary"]
  B --> D["Desktop 命令路由"]
  D --> A["CaseApplication / ICaseStore"]
  A --> S["SourceStore + SQLite"]
  D --> C["CaseHost"]
  C --> G["AiGateway / IAiClient"]
  G --> P["PrivacyGateway"]
  G --> E["外部模型"]
```

- `WebMessageTrustBoundary` 是 UI 與 Desktop seam，拒絕未知命令、非預期欄位、版本錯誤、重複 requestId、超長 payload 和不允許的檔名。不可讓 renderer 自由執行檔案路徑或外部 URL。
- `CaseApplication` 暴露 `ICaseStore`；`SourceStore` 實作該介面。Domain、Application 不依賴 SQLite 細節，Desktop 不直接依賴 Storage。
- `CaseHost` 是 Composition Root，集中選擇 Provider adapter、密鑰及 Storage；不得在 UI 另建第二套政策或偷偷繞過 Gateway。
- `IAiClient` 具有 Gemini/NVIDIA adapter；`AiGateway` 的 Interface 只承擔出站與結果，不承擔生成物入庫。PR7 候選的 `AiOperationLease` 是 Application/Storage 的持久化契約，非修改這個原則。
- `PseudonymizationContext`、token→原文對照必須留在本機；audit 僅記有用且被允許的 hash／metadata。所有外傳範圍需先受機關政策控制。

## 4. WebView2 與前端技術設計

### 4.1 已有選擇

- WinForms 載入程式發行包內的 `ui/` 本機 HTML/CSS/JavaScript；虛擬主機 origin `https://judicial3-dev.local/` 只作 WebView2 本機內容對應，**不是網際網路伺服器**。
- WebMessage 協定包含 `version=1`、`requestId`、固定 `command` 與該命令允許的欄位集合；實際契約以 [`WebMessageTrustBoundary.cs`](../judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs) 為權威。
- `main` UI 還有舊條陳 Word 及自動確認路徑；`PR7` 候選新增 `ui/brief-text.js`、純文字測試與 AI disclosure 預覽。**兩者不可直接互貼，應先檢查完整 diff 與原有 E2E。**

### 4.2 前端禁止事項

前端不持有真實 API key、不自行保存未去識別化外傳資料、不直接訪問 SQLite、不自行產生外傳 HTTP、不能跳過人工確認。UI 訊息只提出操作請求，是否允許以 Desktop／Application／Privacy 的同一契約為準。

## 5. SQLite、檔案與版本遷移設計

| 項目 | `MAIN` 可查證 | `PR7` 候選 | 不變量 |
| --- | --- | --- | --- |
| schema 版本 | `SourceStore.SchemaVersion = 11` | `SchemaVersion = 12` | 以指定分支程式為準；不跨版直接搬結構 |
| 來源 | `case_record` + append-only `source_record` | 延續並加強快照 guard | `CaseId` 不可變，`expectedRevision` 精確匹配 |
| 分析／問句／條陳 | Draft/Confirmed/Rejected/Stale 與來源連結 | PR7 候選強化 AI 對應記帳與交易 | 不覆寫確認歷史；不能在過時版本寫入 |
| `ai_operation` | **v10 已存在**，來源推進使過時 Pending → Superseded | v12 加輸出 SHA-256 等稽核接合 | 「#30 標題寫 v12」不代表 main 已 v12 |
| 詢問資料 | v11 新增角色指派、詢問場次及待查資料表 | 候選延續／擴充 | 表存在≠正式詢問筆錄流程完成 |
| 文件 | SQLite 文件版本記錄 + 受控本機目錄 | 不刪歷史；條陳純文字分流 | 版本只追加；正式公文範本未核定不得匯出 |
| 遷移 | 逐級備份、結構不符拒絕 | 另需 v11→v12 還原測試 | 不改原始庫、不得覆寫異常 DB |

**交易原則**：涉及同一次 AI 生成的輸入摘要、驗證後的草稿／問句批次、操作完成狀態與輸出 hash，目標應在同一 SQLite transaction 接受或全部 rollback；`main` 沒有完整 Desktop 全鏈，PR7 有候選實作且須再跑遷移與失敗注入測試。文件系統＋SQLite 的跨資源動作另需可恢復紀錄（不能宣稱 SQLite transaction 自動涵蓋外部檔案）。

**失效矩陣**：唯一權威工作矩陣見 [`DATA_MODEL.md §7`](./DATA_MODEL.md) `INV-*`；技術設計不複製第二份規則。

## 6. AI 模型與資訊保護選型

### 6.1 Provider adapter 與允許範圍

- `GeminiClient`、`NvidiaClient` 透過 C# `HttpClient` 呼叫外部供應商，交換 `AiResult`；不能把 Provider 的成功回應當法律準確性驗收。
- **只在虛構資料測試**：機關授權的業務放行條件已由使用者確定為「去識別化＋使用者逐次確認」；產品應落實直接/間接識別子檢查、逐次預覽、人工確認及供應商/用途限制。**文號或條款 hash 不應成為唯一技術開關**。目前主分支未具全部防線、PR7 仍需 Windows/公司端測試，尚不得以真實案驗收；NVIDIA 不可從既有 Gemini 記錄直接推定獲准。
- `PR7` 的一次性預覽需將即將送出的**完整 payload 與 system prompt**呈給承辦人；允許遮蔽並重新確認，但永不允許利用 renderer 原始案情文字直接跳過預覽。
- 為遵守資料最少化，外部 payload 不應包含資料庫永久 participant GUID；PR7 候選為每次預覽產生暫時 ID。遮蔽規則僅防部分可辨識格式，**不等於完整匿名化**。

### 6.2 來源精確定位及 Prompt 資產

- `sourceId + revision + start + length` 為司法證據引文的最小追溯座標；模糊匹配或只提供來源全文但不指明句段，不應當作已驗證依據。
- Gemini/NVIDIA 回覆需檢查結構、對象 ID、1–3 個 basisQuotes 及逐字定位；任何一題不符應整批拒絕，避免部分入庫誤導承辦人。
- 案情分析 Prompt 的權威文字在 [`Judicial3.Ai/Rules/analysis-prompt.txt`](../judicial3-product/src/Judicial3.Ai/Rules/analysis-prompt.txt)，由 `AnalysisRuleSet` 以 embedded resource 使用。評測管線應跟同一份版本及 SHA-256 關聯，避免評測 Prompt 與產品 Prompt 各自演化。
- 避免無意重試造成外部 API 配額消耗；記錄 provider、模型版本、輸入／輸出 digest、錯誤與取消原因，不把完整案情寫進一般 log。


### 6.3 候選本機去識別化引擎：`data-deidentification`（工程選型／待驗收）

**使用者提議（2026-11-14）**：採用 [Dean Lin 的 `data-deidentification`](https://github.com/dean9703111/data-deidentification) 協助案件外傳前的去識別化。**選型結論：優先研究其 `src/core/` 小型功能，而不是直接嵌入整個線上網站或讓司法案件流向外部網址。**本節為 `CANDIDATE / DESIGN_ONLY`，目前 judicial3 `main` 與 PR #7 均未經本次查核證明已依賴或整合該倉庫。放行權威屬 `SECURITY.md`，不是第三方 README。

| 屬性 | 一手證據及決策 |
| --- | --- |
| 上游專案 | `dean9703111/data-deidentification`；[固定審查 commit](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968)：`1f7b9298f94a9728cf6d181f84cfcce48c39d968`（2026-11-14 查核）。後續升版必須重跑審核。 |
| 授權 | 上游 [`LICENSE`](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/LICENSE)：**MIT**；若複製其程式，須在散布物保留著作權與授權聲明。第三方依賴授權另盤點，不能把 MIT 擴張到全部套件。 |
| 技術 | **TypeScript + Vite**、Vitest；上游 `package.json` 版本 `0.1.0`；上游支援 PDF/DOCX/XLSX/TXT/MD，但**第一階段只導入案件純文字偵測／遮蔽**。 |
| 優先重用 | `src/core/detector.ts`（`detect`／`addManualItem`）、`patterns.ts`（繁體中文／臺灣識別規則）、`redactor.ts`（`applyRedactions`、`outputFor`）、`types.ts`、`codes.ts`、`retention.ts`；必要依賴及 import 關係須由 lockfile 驗證。 |
| 非必要第一階段 | `src/formats/pdf.ts`、`docx.ts`、`xlsx.ts`、`ocr.ts`、整站 `src/main.ts` 及 `src/ui/`。不要為一個 text masking seam 直接新增 OCR、PDF parser 或網頁路由。 |
| 已知限制 | 姓名辨識依姓氏、規則及上下文，不能保證任意姓名與自由文字都命中；上游**預設可部分保留**、支援可逆 6 位十六進位編碼及 CSV 對照，這些都**不適合直接充當 AI 出站的安全預設**。 |
| 測試證據 | 上游 README 宣稱 372 個測試、瀏覽器內 OCR 評測；本輪只做**原始碼與文件靜態核對**，沒有在 judicial3 內跑上游測試，不能把其自述測試數當成整合驗收。 |

**建議的 Deep Module 與 Seam（不建立第二個 AI Gateway）**：

```mermaid
flowchart LR
  DB[(本機案件來源)] --> DESK[".NET Desktop：取得來源、封存快照"]
  DESK --> TS["WebView2 本機 TS 核心：偵測+完全遮蔽"]
  TS --> UI["本機預覽：遮蔽審查+使用者確認"]
  UI --> DESK
  DESK --> CHECK[".NET 驗證：同意憑證、digest、資料類別、供應商"]
  CHECK --> GATE["既有 AiGateway / Provider Adapter"]
  GATE --> EXT["獲准的外部 AI"]
  CHECK -.->|拒絕| BLOCK["BLOCK：不發 HTTP"]
```

- **界線固定**：前端 TS 是可替換的**偵測／遮蔽實作**；`.NET Desktop + Privacy Gateway` 對預覽憑證、實際出站字串及供應商負最後責任。前端不得擁有 API key、不直接發 AI HTTP、不接 SQLite；不能用 browser-only `localStorage` 規則開關取代安全政策。是否引入明確的 `IOutboundDeidentifier` 介面，須待比較第二個候選 Adapter 後決策，避免多一層淺薄轉接。
- **部署固定版離線資產**：在獨立 build step 從**鎖定 commit + lockfile**產生經測試的 JS bundle，與司法桌面程式本機 HTML 一起打包。不得 runtime 從 GitHub、CDN 或 `deanlin.net` 動態載入 JS/OCR。發行包登錄 JS SHA-256、上游來源、授權及 SBOM；WebView2 CSP/網路白名單不得被新套件放寬。
- **針對案件的預設**：上游 `retention` 使用**全隱藏（none）**、`applyRedactions(..., 'label')` 或產品自有的**本次預覽固定角色標記**（如 `[當事人-1]`）；**不得**採其部分保留的 `preview` 模式作 AI 出站預設。`code`＋CSV 還原檔、跨文件共用編碼只在獨立文件脫敏需求另經授權；AI 路徑預設不產生可逆輸出或 CSV。
- **司法專用偵測**：人物、別名、案號、車牌、精確時間／地址／地點、特殊事件及身分關係需用本案資訊補強；上游 name regex 不能識別全部假名、職務與間接識別；格式有效的身分證檢核碼也可能不涵蓋 OCR 誤讀、錯誤格式或測試號碼。
- **避免語義破壞**：事件、金額、行為、先後次序、犯罪要件所需事實仍須可理解。遮蔽前後引用座標必須由本機位移映射精確回溯，不能把 model 看到的 `[姓名]` offset 當原始 `SourceReference` offset；不能因誤判遮蔽「詐欺」「毒品」「轉帳」等法律要件文字。
- **確認是一次性的**：必須預覽**最終要傳送**的 user content＋system prompt，人工增加遮蔽後重置確認，並以 `previewId / caseId / revision / contextDigest / provider / model / payloadHash / promptHash` 綁定。伺服端只接納現有已保存版本；已確認內容與實際 HTTP payload 位元組級一致。**去識別化和使用者確認缺一不可**。
- **失敗策略**：偵測器故障、超時、沒有可信來源映射、跨案、規則版本不符、未知敏感片段、payload 回滾或 token 失效時 `BLOCK`，允許走人工案件處理；不得退回把原文直送的 legacy `analysis.generate(text)`。

**替代方案及選型 Gate（需實際比較，避免先引入再修補）**：

1. **A/B 比較**：A＝目前 PR7 本機 `OutboundRedactor`＋人工遮蔽候選；B＝在相同快照、模型、提示與測資下，加入第三方 `src/core/`。用**預先封存的虛構司法案件**比對漏遮蔽、誤遮蔽、角色一致性、法律問句及引文可追溯、前端效能與離線可用性。
2. **負例 Gate**：對姓名/別名、國民身分證號、車牌、帳戶、案號、罕見事件時地、具識別性的職務與自由文字做漏遮蔽探針；**已知可識別字串的測試輸出必須 0 殘留**，錯誤/未確認/重播/換案時 mock Provider **0 請求**。這個零殘留標準只針對**已知測試秘密**，不代表全世界任何未知個資均可被檢出。
3. **法律品質 Gate**：AI 所見去識別化文本是否仍能判斷金額、占有移轉、因果/意圖與反證，以及 `SourceReference` 回溯；以人工核准的虛構黃金案例測試，B 對 A **不可造成關鍵要件／引文回溯退化**。若不能同時改善隱私與維持法律品質，維持 A、僅移植高價值偵測規則。
4. **驗收 Gate**：`npm ci`、上游 `npm test`／`npm run build`（乾淨隔離）、judicial3 .NET/Node test、Windows WebView2 E2E、**進程實際網路觀測**（去識別化階段不得接觸外網）、MIT attribution／SBOM／依賴安全掃描；記錄固定 SHA、測試資料 hash、退出碼與差異。上游的 README/CI badge **不是** judicial3 整合測試證據。

**預期異動範圍（僅設計，未更動產品碼）**：`Judicial3.Desktop/ui/`（本機編譯資產與預覽 UI）、`Judicial3.Application/WebMessageTrustBoundary`（若新增固定命令）、`Judicial3.Ai`／`Judicial3.Privacy`（出站契約/檢查）、`tests/`（拒絕＋語義回歸）、`tools/`（供應鏈驗證）；保持 `AiGateway` 唯一出站、`Domain` 無前端依賴、`Storage` 不依賴 JS。跨層共用契約修改須走整合審查。

## 7. DOCX、條陳與資料格式決策

| 產物 | 技術 | 現況／限制 |
| --- | --- | --- |
| 受理／破獲條陳 | **純 HTML 文字編輯 + 系統剪貼簿（plain text）** | 目標：保存 Draft、獨立 Confirmed、保留所有空格／換行，**不產 Word**；main 仍有舊版出口 |
| 正式公文書 | 待核定原件後採 DOCX 範本填值與人工預覽 | 目前只有範本技術檢查與部分既有 OpenXML 能力，**不得稱正式輸出完成** |
| 照片相關表格 | `DocumentFormat.OpenXml` | 依現有功能保留；不能因移除條陳 Word CTA 而移除整個套件 |
| 來源／操作／稽核 | SQLite 與受控 JSON/JSONL 記錄 | 格式與允許欄位需受稽核規則約束；輸出／比對用 SHA-256 |
| 法源資產 | `evaluation/legal-sources/` + 正式來源版本 | 正式法源核對不依賴模型自行捏造法條；網站抓取不得逾越授權與 robots |

## 8. 本地開發與建置指令（PowerShell）

以下指令在 **repo 根目錄**執行，要求 Windows、符合 `global.json` 的 .NET 10 SDK、對應 NuGet packages 與必要的 WebView2 Runtime。**沒有在本次對話環境實際執行以下測試**。

```powershell
# 1. 先確認分支與程式現況
git rev-parse HEAD
git status --short
Get-Content .\judicial3-product\global.json
Get-Content .\judicial3-product\Directory.Packages.props

# 2. 專案 locked restore、build、unit tests
dotnet restore .\judicial3-product\Judicial3.sln --locked-mode
dotnet build .\judicial3-product\Judicial3.sln -c Release --no-restore
dotnet test .\judicial3-product\Judicial3.sln -c Release --no-restore --logger "trx;LogFileName=tests.trx"

# 3. Windows x64 自包含資料夾發行
# 本段應先以一致 RID restore，避免舊 lockfile / runtime target 不匹配
dotnet restore .\judicial3-product\src\Judicial3.Desktop\Judicial3.Desktop.csproj -r win-x64 --locked-mode -p:SelfContained=true
dotnet publish .\judicial3-product\src\Judicial3.Desktop\Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore -o .\judicial3-product\artifacts\desktop
```

**另依需求、在隔離測試資料夾執行**：

```powershell
pwsh -NoProfile -File .\judicial3-product\tools\verify.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-verify-unique"
pwsh -NoProfile -File .\judicial3-product\tools\verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-restore-unique"
pwsh -NoProfile -File .\judicial3-product\tools\verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-publish-unique"
```

**僅 PR7 分支存在的 Node regression**：

```powershell
node --version  # PR CI 鎖 22；本機應對齊
node --check .\judicial3-product\src\Judicial3.Desktop\ui\app.js
node --test .\judicial3-product\tests\*.test.cjs
```

Windows PowerShell 對 `*.test.cjs` 的傳遞方式可能依執行環境不同；必要時以明列檔名或由 Node/PowerShell 枚舉檔案執行，**不能把指令未執行寫成 PASS**。測試報告（TRX、exit code、sha256）存到獨立 `evidence/` 目錄，不混進受版控的原始碼／法律來源；若需刪除既有追蹤證據，須另行核准。

## 9. 執行環境與產品安全門檻

| 環境 | 需具備 | 最低核對方法 | 目前狀態 |
| --- | --- | --- | --- |
| 開發機 | Windows、.NET 10 SDK、WebView2 Runtime、Node 22（若執行 PR7 JS tests） | locked restore、build、unit、UI mock、檔案 hash | 本次沒有實跑 |
| 乾淨 Windows x64 測試機 | Self-contained 發行包＋WebView2 Runtime | 執行 EXE、案情切換、文字保留、原生剪貼簿、無入站監聽 | `NOT_VERIFIED` |
| 單位工作電腦（L0） | 核定可執行、可寫資料夾、Word 相容性、網路/DPAPI 政策 | L0 逐項紀錄與正式簽認 | `NOT_VERIFIED` |
| AI 外傳（G0） | 使用者已確認去識別化副本可在授權範圍放行；需驗證範圍、去識別化品質、明示確認與資料流 | 合格副本放行/未去識別化 0 出站負例、公司實機與網路驗證 | `POLICY DECIDED / RUNTIME NOT_VERIFIED` |
| 法律品質（G1/B0） | 官方法源、已審黃金案例、事前鎖定評分與人工盲評 | 固定輸入、來源座標、差異比對及專家簽認 | 不能以 CI 代替 |
| 業務端到端（M0） | P01–P10 交付與備份可重現 | Windows 實測、還原、正式模板比對 | `NOT_VERIFIED` |

## 10. 不新增的技術與選型變更控制

**暫不導入**：Electron、React + 額外前端打包鏈、ASP.NET Server、本機 HTTP listener、Entity Framework、PostgreSQL/雲端 DB、多使用者帳號系統、向量資料庫、RAG 基礎設施、本機 LLM、獨立 PDF 引擎。這不是說它們永遠不適用，而是目前程式已有對應 seam，新增技術會擴大部署、安全與測試成本，須有可證實的需求才能改。

任何技術替換需要先產生設計記錄（ADR，若屬難逆轉且有真實取捨）：**動機 → 被替換的 Interface → 替代方案 → 維護成本 → 遷移方案 → 回滾方案 → 自動化與實機驗收**。不得為了使用新框架而更改已核定的案件流程。

## 11. 變更驗收清單

- [ ] 確認實際 `git HEAD`／分支／工作樹與 `product/` 真正位置，更新三份文件 metadata。
- [ ] 確認所選分支的 `global.json`、`Directory.Packages.props`、`packages.lock.json` 完全一致。
- [ ] 以乾淨隔離測試資料執行 locked restore、build、xUnit、架構依賴測試及 PR7 Node regression（如適用）。
- [ ] 對儲存遷移執行 v10→v11 與（PR7 如適用）v11→v12、未知版拒絕及備份還原。
- [ ] 對 AI 外傳驗證取消、無許可、未知類別、供應商變更、預覽重播均使 provider **0 次**呼叫。
- [ ] 對條陳驗證保存 Draft、獨立確認、切槽防丟稿、複製位元／字元保真、條陳 Word CTA 消失。
- [ ] Windows WebView2 實機與剪貼簿、公司電腦 L0、機關政策 G0、法律品質 G1/B0、全鏈 M0 取得各自證據；未得證據保持 `NOT_VERIFIED`。
- [ ] 釐清本機未提交 DEBUG log 是否記錄敏感資訊；**本文件不授權刪除檔案或改寫 Git 歷史**。

## 12. 一手證據與版本連結

- [`main@fa03b1c`](https://github.com/yungtang20/judicial1/commit/fa03b1c902f4d088d8faef7c778f2d571a693a52)，原始程式：[global.json](../judicial3-product/global.json)、[套件版本](../judicial3-product/Directory.Packages.props)、[Solution](../judicial3-product/Judicial3.sln)、[CaseApplication](../judicial3-product/src/Judicial3.Application/CaseApplication.cs)、[SourceStore](../judicial3-product/src/Judicial3.Storage/SourceStore.cs)、[WebMessage 信任邊界](../judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs)。
- [`Draft PR #7`](https://github.com/yungtang20/judicial1/pull/7)（分支 `fix/matt-privacy-traceability-20261113`）：schema v12、`ai.prepare`、一次性預覽、原子稽核、Node 22 tests、[GitHub Actions workflow](https://github.com/yungtang20/judicial1/blob/fix/matt-privacy-traceability-20261113/.github/workflows/judicial3-validation.yml)。對應 [Actions run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595) 已確認 `completed/success`、head=`b70f289dba7b`；CI success 仍不能推論 Windows GUI/機關核准通過。
- `Architecture(1).md`：使用者提供的本機 `ebc334a` 報告，只有來源敘述、未在此環境存取 D 槽驗證。
