# CURRENT_STATE_AUDIT｜judicial3 六階段分析流程現況盤點

- 盤點日期：2026-11-16（Asia/Taipei）｜只讀盤點，未執行任何產品程式修改
- 倉庫：`D:/工作用/judicial`｜產品：`judicial3-product/`（C#／.NET 10／WinForms＋WebView2／SQLite）
- Git：分支 `main`，HEAD `a6ce44d`；`main` 與 `origin/main` 同步（0／0）
- 工作樹：盤點開始時乾淨（`git status --porcelain` 無輸出）。盤點期間出現**非本輪**變更：`M GLOSSARY.md`、新增 `AGENTS.md`／`docs/adr/0002-taiwan-skill-pack-stays-local.md`／`docs/agents/`（時間戳 2026-11-16 04:07–04:08）；本輪未觸碰、未覆寫、未提交這些變更，後續執行時亦應保留
- 未合併分支（僅登錄，未讀內容）：`origin/fix/matt-privacy-traceability-20261113`（領先 main 87／落後 21）、`origin/research/legal-source-verification`、`origin/round1-agnes-provider`
- 方法：唯讀閱讀原始碼、測試、評測證據與研究紀錄；每項判定附檔名＋符號名（必要時附行號）。凡無證據者一律標「無法驗證」，不以推測補足。

> 名詞對照（本文用語＝產品實作名）：案件事實＝`source_record`／`fact`；候選罪名＝`analysis_run.candidates[].offense`；構成要件＝`analysis_element`；核心爭點＝（無）；證據缺口＝`analysis_gap`；筆錄問句／回答＝`question`／`answer_record`。

---

## 1. 六階段現況總表

| # | 階段 | 模型／契約 | 儲存 | AI 產生 | UI 可操作 | 測試證據 | 判定 |
|---|---|---|---|---|---|---|---|
| 1 | 案件事實 | `Participant`／`FactRecord`＋`FactConfidence`；`SourceReference` | `case_record`、`source_record`、`participant`、`fact`、`fact_source` | 不適用（人工輸入） | 來源追加有 UI；`fact.*` 有命令、**無 UI 元素** | `CaseContentTests`、`SourceReferenceTests`、`NegativeContractTests`、`SourceStoreTests` | 已實作（事實分類僅單一列舉；結構化事實無 UI） |
| 2 | 候選罪名 | `Domain.CandidateOffense`（處分）＋`Ai.CandidateOffense`（AI 契約） | `candidate_offense`（**不可達**）、`analysis_run`／`analysis_element`（實際落庫） | 有（分析契約） | 僅顯示 AI 候選摘要；採納／排除／恢復**無命令、無 UI** | `AiContractElementTests`（契約）；`candidate_offense` **零測試** | 部分實作：AI 候選可用，人工處分未接通 |
| 3 | 構成要件 | `ElementStatus`／`ElementInference`、`AnalysisElementInput/Record`、`AnalysisRunRecord` | `analysis_run`、`analysis_element`、`analysis_element_quote` | 有（1–8 項／候選、引文逐字定位） | 有（元素級分析表、STALE 標示） | `AiContractElementTests`13、`QuoteLocatorTests`5、`QuoteVerificationTests`3、`LegalSourceOperationTests`（含落庫） | 已實作且測試覆蓋最佳 |
| 4 | 核心爭點 | **無型別、無表、無契約、無 UI** | 無 | 無 | 無 | 無 | **完全缺少** |
| 5 | 證據缺口 | `GapCategory`、`AnalysisGapInput/Record` | `analysis_gap` | 有（0–8 條、三分類） | 有（顯示「待查證」） | 契約層有測試；`analysis_gap` 讀回**無斷言** | 部分實作：可產生與顯示，無「誰在何時解決」流程 |
| 6 | 筆錄問句／回答 | `QuestionRecord`／`AnswerRecord`／`QuestionTraceRecord`／`OpeningQuestionTemplate`；`QuestionPrompt` | `question`、`question_source`、`answer_record`（v13 加 `created_at`／`asked_at`／`is_opening`／`respondent_id`） | 有（每角色 2–4 題、≤12 題、purpose 列舉、逐字引文） | 有（新增、開放式第一題、AI 產生、確認、標已提出、記錄回答） | `OpeningQuestionTests`10、`QuestionStaleTests`4、`QuestionsPathTests`2、`QuestionReferencePolicyTests`4、`NegativeContractTests` | 已實作且測試覆蓋良好；缺口在「問句↔缺口」與「回答→重評」 |

