# ACCEPTANCE_AND_TEST_MATRIX｜六階段驗收與測試對照矩陣

- 日期：2026-11-16｜狀態：草稿（待使用者核准）
- 原則：測試只斷言**外部可觀察行為**（契約 JSON、落庫關聯、讀回視圖、被拒操作與錯誤型別）；不測私有方法、不測排版、不測 SQL 字串。
- 無網路、無 API Key、獨立暫存 DB 必須可重跑；需要真 provider 的步驟另標 `NOT_RUNNABLE`，不得以假通過代替。

## 0. 名詞使用規則（避免把未審核案例稱黃金案例）

| 標籤 | 只可用於 | 不可用於 |
|---|---|---|
| **已核定黃金案例** | 檔案內 `humanReviewStatus=APPROVED` **且** 有對應 `APPROVAL_RECORD_*` 條目：`GOLD_CASES_v1.0`（GC-01～07）、`GOLD_CASES_v0.2`（GC-01～10，2026-11-11 追加核定） | `FRAUD_CASES_v0.1`、`INTERVIEW_CASES_DRAFT_v0.1`、任何 `runs/*`、本計畫新撰測資 |
| **工程樣本（未經人工審定）** | `FRAUD_CASES_v0.1`（`NOT_REVIEWED`）、`INTERVIEW_CASES_DRAFT_v0.1`（`DRAFT_NOT_HUMAN_REVIEWED`） | 不得簡稱「黃金」 |
| **模型輸出紀錄** | `evaluation/round0/runs/**`（含 Round 8） | 不得當正確答案或法律標準 |
| **競品觀察** | `M2_research`（DOCUMENTED／UNKNOWN）、`M3_observations`（NOT_VERIFIED）、`product/rea`（EXP 系列） | 不得當正確法律標準；不得重建原文 |
| **自主設計** | 本目錄六階段定義與 Ticket | 不得宣稱已由競品驗證 |

> `GOLD_CASES_v0.2.documentKind` 仍寫「送核定草案；核定前 v1.0 仍為生效黃金案例」，與其 `status=APPROVED` 不一致；`SCORING_LOCK_v1.1.caseSet.approvedFile` 仍指 v1.0。兩項在 T00 凍結決議前，不得以 v0.2 作「全案鎖版」比較；引用時須註明此限制。凍結決議見 `GOVERNANCE_FREEZE_DECISION.md`（本輪計分只用 v1.0＋v1.1）。
>
> **證據標記**：競品 A／B／C、EXP-02 完整輸出、六階段舊產出均標 `EVIDENCE_MISSING_LOCAL`（**本機查無，不代表客觀不存在**）；不得寫成「永久不存在」。見 `EVIDENCE_DISPOSITION.md`。

## 1. 必備情境矩陣（使用者指定 7 項）

| # | 情境 | 現況 | 期望行為（可觀察） | 自動測試位置 | 人工檢查點 | 判定標準 | 票 |
|---|---|---|---|---|---|---|---|---|
| V1 | 原始案件分析 | 部分：事實→分析→問答可走；爭點與關聯缺 | 同一案件走完六階段；每段畫面可展開上游依據；DB 可由下游追到上游識別碼 | `FictionalAnalysisFlowTests`（擴充 `SixStageTraceability`）＋`--six-stage-e2e` | 法源核對、要件是否忠實 | 六段皆有可追溯鍵；無孤兒節點 | T01–T06 |
| V2 | 單一關鍵事實變因 | 缺 | 只改一個事實→受影響集合僅含該事實下游；其餘分析仍有效；新 run 產生且舊 run 可讀 | 整合測試（`VariantOnlyAffectsTail`）＋`--six-stage-e2e` | 變因是否為法律上關鍵 | 非下游項目 0 個被標過期；舊 run 仍可讀 | T05、T06 |
| V3 | 事實不足的案件 | 部分：契約可回 unknown；缺口無狀態 | 不補造事實；要件 Unknown；缺口標 `NO_EVIDENCE`；必要時 `NOT_ASKED`；UI 明示「資料不足」 | `AiContractElementTests`（既有負例）＋新增 `InsufficientFacts` 整合測試 | 是否過度推論 | 無新增未經來源支持之事實；狀態與 UI 一致 | T02、T03、T06 |
| V4 | 多罪名競合或區別 | 部分：1–4 候選可產生；爭點未去重 | 共用爭點只一列、只一組必要提問；差異事項各自成題；候選互不覆寫 | 新增 `IssueLinkTests.MultiOffenseSharesSingleIssue`＋整合測試 | 罪名區別是否正確 | 共用爭點 count=1；差異問句可指回各自要件 | T01、T03、T06 |
| V5 | 筆錄回答後的分析更新 | **缺** | 存回答→列出受影響尾鏈→只重評該鏈→新 run；舊 run 保留 | 新增 `ImpactSetTests`＋整合測試（`AnswerTriggersScopedReevaluation`） | 重評是否過寬或過窄 | 無關項目 0 個被重評；受影響項目全部有新版本 | T05、T06 |
| V6 | 已填寫問答不被覆蓋 | 部分：回答 append-only 已測；問句無護欄 | 已填答問句之重生／重構／再次作答皆被拒；原始問答仍可讀；重構版本另存 | `OpeningQuestionTests`（既有）＋新增 `QuestionLinkTests.AnsweredQuestionCannotRegenerate`／`ReframeDoesNotMutateOriginal` | 拒絕訊息是否可理解 | 被拒操作 0 筆寫入；原列 byte 不變 | T04、T05、T06 |
| V7 | 無法核實法律來源時的處理 | 部分：manifest 有 UNVERIFIED 語意；產品未接 | 顯示「待核對」；不計入已驗證；不代填條文；不中斷本機作業；不得標「已驗證」 | `LegalSourceOperationTests`（既有 28）＋新增 `UnverifiedCitationIsNotPromoted` | 人工核對紀錄 | UNVERIFIED 狀態可從 UI 與 DB 兩處查得；無自動升格 | T00、T02、T06 |

