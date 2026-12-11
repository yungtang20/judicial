# SIX_STAGE_REFACTOR_PLAN｜六階段司法案件分析重構計畫

- 版本：v1.0 草案（待使用者核准；本輪不執行 `/implement`）
- 日期：2026-11-16
- 依據：`CURRENT_STATE_AUDIT.md`（同目錄）、`docs/audit/root-diagnosis/judicial3_新專案開發計畫書_v8_pstack_CSharp_NET_MVP.md`、`judicial3-product/CONTRACTS.md`、`product/gold/PLAN.md` v0.2、`evaluation/round0/`、`M0_check/`–`M3_observations/`、`product/rea/`
- 範圍：**只**完善既有六階段分析流程；不新增與此流程無直接關係的產品功能；不改動未提交變更；不重建競品原文

---

## 1. Problem（問題）

六階段目標是：**案件事實 → 候選罪名 → 構成要件 → 核心爭點 → 證據缺口 → 筆錄追問**，且取得新回答後必須更新相關事實與受影響的分析。

現況不是「全部沒做」，而是**做了一半、而且接不起來**：

1. **第 3、6 階段已是可用的垂直切片。** 元素級分析有完整契約（1–4 候選、1–8 要件、狀態四值、推論三值、逐字引文）、有儲存（`analysis_run`／`analysis_element`／`analysis_element_quote`／`analysis_gap`）、有來源版本綁定與讀取時 STALE、有 UI 呈現；問句有角色化契約、開放式第一題順序強制、人工確認、標記已提出、回答 append-only。這兩段有 336／336 單元測試與 31 步 UI E2E 佐證。
2. **第 2 階段「人工處分候選罪名」寫了但接不通。** `CandidateOffense` 領域型別、facade、`candidate_offense` DDL 與遷移都在，但 `SchemaVersion` 停在 13、`CreateNew` 不建該表、`OpenExisting` 的 `version == 13` 分支永遠進不去，Desktop 也沒有 `candidate.*` 命令。結果：AI 候選看得到，承辦人不能正式採納／排除／恢復。
3. **第 1、2、3 階段之間沒有識別碼級的可追溯關係。** 要件只以自由文字 `offense` 對應罪名；要件只記來源座標，不引用 `fact_id`；`analysis_run.legal_source_digest` 由 Desktop 固定傳 `null`，法源版本沒有進入分析紀錄。於是「這個要件對應哪條法條、哪個事實」只能靠人重讀文字。
4. **第 4 階段「核心爭點」完全不存在。** 沒有型別、沒有表、沒有契約欄位、沒有 UI。模型的 `reasonsAgainst` 偶爾寫出「本案核心爭點在於…」，但那是自由文字，不是可連動的實體。
5. **第 5 階段「證據缺口」只到產生與顯示。** `analysis_gap` 只有 `run_id/category/text`，沒有歸屬（哪個爭點、哪個要件）、沒有狀態（待查／已取得／無法取得），因此無法計算覆蓋率，也無法回答「還缺什麼」。
6. **第 6 階段「回答→更新分析」斷鏈。** `RecordAnswer`father 只 INSERT `answer_record`：不遞增案件 revision、不標記任何分析過期、不產生事實。全庫唯一遞增 revision 的路徑是 `AppendSource`。因此「取得新筆錄回答後更新相關事實及受影響的分析結果」目前**不可能發生**。
7. **筆錄規則有 4 項無實作路徑**：報案人主張罪名與 AI 候選分離（無儲存位置）、AI 重構使用者自輸入問句（無命令）、僅未填答問句可重生（無重生功能，故無護欄）、使用者主動追問不受一次限制（`FollowUpGenerate` 無呼叫端）。
8. **法源權威未進產品路徑。** 離線法源 manifest 只覆蓋 GC-01～07 的 10 筆引用（9 VERIFIED、1 UNVERIFIED），且分析 run 沒有掛法源版本；構成要件知識目前由模型自由生成（issue #19 未決）。
9. **指定的競品案例與「本次對話六階段產出」皆未保存** → `EVIDENCE_MISSING`（詳見稽核第 5、6 節）。因此本計畫的六階段關聯屬於**自主設計候選方案**，不得以競品答案作唯一正確標準。

