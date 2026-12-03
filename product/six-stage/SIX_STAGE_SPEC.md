# SIX_STAGE_SPEC｜六階段司法案件分析流程規格（草稿）

- 狀態：**草稿（v1.1，實作中）**。已依使用者決策修訂六項（見 §0），T00–T06 於本地實作；**尚未發布 GitHub Issue**、不標 `ready-for-agent`。
- 日期：2026-11-16｜追蹤器現況：GitHub Issues 可用（`yungtang20/judicial1`，標籤 `ready-for-agent`），依指示**先留在本地**。
- 上游文件：`CURRENT_STATE_AUDIT.md`、`SIX_STAGE_REFACTOR_PLAN.md`、`LEGAL_BASELINE_REGISTER.md`、`EVIDENCE_DISPOSITION.md`、`GOVERNANCE_FREEZE_DECISION.md`、`LEGAL_METHOD_MAPPING.md`（同目錄）
- 用語：沿用 `GLOSSARY.md`；「已核定黃金案例」僅指同時具 `humanReviewStatus=APPROVED` 與 `APPROVAL_RECORD_*` 條目者。

## 0. 本輪修訂（使用者決策 D1–D9 落地）

| # | 修訂 | 落點 |
|---|---|---|
| R-1 | 競品 A／B／C 與六階段舊產出標 `EVIDENCE_MISSING_LOCAL`：**僅表示本機查無**，不代表客觀不存在；日後取得可新增登錄，不改寫歷史 | `EVIDENCE_DISPOSITION.md`；本文 §Problem Statement 末段、§Out of Scope |
| R-2 | 回答保存**不得**升格為已證事實：`fact.kind` 只能停在 `PartyStatement`；升格需人工追加 `Statement` 來源並留痕 | 本文 §狀態機、§AI 邊界；T05 |
| R-3 | 重評**只做選擇性**：僅尾鏈（問句→缺口→爭點→要件→候選）內項目標需重評，尾鏈外維持有效 | 本文 §狀態機；T05 驗收 |
| R-4 | 新增 `LEGAL_METHOD_MAPPING.md`：事實抽取、要件分解、涵攝演繹、爭點識別、證據評價、證據論證鏈、矛盾處理、法律論證驗證 八項方法對照 | `LEGAL_METHOD_MAPPING.md` |
| R-5 | **不引入中國大陸法域**：只借方法、不借法條與法域前提；產品與測試不得出現大陸法規／司法解釋／指導案例 | 本文 §法域邊界；`LEGAL_METHOD_MAPPING.md` §0 |
| R-6 | 工程測試與法律品質評估**分開陳述**：工程可 PASS／FAIL；法律品質固定 `NOT VERIFIED`，除非有法務人員簽認 | 本文 §Testing Decisions；`ACCEPTANCE_AND_TEST_MATRIX.md` §5、§6；T06 |

## 0.1 法域邊界（不變式）

- 產品法源唯一權威＝`judicial3-product/evaluation/legal-sources/manifest.json`（臺灣全國法規資料庫快照）。
- `Legal-Skills-Chinese-main/`（中國大陸成文法）與 `Legal-Skills-Taiwan/`（本地衍生改作）**只作方法與文字參考**；不得把其法條、司法解釋、指導案例、量刑規則、罪名體系寫入程式、契約、prompt、測試或 UI。
- 解析不到臺灣法源者一律 `LEGAL_SOURCE_UNVERIFIED`，**不得**以任何外部法域知識補齊條號或條文。

---

## Problem Statement

承辦人在 judicial3 裡看得到 AI 產生的候選罪名與逐項構成要件，卻**無法把六個階段當成一條可追溯的關係走完**：

