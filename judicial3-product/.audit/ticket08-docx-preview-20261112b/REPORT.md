# 票 08：DOCX 預覽可行性 spike 報告（決策票）

- 日期：2026-11-12
- 環境：Windows 10.0.26200 x64；.NET 10；Open XML SDK（DocumentFormat.OpenXml）
- 性質：決策 spike；**未修改任何產品程式**（spike 專案 `.scratch/docx-preview-spike/` 為可丟棄產物）
- 授權狀態：本機已安裝 Microsoft Word 16.0（`Word.Application.16`，build 16.0.17932）；COM 自動化為本機既有授權安裝的腳本操作，未安裝任何新軟體

## 0. 具名結論

| 項目 | 結論 |
|---|---|
| **判定** | **A（Word 渲染）在開發機可行**：`DEVELOPMENT_TEST_PASS` |
| 雙環境標記 | `DEVELOPMENT_TEST_PASS`；**`COMPANY_RUNTIME_NOT_VERIFIED`**（公司實機未測） |
| L1 結構檢查 | 可行：Open XML SDK 抽取 12/12 檢查 PASS |
| L2 Word 版面預覽 | 可行（開發機）：Word COM `SaveAs2(…, wdFormatPDF)` 7/7 檔成功；頁數、頁首頁尾、表格欄寬、字型、行距、分頁皆可量測 |
| L3 最終 DOCX | 可行（開發機）：Open XML SDK 可讀回比對固定文字／結構；Word 實開 7/7 |
| 正式範本（第 7 類） | `TEMPLATE_NOT_AVAILABLE`：`templates/reception-brief-v1.docx` 為本機既有檔案，**核准狀態未經公司驗證**（記錄 `APPROVAL_NOT_VERIFIED`），不得當作「公司已核准範本已驗證」 |
| B（LibreOffice） | 本機已裝 LibreOffice（`soffice.exe` 存在）但**未測**：A 已可行且公司已授權 Word，B 無必要；未比較兩渲染器差異 |
| 對 06 的建議 | 06 可解除預覽封鎖（以 A 方式），**前提**：公司實機重跑同一量測並取得 `COMPANY_RUNTIME_PASS` 前，L2 驗收僅能在開發機成立 |

## 1. 環境檢查（只查，不安裝）

| 項目 | 觀察 |
|---|---|
| Word | `HKLM\...\App Paths\Winword.exe` → `C:\Program Files\Microsoft Office\Root\Office16\WINWORD.EXE`；COM ProgId `Word.Application.16`；版本 16.0.17932 |
| LibreOffice | `C:\Program Files\LibreOffice\program\soffice.exe` 存在（未使用） |
| 中文字型 | 標楷體／新細明體／微軟正黑體均存在（05 文件 Word 實測讀回） |
| Word COM 自動化 | 允許（本機 Office 授權內；未違反「不做未授權 Word 自動化」） |

## 2. 七類測試文件（`.scratch/docx-preview-spike/` 產生）

| # | 檔案 | 內容 | L1 | L2（Word PDF） | L3（Word 實開） |
|---|---|---|---|---|---|
| 1 | 01-short.docx | 固定標題＋SDT 可填欄位 | PASS（12/12 檢查之一） | 1 頁；文字含「虛構短文稿」 | OK |
| 2 | 02-table-fixed.docx | 固定寬度表格 | gridCol 2400,3000,3600 twips | 1 頁；Word 讀回欄寬 120,150,180 pt（=2400/20,3000/20,3600/20）**一致** | OK |
| 3 | 03-long.docx | 90 段長文跨頁 | 91 段 | **10 頁**；第 46 段在第 5 頁、第 86 段在第 9 頁（分頁可量測） | OK |
| 4 | 04-header-footer.docx | 頁首／頁尾＋PAGE 欄位 | header/footer 抽取 PASS | 頁首「虛構測試頁首｜DOCX 預覽 spike」、頁尾「第1頁」讀回一致 | OK |
| 5 | 05-font-spacing.docx | 三種中文字型＋行距 | fonts/lineSpacings 抽取 PASS | 新細明體 12pt 行距 18pt、微軟正黑體 11pt 讀回一致 | OK |
| 6 | 06-gridcol.docx | gridCol 固定欄寬 | 1200,4800,2400 twips | Word 讀回 60,240,120 pt **一致** | OK |
| 7 | 07-template-copy.docx | 既有範本複本 | 與來源 SHA-256 一致；**核准狀態 `APPROVAL_NOT_VERIFIED`** | 7 頁；表格讀回 | OK |

- 第 7 類使用本機既有 `templates/reception-brief-v1.docx` 複本；其「公司核准」狀態無從在本機驗證 → 依票規記錄 `TEMPLATE_NOT_AVAILABLE`（指「已核准的實際空白正式範本」不可取得），**不得**以虛構範本宣稱公司範本已驗證。

## 3. 比較矩陣（判定方法 §2 的要求）

