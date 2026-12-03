# T02：構成要件↔法條版本↔事實 綁定（delta）

**What to build:** 在**既有**元素級分析上加三個鍵，不重寫引擎：每個要件落庫時帶 `article_key`（法規＋條＋項＋款）、`law_version_id`、`verification_status`（`VERIFIED`／`LEGAL_SOURCE_UNVERIFIED`），並可回指 `fact_id` 清單；`analysis_run.legal_source_digest` 改為本次引用法源快照的實際雜湊，不再固定 `null`。UI 在要件列顯示「法條版本／核驗狀態」與「事實連結或僅來源座標」。

**Blocked by:** T00（法源基準）、T01（事實與候選罪名識別碼）

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] `analysis_element` 落庫必帶 `article_key` 與 `law_version_id`；解析不到快照者寫 `LEGAL_SOURCE_UNVERIFIED` 並保留模型原字串，**不得**偽造條號或代填條文。
- [ ] `analysis_run.legal_source_digest` 由呼叫端實際計算（引用法源鍵＋版本＋條文雜湊之 canonical 排序後 SHA-256），Desktop 不再傳 `null`；既有 run 保留 `null` 並標 `legacy`。
- [ ] 要件可回指 `fact_id`（多對多）；未結構化者明確標「僅來源座標」，不得默示為已連結事實。
- [ ] 「條號待查」要件不得計入已核驗；報表與 UI 分開計算已核驗／未核驗。
- [ ] 契約層：`legalArticleKey` 為選用欄位，格式受限，非法格式整批拒收；解析失敗僅標 UNVERIFIED，不拒收整批。
- [ ] 遷移 v14→v15（或既有下一版）含資料保留與降級拒絕測試；336 項測試 0 回歸。
- [ ] 不新增任何未經人工核對的法條或裁判意旨；測試資料一律虛構。

**驗收證據入口**：`tests/Judicial3.Ai.Tests/AiContractElementTests.cs`、`QuoteLocatorTests.cs`、`tests/Judicial3.Storage.Tests/LegalSourceOperationTests.cs`、`QuoteVerificationTests.cs`、`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`、`evaluation/legal-sources/manifest.json`（`citationIndex` 語意）

**完成後可展示的行為**：打開一次分析，每個要件顯示「刑法第 339 條第 1 項／版本 2026-07-22／已核對」或「待核對（模型主張，查無快照）」；點要件可看到支持它的事實清單，或明示「僅有來源座標」；同一案件舊 run 仍顯示當時的法源摘要，不因新快照而變。
