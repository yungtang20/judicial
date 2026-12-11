# 05 移植計畫（Python → C#）

> **SUPERSEDED（2026-12-11，ADR-0013）**：Python→C# 移植路線已廢止。現行架構為 judicial 經 MCP adapter 調用 `legal-skills/` 權威 provider；本文件僅存歷史計畫，`MIGRATION.json` 封存於 provider `docs/`。

狀態：SUPERSEDED（原 ACTIVE）
權威機器可讀清單：`legal-skills/legal-skills-taiwan/docs/MIGRATION.json`（封存參照）
上位目標與關卡：`GOAL.md`、`ACCEPTANCE_CRITERIA.json`；目前狀態見 `PROGRESS.json`。本文件的階段完成不得單獨宣告 `GATE-09` 或產品完成。

## 1. 原則

1. **契約先行**：先定 C# 契約與測試，再移植實作。
2. **對照優先**：以 datasys 既有 pytest 輸出作為 golden fixture；Python 只產生離線 fixture，不成為執行期依賴。
3. **fail closed**：未移植或未驗證一律拒絕，不回傳預設值或推測結果。
4. **一次一個切片**：每個切片可獨立建置、測試、回滾。
5. **不移除舊實作**：C# 對照測試全綠且 Reviewer 核准前，Python 保持可用。

## 2. 階段

### P0 公開法源目錄與警察涵蓋圖（目前）

交付：

- `Judicial3.Legal` 專案（`LegalSkillLayout` 已於 ADR-0013 Phase 3 刪除）。
- `PublicSourceCatalog`：schema 驗證、重複 ID 拒絕、SHA256 fail closed。
- `CatalogIntegrity`：Python `verify_catalog` 對照（scope、kind 白名單、URL host、pcode、hash、事件日適用性）。
- `ProvenanceIntegrity`：PROVENANCE 檔案雜湊、來源計數、涵蓋圖統計與 basis 解析。
- `PoliceCoverageMap`：狀態驗證、PROVIDED 必須有 basis、basis 必須存在於目錄、載入 `additional_areas`。
- `Judicial3.Legal.Tests`：法源快照、涵蓋圖一致性、雜湊篡改、無 basis、私有目錄 guard、provenance 漂移。
- `legal-skill/`：SKILL.md、references、公開快照、private descriptor、vendor mwg、`AGENT_TASKS.json`、`MIGRATION.json`。

驗收：

```powershell
cd D:\工作用\judicial\judicial3-product
dotnet build src\Judicial3.Legal\Judicial3.Legal.csproj -c Release
dotnet test tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj -c Release
```

狀態：2026-11-28 完成 P0 對照校正；Legal 測試 30 項、方案測試 406 項全過。PoliceCoverage 的固定項目集合與 checkpoint 呈現仍屬 P1/P2 `Police.Review`。

### P1 詐欺／債務主切片與事證追溯

| Python | C# 目標 | 對照測試 |
|:--|:--|:--|
| `source_check.py` | `Sources.SourceCheck` | `test_antiexamples_1_to_5.py` |
| `provider_gateway.py` | `Providers.Gateway` | `test_provider_gateway_security.py`、`test_provider_structured_output.py` |
| `model_interface.py` | `Providers.ModelInterface` | `test_provider_structured_output.py` |
| `fraud_debt_analysis.py` | `Analysis.FraudDebtAnalyzer`（PARTIAL） | `test_portable_contract.py`、`test_product_slice_fraud_debt_12_items.py`、`FraudDebtAnalysisTests` |
| `fraud_debt_questions.py` | `Questions.QuestionPlanner`（PARTIAL） | `test_portable_contract.py`、`FraudDebtAnalysisTests` |
| `fraud_debt_questions.py::process_answer_and_followup` | `Interview.FollowUpEngine`（PARTIAL） | `FollowUpEngineTests`（25 項） |
| `traceability.py` | `Trace.TraceGraph`（PARTIAL） | `test_portable_contract.py`、`FraudDebtAnalysisTests` |
| `rights_guard.py` | `Interview.RightsGuard`（PARTIAL） | `FollowUpEngineTests` |
| `police_review.py` | `Police.ProcedureReview`（PARTIAL） | `test_police_review.py`、`PoliceReviewTests`、`PoliceCatalogCrossCheckTests` |
| `police_powers_screen.py` | `Police.PolicePowersScreen`（PARTIAL，P2） | `test_police_powers_screen.py`、`PoliceReviewTests`、`PoliceCatalogCrossCheckTests` |
| `source_check.py::verify_law_history` | `Sources.LawHistory`（PARTIAL） | `test_law_snapshot.py`、`LawHistoryTests` |

驗收：`WITHHELD`、三值邏輯、權利暫停、跨案件拒絕、trace 雙向查詢、`RULE_MODE_NOT_AI` 語意一致。

