# 隱含不變量登記表（2026-12-11）

分類：✅ 可證明（限定版）／❌ 有反例／⚠️ 規格未定。每條給守衛證據與反例序列；
反例均為靜態推導，未逐一執行（FsCheck 落地後以屬性測試鎖定）。

| ID | 不變量 | 判定 | 關鍵證據 |
|---|---|---|---|
| I-01 | 來源推進必令依賴結果 STALE | ✅ 限定版；❌ 通用版 | `SourceStore.cs:466-522` 單交易 CAS＋四段 UPDATE；反例：無來源連結的手動問句（`ContentStore.cs:131` 允許 sources=[]）推進後仍 Confirmed |
| I-02 | 外傳必經 Privacy Gateway＋一次性票據 | ✅ AiGateway 路徑；❌ 型別封裝 | `AiGateway.cs:196-241` 九欄比對＋`EgressTicket.cs:107-111` Interlocked 一次性；反例：`GeminiClient` public 建構子可直接 `new` 繞過（現行呼叫圖未破，屬紀律非型別強制） |
| I-03 | 真實案件政策 fail-closed | ✅ Real 路徑；❌ synthetic 偽裝 | `ApprovalBaseline.cs:130-144` 逐項 Block；反例：`syntheticOnly:true` 建 Gateway 只查 provider 白名單（`:126-129`），傳真實文本即放行，與 `SECURITY.md:66` 牴觸 |
| I-04 | 外傳副本去識別化完整 | ❌ 已破（設計自承） | `PrivacyGateway.cs:14-15,68-84` 只遮已登錄參與者姓名；未登錄電話/帳號/案號原文直出，靠人工預覽 |
| I-05 | 拒絕回答不得視為已覆蓋 | ✅ FollowUp 引擎；❌ Coverage 寫入 | `FollowUpEngine.cs:97-103` 權利停止；反例：`SourceStore.Inquiry.cs:457-475` `AddPendingCheckCoverage(answered:true, sufficient:true)` 無存在性驗證即可寫入已覆蓋 |
| I-06 | 備份/還原原子性 | ❌ 目標目錄未原子；✅ 原庫保全 | `CaseApplication.cs:159-166` 複製無 temp+rename，中途被殺留半成品；驗證失敗殘留 `-wal/-shm` 使目標永久非空被拒；舊版備份還原觸發就地遷移致 SHA 不符 |
| I-07 | Schema 遷移冪等＋資料保全 | ⚠️ 大部分 ✅；❌ v17 資料遺失 | v16→v17 `SourceStore.Analysis.cs:567-569` DROP COLUMN 再 ADD 預設值，`VERIFIED/FAILED/OUTDATED` 全洗為 `LEGAL_SOURCE_UNVERIFIED` |
| I-08 | 問句必連結要件/缺口/來源 | ❌ 通用版；✅ FollowUp/Planner 路徑 | 手動 `AddQuestion(sources=[])` 可成功（`ContentStore.cs:125-156`）；`question_meta` 三欄 nullable 無 FK（`Inquiry.cs:533-537`） |
| I-09 | 永遠不輸出法律結論 | ⚠️ 欄位版 ✅；語意版規格未定 | 本地引擎硬編 WITHHELD（`FraudDebtAnalyzer.cs:215,234,238`）；AI 契約接受 `status:"true"` 逐字落庫（`AiContracts.cs:127-129`、`Analysis.cs:352`）——「candidate=true 算不算法律結論」未定義 |
| I-10 | Append-only 與狀態轉移 | ✅ 問句/條陳/來源（trigger）；❌ analysis_draft/question_meta | DB trigger 強制（`SourceStore.cs:35-41,90-113`）；`analysis_draft` 僅 CHECK 無轉移 trigger，直連 SQL 可 Stale→Confirmed；`question_meta` upsert 可任意改寫 |
| I-11 | 命令白名單=派送表＋通道活性 | ❌ 已破（活性已修） | 派送表含白名單外 10 命令（`Program.cs:132-134,158-159,190-192,201-202`），UI 未呼叫、測試未覆蓋，屬不可達死命令；活性：10,000 上限滿載永久拒絕——**本輪已修**（視窗淘汰＋測試更新） |
| I-12 | AI 批次全有全無 | ✅ 單一方法；❌ 跨呼叫組合 | `ContentStore.cs:301-369` 單交易；`OfflineLegalResearchApplication.cs:83-114` 先後多次交易，第 k 題 meta 失敗留半套 |

## 修復提案（依風險排序；刪除類不在此列）

1. **I-05（P0，最小）**：`AddPendingCheckCoverage` 寫入前於同交易驗證 `answer_record` 存在且問句 Confirmed，
   不符拒絕落庫。無 schema 變更，補 FsCheck 存在性屬性。
2. **I-07（P0）**：新遷移改為保留資料的 COLUMN 重命名路徑（未來 v16→v17 不再遺失）；
   已遷移 DB 的歷史值不可復原（除非遷移備份尚存），須於登記註記並通知受影響副本。
   補「遷移→降 pragma→再遷移→比對列」迴歸測試鎖定。
