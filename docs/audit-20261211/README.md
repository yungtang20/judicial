# 2026-12-11 專案深審：效能／減法／屬性測試／不變量

基線：`judicial/` HEAD `05a28bfc`（`main` 與 origin 同步、工作樹乾淨，實查）。
執行載體：隔離 worktree `agent/perf-invariants-20261211`（本目錄所在分支）；
D 槽主工作樹全程未更動。本輪**未刪除任何檔案**；刪除候選見 `DELETION_CANDIDATES.md`，
逐項待使用者核准。

## 方法與工具（四個子代理並行＋主線實測）

| 問題 | 方法 | 工具 |
|---|---|---|
| 1. 提速 100 倍 | 靜態熱點盤點＋合成資料實測＋Amdahl 上限檢驗 | BenchmarkDotNet（待引入）、`EXPLAIN QUERY PLAN`、`dotnet-trace`、`node --cpu-prof`、`python -m cProfile`、benchmark-checklist 驗證紀律 |
| 2. 刪一半程式碼庫 | 追蹤/磁碟雙口徑量測、引用圖核對（sln/csproj/grep）、MD5 重複複本分組 | `git ls-files`、PowerShell/Python 量測腳本、blast-radius 安全論證 |
| 3. Bug→屬性測試 | `DEFECT_REGISTER.md`／`GAP_REGISTER.json`／`git log --grep=fix`（160 筆）逐筆對照現有測試行號 | FsCheck（C#，本輪已引入 PoC）、fast-check（JS，待引入）、Hypothesis（Python，待引入） |
| 4. 隱含不變量 | 由 `CONTRACTS.md`／`DATA_MODEL.md`／`SECURITY.md` 與原始碼提煉 12 條，逐條給守衛證據與反例序列 | FsCheck 序列屬性、TLA+/Alloy 小模型（併發/原子性，待建）、SQLite trigger 盤點 |

## 文件索引

- `BASELINE_AND_PERFORMANCE.md`：實測基線、倍數結論、Top 10 熱點、本輪已落地修正與前後數字。
- `INVARIANT_REGISTRY.md`：12 條不變量登記、反例、修復提案、工具選型。
- `BUG_TO_PROPERTY_MAP.md`：已修 Bug 分類對照、P0 無測試項、屬性化推行順序、僅適合 golden 者。
- `DELETION_CANDIDATES.md`：分母定義結論、A/B/C 候選清單（LOC 與證據）、核准流程。

## 本輪實際落地（僅非刪除項，皆在隔離分支）

1. `SourceStore.ListAnalysisRuns` 改批量查詢（5 次固定往返）：R=50 實測 74.7ms→14.1ms（5.3×）；
   R=200 實測 671.4ms→52.3ms（12.8×），輸出計數逐項一致。索引遷移（v21）屬下一階段。
2. JS `s14_contract.js` 改用 `runFromData`，消除三份 JSON 的雙重讀檔解析。
3. Python `run_evals.py` 改行程內 lint（allowlist 只載入一次）：原於第 6 秒前因缺檔案例崩潰未完，
   改後 0.68 秒跑完全部 41 案例（39 通過、2 既有缺檔失敗，見下）。
4. 信任邊界活性修正（I-11）：requestId 視窗滿載時淘汰舊 id 不再永久拒絕新訊息，並更新原編碼錯誤行為的測試。
5. FsCheck 3.6.0 引入 `Judicial3.Privacy.Tests`，新增 3 條屬性測試（往返恆等／不外洩、歧義實體拒絕、跨案拒絕）。

## 審計中發現的既有缺陷（未在本輪修復內容面，僅記錄）

- `Legal-Skills-Taiwan/evals/cases/` 41 案例中 2 案例引用的技能檔不存在
  （`taiwan-criminal-element-baseline`、`taiwan-criminal-element-verification`），
  導致原 `run_evals.py` 以 `FileNotFoundError` 崩潰。本輪僅改為逐案 FAIL 續跑；
  補檔屬技能內容工作，未代為建立。
- 案例數文件落差：`AGENTS.md` 稱 39 筆、實測 41 案例 YAML（主線量測）。