- AI 候選罪名沒有正式的採納／排除／恢復紀錄；報案人主張的提告罪名也沒有獨立位置，兩者混在同一段文字裡。
- 構成要件只記「引用了來源的哪一段」，不記「對應哪一條法條、哪一版法條」，也不連回結構化事實。法源版本欄位存在，但每次分析都寫入 `null`。
- 「核心爭點」在產品中完全不存在；模型偶爾在理由欄寫出「本案核心爭點在於…」，但那不是可連動、可追蹤的實體。
- 證據缺口只是一個所屬 run 的自由文字，沒有連到爭點或要件，也沒有狀態，因此無法回答「還缺什麼、缺的解決了沒」。
- 筆錄問句與分析結果脫鉤：問句沒有記錄它來自哪個缺口／爭點，缺口也沒有記錄哪一題在問它。
- 最重要的：**保存一則筆錄回答後，系統不會更新任何事實，也不會重評任何分析**。唯一會使分析過期的路徑是「追加來源」，而回答不是來源。於是「取得新回答→更新事實→只重評受影響分析」在產品上不存在。
- 承辦人因此得靠記憶與人工比對，判斷「這題回答改變了哪個要件的判斷」；跨罪名共用爭點時會重複問同一件事，且無法證明問答覆蓋了哪些要件。

這不是「功能太少」的問題，而是**已經存在的五段資料之間沒有鍵**，導致第六段（回答）無法回饋。

## Solution

把六階段從「五個各自可用的畫面」變成**一條以識別碼相連、只追加不改寫的證據鏈**：

1. 事實分四類（已知事實／當事人陳述／AI 推論／未知），每類有獨立標記與來源座標；AI 只能產生「推論」與「未知」，不能新增已知事實。
2. 候選罪名分三個來源（報案人主張／AI 提出／承辦人採納），各有獨立紀錄；承辦人以明示動作採納、排除、恢復，並留下人、時間、理由。AI 候選與報案人主張**永不互相覆寫**。
3. 每個構成要件除了既有的狀態、推論標記與逐字引文，再綁定**法條鍵＋法源版本＋核驗狀態**，並可回指具體事實（或明示「僅有來源座標、尚未結構化」）。
4. 新增核心爭點實體：由要件狀態與反證推導草稿，人工確認後生效；一爭點可對多要件、多罪名（跨罪名共用爭點只出一次）。
5. 證據缺口改為有歸屬、有狀態：必須連至少一個爭點，可連要件；狀態為待查／已取得／無法取得，狀態變更留痕。
6. 筆錄問句必須連到具體缺口（人工自訂可標「無缺口」並寫理由），並記錄角色快照；回答保存後，只把「該問句→缺口→爭點→要件→候選」這條尾鏈標為需重評，重評產生新版本，舊版本保留。

全程維持既有安全邊界：AI 出站仍須逐次預覽與確認、法源未核驗不得顯示為已核驗、回答與問句只追加不改寫、只使用虛構資料。

<!--APPEND-->

## User Stories

### 案件事實（第 1 階段）

1. 身為承辦人，我要能追加一段案情文字並保留每次追加的版本，讓後續分析可回指「我當時依據的是哪一版」。
2. 身為承辦人，我要在建立事實時標明它是「已知事實／當事人陳述／AI 推論／未知」，讓我不會把模型推論誤讀成已證事實。
3. 身為承辦人，我要每筆事實都強制帶至少一個逐字來源座標，讓沒有來源的陳述無法混入卷證。
4. 身為承辦人，我要能指定每位參與者的角色（被害人／涉嫌人／證人／其他），讓問句依身分適格。
5. 身為承辦人，我要在看到「未知」被誤標為「已知」時能追加更正版本，且原版本仍可見。
6. 身為檢核人員，我要能查出一筆事實是人工輸入還是 AI 推論，以便判斷可信度。
7. 身為系統維護者，我要事實與參與者保持 append-only，避免歷史被靜默改寫。

### 候選罪名（第 2 階段）

8. 身為承辦人，我要把報案人主張的提告罪名單獨記錄（含其原話來源），不被 AI 候選覆蓋。
9. 身為承辦人，我要看到 AI 提出的候選罪名清單，每項標示「可能成立／可能不成立／不明」。
10. 身為承辦人，我要能採納某個候選罪名，並記錄採納時間與理由。
11. 身為承辦人，我要能排除某個候選罪名，並記錄排除時間與理由，而不是讓它消失。
12. 身為承辦人，我要能恢復先前排除的候選罪名，且恢復動作本身也留痕。
13. 身為承辦人，我要在 UI 上分欄看到「報案人主張」「AI 候選」「我已採納／已排除」，避免混淆。
14. 身為承辦人，我要每個候選罪名都能回指產生它的那次分析（來源版本、模型、規則版本）。
15. 身為檢核人員，我要能證明某個罪名從未被系統宣稱為「成立」，只有候選與處分狀態。
16. 身為系統維護者，我要候選罪名資料表真的存在於新建資料庫，且舊資料庫升級後不遺失資料。
17. 身為系統維護者，我要罪名以識別碼（而非字串）連結要件，避免改名後關聯斷裂。

