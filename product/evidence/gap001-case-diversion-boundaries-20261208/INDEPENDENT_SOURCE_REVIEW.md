# GAP-001／018 案件分流邊界與社維程序獨立審查

- 審查者：CaseDiversionReview（非本次資料生成實作者）
- 日期：2026-12-08
- 結論：**READY_SUBSET**；無未解決 P0–P2 問題。

## 最終核對

- 刑事訴訟邊界 5、行政程序邊界 3、社維管轄 2、警院聯繫 16、社維案件處理 57，共 83 個有效條文、83 個唯一 ID，無跨檔重複。
- 聯繫辦法第 13 條及處理辦法第 12、34–37、45、46、60 條為刪除條，未收錄。
- 官方回應、目錄與 validation catalog 一致；83/83 文字、ID、URL、SHA-256 正確，版本日期與官方沿革一致。
- 刑事訴訟第 5、8、9、10 條為法院管轄，第 250 條主體為檢察官；均只作邊界，未當成警察端直接分流依據。
- 兩輪 LawSingle 均 83/83 `TEXT_MATCH`、`skipped=0`、`problems=[]`；執行與來源稽核證據自洽。
- 全部 `event_date_applicability=NOT_VERIFIED`；`CASE_DIVERSION` 與 `SPECIAL_CASE_PROCEDURES` 維持 `PENDING`、`legal_basis=[]`。
- 最終測試由 Main 執行：Legal 232/232、Architecture 40/40；審查者未重跑。

## 施工收尾

審查中發現的 PROVENANCE 雜湊與 notes 漏項已補齊。測試曾對聯繫辦法第 3 條同時要求 1994 與 2012 年，已修正為逐條預期 2012-05-29，官方資料未改。

本審查只確認公開原文、版本日期與邊界，不構成法律審查或個案分流核定。
