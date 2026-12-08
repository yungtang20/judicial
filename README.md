# 案件管理系統與事實罪名比對工具

此倉庫包含兩個獨立的臺灣法律研究原型：

- **案件管理系統**：C# Windows 桌面程式，用於整理虛構案件、追蹤法源與事證、分析構成要件，以及準備問句和條陳草稿。
- **事實→元件→罪名比對工具**：JavaScript 規則引擎與靜態網站，用於執行 17 層案件比對流程並產生問句。

兩個原型目前不是同一條產品管線，也不共用資料庫或執行環境。

> **僅限虛構資料測試。** 本倉庫尚未完成正式法律品質、資料外傳安全及機關環境驗收。不得輸入真實案件、個資或密鑰，也不得把輸出直接當成法律結論、正式筆錄或偵查處置依據。

## 案件管理系統

主要程式位於 [`judicial3-product/`](judicial3-product/)，採用 C#、.NET 10、WinForms、WebView2 與 SQLite。

現有功能包括：

- 建立案件、追加來源，並在來源變更後標記過期分析。
- 保存候選罪名、構成要件、核心爭點、證據缺口及法源連結。
- 產生問句與追問草稿，記錄回答及人工審查結果。
- 透過 AI Gateway 與 Privacy Gateway 處理外傳邊界。
- 編輯純文字條陳，以及備份和還原案件資料。

法律分析、問句與條陳都是草稿。具權限的人員仍須核對事實、法源版本、引用及程序要求。自動化測試通過不代表法律品質、安全或正式勤務驗收通過。

### 建置與測試

需要 Windows、.NET 10 SDK 及 WebView2 Runtime。從 `judicial3-product/` 執行：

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

開發測試可用 `JUDICIAL3_DEV_DATA_DIRECTORY` 指定隔離資料夾。不要使用正式案件資料或正式密鑰。

## 事實→元件→罪名比對工具

規則引擎位於 [`01_規則/`](01_規則/)，罪章資料位於 [`00_資料/`](00_資料/)，測試案例位於 [`02_評測/`](02_評測/)。

引擎執行案件切分、身分判定、案件分流、構成要件比對、競合處理及問句產生。靜態網站以關鍵詞建立研究用元件狀態，規則引擎負責後續比對；專用問句與離線通用問句都在本機產生，不需設定 LLM。獨立的 `llm_generator.js` 仍需自行設定供應商，不屬於靜態網站的必要流程，也不能視為已完成雲端整合。

從倉庫根目錄執行：

```bash
# 檢查資料完整性
node 03_轉換工具/check.js

# 執行規則測試
node 02_評測/test.js

# 執行問句完整性測試
node 02_評測/question_test.js

# 比對瀏覽器與 Node 的規則及問句輸出
node 02_評測/browser-contract-test.js

# 執行問句審計
node 01_規則/audit.js

# 對指定虛構案例執行整合流程
node 01_規則/integration.js 02_評測/cases/S14-INPUT-TE-001.json
```

靜態網站入口是 [`02_網站/index.html`](02_網站/index.html)，公開測試網址為 <https://yungtang20.github.io/judicial/>。網站與 Node 共用同一份規則及問句引擎，只接受虛構資料，候選與問句都是研究草稿。GitHub Pages 從 `main` 根目錄發布；[`render.yaml`](render.yaml) 保留 Render 部署設定及同源 CSP、隱私與安全標頭，GitHub Pages 不套用這些自訂標頭。兩種託管都不包含 Windows 桌面程式。

## 其他目錄

| 路徑 | 內容 |
| --- | --- |
| [`GOAL.md`](GOAL.md) | 整體自主目標、G01–G12、GATE-01–12 與三層驗收 |
| [`PROGRESS.json`](PROGRESS.json) | 目標層目前狀態、下一單元與阻擋 |
| [`judicial3-product/src/`](judicial3-product/src/) | 桌面介面、應用層、領域模型、SQLite、AI 與隱私處理 |
| [`judicial3-product/tests/`](judicial3-product/tests/) | 產品自動化測試 |
| [`judicial3-product/tools/`](judicial3-product/tools/) | 建置、來源、備份還原及桌面驗證工具 |
| [`judicial3-product/evaluation/`](judicial3-product/evaluation/) | 虛構案例、評分資料與評測管線 |
| [`judicial3-product/CONTRACTS.md`](judicial3-product/CONTRACTS.md) | 跨層整合契約與限制 |
| [`case-manager-preview/`](case-manager-preview/) | 獨立 Windows 案件管理測試介面，尚未整合主程式的 SQLite 與 AI Gateway |
| [`legal-skill/`](legal-skill/) | 主程式使用的法律 Skill、公開法源目錄及來源雜湊 |
| [`Legal-Skills-Taiwan/`](Legal-Skills-Taiwan/) | 臺灣法律 Skill 在地化研究與評測資料 |
| [`docs/`](docs/) | 架構決策與整合文件 |
| [`product/`](product/) | 產品規格、驗收矩陣及研究證據 |
| [`L0/`](L0/) | 公司電腦可行性測試工具，不代表公司端驗收通過 |
| [`judicial3_goal_v1.1/`](judicial3_goal_v1.1/) | 法律智慧功能目標與研究資料 |

根目錄的偵查手冊、表單及筆錄例稿用於需求與格式參考。使用前須確認文件版本與授權，不得把例稿內容直接視為現行法律標準。

## 外傳與交付限制

目標流程是在授權用途及供應商範圍內，先於本機去識別化，顯示實際外傳內容，取得使用者明確確認，再核對案件版本後送出。每次外傳都須重新確認。

目前不得宣稱以下事項已完成：

- 正式法律審查或具權人員簽認。
- 真實案件的端到端驗收。
- 公司電腦與機關環境驗收。
- 兩個原型之間的資料契約與產品整合。
