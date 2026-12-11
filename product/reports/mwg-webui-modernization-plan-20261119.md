# judicial3 案件管理系統 — WebUI Modern Web Guidance 專案全域審查與現代化計畫

**產品**：案件管理系統 (judicial3) / GitHub `yungtang20/judicial1`  
**檢查範圍**：專案中所有自有 Web 前端檔案（HTML/CSS/JS/TS，排除第三方打包、診斷工具、抓下的法規網頁）  
**報告日期**：2026-11-19  
**狀態**：僅供審核，**先不修改程式**，未合併 main

---

## 1. 檢查範圍與 Git 狀態

| 項目 | 內容 |
|---|---|
| 本地倉庫 | `D:/工作用/judicial` (origin `https://github.com/yungtang20/judicial1.git`) |
| 工作分支 | `review/mwg-webui-audit-20261118` |
| 實際檢查的 Git commit SHA | `34b24813b83229d342c33a123ed44e669d044bfa` (HEAD，父提交 `d619942`) |
| 工作樹狀態 | 髒 (dirty)：見下文未提交修改，本報告不覆蓋任何既有修改 |
| 未提交的修改 (git status --short) | `M GLOSSARY.md`、`M judicial3-product/src/Judicial3.Ai/EgressTicket.cs`、`M judicial3-product/src/Judicial3.Composition/CaseHost.cs`、`M judicial3-product/src/Judicial3.Desktop/ui/index.html`、`M product/*.md` (14 個)；untracked：`.claude/`、`LightVelaClient.cs`、`CoreIssue.cs`、`LightVelaClientTests.cs`、`docs/reference-forms/律定受理報案製作筆錄應詢及記錄事項.txt` |

### 產品 Web 前端檔案盤點

經過全目錄搜尋（排除 `node_modules/`、`obj/`、`bin/`、`.git/`），自有 Web 前端檔案僅兩組：

| 目錄 | 檔案 | 說明 |
|---|---|---|
| `judicial3-product/src/Judicial3.Desktop/ui/` | `app.js` (1,848 行)、`index.html` (551 行)、`style.css` (507 行)、`brief-formats.txt` (41 行) | 產品桌面殼 WebUI，唯一正式 Web 前端 |
| `L0/ui/` | `app.js` (5 行)、`index.html` (18 行) | 可行性檢查殼，非案件系統，不得輸入真實案件 |

**不列入掃描範圍（原因）**：`M1_diagnostics/rea/release/package/dist/` 下數千個 `.js` 為第三方逆向工具打包輸出；`product/rea/work/raw/` 與 `.scratch/legal-skills-tw/lawfetch/laws/` 為抓下的法規網頁與第三方前端；`tests/*.cjs` 為 Node 測試腳本，非 Web UI。以上皆非 judicial3 案件管理系統 WebUI，不納入現代化評估。

技術棧（不變，本階段不改動）：.NET 10 (`net10.0-windows`)，WinForms，`Microsoft.Web.WebView2` 套件版本 `1.0.4314.35` (`Directory.Packages.props`)；WebView2 與 C# 後端透過 `window.chrome.webview.postMessage` / `message` 事件雙向 IPC；CSP `default-src 'self'; connect-src 'none'; style-src 'self'; script-src 'self'` (L0) / `'self' 'unsafe-inline'` (產品)。

---

## 2. 掃描工具版本與執行指令

| 項目 | 內容 |
|---|---|
| 工具 | GoogleChrome `modern-web-guidance` 官方 CLI |
| 版本 | `modern-web-guidance@1.0.1` (透過 `npx` 執行，npm 快取命中，可離線重現) |
| 本地來源參考 | `D:/工作用/modern-web-guidance-src` (`GoogleChrome/modern-web-guidance-src`, HEAD `5085494`) |
| 技能 | `C:/Users/yungtang/.agents/skills/modern-web-guidance` (SKILL.md + `guides/`，21 個主題)；Pi Agent 已以 `pi install ... --local` 安裝 |
| 掃描指令 1 | `npx -y modern-web-guidance@latest legacy-scan "D:/工作用/judicial/judicial3-product/src/Judicial3.Desktop/ui" --json` |
| 掃描指令 2 | `npx -y modern-web-guidance@latest legacy-scan "D:/工作用/judicial/L0/ui" --json` |
| 執行結果 | 兩目錄皆 `totalFindings: 0`，exit code 0 |
| 掃描覆蓋 | 38 個指南 / 52 條確定性規則，約佔指南目錄 20% |

