# 契約驗證報告（CONTRACT_VERIFICATION）

- 基準：HEAD `25063b4`
- 證據目錄：`.audit/v3-probe-20261112/`
- 性質：設計層契約驗證；**不是產品已實作的證明**
- 隔離方式：A 組使用系統暫存資料夾的獨立檔案 DB；B／C 組使用 `Data Source=:memory:`；未碰正式案件資料庫

---

## 1. 法源 `Verified` 的提升規則

### 1.1 規則

`Verified` 不是一個可由 UI 直接打勾的狀態。提升必須同時滿足：

1. 目前狀態為 `RetrievedUnreviewed`（由轉移 trigger 保證）。
2. `legal_source_verification` 存在一筆：
   `source_id` 相同、`sha256` 相同、`source_version` 相同。
3. 該筆紀錄的 `verified_at`、`verified_by`、`verification_method`、`approval_ref`、`evidence_ref` 皆非空。
4. 提升後 `sha256`／`version`／`effective_date` 被凍結；要改必須先 `Superseded` 並重新核驗。

### 1.2 為什麼 CHECK 不夠

`CHECK(source_status IN (...))` 只檢查「字串是五個之一」。它不知道：

- 有沒有原件；
- `sha256` 是否對應原件；
- 誰核驗、何時核驗、依據哪個核定；
- 這個版本是否已被替代。

### 1.3 可重跑證據

來源：`.audit/v3-probe-20261112/probe-console.txt` §C

| 測項 | 操作 | EXPECTED | ACTUAL | 判定 |
|---|---|---|---|---|
| C1 | 只有 CHECK，把 `UnverifiedTranscript` 改 `Verified` | REJECT | ALLOW | **證明 CHECK 不足** |
| C3 | 加驗證事件 trigger，無驗證紀錄→`Verified` | REJECT | REJECT | PASS |
| C4 | 直接 INSERT `Verified` | REJECT | REJECT | PASS |
| C5 | 驗證紀錄 SHA 不符 | REJECT | REJECT | PASS |
| C6 | 相符驗證紀錄→`Verified` | ALLOW | ALLOW | PASS |
| C7 | `Verified` 後換 SHA | REJECT | REJECT | PASS |

### 1.4 113 函

113 年 10 月 11 日警署刑偵字第 1130013461 號函在本輪維持：

- `source_status = UnverifiedTranscript`
- `sha256 = NULL`
- `verified_at = NULL`
- `verified_by = NULL`

本輪沒有取得官方原件，因此**不得**升級、不得以轉錄內容計算 SHA 冒充正本。

### 1.5 限制

- 上述只證明「DB 契約會拒絕未授權提升」，不證明「已驗證的法源內容一定正確」。內容正確性仍需人工審查與 `approval_ref`。
- 產品 schema 尚未建立；此為 01 票的實作契約。

---

## 2. SQLite 未核准欄位與不存在欄位的拒寫

### 2.1 問題

naive 寫法：

```sql
WHEN (SELECT approved FROM template_field
      WHERE template_id = NEW.template_id
        AND version     = NEW.template_version
        AND field_id    = NEW.field_id) != 1
```

當查無資料，子查詢回傳 `NULL`；`NULL != 1` 的結果是 `NULL`；trigger 的 `WHEN` 只對 `TRUE` 生效，所以**放行**。

### 2.2 封閉式契約

```sql
WHEN NOT EXISTS (
  SELECT 1 FROM template_field
  WHERE template_id = NEW.template_id
    AND version     = NEW.template_version
    AND field_id    = NEW.field_id
    AND approved    = 1
)
```

- `NOT EXISTS` 在「查無資料」時為 `TRUE` → 觸發 `RAISE(ABORT)`。
- `field_id IS NULL` 時，等值比較不成立 → `NOT EXISTS` 為 `TRUE` → 拒絕。
- 同時套用 INSERT 與 UPDATE；另加 `template_field_value` 禁止 DELETE、`document_template` 原件不可 UPDATE／DELETE。

### 2.3 可重跑證據

來源：`probe-console.txt` §B