**一句話總結**：第 1、3、6 階段有實作且測試覆蓋；第 5 階段只到「產生與顯示」；第 2 階段後端寫好但接不通；第 4 階段完全沒有。六階段目前**不是一條可走的流程**，因為階段之間沒有識別碼連結（見第 3 節）。

---

## 2. 已完成且有測試證據（不需要開發票）

| # | 能力 | 原始碼位置 | 測試證據（可重跑） |
|---|---|---|---|
| A1 | 不可變案件識別、來源只追加、版本＋1 以樂觀鎖擋並行 | `src/Judicial3.Storage/SourceStore.cs` `AppendSource`（`UPDATE case_record SET revision = revision + 1 ... AND revision = $revision`） | `tests/Judicial3.Storage.Tests/SourceStoreTests.cs`（追加、重開、revision 衝突）；`tools/Judicial3.SourceCheck` |
| A2 | 來源修訂→依賴結果 STALE，單一交易級聯：`analysis_draft`、`brief`（`source_revision` 落後）、`question`（僅有來源連結且 revision 落後者）、`ai_operation`→`Superseded` | `SourceStore.cs` `AppendSource` 內四個 `UPDATE`；註解明示「無來源連結的手動問句不受影響；既有回答保留（answer_record 不動）」 | `QuestionStaleTests.cs`（4）；`BriefStoreTests.cs`；`SourceStoreTests.cs`；`MigrationAndGuardTests.cs` |
| A3 | 事實必須有來源座標（`fact_source`）、跨案引用拒絕、事實／參與者 append-only 觸發器 | `ContentStore.cs` `AddFact`（`sources.Count == 0` 即拋）；`SourceStore.cs` `fact_no_rewrite`／`fact_no_delete`／同案觸發器 | `NegativeContractTests.cs`、`QuoteVerificationTests.cs`、`CaseContentTests.cs`、`MigrationAndGuardTests.cs`（直改 SQL 被 trigger 擋） |
| A4 | 逐字引文定位（`SourceReference.ExtractFrom`＋surrogate pair 防護；`QuoteLocator`） | `src/Judicial3.Domain/SourceReference.cs`；`src/Judicial3.Ai/QuoteLocator.cs` | `SourceReferenceTests.cs`（3）；`QuoteLocatorTests.cs`（5）；落庫前整批驗證 |
| A5 | 分析契約：1–4 候選、1–8 要件、狀態四值、推論三值、引文逐字（ConfirmedFact 非 Unknown 必附、SourceMissing 不得附）、`requiresHumanReview:true` 強制 | `src/Judicial3.Ai/AiContracts.cs` `AnalysisContract.Validate/Parse`；`Rules/analysis-prompt.txt` 規則 1–19 | `AiContractElementTests.cs`（13，含捏造引文／缺引文／值域外拒絕）；`pipeline/analysis-contract.test.mjs`；`offline-fraud-validation.mjs` 3／3＋負例拒絕 |
| A6 | 分析 run 具來源版本／規則版本／模型版本／輸入摘要／原文 JSON／稽核 operation；來源前進即「讀取時過期」 | `src/Judicial3.Domain/AnalysisElement.cs`；`SourceStore.Analysis.cs`；`ai_operation` 完成需 digest 相符 | `LegalSourceOperationTests.cs`；`FictionalAnalysisFlowTests.cs`；`analysis-runs-ui.test.cjs`（STALE 標題） |
| A7 | 每次外傳「預覽→人工確認→一次性票據→稽核」；無票據不得呼叫 provider；重送同一票據被拒；稽核不落原文 | `src/Judicial3.Ai/AiGateway.cs`；`EgressTicket.cs`；`EgressAuditSummary`；`PolicyEngine` fail-closed；`PrivacyGateway` | `AiGatewayTests`19、`EgressTicketTests`21、`PolicyTests`13、`PrivacyGatewayTests`15、`FictionalAnalysisFlowTests`（無票據 0 次呼叫、重送被拒） |
| A8 | 角色化問句契約：被害人／涉嫌人／證人／其他各自規則；每角色 2–4 題；整批 ≤12；purpose 四值；1–3 條逐字引文；不得誘導；無涉嫌人不得生嫌疑問句 | `src/Judicial3.Ai/QuestionPrompt.cs`；`ContentStore.AcceptAiQuestionBatch` | `QuestionsPathTests`2、`QuestionReferencePolicyTests`4、`AiGatewayTests`；Round 8 questions 臂（角色覆蓋 26／27） |
| A9 | 開放式第一題：固定模板、每受詢人唯一（唯一索引）、須人工建立、須先提出才能問其他題／記錄回答；`asked_at` 只增不改、`created_at`／`is_opening` 不可變 | `src/Judicial3.Domain/InquiryQuestion.cs`；`SourceStore.OpenQuestion.cs`；`ContentStore.RecordAnswer` | `OpeningQuestionTests.cs`（10，含順序強制、部分 v13 schema 拒絕修補） |
| A10 | 回答只能對「已確認＋已標記提出＋對象相符」之問句寫入；回答 append-only（DB trigger 擋 UPDATE／DELETE）；同案約束 | `ContentStore.cs` `RecordAnswer`；`SourceStore.cs` `answer_same_case`／`answer_no_update`／`answer_no_delete` | `OpeningQuestionTests.cs`（未提出即作答、對象不符被拒）；`CaseContentTests.cs`；`MigrationAndGuardTests.cs` |
| A11 | 法源離線快照：manifest（法規版本日、條文雜湊、`citationIndex` VERIFIED／LEGAL_SOURCE_UNVERIFIED、來源 URL、案件內容外洩檢查 203 片段 0 違規）、`unresolvedCitations` 不代填 | `evaluation/legal-sources/manifest.json`、`fetch-legal-sources.mjs`、`raw/` | 清單自帶 `usage.unverifiedHandling`；`LegalSourceOperationTests.cs`（28）驗證登錄／版本／取代鏈 |
| A12 | Round 0 評測資產與鎖版閘門：黃金案例 v1.0（7 案）、v0.2（10 案）、尺規 v1.1、多取樣 ≥3、單樣本拒收 | `evaluation/round0/`：`GOLD_CASES_v1.0.json`、`GOLD_CASES_v0.2.json`、`SCORING_LOCK_v1.1.json`、`pipeline/lock-check.mjs`、`ROUND_8_BASELINE.md` | `lock-check.mjs` 對兩份 B0 證據 verdict=PASS、`MULTI_SAMPLE`、repeats=3；`STABILITY_AGNES_5x5.md` |
| A13 | 隱私邊界：假名化載荷不得含原始個資、穩定參與者 GUID、跨案還原拒絕、DPAPI 金鑰 | `src/Judicial3.Privacy/*`；`PrivacyGateway.cs`、`DpapiSecretStore.cs` | `PrivacyGatewayTests`15、`PseudonymizerTests`7、`PseudonymizationContextTests`4、`OutboundPayloadBoundaryTests`4、`AiKeyProviderTests`2 |
| A14 | 分層與外傳拓撲門禁（Domain 無相依、Desktop 不碰 Storage、AI 不碰案件 DB、未核准供應商 fail-closed） | `tests/Judicial3.Architecture.Tests/ArchitectureTests.cs` | 8 facts（NetArchTest＋Cecil 雙檢） |
| A15 | 備份／還原完整性與 SHA-256 比對；相片紀錄表；DOCX 範本結構檢查 | `BackupFilePolicy.cs`、`CasePhotoRecords.cs`、`tools/Judicial3.RestoreCheck`、`Judicial3.TemplateCheck` | `RestorePolicyTests`7、`CasePhotoRecordsTests`6、`TemplateCheckTests`6 |
| A16 | 全產品 UI E2E 接縫（UIA＋CDP／WebView2），無 Key 時 fail-closed 且以唯讀 SQLite 佐證 | `tools/Judicial3.UiHarness/{Program,Phase3E2E,Phase4E2E}.cs` | `.audit/ticket01-shared-contract-20261113/phase4/evidence-phase4-exit.json`（31 步 PASS、SQLite 唯讀 21／21）；`.audit/phase4-exit-e2e-ai/`（有 Key／無 Key 兩態） |

