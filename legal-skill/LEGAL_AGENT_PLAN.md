# 法律 Agent 目標計畫書

- 版本：2.2
- 日期：2026-11-28
- 適用對象：`LEGAL_SKILL_AGENT` 與 `LEGAL_REVIEWER`（任何可讀寫本機檔案、可查官方網站的 agent）
- 工作目錄：`D:\工作用\judicial`
- 上位目標：`GOAL.md`（G01–G12 與 GATE-01–12）；本文件是它的執行計畫，不重新定義目標
- 階段：第一階段 **G02 官方法源完整性**（§0–§13）；第二階段 **G03–G07、G10 的法律審查工作包**（§14）
- 上位依據：`AGENTS.md`、`docs/architecture/00`–`06`、`legal-skill/SKILL.md`、`legal-skill/AGENT_TASKS.json`
- 工具說明書：`D:\工作用\法律技能環境-建置指南-for-agents.md`（agent 可調用的法律檢索工具清單、取得來源、MCP/CLI 調用方式、9 項驗收門檻與行為規範；只作工具層，不改變本法源紀律）
- 文件性質：工作指令與驗收標準，不是法律意見。與上位文件衝突時，以上位文件為準。
- 變更：2026-11-28 v2.1 依使用者要求，把工具說明書併入 §0 提示詞與 §4 環境；v2.2 加入工具調用對照。法源紀律、G0–G7 與可修改範圍未變。

> 第一階段只做 G02：把 `police_coverage_map.json` 的每一項流程變成可追溯至官方原文的公開法源；做不到時留下具體缺口與待人工決定事項，**不得用推測、二手整理或常識補洞**。第二階段才依 §14 進行 G03–G07、G10 的法律審查，且必須等對應程式單元交付後才能開始。G02 完成不代表產品完成，也不代表 `GATE-01` 以外的關卡通過。

---

## 0. 可直接貼給 agent 的任務

```text
你是本 repo 的 LEGAL_SKILL_AGENT。工作目錄：D:\工作用\judicial。

先依序讀取：
1. GOAL.md（整體目標與 GATE）
2. PROGRESS.json、GAP_REGISTER.json（目前狀態與已知缺口）
3. legal-skill/LEGAL_AGENT_PLAN.md（本文件）
4. legal-skill/AGENT_TASKS.json
5. legal-skill/SKILL.md
6. docs/architecture/04-DATA-GOVERNANCE.md
7. docs/architecture/03-AGENT-WORKFLOW.md
8. D:\工作用\法律技能環境-建置指南-for-agents.md（工具說明書：可調用工具、取得來源、調用方式與限制、9 項驗收、行為規範）

現在只執行第一階段：LEGAL-000 → LEGAL-001 → LEGAL-002 → LEGAL-003 → LEGAL-004。
第一階段的 G0–G7 全部通過、且 PROGRESS.json 已由程式 agent 更新後，才可依 §14 接第二階段的法律審查工作包；在此之前不得跳做 G03–G12，也不得自行建立新任務。

只可修改：
- legal-skill/knowledge/public/*.json
- legal-skill/references/*.md（僅在查證程序確有不足時）
- legal-skill/SKILL.md 的法律內容段落（本輪預期不需要）

不得修改程式、測試、私有快取內容；不得 git commit / push / tag；不得處理真實案件、個資、筆錄或未公開材料；法律結論一律 WITHHELD；event_date_applicability 一律 NOT_VERIFIED。

每一條新法源都必須來自官方網站，取得逐字原文，並以官方單條頁完成兩輪 TEXT_MATCH 比對。找不到直接法源時，維持 PENDING，寫明已查範圍、缺口與待具資格人員決定的事項；不得編造條號、裁判字號或見解。

可用工具與調用紀律（以工具說明書為準；只作工具層，不改變本法源紀律）：
- 可調用的檢索工具以說明書 §A、§E 為準：taiwan-legal-db MCP（官方法源即時查詢）、tw-legal-rag MCP（語意判例 bundle）、twlegalrag CLI、law-powers 8 技能、R28 十件組。調用前先查 §E 的工具清單與參數，不得憑記憶猜測工具名稱或參數。
- 開工先確認工具可用；任一缺失依說明書 §C.7 降級：缺 taiwan-legal-db → 以 get_law_article＋search_legal_references 單軌；缺 tw-legal-rag → 以 search_judgments 關鍵字軌；兩者皆缺 → 停止並回報安裝需求，不得靜默。
- 法源仍只收 law.moj.gov.tw／judgment.judicial.gov.tw／mojlaw.moj.gov.tw 的官方原文；每條完成兩輪 TEXT_MATCH 才可寫入。工具只用於定位與交叉檢查：taiwan-legal-db 回傳須與官方原文逐字一致；tw-legal-rag 只引 allowed_citations，unread_candidates 不得當法院見解，也不得寫入 legal_basis。
- 送檢索工具的內容只限公開法規名稱、條號、PCode、解釋字號、裁判字號或抽象主題；不得送案情、個資、筆錄或私有快取內容。
- 資料分際：判決 ≠ 行政函釋 ≠ 判例/決議；勞動部不當勞動行為裁決（arb:）是行政決定，不得寫成法院判決。
- 法域：禁用 ~/.codex/skills/ 的中國法域技能（legal-document-formatting、judgment-document-generation、legal-judgment-prediction、legal-element-extraction 等）。
- 數值題（裁判費、執行費、時效、法定期間、罰鍰上限）走 legal-research 的查詢路由與回歸驗算，不得只查母法條文直接作答；行為時法用 get_legislative_history 查修法前條文，不得拿現行版充數。
- R28 十件組僅供本機研究（research_only=true、field_use_permitted=false）；其輸出一律標「研究用途、未核實、不構成法律意見」，不得寫入 legal_basis 或正式法律產物。
- 法源帳號（法源法律網）由使用者本人登入；不得代登、索取或儲存憑證，只在需要時提示使用者自行檢索並貼回。
- 安裝、升級工具或改 MCP 設定屬環境變更，先取得使用者同意；不得把 token、憑證或私有路徑寫入 repo。
- 工具說明書 §D 的 9 項驗收只證明工具可用，不替代本文件 §2 的 G0–G7；本輪交付仍以 G0–G7 為準。
- 所有法律輸出結尾附「本分析由 AI 產生，不構成律師意見」；既有 WITHHELD／NOT_VERIFIED 要求優先。

調用對照（先查工具說明書 §E 的參數，再點名 server＋工具呼叫，不得猜測名稱）：
- 現行法條原文／PCode → taiwan-legal-db.query_regulation；單條查詢 → tw-legal-rag.get_law_article
- 法規沿革／立法理由 → taiwan-legal-db.get_legislative_history
- 判例語意檢索 → tw-legal-rag.search_bundle（只引 allowed_citations，unread_candidates 不當法院見解）
- 判決關鍵字 → taiwan-legal-db.search_judgments
- 函釋 → taiwan-legal-db.search_agency_interpretations；釋字／憲判 → search_interpretations
- 量刑統計 → taiwan-legal-db.get_sentencing_statistics

完成後依本文件第 10 節格式回報，不得宣稱法律審查完成。
```

