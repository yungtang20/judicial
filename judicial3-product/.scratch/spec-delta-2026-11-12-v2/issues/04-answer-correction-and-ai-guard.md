# 04: 回答更正、依賴連鎖 STALE 與 AI 呼叫守門

**What to build:** 在 append-only 前提下支援「修改回答」，並讓更正沿資料依賴鏈正確標記過期；同時守住 AI 單向流程。

1. **回答更正**：`answer_correction(answer_id, correction_no, text, reason, recorded_at)`；原回答永不改寫。`reason` 目前 **nullable**，政策未核定前不得強制。
2. **依賴連鎖 STALE**：`artifact_dependency(source_kind, source_id, dependent_kind, dependent_id, created_at)`。更正後遞迴找出依賴該回答的：事實 → 分析、問句、條陳、**未定稿**正式文書，逐一標 `STALE`。已定稿正式文件不改內容，只加「來源於定稿後變更」提示。
3. **AI 守門**：`初始分析 → 批次產生問句 → 記錄實際回答 → 本機檢查 → 人工要求新的 AI 追問`。以 01 的 `ai_operation` 綁五個 ID；晚到／取消丟棄；10 題回答不得等於 10 次呼叫。

**本票擁有資料結構**：`answer_correction`、`artifact_dependency`。使用 01 的 `ai_operation`。

**Blocked by:** 01

**Status:** blocked

## Demo Path

開案 → 對已確認問句記錄「否認」→ 追加更正（理由可留空）→ 畫面同時顯示原始與更正版 → 依賴清單顯示哪些分析／問句／條陳／未定稿正式文書被標 `STALE` → 按「要求 AI 追問」→ 回應回來 → 再取消並模擬晚到回應 → 晚到被丟棄 → 稽核頁顯示 10 題回答、1 次呼叫。

## Acceptance Criteria

- [ ] 回答只能追加；DB 層禁止 update/delete 原回答。
- [ ] 更正有 `correction_no`、`recorded_at`；`reason` 可為 null。
- [ ] 畫面預設最新更正版，可展開歷史。
- [ ] 更正不改變原 `AnswerId`／`QuestionId`。
- [ ] 更正後，依 `artifact_dependency` 遞迴標記：分析、問句、條陳草稿、未定稿正式文書。
- [ ] 已定稿正式文件內容不變；只顯示來源變更提示。
- [ ] 連鎖標記可追溯（哪個更正造成哪個過期）。
- [ ] 記錄回答不得觸發 AI。
- [ ] AI 追問只能人工按鈕。
- [ ] 請求／回應寫入 `ai_operation`（五個 ID）。
- [ ] 較舊 `sourceRevision` 或已取消 `operationId` → 丟棄並記錄。
- [ ] 呼叫次數可稽核，與回答題數解耦。
- [ ] 離線時回答記錄、查看問句、追加更正仍可用；AI 顯示不可用。
- [ ] G0 全程未繞過。
- [ ] 不得虛構回答；無自動填入路徑。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] UPDATE／DELETE 原回答 → 被拒。
- [ ] 記錄 10 題回答 → 呼叫計數仍為 0（除人工觸發）。
- [ ] 取消後晚到 → 不寫入、不覆蓋。
- [ ] 較舊 revision 回應 → 丟棄。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 更正後依賴項未標 STALE → 失敗。
- [ ] 已定稿文件被改寫 → 失敗。
- [ ] 強制要求 reason 才能更正 → 失敗（政策未核定前不得擋）。
- [ ] 繞過 Gateway → 被架構或執行期檢查阻擋。

## Evidence Required

- 回答版本鏈（原始＋更正）。
- 依賴圖與 STALE 清單（含來源更正 ID）。
- `ai_operation` 稽核表。
- 晚到／取消丟棄紀錄。
- 離線操作紀錄。
- 測試 ID diff。

## Out of Scope

- 不自動改寫答案、不做多輪自動對話。
- 不變更 `answer.record` 的 `Confirmed` 閘門。
- 不強制更正理由（P-05 待決）。
