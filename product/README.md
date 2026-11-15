---
doc_id: INDEX-001
title: judicial3 product 規格全集索引
status: DRAFT
version: 1.1
last_verified_date: 2026-11-14
baseline_repository: yungtang20/judicial1
baseline_remote_branch: main
baseline_remote_commit: fa03b1c902f4d088d8faef7c778f2d571a693a52
reported_local_commit: ebc334a878a3196b695798a5f0035d9103ac34ef
reported_local_commit_verification: NOT_VERIFIED
candidate_pr: 7
candidate_pr_head: b70f289dba7b6d14e6e7ea709ea3b5454403be17
runtime_verification: NOT_VERIFIED
policy_decision: SEC-DEC-20261114-01
ssot_references:
  - ./Architecture.md
  - ./process.md
  - ./TECHNICAL_DESIGN.md
  - ./DATA_MODEL.md
  - ./rule.md
  - ./SECURITY.md
  - ./ACCEPTANCE.md
  - ./todo.md
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
---

# judicial3 — 規格全集索引（2026-11-14）

**本包已一次交付全部十份核心 Markdown**，另有本索引與一致性審查報告。使用這一整版作為相同基準，不要混搭之前逐份交付的 ZIP。所有文件目前都是 `DRAFT`：表示規格寫好、原始 GitHub 靜態資料已核對的部分可以追溯；**不代表 Windows 實機、司法法律品質或資安正式驗收通過**。

## 文件地圖與唯一權威（SSOT）

