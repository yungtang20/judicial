# ALR-TW 機制對映（judicial3 參考用）

- 狀態：**草稿／唯讀研究**。未改動任何程式碼、既有規格或資料模型檔案。
- 日期：2026-11-18
- 來源 pin：`LucasYeh702/alr-tw` v1.0.0（2026-10-01 發布，Apache-2.0，8★）
- 引用之文件：`docs/TRUST_MODEL.md`、`docs/TRACE_SCHEMA.md`、`docs/V1_CONTRACT.md`、`docs/TLR_CANDIDATE_MODE.zh-TW.md`、`docs/PUBLIC_PRIVATE_BOUNDARY.md`、`ALR-TW安裝說明與介紹.md`

## 1. 為什麼只借文件、不在本機安裝

ALR-TW 安裝說明第 1 條明定：

> 先確認 Python 至少 3.11，且平台支援 POSIX 的安全開檔能力。**原生 Windows 不在這版受管儲存支援範圍**；不要假裝替換執行檔路徑即可完成。

本機現況：Windows、Python 3.14.6、Node 24.17、**未安裝 WSL**。因此：

- 不在 Windows 原生環境安裝 `alr_tw-1.0.0`（會得到「看起來裝好、實際不受支援」的假安裝）。
- 需要的話，先在 WSL 建 POSIX 環境再依 Release 的 `SHA256SUMS` 驗證安裝。
- 本文件只做**機制對映**，把它的信任邊界設計轉成 judicial3 可實作的規格語言。

## 2. 機制對映表

| # | ALR-TW 機制 | 依據 | judicial3 現況 | 差距 | 建議 |
|---|---|---|---|---|---|
| 1 | **來源分級** `official / verified_cache / staging / external_semantic_recall / synthetic / unknown`，只有前兩者可作最終引用 | TRUST_MODEL | 只有「來源」單一概念，未分級 | 無法區分「查到」與「可引用」 | 在來源資料表加 `source_tier` 列舉，AI 檢索結果一律標 `external_semantic_recall` |
| 2 | **候選 ≠ 證據**：外部語意召回只進 trace，不得引用 | TRUST_MODEL、TLR 模式文件 | 概念相近（`STALE` 與待查證），但無強制 | 靠 prompt 約束 | 以資料層強制：非 `official/verified_cache` 的引用在輸出層標 `[待核]`，不可標正式條號 |
| 3 | **Evidence record 六欄**：official identifier、official URL、content hash、fetched/verified/expires 時間、section role、`trust_status=evidence_eligible` | TRUST_MODEL | 有來源版本與 `STALE`，缺 hash 與到期 | 無法證明「同一份原文」 | 加 `content_hash`、`fetched_at`、`verified_at`、`expires_at`、`section_role` |
| 4 | **角色分離**：主文／法院理由／當事人主張／原審理由／協同意見／不同意見各自獨立，不得互相支持 | 安裝說明「四規則」第 2 點 | 無此欄位 | 最常見的誤引型態（把當事人主張寫成法院見解） | `section_role` 列舉六值；claim 綁定時比對角色一致性 |
| 5 | **三態決策** `validated / qualified / blocked`；`blocked` 不得含答案本文；`qualified` 必須完整呈現限制 | V1_CONTRACT、TRUST_MODEL | 有草稿／待查證／`STALE`，但無最終決策物件 | 缺「能不能交出去」的單一判定 | 定義 `AnswerDecision`（三態＋限制清單）；`blocked` 時 UI 只顯示未完成事項 |
| 6 | **claim_bindings**：每個核心主張要綁到**同一次研究**的 evidence，換版本要重新驗證 | V1_CONTRACT | 尚無主張層級綁定 | 無法回答「這句話憑哪份來源」 | 在有權限的前提下加 `ClaimBinding(claimId, evidenceId, runId, draftHash)` |
| 7 | **研究 run 狀態機與操作編號**：`run_id` + `operation_id`，中斷可續、同碼可重播、改稿要新編號 | TRACE_SCHEMA | 無 | 長流程不可恢復、不可稽核 | 以最小欄位導入：`run_id`、`operation_id`、狀態、`remaining_obligations` |
| 8 | **缺席閘門**：`global_absence_claim_allowed=false`；`not_found_in_scope` 不等於「法律上不存在」 | TRACE_SCHEMA、安裝說明 | 無明文 | 容易把「查無」寫成「不存在」 | 在輸出規則加一條硬規則：查無只能表述為「本次範圍未查得」 |
| 9 | **隱私模式三選** `synthetic`（預設）/`official_only`/`hybrid_verified`，且明示「official_only 仍會把搜尋詞送到官方網站」 | 安裝說明 | 有「逐次外傳確認」，未分模式 | 少了「查詢字串」這一類外傳 | 外傳確認單納入 **query 字串**（目前只涵蓋案件資料） |
| 10 | **有界預算**：quick 模式最多 5 件候選、bounded top-K，0 件通過即 `insufficient` | TRUST_MODEL | 無 | 成本與期待都不可控 | 以 `max_candidates`、`budget_truncated` 理由碼表達，避免「查完 5 件＝已窮盡」 |
| 11 | **時點閘門**：`as_of_date` 必填，修法前後版本與上位／下位法分開 | 安裝說明「四規則」第 3 點 | 無強制 | 用新法評價舊事實 | 法源查詢 API 一律帶 `as_of_date`，缺值時 fail closed |
| 12 | **清除機制**：`purge_research_storage`，`storage_purged=true` 進 trace | V1_CONTRACT | 有備份／還原，無研究暫存清除 | 暫存可能殘留案情 | 明確定義「研究暫存」的生命週期與清除入口 |

