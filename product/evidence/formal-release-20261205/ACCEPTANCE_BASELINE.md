# 2026-12-06 工程驗收基線

本文件記錄目前提交與可重跑證據。`product/ACCEPTANCE.md` 保留 2026-11-14 的歷史契約與舊結果，不描述目前版本。

## 版本與範圍

| 項目 | 值 |
| --- | --- |
| 產品程式基線 | `5c54795b40fd2f4a98494f0a4d3dc533b2935438` |
| 乾淨重現證據提交 | `3264faa5326038fb7ae49cc981a4f0dc304d656a` |
| 後續缺口登錄提交 | `77fac8b96c85baae8708dc07c9b87561d3308246` |
| 作業系統 | Windows 10.0.26200 x64 |
| .NET SDK／Runtime | 10.0.403／10.0.14 |
| WebView2 Runtime | 158.0.4370.61 |
| 測試資料 | 完全虛構資料 |
| 法律結論 | `WITHHELD` |
| 正式發布 | `NOT_READY` |

本基線涵蓋工程測試、實機 Desktop 操作、Provider 外傳、零安裝及備份還原。法律審查、獨立安全審查、目標機關環境與正式勤務核准不在已完成範圍內。

## 可重跑結果

| 檢查 | 結果 | 證據（repo 根目錄相對路徑） |
| --- | --- | --- |
| AI 單元與提示契約 | 166/166 PASS | `product/evidence/formal-release-20261205/final-v29-ai-tests.log` |
| Node UI 行為 | 20/20 PASS | `product/evidence/formal-release-20261205/final-v29-ui-tests.log` |
| 生成／阻止兩類評分 | 生成 6/6、阻止 3/3；完整分析消融 H=100 | `candidate-selection-two-axis/ANALYSIS_GENERATION_BLOCKING_SCORES.json` |
| Python golden 對照 | 16 要件、7 問句、揭露追溯；程序 3＋5、警權 8＋7；Legal 214 項 PASS | `final-police-python-golden-legal-tests.log`、`../../../judicial3-product/tests/Judicial3.Legal.Tests/Fixtures/` |
| 追問守門與持久化 | 身分轉換、有利證據、誘導問句反例；Legal 218、Storage 212 項 PASS | `final-followup-rights-tests.log` |
| 原工作樹完整 Phase4 | PASS；同版本另有一次 Provider 空 JSON FAIL | `phase4-v29-pro-r2.log`、`phase4-v29-pro.log` |
| 乾淨 checkout 建置與 Phase4 | PASS | `clean-v29-build.log`、`phase4-clean-v29.log` |
| GATE-09 獨立審查 | Architecture 39、Desktop 離線研究 14 項 PASS | `GATE09_INDEPENDENT_REVIEW.md`、`offline-research-gate09-final.json` |
| GAP-044 安全審查 | Ai 166、法源權威 3、Storage 213 項 PASS；未核對項次不升格 | `GAP044_SECURITY_REVIEW.md`、`gap044-security-tests.log` |
| GAP-025 工程審查 | Legal 219、Architecture 40 項 PASS；六態分離，法律核定中 | `GAP025_EVIDENCE_STATE_REVIEW.md`、`gap025-evidence-state-tests.log` |
| GAP-041 精度審查 | Legal 220、Architecture 40 項 PASS；209 筆降準，非 GATE-01 PASS | `GAP041_SOURCE_PRECISION_REVIEW.md`、`gap041-source-precision-tests.log` |
| GAP-018 洗錢子集 | Legal 221、Architecture 40 項 PASS；6 筆施行日，GAP-018 仍 OPEN | `GAP018_MONEY_LAUNDERING_REVIEW.md`、`gap018-money-laundering-tests.log` |
| GAP-018 採驗子集 | Legal 222、Architecture 40 項 PASS；3 筆公布日，施行日未核實 | `GAP018_URINE_ARTICLES_REVIEW.md`、`gap018-urine-articles-tests.log` |
| GAP-018 憲判子集 | 官方全文與 MCP 主文一致；過渡效力未核定 | `../GAP018_CONST_111_16_REVIEW.md` |
| R-12 來源座標 | 4 段 revision 1 引文均可反切原文 | `r12-v29-source-binding-validation.json` |
| 零安裝 | 9/9 PASS；ZI-08／09 由 Phase3 CDP 驗證 | `zero-install-v29/zero-install-evidence.json` |
| 備份還原 | 16/16 PASS；schema v21、雜湊與完整性一致 | `restore-v29/restore-evidence.json` |

