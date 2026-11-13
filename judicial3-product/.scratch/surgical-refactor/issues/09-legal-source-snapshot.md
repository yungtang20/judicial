# 09: 法源快照與 Gemini 文件存查（唯讀聯網）

**What to build:** R-06 法源基礎建設第一步：從 law.moj.gov.tw（官方法源，唯讀）抓取核定黃金案例涉及的條文快照（含施行日），建立離線快照 manifest——每份記錄原始檔、取得日（UTC）、版本與 SHA-256。同時存查 Gemini 官方結構化輸出（JSON Schema）文件，記錄查核日。全程零案件資料外傳，出站僅限公開法源網站與官方文件站（符合 CN 域名禁令——law.moj.gov.tw 與 ai.google.dev 均非 CN）。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] 黃金案例涉及的罪名條文快照齊備（GC-01～07 涉及法條）
- [ ] manifest 記錄：原始 URL、取得日 UTC、版本、SHA-256
- [ ] 缺來源時輸出 `LEGAL_SOURCE_UNVERIFIED`，不偽造條文
- [ ] Gemini JSON Schema 官方文件存查紀錄（查核日＋URL）
- [ ] 快照可供後續引用核對功能（v8 §4.1 法源契約）直接使用
- [ ] 全程無案件資料外傳；hosts 記錄通過 CN 禁令檢查
