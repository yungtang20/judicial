---
doc_id: AGENT-001
title: judicial3 開發 Agent 執行契約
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
candidate_pr_head: b70f289dba7b6d14e6e7ea709ea3b5454403be17
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
scope: 開發代理、人工整合負責人、程式碼與證據變更；不是對外 AI 模型的系統提示詞

policy_decision: SEC-DEC-20261114-01
ssot_references:
  - ./README.md
  - ./SCOPE.md
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./rule.md
  - ./SECURITY.md
  - ./ACCEPTANCE.md
  - ./todo.md
  - ./CONSISTENCY_AUDIT.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md
  - ../judicial3_goal_v1.1/docs/goals/annex/RE_v1.2.md
---

# judicial3 — AGENTS.md

> **定位**：本檔規範「協助開發 judicial3 的代理」要如何安全施工、怎麼取得可查證成果。不是讓 AI 代替承辦人決定嫌疑成立，也不是授權其處理真實案件。本文約束施工行為；法律/業務/外傳政策由對應 SSOT 決定，不在此重寫。
>
> **重要**：此版由遠端 `main@fa03b1c`、Draft PR #7 `b70f289` 以及既有文件編成。使用者本機 `D:\工作用\judicial` 的 HEAD/dirty worktree 無法在此環境驗證。**不得不經確認直接覆寫本機，亦不可將 Agent 自測成功當作正式驗收。**

## 1. 目標、優先級與不可變原則

唯一產品目標：**法律分析與智慧問句更正確、可追溯、可驗證**；其次才是速度、程式碼行數、文件數量與外部工具使用量。

每次任務依序遵守：

1. 人員明確決策及權限限制；尤其最新 `SEC-DEC-20261114-01`：**在機關授權的供應商/用途範圍內，完成去識別化，使用者每次外傳前檢視最終內容並明確確認，才允許出站**。缺核准文號不單獨成為硬性程式擋板，並不代表任何內容與任何供應商都可送出。
2. **原始證據優先於摘要**：依序看 Git HEAD/dirty 狀態、程式/Schema/測試/PR、官方法規、使用者提供的正式原件；說明文件或 Issue close 不足以推定程式狀態。
3. **維持可回溯**：所有會改動資料、程式、Issue、授權與網站配額的動作均須能回報「誰、何時、對象、結果、可恢復方式」。
4. **縮小修正範圍**：只改能通過指定 `ACC-*` 的最小變更；已存在的 PR7 候選程式先比對，不從零重做。

本檔與其他文件衝突時，不由 Agent 擅自選擇較寬鬆版本。先以 `CONSISTENCY_AUDIT.md` 登錄衝突，按第 9 節提出修訂；不得直接修改已鎖定法律評分或人員決策。

## 2. 權限矩陣（Agent 不得自行升級權限）

| 行為 | 預設 | 條件與證據 |
| --- | --- | --- |
| 讀取已獲授權存取的私人 GitHub 專案、公開第三方專案、現有規格及無敏感的測試資料 | 允許 | 固定 commit/ref；儘可能保留 repo 相對路徑及原始程式定位。 |
| 在**新建的隔離目錄/worktree** 編修與跑合成測試 | 允許 | 不覆寫既有資料庫/測試證據；工作樹與模擬資料單獨存放。 |
| 修改使用者 D 槽既有 checkout / `.audit` / 資料庫 | **禁止直接修改** | 先讀取 `git status`、資料清單與備份證據，再由人員選擇可改對象；不得順手清理。 |
| `git reset --hard`、`git clean -fdx`、force push、重寫 Git 歷史、刪除被追蹤檔 | **禁止** | 除非取得明確逐項授權；一般施工不需要這些動作。 |
| 開立/編輯/關閉 GitHub Issue、推送 branch、合併 PR | 預設不做 | 使用者指定範圍與許可後，附差異與測試；合併與刪除採單獨授權。 |
| 送真實案件/內部文件/密鑰至外部 AI、網站、測試服務 | **禁止作為開發行為** | 不以產品業務上的去識別化核准推導 Agent 得外傳原文；真案需先有產品 G0、授權範圍和操作人確認。 |
| LawBank/twlawbot 登入、付費查詢、重生、限額會員操作 | 預設不做 | 必須依 `RE_v1.2.md` Gate、授權、額度、實驗契約；不得消耗使用者配額測試想法。 |
| 引入新套件、第三方核心、外部網域 | 預設評估不導入 | 需必要性、commit pin、許可、SBOM、離線與負例驗證，涉及外傳路徑需安全審查。 |
| 修改已核准黃金案例/評分尺規/法律審查狀態 | **禁止就地修改** | 必須新版本 + 法律審查者明確核准，保留舊雜湊與比較口徑。 |

