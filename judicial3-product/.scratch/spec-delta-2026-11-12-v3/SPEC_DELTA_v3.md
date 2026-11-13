# SPEC 增量 v3：法律分析深化、智慧問句、純文字條陳、正式公文書模板

- 方法：**ADAPTED**（Matt `ask-matt → to-spec → to-tickets`＋`domain-modeling`；沿用既有規則，不新增方法論）。
- 基準：HEAD `25063b4`、`PLAN_v8.1.md`、`CONTRACTS.md`、v2 增量規格、使用者本輪 P0／P1 指示。
- 性質：**增量規格 v3**，不取代 PLAN v8.1；v1／v2 完整保留。
- 本輪不實作、不遷移、不發布 Issue、不改既有票券狀態。

---

## 1. Problem Statement

產品已能建案、保存來源（append-only）、產生中立問句、記錄回答、儲存條陳並匯出 Word。四個結構性落差仍在：

1. **法律分析只有結論字串**：無「構成要件 × 事實」逐項對應、無支持／反向證據分列、無 AI 推論與已確認事實分離、無法源版本與驗證狀態。
2. **問句不是詢問計畫**：無多重程序身分、無詢問場次、無目的／待確認／依據、無待查覆蓋、來源修訂後問句不轉 STALE。
3. **條陳不是可交付純文字**：存檔即確認、複製可能取舊版、未保證逐字。
4. **正式公文書沒有模板管線**：現有 `document.export` 是重新組版，不是套版填空；從未證明能忠實預覽 Word 版面。

共同風險：把推論當結論、把草稿當定稿、把複製當送出、把重新組版當套版、把合法值域當已驗證。

---

## 2. Solution

不改變現有架構（C#/.NET 10、WinForms、WebView2、SQLite、Gemini、Privacy Gateway、Open XML SDK、本機 EXE；無 localhost server、無本機 LLM、無雲端同步）。

### 2.1 法律分析：元素級涵攝與法源版本

- `LegalAnalysis` 內含：`OffenseCandidate`、`ElementMapping`、`DisputeItem`、`ProceduralGap`、`ReceptionInquiryItem`、`InferenceFlag`。
- 每個 `ElementMapping` 帶 `LegalSourceRef`（名稱、版本、適用日、SHA-256、取得日、`source_status`、驗證紀錄 ID）。
- 缺原件 → `SOURCE_MISSING`；二手轉錄 → `UNVERIFIED_TRANSCRIPT`；取得原件未核對 → `RETRIEVED_UNREVIEWED`；已核驗 → `VERIFIED`；失效 → `SUPERSEDED`。
- 來源修訂或法源狀態變更 → 分析 `STALE`，要求重新檢查影響，不自動覆蓋。
- 模型輸出永不等于正式法律結論；UI 必須區分「已確認事實」與「AI 推論」。

### 2.2 智慧問句：批次詢問計畫與多重程序身分

- 四來源：案情事實、要件缺口、受理詢問項目（未驗證轉錄，只能當候選清單）、手動規則。
- **多重程序身分**：同一人可同時是「被害人＋告訴人」或先證人後犯罪嫌疑人。以 `participant_role_assignment` 表達，含生效時間與依據。
- **詢問場次**：`inquiry_session` 綁定參與者、當時的角色指派、程序種類、起訖時間與權利告知紀錄。
- 每題必含：`purpose`、`pendingCheck`、`sourceRef`、`targetRole`、`inquirySessionId`。
- 單批上限 12 題（沿用），支援分批與待查覆蓋追蹤。
- 中立、允許否認／拒絕／不記得／反證；矛盾時提供建議追問。
- 113 函未取得官方原件前，不得標成「已驗證法定必問規則」。

### 2.3 純文字條陳：所見即所複製

