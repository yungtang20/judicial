# 刪除執行清單（第三階段，2026-12-11）

使用者 2026-12-11 明示「全部執行」後執行。追蹤刪除僅在本隔離分支提交，未合併至 `main`、
未推送；live GitHub Pages 站台在合併前不受影響。磁碟刪除送回收桶，可復原。

## 追蹤刪除（git，`da50984a` 之後續 commit）

| 項目 | 內容 | 規模 | 復原方式 |
|---|---|---|---|
| C1 | `product/evidence/loop4-20261204/` 四臂 `raw-*.json` 精確複本：72 檔→8 組各保留首份，刪 64 份 | 約 163,725 LOC 冗餘 | `DEDUP_MANIFEST.json`（MD5→保留路徑對照）＋git 歷史 |
| C2 | `judicial3-product/evaluation/legal-sources/raw/` 47 HTML 快照（manifest.json 與 fetch 腳本保留） | 40,808 LOC | git 歷史；或 `fetch-legal-sources.mjs` 重抓 |
| C5 | `Legal-Skills-Chinese-main/English/` 英文鏡像 | 25,208 LOC | git 歷史 |
| A5 | `case-manager-preview/` 全目錄＋專屬 workflow | 2,414 LOC | git 歷史 |
| C3 | JS 雙原型：`01_規則/`、`00_資料/`、`02_評測/`、`02_網站/`、`03_轉換工具/`、根 `index.html`、`render.yaml`、`package.json`/`package-lock.json`（fast-check 隨原型退役） | 約 11,000 LOC | git 歷史 |

量測（刪除前後，同口徑 `git ls-files`）：追蹤文字 LOC 453,548 → 211,428（−53.4%）；
可執行程式 LOC 47,176 → 41,921（−11.1%，含前兩階段新增程式）。

## 磁碟刪除（gitignored，送 Windows 資源回收筒）

| 項目 | 路徑 | 規模 |
|---|---|---|
| A1 | `M1_diagnostics/rea/release/package/` | 2,398 檔／49.3 MB（`rea-agents-6.8.0.tgz` 保留） |
| A2 | `product/rea/` | 562 檔／13.1 MB |

## 第四階段追加執行（使用者明示全部執行）

- C4 收斂：`Legal-Skills-Taiwan/{skills,evals,tools,docs}` 複製至 `legal-skill/` 對應目錄
  （lint_tw/run_evals 以自身位置推導 ROOT，已實測 lint exit 0、evals 39/41 與遷移前一致；
  NOTICE/AGENTS/CHANGELOG/MCP 文件複本併入 `legal-skill/docs/`），tw-lint workflow 移至 repo 根
  `.github/workflows/tw-lint.yml` 並改 working-directory，原 `Legal-Skills-Taiwan/` 整目錄刪除
- A4：`Legal-Skills-Chinese-main/` 整目錄刪除（溯源 NOTICE 已複本保留，見 `legal-skill/docs/UPSTREAM_NOTICE.md`）
- `judicial3-product/evaluation/round0/runs/` 刪除（471 檔；GOLD/SCORING 鎖定檔保留）
- A3 磁碟：`.scratch/`、`M0_check/`、`M2_research/`、`M3_observations/` 與
  `judicial3-product/.scratch/`（保留 `surgical-refactor/`）送回收桶

## 第三階段追加執行（B 類＋I-11 handler）

- B2：LST 一次性轉換工具 7 支（985 LOC）
- B3：定義-only 型別 5 個（`AiConfig`、`IssueElementLink`、`IssueStatusChange`、`GapStatusChange`、`IssueCoverage`）
- B5：`tools/Judicial3.L0Check`、`Judicial3.L0WordCheck` 兩專案（未進 sln）
- B6：`templates/brief-formats.txt` 精確複本（runtime 讀 Desktop ui 副本，模板副本已刪）
- I-11：10 個不可達 handler 方法（178 行）隨派送項一併刪除

## 文件追蹤已知殘留（歷史文獻不改寫）

`product/` 歷史審計、`docs/audit/root-diagnosis/SIMPLIFICATION_AUDIT.md`、`DEAD_CODE_CANDIDATES.md` 等仍提及已刪路徑，
作為歷史紀錄保留；現行權威入口（根 `README.md`、`AGENTS.md`）已同步退役標記。
D 槽 `STRUCTURE.md`（repo 外）待 Librarian 後續同步。
