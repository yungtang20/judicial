# 整合架構文件索引

本目錄是「案件管理系統」與法律 skill 整合的唯一架構基準。任何 agent（不論 Claude、Codex、Qoder、OpenCode 或其他）在動 `judicial3-product/` 或 `legal-skills/` 前，必須依下列順序讀取：

1. `judicial/AGENTS.md`（最高規範）
2. `judicial/GOAL.md`（整體自主目標、G01–G12、GATE-01–12）
3. 本檔
4. `00-INTEGRATION-CHARTER.md`（目標、決策、角色、硬規則）
5. `01-ARCHITECTURE.md`（系統分層與資料流）
6. `02-FOLDER-STRUCTURE.md`（目錄權責與可修改範圍）
7. `03-AGENT-WORKFLOW.md`（選工、實作、驗證、回報、停止條件）
8. `04-DATA-GOVERNANCE.md`（資料分級、私有快取、外送）
9. `05-MIGRATION-PLAN.md`（Python→C# 移植計畫；已由 ADR-0013 廢止，僅存歷史）
10. `06-DECISIONS.md`（決策紀錄；變更架構須新增 ADR）
11. `PROGRESS.json`、`GAP_REGISTER.json`、`ACCEPTANCE_CRITERIA.json`（狀態、缺口、關卡）
12. `legal-skills/legal-skills-taiwan/docs/MIGRATION.json` 與 `legal-skills/legal-skills-taiwan/docs/AGENT_TASKS.json`（provider 內封存參照；權威清單改見 ADR-0013 與 provider repo）

## 文件狀態

| 文件 | 狀態 | 最後更新 |
|:--|:--|:--|
| `GOAL.md`（repo root） | ACTIVE | 2026-11-28 |
| 00-INTEGRATION-CHARTER | ACCEPTED（2026-11-28 使用者決策） | 2026-11-28 |
| 01-ARCHITECTURE | ACCEPTED（P0 骨架） | 2026-11-28 |
| 02-FOLDER-STRUCTURE | ACCEPTED（P0 骨架） | 2026-11-28 |
| 03-AGENT-WORKFLOW | ACCEPTED | 2026-11-28 |
| 04-DATA-GOVERNANCE | ACCEPTED | 2026-11-28 |
| 05-MIGRATION-PLAN | SUPERSEDED（ADR-0013，2026-12-11） | 2026-12-11 |
| 06-DECISIONS | ACTIVE | 2026-11-28 |

## 一句話總結

`judicial3-product/` 是唯一主程式（C#/.NET 10）；`legal-skills/`（原 datasys，權威 provider repo）是唯一法律技能權威，產品經 MCP adapter 調用（ADR-0013）；私有資料只存在於外部授權路徑，永不進 Git。整體目標與驗收分層以 `GOAL.md` 為入口，目前狀態以 `PROGRESS.json` 為準。