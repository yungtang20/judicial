# 03 Agent 工作流程（與 agent 無關）

狀態：ACCEPTED
適用：任何接手 `judicial`、`legal-skills` 的 agent 或人員

## 1. 開工前讀取順序

1. `judicial/AGENTS.md`
2. `GOAL.md`（整體目標與 GATE）
3. `docs/architecture/README.md`
4. `00-INTEGRATION-CHARTER.md` 與 `01-ARCHITECTURE.md`
5. `02-FOLDER-STRUCTURE.md`（確認可修改範圍）
6. `PROGRESS.json`、`GAP_REGISTER.json`、`ACCEPTANCE_CRITERIA.json`（選工與判定）
7. `legal-skills/legal-skills-taiwan/docs/MIGRATION.json` 與 `legal-skills/legal-skills-taiwan/docs/AGENT_TASKS.json`（明細工作，封存參照）
8. 若動程式：`judicial3-product/CONTRACTS.md` 與 `product/AGENTS.md`
9. 若動法律內容：`legal-skills/legal-skills-taiwan/SKILL.md`、`04-DATA-GOVERNANCE.md`、`legal-skills/legal-skills-taiwan/docs/LEGAL_AGENT_PLAN.md`

## 2. 開工檢查（必做）

```bash
git -C D:/工作用/judicial branch --show-current
git -C D:/工作用/judicial status --porcelain
git -C D:/工作用/judicial rev-parse HEAD
git -C D:/工作用/legal-skills status --porcelain
```

- 有未提交變更：保留不動，不回滾、不提交、不 stash。
- 確認工作分支與 SHA；跨 agent 交接時記錄完整 SHA。
- 不得在 `main` 上直接進行整併實驗；使用分支或 worktree，但不得搬移使用者既有變更。

## 3. 選一個可驗證單元

優先順序：

1. `PROGRESS.json` 的 `next_units` 中 priority 最小且未被阻擋者。
2. `GAP_REGISTER.json` 的 P0／P1 缺口。
3. `AGENT_TASKS.json` 中 priority 最小的 `PENDING`（法律內容）。
4. `MIGRATION.json` 中當前階段的 `PENDING` 模組（封存參照；移植已廢止，改見 ADR-0013）。
5. 文件或驗證缺口。

一次只做一個單元。禁止順手重構、格式化無關檔案、修改其他開發線。若單元被授權或人工審查阻擋，標 `BLOCKED`，改做下一個未被阻擋的單元。

## 4. 實作步驟

### 4.1 程式（Program Agent）

1. 先找既有實作（`Judicial3.Legal`、`Judicial3.Ai`、`Judicial3.Application`）。
2. 契約先行：先定義不可變 DTO/介面，再寫實作。
3. 未完成部分 fail closed；不得回傳推測結果。
4. 以 Python 行為產生離線 fixture（只用 dev-venv，不得成為執行期依賴）。
5. 寫測試：行為、邊界、失敗模式、隱私 guard。
6. 執行驗證命令（見第 6 節）。

### 4.2 法律內容（Legal Skill Agent）

1. 只改 `legal-skills/legal-skills-taiwan/knowledge/public`、`references`、`SKILL.md` 法律段落（provider repo）。
2. 每個條文都取得官方全文與 URL；完成「首次取得 → 獨立重查」兩輪。
3. 寫入 `pcode:條號`，計算 `text_sha256`。
4. 更新 `police_coverage_map.json` 與 `PROVENANCE.json`。
5. 無法確認 → 保持 `PENDING`，在 `open_questions` 寫缺口，不推測。
6. 不改程式、測試、私有資料；不 Commit/Push。

## 5. 完成定義（DoD）

一個工作單元只有同時符合下列條件才算完成：

- [ ] 對應 GATE 的通過條件逐項可重現；未達者標 `PARTIAL`／`NOT_RUN`，不得記 `PASS`。
- [ ] `dotnet build` 與相關 `dotnet test` 通過。
- [ ] 法源檔 SHA256 全部相符；涵蓋圖無未知 basis。
- [ ] `Private_knowledge_folder_contains_no_data_files` 通過。
- [ ] 無真實案件、個資、私有快取進入 Git 追蹤路徑。
- [ ] `PROGRESS.json`、`GAP_REGISTER.json` 與 `MIGRATION.json`／`AGENT_TASKS.json` 狀態同步（法律 agent 回報，程式 agent 更新）。
- [ ] 回報列出實際修改、實際驗證、未驗證、剩餘風險。

## 6. 驗證命令

```powershell
cd D:\工作用\judicial\judicial3-product
dotnet build Judicial3.sln -c Release
dotnet test Judicial3.sln -c Release --no-build
dotnet test tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj -c Release
```

```powershell
# 只看法源與隱私邊界
dotnet test tests\Judicial3.Legal.Tests\Judicial3.Legal.Tests.csproj --filter "FullyQualifiedName~CatalogSkeletonTests"
```

Python 對照（只在需要產生 fixture 時）：

```powershell
cd D:\工作用\legal-skills\legal-skills-taiwan
..\.local\dev-venv\Scripts\python.exe -m pytest tests -q
```

## 7. 停止條件

遇到下列任一情況，停止修改並回報，不自行繞過：

1. 同一失敗根因連續自動修復兩次仍失敗。
2. 需要真實案件、私有資料或未授權來源才能繼續。
3. 法源無法完成兩輪官方比對。
4. 契約變更會影響其他層或既有未提交變更。
5. 需要刪除或改寫使用者資產。
6. 測試要求降低 assertion、skip/xfail 或改設定才能通過。

## 8. 交接與回報格式

```markdown
## 本輪工作
- 單元：<GOAL / PROGRESS.next_units / AGENT_TASKS / MIGRATION ID>
- Gate：<GATE-xx 或 N/A>
- 分支 / SHA：<branch> / <full sha>

## 實際修改
- <path>: <what>

## 實際驗證
- <command>: <result>

## 未驗證 / 剩餘風險
- <item>

## 下一步
- <next unit>
```

同時更新：

- 目標狀態：`PROGRESS.json`；缺口：`GAP_REGISTER.json`。
- 程式：`MIGRATION.json` 的 `status`。
- 法律內容：`PROVENANCE.json` 由法律 agent 更新；`AGENT_TASKS.json` 的 `status` 由程式 agent 依回報同步。
- 架構變更：`06-DECISIONS.md`。
- 產品證據：`product/evidence/`；依 `product/ACCEPTANCE.md` 的 manifest 格式。

## 9. 禁止的「捷徑」

| 捷徑 | 為什麼不行 |
|:--|:--|
| 用 Python CLI 當正式執行期 | 目標是單一 C# 主程式；Python 只作對照 |
| 把 fail closed 改成預設值 | 會把未知事實當已證實 |
| 直接改測試讓它過 | 掩蓋缺陷 |
| 把私有快取放進 repo「方便測試」 | 違反 H3，且無法撤回 |
| 整包複製 legal-skills 或 mwg | 產生第二份權威內容，後續無法同步 |
| 在 `Judicial3.Legal` 直接連網 | 繞過 Privacy Gateway 與逐次確認 |