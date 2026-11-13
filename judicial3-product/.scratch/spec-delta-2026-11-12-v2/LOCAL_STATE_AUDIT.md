# 本機現況稽核（LOCAL_STATE_AUDIT）

- 稽核日期：2026-11-12
- 稽核性質：**唯讀**。本輪未修改產品程式、未執行資料庫遷移、未部署、未發布 Issue、未變更任何既有票券狀態。
- 稽核範圍：`D:\工作用\judicial\judicial3-product`（唯一 Git 工作區）。上層 `D:\工作用\judicial` 不是 Git repo，僅含手冊、舊計畫書與暫存文字檔。
- 對應需求：法律分析深化、智慧問句、純文字條陳、正式公文書 DOCX 模板四項增量需求。

---

## 1. 版本基準

| 項目 | 實測值 | 證據 |
|---|---|---|
| Git 工作區 | `D:\工作用\judicial\judicial3-product` | `git rev-parse --show-toplevel` |
| 分支 | `round1-agnes-provider` | `git branch --show-current` |
| HEAD | `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7` | `git rev-parse HEAD` |
| HEAD commit 時間 | 2026-11-12 07:13:45 +0800 | `git show -s --format=%ci HEAD` |
| HEAD 標題 | `Round 9: F-04/F-06/F-08 fixes + schema v8 name history` | `git log -1` |
| 工作樹狀態 | 乾淨（0 筆變更、0 筆未追蹤） | `git status --porcelain` 空輸出 |
| 其他分支／tag／remote | 僅 `master` 與現分支；無 tag；無 remote；單一 worktree | `git branch -a`、`git tag`、`git remote -v`、`git worktree list` |
| .NET SDK | `10.0.403` | `dotnet --version` |
| 目標框架 | .NET 10、WinForms、WebView2、SQLite、Open XML SDK | 專案檔與 `CONTRACTS.md` |

> 本稽核所有結論均以 HEAD `25063b4` 為準。任何早於此 commit 的報告（例如 `.audit/phase4-exit-e2e-20261112/REPORT.md`）只能視為「該時點」證據，不可直接當成 HEAD 的驗收結論。

---

## 2. 權威文件階層（避免平行計畫）

| 文件 | 地位 | 實測狀態 |
|---|---|---|
| `judicial3-product/.scratch/surgical-refactor/PLAN_v8.1.md` | **現行權威開發計畫**，自述取代 v8；v8 原文封存為 `PLAN_v8_ORIGINAL.md` | 存在且可讀 |
| `judicial3-product/CONTRACTS.md` | 領域／資料／AI 契約摘要 | 存在 |
| `judicial3_goal_v1.1/docs/goals/annex/PROCEDURAL_RULES_v1.0.md` | 已核定的程序規則包（含手冊點次引用） | 存在 |
| `D:\工作用\judicial\judicial3_新專案開發計畫書_v8_pstack_CSharp_NET_MVP.md` | **歷史文件**，非現行權威 | 存在於非 Git 上層目錄 |
| `judicial3-product/README.md` | **已漂移** | 仍描述「無 AI／無完整 Gateway」等舊狀態 |

### 2.1 已確認的文件漂移（必須在後續票券修正，不在本輪動手）

README 敘述與 HEAD 程式碼不一致，至少四處：

1. README 稱尚無 AI 功能；程式已有 `analysis.generate`、`questions.generate`（`src/Judicial3.Desktop/Program.cs:154-155`）。
2. README 稱尚無 Gateway；程式已有 Privacy Gateway／G0 相關設定與 `settings.set`（`Program.cs:329-337`、`SettingKeys`）。
3. README 未提條陳與 Word 匯出；程式已有 `brief.add`、`brief.review`、`document.export`（`Program.cs:138-141`）。
4. README 未提 schema v8 名稱歷史；HEAD 標題明載 `schema v8 name history`。

> 結論：**不得**以 README 作為驗收依據；驗收依據為 PLAN v8.1 ＋ CONTRACTS ＋ 本稽核所列程式落點。

---

## 3. 現況架構與程式落點

### 3.1 分層

- `Judicial3.Domain`：案件、當事人、事實、問句、回答、條陳、文件版本、來源引用、AI 契約。
- `Judicial3.Storage`：SQLite schema v8、來源 append-only、STALE 判定、條陳／文件版本、備份還原。
- `Judicial3.Ai`：Gemini／NVIDIA 用戶端、結構化輸出契約、Privacy Gateway。
- `Judicial3.Desktop`：WinForms ＋ WebView2 外殼；`Program.cs` 為命令匯流排；`ui/index.html`＋`ui/app.js` 為前端。
- `Judicial3.UiHarness`：E2E 驅動 harness（`--phase3-e2e`、`--phase4-e2e`）。

