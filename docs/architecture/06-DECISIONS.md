# 06 決策紀錄（ADR）

格式：每筆決策記錄背景、決策、後果、狀態。狀態為 `PROPOSED`、`ACCEPTED`、`SUPERSEDED`。變更 ACCEPTED 決策須新增一筆，不得直接改寫歷史。

## DEC-001 以 judicial3-product 為唯一主程式

- 日期：2026-11-28
- 狀態：ACCEPTED（使用者決策）
- 背景：`judicial` 是正式產品（C#/.NET 10、WinForms、WebView2、SQLite）；`datasys` 是 Python 研究原型。
- 決策：主程式只保留 `judicial3-product/`；datasys 在移植期為唯讀對照來源，P4 後封存。
- 後果：所有新功能進 judicial；datasys 不再新增功能；兩邊不得平行維護同一邏輯。
- 回滾：若移植不可行，維持雙執行期，但需新的 ADR 與資料契約。

## DEC-002 以 legal-skill 為唯一 runtime 法律 skill

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：目前存在 `datasys/legal-skills-taiwan`、`judicial/Legal-Skills-Taiwan`（38 技能）、新 `judicial/legal-skill` 三個相鄰資產。
- 決策：`judicial/legal-skill/` 是唯一 runtime 入口；`Legal-Skills-Taiwan/` 是內容庫，逐項併入；`datasys` 版本是移植對照。
- 後果：agent 只載入 `legal-skill/`；不得新增第三份同名 skill；`Legal-Skills-Taiwan/` 在併入完成前只讀。
- 未決：38 技能的併入順序（見 OD-1）。

## DEC-003 全部移植到 C#，分階段進行

- 日期：2026-11-28
- 狀態：ACCEPTED（使用者決策）
- 背景：使用者選擇「全部移植到 C#」，但一次性重寫會破壞既有法律驗證鏈。
- 決策：P0–P4 分階段移植；契約先行、對照 fixture、fail closed；Python 保留至對照通過。
- 後果：短期仍有 Python 對照成本；長期單一執行檔與單一測試體系。
- 驗收：每個階段見 `05-MIGRATION-PLAN.md`。

## DEC-004 私有研究快取以外部資料源接入

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：使用者要求 Private 與 mwg 併入同一法律 skill；但 Private README 明定不得推送程式碼倉庫、不得外送。
- 決策：Private 以 `LST_PRIVATE_KNOWLEDGE` 外部本機路徑接入；repo 只保留 `PRIVATE_SOURCE.json` descriptor 與 `.gitignore`。
- 後果：skill 在邏輯上是單一入口，但資料不進 Git；未設定路徑時研究功能停用。
- 理由：在不違反資料限制的前提下滿足「同一 skill」。

## DEC-005 modern-web-guidance 以 vendor 子目錄納入

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：`modern-web-guidance` 是 Apache-2.0 的網頁平台技能，與法律領域無關。
- 決策：只 vendor `SKILL.md` 與 `LICENSE` 到 `legal-skill/vendor/modern-web-guidance/`，不整包複製 `node_modules`、`src`、`features`；標記 `scope: WEB_UI_ONLY_NOT_LEGAL`、`auto_load: false`。
- 後果：法律 agent 不會誤用網頁建議作法；授權檔保留；上游更新需重算雜湊。
- 未決：是否需要納入更多 guides（OD-2）。

## DEC-006 契約先行、fail closed、WITHHELD

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：法律錯誤不可用預設值補救。
- 決策：所有法律引擎先定不可變契約；未移植、未驗證、缺資料一律拒絕或標 PENDING/WITHHELD；不得回傳推測結果。
- 後果：功能上線速度較慢；但錯誤不會被靜默吞掉。

## DEC-007 公開快照以 SHA256 與 provenance 管理

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：公開條文可能被修改、撤下或誤植。
- 決策：每筆 `text_sha256` 由 `SHA256(UTF8(text))` 計算；載入時逐筆驗證；`PROVENANCE.json` 記錄來源、日期、雜湊與筆數。
- 後果：任何內容變更都必須同步更新雜湊；未更新則測試失敗。

## DEC-008 分支與未提交資產保護

