# Repository Guidelines

# Project Overview

「案件管理系統」是本 repo 唯一正式產品：Windows 桌面應用程式，協助承辦人整理臺灣刑事案件資料、檢視法律分析依據、準備詢問問句。**不代替承辦人認定事實或作成法律結論；僅限虛構資料測試，不得輸入真實案件。**

同時同住一個 repo 的多個資產：

| 路徑 | 角色 | 限制 |
|:--|:--|:--|
| `judicial3-product/` | C#/.NET 10、WinForms、WebView2、SQLite 桌面產品（唯一主程式） | 動程式碼前先讀 `product/AGENTS.md` |
| `legal-skills/`（sibling repo，經 junction `datasys/` 亦可達） | 唯一法律技能權威 provider：MCP server、公開法源快照、技能資料夾；本 repo 不再內嵌副本（ADR-0013） | 私有資料不得進 git；NC-ND 內容本地限定 |
| `legal-skills/legal-skills-taiwan/skills/`、`legal-skills/legal-skills-taiwan/tools/`、`legal-skills/legal-skills-taiwan/evals/` | 臺灣法域法律推理 Agent Skills（38 技能，2026-12-11 自 `Legal-Skills-Taiwan/` 收斂併入；上游為 `Legal-Skills-Chinese-main` 衍生改作，NC-ND 授權見 `legal-skills/legal-skills-taiwan/docs/UPSTREAM_NOTICE.md`） | 技能本體與 lint/evals 已匯入 provider（`legal-skills/`）；原 `Legal-Skills-Taiwan/` 已刪除 |
| `Legal-Skills-Chinese-main/` | 中國大陸法域上游技能庫（English 鏡像已於 2026-12-11 刪除） | **唯讀參照，不改** |

最深層 AGENTS.md 優先：越靠近工作區越優先，平行文件只連結，不另寫不同標準。

# 整合架構入口（2026-11-28）

法律 skill 與主程式的整合以 `docs/architecture/` 為唯一基準；換 agent 時先讀：

1. `GOAL.md`（整體自主目標、G01–G12、GATE-01–12 與界線）
2. `docs/architecture/README.md`（讀取順序與文件狀態）
3. `docs/architecture/03-AGENT-WORKFLOW.md`（選工、驗證、停止條件、交接格式）
4. `PROGRESS.json`、`GAP_REGISTER.json`、`ACCEPTANCE_CRITERIA.json`（目前狀態、缺口、關卡條件）
5. `legal-skills/legal-skills-taiwan/docs/MIGRATION.json` 與 `legal-skills/legal-skills-taiwan/docs/AGENT_TASKS.json`（provider 內封存參照）（機器可讀工作清單）
6. `legal-skills/legal-skills-taiwan/docs/LEGAL_AGENT_PLAN.md`（G02 執行步驟，以及 G03–G07、G10 的法律審查工作包）

硬規則摘要：`judicial3-product/` 是唯一主程式；`legal-skills/`（原 datasys）是唯一法律技能權威，產品經 MCP adapter 調用（ADR-0013）；私有研究快取只在外部 `LST_PRIVATE_KNOWLEDGE`，永不進 Git；法律結論一律 `WITHHELD`；未移植功能 fail closed；最終交付是可運作產品，不是報告、法規筆數、版本號或測試數。

# Architecture & Data Flow

產品採分層 .NET 方案，解決方案檔 `judicial3-product/Judicial3.sln`：

```
src/Judicial3.Domain        領域模型（案件、來源、構成要件、詢問問句）
src/Judicial3.Storage       SQLite 持久化、備份與還原
src/Judicial3.Application   應用層：案件建立、來源追加、草稿審查、STALE 標記
src/Judicial3.Ai            AI 分析、候選罪名、問句草稿（不連網模擬操作）
src/Judicial3.Privacy       本機去識別化、外傳前確認、隱私處理
src/Judicial3.Composition   DI 組裝與層間整合契約
src/Judicial3.Desktop       WinForms 介面（WebView2）
tests/                      產品自動化測試
evaluation/                 虛構案例、評分資料、評測管線
tools/                      建置、來源、備份還原、桌面驗證工具
```

資料流：使用者輸入虛構案情 → 應用層持久化至 SQLite → AI 層產出候選罪名與構成要件分析（草稿）→ 介面顯示並標記待人工審查 → 來源變更後標記 STALE → 可備份/還原。每次 AI 外傳須重新使用者確認；不視自動化測試通過為法律品質驗收。

`legal-skills/legal-skills-taiwan/` 是獨立的 Python 工具鏈：`tools/lint_tw.py`（法域殘留、引用紀律 lint）與 `tools/run_evals.py`（離線案例回歸），在 CI（`.github/workflows/tw-lint.yml`）中於 `windows-latest` / Python 3.13 執行。

