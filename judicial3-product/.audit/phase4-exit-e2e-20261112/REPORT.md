# 票 07：Phase 4 退出條件 E2E（破獲／更名／移送槽位／三文件）驗證報告

- 日期：2026-11-12
- 票號：`.scratch/round8-b0-phase4/issues/07-phase4-exit-e2e.md`
- 執行方式：`Judicial3.UiHarness --phase4-e2e`（真實 UI：WebView2 ＋ CDP，Playwright 模式；瀏覽器層輸入驅動）
- 資料：**全程虛構**（自建虛構案情／虛構人物「林小美」「陳小華」／虛構承辦員警「王大明」／虛構移送書 DOCX），與任何真實案件、真實人物無關
- 執行結果：**GAP**（30 步：24 PASS、2 NOT_RUNNABLE、4 GAP、0 未預期 FAIL）；**8 項驗收 4 PASS／4 GAP**
- 唯讀追蹤鏈：**19 項 OK、2 項 FAIL、6 行資訊**（27 行；2 項 FAIL 皆為已記錄產品缺口 F-01／F-02，鏈路完整性 0 失敗）
- 重複性：同一劇本連續 2 次執行（各自全新暫存資料夾與 CaseId）結果完全一致——同樣 24 PASS／2 NOT_RUNNABLE／4 GAP，同樣 7 項 findings，同樣 19 OK／2 FAIL
- 退出碼：1（GAP／FAIL 皆非 0，維持 fail-closed；另以 `--exe C:/definitely/missing/...` 驗證 fail-closed 立即 exit 1）

## 1. 執行方式與環境

```
dotnet build src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Debug
dotnet build tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj -c Debug

tools/Judicial3.UiHarness/bin/Debug/net10.0-windows/Judicial3.UiHarness.exe \
  --phase4-e2e --evidence .audit/phase4-exit-e2e-20261112
```

- 全程單一虛構案件、**同一個 CaseId**：`b2c201f9-5996-423c-a33f-a2ab319a2a9f`（末次執行；見 evidence `caseId`／`caseIdAfterReopen`，兩者相同）。
- 每次執行使用全新暫存資料夾（`%TEMP%\judicial3-p4e2e-<guid>`，路徑記於 evidence），因此「無 AI Key」為結構性保證，非環境偶然。
- UI 驅動方式與票 06 的 Phase 3 E2E 相同：`Input.dispatchMouseEvent`（先 `scrollIntoView` 並輪詢元素真的可點擊）、`Input.insertText`、下拉與日期以實際 `change` 事件套用；所有等待皆狀態驅動（輪詢 DOM／DB 狀態），無固定 sleep。連續更名不以 toast 文字變化為等待條件（提示文字相同會誤判逾時），改以「頁首標題已刷新為新名稱」為等待目標。
- 產品阻擋對話框（單一實例鎖／啟動失敗）與頁面 JS 例外（`Runtime.exceptionThrown`／`console.error`／`document.title` 變 `JSERR:`）皆為 harness 內建偵測。
- 移送書由 harness 以**虛構內容**寫入 `case_files/<caseId>/`（欄位依 `required-tags.json` transfer-sheet：case-id／case-name／suspect／transfer-reason），再以 UI 的「登記移送書版本」送出（模擬承辦人將移送書放入案件資料夾後存卷登記）。

## 2. 驗收項目對照（票檔 checkbox）

