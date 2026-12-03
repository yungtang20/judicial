# DEPLOYMENT_FACTS_2026-11-11：公司機部署事實更新紀錄

**日期**：2026-11-11｜**性質**：部署事實與約束的更新紀錄（新增文件，不覆寫既有紀錄）
**來源**：使用者 2026-11-11 陳述＋`D:/工作用/judicial/L0/judicial3-company-check.txt`（2026-11-09 公司機執行）
**對應**：`PLAN_v8.1.md` §0、§1、§5、§7；票 07（零安裝驗收）、票 10

## 1. 本次更新之事實（依證據等級標註）

| # | 事實 | 證據等級 | 依據 |
| --- | --- | --- | --- |
| 1 | **公司機 EXE 已實際運行、一切正常**（免安裝、非管理者帳戶） | **RUNTIME** | 使用者 2026-11-11 陳述；佐以 11-09 L0 報告之機器環境（`ENAA10113W1BN03`、一般辦公室帳戶、非管理員） |
| 2 | **公司機禁裝軟體**——不得以安裝程式部署 | USER_STATED（約束） | 使用者陳述；`PLAN_v8.1.md` §0「新增部署約束」 |
| 3 | 部署形式＝**self-contained 資料夾版、零安裝可攜** | USER_STATED／工程對策 | 同上；`L0/README.md`「不得僅複製 EXE」；票 07 驗收項 |
| 4 | **「完成授權」範圍＝AI 外傳正式核准** | USER_STATED | 使用者 2026-11-11 陳述；詳見 `APPROVAL_RECORD_2026-11-11.md` |

- 事實 1 為**使用者回報**，依 `PLAN_v8.1.md` §2「口頭回報不得升級 PASS」原則：可記 RUNTIME，但**不得**延伸為 L0 關卡 PASS；未附畫面／輸出／檔案時間戳即不得用於正式驗收。

## 2. 公司機 L0 報告（2026-11-09）逐項現況

來源：`D:/工作用/judicial/L0/judicial3-company-check.txt`（僅環境資訊，無案件資料）

| 項 | 報告結果 | 判讀 |
| --- | --- | --- |
| T1 .NET 可用性 | `dotnet.exe` 不存在 | **預期**：self-contained 版不需系統 .NET；亦證明系統無 .NET 可依賴 |
| T4 WebView2 Runtime | `EdgeWebView` 目錄存在、版本無法讀取 | PARTIAL：存在但版本待人工確認（Win11 內建預期，未證實） |
| T5 可寫路徑 | LocalAppData、Desktop 可寫 | PASS（範圍僅此二處；程式資料夾另列手動項 C） |
| T7 Gemini HTTPS 連通性 | **404**（僅連通性檢查，未送資料） | **NOT VERIFIED**：未達「可連通」；可能為代理／憑證／主機層阻擋，公司機實際呼叫仍未證實 |
| T8 DPAPI CurrentUser 往返 | **FAILED**（找不到 `Security.Cryptography.ProtectedData`） | **NOT VERIFIED**：疑為報告腳本之 PowerShell 版本問題；產品路徑（.NET 內建）未測，需另驗 |
| T9 監聽埠 | 列出系統既有服務；產品主程序無入站監聽 | PARTIAL：只涵蓋主程序 TCP；子程序與 UDP 未涵蓋（`L0/README.md` 明載） |
| 系統 | Windows 10.0.26100.9711、一般辦公室帳戶、非管理員 | PASS（與零安裝部署一致） |

## 3. 仍未驗證（**禁止填 PASS**）

- 手動項 A：公司機是否允許未簽章 EXE（AppLocker／SmartScreen／白名單）——EXE 已運行屬實證支持，但政策面（誰允許、是否例外）仍未取得。
- 手動項 B：公司機 Word 是否正常開啟 `.docx`（Word 實機開檔、另存）。
- 手動項 C：預定程式資料夾是否可寫。
- 手動項 D：是否有 USB 或內部共用資料夾可搬入程式。
- DPAPI 於公司機的實際往返（產品路徑）。
- WebView2 Runtime 版本（僅目錄存在）。
- 公司機 Gemini 實際呼叫（T7 為 404；連通性未證實）。
- 子程序／UDP 監聽與冷啟動、記憶體等 v8 L0 其餘檢查項。

## 4. 部署約束（工程必須遵守）

1. **零安裝**：交付為 self-contained 資料夾版（`dotnet publish -c Release -r win-x64 --self-contained true`）；不得要求系統安裝 .NET、WebView2 或任何元件（WebView2 依 Win11 內建）。
2. **無入站監聽**：產品不得開本機 HTTP 服務；UI 僅載入隨程式發行的本機 HTML。
3. **出站白名單**：僅 `generativelanguage.googleapis.com` 與 `integrate.api.nvidia.com`；新端點一律過 CN 域名／服務禁令檢查。
4. **資料位置**：預設 `%LOCALAPPDATA%`；不得將公司機任何路徑當作真實案件儲存政策（正式資料位置政策未定）。
5. **授權邊界**：AI 外傳已核准（事實 4）；真實案件文字仍必須經 Privacy Gateway 全鏈路（假名化、預覽、政策判定、精確還原）。

## 5. 對關卡與計畫的影響

- L0 關卡維持 **PARTIAL**：EXE 執行已達 RUNTIME（事實 1），但其餘手動項與 DPAPI／WebView2／Gemini 公司機實測仍待回傳（第 3 節）。
- 零安裝與無入站監聽列入 E2E 驗收（票 07），本紀錄為其部署前提之依據。
- AI 外傳核准範圍見 `APPROVAL_RECORD_2026-11-11.md`；ApprovalBaseline 待補欄位為使用者待辦。