| 測項 | 情境 | naive | 封閉式 |
|---|---|---|---|
| B1／B7 | 存在且 `approved=1` | ALLOW | ALLOW |
| B2／B8 | 存在但 `approved=0` | REJECT | REJECT |
| B3／B9 | 欄位不存在 | **ALLOW（繞過）** | REJECT |
| B4／B10 | `template_id` 不符 | **ALLOW（繞過）** | REJECT |
| B5／B11 | `field_id IS NULL` | **ALLOW（繞過）** | REJECT |
| B6／B12 | 舊版本映射 | **ALLOW（繞過）** | REJECT |
| B13 | 撤銷核准後新填 | — | REJECT |
| B14／B15 | UPDATE 成未核准／不存在欄位 | — | REJECT |

### 2.4 八類驗收對照

| # | 要求 | 對應測項 | 結果 |
|---|---|---|---|
| 1 | 存在且 `approved=true` → 允許 | B7 | ALLOW |
| 2 | 存在但 `approved=false` → 拒絕 | B8 | REJECT |
| 3 | 欄位不存在 → 拒絕 | B9 | REJECT |
| 4 | `template_id` 不符 → 拒絕 | B10 | REJECT |
| 5 | 撤銷核准後新填 → 拒絕 | B13 | REJECT |
| 6 | `field_id IS NULL` → 拒絕 | B11 | REJECT |
| 7 | 舊版本映射 → 拒絕 | B12 | REJECT |
| 8 | 繞過 app 直接改受保護內容 → 拒絕 | B14／B15 | REJECT |

### 2.5 限制

- 這是設計層 spike；產品尚未建表。
- 若未來改成「不持久化欄位值」，必須刪除 DB 驗收項並改 app 層測試；不得兩者都寫卻都不做。

---

## 3. 回答修訂與 AI 輸入版本

### 3.1 為什麼 `sourceRevision` 不足

`sourceRevision` 只描述「案件來源文字」的版本。以下變更不會改 `sourceRevision`，但會改變 AI 的實際輸入：

- 承辦人更正某一題回答；
- 補上或修改證據引用；
- 法源由 `UnverifiedTranscript` 變成 `Verified`；
- 規則版本或模型版本改變。

### 3.2 契約

`ai_operation` 記錄：

| 欄位 | 內容 |
|---|---|
| `source_revision` | 案件來源版本 |
| `answer_state_digest` | 實際納入的問句＋原始回答＋更正鏈 |
| `evidence_digest` | 來源引用／事實／證據版本 |
| `legal_source_digest` | 法源 `id/version/sha256/status` |
| `input_snapshot` | 可重算 digest 的正規化 JSON |
| `input_digest` | 上列＋`rule_version`＋`model_version`＋prompt 版本 |
| `accepted_artifact_kind/id` | 只有 digest 相符才寫入 |

接受流程：

```
回覆返回
  → 以目前資料重算 input_digest
  → 相符？
      是：寫入 artifact，記錄 operation_id
      否：標 Superseded / INPUT_CHANGED，不寫入
```

### 3.3 六個驗收情境

見 `issues/04-answer-correction-and-ai-guard.md` 的「六個必要驗收情境」。

### 3.4 與既有契約的關係

- 不新建版本管理框架；`input_digest` 是計算識別。
- 沿用既有 append-only 回答與新增的 `answer_correction`。
- 沿用既有 `source_revision`，但不再是唯一判斷。
- 沿用既有 `ai_operation`，只加欄位。

### 3.5 限制

- 產品尚未實作 digest 計算；本輪只定契約與驗收。
- digest 的正規化規則必須固定（排序、編碼、換行、null 表示），否則重算不穩；實作時需加 golden test。

---

## 4. `artifact_dependency` 的實際追溯設計

### 4.1 問題

只建表不等于有依賴。若產出時不寫邊，更正時查不到閉包，STALE 就不會發生。

### 4.2 契約

1. **產出時寫邊**：
   - 分析依賴：回答、事實、來源、法源。
   - 問句依賴：事實、要件缺口、受理項目、來源。
   - 條陳依賴：分析、問句、回答。
   - 未定稿文書依賴：條陳、回答、證據。
2. **更正時遞迴**：
   以 `WITH RECURSIVE` 從 `answer_correction.answer_id` 找所有下游 `dependent_id`。
3. **標記**：
   - `analysis_draft`／`question`／`brief`／未定稿 render → `Stale`。
   - 已定稿文件 → 不改內容，只加提示。