| # | 項目 | 結果 | 證據 |
| --- | --- | --- | --- |
| 1 | 破獲全鏈路 E2E PASS（真實 UI 驅動） | **GAP**：建案→案情→（AI 草稿 NOT_RUNNABLE）→被害人問句／確認／回答→受理條陳保存確認→**匯出受理 Word**→**新增涉嫌人**→**涉嫌人問句（中立）／確認／回答**→**來源修訂（rev2）**→**破獲條陳（Solved）**→**更名（§4 格式）**→**破獲 Word 匯出**→**移送書登記**→關閉重開→讀回，全部真實 UI 操作；唯「匯出破獲 Word」與「查獲槽位文件」因產品缺陷（F-01／F-02）未達成 | evidence steps：除 `stale-chain-after-revision`／`name-pending-probe`／`export-solved-word`／`slot-state-after-solved` 為 GAP 外全 PASS（含 `reopen-case-persisted`／`reopen-readback-chain`／`no-console-errors`） |
| 2 | CaseId 跨破獲不變（R-09）；更名只動名稱與歷史 | **PASS（附註）**：更名 3 次（§4 格式、NAME_PENDING 探針、回復）後 CaseId 前後一致（UI 第一次＝重開後＝DB `case_record.id`），除名稱外其餘資料表筆數不變（來源 2／人物 2／問句 2／回答 2／條陳 2）；附註：**名稱歷史未持久化**（F-04，無 history 表，`case_record` 僅 id／initial_name／revision） | `caseid-rename-history` PASS；`reopen-case-persisted` PASS；sqlChain「案件唯一且 CaseId 與 UI 一致」OK |
| 3 | 涉嫌人問句中立性查核（無預設有罪的提示語） | **PASS**：涉嫌人問句逐字寫入（`question.content` 與輸入完全相同、`purpose` 含「不預設犯罪成立」），無任何預設有罪字面；未確認問句的回答輸入停用並顯示「待確認」（票 05 閘門）；AI 問句生成 prompt 中立性條款 2 條（`src/Judicial3.Desktop/Program.cs`） | `add-suspect-question-neutral`／`answer-gate-before-confirm` PASS；evidence `suspectPromptClauses` |
| 4 | 來源修訂→舊分析/條陳 STALE→重新生成後人工確認（R-12 鏈路） | **GAP**：來源修訂至 revision 2 後，已確認受理條陳（source_revision=1）**不轉 Stale**，UI 仍以「條陳版本 1｜狀態：已確認｜槽位：Acceptance」呈現原文且無「已過期／請重新評估」提示（F-03）；確認問句亦同（仍 Confirmed、仍引用 rev1）。分析草稿之 STALE／重新生成因無 Key 為 NOT_RUNNABLE | `stale-chain-after-revision` GAP；`ai-regenerate-after-revision` NOT_RUNNABLE；sqlChain「觀察（R-12）」兩行 |
| 5 | 三份文件（受理/破獲/移送）槽位各一個當前有效版本、版本只追加（R-11） | **GAP**：受理 2 版（v1／v2，皆 sha 一致）與移送 v1 皆正確登記且只追加；**破獲槽位完全沒有文件版本**（匯出鍵固定取 `confirmed[0]`，F-01）；且 `activePerSlot=Transfer=1`、全案 active 總數 1——`ActivateDocumentVersion` 會清掉**全案**（跨槽位）的 active，受理與破獲皆無當前有效版本（F-02） | sqlChain：`document_version` 3 筆、2 項 FAIL（已標記為產品缺口）；`slot-state-after-solved` GAP；evidence `slotSummary`／`documents` |
| 6 | 更名格式符合 §4 命名規則；單字/複姓 NAME_PENDING 顯示待人工確認 | **GAP**：§4 破獲格式查核 PASS（`1151112陳〇華涉嫌詐欺案（王大明）`：民國 7 碼日期＋涉嫌人中間字遮蔽〇＋涉嫌＋罪名＋案＋警員全名，更名後頁首標題即時刷新）；**NAME_PENDING 情境未實作**（F-05）：單字姓名 `1151112陳涉嫌詐欺案（王大明）` 被靜默接受，無 NAME_PENDING／待人工確認提示 | `rename-to-solved-format` PASS（evidence `renameFormatCheck`）；`name-pending-probe` GAP（evidence `namePendingProbe`） |
| 7 | SQLite 唯讀佐證完整鏈；證據落 .audit | **PASS**：唯讀複本連線（先證明寫入被拒 `SQLite Error 8`），查核 CaseId／名稱／revision／來源→案件→問答→條陳→文件版本→磁碟檔 SHA-256 一致；19 項 OK、2 項 FAIL 全屬已記錄產品缺口（F-01／F-02），鏈路完整性 0 失敗 | 本報告 ＋ `evidence-phase4-exit.json`、`evidence-index.json`、`run-console.txt`、`artifacts-phase4-exit/`（DB 唯讀複本與 3 份文件複本） |
| 8 | AI 步驟若無 Key 如實標 NOT_RUNNABLE，不杜撰 | **PASS**：AI 生成回報「生成失敗：尚未設定 API Key；請先在 AI 設定儲存 Key。」且 `analysis-drafts-container` 為空（未產生任何草稿）；`ai-regenerate-after-revision` 標 NOT_RUNNABLE | steps `ai-generate-analysis-rev1`（NOT_RUNNABLE）、`ai-regenerate-after-revision`（NOT_RUNNABLE） |

