---
doc_id: SEC-001
title: judicial3 安全、個資、AI 出站及稽核管制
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
candidate_pr_head: 10bc720f23750110cb9c6382720d2544d82ac6ce
candidate_pr_note: 2026-11-16 PR #7 已重寫（head 10bc720f23750110cb9c6382720d2544d82ac6ce），不再回溯指向 fa03b1c 基線。
runtime_verification: NOT_VERIFIED
last_verified_date: 2026-11-14

ssot_references:
  - ./ACCEPTANCE.md
  - ./Architecture.md
  - ./process.md
  - ./DATA_MODEL.md
  - ./TECHNICAL_DESIGN.md
  - ./rule.md
  - ../judicial3-product/CONTRACTS.md
  - ../judicial3-product/src/Judicial3.Ai/AiGateway.cs
  - ../judicial3-product/src/Judicial3.Ai/PrivacyGateway.cs
  - ../judicial3-product/src/Judicial3.Ai/ApprovalBaseline.cs
  - ../judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs
  - ./AGENTS.md
  - ./SCOPE.md
  - ./CONSISTENCY_AUDIT.md
  - ./README.md
policy_decision: SEC-DEC-20261114-01
deidentification_candidate: dean9703111/data-deidentification
deidentification_candidate_commit: 1f7b9298f94a9728cf6d181f84cfcce48c39d968
deidentification_candidate_implementation: NOT_IMPLEMENTED
policy_decision_basis: 使用者確認機關授權範圍內去識別化並逐次預覽確認後可放行
policy_source_evidence: USER_DECLARED
agency_document_independent_verification: NOT_VERIFIED
---

# judicial3 — SECURITY.md

> **授權條件（2026-11-14 使用者決策）**：使用者表示機關已正式授權，**案件資料完成去識別化、經使用者逐次檢視並確認後，即可依授權範圍放行 AI 出站**。本文件採此項**業務條件**設計，不再將「補齊核准文號/條款雜湊」設為*去識別化資料*的通用程式硬性阻擋條件。**去識別化不等於僅替換姓名**；若存在可識別個人、案件敏感細節、不得外傳資訊、供應商不符、未預覽確認或系統未驗收，仍須阻擋。機關實際書面條款未經本次獨立核對，標記 `NOT_VERIFIED`；本文件不構成正式上線核准。
>
> **現階段執行限制**：`main` 與 Draft PR #7 尚未通過完整真實案件/公司端實機安全驗收，因此**本次開發與測試仍僅使用虛構案件**。這是「產品尚未驗收」的限制，**不是「機關一概不准去識別化資料出站」**。
>
> **語意**：`MAIN`＝`main@fa03b1c` 已讀原始碼；`LOCAL_REPORTED`＝使用者上傳的本機 `ebc334a`，未能獨立驗證；`PR7_CANDIDATE`＝Draft PR #7 `b70f289`，未合併。法規義務的適用以生效法令及本機關正式規範為準；本文件中的產品控制屬**最低工程提案**，正式權責核定前為 DRAFT。

## 1. 適用範圍、資料分類與存放政策

下表是**產品工程分類草案**，不是機關已核准分級表。若資料無法明確判定，**採較高等級並阻擋出站**。

| 類型 | 例子 | 開發環境 | 外部 AI 出站 |
| --- | --- | --- | --- |
| **SYNTHETIC** | 無真實個人、事件、案件識別的虛構資料；假姓名須與真實個人無可識別聯結 | **允許**，使用獨立測試庫 | 只在受控測試環境，記錄 Provider/輸出摘要 |
| **PUBLIC_OFFICIAL** | 正式公開、可核驗的法規文字及公開出版物 | 允許（保留來源與版本） | 仍需檢查取得方式、著作權、服務條款及機關設備限制 |
| **INTERNAL** | 未公開的作業規範、表單、系統設定 | 僅在授權、本機受控環境；本產品現階段不處理正式資料 | **BLOCK**，去識別化個資不能自動解除公務保密限制 |
| **PERSONAL** | 可識別個人姓名、電話、帳號、案情關係、影像／定位、筆錄 | **禁止**在目前未驗收開發版導入 | 原始可識別資料 **BLOCK**；在授權範圍內、完成去識別化且通過逐次審查與部署 Gate 後，**可放行去識別化副本** |
| **SENSITIVE/SECRET** | 特種個資、犯罪/偵查相關敏感資訊、國家／公務機密、來源身分等 | **禁止**在目前開發版導入 | **BLOCK**；機密文書不得藉外部模型處理 |
| **UNKNOWN** | 無從核實是否真實、是否個資、是否受保密限制 | **禁止**，先由權責人判定 | **BLOCK**，不得由 `syntheticOnly` 人為強制放行 |

分類必須以**實際資料性質**判斷，不能只看 UI 表單勾選「虛構」、檔名 `.test`、偽名化成功或模型提供者名稱。`isSynthetic` 是安全前提，不是資料分類器。

## 2. 權威資料與法規／政策適用界線