**一句話**：AI 會「講」六階段，資料模型只「記」了其中三段，而且三段之間沒有鍵。使用者的痛點不是分析文字不夠多，而是**無法沿著一條可追溯的關係走完六階段，並在回答後只重算受影響的部分**。

---

## 2. Goal（目標）

讓承辦人能在同一個虛構案件上，**從案件事實一路走到候選罪名、構成要件、核心爭點、證據缺口與角色化筆錄問句**，且：

1. 每一步的產出都能沿識別碼回追到上一步（事實→罪名→要件→爭點→缺口→問句→回答）。
2. 每一步的法律依據都能顯示**法條鍵、法源版本、生效日、核驗狀態**；未核驗者不得顯示為已核驗。
3. 取得新回答後，**只**重評受影響的要件／爭點／缺口；未受影響者維持有效；舊分析版本保留、可追溯、不就地改寫。
4. 筆錄現行規則（角色化、開放式第一題、人工確認、回答不可覆寫、拒絕如實保存）**不被削弱**。
5. 全程只使用虛構資料；不以競品輸出作為正確標準；不以單次模型輸出宣稱法律品質。

**完成定義（本輪之後的實作輪）**：同一虛構案件可走完六階段並在 UI 上看到每段的上游依據與下游影響；回答一題後，系統指出「哪些要件／爭點／缺口受影響」並只重評那些；所有引用可離線核對；既有 336 項測試與 31 步 E2E 不退化。

---

## 3. Existing Architecture（可直接重用的既有資產）

| 層 | 可重用資產 | 位置 | 重用方式 |
|---|---|---|---|
| Domain | `CaseId`／`SourceId`／`FactId`／`QuestionId`／`AnswerId`；`FactConfidence`；`SourceReference`（含逐字取出與 surrogate 防護）；`ElementStatus`／`ElementInference`／`GapCategory`；`AnalysisRunRecord`／`AnalysisRunView.IsStale`；`QuestionOrigin`／`QuestionAskedState`／`QuestionOpeningState`／`OpeningQuestionTemplate` | `src/Judicial3.Domain/*.cs` | 直接擴充（新增 `IssueId`、`GapId` 狀態、`FactKind`、`AnswerKind`），不重建 |
| Storage | v1–v13 schema 與遷移鏈（每步先備份、DDL＋`user_version` 同交易）；append-only 觸發器（fact／participant／answer／analysis_*）；`AppendSource` 的四路 STALE 級聯；`ai_operation` 稽核（begin／complete／discard／supersede）；`legal_source`／`legal_source_verification` | `src/Judicial3.Storage/*.cs` | 新增 v14、v15、… 遷移；沿用級聯與稽核樣式（新表一律 append-only＋同案觸發器） |
| Ai | `AnalysisContract.Validate/Parse`（含引文逐字、值域、`requiresHumanReview`）；`QuoteLocator`；`QuestionPrompt`（角色化）；`QuestionReferencePolicy`；`AiGateway`（預覽→票據→送出→還原）；`PolicyEngine`＋`PrivacyGateway` | `src/Judicial3.Ai/*.cs`、`Rules/analysis-prompt.txt` | 契約**加欄位**不換格式；法源鍵可由解析後的結構再落庫，不新增格式負擔 |
| Application | `CaseApplication` facade（`ICaseStore`）；`CaseHost.OpenOrCreate` 組裝；`BackupFilePolicy` | `src/Judicial3.Application/`、`src/Judicial3.Composition/` | 每票新增 facade 方法，Desktop 只加命令白名單項 |
| UI | 6 個頁籤（來源與事實／AI 分析與覆核／詢問與筆錄／條陳／相片／設定）；單一 `postMessage` 命令通道＋`WebMessageTrustBoundary`；元素級分析表、STALE 標示、問答卡 | `src/Judicial3.Desktop/ui/*`、`Program.cs` | 在既有頁籤內加區塊（示例：分析頁籤加「候選罪名處分」「核心爭點」；詢問頁籤加「缺口→問句」），不新增框架 |
| 驗證 | `UiHarness`（UIA＋CDP，`--phase3-e2e`／`--phase4-e2e`，含無 Key fail-closed 與唯讀 SQLite 佐證）；`FictionalAnalysisFlowTests`（真 DB＋假 provider 的跨層整合）；`SourceCheck`／`RestoreCheck`／`TemplateCheck`；`evaluation/round0/pipeline`（`lock-check.mjs` 多取樣閘門） | `tools/`、`tests/`、`evaluation/round0/pipeline/` | 六階段 E2E 以 `--six-stage-e2e` 形式擴充 `UiHarness`；整合測試以 `FictionalAnalysisFlowTests` 為樣板 |
| 治理 | `CONTRACTS.md` 六條硬規則；ADR 0001（保留 `document_version`）；`GLOSSARY.md`；`APPROVAL_RECORD_*` | `judicial3-product/CONTRACTS.md`、`docs/adr/`、`GLOSSARY.md` | 新表與新命令須符合六條硬規則；名詞沿用 glossary |