- 主流程：`目前條陳 → 修改 → 一鍵複製目前顯示內容`。
- 四態：目前編輯（未存）／已存草稿／已確認／已複製。
- **預設複製目前編輯器純文字緩衝區**；不強迫選版本；不得默默回退到較舊確認版。
- 歷史確認版本另開面板；可載入編輯器後再複製。
- 逐字保留標點、空白、縮排、空行、換行、特殊字元；`<script>` 視為文字。
- 複製成功 ≠ 送出；不得推進案件階段；不觸發 Gemini。

### 2.4 正式公文書：先驗證預覽，再談完整功能

- 流程：`匯入模板 → 選模板 → 對欄位 → 填值 → 預覽 → 修正 → 檢核 → 確認 → 下載`。
- **先由 08 spike 判定能否忠實預覽**；不能，則 06 維持 `BLOCKED`。
- 三層必須分開：結構化內容預覽（L1）／Word 版面預覽（L2）／最終 DOCX（L3）。
- 結構化 HTML 預覽**不得**冒充 Word 實際排版。
- 原始模板不可覆寫；只有封閉式授權的欄位可填；固定文字／保護結構／字型／樣式／表格寬度不變。
- 檢核失敗不得標成功；下載與預覽同資料版本。

### 2.5 領域邊界

`筆錄／詢問紀錄`、`條陳`、`正式公文書` 三者分立；既有筆錄／移送書／Word 功能不得刪除。

---

## 3. User Stories

### 3.1 法律分析

- **US-A1**：我要看到每個要件對應的事實、支持證據、反向證據。
- **US-A2**：我要一眼分辨 AI 推論與已確認事實。
- **US-A3**：我要看到法源版本與適用日；二手轉錄要標 `UNVERIFIED_TRANSCRIPT`。
- **US-A4**：來源或法源變更後，舊分析要標已過期並提示重新檢查。
- **US-A5**：矛盾證據要並列，不得自動擇一。
- **US-A6**：我要知道這個法源是「沒原件」、「只有轉錄」、「有原件未核對」還是「已核驗」。

### 3.2 智慧問句

- **US-Q1**：我要依事實＋要件＋受理項目＋手動規則批次產生問句。
- **US-Q2**：每題要告訴我目的、待確認什麼、依據、對象身分、詢問場次。
- **US-Q3**：我要能描述同一人的多重程序身分與生效時間，而不是被迫選一個。
- **US-Q4**：我要能記錄否認／拒絕／不記得／反證，系統不得補答案。
- **US-Q5**：矛盾時給我建議追問，由我決定是否採用。
- **US-Q6**：我要知道哪些待查項目還沒被任何問句覆蓋。
- **US-Q7**：來源修訂後，我要知道哪些問句過期，且回答歷史仍保留。
- **US-Q8**：同一人先證人後犯罪嫌疑人時，我要看到兩個階段各自的問答與程序紀錄。

### 3.3 純文字條陳

- **US-B1**：我要修改目前條陳，然後一鍵複製目前看到的內容。
- **US-B2**：我要分清目前編輯（未存）／已存草稿／已確認／已複製。
- **US-B3**：我不要每次複製都被迫選版本；歷史版本要另外看。
- **US-B4**：複製要逐字保留我的標點、空白、空行、換行、特殊字元。
- **US-B5**：複製不代表送出，也不改變案件階段。
- **US-B6**：重開案件後草稿與確認版仍在。
- **US-B7**：編輯條陳不得改到來源事實或回答。

### 3.4 正式公文書

- **US-D1**：我要能手動匯入模板，系統保存原件與 SHA-256。
- **US-D2**：我要對應欄位，只有存在、屬於此範本、版本正確且已核准的欄位可填。
- **US-D3**：我要預覽並修正；若系統不能保證忠實預覽，要明白告訴我是哪一層。
- **US-D4**：我要下載 DOCX，固定文字、字型、樣式、表格寬度與模板一致。
- **US-D5**：我要系統拒絕巨集、外部連結、內嵌物件、數位簽章、不支援格式。
- **US-D6**：預覽不可行時，功能要維持 BLOCKED，不能假裝完成。

