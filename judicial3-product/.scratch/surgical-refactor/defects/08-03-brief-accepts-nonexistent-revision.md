# 缺陷 08-03：`brief.add` 接受不存在的來源 revision（已修復）

**類別**：狀態／版本完整性（錯誤 revision 未被擋）
**嚴重度**：低（v8 §3.3.1 明確 `SourceRevision`、F-2 精神）
**狀態**：已修復（本次票 08）
**發現方式**：撰寫「錯誤 revision」反例時，逐條比對 `AddAnalysisDraft` 與 `AddBrief` 的修訂檢查

## 位置（修復前）

`src/Judicial3.Storage/BriefStore.cs`

```csharp
insert.CommandText = "INSERT INTO brief(id, case_id, slot, source_revision, state, created_at) SELECT $id, id, $slot, $revision, 'Draft', $at FROM case_record WHERE id = $case";
```

只驗 `sourceRevision > 0` 與案件存在，**未**比對案件目前 revision。對照 `SourceStore.AddAnalysisDraft`：

```csharp
"... FROM case_record WHERE id = $case AND revision = $revision"
```

## 重現（虛構資料）

案件目前 revision = 2 時呼叫 `brief.add`（或直接 `store.AddBrief`）帶 `revision: 999`：草稿建立成功，`brief.source_revision` 記錄 999。

## 影響

- 產生宣告了從未存在之修訂的條陳草稿，資料本身即錯誤（`brief.list`／UI 會顯示該版本號）。
- 該草稿無法通過 `ReviewBrief`（會比對目前 revision），因此不能成為正式文件——影響限於資料完整性與錯誤訊息語意，而非直接可被濫用的路徑。

## 修復

`AddBrief` 的 INSERT 加上 `AND revision = $revision`，與 `AddAnalysisDraft` 同一契約；不符者 0 列 → `InvalidOperationException("Case missing or source revision has changed.")`。

## 驗證

`tests/Judicial3.Storage.Tests/NegativeContractTests.cs` → `StaleDraftsAndWrongRevisionsCannotProduceDocuments`

- 帶舊 revision（1，案件已到 2）被拒
- 帶不存在 revision（999）被拒
- 既有草稿未被改動，且未產生任何 `document_version`
