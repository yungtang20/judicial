# judicial3 案件管理系統 — WebUI Modern Web Guidance 審查報告

**產品**：案件管理系統 (judicial3) / GitHub `yungtang20/judicial1`  
**檢查範圍**：`judicial3-product/src/Judicial3.Desktop/ui/`  
**報告日期**：2026-11-18  
**狀態**：僅供審核，未合併 main，未修改任何產品程式

---

## 1. 檢查範圍與 Git 狀態

| 項目 | 內容 |
|---|---|
| 本地倉庫 | `D:/工作用/judicial` (origin `https://github.com/yungtang20/judicial1.git`) |
| 工作分支 | `main` |
| 實際檢查的 Git commit SHA | `5567553e81a247fa832f9f300da62c8908b094ce` (HEAD) |
| 工作樹狀態 | **髒 (dirty)**：掃描時工作樹包含未提交修改，見下文 |
| 未提交的修改 (git status --short) | `M GLOSSARY.md`、`M judicial3-product/src/Judicial3.Ai/EgressTicket.cs`、`M judicial3-product/src/Judicial3.Composition/CaseHost.cs`、`M judicial3-product/src/Judicial3.Desktop/ui/index.html`、`M product/ACCEPTANCE.md`、`M product/AGENTS.md`、`M product/Architecture.md`、`M product/CONSISTENCY_AUDIT.md`、`M product/DATA_MODEL.md`、`M product/README.md`、`M product/SCOPE.md`、`M product/SECURITY.md`、`M product/TECHNICAL_DESIGN.md`、`M product/process.md`、`M product/rule.md`、`M product/todo.md`；untracked：`.claude/`、`LightVelaClient.cs`、`CoreIssue.cs`、`LightVelaClientTests.cs`、`docs/reference-forms/律定受理報案製作筆錄應詢及記錄事項.txt` |

**重要**：掃描對象為工作樹實際內容，包含上述未提交的修改（其中 `index.html` 已異動）。本報告不覆蓋任何既有修改，亦未提交任何變更。

### 前端實際架構

`judicial3-product/src/Judicial3.Desktop/ui/` 僅含 4 個檔案，共 2,947 行：

| 檔案 | 行數 | 說明 |
|---|---|---|
| `app.js` | 1,848 | WebUI 唯一腳本；IPC 與 .NET 後端、渲染、事件綁定 |
| `index.html` | 551 | 單頁殼，內嵌嚴格 CSP |
| `style.css` | 507 | 設計符號與佈局 |
| `brief-formats.txt` | 41 | 純文字參考資料 |

技術棧（不變，本階段不改動）：
- .NET 10 (`net10.0-windows`)，WinForms，`Microsoft.Web.WebView2` 套件版本 `1.0.4314.35` (`Directory.Packages.props`)；
- WebView2 與 C# 後端透過 `window.chrome.webview.postMessage` / `message` 事件雙向 IPC (`app.js:47-51`)；
- `index.html` CSP：`default-src 'self'; connect-src 'none'; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'none'`；無外部連線，純本機殼。

---

## 2. 掃描工具版本與執行指令

| 項目 | 內容 |
|---|---|
| 工具 | GoogleChrome `modern-web-guidance` 官方 CLI |
| 版本 | `modern-web-guidance@1.0.1` (透過 `npx` 執行，npm 快取命中，可離線重現) |
| 本地來源參考 | `D:/工作用/modern-web-guidance-src` (`GoogleChrome/modern-web-guidance-src`, HEAD `5085494`; `bin/gd.ts` 為開發用，未用於本次掃描) |
| 技能 | `C:/Users/yungtang/.agents/skills/modern-web-guidance` (SKILL.md + `guides/`)，未載入於 Pi Agent 預設技能目錄 |
| 掃描指令 | `npx -y modern-web-guidance@latest legacy-scan "D:/工作用/judicial/judicial3-product/src/Judicial3.Desktop/ui" --json` |
| 執行結果 | exit code 0，輸出 3,227 bytes，`totalFindings: 2` |
| 掃描覆蓋 | 38 個指南 / 52 條確定性規則，約佔指南目錄 20%（見 `legacy-scan` 輸出 `note`；其餘類別需以 `search` / `retrieve` 補充） |

