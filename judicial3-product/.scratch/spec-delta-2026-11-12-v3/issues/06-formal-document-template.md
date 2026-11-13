# 06: 正式公文書模板匯入、封閉式欄位授權、檢核與 DOCX 下載

**What to build:** 與條陳分離的正式公文書管線：`匯入模板 → 選模板 → 對欄位 → 填值 → 預覽 → 修正 → 檢核 → 確認 → 下載 DOCX`。

**預覽方式必須先由 08 判定**；在 08 給出 A（Word 渲染）或 B（LibreOffice）之前，本票不得標完成。08 若為 C（僅結構檢查）或 D（無可行方案），本票維持 `BLOCKED`，除非使用者明確接受限制並改寫需求。

**本票擁有資料結構**：`document_template`、`template_field`、`template_field_value`、`document_render`。

**Blocked by:** 01（遷移基礎）、08（預覽可行性結論）

**Status:** blocked

## Demo Path

匯入虛構公文模板（固定標題、一處可填欄位、固定寬度表格）→ 記錄 SHA-256 →
對應「案號／姓名」並設 `approved = true` → 填值 → 以 08 核定的方式預覽 →
修改 → 重新預覽 → 檢核（固定文字、結構、字型、表格寬度）→ 確認 → 下載 DOCX →
Open XML SDK 讀回比對：固定文字不變、表格寬度不變、只有核准欄位改變。
另跑八類拒寫反例（見下）。

## 封閉式欄位授權（必要契約）

**不得使用** `approved != 1` 作為唯一判斷：當 `template_field` 查無資料時，子查詢回傳 NULL，`NULL != 1` 的結果是 NULL，`WHEN NULL` 不觸發，形成繞過。

必須使用：

```sql
CREATE TRIGGER template_field_value_insert_guard
BEFORE INSERT ON template_field_value
WHEN NOT EXISTS (
    SELECT 1 FROM template_field
    WHERE template_id = NEW.template_id
      AND version     = NEW.template_version
      AND field_id    = NEW.field_id
      AND approved    = 1
)
BEGIN
    SELECT RAISE(ABORT, 'FIELD_NOT_AUTHORIZED');
END;

CREATE TRIGGER template_field_value_update_guard
BEFORE UPDATE ON template_field_value
WHEN NOT EXISTS (
    SELECT 1 FROM template_field
    WHERE template_id = NEW.template_id
      AND version     = NEW.template_version
      AND field_id    = NEW.field_id
      AND approved    = 1
)
BEGIN
    SELECT RAISE(ABORT, 'FIELD_NOT_AUTHORIZED');
END;
```

另加：

- `template_field_value` 禁止 DELETE（保留填寫歷史）。
- `document_template` 原件列禁止 UPDATE／DELETE（保護 SHA-256；換版只能新增）。
- `template_field.approved` 可撤銷，但撤銷後所有新填／改寫都被上述 trigger 拒絕；既有值保留，需重新核准或重產。
- 應用層必須先驗證再寫入；DB trigger 是最後防線，不是唯一防線。

### 八類必要反例

| # | 情境 | 預期 |
|---|---|---|
| 1 | 欄位存在且 `approved = true` | 允許 |
| 2 | 欄位存在但 `approved = false` | 拒絕 |
| 3 | 欄位不存在 | 拒絕 |
| 4 | `template_id` 不符 | 拒絕 |
| 5 | 欄位被撤銷核准後新填 | 拒絕 |
| 6 | `field_id IS NULL` | 拒絕 |
| 7 | 使用舊範本版本的欄位映射 | 拒絕（版本必須完全相符） |
| 8 | 繞過 Application 直接改受保護內容 | 拒絕（trigger／immutable template） |

> 第 8 類的「受保護內容」指模板原件與未授權欄位值；不是指已核准欄位的正常填值。

## 預覽三層（與 08 對齊）