**不得重建（已完成且有測試）**：元素級分析契約與儲存、引文定位、外傳逐次確認、角色化問句契約、開放式第一題與回答 append-only、來源修訂 STALE 級聯、法源離線快照、Round 0 評測管線與鎖版閘門。相關票僅「加欄位／加關聯／加命令」，不得重寫。

**既有但未接線、可作基底者**：`candidate_offense`（v14 DDL 與遷移）、`participant_role_assignment`／`inquiry_session`／`question_plan_item`／`pending_check`／`pending_check_coverage`（v11）。是否沿用或重設，須於 T01／T03／T04 明列決定；不得兩套並存。

---

## 4. Target Behavior（六階段的輸入、輸出、證據關係、更新方式）

**識別碼鏈（目標）**

```
CaseId
 ├─ SourceId(revision) ──► SourceReference(sourceId, revision, start, len)
 │        ▲                        ▲              ▲
 │        │                        │              │
 ├─ FactId ──(fact_source)─────────┘              │
 │   │ kind: KnownFact/PartyStatement/AiInference/Unknown
 │   │
 ├─ CandidateOffenseId ──(run_id, source_refs, legal_article_key)──┐
 │        │ claimed_by: ReporterClaimed / AiProposed / OfficerAdopted │
 │        │
 ├─ AnalysisRunId ──► AnalysisElementId ──(offense_id, article_key)───┤
 │                              │                                   │
 │                              ▼                                   │
 │                        IssueId(core_issue) ◄──(many-to-many)──────┘
 │                              │
 │                              ▼
 │                         GapId ──► QuestionId ──► AnswerId
```

