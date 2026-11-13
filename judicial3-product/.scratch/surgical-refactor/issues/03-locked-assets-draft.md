# 03: 鎖定資產升版草案（SCORING_LOCK v1.1＋GOLD_CASES v0.2）

**What to build:** 依核定規則「變更須另開版次、不覆寫」，起草 SCORING_LOCK v1.1（修正罪名比對兩字重疊即計命中的寬鬆問題；納入多取樣計分規則與 `SINGLE_SAMPLE` 拒收規則）與 GOLD_CASES v0.2 草案（補無被害人、跨日期、假名化敏感場景）。兩份草案送業務所有者逐項核定；核定前維持 v1.0 生效，草案標 `PENDING_HUMAN_REVIEW`。

**What to build（人類核定佇列）:** 本票產出的是待核定草案，不是生效資產。Agent 不得自行核定。

**Blocked by:** 01（多取樣計分規則需先成型，尺規才有依據）

**Status:** ready-for-agent

- [ ] SCORING_LOCK_v1.1 草案：罪名命中比對不再以兩字重疊計分（含改進方法說明與反例對照）
- [ ] SCORING_LOCK_v1.1 草案：多取樣計分（每案 ≥3 次、多數決、集合一致性）寫入尺規
- [ ] GOLD_CASES_v0.2 草案：新增無被害人、跨日期、假名化敏感場景案例，法律欄位標 `PENDING_HUMAN_REVIEW`
- [ ] v1.0 鎖定檔與已核定黃金案例原檔保留未動（SHA-256 可驗）
- [ ] 送核定清單：列出逐項待決點與建議答案，業務所有者可一次核定
- [ ] 草案版本 SHA-256 記錄於 APPROVAL_RECORD 格式的前版對照表
