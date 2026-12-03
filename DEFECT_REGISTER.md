# DEFECT_REGISTER.md — 缺陷及根因清單

**診斷日期**：2026-12-03  
**狀態分類**：VERIFIED / PARTIAL / FAILED / NOT_IMPLEMENTED / BLOCKED / NOT_VERIFIED / LEGAL_REVIEW_PENDING  
**原則**：不將 NOT_VERIFIED、BLOCKED、LEGAL_REVIEW_PENDING 計入已完成項目；每一缺陷定位至具體模組、函式、資料欄位與錯誤發生位置；不只描述表面症狀。

---

## D-001 法律審查未完成 (WITHHELD)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-001 |
| 所屬系統 | 法律 Skill / 整體合規 |
| 嚴重程度 | P0 (阻礙上線) |
| 預期行為 | 獨立法律審查者核定法源、分析、問句與程序合法性；GATE-01/GATE-07 PASS |
| 實際行為 | `conclusion_status: WITHHED`；法律 Agent 尚未回報；未核定任何法源、分析、問句或程序合法性 |
| 重現步驟 | 閱讀 `PROGRESS.json` governance.legal_review_integration；查看 `GAP_REGISTER.json` GAP-001 (OPEN, P1) |
| 原始錯誤訊息 | 無 (缺漏，非例外) |
| 程式碼檔案及行號 | `judicial/PROGRESS.json:62` (`legal_review_integration`)；`judicial/GAP_REGISTER.json:14-31` (GAP-001) |
| 根本原因 | 獨立法律審查者未被安排；`CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 維持 PENDING (治理裁示 HR-19, 2026-11-28) |
| 影響範圍 | GATE-01、GATE-07 無法 PASS；所有法律輸出均為 WITHHED，不得用於正式勤務 |
| 證據位置 | `judicial/PROGRESS.json`、`judicial/GAP_REGISTER.json` |
| 建議修復方式 | 安排具資格法律審查者依 ACC-G1-* / ACC-G5-* 判定；完成 `CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 兩輪 TEXT_MATCH / text_sha256 / PROVENANCE |
| 修復前置條件 | 獨立法律審查者；官方法條原文；行為時法資料 |
| 需要人工法律審查或授權 | 是（必要） |

---

## D-002 警察流程涵蓋圖 2 個 PENDING 法源未補齊

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-002 |
| 所屬系統 | 法律 Skill (knowledge/public) |
| 嚴重程度 | P1 |
| 預期行為 | `CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 標 PROVIDED，具 `legal_basis` 與官方單條頁 |
| 實際行為 | 維持 PENDING；`legal_basis` 為空；`open_questions` 僅寫已查範圍 |
| 重現步驟 | `legal-skill/knowledge/public/police_coverage_map.json` 查兩項 PENDING；`PROGRESS.json` next_units LEGAL-001 (DONE 但 GAP-001 仍 OPEN) |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/legal-skill/knowledge/public/police_coverage_map.json`；`judicial/GAP_REGISTER.json:14-31` |
| 根本原因 | 官方來源未完成兩輪 TEXT_MATCH / text_sha256 / PROVENANCE；治理裁示 HR-19 要求維持 PENDING 直到審查完成 |
| 影響範圍 | GATE-01 與 GATE-07 仍無法完整通過；分流與特別程序不得自動判斷 |
| 證據位置 | `judicial/GAP_REGISTER.json` (GAP-001 detail) |
| 建議修復方式 | 從官方來源取得直接規範條文，完成兩輪官方比對，寫入 `legal_basis`，或明確標 PENDING 並寫 `open_questions` |
| 修復前置條件 | LEGAL_SKILL_AGENT；官方法條原文 |
| 需要人工法律審查或授權 | 是（法源核對） |

---

