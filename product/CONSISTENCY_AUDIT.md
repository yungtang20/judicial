---
doc_id: AUD-001
title: judicial3 產品規格全集一致性審查與風險登錄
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
candidate_pr_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
audit_type: DOCUMENT_STATIC_AND_FIRST_PARTY_SOURCE_REVIEW
audit_verdict: DOCUMENT_BUNDLE_READY_RUNTIME_NOT_VERIFIED
policy_decision: SEC-DEC-20261114-01

ssot_references:

  - ./README.md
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
  - ./ACCEPTANCE_INDEX.csv
  - ./TODO_INDEX.csv
  - ./ISSUE_STATUS_SNAPSHOT.csv
  - ./REVIEW_MANIFEST.json
---

# judicial3 — CONSISTENCY_AUDIT.md

> **審查範圍**：2026-11-14 單次交付之 `product/` 整包規格。檢查源為本包文件及 CSV/JSON、經已授權 GitHub 連線存取的私人儲存庫 `main@fa03b1c`、未合併 PR #7 `b70f289`、上游 `data-deidentification@1f7b929` 和使用者提供的本機架構報告。不是公司實機測試、真實案件測試或司法專家簽署。
>
> **結論**：本次文件**可以作為同一批次的施工規格草案**；沒有將主線、PR7 與使用者未推送本機描述合併為單一已發行產品；仍有明確阻斷事項，不能用本文件取代 L0/G0/G1/B0/M0 的實際驗收。

### 修訂 A：儲存庫可見性與雜湊筆數（2026-11-14）

- **更正**：`yungtang20/judicial1` 是 GitHub **Private** 儲存庫，非公開可匿名讀取；先前「公開 GitHub」描述錯誤。此次透過使用者已授權的 GitHub 連線，直接讀取儲存庫 `visibility=private`、`main` 的 SHA、PR #7 的 `draft/open/merged=false` 與指定 CI run 的 `completed/success`。這證明該帳戶授權情境下的遠端版本事實，**不表示匿名讀者能獨立存取**，更不是 Windows 實機驗收。
- **更正**：整包共有 **17 個檔案**，`REVIEW_MANIFEST.json` 的 `files[]` 收錄**另外 16 個檔案**，每筆可重新計算 SHA-256；manifest 本身不列入自身雜湊清單。外部重算者若計成 15 筆，應先檢查其排除條件。
- **釐清**：`external_repo_links=78` 與較簡單 Markdown link 計數不同，**目前只知兩個統計使用不同方法，尚未取得足以重建原產包計數的逐筆命中清單，因此無法確定差異是否由 YAML 來源引用造成**；也不代表 78 個已匿名確認可存取的 GitHub URL。後續要解決須公開掃描規則與命中集合、統一計數單位。
- **本修訂性質**：只修正來源可見性及驗證表述，**不變動 48 項驗收、25 項 TODO、使用者授權決策或程式碼**；版本其餘驗證限制維持。

## 1. 文件全集與批次界線

本包包含 12 份 Markdown，其中 10 份是原先規劃的**核心產品文件**，另 2 份是索引/稽核：

