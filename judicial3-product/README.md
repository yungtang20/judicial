# judicial3 開發測試版

此專案仍在開發中，**僅限虛構資料**。已有案件建立、原始來源追加、Gemini／NVIDIA／Agnes 出站整合（`Program.cs`，含 `GeminiClientTests`）、假名化出站預覽、人工輸入分析與 STALE 測試；尚無完整 Privacy Gateway 政策流程、詢問筆錄、正式 Word 範本或完整案件作業。不得用於真實案件，也不能稱為完成的 MVP。

## 建置與桌面操作

需要 Windows、.NET 10 SDK 及 WebView2 Runtime。在專案根目錄執行：

```powershell
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

使用者介面僅載入隨程式發行的本機 HTML，沒有提供本機 HTTP 服務。選擇「建立案件」並僅輸入虛構資料；分析與問句出站均先顯示實際內容供人工確認。桌面案件路徑目前以真實案件立場檢查，因核准範圍尚未設定而阻擋；虛構連線測試另走獨立路徑。AI 輸出皆為草稿，不聲稱分析內容經法律驗證。

預設測試資料路徑為 `%LOCALAPPDATA%\Judicial3-Development`，與 L0 路徑分離；不應放置真實案件。啟動時若已有未知或不支援版本的資料庫，程式不會自動覆寫或遷移。開發測試可透過 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定獨立資料夾；此開發用途設定不是正式產品的資料位置政策。

## 離線候選研究

在「AI分析與覆核」頁籤選擇候選、問句對象，以及選填的行為與程序時間，並分開勾選來源實際涉及的事實與證據要件，然後按「產生離線研究草稿」。至少須勾選一項，未勾選保持未知，程式不得由候選反推全部事實。程式會產生匹配數、匹配比例、範圍、構成要件、未驗證的正反主張、證據缺口與問句草稿。這條路徑不呼叫 AI Provider，也不開啟網路連線，不從自由文字猜測罪名。

`research.run` 依序呼叫 `CaseApplication.RunOfflineResearch`、`FraudDebtAnalyzer`、`CandidateSelection`、`QuestionPlanner` 與既有 SQLite 儲存。`LegalSourceAuthority` 統一解析 manifest，Desktop 發布包包含公開目錄與原始快照；缺 raw、雜湊不符、版本或項次不足時均明確標示。行為、程序、分析時間分開保存，行為時適用與法律結論一律維持未核驗／`WITHHELD`。

同一頁的「證據變更失效評估」可選擇既有 run，輸入證據 ID 與新增／撤回／修改類型，顯示待重算的要件、候選與問句範圍，並保存 append-only 事件 ID。此功能不改寫原分析，也不會把陳述轉為已證實事實。

問句保存為人工 `Draft`，每批 1 至 12 題，並記錄要件、法源與審查狀態。關閉程式後可重開同案讀回；追加案情後，舊分析與關聯問句會標為 `STALE`。這些操作只允許虛構案件與隔離資料目錄，不是法律審查或正式勤務功能。

使用下列命令驗證正式桌面入口。`--evidence` 必須指定新的輸出檔，程式會保存畫面與唯讀 SQLite 交叉證據：

```powershell
dotnet run --project tools/Judicial3.UiHarness -c Release -- --offline-research-e2e --exe .\src\Judicial3.Desktop\bin\Release\net10.0-windows\Judicial3.Desktop.exe --evidence "$env:TEMP\judicial3-offline-research-unique.json"
```

目前全方案測試基線為 655 項，Node UI 測試為 20 項；另有離線評測與正式發布包 E2E。GATE-09 仍需非實作者獨立契約審查，法律、公司端與 Provider Gate 不因測試數增加而自動通過。

## 可重跑驗證

```powershell
dotnet test tests/Judicial3.Domain.Tests/Judicial3.Domain.Tests.csproj
dotnet test tests/Judicial3.Storage.Tests/Judicial3.Storage.Tests.csproj
dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\reception-brief-v1.docx reception-brief
dotnet run --project tools/Judicial3.TemplateCheck -- .\templates\indictment-brief-v1.docx indictment-brief
pwsh -NoProfile -File tools/check-desktop.ps1 -ExePath .\artifacts\desktop\Judicial3.Desktop.exe
pwsh -NoProfile -File tools/verify.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-evidence-unique"
```

最後一個命令要求證據目錄不存在，執行 xUnit 並產生 TRX 與需求追溯 JSON。`PARTIAL` 代表只連結部分子行為；所有 v8 驗收項目仍維持 NOT VERIFIED，測試通過不構成業務或安全核准。兩個 TemplateCheck 命令只檢查實體 DOCX 的技術結構，不代表公司 Word 開啟、另存或正式範本驗收通過。UI 腳本使用獨立虛構資料庫並列印其位置；它不檢查 Gemini、Word、備份或其他未實作功能。

可用 `dotnet run --project tools/Judicial3.SourceCheck -- <尚不存在的測試資料庫路徑>` 重跑來源追加、跨案隔離、重開與過期版本拒絕的合成資料檢查；此命令會建立指定的新檔案，不覆寫現有檔。
`tools/check-desktop.ps1` 與 UI harness 偵測到既有 `Judicial3.Desktop` 程序時會拒絕啟動，不會終止該程序。已建置 UI harness 後，可用 `pwsh -File tests/desktop-process-isolation.ps1 -DesktopExe <桌面程式路徑> -HarnessDll <UI-harness-DLL路徑>` 重跑程序隔離負例；測試只關閉自己啟動的虛構資料程序。此保護不涵蓋 `verify-zero-install.ps1`：該腳本可能終止同一發行包的既有程序，且預設會移除自行建立的暫存發行包。

備份還原與零安裝（self-contained 資料夾版）另有兩支可重跑腳本，兩者都要求證據目錄不存在，並把證據（JSON、SHA-256 清單、log）寫在指定目錄：

```powershell
pwsh -NoProfile -File tools/verify-backup-restore.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-restore-evidence-unique"
pwsh -NoProfile -File tools/verify-zero-install.ps1 -Dotnet dotnet -EvidenceDirectory "$env:TEMP\judicial3-zero-install-evidence-unique" -KeepPublishedFolder
```

第一個命令以虛構案建立資料、建立產品備份、還原到另一個空資料夾，逐項比對 `integrity_check`、`foreign_key_check`、備份與還原檔的 SHA-256、每個文件版本的 SHA-256，並驗證原案件目錄零變動與還原後的資料關係。第二個命令檢查 self-contained 發行包、WebView2 與主程序監聽；密鑰僅暫存於記憶體；零安裝腳本只驗證不會自動載入磁碟密文，記憶體暫存與清除由 Phase3 CDP E2E 驗證。

## 已知限制

- 公司端 L0、機關外傳核准範圍、B0/G0 專家評測、UI v1.4 原件及正式受理／破獲 Word 範本仍須取得對應證據。
- 開啟 v2 測試資料庫時會依既有遷移鏈（v2→v3→…→v21，每步先寫一份遷移前備份）升級至目前 schema v21；正式資料遷移與公司實機驗收仍未完成。早期錯誤版本已建立的 v6 缺表資料庫不在本次自動補建範圍。
- 備份還原只接受本程式產生的備份檔名（解析到資料資料夾的 `backups/`），或以原生檔案對話框挑選的外部備份檔；還原目標資料夾一律由原生資料夾對話框選擇，還原只寫入該空資料夾，不會覆蓋目前資料庫。驗證方式見 `tools/verify-backup-restore.ps1`。
- WebView2 NuGet 參考產生 `MSB3277` 的 WindowsBase 版本衝突警告；尚未完成根因排除與公司環境驗證。
- 官方法規快照（`Judicial3.Legal.Sources.LawSnapshot`／`LawRefresh`／`LawImpact`）已介接 Application／Desktop，並有官方端點取得證據；匯入結果固定 `IMPORTED_NOT_LEGALLY_REVIEWED`，事件日適用性固定 `NOT_VERIFIED`，影響清單只供人工分流、不宣告規則變更。`LawHistory` 只驗證呼叫端提供的官方回應；`ImpactTargetRegistry` 仍須逐案類核對。
- 離線候選研究已接入 Desktop；候選選取、時間分離與證據失效評估均可用虛構案件操作。警政結果固定 `RESEARCH_ONLY`／`NOT_PERMITTED`，分析候選與法律結論固定 `WITHHELD`，問句為 `UNAPPROVED_RESEARCH_DRAFT`。法律審查與公司端驗收仍未完成。
- AI 產出的分析與問句皆為草稿，須人工確認。元素級分析可儲存來源引文座標，但尚未連結已核驗的法源版本；動態追問已可在詢問頁籤產生、審查、回答與結束，草稿固定 `WITHHELD`、回答僅為未驗證陳述，法律適切性審查尚未完成；偵查品質檢查尚未打通。
- API Key 僅留在目前程式行程的記憶體中，重啟後需重新輸入；既有本機密鑰檔不會自動讀取或刪除。連線測試與案件出站都須逐次預覽並確認；真實案件缺少已核實的授權範圍時仍會阻擋。
- 預覽中的自動假名化僅涵蓋已登錄姓名，未登錄姓名、聯絡方式及其他可識別資訊可能仍在外傳內容；人工必須檢視全文，系統不保證完整去識別化。AI 操作失敗時只丟棄仍為 Pending 的紀錄；若無法確認其狀態，介面會提示檢查本機資料。
- 評測管線對新的 product 分析使用元素級契約；歷史離線重算預設保留舊版契約。契約通過不代表法律品質已獲人工驗收。
  離線重算會保留原 summary 記載且無原始輸出的 provider 失敗；候選多數決包含不合格輸出時僅供診斷，合格樣本不足三份不得用於鎖版。
  重算時原始模型或實際 prompt 雜湊缺失、被重新標記或未核實，鎖版檢查會拒收；問句 prompt 尚未記錄逐案雜湊，因此問句評測目前不能通過此閘門。案例、法源及評分版本仍須另行核對，閘門通過不代表兩份證據已完成可比性或法律品質驗證。
  重算時會核對原始任務及每份 raw 輸出的完整 SHA-256；舊紀錄若只有截短雜湊、缺少紀錄或檔案不符，仍可供診斷，但不得作為鎖版證據。無 raw 的歷史 provider 失敗仍分開計入失敗次數，不算重算的 raw 檔數。
  `GOLD_CASES_v0.2.json` 同時記載核定狀態與待人工核對法源等歷史文字；`APPROVAL_RECORD_2026-11-11.md` 記有業務核定。業務核定不等於各法源已逐條查證，應保留衝突並逐項核實，不得只憑單一狀態欄推論。
  既有 v1.1 的條號比對不檢查法規名稱及項次，可能對不同候選重複命中；保留歷史尺規供重算，不把其數字當作法律正確率。
