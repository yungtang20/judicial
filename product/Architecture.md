---
doc_id: ARCH-001
title: judicial3 案件管理系統架構（審查修訂版）
status: DRAFT
version: 1.6
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_branch: fix/matt-privacy-traceability-20261113
candidate_pr_reported_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED

source_scope: GitHub main/PR7 原始碼與設定、GitHub Issue/PR、使用者上傳的 Architecture(1).md
ssot_references:
  - ./ACCEPTANCE.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/src/Judicial3.Application/CaseApplication.cs
  - ../judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.cs
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./SECURITY.md
  - ./rule.md
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
policy_decision: SEC-DEC-20261114-01
---

# judicial3 — Architecture.md

> **用途**：本文件記錄已查證的系統形狀、主線與支線、不可破壞的模組契約及待決事項。它不是已通過驗收的宣告。**本次開發與未驗收程式仍僅用虛構案件資料測試；使用者已確認機關授權「經去識別化、由使用者逐次預覽並確認的副本，始可於授權範圍內放行」（`SEC-DEC-20261114-01`），但實際程式/公司端驗收未完成。**
>
> **三種基線禁止混用**：`MAIN_VERIFIED`＝能從 GitHub `main@fa03b1c` 直接讀到的程式；`LOCAL_REPORTED`＝上傳文件敘述的本機 `ebc334a`（此環境無法開啟使用者 D 槽，未獨立證實）；`PR7_CANDIDATE`＝Draft PR #7 分支的程式，**尚未合併 main**。以下每一項實作結論必須帶適用基線。

## 1. 版本事實與審查修正

| 主題 | `main@fa03b1c` 已查證 | 上傳文件的本機 `ebc334a` | Draft PR #7 候選（尚未合併） |
| --- | --- | --- | --- |
| SQLite schema | **v11**，`ai_operation` 在 v10 已存在 | 文件稱 v11；未獨立查核 | **v12**，加入 AI 輸出摘要／原子提交相關變更 |
| 條陳 Word 出口 | `document.export` 仍在命令白名單與 UI | 文件稱已移除（`40ec2f8`） | PR 文案及部分 UI 修改主張純文字；合併前不視為 main 功能 |
| 條陳保存即確認 | `app.js` 呼叫 `brief.add` 隨即 `brief.review(true)` | 文件稱已拆成「保存 Draft／獨立確認」（`b584653`） | PR 候選主張已拆分、保留空白與換行 |
| AI 出站預覽 | `analysis.generate`／`questions.generate` 仍接受 renderer `text`；沒有 `ai.prepare` | 文件稱授權記帳後端已接線，但預覽 UI 未完成 | `ai.prepare` → 完整預覽 → 單次確認 → 帶 `previewId` 的生成命令 |
| CI | `main` 沒有 `.github/workflows` | 文件主張有 `judicial3-ci.yml`，未獨立核對 | `.github/workflows/judicial3-validation.yml`（僅 PR 分支） |
| Windows/端到端驗證 | 本次未執行 | 上傳文件標記 `NOT_VERIFIED` | [GitHub Actions run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595) 已核對 `success`，head=`b70f289dba7b`；WebView2 真人點擊、公司端、真實案核准仍未驗證 |

**審查結論**：上傳文件架構合理，但「本機 HEAD」和「GitHub 已驗證」必須分欄；不能把 PR #7 的 schema v12 或預覽流程寫成 `main` 的行為。上傳文件中的具體未提交內容（DEBUG log、證據檔、法律扶助表）屬 **LOCAL_REPORTED**，非本次查核結論。

## 2. 檔案位置與權威來源

預定放置位置：`D:\工作用\judicial\product\Architecture.md`。**此路徑是否與本次 GitHub clone 同一工作樹，仍待使用者電腦驗證。** 若專案根目錄為 `D:\工作用\judicial`，文件位於其下的 `product/`，則相對連結應使用 `../judicial3-product/...`，而不是 `src/...`。

