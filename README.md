# 案件管理系統與事實罪名比對工具

此倉庫的正式產品為單一桌面程式：

- **案件管理系統**：C# Windows 桌面程式，用於整理虛構案件、追蹤法源與事證、分析構成要件，以及準備問句和條陳草稿。

> 2026-12-11 退役紀錄：JavaScript 規則引擎與靜態網站原型（`01_規則/`、`02_網站/` 等）及
> `case-manager-preview/` 第二套原型已依稽核刪除，見 `docs/audit-20261211/DELETION_MANIFEST.md`。
> GitHub Pages 公開測試站隨之退役（`render.yaml` 已移除）。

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

### 本機法律技能 provider 設定（選用）

離線研究需要本機啟動 provider（ADR-0013）：產品不內嵌法律技能，透過 MCP adapter 調用
sibling repo `legal-skills/`。未設定時 `research.run` 會回報
`LEGAL_SKILL_PROVIDER_NOT_CONFIGURED`，不會讀取其他法源目錄。
主程式要求 provider 回報的 `serverInfo.version` 為 0.1.x；版本不相容或未回報版本時
離線研究會 fail-closed 並回報 `LEGAL_SKILL_PROVIDER_VERSION_INCOMPATIBLE`，
請更新 legal-skills 至 0.1.x 後重啟。
條文查詢（`research.law-lookup`）另需先以 provider 的 `law-import` 匯入 MOJ 快照，
並設定 `JUDICIAL3_LEGAL_SNAPSHOT_FILE` 指向快照檔後重啟。

```powershell
# 1) 建立 provider 執行環境（Python 3.10+；先決條件：本機已有 legal-skills checkout，
#    於 D:\工作用\legal-skills，junction：D:\工作用\datasys）
python -m venv .local\dev-venv
.\.local\dev-venv\Scripts\python.exe -m pip install -e ".\legal-skills-taiwan[test]"

# 2) 設定使用者環境變數後完全重啟桌面程式
setx JUDICIAL3_LEGAL_MCP_FILE "D:\工作用\legal-skills\.local\dev-venv\Scripts\python.exe"
setx JUDICIAL3_LEGAL_MCP_ARGS "-m legal_skills_taiwan.cli mcp-serve"
setx JUDICIAL3_LEGAL_MCP_WORKDIR "D:\工作用\legal-skills\legal-skills-taiwan"
```

注意：provider 含 NC-ND 技能內容，僅供本機限定使用，不得隨產品散布（ADR-0002）；
法律結論仍為 `WITHHELD`，離線研究僅處理虛構合成資料。

## 事實→元件→罪名比對工具（已退役）

JavaScript 規則引擎、罪章資料與靜態網站原型已於 2026-12-11 依稽核退役刪除
（`01_規則/`、`00_資料/`、`02_評測/`、`02_網站/`、`03_轉換工具/`、根 `index.html` 與 `render.yaml`），
見 `docs/audit-20261211/DELETION_MANIFEST.md`。功能由桌面產品 `judicial3-product/` 承接；
歷史證據保留於 git 歷史與 `product/evidence/`。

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