### 3.2 命令匯流排（`Program.cs`）

已存在且可用的命令（節錄，含行號）：

| 領域 | 命令 | 行號 |
|---|---|---|
| 案件 | 建案／列表／詳情／更名 | `Program.cs:120-137` 區段 |
| 來源 | `source.add`、來源列表、STALE | `Program.cs` 來源區段 |
| AI | `analysis.generate` | `154` |
| AI | `questions.generate` | `155` |
| 當事人 | `participant.add` 等 | `126-130` 區段 |
| 事實 | `fact.add` 等 | `131-133` 區段 |
| 問句 | `question.add` | `128`、`751` |
| 回答 | `answer.record` | `804` |
| 條陳 | `brief.add` | `138`、`831` |
| 條陳 | `brief.review` | `859` |
| 文件 | `document.export` | `141`、`883` |
| 文件 | `document.register_transfer` | `146` |
| 設定 | `settings.get/set` | `329` 起 |
| 備份 | 備份／還原 | `925` 起 |

### 3.3 案件階段（CaseStage）

- 階段不是獨立欄位，而是**由檔名關鍵字推導**：
  - `StageCode`：`Program.cs:303-306`
  - 比對槽位：`MatchSlot`：`Program.cs:300-301`
  - 判定順序：`Transferred` → `Solved` → `Accepted` → `Created`
  - 依據檔名關鍵字：`受理資料`、`查獲資料`、`移送書`
- 影響：純文字條陳即使人工確認，也**不會**改變階段。此語意為本次增量需求之 `PENDING` 決策（見 `SPEC_DELTA.md` §6）。

### 3.4 當事人角色

`ParticipantRole` 目前只有四值：`Victim, Suspect, Witness, Other`（`src/Judicial3.Domain/CaseContent.cs:31`）。

需求要求區分：被害人／告訴人／證人／關係人／犯罪嫌疑人。目前 `Victim` 無法區分被害人與告訴人，`Other` 亦不足以表達「關係人」。此為 schema 與 UI 雙重缺口。

### 3.5 問句

- 手動新增：`AddQuestion`（`Program.cs:751-777`）。
- AI 批次產生：`GenerateQuestionsAsync`（`Program.cs:1150` 起）。
- 限制：一次 1～12 題（`Program.cs:1235`）；`purpose` 限於 `釐清事實|矛盾|反證|證據取得`；來源引用為案情文字片段，**不是法源引用**。
- 缺口：
  - 無「受理詢問項目」清單驅動。
  - 無角色專屬必問項（被害人／告訴人／證人／關係人／犯罪嫌疑人）。
  - 無「追問建議」與矛盾後續題。
  - 來源修訂後，已產生問句**不會**轉 `STALE`。
  - 無「不得預設有罪」的逐題檢核紀錄（prompt 有中立條款，但無結構化欄位可驗）。

### 3.6 回答

- `AnswerRecord` 僅有 `Id, CaseId, QuestionId, Text, RecordedAt`（`CaseContent.cs:41`），**無版本、無更正、無撤回**。
- `RecordAnswer` 僅允許 `Confirmed` 問句（`CaseContent.cs:105-115`）。
- DB 觸發器使 `answer_record` 為 append-only，無 update/delete。
- 結論：需求所述「修改回答」必須以**追加更正版（correction/version）**實作，不可原地改寫；此與 append-only 不衝突。

### 3.7 條陳（Brief）現況

- 模型：`Brief(BriefId, CaseId, DocumentSlot, Sections, DraftState, SourceRevision)`（`src/Judicial3.Domain/BriefAndDocument.cs:21`）。
- 版本：`DocumentVersion(..., Sha256, Bytes, StoredAt, IsActive, VersionNumber)`（同檔 `29`）。
- UI 流程（`ui/app.js`）：
  - 預覽區 `#brief-preview`，可 `contenteditable` 編輯（`app.js:453-475`、`1035-1067`）。
  - 儲存：`brief.add` → 立刻 `brief.review(approve:true)`（`app.js:1052-1058`），即**存檔即確認**，沒有「草稿」與「已確認」的雙態。
  - 複製：`#btn-copy-brief-output` 複製 `#brief-output`（已確認條陳，`app.js:1143-1144`）；`#btn-copy-brief` 於案件資料頁**無監聽器**。