### 構成要件（第 3 階段）

18. 身為承辦人，我要看到每個候選罪名底下逐項構成要件及其狀態（滿足／不滿足／不明／爭執）。
19. 身為承辦人，我要每個要件標明「直接引自事實／AI 推論／來源欠缺」，並在非「來源欠缺」時看到逐字引文。
20. 身為承辦人，我要每個要件顯示對應的法條鍵（法規、條、項、款）與法源版本日。
21. 身為承辦人，我要在法條尚未核驗時看到「待核對」，而不是被假裝成已核驗。
22. 身為承辦人，我要能判斷案件行為時點落在哪一版法條；若現行法與行為時法不同，兩版都要看得到。
23. 身為承辦人，我要知道某個要件是「僅有來源座標」還是「已連結結構化事實」，以免高估涵攝程度。
24. 身為檢核人員，我要每個要件的引文都能在來源原文中逐字定位，定位失敗的那次分析整批不得落庫。
25. 身為系統維護者，我要分析 run 記錄來源版本、規則版本、模型版本、輸入摘要與法源摘要，缺一不可追溯。
26. 身為系統維護者，我要來源前進後，舊分析在讀取時自動顯示過期，而不是靠人工記得改狀態。

<!--APPEND-->

### 核心爭點（第 4 階段）

27. 身為承辦人，我要系統從多個候選罪名的要件狀態與反證中，整理出「核心爭點」草稿，而不是只給我一段理由文字。
28. 身為承辦人，我要每個爭點標明它是事實爭點還是法律爭點。
29. 身為承辦人，我要每個爭點連到它涉及的要件（可多個）與罪名（可多個），讓我能看出一個爭點同時影響兩個罪名。
30. 身為承辦人，我要兩個候選罪名共用同一爭點時，系統只產生一次必要提問，而不是按罪名重複問。
31. 身為承辦人，我要能確認、修正或新增爭點；AI 不得改寫我已確認的爭點。
32. 身為承辦人，我要每個爭點有狀態（未調查／調查中／已釐清／仍矛盾），且狀態變更留痕。
33. 身為檢核人員，我要爭點顯示其依據引文與涉及的要件，否則不得被當成已辨識。
34. 身為系統維護者，我要爭點只能追加版本，不得就地刪除或覆寫。

### 證據缺口（第 5 階段）

35. 身為承辦人，我要每個缺口連到至少一個爭點，並可選連到要件。
36. 身為承辦人，我要缺口寫明「查什麼、怎麼查」（例如調取某處某時段監視器），而不是只寫「調查」。
37. 身為承辦人，我要缺口有狀態：待查／已取得／無法取得，並能記錄狀態依據。
38. 身為承辦人，我要看到每個爭點的缺口覆蓋情形，知道哪個爭點還沒被問到。
39. 身為承辦人，我要「已取得」的缺口能回指取得它的回答或來源，而不是只手動打勾。
40. 身為檢核人員，我要缺口不得被當成已滿足要件；缺口關閉不等於犯罪成立。
41. 身為系統維護者，我要缺口狀態變更為 append-only 的歷史，不是覆寫單一欄位。
42. 身為系統維護者，我要新增回答或新來源時，只重算受影響的缺口狀態。

### 筆錄問句與回答（第 6 階段）