## 3. 每次施工前的唯讀 Preflight（先於任何寫入）

使用者預設位置為 `D:\工作用\judicial`，但它可能不是 Git repo root；不要猜。建議在 Windows PowerShell 先執行以下**只讀**命令，保留完整回傳。這段**不是已執行紀錄**：

```powershell
Set-Location 'D:\工作用\judicial'
git rev-parse --show-toplevel
git rev-parse HEAD
git status --porcelain=v1 -uall
git branch -vv
git worktree list
git diff --stat
git diff --cached --stat
Get-ChildItem -LiteralPath .\product -ErrorAction SilentlyContinue | Select-Object Name, Length
```

Preflight 必須回答：實際 HEAD 是否為 `LOCAL_REPORTED ebc334a`、是否 dirty、有無重要未提交檔、是否已包含 Draft PR7、schema 到哪版、資料庫與證據是否被 version control 追蹤、工作樹是不是本機使用中版本。**不知道任一件事，就只可在新建獨立 worktree 施工，且不可合併或覆寫本機資料。**

Agent 應回報四種狀態（不得混稱）：

- `MAIN_VERIFIED`：可指出 `fa03b1c` 中的程式/測試位置；僅靜態事實可直接如此標記。
- `PR7_CANDIDATE`：可指出 `b70f289` 的候選程式與 run `43366536595`，但 PR 尚 Draft，非正式版。
- `LOCAL_REPORTED`：使用者文件報告的 `ebc334a`；未在此環境取得真實 worktree。
- `TARGET_DESIGNED`：`product/` 文件定義的未來規則，不能直接寫成「系統已具備」。

## 4. 任務執行協議：一次只處理一個可驗收缺陷

1. 選擇 `todo.md` 中的 `TODO-*`；閱讀其 `acceptance_ids`、相依、阻擋條件，再讀 `ACCEPTANCE.md` 對應案例。未有任何映射的工作不得直接施工。
2. 對照 `main`/候選 PR/本機差異，列出**最小修正範圍**；優先不動 Domain/SQLite 公共契約。
3. 若修改 API/schema/外傳政策，先寫決策表與**預期失敗測試**（包括不同案、stale、取消、重播、晚到回覆、半批 rollback、不同人物同名）。
4. 在隔離 worktree 建立或重用測試，不碰真案、正式金鑰、公司敏感檔。輸入/輸出採可揭露的完整虛構資料。
5. 以 fail-first 測試 → 實作 → 自動化 → 相依回歸 → Review 的順序驗證。網路 provider 只能透過 mock／受控合成資料測試。
6. 寫一份最小證據 manifest（`EVIDENCE_MANIFEST_TEMPLATE.json` 的版本化複本）：輸入案例的 SHA-256、commit、測試命令、exit code、TRX/log hash、Reviewer、結論、未通過項目。
7. 僅在得到相對應的真實結果與審查簽認後，把驗收狀態從 `NOT_VERIFIED` 升級；`test passed` 與 `accepted` 分開記帳。
8. 交付 diff/PR、破壞性操作清單、測試前後對照、殘餘風險及回復步驟；不把多張票的收尾混成不可復原的一次合併。

## 5. 技術環境與驗證命令（示例，未於此輪執行）