- Word 匯出：`document.export` 以 Open XML SDK **重新組版**（`Program.cs:883-919`），不是套用匯入模板。
- 缺口：
  - 無純文字專用流程（標題／段落順序／間距／換行的可編輯純文字模型）。
  - 「目前編輯／已存草稿／已確認／已複製」四態未區分。
  - 複製成功沒有與「已確認版本」比對的紀錄。
  - 無「一鍵複製純文字」且保證不含 HTML／Markdown／系統訊息。

### 3.8 正式公文書現況

- **不存在**模板匯入、欄位對應、保護區塊、SHA-256 模板登錄、DOCX 下載之管線。
- 既有 `document.export` 是「由條陳內容產生 DOCX」，與「套用既有公文模板填空」是不同能力。
- 結論：正式公文書為**全新垂直切片**，不可宣稱已部分完成。

### 3.9 資料庫 schema

- 現行 `SCHEMA_VERSION = 8`（`src/Judicial3.Storage/SourceStore.cs`）。
- 遷移鏈：v2 → v8，含備份與 append-only 觸發器。
- 若要新增：角色列舉擴充、回答更正版、法源版本、模板登錄表，需 **v9**，並採 expand–migrate–contract。本輪**不執行**遷移。

---

## 4. 既有能力清單（可否直接重用）

| 能力 | 狀態 | 可重用性 |
|---|---|---|
| CaseId 穩定、跨更名不變 | 已有 | 直接重用 |
| 來源 append-only＋修訂偵測 | 已有 | 直接重用（問句／分析／條陳 STALE 掛此） |
| 人工確認閘門（`DraftState`） | 已有 | 直接重用 |
| 備份／還原 | 已有 | 需納入新表 |
| Privacy Gateway／G0／ApprovalBaseline | 已有骨架 | 不得繞過；AI 呼叫需沿用 |
| AI 結構化輸出契約 | 已有（JSON Schema 驗證） | 需擴充元素級欄位 |
| 文件版本＋SHA-256 | 已有 | 可重用於正式文書下載 |
| 槽位（Acceptance/Solved/Transfer） | 已有 | 可重用；但正式文書需新槽位語意或獨立分類 |
| 條陳內容編輯器 | 已有（contenteditable） | 可重用 UI 概念，但需改為純文字模型 |

---

## 5. 測試與品質狀態

- 本輪實跑：`dotnet test Judicial3.sln -c Debug --nologo -v minimal`
- 結果：**190 passed / 0 failed**（Privacy 6、Domain 16、Ai 21、TemplateCheck 6、Storage 136、Architecture 5）。
- 測試識別碼基線：`TEST_BASELINE_HEAD.txt`（190 個唯一 ID，SHA-256 `7333CB78…C0502B`）。以 `--list-tests` 取得。
- 已知警告（非阻斷）：`CS8600`（可為 null 的參考型別）、`MSB3277`（套件版本衝突）。
- 測試涵蓋：schema 遷移、append-only、STALE、條陳確認閘門、文件版本、Privacy Gateway 負向案例、架構分層。
- **未涵蓋**：本增量需求之四項功能（法律分析元素級、問句批次計畫、純文字條陳四態、正式文書模板）。
- **重要限制**：190 全綠只證明「目前這 190 個測試」通過，不能證明測試未被刪除、略過或放寬；相容性判定必須以 ID 逐項比對，不得以總數代替（見 `REGRESSION_AND_GATE_IMPACT.md §2`）。

---

## 6. 票券庫存與 J3 編號落差

### 6.1 實際存在的本機票券

| 目錄 | 票券 |
|---|---|
| `.scratch/surgical-refactor/issues/` | `01`～`10` |
| `.scratch/round8-b0-phase4/issues/` | `01`～`07` |

### 6.2 不存在的票券

- 需求指示要比對 **J3-008～J3-035**，但全 repo（`grep` 於 `D:\工作用\judicial`）**找不到任何 `J3-` 字樣**。
- 全檔案系統搜尋 `D:\工作用` 曾逾時，不足以證明外部存在；但**在本專案可及範圍內確認不存在**。
- 因此本輪**不建立** J3 對照表，改以「實際票券檔名＋程式落點」作為比對基準；並在 `TICKET_DELTA_MATRIX.md` 明確標示此落差，避免虛構對應。

### 6.3 既有票券中與本增量需求相關者

| 票券 | 關聯 | 現況 |
|---|---|---|
| `surgical-refactor/09-legal-source-snapshot.md` | 法源快照 manifest | `ready-for-agent`；資產已建但產品未消費 |
| `round8-b0-phase4/03-ai-available-e2e.md` | AI 可用性 E2E | 與 AI 呼叫閘門相關 |
| `round8-b0-phase4/05-answer-gate-confirmed-only.md` | 回答閘門 | 已完成，構成本輪基線 |
| `round8-b0-phase4/07-phase4-exit-e2e.md` | Phase 4 退出 | `gap-found`；見 §7 |