- 日期：2026-11-28
- 狀態：ACCEPTED
- 背景：`judicial` 與 `datasys` 均有未提交變更。
- 決策：不得回滾、覆寫、stash 或提交使用者未提交變更；不得 force push；整併實驗在分支或 worktree 進行。
- 後果：所有 agent 開工前必須檢查 `git status` 與 SHA。

## DEC-009 文件為 agent 中立的唯一流程基準

- 日期：2026-11-28
- 狀態：ACCEPTED（使用者要求）
- 背景：使用者會更換 agent，流程不能只存在對話中。
- 決策：`docs/architecture/` 為唯一流程基準；`AGENTS.md` 提供入口；`MIGRATION.json` 與 `AGENT_TASKS.json` 為機器可讀工作來源。
- 後果：換 agent 時只需讀文件；文件與程式衝突視為缺陷。

## DEC-010 工作區目錄收斂為單一主專案＋分類支援區

- 日期：2026-11-28
- 狀態：ACCEPTED（使用者決策）
- 背景：`D:\工作用` 根目錄同時存在多個專案級目錄，難以辨識唯一產品與唯讀資產。
- 決策：`judicial/` 留在根目錄作為唯一產品專案；`datasys`、`modern-web-guidance-src`、`Legal-Skills-Taiwan-Private` 移入 `_refs/`；`OfficeCLI`、`ego-lite`、`opencode-system` 移入 `_tools/`。`datasys` 於根目錄保留同名 junction，維持 dev-venv 與既有絕對路徑可用。
- 後果：`02-FOLDER-STRUCTURE.md` 的「主程式外」路徑改為 `_refs/...`；`legal-skill` descriptor 與文件同步更新。實體位置以 `_refs/` 為準；`datasys` junction 僅為相容層，不得刪除或複製回根目錄。
- 驗證：搬移前後檔案數一致（private 272、mwg 11902、OfficeCLI 1302、ego-lite 287、opencode-system 7）；`datasys` 未提交變更 40 筆保留；dev-venv 與 `legal-skills-taiwan.exe` 經 junction 與新路徑皆可執行。
- 回滾：將 `_refs/*`、`_tools/*` 移回根目錄並移除 junction；文件路徑同步還原。

## DEC-011 法律技能權威改由獨立 provider 經 MCP 調用（ADR-0013）

- 日期：2026-12-11
- 狀態：ACCEPTED（使用者決策，見 `docs/adr/0013-legal-skill-provider-mcp-separation.md`）
- 背景：DEC-002/DEC-003 的「legal-skill 單一 runtime 內嵌＋Python→C# 移植」路線長期未收斂，權威分散於 judicial、datasys 與 _archive 三處。
- 決策：`legal-skills/`（原 datasys）為唯一法律技能權威（Python 規則＋MCP server＋技能資料夾＋catalog）；`judicial/` 只保留主程式與 MCP adapter，內嵌 `legal-skill/` 已刪除；移植路線廢止。
- 後果：所有新功能仍進 judicial（DEC-001 不變）；法律內容只在 provider 更新；NC-ND 內容本地限定不推遠端（ADR-0002 不變）。
- 驗證：Phase 1–3 雙跑對照 62/62、Legal 171/171、Architecture 28/28（2026-12-11 實測）。

## 待決事項

| 編號 | 問題 | 目前傾向 | 狀態 |
|:--|:--|:--|:--|
| OD-1 | 38 技能如何併入 `legal-skill/` | 已併入 provider（DEC-011），每項有 eval | ACCEPTED（DEC-011）|
| OD-2 | mwg 是否納入更多 guides | 目前只 vendor SKILL.md；需要時再擴 | PROPOSED |
| OD-3 | `Judicial3.Legal` 與 `Judicial3.Ai` 的邊界 | Legal 不連網；AI 只產結構化草稿 | ACCEPTED（暫定） |
| OD-4 | datasys 封存時點與 remote 去留 | 已改由 DEC-011 定案為 provider 權威（不封存）；remote 僅本地限定不推送 | ACCEPTED（DEC-011）|
| OD-5 | 38 技能與 `legal-skill` 的 SKILL.md frontmatter 是否統一 | 併入時統一為 `legal-skills-taiwan` 命名 | PROPOSED |