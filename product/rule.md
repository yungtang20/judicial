---
doc_id: RULE-001
title: judicial3 案件作業、法律分析、AI 與工程規則契約
status: DRAFT
version: 1.4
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
runtime_verification: NOT_VERIFIED
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED
last_verified_date: 2026-11-14

verification_scope: main / Draft PR #7 原始碼、既有四份文件、使用者 2026-11-14 去識別化授權條件；未重跑本機 / Windows / 公司端測試
ssot_references:
  - ./ACCEPTANCE.md
  - ./Architecture.md
  - ./process.md
  - ./DATA_MODEL.md
  - ./TECHNICAL_DESIGN.md
  - ./SECURITY.md
  - ../GLOSSARY.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/src/Judicial3.Ai/Rules/analysis-prompt.txt
  - ../judicial3-product/src/Judicial3.Storage/SourceStore.cs
  - ../judicial3-product/src/Judicial3.Application/CaseApplication.cs
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
policy_decision: SEC-DEC-20261114-01
policy_decision_status: DECIDED_BY_USER
agency_document_independent_verification: NOT_VERIFIED
---

# judicial3 — rule.md

> **已確認的授權條件（使用者 2026-11-14）**：機關已授權，**完成去識別化且經使用者逐次檢視、確認的副本可以依授權範圍放行**；不應把核准文號/條款雜湊設為去識別化副本的任意硬性阻擋欄位。這不等於准許原始可識別案件資料、機密資訊或未核准供應商出站。`SECURITY.md` 為外傳條件的唯一事實來源。**目前程式尚未完成真實案件使用驗收，本次開發/測試仍只使用虛構資料。**
>
> **版本標籤**：`MAIN`＝GitHub main@`fa03b1c` 原始碼；`LOCAL_REPORTED`＝上傳文件稱本機 `ebc334a`，未獨立證實；`PR7_CANDIDATE`＝Draft PR #7 `b70f289`，未合併。`IMPLEMENTED` 只代表指定基線上有程式，不等於 `VERIFIED`。

## 1. 文件職責、優先順序、判準

**本文件唯一負責**：業務動作的前置條件、禁止事項、人工決策責任、規則 ID、觸發及失敗處置、測試對照。不得在此重製 SQL 欄位、資料轉移表、政策演算法或技術版本清單。另見：

- 概念與名稱：[GLOSSARY](../GLOSSARY.md)（概念來源）。
- 層次、seam、不變量：[Architecture.md](./Architecture.md) 及 [CONTRACTS.md](../judicial3-product/CONTRACTS.md)。
- 操作步驟與支線：[process.md](./process.md)。
- 資料狀態、`INV-001`～`INV-011`、schema：[DATA_MODEL.md §7](./DATA_MODEL.md)。**失效矩陣僅在該處維護。**
- 個資分類、外傳判斷、安全控制、威脅與密鑰：[SECURITY.md](./SECURITY.md)（資安唯一事實來源）。
- 程式選型、套件與建置：[TECHNICAL_DESIGN.md](./TECHNICAL_DESIGN.md)。

**衝突處理**：適用且已核對施行的法令／正式機關命令及核准範圍 > 不得越過的安全／個資限制 > `CONTRACTS.md` 與已核定 ADR > 本文件已核准的業務規則 > `DATA_MODEL.md` 的資料不變量及 `process.md` 作業說明。這是*審查順序*，不是以文件文字推翻程式或法律的權限。發生衝突：停止執行受影響操作、記錄 conflict、取得權責人決定後，再同步修改原始碼／文件／測試。不得自行挑一份較寬鬆規則。

**每條規則的完整格式**：`ID | 行為 | 前置條件 | 成功結果 | 失敗/例外 | 一手依據 | 實作分支 | 測試 ID | 主管/批准狀態`。以下表格為索引與精簡規範；涉及例外的完整解釋只放在所指向的一份 SSOT 中。

## 2. 規則狀態與核准閘

| 狀態／證據 | 精確含義 | 不得推論 |
| --- | --- | --- |
| `DRAFT` | 規則提案，尚未由業務與資安權責人核定 | 可據以處理真實案件 |
| `DECIDED` | 權責人已決定規則內容，附日期與來源 | 程式碼已實作 |
| `IMPLEMENTED@<SHA>` | 指定 Git commit 可定位實作與對應測試 | 測試已跑，或已正式准用 |
| `TESTED@<SHA>` | 同一 SHA 的自動化測試、退出碼及證據可驗 | 公司環境、法律品質、資安關卡已通過 |
| `VERIFIED` | 對應要求的權責核定＋適當測試/驗收證據完整 | 所有其他規則都通過 |
| `BLOCKED` | 前置資料、核准、正式範本或關卡不足 | 可用人工同意跳過 |
| `NOT_VERIFIED` | 沒有足夠證據 | 功能不存在或已失敗；仍須另查 |