43. 身為承辦人，我要從某個具體缺口產生問句草稿，並在問句上看到它對應的缺口與爭點。
44. 身為承辦人，我要依受詢問人角色（被害人／涉嫌人／證人／其他）得到不同問法。
45. 身為承辦人，我要能自行新增問句，且系統不強迫它必須來自 AI。
46. 身為承辦人，我要能新增「無缺口依據」的自訂問句，但必須填寫理由，供日後檢核。
47. 身為承辦人，我要能要求 AI 重構我自己輸入的問句，產生新草稿供我比較，原問句不得被改寫。
48. 身為承辦人，我要只有「尚未填入回答」的問句可以重新生成；已填答的問句不得重生。
49. 身為承辦人，我要重新生成時舊草稿仍保留（標示已被取代），不得無故消失。
50. 身為承辦人，我要能主動要求追問，且不受「只能追問一次」的限制。
51. 身為承辦人，我要每次追問都記錄它來自哪個缺口、哪個上一題、什麼依據。
52. 身為承辦人，我要追問不得自動無限循環；只有我按下要求才產生。
53. 身為承辦人，我要記錄回答前先確認該問句已人工確認且已標記實際提出。
54. 身為承辦人，我要回答對象與問句對象不符時被擋下。
55. 身為承辦人，我要「拒絕回答」如實保存為拒絕，且原文不被改寫。
56. 身為承辦人，我要已回答的問句不能再次寫入回答，也不能被新批次覆蓋。
57. 身為承辦人，我要保存回答後，系統告訴我「這次回答影響了哪些爭點／要件／缺口」，並只重評那些。
58. 身為承辦人，我要未受影響的分析維持有效，不要因為一題回答全部變成過期。
59. 身為承辦人，我要重評後同時看到新舊版本，並知道新版本取代了什麼。
60. 身為檢核人員，我要能證明回答保存本身不會自動把當事人陳述變成已證事實。
61. 身為檢核人員，我要能追溯每個問句的產生來源（AI／人工／AI 重構）與其依據。
62. 身為系統維護者，我要問句與回答在資料庫層不可 UPDATE／DELETE，避免任何程式路徑誤改。
63. 身為系統維護者，我要開放式第一題仍是每位受詢問人的第一題，且不得由 AI 自動產生。

### 法源與驗證（跨階段）

64. 身為承辦人，我要每個法條引用顯示官方來源、版本日與核驗狀態，未核驗者明確標示。
65. 身為承辦人，我要無法查核的裁判字號不被顯示成已驗證。
66. 身為檢核人員，我要能從分析結果一路追到來源原文、法條版本與模型版本。
67. 身為檢核人員，我要能重跑同一虛構案件並得到相同結構（不是相同文字），以驗證關聯是否穩定。
68. 身為系統維護者，我要新增測試不打斷既有 336 項測試與 31 步 E2E。
69. 身為系統維護者，我要六階段 E2E 在沒有 API Key 的環境仍可執行，且 AI 步驟誠實標示 NOT_RUNNABLE。
70. 身為產品負責人，我要文件清楚區分「已核定黃金案例」「工程樣本」「模型輸出」「競品觀察」，不得混稱。

<!--APPEND-->

## Implementation Decisions

### 模組與職責

- **Domain**：新增值物件 `IssueId`、`GapId`；列舉 `FactKind`、`IssueKind`、`IssueStatus`、`GapStatus`、`AnswerKind`、`QuestionOrigin.AiReframed`（以新增成員方式，不改既有成員語意）；記錄 `LegalArticleRef(articleKey, lawVersionId, verificationStatus)`、`IssueRecord`、`GapRecord`、`QuestionLink`。既有 `AnalysisRunRecord`／`AnalysisElementRecord` 僅**加**選用欄位，不改簽章順序，避免呼叫端全面改寫。
- **Storage**：只做向後相容的加表／加欄遷移（新庫建到最新、舊庫逐版升級，每步先備份、DDL 與 `user_version` 同交易）。新表一律 append-only＋同案觸發器。`candidate_offense` 從死碼改為正式 v14，並在 `CreateNew` 串入。禁止以 UPDATE 改寫文字欄位；狀態變更一律新增版本列。
- **Application**：`ICaseStore` 增下列方法（名稱即契約）：
  - `AddReporterClaimedOffense(caseId, participantId, offenseText, sources)`／`ListReporterClaimedOffenses`
  - `ListCandidateOffenses(caseId, runId)`／`DecideCandidateOffense(caseId, candidateId, decision, decidedBy, reason, at)`／`ListCandidateOffenseHistory`
  - `AddAnalysisRun(..., legalSourceDigest)`（既有簽章不改，新增多載）
  - `ListIssues(caseId)`／`ConfirmIssue(caseId, issueId, confirmedBy, at, corrections)`／`AddManualIssue(...)`
  - `LinkGapToIssue(caseId, gapId, issueId)`／`UpdateGapStatus(caseId, gapId, status, basis, by, at)`
  - `AddQuestion(caseId, ..., gapRefs, parentQuestionId)`／`ReframeQuestion(caseId, questionId, instruction)`／`RegenerateQuestion(caseId, questionId)`
  - `RecordAnswer(caseId, questionId, text, kind, respondentId, at)`
  - `ComputeImpactSet(caseId, questionId)`／`ListReevaluationScope(caseId)`
