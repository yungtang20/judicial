# 01: schema v9 — 角色、回答更正、法源、分析執行、條陳版本、模板登錄

**What to build:** 以 expand–migrate–contract 新增 SQLite schema v9，讓四項增量需求有可回溯的資料承載，同時保證 v8 舊資料（案件、來源、問句、回答、條陳、文件版本、名稱歷史）完整可讀。新增：`participant.role_code` 擴充（告訴人／關係人）、`answer_correction`（append-only 更正版）、`legal_source`（法源版本＋`source_status`）、`analysis_run`／`analysis_element`（分析執行與要件對應）、`question_plan_item`（問句計畫欄位）、`brief_revision`（草稿／確認／複製雜湊）、`document_template`／`template_field`／`document_render`（模板登錄、欄位核准、產出紀錄）。

**Blocked by:** 無（可立即開始；但**不得**在正式資料庫上直接跑，必須在複本上驗證）

**Status:** ready-for-agent

## Demo Path

1. 取一份現行 v8 資料庫複本（含至少 1 案、1 來源修訂、1 已確認條陳、1 文件版本）。
2. 啟動產品，觸發升版。
3. 讀回：CaseId 不變、來源筆數不變、舊條陳顯示為 revision 1 且 `Confirmed`、舊文件版本 SHA-256 不變。
4. 執行備份→還原→再讀回，結果一致。

## Acceptance Criteria

- [ ] `SCHEMA_VERSION = 9`，遷移可重複執行（idempotent），第二次執行不報錯、不改資料。
- [ ] 升版前自動備份，備份檔存在且可還原。
- [ ] 舊 `ParticipantRole.Other` 不被強制猜測；可加 `role_note`。
- [ ] 舊 `Brief` 全數回填為 `brief_revision` revision 1、`state = Confirmed`、`plain_text` 由現有 sections 串接。
- [ ] 舊分析 raw JSON 保留為 `legacy`，不強制轉新模型、不丟棄。
- [ ] `answer_correction` 只能追加，DB 層禁止 update/delete（比照 `answer_record`）。
- [ ] `legal_source` 可表達 `SOURCE_MISSING`／`LEGAL_SOURCE_UNVERIFIED`。
- [ ] `document_template` 保存原始 SHA-256、來源、適用範圍、版本；同一 SHA-256 重複匯入不產生第二筆。
- [ ] `template_field.approved = false` 的欄位在資料層不可被寫入值。
- [ ] 備份／還原涵蓋全部新表；還原舊 v8 備份後可自動升版。
- [ ] 190 項既有測試全綠；新增遷移測試至少涵蓋「v8→v9→讀回」與「重複執行」。

## Negative Tests（必須先失敗，修復後通過）

- [ ] 對 `answer_correction` 執行 UPDATE／DELETE → 被拒。
- [ ] 對 `approved = false` 的 `template_field` 寫值 → 被拒。
- [ ] 以缺少 `source_status` 的法源資料寫入 → 被拒（不得默認為已驗證）。
- [ ] 遷移中途模擬失敗 → 交易回滾，資料庫仍為 v8 且可開啟。
- [ ] 磁碟滿／備份失敗 → 不执行升版，回報明確錯誤。

## Evidence Required

- 遷移前後 DB 複本與筆數對照表。
- 備份檔路徑、SHA-256、還原後讀回輸出。
- `dotnet test` 摘要（0 failed）。
- 連續兩次升版的 console 紀錄。

## Out of Scope

- 不執行正式資料庫遷移（本輪僅票券草案）。
- 不在此票實作 UI。
- 不刪除任何舊欄位（contract 階段留待後續）。