以 `judicial3-product/` 為專案目錄，遵循 `TECHNICAL_DESIGN.md`：C#/.NET 10、WinForms/WebView2、SQLite；不另開 ASP.NET/Node Server 供真實案件出站。

```powershell
Set-Location '<隔離工作樹>\judicial3-product'
dotnet --info
dotnet restore .\Judicial3.sln --locked-mode
dotnet build .\Judicial3.sln -c Release --no-restore
dotnet test .\Judicial3.sln -c Release --no-restore --logger 'trx;LogFileName=judicial3.trx'

# 驗收證據目錄必須為新的、尚不存在的目錄。
pwsh -NoProfile -File .\tools\verify.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-verify-<unique>"
pwsh -NoProfile -File .\tools\verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-restore-<unique>"
pwsh -NoProfile -File .\tools\verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-L0-<unique>"
```

`<unique>` 須替換為新的名稱；上述腳本可能建立/修改**測試**資料，並非純讀取。Windows GUI、WebView2、DPAPI、公司端軟體限制及剪貼簿驗收必須在對應環境由人員與證據完成；Linux CI 或 Node VM 不能取代。測試機不具備相應環境時標 `NOT_RUNNABLE`，不可假裝跑過。

## 6. AI Gateway、去識別化及使用者確認

以下是**目標契約**，目前分支狀態以 `SECURITY.md §6` 為準：

1. 唯一外傳路徑：本機取得**已保存**的案件/來源 → 去識別化 → 顯示**實際準備送出的 user payload 與 system prompt** → 使用者必要時追加遮蔽 → 逐次確認 → .NET 重新驗證 → 僅指定 Provider 出站。
2. 取消、未確認、切換案件、來源或角色改變、過期、重播、模型/Prompt/供應商改變、遮蔽不完整：**HTTP 呼叫數 = 0**。使用者確認只能核准該次內容；禁止沿用 Issue #32 所述「同案同類別一次同意後免逐次確認」。
3. `data-deidentification@1f7b9298f94a9728cf6d181f84cfcce48c39d968` 只是候選：封裝 **本機** `src/core`，保留 MIT 聲明，檢查 dependency license，固定 bundle；不讓上游 UI 各自做網路上傳。
4. AI 出站禁止使用上游「部分保留」預設、禁止附帶還原 CSV、禁將永久 participant GUID 暴露給 Provider；合法關係要用單次穩定且不可跨案重用的角色標記。確定不了人物歸屬時應阻止或要求本機補確認，不能由模型猜測填補。
5. 系統管理員/開發 Agent 不得在傳輸旁路、debug 日誌、崩潰報告、第三方套件測試或 clipboard 中留存原案、金鑰、可逆 mapping。日誌僅記允許的 digest/時間/事件碼，細節見 `SECURITY.md`。
6. 使用者核定「去識別化+逐次確認」是業務政策來源，**不是**第三方程式零漏遮蔽、產品已完成 G0 或不限供應商的證據。實作前必須跑 `ACC-G0-*` 正負例。

## 7. 法律分析、程序與資料守恆

- **人員責任**：AI 分析/問句/追問是草稿；定罪與否、法律評價、引用適用、權利告知、實際採驗、筆錄記載、正式文書皆須合法職權人員處理，不能由 AI 自動確認。
- **法源來源**：現行法以官方原文、施行日期、版本及確切引用為準，離線快照須有驗證事件；無法確認的要件／案例不得用模型臆測取代。
- **案件證據**：來源 append-only；`SourceId+Revision+Start+Length` 精確定位且同案；資料寫入採原子批次。`main` 問句逐筆入庫風險不得忽略，PR7 候選須做第 N 題失敗 rollback 注入。
- **失效與更正**：只以 `DATA_MODEL.md §7 Invalidation Matrix` 為唯一規則來源；不准在 AGENTS 或 Ticket 裡另寫一份互相矛盾的真理表。
- **黃金案例**：`SCORING_LOCK_v1.1.json` 的 pointer 與 v0.2 核定紀錄存在不一致；先由評測負責人對齊及新版本鎖定，禁止事後換分母、偷偷覆寫既有批准檔。
- **研究**：LawBank/twlawbot 僅做授權範圍內黑箱行為研究；先 RE-00、契約預鎖、額度保護，基準＋單變因後 GO/NO-GO。不得企圖取得網站內部未授權 API/模型提示詞。

