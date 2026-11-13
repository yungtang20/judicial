# REVISION_NOTES_v3 — 第三輪定點修正說明

- 日期：2026-11-12
- 基準：分支 `round1-agnes-provider`、HEAD `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7`
- 前版：`../spec-delta-2026-11-12-v2/`（完整保留，未覆寫）
- 性質：唯讀審查＋增量規格／票券定點修正＋隔離探針；**未改產品程式、未遷移正式資料庫、未 commit、未切分支、未部署、未發布外部 Issue、未變更既有票券狀態**
- 方法：沿用 Matt Pocock `domain-modeling`／`to-spec`／`to-tickets` 的既有規則，不新增方法論

---

## 1. 本輪結論（先講重點）

| 項目 | 結論 |
|---|---|
| P0-01 法源 Verified | 規格已補「驗證事件契約」；CHECK 不足已有可重跑證據（探針 C1） |
| P0-02 欄位授權 NULL 繞過 | 已改為封閉式 `NOT EXISTS` 授權；8 類反例有可重跑證據（B3～B6、B8～B15） |
| P0-03 AI 回覆版本 | 已改為 `input_digest`（回答＋證據＋法源＋規則＋模型＋快照），不再只看 `sourceRevision` |
| P1-01 身分與詢問時間 | 已補 `effective_from/to`、`basis_ref`、`inquiry_session`、問答綁定 |
| P1-02 F-03 矛盾 | 已用隔離探針判定：**現行 HEAD 不會**把已確認／有回答的問句轉 STALE；AI／人工來源欄位不存在 |
| P1-03 CaseStage 責任 | 已明確「複製≠送出」與「取消 Word 不得卡住」；P-03／P-04 維持 PENDING；新增候選票 09，**不標 READY** |
| P1-04 條陳複製 | 已簡化為「目前條陳 → 修改 → 一鍵複製目前顯示內容」，取消強制版本選取 |
| P1-05 DOCX 預覽 | 已拆成三層（結構／Word 版面／最終 DOCX）與 `DEVELOPMENT_TEST_PASS`／`COMPANY_RUNTIME_NOT_VERIFIED` |
| 測試證據 | 本輪實跑：190 tests／0 failed／0 skipped；ID 逐項比對 0 diff；未修改測試 |
| 尚未解決 | 產品實作全部未開始；113 函原件、公司實機 L0、真實 Gemini／G0／G1、DOCX 忠實預覽仍缺外部證據 |

> 本輪只把「規格與票券」修到可安全實作；沒有宣稱功能已完成。

---

## 2. 工作區保護與路徑關係

### 2.1 Git 事實

| 檢查 | 結果 |
|---|---|
| `git rev-parse --show-toplevel` | `D:/工作用/judicial/judicial3-product` |
| `git branch --show-current` | `round1-agnes-provider` |
| `git rev-parse HEAD` | `25063b46ddf0ef7e194a83f4bcf2d360f4950cd7` |
| `git status --porcelain=v1` | 只有未追蹤的 `.scratch/spec-delta-2026-11-12/`、`.scratch/spec-delta-2026-11-12-v2/`、`.scratch/v3-probe/`、`.audit/v3-probe-20261112/` |
| `git worktree list` | 單一 worktree：`D:/工作用/judicial/judicial3-product` |
| 已追蹤檔案變更 | 0 |

### 2.2 三個路徑的關係

| 路徑 | 是否 Git | 角色 |
|---|---|---|
| `D:\工作用\judicial\judicial3-product` | 是（唯一權威 repo） | 程式、測試、`.scratch`、`.audit` |
| `D:\工作用\judicial` | 否 | 上層資料夾，不是 repo |
| `D:\徐玉蘭\judicial` | 否 | 文件交付／匯出目錄，不是工作區 |

本輪未在 `D:\徐玉蘭\judicial` 內執行任何 Git 或建置命令；v2 檔案保持原樣，v3 以子資料夾交付。

---

## 3. v2 問題 → v3 修正對照