乾淨 checkout 從產品程式基線建立 detached worktree，重新執行 `dotnet restore`、測試、publish、UiHarness restore/build 與完整 Phase4。未沿用原工作樹的建置產物。

## Gate 狀態

狀態權威為 `PROGRESS.json`，通過條件權威為 `ACCEPTANCE_CRITERIA.json`。

| Gate | 狀態 | 目前限制 |
| --- | --- | --- |
| GATE-01 官方法源 | PARTIAL | 原文字元比對、行為時適用性與法律審查未完成。 |
| GATE-02 模型介接 | PASS | Agnes 合成資料實測與完整 Phase4 已通過；Provider 仍可能回傳無效內容，系統會拒收。 |
| GATE-03 法律分析 | PARTIAL | 工程追溯已驗證，法律審查未完成。 |
| GATE-04 智慧問句 | PARTIAL | 中立性與程序風險仍需法律審查。 |
| GATE-05 動態追問 | PARTIAL | 法律審查與核定案例驗收未完成。 |
| GATE-06 證據與程序 | PARTIAL | 詞義、時點與程序核定未完成。 |
| GATE-07 法源更新 | PARTIAL | 官方端點、版本適用性與人工核對未完成。 |
| GATE-08 安全與外傳 | PARTIAL | 獨立安全審查與正式勤務核准未完成。 |
| GATE-09 主程式整合 | PASS | 非實作者四項契約審查與目前 commit E2E 均通過；fail-open 限制另列。 |
| GATE-10 端到端 | PARTIAL | 本機 Phase4 與還原已通過；目標環境與完整指定操作鏈未驗收。 |
| GATE-11 可移植性 | PARTIAL | self-contained 與零安裝已通過；指定機關安裝、政策與回滾未驗證。 |
| GATE-12 獨立驗證 | NOT_RUN | 非實作者重跑、P0 關閉及分層簽認未完成。 |

## 未驗證與接受狀態

- `GAP-016`：法律、安全與正式勤務審查維持 `BLOCKED_HUMAN_REVIEW`。
- `GAP-022`、`GAP-024`：P0 缺口尚未全部關閉，GATE-12 不得通過。GAP-044 已完成工程安全審查，Desktop UI 與法律核定仍分開。
- 公司機 AppLocker、SmartScreen、Word、USB 或內部共用搬入、指定資料夾權限與回滾均未驗證。
- Provider 空 JSON、漏引文或改寫引文時，`AnalysisContract` 會拒收。一次 Phase4 PASS 不代表 Provider 每次都能產生可用輸出。
- `LegalSourceCatalog.Empty` 在 manifest 缺失時不阻斷本機作業，所有引用只標未核驗。這是 fail-open 可用性選擇，不是法源核驗或 fail-closed 證明。
- 本基線的接受狀態為 `NOT_ACCEPTED`。工程測試通過不等於法律品質或正式勤務核准。

## 重跑入口

```powershell
cd judicial3-product
dotnet restore Judicial3.sln --nologo
dotnet test tests/Judicial3.Ai.Tests/Judicial3.Ai.Tests.csproj -c Release --no-restore --nologo
node --test tests/ai-preview-ui.test.cjs tests/analysis-runs-ui.test.cjs tests/followup-ui.test.cjs tests/modern-web-p0.test.cjs tests/brief-ui.test.cjs
pwsh tools/verify-zero-install.ps1 -DesktopFolder <publish-folder> -EvidenceDirectory <evidence-directory>
pwsh tools/verify-backup-restore.ps1 -EvidenceDirectory <evidence-directory>
```

Phase4 只能使用完全虛構資料與已授權 Provider。每次外傳都須重新預覽並明確確認，不得啟用自動重試或改用未核准 Provider。
