---
doc_id: EVID-HARASSMENT-ENGINE-20261130
title: 性騷擾、跟蹤騷擾與相關罪名分析／問句整合
status: ENGINEERING_VERIFIED_LEGAL_REVIEW_PENDING
recorded_on: 2026-11-30
legal_conclusions: WITHHELD
event_date_applicability: NOT_VERIFIED
---

## 範圍

本次把法源、候選罪名、要件、問句、追溯與證據失效整合到同一 C# 目錄，供主程式以合成資料判斷候選罪名與產生中立問句。警察職權行使法不納入本次更新或問句。

## 官方目錄

- `criminal_public_sources.json`：中華民國刑法57筆。
- `sexual_harassment_public_sources.json`：性騷擾防治法34筆。
- `follow_harassment_public_sources.json`：跟蹤騷擾防制法23筆。

每筆先以 taiwan-legal-db 與全國法規資料庫 LawSingle 核對，再以 `catalog_crosscheck` 複查：刑法57/57、性騷擾34/34、跟騷23/23，均 `TEXT_MATCH`、`problems=[]`。原全法頁抽取結果有串接問題，未保留；最終目錄全部由單條頁重取並重算 SHA-256。

## 主程式變更

- 新增 `Analysis/OffenseCatalog.cs`：組合各案類要件，供分析、追溯、失效與問句共用。
- 新增 `Analysis/HarassmentCatalog.cs`：乘機性騷擾、權勢、強制猥褻、跟騷、保護令、傷害、恐嚇與竊盜要件及中立問句提示。
- `FraudDebtAnalyzer`：新增相應候選罪名與法源映射。
- `QuestionPlanner`：新增各角色要件，將每位上限由4調至24，保留原有詐欺問句順序與上限負例（25）。
- 新增 `Analysis/EvidenceCatalog.cs`：證據能力、證明力、自白、補強、傳聞與當事人調查範圍，作為程序要件而非候選罪名。
- `TraceGraph`、`EvidenceInvalidation`：改用同一目錄。
- 新增 `sexual-harassment.md`、`stalking-harassment.md` 與官方裁判要件分析。
- 2026-12-03 竊盜問句依公開案例研究補查取物、處置及返還經過；被害人、嫌疑人、證人與報案人均有取物研究問句，意圖問句不要求受訪者自行作法律定性。仍為合成研究草稿。
- 角色問句達數量上限時，先按原角色順序處理已有關聯事實或支持／反對資料的要件，再補其餘要件；關聯僅為呼叫者未驗證資料，不認定成立，無關聯資料時維持原順序。

## 測試與修正

- `CatalogIntegrityTests`、`ProvenanceIntegrityTests` 的目錄數由5同步為7，其他完整性規則不變。
- 新增 `HarassmentAnalysisTests`：候選罪名、法源存在性、未完成接觸、財產糾紛反證、保護令與失效傳播。
- 新增 `EvidenceAnalysisTests`：證據法源、中立問句與只有自白時的補強缺口。
- 問句測試先發現新要件擠壓既有要件，最終保留原順序並調整上限，既有詐欺與新要件均生成。
- 最終 `dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release`：**105通過、0失敗、0略過**。
- 刑事程序目錄擴充為45筆，`catalog_crosscheck`：45/45 `TEXT_MATCH`、`problems=[]`。
- 全部公開目錄與 references 雜湊、provenance、coverage basis：`RESULT PASS`，`missing_basis=[]`。
- 性騷擾3段、跟騷7段判決引文全部與司法院原文相符。

## 未驗收與界線

- 這是合成資料上的工程映射與行為驗證，不是法律品質或正式勤務核准。
- 候選與法律結論維持 `WITHHELD`；要件維持 `NOT_DETERMINED`，事實不足列缺口，不輸出有罪結論。
- 獨立法律審查、完整案類擴充、可重跑評分案例與正式勤務核准尚未完成。