---

## 1. 目標與非目標

### 1.1 目標

1. `police_coverage_map.json` 的 12 個 `items` 與 `additional_areas.POLICE_POWERS`，每項都具備下列之一：
   - `PROVIDED`：`legal_basis` 的每個 ID 都能在公開來源目錄解析，且有可直接規範該流程的官方條文。
   - `PENDING`：`legal_basis` 留空，`open_questions` 寫明已查範圍、為何不足、下一個可執行的查證動作。
2. 所有公開來源以 additive 欄位補齊 `GOAL.md` §6 的要求；未知值標 `NOT_VERIFIED` 或空陣列，不改既有文字與雜湊。
3. 所有來源的 `text`、`text_sha256`、`url`、`id` 一致，且經官方單條頁兩輪比對。
4. `PROVENANCE.json` 的檔案雜湊、筆數與涵蓋統計同步更新。
5. `Judicial3.Legal` 的載入與測試維持通過，schema 字串不變，主程式可直接使用。
6. 交付一份可交接的證據報告；未完成事項不得隱藏。

### 1.2 非目標

- 不認定個案、不判斷違法、不給刑度、不構成法律意見。
- 不把 PENDING 全部變成 PROVIDED 當成唯一成功標準。
- 不新增或修改 C# schema、載入器、測試。
- 不把 `datasys` 的程式或資料複製回 `judicial`；`datasys` 自 2026-11-28 起是凍結的唯讀對照。
- 不處理真實案件、正式筆錄、個資或未公開資料。
- 不在 G02 的 G0–G7 全部通過前，跳做 §14 或任何 G03–G12 工作。
- 不自行新增、刪除或改寫 `AGENT_TASKS.json` 的任務；需要新任務時寫進報告，由程式 agent 登錄。

---

## 2. 完成定義（Gate）

全部滿足才算本輪完成：

| Gate | 條件 | 驗證方式 |
|:--|:--|:--|
| G0 | 每筆來源具備 `GOAL.md` §6 的 additive 欄位；未知值標 `NOT_VERIFIED` 或空陣列；`text` 與 `text_sha256` 未變 | 資料檢查腳本＋C# 測試 |
| G1 | 12 個 items 狀態合法；`PROVIDED` 必有非空 `legal_basis` 且可解析；`PENDING` 的 `legal_basis` 為空並有具體 `open_questions` | 資料檢查腳本＋C# 測試 |
| G2 | 每個來源 `text_sha256 == SHA256(UTF-8(text))` | 資料檢查腳本＋C# 測試 |
| G3 | `PROVENANCE.json` 的每個檔案 SHA256、來源筆數、provided/pending 統計與實檔一致 | 資料檢查腳本 |
| G4 | 本輪新增或重查的每一條 STATUTE 來源，都有兩輪官方單條頁 `TEXT_MATCH` 紀錄 | `catalog_crosscheck` 兩次輸出＋報告 |
| G5 | `dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release` 全數通過 | 測試輸出 |
| G6 | `legal-skill/knowledge/private/` 仍只有 `.gitignore` 與 `PRIVATE_SOURCE.json`；無私有內容進 repo | 檔案列舉＋`git status` |
| G7 | 依第 10 節交付六段報告，未完成與風險如實列出 | 報告審閱 |

**重要：** 若某項在合理查證後仍無直接公開法源，維持 `PENDING` 並留下可交接的缺口，是合格結果。把沒有直接依據的項目改成 `PROVIDED`，是不合格。

G0–G7 是資料完整與執行紀律的工程檢查，不代表法律審查完成；`GATE-01` 的法律層仍需獨立審查者依 `ACCEPTANCE_CRITERIA.json` 判定。

---

## 3. 可修改範圍與硬邊界

### 3.1 可修改

- `legal-skill/knowledge/public/police_coverage_map.json`
- `legal-skill/knowledge/public/police_procedure_public_sources.json`
- `legal-skill/knowledge/public/police_powers_public_sources.json`（僅在重查發現需更正時）
- `legal-skill/knowledge/public/fraud_debt_public_sources.json`、`money_laundering_public_sources.json`、`follow_harassment_public_sources.json`（僅限 LEGAL-000 的 additive 欄位；不得改 `text`、`url`、`id`、`kind`、`name`、`provenance`、`text_sha256`）
- `legal-skill/knowledge/public/PROVENANCE.json`
- `legal-skill/references/*.md`（僅在查證程序確有不足時，最小修改）
- `legal-skill/SKILL.md` 的法律內容段落（本輪預期不需要；不得改 frontmatter 或工具介面）

### 3.2 不得修改

