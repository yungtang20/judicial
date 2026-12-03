# Judicial3 L0 可行性工具

僅供虛構資料驗證，並非正式案件系統；不得輸入或處理真實案件。此工具不代表 v8 的 L0 關卡通過。

## 建置與發行

於本目錄使用 .NET 10 SDK 執行：

```powershell
dotnet restore
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

將整個 `publish` 資料夾移至測試電腦；不得僅複製 EXE。資料寫入 `%LOCALAPPDATA%\Judicial3-L0`；不要將該路徑作為正式案件資料夾。

## 手動檢查

1. 執行 `Judicial3.L0.exe`，按「建立虛構案件」，再按「讀取虛構案件」。
2. 完全關閉程式、重新啟動，再按「讀取虛構案件」，確認資料持續存在。
3. 按「產生並讀取 Word」，記錄顯示的路徑；使用目標電腦 Word 開啟並另存，再人工檢查結果。
4. 按「測試 DPAPI」，檢查目前使用者的測試設定加密、保存及解密。
5. 可用時在原生欄位輸入 Gemini Key、模型，按「測試 Gemini」。僅傳送程式內建虛構字串；Key 不會儲存。HTTP 成功不等於 AI 內容品質通過。
6. 保持第一個程式開啟，再啟動第二個，確認出現已執行提示。
7. 依 v8 在目標機器另行檢查可寫路徑、程式及子程序 TCP/UDP 監聽、網路來源標記、USB／內部共用路徑、冷啟動及記憶體。此工具不能以開發機結果替代公司端實測。

## 產生環境檢查紀錄

在 PowerShell 7 中，指定已存在的報告資料夾：

```powershell
pwsh -NoProfile -File .\check-l0.ps1 -ExePath .\publish\Judicial3.L0.exe -ReportDirectory .
```

報告檢查 EXE 雜湊、程序啟動與主程序 TCP 監聽情形。監聽檢查不涵蓋子程序或 UDP；失敗或無法判定時為 NOT VERIFIED。其餘測試需實際操作並另留證據，報告不會宣稱 PASS。勿在報告放入案件資料或 API Key。