3. **I-11 死命令（P1 決策）**：白名單為權威。`participant.role.*`、`question.meta.*`、`field-mapping.*`、`legal-source.*`
   處置二選一：補 UI＋契約，或刪除派送 handler（刪除待核准）。本輪不擴大暴露面。
4. **I-02 封裝（P1）**：clients 改 `internal`（經 `InternalsVisibleTo` 供測試），建構限 Composition 層；
   NetArchTest 加規則禁止非組裝層 new client。假票需 covered hash 全對才成立，風險中低，勿過度工程。
5. **I-03 synthetic（P0 規格）**：`syntheticOnly` 應綁資料來源而非建構子 bool——由呼叫端宣告資料類別且
   synthetic 分支同樣要求 baseline 存在；或在 Desktop 層強制，真實路徑已 fail-closed（`Program.cs:1953,2021`）。
6. **I-06 還原（P1）**：複製改 temp 目錄＋驗證通過後 rename 換入；失敗清理含 `-wal/-shm`；
   備份失敗清殘檔（`SourceStore.cs:611-625`）。
7. **I-10 DB 層補強（P1）**：遷移 v21 給 `analysis_draft` 補狀態轉移 trigger（比照問句），
   `question_meta` 補轉移約束或改 append-only 事件表（設計權衡，需 ADR）。
8. **I-01/I-08（P1 規格）**：先由領域負責人定義「依賴」集合（無連結問句是否應 STALE）再改碼；
   定義前僅能證明限定版。手動路徑要求 sources 非空屬行為變更，須產品確認。
9. **I-04（已知限制）**：維持人工預覽揭露；自動遮蔽擴充（電話/帳號模式）屬 PRIV-005 路線，
   屬性測試只能測已知模式召回率，不可宣稱不可再識別。
10. **I-09（規格未定）**：先定義「candidate status=true 是否違反 WITHHELD」；定義前維持現況並登記，
    不以 Gloss 代替裁示。另 `requires_human_review` CHECK 允許 0 與契約層強制 true 雙標，建議收緊 CHECK。
11. **I-12（P1）**：`SaveQuestionMeta` 併入受理批次交易或改為可重跑的冪等補寫＋完成標記；勿宣稱跨呼叫原子。

## 形式化工具選型（現實評估）

- **FsCheck（C#，立即可用，本輪已導入 Privacy.Tests）**：純函數（PolicyEngine、RightsGuard/FollowUpEngine、
  Pseudonymizer、FraudDebtAnalyzer 核心）、狀態序列（真 SQLite 隨機操作序列斷言限定版 I-01/I-10）、
  遷移保全迴歸（I-07，對暫存庫）。
- **TLA+/Alloy（只建小模型，不驗全程式）**：CAS 併發（I-01）、Claim/Ticket 一次性（I-02）、
  copy-verify-crash（I-06）、交易間 crash（I-12）、狀態機封閉性列舉（I-10）。驗證對象是協定，
  結果映射回程式不變量；Alloy 適合關聯孤兒（I-08）。
- **Lean/Dafny（可選，僅三處純函數）**：PolicyEngine、RightsGuard+Classify、FraudDebtAnalyzer 核心。
  SQLite/WinForms/HTTP 邊界無法進入證明，全專案 Lean 不現實，不建議。
- 已有真守衛集中在三處（AppendSource 單交易述詞、AiGateway 票據管線、SQLite trigger），
  限定版皆可證；上表修復即把「紀律」升級為「守衛」。

## 第二階段執行狀態（2026-12-11 續）

| ID | 狀態 | 落地證據 |
|---|---|---|
| I-01 | 限定版維持；通用版定義待定（未改行為） | 無連結問句是否應 STALE 屬領域定義，未代為裁示 |
| I-02 | 大部修復 | clients 改 internal＋IVT（Composition/Ai.Tests）；殘留：EgressTicket init 屬性公開、自鑄假票需湊齊九欄雜湊，風險中低 |
| I-03 | 修復 | synthetic 分支要求 DataClasses 非空；連線探針宣告「合成探針」、虛構測試宣告「虛構案情」；Policy 矩陣屬性鎖定 |
| I-04 | 未修（已知限制） | 維持人工預覽揭露，自動遮蔽擴充屬 PRIV-005 路線 |
| I-05 | 修復 | `AddPendingCheckCoverage` 同案/存在/answered 守衛＋5 測試 |
| I-06 | 修復（主路徑） | 備份失敗清殘檔；還原 temp-copy→rename、失敗清 sidecar＋空目錄斷言；舊版備份還原觸發就地遷移致 SHA 與備份不同屬既有語意，維持並註記 |
| I-07 | 修復（未來遷移） | v17 改 rename→add→copy→drop＋半成品守門＋VERIFIED 保全迴歸測試；已遷移 DB 歷史值不可還原（常數註記明示） |
| I-08 | 未改行為 | 手動路徑 sources 非空屬行為變更，待產品定義（同 I-01） |
| I-09 | 未修（規格未定） | candidate=true 定義待裁示；`requires_human_review` CHECK 雙標未收緊（需遷移，併下表待辦） |
| I-10 | 部分修復 | v21 補 analysis_draft 狀態轉移 trigger；question_meta upsert 任意改寫未修（需事件表設計） |
| I-11 | 修復 | 活性（第一階段）＋移除 10 條不可達派送項；handler 方法保留不可達，待刪除核准一併移除 |
| I-12 | 部分修復 | meta 整批單交易；run/operation/questions/meta 跨交易窗口殘留（全合一交易需重構 AddAnalysisRun 介面，列待辦） |