**測試總量（既有紀錄）**：`COMPARABLE_EVAL_FINDINGS.md` 記載 `dotnet test judicial3-product` 336／336 PASS（Domain 12、Storage 181、Ai 113、Privacy 15、TemplateCheck 6、Architecture 9）。CI：`.github/workflows/judicial3-ci.yml`（locked restore→Release build→unit test；CDP E2E 明示不在 CI 跑）。

---

## 3. 已有部分實作但尚未串接（現況缺口）

| # | 缺口 | 事實（已核對） | 影響階段 |
|---|---|---|---|
| G1 | **`candidate_offense` 資料表不可達** | `SourceStore.SchemaVersion = 13`（`SourceStore.cs:12`）；`CreateNew` 只串到 `ContentSchemaV13` 並設 `PRAGMA user_version = 13`（`SourceStore.cs:188-189`）；`OpenExisting` 迴圈條件 `while (version < SchemaVersion)`（`SourceStore.cs:218`）永遠進不到 `version == 13 → Migrate13To14`（`:231`），且 `:234` 對非 13 版直接拋錯。`ContentSchemaV14`＋`Migrate13To14`（`SourceStore.CandidateOffense.cs:19,59-67`）＝死碼 | 2 |
| G2 | **人工罪名處分無命令、無 UI、零測試** | `Program.cs` 命令白名單（`:111-163`）無 `candidate.*`；`CaseApplication` 有 facade 但無呼叫端；無任何測試觸及 `candidate_offense` | 2 |
| G3 | **兩套罪名表示未以識別碼對齊** | `analysis_element.offense` 是自由文字（`SourceStore.Analysis.cs:44` 起的 DDL），不是 `candidate_offense.id`；`Judicial3.Domain.CandidateOffense` 與 `Judicial3.Ai.CandidateOffense` 同名不同型 | 2、3 |
| G4 | **要件未連結法條版本，也未連結事實** | `analysis_run.legal_source_digest` 存在但 Desktop 固定傳 `null`（`Program.cs` `AddAnalysisRun(... legalSourceDigest: null ...)`）；無任何 FK 指向 `legal_source`；`fact` 表不被分析表引用，要件只存來源座標 | 3 |
| G5 | **核心爭點完全不存在** | 全庫搜尋 `CoreIssue`／`核心爭點`：產品程式 0 命中（僅模型輸出文字與研究文件提及） | 4 |
| G6 | **缺口無歸屬、無狀態、無解決流程** | `analysis_gap(gap_id, run_id, category, text)`：無 `issue`／`element` 參照、無狀態欄；UI 僅顯示「待查證」 | 5 |
| G7 | **問句未連結缺口／要件／爭點** | `question` 只有 `purpose`（四值列舉）與 `question_source` 座標；無 `gap_id`／`element_id`；`question.inquiry_session_id` 從未被任何程式路徑寫入 | 6 |
| G8 | **回答不觸發重評** | `ContentStore.RecordAnswer` 只 INSERT `answer_record`：不增案件 revision、不標 STALE、不轉事實。全域唯一遞增 revision 的路徑是 `AppendSource` | 6 |
| G9 | **動態追問、AI 重構使用者問句、問句重生皆無命令** | `SourceStore.LegalSources.cs` `FollowUpGenerate` 無呼叫端；`Program.cs` 無重構／重生命令；`#btn-next-to-interview` 在 HTML 存在但 hidden 且未接線 | 6 |
| G10 | **v11 詢問區塊（角色指派／詢問場次／問題計畫／待查覆蓋）整批未接線** | `participant_role_assignment`、`inquiry_session`、`question_plan_item`、`pending_check`、`pending_check_coverage` 僅存在於 Storage；Desktop／Application 無呼叫端、無測試 | 6（可重用基底） |
| G11 | **`fact.*` 有命令但無 UI** | `Program.cs:127-128` 已派送 `fact.list`／`fact.add`；`ui/` 內無任何 fact 元素（僅字串 `ConfirmedFact`） | 1 |
| G12 | **報案人主張罪名無處可存** | 無型別／無欄位；報案人提告罪名目前只能留在來源文字裡，無法與 AI 候選分開呈現 | 2、6 |