已交付子集（2026-11-28 `FOLLOWUP-001`）：`Interview.FollowUpEngine`、`Interview.FollowUpContract`、`Interview.RightsGuard`。
回答分類（空白／權利行使／不確定／否認／明確陳述）驅動；停止條件為權利行使、空白回答、無待釐清要件、輪次上限、重複問句；歷史只追加，草稿一律 `UNAPPROVED_RESEARCH_DRAFT` 與 `WITHHELD`，回答僅記為 `UNVERIFIED_STATEMENT`。

已交付子集（2026-11-28 `FOLLOWUP-UI-001`）：`Application.FollowUp.FollowUpApplication`、schema v18（`follow_up_session`／`element`／`draft`／`answer`／`event`）、Desktop `followup.*` 命令與詢問頁籤面板。
初輪草稿由要件缺口提案（`FollowUpEngine.Propose`），無回答亦可落庫；草稿、回答與事件於同一交易寫入，還原時驗證雜湊與事件，任何不一致 fail closed。資料表與觸發器只允許追加，草稿僅能由 `PendingReview` 經人工審查更新處置與文字。
未交付：AI 初始問句、法律適切性審查（`FOLLOWUP-REVIEW-001`）。

已交付子集（2026-11-28 `ANALYSIS-QUESTIONS-001`）：`Analysis.FraudDebtCatalog`／`FraudDebtAnalyzer`、`Analysis.EvidenceInvalidation`、`Trace.TraceGraph`、`Questions.QuestionPlanner` 與 `Ai.QuestionPrompt` 要件／缺口覆蓋清單。
要件結論固定 `NOT_DETERMINED`、候選與法律結論 `WITHHELD`；呼叫端自稱事實與證據方向不得升格為已證實要件；未覆蓋要件列缺口；問句草稿為 `UNAPPROVED_RESEARCH_DRAFT`。未完成：Python golden fixture 逐欄對照、Desktop 呈現與法律適切性審查。

已交付子集（2026-11-28 `POLICE-001`）：`Police.ProcedureReview`、`Police.PolicePowersScreen`。
程序檢查點只回 `HUMAN_REVIEW_REQUIRED`；警權 13 項檢查固定 `RESEARCH_ONLY`／`NOT_PERMITTED`、嚴格版本 `2011-04-27`，引註以公開目錄 SHA256 與逐字子字串交叉驗證。`C0010001:232`–`242` 已於 2026-11-29 收錄公開目錄，cross-check 測試不再保留未目錄化例外（GAP-019 已關閉）。未完成：Python golden fixture、法律審查。

### P2 警察程序、法源快照與來源比對

`law_snapshot`、`law_refresh`、`law_impact`、`fraud_confession`、`money_laundering_review`、`special_fraud_amount`、`interview_replay`（`police_powers_screen` 已於 `POLICE-001` 交付）。

驗收：版本切換（2016-12-28 / 2024-07-31 等）不得混用欄位；未遂、行為時法、刑度維持人工。

已交付子集（2026-11-28 `LAW-REFRESH-001`）：`Sources.LawSnapshot`（import／lookup／diff／feed digest）、`Sources.LawRefresh`（注入 `HttpClient`、候選不覆寫 baseline）、`Sources.LawImpact`（以 `ImpactTargetRegistry` 對照研究目標；警權檢查點已補並由 `PoliceCatalogCrossCheckTests` 核對）。
`test_law_snapshot.py` 另含 `law-history`（`source_check.verify_law_history`）案例，已移植為 `Sources.LawHistory`（`LAW-HISTORY-001`，6 項測試）；只驗證呼叫端提供的官方回應，不自行連外。官方端點未實測；事件日適用性維持 `NOT_VERIFIED`，法律影響只作人工分流，不宣告規則變更。

### P3 其他案類、DOCX 與工具

`account_provision_review`、`follow_harassment_review`、`aggravated_fraud`、`fraud_debt_documents`、`contract_validation`、`judgment_verification`、`catalog_crosscheck`、`provider_cli`。

驗收：DOCX 只產研究草稿、不覆寫既有檔、不宣稱正式筆錄；其他案類逐案查證，不套用詐欺結果。

### P4 CLI 對照與正式替換

`cli.py`、`provider_live_synthetic_probe.py`、封裝與切換。

驗收：

1. C# 版本通過所有對照 fixture。
2. `legal-skills-taiwan` CLI 的命令與輸出契約由 C# 提供或有明確替代。
3. 一次完整離線驗收；Reviewer 簽核。
4. 才可將 Python 版標為封存；不得刪除歷史。

## 3. 對照 fixture 政策

