# LEGAL_BASELINE_REGISTER｜六階段法源基準登記簿（T00）

- 狀態：**凍結草案（DRAFT_FROZEN）**，待人工法源複核；本檔只登錄既有離線快照，**不新增、不改寫任何法源內容**。
- 日期：2026-11-16｜適用範圍：judicial3 六階段驗收（T00–T06）
- 唯一權威來源：`judicial3-product/evaluation/legal-sources/manifest.json`
  - `artifactId = judicial3-legal-source-snapshot`
  - `generatedAtUTC = 2026-11-10T19:35:29Z`（`generatedBy = evaluation/legal-sources/fetch-legal-sources.mjs`）
  - **manifest SHA-256 = `0eb063cafac0c6c7190c09702d5178afb03cba24f6212439477785ea936340a3`**（2026-11-16 以 `Get-FileHash -Algorithm SHA256` 實測）
  - 原始快照目錄：`judicial3-product/evaluation/legal-sources/raw/`
- 本檔**不是**新版本 manifest；manifest 歷史不改寫（T00 驗收項）。本檔只是把 manifest 中與六階段驗收相關的列，轉成可被測試與 UI 引用的登記表。

## 0. 名詞與狀態語意（不得混用）

| 標記 | 意義 | 不代表 |
|---|---|---|
| `VERIFIED` | 該條文之官方頁面快照已取得，且 `textSha256` 與快照內條文本文一致；`crossCheck.textMatchesLawAll = true`（若適用） | 不代表法律見解正確、不代表已由法務人員審閱、不代表適用於具體個案 |
| `LEGAL_SOURCE_UNVERIFIED` | 尚未取得可定位的官方條文來源；**不得代填條文內容** | 不代表該規範不存在 |
| `EVIDENCE_MISSING_LOCAL` | 本倉庫與本機可讀取範圍內查無該證據；**不代表該證據客觀上不存在**，使用者日後提供時可登錄為新證據 | 不得寫成「永久不存在」「從未發生」 |
| `版本日（法規層）` | `laws[].versionDateISO`：整部法規當時的最新版本日 | 不等於「本條」的修正日 |
| `條文版本（條文層）` | `articles[].version.amendmentAnnouncedDateISO`：由法規沿革逐筆修正紀錄推得「最後一筆觸及本條者」 | 來源頁未提供逐條版本日；屬**推導值**，每次推導均附記錄號與命中片段供人工複核 |

> 核對人欄位一律如實填寫；本輪**沒有**法務專業人員審閱紀錄，因此任何列都不得寫成「經法律專業審查」。

## 1. 第一批凍結條文（9 條，全部 `VERIFIED`）

法規層版本：`中華民國刑法` = 2026-07-22（`pcode C0000001`）；`洗錢防制法` = 2024-07-31（`pcode G0380131`）。

