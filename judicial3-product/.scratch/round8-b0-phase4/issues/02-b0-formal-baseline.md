# 02: 正式 B0 基線（十案 ×3 多取樣，v1.1 計分）

**What to build:** judicial3 的第一個有統計效力的 B0 分數。以生效版 v0.2 十案、v1.1 計分、每案 ≥3 次取樣執行正式基線；報告呈現多數決命中、跨 run 集合一致性、狀態漂移（GC-07 狀態三樣本全漂移的既有觀察）、契約損壞與內容錯誤分開統計。所有結論只及於本案例集與版本（smallSampleRule），不做普遍準確率宣稱。單次抽樣結果不得出現在任何鎖版或品質結論。

**Blocked by:** 01（資產升格＋管線 v1.1 接線）

**Status:** ready-for-agent

- [ ] GC-01～GC-10 各 ≥3 次取樣執行（provider 依可用額度，AGNES/Gemini/NVIDIA 擇一，記錄於報告）
- [ ] lock-check 對基線報告 PASS（MULTI_SAMPLE、無 caseFilter）
- [ ] 報告含：逐案多數決命中（strict/name 分列）、錯誤添加、非罪候選、集合變異（distinct variants、modal share、pairwise Jaccard）、狀態漂移
- [ ] 失敗型態分類：structure / content / api 分開統計
- [ ] 問句任務（questions）同批執行（若管線支援）：角色覆蓋、中立性旗標
- [ ] 結論僅及於本案例集與版本；PENDING_HUMAN_REVIEW 項目（GC-04 命中計法等）逐項列出
- [ ] 報告與 raw run 落檔，供後續 prompt 變更的 A/B 基準
