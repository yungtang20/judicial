# SYSTEM_READINESS_REPORT_20261128

- 文件性質：本輪工程驗收與系統整備報告；不是法律意見、不是獨立安全審查、不是正式勤務核准。
- 日期：2026-11-28
- 受測工作樹：`D:/工作用/judicial`，`main`，HEAD `37a544cf17e61362bbdb7b05ca8a4b7e4699775d`，**有未提交變更**。
- 執行環境：Windows 10.0.26200 x64、.NET SDK 10.0.403、Runtime 10.0.14、PowerShell 7.6.9、WebView2 Runtime 158.0.4370.45。
- 資料性質：全程使用虛構案件、內建 fixture、mock Provider 與合成資料；**未使用任何真實案件、個資或正式筆錄**。
- 本輪範圍：治理裁示、非法律性缺口、工程驗收。法律 Agent 尚未回報，法律結論一律 `WITHHELD`。

> 固定聲明：未宣稱法律審查完成；法律結論 WITHHELD。`event_date_applicability` 未經官方核對者維持 `NOT_VERIFIED`。未取得正式勤務核准前，禁止投入真實案件作業。

---

## 1. 本輪治理裁示（已套用）

決策紀錄：[GOVERNANCE_DECISION_2026-11-28-02.md](evidence/GOVERNANCE_DECISION_2026-11-28-02.md)（SHA-256 `b0227bd0900c0448ccb947fc2b00947c7de6772ff60b60dc7581c182d24a34a2`）