### 3.5 系統與治理

- **US-S1**：CaseId 不變、來源只追加、版本可回溯。
- **US-S2**：備份／還原涵蓋新表，舊案件與舊文件仍可讀。
- **US-S3**：AI 只在人工明確要求時呼叫，請求／回應綁定案件、來源版本、回答狀態、證據、法源、規則、模型與輸入 digest。
- **US-S4**：晚到或已取消的回應不得覆蓋較新資料。
- **US-S5**：L0／G0／G1／B0／M0 閘門不因本次增量而降級。
- **US-S6**：測試不得被刪除、略過或放寬後仍算通過。

---

## 4. Implementation Decisions

### 4.1 資料結構歸屬（最小共用契約）

**原則**：01 只建跨票共用結構；其餘各票自帶 additive migration，單一擁有者，禁止兩票同建一表。

| 結構 | 擁有票 | 用途 |
|---|---|---|
| 遷移框架（版本表、備份、可重入） | 01 | 所有票的基礎 |
| `ai_operation`（含 `input_digest`） | 01 | 02／03／04 共用的 AI 呼叫稽核、晚到丟棄、輸入版本 |
| `legal_source`＋`legal_source_verification` | 01 | 法源登錄與核驗事件；02／03 共用 |
| `analysis_run`／`analysis_element`／`analysis_dispute`／`analysis_gap` | 02 | 元素級分析 |
| `participant_role_assignment`／`inquiry_session` | 03 | 多重程序身分、生效時間、詢問場次 |
| `question_plan_item`／`pending_check`／`pending_check_coverage` | 03 | 問句計畫、分批、覆蓋追蹤 |
| `question` 的 `source_revision`／`origin` 與 review trigger 調整 | 03 | 問句 STALE 與 AI／人工區分 |
| `answer_correction` | 04 | 回答更正（append-only） |
| `artifact_dependency` | 04 | 更正後連鎖 STALE |
| `brief_revision`／`brief_copy_log` | 05 | 條陳四態與複製紀錄 |
| `document_template`／`template_field`／`template_field_value`／`document_render` | 06 | 模板、欄位、值、產出 |
| `case_stage_event`（**僅在 P-03／P-04 核定後**） | 09（候選） | 階段完成事件 |

**遷移協調**：每票只新增自己的表／欄；schema 版本由整合者依合併順序遞增；migration 必須可重入。合併後重跑測試基線比對。

### 4.2 法源驗證契約

`legal_source.source_status` 固定五值：

| 值 | 意義 | 必要欄位 |
|---|---|---|
| `SourceMissing` | 尚未取得原件 | `sha256` 可 NULL |
| `UnverifiedTranscript` | 只有二手轉錄 | `sha256` 可 NULL；需註明轉錄來源 |
| `RetrievedUnreviewed` | 已取得原始官方資料，尚未核對 | `sha256` 非空；`retrieved_at` 非空 |
| `Verified` | 已由授權審查者核驗 | 需相符的 `legal_source_verification` |
| `Superseded` | 失效／被替代／需重新審查 | `superseded_by` 或 `note` |

`legal_source_verification`（append-only）必要欄位：

`verification_id`、`source_id`、`sha256`、`source_version`、`verified_at`、`verified_by`、`verification_method`、`approval_ref`、`evidence_ref`、`note`。

DB 防線：

1. 轉移 trigger：只允許
   `SourceMissing → UnverifiedTranscript / RetrievedUnreviewed`、
   `UnverifiedTranscript → RetrievedUnreviewed`、
   `RetrievedUnreviewed → Verified / Superseded`、
   `Verified → Superseded`。
