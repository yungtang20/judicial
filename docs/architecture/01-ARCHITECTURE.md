# 01 系統架構

狀態：ACCEPTED（P0 骨架）
範圍：`judicial3-product/` 與 `legal-skill/`

## 1. 架構總覽

```
┌──────────────────────────────────────────────────────────────────┐
│ Desktop（WinForms + WebView2）                                    │
│  只呼叫 Application 命令；不直接讀檔、不直接連網                    │
└───────────────┬──────────────────────────────────────────────────┘
                │ 命令 / 查詢（不可變 DTO）
┌───────────────▼──────────────────────────────────────────────────┐
│ Application                                                       │
│  案件流程、草稿審查、STALE、匯出編排                                │
└───────┬───────────────────────────────┬──────────────────────────┘
        │                               │
┌───────▼──────────────┐      ┌─────────▼─────────────────────────┐
│ Domain               │      │ Judicial3.Legal（新增）            │
│ 案件、來源、要件      │      │ 法源目錄、涵蓋圖、分析、問句、追溯   │
│ 詢問、條陳            │      │ 純邏輯；不連網、不寫 DB             │
└───────┬──────────────┘      └─────────┬─────────────────────────┘
        │                               │
┌───────▼──────────────┐      ┌─────────▼─────────────────────────┐
│ Storage（SQLite）     │      │ legal-skill/（檔案型資料）          │
│ 單人本機、來源只追加   │      │ knowledge/public｜private(外部)   │
└──────────────────────┘      └───────────────────────────────────┘
        │
┌───────▼──────────────────────────────────────────────────────────┐
│ Judicial3.Ai + Judicial3.Privacy                                  │
│ 唯一 AI 外傳路徑：分類→假名化→預覽→政策→送出→還原；逐次確認        │
└──────────────────────────────────────────────────────────────────┘
```

## 2. 分層規則

| 專案 | 責任 | 允許參考 | 禁止 |
|:--|:--|:--|:--|
| `Judicial3.Domain` | 領域模型與不變條件 | 僅 BCL | 參考上層、I/O |
| `Judicial3.Application` | 用例編排、命令/查詢 | Domain | 直接 UI、直接 Provider |
| `Judicial3.Storage` | SQLite、備份還原 | Domain、Application | UI、Ai |
| `Judicial3.Ai` | AI 契約、Provider、分析草稿 | Domain、Application | 繞過 Privacy 外送 |
| `Judicial3.Privacy` | 假名化、政策、外傳門檻 | Domain | 直接呼叫 Provider |
| `Judicial3.Legal` | 法源目錄、涵蓋圖、法律分析與問句（C# 移植） | Domain、BCL；`Judicial3.Legal.Sources` 子命名空間另可注入 `HttpClient` 下載官方法規 ZIP 並建立獨立研究快照 DB | Desktop、Storage、Ai、私有快取、案件 DB、未注入的網路 |
| `Judicial3.Composition` | DI 組裝 | 全部 | 業務規則 |
| `Judicial3.Desktop` | 介面 | Application、Composition | 直接 Storage/Ai/檔案/網路 |

`Judicial3.Legal` 是本整合新增的**法律引擎**，不得成為第二個 AI Gateway。需要模型時由 Application 呼叫 `Judicial3.Ai`，再將結構化結果交給 `Judicial3.Legal` 驗證。

`Judicial3.Legal.Sources` 是唯一例外：它處理官方法規 ZIP、獨立快照 DB 與候選下載，仍不得接觸案件資料庫；`LawRefresh` 由呼叫端注入 `HttpClient`，不讀環境代理、不自行發出未授權連線。`OnlyLegalSourcesSubNamespaceTouchesSnapshotDatabaseOrOfficialDownloads` 與 `NonSourcesLegalNamespacesStayPureOfDatabaseAndNetwork` 架構測試固定此界線；`Sources.LawHistory` 只驗證呼叫端提供的官方回應，不自行連外。

## 3. 資料流

### 3.1 案件分析（虛構資料）

```
使用者輸入（虛構）→ Application 驗證 → Domain 建立案件
→ Judicial3.Legal 產生候選罪名/要件/缺口（WITHHELD）
→ Application 標記待人工審查 → Desktop 顯示
→ 來源或規則版本變更 → STALE
```

### 3.2 法源載入

```
legal-skill/knowledge/public/*.json
→ PublicSourceCatalog.LoadDirectory()
→ 每筆 text_sha256 驗證（不符即整檔拒絕）
→ PoliceCoverageMap.Validate(catalog)
→ 提供 analysis/interview 使用
```

