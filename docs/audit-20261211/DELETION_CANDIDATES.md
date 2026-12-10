# 刪除候選清單（未執行，待逐項核准）

> 本輪未刪除任何檔案。本檔為候選與證據；依 `DEAD_CODE_CANDIDATES.md` 規則，
> 每項須使用者逐項點頭、於隔離 worktree 刪除後複測全綠，始得合併。

## 「刪一半」分母結論（已驗證數字）

| 分母 | 總量 | 一半 | 可達性 |
|---|---:|---:|---|
| 磁碟全部文字（含 gitignored） | 1,460,854 LOC | 730,427 | 可達：gitignored REA bundle 870,186 LOC（59.6%）單項即過半，但屬本機工具非版控程式碼 |
| Git 追蹤文字 | 453,529 LOC | 226,765 | 數字可達（236,163，52.1%）但近七成來自刪除證據 JSON 複本，傷溯源 |
| 追蹤可執行程式（cs+py+js+mjs+cjs+ps1+sh） | 47,176 LOC | 23,588 | **不可達**：非主程式候選合計約 11,554 LOC（24.5%），刪滿一半必傷主程式或測試 |

誠實結論：若「程式碼庫」指執行期程式，刪一半而不破壞功能不可行，上限約四分之一。

## (A) 已宣告非主程式／版控外（GEM）

| # | 路徑 | 規模 | 證據 | 風險 |
|---|---|---:|---|---|
| A1 | `M1_diagnostics/rea/release/package/` | 870,186 LOC（磁碟） | gitignored `.gitignore:74`；追蹤碼零 import | 本機 REA 工具遺失（不可由 git 復原），建議先外備＋清單 |
| A2 | `product/rea/` | 84,181 LOC（磁碟） | gitignored `:77` | twlawbot 逆向觀察證據，刪後不可復原 |
| A3 | 根 `.scratch/`＋product `.scratch/`＋`M2/M3/M0` 診斷殘留 | 約 46,521 LOC（磁碟） | gitignored；但 `DEAD_CODE_CANDIDATES.md:67` 明示 `.scratch/surgical-refactor/` 保留 | 須逐子目錄排除封存項 |
| A4 | `Legal-Skills-Chinese-main/`（追蹤） | 50,316 LOC | `AGENTS.md:14` 唯讀上游；無執行期引用 | 治理溯源/NOTICE 鏈斷裂（高，非執行面） |
| A5 | `case-manager-preview/`（追蹤） | 2,414 LOC（cs 2,318） | `AGENTS.md:15` 未整合原型；第二套儲存/假名/備份；零專案引用 | 獨有 WinForms 工作流遺失；等價性未實機驗證（官方標 NOT_VERIFIED） |

## (B) 零引用小項

| # | 路徑 | 規模 | 證據 |
|---|---|---:|---|
| B1 | `evaluation/loop4/.../analysis-prompt.d-group-historical.txt` | 0 bytes 空檔 | `DEAD_CODE_CANDIDATES.md` §1 預言角色消失 |
| B2 | LST 一次性轉換工具 7 支（`tw_cleanup/tw_prepare/tw_range_fix/tw_audit_unchanged/mcp_call/tw_strip_pending/convert_zh_tw`） | 985 LOC | 程式碼/CI 零引用（僅文件命中）；刪後不可重跑當年轉換（內容已定版） |
| B3 | 定義-only 型別 5 個（`AiConfig`、`GapStatusChange`、`IssueCoverage`、`IssueElementLink`、`IssueStatusChange`） | 數十行 | 全追蹤 `.cs` 出現次數=1；反射/序列化未驗證，刪前須補查 |
| B4 | `tools/Judicial3.L0Check`（189）＋`L0WordCheck`（75） | 264 LOC | 未進 sln；與「保留 L0」裁示有衝突（根 `L0/` 537 LOC 屬另一套，保留） |
| B5 | 精確重複 `brief-formats.txt` 雙份 | 各 43 行 MD5 相同 | templates 副本讀取者未驗證 |

## (C) 重複實作／可收斂

| # | 路徑 | 可刪規模 | 前置條件 |
|---|---|---:|---|
| C1 | `product/evidence/loop4-20261204/{A,B,C,H}/run{1,2,3}/raw-*.json` 精確複本 | 冗餘 163,725 LOC（MD5 分組驗證：C/H 6 組、A/B FRAUD） | 先以 SHA256 manifest「每組保留 1 份」替代溯源；`evaluation.json` 四臂結論不同須保留 |
| C2 | `judicial3-product/evaluation/legal-sources/raw/` 47 HTML 快照 | 40,808 LOC | 執行期只讀 `manifest.json`（URL/SHA 由 manifest 記錄，`Program.cs:2129`）；刪後離線快照遺失、可由 `fetch-legal-sources.mjs` 重抓（端點可得性未驗證）；ProvenanceIntegrity 測試讀取範圍須逐一核對 |
| C3 | `01_規則/` JS 引擎 12 檔 | 3,023 LOC（其中僅 3 檔 862 LOC 被 `02_網站` 載入） | 須先退役靜態原型或完成與 C# `Judicial3.Legal` 的 parity；`browser-contract-test` 仍引用 |
| C4 | `Legal-Skills-Taiwan/skills/` 42 SKILL.md | 22,996 LOC | 長期收斂至 `legal-skill/` 後始可；現行 lint/evals CI 仍依賴，貿刪斷鏈 |
| C5 | `Legal-Skills-Chinese-main/English/` 鏡像 | 25,208 LOC | 僅損失上游英文參照，不影響中文溯源（相對低風險子集） |
| C6 | 評測管線三套（round0 pipeline＋loop4 ablation＋UiHarness 4,090 cs） | Agnes 分支約 25 LOC 至 UiHarness 全數 | `run.mjs` Agnes 分支與白名單敘事衝突（`DEAD_CODE_CANDIDATES.md` §2）；UiHarness 未進 CI 但被 loop4 引用，刪前確認 Phase3/4 證據封存狀態 |

## (D) 明確不可刪（政策/執行依賴）

`src/` 8 專案、7 xUnit＋Node 測試、`legal-skill/`（knowledge＋manifest 7,712）、
`lint_tw.py`＋`run_evals.py`＋evals cases、evaluation round0 runs 與 GOLD/SCORING 鎖定檔、
根目錄機關範本與 `SIX_STAGE_SPEC.md`。

## 試算路徑

- **甲（磁碟過半）**：A1＋A2＋A3 子集 ≈ 1,000,000 LOC（68.5%）。代價：本機工具/證據遺失，先外備。
- **乙（追蹤文字過半）**：C1 163,725＋C2 40,808＋C5 25,208＋C3 3,023＋A5 2,414＋B2 985＝236,163（52.1%）。
  不刪 C1 僅 16.0%，無過半可能。
- **丙（可執行程式）**：上限約 10,855 LOC（23.0%）。

## 執行流程（每項）

1. 隔離 worktree 刪該項（gitignored 者先外備＋SHA256 清單）。
2. 刪前基線：`dotnet test Judicial3.sln -c Release`、Node 測試、（涉 LST 者）`lint_tw.py`＋`run_evals.py` 全綠證據。
3. 刪除後複測同組；C1/C2 另驗 manifest 可追溯每一保留份。
4. 一次一 PR；同步 `AGENTS.md` 資產表。git 分支/worktree 刪除屬不可重建資料，另須明示確認。
