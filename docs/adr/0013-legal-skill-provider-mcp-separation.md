# ADR-0013：法律技能權威獨立於主程式，產品經 MCP adapter 調用

- 日期：2026-12-11
- 狀態：ACCEPTED（2026-12-11 合併並實施完成，見文末後續狀態）
- 關聯：`legal-skill/MIGRATION.json`（P0–P3 移植路線）、ADR-0002（臺灣化技能包本地限定）、ADR-0011（分離產品限制與法律評估）、`GOAL.md` GATE、hub `STRUCTURE.md`

## 背景

- 現況盤點（2026-12-11 實測）：本 repo 同時包含唯一主程式 `judicial3-product/` 與 `legal-skill/`。`legal-skill/skills/` 有 44 個技能資料夾（含 3 個 `_regression_*`），公開法源快照權威位於 `legal-skill/knowledge/public`（2026-11-28 起）。
- 產品載入方式：`LegalSkillLayout.cs` 向上搜尋父目錄尋找 `legal-skill` 資料夾（或環境變數指定），無版本約定、無呼叫契約。
- Python 參考實作 `datasys`（24 個 CLI 子命令、測試紀錄 416 passed）文件上定義為凍結唯讀對照，但實測 2026-12-10 仍在更新（`c5b1ec4`），形成雙邊權威漂移。
- `MIGRATION.json` 的 Python→C# 移植路線：P0–P2 仍 `IN_PROGRESS`（`updated_on` 2026-11-30），`Judicial3.Legal` 已有 39 個 `.cs` 檔案。移植未完成亦未取消，兩邊長期綁定。
- 規則矛盾：datasys `AGENTS.md` 定義本機唯一開發工作區在 datasys；本 repo `AGENTS.md` 定義 datasys 移植期只讀對照，`legal-skill/SKILL.md` 定義 datasys 快照不得回寫。
- MCP（`taiwan-legal-db`、`tw-legal-rag`）目前僅供 agent 主機使用，產品程式未經 MCP 調用法律能力。
- 使用者決策（2026-12-11）：主程式與法律 skill/MCP 必須分開，主程式經介面調用；採「先建橋、再搬家、最後拆舊路」重新執行（Phase 0–4，見決策第 7 點）。

## 決策

1. **權威唯一化**：法律技能權威為 datasys 轉正的 provider repo（Python 規則實作、`knowledge/`、技能資料夾、tools/evals）。`judicial/legal-skill/` 不再是權威位置，於 Phase 3 搬遷完成後移除。`_archive` 中 R28 唯一來源的處置（匯入權威 repo 或明確封存）於 Phase 0 盤點定案，不得刪除。
2. **呼叫介面**：產品以 `ILegalSkillClient`（位於 `Judicial3.Legal` 專案內，契約先行）調用，實作經 MCP stdio client 連接 provider MCP server。介面方法對應 datasys CLI 核心子命令，首批包裝 `analyze`、`interview-replay`、`law-lookup`、`verify-source`，其餘逐步包裝。
3. **Fail closed**：尚未包裝為 MCP 的功能，產品不得以推測或替代規則冒充結果。輸出語意沿用 ADR-0011 分欄（`legal_assessment` / `product_field_use`），法律結論固定 `WITHHELD`。
4. **授權邊界不變**：38 個收斂技能源自 CC BY-NC-ND 上游（ADR-0002），provider 維持本地限定：不推 remote、不公開、不嵌入可散布的產品安裝包。產品部署形式（本機 sidecar 或使用者自備）於 Phase 1 定案。
5. **閘門不放寬**：datasys 的 `release_gate=NOT_READY`、`field_use=NOT_PERMITTED`、`legal_review=NOT_VERIFIED` 維持不變；MCP 化是呼叫方式變更，不代表正式上線或法律驗收通過。本 repo 五門 GATE 狀態亦不變。
6. **規則統一**：本 ADR 合併後，`MIGRATION.json` 移植路線與「datasys 只讀對照」表述於 Phase 4 文件更新時廢止/改寫。過渡期（Phase 1–2）：datasys repo 內開發依其 `AGENTS.md`；本 repo main 工作樹維持唯讀，變更一律在隔離 worktree 進行。
7. **遷移階段（每階段 human_signoff）**：
   - Phase 1 建橋：provider MCP server 骨架＋產品 adapter（隔離 worktree 分支）。
   - Phase 2 雙跑對照：同一批合成案例（datasys holdout 16 案＋本 repo evals 39 案）新舊路徑輸出差異報告。
   - Phase 3 搬家拆路：44 個技能資料夾與 `knowledge/public` 遷入權威 repo，移除 `legal-skill/` 路徑搜尋載入，hub 路徑/junction 更新（逐項核准）。
   - Phase 4 文件收尾：`AGENTS.md`、`MIGRATION.json`、`STRUCTURE.md` 與總覽更新一致。

## 已考慮的替代作法

- **完成 C# 移植（MIGRATION 原路線）**：已有 39 個 `.cs` 檔案，但 P3 未完且雙重維護持續；使用者已決策改由介面調用，故廢止。
- **同 repo 分專案維持**：仍屬路徑耦合，不是真正分開與可呼叫。
- **直接搬家不建橋**：主程式立即損壞，且無回滾路徑。

## 後果

- 短期（Phase 1–2）：新舊兩路徑並存增加維護面，以雙跑對照控制風險；`LegalSkillLayout` 路徑搜尋僅作過渡 fallback。
- 部署：產品執行時需要本機 Python MCP sidecar（版本鎖定、啟動方式於 Phase 1 定案）；受 ADR-0002 限制，技能文字不得隨安裝包散布。
- datasys 由 `_refs/` 唯讀對照轉正為權威 repo，需 hub 層核准與路徑更新（Phase 3），根目錄 junction 相容性保留。
- 本 ADR 未合併前，main 上的 `MIGRATION.json` 與 `AGENTS.md` 規定仍有效；本分支內容不代表已生效決策。

## 驗收

- Phase 0：本 ADR 經 human_signoff 合併至 main 後，Phase 1 方可開始。
- 盤點證據（2026-12-11 實測）：技能資料夾 44 個、datasys CLI 子命令 24 個、`Judicial3.Legal` 39 個 `.cs` 檔案、`LegalSkillLayout.cs` 路徑搜尋載入。
- Phase 1 另定驗收：首批四個 MCP 工具與 CLI 輸出逐欄一致（合成案例）；adapter 契約測試通過。

## 後續狀態（2026-12-11 Phase 3 完成）

- Phase 1–3 已實施並合併至本機 main：MCP adapter 與接線（judicial `da792134`/`0af97d73`）、權威 repo 移至 `legal-skills/` 並匯入 44 技能與 R28（`e9adc31`）、catalog 載入取代（`d1aa6d55`/`813495c`）、刪除 `judicial/legal-skill/`（`d3e577e8`），judicial 已於同日 push 至 origin。
- 本 ADR 狀態已更新為 ACCEPTED；決策由 `06-DECISIONS.md` DEC-011 追認生效。