私有快取不在啟動時自動載入；只有明確的研究模式與授權人員可透過 `LST_PRIVATE_KNOWLEDGE` 指向外部路徑，且不得進入正式外送。

官方資料匯入另有唯讀研究快照（`LawSnapshot.Import`／`Lookup`／`Diff`），只記錄 reported 文字與雜湊，狀態固定 `IMPORTED_NOT_LEGALLY_REVIEWED`、`event_date_applicability=NOT_VERIFIED`。`LawRefresh` 只產生候選快照，baseline 不覆寫；相同 ZIP 位元組直接回報 `UNCHANGED_SOURCE_BYTES`。目前尚未介接 Desktop／Application，也沒有對官方端點實測。

### 3.3 AI 外送

```
Application → Privacy（分類、假名化、預覽、政策）→ 使用者逐次確認
→ Ai Gateway → Provider → 本機還原 → Domain 草稿
```

無核准、無預覽、跨案件還原、真實案件 → BLOCK。

## 4. 核心契約

| 契約 | 位置 | 規則 |
|:--|:--|:--|
| 公開法源 | `Judicial3.Legal.Catalog.PublicSourceCatalog` | schema `lst-public-research-sources/v1`；SHA256 fail closed；保留核對方式、版本與關聯欄位 |
| manifest 與部署快照 | `Judicial3.Legal.Catalog.LegalSourceAuthority` | 唯一 manifest 解析器；重算部署 raw SHA256，區分 VERIFIED、ABSENT、MISMATCH；Ai 只做配接 |
| 個案候選選取 | `Judicial3.Legal.Analysis.CandidateSelection` | 明確候選與結構化要件驅動；輸出匹配數、比例、範圍與 ScopedDraft；不從自由文字猜罪名 |
| 研究時間 | `Judicial3.Legal.Analysis.TemporalContext` | 行為、程序、分析時間各自 PROVIDED／UNKNOWN；規則固定 NOT_VERIFIED，不代選行為時法 |
| 法源目錄完整性 | `Judicial3.Legal.Catalog.CatalogIntegrity` | Python `verify_catalog` 對照；scope、kind、URL host、pcode、hash、事件日適用性 |
| 快照 provenance | `Judicial3.Legal.Catalog.ProvenanceIntegrity` | 檔案 SHA256、來源計數、涵蓋圖統計與 basis 解析 |
| 警察涵蓋圖 | `Judicial3.Legal.Coverage.PoliceCoverageMap` | schema `lst-police-coverage-map/v1`；items 與 additional_areas；PROVIDED 必須有 legal_basis；每個 basis 必須存在 |
| 動態追問 | `Judicial3.Legal.Interview.FollowUpEngine` | 回答分類驅動；停止條件、輪次上限、重複偵測與歷史保留；草稿固定 WITHHELD，回答僅為未驗證陳述 |
| 追問持久化 | `Judicial3.Application.FollowUp.FollowUpApplication`、`SourceStore.FollowUp`（schema v18） | 初輪由要件缺口提案；草稿／回答／事件同交易落庫；只追加，草稿僅能由 PendingReview 經人工審查更新；還原不一致 fail closed |
| 要件分析 | `Judicial3.Legal.Analysis.FraudDebtAnalyzer` | 全目錄要件與候選；呼叫端自稱事實不改寫要件；全部 `NOT_DETERMINED`、候選 `WITHHELD`、缺口分類，輸入限 `TEST-` 案件 |
| 證據失效評估 | `Judicial3.Application.CaseApplication.AssessEvidenceChange` | 從實際 run 封套重算受影響要件、候選與問句；只標待重算，不改寫原分析 |
| 證據失效 | `Judicial3.Legal.Analysis.EvidenceInvalidation` | 證據新增／撤回／修改 → 受影響要件、問句與候選；只要求重算，不自動改結論 |
| 追溯 | `Judicial3.Legal.Trace.TraceGraph` | 事實／證據／要件／問句／法源雙向邊；邊狀態一律標未核驗，缺節點回 `TRACE_REFERENCE_NOT_FOUND` |
| 問句規劃 | `Judicial3.Legal.Questions.QuestionPlanner` | 角色與要件優先序；可傳入候選選取範圍，空範圍不產題；未覆蓋要件列缺口；草稿 `UNAPPROVED_RESEARCH_DRAFT`、欄位使用 `NOT_PERMITTED` |
| 警政程序 | `Judicial3.Legal.Police.ProcedureReview` | 受理／告訴／暫停詢問／權利告知檢查點；僅 `HUMAN_REVIEW_REQUIRED`，不判定程序合法 |
| 警權界線 | `Judicial3.Legal.Police.PolicePowersScreen` | 13 項檢查、條文 SHA256 與引註鎖定、嚴格版本 `2011-04-27`；`RESEARCH_ONLY`／`NOT_PERMITTED` |
| 法規沿革 | `Judicial3.Legal.Sources.LawHistory` | 呼叫端提供官方回應；來源身分、版本排序、最新文字差異；公布日不得當成施行日 |
| 法規快照 | `Judicial3.Legal.Sources.LawSnapshot` | 官方 law/order ZIP；pcode 與 URL 白名單、重複 JSON 鍵、條號正規化、160MiB 上限、`CreateNew` 不覆寫；結果固定 `IMPORTED_NOT_LEGALLY_REVIEWED` |
| 法規快照比對 | `Judicial3.Legal.Sources.SnapshotDiff`／`LawImpact` | 只列變更與受影響研究目標，`DIFF_NOT_LEGALLY_REVIEWED`／`IMPACT_SCREEN_NOT_LEGAL_REVIEW`、`rules_changed=false`；目標映射須隨各模組移植核對 |
| 候選更新 | `Judicial3.Legal.Sources.LawRefresh` | 注入 `HttpClient`；拒絕非 200／重導向、64MiB／90 秒預算、空檔；baseline 不覆寫，候選已存在即拒絕 |
| skill 路徑 | `Judicial3.Legal.LegalSkillLayout` | 明確設定或向上尋找 `legal-skill/`；不從案件資料推斷 |
| 整體目標 | `GOAL.md`、`ACCEPTANCE_CRITERIA.json` | G01–G12 與 GATE-01–12；工程／法律／勤務三層分離 |
| 目標狀態 | `PROGRESS.json`、`GAP_REGISTER.json` | 狀態以證據更新；缺口不得隱藏 |
| Python 對照 | `legal-skill/MIGRATION.json` | 每個模組對應 C# 型別、階段、對照測試 |
| 法律工作 | `legal-skill/AGENT_TASKS.json` | 法律 agent 唯一工作入口；G02 步驟與後續法律審查工作包見 `LEGAL_AGENT_PLAN.md` |

