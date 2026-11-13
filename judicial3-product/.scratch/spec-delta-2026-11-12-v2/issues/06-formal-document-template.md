# 06: 正式公文書模板匯入、欄位對應、檢核與 DOCX 下載

**What to build:** 與條陳分離的正式公文書管線：`匯入模板 → 選模板 → 對欄位 → 填值 → 預覽 → 修正 → 檢核 → 確認 → 下載 DOCX`。**預覽方式必須先由 08 判定**；在 08 給出「可忠實預覽」或使用者明確接受限制前，本票不得標完成。

**本票擁有資料結構**：`document_template`、`template_field`、`template_field_value`、`document_render`。

**Blocked by:** 01（遷移基礎）、08（預覽可行性結論；若結論為「無忠實預覽」且使用者未接受限制，本票維持 `BLOCKED`）

**Status:** blocked

## Demo Path

匯入虛構公文模板（固定標題、一處可填欄位、固定寬度表格）→ 記錄 SHA-256 → 對應「案號／姓名」並設 approved → 填值 → 以 08 核定的預覽方式預覽 → 修改 → 重新預覽 → 檢核（固定文字、結構、字型、表格寬度）→ 確認 → 下載 DOCX → Open XML SDK 讀回比對：固定文字不變、表格寬度不變、只有核准欄位改變。

## Acceptance Criteria

- [ ] 模板原件位元組不變；SHA-256 可比對。
- [ ] 同 SHA-256 重複匯入不產生重複模板。
- [ ] 模板登錄含版本、來源、適用範圍、SHA-256、匯入時間、狀態。
- [ ] 只有 `approved = true` 的欄位可填；UI 唯讀。
- [ ] 欄位值儲存於 `template_field_value`；資料層以 trigger 拒絕對 `approved = 0` 的欄位寫值（見下）。
- [ ] 未對應欄位顯示「待人工確認設定」，不得自動猜測。
- [ ] `AiInference`／`Unknown` 資料不得填入；至少需人工確認。
- [ ] 每次修改後必須重新預覽；未重新預覽不得確認。
- [ ] 檢核項目：固定文字、段落結構、樣式 ID、字型、表格 `gridCol` 寬度；任一不符 → `Failed`。
- [ ] 檢核失敗不得產生 `Confirmed` 版本。
- [ ] 預覽方式必須是 08 核定的方式；**不得**以結構化 HTML 冒充 Word 排版。
- [ ] 下載 DOCX 與已確認預覽使用同一 `data_version`；`document_render` 記錄輸出 SHA-256。
- [ ] 拒絕 `.docm`／巨集、外部連結、內嵌物件、數位簽章、不支援格式。
- [ ] 不得由 AI 重新排版。
- [ ] 既有 `document.export` 與 `document.register_transfer` 仍可用。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

### 資料層拒寫的實作契約（修正 v1 的不可實作條文）

v1 只寫「`approved=false` 時 DB 拒寫」，但沒有欄位值儲存，無法驗證。v2 明訂：

- 值存放於 `template_field_value(template_id, field_key, value, render_id)`。
- 以 `BEFORE INSERT`／`BEFORE UPDATE` trigger 檢查：
  `SELECT approved FROM template_field WHERE template_id = NEW.template_id AND field_key = NEW.field_key;`
  若 `approved != 1` → `RAISE(ABORT, 'FIELD_NOT_APPROVED')`。
- 若團隊決定不持久化欄位值（僅 render 時組裝），則**刪除**此 DB 驗收項，改以應用層測試證明；不得兩者都寫卻都不做。

## Negative Tests

- [ ] 修改模板原件 → SHA-256 不符 → 拒絕。
- [ ] 對 `approved=0` 欄位寫值 → trigger 拒絕（或 app 層拒絕，依實作選擇）。
- [ ] 固定文字被改 → `Failed`。
- [ ] 表格寬度被改 → `Failed`。
- [ ] 未重新預覽就確認 → 被拒。
- [ ] 檢核失敗仍下載 → 被拒或標 `Failed`。
- [ ] AI 推論未確認就填入 → 被拒。
- [ ] 崩潰／磁碟滿／重試 → 不產生錯誤版本。
- [ ] 含巨集／外鏈模板 → 匯入被拒。
- [ ] 以 HTML 預覽標成「Word 預覽」→ 失敗（流程禁止）。

## Evidence Required

- 模板 SHA-256 前後對照。
- 欄位對應表（approved／protected）。
- 檢核明細。
- 下載 DOCX 讀回比對。
- `data_version` 與預覽／下載一致性。
- 08 的預覽可行性結論引用。
- 測試 ID diff。

## Out of Scope

- 不保證像素級外觀；由 08 判定。
- 不自動產生公文內容、不串接電子公文。
- 不支援 `.docm` 或含簽章模板。
- 不在本票決定案件完成條件（P-03／P-04）。
