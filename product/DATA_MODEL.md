---
doc_id: DATA-001
title: judicial3 案件管理系統資料模型與失效傳播契約
status: DRAFT
version: 1.4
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
candidate_pr_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED

verification_scope: GitHub main/PR7 原始碼靜態核對；未開啟本機資料庫、未執行遷移或測試
ssot_references:
  - ./ACCEPTANCE.md
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.cs
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.Inquiry.cs
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.LegalSources.cs
  - ../judicial3-product/src/Judicial3.Storage/ContentStore.cs
  - ../judicial3-product/src/Judicial3.Storage/BriefStore.cs
  - ../judicial3-product/src/Judicial3.Domain/SourceReference.cs
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
---

# judicial3 — DATA_MODEL.md

> **文件用途**：定義「已存在的資料結構／不變量」、「目標業務關聯」與失效傳播的唯一權威矩陣。此處的 **IMPLEMENTED** 僅表示指定 Git 版本內存在程式碼，**不表示已執行測試或取得業務驗收**。產品目前僅限**虛構案件資料**；不得以此文件授權真實案件處理或外部 AI 傳輸。
>
> **版本隔離**：`MAIN_VERIFIED`＝`main@fa03b1c` 的程式靜態查核；`LOCAL_REPORTED`＝使用者提供文件所述 `ebc334a`，本環境無法獨立驗證；`PR7_CANDIDATE`＝未合併 Draft PR #7 `b70f289` 的候選程式。不得將三者混合宣稱為已發布的同一 schema。

## 1. 唯一事實來源與範圍