---

## 4. 真正缺少的功能（要新建）

| # | 缺少項 | 說明 |
|---|---|---|
| M1 | 核心爭點模型（表、領域型別、契約欄位、UI、測試） | 六階段中唯一 0→1 的新階段；須能多對多對應要件／罪名 |
| M2 | 缺口歸屬與狀態（缺口↔爭點／要件；待查／已取得／無法取得） | 讓覆蓋率可計算，而非形容詞 |
| M3 | 問句↔缺口／要件／爭點關聯，及「由缺口產生問句」的路徑 | 現行問句與分析結果完全脫鉤 |
| M4 | 回答→受影響範圍重評（選擇性 STALE＋新 run 版本＋舊版本保留） | 現行回答只存檔，不影響分析 |
| M5 | 報案人主張罪名與 AI 候選之分離實體 | 筆錄規則要求；現無 |
| M6 | 回答型別（已答／拒絕回答）與「拒絕不得自動視為已覆蓋」 | 現行只有自由文字 |
| M7 | 使用者問句的 AI 重構（產生新草稿、不覆寫原問句） | 筆錄規則要求；現無 |
| M8 | 未填答問句才可重生之護欄與命令 | 現無重生功能，故亦無護欄 |
| M9 | 六階段端到端劇本與對照矩陣 | 現有 E2E 只到「分析＋問答＋條陳」，未含爭點／缺口狀態／回答後重評 |

