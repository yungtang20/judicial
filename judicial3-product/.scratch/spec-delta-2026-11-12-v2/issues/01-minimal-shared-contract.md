# 01: 最小共用前置契約 — 遷移基礎、AI 操作稽核、法源登錄

**What to build:** 只建跨票共用的最小契約，避免把不相干資料結構塞進同一票：

1. **遷移基礎**：schema 版本表、升版前備份、可重入（idempotent）additive migration 機制。
2. **`ai_operation`**：AI 呼叫稽核（`operation_id`、`case_id`、`source_revision`、`kind`、`rule_version`、`model_version`、`request_hash`、`status`、`created_at`、`completed_at`、`discarded_reason`），供 02／03／04 共用，支援晚到／取消丟棄與呼叫次數稽核。
3. **`legal_source`**：法源登錄（`name`、`version`、`effective_date`、`sha256`、`retrieved_at`、`source_status`、`scope`），供 02（法條）與 03（受理規則）共用；`source_status` 至少含 `Verified / UnverifiedTranscript / SourceMissing`。

**不在此票**：角色、回答更正、分析、問句計畫、條陳版本、模板與欄位表。那些由各垂直票自帶 additive migration，單一擁有者。

**Blocked by:** 無（但需先核定 P-01 法源儲存方式、P-02 schema 節奏）

**Status:** pending-decision

## Demo Path

取一份 v8 資料庫複本 → 啟動升版（新增上述表）→ 讀回舊案件／來源／問句／回答／條陳／文件版本皆不變 → 再執行一次升版（不報錯、不改資料）→ 備份→還原→讀回一致。

## Acceptance Criteria

- [ ] 遷移可重入：連續執行兩次，第二次為 no-op 且不報錯。
- [ ] 升版前自動備份；備份檔存在、可還原。
- [ ] 舊資料筆數與 SHA-256 在升版前後一致（來源、回答、文件版本）。
- [ ] `ai_operation` 可記錄一次呼叫的五個綁定 ID，並可標記 `discarded` 與原因。
- [ ] `legal_source` 可表達 `Verified / UnverifiedTranscript / SourceMissing`；缺原件時不得預設 `Verified`。
- [ ] `legal_source` 同一 `sha256` 重複匯入不產生第二筆。
- [ ] 不新增任何 UI 行為；不改既有命令輸出格式。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 遷移中途失敗 → 交易回滾，DB 仍為 v8 且可開啟。
- [ ] 備份失敗／磁碟滿 → 不執行升版，回報明確錯誤。
- [ ] 缺 `source_status` 的法源寫入 → 被拒。
- [ ] 同一 `operation_id` 重複完成 → 不產生第二筆成功紀錄（或以狀態機拒絕）。
- [ ] 以 `SourceMissing` 冒充 `Verified` → 被拒（值域約束）。

## Evidence Required

- 遷移前後 DB 複本與筆數對照。
- 備份檔路徑、SHA-256、還原讀回輸出。
- 兩次升版的 console 紀錄。
- 測試 ID diff（相對 `TEST_BASELINE_HEAD.txt`）。

## Out of Scope

- 不建 `analysis_*`、`question_plan_*`、`answer_correction`、`brief_revision`、`document_template`（各票自帶）。
- 不執行正式資料庫遷移。
- 不改 UI。
- 不刪舊欄位（contract 另案）。
