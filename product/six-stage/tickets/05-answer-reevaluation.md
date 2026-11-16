# T05：回答保存後選擇性重評（拒絕型別、不可覆寫）

**What to build:** 回答保存後，系統沿已建立的關聯算出**受影響尾鏈**（回答→問句→缺口→爭點→要件→候選），只把這條鏈上的項目標為需重評；未受影響者維持有效。重評產生**新 run**，舊 run 保留並記錄被誰取代。回答可為「已答」「拒絕回答」「未知」；拒絕如實保存且不得使缺口自動視為已覆蓋。已填答問句不得再寫入回答、不得被新批次覆寫。

**Blocked by:** T01（事實與候選識別碼）、T03（爭點與缺口）、T04（問句→缺口）

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] `answer_record.kind` 三態；`Refused` 保存原文，不計入缺口覆蓋；舊資料以 `Answered` 載入且不改寫。
- [ ] 保存回答**不**遞增案件 revision、**不**自動使全案分析過期（避免一題回答全案重算）。
- [ ] 新增 `reevaluation_scope`（append-only）：記錄本次受影響 `item_kind/item_id`、`reason`、`from_revision/to_revision`、`closed_at`；可由 API 列出。
- [ ] 只有尾鏈上的項目標 `NeedsReEvaluation`；無關項目不得被標記（以測試證明）。
- [ ] 承辦人可明示「此回答列為案件陳述」→ 追加陳述型來源（`source_kind=Statement`、`answer_ref`）→ revision＋1 → 沿用既有級聯（analysis／brief／question STALE、pending ai_operation Superseded）。
- [ ] 重評結果為新 run；舊 run 記 `superseded_by_run_id`；舊 element／gap 列不得 UPDATE／DELETE（DB trigger 驗證）。
- [ ] 已填答問句：再次 `answer.add`、重生、重構皆被拒；錯誤為 typed 且訊息可讀。
- [ ] AI 不得自動把回答轉成事實；轉換只能由承辦人明示動作，且落 `Asserted`（當事人陳述），不得落 `Corroborated`。保存回答本身不得使任何 `fact.kind` 變為 `KnownFact`（測試 `AnswerDoesNotPromoteToFact`）。
- [ ] 選擇性重評：`reevaluation_scope` 僅含尾鏈可達項目；尾鏈外項目維持有效（測試 `AnswerTriggersScopedReevaluation`、`VariantOnlyAffectsTail`）。
- [ ] 整合測試：回答一題→僅受影響缺口變需重評→重評產生新 run→舊 run 仍可讀→其他分析仍有效。
- [ ] 336 項測試 0 回歸。

**驗收證據入口**：`tests/Judicial3.Storage.Tests/QuestionStaleTests.cs`（不得退化）、`NegativeContractTests.cs`、新增 `AnswerKindTests.cs`／`ImpactSetTests.cs`／`MigrationV15Tests.cs`、`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`、`--six-stage-e2e`

**完成後可展示的行為**：一個案件有兩個爭點；回答只涉及第一個爭點的問句後，畫面顯示「受影響：爭點 A、要件 A2、缺口 G1」而爭點 B 仍為有效；按重評後出現新 run 且舊 run 可切換查看；對同一題再按記錄回答被拒；回答「拒絕回答」後，該缺口仍顯示待查且原文完整保留。
