# 票 05：UI 時序 flake 根因與修正紀錄

- 日期：2026-11-11
- 票號：`.scratch/surgical-refactor/issues/05-ui-timing-stability.md`
- 變更檔案：`tools/Judicial3.UiHarness/Program.cs`、`tools/check-desktop.ps1`、`tools/capture-desktop.ps1`（第三項經主線 2026-11-11 延伸授權：同類修復）
- 產品檔案：**未修改**（判斷理由見「產品判斷」）
- 驗證狀態：**NOT RUN（Agent 未執行）**。依票冊分工，驗收由主線執行「連續 3 次 PASS」；本紀錄只記載根因與修正內容，不宣稱通過。

## 症狀（原始證據，原文保留）

| 來源 | 症狀 |
| --- | --- |
| `evaluation/round0/ROUND_0_BASELINE.md:49` | UiHarness：PASS（第二次）／FAIL（第一次，持久化步驟）；「按鈕 `開啟` 於 UI 中不存在（app.js 為自動開啟 `selectAndOpenCase(sorted[0])`），疑為首次時序問題」 |
| `evaluation/round0/ROUND_0_BASELINE.md:56` | check-desktop.ps1：FAIL「WebView2 內容未在 20 秒內就緒」；「重跑 UiHarness 通過，顯示為不穩定等待而非功能缺陷」 |

「首次失敗、重跑通過」兩處同時出現，指向等待條件而非功能缺陷。

## 根因（逐項，附證據；行號為修正前 `HEAD` 內容）

1. **固定等待＋單次 20 秒上限 vs 冷啟動**
   舊 `tools/Judicial3.UiHarness/Program.cs:290-311`（`WaitForReady`：40 次 × `Thread.Sleep(500)`）與舊 `tools/check-desktop.ps1:99-100`（`Find-Step $p @{ Type='Edit'; Match='案情輸入' } 40`；訊息「WebView2 內容未在 20 秒內就緒」）都是「固定次數 × 固定 sleep × 單次上限」。首次冷啟動（.NET 載入、WebView2 首次建立 user data folder、`--force-renderer-accessibility`）超過 20 秒即失敗，第二次因快取變快而通過——完全符合基線記錄的「首跑 FAIL／重跑 PASS」形狀。
2. **UiHarness 步驟引用已移除的控制項，且包含比對會誤觸其他控制項**
   舊 `Program.cs:107-109`：`Click(proc2, "開啟")`，以「名稱包含」比對。現行 UI 已無該按鈕（自動開啟：`src/Judicial3.Desktop/ui/app.js:134-135` `loadOverviewCases` → `selectAndOpenCase(sorted[0])`），包含比對只能命中：
   - `src/Judicial3.Desktop/ui/index.html:122`「📂 開啟資料夾」→ 觸發 `case.open_folder`（`src/Judicial3.Desktop/Program.cs:402-413` 以 explorer.exe 開啟資料夾），或
   - `index.html:55` 的說明段落「請從案件總覽開啟一個案件…」→ 舊 `Click` 的 fallback 以滑鼠座標盲點擊（命中位置取決於版面，屬不確定行為）。
3. **UiHarness 控制項名稱過期（工具落後於 UI 改名）**
   舊 `Program.cs:43,52`（`FindTextarea(proc, "追加虛構案情")`）與 `:60`（`Click(proc, "追加來源紀錄")`）對應的是舊 UI；現行 UI 為 `案情輸入`（`src/Judicial3.Desktop/ui/index.html:149`）與 `保存案情`（同檔 `:150`）。已建置的 `src/Judicial3.Desktop/bin/Debug/net10.0-windows/ui/index.html`（2026-11-09 版）同樣只有新名稱（`案情輸入` ×4、`追加虛構案情` ×0）→ 該版 harness 對現行 UI 必定失敗（`FindTextarea` 20 次 × 300ms 逾時）。
4. **步驟順序依賴未以狀態等待**
   `保存案情`（`app.js:793-806`）與 `加入人物`（`app.js:813-827`）在 `if (!selectedCase) return;` 之下，必須「案件已開啟」才會生效。舊流程以固定 sleep（300／800／1500ms）猜測案件已開啟，未等待可觀察狀態（`case-display-name` 出現案件編號），因此慢速機器會靜默跳過追加步驟，再由後續斷言以逾時失敗呈現。