## D-003 行為時法適用性全部 NOT_VERIFIED

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-003 |
| 所屬系統 | 法律 Skill |
| 嚴重程度 | P1 |
| 預期行為 | 每個來源 `event_date_applicability` 確認特定行為日適用的法條版本 |
| 實際行為 | 所有來源 `event_date_applicability` 均為 `NOT_VERIFIED` (GAP-018) |
| 重現步驟 | `judicial/legal-skill/knowledge/public/PROVENANCE.json` 檢查各來源欄位；`judicial/PROGRESS.json` blocked GAP-018 |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/GAP_REGISTER.json:550-566` (GAP-018)；`judicial/judicial3-product/src/Judicial3.Legal/Sources/LawSourcesContract.cs:21` (`EventDateApplicability = "NOT_VERIFIED"`) |
| 根本原因 | 缺具資格人員完成行為時法審查；無官方日期與沿革資料 |
| 影響範圍 | GATE-01 日期條件與 GATE-03 舊法案例受限；不可對特定行為日宣稱版本適用 |
| 證據位置 | `judicial/GAP_REGISTER.json` (GAP-018) |
| 建議修復方式 | 具資格人員依官方日期與沿革資料逐筆確認；無法確認者維持 NOT_VERIFIED |
| 修復前置條件 | 官方日期與沿革資料；法律審查 |
| 需要人工法律審查或授權 | 是 |

---

## D-004 AI Provider 授權、API 金鑰與額度缺失

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-004 |
| 所屬系統 | 主程式 AI 出站 (Judicial3.Ai / Judicial3.Desktop) |
| 嚴重程度 | P0 (部分補齊) |
| 預期行為 | 可與核准 AI Provider 完成真實案件或合成資料出站；不得以 Mock 代替 |
| 實際行為 | `AiGateway.EnsureApiKey` 缺 Key 即拋 `AiUnavailableException`；`opencode.json` 含明文 API Key，使用者 2026-11-28 決定暫不輪替；PROGRESS.json blocked GAP-013 (Provider 授權、API 金鑰與額度) |
| 重現步驟 | 啟動 Desktop，開啟 AI 設定，未填 API Key 則 `ai.send` / `ai.prepare` 失敗；檢查 `judicial/opencode.json` |
| 原始錯誤訊息 | `尚未設定 API Key；請先在 AI 設定儲存 Key。` (`AiGateway.cs:211`) |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Ai/AiGateway.cs:208-212`；`judicial/opencode.json` |
| 根本原因 | 未取得 Provider 授權與 API 金鑰/額度；明文 Key 未輪替 |
| 影響範圍 | 法律分析與智慧問句實際送出皆無法執行；GATE-09 整合負責人確認跨層契約阻礙 (GATE09-INTERFACE-001 blocked) |
| 證據位置 | `judicial/PROGRESS.json` (blocked GAP-013)；`judicial/opencode.json` |
| 建議修復方式 | 取得 Provider 授權與額度；輪替明文 API Key；勿以 Mock 代替 |
| 修復前置條件 | Provider 授權；API 金鑰與額度；外傳範圍確認 |
| 需要人工法律審查或授權 | 是（外傳範圍確認與授權）|

---

