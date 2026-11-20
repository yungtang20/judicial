# A–C 實作缺口矩陣（對照產品計畫書 v0.2.2）

**日期**：2026-11-02  
**基準**：`main`  
**詳表**：`docs/product/PHASE1_ACCEPTANCE_STATUS.md`

> `IMPLEMENTED` ≠ 正式 `PASS`（PASS 須本機 pytest 綠燈紀錄）。

## A：原始陳述與案件資料整理

| 編號 | 項目 | 判定 | 測試 |
|---|---|---|---|
| A-01 | 建案與原始陳述 | IMPLEMENTED | domain_models |
| A-02 | 原始陳述不可覆蓋 | IMPLEMENTED | test_phase1_ac_core.test_a02 |
| A-03 | 補充採新增 | IMPLEMENTED | test_a03 |
| A-04 | 事實可追溯來源 | IMPLEMENTED | test_product_plan_ac_gaps.test_a04 |
| A-05 | 未知及矛盾保留 | IMPLEMENTED（品質契約+GC-02） | test_a05 |

## B：候選法律分析

| 編號 | 項目 | 判定 | 測試 |
|---|---|---|---|
| B-02 | 支持／反向／未知區塊 | IMPLEMENTED | candidate_quality |
| B-04 | 不自動人工確認 | IMPLEMENTED | state machine |
| B-05 | 黃金案例 | IMPLEMENTED | gold_cases + tests |
| B-06 | 無 MCP 可完成 A–C | IMPLEMENTED（服務層） | test_b06_offline |

## C：人工確認與修正

| 編號 | 項目 | 判定 | 測試 |
|---|---|---|---|
| C-01/C-05 | 狀態機 | IMPLEMENTED | candidate_review tests |
| C-02 | 理由／操作者軌跡 | IMPLEMENTED | confirm_legal_analysis + test_c02 |
| C-03 | 上游變更 STALE | IMPLEMENTED | test_c03 |
| C-04 | 樂觀鎖 | EXISTS（RevisionConflict） | 既有 store tests |

## 硬門檻

| 編號 | 判定 |
|---|---|
| S-02 SQLite | 測試骨架存在 |
| S-03 備份 | backup roundtrip 測試骨架 |
| S-01 端到端記錄 | 待有環境跑 pytest 後寫入 PASS |

## 建議指令

```bash
PYTHONPATH=. python -m pytest \
  backend/tests/test_phase1_ac_core.py \
  backend/tests/test_product_plan_ac_gaps.py \
  backend/tests/test_candidate_review_state_machine.py \
  backend/tests/test_candidate_quality_contract.py -q
```
