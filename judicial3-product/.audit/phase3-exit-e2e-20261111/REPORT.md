# 票 06：Phase 3 退出條件 E2E（虛構案全鏈路）驗證報告

- 日期：2026-11-11
- 票號：`.scratch/surgical-refactor/issues/06-phase3-exit-e2e.md`
- 執行方式：`Judicial3.UiHarness --phase3-e2e`（真實 UI：WebView2 ＋ CDP，Playwright 模式）
- 資料：**全程虛構**。案情來源＝核定黃金案例 `evaluation/round0/GOLD_CASES_v1.0.json` 的 **GC-01 `factText`**（`evidence.sourceOrigin = GOLD_CASES_v1.0.json:GC-01（核定虛構案例）`），被害人＝「甲」（GC-01 的被害人）、案件名「【虛構】1151111E2E詐欺測試案」、問句／回答為自建虛構文字（自帶「虛構測試」字樣）；未使用任何真實案件資料。（若找不到該檔，harness 會退回內建虛構文字並在 evidence 標明。）
- 執行結果：`ai-unavailable` 情境 **PASS（連續 2 次）**；`ai-available` 情境 **NOT_RUNNABLE**（環境無 AI Key）

## 1. 執行方式與環境

```
# 建立 Desktop（含 ui/ 複製）與 harness
dotnet build src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Debug
dotnet build tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj -c Debug

# 執行 E2E（等同 dotnet run --project tools/Judicial3.UiHarness -- --phase3-e2e …）
tools/Judicial3.UiHarness/bin/Debug/net10.0-windows/Judicial3.UiHarness.exe \
  --phase3-e2e --evidence .audit/phase3-exit-e2e-20261111

# 負向（fail-closed）：指定不存在的 EXE → 立即 exit=1
…--phase3-e2e --exe C:/definitely/missing/Judicial3.Desktop.exe  → exit=1
```

- 每個情境使用**全新暫存資料夾**（`%TEMP%\judicial3-e2e-<guid>`，路徑記於 evidence JSON），因此「無 Key」為結構性保證，非環境偶然。
- UI 驅動方式：WebView2 以 `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--force-renderer-accessibility --remote-debugging-port=<free>` 啟動，harness 以 CDP 連上頁面後用**瀏覽器層輸入**操作：點擊 `Input.dispatchMouseEvent`（先 `scrollIntoView` 並輪詢元素真的可點擊）、文字 `Input.insertText`、下拉以實際 `change` 事件套用。所有等待皆狀態驅動（輪詢 DOM/DB 狀態），無固定 sleep。
- harness 內建偵測：頁面 JS 例外（`Runtime.exceptionThrown`／`error` console／`document.title` 變成 `JSERR:`），以及產品阻擋對話框（單一實例鎖／啟動失敗）。
- 執行時的工作樹同時含主線並行中的其他票（見 §6），Desktop 是「HEAD ＋ 本次兩處修正 ＋ 並行票變更」的組合建置。

## 2. 驗收項目對照（票檔 checkbox）

| # | 項目 | 結果 | 證據 |
| --- | --- | --- | --- |
| 1 | 虛構案全鏈路 E2E 實測通過，全程真實 UI 操作 | **PASS（附註）**：案情來源為核定黃金案例 GC-01；建案 → 案情來源 →（AI 兩步驟 NOT_RUNNABLE，見 #4）→ 被害人問句 → 人工確認問句 → 實際回答 → 受理條陳編輯／保存／自動確認 → 匯出 Word → 關閉重開皆實測通過；**AI 生成草稿與 AI 草稿人工確認兩步未執行**（環境無 Key） | `evidence-ai-unavailable.json` steps：create-case / append-source / add-participant-victim / add-question / confirm-question / record-answer / edit-and-save-brief / export-word / reopen-case-persisted / reopen-readback-chain 全 PASS |
| 2 | SQLite 唯讀佐證：來源→確認→問答→條陳→Word 版本追溯鏈完整 | **PASS**（18 項查核全 OK，含唯讀證明） | 同檔 `sqlChain[]`；DB 複本 `artifacts-ai-unavailable/development-readonly-copy.sqlite3`（sha256 `01ff2c90…`） |
| 3 | AI 不可用情境下建案、人工詢問、條陳編輯、匯出 Word 照常可用（R-20） | **PASS** | 同上 steps；AI 生成失敗時 `analysis-drafts-container` 為空（未杜撰結果） |
| 4 | 出站內容只含虛構資料，經 Gateway 預覽記錄 | **NOT VERIFIED** | 環境無可用 AI Key ⇒ 無出站、無 Gateway 預覽可記錄（AI 步驟 NOT_RUNNABLE，依票檔慣例）。安全面另有觀察：無 Key 時未建立 HttpClient、未出站、未產生草稿（fail-closed）。若提供 Key（`JUDICIAL3_E2E_AI_KEY`＋provider/model），`ai-available` 情境會實際走 AI 生成→確認並可驗出站預覽 |
| 5 | 匯出的 DOCX 重新讀取驗證（OpenXML 結構＋SHA-256） | **PASS** | `docx`：`[Content_Types].xml` + `_rels/.rels` + `word/document.xml`；`wordprocessingml.document.main+xml` 與 officeDocument 關聯檢查通過；內文與 DB 條陳一致；檔案 SHA-256 = DB `document_version.sha256`；bytes 相符 |
| 6 | E2E 報告與 .audit 證據落檔；未涵蓋項目如實標 NOT VERIFIED | **PASS** | 本報告 ＋ `evidence-*.json`、`evidence-index.json`、`artifacts-*/` |

