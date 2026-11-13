# 缺陷 06-02：無 AI 設定時 AI 指令回報通用錯誤（未出站訊息被遮蔽）

**類別**：錯誤訊息正確性／可理解性（非安全缺陷）
**嚴重度**：中（使用者無法得知「尚未設定 API Key」；AI 設定面板首次開啟即失敗）
**狀態**：**FIXED**（主線 2026-11-11 核定採建議修法一：`AiProvider`/`AiModel`/`unit` getter 對缺失鍵 try/catch 回預設；零安裝 ZI-07~09 即因此缺陷失敗，修復後重跑）
**發現方式**：票 06 Phase 3 退出 E2E 的「AI 不可用（無 Key）」情境＋CDP 直接呼叫比對

## 位置

- `src/Judicial3.Storage/SourceStore.cs` `GetSystemSetting`：找不到設定時 `throw new KeyNotFoundException($"System setting '{key}' not found.")`（非回傳 null）。
- `src/Judicial3.Desktop/Program.cs` `AiProvider` / `AiModel`（getter）：直接呼叫 `cases!.GetSystemSetting("ai_provider")`，未處理「尚未設定」。

## 重現（虛構資料，全新資料資料夾、無 Key）

```
call('ai.get_settings', {})                                   → ERR: 命令無效、資料已變更或作業失敗；請重新載入後確認。
call('analysis.generate', {caseId, revision:1, text:…})       → ERR: 同上（通用訊息）
```

UI 行為：「AI 生成分析草稿」按下後狀態列顯示「生成失敗：命令無效、資料已變更或作業失敗…」；「AI 設定」面板載入時顯示「讀取 AI 設定失敗」。

## 影響

- 期待訊息是 `尚未設定 API Key；請先在 AI 設定儲存 Key。`（`GenerateAnalysisAsync` 內已有此檢查），但它在 `AiProvider`／`AiModel` 之後才執行，永遠到不了。
- 同一原因使 `ai.get_settings`、`ai.test_connection` 在「尚未儲存任何 AI 設定」的新環境一律失敗 → 首次設定流程對使用者不透明。
- 安全面無虞：無 Key 時未建立 HttpClient、未出站、未產生任何分析草稿（E2E 觀察：`analysis-drafts-container` 空）。

## 建議修法（待核定）

`AiProvider`／`AiModel` 改用不擲回的讀取（例：`ListSystemSettings()` 查表或 `GetSystemSetting` 包 try/catch 回 null）；或讓 `GetSystemSetting` 對缺失鍵回傳 null 並修正其他呼叫端。任一皆為小改動，但涉及 `Program.cs` 與可能的 API 語意變更，需主線決定。

## 驗證（現況）

`.audit/phase3-exit-e2e-20261111/evidence-ai-unavailable.json` → `steps[ai-generate-analysis].detail` 與 `findings[]`（本缺陷以 FINDING 記錄，未阻斷 R-20 其餘鏈路）。
