# GAP-018 版本事實與 GAP-021 查證獨立審查

- 審查者：ManifestVersionReview（非本批資料生成實作者）
- 日期：2026-12-08
- 結論：**READY_SUBSET**；無未解 P0／P1 問題。

## 審查者實際核對

- 實跑 `apply_manifest_version_dates.py --offline`：exit 0，`changed_sources=0`、`unchanged_sources=77`、75 個唯一 ID、6 部第二輪 LawHistory。
- 逐筆對照 `version-facts-round2.json`、manifest 與目錄：68 筆 `published_date`、40 筆 `effective_date`、28 筆僅補公布日，0 筆不符；沒有其他來源欄位變更。
- 與 HEAD 全檔比對：`event_date_applicability`、`verification_status`、`valid_until`、`text`、`text_sha256`、`url` 均無差異。
- 原始 LawSingle／LawHistory 雜湊、6 個第二輪沿革回應與報告相符；測試 log 實讀為 Legal 232/232、Architecture 40/40。
- `C0000001:185-3` 的測試預期與 manifest／catalog 一致：公布日 2026-11-20，施行日與個案適用仍 NOT_VERIFIED。
- GAP-021 補充段未把第三方所稱 111 年規定或地方 SOP 提升為官方通用法源；GAP-021 維持 OPEN。

## 後續行尾修正驗證

主執行者將工具改為保留各既有 JSON 的原始行尾，移除本次意外全檔行尾差異後再跑：

- 離線冪等：PASS，77 筆無待補變更。
- 九檔 857 筆來源雜湊、text_sha256、event_date_applicability 與原始行尾檢查：PASS，problems=[]。
- Legal 232/232、Architecture 40/40：PASS。

## 非阻擋提示

- 報告的 `matched_sources` 是唯一 ID 數（75），與 77 個目錄項目口徑不同，解讀時不可混用。
- Legal 首次重建出現 `TemporalAnalysisTests.cs` 兩個既存 CS8602 nullable warnings；非本批引入，未擴大處理。
- 離線檢查會決定性重寫 `version-facts-check.json`，不是檔案系統層面的唯讀命令。

本審查只確認工程證據、公開原文與版本日期一致性，不構成行為時法核定或正式法律審查。GAP-018、GAP-021 均維持 OPEN；所有來源 `event_date_applicability` 維持 NOT_VERIFIED。