- **Ai**：`AnalysisContract` 擴充（見 4.3）；新增 `LegalCitationResolver`（把模型給的 `legalArticleKey` 對到 `legal_source` 版本；對不到＝UNVERIFIED，不報錯、不改寫）；`QuestionPrompt` 增「重構」與「依缺口」兩種輸入模式，仍走同一 `IAiClient` 與同一外傳票據。
- **Desktop**：命令白名單僅**加**項（`candidate.list`／`candidate.decide`、`issue.list`／`issue.confirm`／`issue.add`、`gap.link`／`gap.status`、`question.reframe`／`question.regenerate`、`answer.add` 加 `kind`）。既有命令語意不變。

### 資料模型（形狀決策）

```sql
-- v14（把既有死碼接上；不改欄位語意）
candidate_offense(id, case_id, run_id, offense, status,
                  disposition, decided_by, decided_at, decision_reason)
-- append-only；disposition 變更＝新增一列並標 superseded_by

-- v15（新階段與關聯；全部 append-only）
reporter_claimed_offense(id, case_id, participant_id, offense_text,
                         source_id, revision, start, length, recorded_at)

core_issue(id, case_id, run_id, text, kind /*Fact|Law*/,
           status /*Uninvestigated|Investigating|Clarified|Conflicting*/,
           created_at, confirmed_by, confirmed_at, superseded_by)
core_issue_element(issue_id, element_id)          -- 多對多
core_issue_offense(issue_id, candidate_offense_id) -- 多對多

analysis_gap_issue(gap_id, issue_id)               -- 至少一筆
analysis_gap_element(gap_id, element_id)          -- 可選
gap_status_history(gap_id, status /*Open|Obtained|Unavailable*/,
                   basis, recorded_by, recorded_at)

analysis_element_law(element_id, article_key, law_version_id,
                     verification_status /*VERIFIED|UNVERIFIED*/)
analysis_element_fact(element_id, fact_id)

question_gap(question_id, gap_id)
question.parent_question_id / role_snapshot / origin(AiReframed) / superseded_by_question_id
answer_record.kind /*Answered|Refused|Unknown*/

reevaluation_scope(id, case_id, from_revision, to_revision,
                   item_kind, item_id, reason, created_at, closed_at)
```

**狀態機（回答→重評，唯一權威）**

```
[AnswerRecorded] --(不改 revision；不改任何 fact.kind)--> 計算 tail set = Q→G→I→E→C
        └─> 逐項 NeedsReEvaluation（僅 tail set 內；其餘不動）
        └─> 拒絕回答（Refused）不關閉任何缺口、不推論任何事實
[人工確認此回答為案件陳述] --(AppendSource kind=Statement, answer_ref)--> revision+1
        └─> 既有級聯：analysis_draft/brief/linked question → Stale；
            ai_operation Pending → Superseded
        └─> 僅此時才可建立/調整 fact（kind=PartyStatement），仍不得直接變 KnownFact
[重評] --(新 analysis_run, source_revision=current)--> 新 element/gap 版本
        └─> 舊 run.superseded_by_run_id = 新 run；scope 關閉；舊列永不刪
```

**回答不升格規則（R-2）**：保存回答本身**永不**使任何事實成為「已證」。`KnownFact` 只能由承辦人以人工輸入建立並附來源座標；AI 不得寫入，回答路徑亦不得自動轉換。此規則以 Storage 層測試斷言（`AnswerDoesNotPromoteToFact`）。

**選擇性重評規則（R-3）**：`reevaluation_scope` 只納入尾鏈可達項目；不得以「有新回答」為由把整案分析標為過期。尾鏈外項目應維持有效，並以測試斷言「無關項目 0 個被標過期」。

**唯一性規則**：`candidate_offense` 以 `id` 為鍵；`analysis_element` 不得再以 `offense` 字串當對外鍵。舊資料以 `offense_text` 保留顯示，不參與關聯。

### AI 契約變更（分析）

