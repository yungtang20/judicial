# T04：缺口→角色化問句（人工新增、AI 重構、重生護欄、追問）

**What to build:** 讓筆錄問句真的接在分析後面：可由**指定缺口**產生角色化問句草稿；問句記錄 `gap_refs[]`、`role_snapshot`、`purpose`、`origin`（`Ai`／`Manual`／`AiReframed`）與 `parent_question_id`。承辦人可自行新增問句（無缺口者須寫理由並標 `ManualNoGap`）；可要求 AI 重構自己輸入的問句（新增草稿，原問句一字不動）；只有**尚未填入任何回答**的問句可重新生成（舊草稿保留並標示被取代）；使用者主動要求追問不受次數限制。

**Blocked by:** T02（要件→法條）、T03（爭點與缺口歸屬）

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] 由缺口產生問句：輸入限該缺口的爭點、相關要件、來源引文與受詢人角色；模型不得引用輸入外事實；引文逐字定位失敗即整批中止。
- [ ] 每題落庫 `gap_refs[]`（至少 1，或 `ManualNoGap`＋理由）、`role_snapshot`（生成時角色，非事後推測）、`trigger`。
- [ ] 角色差異化：被害人／涉嫌人／證人／其他四類規則沿用 `QuestionPrompt`；無涉嫌人時不得產生嫌疑問句。
- [ ] 人工新增：`question.add` 可無 gap，但須 `reason`；`origin=Manual`。
- [ ] AI 重構：新命令 `question.reframe`；輸出為新草稿（`origin=AiReframed`、`parent_question_id=原`），原問句不變、不得回傳「取代後全文」；重構仍須逐字引文與人工確認。
- [ ] 重生護欄在 Application／Storage：`answer_count(questionId)=0` 才允許；否則 typed 拒絕（`QuestionHasAnswers`）。舊草稿標 `superseded_by` 保留。
- [ ] 追問：`trigger=UserRequestedFollowUp`、`parentQuestionId` 必填；無自動輪數上限；每次不得超過 12 題；不得自動觸發。
- [ ] 保留既有順序防線：開放式第一題每位受詢人唯一、須先標記提出，才能問其他題／記錄回答。
- [ ] 336 項測試 0 回歸；新增測試涵蓋「已填答重生被拒」「重構不改原問句」「無 gap 需理由」。

**驗收證據入口**：`tests/Judicial3.Ai.Tests/QuestionsPathTests.cs`、`QuestionReferencePolicyTests.cs`、`tests/Judicial3.Storage.Tests/OpeningQuestionTests.cs`、`QuestionStaleTests.cs`、新增 `QuestionLinkTests.cs`、`--six-stage-e2e`

**完成後可展示的行為**：從「交付時返還意願不明」缺口，分別產生被害人版與涉嫌人版問句；把承辦人自打的「你當時有還錢嗎？」按重構，出現一個較中立的草稿且原句仍在；該題填過回答後再按重生，系統明確拒絕並顯示原因。