| 階段 | 輸入 | 輸出（必備欄位） | 證據關係 | 更新方式 |
|---|---|---|---|---|
| 1 案件事實 | 案情文字（來源）、當事人、可選結構化欄位 | `SourceRecord`（append-only，revision）；`Participant`（角色）；`FactRecord`（`kind`、`confidence`、`sources[]`） | 每筆事實至少 1 個逐字來源座標；`kind` 區分已知事實／當事人陳述／AI 推論／未知 | 只追加；新來源→revision＋1→下游 STALE（既有） |
| 2 候選罪名 | 事實／來源、案件行為時點 | AI 候選（`offense`、`status` true／false／unknown、`reasonsFor/Against`、`basisQuotes`）；`ReporterClaimedOffense`（報案人主張，獨立）；承辦人處分（採納／排除／恢復＋人＋時間＋理由） | 每個候選帶 `run_id`、來源座標、（可選）法條鍵；主張罪名與 AI 候選分表 | 重跑=新 run；處分只追加；候選不得因重跑被刪除，僅標示被取代 |
| 3 構成要件 | 候選罪名、（已核驗）法條版本、事實 | `AnalysisElementRecord`（要件、狀態四值、推論三值、支持／反證、引文座標）＋`article_key`＋`law_version`＋`element_fact_refs[]` | 要件→法條（鍵＋版本＋雜湊＋核驗狀態）；要件→事實（FactId）或→來源座標（二擇一，須標明） | run 綁 source revision；來源前進→讀取時 STALE；不得就地改寫 |
| 4 核心爭點 | 多候選＋其要件狀態／反證／矛盾；案件行為時點 | `IssueId`、爭點陳述、類型（事實／法律）、狀態（未調查／調查中／已釐清／仍矛盾）、`element_refs[]`、`offense_refs[]`、`basis_quotes[]`、來源 | 爭點→要件（多對多）；爭點→罪名（多對多）；法律爭點→法條鍵 | 由要件狀態推導草稿；人工確認後才生效；要件變動→重算受影響爭點（舊版保留） |
| 5 證據缺口 | 爭點、（未滿足／未知）要件 | `GapId`、類別（主觀／客觀／程序）、查什麼＋怎麼查、`issue_refs[]`、`element_refs[]`、狀態（待查／已取得／無法取得）、狀態依據 | 缺口→爭點（必填至少 1）；缺口→要件（可選）；取得之證據→來源座標 | 新增回答或新來源→只更新受影響缺口狀態；狀態變更留痕 |
| 6 筆錄追問 | 缺口、受詢人角色、既有問答、手冊規則 | `QuestionRecord`（`gap_refs[]`、`target`、`role_snapshot`、`purpose`、`origin`、`parent_question_id`）；`AnswerRecord`（`kind` 已答／拒絕／未知） | 問句→缺口（必填）；問句→要件／爭點（可選）；回答→問句；回答→（人工確認後）事實／來源 | 只追加；重生僅限 0 筆回答；重構產生新草稿；回答不得覆寫 |

**跨階段更新語意（本計畫的核心）**

1. 來源前進（`AppendSource`）＝既有語意：revision＋1、`analysis_draft`／`brief`／有連結 `question` 轉 Stale、Pending `ai_operation` 轉 Superseded。**不改**。
2. 回答保存＝**不**直接改分析；先寫 `answer_record`（append-only）。若承辦人確認「此回答列為案件陳述」，才追加一筆陳述型來源（`source_kind=Statement`，附 `answer_id` 溯源），此時才走第 1 條的 revision 級聯上限。
3. 重評＝以「本次 revision 差異所觸及的 tail set」計算受影響集合：回答所綁定的缺口→爭點→要件→候選；只把該集合標示 `NeedsReEvaluation`，其餘維持 `有效`。重評產生**新 run**（舊 run 保留，記錄 `superseded_by_run_id`）。
4. 任何階段都不得就地改寫或刪除舊產出；只能追加新版本並標示取代關係。

**UI 目標（不美化，只求可走）**：分析頁籤顯示「候選罪名（含報案人主張，分欄）→ 要件（含法條版本與核驗狀態）→ 爭點 → 缺口（含狀態）」四段可展開關聯；詢問頁籤顯示「本題來自哪個缺口／爭點」，回答後顯示「受影響項目」清單與「重評」按鈕（僅重評清單內項目）。

---

## 5. Data Integrity（資料完整性規定）

以下九條為**驗收條件**，不是原則宣示。每條都要能在程式或測試中被指出來。

