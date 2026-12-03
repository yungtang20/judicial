# 案件管理系統

**「案件管理系統」是本專案唯一正式名稱。** 本專案是開發中的 Windows 桌面程式，目標是協助承辦人整理臺灣刑事案件資料、檢視法律分析依據，並準備詢問問句。系統不代替承辦人認定事實、作成法律結論或決定偵查處置。

> **命名決議（2026-11-18）**：文件標題、介面、交接資料、工作票及後續對外溝通統一稱為「案件管理系統」，不再將舊開發代號作為產品名稱。舊版程式內的目錄、C# 命名空間、可執行檔、環境變數及 GitHub 路徑屬相容性識別字，須另以可驗證的遷移逐項更名；不可直接全文替換、重命名原檔或覆寫資料庫。

> **僅限虛構資料測試。** 本專案尚未完成法律品質、資料外傳安全及公司環境驗收，不得輸入或處理真實案件，也不得宣稱已完成正式產品驗收。
>
> 倉庫包含機關文件與欄位範本，應維持 private。從最新版本移除檔案不會抹除 Git 歷史。

## 產品方向

優先完成一條可追溯的案件分析流程：

1. 輸入並保存虛構案情。
2. 提出候選罪名與逐項構成要件分析。
3. 對照事實、證據及來源，列出尚待查證的事項。
4. 產生問句草稿，經人工審查後記錄回答並視回答追問。
5. 檢查未完成的調查事項及來源版本。

第一個驗證主題是詐欺案件，同時涵蓋可能不成立及證據不足的反例。法律要件須能追溯至經核對的法源版本；模型不得把未知事實當成已證實，也不得虛構法條、證據或回答。

## 目前已提交版本

**主線更新（2026-11-17）：** `main` 已快轉納入 [`case-manager-preview/`](case-manager-preview/) Windows 案件管理測試介面。此獨立原型可操作人物表、去識別化人工補漏、司法分析與問句草稿、純文字條陳、資料夾與備份；詳細限制與下載步驟請閱讀 [測試版 README](case-manager-preview/README.md)。可從 [GitHub Actions 的 case-manager-preview-windows](../../actions/workflows/case-manager-preview-windows.yml) 下載最新成功編譯的 Windows ZIP。

**注意：** `case-manager-preview/` 尚未正式整合 `judicial3-product/` 的 SQLite 與 AI Gateway，外部 AI 僅提供不連網模擬操作；WORD 匯出是非正式問答草稿，不能視為已完成法定警詢筆錄。兩者均僅限虛構資料測試。原始主線可由 `archive/main-before-rebuild-20261117` 追溯。

主要程式在 [`judicial3-product/`](judicial3-product/)，採 C#、.NET 10、WinForms、WebView2 與 SQLite。既有程式包含案件建立、來源追加、草稿審查、來源變更後的 STALE 標記、備份與還原，以及 AI 分析與問句相關功能。

目前 `main` **尚未完成**本專案要求的逐次 AI 外傳確認流程。既有版本包含同案同類別授權記帳；不得據此認為每次外傳都已逐次確認。正式的法源版本追溯、動態追問及偵查品質檢查也尚未完成端到端驗收。

條陳以純文字編輯與複製為主。正式公文書須使用經核定的範本流程，不與條陳草稿混同。

## 外傳與人工審查

目標流程是在機關授權的用途及供應商範圍內，先在本機去識別化，顯示本次實際外傳內容，取得使用者明確確認，再核對內容及案件版本後送出。每次外傳都須重新確認；曾經確認同一案件或資料類別，不構成自動放行。

AI 分析、問句與追問均為草稿。案件資料、引用及法律評價須由具權限的人員查核；自動化測試通過不等於法律品質或安全驗收通過。

## 建置與測試

需要 Windows、.NET 10 SDK 及 WebView2 Runtime。以下命令從 `judicial3-product/` 執行：

```powershell
dotnet restore Judicial3.sln
dotnet build Judicial3.sln -c Release --no-restore
dotnet test Judicial3.sln -c Release --no-build
```

發布桌面測試版：

```powershell
dotnet publish src/Judicial3.Desktop/Judicial3.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/desktop
.\artifacts\desktop\Judicial3.Desktop.exe
```

開發測試可用 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定隔離的資料夾。不要使用正式案件資料或正式密鑰進行開發測試。公司環境、實際桌面操作及人工法律品質仍須另行驗證。

## 倉庫目錄

| 路徑 | 內容 |
| --- | --- |
| [`GOAL.md`](GOAL.md) | 整體自主目標、G01–G12、GATE-01–12 與三層驗收 |
| [`PROGRESS.json`](PROGRESS.json) | 目標層目前狀態、下一單元與阻擋 |
| [`judicial3-product/src/`](judicial3-product/src/) | 桌面介面、應用層、領域模型、SQLite、AI 與隱私處理 |
| [`judicial3-product/tests/`](judicial3-product/tests/) | 產品自動化測試 |
| [`judicial3-product/tools/`](judicial3-product/tools/) | 建置、來源、備份還原及桌面驗證工具 |
| [`judicial3-product/evaluation/`](judicial3-product/evaluation/) | 虛構案例、評分資料與評測管線 |
| [`judicial3-product/CONTRACTS.md`](judicial3-product/CONTRACTS.md) | 跨層整合契約與限制 |
| [`L0/`](L0/) | 公司電腦可行性測試工具；不代表公司端驗收通過 |
| [`judicial3_goal_v1.1/`](judicial3_goal_v1.1/) | 法律智慧功能目標與研究資料 |

根目錄另保留偵查手冊、表單及筆錄例稿等需求參考資料。測試證據與暫存檔不再納入最新版本；過去的提交歷史仍可能包含這些檔案。
