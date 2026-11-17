# 案件管理系統｜Windows 工作流程測試版

**開發狀態：PARTIAL / NOT PRODUCTION READY。僅准使用虛構資料。**

本程式位於 `case-manager-preview/`，與原來的 `judicial3-product/` 隔離，未刪除或覆蓋 `main`。

## 功能與測試流程

1. 建立案件及人物；上方 Excel 式人物表可逐格編輯，點選人物後在下方填入此人案情。移送書號由全案共用。
2. 在「AI 去識別化／人工覆核」查看原文與實際外送文字對照；自動遮蔽部分含臺灣姓名／身分證／電話／Email／完整道路地址／明確標示的銀行帳號／LINE ID。已處理的代稱以黃色底色顯示。
3. 在右側圈選漏抓的資訊補做遮蔽，本案記住修正；任何修改都令舊核准失效。核准前再次掃描已知敏感值，且必須人工確認。**只提供不連網模擬傳送；沒有連接外部 AI。**
4. 在「司法分析」輸入候選罪名、法律條文、構成要件，分別記錄支持／反對／欠缺證據、來源引述、理由並人工確認。
5. 在「智慧問句／筆錄草稿」新增人物、角色與場次，填寫問答與追問；案外陳述不自動納入條陳。可註記同事製作的筆錄並人工填寫摘錄來源。**沒有正式 Word 生成。**
6. 在「受理／破獲條陳」分別整合已登錄相關陳述、編輯純文字、確認版本、複製使用。缺少同事 Word 不阻擋草稿。
7. 在「存卷／封存」唯讀掃描受理與破獲 PDF 檔名與可讀性；可封存與解除封存；刪除已封存的管理記錄不會刪實體檔案。
8. 在「案件資料夾／備份」設定**未來新案件的**根目錄。以 CaseID 建立暫存資料夾；第一份符合檔名與人物關係的 PDF 決定資料夾與案件名稱。撞名加 `-1`、`-2` 並同步首次 PDF，絕不覆寫原檔。每案資料夾有 CaseID 標記防止錯誤重連。ZIP 備份逐檔 SHA-256 驗證；還原只能到全新獨立資料夾，不動目前的資料庫和原卷證。

## 安裝方式

前往 [GitHub Actions](https://github.com/yungtang20/judicial1/actions/workflows/case-manager-preview-windows.yml)，確認最新一次 `feature/case-manager-preview-20261117` 的 `case-manager-preview-windows` **成功**，在 Artifacts 下載 `CaseManagerPreview-win-x64`，解壓縮後啟動 `CaseManagerPreview.exe`。需 Windows x64，不需本機另外安裝 .NET SDK。

測試資料使用 `%LOCALAPPDATA%\Judicial3-Preview\cases.json`；本版未加密，備份 ZIP 也未加密。**禁止放入任何真實刑事案件、真正個資或未經授權的卷證。**

## 為何仍不能稱為完整版

- 舊專案核心 `judicial3-product/` 仍有正式來源資料模型、AI Gateway、WebView2 與測試，但尚未完成與此原型的正式資料庫整合。
- 尚未整合真正外部 AI 法律分析／智慧問句、可核驗的法源版本、出站政策核准基線和持續的資安驗收。
- 未依公司原件做正式 Word 詢問筆錄填表、保護不可刪的法定問題、簽名與最終確認，不可把本機「已完成筆錄」標記當作正式法律筆錄。
- 當事人暱稱及未建檔第三人、識別地址變體、個資間接識別仍可能漏抓；初版遮蔽規則必須逐案人工檢查。
- PDF 只辨識檔名／可讀，不使用 OCR，也不驗證 PDF 內容、正式流程合法性或簽章。
- 根目錄與備份規則為獨立原型，未與原本正式業務資料庫的 migrations、備份政策統一。
- GitHub Actions 單元／回歸通過不代表 UI 在公司 Windows、WebView2、Office 及資安限制環境通過實測。

## 自動驗證

CI：`.github/workflows/case-manager-preview-windows.yml`

```powershell
dotnet run --project case-manager-preview/tests/PrivacyChecks.csproj -c Release
dotnet publish case-manager-preview/CaseManagerPreview.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false -o dist
```

包含去識別化與人工修正、資料出站核准、人工筆錄／條陳版次、資料夾命名撞名與拒覆寫、備份 SHA-256 與獨立還原的虛構測試；CI 會產生發行檔 SHA-256 清單。尚無完整桌面操作 E2E 或正式公司環境測試。

主線替換與清理須在所有正式驗收項目完成後才可執行；原始主線可追溯版本另保留於 `archive/main-before-rebuild-20261117`。
