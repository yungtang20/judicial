# DEAD_CODE_CANDIDATES：死物候選清單（待使用者核准，未執行刪除）

**日期**：2026-11-11｜**對應票**：`.scratch/surgical-refactor/issues/10-stoploss-archive-baseline.md`
**處置原則**：本清單**不刪任何項目**（唯一例外：第 0 節已核准之單項，已於 2026-11-11 執行）。每項須使用者逐項點頭後才處理；刪除前先確認無其他票（01–09）正在使用。
**不在本清單的檔案**：第 5 節列出「明確保留、不得刪」的資產，供對照以避免誤刪。

---

## 0. 已核准並已刪除（唯一已執行項）

| 項目 | 位置 | 理由 | 證據 |
| --- | --- | --- | --- |
| `company-check.bat.bak-v1` | `D:/工作用/judicial/L0/`（不在本 repo 版控內） | 修改前備份；與現行 `company-check.bat` **位元組相同**，無獨立內容 | 刪除前兩檔 md5 皆為 `952367f34b420516b21097982865126f`；使用者 2026-11-11 核准 |

## 1. 舊 round0 腳本（評測管線已替役）

| 項目 | 位置 | 為何算死物 | 風險／依賴 | 建議處置 |
| --- | --- | --- | --- | --- |
| `run-ab-group-b.mjs` | `evaluation/round0/pipeline/` | Round 3 B 組專用腳本；現行唯一入口為 `run.mjs`（`--provider/--task`） | **高**：內含 B 組 prompt 原文，是 `ROUNDS_1_6_CLOSURE.md` 判定的再現證據，規則原文未另存於任何文件 | 暫**保留**；若確定要刪，先將規則原文抽成附錄再刪。管線重寫（票 01/02）時由該票一併決定 |
| `run-ab-group-c.mjs` | 同上 | Round 3/4 C 組專用腳本；同上已被 `run.mjs` 取代 | 同上（C 組規則原文） | 同上 |
| `run-ab-group-d.mjs` | 同上 | Round 6 D 組專用腳本；D 組規則將由票 02 併入**產品** prompt（單一事實來源） | 同上（D 組規則原文）；票 02 落地後此檔的規則來源角色消失 | 票 02 完成後再評估刪除 |
| `run-baseline*.mjs`、`stability.mjs`、`questions.mjs` | `evaluation/round0/pipeline/`（含 `run-baseline-v2.mjs`） | Round 1/2 的 Agnes 時代腳本 | **已於 Round 2（commit `06d34b8`）刪除**：目錄內現僅存 `run.mjs` 與上列三支 group 腳本 → **無殘留，非待刪項**（此列為查核結果） | 無 |
| `scores-provisional.json` | `evaluation/round0/runs/2026-11-10T08-12-53-930Z/` | 臨時計分（`PENDING_HUMAN_REVIEW`），已被 `ROUND_2_SCORED.md` 的 v2 計分取代 | 屬 run 原始資料；票 01／本歸檔均要求不刪 | **保留** |
| `baseline-sourcecheck.db` | `evaluation/round0/` | Round 0 `SourceCheck` 的合成資料庫；可由 `tools/Judicial3.SourceCheck` 隨時以新路徑重建 | 是當時 PASS 的實體證據；重建即非同一份位元 | 可刪（可重建）但**先不刪**，待點頭 |

## 2. Agnes 殘留

| 項目 | 位置 | 為何算死物 | 風險／依賴 | 建議處置 |
| --- | --- | --- | --- | --- |
| Agnes provider 分支（`AGNES_API_KEY`、`AGNES_BASE_URL`、`callAgnes`） | `evaluation/round0/pipeline/run.mjs`（2026-11-10 commit `10290e9` 以「quota fallback」名義加入） | Agnes 已於 Round 2 從正式管線移除；`agnes-ai.com` **不在** provider 白名單（`PLAN_v8.1.md` §5／§8 僅 `generativelanguage.googleapis.com`、`integrate.api.nvidia.com`）；保留它使「出站僅兩端點」的稽核敘事不成立 | 多取樣計分（票 01）初期可能仍需備援 provider；`run.mjs` 由票 01/02 重寫 | 由票 01/02 決定：移除，或降級為「**僅評測腳本、不進產品**」的明確註記 |
| `AGNES_API_KEY` fallback | `run-ab-group-b/c/d.mjs`（三檔第 10 行） | 同上；若上列腳本刪除則一併消失 | 同上 | 隨第 1 節決定 |
| Agnes 原始 run 資料（`2026-11-10T07-53-48-agnes`、`stability-2026-11-10T09-09-44-403Z`、`stability-agnes-agnes-2-5-flash-2026-11-10T12-15-55-362Z`）與 `STABILITY_AGNES_5x5.md` | `evaluation/round0/` | — | **停損判定的主證據與佐證** | **保留（不得刪）** |

## 3. WIP 分支與 worktree（git 資料，非檔案）

