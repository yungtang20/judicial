# 案件管理系統｜Windows 安全流程測試版

此目錄是與原 `judicial3-product/` **完全隔離**的可操作原型。它不會修改舊版主線或搬移任何資料。

## 現階段可操作

- 新建案件與本機儲存，逐案隔離。
- 13 欄人物資料表；移送書號由案件統一控制，人物表僅顯示共用值。
- 點選人物後，在下方直接編輯此人的案情說明。
- 去識別化左右對照：已知人物固定代稱、身分證／電話／電子郵件及人物資料所載地址的初步遮蔽。
- 已處理文字顯示黃色底色；手動圈選漏抓項目，可記住本案替換並再次標黃。
- 右側人工修改若是單一、可安全辨識的替換，可按「記住單一手動修改」建立本案修正規則；多處或不明修改不盲目學習。
- 人工勾選覆核、按「核准本次內容」，才產生單次核准票據；修改後立即失效。
- 「模擬傳送」只驗證核准票據，沒有連網或外部 AI 呼叫。

## 明確未完成的功能

**不得使用真實案件資料。** 此版本不是可以用於偵查作業的正式產品，也未完成司法分析、智慧問句、筆錄 Word、條陳或真實外送的授權政策。它不是零漏抓去識別化工具，暱稱／未登錄人名／銀行帳號／特殊識別資訊可能未被偵測。尚未整合 Dr.Legal 或第三方 GitHub 專案程式碼，僅以其設計需求作參考。

本機測試資料儲存在 `%LOCALAPPDATA%\Judicial3-Preview\cases.json`。這是**未加密的虛構測試資料**，與正式案件資料必須隔離。重新安裝前請自行備份需要的虛構測試紀錄。

## Windows 測試方法

在本分支 GitHub 的 **Actions → case-manager-preview-windows** 找到成功執行的 Workflow，點選 **Artifacts → CaseManagerPreview-win-x64** 下載 ZIP，解壓縮後啟動 `CaseManagerPreview.exe`。

本版採 .NET 10 WinForms 並由 Windows GitHub Actions 編譯成自帶執行環境的 win-x64 發行包，不要求安裝 .NET SDK；若電腦有機關資安軟體，仍可能需要授權執行。

## 驗證與範圍

- `dotnet run --project case-manager-preview/tests/PrivacyChecks.csproj` 在 CI 執行，不連線到外部 AI。
- `dotnet publish case-manager-preview/CaseManagerPreview.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -o dist` 產出 Windows 測試程式。
- CI 產物附 `SHA256SUMS.txt` 供下載後比對。
- 較完整的 judicial3 舊版在 `judicial3-product/`；此次未刪除任何既有資料或歷史紀錄。
