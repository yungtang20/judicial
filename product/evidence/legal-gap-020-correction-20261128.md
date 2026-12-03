---
doc_id: EVID-GAP-020-CORRECTION-20261128
title: GAP-020 目錄描述更正紀錄（毒品 §32-1、組織 §11）
recorded_on: 2026-11-28
status: COMPLETED_ENGINEERING_AND_DATA_INTEGRITY
gap: GAP-020
legal_conclusions: WITHHELD
event_date_applicability: NOT_VERIFIED
---

# GAP-020 目錄描述更正紀錄

## 1. 範圍

更正 `legal-skill/knowledge/public/police_coverage_map.json` 中 `SPECIAL_CASE_PROCEDURES.open_questions` 對兩條法源的描述：

1. 毒品危害防制條例第 32-1 條（`C0000008:32-1`）：原稱「主體為檢察官跨國偵查計畫，非警察處理程序」。
2. 組織犯罪防制條例第 11 條（`C0000013:11`）：原稱「僅規範檢舉人身分保密與封存，不涵蓋警察處理程序」。

僅改描述文字。未變更 `status`（維持 `PENDING`）、`legal_basis`（維持空陣列）、任何 `text`／`text_sha256`、`event_date_applicability`。

## 2. 官方原文第二輪比對

| 條文 | 官方單條頁 | 取得時間（UTC） | 目錄既有 text_sha256 | 比對結果 |
|---|---|---|---|---|
| 毒品 §32-1 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000008&flno=32-1 | 2026-11-27T22:17:28Z | `0bd67ccb980b528612014a888d88bf3bc566f3ffc0e301e17b0c43c1e67368a5` | TEXT_MATCH（155 字） |
| 組織 §11 | https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0000013&flno=11 | 2026-11-27T22:17:30Z | `424cc5728c1982cd89c3dec6410a02944ce6388b6c3992dac2e4e163d8b6625c` | TEXT_MATCH（115 字） |

官方頁逐字要點：

- §32-1：「為偵辦跨國性毒品犯罪，檢察官或刑事訴訟法第二百二十九條之司法警察官，得由其檢察長或其最上級機關首長向最高檢察署提出偵查計畫書……」
- §11：「前條檢舉人之身分資料應予保密。檢察機關、司法警察機關為保護檢舉人，對於檢舉人之身分資料，應另行封存，不得附入移送法院審理之文書內。公務員洩漏或交付……處一年以上七年以下有期徒刑。」

目錄內 `text` 與官方頁逐字相符，`text_sha256` 重新計算亦與登錄值相符，故未改動來源條文。

## 3. 更正後文字

> 未直接涵蓋（不足以單獨涵蓋該類處理程序，官方單條頁 2026-11-28 逐字比對，text_sha256 相符）：毒品危害防制條例第32-1條（C0000008:32-1）之主體為檢察官或刑事訴訟法第229條之司法警察官，規範跨國性毒品犯罪偵查計畫及毒品與人員入出境許可，屬特定程序，不足以涵蓋一般毒品案件之警察處理程序；組織犯罪防制條例第11條（C0000013:11）規範檢舉人身分資料之保密、封存及洩漏刑責，屬檢舉人保護之直接程序法源，但不涵蓋整體組織犯罪偵查程序。

## 4. 完整性與測試

- `police_coverage_map.json` SHA-256：`da40a79f05e4160ce8d2dfd15d67e1d8cf9d9bedd35268bb1a4e342098397895` → `5e22f5ea722f999b115f935cbec17fd4c96bf79e5d12c6e1e10b7f538fdc8cd9`。
- `PROVENANCE.json` 已更新該檔雜湊並新增 LEGAL-003 紀錄。
- 更正時另發現 references 兩筆登錄雜湊與磁碟不符（`sources.md` 舊值實為 `police-procedure.md` 現值；`police-procedure.md` 舊值無對應檔案），已依實際內容重算並新增 LEGAL-004 紀錄；未修改 references 文字。
- 完整性腳本：六個 public JSON＋兩份 references 全部相符，`RESULT PASS`（`legal-gap-020-correction-20261128.integrity.log`）。
- `items` 12、`PROVIDED` 10、`PENDING` 2，與更正前一致。
- `dotnet test judicial3-product/tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj`：最終狀態通過 99、失敗 0、略過 0（exit 0；`legal-gap-020-correction-20261128.dotnet-test.log`）。

## 5. 未變更與限制

- `CASE_DIVERSION`、`SPECIAL_CASE_PROCEDURES` 仍為 `PENDING`；本次更正不構成 PROVIDED 判定。
- 未變更任何 `legal_basis`、GATE 判定或法律結論。
- `event_date_applicability` 維持 `NOT_VERIFIED`；本次未驗證行為時法。
- 本紀錄不構成法律審查簽認。
- 另發現 3 筆既有 evidence log 的 `PROGRESS.json` 登錄雜湊與現檔不符（`legal-skill-goal-baseline-20261128.dotnet-test.log`、`20261128-p0-reconcile.build.log`、`20261128-p0-reconcile.dotnet-test.log`；mtime 2026-11-28 02:55／03:32／03:33，內容顯示為後續測試重跑覆寫）。非本次寫入，未逕行改寫登錄值，交治理者決定是否重簽。

未宣稱法律審查完成；法律結論 WITHHELD。event_date_applicability 未經官方核對者維持 NOT_VERIFIED。