---

## 5. 成熟產品實測證據盤點（A／B／C 與替代樣本）

**結論：本任務指定的三個案例，其完整輸出在本倉庫與本機對話歷史中均未保存。依指示標記 `EVIDENCE_MISSING_LOCAL`（**僅表示本機查無，不代表客觀不存在**；使用者日後提供可新增登錄），不重建競品原文、不再消耗競品查詢額度。處置見 `EVIDENCE_DISPOSITION.md`。**

| 案例 | 原始輸入 | 完整輸出 | 判定 |
|---|---|---|---|
| A. TaiLexi 冷藏櫃原始案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL`（全庫與對話歷史皆無「冷藏櫃」字樣；不得以其他案件替代） |
| B. TaiLexi 冷藏櫃單一事實變因案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL`（同上；亦無變因設計紀錄） |
| C. LawBank 二手手機案件 | 未保存 | 未保存 | `EVIDENCE_MISSING_LOCAL`。實際對 LawBank 送出的唯一案例是 `M3_observations/FICTIONAL_CASES.md` 的 C01 借貸案（`LAW_BANK_C01_OBSERVATION.md`：送出一次、45 秒無可見回答、未重送、`NOT_VERIFIED`）；「二手手機」文字只存在於本產品自己的黃金案例 GC-01，非競品送出紀錄 |

**最接近且真實存在的競品實測（可作為自主設計的對照，不得當正確標準）**：

