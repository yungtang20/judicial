# 07: HEAD Phase 4／M0 基線重取（唯讀驗證，獨立於 DOCX）

**What to build:** 在目前 HEAD `25063b4` 重取既有功能基線證據，不等待任何增量功能（尤其不等待 DOCX 模板）。

1. 重跑 Phase 4 E2E，逐項確認 F-01（破獲條陳可匯出）、F-02（三槽位各一 active）、F-03（舊條陳／舊問句轉 STALE）在 HEAD 的實際狀態。
2. 重跑 M0 端到端與備份／還原。
3. 以 `TEST_BASELINE_HEAD.txt` 驗證目前測試 ID 仍是 190 個，沒有被刪除、略過或改名。

**Blocked by:** 無

**Status:** ready-for-agent

## Demo Path

`Judicial3.UiHarness --phase4-e2e --evidence .audit/<新目錄>` → 讀回 DB 與文件版本 → 另跑 M0 E2E → 連續兩次執行（各自全新暫存資料夾）→ 產出報告。

## F-03 判定矩陣（不得自行推測）

F-03 必須分開記錄下列情境，不得用單一「有／沒有」帶過。每一列都要寫 `EXPECTED / ACTUAL / PASS / FAIL / NOT_RUNNABLE`。

| # | 問句類型 | 來源修訂後預期 | 備註 |
|---|---|---|---|
| F3-1 | 人工建立、草稿、有來源連結 | `Stale` | 受影響 |
| F3-2 | 人工建立、已確認、無回答、有來源連結 | `Stale` | 受影響 |
| F3-3 | 人工建立、已確認、有回答、有來源連結 | `Stale` | 回答歷史必須保留 |
| F3-4 | 人工建立、已拒絕、有來源連結 | `Rejected` | 終止狀態，不轉 Stale |
| F3-5 | 人工建立、已確認、無來源連結 | `Confirmed` | 不受影響 |
| F3-6 | AI 產生、已確認、有來源連結 | `Stale` | 需有 `origin = Ai` 才可判定 |
| F3-7 | AI 產生、已確認、有回答 | `Stale` | 回答歷史保留 |
| F3-8 | 已確認分析草稿（對照組） | `Stale` | 既有功能應正確 |
| F3-9 | 舊條陳（對照組） | `Stale` | 既有功能應正確 |

### 已知現況（隔離探針，2026-11-12）

以 `.scratch/v3-probe` 在獨立暫存資料庫實測 schema v8：

| # | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|
| F3-1 | Stale | Draft | **FAIL** |
| F3-2 | Stale | Confirmed | **FAIL** |
| F3-3 | Stale | Confirmed | **FAIL** |
| F3-4 | Rejected | Rejected | PASS |
| F3-5 | Confirmed | Confirmed | PASS |
| F3-6 | Stale | 無法判定（`question` 無 `origin` 欄位） | **NOT_RUNNABLE** |
| F3-7 | Stale | 無法判定（同上） | **NOT_RUNNABLE** |
| F3-8 | Stale | Stale | PASS |
| F3-9 | Stale | Stale | PASS（由既有測試與程式碼確認；07 仍須在 HEAD 重跑） |

> 上表是**現況證據**，不是驗收通過。票 07 的責任是重跑並如實記錄；修正問句 STALE 屬票 03，修正依賴連鎖屬票 04。**不得修改測試真值來讓 F-03 變成 PASS。**

## Acceptance Criteria

- [ ] Phase 4 E2E 在 HEAD 實跑，結果為 PASS／FAIL／NOT_RUNNABLE 三態，不得把 NOT_RUNNABLE 記為 PASS。
- [ ] F-01：破獲條陳可經 UI 匯出，且破獲槽位有文件版本。
- [ ] F-02：受理／破獲／移送三槽位可各有一個 active 版本。
- [ ] F-03：依上表九列逐項記錄 `EXPECTED / ACTUAL / PASS / FAIL / NOT_RUNNABLE`。
- [ ] F-03 已確認問句即使有回答，也要判定是否應轉 Stale；不得只看條陳。
- [ ] F-03 無來源連結的問句不得被誤標 Stale。
- [ ] 無 Key 的 AI 步驟標 `NOT_RUNNABLE`；AI 問句若無 `origin` 欄位，標 `NOT_RUNNABLE` 並註明原因。
- [ ] M0 E2E 重跑並附證據；若無獨立 `--m0-e2e` 旗標，如實寫明以既有可執行項目組合驗證。
- [ ] 備份→還原→讀回一致。
- [ ] 連續兩次執行結果一致（可重複性）。
- [ ] 測試 ID 與 `TEST_BASELINE_HEAD.txt` 逐項比對：190 個全在，且無 `Skip`。
- [ ] 報告不得引用舊 `.audit/phase4-exit-e2e-20261112/` 當成 HEAD 證據；只能當歷史對照。
- [ ] 若發現 FAIL，只記錄並指向 03／04，不得在 07 修產品程式。

## Negative Tests

- [ ] 把 `NOT_RUNNABLE` 記成 PASS → 失敗。
- [ ] 只跑一次就宣稱可重複 → 失敗。
- [ ] 以舊報告代替 HEAD 實測 → 失敗。
- [ ] 測試 ID 少於 190 或含 Skip → 失敗（除非有核定理由與替代覆蓋）。
- [ ] AI 無 Key 卻產生假輸出 → 失敗。
- [ ] 把「已確認且有回答的問句」直接記成 PASS 而未實測 → 失敗。
- [ ] 以修改測試真值方式讓 F-03 通過 → 失敗。

## Evidence Required

- `.audit/<新目錄>/REPORT.md`、`run-console.txt`、DB 唯讀複本、文件複本。
- F-01／F-02／F-03 逐項狀態與截圖。
- F-03 九列矩陣與每一步的實際輸出。
- M0 E2E 證據。
- 測試 ID 比對輸出（missing／extra／skip）。

## Out of Scope

- 不修任何產品程式（若發現 FAIL，另開修復票或指向 03／04）。
- 不做 DOCX 模板功能。
- 不呼叫真實 Gemini（無 Key 即 NOT_RUNNABLE）。
- 不改黃金案例或評分規則。