輸出檔：
- `C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-ui-2.json` (產品 WebUI)
- `C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-l0.json` (L0/ui)

---

## 3. 掃描發現與逐一驗證

### 掃描結果：0 發現

兩個 Web 前端目錄皆無 legacy-scan 規則命中。原因說明：

| 項目 | 說明 |
|---|---|
| **產品 WebUI (`ui/`)** | 前次 P0 發現 (`js/copying-array-methods` line 136、`js/object-group-by` lines 1013-1015) 已以 `toSorted()` / `Object.groupBy()` 修正並提交於隔離分支 `d619942`，故此次重掃為 0 發現，非新誤報。 |
| **L0/ui** | 僅 5 行 JS，透過 `data-command` 委派與 `textContent` 插入，無陣列複製排序、無手動分組、無 `innerHTML`，未觸及任何 legacy-scan 規則。 |

### 誤報驗證

掃描結果為 0，故無誤報需驗證。對照之前的兩項 P0 已驗證為非誤判：

- **F1 `app.js:136`** `[...currentCases].sort(...)` → `toSorted()`：`currentCases` 來自 IPC JSON 回應（純陣列），比較函式僅用兩參數，無稀疏洞，非誤判。
- **F2 `app.js:1013-1015`** 手動 `forEach` 分組 → `Object.groupBy()`：下游僅屬性存取 `answersByQuestion[q.id] || []`，無 `hasOwnProperty`/`instanceof`；`Object.groupBy()` 以 `CreateDataProperty` 寫入，可消除 `questionId === "__proto__"` 原型污染隱患，非誤判。

### 鄰近模式檢查（不構成發現）

- `app.js:968-971` `versions.filter(...).sort(...)`：`.sort()` 直接作用於 `filter()` 產出的新陣列，非「拷貝後排序」，不在規則範圍。
- `app.js` 4 處 `innerHTML` 均經 `escapeHtml()` 轉義 (`app.js:1115`)，XSS 防禦於程式層處理，非 legacy-scan 規則，列為備註。

---

## 4. 官方指南補驗與 WebView2 執行環境相容性

`legacy-scan` 僅覆蓋約 20% 指南，其餘以 `search` / `retrieve` 補驗。已搜尋並擷取以下指南（輸出檔見第 11 節）：

| 指南 ID | 擷取內容摘要 | 對產品 WebUI 適用性評估 |
|---|---|---|
| `js` | 不變異陣列方法、集合分組 | 兩項 P0 已修正並提交；本次重掃為 0 發現 |
| `security` | XSS、CSP、Trusted Types | CSP 已嚴格 (`connect-src 'none'`、無外部腳本)；4 處 `innerHTML` 皆經 `escapeHtml`；移除 `unsafe-inline` 尚未於實機測試，列為 P1 |
| `sanitize-untrusted-html` | Sanitizer API、`setHTML()` | UI 不顯示使用者產生 HTML，現有 `escapeHtml` 足夠，不引入 `setHTML`；列為參考 |
| `trusted-types` | `require-trusted-types-for 'script'` | 未採用；評估為不強制（避免中斷既有殼），列為 P1 候選 |
| `accessibility` | 語義 HTML、焦點管理、鍵盤 | 已有 `<header>`/`<main>`、viewport、`<button>` 綁定；鍵盤導航需實機驗收 |
| `css` | 級聯、設計符號、反對內嵌 `style` | 41 處內嵌 `style=`、`box.style.*`；重構為 CSS 類別屬 P2，非阻斷 |
| `natural-interactions` | hover/press/focus 回饋 | `<button>` + `addEventListener('click')` 已具鍵盤啟動；焦點環樣式需實機確認 |
| `forms` | 表單驗證、autofill | WebUI 無傳統表單提交，以 button 命令 + IPC 為主，不適用 |

