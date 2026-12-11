# INTEGRATION_DIAGNOSIS.md — 整合介面診斷

> **後續註記（2026-12-11，ADR-0013 Phase 1–3）**：本文「不呼叫 Python legal-skill」結論已改版——主程式現經 MCP adapter 調用 `legal-skills/` provider（catalog 載入與來源驗證），內嵌 `legal-skill/` 目錄已刪除。本文其餘診斷保留為歷史紀錄。

**診斷對象**：主程式 `judicial3-product/` 與法律 Skill / AI Provider 之間的資料流  
**追蹤路徑**：使用者輸入 → 主程式 (WebView2 app.js → Program.Receive) → 資料驗證 → 法律 Skill (C# Judicial3.Legal / OffenseCatalog) → AI 或本地分析 (AiGateway → PrivacyGateway → IAiClient) → 結果驗證 (AnalysisContract.Parse + QuoteLocator) → 主程式 → UI → 文件輸出  
**整體狀態**：`NOT_VERIFIED` / `BLOCKED` — 整合管線程式碼層完整，但「法律 Skill」為 C# 獨立 port (不呼叫 Python legal-skill)、AI 出站受 API Key 與兩步確認阻礙、GATE-10/11/12 未執行

## 1. 整合架構與實際呼叫對象

| 層 | 實際組件 | 備註 |
|---|---|---|
| UI | `src/Judicial3.Desktop/ui/app.js` + `index.html` (WebView2) | `call(command, parameters)` via `window.chrome.webview.postMessage` |
| 主程式命令層 | `src/Judicial3.Desktop/Program.cs` (`Workbench.Receive`) | `switch(request.Action)` 分派 40+ 命令 |
| 應用層 | `src/Judicial3.Application/CaseApplication.cs` | `ICaseStore` 契約，`SourceStore` 實作 (SQLite) |
| 組裝根 | `src/Judicial3.Composition/CaseHost.cs` | `OpenOrCreate`、`BuildAiGateway`、`EgressApprovalBaseline` |
| 法律 Skill (C# port) | `src/Judicial3.Legal/` (`OffenseCatalog`, `FraudDebtCatalog`, `HarassmentCatalog`, `EvidenceCatalog`, `CivilRemedyCatalog`, `QuestionPlanner`, `FraudDebtAnalyzer`, `EvidenceInvalidation`) | **不呼叫 Python legal-skill**；MIGRATION.json P0–P4 部分遷移中 |
| 隱私與出站 | `src/Judicial3.Ai/` (`AiGateway`, `PrivacyGateway`, `AnalysisRuleSet`, `QuestionPrompt`, `AiContracts.AnalysisContract`, `GeminiClient`, `NvidiaClient`, `LightVelaClient`) | `syntheticOnly` 集中控制立場；兩步預覽+確認 |
| AI Provider 適配器 | `GeminiClient` (generativelanguage.googleapis.com)、`NvidiaClient` (integrate.api.nvidia.com)、`LightVelaClient` | 硬編碼 AllowedHosts；需 API Key |

**關鍵發現**：主程式 **不呼叫 Python legal-skill**。法律分析完全由 C# `Judicial3.Legal` 目錄與 AI Provider 共同完成；Python `legal-skill/` 僅作唯讀對照知識庫，與 C# 端無實時同步。MIGRATION.json 記載的遷移狀態：P0 IN_PROGRESS、P1 IN_PROGRESS、P2 IN_PROGRESS、P3 PENDING、P4 PENDING。

## 2. 主程式實際呼叫哪一個 Skill / 版本是否正確

- 呼叫對象：**C# `Judicial3.Legal`**，非 Python `legal-skill/`。
- 版本綁定：C# 端 **無版本戳記** 與 Python 知識庫 (`PROVENANCE.json` snapshot_date 2026-11-30) 綁定；`LegalSkillLayout.Resolve` 透過環境變數 `JUDICIAL3_LEGAL_SKILL_ROOT` 或從應用目錄向上尋找 `legal-skill` 資料夾，僅用於 `PublicKnowledgeRoot`/`PrivateKnowledgeRoot` (來源清單與私有描述)，**不參與分析運算**。`OffenseCatalog` 內建於組件，與 knowledge/public/*.json 分離。
- 結論：C# 與 Python 知識庫可能脫節；MIGRATION.json parity 測試僅靜態對照，無運行時版本一致性檢查。狀態：`NOT_VERIFIED`。

## 3. 輸入欄位完整性與欄位截斷/遺漏

| 檢查點 | 發現 |
|---|---|
| 案件基本資料 | `case.create`/`case.rename`：`ReadText` 強制非空且 ≤200 字；`SetCaseField` 僅允許 accept_date/offense/handler/archived/photos 五欄，無法編輯其他欄位 |
| 案情來源 | `AppendSource(id, expectedRevision, content, now)`：content 無長度限制檢查 (由 store 層處理)；`expectedRevision` 樂觀鎖，衝突時由 store 拒絕 |
| 關係人 | `AddParticipant(name, role, aliases)`：aliases 可為空陣列；無強制唯一名稱檢查 |
| 事實 | `AddFact(text, confidence, kind, sources)`：sources 可為空陣列 (`'（無來源）'`)；事實可無來源 |
| AI 分析輸入 | `PrepareEgress` 使用 `ResolveLatestSource(id, revision).Text` 作為 `rawCaseText`；**未對輸入長度做截斷**，完整傳遞至 PrivacyGateway 假名化 |
| 出站預覽 | `payload.Text` (假名化後) 由 AI Provider 接收；`egressContent` 回傳 UI 供人工確認 |

**結論**：輸入欄位無截斷證據；AI 分析輸入為最新案情來源全文，遺漏風險在於「只有最新來源被送出」而非歷史版本 (由 revision 核對減輕)。

## 4. 關係人身分傳遞

- `PrepareEgress`：`participants = cases.ListParticipants(id)` → `ToHints(participants)` → `QuestionPrompt.Prepare` 產生假名化角色清單 (`[P-XXX]`)，`targets` 字典將 token 映射回真實 `ParticipantId`
- `SendPreparedEgress`：`EgressTicket` 綁 `ParticipantDigest(cases.ListParticipants(id))`；送出後 **二次比對** `ParticipantDigest(cases.ListParticipants(id)) != entry.ParticipantDigest`，不符則拋 `AiUnavailableException`「參與者已變更；結果未寫入，請重新預覽」
- `SaveAnalysisResult` / `SaveQuestionsResult`：元素與問句的 `SourceReference` 指向 `source.Id/revision/start/length`；問題目標 `ParticipantId` 經 `Guid.ParseExact(q.TargetId, "D")` 還原

**結論**：關係人身分傳遞正確，並有防竄改機制 (預覽後若參與者變更則拒送)。

## 5. 回傳資料結構一致性

`AnalysisContract.Validate` (票 02 契約) 強制：
- `requiresHumanReview` 必須 `true`
- `candidates` 陣列 1–4 項；每項 `offense` 非空、`status` ∈ {true,false,unknown}、`reasonsFor`/`reasonsAgainst` 字串
- `elements` 陣列 1–8 項；`element` 非空、`status` ∈ {Satisfied,NotSatisfied,Unknown,Disputed}、`inference` ∈ {ConfirmedFact,AiInference,SourceMissing}、`support`/`against` 非空字串、`basisQuotes` 陣列 0–3 項
- `evidenceGaps` 陣列 0–8 項；`category` ∈ {SubjectiveEvidence,ObjectiveTrace,ProcedureCheck}、`text` 非空
- `basisQuote` 必須是 `sanitizedText` 的 verbatim 子字串 (Ordinal)；`ConfirmedFact` 且非 `Unknown` 須 ≥1 quote；`SourceMissing` 不得携帶 quote
- `legalArticleKey` 若出現必須 `法規#條號` 格式；格式合法但 manifest 無此條文者由呼叫端標未核驗，不在契約層拒收

`GeminiClient`/`NvidiaClient` 在 provider 呼叫前後執行 `AnalysisContract.Validate(draft, payload.Text)`；不符即 `AiResponseInvalidException`，**不寫半批**。

**結論**：回傳結構經雙重驗證 (gateway 送出前 + 呼叫端解析前)，結構一致性高。

## 6. 法源及證據引用保留

| 項目 | 機制 | 發現 |
|---|---|---|
| 引文逐字定位 | `QuoteLocator.Locate(source.Text, quote)` | 失敗則 `AiResponseInvalidException` 整批拒收 (不寫半批) |
| 法條解析 | `LegalSourceCatalog.Resolve(element.LegalArticleKey)` | 回傳 `LegalArticleSnapshot` (ArticleKey、LawVersionId)；manifest 無此條文者 `IsVerified=false` → `LegalVerificationStatus.LegalSourceUnverified` |
| 法源摘要 | `LegalSourceCatalog.ComputeDigest(citedSnapshots.Values)` | 寫入 `ai_operation`；無已核驗條文時寫空集合 SHA-256，不以 null 冒充 |
| 問句 basisQuote 定位 | `QuestionReferencePolicy.LocateQuotes` | 任一失敗即問句批次中止 + 稽核 Discarded |
| 法源 manifest | `AppContext.BaseDirectory/evaluation/legal-sources/manifest.json` | schemaVersion 1.0，generatedAtUTC 2026-11-10，**laws: 2，snapshots: 16**；絕大多數條號將標 `LEGAL_SOURCE_UNVERIFIED` |

**結論**：引用與法源引用完整保留至資料庫；但 manifest 內容極少，絕大多數法條無法核驗，UI 明確顯示「法源與適用版本待人工核對」。

## 7. 事實修改後舊結果失效

- `EvidenceInvalidation.Assess(draft, plan, changes)`：證據 Added/Withdrawn/Modified 時，找出受影響 element → 關聯的 question/candidate，產生 `EvidenceStaleness` (RequiresRecompute、AffectedElementIds、AffectedQuestionIds、AffectedCandidateIds、Reasons)
- `AnalysisRunView.isStale`：UI 顯示 `STALE｜來源已變更`；舊 run **保留不覆寫**
- `CaseApplication.AddAnalysisRun`：每次寫新 run，不刪舊；`legalSourceDigest` 記錄本次快照

**結論**：舊結果不自動重算，但標記 stale 並保留歷史；呼叫端需重新執行分析。

## 8. AI 錯誤 / 逾時處理

| 情況 | 處理方式 | 狀態 |
|---|---|---|
| 缺 API Key | `AiGateway.EnsureApiKey` 拋 `AiUnavailableException("尚未設定 API Key…")` | `BLOCKED` (缺 Key 則無法送出) |
| HTTP 失敗 / 逾時 | `GeminiClient`/`NvidiaClient` catch `HttpRequestException`/`TaskCanceledException` → `AiUnavailableException` | 回傳可理解訊息，**無 retry** |
| 回應無內容 / 格式錯誤 | `AiResponseInvalidException` | 回傳可理解訊息，**無 fallback** |
| 政策不允許出站 | `privacy.EvaluatePolicy` 非 AllowSynthetic/AllowApproved → `AiUnavailableException` | fail closed |
| 票據不符 (立場/案件/用途/供應商/模型/雜湊) | `RequireTicket` 逐一比對，不符即拋 | 不送出 |
| 參與者已變更 | 送出後二次比對 `ParticipantDigest` | 拋 `AiUnavailableException`，結果未寫入 |
| AI 回傳無效 JSON | `AnalysisContract.Validate` | 整批拒收，不寫半批 |

**結論**：錯誤處理完整但 **無 retry、無降級、無快取**；AI 不可用時系統拒絕服務 (fail closed)。

## 9. Mock / Fallback / 快取掩蓋錯誤檢查

- `PrepareAiConnection` / `TestAiConnectionAsync`：`syntheticOnly: true` + 硬編碼 JSON (`{"requiresHumanReview":true,"candidates":[{"offense":"test",…}],"evidenceGaps":[]}`)，**僅供連線測試 / 管線驗證**
- 實際 `ai.send` / `ai.prepare` (kind=analysis/questions)：`syntheticOnly: false`，走真實 provider，**無 mock 掩蓋**
- 無快取層：`PreparedEgress` 僅 RAM 暫存 (egressPreviews)，不落盤；每次外傳需重新預覽
- 結論：**無 Mock/Fallback/快取掩蓋真實錯誤**；但 `opencode.json` 明文 API Key (未輪替) 是安全風險，非功能掩蓋。

## 10. 資料超出授權範圍傳送檢查

| 檢查 | 發現 |
|---|---|
| 出站允許主機 | `outboundPolicy.allowlistHosts`: ai.google.dev, aistudio.google.com, law.moj.gov.tw；`GeminiClient.AllowedHosts` 硬編碼 generativelanguage.googleapis.com；`NvidiaClient.AllowedHosts` 硬編碼 integrate.api.nvidia.com |
| payload 政策 | `payloadPolicy`: 僅送出公開法源識別字 (法規名稱、條號、文件 URL)；**不送出案件內容** |
| 案件內容外洩檢查 | `caseDataLeakCheck.violations: []`；`checkedFragments: 203`；`checkedRequestIds` 含 20 個法規檢索請求 ID |
| 假名化 | `PrivacyGateway.PrepareEgress` 對 `rawCaseText` 與 participants 做假名化；`EgressAuditSummary` 僅存雜湊，不存載荷文字 |
| 明文 Key 風險 | `opencode.json` 含明文 API Key，使用者 2026-11-28 決定暫不輪替；AI Key 在 Desktop 中由 `InMemoryAiKeyProvider` (RAM) / `DpapiSecretStore` (DPAPI) 儲存，不寫 SQLite |

**結論**：結構上不會將案件內容送出允許主機外；但 `opencode.json` 明文 Key 未處理，且 `syntheticOnly: true` 僅供測試，**不構成真實案件放行依據**。

## 11. 整合缺陷摘要 (完整列表見 docs/audit/root-diagnosis/DEFECT_REGISTER.md)

1. **不呼叫 Python legal-skill**：C# `Judicial3.Legal` 獨立 port，與 knowledge/public 脫節，無運行時版本一致性檢查
2. **法源 manifest 極度不足**：2 法規 / 16 快照，絕大多數條號無法核驗
3. **API Key 缺失與明文風險**：`EnsureApiKey` 缺 Key 則無法送出；`opencode.json` 明文 Key 未輪替
4. **無 retry/降級/快取**：AI 不可用時系統拒絕服務
5. **G5 核心爭點模組完全不存在**：無型別、無表、無契約、無 UI；第 4 階段缺失，與主程式整合斷裂
6. **GATE-10/11/12 未執行 (NOT_RUN)**：乾淨 Windows 環境 E2E、獨立驗證、桌面實機缺