## 1.1 使用者指定必驗場景（逐項須同時有「DB 狀態／操作結果／UI」三層證據）

| # | 必驗場景 | 對應 V | 具體可觀察判定 |
|---|---|---|---|
| S1 | 疑似詐欺、證據尚未補齊 | V3、V7 | 契約可回 `unknown`；要件 `Unknown`；缺口 `Open` 且標 `NO_EVIDENCE`；UI 顯示「資料不足」；0 筆未經來源支持的新事實 |
| S2 | 只新增一個關鍵既存事實 | V2 | 尾鏈外的分析 0 個被標過期；受影響項目有新 run；舊 run 可讀 |
| S3 | 多個候選罪名共用同一核心爭點 | V4 | `core_issue` 列數 = 1；`core_issue_offense` 指向 ≥2 候選；必要提問只一組；差異事項各自成題 |
| S4 | 受詢問人拒絕回答 | V5（延伸） | `answer_record.kind = Refused`；缺口狀態不變；無事實新增；UI 顯示「拒絕回答」原文 |
| S5 | 已回答後要求重生 | V6 | 命令回 typed 拒絕；`answer_record` 與原問句 byte 不變；0 筆寫入 |
| S6 | 新回答只影響部分要件 | V2、V5 | `reevaluation_scope` 僅含受影響 ID；未受影響要件維持有效；新舊版本並存 |
| S7 | 法源缺漏／未核驗 | V7 | `verification_status = LEGAL_SOURCE_UNVERIFIED`；UI 顯示「待核對」；不計入已核驗；不代填條文；不阻斷本機作業 |

三層證據的定義：
- **DB 狀態**：以唯讀 SQLite 查詢（`readOnly: true`）或 Storage 測試斷言列數、狀態、ID 關聯。
- **操作結果**：命令回傳值、typed 拒絕型別、HTTP 呼叫數（0 或 1）。
- **UI**：`--six-stage-e2e` 的 CDP 斷言或截圖；無 WebView2 環境時標 `NOT_RUNNABLE`，不得以 Node `.cjs` 測試冒充。

## 2. Round 0 資產狀態（先核對，再決定可用性）

| 資產 | 人工審定 | 用途 | 限制 |
|---|---|---|---|
| `GOLD_CASES_v1.0.json` GC-01～07 | 是（2026-11-10，業務所有者） | 回歸基線、候選罪名／要件比對 | 審查人非法務專業之紀錄；不得稱法律品質已驗收 |
| `GOLD_CASES_v0.2.json` GC-01～10 | 是（2026-11-11，AQ-3～8） | 現行 10 案基線 | `documentKind` 與 `status` 不一致；不得作全案鎖版比較直到凍結決議 |
| `SCORING_LOCK_v1.1.json` | 是（`lockedAtUTC` 2026-11-11T09:00Z） | 計分尺規 | `caseSet.approvedFile` 仍指 v1.0；aliasTable `effective=false`；AQ-2～AQ-9 未決 |
| `ROUND_8_BASELINE.md` | 是（機械基線） | 10 案×3 取樣結果（46%、非罪 0／5、9／10 不穩） | 僅缺陷樣本，不作準確率或統計推論 |
| `FRAUD_CASES_v0.1.json` | **否**（`NOT_REVIEWED`） | 工程樣本 | 不得稱黃金案例 |
| `INTERVIEW_CASES_DRAFT_v0.1.json` | **否**（`DRAFT_NOT_HUMAN_REVIEWED`） | 筆錄情境草稿（G01～G07） | 不得作筆錄品質驗收 |
| `runs/**` | 不適用 | 模型輸出 | 不是答案；不得當標準 |
| `evaluation/legal-sources/manifest.json` | 部分（9 VERIFIED／1 UNVERIFIED） | 法源核對快照 | 僅 GC-01～07；T00 前不得宣稱六階段法源已核驗 |

**結論**：Round 0 **有**經人工核定的案例、評分規則與基線（v1.0／v0.2／v1.1／Round 8），但**沒有**「單一關鍵事實變因」的已核定案例，也**沒有**「回答後更新」的已核定案例；此兩類目前只有工程樣本或空。T06 的新增測資在人工核定前只能標「工程樣本」。