| # | v2 問題 | v3 修正 | 狀態 | 對應文件／票 |
|---|---|---|---|---|
| V3-01 | `legal_source` 只用 CHECK 值域就宣稱能防止 `SourceMissing→Verified` | 新增 `legal_source_verification` 事件表＋轉移 trigger＋Verified 凍結；明寫 CHECK 只驗值、不驗真實性 | 規格已修正；實作未開始 | `01`、`SPEC_DELTA_v3 §4.1`、`CONTRACT_VERIFICATION §1` |
| V3-02 | `approved != 1` 子查詢在「查無欄位」時為 NULL，`WHEN NULL` 不觸發 → 繞過 | 改為 `WHEN NOT EXISTS (... approved = 1)`；INSERT／UPDATE 各一；涵蓋 8 類反例 | 規格已修正；設計已用記憶體 SQLite 證明；產品未實作 | `06`、`CONTRACT_VERIFICATION §2` |
| V3-03 | AI 回覆只比 `sourceRevision`，回答更正不會使回覆失效 | `ai_operation` 增 `answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_snapshot`、`input_digest`；回覆接受前重算比對 | 規格已修正；實作未開始 | `04`、`SPEC_DELTA_v3 §4.3` |
| V3-04 | `artifact_dependency` 只列為資料表，未定義何時寫入、如何證明真的使用 | 明訂「產出時寫邊、更正時遞迴查閉包、標記後回讀」；驗收要求邊筆數與受影響 ID 清單 | 規格已修正；實作未開始 | `04`、`CONTRACT_VERIFICATION §4` |
| V3-05 | 多重身分只有 `sequence`，沒有生效時間／依據；問答未綁詢問場次 | 新增 `effective_from/to`、`basis_kind/ref`、`inquiry_session`；`question`／`answer` 綁 session 與 role assignment | 規格已修正；實作未開始 | `03`、`CONTRACT_VERIFICATION §5` |
| V3-06 | `LOCAL_STATE_AUDIT` 說「來源修訂後問句不會 STALE」，票 07 又要求 F-03 通過 | 以隔離探針判定實際行為；票 07 改為記錄 `EXPECTED/ACTUAL/PASS/FAIL/NOT_RUNNABLE`，不得改測試真值 | 已用證據解決描述矛盾；功能缺口仍在 | `07`、`LOCAL_STATE_AUDIT_v3 §3`、`ACCEPTANCE_EVIDENCE §2` |
| V3-07 | Spec 要求 `case_stage_event`，但所有票都把階段排除在範圍外 | 明訂責任：P-03/P-04 未核定前不改；核定後由候選票 09 承擔；05／06 明文排除 | 規格責任已釐清；決策仍 PENDING | `SPEC_DELTA_v3 §4.7`、`09` |
| V3-08 | 條陳複製強迫每次選版本，與「修改後一鍵複製」不符 | 改為預設複製目前編輯器內容；歷史版本另開面板載入；未存狀態明示 | 規格已修正；實作未開始 | `05`、`CONTRACT_VERIFICATION §6` |
| V3-09 | DOCX 預覽只談「可不可預覽」，未區分結構／版面／最終檔 | 拆三層、七類測試文件、雙環境標記；C／D 結論不得冒充 Word 預覽 | 規格已修正；實測未執行 | `08`、`SPEC_DELTA_v3 §4.6` |
| V3-10 | 測試只記「190 passed」 | 保留 ID 基線與 SHA-256；本輪附實跑與逐項比對；明寫「清單≠執行」 | 已補證據 | `ACCEPTANCE_EVIDENCE §1` |

---

## 4. P0 修正內容

### 4.1 P0-01：法源 Verified 的驗證契約

**問題本質**：SQLite `CHECK(source_status IN (...))` 只能證明「欄位值是合法字串」，不能證明「有人核對過原件」。

**v3 契約**：

1. 狀態沿用既有慣例，固定五值：
   - `SourceMissing`：尚未取得原件。
   - `UnverifiedTranscript`：只有二手轉錄。
   - `RetrievedUnreviewed`：已取得原始官方資料，尚未核對。
   - `Verified`：已由授權審查者完成核驗。
   - `Superseded`：原件／版本已失效、被替代或需重新審查。
2. 提升為 `Verified` 必須同時具備：
   - `legal_source_verification` 一筆與 `source_id + sha256 + source_version` 完全相符的紀錄；
   - `verified_at`、`verified_by`、`verification_method`、`approval_ref`、`evidence_ref` 皆非空；
   - 來源目前狀態為 `RetrievedUnreviewed`（轉移 trigger）。
