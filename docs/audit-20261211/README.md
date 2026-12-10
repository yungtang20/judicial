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

## 第二階段追加落地（2026-12-11 續，同一分支第二 commit）

不變量修復：I-05 Coverage 存在性/同案守衛；I-07 v16→v17 改 rename-copy-drop 保留舊值＋迴歸測試；
schema v21（7 索引＋`analysis_draft` 狀態轉移 trigger，含 16 處版號斷言同步與 2 處未來版夾具改 22）；
I-06 備份失敗清理＋還原 temp-copy→rename＋sidecar 清理；I-11 移除 10 條不可達派送命令；
I-12 `SaveQuestionMetaBatch` 整批單交易；I-03 synthetic 分支要求宣告資料類別（同步連線探針與測試呼叫）；
I-02 AI clients 改 internal＋`InternalsVisibleTo`（Composition、Ai.Tests）。
效能追加：`case.list` 改 `MAX(recorded_at)` 投影；備份清單雜湊快取＋串流雜湊；`CreateBackup` 不再全讀取長度。
屬性測試擴充：Policy 矩陣 oracle、QuoteLocator 首現、SourceReference 座標三性質、FollowUp/RightsGuard 變形不變三性質、
lint_tw Hypothesis 四性質（`tools/test_lint_tw_property.py`，本地執行）、JS fast-check 覆蓋完整性一性質（300 runs）。
屬性測試中發現並修復真實邊界 bug：`SourceReference.ExtractFrom` 在範圍恰收於文字末尾完整 pair
的高代理項時漏判（見 INVARIANT_REGISTRY 附帶發現）。
刪除候選仍未執行：本階段僅移除 I-11 已不可達的派送項；handler 方法與 A/B/C 候選待逐項核准。

## 第三階段（2026-12-11 續）：刪除全數執行＋剩餘修復

使用者明示全部執行後：追蹤刪除 C1/C2/C3/C5/A5 與 B 類、I-11 handler（見 `DELETION_MANIFEST.md`），
磁碟 A1/A2 送回收桶；I-04 自動遮蔽、I-08 element 守衛、I-09 儲存層守衛、I-10 meta trigger 落地；
EXPLAIN 全查詢走索引；BenchmarkDotNet 專案建立（`benchmarks/Judicial3.Storage.Benchmarks`）。
I-01 經查為 F-03 規格定義行為（未連結問句不受影響），正名不改碼；I-12 跨交易殘留與 I-04 未涵蓋類別明示於各表。