- `judicial3-product/src/**`、`judicial3-product/tests/**`、任何 `.csproj`、`.sln`
- `legal-skill/knowledge/private/**` 的資料內容
- `legal-skill/AGENT_TASKS.json`、`legal-skill/MIGRATION.json`（由程式 agent 維護）
- `docs/architecture/**`、`AGENTS.md`
- `D:\工作用\工作用\**`
- `datasys/**`（唯讀對照）

### 3.3 不得執行

- `git commit`、`git push`、建立 tag、force push、reset、clean
- 刪除既有檔案、重新命名既有 source ID、改動 `lst-public-research-sources/v1` schema 字串；LEGAL-000 的 additive 欄位不在此限
- 將私有快取、真實案件、個資、筆錄、API key、token 寫入 repo 或外送
- 以新聞、部落格、教科書、補習班講義、AI 摘要作為 `legal_basis`
- 為了讓測試通過而修改測試、降低 assertion、skip/xfail

### 3.4 法律資料紀律

- 只用公開官方資料與明確虛構的合成案例。
- 每條來源只放一個條文（或一個裁判理由片段），不混貼多條。
- `legal_basis` 只放「已接受、可直接規範」的條文；候選但未確定的條文放 `open_questions`，不得先填入。
- 法律結論一律 `WITHHELD`；生效日與行為時適用一律 `NOT_VERIFIED`。
- 官方頁面以外的資料只能協助定位，不能成為法源。

---

## 4. 開工前檢查

### 4.1 讀取順序

1. 本文件。
2. `legal-skill/AGENT_TASKS.json`：任務、檔案、驗收。
3. `legal-skill/SKILL.md`：法律研究流程與輸出限制。
4. `docs/architecture/04-DATA-GOVERNANCE.md`：資料分級與外送限制。
5. `docs/architecture/03-AGENT-WORKFLOW.md`：單位選擇、停止條件、交接格式。
6. `legal-skill/knowledge/public/police_coverage_map.json` 與 `PROVENANCE.json`：目前基線。
7. `D:\工作用\法律技能環境-建置指南-for-agents.md`：工具說明書，含可調用工具清單、取得來源、調用方式與限制、9 項驗收、行為規範（工具層，不改變本法源紀律）。

### 4.2 環境

| 用途 | 路徑／指令 |
|:--|:--|
| repo | `D:\工作用\judicial` |
| Python | `D:\工作用\_refs\datasys\.local\dev-venv\Scripts\python.exe` |
| 法規快照 | `D:\工作用\_refs\datasys\.local\law-data\20261120\central-v1.sqlite` |
| CLI | `D:\工作用\_refs\datasys\.local\dev-venv\Scripts\legal-skills-taiwan.exe` |
| .NET | `dotnet`（.NET 10 SDK） |
| 官方法源 | `https://law.moj.gov.tw/` |
| 裁判 | `https://judgment.judicial.gov.tw/` |
| 函釋 | `https://mojlaw.moj.gov.tw/` |
| 檢索 MCP | `taiwan-legal-db`（stdio local）、`tw-legal-rag`（`https://tlr.dr-legal.com.tw/mcp`，需 Bearer token） |
| 檢索 CLI | `twlegalrag`（PyPI 2.3.4；`tlr.dr-legal.com.tw` endpoint 免 key） |
| 檢索技能 | 工具說明書 §A 的 law-powers 8 技能；R28 十件組為本機 research-only |
| 工具說明書 | `D:\工作用\法律技能環境-建置指南-for-agents.md`（可調用工具清單、調用方式與限制） |

法源內容只允許來自上述三個官方網域。檢索工具（`taiwan-legal-db`、`tw-legal-rag`、`twlegalrag`）與搜尋引擎可用於定位、找 PCode 或字號、交叉檢查，但不得作為 `legal_basis`，也不得把案情、個資、筆錄或私有內容送出；`taiwan-legal-db` 回傳仍須與官方單條頁逐字比對，`tw-legal-rag` 只引 `allowed_citations`。安裝、升級工具或改 MCP 設定前須取得使用者同意。

### 4.3 基線紀錄

```bash
cd "D:/工作用/judicial"
git status --short
```

把輸出貼進報告。若已有未提交變更，**不得還原、覆蓋或清理**；只在自己修改的檔案上工作。

確認私有目錄：

```bash
find "D:/工作用/judicial/legal-skill/knowledge/private" -type f
```

預期只有 `.gitignore` 與 `PRIVATE_SOURCE.json`。

---

## 5. 目前基線（2026-11-28）

- 公開來源目錄：5 個檔、60 筆、56 個唯一 ID（4 筆跨檔重複，URL 與去空白文字相同）。
- `items`：12 項，10 `PROVIDED`、2 `PENDING`。
- `additional_areas`：1 項 `POLICE_POWERS`，`PROVIDED`。

| 項目 | 狀態 | 現有 legal_basis | 本輪動作 |
|:--|:--|:--|:--|
| `CASE_INTAKE` | PROVIDED | C0010001:230, 231, 242 | 重查 |
| `CASE_DIVERSION` | PENDING | （空） | 補法源或缺口 |
| `LEGAL_CHARACTERIZATION` | PROVIDED | C0010001:242 | 重查 |
| `RIGHTS_NOTICE` | PROVIDED | C0010001:88-1, 95, 100-2；I0050005:3, 12 | 重查 |
| `INTERVIEW_INTERROGATION` | PROVIDED | C0010001:95, 100-2, 196-1 | 重查 |
| `EVIDENCE_COLLECTION_PRESERVATION` | PROVIDED | C0010001:122, 133, 139, 230, 231 | 重查 |
| `EVIDENCE_INVENTORY` | PROVIDED | C0010001:139 | 重查 |
| `SEARCH_SEIZURE_ARREST_CONDITIONS` | PROVIDED | C0010001:88, 88-1, 92, 122, 133, 139 | 重查 |
| `SPECIAL_IDENTITY_WEAK_PARTY_PROTECTION` | PROVIDED | C0010001:95；I0050005:3, 12 | 重查 |
| `SPECIAL_CASE_PROCEDURES` | PENDING | （空） | 補法源或缺口 |
| `TRANSFER_AND_DOCUMENT_CHECK` | PROVIDED | C0010001:92, 230, 231, 242 | 重查 |
| `DOCUMENT_AND_FORM_INTEGRATION` | PROVIDED | C0010001:139, 242 | 重查 |
| `additional_areas.POLICE_POWERS` | PROVIDED | D0080145:6, 7, 29 | 重查 |

