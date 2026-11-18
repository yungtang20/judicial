## PR: judicial3 案件管理系統 — WebUI Modern Web Guidance 審查與現代化

### 分支
`review/mwg-webui-audit-20261118` → `main`

### 變更摘要
對 `judicial3-product/src/Judicial3.Desktop/ui/` 進行 Modern Web Guidance (`modern-web-guidance@1.0.1` 官方 CLI) `legacy-scan` 審查與現代化，共 10 個提交。
未引入新框架，未將程式改造成網路服務，未破壞 WebView2 IPC 與 CSP 安全邊界。

| 優先 | 項目 | 檔案 | 狀態 |
|---|---|---|---|
| P0 | `toSorted()` 取代拷貝排序 | `ui/app.js:136` | 已提交，行為一致性測試通過 |
| P0 | `Object.groupBy()` 取代手動分組迴圈 | `ui/app.js:1012-1015` | 已提交，消除 `__proto__` 原型污染隱患 |
| P1 | CSP `script-src` 移除 `unsafe-inline` | `ui/index.html` | 已提交，確認無 `eval`/內聯事件處理器/字串定時器 |
| P1 | 前端行為一致性測試 | `tests/modern-web-p0.test.cjs` | 2/2 通過，虛構案件資料 |
| P2 | 內聯樣式重構為 CSS 類別 | `ui/index.html` (41 處 `style=` 移除) + `ui/style.css` (新增 47 類) | 已提交，index.html 零內聯樣式 |
| 文件 | 審查報告 | `product/reports/mwg-webui-audit-20261118.md` | 已提交 |
| 文件 | 現代化計畫報告 | `product/reports/mwg-webui-modernization-plan-20261119.md` | 已提交 |
| 文件 | TODO/ACC 索引映射 | `product/todo.md`、`product/ACCEPTANCE.md`、`product/TODO_INDEX.csv` | 已提交 |
| 文件 | 證據清單 | `product/evidence/modern-web-p0-20261119.json`、`product/evidence/mwg-webui-on-site-acceptance-20261119.json` | 已提交 |
| 工具 | 目標 Windows 11 實機驗收腳本 | `product/tests/mwg-webui-on-site-acceptance.ps1` | 已提交，本機作為目標機已執行 |

### 前後對證（最小視覺展示）

**Before (`index.html`)：**
```html
<select id="case-selector" class="form-control" style="max-width: 420px;" aria-label="切換案件">
<span style="flex: 1;"></span>
<button type="button" class="tab-btn" data-tab="system-settings" style="margin-left: auto;">
```

**After：**
```html
<select id="case-selector" class="form-control w-max-420" aria-label="切換案件">
<span class="flex-1"></span>
<button type="button" class="tab-btn ml-auto" data-tab="system-settings">
```

`style.css` 新增 `.w-max-420`、`.flex-1`、`.ml-auto` 等 47 個實用類別，內聯 `style=` 從 41 處降至 0。

### 掃描與驗證證據
- `modern-web-guidance@1.0.1` `legacy-scan --json`：產品 WebUI 與 L0/ui 兩目錄 `totalFindings: 0`
- 指南補驗：`html`/`css`/`accessibility`/`security`/`sanitize-untrusted-html`/`trusted-types`/`natural-interactions`/`forms`/`performance`/`pwa`/`privacy`/`built-in-ai`，未發現需立即強制變更
- WebView2 Runtime 157.0.4341.60 (Chromium 157) 上 `toSorted` / `Object.groupBy` 執行正確
- 本機模擬目標機驗收：P1-3 PASS，P1-4 PASS，P1-5 static PASS，P1-5 RealShell / P2-2 需目標實機勾選

### 門決策：單向門（One-way door）
**可合併主線，但實機驗收為後續必要條件。** 代碼層面的 P0/P1/P2-1 已在本機驗證通過；P1-5 RealShell 與 P2-2 完整 Windows 迴歸需在目標公司 Windows 11 可攜式發行包上由實測人員逐項勾選確認，結果回填至 `product/evidence/mwg-webui-on-site-acceptance-20261119.json`。

### 不變更（不可違反的限制）
- 不引入 React / Vue / Electron 或新框架
- 不將程式改造成網路服務（`connect-src 'none'` 維持）
- 不修改法律分析、案件流程、法定程序規則、SQLite 資料結構或持久化契約
- 不降低隱私、內容安全政策或 AI 出站保護

### 需在目標公司 Windows 11 實機完成（NOT_VERIFIED）
| 項目 | 說明 |
|---|---|
| P1-5-CSP-RealShell | 以 `Judicial3.Desktop.exe` 開啟 `ui/index.html`，確認案件下拉排序、問答分組、中文輸入、Tab 鍵盤導航、無 CSP 阻擋錯誤 |
| P2-2 完整迴歸 | 使用 `product/tests/mwg-webui-on-site-acceptance.ps1` 核對清單逐項勾選（功能、中文輸入、鍵盤導航、效能、安全邊界、可攜式包） |

### 合併建議
實機驗收通過後，即可合併至 `main`。在此之前，此分支可作為審查參照，不阻斷其他開發。

---

需要我直接創建此 PR 並提交審核嗎？</think>PR 本文已寫入 `product/reports/pr-body-mwg-webui-modernization.md`。提交到分支：


<tool_call>
<function=eval>