| 版面元素 | 量測方式 | 結果 |
|---|---|---|
| 固定文字 | PDF 抽字（pypdf）＋ Word Range.Text | 一致 |
| 段落順序 | L1 JSON 段落序列 vs PDF 文字流 | 一致 |
| 分頁 | Word `ComputeStatistics(2)` 頁數＋`Information(3)` 段落頁碼 vs PDF 頁數 | 一致（10 頁長文；段落→頁碼對應可重現） |
| 頁首頁尾 | Word Sections.Headers/Footers vs PDF 抽字 | 一致（含 PAGE 欄位渲染後的頁碼） |
| 表格欄寬 | Word Table.Columns.Width（pt）vs OOXML gridCol（twips÷20） | 一致（02、06、07 三份） |
| 字型 | Word Font.Name vs OOXML rFonts | 一致（三種中文字型） |
| 行距 | Word LineSpacing vs OOXML spacing line | 一致（18pt／12pt） |

「一致／不一致／無法判定」：本輪七類文件上，Word 自身渲染（SaveAs2 PDF）與 OOXML 宣告**全部一致**；無「不一致」項。LibreOffice 對照未執行（A 已可行），故「跨渲染器一致性」為**無法判定**——若 06 的 L2 驗收要求跨渲染器保證，需另測 B。

## 4. 已知限制與風險

1. **`COMPANY_RUNTIME_NOT_VERIFIED`**：所有 PASS 僅代表開發機（本機 Word 16.0.17932、本機字型）。公司實機的字型集、Word 版本、群組原則（禁止 COM 自動化的可能性）未驗證；L0 仍需公司實機證據。
2. **Word COM 穩定性觀察**：`ExportAsFixedFormat` 在本機間歇性 RPC 失敗（0x800706BE），`SaveAs2(17)` 穩定。06 實作應採 `SaveAs2` 並包重試＋孤兒 WINWORD 行程清理；COM 自動化屬同機授權行為，與「不上傳、不外送」不衝突，但需 G0 檢視（PDF 產出留在本機）。
3. **非像素級**：本 spike 量測「可偵測的版面元素」，不承諾像素一致；06 的 L2 不得宣稱像素級。
4. **第 7 類範本核准狀態未驗證**（`APPROVAL_NOT_VERIFIED`）。
5. 欄位填空後的版面（尤其值過長擠壓表格）未測；屬 06 的檢核與 L2 驗收範圍。
6. spike 的 `Int()` helper 曾有 boxed-uint 比較錯誤（page-size 檢查誤 FAIL），已修正為 `IConvertible`；修正僅在 spike 專案，不涉產品。修正後 12/12 PASS。

## 5. 對 P-07／票 06 的回答

- **P-07（預覽方式）**：建議 **A（Word 渲染）**，開發機證據充分；B 無必要；C 僅作為 COM 不可用時的降級顯示（必須標「結構檢查」，不得稱 Word 預覽）；D 不成立。
- 06 的 L1／L3 在開發機可立即驗收；L2 需要：
  1. 公司實機重跑同一份量測腳本 → `COMPANY_RUNTIME_PASS`（具名人、時間、Word 版本）。
  2. 未取得前，06 任何「Word 版面預覽」輸出必須同時標記 `COMPANY_RUNTIME_NOT_VERIFIED`。
- 06 的欄位授權 trigger（封閉式 `NOT EXISTS`）與本票結論無相依，可先行開發。

## 6. 負向驗收自檢

| 反向條件 | 本票處置 |
|---|---|
| 把 L1 標成「Word 預覽」 | 未發生：L1 記錄為結構抽取；L2 另以 Word PDF 量測 |
| 未測跨頁長文 | 未發生：03 為 10 頁，分頁位置可重現 |
| 只測短文件 | 未發生：7 類齊備，含長文／表格／頁首頁尾／範本 |
| 以「SDK 可開啟」當通過 | 未發生：L2 以 Word 實渲染＋PDF 抽字驗證 |
| 未記錄環境與版本 | 未發生：§1 具名 |
| 開發機結果代替公司實機 L0 | 未發生：明標 `COMPANY_RUNTIME_NOT_VERIFIED` |
| 沒有實際範本卻宣稱測過 | 未發生：記錄 `APPROVAL_NOT_VERIFIED`／`TEMPLATE_NOT_AVAILABLE` |
| 只比整檔雜湊 | 未發生：逐元素矩陣（§3） |
| 安裝未授權軟體 | 未發生：只使用既有 Word／LibreOffice 安裝；未安裝任何套件 |
| 修改產品程式 | 未發生：僅 spike 專案（可丟棄） |

## 7. 證據檔案

| 檔案 | 說明 |
|---|---|
| `docs/*.docx`（7 檔） | 七類測試文件 |
| `l1.json` | L1 結構抽取（段落、表格、SDT、字型、行距、section） |
| `l1-checks.json` | L1 檢查 12/12 PASS |
| `l2-pdf/*.pdf`（7 檔） | Word `SaveAs2(wdFormatPDF)` 輸出 |
| 本報告 §3 量測值 | Word COM 讀回（頁數、欄寬、字型、行距、頁首頁尾、分頁頁碼） |

## 8. Out of Scope 確認

- 未實作模板填空（06）。
- 未追求像素級一致。
- 未改 L0／G0／G1／B0／M0 定義。
