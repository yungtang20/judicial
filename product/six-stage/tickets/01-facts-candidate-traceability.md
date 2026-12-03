# T01：事實分類、報案人主張分離與候選罪名可追溯

**What to build:** 讓第 1、2 階段真的接得上：事實分四類（已知事實／當事人陳述／AI 推論／未知）且每筆有來源座標；報案人主張的提告罪名有獨立位置，不與 AI 候選互相覆寫；AI 候選罪名可被承辦人以明示動作採納／排除／恢復，留下人、時間、理由；每個候選都能回指產生它的 run 與來源。並修復目前**不可達**的 `candidate_offense`（schema 升 14、`CreateNew` 串入、Desktop 命令與 UI）。

**Blocked by:** T00（法源與證據基準凍結）

**Status:** ready-for-agent（草稿，待使用者核准）

- [ ] `fact.kind` 四態可寫可讀；舊資料以 `Unknown` 載入，不猜測；事實仍 append-only。
- [ ] 新增 `reporter_claimed_offense`（案件、陳述人、罪名文字、來源座標、時間）；UI 與 AI 候選分欄；AI 無命令可寫此表。
- [ ] 新建資料庫 `user_version = 14` 且 `candidate_offense` 存在；既有 v13 資料庫開啟時完成遷移、資料筆數與雜湊不變；v14 開啟 v13 以外版本一律 fail-closed。
- [ ] 承辦人可採納／排除／恢復候選；每次決策新增一列（含 `decided_by`、`decided_at`、`reason`、`supersedes`），不得 UPDATE 既有列。
- [ ] 每個候選可回指 `run_id`、`source_revision`、`input_digest` 與至少一個來源座標；無 run 來源者不得寫入。
- [ ] 契約層維持既有嚴格規則（1–4 候選、引文逐字、`requiresHumanReview=true`），新增欄位皆為選用，舊輸出仍可解析。
- [ ] 更新硬編碼 `13L` 斷言並補「v13→v14 遷移」測試；336 項既有測試 0 回歸。
- [ ] 若決定不開放人工處分，另以刪除票處理死碼；不得留下「有表無命令」狀態。

**驗收證據入口**：`tests/Judicial3.Storage.Tests/MigrationAndGuardTests.cs`、新增 `CandidateOffenseTests.cs`、`tests/Judicial3.Ai.Tests/AiContractElementTests.cs`、`tools/Judicial3.SourceCheck`、`tools/Judicial3.UiHarness --phase4-e2e`、稽核 G1／G2／G12

**完成後可展示的行為**：同一虛構案件裡，畫面同時顯示「報案人主張：竊盜」與「AI 候選：詐欺取財（不明）」；承辦人按排除詐欺、留下理由，關閉重開後仍看得到排除紀錄與操作者；資料庫查詢顯示 `candidate_offense` 有兩列且 `supersedes` 指向第一列。