| # | 規定 | 實作機制（目標） | 現況 |
|---|---|---|---|
| I1 | 已知事實、當事人陳述、推論、未知**分開** | 事實增 `FactKind{ KnownFact, PartyStatement, AiInference, Unknown }`；AI 產出只能落 `AiInference`，且必須帶逐字引文；無引文→只能 `Unknown` | 目前只有 `FactConfidence` 一個列舉，且無 AI 寫入路徑（＝偏嚴格，可擴充） |
| I2 | AI **不得自行補造**案件事實 | 契約層：`basisQuotes` 必須逐字命中假名化輸入，否則整批拒收；落庫層：`QuoteLocator` 對來源原文定位，任一失敗即整批中止（皆已實作）；新增：AI 不得寫入 `fact` 表（無命令） | 已實作（`AiContracts`、`Program.cs` `SaveAnalysisResult`） |
| I3 | 候選罪名**不代表**犯罪成立 | `status` 只允許 true／false／unknown；`requiresHumanReview:true` 強制；UI 固定顯示「候選，非認定」；不得以候選數或 status 作任何「成立」展示 | 已實作（契約與 UI 標示） |
| I4 | 構成要件必須對應**法條**及**事實** | 要件落庫帶 `article_key`（法規＋條＋項＋款）、`law_version_id`、`verification_status`；並帶 `fact_refs[]` 或明確標「僅來源座標、尚未結構化為事實」 | 缺（`legal_source_digest` 固定 null、無 FK、無 fact 關聯） |
| I5 | 爭點必須對應**構成要件** | `core_issue_element(issue_id, element_id)` 至少一筆；無對應要件的爭點不得存在 | 缺（無爭點實體） |
| I6 | 證據缺口必須對應**爭點** | `analysis_gap_issue(gap_id, issue_id)` 至少一筆；缺口另可連要件 | 缺 |
| I7 | 筆錄問句必須對應**具體缺口** | `question_gap(question_id, gap_id)` 至少一筆（人工自訂問句若無缺口，須明確標為 `ManualNoGap` 並記錄理由） | 缺 |
| I8 | AI 分析須保留**來源、版本、驗證狀態** | 沿用 `AnalysisRunRecord`（`source_revision`／`rule_version`／`model_version`／`input_digest`／`raw_json`／`operation_id`）；新增 `legal_source_digest` 實際填入與逐要件法源鍵 | 部分（run 已完整，法源欄未填） |
| I9 | 覆蓋率不得以「已產生題目」充當「已證明」 | 覆蓋率只由要件狀態與缺口狀態計算；未詢問→`NOT_ASKED`；無證據→`NO_EVIDENCE`；矛盾→`CONFLICTING_EVIDENCE`；法律不明→`LEGAL_UNCERTAIN`（沿用 `WEB_RE_PRODUCT_FINDINGS.md` F-03 之欄位構想，須自行實作與測試） | 缺 |

---

## 6. Interview Rules（既有筆錄規則的保留與落點）

| # | 規則 | 落點 | 現況 |
|---|---|---|---|
| Q1 | 報案人主張提告罪名與 AI 候選罪名**分開** | 新增 `reporter_claimed_offense`（案件、陳述人、罪名文字、來源座標、時間）；UI 分欄顯示；AI 不得寫入此表 | 缺（M5／G12） |
| Q2 | 依受詢問人**角色**產生不同問句 | `QuestionPrompt` 四角色規則＋`role_snapshot` 落庫 | 已實作（A8）；補角色快照 |
| Q3 | 依既有**筆錄手冊**規定安排問題 | 手冊（`docs/reference-forms/1150602-全文版-警察偵查犯罪手冊全文版.pdf`、署頒例稿）之順序規則需先人工核對成清單；可機器檢查者（例如開放式第一題優先）強制，其餘列人工檢核清單 | 部分（僅開放式第一題順序強制，A9） |
| Q4 | 使用者可**自行新增**問句 | `question.add`（`origin=Manual`） | 已實作 |
| Q5 | 使用者可要求 **AI 重構**自行輸入的問句 | 新命令：以使用者原問句＋案件來源為輸入，產生**新草稿**（`origin=AiReframed`、`parent_question_id` 指向原問句）；原問句一字不動 | 缺（M7） |
| Q6 | **尚未填入回答**的問句才能重新生成 | 重生命令之護欄：`SELECT COUNT(*) FROM answer_record WHERE question_id = ?` 必須為 0，否則拒絕；舊草稿標 `Superseded` 但保留 | 缺（M8） |
| Q7 | 使用者**主動要求追問，不受一次限制** | 追問只由使用者動作觸發（`trigger=UserRequested`）；不設自動輪數上限；每次追問記錄 `parent_question_id`、來源缺口、依據引文 | 缺（`FollowUpGenerate` 無呼叫端；M3／G9） |
| Q8 | 已填寫的回答**不得覆蓋** | DB 觸發器 `answer_no_update`／`answer_no_delete`；`RecordAnswer` 只 INSERT | 已實作（A10） |
| Q9 | 「拒絕回答」**如實保存** | 回答增 `AnswerKind{ Answered, Refused, Unknown }`；`Refused` 保存原文並保留，且不得使對應缺口自動變為已覆蓋 | 缺（M6） |
| Q10 | 新回答**只使受影響的分析**重新評估 | 影響集合＝回答→問句→缺口→爭點→要件→候選；僅此集合標 `NeedsReEvaluation`；重評產生新 run | 缺（M4／G8） |
| Q11 | **不得無故刪除**既有問答紀錄 | 問句與回答皆 append-only；重生／重構皆為新增版本＋標示取代，不刪除 | 部分（回答已有觸發器；問句尚無「不可刪」命令，因無刪除命令） |

