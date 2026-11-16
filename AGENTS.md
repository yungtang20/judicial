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