```json
{
  "requiresHumanReview": true,
  "candidates": [{
    "offense": "…", "status": "true|false|unknown",
    "reasonsFor": "…", "reasonsAgainst": "…",
    "legalArticleKey": "刑法:339:1",           // 可省略；不得杜撰
    "elements": [{ "element": "…", "status": "…", "inference": "…",
                   "support": "…", "against": "…", "basisQuotes": ["…"] }]
  }],
  "issues": [{                                  // 新增，可選
    "issueKey": "I1", "text": "…", "type": "Fact|Law",
    "elementRefs": [{"candidateIndex":0,"elementIndex":1}],
    "basisQuotes": ["…"]
  }],
  "evidenceGaps": [{ "category": "…", "text": "…", "issueKeys": ["I1"] }]
}
```

驗證規則（新增）：
- `issues` 若存在，每筆至少 1 個 `elementRefs`、索引必須指向本次回傳的候選／要件、`issueKey` 不得重複、`basisQuotes` 逐字命中輸入。
- `evidenceGaps[].issueKeys` 若有 `issues` 則必填且必須存在；若模型未給 `issues`，缺口落庫為 `未連結（NeedsIssueLinking）`，**不得**自動配對。
- `legalArticleKey` 只接受 `法規:條:項` 形式且必須能在 `legal_source` 快照解析；解析不到→ `UNVERIFIED`，保留原字串供人核，**不阻擋**整批（避免因法源庫覆蓋不足而丟失分析），但該要件不得計入「已核驗」。
- 既有嚴格規則全部保留：引文逐字、整批中止、`requiresHumanReview` 必須 true、候選 1–4、要件 1–8、缺口 0–8。

### 提問契約變更

- 生成輸入由「來源全文＋參與者」擴充為「**指定缺口集合**＋爭點＋相關要件＋來源引文＋參與者角色」；模型仍只能引用假名化文字。
- 每題輸出加 `gapKeys[]`（對應輸入缺口；人工自訂可空）與 `trigger`（`GapDriven`／`UserRequestedFollowUp`／`UserReframe`）。
- 重構：輸入為使用者原問句（原文），輸出為新草稿＋`basisQuotes[]`；原問句不進模型輸出的改寫範圍，不得回傳「取代後全文」。
- 追問：輸入為上一題與其回答（+ 缺口），`parentQuestionId` 必填；不設自動輪數。
- 重生護欄在 Application／Storage 層強制（非只靠 UI）：`answer_count(questionId)=0` 才允許；否則回傳 typed 拒絕。

### 種子與遷移細節

- `fact` 加 `kind`（預設 `Unknown`，舊列不猜測）；`source_record` 加 `kind`（預設 `Narrative`）。
- `answer_record` 加 `kind`（預設 `Answered`，舊列不猜）；`question` 加 `parent_question_id`、`role_snapshot`、`superseded_by_question_id`。
- 既有 v11 未接線表（`pending_check` 等）**不在本規格啟用**；T01 決定保留、標記 deprecated 或另票刪除，不得兩套並存。
- `SchemaVersion` 由 13 升 14（T01）、15（T03/T05）。每次升級同步修正硬編碼 `13L` 斷言（`MigrationAndGuardTests.cs:92,117,132`、`OpeningQuestionTests.cs:78,213,258,289`、`LegalSourceOperationTests.cs:157,165,511`），並加「舊庫升級後資料筆數與雜湊不變」測試。
- 降級：開啟高版本 DB 一律拋錯，不自動降級（沿用既有 `Unsupported schema version` 行為）。

### AI 邊界（不變）

- 模型只能產生草稿：分析 run、問句草稿、爭點草稿、缺口草稿。**不得**寫 `fact`、`reporter_claimed_offense`、`core_issue.confirmed_*`、`answer_record`、`candidate_offense.disposition`。
- 模型輸出的 `fact.kind`（若未來擴充）不得為 `KnownFact`；回答路徑與模型路徑都不得使事實升格（R-2）。
- 每次外傳仍走 `AiGateway.Prepare*` → 人工確認 → `EgressTicket` → provider；新增的輸入仍先經 `PrivacyGateway` 假名化。
- 系統提示版本（`RuleVersion`）隨 prompt 變更遞增；舊 run 保留舊版本號，可重現當時規則。
- prompt、契約與測試**不得**引入中國大陸法域之法條、司法解釋或指導案例（R-5）。

