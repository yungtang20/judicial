---
doc_id: TODO-001
title: judicial3 v8.1/產品規格執行與證據導向待辦
status: DRAFT
version: 1.1
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: e91be64e240797a455213fb1f269e2f509df408c
baseline_remote_commit_note: 2026-11-16 歷史基線：先前版本曾以 fa03b1c902f4d088d8faef7c778f2d571a693a52 與 PR #7（head b70f289dba7b6d14e6e7ea709ea3b5454403be17）為基準；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
reported_local_commit:
reported_local_commit_verification:
reported_local_commit_note: 2026-11-16 先前版本曾以 ebc334a878a3196b695798a5f0035d9103ac34ef 做為 reported_local_commit；該歷史於 2026-11-16 因憑證清除重寫，舊 commit 不可解析。
candidate_pr: 7
candidate_pr_branch: fix/matt-privacy-traceability-20261113
candidate_pr_head: b70f289dba7b6d14e6e7ea709ea3b5454403be17
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
candidate_pr_status: DRAFT_NOT_MERGED
upstream_deidentification_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
runtime_verification: NOT_VERIFIED
verification_scope: 本次 GitHub Issues/PR7/Actions 原始快照與產品七份文件靜態比對；未修改任何 GitHub Issue、PR、repo 或使用者 D 槽

ssot_references:
  - ./ACCEPTANCE.md
  - ./ACCEPTANCE_INDEX.csv
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./rule.md
  - ./SECURITY.md
  - ./ISSUE_STATUS_SNAPSHOT.csv
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/evaluation/round0/SCORING_LOCK_v1.1.json
  - ../judicial3-product/evaluation/round0/GOLD_CASES_v0.2.json
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
---

# judicial3 — todo.md

> **工作清單（尚非完成報告）**。此檔是任務、順序、相依與證據狀態的索引；功能規範只引用既有 SSOT，驗收條件以 [`ACCEPTANCE.md`](./ACCEPTANCE.md) 為準。`TODO_INDEX.csv` 可匯入工作管理工具。**本次沒有執行測試、修正程式、合併 PR 或異動 Issues；所有新 TODO 都先維持 `OPEN`／`NOT_ACCEPTED`。**
>
> **測試資料**：這一階段只使用虛構案件。最新使用者政策 `SEC-DEC-20261114-01` 為「去識別化＋使用者每次檢視確認＋授權供應商與用途範圍內，方可放行該次 AI 副本」；缺核准文號不是額外程式硬閘，但這不免除個資、保密及權責規範。去識別化本身及實機外傳均未驗收。

## 接續工作紀錄（2026-11-14）

此節記錄中斷時的工作，不代表產品驗收。下方原有 GitHub、PR 與本機狀態表是較早的快照，恢復工作時須重新核對。

- 已推送的 `main` 提交為 `48ae053`，包含根目錄 README 與 Git 追蹤檔案整理；從最新版本移除的暫存、建置產物及驗證資料仍留在本機，舊 Git 歷史仍存在。
- `judicial3-product/` 有上一輪未提交的程式、測試與案例集變更。使用者要求停止時，桌面與出站整合工作尚未完成，相關代理已取消；取消後的工作樹及測試結果尚未重新驗證。不得把這些修改視為已提交或已驗收。
- `FRAUD_CASES_v0.1.json` 是未提交的虛構案例集。鎖檔記錄的 SHA-256 為 `AAA1DBE50DCC7DADC3C4CA8A9DE00D20B369B8CD95B38503A3E71834B31844B2`；人工及法律審查均為 `NOT_REVIEWED`。不得原地修改鎖定版本。
- `48ae053` 的待提交內容曾在隔離副本執行 `dotnet test Judicial3.sln -c Release --nologo --verbosity quiet`，六個測試專案合計 259 項通過；這不驗證未提交工作樹、桌面實機、外傳政策或法律品質。原測試副本位於 `C:/Users/yungtang/AppData/Local/Temp/tmp.vI1lTiPmJx`。

### 恢復後依序處理