---

## 6. 任務內容

### 6.1 LEGAL-001：補齊 2 個 PENDING 項目

優先序 1。目標不是「一定要 PROVIDED」，而是「有直接法源就補，沒有就留下可交接的缺口」。

#### A. `CASE_DIVERSION`

流程範圍：刑事案件、行政事件、少年事件、其他機關管轄的分流；分流後的內部簽核與派案。

| 分流面 | 法規／PCode | 候選條號（快照定位，尚未計入） | 直接規範點 | 採用前必須確認 |
|:--|:--|:--|:--|:--|
| 刑事法院管轄 | 刑事訴訟法 `C0010001` | 5、8、9、10 | 犯罪地／住居所管轄、競合、指定或移轉 | 這些是法院管轄，是否足以描述警察端分流，需人工確認 |
| 檢察官管轄移送 | 刑事訴訟法 `C0010001` | 250 | 檢察官知案件不屬其管轄時通知或移送 | 主體是檢察官，不是警察；不得逕當警察分流依據 |
| 少年事件 | 少年事件處理法 `C0010011` | 3、18 | 少年事件範圍；知有事件應移送該管少年法院 | 條文直接；仍須官方單條頁重驗 |
| 行政事件（社維） | 社會秩序維護法 `D0080067` | 33、35 | 行為地／住居所之法院或警察機關管轄；警察局及分局管轄 | 僅涵蓋社維案件，不涵蓋所有行政事件 |
| 其他機關管轄 | 行政程序法 `A0030055` | 17、18 | 無管轄權應移送有管轄權機關；管轄喪失之移送 | 警察是否適用、是否為本案分流之直接規範，屬法律評價，須人工確認 |
| 內部簽核／派案 | 無公開法源 | — | 內規 | 固定 UNKNOWN，不列 `legal_basis` |

判定規則：

- 上表各公開分流面都必須有「不經解釋即可直接適用」的公開條文，才可把整項標為 `PROVIDED`。
- 若只有少年、社維有直接條文，刑事／其他機關仍須解釋，則維持 `PENDING`；把已找到的條號、URL、覆蓋面與未覆蓋面寫進 `open_questions`。
- 不得把法院管轄條文直接當成警察分流程序；不得把檢察官移送條文當成警察移送依據。
- 內部簽核、派案、分案流向一律 UNKNOWN。

#### B. `SPECIAL_CASE_PROCEDURES`

流程範圍：少年、性侵害、家庭暴力、跟蹤騷擾、毒品、組織犯罪等特殊案件的處理程序。

| 類別 | 法規／PCode | 候選條號（快照定位，尚未計入） | 直接規範點 | 備註 |
|:--|:--|:--|:--|:--|
| 少年 | 少年事件處理法 `C0010011` | 3-1、3-2、18 | 詢（訊）問通知與告知、移送少年法院 | 與 `CASE_DIVERSION` 共用 §18，不得重複貼不同文字 |
| 性侵害 | 性侵害犯罪防治法 `D0080079` | 10、19 | 專責人員處理；必要時專業人士在場協助詢（訊）問 | 第 19 條主體包含司法警察 |
| 家庭暴力 | 家庭暴力防治法 `D0050071` | 10、12、18 | 警察機關聲請保護令；緊急保護令聲請；保護令送達警察機關 | 需確認「處理程序」覆蓋範圍，不限於保護令 |
| 跟蹤騷擾 | 跟蹤騷擾防制法 `D0080211` | 4、5 | 警察機關受理、調查、書面告誡；保護令聲請 | 現有 §3、§18 不足；§4 是直接程序條文 |
| 毒品 | 毒品危害防制條例 `C0000008` | 25、32-1 | 警察機關通知採驗尿液；跨國毒品偵查計畫 | §32-1 主體含司法警察官；§25 為保護管束期間採驗 |
| 組織犯罪 | 組織犯罪防制條例 `C0000013` | 11 | 檢舉人身分保密與封存 | 僅涵蓋檢舉人保護；是否足以代表「處理程序」須人工確認 |

判定規則：

- 六類都必須至少有一條「直接規範警察處理程序」的公開條文，才可標為 `PROVIDED`。
- 若某類只有實體罪名、只有檢察官或法院程序、或只有檢舉人保護，不足以涵蓋該類處理程序，整項維持 `PENDING`，並在 `open_questions` 用清單列出「已覆蓋／未覆蓋」。
- 通報、專責人員、跨機關作業若屬內規或未公開文件，固定 UNKNOWN。
- 不得把同一條文重複計入多類來製造覆蓋。

#### C. 新增來源的寫入格式

追加到 `police_procedure_public_sources.json`（本輪不新增檔案）。每筆物件：

```json
{
  "id": "C0010011:18",
  "kind": "STATUTE",
  "name": "少年事件處理法第18條",
  "url": "https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010011&flno=18",
  "text": "司法警察官、檢察官或法院於執行職務時……",
  "provenance": "OFFICIAL_LAW_SINGLE_PAGE_20261128",
  "event_date_applicability": "NOT_VERIFIED",
  "text_sha256": "<SHA256(UTF-8(text))>"
}
```

規則：