## 3. 追溯鏈（唯讀 SQLite，DB 為 `Mode=ReadOnly`）

以 `Data Source=<複本>;Mode=ReadOnly` 連線，並先證明「唯讀連線拒絕寫入」（`SQLite Error 8: attempt to write a readonly database`）。

```
case_record       → id=46d73ac5-…, revision=1, name=【虛構】1151111E2E詐欺測試案
source_record     → revision=1（GC-01 factText 全文，1 筆）
analysis_draft    → 0 筆（AI 步驟 NOT RUNNABLE，無草稿）
participant       → 甲 / Victim
question          → Confirmed（妳是如何發現受騙的？…）
question_source   → revision=1（問句引用來源，與 source_record 一致）
answer_record     → 1 筆（實際回答，繫於該問句 id）
brief             → Confirmed / Acceptance / source_revision=1（= case_record.revision）
brief_section     → 1 節，內文含本次 UI 編輯內容（E2E 虛構修改…）
document_version  → Acceptance #v1, is_active=1, bytes=1805, sha256=45846e74…
                    ↳ 與磁碟 .docx 重新計算值一致；與 DOCX 內文一致
```

鏈路完整性（來源 → 確認 → 問答 → 條陳 → Word）：`來源 revision = 案件 revision = 條陳 source_revision`；`問句來源 = 來源 revision`；`Word 版本 SHA-256 = 檔案 SHA-256 = DOCX 內文所含條陳`。

## 4. 缺陷與觀察（本票實測產出）

| 編號 | 內容 | 狀態 |
| --- | --- | --- |
| 06-01 | `BriefStore.ListBriefs` 丟掉第一列 → 單一 section 條陳讀回為空（UI 看不到已確認條陳、`document.export` 會匯出空 DOCX） | **FIXED**（主線授權；回歸測試 `SingleSectionBriefIsReadBackWithContentAndSources`、`MultiSectionBriefIsReadBackWithAllSections`；詳 `.scratch/surgical-refactor/defects/06-01-brief-single-section-lost.md`） |
| 06-02 | 無 AI 設定時 `ai.get_settings`／`ai.test_connection`／`analysis.generate` 回通用錯誤（`GetSystemSetting` 對缺失鍵擲 `KeyNotFoundException`，`AiProvider`/`AiModel` 在 Key 檢查前即呼叫），遮蔽「尚未設定 API Key」 | **OPEN**（未經授權修改；見 `defects/06-02-ai-unavailable-masked-error.md`；不影響安全面） |
| — | UI `renderBriefOutput()` 讀 `latest.revision`（DTO 只有 `sourceRevision`）→ 顯示「條陳版本 undefined」 | **FIXED**（同一畫面欄位修正） |
| — | `btn-ai-test` 成功訊息讀 `result.replyChars`，伺服器回傳 `outputSha256` → 顯示「回應 undefined 字」 | 觀察（未修改） |

## 5. 未涵蓋／NOT VERIFIED

