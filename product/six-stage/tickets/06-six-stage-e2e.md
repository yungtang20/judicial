# T06：六階段端到端驗證與法律品質報告

**What to build:** 一條可重跑的六階段驗收路徑，外加一份誠實的品質報告。整合層用既有 `FictionalAnalysisFlowTests` 擴充（真 SQLite＋真 gateway＋假 provider）；UI 層在 `UiHarness` 新增 `--six-stage-e2e` 劇本，重用既有 CDP 與唯讀 DB 佐證；品質層沿用 `evaluation/round0/pipeline`，每案 ≥3 取樣並以 `lock-check.mjs` 閘門判定。報告須區分 PASS／GAP／FAIL／NOT_RUNNABLE，且不得把未經人工法律審查的結果寫成法律品質驗收。

**Blocked by:** T01、T02、T03、T04、T05

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] 整合測試（無網路、無 Key）：建案→來源→分析（假 provider）→候選採納→要件法源→爭點確認→缺口狀態→問句→回答→只重評受影響→舊版本仍可讀；每步斷言關聯識別碼。
- [ ] 負向測試：捏造引文整批拒收；未確認問句不得作答；未標提出不得作答；已填答重生被拒；跨案引用被拒；降級 schema 被拒。
- [ ] 單一關鍵事實變因：只改一個事實，斷言受影響集合正確、非受影響分析仍為有效。
- [ ] 事實不足：餵入資訊不足案情，斷言不補造事實、缺口標 `NO_EVIDENCE`、必要時標 `NOT_ASKED`。
- [ ] 多罪名競合：共用爭點只出現一次；差異事項各自產生問句。
- [ ] 無法核實法源：模型給不存在的條號／字號，斷言顯示 `LEGAL_SOURCE_UNVERIFIED`、不計入已驗證、流程不中斷。
- [ ] UI E2E：產出 `evidence-six-stage.json`＋`evidence-index.json`；含唯讀 DB 開啟與「寫入被拒」斷言；無 Key 時 AI 步驟 `NOT_RUNNABLE` 且不得有草稿。
- [ ] 品質評測：≥3 取樣、`lock-check.mjs` PASS、`samplingTag=MULTI_SAMPLE`；單樣本一律拒收。
- [ ] 報告：逐項列出證據路徑、命令、環境、Git SHA、結果；**分成兩張表**——工程表可 PASS／FAIL／NOT_RUNNABLE，法律品質表固定 `NOT VERIFIED`（除非法務人員簽認）；不得以競品輸出作正確標準。
- [ ] 競品 A／B／C 與六階段舊產出在報告中標 `EVIDENCE_MISSING_LOCAL`（本機查無，非客觀不存在），不得寫成「不存在」。
- [ ] 既有 336 項測試 0 回歸；CI（restore／build／test）維持綠。

**驗收證據入口**：`tests/Judicial3.Architecture.Tests/FictionalAnalysisFlowTests.cs`、`tools/Judicial3.UiHarness/SixStageE2E.cs`（新增）、`.audit/`（新證據目錄）、`evaluation/round0/pipeline/lock-check.mjs`、`ROUND_8_BASELINE.md`（作格式與嚴格度樣板）

**完成後可展示的行為**：在一台沒有 API Key 的機器上，一條命令跑完六階段結構驗證並產生證據包；插入 Key 後同一劇本改跑真 provider，AI 步驟由 `NOT_RUNNABLE` 轉為 `PASS`，其餘斷言不變；報告首頁明確寫「工程驗證 PASS／法律品質 NOT VERIFIED」。
