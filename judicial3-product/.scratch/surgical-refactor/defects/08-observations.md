# 票 08 附帶觀察（未修，未靜默放寬任何測試）

以下三項在撰寫反例測試時看到，但**不是**本次可安全修復的漏洞；記錄以供業務所有者或後續票決定。皆未加入「放寬」測試，也未加入把未擋行為固定下來的測試。

## 1. `fact` / `fact_source` 缺少資料庫層 append-only 觸發器

`ContentSchemaV4` 對 `question`、`answer_record`、`brief`、`brief_section`、`document_version`、`source_record` 都有 `BEFORE UPDATE`／`BEFORE DELETE` 觸發器（RAISE ABORT），但 `fact` 與 `fact_source` 沒有。

- **現況風險**：透過 API 無法改寫既存事實（只有 `AddFact`／`ListFacts`），故不是可從訊息通道觸及的漏洞；僅在「直接改資料庫」情境（v8 §8 主要情境之一）留下不一致的防線。
- **未修原因**：補觸發器需要新 schema 版本與遷移（`user_version` 7），不屬票 08 範圍，且會與其他資料表/遷移工作重疊。
- **建議**：併入下一次資料庫遷移票（同時補 `participant` 的改名/刪除政策）。

## 2. `RecordAnswer` 允許回答「尚未人工確認」的問句草稿

`CaseContent.RecordAnswer` 與 `SourceStore.RecordAnswer` 只擋 `Rejected`：

```csharp
if (review == "Rejected") throw new InvalidOperationException("A rejected question cannot be answered.");
```

`Draft`（AI 產生、尚待人工審閱）的問句可以回答並寫入 `answer_record`。

- **為何不擅自改**：這是既有且被測試明文固定的行為（`CaseContentTests.AnswersAreManualOnlyAndRejectedQuestionsCannotBeAnswered` 以 `Rejected` 為唯一拒絕條件）。改為「僅 Confirmed 可回答」是**行為變更**，需業務所有者確認（AI 問句審閱流程是否要求「先確認再問」）。
- **若確認為漏洞**：修 `Review` 判斷並同步更新該既有測試，另立票處理。

## 3. `backup.restore` 由前端提供絕對路徑

`backup.restore` 的 `backupPath`／`targetDirectory` 是任意絕對路徑，`RestoreBackup` 會把 `backupPath` 複製到 `targetDirectory`（已擋：目標不得為目前資料目錄、目標須為空、需為可開啟的 judicial3 資料庫）。

- **現況**：這是票 07（備份還原、零安裝）刻意保留的人工操作流程，本次未動，以免破壞該票設計。
- **提醒**：v8 §3.4「不得實作任意檔案 IO」與此命令的關係應在票 07／治理層明示（例如改為固定資料夾選擇器、或由使用者以檔案對話框挑選），避免長期成為灰色地帶。