3. DB 防線（三層）：
   - 狀態轉移 trigger：禁止 `SourceMissing → Verified`、`UnverifiedTranscript → Verified`。
   - 驗證事件 trigger：INSERT／UPDATE 成 `Verified` 時，找不到相符驗證紀錄即 `RAISE(ABORT)`。
   - 凍結 trigger：`Verified` 後不得直接改 `sha256`／`version`；必須先降為 `Superseded` 並重新核驗。
4. 113 年 10 月 11 日警署刑偵字第 1130013461 號函：**維持 `UnverifiedTranscript`**，`sha256 = NULL`、`verified_at = NULL`。本輪未升級、未代替審查。

**證據**：`.audit/v3-probe-20261112/probe-console.txt` C1（CHECK 允許直接升級）、C3～C7（驗證事件契約正確拒絕／允許）。

**未完成**：產品 schema 尚未建表；`01` 仍為 `pending-decision`（P-01／P-02）。

### 4.2 P0-02：封閉式欄位授權

**問題本質**：`SELECT approved ...` 查無資料時回傳 NULL；`NULL != 1` 的結果是 NULL；trigger 的 `WHEN` 只對 TRUE 生效，因此「欄位不存在」反而被放行。

**v3 契約**：

```sql
WHEN NOT EXISTS (
  SELECT 1 FROM template_field
  WHERE template_id = NEW.template_id
    AND version     = NEW.template_version
    AND field_id    = NEW.field_id
    AND approved    = 1
)
```

- 同時套用於 `BEFORE INSERT` 與 `BEFORE UPDATE`。
- 八類反例：存在且核准（允許）、存在但未核准（拒絕）、不存在（拒絕）、`template_id` 不符（拒絕）、撤銷核准（拒絕新填）、`field_id IS NULL`（拒絕）、舊版本映射（拒絕）、直接改寫受保護值（以 UPDATE trigger 拒絕）。
- 明文：**不得只驗 `approved != 1`**；也不得只靠 UI 唯讀。
- 若團隊選擇不持久化欄位值，必須刪除 DB 驗收項並改 app 層測試；**不得兩者都寫卻都不做**。

**證據**：B1～B15。naive 版本在 B3／B4／B5／B6 全部 ALLOW（繞過）；封閉版本在 B8～B15 全部 REJECT。

### 4.3 P0-03：AI 回覆的輸入版本

**問題本質**：案件來源沒變，回答仍可能被更正；只比 `sourceRevision` 會讓舊回覆被當成目前有效結論。

**v3 契約**（沿用既有版本契約，不新建版本框架）：

`ai_operation` 增下列欄位：

| 欄位 | 用途 |
|---|---|
| `source_revision` | 既有案件來源版本 |
| `answer_state_digest` | 對「實際納入的問句＋原始回答＋更正鏈」做正規化 SHA-256 |
| `evidence_digest` | 對納入的來源引用／事實／證據版本做 SHA-256 |
| `legal_source_digest` | 對使用的法源 `id/version/sha256/status` 做 SHA-256 |
| `input_snapshot` | 正規化 JSON 快照（可直接重算 digest） |
| `input_digest` | 上列＋`rule_version`＋`model_version`＋prompt 版本的總 digest |
| `accepted_artifact_kind/id` | 只有 digest 相符時才寫入的產出 |

接受規則：

1. 回覆返回時，以目前資料重算 `input_digest`。
2. 與 `ai_operation.input_digest` 不符 → 標 `Superseded`／`Discarded`，原因 `INPUT_CHANGED`，不得寫入目前分析／問句／條陳。
3. 只有相符才可寫入，且寫入時記錄 `operation_id`。
4. 回答更正、證據版本變更、法源狀態變更（例如 `UnverifiedTranscript → Verified`）都會改變 digest。
5. 六個驗收情境見 `issues/04`；每一步都要有可追溯的 `operation_id`、`correction_no`、digest 與結果。

**`artifact_dependency` 的實際使用**：

- 產出分析／問句／條陳／未定稿文書時，寫入依賴邊（不是只有表）。
- 回答更正時，以遞迴查詢找出閉包，逐一標 `STALE`；已定稿文件只加提示。
- 驗收必須附：邊的筆數、受影響 ID 清單、更正 ID、標記前後狀態。
- 若邊為空卻聲稱連鎖成功 → 失敗。