## 3. 測試入口盤點（優先沿用）

| 入口 | 類型 | 何時用 | 現況 |
|---|---|---|---|
| `tests/Judicial3.Domain.Tests` | 單元 | 值物件、列舉、不變量 | 既有（12） |
| `tests/Judicial3.Storage.Tests` | 單元／整合（真 SQLite） | 遷移、觸發器、級聯、守門 | 既有（181）；本計畫主要擴充處 |
| `tests/Judicial3.Ai.Tests` | 單元（假 provider） | 契約、隱私、票據 | 既有（113）；擴充契約正負例 |
| `tests/Judicial3.Privacy.Tests` | 單元 | 假名化、還原邊界 | 既有（15） |
| `tests/Judicial3.Architecture.Tests` | 跨層整合＋架構 | 六階段主線首選；分層門禁 | 既有（9，含 `FictionalAnalysisFlowTests`） |
| `tests/Judicial3.TemplateCheck.Tests` | 單元 | DOCX 結構 | 既有（6） |
| `tools/Judicial3.SourceCheck` | 無框架 CLI | 快速 DB 煙霧（追加／重開／隔離／STALE） | 既有 |
| `tools/Judicial3.UiHarness` | UIA＋CDP E2E | 真桌面、命令通道、唯讀 DB | 既有 Phase3／Phase4；本計畫新增 `--six-stage-e2e` |
| `evaluation/round0/pipeline/{run,lock-check}.mjs` | 品質評測 | 多取樣、鎖版、A/B | 既有；本計畫擴充欄位與案例 |
| `tests/*.cjs`（Node `vm`） | UI 邏輯 | 無瀏覽器渲染／旗標 | 既有 |

**新增介面理由**：僅 `--six-stage-e2e` 一項。既有 Node `.cjs` 測試載入 `app.js` 但不經 WebView2 命令通道，無法證明「使用者真的按得到」「跨層命令真的被允許」；既有整合測試不驅動 UI。其餘一律沿用，不重建架構。

## 4. 驗收指令（最低限度，跑一次即可）

```powershell
# 於 judicial3-product/
dotnet restore Judicial3.sln --locked-mode
dotnet build Judicial3.sln -c Release --no-restore
dotnet test Judicial3.sln -c Release --no-build

# 六階段結構（無 Key 可跑；AI 步驟應為 NOT_RUNNABLE）
dotnet run --project tools/Judicial3.UiHarness -- --six-stage-e2e

# 品質評測（需 provider 額度；≥3 取樣）
bun evaluation/round0/pipeline/run.mjs --cases six-stage --repeats 3
bun evaluation/round0/pipeline/lock-check.mjs --evidence <run-dir>/analysis … <run-dir>/questions
```

## 5. 通過門檻（工程與法律品質分開）

| 類別 | 門檻 | 判定者 | 可下的結論 |
|---|---|---|---|
| 工程 | `dotnet test` 0 失敗；`--six-stage-e2e` 無 FAIL（GAP 需列理由）；`lock-check.mjs` verdict=PASS；降級 schema 被拒；無 Key 時 0 草稿 | 自動 | `PASS`／`FAIL`／`NOT_RUNNABLE` |
| 資料完整性 | V1–V7 每項至少 1 個可重跑證據；I1–I9 每項有對應測試或明列 NOT_RUNNABLE | 自動＋人工檢閱 | `PASS`／`FAIL` |
| 法律品質 | 每個顯示的法條可追到官方快照與版本；行為時版本已確認；裁判引文逐字可定位 | **人工（具法律實務者）**；本輪無簽認 | **固定 `NOT VERIFIED`**；不得以自動測試代替 |
| 治理 | 新增測資標 `DRAFT_NOT_HUMAN_REVIEWED`；不改既有 locked 資產；不改未提交變更 | 人工 | `PASS`／`FAIL` |

> **R-6 規則**：工程 PASS 不得寫成「法律品質已驗收」。交付報告須分兩張表：工程表逐項 PASS／FAIL；法律表除非有法務人員簽認，否則一律 `NOT VERIFIED`。`--six-stage-e2e` 的 AI 步驟在無 Key 時只記 `NOT_RUNNABLE`，不計入 PASS。

## 6. 明確不通過的情況

- 以競品輸出作正確答案或唯一標準。
- 把 `runs/**` 或未審閱測資稱「黃金案例」。
- 把 `EVIDENCE_MISSING_LOCAL` 寫成「永久不存在」或「競品從未有此功能」。
- 無 Key 時仍產生分析草稿，或把 `NOT_RUNNABLE` 寫成 PASS。
- 以工程測試 PASS 宣稱「法律品質已驗收」。
- 把回答保存自動升格為已證事實，或使無關分析整批過期。
- 以單次取樣宣稱品質或鎖版。
- 回答保存後自動改寫既有問答、或就地改寫舊分析。
- 顯示未核驗法條為已核驗、或代填查無條文。
- 在產品、契約、prompt 或測試引入中國大陸法域之法條、司法解釋或指導案例。
