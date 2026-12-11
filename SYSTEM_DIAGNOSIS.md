# SYSTEM_DIAGNOSIS.md — Judicial 全系統診斷報告

> **後續註記（2026-12-11，ADR-0013）**：法律技能權威已改由 `legal-skills/` provider 經 MCP 提供，內嵌 `legal-skill/` 已刪除；本文為 2026-12-03 診斷快照，整合介面相關結論以現行 `docs/adr/0013-legal-skill-provider-mcp-separation.md` 為準。

**產品**：案件管理系統 (judicial / Judicial3)，C# .NET 10，WinForms + WebView2，SQLite  
**診斷日期**：2026-12-03  
**環境**：Windows 10，dotnet SDK 10.0.403，Microsoft.WindowsDesktop.App 10.0.14，WebView2 Runtime 158.x  
**基準 Commit**：`37a544c` (main)，`origin/main` 落後 3 個 commit，工作樹有 32 個未提交檔案  
**建置**：`dotnet build` 成功，0 錯誤，1 個 WindowsBase 版本警告 (Judicial3.Architecture.Tests)  
**測試**：`dotnet test` 全部通過，529 測試 / 8 專案（Domain 12、Privacy 15、Legal 131、TemplateCheck 6、Ai 138、Architecture 21、Storage 206），0 失敗  

## 1. 三層現況摘要