- 上例的 `text` 只是格式示例，實作時必須放完整官方原文，不得保留省略號。
- `id` 固定 `pcode:條號`；條號含之支號用半形連字號（例：`18-1`）。
- `url` 必須是 `LawSingle.aspx` 單條頁，`pcode` 與 `flno` 要和 `id` 一致。
- `text` 只放條文本文，不含「第 X 條」標題；保留官方標點、款項與換行，不做空白正規化。
- `text_sha256` 對 `text` 的 UTF-8 原字串計算，不因換行風格不同而重算成別的值。
- `provenance` 使用 `OFFICIAL_LAW_SINGLE_PAGE_<YYYYMMDD>`；若同一條文同時存在於官方 ZIP 快照，不得混用兩種來源描述。
- 加入 `official_page_crosscheck` 前，必須先完成兩輪 `TEXT_MATCH`。
- 新條文若與其他目錄檔的既有 ID 重複，去空白後的文字必須完全相同；只要 URL 或文字有實質差異，C# 載入器會拒絕整批載入。遇到重複時先查既有來源，不要另貼一份不同文字。
- 不得從既有 `datasys` 目錄直接複製新條文而不重驗；`datasys` 只讀。

#### D. 官方比對（每條來源兩輪）

第一輪：

```bash
cd "D:/工作用/_refs/datasys/legal-skills-taiwan"
"../.local/dev-venv/Scripts/python.exe" -m tools.catalog_crosscheck \
  "D:/工作用/judicial/legal-skill/knowledge/public/police_procedure_public_sources.json"
```

第二輪：至少間隔一次工作階段或 30 分鐘後再執行同一指令。兩輪都要：

- `checked` 等於目錄內 STATUTE 筆數；
- `statuses` 只有 `TEXT_MATCH`；
- `problems` 為空。

確認無誤後才可加寫入標記：

```bash
"../.local/dev-venv/Scripts/python.exe" -m tools.catalog_crosscheck \
  "D:/工作用/judicial/legal-skill/knowledge/public/police_procedure_public_sources.json" --write --date 20261128
```

`--write` 只新增 `official_page_crosscheck` 標記，不改 `text`。若輸出 `TEXT_DIFFERS`：

1. 先確認是目錄文字過期，還是官方頁改版。
2. 只有官方現行文字才是更新依據；更新 `text` 與 `text_sha256`，並在報告記錄新舊差異與日期。
3. 無法判定時停止該條，維持原狀，記為 `BLOCKED_SOURCE_<id>`，不得只改雜湊讓比對通過。

#### E. 更新涵蓋圖

- `PROVIDED`：填入 `legal_basis`、`basis_note`、`open_questions`。`basis_note` 要寫「這組條文直接涵蓋什麼、不涵蓋什麼」，不得寫成個案結論。
- `PENDING`：`legal_basis` 保持空陣列；把候選條號、官方 URL、已查範圍、未覆蓋面、下一個查證動作寫進 `open_questions`。
- 既有 `open_questions` 若已解決，必須在 `basis_note` 說明解決依據後才可移除；不得無聲刪除。
- 更新 `updated_on` 為實際修改日期。
- `additional_areas.POLICE_POWERS` 使用同一規則。注意：目前 C# `PoliceCoverageMap` 只載入 `items`，不載入 `additional_areas`；這是已知整合缺口，法律 agent 不得為此改程式。

#### F. 更新 provenance

- 更新每個被改動檔案的 `sha256` 與 `sources` 筆數。
- 更新被改動來源目錄的 `catalog_updated_on` 與 `observed_at_local_date` 為實際日期。
- 更新 `police_coverage_map.json` 的 `items`、`provided`、`pending` 統計與檔案雜湊。
- `snapshot_date` 改為本次更新日期。
- 在 `notes` 補一行：新來源取自官方單條頁、日期、`text_sha256` 以原字串計算。
- `authority` 保持：`legal-skill/knowledge/public` 是工作權威，`datasys` 是凍結唯讀對照。

### 6.2 LEGAL-002：獨立重查 11 個 PROVIDED 項目

優先序 2。對象：10 個 `items` 的 PROVIDED 項目，加上 `additional_areas.POLICE_POWERS`。

逐項、逐條：

1. 用 `id` 的 pcode 與條號開啟官方 `LawSingle.aspx` 單條頁。
2. 核對 `LawSingle.aspx` 回應的 `flno` 與 `id` 條號一致；全法頁不能取代單條頁的身分核對。
3. 以去空白方式比對官方文字與目錄 `text`；同時重算 `text_sha256`。
4. 確認 `url` 是該條文的單條頁，不是法規首頁、歷史頁或搜尋結果。
5. 每條來源完成兩輪比對；共享同一來源的多個項目，可用同一組兩輪紀錄，但報告要列出對應關係。
6. 相符：更新 `official_page_crosscheck`，不改 `text`、不改 `status`。
7. 不符：
   - 官方現行文字已變更：更新 `text`、`text_sha256`、`provenance`，記錄變更日期與差異摘要；重新評估該項是否仍 `PROVIDED`。
   - 目錄文字有誤：以官方現行文字更正，並記錄原因；不得保留錯誤文字。
   - 官方頁改版或無法取得：停止該條，記 `BLOCKED_SOURCE_<id>`；該項若無其他可靠 basis，降為 `PENDING` 並說明。
8. 若某項的全部 basis 都無法重驗，降為 `PENDING`；不得因為「以前是 PROVIDED」而維持。

重查完成後，`PROVENANCE.json` 的檔案雜湊與筆數必須同步。

### 6.3 LEGAL-003：標記內部規範與制式文件缺口

優先序 3。對 13 個項目做一次缺口掃描：