## 3. 追溯鏈（唯讀 SQLite，DB 為 `Mode=ReadOnly`）

```
唯讀證明          → 寫入被拒：SQLite Error 8: 'attempt to write a readonly database'
case_record       → 1 筆，id=b2c201f9-…（= UI 第一次 = 重開後），initial_name=1151112陳〇華涉嫌詐欺案（王大明），revision=2
source_record     → revision=1（受理虛構案情）、revision=2（虛構補充陳述）
analysis_draft    → 0 筆（AI 步驟 NOT_RUNNABLE，無草稿可觀察）
participant       → 林小美/Victim、陳小華/Suspect（新增涉嫌人步驟已寫入）
question          → 2 筆皆 Confirmed（被害人問句、涉嫌人問句）；涉嫌人問句逐字等於輸入，purpose 含「不預設犯罪成立」
question_source   → 兩題皆引用 revision 1（觀察：來源修訂後仍 Confirmed，無 Stale）
answer_record     → 2 筆（各自繫於其問句）
brief             → Acceptance/Confirmed/rev1；Solved/Confirmed/rev2（觀察：rev1 條陳未轉 Stale）
brief_section     → 各含本次 UI 編輯標記（受理／破獲）
document_version  → Acceptance#v1 active=False 20261112-010505-Acceptance-v.docx（sha256 ec38d0fb76d1…，1784 bytes）
                    Acceptance#v2 active=False 20261112-010507-Acceptance-v.docx（sha256 d4a7d68869df…，1784 bytes）
                    Transfer#v1   active=True  移送書-虛構E2E-1151112.docx（sha256 890cd7f8…）
                    （Solved：無任何版本 → F-01）
案件資料夾        → 3 個檔案，逐一回算 SHA-256 與 DB 值一致；v1 舊檔仍在磁碟（版本只追加）
append-only       → 26 個觸發器；唯讀連線不得改寫既有列
```

- 「移送書版本登記」的 SHA-256 三處一致：harness 寫檔時計算 = DB `document_version.sha256` = 磁碟檔回算。
- 3 份既有文件（受理 v1／v2、移送 v1）皆為有效 OpenXML 套件（`[Content_Types].xml`＋`_rels/.rels`＋`word/document.xml`，`wordprocessingml.document.main+xml` 與 officeDocument 關聯檢查通過），內文分別含該槽位條陳編輯標記／移送書四欄位。
- 移送書（DOCX）內含 `required-tags.json` transfer-sheet 定義之四欄位（case-id／case-name／suspect／transfer-reason）。
- 存卷狀態列（兩次啟動一致）：`slot-1 受理資料：✓ 20261112-010505-Acceptance-v.docx`／`slot-2 查獲資料：尚未放入`／`slot-3 移送書：✓ 移送書-虛構E2E-1151112.docx`。

## 4. 產品缺口與缺陷（依嚴重度）

