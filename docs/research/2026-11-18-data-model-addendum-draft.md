# 法源資料模型增補草案（v0.1）

- 狀態：**草案，不合併**。供人工 review 後決定是否併入 `product/DATA_MODEL.md`。
- 日期：2026-11-18
- 依據：`docs/research/2026-11-18-alr-tw-mechanism-mapping.md` 第 4 節（7 欄位）＋ 2026-11-18 對 `taiwan-law` / `tw-legal-rag` 兩套 MCP 的實測。
- 原則：只新增欄位與不變量，不改動既有欄位語意；`product/DATA_MODEL.md` 目前有未提交修改，**不直接編輯**。

## 1. 實測結果（先確認資料拿得到什麼）

以「勞動基準法第 54 條」為樣本，實跑五個工具：

| 工具 | 實際回傳 | 對「來源版本追溯」的價值 | 缺什麼 |
|---|---|---|---|
| `tw-legal-rag.get_law_article` | `pcode N0030001`、`law_modified_date 2024-07-31`、`dataset_version 2026-11-06`、`abolished false`、`article_content`、`truncated` 旗標 | 有官方識別碼、修正日、資料快照版本 | **無施行日**；工具自帶警語「不含歷史版本，涉及行為時法不得以此驗證舊法引文」 |
| `taiwan-law.get_taiwan_pcode` | `pcode`、`status: 現行法規` | 法規層級狀態 | 只有法規層級，非條文層級 |
| `taiwan-law.get_taiwan_law_versions` | 24 個版本（`version_id`、日期、制定／修正、主提案人）、`source_url` | 版本鏈與立法主體 | **無施行日**、**無各版條文內容** |
| `taiwan-law.search_taiwan_laws(include_history=true)` | `history` 為**自由文本**：24 筆「總統令公布／修正」紀載，含民國紀年、部分夾帶「自公布後八個月施行」等字樣 | 唯一有施行線索的來源 | 非結構化；條號只列被修正的條 |
| `taiwan-law.get_taiwan_law_progress` | 56 個提案、讀會進度、院會日期、PDF 連結 | 立法過程（誰提案、審到哪） | 與「生效」無關 |

**關鍵發現**：第 24 筆（2024-07-31 修正公布第 54 條）**只寫公布日，沒有寫施行日**；整份 `history` 中「施行」只出現 9 次、民國紀年 26 次。這代表「公布日」與「生效日」不能互相替代，必須分欄並允許 `effective_at = null`。

## 2. 提議新增欄位

| 欄位 | 型別 | 允許 null | 語意 | 來源 |
|---|---|---|---|---|
| `source_tier` | 列舉（6 值） | 否 | `official` / `verified_cache` / `staging` / `external_semantic_recall` / `synthetic` / `unknown` | ALR-TW TRUST_MODEL |
| `section_role` | 列舉（6 值） | 否（預設 `unknown`） | `main_text` / `court_reasoning` / `party_argument` / `lower_court_reasoning` / `concurring_opinion` / `dissenting_opinion`；非裁判類為 `not_applicable` | ALR-TW 角色分離 |
| `content_hash` | TEXT（`sha256:<hex>`） | 否 | 對「正規化後原文」計算；同一份官方原文不論抓取管道都應相同 | ALR-TW Evidence |
| `fetched_at` / `verified_at` | INTEGER（Unix ms） | `verified_at` 可為 null | 抓取時間／人工或程式核對時間 | ALR-TW Evidence |
| `expires_at` | INTEGER | 可為 null | 快取到期（`taiwan-law` 裁判全文邊緣快取 6 小時 → 需記錄來源端 TTL） | 實測 |
| `promulgated_at` | TEXT（`YYYY-MM-DD`） | 可為 null | 公布日（`law_modified_date`／`history` 紀載） | 實測 |
| `effective_at` | TEXT | **必可為 null** | 施行日；`null` 表示「未取得」，**不得**以公布日回填 | 實測（歷史文本僅 9 處提及施行） |
| `as_of_date` | TEXT | **必填** | 查詢時點；用於「行為時法」判斷 | ALR-TW 時點閘門 |
| `stopped_applying` | INTEGER(0/1) ＋ `stopped_at` | 否 | 「停止適用」；法規層級用 `abolished`，條文層級另立 | `mcp-taiwan-legal-db` 標示概念 |
| `legislative_history_ref` | TEXT | 可為 null | 版本鏈外鍵或 URL（`version_id`、`source_url`） | 實測 |

> 最小可實作集：`source_tier`、`as_of_date`、`promulgated_at`、`effective_at`、`content_hash`、`section_role`。其餘可後續。

## 3. 建議 DDL（SQLite，草案）

```sql
ALTER TABLE legal_source ADD COLUMN source_tier TEXT NOT NULL DEFAULT 'unknown'
  CHECK (source_tier IN ('official','verified_cache','staging','external_semantic_recall','synthetic','unknown'));
ALTER TABLE legal_source ADD COLUMN section_role TEXT NOT NULL DEFAULT 'not_applicable'
  CHECK (section_role IN ('main_text','court_reasoning','party_argument','lower_court_reasoning','concurring_opinion','dissenting_opinion','not_applicable'));
ALTER TABLE legal_source ADD COLUMN content_hash TEXT;            -- 'sha256:<hex>'
ALTER TABLE legal_source ADD COLUMN fetched_at INTEGER NOT NULL DEFAULT 0;
ALTER TABLE legal_source ADD COLUMN verified_at INTEGER;
ALTER TABLE legal_source ADD COLUMN expires_at INTEGER;
ALTER TABLE legal_source ADD COLUMN promulgated_at TEXT;          -- YYYY-MM-DD
ALTER TABLE legal_source ADD COLUMN effective_at TEXT;            -- YYYY-MM-DD 或 NULL
ALTER TABLE legal_source ADD COLUMN as_of_date TEXT;              -- 查詢時點，必填由應用層保證
ALTER TABLE legal_source ADD COLUMN stopped_applying INTEGER NOT NULL DEFAULT 0;
ALTER TABLE legal_source ADD COLUMN legislative_history_ref TEXT;
```

