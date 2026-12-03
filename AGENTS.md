# AGENTS.md — judicial1

工作區說明（給 agent）。內容為指標，細節留在被指向的文件。

<!-- PLAN-01 T02：2026-11-16 納入版控；權威順序見本檔「文件責任與優先順序」（T05 加入）。 -->

## 這是什麼

臺灣警察／司法實務的兩個資產同住一個 repo：

| 路徑 | 角色 |
|:--|:--|
| `judicial3-product/`、`L0/`、`Program.cs` 等 | judicial3 產品（C#/.NET，WebView2 桌面）；規格與驗收見 `product/` |
| `Legal-Skills-Chinese-main/` | 上游技能庫（中國大陸法域，CC BY-NC-ND 4.0）— **唯讀參照，不改** |
| `Legal-Skills-Taiwan/` | 臺灣化技能包（上游之衍生改作；**local-only**，不得推上 remote，見 `docs/adr/0002`） |

## 硬規則

- 不編造法條條號、裁判字號、解釋字號。未經查核的引用一律標 `[待查]`／`條號[待核]`（上游技能庫自帶的同名規則沿用）。
- `Legal-Skills-Taiwan/` 為 CC BY-NC-ND 4.0 之衍生改作：維持本機使用、不得散布；要散布須先取得授權或改為獨立重寫（ADR 0002）。
- 動 `judicial3-product/` 前先讀 `product/AGENTS.md`。

## Agent skills

### Issue tracker

Issues and specs live as GitHub issues in `yungtang20/judicial1`. See `docs/agents/issue-tracker.md`.

### Triage labels

Default five-role vocabulary (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: root `GLOSSARY.md` + `docs/adr/`. See `docs/agents/domain.md`.

## 文件責任與優先順序（PLAN-01 T05，2026-11-16）

*與 codex/pi Agent 的「最深層 AGENTS.md 優先」規則相容：越靠近工作區越優先，平行文件只連結，不另寫不同標準。*

1. 本檔 `AGENTS.md`（根層）：資產地圖、硬規則、技能歸屬，本工作區最高規範。
2. `product/AGENTS.md`（開發契約，AGENT-001）：動 `judicial3-product/` 前先讀。
3. `product/` 各規格 Markdown（SCOPE/ARCHITECTURE/TECHNICAL_DESIGN/DATA_MODEL/rule/process/SECURITY/ACCEPTANCE/todo/README）：唯一負責的產品領域。
4. `product/six-stage/SIX_STAGE_SPEC.md`：現行 V0 切片規格（T00–T06，草稿 v1.1）。
5. `product/gold/`：**已退役**，逆向工程獨立後不作為核心產品依據（索引註記見 product/README.md）。
6. `docs/adr/`、`GLOSSARY.md`、`docs/agents/*`：ADR 與領域詞彙。

不建立第二套制度：Goal→Plan→Ticket 唯一流程為 `judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md` → `product/six-stage/SIX_STAGE_SPEC.md` → `product/six-stage/TICKET_INDEX.md`（本地草稿，待使用者核准後再發布為 GitHub Issue）。