## 3. 三態決策對映到 judicial3 現有狀態

| ALR-TW | judicial3 對應 | 差異處理 |
|---|---|---|
| `validated` | 來源已核、無 `STALE`、要件均有證據 | 加「限制為空」檢查 |
| `qualified` | 有來源但部分待查／預算截斷／單一來源 | 限制清單必須逐條呈現給使用者 |
| `blocked` | 來源失效（`STALE`）或核心要件無證據 | 不得輸出條陳草稿，只列待補事項 |

> 注意：ALR-TW 明言 `validated` 只代表「本次查詢的來源、角色、時間、支持關係通過」，**不代表法律結論正確**。這與 judicial3 README「不代替承辦人認定事實、作成法律結論」一致，可直接沿用該措辭。

## 4. 建議新增的資料欄位（最小集）

| 欄位 | 型別 | 用途 | 來源依據 |
|---|---|---|---|
| `source_tier` | 列舉 6 值 | 區分可引用／僅候選 | #1 |
| `section_role` | 列舉 6 值 | 角色分離 | #4 |
| `content_hash` | 字串（SHA-256） | 證明同一份原文 | #3 |
| `fetched_at` / `verified_at` / `expires_at` | 時間 | 新鮮度與 `STALE` 判定 | #3 |
| `as_of_date` | 日期 | 法律時點 | #11 |
| `stopped_applying` | 布林＋日期 | 「停止適用」標記（見後述） | 搭配 `mcp-taiwan-legal-db` 的資料模型 |
| `legislative_history_ref` | 字串／清單 | 立法沿革候選（非正文） | #11 |

`stopped_applying` 與 `legislative_history_ref` 的靈感來自 `lawchat-oss/mcp-taiwan-legal-db`（26 個工具，含「停止適用」標示與逐條立法理由），非 ALR-TW 獨有。

## 5. 明確不採用

| 項目 | 理由 |
|---|---|
| Python 套件與 SQLite run store | judicial3 是 C#／.NET 10 桌面程式，跨語言引入會多一層部署與受管儲存負擔 |
| HMAC 本機資料包（`import-pack`） | 目前無「裁判資料包」發行與驗證需求；待有離線資料需求再評估 |
| TLR 作為必要依賴 | ALR-TW 本身也把它列為 optional；且刑事案件的查詢字串不宜送往第三方 |
| `advise-draft` 語意顧問 | 本版不內建模型接線；與 judicial3 既有「逐次外傳確認」流程重疊，先不疊加 |

## 6. 附註：TLR 憑證現況（2026-11-18 實測）

- TLR 自 2026-10-30 起，REST（`/v1/search`）與 MCP（`/mcp`）皆可用 **Bearer 連線金鑰**取代互動式 OAuth；匿名請求回 401。
- 實測：`POST /mcp` 無憑證 → `401`（`www-authenticate: Bearer resource_metadata=...`）；帶 `Authorization: Bearer <key>` → `200`，`serverInfo.version = 1.3.0`，6 個工具（`search_judgments`、`search_bundle`、`get_judgment_fulltext`、`get_law_article`、`get_legal_reference`、`search_legal_references`）。
- 隱私：TLR 只收到檢索 query 字串與判決編號，但**會記錄 query 文字**。刑事案件仍不得把案情寫進 query（見 4.8 對映：查詢字串應納入外傳確認）。

## 7. 待決事項

1. `content_hash` 對「同一份官方原文」的計算基準（原始 HTML／PDF／正規化純文字）需先定，否則不同管道抓同一份會 hash 不同。
2. `section_role` 目前靠解析器判斷，若解析失敗要 fail closed（標 `unknown`，不得預設為「法院理由」）。
3. 是否把「查詢字串」正式納入外傳確認單，屬產品決策，需與 `product/SECURITY.md` 對齊。
