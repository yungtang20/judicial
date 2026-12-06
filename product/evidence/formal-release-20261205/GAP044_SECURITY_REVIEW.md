# GAP-044 獨立安全審查

## 結論

**工程安全：READY。** 非實作者 reviewer 直接檢查程式、manifest、測試碼與執行紀錄，確認未核對項次不會升格為已核驗，也不會經分析 run 或追問傳成已提供法源。

## 驗證範圍

- `LegalSourceCatalog.Resolve` 要求快照項次與主張項次完全相等。`paragraph=null` 時，`#1`、`#99` 等主張均保留原字串並標未核驗。
- `Program.cs` 是產品分析保存的唯一 `Resolve` 呼叫點，沒有第二解析器或以模型文字重建核驗狀態的旁路。
- Storage 對 Verified 缺鍵、缺版本、哨兵值及非法格式拒絕寫入。
- 追問只在 `VerificationStatus=Verified` 且條號有效時提供法源。未核驗項目保持 `LegalBasis=null` 與 `BasisStatus=NOT_PROVIDED`。
- 既有資料不補算、不回填；legacy 標記保留。

## 補證

`FollowUpPersistenceTests.UnspecifiedSnapshotParagraphStaysUnverifiedThroughRunAndFollowUp` 直接驗證：

1. `洗錢防制法#19#99` 回傳未核驗。
2. `AddAnalysisRun` 以 `LegalSourceUnverified` 保存。
3. `StartFollowUp` 產生的全部草稿均為 `LegalBasis=null`、`NOT_PROVIDED`、`WITHHELD`、`FieldUsePermitted=false`。

最終測試紀錄為 `gap044-security-tests.log`：

- Ai.Tests：166/166 PASS。
- LegalSourceAuthority：3/3 PASS，含 128 個 raw snapshot 雜湊驗證。
- Storage.Tests：213/213 PASS。

測試與測試專案參考入庫於 commit `a3f5a678117829cfece7dfb13941f750289aabe8`。

## 移交事項

- AI 分析保存路徑的桌面 UI 端到端情境，含 `legalArticleKey` 主張，仍列法律核定前待辦。本次補證是實際 Application／Storage／追問整合，不冒充 Desktop UI 操作。
- `question.meta.save` 的 `elementVerified` 是顯示層輸入，不是法源權威；目前沒有 UI 寫入者，列維護事項。
- manifest 缺失時 `LegalSourceCatalog.Empty` 為文件化的 fail-open 可用性選擇，所有引用只標未核驗。正式簽認時仍須揭露。
- 本審查不含法律核定。法律與正式勤務審查由 GAP-016 保留。