---

## 5. P1 修正內容

### 5.1 P1-01：程序身分與詢問時間

- `participant_role_assignment` 增加 `effective_from`、`effective_to`、`basis_kind`（`Event`／`Statement`／`ProcedureOrder`／`Manual`）、`basis_ref`、`recorded_at`。
- 同一人可同時有多筆角色；不得有「一人一角色」唯一約束。
- `inquiry_session` 綁 `participant_id`、`role_assignment_id`、`procedure_kind`、`started_at/ended_at`。
- `question`／`answer` 透過 `inquiry_session_id` 保留「當時用哪個身分問、哪個場次答」。
- 身分變更後，可依新角色重新檢查程序要求；舊場次不被覆蓋。
- 權利告知只能人工記錄（`notice_recorded_by` 非空）；AI 不得產生告知內容或回答。
- 虛構測試：同一人先證人（S1）後犯罪嫌疑人（S2），兩個場次、兩套問答、兩份程序紀錄都保留。

### 5.2 P1-02：F-03 矛盾與 HEAD 基線

**探針判定（隔離檔案 DB，非正式資料）**：

| 情境 | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|
| 人工＋已確認＋有回答，來源修訂 | Stale | Confirmed | **FAIL（功能缺口）** |
| 人工＋已確認＋無回答，來源修訂 | Stale | Confirmed | **FAIL（功能缺口）** |
| 人工＋草稿，來源修訂 | Stale | Draft | **FAIL（功能缺口）** |
| 人工＋已拒絕，來源修訂 | Rejected | Rejected | PASS（終止狀態） |
| 人工＋已確認＋無來源連結，來源修訂 | Confirmed（不受影響） | Confirmed | PASS |
| 已確認分析草稿，來源修訂 | Stale | Stale | PASS（對照） |
| 直接 SQL：Confirmed→Stale | REJECT | REJECT | PASS（現行 trigger 限制） |
| 直接 SQL：Draft→Stale | ALLOW | ALLOW | PASS |
| AI／人工來源欄位 | 有 | 無 | **FAIL（無法區分）** |

**結論**：

- v2 的兩份描述不是「誰對誰錯」，而是「一個描述現況、一個描述需求」。現況是**不會**轉 STALE。
- 票 07 不得再把 F-03 寫成必然 PASS；必須用上表三態記錄。
- 缺口指派給 `03`（問句生命週期：加 `source_revision`、`origin`，放寬 `Confirmed→Stale`，來源 append 時標記受影響問句）。
- 不得修改既有測試真值來讓 F-03 通過。

### 5.3 P1-03：CaseStage 責任

- 複製條陳 ≠ 正式送出；不得推進 `CaseStage`。
- 確認條陳 ≠ 送出；確認與複製都只影響條陳狀態。
- 取消條陳 Word 不得讓後續階段永久卡住；需有「撤回／豁免並記錄理由」路徑。
- 受理／破獲／移送完成條件必須有可核對依據（文件版本、人工確認、事件紀錄），不得用檔名、剪貼簿、檔案存在推定。
- 現行檔名推導僅維持唯讀相容。
- P-03／P-04 未核定前：**不新增強制文書、不新增豁免程序、不改 CaseStage 行為**。
- 若核定要改：由候選票 `09-case-stage-completion-event.md` 承擔；該票 `pending-decision`，**不是 READY**。

### 5.4 P1-04：條陳複製簡化

- 主流程只有三步：`目前條陳 → 修改 → 一鍵複製目前顯示內容`。
- 預設複製目前編輯器中的純文字緩衝區，**不強迫選版本**。
- 有未存變更時，明確顯示「目前編輯（未存）」，但不得默默改複製舊版。
- 歷史確認版本另開面板；使用者可載入編輯器再複製。
- 逐字保留繁中、Unicode、標點、空白、縮排、空行、換行、特殊字串；`<script>` 視為文字。
- 複製成功只代表寫入剪貼簿；不代表貼入、送出或階段變更；不觸發 Gemini。

### 5.5 P1-05：DOCX 預覽範圍

三層必須分開標示：