## D-005 刑事案類覆蓋嚴重不足 (無毒品／傷害／妨害名譽／搜索扣押；竊盜／侵占已補)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-005 |
| 所屬系統 | 法律 Skill C# port (Judicial3.Legal.Analysis) |
| 嚴重程度 | P0 (部分補齊) |
| 預期行為 | OffenseCatalog 包含竊盜 (刑法 §320)、侵占遺失物 (刑法 §337)、毒品、傷害、妨害名譽、搜索扣押等候選要件 |
| 實際行為 | `OffenseCatalog` 僅組合 `FraudDebtCatalog`、`HarassmentCatalog`、`EvidenceCatalog`、`CivilRemedyCatalog`、`TheftCatalog`；**竊盜（§320）與侵占遺失物（§337）已補，無毒品、無搜索扣押** |
| 重現步驟 | 讀取 `judicial/judicial3-product/src/Judicial3.Legal/Analysis/OffenseCatalog.cs:9-10`；搜尋 `竊盜`/`侵占` 有結果；搜尋 `毒品` 均無結果。|
| 原始錯誤訊息 | 無 (缺漏) |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Legal/Analysis/OffenseCatalog.cs:9-10` |
| 根本原因 | MIGRATION.json P3 (其他案類) 仍 PENDING；詐欺／債務主切片 (P1) 尚未完全移植 (`fraud_debt_analysis` 與其餘 P1 模組 remaining) |
| 影響範圍 | Phase D 案件 2 (竊盜與侵占遺失物區別) 已可執行；4 (傷害)、5 (妨害名譽)、6 (毒品)、7 (搜索扣押)、8 (管轄爭議) 仍無法執行法律分析 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Legal/Analysis/`；`judicial/legal-skill/MIGRATION.json` (P3 status PENDING) |
| 建議修復方式 | 移植 P3 其他案類要件目錄；完成 P1 `fraud_debt_analysis`；法律審查後方可用於正式分析 |
| 修復前置條件 | LEGAL_SKILL_AGENT 確認法條；PROGRAM_AGENT 移植代碼 |
| 需要人工法律審查或授權 | 是 |

---

## D-006 G5 核心爭點模組完全不存在

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-006 |
| 所屬系統 | 主程式 / 法律 Skill 整合 |
| 嚴重程度 | P0 (部分補齊) |
| 預期行為 | 核心爭點模組：有型別、有表、有契約、有 UI；第 4 階段可運作 |
| 實際行為 | **型別存在但未接線**：`CoreIssue.cs` 定義 `IssueId`、`GapId`、`IssueKind`、`IssueStatus`、`GapStatus`、`IssueRecord`、`GapRecord`、`IssueElementLink`、`IssueStatusTransitions`、`IssueElementCoverage`、`IssueCoverage`；但 `Judicial3.Application` 與 `Judicial3.Desktop` **不引用任何 CoreIssue 類型**；無儲存、無契約命令、無 UI |
| 重現步驟 | 搜尋 `IssueRecord`/`GapRecord`/`IssueCoverage` 在 `Judicial3.Application` 與 `Judicial3.Desktop` 中均無匹配；`CaseApplication.cs` 中無爭點或缺口相關命令 |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Domain/CoreIssue.cs:41-120` (型別定義)；`judicial/judicial3-product/src/Judicial3.Application/CaseApplication.cs` (無爭點/缺口命令)；`judicial/judicial3-product/src/Judicial3.Desktop/Program.cs` (Receive switch 無爭點/缺口命令) |
| 根本原因 | Domain 層爭點/缺口模型已定義，但 Application 與 Desktop 層未實作對應命令與 UI，第 4 階段缺失 |
| 影響範圍 | 第 4 階段爭點與缺口管理無法操作；爭點與要件、缺口、問句的關聯斷裂 |
| 證據位置 | `judicial/00_專案總覽與上線路徑.md` (G5)；`judicial/GAP_REGISTER.json`；`grep IssueRecord/GapRecord 在 Judicial3.Application 與 Judicial3.Desktop 為空` |
| 建議修復方式 | 補建核心爭點模型、儲存、契約與 UI；與要件/缺口/問句對齊 |
| 修復前置條件 | 規格確認；PROGRAM_AGENT 實作 |
| 需要人工法律審查或授權 | 否 (工程)，但內容需法律審查 |

---

## D-007 GATE-10/11/12 未執行 (乾淨環境 E2E、獨立驗證、桌面實機)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-007 |
| 所屬系統 | 交付與驗收 |
| 嚴重程度 | P0 (部分補齊) |
| 預期行為 | 乾淨 Windows 環境 E2E、獨立審查者驗證、桌面實機操作與 E2E 證據全部通過 |
| 實際行為 | GATE-10 / GATE-11 / GATE-12 均 `NOT_RUN`；`DELIVERY-001` blocked_by (乾淨 Windows 環境、獨立審查者) |
| 重現步驟 | `judicial/PROGRESS.json:337-339` (gates GATE-10/11/12 = NOT_RUN)；`judicial/PROGRESS.json:448-447` (DELIVERY-001 blocked) |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/PROGRESS.json` |
| 根本原因 | 缺乾淨 Windows 環境與目標機關環境；缺桌面實機操作與 E2E 證據；缺獨立審查者 |
| 影響範圍 | 不得宣稱產品可正式上線；無實機驗證證據 |
| 證據位置 | `judicial/PROGRESS.json` |
| 建議修復方式 | 取得乾淨 Windows 環境與安裝權限；安排操作者與獨立審查者；執行 E2E 並保存證據 |
| 修復前置條件 | 乾淨 Windows 環境；目標機關環境；獨立審查者 |
| 需要人工法律審查或授權 | 是（獨立審查者）|

