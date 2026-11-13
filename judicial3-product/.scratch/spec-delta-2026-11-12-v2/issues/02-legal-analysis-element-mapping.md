# 02: 法律分析元素級涵攝與法源版本

**What to build:** 把 `analysis.generate` 從「罪名＋理由字串」升級為結構化涵攝：每個候選罪名列出構成要件，逐項對應事實、支持證據、反向證據、狀態（`Satisfied / NotSatisfied / Unknown / Disputed`）、推論標記（`ConfirmedFact / AiInference / SourceMissing`），並綁定法源版本與適用日。UI 必須分開「已確認事實」與「AI 推論」，並明示「非正式法律結論」。來源修訂後，受影響分析轉 `STALE`。

**本票擁有資料結構**：`analysis_run`、`analysis_element`、`analysis_dispute`、`analysis_gap`。使用 01 的 `legal_source` 與 `ai_operation`。

**Blocked by:** 01

**Status:** blocked

## Demo Path

虛構黃金案例（僅有匯款紀錄）→ 人工按初始分析 → 畫面出現候選罪名、要件表（要件／對應事實／支持證據／反向證據／狀態）、法源版本與適用日（或 `SOURCE_MISSING`／`UNVERIFIED_TRANSCRIPT`）、推論標記與「非正式法律結論」提示 → 新增來源修訂 → 舊分析 `STALE` → 重新分析產生新 run，舊 run 仍在。

## Acceptance Criteria

- [ ] 每個候選罪名的主構成要件都有 `ElementMapping`；缺漏時標 `Unknown`，不得空白。
- [ ] 僅匯款事實時，詐欺其餘要件不得自動視為成立。
- [ ] 支持與反向證據分欄；同一事實不得同時被當兩者而不標 `Disputed`。
- [ ] 矛盾證據並列保留。
- [ ] 法源顯示名稱、版本、適用日、取得日、SHA-256、`source_status`。
- [ ] 二手轉錄顯示 `UNVERIFIED_TRANSCRIPT`；缺原件顯示 `SOURCE_MISSING`；不得顯示為已驗證。
- [ ] 舊函釋點次與 115 手冊點次各自保留原始標記。
- [ ] 每個要件列標 `ConfirmedFact / AiInference / SourceMissing`；推論不得樣式等同已確認事實。
- [ ] 畫面固定顯示「AI 分析僅供參考，非正式法律結論；須人工確認」。
- [ ] 來源 revision 變更 → 既有分析 `STALE`；重新分析產生新 run。
- [ ] 請求／回應綁 `caseId`、`sourceRevision`、`operationId`、`ruleVersion`、`modelVersion`（寫入 01 的 `ai_operation`）。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 結構化輸出缺必要欄位 → 拒絕寫入。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 匯款事實單獨存在 → 不判定詐欺成立。
- [ ] 法源版本未知 → 不得標 `Verified`。
- [ ] 兩份證據衝突 → `Disputed`，不得只剩一方。
- [ ] 113 函僅轉錄 → `UNVERIFIED_TRANSCRIPT`／`SOURCE_MISSING`。
- [ ] 來源修訂後未重分析 → UI 顯示 `STALE`。
- [ ] 模型回傳缺欄位或多餘欄位 → 契約失敗，無寫入。
- [ ] 較舊 `sourceRevision` 的回應 → 丟棄。

## Evidence Required

- 分析畫面截圖（要件表、推論標記、法源標示）。
- 分析 JSON 與 `analysis_*` 表對照。
- STALE 前後狀態與 revision 數。
- 人類審查者依黃金案例評分表簽核（不得模型自評）。
- 測試 ID diff。

## Out of Scope

- 不產生正式法律結論、不自動選罪名。
- 不自動呼叫 AI。
- 不取得 113 函原件。