| 層 | 名稱 | 可以承諾什麼 |
|---|---|---|
| L1 | 結構化內容預覽 | 文字、段落順序、表格欄位、固定文字 |
| L2 | Word 版面預覽 | 分頁、頁首頁尾、字型、行距、表格寬度 |
| L3 | 最終 DOCX | 下載後由 Word 開檔的最終結果 |

測試文件至少：虛構短文、含表格範本、長文跨頁、頁首頁尾、指定字型／行距、固定表格寬度、已核准的實際空白範本（若可合法取得）。

環境標記：

- `DEVELOPMENT_TEST_PASS`：開發機通過。
- `COMPANY_RUNTIME_NOT_VERIFIED`：公司實機尚未驗證。
- 兩者不得互相代替；開發機通過不得寫成 L0 PASS。

結論只能是 A（Word 渲染）／B（LibreOffice）／C（僅結構檢查）／D（無可行方案）。C 不得標「Word 預覽」；D 則 06 維持 `BLOCKED`。

---

## 6. 已解決／部分解決／未解決

| 類別 | 項目 | 狀態 |
|---|---|---|
| 規格矛盾 | 閘門定義、F-03 描述、CaseStage 責任、複製流程 | 已解決 |
| 資料契約 | 法源驗證、欄位授權、AI 輸入 digest、依賴邊、身分時間 | 已修正（設計層） |
| 可執行證據 | NULL 繞過、封閉授權、CHECK 不足、問句 STALE 現況 | 已用隔離探針取得 |
| 產品實作 | 01～09 全部 | **未開始** |
| 外部證據 | 113 函原件、公司 L0、真實 Gemini／G0、G1、B0 人類評分、DOCX 忠實預覽 | **仍缺** |

---

## 7. 待使用者核定

| 編號 | 問題 | v3 建議 | 卡住的票 |
|---|---|---|---|
| P-01 | 法源存 manifest 或 SQLite | SQLite `legal_source`＋manifest 匯入 | 01／02／03 |
| P-02 | schema 節奏 | 各票 additive；01 只建共用 | 01 |
| P-03 | 是否新增 `case_stage_event` | 先維持檔名推導；核定後由 09 做 | 09／05／06 |
| P-04 | 完成是否必須有正式文件 | 可人工豁免並記錄理由 | 09／06 |
| P-05 | 更正理由是否必填 | 先選填 | 04 |
| P-06 | 多重身分是否需生效時間 | v3 已採需要（`effective_from/to`） | 03 |
| P-07 | 預覽方式 | 由 08 實測；未出結論前 06 BLOCKED | 06／08 |
| P-08 | 113 函原件 | 未取得前維持 `UnverifiedTranscript` | 02／03 |

> 注意：P-06 在 v3 已由「先做目前身分＋歷程」提升為「需要生效時間」。這是因為 P1-01 明確要求「身分變動有實際時間或事件依據」。若不同意，請在核定時改回，票 03 再降級。

---

## 8. 對抗式自審（12 項）

