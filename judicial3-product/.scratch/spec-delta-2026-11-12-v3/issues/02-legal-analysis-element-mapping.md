# 02: 法律分析元素級涵攝與法源版本

**What to build:** 把 `analysis.generate` 從「罪名＋理由字串」升級為結構化涵攝：每個候選罪名列出構成要件，逐項對應事實、支持證據、反向證據、狀態（`Satisfied / NotSatisfied / Unknown / Disputed`）、推論標記（`ConfirmedFact / AiInference / SourceMissing`），並綁定法源版本、驗證狀態與適用日。UI 必須分開「已確認事實」與「AI 推論」，並明示「非正式法律結論」。

**本票擁有資料結構**：`analysis_run`、`analysis_element`、`analysis_dispute`、`analysis_gap`。使用 01 的 `legal_source`、`legal_source_verification`、`ai_operation`。

**Blocked by:** 01

**Status:** blocked

## Demo Path

虛構黃金案例（僅有匯款紀錄）→ 人工按初始分析 → 畫面出現候選罪名、要件表（要件／對應事實／支持證據／反向證據／狀態）、法源版本與適用日（或 `SOURCE_MISSING`／`UNVERIFIED_TRANSCRIPT`／`RETRIEVED_UNREVIEWED`）、推論標記與「非正式法律結論」提示 → 新增來源修訂 → 舊分析 `STALE` → 重新分析產生新 run，舊 run 仍在 → 將法源由 `UnverifiedTranscript` 改為 `Verified` → 舊分析也應標 `STALE`（因輸入版本改變）。

## Acceptance Criteria

- [ ] 每個候選罪名的主構成要件都有 `ElementMapping`；缺漏時標 `Unknown`，不得空白。
- [ ] 僅匯款事實時，詐欺其餘要件不得自動視為成立。
- [ ] 支持與反向證據分欄；同一事實不得同時被當兩者而不標 `Disputed`。
- [ ] 矛盾證據並列保留。
- [ ] 法源顯示名稱、版本、適用日、取得日、SHA-256、`source_status`、驗證紀錄 ID。
- [ ] 二手轉錄顯示 `UNVERIFIED_TRANSCRIPT`；缺原件顯示 `SOURCE_MISSING`；有原件未核對顯示 `RETRIEVED_UNREVIEWED`；已核驗顯示 `VERIFIED`；失效顯示 `SUPERSEDED`。
- [ ] 不得把 `UNVERIFIED_TRANSCRIPT` 或 `SOURCE_MISSING` 顯示為已驗證。
- [ ] 舊函釋點次與 115 手冊點次各自保留原始標記。
- [ ] 每個要件列標 `ConfirmedFact / AiInference / SourceMissing`；推論不得樣式等同已確認事實。
- [ ] 畫面固定顯示「AI 分析僅供參考，非正式法律結論；須人工確認」。
- [ ] 來源 revision 變更 → 既有分析 `STALE`；重新分析產生新 run。
- [ ] 法源狀態或 SHA-256 變更 → 既有分析 `STALE`；不得默默沿用舊結論。
- [ ] 每次分析寫入 `ai_operation`，含 `source_revision`、`answer_state_digest`、`evidence_digest`、`legal_source_digest`、`input_digest` 與 `operation_id`。
- [ ] 回覆的 `input_digest` 與目前不符 → 丟棄，不寫入 `analysis_run`。
- [ ] 無 Key → `NOT_RUNNABLE`。
- [ ] 結構化輸出缺必要欄位 → 拒絕寫入。
- [ ] 既有 190 個測試 ID 全數保留且通過（附 ID diff）。

## Negative Tests

- [ ] 匯款事實單獨存在 → 不判定詐欺成立。
- [ ] 法源版本未知 → 不得標 `Verified`。
- [ ] 只有二手轉錄 → 不得顯示為已核驗。
- [ ] 兩份證據衝突 → `Disputed`，不得只剩一方。
- [ ] 113 函僅轉錄 → `UNVERIFIED_TRANSCRIPT`／`SOURCE_MISSING`。
- [ ] 來源修訂後未重分析 → UI 顯示 `STALE`。
- [ ] 法源狀態變更後未重分析 → UI 顯示 `STALE`。
- [ ] 模型回傳缺欄位或多餘欄位 → 契約失敗，無寫入。
- [ ] 較舊 `input_digest` 的回應 → 丟棄。
- [ ] 回答更正後舊分析仍被顯示為現行 → 失敗。

## Evidence Required

- 分析畫面截圖（要件表、推論標記、法源標示）。
- 分析 JSON 與 `analysis_*` 表對照。
- STALE 前後狀態與 revision／digest 數。
- 法源驗證狀態與驗證紀錄 ID 對照。
- 人類審查者依黃金案例評分表簽核（不得模型自評）。
- 測試 ID diff。

## Out of Scope

- 不產生正式法律結論、不自動選罪名。
- 不自動呼叫 AI。
- 不取得 113 函原件。
- 不改黃金案例或評分規則。