---

## 7. Legal Sources（法源）

**權威順序（寫死，衝突時依此裁決）**

1. 全國法規資料庫（`law.moj.gov.tw`）之現行條文與沿革：法條文字、條號、生效／修正日。
2. 司法院裁判書系統之裁判原文（含字號、法院、日期、全文）：裁判見解。
3. 機關核頒之手冊／例稿（僅供程序與問句體例，不作為犯罪成立之法源）。
4. 模型生成之說明（只能標「AI 草稿、未核驗」，**不得**升格為法源）。

**版本與行為時**

- 每條引用須落：`article_key`（法規識別＋條＋項＋款）、`law_version_id`（版本日／修正紀錄號）、`effective_from`／`effective_to`、`text_sha256`、`verification_status`。
- 案件須記 `conduct_time`（行為時）。引用時比對 `conduct_time` 是否落在該版本有效期間；若引用到行為後修正版本，**必須同時顯示行為時版本**，否則視為未核驗。
- 無法取得行為時版本者，標 `LEGAL_SOURCE_UNVERIFIED`，不得以現行法代替並宣稱已核驗（此即 RE 研究 F-04 的產品化要求；F-04 為競品缺陷觀察，非本法源）。

**核驗狀態（三態，不得混用）**

| 狀態 | 意義 | 顯示 |
|---|---|---|
| `VERIFIED` | 已有官方原文快照、雜湊相符、人工核對條號與文字 | 顯示「已核對（來源、版本、日期）」 |
| `LEGAL_SOURCE_UNVERIFIED` | 有引用但查無官方原文／版本不明／僅模型主張 | 顯示「待核對」；不得代填條文；不得計入「已驗證」 |
| `OUT_OF_SCOPE` | 非本案主張（例如僅為背景說明） | 顯示「未採為依據」 |

**裁判引用**

- 每筆裁判須有：法院、字號、裁判日期、官方連結或離線快照檔＋SHA-256；缺一項即 `LEGAL_SOURCE_UNVERIFIED`。
- 引用「意旨」時，須以逐字引文定位到該裁判原文；定位失敗即不得顯示該見解。
- 不得新增未經核對的法條或裁判意旨；不得以競品輸出代替官方原文。

**現有資產與缺口**

- 已有：`evaluation/legal-sources/manifest.json`（10 筆 citationIndex：9 `VERIFIED`、1 `LEGAL_SOURCE_UNVERIFIED`；`unresolvedCitations` 明列查無者；`caseDataLeakCheck` 203 片段、0 違規；`outboundPolicy` 僅送公開法源識別字）；產品端 `legal_source`／`legal_source_verification` 表與 28 項測試。
- 缺口：分析 run 未綁法源（`legal_source_digest` 固定 `null`）；要件無 `article_key`／版本；構成要件知識來源未定（issue #19）；manifest 僅覆蓋 GC-01～07。
- 本輪不做：不新增未核對條文；不擴大競品查詢；不改用 AI 自行生成的法條當來源。

---

## 8. Validation（驗證方法）

### 8.1 先核對 Round 0 是否已有「經人工審定」的資產

