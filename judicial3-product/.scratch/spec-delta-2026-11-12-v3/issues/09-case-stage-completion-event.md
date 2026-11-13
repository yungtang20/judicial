# 09（候選）：案件階段完成事件與文書關係

> **狀態：`PENDING_DECISION`（候選票）。P-03／P-04 未核定前，不得實作、不得標 READY、不得標完成。**
> 本票不是本次增量功能的必要條件；它的存在是為了避免「規格有要求、但所有票都排除」的責任缺口。若 P-03 決定維持現行檔名推導，本票直接關閉為 no-op。

**What to build（僅在核定後）：** 以 append-only 的 `case_stage_event` 表達受理／破獲／移送的完成、撤回與豁免，讓階段推進有可核對的業務依據，而不是靠檔名、剪貼簿或檔案存在。

## 背景與現況

- 現行階段由檔名關鍵字推導（`Program.cs:303-306`），只能當相容顯示，不能當法定程序完成證明。
- 複製條陳、確認條陳、匯出 Word 都可能被誤認為「已送出」；目前沒有事件紀錄可區分。
- 取消條陳 Word 可能讓後續流程卡住；目前沒有撤回／豁免紀錄。

## 核定後要建的最小契約

`case_stage_event`（append-only）：

| 欄位 | 說明 |
|---|---|
| `event_id` | PK |
| `case_id` | 案件 |
| `stage` | `Reception`／`Closure`／`Transfer` |
| `event_kind` | `Completed`／`Reopened`／`ExemptionGranted`／`Reverted` |
| `occurred_at` | 實際時間 |
| `recorded_at` | 寫入時間 |
| `actor` | 操作人 |
| `basis_kind` | `BriefConfirmed`／`DocumentConfirmed`／`ManualConfirmation`／`ManualExemption` |
| `basis_ref` | 對應的 brief revision／document version／人工確認 ID |
| `reason` | 完成、撤回或豁免理由 |
| `evidence_ref` | 佐證（檔案 SHA-256／文件版本 ID／簽核） |
| `document_version_id` | nullable；若有正式文件 |
| `exemption_reason` | nullable；僅 `ExemptionGranted` 使用 |

規則：

1. `Completed` 必須有至少一個可核對的 `basis_kind`＋`basis_ref`；不得空白。
2. `ExemptionGranted` 必須有 `exemption_reason` 非空與 `actor`。
3. `Reverted` 必須指向先前的 `Completed` 事件。
4. 事件只追加；不得 UPDATE／DELETE。
5. 同一 stage 同時只能有一個有效 `Completed`（以最新事件判定）。
6. **複製條陳不是事件**；確認條陳也不是 `Transfer Completed`。
7. 取消條陳 Word 不得阻止後續 stage；可用 `ExemptionGranted` 或 `Reverted` 記錄，不得靜默卡住。

## 建議完成條件（需 P-04 核定）

| 階段 | 完成條件 |
|---|---|
| 受理完成 | 受理條陳已人工確認 ＋ 受理文件已確認（或 `ExemptionGranted` 並記錄理由）＋ 人工「完成受理」事件 |
| 破獲完成 | 破獲條陳已人工確認 ＋ 破獲文件已確認（或豁免）＋ 罪名／涉嫌人已人工確認 ＋ 人工「完成破獲」事件 |
| 移送完成 | 移送書已登記 ＋ 人工確認 ＋ 人工「完成移送」事件 |

> 以上是**建議**，不是已核定規格。P-04 可選擇「條陳即可」或「可人工豁免」；票 09 依核定結果調整，不得先寫死。

**Blocked by:** P-03（是否新增 `case_stage_event`）、P-04（完成是否必須有正式文件）

**Status:** pending-decision

## Demo Path（核定後）

開案 → 完成受理條陳並確認 → 記錄受理文件版本 → 按「完成受理」→ `case_stage_event` 寫入 `Reception/Completed` →
系統重開後仍顯示受理完成 → 複製受理條陳（不產生事件）→ 階段不變 →
取消破獲 Word → 以 `ExemptionGranted` 記錄理由 → 仍可完成破獲 →
移送書登記＋人工確認 → 完成移送 → 事件鏈完整可追溯。

## Acceptance Criteria（核定後才適用）

- [ ] 複製條陳不寫入 `case_stage_event`，不推進階段。
- [ ] 確認條陳不自動等於送出或完成。
- [ ] 每個 `Completed` 事件都有非空 `basis_kind`、`basis_ref`、`actor`、`occurred_at`。
- [ ] `ExemptionGranted` 有非空 `exemption_reason`。
- [ ] 取消條陳 Word 後，後續階段仍可完成（透過豁免或撤回事件）。
- [ ] 檔名、剪貼簿、檔案存在與否不得單獨成為完成依據。
- [ ] 事件只追加；UPDATE／DELETE 被拒。
- [ ] 同一 stage 的有效完成狀態可從事件鏈重建。
- [ ] 舊案件在沒有事件時，維持檔名推導唯讀顯示，不自動補事件。
- [ ] 若 P-03 決定不新增事件，本票關閉且不改任何行為。

## Negative Tests

- [ ] 只複製條陳 → 階段推進 → 失敗。
- [ ] 只確認條陳 → 標「已送出」→ 失敗。
- [ ] `Completed` 缺 `basis_ref` → 拒絕。
- [ ] `ExemptionGranted` 缺理由 → 拒絕。
- [ ] 直接 UPDATE／DELETE 事件 → 拒絕。
- [ ] 以檔名存在推定完成 → 失敗。
- [ ] 取消 Word 後永久無法完成 → 失敗。
- [ ] 為通過測試而自動補歷史事件 → 失敗。

## Evidence Required

- 事件鏈與每個 `basis_ref` 對照。
- 複製／確認／取消 Word 的操作紀錄與階段狀態。
- 豁免理由與操作人。
- 舊案件唯讀顯示對照。
- 測試 ID diff。

## Out of Scope

- 不在 P-03／P-04 核定前改任何階段行為。
- 不建立完整流程引擎。
- 不自動判定法律程序完成。
- 不刪除或改寫既有檔名推導。
- 不變更 05 的條陳複製語意（複製永遠不等于送出）。
