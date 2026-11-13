# 票 03（部分）：問句 STALE 缺口修復報告

- 日期：2026-11-13
- 基準：HEAD `25063b4`（未 commit；工作區含本票修改）
- 範圍：**只做票 03 規格第 7 點「問句 STALE 修正」**。多重程序身分、詢問場次、`question_plan_item`、`pending_check*`、`origin` 欄位**未實作**（仍待票 01 迁移基礎核定後整票進行）。
- 未操作正式案件資料／正式資料庫／部署；未 commit。

## 1. 修改內容（最小必要）

### 1.1 `src/Judicial3.Storage/SourceStore.cs`

1. `SchemaVersion` 8 → 9。
2. `question_review_transition` trigger 放寬：允許 `Confirmed → Stale`；`Stale → Confirmed` 維持禁止。
3. 新增 `ContentSchemaV9`（DROP＋重建 trigger，可重入）與 `Migrate8To9()`（沿既有慣例：先備份 `.migrate-v8-*.bak`，DDL＋`PRAGMA user_version` 同一交易，失敗回復維持 v8）。
4. `AppendSource`：來源修訂後，將「有來源連結且連結 `revision <` 案件新 revision」的 `Draft`／`Confirmed` 問句轉 `Stale`；無來源連結問句不受影響；`answer_record` 不動（回答保留）。

### 1.2 `src/Judicial3.Desktop/ui/app.js`

問句為 `Stale` 且有回答時，顯示「問句已過期，回答仍保留」提示（規格：不得讓使用者誤認回答被清除）。

### 1.3 `tests/Judicial3.Storage.Tests/`

- `MigrationAndGuardTests.cs`：3 個 `user_version` 斷言 8L → 9L（版本釘選契約測試；ID 不變，只更新值）。
- 新增 `QuestionStaleTests.cs`（4 測試）：連結問句轉 Stale＋回答保留、無連結問句不受影響、`Confirmed→Stale` 允許且 `Stale→Confirmed` 被拒、v8 資料庫遷移後行為正確（含 `.migrate-v8-*.bak`）。

### 1.4 `tools/Judicial3.UiHarness/Phase4E2E.cs`

唯讀鏈檢查更新為 F-03 修復後預期：兩題問句來源修訂後應為 `Stale`（原檢查釘 `Confirmed` 是 v8 缺口時代的觀察，修復後必然失敗）。

## 2. 反向驗收（修復前必須失敗）

以 `git stash` 還原至 HEAD 執行新測試：**4 測試中 3 FAIL／1 PASS**（`Migrate8To9RelaxesReviewTransitionOnExistingDatabase` 在 v8 下可通過是因為其斷言遷移本身；核心三列 F3-1／F3-2／F3-3 場景全部 FAIL），與票 07 探針的 HEAD 現況一致。恢復修改後 4/4 PASS。

## 3. 驗證（實際執行）

| 項目 | 結果 | 證據 |
|---|---|---|
| 儲存層測試 | 140/140 PASS（136＋4 新增） | `dotnet test tests/Judicial3.Storage.Tests` |
| 全方案測試 | **194/194 PASS、0 失敗、0 略過** | `dotnet test Judicial3.sln`（Ai 21／Arch 5／Domain 16／Privacy 6／Storage 140／TemplateCheck 6） |
| 測試 ID diff | method-level：0 missing、+4 新增（QuestionStaleTests×4）；既有 190 全保留 | `test-list.txt`、`id-diff.txt` |
| F-03 探針重跑 | **7/9 PASS**：A1／A2／A3 由 FAIL 轉 PASS（Stale）；A10 無連結不受影響 PASS；A5 對照 PASS | `probe-f03-after.txt` |
| Phase 4 E2E（無 Key） | **PASS**：28 PASS／2 NOT_RUNNABLE；DB 內兩題問句 `review=Stale`、回答保留；UI 顯示「已過期」與「回答仍保留」 | `phase4-after-fix-rerun2/evidence-phase4-exit.json` |
| Phase 3 E2E（無 Key） | PASS | `phase3-after-fix-rerun2/evidence-ai-unavailable.json` |
| 備份→還原 | 16/16 PASS；`user_version=9` 可由產品開啟 | `backup-restore-final/restore-evidence.json` |
| 直接 SQL 轉移矩陣 | `user_version=9`；`Draft→Stale` ALLOW；`Stale→Confirmed` REJECT | 一次性驗證程式（已刪除） |

### 3.1 執行過程中的兩個已修正問題

1. **首次「修復後」E2E 跑到舊 binary**：E2E 啟動（00:36:25）早於 Desktop 輸出資料夾內 `Judicial3.Storage.dll` 的更新（00:36:30，由後續 `dotnet test --list-tests` 觸發的建置寫入），導致修復未生效的假象。重建後重跑（`phase4-after-fix-rerun2`）確認修復生效。此為驗證流程問題，非產品問題。
2. **探針 A7 的 FAIL 是探針時序問題**：探針在 A3 已把草稿問句轉 Stale 後，A7 再對同一問句做 `Draft→Stale`（此時已非 Draft）而 REJECT。以全新資料庫直接 SQL 驗證：`Draft→Stale` ALLOW、`Stale→Confirmed` REJECT，符合規格。探針本身未改（屬 `.scratch` 可丟棄證據；判定以測試與 E2E 為準）。

## 4. 未驗證項目與限制

- **keyed AI 路徑未執行**（避免對外真實請求；與票 07 同一政策）。
- **F3-6／F3-7 仍 NOT_RUNNABLE**：`question` 尚無 `origin` 欄位，無法區分 AI／人工問句。此屬票 03 剩餘範圍，需票 01 的遷移基礎先行。
- **UI 互動截圖未留存**：harness 以 DOM 文字快照保存（與票 07 同一限制）。
- **MSB3277 WebView2 參考警告**：乾淨 HEAD 亦存在（既有 NuGet 問題），非本票引入。

## 5. 對其他票的影響

- 票 07 的 F-03 三列 FAIL（F3-1／F3-2／F3-3）在本票修復後轉 PASS；票 07 報告維持「HEAD 現況記錄」，不需改寫（其性質是 HEAD 證據）。
- 票 04 的依賴連鎖（`artifact_dependency`）仍待實作；本票未更動回答／更正語意。
- schema v9 為 additive（只動 trigger），票 01 的遷移框架落地時可沿用此遷移慣例。

## 6. 證據檔案與 SHA-256

| 檔案 | SHA-256 |
|---|---|
| `phase4-after-fix-rerun2/evidence-phase4-exit.json` | `C701AC52F2EF483C7A21E0894C7786FDA0394A43811600E1BF9BBC91E706E894` |
| `phase3-after-fix-rerun2/evidence-ai-unavailable.json` | `5C897DF65673D638208638F354FB07717C558E57EDC3BF58A350D5CD3EB581BB` |
| `backup-restore-final/restore-evidence.json` | `DD1FB8CD6C4F4933F1D6D36892D9716D867B0B9E6C1BC666588CC56EBA84AC3C` |
| `probe-f03-after.txt` | `073E491955B0638D023646B32B5C9B9203318D83B83284633E26EF2A97672952` |
| `test-list.txt` | `ECA17A9C703E6B7F5335C53949BCAC517C67E8C8F3581C2F1F03BD163325FD7B` |