- **AI 可用情境全鏈路**（AI 草稿產生 → 人工確認草稿 → 條陳）：NOT_RUNNABLE（環境無 Gemini/NVIDIA Key）；因此「AI 步驟使用核定黃金案例的虛構案情」只驗到「送入的案情＝GC-01 factText」，未驗到實際出站。harness 已實作並可重跑：設 `JUDICIAL3_E2E_AI_KEY`（可選 `JUDICIAL3_E2E_AI_PROVIDER`／`JUDICIAL3_E2E_AI_MODEL`）後執行同一命令；屆時 `ai-available` 情境會先以 UI「儲存 AI 設定與 Key」＋「測試 AI 連線」驗證連線，再走 AI 生成與人工確認。
- **Gateway 出站預覽記錄**：同上，無出站即無記錄（NOT VERIFIED）。
- **斷網（有 Key 但無網路）情境**：未執行（本環境以「無 Key」代表 AI 不可用）。
- **AI 輸出品質**（是否為正確法律分析）：不屬本票（評測票 01/03 範疇）。
- **DOCX 以實機 Word 開檔**：不屬本票（L0 公司端手動項）。
- **UI 佈局／視覺**：未涵蓋（本票只驗行為與資料鏈）。

## 6. 本次變更檔案與授權

| 檔案 | 變更 | 授權 |
| --- | --- | --- |
| `tools/Judicial3.UiHarness/Phase3E2E.cs`（新） | Phase 3 E2E：CDP 使用者層驅動、唯讀 SQLite 追溯鏈、DOCX（OpenXML）重讀、證據 JSON | 票 06 檔案所有權 |
| `tools/Judicial3.UiHarness/Program.cs` | `--phase3-e2e` 分派；三個生命週期 helper 由 private 改 internal | 同上（既有預設流程不變，已重跑 PASS） |
| `tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj`、`packages.lock.json` | 加入 `Microsoft.Data.Sqlite`（唯讀查詢用） | 同上 |
| `src/Judicial3.Desktop/ui/app.js`、`ui/index.html` | 恢復兩條接線：`btn-save-brief`→`brief.add`＋自動 `brief.review` 確認、`briefDirty` 控制按鈕顯示、`brief-slot-select` 切換重繪；條陳頁籤加回「匯出 Word」按鈕並修正文案；`latest.revision`→`latest.sourceRevision` | 主線 2026-11-11 授權（範圍限定之最小修改；含 1 行顯示欄位修正） |
| `src/Judicial3.Storage/BriefStore.cs` | 修復 06-01（第一列 section／來源引用讀回） | 主線 2026-11-11 授權 |
| `tests/Judicial3.Storage.Tests/BriefStoreTests.cs` | 新增 2 個回歸測試 | 主線 2026-11-11 授權 |
| `.scratch/surgical-refactor/defects/06-01…`、`06-02…` | 缺陷紀錄 | 主線指示 |

注意（UI 單一實例）：桌面程式有 `Local\Judicial3.Development` 單一實例鎖，harness 啟動前會清掉殘留的 `Judicial3.Desktop` 程序。因此**兩個 UI harness 不可同時跑**（會互相清掉對方）；整合驗證時請序列化執行。

並行工作說明：執行期間同一工作樹另有其他票的未提交變更（`Program.cs` 備份還原政策、`CaseApplication.cs`、`WebMessageTrustBoundary.cs`、`ui/*`、`tools/`、`.audit/ui-timing-flake-05.md`）。本報告的 E2E 結果是**該組合樹**的實測；主線整合驗證時請以最終提交樹為準（E2E 可重跑，約 15 秒／次）。

## 7. 證據索引

| 檔案 | 內容 |
| --- | --- |
| `evidence-ai-unavailable.json` | 最後一次（第 2 次連續 PASS）完整證據：15 個步驟（含 `no-console-errors`）、16 項 SQL 查核（＋2 筆查詢輸出）、DOCX 檢查、findings、console 例外（0）、前後兩次啟動的 `document.title` |
| `evidence-ai-available.json` | NOT_RUNNABLE 記錄與原因 |
| `evidence-index.json` | 兩情境彙總 |
| `artifacts-ai-unavailable/` | 該次執行的唯讀 DB 複本（含 WAL/SHM）與匯出的 `.docx`（各次執行匯出物以時間戳檔名保留） |
| `artifacts-prefix-defect/` | 修復前（06-01）證據：資料庫複本＋查詢輸出（`brief_section` 293 字、marker 位置 276） |

## 8. 重跑方式（供主線整合驗證）

```
dotnet build src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Debug
dotnet build tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj -c Debug
tools/Judicial3.UiHarness/bin/Debug/net10.0-windows/Judicial3.UiHarness.exe \
  --phase3-e2e --evidence .audit/phase3-exit-e2e-20261111
# exit code：0 = 所有已執行情境 PASS；1 = 任一必要步驟失敗（fail-closed）
```

單一測試（06-01 回歸）：`dotnet test tests/Judicial3.Storage.Tests --filter FullyQualifiedName~BriefStoreTests`
