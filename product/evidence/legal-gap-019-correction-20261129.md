---
doc_id: EVID-LEGAL-GAP-019-20261129
title: GAP-019 刑事訴訟法告訴程序公開目錄補正
status: ENGINEERING_VERIFIED_LEGAL_REVIEW_PENDING
recorded_on: 2026-11-29
branch: main
head: 37a544cf17e61362bbdb7b05ca8a4b7e4699775d
legal_conclusions: WITHHELD
event_date_applicability: NOT_VERIFIED
---

## 範圍

補入《刑事訴訟法》第232、233、234、235、236、236-1、236-2、237條，將其連結至 `LEGAL_CHARACTERIZATION`，並移除 `PoliceCatalogCrossCheckTests` 已過期的未目錄化預期。第238至241條另案評估；本證據不判定個案告訴權、期間起算、行為時法或程序合法性。

## 官方文字與雜湊

| 來源 ID | SHA-256（UTF-8 text） |
|:--|:--|
| C0010001:232 | 278d4831be7238723dfd31b2521df5bf608acbd2a02ceaa1c143a266137c1d32 |
| C0010001:233 | 7578dfd2b24d2c2ea6e98a4ce8a6a771e933a7870825a5073db4afda4350a23b |
| C0010001:234 | 26c4608d2aed31ccc07327c61edcb6043737f2a99534e6597aa88aab7810577d |
| C0010001:235 | f4bdfb8c5301448a6d51030b3a83f464ddcb7e292a6269a2cb07b1543c0a4dc8 |
| C0010001:236 | f32edd0467adc98f6b58f171e52f31140f07faf6b68f8abf2b196380b7680d42 |
| C0010001:236-1 | f9bd7be0df1ce1fe085766dbb7da24b801be79a1f99daa4aef81edcdbf184186 |
| C0010001:236-2 | 29196a3cd618bc74726a65adf93c1440cf82e880c17262b818f107c7675a616c |
| C0010001:237 | 56896ad9868e34d5365c86d5dfc1b224d1add01a3f1a5ab56a29b321c2098c60 |

每筆 `url` 均為 `https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=<條號>`，`retrieved_at=2026-11-29T06:02:13+08:00`。寫入前先以 `taiwan-legal-db query_regulation` 取得官方資料，再由全國法規資料庫 LawSingle 單條頁獨立擷取並核對。以「刑事訴訟 告訴 辦法」及「告訴 規則」搜尋現行子法均為0筆；這不是對所有相關規範不存在的證明。

## 實際驗證

- 全目錄官方複查第一次於180秒逾時，無結果，未列為通過；延長時間後重跑成功。
- `catalog_crosscheck` 第一輪：`checked=28`、`skipped=0`、`statuses={TEXT_MATCH:28}`、`problems=[]`，420.32秒。
- `catalog_crosscheck` 第二輪：`checked=28`、`skipped=0`、`statuses={TEXT_MATCH:28}`、`problems=[]`，424.11秒。
- 資料完整性：5個來源目錄均 `TEXT_OK PROVENANCE_OK`；`coverage_hash OK`；`missing_basis=[]`；12個 items 維持10個 PROVIDED、2個 PENDING，另有1個 additional area；`RESULT PASS`。
- `dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release`：99通過、0失敗、0略過。

## 狀態界線

- `GAP-019` 的公開目錄缺漏與測試例外已補正。
- `event_date_applicability` 全部維持 `NOT_VERIFIED`；法律結論維持 `WITHHELD`。
- GATE-01／GATE-07 法律層、獨立法律審查及正式勤務核准均未因此通過。

## 相鄰程序補正（第238至241條）

後續獨立單元補入第238、239、240、241條；第238、239條連結 `LEGAL_CHARACTERIZATION`，第240、241條連結 `CASE_INTAKE`。四條均先由 `taiwan-legal-db` 與 LawSingle 兩種官方途徑核對，`retrieved_at=2026-11-29T07:01:30+08:00`。

| 來源 ID | SHA-256（UTF-8 text） |
|:--|:--|
| C0010001:238 | 642dec722ed0715b7279ef592fd4cff7649172605af4185bca209c53203eaa5d |
| C0010001:239 | f74cc8bac756fa35659aad11f54f4ac8ae5257efb3454ce114210f7da1ea5088 |
| C0010001:240 | b43f8bd1237fbac5895c8c3542954c057ec9d685c9828a07badde73d11efd0a2 |
| C0010001:241 | 1bd54636df196a5543d096c7ff351aa8fb2a8fb254de5bab10102885dfa22fa8 |

- 擴充後 `catalog_crosscheck` 第一輪：`checked=32`、`skipped=0`、`statuses={TEXT_MATCH:32}`、`problems=[]`，482.24秒。
- 擴充後 `catalog_crosscheck` 第二輪：`checked=32`、`skipped=0`、`statuses={TEXT_MATCH:32}`、`problems=[]`，494.98秒。
- 擴充後資料完整性 `RESULT PASS`，Legal 99項測試通過。
- 個案撤回效力、共犯認定、告發義務、期間及版本適用仍待獨立法律審查。