- 本文件是**資料實體、關聯、狀態失效及 Invalidation Matrix** 的後續維護入口。`process.md §9` 是本文件形成前的**過渡工作版**，其流程敘述可保留，但後續修訂應改連結本文 §7，而不是維護第二套矩陣。
- 現行 SQLite DDL、`CHECK`、`FOREIGN KEY`、`TRIGGER`、索引和遷移行為，以 `judicial3-product/src/Judicial3.Storage/` 原始碼為準；領域值物件與驗證語意以 `Judicial3.Domain` 和相關測試為準。
- 案件作業順序參閱 [`process.md`](./process.md)；技術選型、編譯與套件版本參閱 [`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md)；模組相依與信任邊界參閱 [`Architecture.md`](./Architecture.md)。
- `source_record`（案件原始陳述）與 `legal_source`（法律規範來源）是**兩種不同資料**。不得都簡寫為 `source` 而不註明上下文。
- 下述 `DRAFT`、`Confirmed`、`Stale` 屬**資料狀態**；`DRAFT` 文件或 `IMPLEMENTED` 工程狀態是另一維度，不能混用。

## 2. 版本與遷移基準

| 基線 | SQLite `PRAGMA user_version`／程式常數 | 已查到的事實 | 尚不能推論 |
| --- | --- | --- | --- |
| `MAIN_VERIFIED` | **v11**：`SourceStore.SchemaVersion = 11` | 23 個主要 `CREATE TABLE` 定義分布於五個 Storage 檔案；v10 已有 `ai_operation`、法源登錄；v11 新增詢問與待查結構 | 完整詢問筆錄可交付、所有資料操作都經 GUI、公司端遷移通過 |
| `LOCAL_REPORTED` | 上傳架構文件稱 **v11** | `ebc334a` 及未提交工作樹僅有使用者文件記載 | 此本機 HEAD 及其 migration／資料實際內容已獨立驗證 |
| `PR7_CANDIDATE` | **v12** | `ai_operation` 加 `output_sha256` 欄位與保護 trigger；新增 `Migrate11To12`，候選路徑將生成產物與操作完成置於單一交易 | v12 已進入 `main`、正式資料庫可安全升級、GUI／機關環境驗收完成 |

**遷移規則（DATA-MIG-001）**：只允許對識別、版本及結構均相容的資料庫逐版遷移；遷移前備份，異常或半套 schema 應拒絕而非猜測補建。`main` v11 與 PR7 v12 的行為要分支測試；禁止把 PR7 `output_sha256` 當成 main 既有欄位。

**資料目錄（DATA-MIG-002）**：開發預設 `%LOCALAPPDATA%\Judicial3-Development`；`JUDICIAL3_DEV_DATA_DIRECTORY` 可指定獨立虛構資料目錄。任何查核工具不得直接修改正式案件資料。本文件所列 SQL 只作唯讀檢視。

## 3. 主線資料模型（As-Is，main v11）

```mermaid
flowchart LR
  Case["case_record\nCaseId + revision"] --> Src["source_record\nappend-only 原始陳述"]
  Case --> People["participant\n人物 + aliases"]
  Case --> Fact["fact\nconfidence"]
  Src --> FS["fact_source\n來源片段"]
  Fact --> FS
  Case --> Analysis["analysis_draft\nsource_revision + state"]
  Case --> Question["question\nreview + origin"]
  People --> Question
  Src --> QS["question_source\n來源片段"]
  Question --> QS
  Question --> Answer["answer_record\n只追加"]
  Case --> Brief["brief\nslot + state"]
  Brief --> BS["brief_section"]
  BS --> BSS["brief_section_source"]
  Src --> BSS
  Case --> DV["document_version\n版本 + hash + is_active"]
  Case --> Op["ai_operation\nPending/Completed 等"]
```

> **圖例警告**：箭頭代表概念上的關聯／依賴，**不保證每一條都是 SQLite 直接 FOREIGN KEY**。例如 `fact_source.source_id`、`question_source.source_id` 的 DDL 並非直接 `REFERENCES source_record`；實際約束由 trigger 與應用層來源座標檢查共同落實。正式物理 ERD 需以 `PRAGMA foreign_key_list` 再驗證。

### 3.1 案件、來源與名稱

| 實體（物理表） | 主鍵／核心欄位 | 約束與生命週期 | 主要關聯 |
| --- | --- | --- | --- |
| `case_record` | `id`, `initial_name`, `revision` | `id` 不可更動；`revision` 預設 0，追加來源以帶 `expectedRevision` 的比較更新遞增 | 一案多來源、人物、事實、問句、條陳與 AI 操作 |
| `source_record` | `id`, `case_id`, `revision`, `content`, `recorded_at` | `UNIQUE(case_id, revision)`；內容 append-only，不能原地覆寫或刪除 | 同案各筆來源持有不同修訂版；引用以 `SourceId+Revision+Start+Length` 定位 |
| `case_name_history` | `id`, `case_id`, `name`, `recorded_at` | 更名歷史只追加，保留舊名稱 | 一案多更名紀錄 |

**DATA-CASE-001**：`CaseId` 是案件不可變識別，不等於使用者可編輯的案名；不能用案名關聯兩張資料表。

**DATA-SRC-001**：`AppendSource(caseId, expectedRevision, text)` 必須在同一交易內校驗版號、追加來源及執行已實作的失效更新；版號衝突應拒寫，使用者需重新讀取案件。

### 3.2 人物、事實、證據索引與來源引用

| 實體 | 核心欄位 | 實際語意／注意事項 |
| --- | --- | --- |
| `participant` | `id`, `case_id`, `name`, `role`, `aliases` | `role` 允許 `Victim/Suspect/Witness/Other`；姓名**不是**唯一鍵。同名不同人須使用不同 `ParticipantId`。`aliases` 為儲存欄位。 |
| `fact` | `id`, `case_id`, `content`, `confidence` | `confidence` 允許 `Asserted/Corroborated/Disputed/Unknown`，不是法院證據力判斷。事實內容 append-only。 |
| `fact_source` | 複合鍵 `fact_id,source_id,revision,start,length` | 一項事實可綁多個來源片段；來源與事實同案性由 trigger／應用層查核。 |
| `SourceReference`（領域值物件，非表） | `SourceId`, `Revision`, `Start`, `Length` | 必須在原始來源精確擷取；`Start/Length` 是 .NET 字串索引語意，禁止截斷 UTF-16 surrogate pair。 |

**DATA-REF-001**：來源引用要驗證 **來源 ID、revision、字元起點、長度與實際原文**，不可只提供「引用某案件」或全文片段假冒精確引文。`SourceReference.ExtractFrom` 會檢查邊界及代理項組合。

**DATA-EVD-001（現況與缺口）**：v11 有 `fact`／`fact_source`、`pending_check`，但**沒有獨立、已查到的通用 `evidence` 物理表**可直接宣稱支援證物保管鏈、電子證據來源、扣押或鑑識生命週期。完整「證物—事實—要件—問句」模型屬 [Issue #20](https://github.com/yungtang20/judicial1/issues/20) 待決；禁止將 `evidence_digest` 誤解為證物資料表已建成。

### 3.3 分析、問句、回答

| 實體 | 核心欄位 | 當前模型 |
| --- | --- | --- |
| `analysis_draft` | `id`, `case_id`, `source_revision`, `content`, `state` | 分析可人工審閱；狀態 `Draft/Confirmed/Rejected/Stale`。目前不是結構化「罪名—各構成要件」實體表。 |
| `question` | `id`, `case_id`, `participant_id`, `content`, `purpose`, `review` | `review` 為上述四態；v11 加 `origin`（`Manual/Ai/Legacy`）、可為 NULL 的 `source_revision` 與 `inquiry_session_id`。舊問句的 `Legacy` 不得反向猜為人工或 AI。 |
| `question_source` | `question_id`, `source_id`, `revision`, `start`, `length` | 多來源片段定位；無來源連結之手動問句在現有來源追加規則下不會自動轉 Stale。 |
| `answer_record` | `id`, `case_id`, `question_id`, `content`, `recorded_at` | 回答只追加；應用層要求目標問句曾經人工確認。回答不應被新來源覆寫。 |

**DATA-QUESTION-001**：生成問句必須保留對象 `ParticipantId`、調查目的、逐字依據和審核狀態。`main` 的逐題 `AddQuestion` 並非全批原子；若後一題定位失敗，前幾題有部分入庫風險。PR7 `AcceptAiQuestionBatch` 是候選改善，未併入 `main`。

**DATA-ANALYSIS-001**：AI 回傳的犯罪候選、要件、缺口在 v11 仍主要體現在分析草稿內容中，不得推論已具有獨立 `offense`、`element`、`element_evidence` 等表。新增這些物理表需先由 #19/#20/#21 決定資料契約，再經 migration、回歸測試與人工核定。

### 3.4 條陳、文件與案名階段

| 實體 | 核心欄位 | 約束／注意事項 |
| --- | --- | --- |
| `brief` | `id`, `case_id`, `slot`, `source_revision`, `state`, `created_at` | `slot`：`Acceptance/Solved/Transfer`；狀態 `Draft/Confirmed/Rejected/Stale`。 |
| `brief_section` | `brief_id`, `position`, `heading`, `content` | 以複合鍵保存段落順序與文字內容；段落內容不可無痕覆寫。 |
| `brief_section_source` | `brief_id`, `position`, `source_id`, `revision`, `start`, `length` | 可將每段綁定來源片段；不代表目前每段都已成功實際綁定法源或證據。 |
| `document_version` | `id`, `case_id`, `slot`, `version_number`, `file_name`, `sha256`, `bytes`, `stored_at`, `is_active` | `UNIQUE(case_id,slot,version_number)`；部分唯一索引確保每案每槽最多一個 `is_active=1`；版本內容不可改寫或刪除。 |

**DATA-DOC-001**：`brief`（條陳文字）與 `document_version`（已登記文件版本）是兩類資料。條陳交付目標是純文字；不得把歷史 Word 版本表刪除，也不得因移除條陳 Word CTA 而破壞移送書外部文件登記。

**DATA-DOC-002**：`document_version.is_active` 是可變的版本指標，並非「已確認內容永不變動」；當來源更新時，既有文件版本不會由 `AppendSource` 自動撤回。當前版本是否可再交付，必須由獨立交付規則檢查，不可把 `is_active=1` 當成內容仍有效。

## 4. 支線資料模型（As-Is，main v11）

### 4.1 詢問、程序角色及待查事項

| 實體 | 主要用途 | 關鍵欄位／邊界 |
| --- | --- | --- |
| `participant_role_assignment` | 保留同一人在不同時間、程序中的身分指派 | `participant_id`, `role_code`, `effective_from/to`, `basis_kind/ref`, `supersedes_id`；須與案件及人物一致。 |
| `inquiry_session` | 詢問／訊問／陳述場次 | `participant_id`, `role_assignment_id`, `procedure_kind`, `source_revision`, `status=Open/Closed`、權利告知欄位；`notice_recorded_by='__ai__'` 的寫入由 trigger 阻擋。 |
| `question_plan_item` | 批次問句計畫 | `question_id`, `batch_no`, `target_role`, `purpose`, `source_ref`, 可選 `pending_check_id`。 |
| `pending_check` | 待查缺口與來源處理狀態 | `origin_kind`：`CaseFact/ElementGap/ReceptionItem/ManualRule`；`legal_source_status` 可空或採法源狀態集合。 |
| `pending_check_coverage` | 問句對待查項目的覆蓋 | `pending_check_id`, `question_id`, `answered`, `sufficient`, `recorded_at`；覆蓋紀錄不可刪除。 |

上述是 **schema 與部分 Storage 方法已存在**，不代表正式詢問筆錄、程序告知或證據保全的 GUI 與法規驗收已完成。

**DATA-ROLE-001**：基本 `participant.role` 與可追溯的 `participant_role_assignment` 是不同層次；不能因人物基本角色曾標為 Witness，就假設其在所有詢問場次都只能是 Witness。

### 4.2 法源、核驗事件與適用版本

| 實體 | 核心欄位 | 語意 |
| --- | --- | --- |
| `legal_source` | `source_id`, `name`, `version`, `effective_date`, `sha256`, `retrieved_at`, `transcript_source`, `source_status`, `superseded_by` | 法源登錄與驗證狀態；`Verified` 不等於法條在任一犯罪時間點都適用。 |
| `legal_source_verification` | `verification_id`, `source_id`, `sha256`, `source_version`, `verified_at/by`, `verification_method`, `approval_ref`, `evidence_ref` | 法源核對事件；資料只追加；可供追溯核對者與依據。 |

`legal_source.source_status` 允許 `SourceMissing/UnverifiedTranscript/RetrievedUnreviewed/Verified/Superseded`。狀態轉移依 `legal_source_status_transition` 與相關 trigger；**不應**把僅「已下載」直接寫成 `Verified`。某筆法源被替代不代表舊案件的歷史引用可刪除。

**DATA-LAW-001**：法律分析需在正式目標模型中具備「法源 ID + 版本 + 生效日／適用時點 + 審核狀態」的鏈結；目前不能主張已存在完整從 `analysis_draft` 到 `legal_source` 的強制外鍵。此部分須待 #19/#20 決策。

### 4.3 AI 操作、稽核與快照

| 版本 | 資料結構 | 交易與外傳意義 |
| --- | --- | --- |
| `MAIN_VERIFIED` **v10/v11** | `ai_operation(operation_id, case_id, source_revision, answer_state_digest, evidence_digest, legal_source_digest, input_digest, input_snapshot, kind, rule_version, model_version, request_hash, status, created_at, completed_at, discarded_reason, accepted_artifact_kind, accepted_artifact_id)` | `Pending/Completed/Discarded/Superseded`；完成需填接受產物；原始輸入欄位不可隨意改寫。Desktop 生成全鏈記帳尚不完整。 |
| `PR7_CANDIDATE` **v12** | 上述再加 `output_sha256 TEXT`（64 字元或 NULL） | 候選 `AcceptAiAnalysis`、`AcceptAiQuestionBatch` 將 AI 產物與 operation 完成／輸出 hash 放在單一 SQLite transaction；仍待正式合併與本機／公司驗收。 |

**DATA-AI-001**：`input_digest`、`request_hash`、`output_sha256`、`mappingSha256` 不得被當成同一個摘要。需記明產生對象、字元編碼、正規化與資料快照範圍，才能重算比對；未能重算者標 `NOT_VERIFIED`。

**DATA-AI-002**：`accepted_artifact_id` 為文字記錄，不是已查證的跨產物資料庫強 FK。不得僅憑 `status='Completed'` 推論該產物在所有條件下仍是可交付的最新版本。

**DATA-AI-003**：一次性預覽 Token 是 PR7 Desktop 候選流程的**短期記憶體狀態**，不應新增一個持久化「明文預覽」資料表；稽核存最低限度的時間、摘要、供應商、核准依據和結果，不保存完整真實案件 payload。機關授權範圍依使用者已確認的產品決策辦理，正式文件原件尚未獨立核驗；使用者確認不能取代去識別化、供應商／用途邊界和 G0 產品安全驗收。

## 5. 資料關聯與強制約束對照

| 關聯／不變量 | 實作層 | 已確認強度／缺口 |
| --- | --- | --- |
| `case_record → source_record` | `source_record.case_id` FK + 唯一 revision + `AppendSource` 交易 | **MAIN 程式有約束**；未重跑真實 SQLite |
| `case_record → participant/fact/question/answer/brief` | 個別 `case_id` FK + 部分同案 trigger／方法 | **MAIN 程式有約束**；擴展新外鍵時仍需測試跨案情境 |
| `fact ↔ source_record` | `fact_source` 複合鍵、同案 trigger、`VerifySourceQuote` | 不是所有欄位都有直接物理 FK，須維持雙層檢查 |
| `question → participant` | `participant_id` FK、`question_same_case_participant` | 不得跨案件指定受詢問人 |
| `question ↔ source_record` | `question_source`、同案 trigger、來源座標驗證 | 同案與字元範圍需在寫入前後驗證；AI 整批提交 main 尚有缺口 |
| `answer_record → question` | `question_id` FK、`answer_same_case`、人工確認檢查 | 回答 append-only；不因新來源自動刪除 |
| `inquiry_session → participant/role_assignment` | FKs + 場次同人 trigger | DB 結構存在；完整程序工作流待驗收 |
| `brief → brief_section → brief_section_source` | 複合 FK、不可變內容 trigger | 條陳版本、來源段落資料有分層 |
| `document_version` 同槽唯一 active | `document_version_one_active` partial unique index | 只保證最多一份 active，不保證法律有效或已確認 |
| `ai_operation → 接受的分析/問句` | operation 文字引用、Application/Storage 動作 | main 未形成完整原子入庫；PR7 候選加強 |
| `analysis_draft ↔ 犯罪構成要件 ↔ 證物` | 未查到完整物理關聯 | **待 #19/#20/#21 設計**；不可臆造資料表 |

## 6. 狀態機：禁止把工程狀態混入案件資料

| 對象 | 狀態 | 已查到的轉移／限制 |
| --- | --- | --- |
| `analysis_draft.state` | `Draft/Confirmed/Rejected/Stale` | 審閱由 Draft 決定；新來源使本案 Draft、Confirmed → Stale。 |
| `question.review` | 同四態 | v9 起允許 Confirmed → Stale；來源連結落後的 Draft/Confirmed 會失效；Stale 不得直接回 Confirmed。 |
| `brief.state` | 同四態 | `Draft → Confirmed/Rejected/Stale`；`Confirmed → Stale`；Stale 不能原地改為 Confirmed。 |
| `ai_operation.status` | `Pending/Completed/Discarded/Superseded` | 初始 Pending；完成／丟棄／因來源過期終止後不能再次完成；需要指定接受產物或丟棄理由。 |
| `inquiry_session.status` | `Open/Closed` | Schema 有場次狀態；完整關閉程序與權限驗收仍需 E2E。 |
| `legal_source.source_status` | 見 §4.2 | Verified 需核驗事件，變更受 trigger 約束；不是條陳的 Confirmed。 |
| `document_version.is_active` | 0/1 | 每案每槽最多一個 active；與 DraftState 不同。 |

## 7. Invalidation Matrix — 唯一權威工作矩陣

本節維護「上游事件 → 依賴條件 → 受影響資料 → 狀態／阻擋 → 歷史處理 → 待補驗收」的資料契約。**As-Is 僅限指定分支已存在的原始碼**；To-Be 不得用於判定已實作。工程實際是否 PASS 需另見 [`ACCEPTANCE.md`](./ACCEPTANCE.md)（DRAFT、未實測）。

> **2026-12-08 工程候選補充**：`agent/release-audit-20261208` 的 SQLite **v20** 新增 `evidence_event`、`evidence_impact`、`evidence_question_impact`。事件、影響與關聯問句 STALE 在同一交易追加或更新；歷史分析與回答不刪除。`evidence_event` 保存證據識別碼、事件種類、明確要件關聯、備註及未評估 run；`evidence_impact` 保存 run、要件、候選與原因；`evidence_question_impact` 保存實際轉為 STALE 的問句。只對可還原 `FraudDebtDraft` 的離線研究 run 計算局部影響，其他格式列入未評估。這是工程候選，不改寫下列舊 main／PR7 基線，也不代表法律或正式勤務核准。詳見 ADR-0012。

| ID／上游事件 | 觸發條件 | 影響對象及變化 | UI／交付限制 | 歷史與驗證 | 版本級別 |
| --- | --- | --- | --- | --- | --- |
| INV-001 新增原始來源 | `AppendSource` 比對成功，case revision +1 | **本案全部** `analysis_draft.state IN (Draft,Confirmed) → Stale` | 既有分析不得再顯示為最新已確認 | 原分析保留；驗證 `SourceStore.AppendSource` + regression | **As-Is MAIN** |
| INV-002 同上 | `brief.source_revision < case.revision` 且 `brief.state=Confirmed` | `brief.state → Stale` | 不應以過時確認狀態繼續交付；具體複製／匯出阻擋需獨立 UI 驗證 | 不刪舊條陳；比對同槽版本 | **As-Is MAIN（資料變化）；交付閘待驗** |
| INV-003 同上 | `question.review IN (Draft,Confirmed)` 且**存在舊版 `question_source`** | `question.review → Stale` | UI 顯示失效；已回答問句需保留可追溯 | 無來源連結的手動問句**不會**由這段 SQL 自動失效 | **As-Is MAIN** |
| INV-004 同上 | `ai_operation.status=Pending` 且 `source_revision < current revision` | `ai_operation.status → Superseded`，reason=`Source advanced` | 晚到生成不能當成最新結果；`Complete` 應被拒 | 稽核與原因保留 | **As-Is MAIN** |
| INV-005 同上 | 既有回答／事實／來源片段 | `answer_record`、`fact`、`fact_source` **無此事件的自動 Stale 更新** | 不等於全部仍適用；由承辦人重新查核 | 保留歷史；不可捏造自動失效 | **As-Is MAIN** |
| INV-006 同上 | 既有文件版本已登記 | `document_version` **不隨 `AppendSource` 自動標 Stale**（表無 Stale 欄位） | `is_active=1` 不等於可直接再次交付；需新交付政策 | 版本不刪；新文書應有新版本 | **As-Is MAIN／交付政策 To-Be** |
| INV-007 增修人物、事實或回答 | 非 `AppendSource` 的資料變化 | main 未見普遍由此觸發的分析／問句／條陳 Stale DB trigger | 應使受影響 AI 預覽或待接受結果失效 | PR7 候選使用 context digest；需測 UI 與交易 | **MAIN 缺口／PR7 候選** |
| INV-008 法源版本、施行日或核驗狀態變化 | `legal_source` 發生版本／狀態事件 | main 未證實自動令全部案件分析／問句／文書失效 | 需判斷案件行為時間、法源適用時點、重審必要性 | 法源核驗事件與舊引用需保留 | **To-Be #19/#20** |
| INV-009 模型、Prompt、供應商或預覽內容變化 | AI 外傳前任一相關快照改變 | 既有一次性預覽不得沿用 | 須重建預覽、再人工確認；未確認禁止 HTTP | Token 只用一次，精確摘要記帳 | **PR7 候選，main 未具完整流程** |
| INV-010 跨案／來源座標不一致 | `CaseId` 不符或 `SourceReference` 超出範圍 | **拒絕寫入／確認**；不是「先接受再標 Stale」 | 提示修正引用；不得生成假佐證 | 記錄拒絕原因，不產生成功產物 | **As-Is MAIN 部分檢查／E2E 待驗** |
| INV-011 AI 生成晚到／整批第 N 題錯誤 | 提交前快照改變或某題引文失敗 | **目標：整批 0 筆入庫，operation 拒絕／Discarded** | 不得呈現部分成功的 AI 問句為同批完成 | PR7 候選 `AcceptAiQuestionBatch` 單交易；main 逐題寫入有風險 | **To-Be；PR7 候選** |

**重要界線**：失效不是刪除、撤回歷史或自動定罪結論翻轉；不應設計「任何資料變更 → 全案所有產物一律 Stale」這類粗暴規則。每個事件都須有依賴條件、可重現測試與明確的人工審核責任。

### 7.1 待決的資料依賴與規則缺口

1. **證據異動類型**：同一事實新增互相矛盾證據、單純補上附件、改人物身分、變更來源原文（禁止覆寫）應分別定義事件與失效範圍。
2. **局部與全案失效**：已具來源座標者優先按依賴鏈判定；未具引用者應保守標 `NEEDS_REVIEW`（**提案狀態，未入 schema**），不可擅自增加 DB enum。
3. **有效時間模型**：法條修正日、施行日、案件行為時間、引用版本及查證時間是不同欄位；在要件資料契約決定前不可合併為單一 `date`。
4. **輸出門禁**：對 `Stale` 條陳的複製、已確認文件再匯出、歷史移送書重新登記，須各有可測的放行／阻擋規則，不可僅依 `document_version.is_active`。
5. **並發與故障**：生成期間發生來源／答案／法源變更，應在「開始」「接受」兩端比較快照；提交與稽核在同一 SQLite 交易，外部檔案另外用可恢復紀錄。

## 8. To-Be：事實—構成要件—證據—問句資料契約

此為**需求方向**而非 v11/v12 已存在的資料表。最低可追溯鏈建議如下（schema 名稱僅作概念識別，待 [#20](https://github.com/yungtang20/judicial1/issues/20) 定案）：

```mermaid
flowchart TD
  S["原始陳述 SourceReference"] --> F["事實 Fact + confidence"]
  E["證據索引（待建模）"] --> F
  L["法源 + 版本 + 生效／適用日期"] --> CE["犯罪構成要件（待建模）"]
  F --> CE
  E --> CE
  CE --> Gap["待查要件／矛盾／反證缺口"]
  Gap --> Q["問句 + 對象 + 目的 + 引文"]
  Q --> A["回答（append-only）"]
  A --> F
  F --> B["分析／條陳（版本化人工審查）"]
```

最低需求契約（不直接新增表）：

- `Case` → `Fact`：事實不得與案外來源關聯；`Fact` 需標示主張、爭執與證據可支持的範圍。
- `Fact`／`Evidence` → `LegalElement`：每項構成要件能列明「支持、反證、未知」及其**可核對的第一手來源**；不得讓模型憑空補事實。
- `LegalElement` → `PendingCheck` → `Question`：每題能說明「為什麼問、問誰、要填補何種缺口、答案影響何項判斷」。
- `Question` → `Answer` → `Analysis`：回答只增加資料；更新結論須建立新版本／重審，禁止無痕覆寫舊分析。
- `LegalSource` → `LegalElement`：版本、適用時間及人工核驗事件必須可追溯；法律正確性仍需 B0 專家核對。

**決策門**：Issue [#19](https://github.com/yungtang20/judicial1/issues/19)（要件來源）→ [#20](https://github.com/yungtang20/judicial1/issues/20)（資料契約）→ [#21](https://github.com/yungtang20/judicial1/issues/21)（問句輸入輸出）→ [#22](https://github.com/yungtang20/judicial1/issues/22)（動態追問）及 [#24](https://github.com/yungtang20/judicial1/issues/24)（評測）應相互對齊；重要選型用 ADR 記錄，不在此自行宣布既成決策。


### 8.1 AI 出站去識別化的暫存關聯（2026-11-14 候選；不更動 SQLite schema）

- 上游 [`data-deidentification`](https://github.com/dean9703111/data-deidentification) 的遮蔽項目含原文範圍、類別與替代文字；**它是本機暫存處理結果，不是 SQLite 的新權威來源或已驗證資料表**。固定審查 commit `1f7b9298f94a9728cf6d181f84cfcce48c39d968`。
- 建議在同一次預覽 RAM context 中關聯 `caseId / sourceId / sourceRevision / originalTextHash / maskedTextHash / promptHash / provider / model / expiry / consumed`，遮蔽映射可供本機引文對照，但不得放進外傳 JSON、普通日誌、Git 或自動匯出的 CSV。**這些只是 To-Be 契約，不表示 PR7 已有完全相同欄位。**
- 外部模型看到的 `[當事人-1]`、`[地址]` 等替代字串，**位移不等於**原始 `SourceReference.Start/Length`。若模型引用去識別化後片段，必須以本機映射表定位回原始來源並用 `ExtractFrom` 驗證；無法唯一定位時標示 `REVIEW_REQUIRED`／整批拒絕，禁止製造新座標。
- **不因第三方工具存在而新增** `mapping_csv`、`deid_person` 或可重識別映射資料表；若日後確需永久存放，另立 ADR、安全分類、權限、保留及刪除規則，不得由 Agent 自行新增。
- 去識別化候選未導入時，`DATA_MODEL` 的 `INV-*` 狀態失效矩陣**不變**；預覽憑證的失效屬 [`SECURITY.md PRIV-004`](./SECURITY.md) 與 `process.md §5.4` 的出站會話契約，勿冒充現有 DB trigger。

## 9. 資料驗收案例（作為 [`ACCEPTANCE.md`](./ACCEPTANCE.md) 的輸入）

| 測試 ID | 最小案例與預期 | 一手證據 | 現況 |
| --- | --- | --- | --- |
| DATA-T01 | 虛構案建案 → 追加兩筆來源；revision 為 2，兩次原文皆能讀回，舊版無變動 | 同一版本的 xUnit／SQLite 快照 | 原始碼可查；本輪未跑 |
| DATA-T02 | `expectedRevision` 落後時追加來源必須拒絕，DB 沒有第三筆半成品 | 異常 + table count + rollback | 原始碼可查；本輪未跑 |
| DATA-T03 | 兩案件同名人物；來源／事實／問句／回答／引文不可跨案 | FK/trigger + regression + `foreign_key_check` | 原始碼可查；本輪未跑 |
| DATA-T04 | `SourceReference` 精確字元位置、UTF-16 surrogate 切斷與跨 revision 均拒絕 | `SourceReferenceTests`／quote tests | 程式可查；本輪未跑 |
| DATA-T05 | 來源 +1，依 INV-001～006 各自比對轉移前／後 count 與狀態 | `SourceStore.AppendSource` 測試 + DB snapshot | 原始碼可查；本輪未跑 |
| DATA-T06 | 問句第 3 題引文錯誤，整批寫入量須 **0**，稽核不得記 Completed | 失敗注入，交易與 count | **MAIN 存在部分寫入風險；PR7 候選待獨立重跑** |
| DATA-T07 | AI 生成中新增來源、回答或法源；舊快照不得被完成寫入 | 快照 digest + DB 原子性 + provider fake | MAIN 部分；PR7 候選 |
| DATA-T08 | v10→11、v11→12 正常與半套 schema 遷移；失敗不得覆寫現庫 | 遷移前後 SHA-256、TRX、PRAGMA | v12 僅 PR7 候選 |
| DATA-T09 | 條陳 Draft≠Confirmed、Confirmed→Stale、Stale 不可回 Confirmed | SQL trigger / Domain / UI 測試 | 原始碼可查；UI 依分支而異 |
| DATA-T10 | 每案每槽最多一個 active 文件版本；舊檔 sha256 與內容不可變 | 唯一索引 + 檔案 SHA-256 | 原始碼可查；未公司端驗收 |
| DATA-T11 | 法源 `Verified` 必須有核驗事件；被替代仍可追溯舊版 | `legal_source_verification` + source status tests | 原始碼可查；本輪未跑 |
| DATA-T12 | 問句只對已人工確認者新增回答；舊回答保留、不得 update/delete | 儲存層與 Domain 回歸測試 | 原始碼可查；本輪未跑 |

**測試證據標準**：每次記錄 `git rev-parse HEAD`、是否 dirty、`dotnet test` 命令、退出碼、TRX、schema 版本、失敗注入前後快照與 SHA-256。CI PASS 不能取代 WebView2、公司電腦、法律品質及機關核准五項關卡。

### 9.1 唯讀 DB 查核範例（僅用虛構測試資料）

```sql
PRAGMA application_id;
PRAGMA user_version;
PRAGMA integrity_check;
PRAGMA foreign_key_check;
PRAGMA table_info('ai_operation');
PRAGMA foreign_key_list('question_source');
SELECT name, type FROM sqlite_master WHERE type IN ('table', 'trigger', 'index') ORDER BY type, name;
```

**不可**把上述查核放到使用中正式資料庫上作為未授權測試；也不可因 `PRAGMA integrity_check = ok` 就宣稱法律分析正確或跨資源 DOCX 版本一致。

## 10. 開發變更規則與待決事項

1. 需要新欄位／表時，先鎖定 **事件語意、唯一鍵、同案規則、權限、狀態機、遷移回退／失敗策略**，再寫 migration；禁止從 UI 需求直接加表。
2. `DATA-CASE-*`、`DATA-REF-*`、`INV-*`、`DATA-T*` 需能回追到程式／測試；任何狀態轉移更動，先更新本文 §6–7，再更新 [`process.md`](./process.md) 的引用及 [`rule.md`](./rule.md)（已納入同一規格包）。
3. `append-only` 不表示所有欄位都不可更動：`case_record.revision`、某些 review／status、`document_version.is_active` 是明確允許的狀態欄位；逐表以 trigger 為準。
4. SQLite 是案件資料庫的交易邊界，**不是**本機檔案、模型請求、剪貼簿的原子交易邊界；跨資源恢復由獨立流程與驗收負責。
5. 真實案件資料處理應遵循 [`SECURITY.md`](./SECURITY.md) 的 `SEC-DEC-20261114-01`：使用者已確認機關授權範圍內經去識別化副本可外傳；再識別風險、供應商/用途限制及產品實機安全驗收仍須逐項驗證，不能用資料模型文件自行解除安全控制。

**尚待決策**：獨立證物實體與保管鏈、要件/罪名模型、跨法源版本適用時點、未引用來源的人工問句如何失效、問句與回答異動後的局部重評、已交付文件的更正流程、存取控制與資料保存期限。

## 11. 一手程式與文件證據索引

**`MAIN_VERIFIED` 固定 SHA**：[`SourceStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.cs)、[`SourceStore.Inquiry.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.Inquiry.cs)、[`SourceStore.LegalSources.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.LegalSources.cs)、[`ContentStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/ContentStore.cs)、[`BriefStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/BriefStore.cs)、[`SourceReference.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Domain/SourceReference.cs)、[`CaseContent.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Domain/CaseContent.cs)。