- 沒有公開法源支撐的內部作業、表單、簽核、派案、通報、專責人員、跨機關流程，一律寫成 UNKNOWN。
- `PENDING` 每項至少一則 `open_questions`，內含：已查法規與條號、為何不足、下一個可執行動作、是否需要具資格人員決定。
- `PROVIDED` 每項至少一則 `open_questions`，或 `basis_note` 明寫「本項就所列 basis 無已知公開缺口」；不得用空白假裝完備。
- 不得把「查不到」寫成「不存在」，也不得把「內規」寫成「違法」。
- 不得改變 `WITHHELD` 與 `NOT_VERIFIED`。

### 6.4 LEGAL-004：私有快取使用紀錄與撤下重查

優先序 4。只有在任務確實需要私有研究快取時才執行；未使用也要在報告寫明「本輪未使用」。

1. 確認 `LST_PRIVATE_KNOWLEDGE` 指向授權的本機路徑，且位於 repo 之外。
2. 使用前重查司法院是否已撤下相關裁判或資料。
3. 只在 `legal-skill/knowledge/private/PRIVATE_SOURCE.json` 記錄：使用日期、檢查結果、是否可用；不得記錄內容、案情、個資或全文。
4. 不得把私有資料複製進 repo、貼進報告或外送。
5. 完成後確認私有目錄仍只有 `.gitignore` 與 `PRIVATE_SOURCE.json`。

---

## 7. 判斷規則

| 情境 | 動作 |
|:--|:--|
| 找到直接規範該流程的現行條文 | 可列 `legal_basis`；仍需兩輪官方比對 |
| 只有 FAQ、作業手冊、新聞、教科書 | 不得列 `legal_basis`；可作為尋找官方條文的線索 |
| 只有裁判理由，沒有法條 | 不得取代法條；維持 PENDING，裁判只能放 `open_questions` 作為待查線索 |
| 兩份官方來源文字實質不同 | 維持 PENDING，列出兩份來源、URL、差異與待人工決定 |
| 法規有修正／多版本 | 以官方現行版為 `text`；不得推定行為時適用；版本問題交人工 |
| 條文是否適用於警察分流需要法律評價 | 不得自行決定；維持 PENDING，寫明待具資格人員確認 |
| 內部簽核、派案、表單、通報 | UNKNOWN；不得推測 |
| 官方頁無法取得或結構改變 | `BLOCKED_SOURCE_<id>`；不得用快取或二手資料冒充官方 |
| 需要認定個案、罪名、刑度、違法性 | 停止，交人工；不得輸出結論 |

---

## 8. 停止條件

遇到下列情況，停止該項或整輪，保留現場並回報：

1. 同一來源連續 3 次查證失敗（網路、頁面結構、內容不一致）→ 記 `BLOCKED_SOURCE_<id>`，該項維持或降為 PENDING，繼續其他項。
2. 同一測試失敗根因連續修復 2 次仍失敗 → 停止修改，回報阻礙；不得改測試或降低 assertion。
3. 官方頁面結構未知、被擋、需要登入或驗證碼 → 停止該來源，不得繞過。
4. 需要判斷「哪一條法律適用於這個分流面」而無直接條文 → 停止該面，交具資格人員；不得用學理補足。
5. 遇到真實案件、個資、筆錄、未公開資料或私有內容 → 立即停止，不得寫入、不得外送。
6. 發現指令與 `AGENTS.md`、架構文件或資料分級衝突 → 停止並回報，不得自行放寬。
7. 發現既有未提交變更不是自己做的 → 不還原、不覆蓋，回報後再決定。

---

## 9. 驗證指令

### 9.1 資料完整性與 provenance

在 `D:/工作用/judicial/legal-skill/knowledge/public` 執行：

```bash
PYTHONIOENCODING=utf-8 python - <<'PY'
import hashlib, json, pathlib
root = pathlib.Path('.')
def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()
prov = json.loads((root / 'PROVENANCE.json').read_text(encoding='utf8'))
ids, ok = set(), True
for p in sorted(root.glob('*_public_sources.json')):
    d = json.loads(p.read_text(encoding='utf8'))
    bad = [s['id'] for s in d['sources']
           if hashlib.sha256(s['text'].encode('utf-8')).hexdigest() != s['text_sha256']]
    exp = prov['files'].get(p.name)
    meta_ok = bool(exp and exp['sha256'] == digest(p) and exp.get('sources') == len(d['sources']))
    print(p.name, len(d['sources']), 'TEXT_OK' if not bad else f'TEXT_BAD {bad}',
          'PROVENANCE_OK' if meta_ok else 'PROVENANCE_MISMATCH')
    ok &= not bad and meta_ok
    ids.update(s['id'] for s in d['sources'])
m = json.loads((root / 'police_coverage_map.json').read_text(encoding='utf8'))
all_items = {**m['items'], **m.get('additional_areas', {})}
missing = [(k, b) for k, v in all_items.items() for b in v.get('legal_basis', []) if b not in ids]
cov_ok = prov['files']['police_coverage_map.json']['sha256'] == digest(root / 'police_coverage_map.json')
print('coverage_hash', 'OK' if cov_ok else 'MISMATCH')
print('items', len(m['items']),
      'provided', sum(v['status'] == 'PROVIDED' for v in m['items'].values()),
      'pending', sum(v['status'] == 'PENDING' for v in m['items'].values()),
      'additional', len(m.get('additional_areas', {})))
print('missing_basis', missing)
print('RESULT', 'PASS' if ok and cov_ok and not missing else 'FAIL')
PY
```

必須 `RESULT PASS`。

### 9.2 官方兩輪比對

對本輪改動的每個目錄執行兩次 `catalog_crosscheck`，要求 `problems` 為空、全部 `TEXT_MATCH`。保留兩次輸出（時間、checked、statuses）在報告。

### 9.3 C# 載入與測試

```bash
cd "D:/工作用/judicial/judicial3-product"
dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release
```

預期 7 個測試全數通過。若有失敗：

- 先看是否為資料格式、雜湊、未知 basis ID 或 coverage 統計造成。
- 修正資料，不修改測試。
- 不得把 `PENDING` 改成 `PROVIDED` 來繞過「PROVIDED 無 basis」檢查。