- 領域術語：[GLOSSARY](../GLOSSARY.md)；沒有定義的術語先標待定，不在各文檔自行發明第二定義。
- 系統層次與硬性界線：[CONTRACTS](../judicial3-product/CONTRACTS.md) 及 [ArchitectureTests](../judicial3-product/tests/Judicial3.Architecture.Tests/ArchitectureTests.cs)。
- 操作順序／條件分支：[`process.md`](./process.md)。
- 程式、函式庫、建置、測試、替換限制：[`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md)。
- 資料關係／原始版本依賴及唯一權威失效矩陣：[`DATA_MODEL.md`](./DATA_MODEL.md)；其他文件只引用其規則 ID，不另行維護第二份矩陣。
- 業務規則、出站政策：[rule.md](./rule.md)、[SECURITY.md](./SECURITY.md)；後續驗收與任務清單：[`ACCEPTANCE.md`](./ACCEPTANCE.md)、`todo.md`。

`DECIDED`（已決策）／`IMPLEMENTED`（有程式）／`VERIFIED`（有可重現證據）／`NOT_VERIFIED`（未驗證）／`BLOCKED`（有阻擋）是**工程進度標記**，不等於程式內 `Draft`、`Confirmed`、`Rejected`、`Stale` 的**案件資料狀態**。

## 3. 產品目標與非目標

目標：Windows 單人離線優先的案件作業台，從建立案件、追加原始來源、人物／事實／證據整理、法律分析／問句草稿、人工確認、詢問、條陳到文書與備份，全程保留來源、版本與人工責任。

現行基礎：.NET 10 Windows／WinForms 殼、WebView2 本機 HTML/JS、Application/Domain 及 SQLite；AI 僅作受控外部 Provider 草稿工具。發行形式為 self-contained `win-x64` 資料夾版，仍需 WebView2 Runtime；公司端可用性 `NOT_VERIFIED`。

非目標：多人協作、雲端同步、公開 HTTP 站點、自動定罪、AI 自動確認法律事實、電子簽章、本地 LLM、語音辨識、向量檢索與獨立 PDF 排版引擎。變更非目標須另走設計決策。

## 4. 主線架構：Module 與 Interface

```mermaid
flowchart TD
  UI["本機 HTML / CSS / JavaScript"] --> DESK["Desktop: WinForms / WebView2"]
  DESK --> APP["Application: CaseApplication / ICaseStore / WebMessageTrustBoundary"]
  APP --> DOM["Domain: Case / Source / Fact / Question / Brief"]
  DESK --> COMP["Composition: CaseHost"]
  COMP --> APP
  COMP --> STORE["Storage: SourceStore / SQLite"]
  COMP --> AI["Ai: AiGateway / Gemini / NVIDIA"]
  AI --> PRIV["Privacy: Pseudonymizer / policy"]
  STORE --> DB[("本機 SQLite / 文件目錄")]
  AI --> EXT["外部模型（受控出站）"]
```

| Module | Repo 路徑（從 repo 根目錄） | Interface 與責任 | 禁止越界 |
| --- | --- | --- | --- |
| `Judicial3.Domain` | `judicial3-product/src/Judicial3.Domain/` | CaseId、來源、人物、事實、證據、問句、條陳及狀態不變量 | 不依賴桌面、資料庫、模型 |
| `Judicial3.Application` | `judicial3-product/src/Judicial3.Application/` | `CaseApplication`、`ICaseStore`、`ICaseStoreFactory`、固定 WebMessage 命令契約 | 不依賴 `Judicial3.Storage` 具體型別 |
| `Judicial3.Storage` | `judicial3-product/src/Judicial3.Storage/` | `SourceStore`：SQLite、版本遷移、跨案約束、STALE、備份；**依賴 Judicial3.Application 的 ICaseStore/ICaseStoreFactory 命名空間契約（csproj ProjectReference）** | 不認識 WebView2／Desktop |
| `Judicial3.Desktop` | `judicial3-product/src/Judicial3.Desktop/` | UI 命令入口，將審核後的 AI 產物透過 Application 入庫 | 不繞過信任邊界、不得直接接 Storage |
| `Judicial3.Composition` | `judicial3-product/src/Judicial3.Composition/` | `CaseHost` 組裝 seam、儲存實作、AI Provider、密鑰 | 不複製領域規則 |
| `Judicial3.Ai` | `judicial3-product/src/Judicial3.Ai/` | `IAiClient` 兩個 adapter、`AiGateway`、輸出與引文驗證 | 不讀寫案件資料庫、不做草稿入庫 |
| `Judicial3.Privacy` | `judicial3-product/src/Judicial3.Privacy/` | 假名化、局部還原上下文、隱私相關模型 | 不將還原對照傳至外部 Provider |

**Deep Module 原則**：穩定的 `ICaseStore`／`IAiClient`／`WebMessageTrustBoundary` 為 seam。測試跨越同一 seam；避免在 UI、命令層和 Storage 各複製一份政策判斷。

## 5. 業務主線（產品目標，不等於全部已實作）

```mermaid
flowchart TD
  A["建立或開啟案件"] --> B["追加來源，revision +1"]
  B --> C["建立人物與來源引用的事實／證據"]
  C --> D{"分析模式"}
  D -->|人工| E["人工分析草稿"]
  D -->|AI且准予出站| F["受控 AI 草稿"]
  E --> G["人工核對與確認"]
  F --> G
  G --> H["問句計畫、詢問、回答、待查缺口"]
  H --> I["條陳草稿、確認、複製純文字"]
  I --> J["移送／正式文書獨立流程"]
  J --> K["版本追溯、備份與重開"]
```

`main` 的確有建案、來源、人物、事實、問句、回答、條陳儲存與備份介面；完整詢問筆錄作業、正式公文範本到實際匯出、法律品質與機關部署驗收未完成。流程細節與異常分支只在 [`process.md`](./process.md) 維護。

## 6. 支線 A：WebView2 命令信任邊界

UI 不視為受信任來源。`WebMessageTrustBoundary` 先檢查固定 origin、protocol version、requestId 去重、大小／深度／欄位集合及命令白名單，再派送命令。重要操作於 Application/Storage 再驗證 caseId、版本與來源。虛擬主機對應本機內容，不設對外 HTTP listener。任何新增命令需同步更新契約與拒絕測試。

## 7. 支線 B：AI 出站與人工責任

**主線 `main`（已查證）**：Desktop 收到 `analysis.generate`／`questions.generate` → 建立 AiGateway → 取密 → Privacy Gateway 假名化及政策判斷 → Provider → 本機還原 → Desktop／Application 入庫草稿；現行 `main` 沒有 `ai.prepare` 的精確預覽與單次同意流程。**不得因有假名化就允許真實案件。**

**本機上傳文件敘述（未獨立驗證）**：`ebc334a` 已有後端授權記帳，但未完成完整預覽 UI。須在本機重新查核才可升級為實證。

**PR #7 候選（可讀程式，但未合併）**：`ai.prepare` 從已保存來源建立去識別化全文與 prompt 預覽 → 人工遮蔽與確認 → 生成命令攜帶一次性 `previewId`、`confirmed`、`reviewedText` → 來源／人物／證據／法源／模型快照再檢查 → Provider → 產物及 `ai_operation` 原子落地；預覽憑證 RAM 持有、10 分鐘有效、一次使用。**2026-11-14 使用者已確認**「機關正式授權以去識別化與使用者逐次確認為放行條件」（`SEC-DEC-20261114-01`）；PR 的 Gemini 預覽/遮蔽仍須驗證是否達到完整去識別化，不能只憑人名假名化放行。機關原件未獨立核對，NVIDIA 亦不得由 Gemini 的既有紀錄自動推定獲授權。

**去識別化候選 Seam（2026-11-14）**：第三方 [`data-deidentification`](https://github.com/dean9703111/data-deidentification) 的固定版核心僅可作**本機偵測／遮蔽 Adapter**，不成為新的 AI 出站入口；不可將原始案件導到其公開網站。擬由 WebView2 載入經審核、隨本機程式封裝的 TypeScript 編譯產物，與既有 Privacy Gateway 配合；**出站決策與核准快照仍由 .NET Desktop/AiGateway 掌控**。使用者必須看見最終 payload 和 prompt 並逐次確認。整合方式及來源 commit 見 [`TECHNICAL_DESIGN.md §6.3`](./TECHNICAL_DESIGN.md)；`PRIV-015`～`PRIV-017` 是規範，**現在還沒有已驗證的實作**。這是第三方候選方案，不能自動視為已採用或已驗收。

**契約 ARCH-003**：AI Gateway 只出站，不觸及 `ICaseStore`／SQLite；案件草稿與稽核的交易責任留 Application/Storage。稽核只保存必需的 hash、時間與允許的中繼資料，不能寫入原文或還原對照。

## 8. 支線 C：失效傳播模型（Cascade Stale）

**不是** `來源 → 分析 → 問句 → 條陳 → AI 操作` 的必然線性傳遞；程式現況是「來源版本變更」直接評估多個相依產物。其他變更（答案、人物、法源）要另設資料依賴與政策。

```mermaid
flowchart TD
  SRC["source_record revision 變更"] --> AD["analysis_draft：Draft/Confirmed → Stale"]
  SRC --> BR["brief：舊 revision 的 Confirmed → Stale"]
  SRC --> Q["question：具舊來源引用的 Draft/Confirmed → Stale"]
  SRC --> OP["ai_operation：落後 Pending → Superseded"]
  SRC -.-> ANS["answer_record：既有回答保留"]
  SRC -.-> DOC["document_version：是否阻交付待定"]
```

已查證程式位置：[`SourceStore.AppendSource`](../judicial3-product/src/Judicial3.Storage/SourceStore.cs)。其餘失效事件及交付阻擋規則統一由 [`DATA_MODEL.md §7`](./DATA_MODEL.md) 的 `INV-*` 矩陣維護；`process.md` 僅引用該資料契約。**不可自動刪除歷史、不可擅自將無來源手動問句全數作廢，亦不可宣稱既交付文件已撤回。**

## 9. 支線 D：文書與資料保存

- **條陳的核定目標流程**：HTML 直接預覽／編輯 → 保存 Draft → 獨立人工確認 → 複製純文字。受理與破獲依槽位管理；不產生條陳 Word。`main` 仍有與目標衝突的舊路徑，本機報告與 PR 候選稱已處理，須合併及驗收後才能稱全系統完成。
- **正式公文書**：獨立以機關確認的範本 → 預覽 → 修改 → 再預覽 → 人工確認 → 匯出。現有 DOCX 技術檢查不代表正式文書功能完成。照片匯出使用的 OpenXML 不能因移除條陳 Word 入口而隨意移除。
- **移送書**：`document.register_transfer` 為外部檔案手動登記介面，不代表完整移送書生成。
- **備份**：`CaseApplication.RestoreBackupToNewDirectory` 要求另一個空資料夾，不覆寫工作中的資料庫；schema 驗證失敗不得留下半成品。多檔跨資源交易要有可恢復方案。

## 10. 架構契約登錄（跨文件引用 ID）

| ID | 不變量 | 檢查面 | 驗證界線 |
| --- | --- | --- | --- |
| `ARCH-001` | UI 只經固定 WebMessage 命令進入 | `WebMessageTrustBoundary`＋ArchitectureTests | `main` 靜態查核 |
| `ARCH-002` | Domain 不依賴外部系統；Application 不依賴 Storage 具體型別 | `ArchitectureTests.cs` | `main` 靜態查核 |
| `ARCH-003` | AI Gateway 不碰案件 DB；草稿入庫由 Desktop/Application 協作 | `AiGateway.cs`＋架構測試 | `main` 靜態查核 |
| `ARCH-004` | 假名化上下文只在本機；真實案件出站要有合規核准與明示同意 | Privacy/Approval/UI 測試 | `main` 未完成完整預覽；PR 候選非正式通過 |
| `ARCH-005` | 來源改變按依賴條件失效，保留不可變歷史 | `SourceStore.AppendSource` | `main` 已實作部分；全矩陣未核准 |
| `ARCH-006` | 草稿與人工確認分離，不得自動以保存代替確認 | 條陳 UI/Brief state | `main` 不符合目標；本機報告／PR 候選稱已修改 |
| `ARCH-007` | 條陳純文字與正式公文書兩條交付流程分離 | UI 命令及文書測試 | 兩分支驗收狀況不同 |
| `ARCH-008` | 備份還原不得覆寫現行庫；未知版本拒絕升級 | RestorePolicy/Migration 測試 | 工具與測試存在，實機未重跑 |
| `ARCH-009` | Schema 版本必須依目標 commit 查證，禁止跨分支假設 | `SourceStore.SchemaVersion`＋遷移測試 | `main=v11`、`PR7=v12` |
| `ARCH-010` | 每個交付狀態必須連至實際 commit／測試／正式核准證據 | [`ACCEPTANCE.md`](./ACCEPTANCE.md)（已建 DRAFT） | 不得以 Issue close 或 CI 綠燈取代機關驗收 |
| `ARCH-011` | 第三方去識別化只作本機候選 Adapter；使用者逐次確認；.NET 保持唯一外傳執行權，禁止另開遠端上傳入口 | `TECHNICAL_DESIGN.md §6.3`、`SECURITY.md PRIV-015～017` | **DESIGNED / NOT IMPLEMENTED**，不能以第三方 README 宣稱安全已驗收 |

## 11. 優先待辦與設計風險

1. **版本整合**：先在使用者電腦確認 `git rev-parse HEAD`、`git status --short`、目錄映射；PR #7 與本機 `ebc334a` 是否互含、衝突仍待確認。禁止直接稱 PR7 為最新本機產品。
2. **外傳政策**：依使用者決策，機關授權範圍內的經去識別化且由使用者逐次確認的副本可放行；**不再把文號完整性當通用程式硬閘**。但主分支缺完整逐次預覽，PR7 去識別化/公司端未驗，當前產品不得作真實案實測。準入詳見 `SECURITY.md`。
3. **業務正確性**：詢問／法律分析／文書未具完整實務驗收，AI 問句引用僅為技術可追溯的部分證據。
4. **版本與狀態**：資料契約 Issue #20、失效矩陣、正式文書來源尚未全部決策。`main` 問句生成在逐題 `LocateQuotes` 後立即 `AddQuestion`，若後題才失敗，可能留下前面已入庫的題目；不能以 Issue #29 關閉或程式註解宣稱「整批原子性」。PR7 候選另有 `AcceptAiQuestionBatch`，須失敗注入驗證。
5. **資訊保護**：上傳文件稱存在未提交 DEBUG stack trace 日誌，須於本機核對是否含個資；本次沒有對本機檔案做任何刪除。
6. **追蹤產物**：清理版控中的 audit/bin/publish 等屬破壞性操作，必須另外核准；本次只編寫文件。

## 12. 查核與變更規則

每次修改此檔：確認 `HEAD`／分支與乾淨程度 → 逐一查 Interface、實作、UI 命令、測試與 Issue 結案留言 → 標記 `MAIN_VERIFIED`／`LOCAL_REPORTED`／`PR7_CANDIDATE` → 必要時執行隔離的建置、遷移、E2E 與人工驗收 → 記錄命令、退出碼、測試報告與 SHA-256。沒有完整可重現證據，不升級到 `VERIFIED` 或 `LOCKED`。

### 原始資料索引

- GitHub 主分支：[`main@fa03b1c`](https://github.com/yungtang20/judicial1/commit/fa03b1c902f4d088d8faef7c778f2d571a693a52)。
- 候選功能：[`Draft PR #7`](https://github.com/yungtang20/judicial1/pull/7)（`fix/matt-privacy-traceability-20261113`）；CI run 43366536595 已核對完成且 success；其 head 是 `b70f289dba7b`。仍需以最新 PR SHA 與實機報告查驗交付。
- 主要尚待決策／驗收：[`Issue #20`](https://github.com/yungtang20/judicial1/issues/20) 案件資料契約、[`Issue #11`](https://github.com/yungtang20/judicial1/issues/11) 實機與政策驗收、[`Issue #34`](https://github.com/yungtang20/judicial1/issues/34) 條陳與清理交付規格。
- 上傳文件：`Architecture(1).md`，為本機狀態報告；**本次無法從使用者 D 槽獨立重跑它所列本機查核**。