**`PR7_CANDIDATE` 固定 SHA**：[`SourceStore.LegalSources.cs`（v12）](https://github.com/yungtang20/judicial1/blob/b70f289dba7b6d14e6e7ea709ea3b5454403be17/judicial3-product/src/Judicial3.Storage/SourceStore.LegalSources.cs)、[`CaseApplication.cs`（操作介面）](https://github.com/yungtang20/judicial1/blob/b70f289dba7b6d14e6e7ea709ea3b5454403be17/judicial3-product/src/Judicial3.Application/CaseApplication.cs)、[`Desktop/Program.cs`（預覽及接受）](https://github.com/yungtang20/judicial1/blob/b70f289dba7b6d14e6e7ea709ea3b5454403be17/judicial3-product/src/Judicial3.Desktop/Program.cs)、[Draft PR #7](https://github.com/yungtang20/judicial1/pull/7)、[GitHub Actions run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595)。該 run 為自動測試成功證據，不是公司實機或正式政策驗收。

**版控外、不可自行驗證**：使用者提供的 `Architecture(1).md` 所述 `ebc334a` 本機 HEAD、未提交 DEBUG log、`.audit` 改動與實體資料庫內容，只能視為 `LOCAL_REPORTED`；若要升格 `VERIFIED`，需另提供該工作樹、實測輸出與完整 SHA 對應。