| 樣本 | 輸入 | 輸出（保存程度） | 位置 |
|---|---|---|---|
| EXP-02（twlawbot／TaiLexi，合成「代辦貸款手續費」詐欺，BASE×3 + VAR×1） | 已保存且預先鎖版（含 SHA-256；三份輸入雜湊相同＝同輸入） | **僅保存欄位結構、長度、雜湊、裁判字號清單與 ≤50 字短引文**；契約明訂不回存回覆全文 → 完整輸出 `EVIDENCE_MISSING_LOCAL`（設計如此，非遺失）。VAR#1 因當日額度（實測 3 次／日）`BLOCKED_BY_QUOTA`，**單一變因未被觀測到** | `product/rea/work/EXPERIMENTS/EXP-02-synthetic-contrast/CONTRACT-BASELINE.md`、`OBSERVATIONS/raw-20261115/exp02-runs.json`、`OBSERVATIONS/EXP-02-RESULTS.md` |
| M2 官方文件研究（LawBank／TaiLexi／Dr.Legal／TLR） | 公開頁文字擷取 | `DOCUMENTED`／`UNKNOWN`（無實際輸出） | `M2_research/M2_RESEARCH_REPORT.md`、`evidence/tailexi-findings.md` |
| M3 三站介面觀察 | 預鎖 C01–C05 虛構案例 | 三站皆 `NOT_VERIFIED`（未取得任何分析輸出） | `M3_observations/M3_RESEARCH_REPORT.md`、`LEGAL_ANALYSIS_COMPARISON.md` |
| RE 系列（範圍、前端行為、產品發現） | — | RE-01／RE-07 `PASS`；`WEB_RE_PRODUCT_FINDINGS.md` F-01…F-17、`LEGAL_QUESTION_SCHEMA.json` | `product/rea/work/DELIVERY.md`、`product/rea/WEB_RE_PRODUCT_FINDINGS.md` |

**可合法引用為「競品已展示能力」者（範圍限縮）**：EXP-02 三次同輸入下，「主要罪名」為 `REPRODUCED`（一致），其餘 7／9 欄位在三次間不一致（`OBSERVED`、不穩定）；「行為時法標示」三次皆缺席（陰性結果）。此為單站、單案例、單方案之觀測，不得推廣。

**「本次對話已產生之六階段分析結果」**：全庫搜尋 `六階段`／`核心爭點`／`證據缺口` 未找到任何產品文件或保存的六階段產出（僅研究文件與模型輸出文字提及）→ `EVIDENCE_MISSING_LOCAL`。本計畫中的六階段定義屬**自主設計候選方案**，不得對外宣稱已由競品驗證。

---

## 6. 目前無法驗證（不得以推測補足）

| # | 無法驗證項 | 原因與證據 |
|---|---|---|
| U1 | 實機 AI provider 生成與還原 | 本機無 `J3_API_KEY`／`NVAPI_KEY`／`GEMINI_API_KEY`；NVIDIA 曾回 HTTP 403（`COMPARABLE_EVAL_FINDINGS.md`）。目前只能以假 provider（`FictionalClient`／`FakeAiClient`／`StubClient`）與離線管線驗證 |
| U2 | 法律品質 | 人工法律審查未介入；`ROUND_8_BASELINE.md` 的 46%、錯誤添加、非罪 0／5 皆為**機械比對**，非正確性裁定；該文自列 10 項 `PENDING_HUMAN_REVIEW` |
| U3 | 競品 A／B／C 與六階段舊產出 | 見第 5 節；`EVIDENCE_MISSING_LOCAL` |
| U4 | 公司端環境 | `L0` 手動項經業務所有者豁免；`APPROVAL_RECORD_2026-11-11.md` 明示「不解鎖任何未測項的 PASS 宣稱」 |
| U5 | 真實案件合規與正式產品驗收 | README 明示僅限虛構資料；`ApprovalBaseline` 尚有 4 個待補欄位（`DocumentNumber`／`ApprovalConditions`／`TermsVersion`／`TermsSha256`），使用者已決定不補 |
| U6 | 評測資產之治理一致性 | `GOLD_CASES_v0.2.json` 的 `status/humanReviewStatus=APPROVED` 但 `documentKind` 仍寫「送核定草案；核定前 v1.0 仍為生效黃金案例」；`SCORING_LOCK_v1.1.json` 的 `caseSet.approvedFile` 仍指 `GOLD_CASES_v1.0.json`（`COMPARABLE_EVAL_FINDINGS.md` 列為衝突 #5、#3）。兩者未對齊前，不得以 v0.2 作全案鎖版比較 |
| U7 | 人工審查人是否具法律專業資格 | `APPROVAL_RECORD_*` 僅載「使用者（業務所有者）」，未載法律實務人員審閱；不得稱「經法律專業審查」 |