輸出檔：`C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-ui.json`

---

## 3. 掃描發現與逐一驗證

全部發現皆位於 `app.js`；每項皆已開檔核對行內容、觸發條件、影響範圍與誤判可能性。

### F1 — `js/copying-array-methods` (app.js:136)

**掃描訊息**：`Use currentCases.toSorted(...) instead of copying before .sort().`  
**原始碼** (`app.js:136`)：

```js
const sorted = [...currentCases].sort((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));
```

位於 `loadOverviewCases(filterKeyword = '')`，`currentCases = await call('case.list')` 來自 WebView2 IPC JSON 回應（純陣列）。

**驗證**：
- `keepWhen`：陣列經 `[...arr]` 淺層複製再 `.sort()` — 符合規則條件。
- `dropWhen`：非陣列可迭代物（Set/Map/NodeList/字串等）— 不適用；`currentCases` 來自 `JSON.parse` 級回應，為陣列；無稀疏洞；比較函式僅使用 `(a, b)` 兩個參數，無多參數回調陷阱。
- **結論：非誤判（true positive）**。`currentCases` 在本檔中只被賦值一次，`sorted` 僅用於建立 `<option>`，改用 `toSorted()` 不會改變任何現有行為。
- 相容：`Array.prototype.toSorted()` ES2023，Chrome 110+，Baseline 已廣泛可用。

### F2 — `js/object-group-by` (app.js:1013-1015)

**掃描訊息**：`Manual grouping into an object can be replaced with Object.groupBy().`  
**原始碼** (`app.js:1013-1015`，`renderQuestionsAndAnswers`)：

```js
const answersByQuestion = {};
currentAnswers.forEach(a => {
  (answersByQuestion[a.questionId] ||= []).push(a);
});
```

**驗證**：
- `keepWhen`：同步將可迭代物分組為全新物件，key 為 `questionId` 字串，桶內為未修改的原始元素 — 符合。
- `dropWhen`：下游僅用 `answersByQuestion[q.id] || []` 屬性存取，不呼叫 `Object.prototype.hasOwnProperty`、`instanceof`，不預種鍵、不轉換、不去重 — 無例外。
- 額外發現（報告備註）：現代碼以 `{}` 加 `||=` 寫入 `answersByQuestion['__proto__']` 若後端回傳 `questionId: "__proto__"`，會觸發原型 setter，改用 `Object.groupBy()`（採 `CreateDataProperty`，回傳 null-prototype 物件）可消除這個原型污染隱患。`questionId` 實務上為後端產生的識別碼，風險極低，但現代寫法更安全。
- **結論：非誤判（true positive）**。
- 相容：`Object.groupBy()` ES2024，Chrome 117+，Baseline 已廣泛可用。

### 已檢查但不構成發現的鄰近模式

- `app.js:968-971` (`renderTransferList`)：`versions.filter(...).sort((a, b) => ...)` — `.sort()` 直接作用於 `filter()` 產出的新陣列，未先 shallow-copy 再排序，不在 `copying-array-methods` 規則範圍內，非誤判，無需改動。
- `app.js` 共 4 處 `innerHTML`，皆經 `escapeHtml()` (`app.js:1115`) 處理後再插入 (`app.js:954`, `1031`, `1048`, `1051`)，XSS 防禦已於程式層處理；此為安全實作而非 legacy-scan 規則，未列為發現，列為備註。
- `index.html` 已有 `<meta name="viewport">` 與嚴格 CSP；未使用 `<dialog>`、`localStorage`、`sessionStorage`、`color-scheme`/`prefers-color-scheme`。

---

## 4. 官方指南與 WebView2 執行環境相容性

### 使用的指南

- 指南 ID：**`js`** (`npx modern-web-guidance retrieve js`)，已擷取完整內容 (`mwg-guide-js.txt`)。
- 規則 ID：**`js/copying-array-methods`**、**`js/object-group-by`**。