### WebView2 執行環境相容性

| API | 規格 | 瀏覽器支援 (Baseline) | 本機驗證 |
|---|---|---|---|
| `Array.prototype.toSorted()` | ES2023 | Chrome 110+ | 已在本機 WebView2 Runtime 157.0.4341.60 (Chromium 157) 上以 V8 執行驗證正確，來源陣列未被變更 |
| `Object.groupBy()` | ES2024 | Chrome 117+ | 已在本機 WebView2 Runtime 157.0.4341.60 上以 V8 執行驗證正確，回傳 null-prototype 物件 |

**NOT VERIFIED**：目標公司 Windows 11 機器實際安裝的 WebView2 Evergreen 執行階段版本，以及在目標發行包上實機運行 `toSorted` / `Object.groupBy` 的結果。本機驗證僅代表開發環境，驗收時仍須在目標公司 Windows 11 可攜式發行包上確認。

---

## 5. Pi Agent 載入官方 Modern Web Guidance Skill — 現狀與評估

| 項目 | 結果 |
|---|---|
| Pi Agent 預設技能目錄 | `C:/Users/yungtang/.pi/agent/skills` |
| 官方技能實際位置 | `C:/Users/yungtang/.agents/skills/modern-web-guidance` (含 `SKILL.md`、`guides/`，21 個主題) |
| Pi 能否直接載入 | **安裝後可載入**：已以 `pi install C:/Users/yungtang/.agents/skills/modern-web-guidance --local` 安裝至 Pi Agent |
| CLI 是否可執行 | **是**：`npx -y modern-web-guidance@latest --version` 回傳 `1.0.1`，快取命中，可離線重複執行 |

**安裝評估（未擅自變更產品依賴）**：條件滿足，`pi install` 支援本地路徑安裝；不需修改 `judicial3` 任何專案相依；風險極低且可逆，僅在 agent 層新增讀取型技能。已執行安裝，不阻礙後續工作。

---

## 6. 專家主動補做：依賴 / CSP / 可存取性 / 效能 / IPC / 測試 / CI 現代化評估

掃描 0 發現不代表無優化空間。以下是基於補驗指南與代碼檢閱的主動評估（均為建議，先不修改程式）：

| 評估面 | 發現 | 建議方向 | 優先 |
|---|---|---|---|
| **相依** | `index.html` 以 `script src="app.js"` 內嵌載入，無模組化；無外部依賴（符合不可導入新框架的限制） | 維持單腳本殼；不引入 React/Vue/Electron；如需共享邏輯，以 IIFE/模組模式於單檔內組織 | P2 |
| **CSP** | `style-src 'self' 'unsafe-inline'`、`script-src 'self' 'unsafe-inline'`；41 處內嵌 `style=` | 評估移除 `unsafe-inline`、改用 nonce 或外部樣式檔；需先在實機 WebView2 殼確認不中斷內建事件綁定 | P1 |
| **可存取性** | 未使用 `<dialog>`，modal 以 `hidden` 屬性控制；焦點環樣式未於 `style.css` 確認 | 實機驗收鍵盤導航 (`Tab` 順序、按鈕焦點)、焦點可見性；評估原生 `<dialog>`/`popovertarget` 替代 `hidden` 切換 | P1 |
| **效能** | `case-card`/`photo-grid` 等大量 DOM 節點；無遞延渲染 | 評估 `defer-rendering-heavy-content`、`dynamic-sort`；案件列表與問答渲染層級改動極小，預期無負面 | P2 |
| **IPC** | `window.chrome.webview.postMessage` 雙向通訊；`connect-src 'none'` 無外連 | 維持不變；驗收時確認 IPC 正常、案件載切換無誤；不破壞既有安全驗證 | P0 (維持) |
| **測試 / CI** | `tests/*.cjs` 以 Node `vm` 執行 `app.js`；無前端自動化測試證據 | 補充行為一致性測試（toSorted / Object.groupBy 與虛構案件資料）、附測試指令、exit code、證據清單（符合 AGENT-001 §4.6 / rule.md DEV-004） | P1 |
| **CI / 可攜式包** | Windows 11 可攜式發行包，不要求公司電腦安裝開發工具 | 發布包含 `ui/**` 檔案，無新增外部依賴；驗收比較修改前後的功能、WebView2 實際操作、中文輸入、鍵盤導航、效能、安全邊界 | P2 |