| # | articleKey | 引用形式 | 法規 | 條／項 | 條文版本日（推導） | 施行日 | 法規版本日 | 官方 URL | 原文快照 | textSha256 | 狀態 | 核對人／時間 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | `中華民國刑法#339` | 刑法第339條第1項 | 中華民國刑法 | 339 / 1 | 2014-06-18（沿革第 31 筆） | 2014-06-18（來源明示「自公布日施行」） | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=339 | `raw/law-C0000001-LawSingle-339.html` | `fb22ebd542f85bab068b032a90aeb3664e1ee9d31d09971036c8e2b8f19ac171` | `VERIFIED` | manifest 產生器（自動）；人工複核 `NOT_RECORDED` |
| 2 | `中華民國刑法#320` | 刑法第320條第1項 | 中華民國刑法 | 320 / 1 | 2019-05-29（沿革第 38 筆） | `NOT_STATED_IN_SOURCE`（不推定） | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=320 | `raw/law-C0000001-LawSingle-320.html` | `65dfe5c1c381a8ce1e33588657e632d60e5ec3379fd3c97ac4fbf9b0d3459eab` | `VERIFIED` | 同上；施行日待人工補 |
| 3 | `中華民國刑法#335` | 刑法第335條第1項 | 中華民國刑法 | 335 / 1 | 2019-12-25（沿革第 40 筆） | `NOT_STATED_IN_SOURCE` | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=335 | `raw/law-C0000001-LawSingle-335.html` | `817b40f5cd1481e9dfab0b13684c5b50d5247ecf1ce28c7ffef22f2fb42d02da` | `VERIFIED` | 同上 |
| 4 | `中華民國刑法#337` | 刑法第337條 | 中華民國刑法 | 337 / — | 2019-12-25（沿革第 40 筆） | `NOT_STATED_IN_SOURCE` | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=337 | `raw/law-C0000001-LawSingle-337.html` | `e58dbfbdd963a3b62cda57e655e85dda33fea6b127182184544095c4992e4f24` | `VERIFIED` | 同上 |
| 5 | `中華民國刑法#277` | 刑法第277條第1項 | 中華民國刑法 | 277 / 1 | 2019-05-29（沿革第 38 筆） | `NOT_STATED_IN_SOURCE` | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=277 | `raw/law-C0000001-LawSingle-277.html` | `4118b10b2d886721ff418bd66d2f06e62fcb5e478280b0fdb02212d6de7ef106` | `VERIFIED` | 同上 |
| 6 | `中華民國刑法#354` | 刑法第354條 | 中華民國刑法 | 354 / — | 2019-12-25（沿革第 40 筆） | `NOT_STATED_IN_SOURCE` | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=354 | `raw/law-C0000001-LawSingle-354.html` | `9d5f05b029a464ff74d6c32ffa1eeabc2859a5458883a68860cf59240a9975ea` | `VERIFIED` | 同上 |
| 7 | `中華民國刑法#309` | 刑法第309條第1項 | 中華民國刑法 | 309 / 1 | 2019-12-25（沿革第 40 筆） | `NOT_STATED_IN_SOURCE` | 2026-07-22 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000001&flno=309 | `raw/law-C0000001-LawSingle-309.html` | `40f07c1ed25d34186b8efc646ba53dbfe748edb4a53c7ca1673e92ac761a9d7e` | `VERIFIED` | 同上 |
| 8 | `洗錢防制法#15` | 洗錢防制法第15條（**現行條次待核定**） | 洗錢防制法 | 15 / — | 2024-07-31（沿革第 11 筆） | 2024-07-31（來源明示） | 2024-07-31 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=G0380131&flno=15 | `raw/law-G0380131-LawSingle-15.html` | `4a059cb2c4236b5a5a56c66b6f227ad09e5389b9cddac75160c66ab98decdda8` | `VERIFIED` | 同上；**內容為海關扣留，非洗錢罪**，見 §3 |
| 9 | `洗錢防制法#19` | （無既有引用；供條次核對） | 洗錢防制法 | 19 / — | 2024-07-31（沿革第 11 筆） | 2024-07-31（來源明示；第 6、11 條另有行政令定施行日） | 2024-07-31 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=G0380131&flno=19 | `raw/law-G0380131-LawSingle-19.html` | `5b16f3090abb39d412b0cbb4fc3fc922514725570d9fc0625a0f3e167519a252` | `VERIFIED` | 同上 |

**未解引用（1 筆，不得代填）**

| citedAs | 類型 | 狀態 | 理由 | 處置 |
|---|---|---|---|---|
| 指認之程序與補強法則：警政署指認作業規定（點次與條件待人工核定） | `note`（程序規範，非法律條文） | `LEGAL_SOURCE_UNVERIFIED` | 全國法規資料庫以條文 URL 無法取得；官方詞彙查詢「指認」「指認犯罪嫌疑人」皆無命中 | 保留原字串、標「待核對」；不得生成條號或條文內容 |

## 2. 行為時法規則（可測述句）

供 T02／T03 測試直接引用：