2. 驗證事件 trigger：`Verified` 必須存在 `source_id + sha256 + source_version` 完全相符且 `verified_by`／`verified_at`／`approval_ref`／`evidence_ref` 非空的紀錄。
3. 凍結 trigger：`Verified` 後不得直接改 `sha256`／`version`／`effective_date`；先 `Superseded`，再重新核驗。
4. `legal_source` 與 `legal_source_verification` 均禁止 DELETE。

> **CHECK 只保證值域；不得宣稱 CHECK 能保證法源真實性。** 需以驗證事件＋授權紀錄＋測試補足。

113 年 10 月 11 日警署刑偵字第 1130013461 號函：`UnverifiedTranscript`，`sha256 = NULL`，不得因本規格修訂而升級。

### 4.3 舊資料映射

- 舊 `Brief.State` **依原始值一對一映射**：`Confirmed → Confirmed`、`Draft → Draft`、`Rejected → Rejected`；禁止無條件轉 Confirmed。
- 舊 `DocumentVersion` 不動。
- 舊 `ParticipantRole`：`Victim/Suspect/Witness/Other` 轉為一筆 role assignment；`Other` 保留並可加註記，不猜測。
- 舊問句：`source_revision` 以現有 `question_source` 的最小 revision 回填；無來源連結者留 NULL 並標 `legacy_unlinked`。`origin` 一律 `Legacy`（不得猜 AI／人工）。
- 舊分析 raw JSON 保留為 `legacy`。
- 還原舊備份後可自動升版。

### 4.4 AI 呼叫邊界與輸入版本

```
初始分析 → 批次產生問句 → 記錄實際回答 → 本機檢查 → 人工要求新的 AI 追問
```

- 不得每答自動呼叫。
- 一律經 Privacy Gateway／G0／ApprovalBaseline。
- `ai_operation` 綁定：
  `case_id`、`source_revision`、`answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_digest`、`input_snapshot`、`rule_version`、`model_version`、`request_hash`、`operation_id`。
- **接受回覆前必须重算 `input_digest`**：
  - 相符 → 可寫入，記錄 `operation_id`。
  - 不符 → `Superseded`／`INPUT_CHANGED`，不得寫入目前資料。
- 回答更正、證據版本變更、法源狀態變更、規則／模型版本變更，都會改變 digest。
- 離線時回答記錄、已存問句、草稿仍可用。

### 4.5 回答更正的連鎖 STALE

- `artifact_dependency(source_kind, source_id, dependent_kind, dependent_id, created_at, dependency_reason)`。
- **產出時就寫邊**：分析依賴回答／事實／來源；問句依賴事實／要件缺口／受理項目；條陳依賴分析／問句／回答；未定稿文書依賴條陳／回答。
- 更正 → 以遞迴查詢找出閉包 → 分析、問句、條陳草稿、未定稿正式文書標 `STALE`。
- 已定稿正式文件內容不變；只加「來源於定稿後變更」提示。
- 更正理由 `reason` nullable；政策未核定前不強制。
- 驗收必須證明邊確實存在且被使用；空邊不得聲稱連鎖成功。

### 4.6 條陳複製契約

- 主流程：`目前條陳 → 修改 → 一鍵複製目前顯示內容`。
- UI 以純文字緩衝區為真實來源；預覽由緩衝區產生，複製直接讀緩衝區。
- 預設複製目前編輯器內容（含未存變更），明確顯示「目前編輯（未存）」。
- 歷史版本另開面板；選取歷史版本時先載入編輯器，再由使用者按複製。
- 不做 HTML／Markdown 剝除；`<`、`>`、`&`、`&amp;`、`<script>` 一律視為文字。
- 複製後記 `copied_hash` 與來源（目前編輯／版本 ID）；與來源不一致時提示。
- 複製成功只顯示「已複製」；不得顯示「已送出」或改階段；不呼叫 Gemini。

### 4.7 正式文書與預覽

