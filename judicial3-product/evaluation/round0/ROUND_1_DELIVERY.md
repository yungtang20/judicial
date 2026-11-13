# Round 1 交付：AI 分析主線跑通 + verbatim 失敗改善

**日期**：2026-11-10（UTC）｜**分支**：`round1-agnes-provider`（自 `wip/round0-checkpoint` @ `1ec1521`）
**性質**：工程與評測管線改善；法律品質評分仍待逐案人工評（尺規已鎖定、案例已核定）。

## 問題與原因

1. **AI 主線無可用 provider**：judicial3 內建 NVIDIA endpoint 的預設模型 `meta/llama-3.1-70b-instruct` 已 EOL（HTTP 410），`moonshotai/kimi-k2.6` 對本帳戶 404；無法建立 AI 基線。
2. **verbatim 契約失敗**：模型輸出 `basisQuotes` 時出現三類改寫——省略括號補語（GC-06）、引號「」→『』（GC-07）、ASCII 引號替代「」結尾（GC-04）。

## 修改

- 新增 `evaluation/round0/pipeline/run-baseline-v2.mjs`（v1 保留）：
  - provider 改為 Agnes gateway（`AGNES_BASE_URL`，機關出站授權見 APPROVAL_RECORD `PROVISIONAL`，虛構案例測試）。
  - system prompt 增加 5 條 basisQuotes 複製規則（連續字元複製、保留括號/標點/引號原樣、禁止 ASCII 引號、寧短勿失真）。
  - HTTP 429 自動退避重試（≤5 次，尊重 retry-after）。
- 保留 NVIDIA 路徑：`J3_API_KEY`/`NVAPI_KEY` + `J3_MODEL` + `J3_ENDPOINT` 仍可用。

## 改善前後對照（同一批案例、同一評分規則）

| Run | Prompt | Contract-clean | 失敗案例與錯誤類型 |
| --- | --- | --- | --- |
| v1 `07-53-48` | 原始 | 5/7 | GC-06 省略括號補語、GC-07 引號改形（2 案 3 錯） |
| v2 `08-01-45` | +5 條複製規則 | 6/7 | GC-04 ASCII 引號（1 案 1 錯） |
| v2 `08-12-53` | +禁止 ASCII 引號 | 6/7 | GC-01 加字（「某」→「某一」，隨機性） |

- 錯誤總數 3 → 1 → 1；引號類錯誤（3 起）在 v2 後**歸零**。
- 殘餘錯誤屬模型隨機性改寫（新增一個字），非系統性規則缺失；validator 逐字檢查有效攔截。

## 原始法源與測試證據

- 案例：`GOLD_CASES_v1.0.json`（已核定，SHA-256 `72c52591…`）。
- 契約驗證：與 C# `AnalysisContract.Validate` 同構（requiresHumanReview=true、1–4 候選、status 三值、basisQuotes 逐字）。
- 原始輸出：`evaluation/round0/runs/<ts>/`（input/raw/result/summary 全保留，input/output SHA-256 記錄）。
- Rate limit：Agnes 免費層有限流；v2 管線已自動退避，未繞過。

## Reviewer 結果

- 架構不變：無 C# 程式碼修改，管線為評測工具，不改動 Desktop/Ai 層。
- 未宣稱法律品質：尚未逐案評分（候選罪名命中、要件覆蓋等需人工依鎖定尺規判定）。

## 下一輪優先問題

1. **逐案品質評分**：以鎖定尺規對 v2 run 輸出評分（特別檢查 GC-04 犯罪嫌疑不明案是否被模型錯誤定罪、GC-03 證據矛盾案是否忽視有利事實）。
2. verbatim 殘餘隨機失敗：考慮 validator 端「歸一化後比對」或「失敗重試一次」，但不放寬逐字標準（捏造防護為核心安全設計）。
3. C# 端對應：若決定 Agnes 為正式 provider，`NvidiaClient` 白名單需延伸或新增 `AgnesClient`（本次未動，避免未經 A/B 的產品變更）。