---

## 7. 法源資產現況

| 資產 | 路徑 | 狀態 |
|---|---|---|
| 115 年手冊 PDF | `D:\工作用\judicial\1150602-...pdf` | 存在；SHA-256 `D94A126E…AF658` |
| 115 手冊文字抽取 | `D:\工作用\judicial\.scratch\manual-1150602.txt` | UTF-8；第 119 點在第 706 行、第 120 點在第 709 行 |
| 113 函（網路轉錄） | `D:\工作用\judicial\.scratch\police-order-page.txt` | 存在；含 5 項受理詢問項目 |
| 113 函**官方原件** | — | **不存在 → `SOURCE_MISSING`** |
| 法源 manifest | `judicial3-product/evaluation/legal-sources/manifest.json`＋`raw/` | 存在；Round 7 票 09 建立；**產品程式未引用** |
| 黃金案例 | `evaluation/round0/GOLD_CASES_v1.0.json` | 已含 `requiredElements`、`factGaps`、`evidenceLinks`、`prohibitedAssumptions`、角色別問句目的、法條來源 |

> 重要限制：113 函僅有二手轉錄，**不得**當成已驗證官方原文。任何引用必須標 `SOURCE_MISSING`／`LEGAL_SOURCE_UNVERIFIED`。舊函釋點次不得被靜默改號為 115 手冊點次。

---

## 8. 既有驗收／閘門現況

- `.audit/phase4-exit-e2e-20261112/REPORT.md`：30 步（24 PASS／2 NOT_RUNNABLE／4 GAP），結論 GAP。其阻斷項 F-01（破獲條陳無法匯出）、F-02（`ActivateDocumentVersion` 清掉跨槽位 active）、F-03（舊條陳／舊問句不轉 STALE）。
- **程式碼檢查顯示 HEAD 已含修復**：
  - 槽位感知匯出（`ExportBrief` 以 `briefId` 查找，`Program.cs:883-918`）。
  - 每槽位獨立啟用（`ActivateDocumentVersion` 呼叫點 `541`、`917`、`1019`）。
  - 來源修訂觸發條陳 STALE（Storage 層來源修訂與 `Brief` 的 `SourceRevision` 比對）。
- **但 HEAD 尚未重跑 phase4 E2E**，因此 F-01～F-03 在 HEAD 的實際通過狀態為 `NOT VERIFIED`（不可回填為 PASS）。
- 其他仍未驗證：
  - 真實 Gemini／G0 出站 E2E（無 Key）→ `NOT VERIFIED`。
  - 公司端 L0 手動項目、ApprovalBaseline 文號與條件 → 依 PLAN v8.1 仍 `PENDING`。
  - 忠實 DOCX 預覽渲染保真度 → 公司環境未建立 → `BLOCKED`／`NOT VERIFIED`。

---

## 9. 證據索引（本稽核引用）

| 主題 | 路徑 |
|---|---|
| 權威計畫 | `.scratch/surgical-refactor/PLAN_v8.1.md` |
| 契約 | `CONTRACTS.md` |
| 程式命令匯流排 | `src/Judicial3.Desktop/Program.cs` |
| 前端流程 | `src/Judicial3.Desktop/ui/app.js`、`ui/index.html` |
| 領域模型 | `src/Judicial3.Domain/CaseContent.cs`、`BriefAndDocument.cs`、`SourceReference.cs`、`AiContracts.cs` |
| 儲存 | `src/Judicial3.Storage/SourceStore.cs`、`BriefStore.cs` |
| 黃金案例 | `evaluation/round0/GOLD_CASES_v1.0.json` |
| 法源 manifest | `evaluation/legal-sources/manifest.json` |
| 程序規則 | `judicial3_goal_v1.1/docs/goals/annex/PROCEDURAL_RULES_v1.0.md` |
| Phase 4 報告 | `.audit/phase4-exit-e2e-20261112/REPORT.md` |

---

## 10. 稽核結論（一段話）

HEAD 是一個可建置、190 測試全綠、領域边界清楚的 .NET 10 桌面產品；案件／來源／人工確認／版本／備份／Privacy Gateway 基線穩固，足以承載四項增量需求。但四項需求目前**全部只有部分或零實作**：法律分析停在「罪名／理由字串」，問句停在「通用中立題」，條陳停在「存檔即確認的 Word 前置稿」，正式公文書則是全新能力。法源資產已存在卻未接線，113 函官方原件缺失，DOCX 忠實預覽在公司環境未證實。J3-008～035 在本機不存在，必須以實際票券與程式落點比對，不得虛構對照。