5. **`capture-desktop.ps1` 同一類固定等待**
   `tools/capture-desktop.ps1`（修正前）：`Start-Sleep -Seconds 8` 後才讀 `MainWindowHandle`，未就緒即 `throw '找不到程式視窗。'`。冷啟動超過 8 秒即失敗，且錯誤訊息把「還沒渲染完」誤導為「找不到視窗」。此檔經主線延伸授權一併修正。

6. **（次要）盲點擊 fallback 會掩蓋缺陷**
   舊 `Program.cs` 在 InvokePattern 不可用時改用 `SetCursorPos`＋`mouse_event` 點擊座標，可能點到其他控制項，使失敗原因失真（同時會移動使用者實體游標）。

## 產品判斷（為何未修改產品）

- 產品端自動開啟是確定性的：`app.js:134-135` 於啟動時以 `updatedAt` 排序取最近案件自動開啟；驗證用的 temp 資料目錄只有一個案件，不存在歧義。
- 產品端的兩個 MessageBox（`src/Judicial3.Desktop/Program.cs:24`「程式已開啟。」單一實例鎖、`:96`「啟動失敗」初始化失敗）都是正確的 fail-closed 行為；問題在於工具把它們當成「畫面還沒好」而空轉到逾時。修正方式為工具端立即辨識並回報其訊息。
- 因此本票根因落在驗證工具，`src/Judicial3.Desktop/**` 未變更。

## 修正內容

`tools/Judicial3.UiHarness/Program.cs`（等待層重寫）
- 新增狀態驅動等待 `WaitFor<T>`／`WaitForElement`／`WaitForCaseDisplay`（`Program.cs:116-150`）：輪詢間隔 150ms（`:20`），上限 `JUDICIAL3_UI_READY_TIMEOUT_MS`（預設 90000ms，`:24`）與 `JUDICIAL3_UI_ACTION_TIMEOUT_MS`（預設 30000ms，`:25`）。固定 `Thread.Sleep` 不再作為等待手段。
- 就緒條件＝「建立案件」按鈕出現且可用（`:146-150`），取代舊單次 20 秒檢查。
- 按下「建立」後等待 `case-display-name` 顯示「名稱（案件編號）」才操作輸入框（`:72`），消除順序競態。
- 持久化步驟不再點擊「開啟」：等待同一 `caseId` 自動開啟後驗證讀回（`:98`）。
- 失敗早期偵測：程序提前結束或出現已知 MessageBox 標題（`Judicial3 開發測試版`／`啟動失敗`）立即失敗並附對話框文字（`:326-380`）。
- 程序生命週期狀態驅動：關閉後等待 `Judicial3.Desktop` 程序數歸零才開下一輪（`:276-320`），消除單一實例鎖競態。
- 移除滑鼠座標盲點擊：無 InvokePattern 即失敗（`:181-190`）。
- 明確指定但不存在的 EXE 直接失敗（`:219-226`），不再靜默改用搜尋到的其他 EXE（fail-closed）。

`tools/check-desktop.ps1`
- 新增 `-TimeoutSeconds`（預設 60，`:3`）；所有等待改為 `Wait-Step`／`Wait-StepValue`／`Wait-OpenCase`／`Wait-NoDesktopProcess` 狀態輪詢（150ms，`:17`）。
- 就緒檢查＝第一個可操作控制項（建立案件按鈕）出現（`:211-215`），取代固定 800ms sleep 與「20 秒單次」上限。
- 建案後等案件開啟再操作（`:264`），修正「先寫文字框、後開案」的順序競態；第二輪等待同一 `caseId` 自動開啟（`:273`），不再依賴已移除的「開啟」按鈕。
- 觸發／寫入前重新取得「目前」元素（`:150,156`）；單一元素失效不中斷整棵樹掃描（`Find-StepOnce`，`:98-112`）；寫入後以輪詢確認讀回值（`:127-142`）。
- 阻擋對話框與程序提前結束立即回報（`:64-96`）；程序結束改為狀態輪詢（`:201-231`）。
- 負向情境保留 fail-closed：`Test-Path -PathType Leaf` 不通過即 `FAIL: 找不到桌面程式：…` 並 `exit 1`（`:28-31`）。

