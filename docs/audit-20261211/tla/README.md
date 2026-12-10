# TLA+ 小模型（EgressOnce）

狀態：**NOT_VERIFIED**（2026-12-11 本機無 Java，TLC 未執行；不得宣稱已形式驗證）。

## 模型範圍

`EgressOnce.tla` 抽象 SEC-DEC-20261114-01 的兩個一次性機制：

| 規格動作 | C# 對應 | 語意 |
|---|---|---|
| `TicketConsume` | `EgressTicket.Consume` | issued→consumed 原子恰一次，重放拒絕 |
| `PreviewRegister` | `EgressPreviewStore.Register` | absent→pending |
| `PreviewClaim` | `EgressPreviewStore.Claim` | pending→claimed 原子恰一次（`TryRemove`），其餘狀態拒絕 |
| `PreviewExpire` | `EgressPreviewStore` TTL | pending→expired，過期不可領取 |

不變量：`AtMostOnceConsume`、`ConsumeConsistent`、`AtMostOnceClaim`、`ClaimConsistent`。

範圍外（不建模）：雜湊比對、立場/範圍政策判定、時間的實際流逝——這些由既有單元測試與屬性測試涵蓋。

## 執行中的對應驗證

同一性質已以可執行測試落地並通過：`judicial3-product/tests/Judicial3.Ai.Tests/EgressConcurrencyPropertyTests.cs`（FsCheck：任意平行嘗試次數下 Ticket Consume 與 Preview Claim 恰成功一次）。

## 補跑方式（有 Java 時）

```powershell
java -cp tla2tools.jar tlc2.TLC EgressOnce.tla
```

三條不變量全過後，把本頁狀態改為 VERIFIED 並記錄 TLC 輸出與日期。