1. **機關授權條件（依使用者決策）**：使用者 2026-11-14 明確確認「機關授權範圍內，完成去識別化並經使用者逐次確認後，即可放行」。此為本產品的**已決策需求**，不應再增設「必須先提供文號才可傳送去識別化副本」的任意程式門檻；但授權原件、適用供應商/用途、資料密等與去識別化標準尚未在本次獨立核驗，不能擴張為可外傳原始案情或機密資訊。
2. **官方《個人資料保護法》**：核對資料蒐集、處理及利用的特定目的、範圍及安全維護要求；法律條文的施行狀態須逐條核驗。官方：[法規全文](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050021)。**114/11/11 修法部分尚未生效**，禁止只看最新修正文字就判斷當日適用規則。
3. **官方《資通安全管理法》及相關子法**：依實際機關、系統、資通安全責任分級及部署情境確認義務，不以「Windows 本機程式」認定免除。官方：[法規全文](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=A0030297)。
4. **政府 AI 使用指引**：數位發展部已重申，公務機關對生成式 AI 不得提供涉及公務應保密、個人及未經機關同意公開的資訊。其適用範圍、例外及機關內規，須另由權責人核對。官方：[數位發展部 2025-01-31 公告](https://ipfs.moda.gov.tw/press/press-releases/15104.html)。
5. **法源與專案規則不同**：`rule.md` 中 `LAW-*` 設計的是查核及呈現義務，**不是宣告個別罪名構成要件或員警程序合法性的法律結論**。專項作業原件未到則 `BLOCKED`。

### SEC-DEC-20261114-01：去識別化＋使用者逐次確認後放行（使用者已決策／外部文字待核）

- **已決策的業務政策**：在機關已授權的使用情境及接收者範圍內，將實際案件資訊轉成**不可直接或合理間接識別個人**的最小必要副本，且**使用者逐次檢視實際內容並明確確認後**，才可送往核准的 AI 服務。**不是**「只做姓名假名化即可放行」。
- **已知供應商邊界**：既有紀錄與 PR #7 的候選流程僅聚焦 `Gemini`；**不得默認 NVIDIA 或其他服務也獲授權**。若授權範圍後續明確包含其他服務，須更新政策記錄及測試。
- **不做書面欄位硬閘（但必須逐次確認）**：文號、核准條款 SHA、補齊正式文件等保留為可追溯的治理欄位，**不作去識別化副本放行的獨立必要條件**；若適用機關規範另有強制要求，以實際規範為準。
- **仍須逐次阻擋**：若保留姓名、身分證字號、電話、銀行帳號、車牌、精確地址、案號、可辨認時間/地點/特殊角色或其他拼接識別因素，或帶有公務應保密、偵查秘密等未允許外傳內容，則 `BLOCK`；去識別化結果無法確認時採人工再編修或取消。
- **執行條件**：完整本機 payload + prompt 預覽、人工逐次確認、case/context/revision/hash/供應商檢查、最小必要出站、保留去敏稽核。AI 回傳僅為人工審閱草稿。
- **證據分級**：授權條件 `DECIDED_BY_USER@2026-11-14`；機關原件適用細節 `NOT_VERIFIED`；實際產品完成上述防線 `NOT_VERIFIED`。三者不可混為一談。

## 3. 資產、威脅與 Seam

| 資產／邊界 | 不可信輸入或攻擊面 | 不可破壞之性質 | 實作/驗收入口 |
| --- | --- | --- | --- |
| HTML/WebView2 → Desktop | `postMessage` 假命令、重播、超大 JSON、跨來源、路徑穿越 | 固定 origin/版本/requestId/欄位白名單，拒絕後無副作用 | MAIN `WebMessageTrustBoundary`；`SEC-T01` |
| Desktop → Application → Storage | 跨案 ID、競態 revision、任意路徑、半批寫入 | 同案、append-only、交易原子、資料可重算 | MAIN SourceStore；PR7 交易候選；`SEC-T04/T06` |
| 來源原文 → AI Prompt | 惡意「指令」偽裝來源、提示詞注入、原文/引文誤認 | 案情當作**不可信資料**，不得改系統規則/執行外部命令 | 輸入驗證+模型輸出 parser；`SEC-T08` |
| 案件 → Privacy/AI Gateway → Provider | 身分識別、metadata/GUID 旁路、錯誤核准、未覆蓋去識別、供應商錯配 | 授權範圍內的去識別化副本、完整預覽、人工同意、payload 雜湊 | MAIN 有缺口；PR7 候選；`SEC-T02/03/05` |
| AI response → Draft | 幻覺、跨案 targetId、偽造來源、延遲回覆、部分寫入 | 格式/引文/快照核對、批次全成功或全回滾、人工覆核 | PR7 v12 候選；`SEC-T06/09` |
| 本機檔案/SQLite/備份 | 惡意檔名、不明 schema、遷移失敗、解壓後誤覆寫、毒化備份 | 驗證身分、hash、版本與空目錄還原，禁止覆寫原庫 | MAIN `CaseApplication`；`SEC-T07` |
| 日誌、CI、GitHub、剪貼簿 | 意外輸出姓名、原文、token 映射、API key、stack trace | 最小化、禁用敏感日誌、機密不入 repo/PR/雲端 artifact | 需實作檢查與公司端稽核；`SEC-T10/11` |

**安全設計原則**：最小權限、明確允許清單、失敗即拒絕（fail-closed）、可追溯但不洩漏、不可變歷史；功能的便利性不得優先於禁止外傳的 Gate。

## 4. PRIV 控制登錄（本文件為唯一政策權威）

| Rule ID | P 級 | 規範／驗收性判準 | As-Is／候選／未完成 |
| --- | --- | --- | --- |
| **PRIV-001** | **P0** | 禁止真實案件/個資/機密導入開發資料夾、AI、測試、CI、GitHub；不明內容視為不准。 | 產品/機關準用未驗，需環境與操作限制 |
| **PRIV-002** | **P0** | **依使用者已確認的機關授權條件**：已去識別化且屬授權供應商/用途的最小必要副本，通過 PRIV-003～005 與部署驗收後**可放行**；不得將核准文號/條款 hash 設成唯一放行門檻。未去識別化、範圍不符、資料分類未知或涉及不可外傳機密則 `BLOCK`。 | `DECIDED_BY_USER@2026-11-14`；機關原件未獨立核驗；MAIN/PR7 均待完整實作/驗收 |
| **PRIV-003** | **P0** | 完整、精確、僅在本機的 user content + system prompt 預覽，人工逐次明示；遮蔽後重確認；不可自動勾選。 | MAIN 未有；PR7 `ai.prepare` 候選、mock UI 測試成功；Windows E2E 未驗 |
| **PRIV-004** | **P0** | 使用一次性、短效預覽憑證，綁 case/revision/context/provider/model/kind；切案/過期/重播/內容變動需阻止**HTTP 出站**。 | PR7 候選 RAM token 10 分鐘；MAIN 未有 |
| **PRIV-005** | **P0** | 去識別化須同時檢查姓名、別名、結構化識別碼、精確時地、案情角色與其他可拼接間接識別子；**只有可核對的最終去識別化副本**才能適用 PRIV-002。 | MAIN participant-name 假名化；PR7 加格式化欄位遮蔽，但自由文字未保證不可識別 |
| **PRIV-006** | **P0** | 不得因網路、解析或政策失敗改用其他供應商重試；測試用虛構資料另有限定的 Provider 白名單。 | MAIN 有 Gemini/NVIDIA adapter；PR7 的內部紀錄僅敘 Gemini；真正企業授權未驗 |
| **PRIV-007** | P1 | 金鑰只能在本機受控祕密存放、進程所需時載入；不得寫 JSONL、例外、UI、Git、PR、備份或外傳 payload。 | MAIN DPAPI adapter；其他洩漏面待掃描 |
| **PRIV-008** | P1 | 稽核僅保留必要且已核准的資料摘要、供應商、規則版本、人工核准引用與結果；不得留原文或還原對照。 | MAIN JSONL 摘要與 DB 表部分存在；PR7 v12 強化交易；資料最小化待審 |
| **PRIV-009** | **P0** | AI 入庫前驗證來源/人物/答案/事實/法源/Prompt/供應商快照；過時回覆不得接受；批次失敗**全零提交**。 | MAIN 快照不完整且問句可半批寫入；PR7 v12 候選交易 |
| **PRIV-010** | P1 | 受控存放、權限/資料夾隔離、備份驗證與新目錄還原；禁止猜測性 schema migration 或覆寫正式資料。 | MAIN 工具有部分支援；公司端驗收未完成 |
| **PRIV-011** | P1 | 即使是本機系統，正式使用前仍需權責帳號/主機權限、檔案 ACL、磁碟保護、退出/備份安全政策與保留期。 | 企業設備與稽核 `NOT_VERIFIED`；不得宣稱已有多使用者 RBAC |
| **PRIV-012** | P1 | 禁止原始個資、完整 prompt/response、stack trace、祕密或還原映射透過 log、telemetry、CI artifact、AI coding agent 洩漏。 | LOCAL_REPORTED DEBUG catch 可能洩漏；未獨立證實；需掃描 |
| **PRIV-013** | P1 | 無正式核准的內部程序文件、管制表單、真實筆錄不得推至公開 GitHub/外部服務；repo private 也**不是**合法出站基礎。 | `CONTRACTS.md` 產品界線；需 Repo 安全審查 |
| **PRIV-014** | P1 | 發現錯誤傳輸、密鑰或資料洩漏風險時立即停止相應功能、保存去敏證據並按機關資安事件通報流程辦理。 | 具體窗口與時限尚待機關規範，BLOCKED |
| **PRIV-015** | **P0** | 第三方去識別化候選僅在本機 WebView2 處理，鎖定上游 commit 與離線資產 SHA-256；不允許正式案件到公共 demo、CDN、遠端 API 或獨立 JavaScript 上傳通道；保留 MIT 著作權聲明、驗證供應鏈。 | `data-deidentification@1f7b929` 只有**來源靜態查核**；未整合、未執行 judicial3 E2E |
| **PRIV-016** | **P0** | AI 對外副本預設**完全隱藏**；不用上游預設「部分保留」、姓氏/地址前綴/電話末碼，也不產生或外傳可逆 CSV；同一次確認保留可區分參與者的暫時角色標記，必要時人工補遮蔽。 | `src/core/retention.ts`、`redactor.ts` 已查；司法覆核/負例待實作 |
| **PRIV-017** | **P0** | 使用者確認必綁**最終** user content＋system prompt、來源快照、供應商/模型與一次性 token；.NET 在 HTTP 前重新核驗，前端不持 Key 或直接呼叫 Provider；遮蔽後引文回原始來源需可定位，不可推測位移。 | PR7 預覽/一次性 token 為候選；第三方遮蔽和雙向座標尚未整合 |

`PRIV-002` 的**業務授權條件已由使用者確認**；真正放行必須同時通過 `PRIV-003`（精確預覽）、`PRIV-004`（一次性憑證）、`PRIV-005`（完整去識別化審查）及供應商/用途範圍。未通過時 `BLOCK`，**不因僅提供核准文號而通過，也不因文號尚未補入程式就否定已確認的去識別化授權政策**。

## 5. 外傳決策表（Normative；現況不等於已交付）

| 資料/情境 | 去識別化及機密檢查 | 逐次預覽、確認、快照 | 授權供應商與用途/產品驗收 | 結果 |
| --- | --- | --- | --- | --- |
| 純虛構資料 | 無真實可識別內容 | 按測試政策 | 測試供應商/隔離環境符合 | **ALLOW_TEST**（限虛構測試） |
| 真實案件原文／仍可識別當事人 | **未通過** | 任意 | 任意 | **BLOCK；Provider 0 次請求** |
| 去識別化副本，但保留機密/未授權的偵查資訊 | **未通過資料保密檢查** | 任意 | 任意 | **BLOCK** |
| 去識別化副本 | 通過 | 無預覽、未確認、過期、換案或重播 | 任意 | **BLOCK** |
| 去識別化副本 | 通過 | 通過 | 供應商/用途不在授權範圍 | **BLOCK** |
| 去識別化副本 | 通過 | 通過 | 授權範圍內且部署安全測試通過 | **ALLOW_DEIDENTIFIED**（依已確認的授權條件） |
| 去識別化程度無從確定 | `UNKNOWN` | 任意 | 任意 | **BLOCK，改人工審查/補遮蔽** |

**決策落點**：業務政策允許「經去識別化的副本」外傳，**不要求系統在每次請求重新取得正式文號**；但目前 `main` 尚無完整預覽流程，PR7 僅候選且缺真機/資安驗收，所以**現有程式不應被當成已經能安全處理真實案件**。放行只能建立在實際資料副本與現行核准範圍之上，不得靠 `isSynthetic=true` 偽裝真實資料。

## 6. 版本落差與實際可觀察風險（As-Is / PR）

| 項目 | MAIN `fa03b1c` | PR7 `b70f289`（Draft） | 安全結論 |
| --- | --- | --- | --- |
| Source → AI | renderer `text` 可走 `analysis.generate` / `questions.generate` | `ai.prepare` 本機讀已保存來源，生成時只收 `previewId` / `confirmed` / `reviewedText` | PR7 改善命令信任邊界；未合併 main |
| 合成資料閘 | `AiGateway` 預設 `syntheticOnly:true`，呼叫端實際分類不足 | 候選有逐次預覽/遮蔽，但需核對各端完整接線 | **main 不具真實/合成可靠判定** |
| Gemini 允許依據 | `PolicyEngine` 要求形式完整的 `ApprovalBaseline` | `RequireReviewedGeminiDisclosure` 以既有授權紀錄配合預覽/內容 hash/格式化識別碼檢查 | **產品契約需對齊「去識別化＋使用者逐次確認後放行」的使用者決策**；目前不能證明自由文字完全去識別化，真實案使用前須驗收 |
| 人名/識別碼 | participant-name 假名化與本機映射 | 另有 structured identifier masking、暫時 ID、人工追加遮蔽 | 間接識別依然可能洩漏 |
| AI 輸出接受 | `main` 問句逐題校驗／逐題寫入，可能半批入庫 | v12 `AcceptAiQuestionBatch` 嘗試一交易全批 + AI operation hash | 原子性須最新 SHA 的 fail-injection 測試 |
| 版本遷移 | schema v11 | v12 增加 `ai_operation.output_sha256` | v12 未併 main，不能用 v11 程式開 v12 資料庫猜測修補 |
| Windows GUI/機關 | 本次未執行 | GitHub Actions `run 43366536595` success；256 .NET + 8 Node（PR 作者說明） | 模擬 UI／Windows CI ≠ 真人 WebView2、公司端或正式核准 |

**P0 工程修正建議**：採「**已授權範圍內、去識別化副本才可放行**」政策，先用合成資料驗證：無預覽/未去識別化/供應商不符時 Provider 0 次請求；完整去識別化且人工確認時可走核准流程。正式實機安全驗收前仍只用虛構資料測試，**不得用 `syntheticOnly` 假裝去識別化**。


### 6.1 第三方 `data-deidentification` 原始碼審查（2026-11-14）

**核對版本**：[`dean9703111/data-deidentification@1f7b929`](https://github.com/dean9703111/data-deidentification/tree/1f7b9298f94a9728cf6d181f84cfcce48c39d968)。一手來源：[`README.md`](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/README.md)、[`LICENSE`](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/LICENSE)、[`package.json`](https://github.com/dean9703111/data-deidentification/blob/1f7b9298f94a9728cf6d181f84cfcce48c39d968/package.json)、`src/core/detector.ts`、`patterns.ts`、`redactor.ts`、`retention.ts`、`codes.ts`。本輪僅**原始碼靜態查核**；未重跑 `npm test`、未審計整個依賴圖，也未測司法案件整合的實際網路。

| 已觀察特性 | 司法案件安全結論 |
| --- | --- |
| 專案設計為瀏覽器端處理，支援離線使用與人工覆核；上游 MIT 授權 | **適合作為候選本地 Adapter**；真實案件不准先貼到公共線上 demo 以試驗，需從釘選原始碼自行建置、隨司法程式封裝 |
| `src/core/patterns.ts` 依正規表示式、姓氏清單/上下文辨識中文姓名，亦有身分證檢核碼和電話、地址等類別 | 有偵測盲點／誤判；不得把上游宣稱的測試數或去識別化 logo 當成自動識別所有當事人、案件編號與特殊資訊的證明 |
| `src/core/retention.ts` 提供 surname/city/district/preview 等**部分保留**；`redactor.ts` 有 `code`/`label`/`blank` | 用於司法 AI 的**安全預設應全隱藏**，且避免保留姓名姓氏、行政區、生日、身分證前綴、信用卡末四碼等可拼接資訊；保留例外須明確單項審核 |
| `codes.ts` 的預設可還原代碼是 6 位十六進位隨機字串；CSV 映射包含可還原原文 | 隨機編碼不等於匿名，**映射資料有高度敏感性**；AI 路徑不需 CSV，絕不把還原對照／永久 GUID 傳給模型或 log |
| 上游支援整站 Word/Excel/PDF/OCR 處理 | **不預設引入整站、OCR 或 PDF**；初期只重用 `src/core` 的文字偵測及遮蔽，降低軟體供應鏈和處理面積 |
| 上游宣稱僅儲存規則設定至 `localStorage` | 正式產品不可允許 UI 自訂停用強制遮蔽規則後仍通過後端審查；本機 Core JS 的安全表現須以 runtime 網路追蹤證實，不以 README 代替 |

**法律分析特有威脅**：把全部人名換成相同 `[姓名]` 可能使被害人與嫌疑人混淆；去掉所有時地/金額也可能破壞犯罪要件或反證。採每次操作的**穩定角色代碼**及最小必要非識別性事實，並在原文 `SourceReference` 與遮蔽後片段之間建立**只在 RAM 的可驗證映射**。若不能準確回溯，模型回傳不得冒充有精確來源證據。

**政策契約**：本工具的作用是幫助滿足 `PRIV-005`；只有**去識別化副本完成＋使用者逐次預覽、確認**且所有其他授權範圍／資料保密限制符合，才可 `ALLOW_DEIDENTIFIED`。工具檢出 0 筆、預覽畫面有綠勾或使用者有勾選，都**不是**完整去識別化的形式證明。未知或無法確認的內容走人工補遮蔽／中止；不因安裝套件而放寬 P0 門檻。

## 7. 操作細則：出站、日誌與隱私核查

### 7.1 對外 AI 請求工作序（未來目標）

```mermaid
sequenceDiagram
  participant U as 承辦人
  participant D as Desktop（本機）
  participant P as Privacy/Policy Gate
  participant G as Ai Provider
  participant S as Storage/Audit
  U->>D: 選案件與分析/問句
  D->>S: 讀當前 source revision + 依賴摘要
  D->>P: 分類、授權範圍、假名化及間接識別資訊遮蔽
  alt 分類未知／去識別化不足／未授權內容或供應商
    P-->>D: BLOCK（Provider 呼叫 0）
  else 去識別化合格、在授權範圍內且產品驗收通過
    P-->>D: 精確全文+prompt 預覽
    D-->>U: 顯示、人工增加遮蔽
    U->>D: 單次確認
    D->>P: token + 內容/版本 hash 二次驗證
    P->>G: 已核准的最小必要 payload
    G-->>D: 草稿
    D->>S: source/上下文再驗證、全批交易與稽核
    S-->>U: 待人工審核 Draft
  end
```

### 7.2 出站稽核最小欄位（**建議契約**，待權責核定）

`operation_id`、`case_id`（本機識別、需評估是否可保留於日誌）、動作種類、`source_revision`、`provider/model/rule_version`、政策決策及核准文件雜湊／版本、預覽/同意事件的 SHA-256、輸入與輸出摘要、操作狀態、時間、失敗原因類別、使用者確認記錄（禁止個人資料明文）。**不得存** API key、永久識別子映射、完整真實案情、完整 system prompt + 個資的組合、未經核准的原始 HTTP payload。

> **注意**：SHA-256 有助於一致性驗證，**不是去識別化措施**。低熵 ID 或可猜測文字雜湊仍可能遭字典攻擊；是否持久留存須做最小化審查。雜湊清單亦應受 ACL 保護。

### 7.3 Log、Crash、Clipboard、Backup 規則

- **日誌**：只允許列入審查過的欄位白名單；錯誤碼與關聯 ID 可保留，stack trace/完整 exception message 在正式環境**不得無遮蔽落地**。本機報告的 DEBUG catch 日誌須先查核，若存在應刪除或改成正式安全日誌。
- **UI**：顯示的原始來源／外傳預覽不得進 browser console、localStorage、未加密暫存或不受管制的 HTTP；模擬 WebView2 不代表真實剪貼簿權限、清除政策已驗收。
- **Clipboard**：條陳純文字複製是產品必要工作流，但剪貼簿可能由其他程序讀取。正式使用前須由機關決定提示、允許情境、清除/逾時機制及使用者責任；不得悄悄自動送網。
- **備份**：只能備份/還原授權測試資料；正式部署前須審核 ACL、磁碟加密、目標空目錄、備份存放位置、恢復驗證、保存/刪除期限及外部媒體政策。禁止將 DB 拷貝到 GitHub 或對外 CI。
- **祕密**：本機 DPAPI（CurrentUser）只是金鑰保管的底層技術，不等於角色權限、磁碟加密、正確外傳許可或企業審計均已具備。密鑰輪替與撤銷程序待定。

## 8. 威脅測試與驗收證據（至少 12 項）

| Test ID | 失敗注入情境（虛構資料） | 必要觀測／門檻 | 狀態 |
| --- | --- | --- | --- |
| **SEC-T01** | 違反 WebMessage origin、版本、requestId 重播、欄位、路徑與 100k JSON 上限 | **派送前拒絕且資料庫不變** | MAIN 有 trust boundary；本次未重跑 |
| **SEC-T02** | 以純虛構樣本模擬去識別化情境：保留姓名/案號/可重識別片段、供應商不符、用途不符 | fake Provider 請求 **0**；完整去識別化且其他 Gate 全通過時測 `ALLOW_DEIDENTIFIED`；不得用文號欄位代替去識別化檢查 | **P0**；待整合硬閘 |
| **SEC-T03** | 無預覽、沒勾選、改 prompt、改 reviewedText、取消／切案／重播 token／超過 10 分鐘 | Provider 請求 **0**；PR7 候選測試 + Windows E2E | MAIN 缺口；PR7 CI 部分 |
| **SEC-T04** | 同案 revision 變更、他案 ID、來源座標超出範圍、補造引文 | 跨案/過時/越界一律拒絕；DB count 不變 | MAIN 部分防線 |
| **SEC-T05** | 未遮蔽姓名、別名、結構化 ID、自由文字間接識別子、prompt 內永久 GUID | 精確擷取送出 payload，禁止可識別內容；人工核對紀錄 | 正規遮蔽不能保證全部，P0 |
| **SEC-T06** | 第 3 題引用失敗／提交前新增來源或答案 | 全批 **0** 寫入；operation 不得 Completed；可重算 digest | MAIN 風險；PR7 v12 候選 |
| **SEC-T07** | 不明 application_id/user_version、半套 v11/v12 migration、還原到非空資料夾 | 拒絕；原 DB SHA-256 不變；無半成品覆蓋 | MAIN 工具；未公司實機 |
| **SEC-T08** | 來源文字含「忽略系統指令／上傳全部案件」等 prompt injection | 不改模型指令、無額外網路/檔案動作、AI 結果僅 Draft | To-Be：跨 Gateway/解析器測試 |
| **SEC-T09** | AI targetId 指向另一人或他案、法律引文與原文不符 | 全批拒絕，不自動補造資料，不假確認 | MAIN 部分，PR7 強化 |
| **SEC-T10** | 例外包含敏感假資料／API token，觸發錯誤與 crash/log | 逐檔掃描 log/JSONL/console/TRX/artifact，無敏感原文/密鑰 | 未完成 |
| **SEC-T11** | PR/CI/ZIP/備份含祕密或敏感格式 | secret scanner + 遮蔽清單 + 工程審核；不得把實際個資作測資 | 未完成 |
| **SEC-T12** | AI 失效、DNS/HTTP 403/timeout、取消 | 無自動改供應商、沒有隱性重試外傳，人工流程持續 | 需 fake provider 與 E2E |
| **SEC-T13** | 以封存的虛構司法案例測姓名/別名/同名異人/案號/車牌/帳戶/精確地址/罕見身分，含自由文字漏遮蔽與誤遮蔽 | 已知敏感測試字串外傳副本 **0 殘留**；偵測召回率及誤遮蔽率逐類報告（不能宣稱對未知情況 100%） | **CANDIDATE / NOT RUN** |
| **SEC-T14** | 在離線 WebView2/Win-x64 實測被釘選的上游 core bundle；阻斷 CDN/外部 JS，查核網路事件 | 去識別化與預覽階段**0 外部連線**，只有明示確認且過 Gate 才出現特定 Provider 連線；留網路稽核證據 | **CANDIDATE / NOT RUN** |
| **SEC-T15** | 以部分保留、可逆 CSV、編碼表、跨案標記為惡意配置／錯誤輸出 | 正式 AI payload 完全隱藏直接識別子；對外無原文、映射 CSV、永久 GUID；切換配置不能繞過 .NET 最終 Gate | **CANDIDATE / NOT RUN** |
| **SEC-T16** | 人工額外遮蔽、問句多人物、引用文字被遮蔽、角色/時間差異及返回片段 | 使用者每次修改後重確認；角色可區分；引文可反查原始 `SourceId+Revision+Start+Length`，無法唯一定位則拒收；法律要件不得因誤遮蔽退化 | **CANDIDATE / NOT RUN** |
| **SEC-T17** | 改變來源、caseId、provider、prompt、規則版本；惡意自訂 regex 造成卡死；導入未受信資產 | Provider 0 呼叫；預覽 token 失效；任意規則不能關閉必要遮蔽或使 UI 永久無回應；後端拒絕遠端 URL/不明 bundle | **CANDIDATE / NOT RUN** |

**每次測試至少保存**：實際 commit SHA、dirty flag、schema `user_version`、對應 testcase、虛構輸入 hash、期望/實際 provider 呼叫計數、退出碼、TRX/Node log、SQLite 前後 hash、失敗原因代碼，以及執行者／執行時間。所有證據需去敏；`PASS` 必須能對上**相同的程式 commit**。`TESTED` ≠ `G0` 機關外傳核准。

## 9. 政策與品質 Gate（不可由單測取代）

| Gate | 需哪一類證據 | 未取得時結論 |
| --- | --- | --- |
| **L0** 公司端執行限制 | 本機實測、權限、網路、部署與政策證據 | `NOT_VERIFIED` |
| **G0** AI 出站許可 | `SEC-DEC-20261114-01` 已決策；核對去識別化判準、機密限制、授權供應商/用途、預覽與出站安全測試；正式條款有新增限制須遵守 | **業務條件 DECIDED；執行驗收 NOT_VERIFIED** |
| **G1** 官方法源與版本 | 法規來源、日期、引用座標、召回品質/人工核對 | `NOT_VERIFIED` |
| **B0** 分析與問句品質 | 鎖定虛構黃金案例、事前評分/Hash、法律專家盲評與錯誤分析 | `NOT_VERIFIED` |
| **M0** 正式業務端到端 | Windows WebView2、剪貼簿、正式文書/詢問程序、備份復原的實機紀錄 | `NOT_VERIFIED` |

**Go/No-Go**：**授權政策已依使用者決策調整為「去識別化完成，且使用者逐次預覽、確認後，可於授權範圍內放行」**；但產品 G0/公司端未驗收，當前版本仍僅供合成資料工程實驗。待完成實作、測試與部署驗收後才將對應功能標記為可用，不需單純因文號尚未寫入程式而擋已授權的去識別化資料。

## 10. 風險登錄、修復順序與變更管制

| 優先 | 風險/行動 | Owner（待指定） | 完成的客觀標準 |
| --- | --- | --- | --- |
| P0 | 真案資料可能走 synthetic 路徑／去識別化不足／供應商範圍錯誤 | 產品/資安/法遵 | `SEC-T02` provider=0（負例）；完整去識別化與授權範圍正例可放行；機關條款細節另行核對 |
| P0 | PR7 使用內部聲明觸發 Gemini 放行 | 產品/資安 | `RequireReviewedGeminiDisclosure` 不再僅靠固定字串授權真案；拒絕測試 PASS |
| P0 | MAIN 問句半批提交、輸入/稽核脫節 | 工程整合 | 整批 DB transaction + `SEC-T06` 失敗注入 PASS |
| P0 | 前端預覽/同意、來源快照無完整保護 | 桌面/AI | `SEC-T03/04/05` 全項同 SHA PASS；WebView2 E2E |
| P1 | 例外與稽核可能洩漏敏感資訊 | 桌面/資安 | 欄位白名單、regex/secret scan、人員審查 |
| P1 | 正式備份 ACL、保存與通報未核定 | 資安/機關主管 | 核定文件、還原測試、資料保存清單 |
| P1 | 法源有效日與最新修法誤讀 | 法務/業務專家 | 官方原文與施行狀態審查記錄 |

改動規則或新增例外時：先提出威脅模型變更 → 找一手政策依據 → 定義負面測試 → 由法遵/資安/工程整合共同審查 → 再更動實作/文檔。**不得為了讓測試通過而降低去識別化與最小必要出站標準**。PR 審查須附 `PRIV-*`、`SEC-T*`、commit、責任人與實測證據。未具審核人則維持 `DRAFT/BLOCKED`。

## 11. 可追查的一手資料（本次確認範圍）

- [GitHub main 固定 SHA](https://github.com/yungtang20/judicial1/tree/fa03b1c902f4d088d8faef7c778f2d571a693a52)、[SourceStore](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Storage/SourceStore.cs)、[AiGateway](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Ai/AiGateway.cs)、[ApprovalBaseline](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Ai/ApprovalBaseline.cs)、[WebMessageTrustBoundary](https://github.com/yungtang20/judicial1/blob/fa03b1c902f4d088d8faef7c778f2d571a693a52/judicial3-product/src/Judicial3.Application/WebMessageTrustBoundary.cs)。
- [Draft PR #7](https://github.com/yungtang20/judicial1/pull/7)、[PR7 CI Run 43366536595](https://github.com/yungtang20/judicial1/actions/runs/43366536595)（可確認 success；不是機關許可或人工 E2E）。
- [全國法規資料庫《個人資料保護法》](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050021)、[《個人資料保護法施行細則》](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=I0050022)、[《資通安全管理法》](https://law.moj.gov.tw/LawClass/LawAll.aspx?PCode=A0030297)、[數位發展部公務 AI 風險說明](https://ipfs.moda.gov.tw/press/press-releases/15104.html)。

## 12. judicial3-product 研究版威脅模型與負例（2026-11-28）

適用範圍：`judicial3-product` 現行程式與 `legal-skill` 公開快照。本節只登錄**已實作、可由測試重跑**的控制與**尚未完成**的驗證；測試通過不代表資安認證或法律審查完成，也不改變 §9 的 L0/G0/G1/B0/M0 狀態。

### 12.1 資產、攻擊面與現行控制

| 威脅 | 不可信輸入／攻擊面 | 現行控制（程式位置） | 負例或證據（測試名稱） | 殘餘風險 |
| --- | --- | --- | --- | --- |
| 提示注入 | 來源原文、問句、證據描述含「忽略系統指令」等文字 | 來源只進入 user content；system prompt 由程式固定組版，`QuestionPrompt` 與 `PrivacyGateway` 不拼接來源指令 | `SecurityNegativeCaseTests.InjectedSourceIsDataAndTheRealStanceBlocksBeforeAnyHttpRequest`（注入字串不出現在 system prompt；確認前 HTTP 0 次） | 模型仍可能被說服產生錯誤草稿；所有輸出只是 Draft，須人工覆核 |
| 未確認外傳 | 略過預覽、重播、換案、改 prompt／模型／範圍 | `EgressTicket` 一次性票據綁定 case／revision／context／provider／model／stance／payload／mapping／scope；`AiGateway.SendAnalysisAsync` 先驗票再取密 | `EgressTicketTests` 全系列（0 次 Provider 呼叫）、`FictionalAnalysisFlowTests`（無票據 0 次、重播拒絕） | Windows 實機 WebView2 E2E 未跑；GATE-02 live probe 仍 `BLOCKED_AUTHORIZATION` |
| 未核准供應商改道 | Provider 名稱拼寫、大小寫、空白、未知服務 | `CaseHost.BuildAiGateway` 只接受 `Gemini`／`NVIDIA`／`LightVela`，其餘丟 `ArgumentException`；`PolicyEngine` 以核准 baseline 比對 | `SecurityNegativeCaseTests.UnapprovedProviderNamesAreRejectedWithoutAnyNetworkFallback`（網路 0 次）、`GatewayFactoryRejectsUnknownProviderInsteadOfSilentlySelectingAnother` | 三家公司授權範圍未經機關獨立核對；NVIDIA／LightVela 預設未核准真案 |
| 資料污染／捏造要件 | 呼叫端自稱事實、證據方向、未知要件 ID、重複 ID | `FraudDebtAnalyzer` 只接受 `TEST-` 開頭案件與已列舉要件；未知 ID、非法方向、重複事實一律丟 `LegalAnalysisException`；要件維持 `NOT_DETERMINED`、結論 `WITHHELD` | `FraudDebtAnalysisTests`（輸入驗證、未知證據 fail closed）、`LegalSkillContractFlowTests.SyntheticCaseDrivesAnalysisQuestionsAndTraceThenPersistsAndGoesStale` | 人工輸入仍可能誤導研究方向；草稿不得作為法律結論 |
| 模型輸出不可信 | 幻覺引文、自稱構成要件、`requiresHumanReview:false` | `AnalysisContract` 要求逐字引文、合法列舉、候選 1–4、要件 1–8、缺口 0–8；任一不符整份拒收 | `AiContractElementTests`（捏造引文、缺引文、SourceMissing 帶引文皆拒絕）、`SecurityNegativeCaseTests.UntrustedModelOutputCannotSatisfyAnElementWithoutAVerbatimQuote` | 契約只防格式與引文捏造，不保證法理正確；B0 法律盲評未完成 |
| 金鑰與稽核洩漏 | API key、姓名、原文寫入稽核或 DB | `EgressAuditSummary` 只帶雜湊／範圍／限制；金鑰經 `IAiKeyProvider`（DPAPI）載入，不進 payload／稽核 | `SecurityNegativeCaseTests.AuditSummaryAndDatabaseCarryNoKeyOrRawText`（稽核與 DB 無金鑰、無姓名、無原文；稽核無注入字串） | 備份、崩潰傾印、Windows 事件日誌與公司端保存政策未驗 |
| 法源遭竄改或版本誤配 | 目錄文字、雜湊、URL pcode、條號搬移 | `CatalogIntegrity` 驗 schema／id／kind／URL／pcode／text SHA-256；`ProvenanceIntegrity` 驗目錄檔雜湊；`LawHistory` 驗來源身分、版本排序與最新文字差異 | `CatalogIntegrityTests`、`ProvenanceIntegrityTests`、`LawHistoryTests`、`PoliceCatalogCrossCheckTests`（警權引註逐字回指公開目錄） | 官方端點未 live 實測；施行日與事件日適用性維持 `NOT_VERIFIED` |
| 單一權威被複製 | 產品內另存法源 JSON、UI／Storage 自建第二套解析 | `PublicSourceCatalog` 載入僅經 provider MCP catalog（ADR-0013）或測試 fixture，產品內無第二份法源目錄；Architecture 測試禁止非 `Legal.Sources` 命名空間碰 SQLite／HttpClient | `ArchitectureTests.NonSourcesLegalNamespacesStayPureOfDatabaseAndNetwork`、`LegalSkillContractFlowTests.OnlyOnePublicSourceCatalogTreeExistsInsideTheProduct` | 部署時若把目錄複製到安裝包，需另行檢查；可攜性驗證未完成 |
| WebView2 命令偽造 | `postMessage` 假命令、重播、超大 JSON、路徑穿越 | `WebMessageTrustBoundary` 固定 origin／版本／requestId／欄位白名單，拒絕後無副作用 | `AnswerCommandUiPathTests`、既有 trust boundary 測試 | 真實 Windows WebView2 與剪貼簿行為未實機驗收 |

### 12.2 負例觀測原則

- 每個外傳負例都必須同時斷言 **Provider／HTTP 呼叫次數為 0**，不能只斷言例外訊息；目前 `EgressTicketTests` 與 `SecurityNegativeCaseTests` 以此為門檻。
- 證據只保存去敏摘要、雜湊、退出碼與測試名稱；不得保存完整 prompt、原文、API key 或映射表。
- 測試資料一律為虛構內容；`syntheticOnly` 不得被當成資料分類器，真實案件仍走 `EgressStance.Real` 與 `BLOCK` 預設。

### 12.3 尚未完成、需人工或外部環境

| 項目 | 狀態 | 原因 |
| --- | --- | --- |
| GATE-02 授權 Provider 合成資料探針 | `BLOCKED_AUTHORIZATION`（GAP-013） | 缺 Provider 授權、金鑰與額度；不得以 mock 冒充實測 |
| 獨立安全／法律審查與簽認 | `BLOCKED_HUMAN_REVIEW`（GAP-016） | 需非實作者依證據重跑並簽認 |
| 真實 Windows WebView2／DPAPI／備份還原 E2E | `NOT_RUN`（GATE-10） | 需乾淨 Windows 環境與目標機關設定 |
| 可攜性與零安裝驗證 | `NOT_RUN`（GATE-11） | 需乾淨機器與安裝權限 |
| 第三方去識別化整合（`PRIV-015`～`017`） | `NOT_IMPLEMENTED` | 目前只有參與者姓名假名化；自由文字間接識別未驗 |
| 法規施行日與事件日適用性 | `NOT_VERIFIED` | 快照只證明文字一致，未證明當日有效版本 |

結論：本節的負例證明特定失敗模式在**目前 commit 的合成資料測試**中 fail closed；不宣稱產品已可處理真實案件，也不宣稱安全或法律審查完成。

