# ADR-0018：證據變更評估以 append-only 事件保存

日期：2026-12-06
狀態：PROPOSED
關聯：GAP-031、GATE-06、schema v21

## 背景
證據新增、撤回或修改會使既有分析的要件、候選與問句待重算。只有即時評估結果而沒有事件保存，重開後無法證明何時、針對哪個 run 做過失效評估。

## 決策
- `evidence.assess` 成功後保存 `evidence_event`，包含事件 ID、案件、指定 run、證據 ID、變更類型、原始要件與計算後影響範圍。
- 事件只追加；SQLite trigger 拒絕 UPDATE／DELETE。既有 `analysis_run`、候選與問句不改寫。
- 不存在證據、AI 封套、Incomplete run 或無效輸入時，在保存前失敗，不留下成功事件。
- UI 顯示事件 ID。後續重算必須建立新 run，由人工採用。

## 驗收
- v21 新庫與 v20 備份遷移通過。
- 事件讀回保留 run、證據、要件、候選、問句與理由；UPDATE／DELETE 被拒。
- Phase4 的 UI 證據評估與唯讀資料庫事件筆數一致。

## 邊界
事件保存不是證據能力或證明力判斷，也不構成法律結論；法律結論固定 `WITHHELD`。
