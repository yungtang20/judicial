---
doc_id: PROC-001
title: judicial3 案件管理系統作業流程與條件分支
status: DRAFT
version: 1.5
last_verified_date: 2026-11-14
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_reported_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED
ssot_references:

  - ./ACCEPTANCE.md
  - ./Architecture.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./SECURITY.md
  - ./rule.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/src/Judicial3.Application/CaseApplication.cs
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.cs
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
---

# judicial3 — process.md

> **執行邊界**：本作業規格僅以虛構案件做開發驗證。使用者已確認機關授權條件：**完成去識別化，並由使用者逐次檢視及確認的副本，可於授權範圍內外傳**（`SEC-DEC-20261114-01`）；但現行產品的實機/外傳安全驗收仍未完成，故不得把目標流程讀成當前可用的真實案件產品。
>
> **版本標籤**：`MAIN`＝GitHub main@fa03b1c 原始碼可查；`LOCAL_REPORTED`＝上傳 Architecture(1).md 所稱本機 ebc334a（無法直接查核）；`PR7`＝未合併 Draft PR #7 候選實作。每個步驟若有差異，直接列出版本，不拼裝成不存在的單一產品。

## 1. 本文件的功能與狀態語意

- **流程**：誰、在什麼前置條件下做什麼、留下什麼可追溯產物、失敗後如何處置。
- **工程狀態**：`DECIDED` / `IMPLEMENTED` / `VERIFIED` / `NOT_VERIFIED` / `BLOCKED`；Issue 關閉只代表票務狀態。
- **案件產物狀態**：`Draft`、`Confirmed`、`Rejected`、`Stale`；AI 操作另有 `Pending`、`Completed`、`Discarded`／`Superseded` 等狀態。兩組不可混用。
- **法務責任**：AI 只生成草稿／待查建議，不判斷最終犯罪成立；已確認事實、構成要件、詢問結論與文書均應由承辦人依正式法源及案件證據核對。
- **引用**：架構及 seam 見 [`Architecture.md`](./Architecture.md)；技術版本、指令與編譯方式見 [`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md)。

## 2. 業務主線總覽（To-Be）

```mermaid
flowchart TD
  A["P01 建立／開啟案件"] --> B["P02 追加原始案情、鎖定來源版本"]
  B --> C["P03 整理人物、事實、證據、來源引用"]
  C --> D{"P04 法律分析方式"}
  D -->|人工| E["人工草稿"]
  D -->|AI允許出站| F["受控生成草稿"]
  D -->|AI不可用／阻擋| E
  E --> G["P05 人工核對分析與構成要件缺口"]
  F --> G
  G --> H["P06 問句計畫、人工確認"]
  H --> I["P07 詢問／紀錄回答／補充證據"]
  I --> J{"來源／證據或法律依據是否變更？"}
  J -->|是| K["失效矩陣檢查；重審受影響草稿"]
  K --> G
  J -->|否| L["P08 條陳草稿、確認、複製純文字"]
  L --> M["P09 正式文書／移送獨立流程"]
  M --> N["P10 保存、重開、備份與追溯"]
```

**注意**：這是目標案件路徑，不代表 P01–P10 全部可在 `main` 端到端完成；尤其完整詢問筆錄、正式公文書樣板與業務核准仍有未完成部分。

## 3. 主線步驟契約

| ID | 觸發／前置條件 | 承辦人／系統步驟 | 輸出、狀態與停止條件 | 程式證據／範圍 |
| --- | --- | --- | --- | --- |
| P01 | 開啟程式，測試資料目錄可用 | 建案／選案，產生不可變 `CaseId`，可以更名但保留更名歷史 | 案件 revision 初值 0；不得跨案讀寫 | `MAIN` `case.create/list/rename`、`CaseApplication` |
| P02 | 有案件、取得最新 revision | `source.append` 只追加新原文並傳 `expectedRevision` | 成功 revision +1；版本不符拒絕；產生失效事件 | `MAIN` `SourceStore.AppendSource` |
| P03 | 已有來源 | 人工建立參與者與別名、事實、來源座標及證據索引 | 保留 `sourceId/revision/start/length`；推論不得冒充已證實事實 | `MAIN` 人物／事實與來源存取存在；完整構成要件關聯待 #20 |
| P04 | 來源可追溯，選擇分析方式 | 人工輸入或 AI 生成法律分析候選草稿 | AI 僅回 Draft；未經外傳許可則走人工支線 | `MAIN` `analysis.add/generate`；PR7 出站契約另見 §5 |
| P05 | 分析草稿存在 | 人工查核原始案情、現行法源、要件、可能反證與缺口 | 同意或拒絕；來源變更後不得繼續認作有效確認 | `MAIN` `analysis.review`；法源實質正確性未驗收 |
| P06 | 問句目的、對象、依據可指明 | 依已知事實／待查缺口生成或輸入問句，逐題核對 | Draft → Confirmed／Rejected；引用缺漏必須拒絕整批（目標） | `MAIN` 有逐題定位，但逐題 `AddQuestion` 有**部分入庫風險**；`PR7` 候選整批驗證及原子入庫 |
| P07 | 問句已確認，已確認受詢問者身分與程序條件 | 詢問、告知、記錄回答及新證據 | `answer_record` 不覆寫；完整詢問程序與權利告知未完成驗收 | `MAIN` `answer.add`／詢問相關資料表，不代表正式筆錄可用 |
| P08 | 來源與草稿可核對 | 依受理／破獲槽位編修條陳，保存 Draft，另行確認，複製純文字 | 保存≠確認；保留縮排、前後空白與換行；無 Word | `MAIN` **仍有舊路徑**；`LOCAL_REPORTED`／`PR7` 稱已拆分，待驗 |
| P09 | 確認需製作正式文書、取得核定範本 | 正式公文走預覽→修改→再次預覽確認→匯出；移送書可手動登記 | 模板未核定則不得宣稱正式產物完成 | `MAIN` `document.register_transfer`；正式文書仍待辦 |
| P10 | 案件可讀、備份路徑符合政策 | 保存既有不可變紀錄；重開、備份、選空目錄還原 | 驗證 DB、檔案完整性；不覆寫既有工作資料 | `MAIN` `backup.*`、RestoreBackupToNewDirectory；公司端未驗 |

## 4. 支線 S01：AI 不可用時的人工路徑

**觸發**：沒有金鑰、斷網、Provider 超時/403、機關資料類別不允許外傳、權限不明、人工取消、預覽過期。

1. 立即停止外部 Provider 呼叫；不改變來源與人工已保存紀錄。
2. 顯示明確可理解的錯誤，不把已經失敗的 AI 結果當作已完成產物。
3. 允許持續使用人工分析、人工問句、條陳文字、案件重開及備份功能。
4. 若準備階段產生 `Pending` 操作，應依適用版本與儲存契約標記丟棄／過時；不得留假 `Completed`。`MAIN` Desktop 全鏈記帳尚未閉環，這一步是待核對契約。
5. **不得**因重試方便而自動跨越政策閘、取消人工同意或直接重送先前案情。

完成判定：即使無 AI 服務，人工流程不被阻擋；出站拒絕的請求在網路層沒有發送。自動測試不等於公司端網路實測。

## 5. 支線 S02：受控 AI 生成（按分支區分）

### 5.1 `MAIN`（現有、僅虛構資料）

```mermaid
sequenceDiagram
  participant U as 承辦人
  participant UI as WebView2
  participant D as Desktop
  participant G as AiGateway
  participant P as PrivacyGateway
  participant X as 外部 Provider
  participant A as Application/Storage
  U->>UI: 點分析／問句生成
  UI->>D: analysis.generate / questions.generate（含 text）
  D->>G: Generate*(rawText, participants, prompt)
  G->>P: 假名化 / 政策檢查
  alt 阻擋
    G-->>D: 不送出
  else 通過
    G->>X: 假名化 payload
    X-->>G: 草稿
    G-->>D: 本機還原的草稿
    D->>A: 加入 Draft（來源 revision guard）
  end
```

**限制**：`main` 沒有 `ai.prepare` 精確全文預覽及逐次同意；既有 `text` 命令入口不滿足正式案件控制要求。不得使用真實案件。

### 5.2 `LOCAL_REPORTED`（未獨立驗證）

上傳 Architecture(1).md 稱已具 `case:<id>:egress-auth:<class>` 後端授權記帳、`syntheticOnly:false` 接線，但缺完整 UI 預覽與確認。**在本機程式與測試核對之前，不將其當作已可使用的系統流程。**

### 5.3 `PR7`（候選、未合併）

```mermaid
sequenceDiagram
  participant U as 承辦人
  participant D as Desktop 本機預覽
  participant S as Privacy / policy
  participant X as Gemini（核准範圍待外部確認）
  participant DB as SQLite
  U->>D: 開始 AI 草稿
  D->>D: ai.prepare 讀取已保存版本與資料摘要
  D->>S: 假名化／格式化敏感資訊遮蔽
  S-->>D: 實際送出文字+完整 prompt 預覽
  D-->>U: 檢查、僅追加遮蔽、重新確認
  alt 取消／過期／切案／資料變更／未核准
    D-->>U: BLOCK；沒有外傳
  else 明示確認
    U->>D: previewId + confirmed + reviewedText
    D->>D: 先消耗一次性憑證、驗證快照與範圍
    D->>X: 僅許可的去識別化請求
    X-->>D: 草稿
    D->>DB: 交易內接受草稿 + AI 操作稽核摘要
    DB-->>U: Draft；等待人工審閱
  end
```

**PR7 契約（只屬候選）**：預覽 RAM 憑證 10 分鐘、使用一次即失效；只允許追加 `[MASK-MANUAL]` 遮蔽，不能增加新事實；永久 participant GUID 不應外傳；來源／人物／答案／事實／法源／模型變更需重新準備；NVIDIA 不得套用只涉及 Gemini 的使用者聲明。使用者已確認去識別化＋使用者逐次確認的放行政策，**正式核准原件內容尚未獨立核對**；PR7 未能證明自由文字完全去識別化，也未完成公司實機驗證。此節不宣稱現有候選程式可直接用於真實案件。


### 5.4 本機第三方去識別化候選支線（To-Be；未合併、未實作）

選用 [`data-deidentification`](https://github.com/dean9703111/data-deidentification) 的**純前端 TypeScript 核心**作為司法案件的本機遮蔽候選，不將其公開網頁當成正式案件輸入介面。使用者 2026-11-14 確認的放行條件是**「去識別化＋使用者逐次預覽及確認」**，兩者皆缺一不可；此項業務決策不是公司端或程式驗收結果。

1. **取得可信原文**：Desktop 從本機 SQLite 讀取目前 `CaseId / SourceId / sourceRevision`，鎖定人物、事實、回答與法源快照；UI 不得提供任意新原文繞過此來源。
2. **本機偵測**：受控的 `data-deidentification` 核心偵測姓名、身分證、電話、地址、組織與其他支援類別；再併用案件既有的參與者/別名及司法專用規則補齊案件編號、精確時地、特殊身分、敏感自由文字。規則漏抓或誤判都須讓人覆核。
3. **遮蔽與語義保留**：對外預設**全部隱藏**，不使用上游工具的「部分保留」預設；需要區分多名當事人時採一次性穩定的角色標記（如 `[當事人-1]`、`[當事人-2]`），而非真名、永久 GUID 或可逆 CSV。不能因遮蔽而憑空改寫金額、時間次序、行為或犯罪要件。
4. **檢視實際出站內容**：同時顯示最終 user content 與 system prompt、收件供應商及模型。使用者可**增加遮蔽**，但不可以修改成含原始個資或插入新案情；任何修改都清除先前同意。
5. **單次明示確認**：使用者確認時，Desktop 重新比對 `sourceRevision / context digest / provider / model / prompt / payload hash`，消耗一次性憑證；錯誤、過期、換案、重播或漏遮蔽時 **Provider 請求 0 次**。
6. **受控出站及回寫**：僅送已確認的最終副本；Provider 回應在本機做來源版本／引用定位驗證，僅將可驗證草稿與 `ai_operation` 交易落地，並交承辦人再次審閱。隱私編碼對照留本機記憶體、不出站、不寫可逆 CSV。
7. **中止與恢復**：任何不確定去識別化或漏遮蔽提示，先取消外傳、保留原案件與人工路徑；不得將**人工同意**誤當作**自動偵測完全正確**的證明。

**整合關卡**：在虛構測資上完成 `SEC-T13`～`SEC-T17`、前端/後端契約測試與 Windows WebView2 實機測試之前，這條支線是 **PROPOSED / NOT VERIFIED**。詳見 [`TECHNICAL_DESIGN.md §6.3`](./TECHNICAL_DESIGN.md) 及 [`SECURITY.md`](./SECURITY.md)。

## 6. 支線 S03：詢問筆錄、權利告知及角色例外

**目標**：不同程序身分（被害人、告訴人、證人、涉嫌人等）應以當次有效身分與法律適用條件決定提問順序、必要告知、紀錄欄位與證據保存；問句必須能指向事實／要件／待查事項，不誘導、不預設犯罪成立。缺少權利告知或身分確認時不得宣稱正式詢問程序完成。

**現有資料基礎**：schema v11 包含 `participant_role_assignment`、`inquiry_session`、`question_plan_item`、`pending_check`、`pending_check_coverage`，但這不等於正式筆錄 UI 及程序合規流程已完成。來源：[SourceStore.Inquiry.cs](../judicial3-product/src/Judicial3.Storage/SourceStore.Inquiry.cs)。

**條件分支**：

- 身分變更：保留歷史指派與依據，當次詢問採可追溯身分；不得直接覆寫既有角色。
- 有待查缺口：補足來源、證據及目的後再生成問句；無法對照要件的模型推測只能當待查建議。
- 新回答導致矛盾：保留原回答，新增反證或新來源，啟動下游重新審核；`MAIN` 尚未證實所有依賴都有自動失效。
- 涉特殊程序與特定罪名：使用者另提供的內部規定需先經法規日期、正式來源與權責核對，再作為專項規則，不得在本通用文件寫死未核准的程序結論。

**狀態**：`DESIGNED / PARTIAL`；未取得法律程序、範本和 UI/E2E 證據時 `NOT_VERIFIED`。

## 7. 支線 S04：兩種文書交付不可混用

### 7.1 條陳（受理／破獲；核定目標）

1. 選擇正確條陳槽位與範本，取得對應來源 revision。
2. 在畫面預覽與直接編輯純文字；未存文字在切換槽位時應保留／要求處置。
3. 「保存」只建立 `Draft`；不得連動批准。禁止以 `.trim()` 改動實際保存和複製的內容，僅可用修剪後是否為空判定無內容。
4. 人工核對後單獨按「確認」，才能變成 `Confirmed`；來源變更後須重新檢查 `Stale`。
5. 複製**目前選取槽位**、當前人工核定的原文（包括縮排、前後空白與換行），供貼入內網系統；**不產生 Word 檔**。

`MAIN` 的 `document.export` 與保存即確認路徑仍不符合 3、5；`LOCAL_REPORTED` 與 `PR7` 稱已補，需以合併後實際 UI/剪貼簿測試確認。

### 7.2 正式公文書與移送

依正式核定範本進行：**套用 → 預覽 → 修改 → 再次預覽 → 明示確認 → 匯出／登記版本**。若範本未核定，停止正式匯出並維持草稿。移送書可由 `document.register_transfer` 手動登記既有檔案，與完整自動生成不同；不得把條陳純文字複製功能重新接回 Word 匯出。

## 8. 支線 S05：異常、重試與資料保存

| 觸發 | 系統應執行 | 不可執行 | 現況 |
| --- | --- | --- | --- |
| 案件 revision 已更新 | 拒絕舊版本寫入，保留歷史，提示重讀與重算 | 默默覆蓋新來源 | `MAIN` 已有 expectedRevision |
| AI 回覆晚到 | 再驗證快照，丟棄過時操作 | 把舊輸出入庫為最新 | `MAIN` pending op 來源失效已有；Desktop 全鏈未完成；PR7 強化 |
| 引文座標不符 | **目標：先驗全部、整批拒絕**，回報缺漏 | 先寫前幾題造成半套 | `MAIN` 逐題定位後立即 `AddQuestion`，若後題失敗可能已部分入庫；`PR7` 候選改 `AcceptAiQuestionBatch` |
| 非同一案件資料 | 阻擋跨案讀寫、還原及確認 | 沿用另一案件 token/引用 | 架構及 Storage 有約束，實機待驗 |
| 未完成編輯便切槽 | 保留編輯，要求先保存或放棄 | 悄悄丟稿／錯槽複製 | `LOCAL_REPORTED`／PR7 功能；`MAIN` 待補 |
| 不支援／半套 schema | 拒絕破壞性遷移並先備份 | 猜測修補或覆寫資料 | `MAIN` v11；PR7 v12 候選 |
| 備份還原失敗 | 保留原資料與備份；清理新目標半成品 | 覆寫使用中資料庫 | `MAIN` 有 RestoreBackupToNewDirectory |
| 正式資料／外傳核准不明 | 停止真實案件處理與外部傳輸 | 以「AI 能用」當核准 | 所有基線均尚未取得正式外部驗證 |

## 9. 失效傳播（資料契約的流程入口）

**唯一權威失效矩陣**已移至 [`DATA_MODEL.md §7`](./DATA_MODEL.md)，使用 `INV-001`～`INV-011` ID。此處只描述承辦人碰到資料變化時的操作順序，不複製表格，以免文件漂移。

1. **識別事件**：原始來源追加、人物／事實／回答變更、法源替代、出站預覽修改、或 AI 回覆晚到。
2. **判斷版本與依賴**：使用案件 `revision`、精確 `SourceReference`、相關資料快照及法源版本，查詢相符 `INV-*`；不能將所有變動一律視為同一來源事件。
3. **遵守 As-Is／To-Be 邊界**：`main` 的來源新增會直接使分析、具條件的問句／條陳及 Pending AI 操作失效；人物、法源等變動的完整自動失效仍屬候選或待定，不得宣稱已完成。
4. **顯示與阻擋**：對已確定 `Stale`／`Superseded` 的產物提示承辦人重審；交付閘未實作或未驗證時，應阻止將舊資料冒充現行有效版本，不得以舊文件 `is_active` 欄位替代人工確認。
5. **保留與證明**：保留原始來源、回答、歷史文書與稽核；用版本前後狀態、交易結果、測試與 SHA-256 證明，不能因 UI 顯示成功就視為資料一致。

本節與 [`DATA_MODEL.md`](./DATA_MODEL.md) 若發生衝突，以**同一 Git 基線下的資料庫實作及其可重現測試**為準，先提出更正／決策，不能任選一份文字覆蓋另一份。

## 10. 驗收場景（已映射至 [`ACCEPTANCE.md`](./ACCEPTANCE.md)，仍待實測）

| ID | 以虛構資料重跑的場景 | 最低驗證證據 | 當前門檻 |
| --- | --- | --- | --- |
| PROC-T01 | 建案→追加來源→關閉重開，資料一致 | SQLite / SourceCheck log + hash | 本次未重跑 |
| PROC-T02 | 兩個案件同名人物，不可串案 | Storage 隔離單測／E2E | 本次未重跑 |
| PROC-T03 | revision +1 → 草稿、問句、條陳、Pending op 失效符合條件 | 失效轉移前後 DB snapshot + 測試 | `MAIN` 有程式，仍需版本化驗收 |
| PROC-T04 | AI 無網路／未授權 → 不發出 HTTP，人工流程可繼續 | fake provider 呼叫次數 + UI 測試 | 真實環境未驗 |
| PROC-T05 | 前題有效、後題 basisQuote 不符 → **全批 0 筆入庫** | 失敗注入 + SQLite count + rollback 證據 | **MAIN 有部分入庫風險；PR7 候選有整批驗證/交易，尚未實機重跑** |
| PROC-T06 | 條陳保存不確認、複製保留空白、切槽不丟稿、無 Word CTA | Node regression + Windows WebView2 clipboard E2E | `MAIN` 有差距；PR7 未實機驗 |
| PROC-T07 | 預覽取消／重播／過期／切案／變更模型，provider 0 呼叫 | PR7 契約＋Mock/Windows 驗證 | PR7 自動測試，不代表正式核准 |
| PROC-T08 | 備份→空目錄還原→完整性比對、來源零變動 | integrity_check、foreign_key_check、逐檔 SHA-256 | 公司端未驗 |
| PROC-T09 | 核定正式樣板 → 修改 → 再預覽 → 才匯出 | 核定範本、版型比對、人工簽認 | BLOCKED：正式範本未確認 |

`L0`（公司環境）、`G0`（外傳政策）、`G1`（法源召回）、`B0`（法律品質）、`M0`（端到端）缺一不可；任何 CI、Issue close、功能 demo 不得自行提升上述關卡狀態。

## 11. 依賴決策與更新規則

- 案件資料契約、事實—要件—證據—問句關係：[`#20`](https://github.com/yungtang20/judicial1/issues/20)；法源來源 [`#19`](https://github.com/yungtang20/judicial1/issues/19)；問句契約 [`#21`](https://github.com/yungtang20/judicial1/issues/21)；失效與待查方向 [`#22`](https://github.com/yungtang20/judicial1/issues/22)。
- 正式文書流程：[`#17`](https://github.com/yungtang20/judicial1/issues/17)；條陳/清理交付 [`#34`](https://github.com/yungtang20/judicial1/issues/34)；公司端與 AI 預覽實機驗收 [`#11`](https://github.com/yungtang20/judicial1/issues/11)。
- 任何「已完成」主張需附：分支、完整 SHA、程式入口、測試名稱、輸出證據、證據等級。以最新已合併分支及本機 HEAD 重比後才可改版。
- 影響 `ARCH-001`～`ARCH-010` 的變更，先改架構契約；規則或資料模型有衝突時先做 ADR／決策，不默默選一邊。
