# 01: 核定資產升格生效＋管線接 v1.1

**What to build:** 業務所有者已核定（APPROVAL_RECORD_2026-11-11 §6）SCORING_LOCK v1.1 與 GOLD_CASES v0.2。將兩份草案升格為生效版：另開正式版次檔案（`SCORING_LOCK_v1.1.json`、`GOLD_CASES_v0.2.json`，status 改 APPROVED、lockedAtUTC 補核定時間、記 SHA-256 前版對照），DRAFT 檔保留。評測管線改讀 v0.2 十案與 v1.1 兩層計分（matchKind strict/name 計命中、loose2 僅診斷），AQ-9（小樣本規則維持）寫入。單次抽樣拒收規則不變。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] 生效版檔案產生，`status: APPROVED`、`lockedAtUTC` 為核定時間、前版 SHA-256 對照齊
- [ ] DRAFT 檔與 v1.0/v1.0 原檔零變動（SHA-256 可驗）
- [ ] 管線讀 GOLD_CASES_v0.2.json（--gold 參數可覆寫，預設生效版）
- [ ] 管線 matchKind 改 v1.1 語意：strict＋name 計命中、loose2 列診斷不计分
- [ ] AQ-9 smallSampleRule 維持不變，寫入生效版
- [ ] `--reanalyze` 對既有 21 次取樣的 raw 以 v1.1 計分重算並出對照報告（零 API）
- [ ] lock-check 對新報告 PASS（多取樣、無 caseFilter）
- [ ] 別名表（aliasTable）維持 `effective: false`（未核定項如實保留）