# Key Directories

| 目錄 | 用途 |
|:--|:--|
| `judicial3-product/src/` | 桌面介面、應用層、領域模型、SQLite、AI 與隱私處理 |
| `judicial3-product/tests/` | 產品自動化測試 |
| `judicial3-product/tools/` | 建置、來源、備份還原及桌面驗證工具 |
| `judicial3-product/evaluation/` | 虛構案例、評分資料與評測管線 |
| `judicial3-product/templates/` | 範本（公文、筆錄） |
| `legal-skills/legal-skills-taiwan/skills/*/` | 各 Agent Skill 的 `SKILL.md`（維護依 `docs/CONVERSION-CONTRACT.md`） |
| `legal-skills/legal-skills-taiwan/tools/` | `lint_tw.py`、`run_evals.py` 與輔助腳本 |
| `legal-skills/legal-skills-taiwan/docs/` | `TW-LAW-SOURCES.md`（已查核法源表）、`TERM-MAP.md`、`JURISDICTION.md`、`CONVERSION-CONTRACT.md` |
| `legal-skills/legal-skills-taiwan/evals/cases/` | 39 筆離線案例 YAML（must_include / must_exclude / lint） |
| `product/` | 產品規格（SCOPE/ARCHITECTURE/TECHNICAL_DESIGN/DATA_MODEL/SECURITY/ACCEPTANCE…） |
| `product/six-stage/` | V0 切片規格與 TICKET_INDEX（本地草稿，待核准後才發布 Issue） |
| `docs/adr/`、`GLOSSARY.md` | ADR 與領域詞彙 |

# Development Commands

所有指令從 `judicial3-product/` 執行（Windows、.NET 10 SDK、WebView2 Runtime）：