---

## 7. 現代化計畫 (P0 / P1 / P2) —— 先不修改程式

| 優先 | 項目 | 檔案:行 | 建議動作 | 依據 |
|---|---|---|---|---|
| **P0** | 以非變異陣列方法取代拷貝排序 | `app.js:136` | `currentCases.toSorted(...)`（已提交於隔離分支 `d619942`） | `js/copying-array-methods`；行為一致性檢查通過 |
| **P0** | 以 `Object.groupBy()` 取代手動分組迴圈 | `app.js:1013-1015` | `Object.groupBy(currentAnswers, a => a.questionId)`（已提交於隔離分支 `d619942`） | `js/object-group-by`；消除 `__proto__` 原型污染隱患 |
| **P0** | 維持 WebView2 IPC 與 CSP 安全邊界 | `index.html`、`app.js` | `connect-src 'none'` 維持不變；不將程式改造成網路服務；不破壞 WebView2 IPC | 不可違反的限制 |
| **P1** | 補充前端行為一致性測試與證據 | `tests/`（新增） | 虛構案件資料驗證 toSorted / Object.groupBy；附測試指令、exit code、證據清單 | AGENT-001 §4.6；rule.md DEV-003/DEV-004 |
| **P1** | CSP 硬化評估 | `index.html` | 評估移除 `unsafe-inline`、改用 nonce / 外部樣式檔；先於實機 WebView2 殼確認不中斷 | `security` / `trusted-types` |
| **P1** | 鍵盤導航與可存取性實機驗收 | `index.html`、`style.css` | `Tab` 順序、按鈕焦點、焦點可見性；評估原生 `<dialog>`/`popovertarget` | `accessibility` / `natural-interactions` |
| **P2** | 內嵌樣式重構為 CSS 類別 | `index.html` (41 處 `style=`)、`app.js` (`box.style.*`) | 遵循 css 指南反對內嵌 `style` 屬性；設計符號已於 `:root` 定義 | `css` 指南 |
| **P2** | WebView2 執行階段版本實機確認 | — | 目標公司 Windows 11 可攜式發行包上確認 Evergreen 版本與 `toSorted` / `Object.groupBy` 運行 | 第 4 段 NOT VERIFIED |

### 不建議在此階段做的事（避免違反不可違反的限制）

- 不引入 React / Vue / Electron 或任何新大型框架；
- 不將程式改造成網路服務；
- 不修改法律分析、案件流程、法定程序規則、SQLite 資料結構或持久化契約；
- 不變更隱私、內容安全政策或 AI 出站保護；
- 不以「未驗證的新型瀏覽器 API」直接取代現有穩定功能（上述 P0 兩項皆為 ES2023/ES2024 Baseline API，非新型未驗證 API）。

---

## 8. 誤判與不適用項目

