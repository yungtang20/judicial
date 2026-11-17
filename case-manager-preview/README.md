# 案件管理系統｜Windows 工作流程測試版（2026-11-17）

本資料夾是與原 `judicial3-product/` 隔離的、**僅供虛構資料使用**的 WinForms 原型；沒有刪除或覆蓋主線程式。狀態為 **PARTIAL / NOT PRODUCTION READY**。

## 目前可操作

- 建立多件案件、本機 JSON 保存；編輯人物總表、個別人物案情及共用移送書號。
- 人物與案情的去識別化左右對照，黃色顯示已處理文字；手動補抓漏掉的文字；本案修正結果可重用。
- 出站預覽人工核對、逐次核准、修改後核准失效；「模擬傳送」不連線外部 AI。
- 司法分析的候選罪名總覽與逐項構成要件表：可輸入支持／反對／缺少證據、原始引文、出處和評估理由；確認前做基本欄位檢查。**目前沒有 AI 法律分析**。
- 人物、角色與場次區分的筆錄問答草稿，支援追問、刪除、標示「本案相關／案外陳述」、實際提問狀態；可標記其他同事製作，人工保存原文摘錄與來源。
- 筆錄草稿標記完成後，可選「下一份」或「整合條陳」，沒有 Word 也不阻擋條陳製作。
- 受理／破獲條陳分開整合、編輯、確認版本、保留確認歷史、複製文字；不產生 Word，不列印。案外陳述不自動納入。
- 以唯讀方式掃描指定案件資料夾中符合檔名的 PDF，顯示是否存在及可開啟；不解析內容，不使用 OCR。
- 封存後唯讀；可解除封存。只有已封存的案件可以刪除**本機管理記錄**，不刪實體 Word/PDF。

## 重要限制（不得用於真實案件）

1. 去識別化目前僅為初步規則，對未登錄姓名、地址變體、帳戶等仍可能漏判。沒有零漏抓保證。
2. **正式筆錄 Word 模板及產製流程尚未實作**。本版「筆錄完成」僅是測試資料中的人工狀態，**不是正式筆錄製作／簽名／核可**。
3. AI 罪名分析、智慧問句生成、法規來源與日期查核、真實外部 AI 出站政策、資料備份及版本遷移尚未整合。
4. 本版依據虛構資料建立本機未加密 `%LOCALAPPDATA%\Judicial3-Preview\cases.json`，禁止放入實際案件個資。
5. 存卷檢查只依檔案名稱及可讀性，不驗證 PDF 內容合法性，未實作初次 PDF 正式命名／資料夾同步及多案碰撞策略。
6. 已建立的舊版專案 `judicial3-product/` 有其他核心功能，但尚未與此獨立 UI 整合；不得稱為完整產品。
7. 無公司實機或法律專家正式驗收，GitHub CI 綠燈僅代表指定程式編譯與單元／回歸測試通過。

## 安裝與核對

開啟 [GitHub Actions｜case-manager-preview-windows](https://github.com/yungtang20/judicial1/actions/workflows/case-manager-preview-windows.yml)，選擇最新**成功**執行，下載 Artifacts 的 `CaseManagerPreview-win-x64` ZIP，解壓縮後啟動 `CaseManagerPreview.exe`。若不同編譯流程同時執行，請檢查其 commit 是否為此開發分支最新版本。

需 Windows x64；發行包為 .NET 10 自帶執行環境版本。執行之前可比對 ZIP 內 `SHA256SUMS.txt`；不可在工作場所未核准的環境直接使用測試程式。

## 自動驗證

CI 在 Windows 上執行本機去識別化及工作流程檢查：

```powershell
dotnet run --project case-manager-preview/tests/PrivacyChecks.csproj -c Release
dotnet publish case-manager-preview/CaseManagerPreview.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -o dist
```

仍缺 WinForms 圖形操作 E2E 測試。要取得可投入勤務使用的完整版，需要逐項補齊正式 Word 模板、案件資料政策、真實 AI Gateway 以及公司實機／業務驗收，不得以測試版代替。