1. 案件應記錄 `conduct_time`（行為時點）。分析結果的每個 `article_key` 必須能對應一個 `law_version_id`（= 該條文版本日或整部法規版本日，二者擇一但須在資料中明示）。
2. **述句 R1**：若 `law_version_id` 所指版本**晚於** `conduct_time` 可適用之版本，該要件必須**同時**列出「行為時版本」與「引用版本」，且 `verification_status` **不得**為 `VERIFIED`，須為 `LEGAL_SOURCE_UNVERIFIED`（或新增的 `VERSION_MISMATCH_PENDING_REVIEW`），直到人工確認。
3. **述句 R2**：若清單內**沒有**行為時版本快照，UI 必須顯示「行為時版本：查無快照（`EVIDENCE_MISSING_LOCAL`）」，不得以現行版本冒充。
4. **述句 R3**：`conduct_time` 未填時，不得推定為「現行法」；要件標「行為時點未確認」。
5. 本輪 9 條快照**只涵蓋現行版本**；行為時版本快照除 `刑法#339`（2014-06-18）與 `洗錢防制法#15/#19`（2024-07-31）外，其餘條文之施行日為 `NOT_STATED_IN_SOURCE`，因此**不得**在任何案件把「現行版本」直接寫成「行為時版本」。

## 3. 已知限制與衝突（不得掩蓋）

1. **逐條版本日為推導值**：法規沿革頁未提供逐條版本日，`articles[].version` 由「最後一筆觸及本條的修正紀錄」推得；每筆附 `amendmentRecordNo`、公布日與命中片段。人工複核前，UI 必須以「版本（推導）」呈現，不得寫成「官方逐條版本日」。
2. **施行日多為未載明**：`刑法#320/#335/#337/#277/#354/#309` 的 `effectiveDate.status = NOT_STATED_IN_SOURCE`；不得推定「公布日施行」。
3. **洗錢防制法條次衝突**：`洗錢防制法#15` 現行條文內容為海關查獲未申報物之扣留，非洗錢罪；現行洗錢罪條文為同法第 19 條。manifest 已如實登錄 `citationCrossCheck`。**本輪不修改任何黃金案例**；引用洗錢罪時一律標「條次待核定」。
4. **manifest 只涵蓋 GC-01～GC-07 的引用**，不是完整罪名知識庫；未登錄條文一律 `LEGAL_SOURCE_UNVERIFIED`，不得由模型補齊。
5. **不得引入大陸法域**：本登記簿只登錄臺灣（中華民國）法規。`Legal-Skills-Chinese-main/` 的中國大陸法條、司法解釋、指導案例與量刑規則**不得**進入 judicial3 的產品資料、契約欄位或測試資料；其方法論對照見 `LEGAL_METHOD_MAPPING.md`。

## 4. 可重跑驗證

```powershell
# manifest 完整性
(Get-FileHash judicial3-product/evaluation/legal-sources/manifest.json -Algorithm SHA256).Hash
# 應為 0EB063CAFAC0C6C7190C09702D5178AFB03CBA24F6212439477785EA936340A3

# 逐條重算條文雜湊（以 manifest 的 text 欄為輸入，去除外層空白後 UTF-8）
# 既有測試：tests/Judicial3.Storage.Tests/LegalSourceOperationTests.cs（28 項）
dotnet test judicial3-product/Judicial3.sln -c Release --filter "FullyQualifiedName~LegalSourceOperationTests"
```

## 5. 本檔的驗收對應

| T00 驗收項 | 本檔位置 | 狀態 |
|---|---|---|
| 每列 `articleKey`／法規／條項款／版本日／官方 URL／快照／`textSha256`／核驗狀態 | §1 | 完成（9 列） |
| 第一批＝詐欺取財＋競合／區別罪名 | §1（339、320、335、337、277、354、309、洗錢 15／19） | 完成 |
| 行為時規則可測述句 | §2 R1–R5 | 完成 |
| `manifest` 不改寫歷史、重算 SHA-256 | 頁首 | 完成（只讀） |
| 治理衝突凍結決議 | `GOVERNANCE_FREEZE_DECISION.md` | 完成 |

> 本檔完成不等於法律品質已驗收；法律品質仍為 `NOT VERIFIED`（見 `ACCEPTANCE_AND_TEST_MATRIX.md` §5）。