```powershell
dotnet restore Judicial3.sln
dotnet build Judicial3.sln -c Release --no-restore
dotnet test Judicial3.sln -c Release --no-build
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

開發測試可用 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定隔離資料夾；不得使用正式案件資料或正式密鑰。

Taiwan 法域技能包（Python，從 `legal-skills/legal-skills-taiwan/` 執行）：

```bash
python tools/lint_tw.py            # 法域殘留、標頭、引用紀律、免責段（全部技能）
python tools/lint_tw.py skills/<slug>/SKILL.md   # 單一技能，須零違規
python tools/run_evals.py          # 39 筆離線案例回歸（確定性，不需模型）
python tools/run_evals.py --list   # 列出所有案例
```

CI：GitHub Actions `tw-lint.yml`，`windows-latest`，Python 3.13，`pip install pyyaml zhconv`，執行 `lint_tw.py` 與 `run_evals.py`。

# Code Conventions & Common Patterns

## C# / .NET
- 語言：C#，目標框架 .NET 10；UI：WinForms + WebView2；資料庫：SQLite。
- 分層：Domain / Application / Storage / Ai / Privacy / Composition / Desktop，跨層整合契約見 `CONTRACTS.md`。
- 命名： PascalCase 類別/方法/屬性；camboCase 區域變數；介面 `I` 前綴；事件 `...EventHandler`。
- 錯誤處理：不吞例外；AI 輸出與問句一律視為草稿，人工審查後才記錄回答。
- 狀態管理：草稿審查、來源變更後的 `STALE` 標記、備份與還原。
- 依賴註入：透過 `Judicial3.Composition` 組裝，跨層整合契約與限制詳見 `CONTRACTS.md`。

## Taiwan 法域技能（Python / Markdown）
- 每個 `SKILL.md` frontmatter 必備：`name`（與目錄同名 slug）、`description`（宣告「臺灣法域」）、`jurisdiction: TW`、`law_baseline: 2026-11-16`、`sources: [JURISDICTION, TW-LAW-SOURCES, TERM-MAP]`。
- 正文開頭必備法域宣告＋引用紀律指標；每檔必備免責段（草稿、不構成法律意見、不替代律師、遵守偵查不公開）。
- 法規條號只可引用 `docs/TW-LAW-SOURCES.md` 已查核表；其餘條號標 `條號[待核]`；不得編造法條、裁判字號、解釋字號。
- 用語：大陸→臺灣對照見 `docs/TERM-MAP.md`（人民法院→法院、合同→契約、訴訟時效→消滅時效等）；年份用民國年。
- 改寫後必跑 `python tools/lint_tw.py skills/<slug>/SKILL.md`，零違規為完成定義。

# Important Files

| 檔案 | 用途 |
|:--|:--|
| `AGENTS.md`（根） | 本 repo 最高規範：資產地圖、硬規則、技能歸屬、文件優先序 |
| `GOAL.md` | 整體自主目標、G01–G12、GATE-01–12、三層驗收與不做清單 |
| `PROGRESS.json` | 目標層目前狀態、下一單元、阻擋與基線證據 |
| `GAP_REGISTER.json` | 已知缺口、影響、下一步與負責角色 |
| `ACCEPTANCE_CRITERIA.json` | GATE-01–12 的機器可讀通過條件與分層 |
| `product/AGENTS.md` | 開發契約，動 `judicial3-product/` 前先讀 |
| `judicial3-product/Judicial3.sln` | .NET 解決方案 |
| `judicial3-product/Directory.Build.props` / `Directory.Packages.props` | 共同建置屬性與 NuGet 套件 |
| `judicial3-product/CONTRACTS.md` | 跨層整合契約與限制 |
| `docs/architecture/README.md` | 整合架構、流程、目錄權責與決策的入口 |
| `legal-skills/legal-skills-taiwan/SKILL.md` | 唯一 runtime 法律 skill 的 agent 入口 |
| `legal-skills/legal-skills-taiwan/MIGRATION.json` | Python→C# 模組對照、階段與對照測試 |
| `legal-skills/legal-skills-taiwan/AGENT_TASKS.json` | 法律 agent 的工作清單與邊界 |
| `legal-skills/legal-skills-taiwan/docs/LEGAL_AGENT_PLAN.md` | 法律 agent 目標計畫書：G02 任務順序、法源紀律、驗收、停止條件、回報格式，以及 G03–G07／G10 法律審查工作包 |
| `judicial3-product/DEAD_CODE_CANDIDATES.md` | 待移除程式碼候選 |
| `legal-skills/legal-skills-taiwan/AGENTS.md` | 技能包 Agent 行為準則（法域、選技、硬規則、優先序） |
| `legal-skills/legal-skills-taiwan/JURISDICTION.md` | 法域基線：位階、先例、程序期間、體例、保密 |
| `legal-skills/legal-skills-taiwan/docs/TW-LAW-SOURCES.md` | 已查核法源表（含來源 URL 與查核日）＋待核清單 |
| `legal-skills/legal-skills-taiwan/docs/TERM-MAP.md` | 大陸→臺灣用語與制度對照 |
| `legal-skills/legal-skills-taiwan/docs/CONVERSION-CONTRACT.md` | 技能改寫規則與完成定義（DoD） |
| `legal-skills/legal-skills-taiwan/tools/lint_tw.py` | 法域 lint 工具 |
| `legal-skills/legal-skills-taiwan/tools/run_evals.py` | 離線案例回歸工具 |
| `legal-skills/.github/workflows/tw-lint.yml` | provider CI 工作流（本地限定，未啟用） |
| `opencode.json` | Opencode 權限設定（大部分動作預設 ask/deny） |

# Runtime/Tooling Preferences

- 產品：Windows，`.NET 10 SDK`，`WebView2 Runtime`；包管理：NuGet（`Directory.Packages.props`）。
- 法域技能包：Python 3.13，套件 `pyyaml`、`zhconv`；無模型依賴，evals 為離線確定性執行。
- 版本控制：Git；`legal-skills/` 內 NC-ND 技能 local-only，不得推 remote；`.gitignore` 排除建置輸出（`bin/`、`obj/`、`artifacts/`）、`node_modules/`、`.venv/`、`__pycache__/`、反向工程工作目錄（`M0_check/`…、`product/rea/`）。
- `opencode.json`：大部分工具（read/edit/glob/grep/list/task/lsp/webfetch/websearch/question/external_directory）預設 `ask` 或 `deny`，`bash` 僅允許 `Get-Date*`，其餘 `ask`。

# Testing & QA

- 產品測試框架：`.NET` 內建測試（`tests/`），執行 `dotnet test`。
- （`case-manager-preview/` 原型已於 2026-12-11 退役刪除，見 `docs/audit-20261211/DELETION_MANIFEST.md`。）
- 法域技能包 QA：`run_evals.py` 39 筆案例，每個案例檢查 `must_include` / `must_exclude` 與呼叫 `lint_tw.py` 驗形式契約；39/39 通過為合格。
- 覆蓋率：無明確門檻；重點在「法域殘留零命中」「未查核條號零命中」「偵測 ghost law」。
- 測試失敗時：先分析根因並優先修正產品程式碼；不得刪除測試、降低 assertion、任意 skip/xfail 或修改測試設定掩蓋問題；同一失敗根因連續自動修復兩次仍失敗時，停止修改並回報阻礙。
- 最終回報須列出實際修改、實際驗證、未驗證項目、剩餘風險；未驗證不得宣稱完成。