4. **回讀驗證**：
   - 依賴邊筆數 > 0；
   - 受影響 ID 清單非空；
   - 每個受影響項的狀態確為 `Stale`（或已定稿提示）；
   - 可由 `correction_id` 反查完整鏈。

### 4.3 驗收證據

- 依賴邊匯出（source_kind/id → dependent_kind/id）。
- 更正前後狀態對照。
- 遞迴查詢結果。
- 空邊或空清單不得算通過。

### 4.4 限制

- 本輪未實作；只定契約。
- 既有 `analysis_draft`／`brief` 的 STALE 由來源修訂觸發；回答更正需要新的邊與查詢，不能只靠現有 `AppendSource`。

---

## 5. 程序身分與詢問時間

### 5.1 契約

`participant_role_assignment`：

- 一人多筆，允许同時多角色。
- `effective_from` 必填、`effective_to` 可空。
- `basis_kind`＋`basis_ref` 說明「為什麼在那個時間點是那個身分」。
- `sequence`＋`recorded_at` 保留歷程。

`inquiry_session`：

- 綁 `participant_id`、`role_assignment_id`、`procedure_kind`、起訖時間。
- 權利告知只能人工記錄（`notice_recorded_by` 非空）。
- `question`／`answer` 透過 `inquiry_session_id` 保留「當時身分與場次」。

### 5.2 虛構情境

同一人甲：

1. 2026-03-01 以證人身分接受詢問（S1，role = Witness，basis = 員警通知）。
2. 2026-04-01 因新事證成為犯罪嫌疑人（role = Suspect，basis = Event，`basis_ref` = 新事證來源）。
3. 2026-04-02 以嫌疑人身分接受詢問（S2，role = Suspect）。

必須保留：

- S1 的證人角色、權利告知、問答。
- S2 的嫌疑人角色、權利告知、問答。
- 不以 S2 覆蓋 S1。
- 不以 AI 生成權利告知或回答。

### 5.3 限制

- 不建完整身分管理子系統；只補詢問所需欄位。
- `effective_to` 的空白代表「目前仍有效」；查詢時以 `effective_from <= t AND (effective_to IS NULL OR effective_to > t)`。

---

## 6. CaseStage 與文書輸出的關係

### 6.1 契約

| 動作 | 是否推進階段 | 說明 |
|---|---|---|
| 編輯條陳 | 否 | 只改條陳內容 |
| 存草稿 | 否 | 只改條陳狀態 |
| 確認條陳 | 否 | 不等于送出 |
| 複製條陳 | 否 | 只寫剪貼簿 |
| 匯出 Word | 否 | 只產生檔案／版本 |
| 取消 Word | 否 | 不得使後續階段卡住 |
| 登記移送書 | 否（除非另有完成事件） | 只是文件登記 |
| 按下「完成受理／破獲／移送」 | 是（核定後） | 寫 `case_stage_event` |

### 6.2 完成條件

需 P-03／P-04 核定。v3 建議：

- 受理：受理條陳確認＋受理文件確認（或豁免）＋人工完成事件。
- 破獲：破獲條陳確認＋破獲文件確認（或豁免）＋罪名／涉嫌人人工確認＋人工完成事件。
- 移送：移送書登記＋人工確認＋人工完成事件。

### 6.3 未核定時

- 維持檔名推導唯讀相容。
- 不新增強制文書、不新增豁免程序。
- 不以複製、剪貼簿、檔案存在推定完成。
- 候選票 09 不得標 READY。

### 6.4 限制

- 本輪未實作 `case_stage_event`。
- 若 P-03 決定不新增事件，09 關閉；規格不得留下「要求但無票」的缺口。

---

## 7. 契約驗證總結

| 契約 | 設計已定 | 隔離證據 | 產品實作 | 尚缺 |
|---|---|---|---|---|
| 法源 Verified | 是 | C1、C3～C7 | 否 | 01 實作、113 原件 |
| 欄位授權 | 是 | B1～B15 | 否 | 06 實作、實際範本 |
| AI 輸入版本 | 是 | 無（需產品實作） | 否 | digest golden test、真實 Gemini |
| 依賴連鎖 | 是 | 無（需產品實作） | 否 | 邊寫入與遞迴查詢測試 |
| 身分與場次 | 是 | 無（需產品實作） | 否 | 03 實作、虛構 E2E |
| CaseStage | 是（建議） | 無 | 否 | P-03／P-04 核定 |