| 項目 | 裁示 | 實際處理 |
|:--|:--|:--|
| GAP-028 | 正式驗收前所有 P0 必須關閉；P0 不得以具名接受替代 | `ACCEPTANCE_CRITERIA.json` 升 revision 1.1；GATE-08 與 GATE-12 規則一致；GAP-028 `CLOSED` |
| HR-18 | 採 B：保留原登錄、註記失效、調查原因、重建證據 | 原登錄未改；三筆現檔封存 `_invalidated-20261128/`；重建 `EV-REBUILD-20261128-01`；B5 待非實作者確認 |
| HR-19 | `CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 維持 PENDING | 未改 status／legal_basis；僅供開發與合成測試；GATE-01 未因此 PASS |
| GAP-023 | 僅查核原始核定紀錄、版本與雜湊，不變更法律核定狀態 | 已登錄 `GOLD_CASES_v0.2` 與核定紀錄 SHA-256；狀態維持 `BLOCKED_HUMAN_REVIEW` |

---

## 2. 工程驗收命令與結果

| 檢查 | 命令 | 結果 | 證據（SHA-256） |
|:--|:--|:--|:--|
| Release 建置 | `dotnet build Judicial3.sln -c Release --nologo` | exit 0；0 錯誤；1 個既有 `MSB3277` 警告 | `evidence/engineering-acceptance-20261128/build-final.log`（`73eab081…`） |
| 完整 .NET 測試 | `dotnet test Judicial3.sln -c Release --no-build --nologo` | exit 0；7 專案、492 通過、0 失敗、0 略過 | `full-test-final.log`（`f4d54867…`） |
| Node UI 行為測試 | `node --test tests/*.test.cjs` | exit 0；17 通過、0 失敗 | `node-ui-tests-final3.log`（`2bddebc1…`） |
| Phase3 桌面 E2E | `Judicial3.UiHarness --phase3-e2e` | `PASS`（AI 不可用情境） | `phase3-e2e-final3.log`（`9860ba13…`）／JSON（`b36e05df…`） |
| Phase4 桌面 E2E | `Judicial3.UiHarness --phase4-e2e` | `PASS` | `phase4-e2e-final.log`（`3684986d…`）／JSON（`46a70a06…`） |
| 備份／還原 | `pwsh tools/verify-backup-restore.ps1` | exit 0；16/16 通過 | `backup-restore-rerun3.log`（`d150d96d…`）／JSON（`6c77cdd1…`） |
| 零安裝／可攜性 | `pwsh tools/verify-zero-install.ps1` | exit 0；9/9 通過；ZI-08/09 列 `NOT_VERIFIED` | `zero-install-final.log`（`f9cc3334…`）／JSON（`88c4e868…`） |
| 安全性負例 | 6 項 Architecture 測試 | exit 0；6/6 通過 | `targeted-security-egress.log` |
| 跨案／備份針對性測試 | Storage 過濾測試 | exit 0；34/34 通過 | `targeted-storage-isolation-backup.log` |
| 法律引擎針對性測試 | Legal 過濾測試 | exit 0；56/56 通過 | `targeted-legal-followup-police-evidence.log` |
| AI mock／契約測試 | Ai.Tests 全量 | exit 0；133/133 通過 | `targeted-ai-mock.log` |

UI 操作紀錄與截圖位於 `evidence/engineering-acceptance-20261128/screenshots/`：`initial.png`、`phase4-rerun2-live.png`、`tab-interview.png`、`tab-photos.png`、`tab-settings.png`、`zero-install-live.png`。

### 2.1 實際端到端流程（虛構資料）

- **Phase3**：建案 → 來源 → 設定頁記憶體金鑰（存／清）→ AI 出站預覽（policy=Block，取消，未外傳）→ 被害人 → 開放式第一題 → 人工確認 → 標記已提出 → 回答 → 受理條陳（編輯／保存／確認）→ 文字交付（Word CTA 已移除）→ 關閉重開 → 讀回。
- **Phase4**：受理後破獲主線 → 涉嫌人 → 中立性查核 → 回答閘門 → 來源 revision 2 → 條陳 STALE → 破獲條陳 → §4 更名格式與 `NAME_PENDING` → 移送書登記 → 重開 → SQLite 唯讀追溯鏈。
- 兩者 console 錯誤皆為 0。
- **AI available 情境、真實 Provider 外傳、AI 分析草稿與重新生成均 `NOT_RUNNABLE`**：環境未提供授權 Key；未以 mock 結果冒充。

---

## 3. 功能狀態矩陣

狀態定義：`PASS` 僅代表「在指定測試條件下的工程結果」，不代表法律正確、安全審查或勤務核准。

| # | 功能 | ENGINEERING_STATUS | LEGAL_REVIEW_STATUS | SECURITY_REVIEW_STATUS | OPERATIONAL_APPROVAL_STATUS |
|:--|:--|:--|:--|:--|:--|
| 1 | 系統啟動與關閉 | `PASS`：Phase3 兩次啟動／關閉、零安裝啟動、無殘留程序、console 0 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 2 | 案件新增、編輯、儲存、重新載入 | `PASS`：建案、來源追加、基本資料編輯、更名、重開讀回 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 3 | Provider 介接與模型回應解析 | `PARTIAL`：133 項 mock／契約測試、設定頁存讀可用；live Provider 未驗證 | `NOT_REVIEWED` | `ENGINEERING_NEGATIVE_CASES_ONLY` | `BLOCKED_AUTHORIZATION` |
| 4 | 法律分析資料流與 UI | `PARTIAL`：引擎／整合測試通過；無 AI 草稿資料，桌面 UI 未實際呈現分析結果 | `NOT_REVIEWED`／`WITHHELD` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 5 | 智慧問句生成、呈現、編輯 | `PARTIAL`：人工問句 E2E `PASS`；AI 問句生成無 UI 入口且未授權 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 6 | 動態追問狀態、輪次、停止 | `PARTIAL`：引擎／儲存／Node UI 測試通過；無桌面 E2E | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 7 | 證據關聯、引用、失效傳播 | `PARTIAL`：引擎正反例、來源 revision STALE E2E；證據事件無 UI（GAP-031） | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 8 | 程序檢查執行與狀態呈現 | `PARTIAL`：`ProcedureReview`／`PolicePowersScreen` 引擎測試；無 Application／Desktop 路徑（GAP-030） | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 9 | 案情更正後重新分析 | `PARTIAL`：來源修訂→條陳 STALE `PASS`；AI 重新生成 `NOT_RUNNABLE` | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 10 | 報告生成與匯出 | `PARTIAL`：條陳文字生成／確認／複製 `PASS`；Word CTA 已移除；無獨立法律報告；相片匯出未實測 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 11 | 跨案件隔離與資料保存 | `PASS`：34 項針對性測試、重開、備份／還原 16/16 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 12 | 安全性、未授權外傳阻擋、錯誤處理 | `PASS`（限定負例）：6 項安全負例、AI 預覽 Block／取消、外部呼叫 0 | `NOT_REVIEWED` | `ENGINEERING_NEGATIVE_CASES_ONLY` | `NOT_APPROVED` |
| 13 | 異常中斷與復原 | `PARTIAL`：備份還原、遷移失敗保留原版；未做寫入中強制終止注入 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |
| 14 | Windows 安裝、部署、可攜性 | `PARTIAL`：self-contained publish、零安裝 9/9（開發機）；非乾淨／目標機關機器 | `NOT_REVIEWED` | `NOT_REVIEWED` | `NOT_APPROVED` |

---

## 4. 本輪修正的工程缺陷

| GAP | 嚴重度 | 問題 | 修正與證據 |
|:--|:--|:--|:--|
| GAP-032 | P0 | HTML 巢狀錯誤，詢問／條陳／相片／設定四頁籤被包在法律分析頁內，實際 0x0 | 補齊 `</div>`；div 161/161；結構測試；Phase3／Phase4 `PASS` |
| GAP-033 | P1 | 信任邊界漏列 `case.name_history` 與 `followup.*`，命令被 `UnknownCommand` 拒絕 | 補契約與 Node 靜態測試；追問 UI 可達後端 |
| GAP-034 | P1 | 編輯基本資料彈窗引用未定義 `handlerSetting`，永不開啟 | 移除錯誤賦值；Phase4 基本資料儲存 `PASS` |
| GAP-035 | P1 | 出站預覽引用不存在的 `egress-revision`／`egress-sha`，AI 預覽必失敗 | 補元素與回歸測試；Phase3／Phase4 預覽／取消 `PASS` |
| GAP-036 | P1 | AI 設定 UI／後端契約不一致（必失敗、undefined、LightVela 被拒、金鑰名稱不符） | 對齊契約、修正 `isDefault`、統一 `ai-api-key`；Phase3 記憶體金鑰步驟 `PASS` |
| GAP-037 | P2 | 備份還原驗證工具 API 簽章與訊息過期 | 修正工具；16/16 `PASS` |
| GAP-038 | P2 | E2E harness 會自動採用未核准中國大陸模型金鑰 | 加入 `JUDICIAL3_E2E_AI_ALLOW_EXTERNAL` 與禁用模型守門；首次執行已於外傳前終止 |
| GAP-039 | P1 | 設定頁呼叫未定義 `loadFieldMapping`／`loadLegalSources` | 移除未移植呼叫；設定頁載入 `PASS`，console 0 |

---

## 5. 已證實正常運作（限工程、限測試條件）

1. 虛構案件建案、來源追加、基本資料編輯、更名、重啟讀回。
2. 六個頁籤可切換；詢問、條陳、相片、設定不再被隱藏。
3. 開放式第一題建立、人工確認、標記已提出、回答寫入與歷史保留。
4. 條陳草稿建立、必填人工確認、文字輸出與複製入口；Word 匯出 CTA 已移除。
5. 來源 revision 更新會使既有條陳顯示 STALE；重開後狀態一致。
6. 移送書版本登記、文件版本 SHA-256 與資料夾實體檔一致。
7. 備份、還原到另一空目錄、integrity_check、foreign_key_check、逐表 dump、SHA-256、拒絕目前資料夾／非空目錄。
8. 跨案件識別碼拒絕、來源座標不跨案、還原後原目錄零變動。
9. AI 出站預覽顯示 payload／policy／雜湊；取消後無草稿、無外傳。
10. 設定頁可載入系統設定與 AI 設定；API Key 僅本次執行記憶體，磁碟不自動載入既有 DPAPI 密文。
11. self-contained 資料夾版可直接執行；主程序無 TCP LISTENING；資料庫可產出並通過 SQLite magic 檢查。

## 6. 僅通過模擬／單元測試（不得當成實機或法律驗證）

1. Provider／模型回應解析：133 項 mock 與契約測試；**未對任何 live Provider 送出合成探針**。
2. 法律分析引擎與要件／缺口／候選罪名：引擎與整合測試通過；**無授權模型輸出可供 UI 顯示**。
3. 動態追問引擎：回答分類、停止條件、輪次上限、重複偵測、歷史保留；**桌面 E2E 未執行**。
4. 證據失效傳播：`EvidenceInvalidation` 正反例；**無證據事件 UI**。
5. 程序檢查與警權篩檢：引擎測試；**無主程式操作路徑與狀態呈現**。
6. 報告生成：僅條陳文字；**無獨立法律分析報告或正式書類輸出**。

## 7. 尚未完成實機／端到端驗證

1. AI available 情境、真實 Provider、模型輸出格式錯誤、逾時／取消／重試的 live 行為。
2. AI 分析草稿 → 人工確認 → 動態追問的完整桌面鏈路（缺 analysis run）。
3. 證據新增／撤回／矛盾事件的桌面操作與失效傳播。
4. 程序檢查／警權篩檢的桌面狀態呈現。
5. 相片紀錄表 Word 匯出與實際 Word 開檔。
6. 寫入過程強制終止（kill -9）後的最終一致性；目前只有遷移失敗與備份還原證據。
7. 乾淨 Windows 機器、非開發機、目標機關網路與權限環境。
8. 公司機未簽章 EXE 政策、USB／共用搬入、指定資料夾可寫。
9. 欄位映射與法源清單載入器尚未移植（GAP-039），設定頁目前只載入系統設定與 AI 設定。
10. `check-desktop.ps1` 的 UIA 元素名稱與現行 WebView2 不相容（GAP-040）；本輪改以 CDP E2E 取得操作證據。

## 8. 尚待法律 Agent 審查（本輪未核定）

- 法源、要件、問句、追問、證據與程序合法性之實質判斷。
- `GATE-01` 仍 `PARTIAL`；`CASE_DIVERSION`／`SPECIAL_CASE_PROCEDURES` 維持 `PENDING`（HR-19）。
- `event_date_applicability` 全部維持 `NOT_VERIFIED`。
- 黃金案例 v0.2 核定範圍仍 `BLOCKED_HUMAN_REVIEW`；僅登錄雜湊，未變更狀態。
- 法律結論一律 `WITHHELD`。

## 9. 尚待授權或具權人員核准

| 項目 | 狀態 | 阻擋 |
|:--|:--|:--|
| GATE-02 模型介接 | `BLOCKED` | Provider 授權、API 金鑰與額度、外傳範圍（GAP-013） |
| GATE-08 安全性 | `PARTIAL` | 獨立安全審查（GAP-016）；P0 不得以接受替代 |
| GATE-12 獨立驗證 | `NOT_RUN` | 非實作者重跑與簽認；所有 P0 關閉 |
| 正式勤務核准 | `NOT_APPROVED` | 有權人員依指定環境與用途簽認 |

## 10. 不得用於正式勤務

在下列條件完成前，本系統**不得**投入真實案件、正式筆錄、移送書或任何勤務作業：

1. 所有 P0 未關閉（目前 GAP-013、GAP-022、GAP-024 仍為 P0）。
2. 法律審查、獨立安全審查、正式勤務核准任一未完成。
3. live Provider 未經授權與合成探針驗證。
4. `CASE_DIVERSION`／`SPECIAL_CASE_PROCEDURES` 仍 `PENDING`。
5. 乾淨環境與目標機關環境未驗收。
6. `event_date_applicability` 未經官方核對。

## 11. GATE 現況（不因本輪工程測試升格）

| GATE | 狀態 | 說明 |
|:--|:--|:--|
| GATE-01 法源 | `PARTIAL` | 法源完整性與 PENDING 缺口仍在；法律審查未完成 |
| GATE-02 模型介接 | `BLOCKED` | 未授權、無 live 探針 |
| GATE-03 法律分析 | `PARTIAL` | 引擎測試；法律審查與 UI 資料流未完成 |
| GATE-04 智慧問句 | `PARTIAL` | 人工問句 E2E；AI 生成與法律審查未完成 |
| GATE-05 動態追問 | `PARTIAL` | 引擎／儲存／Node UI；桌面 E2E 與法律審查未完成 |
| GATE-06 證據分析 | `PARTIAL` | 引擎測試；證據事件 UI 與法律審查未完成 |
| GATE-07 程序合法性 | `PARTIAL` | 引擎測試；無 UI、PENDING、法律／勤務審查未完成 |
| GATE-08 安全性 | `PARTIAL` | 工程負例；獨立安全審查未完成 |
| GATE-09 介接 | `PARTIAL` | 契約／架構測試；獨立契約審查未完成 |
| GATE-10 端到端 | `NOT_RUN` | 開發機 E2E 不等於乾淨 Windows 驗收 |
| GATE-11 可移植性 | `NOT_RUN` | 零安裝僅開發機；目標機關環境未驗 |
| GATE-12 獨立驗證 | `NOT_RUN` | 非實作者重跑與簽認未完成 |

## 12. 剩餘缺口與下一步

### P0（正式驗收前必須關閉）

- **GAP-013**：Provider 授權與 live 合成探針。
- **GAP-022**：行為時／程序時／分析時日期分離；法律審查者核定 temporal rule。
- **GAP-024**：法源不足、`HUMAN_REVIEW_REQUIRED`、`NOT_PERMITTED` 三狀態分離。

### P1（需接受者、理由與期限）

- GAP-001／018／019／021：法源與日期缺口。
- GAP-016：獨立法律／安全審查。
- GAP-023／029：黃金案例核定與 HR-18 重建證據的獨立確認。
- GAP-025／026／027：證據能力、WITHHELD 假陽性、追問身分轉換反例。
- GAP-030／031：程序檢查與證據事件 UI。
- GAP-010／011：Python golden fixture 對照。

### P2

- GAP-017：舊 ACCEPTANCE.md 基線對齊。
- GAP-040：`check-desktop.ps1` UIA 腳本與現行 WebView2 不相容；已改用 CDP E2E。

### 下一個可執行單元

1. 取得授權後執行 `LIVE-PROBE-001`（合成資料、四項參數、負例呼叫 0）。
2. 補程序檢查與證據事件的 Application／Desktop 操作路徑（GAP-030／031）。
3. 在乾淨 Windows 機器重跑 Phase3／Phase4／備份還原／零安裝，交獨立驗證者簽認。
4. 法律 Agent 回報後，依其成果進行法源、分析、問句、程序合法性與證據判斷的整合驗收。

---

## 13. 證據索引

| 類別 | 路徑 |
|:--|:--|
| 治理決策 | `product/evidence/GOVERNANCE_DECISION_2026-11-28-02.md` |
| 證據重建 | `product/evidence/20261128-evidence-rebuild/manifest.json` |
| 失效封存 | `product/evidence/_invalidated-20261128/` |
| 建置／完整測試 | `product/evidence/engineering-acceptance-20261128/build-final.log`、`full-test-final.log` |
| 桌面 E2E | `phase3-e2e-final3.log`、`phase4-e2e-final.log` 及各自 JSON |
| 備份還原 | `backup-restore-rerun3.log`、`backup-restore-rerun3/restore-evidence.json` |
| 零安裝 | `zero-install-final.log`、`zero-install-final/zero-install-evidence.json` |
| 截圖 | `screenshots/initial.png`、`phase4-rerun2-live.png`、`tab-interview.png`、`tab-photos.png`、`tab-settings.png`、`zero-install-live.png` |
| 已中止的未授權 Provider 執行 | `phase3-e2e.aborted-before-ai/README.txt` |

所有雜湊僅證明檔案位元組，不證明法律正確、正式核准或安全無虞。

---

未宣稱法律審查完成；法律結論 WITHHELD。
`event_date_applicability` 未經官方核對者維持 NOT_VERIFIED。
未取得正式勤務核准前，禁止投入真實案件作業。