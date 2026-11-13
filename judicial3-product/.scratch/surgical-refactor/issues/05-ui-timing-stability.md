# 05: UI 時序穩定化

**What to build:** UI 自動化驗證從「重跑會過」變成「穩定會過」。已知兩個 flake：UiHarness 首跑持久化步驟失敗（`開啟` 按鈕於 app.js 為自動開啟，時序競爭）、check-desktop WebView2 內容 20 秒未就緒。修正等待邏輯為事件/狀態驅動（非固定 sleep），連續 3 次全 PASS 才算完成。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] UiHarness 首跑/重跑 3 次連續 PASS（建案→追加來源→渲染→重開持久化）
- [ ] check-desktop Debug/Release 各 3 次連續 PASS（WebView2 就緒偵測改為狀態驅動）
- [ ] 負向檢查保留：missing exe 情境仍 fail-closed exit=1
- [ ] 修復不掩蓋真實缺陷：若 flake 根因是產品 bug（非 harness bug），修產品並記錄根因
- [ ] flake 根因記錄進 .audit（可追溯）