## 第三階段執行狀態（2026-12-11 續）

| ID | 狀態 | 落地證據 |
|---|---|---|
| I-01 | 依規格正名（不改行為） | F-03 矩陣與 `QuestionStaleTests.UnlinkedQuestionsAreNotMarkedStaleBySourceRevision` 明示：依賴以 question_source 連結定義，未連結之手動/程序問句不受來源推進影響係設計，非缺陷 |
| I-04 | 部分修復 | PrivacyGateway 自動遮蔽手機/市話/Email/身分證字號格式（參與者 span 優先、去重疊）＋限制聲明更新＋3 測試；地址/帳號/車牌/案號/未登錄姓名仍不在範圍（聲明明示） |
| I-08 | 部分修復 | `SaveQuestionMetaCore` 要求 element 非空；meta 欄位 nullable schema 未改（遷移成本與既有流程權衡） |
| I-09 | 修復＋定義 | `AddAnalysisRun` 儲存層拒絕 `requiresHumanReview=false`，且 v21 以 insert/update enforcement triggers 於 DB 層禁止 0 列（舊列遷移強制轉 1；不採改名重建表——實測 multi-statement 批次 DROP/RENAME 會中斷）；定義：candidate `status:true/false` 為 AI 草稿欄位，run 層法律結論仍恆 WITHHELD（`legalConclusion` 欄位版不變），不得以 candidate 狀態宣稱法律認定 |
| I-10 | 修復（補） | v21 補 `question_meta_status_transition` trigger（允許終態→Stale 級聯，禁止終態互改與 Stale→其他） |

附帶發現（屬性測試）：`SourceReference.ExtractFrom` 終點守衛在 `end == text.Length` 時漏判，
範圍恰收於完整 surrogate pair 高代理項會回傳孤立代理項——已修守衛並以座標屬性鎖定
（Domain.Tests `SourceReferencePropertyTests`）。

## 第四階段執行狀態（2026-12-11 續全數執行）

| ID | 狀態 | 落地證據 |
|---|---|---|
| I-12 | ✅ 已修復（合併交易） | `CommitOfflineResearch` 單一交易（run＋操作＋問句＋meta），三核心抽取（InsertAnalysisRun/AddAiOperationCore/AcceptAiQuestionBatchCore）；失敗全回滾測試改寫（run=0、操作=0）；Application 移除 Discard 舊路徑 |
| I-04 | 擴充召回（殘留明示） | 新增地址（含路名＋號）、上下文帳號、車牌、案號、長碼數字遮蔽；未登錄姓名/暱稱、無路名地址、無上下文短帳號仍不在範圍（聲明明示，靠逐次預覽） |
| I-01 | 維持定義（不改碼） | F-03 規格：依賴以 question_source 連結定義，未連結手動問句不受來源推進影響（專屬測試鎖定） |

## 第六階段執行狀態（2026-12-11 續全數執行）

| 項 | 狀態 | 落地證據 |
|---|---|---|
| GAP-010 | ✅ 契約對齊 | `SyntheticEvidence.DisclosedTo`＋`TraceQuestion.PersonId`（init-only 保持建構相容）；`TraceGraph.Build` 未揭露即拋 `TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED`；`TraceGoldenFixture.json`＋`TraceDisclosureTests`。Python 實跑差分對照在外部 datasys 倉庫（本倉僅 fixture 對照） |
| GAP-038 | ✅ 屬性化 | 金鑰守衛抽至 `Judicial3.Ai.ExternalAiKeyGuard`（純判定 `IsExternalAiKeyAllowed`＋環境讀取分離）；UiHarness 兩呼叫點改接；`ExternalAiKeyGuardPropertyTests` 窮舉旗標×禁用清單 |
| Egress 一次性併發 | ✅ 可執行屬性（TLA+ NOT_VERIFIED） | `EgressConcurrencyPropertyTests`：Ticket Consume／Preview Claim 任意平行嘗試恰成功一次；TLA+ 小模型 `tla/EgressOnce.tla` 已寫，本機無 Java 未跑 TLC（見 `tla/README.md`） |
| I-04 殘留擴充 | 擴充召回＋聲明釘住 | 新增行政區地址 pattern（無路名亦遮蔽）＋限制聲明同步；`PrepareEgress` 預覽攜帶限制聲明以測試鎖定。未登錄姓名/暱稱、無行政區與路名地址、無上下文短帳號仍為格式偵測定義邊界 |
| Top-1 效能 | JS 並行落地（宿主序列化為上限） | `reloadCaseDetails` 改 `Promise.all`；`tests/reload-parallel.test.cjs` 驗證並行與失敗語意；宿主 `Receive` UI 執行緒同步派送未改（見 BASELINE §9） |