- [ ] 只讀核對 Git 狀態、目前 `main`、未提交差異及取消代理後的檔案狀態；保護既有資料和證據，不執行 reset、clean 或覆寫。
- [ ] 完成桌面 `ai.prepare` 預覽、明確確認、`ai.send` 及元素級結果呈現。預覽須顯示本次實際外傳的使用者內容與 system prompt，並核對案件、版本、供應商及模型；取消、重播、切案或內容變動不得送出。
- [ ] 補齊外傳安全與資料寫入負例：確認授權供應商及用途，避免未確認的自動重試；驗證參與者或來源變動、晚到回覆、問句批次失敗的阻擋與原子回滾。授權不明或保護未完成時保持阻擋，不使用真實案件測試。
- [ ] 接通經核對的法源版本與案件引用，完成事實、證據缺口、問句、回答、動態追問及偵查品質檢查的詐欺垂直流程；包含犯罪可能不成立與證據不足反例。
- [ ] 修正 `judicial3-product/evaluation/round0/pipeline/run.mjs` 與新版元素級輸出契約不一致的檢查，同時保護既有鎖版評分、舊案例與歷史評測資料；先確認對離線重算的影響。
- [ ] 使用完全虛構資料執行建置、回歸、失敗注入及實際桌面流程，保存原始輸入與輸出；逐案列出待人工法律審查的結果及尚未驗證限制。
- [ ] 驗證後再分離本次變更與使用者既有修改，更新相關規格，提交並推送經核對的變更；不得將測試通過或模型自評寫成法律品質已獲人工驗收。

## 0. 審查快照及關鍵更正