### blocking（Phase 4 退出條件未達成；建議主線排入修復）

**F-01 破獲條陳無法經 UI 匯出：匯出鍵固定取第一筆已確認條陳**
- 症狀（實測）：在「破獲條陳預覽」槽位按「匯出 Word」，toast 為 `已匯出 Word：20261112-010507-Acceptance-v.docx（v2…）`——匯出的仍是**受理**條陳，Solved 槽位永遠不會產生 `document_version`（本案 Solved 文件 0 筆）。
- 原因：`app.js` `#btn-export-brief-docx` 以 `brief.list()` 的 `confirmed[0]` 決定 `slot`／`briefId`；舊受理條陳未轉 Stale（F-03）仍為 Confirmed 且排在前（`ListBriefs` 依 rowid）。
- 影響：破獲 Word 存卷（Phase 4 退出條件之一）無法以現行 UI 完成；且第二次匯出會靜默重複匯出同一個陳舊受理條陳。

**F-02 三槽位各一有效版本不成立：`ActivateDocumentVersion` 清掉全案 active**
- 症狀（實測）：`document_version` 3 筆中僅 1 筆 `is_active=1`（Transfer）；受理 v2 與受理 v1 皆 `is_active=0`，`activePerSlot={Transfer=1}`。
- 原因：`SourceStore.ActivateDocumentVersion` 執行 `UPDATE document_version SET is_active = 0 WHERE case_id = $case AND is_active = 1`（**未限定 slot**），再啟用單一版本；唯一索引 `document_version_one_active` 是 `(case_id, slot)`，但清除語意是整個案件。
- 影響：每次匯出／登記都會讓其他槽位的現行有效版本失效（R-11「各槽位一個當前有效版本」不成立）。

**F-03 R-12：來源修訂後已確認條陳不轉 Stale，UI 無「已過期／請重新評估」提示**
- 症狀（實測）：來源修訂至 revision 2 後，已確認受理條陳（source_revision=1）在 UI 仍顯示「條陳版本 1｜狀態：已確認｜槽位：Acceptance」並保留原文，`#brief-output`／`#brief-preview` 無任何 STALE／已過期字樣；DB 亦無 Stale 列。
- 原因：`SourceStore.AppendSource` 只把 `analysis_draft` 轉 Stale，`brief`（與 `question`）沒有任何轉換機制；`renderBriefPreview`／`renderBriefOutput` 只列 Confirmed。
- 影響：舊條陳不會被標示過期（F-01 的直接成因）；票檔已知的「已確認條陳轉 Stale 後預覽靜默消失」在本版實測的上游是「根本沒有轉 Stale ＋舊條陳仍可被匯出」——**此項為驗收阻斷，已另以訊息通知主線**。

### observation（規格面缺口／已知觀察）

**F-04 R-09 名稱歷史未持久化**：更名 3 次後，`case_record` 僅有 `id`／`initial_name`／`revision`（無名稱歷史表；`SourceStore.RenameCase` 直接 `UPDATE initial_name`），因此「更名只動名稱與歷史」的歷史面無法佐證，也無法回溯舊名。CaseId 不變與「只動名稱」兩項已通過。

**F-05 NAME_PENDING 情境未實作**：§4 明定單字（如「陳」）／複姓等應顯示 NAME_PENDING 並要求人工確認；實測單字姓名被靜默接受（`case.rename` 只驗非空白且長度 ≤200），UI 與 toast 皆無提示。

**F-06 `questions.generate` 無 UI 入口**（dispatcher 已接線）：`app.js` 未出現 `questions.generate`，AI 問句生成無法由 UI 觸發；本票涉嫌人問句改以人工輸入（中立文字並經人工確認），AI 問句生成步驟 NOT_RUNNABLE（無 Key 亦同）。

**F-08 移送書登記後版本清單無 UI 呈現**：`#transfer-list` 未由任何 JS 更新（`document.list` 未接線），登記成功（toast「移送書版本已登記」）後清單仍為空字串，辦案人員看不到已登記版本。

