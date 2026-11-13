# 03: 批次詢問計畫 — 多重程序身分、詢問場次、待查覆蓋

**What to build:** 讓 `questions.generate` 從「通用中立題」變成可分批執行、可追溯身分與場次的詢問計畫，並修正「來源修訂後問句不轉 STALE」的既有缺口。

1. **多重程序身分**：同一人可同時或多階段具不同身分（例如被害人＋告訴人、先證人後犯罪嫌疑人）。以 `participant_role_assignment` 表達多筆指派：
   `assignment_id`、`participant_id`、`case_id`、`role_code`、`sequence`、
   `effective_from`、`effective_to`（nullable）、
   `basis_kind`（`Event`／`Statement`／`ProcedureOrder`／`Manual`）、`basis_ref`、
   `recorded_at`、`note`、`supersedes_id`（nullable）。
   **不得**用互斥單值強迫使用者擇一；**不得**有「一人一角色」唯一約束。
2. **詢問場次**：`inquiry_session` 綁定 `participant_id`、`role_assignment_id`、`procedure_kind`（`Interview`／`Interrogation`／`Statement`）、`started_at`、`ended_at`、`location`、`interviewer`、`source_revision`、`status`。
   **權利告知**只能人工記錄：`notice_kind`、`notice_text`、`notice_recorded_at`、`notice_recorded_by`。AI 不得產生或補寫。
3. **問句擴充**：`question` 新增 `source_revision`（nullable，舊資料可回填）、`origin`（`Manual`／`Ai`／`Legacy`）、`inquiry_session_id`。每題另有 `purpose`、`pendingCheck`、`sourceRef`、`targetRole`、`batchNo`。
4. **四來源**：案情事實、要件缺口、受理詢問項目、手動規則。
5. **分批與覆蓋**：單次產生上限 12 題（沿用），可多次分批；以 `pending_check` 與 `pending_check_coverage` 追蹤每個待查事項被哪題覆蓋、是否已取得回答、是否仍不足。
6. **法源誠實**：113 函僅有二手轉錄，`legal_source.source_status = UnverifiedTranscript`；其 5 項只能標為「候選詢問清單」，**不得**標成已驗證的法定必問規則。
7. **問句 STALE 修正**：
   - 放寬 `question_review_transition`：允許 `Draft → Confirmed / Rejected / Stale`、`Confirmed → Stale`；不得 `Stale → Confirmed`。
   - 來源 append 時，將「有來源連結且 `source_revision < 新 revision`」的 `Draft`／`Confirmed` 問句標 `Stale`。
   - 無來源連結的手動問句不受影響。
   - 標 `Stale` 不得刪除既有回答；UI 顯示「問句已過期，回答仍保留」。

**本票擁有資料結構**：`participant_role_assignment`、`inquiry_session`、`question_plan_item`、`pending_check`、`pending_check_coverage`；以及 `question` 的 additive 欄位與 review trigger 調整。

**Blocked by:** 01

**Status:** blocked

## Demo Path

虛構案含同一人同時具「被害人＋告訴人」、另一人先證人後犯罪嫌疑人 →
建立多重身分（各有 `effective_from` 與 `basis_ref`）→
建立證人場次 S1（人工記錄權利告知）→ 產生第一批（≤12 題）→ 記錄回答 →
因案情發展新增犯罪嫌疑人角色（`basis_kind = Event`）→ 建立嫌疑人場次 S2（另一份權利告知）→
產生第二批 → 畫面同時保留 S1／S2 的身分、問答、程序紀錄 →
新增來源修訂 → 受影響問句 `STALE`，S1／S2 回答仍可讀。

## Acceptance Criteria