（表名以實際 schema 為準；此處假設為 `legal_source`。）

## 4. 不變量（比欄位更重要）

| # | 不變量 | 失敗時行為 |
|---|---|---|
| I1 | `source_tier != 'official'` 的紀錄**不得**產生正式引用 | 標 `[待核]`，不可標條號 |
| I2 | `content_hash` 一旦寫入不可被同 `source_id` 覆寫；內容變更即為新紀錄 | 建立新版本列，舊列保留 |
| I3 | `as_of_date` 缺值時查詢 fail closed | 拒絕查詢並提示需指定時點 |
| I4 | `effective_at = null` 時，**不得**使用該紀錄評價任何時點的行為 | 標 `[待核]`（生效日未知） |
| I5 | `section_role = party_argument` 的段落**不得**作為法院見解的支持證據 | 拒絕綁定 |
| I6 | 裁判類來源必須記錄 `expires_at` 或明確標為無快取 | 無記錄者視為 `stale` |

## 5. 驗收條件（可驗證）

1. 以「勞動基準法第 54 條」入庫後，查詢回傳 `promulgated_at = 2024-07-31`、`effective_at = null`（或經規則填補後之日期，且附規則來源），且 `content_hash` 可重算一致。
2. 將同一條文以不同管道（`get_law_article` 與 `search_taiwan_laws`）取得，正規化後 `content_hash` **相同**；若不同，必須能指出差異來源（如空白／換行／全形半形），並記錄於測試。
3. 對 `source_tier = external_semantic_recall` 的裁判候選，輸出層一律標 `[待核]`，不得出現「最高法院 X 年度台上字第 Y 號」形式的正式引用。

## 6. 未決

1. `content_hash` 的正規化基準（保留原始 HTML？去標籤純文字？是否保留 `\r\n`）——需先定，否則 I2 無法成立。
2. `effective_at` 的填補規則：查該法「施行」條文、查中央法規標準法、或一律留 null 待人工。**建議先留 null**，不要用推算值。
3. `history` 自由文本是否要做結構化解析器（民國年→西元年、抽出「修正第 X 條」、抽出施行語句）。成本不低，建議等 I4 真的擋下案件時再做。
4. 條文層級 `stopped_applying` 目前無工具支援，是否需要自建維護表。

## 7. 附錄：ALR-TW 實機回傳（2026-11-18，WSL 交叉驗證）

原判定「ALR-TW 不在原生 Windows 安裝」已改變：改裝在 WSL2（Ubuntu 26.04.1 LTS、Python 3.14.4），
安裝檔 `alr_tw-1.0.0-py3-none-any.whl` 先以 `SHA256SUMS` 驗章（`b0a57d46…4443`，一致）才安裝。

驗證結果：

| 項目 | 實測 |
|---|---|
| `alr-tw doctor`（synthetic） | `ok: true`、`external_query_enabled: false` |
| `alr-tw doctor --live` | `live_ready: true`、`tls_backend: system_truststore`；`official_moj_laws`／`official_constitutional_court`／`official_judicial_yuan_judgments` 全部 `healthy` |
| MCP stdio | `initialize` → `alr-tw 1.0.0`、protocol `2025-06-18`；`demo` profile 29 工具、`verified` profile 15 工具 |

`lookup_legal_source("勞動基準法第54條")`（`official_only`）實際回傳，正好落在本草案的欄位上：

```json
{"source_key": "law:N0030001:54",
 "source_version_id": "N0030001:54:20240731",
 "source_tier": "official",
 "trust_status": "evidence_eligible",
 "content_hash": "sha256:c044ed72…f7260a",
 "normalized_content_hash": "sha256:c044ed72…f7260a",
 "fetched_at": "2026-11-17T22:46:53Z",
 "verified_at": "2026-11-17T22:46:55Z",
 "expires_at": "2026-11-18T22:46:53Z",
 "metadata.law_modified_date": "20240731",
 "metadata.law_effective_date": ""}
```

四點直接影響本草案：

1. **`law_effective_date` 是空字串**——與第 1 節「公布日 ≠ 施行日」的實測一致，I4（`effective_at = null` 不得評價行為時點）成立，不是紙上假設。
2. `content_hash` 與 `normalized_content_hash` **分開提供**（本筆兩者相同）——未決 1「正規化基準」有了可對照的實作樣本，不必自己發明。
3. `expires_at` 預設 TTL 24 小時（`ALR_TW_RETENTION`）——I6 要求的「快取到期」有現成來源。
4. 證據層是 `evidence-span/v1`，含 `text_hash`、`section_type`、`eligible_for_claim_support`；法條類 `start_offset`／`end_offset` 為 `null`（整條即 span），裁判類才有字元位移。

維運備註（踩過的坑）：`ALR_TW_DATA_MODE` 直接設在 `wsl.exe` 的環境變數**不會**傳進 Linux 端，
必須寫成 `wsl -d Ubuntu -u yungtang -- env ALR_TW_DATA_MODE=official_only … alr-tw-mcp`，或用 `WSLENV`。

