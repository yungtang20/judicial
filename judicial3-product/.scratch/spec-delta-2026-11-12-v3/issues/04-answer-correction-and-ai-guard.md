# 04: 回答更正、依賴連鎖 STALE 與 AI 輸入版本

**What to build:** 在 append-only 前提下支援「修改回答」，讓更正沿資料依賴鏈正確標記過期，並讓 AI 回覆以「實際輸入 digest」判斷是否仍有效——不再只看 `sourceRevision`。

1. **回答更正**：
   `answer_correction(correction_id, answer_id, correction_no, text, reason, recorded_at, recorded_by)`。
   原回答永不改寫；`(answer_id, correction_no)` 唯一；`reason` **nullable**，政策未核定前不得強制。
2. **依賴連鎖 STALE**：
   `artifact_dependency(source_kind, source_id, dependent_kind, dependent_id, created_at, dependency_reason)`。
   產出時就寫邊；更正後遞迴找出依賴該回答的：事實 → 分析、問句、條陳、**未定稿**正式文書，逐一標 `STALE`。已定稿正式文件不改內容，只加「來源於定稿後變更」提示。
3. **AI 輸入版本**：
   `ai_operation` 必須記錄：
   - `source_revision`
   - `answer_state_digest`：實際納入的問句／原始回答／更正鏈的正規化 SHA-256
   - `evidence_digest`：納入的來源引用／事實／證據版本
   - `legal_source_digest`：使用的法源 `id/version/sha256/status`
   - `input_snapshot`：可重算 digest 的正規化 JSON
   - `input_digest`：上列＋`rule_version`＋`model_version`＋prompt 版本的總 digest
   回覆返回時重算 `input_digest`；不符即 `Superseded`／`INPUT_CHANGED`，不得寫入目前資料。
4. **AI 守門**：
   `初始分析 → 批次產生問句 → 記錄實際回答 → 本機檢查 → 人工要求新的 AI 追問`。
   晚到／取消丟棄；10 題回答不得等於 10 次呼叫。

**本票擁有資料結構**：`answer_correction`、`artifact_dependency`。使用 01 的 `ai_operation`。

**Blocked by:** 01

**Status:** blocked

## Demo Path

開案 → 對已確認問句記錄「否認」→ 追加更正（理由可留空）→ 畫面同時顯示原始與更正版 →
依賴清單顯示哪些分析／問句／條陳／未定稿正式文書被標 `STALE` →
按「要求 AI 追問」→ 記錄 `input_digest = D1` → 回應回來前，承辦人再更正同一回答 →
重算 `input_digest = D2` → 舊回應（D1）返回 → 被標 `Superseded / INPUT_CHANGED`，不寫入 →
稽核頁同時顯示：10 題回答、1 次呼叫、1 筆更正、1 筆被丟棄回覆、依賴邊與受影響清單。

## 六個必要驗收情境（逐步）

| # | 操作 | 必須結果 |
|---|---|---|
| 1 | 開始 AI 分析 | `ai_operation` 寫入 `D1`、`input_snapshot`、`source_revision` |
| 2 | 更正一個實際回答 | `answer_correction` 新增；原回答不變；重算為 `D2` |
| 3 | 舊 AI 回覆返回（`D1`） | 系統辨識 `D1 != D2` |
| 4 | 判定 | 回覆標 `Superseded`／`INPUT_CHANGED`，不得寫入 |
| 5 | UI／資料 | 舊回覆不得覆寫新資料、不得顯示為目前有效結論 |
| 6 | 追溯 | 可查到 `operation_id`、`correction_no`、`D1`、`D2`、依賴邊、處置結果 |

## Acceptance Criteria

- [ ] 回答只能追加；DB 層禁止 UPDATE／DELETE 原回答。
- [ ] 更正有 `correction_id`、`correction_no`、`recorded_at`、`recorded_by`；`reason` 可為 null。
- [ ] 畫面預設最新更正版，可展開歷史。
- [ ] 更正不改變原 `AnswerId`／`QuestionId`。
- [ ] 更正後，依 `artifact_dependency` 遞迴標記：分析、問句、條陳草稿、未定稿正式文書。
- [ ] `artifact_dependency` 在產出時實際寫入，不是空表。
- [ ] 連鎖標記可追溯（哪個更正造成哪個過期、走過哪些邊）。
- [ ] 已定稿正式文件內容不變；只顯示來源變更提示。
- [ ] `ai_operation` 同時記錄 `source_revision`、`answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_snapshot`、`input_digest`。
- [ ] 回答更正後，舊回覆的 `input_digest` 與目前不符 → 丟棄。
- [ ] 只有來源 revision 變更、回答沒變 → 也必須使舊回覆失效。
- [ ] 只有法源狀態變更（例如 `UnverifiedTranscript → Verified`）→ 也必須使舊回覆失效。
- [ ] 呼叫次數可稽核，與回答題數解耦。
- [ ] 記錄回答不得觸發 AI；AI 追問只能人工按鈕。
- [ ] 離線時回答記錄、查看問句、追加更正仍可用；AI 顯示不可用。
- [ ] G0 全程未繞過。
- [ ] 不得虛構回答；無自動填入路徑。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] UPDATE／DELETE 原回答 → 被拒。
- [ ] 重複 `correction_no` → 被拒。
- [ ] 記錄 10 題回答 → 呼叫計數仍為 0（除人工觸發）。
- [ ] 取消後晚到 → 不寫入、不覆蓋。
- [ ] 較舊 `input_digest` 回應 → 丟棄。
- [ ] 只更正回答、`sourceRevision` 不變 → 舊回覆仍被接受 → 失敗。
- [ ] 只改法源狀態、`sourceRevision` 不變 → 舊回覆仍被接受 → 失敗。
- [ ] 更正後依賴項未標 STALE → 失敗。
- [ ] `artifact_dependency` 無邊卻宣稱連鎖成功 → 失敗。
- [ ] 已定稿文件被改寫 → 失敗。
- [ ] 強制要求 reason 才能更正 → 失敗（政策未核定前不得擋）。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 繞過 Gateway → 被架構或執行期檢查阻擋。

## Evidence Required

- 回答版本鏈（原始＋更正）。
- `ai_operation` 的 `D1`／`D2`、快照與重算輸出。
- 依賴邊清單（source → dependent）與 STALE 清單（含更正 ID）。
- 六個驗收情境的逐步紀錄。
- 晚到／取消丟棄紀錄。
- 離線操作紀錄。
- 測試 ID diff。

## Out of Scope

- 不自動改寫答案、不做多輪自動對話。
- 不變更 `answer.record` 的 `Confirmed` 閘門。
- 不強制更正理由（P-05 待決）。
- 不建立新的版本管理框架；digest 是既有資料的計算識別，不是新實體。