### 9.4 私有資料與變更範圍

```bash
cd "D:/工作用/judicial"
find legal-skill/knowledge/private -type f
git status --short
git diff --stat
```

確認：

- 私有目錄只有兩個允許檔。
- 變更只在第 3.1 節允許的檔案。
- 沒有 `.cs`、`.csproj`、測試、架構文件被改。
- 沒有 commit、沒有 push。

### 9.5 選用：完整方案建置

若時間允許：

```bash
cd "D:/工作用/judicial/judicial3-product"
dotnet build Judicial3.sln -c Release --no-restore
```

資料變更不應造成新的編譯錯誤；既有警告如實記錄，不為了零警告改無關程式。

---

## 10. 交付報告格式

回報固定六段，缺一不可：

### 1. 本輪範圍與未做

- 執行了哪些任務（LEGAL-001～004）。
- 哪些沒有做、為什麼。
- 明確寫：「未宣稱法律審查完成；法律結論 WITHHELD。」

### 2. 變更檔案與摘要

- 逐檔列出：檔名、變更類型（新增／修改）、筆數或項目數。
- 不得只寫「已更新資料」。

### 3. 法源驗證證據

- 每條新增／重查來源：`id`、法規名稱、條號、官方 URL、兩輪比對時間、`TEXT_MATCH` 結果。
- 若使用同一來源覆蓋多個項目，列出對應關係。
- `text_sha256` 只列前 12 碼與完整值存放位置，避免報告過長；不得省略不報。

### 4. 測試與檢查結果

- 9.1 資料腳本輸出（至少 `RESULT` 與統計）。
- 9.3 `dotnet test` 的通過數與失敗數。
- 9.4 私有目錄與 `git status` 結果。
- 未執行或失敗的檢查要明列。

### 5. 未解、PENDING 與風險

- 每個 PENDING／BLOCKED 項：缺口、已查範圍、為何不足、下一個動作、是否需要具資格人員。
- 已知整合缺口（見第 11 節）是否影響本輪結論。
- 不得把未解項目藏在「其他」或省略。

### 6. 下一步與交接

- 下一個最高優先且可執行的任務。
- 交接時要讀的檔案與指令。
- 再次確認：未 commit、未 push、未外送私有資料。

報告結尾固定兩行：

```text
未宣稱法律審查完成；法律結論 WITHHELD。
event_date_applicability 全部維持 NOT_VERIFIED。
```

---

## 11. 已知整合缺口（交程式 agent，不由法律 agent 修）

1. `PoliceCoverageMap` 只解析 `items`，`additional_areas`（含 `POLICE_POWERS`）目前不進入 C# 載入與測試。法律 agent 仍要維護該區塊，但不得改程式補救。
2. `Judicial3.Legal.Tests` 目前驗證每筆來源的 `text_sha256`，但**未驗證** `PROVENANCE.json` 的檔案雜湊與統計；因此 9.1 的腳本是必要補強，不能只依賴 `dotnet test`。
3. `legal-skill/references/sources.md` 仍提到舊的扁平路徑 `knowledge/fraud_debt_public_sources.json`；實際位置是 `knowledge/public/`。屬文件修正，與本輪法律內容分開處理。
4. `MIGRATION.json` 的 P0 對照型別與實際程式不一致：`CatalogIntegrity` 無對應檔案，`PoliceCoverage` 實際類別為 `PoliceCoverageMap`。由程式 agent 核對，不由法律 agent 修改。
4. `datasys` 已凍結為唯讀對照；不要用 `datasys` 的 pytest 當成本輪驗收，也不要把 `judicial` 的資料同步回 `datasys`。

---

## 12. 什麼算成功（情境示例）

- **情境 A：** 六類特別程序都找到直接條文並通過兩輪比對 → `SPECIAL_CASE_PROCEDURES` 可改 `PROVIDED`；若分流四面的刑事／其他機關仍需解釋，`CASE_DIVERSION` 仍可維持 `PENDING`。這是合格。
- **情境 B：** 組織犯罪只有檢舉人保護，沒有直接處理程序 → `SPECIAL_CASE_PROCEDURES` 維持 `PENDING`，`open_questions` 列出五類已覆蓋、組織犯罪未覆蓋與下一步。這是合格。
- **情境 C：** 官方網站在兩輪中偶發失敗，第三次仍失敗 → 該條記 `BLOCKED_SOURCE_<id>`，不更新文字、不編造；其餘項目照做。這是合格。
- **不合格：** 把法院管轄條文直接當警察分流依據、把 FAQ 當法源、把裁判當條文、只改雜湊讓比對通過、把 PENDING 硬改 PROVIDED。

---

## 13. 快速指令卡

```bash
# 法規索引（省略條號）
"D:/工作用/_refs/datasys/.local/dev-venv/Scripts/legal-skills-taiwan.exe" law-lookup \
  "D:/工作用/_refs/datasys/.local/law-data/20261120/central-v1.sqlite" C0010011

# 單條查詢
"D:/工作用/_refs/datasys/.local/dev-venv/Scripts/legal-skills-taiwan.exe" law-lookup \
  "D:/工作用/_refs/datasys/.local/law-data/20261120/central-v1.sqlite" C0010011 18

# 官方比對（唯讀）
cd "D:/工作用/_refs/datasys/legal-skills-taiwan"
"../.local/dev-venv/Scripts/python.exe" -m tools.catalog_crosscheck \
  "D:/工作用/judicial/legal-skill/knowledge/public/police_procedure_public_sources.json"

# C# 資料契約測試
cd "D:/工作用/judicial/judicial3-product"
dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release
```

---

## 14. 第二階段：法律審查工作包（G03–G07、G10）

第一階段（G02）通過後才進入本節。本節只做法律審查與法源核對，不實作程式、不新增功能、不擴大範圍。

### 14.1 進入條件與角色

