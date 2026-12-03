---
doc_id: EVID-CIVIL-REMEDY-RESEARCH-20261203
title: 民事法源、公開裁判與研究候選整合
status: ENGINEERING_VERIFIED_LEGAL_REVIEW_PENDING
recorded_on: 2026-12-03
legal_conclusions: WITHHELD
event_date_applicability: NOT_VERIFIED
---

## 範圍

- `legal-skill/knowledge/public/civil_public_sources.json` 現有 23 筆民事法源；第 169、226、227、227-1 條以 taiwan-legal-db 與官方單條頁文字比對一致。檔案雜湊見 `PROVENANCE.json`；此數量不代表所有常用民事法源均已覆蓋。
- `legal-skill/references/civil-remedies.md` 整理十四則目的性選樣公開民事裁判：共同侵權兩則、給付不能一則、不完全給付與人格權四則、違約金一則、名譽一則、不當得利三則、代理爭議與契約形式兩則。案例不是黃金評分案例，也不能作為其他案件事實。
- `CivilRemedyCatalog` 及 `FraudDebtAnalyzer` 提供民事研究要件與候選；`QuestionPlanner` 提供角色問句。給付不能候選不把到期日或依期限設計的未履行項目列為固定要件；既有 ID `CIVIL_DELAY_NO_FAULT` 保留，顯示名稱為不可歸責之給付不能。
- 民法第 226、227、227-1 條連結至各自研究候選及受訪角色問句；沒有事實或證據時仍列缺口，不產生成立結論。相關新增行為測試見 `CivilRemedyAnalysisTests`。
- 不當得利研究問句提示查明受益、損失、兩者關聯、給付目的及不同說法，並涵蓋被害人與嫌疑人角色；僅為研究問句，不認定請求權成立。
- 代理研究問句涵蓋被害人與嫌疑人，提示查明授權、承認、催告、撤回、印鑑交付目的與對外表示，以及第三人當時認識和可供查證的資料；不依印鑑交付自動推定代理權。
- 民法第 169 條納入代理研究候選與問句來源，條文含第三人明知或可得而知的但書；表見代理仍須依個案事證及法律審查。
- `MIGRATION.json`、`PROGRESS.json` 及 `PROVENANCE.json` 記錄研究產物及目前狀態。

## 本次實際驗證

- `dotnet test tests/Judicial3.Legal.Tests/Judicial3.Legal.Tests.csproj -c Release`（`judicial3-product/`）：113 通過、0 失敗、0 略過；僅合成案例的工程測試。
- `dotnet test tests/Judicial3.Architecture.Tests/Judicial3.Architecture.Tests.csproj -c Release --filter FullyQualifiedName~LegalSkillContractFlowTests`：2 通過；建置另有 Desktop 可空性與 WindowsBase 版本衝突警告。
- 民事研究文件前八段引文分別與對應司法院原文去除空白後比對：8/8 相符；新增第九段引文另與其對應司法院原文比對；文件 SHA-256 與 `PROVENANCE.json` 一致。
- 新增不當得利判決之引文另與該案司法院原文比對；其歷審清單未列其他裁判，不能據此認定確定。
- 新增繼承租金不當得利對照判決；以其司法院原文核對引文，歷審清單未列其他裁判不代表確定。
- 新增代理爭議與契約形式對照判決；歷審資料列有上訴案件但無裁判結果，效力與確定狀態待核實。
- 新增借據冒名與假設無權代理之對照判決；後續裁定全文取得失敗，高院上訴結果及確定狀態未核實。
- 新增誤匯與清償抗辯對照判決；以司法院原文核對引文，判決末尾記載不得上訴。
- `python -m json.tool PROGRESS.json` 與 `python -m json.tool legal-skill/MIGRATION.json`：均 exit 0。
- 以 `taiwan-legal-db` 查詢《民法》第 225、230 條原文，區分給付不能及給付遲延的研究項目；個案行為時法仍未驗證。
- 候選 `KSDV,112,醫,4,20251030,1` 的部分主文經 `KSHV,114,醫上易,5,20260429,2` 廢棄，未將其原審見解列為現行權威；另一候選 `KSDV,114,訴,1719,20261127,1` 全文取得失敗，未納入。

## 界線與未完成

- 公開裁判之歷審清單未顯示後續裁判不代表已確定；使用前重查。
- 沒有獨立法律審查、完整常用法源覆蓋或正式勤務核准；不可將工程測試當作這些驗收。
- 既有 ID 命名仍帶 `DELAY`，與給付不能描述不完全一致；若外部契約允許改名，應一併遷移所有呼叫者並驗證。
- 需建立可重跑正反例與評分機制；此處案例資料不構成已核准評分標準。