## Testing Decisions

**什麼是好測試**：只測外部可觀察行為——送出的 JSON 契約、落庫後的關聯、讀回視圖的狀態、被拒的操作與其錯誤類型；不測私有方法、不測 UI 元素排版細節、不測 SQL 字串。每個測試必須能在無網路、無 API Key、獨立暫存資料庫下重跑。

**首選 seam（既有，優先沿用）**：`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`。理由：它已同時使用真 `CaseHost.OpenOrCreate` SQLite、真 `AiGateway` 票據流程、真 `AnalysisContract.Parse`、真 `AddAnalysisRun`，僅 provider 為假（`FictionalClient`）；CI 已執行；且已示範「無票據 0 次呼叫」「重送被拒」的正負例。六階段主線測試應**擴充此檔的既有事實**（新增 `SixStageTraceability` 事實），不另建架構。

**新增 seam 的理由（僅一項）**：UI E2E 需要真實點擊與唯讀 DB 佐證，Node `.cjs` 測試無法覆蓋 WebView2 命令通道與 `WebMessageTrustBoundary`。因此新增 `tools/Judicial3.UiHarness/SixStageE2E.cs`＋`--six-stage-e2e` 進入點，重用 `Phase3E2E` 的 `CdpClient`、`StartDesktop`、唯讀 SQLite 驗證與 `NOT_RUNNABLE` 分級；不新增框架、不新增瀏覽器依賴。

**受測模組**

| 模組 | 測什麼 | 測試位置（新增／既有） |
|---|---|---|
| Domain | `FactKind`／`IssueStatus`／`GapStatus`／`AnswerKind` 非法轉移拒絕；legacy 載入不猜測 | `Judicial3.Domain.Tests`（新增） |
| Storage | v14／v15 遷移（含資料保留、降級拒絕）；`candidate_offense` 可建可寫；爭點多對多；缺口狀態歷史 append-only；回答 kind；重生護欄 | `Judicial3.Storage.Tests`（新增 `CandidateOffenseTests`、`IssueLinkTests`、`GapStatusTests`、`AnswerKindTests`、`MigrationV14V15Tests`） |
| Application | `ComputeImpactSet` 尾鏈正確；無關回答不使分析過期；拒絕回答不關閉缺口；重構不覆寫原問句 | `Judicial3.Application` 無測試專案→加入 `FictionalAnalysisFlowTests` 或新 `Judicial3.Architecture.Tests` 事實 |
| Ai | 新契約（issues／issueKeys／legalArticleKey）正負例；法源鍵解析失敗→UNVERIFIED；引文逐字不變 | `Judicial3.Ai.Tests/AiContractElementTests.cs`（既有，擴充） |
| Desktop | 命令白名單；不同意圖拒絕；重生護欄在命令層 | `WebMessageTrustBoundaryTests`＋`--six-stage-e2e` |
| 品質 | 多取樣 ≥3、鎖版尺規、集合穩定度與命中率 | `evaluation/round0/pipeline/run.mjs`＋`lock-check.mjs`（沿用） |

**既有先例（prior art）**

- 契約正負例：`tests/Judicial3.Ai.Tests/AiContractElementTests.cs`（捏造引文、缺引文、SourceMissing 帶引文、值域外）。
- 級聯與守門：`tests/Judicial3.Storage.Tests/QuestionStaleTests.cs`、`NegativeContractTests.cs`、`OpeningQuestionTests.cs`。
- 稽核與一次性票據：`tests/Judicial3.Ai.Tests/EgressTicketTests.cs`、`AiGatewayTests.cs`。
- 跨層整合：`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`。
- UI E2E 與唯讀 DB：`.audit/phase4-exit-e2e-ai/evidence-phase4-exit.json`（以 `readOnly: true` 開啟，並斷言寫入被拒）。
- 品質評測：`ROUND_8_BASELINE.md`＋`pipeline/lock-check.mjs`（單樣本拒收、`MULTI_SAMPLE` 標記）。

**工程結論與法律品質必須分開陳述（R-6）**