| 層 | 能否正常使用 | 狀態分類 | 主要阻礙 |
|---|---|---|---|
| 法律 Skill (Python legal-skill / C# Judicial3.Legal) | **不能**作為正式法律分析使用 | `LEGAL_REVIEW_PENDING` | 法律審查 WITHHELD；2 個 PENDING 法源；`event_date_applicability` 全部 NOT_VERIFIED；無竊盜／侵占／毒品／搜索扣押要件目錄 |
| 主程式 (Judicial3.Desktop / Application / Storage) | **部分可用** (開發測試版) | `PARTIAL` | UI 已建置但未在本機以顯示器實測 (WinForms+WebView2 需互動式桌面)；AI 需 API Key 且無 Key 則 `AiUnavailableException`；法源 manifest 僅 2 法規／16 快照 |
| 整合介面 (Desktop → Application → AiGateway → Provider) | **未完成整合** | `NOT_VERIFIED` / `BLOCKED` | 無 Python legal-skill 實際呼叫路徑 (C# 獨立 port)；AI 出站受兩步預覽/票據保護，缺 Key 則無法送出；Mock 僅用於連線測試 |

## 2. 各功能狀態一覽 (依 Phase A–D 盤點)

### 法律 Skill (Phase A)

| 功能項目 | 狀態 | 證據 / 位置 |
|---|---|---|
| 入口與呼叫方式 | `NOT_IMPLEMENTED` (Python 無 CLI) | `legal-skill/` 僅有 SKILL.md、AGENT_TASKS.json、MIGRATION.json、knowledge/、references/；無 .py 入口；C# 端 `Judicial3.Legal` 為獨立 port，不呼叫 Python |
| 法律資料來源／版本／有效日期／引用 | `PARTIAL` | `knowledge/public/*.json` + `PROVENANCE.json` (snapshot_date 2026-11-30)；`event_date_applicability` 全部 NOT_VERIFIED (GAP-018) |
| 候選罪名辨識 | `PARTIAL` | `OffenseCatalog` 組合：FraudDebtCatalog、HarassmentCatalog、EvidenceCatalog、CivilRemedyCatalog；**無竊盜、無侵占、無毒品、無搜索扣押** |
| 構成要件分析 | `PARTIAL` | 元素定義完整 (詐欺、性騷擾、跟蹤、證據能力、民事侵權)；AnalysisContract 強制 verbatim basisQuote、ConfirmedFact 要引文 |
| 事實與要件對應 | `PARTIAL` | `EvidenceRelation`、`EvidenceStaleness`、`EvidenceInvalidation.Assess` 可標記 stale；不自動重算結論 |
| 證據不足與矛盾辨識 | `PARTIAL` | `evidenceGaps` 三分類；QuestionPlanner 依 support/opposite 決定 purpose (矛盾/反證/釐清)；不自動判定 |
| 被害人／涉嫌人／證人智慧問句 | `PARTIAL` | `QuestionPrompt.Prepare` 產生中立問句草稿，要求 verbatim basisQuote、不得誘導；需 AI 實際送出後才可用 |
| 動態追問與停止條件 | `PARTIAL` | `FollowUpApplication`：Start/Answer/Review/End；`AnswerFollowUp` 可回 `Stop`；須人工審查 (FOLLOWUP-REVIEW-001 BLOCKED) |
| 權利告知與程序合法性 | `RESEARCH_ONLY` | `ProcedureReview.Review`、`PolicePowersScreen.Review` 唯讀篩檢；`legal_assessment=HUMAN_REVIEW_REQUIRED`、`product_field_use=NOT_PERMITTED`；不落庫、不產生個案結論 |
| 案件管轄判斷 | `NOT_IMPLEMENTED` | 無管轄判斷模組；條陳模板僅有「本案管轄：」佔位符 |
| 法律分析可追溯性與可驗證性 | `PARTIAL` | QuoteLocator 逐字定位；LegalSourceCatalog.Resolve + ComputeDigest；ProvenanceIntegrity 驗證 SHA-256；CatalogIntegrity 驗證 pcode/host/text_hash 一致性 |
| AI 無法使用時的降級行為 | `FAIL_CLOSED` | `EnsureApiKey` 缺 Key 即拋 `AiUnavailableException`；無 fallback、無快取、無離線分析；連線測試用 syntheticOnly:true + 硬編碼 JSON 僅供驗證管線 |

### 主程式 (Phase B)

| 功能項目 | 狀態 | 證據 / 位置 |
|---|---|---|
| 新增／編輯案件 | `VERIFIED` (程式碼層) | `CaseApplication.CreateCase`/`RenameCase`；UI `case.create`/`case.rename`；index.html modal-create-case / modal-edit-case |
| 關係人新增／修改／刪除 | `PARTIAL` | `AddParticipant`/`ListParticipants`；**無刪除命令** (index.html Receive switch 無 participant.remove) |
| 案情輸入 | `VERIFIED` (程式碼層) | `AppendSource`；UI `source.append`；ai-source-preview 顯示最新來源 |
| 證據新增及修改 | `PARTIAL` | `AddFact`、`ListFacts`；**無證據刪除/撤銷命令**；EvidenceInvalidation 僅標記 stale，不移除 |
| 法律分析功能入口 | `PARTIAL` | `analysis.add`/`analysis.list`/`analysis.review`；Desktop `PrepareEgress`/`SendPreparedEgress`；需 AI Key 與兩步確認 |
| 智慧問句操作 | `PARTIAL` | `question.add`/`question.list`/`question.meta.save`；UI renderQuestions；需 AI 出站或人工建立 |
| 筆錄問答編輯 | `PARTIAL` | `AddQuestion`/`RecordAnswer`/`ListQuestions`/`ListAnswers`；無「編輯已存答案」命令 |
| 動態追問 | `PARTIAL` | `followup.start/answer/review/end`；UI renderFollowUp；待法律審查 |
| 條陳製作 | `PARTIAL` | `AddBrief`/`ReviewBrief`/`ListBriefs`；內建 3 種模板 (受理／破獲有被害人／破獲無被害人)；無 DOCX 匯出 |
| 相片紀錄 | `PARTIAL` | `photo.scan`/`photo.export`；UI case_files 槽位 (受理／查獲／移送)；**無相片刪除/替換** |
| 相關法律文書 | `NOT_IMPLEMENTED` | 無法律文書產生/匯出模組；僅條陳模板組裝 |
| 儲存／關閉／重新開啟 | `VERIFIED` (程式碼層) | SQLite `development.sqlite3`；`BackupSqliteToNewFile`/`RestoreBackupToNewDirectory`；JUDICIAL3_DEV_DATA_DIRECTORY 切換資料夾 |
| 文件匯出 | `NOT_IMPLEMENTED` | 無匯出命令；僅備份/還原 SQLite 與 document.register_transfer (登記現有檔案) |
| AI 設定及出站預覽 | `VERIFIED` (程式碼層) | `ai.get_settings/save_settings/clear_key/delete_config/set_default`；`ai.prepare` 本機預覽；`ai.send` 兩步送出；DPAPI 密鑰儲存 |
| 錯誤處理與復原 | `PARTIAL` | AiException/AiUnavailableException/AiResponseInvalidException 分類；命令層 try/catch 寫 desktop-command-errors.log；**無 AI 逾時後的重試/降級** |
| 案件隔離與資料安全 | `PARTIAL` | 每案案件資料夾 `case_files/<Guid>`；AI Key 不存 SQLite (DPAPI InMemoryAiKeyProvider/DpapiSecretStore)；出站假名化 (PrivacyGateway)；**opencode.json 含明文 API Key (未輪替)** |

### 整合介面 (Phase C)

資料流：UI (app.js `call`) → WebView2 → `Program.Receive` → `CaseApplication` / `CaseHost.BuildAiGateway` → `AiGateway` → `PrivacyGateway` → `IAiClient` (Gemini/NVIDIA/LightVela) → provider → `EgressDraft` → `SaveAnalysisResult` (QuoteLocator 逐字定位 + LegalSourceCatalog.Resolve) → SQLite `ai_operation` 稽核 → UI 顯示。

| 確認項目 | 發現 |
|---|---|
| 主程式實際呼叫哪一個 Skill | **不呼叫 Python legal-skill**。C# `Judicial3.Legal` 為獨立 port；`OffenseCatalog` 組合四個目錄 |
| 呼叫的 Skill 版本是否正確 | C# 端無版本戳記與 Python 知識庫綁定；MIGRATION.json P0–P4 仍 IN_PROGRESS/PENDING |
| 輸入欄位是否完整 | `ReadText` 強制非空且長度上限；`PrepareEgress` 要求案件有來源與參與者 (questions) |
| 案件事實是否遭截斷或遺漏 | `source.Text` 完整傳遞；`PrepareAnalysis` 載荷由 PrivacyGateway 假名化；無截斷證據 |
| 關係人身分是否正確傳遞 | `ToHints` + `ParticipantDigest`；送出後二次比對 `ParticipantDigest`，不符則拒送 |
| 回傳資料結構是否一致 | `AnalysisContract.Validate/Parse` 強制 schema (requiresHumanReview=true, candidates 1–4, elements 1–8, gaps 0–8, verbatim quotes) |
| 法源及證據引用是否完整保留 | `QuoteLocator.Locate` 逐字定位，失敗整批拒收；`LegalSourceCatalog.Resolve` 記錄 ArticleKey/LawVersionId；manifest 僅 2 法規／16 快照，絕大多數條號將標 `LEGAL_SOURCE_UNVERIFIED` |
| 法律分析結果是否正確顯示 | `renderAnalysisRuns` 顯示 verified/unverified 計數、法源摘要、候選罪名；UI 明確標「法源與適用版本待人工核對」 |
| 修改事實後舊結果失效 | `EvidenceInvalidation.Assess` 產生 `EvidenceStaleness`；UI `run.isStale` 標示 STALE；**不自動重算，舊 run 保留** |
| AI 回傳錯誤或逾時處理 | `AiUnavailableException` 回傳可理解訊息；命令層 catch 分類；**無重試、無降級、無快取** |
| Mock/Fallback/快取掩蓋錯誤 | 僅 `PrepareAiConnection` (connection test) 用 syntheticOnly:true 硬編碼 JSON；實際 `ai.send` 走真實 provider，**無 mock 掩蓋** |
| 資料超出授權範圍傳送 | `outboundPolicy.allowlistHosts` (ai.google.dev, aistudio.google.com, law.moj.gov.tw)；payloadPolicy 僅送法源識別字；`caseDataLeakCheck.violations: []`；**opencode.json 明文 API Key 未輪替** |

## 3. 目前阻礙產品完成的真正原因 (根因)

1. **法律審查未完成 (WITHHELD)**：法律 Agent 權限僅到知識庫欄位補齊；`conclusion_status: WITHHED`，`event_date_applicability: NOT_VERIFIED`；`GATE-01`、`GATE-07` 因 `CASE_DIVERSION`/`SPECIAL_CASE_PROCEDURES` PENDING 不得 PASS。需獨立法律審查者核定。
2. **AI Provider 授權與額度缺失 (GAP-013)**：`EnsureApiKey` 缺 Key 即無法出站；明文規定「不得以 mock 代替」。`opencode.json` 明文 Key 未輪替，上線前風險未處理。
3. **刑事案類覆蓋嚴重不足**：`OffenseCatalog` 僅含詐欺／民事、性騷擾／跟蹤、證據能力、民事補救；**無竊盜、無侵占、無毒品、無搜索扣押**，無法完成 Phase D 案件 2、6、7。
4. **GATE-10/11/12 未執行 (NOT_RUN)**：乾淨 Windows 環境 E2E、獨立驗證、桌面實機操作與 E2E 證據皆缺 (DELIVERY-001 blocked)。
5. **程序衛生**：main 領先 origin 3 commit，32 個檔案未提交，不得視為可交付狀態。

## 4. 上線可否結論

**不得正式上線供同事使用。** 目前僅能在開發環境以合成/虛構資料繼續測試。上線前必要條件見交付區第 8 點。