- 08 先判定：Word 渲染（A）／LibreOffice（B）／僅結構檢查（C）／無可行方案（D）。
- 06 只在 08 給出 A 或 B 後進行；C／D 時 06 維持 `BLOCKED`（除非使用者明確接受限制並改寫需求）。
- 三層預覽必須分開標示：
  - L1 結構化內容預覽：文字、段落順序、表格欄位、固定文字。
  - L2 Word 版面預覽：分頁、頁首頁尾、字型、行距、表格寬度。
  - L3 最終 DOCX：下載後 Word 開檔結果。
- 結構化 HTML 只能標「結構檢查」，不得標「Word 排版預覽」。
- 欄位授權採封閉式 `NOT EXISTS`（見 06 票）；`approved != 1` 會因 NULL 語意繞過。
- 保護性檢核比對固定文字、段落結構、樣式 ID、字型、表格 `gridCol` 寬度，不以整檔雜湊。

### 4.8 案件階段語意（需人工核定）

現況階段由檔名關鍵字推導（`Program.cs:303-306`），**不得**作為法定程序完成證明。

| 階段 | 建議完成條件（皆需人工按下「完成」並記錄） |
|---|---|
| 受理完成 | 受理條陳已人工確認 ＋ 受理文件已確認（或經人工豁免並記錄理由）＋ 人工「完成受理」 |
| 破獲完成 | 破獲條陳已人工確認 ＋ 破獲文件已確認（或豁免）＋ 罪名／涉嫌人已人工確認 ＋ 人工「完成破獲」 |
| 移送完成 | 移送書已登記 ＋ 人工確認 ＋ 人工「完成移送」 |

規則：

- 新增 `case_stage_event`（append-only，含操作人、時間、理由、佐證）作為階段推進依據。
- 未導入前，維持檔名推導唯讀相容。
- **不得**以複製、剪貼簿、檔案存在與否推定完成。
- 取消條陳 Word 不得讓案件永久卡住；需有撤回／豁免並記錄理由。
- 複製條陳、確認條陳都不得推進階段。
- 此為 **P-03／P-04**，需使用者核定後才實作；候選票 `09`，`pending-decision`，不得標 READY。

### 4.9 閘門定義（沿用 PLAN v8.1）

| 閘門 | 定義 |
|---|---|
| L0 | 公司 Windows 實機可行性 |
| G0 | 外傳資料保護與核准控制 |
| G1 | 正式資料使用前的真實文字偵測評估 |
| B0 | 法律分析與智慧問句品質（人類審查） |
| M0 | 端到端案件流程驗收 |

> 詳細影響見 `REGRESSION_AND_GATE_IMPACT_v3.md`。備份／還原是 M0 前置，不是 B0。單一票通過不得等同 Gate PASS。

---

## 5. Testing Decisions

### 5.1 測試層次

1. Domain 單元：元素狀態機、推論標記、多重身分與生效時間、回答更正序號、條陳四態。
2. Storage：additive migration、append-only、STALE 連鎖、備份還原、模板 SHA-256、trigger（含 NULL 反例）。
3. AI 契約：結構化輸出、缺欄位拒絕、`SOURCE_MISSING`、晚到丟棄、`input_digest` 不符拒絕。
4. UI/Harness E2E：虛構黃金案例。
5. 負向驗收：見 5.3。

### 5.2 測試基線比對（取代「全綠」）

- 以 `TEST_BASELINE_HEAD.txt` 的 190 個唯一測試識別碼為基準（SHA-256 `7333CB78…C0502B`）。
- 變更後必須逐項比對：
  - 不得刪除既有測試 ID。
  - 不得以 `Skip`／條件編譯使測試不執行。
  - 不得放寬斷言（例如把 `Equal` 改 `Contains`）而未在 PR 說明。
  - 新增測試可增加 ID。
- 若必須改名／合併，需記錄「舊 ID → 新 ID → 理由」，並由審查者確認覆蓋等價。
- 「190 全綠」不再是相容性證據；必須附 ID diff。
- 只有測試清單、沒有實際執行 → 不得宣稱已執行。

