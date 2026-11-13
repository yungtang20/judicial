# 03: 批次詢問計畫 — 多重程序身分、受理候選清單、待查覆蓋追蹤

**What to build:** 讓 `questions.generate` 從「通用中立題」變成可分批執行的詢問計畫。

1. **多重程序身分**：同一人可同時或多階段具不同身分（例如被害人＋告訴人、先證人後犯罪嫌疑人）。以 `participant_role_assignment` 表達多筆指派（`participant_id`、`role_code`、`sequence`、`note`、`source_ref`），**不得**用互斥單值強迫使用者擇一。
2. **四來源**：案情事實、要件缺口、受理詢問項目、手動規則。
3. **每題欄位**：`purpose`、`pendingCheck`、`sourceRef`、`targetRole`、`batchNo`。
4. **分批與覆蓋**：單次產生上限 12 題（沿用），但可多次分批；以 `pending_check` 與 `pending_check_coverage` 追蹤每個待查事項被哪題覆蓋、是否已取得回答、是否仍不足。
5. **法源誠實**：113 函僅有二手轉錄，`legal_source.source_status = UnverifiedTranscript`；其 5 項只能標為「候選詢問清單」，**不得**標成已驗證的法定必問規則。

**本票擁有資料結構**：`participant_role_assignment`、`question_plan_item`、`pending_check`、`pending_check_coverage`。

**Blocked by:** 01

**Status:** blocked

## Demo Path

虛構案含同一人同時具「被害人＋告訴人」、另一人先證人後犯罪嫌疑人 → 建立多重身分 → 批次產生第一批（≤12 題）→ 顯示每題目的／待確認／依據／對象身分 → 待查覆蓋表顯示哪些已覆蓋、哪些未覆蓋 → 再產生第二批補足 → 記錄一題「否認」→ 顯示矛盾與建議追問 → 新增來源修訂 → 受影響問句 `STALE`。

## Acceptance Criteria

- [ ] 同一 participant 可同時具多個 role assignment；不得有「只能一個角色」的唯一約束。
- [ ] 角色代碼至少支援：被害人、告訴人、證人、關係人、犯罪嫌疑人、其他。
- [ ] 角色指派保留歷程（sequence）；可查目前有效身分與歷史。
- [ ] 關係人不得被自動當成犯罪嫌疑人。
- [ ] 單次產生 ≤12 題；超過則拒絕並提示分批。
- [ ] 可多次分批；`batchNo` 可區分。
- [ ] 每題必有 `purpose`、`pendingCheck`、`sourceRef`、`targetRole`；缺一拒絕寫入。
- [ ] 待查覆蓋表可回答：每個 `pending_check` 被哪些題覆蓋、是否已回答、是否仍不足。
- [ ] 113 函項目顯示「未驗證轉錄／候選清單」，不得顯示「法定必問」。
- [ ] 問句不含預設有罪、誘導或答案暗示；逐題中立性檢核。
- [ ] 每題可記錄否認／拒絕／不記得／反證（與 04 銜接）。
- [ ] 矛盾時顯示建議追問，由人工決定；不得自動新增問句或回答。
- [ ] 不適用程序不得強制套用（例如無告訴權人時不產生告訴必問項）。
- [ ] 來源 revision 變更 → 受影響問句 `STALE`。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 手動 `question.add` 維持可用。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 對同一人新增第二個角色 → 成功（不得被唯一約束擋下）。
- [ ] 企圖把關係人自動升級為犯罪嫌疑人 → 失敗。
- [ ] 單批 13 題 → 拒絕並提示分批。
- [ ] 缺 `pendingCheck` → 拒絕。
- [ ] 誘導句（「你是不是承認…」）→ 檢核失敗。
- [ ] 113 函被標 `Verified` → 失敗。
- [ ] 無告訴權人卻產生告訴必問項 → 失敗。
- [ ] 來源修訂後問句未轉 STALE → 失敗。
- [ ] 系統自動補回答 → 無此路徑。

## Evidence Required

- 多重身分畫面（同一人兩個角色＋歷程）。
- 兩批問句與待查覆蓋表。
- 中立性檢核逐題紀錄。
- 113 函標示截圖。
- STALE 前後狀態。
- 測試 ID diff。

## Out of Scope

- 不自動記錄回答。
- 不自動呼叫 AI 追問。
- 不建立法律見解資料庫。
- 不更動既有 `question.add` 行為。
- 不取得 113 函官方原件。
