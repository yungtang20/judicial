# T00：證據與法源基準凍結（六階段主題）

**What to build:** 只用文件與離線資料，把六階段驗收所需的「法源基準」與「證據基準」釘死：每個將被引用的法條有 `article_key`、版本日、生效期間、條文雜湊與核驗狀態；案件行為時點與版本對應規則寫成可被測試引用的一頁；競品 A／B／C 與本次對話六階段產出明確登錄為 `EVIDENCE_MISSING_LOCAL`，並記錄「不重建、不再耗額度」的處置。**不改任何產品程式。**

**Blocked by:** None（可立即開始）

**Status:** **DONE（文件，2026-11-16）** — 只產出文件，未改產品程式；法務審閱仍 `NOT VERIFIED`。

- [x] 產出 `LEGAL_BASELINE_REGISTER.md`：每列 `articleKey`、法規名稱、條／項／款、版本日、生效期間、官方 URL、原文快照路徑、`textSha256`、`VERIFIED`／`LEGAL_SOURCE_UNVERIFIED`、核對人與時間。
- [x] 第一批範圍＝第一個驗證主題（詐欺取財，刑法第 339 條）＋其競合／區別罪名所需條文（320、335、337、277、354、309、洗錢 15／19）；每條都有官方原文快照，不得只寫條號。
- [x] 行為時規則寫成可測述句（R1–R5）：`conduct_time` 落在哪一版；若引用版本非行為時版本，必須同時列出行為時版本，否則不得標 `VERIFIED`。
- [x] 產出 `EVIDENCE_DISPOSITION.md`：A（TaiLexi 冷藏櫃原始）、B（單一變因）、C（LawBank 二手手機）逐項記 `EVIDENCE_MISSING_LOCAL`、查證範圍（倉庫＋對話歷史）、禁止重建；另記 EXP-02（BASE 3 次／VAR 0 次）與 M3（三站皆 NOT_VERIFIED）之可引用範圍。
- [x] 既有 `evaluation/legal-sources/manifest.json` 不改寫歷史；以新增文件登錄，並重算 manifest SHA-256（`0eb063cafac0c6c7190c09702d5178afb03cba24f6212439477785ea936340a3`）。
- [x] 治理不一致（`GOLD_CASES_v0.2.documentKind` 與 `status` 衝突；`SCORING_LOCK_v1.1.caseSet.approvedFile` 指 v1.0）寫成「本次驗收採用哪一檔、哪一雜湊、適用範圍」的凍結決議（`GOVERNANCE_FREEZE_DECISION.md`），不自行改檔。
- [x] 新增 `LEGAL_METHOD_MAPPING.md`：八項方法（事實抽取、要件分解、涵攝演繹、爭點識別、證據評價、證據論證鏈、矛盾處理、法律論證驗證）對照，並明訂中國大陸法域不得進入產品。

**驗收證據入口**：`evaluation/legal-sources/manifest.json`、`evaluation/legal-sources/raw/*.html`、`evaluation/round0/APPROVAL_RECORD_*.md`、`evaluation/round0/GOLD_CASES_v1.0.json`／`v0.2.json`、`evaluation/round0/SCORING_LOCK_v1.1.json`、`M0_check`–`M3_observations`、`product/rea/work/DELIVERY.md`、`product/six-stage/LEGAL_BASELINE_REGISTER.md`、`product/six-stage/EVIDENCE_DISPOSITION.md`、`product/six-stage/GOVERNANCE_FREEZE_DECISION.md`、`product/six-stage/LEGAL_METHOD_MAPPING.md`

**完成後可展示的行為**：對任一擬引用條文，當場查出「官方原文快照＋版本日＋生效期間＋雜湊＋核驗狀態」；對 A／B／C 三案，當場顯示 `EVIDENCE_MISSING_LOCAL` 與不得重建的處置紀錄，且不需要再打任何競品查詢。**限制**：本票完成不代表法律品質已驗收。
