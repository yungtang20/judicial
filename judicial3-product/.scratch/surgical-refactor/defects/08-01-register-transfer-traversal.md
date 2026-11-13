# 缺陷 08-01：`document.register_transfer` 檔名可穿越案件資料夾（已修復）

**類別**：路徑穿越／任意檔案讀取（僅檔名、大小、SHA-256 外洩，非檔案內容）
**嚴重度**：中（v8 §3.4「拒絕路徑穿越」、§8.1 攻擊路徑；R-26）
**狀態**：已修復（本次票 08）
**發現方式**：為 WebMessage 反例測試逐條檢視命令參數時發現

## 位置（修復前）

`src/Judicial3.Desktop/Program.cs`

1. `Receive`：信封層只看 JSON 形狀、命令名與欄位集合，未檢查 `fileName` 的內容；`fileName` 只驗「非空白且長度 ≤ 200」。
2. `RegisterTransferFile`：

```csharp
string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
string candidate = Path.Combine(folder, fileName);
if (!File.Exists(candidate)) throw new FileNotFoundException(...);
```

`Path.Combine` 在第二個引數為絕對路徑時會**丟棄**第一個引數，`..` 段也會被檔案系統解析，因此 `candidate` 可以落在案件資料夾之外。

## 重現（虛構資料）

前端送出（或任何能產生 WebMessage 的內容注入）：

```json
{"version":1,"requestId":"<guid>","command":"document.register_transfer",
 "caseId":"<本案 guid>","fileName":"C:\\Windows\\win.ini"}
```

`fileName` 為 `..\..\..\Windows\win.ini` 亦同。結果：只要該路徑存在且非空，`AddDocumentVersion` 就把「檔名、位元組數、SHA-256」寫入 `document_version` 並設為該槽位目前版本，等於讓訊息通道讀取案件資料夾以外的檔案指紋，並產生一筆假的移送書版本。

## 影響

- 繞過「桌面介面僅走固定命令，不提供任意檔案通道」的分層契約（CONTRACTS.md）。
- 未授權檔案的存在性／大小／雜湊外洩；假版本進入版本清單，之後匯出流程會以它為「目前版本」。

## 修復

訊息契約（`src/Judicial3.Application/WebMessageTrustBoundary.cs`）把 `fileName` 宣告為**路徑欄位**：

- `PathFields["document.register_transfer"] = ["fileName"]`；值必須是純檔名（不得含 `/ \ : * ? " < > |`、控制字元、`.`／`..`，長度 ≤ 200，`Path.GetFileName(value) == value`）。
- 不符者回 `WebMessageRejection.UnsafeFieldValue`，在派送命令之前就被拒；`RegisterTransferFile` 因此不可能收到路徑（`Receive` 是唯一入口）。
- `fileName` 缺失或非字串同樣在信封層被拒（`UnexpectedFields` / `UnsafeFieldValue`）。

## 驗證

`tests/Judicial3.Storage.Tests/WebMessageTrustBoundaryTests.cs`

- `PathTraversalFileNamesAreRejectedByTheMessageContract`（12 種穿越字串）
- `PlainFileNamesAreAccepted`（合法檔名仍可通過）
- `PathFieldMustBePresentAndAString`
- `IsPlainFileNameIsExplicit`、`OverlongFileNameIsRejected`