## 5. NOT_RUNNABLE／未涵蓋

| 項目 | 狀態 | 說明 |
| --- | --- | --- |
| AI 生成分析草稿（revision 1／2）與人工確認 | NOT_RUNNABLE | 環境無 AI Key（`JUDICIAL3_E2E_AI_KEY`／`J3_API_KEY`／`NVAPI_KEY`／`GEMINI_API_KEY` 皆未設定）；程式回報「尚未設定 API Key；請先在 AI 設定儲存 Key.」、未產生任何草稿、未出站。提供 Key 後同一流程會實際走生成→人工確認，並可觀測 `analysis_draft` 的 rev1→Stale 鏈路 |
| R-12「重新生成後人工確認」 | NOT_RUNNABLE | 同上（需 AI 生成草稿才有「重新生成」可言）；本次僅觀測到來源修訂後舊條陳／舊問句未轉 Stale 的部分 |
| AI 問句生成（`questions.generate`）中立性實跑 | NOT_RUNNABLE | 無 UI 入口（F-06）＋無 Key；本次以 prompt 靜態條款＋人工問句逐字寫入作為中立性佐證 |
| 複姓 / 外文 / 原住民族姓名之 NAME_PENDING 情境 | NOT VERIFIED | §4 對應規則未實作（F-05），無法驗證各情境；單字情境已實測無提示 |

## 6. 本次變更檔案

| 檔案 | 變更 |
| --- | --- |
| `tools/Judicial3.UiHarness/Phase4E2E.cs` | 新增：Phase 4 退出條件 E2E（30 步、唯讀 SQLite／DOCX 佐證、缺口分級與驗收對照） |
| `tools/Judicial3.UiHarness/Program.cs` | `--phase4-e2e` 分派（預設流程與 `--phase3-e2e` 不變） |
| `tools/Judicial3.UiHarness/Phase3E2E.cs` | 共用 helper 由 `private` 改 `internal`（`ResolveDesktopExe`／`Option`／`FreePort`／`StartDesktop`／`WaitForAppReadyAsync`／`IsErrorTitle`／`Rows`／`ScalarLong`／`InspectDocx`），行為不變 |
| `.audit/phase4-exit-e2e-20261112/` | 本報告、`evidence-phase4-exit.json`、`evidence-index.json`、`run-console.txt`、`artifacts-phase4-exit/`（DB 唯讀複本＋3 份文件複本） |
| `.scratch/round8-b0-phase4/issues/07-phase4-exit-e2e.md` | checkbox 依實測結果勾選／標註 |

產品程式碼（`src/`）本次未修改：F-01／F-02／F-03 屬產品行為缺陷，依分工由主線決定修復範圍。

## 附錄：重跑與放寬條件

```
# 重跑（同證據目錄；每次使用全新暫存資料夾）
tools/Judicial3.UiHarness/bin/Debug/net10.0-windows/Judicial3.UiHarness.exe \
  --phase4-e2e --evidence .audit/phase4-exit-e2e-20261112

# fail-closed 負向：指定不存在的 EXE → 立即 exit 1
…--phase4-e2e --exe C:/definitely/missing/Judicial3.Desktop.exe  → exit=1

# 提供 AI Key 以解除 AI 步驟 NOT_RUNNABLE
set JUDICIAL3_E2E_AI_KEY=…        # 另可選 JUDICIAL3_E2E_AI_PROVIDER／JUDICIAL3_E2E_AI_MODEL
```

- 退出碼：全 PASS 為 0；出現 GAP 或 FAIL 皆為 1（fail-closed，避免以放寬查核掩蓋產品缺口）。
- GAP 與 FAIL 的差別：`GAP` = 已定位並記錄的產品缺口（測試本身正確指出缺口）；`FAIL` = 未預期的流程／查核失敗。