| 項目 | 位置 | 為何算死物 | 風險／依賴 | 建議處置 |
| --- | --- | --- | --- | --- |
| `wip/round0-checkpoint`（`1ec1521`） | 本 repo | 已被 `round1-agnes-provider` 取代；`git merge-base --is-ancestor` 證實為 HEAD 祖先（**無獨有 commit**） | 刪分支即失去該 ref；內容仍在 HEAD 歷史中 | 待點頭後 `git branch -d`（非本票執行） |
| `l0-privacy`（`b2e3776`）＋ worktree `D:/工作用/judicial/judicial3-privacy` | 本 repo＋外部目錄 | 2026-11-07「Initialize isolated judicial3 workspace」空殼（僅 `.git`／`.gitignore`／`CONTRACTS.md`）；實際 L0 工作改在 `tools/Judicial3.L0Check`；同為 HEAD 祖先、0 獨有 commit | 刪 worktree 會刪掉該目錄；需使用者核准 | 待點頭後 `git worktree remove` ＋ 刪分支 |
| `l0-wordcheck`（`b2e3776`）＋ worktree `D:/工作用/judicial/judicial3-wordcheck` | 同上 | 同上（對應 `tools/Judicial3.L0WordCheck`） | 同上 | 同上 |
| `round1-agnes-provider`（`d9c3d4a`，目前 checkout） | 本 repo | — | 現行工作分支（含本次全部未提交變更） | **保留** |
| `master`（`4d05523`） | 本 repo | 落後 HEAD 25 個 commit，僅為祖先 | 合併／重命名屬主線決定，非死物 | 保留，交主線 |
| git stash | — | — | `git stash list` 為空 | 無 |

## 4. 生成物／除錯暫存（可重建）

| 項目 | 位置 | 為何算死物 | 風險／依賴 | 建議處置 |
| --- | --- | --- | --- | --- |
| `ui-preview-data/`（WebView2 使用者設定檔＋`development.sqlite3`，**8.5 MB**） | `judicial3-product/.audit/` | UI 預覽重跑即重建 | 票 05 要求 flake 根因記錄進 `.audit` → 先確認不需引用 | 待點頭 |
| `ui-probe-d219b4c5/`（WebView2 profile＋`development.sqlite3`，**8.4 MB**） | `judicial3-product/.audit/` | UI 探測殘留，可重建 | 同上 | 待點頭 |
| `ui-preview-data/`（多個 `webview-*` profile＋sqlite，**468 MB**、最大單項） | `D:/工作用/judicial/.audit/` | 逐次 UI 執行累積的瀏覽器 profile，可重建 | 位於 repo 外；含歷次 UI 實測的 `case_files` 或許有追溯價值 | 待點頭（建議先確認 `case_files` 是否為唯一副本） |
| `ui-capture-data-20261108/`、`verification-current-20261108/`、`verification-pwsh-20261108/`、`verification-repair-20261108-run2/`（各 18–96 KB） | `D:/工作用/judicial/.audit/` | 2026-11-08 一次性驗證輸出 | 為當時驗證證據 | 待點頭 |
| `check-debug-out.txt`、`check-debug-out2.txt`、`~out3`、`~out4`、`~out5`（各約 2 KB） | `D:/工作用/judicial/.audit/` | 同一檢查反覆執行 5 次的輸出，內容近乎重複 | 僅保留最新 1 份即可追溯 | 待點頭（建議留 1 刪 4） |
| `check-debug.ps1` | `D:/工作用/judicial/.audit/` | 一次性除錯腳本 | 若仍可重跑則非死物 | 待點頭 |
| `current-ui-20261108.png`、`login_browser.log` | `D:/工作用/judicial/.audit/`、`D:/工作用/judicial/` | 一次性截圖／瀏覽器登入日誌 | 截圖為當時 UI 快照（歷史證據） | 待點頭 |
| `sourcecheck-storage-repair-20261108-01.db`（＋`.db-shm`、`.db-wal`） | `D:/工作用/judicial/.audit/` | 2026-11-08 儲存修復的合成 DB，可重建 | 同上 | 待點頭 |
| `artifacts/`、`.tools/.store/.stage/` | `judicial3-product/` | 建置輸出與工具快取（`.gitignore` 已排除） | 無 | 可隨時清除（重建成本低）；待點頭 |
| `docs/audit/root-diagnosis/judicial3_新專案開發計畫書_v8_pstack_CSharp_NET_MVP.md`（42,716 bytes） | `D:/工作用/judicial/` | **與 `PLAN_v8_ORIGINAL.md` 位元組相同**（md5 皆 `f87d9e75ceffc4c3a10b018fa7b3f560`），已封存於 `.scratch/surgical-refactor/` | 該檔名是使用者慣用入口；刪除會少一個可讀位置 | 建議保留（或改為指向封存處的說明），交使用者決定 |
| `project-alignment.tsv` | `D:/工作用/judicial/.audit/` | PLAN_v8.1 修訂依據之一（已被引用） | 被引用即非死物 | **保留** |

## 5. 明確保留、不得刪（避免誤刪）

- `evaluation/round0/runs/` 全部 20 個 run 目錄（含 Agnes run、未完成 run）——停損證據與再現基礎。
- `GOLD_CASES_v0.1.json`／`v1.0.json`、`SCORING_LOCK_v0.1.json`／`v1.0.json`——核定資產與前版對照（不覆寫原則）。
- `evaluation/round0/*.md`（ROUND_0–6、`STABILITY_AGNES_5x5.md`、`APPROVAL_RECORD_2026-11-10.md`、本次新增之 2026-11-11 系列）。
- `judicial3_goal_v1.1/docs/goals/**`（Goal v1.1 主文件與 annex：`EVALUATION_v1.0.md`、`RE_v1.2.md`、`PROCEDURAL_RULES_v0.1_DRAFT.md`、`PROCEDURAL_RULES_v1.0.md`）。
- `.scratch/surgical-refactor/`（計畫書 v8.1、v8 原文封存、票冊）。
- `src/`、`tests/`、`tools/`、`templates/` 之版控檔案。

---

## 執行前置需求（供使用者決策）

1. 第 1–4 節每項皆需**逐項核准**；未列於第 0 節者一律不動。
2. 涉及 git（第 3 節）者為**資料刪除**（不可由檔案重建），需明確確認。
3. `run.mjs` 與三支 group 腳本的處置由票 01/02 決定，避免與其檔案所有權衝突。