| 項目 | 直接查核結果 | 意義 |
| --- | --- | --- |
| GitHub Issues | **33 張純 Issue（16 open、17 closed）**；詳見 [`ISSUE_STATUS_SNAPSHOT.csv`](./ISSUE_STATUS_SNAPSHOT.csv) | 不能把 Issue close 當產品 PASS；快照日 2026-11-14。 |
| GitHub `main` | [`fa03b1c902f4`](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52) | SQLite schema v11；與 PR7 不同。 |
| 本機工作樹 | 使用者上傳文件聲稱 `ebc334a878a3` 且有未提交變更；**未能直接讀到 D 槽** | `LOCAL_REPORTED`，第一件事先核對，**不可先 pull/rebase/reset/clean**。 |
| [Draft PR #7](https://github.com/yungtang20/judicial1/pull/7) | open/draft，head `b70f289dba7b`；schema v12、AI 一次性預覽/稽核候選 | [CI run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595) 結果 success；Windows WebView2 真人、實際 PoC、機關環境未驗收。 |
| 第三方去識別化 | [`data-deidentification@1f7b929`](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968) | MIT／TypeScript、本機處理候選；**未整合到 judicial3**。 |
| 驗收契約 | [`ACCEPTANCE.md`](./ACCEPTANCE.md) 48 個 `ACC-*`，含 `ACC-B0-00` | 本檔每項工作至少映射驗收 IDs；本次 48/48 均有任務承接，尚無新的 PASS。 |

### 不可忽略的 5 個衝突

1. **舊 #32 vs 最新政策**：已關 [#32](https://github.com/yungtang20/judicial1/issues/32) 記「同案件同類別授權記帳，後續免逐次確認」，與使用者 2026-11-14 **每次外傳重新預覽/明確確認**直接衝突。以最新業務決策擬變更，需回頭檢查 #32 實作、PR7 行為及負例；不得用舊設定跨次開鎖。**不擅改 #32 本體或將其重新開啟。**
2. **已關 #29 vs main 部分寫入**：`main` 的 `GenerateQuestionsAsync` 在迴圈內對每題呼叫 `AddQuestion`；若第 3 題來源引文錯誤，前兩題可能已入庫。PR7 有 `AcceptAiQuestionBatch` 候選補強；兩個分支都必須按 `ACC-M0-03` 實際故障注入，不以註解取代證據。
3. **已關 #30 vs schema**：main v11（`ai_operation` v10 已存在）；PR7 v12 另加 `output_sha256` 與交易路徑。不可只因 Issue #30 關閉就聲稱 main v12。
4. **PR7 success ≠ 可以合併/正式使用**：PR #7 仍 Draft；CI 證明指定 commit 自動測試的結果，未證明 Windows 真 GUI、剪貼簿、實際授權條件、法律品質。先核對與 main/base 差異、阻擋條件及原本本機 worktree。
5. **黃金案例版本落差**：`APPROVAL_RECORD_2026-11-11.md` §6 核准 `GOLD_CASES_v0.2`，但 `SCORING_LOCK_v1.1.json.caseSet.approvedFile` 仍寫 v1.0；必須顯式 reconcile，不修改舊鎖版、不把 7 案和 10 案混算。

## 1. 任務狀態的五維欄位（不得用 Done 一欄概括）

| 維度 | 說明 |
| --- | --- |
| `decision_status` | `PROPOSED`／`DECIDED_POLICY`／`DECIDED`／`SUPERSEDED`，是否有真正決策。 |
| `code_basis` | `MAIN_*`、`PR7_*`、`UPSTREAM_ONLY`、`LOCAL_REPORTED`、`NOT_IMPLEMENTED`，表明在哪條線索讀到程式。 |
| `test_evidence` | `CI_..._SUCCESS` 只限固定 SHA；或 `NOT_RUN`／`NOT_VERIFIED`，不擴及其他環境。 |
| `acceptance_state` | `NOT_ACCEPTED`、`PENDING_HUMAN_REVIEW`、`ACCEPTED`；僅依 `ACC-*` 證據和權責人簽認。 |
| `task_state` | `OPEN`、`IN_PROGRESS`、`BLOCKED`、`READY_FOR_REVIEW`、`CLOSED_WITH_EVIDENCE`；變更須附 evidence manifest。 |

「有候選程式」不必重寫一次；應做差異審查、最小補丁、負例回歸。P0 先保護源碼與安全，再開新功能。當任何基線 commit 改變，任務的 `code_basis/test_evidence` 需重新核對，不能只換日期。

## 2. 分階段安排與退出條件

| Stage | 檢查點 | 完成判準 | 必要前提 |
| --- | --- | --- | --- |
| **S0** 現況/契約鎖定 | Git 狀態、政策 #32 衝突、金案例與尺規、PR 差異 | 工作樹留存證據；需求衝突有明確決策；評測版次對齊 | 無，完全先做只讀核對 |
| **S1** P0 安全及資料閉環 | 本機預覽、一次性確認、問句原子性、schema/快照、PoC 契約與離線依賴 | 負例可跑，候選程式在隔離環境有對應測試，未覆寫原庫 | S0 |
| **S2** 去識別化 PoC | A/B 只替換遮蔽偵測核心；24+6 虛構測例 | 比較有原始指標、輸入輸出 hash、錯誤個案與 Go/No-Go；未過不採用 | S1，且模型/法源不變 |
| **S3** 法律垂直切片 | 官方法源最小集、罪名與要件、資料契約、問句、追問、品質檢查 | 逐個 Case/Fact/Element/Question 可追溯且有測試；不虛稱正式法律裁決 | S0 版次鎖定及資料契約決策 |
| **S4** 實機/法律驗收 | L0/G0/G1/B0/M0 的指定版本/環境/案例報告 | 各 Gate 附原始證據與人工結論；豁免另列不作 PASS | S1–S3 對應模組 |
| **S5** 收尾治理 | Git 跟蹤產物盤點、文件一致性、Agent 與 Scope | 刪除前另取明確授權，變更無未解決衝突 | S4、排除業務阻擋 |

### 先做的最小有效三步

- **第一步（只讀）**：`TODO-001` + `TODO-002`：確認本機 worktree 是否已有 PR7 功能、`main` 與 PR7 哪些差異仍需處理，建立可恢復 checkpoint。**不得在未核對 dirty worktree 前執行 reset/clean/rebase。**
- **第二步（安全契約）**：`TODO-003` + `TODO-008`：以虛構資料證明「每次確認」而不是同類別永久解鎖；第 3 題失敗不留前兩題。這是已關舊票與現行使用者政策的交叉回歸。
- **第三步（小型 PoC）**：`TODO-005` + `TODO-006`，完成 24+6 測例的預註冊及離線封裝 Spike；確認有能力測且沒有新網路旁路，再執行 `TODO-007`。**A/B 無可靠改善則不引入上游 TS 模組。**

## 3. 待辦總覽（每列均為 OPEN，不以 Issue state 推論完成）

| Task | 優先 | 階段 | 作業／候選實作現況 | GitHub | 驗收映射 |
| --- | --- | --- | --- | --- | --- |
| `TODO-001` | **P0** | S0 | 核對本機 HEAD、dirty worktree 與三基線差異（`LOCAL_REPORTED`） | — | `ACC-L0-07` 等 1 項 |
| `TODO-002` | **P0** | S0 | PR #7 與 main 的差異、安全審查與合併門檻（`PR7_CODED`） | [#7](https://github.com/yungtang20/judicial1/issues/7) | `ACC-L0-01` 等 3 項 |
| `TODO-003` | **P0** | S0 | 每次外傳需重新確認：清算 #32 舊記帳與最新政策衝突（`DECIDED_POLICY_PR7_CANDIDATE`） | [#32](https://github.com/yungtang20/judicial1/issues/32), [#11](https://github.com/yungtang20/judicial1/issues/11), [#9](https://github.com/yungtang20/judicial1/issues/9), [#16](https://github.com/yungtang20/judicial1/issues/16) | `ACC-G0-01` 等 6 項 |
| `TODO-004` | **P0** | S1 | PR #7 Windows WebView2 真人出站預覽 E2E（`PR7_CODED`） | [#11](https://github.com/yungtang20/judicial1/issues/11), [#9](https://github.com/yungtang20/judicial1/issues/9) | `ACC-G0-01` 等 7 項 |
| `TODO-005` | **P0** | S1 | 去識別化 PoC 測試集與 A/B 契約預鎖（`DESIGN_ONLY`） | — | `ACC-G0-06` 等 3 項 |
| `TODO-006` | **P0** | S1 | 固定上游 TS 引擎、MIT/SBOM、離線 WebView2 封裝 Spike（`UPSTREAM_ONLY_NOT_INTEGRATED`） | — | `ACC-G0-05` 等 3 項 |
| `TODO-007` | **P0** | S2 | 去識別化 A/B 與使用者確認閉環 PoC（`NOT_IMPLEMENTED`） | — | `ACC-G0-05` 等 6 項 |
| `TODO-008` | **P0** | S1 | AI 問句整批原子性與來源引文負例（`MAIN_RISK_PR7_CANDIDATE`） | [#3](https://github.com/yungtang20/judicial1/issues/3), [#29](https://github.com/yungtang20/judicial1/issues/29), [#10](https://github.com/yungtang20/judicial1/issues/10) | `ACC-M0-03` 等 2 項 |
| `TODO-009` | **P0** | S1 | AI 快照、STALE、回答/法源變動與 v11→v12 稽核（`PR7_CODED_MAIN_PARTIAL`） | [#5](https://github.com/yungtang20/judicial1/issues/5), [#10](https://github.com/yungtang20/judicial1/issues/10), [#30](https://github.com/yungtang20/judicial1/issues/30) | `ACC-M0-04` 等 3 項 |
| `TODO-010` | **P0** | S0 | 鎖版對齊 GOLD_CASES v0.2 與 SCORING_LOCK v1.1（`EXISTING_ASSETS_CONFLICT`） | [#24](https://github.com/yungtang20/judicial1/issues/24) | `ACC-B0-00` 等 2 項 |
| `TODO-011` | **P1** | S3 | 法源最小集、施行時點、來源授權與 robots 決策（`PARTIAL_ASSET`） | [#19](https://github.com/yungtang20/judicial1/issues/19), [#26](https://github.com/yungtang20/judicial1/issues/26), [#13](https://github.com/yungtang20/judicial1/issues/13) | `ACC-G1-01` 等 7 項 |
| `TODO-012` | **P1** | S3 | 第一條詐欺垂直切片 MVP 的範圍與排除項（`DECISION_PENDING`） | [#18](https://github.com/yungtang20/judicial1/issues/18), [#12](https://github.com/yungtang20/judicial1/issues/12) | `ACC-B0-01` 等 4 項 |
| `TODO-013` | **P1** | S3 | 構成要件—事實—證據—問句—回答型別級契約（`MAIN_PARTIAL`） | [#20](https://github.com/yungtang20/judicial1/issues/20), [#19](https://github.com/yungtang20/judicial1/issues/19) | `ACC-M0-01` 等 4 項 |
| `TODO-014` | **P1** | S3 | 智慧問句 I/O、缺口、角色與中立性檢查（`MAIN_ROLE_PROMPT_ONLY`） | [#21](https://github.com/yungtang20/judicial1/issues/21) | `ACC-B0-05` 等 3 項 |
| `TODO-015` | **P1** | S3 | 動態追問：缺口/矛盾驅動、停止條件（`NOT_IMPLEMENTED_FULL`） | [#22](https://github.com/yungtang20/judicial1/issues/22) | `ACC-B0-05` 等 3 項 |
| `TODO-016` | **P1** | S3 | 偵查品質檢查 v1 與誤判回報（`NOT_IMPLEMENTED_FULL`） | [#23](https://github.com/yungtang20/judicial1/issues/23) | `ACC-B0-06` 等 3 項 |
| `TODO-017` | **P1** | S4 | 法律品質固定版基線、A/B、逐案人工盲評（`HISTORICAL_RUNS_ONLY`） | [#24](https://github.com/yungtang20/judicial1/issues/24) | `ACC-B0-00` 等 11 項 |
| `TODO-018` | **P1** | S4 | 詢問場次、身分有效期、權利告知人工責任（`STORAGE_PARTIAL`） | [#20](https://github.com/yungtang20/judicial1/issues/20), [#21](https://github.com/yungtang20/judicial1/issues/21), [#22](https://github.com/yungtang20/judicial1/issues/22) | `ACC-M0-05` 等 2 項 |
| `TODO-019` | **P1** | S4 | 條陳純文字收口、舊 Word CTA 與正式公文分流（`LOCAL_REPORTED_PR7_CANDIDATE`） | [#4](https://github.com/yungtang20/judicial1/issues/4), [#17](https://github.com/yungtang20/judicial1/issues/17), [#31](https://github.com/yungtang20/judicial1/issues/31), [#34](https://github.com/yungtang20/judicial1/issues/34) | `ACC-M0-06` 等 2 項 |
| `TODO-020` | **P1** | S4 | 備份還原、schema v11/v12 與來源失效全測（`PARTIAL_CODE`） | [#8](https://github.com/yungtang20/judicial1/issues/8), [#30](https://github.com/yungtang20/judicial1/issues/30) | `ACC-M0-08` 等 4 項 |
| `TODO-021` | **P1** | S4 | L0 公司環境相容與既有豁免再確認（`PR7_BUILD_ARTIFACT`） | [#11](https://github.com/yungtang20/judicial1/issues/11) | `ACC-L0-01` 等 7 項 |
| `TODO-022` | **P1** | S4 | 票務衝突清算與關閉票回歸條件（`DOC_ONLY`） | [#25](https://github.com/yungtang20/judicial1/issues/25), [#12](https://github.com/yungtang20/judicial1/issues/12), [#1](https://github.com/yungtang20/judicial1/issues/1), [#2](https://github.com/yungtang20/judicial1/issues/2), [#3](https://github.com/yungtang20/judicial1/issues/3), [#5](https://github.com/yungtang20/judicial1/issues/5), [#9](https://github.com/yungtang20/judicial1/issues/9), [#10](https://github.com/yungtang20/judicial1/issues/10), [#16](https://github.com/yungtang20/judicial1/issues/16), [#27](https://github.com/yungtang20/judicial1/issues/27), [#28](https://github.com/yungtang20/judicial1/issues/28), [#29](https://github.com/yungtang20/judicial1/issues/29), [#30](https://github.com/yungtang20/judicial1/issues/30), [#32](https://github.com/yungtang20/judicial1/issues/32) | `ACC-G0-03` 等 4 項 |
| `TODO-023` | **P2** | S5 | 刪除候選盤點與 CI 產物污染防治（`PR7_CI_PRESENT_CLEANUP_PENDING`） | [#6](https://github.com/yungtang20/judicial1/issues/6), [#33](https://github.com/yungtang20/judicial1/issues/33), [#34](https://github.com/yungtang20/judicial1/issues/34) | `ACC-G0-10` 等 2 項 |
| `TODO-024` | **P2** | S5 | AGENTS.md、SCOPE.md 與全集一致性審查（`DOC_DRAFT_COMPLETE_RUNTIME_NOT_VERIFIED`） | [#12](https://github.com/yungtang20/judicial1/issues/12), [#25](https://github.com/yungtang20/judicial1/issues/25) | `ACC-M0-12` 等 2 項 |
| `TODO-025` | **P1** | S4 | Provider 失敗、日誌與金鑰不外洩的回歸（`PARTIAL_CODE`） | [#11](https://github.com/yungtang20/judicial1/issues/11), [#16](https://github.com/yungtang20/judicial1/issues/16) | `ACC-G0-09` 等 3 項 |

**說明**：GitHub 連結是關聯 Issues，不代表新的工作已在 GitHub 建票，也不是一對一關聯。完整 `acceptance_ids`、依賴與完成條件以 [`TODO_INDEX.csv`](./TODO_INDEX.csv) 為準。部分任務引用「已關閉」的 Issue 是為了重測衝突，並非擅自將其重開。

## 4. 任務卡：唯一的 DoD（Definition of Done）

下一張表是**可驗證的退出條件**，不自創政策與產品真實性承諾；只列「何種證據足以結束這項任務」。所有結果均要求附 Git SHA、dirty status、命令/環境、負例原始輸出、exit code、SHA-256、Review 結論，並填入 [`EVIDENCE_MANIFEST_TEMPLATE.json`](./EVIDENCE_MANIFEST_TEMPLATE.json) 的複本。

| Task | 前置任務 | 有權完成者 | 完成條件（尚未執行） |
| --- | --- | --- | --- |
| `TODO-001` | 無 | 整合負責人 | 提供 git rev-parse/status/worktree、未提交檔清單和備份 SHA；絕不覆寫本機工作 |
| `TODO-002` | `TODO-001` | 整合負責人 | 比較 HEAD、base、schema、已關 issue；重新執行同 SHA 測試；需要真人 E2E；未經核准不 merge |
| `TODO-003` | `TODO-001` | 業務所有者＋資安＋開發 | 重複同案同類別第二次請求仍需新預覽/新確認；缺核准文號不得單獨 BLOCK 已核可去識別副本 |
| `TODO-004` | `TODO-002`, `TODO-003` | Windows 實測人員 | 可證明取消/逾時/重播/換案均無 HTTP；成功確認僅一請求；真實 GUI 與剪貼簿完整紀錄 |
| `TODO-005` | `TODO-001` | 資安＋法律審閱者 | 24 虛構案+6 負例及標註、誤判處理、門檻、SHA256先鎖版；不可使用真案 |
| `TODO-006` | `TODO-005` | 技術負責人 | pin 1f7b9298、npm ci/test/build；列依賴與許可；封裝後未確認前無 CDN/對外請求 |
| `TODO-007` | `TODO-003`, `TODO-004`, `TODO-005`, `TODO-006` | 整合＋資安＋法律審閱者 | 同固定 PR7 基線比較 A/B，只變更遮蔽核心；負例 0 HTTP、隱私與引用不退化，Go/No-Go 附數據 |
| `TODO-008` | `TODO-001`, `TODO-002` | Storage＋AI 開發 | 第 3 題引用失敗時 question 增量=0、operation 非 Completed、SQL 回滾且保留可核對失敗證據 |
| `TODO-009` | `TODO-002`, `TODO-008` | Storage＋測試負責人 | 來源/回答/法源變更和晚到回覆拒收，schema 升級失敗回滾及 output hash/產物同交易 |
| `TODO-010` | 無 | 法律審閱者＋評測負責人 | 核對 10 案批准紀錄、鎖版檔的 7 案舊 pointer、原 SHA；建立明示修正案而不改舊版 |
| `TODO-011` | `TODO-010` | 法源負責人＋法律審閱者 | 官方原件/版次/適用日期可溯源；缺乏允許抓取方式則停止且不自動繞過 |
| `TODO-012` | `TODO-010`, `TODO-011` | 業務所有者 | 明定一罪、虛構測例、可儲存重開、基本問句與追問的驗收終點及不做範圍 |
| `TODO-013` | `TODO-012` | Domain＋Storage | schema/Domain 欄位、外鍵/索引及 SourceReference 嚴格綁定；新增遷移可回退 |
| `TODO-014` | `TODO-013` | Domain＋AI＋法律審閱者 | 固定輸入輸出 JSON schema、缺口關聯、逐字引文及誘導負例；有人工審查閘 |
| `TODO-015` | `TODO-013`, `TODO-014` | 法律審閱者＋應用層 | 基於回答新增/消失缺口重新計算，限輪與人工中止；不得 AI 擅自更新程序告知 |
| `TODO-016` | `TODO-013`, `TODO-014` | 法律審閱者＋應用層 | 每個警示有證據/判定來源，錯誤警示可留理由否決，不把模型判斷當法定結論 |
| `TODO-017` | `TODO-010`, `TODO-011`, `TODO-012`, `TODO-014` | 法律評測負責人 | 同案例集/同尺規/同模型逐案記原始資料、分子分母、來源與 reviewer；不稱普遍準確率 |
| `TODO-018` | `TODO-013`, `TODO-014` | 業務所有者＋桌面開發 | 按身份不同程序核對告知，回答只能綁有效 Confirmed 問句，AI 不得代填告知 |
| `TODO-019` | `TODO-001`, `TODO-002` | Desktop＋業務驗收 | 保存僅 Draft，確認獨立；兩複製入口逐字、不 trim；主版 CTA 去除、既有 doc 版本仍能讀 |
| `TODO-020` | `TODO-002`, `TODO-009` | Storage＋測試 | 空資料夾還原、hash/integrity/foreign key、損毀/版本不明時 fail-closed；INV 全矩陣覆蓋 |
| `TODO-021` | `TODO-002`, `TODO-004` | 公司端操作者 | 記實際設備/權限/WebView2/DPAPI/網路限制；豁免明列而非 PASS |
| `TODO-022` | `TODO-003`, `TODO-010` | 整合負責人 | 逐張列 main/PR7/本機證據；新逐次政策對 #32 amendment 需批准，不擅改 Issue |
| `TODO-023` | `TODO-002`, `TODO-019` | Repo 維護者 | 先列追蹤檔及領域資產保留清單，逐項書面核准後才刪，永不改 git 歷史 |
| `TODO-024` | `TODO-012`, `TODO-022` | 整合負責人 | 完成 agents 操作契約、產品範圍、規則↔測試↔票↔commit 一致性與失效檢查 |
| `TODO-026` | **P0** | S0 | WebUI 現代化：以 toSorted() 取代拷貝排序（`app.js:136`）| — | `ACC-L0-02`、`ACC-M0-12`（建議） |
| `TODO-027` | **P0** | S0 | WebUI 現代化：以 Object.groupBy() 取代手動分組迴圈（`app.js:1012-1015`）| — | `ACC-L0-02`、`ACC-M0-12`（建議） |
| `TODO-028` | **P1** | S1 | CSP 硬化：移除 `script-src 'unsafe-inline'`（`index.html`）| — | `ACC-L0-02`、`SEC-T01`（建議） |
| `TODO-029` | **P1** | S1 | 前端行為一致性測試（虛構案件資料；`tests/modern-web-p0.test.cjs`）| — | `ACC-L0-02`、`ACC-G0-01`（建議） |

## 5. 誰先做：避免把計畫跑得比產品快

優先以既有 main/PR7 原始碼與測試**填補差額**，不是重寫。必須先把 PR #7 的可用變更與使用者本地未推送變更完整比對；若 PR7 上已有無外傳預覽、輸出 hash、儲存交易與 Node 測試，不再為同一行為從零施工，而是補最新決策的回歸與 Windows 實測證據。

- **不得因此增加實驗配額**：逆向 LawBank/twlawbot 的工作依既定 RE v1.2 Gate、單變因、額度與 REPRODUCED 條件；`todo.md` 不另開一次網站查詢。競品研究只在司法3的 A/B 可證明產生法律品質收益時才加入。
- **法律事實與判斷的門檻**：沒有人工核定的構成要件、法源版次、程序規則，不能用 AI 回答當 SSOT；`TODO-017` 的品質評測必須先確認 `TODO-010` 案例/尺規鎖定版本一致。
- **來源安全**：正式案件真實數據、API Key、外傳 mapping、內部範本不得出現在 GitHub/CI/公開網站；公司端風險豁免與機關授權保留原紀錄，不自推為程式已通過。

## 6. 將任務做成 GitHub Ticket 的欄位契約（此處未建立任何 Issue）

```yaml
source_task: TODO-003
issue_refs: [32, 11, 9]
change_type: policy_reconciliation
branch_scope: 'PR7_CANDIDATE + main gap'
preconditions: [TODO-001]
requirement_source: 'SECURITY.md / SEC-DEC-20261114-01'
acceptance_refs: [ACC-G0-01, ACC-G0-02, ACC-G0-03, ACC-G0-08, ACC-G0-12]
implementation_state: 'DECIDED_POLICY_PR7_CANDIDATE'
test_evidence: 'NOT_RUN_NEW_POLICY'
verification: NOT_VERIFIED
acceptance_state: NOT_ACCEPTED
expected_failure_tests:
  - '同案件同分類第 2 次送出仍需新預覽/明確確認'
  - '取消或變更來源後 provider 呼叫次數=0'
  - '使用者已確認且內容符合條件，缺待補核准文號本身不阻擋'
done_when: '負例與正例在固定 SHA 驗證，reviewer 批准並留下證據'
```

**禁止的作法**：讀到 issue `closed` 就更新本檔為 `CLOSED_WITH_EVIDENCE`；從 PR 的 `success` 自動認定 L0/G0/B0/M0 PASS；用不同 Git SHA 的測試做新 SHA 證據；刪除 `.audit/` 或 tracked 檔而未取得逐項授權；自行修改 locked gold/scoring 以使分數更高。

## 7. 與本版全部規格文件的更新關係

- 唯一指標/過關門檻：[`ACCEPTANCE.md`](./ACCEPTANCE.md)；`TODO_INDEX.csv` 中 `acceptance_ids` 必須全部存在且能在驗收文件找到。
- 資料失效矩陣：[`DATA_MODEL.md`](./DATA_MODEL.md)，禁止另起 `TODO` 版本的 stale 真理表。
- 安全/外傳政策：[`SECURITY.md`](./SECURITY.md)；僅其可以改政策 SSOT，本文只記跟進任務。
- 程式型別、工具及版本：[`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md)；角色及流程：[`process.md`](./process.md)，領域名詞：`../GLOSSARY.md`。
- 本版已新增 [`AGENTS.md`](./AGENTS.md) 與 [`SCOPE.md`](./SCOPE.md)，並以 [`CONSISTENCY_AUDIT.md`](./CONSISTENCY_AUDIT.md) 記錄整包檢查；這僅是文件施工結果，`TODO-024` 的實際本機版本對齊及產品驗收仍未完成。
- **任何 `main`/PR7/head 版本更新**：立即刷新 issue/PR 快照及受影響任務的 code/evidence 狀態；所有改動都要有對應 P0 負例與 evidence manifest。不能因為只改文字就直接覆蓋先前的未驗收標籤。

## 8. 唯讀/測試建議命令（非本次執行紀錄）

```powershell
# 第一步：保護本機工作，尚未確認前不要 git pull/rebase/reset/clean
Set-Location 'D:\工作用\judicial'
git rev-parse HEAD
git status --short
git branch -vv
git worktree list
git diff --stat
git diff --cached --stat

# 在使用者核對資料安全後，才建立隔離 worktree 供比較/回歸。
# 以下需要在 Windows 且擁有指定 .NET SDK 的環境執行；本次未執行。
dotnet restore .\judicial3-product\Judicial3.sln --locked-mode
dotnet test .\judicial3-product\Judicial3.sln -c Release --no-restore --logger 'trx;LogFileName=judicial3.trx'
```

如果比對後發現本機 HEAD 已包含 PR7 的後續修補，應記錄新 SHA、逐項比對，不要把舊 PR 強制套入覆寫。**首要交付物是可解釋的現況差異及測試證據，不是額外的一份大計畫。**