| 層 | 名稱 | 本票可承諾 |
|---|---|---|
| L1 | 結構化內容預覽 | 文字、段落順序、表格欄位、固定文字 |
| L2 | Word 版面預覽 | 分頁、頁首頁尾、字型、行距、表格寬度 |
| L3 | 最終 DOCX | 下載後 Word 開檔結果 |

- 只有 L2 可標「Word 預覽」。
- L1 只能標「結構檢查」。
- 下載（L3）與已確認預覽必須使用同一 `data_version`；`document_render` 記錄輸出 SHA-256。

## Acceptance Criteria

- [ ] 模板原件位元組不變；SHA-256 可比對；原件列不可 UPDATE／DELETE。
- [ ] 同 SHA-256 重複匯入不產生重複模板。
- [ ] 模板登錄含版本、來源、適用範圍、SHA-256、匯入時間、狀態。
- [ ] 只有「存在、屬於此 template、版本正確、`approved = 1`」的欄位可填；UI 唯讀。
- [ ] 欄位值儲存於 `template_field_value`；INSERT／UPDATE 皆由封閉式 trigger 保護。
- [ ] 八類反例全部符合預期（見上表）。
- [ ] 未對應欄位顯示「待人工確認設定」，不得自動猜測。
- [ ] `AiInference`／`Unknown` 資料不得填入；至少需人工確認。
- [ ] 每次修改後必須重新預覽；未重新預覽不得確認。
- [ ] 檢核項目：固定文字、段落結構、樣式 ID、字型、表格 `gridCol` 寬度；任一不符 → `Failed`。
- [ ] 檢核失敗不得產生 `Confirmed` 版本。
- [ ] 預覽方式必須是 08 核定的方式；不得以 L1 冒充 L2。
- [ ] 下載 DOCX 與已確認預覽使用同一 `data_version`；`document_render` 記錄輸出 SHA-256。
- [ ] 拒絕 `.docm`／巨集、外部連結、內嵌物件、數位簽章、不支援格式。
- [ ] 不得由 AI 重新排版。
- [ ] 既有 `document.export` 與 `document.register_transfer` 仍可用。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 修改模板原件 → SHA-256 不符 → 拒絕；直接 UPDATE 原件列 → trigger 拒絕。
- [ ] `approved = 0` 欄位寫值 → 拒絕。
- [ ] 不存在欄位寫值 → 拒絕（不得因 NULL 子查詢而放行）。
- [ ] `template_id` 不符 → 拒絕。
- [ ] 撤銷核准後新填 → 拒絕。
- [ ] `field_id IS NULL` → 拒絕。
- [ ] 舊版本欄位映射 → 拒絕。
- [ ] 直接 UPDATE `template_field_value` 成未授權欄位 → 拒絕。
- [ ] 固定文字被改 → `Failed`。
- [ ] 表格寬度被改 → `Failed`。
- [ ] 未重新預覽就確認 → 被拒。
- [ ] 檢核失敗仍下載 → 被拒或標 `Failed`。
- [ ] AI 推論未確認就填入 → 被拒。
- [ ] 崩潰／磁碟滿／重試 → 不產生錯誤版本。
- [ ] 含巨集／外鏈模板 → 匯入被拒。
- [ ] 以 L1 結構檢查標成「Word 預覽」→ 失敗。

## Evidence Required

- 模板 SHA-256 前後對照。
- 欄位對應表（`approved`／`protected`／version）。
- 八類反例的 SQL 與錯誤訊息（可用記憶體或獨立測試 DB）。
- 檢核明細。
- 下載 DOCX 讀回比對。
- `data_version` 與預覽／下載一致性。
- 08 的預覽可行性結論引用。
- 測試 ID diff。

## Out of Scope

- 不保證像素級外觀；由 08 判定。
- 不自動產生公文內容、不串接電子公文。
- 不支援 `.docm` 或含簽章模板。
- 不在本票決定案件完成條件（P-03／P-04）；階段責任見 09（候選）。
- 不以 L1 結構檢查代替 L2 Word 版面預覽。