---

## D-008 主程式缺少 CRUD 命令 (關係人/事實/來源刪除與編輯)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-008 |
| 所屬系統 | 主程式 (Judicial3.Desktop / Judicial3.Application) |
| 嚴重程度 | P2 |
| 預期行為 | 可編輯與刪除關係人、事實、來源 |
| 實際行為 | `index.html` Receive switch 無 `participant.remove`/`participant.edit`/`fact.remove`/`fact.edit`/`source.remove`/`source.edit` 命令；UI 無對應按鈕 |
| 重現步驟 | 開啟案件 → 新增參與者/事實/來源 → 嘗試編輯或刪除，無操作入口 |
| 原始錯誤訊息 | 無 (UI 無入口) |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs:113-194` (Receive switch)；`judicial/judicial3-product/src/Judicial3.Desktop/ui/app.js` |
| 根本原因 | 規格實作中，刪除/編輯命令未優先補齊 |
| 影響範圍 | 資料錯誤無法更正；僅追加式寫入 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs` |
| 建議修復方式 | 補 build 編輯/刪除命令與 UI 按鈕；加入樂觀鎖與稽核 |
| 修復前置條件 | PROGRAM_AGENT 實作 |
| 需要人工法律審查或授權 | 否 |

---

## D-009 無文件匯出與法律文書產生模組

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-009 |
| 所屬系統 | 主程式 (Judicial3.Desktop) |
| 嚴重程度 | P2 |
| 預期行為 | 可匯出條陳及相關法律文書 (DOCX/PDF) |
| 實際行為 | 無匯出命令；條陳僅 UI 唯讀顯示 (`brief.add`/`brief.review` 寫入 SQLite，無匯出)；`document.register_transfer` 僅登記現有檔案 |
| 重現步驟 | UI 條陳頁籤，尋找匯出按鈕 — 無 |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs:113-194` (無 export 命令) |
| 根本原因 | 規格範圍未含匯出；僅條陳模板組裝 |
| 影響範圍 | 無法產出可移送之紙本/電子文書 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs` |
| 建議修復方式 | 補建 DOCX 匯出 (OpenXml 已參考見 Program.cs using) 與法律文書模組 |
| 修復前置條件 | PROGRAM_AGENT 實作；文件格式規格 |
| 需要人工法律審查或授權 | 否 (格式需法律確認) |

---