| 資產 | 是否經人工審定 | 證據 | 可否稱「黃金案例」 |
|---|---|---|---|
| `GOLD_CASES_v1.0.json`（GC-01～07） | 是（業務所有者 2026-11-10 核定） | `APPROVAL_RECORD_2026-11-10.md`（三項核准） | 可，限「已核定黃金案例」 |
| `GOLD_CASES_v0.2.json`（GC-01～10） | 是（2026-11-11 追加核定 AQ-3～8） | `APPROVAL_RECORD_2026-11-11.md` §6 | 可，但須註明 `documentKind` 與 `SCORING_LOCK.caseSet.approvedFile` 治理不一致（U6） |
| `SCORING_LOCK_v1.1.json` | 是（`lockedAtUTC` 2026-11-11T09:00Z） | 同上；`lock-check.mjs` PASS | 可 |
| B0 基線（Round 8） | 是（多取樣、鎖版閘門 PASS） | `ROUND_8_BASELINE.md` | 可作**機械比較基線**，非法律品質驗收 |
| `FRAUD_CASES_v0.1.json` | **否**（`NOT_REVIEWED`） | 檔案自載 | 不可；只能稱「工程樣本」 |
| `INTERVIEW_CASES_DRAFT_v0.1.json` | **否**（`DRAFT_NOT_HUMAN_REVIEWED`） | 檔案自載 | 不可；只能稱「草擬測資」 |
| `evaluation/round0/runs/*` | 不適用（是模型輸出） | 各 run 目錄 | 不可；只能稱「模型輸出紀錄」 |
| 競品 A／B／C | 未保存 | 稽核第 5 節 | 不可；`EVIDENCE_MISSING` |
| 本次對話六階段產出 | 未保存 | 稽核第 5 節 | 不可；屬自主設計候選 |

**命名規則**：只有同時具備「檔案內 `humanReviewStatus=APPROVED`」與「對應 `APPROVAL_RECORD_*` 條目」者，才可寫「已核定黃金案例」。其餘一律寫「工程樣本（未經人工審定）」。稽核與後續文件不得再混用。

### 8.2 測試層級與入口（優先沿用既有）

| 層 | 入口 | 用途 | 是否需新介面 |
|---|---|---|---|
| 單元 | `tests/Judicial3.Domain.Tests`、`Storage.Tests`、`Ai.Tests`、`Privacy.Tests` | 契約、守門、級聯、還原邊界 | 否 |
| 跨層整合 | `tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`（真 SQLite＋假 `IAiClient`） | 六階段主線與回答後重評的**首選 seam** | 否（擴充既有事實） |
| UI E2E | `tools/Judicial3.UiHarness`（`--phase3-e2e`／`--phase4-e2e` 樣板；新增 `--six-stage-e2e`） | 實際桌面操作、唯讀 DB 佐證、無 Key fail-closed | 是（新劇本檔，理由：需驅動新頁籤區塊與新命令；沿用既有 CDP 基建，不重建架構） |
| 品質評測 | `evaluation/round0/pipeline/run.mjs`＋`lock-check.mjs`（≥3 取樣、鎖版尺規） | 候選罪名／要件／缺口的機械比較 | 否（加案例與欄位） |
| 人工 | 法源核對紀錄、法律實務審閱 | 法律品質 | 否（流程既有） |

**為何優先 `FictionalAnalysisFlowTests`**：它已同時具備真 SQLite schema、真 `CaseHost`、真 `AiGateway` 票據流程與假 provider，可在無 API Key 環境完整驗證「事實→分析→落庫」；且 CI 已跑。新增 UI 劇本僅在需要證明「使用者真的按得到」時才加，理由寫在 T06。

### 8.3 必備驗證情境（至少 7 項）

1. 原始案件分析（完整六階段走通，每段可回追上游）。
2. 單一關鍵事實變因（只改一個事實，受影響集合正確、其餘不動）。
3. 事實不足的案件（不得補造；缺口狀態與未知標示正確）。
4. 多罪名競合或區別（同一爭點跨兩罪名只出一次；差異事項另生問句）。
5. 筆錄回答後的分析更新（新回答→受影響重評→新 run；舊 run 保留）。
6. 已填寫問答不被覆蓋（重送／重生／重構皆不得改寫既有回答與已提出問句）。
7. 無法核實法律來源時的處理（顯示待核對、不得計入已驗證、不得中斷本機作業）。

### 8.4 通過門檻

