# 04: 回答更正、追問建議與 AI 呼叫守門

**What to build:** 在 append-only 前提下支援「修改回答」：以 `answer_correction` 追加更正版（含更正序號、理由、時間），原始回答永不改寫。補上單向 AI 流程的守門：`初始分析 → 批次產生問句 → 記錄實際回答 → 本機檢查 → 人工要求新的 AI 追問`。所有 AI 呼叫綁 `caseId`／`sourceRevision`／`operationId`／`ruleVersion`／`modelVersion`；晚到或已取消的回應不得覆蓋較新資料；記錄呼叫次數以供稽核（10 題回答不得等於 10 次呼叫）。離線時回答記錄與已存問句仍可用。

**Blocked by:** 01（`answer_correction`、呼叫紀錄）

**Status:** ready-for-agent

## Demo Path

開啟案 → 對已確認問句記錄「否認」→ 追加更正（理由：當事人補充）→ 畫面同時顯示原始與更正版（版本鏈）→ 按「要求 AI 追問」（人工）→ 回應回來 → 再取消一次並模擬晚到回應 → 晚到回應被丟棄、較新資料不被覆蓋 → 稽核頁顯示呼叫次數（例如 10 題回答、1 次呼叫）。

## Acceptance Criteria

- [ ] 回答只能追加，不可 update/delete；更正版有 `correction_no`、`reason`、`recorded_at`。
- [ ] 畫面預設顯示最新更正版，但可展開原始與歷史版本。
- [ ] 更正不得改變原回答的 `AnswerId` 與 `QuestionId`。
- [ ] 記錄回答時**不得**觸發任何 AI 呼叫。
- [ ] AI 追問只能由人工按鈕觸發；無按鈕路徑不得呼叫。
- [ ] 請求與回應必含：`caseId`、`sourceRevision`、`operationId`、`ruleVersion`、`modelVersion`。
- [ ] 回應的 `sourceRevision` 較舊或 `operationId` 已取消 → 丟棄並記錄原因。
- [ ] 呼叫紀錄可回答「本操作呼叫幾次 AI」，且與回答題數解耦。
- [ ] 離線（無網路／無 Key）時：記錄回答、查看已存問句、追加更正仍可用；AI 功能顯示不可用。
- [ ] Privacy Gateway／G0／ApprovalBaseline 全程未被繞過。
- [ ] 不得虛構回答；系統不得自動填入任何答案文字。

## Negative Tests

- [ ] 對原始回答執行 UPDATE → 被拒。
- [ ] 記錄 10 題回答 → 呼叫計數仍為 0（除人工觸發）。
- [ ] 取消後晚到回應 → 不寫入、不覆蓋。
- [ ] 較舊 `sourceRevision` 的回應 → 丟棄。
- [ ] 無 Key 時按 AI 追問 → 明確 `NOT_RUNNABLE`，無假資料。
- [ ] 企圖由系統自動產生回答 → 無此路徑（測試證明）。
- [ ] 繞過 Gateway 直接呼叫 → 被架構測試或執行期檢查阻擋。

## Evidence Required

- 回答版本鏈畫面（原始＋更正）。
- 呼叫稽核表（操作 ID、版本、次數）。
- 晚到／取消回應的丟棄紀錄。
- 離線操作紀錄。
- `dotnet test` 摘要。

## Out of Scope

- 不自動改寫答案。
- 不做多輪自動對話。
- 不變更既有 `answer.record` 閘門（僅 `Confirmed` 問句可答）。
