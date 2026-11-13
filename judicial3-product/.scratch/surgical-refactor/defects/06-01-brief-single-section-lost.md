# 缺陷 06-01：單一 section 條陳讀回為空（`ListBriefs` 丟掉第一列）

**類別**：讀取路徑資料遺失（consumer-visible）
**嚴重度**：高（UI 看不到已確認條陳；`document.export` 產出空 DOCX，R-10／R-11 失效）
**狀態**：**FIXED**（票 06，2026-11-11；主線授權）
**發現方式**：票 06 Phase 3 退出 E2E（真實 UI 全鏈路）——「保存條陳」後 UI 的已確認條陳為空，但資料庫有內容

## 位置（修復前）

`src/Judicial3.Storage/BriefStore.cs` `ListBriefs`

```csharp
var existing = result.FindIndex(b => b.Id == briefId);
if (existing < 0)
{
    result.Add(new Brief(briefId, id, ..., [], ..., reader.GetInt64(2)));
    continue;                        // ← 同一列的 brief_section 永遠不會被累積
}
if (reader.IsDBNull(4)) continue;
int position = reader.GetInt32(4);
...
if (found < 0) sections.AddRange(section);   // section.Sources 亦固定為空
```

查詢是 `brief LEFT JOIN brief_section LEFT JOIN brief_section_source`；單一 section 的條陳只有一列，而該列在第一個分支就被 `continue` 丟掉 → `Sections` 永遠是空集合。

## 重現（虛構資料，票 06 E2E 實測）

1. UI 建案 → 保存案情 → 於「受理條陳預覽」編輯文字 → 按「保存條陳（建立新版本）」。
2. 資料庫確實寫入：

```
SELECT state, slot, source_revision FROM brief
→ Confirmed | Acceptance | 1
SELECT length(content), instr(content,'E2E 虛構修改') FROM brief_section
→ 293 | 276        -- 內文與本次編輯都在
```

3. UI 讀不到（同一個資料庫、同一次啟動）：

```
document.getElementById('brief-output').textContent.length     → 0
document.getElementById('brief-preview').textContent.length    → 0
document.getElementById('brief-output-meta').textContent       → 「條陳版本 undefined｜狀態：已確認｜槽位：Acceptance」
```

（證據保存於 `.audit/phase3-exit-e2e-20261111/artifacts-prefix-defect/`：修復前資料庫複本＋查詢輸出。）

## 影響

- 承辦人「已確認條陳」畫面永遠空白；編輯後預覽在重新載入時被清空（`renderBriefPreview` 取已確認條陳的内文）。
- `document.export`（`Program.ExportBrief`）以同一條 `ListBriefs` 取 `brief.Sections` 寫 Word：`foreach (brief.Sections…)` 為空 → 匯出的 `.docx` 內文為空，但 `document_version` 仍登記版本與 SHA-256（文件內容與追溯紀錄不一致）。此為修復前依程式碼推導（SOURCE 級，未觀察到空 DOCX 成品）。
- 多 section 條陳（第一列之後的列）不受影響，因此既有測試與人工試用都可能漏掉。

## 修復

`ListBriefs`：`existing < 0` 分支不再 `continue`，改為 `existing = result.Count - 1;` 後與後續列走同一條累積路徑；並新增 `ReadSectionSources(reader)` 讓第一列（含 `brief_section_source`）的來源引用一併帶回。

```csharp
if (existing < 0)
{
    result.Add(new Brief(...));
    existing = result.Count - 1;
}
if (reader.IsDBNull(4)) continue;
...
if (found < 0) sections.Add(new BriefSection(position, reader.GetString(5), reader.GetString(6), ReadSectionSources(reader)));
else if (!reader.IsDBNull(7)) sections[found] = sections[found] with { Sources = [.. sections[found].Sources, .. ReadSectionSources(reader)] };
```

附帶修正（同一畫面的顯示欄位）：`src/Judicial3.Desktop/ui/app.js` `renderBriefOutput()` 讀 `latest.revision`（`brief.list` DTO 無此欄位）→ 改 `latest.sourceRevision`。

## 驗證

- 回歸測試：`tests/Judicial3.Storage.Tests/BriefStoreTests.cs`
  - `SingleSectionBriefIsReadBackWithContentAndSources`（單一 section：內文＋來源引用皆需讀回）
  - `MultiSectionBriefIsReadBackWithAllSections`（多 section 既有路徑未被破壞）
  - 執行：`dotnet test tests/Judicial3.Storage.Tests --filter FullyQualifiedName~BriefStoreTests` → 6/6 通過
- E2E：`.audit/phase3-exit-e2e-20261111/evidence-ai-unavailable.json`（`edit-and-save-brief`：`brief-output.length=288`、`meta=條陳版本 1｜狀態：已確認｜槽位：Acceptance`；`document_version` sha256 `45846e74…` 與磁碟 `.docx` 及 DOCX 內文三方一致）。報告：`.audit/phase3-exit-e2e-20261111/REPORT.md`。
