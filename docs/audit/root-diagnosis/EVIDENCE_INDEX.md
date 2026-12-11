# EVIDENCE_INDEX.md — 原始驗證證據索引

**診斷日期**：2026-12-03  
**基準 Commit**：`37a544c` (main)，`origin/main` 落後 3 個 commit，工作樹有 32 個未提交檔案  
**驗證指令**：`dotnet build Judicial3.sln -c Release --nologo`、`dotnet test Judicial3.sln -c Release --nologo`、`git status -sb`、`git log --oneline -5`

## 1. 建置與測試證據

| 項目 | 內容 | SHA-256 |
|---|---|---|
| 建置輸出 | `dotnet build` 成功，0 錯誤，1 個 WindowsBase 版本警告 (Judicial3.Architecture.Tests) | (command output) |
| 測試結果 | 492 測試全部通過，0 失敗；8 個專案 | (command output) |
| 方案檔 | `judicial3-product/Judicial3.sln` (20 個專案) | `c10b85d2badebe74e4ce4afc70607f8c2c0f74380eee01aa6b451267e1b2090f` |

測試明細：Judicial3.Ai.Tests 138、Judicial3.Architecture.Tests 21、Judicial3.Domain.Tests 12、Judicial3.Legal.Tests 131、Judicial3.Privacy.Tests 15、Judicial3.SourceCheck 6、Judicial3.Storage.Tests 206、Judicial3.TemplateCheck.Tests 6。

## 2. Git 狀態證據

| 項目 | 內容 |
|---|---|
| 目前分支 | `main`，`git log --oneline -5` 首筆 `37a544c feat(tw-legal-skills): 依真實判決修正 skill 與實務出入（票 #50）` |
| 遠端 | `origin https://github.com/yungtang20/judicial1.git` |
| 狀態 | `main...origin/main [ahead 3]`；32 個檔案未提交 (`git status -sb`) |
| 未提交檔案 | `.gitignore`、`AGENTS.md`、`Legal-Skills-Taiwan/docs/TW-LAW-SOURCES.md`、`README.md`、`judicial3-product/` 各專案與測試專案 (32 個，詳見 `git status` 輸出) |

## 3. 法律 Skill 與知識庫證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `legal-skill/SKILL.md` | 技能行為準則與主程式整合規範 | `28c57cd7030b67097a6856e1b73b5d68de382f24dafb929841cdca652c9c79ec` |
| `legal-skill/AGENT_TASKS.json` | LEGAL_SKILL_AGENT 任務清單 (LEGAL-000…004) | `535ca8b05581d91a97c0417eeef5e3eb1397ba966931043531d45becc27e65eb` |
| `legal-skill/MIGRATION.json` | Python → C# 遷移對照 (P0–P4) | `e29af28d67337d688ebdb673d330db174a8f34f837e962d51736b56f1cfd317` |
| `legal-skill/knowledge/public/PROVENANCE.json` | 公開法源快照 provenance (snapshot_date 2026-11-30，10 個來源目錄) | `db9f5ce984af5c77655865642bc635f49b216462f666f0a1f80cb6f23e36c32e` |
| `legal-skill/knowledge/public/police_coverage_map.json` | 警察流程涵蓋圖 (12 items, 10 provided, 2 pending) | (未單獨雜湊，見 PROVENANCE) |

## 4. 主程式證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `judicial3-product/src/Judicial3.Desktop/Program.cs` | Workbench + WebView2 + 40+ 命令 + AI 兩步出站 | `bb0b74fe5c21a00838e960c1a36e62025d12eb614a18b923e3b6e14eeabfde8f` |
| `judicial3-product/src/Judicial3.Desktop/ui/app.js` | UI 呼叫與渲染邏輯 | `f247ea44b0b2a85a73250bbdcb73bb79028671f1ef230aa5c376ab9b77125419` |
| `judicial3-product/src/Judicial3.Desktop/ui/index.html` | UI 結構 (3 頁籤 + 3 模態視窗) | `55840c6491bfa1c153e6c5fa24c92a8a640e8cad61a2ecf35337b1b0278b4362` |
| `judicial3-product/src/Judicial3.Desktop/ui/style.css` | UI 樣式 | `2d1a07a7cb0040e1f570d163f43d794f3df74b80ae22040c5825943fc5f46068` |
| `judicial3-product/src/Judicial3.Application/CaseApplication.cs` | 應用層契約 (ICaseStore, FollowUp, 分析 run) | `4288af340fa68a922e3f8599dc00c8ca445933e167708902758e54bdda5a8c90` |
| `judicial3-product/src/Judicial3.Composition/CaseHost.cs` | 組裝根，BuildAiGateway | `ac767849030494655274624a440c73079d436fb39c9893d8c2ce8ee3bd129cb4` |