`tools/capture-desktop.ps1`（延伸授權項）
- 新增 `-TimeoutSeconds`（預設 60）；`Start-Sleep -Seconds 8` 改為 `Wait-MainWindowReady` 狀態輪詢（150ms）：等主視窗出現**且** WebView2 內容已渲染（與 check-desktop 同一就緒條件：`建立案件` 按鈕出現），逾時訊息改為「WebView2 內容未在 N 秒內就緒（或找不到程式視窗）」。
- 程式提前結束或出現已知 MessageBox 立即失敗並附訊息，不再讓截圖工具把阻擋對話框誤判為「找不到視窗」。
- 未就緒時不再截圖（避免產出白畫面證據）。
- missing exe：`Test-Path -PathType Leaf` 不通過即 `FAIL: 找不到桌面程式：…` 並 `exit 1`；輸出檔已存在仍拒絕覆蓋。

## 重跑指令（主線驗收用）

```powershell
# UiHarness：連續 3 次（含建案→追加來源→渲染→重啟持久化）
1..3 | ForEach-Object { dotnet run --project tools/Judicial3.UiHarness; if ($LASTEXITCODE -ne 0) { break } }

# check-desktop：Debug 連續 3 次
1..3 | ForEach-Object { pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\src\Judicial3.Desktop\bin\Debug\net10.0-windows\Judicial3.Desktop.exe; if ($LASTEXITCODE -ne 0) { break } }

# check-desktop：Release（發行包）連續 3 次
1..3 | ForEach-Object { pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\artifacts\desktop\Judicial3.Desktop.exe; if ($LASTEXITCODE -ne 0) { break } }

# 負向：missing exe 必須 fail-closed exit=1
pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\nonexistent\Judicial3.Desktop.exe
$LASTEXITCODE   # 期待 1

# 截圖工具（延伸授權項）：狀態驅動就緒後才截圖，冷啟動慢時不再失敗
pwsh -NoProfile -File tools/capture-desktop.ps1 -ExePath .\src\Judicial3.Desktop\bin\Debug\net10.0-windows\Judicial3.Desktop.exe -OutputPath "$env:TEMP\judicial3-capture.png"
```

備註：`-TimeoutSeconds` 與兩個 `JUDICIAL3_UI_*_TIMEOUT_MS` 只調整「狀態一直未達成」時的上限，不放寬任何斷言；逾時一律以 `exit=1` 結束。

## 主線整合後的補充根因（2026-11-11，整合驗證時發現）

票 05 的根因分析在整合驗證時被推翻一項：UiHarness/check-desktop 的「首跑 FAIL／重跑 PASS」**不是**時序問題，而是產品 JS 頂層 ReferenceError：

- `src/Judicial3.Desktop/ui/app.js:1208`（修正前）在 `initEventListeners()` 函式**外**呼叫 `initBriefEditing()`，該函式從未定義（2026-11-10 17:17 wip checkpoint `1b6a7a2` 引入）。
- 頂層 ReferenceError 使**整個 script 後半不執行**：`window error` handler、`unhandledrejection` handler、`DOMContentLoaded` listener 都未註冊——因此既無錯誤提示、也無任何 `postMessage`，WebView2 只渲染靜態 HTML（header 可見、`view-case` 永遠 hidden）。
- 症狀被誤讀為「等待不足」：重跑 PASS 其實是當時工作樹 app.js 尚未含此缺陷（缺陷 11-10 17:17 才進 commit；11-08/11-09 的 PASS 跑的是舊版）。
- 診斷方法：Desktop Receive 加來源日誌（0 訊息）→ index.html 注入 debug script 證實 `crypto.randomUUID`／`chrome.webview` 正常、postMessage 可達 Receive → node 靜態執行 app.js 找出頂層 ReferenceError。
- 修正：刪除 `initBriefEditing();` 迷失呼叫（其 TPL_FIELDS 處理本就在 `initEventListeners` 內，`btn-reset-brief-templates` 用的 `TPL_FIELDS` 同層可用）＋補回被吃掉的函式結尾 `}`。
- 驗證（主線實測）：UiHarness 3/3 PASS、check-desktop Debug 3/3 PASS、負向 missing-exe exit=1。
- 教訓：工具層等待修復前，先證明「同版本代碼曾 PASS」；11-08 的 PASS 證據對應的是不同版本的 app.js。
2026-11-11 票06 授權決策：恢復條陳兩條 UI 接線（btn-save-brief → brief.add+自動確認、btn-export-brief-docx → 既有 handler）。根因非票05誤刪——1b6a7a2 wip 從未含 brief.add 接線；11-09 integration 紀錄宣稱的「條陳/Word 接線」實際只完成了後端，前端按鈕/handler 於 UI 重構中失配。主線授權最小 diff 恢復。
