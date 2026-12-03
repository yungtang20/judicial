# TICKET_INDEX｜六階段重構票券索引（草稿，未發布）

- 日期：2026-11-16｜狀態：**本地草稿，待使用者核准後才發布**
- 追蹤器：GitHub Issues 已可用（`yungtang20/judicial1`，標籤 `ready-for-agent`、`wayfinder:task`、`wayfinder:grilling`）。依指示本輪**不建立正式 Issue**；本目錄即本地草稿（依 Matt `/to-tickets` 本地檔案模式；本專案既有規劃目錄慣例為 `product/gold/`、`product/rea/`，故新增 `product/six-stage/`，不覆寫舊文件）。
- 規格：`SIX_STAGE_SPEC.md`｜計畫：`SIX_STAGE_REFACTOR_PLAN.md`｜稽核：`CURRENT_STATE_AUDIT.md`｜對照矩陣：`ACCEPTANCE_AND_TEST_MATRIX.md`

## 1. 票券一覽

| 票 | 優先 | 標題 | Blocked by | 是否改產品程式 |
|---|---|---|---|---|
| T00 | P0 | 證據與法源基準凍結（六階段主題） | 無（可立即開始） | 否（文件／資料） |
| T01 | P1 | 事實分類、報案人主張分離與候選罪名可追溯 | T00 | 是 |
| T02 | P1 | 構成要件↔法條版本↔事實 綁定（delta） | T00、T01 | 是 |
| T03 | P1 | 核心爭點模型與要件／缺口連動 | T02 | 是 |
| T04 | P2 | 缺口→角色化問句（人工新增、AI 重構、重生護欄、追問） | T02、T03 | 是 |
| T05 | P2 | 回答保存後選擇性重評（拒絕型別、不可覆寫） | T01、T03、T04 | 是 |
| T06 | P3 | 六階段端到端驗證與法律品質報告 | T01–T05 | 是（僅測試劇本） |

**與使用者原七個方向的對應**

| 原方向 | 處置 | 理由 |
|---|---|---|
| T00 現有架構及基準盤點 | **保留**，但內容限定為「證據與法源基準凍結」 | 架構盤點已由本次稽核完成；剩下的是法源基準與競品證據處置（`EVIDENCE_MISSING_LOCAL` 決策） |
| T01 事實與候選罪名可追溯 | **保留並擴充** | 加入「報案人主張分離」與修復 `candidate_offense` 可達性 |
| T02 候選罪名與構成要件分析 | **縮小為 delta** | 分析引擎已完成且有測試證據；只缺法條版本與事實綁定 |
| T03 要件／爭點／缺口連動 | **保留** | 核心爭點 0→1 |
| T04 缺口→角色化問句 | **保留** | 加人工新增、AI 重構、重生護欄、追問 |
| T05 回答後重評 | **保留** | 目前完全不存在 |
| T06 六階段端到端驗證 | **保留** | 現有 E2E 未含爭點／缺口狀態／回答後重評 |

**實際需要幾張**：7 張（T00–T06）；其中 **6 張會改產品程式**，T00 只產出文件與凍結紀錄。原七個方向無新增、無刪除，但 T02 大幅縮小、T00 重新定位。

## 2. 已完成、不開票（避免重工）

元素級分析契約與儲存、引文逐字定位、每次外傳預覽／確認／票據／稽核、角色化問句契約、開放式第一題與回答 append-only、來源修訂 STALE 級聯、法源離線快照與 28 項法源操作測試、Round 0 評測管線與鎖版閘門、隱私假名化邊界、架構門禁、備份還原、UI E2E 接縫。詳見 `CURRENT_STATE_AUDIT.md` 第 2 節 A1–A16（逐項附測試）。

## 3. 可立即開始與依賴

- **立即可開始**：T00。T01 可與 T00 平行起草（只新增表與命令，不動法源欄位），但**收票前須取得 T00 的凍結紀錄**。
- **依賴鏈**：T00 → T01 → T02 → T03 → T04 → T05 → T06（T02 另依賴 T01；T04 依賴 T02；T05 依賴 T01、T03、T04）。
- **不得成為依賴**：工具升級、競品逆向、UI 美化、全面重構、資料庫替換。

## 4. 每票的驗收證據（摘要；逐票詳見 `tickets/`）

| 票 | 主要證據入口 |
|---|---|
| T00 | `evaluation/legal-sources/manifest.json`（唯讀，SHA-256 已重算）；`APPROVAL_RECORD_*`；`M0–M3`、`product/rea` 之 `EVIDENCE_MISSING_LOCAL` 登錄表；`LEGAL_BASELINE_REGISTER.md`、`EVIDENCE_DISPOSITION.md`、`GOVERNANCE_FREEZE_DECISION.md`、`LEGAL_METHOD_MAPPING.md` |
| T01 | `dotnet test tests/Judicial3.Storage.Tests`（`MigrationAndGuardTests` 斷言更新＋新增 `CandidateOffenseTests`）；`tools/Judicial3.SourceCheck`；`--phase4-e2e` |
| T02 | `AiContractElementTests`（擴充正負例）；`QuoteLocatorTests`；`LegalSourceOperationTests`；`FictionalAnalysisFlowTests` |
| T03 | 新增 `Judicial3.Storage.Tests/IssueLinkTests.cs`；`FictionalAnalysisFlowTests` 擴充 |
| T04 | 新增 `QuestionLinkTests`；`QuestionReferencePolicyTests` 擴充；`--six-stage-e2e` |
| T05 | 新增 `AnswerKindTests`、`ImpactSetTests`、`MigrationV15Tests`；`QuestionStaleTests` 不得退化 |
| T06 | `tools/Judicial3.UiHarness --six-stage-e2e`（產出 `evidence-six-stage.json`）；`ROUND_8_BASELINE.md` 格式之多取樣評測；`lock-check.mjs` PASS |

## 5. 使用者決策狀態

`CURRENT_STATE_AUDIT.md` 第 7 節 D1–D9 已由使用者拍板：D1／D3／D4／D5／D6／D7 採建議；D2 修訂為「回答只升到陳述層級、不得成為已證事實」；D8 修訂為「標 `EVIDENCE_MISSING_LOCAL`，非永久不存在」；D9 維持本地票券、不發布 Issue。落地對照見 `SIX_STAGE_SPEC.md` §0。
