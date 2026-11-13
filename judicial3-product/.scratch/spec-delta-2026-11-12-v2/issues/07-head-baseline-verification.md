# 07: HEAD Phase 4／M0 基線重取（唯讀驗證）

**What to build:** 在目前 HEAD `25063b4` 重取既有功能基線證據，不等待任何增量功能（尤其不等待 DOCX 模板）。

1. 重跑 Phase 4 E2E，逐項確認 F-01（破獲條陳可匯出）、F-02（三槽位各一 active）、F-03（舊條陳／舊問句轉 STALE）在 HEAD 的實際狀態。
2. 重跑 M0 端到端與備份／還原。
3. 以 `TEST_BASELINE_HEAD.txt` 驗證目前測試 ID 仍是 190 個，沒有被刪除、略過或改名。

**Blocked by:** 無

**Status:** ready-for-agent

## Demo Path

`Judicial3.UiHarness --phase4-e2e --evidence .audit/<新目錄>` → 讀回 DB 與文件版本 → 另跑 M0 E2E → 連續兩次執行（各自全新暫存資料夾）→ 產出報告。

## Acceptance Criteria

- [ ] Phase 4 E2E 在 HEAD 實跑，結果為 PASS／FAIL／NOT_RUNNABLE 三態，不得把 NOT_RUNNABLE 記為 PASS。
- [ ] F-01：破獲條陳可經 UI 匯出，且破獲槽位有文件版本。
- [ ] F-02：受理／破獲／移送三槽位可各有一個 active 版本。
- [ ] F-03：來源修訂後，舊條陳與舊問句轉 STALE 並有提示。
- [ ] 無 Key 的 AI 步驟標 `NOT_RUNNABLE`。
- [ ] M0 E2E 重跑並附證據。
- [ ] 備份→還原→讀回一致。
- [ ] 連續兩次執行結果一致（可重複性）。
- [ ] 測試 ID 與 `TEST_BASELINE_HEAD.txt` 逐項比對：190 個全在，且無 `Skip`。
- [ ] 報告不得引用舊 `.audit/phase4-exit-e2e-20261112/` 當成 HEAD 證據；只能當歷史對照。

## Negative Tests

- [ ] 把 `NOT_RUNNABLE` 記成 PASS → 失敗。
- [ ] 只跑一次就宣稱可重複 → 失敗。
- [ ] 以舊報告代替 HEAD 實測 → 失敗。
- [ ] 測試 ID 少於 190 或含 Skip → 失敗（除非有核定理由與替代覆蓋）。
- [ ] AI 無 Key 卻產生假輸出 → 失敗。

## Evidence Required

- `.audit/<新目錄>/REPORT.md`、`run-console.txt`、DB 唯讀複本、文件複本。
- F-01／F-02／F-03 逐項狀態與截圖。
- M0 E2E 證據。
- 測試 ID 比對輸出。

## Out of Scope

- 不修任何產品程式（若發現 FAIL，另開修復票）。
- 不做 DOCX 模板功能。
- 不呼叫真實 Gemini（無 Key 即 NOT_RUNNABLE）。
