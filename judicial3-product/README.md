# judicial3 開發測試版

此專案仍在開發中，**僅限虛構資料**。已有案件建立、原始來源追加、Gemini／NVIDIA 出站整合（`Program.cs`，含 `GeminiClientTests`）、假名化出站預覽、人工輸入分析與 STALE 測試；尚無完整 Privacy Gateway 政策流程、詢問筆錄、正式 Word 範本或完整案件作業。不得用於真實案件，也不能稱為完成的 MVP。

## 建置與桌面操作

需要 Windows、.NET 10 SDK 及 WebView2 Runtime。在專案根目錄執行：

```powershell
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

使用者介面僅載入隨程式發行的本機 HTML，沒有提供本機 HTTP 服務。選擇「建立案件」並僅輸入虛構資料；分析與問句出站均先顯示實際內容供人工確認。桌面案件路徑目前以真實案件立場檢查，因核准範圍尚未設定而阻擋；虛構連線測試另走獨立路徑。AI 輸出皆為草稿，不聲稱分析內容經法律驗證。

預設測試資料路徑為 `%LOCALAPPDATA%\Judicial3-Development`，與 L0 路徑分離；不應放置真實案件。啟動時若已有未知或不支援版本的資料庫，程式不會自動覆寫或遷移。開發測試可透過 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定獨立資料夾；此開發用途設定不是正式產品的資料位置政策。

## 離線詐欺／債務研究

在「AI分析與覆核」頁籤選擇問句對象，然後按「產生離線研究草稿」。程式會從最新案情產生詐欺／債務候選、構成要件、未驗證的正反主張、證據缺口與問句草稿。這條路徑不呼叫 AI Provider，也不開啟網路連線。

`research.run` 依序呼叫 `CaseApplication.RunOfflineResearch`、`FraudDebtAnalyzer`、`QuestionPlanner` 與既有 SQLite 儲存。離線流程只使用 `PublicSourceCatalog` 的公開法源；既有 AI manifest 與 AI 流程是另一個載入器，全域整併仍列 GAP-042。法源版本、項次或快照不足時標為未核驗，法律結論一律 `WITHHELD`。

問句保存為人工 `Draft`，每批 1 至 12 題，並記錄要件、法源與審查狀態。關閉程式後可重開同案讀回；追加案情後，舊分析與關聯問句會標為 `STALE`。這些操作只允許虛構案件與隔離資料目錄，不是法律審查或正式勤務功能。

同頁「證據事件與局部失效」可追加虛構證據的新增、撤回或修改事件。事件會保存要件關聯與影響原因，只讓可解析離線研究 run 的關聯分析與問句轉為 `STALE`；其他格式明確列為未評估，不猜測全案失效，也不改變證明力或法律結論。

「詢問與筆錄」頁籤的「AI 生成問句草稿」按鈕使用與分析相同的外傳預覽及單次確認流程。取消預覽不會產生 AI 問句；目前環境未執行 live Provider 驗收。

同頁的程序受理與警權篩檢表單只處理虛構狀態，不落庫、不外傳。輸出固定 `RESEARCH_ONLY`、`HUMAN_REVIEW_REQUIRED`、`NOT_PERMITTED`，用於列出人工覆核檢查點，不判定程序合法性或准許勤務處置。

使用下列命令驗證正式桌面入口。`--evidence` 必須指定新的輸出檔，程式會保存畫面與唯讀 SQLite 交叉證據：

```powershell
dotnet run --project tools/Judicial3.UiHarness -c Release -- --offline-research-e2e --exe .\src\Judicial3.Desktop\bin\Release\net10.0-windows\Judicial3.Desktop.exe --evidence "$env:TEMP\judicial3-offline-research-unique.json"
```

目前全方案測試為 573 項，桌面 UI 靜態測試為 12 項。GATE-09 仍為 `PARTIAL`，尚缺非實作者的獨立契約審查與全域法源權威決策。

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

第一個命令以虛構案建立資料、建立產品備份、還原到另一個空資料夾，逐項比對 `integrity_check`、`foreign_key_check`、備份與還原檔的 SHA-256、每個文件版本的 SHA-256，並驗證原案件目錄零變動與還原後的資料關係。第二個命令檢查 self-contained 發行包、WebView2 與主程序監聽；其 DPAPI 往返步驟仍基於舊版持久化 Key 設計，不適用目前僅在記憶體暫存 Key 的桌面程式，尚未更新或重新驗證。

## 已知限制

- 公司端 L0、機關外傳核准範圍、B0/G0 專家評測、UI v1.4 原件及正式受理／破獲 Word 範本仍須取得對應證據。
- 開啟 v2 測試資料庫時會依既有遷移鏈（v2→v3→…→v20，每步先寫一份遷移前備份）升級至目前 schema v20；正式資料遷移與公司實機驗收仍未完成。早期錯誤版本已建立的 v6 缺表資料庫不在本次自動補建範圍。
- 備份還原只接受本程式產生的備份檔名（解析到資料資料夾的 `backups/`），或以原生檔案對話框挑選的外部備份檔；還原目標資料夾一律由原生資料夾對話框選擇，還原只寫入該空資料夾，不會覆蓋目前資料庫。驗證方式見 `tools/verify-backup-restore.ps1`。
- WebView2 的 WPF 參考已在套件注入後排除，桌面與架構測試建置不再產生 `MSB3277`；公司環境驗證仍未完成。
- 官方法規快照（`Judicial3.Legal.Sources.LawSnapshot`／`LawRefresh`／`LawImpact`）只有程式庫與離線測試，尚未介接 Application／Desktop，也未對官方端點實測；匯入結果固定 `IMPORTED_NOT_LEGALLY_REVIEWED`，事件日適用性固定 `NOT_VERIFIED`，影響清單只供人工分流、不宣告規則變更。`LawHistory` 只驗證呼叫端提供的官方回應；`ImpactTargetRegistry` 已補警權檢查點並由測試核對，其餘模組仍須逐項核對。
- 詐欺／債務離線研究已接入 Desktop，其他警政程序與案類尚未接入。警政結果固定 `RESEARCH_ONLY`／`NOT_PERMITTED`，分析候選與法律結論固定 `WITHHELD`，問句為 `UNAPPROVED_RESEARCH_DRAFT`。Python golden fixture 逐欄對照與法律審查均未完成。
- AI 產出的分析與問句皆為草稿，須人工確認。元素級分析可儲存來源引文座標，但尚未連結已核驗的法源版本；動態追問已可在詢問頁籤產生、審查、回答與結束，草稿固定 `WITHHELD`、回答僅為未驗證陳述，法律適切性審查尚未完成；偵查品質檢查尚未打通。
- API Key 僅留在目前程式行程的記憶體中，重啟後需重新輸入；既有本機密鑰檔不會自動讀取或刪除。連線測試與案件出站都須逐次預覽並確認；真實案件缺少已核實的授權範圍時仍會阻擋。
- 預覽中的自動假名化僅涵蓋已登錄姓名，未登錄姓名、聯絡方式及其他可識別資訊可能仍在外傳內容；人工必須檢視全文，系統不保證完整去識別化。AI 操作失敗時只丟棄仍為 Pending 的紀錄；若無法確認其狀態，介面會提示檢查本機資料。
- 評測管線對新的 product 分析使用元素級契約；歷史離線重算預設保留舊版契約。契約通過不代表法律品質已獲人工驗收。
  離線重算會保留原 summary 記載且無原始輸出的 provider 失敗；候選多數決包含不合格輸出時僅供診斷，合格樣本不足三份不得用於鎖版。
  重算時原始模型或實際 prompt 雜湊缺失、被重新標記或未核實，鎖版檢查會拒收；問句 prompt 尚未記錄逐案雜湊，因此問句評測目前不能通過此閘門。案例、法源及評分版本仍須另行核對，閘門通過不代表兩份證據已完成可比性或法律品質驗證。
  重算時會核對原始任務及每份 raw 輸出的完整 SHA-256；舊紀錄若只有截短雜湊、缺少紀錄或檔案不符，仍可供診斷，但不得作為鎖版證據。無 raw 的歷史 provider 失敗仍分開計入失敗次數，不算重算的 raw 檔數。
  `GOLD_CASES_v0.2.json` 同時記載核定狀態與待人工核對法源等歷史文字；`APPROVAL_RECORD_2026-11-11.md` 記有業務核定。業務核定不等於各法源已逐條查證，應保留衝突並逐項核實，不得只憑單一狀態欄推論。
  既有 v1.1 的條號比對不檢查法規名稱及項次，可能對不同候選重複命中；保留歷史尺規供重算，不把其數字當作法律正確率。
