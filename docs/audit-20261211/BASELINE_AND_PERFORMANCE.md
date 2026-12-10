# 基線與效能計畫（2026-12-11 實測）

## 1. 基線量測（主線實查，非推估）

| 量測項 | 結果 |
|---|---|
| 追蹤程式碼（cs/js/mjs/cjs/py/html/css，`git ls-files`） | 88,150 行／258 檔 |
| 其中 `evaluation/legal-sources/raw/` 法源快照 HTML | 40,804 行（46%，資料非程式，見 DELETION C2） |
| 產品 `src/`（8 專案） | 20,915 行（Desktop 6,622、Legal 5,087、Storage 5,025、Ai 1,738、Application 1,336、Domain 873、Privacy 177、Composition 57） |
| 測試 | 62 檔、416 `[Fact]`＋26 `[Theory]` |
| `dotnet test --no-build` | 28.8s，其中 Storage.Tests 213 項佔 21–23s |
| `CreateNew` 建庫 | 約 47ms/次；逐筆 `AppendSource` 約 9.5ms/筆（每交易 fsync，WAL 已啟） |
| JS 規則引擎 | 全套 Node 測試合計 <1s；15 罪章 `runFromData` 全掃描約 2.7–3.1ms（中位數，5 輪），含重讀檔約 6.2ms |
| SQLite 索引總數 | 全 Storage 僅 6 個顯式索引；`analysis_run(case_id)`、`analysis_element(run_id)`、`analysis_element_quote(element_id)`、`analysis_gap(run_id)` 均無索引 |

## 2. 「100 倍」結論：端到端不成立，子路徑有條件成立

Amdahl：整體加速上限 = 1/((1−p)+p/S)。整體 100× 需可優化路徑佔比 p≥0.99。
主流程受限於 WebView2 啟動（Chromium 程序）、網路 LLM（秒級外部延遲）、
SQLite 每交易 fsync（耐久性下限）——三者皆不可由本機最佳化消除 99%。

可達數量級改善的子路徑（複雜度乘積型，規模越大倍數越高）：

| 子路徑 | 修改前複雜度 | 修改後 | 實測（本輪） |
|---|---|---|---|
| `ListAnalysisRuns` 巢狀 N+1＋全表掃描 | 1+3R+2E 次查詢，逐層全表掃描（近似二次） | 固定 6 次批量查詢 | R=50：74.7→14.1ms（5.3×）；R=200：671.4→52.3ms（12.8×），呈現分岔成長 |
| 逐案全量載入來源只取最後更新時間（`case.list`） | O(N×R×文本) | 兩次索引查詢 `MAX(recorded_at)` | 待量測（Top-3） |
| 批次逐引用全量驗證（`VerifySourceQuote`） | O(引用×版本×文本) | 一次載入字典或單查投影 | 待量測（Top-4） |
| `run_evals` 每案例 spawn Python | 子程序啟動×41 | 行程內 `check_file` | 見 §4（>8× 且由崩潰轉完跑） |

誠實邊界：R=2000 規模下舊版推估 >100× 未實測，不得宣稱。

## 3. Top 10 熱點（靜態證據，未量測者標待量測）

1. **每次突變全量重載**：`ui/app.js:328-401` `reloadCaseDetails` 順序 awaits 約 20 個 DB 呼叫＋全面板渲染。
   量測：`performance.now()` 分段計時。風險：STALE 一致性依賴新鮮 runs/briefs/questions。
2. **`ListAnalysisRuns` N+1**：`SourceStore.Analysis.cs` 原 459-494（本輪已修批量；索引遷移 v21 待做）。
   模板：`ListEvidenceEvents`（`SourceStore.Evidence.cs:145-197`）3 查詢分組。
3. **`case.list` 逐案讀全部來源全文**：`Program.cs:263,374-391` → `Max(recorded_at)` 投影即可。
4. **全量載入只取一筆系列**：`Program.cs:2442-2451`、`SourceStore.cs:631-643`（`VerifySourceQuote` 被逐引用呼叫）。
5. **連線逐操作開關**：`SourceStore.cs:645-653` 每次 `Connect()` 新連線＋`Pooling=false`＋PRAGMA；
   全域僅建庫時設 WAL（`:179`）。改邏輯池化（`Pooling=true` 保留 using）；AI 路徑 `Task.Run` 併發需注意共享連線。
6. **Python 評測管線子程序**：`run_evals.py` 原每案例 spawn（本輪已修）。
7. **檔案清單全量讀檔＋SHA256**：`Program.cs:1577-1591` `ListBackups` 逐備份全讀雜湊；
   `CreateBackup` 備份後再 `ReadAllBytes` 只為取長度（改 `FileInfo.Length` 零風險）。
8. **法源目錄雙重 SHA256**：離線研究每次 `LoadDirectory` 全量 parse＋兩次雜湊；快取失效鍵須涵蓋內容變化，不得放寬 fail-closed。
9. **JS 雙重讀檔系列**：`s14_contract.js:42-47`（本輪已修）；`test.js`／`question_engine.js:13-25` 每次重 parse 全部 15 章；網站 `app.js:198-208` 章節順序預載。
10. **候選/爭點/缺口列表 1+3N、1+2N**：`SourceStore.CandidateOffense.cs:273-290`、`SourceStore.CoreIssue.cs:373-402`；
    `issue_element_link` 主鍵前綴與查詢鍵不對（需索引）。

已做對勿再「最佳化」：`AppendSource` 單交易五連更新、`AcceptAiQuestionBatch` 單交易批次、
桌面端法源快取、字典索引、單趟假名化。