## 5. AI / 法律分析證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `judicial3-product/src/Judicial3.Ai/AiGateway.cs` | AI 出站唯一協調入口；兩步預覽+確認；EnsureApiKey | `4e7aca46b4deb93281b74388976d4bfc8e67b7fae9670302c3d384019e2a1a6b` |
| `judicial3-product/src/Judicial3.Ai/AiContracts.cs` | AiException / AnalysisContract / 結構化記錄 | `87a5ec857f88f5bc250cc3d56086039755f0a19afb2093b6afa022909abc60ce` |
| `judicial3-product/src/Judicial3.Ai/AnalysisRuleSet.cs` | 分析 prompt 規則 (analysis-prompt-v3) | `fe34429fcd329a8cb36dec8476c4d3ae0095d0f52693ba627c0a7b9b69ad2ef9` |
| `judicial3-product/src/Judicial3.Ai/QuestionPrompt.cs` | 智慧問句草稿產生 | `dc844e47a4173396818aed8b54c9ecdaf3d0124532752b277e1177e766fb2a` |
| `judicial3-product/src/Judicial3.Ai/GeminiClient.cs` | Gemini provider 適配器 | `5b47f72f47b36a3946cf9d205c83fb8e5bd5af82de05c4e6eb5816384019e2a1b3` |
| `judicial3-product/src/Judicial3.Ai/NvidiaClient.cs` | NVIDIA provider 適配器 | `8473e20bef3e65665ef5e5cd57bf8deb1b7a8018c27c27d5dd9c41ef8dcb1764` |

## 6. 法律要件目錄證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `judicial3-product/src/Judicial3.Legal/Analysis/OffenseCatalog.cs` | 候選罪名目錄 (4 個子目錄組合) | `4a5fb3a6ae74a7f6f5182bdcb1d9ef1aa4e2f850029c1b0b0476feec274c312f` |
| `judicial3-product/src/Judicial3.Legal/Analysis/FraudDebtCatalog.cs` | 詐欺／民事債務要件 | `13e74b399e149ea1641a735dec68f863094c940c119dc65e5c2326c2b23430ca` |
| `judicial3-product/src/Judicial3.Legal/Analysis/HarassmentCatalog.cs` | 性騷擾／跟蹤騷擾要件 | `1cbf57497ba5c5193f64b34241690cb2d832e426dd20a27e9cfbb9fd7d88f634` |
| `judicial3-product/src/Judicial3.Legal/Analysis/EvidenceCatalog.cs` | 證據能力／證明力要件 | `ad91cfd31ec0a9df1442f7791d1d9e1a139b9173871eaaeae3f4f51ac6a35a7e` |
| `judicial3-product/src/Judicial3.Legal/Analysis/CivilRemedyCatalog.cs` | 民事侵權／人格法益要件 | `150195009fd26a6ad6d4068ff8fa86e1d844814a5b0962bda44b4a00d9db203b` |
| `judicial3-product/src/Judicial3.Legal/Questions/QuestionPlanner.cs` | 問句規劃 (UNAPPROVED_RESEARCH_DRAFT) | `73a9bce67cef33eff1108ce48dfc3b5c169bffc446657840d39a1177e766fb2a` |
| `judicial3-product/src/Judicial3.Legal/Analysis/EvidenceInvalidation.cs` | 證據變更 stale 標記 | `e80e682ae4b29a37871a8cac7345bd09e81c54a711bee2838eabec430711aa55` |

## 7. 法源與管轄證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `judicial3-product/src/Judicial3.Legal/Sources/LawSourcesContract.cs` | 法源合約定義 (EventDateApplicability = NOT_VERIFIED) | `c118115e798f495a8ef7c24fa140ed33f24c29a8596dff848b30e79fd081aa7e` |
| `judicial3-product/src/Judicial3.Desktop/bin/Release/net10.0-windows/evaluation/legal-sources/manifest.json` | 法源 manifest (laws: 2, snapshots: 16, generatedAtUTC 2026-11-10) | (見 E-01) |

## 8. 專案現況證據

| 檔案 | 內容 | SHA-256 |
|---|---|---|
| `00_專案總覽與上線路徑.md` | 專案總覽與上線路徑 (2026-11-28 更新) | (未雜湊，見 read 輸出) |
| `judicial/PROGRESS.json` | 進度與門檻狀態 (updated_on 2026-12-03) | `90aaaf7d54647760abf2b618528331ecb0ca77954b71c849989243e7ef3fc210` |
| `judicial/GAP_REGISTER.json` | 缺陷登記冊 (updated_on 2026-11-29) | `93a06c182405b59aaf28360eafc293be7029c46caf77f0e9d63065192177bf19` |

## 9. 環境證據

| 項目 | 內容 |
|---|---|
| OS | Windows 10.0.26200 |
| dotnet SDK | 10.0.403 (`C:\Program Files\dotnet\sdk`) |
| 執行階段 | Microsoft.NETCore.App 10.0.14、Microsoft.WindowsDesktop.App 10.0.14、Microsoft.AspNetCore.App 10.0.14 |
| WebView2 Runtime | 158.0.4370.33 / 158.0.4370.45 (`C:\Program Files (x86)\Microsoft\EdgeWebView\Application`) |
| CPU 架構 | x64 |

## E-01. 法源 manifest 內容摘錄 (node 解析)

```
schemaVersion: 1.0
generatedAtUTC: 2026-11-10T19:35:29.074Z
laws: 2
snapshots: 16
goldCasesReference: APPROVED_GOLD_CASES (approvedAtUTC 2026-11-10)
outboundPolicy.allowlistHosts: [ai.google.dev, aistudio.google.com, law.moj.gov.tw]
caseDataLeakCheck.violations: []
outboundPolicy.requests: 16
```

**證據完整性聲明**：所有 SHA-256 為本機 `sha256sum` 計算，針對目前工作樹檔案（含 32 個未提交變更）。測試輸出與建置輸出為 `dotnet build` / `dotnet test` 實際執行結果。Git 狀態為 `git status -sb` / `git log --oneline` 實際輸出。
