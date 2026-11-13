# 02: 法律分析元素級涵攝與法源版本

**What to build:** 把 `analysis.generate` 的輸出從「罪名＋理由字串」升級為結構化涵攝：每個候選罪名列出構成要件，逐項對應事實、支持證據、反向證據、狀態（`Satisfied / NotSatisfied / Unknown / Disputed`）、推論標記（`ConfirmedFact / AiInference / SourceMissing`），並綁定法源版本與適用日。UI 必須以可辨識方式分開「已確認事實」與「AI 推論」，且明示「本分析非正式法律結論」。來源修訂後，受影響分析轉 `STALE` 並提示重新檢查影響。

**Blocked by:** 01（`analysis_run`／`analysis_element`／`legal_source` 必須先存在）

**Status:** ready-for-agent

## Demo Path

虛構黃金案例（例如「僅有匯款紀錄」）→ 人工按下初始分析 → 畫面出現：
- 候選罪名與法條
- 要件表格：要件／對應事實／支持證據／反向證據／狀態
- 法源版本與適用日（或 `SOURCE_MISSING`）
- 推論標記與「非正式法律結論」提示

→ 新增一筆來源修訂 → 舊分析標 `STALE` → 重新分析後產生新 `analysis_run`，舊版仍在。

## Acceptance Criteria

- [ ] `ElementMapping` 覆蓋每一個候選罪名的主構成要件；缺漏時標 `Unknown`，不得空白帶過。
- [ ] 「僅有匯款事實」時，詐欺其餘要件不得被自動視為成立；畫面須顯示未滿足／未知。
- [ ] 支持證據與反向證據分欄；同一事實不得同時被當成兩者而不標 `Disputed`。
- [ ] 矛盾證據並列保留，不得自動擇一。
- [ ] 法源顯示：名稱、版本、適用日、取得日、SHA-256；缺原件時顯示 `SOURCE_MISSING`，不得顯示為已驗證。
- [ ] 舊函釋點次與 115 手冊點次各自保留原始標記，不得互相改號。
- [ ] 每個要件列標示 `ConfirmedFact`／`AiInference`／`SourceMissing`；AI 推論不得樣式上等同已確認事實。
- [ ] 畫面固定顯示「AI 分析僅供參考，非正式法律結論；須人工確認」。
- [ ] 來源 revision 變更 → 既有分析 `STALE`；重新分析產生新 run，舊 run 可追溯。
- [ ] 分析請求／回應綁定 `caseId`、`sourceRevision`、`operationId`、`ruleVersion`、`modelVersion`。
- [ ] 無 API Key → `NOT_RUNNABLE`，不得產生假分析。
- [ ] 結構化輸出缺必要欄位 → 拒絕寫入，不得部分落庫。

## Negative Tests

- [ ] 匯款事實單獨存在 → 不判定詐欺成立。
- [ ] 法源版本未知 → 不得標 `Verified`。
- [ ] 兩份證據衝突 → 狀態為 `Disputed`，不得只剩一方。
- [ ] 113 函僅有轉錄 → 標 `SOURCE_MISSING`。
- [ ] 來源修訂後未重新分析 → UI 必須顯示 `STALE`。
- [ ] 模型回傳多餘或缺少欄位 → 契約驗證失敗，無寫入。
- [ ] 晚到回應（較舊 `sourceRevision`）→ 丟棄，不覆蓋新 run。

## Evidence Required

- 虛構案例的分析畫面截圖（要件表、推論標記、法源標示）。
- 分析 JSON 與 DB `analysis_run`／`analysis_element` 對照。
- STALE 前後狀態與 revision 數。
- 人類審查者（合格人員）依既有黃金案例評分表簽核；**不得**用模型自評分數。
- `dotnet test` 摘要。

## Out of Scope

- 不產生正式法律結論、不自動選罪名。
- 不自動呼叫 AI（僅人工按鈕）。
- 不處理 113 函官方原件取得。