## 8. 交付與 Reviewer Checklist

提交 PR/補丁時，至少附這些欄位（沒有就寫 `UNKNOWN`／`NOT_VERIFIED`）：

| 欄位 | 必須有的內容 |
| --- | --- |
| `task_id` / `acceptance_ids` | `TODO-*` 與 `ACC-*` 唯一對應；每個驗收項附測試名稱和預期結果。 |
| `baseline` | remote SHA、working tree status、PR SHA，區分來源與變更者。 |
| `change_set` | 變更清單、為何最小、受影響的 schema/API/文書/法源。 |
| `test_matrix` | 合成正例、負例、失敗注入、環境版本、命令、exit code。 |
| `evidence` | 附件相對路徑、SHA-256、記錄日期、是否去敏、是否可公開。 |
| `legal_review` | 法律內容與程序是否需人工核定，未審不能標 `APPROVED`。 |
| `gate_impact` | L0/G0/G1/B0/M0 各自狀態；不以 PR success 替代產品驗收。 |
| `rollback` | 回復步驟、資料遷移備份及不可逆操作的事前核准。 |
| `review_findings` | 發現/修復/待決/拒收事項與原始證據。 |

**不予合併**：缺首次來源版本、缺負例、改動已鎖定評分資產、漏遮蔽可直接 HTTP、變更業務授權而無確認、沒有原子性證明的批次 DB 寫入、需要刪除檔案卻未先列單核准。

## 9. 文件變更採一次完整交付，不反覆單件改版

- 產品規格集中在 `product/`，`README.md` 是索引，`CONSISTENCY_AUDIT.md` 是整包一致性報告；各 SSOT 內容不互相複製。
- 修改時採**同一批次**更新受影響的所有 Markdown、`ACCEPTANCE_INDEX.csv`、`TODO_INDEX.csv` 及審查 manifest（如受影響）。一次交付同版 ZIP/commit；不得只修其中一份而留下引用漂移。
- 變更一個規格須查反向依賴：`SECURITY`→`rule/process/AGENTS/ACCEPTANCE/todo/SCOPE`；`DATA_MODEL`→`process/rule/ACCEPTANCE/TECH/todo`；`SCOPE`→`todo/ACCEPTANCE`。將差異列入修正紀錄。
- **使用者明確新決策**或第一手證據確實改變時才開新版本；不為編輯風格或猜想不斷發出新文件包。未解的實機/法律/本機版本差異用 `OPEN` + 證據需求保留，不能假裝文件足以修復。
- 本批文件皆 `DRAFT`；人工核定/測試後才可依程序升格 `REVIEWED` 或 `LOCKED`。

## 10. 原始查證入口

- [GitHub main 固定版本](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52)、[Draft PR #7](https://github.com/yungtang20/judicial1/pull/7)、[CI run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595)。
- [Issue #32（舊同案同類別授權）](https://github.com/yungtang20/judicial1/issues/32)、[Issue #29（問句逐字引用/半批風險）](https://github.com/yungtang20/judicial1/issues/29)、[Issue #20（資料模型）](https://github.com/yungtang20/judicial1/issues/20)。
- [第三方去識別化固定版本](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968)、[授權條款](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/LICENSE)。
- 本庫檔案：[`CONTRACTS.md`](../judicial3-product/CONTRACTS.md)、[`Goal v1.1`](../judicial3_goal_v1.1/docs/goals/LEGAL_INTELLIGENCE_GOAL.md)、[`RE_v1.2`](../judicial3_goal_v1.1/docs/goals/annex/RE_v1.2.md)。
