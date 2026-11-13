# 缺陷 08-02：`photo.export` 可把案件資料夾外的檔案嵌入相片紀錄表（已修復）

**類別**：路徑穿越／任意檔案讀取（內容被嵌入 .docx）
**嚴重度**：中高（v8 §3.4「拒絕路徑穿越」、§8.1 攻擊路徑；R-26）
**狀態**：已修復（本次票 08）
**發現方式**：追查「路徑穿越字串」在產品中的實際落地點時發現

## 位置（修復前）

`src/Judicial3.Desktop/Program.cs`

1. `case.field.set` 允許 `field = "photos"`，值為前端提供的 JSON 字串（≤ 200 字元）並原樣存入 `system_setting`。
2. `ExportPhotos` 讀回該 JSON 後，直接使用其中的 `fileName`：

```csharp
string path = Path.Combine(folder, entry.GetValueOrDefault("fileName", ""));
if (!File.Exists(path)) throw ...;
...
using (var stream = File.OpenRead(photoPath)) { imagePart.FeedData(stream); }
```

`Path.Combine` 對絕對路徑或 `..` 段不做限制，`photoPath` 可落於 `case_files/<id>/photos` 之外；只要該檔案存在，其位元組就被嵌入 `.docx` 並寫入案件資料夾。

## 重現（虛構資料）

```json
{"version":1,"requestId":"<guid>","command":"case.field.set","caseId":"<本案 guid>",
 "field":"photos",
 "value":"[{\"fileName\":\"../../../../Windows/win.ini\",\"time\":\"114年1月1日\"}]"}
```

接著呼叫 `photo.export`（同一 `caseId`）：`File.Exists` 成立 → 檔案內容被嵌入 `相片紀錄表-*.docx`。

## 影響

- 出站／檢視路徑外的本機檔案可在不被察覺的情況下進入案件文件（再被匯出、列印或交付）。
- 破壞「相片紀錄只能引用案件 photos 子資料夾」的隱含契約。

## 修復

抽出相片紀錄文字契約 `src/Judicial3.Application/CasePhotoRecords.cs`：`Parse` 反序列化後逐筆驗證 `fileName` 必須是純檔名（與訊息契約同一 `IsPlainFileName` 規則），否則丟 `InvalidDataException`。

`ScanPhotos`／`ExportPhotos` 改用 `CasePhotoRecords.Parse`：

- `photo.export`：不安全檔名 → `相片紀錄資料無法解析；請重新掃描照片。`（不觸碰檔案系統）。
- `photo.scan`：不安全紀錄視為無效紀錄，重新由實際資料夾內容建立（既有「重新掃描即修復」行為不變）。
- 同時消除 `ScanPhotos`／`ExportPhotos` 兩份重複的反序列化程式碼。

## 驗證

`tests/Judicial3.Storage.Tests/CasePhotoRecordsTests.cs`

- `UnsafeFileNamesAreRejected`（8 種穿越字串）
- `EntryWithoutFileNameIsRejected`、`MalformedRecordsAreRejected`（含 `{"fileName":null}`）
- `ValidRecordsArePreserved`、`SafeFileNamesAreAccepted`（既有合法紀錄與額外欄位不受影響）