| 類別 | 由誰判定 | 可下的結論 | 不可下的結論 |
|---|---|---|---|
| 工程（契約、遷移、關聯、命令、UI E2E、效能） | 自動測試＋可重跑命令 | `PASS`／`FAIL`／`NOT_RUNNABLE`（附理由） | 「法律品質已驗收」 |
| 法律品質（要件是否忠實、爭點是否正確、罪名區別是否妥適、法源適用是否正確） | **人工**（具法律實務者；本輪無此簽認） | 僅能記 `NOT VERIFIED`／`PENDING_HUMAN_REVIEW` | 以測試通過率、模型輸出或競品觀察代替 |

因此 T06 的交付報告必須分成兩張表：工程表可逐項 PASS；法律表除非法務人員簽認，否則固定 `NOT VERIFIED`。任何 `--six-stage-e2e` 的 AI 步驟在無 Key 時只能記 `NOT_RUNNABLE`，不得計入 PASS。

**測試資料規則**

- 只使用完全虛構資料；新案例檔須標 `DRAFT_NOT_HUMAN_REVIEWED`，不得稱黃金案例。
- 既有已核定案例（GC-01～10）只可唯讀引用，不修改；新增變因案例另存 `evaluation/round0/six-stage/`，並在 `TICKET_INDEX` 標「待人工核定」。
- 測試不得寫入 `evaluation/round0/runs/` 既有目錄（保留原始證據）。

## Out of Scope

- 真實案件、正式對外服務、任何形式的法律意見輸出。
- 罪名知識庫全面建置；本輪只做第一個驗證主題（詐欺取財）及其競合罪名所需範圍。
- 競品功能對等、競品原文重建、再消耗 TaiLexi／LawBank 查詢額度。
- 資料庫或桌面框架替換、AI 供應商新增、工具鏈升級、雲端同步、多人協作。
- UI 視覺美化、報表排版、Word 公文書流程變更（`docs/adr/0001` 維持）。
- 自動追問迴圈、自動事實認定、自動法律結論、自動採納候選罪名。
- 啟用 v11 未接線的 `pending_check`／`question_plan_item`／`inquiry_session`（另票決定保留或刪除）。
- 已填問答的歷史修正機制（僅允許追加，不允許改寫）。

## Further Notes

- **本輪交付邊界**：規格、票券與產品程式（T00–T06）均留在本地；不發布 GitHub Issue、不覆寫舊文件。產品程式變更須逐批通過 `dotnet build`／`dotnet test` 後才提交，且只提交該批範圍。
- **證據標記**：競品 A／B／C、EXP-02 完整輸出、六階段舊產出均為 `EVIDENCE_MISSING_LOCAL`（本機查無，**非**客觀不存在）；不重建、不再消耗競品額度。詳見 `EVIDENCE_DISPOSITION.md`。
- **法域**：只使用臺灣法源；`Legal-Skills-Chinese-main/` 僅供方法對照（`LEGAL_METHOD_MAPPING.md`），其法條與法域前提不得進入產品。
- **與既有計畫的關係**：`product/gold/` 的 Core 01–13 與 `product/rea/` 的 RE 01–07 仍然有效；本規格不取代它們，而是把其中與六階段直接相關者收斂成 T00–T06，並明確標示哪些已完成不需重做（見稽核第 2 節）。
- **已存在但未使用的設計線索**：`product/rea/WEB_RE_PRODUCT_FINDINGS.md` 的 F-03（`Coverage.elements[].unknownReason ∈ {NOT_ASKED, NO_EVIDENCE, CONFLICTING_EVIDENCE, LEGAL_UNCERTAIN}`，且 `NOT_ASKED` 必須連到問句）可直接作為缺口狀態與覆蓋率的欄位設計；本文已納入 I9。F-04（行為時法）已納入法源節。F-13（字號真實但見解未讀）提醒：裁判引用必須逐字定位到原文，不能只驗字號。
- **決策狀態**：稽核第 7 節 D1–D9 已由使用者拍板並落地——D1／D3／D4／D5／D6／D7 採建議；D2 與 D8 依修訂（回答只到「陳述」層級、競品證據標 `EVIDENCE_MISSING_LOCAL`）；D9 維持本地票券、不發布 Issue。
- **不得宣稱**：本規格通過、實作完成、法律品質已驗收；在三項人工關卡（法源核對、法律實務審閱、真實環境驗收）完成前，一律維持 `NOT VERIFIED`。