## D-010 案件管轄判斷未實作

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-010 |
| 所屬系統 | 主程式 / 法律 Skill |
| 嚴重程度 | P2 |
| 預期行為 | 依案情判斷管轄法院/檢察署，支援移送管轄 |
| 實際行為 | 條陳模板僅有「本案管轄：」佔位符 (`judicial/judicial3-product/src/Judicial3.Desktop/ui/app.js:983-986`)；無管轄判斷邏輯 |
| 重現步驟 | 新增案件 → 條陳預覽，管轄欄位為空佔位符 |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Desktop/ui/app.js:982-986` (`（二）本案管轄：`) |
| 根本原因 | 管轄規則未納入開發範圍 |
| 影響範圍 | Phase D 案件 8 (管轄爭議) 無法處理；條陳不完整 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Desktop/ui/app.js` |
| 建議修復方式 | 補建管轄規則與判斷模組；與條陳模板整合 |
| 修復前置條件 | 法律審查管轄規則 |
| 需要人工法律審查或授權 | 是 (管轄規則確認) |

---

## D-011 AI 無降級 / retry / 快取；缺 Key 則整段功能不可用

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-011 |
| 所屬系統 | 主程式 AI 出站 (Judicial3.Ai) |
| 嚴重程度 | P2 |
| 預期行為 | AI 不可用時有明確降級行為或離線分析；不完全阻斷案件管理 |
| 實際行為 | `AiGateway.EnsureApiKey` 缺 Key 即拋 `AiUnavailableException`；`AiGateway.SendAsync` 政策不允許或票據不符即拋；無 retry、無 fallback、無快取；`AiUnavailableException` (AiContracts.cs:12-15) |
| 重現步驟 | 未設定 API Key 時執行 `ai.prepare`/`ai.send` → 失敗；案件管理本身仍可用，但法律分析與智慧問句完全不可用 |
| 原始錯誤訊息 | `尚未設定 API Key；請先在 AI 設定儲存 Key。` (`AiGateway.cs:211`) |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Ai/AiGateway.cs:208-212,182-206`；`judicial/judicial3-product/src/Judicial3.Ai/AiContracts.cs:12-15` |
| 根本原因 | 設計為 fail closed；未規劃離線/降級路徑 |
| 影響範圍 | AI 相關功能 (法律分析、智慧問句、動態追問草稿) 依賴外部 Provider，缺 Key 則不可用 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Ai/AiGateway.cs` |
| 建議修復方式 | 若業務允許，補建離線分析或明確降級提示；否則保持 fail closed 並文件化 |
| 修復前置條件 | 業務決策 (降級 vs fail closed) |
| 需要人工法律審查或授權 | 否 |

---

## D-012 opencode.json 含明文 API Key (安全風險)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-012 |
| 所屬系統 | 基礎設施 / 安全 |
| 嚴重程度 | P2 |
| 預期行為 | API Key 不應以明文存於 repo |
| 實際行為 | `judicial/opencode.json` 含明文 API Key；使用者 2026-11-28 決定暫不處理 |
| 重現步驟 | 檢視 `judicial/opencode.json` |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/opencode.json` |
| 根本原因 | 開發階段便利；未輪替 |
| 影響範圍 | Key 洩漏風險；上線前需納入風險說明 |
| 證據位置 | `judicial/opencode.json` |
| 建議修復方式 | 輪替 API Key；移出明文；改用環境變數或秘密管理 |
| 修復前置條件 | 使用者決定 (2026-11-28 已決定暫不處理) |
| 需要人工法律審查或授權 | 否 (使用者決定) |

---

## D-013 WebView2 桌面視窗未於本機互動式桌面實測

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-013 |
| 所屬系統 | 主程式 (Judicial3.Desktop) |
| 嚴重程度 | P2 |
| 預期行程 | 產品可在 Windows 11 實機以 WebView2 啟動並可透過 UI 操作 |
| 實際行為 | `dotnet run` 在本環境無顯示器/非互動式桌面下未產生可視視窗；UI 邏輯僅靜態盤點 index.html + app.js；GATE-11 (公司端 Windows 11 實機) 未驗證 |
| 重現步驟 | 在 Windows 11 實機啟動 `Judicial3.Desktop`；確認 WebView2 初始化與各頁籤操作 |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs:31-100` (Workbench.Initialize) |
| 根本原因 | 診斷環境無互動式桌面 session；非程式缺陷 |
| 影響範圍 | UI 可用性未經實機驗證；屬 GATE-11 未驗證項目 |
| 證據位置 | `judicial/00_專案總覽與上線路徑.md` (GATE-11 未驗證) |
| 建議修復方式 | 在 Windows 11 實機執行 UI E2E；保存截圖與操作證據 |
| 修復前置條件 | Windows 11 實機；WebView2 Runtime |
| 需要人工法律審查或授權 | 否 |

