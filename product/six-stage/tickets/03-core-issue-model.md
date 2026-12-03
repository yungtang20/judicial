# T03：核心爭點模型與要件／缺口連動

**What to build:** 新增第六階段缺口的「上游實體」：核心爭點。AI 由候選罪名與其要件狀態／反證產生爭點**草稿**（陳述、事實或法律類型、涉及要件、涉及罪名、依據引文）；承辦人確認、修正或自行新增後才生效。爭點與要件為多對多，一爭點可跨兩罪名；證據缺口必須連至少一個爭點。要件狀態變動時，只重算受影響爭點，舊版保留。

**Blocked by:** T02（要件已能對應法條與事實）

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] `core_issue`、`core_issue_element`、`core_issue_offense` 表存在且 append-only；無「以 UPDATE 改寫爭點文字」路徑。
- [ ] 爭點至少一筆要件關聯，否則拒收；跨罪名共用爭點只存一列、關聯多列。
- [ ] 爭點狀態四值（未調查／調查中／已釐清／仍矛盾）可轉移且每次轉移留痕（人、時間、依據）。
- [ ] `analysis_gap` 可連爭點（`analysis_gap_issue`）；未連爭點之新缺口標 `NeedsIssueLinking`，不得自動配對。
- [ ] 覆蓋率視圖：依爭點列出其要件狀態與缺口數；未詢問要件標 `NOT_ASKED`，不得顯示為已覆蓋。
- [ ] AI 不得改寫已確認爭點；重跑僅產生新草稿版本，舊版 `superseded` 保留。
- [ ] 契約層新增 `issues[]`（可選）與 `evidenceGaps[].issueKeys[]`；索引與 key 驗證失敗即整批拒收。
- [ ] 整合測試：兩個候選罪名共用同一爭點時，只產生一組必要提問（不得按罪名重複）。
- [ ] 336 項測試 0 回歸；新增測試全為虛構資料。

**驗收證據入口**：`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`（擴充）、新增 `Judicial3.Storage.Tests/IssueLinkTests.cs`、`tests/Judicial3.Ai.Tests/AiContractElementTests.cs`、`evaluation/round0/pipeline/analysis-contract.mjs`

**完成後可展示的行為**：一個虛構案件有「詐欺取財」與「侵占」兩個候選；畫面顯示一個共同爭點（例如「交付時是否即無返還意願」）同時連到兩罪名的三個要件，且只出現一組待問缺口；承辦人把爭點改為「仍矛盾」，歷史顯示前一狀態與修改人。
