# 04: Schema v7 — fact/fact_source append-only 觸發器＋participant 政策

**What to build:** 補齊 08-observation #1 的資料庫防線：`fact` 與 `fact_source` 補 `BEFORE UPDATE`/`BEFORE DELETE` 觸發器（RAISE ABORT，與 question/brief/source_record 同慣例），並定案 participant 的改名/刪除政策（建議：append-only，改名經 case.rename 類命令留歷史、不允許直接 DELETE）。遷移至 user_version 7，含遷移前自動備份、失敗可恢復（既有 v3→v6 遷移鏈慣例）。直改資料庫的改寫/刪除從此被擋（v8 §8 主要情境之一）。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] fact / fact_source 觸發器：UPDATE 與 DELETE 都 RAISE ABORT
- [ ] participant 政策落地（實作或明確文件化決定，不留懸案）
- [ ] 遷移 user_version 6→7：遷移前備份、交易納入版本登記、失敗保持 v6 可恢復
- [ ] 遷移測試：v6 帶資料升 v7、新庫直建 v7、舊版防線測試全數保持
- [ ] 直改資料庫反例：UPDATE fact / DELETE fact_source / DELETE participant 全被擋（xUnit）
- [ ] 全測試綠；MigrationAndGuardTests 涵蓋新版本
