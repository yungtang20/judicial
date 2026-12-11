# 02 目錄結構與權責

狀態：ACCEPTED（P0 骨架）

## 1. 目標目錄樹（以 `judicial` repo 為唯一主程式）

```
D:\工作用\judicial\
├─ AGENTS.md                          # repo 最高規範（含本目錄入口）
├─ GOAL.md                            # 整體自主目標、G01–G12、GATE-01–12
├─ PROGRESS.json                      # 目標層狀態、下一單元、阻擋
├─ GAP_REGISTER.json                  # 已知缺口與下一步
├─ ACCEPTANCE_CRITERIA.json           # GATE-01–12 通過條件與分層
├─ README.md                          # 產品說明
├─ GLOSSARY.md                        # 領域詞彙
├─ docs\
│  ├─ architecture\                   # 本整合的唯一架構基準
│  │  ├─ README.md
│  │  ├─ 00-INTEGRATION-CHARTER.md
│  │  ├─ 01-ARCHITECTURE.md
│  │  ├─ 02-FOLDER-STRUCTURE.md
│  │  ├─ 03-AGENT-WORKFLOW.md
│  │  ├─ 04-DATA-GOVERNANCE.md
│  │  ├─ 05-MIGRATION-PLAN.md
│  │  └─ 06-DECISIONS.md
│  ├─ adr\                            # 既有 ADR（0001、0002…）
│  └─ product\                        # 既有產品規格
├─ legal-skill\                       # 唯一 runtime 法律 skill（agent 入口）
│  ├─ SKILL.md                        # 載入入口；法律研究紀律
│  ├─ references\                     # 法源查證、警察程序邊界
│  │  ├─ sources.md
│  │  └─ police-procedure.md
│  ├─ knowledge\
│  │  ├─ public\                      # 公開官方條文快照（可進 Git）
│  │  │  ├─ *_public_sources.json
│  │  │  ├─ police_coverage_map.json
│  │  │  └─ PROVENANCE.json           # 來源、SHA256、快照日期
│  │  └─ private\                     # 只有 descriptor；資料在外部
│  │     ├─ .gitignore
│  │     └─ PRIVATE_SOURCE.json
│  ├─ vendor\
│  │  └─ modern-web-guidance\         # Apache-2.0；只供網頁/UI
│  │     ├─ SKILL.md
│  │     ├─ LICENSE
│  │     └─ PROVENANCE.json
│  ├─ AGENT_TASKS.json                # 法律 agent 工作清單與邊界
│  ├─ LEGAL_AGENT_PLAN.md             # G02 執行計畫＋G03–G07/G10 法律審查工作包
│  └─ MIGRATION.json                  # Python→C# 模組對照與階段
├─ judicial3-product\                 # 唯一主程式原始碼
│  ├─ Judicial3.sln
│  ├─ Directory.Build.props
│  ├─ Directory.Packages.props
│  ├─ CONTRACTS.md                    # 跨層契約
│  ├─ src\
│  │  ├─ Judicial3.Domain\
│  │  ├─ Judicial3.Application\
│  │  ├─ Judicial3.Storage\
│  │  ├─ Judicial3.Ai\
│  │  ├─ Judicial3.Privacy\
│  │  ├─ Judicial3.Composition\
│  │  ├─ Judicial3.Desktop\
│  │  └─ Judicial3.Legal\             # 法律引擎（C# 移植目標）
│  │     ├─ Catalog\PublicSourceCatalog.cs
│  │     └─ Coverage\PoliceCoverageMap.cs
│  ├─ tests\
│  │  ├─ ...（既有測試）
│  │  └─ Judicial3.Legal.Tests\        # 法源/涵蓋圖/隱私 guard 測試
│  ├─ tools\
│  ├─ evaluation\
│  └─ templates\
├─ Legal-Skills-Taiwan\               # 38 技能內容庫（已刪除；內容已匯入 legal-skills provider）
├─ Legal-Skills-Chinese-main\         # 唯讀上游
├─ case-manager-preview\              # 原型（過渡）
├─ product\                           # 產品規格文件
├─ L0\ M0_check\ M1_diagnostics\ ...   # 既有研究/診斷（唯讀）
└─ （既有參考文件、範本、例稿）
```

