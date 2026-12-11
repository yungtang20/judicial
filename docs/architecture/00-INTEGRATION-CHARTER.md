# 00 整合憲章

狀態：ACCEPTED（2026-11-28，使用者決策；移植方向由 ADR-0013 修訂）
適用範圍：`D:\工作用\judicial`、`D:\工作用\legal-skills`、`D:\工作用\_refs\Legal-Skills-Taiwan-Private`、`D:\工作用\_refs\modern-web-guidance-src`

> **ADR-0013 修訂（2026-12-11）**：§1 第 2、3 點的「Python→C# 移植、單一 runtime 於 `legal-skill/`」已被廢止。現行架構為 judicial（唯一主程式）經 MCP adapter 調用 `legal-skills/` 權威 provider（原 datasys）；其餘硬規則（H1–H10）不變。決策全文見 `docs/adr/0013-legal-skill-provider-mcp-separation.md`。

## 1. 目標

1. 以「案件管理系統」（`judicial3-product/`）為唯一主程式。
2. ~~將 datasys 的 Python 法律能力逐階段移植為 C#，最終不再需要 Python 執行期。~~（已由 ADR-0013 改為 MCP provider 調用）
3. ~~將公開法源、私有研究快取與現代網頁技能整合成單一 runtime 法律 skill（`legal-skill/`），供任何 agent 載入。~~（已由 ADR-0013 改由 `legal-skills/` provider 承載，agent 與產品共用同一權威）
4. 建立一套與 agent 無關的架構、流程與目錄規範；換 agent 不需重新定義做法。
5. 依 `GOAL.md` 自主、持續完善法律 skill，最終交付可運作、可移植、可維護、可追溯、可驗證的產品，而不是研究報告。

## 2. 不可違反的硬規則

| 編號 | 規則 |
|:--|:--|
| H1 | 只處理虛構合成資料與公開法源；不得輸入或處理真實案件、個資、筆錄、未公開材料。 |
| H2 | 法律結論一律 `WITHHELD`；不得輸出有罪認定、刑度、個案適用或行為時法判斷。 |
| H3 | 私有研究快取（`Legal-Skills-Taiwan-Private`）不得複製進 repo、不得 Commit/Push、不得公開發布或外送。 |
| H4 | 未移植或未驗證的功能一律 fail closed，不得以規則後援、推測或替代模型冒充結果。 |
| H5 | 公開條文的 `text_sha256` 必須與 `text` 相符；不符即拒絕整份檔案。 |
| H6 | 不得刪除、覆寫或改寫使用者未提交的變更；不得 force push 或改寫正式歷史。 |
| H7 | 程式修改與法律內容修改分離：程式 agent 不改法源內容；法律 agent 不改程式與測試。 |
| H8 | 每次都必須重新確認 AI 外傳；同一案件或類別的既有核准不構成自動放行。 |
| H9 | 不得為了通過測試而刪除測試、降低 assertion、加 skip/xfail 或改測試設定。 |
| H10 | 單一產物只有一個權威位置；複本必須有 provenance、快照日期與淘汰條件。 |

## 3. 角色與權責

| 角色 | 可以做 | 不可以做 |
|:--|:--|:--|
| CEO | 核准範圍、風險、不可逆變更、發布 | 不決定技術實作細節 |
| Architect | 分層、契約、目錄結構、ADR、跨模組介面 | 不直接改業務邏輯細節 |
| Developer / Program Agent | `judicial3-product/src`、`tests`、`tools` | 不改公開法源內容、不自行下法律結論 |
| Legal Skill Agent | `legal-skills/legal-skills-taiwan/knowledge/public`、`references`、SKILL.md 法律段落（provider repo） | 不改程式、測試、私有資料內容 |
| Reviewer | 獨立驗證 diff、測試、雜湊、隱私邊界、驗收條件 | 不與開發者共用同一假設；不改碼 |
| Librarian | ADR、provenance、索引、交接紀錄、文件新鮮度 | 不改業務規則 |

角色可由同一人或不同 agent 擔任，但**驗證必須獨立於實作**。

## 4. 成功標準

1. `dotnet build Judicial3.sln` 與 `dotnet test Judicial3.sln` 全綠。
2. `Judicial3.Legal` 的法源目錄與涵蓋圖測試通過，且私有資料 guard 測試通過。
3. 每個 Python 模組在 `MIGRATION.json` 有對應 C# 目標、階段、對照測試；未移植者 fail closed。
4. 法律 agent 可只靠 `legal-skills/` provider 內容與 `docs/AGENT_TASKS.json` 完成一項法源工作，不需讀程式。
5. 任一 agent 依 `03-AGENT-WORKFLOW.md` 可在不詢問架構問題的情況下推進一個可驗證單元。
6. `GOAL.md` 的 GATE-01–12 在工程、法律審查與正式勤務核准三層分別取得證據；工程測試不得替代法律或勤務驗收。

## 5. 變更治理

- 變更分層、契約、資料邊界、目錄權責：必須新增 ADR 於 `06-DECISIONS.md`，狀態至少 `PROPOSED`，經 Reviewer 後改 `ACCEPTED`。
- 變更法律內容：依 `AGENT_TASKS.json`，更新 `PROVENANCE.json` 雜湊，並通過 C# 法源測試。
- 變更移植階段或順序：更新 `05-MIGRATION-PLAN.md`（已廢止）前須先新增 ADR；`MIGRATION.json` 封存於 provider `docs/`，不得與現行架構矛盾。
- 文件與程式衝突時：以 `AGENTS.md` 與本目錄的 ACCEPTED 文件為準；程式若不同，視為缺陷。

## 6. 與既有文件的關係

- `AGENTS.md`：最高規範，本目錄不與其衝突。
- `product/AGENTS.md`、`judicial3-product/CONTRACTS.md`：產品開發契約，仍有效。
- `Legal-Skills-Taiwan/`：38 技能內容庫已刪除，內容已匯入 `legal-skills/` provider，不得平行新增相同內容。
- `legal-skills/`（原 `datasys/`）：法律技能權威 provider，法律內容的唯一權威位置；產品經 MCP 調用。
- `modern-web-guidance-src/`：上游來源，已以 Apache-2.0 vendor 於 `legal-skills/legal-skills-taiwan/vendor/modern-web-guidance/`，不整包複製。