## 4. 本輪已落地（前後數字同量測法：Release、合成資料、5–7 輪中位數）

- `ListAnalysisRuns` 批量化：R=50 74.7→14.1ms；R=200 671.4→52.3ms；輸出 runs/elements/gaps/quotes/facts 計數逐項一致；
  Storage.Tests 213/213 通過。未含索引遷移，故 52ms 仍含逐次 `Connect()` 與全表掃描一次成本。
- `run_evals.py` 行程內 lint：5.53s 處崩潰未完 → 0.68s 跑完全部 41 案例（39 通過、2 既有缺檔 FAIL）。
- `s14_contract.js`：改 `runFromData` 消除雙重讀檔；Node 全套測試通過（21 cases、596 questions、667 audited）。
- 信任邊界視窗淘汰（正確性修正，非效能）：見 INVARIANT_REGISTRY I-11。

## 5. 後續量測紀律（benchmark-checklist）

每項優化合併前必須回答： limiter 是誰（profile 非報告輪）、兩側是否皆 Release 完全體、
是否越過物理上限（bytes/s、fsync 下限）、錯誤計數與輸出正確性、至少 5 輪交錯 A/B 取中位數與範圍、
端到端占比（微觀秒數不得換算整體百分比）。未量測的路徑禁止宣稱倍數。
下一階段工具：BenchmarkDotNet 專案（合成矩陣：案件 1/100/1000、來源版本 1/20/200、runs 0/10/100）、
逐查詢 `EXPLAIN QUERY PLAN`。

## 6. 第二階段追加（2026-12-11 續）

- `case.list`：逐案 `ReadSources` 全量載入改 `GetCaseLastSourceRecordedAt` 的 `MAX(recorded_at)` 投影
  （語義不變：與檔案時間取最大值）。未做大規模前後對照量測，效益待 BenchmarkDotNet 補證。
- schema v21 新增 7 個索引（`analysis_run(case_id)`、`analysis_element(run_id)`、
  `analysis_element_quote(element_id)`、`analysis_gap(run_id)`、`question(case_id)`、
  `answer_record_question_idx`、`evidence_impact(run_id)`），皆 `IF NOT EXISTS`、遷移前備份；
  實際 QUERY PLAN 收益尚未量測，不得據此宣稱倍數。
- 備份清單：`ListBackups` 改串流雜湊＋(路徑,長度,mtime) 快取；`CreateBackup` 取長度改 `FileInfo.Length`。
- `run_evals` 子程序消除（第一階段）後，`lint_tw` 本體仍逐行全掃描 `cite_ok`（allowlist 字典掃描），
  次要項約 2–5 倍潛力，待 Hypothesis 迴歸保護下再優化。

## 7. 第三階段量測（2026-12-11 續）

- EXPLAIN QUERY PLAN（R=200 種子庫，v21）：`ListAnalysisRuns` 六條查詢與 question/answer 查詢
  全部 `SEARCH ... USING INDEX`，無 SCAN（證據：本階段執行輸出）。
- BenchmarkDotNet v0.15.8（ShortRun，`benchmarks/Judicial3.Storage.Benchmarks`，未進 sln）：
  `ListRuns` R=50 Mean 10.24ms（StdDev 0.42ms）、R=200 Mean 30.92ms（StdDev 1.89ms）。
  對照原版手測 R=200 671.4ms，總改善約 21.7×（BDN Mean vs 手測中位數，跨量測法僅供量級參考）。
- 手測同口徑複核：R=200 v21 38.8ms 中位數（7 輪），與 BDN Mean 同量級，互相印證。

## 8. 第四階段追加（2026-12-11 續全數執行）

- Top-4：`VerifySourceQuote` 改單查投影（不再全量載入本案來源逐筆呼叫）。
- Top-10：`ListCandidateOffenses` 改 3 次批量查詢；`ListIssues`/`ListGaps` 改批量分組（主表＋子查詢），逐筆 helper 已刪；v21 補 `candidate_offense_source` 與 `issue_element_link` 索引。
- 未做：Top-1 UI 重載路徑（需介面重構，另案）、Top-5 連線池化（刻意維持 Pooling=false：備份/測試檔案生命週期語意）。

## 9. 第六階段追加：Top-1 UI 並行讀取（2026-12-11 續全數執行）

- `reloadCaseDetails`（`ui/app.js`）約 17 筆獨立唯讀呼叫由逐筆 `await` 改 `Promise.all` 並行發出；
  可選呼叫以 `optional()` 包裝維持舊版預設值語意（候選清單＋歷史一組、全域承辦警員一組）；
  必要呼叫失敗語意不變且不做部分指派（舊版為漸進指派，渲染同樣不執行）。
- `tests/reload-parallel.test.cjs` 以延遲回應的 bridge stub 驗證：同時在飛呼叫 ≥10 筆、
  全部指派正確（含承辦人員 fallback）、必要呼叫失敗時舊狀態完整保留。
- **誠實上限**：桌面宿主 `Program.Receive` 在 WinForms UI 執行緒同步派送訊息，
  並行發出無法突破宿主序列化；JS 端省去的是逐筆等待的往返空隙。
  要再提速需宿主改非同步派送（閱讀型命令走執行緒集區＋`Reply` 跨執行緒），屬另一案的風險變更，本輪刻意不做。
  此前「Top-1 需介面重構」的結論，修正為「JS 並行已落地、宿主序列化為剩餘瓶頸」。
