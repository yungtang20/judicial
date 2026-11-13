# 06: Phase 3 退出 E2E（虛構案全鏈路）

**What to build:** v8 Phase 3 退出條件的實際驗證：一件完全虛構的案件，從建案開始走完 建案→AI 草稿→人工確認→被害人問句→實際回答→受理條陳→匯出 Word→關閉重開，全程由實際 UI 觸發，SQLite 唯讀查詢佐證資料鏈（原始來源 revision、人工確認紀錄、Word 版本 SHA-256 互相對得上）。AI 步驟使用核定黃金案例的虛構案情，出站經 Privacy Gateway。

**Blocked by:** 04（Desktop 分層接線需先穩定）、05（UI 驗證工具需先穩定）

**Status:** done（AI 出站項 NOT VERIFIED，見下；報告 `.audit/phase3-exit-e2e-20261111/REPORT.md`）

- [x] 虛構案全鏈路 E2E 實測通過，全程真實 UI 操作（UiHarness/Playwright 模式）— 真實 UI（WebView2＋CDP）驅動建案→案情來源→被害人問句→人工確認→實際回答→受理條陳編輯／保存／確認→匯出 Word→關閉重開；**AI 生成草稿與 AI 草稿人工確認兩步 NOT RUNNABLE**（環境無 Key）。案情來源＝核定黃金案例 GC-01 factText。連續 2 次 PASS
- [x] SQLite 唯讀佐證：來源→確認→問答→條陳→Word 版本的追溯鏈完整 — `Mode=ReadOnly` 連線（並驗證寫入被拒）；來源 revision＝案件 revision＝條陳 source_revision；問句來源引用一致；Word 版本 SHA-256＝檔案 SHA-256＝DOCX 內文
- [x] AI 不可用情境（斷網/無 Key）下建案、人工詢問、條陳編輯、匯出 Word 全部照常可用（R-20）— 以「無 Key」情境實測；AI 步驟失敗時未產生任何草稿（未杜撰）
- [ ] 出站內容只含虛構資料，經 Gateway 預覽記錄 — **NOT VERIFIED**：環境無可用 AI Key ⇒ 無出站、無 Gateway 預覽可記錄（票檔慣例：AI 步驟標 NOT_RUNNABLE）。安全面觀察：無 Key 時未建立 HttpClient、未出站、無草稿
- [x] 匯出的 DOCX 重新讀取驗證（OpenXML 結構＋SHA-256）— `[Content_Types].xml`＋`_rels/.rels`＋`word/document.xml` 結構檢查、內文與 DB 條陳一致、SHA-256／bytes 相符
- [x] E2E 報告與 .audit 證據落檔；未涵蓋項目如實標 NOT VERIFIED — `.audit/phase3-exit-e2e-20261111/`（REPORT.md、evidence-*.json、唯讀 DB 複本、匯出 docx、修復前缺陷證據）

**實測產出缺陷（詳 `defects/06-01…`、`06-02…`）**：06-01 單一 section 條陳讀回為空（FIXED，含回歸測試）；06-02 無 AI 設定時 AI 指令回通用錯誤、遮蔽「尚未設定 API Key」（OPEN）。
