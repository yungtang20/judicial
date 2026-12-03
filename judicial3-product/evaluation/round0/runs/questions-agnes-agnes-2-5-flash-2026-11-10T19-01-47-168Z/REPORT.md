# 多取樣評測報告（questions）

- 時間：2026-11-10T19-01-47-168Z UTC｜provider：agnes｜model：agnes-2.5-flash｜temperature：0.2
- 取樣：每案 1 次（下限 3）｜**取樣級別：SINGLE_SAMPLE**
- ⛔ 拒收理由：每案要求 >=3 次取樣，本次 --repeats 1：結果為單次抽樣，不得作為 prompt 規格鎖版或 A/B 決策證據。
- 案例：GC-06（1 案）

## 失敗型態分類（契約損壞 vs 內容錯誤 vs API）

| 類別 | 次數／總嘗試 | 說明 |
| --- | --- | --- |
| 契約損壞（structure） | 0/1 | JSON 無法解析或結構／欄位型別錯誤 |
| 內容錯誤（content） | 0/1 | 逐字引用失真、status/purpose 值域外 |
| API／傳輸失敗 | 0/1 | HTTP 非 2xx、空回應（重試耗盡） |
| 契約全清 | 1/1 | 無結構、內容、API 錯誤 |

## 每案多數決指標

| 案例 | 契約 pass | 覆蓋多數決 | 覆蓋 mean（min–max） | 目標集合變體 | modal 佔比 | 中立性旗標 |
| --- | --- | --- | --- | --- | --- | --- |
| GC-06 | 1/1 | 3/3 | 3.00（3–3） | 1 | 100% | 0 |

## 跨 run 目標集合變體（如實列出）

### GC-06（1 次，集合變體 1）
- 1/1 次（run #0）：01, 02, 03

## 結構性阻擋

- 本報告取樣級別 `SINGLE_SAMPLE`；鎖版／A/B 證據檢查：`bun pipeline/lock-check.mjs --evidence <本目錄>`（`SINGLE_SAMPLE` 一律拒收）。
- 依據：STABILITY_AGNES_5x5.md（7/7 案跨 run 集合漂移）、PLAN v8.1 §2「單次抽樣不得作為鎖版或 A/B 決策證據」。