| # | 風險 | 證據 | 影響 | 最小修正 | 狀態 |
|---|---|---|---|---|---|
| 1 | 規格互相矛盾 | v3 文件已交叉引用；F-03 以探針判定 | 若仍矛盾會誤導實作 | 以 `CONTRACT_VERIFICATION` 為單一契約來源 | 已處理 |
| 2 | SQLite NULL／授權繞過 | B3～B6 證明 naive 繞過；B8～B15 證明封閉版拒絕 | 未核准欄位可被寫入 | 使用 `NOT EXISTS`＋INSERT/UPDATE trigger | 設計已證；實作未做 |
| 3 | 來源版本冒充 Verified | C1 證明 CHECK 不足；C3～C7 證明事件契約 | 二手轉錄可能被當正本 | 驗證事件＋轉移＋凍結三重防線 | 設計已證；113 函未升級 |
| 4 | 回答更正後舊 AI 回覆誤用 | 契約已改 `input_digest`；尚無產品實作 | 舊結論覆蓋新資料 | 回覆接受前重算 digest；不符即丟棄 | 規格已修；待實作 |
| 5 | 問句／條陳未正確 STALE | A1～A3 證實現行問句不會 STALE；A5 分析會 | 舊問句被當現行 | 03 加 `source_revision`／`origin` 與來源 append 標記 | 缺口已定位；未實作 |
| 6 | 未經核定的業務規則 | P-03/P-04/P-05 均標 PENDING；09 非 READY | 擅自新增強制流程 | 未核定前不改 CaseStage | 已遵守 |
| 7 | 歷史案件／Word 無法讀取 | 契約要求 additive、舊欄保留、舊 `Brief` 一對一映射 | 升版後舊資料不可讀 | 01 遷移只加不減；回歸測試 | 規格已定；未實作 |
| 8 | 純文字複製設計過於複雜 | 05 已取消強制版本選取 | 使用者多一步 | 預設複製目前編輯器；歷史另開 | 已簡化 |
| 9 | HTML 預覽冒充 Word | 08 三層＋C/D 限制；06 明文禁止 | 使用者誤信版面 | 只有 L2 可稱 Word 預覽 | 已明文 |
| 10 | 降低 L0／G0／G1／B0／M0 | 回歸文件保留原定義；新增項標 NOT VERIFIED | 閘門失真 | 任何單票通過不得等於 Gate PASS | 已保留 |
| 11 | 不必要的新表／抽象／票 | 只新增驗證事件、依賴邊、詢問場次、角色時間、候選 09 | 過度設計 | 每表都對應一個驗收；09 不核定就不做 | 已控制 |
| 12 | 意外修改範圍外程式／文件 | Git 追蹤變更 0；只有 `.scratch`／`.audit` 未追蹤 | 汙染產品 | 未 commit、未改程式 | 已確認 |

**未宣稱全部解決**：第 2、3 項只證明「設計可拒絕」，不是產品已具備；第 4、5、7 項尚無產品實作；第 6 項仍待核定。

### 8.1 自審過程中發現並已修正的證據瑕疵

| 瑕疵 | 問題 | 修正 | 影響 |
|---|---|---|---|
| 探針 A3 期望值不一致 | 探針把「草稿問句」的 EXPECTED 寫成 `Draft`（描述現況），但票 07 的 F3-1 與規格要求是 `Stale`；同一份證據在文件裡被記成 FAIL、在 console 記成 PASS | 探針改為 `EXPECTED=Stale`、列入 KNOWN-GAP，重跑取得新雜湊 | 證據與文件一致；探針總結由 6/9 PASS 改為 5/9 PASS（A1、A2、A3、A8 為 KNOWN-GAP） |
| 票 08／09 標題格式 | `## Blocked by:** …` 造成 Markdown 標題錯置 | 改為 `**Blocked by:** …` | 只影響閱讀，不影響語意 |

> 這代表：**本輪的證據檔案本身也被當成受檢對象**，不是只檢查別人的文件。

---

## 9. 本輪變更檔案

新增（全部在 `.scratch/spec-delta-2026-11-12-v3/`）：

- `README.md`
- `REVISION_NOTES_v3.md`
- `SPEC_DELTA_v3.md`
- `TICKET_DELTA_MATRIX_v3.md`
- `REGRESSION_AND_GATE_IMPACT_v3.md`
- `LOCAL_STATE_AUDIT_v3.md`
- `CONTRACT_VERIFICATION.md`
- `TICKET_DAG.md`
- `ACCEPTANCE_EVIDENCE.md`
- `TEST_BASELINE_HEAD.txt`（自 v2 原樣複製）
- `issues/01-minimal-shared-contract.md`～`issues/09-case-stage-completion-event.md`

新增證據（`.audit/v3-probe-20261112/`）：

- `probe-console.txt`（A／B／C 三組探針）
- `test-run.txt`、`test-list.txt`
- `test-baseline-diff.txt`（0 diff）

未變更：v1、v2 全部檔案、產品程式、SQLite、既有票券、`.audit` 舊報告。

---

## 10. Git 前後狀態

| 時點 | HEAD | 分支 | 已追蹤變更 | 未追蹤 |
|---|---|---|---|---|
| 開始 | `25063b4` | `round1-agnes-provider` | 0 | v1、v2 |
| 結束 | `25063b4`（未變） | `round1-agnes-provider`（未變） | 0 | v1、v2、v3、`.audit/v3-probe-20261112/`、`.scratch/v3-probe/` |

未 commit、未建立／切換分支、未 reset／clean／rebase／merge、未遷移正式資料庫、未部署、未發布外部 Issue。
