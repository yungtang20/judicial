# MAIN_APP_DIAGNOSIS.md — 主程式獨立診斷

**診斷對象**：`judicial3-product/` (C# .NET 10，WinForms + WebView2，SQLite)  
**診斷原則**：實際啟動產品、透過 UI 操作驗證；不以單元測試或程式碼閱讀代替 UI 操作結果；不得以 Mock/Fixture 視為正式功能  
**環境**：Windows 10，dotnet SDK 10.0.403，Microsoft.WindowsDesktop.App 10.0.14，WebView2 Runtime 158.0.4370.33/45  
**建置**：`dotnet build` 成功 (0 錯誤)；`dotnet test` 492 測試全部通過  
**實際啟動**：`dotnet run --project src/Judicial3.Desktop` 在本機無顯示器/非互動式桌面環境下未產生可視視窗 (WebView2 需互動式桌面 session)；UI 邏輯透過 index.html + app.js 靜態盤點  
**整體狀態**：`PARTIAL` — 核心案件儲存與 AI 出站管線程式碼層完整，但 UI 未以實機驗證、多項 CRUD 命令缺失、AI 需 API Key 且缺 Key 則無法使用

## 1. 程式碼層驗證結果 (已執行)

| 檢查 | 結果 | 證據 |
|---|---|---|
| `dotnet build Judicial3.sln -c Release` | 成功，0 錯誤，1 個 WindowsBase 版本警告 | build 輸出 |
| `dotnet test Judicial3.sln -c Release` | 492 測試全部通過，0 失敗 | test 輸出 (8 專案) |
| `Judicial3.Desktop` 編譯 | 成功 (net10.0-windows) | build 輸出 |
| WebView2 Runtime | 已安裝 (158.x) | 註冊表/檔案系統確認 |
| 實際開啟 Desktop 視窗 | 未能在本環境顯示 (無互動式桌面) | `dotnet run` 退出碼 0，無視窗輸出 |

## 2. 各 UI 功能項目盤點 (程式碼 + HTML/JS 靜態盤點)

### 2.1 案件建立與基本資料

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 新增案件 | `VERIFIED` (程式碼層) | `CaseApplication.CreateCase`；UI `case.create`；index.html `#modal-create-case` |
| 編輯案件基本資料 | `VERIFIED` (程式碼層) | `CaseApplication.RenameCase`、`SetCaseField` (accept_date/offense/handler/archived/photos)；UI `#modal-edit-case` |
| 案件列表與櫃位顯示 | `VERIFIED` (程式碼層) | `ListCases`、`StageCode` (Created/Accepted/Solved/Transferred 依案件資料夾檔案推斷)；`case.scan_files` |
| 案件歸檔 | `VERIFIED` (程式碼層) | `case.archive` 命令 |
| 案件名稱歷史 | `VERIFIED` (程式碼層) | `ReadCaseNameHistory` |
| 儲存／關閉／重新開啟 | `VERIFIED` (程式碼層) | SQLite `development.sqlite3`；`BackupSqliteToNewFile`/`RestoreBackupToNewDirectory`；`JUDICIAL3_DEV_DATA_DIRECTORY` 切換資料夾 |
| 案件隔離 | `PARTIAL` | 每案案件資料夾 `case_files/<Guid>`；無跨案資料竊竊防護之額外檢查 |

**缺失**：無「刪除案件」命令；無案件複製；無匯出案件（僅備份/還原 SQLite）。

### 2.2 關係人

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 新增參與者 | `VERIFIED` (程式碼層) | `AddParticipant` (name, role, aliases)；UI `participant.add` |
| 列出參與者 | `VERIFIED` (程式碼層) | `ListParticipants`；UI renderParticipants |
| 角色指派與生效時間 | `VERIFIED` (程式碼層) | `AddRoleAssignment`、`ListRoleAssignments`、`ListEffectiveRoleAssignments` (含 effectiveFrom/To) |
| 修改參與者 | `NOT_IMPLEMENTED` | 無 `participant.edit`/`participant.remove` 命令；UI 無編輯/刪除按鈕 |
| 報案人主張罪名 | `VERIFIED` (程式碼層) | `AddReporterClaimedOffense`、`ListReporterClaimedOffenses`；UI renderReporterClaims |

### 2.3 案情與來源

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 案情輸入 (來源追加) | `VERIFIED` (程式碼層) | `AppendSource` (content, revision)；UI `source.append`；ai-source-preview 顯示最新來源 |
| 來源列表 | `VERIFIED` (程式碼層) | `ReadSources`；UI renderSources |
| 引用逐字驗證 | `VERIFIED` (程式碼層) | `VerifySourceQuote` (QuoteLocator.Locate)；UI locateQuoteInLatestSource |

**缺失**：無「編輯已存來源」命令；無來源刪除；無案情版本比對 UI。

### 2.4 事實與證據

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 新增事實 | `VERIFIED` (程式碼層) | `AddFact` (text, confidence, kind, sources)；UI `fact.add` |
| 列出事實 | `VERIFIED` (程式碼層) | `ListFacts`；UI renderFacts (顯示 kind/confidence/來源片段) |
| 編輯/刪除事實 | `NOT_IMPLEMENTED` | 無 `fact.edit`/`fact.remove` 命令 |
| 證據缺口標記 | `PARTIAL` | `EvidenceInvalidation.Assess` 標記 stale；AnalysisRunRecord.gaps；無獨立證據缺口管理 UI |

### 2.5 法律分析

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 法律分析入口 | `PARTIAL` | `analysis.add`/`analysis.list`/`analysis.review`；Desktop `PrepareEgress` (純本機預覽) / `SendPreparedEgress` (兩步送出) |
| 分析結果落庫 | `VERIFIED` (程式碼層) | `SaveAnalysisResult` (QuoteLocator 逐字定位 + LegalSourceCatalog.Resolve + AddAnalysisRun)；UI renderAnalysisRuns |
| 分析審核 (採用/拒絕) | `VERIFIED` (程式碼層) | `ReviewAnalysis` (approve)；UI renderAnalyses (Draft/Confirmed/Rejected/Stale) |
| 法源核對 | `PARTIAL` | `LegalSourceCatalog.Resolve` 回傳 ArticleKey/LawVersionId；manifest 僅 2 法規／16 快照，絕大多數條號標 `LEGAL_SOURCE_UNVERIFIED` |
| 舊結果失效 (stale) | `PARTIAL` | `EvidenceInvalidation.Assess` → `EvidenceStaleness`；UI `run.isStale` 標示 STALE；不自動重算 |

### 2.6 智慧問句與筆錄

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 新增問句 | `VERIFIED` (程式碼層) | `AddQuestion` (target, purpose, sources, DraftState.Draft)；UI `question.add` |
| 問句審核 | `VERIFIED` (程式碼層) | `ReviewQuestion` (approve) |
| 問句元資料儲存 | `VERIFIED` (程式碼層) | `SaveQuestionMeta` / `ReadAllQuestionMeta` (status, round, element, factToAscertain, legalBasis, articleKey, lawVersionId, elementVerified) |
| 開場問句 | `VERIFIED` (程式碼層) | `AddOpeningQuestion`、`MarkQuestionAsked` |
| 記錄回答 | `VERIFIED` (程式碼層) | `RecordAnswer`、`ListAnswers`；UI renderAnswers (未驗證陳述) |
| 編輯已存問句/答案 | `NOT_IMPLEMENTED` | 無 `question.edit`/`answer.edit` 命令 |
| 問句與要件/缺口/爭點連結 | `PARTIAL` | QuestionMeta 儲存 element/factToAscertain/legalBasis/articleKey；但無獨立「爭點」模組 (G5 完全不存在 per GATE gap register) |

### 2.7 動態追問

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 建立追問階段 | `VERIFIED` (程式碼層) | `StartFollowUp`；UI `followup.start` |
| 記錄回答 | `VERIFIED` (程式碼層) | `AnswerFollowUp` (可回 Stop)；UI `followup.answer` |
| 人工審查 (接受/修改/拒絕) | `VERIFIED` (程式碼層) | `ReviewFollowUp`；UI `followup.review` |
| 結束追問 | `VERIFIED` (程式碼層) | `EndFollowUp`；UI `followup.end` |
| 追問草稿適切性法律審查 | `BLOCKED` | `FOLLOWUP-REVIEW-001` blocked_by 法律審查者；GATE-05 法律層 PARTIAL |

### 2.8 條陳製作

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 條陳草稿儲存 | `VERIFIED` (程式碼層) | `AddBrief` (slot, sections)；UI `brief.add` |
| 條陳確認/審核 | `VERIFIED` (程式碼層) | `ReviewBrief` (DraftState)；UI `brief.review` |
| 條陳預覽與模板 | `VERIFIED` (程式碼層) | 內建 3 模板 (受理／破獲有被害人／破獲無被害人)；DB 設定 `brief_tpl_*` 優先；UI renderBriefPreview/assembleBriefFromTemplate |
| DOCX/PDF 匯出 | `NOT_IMPLEMENTED` | 無匯出命令；條陳僅 UI 唯讀顯示 |
| 相關法律文書產生 | `NOT_IMPLEMENTED` | 無法律文書模組 |

### 2.9 相片紀錄

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| 相片掃描與槽位顯示 | `VERIFIED` (程式碼層) | `ScanFiles` (3 槽位：受理/查獲/移送)；UI `photo.scan` |
| 相片匯出 | `VERIFIED` (程式碼層) | `ExportPhotos`；UI `photo.export` |
| 相片登記 (移送書) | `VERIFIED` (程式碼層) | `RegisterTransferFile` (SHA-256 + AddDocumentVersion)；UI `document.register_transfer` |
| 相片刪除/替換 | `NOT_IMPLEMENTED` | 無刪除/替換命令 |

### 2.10 AI 設定與出站

| 功能 | 狀態 | 證據位置 |
|---|---|---|
| AI 供應商/模型/BaseUrl 設定 | `VERIFIED` (程式碼層) | `SaveAiSettings` (Gemini/NVIDIA/LightVela)；`ai.get_settings` |
| API Key 儲存 (DPAPI) | `VERIFIED` (程式碼層) | `InMemoryAiKeyProvider`/`DpapiSecretStore`；Key 不寫 SQLite |
| 出站兩步預覽+確認 | `VERIFIED` (程式碼層) | `PrepareEgress` (純本機) → `SendPreparedEgress` (EgressTicket 一次性票據) |
| 出站稽核 | `VERIFIED` (程式碼層) | `EgressAuditSummary` (僅雜湊，不含載荷文字)；`ai_operation` 稽核；`case:*:egress-auth:*` 記帳 |
| AI 連線測試 | `VERIFIED` (管線驗證) | `PrepareAiConnection` + `TestAiConnectionAsync` (syntheticOnly:true，硬編碼 JSON) |
| 實際 AI 推理送出 | `BLOCKED` (缺 Key) | `EnsureApiKey` 缺 Key 即 `AiUnavailableException`；`opencode.json` 明文 Key 未輪替 |
| AI 錯誤/逾時處理 | `PARTIAL` | `AiUnavailableException` 回傳可理解訊息；無 retry/降級/快取 |

### 2.11 錯誤處理與資料安全

| 項目 | 狀態 | 證據位置 |
|---|---|---|
| 分類錯誤 (AiException/PoliceContractException/FollowUpException) | `VERIFIED` | Program.Receive catch 分類，回傳可理解訊息 |
| 未預期錯誤記錄 | `VERIFIED` | 寫 `desktop-command-errors.log` |
| WebView2 訊息信任邊界 | `VERIFIED` | `WebMessageTrustBoundary.Inspect`，僅允許預期來源 |
| 出站允許主機白名單 | `VERIFIED` | `outboundPolicy.allowlistHosts` (ai.google.dev, aistudio.google.com, law.moj.gov.tw)；NVIDIA/Gemini client 硬編碼 AllowedHosts |
| 案件內容不外洩政策 | `VERIFIED` (結構上) | `caseDataLeakCheck.violations: []`；payloadPolicy 僅送法源識別字 |
| 明文 API Key 風險 | `RISK` | `opencode.json` 含明文 API Key，使用者 2026-11-28 決定暫不處理 |

## 3. 主程式缺陷摘要 (完整列表見 docs/audit/root-diagnosis/DEFECT_REGISTER.md)

1. 無關係人/事實/來源刪除與編輯命令 (UI 對應按鈕亦缺)
2. 無 DOCX/PDF 文件匯出；無法律文書產生模組
3. 管轄判斷未實作 (條陳模板僅佔位符)
4. AI 出站依賴 API Key，缺 Key 則 `AiUnavailableException`，無降級
5. `opencode.json` 明文 API Key 未輪替
6. WebView2 視窗未於本機互動式桌面實測
7. `G5 核心爭點` 模組完全不存在 (無型別、無表、無契約、無 UI) — 與主程式整合介面斷裂
