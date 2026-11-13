# 07: Phase 4 退出 E2E — 破獲、更名、移送槽位、三文件

**What to build:** v8 Phase 4 退出條件的 E2E 驗證：同一 CaseId 虛構案在受理完成後，同案新增涉嫌人→涉嫌人問句（中立）→實際回答→法律分析更新（舊草稿 STALE）→破獲條陳確認→更名（破獲命名格式：民國年月日＋涉嫌人遮蔽中間字＋涉嫌＋罪名＋案＋警員全名）→匯出破獲 Word→附加移送書（document.register_transfer）→移送槽位第三份文件→關閉重開→SQLite 唯讀佐證：CaseId 不變、名稱歷史、STALE 鏈、三份文件版本 SHA-256 一致。

**Blocked by:** 04、05（資料層變更先落地）、06（破獲 UI 接線就緒）

**Status:** gap-found（E2E 已落地執行並附證據；4 項 GAP 待主線核定修復範圍）

- [x] 破獲全鏈路 E2E PASS（真實 UI 驅動，沿 Phase3E2E 模式延伸）— **GAP**：harness `--phase4-e2e` 實跑 30 步（24 PASS／2 NOT_RUNNABLE／4 GAP／0 未預期 FAIL），建案→案情→被害人問句／確認／回答→受理條陳→匯出受理 Word→新增涉嫌人→涉嫌人問句／確認／回答→來源修訂 rev2→破獲條陳（Solved）→更名→匯出破獲 Word→移送書登記→關閉重開→讀回全部實測；「匯出破獲 Word」與「查獲槽位文件」因 F-01／F-02 未達成
- [x] CaseId 跨破獲不變（R-09）；更名只動名稱與歷史 — **PASS（附註）**：更名 3 次後 CaseId（UI 第一次＝重開後＝DB）一致、除名稱外各表筆數不變；附註 F-04：名稱歷史未持久化（無 history 表）
- [x] 涉嫌人問句中立性查核（無預設有罪的提示語）— **PASS**：問句逐字寫入且無預設有罪字面、票 05「未確認不可回答」閘門生效、AI 問句 prompt 中立條款 2 條收錄；AI 問句生成實跑 NOT_RUNNABLE（無 UI 入口 F-06＋無 Key）
- [ ] 來源修訂→舊分析/條陳 STALE→重新生成後人工確認（R-12 鏈路）— **GAP**：F-03 舊條陳（rev1 已確認）與舊問句皆不轉 Stale、UI 無「已過期／請重新評估」提示；AI 重新生成 NOT_RUNNABLE（無 Key）
- [ ] 三份文件（受理/破獲/移送）槽位各一個當前有效版本、版本只追加（R-11）— **GAP**：版本只追加成立（受理 v1／v2、移送 v1 皆在、SHA-256 一致），但破獲槽位**無任何文件版本**（F-01），且全案 active 僅 1 筆（F-02：`ActivateDocumentVersion` 清掉跨槽位 active）
- [ ] 更名格式符合 §4 命名規則；單字/複姓等 NAME_PENDING 情境顯示待人工確認 — 格式 **PASS**（`1151112陳〇華涉嫌詐欺案（王大明）`：民國 7 碼＋中間字〇遮蔽＋涉嫌＋罪名＋案＋警員全名；更名後標題即時刷新）；NAME_PENDING **GAP**（F-05：單字姓名靜默接受，無提示；複姓等 NOT VERIFIED）
- [x] SQLite 唯讀佐證完整鏈；證據落 .audit — **PASS**：唯讀複本（先證明寫入被拒，`SQLite Error 8`）27 行查核＝19 OK／2 FAIL／6 行資訊，2 項 FAIL 皆為已記錄產品缺口 F-01／F-02，鏈路完整性 0 失敗；證據 `evidence-phase4-exit.json`、`run-console.txt`、`artifacts-phase4-exit/`（DB 複本＋文件複本）
- [x] AI 步驟若無 Key 如實標 NOT_RUNNABLE，不杜撰 — **PASS**：AI 生成回報「尚未設定 API Key；請先在 AI 設定儲存 Key.」且未產生任何草稿（fail-closed）

## 執行結果（2026-11-12）

- 執行：`Judicial3.UiHarness --phase4-e2e --evidence .audit/phase4-exit-e2e-20261112`（單一虛構案、同一 CaseId `b2c201f9-5996-423c-a33f-a2ab319a2a9f`，全程虛構資料）
- 重複性：連續 2 次執行（各自全新暫存資料夾／CaseId）結果一致——24 PASS／2 NOT_RUNNABLE／4 GAP、同 7 項 findings、同 19 OK／2 FAIL；另以不存在 EXE 驗證 fail-closed 立即 exit 1
- 結論：**GAP**（退出碼 1，fail-closed）；8 項驗收 4 PASS／4 GAP；報告 `.audit/phase4-exit-e2e-20261112/REPORT.md`
- 驗收阻斷（blocking，待主線核定修復範圍）：**F-01** 破獲條陳無法經 UI 匯出（匯出鍵固定 `confirmed[0]`→永遠匯出受理，Solved 無文件版本）；**F-02** `ActivateDocumentVersion` 清掉全案 active（三槽位各一有效版本不成立）；**F-03** R-12 舊條陳／舊問句不轉 Stale、無提示
- 其他觀察：F-04 名稱歷史未持久化、F-05 NAME_PENDING 未實作、F-06 `questions.generate` 無 UI 入口、F-08 移送書版本清單無 UI 呈現