### 相容性依據

| API | 規格 | 瀏覽器支援 (Baseline) | 本機 WebView2 驗證 |
|---|---|---|---|
| `Array.prototype.toSorted()` | ES2023 | Chrome 110+ | 已在本機 WebView2 Runtime 157.0.4341.60 (Chromium 157) 上以 V8 執行驗證正確，來源陣列未被變更 |
| `Object.groupBy()` | ES2024 | Chrome 117+ | 已在本機 WebView2 Runtime 157.0.4341.60 上以 V8 執行驗證正確，回傳 null-prototype 物件 |

**NOT VERIFIED**：目標公司 Windows 11 機器實際安裝的 WebView2 Evergreen 執行階段版本，以及在目標發行包上實機運行 `toSorted` / `Object.groupBy` 的結果。以上本機驗證僅代表開發環境，驗收時仍須在目標公司 Windows 11 可攜式發行包上確認。

### 掃描局限

`legacy-scan` 僅覆蓋目錄約 20%（38 指南 / 52 規則）；其餘指南中 `html`/`css`/`accessibility`/`security` 已以 `search` / `retrieve` 補驗（見第 11 節），其餘 (forms/performance/pwa/privacy/built-in-ai 等) 仍未系統性覆驗。

---

## 5. Pi Agent 載入官方 Modern Web Guidance Skill — 現狀與評估

| 項目 | 結果 |
|---|---|
| Pi Agent 預設技能目錄 | `C:/Users/yungtang/.pi/agent/skills` |
| 官方技能實際位置 | `C:/Users/yungtang/.agents/skills/modern-web-guidance` (含 `SKILL.md`、`guides/`，21 個主題) |
| Pi 能否直接載入 | **安裝後可載入**：已以 `pi install C:/Users/yungtang/.agents/skills/modern-web-guidance --local` 安裝至 Pi Agent |
| CLI 是否可執行 | **是**：`npx -y modern-web-guidance@latest --version` 回傳 `1.0.1`，快取命中，可離線重複執行 |

**安裝評估（未擅自變更產品依賴）**：
- 條件：滿足。`pi install` 支援從本地路徑安裝；不需修改 `judicial3` 任何專案相依 (`.csproj` / `package.json` / `pnpm-lock.yaml` 均未動)。
- 風險：極低且可逆。僅在 agent 層新增一個讀取型技能，不觸碰產品建置、執行階段或網路行為。
- 結果：已執行安裝，不阻礙後續工作。
---

## 6. 改善計畫 (P0 / P1 / P2)

本階段僅產出建議，不修改產品程式。所有修改須在隔離分支進行（建議分支：`review/mwg-webui-audit-20261118`），不直接合併 main。

| 優先 | 項目 | 檔案:行 | 建議動作 | 依據 |
|---|---|---|---|---|
| **P0** | 以非變異陣列方法取代拷貝排序 | `app.js:136` | `const sorted = currentCases.toSorted((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));`，刪除 `[...currentCases]` 拷貝。**已提交**於隔離分支 `review/mwg-webui-audit-20261118` (commit d619942)。 | `js/copying-array-methods`；`currentCases` 純陣列、無副作用；行為一致性檢查通過 |
| **P0** | 以 `Object.groupBy()` 取代手動分組迴圈 | `app.js:1013-1015` | `const answersByQuestion = Object.groupBy(currentAnswers, a => a.questionId);`。**已提交**於隔離分支 `review/mwg-webui-audit-20261118` (commit d619942)。 | `js/object-group-by`；同時消除 `__proto__` 原型污染隱患；行為一致性檢查通過 |
| **P1** | 補驗其餘與 UI 相關的指南 | `index.html`, `style.css`, `app.js` | 已以 `search` / `retrieve` 補驗 `html`/`css`/`accessibility`/`security`/`sanitize-untrusted-html`/`trusted-types`/`natural-interactions`，見第 11 節；無須立即變更。 | `legacy-scan` 僅覆蓋約 20% 指南 |
| **P1** | CSP 硬化評估 | `index.html` | 評估是否可移除 `unsafe-inline`、改用 nonce / 外部樣式檔，不破壞現有 CSP 與 WebView2 行為；本階段僅評估，未變更。 | `security` 指南 (`trusted-types`, `sanitize-untrusted-html`) |
| **P2** | WebView2 執行階段版本確認 | — | 本機 WebView2 Runtime 157.0.4341.60 (Chromium 157) 上 `toSorted` / `Object.groupBy` 已驗證正確；目標公司 Windows 11 可攜式發行包實機確認仍為 NOT VERIFIED。 | 第 4 段 NOT VERIFIED |