| 讀取順序 | 文件 | 唯一負責的問題 | 開發中應從哪裡查 |
| --- | --- | --- | --- |
| 0 | `README.md` | 全套文件入口與版本邊界 | 本檔 |
| 1 | [`SCOPE.md`](./SCOPE.md) | 產品範圍、V0 切片、V1 交付與明確排除 | V0 的詐欺切片仍 `PROPOSED` |
| 2 | [`Architecture.md`](./Architecture.md) | 產品分層、信任邊界、main/PR7/local 不混用 | `ARCH-*` |
| 3 | [`process.md`](./process.md) | 承辦人流程、異常、AI/人工分工 | `PROC-*` |
| 4 | [`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md) | 編譯、工具、架構 seam、第三方整合選型 | `TECH-*` / 專案原始碼 |
| 5 | [`DATA_MODEL.md`](./DATA_MODEL.md) | SQLite/資料關係/狀態/失效傳播唯一矩陣 | `DATA-*`, `INV-*` |
| 6 | [`rule.md`](./rule.md) | 實際業務規則、法源/角色/程序限制 | `RULE-*`、規則代碼 |
| 7 | [`SECURITY.md`](./SECURITY.md) | **AI 外傳及去識別化政策唯一權威** | `SEC-DEC-20261114-01`, `PRIV-*` |
| 8 | [`ACCEPTANCE.md`](./ACCEPTANCE.md) | L0/G0/G1/B0/M0 驗收定義與證據 | `ACC-*` (48 項) |
| 9 | [`todo.md`](./todo.md) | S0–S5 的交付工作排序與 DoD | `TODO-*` (25 項) |
| 10 | [`AGENTS.md`](./AGENTS.md) | AI 開發代理權限、測試、改動與 Review | `AGENT-001` |
| 11 | [`CONSISTENCY_AUDIT.md`](./CONSISTENCY_AUDIT.md) | **本次整包**檔案、來源、連結、衝突與未驗證事項 | `AUD-*` |

**不新增重複規則**：`SECURITY` 唯一維護外傳，`DATA_MODEL` 唯一維護失效矩陣，`ACCEPTANCE` 唯一維護驗收條件，`SCOPE` 唯一維護版次範圍，`todo` 唯一維護交付排序。其他文件只能連結，不能另寫一份不同的標準。

## 快速讀取：最重要的版本事實

- GitHub 儲存庫 `yungtang20/judicial1`：**Private**。遠端 SHA、PR、CI 本次透過已授權 GitHub 連線核對；匿名 API／git 無法讀取時，不能將其誤稱公開資料。
- GitHub `main`：`fa03b1c902f4d088d8faef7c778f2d571a693a52`，SQLite schema **v11**。
- Draft PR #7：`b70f289dba7b6d14e6e7ea709ea3b5454403be17`，候選 schema **v12**、`ai.prepare` 一次預覽及輸出摘要，未合併；CI run `43366536595` 為 `completed/success`，不是公司端正式 PASS。
- 使用者上傳文件所述本機 `ebc334a878a3196b695798a5f0035d9103ac34ef`：**LOCAL_REPORTED / 未能從 GitHub 對上**；不擅自覆蓋 D 槽。
- 去識別化候選：`dean9703111/data-deidentification@1f7b9298f94a9728cf6d181f84cfcce48c39d968`，**尚未整合**；PoC 需 A/B、離線與安全測試才採用。
- 2026-11-14 最新產品決策：**機關授權範圍內完成去識別化，使用者逐次檢視並確認最終請求後放行**。不以補核准文號做單獨硬性門檻；不允許同案同類別同意後自動免確認，也不代表已完成安全測試。
- 2026-11-14 GitHub Issue 快照：33 張非 PR Issues（16 open、17 closed），另有 open Draft PR #7。Issue closed ≠ 已合併 ≠ 已正式驗收。
- 黃金案例與尺規：`APPROVAL_RECORD_2026-11-11.md` 核定 v0.2，但 `SCORING_LOCK_v1.1.json.caseSet.approvedFile` 指向 v1.0；**先修訂對齊才能使用一致分母做正式 B0 比較**。

## 實際如何把文件放到 Windows 專案

若你要維持既有 `D:\工作用\judicial` 專案樹：**把 ZIP 裡的 `product/` 目錄整個放在該目錄下**。原始 repo 應具有 `judicial3-product/`、`judicial3_goal_v1.1/`、`GLOSSARY.md` 等旁邊的相對路徑。此包內不包含來源程式或任何正式案件資料；若只單獨解壓 ZIP，部分 `../judicial3-product/...` 連結當然無法在包內開啟。

建議使用下列只讀命令先核對實際路徑，**不要直接 `git clean`、`reset` 或覆寫未提交檔案**：

```powershell
Set-Location 'D:\工作用\judicial'
git rev-parse --show-toplevel
git rev-parse HEAD
git status --short
Get-ChildItem -LiteralPath .\product -ErrorAction SilentlyContinue
```

以上指令是**操作建議，這輪沒有在你的 Windows 電腦執行**。本包不包含修改原有程式的腳本，也不會自行更新 GitHub。

## 每項證據怎麼讀

| 標籤 | 能證明什麼 | 不能推論什麼 |
| --- | --- | --- |
| `MAIN_VERIFIED` | 指定 main SHA 的原始碼/DDL 事實可核對 | 不代表該行為已完成公司 E2E。 |
| `PR7_CANDIDATE` | 指定 PR SHA 具備候選碼/CI 記錄 | 不代表 PR 已合併、可正式用於真案。 |
| `LOCAL_REPORTED` | 使用者文件描述本地狀況 | 不等同本輪已直接讀取 D 槽。 |
| `DECIDED_POLICY` | 使用者已明確選定產品規則 | 不等同第三方工具或公司安全已驗收。 |
| `PROPOSED` | 可施工的建議，仍待核定 | 不得當成已決定的專案範圍。 |
| `NOT_VERIFIED` | 尚欠足夠原始證據 | 不等同 FAIL，也不等同 PASS。 |
| `PASS` / `ACCEPTED` | 指定測試/門檻及責任人已有證據 | 不可自動擴及其他版本或環境。 |

## 同包附屬資料（非 Markdown）

- [`ACCEPTANCE_INDEX.csv`](./ACCEPTANCE_INDEX.csv)：48 項驗收索引。
- [`TODO_INDEX.csv`](./TODO_INDEX.csv)：25 項優先序/依賴/驗收映射。
- [`ISSUE_STATUS_SNAPSHOT.csv`](./ISSUE_STATUS_SNAPSHOT.csv)：33 張 Issues 的固定日期快照。
- [`EVIDENCE_MANIFEST_TEMPLATE.json`](./EVIDENCE_MANIFEST_TEMPLATE.json)：單次測試證據格式；是空白模板。
- [`REVIEW_MANIFEST.json`](./REVIEW_MANIFEST.json)：文件版次、檢查結果與每檔 SHA-256，由整包稽核同步產出。

**下一個行為應是執行 `todo.md` 的 S0/S1，而非再寫一份規格文件。** 碰到新需求或官方規格更新時，改為一次整包發版，附可確認的變更清單與交叉依賴檢查，不再逐文件發多個 ZIP。