---

## D-014 Git 工作樹髒汙；main 領先 origin 3 commit 未推送

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-014 |
| 所屬系統 | 程序衛生 |
| 嚴重程度 | P2 |
| 預期行為 | 可交付狀態應為 clean checkout，所有變更已提交並同步 origin |
| 實際行為 | main 領先 origin 3 個 commit；**32 個檔案未提交** (`.gitignore`, `AGENTS.md`, `README.md`, `judicial3-product/` 各專案與測試專案) |
| 重現步驟 | `git status -sb`、`git log --oneline -5` |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `D:/工作用/judicial` (git working tree) |
| 根本原因 | 開發中變更未提交；D 槽未提交變更保留不動 (依 00_專案總覽與上線路徑.md) |
| 影響範圍 | 不得視為可交付狀態；無法追溯至特定 commit |
| 證據位置 | `git status` 輸出 |
| 建議修復方式 | 檢查後提交 main 上的變更；推送至 origin；或保留 D 槽不動 (依規則) |
| 修復前置條件 | 使用者確認 D 槽變更處理方式 |
| 需要人工法律審查或授權 | 否 |

---

## D-015 法源 manifest 內容極度不足 (2 法規 / 16 快照)

| 欄位 | 內容 |
|---|---|
| 缺陷編號 | D-015 |
| 所屬系統 | 整合介面 (法源核對) |
| 嚴重程度 | P2 |
| 預期行為 | 法源 manifest 涵蓋分析所用之法條，可核驗 ArticleKey 與 textSha256 |
| 實際行為 | `manifest.json` schemaVersion 1.0，generatedAtUTC 2026-11-10，**laws: 2，snapshots: 16**；絕大多數條號將標 `LEGAL_SOURCE_UNVERIFIED` |
| 重現步驟 | 讀取 `judicial/judicial3-product/src/Judicial3.Desktop/bin/Release/net10.0-windows/evaluation/legal-sources/manifest.json` |
| 原始錯誤訊息 | 無 |
| 程式碼檔案及行號 | `judicial/judicial3-product/src/Judicial3.Desktop/Program.cs:1879-1892` (`CurrentLegalSourceCatalog`)；manifest.json |
| 根本原因 | 法源快照僅含 R-06 涉及條文之離線快照；未擴充至全部分析所用法條 |
| 影響範圍 | 法源核對大多標未核驗；UI 顯示「法源與適用版本待人工核對」 |
| 證據位置 | `judicial/judicial3-product/src/Judicial3.Desktop/bin/Release/net10.0-windows/evaluation/legal-sources/manifest.json` |
| 建議修復方式 | 擴充法源快照至分析所需法條；官方端點實測 (需授權) |
| 修復前置條件 | 法規資料來源授權；PROGRAM_AGENT 抓取 |
| 需要人工法律審查或授權 | 是 (法規來源授權) |

---

## 未列入已完成的項目 (狀態不為 DONE/VERIFIED)

依 `PROGRESS.json` gates：GATE-01…08 PARTIAL (GATE-02 BLOCKED)；GATE-10/11/12 NOT_RUN。  
依 `GAP_REGISTER.json`：OPEN 缺陷 GAP-001 (P1)、GAP-018 (P1)；BLOCKED GAP-013/014/015/016、GAP-023/029。  
這些均 **不得計入已完成項目**。