### 不建議在此階段做的事 (避免違反不可違反的限制)

- 不引入 React / Vue / Electron 或任何新大型框架；
- 不將程式改造成網路服務（CSP `connect-src 'none'` 維持不變）；
- 不修改法律分析、案件流程、法定程序規則、SQLite 資料結構或持久化契約；
- 不變更隱私、內容安全政策或 AI 出站保護；
- 不以「未驗證的新型瀏覽器 API」直接取代現有穩定功能（上述 P0 兩項皆為 ES2023/ES2024 Baseline API，非新型未驗證 API）。

---

## 7. 誤判與不適用項目

| 項目 | 說明 |
|---|---|
| `app.js:969` `.sort()` | 就地排序 `filter()` 產出的新陣列，非「拷貝後排序」，不在規則範圍，**不需改動** |
| `innerHTML` 4 處 | 全部經 `escapeHtml()` 轉義，屬既有安全實作，非 legacy-scan 發現，**不需改動** |
| 掃描未觸及的指南類別 | html/css/accessibility/security 已以 search / retrieve 補驗（見第 11 節）；其餘 (forms/performance/pwa/privacy/built-in-ai 等) 約 80% 規則仍未系統性掃描，列為 P1 探勘，不構成本次發現清單 |
| `app.js` 中未使用 `findLast`/`findLastIndex`/`toReversed` | 無對應程式碼，無發現 |

---

## 8. 預期驗收方式 (後續修改階段)

修改後應在隔離分支上完成，並與修改前比較：

1. **功能**：案件下拉選單排序（依 `updatedAt` 降冪）、問答依 `questionId` 分組顯示、移送書版本清單、問答建立者/過期三態標記等既有行為不變。
2. **WebView2 實際操作**：在目標 Windows 11 可攜式發行包中開啟工作台，確認 IPC 正常、案件載切換無誤。
3. **中文輸入**：全文檢索、問答輸入、批註等中文輸入欄位無遺失、無誤換行。
4. **鍵盤導航**：`Tab` 順序、按鈕焦點、案件選單鍵盤操作維持既有可用性。
5. **效能**：案件列表與問答渲染耗時與修改前相當或更佳（排序與分組層級改動極小，預期無負面）。
6. **安全邊界**：CSP 未放寬、`connect-src 'none'` 維持、`escapeHtml` 仍適用於所有 `innerHTML` 插入點；AI 出站保護與隱私控制不變。
7. **Windows 11 可攜式發行包**：發布包含 `ui/**` 檔案，無新增外部依賴，無開發工具需求。

所有測試須使用**虛構案件資料**。

---

## 9. 尚未驗證的項目 (NOT VERIFIED)

1. 目標公司 Windows 11 機器的完整 Windows 迴歸測試（功能、鍵盤導航、中文輸入、效能、安全邊界、可攜式發行包）；本機僅驗證 WebView2 Runtime 157.0.4341.60 上 `toSorted`/`Object.groupBy` 的 V8 行為，未在目標發行包上實機運行。
2. CSP 硬化（移除 `unsafe-inline`、採用 nonce/`strict-dynamic`）對 `index.html` 內嵌樣式與 `app.js` 內建事件綁定的影響，尚未在實機 WebView2 殼上測試，列為 P1 候選改善而非強制變更。
3. `legacy-scan` 未覆蓋的約 80% 指南規則中，與本 UI 相關的 `html`/`css`/`accessibility`/`security` 已以 `search` / `retrieve` 補驗（見第 11 節），其餘 (forms/performance/pwa/privacy/built-in-ai 等) 仍未系統性覆驗。

