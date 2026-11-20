# MVP 合規盤點（誠實版）

**對照**：產品計畫書 v0.2.2／`MVP_SCOPE.md`  
**日期**：2026-11-02  
**結論先講**：**尚未**對整份計畫書與整庫每一行程式做逐條形式化證明；以下是依 **MVP A–C** 的工程對照與已知缺口。

## 已對齊（領域／API／測試骨架）

| 計畫要求 | 實作位置 | 備註 |
|----------|----------|------|
| 原始陳述不可覆寫 | `CaseService.update_case` 拒寫 `victim_statement` | 有測試 |
| 補充採新增 SourceRecord | `victim_statement_supplement` | 有測試 |
| 事實可帶 source_ids | `add_fact` | 有測試 |
| 品質契約／禁確定用語 | `candidate_quality` + gold GC | 有測試 |
| 狀態機 5 態 | `candidate_review` | 有測試 |
| 確認寫理由／操作者 | `confirm_legal_analysis` | 有測試 |
| 上游變更 STALE（分析） | `StaleRegistry` + analysis artifact | 有測試；gate1 persist 已註冊 artifact |
| 無 MCP 可走 A–C | `test_b06_offline` | 服務層 |
| 黃金案例 GC-01..03 | `testdata/gold_cases/` | 結構 checklist |
| 前端 C 確認表單 | `index.html` + `review.js` | 狀態／理由／待補／操作者 |

## 部分對齊／仍弱

| 項目 | 狀態 |
|------|------|
| AI 整理事實 UI（A 中性事實編輯） | 有 `add_fact` API；**無完整事實編輯／標記爭議 UI** |
| 空候選／低信心 UX | 品質契約支援；**前端仍以 JSON 為主** |
| 新舊分析版本比較 UI | 有多版本 `legal_analyses`；**無 diff 畫面** |
| S-02 重啟持久化正式 PASS | 有 SQLite 路徑；**缺本機 pytest 綠燈紀錄** |
| S-03 備份還原 drill | 有模組與測試骨架；**未在正式環境演練** |
| 前端 app.js 舊確認按鈕 | 由 `review.js` 攔截改送完整 body；**建議之後合併進 app.js** |

## 明確不在 MVP（不應當缺口）

- D 問句／實際回答完整體驗、E 筆錄正式流程
- 正式雲端部署、多人協作、確定法律結論

## 建議下一步（依產品優先）

1. 本機跑 `test_phase1_ac_core` + `test_product_plan_ac_gaps` 取得 PASS 證據  
2. 事實列表／來源追溯簡易 UI（A-04 呈現）  
3. 分析候選卡片化（不要只靠 JSON）  
4. 將 `review.js` 邏輯併回 `app.js` 避免雙綁定  

**本文件不宣稱「產品已全部符合計畫書」。**