---

## 7. 需使用者確認之決策（本輪不自行決定）

| # | 決策 | 選項／建議 | 影響 |
|---|---|---|---|
| D1 | `candidate_offense` 是否升為 schema v14 並開放人工處分 | 建議：是（升 `SchemaVersion`=14、`CreateNew` 串 `ContentSchemaV14`、補 `candidate.*` 命令與 UI）。若不開放，須正式刪除死碼，避免「看起來有、其實不能用」 | T01；SchemaVersion 與既有 13 斷言測試 |
| D2 | 回答升級為事實的機制 | 建議：回答保存→（人工確認）追加一筆「陳述型來源」→沿用現有 revision＋STALE 級聯；不另開事實寫入 API。替代：新事實表含 `derived_from_answer_id` | T05；來源語意（卷證 vs 陳述） |
| D3 | 核心爭點粒度 | 建議：爭點為獨立實體，多對多連要件與罪名（一爭點跨兩罪名只出一次），不按罪名複製 | T03；去重與覆蓋率算法 |
| D4 | 問句重生與 AI 重構的界線 | 建議：重生＝只限未填答；重構＝產生新草稿、原問句不動（可並存比較） | T04；不可覆寫原則 |
| D5 | 「拒絕回答」是否獨立型別 | 建議：是（`Answered`／`Refused`／`Unknown`），且拒絕不得使缺口自動標為已覆蓋 | T05；覆蓋率與如實保存 |
| D6 | P0 法源基準範圍 | 建議：先鎖第一個驗證主題（詐欺取財）＋其競合罪名（侵占、竊盜、洗錢）之條文版本；其餘罪名不納入本輪驗收 | T00；工作量與法律審查 |
| D7 | 構成要件知識來源（issue #19 未決） | 建議：A1 法源庫為權威、A3 模型只選假設與白話；A2 規則檔不得作事實來源 | T02；可稽核性 |
| D8 | 競品 A／B／C 處置 | 建議（已採納）：標 `EVIDENCE_MISSING_LOCAL`（本機查無、非永久不存在），改以自主設計＋已核定黃金案例驗收；不補跑、不重建。若使用者另提供截圖，僅作離線分析且不入產品依賴 | 全計畫 |
| D9 | 是否發布 GitHub Issues | 目前 GitHub tracker 已可用（`yungtang20/judicial1`，`ready-for-agent` 標籤），但依指示本輪**只留本地草稿、不建立正式 Issue** | 交付流程 |

---

## 8. 立即可開始與前置依賴（摘要）

- **可立即開始**：T00（法源與證據基準凍結；純文件與既有資產，無產品程式依賴）。T01 可與 T00 平行起草 schema 與命令，但驗收前須取得 T00 的凍結紀錄。
- **有前置依賴**：T02←T00、T01；T03←T02；T04←T02、T03；T05←T01、T03、T04；T06←T01…T05。
- **不可作為依賴**：工具升級、競品逆向、UI 美化、系統全面重構；M0–M3／RE 研究僅作可選背景與缺陷線索，不構成 blocker（`product/gold/PLAN.md` v0.2 既有決策）。

完整票號、驗收證據與展示行為見 `TICKET_INDEX.md`、各票 `tickets/*.md` 與 `ACCEPTANCE_AND_TEST_MATRIX.md`。