- 工程門檻（可自動判定）：上述 7 項在整合測試或 E2E 有可重跑步驟與證據檔；336 項既有測試 0 回歸；`lock-check.mjs` 對品質評測證據 PASS；無 Key 時 fail-closed。
- 法律門檻（只能人工）：法源核對紀錄齊備、引用逐字可定位、行為時版本已確認。**自動測試通過不等於法律品質驗收**，文件中不得如此宣稱。

---

## 9. 優先順序與依賴

| 優先 | 票 | 內容 | 前置 |
|---|---|---|---|
| P0 | T00 | 證據與法源基準凍結（文件／資料，不改產品程式） | 無 |
| P1 | T01 | 事實分類＋候選罪名可追溯（含報案人主張分離、修復 `candidate_offense` 可達） | T00 |
| P1 | T02 | 構成要件↔法條版本↔事實 綁定（delta，不重建分析引擎） | T00、T01 |
| P1 | T03 | 核心爭點模型與要件／缺口連動（0→1） | T02 |
| P2 | T04 | 缺口→角色化問句（含人工新增、AI 重構、重生護欄、追問） | T02、T03 |
| P2 | T05 | 回答保存後選擇性重評（含拒絕回答型別、不可覆寫） | T01、T03、T04 |
| P3 | T06 | 六階段端到端驗證與法律品質報告 | T01–T05 |

**明確排除（不得成為必要依賴）**：工具升級、競品逆向工程、UI 美化、系統全面重構、更換資料庫、新增 AI 供應商、補跑競品查詢。M0–M3／RE 研究只作背景與缺陷線索；`product/gold/PLAN.md` v0.2 已定「逆向工程不是核心 blocker」。

---

## 10. 風險與緩解

| # | 風險 | 緩解 |
|---|---|---|
| R1 | 升 schema 版本會打破多處硬編碼 13 的測試斷言（`MigrationAndGuardTests`、`OpeningQuestionTests`、`LegalSourceOperationTests`） | 同一票內同步更新斷言；加「v13→v14 遷移後資料保留」與「v14 不可降級」測試；先備份再迁移 |
| R2 | 把回答當「來源」會模糊卷證與陳述 | 來源增 `source_kind`；陳述型來源必帶 `answer_id`；UI 明確標「當事人陳述，非已證事實」 |
| R3 | 全量 STALE 會讓每次回答都重算全部，失去「只受影響」 | 以關聯尾集合計算 `NeedsReEvaluation`；未受影響 run 保持有效；測試「無關回答不使分析過期」 |
| R4 | 法條版本漂移或行為時法誤用 | `law_as_of(conduct_time)` 查詢；缺行為時版本即 UNVERIFIED；顯示雙版本 |
| R5 | 模型虛構法條／裁判字號 | 契約層逐字引文已擋一半；新增法條鍵解析（必須命中快照）與裁判鍵解析；解析失敗即 UNVERIFIED，不得寫成已核驗 |
| R6 | 筆錄手冊順序無法全數機器化 | 只強制可判定者（開放式第一題、角色適格、不重複問同一封閉事項）；其餘列人工檢核清單並標 NOT_VERIFIED |
| R7 | 黃金案例治理不一致（U6）導致驗收基準漂移 | T00 先凍結「本次採用的基準檔＋雜湊＋生效範圍」；未對齊前不以 v0.2 作全案比較 |
| R8 | 兩套罪名表示（Domain／Ai）长期並存 | T01 明定以 `CandidateOffenseId` 為唯一鍵，AI 字串僅在邊界轉換；加架構測試禁止新程式以字串當鍵 |

---

## 11. Out of Scope（本計畫不做）

- 任何真實案件處理、正式對外服務、法律意見輸出。
- 新罪名知識庫的大規模建置（只做第一個驗證主題所需）。
- 競品功能對等、競品原文重建、再消耗 TaiLexi／LawBank 額度。
- 資料庫替換、桌面框架替換、AI 供應商新增、工具鏈升級。
- UI 視覺美化、報表排版、Word 公文書流程變更（ADR 0001 維持）。
- 多機同步、多人協作、雲端部署。
- 未被要求的自動化：自動追問迴圈、自動事實認定、自動法律結論。