若某條規則僅靜態存在於 `main`，標記 `IMPLEMENTED@MAIN / RUNTIME NOT_VERIFIED`；若只在 PR #7，標記 `PR7_CANDIDATE`。Issue close 不改變此表的證據要求。正式驗收需另見[`ACCEPTANCE.md`](./ACCEPTANCE.md)（DRAFT）。

## 3. 主線 A：案件、來源與證據

| 規則 ID | 必須／禁止（動作、停止條件） | 版本及一手證據 | 驗收案例 |
| --- | --- | --- | --- |
| **CASE-001** | 建立案件產生不可變 `CaseId`；案名可變但不能當 FK 或重複認案依據。 | MAIN `CaseRecord.cs`、`CaseApplication.cs` | `RULE-T01` |
| **CASE-002** | 原始案情**只追加**、帶 `expectedRevision`；版號衝突拒絕全部寫入，不得覆寫舊來源。 | MAIN `SourceStore.AppendSource`，`DATA-SRC-001` | `RULE-T02` |
| **CASE-003** | 每筆事實清楚區分主張／佐證／爭執／未知；不得把 AI 猜測當已查明的犯罪事實。 | MAIN `FactConfidence`；全要件關聯 To-Be | `RULE-T03` |
| **CASE-004** | 人物識別依 `ParticipantId`，同名不等同同一人；跨案人物、事實、引文、回答不得混用。 | MAIN `CaseContent`、Storage FK/trigger | `RULE-T04` |
| **CASE-005** | 精確引文須包含 `SourceId + Revision + Start + Length`，能逐字重算，且不得切斷 surrogate pair。 | MAIN `SourceReference.ExtractFrom`、`DATA-REF-001` | `RULE-T05` |
| **CASE-006** | 發現來源新增、矛盾、人物身分變動、法源修正時，按 `INV-*` 決定重審；不得以「已確認」掩蓋來源過時。 | MAIN 來源更新已有局部失效；其他事件待決 | `RULE-T06` |
| **CASE-007** | 原始回答及稽核歷史不得因結論改變而無痕覆寫；修正另追加版本並保留原紀錄。 | MAIN `answer_record` append-only | `RULE-T07` |
| **CASE-008** | 證物／電子證據保管鏈與構成要件對照表**尚未**有可宣稱完整的通用資料模型；不得把 `evidence_digest` 當 `evidence` 表。 | MAIN v11，`DATA-EVD-001`；#20 待決 | `RULE-T08` |

**CASE-006 特例**：`AppendSource` 對無來源連結的手動問句**不會自動**標 `Stale`；這不是「全部依然有效」的保證。承辦人須檢查其問題內容是否仍適用；交付門禁按 [`DATA_MODEL.md §7`](./DATA_MODEL.md) 登錄的已實作/待決行為處理。

## 4. 主線 B：法源、犯罪構成要件與法律分析