### 5.3 必要負向驗收（節錄）

- 法律分析：匯款≠詐欺、版本未知≠已驗證、矛盾不擇一、舊點次不冒充、來源變更重檢。
- 問句／回答：不虛構、拒絕／不記得／否認保留、不強迫程序、10 答≠10 呼叫、晚到不覆蓋、同一人多重身分不被互斥。
- 條陳：重開仍在、複製＝目前編輯器逐字、長文／空行／特殊字元保留、編輯不改來源、複製不推進階段。
- 正式文書：模板不覆寫、未授權欄位不可改（含不存在／NULL／舊版本）、固定格式保留、分頁差異可偵測、下載與預覽同版本、失敗不標成功。
- 系統：不跨案、CaseId 不變、原始資料不覆寫、搜尋／備份可用、舊文件可讀、移送書正常、閘門未降級、毒品規則未破壞。

---

## 6. Out of Scope

- 不建 localhost server、不引入本機 LLM、不做雲端同步。
- 不自動送出公文、不串接機關系統。
- 不由 AI 產生正式法律結論或填未確認事實。
- 不刪既有筆錄／移送書／Word。
- 不執行遷移（本輪）。
- 不建立外部 Issue、不改票券狀態。
- 不追求 DOCX 像素級一致；不可得則 `BLOCKED`。
- 不取得 113 函官方原件（外部依賴）。

---

## 7. Further Notes

### 7.1 未決事項

| 編號 | 問題 | v3 建議 | 卡住的票 |
|---|---|---|---|
| P-01 | 法源存 manifest 或 SQLite | SQLite `legal_source`＋manifest 匯入 | 01／02／03 |
| P-02 | schema 節奏 | 各票 additive；01 只建共用 | 01 |
| P-03 | 是否新增 `case_stage_event` | 先維持檔名推導；核定後由 09 做 | 09／05／06 |
| P-04 | 完成是否必須有正式文件 | 可人工豁免並記錄理由 | 09／06 |
| P-05 | 更正理由是否必填 | 先選填 | 04 |
| P-06 | 多重身分是否需生效時間 | v3 採需要（`effective_from/to`） | 03 |
| P-07 | 預覽方式 | 由 08 實測決定 | 06／08 |
| P-08 | 113 函原件 | 未取得前維持未驗證轉錄 | 02／03 |

### 7.2 與既有票券

- `surgical-refactor/09` 的 manifest 被引用，不改狀態。
- `round8-b0-phase4/05` 的回答閘門是基線。
- `round8-b0-phase4/07` 的 F-01～F-03 在 HEAD 未重跑，由 07 票重取；F-03 現況已由隔離探針判定（見 `LOCAL_STATE_AUDIT_v3 §3`）。

### 7.3 J3 落差

本機不存在 `J3-008～035`；本規格以實際票券與程式落點比對，不虛構對照。

### 7.4 v3 相對 v2 的實質差異

| 主題 | v2 | v3 |
|---|---|---|
| 法源 | CHECK 值域＋三狀態 | 五狀態＋驗證事件＋轉移／凍結 trigger |
| 欄位授權 | `approved != 1` | `NOT EXISTS ... approved = 1`（INSERT／UPDATE） |
| AI 版本 | `sourceRevision` | `input_digest`（回答／證據／法源／規則／模型／快照） |
| 依賴邊 | 只列資料表 | 產出時寫邊、更正時遞迴、驗收附邊與受影響清單 |
| 身分 | `sequence` | `effective_from/to`＋`basis_ref`＋`inquiry_session` |
| 條陳複製 | 強制版本選取 | 預設目前編輯器；歷史另開 |
| DOCX | 單一「預覽」 | L1／L2／L3＋雙環境標記 |
| CaseStage | 建議但無票 | 責任明訂；候選 09；未核定不動 |
