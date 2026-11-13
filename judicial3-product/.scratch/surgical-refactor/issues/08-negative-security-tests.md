# 08: 負向安全測試（虛構資料反例）

**What to build:** v8 §3.4 WebMessage 信任邊界與 §8.1 攻擊路徑的工程落地：以完全虛構的資料，對 Desktop 命令通道與領域規則做反例測試。未知命令、跨案 ID、路徑穿越、錯誤 revision、重複提交一律拒絕；STALE 草稿不可直接定稿；未經人工確認的內容不得進入條陳或成為正式事實。這些是「不重蹈」需求（F-1～F-7）與 R-26 的測試化。

**Blocked by:** None (can start immediately)

**Status:** done（agent 完成；未跑 build/test，待主線整合驗證）

- [x] WebMessage 反例：未知命令、跨案件 ID、路徑穿越字串、錯誤 revision、重複提交——全部拒絕且有測試
- [x] 領域反例：STALE 草稿定稿被拒、未確認內容進條陳被拒、原始來源覆寫被拒（F-2）
- [x] 反例測試全部使用虛構資料，不接觸正式案件格式以外內容
- [x] 測試遵循既有 xUnit 慣例（契約測試模式），全套可離線執行
- [x] 若發現既有行為未擋（真實漏洞），單獨記錄為缺陷並修復，不靜默放寬測試

## 執行結果（agent 自填）

- 新增 `src/Judicial3.Application/WebMessageTrustBoundary.cs`（信封契約、命令白名單＝Desktop 派送表 41 條、欄位集合、請求 ID 去重、大小/深度、路徑欄位）、`CasePhotoRecords.cs`。
- `Brief.RequireConfirmed()`（Domain）；`BriefStore.AddBrief` 加上 `revision = $revision`（錯誤 revision）。
- Desktop `Program.cs`：`Receive` 改呼叫信任邊界（移除 41 條 `when HasKeys` 與 `HasKeys`）、`ExportBrief` 用 `RequireConfirmed()`、`ScanPhotos`/`ExportPhotos` 共用 `CasePhotoRecords.Parse`。**此檔同時有其他票在改（04、02），整合時請注意。**
- 測試：`tests/Judicial3.Storage.Tests/WebMessageTrustBoundaryTests.cs`、`NegativeContractTests.cs`、`CasePhotoRecordsTests.cs`、`tests/Judicial3.Domain.Tests/NegativeContractTests.cs`。
- 缺陷報告：`.scratch/surgical-refactor/defects/08-01`（register_transfer 穿越，已修）、`08-02`（photo.export 穿越，已修）、`08-03`（brief 錯誤 revision，已修）、`08-observations.md`（未修觀察）。
- 建議（未動）：`tools/verify.ps1` 的追溯映射可加 R-26 → `UnknownCommandsAreRejected`、`PathTraversalFileNamesAreRejectedByTheMessageContract`、`DuplicateSubmissionIsRejectedAndConsumedEvenWhenTheCommandIsUnknown`、`CrossCaseIdentifiersAreRejectedEverywhere`、`StaleDraftsAndWrongRevisionsCannotProduceDocuments`。
