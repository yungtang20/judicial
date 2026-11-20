# Phase 1 A–C 交付說明（供審核）

**分支**：`feat/phase1-ac-mvp-core-20261102`  
**日期**：2026-11-02

## 本輪已交付

| 項目 | 內容 |
|------|------|
| C-05 狀態機 | `backend/app/domain/legal/candidate_review.py` + 測試 |
| B-02/B-05 品質契約 | `backend/app/domain/legal/candidate_quality.py` + 測試 + 黃金案例 |
| 分析寫入契約 | `analysis_service.persist_analysis_on_case` 寫入 review_status／normalized_candidates／quality_validation |
| 確認 API | `confirm_legal_analysis` 支援 status／reason／pending_items／operator_display_name |
| A-02/A-03 測試 | 原始陳述不可覆寫、補充陳述新增 SourceRecord |
| S-02/S-03 測試 | SQLite 重開持久化、backup_database／restore／integrity_check 往返 |
| 黃金案例 | `testdata/gold_cases/GC-01..03` + checklist |

## 既有能力（本輪驗證／沿用）

- SourceRecord 不可變模型、victim_statement 覆寫拒絕（CaseService.update_case）
- STALE registry（獨立於確認狀態）
- SQLite store + backup.py 實作

## 審核後建議 CI 指令

```bash
PYTHONPATH=. python -m pytest backend/tests/test_candidate_review_state_machine.py backend/tests/test_candidate_quality_contract.py backend/tests/test_phase1_ac_core.py -q
PYTHONPATH=. python -m pytest backend/tests -q
```

## 尚未在本輪自動宣稱 PASS

- 真實 main 上完整 A–C UI 端到端（需本機／CI 跑通後寫入驗收矩陣）
- 無 MCP 時 Legacy rules 引擎實際輸出結構的全量回歸（B-06 需在停用 Provider 環境執行既有 analyze 流程）
- UX-01 前端畫面證據（本輪為 API／domain 層）

## 明確不做

- D/E 完整問句／文件
- Supabase／雲端部署