- [ ] 同一 participant 可同時具多個 role assignment；不得有「只能一個角色」的唯一約束。
- [ ] 角色代碼至少支援：被害人、告訴人、證人、關係人、犯罪嫌疑人、其他。
- [ ] 每筆角色指派有 `effective_from`；可有 `effective_to`；`effective_to` 不得早於 `effective_from`。
- [ ] 每筆角色指派有 `basis_kind` 與非空 `basis_ref`；不得只靠自由文字。
- [ ] 可查「某時間點的有效身分」與完整歷程。
- [ ] 關係人不得被自動當成犯罪嫌疑人。
- [ ] 同一 participant 的兩個角色可各自對應不同 `inquiry_session`。
- [ ] 每個 `inquiry_session` 的 `role_assignment_id` 必須屬於同一 participant／case。
- [ ] 問答可追溯「當時身分＋場次」；舊場次不被新身分覆蓋。
- [ ] 權利告知欄位只能人工寫入；`notice_recorded_by` 非空；AI 無寫入路徑。
- [ ] 單次產生 ≤12 題；超過則拒絕並提示分批。
- [ ] 可多次分批；`batchNo` 可區分。
- [ ] 每題必有 `purpose`、`pendingCheck`、`sourceRef`、`targetRole`、`inquirySessionId`；缺一拒絕寫入。
- [ ] 待查覆蓋表可回答：每個 `pending_check` 被哪些題覆蓋、是否已回答、是否仍不足。
- [ ] 113 函項目顯示「未驗證轉錄／候選清單」，不得顯示「法定必問」。
- [ ] 問句不含預設有罪、誘導或答案暗示；逐題中立性檢核。
- [ ] 每題可記錄否認／拒絕／不記得／反證（與 04 銜接）。
- [ ] 矛盾時顯示建議追問，由人工決定；不得自動新增問句或回答。
- [ ] 不適用程序不得強制套用（例如無告訴權人時不產生告訴必問項）。
- [ ] 來源 revision 變更 → 受影響問句 `STALE`；回答歷史保留。
- [ ] 無來源連結的手動問句 → 不受來源修訂影響。
- [ ] AI 產生的問句 `origin = Ai`；人工為 `Manual`；舊資料為 `Legacy`，不得猜測。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 手動 `question.add` 維持可用。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 對同一人新增第二個角色 → 成功（不得被唯一約束擋下）。
- [ ] 角色 `effective_to < effective_from` → 拒絕。
- [ ] 缺 `basis_ref` 的角色指派 → 拒絕。
- [ ] `inquiry_session` 綁到別人的 role assignment → 拒絕。
- [ ] 企圖把關係人自動升級為犯罪嫌疑人 → 失敗。
- [ ] AI 企圖寫入權利告知 → 無路徑／被拒。
- [ ] 單批 13 題 → 拒絕並提示分批。
- [ ] 缺 `pendingCheck` → 拒絕。
- [ ] 誘導句（「你是不是承認…」）→ 檢核失敗。
- [ ] 113 函被標 `Verified` → 失敗。
- [ ] 無告訴權人卻產生告訴必問項 → 失敗。
- [ ] 來源修訂後，已確認且有回答的問句仍為 `Confirmed` → 失敗。
- [ ] 來源修訂後，無來源連結的手動問句被誤標 `Stale` → 失敗。
- [ ] `Confirmed → Stale` 被 trigger 擋下 → 失敗（代表修正未生效）。
- [ ] 系統自動補回答 → 無此路徑。

## Evidence Required

- 多重身分畫面（同一人兩個角色＋生效時間＋依據）。
- 兩個詢問場次與各自權利告知紀錄。
- 同一人 S1／S2 的問答與程序紀錄對照。
- 兩批問句與待查覆蓋表。
- 中立性檢核逐題紀錄。
- 113 函標示截圖。
- 來源修訂前後問句狀態與回答筆數（回答不得減少）。
- 測試 ID diff。

## Out of Scope

- 不自動記錄回答。
- 不自動呼叫 AI 追問。
- 不建立法律見解資料庫。
- 不更動既有 `question.add` 的对外行為（只加欄位與狀態轉移）。
- 不建立完整身分管理子系統；只補足詢問所需契約。
- 不取得 113 函官方原件。