- 產生器：`D:\工作用\legal-skills\.local\dev-venv\Scripts\python.exe`。
- 格式：`judicial3-product/tests/Judicial3.Legal.Tests/Fixtures/<module>/*.json`。
- 內容只含虛構資料；不得含真實案件、私有快取、Provider 原始輸出。
- fixture 必須附 `PROVENANCE.json`：Python 版本、指令、日期、輸入雜湊。
- C# 測試只讀 fixture，不執行 Python。

## 4. 切換與回滾

| 動作 | 前置條件 | 回滾 |
|:--|:--|:--|
| 啟用 C# 模組 | 對照測試全綠 + Reviewer | 切回舊路徑（feature flag 或組態） |
| 停用 Python 模組 | 同一功能 C# 已驗收 + 一週觀察 | 保留 Python 封存，可重建 |
| 封存 datasys | P4 完成 | 從 Git 歷史還原；不移除歷史 |

不得以「離線測試通過」單獨作為切換依據；法律語意、資料安全、正式勤務須分別審核。

## 5. 目前狀態

| 階段 | 狀態 | 備註 |
|:--|:--|:--|
| P0 | 對照校正完成 | 建置成功；99 項 Legal 測試、492 項方案測試全過；provenance RESULT PASS |
| P1 | 進行中（部分） | 已交付 `Interview.FollowUpEngine`／`RightsGuard`（FOLLOWUP-001／UI-001）、`Analysis`／`Trace`／`Questions`（ANALYSIS-QUESTIONS-001）、`Police.ProcedureReview`（POLICE-001）、`Sources.LawHistory`（LAW-HISTORY-001）；其餘 P1 模組 PENDING |
| P2 | 進行中（部分） | 已交付 `Sources.LawSnapshot`／`LawRefresh`／`LawImpact`（LAW-REFRESH-001）與 `Police.PolicePowersScreen`（POLICE-001）；其餘 P2 模組 PENDING |
| P3 | PENDING | 依賴 P2 |
| P4 | PENDING | 依賴 P3 |

## 6. 每個切片的完成定義

- [ ] `MIGRATION.json` 狀態更新。
- [ ] C# 契約與 fail closed 行為有測試。
- [ ] 對照 fixture 與 Python 輸出一致（允許明確列出的差異）。
- [ ] 無真實案件、私有資料、Provider 原始輸出進入 fixture。
- [ ] Reviewer 獨立驗證。

## 7 驗證紀錄

| 日期 | 指令 | 結果 | 執行者 |
|:--|:--|:--|:--|
| 2026-11-28 | `dotnet build tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj -c Release` | 0 warnings、0 errors | Qoder |
| 2026-11-28 | `dotnet test tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj -c Release` | 7 passed、0 failed | Qoder |
| 2026-11-28 | `dotnet build Judicial3.sln -c Release` | 建置成功；1 個既有 WindowsBase 警告、0 errors | Qoder |
| 2026-11-28 | `dotnet test Judicial3.sln -c Release --no-build` | 406 passed、0 failed（Legal 30） | Qoder |
| 2026-11-28 | `ProvenanceIntegrity.Verify(legal-skill)` | 5 catalogs、66 rows、62 unique ids、RESULT PASS | Qoder |
| 2026-11-28 | `dotnet test Judicial3.sln -c Release`（FOLLOWUP-001） | 431 passed、0 failed（Legal 55、Domain 12、Storage 200、Ai 130、Privacy 15、Architecture 13、TemplateCheck 6） | Qoder |
| 2026-11-28 | `dotnet test ... --filter FullyQualifiedName~FollowUpEngineTests` | 25 passed、0 failed | Qoder |
| 2026-11-28 | `dotnet test Judicial3.sln -c Release`（FOLLOWUP-UI-001） | 444 passed、0 failed（Legal 62、Domain 12、Storage 206、Ai 130、Privacy 15、Architecture 13、TemplateCheck 6） | Qoder |
| 2026-11-28 | `dotnet test ... --filter FullyQualifiedName~FollowUp`（Storage） | 6 passed、0 failed | Qoder |
| 2026-11-28 | `node --test tests/followup-ui.test.cjs` | 3 passed、0 failed | Qoder |
| 2026-11-28 | `dotnet build src\Judicial3.Legal\Judicial3.Legal.csproj -c Release --nologo`（LAW-REFRESH-001） | 0 warnings、0 errors | Qoder |
| 2026-11-28 | `dotnet test tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj -c Release --nologo --no-build` | 69 passed、0 failed（含 6 項新測試與 Python diff fixture） | Qoder |
| 2026-11-28 | `dotnet test Judicial3.sln -c Release --nologo`（LAW-REFRESH-001） | 452 passed、0 failed（Legal 69、Storage 206、Ai 130、Privacy 15、Architecture 14、Domain 12、TemplateCheck 6） | Qoder |

> 由實際執行者填寫；未執行不得寫「通過」。