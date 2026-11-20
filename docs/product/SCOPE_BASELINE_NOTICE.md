# 產品範圍基線變更通知（P0-01）

**日期**：2026-11-02  
**來源**：產品計畫書 v0.2.2  
**狀態**：已合併至 main（產品負責人確認）

## 決策摘要

| 項目 | 新基線 |
|------|--------|
| MVP 核心 | A 原始資料整理、B 候選法律分析、C 人工確認 |
| Phase 2 | D 詢問問句與實際回答、E 案件整合及文件輸出 |
| 持久化 | 可交付 MVP 強制 SQLite；S-02／S-03 硬門檻 |
| MCP | A–C 無 MCP 仍須可完成；MCP 結果預設候選且未驗證 |
| 人工確認 | 明確狀態機；修正後不得直接視為已採納 |
| 測試資料 | 核准前全部使用虛構資料 |

## 已同步文件

1. `docs/product/PRODUCT_PLAN.md`（及 PART1／PART2）
2. `docs/product/MVP_SCOPE.md`
3. `docs/product/PRODUCT_REQUIREMENTS.md`
4. `docs/product/IMPLEMENTATION_ROADMAP.md`
5. `docs/MVP_ACCEPTANCE_MATRIX.md`
6. `docs/product/AC_IMPLEMENTATION_GAP_MATRIX.md`
7. `OPEN_ISSUES.md`

## 後續

下一優先：依 A–C 驗收矩陣在目前 main 重新驗收（含 S-02／S-03）；不得沿用歷史分支 PASS 數字。
