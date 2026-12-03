# Phase 1（A–C）驗收狀態

**日期**：2026-11-04
**基準**：目前工作樹（產品計畫書 v0.2.2：MVP = A–C）
**優先**：符合產品計畫之領域行為與測試；雲端部署暫緩。

## 建議一次跑完

```bash
PYTHONPATH=. python -m pytest \
  backend/tests/test_candidate_review_state_machine.py \
  backend/tests/test_candidate_quality_contract.py \
  backend/tests/test_phase1_ac_core.py \
  backend/tests/test_domain_models.py \
  backend/tests/test_personal_login.py \
  -q
```

## A–C 對照（對產品計畫）

| 編號 | 項目 | 程式 | 測試 |
|------|------|------|------|
| A-01 | 建案與原始陳述 SourceRecord | `CaseService.create_case` | `test_domain_models` |
| A-02 | 原始陳述不可覆蓋 | `update_case` 拒寫 `victim_statement` | `test_a02_*` |
| A-03 | 補充採新增紀錄 | `victim_statement_supplement` → 新 SourceRecord | `test_a03_*` |
| B-02/B-05 | 品質契約／黃金案例 | `candidate_quality` + gold_cases | quality / phase1 tests |
| B-04 | 不自動人工確認 | review 初始 PENDING | state machine tests |
| C-01/C-05 | 狀態機與確認 | `candidate_review` | state machine tests |
| C-03 | 上游變更 → 分析 STALE | analysis 註冊 artifact + `StaleRegistry` | `test_c03_*` |
| S-02/S-03 | SQLite／備份 | store + backup 模組 | phase1 backup test |

## 2026-11-04 驗收結果

`test_phase1_ac_core.py`、`test_product_plan_ac_gaps.py`、`test_candidate_review_state_machine.py`、`test_candidate_quality_contract.py` → **22 passed**。

上述矩陣項目已由 `IMPLEMENTED` 升為本機 `PASS`。S-01 至 S-03 的本機流程另由核心回歸與 Playwright／備份測試覆蓋；不代表正式部署、外部 MCP 或機關核准。

## 後續限制（不影響本機 A–C PASS）

- **A-04**：事實 ↔ 來源 ID 端到端抽查（UI／API 呈現）
- **A-05**：未知／矛盾事實保留的案例回歸（GC-02）
- **B-06**：已由離線服務層測試覆蓋；外部 MCP 不屬 A–C 必要路徑。
- **C-02**：已由 `confirm_legal_analysis` 與契約測試覆蓋。
- **S-01**：已由本機核心回歸與瀏覽器流程覆蓋。

## 產品決策（已確認）

- MVP = **A–C**；D–E = Phase 2
- 部署（Oracle 等）**暫緩**，先把領域與測試對齊計畫書
