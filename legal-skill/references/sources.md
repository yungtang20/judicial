# 法源查證

- 條文：使用 `query_regulation` 或[全國法規資料庫](https://law.moj.gov.tw/)。保存法規名稱、pcode、條項款、逐字原文、取得時間及來源。用單一條號與 `include_history=true` 取得條文沿革，再查適用的施行條款與正式發布；公布日和生效日分開。刑事另外檢查[《中華民國刑法》第 1、2 條](https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=C0000001)的行為時法與比較適用問題。涉及期間、操作基準、費率或文件時，反查母法授權條款及主管機關的適用命令。
- 裁判：用 `search_judgments` 按法律詞或法院、年度、字號查找，再用 `get_judgment` 或[司法院裁判書系統](https://judgment.judicial.gov.tw/FJUD/)取全文。依 JID、法院、字號、日期及原文理由逐一核對。有歷審或後續裁判時查其全文與處理結果；未顯示不等於確定。起訴、被告所述、附件及下級審摘要都不能當成該法院理由。
- 函釋及作業：到發布機關官網核對本文、文號、效力、適用對象與變更狀態。公眾服務 FAQ 只能佐證公開流程，不取代法令、本機關規程或適用個案的命令。

## 更新本地目錄

1. 從獨立官網或已安裝的 `taiwan-legal-db` 重新取得公開來源，不送案情。保存原始回應在庫外。MCP 回應須為 JSON 物件（若主機套了一層工具格式，先取出該物件）。
2. 執行 `legal-skills-taiwan verify-source <pcode:條號或JID> <response.json>`。`TEXT_MATCH` 表示提供的條文文字或裁判理由片段與目錄相符，沒有認證回應的傳輸，也沒有認定生效、適用或確定；`response_cached` 可能為 `null`。若非相符，exit code 不為零。不要把起訴附件或函釋摘要改標為裁判理由以通過查核。
3. 內容有差異時，比對官方頁面與沿革，再修改 `knowledge/public/fraud_debt_public_sources.json`。保留穩定 ID，核對同一 ID 的版本及依賴它的要件。更新 `text_sha256`（UTF-8 原字串計算，不做換行或標點正規化）。另外記錄公布、施行、比對日期、比對人和缺口。沒有複核前保留 `NOT_VERIFIED`；不能只改雜湊讓比對通過。
4. 重新安裝候選套件，比對法源，執行與改動要件及追問有關的回歸案例。只保留來源 ID、核對輸出與必要最小公開引文，不把裁判全文或案情寫入驗收包。

### 核對目錄外的公開裁判

將預期法院全銜與要查找的引文存成 `{"court":"法院全銜","quote":"引文"}`。將查得的裁判回應存成 `response.json`，必要時另行取得歷審列出的後續裁判：

```bash
legal-skills-taiwan judgment-verify '<JID>' quote.json response.json --later '<後續裁判 JID>' later.json
```

`reasoning_spans` 是回應 `reasoning` 欄位內的 Unicode 字元位置，含起點、不含終點；比對略去空白但保留標點，同文可能有多個位置。工具排除可識別的附件標題以後文字；仍須人工區分法院見解與理由中轉述的主張。後續主文核對身分及歷審關聯後，只輸出雜湊與 `DISPOSITION_REVIEW_REQUIRED`；部分撤銷、上訴範圍、對象及確定性須另查。不傳送案件資料，不輸出裁判理由或主文原文。

### 分辨歷史條文版本

使用 `query_regulation` 的單一條號與 `include_history=true`，存下含 `article_history` 的公開回應，再執行 `legal-skills-taiwan law-history C0000001:339-4 response.json`。結果列出來源報告的公布日期、原文與去空白雜湊，以及是否與同份回應的當前文字相符，不輸出全文。日期應以總統府公報、主管機關發布及施行規定複核；立法審議日不同於公布日，公布日不同於生效日。回應標記部分資料時不推定版本完整，也不推定行為時適用。

單條回應的 `LawSingle.aspx` 必須明示相符 `flno`，全法 `LawAll.aspx` 則以回應的條號欄位定位。若最新歷史文字與同份回應的現行文字有差異，`law-history` 保留版本雜湊，回傳 `LATEST_HISTORY_TEXT_DIFFERS` 並以 exit 1 提醒人工核對，不把匹配到的較舊條文視為最新版本。

## 建立中央法律及命令快照

從[全國法規資料庫 Open API](https://law.moj.gov.tw/api/swagger/index.html)下載同一公告批次的[中文法律 ZIP](https://law.moj.gov.tw/api/ch/law/json)和[中文命令 ZIP](https://law.moj.gov.tw/api/ch/order/json)。保留兩個原檔，只將資料庫寫到本機檔案夾，不納入 Git。輸出檔必須是新路徑：

```bash
legal-skills-taiwan law-import law.zip order.zip candidate.sqlite
legal-skills-taiwan law-lookup candidate.sqlite C0000001 339
legal-skills-taiwan law-diff baseline.sqlite candidate.sqlite --pcode C0000001
```

`law-lookup` 省略條號時列條文索引；給條號才回逐字條文。`law-diff` 省略 pcode 時比對全部資料，以法規中繼資料及條文文字的 SHA-256 分列新增、變更及移除。取回差異的原文時，對兩版分別查同一 pcode 與條號。新檔不會取代舊快照；回滾時只需讓查詢改指舊檔。

匯入檢查 ZIP 根成員、結構、來源網址欄位、重複 ID 及同批日期。`url` 是指定來源，不是匯入檔案的官方傳輸證明；比對下載所得雜湊，來源另留於驗收紀錄。保留原始生效、廢止註記與沿革文字，不把「99991231」、空欄或未標廢止解讀為已生效。批次不含地方自治規範、逐次歷史全文或條項款目的結構化效力；不替換已審過的引用目錄。

`effect_indicators` 明列未定日期標記、截至匯入時的未來法規層級日期、施行註記、停止適用類別線索與廢止標記；均不推定個別條項的施行狀態。`feed.published` 是來源批次標籤，不是法規效力的截至日：實際批次內有 `LawModifiedDate` 晚於標籤的資料。以 ZIP SHA-256 區分內容。比對時另列 `metadata_changed_fields` 及法規層級效力欄位的前後值，附件檔案內容並未下載驗證。

執行 `legal-skills-taiwan law-impact baseline.sqlite candidate.sqlite`，將條文文字變動及法規中繼資料變動分別對映到已登錄的法律要件、刑事審查階層及程序項目。`without_mapped_laws` 或 `without_mapped_articles` 非空表示現有規則尚無對應，不是「沒有法律影響」。報告不修改規則；由人工核對實質差異與施行日期後，再更新規則並跑相關回歸測試。

### 一次性檢查官方更新

`legal-skills-taiwan law-refresh baseline.sqlite candidate.sqlite` 只向兩個官方 HTTPS 端點取得公開資料，不使用環境憑證、不跟隨轉址。若兩份 ZIP 雜湊皆未變，不產生候選；有變更才匯入到新路徑並回報要件影響。ZIP 暫存由指令清理；需要封存原始資料時，使用前述手動下載與 `law-import`。官方批次不一致或下載超過大小／逾時上限即停，不重試、不啟用候選、不改規則。未設定背景排程；建議按官方公布頻率執行，再依實際差異跑回歸和人工核對。