---

## 10. 合規聲明

- 本階段已產生審查報告，並在隔離分支 `review/mwg-webui-audit-20261118` 提交兩項 P0 代碼修正 (commit d6199421ca)，其餘建議尚未修改產品程式；工作樹未覆蓋任何既有修改。
- 遵守所有「不可違反的限制」：保留 C#/.NET 10/WebView2 架構；不做網路服務；不引入新框架；不修改法律與持久化契約；不破壞 WebView2 IPC 與安全驗證；不降低 CSP/隱私/AI 出站保護；測試僅用虛構資料。
- 靜態掃描通過 **不等於** 產品驗收通過；驗收須依第 8 段在實機完成。
- 後續程式碼修改須在隔離分支進行，提交報告供審核後，**不直接合併 main**。

---
## 11. 補驗的官方指南結果 (search / retrieve)

對 `legacy-scan` 未覆蓋的約 80% 指南，針對 `ui/` 檔案以 `search` / `retrieve` 補驗，結果如下：

| 指南 ID | 擷取內容摘要 | 對 ui/ 的適用性評估 |
|---|---|---|
| `security` | XSS、CSP、Trusted Types、預防性安全 | `index.html` 已採嚴格 CSP (`default-src 'self'; connect-src 'none'; script-src 'self' 'unsafe-inline'`)、無外部腳本、4 處 `innerHTML` 均經 `escapeHtml()`；評估為符合；移除 `unsafe-inline` 尚未於實機 WebView2 殼測試，列為 P1 |
| `sanitize-untrusted-html` | 原生 Sanitizer API、`setHTML()`、`Document.parseHTML()`，瀏覽器支援有限 (Chrome 146+、Edge 146+) | `ui/` 不顯示使用者產生的 HTML，現有 `escapeHtml()` 已足以處理文字內容插入，不引入 `setHTML`；列為參考，不變更 |
| `trusted-types` | 透過 CSP `require-trusted-types-for 'script'` 與 `trustedTypes.createPolicy` 封鎖危險 DOM sink 的字串賦值 | `index.html` 無 `require-trusted-types-for`；`innerHTML` 4 處皆寫入經轉義的文字；評估為不強制（避免對既有殼造成中斷），列為 P1 候選 |
| `accessibility` | 語義 HTML、焦點管理、Tab 順序、鍵盤處理、焦點指示器、`<dialog>`/`popover` 原生互動 | `index.html` 已有 `<header>`/`<main>`、viewport、所有互動以 `addEventListener` 綁於 `<button>`；未使用 `<dialog>`，modal 以 `hidden` 屬性控制；鍵盤導航需於實機驗收確認 |
| `css` | 級聯、選擇器、設計符號，反對內嵌 `style` 屬性 | `index.html` 有 41 處內嵌 `style=`、`app.js` 透過 `box.style.*` 設定內嵌樣式；評估為現有設計符號體系，重構為 CSS 類別屬 P2，非阻斷 |
| `natural-interactions` | hover/press/focus 回饋、`focus-visible`、不只 hover、點選/輕觸/鍵盤啟動 | `ui/` 用 `<button>` 與 `addEventListener('click')`，鍵盤啟動已透過原生按鈕行為；焦點環樣式需於 `style.css` 實機確認 |

補驗結論：未發現需立即強制變更的項目；`security` 與 `accessibility` 相關建議已納入 P1/P2 改善計畫。

**報告檔**：`product/reports/mwg-webui-audit-20261118.md`（已提交於隔離分支 `review/mwg-webui-audit-20261118`，commit e41edfc）
**代碼修正**：`judicial3-product/src/Judicial3.Desktop/ui/app.js`（已提交於同分支，commit d6199421ca）
**掃描輸出**：`C:/Users/yungtang/AppData/Local/Temp/mwg-legacy-scan-ui.json`
**指南輸出**：`C:/Users/yungtang/AppData/Local/Temp/mwg-guide-*.txt`
