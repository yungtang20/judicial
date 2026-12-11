# LEGAL_SKILL_DIAGNOSIS.md — 法律 Skill 獨立診斷

> **後續註記（2026-12-11，ADR-0013）**：`legal-skill/` 已遷移至 `legal-skills/` provider 並經 MCP 供主程式調用，C# port 路線廢止；本文保留為診斷當時快照。

**診斷對象**：`legal-skill/` (Python research skill) 與 `Judicial3.Legal` (C# port)  
**診斷原則**：僅讀本機程式碼與知識庫；不以 Mock/Fixture/Stub 視為正式功能；法律結論固定 `WITHHELD`，等待法律審查  
**整體狀態**：`LEGAL_REVIEW_PENDING`，不得宣稱法律驗收通過

## 1. 法律 Skill 實際入口及呼叫方式

`legal-skill/` 目錄下 **無 Python CLI 入口、無 `.py` 執行檔、無 `main.py`**。內容僅包含：
- `SKILL.md`：技能行為準則與主程式整合規範
- `AGENT_TASKS.json`：LEGAL_SKILL_AGENT 任務清單 (LEGAL-000…LEGAL-004，其中 LEGAL-004 仍 PENDING)
- `MIGRATION.json`：Python → C# 遷移對照 (P0–P4，P0/P1/P2 IN_PROGRESS，P3/P4 PENDING)
- `knowledge/public/*.json`：公開法源快照 (10 個檔案，snapshot_date 2026-11-30)
- `knowledge/private/`：僅 `.gitignore` 與 `PRIVATE_SOURCE.json` (外部唯讀，經 `LST_PRIVATE_KNOWLEDGE` 環境變數)
- `references/*.md`：法源查證、警察程序、性騷擾、跟蹤騷擾、竊盜、民事請求權等參考

**結論**：法律 Skill **無法作為獨立程式直接呼叫執行**。其內容已透過 C# `Judicial3.Legal` 專案移植，主程式透過 `CaseHost.BuildAiGateway` + `AiGateway` 與 AI Provider 溝通，而非直接呼叫 Python skill。C# 與 Python 之間無實時同步機制，僅透過 MIGRATION.json 及 `CatalogIntegrity`/`ProvenanceIntegrity` 做靜態 parity 對照。

## 2. 法律資料來源、版本、有效日期及引用正確性

| 項目 | 發現 | 狀態 |
|---|---|---|
| 來源目錄 | `legal-skill/knowledge/public/`，10 個 JSON (civil、criminal、sexual_harassment、follow_harassment、fraud_debt、money_laundering、police_coverage_map、police_powers、police_procedure) | `PARTIAL` |
| PROVENANCE | `snapshot_date: 2026-11-30`；scope `PUBLIC_OFFICIAL_TEXTS_ONLY`；`source_root` 指向 `_refs/datasys` (凍結唯讀對照) | `VERIFIED` (結構完整) |
| 必要欄位補齊 (LEGAL-000) | 11 個 additive 欄位 (source_type、authority_level、issuing_authority、published_date、effective_date、valid_until、retrieved_at、verification_status、related_workflows、related_legal_elements、supersedes)，未知值標 NOT_VERIFIED | DONE (LEGAL-000) |
| 2 個 PENDING 法源補齊 (LEGAL-001) | `CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 仍 PENDING；GAP-001 OPEN | `OPEN` (阻礙 GATE-01/GATE-07) |
| 獨立重查 11 個 PROVIDED (LEGAL-002) | 兩輪 TEXT_MATCH，不一致降回 PENDING | DONE |
| 行為時適用性 (`event_date_applicability`) | **全部 `NOT_VERIFIED`** (GAP-018)；不得對特定行為日宣稱版本適用 | `BLOCKED` (需具資格人員完成行為時法審查) |
| 內部規範與制式文件 | 標 `UNKNOWN`，不得以推測補足 (LEGAL-003) | DONE |
| 私有快取使用紀錄 | LEGAL-004 PENDING；私有目錄僅 .gitignore 與 PRIVATE_SOURCE.json，無外送紀錄 | `PENDING` |

引用正確性：`CatalogIntegrity` 驗證 identity/kind/URL host/pcode/text_sha256 互相一致；`ProvenanceIntegrity` 驗證每目錄 SHA256、來源計數、涵蓋圖 SHA256 與統計。2026-11-28 實跑：5 個目錄、66 列、62 個唯一 ID、RESULT PASS。

**缺陷**：所有來源的 `event_date_applicability` 均為 NOT_VERIFIED，無法確認特定行為日適用的法條版本，影響 GATE-03 舊法案例。

## 3. 候選罪名辨識

`OffenseCatalog` 組合來源 (Judicial3.Legal.Analysis.OffenseCatalog)：
- `FraudDebtCatalog.All`：詐欺 (刑法 §339) 與民事債務遲延 (民法 §229/230/231)
- `HarassmentCatalog.All`：性騷擾 (性騷擾防治法 §2/§25)、跟蹤騷擾 (跟蹤騷擾防制法 §3/§4/§12/§13)、刑法 §224 強制猥褻
- `EvidenceCatalog.All`：證據能力、證明力、自白任意性、自白補強、傳聞、被告有利證明、當事人調查範圍 (刑訴 §154/155/156/159/161-1/161-2)
- `CivilRemedyCatalog.All`：侵權行為、人格法益侵害 (民法 §184/185/195/216/217)

**未涵蓋**：竊盜 (刑法 §320)、侵占遺失物 (刑法 §337)、毒品 (毒品危害防制條例)、搜索扣押 (刑事訴訟法搜索扣押編)、傷害 (刑法 §277)、妨害名譽 (刑法 §310)、管轄爭議。

**結論**：候選罪名辨識僅限詐欺與相關民事、性騷擾／跟蹤；**無法處理竊盜與侵占遺失物的區別、毒品案件、傷害、妨害名譽、搜索扣押、管轄爭議**。Phase D 案件 2、4、5、6、7、8 無法執行。

## 4. 犯罪構成要件分析

各元素透過 `LegalElementDefinition` 定義 (Id、Name、Description、Statute、SourceIds、Requirement、QuestionHint)。範例：詐欺拆為詐術行為、被害人錯誤、處分財產、財產損害、不法所有意圖、因果鏈、已著手而未遂；性騷擾拆為性騷擾意圖、實際接觸已完成、法定隱私部位接觸、乘人不及抗拒、權勢或機會、第25條告訴程序。

`AnalysisContract.Validate` 強制：
- `status` 僅 `Satisfied/NotSatisfied/Unknown/Disputed`，且「沒提供」不得當作「確定沒有」，輸入沉默一律 `Unknown`
- `ConfirmedFact` 且非 `Unknown` 要件須附 ≥1 條 verbatim basisQuote；`SourceMissing` 不得附 quotes
- `legalArticleKey` 必須 `法規#條號` 格式，否則整批拒收；格式合法但 manifest 無此條文者由呼叫端標未核驗

**結構完整，但「分析」本身需 AI 送出後由 `SaveAnalysisResult` 解析；C# 端不自行推論。** `FraudDebtAnalyzer` 是針對 caller-supplied synthetic facts 的 deterministic 研究工具，每 element 保持 `NOT_DETERMINED`，legal conclusion 固定 `WITHHED`，缺欠回報為 evidence gap 而非填補。

**狀態**：`PARTIAL` (型別與契約完整，實際分析依賴 AI 且須人工核對)。

## 5. 事實與構成要件的對應

- `CaseApplication.AddFact` 保留 FactConfidence 與 SourceReference (source id, revision, start, length)
- `AnalysisRunRecord` 紀錄 `elements` (含 ArticleKey、LawVersionId、VerificationStatus) 與 `gaps`
- `EvidenceRelation` 將 evidence 連結到 element，方向 (支持/反對) 由 caller 指定，**不自動變為 satisfied**
- `EvidenceInvalidation.Assess`：證據加入/撤銷/修改時標記受影響 element/question/candidate 為 stale，舊 run 保留，不自動重算

**狀態**：`PARTIAL` (結構可追溯，但要件是否滿足須人工或 AI 分析後決定，系統不自動下結論)。

## 6. 有利及不利證據分析

- `CandidateElement` 包含 `support` 與 `against` 各一句；`FraudDebtDraft.EvidenceRelations` 紀錄 Direction (支持/反對)
- `QuestionPlanner.Purpose` 依 support/opposite 決定：兩者皆有 → 「矛盾」，僅 support → 「反證」，否則 → 「釐清事實」
- `EvidenceCatalog.EVIDENCE_DEFENDANT_METHOD`：被告有利證明方法應獨立保存，不能只記不利證據

**狀態**：`PARTIAL` (資料結構支援，但實際判斷依 AI/人工填入，系統不自動辨識)。

## 7. 證據不足與矛盾辨識

- `evidenceGaps` 三分類：`SubjectiveEvidence`、`ObjectiveTrace`、`ProcedureCheck`；最多 8 條；text 必須具體到「查什麼、怎麼查」
- `AnalysisStaleness`：事實/證據變更後舊分析標 STALE，UI 顯示 `isStale`
- `FraudDebtAnalyzer`：missing support 報告為 evidence gap，不填補

**狀態**：`PARTIAL` (缺口與 stale 機制可用，但矛盾偵測依賴 AI 輸出與人工審查，無自動矛盾偵測器)。

## 8. 被害人、涉嫌人、證人智慧問句

- `QuestionPrompt.Prepare(privacy, participants, focuses)`：為每位參與者產生 2–4 題中立問句草稿；被害人釐清經歷／資訊來源／行為與損害，**不得誘導指認特定人**；涉嫌人中立查證行程與解釋，**不預設犯罪成立，保留反向可能**；證人區分親眼看見／聽到／推測；Other 僅限事實與證據調查方向，**不得生成對特定人之嫌疑問句**
- `basisQuotes` 必須是輸入文字的連續逐字片段，每題 1–3 個，全部問句合計最多 12 題
- 問句不得含未經證實的前提、暗示或誘導語句；無涉嫌人身分時不產生嫌疑問句

**狀態**：`PARTIAL` (問句生成契約完整，但實際送出需 AI Provider 與 Key，且每份草稿須人工審查；`FOLLOWUP-REVIEW-001` BLOCKED 於法律審查者)。

## 9. 動態追問及停止條件

- `FollowUpApplication`：`StartFollowUp` (caseId, targetId, runId, maxFollowUpRounds, maxQuestionsPerRound, now)、`AnswerFollowUp` (questionId, answerText, now)、`ReviewFollowUp` (accept/modify/reject/end)、`EndFollowUp`
- `AnswerFollowUp` 可回 `action: "Stop"` (附 reason)，即停止追問並記錄
- `FollowUpSessionView` 紀錄 followUpRound、humanEnded、rightsExercised、maxFollowUpRounds、maxQuestionsPerRound
- UI 顯示「第 N 輪｜進行中／已由人工結束／因行使權利停止｜上限 M 輪／每輪 N 題」

**狀態**：`PARTIAL` (機制完整，但追問適切性法律審查 `FOLLOWUP-REVIEW-001` BLOCKED 於法律審查者)。

## 10. 權利告知及程序合法性檢查

- `ProcedureReview.Review(state)`：`GAP-030` 唯讀程序檢查／警權篩檢；回傳 `RESEARCH_ONLY`、`legal_assessment=HUMAN_REVIEW_REQUIRED`、`product_field_use=NOT_PERMITTED`；**不落庫、不外傳、不產生個案法律結論**
- `PolicePowersScreen.Review(payload)`：依《警察職權行使法》第 6、7、29 條逐項核對事由、措施、三小時／強制力／通知限制與異議；要求 `published_version` 與 `checks`，版本未提供時 fail closed
- `SKILL.md` §5：遇可能行使權利或身分不明即暫停且交人工，不當不利證據、不自行重啟

**狀態**：`RESEARCH_ONLY` (可執行篩檢，但結果固定 `HUMAN_REVIEW_REQUIRED`，不構成程序合法性認定)。

## 11. 案件管轄判斷

**未實作。** 條陳模板 (BUILTIN_TEMPLATES) 僅有「本案管轄：」佔位符，無管轄判斷邏輯、無法院/檢察署管轄規則、無移送管轄流程。

**狀態**：`NOT_IMPLEMENTED`。

## 12. 法律分析的可追溯性與可驗證性

- `QuoteLocator.Locate(source.Text, quote)`：逐字定位，失敗則整批拒收 (不寫半批)
- `LegalSourceCatalog.Resolve(element.LegalArticleKey)`：回傳 `LegalArticleSnapshot` (ArticleKey、LawVersionId)
- `LegalSourceCatalog.ComputeDigest(citedSnapshots.Values)`：產生 `legalSourceDigest` 寫入 ai_operation 稽核
- `ProvenanceIntegrity`：驗證 SHA-256、來源計數、統計；`CatalogIntegrity`：驗證 pcode/host/text_hash
- `SaveAnalysisResult`：每引文定位失敗即 `AiResponseInvalidException` 整批拒收；`legalSourceDigest` 無已核驗條文時寫空集合 SHA-256，不以 null 冒充

**狀態**：`PARTIAL` (追溯機制完善，但 manifest 僅 2 法規／16 快照，絕大多數條號將標 `LEGAL_SOURCE_UNVERIFIED`；無法自行驗證未收錄法條)。

## 13. AI 無法使用時的降級行為

`AiGateway.EnsureApiKey`：缺 API Key 即拋 `AiUnavailableException`；`AiGateway.SendAsync`：政策不允許出站或票據不符即拋 `AiUnavailableException`；`GeminiClient`/`NvidiaClient`：HTTP 非成功或回應無內容即拋 `AiUnavailableException`/`AiResponseInvalidException`；**無 retry、無 fallback、無快取、無離線分析**。連線測試 (`PrepareAiConnection`) 用 `syntheticOnly: true` + 硬編碼 JSON，僅供驗證管線，**不構成降級功能**。

**狀態**：`FAIL_CLOSED` (AI 不可用時系統拒絕服務，不假裝可用)。

## 14. 必須標示的法律風險項目 (不得自行宣稱通過)

| 風險 | 說明 | 位置 |
|---|---|---|
| 虛構法條 | C# 目錄中的條號 (C0000001:339 等) 為 pcode 格式研究用識別碼，非真實法條號碼；需與官方 pcode 對照 | `FraudDebtCatalog.FraudStatute = "C0000001:339"` |
| 法律來源過期 | `event_date_applicability` 全部 NOT_VERIFIED；無法確認行為時法條版本 | `GAP-018`, `LawSourcesContract.EventDateApplicability` |
| 預設犯罪成立 | 系統明確禁止；status 輸入沉默一律 Unknown，不得由行為外觀推定 | `AnalysisRuleSet` 規則 6–8 |
| 忽略有利於涉嫌人的事證 | `EvidenceCatalog.EVIDENCE_DEFENDANT_METHOD` 要求獨立保存有利證明方法 | `EvidenceCatalog.cs` |
| 誘導性問句 | `QuestionPrompt` 明確禁止誘導、不得預設犯罪成立 | `QuestionPrompt.cs` |
| 問句與構成要件無關 | `QuestionFocus` 與 `ElementId` 綁定；`QuestionPlanner` 依 element 產生問句 | `QuestionPlanner.cs` |
| 重複追問或無限循環 | `FollowUpApplication` 有 maxFollowUpRounds/maxQuestionsPerRound 上限，`AnswerFollowUp` 可 Stop | `FollowUpApplication` |
| 將未知事實視為已確認 | `AnalysisContract` 規則 6：輸入未直接載明主觀要件一律 Unknown | `AnalysisRuleSet.cs` 規則 6–8 |

**法源查證應與原始法條、裁判、行政規則及已核定黃金案例比對；黃金案例 v0.2 核定狀態衝突 (GAP-023) 待核實。**