| 規則 ID | 規範與人工決策 | 來源與現況 | 驗收案例 |
| --- | --- | --- | --- |
| **LAW-001** | 法源引註要能確認官方來源、條號、版本、修正／**實際施行**時間、取得時間、核驗人及記錄；`RetrievedUnreviewed` 不得冒稱 `Verified`。 | MAIN `legal_source`、`legal_source_verification`；[法規資料庫](https://law.moj.gov.tw/) | `RULE-T09` |
| **LAW-002** | 構成要件逐項記錄支持、反證與未知，標出待查事項；不得從罪名名稱倒推案情或推定所有要件成立。 | To-Be；#19/#20/#21 依賴決策 | `RULE-T10` |
| **LAW-003** | 任何法律結論先核對**行為時點**與**適用時點**，必要時另核對新舊法、過渡規定與特別法；不得只按最新文字套案。 | 法源時態契約待整合；人工法律審查 | `RULE-T11` |
| **LAW-004** | AI 法律分析僅為候選與缺口清單，未經人工查核不得將草稿作成定罪、程序告知或正式機關決策依據。 | MAIN 分析 Draft；B0 尚未驗收 | `RULE-T12` |
| **LAW-005** | 同一罪名或法律爭點引用不明、引文對不上、法源未核對，必須標 `UNKNOWN` / 待核驗；不能補造法條或法院見解。 | 產品要求；完整驗證待 #19/#21 | `RULE-T13` |
| **LAW-006** | 領域特殊操作（如毒駕、採尿、特殊身分告知）須有**當次有效的正式法源、行政規定與機關作業原件**及權責核定；未取得時不得寫死通用自動程序。 | 專項流程未驗收，BLOCKED | `RULE-T14` |

**日期及效力查核風險**：全國法規資料庫中的《個人資料保護法》顯示 **114 年 11 月 11 日修正且部分修正尚未生效**。各項義務必須以適用日期、施行命令與生效條文核對，不能把法規網頁「最新修正全文」一律當作已全面施行。官方參考：https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050021 。本段僅記法規版本風險，不代替法遵審查。

## 5. 主線 C：問句、詢問、回答

| 規則 ID | 行為／停止條件 | 版本及缺口 | 驗收案例 |
| --- | --- | --- | --- |
| **QUEST-001** | 每題有對象、調查目的、逐字引文或明確的人工來源註記、人工審核狀態；不得預設犯罪成立或誘導。 | MAIN `question`／來源對照；要件關聯待 #20/#21 | `RULE-T15` |
| **QUEST-002** | 問句不得在產生後直接視為 `Confirmed`；承辦人逐題核對確認或拒絕。 | MAIN `question.review` | `RULE-T16` |
| **QUEST-003** | 只有**目前有效且已人工確認**的問句，才可用於正式回答流程；既有回答只追加。`Stale` 問句不得新記正式回答。 | MAIN Domain／Storage 確認檢查；E2E 未驗 | `RULE-T17` |
| **QUEST-004** | AI 產生問句的來源定位必須先驗證**全部**，任何一題引用錯誤時**整批 0 筆入庫**，不得只寫成功前幾題。 | **MAIN 有部分入庫風險**；PR7 `AcceptAiQuestionBatch` 候選 | `RULE-T18` |
| **INQ-001** | 詢問場次的程序身分、有效指派、告知種類、告知時間、人工作成紀錄必須與案及人物一致；AI 不得冒用人員完成告知。 | MAIN v11 `inquiry_session`／trigger；正式 GUI 未驗 | `RULE-T19` |
| **INQ-002** | 問答、待查項目與矛盾資訊應保留原始資料和版本，不可因後續問句更正刪除已記錄回答。 | MAIN `pending_check*`、append-only `answer_record` | `RULE-T20` |

問句草稿的實際模型與 JSON 欄位以 [`TECHNICAL_DESIGN.md`](./TECHNICAL_DESIGN.md) 所指原始 Prompt 與程式驗證器為準，不以 Markdown 直接替代 runtime validation。

## 6. 支線 D：AI 外傳、人工審查與稽核

本節的 AI 規則為**業務契約**；資料分類、供應商核准、祕密處理及外傳決策矩陣只在 [`SECURITY.md`](./SECURITY.md) 維護。**依既有機關授權條件，只有完成去識別化且符合供應商/用途範圍的副本可以放行；前端確認不能取代真正的去識別化。**

| 規則 ID | 不可變操作契約 | main/候選差異 | 測試 |
| --- | --- | --- | --- |
| **AI-001** | 外部模型只提供草稿，**所有 AI 產物由人工決定採用**；不可透過生成時順便確認。 | MAIN 分析/問句 Draft；PR7 候選相同 | `RULE-T21` |
| **AI-002** | 每次實際出站前都須以已保存且未失效的來源與上下文建立**精確預覽**，包含確切要傳的 user content 與 system prompt；變更預覽後重新確認。 | MAIN 不具備；PR7 `ai.prepare` 候選 | `SEC-T03` |
| **AI-003** | 依 `SEC-DEC-20261114-01`：**機關授權範圍內完成去識別化的副本可放行**；須確認供應商/用途、沒有可合理重識別或不得外傳的機密資訊、逐次人工預覽確認及快照有效。核准文號不單獨決定放行；任一條件不符即 Provider 0 請求。 | 使用者政策 `DECIDED`；MAIN 沒有完整防線；PR7 部分候選但尚未完成真機安全驗收 | `SEC-T01`～`SEC-T06` |
| **AI-004** | 未有合法/適用來源或輸出引文對不上時，草稿保留不確定或整批拒絕；不可自動補造虛構法律依據。 | MAIN 部分驗證；PR7 強化；B0 未驗 | `RULE-T22` |
| **AI-005** | AI 生成前後均需比較來源與依賴快照，過時就丟棄；產物與 AI 操作完成應同一 SQLite transaction，否則不得聲稱稽核閉環。 | MAIN 不完整；PR7 v12 候選 | `RULE-T23` |
| **AI-006** | AI 斷線／未授權／超時應退回**人工工作路徑**；不得自動改供應商、跳過政策或重送原文。 | 主線可人工編輯；正式流程待 E2E | `RULE-T24` |
| **AI-007** | 評測須用預先鎖版的虛構黃金案例與官方法源，追溯正確性與可驗證性；競品行為研究不得反推 UNKNOWN 的內部機制。 | Round 0／B0／G1 仍待完整驗證 | `RULE-T25` |
| **AI-008** | 以 `data-deidentification` 固定版核心作本機去識別化**候選實作**：必須先在虛構司法案例 A/B 測試證明不增加漏遮蔽或破壞精確引文；使用者逐次確認才能送出；實際判斷規則統一見 `PRIV-015`～`017`。 | **PROPOSED**；上游來源 `1f7b929` 已靜態核對，judicial3 未整合、Windows E2E 未驗 | `SEC-T13`～`SEC-T17` |

**現行安全矛盾**：`MAIN` 的 Desktop 生成入口使用 `CaseHost.BuildAiGateway`，而 `AiGateway(..., bool syntheticOnly = true)` 預設允許合成資料路徑；未見入口的完整真實資料分類與人工預覽閘，**不得**從此推論系統能辨認輸入是否真實。`PR7_CANDIDATE` 的 `AiOutboundGate.RequireReviewedGeminiDisclosure` 依內部聲明作 Gemini 放行，不等於已核實的正式機關文件。兩種分支都不能以本文件放行真實案件。

## 7. 支線 E：條陳、正式文書、移送、備份

| 規則 ID | 要求 | 一手依據及版本 | 測試 |
| --- | --- | --- | --- |
| **BRIEF-001** | 條陳工作路徑為**純文字**，保留原始空白、縮排與換行，不自動製作 Word。 | 決定方向；MAIN `document.export` 殘留；LOCAL/PR7 候選已移除 | `RULE-T26` |
| **BRIEF-002** | 「保存」只建立 Draft；「確認」是獨立人工作業；來源失效後須重審，禁止 `Stale → Confirmed`。 | MAIN UI 有自動確認舊路徑；PR7 候選分離；DB trigger 既有 | `RULE-T27` |
| **BRIEF-003** | 複製前必須確認**所選槽位、內容版本、已人工確認且未過時**；不得將 `is_active` 當成條陳有效性。 | 部分 To-Be；MAIN 仍有 UI 差距 | `RULE-T28` |
| **DOC-001** | 正式文書只採正式核定範本，預覽→修改→再次確認→匯出／登記；範本未到或未審停止正式產製。 | 正式範本、程序驗收 BLOCKED | `RULE-T29` |
| **DOC-002** | 條陳純文字功能與正式 DOCX、手動 `document.register_transfer` **不可互相刪改**；文件版本只追加，不覆蓋舊版。 | MAIN `document_version`、`document.register_transfer` | `RULE-T30` |
| **BACKUP-001** | 備份包含檔案與 SQLite 一致性檢查；還原只能到獨立空目錄，驗證失敗不覆寫現庫。 | MAIN `RestoreBackupToNewDirectory`、工具 | `RULE-T31` |

## 8. 支線 F：開發代理與變更管制

| 規則 ID | 規範 | 可否機器檢查 |
| --- | --- | --- |
| **DEV-001** | 每次修改先鎖 Git commit、工作樹 dirty 狀態、schema 版本及相關 SSOT；只針對**同一基線**比較。 | Git 命令 + 版本快照 |
| **DEV-002** | 只在指定 Module 的 seam 修改；共有契約 `ICaseStore`、WebMessage 白名單、schema migration 由整合負責人審查，禁止 Agent 私自擴大表面積。 | ArchitectureTests + CODEOWNERS/PR review（待建） |
| **DEV-003** | 先用失敗測試固定 bug，再最小修復；新增規則同時加負例／安全回歸案例。 | xUnit + Node tests + TRX |
| **DEV-004** | 不以 `Issue closed`、CI 綠、PR Draft 關閉、文書存在當成正式驗收；必附同 SHA 測試與對應 L0/G0/G1/B0/M0 證據。 | [`ACCEPTANCE.md`](./ACCEPTANCE.md)（DRAFT） |
| **DEV-005** | 未經授權不得刪除 tracked bin/obj、稽核材料、歷史資料；外部網站逆向研究先核准、節省有限查詢配額、保存去敏可重現證據。 | Git status/diff、實驗契約 |
| **DEV-006** | 代理僅處理虛構開發資料，不向聊天、GitHub、第三方 AI、CI 上傳真實案件；密鑰只由正式 secrets store 管理。 | `SECURITY.md`、scanner、網路攔截測試 |
| **DEV-007** | 引入第三方去識別化程式前須 pin commit、保存 MIT 授權與依賴清單、在隔離環境測試；不能直接引用公共網站或臨時 CDN；每次 upstream 升版要重跑隱私負例與引文品質。 | `TECHNICAL_DESIGN.md §6.3`、`SEC-T13`～`17` |

## 9. 規則與測試的可追溯最小集合

| 測試族群 | 覆蓋規則 | 最低可觀察證據 | 本次結果 |
| --- | --- | --- | --- |
| CASE 核心 | `RULE-T01`～`T08` | 源碼位置、測試方法、SQLite 前後 snapshot 與 SHA-256 | SOURCE 已查；RUNTIME `NOT_VERIFIED` |
| LAW / 要件 | `RULE-T09`～`T14` | 官方法源版本及施行證據、法律專家按構成要件逐項盲評 | 人工法源未完整驗，`BLOCKED` |
| 問句與詢問 | `RULE-T15`～`T20` | 引文精確匹配、跨案拒絕、事前告知的人工紀錄、UI 流程 | 部分程式可查；正式程序 `NOT_VERIFIED` |
| AI 生成 | `RULE-T21`～`T25` | 不符合條件時 Provider fake 0 請求、合格去識別化正例、生成快照、原子交易、Round 0 計分 | 授權條件已決策；PR7 候選，正式部署/安全驗收 `NOT_VERIFIED` |
| 條陳與文書 | `RULE-T26`～`T31` | 空白逐位元相同、Draft≠Confirmed、Word 入口檢查、備份/還原雜湊 | 合併及實機驗收待辦 |
| 資安 | `SEC-T01`～`T12` | 見 [`SECURITY.md`](./SECURITY.md) | 本次未重跑 |

`RULE-T18`（錯題整批 0 筆）與 `SEC-T01`（未授權外傳 provider 0 請求）為 **P0 blocking acceptance**；PR #7 自動化成功不能替代去識別化有效性與正式部署驗收。

## 10. 首要衝突、待決策與變更紀錄

| 風險／差異 | 影響規則 | 現況及下一個處理 Gate |
| --- | --- | --- |
| `main` 原始生成命令、預設 `syntheticOnly:true` 無法自證真實/合成分流 | `AI-002/003`、`PRIV-001` | P0；合併前須拒真實案件，在測試環境以網路層證實阻擋 |
| PR7 的 Gemini 放行與使用者「去識別化＋使用者逐次確認後放行」條件未完整對齊 | `AI-003`、`PRIV-002/005` | P0；以合成測試驗證實際去識別化、預覽、授權供應商與負例阻擋；機關條款細節仍待核對，不把文號設唯一開關 |
| `main` 問句逐題提交，可能半批成功 | `QUEST-004` | P0；先做失敗注入測試，再取代為全批單交易 |
| 條陳保存即確認、Word CTA 分支差異 | `BRIEF-001/002` | 合併／本機 HEAD／WebView2 複製驗收 |
| 資料模型只有 `fact`、`pending_check` 等基礎，無完整 offence-element-evidence 資料鏈 | `CASE-008`、`LAW-002` | #19→#20→#21 訂 Interface 後設計、測試、遷移 |
| 法規最新修正不等於全面施行 | `LAW-001/003` | 每次核對官方現行生效版與行為日期 |

**更新規則**：新增規則不得改動既有 `INV-*` 的含義；需要修改失效條件時先更新 `DATA_MODEL.md`、加失敗測試、核准後同步修訂本文件。政策例外只能由有正式權限者核定，並寫入 `SECURITY.md`，不能由開發者自行加入例外旗標。文件更新需記錄新 SHA、理由、受影響測試、審查人及生效日。`DRAFT → REVIEWED/LOCKED` 需另行核准。

## 11. 原始證據清單

- GitHub `main@fa03b1c`：[`SourceStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.cs)、[`ContentStore.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/ContentStore.cs)、[`WebMessageTrustBoundary.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs)、[`AiGateway.cs`](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Ai/AiGateway.cs)。
- [Draft PR #7](https://github.com/yungtang20/judicial1/pull/7)、[CI run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595)（256/256 .NET、8/8 Node 的 PR 作者驗收報告；已核對 run success；Windows WebView2 真人操作未通過）。
- 官方法規：[全國法規資料庫《個人資料保護法》](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050021)、[《個資法施行細則》](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050022)。