| 類別 | Markdown | 審查結論 |
| --- | --- | --- |
| 核心架構 | [`Architecture.md`](./Architecture.md) | 主線、PR7、本機來源分層；schema 不混用。 |
| 核心流程 | [`process.md`](./process.md) | 虛構案件流程；逐次 AI 出站確認；失效矩陣指向 DATA。 |
| 技術選型 | [`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md) | .NET/WebView2/SQLite/TypeScript 候選邊界。 |
| 資料權威 | [`DATA_MODEL.md`](./DATA_MODEL.md) | 23 表分類、schema v11/v12、`INV-*` 唯一失效矩陣。 |
| 業務規則 | [`rule.md`](./rule.md) | 法律/詢問/文件/資料規則與實作狀態分離。 |
| 安全政策 | [`SECURITY.md`](./SECURITY.md) | `SEC-DEC-20261114-01` 與 `PRIV-*`，為唯一 AI 外傳決策權威。 |
| 驗收 | [`ACCEPTANCE.md`](./ACCEPTANCE.md) | 五大 Gate、48 項 `ACC-*`、PoC A/B 與人工結論要求。 |
| 排程 | [`todo.md`](./todo.md) | S0–S5、25 個 `TODO-*`，分離決策/程式/CI/驗收狀態。 |
| 代理協議 | [`AGENTS.md`](./AGENTS.md) | Git/資料防誤改、逐次驗證、測試證據與 Review。 |
| 產品邊界 | [`SCOPE.md`](./SCOPE.md) | V0 垂直切片 `PROPOSED`、V1 目標及不做清單。 |
| 索引 | [`README.md`](./README.md) | 讀取順序、SSOT、解壓與版本標籤。 |
| 一致性稽核 | 本檔 | 固定快照下的靜態檢查與未解風險。 |

`ACCEPTANCE_INDEX.csv`、`TODO_INDEX.csv`、`ISSUE_STATUS_SNAPSHOT.csv`、`EVIDENCE_MANIFEST_TEMPLATE.json`、`REVIEW_MANIFEST.json` 亦隨整包附上。**不要拿舊 ZIP 的 `process.md` 或 `SECURITY.md` 混入這版**；本批每個檔案之 SHA-256 請查 `REVIEW_MANIFEST.json`。

## 2. 本輪實際完成的靜態檢查

下列計數由整包驗證腳本在產生 ZIP 時重新計算；原始細節與 SHA-256 收錄 `REVIEW_MANIFEST.json`：

| 查核 | 目標 | 檢查結果 |
| --- | --- | --- |
| Markdown 檔案數 | 12 | **PASS：12 份（10 核心＋索引＋稽核）** |
| YAML frontmatter | 可解析、`doc_id` 不重複、`status`/version 可追溯 | **PASS：12/12 可解析、doc_id 無重複** |
| Markdown H1 與 fenced code blocks | 每檔單一有效 H1；所有 fenced blocks 閉合 | **PASS：12/12 單一 H1，fence 成對閉合** |
| 整包內 Markdown/CSV/JSON 相對連結 | 所有連至 `product/` 本包內者可開啟 | **PASS：218 處包內相對連結/索引引用可解析** |
| 指向 repo root/source 的相對連結 | 正常依賴整個原始 repo，**不是本 ZIP 內檔案** | **78 處（29 個不同相對目標）**；須放入正確 repo 樹才可使用 |
| 外部 HTTP(S) 連結 | 僅做格式分類，不代表逐一驗證網域服務仍可用 | **172 處，未聲稱逐一驗證線上存取** |
| `ACC-*` 驗收清單 | CSV 48 筆無重複 ID、文件均含、所有項目至少映射一張 TODO | **PASS：48/48 存在，48/48 均映射 TODO** |
| `TODO-*` 清單 | CSV 25 筆無重複 ID；相依 ID 全部存在 | **PASS：25/25 唯一且相依目標存在** |
| Issue 快照 | 33 張純 Issue、16 open/17 closed，PR #7 另列 | **PASS：33 張（open 16、closed 17）** |
| ZIP CRC / 解壓可讀 | 所有檔案可測試解壓且 hash 重算一致 | **PASS：產包後 ZIP CRC/逐檔 SHA-256 一致（不等於實機驗收）**（manifest 產生後驗證） |

靜態 PASS 是**文檔/索引的完整性**，不是 WinForms GUI、SQLite migration、第三方去識別化或法律裁判正確性的 PASS。

## 3. 固定一手基線與不可混淆事項

| 來源 | 已查核事實 | 當前限制 |
| --- | --- | --- |
| [main 固定 SHA](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52) | SQLite v11；基本案件/來源/問句/AI 操作與法源表存在 | 真案產品未通過 G0/M0；`main` 問句有逐筆寫入風險。 |
| [Draft PR #7](https://github.com/yungtang20/judicial1/pull/7) | head `b70f289` 未合併；候選 `ai.prepare`、schema v12 `output_sha256` 和整批寫入機制 | [Actions success](https://github.com/yungtang20/judicial1/actions/runs/43366536595) 只能證明該 SHA 自動測試。 |
| 使用者上傳 `Architecture(1).md` | 本機報告 HEAD `ebc334a`、有未提交資料的描述 | 本輪不能直接存取 D 槽核實，必須視為 `LOCAL_REPORTED`。 |
| [data-deidentification 固定版本](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968) | MIT、TypeScript、純前端規則引擎，可遮蔽姓名/身分證等，支持部分保留與還原對照表 | 上游 README 自述品質不等於司法案件 PoC 通過；尚未被 judicial3 整合。 |
| [Round 0 批准紀錄](../judicial3-product/evaluation/round0/APPROVAL_RECORD_2026-11-11.md) | 曾核定 v0.2 Gold/評分規則等決策 | `SCORING_LOCK_v1.1` 案例指標仍有 v1.0 pointer，需正式 reconcile。 |

## 4. 跨文件規格衝突清算（本包已修正／仍待實作）

| ID | 問題／證據 | 本次已做的文件處理 | 仍需可執行的下一步 |
| --- | --- | --- | --- |
| `AUD-01` | 已關 [Issue #32](https://github.com/yungtang20/judicial1/issues/32) 採同案同類別授權重用；最新使用者要求**每次外傳重新確認**。 | `SECURITY` 唯一政策來源；`process/AGENTS/SCOPE/todo/ACCEPTANCE` 一致引用最新決策。 | `TODO-003/004` 在 PR7/主線查實作，正負例證明第二次外傳仍須重新確認。 |
| `AUD-02` | [Issue #29](https://github.com/yungtang20/judicial1/issues/29) closed；main `GenerateQuestionsAsync` 在引文檢查迴圈內逐題 `AddQuestion`，有**部分入庫**可能。 | `Architecture/DATA_MODEL/process/todo/ACCEPTANCE` 把原子性列必驗而不稱完成。 | `TODO-008` 失敗注入（第 3 題無引文 → 0 入庫）；PR7 交易路徑需重跑。 |
| `AUD-03` | main v11 vs Draft PR7 v12；Issue #30 closed 不表示 main v12。 | 全套統一用 `MAIN_VERIFIED` / `PR7_CANDIDATE` / `LOCAL_REPORTED` 區分。 | `TODO-001/002/009` 查本機實際 HEAD、遷移與備份/回復。 |
| `AUD-04` | [11/11 核定紀錄](../judicial3-product/evaluation/round0/APPROVAL_RECORD_2026-11-11.md) vs `SCORING_LOCK_v1.1.caseSet.approvedFile` 不一致。 | `ACCEPTANCE/todo/AGENTS/SCOPE` 一律禁止跨 7/10 案分母比較、就地改鎖版。 | `TODO-010` 核對檔案 SHA，另開經審核修訂版本並保留舊資產。 |
| `AUD-05` | 使用者報告本機條陳 CTA 已移除，但 main/PR7/本機版本不一定一致；[Issue #34](https://github.com/yungtang20/judicial1/issues/34) open。 | 條陳**純文字**與正式公文範本分流，不把本機狀態宣稱為遠端 main。 | `TODO-019` 真 GUI 驗證保存/確認/複製/歷史 Word 版本。 |
| `AUD-06` | 去識別化上游預設部分保留/可逆 CSV，對真案 AI 出站不安全；規則偵測也會漏抓。 | `SECURITY/TECH/AGENTS/process/ACCEPTANCE` 定義全遮蔽、阻斷與人工逐次預覽；不讓上游直接作外傳。 | `TODO-005/006/007` 固定 24+6 虛構測例，A/B、離線封裝與個資負例後 Go/No-Go。 |
| `AUD-07` | `DATA_MODEL.md` 舊文字仍稱 `rule.md` 未建立、`todo.md` 稱 `AGENTS/SCOPE` 為未來文件。 | 本版一併修正過時引用，兩份新檔已入包。 | 僅需在下一次整包發版時維持交叉檢查。 |
| `AUD-08` | 機關核准文號未補與使用者最新「去識別化＋確認即可放行」決策容易被誤認為相反。 | `SECURITY` 明確：缺文號**不是程式獨立硬性門檻**；但必須在已授權供應商/用途內，且實作 G0 未通過前不得真案使用。 | `TODO-003/004/025` 用 API mock 及公司端驗證真正可放行條件，保留外部正式原件未核驗事實。 |
| `AUD-09` | V0 第一個罪名/案件數/停止條件仍在 open #18/#19/#20 等討論。 | `SCOPE.md` 只標 `PROPOSED`，不假稱已核定詐欺單罪切片。 | `TODO-012–016` 經業務所有者/法律審閱核定後，才改 `DECIDED`。 |

## 5. 功能關卡：保留未驗證狀態，不做紙上放行

| Gate | 要求的主要證據 | 本次狀態 |
| --- | --- | --- |
| L0 | Windows 公司執行環境、權限、WebView2、DPAPI、操作與豁免紀錄 | **NOT_VERIFIED**（既往豁免不等於 PASS）。 |
| G0 | 去識別化/逐次預覽確認、敏感資料不外流、負例 HTTP 0 次、供應商/用途限制 | **NOT_VERIFIED**；只有最新業務**決策**已確認。 |
| G1 | 官方法源原文、施行日期、核驗紀錄、逐筆引用定位 | **NOT_VERIFIED**；現有快照覆蓋有限。 |
| B0 | 鎖定 Gold/Scoring、逐案原始輸出和分母、法律審閱、固定條件 A/B | **NOT_VERIFIED**；本次只查歷史資產與 pointer 差異。 |
| M0 | 案件建/查/問/答/條陳、原子入庫、備份還原與文書實際交付 | **NOT_VERIFIED**；CI/SourceCheck 不能替代整條實機。 |

**本包不宣稱「所有規格已核定」、「MVP 已做完」、「第三方工具零外洩」或「可以使用真實案件」。**

## 6. 本次一批修正的影響與回滾

- 維持原有 8 份規格的資料/政策 SSOT，不重新定義失效矩陣或重複一套 A/B 評分。
- 新增 `AGENTS.md`（施工護欄）、`SCOPE.md`（產品邊界）、`README.md`（索引）和本檔；既有文件只做版本與交叉引用更新、過時敘述校正，不改任一 GitHub 主線/PR/Issue。
- `ACCEPTANCE_INDEX` 仍以 48 項為權威，`TODO_INDEX` 仍以 25 項為權威；文件寫成後任務仍需測試，不將 `OPEN` 誤標完成。
- 若要推翻某一決策，先提出新證據與權責人決定，按 `AGENTS.md §9` 同時調整涉及的全部規格，重新產生檔案雜湊與審查報告；保留舊版 ZIP 不就地修改。

## 7. 明確未完成且不得拿此檔替代的工作

1. 未讀取 Windows 本機 `ebc334a` 工作樹；未跑 .NET、WebView2 真 GUI、SQLite 遷移、公司 L0、第三方 npm PoC。
2. 未取得或審核任何**真實案件**資料，也未查詢 LawBank/twlawbot 會員介面；沒有使用會員額度。
3. 未在 GitHub 新建/修改/關閉任何 Issue，未推送程式或合併 PR7，未清理 tracked binary 或備份。
4. `SCOPE` 第一條垂直切片只是**可供核定的建議**；Gold 對齊、法源擴充、正式公文原件及法律人工判分仍須執行。
5. 本輪產物為**文件與驗證索引**，非 SDK、去識別化已整合執行檔或真正的 Windows 發行包。

## 8. 本次完成後建議的單一施工起點

**不要再追加散落的 Markdown。** 實際施工從 `todo.md` 的 `TODO-001/002/003/008/010` 開始：保護/核對工作樹，決定 PR7 與本機差異，修正逐次外傳確認與半批入庫並驗證 Gold 指標。只有這些閉環可測後，再進第三方去識別化 A/B PoC；它若沒有可靠收益便不納入正式產品。