- 前置：§2 的 G0–G7 全部通過；`PROGRESS.json` 顯示對應程式單元已交付；對應 fixture 可重跑。
- 角色：以 `LEGAL_REVIEWER` 執行。同一 agent 可切換角色，但同一單元不得同時修改程式、測試或被審查的法律資料；切換前重讀 `GOAL.md` §5。
- 輸入只限虛構案例與公開法源；缺輸入時標 `BLOCKED_INPUT`，不得自造案例、條文或裁判。
- 產出寫入 `product/evidence/legal-review-<YYYYMMDD>-<gate>.md`；只記審查結論、證據位置與版本，不記真實案件、個資或私有內容。
- 不得修改 `AGENT_TASKS.json`、`MIGRATION.json`、`PROGRESS.json`、`GAP_REGISTER.json`、程式或測試。發現缺口寫進報告，由程式 agent 登錄。

### 14.2 工作包與順序

| ID | Gate | 何時可開始 | 審查對象 |
|:--|:--|:--|:--|
| LR-01 | GATE-03 | 分析與追溯單元交付、fixture 可重跑 | 虛構案例的候選罪名、要件、證據缺口、逐字引文 |
| LR-02 | GATE-04 | 問句契約與覆蓋矩陣交付 | 各身分問句、要件對應、權利界線 |
| LR-03 | GATE-05 | 追問引擎與停止條件交付 | 回答→追問決策、輪次、重複與循環案例 |
| LR-04 | GATE-06 | 證據分析與失效傳播交付 | 證據支持／不足／矛盾、來源版本、撤回 |
| LR-05 | GATE-07 | 程序檢查單元交付（G02 已完成法源部分） | 12 個流程、特殊程序、警權界線、表單版本 |
| LR-06 | GATE-01／GATE-09 | 法規更新與影響分析單元交付 | 新舊條文、施行日、受影響流程與重算標記 |

順序依上表；前一項未交付時標 `BLOCKED_INPUT` 並跳下一項，不得用文件描述代替可重跑的輸入。

### 14.3 各工作包必查項目

**LR-01 法律分析**

- 候選罪名是否由案例事實與公開法源支撐，而非模型記憶或常識。
- 每個要件是否逐項標示該當／不該當／`UNKNOWN`；`UNKNOWN` 不得寫成已證實。
- 支持與反證是否同時保留；矛盾是否留下而非被摘要掉。
- 每個引文是否逐字、可回溯到來源 ID 與版本；有無捏造條號、字號或見解。
- 證據缺口是否具體可行，而不是「補齊資料」這類空話。

**LR-02 智慧問句**

- 身分 × 要件覆蓋矩陣是否完整；每題是否對應待查事實與法源。
- 是否中立、無誘導、無未證實前提。
- 權利告知與程序界線是否由規則決定，而非模型自由發揮。
- 逐字依據是否存在；重複率與覆蓋率是否可量測。

**LR-03 動態追問**

- 是否由回答、仍缺事實與矛盾驅動，而不是固定題庫。
- 停止條件、輪次上限、重複偵測是否可重現。
- 是否把回答自動當成事實；歷史是否保留且可追溯。
- 循環、無進展與反覆追問案例是否有反例。

**LR-04 證據分析**

- 每項證據支持／不足以支持哪個要件；矛盾與缺口是否標明。
- 證據來源與版本是否可追溯；撤回或變更是否使相關分析失效。
- 是否虛構證物、供述、時間或因果。
- 未揭示資料是否被當成已存在。

**LR-05 勤務程序**

- 12 個 `items` 與特殊程序是否都有法源或明確缺口；`PENDING` 是否可交接。
- 程序檢查是否越權代替承辦人決定；內部慣例是否被誤當法律。
- 表單、例稿與手冊的版本、機關與授權是否確認；未確認者不得引用。
- 警權界線（《警察職權行使法》第 6、7、29 條）與救濟是否正確引用。

**LR-06 法規更新**

- 新舊文字、公布日、施行日、版本與雜湊是否可比較。
- 條號搬移、施行日未知、舊版適用是否有處理規則且未推定。
- 受影響的流程、要件、問句與分析是否被標記待重算或失效。
- 是否靜默覆寫；是否把 `content_sha256` 當成法律正確或現行有效的證明。

### 14.4 判定與回報

每案判定只能是：`PASS`、`FAIL`、`NEEDS_HUMAN`、`BLOCKED_INPUT`。

- `FAIL` 必須指出：違反的規則或條文、案例 ID、可重現步驟、證據位置。
- `NEEDS_HUMAN` 必須寫明問題、可選項，以及為何不能由 agent 決定。
- 報告固定欄位：Gate、角色、輸入版本（commit／fixture hash）、案例清單與判定、法源與版本、未解與待人工、下一步、固定聲明。
- 法律層 `PASS` 不替代工程或正式勤務核准；工程測試通過也不代表本包 `PASS`。

### 14.5 停止條件

沿用 §8，另加：

1. 對應程式單元或 fixture 不存在、不可重跑 → `BLOCKED_INPUT`，不得用文件或口頭描述代替。
2. 審查需要真實案件、個資或未公開資料 → 停止。
3. 需要認定個案、刑度或行為時法 → 停止，交具資格人員。
4. 發現程式與法律資料衝突 → 停止該案，寫明衝突位置交程式 agent；不得自行改碼或改法源掩蓋。

### 14.6 完成定義

- 每個工作包都有可重跑的輸入版本、逐案判定與證據位置。
- 所有 `FAIL` 都已轉成缺口報告，由程式 agent 登錄 `GAP_REGISTER.json`。
- 沒有把工程測試、文件存在或模型輸出當成法律通過。
- 報告結尾固定兩行：

```text
本報告僅就所列案例與版本判定，不宣稱整體法律審查完成；法律結論 WITHHELD。
event_date_applicability 全部維持 NOT_VERIFIED。
```