| 項目 | 說明 |
|---|---|
| 掃描結果 0 發現 | 兩個 Web 前端目錄皆無 legacy-scan 規則命中；前次 P0 已修正，非新誤報 |
| `app.js:968-971` `.sort()` | 就地排序 `filter()` 產出的新陣列，非「拷貝後排序」，不在規則範圍 |
| `innerHTML` 4 處 | 全部經 `escapeHtml()` 轉義，屬既有安全實作，非 legacy-scan 發現 |
| L0/ui | 僅 5 行 JS，未觸及任何 legacy-scan 規則；非案件系統，不列入產品現代化 |
| 第三方打包 / 診斷工具 / 抓下法規網頁 | `M1_diagnostics/`、`product/rea/work/raw/`、`.scratch/legal-skills-tw/lawfetch/laws/` 等非產品 WebUI，不列入掃描範圍 |
| `forms` / `performance` / `pwa` / `privacy` / `built-in-ai` 等指南 | 未系統性覆驗（約 80% 規則），列為 P2 探勘，不構成本次發現 |

---

## 9. 預期驗收方式（後續修改階段）

修改後應在隔離分支上完成，並與修改前比較：

1. **功能**：案件下拉選單排序（依 `updatedAt` 降冪）、問答依 `questionId` 分組顯示、移送書版本清單等既有行為不變。
2. **WebView2 實際操作**：在目標 Windows 11 可攜式發行包中開啟工作台，確認 IPC 正常、案件載切換無誤。
3. **中文輸入**：全文檢索、問答輸入、批註等中文輸入欄位無遺失、無誤換行。
4. **鍵盤導航**：`Tab` 順序、按鈕焦點、案件選單鍵盤操作維持既有可用性。
5. **效能**：案件列表與問答渲染耗時與修改前相當或更佳。
6. **安全邊界**：CSP 未放寬、`connect-src 'none'` 維持、`escapeHtml` 仍適用於所有 `innerHTML` 插入點；AI 出站保護與隱私控制不變。
7. **Windows 11 可攜式發行包**：發布包含 `ui/**` 檔案，無新增外部依賴，無開發工具需求。

所有測試須使用**虛構案件資料**。

---

## 10. 尚未驗證的項目 (NOT VERIFIED)

1. 目標公司 Windows 11 機器實際安裝的 WebView2 Evergreen 執行階段版本；`toSorted` / `Object.groupBy` 在目標發行包上的實機運行結果。
2. CSP 硬化（移除 `unsafe-inline`）對 `index.html` 內嵌樣式與 `app.js` 內建事件綁定的影響，尚未於實機 WebView2 殼測試。
3. 前端行為一致性測試與證據清單（測試指令、exit code、SHA-256）尚未建立。
4. 鍵盤導航與焦點可見性於實機 WebView2 殼的驗收結果。
5. 完整 Windows 迴歸測試（功能、中文輸入、效能、安全邊界、可攜式發行包）。

---

## 11. 補驗的官方指南輸出檔

| 類型 | 檔案路徑 |
|---|---|
| 掃描輸出 (產品 WebUI) | `C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-ui-2.json` |
| 掃描輸出 (L0/ui) | `C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-l0.json` |
| 搜尋結果 | `C:/Users/yungtang/AppData/Local/Temp/mwg-search-*.txt` (html/css/accessibility/security/forms/performance) |
| 先前指南擷取 | `C:/Users/yungtang/AppData/Local/Temp/mwg-guide-js.txt`、`mwg-guide-security.txt`、`mwg-guide-sanitize.txt`、`mwg-guide-trustedtypes.txt`、`mwg-guide-a11y.txt`、`mwg-guide-interactions.txt`、`mwg-guide-css.txt` |

---

## 12. 合規聲明

- **本階段僅產生分析報告與現代化計畫，未修改產品程式**；工作樹未覆蓋任何既有修改，後續修改須在隔離分支進行，不直接合併 main。
- 遵守所有「不可違反的限制」：保留 C#/.NET 10/WebView2 架構；不做網路服務；不引入新框架；不修改法律與持久化契約；不破壞 WebView2 IPC 與安全驗證；不降低 CSP/隱私/AI 出站保護；測試僅用虛構資料。
- 靜態掃描通過 **不等於** 產品驗收通過；驗收須依第 9 段在實機完成。

**報告檔**：`product/reports/mwg-webui-modernization-plan-20261119.md`（工作樹中新增，未提交）