`D:\工作用\legal-skills\`（根目錄 `D:\工作用\datasys` 為相容 junction）不在主程式內，是法律技能權威 provider（ADR-0013），產品經 MCP 調用。`D:\工作用\_refs\modern-web-guidance-src\` 與 `D:\工作用\_refs\Legal-Skills-Taiwan-Private\` 永久留在主程式外。

## 2. 權責矩陣

| 路徑 | 權威內容 | 可修改者 | 規則 |
|:--|:--|:--|:--|
| `docs/architecture/**` | 架構與流程 | Architect、Librarian | 變更需 ADR 或同步更新索引 |
| `GOAL.md` | 整體目標、G01–G12、GATE-01–12 | Architect | 與 `PROGRESS.json`／`ACCEPTANCE_CRITERIA.json` 同批更新 |
| `PROGRESS.json` | 目標層狀態與下一單元 | Program Agent | 只依證據更新；不重複明細任務狀態 |
| `GAP_REGISTER.json` | 已知缺口與下一步 | Program Agent；法律缺口由 Legal Skill Agent 回報 | 每個缺口需證據、影響、下一步與負責角色 |
| `ACCEPTANCE_CRITERIA.json` | 關卡通過條件 | Architect、Reviewer | 變更需版本與決策紀錄 |
| `legal-skills/legal-skills-taiwan/SKILL.md` | agent 載入紀律 | Legal Skill Agent（法律段落）、Architect（結構） | 不得寫程式細節或個案結論 |
| `legal-skills/legal-skills-taiwan/references/**` | 法源與程序邊界 | Legal Skill Agent | 引用官方來源；標查核日 |
| `legal-skills/legal-skills-taiwan/knowledge/public/**` | 公開條文快照 | Legal Skill Agent | 改動必更新 `PROVENANCE.json` 雜湊與計數 |
| 私有研究快取（外部路徑） | 具名裁判與法條快照 | 授權人員 | 只以 `LST_PRIVATE_KNOWLEDGE` 外部路徑接入（`_refs/Legal-Skills-Taiwan-Private`），永不進 Git |
| `legal-skills/legal-skills-taiwan/vendor/**` | 上游 vendor | Architect | 保留 LICENSE、記錄版本與雜湊 |
| `legal-skills/legal-skills-taiwan/docs/AGENT_TASKS.json` | 法律工作 | Architect 定義；程式 agent 依法律 agent 回報更新狀態 | 法律 agent 只讀與回報，不得自行改任務或邊界 |
| `legal-skills/legal-skills-taiwan/docs/LEGAL_AGENT_PLAN.md` | G02 執行計畫與後續法律審查工作包 | Architect | 不重新定義目標；整體目標見 `GOAL.md` |
| `legal-skills/legal-skills-taiwan/docs/MIGRATION.json` | 移植對照（封存參照） | Architect、Developer | 移植路線已由 ADR-0013 廢止，僅供歷史對照 |
| `judicial3-product/src/Judicial3.Legal/**` | 法律引擎 | Developer | 不連網、不碰 Storage/UI |
| `judicial3-product/tests/Judicial3.Legal.Tests/**` | 法源與 guard 測試 | Developer、Reviewer | 不得降低 assertion |
| `judicial3-product/src/**`（其他） | 主程式 | Developer | 依 `product/AGENTS.md` |
| `Legal-Skills-Taiwan/**` | 38 技能庫 | 技能作者 | 過渡期只讀；併入時逐項搬移 |
| `legal-skills/**`（junction `datasys/`） | 法律技能權威 provider | provider 專案（依其 AGENTS） | 產品只經 MCP adapter 調用，不讀其檔案 |

## 3. 命名與版本規則

1. 一個產物只有一個權威位置；複本必須在 `PROVENANCE.json` 記錄來源、日期、雜湊、淘汰條件。
2. 快照檔名帶日期（`YYYYMMDD`）或放在版本化目錄；不得用 `final`、`new`、`v2` 等無語意名稱。
3. Python 模組名稱 → C# 型別名稱的對照只存在 `MIGRATION.json`；不得在程式內硬編碼 Python 路徑。（移植路線已由 ADR-0013 廢止。）
4. skill 的 `name` 固定 `legal-skills-taiwan`；不得另建同名或近名 skill。
5. 私有資料路徑只用一個環境變數 `LST_PRIVATE_KNOWLEDGE`；不得新增第二個慣例。

## 4. 新增檔案放哪裡

| 你要做的事 | 放哪裡 |
|:--|:--|
| 新增公開條文 | `legal-skills/legal-skills-taiwan/knowledge/public/police_*_public_sources.json` 或對應案類檔，並更新 PROVENANCE |
| 新增流程涵蓋項目 | `police_coverage_map.json`（12 項流程為固定集合，不任意擴張） |
| 新增案類分析 | `Judicial3.Legal/Analysis/<CaseType>.cs` + `tests/Judicial3.Legal.Tests/Analysis/` |
| 新增問句規則 | `Judicial3.Legal/Interview/` + 對照測試 |
| 新增外部 Provider | `Judicial3.Ai`，不得放 `Judicial3.Legal` |
| 新增架構決策 | `docs/architecture/06-DECISIONS.md` 與 `docs/adr/` |
| 新增 agent 工作 | `legal-skills/legal-skills-taiwan/docs/AGENT_TASKS.json` |
| 更新 provider 技能 | `legal-skills/legal-skills-taiwan/skills/**`（provider repo） |
| 更新目標狀態 | `PROGRESS.json` 與對應證據 |
| 新增或關閉缺口 | `GAP_REGISTER.json` |
| 變更關卡條件 | `ACCEPTANCE_CRITERIA.json` + `GOAL.md` |

## 5. 禁止事項

- 不得建立第三份法律 skill 目錄。
- 不得把 `legal-skills` 的模組或技能整包複製進 `Judicial3.Legal` 後平行維護（ADR-0013）。
- 不得把 `modern-web-guidance-src` 的 `node_modules`、建置產物或整包原始碼放進 repo。
- 不得把私有快取、判決全文副本、SQLite 快取放進任何 Git 追蹤路徑。
- 不得在 `judicial3-product/src` 內建立第二套法源載入器；一律使用 `Judicial3.Legal`。