# 10: 停損歸檔、ApprovalBaseline 骨架與死物清單

**What to build:** 三項治理收尾：(1) Rounds 1–6 正式結案歸檔——結論如實記載「六輪 prompt 迭代未產生有統計效力的改善，唯一表面改善（D 組 14/14）被 5×5 穩定性測試推翻為單次抽樣噪音」，停損依 Goal v1.1 生效，單次抽樣 A/B 不再開輪；(2) ApprovalBaseline 從 PROVISIONAL 轉正式骨架——依使用者 2026-11-11 確認「Gemini／AI 外傳已獲機關正式核准」，建立 baseline，文號/核准條件/條款雜湊留待補欄位並列為使用者待辦；(3) 死物清單報告——只刪除使用者已核准的 `L0/company-check.bat.bak-v1`，其餘候選（舊 round0 腳本、Agnes 殘留、WIP 分支）逐項列理由待使用者點頭，不先刪。

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] Rounds 1–6 結案紀錄落檔（含每輪結論與停損依據），runs 原始資料保留
- [ ] ApprovalBaseline 正式骨架建立：PROVISIONAL 解除，待補欄位（文號/條件/條款雜湊）明確列出為使用者待辦
- [ ] `L0/company-check.bat.bak-v1` 刪除（使用者已核准）
- [ ] 死物候選清單報告：逐項附理由，等待使用者核准，不先刪
- [ ] 公司機部署事實更新紀錄：EXE 已實際運行正常（RUNTIME 級）、禁裝軟體約束、「完成授權」範圍 = AI 外傳正式核准