契約變更必須新增 ADR 並更新 `CONTRACTS.md`（若涉及跨層）。

## 5. 失敗模式與處理

| 情境 | 行為 |
|:--|:--|
| 法源檔缺欄位、重複 ID、SHA256 不符 | 丟 `InvalidDataException`，不載入該檔 |
| 涵蓋圖 PROVIDED 無 basis 或引用不存在條文 | 丟 `InvalidDataException` |
| 私有路徑未設定 | 回 `null`；研究功能停用，不視為錯誤 |
| 功能尚未移植 | fail closed；回報 `NOT_PORTED`，不得回傳推測結果 |
| 模型輸出格式不符 | 整批拒絕；不得部分採用 |
| 真實案件或個資進入 | 停止處理、不得外送、記錄事件 |

## 6. 執行期路徑

| 項目 | 路徑 |
|:--|:--|
| skill root | `judicial/legal-skill`（可用 `JUDICIAL3_LEGAL_SKILL_ROOT` 覆寫） |
| 公開法源 | `legal-skill/knowledge/public` |
| 私有資料 | `LST_PRIVATE_KNOWLEDGE`（預設 `D:/工作用/_refs/Legal-Skills-Taiwan-Private/private_knowledge`） |
| 產品資料 | `JUDICIAL3_DEV_DATA_DIRECTORY` 或使用者本機 SQLite |
| vendor skill | `legal-skill/vendor/modern-web-guidance`（僅網頁/UI） |

## 7. 與舊資產的關係

| 資產 | 定位 | 終局 |
|:--|:--|:--|
| `_refs/datasys/` | Python 研究原型、移植對照 | P4 後封存，不成為執行期依賴 |
| `judicial/Legal-Skills-Taiwan/` | 38 技能內容庫 | 逐項併入 `legal-skill/` 後轉為唯讀歷史 |
| `judicial/Legal-Skills-Chinese-main/` | 上游參照 | 唯讀，永不修改 |
| `_refs/modern-web-guidance-src/` | 上游網頁技能 | 只 vendor 必要檔案，不整包複製 |
| `_refs/Legal-Skills-Taiwan-Private/` | 私有研究快取 | 永久外部、本機、授權人員專用 |