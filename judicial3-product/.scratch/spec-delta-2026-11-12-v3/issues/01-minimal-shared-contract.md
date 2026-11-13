# 01: 最小共用前置契約 — 遷移基礎、AI 操作稽核、法源驗證

**What to build:** 只建跨票共用的最小契約，避免把不相干資料結構塞進同一票：

1. **遷移基礎**：schema 版本表、升版前備份、可重入（idempotent）additive migration 機制。
2. **`ai_operation`**：AI 呼叫稽核與輸入版本。欄位至少含：
   `operation_id`、`case_id`、`source_revision`、
   `answer_state_digest`、`evidence_digest`、`legal_source_digest`、
   `input_digest`、`input_snapshot`、
   `kind`、`rule_version`、`model_version`、`request_hash`、
   `status`、`created_at`、`completed_at`、`discarded_reason`、
   `accepted_artifact_kind`、`accepted_artifact_id`。
   供 02／03／04 共用，支援晚到／取消丟棄、呼叫次數稽核與輸入版本比對。
3. **`legal_source`＋`legal_source_verification`**：法源登錄與核驗事件（見下）。

**不在此票**：角色、詢問場次、回答更正、分析、問句計畫、條陳版本、模板與欄位表、`case_stage_event`。那些由各垂直票自帶 additive migration，單一擁有者。

**Blocked by:** 無（但需先核定 P-01 法源儲存方式、P-02 schema 節奏）

**Status:** pending-decision

## Demo Path

取一份 v8 資料庫複本 → 啟動升版（新增上述表）→ 讀回舊案件／來源／問句／回答／條陳／文件版本皆不變 → 再執行一次升版（不報錯、不改資料）→ 備份→還原→讀回一致 →
寫入一筆 `UnverifiedTranscript` 的 113 函 → 嘗試直接升級為 `Verified`（應失敗）→ 補入相符的驗證事件與授權紀錄 → 再升級（應成功）→ 改 `sha256`（應失敗）。

## 法源狀態契約（不可只靠 CHECK）

`source_status` 固定五值：

| 值 | 意義 | 最低要求 |
|---|---|---|
| `SourceMissing` | 尚未取得原件 | 可無 `sha256` |
| `UnverifiedTranscript` | 只有二手轉錄 | 需 `transcript_source`；`sha256` 可 NULL |
| `RetrievedUnreviewed` | 已取得原始官方資料、尚未核對 | `sha256`、`retrieved_at` 非空 |
| `Verified` | 已由授權審查者核驗 | 需相符的驗證事件 |
| `Superseded` | 失效／被替代／需重新審查 | `superseded_by` 或 `note` |

`legal_source_verification`（append-only）必要欄位：
`verification_id`、`source_id`、`sha256`、`source_version`、
`verified_at`、`verified_by`、`verification_method`、
`approval_ref`、`evidence_ref`、`note`。

DB 防線：

1. **轉移 trigger**：只允許
   `SourceMissing → UnverifiedTranscript / RetrievedUnreviewed`、
   `UnverifiedTranscript → RetrievedUnreviewed`、
   `RetrievedUnreviewed → Verified / Superseded`、
   `Verified → Superseded`。
2. **驗證事件 trigger**：`Verified` 必須存在
   `source_id + sha256 + source_version` 完全相符，且 `verified_by`／`verified_at`／`approval_ref`／`evidence_ref` 非空的紀錄。
3. **凍結 trigger**：`Verified` 後不得直接改 `sha256`／`version`／`effective_date`；先 `Superseded`，再重新核驗。
4. `legal_source`、`legal_source_verification` 均禁止 DELETE。

> **CHECK 只保證值域，不保證真實性。** 不得宣稱單一 CHECK 即可防止 `SourceMissing → Verified`。

### 113 函處理

113 年 10 月 11 日警署刑偵字第 1130013461 號函：維持 `UnverifiedTranscript`，`sha256 = NULL`、`verified_at = NULL`。本票不得自動升級，也不得代替審查者核驗。

## Acceptance Criteria

- [ ] 遷移可重入：連續執行兩次，第二次為 no-op 且不報錯。
- [ ] 升版前自動備份；備份檔存在、可還原。
- [ ] 舊資料筆數與 SHA-256 在升版前後一致（來源、回答、文件版本）。
- [ ] `ai_operation` 可記錄完整輸入 digest 與快照，並可標記 `discarded` 與原因。
- [ ] `legal_source` 可表達五種狀態；缺原件時不得預設 `Verified`。
- [ ] `SourceMissing`／`UnverifiedTranscript` 直接轉 `Verified` → 被拒。
- [ ] 無相符驗證事件時 INSERT／UPDATE 成 `Verified` → 被拒。
- [ ] 驗證事件的 `sha256`／`source_version` 與來源不符 → 被拒。
- [ ] `verified_by`／`verified_at`／`approval_ref`／`evidence_ref` 任一為空 → 被拒。
- [ ] `Verified` 後改 `sha256`／`version` → 被拒。
- [ ] `Verified` 可轉 `Superseded`；`Superseded` 不得直接轉回 `Verified`。
- [ ] 同一 `sha256` 重複匯入不產生第二筆。
- [ ] 113 函保持 `UnverifiedTranscript`。
- [ ] 不新增任何 UI 行為；不改既有命令輸出格式。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 遷移中途失敗 → 交易回滾，DB 仍為 v8 且可開啟。
- [ ] 備份失敗／磁碟滿 → 不執行升版，回報明確錯誤。
- [ ] 缺 `source_status` 的法源寫入 → 被拒。
- [ ] `SourceMissing → Verified` → 被拒（轉移 trigger）。
- [ ] `UnverifiedTranscript → Verified`（無驗證事件）→ 被拒。
- [ ] 直接 INSERT `Verified`（無驗證事件）→ 被拒。
- [ ] 驗證事件 SHA 不符 → 被拒。
- [ ] 驗證事件缺 `approval_ref` → 被拒。
- [ ] `Verified` 後改 SHA → 被拒。
- [ ] 刪除法源或驗證事件 → 被拒。
- [ ] 同一 `operation_id` 重複完成 → 不產生第二筆成功紀錄（或以狀態機拒絕）。

## Evidence Required

- 遷移前後 DB 複本與筆數對照。
- 備份檔路徑、SHA-256、還原讀回輸出。
- 兩次升版的 console 紀錄。
- 法源狀態機與驗證事件的 SQL 輸出（含每個拒絕訊息）。
- 113 函狀態查詢結果。
- 測試 ID diff（相對 `TEST_BASELINE_HEAD.txt`）。

## Out of Scope

- 不建 `analysis_*`、`question_plan_*`、`participant_role_assignment`、`inquiry_session`、`answer_correction`、`brief_revision`、`document_template`、`case_stage_event`。
- 不執行正式資料庫遷移。
- 不改 UI。
- 不刪舊欄位（expand–migrate–contract 的 contract 階段另案）。
- 不取得 113 函官方原件。
